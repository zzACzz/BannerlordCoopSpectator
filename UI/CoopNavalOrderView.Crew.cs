#if !COOPSPECTATOR_DEDICATED
using System;
using System.Collections.Generic;
using System.Linq;
using CoopSpectator.Infrastructure;
using CoopSpectator.MissionBehaviors;
using CoopSpectator.Network.Messages;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.ViewModelCollection.Order;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace CoopSpectator.UI
{
    internal sealed partial class CoopNavalOrderView
    {
        private GauntletLayer _crewPanelLayer;
        private GauntletMovieIdentifier _crewPanelMovie;
        private SpriteCategory _crewPartySprites, _crewFormationSprites;
        private CoopNavalCrewPanelVM _crewPanel;
        private bool _crewPanelDirty;
        private int _lastCrewPanelSelection = -1;
        private int _crewPanelSelectionToRestore = -1;
        private bool _crewPanelDismissed;

        internal void MarkCrewPanelDirty() => _crewPanelDirty = true;
        internal bool IsCrewPanelOpen => _crewPanel != null;

        private void UpdateCrewPanel(CoopOpenSeaDuelClient owner)
        {
            int selected = owner.CrewPanelShipForSelection(_role.Controller);
            if (selected >= 0 && selected != _lastCrewPanelSelection)
            {
                _lastCrewPanelSelection = selected;
                if (_crewPanel == null) OpenCrewPanel(selected);
                else _crewPanel.SelectShip(selected);
            }
            if (_crewPanel != null)
            {
                bool hovering = _crewPanelLayer.HitTest();
                _crewPanelLayer.InputRestrictions.SetInputRestrictions(hovering,
                    _crewPanelLayer.IsFocusedOnInput() ? InputUsageMask.All :
                    hovering ? InputUsageMask.Mouse : InputUsageMask.Invalid);
                if (!_crewPanelDirty) return;
                _crewPanelDirty = false;
                if (!owner.RefreshCrewPanel(_crewPanel)) CloseCrewPanel();
                return;
            }
            if (!_crewPanelDismissed)
                OpenCrewPanel(owner.DefaultCrewPanelShip(_role.Controller));
        }

        internal void OpenCrewPanel(int selectedShip)
        {
            if (_ending || selectedShip < 0 || _orderView == null || !_isDeploymentOrderView || _crewPanelLayer != null ||
                !ReferenceEquals(ScreenManager.TopScreen, MissionScreen)) return;

            try
            {
                var owner = Mission.GetMissionBehavior<CoopOpenSeaDuelClient>();
                if (owner == null) return;
                _crewPanelDismissed = false;
                _crewPanel = new CoopNavalCrewPanelVM(selectedShip, DismissCrewPanel, MarkCrewPanelDirty, owner.SendCrewPanelAction,
                    () => { if (owner.TryFinishLocalFleetDeployment()) CloseCrewPanel(); });
                if (!owner.RefreshCrewPanel(_crewPanel))
                {
                    _crewPanel = null;
                    return;
                }
                _lastCrewPanelSelection = selectedShip;
                _crewPanelDirty = false;
                _crewPanelLayer = new GauntletLayer("CoopNavalCrewPanel", 45, false) { IsFocusLayer = true };
                MissionScreen.AddLayer(_crewPanelLayer);
                _crewPartySprites = UIResourceManager.LoadSpriteCategory("ui_partyscreen");
                _crewFormationSprites = UIResourceManager.LoadSpriteCategory("ui_order_of_battle");
                _crewPanelMovie = _crewPanelLayer.LoadMovie("CoopNavalCrewPanel", _crewPanel);
                _crewPanelLayer.InputRestrictions.SetInputRestrictions(false, InputUsageMask.Mouse);
                if (_dataSourceField?.GetValue(_orderView) is MissionOrderVM orders)
                    orders.IsTroopListShown = false;
            }
            catch (Exception ex)
            {
                CloseCrewPanel();
                ModLogger.Error("CoopOpenSea: could not open the deployment crew panel.", ex);
                MBInformationManager.AddQuickInformation(new TextObject("{=coop_naval_crew_panel_failed}Could not open crew distribution."));
            }
        }

        private void DismissCrewPanel()
        {
            _crewPanelDismissed = true;
            CloseCrewPanel();
        }

        private void CloseCrewPanel()
        {
            var layer = _crewPanelLayer;
            if (layer == null) return;
            _crewPanelLayer = null;
            try
            {
                layer.InputRestrictions.ResetInputRestrictions();
                layer.IsFocusLayer = false;
                ScreenManager.TryLoseFocus(layer);
                if (_crewPanelMovie != null) layer.ReleaseMovie(_crewPanelMovie);
                MissionScreen.RemoveLayer(layer);
                _crewPanel?.OnFinalize();
            }
            finally
            {
                _crewPanel = null;
                _crewPanelMovie = null;
                _crewPartySprites?.Unload();
                _crewFormationSprites?.Unload();
                _crewPartySprites = _crewFormationSprites = null;
            }
            if (_orderView != null && _dataSourceField?.GetValue(_orderView) is MissionOrderVM orders)
                orders.IsTroopListShown = orders.IsToggleOrderShown;
        }
    }

    internal sealed class CoopNavalCrewPanelVM : ViewModel
    {
        private readonly Action _close, _refresh, _finish;
        private readonly Action<int, CoopOpenSeaOrderKind> _send;
        private CoopNavalCrewFighterVM[] _fighters = Array.Empty<CoopNavalCrewFighterVM>();
        private CoopNavalCrewChoiceVM[] _transferPartners = Array.Empty<CoopNavalCrewChoiceVM>();
        private int _transferPartnerShip = -1;
        private int _selectedCaptainIndex = -1;
        private string _search = string.Empty;

        internal CoopNavalCrewPanelVM(int selectedShip, Action close, Action refresh,
            Action<int, CoopOpenSeaOrderKind> send, Action finish)
        {
            SelectedShip = selectedShip;
            _close = close;
            _refresh = refresh;
            _send = send;
            _finish = finish;
        }

        internal int SelectedShip { get; private set; }
        internal int TransferPartnerShip => _transferPartnerShip;
        internal Agent SelectedCaptain => Captains.FirstOrDefault(item => item.Selected)?.Agent;
        internal void SelectShip(int id)
        {
            if (id == SelectedShip || Waiting) return;
            SelectedShip = id;
            _transferPartnerShip = -1;
            _refresh();
        }

        internal CoopNavalCrewChoiceVM UpdateTransferPartners(IEnumerable<CoopNavalCrewChoiceVM> partners)
        {
            _transferPartners = partners.ToArray();
            var selected = _transferPartners.FirstOrDefault(choice => choice.PartnerShipId == _transferPartnerShip) ??
                _transferPartners.FirstOrDefault();
            _transferPartnerShip = selected?.PartnerShipId ?? -1;
            return selected;
        }

        private void ChangeTransferPartner(int direction)
        {
            if (Waiting || _transferPartners.Length < 2) return;
            int current = Array.FindIndex(_transferPartners, choice => choice.PartnerShipId == _transferPartnerShip);
            int next = (current + direction + _transferPartners.Length) % _transferPartners.Length;
            _transferPartnerShip = _transferPartners[next].PartnerShipId;
            _refresh();
        }

        internal void Refresh(CoopNavalCrewShipVM[] ships, IEnumerable<CoopNavalCrewChoiceVM> choices,
            IEnumerable<CoopNavalCrewFighterVM> fighters, IEnumerable<Agent> captains, bool waiting, string selectedLabel,
            bool canReserve, bool canRelease, bool reserveShip = false, bool restoreShip = false, bool hasReserve = true)
        {
            Waiting = waiting;
            HasReserve = hasReserve;
            CanReserve = canReserve && !waiting;
            CanRelease = canRelease && !waiting;
            IsReserveShip = restoreShip;
            CanChangeShip = (reserveShip || restoreShip) && !waiting;
            SelectedLabel = selectedLabel;
            Ships.Clear();
            Choices.Clear();
            if (!waiting)
                foreach (var choice in choices) Choices.Add(choice);
            foreach (var ship in ships)
            {
                ship.Selected = ship.Id == SelectedShip;
                ship.Slider = Choices.FirstOrDefault(choice => choice.ShipId == ship.Id);
                if (ship.Selected && _transferPartners.Length > 0)
                    ship.SetTransferPartner(_transferPartners.First(choice => choice.PartnerShipId == _transferPartnerShip).PartnerLabel,
                        !waiting && _transferPartners.Length > 1,
                        () => ChangeTransferPartner(-1), () => ChangeTransferPartner(1));
                Ships.Add(ship);
            }
            var eligible = captains.OrderByDescending(agent => agent == Mission.Current?.MainAgent)
                .ThenBy(CoopOpenSeaDuelClient.DeploymentDisplayName).ToArray();
            if (!eligible.Any(agent => agent.Index == _selectedCaptainIndex)) _selectedCaptainIndex = -1;
            Captains.Clear();
            foreach (var agent in eligible)
                Captains.Add(new CoopNavalCrewCaptainVM(agent, agent.Index == _selectedCaptainIndex, SelectCaptain));
            _fighters = fighters.OrderByDescending(fighter => fighter.Aboard).ThenBy(fighter => fighter.Name).ToArray();
            FilterFighters();
            OnPropertyChanged(nameof(Waiting));
            OnPropertyChanged(nameof(CanEdit));
            OnPropertyChanged(nameof(CanReserve));
            OnPropertyChanged(nameof(CanRelease));
            OnPropertyChanged(nameof(SelectedLabel));
            OnPropertyChanged(nameof(IsReserveShip));
            OnPropertyChanged(nameof(CanChangeShip));
            OnPropertyChanged(nameof(HasReserve));
            OnPropertyChanged(nameof(ShowCrewReserve));
            OnPropertyChanged(nameof(ChangeShipText));
            OnPropertyChanged(nameof(HasCaptains));
            OnPropertyChanged(nameof(RosterHeading));
        }

        private void SelectCaptain(int index)
        {
            _selectedCaptainIndex = index == _selectedCaptainIndex ? -1 : index;
            foreach (var captain in Captains) captain.SetSelected(captain.Agent.Index == _selectedCaptainIndex);
        }

        private void FilterFighters()
        {
            Fighters.Clear();
            foreach (var fighter in _fighters)
                if (CoopUnitSelectionSearchContract.MatchesDisplayName(fighter.Name, _search)) Fighters.Add(fighter);
        }

        [DataSourceProperty] public MBBindingList<CoopNavalCrewShipVM> Ships { get; } = new MBBindingList<CoopNavalCrewShipVM>();
        [DataSourceProperty] public MBBindingList<CoopNavalCrewFighterVM> Fighters { get; } = new MBBindingList<CoopNavalCrewFighterVM>();
        [DataSourceProperty] public MBBindingList<CoopNavalCrewCaptainVM> Captains { get; } = new MBBindingList<CoopNavalCrewCaptainVM>();
        [DataSourceProperty] public MBBindingList<CoopNavalCrewChoiceVM> Choices { get; } = new MBBindingList<CoopNavalCrewChoiceVM>();
        [DataSourceProperty] public string SelectedLabel { get; private set; }
        [DataSourceProperty] public bool Waiting { get; private set; }
        [DataSourceProperty] public bool CanEdit => !Waiting;
        [DataSourceProperty] public bool CanReserve { get; private set; }
        [DataSourceProperty] public bool CanRelease { get; private set; }
        [DataSourceProperty] public bool IsReserveShip { get; private set; }
        [DataSourceProperty] public bool CanChangeShip { get; private set; }
        // A raid has no ship or crew reserve: its controls are not offered at all.
        [DataSourceProperty] public bool HasReserve { get; private set; } = true;
        [DataSourceProperty] public bool ShowCrewReserve => HasReserve && !IsReserveShip;
        [DataSourceProperty] public bool HasCaptains => Captains.Count > 0;
        [DataSourceProperty] public string CaptainHint => new TextObject("{=coop_naval_captain_pick}Select a portrait, then a ship's captain slot.").ToString();
        [DataSourceProperty] public string RosterHeading => new TextObject("{=coop_naval_crew_roster_count}Troops ({COUNT})")
            .SetTextVariable("COUNT", _fighters.Where(fighter => fighter.Aboard).Sum(fighter => fighter.Count)).ToString();
        [DataSourceProperty] public string ChangeShipText => new TextObject(IsReserveShip ?
            "{=coop_naval_ship_restore}Return ship to fleet" : "{=coop_naval_ship_reserve}Move ship to reserve").ToString();
        [DataSourceProperty] public string SearchText
        {
            get => _search;
            set
            {
                string next = value ?? string.Empty;
                if (_search == next) return;
                _search = next;
                OnPropertyChanged(nameof(SearchText));
                FilterFighters();
            }
        }
        [DataSourceProperty] public string CancelText => new TextObject("{=coop_naval_crew_back_to_placement}Back to placement").ToString();
        [DataSourceProperty] public string SearchHint => new TextObject("{=coop_naval_crew_search}Search fighters").ToString();
        [DataSourceProperty] public string ReserveText => new TextObject("{=coop_naval_crew_reserve}Reserve crew").ToString();
        [DataSourceProperty] public string ReleaseText => new TextObject("{=coop_naval_crew_release}Release reservation").ToString();
        [DataSourceProperty] public string AutoText => GameTexts.FindText("str_auto_deploy").ToString();
        [DataSourceProperty] public string DoneText => new TextObject("{=coop_naval_crew_done}Finish deployment").ToString();
        [DataSourceProperty] public string WaitingText => new TextObject("{=coop_naval_crew_waiting}Waiting for server confirmation").ToString();
        public void ExecuteCancel() => _close();
        public void ExecuteReserve() { if (CanReserve) _send(SelectedShip, CoopOpenSeaOrderKind.DeploymentReserveCrew); }
        public void ExecuteRelease() { if (CanRelease) _send(SelectedShip, CoopOpenSeaOrderKind.DeploymentReleaseCrew); }
        public void ExecuteAuto() { if (!Waiting && !IsReserveShip) _send(SelectedShip, CoopOpenSeaOrderKind.DeploymentAutoPlace); }
        public void ExecuteChangeShip()
        {
            if (CanChangeShip) _send(SelectedShip, IsReserveShip ?
                CoopOpenSeaOrderKind.DeploymentRestoreShip : CoopOpenSeaOrderKind.DeploymentReserveShip);
        }
        public void ExecuteFinish() { if (!Waiting) _finish(); }
    }

    internal sealed class CoopNavalCrewCaptainVM : ViewModel
    {
        private readonly Action<int> _select;
        internal Agent Agent { get; }
        internal CoopNavalCrewCaptainVM(Agent agent, bool selected, Action<int> select)
        {
            Agent = agent;
            Selected = selected;
            Portrait = CoopNavalCrewFighterVM.CreatePortrait(agent);
            Hint = new HintViewModel(new TextObject(CoopOpenSeaDuelClient.DeploymentDisplayName(agent)));
            _select = select;
        }
        [DataSourceProperty] public bool Selected { get; private set; }
        [DataSourceProperty] public CharacterImageIdentifierVM Portrait { get; }
        [DataSourceProperty] public HintViewModel Hint { get; }
        internal void SetSelected(bool selected)
        {
            if (Selected == selected) return;
            Selected = selected;
            OnPropertyChanged(nameof(Selected));
        }
        public void ExecuteSelect() => _select(Agent.Index);
    }

    internal sealed class CoopNavalCrewShipVM : ViewModel
    {
        private readonly Action<int> _select;
        private readonly Action _captain, _lock;
        private Action _previousPartner, _nextPartner;
        internal CoopNavalCrewShipVM(int id, string name, int? count, int number, int reserved, bool locked, Action<int> select,
            Agent captain, Action chooseCaptain, Action changeLock)
        {
            Id = id;
            Number = number;
            Reserved = reserved;
            Locked = locked;
            Count = count.GetValueOrDefault();
            Label = count.HasValue ? name : new TextObject("{=coop_naval_reserve_ship_card_named}{SHIP} · Reserve")
                .SetTextVariable("SHIP", name).ToString();
            _select = select;
            _captain = chooseCaptain;
            _lock = changeLock;
            IsActiveShip = count.HasValue;
            CaptainPortrait = CoopNavalCrewFighterVM.CreatePortrait(captain);
            CaptainHint = new HintViewModel(captain == null ? new TextObject("{=coop_naval_captain_assign}Assign Captain") :
                new TextObject("{=coop_naval_captain_slot_hint}{HERO}\nDeselect the portrait to clear this slot.")
                    .SetTextVariable("HERO", CoopOpenSeaDuelClient.DeploymentDisplayName(captain)));
            LockHint = new HintViewModel(new TextObject(locked ? "{=coop_naval_crew_unlock}Unlock crew distribution" :
                "{=coop_naval_crew_lock}Lock crew distribution"));
        }
        internal int Id { get; }
        [DataSourceProperty] public string Label { get; }
        [DataSourceProperty] public int Number { get; }
        [DataSourceProperty] public int Count { get; }
        [DataSourceProperty] public int Capacity { get; internal set; }
        [DataSourceProperty] public string CrewCountText => new TextObject("{=coop_naval_crew_deck_count}Crew {COUNT} / {CAPACITY}")
            .SetTextVariable("COUNT", Count).SetTextVariable("CAPACITY", Capacity).ToString();
        [DataSourceProperty] public int Reserved { get; }
        [DataSourceProperty] public bool HasReserved => Reserved > 0;
        [DataSourceProperty] public string ReservedText => new TextObject("{=coop_naval_crew_reserved_count}{COUNT} reserved")
            .SetTextVariable("COUNT", Reserved).ToString();
        [DataSourceProperty] public bool Locked { get; }
        [DataSourceProperty] public bool CanChangeLock => _lock != null;
        [DataSourceProperty] public HintViewModel LockHint { get; }
        [DataSourceProperty] public bool Selected { get; set; }
        [DataSourceProperty] public bool IsActiveShip { get; }
        [DataSourceProperty] public bool CanChooseCaptain => _captain != null;
        [DataSourceProperty] public CharacterImageIdentifierVM CaptainPortrait { get; }
        [DataSourceProperty] public bool HasCaptainPortrait => CaptainPortrait != null;
        [DataSourceProperty] public HintViewModel CaptainHint { get; }
        [DataSourceProperty] public CoopNavalCrewChoiceVM Slider { get; internal set; }
        [DataSourceProperty] public bool HasSlider => Slider != null;
        [DataSourceProperty] public string TransferPartnerText { get; private set; }
        [DataSourceProperty] public bool HasTransferPartner => TransferPartnerText != null;
        [DataSourceProperty] public bool CanChangeTransferPartner { get; private set; }
        [DataSourceProperty] public int CardHeight => HasTransferPartner ? 216 : 188;
        [DataSourceProperty] public int SliderTop => HasTransferPartner ? 83 : 55;
        internal void SetTransferPartner(string label, bool canChange, Action previous, Action next)
        {
            TransferPartnerText = new TextObject("{=coop_naval_crew_transfer_partner}With {SHIP}")
                .SetTextVariable("SHIP", label).ToString();
            CanChangeTransferPartner = canChange;
            _previousPartner = previous;
            _nextPartner = next;
        }
        public void ExecuteSelect() => _select(Id);
        public void ExecuteCaptain() => _captain?.Invoke();
        public void ExecuteLock() => _lock?.Invoke();
        public void ExecutePreviousPartner() { if (CanChangeTransferPartner) _previousPartner(); }
        public void ExecuteNextPartner() { if (CanChangeTransferPartner) _nextPartner(); }
    }

    internal sealed class CoopNavalCrewFighterVM : ViewModel
    {
        private readonly Action<int> _move;
        private readonly Agent _agent;
        private CharacterImageIdentifierVM _portrait;
        internal CoopNavalCrewFighterVM(string name, int ship, bool aboard, int count, int reserved,
            int maximum, Action<int> move, Agent agent)
        {
            Name = name;
            Aboard = aboard;
            Count = count;
            ShipText = new TextObject(reserved > 0 ? "{=coop_naval_crew_group_reserved}Ship {SHIP} · {COUNT} reserved" :
                "{=coop_naval_crew_fighter_ship}Ship {SHIP}").SetTextVariable("SHIP", ship)
                .SetTextVariable("COUNT", reserved).ToString();
            _move = move;
            _agent = agent;
            if (move != null && maximum > 1)
                Transfer = new CoopNavalCrewChoiceVM(string.Empty, string.Empty, 0, count, 0, maximum, move);
        }
        [DataSourceProperty] public string Name { get; }
        [DataSourceProperty] public int Count { get; }
        [DataSourceProperty] public CharacterImageIdentifierVM Portrait => _portrait ?? (_portrait = CreatePortrait(_agent));

        internal static CharacterImageIdentifierVM CreatePortrait(Agent agent)
        {
            var code = CreatePortraitCode(agent);
            return code == null ? null : new CharacterImageIdentifierVM(code);
        }

        internal static CharacterCode CreatePortraitCode(Agent agent)
        {
            if (agent?.Character == null) return null;
            try
            {
                var equipment = agent.SpawnEquipment ?? agent.Character.Equipment;
                if (equipment == null) return null;
                return CharacterCode.CreateFrom(equipment.CalculateEquipmentCode(), agent.BodyPropertiesValue,
                    agent.IsFemale, true, agent.ClothingColor1, agent.ClothingColor2,
                    agent.Character.DefaultFormationClass, agent.Character.Race);
            }
            catch (Exception error) { ModLogger.Verbose("CoopOpenSea: fighter portrait unavailable: " + error.GetType().Name); return null; }
        }
        [DataSourceProperty] public string ShipText { get; }
        [DataSourceProperty] public bool CanAssign => _move != null;
        [DataSourceProperty] public bool CanChooseCount => Transfer != null;
        [DataSourceProperty] public bool Expanded { get; private set; }
        [DataSourceProperty] public CoopNavalCrewChoiceVM Transfer { get; }
        internal bool Aboard { get; }
        public void ExecuteAssign() => _move?.Invoke(1);
        public void ExecuteToggle()
        {
            if (!CanChooseCount) return;
            Expanded = !Expanded;
            OnPropertyChanged(nameof(Expanded));
        }
    }

    internal sealed class CoopNavalCrewChoiceVM : ViewModel
    {
        private readonly string _ship, _other;
        private readonly int _initial, _otherInitial, _lowest, _highest;
        private readonly Action<int> _apply;
        private int _value;
        internal int ShipId { get; set; } = -1;
        internal int PartnerShipId { get; set; } = -1;
        internal string PartnerLabel => _other;

        // A ship card draws its crew on the deck scale (0..capacity) so the
        // fill shows the crew share; the transferable range only bounds input.
        internal CoopNavalCrewChoiceVM(string ship, string other, int initial, int otherInitial,
            int minimum, int maximum, Action<int> apply, int scale = -1)
        {
            _ship = ship;
            _other = other;
            _value = _initial = initial;
            _otherInitial = otherInitial;
            _lowest = minimum;
            _highest = maximum;
            Minimum = scale < 0 ? minimum : 0;
            Maximum = scale < 0 ? maximum : Math.Max(maximum, scale);
            _apply = apply;
        }

        [DataSourceProperty] public int Minimum { get; }
        [DataSourceProperty] public int Maximum { get; }
        [DataSourceProperty] public bool CanApply => _value != _initial;
        [DataSourceProperty] public string ShipCount => CountLabel(_ship, _value);
        [DataSourceProperty] public string OtherCount => CountLabel(_other, _otherInitial + _initial - _value);
        [DataSourceProperty] public string CountPair => new TextObject("{=coop_naval_crew_slider_count}{VALUE} / {MAX}")
            .SetTextVariable("VALUE", _value).SetTextVariable("MAX", Maximum).ToString();
        [DataSourceProperty] public string PreviewCountText => new TextObject("{=coop_naval_crew_after_transfer}After transfer {COUNT}")
            .SetTextVariable("COUNT", _value).ToString();
        [DataSourceProperty] public string ApplyText => new TextObject("{=coop_naval_crew_apply}Apply").ToString();

        [DataSourceProperty]
        public int Value
        {
            get => _value;
            set
            {
                int clamped = Math.Max(_lowest, Math.Min(_highest, value));
                if (_value == clamped)
                {
                    // The widget keeps a refused drag position until it hears the value again.
                    if (value != clamped) OnPropertyChanged(nameof(Value));
                    return;
                }
                _value = clamped;
                OnPropertyChanged(nameof(Value));
                OnPropertyChanged(nameof(ShipCount));
                OnPropertyChanged(nameof(OtherCount));
                OnPropertyChanged(nameof(CountPair));
                OnPropertyChanged(nameof(PreviewCountText));
                OnPropertyChanged(nameof(CanApply));
            }
        }

        public void ExecuteApply()
        {
            if (!CanApply) return;
            _apply(_value);
        }
        public void ExecuteDecrease() => Value--;
        public void ExecuteIncrease() => Value++;

        private static string CountLabel(string ship, int count) =>
            new TextObject("{=coop_naval_crew_panel_count}{SHIP}  •  {COUNT}").SetTextVariable("SHIP", ship)
                .SetTextVariable("COUNT", count).ToString();
    }
}
#endif
