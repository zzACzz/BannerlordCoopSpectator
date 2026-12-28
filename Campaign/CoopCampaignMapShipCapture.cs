using System;
using System.Collections.Generic;
using CoopSpectator.Infrastructure;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace CoopSpectator.Campaign
{
    // Host only, read only. Describes the ship the campaign map draws for a party
    // at sea, from the same data NavalMobilePartyVisual uses (flagship hull,
    // upgrade pieces, sail colours, banner), or its raft. Nothing is written to
    // the campaign and no campaign object is created.
    internal static class CoopCampaignMapShipCapture
    {
        private sealed class Entry
        {
            public Ship Flagship;
            public ShipHull FerryHull;
            public uint Color1;
            public uint Color2;
            public Banner Banner;
            public string Pattern;
            public string Text;
        }

        private static readonly Dictionary<string, Entry> Known = new Dictionary<string, Entry>();
        private static string _raftText;
        private static DateTime _nextFailureLogUtc = DateTime.MinValue;

        internal static void Reset() { Known.Clear(); }

        internal static bool TryCapture(string entityId, MobileParty party, out string text, out bool raft)
        {
            text = null; raft = false;
            try
            {
                // NavalMobilePartyVisual.HasNavalVisual / RefreshPartyIcon: a ship is
                // drawn at sea, outside a settlement unless the party is entering a port.
                if (party == null || !party.IsCurrentlyAtSea ||
                    (party.CurrentSettlement != null && !party.IsTargetingPort))
                    return Forget(entityId);
                if (party.IsInRaftState)
                {
                    if (_raftText == null && !CoopCampaignMapShipCodec.TryEncodeText(
                            new CoopCampaignMapShip { Prefab = CoopCampaignMapShip.RaftPrefab }, out _raftText))
                        return Forget(entityId);
                    Known.Remove(entityId);
                    text = _raftText; raft = true;
                    return true;
                }

                Ship flagship = null;
                ShipHull ferryHull = null;
                if (party.IsInFerryState) ferryHull = ResolveFerryHull();
                else if (party.Ships != null && party.Ships.Count > 0) flagship = party.Party?.FlagShip;
                ShipHull hull = ferryHull ?? flagship?.ShipHull;
                if (hull == null) return Forget(entityId);

                uint color1 = 4291609515u, color2 = 4291609515u;
                Banner banner = null;
                string pattern = string.Empty;
                if (flagship != null)
                {
                    if (ShipHelper.TryGetSailColors(flagship, out var colors)) { color1 = colors.sailColor1; color2 = colors.sailColor2; }
                    if (!ShipHelper.TryGetShipBanner(flagship, out banner)) banner = null;
                    pattern = flagship.CustomSailPatternId ?? string.Empty;
                }

                if (Known.TryGetValue(entityId, out Entry known) && ReferenceEquals(known.Flagship, flagship) &&
                    ReferenceEquals(known.FerryHull, ferryHull) && known.Color1 == color1 && known.Color2 == color2 &&
                    ReferenceEquals(known.Banner, banner) && known.Pattern == pattern)
                {
                    text = known.Text;
                    return true;
                }

                MissionShipObject model = MBObjectManager.Instance.GetObject<MissionShipObject>(hull.MissionShipObjectId);
                var ship = new CoopCampaignMapShip
                {
                    Prefab = model?.Prefab ?? string.Empty, Scale = hull.MapVisualScale,
                    Seed = flagship?.RandomValue ?? 0, SailPattern = pattern,
                    SailColor1 = color1, SailColor2 = color2,
                    BannerCode = banner?.Serialize() ?? string.Empty
                };
                if (flagship != null)
                    foreach (ShipVisualSlotInfo piece in flagship.GetShipVisualSlotInfos())
                        ship.Pieces.Add(new[] { piece.VisualSlotTag, piece.VisualPieceId });
                if (!CoopCampaignMapShipCodec.TryEncodeText(ship, out string encoded))
                {
                    LogFailure("the ship description is outside the allowed bounds. Prefab=" + ship.Prefab +
                        " Pieces=" + ship.Pieces.Count + " Scale=" + ship.Scale);
                    return Forget(entityId);
                }
                Known[entityId] = new Entry
                {
                    Flagship = flagship, FerryHull = ferryHull, Color1 = color1, Color2 = color2,
                    Banner = banner, Pattern = pattern, Text = encoded
                };
                text = encoded;
                return true;
            }
            catch (Exception ex)
            {
                LogFailure(ex.GetType().Name + ": " + ex.Message);
                return Forget(entityId);
            }
        }

        // A ship refitted in port keeps the same Ship object, so nothing is kept
        // for a party that is not drawn as a ship right now.
        private static bool Forget(string entityId)
        {
            if (entityId != null) Known.Remove(entityId);
            return false;
        }

        // NavalDLCViewHelpers.ShipVisualHelper.GetFerryShipHullForSettlement.
        private static ShipHull ResolveFerryHull()
        {
            string culture = TaleWorlds.CampaignSystem.Campaign.Current?.PlayerDataForNavalAutoTravel?
                .DeparturedVillageWithFerry?.Culture?.StringId;
            string id;
            switch (culture)
            {
                case "empire": id = "empire_trade_ship"; break;
                case "aserai": id = "central_light_ship"; break;
                case "vlandia": id = "western_trade_ship"; break;
                case "khuzait": id = "eastern_trade_ship"; break;
                default: id = "northern_trade_ship"; break;
            }
            return MBObjectManager.Instance.GetObject<ShipHull>(id);
        }

        private static void LogFailure(string reason)
        {
            DateTime now = DateTime.UtcNow;
            if (now < _nextFailureLogUtc) return;
            _nextFailureLogUtc = now.AddSeconds(30);
            ModLogger.Info("CoopCampaignMapShipCapture: no ship for a party at sea, the land figure stays. Reason=" + reason);
        }
    }
}
