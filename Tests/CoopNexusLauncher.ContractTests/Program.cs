using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

// Runs the Nexus launcher (Nexus/Warhost.cmd) against a stand-in game: a copy
// of this program named Bannerlord.exe that follows a written plan instead of
// starting the game. The real launcher text is executed by cmd.exe unchanged.
internal static class Program
{
    private const string PlanVariable = "WARHOST_FAKE_GAME_PLAN";
    private const string BaseJoin = "/multiplayer _MODULES_*Native*SandBoxCore*Sandbox*Multiplayer*CoopSpectatorMapResources*CoopSpectator*_MODULES_";
    private const string NavalJoin = "/multiplayer _MODULES_*Native*SandBoxCore*Sandbox*Multiplayer*CoopSpectatorNavalCatalog*CoopSpectatorMapResources*CoopSpectator*NavalDLC*_MODULES_";
    private const string PrepareStart = "/multiplayer _MODULES_*Native*SandBoxCore*Sandbox*Multiplayer*CoopSpectator*_MODULES_";

    private static int Main(string[] args)
    {
        if (string.Equals(Path.GetFileNameWithoutExtension(Environment.ProcessPath), "Bannerlord", StringComparison.OrdinalIgnoreCase))
            return RunFakeGame(args);

        string testRoot = Path.Combine(Path.GetTempPath(), "CoopNexusLauncher.ContractTests", Guid.NewGuid().ToString("N"));
        try
        {
            FreshInstallPreparesOnceThenPlays(Path.Combine(testRoot, "1"));
            PreparedInstallPlaysAtOnce(Path.Combine(testRoot, "2"));
            OutdatedResourcesArePreparedAgain(Path.Combine(testRoot, "3"));
            FailedPreparationExplainsWhatToDo(Path.Combine(testRoot, "4"));
            SilentGameExitIsReported(Path.Combine(testRoot, "5"));
            ResourcesStillOutdatedStopTheLoop(Path.Combine(testRoot, "6"));
            MissingWarSailsIsRefused(Path.Combine(testRoot, "7"));
            HostStartNeedsNoPreparation(Path.Combine(testRoot, "8"));
            GameExitCodeIsReported(Path.Combine(testRoot, "9"));
            Console.WriteLine("CoopNexusLauncher contract tests passed.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
        finally
        {
            try { if (Directory.Exists(testRoot)) Directory.Delete(testRoot, true); } catch (IOException) { }
        }
    }

    // ---- stand-in game -------------------------------------------------

    // Plan folder: "plan.txt" holds one line per start, "state;exitCode;action".
    // state: prepared | stale | failed|detail | none. action: build | cache | -.
    private static int RunFakeGame(string[] args)
    {
        string plan = Environment.GetEnvironmentVariable(PlanVariable);
        string calls = Path.Combine(plan, "calls.log");
        int index = File.Exists(calls) ? File.ReadAllLines(calls).Length : 0;
        string result = Environment.GetEnvironmentVariable("COOPSPECTATOR_LAUNCH_RESULT") ?? "";
        File.AppendAllText(calls,
            "prepare=" + Environment.GetEnvironmentVariable("COOPSPECTATOR_PREPARE") +
            ";result=" + (result.Length != 0 && Path.GetFileName(result).StartsWith("CoopWarhost_launch_", StringComparison.Ordinal) &&
                !File.Exists(result) ? "fresh" : "unexpected") +
            ";root=" + Environment.GetEnvironmentVariable("BANNERLORD_GAME_ROOT") +
            ";cwd=" + Environment.CurrentDirectory +
            ";cache=" + Directory.Exists(CachePath(Environment.GetEnvironmentVariable("ProgramData"))) +
            ";args=" + string.Join(" ", args) + "\n");
        string[] steps = File.ReadAllLines(Path.Combine(plan, "plan.txt"));
        if (index >= steps.Length) return 99;
        string[] step = steps[index].Split(';');
        string gameRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", ".."));
        if (step[2] == "build")
        {
            foreach (string module in new[] { "CoopSpectatorMapResources", "CoopSpectatorNavalCatalog" })
            {
                Directory.CreateDirectory(Path.Combine(gameRoot, "Modules", module));
                File.WriteAllText(Path.Combine(gameRoot, "Modules", module, "SubModule.xml"), "<Module/>");
            }
        }
        if (step[2] == "cache")
        {
            string cache = CachePath(Environment.GetEnvironmentVariable("ProgramData"));
            Directory.CreateDirectory(cache);
            File.WriteAllText(Path.Combine(cache, "shader_mapping.bin"), "created-by-fake-game");
        }
        if (step[0] != "none") File.WriteAllText(result, step[0] + "\r\n", new ASCIIEncoding());
        return int.Parse(step[1]);
    }

    private static string CachePath(string programData) =>
        Path.Combine(programData, "Mount and Blade II Bannerlord", "Shaders", "CoreShaders", "D3D11");

    // ---- scenarios -----------------------------------------------------

    private static void FreshInstallPreparesOnceThenPlays(string root)
    {
        var run = Launch(root, "3", helpers: false, naval: false, "prepared;-1;build", "none;0;cache");
        Assert(run.ExitCode == 0, "A fresh install must end with the game's own exit code 0. " + run.Describe());
        Assert(run.Calls.Length == 2, "A fresh install starts the game twice. " + run.Describe());
        Assert(run.Calls[0].Contains("prepare=Base;result=fresh;") && run.Calls[0].EndsWith(";args=" + PrepareStart, StringComparison.Ordinal),
            "The first start is the preparation start without the resource modules. " + run.Describe());
        Assert(run.Calls[1].Contains("prepare=;result=fresh;") && run.Calls[1].EndsWith(";args=" + BaseJoin, StringComparison.Ordinal),
            "The second start joins with the full base module list and no preparation request. " + run.Describe());
        Assert(run.Calls[1].Contains(";cache=False;"), "The shader cache is emptied before the game is played. " + run.Describe());
        Assert(!Directory.Exists(CachePath(run.ProgramData)), "The shader cache is emptied after the game was played. " + run.Describe());
        Assert(run.Calls.All(call => call.Contains(";root=" + run.GameRoot + ";cwd=" + Path.Combine(run.GameRoot, "bin", "Win64_Shipping_Client") + ";")),
            "The game starts in its binary folder and learns the game root. " + run.Describe());
        Assert(Directory.GetFiles(run.Temp).Length == 0, "No launch result file is left behind. " + run.Describe());
        Assert(run.Output.Contains("Preparing campaign resources."), "The player is told why the game window opens twice. " + run.Describe());
    }

    private static void PreparedInstallPlaysAtOnce(string root)
    {
        var run = Launch(root, "4", helpers: true, naval: true, "none;0;-");
        Assert(run.ExitCode == 0 && run.Calls.Length == 1 && run.Calls[0].Contains("prepare=;") &&
            run.Calls[0].EndsWith(";args=" + NavalJoin, StringComparison.Ordinal),
            "A prepared War Sails install starts the game once with the naval module list. " + run.Describe());
        Assert(run.Calls[0].Contains(";cache=False;"), "The shader cache is emptied before the game is played. " + run.Describe());
        Assert(!run.Output.Contains("Preparing campaign resources."), "No preparation is announced when none runs. " + run.Describe());
    }

    private static void OutdatedResourcesArePreparedAgain(string root)
    {
        var run = Launch(root, "3", helpers: true, naval: false, "stale;-1;-", "prepared;-1;-", "none;0;-");
        Assert(run.ExitCode == 0 && run.Calls.Length == 3, "Outdated resources cost one preparation start and one more start. " + run.Describe());
        Assert(run.Calls[0].Contains("prepare=;") && run.Calls[0].EndsWith(";args=" + BaseJoin, StringComparison.Ordinal) &&
            run.Calls[1].Contains("prepare=Base;") && run.Calls[1].EndsWith(";args=" + PrepareStart, StringComparison.Ordinal) &&
            run.Calls[2].Contains("prepare=;") && run.Calls[2].EndsWith(";args=" + BaseJoin, StringComparison.Ordinal),
            "Play, prepare, play: in this order and with the right module lists. " + run.Describe());
        Assert(!run.Output.Contains("Bannerlord exited with code"), "The mod's own early exit is not shown as a game failure. " + run.Describe());
    }

    private static void FailedPreparationExplainsWhatToDo(string root)
    {
        var run = Launch(root, "4", helpers: false, naval: true,
            "failed|Another Bannerlord multiplayer client is running. Close it and start Warhost.cmd again.;-1;-");
        Assert(run.ExitCode == 1 && run.Calls.Length == 1 && run.Calls[0].Contains("prepare=Naval;"),
            "A failed preparation does not start the game. " + run.Describe());
        Assert(run.Output.Contains("[ERROR] Campaign resources could not be prepared. The game was not started.") &&
            run.Output.Contains("Reason: Another Bannerlord multiplayer client is running. Close it and start Warhost.cmd again.") &&
            run.Output.Contains("What to do: close every running copy of Bannerlord, verify the game files in Steam, then start Warhost.cmd again."),
            "A failed preparation shows the mod's reason and what to do. " + run.Describe());
    }

    private static void SilentGameExitIsReported(string root)
    {
        var run = Launch(root, "3", helpers: false, naval: false, "none;-1;-");
        Assert(run.ExitCode == 1 && run.Calls.Length == 1 &&
            run.Output.Contains("The game closed before the mod reported a result. Check that Steam is running and that the mod is installed completely."),
            "A preparation start that reports nothing is explained. " + run.Describe());
    }

    private static void ResourcesStillOutdatedStopTheLoop(string root)
    {
        var run = Launch(root, "3", helpers: true, naval: false, "stale;-1;-", "prepared;-1;-", "stale;-1;-", "none;0;-");
        Assert(run.ExitCode == 1 && run.Calls.Length == 3 &&
            run.Output.Contains("Reason: The campaign resources are still out of date after their preparation."),
            "Resources that stay outdated stop after one preparation instead of looping. " + run.Describe());
    }

    private static void MissingWarSailsIsRefused(string root)
    {
        var run = Launch(root, "4", helpers: true, naval: false, "none;0;-");
        Assert(run.ExitCode == 1 && run.Calls.Length == 0 && run.Output.Contains("[ERROR] War Sails is not installed in"),
            "War Sails cannot be joined without War Sails. " + run.Describe());
    }

    private static void HostStartNeedsNoPreparation(string root)
    {
        var run = Launch(root, "2", helpers: false, naval: true, "none;0;-");
        Assert(run.ExitCode == 0 && run.Calls.Length == 1 && run.Calls[0].Contains("prepare=;") &&
            run.Calls[0].EndsWith(";args=/singleplayer _MODULES_*Native*SandBoxCore*CustomBattle*Sandbox*StoryMode*NavalDLC*Multiplayer*CoopSpectator*_MODULES_", StringComparison.Ordinal),
            "Hosting starts the campaign once, with Multiplayer and the mod as the last two modules. " + run.Describe());
        Assert(Directory.Exists(CachePath(run.ProgramData)), "Hosting leaves the shader cache alone. " + run.Describe());
    }

    private static void GameExitCodeIsReported(string root)
    {
        var run = Launch(root, "3", helpers: true, naval: false, "none;5;-");
        Assert(run.ExitCode == 5 && run.Calls.Length == 1 && run.Output.Contains("Bannerlord exited with code 5."),
            "A failed game run keeps its exit code and is reported. " + run.Describe());
    }

    // ---- harness -------------------------------------------------------

    private sealed class Run
    {
        public int ExitCode;
        public string Output = "";
        public string[] Calls = new string[0];
        public string GameRoot = "", ProgramData = "", Temp = "";
        public string Describe() => "Exit=" + ExitCode + " Calls=[" + string.Join(" || ", Calls) + "] Output=[" + Output + "]";
    }

    private static Run Launch(string root, string choice, bool helpers, bool naval, params string[] plan)
    {
        // The real game path holds a space, an ampersand and brackets.
        string gameRoot = Path.Combine(root, "Steam (x86)", "Mount & Blade II Bannerlord");
        string bin = Path.Combine(gameRoot, "bin", "Win64_Shipping_Client");
        string planRoot = Path.Combine(root, "plan");
        var run = new Run { GameRoot = gameRoot, ProgramData = Path.Combine(root, "Program Data"), Temp = Path.Combine(root, "Temp (user)") };
        foreach (string directory in new[] { bin, planRoot, run.Temp, CachePath(run.ProgramData),
            Path.Combine(gameRoot, "Modules", "Multiplayer"), Path.Combine(gameRoot, "Modules", "CoopSpectator", "bin", "Win64_Shipping_Client") })
            Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(CachePath(run.ProgramData), "old.sacx"), "old");
        File.WriteAllLines(Path.Combine(planRoot, "plan.txt"), plan);
        var modules = new List<string> { "Multiplayer", "CoopSpectator" };
        if (naval) modules.Add("NavalDLC");
        if (helpers) { modules.Add("CoopSpectatorMapResources"); modules.Add("CoopSpectatorNavalCatalog"); }
        foreach (string module in modules)
        {
            Directory.CreateDirectory(Path.Combine(gameRoot, "Modules", module));
            File.WriteAllText(Path.Combine(gameRoot, "Modules", module, "SubModule.xml"), "<Module/>");
        }
        foreach (string library in new[] { "CoopSpectator.dll", "0Harmony.dll" })
            File.WriteAllText(Path.Combine(gameRoot, "Modules", "CoopSpectator", "bin", "Win64_Shipping_Client", library), "");
        string self = Environment.ProcessPath;
        foreach (string file in Directory.GetFiles(AppContext.BaseDirectory))
        {
            string name = Path.GetFileName(file);
            if (string.Equals(file, self, StringComparison.OrdinalIgnoreCase)) name = "Bannerlord.exe";
            else if (name.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)) continue;
            File.Copy(file, Path.Combine(bin, name));
        }
        string launcher = Path.Combine(gameRoot, "Warhost.cmd");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Warhost.cmd"), launcher);

        var start = new ProcessStartInfo
        {
            FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe",
            Arguments = "/d /c \"\"" + launcher + "\" " + choice + "\"",
            WorkingDirectory = root,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        start.Environment["ProgramData"] = run.ProgramData;
        start.Environment["TEMP"] = run.Temp;
        start.Environment["TMP"] = run.Temp;
        start.Environment[PlanVariable] = planRoot;
        start.Environment.Remove("BANNERLORD_GAME_ROOT");
        start.Environment.Remove("COOPSPECTATOR_PREPARE");
        start.Environment.Remove("COOPSPECTATOR_LAUNCH_RESULT");
        var output = new StringBuilder();
        using (Process process = Process.Start(start) ?? throw new InvalidOperationException("cmd.exe did not start."))
        {
            process.OutputDataReceived += (_, e) => { if (e.Data != null) lock (output) output.AppendLine(e.Data); };
            process.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (output) output.AppendLine(e.Data); };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            process.StandardInput.Close(); // "pause" returns at once
            if (!process.WaitForExit(120000))
            {
                try { process.Kill(true); } catch (InvalidOperationException) { }
                throw new InvalidOperationException("The launcher did not finish. Output so far: " + output);
            }
            process.WaitForExit();
            run.ExitCode = process.ExitCode;
        }
        run.Output = output.ToString();
        string calls = Path.Combine(planRoot, "calls.log");
        // The host start is detached ("start"), so its record may come a moment later.
        for (int i = 0; i < 100 && choice != "3" && choice != "4" && !File.Exists(calls) && run.ExitCode == 0; i++) Thread.Sleep(100);
        Thread.Sleep(choice == "3" || choice == "4" ? 0 : 300);
        run.Calls = File.Exists(calls) ? File.ReadAllLines(calls) : new string[0];
        return run;
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
