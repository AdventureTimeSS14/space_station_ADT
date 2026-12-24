using Content.Client.CartridgeLoader;
using Content.Shared.CartridgeLoader;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.MedicalScanner;    // ADT-Tweak
using Content.Shared.PDA;
using Robust.Shared.GameObjects;
using JetBrains.Annotations;
using Robust.Client.UserInterface;

namespace Content.Client.PDA
{
    [UsedImplicitly]
    public sealed class PdaBoundUserInterface : CartridgeLoaderBoundUserInterface
    {
        private const string MedTekProgramName = "med-tek-program-name"; // ADT-Tweak
        private const string WantedListProgramName = "wanted-list-program-name";

        private readonly PdaSystem _pdaSystem;

        [ViewVariables]
        private PdaMenu? _menu;

        public PdaMenu? Menu => _menu is { Disposed: false } menu ? menu : null;

        private Action? _closeRingtone;

        private bool _creatingMenu;

        private PdaClientUiStateComponent ClientUiState =>
            EntMan.EnsureComponent<PdaClientUiStateComponent>(Owner);

        public PdaBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
        {
            _pdaSystem = EntMan.System<PdaSystem>();
        }

        protected override void Open()
        {
            base.Open();

            EnsureMenu();
        }

        private void ApplyPreferredView()
        {
            // ADT-Tweak Start - Statements for menu
            if (_menu is null || _menu.Disposed)
                return;
            // ADT-Tweak End

            if (ClientUiState.MedTekSessionActive && ClientUiState.LastHealthScan is { } scan)
            {
                _menu.ShowHealthScan(scan); // ADT-Tweak
                return;
            }

            if (_menu.IsOnRingtoneView)
                return;

            if (ClientUiState.WantedListSessionActive && _menu.CurrentView != PdaMenu.HomeView)
            {
                if (_menu.IsProgramOpen(WantedListProgramName))
                    return;

                if (_menu.TryGetProgram(WantedListProgramName, out var program))
                {
                    TryRestoreCartridge(program, ClientUiState.LastProgramState);
                    return;
                }
            }

            _menu.RestoreView(ClientUiState.LastView);  // ADT-Tweak
        }

        private void EnsureMenu()
        {
            if (_menu is { Disposed: false })
                return;

            if (_creatingMenu)
                return;

            _creatingMenu = true;
            try
            {
                CreateMenu();
            }
            finally
            {
                _creatingMenu = false;
            }
        }

        private void CreateMenu()
        {
            _menu = this.CreateWindowCenteredLeft<PdaMenu>();
            _menu.Visible = false;  // ADT-Tweak

            _menu.OnViewChanged += view =>
            {
                if (view != PdaMenu.HealthScanViewIndex && view != PdaMenu.RingtoneViewIndex)
                    ClientUiState.LastView = view;

                if (view != PdaMenu.ProgramContentView)
                    ClientUiState.WantedListSessionActive = false;
            };

            _menu.OnRingtoneCloseRequested += () => _closeRingtone?.Invoke();

            _menu.OnClose += () =>
            {
                ReleaseProgramView();

                if (_menu is { Disposed: false, IsOnHealthScanView: true } &&
                    ClientUiState.LastHealthScan != null)
                    ClientUiState.MedTekSessionActive = true;

                if (_menu is { Disposed: false } menu && menu.IsProgramOpen(WantedListProgramName))
                    ClientUiState.WantedListSessionActive = true;
            };

            _menu.FlashLightToggleButton.OnToggled += _ =>
            {
                SendMessage(new PdaToggleFlashlightMessage());
            };

            _menu.EjectIdButton.OnPressed += _ =>
            {
                SendPredictedMessage(new ItemSlotButtonPressedEvent(PdaComponent.PdaIdSlotId));
            };

            _menu.EjectPenButton.OnPressed += _ =>
            {
                SendPredictedMessage(new ItemSlotButtonPressedEvent(PdaComponent.PdaPenSlotId));
            };

            _menu.EjectPaiButton.OnPressed += _ =>
            {
                SendPredictedMessage(new ItemSlotButtonPressedEvent(PdaComponent.PdaPaiSlotId));
            };

            _menu.ActivateMusicButton.OnPressed += _ =>
            {
                SendMessage(new PdaShowMusicMessage());
            };

            _menu.AccessRingtoneButton.OnPressed += _ =>
            {
                SendMessage(new PdaShowRingtoneMessage());
            };

            _menu.ShowUplinkButton.OnPressed += _ =>
            {
                SendMessage(new PdaShowUplinkMessage());
            };

            _menu.LockUplinkButton.OnPressed += _ =>
            {
                SendMessage(new PdaLockUplinkMessage());
            };

            _menu.OnProgramItemPressed += OnProgramItemPressed;
            _menu.OnInstallButtonPressed += InstallCartridge;
            _menu.OnUninstallButtonPressed += UninstallCartridge;
            _menu.ProgramCloseButton.OnPressed += _ =>
            {
                EndMedTekSession();
                DeactivateActiveCartridge();
            };

            _menu.OnHomePressed += () =>
            {
                EndMedTekSession();
                ClientUiState.WantedListSessionActive = false;
                DeactivateActiveCartridge();
            };

            _menu.OnLeftMedTekView += EndMedTekSession;

            var borderColorComponent = GetBorderColorComponent();
            if (borderColorComponent != null)
            {
                _menu.BorderColor = borderColorComponent.BorderColor;
                _menu.AccentHColor = borderColorComponent.AccentHColor;
                _menu.AccentVColor = borderColorComponent.AccentVColor;
                _menu.AccentEdgeColor = borderColorComponent.AccentEdgeColor;
                _menu.SetAccentOverlays(borderColorComponent.AccentOverlays);
            }

            var secondary = ResolveSecondaryColor(borderColorComponent);
            var text = ResolveTextColor(borderColorComponent);
            _menu.ApplyInteriorTheme(
                secondary,
                ResolveMainFrameColor(borderColorComponent),
                text == null && IsLiteralInterface(borderColorComponent, secondary),
                text);

            // ADT-Tweak Start - Statements for menu
            if (!TryShowRememberedProgram())
                ApplyPreferredView();
            _menu.Visible = true;
            // ADT-Tweak End
        }

        private bool TryShowRememberedProgram()
        {
            if (ClientUiState.MedTekSessionActive && ClientUiState.LastHealthScan is { } scan)
            {
                _menu?.ShowHealthScan(scan);
                return true;
            }

            if (ClientUiState.LastView != PdaMenu.ProgramContentView
                || ClientUiState.LastProgram is not { } program)
                return false;

            var replay = ClientUiState.LastProgramName is { } savedName
                         && EntMan.TryGetComponent(program, out CartridgeComponent? cartridge)
                         && cartridge.ProgramName == savedName
                ? ClientUiState.LastProgramState
                : null;

            return TryRestoreCartridge(program, replay);
        }

        private void RememberRunningProgram(BoundUserInterfaceState? programState)
        {
            if (RunningProgram is not { } program)
                return;

            if (!EntMan.TryGetComponent(program, out CartridgeComponent? cartridge))
                return;

            ClientUiState.LastProgram = program;
            ClientUiState.LastProgramName = cartridge.ProgramName;
            if (programState != null)
                ClientUiState.LastProgramState = programState;
        }

        private void EndMedTekSession()
        {
            ClientUiState.MedTekSessionActive = false;
        }

        /// Hosts the ringtone editor as a tab next to Settings.
        public void AttachRingtone(Control ringtone, Action close)
        {
            EnsureMenu();
            _closeRingtone = close;
            _menu?.ShowRingtone(ringtone);
        }

        /// Removes the ringtone tab and returns to Settings.
        public void DetachRingtone()
        {
            _closeRingtone = null;
            if (_menu is { Disposed: false })
                _menu.HideRingtone();
        }

        private void OnProgramItemPressed(EntityUid uid)
        {
            if (TryOpenMedTek(uid))
                return;

            EndMedTekSession();
            var replay = ClientUiState.LastProgram == uid ? ClientUiState.LastProgramState : null;
            TryRestoreCartridge(uid, replay);
            ActivateCartridge(uid);
        }

        private bool TryOpenMedTek(EntityUid uid)
        {
            if (!EntMan.TryGetComponent(uid, out CartridgeComponent? cartridge))
                return false;

            if (cartridge.ProgramName != MedTekProgramName)
                return false;

            EnsureMenu();
            _menu?.ShowHealthScan(ClientUiState.LastHealthScan ?? default);
            ClientUiState.MedTekSessionActive = true;
            return true;
        }

        private void EnterMedTek(HealthAnalyzerUiState state)
        {
            ClientUiState.LastHealthScan = state;
            ClientUiState.MedTekSessionActive = true;
            _menu?.ShowHealthScan(state);
        }

        protected override void ReceiveMessage(BoundUserInterfaceMessage message)
        {
            base.ReceiveMessage(message);

            if (message is not HealthAnalyzerScannedUserMessage scanMessage)
                return;

            ClientUiState.LastHealthScan = scanMessage.State;

            if (scanMessage.OpenUi)
            {
                ClientUiState.MedTekSessionActive = true; // ADT-Tweak
                EnsureMenu();
                EnterMedTek(scanMessage.State);
                return;
            }

            if (_menu is { Disposed: false, IsOnHealthScanView: true })
                _menu.UpdateHealthScanData(scanMessage.State);
        }

        private static Color? ResolveTextColor(PdaBorderColorComponent? border)
        {
            if (string.IsNullOrWhiteSpace(border?.TextColor))
                return null;

            return Color.FromHex(border.TextColor, Color.White);
        }

        private static bool IsLiteralInterface(PdaBorderColorComponent? border, Color secondary)
        {
            if (string.IsNullOrWhiteSpace(border?.InterfaceColor))
                return false;

            var hsv = Color.ToHsv(secondary);
            // Pale explicit colors are painted as written. Mid saturation stays a dark screen.
            return hsv.Z >= 0.50f && (hsv.Y >= 0.75f || hsv.Y <= 0.36f);
        }

        private static Color ResolveSecondaryColor(PdaBorderColorComponent? border)
        {
            if (!string.IsNullOrWhiteSpace(border?.InterfaceColor))
                return Color.FromHex(border.InterfaceColor, Color.FromHex("#B0B0B8"));

            var hex = FirstSaturated(border?.AccentVColor, border?.AccentHColor)
                      ?? border?.BorderColor
                      ?? "#B0B0B8";
            return Color.FromHex(hex, Color.FromHex("#B0B0B8"));
        }

        private static string? FirstSaturated(params string?[] colors)
        {
            foreach (var hex in colors)
            {
                if (string.IsNullOrWhiteSpace(hex))
                    continue;

                if (Color.ToHsv(Color.FromHex(hex)).Y >= 0.2f)
                    return hex;
            }

            return null;
        }

        private static Color ResolveMainFrameColor(PdaBorderColorComponent? border)
        {
            return Color.FromHex(border?.BorderColor ?? "#B0B0B8", Color.FromHex("#B0B0B8"));
        }
        // ADT-Tweak end

        protected override void UpdateState(BoundUserInterfaceState state)
        {
            // ADT-Tweak Start: Deprecated MedTek session
            // base.UpdateState(state);

            // if (ClientUiState.MedTekSessionActive && ClientUiState.LastHealthScan is { } scan)
            // {
            //     EnsureMenu();
            //     _menu?.ShowHealthScan(scan);
            // }

            // _menu?.ThemeProgramView();

            // if (state is not PdaUpdateState updateState)
            //     return;
            // ADT-Tweak End
            EnsureMenu();

            if (_menu == null)
            {
                _pdaSystem.Log.Error("PDA state received before menu was created.");
                return;
            }
            
            // ADT-Tweak - New logic for MedTek (WIP)
            var keepMedTek = ClientUiState.MedTekSessionActive && ClientUiState.LastHealthScan != null;
            if (keepMedTek)
                _menu.Visible = false;

            base.UpdateState(state);

            if (state is PdaUpdateState updateState)
                _menu.UpdateState(updateState);

            RememberRunningProgram(state is CartridgeLoaderUiState ? null : state);
            if (state is not CartridgeLoaderUiState)
                _menu.ThemeProgramView();
            if (state is CartridgeLoaderUiState && _menu.CurrentView == PdaMenu.ProgramContentView)
                RequestRunningProgramState();
            _menu.Visible = true;
            // ADT-Tweak End
        }

        protected override void AttachCartridgeUI(Control cartridgeUIFragment, string? title)
        {
            if (cartridgeUIFragment.Disposed || _menu == null)
                return;

            if (cartridgeUIFragment.Parent != _menu.ProgramView)
            {
                cartridgeUIFragment.Orphan();
                _menu.ProgramView.AddChild(cartridgeUIFragment);
            }

            if (ClientUiState.MedTekSessionActive && ClientUiState.LastHealthScan is { } scan)
            {
                _menu?.ShowHealthScan(scan);
                return;
            }

            if (title == Loc.GetString(WantedListProgramName))
            {
                ClientUiState.WantedListSessionActive = true;
                _menu?.ToProgramView(title);
                _menu?.ThemeProgramView();
                return;
            }

            ClientUiState.WantedListSessionActive = false;
            EndMedTekSession();
            _menu?.ToProgramView(title ?? Loc.GetString("comp-pda-io-program-fallback-title"));
            _menu?.ThemeProgramView();
        }

        protected override void DetachCartridgeUI(Control cartridgeUIFragment)
        {
            if (_menu is null)
                return;

            _menu.ProgramView.RemoveChild(cartridgeUIFragment);
            
            // ADT-Tweak Start: Deprecated MedTek session
            // if (ClientUiState.MedTekSessionActive && ClientUiState.LastHealthScan is { } scan)
            // {
            //     _menu.ShowHealthScan(scan);
            //     return;
            // }
            // ADT-Tweak End

            if (ClientUiState.MedTekSessionActive && ClientUiState.LastHealthScan != null)
                return;

            _menu.ToHomeScreen();
            _menu.HideProgramHeader();
        }

        protected override void UpdateAvailablePrograms(List<(EntityUid, CartridgeComponent)> programs)
        {
            _menu?.UpdateAvailablePrograms(programs);
        }

        private PdaBorderColorComponent? GetBorderColorComponent()
        {
            return EntMan.GetComponentOrNull<PdaBorderColorComponent>(Owner);
        }
    }
}
