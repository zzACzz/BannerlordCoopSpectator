using System;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    internal sealed partial class CoopOpenSeaDuelArena
    {
        private readonly CoopBattleResultEventLedger _resultEvents;
        private Func<bool> _isResultDeployment;
        private Func<bool> _isResultEnding;

        private CoopBattleResultEventLedger CreateResultEvents()
        {
            var entries = new System.Collections.Generic.List<CoopBattleResultBridgeFile.BattleResultEntrySnapshot>();
            foreach (var member in _crew) entries.Add(member.Result);
            // Fully wounded entries remain in campaign even though no actor can spawn from them.
            foreach (var side in _snapshot.Sides)
                foreach (var entry in side.Troops)
                    if (entry.Count <= entry.WoundedCount)
                        entries.Add(CoopOpenSeaDuelCrew.CreateResultEntry(entry));
            return new CoopBattleResultEventLedger(_snapshot.BattleInstanceId, entries);
        }

        private bool CanRecordResult(Agent victim) => _crewSpawned && !_resultPublished && Failure == null &&
            ReferenceEquals(Mission, TaleWorlds.MountAndBlade.Mission.Current) &&
            victim != null && ReferenceEquals(victim.Mission, Mission) &&
            _isResultDeployment != null && _isResultEnding != null && !_isResultDeployment() && !_isResultEnding();

        private ICoopBattleResultEntryIdentity ResolveResultIdentity(Agent actor) =>
            actor != null && ReferenceEquals(actor.Mission, Mission) ? _resultEvents.Resolve(actor) : null;

        public override void OnScoreHit(Agent affectedAgent, Agent affectorAgent, WeaponComponentData attackerWeapon,
            bool isBlocked, bool isSiegeEngineHit, in Blow blow, in AttackCollisionData collisionData,
            float damagedHp, float hitDistance, float shotDifficulty)
        {
            if (!CanRecordResult(affectedAgent)) return;
            Agent attacker = CoopMissionSpawnLogic.NormalizeBattleResultCombatAffectorAgent(affectorAgent);
            var victimEntry = ResolveResultIdentity(affectedAgent);
            if (victimEntry == null) return;
            var attackerEntry = ResolveResultIdentity(attacker);
            try
            {
                var hit = attackerEntry == null ? null : CoopMissionSpawnLogic.CaptureBattleResultCombatEvent(
                    affectedAgent, affectorAgent, attackerWeapon, isBlocked, isSiegeEngineHit,
                    in blow, in collisionData, damagedHp, hitDistance, shotDifficulty,
                    attackerEntry, attackerEntry.EntryId, victimEntry, victimEntry.EntryId, ResolveResultIdentity);
                WeaponFlags flags = attackerWeapon?.WeaponFlags ?? (WeaponFlags)0;
                if (flags == (WeaponFlags)0) flags = blow.WeaponRecord.WeaponFlags;
                _resultEvents.RecordHit(attackerEntry == null ? null : attacker, affectedAgent,
                    damagedHp, hit, ((DamageTypes)collisionData.DamageType).ToString(), flags.ToString());
            }
            catch (Exception ex)
            {
                Failure = "naval-combat-event-capture-failed";
                ModLogger.Error("CoopOpenSea: protected combat event capture failed.", ex);
            }
        }

        private void RecordResultRemoval(Agent affectedAgent, Agent affectorAgent, AgentState agentState)
        {
            if (affectedAgent == null || !ReferenceEquals(affectedAgent.Mission, Mission) ||
                !(affectedAgent.Origin is CoopOpenSeaTroopOrigin origin) || !_ownedOrigins.Contains(origin) ||
                !_crewIdentities.ContainsKey(affectedAgent)) return;
            try
            {
                if (_finishingDeployment || !_battleStarted || _isResultEnding() || Mission.MissionEnded)
                {
                    _resultEvents.SuspendPhysicalActor(affectedAgent);
                    _active.Remove(affectedAgent);
                    return;
                }
                if (!CanRecordResult(affectedAgent)) return;
                // Original NavalTeamAgents.OnShipRemoved fades surviving crew.
                // Original BattleAgentLogic classifies that exact battle callback
                // as routed; deployment/mission cleanup was handled above.
                if (agentState == AgentState.Deleted && _nativeRemovalShip != null &&
                    _active.TryGetValue(affectedAgent, out var physical) && ReferenceEquals(physical.Ship?.Root, _nativeRemovalShip))
                    agentState = AgentState.Routed;
                Agent attacker = CoopMissionSpawnLogic.NormalizeBattleResultCombatAffectorAgent(affectorAgent);
                if (!_resultEvents.RecordRemoval(affectedAgent, ResolveResultIdentity(attacker) == null ? null : attacker,
                    agentState.ToString(), Mission.CurrentTime)) return;
                if (agentState == AgentState.Killed) origin.SetKilled();
                else if (agentState == AgentState.Unconscious) origin.SetWounded();
                else if (agentState == AgentState.Routed) origin.SetRouted(!(AgentComponentExtensions.GetMorale(affectedAgent) < 0.01f));
                _active.Remove(affectedAgent);
            }
            catch (Exception ex)
            {
                Failure = "naval-duel-crew-removed-without-combat-outcome";
                ModLogger.Error("CoopOpenSea: protected crew removal failed.", ex);
            }
        }
    }
}
