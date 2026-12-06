using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using HarmonyLib;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using GameMission = TaleWorlds.MountAndBlade.Mission;

namespace CoopSpectator.Campaign
{
    // Native DLC hit progression needs the completed battle's kind after its
    // mission has been destroyed. Never manufacture or replace Mission.Current.
    internal sealed class CoopCombatXpReplayScope : IDisposable
    {
        private const string PatchId = "com.coopspectator.combat-xp-replay-context";
        private static readonly object InstallLock = new object();
        private static bool _installed;
        [ThreadStatic] private static CoopCombatXpReplayScope _current;

        private readonly CoopCombatXpReplayScope _previous;
        private readonly bool _naval;
        private readonly int _thread;
        private bool _disposed;

        private CoopCombatXpReplayScope(bool naval)
        {
            _previous = _current;
            _naval = naval;
            _thread = Thread.CurrentThread.ManagedThreadId;
            _current = this;
        }

        internal static IDisposable Enter(bool naval)
        {
            EnsureInstalled();
            return new CoopCombatXpReplayScope(naval);
        }

        public void Dispose()
        {
            if (_disposed) return;
            if (_thread != Thread.CurrentThread.ManagedThreadId || !ReferenceEquals(_current, this))
                throw new InvalidOperationException("Combat XP replay scopes must close on their owning thread in reverse order.");
            _current = _previous;
            _disposed = true;
        }

        private static void EnsureInstalled()
        {
            lock (InstallLock)
            {
                if (_installed) return;
                // Land campaigns can run without this optional assembly. Do not
                // load it, and allow a later campaign to activate it normally.
                var assembly = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(item => item.GetName().Name == "NavalDLC");
                if (assembly == null) return;
                var type = assembly.GetType("NavalDLC.CharacterDevelopment.NavalSkillLevellingManager", true);
                var signature = typeof(SkillLevelingManager).GetMethod(nameof(SkillLevelingManager.OnCombatHit))
                    .GetParameters().Select(parameter => parameter.ParameterType).ToArray();
                var target = AccessTools.DeclaredMethod(type, nameof(SkillLevelingManager.OnCombatHit), signature);
                if (target == null || target.IsStatic || target.ReturnType != typeof(void))
                    throw new MissingMethodException(type.FullName, nameof(SkillLevelingManager.OnCombatHit));
                var adapter = AccessTools.DeclaredMethod(typeof(CoopCombatXpReplayScope), nameof(RouteBattleKind));
                var harmony = new Harmony(PatchId);
                try
                {
                    harmony.Patch(target, transpiler: new HarmonyMethod(adapter));
                    _installed = true;
                }
                catch
                {
                    harmony.Unpatch(target, adapter);
                    throw;
                }
            }
        }

        private static IEnumerable<CodeInstruction> RouteBattleKind(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var current = AccessTools.PropertyGetter(typeof(GameMission), nameof(GameMission.Current));
            var naval = AccessTools.PropertyGetter(typeof(GameMission), nameof(GameMission.IsNavalBattle));
            var matches = Enumerable.Range(0, code.Count).Where(index => code[index].Calls(naval)).ToArray();
            if (matches.Length != 1 || matches[0] == 0 || !code[matches[0] - 1].Calls(current))
                throw new InvalidOperationException("Unsupported native combat XP mission-kind lookup.");
            var replacement = new CodeInstruction(code[matches[0]])
            {
                opcode = OpCodes.Call,
                operand = AccessTools.DeclaredMethod(typeof(CoopCombatXpReplayScope), nameof(IsNavalBattle))
            };
            code[matches[0]] = replacement;
            return code;
        }

        private static bool IsNavalBattle(GameMission mission) =>
            _current != null ? _current._naval : mission.IsNavalBattle;
    }
}
