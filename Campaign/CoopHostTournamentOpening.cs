using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using CoopSpectator.Infrastructure;
using HarmonyLib;
using Newtonsoft.Json;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Settlements.Locations;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.TournamentGames;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;
using TaleWorlds.PlatformService;
using TaleWorlds.PlayerServices;

namespace CoopSpectator.Campaign
{
    internal static class CoopHostTournamentOpening
    {
        private const string NativeBehaviorName = "SandBox.Tournaments.MissionLogics.TournamentBehavior";
        private static bool _installed;

        internal static void EnsureInstalled()
        {
            bool manualCapture = Environment.GetEnvironmentVariable("COOPSPECTATOR_HOST_TOURNAMENT_CAPTURE") == "1";
            if (_installed || (!manualCapture && !CoopHostBattleParticipation.Enabled))
                return;

            try
            {
                var harmony = new Harmony("com.coopspectator.host-tournament-opening");
#if HAS_GAMEMODE
                if (CoopHostBattleParticipation.Enabled)
                {
                    var menu = AccessTools.Method(typeof(TournamentCampaignBehavior),
                        "game_menu_tournament_join_current_game_on_consequence", new[] { typeof(MenuCallbackArgs) });
                    if (menu?.ReturnType != typeof(void))
                        throw new MissingMethodException("Native town tournament entry is unavailable.");
                    harmony.Patch(menu, prefix: new HarmonyMethod(typeof(CoopHostTournamentOpening), nameof(TryJoinNetworkTournament)));
                }
#endif
                if (manualCapture)
                {
                    Type nativeBehavior = AccessTools.TypeByName(NativeBehaviorName);
                    MethodInfo afterStart = nativeBehavior?.GetMethod(nameof(MissionBehavior.AfterStart),
                        BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                    if (afterStart == null)
                        throw new MissingMethodException(NativeBehaviorName, nameof(MissionBehavior.AfterStart));
                    harmony.Patch(afterStart, postfix: new HarmonyMethod(typeof(CoopHostTournamentOpening), nameof(CaptureOpening)));
                }
                _installed = true;
            }
            catch (Exception ex)
            {
                ModLogger.Error("CoopHostTournamentOpening: native tournament capture is unavailable.", ex);
            }
        }

#if HAS_GAMEMODE
        private static bool TryJoinNetworkTournament()
        {
            if (GameNetwork.IsClient || GameNetwork.IsServer || !CoopCampaignMissionHost.OwnsCommands)
                return true;
            if (CoopHostBattleParticipation.OwnsContext)
                return false;

            try
            {
                string content = CoopCampaignContentRuntime.GetLocalId();
                if (!CoopCampaignContentProfile.IsValid(content) || CoopCampaignContentProfile.IsNaval(content))
                    return true;
                var settlement = Settlement.CurrentSettlement;
                if (settlement?.IsTown != true)
                    return true;
                var game = TaleWorlds.CampaignSystem.Campaign.Current.TournamentManager.GetTournamentGame(settlement.Town) as FightTournamentGame;
                if (game == null)
                    return true;
                if (!CoopHostBattleParticipation.TryRequireNativeLobby())
                    return false;
                if (!CoopCampaignMissionHost.CanAttemptBattleStart || Mission.Current != null ||
                    !(GameStateManager.Current?.ActiveState is TaleWorlds.CampaignSystem.GameState.MapState))
                    throw new InvalidOperationException("The owned campaign cannot start the tournament yet.");

                Type behavior = AccessTools.TypeByName(NativeBehaviorName);
                Type controller = AccessTools.TypeByName("SandBox.Tournaments.MissionLogics.TournamentFightMissionController");
                object fight = Activator.CreateInstance(controller, settlement.Culture);
                ConstructorInfo constructor = behavior.GetConstructors().Single(candidate =>
                {
                    var parameters = candidate.GetParameters();
                    return parameters.Length == 4 && parameters[0].ParameterType == typeof(TournamentGame) &&
                        parameters[1].ParameterType == typeof(Settlement) &&
                        parameters[2].ParameterType.IsInstanceOfType(fight) && parameters[3].ParameterType == typeof(bool);
                });
                var native = (MissionBehavior)constructor.Invoke(new[] { (object)game, settlement, fight, true });
                native.AfterStart();
                string scene = LocationComplex.Current.GetScene("arena", settlement.Town.GetWallLevel());
                CoopTournamentOpening opening = BuildOpening(native, game, settlement, scene);
                CoopHostBattleParticipation.ReserveTournament(opening);
            }
            catch (Exception ex)
            {
                ModLogger.Error("CoopHostTournamentOpening: automatic tournament opening failed.", ex);
                UiFeedback.ShowMessageDeferred("Coop: the tournament could not start. The campaign tournament is still available.");
            }
            return false;
        }
#endif

        private static void CaptureOpening(MissionBehavior __instance)
        {
            if (__instance.Mission == null || GameNetwork.IsClient || GameNetwork.IsServer ||
                !CoopCampaignMissionHost.OwnsCommands || !CoopCampaignMissionHost.CanAttemptBattleStart)
                return;

            try
            {
                Type nativeType = __instance.GetType();
                var game = AccessTools.Field(nativeType, "_tournamentGame")?.GetValue(__instance) as FightTournamentGame;
                if (game == null || !(AccessTools.Property(nativeType, "IsPlayerParticipating")?.GetValue(__instance) is true))
                    return;

                var settlement = AccessTools.Property(nativeType, "Settlement")?.GetValue(__instance) as Settlement;
                var opening = BuildOpening(__instance, game, settlement, __instance.Mission.SceneName);
                byte[] bytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(opening));
                if (bytes.Length > CoopTournamentOpening.MaxBytes)
                    throw new InvalidDataException("Tournament opening exceeded the payload limit.");

                string path = Path.Combine(CoopCampaignMissionChannel.DirectoryFor(opening.Session), "tournament-opening.json");
                CoopCampaignMissionChannel.WriteAtomic(path, bytes);
                ModLogger.Info("CoopHostTournamentOpening: captured the native opening for " + opening.SettlementId + ".");
            }
            catch (Exception ex)
            {
                ModLogger.Error("CoopHostTournamentOpening: tournament capture failed.", ex);
            }
        }

        private static CoopTournamentOpening BuildOpening(MissionBehavior native, FightTournamentGame game,
            Settlement settlement, string scene)
        {
            PlayerId platformId = PlatformServices.Instance.PlayerId;
            string session = CoopCampaignMissionChannel.HostSession;
            var rounds = AccessTools.Property(native.GetType(), "Rounds")?.GetValue(native) as TournamentRound[];
            if (!platformId.IsValid || platformId.ProvidedType != PlayerIdProvidedTypes.Steam ||
                !Guid.TryParseExact(session, "N", out _) ||
                !BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string campaignId) ||
                settlement?.IsTown != true || !CoopCampaignMissionChannel.IsToken(scene) ||
                rounds?.Length != CoopTournamentOpening.RoundCount || rounds[0]?.CurrentMatchIndex != 0 ||
                rounds[0].Matches.Any(match => !match.IsReady))
                throw new InvalidDataException("Native tournament opening is not ready.");
            var opening = new CoopTournamentOpening
            {
                OpeningId = Guid.NewGuid().ToString("N"),
                Session = session,
                CampaignId = campaignId,
                SettlementId = settlement.StringId,
                ArenaScene = scene,
                CultureId = settlement.Culture.StringId,
                PrizeId = game.Prize?.StringId,
                CreationTicks = CreationTicks(game),
                HostSteamId = platformId.Id2,
                HeroGold = Math.Max(0, Hero.MainHero.Gold),
                // Native TournamentBehavior.GetMaximumBet.
                MaximumBet = Math.Min(CoopTournamentOpening.MaximumBetLimit, 150 * (Hero.MainHero.GetPerkValue(
                    TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultPerks.Roguery.DeepPockets)
                    ? (int)TaleWorlds.CampaignSystem.CharacterDevelopment.DefaultPerks.Roguery.DeepPockets.PrimaryBonus : 1))
            };
            CopyBracket(rounds, settlement.Culture, opening);
            CaptureAudience(settlement, opening);
            if (!opening.CanOpenArena())
                throw new InvalidDataException("Native tournament opening did not match the supported bracket.");
            return opening;
        }

        // Same townsfolk types and weights as the native MissionAudienceHandler. The stands are
        // decoration: a failed capture leaves them empty and never blocks the tournament.
        private static void CaptureAudience(Settlement settlement, CoopTournamentOpening opening)
        {
            const int variantsPerType = 3;
            try
            {
                CultureObject culture = settlement.Culture;
                var looks = new List<CoopTournamentAudienceLook>();
                void Add(CharacterObject character, float weight)
                {
                    if (character == null)
                        return;
                    // The native audience spawns with battle-type sets, which for townsfolk are their clothes.
                    Equipment[] sets = character.BattleEquipments.Where(set => set != null && !set.IsEmpty()).ToArray();
                    if (sets.Length == 0)
                        sets = character.CivilianEquipments.Where(set => set != null && !set.IsEmpty()).ToArray();
                    for (int variant = 0; variant < variantsPerType; variant++)
                    {
                        Equipment source = sets.Length == 0 ? character.Equipment : sets[variant % sets.Length];
                        var clothes = new Equipment();
                        for (EquipmentIndex slot = EquipmentIndex.ArmorItemBeginSlot; slot < EquipmentIndex.ArmorItemEndSlot; slot++)
                            clothes[slot] = source[slot];
                        looks.Add(new CoopTournamentAudienceLook
                        {
                            Body = character.GetBodyProperties(source, looks.Count + 1).ToString(),
                            IsFemale = character.IsFemale,
                            ArmorCode = clothes.CalculateEquipmentCode(),
                            Weight = weight / variantsPerType
                        });
                    }
                }
                Add(culture.Townswoman, 0.2f);
                Add(culture.Townsman, 0.2f);
                Add(culture.Armorer, 0.1f);
                Add(culture.Merchant, 0.1f);
                Add(culture.Musician, 0.1f);
                Add(culture.Weaponsmith, 0.1f);
                Add(culture.RansomBroker, 0.1f);
                Add(culture.Barber, 0.05f);
                Add(culture.FemaleDancer, 0.05f);
                opening.Audience = looks.Take(CoopTournamentOpening.MaximumAudienceLooks).ToArray();
                opening.AudienceColor1 = settlement.MapFaction?.Color ?? 0xFFFFFFFF;
                opening.AudienceColor2 = settlement.MapFaction?.Color2 ?? 0xFFFFFFFF;
                if (!opening.HasBoundedAudience())
                    opening.Audience = null;
            }
            catch (Exception ex)
            {
                opening.Audience = null;
                ModLogger.Error("CoopHostTournamentOpening: arena audience capture failed.", ex);
            }
        }

        private static long CreationTicks(TournamentGame game) =>
            (long)(AccessTools.Property(typeof(CampaignTime), "NumTicks")?.GetValue(game.CreationTime) ??
                throw new MissingMemberException(nameof(CampaignTime), "NumTicks"));

        internal static void ApplyResult(CoopTournamentOpening opening, CoopTournamentResult result,
            int? hostEliminatedRound, Action beginApply)
        {
            var campaign = TaleWorlds.CampaignSystem.Campaign.Current;
            var settlement = Settlement.CurrentSettlement;
            var manager = campaign?.TournamentManager;
            if (settlement?.IsTown != true || settlement.StringId != opening.SettlementId ||
                !BattleResultWritebackJournalBehavior.TryGetActiveCampaignId(out string campaignId) ||
                campaignId != opening.CampaignId || BattleResultWritebackJournalBehavior.IsConsumed(result.ResultId) ||
                !(manager?.GetTournamentGame(settlement.Town) is FightTournamentGame game) ||
                CreationTicks(game) != opening.CreationTicks || game.Prize?.StringId != opening.PrizeId)
                throw new InvalidOperationException("The restored native tournament does not match the protected opening.");

            var participants = new MBList<CharacterObject>(opening.Participants.Length);
            foreach (var participant in opening.Participants)
            {
                var character = participant.Id == opening.HostParticipantId ? CharacterObject.PlayerCharacter :
                    MBObjectManager.Instance.GetObject<CharacterObject>(participant.CharacterId);
                if (character == null || character.StringId != participant.CharacterId)
                    throw new InvalidOperationException("The restored campaign is missing a tournament participant.");
                participants.Add(character);
            }
            var winner = participants[result.WinnerId - 1];
            if (!result.TryValidate(opening, out _, out int stake, out int payout))
                throw new InvalidOperationException("The tournament result no longer matches the protected opening.");
            beginApply();
            GameMenu.SwitchToMenu("town");
            manager.OnPlayerJoinTournament(game.GetType(), settlement);
            // Bets follow the native order: the stake leaves the hero when placed,
            // goes to the town when the hero is eliminated, and the winnings are paid on victory.
            stake = Math.Min(stake, Math.Max(0, Hero.MainHero.Gold));
            if (stake > 0)
                GiveGoldAction.ApplyBetweenCharacters(Hero.MainHero, null, stake, true);
            if (hostEliminatedRound.HasValue)
            {
                if (stake > 0)
                    GiveGoldAction.ApplyForCharacterToSettlement(null, settlement, stake, false);
                CampaignEventDispatcher.Instance.OnPlayerEliminatedFromTournament(hostEliminatedRound.Value, settlement.Town);
            }
            if (winner.IsHero)
            {
                Hero hero = winner.HeroObject;
                if (hero == Hero.MainHero && campaign.GameMode == CampaignGameMode.Campaign)
                {
                    if (hero.MapFaction?.IsKingdomFaction == true && hero.MapFaction.Leader != hero)
                        GainKingdomInfluenceAction.ApplyForDefault(hero, 1f);
                    // Unconditional within the campaign branch, as in the native OnPlayerWinTournament.
                    if (payout > 0 && stake > 0)
                        GiveGoldAction.ApplyBetweenCharacters(null, hero, payout, false);
                    manager.OnPlayerWinTournament(game.GetType());
                }
                manager.GivePrizeToWinner(game, hero, true);
                manager.AddLeaderboardEntry(hero);
            }
            CampaignEventDispatcher.Instance.OnTournamentFinished(winner, participants, settlement.Town, game.Prize);
            if (!BattleResultWritebackJournalBehavior.TryMarkConsumedAfterSuccess(result.ResultId))
                throw new InvalidOperationException("The campaign did not record the tournament result.");
        }

        // Skills whose perks can matter in an arena fight; the rest only add bytes to the capture.
        private static readonly HashSet<string> ArenaPerkSkills = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "OneHanded", "TwoHanded", "Polearm", "Bow", "Crossbow", "Throwing", "Riding", "Athletics", "Roguery", "Medicine"
        };

        private static void CaptureCombatProfile(CharacterObject character, CoopTournamentParticipant target)
        {
            int Bounded(int value) => Math.Max(0, Math.Min(4096, value));
            Hero hero = character.HeroObject;
            target.IsHero = hero != null;
            target.Athletics = Bounded(character.GetSkillValue(DefaultSkills.Athletics));
            target.HitPoints = Bounded(character.MaxHitPoints());
            if (hero == null)
                return;
            target.Vigor = Bounded(hero.GetAttributeValue(DefaultCharacterAttributes.Vigor));
            target.Control = Bounded(hero.GetAttributeValue(DefaultCharacterAttributes.Control));
            target.Endurance = Bounded(hero.GetAttributeValue(DefaultCharacterAttributes.Endurance));
            target.PerkIds = PerkObject.All
                .Where(perk => perk?.Skill != null && ArenaPerkSkills.Contains(perk.Skill.StringId) && hero.GetPerkValue(perk))
                .Select(perk => perk.StringId)
                .Where(id => !string.IsNullOrWhiteSpace(id) && id.Length <= 64)
                .Take(CoopTournamentOpening.MaximumPerks).ToArray();
        }

        private static void CopyBracket(TournamentRound[] rounds, CultureObject culture, CoopTournamentOpening opening)
        {
            TournamentParticipant[] participants = rounds[0].Matches
                .SelectMany(match => match.Participants).ToArray();
            var participantIds = new Dictionary<TournamentParticipant, int>();
            opening.Participants = new CoopTournamentParticipant[participants.Length];
            var leaderboard = TaleWorlds.CampaignSystem.Campaign.Current.TournamentManager.GetLeaderboard();
            opening.LeaderboardMax = Math.Min(100000, leaderboard.Count == 0 ? 0 : Math.Max(0, leaderboard.Max(entry => entry.Value)));
            for (int index = 0; index < participants.Length; index++)
            {
                TournamentParticipant participant = participants[index];
                int id = index + 1;
                participantIds.Add(participant, id);
                if (participant.IsPlayer)
                {
                    if (opening.HostParticipantId != 0)
                        throw new InvalidDataException("More than one participant represents the host.");
                    opening.HostParticipantId = id;
                }

                CharacterObject character = participant.Character;
                Equipment armor = TaleWorlds.CampaignSystem.Campaign.Current.Models.TournamentModel.GetParticipantArmor(character);
                opening.Participants[index] = new CoopTournamentParticipant
                {
                    Id = id,
                    CharacterId = character.StringId,
                    Name = character.Name.ToString(),
                    Body = character.GetBodyProperties(character.Equipment, id).ToString(),
                    IsFemale = character.IsFemale,
                    ArmorCode = armor.CalculateEquipmentCode(),
                    Level = Math.Max(0, Math.Min(4096, character.Level)),
                    LeaderboardWins = !character.IsHero ? 0 : Math.Max(0, Math.Min(opening.LeaderboardMax,
                        leaderboard.Where(entry => entry.Key == character.HeroObject).Select(entry => entry.Value).LastOrDefault())),
                    Skills = CoopTournamentOpening.SkillIds.Select(skill =>
                    {
                        SkillObject found = MBObjectManager.Instance.GetObject<SkillObject>(skill);
                        if (found == null)
                            throw new InvalidDataException("A combat skill is missing from the campaign.");
                        return Math.Max(0, Math.Min(4096, character.GetSkillValue(found)));
                    }).ToArray()
                };
                CaptureCombatProfile(character, opening.Participants[index]);
            }

            var random = new Random(Guid.ParseExact(opening.OpeningId, "N").GetHashCode());
            opening.Rounds = rounds.Select(round => round.Matches.Select(match =>
            {
                CoopTournamentTeam[] teams = match.Teams.Select(team => new CoopTournamentTeam
                {
                    Capacity = team.TeamSize,
                    Color = team.TeamColor,
                    ParticipantIds = team.Participants.Select(participant => participantIds[participant]).ToArray()
                }).ToArray();
                return new CoopTournamentMatch
                {
                    QualifiesByTeamScore = match.QualificationMode == TournamentGame.QualificationMode.TeamScore,
                    QualifyingParticipants = teams.Sum(team => team.Capacity) / 2,
                    ParticipantIds = match.Participants.Select(participant => participantIds[participant]).ToArray(),
                    WeaponCodes = CaptureWeapons(culture, teams[0].Capacity, random),
                    Teams = teams
                };
            }).ToArray()).ToArray();
        }

        private static string[] CaptureWeapons(CultureObject culture, int teamSize, Random random)
        {
            var templates = teamSize == 4 ? culture.TournamentTeamTemplatesForFourParticipant :
                teamSize == 2 ? culture.TournamentTeamTemplatesForTwoParticipant :
                culture.TournamentTeamTemplatesForOneParticipant;
            string defaultSize = teamSize == 4 ? "four" : teamSize == 2 ? "two" : "one";
            CharacterObject template = templates.Count == 0
                ? MBObjectManager.Instance.GetObject<CharacterObject>(
                    "tournament_template_empire_" + defaultSize + "_participant_set_v1")
                : templates[random.Next(templates.Count)];
            return template?.BattleEquipments.Take(teamSize)
                .Select(equipment => equipment.CalculateEquipmentCode()).ToArray();
        }
    }
}
