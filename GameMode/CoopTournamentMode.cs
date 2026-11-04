using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using Newtonsoft.Json;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Multiplayer;

namespace CoopSpectator.GameMode
{
    internal sealed class CoopTournamentMode : MissionBasedMultiplayerGameMode
    {
        internal const string GameModeId = CoopTournamentOpening.GameModeId;

        internal CoopTournamentMode() : base(GameModeId) { }

        public override void StartMultiplayerGame(string scene)
        {
            CoopTournamentOpening opening = null;
            Action<Mission, CoopTournamentResult> publish = null;
            if (GameNetwork.IsServer)
            {
                try
                {
#if COOPSPECTATOR_DEDICATED
                    opening = CoopSpectator.DedicatedServer.CoopCampaignMissionServer.TakeTournamentOpening(scene);
                    if (opening != null)
                        publish = CoopSpectator.DedicatedServer.CoopCampaignMissionServer.PublishTournamentResult;
#endif
                    if (opening == null)
                        opening = LoadOpening(scene);
                    CoopCampaignMapLobbyLifetimePatch.EnsureApplied();
                }
                catch (Exception ex)
                {
                    ModLogger.Error("CoopTournament: refused to open the requested arena.", ex);
                    return;
                }
            }
            var record = new MissionInitializerRecord(scene);
            MissionState.OpenNew(GameModeId, record, mission => BuildMission(mission, opening, publish));
        }

        private static CoopTournamentOpening LoadOpening(string scene)
        {
            if (ExperimentalFeatures.EnableAutomaticCampaignMissions &&
                Guid.TryParseExact(CoopCampaignMissionChannel.ActiveSession, "N", out _))
                throw new InvalidOperationException("An owned tournament opening must come from the campaign dispatcher.");
            string session = Environment.GetEnvironmentVariable("COOPSPECTATOR_TOURNAMENT_SESSION");
            string path = System.IO.Path.Combine(CoopCampaignMissionChannel.DirectoryFor(session), "tournament-opening.json");
            byte[] bytes = CoopCampaignMissionChannel.ReadBounded(path, CoopTournamentOpening.MaxBytes);
            var opening = JsonConvert.DeserializeObject<CoopTournamentOpening>(Encoding.UTF8.GetString(bytes));
            if (opening?.CanOpenArena() != true || opening.Session != session ||
                !CoopCampaignMissionChannel.IsToken(scene) || opening.ArenaScene != scene)
                throw new InvalidDataException("The tournament capture does not own this arena.");
            return opening;
        }

        private static IEnumerable<MissionBehavior> BuildMission(Mission mission, CoopTournamentOpening opening,
            Action<Mission, CoopTournamentResult> publish)
        {
            yield return MissionLobbyComponent.CreateBehavior();
            if (GameNetwork.IsServer)
                yield return new CoopTournamentServerMode();
            yield return new CoopTournamentClientMode();
            yield return new MultiplayerTimerComponent();
            yield return new MultiplayerTeamSelectComponent();
            yield return new MultiplayerPollComponent();
            yield return new MultiplayerAdminComponent();
            yield return new CoopTournamentScene();
            yield return new CoopTournamentMenuNetwork();
            MissionBehavior missionOptions = MissionBehaviorHelpers.TryCreateMissionOptionsComponent(mission);
            if (missionOptions != null)
                yield return missionOptions;

            if (GameNetwork.IsServer)
            {
                MissionBehavior scoreboard = MissionBehaviorHelpers.TryCreateMissionScoreboardComponent();
                if (scoreboard == null)
                    throw new InvalidOperationException("The native scoreboard component is unavailable.");
                yield return scoreboard;
                yield return new AgentHumanAILogic();
                yield return new CoopTournamentArena(opening, publish);
            }
            else
            {
                MissionBehavior escape = MissionBehaviorHelpers.TryCreateMissionMultiplayerEscapeMenu(
                    CoopGameModeIds.OfficialTeamDeathmatch);
                if (escape != null)
                    yield return escape;
#if !COOPSPECTATOR_DEDICATED
                yield return TaleWorlds.MountAndBlade.View.ViewCreator.CreateOptionsUIHandler();
                yield return new CoopSpectator.UI.CoopTournamentMenuView();
#endif
            }
        }
    }

    internal sealed class CoopTournamentScene : MissionLogic
    {
        public override void AfterStart()
        {
            var selected = Mission.Scene.FindEntityWithTag("tournament_fight");
            if (selected == null)
                return;
            foreach (GameEntity arenaSet in Mission.Scene.FindEntitiesWithTag("arena_set").ToArray())
                if (arenaSet != selected)
                    arenaSet.Remove(93);
        }
    }

    internal sealed class CoopTournamentServerMode : MissionMultiplayerGameModeBase
    {
        public override MultiplayerGameType GetMissionType() => MultiplayerGameType.TeamDeathmatch;
        public override bool IsGameModeUsingOpposingTeams => true;
        public override bool IsGameModeHidingAllAgentVisuals => true;
    }

    internal sealed class CoopTournamentClientMode : MissionMultiplayerGameModeBaseClient
    {
        public override bool IsGameModeUsingRoundCountdown => false;
        public override MultiplayerGameType GameType => MultiplayerGameType.TeamDeathmatch;
        public override bool IsGameModeUsingGold => false;
        public override bool IsGameModeTactical => false;
        public override int GetGoldAmount() => 0;
        public override void OnGoldAmountChangedForRepresentative(MissionRepresentativeBase representative, int newAmount) { }
    }
}
