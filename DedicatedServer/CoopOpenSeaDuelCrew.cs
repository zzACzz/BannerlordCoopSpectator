using System;
using System.Collections.Generic;
using System.Linq;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace CoopSpectator.DedicatedServer
{
    internal sealed class CoopOpenSeaDuelCrew
    {
        internal TroopStackInfo Entry { get; }
        // Side addresses the native mission team. Entry.SideId remains the campaign side.
        internal BattleSideEnum Side { get; }
        internal BasicCharacterObject Character { get; }
        internal Equipment Equipment { get; }
        internal BodyProperties? Body { get; }
        internal CoopBattleResultBridgeFile.BattleResultEntrySnapshot Result { get; }
        internal int UnassignedCount { get; set; }

        private CoopOpenSeaDuelCrew(TroopStackInfo entry, BattleSideEnum side, BasicCharacterObject character,
            Equipment equipment, BodyProperties? body)
        {
            Entry = entry;
            Side = side;
            Character = character;
            Equipment = equipment;
            Body = body;
            Result = CreateResultEntry(entry);
        }

        internal static CoopBattleResultBridgeFile.BattleResultEntrySnapshot CreateResultEntry(TroopStackInfo entry) =>
            new CoopBattleResultBridgeFile.BattleResultEntrySnapshot
            {
                EntryId = entry.EntryId, SideId = entry.SideId, PartyId = entry.PartyId,
                CharacterId = entry.CharacterId, OriginalCharacterId = entry.OriginalCharacterId,
                SpawnTemplateId = entry.SpawnTemplateId, TroopName = entry.TroopName,
                HeroId = entry.HeroId, HeroRole = entry.HeroRole, IsHero = entry.IsHero,
                SnapshotCount = entry.Count, SnapshotWoundedCount = entry.WoundedCount
            };

        internal IAgentOriginBase CreateOrigin(uint color, uint color2, Banner banner, bool isPlayerSide)
        {
            // Reuse the existing campaign identity/presentation contract. The
            // naval ledger remains the sole casualty owner (no troop supplier).
            string troopId = CharacterId(Entry);
            int seed = 17;
            unchecked
            {
                foreach (char value in Entry.EntryId + "|" + troopId + "|" + (Entry.SideId ?? Side.ToString()))
                    seed = seed * 31 + value;
            }
            return new ExactCampaignSnapshotAgentOrigin(null, Character, Entry.EntryId, troopId,
                Side, isPlayerSide, color, color2, banner, seed);
        }

        internal static CoopOpenSeaDuelCrew[] Prepare(BattleSnapshotMessage snapshot, CoopOpenSeaOpening opening)
        {
            var registry = Game.Current.ObjectManager;
            var crew = new List<CoopOpenSeaDuelCrew>();
            AddSide(crew, snapshot, registry, opening, BattleSideEnum.Attacker, opening.AttackerCrew);
            AddSide(crew, snapshot, registry, opening, BattleSideEnum.Defender, opening.DefenderCrew);
            var host = HostEntry(snapshot, opening);
            if (crew.Count(member => member.Entry.IsPlayerCharacter) != (host.WoundedCount == 0 ? 1 : 0))
                throw new InvalidOperationException("The player's own fighter is missing from the naval crew.");
            return crew.ToArray();
        }

        // The campaign player owns the host side and ship even while wounded;
        // a wounded host stays out of the crew and selects another fighter.
        internal static TroopStackInfo HostEntry(BattleSnapshotMessage snapshot, CoopOpenSeaOpening opening)
        {
            var hosts = snapshot.Sides.SelectMany(side => side.Troops).Where(entry => entry.IsPlayerCharacter).ToArray();
            if (hosts.Length != 1 || hosts[0].Count != 1 || hosts[0].WoundedCount < 0 || hosts[0].WoundedCount > 1 ||
                !string.Equals(hosts[0].SideId, opening.PlayerSide, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The player's own fighter is missing from the naval roster.");
            return hosts[0];
        }

        private static void AddSide(List<CoopOpenSeaDuelCrew> crew, BattleSnapshotMessage snapshot,
            MBObjectManager registry, CoopOpenSeaOpening opening, BattleSideEnum campaignSide, CoopNavalTroop[] captured)
        {
            var roster = snapshot.Sides.Single(entry => string.Equals(entry.SideId, campaignSide.ToString(),
                StringComparison.OrdinalIgnoreCase)).Troops;
            var missionSide = CoopOpenSeaDuelArena.MapRaidMissionSide(opening, campaignSide);
            var healthy = roster.Where(entry => entry.Count > entry.WoundedCount).ToArray();
            var countByEntry = healthy.GroupBy(entry => (entry.PartyId, CharacterId(entry)))
                .ToDictionary(group => group.Key, group => group.Sum(entry => entry.Count - entry.WoundedCount));
            if (healthy.Length == 0 || healthy.Select(entry => entry.EntryId).Distinct().Count() != healthy.Length ||
                healthy.Any(entry => string.IsNullOrEmpty(entry.EntryId)) ||
                countByEntry.Count != captured.Length || captured.Any(troop =>
                    !countByEntry.TryGetValue((troop.PartyId, troop.CharacterId), out int count) || count != troop.HealthyCount))
                throw new InvalidOperationException("The protected naval crew differs from the captured campaign roster.");

            foreach (var entry in healthy)
            {
                string template = BattleSnapshotRuntimeState.TryResolveMissionSafeFallbackCharacterId(new RosterEntryState
                {
                    CharacterId = entry.CharacterId, OriginalCharacterId = entry.OriginalCharacterId,
                    CultureId = entry.CultureId, IsHero = entry.IsHero
                }, entry.SpawnTemplateId);
                var character = registry.GetObject<BasicCharacterObject>(template);
                if (character == null)
                    throw new InvalidOperationException("The crew entry has no replicated character template: " + entry.EntryId + ".");
                BodyProperties? body = null;
                if (entry.IsHero)
                {
                    if (!BodyProperties.FromString(entry.HeroBodyProperties, out BodyProperties capturedBody))
                        throw new InvalidOperationException("The hero appearance is missing from the crew entry.");
                    body = capturedBody;
                }
                var equipment = PrepareEquipment(registry, entry);
                var exactCharacter = new CoopOpenSeaTroopCharacter(character, entry, equipment, body);
                crew.Add(new CoopOpenSeaDuelCrew(entry, missionSide, exactCharacter, equipment, body));
            }
        }

        internal static string CharacterId(TroopStackInfo entry) =>
            string.IsNullOrEmpty(entry.OriginalCharacterId) ? entry.CharacterId : entry.OriginalCharacterId;

        private static Equipment PrepareEquipment(MBObjectManager registry, TroopStackInfo entry)
        {
            if (new[] { entry.CombatItem0CraftedWeaponKey, entry.CombatItem1CraftedWeaponKey,
                entry.CombatItem2CraftedWeaponKey, entry.CombatItem3CraftedWeaponKey }.Any(value => !string.IsNullOrEmpty(value)))
                throw new InvalidOperationException("The first naval duel cannot materialize a crafted crew weapon.");
            var equipment = new Equipment();
            AddItem(registry, equipment, EquipmentIndex.Weapon0, entry.CombatItem0Id, entry.CombatItem0ModifierId);
            AddItem(registry, equipment, EquipmentIndex.Weapon1, entry.CombatItem1Id, entry.CombatItem1ModifierId);
            AddItem(registry, equipment, EquipmentIndex.Weapon2, entry.CombatItem2Id, entry.CombatItem2ModifierId);
            AddItem(registry, equipment, EquipmentIndex.Weapon3, entry.CombatItem3Id, entry.CombatItem3ModifierId);
            AddItem(registry, equipment, EquipmentIndex.Head, entry.CombatHeadId);
            AddItem(registry, equipment, EquipmentIndex.Body, entry.CombatBodyId);
            AddItem(registry, equipment, EquipmentIndex.Leg, entry.CombatLegId);
            AddItem(registry, equipment, EquipmentIndex.Gloves, entry.CombatGlovesId);
            AddItem(registry, equipment, EquipmentIndex.Cape, entry.CombatCapeId);
            return equipment;
        }

        private static void AddItem(MBObjectManager registry, Equipment equipment, EquipmentIndex slot,
            string itemId, string modifierId = null)
        {
            if (string.IsNullOrEmpty(itemId))
                return;
            bool itemReady = CoopCampaignVisualItemResolver.TryResolve(registry, itemId, (int)slot, out var item);
            var modifier = string.IsNullOrEmpty(modifierId) ? null : registry.GetObject<ItemModifier>(modifierId);
            if (!itemReady || (!string.IsNullOrEmpty(modifierId) && modifier?.IsReady != true))
                throw new InvalidOperationException("The naval crew equipment is unavailable: " + itemId + ".");
            equipment.AddEquipmentToSlotWithoutAgent(slot, new EquipmentElement(item, modifier));
        }
    }
}
