namespace CoopSpectator.Infrastructure
{
    // A network client never sees remote NPCs as AI, so the stock "occupied by
    // AI" test hides every taken station. The server keeps the stock takeover:
    // it releases an AI user when a player uses the station.
    internal static class CoopOpenSeaStationHandoff
    {
        internal static bool Offers(bool actorIsLocalFighter, bool occupantActive, bool occupantIsActor,
            bool occupantIsPlayer, bool sameTeam, bool disabledForPlayers) =>
            actorIsLocalFighter && occupantActive && !occupantIsActor && !occupantIsPlayer && sameTeam && !disabledForPlayers;
    }
}
