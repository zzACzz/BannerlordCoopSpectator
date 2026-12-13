#if HAS_GAMEMODE && !COOPSPECTATOR_DEDICATED
using System;
using System.Collections.Generic;
using System.Linq;
using CoopSpectator.Infrastructure;
using TaleWorlds.Library;

namespace CoopSpectator.MissionBehaviors
{
    // The collidable hull must not carry the rowing presentation delay: stock
    // network agents have no matching extra buffer. Rowing retains its existing
    // source-time cadence; the hull uses bounded authoritative velocity playback.
    internal sealed class CoopOpenSeaReplicaPlayback
    {
        internal const int MaxSamples = 32;
        internal const double Delay = 0.2;
        internal const double MaxLag = 0.5;
        // The server publishes every 0.1 s plus one of its frames; the measured
        // arrival gap is 0.11 s on average and up to 0.15 s. A 0.1 s bound held
        // the hull for a few frames in most cycles and then jumped it forward.
        internal const double MaxHullPrediction = 0.2;
        private readonly List<Sample> _samples = new List<Sample>();
        private string _opening;
        private int _root, _revision;
        private int _placementRevision;
        private double _lastTime, _time;
        private double _hullTime;
        private bool _started;
        internal CoopOpenSeaRowingSideState[] Current { get; private set; }
        internal MatrixFrame Frame { get; private set; }
        internal double Time => _hullTime;
        internal double RowingTime => _time;
        internal int Count => _samples.Count;
        internal int Resets { get; private set; }

        internal bool Accept(CoopOpenSeaShipVisualState state, MatrixFrame frame)
        {
            if (state?.IsValid() != true || !Rigid(frame) || (_revision != 0 &&
                (state.OpeningId != _opening || state.RootId != _root || state.Revision <= _revision ||
                 state.PlacementRevision < _placementRevision ||
                 state.SampleTime < _lastTime || state.Rowing.Where((side, index) =>
                     side.Oars.Length != Current[index].Oars.Length).Any()))) return false;
            bool reset = _revision == 0 || state.PlacementRevision > _placementRevision ||
                state.SampleTime - _lastTime > 0.5 || _samples.Count >= MaxSamples;
            var sample = new Sample { Time = state.SampleTime, Frame = frame,
                Kinematics = (float[])state.Kinematics.Clone(),
                Rowing = state.Rowing.Select(side => side.Copy()).ToArray() };
            if (reset)
            {
                if (_revision != 0) Resets++;
                _samples.Clear();
                _time = sample.Time - Delay;
                _hullTime = sample.Time;
                _started = false;
                Current = sample.Rowing.Select(side => side.Copy()).ToArray();
                Frame = frame;
            }
            // Multiple revisions captured at the same server time replace that
            // endpoint; they do not create a zero-duration segment.
            if (_samples.Count != 0 && _samples[_samples.Count - 1].Time == sample.Time)
                _samples[_samples.Count - 1] = sample;
            else _samples.Add(sample);
            _opening = state.OpeningId; _root = state.RootId; _revision = state.Revision;
            _placementRevision = state.PlacementRevision;
            _lastTime = sample.Time;
            return true;
        }

        internal void Advance(float dt)
        {
            if (Current == null || float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0f) return;
            // Samples can arrive while fleet/peer readiness prevents ticking.
            // Start from the current buffered time, not the first loading packet.
            // A later pause also needs one explicit correction, never faster oars
            // or permanent playback of seconds-old hull poses below the count cap.
            if (!_started || _lastTime - _time > MaxLag)
            {
                double resumed = _lastTime - Delay;
                if (resumed > _time) Resets++;
                _time = resumed;
                _started = true;
            }
            // Rowing never extrapolates or speeds up to catch the stream.
            _time = Math.Min(_lastTime, _time + dt);
            while (_samples.Count > 1 && _samples[1].Time <= _time) _samples.RemoveAt(0);
            var from = _samples[0];
            var target = _samples.Count > 1 ? _samples[1] : from;
            float amount = target.Time == from.Time ? 0f :
                (float)Math.Max(0.0, Math.Min(1.0, (_time - from.Time) / (target.Time - from.Time)));
            // Stock agents arrive independently of the cosmetic rowing buffer.
            // Predict at most two server publish intervals; a lost stream then
            // holds instead of sailing indefinitely. No forces are simulated.
            _hullTime = Math.Min(_lastTime + MaxHullPrediction, Math.Max(_hullTime, _lastTime) + dt);
            var latest = _samples[_samples.Count - 1];
            Frame = PredictHull(latest, (float)(_hullTime - latest.Time));
            for (int side = 0; side < 2; side++)
            {
                var a = from.Rowing[side]; var b = target.Rowing[side]; var value = Current[side];
                for (int field = 0; field < 6; field++)
                    value.Cycle[field] = field < 2 ? Angle(a.Cycle[field], b.Cycle[field], amount) :
                        field < 4 ? a.Cycle[field] : Linear(a.Cycle[field], b.Cycle[field], amount);
                for (int slot = 0; slot < value.Oars.Length; slot++)
                {
                    value.Oars[slot][3] = Angle(a.Oars[slot][3], b.Oars[slot][3], amount);
                    value.Oars[slot][4] = Linear(a.Oars[slot][4], b.Oars[slot][4], amount);
                    value.Oars[slot][5] = a.Oars[slot][5];
                }
            }
        }

        private static MatrixFrame PredictHull(Sample sample, float elapsed)
        {
            var frame = sample.Frame;
            var values = sample.Kinematics;
            var center = new Vec3(values[6], values[7], values[8]);
            var worldCenter = frame.TransformToParent(center);
            var angular = new Vec3(values[3], values[4], values[5]);
            float speed = angular.Length;
            if (speed > 0f && elapsed > 0f)
            {
                var axis = angular / speed;
                frame.rotation.RotateAboutAnArbitraryVector(axis, speed * elapsed);
            }
            frame.origin = worldCenter + new Vec3(values[0], values[1], values[2]) * elapsed -
                frame.rotation.TransformToParent(center);
            return frame;
        }

        private static float Linear(float from, float to, float amount) => from + (to - from) * amount;
        private static float Angle(float from, float to, float amount)
        {
            const float pi = (float)Math.PI, turn = 2f * pi;
            float difference = (to - from) % turn;
            if (difference > pi) difference -= turn;
            if (difference < -pi) difference += turn;
            float value = (from + difference * amount) % turn;
            if (value > pi) value -= turn;
            if (value < -pi) value += turn;
            return value;
        }

        private static bool Rigid(MatrixFrame frame) => Finite(frame.origin) && Finite(frame.rotation.s) &&
            Finite(frame.rotation.f) && Finite(frame.rotation.u) && frame.rotation.IsOrthonormal() &&
            Vec3.DotProduct(Vec3.CrossProduct(frame.rotation.s, frame.rotation.f), frame.rotation.u) > 0.99f;
        private static bool Finite(Vec3 v) => !float.IsNaN(v.x) && !float.IsInfinity(v.x) &&
            !float.IsNaN(v.y) && !float.IsInfinity(v.y) && !float.IsNaN(v.z) && !float.IsInfinity(v.z);

        private sealed class Sample
        {
            internal double Time;
            internal MatrixFrame Frame;
            internal float[] Kinematics;
            internal CoopOpenSeaRowingSideState[] Rowing;
        }
    }
}
#endif
