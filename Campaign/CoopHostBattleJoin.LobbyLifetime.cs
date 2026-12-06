using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Campaign
{
#if HAS_GAMEMODE
    internal sealed partial class CoopHostBattleJoin
    {
        // Native matchmaking preferences can finish after logout clears PlayerData.
        // Remember only the exact lobby this host owner explicitly released. Weak
        // keys let outstanding native continuations finish without retaining a game
        // or accidentally applying retirement to a later lobby/session.
        private static readonly ConditionalWeakTable<LobbyState, object> RetiredLobbyPresentations =
            new ConditionalWeakTable<LobbyState, object>();
        private static bool _lobbyPresentationGuardsInstalled;

        private static void RetireLobbyPresentation(LobbyState lobby)
        {
            if (lobby != null) RetiredLobbyPresentations.GetValue(lobby, _ => new object());
        }

        private static bool AllowLobbyPresentation(LobbyState lobby) =>
            lobby == null || !RetiredLobbyPresentations.TryGetValue(lobby, out _);

        private static bool TryInstallLobbyPresentationGuards()
        {
            if (_lobbyPresentationGuardsInstalled) return true;
            // The singleplayer startup loader does not bind this optional module
            // through Type.GetType. Resolve the already loaded native type only
            // after this owner has acquired its real multiplayer lobby, before
            // issuing login. Never let optional lobby loading abort PatchAll.
            Type type = AccessTools.TypeByName(
                "TaleWorlds.MountAndBlade.Multiplayer.ViewModelCollection.Lobby.MPMatchmakingVM");
            if (type == null) return false;
            MethodInfo selection = AccessTools.DeclaredMethod(type, "OnSelectionChanged", new[] { typeof(bool), typeof(bool) });
            MethodInfo refresh = AccessTools.DeclaredMethod(type, "RefreshPlayerData");
            if (selection == null || refresh == null || AccessTools.Field(type, "_lobbyState")?.FieldType != typeof(LobbyState))
                throw new InvalidOperationException("Native matchmaking presentation contract changed.");
            var harmony = new Harmony("com.coopspectator.host-lobby-lifetime");
            var prefix = new HarmonyMethod(typeof(CoopHostBattleJoin), nameof(AllowMatchmakingPresentation));
            harmony.Patch(selection, prefix: prefix);
            harmony.Patch(refresh, prefix: prefix);
            _lobbyPresentationGuardsInstalled = true;
            return true;
        }

        // A late original await still settles; only presentation belonging to an
        // explicitly released host lobby is skipped. Active/unowned null errors
        // retain their original behavior.
        private static bool AllowMatchmakingPresentation(LobbyState ____lobbyState) =>
            AllowLobbyPresentation(____lobbyState);
    }
#endif
}
