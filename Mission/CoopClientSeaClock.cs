using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using CoopSpectator.Infrastructure;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.MissionBehaviors
{
    // Game client only. Moves this machine's waves to the dedicated server's sea clock.
    //
    // The engine moves a sea's waves by its tactical timer, and every machine counts that
    // timer on its own, so two machines show the same sea seconds apart. The dedicated
    // server computes its waves on the host's clock (CoopServerSeaWaves), so the host sees
    // ships sit on its waves. Every other player is told the server's sea clock
    // (CoopOpenSeaSeaClock) and must move its own waves to it, and the game has no setting
    // for that: the timer is engine-owned and mission time is derived from it.
    //
    // The client's wave step (TaleWorlds.Native.dll, called once a frame for each scene
    // view) loads the address of the engine's timer table into a register and reads the
    // wave time, and the time of the ships' wake, through it; nothing else in that function
    // uses the register. This class points that one load at a table of its own, two numbers
    // next to the library: the real application timer and the real tactical timer plus a
    // shift, copied from the engine's table every frame. Mission time, animations, rain
    // and the scene's shader time keep reading the engine's table.
    //
    // Nothing is touched until the server's first clock message arrives, so the host, whose
    // clock the server follows and who is sent none, plays an unchanged game. The shift
    // then follows the server by the rule the server uses for the host (CoopSeaClockFollow):
    // a jump on the first message or a wide gap, otherwise a slow slew.
    //
    // It rewrites four bytes of the game's code in memory (never the file on disk) and is
    // tied to one build of the library: the file's hash, the bytes around the load and the
    // timer table itself are checked first, and any doubt leaves the game untouched and
    // tells the player once. The bytes are put back when the sea mission goes away. The
    // table is never freed: the code may still point at it if putting the bytes back ever
    // failed. The switch wave_clock_own keeps this class from touching anything.
    internal static class CoopClientSeaClock
    {
        private const string Library = "TaleWorlds.Native.dll";
        private const string KnownLibrarySha256 = "8B7F22407FA3456BA11F5C5208792D953E10E88E83FBF1A9369A87FBDD96956E";

        // Game 1.5.8 (the function sits 0x3E0 higher than in 1.5.7; the table did not move).
        // movsxd rax, [rbx+0x6064]; lea rbp, [rip+0xBEDC1E]; xorps xmm1, xmm1; cvtsi2ss xmm1, [rbp+rax*8]
        private const int StepCodeRva = 0x1BE1CC;
        private static readonly byte[] StepCode =
        {
            0x48, 0x63, 0x83, 0x64, 0x60, 0x00, 0x00, 0x48, 0x8D, 0x2D, 0x1E, 0xDC, 0xBE, 0x00,
            0x0F, 0x57, 0xC9, 0xF3, 0x48, 0x0F, 0x2A, 0x4C, 0xC5, 0x00
        };

        // The load's four displacement bytes, the address they count from, and the table.
        private const int DisplacementRva = 0x1BE1D6;
        private const int AfterLoadRva = 0x1BE1DA;
        private const int OriginalDisplacement = 0x00BEDC1E;
        private const int TimerTableRva = 0xDABDF8;
        private const double TicksPerSecond = 100000.0;

        private const uint PageExecuteReadWrite = 0x40;
        private const uint MemFree = 0x10000;

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryInformation
        {
            public IntPtr BaseAddress;
            public IntPtr AllocationBase;
            public uint AllocationProtect;
            public uint Partition;
            public IntPtr RegionSize;
            public uint State;
            public uint Protect;
            public uint Type;
            public uint Padding;
        }

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr GetModuleHandleW(string name);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetModuleFileNameW(IntPtr module, StringBuilder path, uint size);

        [DllImport("kernel32", SetLastError = true)]
        private static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint type, uint protect);

        [DllImport("kernel32", SetLastError = true)]
        private static extern UIntPtr VirtualQuery(IntPtr address, out MemoryInformation information, UIntPtr size);

        [DllImport("kernel32", SetLastError = true)]
        private static extern bool VirtualProtect(IntPtr address, UIntPtr size, uint newProtect, out uint oldProtect);

        [DllImport("kernel32")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32")]
        private static extern bool FlushInstructionCache(IntPtr process, IntPtr address, UIntPtr size);

        private static bool? _libraryKnown;
        private static IntPtr _module, _engineTable, _ownTable;
        private static Mission _mission;
        private static bool _redirected, _stuck, _refused;
        // Seconds the wave clock is ahead of the engine's tactical timer, and where it is going.
        private static double _shift, _target;
        private static long _lastTacticalTicks;
        private static int _serverClocks, _jumps;

        internal static bool Redirected => _redirected;

        // The clock this machine's waves move by, in seconds: what the server is told.
        internal static float Seconds =>
            _redirected ? (float)(Marshal.ReadInt64(_ownTable, 8) / TicksPerSecond) : MBCommon.GetTotalMissionTime();

        internal static string ProbeText =>
            "ClockRedirected=" + (_redirected ? 1 : 0) + " ShiftedClock=" + Number(Seconds) +
            " ClockShift=" + Number(_shift) + " ClockTarget=" + Number(_target) +
            " ServerClocks=" + _serverClocks + " ClockJumps=" + _jumps;

        // Called once, when the client's sea mission starts. Touches nothing.
        internal static void Start(Mission mission)
        {
            if (mission == null) return;
            _mission = mission;
            _refused = false;
            _serverClocks = _jumps = 0;
            // Code that could not be put back after an earlier mission is still fed by
            // FrameTick; the first clock message of this mission sets its shift anew.
            _stuck = false;
        }

        // The server told its sea clock (CoopOpenSeaSeaClock). The first message of a mission
        // points the wave step at the mod's table; every message moves the shift's target.
        internal static void Receive(Mission mission, float serverSeconds)
        {
            if (mission == null || _refused || !ReferenceEquals(mission, _mission) || !ReferenceEquals(mission, Mission.Current)) return;
            try
            {
                if (!_redirected)
                {
                    if (CoopDebugConfig.WaveClockOwn)
                    {
                        _refused = true;
                        ModLogger.Info("CoopClientSeaClock: the server's sea clock is not followed. The switch wave_clock_own is on.");
                        return;
                    }

                    string doubt = Prepare();
                    if (doubt != null)
                    {
                        Refuse(doubt);
                        return;
                    }
                }

                long tactical = Marshal.ReadInt64(_engineTable, 8);
                double target = serverSeconds - tactical / TicksPerSecond;
                bool jump = CoopSeaClockFollow.Jumps(_serverClocks == 0, _shift, target);
                double before = _shift;
                _target = target;
                _serverClocks++;
                if (jump)
                {
                    _shift = target;
                    _jumps++;
                }

                if (!_redirected)
                {
                    _lastTacticalTicks = tactical;
                    Copy();
                    IntPtr load = _module + DisplacementRva;
                    long displacement = _ownTable.ToInt64() - (_module + AfterLoadRva).ToInt64();
                    if (displacement != (int)displacement || Marshal.ReadInt32(load) != OriginalDisplacement)
                    {
                        Refuse("The own table is out of the load's reach.");
                        return;
                    }

                    if (!Write(load, (int)displacement))
                    {
                        Refuse("Page protection change failed, error " + Marshal.GetLastWin32Error() + ".");
                        return;
                    }

                    _redirected = true;
                    ModLogger.Info("CoopClientSeaClock: the wave step reads the mod's clock.");
                }

                if (jump)
                    ModLogger.Info("CoopClientSeaClock: the wave clock jumps to the server's. ServerClock=" + Number(serverSeconds) +
                        " EngineClock=" + Number(tactical / TicksPerSecond) + " ShiftBefore=" + Number(before) +
                        " Shift=" + Number(target) + " Message=" + _serverClocks + ".");
            }
            catch (Exception exception)
            {
                _refused = true;
                ModLogger.Info("CoopClientSeaClock: following the server's sea clock failed. " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        // This mission keeps the game's own wave clock. The player is told once what that
        // means and what to do about it.
        private static void Refuse(string doubt)
        {
            _refused = true;
            ModLogger.Info("CoopClientSeaClock: the server's sea clock is not followed. " + doubt);
            try
            {
                TaleWorlds.Library.InformationManager.DisplayMessage(new TaleWorlds.Library.InformationMessage(
                    _libraryKnown == false
                        ? "Coop Warhost: ships may sit out of step with the waves on your screen, because this version of the mod does not know your version of the game. Update the game and the mod to their latest versions."
                        : "Coop Warhost: ships may sit out of step with the waves on your screen, because the mod could not set its wave clock on this machine. The battle itself is not affected; restart the game, and if it happens again send the mod's log to its author."));
            }
            catch (Exception exception)
            {
                ModLogger.Info("CoopClientSeaClock: the notice could not be shown. " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        // Called every frame of the application and every mission tick: moves the shift
        // towards its target, keeps the own table level with the engine's, and gives the
        // code back when the sea mission is gone.
        internal static void FrameTick()
        {
            if (!_redirected) return;
            if (!_stuck && !ReferenceEquals(Mission.Current, _mission))
            {
                // If the code cannot be put back, keep feeding the table it reads, so that the
                // sea of a later mission moves, and do not try again every frame.
                Stop("the sea mission is gone");
                _stuck = _redirected;
                return;
            }

            long tactical = Marshal.ReadInt64(_engineTable, 8);
            if (!_stuck)
                _shift = CoopSeaClockFollow.Slew(_shift, _target, Math.Min(1.0, (tactical - _lastTacticalTicks) / TicksPerSecond));
            _lastTacticalTicks = tactical;
            Copy();
        }

        internal static void Stop(string reason)
        {
            if (!_redirected) return;
            try
            {
                IntPtr target = _module + DisplacementRva;
                bool written = Write(target, OriginalDisplacement);
                _redirected = !written;
                ModLogger.Info("CoopClientSeaClock: " + (written
                    ? "the wave step reads the engine's clock again"
                    : "THE CODE COULD NOT BE PUT BACK; the own table stays in use") + " (" + reason + ").");
            }
            catch (Exception exception)
            {
                ModLogger.Info("CoopClientSeaClock: putting the code back failed. " + exception.GetType().Name + ": " + exception.Message);
            }
            finally
            {
                if (!_redirected) _mission = null;
            }
        }

        private static void Copy()
        {
            Marshal.WriteInt64(_ownTable, 0, Marshal.ReadInt64(_engineTable, 0));
            Marshal.WriteInt64(_ownTable, 8, Marshal.ReadInt64(_engineTable, 8) + (long)Math.Round(_shift * TicksPerSecond));
        }

        private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        // One 32-bit store that stays inside one cache line: a thread in the wave step sees
        // either the old address or the new one, never half of each.
        private static bool Write(IntPtr target, int displacement)
        {
            if (!VirtualProtect(target, (UIntPtr)4, PageExecuteReadWrite, out uint oldProtect)) return false;
            Marshal.WriteInt32(target, displacement);
            VirtualProtect(target, (UIntPtr)4, oldProtect, out _);
            FlushInstructionCache(GetCurrentProcess(), target, (UIntPtr)4);
            return true;
        }

        // Null when the library is the known build and the own table exists; otherwise why not.
        private static string Prepare()
        {
            if (_libraryKnown == false) return "The engine library is not the build this was written for.";
            if (_libraryKnown == true) return null;
            if (IntPtr.Size != 8) return "Not a 64-bit process.";
            IntPtr module = GetModuleHandleW(Library);
            if (module == IntPtr.Zero) return "The engine library " + Library + " is not loaded.";
            var path = new StringBuilder(1024);
            if (GetModuleFileNameW(module, path, (uint)path.Capacity) == 0) return "The engine library's path is unknown.";
            string hash;
            using (var sha = SHA256.Create())
            using (var file = new FileStream(path.ToString(), FileMode.Open, FileAccess.Read, FileShare.Read))
                hash = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", string.Empty);
            if (!string.Equals(hash, KnownLibrarySha256, StringComparison.OrdinalIgnoreCase))
            {
                _libraryKnown = false;
                return "The engine library is another build (" + hash + ").";
            }

            for (int i = 0; i < StepCode.Length; i++)
                if (Marshal.ReadByte(module, StepCodeRva + i) != StepCode[i])
                {
                    _libraryKnown = false;
                    return "The wave step's code is not what was read.";
                }

            // The table's second number is the tactical timer the game itself reports.
            IntPtr table = module + TimerTableRva;
            double engine = Marshal.ReadInt64(table, 8) / TicksPerSecond;
            float reported = MBCommon.GetTotalMissionTime();
            if (Math.Abs(engine - reported) > 0.05)
            {
                _libraryKnown = false;
                return "The timer table is not where it was read (" + engine.ToString("0.###", CultureInfo.InvariantCulture) +
                    " against " + reported.ToString("0.###", CultureInfo.InvariantCulture) + ").";
            }

            IntPtr own = AllocateNear(module);
            if (own == IntPtr.Zero) return "No free memory within reach of the engine library.";
            _module = module;
            _engineTable = table;
            _ownTable = own;
            _libraryKnown = true;
            return null;
        }

        // One page within 1.75 GB of the library, so a 32-bit displacement reaches it.
        private static IntPtr AllocateNear(IntPtr module)
        {
            const long reach = 0x70000000L;
            const long granularity = 0x10000L;
            long centre = module.ToInt64();
            long address = Math.Max(granularity, centre - reach);
            long end = centre + reach;
            uint size = (uint)Marshal.SizeOf(typeof(MemoryInformation));
            for (int guard = 0; guard < 100000 && address < end; guard++)
            {
                if (VirtualQuery((IntPtr)address, out MemoryInformation information, (UIntPtr)size) == UIntPtr.Zero) return IntPtr.Zero;
                long regionStart = information.BaseAddress.ToInt64();
                long regionEnd = regionStart + information.RegionSize.ToInt64();
                if (information.State == MemFree)
                {
                    long aligned = (Math.Max(regionStart, address) + granularity - 1) / granularity * granularity;
                    if (aligned + 0x1000 <= regionEnd && aligned < end)
                    {
                        // MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE: zeroed.
                        IntPtr page = VirtualAlloc((IntPtr)aligned, (UIntPtr)0x1000u, 0x3000, 0x04);
                        if (page != IntPtr.Zero) return page;
                    }
                }

                if (regionEnd <= address) return IntPtr.Zero;
                address = regionEnd;
            }

            return IntPtr.Zero;
        }
    }
}
