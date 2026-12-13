using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CoopSpectator.Infrastructure;
using CoopSpectator.Network.Messages;
using Newtonsoft.Json;
using TaleWorlds.Core;
using TaleWorlds.ObjectSystem;

namespace CoopSpectator.DedicatedServer
{
    internal static class CoopOpenSeaServerCatalog
    {
        private const string ReportFile = "open-sea-catalog-admission.json";
        private static Game _catalogOwner;
        private static bool _catalogLoaded;
        private static string _catalogFailure;
        private static string _lastDigest;
        private static string _lastCampaign;

        internal static (CoopOpenSeaOpening Opening, CoopNavalShipOrigin[] Attacker, CoopNavalShipOrigin[] Defender, string OpeningJson)
            PrepareDuel(BattleSnapshotMessage snapshot, string session)
        {
            if (!CoopOpenSeaOpening.DuelLaunchEnabled || !CoopOpenSeaServerScripts.IsRegistered ||
                !CoopOpenSeaSceneBinding.TryDecodeForScenario(snapshot.ScenarioContext, out var binding) ||
                (binding.IsRaid && !CoopOpenSeaOpening.RaidLaunchEnabled))
                throw new InvalidOperationException("The owned naval startup prerequisites are missing.");

            byte[] bytes = CoopCampaignMissionChannel.ReadBounded(Path.Combine(
                CoopCampaignMissionChannel.DirectoryFor(session), CoopOpenSeaOpening.FileName),
                CoopOpenSeaOpening.MaxBytes);
            string digest = CoopCampaignMissionChannel.Digest(bytes);
            if (digest != binding.Digest)
                throw new InvalidDataException("The naval opening changed after the roster was pinned.");

            string json = Encoding.UTF8.GetString(bytes);
            var opening = JsonConvert.DeserializeObject<CoopOpenSeaOpening>(json);
            if (!binding.MatchesOpening(opening, digest) || opening.HostSteamId == 0 ||
                (opening.IsRaidFleet && !CoopOpenSeaOpening.RaidFleetLaunchEnabled) ||
                opening.ScenarioKind != snapshot.ScenarioContext.ScenarioKind ||
                opening.Session != session || opening.CampaignId != snapshot.CampaignId ||
                opening.OpeningId != snapshot.BattleInstanceId || opening.Scene != snapshot.MultiplayerScene ||
                !opening.MatchesCampaignBattleType(snapshot.ScenarioContext.CampaignBattleType) ||
                opening.PlayerSide != snapshot.PlayerSide || opening.ContentProfileId != snapshot.ScenarioContext.ContentProfileId)
                throw new InvalidDataException("The naval opening does not own the requested battle.");
            if (!CoopCampaignContentRuntime.Matches(opening.ContentProfileId, out string reason))
                throw new InvalidDataException(reason);

            var manager = Game.Current?.ObjectManager ?? throw new InvalidOperationException("No active server catalog.");
            EnsureOwner();
            EnsureCatalog(manager, opening);
            return (opening, opening.Attacker.Select(ship => CoopNavalShipCatalog.CreateShipOrigin(manager, ship)).ToArray(),
                opening.Defender.Select(ship => CoopNavalShipCatalog.CreateShipOrigin(manager, ship)).ToArray(), json);
        }

        internal static void Observe(CoopCampaignMissionEnvelope binding)
        {
            if (!CoopOpenSeaOpening.CaptureEnabled || binding == null || Game.Current == null)
                return;

            EnsureOwner();

            string directory = CoopCampaignMissionChannel.DirectoryFor(binding.Intent.Session);
            try
            {
                string path = Path.Combine(directory, CoopOpenSeaOpening.FileName);
                if (!File.Exists(path))
                    return;
                byte[] bytes = CoopCampaignMissionChannel.ReadBounded(path, CoopOpenSeaOpening.MaxBytes);
                string digest = CoopCampaignMissionChannel.Digest(bytes);
                if (digest == _lastDigest && binding.CampaignId == _lastCampaign)
                    return;
                var opening = JsonConvert.DeserializeObject<CoopOpenSeaOpening>(Encoding.UTF8.GetString(bytes));
                if (opening?.IsValid() != true || opening.Session != binding.Intent.Session ||
                    opening.CampaignId != binding.CampaignId)
                {
                    _lastDigest = digest;
                    _lastCampaign = binding.CampaignId;
                    return;
                }

                string failure = null;
                CoopOpenSeaFleetState initialState = null;
                try
                {
                    if (!CoopCampaignContentRuntime.Matches(opening.ContentProfileId, out string reason))
                        throw new InvalidDataException(reason);
                    initialState = Admit(_catalogOwner.ObjectManager, opening, digest);
                }
                catch (Exception ex)
                {
                    failure = ex.Message;
                    ModLogger.Error("CoopOpenSea: dedicated ship catalog rejected.", ex);
                }

                byte[] report = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(new
                {
                    opening.OpeningId, opening.Session, opening.CampaignId, OpeningSha256 = digest,
                    CatalogAdmitted = failure == null, Failure = failure,
                    ShipScriptsRegistered = CoopOpenSeaServerScripts.IsRegistered,
                    ShipScriptFailure = CoopOpenSeaServerScripts.Failure,
                    InitialState = initialState
                }));
                CoopCampaignMissionChannel.WriteAtomic(Path.Combine(directory, ReportFile), report);
                _lastDigest = digest;
                _lastCampaign = binding.CampaignId;
            }
            catch (Exception ex)
            {
                ModLogger.Error("CoopOpenSea: could not read or acknowledge the campaign opening.", ex);
            }
        }

        private static void EnsureOwner()
        {
            if (ReferenceEquals(_catalogOwner, Game.Current))
                return;
            _catalogOwner = Game.Current;
            _catalogLoaded = false;
            _catalogFailure = null;
            _lastDigest = null;
        }

        private static CoopOpenSeaFleetState Admit(MBObjectManager manager, CoopOpenSeaOpening opening, string digest)
        {
            EnsureCatalog(manager, opening);
            var state = CoopOpenSeaFleetState.Initial(opening, digest);
            ReadFleet(manager, opening.Attacker, state.Attacker);
            ReadFleet(manager, opening.Defender, state.Defender);
            return state;
        }

        private static void EnsureCatalog(MBObjectManager manager, CoopOpenSeaOpening opening)
        {
            if (_catalogFailure != null)
                throw new InvalidOperationException(_catalogFailure);
            string root = Path.Combine(CoopCampaignContentRuntime.GameRoot, "Modules", "NavalDLC");
            var modules = ModulePathHelper.GetActiveModulePaths();
            string adapter = modules.Single(module => module.Key == CoopCampaignContentProfile.NavalAdapterId).Value;
            string scene = Path.Combine(adapter, "SceneObj", opening.Scene, "scene.xscene");
            if (opening.IsRaid && !File.Exists(scene))
            {
                string sandbox = modules.Single(module => module.Key == "Sandbox").Value;
                scene = Path.Combine(sandbox, "SceneObj", opening.Scene, "scene.xscene");
            }
            if (!File.Exists(scene) || !MatchesOfficialScene(root, scene, opening))
                throw new InvalidDataException("The exact naval scene is missing from the official module.");

            if (!_catalogLoaded)
            {
                try
                {
                    CoopNavalShipCatalog.Load(manager, root);
                    _catalogLoaded = true;
                }
                catch (Exception ex)
                {
                    // Never retry a partially imported catalog within this game.
                    _catalogFailure = ex.Message;
                    throw;
                }
            }
        }

        private static void ReadFleet(MBObjectManager manager, CoopOpenSeaShip[] ships, CoopOpenSeaShipState[] state)
        {
            for (int index = 0; index < ships.Length; index++)
            {
                IShipOrigin origin = CoopNavalShipCatalog.CreateShipOrigin(manager, ships[index]);
                state[index].HullHealth = origin.HitPoints;
                state[index].SailHealth = origin.SailHitPoints;
            }
        }

        private static bool MatchesOfficialScene(string root, string scene, CoopOpenSeaOpening opening)
        {
            string data = Path.Combine(root, "ModuleData");
            if (opening.IsRaid)
            {
                var settlements = CoopCampaignContentProfile.ReadXml(Path.Combine(data, "settlements.xml"));
                return opening.MatchesRaidSettlementScene(settlements) &&
                    opening.HasAuthoredRaidLanding(CoopCampaignContentProfile.ReadXml(scene));
            }

            var scenes = CoopCampaignContentProfile.ReadXml(Path.Combine(data, "sp_battle_scenes.xml"));
            return opening.MatchesSceneRegistry(scenes) && (opening.Terrain == "OpenSea" ||
                opening.HasAuthoredDeployment(CoopCampaignContentProfile.ReadXml(scene)));
        }

    }
}
