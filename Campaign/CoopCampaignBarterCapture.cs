using System;
using System.Reflection;
using CoopSpectator.Infrastructure;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;

namespace CoopSpectator.Campaign
{
    // Reads the host's open map barter panel. No BarterVM construction,
    // commands, offers or BarterManager calls; guests only watch.
    internal static class CoopCampaignBarterCapture
    {
        private const string ViewTypeName = "SandBox.GauntletUI.Map.GauntletMapConversationView";
        private const string SourceTypeName = "TaleWorlds.CampaignSystem.ViewModelCollection.Barter.BarterVM";
        private static object _owner, _campaign;
        private static string _session, _window;
        private static Type _viewType;
        private static FieldInfo _barterViewField, _sourceField;
        private static PropertyInfo _created, _active;

        internal static void Reset() { _owner = _campaign = null; _session = _window = null; }

        // True with a null state means "no barter panel"; false is a failed read.
        internal static bool TryCapture(string session, out CoopCampaignBarterPresentation state, out string reason)
        {
            state = null; reason = null;
            try
            {
                var campaign = TaleWorlds.CampaignSystem.Campaign.Current;
                var screen = MapScreen.Instance;
                if (campaign == null || screen == null || !ReferenceEquals(ScreenManager.TopScreen, screen) ||
                    !(Game.Current?.GameStateManager?.ActiveState is MapState) || TaleWorlds.MountAndBlade.Mission.Current != null ||
                    campaign.ConversationManager?.IsConversationInProgress != true) { Reset(); return true; }
                var view = screen.GetMapView<MapConversationView>();
                if (view == null || !view.IsConversationActive || view.GetType().FullName != ViewTypeName) { Reset(); return true; }
                if (!ReferenceEquals(_viewType, view.GetType()))
                {
                    _viewType = view.GetType();
                    _barterViewField = _viewType.GetField("_barterView", BindingFlags.Instance | BindingFlags.NonPublic);
                    Type barterType = _barterViewField?.FieldType;
                    _sourceField = barterType?.GetField("_barterDataSource", BindingFlags.Instance | BindingFlags.NonPublic);
                    _created = barterType?.GetProperty("IsCreated", BindingFlags.Instance | BindingFlags.Public);
                    _active = barterType?.GetProperty("IsActive", BindingFlags.Instance | BindingFlags.Public);
                }
                if (_barterViewField == null || _sourceField == null || _created == null || _active == null)
                { reason = "native-barter-owner-layout-unavailable"; Reset(); return false; }
                object barterView = _barterViewField.GetValue(view);
                if (barterView == null || !(_created.GetValue(barterView) is bool created) || !created ||
                    !(_active.GetValue(barterView) is bool active) || !active) { Reset(); return true; }
                var source = _sourceField.GetValue(barterView) as ViewModel;
                if (source?.GetType().FullName != SourceTypeName)
                { reason = "native-barter-source-unavailable"; Reset(); return false; }
                if (!ReferenceEquals(_owner, source) || !ReferenceEquals(_campaign, campaign) || _session != session)
                { _owner = source; _campaign = campaign; _session = session; _window = Guid.NewGuid().ToString("N"); }
                var root = CoopCampaignAftermathCapture.CapturePreparedWithPolicy(source, IsAllowed);
                // Revalidate the exact owners after reading prepared bindings.
                if (!ReferenceEquals(screen, MapScreen.Instance) || !ReferenceEquals(ScreenManager.TopScreen, screen) ||
                    !ReferenceEquals(view, screen.GetMapView<MapConversationView>()) ||
                    !ReferenceEquals(barterView, _barterViewField.GetValue(view)) ||
                    !ReferenceEquals(source, _sourceField.GetValue(barterView)) ||
                    !ReferenceEquals(campaign, TaleWorlds.CampaignSystem.Campaign.Current))
                { reason = "native-barter-owner-changed"; Reset(); return false; }
                var copy = new CoopCampaignBarterPresentation { WindowId = _window, Root = root };
                if (!copy.IsValid()) { reason = "native-barter-presentation-invalid"; Reset(); return false; }
                state = copy; return true;
            }
            catch (Exception ex) { reason = "native-barter-capture-" + ex.GetType().Name; Reset(); return false; }
        }

        private static bool IsAllowed(Type type)
        {
            switch (type.FullName)
            {
                case SourceTypeName:
                case "TaleWorlds.CampaignSystem.ViewModelCollection.Barter.BarterItemVM":
                case "TaleWorlds.CampaignSystem.ViewModelCollection.HeroVM":
                case "TaleWorlds.CampaignSystem.ViewModelCollection.Input.InputKeyItemVM": return true;
                default: return (type.Namespace ?? string.Empty).StartsWith("TaleWorlds.Core.ViewModelCollection", StringComparison.Ordinal) ||
                    type.Namespace == "TaleWorlds.Library";
            }
        }
    }
}
