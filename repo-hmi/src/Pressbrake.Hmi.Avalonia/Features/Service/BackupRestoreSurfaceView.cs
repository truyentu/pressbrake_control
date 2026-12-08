using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using HA = Avalonia.Layout.HorizontalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Kit = Pressbrake.Hmi.Avalonia.Features.Service.ServiceUiKit;

namespace Pressbrake.Hmi.Avalonia.Features.Service;

/// <summary>
/// Vertical Strangler screen module for approved BACKUP-RESTORE-B01 baseline.
/// </summary>
public sealed class BackupRestoreScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new BackupRestoreScreenModule());

    public string ScreenId => "BACKUP-RESTORE";
    public Type ViewModelType => typeof(BackupRestoreViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new BackupRestoreView((BackupRestoreViewModel)viewModel);
}

/// <summary>
/// Full-bleed 1280x800 Explorer Backup / Restore catalog and inspector matching catalog-vi.png.
/// </summary>
public sealed class BackupRestoreSurfaceView : UserControl
{
    private readonly BackupRestoreViewModel _vm;
    private readonly DynamicScopeBinder _scopeBinder;
    private readonly ExplorerTopBottomFrameView _frame;
    private readonly TextBlock _title, _banner, _binding, _stageQual, _diffText, _status, _footMeta;
    private readonly TextBlock _hdrName, _hdrRev, _hdrTime, _hdrKind, _createHdr, _restoreHdr, _deleteHdr;
    private readonly TextBox _filterBox, _nameBox, _cmtBox, _machConfirmBox, _delConfirmBox;
    private readonly CheckBox _scopeAck;
    private readonly StackPanel _entriesPanel;
    private readonly Button _backBtn, _menuBtn, _refreshBtn, _createBtn, _dryRunBtn;
    private readonly Button _preimageBtn, _applyBtn, _cancelBtn, _rollbackBtn, _verifyBtn, _deleteBtn;
    private string _lastEntriesSig = "<init>";
    private bool _subscribed, _syncing;

    public BackupRestoreSurfaceView(BackupRestoreViewModel vm, Control? facadeOwner = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight;
        _scopeBinder = new DynamicScopeBinder(this, facadeOwner);

        _frame = new ExplorerTopBottomFrameView();
        var font = new FontFamily(Pal.DefaultFontFamily);

        _title = Reg(Kit.Text("Backup_PageTitleText", font, 28, Pal.BodyInkBrush, bold: true));
        _filterBox = Reg(Kit.Box("Backup_FilterBox", 250, () => _syncing, v => _vm.FilterText = v, "Filter backup..."));
        _refreshBtn = Reg(Kit.OutlineBtn("Backup_RefreshBtn", "Refresh", () => _ = _vm.RefreshAsync(), new(14, 7)));
        _backBtn = Reg(Kit.OutlineBtn("Backup_BackBtn", "←", () => _vm.NavigateBack(), new(12, 7)));
        var header = Kit.RowGrid("*,Auto,Auto,Auto", 10, new(0, 0, 0, 10), _title, _filterBox, _refreshBtn, _backBtn);

        _hdrName = Kit.Text(null, font, 13, Pal.BodyInkBrush, bold: true);
        _hdrRev = Kit.Text(null, font, 13, Pal.BodyInkBrush, bold: true);
        _hdrTime = Kit.Text(null, font, 13, Pal.BodyInkBrush, bold: true);
        _hdrKind = Kit.Text(null, font, 13, Pal.BodyInkBrush, bold: true);
        var tblHeader = new Border
        {
            Background = Pal.ServiceTableHeaderBrush, BorderBrush = Kit.BorderMuted,
            BorderThickness = new(0, 0, 0, 1), Padding = new(14, 9),
            Child = Kit.RowGrid("*,68,185,112", 10, default, _hdrName, _hdrRev, _hdrTime, _hdrKind),
        };
        _entriesPanel = Reg(new StackPanel { Name = "Backup_EntriesPanel", Spacing = 0 });
        var scroller = new ScrollViewer { Content = _entriesPanel };
        var tableGrid = new Grid { RowDefinitions = new("Auto,*") };
        Grid.SetRow(tblHeader, 0); Grid.SetRow(scroller, 1);
        tableGrid.Children.Add(tblHeader); tableGrid.Children.Add(scroller);
        var leftCard = new Border
        { Background = Pal.ExplorerPaneBgBrush, BorderBrush = Kit.BorderMuted, BorderThickness = new(1), Child = tableGrid };

        _banner = Reg(new TextBlock
        { Name = "Backup_BoundaryBannerText", FontFamily = font, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = Pal.BodyInkBrush, TextWrapping = TextWrapping.Wrap });
        _binding = Reg(new TextBlock
        { Name = "Backup_BindingText", FontFamily = font, FontSize = 12, Foreground = Pal.ClockInkBrush, TextWrapping = TextWrapping.Wrap });
        _stageQual = Reg(new TextBlock
        { Name = "Backup_StageQualityText", FontFamily = font, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = Pal.ReceiptInkBrush, TextWrapping = TextWrapping.Wrap });
        _verifyBtn = Reg(Kit.OutlineBtn("Backup_PostVerifyBtn", "Post-Verify", () => _ = _vm.PostVerifyAsync(), new(12, 6), 13));
        _diffText = Reg(new TextBlock
        { Name = "Backup_DiffSummaryText", FontFamily = font, FontSize = 12, Foreground = Pal.BodyInkBrush, TextWrapping = TextWrapping.Wrap });

        _createHdr = Kit.Text(null, font, 13, Pal.ContextInkBrush, bold: true);
        _nameBox = Reg(Kit.Box("Backup_NameBox", 336, () => _syncing, v => _vm.BackupNameRaw = v, "Backup name"));
        _cmtBox = Reg(Kit.Box("Backup_CommentBox", 336, () => _syncing, v => _vm.BackupCommentRaw = v, "Comment"));

        _restoreHdr = Kit.Text(null, font, 13, Pal.ContextInkBrush, bold: true);
        _machConfirmBox = Reg(Kit.Box("Backup_MachineIdConfirmBox", 336, () => _syncing, v => _vm.MachineIdConfirmRaw = v, "Machine ID confirm"));
        _scopeAck = Reg(new CheckBox { Name = "Backup_ScopeAckCheck", Foreground = Pal.BodyInkBrush, FontSize = 12 });
        _scopeAck.IsCheckedChanged += (_, _) => { if (!_syncing) _vm.ScopeAckChecked = _scopeAck.IsChecked == true; };
        _preimageBtn = Reg(Kit.OutlineBtn("Backup_SavePreimageBtn", "Preimage", () => _ = _vm.SavePreimageAsync(), new(12, 6), 12));
        _rollbackBtn = Reg(Kit.OutlineBtn("Backup_RollbackBtn", "Rollback", () => _ = _vm.RollbackAsync(), new(12, 6), 12));

        _deleteHdr = Kit.Text(null, font, 13, Pal.ContextInkBrush, bold: true);
        _delConfirmBox = Reg(Kit.Box("Backup_DeleteConfirmBox", 336, () => _syncing, v => _vm.DeleteNameConfirmRaw = v, "Confirm backup name to delete"));
        _status = Reg(new TextBlock
        { Name = "Backup_StatusText", FontFamily = font, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = Pal.ErrorInkBrush, TextWrapping = TextWrapping.Wrap });

        var inspector = new Border
        {
            Background = Pal.ExplorerPaneBgBrush, BorderBrush = Kit.BorderMuted, BorderThickness = new(1), Padding = new(14, 10),
            Child = new ScrollViewer
            {
                Content = Kit.VStack(7,
                    Kit.WarnBanner(_banner, default),
                    _binding, _stageQual, _verifyBtn, _diffText,
                    Sep(), _createHdr, _nameBox, _cmtBox,
                    Sep(), _restoreHdr, _machConfirmBox, _scopeAck, Kit.HStack(8, _preimageBtn, _rollbackBtn),
                    Sep(), _deleteHdr, _delConfirmBox, _status),
            },
        };

        var bodyGrid = Kit.RowGrid("*,380", 16, default, leftCard, inspector);

        _footMeta = Kit.Text(null, font, 12, Pal.ContextInkBrush);
        _createBtn = Reg(Kit.OutlineBtn("Backup_CreateBtn", "+ Create", () => _ = _vm.CreateBackupAsync(), new(14, 8), 14));
        _deleteBtn = Reg(Kit.OutlineBtn("Backup_DeleteBtn", "Delete", () => _ = _vm.DeleteBackupAsync(), new(14, 8), 14));
        _dryRunBtn = Reg(Kit.SolidBtn("Backup_DryRunBtn", "Dry-Run", Kit.GreenDryRunBrush, Pal.WhiteBrush, () => _ = _vm.DryRunAsync(), new(14, 8), 14));
        _applyBtn = Reg(Kit.SolidBtn("Backup_ApplyRestoreBtn", "Apply Restore", Pal.SkyPrimaryBtnTealBrush, Pal.WhiteBrush, () => _ = _vm.ApplyRestoreAsync(), new(14, 8), 14));
        _cancelBtn = Reg(Kit.OutlineBtn("Backup_CancelBtn", "Cancel", _vm.CancelPreview, new(12, 8), 14));
        _menuBtn = Reg(Kit.OutlineBtn("Backup_MenuBtn", "↶ Service", () => _vm.NavigateBack(), new(14, 8), 14));
        var bottomBar = new Border
        {
            BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 1, 0, 0),
            Padding = new(0, 10, 0, 0), Margin = new(0, 10, 0, 0),
            Child = Kit.RowGrid("*,Auto,Auto,Auto,Auto,Auto,Auto", 8, default,
                _footMeta, _createBtn, _deleteBtn, _dryRunBtn, _applyBtn, _cancelBtn, _menuBtn),
        };

        var layout = new Grid { RowDefinitions = new("Auto,*,Auto") };
        Grid.SetRow(header, 0); Grid.SetRow(bodyGrid, 1); Grid.SetRow(bottomBar, 2);
        layout.Children.Add(header); layout.Children.Add(bodyGrid); layout.Children.Add(bottomBar);
        _frame.BodyHost.Content = new Border { Background = Pal.ExplorerCanvasBrush, Padding = new(16, 12, 16, 10), Child = layout };
        Content = _frame;

        AttachedToVisualTree += (_, _) => { if (!_subscribed) { _vm.Shell.PropertyChanged += OnShellChanged; _subscribed = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_subscribed) { _vm.Shell.PropertyChanged -= OnShellChanged; _subscribed = false; } };
        Refresh();
    }

    public BackupRestoreViewModel ViewModel => _vm;
    private void OnShellChanged(object? sender, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        _syncing = true;
        try
        {
            var loc = _vm.Shell.Localizer; bool isEn = loc.CurrentLanguage == "EN";
            _frame.RefreshStatusFooter(_vm.Shell);
            _frame.TopLeftText.Text = isEn
                ? "SIMULATION · GAP13 · OPAQUE DEMO CONFIG (NO REAL MACHINE PARAMETERS)"
                : "MÔ PHỎNG · GAP13 · CẤU HÌNH OPAQUE DEMO, KHÔNG PARAMETER MÁY THẬT";

            _title.Text = loc["nav.backup"]; _refreshBtn.Content = loc["info.refresh"];
            _createBtn.Content = $"+ {loc["br.create"]}"; _dryRunBtn.Content = loc["br.dry_run"];
            _preimageBtn.Content = loc["br.preimage"]; _applyBtn.Content = loc["br.apply"];
            _cancelBtn.Content = loc["kp.cancel"]; _rollbackBtn.Content = loc["br.rollback"];
            _verifyBtn.Content = loc["br.post_verify"]; _deleteBtn.Content = loc["br.delete"];
            _scopeAck.Content = loc["br.scope_ack"]; _menuBtn.Content = $"↶ {loc["pb09.menu"]}";

            _hdrName.Text = isEn ? "Backup name" : "Tên backup";
            _hdrRev.Text = "Rev";
            _hdrTime.Text = isEn ? "Time (UTC)" : "Thời gian";
            _hdrKind.Text = isEn ? "Kind" : "Loại";
            _createHdr.Text = isEn ? "Create backup" : "Tạo bản sao lưu";
            _restoreHdr.Text = isEn ? "Restore guard & recovery" : "Xác nhận khôi phục & bảo vệ";
            _deleteHdr.Text = isEn ? "Delete confirmation" : "Xác nhận xóa backup";

            _banner.Text = _vm.BoundaryBannerText;
            _binding.Text = $"Machine:{_vm.PinnedMachineId} | Profile:{_vm.Shell.CurrentProfileCode} | Role:{_vm.Shell.CurrentRole} | Stopped:{_vm.Shell.IsMachineStopped} | Sel:{_vm.SelectedBackupId ?? "—"}";
            _stageQual.Text = $"Stage:{_vm.RestoreStage} | Restart:{_vm.RestartRequired} | Quality:{_vm.ConfigQualityBadge} | Last:{_vm.LastBackupId ?? "—"} | Preimage:{_vm.PreimageBackupId ?? "—"} | Active:{_vm.ActiveRestoredBackupId ?? "—"}";
            _footMeta.Text = $"Last Backup: {_vm.LastBackupId ?? "—"} · Stage: {_vm.RestoreStage}";

            Kit.SyncBox(_filterBox, _vm.FilterText); Kit.SyncBox(_nameBox, _vm.BackupNameRaw);
            Kit.SyncBox(_cmtBox, _vm.BackupCommentRaw); Kit.SyncBox(_machConfirmBox, _vm.MachineIdConfirmRaw);
            Kit.SyncBox(_delConfirmBox, _vm.DeleteNameConfirmRaw); _scopeAck.IsChecked = _vm.ScopeAckChecked;

            _createBtn.IsEnabled = _vm.CanCreate; _dryRunBtn.IsEnabled = _vm.CanServiceAction;
            _preimageBtn.IsEnabled = _vm.CanSavePreimage; _applyBtn.IsEnabled = _vm.CanApplyRestore;
            _cancelBtn.IsEnabled = _vm.HasActiveStaging && !_vm.IsCommitting;
            _rollbackBtn.IsEnabled = _vm.CanServiceAction; _verifyBtn.IsEnabled = _vm.CanServiceAction;
            _deleteBtn.IsEnabled = _vm.CanServiceAction;
            foreach (var b in new[] { _createBtn, _dryRunBtn, _preimageBtn, _applyBtn, _cancelBtn, _rollbackBtn, _verifyBtn, _deleteBtn })
                b.Opacity = b.IsEnabled ? 1.0 : 0.45;

            var d = _vm.DryRunPreview;
            _diffText.Text = d is null ? string.Empty : $"Diff [{d.BackupId} SHA256:{d.TargetSha256Hex}]: {string.Join(", ", d.ChangedTokens)}";
            RebuildEntries(isEn);
            _status.Text = _vm.LastErrorCode ?? string.Empty;
        }
        finally { _syncing = false; }
    }

    private void RebuildEntries(bool isEn)
    {
        string sig = $"{isEn}|{_vm.SelectedBackupId}|{string.Join('|', _vm.VisibleEntries.Select(e => $"{e.BackupId}:{_vm.GetDisplayName(e)}:{e.ProtectedCopy}:{e.Sha256Hex}"))}";
        if (sig == _lastEntriesSig) return;
        _lastEntriesSig = sig; _entriesPanel.Children.Clear();

        var dynScope = _scopeBinder.RebuildScope();
        var font = new FontFamily(Pal.DefaultFontFamily);
        foreach (var e in _vm.VisibleEntries)
        {
            string bid = e.BackupId; bool selected = _vm.SelectedBackupId == bid;
            IBrush fg = selected ? Pal.WhiteBrush : Pal.BodyInkBrush;
            IBrush subFg = selected ? Pal.BarInkBrush : Pal.ContextInkBrush;
            string kind = e.ProtectedCopy ? (isEn ? "Protected" : "Bảo vệ") : (isEn ? "Sample" : "Bản mẫu");
            string shaShort = e.Sha256Hex[..Math.Min(12, e.Sha256Hex.Length)];

            var nameCol = Kit.VStack(2,
                Kit.Text(null, font, 14, fg, bold: true).WithText(_vm.GetDisplayName(e)),
                Kit.Text(null, font, 11, subFg).WithText($"{bid} · {e.MachineId} · {shaShort}"));
            var rowGrid = Kit.RowGrid("*,68,185,112", 10, default,
                nameCol,
                Kit.Text(null, font, 13, fg).WithText($"r{e.ProfileRevision}"),
                Kit.Text(null, font, 12, fg).WithText(e.CreatedUtc),
                Kit.Text(null, font, 13, fg).WithText(kind));

            var btn = DynamicScopeBinder.RegisterDynamic(dynScope, new Button
            {
                Name = $"Backup_SelectBtn_{Kit.SafeId(bid)}", Theme = IndustrialControlThemes.FlatButton,
                HorizontalAlignment = HA.Stretch, HorizontalContentAlignment = HA.Stretch,
                Background = selected ? Pal.MenuRowTealBrush : Pal.ExplorerPaneBgBrush,
                BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 0, 1),
                Padding = new(14, 10), Content = rowGrid,
            });
            btn.Click += (_, _) => _vm.SelectBackup(bid);
            _entriesPanel.Children.Add(btn);
        }
    }

    private static Border Sep() => new() { Height = 1, Background = Pal.TableDividerBorderBrush, Margin = new(0, 2) };
    private T Reg<T>(T control) where T : Control => _scopeBinder.RegisterStatic(control);
}

internal static class TextBlockTextExtensions
{
    internal static TextBlock WithText(this TextBlock tb, string text) { tb.Text = text; return tb; }
}
