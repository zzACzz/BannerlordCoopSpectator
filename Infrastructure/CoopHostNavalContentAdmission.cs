#if HAS_GAMEMODE && !COOPSPECTATOR_DEDICATED
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace CoopSpectator.Infrastructure
{
    internal sealed class CoopHostNavalContentAdmission
    {
        private const string ModuleId = "NavalDLC";
        private const string MultiplayerGameId = "MultiplayerGame";
        private static CoopHostNavalContentAdmission _pending;
        private static bool _patched;
        private readonly string _profile;
        private readonly string _navalRoot;
        private readonly CoopNavalCatalogReadiness _catalog;
        private Game _owner;
        private bool _shipsLoaded;
        private Exception _shipCatalogFailure;

        private CoopHostNavalContentAdmission(string profile, string navalRoot, CoopNavalCatalogReadiness catalog)
        {
            _profile = profile;
            _navalRoot = navalRoot;
            _catalog = catalog;
        }

        internal static CoopHostNavalContentAdmission Prepare(string profile)
        {
            if (!CoopCampaignContentProfile.IsNaval(profile) || !CoopCampaignContentRuntime.IsCampaign ||
                CoopCampaignContentRuntime.GetLocalId() != profile)
                throw new InvalidOperationException("The active War Sails campaign must own the host transition.");

            string root = Path.Combine(CoopCampaignContentRuntime.GameRoot, "Modules", ModuleId);
            var modules = ModulePathHelper.GetActiveModulePaths();
            var official = modules.SingleOrDefault(module => module.Key == ModuleId);
            if (official.Value == null || !string.Equals(Path.GetFullPath(official.Value).TrimEnd(Path.DirectorySeparatorChar),
                root, StringComparison.OrdinalIgnoreCase) ||
                modules.Any(module => module.Key == CoopCampaignContentProfile.NavalClientCatalogId ||
                    module.Key == CoopCampaignContentProfile.NavalAdapterId))
                throw new IOException("The host campaign has a different naval resource owner.");

            var catalog = CoopNavalCatalogReadiness.Read(root);
            InstallHook();
            return new CoopHostNavalContentAdmission(profile, root, catalog);
        }

        internal void Begin()
        {
            if (_pending != null || Game.Current != null)
                throw new InvalidOperationException("A game already owns naval catalog admission.");
            _pending = this;
        }

        internal static void Bind(Game game)
        {
            if (_pending == null || !(game?.GameType is MultiplayerGame))
                return;
            if (_pending._owner != null || !ReferenceEquals(Game.Current, game))
                throw new InvalidOperationException("Naval catalog admission could not bind the new multiplayer game.");
            _pending._owner = game;
        }

        internal void End()
        {
            if (ReferenceEquals(_pending, this))
                _pending = null;
            _owner = null;
        }

        internal static bool Owns(Game game) =>
            game != null && _pending != null && ReferenceEquals(_pending._owner, game);

        internal static bool TryGetProfile(Game game, out string profile)
        {
            profile = null;
            if (!Owns(game))
                return false;

            var manager = game.ObjectManager;
            if (manager == null)
                throw new InvalidOperationException("The host multiplayer catalog has no object registry.");
            if (!_pending._catalog.Validate(id => manager.GetObject<ItemObject>(id)?.IsReady == true,
                id => manager.GetObject<CraftingPiece>(id)?.IsReady == true, out string reason))
                throw new InvalidOperationException(reason);
            string currentProfile = CoopCampaignContentRuntime.ComputeInstalledProfile(naval: true);
            if (currentProfile != _pending._profile)
                throw new IOException("The installed naval content changed during the host transition.");

            _pending.LoadShipCatalog(manager);
            profile = currentProfile;
            return true;
        }

        private void LoadShipCatalog(MBObjectManager manager)
        {
            if (_shipCatalogFailure != null)
                throw new InvalidOperationException("The host ship catalog failed during startup.", _shipCatalogFailure);
            if (_shipsLoaded)
                return;
            try
            {
                CoopNavalShipCatalog.Load(manager, _navalRoot);
                _shipsLoaded = true;
            }
            catch (Exception ex)
            {
                _shipCatalogFailure = ex;
                throw;
            }
        }

        private static void InstallHook()
        {
            if (_patched)
                return;

            MethodInfo merge = typeof(MBObjectManager).GetMethod(nameof(MBObjectManager.GetMergedXmlForManaged),
                new[] { typeof(string), typeof(bool), typeof(bool), typeof(string) });
            if (merge == null)
                throw new MissingMethodException("The native catalog merge method is unavailable.");
            new Harmony("com.coopspectator.host-naval-content").Patch(merge,
                prefix: new HarmonyMethod(typeof(CoopHostNavalContentAdmission), nameof(BeforeMerge)),
                finalizer: new HarmonyMethod(typeof(CoopHostNavalContentAdmission), nameof(AfterMerge)));
            _patched = true;
        }

        private static void BeforeMerge(string id, string gameType, out List<List<string>> __state)
        {
            __state = null;
            if (gameType != MultiplayerGameId || !Owns(Game.Current) ||
                !CoopCampaignContentProfile.IsNavalCatalogKind(id))
                return;

            __state = new List<List<string>>();
            foreach (var entry in XmlResource.XmlInformationList)
            {
                var included = entry.GameTypesIncluded;
                if (entry.Id == id && entry.ModuleName == ModuleId &&
                    included != null && included.Count != 0 && !included.Contains(MultiplayerGameId))
                {
                    __state.Add(included);
                    included.Add(MultiplayerGameId);
                }
            }
        }

        private static Exception AfterMerge(string id, XmlDocument __result, List<List<string>> __state, Exception __exception)
        {
            if (__state == null)
                return __exception;

            foreach (var included in __state)
                included.Remove(MultiplayerGameId);

            // The stock MP item loader only retains entries marked for multiplayer.
            if (__exception == null && id == "Items" && __result?.DocumentElement?.Name == "Items")
                foreach (XmlElement item in __result.SelectNodes("/Items/*"))
                    if (_pending._catalog.IsNavalItem(item.GetAttribute("id")))
                        item.SetAttribute("multiplayer_item", "true");
            return __exception;
        }
    }
}
#endif
