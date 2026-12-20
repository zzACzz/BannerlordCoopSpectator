using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using CoopSpectator.MissionBehaviors;
using CoopSpectator.Network.Messages;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Infrastructure
{
    // War Sails perks of the fighter, of the captain of the fighter's ship and of
    // the party leader, applied as the stock naval models apply them in a campaign
    // battle. The stock code asks CharacterObject.GetPerkValue, which our fighters
    // do not have; here the perks come from the battle roster the host captured:
    // personal perks from RosterEntryState.PerkIds, captain bonuses from the
    // captain's CaptainPerkEffects (the same bonus PerkHelper.AddPerkBonusFromCaptain
    // would add), party leader perks from the party modifiers.
    internal static class CoopNavalPerks
    {
        internal readonly struct StatPerks
        {
            internal StatPerks(float movement, float rollingThunder, float handling, float armor)
            {
                MovementPenaltyFactor = movement;
                RollingThunderFactor = rollingThunder;
                HandlingFactor = handling;
                Armor = armor;
            }

            internal float MovementPenaltyFactor { get; }
            internal float RollingThunderFactor { get; }
            internal float HandlingFactor { get; }
            internal float Armor { get; }
        }

        private sealed class EntryCache
        {
            internal string EntryId;
        }

        private static readonly ConditionalWeakTable<Agent, EntryCache> Entries = new ConditionalWeakTable<Agent, EntryCache>();
        private static WeakReference<Mission> _loggedMission;
        private static readonly HashSet<(string Source, string Key)> Logged = new HashSet<(string Source, string Key)>();

        // Stock UpdateNavalHumanStats / SetNavalPerksAndEffectsOnAgent; both sides, so
        // a client moves and aims its own fighter as the server does.
        internal static StatPerks GetStatPerks(Agent agent, bool ranged, bool melee)
        {
            if (!TryGetEntry(agent, out var entry)) return default;
            var captain = CaptainOf(agent);
            float movement = Personal(agent, entry, CoopNavalPerkEffects.WindRider, CoopNavalPerkEffects.WindRiderMovementPenalty) +
                CaptainFactor(captain, CoopNavalPerkEffects.WindRider);
            float rolling = ranged ? Personal(agent, entry, CoopNavalPerkEffects.RollingThunder, CoopNavalPerkEffects.RollingThunderAccuracyPenalty) : 0f;
            float handling = melee ? Personal(agent, entry, CoopNavalPerkEffects.PiratesProwess, CoopNavalPerkEffects.PiratesProwessHandling) : 0f;
            float armor = 0f;
            if (captain != null && entry.Tier <= CoopNavalPerkEffects.SpecialArrowsMaxTier)
            {
                CaptainEffect(captain, CoopNavalPerkEffects.SpecialArrows, out armor, out _);
                if (armor != 0f) LogPerk(agent, CoopNavalPerkEffects.SpecialArrows, "captain");
            }
            return new StatPerks(movement, rolling, handling, armor);
        }

        // Stock NavalAgentApplyDamageModel.ApplyDamageAmplifications, naval part.
        internal static float AmplifyDamage(in AttackInformation info, in AttackCollisionData collision, float damage)
        {
            var mission = Mission.Current;
            if (GameNetwork.IsClient || mission == null || !mission.IsNavalBattle) return damage;
            Agent attacker = info.IsAttackerAgentMount ? info.AttackerAgent?.RiderAgent : info.AttackerAgent;
            if (attacker == null || !TryGetEntry(attacker, out var entry)) return damage;
            Agent victimHuman = info.IsVictimAgentMount ? info.VictimAgent?.RiderAgent : info.VictimAgent;
            Agent captain = CaptainOf(attacker);
            bool shield = collision.AttackBlockedWithShield || collision.CollidedWithShieldOnBack;
            WeaponComponentData weapon = info.AttackerWeapon.CurrentUsageItem;
            string skill = weapon?.RelevantSkill?.StringId;
            float factor = 0f;
            if (weapon != null)
            {
                int weaponClass = (int)weapon.WeaponClass;
                if (weapon.IsMeleeWeapon)
                {
                    if (skill == "OneHanded") factor += Personal(attacker, entry, CoopNavalPerkEffects.TheCorsairsEdge, CoopNavalPerkEffects.CorsairsEdgeDamage);
                    if (CoopNavalPerkEffects.IsAxe(weaponClass)) factor += Personal(attacker, entry, CoopNavalPerkEffects.AxeOfTheNorthwind, CoopNavalPerkEffects.AxeOfTheNorthwindDamage);
                    if (CoopNavalPerkEffects.IsSword(weaponClass)) factor += Personal(attacker, entry, CoopNavalPerkEffects.SunnyDisposition, CoopNavalPerkEffects.SunnyDispositionDamage);
                    if (CoopNavalPerkEffects.IsTwoHanded(weaponClass)) factor += CaptainFactor(captain, CoopNavalPerkEffects.MightyBlows);
                    factor += Personal(attacker, entry, CoopNavalPerkEffects.WarriorsMight, CoopNavalPerkEffects.WarriorsMightDamage);
                }
                else if (weapon.IsConsumable)
                {
                    bool bodyHit = collision.CollisionBoneIndex != -1;
                    if ((skill == "Bow" || skill == "Crossbow") && bodyHit)
                        factor += CaptainFactor(captain, CoopNavalPerkEffects.TheSkysFury);
                    else if (skill == "Throwing")
                        factor += CaptainFactor(captain, CoopNavalPerkEffects.CrewOfSpears) + CaptainFactor(captain, CoopNavalPerkEffects.WarriorsMight);
                    if (skill == "Bow" || skill == "Crossbow" || skill == "Throwing")
                    {
                        if (shield) factor += CaptainFactor(captain, CoopNavalPerkEffects.AccuracyTraining);
                        if (!CoopNavalCrewShips.AnyShipConnectedToEnemy(mission))
                            factor += CaptainFactor(CaptainOf(victimHuman), CoopNavalPerkEffects.SeaborneFortress);
                        factor += Personal(attacker, entry, CoopNavalPerkEffects.TheSkysFury, CoopNavalPerkEffects.SkysFuryDamage);
                    }
                }
            }
            if (weapon == null || weapon.IsMeleeWeapon)
            {
                if (CoopNavalCrewShips.IsOnShipOf(attacker, enemy: true))
                    factor += Personal(attacker, entry, CoopNavalPerkEffects.BoardingMaster, CoopNavalPerkEffects.BoardingMasterDamage) +
                        CaptainFactor(captain, CoopNavalPerkEffects.BoardingMaster);
                else if (CoopNavalCrewShips.IsOnShipOf(attacker, enemy: false))
                    factor += Personal(attacker, entry, CoopNavalPerkEffects.HomeTurfAdvantage, CoopNavalPerkEffects.HomeTurfDamage) +
                        CaptainFactor(captain, CoopNavalPerkEffects.HomeTurfAdvantage);
            }
            if (collision.IsAlternativeAttack) factor += Personal(attacker, entry, CoopNavalPerkEffects.BruteForce, CoopNavalPerkEffects.BruteForceDamage);
            if (shield) factor += CaptainFactor(captain, CoopNavalPerkEffects.ShieldBreaker);
            return factor == 0f ? damage : damage * (1f + factor);
        }

        // Stock NavalAgentApplyDamageModel.ApplyDamageReductions, naval part.
        internal static float ReduceDamage(in AttackInformation info, float damage)
        {
            var mission = Mission.Current;
            if (GameNetwork.IsClient || mission == null || !mission.IsNavalBattle) return damage;
            Agent victim = info.IsVictimAgentMount ? info.VictimAgent?.RiderAgent : info.VictimAgent;
            Agent attacker = info.IsAttackerAgentMount ? info.AttackerAgent?.RiderAgent : info.AttackerAgent;
            WeaponComponentData weapon = info.AttackerWeapon.CurrentUsageItem;
            if (victim == null || weapon == null || !TryGetEntry(victim, out var entry)) return damage;
            float factor = 0f;
            if (weapon.IsConsumable)
            {
                if (CoopNavalCrewShips.IsAtHelm(victim))
                {
                    factor += Personal(victim, entry, CoopNavalPerkEffects.TheHelmsmansShield, CoopNavalPerkEffects.HelmsmansShieldDamage);
                    // Stock gives this to Agent.Main, the campaign player; here every
                    // player who steers a ship is that player.
                    if (victim.IsPlayerControlled)
                    {
                        factor += CoopNavalPerkEffects.PlayerHelmRangedDamage;
                        if (FirstTime(mission, "rule", "player-helm"))
                            ModLogger.Info("CoopNavalPerks: player at the helm took less ranged damage. Agent=" + victim.Index);
                    }
                }
                if (attacker != null && attacker.IsAIControlled && CoopNavalPerkEffects.IsArrowOrBolt((int)weapon.WeaponClass))
                {
                    factor += CoopNavalPerkEffects.AiArrowAndBoltDamage;
                    if (FirstTime(mission, "rule", "ai-arrows"))
                        ModLogger.Info("CoopNavalPerks: AI arrow or bolt damage at sea reduced. Attacker=" + attacker.Index);
                }
            }
            else if (weapon.IsMeleeWeapon)
            {
                Agent captain = CaptainOf(victim);
                if (CoopNavalCrewShips.IsOnShipOf(victim, enemy: true))
                    factor += CaptainFactor(captain, CoopNavalPerkEffects.TerrorOfTheSeas);
                else if (CoopNavalCrewShips.IsOnShipOf(victim, enemy: false))
                    factor += CaptainFactor(captain, CoopNavalPerkEffects.RallyingCry);
            }
            return factor == 0f ? damage : damage * (1f + factor);
        }

        // Stock DecideMissileWeaponFlags: Crew of Spears lets javelins impale shields.
        internal static bool JavelinPenetratesShield(Agent attacker, WeaponComponentData weapon) =>
            weapon != null && (int)weapon.WeaponClass == CoopNavalPerkEffects.JavelinClass &&
            attacker?.Mission?.IsNavalBattle == true && TryGetEntry(attacker, out var entry) &&
            Personal(attacker, entry, CoopNavalPerkEffects.CrewOfSpears, 1f) != 0f;

        // Stock NavalStrikeMagnitudeModel treats a fighter with a campaign character as
        // its own; here that is a fighter with a roster entry.
        internal static bool IsCampaignAttacker(in AttackInformation info) =>
            TryGetEntry(info.IsAttackerAgentMount ? info.AttackerAgent?.RiderAgent : info.AttackerAgent, out _);

        // Stock NavalStrikeMagnitudeModel.CalculateAdjustedArmorForBlow, naval part.
        internal static float AdjustArmor(in AttackInformation info, WeaponComponentData weapon, float baseArmor, float adjustedArmor)
        {
            var mission = Mission.Current;
            if (GameNetwork.IsClient || mission == null || !mission.IsNavalBattle || weapon == null || adjustedArmor <= 0f) return adjustedArmor;
            Agent attacker = info.IsAttackerAgentMount ? info.AttackerAgent?.RiderAgent : info.AttackerAgent;
            if (attacker == null || !TryGetEntry(attacker, out var entry)) return adjustedArmor;
            Agent captain = CaptainOf(attacker);
            float penetration = 0f;
            if (weapon.IsMeleeWeapon)
                penetration = Personal(attacker, entry, CoopNavalPerkEffects.ShatteringBlow, CoopNavalPerkEffects.ShatteringBlowPenetration) +
                    CaptainFactor(captain, CoopNavalPerkEffects.ShatteringBlow);
            else if (weapon.IsConsumable && weapon.RelevantSkill != null)
                penetration = Personal(attacker, entry, CoopNavalPerkEffects.ShatteringVolley, CoopNavalPerkEffects.ShatteringVolleyPenetration) +
                    CaptainFactor(captain, CoopNavalPerkEffects.ShatteringVolley);
            return CoopNavalPerkEffects.ArmorAfterPenetration(baseArmor, adjustedArmor, penetration);
        }

        // Stock CalculateSailFireDamage: the captain of the fighter who set the fire
        // (the fighter himself included) adds Enemy of the Wood and, for fire not from
        // a ship machine, Special Arrows.
        internal static void SailFirePerks(Agent attacker, bool damageFromShipMachine, out float add, out float factor)
        {
            add = 0f;
            factor = 0f;
            Agent captain = CoopNavalShipCaptains.Of(attacker?.Formation);
            if (captain == null || attacker.Mission?.IsNavalBattle != true) return;
            CaptainEffect(captain, CoopNavalPerkEffects.EnemyOfTheWood, out float woodAdd, out float woodFactor);
            add += woodAdd;
            factor += woodFactor;
            if (!damageFromShipMachine)
            {
                CaptainEffect(captain, CoopNavalPerkEffects.SpecialArrows, out float arrowsAdd, out float arrowsFactor);
                add += arrowsAdd;
                factor += arrowsFactor;
            }
            if (add != 0f || factor != 0f) LogPerk(captain, "sail-fire", "captain");
        }

        // Stock InitializeMissionEquipmentAfterDeploymentFinished, perk part: Well
        // Stocked and Shipwright's Insight of the fighter's captain.
        internal static bool TryGetAmmoPerks(Agent agent, out bool wellStocked, out float captainAmmoFactor)
        {
            wellStocked = false;
            captainAmmoFactor = 0f;
            Agent captain = CaptainOf(agent);
            if (captain == null || !TryGetEntry(agent, out _)) return false;
            wellStocked = TryGetEntry(captain, out var captainEntry) && HasPerkId(captainEntry, CoopNavalPerkEffects.WellStocked);
            captainAmmoFactor = CaptainFactor(captain, CoopNavalPerkEffects.ShipwrightsInsight);
            return wellStocked || captainAmmoFactor != 0f;
        }

        // Stock GetBreatheHoldMaxDuration: Old Salt's Touch of the captain.
        internal static float BreathHoldFactor(Agent agent) =>
            agent?.Mission?.IsNavalBattle == true ? CaptainFactor(CaptainOf(agent), CoopNavalPerkEffects.OldSaltsTouch) : 0f;

        // Stock GetEffectiveInitialMorale, for the fighters of a mobile party other
        // than its leader: the leader's perks (naval battles only) and the Fraternal
        // Fleet Doctrine policy of his kingdom. Stock applies the policy in every
        // mission; here it stays within naval missions.
        internal static void InitialMoralePerks(Agent agent, out float add, out float factor)
        {
            add = 0f;
            factor = 0f;
            if (agent?.Mission == null || !CoopNavalCrewShips.IsNavalMission(agent.Mission) ||
                !TryGetParty(agent, out var entry, out var party) || !party.HasMobileParty) return;
            var modifiers = party.Modifiers;
            if (string.IsNullOrWhiteSpace(modifiers?.LeaderHeroId) ||
                string.Equals(modifiers.LeaderHeroId, entry.HeroId, StringComparison.Ordinal)) return;
            if (agent.Mission.IsNavalBattle)
            {
                var perks = modifiers.PartyLeaderPerkIds;
                if (Contains(perks, CoopNavalPerkEffects.RallyingCry)) factor += CoopNavalPerkEffects.RallyingCryMoraleFactor;
                if (entry.IsMariner ? Contains(perks, CoopNavalPerkEffects.AxeOfTheNorthwind) : Contains(perks, CoopNavalPerkEffects.SunnyDisposition))
                    add += entry.IsMariner ? CoopNavalPerkEffects.AxeOfTheNorthwindMarinerMorale : CoopNavalPerkEffects.SunnyDispositionRegularMorale;
                if (add != 0f || factor != 0f) LogPerk(agent, "initial-morale", "party leader");
            }
            if (modifiers.LeaderKingdomHasFraternalFleetDoctrine)
            {
                factor += CoopNavalPerkEffects.FraternalFleetDoctrineMoraleFactor;
                LogPerk(agent, "fraternal-fleet-doctrine", "kingdom policy");
            }
        }

        // Stock Commodore: the army leader owns the perk, and every fighter of a party
        // in that army gets the figurehead of his own party's flagship. A party that is
        // not in an army gets nothing, whoever owns the perk.
        internal static bool TryGetCommodoreFlagship(Agent agent, out string partyId, out string figurehead)
        {
            partyId = null;
            figurehead = string.Empty;
            if (agent?.Mission == null || !TryGetParty(agent, out _, out var party) || !party.HasMobileParty ||
                !Contains(ArmyLeaderParty(party)?.Modifiers?.ArmyCommanderPerkIds, CoopNavalPerkEffects.Commodore)) return false;
            partyId = party.PartyId;
            figurehead = CoopNavalCrewShips.OwnerFlagshipFigurehead(agent.Mission, partyId);
            return figurehead.Length != 0;
        }

        // Stock CalculateMoraleChangeOnShipSunk: Enemy of the Wood of the army leader of
        // the first active fighter of a team hostile to the sunk ship's crew.
        internal static float ShipSunkMorale(IShipOrigin shipOrigin, float morale)
        {
            var mission = Mission.Current;
            if (GameNetwork.IsClient || mission == null || !CoopNavalCrewShips.IsNavalMission(mission)) return morale;
            Agent crew = CoopNavalCrewShips.FormationOfShip(mission, shipOrigin)?.GetFirstUnit();
            if (crew?.Team == null) return morale;
            foreach (Team team in mission.Teams)
            {
                if (!team.IsEnemyOf(crew.Team) || team.ActiveAgents.Count == 0) continue;
                Agent enemy = team.ActiveAgents[0];
                if (TryGetParty(enemy, out _, out var party) && party.HasMobileParty &&
                    Contains(ArmyLeaderParty(party)?.Modifiers?.ArmyCommanderPerkIds, CoopNavalPerkEffects.EnemyOfTheWood))
                {
                    LogPerk(enemy, CoopNavalPerkEffects.EnemyOfTheWood, "army leader");
                    return morale + CoopNavalPerkEffects.EnemyOfTheWoodSunkShipMorale;
                }
                return morale;
            }
            return morale;
        }

        // Stock CalculateWindBonus, the captain's share: 1 with no captain.
        internal static float SailForceFactor(Agent captain)
        {
            if (captain == null || !TryGetEntry(captain, out var entry)) return 1f;
            return CoopNavalPerkEffects.SailForceFactor(entry.SkillShipmaster, CaptainFactor(captain, CoopNavalPerkEffects.Windborne));
        }

        // Stock CalculateOarForceMultiplier: the captain of the rower's ship, the
        // rower himself included.
        internal static float OarForce(Agent rower, float baseForce) =>
            CoopNavalPerkEffects.OarForce(baseForce,
                CaptainFactor(CoopNavalShipCaptains.Of(rower?.Formation), CoopNavalPerkEffects.ChainToOars));

        // Stock CalculateMainDeckCrewSize: Popular Captain of the leader of the party
        // the given crew member belongs to.
        internal static int MainDeckCrewSize(IShipOrigin shipOrigin, Agent crewMember)
        {
            bool popularCaptain = TryGetParty(crewMember, out _, out var party) && party.HasMobileParty &&
                Contains(party.Modifiers?.PartyLeaderPerkIds, CoopNavalPerkEffects.PopularCaptain);
            if (popularCaptain) LogPerk(crewMember, CoopNavalPerkEffects.PopularCaptain, "party leader");
            return CoopNavalPerkEffects.MainDeckCrewSize(shipOrigin.MainDeckCrewCapacity, shipOrigin.TotalCrewCapacity, popularCaptain);
        }

        // Stock CalculateReloadSpeed.
        internal static float BallistaReloadSpeed(Agent gunner, float baseSpeed)
        {
            if (gunner?.Mission?.IsNavalBattle != true) return baseSpeed;
            float captain = CaptainFactor(CaptainOf(gunner), CoopNavalPerkEffects.StreamlinedOperations);
            float figurehead = CoopNavalCrewEffects.BallistaReloadFactor(CoopNavalCrewShips.SteppedShipFigurehead(gunner));
            if (figurehead != 0f && FirstTime(gunner.Mission, "figurehead", CoopNavalCrewEffects.Viper))
                ModLogger.Info("CoopNavalPerks: figurehead ballista reload applied. Figurehead=viper Agent=" + gunner.Index);
            return captain == 0f && figurehead == 0f
                ? baseSpeed
                : CoopNavalPerkEffects.BallistaReloadSpeed(baseSpeed, captain, figurehead);
        }

        // Stock CalculateShipSiegeWeaponAmmoCount: counts from the weapon's own
        // ammunition and adds Smooth Operator of the ship's captain for a ballista.
        internal static int BallistaAmmo(IShipOrigin shipOrigin, RangedSiegeWeapon weapon, int baseAmmo)
        {
            var mission = Mission.Current;
            if (mission == null || weapon == null || !(shipOrigin is CoopNavalShipOrigin) || !(weapon is Ballista)) return baseAmmo;
            CaptainEffect(CoopNavalCrewShips.CaptainOfShip(mission, shipOrigin), CoopNavalPerkEffects.SmoothOperator, out float add, out float factor);
            return CoopNavalPerkEffects.BallistaAmmo(weapon.AmmoCount, add, factor);
        }

        // Stock CalculateDamage: Shipwright's Insight of a hero who fires himself; the
        // cap holds for every ballista hit on a hull.
        internal static int BallistaDamage(Agent gunner, int damage)
        {
            if (gunner?.Mission == null || !CoopNavalCrewShips.IsNavalMission(gunner.Mission)) return damage;
            bool insight = TryGetEntry(gunner, out var entry) && entry.IsHero &&
                Personal(gunner, entry, CoopNavalPerkEffects.ShipwrightsInsight, 1f) != 0f;
            return CoopNavalPerkEffects.BallistaDamage(damage, insight);
        }

        private static bool TryGetParty(Agent agent, out RosterEntryState entry, out BattlePartyState party)
        {
            party = null;
            if (!TryGetEntry(agent, out entry) || string.IsNullOrWhiteSpace(entry.PartyId)) return false;
            var state = BattleSnapshotRuntimeState.GetState();
            return state?.PartiesById != null && state.PartiesById.TryGetValue(entry.PartyId, out party) && party != null;
        }

        // The host names a party's army in CombatGroupId as "<side>|army|<leader party id>".
        private static BattlePartyState ArmyLeaderParty(BattlePartyState party)
        {
            const string marker = "|army|";
            string group = party?.CombatGroupId;
            int at = group == null ? -1 : group.IndexOf(marker, StringComparison.Ordinal);
            if (at < 0) return null;
            var state = BattleSnapshotRuntimeState.GetState();
            return state?.PartiesById != null &&
                state.PartiesById.TryGetValue(group.Substring(at + marker.Length), out var leader) ? leader : null;
        }

        // Stock CalculateMaxMoraleChangeDueToAgentIncapacitated: Terror of the Seas of
        // the captain of the fighter who struck (the captain himself included).
        internal static float MoraleLossFactor(Agent affector)
        {
            if (affector?.Mission?.IsNavalBattle != true || !affector.IsHuman || !TryGetEntry(affector, out _)) return 0f;
            return CaptainFactor(CoopNavalShipCaptains.Of(affector.Formation), CoopNavalPerkEffects.TerrorOfTheSeas);
        }

        // Naval crew morale (CoopNavalMoraleEffects): Terror of the Seas of the leader of
        // the striker's party.
        internal static bool PartyLeaderHasTerrorOfTheSeas(Agent striker)
        {
            if (striker == null || !TryGetParty(striker, out _, out var party) || !party.HasMobileParty ||
                !Contains(party.Modifiers?.PartyLeaderPerkIds, CoopNavalPerkEffects.TerrorOfTheSeas)) return false;
            LogPerk(striker, CoopNavalPerkEffects.TerrorOfTheSeas, "party leader");
            return true;
        }

        // Stock CalculateMoraleOnRamming: Shock and Awe of the fighter's captain.
        internal static float RammingMoraleFactor(Agent agent) => CaptainFactor(CaptainOf(agent), CoopNavalPerkEffects.ShockAndAwe);

        // The captain of the agent's formation (its ship), not the agent itself, as
        // AttackInformation and the stock naval models take it. A captain picked on
        // the deployment screen comes first.
        private static Agent CaptainOf(Agent agent)
        {
            var captain = CoopNavalShipCaptains.Of(agent?.Formation);
            return captain == null || ReferenceEquals(captain, agent) ? null : captain;
        }

        private static float Personal(Agent agent, RosterEntryState entry, string perkId, float bonus)
        {
            if (!HasPerkId(entry, perkId)) return 0f;
            LogPerk(agent, perkId, "personal");
            return bonus;
        }

        private static float CaptainFactor(Agent captain, string perkId)
        {
            CaptainEffect(captain, perkId, out float add, out float factor);
            return factor + add;
        }

        private static void CaptainEffect(Agent captain, string perkId, out float add, out float factor)
        {
            add = 0f;
            factor = 0f;
            if (captain == null || !TryGetEntry(captain, out var entry) || entry.CaptainPerkEffects == null) return;
            foreach (CaptainPerkEffectSnapshotMessage effect in entry.CaptainPerkEffects)
            {
                if (effect == null || !string.Equals(effect.PerkId, perkId, StringComparison.OrdinalIgnoreCase)) continue;
                bool isFactor = !string.IsNullOrWhiteSpace(effect.IncrementType) &&
                    effect.IncrementType.IndexOf("factor", StringComparison.OrdinalIgnoreCase) >= 0;
                if (isFactor) factor += effect.Bonus;
                else add += effect.Bonus;
                LogPerk(captain, perkId, "captain");
                return;
            }
        }

        private static bool HasPerkId(RosterEntryState entry, string perkId) => entry?.PerkIds != null && Contains(entry.PerkIds, perkId);

        // A plain loop: this runs several times on every hit, and a LINQ predicate
        // would allocate a closure each time.
        private static bool Contains(List<string> ids, string id)
        {
            if (ids == null) return false;
            for (int i = 0; i < ids.Count; i++)
                if (string.Equals(ids[i], id, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // Any fighter with a roster entry: hero or troop.
        internal static bool TryGetFighterEntry(Agent agent, out RosterEntryState entry) => TryGetEntry(agent, out entry);

        // A hero as the land perk code knows one (CoopMissionSpawnLogic
        // HasEntryExactPersonalPerkHeroIdentity).
        internal static bool TryGetHeroEntry(Agent agent, out RosterEntryState entry) =>
            TryGetEntry(agent, out entry) &&
            (entry.IsHero || !string.IsNullOrWhiteSpace(entry.HeroId) ||
             string.Equals(entry.OriginalCharacterId, "main_hero", StringComparison.OrdinalIgnoreCase));

        private static bool TryGetEntry(Agent agent, out RosterEntryState entry)
        {
            entry = null;
            if (agent == null || !agent.IsHuman) return false;
            var cache = Entries.GetOrCreateValue(agent);
            if (cache.EntryId == null)
            {
                if (!CoopMissionSpawnLogic.TryResolveAuthoritativeTrackedEntryId(agent, out string entryId) || string.IsNullOrWhiteSpace(entryId))
                {
#if COOPSPECTATOR_DEDICATED
                    // The stock AI component asks for the initial morale while the agent
                    // is built, before the naval arena binds the crew identity; the
                    // protected origin already carries the entry it binds right after.
                    if (!(agent.Origin is CoopSpectator.DedicatedServer.CoopOpenSeaTroopOrigin origin) ||
                        string.IsNullOrWhiteSpace(origin.EntryId))
                        return false;
                    entryId = origin.EntryId;
#else
                    return false;
#endif
                }
                cache.EntryId = entryId;
            }
            entry = BattleSnapshotRuntimeState.GetEntryState(cache.EntryId);
            return entry != null;
        }

        // One line per perk and source per mission: enough to see in a log that a
        // perk reached the battle. No string is built after the first time.
        private static void LogPerk(Agent agent, string perkId, string source)
        {
            if (agent?.Mission != null && FirstTime(agent.Mission, source, perkId))
                ModLogger.Info("CoopNavalPerks: naval perk applied. Perk=" + perkId + " Source=" + source + " Agent=" + agent.Index);
        }

        private static bool FirstTime(Mission mission, string source, string key)
        {
            lock (Logged)
            {
                if (_loggedMission == null || !_loggedMission.TryGetTarget(out var known) || !ReferenceEquals(known, mission))
                {
                    _loggedMission = new WeakReference<Mission>(mission);
                    Logged.Clear();
                }
                return Logged.Add((source, key));
            }
        }
    }
}
