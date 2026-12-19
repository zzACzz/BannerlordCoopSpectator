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
            internal bool Lost;
        }

        private static readonly ConditionalWeakTable<Formation, Choice> Choices = new ConditionalWeakTable<Formation, Choice>();

        // The picked captain while he is alive in the formation. A ship whose picked
        // captain fell has none, as in campaign; a ship without a pick keeps the
        // captain the original code gave it.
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
            choice.Lost = false;
            RefreshCrew(formation);
        }

        // Once per fallen captain the crew loses his bonuses.
        internal static void ReleaseLost(Mission mission)
        {
            foreach (var team in new[] { mission?.AttackerTeam, mission?.DefenderTeam })
                if (team != null)
                    foreach (var formation in team.FormationsIncludingEmpty) ReleaseLost(formation);
        }

        private static void ReleaseLost(Formation formation)
        {
            if (formation == null || !Choices.TryGetValue(formation, out var choice) || choice.Captain == null ||
                choice.Lost || Leads(choice.Captain, formation)) return;
            choice.Lost = true;
            RefreshCrew(formation);
        }

        private static bool Leads(Agent captain, Formation formation) =>
            captain.IsActive() && ReferenceEquals(captain.Formation, formation);

        // Stock Formation.OnCaptainChanged.
        private static void RefreshCrew(Formation formation) =>
            formation.ApplyActionOnEachUnit(agent =>
            {
                if (agent.IsActive()) agent.UpdateAgentProperties();
            });
    }
}
