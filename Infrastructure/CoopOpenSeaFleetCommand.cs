using System.Collections.Generic;
using System.Linq;

namespace CoopSpectator.Infrastructure
{
    internal static class CoopOpenSeaFleetCommand
    {
        // Roles: 1 side commander, 2 captain, 0 none. Once captains lead (from
        // the battle start), a captain commands every ship assigned to him, up
        // to the whole fleet, and the commander keeps the rest.
        internal static int Resolve(int role, IEnumerable<int> allowed, bool captainsLead, IEnumerable<int> captainedByOthers,
            IEnumerable<int> captainedByActor, IEnumerable<int> commandable, out int[] formations)
        {
            var granted = new HashSet<int>(allowed);
            if (captainsLead)
            {
                granted.ExceptWith(captainedByOthers);
                if (role != 1)
                {
                    granted.UnionWith(captainedByActor);
                    if (granted.Count > 0) role = 2;
                }
            }
            formations = role == 0 ? new int[0] : commandable.Where(granted.Contains).Distinct().OrderBy(index => index).ToArray();
            return formations.Length == 0 ? 0 : role;
        }
    }
}
