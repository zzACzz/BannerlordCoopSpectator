#if !COOPSPECTATOR_DEDICATED
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.MissionBehaviors
{
    internal sealed partial class CoopOpenSeaDuelClient
    {
        private Type _replicaAgentType;
        private MethodInfo[] _replicaAgentBlocks;
        private readonly List<AgentComponent> _replicaAgentComponents = new List<AgentComponent>();
        private sealed class ReplicaAgentRegistration
        {
            internal readonly CoopOpenSeaDuelClient Owner;
            internal readonly Agent Agent;
            internal ReplicaAgentRegistration(CoopOpenSeaDuelClient owner, Agent agent) { Owner = owner; Agent = agent; }
        }
        private static readonly ConditionalWeakTable<AgentComponent, ReplicaAgentRegistration> ReplicaAgentOwners =
            new ConditionalWeakTable<AgentComponent, ReplicaAgentRegistration>();

        private void PrepareReplicaAgents()
        {
            _replicaAgentType = _naval.GetType("NavalDLC.Missions.AgentNavalComponent", true);
            _replicaAgentBlocks = new[] { "SetCanDrown", "SetCanBurn", "SetBlockOffShipConsideration",
                "SetBlockFormationCleanupOnShipAdabandonment" }.Select(name =>
                    AccessTools.DeclaredMethod(_replicaAgentType, name, new[] { typeof(bool) })).ToArray();
            if (!typeof(AgentComponent).IsAssignableFrom(_replicaAgentType) ||
                _replicaAgentType.GetConstructor(new[] { typeof(Agent) }) == null ||
                _replicaAgentBlocks.Any(method => method == null || method.ReturnType != typeof(void)))
                throw new MissingMemberException("The original naval agent presentation contract differs.");
        }

        private void InstallReplicaAgents(Harmony harmony)
        {
            foreach (string method in new[] { "OnTickParallel", "OnTick", "SetupAgentToAbandonShip" })
                harmony.Patch(AccessTools.DeclaredMethod(_replicaAgentType, method),
                    transpiler: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AdaptReplicaAgentActions)));
            harmony.Patch(AccessTools.DeclaredMethod(_replicaAgentType, "OnComponentRemoved"),
                postfix: new HarmonyMethod(typeof(CoopOpenSeaDuelClient), nameof(AfterReplicaAgentRemoved)));
        }

        public override void OnAgentCreated(Agent agent)
        {
            base.OnAgentCreated(agent);
            if (agent == null || !ReferenceEquals(agent.Mission, Mission)) return;
            var previous = agent.Components.FirstOrDefault(_replicaAgentType.IsInstanceOfType);
            if (previous != null)
            {
                if (ReplicaAgentOwners.TryGetValue(previous, out var registration) && ReferenceEquals(registration.Owner, this)) return;
                throw new InvalidOperationException("The client agent already has a foreign naval component.");
            }
            var component = (AgentComponent)Activator.CreateInstance(_replicaAgentType, new object[] { agent });
            // The original setters invert these arguments. All four true Block*
            // flags leave damage, AI transfers and formation cleanup on the server.
            foreach (var method in _replicaAgentBlocks) method.Invoke(component, new object[] { false });
            ReplicaAgentOwners.Add(component, new ReplicaAgentRegistration(this, agent));
            _replicaAgentComponents.Add(component);
            agent.AddComponent(component); // Normal Agent.InitializeComponents owns Initialize.
        }

        private static bool IsReplicaAgent(AgentComponent component) =>
            component != null && ReplicaAgentOwners.TryGetValue(component, out var registration) &&
            ReferenceEquals(registration.Agent.Mission, registration.Owner.Mission);

        private static void AfterReplicaAgentRemoved(AgentComponent __instance)
        {
            if (!ReplicaAgentOwners.TryGetValue(__instance, out var registration)) return;
            registration.Owner._replicaAgentComponents.RemoveAll(component => ReferenceEquals(component, __instance));
            ReplicaAgentOwners.Remove(__instance);
        }

        private void RefreshReplicaAgentFormations()
        {
            foreach (var component in _replicaAgentComponents.ToArray())
                if (IsReplicaAgent(component) && ReplicaAgentOwners.TryGetValue(component, out var registration) &&
                    registration.Agent.IsActive()) component.OnFormationSet();
        }

        private static IEnumerable<CodeInstruction> AdaptReplicaAgentActions(
            IEnumerable<CodeInstruction> instructions, ILGenerator generator, MethodBase original)
        {
            var code = instructions.ToList();
            var naval = original.DeclaringType.Assembly;
            var agents = naval.GetType("NavalDLC.Missions.MissionLogics.NavalAgentsLogic", true);
            var calls = new Dictionary<MethodInfo, int>();
            void Admit(Type type, string name, int count)
            {
                var method = AccessTools.DeclaredMethod(type, name);
                if (method == null || method.IsStatic ||
                    (method.ReturnType != typeof(void) && method.ReturnType != typeof(bool)))
                    throw new MissingMethodException(type.FullName, name);
                calls.Add(method, count);
            }
            switch (original.Name)
            {
                case "OnTickParallel":
                    Admit(typeof(Agent), "SaveEquipmentsOnHand", 1);
                    Admit(typeof(Mission), "AddTickActionMT", 2);
                    Admit(typeof(Agent), "SetAgentFlags", 4);
                    Admit(agents, "OnAgentSteppedShipChanged", 1);
                    break;
                case "OnTick":
                    Admit(agents, "get_IsDeploymentFinished", 3);
                    Admit(naval.GetType("NavalDLC.Missions.NavalPhysics.NavalPhysics", true),
                        "AddAgentWeightAndPositionInformation", 1);
                    Admit(naval.GetType("TaleWorlds.MountAndBlade.PlankBridgeSteppedAgentManager", true),
                        "AddAgentWeightAndPositionInformation", 1);
                    break;
                case "SetupAgentToAbandonShip":
                    Admit(agents, "RemoveAgentFromShip", 1);
                    break;
                default: throw new InvalidOperationException("Unexpected naval agent callback.");
            }
            foreach (var pair in calls)
                if (code.Count(instruction => instruction.Calls(pair.Key)) != pair.Value)
                    throw new InvalidOperationException("Original naval agent callsites differ: " + pair.Key.Name);

            foreach (var instruction in code)
            {
                if (instruction.operand is MethodInfo method && calls.ContainsKey(method) && instruction.Calls(method))
                {
                    if (instruction.blocks.Count != 0)
                        throw new InvalidOperationException("Unexpected exception boundary on a naval agent action.");
                    var originalCall = generator.DefineLabel();
                    var afterCall = generator.DefineLabel();
                    var component = new CodeInstruction(OpCodes.Ldarg_0);
                    component.labels.AddRange(instruction.labels);
                    instruction.labels.Clear();
                    instruction.labels.Add(originalCall);
                    yield return component;
                    yield return new CodeInstruction(OpCodes.Call,
                        AccessTools.DeclaredMethod(typeof(CoopOpenSeaDuelClient), nameof(IsReplicaAgent)));
                    yield return new CodeInstruction(OpCodes.Brfalse, originalCall);
                    // Preserve the original foreign call. For owned components,
                    // consume its prepared arguments without dereferencing the
                    // intentionally absent authoritative NavalAgentsLogic.
                    for (int i = 0; i <= method.GetParameters().Length; i++)
                        yield return new CodeInstruction(OpCodes.Pop);
                    if (method.ReturnType == typeof(bool)) yield return new CodeInstruction(OpCodes.Ldc_I4_0);
                    yield return new CodeInstruction(OpCodes.Br, afterCall);
                    yield return instruction;
                    var next = new CodeInstruction(OpCodes.Nop);
                    next.labels.Add(afterCall);
                    yield return next;
                }
                else yield return instruction;
            }
        }
    }
}
#endif
