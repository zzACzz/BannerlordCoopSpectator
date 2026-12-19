using CoopSpectator.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace CoopSpectator.MissionModels
{
    // Stock NavalMissionShipParametersModel for a co-op naval mission. The stock
    // campaign model reads the captain's Shipmaster skill and perks from
    // CharacterObject and the party from PartyBase; here they come from the battle
    // roster (CoopNavalPerks). Installed per mission by CoopOpenSeaPhysicsModels.
    internal sealed class CoopNavalShipParametersModel : MissionShipParametersModel
    {
        public override int CalculateMainDeckCrewSize(IShipOrigin shipOrigin, Agent formationUnit) =>
            CoopNavalPerks.MainDeckCrewSize(shipOrigin, formationUnit);

        // Called on every physics step of every sail: only a field read here.
        public override float CalculateWindBonus(IShipOrigin shipOrigin, Agent captain, float baseSailForceMagnitude) =>
            shipOrigin is CoopNavalShipOrigin ship ? baseSailForceMagnitude * ship.CaptainSailForceFactor : baseSailForceMagnitude;

        public override float CalculateOarForceMultiplier(Agent pilotAgent, float baseOarForce) =>
            CoopNavalPerks.OarForce(pilotAgent, baseOarForce);
    }
}
