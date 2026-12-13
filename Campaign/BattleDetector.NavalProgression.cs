using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using static CoopSpectator.Infrastructure.CoopBattleResultBridgeFile;
using CampaignWorld = TaleWorlds.CampaignSystem.Campaign;

namespace CoopSpectator.Campaign
{
    public sealed partial class BattleDetector
    {
        private string _navalProgressionStartedKey;

        private sealed class NavalCombatParticipant
        {
            internal EncounterPartyWritebackState Party { get; set; }
            internal CharacterObject Character { get; set; }
            internal BattleResultEntrySnapshot Entry { get; set; }
        }

        private sealed class NavalTroopTraining
        {
            internal NavalCombatParticipant Attacker { get; set; }
            internal RosterTroopState State { get; set; }
            internal int RawXp { get; set; }
        }

        private void ApplyRestoredNavalProgression(MapEvent battle, BattleSnapshotMessage snapshot,
            BattleResultSnapshot result, string resultKey)
        {
            var scenario = snapshot?.ScenarioContext;
            bool raid = scenario?.ScenarioKind == CoopOpenSeaOpening.RaidScenario;
            bool exactNavalEncounter = raid
                ? CoopOpenSeaCampaignOutcome.MatchesRaidSettlementScene(battle, snapshot.MapScene)
                : scenario?.ScenarioKind == CoopOpenSeaOpening.DuelScenario &&
                    CoopHostOpenSeaOpening.HasFleetEncounterShape(battle);
            if (!exactNavalEncounter || scenario.CampaignBattleType != battle.EventType.ToString() || result.OpenSeaFleet == null ||
                !ReferenceEquals(snapshot, _hostRestoredSnapshot) ||
                !ReferenceEquals(result, _hostRestoredResult) ||
                !_battleResultApplicationGate.IsOwned(_battleResultApplicationLease) ||
                _battleResultApplicationLease.JournalKey != resultKey)
                throw new InvalidOperationException("Naval progression does not own the restored encounter.");

            if (_navalProgressionStartedKey == resultKey)
                throw new InvalidOperationException("Naval progression already started for this result.");

            var entries = ValidateNavalProgressionEntries(snapshot, result);
            var casualties = ValidateNavalProgressionHits(result, entries);
            var parties = new Dictionary<string, EncounterPartyWritebackState>(StringComparer.OrdinalIgnoreCase);
            var participants = new Dictionary<string, NavalCombatParticipant>(StringComparer.Ordinal);
            PartyBase raidSettlementParty = raid ? battle.MapEventSettlement.Party : null;
            BindNavalProgressionSide(battle.AttackerSide, BattleSideEnum.Attacker, entries.Values, parties, participants, raidSettlementParty);
            BindNavalProgressionSide(battle.DefenderSide, BattleSideEnum.Defender, entries.Values, parties, participants, raidSettlementParty);
            var aggregates = BuildBattleResultCharacterAggregates(result);
            ValidateNavalRosterCounts(aggregates.Values, parties);
            var summary = new BattleResultWritebackSummary
            {
                EncounterParties = parties.Count,
                Aggregates = aggregates.Count
            };

            // The restored campaign can enter recovery after an exception.
            // Prevent replay even if only a prefix of the awards was applied.
            _navalProgressionStartedKey = resultKey;
            var training = ReplayNavalCombatHits(result.CombatEvents, participants, casualties, summary);
            foreach (var aggregate in aggregates.Values)
            {
                var party = parties[aggregate.PartyId];
                TryApplyAggregateToPartyRoster(party, aggregate, summary);
                summary.ResolvedPartyAggregates++;
                if (aggregate.IsHero && party.IsMainParty &&
                    TryResolvePartyRosterCharacter(party.MemberRoster, aggregate.HeroId, aggregate.OriginalCharacterId,
                        aggregate.CharacterId, out _, out Hero hero, out _, out _, out _) &&
                    hero?.IsAlive == true && !string.IsNullOrEmpty(hero.StringId))
                    _cachedHostAftermathMainPartyPreviewHeroHitPointsByHeroId[hero.StringId] = Math.Max(1, hero.HitPoints);
            }

            ApplyNavalTroopTraining(training, summary);
            _cachedHostAftermathMainPartyPreviewResultKey = resultKey;
            _cachedHostAftermathMainPartyPreviewHeroHpApplied = summary.HeroHitPointsAdjusted > 0;
            _preExitBattleResultWritebackSummary = summary;
            _preExitBattleResultWritebackAppliedKey = resultKey;
        }

        private static void ValidateNavalRosterCounts(IEnumerable<BattleResultCharacterAggregate> aggregates,
            Dictionary<string, EncounterPartyWritebackState> parties)
        {
            foreach (var aggregate in aggregates)
            {
                var party = parties[aggregate.PartyId];
                if (!TryResolvePartyRosterCharacter(party.MemberRoster, aggregate.HeroId, aggregate.OriginalCharacterId,
                        aggregate.CharacterId, out _, out _, out _, out int count, out int wounded) ||
                    count != aggregate.SnapshotCount || wounded != aggregate.SnapshotWoundedCount)
                    throw new InvalidOperationException("The restored naval roster count differs from the protected opening: " +
                        aggregate.IdentityKey);
            }
        }

        private static Dictionary<string, BattleResultEntrySnapshot> ValidateNavalProgressionEntries(
            BattleSnapshotMessage snapshot, BattleResultSnapshot result)
        {
            if (snapshot == null || result.BattleInstanceId != snapshot.BattleInstanceId ||
                !result.CombatEventCaptureComplete || result.DroppedCombatEventCount != 0 ||
                result.Entries == null || result.CombatEvents == null || result.CasualtyEvents == null)
                throw new InvalidOperationException("The naval result has no complete protected combat record.");

            var protectedEntries = snapshot.Sides.SelectMany(side => side.Troops)
                .ToDictionary(entry => entry.EntryId, StringComparer.Ordinal);
            var entries = result.Entries.ToDictionary(entry => entry.EntryId, StringComparer.Ordinal);
            if (entries.Count != protectedEntries.Count || entries.Count == 0)
                throw new InvalidOperationException("Naval result and protected roster counts differ.");

            foreach (var entry in entries.Values)
            {
                if (!protectedEntries.TryGetValue(entry.EntryId, out var original) ||
                    entry.PartyId != original.PartyId || entry.SideId != original.SideId ||
                    entry.CharacterId != original.CharacterId || entry.OriginalCharacterId != original.OriginalCharacterId ||
                    entry.HeroId != original.HeroId || entry.IsHero != original.IsHero ||
                    entry.SnapshotCount != original.Count || entry.SnapshotWoundedCount != original.WoundedCount ||
                    string.IsNullOrEmpty(entry.PartyId) || TryResolveBattleSideEnumLoose(entry.SideId) == BattleSideEnum.None ||
                    entry.KilledCount < 0 || entry.UnconsciousCount < 0 ||
                    entry.SnapshotWoundedCount < 0 ||
                    (long)entry.KilledCount + entry.UnconsciousCount + entry.SnapshotWoundedCount > entry.SnapshotCount)
                    throw new InvalidOperationException("Naval combat result differs from a protected roster entry.");
            }

            return entries;
        }

        private static Dictionary<string, BattleResultCasualtyEventSnapshot> ValidateNavalProgressionHits(
            BattleResultSnapshot result, Dictionary<string, BattleResultEntrySnapshot> entries)
        {
            var casualties = new Dictionary<string, BattleResultCasualtyEventSnapshot>(StringComparer.Ordinal);
            foreach (var casualty in result.CasualtyEvents)
            {
                if (casualty == null || string.IsNullOrEmpty(casualty.VictimEntryId) ||
                    !entries.TryGetValue(casualty.VictimEntryId, out var victim) ||
                    victim.PartyId != casualty.VictimPartyId || victim.SideId != casualty.VictimSideId ||
                    (casualty.Outcome != "Killed" && casualty.Outcome != "Wounded") ||
                    !IsNavalIndividualOfEntry(result.BattleInstanceId, victim.EntryId, casualty.SpawnInstanceId))
                    throw new InvalidOperationException("Invalid naval casualty identity.");
                casualties.Add(casualty.SpawnInstanceId, casualty);
            }

            var casualtyGroups = casualties.Values.ToLookup(casualty => casualty.VictimEntryId, StringComparer.Ordinal);
            foreach (var entry in entries.Values)
            {
                var group = casualtyGroups[entry.EntryId];
                if (group.Count(casualty => casualty.Outcome == "Killed") != entry.KilledCount ||
                    group.Count(casualty => casualty.Outcome == "Wounded") != entry.UnconsciousCount)
                    throw new InvalidOperationException("Naval casualties differ from the entry totals.");
            }

            foreach (var hit in result.CombatEvents)
            {
                if (hit == null || string.IsNullOrEmpty(hit.AttackerEntryId) || string.IsNullOrEmpty(hit.VictimEntryId) ||
                    !entries.TryGetValue(hit.AttackerEntryId, out var attacker) ||
                    !entries.TryGetValue(hit.VictimEntryId, out var victim) ||
                    attacker.PartyId != hit.AttackerPartyId || attacker.SideId != hit.AttackerSideId ||
                    victim.PartyId != hit.VictimPartyId || victim.SideId != hit.VictimSideId ||
                    (attacker.SideId == victim.SideId) != hit.IsTeamKill ||
                    float.IsNaN(hit.Damage) || float.IsInfinity(hit.Damage) || hit.Damage <= 0f ||
                    hit.AttackerSpawnInstanceId != null &&
                    !IsNavalIndividualOfEntry(result.BattleInstanceId, attacker.EntryId, hit.AttackerSpawnInstanceId))
                    throw new InvalidOperationException("Invalid naval combat hit identity or damage.");
            }

            return casualties;
        }

        private static bool IsNavalIndividualOfEntry(string battleId, string entryId, string individualId)
        {
            string prefix = battleId + "|" + entryId + "|";
            return individualId != null && individualId.StartsWith(prefix, StringComparison.Ordinal) &&
                long.TryParse(individualId.Substring(prefix.Length), NumberStyles.None,
                    CultureInfo.InvariantCulture, out long ordinal) && ordinal > 0;
        }

        private static void BindNavalProgressionSide(MapEventSide side, BattleSideEnum sideId,
            IEnumerable<BattleResultEntrySnapshot> entries, Dictionary<string, EncounterPartyWritebackState> parties,
            Dictionary<string, NavalCombatParticipant> participants, PartyBase raidSettlementParty)
        {
            var sideParties = new Dictionary<string, EncounterPartyWritebackState>(StringComparer.OrdinalIgnoreCase);
            if (side?.Parties == null)
                throw new InvalidOperationException("A restored naval battle side has no parties.");
            foreach (var mapEventParty in side.Parties)
                TryRegisterEncounterPartyWritebackState(sideParties, mapEventParty?.Party, raidSettlementParty);

            foreach (var entry in entries.Where(entry => TryResolveBattleSideEnumLoose(entry.SideId) == sideId))
            {
                string troopId = string.IsNullOrEmpty(entry.OriginalCharacterId) ? entry.CharacterId : entry.OriginalCharacterId;
                if (!sideParties.TryGetValue(entry.PartyId, out var party) || party.PartyBase == null ||
                    !TryResolvePartyRosterCharacter(party.MemberRoster, entry.HeroId, entry.OriginalCharacterId,
                        entry.CharacterId, out var character, out var hero, out _, out int count, out _) || count <= 0 ||
                    entry.IsHero != (hero != null) || entry.IsHero && hero.StringId != entry.HeroId ||
                    !entry.IsHero && !string.Equals(character.StringId, troopId, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(character.OriginalCharacter?.StringId, troopId, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("The restored party has no protected naval combat participant: " + entry.EntryId);
                if (parties.TryGetValue(entry.PartyId, out var previous) && !ReferenceEquals(previous, party))
                    throw new InvalidOperationException("A naval party belongs to both restored sides.");
                parties[entry.PartyId] = party;
                participants.Add(entry.EntryId, new NavalCombatParticipant { Party = party, Character = character, Entry = entry });
            }
        }

        private static Dictionary<string, NavalTroopTraining> ReplayNavalCombatHits(
            IEnumerable<BattleResultCombatEventSnapshot> hits, Dictionary<string, NavalCombatParticipant> participants,
            Dictionary<string, BattleResultCasualtyEventSnapshot> casualties, BattleResultWritebackSummary summary)
        {
            var model = CampaignWorld.Current?.Models?.CombatXpModel ??
                throw new InvalidOperationException("The restored campaign has no combat experience model.");
            var training = new Dictionary<string, NavalTroopTraining>(StringComparer.Ordinal);
            foreach (var hit in hits)
            {
                if (hit.IsTeamKill)
                    continue;
                var attacker = participants[hit.AttackerEntryId];
                var victim = participants[hit.VictimEntryId];
                TryReplayCombatEventHeroXp(attacker.Character, victim.Character, attacker.Party, hit, summary, isNavalBattle: true);
                if (attacker.Entry.IsHero)
                    continue;

                var state = RosterTroopState.Active;
                string individual = hit.AttackerSpawnInstanceId;
                if (individual == null)
                {
                    if (attacker.Entry.KilledCount > 0)
                    {
                        if (attacker.Entry.KilledCount < attacker.Entry.MaterializedSpawnCount)
                        {
                            summary.UnresolvedCombatEvents++;
                            AddWritebackSample(summary.UnresolvedSamples, "NavalTroopXpMissingIndividual:" + hit.AttackerEntryId);
                        }
                        continue;
                    }
                }
                else if (casualties.TryGetValue(individual, out var casualty))
                {
                    if (casualty.Outcome == "Killed")
                        continue;
                    state = RosterTroopState.WoundedInThisBattle;
                }

                int damage = Math.Max(0, (int)Math.Round(hit.Damage, MidpointRounding.AwayFromZero));
                if (damage == 0)
                    continue;
                int amount;
                try
                {
                    var xp = model.GetXpFromHit(attacker.Character, ResolveCombatEventCaptainCharacter(hit, attacker.Party),
                        victim.Character, attacker.Party.PartyBase, damage, hit.IsFatal, CombatXpModel.MissionTypeEnum.Battle);
                    amount = Math.Max(0, xp.RoundedResultNumber);
                }
                catch (Exception ex)
                {
                    summary.UnresolvedCombatEvents++;
                    AddWritebackSample(summary.UnresolvedSamples, "NavalTroopCombatXpFailed:" + ex.Message);
                    continue;
                }
                if (amount == 0)
                    continue;

                string key = individual ?? attacker.Entry.EntryId;
                if (!training.TryGetValue(key, out var award))
                {
                    award = new NavalTroopTraining { Attacker = attacker, State = state };
                    training.Add(key, award);
                }
                award.RawXp = checked(award.RawXp + amount);
            }
            return training;
        }

        private static void ApplyNavalTroopTraining(Dictionary<string, NavalTroopTraining> training,
            BattleResultWritebackSummary summary)
        {
            if (training.Count == 0)
                return;
            var model = CampaignWorld.Current?.Models?.PartyTrainingModel ??
                throw new InvalidOperationException("The restored campaign has no party training model.");
            var byTroop = new Dictionary<string, TroopCombatXpAccumulator>(StringComparer.OrdinalIgnoreCase);
            foreach (var award in training.Values)
            {
                var attacker = award.Attacker;
                var party = attacker.Party;
                int index = party.MemberRoster.FindIndexOfTroop(attacker.Character);
                if (index < 0 || party.MemberRoster.GetElementNumber(index) <= 0)
                    throw new InvalidOperationException("Surviving naval troop is missing after casualty application: " + attacker.Entry.EntryId);
                if (party.MobileParty == null)
                    continue;
                var element = new FlattenedTroopRosterElement(attacker.Character, award.State, 0,
                    default(UniqueTroopDescriptor), award.RawXp);
                int xp = Math.Max(0, model.CalculateXpGainFromBattles(element, party.PartyBase).RoundedResultNumber);
                if (xp == 0)
                    continue;
                string key = BuildBattleResultIdentityKey(party.PartyId, null, null, attacker.Character.StringId);
                if (!byTroop.TryGetValue(key, out var bucket))
                {
                    bucket = new TroopCombatXpAccumulator { PartyState = party, Character = attacker.Character };
                    byTroop.Add(key, bucket);
                }
                bucket.CalculatedBattleXp = checked((bucket.CalculatedBattleXp ?? 0) + xp);
            }
            TryApplyAccumulatedTroopCombatXpWriteback(byTroop, summary);
        }
    }
}
