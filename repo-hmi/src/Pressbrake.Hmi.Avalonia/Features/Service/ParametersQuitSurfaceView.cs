using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.Features.MachineSettings;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using HA = Avalonia.Layout.HorizontalAlignment;
using VA = Avalonia.Layout.VerticalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Kit = Pressbrake.Hmi.Avalonia.Features.Service.ServiceUiKit;

namespace Pressbrake.Hmi.Avalonia.Features.Service;

public sealed class ParametersQuitScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new ParametersQuitScreenModule());
    public string ScreenId => "PARAMETERS-QUIT";
    public Type ViewModelType => typeof(ParametersQuitViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new ParametersQuitView((ParametersQuitViewModel)viewModel);
}

public sealed class ParametersQuitSurfaceView : UserControl
{
    private static readonly string[] Modes = ["A", "B"];

    private readonly ParametersQuitViewModel _vm;
    private readonly DynamicScopeBinder _scope;
    private readonly ServiceSlimChromeView _chrome;
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly TextBlock _title, _binding, _status, _lockedGroupsText, _restrictedText;
    private readonly TextBlock _demoBanner, _hField, _hDraft, _hStored, _storedRuntimeText;
    private readonly TextBlock _diffText, _backDirtyText, _quitSummaryText, _quitCleanText, _quitCardTitle;
    private readonly TextBox _labelBox, _timeoutBox;
    private readonly ComboBox _modeCombo;
    private readonly StackPanel _dirtyOwnersPanel;
    private readonly Border _paramsWorkspace, _lockedRealPanel, _restrictedNotice, _demoEditorPanel, _footBar;
    private readonly Border _diffModal, _backDirtyModal, _quitWorkspace;
    private readonly ScrollViewer _overviewScroller;
    private readonly MachineSettingsEditorView _msEditor;
    private readonly Button _menuBtn, _tryRealBtn, _openDriveBtn, _openCalibBtn, _previewBtn, _discardBtn, _verifyBtn, _applyBtn, _cancelDiffBtn;
    private readonly Button _keepEditBtn, _discardBackBtn, _quitPrepBtn, _quitConfirmBtn, _quitCancelBtn, _quitReconBtn;
    private string _ownersSig = "<init>";
    private bool _sub, _syncing;

    public ParametersQuitSurfaceView(ParametersQuitViewModel vm, Control? facadeOwner = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight;
        _scope = new DynamicScopeBinder(this, facadeOwner);

        _chrome = new ServiceSlimChromeView(_scope.CurrentScope, backButtonName: "ParamsQuit_BackBtn")
        { OnBackClick = () => _vm.NavigateBack() };
        _scope.RegisterStatic(_chrome.BackButton);

        _title = Reg(Kit.Text("ParamsQuit_PageTitleText", _font, 26, Pal.BodyInkBrush, true));
        _binding = Reg(Kit.Text("ParamsQuit_BindingText", _font, 12, Pal.ContextInkBrush));
        _status = Reg(Kit.Text("ParamsQuit_StatusText", _font, 13, Pal.ErrorInkBrush, true));
        var header = Kit.RowGrid("*,Auto,Auto", 12, new(0, 0, 0, 10), _title, _status,
            new Border { Background = Pal.ServiceCardBrush, BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(1), CornerRadius = new(3), Padding = new(10, 5), Child = _binding });

        _lockedGroupsText = WrapTb("Params_LockedGroupsText", 13, Pal.BodyInkBrush);
        _openDriveBtn = Out("Ms_OpenDriveBtn", "", () => _ = _vm.MachineSettings.OpenSectionAsync("DRIVE"), new(10, 5), 12);
        _openCalibBtn = Out("Ms_OpenCalibBtn", "", () => _ = _vm.MachineSettings.OpenSectionAsync("CALIB"), new(10, 5), 12);
        _tryRealBtn = Out("Params_TryRealWriteBtn", "", () => _ = _vm.TryWriteRealParametersAsync(), new(12, 6), 13);
        _lockedRealPanel = Kit.Card(Kit.RowGrid("*,Auto", 12, default, _lockedGroupsText, Kit.HStack(8, _openDriveBtn, _openCalibBtn, _tryRealBtn)), new(12, 8), Pal.ServiceCardBrush);
        _lockedRealPanel.Name = "Params_LockedRealPanel"; Reg(_lockedRealPanel);

        _restrictedText = WrapTb("Params_RestrictedText", 15, Pal.ErrorInkBrush, true);
        _restrictedNotice = Reg(new Border { Name = "Params_RestrictedNotice", Background = Pal.ErrorBackgroundBrush, BorderBrush = Pal.ErrorBorderBrush, BorderThickness = new(4, 1, 1, 1), Padding = new(16), Child = _restrictedText });

        _demoBanner = Kit.Text(null, _font, 13, Pal.BodyInkBrush);
        _hField = Kit.Text(null, _font, 13, Pal.BodyInkBrush, true);
        _hDraft = Kit.Text(null, _font, 13, Pal.BodyInkBrush, true);
        _hStored = Kit.Text(null, _font, 13, Pal.BodyInkBrush, true);
        var edHdr = new Border { Background = Pal.ServiceTableHeaderBrush, BorderBrush = Kit.BorderMuted, BorderThickness = new(1, 1, 1, 0), Padding = new(14, 8), Child = Kit.RowGrid("220,260,*", 12, default, _hField, _hDraft, _hStored) };
        _labelBox = Reg(Kit.Box("Params_DemoLabelBox", 220, () => _syncing, v => _vm.RawDemoLabel = v, "DEMO"));
        _timeoutBox = Reg(Kit.Box("Params_DemoTimeoutBox", 160, () => _syncing, v => _vm.RawDemoTimeoutMs = v, "1000"));
        _modeCombo = Reg(new ComboBox { Name = "Params_DemoModeCombo", Width = 120, MinHeight = 32, ItemsSource = Modes, FontSize = 14 });
        _modeCombo.SelectionChanged += (_, _) => { if (!_syncing && _modeCombo.SelectedItem is string m) _vm.RawDemoModeEnum = m; };
        _storedRuntimeText = WrapTb("Params_StoredRuntimeText", 12, Pal.ClockInkBrush);

        var edTable = Kit.Card(Kit.VStack(0, EdRow("demoLabel", _labelBox, "1–20 chars"), EdRow("demoTimeoutMs", _timeoutBox, "100–5000 ms"), EdRow("demoModeEnum", _modeCombo, "A / B (restart)")), default, Pal.ServiceCardBrush);
        _previewBtn = Out("Params_PreviewDiffBtn", "", () => _ = _vm.PreviewDiffAsync());
        _discardBtn = Out("Params_DiscardOwnBtn", "", () => _vm.DiscardOwnDraft());
        _verifyBtn = Out("Params_VerifyReadbackBtn", "", () => _ = _vm.VerifyRuntimeReadbackAsync());
        _menuBtn = Out("ParamsQuit_MenuBtn", "", () => _vm.NavigateBack(), new(16, 8));
        _demoEditorPanel = Reg(new Border { Name = "Params_DemoEditorPanel", Child = Kit.VStack(8, Kit.WarnBanner(_demoBanner, default), edHdr, edTable, _storedRuntimeText, Kit.HStack(10, _previewBtn, _discardBtn, _verifyBtn)) });
        _overviewScroller = new ScrollViewer { Content = Kit.VStack(10, _lockedRealPanel, _restrictedNotice, _demoEditorPanel) };
        _msEditor = new MachineSettingsEditorView(_vm.MachineSettings, c => _scope.RegisterStatic(c), _chrome.OverlayHost);
        _paramsWorkspace = Reg(new Border { Name = "Params_WorkspacePanel", Child = new Grid { Children = { _overviewScroller, _msEditor.HostBorder } } });

        _quitCardTitle = Kit.Text(null, _font, 24, Pal.BodyInkBrush, true);
        _quitSummaryText = WrapTb("Quit_SummaryText", 14, Pal.BodyInkBrush);
        _quitCleanText = Reg(Kit.Text("Quit_CleanOwnersText", _font, 14, Pal.ReceiptInkBrush, true));
        _dirtyOwnersPanel = Reg(new StackPanel { Name = "Quit_DirtyOwnersPanel", Spacing = 6 });
        _quitPrepBtn = Out("Quit_PrepareBtn", "Prepare Quit", () => { _ = _vm.PrepareQuitAsync(); });
        _quitConfirmBtn = Solid("Quit_ConfirmBtn", "Confirm Quit", Pal.SkyPrimaryBtnTealBrush, () => { _ = _vm.ConfirmQuitAsync(); }, new(16, 8));
        _quitCancelBtn = Out("Quit_CancelBtn", "Cancel", () => { _ = _vm.CancelQuitAsync(); });
        _quitReconBtn = Solid("Quit_ReconnectBtn", "Reconnect", Kit.GreenDryRunBrush, () => { _ = _vm.ReconnectSessionAsync(); }, new(16, 8));

        var quitCard = Kit.Card(Kit.VStack(14, _quitCardTitle, _quitSummaryText, _quitCleanText, _dirtyOwnersPanel,
            Kit.HStack(10, _quitPrepBtn, _quitConfirmBtn, _quitCancelBtn, _quitReconBtn)), new(28), Pal.ServiceCardBrush);
        quitCard.MaxWidth = 880; quitCard.HorizontalAlignment = HA.Center; quitCard.VerticalAlignment = VA.Center;
        _quitWorkspace = Reg(new Border { Name = "Quit_WorkspacePanel", Child = quitCard });

        _footBar = new Border
        {
            BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 1, 0, 0), Padding = new(0, 8, 0, 0), Margin = new(0, 8, 0, 0),
            Child = Kit.RowGrid("*,Auto", 10, default, new Border(), _menuBtn),
        };
        var bodyHost = new Grid { Children = { _paramsWorkspace, _quitWorkspace } };
        _chrome.BodyHost.Content = new Border
        { Background = Pal.ServiceCanvasBrush, Padding = new(24, 14, 24, 12), Child = Kit.FrameGrid(header, bodyHost, _footBar) };

        _diffText = WrapTb("Params_DiffPreviewText", 14, Pal.BodyInkBrush);
        _applyBtn = Solid("Params_ApplyDemoBtn", "Apply", Kit.GreenDryRunBrush, () => { _ = _vm.ApplyDemoAsync(); }, new(18, 10), 15);
        _cancelDiffBtn = Out("Params_CancelDiffBtn", "Cancel", _vm.CancelDiffPreview, new(16, 10), 15);
        _diffModal = Modal("Params_DiffPreviewModal", "Diff / Apply · DEMO only", _vm.CancelDiffPreview,
            Kit.VStack(12, _diffText, Kit.HStack(10, _applyBtn, _cancelDiffBtn)));

        _backDirtyText = WrapTb("Params_BackDirtyText", 15, Pal.BodyInkBrush);
        _keepEditBtn = Out("Params_KeepEditingBtn", "Keep Editing", _vm.KeepEditing, new(14, 9));
        _discardBackBtn = Solid("Params_DiscardAndBackBtn", "Discard & Back", Pal.ErrorBorderBrush, () => _vm.DiscardOwnAndBack(), new(14, 9));
        _backDirtyModal = Modal("Params_BackDirtyModal", "Unsaved DEMO_EDITOR/1 draft", _vm.KeepEditing,
            Kit.VStack(12, _backDirtyText, Kit.HStack(10, _keepEditBtn, _discardBackBtn)));
        Content = _chrome;

        AttachedToVisualTree += (_, _) => { if (!_sub) { _vm.Shell.PropertyChanged += OnShellChanged; _sub = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_sub) { _vm.Shell.PropertyChanged -= OnShellChanged; _sub = false; } };
        Refresh();
    }

    public ParametersQuitViewModel ViewModel => _vm;
    private void OnShellChanged(object? sender, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        _syncing = true;
        try
        {
            var l = _vm.Shell.Localizer; bool en = l.CurrentLanguage == "EN"; var snap = _vm.Shell.LatestSnapshot;
            _chrome.RefreshStatusFooter(_vm.Shell);
            _chrome.BreadcrumbText.Text = _vm.IsParametersMode
                ? (en ? "Menu → … → Service → Parameters" : "Trình đơn → … → Dịch vụ → Tham số")
                : (en ? "Menu → Quit" : "Trình đơn → Thoát");

            bool showEd = _vm.IsParametersMode && !_vm.IsDemoEditorRestricted;
            bool msActive = showEd && _vm.MachineSettings.IsEditorActive;
            _title.Text = !_vm.IsParametersMode ? l["pq.quit_title"]
                : !msActive ? l["pq.params_title"]
                : _vm.MachineSettings.IsDriveSection ? "Parameters · Controller / Drive" : "Parameters · Calibration / Limits";
            _menuBtn.Content = en ? "Back" : "Trở về";
            _binding.Text = $"{snap?.MachineId ?? _vm.Shell.IpcClient.MachineId ?? "—"} | {_vm.Shell.CurrentProfileCode} | {snap?.CurrentBootId ?? "—"} | {_vm.Shell.CurrentRole}";
            _status.Text = _vm.LastErrorCode ?? _vm.UiPhase;
            _paramsWorkspace.IsVisible = _vm.IsParametersMode; _quitWorkspace.IsVisible = _vm.IsQuitMode;
            _overviewScroller.IsVisible = !msActive;
            _footBar.IsVisible = !msActive;

            _lockedGroupsText.Text = $"{l["pq.real_locked"]} [{_vm.SchemaStatus}]: {string.Join(" · ", _vm.LockedRealGroups.Select(g => $"{g}=NO_SCHEMA"))}";
            _openDriveBtn.IsVisible = _openCalibBtn.IsVisible = showEd;
            _openDriveBtn.Content = en ? "Controller / Drive" : "Cấu hình Máy · Drive";
            _openCalibBtn.Content = en ? "Calibration / Limits" : "Hiệu chuẩn · Giới hạn";
            _tryRealBtn.Content = l["pq.try_real"]; _restrictedText.Text = l["pq.restricted"];
            _restrictedNotice.IsVisible = _vm.IsParametersMode && _vm.IsDemoEditorRestricted;
            _demoEditorPanel.IsVisible = showEd;
            _msEditor.Refresh(en, _vm.IsCommitting || _vm.Shell.IsIpcBusy);

            _demoBanner.Text = en
                ? "DEMO_EDITOR/1 verifies transaction contract only. Not real machine parameters or Preferences."
                : "DEMO_EDITOR/1 chỉ kiểm hợp đồng giao dịch. Không là tham số máy thật hoặc Preferences.";
            _hField.Text = en ? "Demo field" : "Field mẫu";
            _hDraft.Text = en ? "Draft" : "Bản nháp"; _hStored.Text = en ? "Rule / Unit" : "Quy tắc / Đơn vị";
            _previewBtn.Content = l["pq.preview"]; _discardBtn.Content = l["pb01.discard"]; _verifyBtn.Content = l["pq.verify"];
            _applyBtn.Content = l["pb08.apply"]; _cancelDiffBtn.Content = l["kp.cancel"];
            _previewBtn.IsEnabled = _applyBtn.IsEnabled = _verifyBtn.IsEnabled = !_vm.IsCommitting;
            _keepEditBtn.Content = l["pq.keep_edit"]; _discardBackBtn.Content = l["pq.discard_back"];

            var st = _vm.StoredDemo; var rt = _vm.RuntimeDemo;
            _storedRuntimeText.Text = !showEd ? string.Empty
                : $"DEMO_EDITOR/1 | Stored[r{st.DemoRevision}: {st.DemoLabel}, {st.DemoTimeoutMs} ms, {st.DemoModeEnum}]" +
                  $" | Runtime[r{rt.DemoRevision}: {rt.DemoLabel}, {rt.DemoTimeoutMs} ms, {rt.DemoModeEnum}]" +
                  $" | Stage:{_vm.DemoStage} | RestartReq:{_vm.RestartRequired} | BackupRec:{_vm.IsBackupRecommended}";
            Kit.SyncBox(_labelBox, showEd ? _vm.RawDemoLabel : string.Empty);
            Kit.SyncBox(_timeoutBox, showEd ? _vm.RawDemoTimeoutMs : string.Empty);
            string md = showEd ? _vm.RawDemoModeEnum : "A";
            if (_modeCombo.SelectedItem as string != md) _modeCombo.SelectedItem = md;

            _diffModal.IsVisible = showEd && _vm.IsDiffPreviewOpen && _vm.ActiveDiffPreview is not null;
            _diffText.Text = _vm.ActiveDiffPreview is { } pv && showEd
                ? $"DIFF r{pv.Before.DemoRevision}->{pv.After.DemoRevision}: Label '{pv.Before.DemoLabel}'->'{pv.After.DemoLabel}'" +
                  $" | Timeout {pv.Before.DemoTimeoutMs}->{pv.After.DemoTimeoutMs} ms" +
                  $" | Mode {pv.Before.DemoModeEnum}->{pv.After.DemoModeEnum} | Restart:{pv.WillRequireRestart}"
                : string.Empty;
            _backDirtyModal.IsVisible = _vm.IsParametersMode && _vm.IsBackDirtyGuardOpen;
            _backDirtyText.Text = l["pq.dirty_guard"];

            _quitCardTitle.Text = _vm.QuitStage == "CLOSED_SIM" ? (en ? "HMI closed in simulation" : "HMI đã đóng trong mô phỏng") : l["pq.quit_title"];
            _quitPrepBtn.Content = l["pq.quit_prep"]; _quitConfirmBtn.Content = l["pq.quit_confirm"];
            _quitCancelBtn.Content = l["kp.cancel"]; _quitReconBtn.Content = l["pq.reconnect"];
            _quitConfirmBtn.IsEnabled = _vm.QuitStage == "PREPARING_QUIT" && !_vm.IsCommitting;
            _quitConfirmBtn.Opacity = _quitConfirmBtn.IsEnabled ? 1.0 : 0.45;
            _quitReconBtn.IsVisible = _vm.IsOwnershipReleased || _vm.QuitStage == "CLOSED_SIM" || _vm.Shell.IsCoreDisconnected;
            _quitSummaryText.Text = $"{l["pq.quit_cap"]} | Stage:{_vm.QuitStage} | Lifecycle:{_vm.QuitLifecyclePhase}" +
                $" | LeaseReleased:{_vm.IsOwnershipReleased} | Stopped:{_vm.Shell.IsMachineStopped}";
            _quitCleanText.Text = l["pq.owners_clean"];
            _quitCleanText.IsVisible = _vm.IsOwnerRegistryKnown && _vm.ActiveDirtyOwners.Count == 0;
            RebuildOwners();
        }
        finally { _syncing = false; }
    }

    private void RebuildOwners()
    {
        string sig = _vm.IsQuitMode ? string.Join('|', _vm.ActiveDirtyOwners) : string.Empty;
        if (sig == _ownersSig) return;
        _ownersSig = sig; _dirtyOwnersPanel.Children.Clear();
        var ns = _scope.RebuildScope();
        if (!_vm.IsQuitMode) return;
        foreach (string id in _vm.ActiveDirtyOwners)
            _dirtyOwnersPanel.Children.Add(DynamicScopeBinder.RegisterDynamic(ns, Kit.OutlineBtn($"Quit_DirtyOwner_{id}", $"DIRTY OWNER: {id} →", () => _vm.NavigateToDirtyOwner(id), new(12, 6), 13)));
    }

    private Border EdRow(string field, Control input, string hint) => new()
    {
        BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 0, 1), Padding = new(14, 8),
        Child = Kit.RowGrid("220,260,*", 12, default, Kit.Text(null, _font, 14, Pal.BodyInkBrush, true).WithText(field), input, Kit.Text(null, _font, 13, Pal.ContextInkBrush).WithText(hint)),
    };

    private Border Modal(string name, string title, Action onClose, Control body)
    {
        var card = Kit.CreateFittedModal(title, false, onClose, ServiceSlimChromeView.BodyWidth, ServiceSlimChromeView.BodyHeight, body);
        var b = Reg(new Border { Name = name, Width = ServiceSlimChromeView.BodyWidth, Height = ServiceSlimChromeView.BodyHeight, IsVisible = false, Child = card });
        Canvas.SetLeft(b, Pal.ServiceSlimRailWidth); Canvas.SetTop(b, ServiceSlimChromeView.BarHeight); _chrome.OverlayHost.Children.Add(b); return b;
    }

    private TextBlock WrapTb(string name, double fs, IBrush fg, bool bold = false) => Reg(new TextBlock { Name = name, FontFamily = _font, FontSize = fs, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal, Foreground = fg, TextWrapping = TextWrapping.Wrap });
    private Button Out(string name, string text, Action tap) => Out(name, text, tap, new(14, 8));
    private Button Out(string name, string text, Action tap, Thickness pad, double fs = 14) => Reg(Kit.OutlineBtn(name, text, tap, pad, fs));
    private Button Solid(string name, string text, IBrush bg, Action tap, Thickness pad, double fs = 14) => Reg(Kit.SolidBtn(name, text, bg, Pal.WhiteBrush, tap, pad, fs));
    private T Reg<T>(T c) where T : Control => _scope.RegisterStatic(c);
}
