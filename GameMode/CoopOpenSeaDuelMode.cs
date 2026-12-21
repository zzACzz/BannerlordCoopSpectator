using System;
using System.Collections.Generic;
using System.Linq;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using CoopSpectator.Network;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Multiplayer;

namespace CoopSpectator.GameMode
{
    internal sealed class CoopOpenSeaDuelMode : MissionBasedMultiplayerGameMode
    {
        internal CoopOpenSeaDuelMode() : base(CoopOpenSeaOpening.DuelGameModeId) { }

        public override void StartMultiplayerGame(string scene)
        {
            if (!CoopOpenSeaOpening.DuelLaunchEnabled)
                throw new InvalidOperationException("The experimental naval duel mode is disabled.");

            CoopOpenSeaSceneBinding binding;
            Network.Messages.CampaignAtmosphereSnapshotMessage weather;
            MissionBehavior role;
            if (GameNetwork.IsServer)
            {
#if COOPSPECTATOR_DEDICATED
                var arena = DedicatedServer.CoopCampaignMissionServer.TakeOpenSeaDuel(scene);
                binding = arena.Binding;
                weather = arena.Weather;
                role = arena;
#else
                throw new InvalidOperationException("The naval duel requires the owned dedicated server.");
#endif
            }
            else
            {
#if !COOPSPECTATOR_DEDICATED
                if (!CoopPreMissionTopologyRuntimeState.TryGetActive(scene, out var contract, out _) ||
                    !CoopPreMissionTopologyNetworkComponent.TryGetNavalManifest(contract, out var manifest, out var opening) ||
                    !CoopOpenSeaSceneBinding.TryDecodeForScenario(contract.ScenarioContext, out binding) ||
                    !binding.MatchesOpening(opening, binding.Digest))
                    throw new InvalidOperationException("The client has no admitted naval manifest.");
                weather = opening.Atmosphere;
                role = new CoopOpenSeaDuelClient(manifest, opening);
#else
                throw new InvalidOperationException("The dedicated process cannot join a naval duel as a client.");
#endif
            }

            var record = new MissionInitializerRecord(scene)
            {
                SceneLevels = binding.SceneLevels,
                SceneHasMapPatch = binding.MapPatch.HasValue,
                // Hour, sun and rain come from the whole opening, which both sides hold by now.
                AtmosphereOnCampaign = CampaignMapPatchMissionInit.CreateNavalAtmosphere(weather ?? binding.Atmosphere)
            };
            if (binding.MapPatch.HasValue)
            {
                var patch = binding.MapPatch.Value;
                record.PatchCoordinates = new Vec2(patch.X, patch.Y);
                record.PatchEncounterDir = new Vec2(patch.DirectionX, patch.DirectionY);
            }
            if (binding.IsRaid)
            {
                // The original raid opener uses the village with nautical water, not a campaign map patch.
                record.TerrainType = 11;
                record.NeedsRandomTerrain = false;
                record.DecalAtlasGroup = 2;
            }
            // The stock NavalBattle view factory owns a singleplayer campaign
            // lifecycle. This network mission composes its replica views below.
            MissionState.OpenNew(CoopOpenSeaOpening.DuelGameModeId, record,
                mission => CreateBehaviors(mission, role, binding.IsRaid).ToList());
        }

        private static IEnumerable<MissionBehavior> CreateBehaviors(Mission mission, MissionBehavior role, bool raid)
        {
            mission.MissionTeamAIType = raid ? Mission.MissionTeamAITypeEnum.NavalRaid : Mission.MissionTeamAITypeEnum.NavalBattle;
            mission.SetCloseProximityWaveSoundsEnabled(true);
            mission.ForceDisableOcclusion(true);
            // Stock naval missions establish encounter bounds in EarlyStart,
            // before the engine selects a deployment path from the map patch.
            if (raid) yield return new MissionHardBorderPlacer();
            yield return new MissionBoundaryPlacer();
#if COOPSPECTATOR_DEDICATED
            // Original naval EarlyStart consumes the two combat teams. The
            // multiplayer lobby adds a spectator, which is not a troop supplier.
            foreach (var behavior in ((DedicatedServer.CoopOpenSeaDuelArena)role).CreateNativeBehaviors(mission))
                yield return behavior;
#endif
            yield return MissionLobbyComponent.CreateBehavior();
            if (GameNetwork.IsServer)
                yield return new CoopTournamentServerMode();
            yield return new CoopTournamentClientMode();
            yield return new MultiplayerTimerComponent();
            yield return new MultiplayerTeamSelectComponent();
            yield return new MultiplayerPollComponent();
            yield return new MultiplayerAdminComponent();
            yield return new CoopMissionNetworkBridge();
            yield return new CoopBattlePowerNetworkController();
#if COOPSPECTATOR_DEDICATED
            var scoreboard = MissionBehaviorHelpers.TryCreateMissionScoreboardComponent();
            if (scoreboard == null)
                throw new InvalidOperationException("The native server scoreboard is unavailable.");
            yield return scoreboard;
            yield return new AgentHumanAILogic();
#else
            yield return ((CoopOpenSeaDuelClient)role).ShipsLogic;
            // Replica ships enable their debris spawner on deployment finish, so the
            // stock logic that caps and removes floating debris has to exist here too.
            yield return (MissionBehavior)Activator.CreateInstance(
                ((CoopOpenSeaDuelClient)role).ShipsLogic.GetType().Assembly.GetType(
                    "NavalDLC.Missions.MissionLogics.NavalFloatsamLogic", true));
            var scoreboard = MissionBehaviorHelpers.TryCreateMissionScoreboardComponent();
            if (scoreboard == null)
                throw new InvalidOperationException("The native client scoreboard is unavailable.");
            yield return scoreboard;
            yield return new MissionBoundaryCrossingHandler();
            yield return new TaleWorlds.MountAndBlade.Source.Missions.MissionOptionsComponent();
            var escape = MissionBehaviorHelpers.TryCreateMissionMultiplayerEscapeMenu(CoopGameModeIds.OfficialTeamDeathmatch);
            if (escape != null)
                yield return escape;
            yield return TaleWorlds.MountAndBlade.View.ViewCreator.CreateOptionsUIHandler();
            foreach (var view in CoopOpenSeaClientViews.Create(mission))
                yield return view;
            if (ExperimentalFeatures.EnableCustomCoopSelectionOverlay)
                yield return new UI.CoopMissionSelectionView();
#endif
            yield return role;
        }
    }
}
