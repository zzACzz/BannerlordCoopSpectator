using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CoopSpectator.Infrastructure;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace CoopSpectator.Campaign
{
    // A side can own more ships than a naval mission deploys (a besieging army in a port blockade had 29).
    // The stock opener NavalMissions.OpenNavalBattleMission does not deploy them all either: it asks
    // NavalDLC's ShipDeploymentModel for each team's ordered ship list and deploys the first
    // NetDeploymentLimit entries (at most 8 per team). This class asks the same model the same questions
    // in the same order, so a large fleet is captured as the ships the campaign battle would have used.
    // It only reads campaign state. Any failure returns null and the caller keeps the full fleet, which
    // leaves the battle in the campaign as before.
    internal static class CoopHostOpenSeaFleetSelection
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public;

        internal static List<Ship> TrySelectStockDeployment(MapEvent battle, BattleSideEnum side, out string failure)
        {
            failure = null;
            try
            {
                Assembly naval = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(item => item.GetName().Name == "NavalDLC");
                if (naval == null)
                {
                    failure = "NavalDLC is not loaded";
                    return null;
                }

                Type managerType = naval.GetType("NavalDLC.NavalDLCManager", true);
                object manager = managerType.GetField("Instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
                object models = manager == null ? null : managerType.GetProperty("GameModels", Instance)?.GetValue(manager);
                object model = models?.GetType().GetProperty("ShipDeploymentModel", Instance)?.GetValue(models);
                Type modelType = naval.GetType("NavalDLC.ComponentInterfaces.ShipDeploymentModel", true);
                Type limitType = naval.GetType("NavalDLC.Missions.MissionLogics.NavalShipDeploymentLimit", true);
                PropertyInfo netLimit = limitType.GetProperty("NetDeploymentLimit", Instance);
                MethodInfo teamLimit = modelType.GetMethod("GetTeamShipDeploymentLimit", Instance);
                MethodInfo fill = modelType.GetMethod("FillShipsOfTeamParties", Instance);
                if (model == null || netLimit == null || teamLimit == null || fill == null)
                {
                    failure = "the stock ship deployment model is unavailable";
                    return null;
                }

                MBReadOnlyList<MapEventParty> sideParties = battle.GetMapEventSide(side).Parties;
                var selected = new List<Ship>();
                if (side != battle.PlayerSide)
                {
                    var parties = new MBList<MapEventParty>();
                    parties.AddRange(sideParties);
                    object limit = teamLimit.Invoke(model, new object[] { parties });
                    AddDeployed(model, fill, netLimit, parties, limit, new MBList<IShipOrigin>(), selected);
                    return selected;
                }

                MethodInfo playerTeams = modelType.GetMethod("GetMapEventPartiesOfPlayerTeams", Instance);
                MethodInfo playerLimits = modelType.GetMethod("GetShipDeploymentLimitsOfPlayerTeams", Instance);
                MethodInfo playerShip = modelType.GetMethod("GetSuitablePlayerShip", Instance);
                if (playerTeams == null || playerLimits == null || playerShip == null)
                {
                    failure = "the stock player team deployment methods are unavailable";
                    return null;
                }

                var teams = new object[] { sideParties, battle.IsPlayerSergeant(), null, null, null };
                playerTeams.Invoke(model, teams);
                var playerParty = teams[2] as MapEventParty;
                var playerTeam = teams[3] as MBList<MapEventParty>;
                var allyTeam = teams[4] as MBList<MapEventParty>;
                if (playerParty == null || playerTeam == null || allyTeam == null)
                {
                    failure = "the stock player team split returned no player party";
                    return null;
                }

                var limits = new object[] { playerTeam, allyTeam, null, null };
                playerLimits.Invoke(model, limits);
                var playerShips = new MBList<IShipOrigin>();
                if (playerShip.Invoke(model, new object[] { playerParty, playerTeam }) is Ship suitable)
                    playerShips.Add(suitable);
                AddDeployed(model, fill, netLimit, playerTeam, limits[2], playerShips, selected);
                if (allyTeam.Count > 0)
                    AddDeployed(model, fill, netLimit, allyTeam, limits[3], new MBList<IShipOrigin>(), selected);
                return selected;
            }
            catch (Exception ex)
            {
                failure = (ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex).Message;
                return null;
            }
        }

        private static void AddDeployed(object model, MethodInfo fill, PropertyInfo netLimit,
            MBList<MapEventParty> parties, object limit, MBList<IShipOrigin> ships, List<Ship> selected)
        {
            fill.Invoke(model, new object[] { parties, limit, ships });
            int deployed = Math.Min((int)netLimit.GetValue(limit), ships.Count);
            for (int i = 0; i < deployed; i++)
            {
                if (ships[i] is Ship ship && !selected.Contains(ship))
                    selected.Add(ship);
            }
        }
    }
}
