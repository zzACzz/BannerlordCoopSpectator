using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using CoopSpectator.Infrastructure;
using CoopSpectator.Infrastructure.Relief;

internal static class Program
{
    private static int Main()
    {
        try
        {
            HostBattleParticipationTests.Run();
            HostSiegeContractTests.Run();
            TournamentOpeningTests.Run();
            OpenSeaOpeningTests.Run();
            ValidateVillageSceneSuffixRouting();
            ValidateServerScoreboardDependencyDecision();
            ValidateServerScoreboardDependencySourceWiring();
            ValidateLordsHallCampaignPowerHeader();
            ValidateStockLauncherRelaunchArguments();
            ValidateScriptFreeLauncher();
            ValidateExactReliefUniqueSettlementResolution();
            ValidateExactReliefResolutionIsSideOrderIndependent();
            ValidateExactReliefAttachedPartyMatchesArmyLeader();
            ValidateExactReliefRejectsUnrelatedActiveSiege();
            ValidateExactReliefRejectsOtherBattleTypes();
            ValidateExactReliefRejectsCompletedSiege();
            ValidateExactReliefRejectsZeroAndAmbiguousCandidates();
            ValidateExactReliefRejectsBothSidesInSameBesiegerArmy();
            ValidateExactReliefResolutionIsIdempotentAndNonMutating();
            ValidateExactReliefSnapshotAndServerSourceFlow();
            ValidateCompleteApplication();
            ValidatePartialRejection();
            ValidateEntryCountMismatch();
            ValidateSuccessfulRetry();
            ValidateInitialBarrierRejectsPartialApplication();
            ValidateActiveBattleAcknowledgesStaleLifecycleRejection();
            ValidateActiveBattleRejectsTransportCountMismatch();
            ValidateBattleEndedRejectsPartialApplication();
            ValidateRetryWaitsForDelay();
            ValidateRetryRunsAfterDelay();
            ValidateSupersededTransmissionIsReplaced();
            ValidateNavalCombatPenaltyShare();
            ValidateNavalCrewEffects();
            ValidateNavalPerkEffects();
            ValidatePerkSeaRules();
            ValidateNavalMoraleEffects();
            ValidateNavalAtmosphereProfiles();
        ValidateLandAtmosphereProfiles();
        ValidateWeatherRules();
        ValidateRainWind();
        ValidateSeaClockFollow();
        ValidateSeaFloorRule();
        ValidateStackStep();
        ValidateLocalAddressRule();
        ValidateServerLinkRule();
            ValidateSnapshotRefreshPreservesDeferredBootstrap();
            ValidateSnapshotReadyReplaysDeferredBootstrap();
            ValidateMissionBoundaryClearsDeferredBootstrap();
            ValidateAlreadyMaterializedAgentIsNotReplayed();
            ValidateFacingEnemyDoesNotRequireWorldPosition();
            ValidateFacingDirectionRequiresValidWorldPosition();
            ValidateFacingDirectionRejectsMissingWorldPosition();
            ValidateFacingDirectionRejectsInvalidWorldPosition();
            ValidateRemovedGeneralReleasesOwnership();
            ValidateRemovedCaptainReleasesOwnedFormation();
            ValidateRemovedUnownedAgentDoesNotReleaseOwnership();
            ValidateSpectatorAgentDoesNotReleaseOwnership();
            ValidateClientRemovalDoesNotReleaseOwnership();
            ValidateFieldBattleReleaseIssuesCharge();
            ValidateExactSiegeReleasePreservesNativeAi();
            ValidateEmptyFormationDoesNotReceiveCharge();
            ValidateRemovedGeneralPreservesLivingCaptainFormation();
            ValidateRemovedGeneralReleasesUnownedFormation();
            ValidateRemovedGeneralReleasesDisconnectedCaptainFormation();
            ValidateRemovedCaptainReleasesItsEmptyFormation();
            ValidateUnrelatedRemovalPreservesUnownedFormation();
            ValidateMountedHeroInitialMissingLinkRequestsRepair();
            ValidateMountedHeroVerifiedLinkPreservesRuntimeDismount();
            ValidateMountedHeroMountDeathPreservesRuntimeDismount();
            ValidateMountedHeroRemountVerifiesLiveLink();
            ValidateMountedHeroMountSwapVerifiesNewLiveLink();
            ValidateMountedHeroWithoutTrackedMountDoesNotRepair();
            ValidateMissingCommanderAgentDefersPresentationReplacement();
            ValidateMissingCommanderEntryDefersPresentationReplacement();
            ValidateReadyCommanderAllowsPresentationReplacement();
            ValidateIncompleteCommanderArmyDefersPresentationReplacement();
            ValidateCommanderReadinessRetryCanSucceed();
            ValidateMissingRequiredCommanderBehaviorIsHardFailure();
            ValidateUnitSelectionSearchContract();
            ValidateWeaponRuntimeWaitsForSnapshot();
            ValidatePossessedHeroEmptyWeaponSlotIsSuppressed();
            ValidateCraftedThrowingAxeUsageIsAllowed();
            ValidateInvalidCraftedWeaponUsageIsSuppressed();
            ValidateWeaponRuntimeContractDoesNotAffectNonCoopTraffic();
            ValidateExactHeroAgentCapabilityFlagMapping();
            ValidateExactHeroAgentCapabilityFlagsPreserveExistingFlags();
            ValidateClientExactHeroCapabilityApplyOrder();
            ValidateStrictExactHeroUsesAuthoritativeCreateAgentMissionEquipment();
            ValidateStrictExactHeroRejectsIncompatibleMissionEquipment();
            ValidatePossessionDoesNotInjectWeaponRuntimeState();
            ValidateMissingItemCatalogExcludesLoadedItems();
            ValidateMissingItemCatalogLoadsEachMissingIdOnce();
            ValidateMissingItemCatalogRejectsInvalidNodes();
            ValidateMissingItemCatalogPreservesMultiplayerStoryBannerParity();
            ValidateItemNetworkIdentityDigest();
            ValidateStandaloneCampaignSkipsCraftedMirrorMaterialization();
            ValidateNetworkRuntimeUsesOnlyReadyPreloadedCraftingCatalog();
            ValidateUnavailableCraftingCatalogIsRejected();
            ValidateCraftingPieceCanonicalityContract();
            ValidateCampaignSmithyCraftingPieceSelectionContract();
            ValidateRejectedCraftedMirrorIsNotRetried();
            ValidateCraftedMirrorFailureUsesSafeWeaponSlotFallback();
            ValidateBundledBannerlord148CraftingCatalog();
            ValidateRuntimeCraftingRegistryDoesNotMutateGlobalCatalogs();
            Console.WriteLine("Coop battle startup contract tests passed.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static void ValidateServerScoreboardDependencyDecision()
    {
        Assert(
            CoopScoreboardBehaviorDependencyContract.Resolve(
                isServerOrRecorder: true,
                hasScoreboard: true,
                hasGameModeClient: false) ==
            CoopScoreboardBehaviorDependencyAction.InsertServerBridge,
            "A server scoreboard without a game-mode client must require the server bridge.");
        Assert(
            CoopScoreboardBehaviorDependencyContract.IsSatisfied(
                isServerOrRecorder: true,
                hasScoreboard: true,
                hasGameModeClient: true),
            "A server scoreboard with a game-mode client must satisfy the dependency.");
        Assert(
            CoopScoreboardBehaviorDependencyContract.IsSatisfied(
                isServerOrRecorder: true,
                hasScoreboard: false,
                hasGameModeClient: false),
            "A server stack without a scoreboard must not require the bridge.");
        Assert(
            CoopScoreboardBehaviorDependencyContract.IsSatisfied(
                isServerOrRecorder: false,
                hasScoreboard: true,
                hasGameModeClient: false),
            "A non-server scoreboard must remain outside the server dependency contract.");
    }

    private static void ValidateStockLauncherRelaunchArguments()
    {
        bool Build(string line, out string result) =>
            CoopSpectator.Infrastructure.CoopStockLauncherRelaunchContract.TryBuildArguments(line, out result);

        Assert(
            Build("/singleplayer _MODULES_*Native*SandBoxCore*CustomBattle*Sandbox*StoryMode*NavalDLC*CoopSpectator*_MODULES_ /continuegame", out string naval) &&
            naval == "/singleplayer _MODULES_*Native*SandBoxCore*CustomBattle*Sandbox*StoryMode*NavalDLC*Multiplayer*CoopSpectator*_MODULES_ /continuegame",
            "A stock single-player launch must gain Multiplayer directly before the mod and keep every other argument.");
        Assert(
            Build("/singleplayer _MODULES_*Native*CoopSpectator*Sandbox*_MODULES_", out string early) &&
            early == "/singleplayer _MODULES_*Native*Multiplayer*CoopSpectator*Sandbox*_MODULES_",
            "Multiplayer must precede the mod wherever the launcher ordered it.");
        Assert(
            !Build("/singleplayer _MODULES_*Native*SandBoxCore*Sandbox*Multiplayer*CoopSpectator*_MODULES_", out _),
            "A launch that already loads Multiplayer must not restart.");
        Assert(
            !Build("/singleplayer _MODULES_*Native*SandBoxCore*Sandbox*_MODULES_", out _),
            "A launch without the mod must not restart.");
        Assert(
            !Build("/singleplayer _MODULES_*Native*CoopSpectator", out _) && !Build(string.Empty, out _) && !Build(null, out _),
            "A malformed or empty command line must not restart.");
    }

    // The Nexus Mods package starts the game with a plain batch file; the mod
    // prepares the campaign resources itself. The GitHub package keeps its
    // script helpers and must not change.
    private static void ValidateScriptFreeLauncher()
    {
        string root = FindRepositoryRoot();
        string nexus = File.ReadAllText(Path.Combine(root, "Nexus", "Warhost.cmd"));
        string github = File.ReadAllText(Path.Combine(root, "Warhost.cmd"));
        string helper = File.ReadAllText(Path.Combine(root, "Module", "CoopSpectator", "CoopPrepareContentProfile.ps1"));
        string submodule = File.ReadAllText(Path.Combine(root, "SubModule.cs"));
        string preparation = File.ReadAllText(Path.Combine(root, "Infrastructure", "CoopClientContentPreparation.cs"));

        foreach (string forbidden in new[] { "powershell", ".ps1", "pwsh", "wscript", "cscript", "mshta", "certutil", "bitsadmin", "curl", "reg add" })
            Assert(nexus.IndexOf(forbidden, StringComparison.OrdinalIgnoreCase) < 0,
                "The Nexus launcher must not use a script helper or a download tool: " + forbidden);
        Assert(github.Contains("CoopPrepareContentProfile.ps1") && github.Contains("CoopShaderCacheModeSwitch.ps1") &&
            File.Exists(Path.Combine(root, "Module", "CoopSpectator", "CoopShaderCacheModeSwitch.ps1")),
            "The GitHub launcher keeps its script helpers.");

        // The module order the script helper writes is the order the batch file must use.
        Assert(helper.Contains("$modules='_MODULES_*Native*SandBoxCore*Sandbox*Multiplayer*'") &&
            helper.Contains("if ($mode -eq 'Naval') { $modules+='CoopSpectatorNavalCatalog*' }") &&
            helper.Contains("$modules+='CoopSpectatorMapResources*'") &&
            helper.Contains("$modules+='CoopSpectator*'") &&
            helper.Contains("if ($mode -eq 'Naval') { $modules+='NavalDLC*' }"),
            "The script helper's module order is the reference for the Nexus launcher; update both together.");
        Assert(nexus.Contains("set \"JOIN_MODULES=Native*SandBoxCore*Sandbox*Multiplayer*CoopSpectatorMapResources*CoopSpectator\"") &&
            nexus.Contains("set \"JOIN_MODULES=Native*SandBoxCore*Sandbox*Multiplayer*CoopSpectatorNavalCatalog*CoopSpectatorMapResources*CoopSpectator*NavalDLC\""),
            "The Nexus launcher joins with the same module order as the script helper, for both content profiles.");
        Assert(nexus.Contains("set \"PREPARE_ARGUMENTS=/multiplayer _MODULES_*Native*SandBoxCore*Sandbox*Multiplayer*CoopSpectator*_MODULES_\""),
            "The preparation start loads neither resource module, so the mod may rebuild them.");
        Assert(nexus.Contains("set \"COOPSPECTATOR_PREPARE=%CONTENT_PROFILE%\"") &&
            nexus.Contains("CoopWarhost_launch_%RANDOM%_%RANDOM%.txt") &&
            nexus.Contains("if \"%PREPARED%\"==\"0\" goto prepare") &&
            nexus.Contains("if \"%RESULT_STATE%\"==\"prepared\" goto play"),
            "The Nexus launcher asks for one preparation start and plays only after the mod reported success.");
        Assert(nexus.Contains("What to do: close every running copy of Bannerlord, verify the game files in Steam"),
            "A failed preparation tells the player what to do.");
        Assert(CoopClientContentPreparationContract.PrepareVariable == "COOPSPECTATOR_PREPARE" &&
            CoopClientContentPreparationContract.ResultVariable == "COOPSPECTATOR_LAUNCH_RESULT",
            "The mod reads the variables the Nexus launcher sets.");

        // Nexus Mods quarantines an upload that holds any script file, so the
        // launcher travels as its own archive and the client archive has none.
        string release = File.ReadAllText(Path.Combine(root, "scripts", "CreateReleasePackage.ps1"));
        Assert(release.Contains("'(?i)\\.(bat|cmd|ps1|vbs|js|exe|pdb)$'") &&
            release.Contains("New-FilteredZipArchive $githubClientZip $nexusClientTempZip $nexusClientExclusions $documents") &&
            release.Contains("New-SingleFileZipArchive $nexusLauncher \"Warhost.cmd\" $nexusLauncherTempZip"),
            "The Nexus client archive holds no script file; the Nexus launcher is a separate archive.");

        int first = submodule.IndexOf("CoopClientContentPreparation.RunBeforeSubmoduleConstruction();", StringComparison.Ordinal);
        int admission = submodule.IndexOf("CoopNavalClientModuleAdmission.PrepareBeforeSubmoduleConstruction();", StringComparison.Ordinal);
        Assert(first >= 0 && first < admission,
            "The resource check runs before the War Sails admission, which throws on outdated resources.");
        Assert(preparation.Contains("if (!reports) return;") && preparation.Contains("if (!string.IsNullOrEmpty(request))"),
            "Without the launcher's variables (the GitHub start) the mod neither prepares nor ends the process.");

        Assert(CoopClientContentPreparationContract.TryParseProfile("Base", out bool naval) && !naval &&
            CoopClientContentPreparationContract.TryParseProfile("Naval", out naval) && naval &&
            !CoopClientContentPreparationContract.TryParseProfile("naval", out _) &&
            !CoopClientContentPreparationContract.TryParseProfile(null, out _),
            "Only the two content profiles of the launcher are accepted.");

        string temp = Path.Combine(Path.GetTempPath(), "warhost-contract");
        string[] roots = { temp + Path.DirectorySeparatorChar, null, "" };
        bool Accept(string path) => CoopClientContentPreparationContract.TryAcceptResultPath(path, roots, out _);
        Assert(Accept(Path.Combine(temp, "CoopWarhost_launch_123_32767.txt")),
            "A result file of the launcher's own pattern in the temporary folder is accepted.");
        Assert(!Accept(Path.Combine(temp, "sub", "CoopWarhost_launch_1_2.txt")) &&
            !Accept(Path.Combine(temp, "..", "CoopWarhost_launch_1_2.txt")) &&
            !Accept(Path.Combine(temp, "CoopWarhost_launch_1_2.cmd")) &&
            !Accept(Path.Combine(temp, "CoopWarhost_launch_12.txt")) &&
            !Accept(Path.Combine(temp, "CoopWarhost_launch_1_2_3.txt")) &&
            !Accept(Path.Combine(temp, "CoopWarhost_launch_a_2.txt")) &&
            !Accept(Path.Combine(temp, "SubModule.xml")) &&
            !Accept("CoopWarhost_launch_1_2.txt") && !Accept(null),
            "The mod writes its launch result only to a file of the launcher's pattern directly in the temporary folder.");

        Assert(CoopClientContentPreparationContract.FormatResult(CoopClientContentPreparationContract.Prepared, null) == "prepared" &&
            CoopClientContentPreparationContract.FormatResult(CoopClientContentPreparationContract.Stale, " ") == "stale",
            "A result without a detail is the state alone.");
        string failed = CoopClientContentPreparationContract.FormatResult(CoopClientContentPreparationContract.Failed,
            "Close it & run \"x\" | del %TEMP% > nul ^ <a>!\r\nC:\\Program Files (x86)\\Game");
        Assert(failed.StartsWith("failed|", StringComparison.Ordinal) && failed.IndexOf('|', 7) < 0 &&
            failed.IndexOfAny(new[] { '&', '"', '%', '>', '<', '^', '!', '\r', '\n' }) < 0 &&
            failed.Contains("C:\\Program Files (x86)\\Game"),
            "The detail the batch file prints holds no character with a meaning for the command interpreter.");

        // The start that ends on purpose must not make the game offer safe mode.
        string Mark(string text) => CoopClientContentPreparationContract.MarkSafelyExited(text);
        Assert(Mark("a = 1\r\nsafely_exited = 0\r\nb = 0\r\n") == "a = 1\r\nsafely_exited = 1\r\nb = 0\r\n" &&
            Mark("safely_exited = 0") == "safely_exited = 1" && Mark("a = 1\nsafely_exited = 0\n") == "a = 1\nsafely_exited = 1\n",
            "The engine's own mark of a normal exit is restored and nothing else in its configuration changes.");
        Assert(Mark("a = 1\r\nsafely_exited = 1\r\n") == null && Mark("not_safely_exited = 0\r\n") == null &&
            Mark("safely_exited = 00\r\n") == null && Mark("safely_exited = 0\r\nsafely_exited = 0\r\n") == null &&
            Mark("") == null && Mark(null) == null,
            "An unexpected configuration text is left untouched.");
        Assert(preparation.IndexOf("MarkSafelyExited();", StringComparison.Ordinal) <
            preparation.IndexOf("Process.GetCurrentProcess().Kill();", StringComparison.Ordinal) &&
            preparation.Contains("new UTF8Encoding(false)"),
            "The mark is restored before the process ends, without a byte-order mark the engine would not expect.");
    }

    private static void ValidateLordsHallCampaignPowerHeader()
    {
        const string scene = "european_castle_keep_a_l1_interior";
        CoopSpectator.Network.Messages.BattleScenarioContextMessage Hall(string state, string initializerScene) =>
            new CoopSpectator.Network.Messages.BattleScenarioContextMessage
            {
                IsSiegeBattle = true,
                SiegeContext = new CoopSpectator.Network.Messages.BattleSiegeContextMessage
                {
                    SiegeSubtype = "LordsHall",
                    CurrentSiegeState = state,
                    SceneLocationId = "lordshall",
                    MissionShell = "SiegeLordsHallFightMission",
                    SettlementId = "castle_E1",
                    HasMissionInitializerRecord = true,
                    MissionInitializerSceneName = initializerScene
                }
            };

        Assert(
            CoopSpectator.Infrastructure.LordsHall.LordsHallScenarioContract.IsValidatedScenario(
                Hall("InTheLordsHall", scene), scene, out _),
            "A validated keep fight must qualify for the campaign power header.");
        Assert(
            !CoopSpectator.Infrastructure.LordsHall.LordsHallScenarioContract.IsValidatedScenario(
                Hall("InTheLordsHall", "other_keep_interior"), scene, out _),
            "A keep fight on another scene must not qualify.");
        Assert(
            !CoopSpectator.Infrastructure.LordsHall.LordsHallScenarioContract.IsValidatedScenario(
                Hall("OnTheWalls", scene), scene, out _),
            "A wall assault must keep its own presentation.");

        string repositoryRoot = FindRepositoryRoot();
        string power = File.ReadAllText(Path.Combine(
            repositoryRoot, "Mission", "CoopBattlePowerNetworkController.cs"));
        string observer = File.ReadAllText(Path.Combine(
            repositoryRoot, "Mission", "CoopMissionBehaviors.cs"));
        int rule = power.IndexOf("internal static bool SupportsStandardBattleMission(", StringComparison.Ordinal);
        int hall = power.IndexOf("internal static bool SupportsLordsHallMission(", StringComparison.Ordinal);
        Assert(
            rule >= 0 && hall > rule &&
            power.Substring(rule, hall - rule).Contains("SupportsLordsHallMission(scenarioContext, runtimeScene)") &&
            power.Substring(hall).Contains("LordsHallScenarioContract.IsValidatedScenario("),
            "The shared battle-power rule must admit the validated keep fight.");
        Assert(
            observer.Contains(
                "!CoopBattlePowerNetworkController.SupportsLordsHallMission(snapshot.ScenarioContext, mission.SceneName) &&"),
            "The dedicated observer must attach battle power to the keep fight.");
    }

    private static void ValidateServerScoreboardDependencySourceWiring()
    {
        string repositoryRoot = FindRepositoryRoot();
        string bridgeSource = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "GameMode",
            "MissionMultiplayerScoreboardServerBridge.cs"));
        string helperSource = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "GameMode",
            "MissionBehaviorHelpers.cs"));
        string coopBattleSource = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "GameMode",
            "MissionMultiplayerCoopBattleMode.cs"));
        string tdmCloneSource = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "GameMode",
            "MissionMultiplayerTdmCloneMode.cs"));
        string hideoutDaySource = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "GameMode",
            "MissionMultiplayerCoopHideoutDayMode.cs"));
        string hideoutNightSource = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "GameMode",
            "MissionMultiplayerCoopHideoutNightMode.cs"));
        string siegeSource = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "GameMode",
            "MissionMultiplayerCoopSiegeAssaultWithDeploymentMode.cs"));
        string suppressionPatchSource = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "Patches",
            "BattleShellSuppressionPatch.cs"));

        Assert(
            bridgeSource.Contains(
                "MissionMultiplayerGameModeBaseClient",
                StringComparison.Ordinal) &&
            bridgeSource.Contains(
                "private readonly MultiplayerGameType _gameType;",
                StringComparison.Ordinal) &&
            !bridgeSource.Contains("override void AfterStart", StringComparison.Ordinal) &&
            !bridgeSource.Contains("ModLogger", StringComparison.Ordinal),
            "The server bridge must be a minimal game-mode client dependency without lifecycle interception or diagnostics.");
        int helperInsertIndex = helperSource.IndexOf("list.Insert(", StringComparison.Ordinal);
        int helperScoreboardIndex = helperSource.IndexOf(
            "scoreboardIndex,",
            helperInsertIndex,
            StringComparison.Ordinal);
        int helperBridgeIndex = helperSource.IndexOf(
            "new MissionMultiplayerScoreboardServerBridge(gameType)",
            helperScoreboardIndex,
            StringComparison.Ordinal);
        Assert(
            helperInsertIndex >= 0 &&
            helperScoreboardIndex > helperInsertIndex &&
            helperBridgeIndex > helperScoreboardIndex &&
            helperSource.Contains(
                "behavior is MissionMultiplayerGameModeBaseClient",
                StringComparison.Ordinal) &&
            helperSource.Contains(
                "AssertServerScoreboardGameModeDependency",
                StringComparison.Ordinal),
            "The shared helper must insert one bridge before the scoreboard and assert the resulting invariant.");
        Assert(
            coopBattleSource.Contains(
                "ensureServerScoreboardDependency: true",
                StringComparison.Ordinal) &&
            coopBattleSource.Contains(
                "ensureServerScoreboardDependency: false",
                StringComparison.Ordinal) &&
            coopBattleSource.Contains(
                "MissionBehaviorHelpers.EnsureServerScoreboardGameModeDependency",
                StringComparison.Ordinal),
            "Direct CoopBattle must enforce the dependency while reusable hideout construction remains available for its existing bridge.");
        Assert(
            tdmCloneSource.Contains(
                "MissionBehaviorHelpers.EnsureServerScoreboardGameModeDependency",
                StringComparison.Ordinal) &&
            tdmCloneSource.Contains(
                "MultiplayerGameType.TeamDeathmatch",
                StringComparison.Ordinal),
            "The full TdmClone server stack must enforce the same scoreboard dependency.");
        Assert(
            hideoutDaySource.Contains(
                "list.Insert(0, new MissionMultiplayerCoopBattleClient());",
                StringComparison.Ordinal) &&
            hideoutNightSource.Contains(
                "list.Insert(0, new MissionMultiplayerCoopBattleClient());",
                StringComparison.Ordinal) &&
            siegeSource.Contains(
                "new MissionMultiplayerCoopSiegeAssaultWithDeploymentClient()",
                StringComparison.Ordinal),
            "Already-safe hideout and siege stacks must retain their established game-mode client dependencies.");
        Assert(
            suppressionPatchSource.Contains(
                "private static void MissionScoreboardComponent_AfterStart_Prefix",
                StringComparison.Ordinal),
            "The scoreboard observation patch must remain non-suppressing; the engine lifecycle must execute normally.");
    }

    private static void ValidateExactReliefUniqueSettlementResolution()
    {
        ExactReliefSettlementResolution resolution =
            ExactReliefSettlementResolutionPolicy.Resolve(
                "SiegeOutside",
                new[] { Party("relief_army") },
                new[] { Party("host_besieger") },
                new[]
                {
                    Siege(
                        "castle_a",
                        isActive: true,
                        Party("host_besieger"))
                });

        Assert(
            resolution.Status == ExactReliefSettlementResolutionStatus.Resolved &&
            resolution.SettlementId == "castle_a" &&
            resolution.MatchingCandidateCount == 1,
            "One active siege explained by exactly one battle side must resolve its settlement.");
        Assert(
            resolution.BesiegerBattleSide == ExactReliefBesiegerBattleSide.Defender,
            "The resolver must report the live defender as the besieger side without remapping it.");
    }

    private static void ValidateExactReliefResolutionIsSideOrderIndependent()
    {
        ExactReliefSiegeCandidateDescriptor candidate = Siege(
            "castle_a",
            isActive: true,
            Party("host_besieger"));
        ExactReliefSettlementResolution original =
            ExactReliefSettlementResolutionPolicy.Resolve(
                "SiegeOutside",
                new[] { Party("relief_army") },
                new[] { Party("host_besieger") },
                new[] { candidate });
        ExactReliefSettlementResolution swapped =
            ExactReliefSettlementResolutionPolicy.Resolve(
                "SiegeOutside",
                new[] { Party("host_besieger") },
                new[] { Party("relief_army") },
                new[] { candidate });

        Assert(
            original.Status == ExactReliefSettlementResolutionStatus.Resolved &&
            swapped.Status == ExactReliefSettlementResolutionStatus.Resolved &&
            original.SettlementId == swapped.SettlementId,
            "Swapping attacker and defender inputs must not change the resolved relief settlement.");
        Assert(
            original.BesiegerBattleSide == ExactReliefBesiegerBattleSide.Defender &&
            swapped.BesiegerBattleSide == ExactReliefBesiegerBattleSide.Attacker,
            "Swapping inputs may change the reported live side but must not invent campaign roles.");
    }

    private static void ValidateExactReliefAttachedPartyMatchesArmyLeader()
    {
        ExactReliefSettlementResolution resolution =
            ExactReliefSettlementResolutionPolicy.Resolve(
                "SiegeOutside",
                new[] { Party("relief_army") },
                new[] { Party("host_attached_party", "host_army_leader") },
                new[]
                {
                    Siege(
                        "castle_attached",
                        isActive: true,
                        Party("host_army_leader", "host_army_leader"))
                });

        Assert(
            resolution.Status == ExactReliefSettlementResolutionStatus.Resolved &&
            resolution.SettlementId == "castle_attached",
            "An attached battle party must match the besieger army through its leader party.");
    }

    private static void ValidateExactReliefRejectsUnrelatedActiveSiege()
    {
        ExactReliefSettlementResolution resolution =
            ExactReliefSettlementResolutionPolicy.Resolve(
                "SiegeOutside",
                new[] { Party("field_attacker") },
                new[] { Party("field_defender") },
                new[]
                {
                    Siege(
                        "nearby_castle",
                        isActive: true,
                        Party("unrelated_besieger"))
                });

        Assert(
            resolution.Status == ExactReliefSettlementResolutionStatus.NoMatch,
            "An active nearby siege must not match when neither live battle side belongs to it.");
    }

    private static void ValidateExactReliefRejectsOtherBattleTypes()
    {
        ExactReliefSiegeCandidateDescriptor candidate = Siege(
            "castle_a",
            isActive: true,
            Party("host_besieger"));
        foreach (string battleType in new[] { "FieldBattle", "Siege", "SallyOut" })
        {
            ExactReliefSettlementResolution resolution =
                ExactReliefSettlementResolutionPolicy.Resolve(
                    battleType,
                    new[] { Party("relief_army") },
                    new[] { Party("host_besieger") },
                    new[] { candidate });
            Assert(
                resolution.Status == ExactReliefSettlementResolutionStatus.NoMatch,
                battleType + " must never be reclassified as an exact SiegeOutside relief battle.");
        }
    }

    private static void ValidateExactReliefRejectsCompletedSiege()
    {
        ExactReliefSettlementResolution resolution =
            ExactReliefSettlementResolutionPolicy.Resolve(
                "SiegeOutside",
                new[] { Party("relief_army") },
                new[] { Party("host_besieger") },
                new[]
                {
                    Siege(
                        "completed_castle",
                        isActive: false,
                        Party("host_besieger"))
                });

        Assert(
            resolution.Status == ExactReliefSettlementResolutionStatus.NoMatch,
            "A completed or cancelled siege event must never resolve a relief settlement.");
    }

    private static void ValidateExactReliefRejectsZeroAndAmbiguousCandidates()
    {
        ExactReliefSettlementResolution zero =
            ExactReliefSettlementResolutionPolicy.Resolve(
                "SiegeOutside",
                new[] { Party("relief_army") },
                new[] { Party("host_besieger") },
                Array.Empty<ExactReliefSiegeCandidateDescriptor>());
        Assert(
            zero.Status == ExactReliefSettlementResolutionStatus.NoMatch &&
            zero.MatchingCandidateCount == 0,
            "Zero matching active sieges must fail without a proximity guess.");

        ExactReliefSettlementResolution missingOpponent =
            ExactReliefSettlementResolutionPolicy.Resolve(
                "SiegeOutside",
                Array.Empty<ExactReliefPartyDescriptor>(),
                new[] { Party("host_besieger") },
                new[]
                {
                    Siege("castle_a", true, Party("host_besieger"))
                });
        Assert(
            missingOpponent.Status == ExactReliefSettlementResolutionStatus.NoMatch,
            "A siege side without a proven opposing battle side must fail closed.");

        ExactReliefSettlementResolution ambiguous =
            ExactReliefSettlementResolutionPolicy.Resolve(
                "SiegeOutside",
                new[] { Party("relief_army") },
                new[] { Party("host_besieger") },
                new[]
                {
                    Siege("castle_a", true, Party("host_besieger")),
                    Siege("castle_b", true, Party("host_besieger"))
                });
        Assert(
            ambiguous.Status == ExactReliefSettlementResolutionStatus.Ambiguous &&
            ambiguous.MatchingCandidateCount == 2 &&
            string.IsNullOrEmpty(ambiguous.SettlementId),
            "Two equally valid active sieges must be rejected as ambiguous.");
    }

    private static void ValidateExactReliefRejectsBothSidesInSameBesiegerArmy()
    {
        ExactReliefSettlementResolution resolution =
            ExactReliefSettlementResolutionPolicy.Resolve(
                "SiegeOutside",
                new[] { Party("army_party_a", "shared_army_leader") },
                new[] { Party("army_party_b", "shared_army_leader") },
                new[]
                {
                    Siege(
                        "castle_a",
                        true,
                        Party("shared_army_leader", "shared_army_leader"))
                });

        Assert(
            resolution.Status == ExactReliefSettlementResolutionStatus.NoMatch,
            "A candidate explained by both battle sides must be rejected instead of guessing a besieger side.");
    }

    private static void ValidateExactReliefResolutionIsIdempotentAndNonMutating()
    {
        var attacker = new List<ExactReliefPartyDescriptor>
        {
            Party("relief_army")
        };
        var defender = new List<ExactReliefPartyDescriptor>
        {
            Party("host_attached", "host_leader")
        };
        var candidates = new List<ExactReliefSiegeCandidateDescriptor>
        {
            Siege("castle_a", true, Party("host_leader", "host_leader"))
        };

        ExactReliefSettlementResolution first =
            ExactReliefSettlementResolutionPolicy.Resolve(
                "SiegeOutside",
                attacker,
                defender,
                candidates);
        ExactReliefSettlementResolution second =
            ExactReliefSettlementResolutionPolicy.Resolve(
                "SiegeOutside",
                attacker,
                defender,
                candidates);

        Assert(
            first.Status == second.Status &&
            first.SettlementId == second.SettlementId &&
            first.BesiegerBattleSide == second.BesiegerBattleSide,
            "Repeated resolution over the same campaign state must be deterministic and idempotent.");
        Assert(
            attacker.Count == 1 &&
            defender.Count == 1 &&
            candidates.Count == 1 &&
            defender[0].PartyId == "host_attached" &&
            candidates[0].SettlementId == "castle_a",
            "Settlement resolution must not mutate the supplied battle or siege descriptors.");
    }

    private static void ValidateExactReliefSnapshotAndServerSourceFlow()
    {
        string repositoryRoot = FindRepositoryRoot();
        string detectorSource = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "Campaign",
            "BattleDetector.cs"));
        string adapterSource = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "Campaign",
            "Relief",
            "ExactReliefCampaignBattleAdapter.cs"));
        string scenarioSource = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "Infrastructure",
            "Relief",
            "ExactReliefScenarioContract.cs"));
        string dedicatedSource = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "DedicatedHelper",
            "DedicatedServerCommands.cs"));

        Assert(
            CountOccurrences(
                detectorSource,
                "Settlement encounterSettlement = ResolveEncounterSettlementSafe(battle);") == 3,
            "Mission validation, scenario context, and scene selection must use one relief settlement resolver.");
        Assert(
            detectorSource.Contains(
                "CampaignBattleType = battle?.EventType.ToString()",
                StringComparison.Ordinal) &&
            detectorSource.Contains(
                "SettlementId = encounterSettlement?.StringId ?? string.Empty",
                StringComparison.Ordinal) &&
            detectorSource.Contains(
                "message.Snapshot.ScenarioContext = scenarioContext?.Clone();",
                StringComparison.Ordinal),
            "The resolved SiegeOutside identity and settlement id must reach the battle snapshot.");
        Assert(
            detectorSource.Contains(
                "TryGetPropertyValue(battle, \"AttackerSide\")",
                StringComparison.Ordinal) &&
            detectorSource.Contains(
                "TryGetPropertyValue(battle, \"DefenderSide\")",
                StringComparison.Ordinal),
            "Snapshot construction must preserve Bannerlord's live attacker and defender sides.");
        Assert(
            adapterSource.Contains(
                "ExactReliefSettlementResolutionPolicy.Resolve",
                StringComparison.Ordinal) &&
            adapterSource.Contains(
                "mobileParty.Army?.LeaderParty",
                StringComparison.Ordinal) &&
            adapterSource.Contains(
                "mobileParty.AttachedTo",
                StringComparison.Ordinal) &&
            !adapterSource.Contains("FindNearest", StringComparison.Ordinal),
            "The campaign adapter must use active siege and army membership without a nearest-settlement guess.");
        Assert(
            scenarioSource.Contains(
                "public const string CampaignBattleType = \"SiegeOutside\";",
                StringComparison.Ordinal) &&
            scenarioSource.Contains(
                "!scenarioContext.IsSiegeBattle",
                StringComparison.Ordinal),
            "Exact relief must retain the SiegeOutside campaign identity in the field-battle mission shell.");
        Assert(
            dedicatedSource.Contains(
                "string requestedGameType = snapshot.MultiplayerGameType;",
                StringComparison.Ordinal) &&
            dedicatedSource.Contains(
                "? CoopGameModeIds.OfficialBattle",
                StringComparison.Ordinal),
            "The dedicated helper must continue consuming the snapshot and selecting the official Battle game type.");
    }

    private static ExactReliefPartyDescriptor Party(
        string partyId,
        string armyLeaderPartyId = null)
    {
        return new ExactReliefPartyDescriptor(
            partyId,
            armyLeaderPartyId ?? partyId);
    }

    private static ExactReliefSiegeCandidateDescriptor Siege(
        string settlementId,
        bool isActive,
        params ExactReliefPartyDescriptor[] besiegerParties)
    {
        return new ExactReliefSiegeCandidateDescriptor(
            settlementId,
            isActive,
            besiegerParties);
    }

    private static int CountOccurrences(string source, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = source.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    private static void ValidateMissingItemCatalogExcludesLoadedItems()
    {
        XmlDocument source = LoadXml(
            "<Items>" +
            "<CraftedItem id='cs_mirror_imperial_throwing_spear_1_t4_11307d28' />" +
            "<Item id='already_loaded_armor' />" +
            "<Item id='missing_campaign_armor' />" +
            "</Items>");
        var loadedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "cs_mirror_imperial_throwing_spear_1_t4_11307d28",
            "already_loaded_armor"
        };

        ExactCampaignItemCatalogSelection selection =
            ExactCampaignItemCatalogLoadPolicy.SelectMissingItems(
                source,
                itemId => loadedIds.Contains(itemId));

        Assert(selection.CandidateCount == 3 && selection.SelectedCount == 1,
            "The missing-item catalog must retain only items absent from MBObjectManager.");
        Assert(selection.SkippedExistingCount == 2,
            "The missing-item catalog must exclude an already loaded crafted Pilum and ordinary item.");
        Assert(selection.Document.DocumentElement?.FirstChild?.Attributes?["id"]?.Value == "missing_campaign_armor",
            "The missing-item catalog must preserve the exact missing item node.");
    }

    private static void ValidateMissingItemCatalogLoadsEachMissingIdOnce()
    {
        XmlDocument source = LoadXml(
            "<Items>" +
            "<Item id='missing_weapon' />" +
            "<CraftedItem id='missing_weapon' />" +
            "<CraftedItem id='missing_crafted_weapon' />" +
            "</Items>");

        ExactCampaignItemCatalogSelection selection =
            ExactCampaignItemCatalogLoadPolicy.SelectMissingItems(source, itemId => false);

        Assert(selection.CandidateCount == 3 && selection.SelectedCount == 2,
            "The missing-item catalog must load every distinct missing id exactly once.");
        Assert(selection.SkippedDuplicateCount == 1,
            "The missing-item catalog must reject repeated ids before deserialization.");
    }

    private static void ValidateMissingItemCatalogRejectsInvalidNodes()
    {
        XmlDocument source = LoadXml(
            "<Items>" +
            "<!-- ignored -->" +
            "<EquipmentRoster id='not_an_item' />" +
            "<Item />" +
            "<CraftedItem id='  ' />" +
            "<Item id='valid_item' />" +
            "</Items>");

        ExactCampaignItemCatalogSelection selection =
            ExactCampaignItemCatalogLoadPolicy.SelectMissingItems(source, itemId => false);

        Assert(selection.CandidateCount == 3 && selection.SelectedCount == 1,
            "The missing-item catalog must ignore non-item XML and reject item nodes without a valid id.");
        Assert(selection.SkippedInvalidCount == 2,
            "The missing-item catalog must report invalid item nodes without attempting deserialization.");
    }

    private static void ValidateMissingItemCatalogPreservesMultiplayerStoryBannerParity()
    {
        const string firstSharedItems =
            "<Items><Item id='already_loaded' /><Item id='stock_before' />";
        const string storyBannerItems =
            "<Item id='dragon_banner' /><Item id='dragon_banner_center' />" +
            "<Item id='dragon_banner_dragonhead' /><Item id='dragon_banner_handle' />";
        const string lastSharedItems =
            "<Item id='cs_mirror_dragon_banner_a60398b5' />" +
            "<Item id='cs_mirror_dragon_banner_center_a116ad33' />" +
            "<Item id='cs_mirror_dragon_banner_dragonhead_57179aef' />" +
            "<Item id='cs_mirror_dragon_banner_handle_8d58eae8' />" +
            "<Item id='dragon_banner_test_item' /><CraftedItem id='crafted_after' /></Items>";

        XmlDocument hostItems = LoadXml(firstSharedItems + storyBannerItems + lastSharedItems);
        XmlDocument dedicatedItems = LoadXml(firstSharedItems + lastSharedItems);
        string originalHostXml = hostItems.OuterXml;
        bool IsAlreadyLoaded(string itemId) => itemId == "already_loaded";

        ExactCampaignItemCatalogSelection host = ExactCampaignItemCatalogLoadPolicy.SelectMissingItems(
            hostItems, IsAlreadyLoaded, excludeCampaignStoryBannerItems: true);
        ExactCampaignItemCatalogSelection dedicated = ExactCampaignItemCatalogLoadPolicy.SelectMissingItems(
            dedicatedItems, IsAlreadyLoaded, excludeCampaignStoryBannerItems: true);

        Assert(host.SkippedCampaignStoryBannerCount == 4 && dedicated.SkippedCampaignStoryBannerCount == 0,
            "The multiplayer catalogs must skip exactly the four StoryMode originals on the host.");
        Assert(host.SelectedCount == 7 && host.SkippedExistingCount == 1 &&
               host.Document.OuterXml == dedicated.Document.OuterXml,
            "Both multiplayer roles must retain the same ordered missing items, including the banner mirrors.");

        ExactCampaignItemCatalogSelection campaign = ExactCampaignItemCatalogLoadPolicy.SelectMissingItems(
            hostItems, IsAlreadyLoaded);
        Assert(campaign.SkippedCampaignStoryBannerCount == 0 && campaign.SelectedCount == 11 &&
               hostItems.OuterXml == originalHostXml,
            "The campaign selection and source XML must retain all four StoryMode originals.");
    }

    private static void ValidateItemNetworkIdentityDigest()
    {
        var stock = new KeyValuePair<uint, string>(25, "stock_item");
        var crafted = new KeyValuePair<uint, string>(29, "cs_crafted_item");
        var shifted = new KeyValuePair<uint, string>(33, "cs_crafted_item");
        var differentItem = new KeyValuePair<uint, string>(29, "dragon_banner");

        Assert(ExactCampaignItemCatalogLoadPolicy.TryComputeNetworkIdentityDigest(
                   new[] { stock, crafted }, out string digest) &&
               digest?.Length == 64 &&
               ExactCampaignItemCatalogLoadPolicy.TryComputeNetworkIdentityDigest(
                   new[] { crafted, stock }, out string permutedDigest) &&
               digest == permutedDigest,
            "The same native item map must produce the same digest regardless of enumeration order.");
        Assert(ExactCampaignItemCatalogLoadPolicy.TryComputeNetworkIdentityDigest(
                   new[] { stock, shifted }, out string shiftedDigest) && shiftedDigest != digest &&
               ExactCampaignItemCatalogLoadPolicy.TryComputeNetworkIdentityDigest(
                   new[] { stock, differentItem }, out string differentItemDigest) && differentItemDigest != digest,
            "An item ID offset or a different item at the same ID must change the native map digest.");
        Assert(!ExactCampaignItemCatalogLoadPolicy.TryComputeNetworkIdentityDigest(
                   new[] { crafted, differentItem }, out _) &&
               !ExactCampaignItemCatalogLoadPolicy.TryComputeNetworkIdentityDigest(
                   new[] { crafted, shifted }, out _),
            "The native item map must reject duplicate numeric IDs and duplicate names.");
        Assert(!ExactCampaignItemCatalogLoadPolicy.TryComputeNetworkIdentityDigest(
                   Array.Empty<KeyValuePair<uint, string>>(), out _) &&
               !ExactCampaignItemCatalogLoadPolicy.TryComputeNetworkIdentityDigest(
                   new[] { new KeyValuePair<uint, string>(0, "stock_item") }, out _) &&
               !ExactCampaignItemCatalogLoadPolicy.TryComputeNetworkIdentityDigest(
                   new[] { new KeyValuePair<uint, string>(25, "") }, out _),
            "The native item map must contain nonzero IDs and nonempty names.");
    }

    private static XmlDocument LoadXml(string xml)
    {
        var document = new XmlDocument();
        document.LoadXml(xml);
        return document;
    }

    private static void ValidateStandaloneCampaignSkipsCraftedMirrorMaterialization()
    {
        ExactCampaignCraftingRuntimeDecision decision =
            ExactCampaignCraftingRuntimeSafetyContract.Evaluate(
                isCampaignRuntime: true,
                isNetworkSessionActive: false,
                isPreloadedCatalogReady: false);

        Assert(decision == ExactCampaignCraftingRuntimeDecision.SkipStandaloneCampaign,
            "A standalone campaign host must publish snapshots without materializing multiplayer crafted mirrors.");
    }

    private static void ValidateNetworkRuntimeUsesOnlyReadyPreloadedCraftingCatalog()
    {
        ExactCampaignCraftingRuntimeDecision decision =
            ExactCampaignCraftingRuntimeSafetyContract.Evaluate(
                isCampaignRuntime: false,
                isNetworkSessionActive: true,
                isPreloadedCatalogReady: true);

        Assert(decision == ExactCampaignCraftingRuntimeDecision.UsePreloadedCatalog,
            "A network battle may materialize crafted mirrors only from the catalog loaded before the mission.");
    }

    private static void ValidateUnavailableCraftingCatalogIsRejected()
    {
        ExactCampaignCraftingRuntimeDecision decision =
            ExactCampaignCraftingRuntimeSafetyContract.Evaluate(
                isCampaignRuntime: false,
                isNetworkSessionActive: true,
                isPreloadedCatalogReady: false);

        Assert(decision == ExactCampaignCraftingRuntimeDecision.RejectUnavailableCatalog,
            "An incomplete network crafting catalog must be rejected instead of being reloaded at runtime.");
    }

    private static void ValidateCraftingPieceCanonicalityContract()
    {
        Assert(ExactCampaignCraftingRuntimeSafetyContract.IsCanonicalCraftingPiece(
                belongsToTemplate: true,
                resolvesToSameObject: true,
                isReady: true,
                isValid: true),
            "A ready registered template piece must pass canonical validation.");
        Assert(!ExactCampaignCraftingRuntimeSafetyContract.IsCanonicalCraftingPiece(
                belongsToTemplate: true,
                resolvesToSameObject: false,
                isReady: true,
                isValid: true),
            "A duplicate piece instance with the same id must not enter crafted weapon generation.");
        Assert(!ExactCampaignCraftingRuntimeSafetyContract.IsCanonicalCraftingPiece(
                belongsToTemplate: true,
                resolvesToSameObject: true,
                isReady: false,
                isValid: true),
            "An unready crafting piece must not enter crafted weapon generation.");
    }

    private static void ValidateCampaignSmithyCraftingPieceSelectionContract()
    {
        Assert(ExactCampaignCraftingRuntimeSafetyContract.ShouldAllowCampaignSmithyPieceSelection(
                isCampaignSmithy: true,
                belongsToTemplate: true,
                resolvesToSameObject: true,
                isReady: true,
                isValid: true),
            "A ready canonical campaign smithy piece must remain selectable.");
        Assert(!ExactCampaignCraftingRuntimeSafetyContract.ShouldAllowCampaignSmithyPieceSelection(
                isCampaignSmithy: true,
                belongsToTemplate: true,
                resolvesToSameObject: true,
                isReady: false,
                isValid: false),
            "An unmaterialized multiplayer campaign smithy placeholder must be rejected.");
        Assert(!ExactCampaignCraftingRuntimeSafetyContract.ShouldAllowCampaignSmithyPieceSelection(
                isCampaignSmithy: true,
                belongsToTemplate: true,
                resolvesToSameObject: false,
                isReady: true,
                isValid: true),
            "A duplicate campaign smithy piece instance must be rejected.");
        Assert(!ExactCampaignCraftingRuntimeSafetyContract.ShouldAllowCampaignSmithyPieceSelection(
                isCampaignSmithy: true,
                belongsToTemplate: false,
                resolvesToSameObject: true,
                isReady: true,
                isValid: true),
            "A piece outside the active campaign smithy template must be rejected.");
        Assert(ExactCampaignCraftingRuntimeSafetyContract.ShouldAllowCampaignSmithyPieceSelection(
                isCampaignSmithy: false,
                belongsToTemplate: false,
                resolvesToSameObject: false,
                isReady: false,
                isValid: false),
            "The campaign smithy guard must not intercept non-campaign crafting flows.");
    }

    private static void ValidateRejectedCraftedMirrorIsNotRetried()
    {
        Assert(!ExactCampaignCraftingRuntimeSafetyContract.ShouldRetryRejectedCraftedMirror(wasRejected: true),
            "A rejected crafted mirror key must not repeatedly mutate native-sensitive state.");
        Assert(ExactCampaignCraftingRuntimeSafetyContract.ShouldRetryRejectedCraftedMirror(wasRejected: false),
            "A new crafted mirror key must receive one validation attempt.");
    }

    private static void ValidateCraftedMirrorFailureUsesSafeWeaponSlotFallback()
    {
        Assert(ExactCampaignCraftingRuntimeSafetyContract.ShouldUseSafeWeaponSlotFallback(craftedMirrorResolved: false),
            "An unresolved crafted mirror must degrade to an empty safe weapon slot.");
        Assert(!ExactCampaignCraftingRuntimeSafetyContract.ShouldUseSafeWeaponSlotFallback(craftedMirrorResolved: true),
            "A valid crafted mirror must remain equipped.");
    }

    private static void ValidateBundledBannerlord148CraftingCatalog()
    {
        string repositoryRoot = FindRepositoryRoot();
        string catalogPath = Path.Combine(
            repositoryRoot,
            "Module",
            "CoopSpectator",
            "ModuleData",
            "coopspectator_crafting_pieces.xml");
        var catalogDocument = new XmlDocument();
        catalogDocument.Load(catalogPath);
        string[] pieceIds = catalogDocument
            .SelectNodes("/CraftingPieces/CraftingPiece")
            .Cast<XmlElement>()
            .Select(piece => piece.GetAttribute("id"))
            .ToArray();

        Assert(pieceIds.Length == 805,
            "The bundled Bannerlord 1.4.8 campaign crafting catalog must contain all 805 pieces.");
        Assert(pieceIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 805,
            "The bundled campaign crafting catalog must not contain duplicate piece ids.");

        foreach (string subModuleRelativePath in new[]
                 {
                     Path.Combine("Module", "CoopSpectator", "SubModule.xml"),
                     Path.Combine("Module", "CoopSpectatorDedicated", "SubModule.xml")
                 })
        {
            var subModuleDocument = new XmlDocument();
            subModuleDocument.Load(Path.Combine(repositoryRoot, subModuleRelativePath));
            XmlNode craftingPiecesNode = subModuleDocument.SelectSingleNode(
                "/Module/Xmls/XmlNode[XmlName/@path='coopspectator_crafting_pieces']");
            Assert(craftingPiecesNode != null,
                "Each module must declare the bundled crafting piece catalog.");
            Assert(craftingPiecesNode.SelectSingleNode(
                       "IncludedGameTypes/GameType[@value='MultiplayerGame']") != null,
                "The bundled campaign crafting pieces must be loaded only by MultiplayerGame.");
        }
    }

    private static void ValidateRuntimeCraftingRegistryDoesNotMutateGlobalCatalogs()
    {
        string repositoryRoot = FindRepositoryRoot();
        string source = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "Infrastructure",
            "ExactCampaignRuntimeItemRegistry.cs"));

        Assert(!source.Contains("LoadSupportXmlDocument", StringComparison.Ordinal),
            "The runtime crafting registry must never bulk-load support XML catalogs.");
        Assert(!source.Contains("TryUnregisterNonReadyObjects", StringComparison.Ordinal),
            "The runtime crafting registry must never globally unregister non-ready objects.");
        Assert(!source.Contains("\"_availablePieces\"", StringComparison.Ordinal),
            "The runtime crafting registry must never rewrite WeaponDescription private piece lists.");
    }

    internal static string FindRepositoryRoot()
    {
        string configuredRoot = Environment.GetEnvironmentVariable("COOPSPECTATOR_REPOSITORY_ROOT");
        if (!string.IsNullOrWhiteSpace(configuredRoot))
        {
            string resolvedRoot = Path.GetFullPath(configuredRoot);
            if (File.Exists(Path.Combine(resolvedRoot, "CoopSpectator.csproj")))
                return resolvedRoot;
            throw new InvalidOperationException("COOPSPECTATOR_REPOSITORY_ROOT does not identify this repository.");
        }

        DirectoryInfo directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CoopSpectator.csproj")))
            directory = directory.Parent;

        if (directory == null)
            throw new InvalidOperationException("Could not locate the repository root for source contract checks.");

        return directory.FullName;
    }

    private static void ValidateCompleteApplication()
    {
        CoopMaterializedAgentEntrySnapshotApplyResult result =
            CoopMaterializedAgentEntrySnapshotContract.Evaluate(
                expectedEntryCount: 3,
                transportedMappingCount: 3,
                appliedMappingCount: 3);

        Assert(result.AppliedSuccessfully,
            "A snapshot must succeed when every expected mapping is transported and applied.");
        Assert(result.AppliedMappingCount == 3,
            "The result must retain the number of actually applied mappings.");
    }

    private static void ValidatePartialRejection()
    {
        CoopMaterializedAgentEntrySnapshotApplyResult result =
            CoopMaterializedAgentEntrySnapshotContract.Evaluate(
                expectedEntryCount: 3,
                transportedMappingCount: 3,
                appliedMappingCount: 2);

        Assert(!result.AppliedSuccessfully,
            "A snapshot must fail when the current agent lifecycle rejects any mapping.");
        Assert(result.TransportedMappingCount == 3 && result.AppliedMappingCount == 2,
            "A partial result must distinguish transport completeness from application completeness.");
    }

    private static void ValidateEntryCountMismatch()
    {
        CoopMaterializedAgentEntrySnapshotApplyResult result =
            CoopMaterializedAgentEntrySnapshotContract.Evaluate(
                expectedEntryCount: 3,
                transportedMappingCount: 2,
                appliedMappingCount: 2);

        Assert(!result.AppliedSuccessfully,
            "A snapshot must fail when its parsed mapping count differs from the authoritative entry count.");
    }

    private static void ValidateSuccessfulRetry()
    {
        CoopMaterializedAgentEntrySnapshotApplyResult firstAttempt =
            CoopMaterializedAgentEntrySnapshotContract.Evaluate(
                expectedEntryCount: 3,
                transportedMappingCount: 3,
                appliedMappingCount: 2);
        CoopMaterializedAgentEntrySnapshotApplyResult retryAttempt =
            CoopMaterializedAgentEntrySnapshotContract.Evaluate(
                expectedEntryCount: 3,
                transportedMappingCount: 3,
                appliedMappingCount: 3);

        Assert(!firstAttempt.AppliedSuccessfully && retryAttempt.AppliedSuccessfully,
            "A later retry must succeed after all agent lifecycles stabilize and accept their mappings.");
    }

    private static void ValidateInitialBarrierRejectsPartialApplication()
    {
        CoopMaterializedAgentEntrySnapshotApplyResult result =
            CoopMaterializedAgentEntrySnapshotContract.Evaluate(
                expectedEntryCount: 177,
                transportedMappingCount: 177,
                appliedMappingCount: 166);

        Assert(!CoopMaterializedAgentEntrySnapshotContract.ShouldAcknowledgeSuccess(
                payloadMatched: true,
                phase: CoopMaterializedAgentEntrySnapshotAcknowledgementPhase.InitialBarrier,
                applyResult: result),
            "The initial materialization barrier must reject a partially applied snapshot.");
    }

    private static void ValidateActiveBattleAcknowledgesStaleLifecycleRejection()
    {
        CoopMaterializedAgentEntrySnapshotApplyResult result =
            CoopMaterializedAgentEntrySnapshotContract.Evaluate(
                expectedEntryCount: 177,
                transportedMappingCount: 177,
                appliedMappingCount: 166);

        Assert(CoopMaterializedAgentEntrySnapshotContract.ShouldAcknowledgeSuccess(
                payloadMatched: true,
                phase: CoopMaterializedAgentEntrySnapshotAcknowledgementPhase.BattleActive,
                applyResult: result),
            "An active battle must acknowledge a complete snapshot after stale lifecycle mappings are rejected.");
    }

    private static void ValidateActiveBattleRejectsTransportCountMismatch()
    {
        CoopMaterializedAgentEntrySnapshotApplyResult result =
            CoopMaterializedAgentEntrySnapshotContract.Evaluate(
                expectedEntryCount: 177,
                transportedMappingCount: 176,
                appliedMappingCount: 176);

        Assert(!CoopMaterializedAgentEntrySnapshotContract.ShouldAcknowledgeSuccess(
                payloadMatched: true,
                phase: CoopMaterializedAgentEntrySnapshotAcknowledgementPhase.BattleActive,
                applyResult: result),
            "An active battle must reject a snapshot whose transported mapping count is incomplete.");
    }

    private static void ValidateBattleEndedRejectsPartialApplication()
    {
        CoopMaterializedAgentEntrySnapshotApplyResult result =
            CoopMaterializedAgentEntrySnapshotContract.Evaluate(
                expectedEntryCount: 177,
                transportedMappingCount: 177,
                appliedMappingCount: 166);

        Assert(!CoopMaterializedAgentEntrySnapshotContract.ShouldAcknowledgeSuccess(
                payloadMatched: true,
                phase: CoopMaterializedAgentEntrySnapshotAcknowledgementPhase.BattleEnded,
                applyResult: result),
            "A completed battle must not acknowledge a late partially applied snapshot.");
    }

    private static void ValidateRetryWaitsForDelay()
    {
        DateTime completedUtc = new DateTime(2026, 8, 14, 12, 0, 0, DateTimeKind.Utc);

        Assert(!CoopMaterializedAgentEntrySnapshotContract.IsRetryDue(
                completedUtc,
                completedUtc.AddSeconds(2.999),
                TimeSpan.FromSeconds(3)),
            "A rejected snapshot must not bypass its retry delay.");
    }

    private static void ValidateRetryRunsAfterDelay()
    {
        DateTime completedUtc = new DateTime(2026, 8, 14, 12, 0, 0, DateTimeKind.Utc);

        Assert(CoopMaterializedAgentEntrySnapshotContract.IsRetryDue(
                completedUtc,
                completedUtc.AddSeconds(3),
                TimeSpan.FromSeconds(3)),
            "A rejected snapshot must become retryable when its retry delay expires.");
    }

    private static void ValidateSupersededTransmissionIsReplaced()
    {
        Assert(!CoopMaterializedAgentEntrySnapshotContract.IsUnacknowledgedTransmissionSuperseded(
                "345=attacker-guard",
                "345=attacker-guard"),
            "An unacknowledged snapshot that still matches the roster must be repeated, not replaced.");
        Assert(CoopMaterializedAgentEntrySnapshotContract.IsUnacknowledgedTransmissionSuperseded(
                "345=attacker-guard",
                "345=defender-pikeman"),
            "An unacknowledged snapshot must be replaced once a reused agent index changes the roster.");
        Assert(!CoopMaterializedAgentEntrySnapshotContract.IsUnacknowledgedTransmissionSuperseded(
                "345=attacker-guard",
                string.Empty),
            "A missing current roster must not discard the transmission that is waiting for acknowledgement.");
    }

    private static void ValidateNavalCombatPenaltyShare()
    {
        Assert(CoopNavalCombatPenalty.RemainingShare(isHero: false, isMariner: false, marinerSkill: 250) == 1f,
            "A troop that is not a mariner takes the full naval penalty whatever its skill value.");
        Assert(CoopNavalCombatPenalty.RemainingShare(isHero: false, isMariner: true, marinerSkill: 0) == 0f,
            "A mariner troop takes no naval penalty.");
        Assert(CoopNavalCombatPenalty.RemainingShare(isHero: true, isMariner: false, marinerSkill: 0) == 1f,
            "A hero without the Mariner skill takes the full naval penalty.");
        Assert(Math.Abs(CoopNavalCombatPenalty.RemainingShare(isHero: true, isMariner: false, marinerSkill: 100) - 0.5f) < 0.0001f,
            "A hero negates half a percent of the naval penalty per Mariner level.");
        Assert(CoopNavalCombatPenalty.RemainingShare(isHero: true, isMariner: false, marinerSkill: 200) == 0f &&
               CoopNavalCombatPenalty.RemainingShare(isHero: true, isMariner: false, marinerSkill: 330) == 0f,
            "The naval penalty never turns into a bonus above Mariner 200.");
        Assert(CoopNavalCombatPenalty.RemainingShare(isHero: true, isMariner: true, marinerSkill: 40) > 0.79f,
            "A hero is judged by the Mariner skill, not by the troop mariner flag.");
    }

    // Amounts and rules of NavalDLC 1.5.7 / TaleWorlds.CampaignSystem.Naval.DefaultFigureheads.
    private static void ValidateNavalCrewEffects()
    {
        Assert(Math.Abs(CoopNavalCrewEffects.WeaponInaccuracy("hawk", 1f) - 0.85f) < 0.0001f &&
               CoopNavalCrewEffects.WeaponInaccuracy("lion", 1f) == 1f,
            "Hawk lowers the crew ranged inaccuracy by 15 percent and no other figurehead changes it.");
        Assert(Math.Abs(CoopNavalCrewEffects.Armor("boar", 50f) - 55f) < 0.0001f && CoopNavalCrewEffects.Armor(string.Empty, 50f) == 50f,
            "Boar raises crew armour by 10 percent.");
        Assert(CoopNavalCrewEffects.HitPointBonus("oxen") == 10f && CoopNavalCrewEffects.HitPointBonus("boar") == 0f,
            "Oxen adds 10 crew hit points.");
        Assert(Math.Abs(CoopNavalCrewEffects.ThrowingDamageBonus("raven") - 0.1f) < 0.0001f &&
               Math.Abs(CoopNavalCrewEffects.ArcherArmorPenetration("saber_tooth_tiger") - 0.1f) < 0.0001f,
            "Raven adds 10 percent throwing damage and Saber Tooth Tiger 10 percent archer armour penetration.");
        Assert(Math.Abs(CoopNavalCrewEffects.DamageBonusOnShip("siren", onEnemyShip: true) - 0.1f) < 0.0001f &&
               CoopNavalCrewEffects.DamageBonusOnShip("siren", onEnemyShip: false) == 0f,
            "Siren adds 10 percent damage only to a fighter standing on a ship of the other side.");
        Assert(CoopNavalCrewEffects.InitialMorale("lion", 40f) == 50f &&
               CoopNavalCrewEffects.ShipsConnectedMorale("dragon", 40f) == 35f &&
               Math.Abs(CoopNavalCrewEffects.RammingMorale("ram", 50f) - 60f) < 0.0001f &&
               CoopNavalCrewEffects.RammingMorale("dragon", 50f) == 50f,
            "Lion adds 10 initial morale, Dragon takes 5 from the boarded crew's value and Ram scales the ramming morale value by 20 percent.");
        Assert(CoopNavalCrewEffects.ShieldHitPoints(200, 0.4f) == 280 && CoopNavalCrewEffects.StackAmount(30, 1) == 60 &&
               CoopNavalCrewEffects.StackAmount(3, 0) == 3,
            "Ship shield and ammunition bonuses scale the modified maximum, as the original naval model does.");
        Assert(CoopNavalCrewEffects.BreathHoldDuration(60f, 11f) == 50f && CoopNavalCrewEffects.BreathHoldDuration(60f, 10f) == 60f,
            "Chest armour above 10 shortens breath hold by 10 seconds; the stock Mariner bonus adds nothing.");
        Assert(!CoopNavalCrewEffects.HasLastingStatEffect("siren") && CoopNavalCrewEffects.HasLastingStatEffect("hawk"),
            "Only Hawk and Boar are kept per fighter from the end of deployment.");
        Assert(Math.Abs(CoopNavalCrewEffects.RammingMoraleFactor("ram") - 0.2f) < 0.0001f && CoopNavalCrewEffects.RammingMoraleFactor("lion") == 0f,
            "Ram is a 20 percent factor that adds to Shock and Awe in one ExplainedNumber.");
    }

    private static void ValidateNavalAtmosphereProfiles()
    {
        Assert(CoopNavalAtmosphereProfiles.Pick(12f, "semicloudy_field_battle", false) == "TOD_naval_12_00_SemiCloudy" &&
               CoopNavalAtmosphereProfiles.Pick(11.49f, null, false) == "TOD_naval_12_00_SemiCloudy" &&
               CoopNavalAtmosphereProfiles.Pick(9f, null, false) == CoopNavalAtmosphereProfiles.Pick(15f, null, false) &&
               CoopNavalAtmosphereProfiles.Pick(15f, null, false) == "TOD_naval_11_00_SemiCloudy",
            "The sea sky follows the campaign sun: highest at noon and the same height at equal hours before and after it.");
        Assert(CoopNavalAtmosphereProfiles.Pick(2f, null, false) == "TOD_naval_05_00_sunset" &&
               CoopNavalAtmosphereProfiles.Pick(22f, null, false) == "TOD_naval_05_00_sunset" &&
               CoopNavalAtmosphereProfiles.Pick(22.4f, null, false) == "TOD_naval_03_00_sunset" &&
               CoopNavalAtmosphereProfiles.Pick(23f, null, false) == CoopNavalAtmosphereProfiles.Night &&
               CoopNavalAtmosphereProfiles.Pick(0f, "dense_rainy", true) == CoopNavalAtmosphereProfiles.Night &&
               CoopNavalAtmosphereProfiles.Pick(24.5f, null, false) == CoopNavalAtmosphereProfiles.Night &&
               CoopNavalAtmosphereProfiles.Pick(-1f, null, false) == CoopNavalAtmosphereProfiles.Night,
            "The campaign sun rises at 2 and sets at 22; outside that the sea battle is at night in any weather.");
        Assert(CoopNavalAtmosphereProfiles.Pick(11.49f, "dense_rainy", true) == "TOD_naval_10_00_rain_storm" &&
               CoopNavalAtmosphereProfiles.Pick(12f, "semicloudy_field_battle", true) == "TOD_naval_10_00_rain_storm" &&
               CoopNavalAtmosphereProfiles.Pick(19.5f, "dense_rainy", false) == "TOD_naval_08_00_rain_storm" &&
               CoopNavalAtmosphereProfiles.Pick(12f, "semi_rainy", false) == "TOD_naval_11_00_Overcast" &&
               CoopNavalAtmosphereProfiles.Pick(17f, "dense_snowy", false) == "TOD_naval_09_00_Overcast" &&
               CoopNavalAtmosphereProfiles.Pick(12f, "wet", false) == "TOD_naval_12_00_SemiCloudy",
            "A storm or dense rain takes the storm sky, lighter rain and snow the overcast one, wet ground alone stays clear.");
        Assert(CoopNavalAtmosphereProfiles.HasCampaignWeather(11.49f, 35f, 25f, 0.5f) &&
               !CoopNavalAtmosphereProfiles.HasCampaignWeather(0f, 0f, 0f, 0f) &&
               !CoopNavalAtmosphereProfiles.HasCampaignWeather(float.NaN, 35f, 25f, 0.5f),
            "An opening that carries wind and waves only keeps the scene's own sky.");
    }

    private static void ValidateLandAtmosphereProfiles()
    {
        Assert(CoopLandAtmosphereProfiles.Pick(12f, "semicloudy_field_battle") == "TOD_12_00_SemiCloudy" &&
               CoopLandAtmosphereProfiles.Pick(9.207f, "semicloudy_empire") == "TOD_10_00_SemiCloudy" &&
               CoopLandAtmosphereProfiles.Pick(9f, null) == CoopLandAtmosphereProfiles.Pick(15f, null) &&
               CoopLandAtmosphereProfiles.Pick(6f, null) == "TOD_08_00_SemiCloudy" &&
               CoopLandAtmosphereProfiles.Pick(18f, null) == "TOD_08_00_SemiCloudy" &&
               CoopLandAtmosphereProfiles.Pick(21f, null) == "TOD_05_00_SemiCloudy",
            "The land sky follows the campaign sun: highest at noon and the same height at equal hours before and after it.");
        Assert(CoopLandAtmosphereProfiles.Pick(2f, null) == "TOD_03_00_SemiCloudy" &&
               CoopLandAtmosphereProfiles.Pick(22.3f, null) == "TOD_03_00_SemiCloudy" &&
               CoopLandAtmosphereProfiles.Pick(22.8f, null) == CoopLandAtmosphereProfiles.EarlyNight &&
               CoopLandAtmosphereProfiles.Pick(0f, null) == CoopLandAtmosphereProfiles.Night &&
               CoopLandAtmosphereProfiles.Pick(24.5f, "semi_snowy") == CoopLandAtmosphereProfiles.Night &&
               CoopLandAtmosphereProfiles.Pick(-1f, "wet") == CoopLandAtmosphereProfiles.EarlyNight &&
               CoopLandAtmosphereProfiles.Pick(0f, "dense_rainy") == CoopLandAtmosphereProfiles.RainyNight,
            "The campaign sun rises at 2 and sets at 22; outside that the land battle is at night, with rain only when it rains.");
        Assert(CoopLandAtmosphereProfiles.Pick(12f, "dense_rainy") == "TOD_12_00_HeavyRain" &&
               CoopLandAtmosphereProfiles.Pick(16f, "semi_rainy") == "TOD_photo_09_00_rain" &&
               CoopLandAtmosphereProfiles.Pick(20f, "dense_rainy") == "TOD_photo_08_00_rain_storm" &&
               CoopLandAtmosphereProfiles.Pick(12f, "wet") == "TOD_12_00_Overcast" &&
               CoopLandAtmosphereProfiles.Pick(17f, "dense_snowy") == "TOD_08_00_Overcast" &&
               CoopLandAtmosphereProfiles.Pick(21f, "semi_snowy") == "TOD_06_00_Overcast",
            "Falling rain takes a profile that stores rain; light rain and snow take the grey sky.");
        Assert(CoopLandAtmosphereProfiles.RainDensity("dense_rainy", 0.89f) == 0.89f &&
               CoopLandAtmosphereProfiles.RainDensity("wet", 0.7f) == 0.7f &&
               CoopLandAtmosphereProfiles.RainDensity("semicloudy_vlandia", 0.6f) == 0f &&
               CoopLandAtmosphereProfiles.SnowDensity("semicloudy_vlandia", 0.85f) == 0f &&
               CoopLandAtmosphereProfiles.SnowDensity("dense_rainy", 0.85f) == 0f &&
               CoopLandAtmosphereProfiles.SnowDensity("semi_snowy", 0.6f) == 0.6f,
            "The campaign sends snow 0.85 in any weather and rain 0.6 for wet ground; only the weather's name lets either fall.");
    }

    private static void ValidateRainWind()
    {
        bool Near(float left, float right) => Math.Abs(left - right) < 0.001f;
        Assert(!CoopRainWind.Applies(0f, 1) && !CoopRainWind.Applies(0.1f, 1) && CoopRainWind.Applies(0.11f, 0) &&
               CoopRainWind.Applies(0.89f, 2) && !CoopRainWind.Applies(0.89f, 3),
            "The rain wind is for rain above a tenth outside winter; winter has the engine's snowy weather, which keeps the wind.");
        Assert(CoopRainWind.Speed(0.3f) == 0f && CoopRainWind.Speed(0.5f) == 0f && Near(CoopRainWind.Speed(0.6f), 7.856f) &&
               Near(CoopRainWind.Speed(0.7f), 13.279f) && Near(CoopRainWind.Speed(0.8f), 15.429f) &&
               Near(CoopRainWind.Speed(0.89f), 15.429f) && Near(CoopRainWind.Speed(1f), 15.429f),
            "The rain wind is the engine's: none up to half density, 15.429 m/s from eight tenths (measured on a client in a storm).");
    }

    private static void ValidateSeaClockFollow()
    {
        bool Near(double left, double right) => Math.Abs(left - right) < 1e-9;
        Assert(CoopSeaClockFollow.Jumps(true, 5.0, 5.0) && !CoopSeaClockFollow.Jumps(false, 5.0, 7.0) &&
               CoopSeaClockFollow.Jumps(false, 5.0, 7.01) && CoopSeaClockFollow.Jumps(false, 5.0, 2.9) &&
               !CoopSeaClockFollow.Jumps(false, -40.0, -41.5),
            "A sea clock jumps to the clock it follows on the first report and across a gap wider than two seconds.");
        Assert(Near(CoopSeaClockFollow.Slew(5.0, 6.0, 1.0), 5.1) && Near(CoopSeaClockFollow.Slew(5.0, 4.0, 2.0), 4.8) &&
               Near(CoopSeaClockFollow.Slew(5.0, 5.03, 1.0), 5.03) && Near(CoopSeaClockFollow.Slew(5.0, 4.99, 1.0), 4.99) &&
               Near(CoopSeaClockFollow.Slew(5.0, 6.0, 0.0), 5.0) && Near(CoopSeaClockFollow.Slew(5.0, 6.0, -1.0), 5.0) &&
               Near(CoopSeaClockFollow.Slew(5.0, double.NaN, 1.0), 5.0),
            "A sea clock closes a small gap at a tenth of a second per second, stops at the target and never moves on no time or no target.");
    }

    private static void ValidateSeaFloorRule()
    {
        // The sea floor of battle_terrain_coastal_04: scale 6000, origin height 256.038, water level 357.
        Assert(CoopSeaFloorRule.Stretched(true, 6000.008f, 6000f) && CoopSeaFloorRule.Stretched(true, -60f, 1f) &&
               CoopSeaFloorRule.Stretched(true, 1f, 50.01f) && !CoopSeaFloorRule.Stretched(false, 6000f, 6000f) &&
               !CoopSeaFloorRule.Stretched(true, 50f, 50f) && !CoopSeaFloorRule.Stretched(true, 1f, 1f) &&
               !CoopSeaFloorRule.Stretched(true, float.NaN, 1f),
            "Only an object with a physics body and a horizontal stretch above fifty is looked at as a sea floor.");
        Assert(CoopSeaFloorRule.DeepSheet(1f, 256.038f, 256.04f, 357f) && CoopSeaFloorRule.DeepSheet(0.9995f, 352f, 351.6f, 357f) &&
               !CoopSeaFloorRule.DeepSheet(0.99f, 256.038f, 256.04f, 357f) && !CoopSeaFloorRule.DeepSheet(1f, 256.038f, 300f, 357f) &&
               !CoopSeaFloorRule.DeepSheet(1f, 256.038f, float.NaN, 357f) && !CoopSeaFloorRule.DeepSheet(1f, 352.5f, 352.5f, 357f) &&
               !CoopSeaFloorRule.DeepSheet(1f, 360f, 360f, 357f) && !CoopSeaFloorRule.DeepSheet(1f, 256f, 256f, float.NaN),
            "A sea floor is a level sheet that the ground query of fighters sees at its origin and that lies five metres or more under the water.");
        Assert(CoopSeaFloorRule.Hidden(256.038f, 0f) && CoopSeaFloorRule.Hidden(256.038f, -3.4e38f) &&
               CoopSeaFloorRule.Hidden(256.038f, float.NaN) && CoopSeaFloorRule.Hidden(256.038f, 255.5f) &&
               !CoopSeaFloorRule.Hidden(256.038f, 256.04f) && !CoopSeaFloorRule.Hidden(256.038f, 300f),
            "A sea floor is hidden once the ground query answers below it or with no number, and not while it answers at or above it.");
    }

    private static void ValidateStackStep()
    {
        Assert(CoopStackStep.Count(false, false, 12) == 1 && CoopStackStep.Count(true, false, 12) == 5 &&
               CoopStackStep.Count(true, false, 3) == 3 && CoopStackStep.Count(false, true, 12) == 12 &&
               CoopStackStep.Count(true, true, 12) == 12 && CoopStackStep.Count(false, true, 1) == 1 &&
               CoopStackStep.Count(false, false, 0) == 0 && CoopStackStep.Count(true, true, -2) == 0,
            "One click moves one troop, five with Shift, the whole row with Ctrl, and never more than may move.");
        Assert(CoopStackStep.Step(4, 1, false, false, 0, 12) == 5 && CoopStackStep.Step(4, -1, false, false, 0, 12) == 3 &&
               CoopStackStep.Step(4, 1, true, false, 0, 12) == 9 && CoopStackStep.Step(9, 1, true, false, 0, 12) == 12 &&
               CoopStackStep.Step(4, -1, true, false, 0, 12) == 0 && CoopStackStep.Step(4, 1, false, true, 0, 12) == 12 &&
               CoopStackStep.Step(4, -1, true, true, 2, 12) == 2 && CoopStackStep.Step(12, 1, false, false, 0, 12) == 12 &&
               CoopStackStep.Step(4, 0, true, true, 0, 12) == 4 && CoopStackStep.Step(int.MaxValue, 1, true, false, 0, int.MaxValue) == int.MaxValue,
            "A counter steps by one, by five with Shift and to its end with Ctrl, and stays inside its range.");
    }

    private static void ValidateLocalAddressRule()
    {
        var locals = new System.Collections.Generic.List<CoopLocalAddressRule.Local>
        {
            new CoopLocalAddressRule.Local("10.169.200.170", "ZeroTier One"),
            new CoopLocalAddressRule.Local("192.168.1.70", "Wi-Fi")
        };
        Assert(CoopLocalAddressRule.Check("10.169.200.170", locals) == CoopLocalAddressRule.Verdict.Own &&
               CoopLocalAddressRule.Check(" 192.168.1.70 ", locals) == CoopLocalAddressRule.Verdict.Own &&
               CoopLocalAddressRule.Check("10.169.200.134", locals) == CoopLocalAddressRule.Verdict.Foreign,
            "An advertised address is this PC's own only when one of its adapters has it.");
        Assert(CoopLocalAddressRule.Check("my-host.ts.net", locals) == CoopLocalAddressRule.Verdict.NotChecked &&
               CoopLocalAddressRule.Check("10.1", locals) == CoopLocalAddressRule.Verdict.NotChecked &&
               CoopLocalAddressRule.Check("fd7a:115c:a1e0::1", locals) == CoopLocalAddressRule.Verdict.NotChecked &&
               CoopLocalAddressRule.Check("", locals) == CoopLocalAddressRule.Verdict.NotChecked &&
               CoopLocalAddressRule.Check("10.169.200.134", null) == CoopLocalAddressRule.Verdict.NotChecked &&
               CoopLocalAddressRule.Check("10.169.200.134", new System.Collections.Generic.List<CoopLocalAddressRule.Local>()) ==
               CoopLocalAddressRule.Verdict.NotChecked,
            "A name, a short number, an IPv6 address or a missing adapter list is not judged.");
        Assert(CoopLocalAddressRule.ForeignText(" 10.169.200.134 ", locals) ==
               "This PC has no address 10.169.200.134. Its addresses: 10.169.200.170 (ZeroTier One), 192.168.1.70 (Wi-Fi). Enter the one from your VPN.",
            "The warning names the typed address and the PC's own addresses with their adapters.");
    }

    private static void ValidateServerLinkRule()
    {
        CoopServerLinkRule.State state = CoopServerLinkRule.Start(100d);
        Assert(CoopServerLinkRule.Step(ref state, 107.9d, true, false, 0d) == CoopServerLinkRule.Notice.None &&
               CoopServerLinkRule.Step(ref state, 108d, true, false, 0d) == CoopServerLinkRule.Notice.NoAnswer &&
               CoopServerLinkRule.Step(ref state, 130d, true, false, 0d) == CoopServerLinkRule.Notice.None &&
               CoopServerLinkRule.Step(ref state, 131d, true, true, 0.1d) == CoopServerLinkRule.Notice.Back,
            "A join with no answer for eight seconds is reported once, and a late answer is reported too.");

        state = CoopServerLinkRule.Start(0d);
        Assert(CoopServerLinkRule.Step(ref state, 0.1d, true, true, 0d) == CoopServerLinkRule.Notice.None &&
               CoopServerLinkRule.Step(ref state, 5d, true, true, 9.9d) == CoopServerLinkRule.Notice.None &&
               CoopServerLinkRule.Step(ref state, 6d, true, true, 30d) == CoopServerLinkRule.Notice.None &&
               CoopServerLinkRule.Step(ref state, 6.5d, true, true, 0.2d) == CoopServerLinkRule.Notice.None &&
               CoopServerLinkRule.Step(ref state, 20d, true, true, 10.5d) == CoopServerLinkRule.Notice.None &&
               CoopServerLinkRule.Step(ref state, 20.9d, true, true, 11.4d) == CoopServerLinkRule.Notice.None &&
               CoopServerLinkRule.Step(ref state, 21d, true, true, 11.5d) == CoopServerLinkRule.Notice.Silent &&
               CoopServerLinkRule.Step(ref state, 40d, true, true, 30.5d) == CoopServerLinkRule.Notice.None &&
               CoopServerLinkRule.Step(ref state, 41d, true, true, 3d) == CoopServerLinkRule.Notice.None &&
               CoopServerLinkRule.Step(ref state, 42d, true, true, 0.1d) == CoopServerLinkRule.Notice.Back &&
               CoopServerLinkRule.Step(ref state, 43d, true, true, 0.1d) == CoopServerLinkRule.Notice.None,
            "Silence is reported once after ten seconds held for a second, a stale counter right after a load is not, and the return is reported once.");

        state = CoopServerLinkRule.Start(0d);
        CoopServerLinkRule.Step(ref state, 9d, true, false, 0d);
        Assert(CoopServerLinkRule.Step(ref state, 10d, false, false, 0d) == CoopServerLinkRule.Notice.None &&
               state.Phase == CoopServerLinkRule.Phase.Idle &&
               CoopServerLinkRule.Step(ref state, 11d, true, true, 50d) == CoopServerLinkRule.Notice.None &&
               state.Phase == CoopServerLinkRule.Phase.Linked,
            "Leaving the server forgets the state, and a session nobody announced starts counting afresh.");

        Assert(CoopServerLinkRule.Text(CoopServerLinkRule.Notice.NoAnswer, "10.169.200.170", 7210) ==
               "No answer from the server at 10.169.200.170:7210 for 8 seconds. If this lasts, check that the VPN is connected on both PCs and that the host started the server with their own VPN address." &&
               CoopServerLinkRule.Text(CoopServerLinkRule.Notice.Silent, "10.169.200.170", 7210) ==
               "Nothing received from the server at 10.169.200.170:7210 for 10 seconds. If this lasts, the connection is lost: check your VPN or internet connection." &&
               CoopServerLinkRule.Text(CoopServerLinkRule.Notice.NoAnswer, "127.0.0.1", 7210) ==
               "No answer from the server at 127.0.0.1:7210 for 8 seconds. If this lasts, check that the dedicated server window is still open." &&
               CoopServerLinkRule.Text(CoopServerLinkRule.Notice.Back, "10.169.200.170", 7210) == "The server answers again." &&
               CoopServerLinkRule.Text(CoopServerLinkRule.Notice.None, "x", 1) == string.Empty,
            "Each notice says what happened and what to check; the host's own server gets its own advice.");
    }

    private static void ValidateWeatherRules()
    {
        bool Near(float left, float right) => Math.Abs(left - right) < 0.0001f;
        CoopWeatherRules clearDay = CoopWeatherRules.From("semicloudy_empire", 0f, 12f);
        CoopWeatherRules clearNight = CoopWeatherRules.From("semicloudy_field_battle", 0f, 1.57f);
        Assert(!clearDay.ChangesFighters && clearDay.MissileSpeed == 1f && clearDay.MissileRange == 1f &&
               clearNight.FootSpeed == 1f && Near(clearNight.MountSpeed, 0.9f) && Near(clearNight.AiShooterError, 1.1f) &&
               clearNight.MissileSpeed == 1f && clearNight.MissileRange == 1f,
            "A clear day changes nothing; a clear night slows mounts and adds a tenth to the AI's aim error.");
        CoopWeatherRules storm = CoopWeatherRules.From("dense_rainy", 0.951f, 11.44f);
        CoopWeatherRules lightRain = CoopWeatherRules.From("wet", 0.7f, 15f);
        CoopWeatherRules stormNight = CoopWeatherRules.From("dense_rainy", 0.94f, 1.96f);
        Assert(Near(storm.MissileSpeed, 0.9f) && storm.MissileRange == 1f && Near(storm.FootSpeed, 0.9f) &&
               Near(storm.MountSpeed, 0.9f) && Near(storm.AiShooterError, 1.3f) &&
               Near(lightRain.MissileSpeed, 0.9f) && Near(lightRain.FootSpeed, 0.9f) && Near(lightRain.AiShooterError, 1.3f) &&
               Near(stormNight.MountSpeed, 0.81f) && Near(stormNight.AiShooterError, 1.4f) && Near(stormNight.FootSpeed, 0.9f),
            "Rain slows arrows, fighters and mounts and caps the AI's aim error at three tenths; night adds its own share.");
        CoopWeatherRules snow = CoopWeatherRules.From("semi_snowy", 0.55f, 12f);
        CoopWeatherRules blizzard = CoopWeatherRules.From("dense_snowy", 0.85f, 12f);
        Assert(Near(CoopWeatherRules.FogStrength("semicloudy_vlandia"), 0f) && Near(CoopWeatherRules.FogStrength("dense_rainy"), 0f) &&
               Near(CoopWeatherRules.FogStrength("semi_snowy"), 0.2f) && Near(CoopWeatherRules.FogStrength("dense_snowy"), 1f) &&
               Near(snow.MissileSpeed, 0.9f) && Near(snow.MissileRange, 0.96f) && snow.FootSpeed == 1f && snow.MountSpeed == 1f &&
               Near(snow.AiShooterError, 1.06f) &&
               Near(blizzard.MissileRange, 0.8f) && Near(blizzard.AiShooterError, 1.3f) && blizzard.FootSpeed == 1f,
            "The fog penalty grows with the fog the weather stores: none in haze, a fifth in snow, whole in a blizzard; snow does not slow movement.");
        Assert(CoopWeatherRules.IsNight(0f) && CoopWeatherRules.IsNight(1.99f) && !CoopWeatherRules.IsNight(2f) &&
               !CoopWeatherRules.IsNight(21.99f) && CoopWeatherRules.IsNight(22f) && CoopWeatherRules.IsNight(-1f) &&
               !CoopWeatherRules.IsNight(float.NaN) &&
               !CoopWeatherRules.From("semicloudy_empire", float.NaN, 12f).ChangesFighters &&
               !CoopWeatherRules.None.ChangesFighters,
            "The campaign's night runs from 22 to 2 by whole hours; a broken value changes nothing.");
    }

    private static void ValidateNavalMoraleEffects()
    {
        Assert(CoopNavalMoraleEffects.Spirit(40f, panicked: false) == CoopNavalCrewSpirit.Steady &&
               CoopNavalMoraleEffects.Spirit(15f, panicked: false) == CoopNavalCrewSpirit.Steady &&
               CoopNavalMoraleEffects.Spirit(14.9f, panicked: false) == CoopNavalCrewSpirit.Wavering &&
               CoopNavalMoraleEffects.Spirit(0f, panicked: false) == CoopNavalCrewSpirit.Wavering &&
               CoopNavalMoraleEffects.Spirit(60f, panicked: true) == CoopNavalCrewSpirit.Broken,
            "A fighter wavers below 15 morale and is broken once the engine has marked him panicked, whatever his morale is then.");
        Assert(CoopNavalMoraleEffects.Penalty(CoopNavalCrewSpirit.Steady) == 0f &&
               CoopNavalMoraleEffects.Penalty(CoopNavalCrewSpirit.Wavering) == 0.25f &&
               CoopNavalMoraleEffects.Penalty(CoopNavalCrewSpirit.Broken) == 0.5f,
            "A wavering fighter loses a quarter, a broken one half.");
        Assert(CoopNavalMoraleEffects.DamageBonus(0f, CoopNavalCrewSpirit.Steady) == 0f &&
               Math.Abs(CoopNavalMoraleEffects.DamageBonus(0f, CoopNavalCrewSpirit.Broken) + 0.5f) < 0.0001f &&
               Math.Abs(CoopNavalMoraleEffects.DamageBonus(-0.2f, CoopNavalCrewSpirit.Broken) + 0.6f) < 0.0001f &&
               Math.Abs(CoopNavalMoraleEffects.DamageBonus(0.2f, CoopNavalCrewSpirit.Wavering) + 0.1f) < 0.0001f,
            "The spirit penalty scales the whole damage, on top of the naval penalty and other bonuses.");
        Assert(CoopNavalMoraleEffects.WeaponInaccuracy(0.01f, CoopNavalCrewSpirit.Steady) == 0.01f &&
               Math.Abs(CoopNavalMoraleEffects.WeaponInaccuracy(0.01f, CoopNavalCrewSpirit.Broken) - 0.02f) < 0.000001f &&
               Math.Abs(CoopNavalMoraleEffects.WeaponInaccuracy(0.03f, CoopNavalCrewSpirit.Wavering) - 0.04f) < 0.000001f,
            "Half the accuracy is twice the inaccuracy.");
        Assert(CoopNavalMoraleEffects.ShipSpirit(0, 0, 0) == CoopNavalCrewSpirit.Steady &&
               CoopNavalMoraleEffects.ShipSpirit(10, 5, 0) == CoopNavalCrewSpirit.Steady &&
               CoopNavalMoraleEffects.ShipSpirit(10, 6, 0) == CoopNavalCrewSpirit.Wavering &&
               CoopNavalMoraleEffects.ShipSpirit(10, 2, 4) == CoopNavalCrewSpirit.Wavering &&
               CoopNavalMoraleEffects.ShipSpirit(10, 0, 5) == CoopNavalCrewSpirit.Steady &&
               CoopNavalMoraleEffects.ShipSpirit(10, 0, 6) == CoopNavalCrewSpirit.Broken,
            "A ship's crew is named by what more than half of its AI fighters are; broken fighters count as wavering too.");
        Assert(CoopNavalMoraleEffects.BoardedMoraleChange(boarderHasDragon: false) == 0f &&
               CoopNavalMoraleEffects.BoardedMoraleChange(boarderHasDragon: true) == -5f &&
               CoopNavalMoraleEffects.RamMoraleChange(0f) == 10f &&
               Math.Abs(CoopNavalMoraleEffects.RamMoraleChange(0.5f) - 15f) < 0.0001f &&
               CoopNavalMoraleEffects.RamMoraleChange(-2f) == 0f && CoopNavalMoraleEffects.RamBoostCooldownSeconds == 10f,
            "With crew morale on, being boarded changes morale by the Dragon amount only and a ram gives 10 morale, scaled by Shock and Awe and Ram.");
        Assert(CoopNavalMoraleEffects.SeaMoraleLossFactor == 7f &&
               Math.Abs(CoopNavalMoraleEffects.MoraleLoss(10f, strikerLeaderHasTerrorOfTheSeas: true) - 84f) < 0.0001f &&
               CoopNavalMoraleEffects.MoraleLoss(10f, strikerLeaderHasTerrorOfTheSeas: false) == 70f &&
               CoopNavalMoraleEffects.MoraleLoss(-1f, strikerLeaderHasTerrorOfTheSeas: true) == 0f,
            "At sea a casualty costs seven times the campaign morale; Terror of the Seas of the striker's party leader adds 20 percent to that.");
    }

    private static void ValidatePerkSeaRules()
    {
        Assert(CoopPerkSeaRules.LandPerkCount == 374 &&
               CoopPerkSeaRules.CountPersonal(CoopPerkSeaRule.Full) == 140 &&
               CoopPerkSeaRules.CountPersonal(CoopPerkSeaRule.Half) == 124 &&
               CoopPerkSeaRules.CountPersonal(CoopPerkSeaRule.None) == 110,
            "The sea rule table covers the 374 land perks of Bannerlord 1.5.7: 140 act fully at sea, 124 at half, 110 not at all.");
        Assert(CoopPerkSeaRules.Personal("OneHandedDeadlyPurpose") == CoopPerkSeaRule.Half &&
               CoopPerkSeaRules.Secondary("OneHandedDeadlyPurpose") == CoopPerkSeaRule.None &&
               CoopPerkSeaRules.Personal("OneHandedCavalry") == CoopPerkSeaRule.None &&
               CoopPerkSeaRules.Personal("ThrowingImpale") == CoopPerkSeaRule.Full &&
               CoopPerkSeaRules.Personal("CrossbowPavise") == CoopPerkSeaRule.Half &&
               CoopPerkSeaRules.Secondary("CrossbowPavise") == CoopPerkSeaRule.Full,
            "Each perk part has its own sea rule; one written rule belongs to the primary part and the secondary part is then full.");
        Assert(CoopPerkSeaRules.Primary("EngineeringTorsionEngines") == CoopPerkSeaRule.None &&
               CoopPerkSeaRules.Personal("EngineeringTorsionEngines") == CoopPerkSeaRule.Half,
            "The hero's own rule is the rule of the part whose role is Personal, here the secondary part.");
        Assert(CoopPerkSeaRules.Personal("Windborne") == CoopPerkSeaRule.Full && !CoopPerkSeaRules.IsKnown("Windborne") &&
               CoopPerkSeaRules.Personal(null) == CoopPerkSeaRule.Full && CoopPerkSeaRules.IsKnown("onehandeddeadlypurpose"),
            "War Sails perks and unknown ids are not in the table and count as full; ids ignore case.");
        Assert(Math.Abs(CoopPerkSeaRules.FactorAtSea("OneHandedDeadlyPurpose", 1.05f) - 1.025f) < 0.0001f &&
               Math.Abs(CoopPerkSeaRules.FactorAtSea("BowSkirmishPhaseMaster", 0.9f) - 0.95f) < 0.0001f &&
               Math.Abs(CoopPerkSeaRules.FactorAtSea("ThrowingSplinters", 3f) - 2f) < 0.0001f &&
               CoopPerkSeaRules.FactorAtSea("ThrowingImpale", 1.3f) == 1.3f &&
               CoopPerkSeaRules.FactorAtSea("OneHandedCavalry", 1.05f) == 1f,
            "At sea the bonus part of a multiplier scales with the rule: half, whole or none.");
        Assert(Math.Abs(CoopPerkSeaRules.AmountAtSea("CrossbowPavise", 0.75f) - 0.375f) < 0.0001f &&
               Math.Abs(CoopPerkSeaRules.AmountAtSea("EngineeringTorsionEngines", 3f) - 1.5f) < 0.0001f &&
               CoopPerkSeaRules.AmountAtSea("OneHandedCavalry", 0.3f) == 0f,
            "At sea an added bonus, a chance or a flat amount scales with the rule.");
        Assert(CoopPerkSeaRules.CaptainPerkCount == 100 &&
               CoopPerkSeaRules.CountCaptain(CoopPerkSeaRule.None) == 96 &&
               CoopPerkSeaRules.CountCaptain(CoopPerkSeaRule.Half) == 4 &&
               CoopPerkSeaRules.CountCaptain(CoopPerkSeaRule.Full) == 0,
            "100 land perks have a captain part: at sea 96 give nothing, 4 give half and none acts fully.");
        Assert(CoopPerkSeaRules.Captain("TwoHandedShieldBreaker") == CoopPerkSeaRule.Half &&
               CoopPerkSeaRules.Captain("TwoHandedVandal") == CoopPerkSeaRule.Half &&
               CoopPerkSeaRules.Captain("PolearmStandardBearer") == CoopPerkSeaRule.Half &&
               CoopPerkSeaRules.Captain("LeadershipHeroicLeader") == CoopPerkSeaRule.Half,
            "Shield Breaker, Vandal, Standard Bearer and Heroic Leader are the captain parts that act at sea.");
        Assert(CoopPerkSeaRules.Captain("OneHandedDeadlyPurpose") == CoopPerkSeaRule.None &&
               CoopPerkSeaRules.Personal("OneHandedDeadlyPurpose") == CoopPerkSeaRule.Half &&
               CoopPerkSeaRules.Captain("OneHandedToBeBlunt") == CoopPerkSeaRule.None &&
               CoopPerkSeaRules.Captain("Windborne") == CoopPerkSeaRule.None &&
               CoopPerkSeaRules.Captain(null) == CoopPerkSeaRule.None,
            "The captain's rule is the rule of the Captain part only; a perk without one and an unknown id give nothing.");
        Assert(Math.Abs(CoopPerkSeaRules.CaptainBonusAtSea("TwoHandedShieldBreaker", 0.1f) - 0.05f) < 0.0001f &&
               Math.Abs(CoopPerkSeaRules.CaptainBonusAtSea("PolearmStandardBearer", -0.2f) + 0.1f) < 0.0001f &&
               CoopPerkSeaRules.CaptainBonusAtSea("OneHandedDeadlyPurpose", 0.05f) == 0f,
            "At sea a captain's bonus scales with the rule of his part.");
    }

    private static void ValidateNavalPerkEffects()
    {
        Assert(CoopNavalPerkEffects.AccuracyTraining == "Accuracytraining" && CoopNavalPerkEffects.ShieldBreaker == "Forceful",
            "Naval perk ids are the NavalPerks string ids, including the original spelling of Accuracytraining and Forceful for Shield Breaker.");
        Assert(Math.Abs(CoopNavalPerkEffects.CorsairsEdgeDamage - 0.1f) < 0.0001f &&
               Math.Abs(CoopNavalPerkEffects.AxeOfTheNorthwindDamage - 0.2f) < 0.0001f &&
               Math.Abs(CoopNavalPerkEffects.SunnyDispositionDamage - 0.2f) < 0.0001f &&
               Math.Abs(CoopNavalPerkEffects.WarriorsMightDamage - 0.2f) < 0.0001f &&
               Math.Abs(CoopNavalPerkEffects.SkysFuryDamage - 0.15f) < 0.0001f &&
               Math.Abs(CoopNavalPerkEffects.BoardingMasterDamage - 0.15f) < 0.0001f &&
               Math.Abs(CoopNavalPerkEffects.HomeTurfDamage - 0.2f) < 0.0001f &&
               Math.Abs(CoopNavalPerkEffects.BruteForceDamage - 0.5f) < 0.0001f &&
               Math.Abs(CoopNavalPerkEffects.HelmsmansShieldDamage + 0.5f) < 0.0001f,
            "Personal naval damage perks carry the NavalPerks primary bonuses.");
        Assert(Math.Abs(CoopNavalPerkEffects.WindRiderMovementPenalty + 0.5f) < 0.0001f &&
               Math.Abs(CoopNavalPerkEffects.RollingThunderAccuracyPenalty + 0.3f) < 0.0001f &&
               Math.Abs(CoopNavalPerkEffects.PiratesProwessHandling - 0.25f) < 0.0001f,
            "Wind Rider halves the deck movement penalty, Rolling Thunder lowers the roll accuracy penalty, Pirate's Prowess adds melee handling.");
        Assert(CoopNavalPerkEffects.PenaltyShare(1f, -0.5f) == 0.5f && CoopNavalPerkEffects.PenaltyShare(1f, -1f) == 0f &&
               CoopNavalPerkEffects.PenaltyShare(0f, -0.5f) == 0f && Math.Abs(CoopNavalPerkEffects.PenaltyShare(0.6f, -0.3f) - 0.3f) < 0.0001f,
            "A naval penalty is base * (1 + Mariner negation + perk factors), never below zero.");
        Assert(CoopNavalPerkEffects.IsTwoHanded(5) && CoopNavalPerkEffects.IsTwoHanded(8) && CoopNavalPerkEffects.IsTwoHanded(10) &&
               CoopNavalPerkEffects.IsTwoHanded(3) && !CoopNavalPerkEffects.IsTwoHanded(4) &&
               CoopNavalPerkEffects.IsAxe(4) && CoopNavalPerkEffects.IsAxe(5) && CoopNavalPerkEffects.IsSword(2) && CoopNavalPerkEffects.IsSword(3) &&
               CoopNavalPerkEffects.IsArrowOrBolt(12) && CoopNavalPerkEffects.IsArrowOrBolt(13) && !CoopNavalPerkEffects.IsArrowOrBolt(23),
            "Weapon classes match the stock checks: Mighty Blows two-handed, axes, swords, AI arrows and bolts.");
        Assert(CoopNavalPerkEffects.ArmorAfterPenetration(40f, 40f, 0.5f) == 20f &&
               CoopNavalPerkEffects.ArmorAfterPenetration(40f, 30f, 1f) == 0f &&
               CoopNavalPerkEffects.ArmorAfterPenetration(40f, 0f, 0.5f) == 0f &&
               CoopNavalPerkEffects.ArmorAfterPenetration(40f, 30f, 0f) == 30f,
            "Shattering Blow and Volley take a share of the base armour off the adjusted armour.");
        Assert(CoopNavalPerkEffects.AmmoAmount(20, throwing: false, rangedOrThrowing: true, wellStocked: true, captainAmmoFactor: 0f) == 26 &&
               CoopNavalPerkEffects.AmmoAmount(3, throwing: true, rangedOrThrowing: true, wellStocked: true, captainAmmoFactor: 0f) == 6 &&
               CoopNavalPerkEffects.AmmoAmount(20, throwing: false, rangedOrThrowing: true, wellStocked: false, captainAmmoFactor: 0.25f) == 25 &&
               CoopNavalPerkEffects.AmmoAmount(20, throwing: false, rangedOrThrowing: true, wellStocked: true, captainAmmoFactor: 0.25f) == 31,
            "Well Stocked adds 2 throwing and 30 percent ammunition; Shipwright's Insight adds its captain factor in the same ExplainedNumber.");
        Assert(CoopNavalPerkEffects.Armor(10f, 5f) == 15f && CoopNavalPerkEffects.Armor(10f, 0f) == 10f && CoopNavalPerkEffects.SpecialArrowsMaxTier == 3,
            "Special Arrows adds flat armour to troops up to tier 3.");
        Assert(Math.Abs(CoopNavalPerkEffects.InitialMorale(50f, 20f, 0.2f) - 84f) < 0.0001f &&
               CoopNavalPerkEffects.RallyingCryMoraleFactor == 0.2f &&
               CoopNavalPerkEffects.AxeOfTheNorthwindMarinerMorale == 20f && CoopNavalPerkEffects.SunnyDispositionRegularMorale == 20f,
            "Party leader morale perks: Rallying Cry 20 percent, Axe of the Northwind 20 for mariners, Sunny Disposition 20 for the others.");
        Assert(Math.Abs(CoopNavalPerkEffects.SailForceFactor(200, 0.2f) - 1.3f) < 0.0001f &&
               CoopNavalPerkEffects.SailForceFactor(0, 0f) == 1f && CoopNavalPerkEffects.SailForceFactor(-5, 0f) == 1f,
            "Sail force: 0.05 percent per Shipmaster level of the captain plus his Windborne bonus.");
        Assert(Math.Abs(CoopNavalPerkEffects.OarForce(1f, 0.2f) - 1.2f) < 0.0001f && CoopNavalPerkEffects.OarForce(1f, -2f) == 0f,
            "Oar force: Chain to Oars of the captain, never below zero.");
        Assert(CoopNavalPerkEffects.MainDeckCrewSize(20, 40, popularCaptain: true) == 21 &&
               CoopNavalPerkEffects.MainDeckCrewSize(20, 40, popularCaptain: false) == 20 &&
               CoopNavalPerkEffects.MainDeckCrewSize(40, 41, popularCaptain: true) == 41,
            "Popular Captain adds 5 percent main deck places, rounded up, within the ship's total capacity.");
        Assert(Math.Abs(CoopNavalPerkEffects.BallistaReloadSpeed(1f, 0.1f, CoopNavalCrewEffects.BallistaReloadFactor("viper")) - 1.35f) < 0.0001f &&
               CoopNavalCrewEffects.BallistaReloadFactor("hawk") == 0f,
            "Ballista reload: Streamlined Operations and the Viper figurehead add up in one ExplainedNumber.");
        Assert(CoopNavalPerkEffects.BallistaAmmo(10, 5f, 0f) == 15 && CoopNavalPerkEffects.BallistaAmmo(10, 0f, 0f) == 10,
            "Smooth Operator adds 5 ballista bolts.");
        Assert(CoopNavalPerkEffects.BallistaDamage(100, shipwrightsInsight: true) == 130 &&
               CoopNavalPerkEffects.BallistaDamage(100, shipwrightsInsight: false) == 100 &&
               CoopNavalPerkEffects.BallistaDamage(1900, shipwrightsInsight: true) == 2000 &&
               CoopNavalPerkEffects.BallistaDamage(5000, shipwrightsInsight: false) == 2000,
            "Shipwright's Insight adds 30 percent ballista hull damage; every hit is capped at 2000, as the original model caps it.");
        Assert(CoopNavalPerkEffects.Explained(20f, 0f, 0.05f) == 21f && CoopNavalPerkEffects.Explained(10f, 5f, 1f) == 30f,
            "Rounded results use the original form base + base * factors in single precision.");
        Assert(CoopNavalPerkEffects.EnemyOfTheWoodSunkShipMorale == -10f &&
               Math.Abs(CoopNavalPerkEffects.FraternalFleetDoctrineMoraleFactor - 0.2f) < 0.0001f &&
               CoopNavalPerkEffects.Commodore == "Commodore" && CoopNavalPerkEffects.Windborne == "Windborne",
            "Enemy of the Wood takes 10 morale for a sunk ship; Fraternal Fleet Doctrine adds 20 percent initial morale.");
        Assert(Math.Abs(CoopNavalPerkEffects.PlayerHelmRangedDamage + 0.6f) < 0.0001f &&
               Math.Abs(CoopNavalPerkEffects.AiArrowAndBoltDamage + 0.15f) < 0.0001f,
            "A player at the helm takes 60 percent less ranged damage; AI arrows and bolts deal 15 percent less at sea.");
    }

    private static void ValidateSnapshotRefreshPreservesDeferredBootstrap()
    {
        CoopClientBootstrapTransitionResult result =
            CoopClientBootstrapResetContract.Evaluate(
                CoopClientBootstrapTransitionKind.BattleSnapshotRefresh,
                pendingPayloadCount: 2);

        Assert(result.PreserveDeferredPayloads && result.PendingPayloadCount == 2,
            "Refreshing the current battle snapshot must preserve deferred hero CreateAgent payloads.");
        Assert(result.ReplayedPayloadCount == 0 && result.ClearedPayloadCount == 0,
            "A snapshot refresh must neither replay nor clear deferred payloads before readiness.");
    }

    private static void ValidateSnapshotReadyReplaysDeferredBootstrap()
    {
        CoopClientBootstrapTransitionResult refreshed =
            CoopClientBootstrapResetContract.Evaluate(
                CoopClientBootstrapTransitionKind.BattleSnapshotRefresh,
                pendingPayloadCount: 2);
        CoopClientBootstrapTransitionResult ready =
            CoopClientBootstrapResetContract.Evaluate(
                CoopClientBootstrapTransitionKind.AuthoritativeSnapshotReady,
                pendingPayloadCount: refreshed.PendingPayloadCount);

        Assert(ready.PendingPayloadCount == 0 && ready.ReplayedPayloadCount == 2,
            "Both deferred hero CreateAgent payloads must be replayed after the authoritative snapshot is ready.");
    }

    private static void ValidateMissionBoundaryClearsDeferredBootstrap()
    {
        CoopClientBootstrapTransitionResult result =
            CoopClientBootstrapResetContract.Evaluate(
                CoopClientBootstrapTransitionKind.MissionBoundary,
                pendingPayloadCount: 2);

        Assert(!result.PreserveDeferredPayloads,
            "A real mission boundary must not preserve deferred client bootstrap payloads.");
        Assert(result.PendingPayloadCount == 0 && result.ClearedPayloadCount == 2,
            "A real mission boundary must clear every deferred payload from the previous mission.");
    }

    private static void ValidateAlreadyMaterializedAgentIsNotReplayed()
    {
        CoopClientBootstrapTransitionResult result =
            CoopClientBootstrapResetContract.Evaluate(
                CoopClientBootstrapTransitionKind.AuthoritativeSnapshotReady,
                pendingPayloadCount: 2,
                alreadyMaterializedPayloadCount: 1);

        Assert(result.ReplayedPayloadCount == 1,
            "An already materialized agent must not be created a second time during deferred replay.");
        Assert(result.SkippedAlreadyMaterializedPayloadCount == 1,
            "The transition result must report the payload skipped because its agent already exists.");
    }

    private static void ValidateFacingEnemyDoesNotRequireWorldPosition()
    {
        CoopCommanderFacingOrderDecision decision =
            CoopCommanderFacingOrderContract.Evaluate(
                isFacingEnemyActive: false,
                hasWorldPosition: false,
                isWorldPositionValid: false);

        Assert(decision == CoopCommanderFacingOrderDecision.FaceEnemy,
            "Switching to face the enemy must not require a world position.");
    }

    private static void ValidateFacingDirectionRequiresValidWorldPosition()
    {
        CoopCommanderFacingOrderDecision decision =
            CoopCommanderFacingOrderContract.Evaluate(
                isFacingEnemyActive: true,
                hasWorldPosition: true,
                isWorldPositionValid: true);

        Assert(decision == CoopCommanderFacingOrderDecision.FaceDirection,
            "Switching from face-enemy to face-direction must use a valid world position.");
    }

    private static void ValidateFacingDirectionRejectsMissingWorldPosition()
    {
        CoopCommanderFacingOrderDecision decision =
            CoopCommanderFacingOrderContract.Evaluate(
                isFacingEnemyActive: true,
                hasWorldPosition: false,
                isWorldPositionValid: false);

        Assert(decision == CoopCommanderFacingOrderDecision.Suppress,
            "A face-direction order without a world position must be suppressed.");
    }

    private static void ValidateFacingDirectionRejectsInvalidWorldPosition()
    {
        CoopCommanderFacingOrderDecision decision =
            CoopCommanderFacingOrderContract.Evaluate(
                isFacingEnemyActive: true,
                hasWorldPosition: true,
                isWorldPositionValid: false);

        Assert(decision == CoopCommanderFacingOrderDecision.Suppress,
            "A face-direction order with an invalid world position must be suppressed.");
    }

    private static void ValidateRemovedGeneralReleasesOwnership()
    {
        Assert(CoopCommanderDeathHandoffContract.ShouldReleaseRemovedAgentOwnership(
                isServer: true,
                hasMission: true,
                hasAgent: true,
                hasPlayableTeam: true,
                ownsGeneralRole: true,
                ownsPlayerOrderController: false,
                ownedFormationCount: 0),
            "A removed general must release team order ownership while its exact agent reference is still available.");
    }

    private static void ValidateRemovedCaptainReleasesOwnedFormation()
    {
        Assert(CoopCommanderDeathHandoffContract.ShouldReleaseRemovedAgentOwnership(
                isServer: true,
                hasMission: true,
                hasAgent: true,
                hasPlayableTeam: true,
                ownsGeneralRole: false,
                ownsPlayerOrderController: false,
                ownedFormationCount: 1),
            "A removed captain must release every formation still owned by that agent.");
    }

    private static void ValidateRemovedUnownedAgentDoesNotReleaseOwnership()
    {
        Assert(!CoopCommanderDeathHandoffContract.ShouldReleaseRemovedAgentOwnership(
                isServer: true,
                hasMission: true,
                hasAgent: true,
                hasPlayableTeam: true,
                ownsGeneralRole: false,
                ownsPlayerOrderController: false,
                ownedFormationCount: 0),
            "Removing an ordinary unowned troop must not change team order ownership.");
    }

    private static void ValidateSpectatorAgentDoesNotReleaseOwnership()
    {
        Assert(!CoopCommanderDeathHandoffContract.ShouldReleaseRemovedAgentOwnership(
                isServer: true,
                hasMission: true,
                hasAgent: true,
                hasPlayableTeam: false,
                ownsGeneralRole: true,
                ownsPlayerOrderController: true,
                ownedFormationCount: 1),
            "A spectator-side removal must not mutate a playable team's order ownership.");
    }

    private static void ValidateClientRemovalDoesNotReleaseOwnership()
    {
        Assert(!CoopCommanderDeathHandoffContract.ShouldReleaseRemovedAgentOwnership(
                isServer: false,
                hasMission: true,
                hasAgent: true,
                hasPlayableTeam: true,
                ownsGeneralRole: true,
                ownsPlayerOrderController: true,
                ownedFormationCount: 4),
            "Only the authoritative server may release commander ownership after agent removal.");
    }

    private static void ValidateFieldBattleReleaseIssuesCharge()
    {
        Assert(CoopCommanderDeathHandoffContract.ShouldIssueChargeOrder(
                useNativeExactSiegeFormationAi: false,
                activeFormationUnitCount: 35),
            "A released non-empty field-battle formation must receive the charge order.");
    }

    private static void ValidateExactSiegeReleasePreservesNativeAi()
    {
        Assert(!CoopCommanderDeathHandoffContract.ShouldIssueChargeOrder(
                useNativeExactSiegeFormationAi: true,
                activeFormationUnitCount: 35),
            "An exact siege formation must preserve native siege AI instead of receiving a forced charge order.");
    }

    private static void ValidateEmptyFormationDoesNotReceiveCharge()
    {
        Assert(!CoopCommanderDeathHandoffContract.ShouldIssueChargeOrder(
                useNativeExactSiegeFormationAi: false,
                activeFormationUnitCount: 0),
            "An empty released formation must not receive a charge order.");
    }

    private static void ValidateRemovedGeneralPreservesLivingCaptainFormation()
    {
        Assert(!CoopCommanderDeathHandoffContract.ShouldReleaseFormationOwnership(
                ownedByRemovedAgent: false,
                releasedGeneralOwnership: true,
                activeFormationUnitCount: 35,
                hasDifferentActivePlayerOwner: true),
            "Removing the general must preserve a populated formation owned by a different connected living captain.");
    }

    private static void ValidateRemovedGeneralReleasesUnownedFormation()
    {
        Assert(CoopCommanderDeathHandoffContract.ShouldReleaseFormationOwnership(
                ownedByRemovedAgent: false,
                releasedGeneralOwnership: true,
                activeFormationUnitCount: 35,
                hasDifferentActivePlayerOwner: false),
            "Removing the general must release every populated formation that has no active player owner.");
    }

    private static void ValidateRemovedGeneralReleasesDisconnectedCaptainFormation()
    {
        Assert(CoopCommanderDeathHandoffContract.ShouldReleaseFormationOwnership(
                ownedByRemovedAgent: false,
                releasedGeneralOwnership: true,
                activeFormationUnitCount: 35,
                hasDifferentActivePlayerOwner: false),
            "A disconnected or inactive captain must not leave its populated formation blocked after the general is removed.");
    }

    private static void ValidateRemovedCaptainReleasesItsEmptyFormation()
    {
        Assert(CoopCommanderDeathHandoffContract.ShouldReleaseFormationOwnership(
                ownedByRemovedAgent: true,
                releasedGeneralOwnership: false,
                activeFormationUnitCount: 0,
                hasDifferentActivePlayerOwner: false),
            "Removing a captain must clear its stale ownership even when the owned formation is empty.");
    }

    private static void ValidateUnrelatedRemovalPreservesUnownedFormation()
    {
        Assert(!CoopCommanderDeathHandoffContract.ShouldReleaseFormationOwnership(
                ownedByRemovedAgent: false,
                releasedGeneralOwnership: false,
                activeFormationUnitCount: 35,
                hasDifferentActivePlayerOwner: false),
            "Removing an unrelated agent must not mutate an unowned formation.");
    }

    private static void ValidateMountedHeroInitialMissingLinkRequestsRepair()
    {
        Assert(CoopMountedHeroMountLinkContract.Evaluate(
                isClient: true,
                snapshotExpectsMount: true,
                trackedMountAgentIndex: 11,
                liveMountAgentIndex: -1,
                hasVerifiedLiveMountLink: false) == CoopMountedHeroMountLinkDecision.RepairInitialLink,
            "A mounted hero whose initial live mount link has never appeared must remain eligible for initial repair.");
    }

    private static void ValidateMountedHeroVerifiedLinkPreservesRuntimeDismount()
    {
        Assert(CoopMountedHeroMountLinkContract.Evaluate(
                isClient: true,
                snapshotExpectsMount: true,
                trackedMountAgentIndex: 11,
                liveMountAgentIndex: -1,
                hasVerifiedLiveMountLink: true) == CoopMountedHeroMountLinkDecision.PreserveRuntimeDismount,
            "A hero who had a verified mount link must remain dismounted when the authoritative runtime removes that link.");
    }

    private static void ValidateMountedHeroMountDeathPreservesRuntimeDismount()
    {
        Assert(CoopMountedHeroMountLinkContract.Evaluate(
                isClient: true,
                snapshotExpectsMount: true,
                trackedMountAgentIndex: 67,
                liveMountAgentIndex: -1,
                hasVerifiedLiveMountLink: true) == CoopMountedHeroMountLinkDecision.PreserveRuntimeDismount,
            "Losing a previously verified mount after its death must not reattach the rider through the initial repair path.");
    }

    private static void ValidateMountedHeroRemountVerifiesLiveLink()
    {
        Assert(CoopMountedHeroMountLinkContract.Evaluate(
                isClient: true,
                snapshotExpectsMount: true,
                trackedMountAgentIndex: -1,
                liveMountAgentIndex: 11,
                hasVerifiedLiveMountLink: true) == CoopMountedHeroMountLinkDecision.LinkVerified,
            "Remounting must verify the current live mount even after the previous tracked link was cleared.");
    }

    private static void ValidateMountedHeroMountSwapVerifiesNewLiveLink()
    {
        Assert(CoopMountedHeroMountLinkContract.Evaluate(
                isClient: true,
                snapshotExpectsMount: true,
                trackedMountAgentIndex: 11,
                liveMountAgentIndex: 42,
                hasVerifiedLiveMountLink: true) == CoopMountedHeroMountLinkDecision.LinkVerified,
            "Switching horses must accept the new authoritative live mount instead of restoring the old tracked mount.");
    }

    private static void ValidateMountedHeroWithoutTrackedMountDoesNotRepair()
    {
        Assert(CoopMountedHeroMountLinkContract.Evaluate(
                isClient: true,
                snapshotExpectsMount: true,
                trackedMountAgentIndex: -1,
                liveMountAgentIndex: -1,
                hasVerifiedLiveMountLink: false) == CoopMountedHeroMountLinkDecision.NotRequired,
            "A mount repair must not run before the authoritative payload identifies the expected mount agent.");
    }

    private static void ValidateMissingCommanderAgentDefersPresentationReplacement()
    {
        CoopCommanderDeploymentReadiness readiness =
            CoopCommanderDeploymentReadinessContract.EvaluatePrerequisites(
                hasMission: true,
                hasSide: true,
                isVillageBoundaryReady: true,
                hasTeam: true,
                hasBannerBearerLogic: true,
                hasOrderController: true,
                hasCommanderEntry: true,
                hasCommanderAgent: false);

        Assert(readiness == CoopCommanderDeploymentReadiness.WaitingForCommanderAgent,
            "A commander entry whose live agent has not arrived must remain a transient wait.");
        Assert(CoopCommanderDeploymentReadinessContract.IsTransientWait(readiness),
            "A missing live commander agent must be retried on a later refresh.");
        Assert(!CoopCommanderDeploymentReadinessContract.ShouldReplaceCurrentPresentation(readiness),
            "A transient commander-agent wait must preserve the current usable selection presentation.");
    }

    private static void ValidateMissingCommanderEntryDefersPresentationReplacement()
    {
        CoopCommanderDeploymentReadiness readiness =
            CoopCommanderDeploymentReadinessContract.EvaluatePrerequisites(
                hasMission: true,
                hasSide: true,
                isVillageBoundaryReady: true,
                hasTeam: true,
                hasBannerBearerLogic: true,
                hasOrderController: true,
                hasCommanderEntry: false,
                hasCommanderAgent: false);

        Assert(readiness == CoopCommanderDeploymentReadiness.WaitingForCommanderEntry,
            "The UI must wait for the authoritative commander entry before looking for its agent.");
        Assert(!CoopCommanderDeploymentReadinessContract.ShouldReplaceCurrentPresentation(readiness),
            "A missing commander entry must not destroy the current selection presentation.");
    }

    private static void ValidateReadyCommanderAllowsPresentationReplacement()
    {
        CoopCommanderDeploymentReadiness readiness =
            CoopCommanderDeploymentReadinessContract.EvaluatePrerequisites(
                hasMission: true,
                hasSide: true,
                isVillageBoundaryReady: true,
                hasTeam: true,
                hasBannerBearerLogic: true,
                hasOrderController: true,
                hasCommanderEntry: true,
                hasCommanderAgent: true);

        Assert(readiness == CoopCommanderDeploymentReadiness.Ready,
            "All commander deployment prerequisites must produce the ready state.");
        Assert(CoopCommanderDeploymentReadinessContract.ShouldReplaceCurrentPresentation(readiness),
            "The current selection presentation may be replaced only after commander readiness is complete.");
    }

    private static void ValidateIncompleteCommanderArmyDefersPresentationReplacement()
    {
        CoopCommanderDeploymentReadiness readiness =
            CoopCommanderDeploymentReadinessContract.EvaluateArmy(
                formationsWithUnits: 8,
                selectableFormationsWithUnits: 0,
                physicalClassUnitCount: 0);

        Assert(readiness == CoopCommanderDeploymentReadiness.WaitingForCommanderArmy,
            "The commander UI must wait while formations exist but their selectable agents are not materialized.");
        Assert(CoopCommanderDeploymentReadinessContract.IsTransientWait(readiness),
            "An incomplete commander army must be retried after materialization advances.");
        Assert(!CoopCommanderDeploymentReadinessContract.ShouldReplaceCurrentPresentation(readiness),
            "An incomplete commander army must preserve the current selection presentation.");
    }

    private static void ValidateCommanderReadinessRetryCanSucceed()
    {
        CoopCommanderDeploymentReadiness firstAttempt =
            CoopCommanderDeploymentReadinessContract.EvaluatePrerequisites(
                hasMission: true,
                hasSide: true,
                isVillageBoundaryReady: true,
                hasTeam: true,
                hasBannerBearerLogic: true,
                hasOrderController: true,
                hasCommanderEntry: true,
                hasCommanderAgent: false);
        CoopCommanderDeploymentReadiness retryAttempt =
            CoopCommanderDeploymentReadinessContract.EvaluatePrerequisites(
                hasMission: true,
                hasSide: true,
                isVillageBoundaryReady: true,
                hasTeam: true,
                hasBannerBearerLogic: true,
                hasOrderController: true,
                hasCommanderEntry: true,
                hasCommanderAgent: true);

        Assert(!CoopCommanderDeploymentReadinessContract.ShouldReplaceCurrentPresentation(firstAttempt) &&
               CoopCommanderDeploymentReadinessContract.ShouldReplaceCurrentPresentation(retryAttempt),
            "A later refresh must enter commander deployment after the authoritative agent arrives.");
    }

    private static void ValidateMissingRequiredCommanderBehaviorIsHardFailure()
    {
        CoopCommanderDeploymentReadiness readiness =
            CoopCommanderDeploymentReadinessContract.EvaluatePrerequisites(
                hasMission: true,
                hasSide: true,
                isVillageBoundaryReady: true,
                hasTeam: true,
                hasBannerBearerLogic: false,
                hasOrderController: true,
                hasCommanderEntry: true,
                hasCommanderAgent: true);

        Assert(readiness == CoopCommanderDeploymentReadiness.MissingRequiredBannerBearerLogic,
            "A missing required commander mission behavior must retain its precise failure reason.");
        Assert(!CoopCommanderDeploymentReadinessContract.IsTransientWait(readiness),
            "A required mission behavior missing after battle readiness must remain a hard configuration failure.");
    }

    private static void ValidateUnitSelectionSearchContract()
    {
        Assert(CoopUnitSelectionSearchContract.MatchesDisplayName("VVS", string.Empty),
            "An empty unit search must keep every fighter visible.");
        Assert(CoopUnitSelectionSearchContract.MatchesDisplayName("Battanian Fian Champion", "fian"),
            "A unit search must match a partial display name.");
        Assert(CoopUnitSelectionSearchContract.MatchesDisplayName("VVS Hero", "vvs HERO"),
            "A unit search must ignore letter casing.");
        Assert(CoopUnitSelectionSearchContract.MatchesDisplayName("Князь Альдар", "альд"),
            "A unit search must support partial Cyrillic hero names.");
        Assert(CoopUnitSelectionSearchContract.MatchesDisplayName("Player AC", "  player ac  "),
            "A unit search must trim surrounding whitespace.");
        Assert(!CoopUnitSelectionSearchContract.MatchesDisplayName("VVS Hero", "XCTwnik"),
            "A non-matching fighter must be hidden.");
        Assert(CoopUnitSelectionSearchContract.MatchesDisplayName("VVS Hero", "   ") &&
               CoopUnitSelectionSearchContract.MatchesDisplayName("Player AC", "   "),
            "Clearing the search must restore the complete unit list.");
    }

    private static void ValidateWeaponRuntimeWaitsForSnapshot()
    {
        CoopClientWeaponRuntimeSafetyResult result =
            CoopClientWeaponRuntimeSafetyContract.Evaluate(
                isCoopClientContext: true,
                snapshotReady: false,
                hasDeferredAgentBootstrap: true,
                agentExists: false,
                agentActive: false,
                requestTargetsWeaponSlot: true,
                requestedSlotOccupied: false,
                validateUsageIndex: true,
                usageCatalogReadable: false,
                requestedUsageIndex: 1,
                usageCount: 0);

        Assert(result.Decision == CoopClientWeaponRuntimeSafetyDecision.Defer,
            "A strict hero weapon message must wait while its exact snapshot and agent bootstrap are pending.");
    }

    private static void ValidatePossessedHeroEmptyWeaponSlotIsSuppressed()
    {
        CoopClientWeaponRuntimeSafetyResult result =
            CoopClientWeaponRuntimeSafetyContract.Evaluate(
                isCoopClientContext: true,
                snapshotReady: true,
                hasDeferredAgentBootstrap: false,
                agentExists: true,
                agentActive: true,
                requestTargetsWeaponSlot: true,
                requestedSlotOccupied: false,
                validateUsageIndex: true,
                usageCatalogReadable: false,
                requestedUsageIndex: 1,
                usageCount: 0);

        Assert(result.Decision == CoopClientWeaponRuntimeSafetyDecision.Suppress,
            "A possessed hero must never enter native wield code when the requested crafted weapon slot is empty.");
    }

    private static void ValidateCraftedThrowingAxeUsageIsAllowed()
    {
        CoopClientWeaponRuntimeSafetyResult result =
            CoopClientWeaponRuntimeSafetyContract.Evaluate(
                isCoopClientContext: true,
                snapshotReady: true,
                hasDeferredAgentBootstrap: false,
                agentExists: true,
                agentActive: true,
                requestTargetsWeaponSlot: true,
                requestedSlotOccupied: true,
                validateUsageIndex: true,
                usageCatalogReadable: true,
                requestedUsageIndex: 1,
                usageCount: 2);

        Assert(result.Decision == CoopClientWeaponRuntimeSafetyDecision.Allow,
            "A materialized crafted throwing axe must allow its valid throwing usage before native wield.");
    }

    private static void ValidateInvalidCraftedWeaponUsageIsSuppressed()
    {
        CoopClientWeaponRuntimeSafetyResult result =
            CoopClientWeaponRuntimeSafetyContract.Evaluate(
                isCoopClientContext: true,
                snapshotReady: true,
                hasDeferredAgentBootstrap: false,
                agentExists: true,
                agentActive: true,
                requestTargetsWeaponSlot: true,
                requestedSlotOccupied: true,
                validateUsageIndex: true,
                usageCatalogReadable: true,
                requestedUsageIndex: 1,
                usageCount: 1);

        Assert(result.Decision == CoopClientWeaponRuntimeSafetyDecision.Suppress,
            "An out-of-range crafted weapon usage must be rejected before camera or network native code can read it.");
    }

    private static void ValidateWeaponRuntimeContractDoesNotAffectNonCoopTraffic()
    {
        CoopClientWeaponRuntimeSafetyResult result =
            CoopClientWeaponRuntimeSafetyContract.Evaluate(
                isCoopClientContext: false,
                snapshotReady: false,
                hasDeferredAgentBootstrap: false,
                agentExists: false,
                agentActive: false,
                requestTargetsWeaponSlot: true,
                requestedSlotOccupied: false,
                validateUsageIndex: true,
                usageCatalogReadable: false,
                requestedUsageIndex: 99,
                usageCount: 0);

        Assert(result.Decision == CoopClientWeaponRuntimeSafetyDecision.Allow,
            "The coop weapon safety contract must not intercept unrelated vanilla multiplayer traffic.");
    }

    private static void ValidateExactHeroAgentCapabilityFlagMapping()
    {
        Assert(
            CoopExactHeroAgentCapabilityFlagContract.ResolveDesiredFlagBits(new[] { "BowHorseMaster" }) ==
            CoopExactHeroAgentCapabilityFlagContract.CanUseAllBowsMountedBit,
            "BowHorseMaster must restore the exact hero's mounted bow capability flag.");
        Assert(
            CoopExactHeroAgentCapabilityFlagContract.ResolveDesiredFlagBits(new[] { "CrossbowMountedCrossbowman" }) ==
            CoopExactHeroAgentCapabilityFlagContract.CanReloadAllXBowsMountedBit,
            "CrossbowMountedCrossbowman must restore the exact hero's mounted crossbow reload capability flag.");
        Assert(
            CoopExactHeroAgentCapabilityFlagContract.ResolveDesiredFlagBits(new[] { "TwoHandedProjectileDeflection" }) ==
            CoopExactHeroAgentCapabilityFlagContract.CanDeflectArrowsWithTwoHandedWeaponBit,
            "TwoHandedProjectileDeflection must restore the exact hero's projectile deflection capability flag.");

        int expectedCombinedFlags =
            CoopExactHeroAgentCapabilityFlagContract.CanUseAllBowsMountedBit |
            CoopExactHeroAgentCapabilityFlagContract.CanReloadAllXBowsMountedBit |
            CoopExactHeroAgentCapabilityFlagContract.CanDeflectArrowsWithTwoHandedWeaponBit;
        int combinedFlags = CoopExactHeroAgentCapabilityFlagContract.ResolveDesiredFlagBits(
            new[]
            {
                "BowHorseMaster",
                "CrossbowMountedCrossbowman",
                "TwoHandedProjectileDeflection"
            });

        Assert(combinedFlags == expectedCombinedFlags,
            "The exact hero capability contract must combine all supported campaign perk flags.");
        Assert(
            CoopExactHeroAgentCapabilityFlagContract.ResolveDesiredFlagBits(
                new[] { "crossbowmountedcrossbowman" }) ==
            CoopExactHeroAgentCapabilityFlagContract.CanReloadAllXBowsMountedBit,
            "Exact hero capability perk matching must be case-insensitive.");
        Assert(
            CoopExactHeroAgentCapabilityFlagContract.ResolveDesiredFlagBits(new[] { "UnknownPerk" }) == 0,
            "Unknown campaign perks must not add agent capability flags.");
    }

    private static void ValidateExactHeroAgentCapabilityFlagsPreserveExistingFlags()
    {
        const int existingFlags = 0x8 | 0x200;
        int mergedFlags = CoopExactHeroAgentCapabilityFlagContract.MergeWithCurrentFlagBits(
            existingFlags,
            new[] { "CrossbowMountedCrossbowman" });

        Assert((mergedFlags & existingFlags) == existingFlags,
            "Applying an exact hero capability must preserve every existing agent flag.");
        Assert(
            (mergedFlags & CoopExactHeroAgentCapabilityFlagContract.CanReloadAllXBowsMountedBit) != 0,
            "Applying the mounted crossbow perk must add its missing agent flag.");
    }

    private static void ValidateClientExactHeroCapabilityApplyOrder()
    {
        string source = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "Mission", "CoopMissionBehaviors.cs"));

        const string strictMethodSignature =
            "internal static bool TryApplyStrictExactHeroLocalInitialWield";
        int strictMethodStart = source.IndexOf(strictMethodSignature, StringComparison.Ordinal);
        int strictMethodEnd = source.IndexOf(
            "public static bool TryResolveExactDisplayNameForAgent",
            strictMethodStart,
            StringComparison.Ordinal);
        Assert(strictMethodStart >= 0 && strictMethodEnd > strictMethodStart,
            "The strict exact hero local initial wield method must remain available for source-contract validation.");

        string strictMethodBody = source.Substring(strictMethodStart, strictMethodEnd - strictMethodStart);
        int capabilityApplyIndex = strictMethodBody.IndexOf(
            "TryApplyExactCampaignHeroFlags(agent, entryState",
            StringComparison.Ordinal);
        int liveWeaponExitIndex = strictMethodBody.IndexOf(
            "server-authoritative-live-weapons",
            StringComparison.Ordinal);
        Assert(
            capabilityApplyIndex >= 0 &&
            liveWeaponExitIndex >= 0 &&
            capabilityApplyIndex < liveWeaponExitIndex,
            "Client exact hero capability flags must be applied before the live-weapon early exit.");

        const string clientProfileSignature =
            "private static string TryApplyClientLocalCombatProfile";
        int clientProfileStart = source.IndexOf(clientProfileSignature, StringComparison.Ordinal);
        int clientProfileEnd = source.IndexOf(
            "private static int TryAssignExactCampaignCommanders",
            clientProfileStart,
            StringComparison.Ordinal);
        Assert(clientProfileStart >= 0 && clientProfileEnd > clientProfileStart,
            "The client-local combat profile method must remain available for source-contract validation.");

        string clientProfileBody = source.Substring(
            clientProfileStart,
            clientProfileEnd - clientProfileStart);
        Assert(
            clientProfileBody.IndexOf(
                "TryApplyExactCampaignHeroFlags(agent, entryState",
                StringComparison.Ordinal) >= 0,
            "The client-local combat profile must restore exact campaign hero capability flags.");
    }

    private static void ValidateStrictExactHeroUsesAuthoritativeCreateAgentMissionEquipment()
    {
        string source = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "Patches", "BattleMapSpawnHandoffPatch.cs"));

        const string strictAdapterSignature =
            "private static bool TryHandleStrictExactHeroCreateAgentViaContract";
        int strictAdapterStart = source.IndexOf(strictAdapterSignature, StringComparison.Ordinal);
        int strictAdapterEnd = source.IndexOf(
            "private static bool TryHandleExactSiegeTroopCreateAgentViaSnapshot",
            strictAdapterStart,
            StringComparison.Ordinal);
        Assert(strictAdapterStart >= 0 && strictAdapterEnd > strictAdapterStart,
            "The strict exact hero CreateAgent adapter must remain available for source-contract validation.");

        string strictAdapterBody = source.Substring(
            strictAdapterStart,
            strictAdapterEnd - strictAdapterStart);
        int authoritativeResolveIndex = strictAdapterBody.IndexOf(
            "TryResolveStrictExactHeroCreateAgentAuthoritativeMissionEquipment(",
            StringComparison.Ordinal);
        int missionEquipmentApplyIndex = strictAdapterBody.IndexOf(
            ".MissionEquipment(createTimeMissionEquipment)",
            StringComparison.Ordinal);
        Assert(
            authoritativeResolveIndex >= 0 &&
            missionEquipmentApplyIndex > authoritativeResolveIndex,
            "The strict exact hero adapter must resolve and apply the authoritative CreateAgent mission equipment.");

        const string resolverSignature =
            "private static bool TryResolveStrictExactHeroCreateAgentAuthoritativeMissionEquipment";
        int resolverStart = source.IndexOf(resolverSignature, StringComparison.Ordinal);
        int resolverEnd = source.IndexOf(
            "private static Banner ResolveStrictExactHeroCreateAgentBanner",
            resolverStart,
            StringComparison.Ordinal);
        Assert(resolverStart >= 0 && resolverEnd > resolverStart,
            "The authoritative mission-equipment resolver must remain available for source-contract validation.");

        string resolverBody = source.Substring(resolverStart, resolverEnd - resolverStart);
        Assert(
            resolverBody.IndexOf(
                "authoritativeMissionEquipment = createAgent?.MissionEquipment;",
                StringComparison.Ordinal) >= 0,
            "Mutable weapon runtime state must come directly from the server-authoritative CreateAgent payload.");
        Assert(
            resolverBody.IndexOf("return exactMissionEquipment", StringComparison.Ordinal) < 0 &&
            resolverBody.IndexOf("authoritativeMissionEquipment = expectedMissionEquipment", StringComparison.Ordinal) < 0,
            "The exact contract mission equipment must never replace the authoritative CreateAgent runtime state.");
    }

    private static void ValidateStrictExactHeroRejectsIncompatibleMissionEquipment()
    {
        string source = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "Patches", "BattleMapSpawnHandoffPatch.cs"));

        const string resolverSignature =
            "private static bool TryResolveStrictExactHeroCreateAgentAuthoritativeMissionEquipment";
        int resolverStart = source.IndexOf(resolverSignature, StringComparison.Ordinal);
        int resolverEnd = source.IndexOf(
            "private static Banner ResolveStrictExactHeroCreateAgentBanner",
            resolverStart,
            StringComparison.Ordinal);
        Assert(resolverStart >= 0 && resolverEnd > resolverStart,
            "The authoritative mission-equipment resolver must remain available for compatibility validation.");

        string resolverBody = source.Substring(resolverStart, resolverEnd - resolverStart);
        Assert(
            resolverBody.IndexOf("weapon-slot-presence-mismatch", StringComparison.Ordinal) >= 0 &&
            resolverBody.IndexOf("weapon-slot-item-mismatch", StringComparison.Ordinal) >= 0 &&
            resolverBody.IndexOf("weapon-slot-modifier-mismatch", StringComparison.Ordinal) >= 0 &&
            resolverBody.IndexOf("weapon-slot-usage-mismatch", StringComparison.Ordinal) >= 0,
            "The strict exact adapter must reject slot, item, modifier, and usage mismatches before mixing sources.");
        Assert(
            resolverBody.IndexOf("authoritativeMissionEquipment = null;", StringComparison.Ordinal) >= 0,
            "An incompatible CreateAgent payload must fail closed instead of exposing mixed weapon state.");
    }

    private static void ValidatePossessionDoesNotInjectWeaponRuntimeState()
    {
        string source = File.ReadAllText(
            Path.Combine(FindRepositoryRoot(), "Mission", "CoopMissionBehaviors.cs"));

        Assert(
            source.IndexOf(
                "TrySendExactHeroPossessionCrossbowRuntimeStateToPeer",
                StringComparison.Ordinal) < 0,
            "Possession must not use a custom crossbow runtime-state synchronization helper.");

        AssertPossessionPathDoesNotInjectWeaponRuntimeState(
            source,
            "private static bool TryReplaceMaterializedBotWithPlayer",
            "private static string ArmMaterializedPossessionProtection",
            "The generic materialized possession path");
        AssertPossessionPathDoesNotInjectWeaponRuntimeState(
            source,
            "private static bool TryBindMaterializedBotWithPlayerForSiegeRespawn",
            "private static RosterEntryState ResolveMaterializedEntryStateForPossessedAgent",
            "The manual siege possession path");
        AssertPossessionPathDoesNotInjectWeaponRuntimeState(
            source,
            "private static bool TryReclaimPeerAgentControlFromAi",
            "private static void TryRollbackFailedAgentReclaim",
            "The AI reclaim possession path");
    }

    private static void AssertPossessionPathDoesNotInjectWeaponRuntimeState(
        string source,
        string methodSignature,
        string followingMethodSignature,
        string pathName)
    {
        int methodStart = source.IndexOf(methodSignature, StringComparison.Ordinal);
        int methodEnd = source.IndexOf(
            followingMethodSignature,
            methodStart,
            StringComparison.Ordinal);
        Assert(methodStart >= 0 && methodEnd > methodStart,
            pathName + " must remain available for source-contract validation.");

        string methodBody = source.Substring(methodStart, methodEnd - methodStart);
        Assert(
            methodBody.IndexOf("SetWeaponNetworkData", StringComparison.Ordinal) < 0 &&
            methodBody.IndexOf("SetWeaponAmmoData", StringComparison.Ordinal) < 0 &&
            methodBody.IndexOf("SetWeaponReloadPhase", StringComparison.Ordinal) < 0,
            pathName + " must preserve Bannerlord's authoritative weapon state without manual injection.");
    }

    private static void ValidateVillageSceneSuffixRouting()
    {
        string root = FindRepositoryRoot();
        string classifier = File.ReadAllText(Path.Combine(root, "Infrastructure", "SceneRuntimeClassifier.cs"));
        Assert(classifier.Contains("sceneName.EndsWith(\"_village\", StringComparison.OrdinalIgnoreCase)"),
            "Native battania_village must retain village scene routing instead of field map-patch fallback.");
        string detector = File.ReadAllText(Path.Combine(root, "Campaign", "BattleDetector.cs"));
        Assert(detector.Contains("SceneRuntimeClassifier.IsVillageBattleScene(missionSceneName)") &&
            detector.Contains("context.Source = \"mission-scene-village\""),
            "Campaign selection must use the shared village classifier.");
        Assert(classifier.Contains("return IsVillageBattleScene(sceneName);"),
            "Village scene level selection must share the corrected classification.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
