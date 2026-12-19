using System;
using CoopSpectator.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ComponentInterfaces;

namespace CoopSpectator.MissionModels
{
    // Stock NavalMissionSiegeEngineCalculationModel on top of the multiplayer
    // model: ballista reload, ammunition and hull damage of a ship in a naval
    // mission. Outside a naval mission every call returns the base value.
    public sealed class CoopCampaignDerivedSiegeEngineCalculationModel : MissionSiegeEngineCalculationModel
    {
        private readonly MissionSiegeEngineCalculationModel _baseModel;

        public CoopCampaignDerivedSiegeEngineCalculationModel(MissionSiegeEngineCalculationModel baseModel)
        {
            _baseModel = baseModel ?? throw new ArgumentNullException(nameof(baseModel));
        }

        public override float CalculateReloadSpeed(Agent userAgent, float baseSpeed) =>
            CoopNavalPerks.BallistaReloadSpeed(userAgent, _baseModel.CalculateReloadSpeed(userAgent, baseSpeed));

        public override int CalculateShipSiegeWeaponAmmoCount(IShipOrigin shipOrigin, Agent captain, RangedSiegeWeapon weapon) =>
            CoopNavalPerks.BallistaAmmo(shipOrigin, weapon, _baseModel.CalculateShipSiegeWeaponAmmoCount(shipOrigin, captain, weapon));

        public override int CalculateDamage(Agent attackerAgent, float baseDamage) =>
            CoopNavalPerks.BallistaDamage(attackerAgent, _baseModel.CalculateDamage(attackerAgent, baseDamage));
    }
}
