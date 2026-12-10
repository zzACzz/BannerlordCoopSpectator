using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using Newtonsoft.Json;
using TaleWorlds.Core;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.Network.Messages;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed class CoopTournamentMenuState
    {
        public string OpeningId;
        public int Match;
        public bool CanManage;
        public bool CanClose;
        public bool CanSkip;
        public bool CanLeave;
        public CoopTournamentBetState Bet;
        public bool Running;
        public bool Complete;
        public string[] Bracket;
        public string Status;
        public string Selected;
        public int[] FreeSeats;
        public CoopTournamentSeatState[] Seats;
        public CoopTournamentScreenState Screen;
        // Fighters in the arena: every one is spawned from the same troop template, so clients need the real names.
        public CoopTournamentFighterName[] Fighters;
    }

    // Townsfolk for the arena stands; every client builds the same crowd from the seed.
    internal sealed class CoopTournamentAudienceState
    {
        public int Seed;
        public uint Color1;
        public uint Color2;
        public CoopTournamentAudienceLookState[] Looks;

        internal bool IsUsable() =>
            Looks != null && Looks.Length >= 1 && Looks.Length <= CoopTournamentOpening.MaximumAudienceLooks &&
            Looks.All(look => look != null && !string.IsNullOrWhiteSpace(look.Body) && look.Body.Length <= 1024 &&
                look.Armor != null && look.Armor.Length <= 1024 && look.Weight > 0f && look.Weight <= 1f);
    }

    internal sealed class CoopTournamentAudienceLookState
    {
        public string Body;
        public bool Female;
        public string Armor;
        public float Weight;
    }

    internal sealed class CoopTournamentFighterName
    {
        public int Agent;
        public string Name;
    }

    // Campaign stats of one arena fighter; the server registers it for every fighter, a client for its own.
    internal sealed class CoopTournamentFighterProfile
    {
        public int Agent;
        public bool Hero;
        // CoopTournamentOpening.SkillIds order.
        public int[] Skills;
        public int Athletics;
        public int Vigor;
        public int Control;
        public int Endurance;
        public int Hp;
        public string[] Perks;

        internal static CoopTournamentFighterProfile From(CoopTournamentParticipant participant, int agentIndex)
        {
            // Captures made before the profile fields existed carry neither value: keep template stats then.
            if (participant?.Skills == null || participant.Athletics <= 0 && participant.HitPoints <= 0)
                return null;
            return new CoopTournamentFighterProfile
            {
                Agent = agentIndex,
                Hero = participant.IsHero,
                Skills = participant.Skills,
                Athletics = participant.Athletics,
                Vigor = participant.Vigor,
                Control = participant.Control,
                Endurance = participant.Endurance,
                Hp = participant.HitPoints,
                Perks = participant.PerkIds
            };
        }

        internal bool IsUsable()
        {
            bool Bounded(int value) => value >= 0 && value <= 4096;
            return Agent >= 0 && Skills?.Length == CoopTournamentOpening.SkillIds.Length && Skills.All(Bounded) &&
                Bounded(Athletics) && Bounded(Vigor) && Bounded(Control) && Bounded(Endurance) && Bounded(Hp) &&
                (Perks == null || Perks.Length <= CoopTournamentOpening.MaximumPerks &&
                    Perks.All(id => !string.IsNullOrWhiteSpace(id) && id.Length <= 64));
        }

        internal RosterEntryState ToEntry() => new RosterEntryState
        {
            EntryId = "tournament|" + Agent,
            IsHero = Hero,
            SkillOneHanded = Skills[0],
            SkillTwoHanded = Skills[1],
            SkillPolearm = Skills[2],
            SkillBow = Skills[3],
            SkillCrossbow = Skills[4],
            SkillThrowing = Skills[5],
            SkillRiding = Skills[6],
            SkillAthletics = Athletics,
            AttributeVigor = Vigor,
            AttributeControl = Control,
            AttributeEndurance = Endurance,
            BaseHitPoints = Hp,
            PerkIds = Perks?.ToList() ?? new List<string>()
        };
    }

    internal sealed class CoopTournamentMenuNetwork : MissionNetwork
    {
        private const int MaxProfileChunks = 32;
        private readonly HashSet<NetworkCommunicator> _pendingMenus = new HashSet<NetworkCommunicator>();
        private int _revision = 1;
        private int _incomingRevision;
        private byte[][] _chunks;
        private int _receivedChunks;
        private int _profileRevision = 1;
        private int _incomingProfileRevision;
        private byte[][] _profileChunks;
        private int _receivedProfileChunks;
        private CoopTournamentFighterProfile _pendingProfile;
        private float _pendingProfileDeadline;
        private int _clientProfileAgent = -1;
        private static readonly FieldInfo AgentNameField =
            typeof(Agent).GetField("_name", BindingFlags.Instance | BindingFlags.NonPublic);
        private static bool _agentNameFieldMissingLogged;
        private List<CoopTournamentFighterName> _pendingNames;
        private float _pendingNamesDeadline;
        private byte[][] _audienceChunks;
        private int _receivedAudienceChunks;

        internal CoopTournamentAudienceState ClientAudience { get; private set; }

        internal CoopTournamentMenuState ClientMenu { get; private set; }

        // Present only in tournament arenas, on the server and on every client.
        public override void OnBehaviorInitialize()
        {
            base.OnBehaviorInitialize();
            CoopSpectator.MissionModels.CoopCampaignDerivedAgentStatCalculateModel.SetTournamentMission(Mission, true);
        }

        public override void OnRemoveBehavior()
        {
            CoopSpectator.MissionModels.CoopCampaignDerivedAgentStatCalculateModel.SetTournamentMission(Mission, false);
            base.OnRemoveBehavior();
        }

        protected override void AddRemoveMessageHandlers(GameNetwork.NetworkMessageHandlerRegistererContainer registerer)
        {
            if (GameNetwork.IsServer)
                registerer.RegisterBaseHandler<CoopTournamentCommandMessage>(ReceiveCommand);
            if (GameNetwork.IsClient)
                registerer.RegisterBaseHandler<CoopTournamentMenuChunkMessage>(ReceiveMenu);
        }

        internal void SendCommand(CoopTournamentAction action, int match, int team)
        {
            if (!GameNetwork.IsClient || ClientMenu?.Match != match || GameNetwork.MyPeer?.IsSynchronized != true)
                return;
            GameNetwork.BeginModuleEventAsClient();
            GameNetwork.WriteMessage(new CoopTournamentCommandMessage(action, match, team));
            GameNetwork.EndModuleEventAsClient();
        }

        private bool ReceiveCommand(NetworkCommunicator peer, GameNetworkMessage raw)
        {
            if (peer?.IsSynchronized == true && peer.IsConnectionActive)
                Mission.GetMissionBehavior<CoopTournamentArena>()?.HandleCommand(peer, (CoopTournamentCommandMessage)raw);
            return true;
        }

        protected override void HandleNewClientAfterSynchronized(NetworkCommunicator peer)
        {
            base.HandleNewClientAfterSynchronized(peer);
            if (GameNetwork.IsServer && peer != null && !peer.IsServerPeer)
                _pendingMenus.Add(peer);
        }

        public override void OnMissionTick(float dt)
        {
            if (_pendingProfile != null)
                ApplyPendingProfile();
            if (_pendingNames != null)
                ApplyPendingNames();
            if (_pendingMenus.Count == 0)
                return;
            foreach (NetworkCommunicator peer in _pendingMenus.Where(peer => peer.IsSynchronized).ToArray())
            {
                _pendingMenus.Remove(peer);
                SendMenu(peer);
                SendAudience(peer);
            }
        }

        // Decoration only: an oversized or missing audience is skipped, never an error.
        private void SendAudience(NetworkCommunicator peer)
        {
            if (peer == null || peer.IsServerPeer || !peer.IsConnectionActive || !peer.IsSynchronized)
                return;
            CoopTournamentAudienceState state = Mission.GetMissionBehavior<CoopTournamentArena>()?.CreateAudience();
            if (state == null)
                return;
            byte[] bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(state));
            int count = (bytes.Length + CoopTournamentMenuChunkMessage.ChunkBytes - 1) / CoopTournamentMenuChunkMessage.ChunkBytes;
            if (count <= CoopTournamentMenuChunkMessage.MaxChunks)
                SendChunks(peer, CoopTournamentMenuChunkMessage.AudienceKind, 1, bytes, count);
        }

        private void ReceiveAudience(CoopTournamentMenuChunkMessage message)
        {
            if (ClientAudience != null)
                return;
            if (_audienceChunks == null)
            {
                _audienceChunks = new byte[message.Count][];
                _receivedAudienceChunks = 0;
            }
            if (_audienceChunks.Length != message.Count || _audienceChunks[message.Index] != null)
                return;
            _audienceChunks[message.Index] = message.Data;
            if (++_receivedAudienceChunks != _audienceChunks.Length)
                return;

            try
            {
                var state = JsonConvert.DeserializeObject<CoopTournamentAudienceState>(
                    Encoding.UTF8.GetString(_audienceChunks.SelectMany(chunk => chunk).ToArray()));
                if (state?.IsUsable() == true)
                    ClientAudience = state;
            }
            catch (JsonException ex)
            {
                ModLogger.Error("Tournament audience was malformed.", ex);
            }
            finally
            {
                _audienceChunks = null;
            }
        }

        protected override void HandleEarlyPlayerDisconnect(NetworkCommunicator peer)
        {
            if (GameNetwork.IsServer && peer != null)
            {
                _pendingMenus.Remove(peer);
                Mission.GetMissionBehavior<CoopTournamentArena>()?.OnPeerLeaving(peer);
            }
            base.HandleEarlyPlayerDisconnect(peer);
        }

        internal void PublishMenu()
        {
            _revision++;
            foreach (NetworkCommunicator peer in GameNetwork.NetworkPeers)
                SendMenu(peer);
        }

        private void SendMenu(NetworkCommunicator peer)
        {
            if (peer == null || peer.IsServerPeer || !peer.IsConnectionActive || !peer.IsSynchronized)
                return;
            var arena = Mission.GetMissionBehavior<CoopTournamentArena>();
            CoopTournamentMenuState state = arena?.CreateMenu(peer);
            if (state == null)
                return;
            byte[] bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(state));
            int chunkSize = CoopTournamentMenuChunkMessage.ChunkBytes;
            int count = (bytes.Length + chunkSize - 1) / chunkSize;
            if (count > CoopTournamentMenuChunkMessage.MaxChunks && state.Screen != null)
            {
                // Portraits are decoration: the choices must always arrive.
                state.Screen = null;
                bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(state));
                count = (bytes.Length + chunkSize - 1) / chunkSize;
            }
            if (count > CoopTournamentMenuChunkMessage.MaxChunks)
                return;
            SendChunks(peer, CoopTournamentMenuChunkMessage.MenuKind, _revision, bytes, count);
        }

        private static void SendChunks(NetworkCommunicator peer, int kind, int revision, byte[] bytes, int count)
        {
            int chunkSize = CoopTournamentMenuChunkMessage.ChunkBytes;
            for (int index = 0; index < count; index++)
            {
                int length = Math.Min(chunkSize, bytes.Length - index * chunkSize);
                GameNetwork.BeginModuleEventAsServer(peer);
                GameNetwork.WriteMessage(new CoopTournamentMenuChunkMessage(kind, revision, index, count, bytes, length));
                GameNetwork.EndModuleEventAsServer();
            }
        }

        // Server: the owner predicts its own movement, so it needs the same profile the server applied.
        internal void SendFighterProfile(NetworkCommunicator peer, CoopTournamentFighterProfile profile)
        {
            if (!GameNetwork.IsServer || profile == null || peer == null || peer.IsServerPeer || !peer.IsConnectionActive)
                return;
            byte[] bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(profile));
            int count = (bytes.Length + CoopTournamentMenuChunkMessage.ChunkBytes - 1) / CoopTournamentMenuChunkMessage.ChunkBytes;
            if (count > MaxProfileChunks)
            {
                // Perks are the only unbounded part; skills and health must still arrive.
                profile.Perks = null;
                bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(profile));
                count = (bytes.Length + CoopTournamentMenuChunkMessage.ChunkBytes - 1) / CoopTournamentMenuChunkMessage.ChunkBytes;
            }
            SendChunks(peer, CoopTournamentMenuChunkMessage.FighterProfileKind, ++_profileRevision, bytes, count);
        }

        private void ReceiveFighterProfile(CoopTournamentMenuChunkMessage message)
        {
            if (message.Count > MaxProfileChunks || message.Revision < _incomingProfileRevision)
                return;
            if (message.Revision > _incomingProfileRevision)
            {
                _incomingProfileRevision = message.Revision;
                _profileChunks = new byte[message.Count][];
                _receivedProfileChunks = 0;
            }
            if (_profileChunks == null || _profileChunks.Length != message.Count || _profileChunks[message.Index] != null)
                return;
            _profileChunks[message.Index] = message.Data;
            if (++_receivedProfileChunks != _profileChunks.Length)
                return;

            try
            {
                var profile = JsonConvert.DeserializeObject<CoopTournamentFighterProfile>(
                    Encoding.UTF8.GetString(_profileChunks.SelectMany(chunk => chunk).ToArray()));
                if (profile?.IsUsable() != true)
                    return;
                _pendingProfile = profile;
                _pendingProfileDeadline = Mission.CurrentTime + 5f;
                ApplyPendingProfile();
            }
            catch (JsonException ex)
            {
                ModLogger.Error("Tournament fighter profile was malformed.", ex);
            }
            finally
            {
                _profileChunks = null;
            }
        }

        // The agent is created by an earlier reliable message; the short retry only covers a late creation.
        private void ApplyPendingProfile()
        {
            CoopTournamentFighterProfile profile = _pendingProfile;
            Agent agent = Mission.FindAgentWithIndex(profile.Agent);
            if (agent == null || !agent.IsActive() || !agent.IsHuman)
            {
                if (Mission.CurrentTime > _pendingProfileDeadline)
                    _pendingProfile = null;
                return;
            }
            _pendingProfile = null;
            if (_clientProfileAgent >= 0 && _clientProfileAgent != agent.Index)
                CoopMissionSpawnLogic.ForgetTournamentCombatProfile(Mission, _clientProfileAgent);
            _clientProfileAgent = agent.Index;
            CoopMissionSpawnLogic.RegisterTournamentCombatProfile(agent, profile.ToEntry());
            CoopTournamentJoinTrace.Log("fighter profile applied agent=" + agent.Index + " hero=" + profile.Hero +
                " athletics=" + profile.Athletics + " hp=" + profile.Hp + " perks=" + (profile.Perks?.Length ?? 0));
        }

        private static bool AreUsableFighterNames(CoopTournamentFighterName[] fighters) =>
            fighters.Length <= CoopTournamentOpening.ParticipantCount && fighters.All(fighter =>
                fighter != null && fighter.Agent >= 0 && fighter.Agent <= 2046 &&
                !string.IsNullOrWhiteSpace(fighter.Name) && fighter.Name.Length <= 64);

        // The kill feed and the damage report read Agent.Name; a player's fighter keeps the player's name natively.
        private void ApplyPendingNames()
        {
            if (AgentNameField == null)
            {
                if (!_agentNameFieldMissingLogged)
                {
                    _agentNameFieldMissingLogged = true;
                    ModLogger.Error("Tournament fighter names are unavailable: Agent._name was not found.", null);
                }
                _pendingNames = null;
                return;
            }
            for (int index = _pendingNames.Count - 1; index >= 0; index--)
            {
                CoopTournamentFighterName fighter = _pendingNames[index];
                Agent agent = Mission.FindAgentWithIndex(fighter.Agent);
                if (agent == null || !agent.IsActive() || !agent.IsHuman)
                    continue;
                AgentNameField.SetValue(agent, new TextObject("{=!}" + fighter.Name));
                _pendingNames.RemoveAt(index);
            }
            if (_pendingNames.Count == 0 || Mission.CurrentTime > _pendingNamesDeadline)
                _pendingNames = null;
        }

        public override void OnAgentRemoved(Agent affectedAgent, Agent affectorAgent, AgentState agentState, KillingBlow blow)
        {
            // Agent indices are reused between matches: a stale profile must not reach the next owner of the index.
            if (GameNetwork.IsClient && affectedAgent != null && affectedAgent.Index == _clientProfileAgent)
            {
                CoopMissionSpawnLogic.ForgetTournamentCombatProfile(Mission, _clientProfileAgent);
                _clientProfileAgent = -1;
            }
        }

        private static bool IsUsableScreen(CoopTournamentScreenState screen)
        {
            int count = CoopTournamentOpening.ParticipantCount;
            return screen?.Names != null && screen.Portraits != null && screen.Names.Length == count &&
                screen.Portraits.Length == count && screen.Rounds != null && screen.Rounds.Length <= 4 &&
                screen.Rounds.All(round => round != null && round.Length <= 8 && round.All(match =>
                    match?.Teams != null && match.Teams.Length <= 4 && match.State >= 0 && match.State <= 3 &&
                    match.Teams.All(team => team?.Ids != null && team.Ids.Length <= 8 && team.Capacity >= 0 && team.Capacity <= 8 &&
                        team.Ids.All(id => id >= 1 && id <= count))));
        }

        private void ReceiveMenu(GameNetworkMessage raw)
        {
            var message = (CoopTournamentMenuChunkMessage)raw;
            if (message.Kind == CoopTournamentMenuChunkMessage.FighterProfileKind)
            {
                ReceiveFighterProfile(message);
                return;
            }
            if (message.Kind == CoopTournamentMenuChunkMessage.AudienceKind)
            {
                ReceiveAudience(message);
                return;
            }
            if (message.Revision < _incomingRevision)
                return;
            if (message.Revision > _incomingRevision)
            {
                _incomingRevision = message.Revision;
                _chunks = new byte[message.Count][];
                _receivedChunks = 0;
            }
            if (_chunks == null || _chunks.Length != message.Count || _chunks[message.Index] != null)
                return;
            _chunks[message.Index] = message.Data;
            if (++_receivedChunks != _chunks.Length)
                return;

            try
            {
                if (CoopTournamentJoinTrace.Enabled)
                    CoopTournamentJoinTrace.Log("menu assembled revision=" + message.Revision + " chunks=" + _chunks.Length +
                        " bytes=" + _chunks.Sum(chunk => chunk.Length));
                var state = JsonConvert.DeserializeObject<CoopTournamentMenuState>(
                    Encoding.UTF8.GetString(_chunks.SelectMany(chunk => chunk).ToArray()));
                if (CoopTournamentJoinTrace.Enabled)
                    CoopTournamentJoinTrace.Log("menu parsed null=" + (state == null) + " match=" + state?.Match +
                        " opening=" + state?.OpeningId + " bracket=" + state?.Bracket?.Length + " freeSeats=" + state?.FreeSeats?.Length +
                        " seats=" + state?.Seats?.Length + " screen=" + (state?.Screen != null));
                if (state?.Match >= 1 && state.Match <= 15 && Guid.TryParseExact(state.OpeningId, "N", out _) &&
                    state.Bracket?.Length > 0 &&
                    state.FreeSeats != null && state.FreeSeats.Length <= 4 &&
                    (state.Seats == null || state.Seats.Length <= CoopTournamentOpening.ParticipantCount &&
                     state.Seats.All(seat => seat != null && seat.Team >= 0 && seat.Team < 4 && seat.Id >= 1 &&
                         seat.Id <= CoopTournamentOpening.ParticipantCount && seat.Owner >= 0 && seat.Owner <= 2)))
                {
                    if (!IsUsableScreen(state.Screen))
                        state.Screen = null;
                    if (state.Fighters != null && !AreUsableFighterNames(state.Fighters))
                        state.Fighters = null;
                    ClientMenu = state;
                    // Agent indices are reused between matches: only the newest list may be applied.
                    _pendingNames = state.Running && state.Fighters?.Length > 0 ? state.Fighters.ToList() : null;
                    _pendingNamesDeadline = Mission.CurrentTime + 5f;
                    if (_pendingNames != null)
                        ApplyPendingNames();
                    CoopTournamentJoinTrace.Log("menu accepted screen=" + (state.Screen != null));
                }
                else
                    CoopTournamentJoinTrace.Log("menu rejected by validation");
            }
            catch (JsonException ex)
            {
                ModLogger.Error("Tournament menu update was malformed.", ex);
            }
            catch (Exception ex) when (CoopTournamentJoinTrace.Enabled)
            {
                // Trace only: report and rethrow so behavior is unchanged.
                CoopTournamentJoinTrace.Log("menu handler failed: " + ex);
                throw;
            }
            finally
            {
                _chunks = null;
            }
        }
    }
}
