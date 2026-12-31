using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using CoopSpectator.Infrastructure;

namespace CoopSpectator.DedicatedServer
{
    /// <summary>
    /// Works around a stock off-by-one in the dedicated server's Game.dll foot ground sampler
    /// (function RVA 0xd2200, server build 1.5.8; in 1.5.7 the two constants sat 0x10 higher). The sampler fills 32-slot stack buffers
    /// with up to N + 1 entries, N = 2 + 30 * quality. Clients recompute quality to 0.5 (N = 17);
    /// the dedicated server keeps the default 1.0 (N = 32), so a long foot segment (agent on a ship
    /// deck whose foot probe hits the sea floor) writes a 33rd entry over the stack cookie.
    /// The guard retargets the multiplier operand from the -30.0 constant to the neighbouring -20.0
    /// constant (one displacement byte), capping N at 22. Applied only on an exact byte match.
    /// </summary>
    internal static class CoopNativeFootIkGuard
    {
        private const int LoadQualityRva = 0xd2248;
        private const int MultiplyRva = 0xd2254;
        private const int DisplacementByteRva = MultiplyRva + 4;
        private const int ThirtyRva = 0x19068c;
        private const int TwentyRva = 0x190684;
        private const byte OriginalDisplacement = 0x30;
        private const byte PatchedDisplacement = 0x28;
        private const uint PageExecuteReadWrite = 0x40;
        private static readonly byte[] LoadQuality = { 0xF3, 0x0F, 0x10, 0x81, 0xF8, 0x25, 0x00, 0x00 };
        private static readonly byte[] Multiply = { 0xF3, 0x0F, 0x59, 0x05, OriginalDisplacement, 0xE4, 0x0B, 0x00 };
        private static bool _attempted;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualProtect(IntPtr address, UIntPtr size, uint newProtect, out uint oldProtect);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool FlushInstructionCache(IntPtr process, IntPtr address, UIntPtr size);

        internal static void EnsureApplied()
        {
            if (_attempted) return;
            _attempted = true;
            try
            {
                ModLogger.Info("CoopNativeFootIkGuard: " + Apply());
            }
            catch (Exception ex)
            {
                ModLogger.Error("CoopNativeFootIkGuard: not applied.", ex);
            }
        }

        private static string Apply()
        {
            ProcessModule game;
            using (var process = Process.GetCurrentProcess())
                game = process.Modules.Cast<ProcessModule>()
                    .FirstOrDefault(module => string.Equals(module.ModuleName, "Game.dll", StringComparison.OrdinalIgnoreCase));
            if (game == null) return "not applied, Game.dll is not loaded.";
            if (game.ModuleMemorySize < ThirtyRva + sizeof(float)) return "not applied, Game.dll layout differs.";
            IntPtr image = game.BaseAddress;
            if (!Matches(image, LoadQualityRva, LoadQuality) || !Matches(image, MultiplyRva, Multiply) ||
                ReadSingle(image, ThirtyRva) != -30f || ReadSingle(image, TwentyRva) != -20f)
                return "not applied, Game.dll code differs from server build 1.5.8.";
            IntPtr target = image + DisplacementByteRva;
            if (!VirtualProtect(target, (UIntPtr)1, PageExecuteReadWrite, out uint oldProtect))
                return "not applied, page protection change failed (" + Marshal.GetLastWin32Error() + ").";
            Marshal.WriteByte(target, PatchedDisplacement);
            VirtualProtect(target, (UIntPtr)1, oldProtect, out _);
            FlushInstructionCache(GetCurrentProcess(), target, (UIntPtr)1);
            return "applied, foot ground samples capped at 22 per leg.";
        }

        private static bool Matches(IntPtr image, int rva, byte[] expected)
        {
            for (int i = 0; i < expected.Length; i++)
                if (Marshal.ReadByte(image, rva + i) != expected[i]) return false;
            return true;
        }

        private static float ReadSingle(IntPtr image, int rva) =>
            BitConverter.ToSingle(BitConverter.GetBytes(Marshal.ReadInt32(image, rva)), 0);
    }
}
