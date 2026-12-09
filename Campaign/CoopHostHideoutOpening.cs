using System;
using System.Collections.Generic;
using System.Linq;
using CoopSpectator.Infrastructure.Hideout;
using CoopSpectator.MissionBehaviors;
using CoopSpectator.Network.Messages;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.AgentOrigins;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.TroopSuppliers;
using TaleWorlds.Core;

namespace CoopSpectator.Campaign
{
    internal sealed class CoopHostHideoutOpening
    {
        private readonly (string Party, string Troop)[] _attackers;
        private readonly (string Party, string Troop)[] _defenders;
        private readonly int _nightInitialCount;
        internal string Scene { get; }
        internal bool IsNight { get; }

        internal CoopHostHideoutOpening(string scene, FlattenedTroopRoster selected, MapEvent battle, bool isNight = false)
        {
            var settlement = PlayerEncounter.EncounterSettlement ?? battle.MapEventSettlement;
            if (settlement?.IsHideout != true || battle.PlayerSide != BattleSideEnum.Attacker ||
                !CoopHideoutBossPhaseContract.IsSupportedDayHideoutSceneName(scene) ||
                scene != settlement.LocationComplex?.GetLocationWithId("hideout_center")?.GetSceneName(0))
                throw new InvalidOperationException("The native day hideout scene or side differs.");

            if (selected == null || selected.Count() == 0 ||
                selected.Any(troop => troop.Troop == null || troop.IsWounded || troop.IsKilled || troop.IsRouted))
                throw new InvalidOperationException("A healthy, explicitly selected hideout roster is required.");

            Scene = scene;
            IsNight = isNight;
            var bandits = battle.PartiesOnSide(BattleSideEnum.Defender)
                .Where(party => party.Party.IsMobile).Select(party => party.Party.MobileParty).ToList();
            if (IsNight)
            {
                var banditRoster = new FlattenedTroopRoster();
                foreach (var party in bandits)
                    banditRoster.Add(party.MemberRoster.GetTroopRoster());
                var supplier = new PartyGroupTroopSupplier(battle, BattleSideEnum.Defender, banditRoster);
                var boss = settlement.Culture.BanditBoss;
                _defenders = ReadOrigins(supplier.GetAllTroops().Where(origin =>
                    origin.Troop is CharacterObject troop && !troop.IsHero &&
                    troop != boss && troop != troop.Culture.BanditBoss));
                if (boss == null || _defenders.Length == 0 ||
                    !CoopHideoutSceneManifestRuntime.TryResolve(scene, out var manifest, out _) ||
                    !manifest.HasNightAmbushContract)
                    throw new InvalidOperationException("The night hideout boss, regular defenders or scene routes are missing.");

                // The native scene assigns one sentry to each forced route and
                // up to one optional route for every eight enemy troops.
                var routes = manifest.PatrolAreas.Select(area => area.PatrolPoints
                    .FirstOrDefault(point => CoopHideoutAmbushContract.IsSentrySpawnGroup(point.SpawnGroupTag))
                    ?.SpawnGroupTag).ToArray();
                int forced = routes.Count(CoopHideoutAmbushContract.IsForcedSentrySpawnGroup);
                int optional = routes.Count(CoopHideoutAmbushContract.IsOptionalSentrySpawnGroup);
                _nightInitialCount = forced + CoopHideoutAmbushContract.ResolveOptionalSentryRouteCount(
                    supplier.NumTroopsNotSupplied, optional);
                if (_nightInitialCount == 0)
                    throw new InvalidOperationException("The night hideout has no authored sentry routes.");

                string partyId = PartyBase.MainParty.Id;
                _attackers = new[] { (partyId, CharacterObject.PlayerCharacter.StringId) }
                    .Concat(selected.Where(troop => !troop.Troop.IsPlayerCharacter)
                        .Select(troop => (partyId, troop.Troop.StringId))).ToArray();
                return;
            }

            var priority = MapEventHelper.GetPriorityListForHideoutMission(bandits, out int firstPhase);
            // Use the same ready-roster preparation as the native opener. Copy
            // identifiers only and leave allocation to the battle runtime.
            var defenders = ReadOrigins(battle, BattleSideEnum.Defender, priority);
            int initialDefenders = CoopHideoutBossPhaseContract.ResolveVanillaFirstPhaseDefenderCount(
                defenders.Length, firstPhase);
            if (!CoopHideoutBossPhaseContract.IsValidFirstPhaseParticipantCount(defenders.Length, initialDefenders))
                throw new InvalidOperationException("The native initial hideout defender roster is empty or invalid.");
            _defenders = defenders.Take(initialDefenders).ToArray();

            // The native supplier removes entries from its priority roster as
            // it queues them. Keep the player's selection for validation.
            // The ready roster holds every healthy troop of the side, selected
            // ones first; the mission spawns only as many as were selected.
            _attackers = CoopHideoutBossPhaseContract.TakeSelectedParticipants(
                ReadOrigins(battle, BattleSideEnum.Attacker, new FlattenedTroopRoster(selected)), selected.Count());
            if (_attackers.Any(troop => troop.Party != PartyBase.MainParty.Id) ||
                !_attackers.Select(troop => troop.Troop).OrderBy(id => id, StringComparer.Ordinal)
                    .SequenceEqual(selected.Select(troop => troop.Troop.StringId).OrderBy(id => id, StringComparer.Ordinal)))
                throw new InvalidOperationException("The native ready roster differs from the selected hideout roster.");
        }

        internal static (string Party, string Troop)[] ReadOrigins(
            MapEvent battle, BattleSideEnum side, FlattenedTroopRoster priority)
            => ReadOrigins(new PartyGroupTroopSupplier(battle, side, priority).GetAllTroops());

        internal static (string Party, string Troop)[] ReadOrigins(IEnumerable<IAgentOriginBase> origins)
        {
            return origins.Select(origin =>
            {
                if (!(origin is PartyGroupAgentOrigin troop) ||
                    string.IsNullOrWhiteSpace(troop.Party?.Id) || string.IsNullOrWhiteSpace(troop.Troop?.StringId))
                    throw new InvalidOperationException("The native hideout troop has no exact identity.");
                return (troop.Party.Id, troop.Troop.StringId);
            }).ToArray();
        }

        internal List<string> BuildEntryOrder(string sideId, BattleSideSnapshotMessage snapshot)
        {
            var participants = sideId == "attacker" ? _attackers : sideId == "defender" ? _defenders : null;
            if (participants == null)
                throw new InvalidOperationException("The hideout snapshot side is unknown.");

            var order = MatchEntryOrder(participants, snapshot);
            if (IsNight && sideId == "defender")
            {
                // The existing nighttime mission uses this order's length as
                // its sentry count and creates synthetic sentries as needed.
                return Enumerable.Range(0, _nightInitialCount)
                    .Select(index => order[index % order.Count]).ToList();
            }
            return order;
        }

        internal static List<string> MatchEntryOrder(
            (string Party, string Troop)[] participants, BattleSideSnapshotMessage snapshot)
        {
            var remaining = snapshot.Troops.Where(troop => troop != null && troop.Count > troop.WoundedCount)
                .ToDictionary(troop => troop.EntryId, troop => troop.Count - troop.WoundedCount, StringComparer.Ordinal);
            var order = new List<string>(participants.Length);
            foreach (var participant in participants)
            {
                var entry = snapshot.Troops.FirstOrDefault(troop => troop != null &&
                    troop.PartyId == participant.Party && troop.OriginalCharacterId == participant.Troop &&
                    remaining.TryGetValue(troop.EntryId, out int count) && count > 0);
                if (entry == null)
                    throw new InvalidOperationException("A native hideout participant could not be matched to the campaign roster.");
                remaining[entry.EntryId]--;
                order.Add(entry.EntryId);
            }
            return order;
        }

        internal void ValidateSnapshot(BattleSnapshotMessage snapshot)
        {
            string expectedKind = IsNight ? CoopHideoutAmbushContract.ScenarioKind : CoopHideoutBossPhaseContract.ScenarioKind;
            if (snapshot.ScenarioContext?.ScenarioKind != expectedKind ||
                snapshot.MapScene != Scene || snapshot.MultiplayerScene != Scene ||
                snapshot.MapPatchSceneIndex != -1 || snapshot.HasPatchEncounterDirection)
                throw new InvalidOperationException("The captured hideout scene does not match the native opening.");

            var attackers = snapshot.Sides.Single(side => side.IsPlayerSide);
            var defenders = snapshot.Sides.Single(side => !side.IsPlayerSide);
            if (attackers.TotalManCount != _attackers.Length ||
                !attackers.MissionReadyEntryOrder.SequenceEqual(BuildEntryOrder("attacker", attackers)) ||
                !defenders.MissionReadyEntryOrder.SequenceEqual(BuildEntryOrder("defender", defenders)))
                throw new InvalidOperationException("The captured hideout participants differ from the native opening.");
        }
    }
}
