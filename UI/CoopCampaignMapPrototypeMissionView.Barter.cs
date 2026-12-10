using System;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace CoopSpectator.UI
{
    public sealed partial class CoopCampaignMapPrototypeMissionView
    {
        private GauntletLayer _barterLayer;
        private GauntletMovieIdentifier _barterMovie;
        private CoopCampaignAftermathVM _barterVm;
        private SpriteCategory _barterSprites;
        private CoopCampaignBarterPresentation _appliedBarter;
        private string _barterWindow, _barterFailedWindow;
        private bool HasBarterPresentation => CoopCampaignMapPrototypeNetworkController.CurrentClientMenu?.Barter != null &&
            CoopCampaignMapPrototypeNetworkController.IsClientMenuHostFresh;
        private void TickBarter(bool modal)
        {
            var state = CoopCampaignMapPrototypeNetworkController.CurrentClientMenu?.Barter;
            if (state == null || !HasBarterPresentation || !_mapSceneReadyToRender || MissionScreen == null ||
                CoopCampaignMapPrototypeNetworkController.CurrentClientConversation?.IsActive == true)
            { ReleaseBarter(); _barterFailedWindow = null; return; }
            if (state.WindowId == _barterFailedWindow) return;
            if (modal) { if (_barterLayer != null) ScreenManager.SetSuspendLayer(_barterLayer, true); return; }
            try
            {
                if (_barterWindow != state.WindowId) ReleaseBarter();
                if (_barterLayer == null)
                {
                    _barterSprites = UIResourceManager.LoadSpriteCategory("ui_barter");
                    _barterVm = new CoopCampaignAftermathVM();
                    _barterVm.Apply(state.Root);
                    // The detached adapter has no BarterVM, BarterManager or
                    // command targets: Offer/Reset/Cancel and row clicks do nothing.
                    _barterLayer = new GauntletLayer("CoopCampaignBarter", ViewOrderPriority + 6, false) { IsFocusLayer = false };
                    _barterLayer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.Mouse);
                    MissionScreen.AddLayer(_barterLayer);
                    _barterMovie = _barterLayer.LoadMovie("BarterScreen", _barterVm);
                    _barterWindow = state.WindowId; _appliedBarter = state;
                }
                else if (!ReferenceEquals(state, _appliedBarter))
                { _barterVm.Apply(state.Root); _appliedBarter = state; }
                ScreenManager.SetSuspendLayer(_barterLayer, false);
            }
            catch (Exception ex)
            {
                ReleaseBarter(); _barterFailedWindow = state.WindowId;
                ModLogger.Info("Replica barter presentation unavailable: " + ex.GetType().Name);
            }
        }
        private void ReleaseBarter()
        {
            if (_barterLayer != null)
            {
                if (_barterMovie != null) _barterLayer.ReleaseMovie(_barterMovie);
                MissionScreen?.RemoveLayer(_barterLayer);
            }
            _barterVm?.OnFinalize(); _barterSprites?.Unload();
            _barterVm = null; _barterMovie = null; _barterLayer = null; _barterSprites = null;
            _barterWindow = null; _appliedBarter = null;
        }
    }
}
