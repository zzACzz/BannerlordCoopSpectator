using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using CoopSpectator.Infrastructure;
using HarmonyLib;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.DedicatedServer
{
    // The dedicated server's waves. On in every sea mission; the line flat_sea=1 in the shared
    // override file (CoopDebugConfig.FlatSea) turns them off.
    //
    // A dedicated server has a flat sea: its engine library (Rgl.dll) leaves
    // rglScene::create_water_renderer empty, so no scene gets a water renderer and every
    // water query returns the scene's base level. Ship physics therefore never feels a
    // wave. The wave code itself is in the library, and it works on the CPU when the
    // module NavalDLC is loaded. This class does by hand what the game client does:
    // it constructs the renderer for the sea mission's scene, puts it into the scene's
    // slot, and computes the waves every tick (on a client the window manager starts
    // that for each scene view; a server has no views).
    //
    // The engine moves the waves by its tactical timer (rglTimer, 100000 ticks a second;
    // the wave clock is ten times its seconds), and every machine counts that timer on its
    // own from its own mission ticks. Measured 2026-12-22: the client's and the server's
    // seas were the same function of time, 6.25 s apart. Nothing in the game sets that
    // timer, and mission time is derived from it, so it is left alone. Instead the server
    // does what rglScene::start_water_renderer_cpu_simulation does, step by step, with a
    // clock of its own choice (Step): its tactical timer plus an offset that follows the
    // clock the host's client reports (CoopOpenSeaWaveClock). The engine's own call queues
    // rglWater_renderer::process_cpu_simulation as a task; here it runs on the calling
    // thread. The server can match one client's clock only; every other player is told
    // the server's sea clock and moves its own waves to it (CoopOpenSeaSeaClock,
    // CoopClientSeaClock).
    //
    // The engine keeps a switch "the module NavalDLC is loaded" and raises it only for a
    // module with exactly that id. The co-op server loads the mod's own resource module
    // instead, so the switch is down, and with it down the renderer's constructor turns the
    // CPU simulation off (measured 2026-12-21: SimulatesOnCpu=0). The switch is therefore
    // raised only for the constructor and for the per-tick update of the renderer's
    // parameters, and put back each time: it also gates the nav mesh's region
    // maps, which this class must not change.
    //
    // A scene with a renderer also wakes two purely visual registrations that a server
    // cannot serve: a ship's script signed_distance_field hands the renderer the hull's
    // texture, and a server has no textures (measured 2026-12-21: the server died in
    // rglTexture::prepare on a null texture while the first ship was built), and
    // ShipWaterEffects registers the ship's wake. While the waves run both are
    // skipped, which leaves them "not registered", the state they have on any server.
    //
    // The wave spectrum is built from a table of random numbers that the constructor
    // leaves empty. The engine fills it in rglWater_renderer::create_render_resources,
    // which then goes on to textures, meshes and materials and cannot run on a server
    // (measured 2026-12-21: without the table the server died in the first simulation).
    // The table has no seed, it is a fixed function of the index, so the mod fills it
    // with the engine's own formula (FillNoiseTable) and every machine has the same one.
    //
    // It writes into the engine's memory, so it runs only against the one library build
    // it was read from, checked by the file's hash. Functions are found by their exported
    // names. These numbers are not derivable by name and are tied to that build: the
    // object's size, the offsets of its "simulates on the CPU" flag and of its noise
    // table, the table's side, the offset of the NavalDLC switch in the module manager,
    // the scene's and the renderer's fields for the four wave parameters that
    // start_water_renderer_cpu_simulation copies (wind dependency, amplitude, choppiness,
    // naval water), and, read only for the log, the renderer's wind and strength.
    //
    // The renderer is never destroyed: its destructor is written for render resources a
    // server never creates. So the process has one renderer, about 15 MB, and every sea
    // mission uses it again. The constructor takes three things from its scene: the scene
    // itself, the scene's flow map (copied into the renderer's own buffer) and that map's
    // scale. Adopt writes those three anew for the next scene; everything else in the
    // object does not depend on a scene.
    internal static class CoopServerSeaWaves
    {
        private const string Library = "Rgl.dll";
        private const string KnownLibrarySha256 = "C7D28D53B025ECC0239201E554F1A9686EC33DFD5938065A168D57311D003492";
        private const int RendererSize = 0x8107B0;
        private const int RendererCpuFlagOffset = 0x810698;
        private const int ExpectedSceneSlotOffset = 0x5E0;
        private const int SceneNavalWaterFlagOffset = 0x4349;
        private const int NavalModuleSwitchOffset = 0x93C;
        private const int RendererNoiseTableOffset = 0x650;
        private const int NoiseTableSide = 0x200;
        private const int RendererWindOffset = 0x5B4;
        private const int RendererStrengthOffset = 0x5C4;
        private const int RendererAmplitudeOffset = 0x5C0;
        private const int RendererClockOffset = 0x620;
        private const int SceneWindDependencyOffset = 0x42BC;
        private const int SceneChoppinessOffset = 0x42C0;
        private const int SceneAmplitudeOffset = 0x42C4;
        private const int RendererNavalWaterOffset = 0x5BC;
        private const int RendererWindDependencyOffset = 0x5C8;
        private const int RendererChoppinessOffset = 0x5D4;
        private const int RendererSceneOffset = 0x810798;
        private const int RendererFlowMapOffset = 0x658;
        private const int RendererFlowScaleOffset = 0x660;
        private const int FlowMapBytes = 0x200000;
        private const int SceneFlowSourceOffset = 0x413B8;
        private const int FlowSourceScaleOffset = 0x20;
        private const float TraceInterval = 5f;

        // The wave clock runs ten units to a second of the tactical timer.
        private const float ClockUnitsPerSecond = 10f;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr ConstructRenderer(IntPtr renderer, IntPtr scene, byte simulatesOnCpu);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void SceneAction(IntPtr scene);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr SceneRenderer(IntPtr scene);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate float SceneLevel(IntPtr scene);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void RendererTime(IntPtr renderer, float time);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void SceneBuffer(IntPtr scene, IntPtr buffer);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr GetModuleHandleW(string name);

        [DllImport("kernel32", CharSet = CharSet.Ansi, SetLastError = true, BestFitMapping = false)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetModuleFileNameW(IntPtr module, StringBuilder path, uint size);

        [DllImport("kernel32", SetLastError = true)]
        private static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint type, uint protect);

        private static bool? _libraryKnown;
        private static ConstructRenderer _construct;
        private static SceneAction _wait, _updateForScene, _updateParams, _process;
        private static RendererTime _setTime;
        private static SceneBuffer _flowMap;

        // The process's one renderer, once it has been built (see the class note).
        private static IntPtr _built;
        private static bool _offLogged;
        private static SceneRenderer _renderer;
        private static SceneLevel _level;
        private static int _slotOffset;
        private static IntPtr _navalSwitch;
        private static IntPtr _noiseTable;
        private static bool _visualsSkipped;

        private static Mission _mission;
        private static IntPtr _scene, _object;
        private static bool _running;
        private static float _nextTrace;
        private static int _ticks;

        // The sea's clock is the server's tactical timer plus _clockOffset seconds.
        private static double _clockOffset, _clockTarget;
        private static float _lastServerSeconds;
        private static int _clockReports, _clockJumps;
        private static double _stepMsTotal, _stepMsMax;
        private static readonly System.Diagnostics.Stopwatch StepWatch = new System.Diagnostics.Stopwatch();

        internal static bool Running => _running;

        // Called once, when the sea mission has its scene. Leaves the sea flat on any doubt.
        internal static void Start(Mission mission)
        {
            if (mission?.Scene == null || _running) return;
            if (CoopDebugConfig.FlatSea)
            {
                if (!_offLogged) ModLogger.Info("CoopServerSeaWaves: waves are off by the switch flat_sea; the server's sea is flat.");
                _offLogged = true;
                return;
            }

            try
            {
                string step = Prepare();
                if (step != null)
                {
                    ModLogger.Info("CoopServerSeaWaves: waves not started. " + step);
                    return;
                }

                step = SkipVisualRegistrations();
                if (step != null)
                {
                    ModLogger.Info("CoopServerSeaWaves: waves not started. " + step);
                    return;
                }

                Scene scene = mission.Scene;
                IntPtr pointer = unchecked((IntPtr)(long)(ulong)scene.Pointer);
                float managedLevel = scene.GetWaterLevel();
                float nativeLevel = _level(pointer);
                if (pointer == IntPtr.Zero || managedLevel != nativeLevel)
                {
                    ModLogger.Info("CoopServerSeaWaves: waves not started. The scene pointer is not the engine's scene: ManagedLevel=" +
                        Number(managedLevel) + " NativeLevel=" + Number(nativeLevel) + ".");
                    return;
                }

                if (_renderer(pointer) != IntPtr.Zero || Marshal.ReadIntPtr(pointer, _slotOffset) != IntPtr.Zero)
                {
                    ModLogger.Info("CoopServerSeaWaves: waves not started. The scene already has a water renderer.");
                    return;
                }

                byte navalWater = Marshal.ReadByte(pointer, SceneNavalWaterFlagOffset);
                byte navalSwitch = Marshal.ReadByte(_navalSwitch);
                ModLogger.Info("CoopServerSeaWaves: " + (_built == IntPtr.Zero ? "creating" : "reusing") +
                    " the water renderer. Scene=" + (mission.SceneName ?? "null") +
                    " BaseLevel=" + Number(managedLevel) + " WaterStrength=" + Number(scene.GetWaterStrength()) +
                    " SceneNavalWaterFlag=" + navalWater + " EngineNavalSwitch=" + navalSwitch +
                    " SlotOffset=0x" + _slotOffset.ToString("X") + ".");

                IntPtr memory = _built;
                if (memory != IntPtr.Zero)
                {
                    string doubt = Adopt(memory, pointer);
                    if (doubt != null)
                    {
                        ModLogger.Info("CoopServerSeaWaves: waves not started. " + doubt);
                        return;
                    }
                }
                else
                {
                    // MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE: zeroed and page aligned.
                    memory = VirtualAlloc(IntPtr.Zero, (UIntPtr)(uint)RendererSize, 0x3000, 0x04);
                    if (memory == IntPtr.Zero)
                    {
                        ModLogger.Info("CoopServerSeaWaves: waves not started. No memory for the renderer, error " +
                            Marshal.GetLastWin32Error() + ".");
                        return;
                    }

                    IntPtr built;
                    Marshal.WriteByte(_navalSwitch, 1);
                    try { built = _construct(memory, pointer, 1); }
                    finally { Marshal.WriteByte(_navalSwitch, navalSwitch); }
                    byte cpu = Marshal.ReadByte(memory, RendererCpuFlagOffset);
                    ModLogger.Info("CoopServerSeaWaves: renderer constructed. Returned=" + (built == memory ? "self" : "other") +
                        " SimulatesOnCpu=" + cpu + ".");
                    if (cpu == 0)
                    {
                        // The engine turned the CPU path off all the same. The object stays out of
                        // the scene, so nothing changes; no later mission tries again, each try
                        // would leave another object behind.
                        ModLogger.Info("CoopServerSeaWaves: waves not started. The renderer does not simulate on the CPU.");
                        _libraryKnown = false;
                        return;
                    }

                    if (Marshal.ReadIntPtr(memory, RendererNoiseTableOffset) != IntPtr.Zero)
                    {
                        ModLogger.Info("CoopServerSeaWaves: waves not started. The renderer already has a noise table.");
                        _libraryKnown = false;
                        return;
                    }

                    if (_noiseTable == IntPtr.Zero) _noiseTable = FillNoiseTable();
                    if (_noiseTable == IntPtr.Zero)
                    {
                        ModLogger.Info("CoopServerSeaWaves: waves not started. No memory for the noise table, error " +
                            Marshal.GetLastWin32Error() + ".");
                        return;
                    }

                    Marshal.WriteIntPtr(memory, RendererNoiseTableOffset, _noiseTable);
                    if (Marshal.ReadIntPtr(memory, RendererSceneOffset) != pointer)
                    {
                        ModLogger.Info("CoopServerSeaWaves: waves not started. The renderer does not keep its scene where it was read.");
                        _libraryKnown = false;
                        return;
                    }

                    _built = memory;
                }

                // Running first: from the moment the scene has the renderer, the visual
                // registrations must already be skipped.
                _mission = mission;
                _scene = pointer;
                _object = memory;
                _nextTrace = 0f;
                _ticks = 0;
                _clockOffset = _clockTarget = 0.0;
                _clockReports = _clockJumps = 0;
                _stepMsTotal = _stepMsMax = 0.0;
                _lastServerSeconds = MBCommon.GetTotalMissionTime();
                _running = true;
                Marshal.WriteIntPtr(pointer, _slotOffset, memory);
                ModLogger.Info("CoopServerSeaWaves: renderer attached to the scene. SceneRenderer=" +
                    (_renderer(pointer) == memory ? "ours" : "not ours") + ".");

                // One whole simulation before any ship is built: a hull's first water query
                // must read computed heights, not the buffers as they were allocated.
                Step(_lastServerSeconds);
                Vec2 origin = Vec2.Zero;
                ModLogger.Info("CoopServerSeaWaves: first wave simulation done. WindX=" +
                    Number(ReadFloat(memory, RendererWindOffset)) + " WindY=" +
                    Number(ReadFloat(memory, RendererWindOffset + 4)) + " Strength=" +
                    Number(ReadFloat(memory, RendererStrengthOffset)) + " LevelAtOrigin=" +
                    Number(scene.GetWaterLevelAtPosition(origin, true, false)) + " LevelAt30m=" +
                    Number(scene.GetWaterLevelAtPosition(new Vec2(30f, 0f), true, false)) + ".");
            }
            catch (Exception exception)
            {
                ModLogger.Info("CoopServerSeaWaves: waves failed at start. " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        // Called every mission tick on the server's main thread.
        internal static void Tick(Mission mission)
        {
            if (CoopSeaWaveProbe.Due(mission))
                CoopSeaWaveProbe.Write(mission, "Server", _running && ReferenceEquals(mission, _mission)
                    ? "Renderer=ours RendererWindSpeed=" + Number(ReadFloat(_object, RendererStrengthOffset)) +
                      " RendererAmplitude=" + Number(ReadFloat(_object, RendererAmplitudeOffset)) +
                      " RendererClock=" + Number(ReadFloat(_object, RendererClockOffset)) +
                      " SeaClock=" + Number((float)(_lastServerSeconds + _clockOffset)) +
                      " ClockOffset=" + Number((float)_clockOffset) + " ClockTarget=" + Number((float)_clockTarget) +
                      " ClockReports=" + _clockReports + " ClockJumps=" + _clockJumps +
                      " StepMsAvg=" + Number(_ticks > 0 ? (float)(_stepMsTotal / _ticks) : 0f) +
                      " StepMsMax=" + Number((float)_stepMsMax)
                    : "Renderer=none");
            if (!_running || !ReferenceEquals(mission, _mission)) return;
            try
            {
                float seconds = MBCommon.GetTotalMissionTime();
                float elapsed = Math.Max(0f, seconds - _lastServerSeconds);
                _lastServerSeconds = seconds;
                _clockOffset = CoopSeaClockFollow.Slew(_clockOffset, _clockTarget, elapsed);

                StepWatch.Restart();
                Step(seconds);
                double spent = StepWatch.Elapsed.TotalMilliseconds;
                _stepMsTotal += spent;
                if (spent > _stepMsMax) _stepMsMax = spent;
                _ticks++;
                if (_ticks == 1 || _ticks == 2 || _ticks == 10)
                    ModLogger.Info("CoopServerSeaWaves: wave step done, tick " + _ticks + ". Ms=" + Number((float)spent) + ".");
            }
            catch (Exception exception)
            {
                _running = false;
                try { Marshal.WriteIntPtr(_scene, _slotOffset, IntPtr.Zero); } catch { }
                ModLogger.Info("CoopServerSeaWaves: waves failed in a tick; the sea is flat again. " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        // Gives the process's renderer to the next scene: the three things its constructor
        // took from the first one. Null when done; otherwise why the renderer must not be used.
        private static string Adopt(IntPtr renderer, IntPtr scene)
        {
            if (Marshal.ReadByte(renderer, RendererCpuFlagOffset) != 1) return "The kept renderer no longer simulates on the CPU.";
            if (Marshal.ReadIntPtr(renderer, RendererNoiseTableOffset) != _noiseTable || _noiseTable == IntPtr.Zero)
                return "The kept renderer lost its noise table.";
            IntPtr flow = Marshal.ReadIntPtr(renderer, RendererFlowMapOffset);
            if (flow == IntPtr.Zero) return "The kept renderer has no flow map buffer.";

            Marshal.WriteIntPtr(renderer, RendererSceneOffset, scene);
            // A scene without a flow map leaves the buffer as it is, so the last scene's map goes first.
            var zeros = new byte[0x10000];
            for (int done = 0; done < FlowMapBytes; done += zeros.Length) Marshal.Copy(zeros, 0, flow + done, zeros.Length);
            _flowMap(scene, flow);
            IntPtr source = Marshal.ReadIntPtr(scene, SceneFlowSourceOffset);
            // Two floats; (1, 1) when the scene has no source for them.
            Marshal.WriteInt64(renderer, RendererFlowScaleOffset,
                source != IntPtr.Zero ? Marshal.ReadInt64(source, FlowSourceScaleOffset) : 0x3F8000003F800000L);
            return null;
        }

        // What rglScene::start_water_renderer_cpu_simulation does, with the mod's clock in
        // place of the engine's timer and the simulation run here instead of queued.
        private static void Step(float serverSeconds)
        {
            // With the switch up the engine takes the sea's strength as it is, as in the
            // campaign; with it down it rounds the strength to a whole step.
            byte navalSwitch = Marshal.ReadByte(_navalSwitch);
            Marshal.WriteByte(_navalSwitch, 1);
            try
            {
                _updateForScene(_scene);
                _setTime(_object, (float)((serverSeconds + _clockOffset) * ClockUnitsPerSecond));
                WriteFloat(_object, RendererWindDependencyOffset, Unit(1f - ReadFloat(_scene, SceneWindDependencyOffset)));
                Marshal.WriteInt32(_object, RendererAmplitudeOffset, Marshal.ReadInt32(_scene, SceneAmplitudeOffset));
                float calm = 1f - Unit(ReadFloat(_scene, SceneChoppinessOffset));
                WriteFloat(_object, RendererChoppinessOffset, 1f - calm * calm);
                WriteFloat(_object, RendererNavalWaterOffset, Marshal.ReadByte(_scene, SceneNavalWaterFlagOffset));
                _updateParams(_object);
            }
            finally { Marshal.WriteByte(_navalSwitch, navalSwitch); }
            _process(_object);
        }

        // The clock the last wave step used, in seconds: what the other players are told.
        internal static bool TryGetSeaSeconds(Mission mission, out float seconds)
        {
            seconds = (float)(_lastServerSeconds + _clockOffset);
            return _running && ReferenceEquals(mission, _mission);
        }

        // The host's client reported the clock its sea moves by. pingMs is the peer's round
        // trip: a ship the client draws left the server about that long ago, so the server's
        // sea runs that much ahead of the report.
        internal static void ReceiveClientClock(Mission mission, float clientSeconds, float pingMs)
        {
            if (!_running || !ReferenceEquals(mission, _mission)) return;
            float ahead = float.IsNaN(pingMs) ? 0f : Math.Max(0f, Math.Min(500f, pingMs)) / 1000f;
            double target = (double)clientSeconds + ahead - MBCommon.GetTotalMissionTime();
            bool jump = CoopSeaClockFollow.Jumps(_clockReports == 0, _clockOffset, target);
            _clockTarget = target;
            _clockReports++;
            if (jump)
            {
                _clockJumps++;
                ModLogger.Info("CoopServerSeaWaves: the sea's clock jumps to the client's. ClientClock=" + Number(clientSeconds) +
                    " ServerClock=" + Number(MBCommon.GetTotalMissionTime()) + " PingMs=" + Number(pingMs) +
                    " OffsetBefore=" + Number((float)_clockOffset) + " Offset=" + Number((float)target) +
                    " Report=" + _clockReports + ".");
                _clockOffset = target;
            }
        }

        // Called when the mission ends or its logic is removed. The scene gets its empty slot
        // back before it is torn down; the object itself is kept for the next sea mission.
        internal static void Stop(Mission mission)
        {
            if (_mission == null || !ReferenceEquals(mission, _mission)) return;
            try
            {
                _wait(_scene);
                Marshal.WriteIntPtr(_scene, _slotOffset, IntPtr.Zero);
                ModLogger.Info("CoopServerSeaWaves: renderer detached from the scene. Ticks=" + _ticks +
                    " ClockReports=" + _clockReports + " ClockJumps=" + _clockJumps +
                    " ClockOffset=" + Number((float)_clockOffset) +
                    " StepMsAvg=" + Number(_ticks > 0 ? (float)(_stepMsTotal / _ticks) : 0f) +
                    " StepMsMax=" + Number((float)_stepMsMax) + ".");
            }
            catch (Exception exception)
            {
                ModLogger.Info("CoopServerSeaWaves: detaching failed. " + exception.GetType().Name + ": " + exception.Message);
            }
            finally
            {
                _running = false;
                _mission = null;
                _scene = IntPtr.Zero;
                _object = IntPtr.Zero;
            }
        }

        // One line every few seconds per traced ship: the sea under its bow, stern and sides
        // and how the hull sits (switch naval_waves). Also written over a flat sea.
        internal static bool TraceDue(Mission mission)
        {
            if (!CoopDebugConfig.NavalWavesTrace || mission == null || mission.CurrentTime < _nextTrace) return false;
            _nextTrace = mission.CurrentTime + TraceInterval;
            return true;
        }

        internal static void Trace(Mission mission, string ship, string side, MatrixFrame frame)
        {
            try
            {
                Scene scene = mission.Scene;
                Vec3 forward = frame.rotation.f;
                Vec3 across = frame.rotation.s;
                Vec2 centre = frame.origin.AsVec2;
                Vec2 ahead = forward.AsVec2.Normalized() * 10f;
                Vec2 aside = across.AsVec2.Normalized() * 4f;
                ModLogger.Info("CoopServerSeaWaves: trace. T=" + Number(mission.CurrentTime) + " Running=" + _running +
                    " Ship=" + ship + " Side=" + side +
                    " BaseLevel=" + Number(scene.GetWaterLevel()) +
                    " Centre=" + Number(scene.GetWaterLevelAtPosition(centre, true, false)) +
                    " Bow=" + Number(scene.GetWaterLevelAtPosition(centre + ahead, true, false)) +
                    " Stern=" + Number(scene.GetWaterLevelAtPosition(centre - ahead, true, false)) +
                    " Left=" + Number(scene.GetWaterLevelAtPosition(centre - aside, true, false)) +
                    " Right=" + Number(scene.GetWaterLevelAtPosition(centre + aside, true, false)) +
                    " HullZ=" + Number(frame.origin.z) +
                    " PitchDeg=" + Number(Degrees(forward.z)) + " RollDeg=" + Number(Degrees(across.z)) + ".");
            }
            catch (Exception exception)
            {
                ModLogger.Info("CoopServerSeaWaves: trace failed. " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        // The engine's table (rglWater_renderer::create_render_resources, scalar path):
        // one normally distributed number per cell, from two hashes of the cell's index.
        // Filled once per process and shared by every renderer the mod creates; no
        // renderer of the mod is ever destroyed, so nothing frees it.
        private static IntPtr FillNoiseTable()
        {
            int count = NoiseTableSide * NoiseTableSide;
            var table = new float[count];
            for (int i = 0; i < count; i++)
            {
                float first = Math.Max(Hash((uint)i) * 2.3283064365386963e-10f, 1e-6f);
                float second = Hash((uint)i + 0x20000u) * 1.462918119976564e-09f;
                table[i] = (float)Math.Sqrt(-2f * (float)Math.Log(first)) * (float)Math.Cos(second) * 0.70710683f;
            }

            // MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE.
            IntPtr memory = VirtualAlloc(IntPtr.Zero, (UIntPtr)(uint)(count * sizeof(float)), 0x3000, 0x04);
            if (memory != IntPtr.Zero) Marshal.Copy(table, 0, memory, count);
            return memory;
        }

        private static uint Hash(uint value)
        {
            unchecked
            {
                value = (value ^ 61u) ^ (value >> 16);
                value *= 9u;
                value ^= value >> 4;
                value *= 0x27D4EB2Du;
                value ^= value >> 15;
                return value;
            }
        }

        private static float ReadFloat(IntPtr address, int offset) =>
            BitConverter.ToSingle(BitConverter.GetBytes(Marshal.ReadInt32(address, offset)), 0);

        private static void WriteFloat(IntPtr address, int offset, float value) =>
            Marshal.WriteInt32(address, offset, BitConverter.ToInt32(BitConverter.GetBytes(value), 0));

        // The engine's clamp to 0..1; anything that is not a number above zero becomes 0.
        private static float Unit(float value) => value >= 0f ? Math.Min(value, 1f) : 0f;

        // Patched once per process; the prefixes do nothing unless the waves are running.
        private static string SkipVisualRegistrations()
        {
            if (_visualsSkipped) return null;
            Assembly naval = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "NavalDLC");
            if (naval == null) return "The assembly NavalDLC is not loaded.";
            const string objects = "NavalDLC.Missions.Objects.";
            MethodInfo hull = AccessTools.DeclaredMethod(naval.GetType(objects + "signed_distance_field", false), "OnInit");
            MethodInfo wake = AccessTools.DeclaredMethod(naval.GetType(objects + "ShipWaterEffects", false), "CheckWaterVisualRegistry");
            if (hull == null || wake == null)
                return "A visual registration of the game was not found (hull " + (hull != null) + ", wake " + (wake != null) + ").";
            var harmony = new Harmony("com.coopspectator.server-sea-waves");
            var skip = new HarmonyMethod(typeof(CoopServerSeaWaves).GetMethod(nameof(SkipWhileRunning),
                BindingFlags.Static | BindingFlags.NonPublic));
            harmony.Patch(hull, prefix: skip);
            harmony.Patch(wake, prefix: skip);
            _visualsSkipped = true;
            ModLogger.Info("CoopServerSeaWaves: the hull and wake registrations are skipped while the server's waves run.");
            return null;
        }

        private static bool SkipWhileRunning() => !_running;

        // Null when everything the waves need is resolved; otherwise the reason.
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

            IntPtr construct = GetProcAddress(module, "??0rglWater_renderer@@QEAA@PEAVrglScene@@_N@Z");
            IntPtr wait = GetProcAddress(module, "?wait_water_renderer_cpu_simulation@rglScene@@QEAAXXZ");
            IntPtr updateForScene = GetProcAddress(module, "?update_water_renderer_for_scene@rglScene@@QEAAXXZ");
            IntPtr setTime = GetProcAddress(module, "?set_time@rglWater_renderer@@QEAAXM@Z");
            IntPtr updateParams = GetProcAddress(module, "?update_cpu_simulation_params@rglWater_renderer@@QEAAXXZ");
            IntPtr process = GetProcAddress(module, "?process_cpu_simulation@rglWater_renderer@@QEAAXXZ");
            IntPtr flowMap = GetProcAddress(module, "?get_flowmap_data@rglScene@@QEAAXPEAM@Z");
            IntPtr renderer = GetProcAddress(module, "?get_water_renderer@rglScene@@QEAAPEAVrglWater_renderer@@XZ");
            IntPtr level = GetProcAddress(module, "?get_water_level@rglScene@@QEBAMXZ");
            IntPtr engine = GetProcAddress(module, "?rgl_engine_interface@@3PEAVrglEngine_interface@@EA");
            IntPtr modules = GetProcAddress(module, "?get_module_manager@rglEngine_interface@@QEAAPEAVrglModule_manager@@XZ");
            if (construct == IntPtr.Zero || wait == IntPtr.Zero || updateForScene == IntPtr.Zero || setTime == IntPtr.Zero ||
                updateParams == IntPtr.Zero || process == IntPtr.Zero || flowMap == IntPtr.Zero || renderer == IntPtr.Zero ||
                level == IntPtr.Zero || engine == IntPtr.Zero || modules == IntPtr.Zero)
            {
                _libraryKnown = false;
                return "An engine function was not found by name.";
            }

            // The exported variable holds the engine interface; its module manager holds the switch.
            IntPtr engineInterface = Marshal.ReadIntPtr(engine);
            IntPtr moduleManager = engineInterface == IntPtr.Zero ? IntPtr.Zero :
                ((SceneRenderer)Marshal.GetDelegateForFunctionPointer(modules, typeof(SceneRenderer)))(engineInterface);
            if (moduleManager == IntPtr.Zero || moduleManager != Marshal.ReadIntPtr(engineInterface))
                return "The engine's module manager was not found.";
            byte current = Marshal.ReadByte(moduleManager, NavalModuleSwitchOffset);
            if (current > 1)
            {
                _libraryKnown = false;
                return "The engine's NavalDLC switch holds " + current + ", not 0 or 1.";
            }

            _navalSwitch = moduleManager + NavalModuleSwitchOffset;

            // get_water_renderer is "mov rax, [rcx + offset]; ret": its code names the slot.
            var code = new byte[8];
            Marshal.Copy(renderer, code, 0, code.Length);
            if (code[0] != 0x48 || code[1] != 0x8B || code[2] != 0x81 || code[7] != 0xC3 ||
                BitConverter.ToInt32(code, 3) != ExpectedSceneSlotOffset)
            {
                _libraryKnown = false;
                return "The scene's renderer slot is not where it was read (" + BitConverter.ToString(code) + ").";
            }

            _slotOffset = ExpectedSceneSlotOffset;
            _construct = (ConstructRenderer)Marshal.GetDelegateForFunctionPointer(construct, typeof(ConstructRenderer));
            _wait = (SceneAction)Marshal.GetDelegateForFunctionPointer(wait, typeof(SceneAction));
            _updateForScene = (SceneAction)Marshal.GetDelegateForFunctionPointer(updateForScene, typeof(SceneAction));
            _setTime = (RendererTime)Marshal.GetDelegateForFunctionPointer(setTime, typeof(RendererTime));
            _updateParams = (SceneAction)Marshal.GetDelegateForFunctionPointer(updateParams, typeof(SceneAction));
            _process = (SceneAction)Marshal.GetDelegateForFunctionPointer(process, typeof(SceneAction));
            _flowMap = (SceneBuffer)Marshal.GetDelegateForFunctionPointer(flowMap, typeof(SceneBuffer));
            _renderer = (SceneRenderer)Marshal.GetDelegateForFunctionPointer(renderer, typeof(SceneRenderer));
            _level = (SceneLevel)Marshal.GetDelegateForFunctionPointer(level, typeof(SceneLevel));
            _libraryKnown = true;
            return null;
        }

        private static float Degrees(float sine) =>
            (float)(Math.Asin(Math.Max(-1f, Math.Min(1f, sine))) * 180.0 / Math.PI);

        private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
