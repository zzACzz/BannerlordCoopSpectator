using System;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using CoopSpectator.Network.Messages;

namespace CoopSpectator.Infrastructure
{
    // Explicit primitive DTO: never serialize native objects or their getters.
    internal sealed class CoopOpenSeaShipVisualState
    {
        internal const int MaxBytes = 32768;
        internal const int MaxSails = 64;
        internal const int MaxOars = 256;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        public int Format { get; set; } = 7;
        public string OpeningId { get; set; }
        public int RootId { get; set; }
        public int Revision { get; set; }
        public int PlacementRevision { get; set; }
        // Linear velocity3, angular velocity3, local center of mass3, world wind2.
        public float[] Kinematics { get; set; }
        public CoopOpenSeaSailVisualState[] Sails { get; set; }
        public float SampleTime { get; set; }
        public CoopOpenSeaRowingSideState[] Rowing { get; set; }
        public CoopOpenSeaOarSeatState[] Seats { get; set; } = Array.Empty<CoopOpenSeaOarSeatState>();
        public CoopOpenSeaHelmState Helm { get; set; }
        public CoopOpenSeaBoardingState Boarding { get; set; } = new CoopOpenSeaBoardingState();
        public bool HullBurning { get; set; }
        // Remaining share of the hull's fire hit points; the hull burns at zero.
        public float FireHealth { get; set; } = 1f;
        public bool SailsIgnited { get; set; }
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool RaidLanded { get; set; }
        [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
        public int[] RaidJumpPointIds { get; set; }
        public CoopOpenSeaHullFireImpact[] HullFireImpacts { get; set; } = Array.Empty<CoopOpenSeaHullFireImpact>();
        public CoopOpenSeaCollisionImpact[] CollisionImpacts { get; set; } = Array.Empty<CoopOpenSeaCollisionImpact>();

        internal bool IsValid() => Format == 7 && Helm?.IsValid() == true && Boarding?.IsValid(RootId) == true && Guid.TryParseExact(OpeningId, "N", out _) && RootId >= 0 &&
            Revision > 0 && PlacementRevision >= 0 && PlacementRevision <= Revision &&
            FireHealth >= 0f && FireHealth <= 1f && HullBurning == (FireHealth == 0f) &&
            Finite(Kinematics, 11) && Sails != null && Sails.Length <= MaxSails && HasValidRaidJumpPoints() &&
            HullFireImpacts != null && HullFireImpacts.Length <= 8 &&
            HullFireImpacts.All(hit => hit?.IsValid() == true) &&
            HullFireImpacts.Select(hit => hit.Sequence).Distinct().Count() == HullFireImpacts.Length &&
            CollisionImpacts != null && CollisionImpacts.Length <= 8 &&
            CollisionImpacts.All(hit => hit?.IsValid() == true) &&
            CollisionImpacts.Select(hit => hit.Sequence).Distinct().Count() == CollisionImpacts.Length &&
            Sails.All(sail => sail?.IsValid() == true) && Sails.Select(sail => sail.Id).Distinct().Count() == Sails.Length &&
            !float.IsNaN(SampleTime) && SampleTime >= 0f && SampleTime <= 100000000f &&
            Rowing?.Length == 2 && Rowing.All(side => side?.IsValid() == true) &&
            Rowing.Sum(side => side.Oars.Length) <= MaxOars && Seats != null && Seats.Length <= MaxOars &&
            Seats.All(seat => seat?.IsValid() == true) && Seats.Select(seat => seat.Id).Distinct().Count() == Seats.Length &&
            Seats.Where(seat => seat.Pilot >= 0).Select(seat => seat.Pilot).Distinct().Count() == Seats.Count(seat => seat.Pilot >= 0);

        internal static bool Finite(float[] values, int count, float maximum = 1000000f) => values?.Length == count &&
            values.All(value => !float.IsNaN(value) && !float.IsInfinity(value) && Math.Abs(value) <= maximum);

        private bool HasValidRaidJumpPoints()
        {
            if (!RaidLanded) return RaidJumpPointIds == null;
            if (RaidJumpPointIds == null || RaidJumpPointIds.Length > 8) return false;

            int previous = -1;
            foreach (int id in RaidJumpPointIds)
            {
                if (id <= previous || id == RootId) return false;
                previous = id;
            }
            return true;
        }

        internal byte[] Encode()
        {
            if (!IsValid()) throw new InvalidOperationException("Invalid authoritative naval visual state.");
            byte[] bytes = Utf8.GetBytes(JsonConvert.SerializeObject(this));
            if (bytes.Length == 0 || bytes.Length > MaxBytes)
                throw new InvalidOperationException("The authoritative naval visual state exceeds its bound.");
            if (bytes.Length <= CoopOpenSeaVisualChunk.ChunkBytes) return bytes;
            byte[] compressed = CoopOpenSeaWirePayload.Compress(bytes);
            return compressed.Length < bytes.Length ? compressed : bytes;
        }

        internal static CoopOpenSeaShipVisualState Decode(byte[] bytes)
        {
            try
            {
                bytes = CoopOpenSeaWirePayload.Expand(bytes, MaxBytes, MaxBytes);
                if (bytes == null) return null;
                var state = JsonConvert.DeserializeObject<CoopOpenSeaShipVisualState>(Utf8.GetString(bytes),
                    new JsonSerializerSettings { MaxDepth = 8, TypeNameHandling = TypeNameHandling.None,
                        MissingMemberHandling = MissingMemberHandling.Error });
                return state?.IsValid() == true ? state : null;
            }
            catch (JsonException) { return null; }
            catch (DecoderFallbackException) { return null; }
            catch (InvalidDataException) { return null; }
        }
    }

    internal sealed class CoopOpenSeaHullFireImpact
    {
        public int Sequence { get; set; }
        public float[] LocalPosition { get; set; }
        internal bool IsValid() => Sequence > 0 && CoopOpenSeaShipVisualState.Finite(LocalPosition, 3, 512f);
    }

    // One hull impact strong enough for the original collision outcome logic.
    internal sealed class CoopOpenSeaCollisionImpact
    {
        internal const float MaxForce = 100f;
        public int Sequence { get; set; }
        public float[] LocalPosition { get; set; }
        // The original impact factor: collision energy relative to the ship's mass.
        public float Force { get; set; }
        internal bool IsValid() => Sequence > 0 && CoopOpenSeaShipVisualState.Finite(LocalPosition, 3, 512f) &&
            !float.IsNaN(Force) && Force >= 1f && Force <= MaxForce;
    }

    internal enum CoopOpenSeaCutLooseState
    {
        NoBridge, Ready, TemporarilyBlocked, EnemiesNearby, Releasing
    }

    internal sealed class CoopOpenSeaBoardingState
    {
        public int Target { get; set; } = -1;
        public bool Available { get; set; }
        public bool Blocked { get; set; }
        public bool PermanentlyBlocked { get; set; }
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public CoopOpenSeaCutLooseState CutLoose { get; set; }
        internal bool IsValid(int owner) => Target >= -1 && Target != owner && (!PermanentlyBlocked || Blocked) &&
            CutLoose >= CoopOpenSeaCutLooseState.NoBridge && CutLoose <= CoopOpenSeaCutLooseState.Releasing;
    }

    internal sealed class CoopOpenSeaHelmState
    {
        public int Id { get; set; }
        public int Pilot { get; set; } = -1;
        public int Actor { get; set; } = -1;
        public bool Vacant { get; set; }
        public bool Capturable { get; set; }
        public bool Allowed { get; set; }
        public float Timer { get; set; } = -1f;
        public float Rudder { get; set; }
        public int Pull { get; set; }
        internal bool IsValid() => Id >= 0 && Pilot >= -1 && Pilot <= 65535 && Actor >= -1 && Actor <= 65535 &&
            (!Allowed || Actor >= 0) && !float.IsNaN(Timer) && Timer >= -1f && Timer <= 3f &&
            !float.IsNaN(Rudder) && Math.Abs(Rudder) <= 8f && Pull >= -1 && Pull <= 1;
    }

    internal sealed class CoopOpenSeaOarSeatState
    {
        public int Id { get; set; }
        public int Pilot { get; set; } = -1;
        public bool Sitting { get; set; }
        internal bool IsValid() => Id >= 0 && Pilot >= -1 && Pilot <= 65535 && (!Sitting || Pilot >= 0);
    }

    internal sealed class CoopOpenSeaRowingSideState
    {
        // Phase, visual phase, phase rate, requested revolution rate, cycle arc,
        // visual vertical angle from ship roll. Side order is always left/right.
        public float[] Cycle { get; set; }
        // Each original actuator slot: gate x/y/z, visual phase, extraction,
        // retracting (0/1). Includes both manned and unmanned oars.
        public float[][] Oars { get; set; }

        internal bool IsValid() => CoopOpenSeaShipVisualState.Finite(Cycle, 6, 128f) &&
            Math.Abs(Cycle[0]) <= 8f && Math.Abs(Cycle[1]) <= 8f && Cycle[4] >= 0f && Cycle[4] <= 4f &&
            Math.Abs(Cycle[5]) <= 8f && Oars != null && Oars.Length <= CoopOpenSeaShipVisualState.MaxOars &&
            Oars.All(oar => CoopOpenSeaShipVisualState.Finite(oar, 6) && Math.Abs(oar[3]) <= 8f &&
                oar[4] >= 0f && oar[4] <= 1f && (oar[5] == 0f || oar[5] == 1f));

        internal CoopOpenSeaRowingSideState Copy() => new CoopOpenSeaRowingSideState {
            Cycle = (float[])Cycle.Clone(), Oars = Oars.Select(oar => (float[])oar.Clone()).ToArray() };
    }

    internal sealed class CoopOpenSeaSailVisualState
    {
        public int Id { get; set; }
        public float Yaw { get; set; }
        public float Setting { get; set; }
        public float Target { get; set; }
        public float[] Force { get; set; }
        public float[] LocalPosition { get; set; }
        public float ForceMultiplier { get; set; }
        public int ForceSource { get; set; }

        internal bool IsValid() => Id >= 0 && !float.IsNaN(Yaw) && Math.Abs(Yaw) <= 8f &&
            !float.IsNaN(Setting) && Setting >= 0f && Setting <= 1f &&
            !float.IsNaN(Target) && Target >= 0f && Target <= 1f &&
            CoopOpenSeaShipVisualState.Finite(Force, 3, 1000000000f) && CoopOpenSeaShipVisualState.Finite(LocalPosition, 3) &&
            !float.IsNaN(ForceMultiplier) && !float.IsInfinity(ForceMultiplier) && ForceMultiplier >= 0f &&
            ForceMultiplier <= 1000000f && (ForceMultiplier >= 0.000001f || Force.All(value => value == 0f)) &&
            ForceSource >= 0 && ForceSource <= 255;
    }

    // One bounded assembler per already admitted ship; complete validated states
    // only. Delayed/duplicate/partial fragments cannot mutate native objects.
    internal sealed class CoopOpenSeaVisualStateAssembler
    {
        private readonly string _opening;
        private readonly int _root;
        private int _pending, _completed, _received;
        private byte[][] _parts;

        internal CoopOpenSeaVisualStateAssembler(string opening, int root)
        {
            if (!Guid.TryParseExact(opening, "N", out _) || root < 0) throw new ArgumentException("Invalid visual owner.");
            _opening = opening; _root = root;
        }

        internal CoopOpenSeaShipVisualState Add(CoopOpenSeaVisualChunk message)
        {
            if (message?.IsValid() != true || message.OpeningId != _opening || message.ObjectId.Id != _root ||
                message.Revision <= _completed || message.Revision < _pending) return null;
            if (_parts == null || message.Revision > _pending)
            {
                _pending = message.Revision; _received = 0; _parts = new byte[message.Count][];
            }
            if (message.Count != _parts.Length) { _parts = null; return null; }
            if (_parts[message.Index] != null)
            {
                if (!_parts[message.Index].SequenceEqual(message.Data)) _parts = null;
                return null;
            }
            _parts[message.Index] = (byte[])message.Data.Clone();
            if (++_received != _parts.Length) return null;
            int length = _parts.Sum(part => part.Length);
            if (length > CoopOpenSeaShipVisualState.MaxBytes) { _parts = null; return null; }
            var bytes = new byte[length]; int offset = 0;
            foreach (byte[] part in _parts) { Buffer.BlockCopy(part, 0, bytes, offset, part.Length); offset += part.Length; }
            _parts = null;
            var state = CoopOpenSeaShipVisualState.Decode(bytes);
            if (state == null || state.OpeningId != _opening || state.RootId != _root || state.Revision != message.Revision)
                return null;
            _completed = state.Revision;
            return state;
        }
    }
}
