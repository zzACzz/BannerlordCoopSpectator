using System;

namespace CoopSpectator.Infrastructure
{
    // How a sea clock that follows another machine's clock moves towards it. The dedicated
    // server follows the host's client (CoopServerSeaWaves); every other client follows the
    // server (CoopClientSeaClock). A sea clock is the follower's own timer plus an offset,
    // and each report names the offset that would make the two clocks equal.
    internal static class CoopSeaClockFollow
    {
        // A gap wider than this is not drift: the clock goes there at once.
        internal const double JumpGap = 2.0;

        // Seconds of offset closed per second: waves a tenth faster or slower pass unnoticed.
        internal const double SlewRate = 0.1;

        // Whether the offset must be set to the target at once instead of slewed.
        internal static bool Jumps(bool firstReport, double offset, double target) =>
            firstReport || Math.Abs(target - offset) > JumpGap;

        // The offset after elapsedSeconds of moving towards the target.
        internal static double Slew(double offset, double target, double elapsedSeconds)
        {
            if (!(elapsedSeconds > 0.0) || double.IsNaN(target)) return offset;
            double gap = target - offset;
            double reach = SlewRate * elapsedSeconds;
            return gap > reach ? offset + reach : gap < -reach ? offset - reach : target;
        }
    }
}
