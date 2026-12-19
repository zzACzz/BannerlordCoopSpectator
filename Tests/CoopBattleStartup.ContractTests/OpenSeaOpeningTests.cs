using System;
using System.Globalization;
using System.Linq;
using System.Xml;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;

internal static class OpenSeaOpeningTests
{
    internal static void Run()
    {
        foreach (string terrain in new[] { "OpenSea", "CoastalSea", "River", "UnderBridge" })
        {
            Check(CoopOpenSeaOpening.SupportsScene(terrain, true), terrain + " is an ordinary naval terrain.");
            Check(!CoopOpenSeaOpening.SupportsScene(terrain, false), terrain + " requires naval scene metadata.");
        }
        Check(!CoopOpenSeaOpening.SupportsScene("Plain", true), "A land terrain cannot enter the ordinary naval route.");

        var opening = new CoopOpenSeaOpening
        {
            Schema = CoopOpenSeaOpening.CurrentSchema,
            OpeningId = Guid.NewGuid().ToString("N"),
            Session = Guid.NewGuid().ToString("N"),
            CampaignId = Guid.NewGuid().ToString("N"),
            ContentProfileId = "naval-v1:" + new string('a', 64),
            Scene = "battle_terrain_opensea_northern",
            Terrain = "OpenSea",
            SceneLevels = "",
            PlayerSide = "Defender",
            Atmosphere = new CampaignAtmosphereSnapshotMessage
            {
                NauticalUsesNavalSimulatedWater = 1, NauticalWaveStrength = 0.5f, NauticalWindY = -0.25f
            },
            Attacker = new[] { Ship("attacker_party") },
            Defender = new[] { Ship("defender_party") },
            AttackerCrew = new[] { Crew("attacker_party") },
            DefenderCrew = new[] { Crew("defender_party") }
        };

        Check(opening.IsValid(), "Identical hulls from different parties are separate ships.");
        Check(CoopOpenSeaOpening.CurrentSchema == 4, "The opening format with the owner flagship is schema 4.");
        var flagship = opening.Attacker[0];
        flagship.FigureheadId = "hawk";
        flagship.OwnerFlagshipFigureheadId = "hawk";
        flagship.IsOwnerFlagship = true;
        Check(opening.IsValid(), "A flagship names its own figurehead as the owner's flagship figurehead.");
        flagship.OwnerFlagshipFigureheadId = "boar";
        Check(!opening.IsValid(), "A flagship cannot name another figurehead as its own.");
        flagship.IsOwnerFlagship = false;
        Check(opening.IsValid(), "A ship may carry the figurehead of a flagship that is another ship.");
        flagship.OwnerFlagshipFigureheadId = null;
        Check(!opening.IsValid(), "The owner flagship figurehead is always present, empty when there is none.");
        flagship.FigureheadId = "";
        flagship.OwnerFlagshipFigureheadId = "";
        Check(!opening.ReversesMissionSides && opening.ToMissionSide("Attacker") == "Attacker" &&
            opening.ToMissionSide("Defender") == "Defender", "A regular fleet duel keeps its original mission sides.");
        VerifyDuelBinding(opening);
        VerifyBlockadeOpening(opening);
        VerifyRaidFleetOpening(opening);
        VerifyUnownedNavalMission();
        VerifyRaidPriorityModel();
        VerifyStationHandoff();
        VerifyFleetCommand();
        VerifyNumericBinding(opening);
        VerifyFleetState(opening);
        VerifyFleetOutcome(opening);
        VerifyLargeFleets(opening);
        var attacker = opening.Attacker[0];
        var defender = opening.Defender[0];
        defender.OwnerId = attacker.OwnerId;
        Check(!opening.IsValid(), "One party cannot supply both sides.");
        defender.OwnerId = "defender_party";
        attacker.HullHealth = 0f;
        Check(!opening.IsValid(), "A destroyed ship cannot start this battle.");
        attacker.HullHealth = 35f;
        attacker.Upgrades = new[] { Piece("deck", "light"), Piece("deck", "heavy") };
        Check(!opening.IsValid(), "One upgrade slot cannot contain two pieces.");
        attacker.Upgrades = new[] { Piece("deck", "light") };
        opening.Atmosphere.NauticalIsRiverBattle = 1;
        Check(!opening.IsValid(), "An open-sea capture cannot use river water settings.");
        opening.Atmosphere.NauticalIsRiverBattle = 0;
        opening.Atmosphere.NauticalWindY = float.NaN;
        Check(!opening.IsValid(), "The opening cannot transport a non-finite wind vector.");
        opening.Atmosphere.NauticalWindY = 1f;
        VerifyUnevenFleets(opening);
        VerifyRaid(opening);
        opening.ContentProfileId = "base-v1:" + new string('a', 64);
        Check(!opening.IsValid(), "The base content profile cannot claim a naval opening.");
    }

    private static void VerifyBlockadeOpening(CoopOpenSeaOpening opening)
    {
        var originalCrew = opening.AttackerCrew;
        opening.AttackerCrew = originalCrew.Concat(new[] { Crew("port_garrison") }).ToArray();
        Check(!opening.CanOpenDuel(), "Ordinary field fleet admission still requires a ship for each crew owner.");
        foreach (string kind in new[] { "BlockadeBattle", "BlockadeSallyOutBattle" })
        {
            opening.BlockadeKind = kind;
            Check(!opening.IsValid(), "A blockade requires its port identity.");
            opening.BlockadePortId = "test_port";
            Check(opening.CanOpenDuel() && opening.MatchesCampaignBattleType(kind) &&
                !opening.MatchesCampaignBattleType("FieldBattle"), "A blockade preserves its event type and shipless allied crew.");
            string other = kind == "BlockadeBattle" ? "BlockadeSallyOutBattle" : "BlockadeBattle";
            Check(opening.MatchesFleetEncounter(kind, "test_port", true, true, false) &&
                !opening.MatchesFleetEncounter(other, "test_port", true, true, false) &&
                !opening.MatchesFleetEncounter(kind, "other_port", true, true, false),
                "Fleet writeback requires the same blockade subtype and port.");
            Check(CoopOpenSeaOpening.SupportsFleetEncounter(kind, true, true, true, false) &&
                !CoopOpenSeaOpening.SupportsFleetEncounter(kind, true, true, false, false) &&
                !CoopOpenSeaOpening.SupportsFleetEncounter(kind, true, false, false, false) &&
                !CoopOpenSeaOpening.SupportsFleetEncounter(kind, false, true, true, false) &&
                !CoopOpenSeaOpening.SupportsFleetEncounter(kind, true, true, true, true),
                "A blockade can open only as a naval encounter at a port.");
            opening.BlockadePortId = null;
        }
        opening.BlockadeKind = "Siege";
        opening.BlockadePortId = "test_port";
        Check(!opening.IsValid(), "A land siege cannot claim the blockade route.");
        opening.BlockadeKind = null;
        Check(!opening.IsValid(), "A port alone does not bind a blockade event.");
        opening.BlockadePortId = null;
        opening.AttackerCrew = originalCrew;
        Check(opening.CanOpenDuel() && opening.MatchesCampaignBattleType("FieldBattle") &&
            !opening.MatchesCampaignBattleType("BlockadeBattle"), "Legacy field openings retain the field encounter identity.");
    }

    // A relief fleet that interrupts a seaborne village raid fights inside the
    // raid map event, which sits on the village and is not a naval map event.
    private static void VerifyRaidFleetOpening(CoopOpenSeaOpening opening)
    {
        Check(CoopOpenSeaOpening.SupportsFleetEncounter("Raid", false, true, false, true) &&
            !CoopOpenSeaOpening.SupportsFleetEncounter("Raid", false, true, false, false) &&
            !CoopOpenSeaOpening.SupportsFleetEncounter("Raid", true, true, false, false) &&
            !CoopOpenSeaOpening.SupportsFleetEncounter("Raid", false, false, false, true) &&
            !CoopOpenSeaOpening.SupportsFleetEncounter("FieldBattle", true, true, false, true) &&
            !CoopOpenSeaOpening.SupportsFleetEncounter("IsForcingSupplies", false, true, false, true),
            "Only a village raid on the stock fleet route may open as a fleet battle.");
        Check(CoopOpenSeaOpening.SupportsFleetEncounter("FieldBattle", true, false, false, false) &&
            !CoopOpenSeaOpening.SupportsFleetEncounter("FieldBattle", false, false, false, false) &&
            !CoopOpenSeaOpening.SupportsFleetEncounter("FieldBattle", true, true, false, false),
            "An ordinary fleet battle stays a naval field battle without a settlement.");
        Check(!opening.MatchesFleetEncounter("Raid", "test_village", false, false, true) &&
            opening.MatchesFleetEncounter("FieldBattle", null, true, false, false),
            "An ordinary fleet opening cannot write back into a village raid.");

        opening.RaidFleetVillageId = "test_village";
        Check(opening.IsRaidFleet && !opening.IsRaid && !opening.IsBlockade && opening.CanOpenDuel() &&
            opening.ScenarioKind == CoopOpenSeaOpening.DuelScenario &&
            opening.MatchesCampaignBattleType("Raid") && !opening.MatchesCampaignBattleType("FieldBattle"),
            "A raid fleet opening is a fleet duel that keeps the raid event type.");
        Check(opening.MatchesFleetEncounter("Raid", "test_village", false, false, true) &&
            !opening.MatchesFleetEncounter("Raid", "other_village", false, false, true) &&
            !opening.MatchesFleetEncounter("Raid", "test_village", false, false, false) &&
            !opening.MatchesFleetEncounter("FieldBattle", null, true, false, false) &&
            !opening.MatchesFleetEncounter("FieldBattle", "test_village", true, false, true),
            "Raid fleet writeback requires the same village raid.");
        VerifyDuelBinding(opening);

        opening.BlockadeKind = "BlockadeBattle";
        opening.BlockadePortId = "test_port";
        Check(!opening.IsValid(), "One opening cannot be both a blockade and a raid fleet battle.");
        opening.BlockadeKind = opening.BlockadePortId = null;
        opening.RaidFleetVillageId = " ";
        Check(!opening.IsValid(), "A raid fleet battle requires its village identity.");
        opening.RaidFleetVillageId = null;
        Check(opening.CanOpenDuel() && opening.MatchesCampaignBattleType("FieldBattle"),
            "Clearing the village restores the ordinary fleet opening.");
    }

    private static void VerifyRaidPriorityModel()
    {
        const string stock = CoopOpenSeaOpening.StockRaidPriorityModel;
        const string story = CoopOpenSeaOpening.StoryRaidPriorityModel;
        Check(CoopOpenSeaOpening.IsStockRaidPriorityModel(stock, null) &&
            CoopOpenSeaOpening.IsStockRaidPriorityModel(story, stock),
            "The stock model and the story campaign wrapper over it keep the stock raid order.");
        Check(!CoopOpenSeaOpening.IsStockRaidPriorityModel(story, null) &&
            !CoopOpenSeaOpening.IsStockRaidPriorityModel(story, "Other.Mod.Model") &&
            !CoopOpenSeaOpening.IsStockRaidPriorityModel("Other.Mod.Model", stock) &&
            !CoopOpenSeaOpening.IsStockRaidPriorityModel(null, null),
            "A foreign model, or a wrapper over one, cannot supply the raid order.");
        string replaced = CoopOpenSeaOpening.RaidCaptureFailureMessage("Other.Mod.Model");
        string unknown = CoopOpenSeaOpening.RaidCaptureFailureMessage(null);
        Check(replaced.Contains("host plays it alone") && replaced.Contains("Other.Mod.Model") &&
            replaced.Contains("Disable that mod") && unknown.Contains("host plays it alone") &&
            unknown.Contains("rgl_log"), "A failed raid capture tells the players what to do.");
    }

    private static void VerifyStationHandoff()
    {
        Check(CoopOpenSeaStationHandoff.Offers(true, true, false, false, true, false),
            "A station held by a friendly NPC is offered to the local fighter.");
        Check(!CoopOpenSeaStationHandoff.Offers(false, true, false, false, true, false) &&
            !CoopOpenSeaStationHandoff.Offers(true, false, false, false, true, false) &&
            !CoopOpenSeaStationHandoff.Offers(true, true, true, false, true, false) &&
            !CoopOpenSeaStationHandoff.Offers(true, true, false, true, true, false) &&
            !CoopOpenSeaStationHandoff.Offers(true, true, false, false, false, false) &&
            !CoopOpenSeaStationHandoff.Offers(true, true, false, false, true, true),
            "Another player, an enemy, an inactive occupant or a station closed to players keeps its place.");
    }

    private static void VerifyFleetCommand()
    {
        int[] fleet = { 0, 1, 2 };
        int[] none = new int[0];
        Check(CoopOpenSeaFleetCommand.Resolve(1, fleet, true, none, none, fleet, out var all) == 1 && all.SequenceEqual(fleet),
            "The side commander commands every ship while no captain is assigned.");
        Check(CoopOpenSeaFleetCommand.Resolve(0, none, true, none, new[] { 2, 1 }, fleet, out var captain) == 2 &&
            captain.SequenceEqual(new[] { 1, 2 }) &&
            CoopOpenSeaFleetCommand.Resolve(1, fleet, true, new[] { 1, 2 }, none, fleet, out var rest) == 1 &&
            rest.SequenceEqual(new[] { 0 }),
            "One captain commands several ships and the commander keeps the rest.");
        Check(CoopOpenSeaFleetCommand.Resolve(0, none, true, none, fleet, fleet, out var whole) == 2 && whole.SequenceEqual(fleet) &&
            CoopOpenSeaFleetCommand.Resolve(1, fleet, true, fleet, none, fleet, out var left) == 0 && left.Length == 0,
            "One captain may command the whole fleet, which leaves the commander without ships.");
        Check(CoopOpenSeaFleetCommand.Resolve(1, fleet, true, new[] { 1 }, new[] { 2 }, fleet, out var own) == 1 &&
            own.SequenceEqual(new[] { 0, 2 }),
            "A commander who captains a ship himself keeps it.");
        Check(CoopOpenSeaFleetCommand.Resolve(0, none, true, none, none, fleet, out var nobody) == 0 && nobody.Length == 0 &&
            CoopOpenSeaFleetCommand.Resolve(0, none, true, none, new[] { 5 }, fleet, out var lost) == 0 && lost.Length == 0,
            "A fighter without ships, or a captain of a ship that is gone, commands nothing.");
        Check(CoopOpenSeaFleetCommand.Resolve(1, fleet, false, new[] { 1, 2 }, none, fleet, out var early) == 1 &&
            early.SequenceEqual(fleet) &&
            CoopOpenSeaFleetCommand.Resolve(0, none, false, none, new[] { 1, 2 }, fleet, out var waiting) == 0 && waiting.Length == 0,
            "Captains take over at the battle start; until then the commander assigns the whole fleet.");
    }

    private static void VerifyUnownedNavalMission()
    {
        Check(CoopUnownedNavalMission.Matches(new[]
            {
                "TaleWorlds.MountAndBlade.MissionOptionsComponent", CoopUnownedNavalMission.ShipsLogicType
            }), "A stock naval battle without a protected opening is recognized by its ship logic.");
        Check(!CoopUnownedNavalMission.Matches(new[]
            {
                "TaleWorlds.MountAndBlade.BattleAgentLogic", null,
                "NavalDLC.Missions.MissionLogics.CivilianPortShipSpawnMissionLogic", "SandBox.Missions.MissionLogics.HideoutMissionController"
            }) && !CoopUnownedNavalMission.Matches(new string[0]) && !CoopUnownedNavalMission.Matches(null),
            "Land battles and civilian port visits keep their existing routes.");
        Check(CoopUnownedNavalMission.PlayerMessage.Contains("host plays it alone") &&
            CoopUnownedNavalMission.PlayerMessage.Contains("guests stay on the campaign map"),
            "The refusal tells the players what to do.");
    }

    private static void VerifyDuelBinding(CoopOpenSeaOpening opening)
    {
        string digest = new string('A', 64);
        string wire = CoopOpenSeaSceneBinding.Encode(opening, digest);
        Check(CoopOpenSeaSceneBinding.TryDecode(wire, out var decoded) &&
            decoded.OpeningId == opening.OpeningId && decoded.Digest == digest &&
            decoded.SceneLevels == opening.SceneLevels && !decoded.MapPatch.HasValue &&
            decoded.Atmosphere.NauticalWaveStrength == opening.Atmosphere.NauticalWaveStrength &&
            decoded.Atmosphere.NauticalWindY == opening.Atmosphere.NauticalWindY,
            "The client and server must use the same scene, opening and water settings.");
        Check(!CoopOpenSeaSceneBinding.TryDecode(wire.Replace("|0.5|", "|NaN|"), out _),
            "The network binding must reject non-finite water parameters.");
        Check(!CoopOpenSeaSceneBinding.TryDecode(wire.Replace(digest, new string('G', 64)), out _),
            "The network binding must reject a malformed opening digest.");
        opening.SceneHasMapPatch = true;
        Check(!opening.CanOpenDuel(), "The open-sea route rejects a patch without a valid encounter direction.");
        opening.SceneHasMapPatch = false;
        int available = opening.AttackerCrew[0].HealthyCount;
        opening.AttackerCrew[0].HealthyCount = opening.Attacker[0].Parameters.MainDeckCrewCapacity;
        Check(opening.CanOpenDuel(), "A crew filling the main deck can enter the naval duel.");
        opening.AttackerCrew[0].HealthyCount++;
        Check(opening.CanOpenDuel(), "A crew larger than the main deck can deploy in waves.");
        opening.AttackerCrew[0].HealthyCount = CoopOpenSeaOpening.MaxAvailableCrewPerSide + 1;
        Check(!opening.CanOpenDuel() && opening.IsValid(), "A roster beyond the network safety limit remains in the campaign.");
        opening.AttackerCrew[0].HealthyCount = available;
    }

    private static void VerifyFleetState(CoopOpenSeaOpening opening)
    {
        string digest = new string('A', 64);
        var fleet = CoopOpenSeaFleetState.Initial(opening, digest);
        Check(fleet.Matches(opening, digest, 0), "The initial state must match the two admitted ships.");
        Check(!fleet.Matches(opening, digest, 1), "The same revision cannot be accepted twice.");
        fleet.Revision++;
        fleet.Defender[0].HullHealth = 0f;
        Check(!fleet.Matches(opening, digest, 1), "Zero hull requires a recorded sinking.");
        fleet.Defender[0].Sunk = true;
        Check(fleet.Matches(opening, digest, 1), "A valid sinking is bound to the restored ship.");
        Check(!fleet.Matches(opening, new string('B', 64), 1), "A result for another opening digest must be rejected.");
        fleet.Defender[0].RandomValue++;
        Check(!fleet.Matches(opening, digest, 1), "A replacement ship of the same hull must be rejected.");
        fleet.Defender[0].RandomValue--;
        fleet.Attacker[0].SailHealth = opening.Attacker[0].SailHealth + 1f;
        Check(!fleet.Matches(opening, digest, 1), "The result cannot create sail durability.");
    }

    private static void VerifyFleetOutcome(CoopOpenSeaOpening opening)
    {
        string digest = new string('A', 64);
        string originalPlayerSide = opening.PlayerSide;
        foreach (string player in new[] { "Attacker", "Defender" })
        foreach (bool victory in new[] { true, false })
        {
            opening.PlayerSide = player;
            string winner = victory ? player : player == "Attacker" ? "Defender" : "Attacker";
            var fleet = CoopOpenSeaFleetState.Initial(opening, digest);
            fleet.Revision++;
            Check(!fleet.MatchesOutcome(opening, digest, 1, winner, player),
                "An initial/damage-only fleet cannot stand in for an authoritative battle outcome.");
            fleet.Outcome = new CoopOpenSeaBattleOutcome { WinnerSide = winner, PlayerSide = player };
            Check(fleet.MatchesOutcome(opening, digest, 1, winner, player),
                "Native victory or defeat is accepted for either canonical campaign side.");
            fleet.Outcome.EnemyRetreated = true;
            Check(fleet.MatchesOutcome(opening, digest, 1, winner, player) == victory,
                "Enemy retreat means a campaign-player victory, independently of defender/attacker.");
            fleet.Outcome.EnemyRetreated = false;
            var winningShip = (winner == "Attacker" ? fleet.Attacker : fleet.Defender)[0];
            var losingShip = (winner == "Attacker" ? fleet.Defender : fleet.Attacker)[0];
            winningShip.Captured = true;
            Check(!fleet.MatchesOutcome(opening, digest, 1, winner, player), "The winning side cannot be included in the losing captured fleet.");
            winningShip.Captured = false;
            losingShip.Captured = true;
            Check(fleet.MatchesOutcome(opening, digest, 1, winner, player), "A surviving losing ship may be passed to native capture/loot.");
            losingShip.Retreated = true;
            Check(!fleet.MatchesOutcome(opening, digest, 1, winner, player), "A ship that left the battlefield cannot also be captured there.");
            losingShip.Captured = false;
            Check(fleet.MatchesOutcome(opening, digest, 1, winner, player), "An actually retreated survivor remains in the protected fleet result.");
            losingShip.Retreated = false;
            losingShip.HullHealth = 0; losingShip.Sunk = true; losingShip.Captured = true;
            Check(!fleet.MatchesOutcome(opening, digest, 1, winner, player), "A destroyed ship cannot be loot.");
            losingShip.Captured = false;
            Check(fleet.MatchesOutcome(opening, digest, 1, winner, player), "Destroyed ships retain their exact identity for native destruction.");
            fleet.Outcome.WinnerSide = winner == "Attacker" ? "Defender" : "Attacker";
            Check(!fleet.MatchesOutcome(opening, digest, 1, winner, player), "Fleet and crew winners must agree.");
            fleet.Outcome.WinnerSide = winner;
            string oppositePlayer = player == "Attacker" ? "Defender" : "Attacker";
            fleet.Outcome.PlayerSide = oppositePlayer;
            Check(!fleet.MatchesOutcome(opening, digest, 1, winner, oppositePlayer), "Selected viewing side cannot replace the captured campaign player side.");
        }
        opening.PlayerSide = originalPlayerSide;
    }

    private static void VerifyNumericBinding(CoopOpenSeaOpening opening)
    {
        var atmosphere = opening.Atmosphere;
        var previous = (atmosphere.NauticalWaveStrength, atmosphere.NauticalWindX, atmosphere.NauticalWindY);
        atmosphere.NauticalWaveStrength = 0.151622832f;
        atmosphere.NauticalWindX = 0.0127316946f;
        atmosphere.NauticalWindY = -0.451218039f;
        string digest = new string('A', 64);
        string header = opening.OpeningId + "|" + digest + "|" + opening.SceneLevels;
        string legacy = header + "|0.151622832|0.0127316946|-0.451218039|0|0|0";
        string modern = header + "|0.15162283|0.012731695|-0.45121804|0|0|0";
        if (opening.SceneHasMapPatch)
        {
            legacy += "|0.2|0.333333343|-0.81|-0.58";
            modern += "|0.2|0.33333334|-0.81|-0.58";
        }
        foreach (string wire in new[] { legacy, modern })
        {
            Check(CoopOpenSeaSceneBinding.TryDecode(wire, out var binding) &&
                binding.MatchesOpening(opening, digest),
                "Framework and Core representations of the same captured floats must admit the same opening.");
            Check(!binding.MatchesOpening(opening, new string('B', 64)),
                "Numeric equivalence must not admit a different opening digest.");
        }

        string[] original = legacy.Split('|');
        for (int index = 0; index < original.Length; index++)
        {
            string[] changed = (string[])original.Clone();
            if (index == 0)
                changed[index] = Guid.NewGuid().ToString("N");
            else if (index == 1)
                changed[index] = new string('B', 64);
            else if (index == 2)
                changed[index] = "other_level";
            else if (index >= 6 && index <= 8)
                changed[index] = "1";
            else
                changed[index] = MathF.BitIncrement(float.Parse(original[index], CultureInfo.InvariantCulture))
                    .ToString("R", CultureInfo.InvariantCulture);
            Check(CoopOpenSeaSceneBinding.TryDecode(string.Join("|", changed), out var binding) &&
                !binding.MatchesOpening(opening, digest),
                "A changed scene field, including a one-step float difference, must reject the opening. Field " + index);
        }

        string differentPatchShape = opening.SceneHasMapPatch
            ? string.Join("|", original.Take(9))
            : legacy + "|0.2|0.333333343|-0.81|-0.58";
        Check(CoopOpenSeaSceneBinding.TryDecode(differentPatchShape, out var differentPatch) &&
            !differentPatch.MatchesOpening(opening, digest),
            "Adding or removing the coastal patch must reject the opening.");
        (atmosphere.NauticalWaveStrength, atmosphere.NauticalWindX, atmosphere.NauticalWindY) = previous;
    }

    private static void VerifyUnevenFleets(CoopOpenSeaOpening opening)
    {
        var second = Ship(opening.Defender[0].OwnerId);
        opening.Defender = new[] { opening.Defender[0], second };
        Check(!opening.IsValid(), "A repeated ship identity on the same side is ambiguous.");
        second.RandomValue++;
        Check(opening.IsValid(), "One party can field two separate ships with the same hull.");
        Check(opening.CanOpenDuel(), "One ship can fight two ships in the open-sea mission.");

        string digest = new string('A', 64);
        var fleet = CoopOpenSeaFleetState.Initial(opening, digest);
        fleet.Revision++;
        fleet.Defender[1].HullHealth--;
        Check(fleet.Matches(opening, digest, 1), "Damage is admitted on the second of two defender ships.");
        Array.Reverse(fleet.Defender);
        Check(!fleet.Matches(opening, digest, 1), "Changing fleet order cannot redirect damage to another ship.");
        fleet.Defender = new[] { fleet.Defender[1] };
        Check(!fleet.Matches(opening, digest, 1), "A result cannot omit a ship.");

        var third = Ship(second.OwnerId);
        third.RandomValue = second.RandomValue + 1;
        opening.Defender = new[] { opening.Defender[0], second, third };
        opening.Terrain = "CoastalSea";
        opening.Scene = "battle_terrain_coastal_07";
        Check(opening.CanOpenDuel(), "The authored coastal scene can open without a terrain patch.");
        var fourth = Ship(third.OwnerId);
        fourth.RandomValue = third.RandomValue + 1;
        (opening.Attacker, opening.Defender) = (new[] { opening.Defender[0], second, third, fourth }, opening.Attacker);
        (opening.AttackerCrew, opening.DefenderCrew) = (opening.DefenderCrew, opening.AttackerCrew);
        opening.SceneHasMapPatch = true;
        opening.PatchX = 0.2f;
        opening.PatchY = 1f / 3f;
        opening.EncounterDirectionX = -0.81f;
        opening.EncounterDirectionY = -0.58f;
        Check(opening.CanOpenDuel(), "The observed coastal scenario admits four attackers against one defender.");
        string wire = CoopOpenSeaSceneBinding.Encode(opening, digest);
        Check(CoopOpenSeaSceneBinding.TryDecode(wire, out var decoded) &&
            decoded.MapPatch is { } patch &&
            patch == (opening.PatchX, opening.PatchY, opening.EncounterDirectionX, opening.EncounterDirectionY),
            "The server and client can reconstruct the exact coastal coordinates and encounter direction.");
        VerifyNumericBinding(opening);
        Check(!CoopOpenSeaSceneBinding.TryDecode(wire + "|0", out _) &&
            !CoopOpenSeaSceneBinding.TryDecode(wire.Substring(0, wire.LastIndexOf('|')), out _),
            "Partial and oversized coastal patch descriptors must be rejected.");
        opening.PatchX = 1.1f;
        Check(!opening.CanOpenDuel(), "A coastal coordinate outside the world-map patch must be rejected.");
        opening.PatchX = 0.2f;
        opening.EncounterDirectionX = opening.EncounterDirectionY = 0f;
        Check(!opening.CanOpenDuel(), "A coastal patch without an encounter direction must be rejected.");
        opening.EncounterDirectionX = -0.81f;
        opening.EncounterDirectionY = -0.58f;
        opening.Scene = "battle_terrain_coastal_011";
        VerifyCoastalSceneAdmission(opening, digest);
        opening.Terrain = "OpenSea";
        opening.Scene = "battle_terrain_opensea_northern";
        Check(opening.CanOpenDuel(), "The native open-sea scene accepts its captured patch.");
        opening.Scene = "battle_terrain_opensea_southern";
        opening.PatchX = 0.13333334f;
        opening.PatchY = 0.6666667f;
        opening.EncounterDirectionX = -0.691067457f;
        opening.EncounterDirectionY = -0.722790241f;
        string openSeaWire = CoopOpenSeaSceneBinding.Encode(opening, digest);
        Check(CoopOpenSeaSceneBinding.TryDecode(openSeaWire, out var seaBinding) &&
            seaBinding.MatchesOpening(opening, digest) && seaBinding.MapPatch.HasValue,
            "The observed southern open-sea patch is preserved on the wire.");
        opening.PatchX = 1.1f;
        Check(!opening.CanOpenDuel(), "An out-of-map coordinate cannot enter the open-sea mission.");
        opening.PatchX = 0.2f;
        opening.Scene = "unregistered_sea_scene";
        Check(!opening.CanOpenDuel(), "A patch cannot admit a foreign open-sea scene.");
        opening.Scene = "battle_terrain_opensea_northern";
        opening.SceneHasMapPatch = false;
        Check(opening.CanOpenDuel(), "Four attackers against one defender are equally eligible on the open sea.");
        VerifyRiverSceneAdmission(opening, digest);
    }

    private static void VerifyLargeFleets(CoopOpenSeaOpening opening)
    {
        var original = (opening.Attacker, opening.Defender);
        var crews = (opening.AttackerCrew[0].HealthyCount, opening.DefenderCrew[0].HealthyCount);
        CoopOpenSeaShip[] Fleet(string owner, int count) => Enumerable.Range(1, count).Select(index =>
        {
            var ship = Ship(owner);
            ship.RandomValue = index;
            return ship;
        }).ToArray();

        int limit = CoopOpenSeaOpening.MaxDeployedShipsPerSide;
        opening.Attacker = Fleet(original.Attacker[0].OwnerId, limit);
        opening.Defender = Fleet(original.Defender[0].OwnerId, limit);
        opening.AttackerCrew[0].HealthyCount = opening.DefenderCrew[0].HealthyCount = 100;
        Check(opening.CanOpenDuel(), "Both sides can independently fill all native ship formations.");
        string digest = new string('A', 64);
        var fleet = CoopOpenSeaFleetState.Initial(opening, digest);
        Check(fleet.Attacker.Length == limit && fleet.Defender.Length == limit && fleet.Matches(opening, digest, 0),
            "The fleet state retains all ships and side identities at the supported limit.");
        opening.DefenderCrew[0].HealthyCount = limit - 1;
        Check(!opening.CanOpenDuel(), "A side with too few healthy fighters cannot silently omit a captured ship.");
        opening.DefenderCrew[0].HealthyCount = limit;
        Check(opening.CanOpenDuel(), "Exactly one available fighter per hull satisfies native ship assignment.");
        opening.Attacker = Fleet(original.Attacker[0].OwnerId, limit + 1);
        Check(!opening.CanOpenDuel() && opening.IsValid(), "A fleet exceeding the native formation limit stays in campaign.");
        (opening.Attacker, opening.Defender) = original;
        (opening.AttackerCrew[0].HealthyCount, opening.DefenderCrew[0].HealthyCount) = crews;
    }

    private static void VerifyCoastalSceneAdmission(CoopOpenSeaOpening opening, string digest)
    {
        XmlDocument Read(string markup)
        {
            var document = new XmlDocument { XmlResolver = null };
            document.LoadXml(markup);
            return document;
        }

        const string selected = "<Scene id='battle_terrain_coastal_011' terrain='CoastalSea' is_naval='true'/>";
        XmlDocument Registry(string entries) => Read("<SPBattleScenes>" + entries + "</SPBattleScenes>");
        Check(opening.CanOpenDuel() && opening.MatchesSceneRegistry(Registry(selected)),
            "Another official coastal scene can enter the same naval route.");
        Check(!opening.MatchesSceneRegistry(Registry(selected + selected)), "A duplicate registry identity is ambiguous.");
        Check(!opening.MatchesSceneRegistry(Registry(selected.Replace("CoastalSea", "River"))) &&
            !opening.MatchesSceneRegistry(Registry(selected.Replace("true", "false"))) &&
            !opening.MatchesSceneRegistry(Registry(selected.Replace("011", "01"))),
            "A registry entry must match the requested name, terrain and naval flag.");

        const string first = "<path name='spawn_path_01'><points><point/><point/></points></path>";
        const string second = "<path name='spawn_path_02'><points><point/><point/></points></path>";
        XmlDocument Scene(string paths, string name = "battle_terrain_coastal_011") =>
            Read("<scene name='" + name + "'><Paths>" + paths + "</Paths></scene>");
        Check(opening.HasAuthoredDeployment(Scene(first + second)), "Coastal deployment uses authored spawn paths.");
        Check(!opening.HasAuthoredDeployment(Scene(first)) &&
            !opening.HasAuthoredDeployment(Scene(first + second.Replace("<point/><point/>", "<point/>"))) &&
            !opening.HasAuthoredDeployment(Scene(first + second.Replace("_02", "_32"))) &&
            !opening.HasAuthoredDeployment(Scene(first + first + second)) &&
            !opening.HasAuthoredDeployment(Scene(first + second, "battle_terrain_coastal_07")),
            "Missing, incomplete, out-of-range, duplicate or foreign paths do not establish deployment.");
        string wire = CoopOpenSeaSceneBinding.Encode(opening, digest);
        Check(CoopOpenSeaSceneBinding.TryDecode(wire, out var binding) && binding.MatchesOpening(opening, digest),
            "The same scene binding preserves the other coastal opening and its map patch.");
    }

    private static void VerifyRiverSceneAdmission(CoopOpenSeaOpening opening, string digest)
    {
        opening.Scene = "river_bt_aserai_01_4x4km";
        opening.Atmosphere.NauticalIsRiverBattle = 1;
        var registry = new XmlDocument();
        registry.LoadXml("<SPBattleScenes><Scene id='river_bt_aserai_01_4x4km' terrain='River' is_naval='true'/>" +
            "<Scene id='river_bt_aserai_01_4x4km' terrain='UnderBridge' is_naval='true'/></SPBattleScenes>");
        var scene = new XmlDocument();
        scene.LoadXml("<scene name='river_bt_aserai_01_4x4km'><Paths><path name='spawn_path_01'>" +
            "<points><point/><point/><point/></points></path></Paths></scene>");
        foreach (string terrain in new[] { "River", "UnderBridge" })
        {
            opening.Terrain = terrain;
            Check(opening.CanOpenDuel() && opening.MatchesSceneRegistry(registry) && opening.HasAuthoredDeployment(scene),
                terrain + " admits its exact registry entry and a shared route.");
            foreach (bool withPatch in new[] { false, true })
            {
                opening.SceneHasMapPatch = withPatch;
                string wire = CoopOpenSeaSceneBinding.Encode(opening, digest);
                Check(CoopOpenSeaSceneBinding.TryDecode(wire, out var river) && river.MatchesOpening(opening, digest) &&
                    river.MapPatch.HasValue == withPatch && river.Atmosphere.NauticalIsRiverBattle == 1,
                    terrain + " preserves its captured river flag and optional patch.");
                Check(!CoopOpenSeaSceneBinding.TryDecode(wire.Substring(0, wire.Length - 1) + "2", out _),
                    "An invalid river flag cannot initialize a mission.");
                Check(CoopOpenSeaSceneBinding.TryDecode(wire.Substring(0, wire.Length - 2), out var legacy) &&
                    legacy.Atmosphere.NauticalIsRiverBattle == 0 && !legacy.MatchesOpening(opening, digest),
                    "An old sea descriptor cannot replace a captured river descriptor.");
            }
        }
        float x = opening.PatchX;
        opening.PatchX = -0.5f;
        Check(!opening.CanOpenDuel(), "A river patch outside the normalized map is rejected.");
        opening.PatchX = x;
        registry.DocumentElement.RemoveChild(registry.DocumentElement.LastChild);
        Check(!opening.MatchesSceneRegistry(registry), "The bridge route needs its own exact terrain row.");
        opening.SceneHasMapPatch = false;
    }

    private static void VerifyRaid(CoopOpenSeaOpening opening)
    {
        opening.Terrain = null;
        opening.Atmosphere.NauticalIsRiverBattle = 0;
        opening.Scene = "nord_village_e_navalraid";
        opening.SceneLevels = CoopOpenSeaOpening.RaidLevel;
        opening.RaidSettlementId = "castle_village_N1_1";
        opening.RaidCampaignBattleType = "Raid";
        opening.RaidNavalSide = "Attacker";
        opening.RaidSelection = new[]
        {
            new CoopNavalRaidSelection { CharacterId = "nord_troop", HealthyCount = 8 }
        };
        opening.RaidSelectedCount = 8;
        opening.RaidAttackerOrder = new[] { Crew(opening.AttackerCrew[0].PartyId) };
        opening.RaidDefenderOrder = new[] { Crew(opening.DefenderCrew[0].PartyId) };
        Check(!opening.IsValid(), "The raid cannot assign a fleet to the land side.");
        opening.Defender = Array.Empty<CoopOpenSeaShip>();
        Check(opening.IsValid(), "A raid uses the selected shipboard roster and no defending fleet.");
        VerifyRaidNetworkBinding(opening);
        VerifyAuthoredRaidLanding(opening);
        VerifyRaidTroopOrder(opening);
        opening.SceneHasMapPatch = true;
        Check(!opening.IsValid(), "The authored raid scene cannot be replaced by a generated field patch.");
        opening.SceneHasMapPatch = false;
        opening.RaidSelection[0].HealthyCount = 0;
        Check(!opening.IsValid(), "The selected raid roster must contain healthy troops.");
        opening.RaidSelection[0].HealthyCount = 11;
        Check(!opening.IsValid(), "A raid cannot select more healthy troops than the naval side owns.");
        opening.RaidSelection[0].HealthyCount = 8;
        opening.AttackerCrew[0].HealthyCount = 0;
        Check(!opening.IsValid(), "The raid side must have an available crew roster.");
        opening.AttackerCrew[0].HealthyCount = 10;
        opening.AttackerCrew[0].PartyId = opening.DefenderCrew[0].PartyId;
        Check(!opening.IsValid(), "A party cannot supply crew and troops to the opposing side.");
        opening.AttackerCrew[0].PartyId = "defender_party";
    }

    private static void VerifyRaidNetworkBinding(CoopOpenSeaOpening opening)
    {
        Check(opening.ScenarioKind == CoopOpenSeaOpening.RaidScenario && !opening.CanOpenDuel(),
            "A native village landing never uses the fleet-duel scenario.");
        Check(!opening.ReversesMissionSides && opening.ToMissionSide("Attacker") == "Attacker" &&
            opening.ToMissionSide("Defender") == "Defender", "An attacking sea force already matches the native raid.");
        Check(!opening.CanOpenRaid(), "The native campaign raid selection cannot launch with four ships.");
        var originalFleet = opening.Attacker;
        opening.Attacker = originalFleet.Take(CoopOpenSeaOpening.RaidMaxShips).ToArray();
        Check(opening.CanOpenRaid() && opening.CanOpenNetworkBattle(), "A single naval force of up to three hulls can launch a raid.");
        Check(opening.MatchesCampaignBattleType("Raid") && !opening.MatchesCampaignBattleType("FieldBattle"),
            "The exact captured map-event type owns the result even if two types share the same scene.");
        string digest = new string('B', 64);
        string wire = CoopOpenSeaSceneBinding.Encode(opening, digest);
        var scenario = new BattleScenarioContextMessage { ScenarioKind = opening.ScenarioKind, NavalSceneBinding = wire };
        Check(CoopOpenSeaSceneBinding.TryDecodeForScenario(scenario, out var binding) && binding.IsRaid &&
            binding.MatchesOpening(opening, digest), "The client binds the exact authored raid level and opening.");
        scenario.ScenarioKind = CoopOpenSeaOpening.DuelScenario;
        Check(!CoopOpenSeaSceneBinding.TryDecodeForScenario(scenario, out _), "A raid binding cannot be used for a fleet duel.");
        Check(!CoopOpenSeaSceneBinding.TryDecode(wire + "|1", out _), "A raid binding cannot use the river flag.");
        Check(!CoopOpenSeaSceneBinding.TryDecode(wire + "|0.1|0.2|1|0", out _), "A raid binding cannot use a map patch.");
        var originalSide = opening.PlayerSide;
        opening.PlayerSide = "Defender";
        Check(opening.HasShoreHost && opening.CanOpenRaid(), "The campaign host may play on shore without a hull.");
        opening.PlayerSide = "Attacker";
        Check(!opening.HasShoreHost && opening.CanOpenRaid(), "The campaign host may play aboard the naval force.");
        opening.PlayerSide = originalSide;
        (opening.Attacker, opening.Defender) = (opening.Defender, opening.Attacker);
        (opening.AttackerCrew, opening.DefenderCrew) = (opening.DefenderCrew, opening.AttackerCrew);
        (opening.RaidAttackerOrder, opening.RaidDefenderOrder) = (opening.RaidDefenderOrder, opening.RaidAttackerOrder);
        opening.RaidNavalSide = "Defender";
        Check(opening.IsValid() && opening.CanOpenNetworkBattle(), "A defending sea force can launch on the native attacker team.");
        Check(opening.ReversesMissionSides && opening.ToMissionSide("Defender") == "Attacker" &&
            opening.ToMissionSide("Attacker") == "Defender" && opening.ToMissionSide("None") == "None" &&
            opening.ToMissionSide(opening.ToMissionSide("Attacker")) == "Attacker" &&
            opening.ToMissionSide(opening.ToMissionSide("Defender")) == "Defender" &&
            opening.ToMissionSide(null) == null && opening.ToMissionSide("Unknown") == "Unknown",
            "Only the two combat sides reverse and tactical side conversion is reversible.");
        opening.PlayerSide = "Attacker";
        Check(opening.HasShoreHost && opening.CanOpenNetworkBattle(), "The original campaign attacker can host from shore.");
        opening.PlayerSide = "Defender";
        Check(!opening.HasShoreHost && opening.CanOpenNetworkBattle(), "The original campaign defender can host the sea force.");
        Check(CoopOpenSeaSceneBinding.TryDecodeForScenario(new BattleScenarioContextMessage
        {
            ScenarioKind = opening.ScenarioKind, NavalSceneBinding = CoopOpenSeaSceneBinding.Encode(opening, digest)
        }, out var flippedBinding) && flippedBinding.MatchesOpening(opening, digest),
            "A defending sea force binds the same authored scene contract.");
        var result = CoopOpenSeaFleetState.Initial(opening, digest);
        result.Revision++;
        result.Outcome = new CoopOpenSeaBattleOutcome { WinnerSide = "Defender", PlayerSide = "Defender" };
        Check(result.MatchesOutcome(opening, digest, 1, "Defender", "Defender"),
            "A seaborne victory is published on the original campaign defender side.");
        result.Outcome.WinnerSide = "Attacker";
        Check(result.MatchesOutcome(opening, digest, 1, "Attacker", "Defender"),
            "A shore victory leaves the defeated sea force on the original defender side.");
        (result.Attacker, result.Defender) = (result.Defender, result.Attacker);
        Check(!result.MatchesOutcome(opening, digest, 1, "Attacker", "Defender"),
            "The campaign refuses a result with its fleet indexed by native mission side.");
        var defendingFleet = opening.Defender;
        opening.Defender = originalFleet;
        Check(!opening.CanOpenNetworkBattle(), "The sea-side hull limit also applies to the campaign defender.");
        opening.Defender = defendingFleet;
        var defendingOrder = opening.RaidDefenderOrder;
        opening.RaidDefenderOrder = new[] { Crew(defendingOrder[0].PartyId) };
        opening.RaidDefenderOrder[0].HealthyCount = opening.Defender.Length - 1;
        Check(!opening.CanOpenNetworkBattle(), "The sea-side crew limit uses the campaign defender's ranked order.");
        opening.RaidDefenderOrder = defendingOrder;
        opening.PlayerSide = originalSide;
        opening.RaidNavalSide = "Attacker";
        (opening.AttackerCrew, opening.DefenderCrew) = (opening.DefenderCrew, opening.AttackerCrew);
        (opening.RaidAttackerOrder, opening.RaidDefenderOrder) = (opening.RaidDefenderOrder, opening.RaidAttackerOrder);
        opening.Attacker = originalFleet;
        opening.Defender = Array.Empty<CoopOpenSeaShip>();
    }

    private static void VerifyRaidTroopOrder(CoopOpenSeaOpening opening)
    {
        string originalParty = opening.AttackerCrew[0].PartyId;
        const string ally = "allied_ship_party";
        var originalCrew = opening.AttackerCrew;
        var originalOrder = opening.RaidAttackerOrder;
        opening.AttackerCrew = originalCrew.Concat(new[] { Crew(ally) }).ToArray();
        CoopNavalTroop Run(string party, int count) => new CoopNavalTroop
        {
            PartyId = party, CharacterId = "nord_troop", HealthyCount = count
        };
        TroopStackInfo Entry(string party, string id, int count, int wounded = 0) => new TroopStackInfo
        {
            PartyId = party, EntryId = id, OriginalCharacterId = "nord_troop",
            CharacterId = "fleet_template", Count = count, WoundedCount = wounded
        };
        var entries = new[] { Entry(originalParty, "a1", 2, 1), Entry(originalParty, "a2", 1),
            Entry(ally, "b1", 1), Entry(ally, "b2", 1, 1) };
        opening.RaidAttackerOrder = new[] { Run(originalParty, 1), Run(ally, 1), Run(originalParty, 1) };
        Check(opening.IsValid(), "Native ranks may interleave the same type from different parties.");
        Check(opening.BindRaidEntryOrder(true, entries).SequenceEqual(new[] { "a1", "b1", "a2" }),
            "Ranking binds to original type, exact party and eligible equipment variant in order.");
        Check(opening.BindRaidEntryOrder(false, new[] { Entry(opening.DefenderCrew[0].PartyId, "defend", 10) })
            .SequenceEqual(Enumerable.Repeat("defend", 10)), "Land defenders use their own ranked roster.");
        opening.RaidAttackerOrder = new[] { Run(originalParty, 7), Run(ally, 1), Run(originalParty, 4) };
        Check(!opening.IsValid(), "Interleaved runs cannot each spend the same party's full quota.");
        opening.RaidAttackerOrder = new[] { Run("wrong_party", 1) };
        Check(!opening.IsValid(), "A known troop in an unknown party is rejected.");
        opening.RaidAttackerOrder = null;
        Check(!opening.IsValid(), "A raid needs the captured native rank order.");
        opening.AttackerCrew = originalCrew;
        opening.RaidAttackerOrder = originalOrder;
    }

    private static void VerifyAuthoredRaidLanding(CoopOpenSeaOpening opening)
    {
        XmlDocument Parse(string xml)
        {
            var document = new XmlDocument { XmlResolver = null };
            document.LoadXml(xml);
            return document;
        }

        const string village = "<Settlement id='castle_village_N1_1'><Components><Village/></Components>" +
            "<Locations><Location id='village_center' scene_name='nord_village_e' scene_name_1='nord_village_e_navalraid'/>" +
            "</Locations></Settlement>";
        Check(opening.MatchesRaidSettlementScene(Parse("<Settlements>" + village + "</Settlements>")),
            "The village uses its authored level-one raid variant.");
        Check(!opening.MatchesRaidSettlementScene(Parse("<Settlements>" + village + village + "</Settlements>")),
            "A duplicate village location is ambiguous.");
        Check(!opening.MatchesRaidSettlementScene(Parse("<Settlements>" + village.Replace("_N1_1", "_N2_1") + "</Settlements>")),
            "Another village on the same map cannot own the raid.");
        Check(opening.MatchesRaidSettlementScene(Parse("<Settlements>" +
            village.Replace(" scene_name='nord_village_e' scene_name_1=", " scene_name=") + "</Settlements>")),
            "The unlevelled village scene is the stock fallback.");

        string Entity(string tag, string level = "naval_raid") =>
            "<game_entity><tags><tag name='" + tag + "'/></tags><levels><level name='" + level + "'/></levels></game_entity>";
        const string prefab = "<game_entity prefab='sp_naval_raid_battle_set'/>";
        var originalFleet = opening.Attacker;
        opening.Attacker = new[] { originalFleet[0] };
        var entities = prefab + Entity("player_spawn_frame") + Entity("jumping_001") +
            Entity("landing_001_1") + Entity("landing_001_0");
        XmlDocument Scene(string items) => Parse("<scene name='" + opening.Scene +
            "'><levels><level name='naval_raid'/></levels><entities>" + items + "</entities></scene>");
        Check(opening.HasAuthoredRaidLanding(Scene(entities)), "The stock raid spawn set and descending landing route are admitted.");
        Check(opening.HasAuthoredRaidLanding(Scene(entities.Replace(Entity("landing_001_1"), "")
            .Replace("landing_001_0", "landing_001"))), "An unsuffixed landing marker is native node zero.");
        Check(!opening.HasAuthoredRaidLanding(Scene(entities.Replace(Entity("landing_001_0"), ""))),
            "A landing route must reach node zero.");
        Check(!opening.HasAuthoredRaidLanding(Scene(entities.Replace("landing_001_1", "landing_001_2"))),
            "A missing intermediate node leaves a hole in the native route.");
        Check(!opening.HasAuthoredRaidLanding(Scene(entities + Entity("landing_001"))),
            "A second marker at node zero would overwrite the native position.");
        Check(!opening.HasAuthoredRaidLanding(Scene(entities + Entity("jumping_005"))),
            "A ship index past the native array is invalid.");
        Check(!opening.HasAuthoredRaidLanding(Scene(entities + Entity("landing_001_8"))),
            "A route index past the native array is invalid.");
        Check(!opening.HasAuthoredRaidLanding(Scene(entities.Replace(Entity("player_spawn_frame"),
            Entity("player_spawn_frame", "land_raid")))), "A land-only marker cannot spawn a coastal defender.");
        Check(!opening.HasAuthoredRaidLanding(Scene(entities.Replace(prefab, ""))),
            "The campaign raid requires the stock formation spawn prefab.");
        opening.Attacker = new[] { originalFleet[0], originalFleet[1] };
        Check(!opening.HasAuthoredRaidLanding(Scene(entities)), "Each captured ship needs a separate landing lane.");
        opening.Attacker = originalFleet;
    }

    private static CoopOpenSeaShip Ship(string party) => new CoopOpenSeaShip
    {
        OwnerId = party, Name = "Ship", HullId = "hull", MissionShipObjectId = "ship_object", RandomValue = 42,
        HullHealth = 35f, MaxHullHealth = 100f, SailHealth = 15f, MaxSailHealth = 50f,
        CrewCapacity = 15, FigureheadId = "", OwnerFlagshipFigureheadId = "", SailPatternId = "",
        Upgrades = Array.Empty<CoopOpenSeaShipUpgrade>(),
        Parameters = new CoopOpenSeaShipParameters
        {
            MaxFireHitPoints = 100f, MainDeckCrewCapacity = 12, SkeletalCrewCapacity = 4, IncomingDamageFactor = 1f
        }
    };

    private static CoopNavalTroop Crew(string party) =>
        new CoopNavalTroop { PartyId = party, CharacterId = "nord_troop", HealthyCount = 10 };

    private static CoopOpenSeaShipUpgrade Piece(string slot, string id) =>
        new CoopOpenSeaShipUpgrade { Slot = slot, PieceId = id };

    private static void Check(bool value, string reason)
    {
        if (!value)
            throw new InvalidOperationException(reason);
    }
}
