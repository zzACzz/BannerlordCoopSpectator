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
        private readonly Dictionary<string, string> _networkCodes = new Dictionary<string, string>();
        private readonly HashSet<string> _missingItems = new HashSet<string>();
        private BasicCharacterObject _spawnTemplate;
        private float _roundEndAt;
        private bool _closeRequested;
        // The final is decided but the host is still on the result screen; the campaign receives it on leave.
        private bool _resultPending;
        private string _failure;
        private int _audienceSeed;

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
            PublishPendingResult("mission end");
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
                if (!host || (_tournament.WinnerId == 0 && _failure == null))
                    return;
                if (_publishResult == null)
                {
                    _closeRequested = true;
                    Mission.GetMissionBehavior<MissionLobbyComponent>()?.SetStateEndingAsServer();
                }
                else if (_resultPending)
                {
                    // As in the campaign, the host leaves the result screen himself.
                    _closeRequested = true;
                    try
                    {
                        _resultPending = false;
                        _publishResult.Invoke(Mission, _tournament.CreateResult());
                    }
                    catch (Exception ex)
                    {
                        Fail(ex);
                    }
                }
                return;
            }
            if (_failure != null)
                return;
            if (command.Action == CoopTournamentAction.SelectTeam || command.Action == CoopTournamentAction.SelectSeat)
            {
                if (command.Action == CoopTournamentAction.SelectSeat
                        ? _tournament.TrySelectSeat(command.Match, peer.Index, host, command.Team)
                        : _tournament.TrySelectTeam(command.Match, peer.Index, host, command.Team))
                    PublishMenu();
                return;
            }
            if (command.Action == CoopTournamentAction.PlaceBet)
            {
                if (_tournament.TryPlaceBet(command.Match, host, command.Team))
                    PublishMenu();
                return;
            }
            if (command.Action == CoopTournamentAction.SkipRound || command.Action == CoopTournamentAction.SkipAll ||
                command.Action == CoopTournamentAction.Leave)
            {
                bool leave = command.Action == CoopTournamentAction.Leave;
                // As in the campaign, a match the hero can still fight is never skipped; leaving forfeits it.
                if (!host || _tournament.Running || _tournament.CurrentMatch == null || (!leave && _tournament.HeroInCurrentMatch))
                    return;
                try
                {
                    do
                    {
                        if (!_tournament.TrySimulate(_tournament.MatchNumber, true, SimulationPower, MBRandom.RandomInt))
                            throw new InvalidOperationException("The match could not be simulated.");
                    }
                    while (_tournament.CurrentMatch != null && (leave ||
                        (command.Action == CoopTournamentAction.SkipAll && !_tournament.HeroInCurrentMatch)));
                    // Leaving already is the host's decision to go; a skipped final waits on the result screen.
                    _resultPending = _tournament.WinnerId != 0 && _publishResult != null && !leave;
                    PublishMenu();
                    if (_tournament.WinnerId != 0)
                    {
                        if (_publishResult != null)
                        {
                            if (leave)
                                _publishResult.Invoke(Mission, _tournament.CreateResult());
                        }
                        else if (leave)
                        {
                            _closeRequested = true;
                            Mission.GetMissionBehavior<MissionLobbyComponent>()?.SetStateEndingAsServer();
                        }
                    }
                }
                catch (Exception ex)
                {
                    Fail(ex);
                }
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
            // The result must reach the campaign even when the host never presses the leave button.
            if (_resultPending && !GameNetwork.NetworkPeers.Any(other => !ReferenceEquals(other, peer) && MatchesHostIdentity(other)))
                PublishPendingResult("host left");
        }

        private void PublishPendingResult(string reason)
        {
            if (!_resultPending)
                return;
            _resultPending = false;
            try
            {
                _publishResult.Invoke(Mission, _tournament.CreateResult());
            }
            catch (Exception ex)
            {
                ModLogger.Error("Tournament result could not be published on " + reason + ".", ex);
            }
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
                // Same as the campaign tournament: fighters start alarmed.
                agent.SetWatchState(Agent.WatchState.Alarmed);
                agent.SetAutomaticTargetSelection(true);
                agent.ForceAiBehaviorSelection();
            }
        }

        // Port of CharacterObject.GetSimulationAttackPower for the fighter's match
        // equipment (captured weapons plus captured armor) and captured skills.
        private float[] SimulationPower(int seat)
        {
            CoopTournamentMatch match = _tournament.CurrentMatch;
            CoopTournamentTeam slot = match.Teams.First(team => team.ParticipantIds.Contains(seat));
            CoopTournamentParticipant participant = _tournament.Opening.Participants[seat - 1];
            Equipment equipment = Equipment.CreateFromEquipmentCode(NetworkCode(match.WeaponCodes[Array.IndexOf(slot.ParticipantIds, seat)]));
            Equipment armor = Equipment.CreateFromEquipmentCode(NetworkCode(participant.ArmorCode));
            if (equipment == null || armor == null)
                throw new InvalidOperationException("The captured fighter data cannot be loaded.");
            for (int index = 5; index < 10; index++)
            {
                EquipmentElement item = armor.GetEquipmentFromSlot((EquipmentIndex)index);
                if (item.Item != null)
                    equipment.AddEquipmentToSlotWithoutAgent((EquipmentIndex)index, item);
            }
            float Factor(SkillObject skill)
            {
                if (skill == null)
                    return 1f;
                int index = Array.IndexOf(CoopTournamentOpening.SkillIds, skill.StringId);
                return 0.3f + (index < 0 ? 0 : participant.Skills[index]) / 300f * 0.7f;
            }
            float armorSum = equipment.GetArmArmorSum() + equipment.GetHeadArmorSum() + equipment.GetHumanBodyArmorSum() + equipment.GetLegArmorSum();
            float defence = armorSum * armorSum / equipment.GetTotalWeightOfArmor(true) * 10f + 4000f;
            // Unarmored fighters divide by zero in the native formula; keep the base value instead of NaN.
            if (float.IsNaN(defence) || float.IsInfinity(defence))
                defence = 4000f;
            float best = 0f;
            for (int index = 0; index < 5; index++)
            {
                ItemObject item = equipment[(EquipmentIndex)index].Item;
                if (item == null)
                    continue;
                float value = Factor(item.RelevantSkill) * item.Effectiveness;
                if (item.PrimaryWeapon?.IsShield == true)
                    defence += value * 10f;
                else
                    best = Math.Max(best, value);
            }
            float mount = 0f;
            for (int index = 10; index <= 11; index++)
            {
                ItemObject item = equipment[(EquipmentIndex)index].Item;
                if (item != null)
                    mount += item.Effectiveness;
            }
            mount *= Factor(equipment[EquipmentIndex.Horse].Item?.RelevantSkill);
            return new[] { best + mount * 2.5f, defence + mount * 5f };
        }

        private void SpawnFighter(int seat, Team team, NetworkCommunicator peer, string weaponCode, MatrixFrame frame, int index)
        {
            CoopTournamentParticipant participant = _tournament.Opening.Participants[seat - 1];
            Equipment equipment = Equipment.CreateFromEquipmentCode(NetworkCode(weaponCode));
            Equipment armor = Equipment.CreateFromEquipmentCode(NetworkCode(participant.ArmorCode));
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
                build.MissionPeer(missionPeer);
            }
            else
                build.Controller(AgentControllerType.AI);

            Agent agent = Mission.SpawnAgent(build, spawnFromAgentVisuals: false);
            if (agent == null)
                throw new InvalidOperationException("The tournament fighter did not spawn.");
            _fighters.Add(agent, seat);
            if (agent.MountAgent != null)
                _mounts.Add(agent.MountAgent);
            // Campaign skills, attributes, health and perks; without it every fighter has the template's stats.
            CoopTournamentFighterProfile profile = CoopTournamentFighterProfile.From(participant, agent.Index);
            if (profile != null)
                CoopMissionSpawnLogic.RegisterTournamentCombatProfile(agent, profile.ToEntry());
            if (missionPeer == null)
                return;

            // No Controller(Player) here: on the server that marks the agent as driven by the server itself.
            agent.AddComponent(new MPPerksAgentComponent(agent));
            agent.MountAgent?.UpdateAgentProperties();
            missionPeer.ControlledAgent = agent;
            missionPeer.FollowedAgent = agent;
            // The spawn already bound the agent; a second native assignment of the same agent unbinds the peer.
            if (!ReferenceEquals(peer.ControlledAgent, agent))
                peer.ControlledAgent = agent;
            agent.MissionPeer = missionPeer;
            GameNetwork.BeginModuleEventAsServer(peer.VirtualPlayer);
            GameNetwork.WriteMessage(new SetAgentOwningMissionPeer(agent.Index, peer.VirtualPlayer));
            GameNetwork.EndModuleEventAsServer();
            missionPeer.SpawnCountThisRound++;
            missionPeer.HasSpawnedAgentVisuals = false;
            MPPerkObject.GetPerkHandler(missionPeer)?.OnEvent(MPPerkCondition.PerkEventFlags.SpawnEnd);
            agent.WieldInitialWeapons(Agent.WeaponWieldActionType.Instant, Equipment.InitialWeaponEquipPreference.Any);
            Mission.GetMissionBehavior<CoopTournamentMenuNetwork>()?.SendFighterProfile(peer, profile);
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
                _resultPending = _tournament.WinnerId != 0 && _publishResult != null;
                PublishMenu();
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
            {
                // Agent indices are reused by the next match.
                CoopMissionSpawnLogic.ForgetTournamentCombatProfile(Mission, agent.Index);
                if (agent.IsActive())
                    agent.FadeOut(true, true);
            }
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

        private string[] _portraits;

        // Portrait codes are built once from the captured body and armor. A
        // fighter whose data cannot be read keeps an empty (hidden) portrait.
        private CoopTournamentScreenState CreateScreen()
        {
            CoopTournamentOpening opening = _tournament.Opening;
            if (_portraits == null)
                _portraits = opening.Participants.Select(participant =>
                {
                    try
                    {
                        return BodyProperties.FromString(participant.Body, out BodyProperties body)
                            ? CharacterCode.CreateFrom(NetworkCode(participant.ArmorCode), body, participant.IsFemale, false,
                                0xFFFFFFFF, 0xFFFFFFFF, FormationClass.Infantry, 0).Code ?? string.Empty
                            : string.Empty;
                    }
                    catch (Exception) { return string.Empty; }
                }).ToArray();
            int winnerId = _tournament.WinnerId;
            CoopTournamentParticipant winner = winnerId >= 1 && winnerId <= opening.Participants.Length
                ? opening.Participants[winnerId - 1] : null;
            return new CoopTournamentScreenState
            {
                HeroId = opening.HostParticipantId, Round = _tournament.RoundIndex, WinnerId = winnerId,
                PrizeId = opening.PrizeId ?? string.Empty, PrizeName = string.Empty,
                Names = Enumerable.Range(1, opening.Participants.Length).Select(_tournament.Name).ToArray(),
                Portraits = _portraits, Rounds = _tournament.DescribeRounds(),
                WinnerBody = winner?.Body, WinnerArmor = NetworkCode(winner?.ArmorCode), WinnerFemale = winner?.IsFemale == true
            };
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
                CanClose = host && complete && (_publishResult == null || _resultPending),
                CanSkip = host && _failure == null && !complete && !_tournament.Running && !_tournament.HeroInCurrentMatch,
                CanLeave = host && _failure == null && !complete && !_tournament.Running,
                Bet = !host || complete ? null : new CoopTournamentBetState
                {
                    Odd = _tournament.BetOdd, Betted = _tournament.Betted, Expected = _tournament.Expected,
                    Gold = _tournament.Opening.HeroGold - _tournament.Betted, Maximum = _tournament.MaximumBetNow,
                    CanBet = _tournament.CanBet
                },
                Running = _failure == null && _tournament.Running,
                Complete = complete,
                Bracket = _tournament.DescribeBracket(),
                Status = _failure ?? (complete ? "Winner: " + _tournament.Name(_tournament.WinnerId) :
                    "Round " + (_tournament.RoundIndex + 1) + " · Match " + _tournament.MatchNumber),
                Selected = seat != 0 ? _tournament.Name(seat) : string.Empty,
                FreeSeats = complete ? Array.Empty<int>() : Enumerable.Range(0, _tournament.CurrentMatch.Teams.Length)
                    .Select(_tournament.FreeSeats).ToArray(),
                Seats = complete ? Array.Empty<CoopTournamentSeatState>() : _tournament.DescribeSeats(peer.Index, host),
                Screen = CreateScreen(),
                Fighters = _fighters.Where(fighter => fighter.Key.IsActive())
                    .Select(fighter => new CoopTournamentFighterName { Agent = fighter.Key.Index, Name = _tournament.Name(fighter.Value) })
                    .ToArray()
            };
        }

        internal CoopTournamentAudienceState CreateAudience()
        {
            CoopTournamentOpening opening = _tournament.Opening;
            if (opening.Audience == null || opening.Audience.Length == 0)
                return null;
            if (_audienceSeed == 0)
                _audienceSeed = MBRandom.RandomInt(1, int.MaxValue);
            return new CoopTournamentAudienceState
            {
                Seed = _audienceSeed,
                Color1 = opening.AudienceColor1,
                Color2 = opening.AudienceColor2,
                Looks = opening.Audience.Select(look => new CoopTournamentAudienceLookState
                {
                    Body = look.Body, Female = look.IsFemale, Armor = NetworkCode(look.ArmorCode), Weight = look.Weight
                }).ToArray()
            };
        }

        // Campaign item ids are unknown to the multiplayer game; both sides load
        // the same items under mirror ids. Unresolvable items are reported once.
        private string NetworkCode(string code)
        {
            if (string.IsNullOrEmpty(code))
                return code;
            if (_networkCodes.TryGetValue(code, out string cached))
                return cached;
            string[] parts = code.Split('+');
            for (int index = 0; index < parts.Length; index++)
            {
                string part = parts[index];
                int first = part.IndexOf('-'), last = part.LastIndexOf('-');
                if (first < 0 || last <= first)
                    continue;
                string id = part.Substring(first + 1, last - first - 1);
                if (id.Length == 0 || id[0] == '@' || MBObjectManager.Instance.GetObject<ItemObject>(id) != null)
                    continue;
                if (ExactCampaignRuntimeItemRegistry.TryResolvePreloadedMirrorItem(id, out string mirror, out string reason))
                    parts[index] = part.Substring(0, first + 1) + mirror + part.Substring(last);
                else if (_missingItems.Add(id))
                    ModLogger.Warn("Tournament arena: item has no network counterpart. " + reason);
            }
            return _networkCodes[code] = string.Join("+", parts);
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
