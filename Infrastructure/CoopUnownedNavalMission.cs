using System.Collections.Generic;
using System.Linq;

namespace CoopSpectator.Infrastructure
{
    // A War Sails battle the campaign opened on the host without a protected
    // network opening: storyline set pieces call NavalMissions.Open* directly,
    // and unsupported encounters fall through the CampaignMission prefix. The
    // legacy mirror start must not publish a land battle for them.
    internal static class CoopUnownedNavalMission
    {
        internal const string Reason = "naval-native-mission";
        internal const string PlayerMessage =
            "Coop: this War Sails mission is not supported in co-op yet. " +
            "The host plays it alone; guests stay on the campaign map.";

        // Every NavalMissions battle opener adds this logic. The nautical water
        // flag is not used: the stock weather model also raises it for a land
        // battle whose map position lies on river or water terrain.
        internal const string ShipsLogicType = "NavalDLC.Missions.MissionLogics.NavalShipsLogic";

        internal static bool Matches(IEnumerable<string> behaviorTypes) =>
            behaviorTypes?.Contains(ShipsLogicType) ?? false;
    }
}
