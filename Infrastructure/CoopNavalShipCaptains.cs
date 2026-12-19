using System.Runtime.CompilerServices;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    // The captain whose perks act on a ship's crew. In campaign the captain picked
    // before the battle becomes Formation.Captain. Here the pick is kept apart
    // (FleetShip.DeploymentCommander), because the original naval code seats
    // Formation.Captain at the helm and counts on it when it moves crew. This class
    // hands the pick to the perk rules without touching the formation.
    internal static class CoopNavalShipCaptains
    {
        private sealed class Choice
        {
            internal Agent Captain;
            internal bool Away;
        }

        private static readonly ConditionalWeakTable<Formation, Choice> Choices = new ConditionalWeakTable<Formation, Choice>();

        // The picked captain while he is alive in the formation; a ship without a pick
        // keeps the captain the original code gave it. Stock takes a fighter out of
        // his ship's formation while he is away from it (in the water, or on a ship
        // no longer connected to his own) and then drops the captain for good. Here
        // the user chose otherwise (2026-12-19): the crew is without the captain's
        // bonuses while he is away and gets them back when he returns.
        internal static Agent Of(Formation formation)
        {
            if (formation == null) return null;
            if (!Choices.TryGetValue(formation, out var choice) || choice.Captain == null) return formation.Captain;
            return Leads(choice.Captain, formation) ? choice.Captain : null;
        }

        // Deployment only: null takes the pick back.
        internal static void Choose(Formation formation, Agent captain)
        {
            if (formation == null || captain == null && !Choices.TryGetValue(formation, out _)) return;
            var choice = Choices.GetOrCreateValue(formation);
            if (ReferenceEquals(choice.Captain, captain)) return;
            choice.Captain = captain;
            choice.Away = false;
            RefreshCrew(formation);
        }

        // On the mission tick: recount the crew once when the picked captain falls or
        // leaves the formation, and once when he is back.
        internal static void Follow(Mission mission)
        {
            foreach (var team in new[] { mission?.AttackerTeam, mission?.DefenderTeam })
                if (team != null)
                    foreach (var formation in team.FormationsIncludingEmpty) Follow(formation);
        }

        private static void Follow(Formation formation)
        {
            if (formation == null || !Choices.TryGetValue(formation, out var choice) || choice.Captain == null) return;
            bool away = !Leads(choice.Captain, formation);
            if (away == choice.Away) return;
            choice.Away = away;
            RefreshCrew(formation);
        }

        private static bool Leads(Agent captain, Formation formation) =>
            captain.IsActive() && ReferenceEquals(captain.Formation, formation);

        // Stock Formation.OnCaptainChanged, and the oar force of the seated rowers,
        // which stock counts only when a rower sits down.
        private static void RefreshCrew(Formation formation)
        {
            formation.ApplyActionOnEachUnit(agent =>
            {
                if (agent.IsActive()) agent.UpdateAgentProperties();
            });
            CoopNavalCrewShips.RefreshOarForce(formation);
        }
    }
}
