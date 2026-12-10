using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace CoopSpectator.Infrastructure
{
    // Keep every issued request, including a late/reentrant native login. A newer
    // completed Task cannot hide an older request that still owns callbacks.
    internal sealed class CoopHostPendingTasks
    {
        private readonly HashSet<Task> _tasks = new HashSet<Task>();
        internal void Add(Task task)
        {
            if (task == null) throw new ArgumentNullException(nameof(task));
            lock (_tasks) _tasks.Add(task);
        }
        internal bool Settled
        {
            get { lock (_tasks) { foreach (Task task in _tasks) if (!task.IsCompleted) return false; return true; } }
        }
        internal bool Failed
        {
            get { lock (_tasks) { foreach (Task task in _tasks) if (task.IsFaulted || task.IsCanceled) return true; return false; } }
        }
        internal void ClearCompleted() { lock (_tasks) _tasks.RemoveWhere(task => task.IsCompleted); }
    }

    internal sealed class CoopHostBattleIdentity
    {
        internal readonly string Session, CampaignId, BattleId, BattleInstanceId, RosterSha256;

        internal CoopHostBattleIdentity(string session, string campaignId, string battleId,
            string battleInstanceId, string rosterSha256)
        {
            if (!Guid.TryParseExact(session, "N", out _) ||
                !Guid.TryParseExact(campaignId, "N", out _) ||
                !Guid.TryParseExact(battleInstanceId, "N", out _) ||
                !Bounded(battleId) || !IsSha256(rosterSha256))
                throw new ArgumentException("A complete, exact owned battle identity is required.");
            Session = session; CampaignId = campaignId; BattleId = battleId;
            BattleInstanceId = battleInstanceId; RosterSha256 = rosterSha256;
        }

        internal bool Matches(CoopHostBattleIdentity other) => other != null &&
            Session == other.Session && CampaignId == other.CampaignId && BattleId == other.BattleId &&
            BattleInstanceId == other.BattleInstanceId && RosterSha256 == other.RosterSha256;

        private static bool Bounded(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 256) return false;
            foreach (char c in value) if (char.IsControl(c)) return false;
            return true;
        }

        private static bool IsSha256(string value)
        {
            if (value == null || value.Length != 64) return false;
            foreach (char c in value)
                if (!(c >= '0' && c <= '9') && !(c >= 'A' && c <= 'F')) return false;
            return true;
        }
    }

    internal enum CoopHostBattlePhase
    {
        ProtectingCampaign, WaitingForDedicated, Joining, InBattle, ReleasingNetwork,
        RestoringCampaign, ApplyingAftermath, Completed, RecoveryHold
    }

    internal enum CoopHostBattleAction
    {
        Wait, ProtectCampaign, PublishBattle, JoinOwnedBattle, ReleaseNetwork,
        RestoreCampaign, ApplyResult, PrepareMultiplayer
    }

    // Detached facts admitted by adapters. These are evidence, not commands to
    // fabricate engine state. In particular NetworkReleased requires native
    // mission/state teardown AND quiescence of outstanding native join work.
    internal sealed class CoopHostBattleObservation
    {
        internal CoopHostBattleIdentity Identity { get; set; }
        internal long Sequence { get; set; }
        internal bool ProgressProtected { get; set; }
        internal bool DedicatedAlive { get; set; }
        internal bool DedicatedBattleReady { get; set; }
        internal bool ConnectedToExpectedBattle { get; set; }
        internal bool NetworkReleased { get; set; }
        internal bool CampaignRestored { get; set; }
        internal bool Cancelled { get; set; }
        internal bool Failed { get; set; }
        internal string FailureReason { get; set; }
        internal string AuthoritativeResultId { get; set; }
        internal string JournaledResultId { get; set; }
    }

    internal readonly struct CoopHostBattleDecision
    {
        internal readonly CoopHostBattleAction Action;
        internal readonly string ResultId, Reason;
        internal CoopHostBattleDecision(CoopHostBattleAction action, string resultId = null, string reason = null)
        { Action = action; ResultId = resultId; Reason = reason; }
    }

    // One owner per battle stage. No engine calls, files, global flags, retries,
    // inferred result, or replacement spawner. An issued action stays issued
    // until an observed acknowledgement; polling cannot repeat native joins.
    internal sealed class CoopHostBattleParticipationContract
    {
        private readonly CoopHostBattleIdentity _identity;
        private readonly double _transitionTimeout;
        private long _sequence;
        private double _now = -1, _phaseSince;
        private bool _issued, _protected, _published, _preparationIssued, _needsNetworkRelease;
        private bool _mustRestore, _recovery, _resultInvalid;
        private string _resultId;

        internal CoopHostBattlePhase Phase { get; private set; } = CoopHostBattlePhase.ProtectingCampaign;
        internal string FailureReason { get; private set; }

        internal CoopHostBattleParticipationContract(CoopHostBattleIdentity identity, double timeoutSeconds)
        {
            _identity = identity ?? throw new ArgumentNullException(nameof(identity));
            if (!Finite(timeoutSeconds) || timeoutSeconds <= 0) throw new ArgumentException("Invalid timeout.");
            _transitionTimeout = timeoutSeconds;
        }

        internal void FailCampaignRestore(string reason)
        {
            if (Phase != CoopHostBattlePhase.RestoringCampaign) return;
            FailureReason = reason ?? "protected-campaign-restore-failed";
            Phase = CoopHostBattlePhase.RecoveryHold;
        }

        internal CoopHostBattleDecision Step(CoopHostBattleObservation observed, double now)
        {
            if (Phase == CoopHostBattlePhase.Completed || Phase == CoopHostBattlePhase.RecoveryHold)
                return Wait("terminal");
            if (!Finite(now) || now < 0 || now < _now)
            {
                FailureReason = "invalid-monotonic-time";
                Phase = CoopHostBattlePhase.RecoveryHold;
                return Wait(FailureReason);
            }
            if (_now < 0) _phaseSince = now;
            _now = now;
            // Never consume even a genuine result from another stage/session.
            if (observed == null || !_identity.Matches(observed.Identity) || observed.Sequence <= _sequence)
                return CheckTimeout(now, "no-fresh-bound-observation");
            _sequence = observed.Sequence;

            // A completed protection operation is an acknowledged fact even if
            // cancellation arrives in the same observation.
            if (observed.ProgressProtected && !_protected) { _protected = true; _mustRestore = true; }

            if (!string.IsNullOrEmpty(observed.AuthoritativeResultId))
            {
                if (observed.AuthoritativeResultId.Length > 256 ||
                    (_resultId != null && _resultId != observed.AuthoritativeResultId))
                {
                    _resultInvalid = true;
                    _resultId = null;
                    BeginRecovery("authoritative-result-identity-changed", now);
                }
                else if (!_resultInvalid) _resultId = observed.AuthoritativeResultId;
            }

            bool returning = Phase == CoopHostBattlePhase.ReleasingNetwork ||
                Phase == CoopHostBattlePhase.RestoringCampaign || Phase == CoopHostBattlePhase.ApplyingAftermath;
            if (!returning && (observed.Cancelled || observed.Failed ||
                (_published && !observed.DedicatedAlive)))
                BeginRecovery(observed.Cancelled ? "cancelled" :
                    observed.FailureReason ?? "owned-dedicated-lost", now);

            // A late acknowledgement must not renew an expired join/start lease.
            // Retain an admitted result above so recovery can still restore and
            // apply the exact authoritative outcome after network quiescence.
            if (Phase != CoopHostBattlePhase.InBattle && now - _phaseSince >= _transitionTimeout)
                return CheckTimeout(now, "native-acknowledgement-after-deadline");

            switch (Phase)
            {
                case CoopHostBattlePhase.ProtectingCampaign:
                    if (!observed.ProgressProtected) return Issue(CoopHostBattleAction.ProtectCampaign, now);
                    _protected = true;
                    _mustRestore = true;
                    Enter(CoopHostBattlePhase.WaitingForDedicated, now);
                    goto case CoopHostBattlePhase.WaitingForDedicated;
                case CoopHostBattlePhase.WaitingForDedicated:
                    if (!_published)
                    {
                        _published = true;
                        return Issue(CoopHostBattleAction.PublishBattle, now);
                    }
                    if (!_preparationIssued)
                    {
                        // Native login can run while the server prepares the battle.
                        // The adapter still waits for exact server readiness before
                        // discovery/join. Pending login also needs native teardown.
                        _preparationIssued = true;
                        _needsNetworkRelease = true;
                        return new CoopHostBattleDecision(CoopHostBattleAction.PrepareMultiplayer);
                    }
                    if (!observed.DedicatedBattleReady) break;
                    Enter(CoopHostBattlePhase.Joining, now);
                    _needsNetworkRelease = true; // Even a failed/late join needs native quiescence.
                    return Issue(CoopHostBattleAction.JoinOwnedBattle, now);
                case CoopHostBattlePhase.Joining:
                    if (observed.ConnectedToExpectedBattle) Enter(CoopHostBattlePhase.InBattle, now);
                    break;
                case CoopHostBattlePhase.InBattle:
                    // Combat duration is not a mission-start timeout.
                    if (_resultId == null) return Wait("awaiting-authoritative-result");
                    Enter(CoopHostBattlePhase.ReleasingNetwork, now);
                    goto case CoopHostBattlePhase.ReleasingNetwork;
                case CoopHostBattlePhase.ReleasingNetwork:
                    if (!observed.NetworkReleased) return Issue(CoopHostBattleAction.ReleaseNetwork, now);
                    _needsNetworkRelease = false;
                    Enter(CoopHostBattlePhase.RestoringCampaign, now);
                    goto case CoopHostBattlePhase.RestoringCampaign;
                case CoopHostBattlePhase.RestoringCampaign:
                    if (!observed.CampaignRestored) return Issue(CoopHostBattleAction.RestoreCampaign, now);
                    _mustRestore = false;
                    if (_resultId == null)
                    {
                        Phase = CoopHostBattlePhase.RecoveryHold;
                        FailureReason = FailureReason ?? "result-unavailable-encounter-preserved";
                        return Wait(FailureReason);
                    }
                    Enter(CoopHostBattlePhase.ApplyingAftermath, now);
                    goto case CoopHostBattlePhase.ApplyingAftermath;
                case CoopHostBattlePhase.ApplyingAftermath:
                    if (!observed.NetworkReleased || !observed.CampaignRestored)
                    {
                        Phase = CoopHostBattlePhase.RecoveryHold;
                        FailureReason = "aftermath-context-lost";
                        return Wait(FailureReason);
                    }
                    if (observed.JournaledResultId == _resultId)
                    {
                        Phase = CoopHostBattlePhase.Completed;
                        return Wait("exact-result-journaled");
                    }
                    return Issue(CoopHostBattleAction.ApplyResult, now);
            }
            return CheckTimeout(now, "awaiting-native-acknowledgement");
        }

        private CoopHostBattleDecision CheckTimeout(double now, string reason)
        {
            if (Phase == CoopHostBattlePhase.InBattle || now - _phaseSince < _transitionTimeout)
                return Wait(reason);
            if (_recovery || Phase == CoopHostBattlePhase.ApplyingAftermath)
            {
                Phase = CoopHostBattlePhase.RecoveryHold;
                FailureReason = FailureReason ?? "native-recovery-timeout";
                return Wait(FailureReason);
            }
            BeginRecovery("native-transition-timeout", now);
            return Wait(FailureReason);
        }

        private void BeginRecovery(string reason, double now)
        {
            if (_recovery) return;
            _recovery = true;
            FailureReason = reason;
            if (!_protected)
            {
                Phase = CoopHostBattlePhase.RecoveryHold;
                return;
            }
            Enter(_needsNetworkRelease ? CoopHostBattlePhase.ReleasingNetwork :
                _mustRestore ? CoopHostBattlePhase.RestoringCampaign : CoopHostBattlePhase.RecoveryHold, now);
        }

        private void Enter(CoopHostBattlePhase phase, double now)
        { Phase = phase; _phaseSince = now; _issued = false; }

        private CoopHostBattleDecision Issue(CoopHostBattleAction action, double now)
        {
            if (_issued) return CheckTimeout(now, "action-already-issued");
            _issued = true;
            return new CoopHostBattleDecision(action, _resultId);
        }

        private static CoopHostBattleDecision Wait(string reason) =>
            new CoopHostBattleDecision(CoopHostBattleAction.Wait, reason: reason);
        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }

    // Bounded delay of the restored-campaign aftermath until the map replica
    // has a frame to show under the prisoner/loot screens. Never blocks forever.
    public static class CoopHostAftermathAnchorWait
    {
        public const double LimitSeconds = 3;
        public static bool ShouldWait(bool anchorReady, double now, double deadline) =>
            !anchorReady && now < deadline;
    }
}
