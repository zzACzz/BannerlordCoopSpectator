using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace CoopSpectator.DedicatedHelper
{
    public static partial class CoopNavalScriptProjection
    {
        // Cecil is already embedded in our pinned Harmony dependency. Reflection keeps
        // file-only preparation free of another shipped assembly or game-object loading.
        private static readonly Assembly Cecil = typeof(Harmony).Assembly;
        private static PropertyInfo Property(object owner, string name)
        {
            for (Type type = owner.GetType(); type != null; type = type.BaseType)
            {
                var property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
                if (property != null) return property;
            }
            throw new MissingMemberException(owner.GetType().FullName, name);
        }
        private static object Get(object owner, string name) => Property(owner, name).GetValue(owner, null);
        private static void Set(object owner, string name, object value) => Property(owner, name).SetValue(owner, value, null);
        private static object[] All(object value) => ((IEnumerable)value).Cast<object>().ToArray();
        private static object Call(object owner, string name, params object[] args)
        {
            var type = owner as Type ?? owner.GetType();
            var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                .Where(m => m.Name == name && !m.ContainsGenericParameters && m.GetParameters().Length == args.Length &&
                    m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(b => b)).ToArray();
            if (methods.Length != 1) throw new InvalidDataException("Ambiguous Cecil API: " + type.FullName + "." + name);
            return methods[0].Invoke(owner is Type ? null : owner, args);
        }
        private static Type Kind(string name) => Cecil.GetType("Mono.Cecil." + name, true);
        private static object New(string name, params object[] args) => Activator.CreateInstance(Kind(name), args);
        private static string Name(object member) => (string)Get(member, "Name");
        private static string Full(object member) => (string)Get(member, "FullName");
        private static object Op(string name) => Kind("Cil.OpCodes").GetField(name).GetValue(null);
        private static object Instruction(string name, params object[] operands) =>
            Call(Kind("Cil.Instruction"), "Create", new[] { Op(name) }.Concat(operands).ToArray());
        private static IEnumerable<object> Types(object module)
        {
            foreach (object type in All(Get(module, "Types")))
                foreach (object child in Descendants(type)) yield return child;
        }
        private static IEnumerable<object> Descendants(object type)
        {
            yield return type;
            foreach (object nested in All(Get(type, "NestedTypes")))
                foreach (object child in Descendants(nested)) yield return child;
        }
        private static object Method(object module, string type, string method) => All(Get(
            Types(module).Single(t => Full(t) == "NavalDLC.Missions.Objects." + type), "Methods"))
            .Single(m => Name(m) == method && (bool)Get(m, "HasBody"));

        private static byte[] Rewrite(byte[] source)
        {
            using (var input = new MemoryStream(source, false))
            {
            object module = Call(Kind("ModuleDefinition"), "ReadModule", input);
            try
            {
                foreach (string spec in new[] {
                    "MissionShip|OnBoundingBoxValidate", "MissionShip|ValidateShipAndDescendantEntitiesAndBoundingBoxes",
                    "MissionShip|InitializeShipBoundingBox", "MissionShipRam|TriggerRamCollisionParticleAndSoundEffect",
                    "SailVisual|OnBoundingBoxValidate", "ShipWaterEffects|ComputeWakeCapsuleParameters",
                    "ShipWaterEffects|RecomputeWaterSimulationBoundingBox", "UsableMachines.RopePileBaked|OnBoundingBoxValidate",
                    "UsableMachines.RopePileBaked|UpdateRopeLocalBoundingBox", "UsableMachines.RopePileBaked|SetRopeBoundingBoxToInitialState",
                    "UsableMachines.ShipOarMachine|ArrangeOarBoundingBox", "UsableMachines.ShipOarMachine|OnBoundingBoxValidate",
                    "UsableMachines.ShipUnmannedOar|ArrangeOarBoundingBox", "UsableMachines.ShipUnmannedOar|OnBoundingBoxValidate" })
                {
                    string[] parts = spec.Split('|');
                    Empty(Method(module, parts[0], parts[1]));
                }
                object cache = Method(module, "MissionShip", "ComputeStaticLocalBoundingBox");
                object field = All(Get(Get(cache, "DeclaringType"), "Fields")).Single(f => Name(f) == "_localBoundingBoxCacheInvalid");
                Empty(cache);
                object cachedInstructions = Get(Get(cache, "Body"), "Instructions");
                Call(cachedInstructions, "Clear");
                Call(cachedInstructions, "Add", Instruction("Ldarg_0"));
                Call(cachedInstructions, "Add", Instruction("Ldc_I4_0"));
                Call(cachedInstructions, "Add", Instruction("Stfld", field));
                Call(cachedInstructions, "Add", Instruction("Ret"));
                // Exact offsets belong to the pinned official source. Nops preserve all
                // branch targets and every instruction outside each render-cache region.
                Nop(Method(module, "MissionShip", "OnInit"), 0x7, 0x16);
                Nop(Method(module, "SailVisual", "FetchEntities"), 0xbc1, 0xbd1);
                Nop(Method(module, "UsableMachines.ShipOarMachine", "OnInit"), 0xc8, 0xf0);
                Nop(Method(module, "UsableMachines.ShipUnmannedOar", "OnInit"), 0x59, 0x81);
                RewriteRopePresentation(module);
                RewritePlank(module);
                RewriteSailBounds(module);
                RewriteSailClothRendering(module, "UpdateForcedWindOfSailsAndTopBanner", "SetForcedWind", "SetForcedWind");
                RewriteSailClothRendering(module, "TickFoldAnimation", "SetVectorArgument");
                RewriteSailClothRendering(module, "TickUnfoldAnimation", "SetVectorArgument");
                RewriteSailClothRendering(module, "TickFlagCaptureAnimation", "SetForcedWind", "SetForcedWind", "SetForcedWind", "DisableForcedWind");
                RewriteWaterParticles(module);
                RewriteOarFoam(module);
                var writer = New("WriterParameters");
                Set(writer, "DeterministicMvid", true);
                using (var output = new MemoryStream())
                {
                    Call(module, "Write", output, writer);
                    return output.ToArray();
                }
            }
            finally { ((IDisposable)module).Dispose(); }
            }
        }

        private static void Empty(object method)
        {
            if (Full(Get(method, "ReturnType")) != "System.Void") throw new InvalidDataException("Non-void render-cache method.");
            object body = Get(method, "Body");
            Call(Get(body, "ExceptionHandlers"), "Clear");
            Call(Get(body, "Variables"), "Clear");
            Call(Get(body, "Instructions"), "Clear");
            Call(Get(body, "Instructions"), "Add", Instruction("Ret"));
        }

        private static void RewriteWaterParticles(object module)
        {
            object method = Method(module, "ShipWaterEffects", "PlaceParticles");
            object[] code = All(Get(Get(method, "Body"), "Instructions"));
            string owner = "NavalDLC.Missions.Objects.ShipWaterEffects";
            object[] bounds = code.Where(i => Get(i, "OpCode").Equals(Op("Callvirt")) &&
                Full(Get(i, "Operand")) == "TaleWorlds.Engine.BoundingBox TaleWorlds.Engine.MetaMesh::GetBoundingBox()").ToArray();
            if ((bool)Get(method, "IsStatic") || Full(Get(method, "ReturnType")) != "System.Void" ||
                !All(Get(method, "Parameters")).Select(p => Full(Get(p, "ParameterType")))
                    .SequenceEqual(new[] { owner + "/ParticleType", "System.Single" }) ||
                bounds.Length != 1 || !(bool)Get(Get(bounds[0], "Operand"), "HasThis") ||
                code.Length == 0 || (int)Get(code[code.Length - 1], "Offset") != 0x9b2 ||
                !Get(code[code.Length - 1], "OpCode").Equals(Op("Ret")) ||
                code.Where(i => Get(i, "OpCode").Equals(Op("Stfld")) || Get(i, "OpCode").Equals(Op("Stsfld")))
                    .Any(i => {
                        string declaring = Full(Get(Get(i, "Operand"), "DeclaringType"));
                        return !declaring.StartsWith(owner, StringComparison.Ordinal) &&
                            declaring != "TaleWorlds.Library.Vec3" && declaring != "TaleWorlds.Library.Mat3" &&
                            declaring != "TaleWorlds.Library.MatrixFrame";
                    }))
                throw new InvalidDataException("Unexpected dedicated water-particle placement shape.");
            // Dedicated packages contain no hull render MetaMesh. This body only
            // populates particle/decal samples; retain the callers, enabled flag,
            // floaters, water balance, naval physics and every other method.
            Empty(method);
        }

        private static void Nop(object method, int start, int end)
        {
            object body = Get(method, "Body");
            object[] instructions = All(Get(body, "Instructions"));
            if (!instructions.Any(i => (int)Get(i, "Offset") == start) ||
                !instructions.Any(i => (int)Get(i, "Offset") == end))
                throw new InvalidDataException("Unexpected naval initialization shape: " + Full(method));
            var region = new HashSet<object>(instructions.Where(i => (int)Get(i, "Offset") >= start && (int)Get(i, "Offset") < end));
            foreach (object handler in All(Get(body, "ExceptionHandlers")))
                foreach (string boundary in new[] { "TryStart", "TryEnd", "HandlerStart", "HandlerEnd", "FilterStart" })
                {
                    object instruction = Get(handler, boundary);
                    if (instruction != null && region.Contains(instruction))
                        throw new InvalidDataException("An exception boundary crosses a removed render-cache region.");
                }
            foreach (object instruction in instructions)
            {
                object operand = Get(instruction, "Operand");
                if ((operand != null && region.Contains(operand) && (int)Get(operand, "Offset") != start) ||
                    operand is Array targets && targets.Cast<object>().Any(region.Contains))
                    throw new InvalidDataException("A branch enters the interior of a removed render-cache region.");
            }
            foreach (object instruction in region) { Set(instruction, "OpCode", Op("Nop")); Set(instruction, "Operand", null); }
        }

        private static void RewriteRopePresentation(object module)
        {
            const string owner = "NavalDLC.Missions.Objects.UsableMachines.RopePileBaked";
            object chain = Method(module, "UsableMachines.RopePileBaked", "RunChain");
            object[] code = All(Get(Get(chain, "Body"), "Instructions"));
            if (!(bool)Get(chain, "IsPrivate") || (bool)Get(chain, "IsStatic") ||
                !All(Get(chain, "Parameters")).Select(p => Full(Get(p, "ParameterType")))
                    .SequenceEqual(new[] { "TaleWorlds.Library.Vec3&", "TaleWorlds.Library.Vec3&", "System.Boolean" }) ||
                code.Length == 0 || (int)Get(code[code.Length - 1], "Offset") != 0x1a9 ||
                code.Where(i => Get(i, "OpCode").Equals(Op("Stfld")) || Get(i, "OpCode").Equals(Op("Stsfld")))
                    .Any(i => Full(Get(Get(i, "Operand"), "DeclaringType")) != owner &&
                        Full(Get(Get(i, "Operand"), "DeclaringType")) != "TaleWorlds.Library.Vec3"))
                throw new InvalidDataException("Unexpected dedicated rope presentation shape.");
            // 1.3.7 moved rope mesh bending/materials/camera LOD into RunChain.
            // It has no gameplay output. Its callers still compute and return the
            // original hook endpoints/flight frames; ship joints, pull forces and
            // attachment lifetime are untouched. Headless has no rope mesh/camera.
            Empty(chain);
            object initialize = Method(module, "UsableMachines.RopePileBaked", "OnInit");
            Nop(initialize, 0x6, 0x26); // mesh acquisition and bone buffer only
            Nop(initialize, 0x4d, 0x7c); // render bounds only; retain all three point arrays
        }

        private static void RewritePlank(object module)
        {
            object method = Method(module, "UsableMachines.ShipAttachmentMachine/ShipAttachment", "InitializeShipAttachmentJoint");
            object[] calls = All(Get(Get(method, "Body"), "Instructions")).Where(i => {
                object operand = Get(i, "Operand");
                return operand != null && operand.GetType().GetProperty("FullName") != null &&
                    (Full(operand) == "TaleWorlds.Library.Vec3 TaleWorlds.Engine.GameEntity::GetBoundingBoxMin()" ||
                     Full(operand) == "TaleWorlds.Library.Vec3 TaleWorlds.Engine.GameEntity::GetBoundingBoxMax()");
            }).ToArray();
            if (calls.Length != 2) throw new InvalidDataException("Unexpected bridge bounds call count.");
            var own = typeof(CoopNavalScriptProjection).Assembly.GetName();
            object scope = New("AssemblyNameReference", own.Name, own.Version);
            Call(Get(module, "AssemblyReferences"), "Add", scope);
            object shim = New("TypeReference", "CoopSpectator.DedicatedServer", "CoopNavalServerGeometry", module, scope);
            foreach (object call in calls)
            {
                object original = Get(call, "Operand");
                object replacement = New("MethodReference", Name(original), Get(original, "ReturnType"), shim);
                Set(replacement, "HasThis", false);
                Call(Get(replacement, "Parameters"), "Add", New("ParameterDefinition", Get(original, "DeclaringType")));
                Set(call, "OpCode", Op("Call")); Set(call, "Operand", replacement);
            }
        }

        private static void RewriteSailClothRendering(object module, string name, params string[] expected)
        {
            object method = Method(module, "SailVisual", name);
            object body = Get(method, "Body");
            object[] calls = All(Get(body, "Instructions")).Where(i =>
                (Get(i, "OpCode").Equals(Op("Call")) || Get(i, "OpCode").Equals(Op("Callvirt"))) &&
                Full(Get(Get(i, "Operand"), "DeclaringType")) == "TaleWorlds.Engine.ClothSimulatorComponent").ToArray();
            if (!calls.Select(i => Name(Get(i, "Operand"))).SequenceEqual(expected))
                throw new InvalidDataException("Unexpected sail cloth call inventory: " + name);
            object processor = Call(body, "GetILProcessor");
            foreach (object call in calls)
            {
                object target = Get(call, "Operand");
                string signature = Full(target);
                int values = signature == "System.Void TaleWorlds.Engine.ClothSimulatorComponent::SetForcedWind(TaleWorlds.Library.Vec3,System.Boolean)" ? 3 :
                    signature == "System.Void TaleWorlds.Engine.ClothSimulatorComponent::SetVectorArgument(System.Single,System.Single,System.Single,System.Single)" ? 5 :
                    signature == "System.Void TaleWorlds.Engine.ClothSimulatorComponent::DisableForcedWind()" ? 1 : 0;
                if (values == 0 || !(bool)Get(target, "HasThis"))
                    throw new InvalidDataException("Unexpected sail cloth rendering signature: " + signature);
                // Dedicated packages intentionally contain no render cloth. Preserve every
                // argument calculation, wind/animation state and branch target; consume
                // exactly the visual receiver/arguments. Each replacement is no larger
                // than the original five-byte call, so short branches remain in range.
                Set(call, "OpCode", Op("Pop")); Set(call, "Operand", null);
                object previous = call;
                for (int i = 1; i < values; i++)
                {
                    object next = Instruction("Pop");
                    Call(processor, "InsertAfter", previous, next);
                    previous = next;
                }
            }
        }

        private static void RewriteSailBounds(object module)
        {
            object method = Method(module, "SailVisual", "GetDimensions");
            object[] code = All(Get(Get(method, "Body"), "Instructions"));
            object[] cloth = code.Where(i => Get(i, "Operand") != null &&
                Get(i, "Operand").GetType().GetProperty("FullName") != null &&
                Full(Get(i, "Operand")) == "TaleWorlds.Engine.ClothSimulatorComponent NavalDLC.Missions.Objects.SailVisual::get_SailClothComponent()").ToArray();
            if (cloth.Length != 1) throw new InvalidDataException("Unexpected sail cloth dimensions expression.");
            int index = Array.IndexOf(code, cloth[0]);
            if (index == 0 || index + 2 >= code.Length || !Get(code[index - 1], "OpCode").Equals(Op("Ldarg_0")) ||
                Full(Get(code[index + 1], "Operand")) != "TaleWorlds.Engine.MetaMesh TaleWorlds.Engine.GameEntityComponent::GetFirstMetaMesh()" ||
                Full(Get(code[index + 2], "Operand")) != "TaleWorlds.Engine.BoundingBox TaleWorlds.Engine.MetaMesh::GetBoundingBox()")
                throw new InvalidDataException("Unexpected stock sail bounds call sequence.");
            object getter = All(Get(Get(method, "DeclaringType"), "Methods")).Single(m => Name(m) == "get_SailSkeletonEntity");
            object scope = All(Get(module, "AssemblyReferences")).Single(a => Name(a) == typeof(CoopNavalScriptProjection).Assembly.GetName().Name);
            object shim = New("TypeReference", "CoopSpectator.DedicatedServer", "CoopNavalServerGeometry", module, scope);
            object replacement = New("MethodReference", "GetSailBoundingBox", Get(Get(code[index + 2], "Operand"), "ReturnType"), shim);
            Set(replacement, "HasThis", false);
            Call(Get(replacement, "Parameters"), "Add", New("ParameterDefinition", Get(getter, "ReturnType")));
            Set(cloth[0], "OpCode", Op("Call")); Set(cloth[0], "Operand", getter);
            Set(code[index + 1], "OpCode", Op("Nop")); Set(code[index + 1], "Operand", null);
            Set(code[index + 2], "OpCode", Op("Call")); Set(code[index + 2], "Operand", replacement);
        }
        private static void RewriteOarFoam(object module)
        {
            const string owner = "NavalDLC.Missions.ShipActuators.MissionOar";
            object method = All(Get(Types(module).Single(t => Full(t) == owner), "Methods"))
                .Single(m => Name(m) == "SpawnNewDecal" && (bool)Get(m, "HasBody"));
            object[] code = All(Get(Get(method, "Body"), "Instructions"));
            if ((bool)Get(method, "IsStatic") || Full(Get(method, "ReturnType")) != "System.Void" ||
                !All(Get(method, "Parameters")).Select(p => Full(Get(p, "ParameterType")))
                    .SequenceEqual(new[] { "TaleWorlds.Library.Vec3&" }) ||
                code.Length != 18 || (int)Get(code[code.Length - 1], "Offset") != 0x29 ||
                !Get(code[code.Length - 1], "OpCode").Equals(Op("Ret")) ||
                code.Count(i => Get(i, "OpCode").Equals(Op("Callvirt")) &&
                    Full(Get(i, "Operand")) == "System.Void " + owner + "/OarFoamDecal::Fill(TaleWorlds.Library.Vec3&,NavalDLC.Missions.Objects.MissionShip)") != 1 ||
                code.Where(i => Get(i, "OpCode").Equals(Op("Stfld")) || Get(i, "OpCode").Equals(Op("Stsfld")))
                    .Any(i => Full(Get(i, "Operand")) != "System.Int32 " + owner + "::_nextDecalIndexToUse"))
                throw new InvalidDataException("Unexpected dedicated oar-foam creation shape.");
            // Only the render decal ring is populated here. The unchanged caller
            // still advances oar phases, wake state and blade contacts; FixedUpdate
            // and all authoritative rowing/ship forces remain byte-identical.
            Empty(method);
        }

    }
}
