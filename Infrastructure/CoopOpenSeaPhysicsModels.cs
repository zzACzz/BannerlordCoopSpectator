using System;
using System.Reflection;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    internal static class CoopOpenSeaPhysicsModels
    {
        private static Game _owner;
        private static Action _restore;

        internal static void Prepare(Game game, Assembly naval)
        {
            if (game == null)
                throw new InvalidOperationException("The naval mission has no native model owner.");
            if (ReferenceEquals(_owner, game))
                return;
            if (_owner != null)
                throw new InvalidOperationException("Another game owns the naval physics model.");

            Type managerType = naval.GetType("NavalDLC.NavalDLCManager", true);
            Type modelsType = naval.GetType("NavalDLC.GameModels", true);
            Type physicsType = naval.GetType("NavalDLC.GameComponents.NavalDLCShipPhysicsParametersModel", true);
            var singleton = managerType.GetField("Instance");
            object previousManager = singleton.GetValue(null);
            var modelsProperty = managerType.GetProperty("GameModels");
            var manager = typeof(Game).GetMethod("GetGameHandler").MakeGenericMethod(managerType).Invoke(game, null);
            Action restoreStockModel = null;
            if (manager == null)
            {
                var physics = (GameModel)Activator.CreateInstance(physicsType);
                var models = typeof(Game).GetMethod("AddGameModelsManager").MakeGenericMethod(modelsType)
                    .Invoke(game, new object[] { new GameModel[] { physics } });
                manager = typeof(Game).GetMethod("AddGameHandler").MakeGenericMethod(managerType).Invoke(game, null);
                modelsProperty.SetValue(manager, models);
                // The original submodule makes this call for every game; here no
                // submodule runs. Outside a campaign it creates the naval skills
                // only, which the original collision outcome logic reads.
                var initializeObjects = managerType.GetMethod("InitializeNavalGameObjects", new[] { typeof(Game) }) ??
                    throw new MissingMethodException(managerType.FullName, "InitializeNavalGameObjects");
                initializeObjects.Invoke(manager, new object[] { game });
                if (managerType.GetProperty("NavalSkills")?.GetValue(manager) == null)
                    throw new InvalidOperationException("The naval manager has no naval skills.");
            }
            else
            {
                // The canonical client NavalDLC submodule already registered
                // this manager for the multiplayer game.
                object models = modelsProperty.GetValue(manager) ??
                    throw new InvalidOperationException("The registered naval manager has no game models.");
                var physicsProperty = modelsType.GetProperty("ShipPhysicsParametersModel");
                if (physicsProperty.GetValue(models) == null)
                {
                    object installed = Activator.CreateInstance(physicsType);
                    physicsProperty.SetValue(models, installed);
                    restoreStockModel = () =>
                    {
                        if (ReferenceEquals(physicsProperty.GetValue(models), installed))
                            physicsProperty.SetValue(models, null);
                    };
                }
            }
            singleton.SetValue(null, manager);
            _restore = () =>
            {
                restoreStockModel?.Invoke();
                if (ReferenceEquals(singleton.GetValue(null), manager))
                    singleton.SetValue(null, previousManager);
            };
            _owner = game;
        }

        internal static void Release(Game game)
        {
            if (game == null || !ReferenceEquals(_owner, game))
                return;
            Action restore = _restore;
            _owner = null;
            _restore = null;
            restore?.Invoke();
        }

        internal static Action PrepareMission(Assembly naval)
        {
            var models = MissionGameModels.Current ?? throw new InvalidOperationException("The naval mission models are unavailable.");
            var shipModel = typeof(MissionGameModels).GetProperty(nameof(MissionGameModels.MissionShipParametersModel));
            object installedModel = null;
            if (models.MissionShipParametersModel == null)
            {
                // Stock custom battles use NavalCustomBattleMissionShipParametersModel,
                // which knows no captain skill or perk; this one reads the battle roster.
                installedModel = new CoopSpectator.MissionModels.CoopNavalShipParametersModel();
                shipModel.SetValue(models, installedModel);
            }

            var wind = naval.GetType("NavalDLC.Missions.ShipActuators.SailWindProfile", true);
            var initialized = wind.GetProperty("IsSailWindProfileInitialized");
            bool ownsWind = !(bool)initialized.GetValue(null);
            try
            {
                if (ownsWind)
                    wind.GetMethod("InitializeProfile").Invoke(null, null);
            }
            catch
            {
                if (installedModel != null)
                    shipModel.SetValue(models, null);
                throw;
            }
            return () =>
            {
                if (installedModel != null && ReferenceEquals(models.MissionShipParametersModel, installedModel))
                    shipModel.SetValue(models, null);
                if (ownsWind && (bool)initialized.GetValue(null))
                    wind.GetMethod("FinalizeProfile").Invoke(null, null);
            };
        }
    }
}
