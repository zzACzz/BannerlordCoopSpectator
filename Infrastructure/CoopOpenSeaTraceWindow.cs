namespace CoopSpectator.Infrastructure
{
    // Diagnostic-only budget. Later movement must not lose its evidence merely
    // because the player spent the initial observation window selecting a unit.
    internal sealed class CoopOpenSeaTraceWindow
    {
        private readonly int[] _counts = new int[3];
        private float _next;
        private int _phase;

        internal bool TryTake(bool enabled, float time, bool battle, bool sailing, bool boarding, out string phase)
        {
            phase = null;
            if (!enabled || float.IsNaN(time) || float.IsInfinity(time) || time < 0f) return false;
            if (battle && boarding) _phase = 2;
            else if (battle && sailing && _phase == 0) _phase = 1;
            if (time < _next || _counts[_phase] >= (_phase == 0 ? 8 : 16)) return false;
            _counts[_phase]++;
            _next = time + 2f;
            phase = _phase == 0 ? "startup" : _phase == 1 ? "sailing" : "boarding";
            return true;
        }
    }
}
