using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CoopSpectator.Infrastructure;
using Helpers;
using Newtonsoft.Json;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.PlatformService;
using TaleWorlds.PlayerServices;

namespace CoopSpectator.Campaign
{
    internal static class CoopHostOpenSeaOpening
    {
        private static WeakReference<Mission> _nativeCaptureMission;

        internal static void ObserveNativeMission(Mission mission)
        {
            if (mission != null)
                _nativeCaptureMission = new WeakReference<Mission>(mission);
        }

        internal static bool IsNativeCaptureMission(Mission mission) =>
            CoopOpenSeaOpening.CaptureEnabled && mission != null && _nativeCaptureMission != null &&
            _nativeCaptureMission.TryGetTarget(out Mission captured) && ReferenceEquals(mission, captured);

        internal static bool CaptureOpening(MissionInitializerRecord record, MapEvent battle, out CoopOpenSeaOpening captured)
        {
            // Capture the opening while the live campaign still owns the fleet.
            // The stock opener remains the mission owner until a network arena is ready.
            bool isolateNativeMission = false;
            captured = null;
            try
            {
                if (!CoopCampaignMissionHost.CanAttemptBattleStart || !battle.IsPlayerMapEvent ||
                    !ReferenceEquals(MobileParty.MainParty?.MapEvent, battle) ||
                    !SupportsFleetEncounter(battle))
                    return false;

                var scenes = GameSceneDataManager.Instance?.SingleplayerBattleScenes;
                if (scenes == null) return false;
                var candidates = scenes.Where(candidate => candidate.SceneID == record.SceneName &&
                    CoopOpenSeaOpening.SupportsScene(candidate.Terrain.ToString(), candidate.IsNaval)).ToArray();
                if (candidates.Length == 0) return false;
                var scene = candidates[0];
                if (candidates.Any(candidate => candidate.Terrain != scene.Terrain))
                {
                    var position = MobileParty.MainParty.Position;
                    TaleWorlds.CampaignSystem.Campaign.Current.MapSceneWrapper.GetEnvironmentTerrainTypesCount(in position, out var terrain);
                    var match = candidates.FirstOrDefault(candidate => candidate.Terrain == terrain);
                    if (match.SceneID != null) scene = match;
                }

                isolateNativeMission = true;
                var opening = CreateOpening(record, battle);
                opening.Terrain = scene.Terrain.ToString();
                if (battle.IsBlockade || battle.IsBlockadeSallyOut)
                {
                    opening.BlockadeKind = battle.EventType.ToString();
                    opening.BlockadePortId = battle.MapEventSettlement.StringId;
                }
                else if (IsRaidFleetRoute(battle))
                    opening.RaidFleetVillageId = battle.MapEventSettlement.StringId;
                if (CoopOpenSeaOpening.DuelLaunchEnabled)
                {
                    PlayerId host = PlatformServices.Instance.PlayerId;
                    if (host.IsValid && host.ProvidedType == PlayerIdProvidedTypes.Steam)
                        opening.HostSteamId = host.Id2;
                }
                opening.Attacker = CaptureFleet(battle, BattleSideEnum.Attacker);
                opening.Defender = CaptureFleet(battle, BattleSideEnum.Defender);
                CaptureCrews(opening, battle);
                PublishOpening(opening);
                captured = opening;
                return true;
            }
            catch (Exception ex)
            {
                ModLogger.Error("CoopOpenSeaOpening: capture failed.", ex);
                return isolateNativeMission;
            }
        }

        internal static bool SupportsFleetEncounter(MapEvent battle) =>
            HasFleetEncounterShape(battle, IsRaidFleetRoute(battle));

        // Result-time identity. Casualties may already have removed the sea
        // presence that selected the raid fleet route, so only the shape remains.
        internal static bool HasFleetEncounterShape(MapEvent battle) =>
            HasFleetEncounterShape(battle, battle?.MapEventSettlement?.IsVillage == true);

        private static bool HasFleetEncounterShape(MapEvent battle, bool raidFleet)
        {
            var settlement = battle?.MapEventSettlement;
            return battle != null && CoopOpenSeaOpening.SupportsFleetEncounter(battle.EventType.ToString(),
                battle.IsNavalMapEvent, settlement != null, settlement?.HasPort == true, raidFleet);
        }

        // Stock EncounterAttackConsequence sends a village raid to the ordinary
        // naval battle opener only after looting began and while every healthy
        // mobile party on both sides is at sea. Never live-verified, so it
        // launches only with COOPSPECTATOR_HOST_NAVAL_RAID=1.
        internal static bool IsRaidFleetRoute(MapEvent battle) =>
            battle?.MapEventSettlement?.IsVillage == true && battle.AttackerSide?.LeaderParty?.MapFaction != null &&
            MapEventHelper.GetRaidContext(battle, out _, out bool raiderAtSea, out bool raiderOnLand,
                out bool defendersAtSea, out bool defendersOnLand, out bool looting) &&
            looting && raiderAtSea && defendersAtSea && !raiderOnLand && !defendersOnLand;

        internal static bool CanLaunch(CoopOpenSeaOpening opening) =>
            CoopOpenSeaOpening.DuelLaunchEnabled && opening?.CanOpenDuel() == true && opening.HostSteamId != 0 &&
            (!opening.IsRaidFleet || CoopOpenSeaOpening.RaidFleetLaunchEnabled);

        // Same route conditions as the stock opener prefix: a wounded host may only
        // attack when the protected network battle will replace the stock mission.
        internal static bool CanOwnWoundedHostOpening(MapEvent battle) =>
            CoopOpenSeaOpening.DuelLaunchEnabled && CoopHostBattleParticipation.Enabled &&
            CoopCampaignMissionHost.OwnsCommands && CoopCampaignMissionHost.CanAttemptBattleStart &&
            battle?.IsPlayerMapEvent == true && ReferenceEquals(MobileParty.MainParty?.MapEvent, battle) &&
            SupportsFleetEncounter(battle) && (CoopOpenSeaOpening.RaidFleetLaunchEnabled || !IsRaidFleetRoute(battle));

        internal static bool ObserveRaid(MapEvent battle, TroopRoster troops, BattleSideEnum navalSide, List<Ship> ships,
            out MissionInitializerRecord record, out CoopOpenSeaOpening captured)
        {
            record = default;
            captured = null;
            var settlement = battle?.MapEventSettlement;
            if (!CoopCampaignMissionHost.CanAttemptBattleStart || battle?.IsPlayerMapEvent != true ||
                !ReferenceEquals(MobileParty.MainParty?.MapEvent, battle) ||
                !ReferenceEquals(PlayerEncounter.Battle, battle) || settlement?.IsVillage != true)
                return false;

            try
            {
                if (troops == null || ships == null || !TryResolveRaidNavalSide(battle, out var expectedNavalSide) ||
                    navalSide != expectedNavalSide)
                    throw new InvalidDataException("The native naval raid does not match the current raid side and selected roster.");

                // Match the stock raid opener's settlement scene, scene level and weather source.
                var campaign = TaleWorlds.CampaignSystem.Campaign.Current;
                float friendlyDamage = campaign.Models.DifficultyModel.GetPlayerTroopsReceivedDamageMultiplier();
                record = new MissionInitializerRecord(settlement.LocationComplex.GetScene("village_center", 1))
                {
                    TerrainType = 11,
                    DamageToFriendsMultiplier = friendlyDamage,
                    DamageFromPlayerToFriendsMultiplier = friendlyDamage,
                    NeedsRandomTerrain = false,
                    PlayingInCampaignMode = true,
                    SceneHasMapPatch = false,
                    DecalAtlasGroup = 2,
                    SceneLevels = CoopOpenSeaOpening.RaidLevel,
                    AtmosphereOnCampaign = campaign.Models.MapWeatherModel.GetAtmosphereModel(settlement.Position)
                };
                record.AtmosphereOnCampaign.NauticalInfo.UsesNavalSimulatedWater = 1;
                var opening = CreateOpening(record, battle);
                opening.RaidSettlementId = settlement.StringId;
                opening.RaidNavalSide = navalSide.ToString();
                opening.RaidCampaignBattleType = battle.EventType.ToString();
                if (CoopOpenSeaOpening.RaidLaunchEnabled)
                {
                    PlayerId host = PlatformServices.Instance.PlayerId;
                    if (host.IsValid && host.ProvidedType == PlayerIdProvidedTypes.Steam)
                        opening.HostSteamId = host.Id2;
                }
                CaptureCrews(opening, battle);
                opening.RaidSelectedCount = troops.TotalManCount;
                opening.RaidSelection = troops.GetTroopRoster().Where(troop => troop.Number > troop.WoundedNumber)
                    .Select(troop => new CoopNavalRaidSelection
                    {
                        CharacterId = troop.Character.StringId,
                        HealthyCount = troop.Number - troop.WoundedNumber
                    }).ToArray();
                var owners = new HashSet<PartyBase>(battle.PartiesOnSide(navalSide).Select(party => party.Party));
                var fleet = ships.Select(ship =>
                {
                    if (ship?.Owner == null || !owners.Contains(ship.Owner) || !ship.Owner.Ships.Contains(ship))
                        throw new InvalidDataException("A raid ship does not belong to the naval side.");
                    return CaptureShip(ship.Owner, ship);
                }).ToArray();
                opening.Attacker = navalSide == BattleSideEnum.Attacker ? fleet : Array.Empty<CoopOpenSeaShip>();
                opening.Defender = navalSide == BattleSideEnum.Defender ? fleet : Array.Empty<CoopOpenSeaShip>();
                opening.RaidAttackerOrder = CaptureRaidTroopOrder(battle.AttackerSide,
                    navalSide == BattleSideEnum.Attacker ? troops : null);
                opening.RaidDefenderOrder = CaptureRaidTroopOrder(battle.DefenderSide,
                    navalSide == BattleSideEnum.Defender ? troops : null);
                PublishOpening(opening);
                captured = opening;
            }
            catch (Exception ex)
            {
                ModLogger.Error("CoopOpenSeaOpening: naval raid capture failed.", ex);
                // A raid switched off is host-only by design.
                if (CoopOpenSeaOpening.RaidLaunchEnabled)
                    UiFeedback.ShowMessageDeferred(CoopOpenSeaOpening.RaidCaptureFailureMessage(
                        (ex as RaidPriorityModelException)?.ModelType));
            }
            return true;
        }

        internal static bool TryResolveRaidNavalSide(MapEvent battle, out BattleSideEnum navalSide)
        {
            navalSide = BattleSideEnum.None;
            if (battle?.MapEventSettlement?.IsVillage != true || battle.AttackerSide?.LeaderParty?.MapFaction == null ||
                !MapEventHelper.GetRaidContext(battle, out var raider, out bool raiderAtSea, out bool raiderOnLand,
                    out bool defendersAtSea, out bool defendersOnLand, out bool looting))
                return false;

            if (!looting && raiderAtSea)
                navalSide = raider;
            else if (looting && defendersAtSea && (!raiderAtSea || raiderOnLand || defendersOnLand))
                navalSide = battle.GetOtherSide(raider);

            return navalSide == BattleSideEnum.Attacker || navalSide == BattleSideEnum.Defender;
        }

        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        private static readonly MethodInfo CloneObject = typeof(object).GetMethod("MemberwiseClone", PrivateInstance);
        private static readonly FieldInfo PartyTroops = typeof(MapEventParty).GetField("_roster", PrivateInstance);
        private static readonly PropertyInfo RaidPriorityBaseModel =
            typeof(MBGameModel<TaleWorlds.CampaignSystem.ComponentInterfaces.TroopSupplierProbabilityModel>)
                .GetProperty("BaseModel", BindingFlags.Instance | BindingFlags.NonPublic);

        private sealed class RaidPriorityModelException : InvalidOperationException
        {
            internal readonly string ModelType;
            internal RaidPriorityModelException(string modelType)
                : base("The native raid priority model is replaced by " + modelType + ".") { ModelType = modelType; }
        }

        private static CoopNavalTroop[] CaptureRaidTroopOrder(MapEventSide side, TroopRoster selected)
        {
            var model = TaleWorlds.CampaignSystem.Campaign.Current.Models.TroopSupplierProbabilityModel;
            string modelType = model?.GetType().FullName;
            string baseType = model == null ? null : RaidPriorityBaseModel?.GetValue(model)?.GetType().FullName;
            if (!CoopOpenSeaOpening.IsStockRaidPriorityModel(modelType, baseType))
                throw new RaidPriorityModelException(modelType ?? "none");

            int localSeed = 1;
            var priorities = selected == null ? null : FlattenRaidRoster(selected, null, ref localSeed);
            int sizeOfSide = priorities?.Count() ?? side.TroopCount;
            int remaining = sizeOfSide;
            int startingHealthy = side.HealthyTroopCountAtMapEventStart;
            if (startingHealthy <= 0) throw new InvalidOperationException("The raid side started without healthy troops.");

            var ranked = new List<(FlattenedTroopRosterElement Troop, MapEventParty Party, float Rank)>();
            for (int index = 0; index < side.Parties.Count; index++)
            {
                var party = side.Parties[index];
                var copy = (MapEventParty)CloneObject.Invoke(party, null);
                PartyTroops.SetValue(copy, FlattenRaidRoster(party.Party.MemberRoster, party, ref localSeed));
                // Use the stock MakeReady party quotas and share the selected list in native party order.
                int quota = index == side.Parties.Count - 1 ? remaining : Math.Min(remaining,
                    TaleWorlds.Library.MathF.Round((float)party.HealthyManCountAtStart / startingHealthy * sizeOfSide));
                remaining -= quota;
                model.EnqueueTroopSpawnProbabilitiesAccordingToUnitSpawnPrioritization(copy, priorities, true, quota, false, ranked);
            }
            ranked.Sort((left, right) => right.Rank.CompareTo(left.Rank));
            var order = new List<CoopNavalTroop>();
            foreach (var item in ranked)
            {
                string party = item.Party.Party.Id;
                string troop = item.Troop.Troop?.StringId;
                if (string.IsNullOrEmpty(party) || string.IsNullOrEmpty(troop))
                    throw new InvalidOperationException("A native raid troop has no exact party and character.");
                var previous = order.LastOrDefault();
                if (previous?.PartyId == party && previous.CharacterId == troop)
                    previous.HealthyCount++;
                else
                    order.Add(new CoopNavalTroop { PartyId = party, CharacterId = troop, HealthyCount = 1 });
            }
            return order.ToArray();
        }

        private static FlattenedTroopRoster FlattenRaidRoster(TroopRoster source, MapEventParty party, ref int localSeed)
        {
            // Local descriptor numbers keep preparation from consuming the campaign's saved troop seed.
            var result = new FlattenedTroopRoster(source.TotalManCount);
            foreach (var stack in source.GetTroopRoster())
            {
                var character = stack.Character;
                bool hero = party != null && character.IsHero;
                if (hero && (party.WoundedInBattle.Contains(character) || party.DiedInBattle.Contains(character))) continue;
                int count = hero ? 1 : stack.Number;
                for (int index = 0; index < count; index++)
                {
                    bool wounded = hero ? character.HeroObject.IsWounded : index < stack.WoundedNumber;
                    var descriptor = new UniqueTroopDescriptor(localSeed++);
                    result[descriptor] = new FlattenedTroopRosterElement(character,
                        wounded ? RosterTroopState.Wounded : RosterTroopState.Active, uniqueNo: descriptor);
                }
            }
            return result;
        }

        private static CoopOpenSeaOpening CreateOpening(MissionInitializerRecord record, MapEvent battle)
        {
            if (!BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string campaignId))
                throw new InvalidDataException("No active campaign identity for the naval opening.");

            var atmosphere = record.AtmosphereOnCampaign;
            atmosphere.NauticalInfo.UsesNavalSimulatedWater = 1;
            return new CoopOpenSeaOpening
            {
                Schema = CoopOpenSeaOpening.CurrentSchema,
                OpeningId = Guid.NewGuid().ToString("N"),
                Session = CoopCampaignMissionChannel.HostSession,
                CampaignId = campaignId,
                ContentProfileId = CoopCampaignContentRuntime.GetLocalId(),
                Scene = record.SceneName,
                SceneLevels = record.SceneLevels ?? string.Empty,
                SceneHasMapPatch = record.SceneHasMapPatch,
                PatchX = record.PatchCoordinates.x,
                PatchY = record.PatchCoordinates.y,
                EncounterDirectionX = record.PatchEncounterDir.x,
                EncounterDirectionY = record.PatchEncounterDir.y,
                Atmosphere = BattleDetector.CreateCampaignAtmosphereSnapshot(atmosphere, "naval-native-initializer"),
                PlayerSide = battle.PlayerSide.ToString()
            };
        }

        private static void PublishOpening(CoopOpenSeaOpening opening)
        {
            if (!opening.IsValid())
                throw new InvalidDataException("The captured scene, atmosphere or fleet is invalid.");

            byte[] bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(opening));
            if (bytes.Length > CoopOpenSeaOpening.MaxBytes)
                throw new InvalidDataException("The naval opening exceeds its payload limit.");

            string path = Path.Combine(CoopCampaignMissionChannel.DirectoryFor(opening.Session), CoopOpenSeaOpening.FileName);
            CoopCampaignMissionChannel.WriteAtomic(path, bytes);
            ModLogger.Info("CoopOpenSeaOpening: captured " + opening.Scene + " opening=" + opening.OpeningId + ".");
            CoopPerkSeaRuleAudit.RunOnce();
        }

        private static CoopOpenSeaShip[] CaptureFleet(MapEvent battle, BattleSideEnum side)
        {
            var ships = battle.PartiesOnSide(side).Where(party => party.Party.MobileParty != null &&
                    (battle.IsBlockade || battle.IsBlockadeSallyOut || party.Party.MobileParty.IsCurrentlyAtSea))
                .SelectMany(party => party.Party.Ships.Where(ship => ship != null && ship.HitPoints > 0f)
                    .Select(ship => new KeyValuePair<PartyBase, Ship>(party.Party, ship))).ToList();
            if (ships.Count > CoopOpenSeaOpening.MaxDeployedShipsPerSide)
                ships = TrimToStockDeployment(battle, side, ships);
            return ships.Select(ship => CaptureShip(ship.Key, ship.Value)).ToArray();
        }

        // A side with more living ships than a mission deploys is captured as the ships the stock
        // opener would deploy, in its order. Ships left out keep their campaign state: the result is
        // written back per captured ship. On any doubt the full fleet is kept, which fails the
        // deployed-fleet check and leaves the battle in the campaign.
        private static List<KeyValuePair<PartyBase, Ship>> TrimToStockDeployment(MapEvent battle, BattleSideEnum side,
            List<KeyValuePair<PartyBase, Ship>> ships)
        {
            List<Ship> stock = CoopHostOpenSeaFleetSelection.TrySelectStockDeployment(battle, side, out string failure);
            var trimmed = stock == null ? null : stock
                .Select(ship => ships.FirstOrDefault(candidate => ReferenceEquals(candidate.Value, ship)))
                .Where(candidate => candidate.Value != null).ToList();
            if (trimmed == null || trimmed.Count == 0 || trimmed.Count > CoopOpenSeaOpening.MaxDeployedShipsPerSide)
            {
                ModLogger.Info("CoopOpenSeaOpening: fleet kept whole, the battle stays in the campaign. Side=" + side +
                    " Ships=" + ships.Count + " Reason=" + (failure ?? "stock deployment selected " +
                    (trimmed?.Count ?? 0) + " usable ships") + ".");
                return ships;
            }

            ModLogger.Info("CoopOpenSeaOpening: fleet trimmed to the stock deployment. Side=" + side +
                " Ships=" + ships.Count + " Deployed=" + trimmed.Count + ".");
            return trimmed;
        }

        private static void CaptureCrews(CoopOpenSeaOpening opening, MapEvent battle)
        {
            opening.AttackerCrew = CaptureCrew(battle, BattleSideEnum.Attacker);
            opening.DefenderCrew = CaptureCrew(battle, BattleSideEnum.Defender);
        }

        // Creating a stock troop supplier here resets the live side's troop allocation.
        // Snapshot each party's available troops and leave native selection to the opener.
        private static CoopNavalTroop[] CaptureCrew(MapEvent battle, BattleSideEnum side) =>
            battle.PartiesOnSide(side).SelectMany(party => party.Party.MemberRoster.GetTroopRoster()
                .Where(troop => troop.Number > troop.WoundedNumber)
                .Select(troop => new CoopNavalTroop
                {
                    PartyId = party.Party.Id,
                    CharacterId = troop.Character.StringId,
                    HealthyCount = troop.Number - troop.WoundedNumber
                })).ToArray();

        private static CoopOpenSeaShip CaptureShip(PartyBase owner, Ship ship)
        {
            if (!ReferenceEquals(ship.Owner, owner) || owner.MobileParty == null ||
                ship.ShipHull == null || ship.HitPoints <= 0f)
                throw new InvalidDataException("The captured ship is missing its original owner or hull.");

            IShipOrigin origin = ship;
            var damageModel = TaleWorlds.CampaignSystem.Campaign.Current.Models.CampaignShipDamageModel;
            float incomingDamageFactor = damageModel.GetShipDamage(ship, null, 1f);
            float ramDamageBonus = damageModel.GetShipDamage(ship, ship, 1f) - incomingDamageFactor;
            Ship flagship = owner.Ships.Count > 0 ? owner.FlagShip : null;
            return new CoopOpenSeaShip
            {
                OwnerId = owner.Id,
                Name = origin.Name.ToString(),
                HullId = ship.ShipHull.StringId,
                MissionShipObjectId = origin.OriginShipId,
                RandomValue = ship.RandomValue,
                HullHealth = ship.HitPoints,
                MaxHullHealth = ship.MaxHitPoints,
                SailHealth = ship.SailHitPoints,
                MaxSailHealth = ship.MaxSailHitPoints,
                CrewCapacity = ship.TotalCrewCapacity,
                IsInvulnerable = ship.IsInvulnerable,
                FigureheadId = ship.Figurehead?.StringId ?? string.Empty,
                IsOwnerFlagship = ReferenceEquals(flagship, ship),
                OwnerFlagshipFigureheadId = flagship?.Figurehead?.StringId ?? string.Empty,
                SailPatternId = ship.CustomSailPatternId ?? string.Empty,
                Parameters = new CoopOpenSeaShipParameters
                {
                    IsPlayerShip = origin.IsPlayerShip,
                    MaxFireHitPoints = origin.MaxFireHitPoints,
                    MainDeckCrewCapacity = origin.MainDeckCrewCapacity,
                    SkeletalCrewCapacity = origin.SkeletalCrewCapacity,
                    FormationGroupIndex = origin.DefaultFormationGroupIndex,
                    AdditionalArcherQuivers = origin.AdditionalArcherQuivers,
                    AdditionalThrowingWeaponStack = origin.AdditionalThrowingWeaponStack,
                    ForwardDragFactor = origin.ForwardDragFactor,
                    ShipWeightFactor = origin.ShipWeightFactor,
                    RudderSurfaceAreaFactor = origin.RudderSurfaceAreaFactor,
                    MaxRudderForceFactor = origin.MaxRudderForceFactor,
                    MaxOarForceFactor = origin.MaxOarForceFactor,
                    SailForceFactor = origin.SailForceFactor,
                    MaxOarPowerFactor = origin.MaxOarPowerFactor,
                    SailRotationSpeedFactor = origin.SailRotationSpeedFactor,
                    FurlUnfurlSpeedFactor = origin.FurlUnfurlSpeedFactor,
                    CrewShieldHitPointsFactor = origin.CrewShieldHitPointsFactor,
                    CrewMeleeDamageFactor = origin.CrewMeleeDamageFactor,
                    IncomingDamageFactor = incomingDamageFactor,
                    FireDamageResistance = ship.Figurehead != null && ship.Figurehead == DefaultFigureheads.SeaSerpent
                        ? ship.Figurehead.EffectAmount : 0f,
                    RamDamageBonus = ramDamageBonus
                },
                Upgrades = ship.ShipHull.AvailableSlots.Keys.OrderBy(slot => slot, StringComparer.Ordinal)
                    .Select(slot => new { Slot = slot, Piece = ship.GetPieceAtSlot(slot) })
                    .Where(entry => entry.Piece != null)
                    .Select(entry => new CoopOpenSeaShipUpgrade { Slot = entry.Slot, PieceId = entry.Piece.StringId })
                    .ToArray()
            };
        }
    }
}
