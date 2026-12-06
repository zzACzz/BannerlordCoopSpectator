using System;
using System.Linq;

namespace CoopSpectator.Infrastructure
{
    // Preserve the campaign's fleet order. Identity and durability limits
    // belong to the protected opening for each ship in that order.
    public sealed class CoopOpenSeaFleetState
    {
        public string OpeningId { get; set; }
        public string Session { get; set; }
        public string CampaignId { get; set; }
        public string OpeningSha256 { get; set; }
        public long Revision { get; set; }
        public CoopOpenSeaShipState[] Attacker { get; set; }
        public CoopOpenSeaShipState[] Defender { get; set; }
        public CoopOpenSeaBattleOutcome Outcome { get; set; }

        internal static CoopOpenSeaFleetState Initial(CoopOpenSeaOpening opening, string digest) => new CoopOpenSeaFleetState
        {
            OpeningId = opening.OpeningId, Session = opening.Session, CampaignId = opening.CampaignId, OpeningSha256 = digest,
            Revision = 1, Attacker = opening.Attacker.Select(CoopOpenSeaShipState.Initial).ToArray(),
            Defender = opening.Defender.Select(CoopOpenSeaShipState.Initial).ToArray()
        };

        internal bool Matches(CoopOpenSeaOpening opening, string digest, long previousRevision) =>
            opening?.IsValid() == true && OpeningId == opening.OpeningId && Session == opening.Session &&
            CampaignId == opening.CampaignId && OpeningSha256 == digest && digest?.Length == 64 &&
            Revision > previousRevision && Revision > 0 &&
            MatchesFleet(Attacker, opening.Attacker) && MatchesFleet(Defender, opening.Defender);

        internal bool MatchesOutcome(CoopOpenSeaOpening opening, string digest, long previousRevision,
            string winnerSide, string playerSide) => Matches(opening, digest, previousRevision) &&
            Outcome?.Matches(winnerSide, playerSide) == true && playerSide == opening.PlayerSide &&
            (winnerSide != "Attacker" || Attacker.All(ship => !ship.Captured)) &&
            (winnerSide != "Defender" || Defender.All(ship => !ship.Captured));

        private static bool MatchesFleet(CoopOpenSeaShipState[] state, CoopOpenSeaShip[] opening)
        {
            if (state == null || state.Length != opening.Length)
                return false;
            for (int index = 0; index < state.Length; index++)
                if (state[index]?.Matches(opening[index]) != true)
                    return false;
            return true;
        }
    }

    public sealed class CoopOpenSeaShipState
    {
        public string OwnerId { get; set; }
        public string HullId { get; set; }
        public int RandomValue { get; set; }
        public float HullHealth { get; set; }
        public float SailHealth { get; set; }
        public bool Sunk { get; set; }
        public bool Retreated { get; set; }
        public bool Captured { get; set; }

        internal static CoopOpenSeaShipState Initial(CoopOpenSeaShip ship) => new CoopOpenSeaShipState
        {
            OwnerId = ship.OwnerId, HullId = ship.HullId, RandomValue = ship.RandomValue,
            HullHealth = ship.HullHealth, SailHealth = ship.SailHealth
        };

        internal bool Matches(CoopOpenSeaShip ship) =>
            ship != null && OwnerId == ship.OwnerId && HullId == ship.HullId && RandomValue == ship.RandomValue &&
            CoopOpenSeaOpening.IsFinite(HullHealth) && CoopOpenSeaOpening.IsFinite(SailHealth) &&
            HullHealth >= 0f && HullHealth <= ship.HullHealth && SailHealth >= 0f && SailHealth <= ship.SailHealth &&
            Sunk == (HullHealth == 0f) &&
            (!Captured || !Sunk && !Retreated) &&
            (!ship.IsInvulnerable || HullHealth == ship.HullHealth && SailHealth == ship.SailHealth);
    }

    public sealed class CoopOpenSeaBattleOutcome
    {
        public string WinnerSide { get; set; }
        public string PlayerSide { get; set; }
        public bool EnemyRetreated { get; set; }

        internal bool Matches(string winnerSide, string playerSide) =>
            (winnerSide == "Attacker" || winnerSide == "Defender") &&
            (playerSide == "Attacker" || playerSide == "Defender") &&
            WinnerSide == winnerSide && PlayerSide == playerSide &&
            (!EnemyRetreated || winnerSide == playerSide);
    }
}
