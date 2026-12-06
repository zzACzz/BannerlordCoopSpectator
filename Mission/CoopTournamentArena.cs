using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using HarmonyLib;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;
using TaleWorlds.PlayerServices;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed class CoopTournamentArena : MissionLogic
    {
        private static readonly MethodInfo PeerTeamSetter = AccessTools.PropertySetter(typeof(MissionPeer), nameof(MissionPeer.Team));
        private readonly CoopTournamentSession _tournament;
        private readonly Action<Mission, CoopTournamentResult> _publishResult;
        private readonly Dictionary<Agent, int> _fighters = new Dictionary<Agent, int>();
        private readonly Dictionary<uint, Team> _teams = new Dictionary<uint, Team>();
        private readonly Dictionary<int, NetworkCommunicator> _participants = new Dictionary<int, NetworkCommunicator>();
        private readonly List<MatrixFrame> _spawnPoints = new List<MatrixFrame>();
        private readonly List<Agent> _mounts = new List<Agent>();
        private BasicCharacterObject _spawnTemplate;
        private float _roundEndAt;
        private bool _closeRequested;
        private string _failure;

        internal string OpeningId => _tournament.Opening.OpeningId;
        internal bool Failed => _failure != null;

        internal CoopTournamentArena(CoopTournamentOpening opening, Action<Mission, CoopTournamentResult> publishResult)
        {
            _tournament = new CoopTournamentSession(opening);
            _publishResult = publishResult;
        }

        public override void AfterStart()
        {
            try
            {
                if (PeerTeamSetter == null)
                    throw new InvalidOperationException("Native peer team setter is unavailable.");

                for (int index = 1; index <= 4; index++)
                {
                    GameEntity point = Mission.Scene.FindEntityWithTag("sp_arena_" + index);
                    if (point != null)
                        _spawnPoints.Add(point.GetGlobalFrame());
                }
                if (_spawnPoints.Count < 4)
                {
                    _spawnPoints.Clear();
                    _spawnPoints.AddRange(Mission.Scene.FindEntitiesWithTag("sp_arena")
                        .Select(point => point.GetGlobalFrame()).Take(4));
                }

                uint[] colors = _tournament.Opening.Rounds.SelectMany(round => round)
                    .SelectMany(match => match.Teams).Select(team => team.Color).Distinct().ToArray();
                if (_spawnPoints.Count < colors.Length || colors.Length < 2 || colors.Length > 4)
                    throw new InvalidOperationException("The arena does not have the required tournament spawn points.");
                for (int index = 0; index < colors.Length; index++)
                {
                    uint color = colors[index];
                    _teams.Add(color, Mission.Teams.Add(index == 0 ? BattleSideEnum.Attacker : BattleSideEnum.Defender,
                        color, uint.MaxValue, null, false, false, true));
                }
                foreach (Team team in _teams.Values)
                    foreach (Team rival in _teams.Values)
                        if (!ReferenceEquals(team, rival))
                            team.SetIsEnemyOf(rival, true);

                string characterId = BattleSnapshotRuntimeState.TryResolveMissionSafeFallbackCharacterId(
                    new RosterEntryState { CultureId = _tournament.Opening.CultureId });
                _spawnTemplate = string.IsNullOrWhiteSpace(characterId) ? null :
                    MBObjectManager.Instance.GetObject<BasicCharacterObject>(characterId);
                if (_spawnTemplate == null)
                    throw new InvalidOperationException("The arena has no network-safe fighter template.");
                Mission.SetMissionMode(MissionMode.Battle, true);
                Mission.CanAgentRout_AdditionalCondition += CanAgentRout;
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
        }

        protected override void OnEndMission()
        {
            Mission.CanAgentRout_AdditionalCondition -= CanAgentRout;
            base.OnEndMission();
        }

        private static bool CanAgentRout(Agent agent) => false;

        internal void HandleCommand(NetworkCommunicator peer, CoopTournamentCommandMessage command)
        {
            if (peer.IsServerPeer || !peer.IsConnectionActive || peer.VirtualPlayer?.Id.IsValid != true || peer.GetComponent<MissionPeer>() == null ||
                command.Match != _tournament.MatchNumber || _closeRequested)
                return;

            bool host = IsHost(peer);
            if (!host && MatchesHostIdentity(peer))
                return;
            if (command.Action == CoopTournamentAction.Close)
            {
                if (_publishResult == null && host && (_tournament.WinnerId != 0 || _failure != null))
                {
                    _closeRequested = true;
                    Mission.GetMissionBehavior<MissionLobbyComponent>()?.SetStateEndingAsServer();
                }
                return;
            }
            if (_failure != null)
                return;
            if (command.Action == CoopTournamentAction.SelectTeam)
            {
                if (_tournament.TrySelectTeam(command.Match, peer.Index, host, command.Team))
                    PublishMenu();
                return;
            }
            if (command.Action != CoopTournamentAction.Fight && command.Action != CoopTournamentAction.Watch)
                return;
            if (!_tournament.TryStart(command.Match, host))
                return;

            try
            {
                if (command.Action == CoopTournamentAction.Fight)
                {
                    foreach (NetworkCommunicator ready in GameNetwork.NetworkPeers)
                    {
                        if (ready.IsServerPeer || !ready.IsConnectionActive || !ready.IsSynchronized)
                            continue;
                        int seat = _tournament.SeatFor(ready.Index, IsHost(ready));
                        if (seat != 0 && ready.GetComponent<MissionPeer>() != null)
                            _participants.Add(seat, ready);
                    }
                }
                SpawnMatch();
                PublishMenu();
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
        }

        internal void OnPeerLeaving(NetworkCommunicator peer)
        {
            if (_tournament.Running)
            {
                int seat = _participants.FirstOrDefault(binding => ReferenceEquals(binding.Value, peer)).Key;
                if (seat != 0 && _participants.Remove(seat))
                {
                    try { ReleaseAgent(peer); }
                    catch (Exception ex) { ModLogger.Error("Tournament peer release failed.", ex); }
                }
            }
            if (_tournament.Release(peer.Index) && !_tournament.Running)
                PublishMenu();
        }

        private void SpawnMatch()
        {
            CoopTournamentMatch match = _tournament.CurrentMatch;
            for (int teamIndex = 0; teamIndex < match.Teams.Length; teamIndex++)
            {
                CoopTournamentTeam slot = match.Teams[teamIndex];
                Team team = _teams[slot.Color];
                for (int index = 0; index < slot.ParticipantIds.Length; index++)
                {
                    int seat = slot.ParticipantIds[index];
                    _participants.TryGetValue(seat, out NetworkCommunicator peer);
                    SpawnFighter(seat, team, peer, match.WeaponCodes[index], _spawnPoints[teamIndex], index);
                }
            }

            foreach (Agent agent in _fighters.Keys.Where(agent => agent.IsAIControlled))
            {
                agent.WieldInitialWeapons(Agent.WeaponWieldActionType.Instant, Equipment.InitialWeaponEquipPreference.Any);
                agent.SetAutomaticTargetSelection(true);
                agent.ForceAiBehaviorSelection();
            }
        }

        private void SpawnFighter(int seat, Team team, NetworkCommunicator peer, string weaponCode, MatrixFrame frame, int index)
        {
            CoopTournamentParticipant participant = _tournament.Opening.Participants[seat - 1];
            Equipment equipment = Equipment.CreateFromEquipmentCode(weaponCode);
            Equipment armor = Equipment.CreateFromEquipmentCode(participant.ArmorCode);
            if (equipment == null || armor == null || !BodyProperties.FromString(participant.Body, out BodyProperties body) ||
                !Enumerable.Range(0, 4).Any(slot => equipment.GetEquipmentFromSlot((EquipmentIndex)slot).Item != null))
                throw new InvalidOperationException("The captured fighter data cannot be loaded.");
            for (int slot = 5; slot < 10; slot++)
            {
                var armorSlot = (EquipmentIndex)slot;
                EquipmentElement item = armor.GetEquipmentFromSlot(armorSlot);
                if (item.Item != null)
                    equipment.AddEquipmentToSlotWithoutAgent(armorSlot, item);
            }
            frame.rotation.OrthonormalizeAccordingToForwardAndKeepUpAsZAxis();
            frame.Strafe((index - 1.5f) * 1.6f);
            Vec3 position = frame.origin;
            Vec2 direction = frame.rotation.f.AsVec2.Normalized();
            MissionPeer missionPeer = peer?.GetComponent<MissionPeer>();
            var build = new AgentBuildData(_spawnTemplate)
                .Team(team).TroopOrigin(new BasicBattleAgentOrigin(_spawnTemplate))
                .InitialPosition(in position).InitialDirection(in direction).Equipment(equipment)
                .ClothingColor1(team.Color).IsFemale(participant.IsFemale).BodyProperties(body)
                .SpawnsIntoOwnFormation(false).SpawnsUsingOwnTroopClass(false);
            if (missionPeer != null)
            {
                SetPeerTeam(peer, missionPeer, team);
                build.MissionPeer(missionPeer).Controller(AgentControllerType.Player);
            }
            else
                build.Controller(AgentControllerType.AI);

            Agent agent = Mission.SpawnAgent(build, spawnFromAgentVisuals: false);
            if (agent == null)
                throw new InvalidOperationException("The tournament fighter did not spawn.");
            _fighters.Add(agent, seat);
            if (agent.MountAgent != null)
                _mounts.Add(agent.MountAgent);
            if (missionPeer == null)
                return;

            Mission.TakeControlOfAgent(agent);
            agent.MissionPeer = missionPeer;
            missionPeer.ControlledAgent = agent;
            missionPeer.FollowedAgent = agent;
            peer.ControlledAgent = agent;
            GameNetwork.BeginModuleEventAsServer(peer);
            GameNetwork.WriteMessage(new SetAgentOwningMissionPeer(agent.Index, peer.VirtualPlayer));
            GameNetwork.EndModuleEventAsServer();
            agent.WieldInitialWeapons(Agent.WeaponWieldActionType.Instant, Equipment.InitialWeaponEquipPreference.Any);
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            if (_failure == null && _fighters.TryGetValue(affectedAgent, out int seat) &&
                _tournament.RemoveFighter(seat) && _roundEndAt == 0)
                _roundEndAt = Mission.CurrentTime + 2f;
        }

        public override void OnMissionTick(float dt)
        {
            if (_failure != null || _roundEndAt == 0 || Mission.CurrentTime < _roundEndAt)
                return;
            _roundEndAt = 0;
            try
            {
                _tournament.Advance();
                ClearArena();
                PublishMenu();
                if (_tournament.WinnerId != 0)
                    _publishResult?.Invoke(Mission, _tournament.CreateResult());
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
        }

        private void ClearArena()
        {
            foreach (NetworkCommunicator peer in _participants.Values)
                ReleaseAgent(peer);
            _participants.Clear();
            Agent[] fighters = _fighters.Keys.ToArray();
            _fighters.Clear();
            foreach (Agent agent in fighters)
                if (agent.IsActive())
                    agent.FadeOut(true, true);
            foreach (Agent mount in _mounts)
                if (mount.IsActive())
                    mount.FadeOut(true, false);
            _mounts.Clear();
            Mission.ClearCorpses(false);
            Mission.RemoveSpawnedItemsAndMissiles();
        }

        private void ReleaseAgent(NetworkCommunicator peer)
        {
            MissionPeer missionPeer = peer.GetComponent<MissionPeer>();
            if (missionPeer == null)
                return;
            Agent agent = missionPeer.ControlledAgent;
            if (agent?.IsActive() == true)
            {
                agent.MissionPeer = null;
                agent.Controller = AgentControllerType.AI;
                agent.SetAutomaticTargetSelection(true);
            }
            missionPeer.ControlledAgent = null;
            missionPeer.FollowedAgent = null;
            peer.ControlledAgent = null;
            if (peer.IsConnectionActive && Mission.SpectatorTeam != null)
                SetPeerTeam(peer, missionPeer, Mission.SpectatorTeam);
        }

        private static void SetPeerTeam(NetworkCommunicator peer, MissionPeer missionPeer, Team team)
        {
            PeerTeamSetter.Invoke(missionPeer, new object[] { team });
            GameNetwork.BeginBroadcastModuleEvent();
            GameNetwork.WriteMessage(new SetPeerTeam(peer, team.TeamIndex));
            GameNetwork.EndBroadcastModuleEvent(GameNetwork.EventBroadcastFlags.None);
        }

        private bool IsHost(NetworkCommunicator peer) => MatchesHostIdentity(peer) &&
            !GameNetwork.NetworkPeers.Any(other => !ReferenceEquals(other, peer) && MatchesHostIdentity(other));

        private bool MatchesHostIdentity(NetworkCommunicator peer)
        {
            if (peer == null || peer.IsServerPeer || !peer.IsConnectionActive)
                return false;
            PlayerId id = peer.VirtualPlayer?.Id ?? PlayerId.Empty;
            return id.Id2 != 0 && id.ProvidedType == PlayerIdProvidedTypes.Steam &&
                id.Id2 == _tournament.Opening.HostSteamId;
        }

        internal CoopTournamentMenuState CreateMenu(NetworkCommunicator peer)
        {
            bool host = IsHost(peer);
            int seat = _tournament.SeatFor(peer.Index, host);
            bool complete = _failure != null || _tournament.WinnerId != 0;
            return new CoopTournamentMenuState
            {
                OpeningId = OpeningId,
                Match = _tournament.MatchNumber,
                CanManage = host,
                CanClose = _publishResult == null && host && complete,
                Running = _failure == null && _tournament.Running,
                Complete = complete,
                Bracket = _tournament.DescribeBracket(),
                Status = _failure ?? (complete ? "Winner: " + _tournament.Name(_tournament.WinnerId) :
                    "Round " + (_tournament.RoundIndex + 1) + " · Match " + _tournament.MatchNumber),
                Selected = seat != 0 ? _tournament.Name(seat) : string.Empty,
                FreeSeats = complete ? Array.Empty<int>() : Enumerable.Range(0, _tournament.CurrentMatch.Teams.Length)
                    .Select(_tournament.FreeSeats).ToArray()
            };
        }

        private void PublishMenu() => Mission.GetMissionBehavior<CoopTournamentMenuNetwork>()?.PublishMenu();

        private void Fail(Exception ex)
        {
            _failure = "The tournament stopped because the arena data could not be applied.";
            ModLogger.Error("Tournament arena stopped.", ex);
            try { ClearArena(); }
            catch (Exception cleanup) { ModLogger.Error("Tournament arena cleanup failed.", cleanup); }
            PublishMenu();
        }
    }
}
