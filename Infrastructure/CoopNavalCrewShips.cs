using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    // Applies the War Sails crew effects of ships and figureheads to fighters
    // (stock NavalAgentStatCalculateModel), and keeps every naval change to an
    // agent property non-cumulative. The multiplayer base model does not reset
    // DamageMultiplierBonus or WeaponExternalAccelerationAccuracyPenalty on a stat
    // update, so a plain "-=" or "*=" there would grow with each update.
    internal static class CoopNavalCrewShips
    {
        private sealed class CrewState
        {
            internal string Figurehead = string.Empty;
            internal bool StatsApplied;
            internal bool EquipmentApplied;
            internal readonly Dictionary<DrivenProperty, (float Base, float Written)> Layer =
                new Dictionary<DrivenProperty, (float Base, float Written)>();
        }

        private static readonly ConditionalWeakTable<Agent, CrewState> States = new ConditionalWeakTable<Agent, CrewState>();
        private static readonly DrivenProperty[] RangedPenaltyProperties =
        {
            DrivenProperty.WeaponWorstMobileAccuracyPenalty,
            DrivenProperty.WeaponWorstUnsteadyAccuracyPenalty,
            DrivenProperty.AiShooterErrorWoRangeUpdate,
            DrivenProperty.WeaponRotationalAccuracyPenaltyInRadians,
            DrivenProperty.WeaponExternalAccelerationAccuracyPenalty
        };
        private static readonly DrivenProperty[] ArmorProperties =
        {
            DrivenProperty.ArmorHead, DrivenProperty.ArmorTorso, DrivenProperty.ArmorArms, DrivenProperty.ArmorLegs
        };

        private static bool _resolved, _failed;
        private static Type _logicType;
        private static PropertyInfo _allShips, _shipOrigin, _shipTeam, _steppedShip;
        private static MethodInfo _isAgentOnShip, _getNavalComponent;
        private static WeakReference<Mission> _logicMission;
        private static MissionBehavior _logic;
        private static WeakReference<Mission> _loggedMission;
        private static readonly HashSet<string> Logged = new HashSet<string>(StringComparer.Ordinal);

        // Stock InitializeAgentStatsAfterDeploymentFinished: figurehead and ship melee
        // bonus of the ship the fighter stands on when deployment ends (naval raids too).
        internal static void ApplyDeploymentEndStats(Agent agent)
        {
            if (agent?.Mission == null || GameNetwork.IsClient || !IsNavalMission(agent.Mission)) return;
            var state = States.GetOrCreateValue(agent);
            if (state.StatsApplied) return;
            state.StatsApplied = true;
            if (!TryFindCrewShip(agent, out var origin)) return;

            var properties = agent.AgentDrivenProperties;
            string figurehead = origin.FigureheadId;
            if (CoopNavalCrewEffects.HasLastingStatEffect(figurehead)) state.Figurehead = figurehead;
            properties.ThrowingWeaponDamageMultiplierBonus += CoopNavalCrewEffects.ThrowingDamageBonus(figurehead);
            float penetration = CoopNavalCrewEffects.ArcherArmorPenetration(figurehead);
            properties.ArmorPenetrationMultiplierBow += penetration;
            properties.ArmorPenetrationMultiplierCrossbow += penetration;
            float hitPoints = CoopNavalCrewEffects.HitPointBonus(figurehead);
            if (hitPoints > 0f)
            {
                agent.HealthLimit += hitPoints;
                agent.Health += hitPoints;
            }
            properties.MeleeWeaponDamageMultiplierBonus += origin.CrewMeleeDamageFactor;
            if (figurehead.Length != 0) LogOnce(agent.Mission, "figurehead:" + figurehead,
                "CoopNavalCrewEffects: figurehead crew effect applied. Figurehead=" + figurehead + " Agent=" + agent.Index);
            if (origin.CrewMeleeDamageFactor != 0f) LogOnce(agent.Mission, "melee",
                "CoopNavalCrewEffects: ship crew melee bonus applied. Bonus=" + origin.CrewMeleeDamageFactor + " Agent=" + agent.Index);
        }

        // Stock InitializeMissionEquipmentAfterDeploymentFinished, ship part: shield
        // hit points, extra quivers and throwing stacks; not in a naval raid. The
        // server sends the new values to clients.
        internal static void ApplyDeploymentEndEquipment(Agent agent)
        {
            var mission = agent?.Mission;
            if (mission == null || GameNetwork.IsClient || !mission.IsNavalBattle || mission.IsNavalRaidBattle) return;
            var state = States.GetOrCreateValue(agent);
            if (state.EquipmentApplied) return;
            state.EquipmentApplied = true;
            if (!TryFindCrewShip(agent, out var origin)) return;

            bool shield = CoopNavalCrewEffects.HasShieldBonus(origin.CrewShieldHitPointsFactor);
            bool quivers = origin.AdditionalArcherQuivers != 0;
            bool throwing = origin.AdditionalThrowingWeaponStack != 0;
            if (!(shield || quivers || throwing)) return;
            bool changed = false;
            for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot < EquipmentIndex.ExtraWeaponSlot; slot++)
            {
                MissionWeapon weapon = agent.Equipment[slot];
                if (weapon.IsEmpty) continue;
                WeaponComponentData usage = weapon.GetWeaponComponentDataForUsage(0);
                if (usage.IsShield)
                {
                    if (!shield) continue;
                    short hitPoints = CoopNavalCrewEffects.ShieldHitPoints(weapon.ModifiedMaxHitPoints, origin.CrewShieldHitPointsFactor);
                    agent.Equipment.SetHitPointsOfSlot(slot, hitPoints, true);
                    agent.ChangeWeaponHitPoints(slot, hitPoints);
                    shield = false;
                    changed = true;
                }
                else if (usage.IsConsumable && usage.IsRangedWeapon && throwing)
                {
                    agent.Equipment.SetAmountOfSlot(slot, CoopNavalCrewEffects.StackAmount(weapon.ModifiedMaxAmount, origin.AdditionalThrowingWeaponStack), true);
                    agent.SetWeaponAmountInSlot(slot, agent.Equipment[slot].Amount, true);
                    throwing = false;
                    changed = true;
                }
                else if (usage.IsConsumable && !usage.IsRangedWeapon && usage.IsAmmo && quivers)
                {
                    agent.Equipment.SetAmountOfSlot(slot, CoopNavalCrewEffects.StackAmount(weapon.ModifiedMaxAmount, origin.AdditionalArcherQuivers), true);
                    agent.SetWeaponAmountInSlot(slot, agent.Equipment[slot].Amount, true);
                    quivers = false;
                    changed = true;
                }
            }
            if (changed) LogOnce(mission, "equipment",
                "CoopNavalCrewEffects: ship crew equipment bonus applied. ShieldFactor=" + origin.CrewShieldHitPointsFactor +
                " Quivers=" + origin.AdditionalArcherQuivers + " ThrowingStacks=" + origin.AdditionalThrowingWeaponStack + " Agent=" + agent.Index);
        }

        // The naval part of UpdateAgentStats, applied from the value the rest of the
        // update produced: the combat penalty (share 0..1, as ws19) and, on the
        // server, Siren, Hawk and Boar.
        internal static void ApplyStatLayer(Agent agent, AgentDrivenProperties properties, float penaltyShare, bool ranged)
        {
            if (agent?.Mission == null || properties == null || !agent.IsHuman || !agent.Mission.IsNavalBattle) return;
            var state = States.GetOrCreateValue(agent);
            float share = ranged ? penaltyShare : 0f;

            Layer(state, properties, DrivenProperty.WeaponWorstMobileAccuracyPenalty, value => value * (1f + CoopNavalCombatPenalty.MovementAndUnsteadyAccuracy * share));
            Layer(state, properties, DrivenProperty.WeaponWorstUnsteadyAccuracyPenalty, value => value * (1f + CoopNavalCombatPenalty.MovementAndUnsteadyAccuracy * share));
            Layer(state, properties, DrivenProperty.AiShooterErrorWoRangeUpdate, value => value + CoopNavalCombatPenalty.AiShooterError * share);
            Layer(state, properties, DrivenProperty.WeaponRotationalAccuracyPenaltyInRadians, value => value * (1f + CoopNavalCombatPenalty.RotationalAccuracy * share));
            Layer(state, properties, DrivenProperty.WeaponExternalAccelerationAccuracyPenalty, value => value + CoopNavalCombatPenalty.ExternalAccelerationAccuracy * share);

            float siren = 0f;
            string lasting = GameNetwork.IsClient ? string.Empty : state.Figurehead;
            if (!GameNetwork.IsClient && TryGetSteppedShip(agent, out var stepped, out var shipTeam))
            {
                int shipSide = shipTeam == null ? -1 : (int)shipTeam.Side;
                siren = CoopNavalCrewEffects.DamageBonusOnShip(stepped.FigureheadId, (int)(agent.Team?.Side ?? BattleSideEnum.None) != shipSide);
            }
            Layer(state, properties, DrivenProperty.WeaponInaccuracy, value =>
                CoopNavalCrewEffects.WeaponInaccuracy(lasting, value * (1f + CoopNavalCombatPenalty.WeaponInaccuracy * share)));
            Layer(state, properties, DrivenProperty.MaxSpeedMultiplier, value => value * (1f - CoopNavalCombatPenalty.MoveSpeed * penaltyShare));
            Layer(state, properties, DrivenProperty.DamageMultiplierBonus, value => value - CoopNavalCombatPenalty.Damage * penaltyShare + siren);
            foreach (var armor in ArmorProperties)
                Layer(state, properties, armor, value => CoopNavalCrewEffects.Armor(lasting, value));
            if (siren > 0f) LogOnce(agent.Mission, "siren", "CoopNavalCrewEffects: figurehead crew effect applied. Figurehead=siren Agent=" + agent.Index);
        }

        // One naval change per property: if the property still holds what this layer
        // wrote last time, nothing recomputed it and the remembered base is used;
        // otherwise the current value is the new base.
        private static void Layer(CrewState state, AgentDrivenProperties properties, DrivenProperty property, Func<float, float> apply)
        {
            float current = properties.GetStat(property);
            float baseValue = state.Layer.TryGetValue(property, out var last) && current == last.Written ? last.Base : current;
            float written = apply(baseValue);
            if (written != current) properties.SetStat(property, written);
            state.Layer[property] = (baseValue, written);
        }

        internal static float BreathHoldDuration(Agent agent, float baseDuration)
        {
            if (agent == null || !agent.IsHuman || agent.Mission == null || !IsNavalMission(agent.Mission)) return baseDuration;
            return CoopNavalCrewEffects.BreathHoldDuration(baseDuration, agent.GetBaseArmorEffectivenessForBodyPart(BoneBodyPartType.Chest));
        }

        // Stock NavalBattleMoraleModel.GetEffectiveInitialMorale, ship part (no stepped-ship bypass).
        internal static float InitialMorale(Agent agent, float morale)
        {
            if (agent?.Mission == null || GameNetwork.IsClient || !IsNavalMission(agent.Mission)) return morale;
            foreach (var (ship, origin) in Ships(agent.Mission))
                if (CoopNavalCrewEffects.Is(origin.FigureheadId, CoopNavalCrewEffects.Lion) && IsOnShip(ship, agent, bypassSteppedShipCheck: false))
                {
                    morale = CoopNavalCrewEffects.InitialMorale(origin.FigureheadId, morale);
                    LogOnce(agent.Mission, "lion", "CoopNavalCrewEffects: figurehead crew effect applied. Figurehead=lion Agent=" + agent.Index);
                }
            return morale;
        }

        internal static float RammingMorale(IShipOrigin rammingShip, float morale)
        {
            string figurehead = (rammingShip as CoopNavalShipOrigin)?.FigureheadId;
            if (CoopNavalCrewEffects.Is(figurehead, CoopNavalCrewEffects.Ram) && Mission.Current != null)
                LogOnce(Mission.Current, "ram", "CoopNavalCrewEffects: figurehead morale effect applied. Figurehead=ram");
            return CoopNavalCrewEffects.RammingMorale(figurehead, morale);
        }

        internal static float ShipsConnectedMorale(IShipOrigin ownerShip, float morale)
        {
            string figurehead = (ownerShip as CoopNavalShipOrigin)?.FigureheadId;
            if (CoopNavalCrewEffects.Is(figurehead, CoopNavalCrewEffects.Dragon) && Mission.Current != null)
                LogOnce(Mission.Current, "dragon", "CoopNavalCrewEffects: figurehead morale effect applied. Figurehead=dragon");
            return CoopNavalCrewEffects.ShipsConnectedMorale(figurehead, morale);
        }

        internal static bool IsNavalMission(Mission mission) => mission != null && (mission.IsNavalBattle || mission.IsNavalRaidBattle);

        // Stock checks every ship with GetIsAgentOnShip(agent, bypassSteppedShipCheck: true)
        // and takes the first match.
        private static bool TryFindCrewShip(Agent agent, out CoopNavalShipOrigin origin)
        {
            origin = null;
            foreach (var (ship, candidate) in Ships(agent.Mission))
                if (IsOnShip(ship, agent, bypassSteppedShipCheck: true))
                {
                    origin = candidate;
                    return true;
                }
            return false;
        }

        private static bool TryGetSteppedShip(Agent agent, out CoopNavalShipOrigin origin, out Team team)
        {
            origin = null;
            team = null;
            if (!Resolve()) return false;
            var component = _getNavalComponent.Invoke(agent, null);
            var ship = component == null ? null : _steppedShip.GetValue(component);
            origin = ship == null ? null : _shipOrigin.GetValue(ship) as CoopNavalShipOrigin;
            if (origin == null) return false;
            team = _shipTeam.GetValue(ship) as Team;
            return true;
        }

        private static IEnumerable<(object Ship, CoopNavalShipOrigin Origin)> Ships(Mission mission)
        {
            var logic = ShipsLogic(mission);
            if (logic == null || !(_allShips.GetValue(logic) is IEnumerable ships)) yield break;
            foreach (var ship in ships.Cast<object>().ToArray())
                if (ship != null && _shipOrigin.GetValue(ship) is CoopNavalShipOrigin origin)
                    yield return (ship, origin);
        }

        private static bool IsOnShip(object ship, Agent agent, bool bypassSteppedShipCheck) =>
            (bool)_isAgentOnShip.Invoke(ship, new object[] { agent, bypassSteppedShipCheck });

        private static MissionBehavior ShipsLogic(Mission mission)
        {
            if (!Resolve()) return null;
            if (_logicMission != null && _logicMission.TryGetTarget(out var known) && ReferenceEquals(known, mission) && _logic != null)
                return _logic;
            _logic = mission.MissionBehaviors.FirstOrDefault(_logicType.IsInstanceOfType);
            _logicMission = new WeakReference<Mission>(mission);
            return _logic;
        }

        private static bool Resolve()
        {
            if (_resolved) return true;
            if (_failed) return false;
            try
            {
                var naval = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => assembly.GetName().Name == "NavalDLC")
                    ?? throw new InvalidOperationException("The NavalDLC assembly is not loaded.");
                const BindingFlags instance = BindingFlags.Instance | BindingFlags.Public;
                _logicType = naval.GetType("NavalDLC.Missions.MissionLogics.NavalShipsLogic", true);
                var shipType = naval.GetType("NavalDLC.Missions.Objects.MissionShip", true);
                var componentType = naval.GetType("NavalDLC.Missions.AgentNavalComponent", true);
                _allShips = _logicType.GetProperty("AllShips", instance);
                _shipOrigin = shipType.GetProperty("ShipOrigin", instance);
                _shipTeam = shipType.GetProperty("Team", instance);
                _isAgentOnShip = shipType.GetMethod("GetIsAgentOnShip", instance, null, new[] { typeof(Agent), typeof(bool) }, null);
                _steppedShip = componentType.GetProperty("SteppedShip", instance);
                _getNavalComponent = typeof(Agent).GetMethods(instance)
                    .SingleOrDefault(method => method.Name == nameof(Agent.GetComponent) && method.IsGenericMethodDefinition &&
                        method.GetParameters().Length == 0)?.MakeGenericMethod(componentType);
                if (_allShips == null || _shipOrigin == null || _shipTeam == null || _isAgentOnShip == null ||
                    _steppedShip == null || _getNavalComponent == null || _isAgentOnShip.ReturnType != typeof(bool))
                    throw new MissingMemberException("The original naval ship contract differs.");
                _resolved = true;
                return true;
            }
            catch (Exception ex)
            {
                _failed = true;
                ModLogger.Error("CoopNavalCrewEffects: ship and figurehead crew effects are unavailable; fighters at sea get none of them.", ex);
                return false;
            }
        }

        private static void LogOnce(Mission mission, string key, string message)
        {
            if (_loggedMission == null || !_loggedMission.TryGetTarget(out var known) || !ReferenceEquals(known, mission))
            {
                _loggedMission = new WeakReference<Mission>(mission);
                Logged.Clear();
            }
            if (Logged.Add(key)) ModLogger.Info(message);
        }
    }
}
