#if COOPSPECTATOR_DEDICATED
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using CoopSpectator.DedicatedHelper;
using HarmonyLib;
using TaleWorlds.Engine;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private CoopNavalOarGeometry _oarGeometry;
        private static FieldInfo _oarLengthField;
        private static Type _oarDeckType;
        private static readonly ConditionalWeakTable<ScriptComponentBehavior, OarDeckOwner> OarDeckOwners =
            new ConditionalWeakTable<ScriptComponentBehavior, OarDeckOwner>();

        private sealed class OarDeckOwner
        {
            internal CoopOpenSeaDuelArena Arena;
            internal WeakGameEntity Root;
            internal Dictionary<WeakGameEntity, float> Lengths;
        }

        private void InstallOarGeometry()
        {
            if (_oarDeckType != null) return;
            var type = _naval.GetType("NavalDLC.Missions.Objects.ShipOarDeck", true);
            var field = AccessTools.DeclaredField(type, "_oarLength");
            var update = AccessTools.DeclaredMethod(type, "UpdateOarLength", Type.EmptyTypes);
            if (field?.FieldType != typeof(float) || update?.ReturnType != typeof(void))
                throw new MissingMemberException("The original oar length contract differs.");
            new Harmony("com.coopspectator.open-sea-authored-oar-length").Patch(update,
                prefix: new HarmonyMethod(typeof(CoopOpenSeaDuelArena), nameof(UseAuthoredOarLength)));
            _oarLengthField = field;
            _oarDeckType = type;
        }

        private void RegisterOarGeometry(GameEntity root, string prefab)
        {
            _oarGeometry = _oarGeometry ?? CoopNavalOarGeometry.Read(Infrastructure.CoopCampaignContentRuntime.GameRoot);
            var lengths = new Dictionary<WeakGameEntity, float>();
            var decks = new List<ScriptComponentBehavior>();
            void Visit(WeakGameEntity entity, string path)
            {
                if (_oarGeometry.TryGetLength(path, out float length)) lengths.Add(entity, length);
                decks.AddRange(entity.GetScriptComponents().Where(_oarDeckType.IsInstanceOfType));
                foreach (var child in entity.GetChildren()) Visit(child, path + "/" + child.Name);
            }
            Visit(root.WeakEntity, prefab);
            if (decks.Count == 0 || lengths.Count == 0)
                throw new InvalidOperationException("The owned ship lacks authored oar geometry: " + prefab);
            var owner = new OarDeckOwner { Arena = this, Root = root.WeakEntity, Lengths = lengths };
            foreach (var deck in decks) OarDeckOwners.Add(deck, owner);
        }

        private static bool UseAuthoredOarLength(ScriptComponentBehavior __instance)
        {
            if (!OarDeckOwners.TryGetValue(__instance, out var owner)) return true;
            var mission = owner.Arena.Mission;
            if (!GameNetwork.IsServer || mission == null || !ReferenceEquals(mission, Mission.Current) || mission.MissionEnded ||
                !ReferenceEquals(mission.GetMissionBehavior<CoopOpenSeaDuelArena>(), owner.Arena) || owner.Arena.Failure != null ||
                !owner.Root.IsValid || !__instance.GameEntity.IsValid || __instance.Scene != mission.Scene ||
                __instance.GameEntity.Root != owner.Root)
                return false; // Registered retired objects must not re-enter renderer-only code.

            var gates = __instance.GameEntity.CollectChildrenEntitiesWithTag("oar_gate_left");
            gates.AddRange(__instance.GameEntity.CollectChildrenEntitiesWithTag("oar_gate_right"));
            float length = gates.Count == 0 ? 0f : -1f;
            foreach (var gate in gates)
            {
                if (!owner.Lengths.TryGetValue(gate, out float value))
                {
                    var slot = gate.GetFirstChildEntityWithTag("upgrade_slot");
                    if (!slot.IsValid || slot.ChildCount == 0) continue;
                    var selected = slot.GetFirstChildEntityWithTag("base");
                    if (!selected.IsValid) selected = slot.GetChild(0);
                    if (!owner.Lengths.TryGetValue(selected, out value))
                        throw new InvalidOperationException("The selected oar lacks its authored mesh bounds.");
                }
                length = Math.Max(length, value);
            }
            if (length < 0f) throw new InvalidOperationException("The occupied oar inventory has no authored length.");
            _oarLengthField.SetValue(__instance, length);
            return false;
        }
    }
}
#endif
