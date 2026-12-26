using System;

namespace CoopSpectator.Infrastructure
{
    // Which scene objects the dedicated server hides from the ground query of fighters in a
    // sea mission (CoopSeaFloorGuard), and how it judges that the hiding worked.
    //
    // The object in question is the sea floor of an open-sea scene: a flat physics sheet far
    // below the water, stretched hundreds or thousands of times. The engine anchors a
    // fighter's formation place to the object its ground query hits, and converts the place
    // with a formula that is right only for an unstretched object; a stretch of k multiplies
    // the distance to the object's origin by k squared.
    internal static class CoopSeaFloorRule
    {
        // A horizontal stretch above this marks a sheet no fighter's place may be anchored to.
        internal const float StretchLimit = 50f;

        // The sheet must lie at least this deep, so that no fighter can ever stand on it.
        internal const float Depth = 5f;

        // How close the ground query's answer must be to the object's origin height for the
        // object to count as a flat sheet that the query sees.
        internal const float SeenWithin = 0.5f;

        // The up axis of an object that counts as level.
        internal const float LevelUp = 0.999f;

        // Whether an object is stretched enough to be looked at any further.
        internal static bool Stretched(bool hasBody, float scaleX, float scaleY) =>
            hasBody && (Math.Abs(scaleX) > StretchLimit || Math.Abs(scaleY) > StretchLimit);

        // Whether a stretched object is a level sheet deep under the water that the ground
        // query of fighters sees: upZ is the z of its unit up axis, originHeight its origin's
        // height, seenHeight the query's answer above the origin, waterLevel the scene's.
        internal static bool DeepSheet(float upZ, float originHeight, float seenHeight, float waterLevel) =>
            upZ >= LevelUp &&
            Math.Abs(seenHeight - originHeight) <= SeenWithin &&
            originHeight <= waterLevel - Depth;

        // Whether the ground query no longer sees the sheet: its answer is now below the sheet
        // or no number at all.
        internal static bool Hidden(float originHeight, float seenHeight) =>
            !(seenHeight > originHeight - SeenWithin);
    }
}
