#if !COOPSPECTATOR_DEDICATED
using System;
using System.Collections;
using CoopSpectator.GameMode;
using CoopSpectator.Infrastructure;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade.View.MissionViews;

namespace CoopSpectator.UI
{
    // The names of the other players of one's side while "show indicators"
    // (Alt) is held. A land battle gets them from the stock view list of
    // "MultiplayerBattle" (MissionGauntletMultiplayerMarkerUIHandler); a sea
    // battle has its own mission name and composes its views itself.
    //
    // The stock model and the stock movie are used as they are. The stock view
    // is not: on a change of team its model also marks every SiegeWeapon of
    // one's side, and a ship's ballista is one (ShipBallista : Ballista). Those
    // marks are for siege engines that stand still; this view drops them.
    //
    // The server already tells every player what the model reads: the team of
    // each player (SetPeerTeam) and the fighter each one controls (SetAgentPeer).
    internal sealed class CoopNavalPeerMarkerView : MissionView
    {
        private const string Model = "TaleWorlds.MountAndBlade.Multiplayer.ViewModelCollection.FlagMarker.MultiplayerMissionMarkerVM, " +
            "TaleWorlds.MountAndBlade.Multiplayer.ViewModelCollection";
        private const string Movie = "MPMissionMarkers";
        private const int ShowIndicatorsGameKey = 5;

        private GauntletLayer _layer;
        private ViewModel _model;
        private Action<bool> _setEnabled;
        private Action<float> _tick;
        private IList _siegeEngines;

        public override void OnMissionScreenInitialize()
        {
            base.OnMissionScreenInitialize();
            try
            {
                Type type = CoopOpenSeaClientViews.ResolveLoadedType(Model);
                _model = (ViewModel)Activator.CreateInstance(type, MissionScreen.CombatCamera);
                _setEnabled = (Action<bool>)Delegate.CreateDelegate(typeof(Action<bool>), _model,
                    type.GetProperty("IsEnabled").GetSetMethod(), true);
                _tick = (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), _model,
                    type.GetMethod("Tick", new[] { typeof(float) }), true);
                _siegeEngines = (IList)type.GetProperty("SiegeEngineTargets").GetValue(_model, null) ??
                    throw new InvalidOperationException("The stock marker model has no siege engine list.");
                _layer = new GauntletLayer(Movie, 1, false);
                _layer.LoadMovie(Movie, _model);
                MissionScreen.AddLayer(_layer);
            }
            catch (Exception ex) { Stop("could not be created", ex); }
        }

        public override void OnMissionScreenTick(float dt)
        {
            base.OnMissionScreenTick(dt);
            if (_layer == null) return;
            try
            {
                if (_siegeEngines.Count != 0) _siegeEngines.Clear();
                _setEnabled(Input.IsGameKeyDown(ShowIndicatorsGameKey));
                _tick(dt);
            }
            catch (Exception ex) { Stop("stopped", ex); }
        }

        public override void OnMissionScreenFinalize()
        {
            Release();
            base.OnMissionScreenFinalize();
        }

        // The names are a convenience: without them the battle goes on.
        private void Stop(string what, Exception ex)
        {
            ModLogger.Error("CoopNavalPeerMarkerView: the names of friendly players " + what +
                "; the battle continues without them.", ex);
            Release();
        }

        private void Release()
        {
            GauntletLayer layer = _layer;
            ViewModel model = _model;
            _layer = null;
            _model = null;
            _setEnabled = null;
            _tick = null;
            _siegeEngines = null;
            try
            {
                if (layer != null) MissionScreen?.RemoveLayer(layer);
                model?.OnFinalize();
            }
            catch (Exception ex)
            {
                ModLogger.Error("CoopNavalPeerMarkerView: the marker layer could not be released.", ex);
            }
        }
    }
}
#endif
