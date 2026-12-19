using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using CoopSpectator.Network.Messages;

namespace CoopSpectator.Infrastructure
{
    internal sealed class CoopOpenSeaOpening
    {
        internal const int MaxBytes = 1024 * 1024;
        internal const int MaxShipsPerSide = 64;
        internal const int MaxDeployedShipsPerSide = 8;
        private const int MaxRaidLandingSlots = 4;
        private const int MaxRaidLandingNodes = 8;
        internal const int RaidMaxShips = 3;
        internal const int MaxAvailableCrewPerSide = 4096;
        // 4: every ship carries its owner's flagship (War Sails Commodore perk).
        internal const int CurrentSchema = 4;
        internal const string FileName = "open-sea-opening.json";
        internal const string RaidLevel = "naval_raid";
        internal const string DuelGameModeId = "CoopOpenSeaDuel";
        internal const string DuelScenario = "OpenSeaDuel";
        internal const string RaidScenario = "NavalRaid";
        internal const string RaidFleetBattleType = "Raid";
        internal static readonly bool CaptureEnabled =
            Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_OPEN_SEA_CAPTURE") != "0";
        internal static readonly bool DuelLaunchEnabled = CaptureEnabled &&
            Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_OPEN_SEA_DUEL") != "0";
        internal static readonly bool RaidLaunchEnabled = DuelLaunchEnabled &&
            Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_NAVAL_RAID") != "0";
        // The fleet battle inside a village raid has never run live.
        internal static readonly bool RaidFleetLaunchEnabled = RaidLaunchEnabled &&
            Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_NAVAL_RAID") == "1";

        public int Schema { get; set; }
        public string OpeningId { get; set; }
        public string Session { get; set; }
        public string CampaignId { get; set; }
        public ulong HostSteamId { get; set; }
        public string ContentProfileId { get; set; }
        public string Scene { get; set; }
        public string Terrain { get; set; }
        public string BlockadeKind { get; set; }
        public string BlockadePortId { get; set; }
        // A fleet battle that interrupts a seaborne village raid keeps the raid
        // map event: stock opens it through the ordinary naval battle opener.
        public string RaidFleetVillageId { get; set; }
        public string RaidSettlementId { get; set; }
        public string RaidCampaignBattleType { get; set; }
        public string RaidNavalSide { get; set; }
        public CoopNavalRaidSelection[] RaidSelection { get; set; }
        public int RaidSelectedCount { get; set; }
        public CoopNavalTroop[] RaidAttackerOrder { get; set; }
        public CoopNavalTroop[] RaidDefenderOrder { get; set; }
        public string SceneLevels { get; set; }
        public bool SceneHasMapPatch { get; set; }
        public float PatchX { get; set; }
        public float PatchY { get; set; }
        public float EncounterDirectionX { get; set; }
        public float EncounterDirectionY { get; set; }
        public CampaignAtmosphereSnapshotMessage Atmosphere { get; set; }
        public string PlayerSide { get; set; }
        public CoopOpenSeaShip[] Attacker { get; set; }
        public CoopOpenSeaShip[] Defender { get; set; }
        public CoopNavalTroop[] AttackerCrew { get; set; }
        public CoopNavalTroop[] DefenderCrew { get; set; }
        internal bool IsRaid => RaidSettlementId != null;
        internal string ScenarioKind => IsRaid ? RaidScenario : DuelScenario;
        internal bool HasShoreHost => IsRaid && PlayerSide != RaidNavalSide;
        internal bool ReversesMissionSides => IsRaid && RaidNavalSide == "Defender";
        private CoopOpenSeaShip[] RaidFleet => ReversesMissionSides ? Defender : Attacker;
        private CoopNavalTroop[] RaidSeaOrder => ReversesMissionSides ? RaidDefenderOrder : RaidAttackerOrder;
        internal static bool IsNavalScenario(string kind) => kind == DuelScenario || kind == RaidScenario;
        internal static bool IsBlockadeKind(string kind) => kind == "BlockadeBattle" || kind == "BlockadeSallyOutBattle";
        internal bool IsBlockade => IsBlockadeKind(BlockadeKind);
        internal bool IsRaidFleet => RaidFleetVillageId != null;
        internal const string StockRaidPriorityModel =
            "TaleWorlds.CampaignSystem.GameComponents.DefaultTroopSupplierProbabilityModel";
        // The story campaign wraps the stock model and only re-ranks two story
        // characters inside hideouts, so a village raid keeps the stock order.
        internal const string StoryRaidPriorityModel =
            "StoryMode.GameComponents.StoryModeTroopSupplierProbabilityModel";
        internal static bool IsStockRaidPriorityModel(string model, string baseModel) =>
            model == StockRaidPriorityModel || model == StoryRaidPriorityModel && baseModel == StockRaidPriorityModel;
        internal static string RaidCaptureFailureMessage(string replacedModel) =>
            "Coop: this sea raid could not be prepared for co-op. The host plays it alone; guests stay on the campaign map. " +
            (replacedModel == null
                ? "The cause is in the host game log (rgl_log); send it to the mod author."
                : "Another mod replaces the troop spawn order (" + replacedModel + "). Disable that mod to play sea raids in co-op.");
        internal bool UsesRiverScene => Terrain == "River" || Terrain == "UnderBridge";

        internal bool CanOpenDuel() =>
            IsValid() && !IsRaid &&
            (Terrain != "OpenSea" ||
                Scene == "battle_terrain_opensea_northern" || Scene == "battle_terrain_opensea_southern") &&
            (!SceneHasMapPatch || IsValidMapPatch(PatchX, PatchY, EncounterDirectionX, EncounterDirectionY)) &&
            FitsDeployedFleet(Attacker, AttackerCrew) && FitsDeployedFleet(Defender, DefenderCrew);

        internal bool CanOpenNetworkBattle() => IsRaid ? CanOpenRaid() : CanOpenDuel();

        internal bool CanOpenRaid() => IsRaid && IsValid() && RaidFleet.Length <= RaidMaxShips &&
            RaidFleet.Length <= RaidSelectedCount && RaidFleet.Length <= RaidSeaOrder.Sum(troop => troop.HealthyCount);

        // Native raids always put the seaborne side on the attacker team.
        internal string ToMissionSide(string campaignSide)
        {
            if (!ReversesMissionSides) return campaignSide;
            if (campaignSide == "Attacker") return "Defender";
            return campaignSide == "Defender" ? "Attacker" : campaignSide;
        }

        internal bool MatchesCampaignBattleType(string type) => IsRaid ?
            IsRaidBattleType(type) && type == RaidCampaignBattleType : IsBlockade ? type == BlockadeKind :
            type == (IsRaidFleet ? RaidFleetBattleType : "FieldBattle");

        private static bool IsRaidBattleType(string type) => type == "Raid" || type == "FieldBattle" ||
            type == "IsForcingVolunteers" || type == "IsForcingSupplies";

        internal bool MatchesFleetEncounter(string type, string settlementId, bool isNaval, bool isPort, bool isVillage) =>
            SupportsFleetEncounter(type, isNaval, settlementId != null, isPort, isVillage && IsRaidFleet) &&
            MatchesCampaignBattleType(type) && settlementId == (IsRaidFleet ? RaidFleetVillageId : BlockadePortId);

        // raidFleet: the settlement is a village whose raid stock resolves at sea.
        // That map event sits on the village, so it is never a naval map event.
        internal static bool SupportsFleetEncounter(string type, bool isNaval, bool hasSettlement, bool isPort, bool raidFleet) =>
            raidFleet ? type == RaidFleetBattleType && hasSettlement :
            isNaval && (type == "FieldBattle" && !hasSettlement || IsBlockadeKind(type) && hasSettlement && isPort);

        internal bool MatchesSceneRegistry(XmlDocument registry)
        {
            var entries = registry.SelectNodes("/SPBattleScenes/Scene").Cast<XmlElement>()
                .Where(entry => entry.GetAttribute("id") == Scene);
            bool Matches(XmlElement entry) => entry.GetAttribute("terrain") == Terrain && entry.GetAttribute("is_naval") == "true";
            // Several stock river maps are listed twice, and others are also
            // registered for the under-bridge terrain under the same scene ID.
            if (UsesRiverScene) return entries.Any(Matches);
            var unique = entries.Take(2).ToArray();
            return unique.Length == 1 && Matches(unique[0]);
        }

        internal bool HasAuthoredDeployment(XmlDocument scene)
        {
            var root = scene.DocumentElement;
            if (root?.Name != "scene" || root.GetAttribute("name") != Scene) return false;
            var paths = root.SelectNodes("Paths/path[points/point[2]]").Cast<XmlElement>()
                .ToLookup(path => path.GetAttribute("name"), StringComparer.Ordinal);
            // The engine probes spawn_path_00 through spawn_path_31.
            return Enumerable.Range(0, 32).Count(index =>
                paths["spawn_path_" + index.ToString("D2", CultureInfo.InvariantCulture)].Count() == 1) >= (UsesRiverScene ? 1 : 2);
        }

        internal bool MatchesRaidSettlementScene(XmlDocument settlements)
        {
            if (!IsRaid) return false;
            var locations = settlements.SelectNodes("/Settlements/Settlement[Components/Village]/Locations/Location[@id='village_center']")
                .Cast<XmlElement>().Where(location => ((XmlElement)location.ParentNode.ParentNode).GetAttribute("id") == RaidSettlementId)
                .Take(2).ToArray();
            if (locations.Length != 1) return false;
            string levelOne = locations[0].GetAttribute("scene_name_1");
            return (levelOne.Length == 0 ? locations[0].GetAttribute("scene_name") : levelOne) == Scene;
        }

        internal bool HasAuthoredRaidLanding(XmlDocument scene)
        {
            var root = scene.DocumentElement;
            if (!IsRaid || root?.Name != "scene" || root.GetAttribute("name") != Scene ||
                root.SelectNodes("levels/level[@name='naval_raid']").Count != 1) return false;

            var entities = root.SelectNodes("entities//game_entity[not(levels/level) or levels/level[@name='base' or @name='naval_raid']]")
                .Cast<XmlElement>().ToArray();
            if (entities.Count(entity => entity.GetAttribute("prefab") == "sp_naval_raid_battle_set") != 1) return false;

            var tags = entities.SelectMany(entity => entity.SelectNodes("tags/tag").Cast<XmlElement>())
                .Select(tag => tag.GetAttribute("name")).ToArray();
            if (tags.Count(tag => tag == "player_spawn_frame") != 1) return false;

            var landing = Enumerable.Range(0, MaxRaidLandingSlots).Select(_ => new HashSet<int>()).ToArray();
            var jumping = new HashSet<int>();
            foreach (string tag in tags)
            {
                var match = Regex.Match(tag, @"\A(landing|jumping)_00([1-8])(?:_([0-9]+))?\z", RegexOptions.CultureInvariant);
                if (!match.Success) continue;
                int slot = match.Groups[2].Value[0] - '1';
                if (slot >= MaxRaidLandingSlots) return false;
                var nodeText = match.Groups[3];
                if (match.Groups[1].Value == "jumping")
                {
                    if (!nodeText.Success && !jumping.Add(slot)) return false;
                    continue;
                }
                int node = 0;
                if ((nodeText.Success && !int.TryParse(nodeText.Value, NumberStyles.None, CultureInfo.InvariantCulture, out node)) ||
                    node >= MaxRaidLandingNodes || !landing[slot].Add(node)) return false;
            }

            int ships = RaidFleet?.Length ?? 0;
            // The native controller walks each authored chain backwards from its last node to node zero.
            return ships > 0 && ships <= MaxRaidLandingSlots && Enumerable.Range(0, MaxRaidLandingSlots).All(slot =>
                landing[slot].Count == 0 ? slot >= ships && !jumping.Contains(slot) :
                jumping.Contains(slot) && Enumerable.Range(0, landing[slot].Count).All(landing[slot].Contains));
        }

        internal static bool IsValidMapPatch(float x, float y, float directionX, float directionY) =>
            x >= 0f && x <= 1f && y >= 0f && y <= 1f &&
            directionX >= -1f && directionX <= 1f && directionY >= -1f && directionY <= 1f &&
            directionX * directionX + directionY * directionY > 0.000001f;

        private bool FitsDeployedFleet(CoopOpenSeaShip[] ships, CoopNavalTroop[] crew)
        {
            long availableCrew = crew.Sum(troop => (long)troop.HealthyCount);
            // The original allocator assigns at most one ship per available
            // fighter. Reject an incomplete fleet before switching campaigns.
            if (ships.Length > MaxDeployedShipsPerSide || ships.Length > availableCrew ||
                availableCrew > MaxAvailableCrewPerSide)
                return false;

            // Stock blockade parties may supply fighters to an allied hull even
            // when their own party contributes no ship, e.g. port garrison.
            if (IsBlockade) return true;
            var owners = new HashSet<string>(ships.Select(ship => ship.OwnerId), StringComparer.Ordinal);
            return crew.All(troop => owners.Contains(troop.PartyId));
        }

        internal bool IsValid()
        {
            return Schema == CurrentSchema && IsId(OpeningId) && IsId(Session) && IsId(CampaignId) &&
                CoopCampaignContentProfile.IsNaval(ContentProfileId) &&
                HasToken(Scene) && HasText(SceneLevels, allowEmpty: true) &&
                IsFinite(PatchX) && IsFinite(PatchY) &&
                IsFinite(EncounterDirectionX) && IsFinite(EncounterDirectionY) &&
                Atmosphere != null && Atmosphere.NauticalUsesNavalSimulatedWater == 1 &&
                (Atmosphere.NauticalIsRiverBattle == 0 || Atmosphere.NauticalIsRiverBattle == 1) &&
                IsFinite(Atmosphere.NauticalWaveStrength) &&
                IsFinite(Atmosphere.NauticalWindX) && IsFinite(Atmosphere.NauticalWindY) &&
                IsSide(PlayerSide) && IsFleet(Attacker) && IsFleet(Defender) &&
                IsCrew(AttackerCrew) && IsCrew(DefenderCrew) &&
                !Attacker.Select(ship => ship.OwnerId).Intersect(Defender.Select(ship => ship.OwnerId),
                    StringComparer.Ordinal).Any() &&
                !AttackerCrew.Select(troop => troop.PartyId).Intersect(DefenderCrew.Select(troop => troop.PartyId),
                    StringComparer.Ordinal).Any() && IsScenarioValid();
        }

        internal static bool SupportsScene(string terrain, bool isNaval) =>
            isNaval && (terrain == "OpenSea" || terrain == "CoastalSea" ||
                terrain == "River" || terrain == "UnderBridge");

        private bool IsScenarioValid()
        {
            if ((BlockadeKind != null || BlockadePortId != null) &&
                (!IsBlockade || !HasText(BlockadePortId) || IsRaid)) return false;
            if (RaidFleetVillageId != null && (!HasText(RaidFleetVillageId) || IsRaid || BlockadeKind != null)) return false;
            if (!IsRaid)
                return RaidNavalSide == null && RaidCampaignBattleType == null && RaidSelection == null && RaidSelectedCount == 0 &&
                    RaidAttackerOrder == null && RaidDefenderOrder == null && SceneLevels != RaidLevel &&
                    SupportsScene(Terrain, true) && Attacker.Length > 0 && Defender.Length > 0 &&
                    ((Terrain != "OpenSea" && Terrain != "CoastalSea") || Atmosphere.NauticalIsRiverBattle == 0);

            return Terrain == null && HasText(RaidSettlementId) && IsRaidBattleType(RaidCampaignBattleType) && IsSide(RaidNavalSide) &&
                SceneLevels == RaidLevel && !SceneHasMapPatch && Atmosphere.NauticalIsRiverBattle == 0 &&
                (RaidNavalSide == "Attacker" ? Attacker.Length > 0 && Defender.Length == 0 :
                    Defender.Length > 0 && Attacker.Length == 0) &&
                RaidSelection != null && RaidSelection.Length > 0 && RaidSelection.Length <= 512 &&
                RaidSelection.All(troop => troop != null && HasText(troop.CharacterId) && troop.HealthyCount > 0) &&
                RaidSelectedCount > 0 && RaidSelectedCount <= MaxAvailableCrewPerSide &&
                RaidSelection.Sum(troop => (long)troop.HealthyCount) <= RaidSelectedCount &&
                RaidSelection.Select(troop => troop.CharacterId).Distinct(StringComparer.Ordinal).Count() == RaidSelection.Length &&
                MatchesRaidOrder(RaidAttackerOrder, AttackerCrew) && MatchesRaidOrder(RaidDefenderOrder, DefenderCrew) &&
                FitsRaidCrew(RaidNavalSide == "Attacker" ? AttackerCrew : DefenderCrew);
        }

        private static bool MatchesRaidOrder(CoopNavalTroop[] order, CoopNavalTroop[] crew)
        {
            if (order == null || order.Length == 0 || order.Length > MaxAvailableCrewPerSide ||
                order.Any(troop => troop == null || !HasText(troop.PartyId) || !HasText(troop.CharacterId) || troop.HealthyCount <= 0) ||
                order.Sum(troop => (long)troop.HealthyCount) > MaxAvailableCrewPerSide) return false;

            var available = crew.ToDictionary(troop => (troop.PartyId, troop.CharacterId), troop => troop.HealthyCount);
            return order.GroupBy(troop => (troop.PartyId, troop.CharacterId)).All(group =>
                available.TryGetValue(group.Key, out int count) && group.Sum(troop => (long)troop.HealthyCount) <= count);
        }

        internal IReadOnlyList<string> BindRaidEntryOrder(bool attacker, IEnumerable<TroopStackInfo> entries)
        {
            if (!IsRaid) throw new InvalidOperationException("The opening is not a naval raid.");
            var order = attacker ? RaidAttackerOrder : RaidDefenderOrder;
            var byTroop = entries.Where(entry => entry.Count > entry.WoundedCount)
                .GroupBy(entry => (entry.PartyId, string.IsNullOrEmpty(entry.OriginalCharacterId) ?
                    entry.CharacterId : entry.OriginalCharacterId))
                .ToDictionary(group => group.Key, group => new Queue<TroopStackInfo>(group));
            var remaining = byTroop.Values.SelectMany(group => group).ToDictionary(entry => entry.EntryId,
                entry => entry.Count - entry.WoundedCount, StringComparer.Ordinal);
            var result = new List<string>();
            foreach (var troop in order)
            {
                if (!byTroop.TryGetValue((troop.PartyId, troop.CharacterId), out var candidates))
                    throw new InvalidOperationException("The native raid troop belongs to a missing campaign party or type.");
                for (int index = 0; index < troop.HealthyCount; index++)
                {
                    if (candidates.Count == 0)
                        throw new InvalidOperationException("The native raid order exceeds the campaign troop count.");
                    string entryId = candidates.Peek().EntryId;
                    result.Add(entryId);
                    if (--remaining[entryId] == 0) candidates.Dequeue();
                }
            }
            return result;
        }

        private bool FitsRaidCrew(CoopNavalTroop[] crew)
        {
            var byCharacter = crew.GroupBy(troop => troop.CharacterId, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.Sum(troop => (long)troop.HealthyCount), StringComparer.Ordinal);
            return RaidSelection.All(troop => byCharacter.TryGetValue(troop.CharacterId, out long available) &&
                troop.HealthyCount <= available);
        }

        private static bool IsFleet(CoopOpenSeaShip[] ships) =>
            ships != null && ships.Length <= MaxShipsPerSide && ships.All(ship => ship?.IsValid() == true) &&
            ships.Select(ship => (ship.OwnerId, ship.RandomValue)).Distinct().Count() == ships.Length;

        private static bool IsCrew(CoopNavalTroop[] crew) =>
            crew != null && crew.Length > 0 && crew.Length <= 4096 &&
            crew.All(troop => troop != null && HasText(troop.PartyId) &&
                HasText(troop.CharacterId) && troop.HealthyCount > 0) &&
            crew.Select(troop => (troop.PartyId, troop.CharacterId)).Distinct().Count() == crew.Length;

        private static bool IsSide(string side) => side == "Attacker" || side == "Defender";

        internal static bool HasText(string value, bool allowEmpty = false) =>
            value != null && value.Length <= 256 && (allowEmpty || !string.IsNullOrWhiteSpace(value)) &&
            !value.Any(char.IsControl);

        private static bool HasToken(string value) =>
            HasText(value) && value.Length <= 128 && value.All(c => c >= 'a' && c <= 'z' ||
                c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_');

        internal static bool IsFinite(float value) => !float.IsInfinity(value) && !float.IsNaN(value);

        private static bool IsId(string value) => Guid.TryParseExact(value, "N", out Guid id) && id != Guid.Empty;
    }

    internal sealed class CoopNavalTroop
    {
        public string PartyId { get; set; }
        public string CharacterId { get; set; }
        public int HealthyCount { get; set; }
    }

    internal sealed class CoopNavalRaidSelection
    {
        public string CharacterId { get; set; }
        public int HealthyCount { get; set; }
    }

    internal sealed class CoopOpenSeaShip
    {
        public string OwnerId { get; set; }
        public string Name { get; set; }
        public string HullId { get; set; }
        public string MissionShipObjectId { get; set; }
        public int RandomValue { get; set; }
        public float HullHealth { get; set; }
        public float MaxHullHealth { get; set; }
        public float SailHealth { get; set; }
        public float MaxSailHealth { get; set; }
        public int CrewCapacity { get; set; }
        public bool IsInvulnerable { get; set; }
        public string FigureheadId { get; set; }
        // The owner's flagship is PartyBase.FlagShip, the best ship of the whole party;
        // it may be a ship that takes no part in this battle, so each ship carries its
        // figurehead (empty when the flagship has none).
        public bool IsOwnerFlagship { get; set; }
        public string OwnerFlagshipFigureheadId { get; set; }
        public string SailPatternId { get; set; }
        public CoopOpenSeaShipUpgrade[] Upgrades { get; set; }
        public CoopOpenSeaShipParameters Parameters { get; set; }

        internal bool IsValid() =>
            CoopOpenSeaOpening.HasText(OwnerId) && CoopOpenSeaOpening.HasText(Name) && CoopOpenSeaOpening.HasText(HullId) &&
            CoopOpenSeaOpening.HasText(MissionShipObjectId) && RandomValue > 0 &&
            HullHealth > 0f && IsHealthInRange(HullHealth, MaxHullHealth) &&
            IsHealthInRange(SailHealth, MaxSailHealth) && CrewCapacity > 0 &&
            CoopOpenSeaOpening.HasText(FigureheadId, allowEmpty: true) &&
            CoopOpenSeaOpening.HasText(OwnerFlagshipFigureheadId, allowEmpty: true) &&
            (!IsOwnerFlagship || string.Equals(OwnerFlagshipFigureheadId, FigureheadId, StringComparison.Ordinal)) &&
            CoopOpenSeaOpening.HasText(SailPatternId, allowEmpty: true) &&
            Parameters?.IsValid(CrewCapacity) == true &&
            Upgrades != null && Upgrades.Length <= 64 &&
            Upgrades.All(upgrade => upgrade != null &&
                CoopOpenSeaOpening.HasText(upgrade.Slot) && CoopOpenSeaOpening.HasText(upgrade.PieceId)) &&
            Upgrades.Select(upgrade => upgrade.Slot).Distinct(StringComparer.Ordinal).Count() == Upgrades.Length;

        private static bool IsHealthInRange(float health, float maximum) =>
            CoopOpenSeaOpening.IsFinite(health) && CoopOpenSeaOpening.IsFinite(maximum) &&
            health >= 0f && health <= maximum;
    }

    internal sealed class CoopOpenSeaShipParameters
    {
        public bool IsPlayerShip { get; set; }
        public float MaxFireHitPoints { get; set; }
        public int MainDeckCrewCapacity { get; set; }
        public int SkeletalCrewCapacity { get; set; }
        public int FormationGroupIndex { get; set; }
        public int AdditionalArcherQuivers { get; set; }
        public int AdditionalThrowingWeaponStack { get; set; }
        public float ForwardDragFactor { get; set; }
        public float ShipWeightFactor { get; set; }
        public float RudderSurfaceAreaFactor { get; set; }
        public float MaxRudderForceFactor { get; set; }
        public float MaxOarForceFactor { get; set; }
        public float SailForceFactor { get; set; }
        public float MaxOarPowerFactor { get; set; }
        public float SailRotationSpeedFactor { get; set; }
        public float FurlUnfurlSpeedFactor { get; set; }
        public float CrewShieldHitPointsFactor { get; set; }
        public float CrewMeleeDamageFactor { get; set; }
        public float IncomingDamageFactor { get; set; }
        public float FireDamageResistance { get; set; }
        public float RamDamageBonus { get; set; }

        internal bool IsValid(int totalCrewCapacity) =>
            CoopOpenSeaOpening.IsFinite(MaxFireHitPoints) && MaxFireHitPoints > 0f &&
            MainDeckCrewCapacity > 0 && MainDeckCrewCapacity <= totalCrewCapacity &&
            SkeletalCrewCapacity >= 0 && SkeletalCrewCapacity <= totalCrewCapacity &&
            AdditionalArcherQuivers >= 0 && AdditionalThrowingWeaponStack >= 0 &&
            IncomingDamageFactor >= 0f && RamDamageBonus >= 0f &&
            FireDamageResistance >= 0f && FireDamageResistance <= 1f &&
            new[] { ForwardDragFactor, ShipWeightFactor, RudderSurfaceAreaFactor, MaxRudderForceFactor,
                MaxOarForceFactor, SailForceFactor, MaxOarPowerFactor, SailRotationSpeedFactor,
                FurlUnfurlSpeedFactor, CrewShieldHitPointsFactor, CrewMeleeDamageFactor,
                IncomingDamageFactor, RamDamageBonus }.All(CoopOpenSeaOpening.IsFinite);
    }

    internal sealed class CoopOpenSeaShipUpgrade
    {
        public string Slot { get; set; }
        public string PieceId { get; set; }
    }
}
