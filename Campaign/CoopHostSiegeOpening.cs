using System;
using System.Linq;
using System.Reflection;
using CoopSpectator.Campaign.SiegeAmbush;
using CoopSpectator.Infrastructure;
using CoopSpectator.Infrastructure.SiegeAmbush;
using CoopSpectator.Network.Messages;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Campaign
{
    // Immutable values from the typed campaign opener; no Mission/SiegeEvent or
    // campaign siege-weapon object survives in this reservation after unloading.
    internal sealed class CoopHostSiegeOpening
    {
        internal readonly string Scene, Shell, SettlementId, SiegeState;
        internal readonly int WallLevel;
        private readonly bool _playerAttacker, _hasTower, _withDeployment;
        private readonly bool _ambush;
        private readonly float[] _walls;
        private readonly CoopHostSiegeEngine[] _attackers, _defenders;

        internal CoopHostSiegeOpening(string method, object[] args, MapEvent battle)
        {
            var settlement = battle?.MapEventSettlement;
            _ambush = SiegeAmbushCampaignBattleAdapter.IsCampaignStage(battle, settlement);
            if ((battle?.IsSiegeAssault != true && !_ambush) || settlement?.IsFortification != true ||
                settlement.SiegeEvent == null || settlement.CurrentSiegeState != Settlement.SiegeState.OnTheWalls)
                throw new InvalidOperationException("A current on-the-walls siege assault is required.");
            _withDeployment = method == "OpenSiegeMissionWithDeployment";
            if (args == null || args.Length != (_withDeployment ? 9 : 3))
                throw new InvalidOperationException("The typed native siege signature changed.");
            Shell = _withDeployment ? CoopHostSiegeContract.WithDeployment : CoopHostSiegeContract.NoDeployment;
            bool sally = (bool)args[_withDeployment ? 7 : 1];
            bool relief = (bool)args[_withDeployment ? 8 : 2];
            if (_ambush ? !_withDeployment || !sally || relief :
                !CoopHostSiegeContract.IsSupportedOpening(true, sally, relief, Shell))
                throw new InvalidOperationException("The typed siege opener does not match its campaign scenario.");
            Scene = args[0] as string;
            SettlementId = settlement.StringId;
            SiegeState = settlement.CurrentSiegeState.ToString();
            WallLevel = settlement.Town.GetWallLevel();
            _playerAttacker = battle.PlayerSide == BattleSideEnum.Attacker;
            _walls = settlement.SettlementWallSectionHitPointsRatioList.ToArray();
            if (string.IsNullOrWhiteSpace(Scene) ||
                !string.Equals(Scene, settlement.LocationComplex.GetLocationWithId("center").GetSceneName(WallLevel), StringComparison.Ordinal))
                throw new InvalidOperationException("Native siege scene does not match this settlement/upgrade.");
            if (_withDeployment)
            {
                if ((int)args[6] != WallLevel || (bool)args[5] != _playerAttacker ||
                    !CoopHostSiegeContract.SameWalls(args[1] as float[], _walls))
                    throw new InvalidOperationException("Native siege wall/side parameters differ.");
                _hasTower = (bool)args[2];
                _attackers = ReadWeapons(args[3] as System.Collections.Generic.IEnumerable<MissionSiegeWeapon>);
                _defenders = ReadWeapons(args[4] as System.Collections.Generic.IEnumerable<MissionSiegeWeapon>);
            }
        }

        internal MissionInitializerRecord CreateInitializer()
        {
            Type missions = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
                a.GetName().Name == "SandBox")?.GetType("SandBox.SandBoxMissions", true);
            MethodInfo factory = missions?.GetMethod("CreateSandBoxMissionInitializerRecord", BindingFlags.Static | BindingFlags.Public);
            if (factory == null) throw new InvalidOperationException("Native siege initializer factory unavailable.");
            int upgradeLevel = _withDeployment ? WallLevel : 3;
            string levels = TaleWorlds.CampaignSystem.Campaign.Current.Models.LocationModel.GetUpgradeLevelTag(upgradeLevel) + " siege";
            return (MissionInitializerRecord)factory.Invoke(null, new object[] {
                Scene, levels, false, Enum.Parse(factory.GetParameters()[3].ParameterType, "Town") });
        }

        internal void ValidateSnapshot(BattleSnapshotMessage snapshot)
        {
            var context = snapshot?.ScenarioContext?.SiegeContext;
            if (!(_ambush ? IsAmbushSnapshot(snapshot) : IsSupportedSnapshot(snapshot)) || snapshot.MapScene != Scene ||
                snapshot.MultiplayerScene != Scene || snapshot.MapPatchSceneIndex >= 0 ||
                snapshot.HasPatchEncounterDirection || snapshot.MapPatchNormalizedX != 0 || snapshot.MapPatchNormalizedY != 0 ||
                context.MissionShell != Shell || context.SettlementId != SettlementId ||
                context.CurrentSiegeState != SiegeState || context.WallLevel != WallLevel ||
                !CoopHostSiegeContract.SameWalls(_walls, context.WallHitPointRatios) ||
                (string.Equals(snapshot.PlayerSide, "Attacker", StringComparison.OrdinalIgnoreCase) != _playerAttacker))
                throw new InvalidOperationException("Captured host siege does not match its typed opening.");
            {
                if ((_withDeployment && context.HasAnySiegeTower != _hasTower) ||
                    !CoopHostSiegeContract.TryPlanEngineSide(_withDeployment ? _attackers : ReadSnapshots(context.AttackerSiegeEngines), ReadSnapshots(context.AttackerSiegeEngines),
                        ReadSnapshots(context.AttackerSiegeEngines), out _, out _) ||
                    !CoopHostSiegeContract.TryPlanEngineSide(_withDeployment ? _defenders : ReadSnapshots(context.DefenderSiegeEngines), ReadSnapshots(context.DefenderSiegeEngines),
                        ReadSnapshots(context.DefenderSiegeEngines), out _, out _))
                    throw new InvalidOperationException("Captured host siege engines differ from native opener arguments.");
            }
        }

        internal static bool IsSupportedSnapshot(BattleSnapshotMessage snapshot) =>
            snapshot?.ScenarioContext?.ScenarioKind == "Siege" && snapshot.ScenarioContext.IsSiegeBattle &&
            snapshot.ScenarioContext.SiegeContext?.SiegeSubtype == "SiegeAssault" &&
            snapshot.ScenarioContext.SiegeContext.HasMissionInitializerRecord &&
            snapshot.ScenarioContext.SiegeContext.MissionInitializerSceneName == snapshot.MapScene &&
            !string.IsNullOrWhiteSpace(snapshot.ScenarioContext.SiegeContext.SettlementId) &&
            CoopHostSiegeContract.IsSupportedOpening(true, false, false, snapshot.ScenarioContext.SiegeContext.MissionShell);

        internal static bool IsAmbushSnapshot(BattleSnapshotMessage snapshot) =>
            SiegeAmbushScenarioContract.IsSiegeAmbushScenario(snapshot?.ScenarioContext) &&
            snapshot.ScenarioContext.SiegeContext.MissionShell == CoopHostSiegeContract.WithDeployment &&
            snapshot.ScenarioContext.SiegeContext.HasMissionInitializerRecord &&
            !snapshot.ScenarioContext.SiegeContext.MissionInitializerSceneHasMapPatch &&
            snapshot.ScenarioContext.SiegeContext.MissionInitializerSceneName == snapshot.MapScene &&
            snapshot.PlayerSide == "Defender";

        private static CoopHostSiegeEngine[] ReadWeapons(System.Collections.Generic.IEnumerable<MissionSiegeWeapon> source)
        {
            if (source == null) throw new InvalidOperationException("Native siege engine side missing.");
            return source.Select(w => w == null ? throw new InvalidOperationException("Null native siege weapon.") :
                new CoopHostSiegeEngine(w.Type?.StringId, w.Index, w.Health, w.MaxHealth)).ToArray();
        }

        internal static CoopHostSiegeEngine[] ReadSnapshots(System.Collections.Generic.IEnumerable<BattleSiegeEngineSnapshotMessage> source)
        {
            if (source == null) return null;
            return source.Select(w => w == null ? new CoopHostSiegeEngine(null, -1, 0, 0) :
                new CoopHostSiegeEngine(w.EngineTypeId, w.Index, w.Health, w.MaxHealth)).ToArray();
        }
    }
}
