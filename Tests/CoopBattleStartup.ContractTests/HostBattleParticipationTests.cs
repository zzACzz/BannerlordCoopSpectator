using System;
using System.Linq;
using CoopSpectator.Infrastructure;

internal static class HostBattleParticipationTests
{
    private static int _assertions;

    internal static void Run()
    {
        if (!CoopHostAftermathAnchorWait.ShouldWait(false, 10.0, 12.9) || CoopHostAftermathAnchorWait.ShouldWait(true, 10.0, 12.9) ||
            CoopHostAftermathAnchorWait.ShouldWait(false, 13.0, 13.0) || CoopHostAftermathAnchorWait.ShouldWait(false, double.NaN, 13.0) ||
            CoopHostAftermathAnchorWait.LimitSeconds != 3)
            throw new System.Exception("Restored aftermath waits for a map anchor only within its bound.");
        HappyPath();
        DelayedJoinIsOneShot();
        LoginOverlapsDedicatedPreparation();
        LateConnectionCannotReviveExpiredJoin();
        ForeignBattleCannotAcknowledgeAnything();
        FailedJoinMustQuiesceBeforeRestore();
        CancellationBeforeProtectionCannotPublish();
        CancellationWithProtectionAcknowledgementRestores();
        LostResultNeverInventsOutcome();
        FirstUpdateIsSeparateFromRestoreValidation();
        NativeRestoreFailureIsTerminal();
        ResultReplacementIsTerminalForApplication();
        AftermathContextLossCannotRetry();
        CompletedStageCannotJoinAgain();
        IdentityAndClockValidation();
        CheckpointCannotAccumulateOrReplaceUserSaves();
        CheckpointResumeRequiresFreshExactBytes();
        CheckpointRejectsRepeatedTournamentAwards();
        CheckpointStorageSurvivesOldSaveReloadWithoutSharingResults();
        CheckpointRejectsAmbiguousWorldsAndForeignRecords();
        InterruptedCheckpointAdmission();
        EveryIssuedNativeRequestMustSettle();
        Console.WriteLine("Host participation invariants: " + _assertions + " assertions passed.");
    }

    private static void EveryIssuedNativeRequestMustSettle()
    {
        var tasks = new CoopHostPendingTasks();
        var first = new System.Threading.Tasks.TaskCompletionSource<bool>();
        var second = new System.Threading.Tasks.TaskCompletionSource<bool>();
        Equal(true, tasks.Settled);
        tasks.Add(first.Task); tasks.Add(first.Task); tasks.Add(second.Task);
        second.SetResult(true);
        Equal(false, tasks.Settled); // A newer completed request cannot hide the older one.
        tasks.ClearCompleted();
        Equal(false, tasks.Settled);
        first.SetResult(true);
        Equal(true, tasks.Settled);
        Equal(false, tasks.Failed);
        tasks.ClearCompleted();
        var cancelled = new System.Threading.Tasks.TaskCompletionSource<bool>();
        tasks.Add(cancelled.Task); cancelled.SetCanceled();
        Equal(true, tasks.Settled); Equal(true, tasks.Failed);
        tasks.ClearCompleted(); Equal(false, tasks.Failed);
    }

    private static void InterruptedCheckpointAdmission()
    {
        var identity = Id();
        Func<CoopHostCampaignCheckpointRecord> create = () => {
            var value = CheckpointRecord(identity, false);
            value.ManagerType = "exact-native-manager"; value.OriginalSaveSlot = "ordinary slot";
            return value;
        };
        var request = create(); var recorded = create();
        Func<CoopHostCampaignCheckpointRecord, CoopHostCampaignCheckpointRecord, string, string, string, string, bool> admit =
            CoopHostCampaignCheckpointContract.CanAdoptInterrupted;
        Equal(true, admit(request, recorded, recorded.SaveSha256, CheckpointWorld, recorded.ManagerType, recorded.OriginalSaveSlot));
        Equal(false, CoopHostCampaignCheckpointContract.CanReplace(CheckpointWorld, true, recorded, recorded.SaveSha256));
        Equal(false, admit(null, recorded, recorded.SaveSha256, CheckpointWorld, recorded.ManagerType, recorded.OriginalSaveSlot));
        Equal(false, admit(request, null, recorded.SaveSha256, CheckpointWorld, recorded.ManagerType, recorded.OriginalSaveSlot));
        foreach (var field in typeof(CoopHostCampaignCheckpointRecord).GetFields())
        {
            foreach (bool mutateRequest in new[] { true, false })
            {
                var a = create(); var b = create(); var target = mutateRequest ? a : b;
                if (field.FieldType == typeof(string)) field.SetValue(target, (field.GetValue(target) as string ?? "") + "-foreign");
                else if (field.FieldType == typeof(int)) field.SetValue(target, 0);
                else if (field.FieldType == typeof(bool)) field.SetValue(target, true);
                else throw new Exception("New persisted checkpoint field needs a recovery rejection test.");
                Equal(false, admit(a, b, recorded.SaveSha256, CheckpointWorld, recorded.ManagerType, recorded.OriginalSaveSlot));
            }
        }
        Equal(false, admit(request, recorded, new string('F', 64), CheckpointWorld, recorded.ManagerType, recorded.OriginalSaveSlot));
        Equal(false, admit(request, recorded, recorded.SaveSha256, "foreignworld", recorded.ManagerType, recorded.OriginalSaveSlot));
        Equal(false, admit(request, recorded, recorded.SaveSha256, CheckpointWorld, "foreign-manager", recorded.OriginalSaveSlot));
        Equal(false, admit(request, recorded, recorded.SaveSha256, CheckpointWorld, recorded.ManagerType, "foreign-slot"));
        Equal(false, admit(request, recorded, recorded.SaveSha256, CheckpointWorld, recorded.ManagerType, null));
        var saved = new System.Collections.Generic.Dictionary<string, string> { { "gold", "23" }, { "roster", "61" } };
        var current = new System.Collections.Generic.Dictionary<string, string> { { "roster", "61" }, { "gold", "23" } };
        Equal(true, CoopHostCampaignCheckpointContract.SameProgress(saved, current));
        current["gold"] = "24"; Equal(false, CoopHostCampaignCheckpointContract.SameProgress(saved, current));
        current["gold"] = "23"; current.Remove("roster"); Equal(false, CoopHostCampaignCheckpointContract.SameProgress(saved, current));
        current.Add("roster", "61"); current.Add("foreign", "value"); Equal(false, CoopHostCampaignCheckpointContract.SameProgress(saved, current));
        Equal(false, CoopHostCampaignCheckpointContract.SameProgress(null, current));
        Equal(false, CoopHostCampaignCheckpointContract.SameProgress(new System.Collections.Generic.Dictionary<string, string>(), new System.Collections.Generic.Dictionary<string, string>()));
    }

    private sealed class Harness
    {
        internal readonly CoopHostBattleIdentity Identity = Id();
        internal readonly CoopHostBattleParticipationContract Owner;
        internal readonly CoopHostBattleObservation Observation;
        internal double Time;
        internal Harness()
        {
            Owner = new CoopHostBattleParticipationContract(Identity, 10);
            Observation = new CoopHostBattleObservation { Identity = Identity, DedicatedAlive = true };
        }
        internal CoopHostBattleDecision Tick()
        { Observation.Sequence++; Time += 0.01; return Owner.Step(Observation, Time); }
        internal void Join()
        {
            Equal(CoopHostBattleAction.ProtectCampaign, Tick().Action);
            Observation.ProgressProtected = true;
            Equal(CoopHostBattleAction.PublishBattle, Tick().Action);
            Equal(CoopHostBattleAction.PrepareMultiplayer, Tick().Action);
            Observation.DedicatedBattleReady = true;
            Equal(CoopHostBattleAction.JoinOwnedBattle, Tick().Action);
        }
        internal void Battle()
        { Join(); Observation.ConnectedToExpectedBattle = true; Tick(); }
    }

    private static void HappyPath()
    {
        var run = new Harness(); run.Battle();
        run.Time += 10000;
        Equal(CoopHostBattleAction.Wait, run.Tick().Action); // Long battle is permitted.
        run.Observation.AuthoritativeResultId = "result-1";
        Equal(CoopHostBattleAction.ReleaseNetwork, run.Tick().Action);
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        run.Observation.NetworkReleased = true;
        Equal(CoopHostBattleAction.RestoreCampaign, run.Tick().Action);
        run.Observation.CampaignRestored = true;
        var apply = run.Tick();
        Equal(CoopHostBattleAction.ApplyResult, apply.Action);
        Equal("result-1", apply.ResultId);
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        run.Observation.JournaledResultId = "another-result";
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        run.Observation.JournaledResultId = "result-1"; run.Tick();
        Equal(CoopHostBattlePhase.Completed, run.Owner.Phase);
    }

    private static void DelayedJoinIsOneShot()
    {
        var run = new Harness(); run.Join();
        for (int i = 0; i < 200; i++) Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        run.Time += 11;
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        Equal(CoopHostBattleAction.ReleaseNetwork, run.Tick().Action);
        Equal(CoopHostBattlePhase.ReleasingNetwork, run.Owner.Phase);
    }

    private static void LoginOverlapsDedicatedPreparation()
    {
        var run = new Harness();
        Equal(CoopHostBattleAction.ProtectCampaign, run.Tick().Action);
        for (int i = 0; i < 5; i++) Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        run.Observation.ProgressProtected = true;
        Equal(CoopHostBattleAction.PublishBattle, run.Tick().Action);
        Equal(CoopHostBattleAction.PrepareMultiplayer, run.Tick().Action);
        Equal(CoopHostBattlePhase.WaitingForDedicated, run.Owner.Phase);
        for (int i = 0; i < 100; i++) Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        run.Observation.DedicatedBattleReady = true;
        Equal(CoopHostBattleAction.JoinOwnedBattle, run.Tick().Action);
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);

        // A pending native login owns callbacks even without a ready server or
        // an issued join. Cancellation, timeout and server loss must all drain it.
        foreach (string failure in new[] { "cancel", "timeout", "server", "login" })
        {
            run = new Harness(); run.Tick();
            run.Observation.ProgressProtected = true; run.Tick();
            Equal(CoopHostBattleAction.PrepareMultiplayer, run.Tick().Action);
            if (failure == "cancel") run.Observation.Cancelled = true;
            if (failure == "server") run.Observation.DedicatedAlive = false;
            if (failure == "login") run.Observation.Failed = true;
            if (failure == "timeout")
            {
                run.Time += 11;
                Equal(CoopHostBattleAction.Wait, run.Tick().Action);
            }
            Equal(CoopHostBattleAction.ReleaseNetwork, run.Tick().Action);
            Equal(CoopHostBattlePhase.ReleasingNetwork, run.Owner.Phase);
            for (int i = 0; i < 10; i++) Equal(CoopHostBattleAction.Wait, run.Tick().Action);
            run.Observation.NetworkReleased = true;
            Equal(CoopHostBattleAction.RestoreCampaign, run.Tick().Action);
        }
    }

    private static void ForeignBattleCannotAcknowledgeAnything()
    {
        var run = new Harness(); run.Join();
        var foreign = new CoopHostBattleObservation { Identity = Id(), Sequence = 900,
            ConnectedToExpectedBattle = true, NetworkReleased = true, CampaignRestored = true,
            AuthoritativeResultId = "foreign-result", JournaledResultId = "foreign-result" };
        Equal(CoopHostBattleAction.Wait, run.Owner.Step(foreign, run.Time + 1).Action);
        Equal(CoopHostBattlePhase.Joining, run.Owner.Phase);
        run.Time += 2;
        run.Observation.ConnectedToExpectedBattle = true; run.Tick();
        Equal(CoopHostBattlePhase.InBattle, run.Owner.Phase);
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
    }

    private static void LateConnectionCannotReviveExpiredJoin()
    {
        var run = new Harness(); run.Join();
        run.Time += 11;
        run.Observation.ConnectedToExpectedBattle = true;
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        Equal(CoopHostBattlePhase.ReleasingNetwork, run.Owner.Phase);
        Equal(CoopHostBattleAction.ReleaseNetwork, run.Tick().Action);
        Equal("native-transition-timeout", run.Owner.FailureReason);
    }

    private static void FailedJoinMustQuiesceBeforeRestore()
    {
        var run = new Harness(); run.Join();
        run.Observation.Failed = true;
        Equal(CoopHostBattleAction.ReleaseNetwork, run.Tick().Action);
        run.Observation.CampaignRestored = true;
        for (int i = 0; i < 20; i++) Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        Equal(CoopHostBattlePhase.ReleasingNetwork, run.Owner.Phase);
        run.Observation.NetworkReleased = true;
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        Equal(CoopHostBattlePhase.RecoveryHold, run.Owner.Phase);
    }

    private static void CancellationBeforeProtectionCannotPublish()
    {
        var run = new Harness(); run.Observation.Cancelled = true;
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        Equal(CoopHostBattlePhase.RecoveryHold, run.Owner.Phase);
    }

    private static void CancellationWithProtectionAcknowledgementRestores()
    {
        var run = new Harness(); run.Tick();
        run.Observation.ProgressProtected = true; run.Observation.Cancelled = true;
        Equal(CoopHostBattleAction.RestoreCampaign, run.Tick().Action);
    }

    private static void LostResultNeverInventsOutcome()
    {
        var run = new Harness(); run.Battle(); run.Observation.DedicatedAlive = false;
        Equal(CoopHostBattleAction.ReleaseNetwork, run.Tick().Action);
        run.Observation.NetworkReleased = true;
        Equal(CoopHostBattleAction.RestoreCampaign, run.Tick().Action);
        run.Observation.CampaignRestored = true;
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        Equal(CoopHostBattlePhase.RecoveryHold, run.Owner.Phase);
        run.Observation.AuthoritativeResultId = "late-result";
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
    }

    private static void FirstUpdateIsSeparateFromRestoreValidation()
    {
        var saved = new System.Collections.Generic.Dictionary<string, string>
        {
            { "MainPartyFood", "-113.35" }, { "MainPartyHealthyMemberCount", "809" },
            { "MainPartyWoundedMemberCount", "645" }
        };
        var preTick = new System.Collections.Generic.Dictionary<string, string>(saved);
        var postTick = new System.Collections.Generic.Dictionary<string, string>(preTick) { ["MainPartyFood"] = "-72.7" };
        Equal(false, CoopHostCampaignCheckpointContract.SameProgress(saved, postTick));

        var run = new Harness(); run.Battle();
        run.Observation.AuthoritativeResultId = "ostican-result";
        Equal(CoopHostBattleAction.ReleaseNetwork, run.Tick().Action);
        run.Observation.NetworkReleased = true;
        Equal(CoopHostBattleAction.RestoreCampaign, run.Tick().Action);
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        run.Observation.CampaignRestored = CoopHostCampaignCheckpointContract.SameProgress(saved, preTick);
        var apply = run.Tick();
        Equal(CoopHostBattleAction.ApplyResult, apply.Action);
        Equal("ostican-result", apply.ResultId);
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        run.Observation.JournaledResultId = "ostican-result";
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        Equal(CoopHostBattlePhase.Completed, run.Owner.Phase);
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
    }

    private static void NativeRestoreFailureIsTerminal()
    {
        foreach (string resultId in new[] { null, "result-1" })
        {
            var run = new Harness(); run.Battle();
            run.Observation.AuthoritativeResultId = resultId;
            run.Observation.DedicatedAlive = resultId != null;
            Equal(CoopHostBattleAction.ReleaseNetwork, run.Tick().Action);
            run.Observation.NetworkReleased = true;
            Equal(CoopHostBattleAction.RestoreCampaign, run.Tick().Action);
            run.Owner.FailCampaignRestore("protected progress mismatch");
            run.Owner.FailCampaignRestore("duplicate report");
            Equal(CoopHostBattlePhase.RecoveryHold, run.Owner.Phase);
            Equal("protected progress mismatch", run.Owner.FailureReason);

            run.Observation.CampaignRestored = true;
            run.Observation.AuthoritativeResultId = "late-result";
            Equal(CoopHostBattleAction.Wait, run.Tick().Action);
            run.Time += 1000;
            Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        }
    }

    private static void ResultReplacementIsTerminalForApplication()
    {
        var run = new Harness(); run.Battle();
        run.Observation.AuthoritativeResultId = "result-1"; run.Tick();
        run.Observation.AuthoritativeResultId = "result-2"; run.Tick();
        run.Observation.NetworkReleased = true; run.Tick();
        run.Observation.CampaignRestored = true;
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        Equal(CoopHostBattlePhase.RecoveryHold, run.Owner.Phase);
    }

    private static void AftermathContextLossCannotRetry()
    {
        var run = new Harness(); run.Battle();
        run.Observation.AuthoritativeResultId = "result-1"; run.Tick();
        run.Observation.NetworkReleased = true; run.Tick();
        run.Observation.CampaignRestored = true;
        Equal(CoopHostBattleAction.ApplyResult, run.Tick().Action);
        run.Observation.NetworkReleased = false;
        Equal(CoopHostBattleAction.Wait, run.Tick().Action);
        Equal(CoopHostBattlePhase.RecoveryHold, run.Owner.Phase);
    }

    private static void CompletedStageCannotJoinAgain()
    {
        var run = new Harness(); run.Battle();
        run.Observation.AuthoritativeResultId = "r"; run.Tick();
        run.Observation.NetworkReleased = true; run.Tick();
        run.Observation.CampaignRestored = true; run.Tick();
        run.Observation.JournaledResultId = "r"; run.Tick();
        for (int i = 0; i < 20; i++) Equal(CoopHostBattleAction.Wait, run.Tick().Action);
    }

    private static void IdentityAndClockValidation()
    {
        bool rejected = false;
        try { new CoopHostBattleIdentity("session", "campaign", "b", "instance", "hash"); }
        catch (ArgumentException) { rejected = true; }
        Equal(true, rejected);
        var run = new Harness(); run.Tick();
        Equal(CoopHostBattleAction.Wait, run.Owner.Step(run.Observation, double.NaN).Action);
        Equal(CoopHostBattlePhase.RecoveryHold, run.Owner.Phase);
    }

    private static void CheckpointCannotAccumulateOrReplaceUserSaves()
    {
        var prior = CheckpointRecord(Id(), true);
        Equal(true, CoopHostCampaignCheckpointContract.CanReplace(CheckpointWorld, false, null, null));
        Equal(false, CoopHostCampaignCheckpointContract.CanReplace(CheckpointWorld, true,
            null, prior.SaveSha256)); // Existing user/unowned save.
        prior.Completed = false;
        Equal(false, CoopHostCampaignCheckpointContract.CanReplace(CheckpointWorld, true, prior, prior.SaveSha256));
        prior.Completed = true;
        Equal(false, CoopHostCampaignCheckpointContract.CanReplace(CheckpointWorld, true, prior, new string('B', 64)));
        Equal(false, CoopHostCampaignCheckpointContract.CanReplace(CheckpointWorld, false, prior, null));
        Equal(true, CoopHostCampaignCheckpointContract.CanReplace(CheckpointWorld, true, prior, prior.SaveSha256));

        // A crashed owner leaves an unresolved record; it is retired, never a permanent lock.
        Equal(false, CoopHostCampaignCheckpointContract.IsAbandoned(CheckpointWorld, prior));
        Equal(false, CoopHostCampaignCheckpointContract.IsAbandoned(CheckpointWorld, null));
        prior.Completed = false;
        Equal(true, CoopHostCampaignCheckpointContract.IsAbandoned(CheckpointWorld, prior));
        Equal(false, CoopHostCampaignCheckpointContract.IsAbandoned("ZyXwVu987654", prior));
        prior.ApplyingTournamentResultId = "result";
        Equal(true, CoopHostCampaignCheckpointContract.IsAbandoned(CheckpointWorld, prior));
        prior.Schema = 1;
        Equal(false, CoopHostCampaignCheckpointContract.IsAbandoned(CheckpointWorld, prior));
        // The retained result and its temporary sibling must fit the 260-character Windows
        // path limit under a long (OneDrive, 40-character account) Documents folder.
        string documents = @"C:\Users\" + new string('u', 40) + @"\OneDrive\Documents\Mount and Blade II Bannerlord";
        string folder = System.IO.Path.Combine(documents, "CoopSpectator", "HostCampaignCheckpoints", "v2",
            CoopHostCampaignCheckpointContract.StorageKey(CheckpointWorld));
        string resultName = CoopHostCampaignCheckpointContract.ResultFileName(Id().BattleInstanceId);
        Equal(true, System.IO.Path.Combine(folder, resultName).Length < 260);
        Equal(true, System.IO.Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp").Length < 260);
        Equal(true, resultName.StartsWith("result-") && !resultName.StartsWith("pending-"));
        Equal("coop_interrupted_20261121_231205",
            CoopHostCampaignCheckpointContract.InterruptedSaveName(new DateTime(2026, 11, 21, 23, 12, 5)));
        var kept = Enumerable.Range(1, 7).Select(day =>
            CoopHostCampaignCheckpointContract.InterruptedSaveName(new DateTime(2026, 11, day))).ToList();
        kept.Add("ordinary-save");
        var expired = CoopHostCampaignCheckpointContract.ExpiredInterruptedSaves(kept);
        Equal(2, expired.Length);
        Equal(true, expired.Contains("coop_interrupted_20261101_000000") && expired.Contains("coop_interrupted_20261102_000000"));
    }

    private static void CheckpointResumeRequiresFreshExactBytes()
    {
        var expected = Id();
        var record = CheckpointRecord(expected, false);
        Equal(true, Resume(expected, record));
        Equal(false, CoopHostCampaignCheckpointContract.CanResume(expected, record, record.SaveSha256,
            CheckpointWorld, expected.CampaignId, expected.BattleInstanceId, false));
        Equal(false, CoopHostCampaignCheckpointContract.CanResume(expected, record, new string('D', 64),
            CheckpointWorld, expected.CampaignId, expected.BattleInstanceId, true));
        var older = new CoopHostBattleIdentity(expected.Session, expected.CampaignId, expected.BattleId,
            Guid.NewGuid().ToString("N"), expected.RosterSha256);
        Equal(false, Resume(expected, CheckpointRecord(older, false)));
        Equal(false, CoopHostCampaignCheckpointContract.CanResume(expected, record, record.SaveSha256,
            CheckpointWorld, Id().CampaignId, expected.BattleInstanceId, true));
        Equal(false, CoopHostCampaignCheckpointContract.CanResume(expected, record, record.SaveSha256,
            CheckpointWorld, expected.CampaignId, older.BattleInstanceId, true));
        Equal(false, CoopHostCampaignCheckpointContract.CanResume(expected, record, record.SaveSha256,
            "OtherWorld12", expected.CampaignId, expected.BattleInstanceId, true));
        record.Completed = true;
        Equal(false, Resume(expected, record)); // Completed work cannot be restored/replayed.
    }

    private const string CheckpointWorld = "AbCdEf012345";

    private static void CheckpointRejectsRepeatedTournamentAwards()
    {
        var previous = Id();
        var identity = new CoopHostBattleIdentity(previous.Session, previous.CampaignId,
            CoopTournamentOpening.BattleIdFor(previous.BattleInstanceId), previous.BattleInstanceId, previous.RosterSha256);
        string result = CoopTournamentOpening.ResultIdFor(identity.BattleInstanceId);
        var record = CheckpointRecord(identity, false);
        Equal(false, CoopHostCampaignCheckpointContract.CanBeginTournamentResult(previous, record, result));
        Equal(false, CoopHostCampaignCheckpointContract.CanBeginTournamentResult(identity, record, previous.BattleInstanceId));
        Equal(true, CoopHostCampaignCheckpointContract.CanBeginTournamentResult(identity, record, result));
        record.ApplyingTournamentResultId = result;
        Equal(false, CoopHostCampaignCheckpointContract.CanBeginTournamentResult(identity, record, result));
        Equal(false, Resume(identity, record));
        Equal(false, CoopHostCampaignCheckpointContract.CanReplace(CheckpointWorld, true, record, record.SaveSha256));
        record.Completed = true;
        Equal(true, CoopHostCampaignCheckpointContract.CanReplace(CheckpointWorld, true, record, record.SaveSha256));
    }

    private static CoopHostCampaignCheckpointRecord CheckpointRecord(CoopHostBattleIdentity identity, bool completed) =>
        new CoopHostCampaignCheckpointRecord {
            Schema = CoopHostCampaignCheckpointContract.Schema,
            StorageKey = CoopHostCampaignCheckpointContract.StorageKey(CheckpointWorld), UniqueGameId = CheckpointWorld,
            SaveName = CoopHostCampaignCheckpointContract.SaveName(CheckpointWorld), SaveSha256 = new string('C', 64),
            Session = identity.Session, CampaignId = identity.CampaignId, BattleId = identity.BattleId,
            BattleInstanceId = identity.BattleInstanceId, RosterSha256 = identity.RosterSha256, Completed = completed,
            ManagerType = "native-manager", OriginalSaveSlot = "ordinary-save"
        };

    private static bool Resume(CoopHostBattleIdentity identity, CoopHostCampaignCheckpointRecord record) =>
        CoopHostCampaignCheckpointContract.CanResume(identity, record, record.SaveSha256,
            CheckpointWorld, identity.CampaignId, identity.BattleInstanceId, true);

    private static void CheckpointStorageSurvivesOldSaveReloadWithoutSharingResults()
    {
        // Pin the persisted v2 key format; accidental algorithm/casing changes
        // would otherwise silently start accumulating new slots after upgrades.
        Equal("9D6E9B42CA2F6FA93EE7DF8AD154FD281343D137D639E08C27765728AEB31CFD",
            CoopHostCampaignCheckpointContract.StorageKey(CheckpointWorld));
        var beforeReload = Id();
        var afterReload = Id(); // An old ordinary save has no serialized journal ID.
        var prior = CheckpointRecord(beforeReload, true);
        var next = CheckpointRecord(afterReload, false);
        Equal(prior.StorageKey, next.StorageKey);
        Equal(prior.SaveName, next.SaveName);
        Equal(true, CoopHostCampaignCheckpointContract.CanReplace(CheckpointWorld, true, prior, prior.SaveSha256));
        Equal(true, Resume(afterReload, next));
        prior.Completed = false;
        Equal(false, Resume(afterReload, prior)); // Same storage owner grants no result/resume authority.
        var owner = new CoopHostBattleParticipationContract(afterReload, 10);
        var stale = new CoopHostBattleObservation { Identity = beforeReload, Sequence = 1, DedicatedAlive = true,
            AuthoritativeResultId = "old-result", JournaledResultId = "old-result", CampaignRestored = true };
        Equal(CoopHostBattleAction.Wait, owner.Step(stale, 0).Action);
        Equal(CoopHostBattlePhase.ProtectingCampaign, owner.Phase); // Foreign facts cannot advance the new run.
        Equal(false, next.SaveName == CoopHostCampaignCheckpointContract.SaveName("OtherWorld12"));
        Equal(false, next.SaveName == CoopHostCampaignCheckpointContract.SaveName(CheckpointWorld.ToUpperInvariant()));
        Equal(false, next.SaveName.Contains(afterReload.CampaignId));
    }

    private static void CheckpointRejectsAmbiguousWorldsAndForeignRecords()
    {
        foreach (string world in new[] { null, "", "oldSave", "OLDSAVE", " " + CheckpointWorld,
            "../campaign1", "AbCdEf01234\n", "AbCdEf01234é", new string('A', 256) })
        {
            bool rejected = false;
            try { CoopHostCampaignCheckpointContract.SaveName(world); }
            catch (ArgumentException) { rejected = true; }
            Equal(true, rejected);
            Equal(false, CoopHostCampaignCheckpointContract.CanReplace(world, false, null, null));
        }
        foreach (Action<CoopHostCampaignCheckpointRecord> corrupt in new Action<CoopHostCampaignCheckpointRecord>[] {
            r => r.Schema = 0, r => r.Schema = 1, r => r.Schema = 3,
            r => r.StorageKey = null, r => r.StorageKey = new string('0', 64),
            r => r.UniqueGameId = "OtherWorld12", r => r.SaveName = "ordinary-save",
            r => r.SaveName = "coop_host_" + r.CampaignId, r => r.SaveSha256 = null,
            r => r.SaveSha256 = new string('Z', 64), r => r.Session = null,
            r => r.CampaignId = null, r => r.BattleId = null,
            r => r.BattleInstanceId = null, r => r.RosterSha256 = null })
        {
            var identity = Id();
            var record = CheckpointRecord(identity, true);
            corrupt(record);
            Equal(false, CoopHostCampaignCheckpointContract.CanReplace(CheckpointWorld, true, record, record.SaveSha256));
            record.Completed = false;
            Equal(false, Resume(identity, record));
        }
    }

    private static CoopHostBattleIdentity Id() => new CoopHostBattleIdentity(Guid.NewGuid().ToString("N"),
        Guid.NewGuid().ToString("N"), "exact-field", Guid.NewGuid().ToString("N"), new string('A', 64));

    private static void Equal<T>(T expected, T actual)
    {
        _assertions++;
        if (!Equals(expected, actual)) throw new InvalidOperationException(
            "Host participation invariant: expected " + expected + ", actual " + actual);
    }
}
