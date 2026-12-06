using System;
using System.Globalization;
using System.Linq;
using CoopSpectator.Network.Messages;

namespace CoopSpectator.Infrastructure
{
    internal sealed class CoopOpenSeaSceneBinding
    {
        internal string OpeningId { get; }
        internal string Digest { get; }
        internal string SceneLevels { get; }
        internal bool IsRaid => SceneLevels == CoopOpenSeaOpening.RaidLevel;
        internal CampaignAtmosphereSnapshotMessage Atmosphere { get; }
        internal (float X, float Y, float DirectionX, float DirectionY)? MapPatch { get; }

        private CoopOpenSeaSceneBinding(string openingId, string digest, string sceneLevels,
            CampaignAtmosphereSnapshotMessage atmosphere,
            (float X, float Y, float DirectionX, float DirectionY)? mapPatch)
        {
            OpeningId = openingId;
            Digest = digest;
            SceneLevels = sceneLevels;
            Atmosphere = atmosphere;
            MapPatch = mapPatch;
        }

        internal static string Encode(CoopOpenSeaOpening opening, string digest)
        {
            if (opening?.CanOpenNetworkBattle() != true)
                throw new InvalidOperationException("The naval opening is outside the network battle scope.");
            var atmosphere = opening.Atmosphere;
            string encoded = string.Join("|", opening.OpeningId, digest, opening.SceneLevels,
                FloatText(atmosphere.NauticalWaveStrength), FloatText(atmosphere.NauticalWindX),
                FloatText(atmosphere.NauticalWindY), atmosphere.NauticalCanUseLowAltitudeAtmosphere.ToString(),
                atmosphere.NauticalUseSceneWindDirection.ToString(), atmosphere.NauticalIsInsideStorm.ToString());
            if (opening.SceneHasMapPatch)
                encoded = string.Join("|", encoded, FloatText(opening.PatchX), FloatText(opening.PatchY),
                    FloatText(opening.EncounterDirectionX), FloatText(opening.EncounterDirectionY));
            if (atmosphere.NauticalIsRiverBattle == 1) encoded += "|1";
            if (!TryDecode(encoded, out _))
                throw new InvalidOperationException("The naval scene binding is invalid.");
            return encoded;
        }

        internal bool MatchesOpening(CoopOpenSeaOpening opening, string digest)
        {
            if (opening?.CanOpenNetworkBattle() != true || OpeningId != opening.OpeningId ||
                Digest != digest || SceneLevels != opening.SceneLevels ||
                MapPatch.HasValue != opening.SceneHasMapPatch)
                return false;

            var atmosphere = opening.Atmosphere;
            // Framework and Core produce different round-trip text for the same float.
            // Compare decoded values while retaining the digest of the original payload.
            return Atmosphere.NauticalWaveStrength == atmosphere.NauticalWaveStrength &&
                Atmosphere.NauticalWindX == atmosphere.NauticalWindX &&
                Atmosphere.NauticalWindY == atmosphere.NauticalWindY &&
                Atmosphere.NauticalCanUseLowAltitudeAtmosphere == atmosphere.NauticalCanUseLowAltitudeAtmosphere &&
                Atmosphere.NauticalUseSceneWindDirection == atmosphere.NauticalUseSceneWindDirection &&
                Atmosphere.NauticalIsInsideStorm == atmosphere.NauticalIsInsideStorm &&
                Atmosphere.NauticalIsRiverBattle == atmosphere.NauticalIsRiverBattle &&
                (!MapPatch.HasValue || MapPatch.Value ==
                    (opening.PatchX, opening.PatchY, opening.EncounterDirectionX, opening.EncounterDirectionY));
        }

        internal static bool TryDecode(string value, out CoopOpenSeaSceneBinding binding)
        {
            binding = null;
            if (string.IsNullOrEmpty(value) || value.Length > 384)
                return false;
            string[] fields = value.Split('|');
            bool river = fields.Length == 10 || fields.Length == 14;
            int baseLength = fields.Length - (river ? 1 : 0);
            if ((baseLength != 9 && baseLength != 13) || (river && fields[baseLength] != "1") ||
                !Guid.TryParseExact(fields[0], "N", out Guid id) || id == Guid.Empty ||
                fields[1].Length != 64 || !fields[1].All(Uri.IsHexDigit) ||
                !CoopOpenSeaOpening.HasText(fields[2], allowEmpty: true) ||
                !ReadFloat(fields[3], out float wave) || !ReadFloat(fields[4], out float windX) ||
                !ReadFloat(fields[5], out float windY) || !ReadFlag(fields[6], out int lowAltitude) ||
                !ReadFlag(fields[7], out int useSceneWind) || !ReadFlag(fields[8], out int storm))
                return false;

            if (fields[2] == CoopOpenSeaOpening.RaidLevel && (river || baseLength != 9)) return false;

            (float X, float Y, float DirectionX, float DirectionY)? mapPatch = null;
            if (baseLength == 13)
            {
                if (!ReadFloat(fields[9], out float x) || !ReadFloat(fields[10], out float y) ||
                    !ReadFloat(fields[11], out float directionX) || !ReadFloat(fields[12], out float directionY) ||
                    !CoopOpenSeaOpening.IsValidMapPatch(x, y, directionX, directionY))
                    return false;
                mapPatch = (x, y, directionX, directionY);
            }

            binding = new CoopOpenSeaSceneBinding(fields[0], fields[1], fields[2], new CampaignAtmosphereSnapshotMessage
            {
                NauticalUsesNavalSimulatedWater = 1,
                NauticalWaveStrength = wave,
                NauticalWindX = windX,
                NauticalWindY = windY,
                NauticalCanUseLowAltitudeAtmosphere = lowAltitude,
                NauticalUseSceneWindDirection = useSceneWind,
                NauticalIsInsideStorm = storm,
                NauticalIsRiverBattle = river ? 1 : 0
            }, mapPatch);
            return true;
        }

        internal static bool TryDecodeForScenario(BattleScenarioContextMessage scenario, out CoopOpenSeaSceneBinding binding)
        {
            binding = null;
            if (!CoopOpenSeaOpening.IsNavalScenario(scenario?.ScenarioKind) || scenario.IsSiegeBattle ||
                !TryDecode(scenario.NavalSceneBinding, out var parsed) ||
                parsed.IsRaid != (scenario.ScenarioKind == CoopOpenSeaOpening.RaidScenario)) return false;
            binding = parsed;
            return true;
        }

        private static bool ReadFlag(string text, out int flag)
        {
            flag = text == "1" ? 1 : 0;
            return text == "0" || text == "1";
        }

        private static string FloatText(float value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static bool ReadFloat(string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
            CoopOpenSeaOpening.IsFinite(value);
    }
}
