using System;
using System.Collections.Generic;
using System.Linq;

namespace CoopSpectator.Infrastructure
{
    internal sealed class CoopTournamentOpening
    {
        public const int Version = 4;
        public const int ParticipantCount = 16;
        public const int RoundCount = 4;
        public const int MaxBytes = 64 * 1024;
        public const string GameModeId = "CoopTournament";

        public int Schema { get; set; } = Version;
        public string OpeningId { get; set; }
        public string Session { get; set; }
        public string CampaignId { get; set; }
        public string SettlementId { get; set; }
        public string ArenaScene { get; set; }
        public string CultureId { get; set; }
        public string PrizeId { get; set; }
        public long? CreationTicks { get; set; }
        public int HostParticipantId { get; set; }
        public ulong HostSteamId { get; set; }
        // Bet inputs (native TournamentBehavior.CalculateBet / GetMaximumBet).
        public int LeaderboardMax { get; set; }
        public int MaximumBet { get; set; }
        public int HeroGold { get; set; }
        public CoopTournamentParticipant[] Participants { get; set; }
        public CoopTournamentMatch[][] Rounds { get; set; }
        // Townsfolk of the settlement for the arena stands. Absent in older captures: the stands then stay empty.
        public CoopTournamentAudienceLook[] Audience { get; set; }
        public uint AudienceColor1 { get; set; }
        public uint AudienceColor2 { get; set; }

        internal string BattleId => BattleIdFor(OpeningId);
        internal string ResultId => ResultIdFor(OpeningId);
        internal static string BattleIdFor(string openingId) => "tournament:" + openingId;
        internal static string ResultIdFor(string openingId) => openingId + "|tournament";

        internal CoopTournamentOpening CopyForReplay()
        {
            var copy = (CoopTournamentOpening)MemberwiseClone();
            copy.Rounds = Rounds.Select(round => round.Select(match => new CoopTournamentMatch
            {
                QualifiesByTeamScore = match.QualifiesByTeamScore,
                QualifyingParticipants = match.QualifyingParticipants,
                ParticipantIds = match.ParticipantIds,
                Teams = match.Teams.Select(team => new CoopTournamentTeam
                {
                    Capacity = team.Capacity, Color = team.Color, ParticipantIds = team.ParticipantIds
                }).ToArray()
            }).ToArray()).ToArray();
            return copy;
        }

        public bool IsValid()
        {
            if (Schema != Version ||
                !Guid.TryParseExact(OpeningId, "N", out _) ||
                !Guid.TryParseExact(Session, "N", out _) ||
                !IsBoundedText(CampaignId) || !IsBoundedText(SettlementId) ||
                !IsBoundedText(ArenaScene) || !IsBoundedText(PrizeId) ||
                HostParticipantId < 1 || HostParticipantId > ParticipantCount ||
                Participants?.Length != ParticipantCount || Rounds?.Length != RoundCount)
            {
                return false;
            }

            for (int index = 0; index < Participants.Length; index++)
            {
                CoopTournamentParticipant participant = Participants[index];
                if (participant?.Id != index + 1 || !IsBoundedText(participant.CharacterId) ||
                    !IsBoundedText(participant.Name))
                    return false;
            }

            var openingParticipants = new HashSet<int>();
            for (int roundIndex = 0; roundIndex < Rounds.Length; roundIndex++)
            {
                CoopTournamentMatch[] matches = Rounds[roundIndex];
                int roundSize = ParticipantCount >> roundIndex;
                if (matches == null || matches.Length == 0 ||
                    matches.Length > roundSize / 2 || roundSize % matches.Length != 0)
                    return false;

                int matchSize = roundSize / matches.Length;
                foreach (CoopTournamentMatch match in matches)
                {
                    if (!IsValidMatch(match, matchSize, roundIndex == 0, openingParticipants))
                        return false;
                }
            }

            return openingParticipants.Count == ParticipantCount;
        }

        internal const int MaximumBetLimit = 65535;
        internal const int MaximumPerks = 192;
        internal const int MaximumAudienceLooks = 36;

        internal bool HasBoundedAudience() =>
            Audience == null || Audience.Length <= MaximumAudienceLooks && Audience.All(look =>
                look != null && !string.IsNullOrWhiteSpace(look.Body) && look.Body.Length <= 1024 &&
                look.ArmorCode != null && look.ArmorCode.Length <= 1024 && look.Weight > 0f && look.Weight <= 1f);
        internal static readonly string[] SkillIds = { "OneHanded", "TwoHanded", "Polearm", "Bow", "Crossbow", "Throwing", "Riding" };

        public bool CanOpenArena() =>
            IsValid() && HostSteamId != 0 && IsBoundedText(CultureId) && HasBoundedAudience() &&
            LeaderboardMax >= 0 && LeaderboardMax <= 100000 && MaximumBet >= 0 && MaximumBet <= MaximumBetLimit && HeroGold >= 0 &&
            Participants.All(participant => participant.Level >= 0 && participant.Level <= 4096 &&
                participant.LeaderboardWins >= 0 && participant.LeaderboardWins <= LeaderboardMax) &&
            Participants.All(participant => !string.IsNullOrWhiteSpace(participant.Body) && participant.Body.Length <= 1024 &&
                participant.ArmorCode != null && participant.ArmorCode.Length <= 1024 &&
                participant.Skills?.Length == SkillIds.Length && participant.Skills.All(value => value >= 0 && value <= 4096) &&
                participant.HasBoundedCombatProfile()) &&
            Rounds.SelectMany(matches => matches).All(match =>
                match.WeaponCodes?.Length == match.Teams[0].Capacity &&
                match.WeaponCodes.All(code => !string.IsNullOrWhiteSpace(code) && code.Length <= 1024));

        private static bool IsValidMatch(
            CoopTournamentMatch match, int matchSize, bool populated, HashSet<int> openingParticipants)
        {
            if (match?.Teams == null || (match.Teams.Length != 2 && match.Teams.Length != 4) ||
                matchSize % match.Teams.Length != 0 || match.QualifyingParticipants != matchSize / 2 ||
                match.ParticipantIds?.Length != (populated ? matchSize : 0))
                return false;

            int teamSize = matchSize / match.Teams.Length;
            if (teamSize != 1 && teamSize != 2 && teamSize != 4)
                return false;

            var teamParticipants = new HashSet<int>();
            foreach (CoopTournamentTeam team in match.Teams)
            {
                if (team?.Capacity != teamSize ||
                    team.ParticipantIds?.Length != (populated ? teamSize : 0))
                    return false;

                foreach (int id in team.ParticipantIds)
                {
                    if (id < 1 || id > ParticipantCount || !openingParticipants.Add(id))
                        return false;
                    teamParticipants.Add(id);
                }
            }

            // Match order controls ties. Team membership alone cannot recover it.
            return match.ParticipantIds.Distinct().Count() == teamParticipants.Count &&
                   teamParticipants.SetEquals(match.ParticipantIds);
        }

        private static bool IsBoundedText(string value) =>
            !string.IsNullOrWhiteSpace(value) && value.Length <= 256;
    }

    internal sealed class CoopTournamentAudienceLook
    {
        public string Body { get; set; }
        public bool IsFemale { get; set; }
        public string ArmorCode { get; set; }
        // Native MissionAudienceHandler pick weight of the townsfolk type, shared by its variants.
        public float Weight { get; set; }
    }

    internal sealed class CoopTournamentParticipant
    {
        public int Id { get; set; }
        public string CharacterId { get; set; }
        public string Name { get; set; }
        public string Body { get; set; }
        public bool IsFemale { get; set; }
        public string ArmorCode { get; set; }
        // Values of SkillIds, in that order; input of the native skipped-match simulation.
        public int[] Skills { get; set; }
        public int Level { get; set; }
        public int LeaderboardWins { get; set; }
        // Combat profile of the fighter in the arena. Absent in older captures: the arena then keeps template stats.
        public bool IsHero { get; set; }
        public int Athletics { get; set; }
        public int Vigor { get; set; }
        public int Control { get; set; }
        public int Endurance { get; set; }
        public int HitPoints { get; set; }
        public string[] PerkIds { get; set; }

        internal bool HasBoundedCombatProfile() =>
            IsBounded(Athletics) && IsBounded(Vigor) && IsBounded(Control) && IsBounded(Endurance) && IsBounded(HitPoints) &&
            (PerkIds == null || PerkIds.Length <= CoopTournamentOpening.MaximumPerks &&
                PerkIds.All(id => !string.IsNullOrWhiteSpace(id) && id.Length <= 64));

        private static bool IsBounded(int value) => value >= 0 && value <= 4096;
    }

    internal sealed class CoopTournamentMatch
    {
        public bool QualifiesByTeamScore { get; set; }
        public int QualifyingParticipants { get; set; }
        public int[] ParticipantIds { get; set; }
        public string[] WeaponCodes { get; set; }
        public CoopTournamentTeam[] Teams { get; set; }
    }

    internal sealed class CoopTournamentTeam
    {
        public uint Color { get; set; }
        public int Capacity { get; set; }
        public int[] ParticipantIds { get; set; }
    }
}
