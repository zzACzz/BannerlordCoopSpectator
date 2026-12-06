using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NetworkMessages.FromServer;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private static bool _troopIdentityInstalled;

        private static bool OwnsTroopCharacter(CoopOpenSeaTroopCharacter character)
        {
            var mission = Mission.Current;
            var arena = mission?.GetMissionBehavior<CoopOpenSeaDuelArena>();
            if (!GameNetwork.IsServer || arena == null || !ReferenceEquals(arena.Mission, mission)) return false;
            foreach (var member in arena._crew)
                if (ReferenceEquals(member.Character, character)) return true;
            return false;
        }

        private void InstallTroopIdentity()
        {
            if (_troopIdentityInstalled) return;
            const string id = "com.coopspectator.open-sea-troop-identity";
            var harmony = new Harmony(id);
            try
            {
                foreach (var type in new[] { typeof(CreateAgent), typeof(CreateAgentVisuals) })
                    harmony.Patch(AccessTools.DeclaredMethod(type, "OnWrite"),
                        transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AdaptCharacterWireReference)));
                var targets = new[]
                {
                    new[] { "NavalAgentsLogic", "GetAgentPriority" },
                    new[] { "NavalShipAgents", "IsAgentCompatibleWithShip" },
                    new[] { "NavalTeamAgents", "UnassignExcessTroopsFromShips" },
                    new[] { "NavalTeamAgents", "ReassignAgentAux" },
                    new[] { "NavalTeamAgents", "MakeSpaceForOneAgent" },
                    new[] { "NavalTeamSideSpawnContext+<>c", "<AllocateAndDeployInitialTroopsOfPlayerTeam>b__34_1" }
                };
                foreach (var target in targets)
                {
                    var type = _naval.GetType(Logics + target[0], true);
                    var method = AccessTools.DeclaredMethod(type, target[1]) ?? throw new MissingMethodException(type.FullName, target[1]);
                    harmony.Patch(method, transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(AdaptNavalPlayerIdentity)));
                }
                harmony.Patch(AccessTools.DeclaredMethod(typeof(MultiplayerClassDivisions), "GetMPHeroClassForCharacter"),
                    prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(BeforeNavalCharacterClass)));
                harmony.Patch(AccessTools.DeclaredMethod(typeof(MultiplayerClassDivisions.MPHeroClass), "IsTroopCharacter"),
                    prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(BeforeNavalCharacterClass)));
                _troopIdentityInstalled = true;
            }
            catch { harmony.UnpatchAll(id); throw; }
        }

        private static BasicCharacterObject NavalWireCharacter(BasicCharacterObject character)
        {
            if (!(character is CoopOpenSeaTroopCharacter exact)) return character;
            if (!OwnsTroopCharacter(exact))
                throw new InvalidOperationException("An unowned naval character cannot be serialized.");
            return exact.Template;
        }

        private static void BeforeNavalCharacterClass(ref BasicCharacterObject character)
        {
            if (character is CoopOpenSeaTroopCharacter exact && OwnsTroopCharacter(exact)) character = exact.Template;
        }

        private static bool NavalPlayerTroop(Agent agent) => agent?.Character is CoopOpenSeaTroopCharacter exact &&
            ReferenceEquals(agent.Mission, Mission.Current) && OwnsTroopCharacter(exact)
            ? exact.IsPlayerCharacter : agent.IsPlayerTroop;

        private static IEnumerable<CodeInstruction> AdaptCharacterWireReference(IEnumerable<CodeInstruction> source, MethodBase __originalMethod)
        {
            var code = source.ToList();
            var getter = AccessTools.PropertyGetter(__originalMethod.DeclaringType, "Character");
            if (code.Count(instruction => instruction.Calls(getter)) != 1)
                throw new InvalidOperationException("The native character writer shape changed.");
            foreach (var instruction in code)
            {
                yield return instruction;
                if (instruction.Calls(getter))
                    yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(CoopOpenSeaDuelArena), nameof(NavalWireCharacter)));
            }
        }

        private static IEnumerable<CodeInstruction> AdaptNavalPlayerIdentity(IEnumerable<CodeInstruction> source)
        {
            var code = source.ToList();
            var getter = AccessTools.PropertyGetter(typeof(Agent), nameof(Agent.IsPlayerTroop));
            var calls = code.Where(instruction => instruction.Calls(getter)).ToArray();
            if (calls.Length != 1) throw new InvalidOperationException("The original naval player query shape changed.");
            calls[0].opcode = OpCodes.Call;
            calls[0].operand = AccessTools.Method(typeof(CoopOpenSeaDuelArena), nameof(NavalPlayerTroop));
            return code;
        }
    }
}
