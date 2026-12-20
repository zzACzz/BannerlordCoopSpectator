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
            internal CoopNavalCrewSpirit Spirit;
            internal float LastMorale = float.NaN;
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
        private static PropertyInfo _allShips, _shipOrigin, _shipTeam, _steppedShip, _shipFormation;
        private static MethodInfo _isAgentOnShip, _getNavalComponent, _isConnectedToEnemy, _getHelmComponent;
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

            // Commodore: the flagship figurehead of the fighter's own party, wherever
            // he stands. Stock then skips that flagship in the ship search below, so
            // its own crew gets no ship melee bonus.
            bool commodore = CoopNavalPerks.TryGetCommodoreFlagship(agent, out string partyId, out string flagshipFigurehead);
            if (commodore)
            {
                ApplyFigurehead(agent, state, flagshipFigurehead);
                LogOnce(agent.Mission, "commodore:" + flagshipFigurehead,
                    "CoopNavalCrewEffects: Commodore flagship figurehead applied. Figurehead=" + flagshipFigurehead +
                    " Party=" + partyId + " Agent=" + agent.Index);
            }
            if (!TryFindCrewShip(agent, commodore ? partyId : null, out var origin)) return;

            ApplyFigurehead(agent, state, origin.FigureheadId);
            agent.AgentDrivenProperties.MeleeWeaponDamageMultiplierBonus += origin.CrewMeleeDamageFactor;
            if (origin.CrewMeleeDamageFactor != 0f) LogOnce(agent.Mission, "melee",
                "CoopNavalCrewEffects: ship crew melee bonus applied. Bonus=" + origin.CrewMeleeDamageFactor + " Agent=" + agent.Index);
        }

        // Stock ApplyFigureheadBonuses. Stock keeps one Hawk or Boar per fighter in a
        // dictionary and its Add throws on a second one (Commodore flagship plus own
        // ship); here the first one stays and nothing throws.
        private static void ApplyFigurehead(Agent agent, CrewState state, string figurehead)
        {
            if (string.IsNullOrEmpty(figurehead)) return;
            var properties = agent.AgentDrivenProperties;
            if (CoopNavalCrewEffects.HasLastingStatEffect(figurehead) && state.Figurehead.Length == 0) state.Figurehead = figurehead;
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
            LogOnce(agent.Mission, "figurehead:" + figurehead,
                "CoopNavalCrewEffects: figurehead crew effect applied. Figurehead=" + figurehead + " Agent=" + agent.Index);
        }

        // Stock InitializeMissionEquipmentAfterDeploymentFinished: first the perk part
        // (Well Stocked and Shipwright's Insight of the captain), then the ship part:
        // shield hit points, extra quivers and throwing stacks, not in a naval raid.
        // The server sends the new values to clients.
        internal static void ApplyDeploymentEndEquipment(Agent agent)
        {
            var mission = agent?.Mission;
            if (mission == null || GameNetwork.IsClient || !mission.IsNavalBattle || !agent.IsHuman) return;
            var state = States.GetOrCreateValue(agent);
            if (state.EquipmentApplied) return;
            state.EquipmentApplied = true;
            ApplyPerkAmmunition(agent);
            if (mission.IsNavalRaidBattle || !TryFindCrewShip(agent, null, out var origin)) return;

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

        private static void ApplyPerkAmmunition(Agent agent)
        {
            if (!CoopNavalPerks.TryGetAmmoPerks(agent, out bool wellStocked, out float captainFactor)) return;
            for (var slot = EquipmentIndex.WeaponItemBeginSlot; slot <= EquipmentIndex.ExtraWeaponSlot; slot++)
            {
                MissionWeapon weapon = agent.Equipment[slot];
                if (weapon.IsEmpty) continue;
                WeaponComponentData usage = weapon.CurrentUsageItem;
                string skill = usage?.RelevantSkill?.StringId;
                if (usage == null || !usage.IsConsumable || skill == null) continue;
                bool throwing = skill == "Throwing";
                short amount = CoopNavalPerkEffects.AmmoAmount(weapon.Amount, throwing,
                    throwing || skill == "Bow" || skill == "Crossbow", wellStocked, captainFactor);
                if (amount == weapon.Amount) continue;
                agent.Equipment.SetAmountOfSlot(slot, amount, true);
                agent.SetWeaponAmountInSlot(slot, agent.Equipment[slot].Amount, true);
            }
        }

        // Server: the fighting spirit of an AI fighter (CoopNavalMoraleEffects), read from
        // his morale about once a second by the naval arena. A change recounts his stats.
        // morale and change (since the last call) are for the arena's counters.
        internal static CoopNavalCrewSpirit UpdateSpirit(Agent agent, bool crewMoraleOn, out float morale, out float change)
        {
            var ai = crewMoraleOn && agent.IsAIControlled ? agent.CommonAIComponent : null;
            var spirit = ai == null ? CoopNavalCrewSpirit.Steady : CoopNavalMoraleEffects.Spirit(ai.Morale, ai.IsPanicked);
            var state = States.GetOrCreateValue(agent);
            morale = ai?.Morale ?? 0f;
            change = ai == null || float.IsNaN(state.LastMorale) ? 0f : morale - state.LastMorale;
            state.LastMorale = ai == null ? float.NaN : morale;
            if (state.Spirit == spirit) return spirit;
            state.Spirit = spirit;
            agent.UpdateAgentProperties();
            return spirit;
        }

        // The naval part of UpdateAgentStats, applied from the value the rest of the
        // update produced: the combat penalty (share 0..1, as ws19) with the Wind
        // Rider, Rolling Thunder, Pirate's Prowess and Special Arrows perks, and, on
        // the server, Siren, Hawk and Boar.
        internal static void ApplyStatLayer(Agent agent, AgentDrivenProperties properties, float penaltyShare, WeaponComponentData weapon)
        {
            if (agent?.Mission == null || properties == null || !agent.IsHuman || !agent.Mission.IsNavalBattle) return;
            var state = States.GetOrCreateValue(agent);
            bool ranged = weapon != null && weapon.IsRangedWeapon;
            var perks = CoopNavalPerks.GetStatPerks(agent, ranged, weapon != null && weapon.IsMeleeWeapon);
            float share = ranged ? penaltyShare : 0f;
            float rolled = ranged ? CoopNavalPerkEffects.PenaltyShare(penaltyShare, perks.RollingThunderFactor) : 0f;
            float moving = CoopNavalPerkEffects.PenaltyShare(penaltyShare, perks.MovementPenaltyFactor);

            Layer(state, properties, DrivenProperty.WeaponWorstMobileAccuracyPenalty, value => value * (1f + CoopNavalCombatPenalty.MovementAndUnsteadyAccuracy * rolled));
            Layer(state, properties, DrivenProperty.WeaponWorstUnsteadyAccuracyPenalty, value => value * (1f + CoopNavalCombatPenalty.MovementAndUnsteadyAccuracy * rolled));
            Layer(state, properties, DrivenProperty.AiShooterErrorWoRangeUpdate, value => value + CoopNavalCombatPenalty.AiShooterError * rolled);
            Layer(state, properties, DrivenProperty.WeaponRotationalAccuracyPenaltyInRadians, value => value * (1f + CoopNavalCombatPenalty.RotationalAccuracy * share));
            Layer(state, properties, DrivenProperty.WeaponExternalAccelerationAccuracyPenalty, value => value + CoopNavalCombatPenalty.ExternalAccelerationAccuracy * share);

            float siren = 0f;
            string lasting = GameNetwork.IsClient ? string.Empty : state.Figurehead;
            // Server only: damage and accuracy are decided there, and clients do not
            // know the spirit of each fighter.
            var spirit = GameNetwork.IsClient ? CoopNavalCrewSpirit.Steady : state.Spirit;
            if (!GameNetwork.IsClient && TryGetSteppedShip(agent, out var stepped, out var shipTeam))
            {
                int shipSide = shipTeam == null ? -1 : (int)shipTeam.Side;
                siren = CoopNavalCrewEffects.DamageBonusOnShip(stepped.FigureheadId, (int)(agent.Team?.Side ?? BattleSideEnum.None) != shipSide);
            }
            Layer(state, properties, DrivenProperty.WeaponInaccuracy, value => CoopNavalMoraleEffects.WeaponInaccuracy(
                CoopNavalCrewEffects.WeaponInaccuracy(lasting, value * (1f + CoopNavalCombatPenalty.WeaponInaccuracy * share)), spirit));
            Layer(state, properties, DrivenProperty.MaxSpeedMultiplier, value => value * (1f - CoopNavalCombatPenalty.MoveSpeed * moving));
            Layer(state, properties, DrivenProperty.HandlingMultiplier, value => value * (1f + perks.HandlingFactor));
            Layer(state, properties, DrivenProperty.DamageMultiplierBonus, value =>
                CoopNavalMoraleEffects.DamageBonus(value - CoopNavalCombatPenalty.Damage * penaltyShare + siren, spirit));
            foreach (var armor in ArmorProperties)
                Layer(state, properties, armor, value => CoopNavalPerkEffects.Armor(CoopNavalCrewEffects.Armor(lasting, value), perks.Armor));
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
            float duration = CoopNavalCrewEffects.BreathHoldDuration(baseDuration, agent.GetBaseArmorEffectivenessForBodyPart(BoneBodyPartType.Chest));
            float factor = CoopNavalPerks.BreathHoldFactor(agent);
            return factor == 0f ? duration : duration * (1f + factor);
        }

        // Stock NavalBattleMoraleModel.GetEffectiveInitialMorale: Lion of the ship the
        // fighter stands on (no stepped-ship bypass) and the party leader perks, all
        // in one ExplainedNumber.
        internal static float InitialMorale(Agent agent, float morale)
        {
            if (agent?.Mission == null || GameNetwork.IsClient || !IsNavalMission(agent.Mission)) return morale;
            float lion = 0f;
            bool commodore = CoopNavalPerks.TryGetCommodoreFlagship(agent, out string partyId, out string flagshipFigurehead);
            if (commodore && CoopNavalCrewEffects.Is(flagshipFigurehead, CoopNavalCrewEffects.Lion))
            {
                lion += CoopNavalCrewEffects.LionMorale;
                LogOnce(agent.Mission, "commodore:lion", "CoopNavalCrewEffects: Commodore flagship figurehead applied. Figurehead=lion Party=" +
                    partyId + " Agent=" + agent.Index);
            }
            foreach (var (ship, origin) in Ships(agent.Mission))
                if (!(commodore && IsFlagshipOf(origin, partyId)) &&
                    CoopNavalCrewEffects.Is(origin.FigureheadId, CoopNavalCrewEffects.Lion) && IsOnShip(ship, agent, bypassSteppedShipCheck: false))
                {
                    lion += CoopNavalCrewEffects.LionMorale;
                    LogOnce(agent.Mission, "lion", "CoopNavalCrewEffects: figurehead crew effect applied. Figurehead=lion Agent=" + agent.Index);
                }
            CoopNavalPerks.InitialMoralePerks(agent, out float add, out float factor);
            return CoopNavalPerkEffects.InitialMorale(morale, lion + add, factor);
        }

        // Stock CalculateMoraleOnRamming: Shock and Awe of the captain and the Ram
        // figurehead of the ramming ship, both AddFactor.
        internal static float RammingMorale(Agent agent, IShipOrigin rammingShip, float morale, bool crewMorale)
        {
            string figurehead = (rammingShip as CoopNavalShipOrigin)?.FigureheadId;
            if (CoopNavalCrewEffects.Is(figurehead, CoopNavalCrewEffects.Ram) && Mission.Current != null)
                LogOnce(Mission.Current, "ram", "CoopNavalCrewEffects: figurehead morale effect applied. Figurehead=ram");
            float factor = CoopNavalCrewEffects.RammingMoraleFactor(figurehead) + CoopNavalPerks.RammingMoraleFactor(agent);
            var formation = agent?.Formation;
            var mission = agent?.Mission;
            var events = formation == null || mission == null ? null : Events.GetOrCreateValue(formation);
            float result;
            if (crewMorale)
            {
                // The mod's crew morale rule replaces the stock doubling (CoopNavalMoraleEffects).
                // Every fighter of the crew is asked in the same tick: the first one opens a
                // boost, the rest share it, and later collisions wait for the cooldown.
                result = 0f;
                if (events != null)
                {
                    float now = mission.CurrentTime;
                    if (now - events.RamBoostAt >= CoopNavalMoraleEffects.RamBoostCooldownSeconds)
                    {
                        events.RamBoostAt = now;
                        events.RamBoosts++;
                    }
                    if (now == events.RamBoostAt) result = CoopNavalMoraleEffects.RamMoraleChange(factor);
                }
            }
            else
                result = factor == 0f ? morale : morale * (1f + factor);
            if (events != null)
            {
                events.RamCalls++;
                events.RamChange += result;
                if (result != 0f && mission.CurrentTime - events.RamLoggedAt >= 5f)
                {
                    events.RamLoggedAt = mission.CurrentTime;
                    ModLogger.Info("CoopNavalCrewEffects: ram morale. Side=" + formation.Team?.Side + " Formation=" + formation.Index +
                        " Crew=" + formation.CountOfUnits + " ChangePerFighter=" + Number(result) + " Rule=" + (crewMorale ? "crew-morale" : "stock"));
                }
            }
            return result;
        }

        internal static float ShipsConnectedMorale(Agent agent, IShipOrigin ownerShip, float morale, bool crewMorale)
        {
            string figurehead = (ownerShip as CoopNavalShipOrigin)?.FigureheadId;
            if (CoopNavalCrewEffects.Is(figurehead, CoopNavalCrewEffects.Dragon) && Mission.Current != null)
                LogOnce(Mission.Current, "dragon", "CoopNavalCrewEffects: figurehead morale effect applied. Figurehead=dragon");
            float result = crewMorale
                ? CoopNavalMoraleEffects.BoardedMoraleChange(CoopNavalCrewEffects.Is(figurehead, CoopNavalCrewEffects.Dragon))
                : CoopNavalCrewEffects.ShipsConnectedMorale(figurehead, morale);
            var formation = agent?.Formation;
            var mission = agent?.Mission;
            if (formation != null && mission != null)
            {
                var events = Events.GetOrCreateValue(formation);
                events.BoardedCalls++;
                events.BoardedChange += result;
                if (mission.CurrentTime != events.BoardedLoggedAt)
                {
                    events.BoardedLoggedAt = mission.CurrentTime;
                    events.Boardings++;
                    ModLogger.Info("CoopNavalCrewEffects: boarding morale. Side=" + formation.Team?.Side + " Formation=" + formation.Index +
                        " Crew=" + formation.CountOfUnits + " ChangePerFighter=" + Number(result) + " Rule=" + (crewMorale ? "crew-morale" : "stock"));
                }
            }
            return result;
        }

        // What boarding and ramming did to a ship's crew, for the arena's summary.
        private sealed class MoraleEvents
        {
            internal int Boardings, BoardedCalls, RamBoosts, RamCalls;
            internal float BoardedChange, RamChange;
            internal float RamBoostAt = float.NegativeInfinity, RamLoggedAt = float.NegativeInfinity, BoardedLoggedAt = float.NaN;
        }

        private static readonly ConditionalWeakTable<Formation, MoraleEvents> Events = new ConditionalWeakTable<Formation, MoraleEvents>();

        internal static string MoraleEventSummary(Formation formation)
        {
            if (formation == null || !Events.TryGetValue(formation, out var events)) return "Boardings=0 Rams=0";
            return "Boardings=" + events.Boardings + " BoardedChange=" + Number(events.BoardedChange) +
                " Rams=" + events.RamBoosts + " RamReports=" + events.RamCalls + " RamChange=" + Number(events.RamChange);
        }

        private static string Number(float value) => value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        internal static bool IsNavalMission(Mission mission) => mission != null && (mission.IsNavalBattle || mission.IsNavalRaidBattle);

        // Stock IsAgentCrewBoarded: true when any ship of the battle is connected to
        // an enemy ship, whoever is asked about.
        internal static bool AnyShipConnectedToEnemy(Mission mission)
        {
            foreach (var (ship, _) in Ships(mission))
                if ((bool)_isConnectedToEnemy.Invoke(ship, null)) return true;
            return false;
        }

        // Stock IsAgentOnEnemyShip / IsAgentOnOwnShip.
        internal static bool IsOnShipOf(Agent agent, bool enemy)
        {
            if (agent?.Team == null) return false;
            foreach (var (ship, _) in Ships(agent.Mission))
            {
                if (!(_shipTeam.GetValue(ship) is Team team) || !IsOnShip(ship, agent, bypassSteppedShipCheck: false)) continue;
                if (enemy ? agent.Team.IsEnemyOf(team) : agent.Team.IsFriendOf(team)) return true;
            }
            return false;
        }

        // The stock helm standing point carries a UserDamageCalculateComponent.
        internal static bool IsAtHelm(Agent agent)
        {
            var used = agent?.CurrentlyUsedGameObject;
            return used != null && Resolve() && _getHelmComponent.Invoke(used, null) != null;
        }

        // Stock checks every ship with GetIsAgentOnShip(agent, bypassSteppedShipCheck: true)
        // and takes the first match.
        private static bool TryFindCrewShip(Agent agent, string commodorePartyId, out CoopNavalShipOrigin origin)
        {
            origin = null;
            foreach (var (ship, candidate) in Ships(agent.Mission))
                if (!(commodorePartyId != null && IsFlagshipOf(candidate, commodorePartyId)) &&
                    IsOnShip(ship, agent, bypassSteppedShipCheck: true))
                {
                    origin = candidate;
                    return true;
                }
            return false;
        }

        private static bool IsFlagshipOf(CoopNavalShipOrigin origin, string partyId) =>
            origin.IsOwnerFlagship && string.Equals(origin.OwnerId, partyId, StringComparison.Ordinal);

        // The figurehead of a party's flagship, read from any of its ships in the battle.
        internal static string OwnerFlagshipFigurehead(Mission mission, string partyId)
        {
            foreach (var (_, origin) in Ships(mission))
                if (string.Equals(origin.OwnerId, partyId, StringComparison.Ordinal)) return origin.OwnerFlagshipFigureheadId;
            return string.Empty;
        }

        internal static Formation FormationOfShip(Mission mission, IShipOrigin shipOrigin)
        {
            foreach (var (ship, origin) in Ships(mission))
                if (ReferenceEquals(origin, shipOrigin)) return _shipFormation.GetValue(ship) as Formation;
            return null;
        }

        // The captain whose perks act on this ship (CoopNavalShipCaptains).
        internal static Agent CaptainOfShip(Mission mission, IShipOrigin shipOrigin) =>
            CoopNavalShipCaptains.Of(FormationOfShip(mission, shipOrigin));

        internal static string SteppedShipFigurehead(Agent agent) =>
            agent != null && TryGetSteppedShip(agent, out var origin, out _) ? origin.FigureheadId : string.Empty;

        // Server: the captain's share of each ship's sail force (Shipmaster skill and
        // Windborne). Stock asks for it on every physics step; here it is refreshed
        // about once a second on the mission tick and read from the ship origin.
        internal static void RefreshCaptainSailForce(Mission mission)
        {
            if (mission == null || mission.CurrentTime < _nextSailRefresh && ReferenceEquals(_sailMission?.Target, mission)) return;
            _sailMission = new WeakReference(mission);
            _nextSailRefresh = mission.CurrentTime + 1f;
            foreach (var (ship, origin) in Ships(mission))
            {
                float factor = CoopNavalPerks.SailForceFactor(CoopNavalShipCaptains.Of(_shipFormation.GetValue(ship) as Formation));
                if (factor != origin.CaptainSailForceFactor)
                {
                    origin.CaptainSailForceFactor = factor;
                    ModLogger.Info("CoopNavalCrewEffects: captain sail force changed. Ship=" + origin.Name + " Factor=" +
                        factor.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
                }
            }
        }

        private static WeakReference _sailMission;
        private static float _nextSailRefresh;

        private static bool _oarsResolved, _oarsFailed;
        private static PropertyInfo _shipOarMachines;
        private static FieldInfo _machineOar;
        private static MethodInfo _setOarForce;

        // Server: stock sets an oar's force share only when its rower sits down
        // (ShipOarMachine), and in campaign the captain is there before the crew.
        // Here the captain is picked later, so the seated rowers are recounted when
        // the captain of their ship changes.
        internal static void RefreshOarForce(Formation formation)
        {
            var mission = formation?.Team?.Mission;
            var model = MissionGameModels.Current?.MissionShipParametersModel;
            if (mission == null || model == null || GameNetwork.IsClient || !ResolveOars()) return;
            foreach (var (ship, _) in Ships(mission))
            {
                if (!ReferenceEquals(_shipFormation.GetValue(ship), formation) || !(_shipOarMachines.GetValue(ship) is IEnumerable machines)) continue;
                foreach (var machine in machines.Cast<object>().ToArray())
                {
                    Agent rower = (machine as UsableMachine)?.PilotAgent;
                    object oar = rower == null ? null : _machineOar.GetValue(machine);
                    if (oar != null) _setOarForce.Invoke(oar, new object[] { model.CalculateOarForceMultiplier(rower, 1f) });
                }
            }
        }

        private static bool ResolveOars()
        {
            if (_oarsResolved) return true;
            if (_oarsFailed || !Resolve()) return false;
            try
            {
                var naval = _logicType.Assembly;
                var shipType = naval.GetType("NavalDLC.Missions.Objects.MissionShip", true);
                var machineType = naval.GetType("NavalDLC.Missions.Objects.UsableMachines.ShipOarMachine", true);
                var oarType = naval.GetType("NavalDLC.Missions.ShipActuators.MissionOar", true);
                _shipOarMachines = shipType.GetProperty("ShipOarMachines", BindingFlags.Instance | BindingFlags.Public);
                _machineOar = machineType.GetField("_oar", BindingFlags.Instance | BindingFlags.NonPublic);
                _setOarForce = oarType.GetMethod("SetOarForceMultiplierFromUserAgent", BindingFlags.Instance | BindingFlags.Public,
                    null, new[] { typeof(float) }, null);
                if (_shipOarMachines == null || _machineOar == null || _setOarForce == null ||
                    !typeof(UsableMachine).IsAssignableFrom(machineType) || !oarType.IsAssignableFrom(_machineOar.FieldType))
                    throw new MissingMemberException("The original oar machine contract differs.");
                _oarsResolved = true;
                return true;
            }
            catch (Exception ex)
            {
                _oarsFailed = true;
                ModLogger.Error("CoopNavalCrewEffects: oar force cannot follow a captain change; Chain to Oars reaches only rowers who sit down after the captain is picked.", ex);
                return false;
            }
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
                _shipFormation = shipType.GetProperty("Formation", instance);
                _isAgentOnShip = shipType.GetMethod("GetIsAgentOnShip", instance, null, new[] { typeof(Agent), typeof(bool) }, null);
                _steppedShip = componentType.GetProperty("SteppedShip", instance);
                _getNavalComponent = typeof(Agent).GetMethods(instance)
                    .SingleOrDefault(method => method.Name == nameof(Agent.GetComponent) && method.IsGenericMethodDefinition &&
                        method.GetParameters().Length == 0)?.MakeGenericMethod(componentType);
                _isConnectedToEnemy = shipType.GetMethod("GetIsConnectedToEnemy", instance, null, Type.EmptyTypes, null);
                var helmComponentType = naval.GetType("NavalDLC.Missions.Objects.UsableMachines.UserDamageCalculateComponent", true);
                _getHelmComponent = typeof(UsableMissionObject).GetMethods(instance | BindingFlags.DeclaredOnly)
                    .SingleOrDefault(method => method.Name == nameof(UsableMissionObject.GetComponent) && method.IsGenericMethodDefinition &&
                        method.GetParameters().Length == 0)?.MakeGenericMethod(helmComponentType);
                if (_allShips == null || _shipOrigin == null || _shipTeam == null || _isAgentOnShip == null ||
                    _steppedShip == null || _getNavalComponent == null || _isAgentOnShip.ReturnType != typeof(bool) ||
                    _isConnectedToEnemy?.ReturnType != typeof(bool) || _getHelmComponent == null ||
                    _shipFormation?.PropertyType != typeof(Formation))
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
