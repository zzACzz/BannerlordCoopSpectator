using System;
using System.Diagnostics;
using CoopSpectator.DedicatedHelper;
using CoopSpectator.Infrastructure;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace CoopSpectator.Campaign
{
    public sealed class CoopDedicatedServerSettingsVM : ViewModel
    {
        private const string SupportUrl = "https://www.patreon.com/cw/BannerlordCoopCampaign";
        private readonly Action _onClose;
        private string _serverName;
        private string _serverPassword;
        private string _adminPassword;
        private int _maxPlayerCount;
        private string _statusText;
        private string _tokenStatusText;
        private string _tokenHelpText;
        private DedicatedServerHostingMode _hostingMode;
        private string _advertisedHostAddress;
        private int _requestedBattleSize;
        private bool _removeCorpsesImmediately;
        private bool _cullRiderlessMounts;
        private bool _navalCrewMorale;
        private bool _isServerPasswordObfuscated = true;
        private bool _isAdminPasswordObfuscated = true;
        private bool _canStartServer;
        private bool _canExecuteHeroCreation;
        private bool _hasToken;
        private bool _hasPersistedCloseSnapshot;
        private string _heroCreationAvailabilityText;
        private int _observedHeroCreationStatusRevision;
        private string _seenForeignAddressText;
        private string _foreignAddressStatusText;
        private string _confirmedForeignAddress;

        public CoopDedicatedServerSettingsVM(Action onClose)
        {
            _onClose = onClose;

            DedicatedServerLaunchSettings currentSettings = DedicatedHelperLauncher.GetCurrentLaunchSettings();
            _serverName = currentSettings.ServerName;
            _serverPassword = currentSettings.ServerPassword;
            _adminPassword = currentSettings.AdminPassword;
            _maxPlayerCount = DedicatedServerLaunchSettings.ClampToAllowedPlayerCount(currentSettings.MaxPlayerCount);
            _hostingMode = currentSettings.HostingMode;
            _advertisedHostAddress = currentSettings.AdvertisedHostAddress;
            _requestedBattleSize = ResolveInitialRequestedBattleSize(currentSettings.RequestedBattleSize);
            _removeCorpsesImmediately = currentSettings.RemoveCorpsesImmediately;
            _cullRiderlessMounts = currentSettings.CullRiderlessMounts;
            _navalCrewMorale = currentSettings.NavalCrewMorale;
            _statusText = "Ready.";

            ModLogger.Info(
                "CoopDedicatedServerSettingsVM: initialized. " +
                "hostingMode=" + _hostingMode +
                " advertisedHostAddress=" + (string.IsNullOrWhiteSpace(_advertisedHostAddress) ? "(default)" : _advertisedHostAddress) +
                " serverName=" + (_serverName ?? string.Empty) + ".");

            RefreshTokenStatus();
            RefreshHostingModeBindings();
            UpdateStartAvailability();
            RefreshHeroCreationBindings();
        }

        [DataSourceProperty] public string TitleText => "Coop Warhost";
        [DataSourceProperty] public string DescriptionText => "Configure the current dedicated hosting path from the campaign pause menu.";
        [DataSourceProperty] public string LaunchNotesText => "Reuses the current modded dedicated launch path on port 7210. Current bootstrap map remains the existing listed TDM scene until battle handoff changes it.";
        [DataSourceProperty] public string PlayerCountHintText => "Current bootstrap mode is TeamDeathmatch, so Max Player Count is limited to the official " + MinPlayerCount + "-" + MaxAllowedPlayerCount + " range.";
        [DataSourceProperty] public string SupportPromptText => "The mod is free. Support is optional.";
        [DataSourceProperty] public string SupportButtonText => "Support the mod";
        [DataSourceProperty] public string HostingModeText => "Hosting Mode";
        [DataSourceProperty] public string HostingModeDescriptionText => IsPublicHostingMode
            ? "Public mode advertises the server through the normal listed flow. Use it when friends can reach your current public IP on UDP 7210."
            : "VPN/Overlay mode advertises the address below instead of public IP. Use it when everyone is on the same Radmin, Tailscale, or ZeroTier network.";
        [DataSourceProperty] public string PublicHostingButtonText => IsPublicHostingMode ? "Public (Current)" : "Use Public";
        [DataSourceProperty] public string VpnOverlayHostingButtonText => IsVpnOverlayHostingMode ? "VPN/Overlay (Current)" : "Use VPN/Overlay";
        [DataSourceProperty] public string AdvertisedHostAddressLabelText => "Advertised Host Address";
        [DataSourceProperty] public string AdvertisedHostAddressHelpText => "Enter the host address visible to other players on the same overlay, for example a Radmin/Tailscale IP. Do not use http:// or localhost.";
        [DataSourceProperty] public string BattleSizeHintText =>
            "Requested active troop count for coop campaign battles. The server resolves the safe value from the 2040 physical-agent limit; mounted troops consume one rider and one horse slot.";
        [DataSourceProperty] public string CorpseCleanupHintText =>
            "Immediate cleanup frees physical agent slots sooner. Riderless mount cleanup also prevents abandoned horses from occupying reinforcement capacity.";

        [DataSourceProperty]
        public string ServerName
        {
            get => _serverName;
            set => SetTextField(ref _serverName, value, nameof(ServerName));
        }

        [DataSourceProperty]
        public string ServerPassword
        {
            get => _serverPassword;
            set => SetTextField(ref _serverPassword, value, nameof(ServerPassword));
        }

        [DataSourceProperty]
        public string AdminPassword
        {
            get => _adminPassword;
            set => SetTextField(ref _adminPassword, value, nameof(AdminPassword));
        }

        [DataSourceProperty]
        public int MaxPlayerCount
        {
            get => _maxPlayerCount;
            set
            {
                int normalized = DedicatedServerLaunchSettings.ClampToAllowedPlayerCount(value);
                if (_maxPlayerCount == normalized)
                    return;

                _maxPlayerCount = normalized;
                OnPropertyChanged(nameof(MaxPlayerCount));
                UpdateStartAvailability();
            }
        }

        [DataSourceProperty] public int MinPlayerCount => DedicatedServerLaunchSettings.GetMinAllowedPlayerCount();
        [DataSourceProperty] public int MaxAllowedPlayerCount => DedicatedServerLaunchSettings.GetMaxAllowedPlayerCount();
        [DataSourceProperty] public int MinRequestedBattleSize => DedicatedServerLaunchSettings.MinRequestedBattleSize;
        [DataSourceProperty] public int MaxRequestedBattleSize => DedicatedServerLaunchSettings.MaxRequestedBattleSize;
        [DataSourceProperty] public string StatusText { get => _statusText; private set => SetField(ref _statusText, value, nameof(StatusText)); }
        [DataSourceProperty] public string TokenStatusText { get => _tokenStatusText; private set => SetField(ref _tokenStatusText, value, nameof(TokenStatusText)); }
        [DataSourceProperty] public string TokenHelpText { get => _tokenHelpText; private set => SetField(ref _tokenHelpText, value, nameof(TokenHelpText)); }
        [DataSourceProperty] public bool IsServerPasswordObfuscated { get => _isServerPasswordObfuscated; private set => SetField(ref _isServerPasswordObfuscated, value, nameof(IsServerPasswordObfuscated)); }
        [DataSourceProperty] public bool IsAdminPasswordObfuscated { get => _isAdminPasswordObfuscated; private set => SetField(ref _isAdminPasswordObfuscated, value, nameof(IsAdminPasswordObfuscated)); }
        [DataSourceProperty] public bool CanStartServer { get => _canStartServer; private set => SetField(ref _canStartServer, value, nameof(CanStartServer)); }
        [DataSourceProperty] public bool CanExecuteHeroCreation { get => _canExecuteHeroCreation; private set => SetField(ref _canExecuteHeroCreation, value, nameof(CanExecuteHeroCreation)); }
        [DataSourceProperty] public string HeroCreationAvailabilityText { get => _heroCreationAvailabilityText; private set => SetField(ref _heroCreationAvailabilityText, value, nameof(HeroCreationAvailabilityText)); }
        [DataSourceProperty] public string HeroCreationButtonText => PlayerHeroCreationCampaignBehavior.HasActiveSession
            ? "Cancel Hero Creation"
            : "Create Player Heroes";
        [DataSourceProperty] public string ServerPasswordToggleText => IsServerPasswordObfuscated ? "Show" : "Hide";
        [DataSourceProperty] public string AdminPasswordToggleText => IsAdminPasswordObfuscated ? "Show" : "Hide";
        [DataSourceProperty] public bool IsPublicHostingMode => _hostingMode == DedicatedServerHostingMode.PublicListed;
        [DataSourceProperty] public bool IsVpnOverlayHostingMode => _hostingMode == DedicatedServerHostingMode.VpnOverlay;
        [DataSourceProperty] public bool ShowAdvertisedHostAddress => IsVpnOverlayHostingMode;

        [DataSourceProperty]
        public string AdvertisedHostAddress
        {
            get => _advertisedHostAddress;
            set => SetTextField(ref _advertisedHostAddress, value, nameof(AdvertisedHostAddress));
        }

        [DataSourceProperty]
        public int RequestedBattleSize
        {
            get => _requestedBattleSize;
            set
            {
                int normalized = DedicatedServerLaunchSettings.ClampToAllowedBattleSize(value);
                if (_requestedBattleSize == normalized)
                    return;

                _requestedBattleSize = normalized;
                OnPropertyChanged(nameof(RequestedBattleSize));
                UpdateStartAvailability();
            }
        }

        [DataSourceProperty]
        public bool RemoveCorpsesImmediately
        {
            get => _removeCorpsesImmediately;
            set
            {
                if (_removeCorpsesImmediately == value)
                    return;

                _removeCorpsesImmediately = value;
                OnPropertyChanged(nameof(RemoveCorpsesImmediately));
                UpdateStartAvailability();
            }
        }

        [DataSourceProperty]
        public bool CullRiderlessMounts
        {
            get => _cullRiderlessMounts;
            set
            {
                if (_cullRiderlessMounts == value)
                    return;

                _cullRiderlessMounts = value;
                OnPropertyChanged(nameof(CullRiderlessMounts));
                UpdateStartAvailability();
            }
        }

        [DataSourceProperty]
        public bool NavalCrewMorale
        {
            get => _navalCrewMorale;
            set
            {
                if (_navalCrewMorale == value)
                    return;

                _navalCrewMorale = value;
                OnPropertyChanged(nameof(NavalCrewMorale));
                UpdateStartAvailability();
            }
        }

        public void ExecuteStartServer()
        {
            RefreshTokenStatus();
            if (!_hasToken)
            {
                string message = "Token missing. In Bannerlord Multiplayer open Console (ALT+~), run customserver.gettoken, then refresh this panel.";
                StatusText = message;
                UiFeedback.ShowMessageDeferred(message);
                return;
            }

            DedicatedServerLaunchSettings currentDefaults = DedicatedHelperLauncher.GetCurrentLaunchSettings();
            if (!DedicatedServerLaunchSettings.TryValidateAndNormalize(
                    BuildRequestedSettings(),
                    currentDefaults.ServerName,
                    currentDefaults.AdminPassword,
                    out DedicatedServerLaunchSettings normalized,
                    out string error))
            {
                StatusText = error;
                UiFeedback.ShowMessageDeferred(error);
                return;
            }

            // An address this PC does not have reaches nobody. Hold the first press and name the PC's own
            // addresses; a second press with the same text starts anyway, for a network this check cannot see.
            string foreignAddress = ForeignAddressText(normalized);
            if (foreignAddress != null &&
                !string.Equals(_confirmedForeignAddress, normalized.AdvertisedHostAddress, StringComparison.OrdinalIgnoreCase))
            {
                _confirmedForeignAddress = normalized.AdvertisedHostAddress;
                string message = foreignAddress + " Press Start Server again to start with this address anyway.";
                StatusText = message;
                _foreignAddressStatusText = message;
                UiFeedback.ShowMessageDeferred(message);
                ModLogger.Info(
                    "CoopDedicatedServerSettingsVM: start held, the advertised address is not on this PC. " +
                    "advertisedHostAddress=" + normalized.AdvertisedHostAddress + ".");
                return;
            }

            ApplyNormalizedSettings(normalized);

            ModLogger.Info(
                "CoopDedicatedServerSettingsVM: Start Server requested. " +
                "serverName=" + ServerName +
                " serverPasswordSet=" + (!string.IsNullOrWhiteSpace(ServerPassword)) +
                " adminPasswordSet=" + (!string.IsNullOrWhiteSpace(AdminPassword)) +
                " maxPlayers=" + MaxPlayerCount +
                " requestedBattleSize=" + RequestedBattleSize +
                " removeCorpsesImmediately=" + RemoveCorpsesImmediately +
                " cullRiderlessMounts=" + CullRiderlessMounts +
                " navalCrewMorale=" + NavalCrewMorale +
                " hostingMode=" + _hostingMode +
                " advertisedHostAddress=" + (string.IsNullOrWhiteSpace(AdvertisedHostAddress) ? "(default)" : AdvertisedHostAddress) + ".");

            StatusText = DedicatedHelperLauncher.Start(null, 7210, normalized);
            RefreshHeroCreationBindings();
        }

        public void ExecuteHeroCreation()
        {
            bool succeeded;
            string message;
            if (PlayerHeroCreationCampaignBehavior.HasActiveSession)
                succeeded = PlayerHeroCreationCampaignBehavior.TryCancelActiveSession(out message);
            else
                succeeded = PlayerHeroCreationCampaignBehavior.TryStart(out message);

            StatusText = message;
            UiFeedback.ShowMessageDeferred(message);
            RefreshHeroCreationBindings();
            if (succeeded)
                ExecuteDone();
        }

        public void RefreshHeroCreationBindingsIfChanged()
        {
            if (_observedHeroCreationStatusRevision == PlayerHeroCreationCampaignBehavior.StatusRevision) return;
            RefreshHeroCreationBindings();
        }

        public void ExecuteToggleServerPasswordVisibility()
        {
            IsServerPasswordObfuscated = !IsServerPasswordObfuscated;
            OnPropertyChanged(nameof(ServerPasswordToggleText));
        }

        public void ExecuteToggleAdminPasswordVisibility()
        {
            IsAdminPasswordObfuscated = !IsAdminPasswordObfuscated;
            OnPropertyChanged(nameof(AdminPasswordToggleText));
        }

        public void ExecuteUsePublicHostingMode()
        {
            if (_hostingMode == DedicatedServerHostingMode.PublicListed)
                return;

            _hostingMode = DedicatedServerHostingMode.PublicListed;
            ModLogger.Info("CoopDedicatedServerSettingsVM: switched hosting mode to PublicListed.");
            RefreshHostingModeBindings();
            UpdateStartAvailability();
        }

        public void ExecuteUseVpnOverlayHostingMode()
        {
            if (_hostingMode == DedicatedServerHostingMode.VpnOverlay)
                return;

            _hostingMode = DedicatedServerHostingMode.VpnOverlay;
            ModLogger.Info("CoopDedicatedServerSettingsVM: switched hosting mode to VpnOverlay.");
            RefreshHostingModeBindings();
            UpdateStartAvailability();
        }

        public void ExecuteOpenTokensFolder()
        {
            DedicatedHelperLauncher.OpenTokensFolderInExplorer();
            RefreshTokenStatus();
            StatusText = "Opened Tokens folder. Generate or paste the token there, then refresh token status.";
        }

        public void ExecuteRefreshTokenStatus()
        {
            RefreshTokenStatus();
        }

        public void ExecuteOpenSupportPage()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = SupportUrl,
                    UseShellExecute = true
                });

                StatusText = "Opened support page in browser.";
                UiFeedback.ShowMessageDeferred("Opened support page in browser.");
                ModLogger.Info("CoopDedicatedServerSettingsVM: opened support page in browser.");
            }
            catch (Exception ex)
            {
                StatusText = "Failed to open support page: " + ex.Message;
                UiFeedback.ShowMessageDeferred(StatusText);
                ModLogger.Info("CoopDedicatedServerSettingsVM: failed to open support page: " + ex.Message);
            }
        }

        public void ExecuteDone()
        {
            PersistCurrentSettingsSnapshot("ExecuteDone");
            _onClose?.Invoke();
        }

        public void PersistCurrentSettingsSnapshot(string source)
        {
            if (_hasPersistedCloseSnapshot)
                return;

            DedicatedServerLaunchSettings currentDefaults = DedicatedHelperLauncher.GetCurrentLaunchSettings();
            if (DedicatedServerLaunchSettings.TryValidateAndNormalize(
                    BuildRequestedSettings(),
                    currentDefaults.ServerName,
                    currentDefaults.AdminPassword,
                    out DedicatedServerLaunchSettings normalized,
                    out string error))
            {
                _hasPersistedCloseSnapshot = true;
                DedicatedHelperLauncher.RememberPreferredLaunchSettings(normalized, source);
                ModLogger.Info(
                    "CoopDedicatedServerSettingsVM: persisted close snapshot. " +
                    "source=" + source +
                    " hostingMode=" + normalized.HostingMode +
                    " advertisedHostAddress=" + (string.IsNullOrWhiteSpace(normalized.AdvertisedHostAddress) ? "(default)" : normalized.AdvertisedHostAddress) +
                    " serverName=" + (normalized.ServerName ?? string.Empty) + ".");
            }
            else
            {
                _hasPersistedCloseSnapshot = true;
                ModLogger.Info(
                    "CoopDedicatedServerSettingsVM: skipped close snapshot because settings are invalid. " +
                    "source=" + source +
                    " error=" + error);
            }
        }

        private void RefreshTokenStatus()
        {
            bool hasToken = DedicatedHelperLauncher.TryReadTokenFromFolder(out string token, out string folderWhereFound)
                            && !string.IsNullOrWhiteSpace(token);
            string targetFolder = DedicatedHelperLauncher.GetTokensFolderPath() ?? "(unknown)";

            _hasToken = hasToken;
            TokenStatusText = hasToken
                ? "Token Status: found in " + folderWhereFound
                : "Token Status: missing. The current dedicated launch path expects a custom server token.";
            TokenHelpText = hasToken
                ? "If the token expires, regenerate it in Bannerlord Multiplayer -> Console (ALT+~) with customserver.gettoken, then refresh this panel."
                : "Get it in Bannerlord Multiplayer -> Console (ALT+~) -> customserver.gettoken. Expected folder: " + targetFolder;

            UpdateStartAvailability();

            if (hasToken)
            {
                if (string.Equals(StatusText, "Ready.", StringComparison.Ordinal) ||
                    StatusText.StartsWith("Token Status:", StringComparison.Ordinal) ||
                    StatusText.StartsWith("Token missing.", StringComparison.Ordinal) ||
                    StatusText.StartsWith("Opened Tokens folder.", StringComparison.Ordinal))
                {
                    StatusText = "Ready. Token detected, dedicated start is available.";
                }
            }
            else
            {
                StatusText = "Token missing. Dedicated start from this menu stays disabled until a token is found.";
            }
        }

        private DedicatedServerLaunchSettings BuildRequestedSettings()
        {
            return new DedicatedServerLaunchSettings
            {
                ServerName = ServerName,
                ServerPassword = ServerPassword,
                AdminPassword = AdminPassword,
                MaxPlayerCount = MaxPlayerCount,
                HostingMode = _hostingMode,
                AdvertisedHostAddress = AdvertisedHostAddress,
                RequestedBattleSize = RequestedBattleSize,
                RemoveCorpsesImmediately = RemoveCorpsesImmediately,
                CullRiderlessMounts = CullRiderlessMounts,
                NavalCrewMorale = NavalCrewMorale
            };
        }

        private void ApplyNormalizedSettings(DedicatedServerLaunchSettings settings)
        {
            ServerName = settings.ServerName;
            ServerPassword = settings.ServerPassword;
            AdminPassword = settings.AdminPassword;
            MaxPlayerCount = settings.MaxPlayerCount;
            RequestedBattleSize = settings.RequestedBattleSize > 0
                ? settings.RequestedBattleSize
                : ResolveInitialRequestedBattleSize(0);
            RemoveCorpsesImmediately = settings.RemoveCorpsesImmediately;
            CullRiderlessMounts = settings.CullRiderlessMounts;
            NavalCrewMorale = settings.NavalCrewMorale;
            _hostingMode = settings.HostingMode;
            _advertisedHostAddress = settings.AdvertisedHostAddress;
            RefreshHostingModeBindings();
            OnPropertyChanged(nameof(AdvertisedHostAddress));
            UpdateStartAvailability();
        }

        private void RefreshHostingModeBindings()
        {
            OnPropertyChanged(nameof(IsPublicHostingMode));
            OnPropertyChanged(nameof(IsVpnOverlayHostingMode));
            OnPropertyChanged(nameof(ShowAdvertisedHostAddress));
            OnPropertyChanged(nameof(HostingModeDescriptionText));
            OnPropertyChanged(nameof(PublicHostingButtonText));
            OnPropertyChanged(nameof(VpnOverlayHostingButtonText));
        }

        private void UpdateStartAvailability()
        {
            DedicatedServerLaunchSettings currentDefaults = DedicatedHelperLauncher.GetCurrentLaunchSettings();
            bool isValid = DedicatedServerLaunchSettings.TryValidateAndNormalize(
                BuildRequestedSettings(),
                currentDefaults.ServerName,
                currentDefaults.AdminPassword,
                out DedicatedServerLaunchSettings normalized,
                out string _);
            if (isValid)
            {
                DedicatedHelperLauncher.RememberPreferredLaunchSettings(normalized, "CoopDedicatedServerSettingsVM.UpdateStartAvailability");
            }
            CanStartServer = _hasToken && isValid;

            string foreignAddress = isValid ? ForeignAddressText(normalized) : null;
            if (foreignAddress == null ||
                !string.Equals(_confirmedForeignAddress, normalized.AdvertisedHostAddress, StringComparison.OrdinalIgnoreCase))
                _confirmedForeignAddress = null;
            if (foreignAddress != null)
            {
                // Written once per text, so a later status (a started server) is not overwritten by every refresh.
                if (!string.Equals(foreignAddress, _seenForeignAddressText, StringComparison.Ordinal))
                {
                    StatusText = foreignAddress;
                    _foreignAddressStatusText = foreignAddress;
                }
            }
            else
            {
                // Clear the warning only while it is still the text on screen.
                if (_foreignAddressStatusText != null &&
                    string.Equals(StatusText, _foreignAddressStatusText, StringComparison.Ordinal))
                    StatusText = "Ready.";
                _foreignAddressStatusText = null;
            }
            _seenForeignAddressText = foreignAddress;
        }

        private static string ForeignAddressText(DedicatedServerLaunchSettings settings)
        {
            if (settings == null || settings.HostingMode != DedicatedServerHostingMode.VpnOverlay)
                return null;

            System.Collections.Generic.List<CoopLocalAddressRule.Local> locals = CoopLocalAddresses.Read();
            return CoopLocalAddressRule.Check(settings.AdvertisedHostAddress, locals) == CoopLocalAddressRule.Verdict.Foreign
                ? CoopLocalAddressRule.ForeignText(settings.AdvertisedHostAddress, locals)
                : null;
        }

        private void RefreshHeroCreationBindings()
        {
            bool hasActiveSession = PlayerHeroCreationCampaignBehavior.HasActiveSession;
            string reason = string.Empty;
            bool canStart = hasActiveSession || PlayerHeroCreationCampaignBehavior.CanStart(out reason);

            CanExecuteHeroCreation = canStart;
            HeroCreationAvailabilityText = hasActiveSession
                ? PlayerHeroCreationCampaignBehavior.CurrentStatusText
                : canStart
                    ? "The dedicated server is ready to start a hero creation mission."
                    : "Hero creation is unavailable: " + reason;
            _observedHeroCreationStatusRevision = PlayerHeroCreationCampaignBehavior.StatusRevision;
            OnPropertyChanged(nameof(HeroCreationButtonText));
        }

        private void SetTextField(ref string field, string value, string propertyName)
        {
            string normalized = value ?? string.Empty;
            if (string.Equals(field, normalized, StringComparison.Ordinal))
                return;

            field = normalized;
            OnPropertyChanged(propertyName);
            UpdateStartAvailability();
        }

        private static int ResolveInitialRequestedBattleSize(int persistedValue)
        {
            if (persistedValue > 0)
                return DedicatedServerLaunchSettings.ClampToAllowedBattleSize(persistedValue);

            try
            {
                return DedicatedServerLaunchSettings.ClampToAllowedBattleSize(
                    BannerlordConfig.GetRealBattleSizeForSiege());
            }
            catch
            {
                return DedicatedServerLaunchSettings.MinRequestedBattleSize;
            }
        }
    }
}
