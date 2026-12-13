using System;
using System.IO;
using System.Linq;
using System.Text;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using Newtonsoft.Json;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.Core;

namespace CoopSpectator.Campaign
{
    internal static class CoopOpenSeaCampaignOutcome
    {
        internal static Action Prepare(MapEvent battle, BattleSnapshotMessage snapshot,
            CoopBattleResultBridgeFile.BattleResultSnapshot result)
        {
            var scenario = snapshot.ScenarioContext;
            bool naval = CoopOpenSeaOpening.IsNavalScenario(scenario?.ScenarioKind);
            if (result.OpenSeaFleet == null)
            {
                if (naval)
                    throw new InvalidDataException("The naval result has no fleet state.");
                return null;
            }

            string session = CoopCampaignMissionChannel.HostSession;
            if (!naval || !result.IsFinalStage || result.IsSynthetic || result.MapScene != snapshot.MapScene ||
                result.CampaignBindingVersion != CoopBattleResultCampaignGuardContract.CurrentCampaignBindingVersion ||
                battle?.IsPlayerMapEvent != true || scenario.CampaignBattleType != battle.EventType.ToString() ||
                !Guid.TryParseExact(session, "N", out _))
                throw new InvalidDataException("The ship result does not belong to a restored naval encounter.");

            byte[] bytes = CoopCampaignMissionChannel.ReadBounded(Path.Combine(
                CoopCampaignMissionChannel.DirectoryFor(session), CoopOpenSeaOpening.FileName),
                CoopOpenSeaOpening.MaxBytes);
            string digest = CoopCampaignMissionChannel.Digest(bytes);
            var opening = JsonConvert.DeserializeObject<CoopOpenSeaOpening>(Encoding.UTF8.GetString(bytes));
            if (opening == null || opening.Session != session || opening.CampaignId != snapshot.CampaignId ||
                opening.OpeningId != snapshot.BattleInstanceId || opening.Scene != snapshot.MapScene ||
                opening.ContentProfileId != scenario.ContentProfileId || opening.ScenarioKind != scenario.ScenarioKind ||
                !opening.MatchesCampaignBattleType(scenario.CampaignBattleType) ||
                opening.PlayerSide != battle.PlayerSide.ToString() || opening.PlayerSide != snapshot.PlayerSide ||
                result.PlayerSide != opening.PlayerSide ||
                !CoopOpenSeaSceneBinding.TryDecodeForScenario(scenario, out var sceneBinding) ||
                !sceneBinding.MatchesOpening(opening, digest) ||
                !MatchesEncounter(battle, opening) ||
                (opening.IsRaid && (!CoopHostOpenSeaOpening.TryResolveRaidNavalSide(battle, out var navalSide) ||
                    navalSide.ToString() != opening.RaidNavalSide)) ||
                !result.OpenSeaFleet.MatchesOutcome(opening, digest, 1, result.WinnerSide, result.PlayerSide))
                throw new InvalidDataException("The fleet outcome does not match the protected naval opening.");

            var encounter = PlayerEncounter.Current;
            if (encounter == null || !ReferenceEquals(PlayerEncounter.Battle, battle))
                throw new InvalidDataException("The naval outcome has no exact restored encounter owner.");
            var ships = BindFleet(battle, BattleSideEnum.Attacker, opening.Attacker, result.OpenSeaFleet.Attacker)
                .Concat(BindFleet(battle, BattleSideEnum.Defender, opening.Defender, result.OpenSeaFleet.Defender))
                .ToArray();
            return () =>
            {
                // Resolve every ship before changing any of them. Native callbacks
                // for the crew outcome may have changed the encounter or fleet.
                if (!ReferenceEquals(PlayerEncounter.Current, encounter) || !ReferenceEquals(PlayerEncounter.Battle, battle) ||
                    !MatchesEncounter(battle, opening) || ships.Any(binding =>
                    !ReferenceEquals(binding.Ship, ResolveShip(battle, binding.Side, binding.Expected))))
                    throw new InvalidOperationException("The restored fleet changed before naval writeback.");

                foreach (var binding in ships)
                    ApplyHealth(binding.Ship, binding.Final);
                foreach (var binding in ships)
                    if (binding.Final.Sunk && binding.Ship.Owner != null)
                        DestroyShipAction.Apply(binding.Ship);
                // Preserve the original naval mission's surviving captured set.
                // Native PlayerEncounter/MapEvent owns continuation and loot;
                // this boundary does not choose recipients or transfer ownership.
                foreach (var binding in ships)
                    if (binding.Final.Captured && !encounter.CapturedShipsInEncounter.Contains(binding.Ship))
                        encounter.CapturedShipsInEncounter.Add(binding.Ship);
            };
        }

        private static bool MatchesEncounter(MapEvent battle, CoopOpenSeaOpening opening)
        {
            var settlement = battle.MapEventSettlement;
            return opening.IsRaid
                ? settlement?.StringId == opening.RaidSettlementId && MatchesRaidSettlementScene(battle, opening.Scene)
                : opening.MatchesFleetEncounter(battle.EventType.ToString(), settlement?.StringId,
                    battle.IsNavalMapEvent, settlement?.HasPort == true, settlement?.IsVillage == true);
        }

        internal static bool MatchesRaidSettlementScene(MapEvent battle, string scene)
        {
            var settlement = battle?.MapEventSettlement;
            return settlement?.IsVillage == true && !string.IsNullOrEmpty(scene) &&
                settlement.LocationComplex?.GetScene("village_center", 1) == scene;
        }

        private static (BattleSideEnum Side, CoopOpenSeaShip Expected, Ship Ship, CoopOpenSeaShipState Final)[]
            BindFleet(MapEvent battle, BattleSideEnum side, CoopOpenSeaShip[] expected, CoopOpenSeaShipState[] final) =>
                expected.Select((ship, index) => (side, ship, ResolveShip(battle, side, ship), final[index])).ToArray();

        private static Ship ResolveShip(MapEvent battle, BattleSideEnum side, CoopOpenSeaShip expected)
        {
            var owner = battle.GetMapEventSide(side).Parties.Select(party => party.Party)
                .SingleOrDefault(party => party.IsMobile && party.Id == expected.OwnerId);
            Ship ship = owner?.Ships.SingleOrDefault(candidate => candidate != null &&
                candidate.RandomValue == expected.RandomValue && candidate.ShipHull?.StringId == expected.HullId);
            if (ship == null || !ReferenceEquals(ship.Owner, owner) ||
                ((IShipOrigin)ship).OriginShipId != expected.MissionShipObjectId ||
                ship.HitPoints != expected.HullHealth || ship.SailHitPoints != expected.SailHealth ||
                ship.MaxHitPoints != expected.MaxHullHealth || ship.MaxSailHitPoints != expected.MaxSailHealth ||
                ship.IsInvulnerable != expected.IsInvulnerable ||
                (ship.Figurehead?.StringId ?? string.Empty) != expected.FigureheadId ||
                (ship.CustomSailPatternId ?? string.Empty) != expected.SailPatternId ||
                !MatchesUpgrades(ship, expected))
                throw new InvalidDataException("The restored campaign is missing the exact original ship: " + expected.OwnerId + ".");
            return ship;
        }

        private static bool MatchesUpgrades(Ship ship, CoopOpenSeaShip expected)
        {
            var equipped = ship.ShipHull.AvailableSlots.Keys
                .Select(slot => (Slot: slot, PieceId: ship.GetPieceAtSlot(slot)?.StringId))
                .Where(entry => entry.PieceId != null)
                .ToDictionary(entry => entry.Slot, entry => entry.PieceId, StringComparer.Ordinal);
            return equipped.Count == expected.Upgrades.Length && expected.Upgrades.All(upgrade =>
                equipped.TryGetValue(upgrade.Slot, out string pieceId) && pieceId == upgrade.PieceId);
        }

        private static void ApplyHealth(Ship ship, CoopOpenSeaShipState final)
        {
            ship.HitPoints = final.HullHealth;
            ship.SailHitPoints = final.SailHealth;
        }
    }
}
