using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pressbrake.Hmi.Avalonia.Shell.Registry;
using HA = Avalonia.Layout.HorizontalAlignment;
using VA = Avalonia.Layout.VerticalAlignment;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Kit = Pressbrake.Hmi.Avalonia.Features.Service.ServiceUiKit;

namespace Pressbrake.Hmi.Avalonia.Features.Service;

/// <summary>
/// Vertical Strangler screen module for approved TRANSFER-B01 baseline.
/// </summary>
public sealed class TransferScreenModule : IScreenModule
{
    [ModuleInitializer]
    internal static void InitModule() => ScreenModuleRegistry.Register(new TransferScreenModule());

    public string ScreenId => "TRANSFER";
    public Type ViewModelType => typeof(TransferViewModel);
    public bool UsesFullBleedIndustrialChrome => true;
    public Control CreateView(object viewModel) => new TransferView((TransferViewModel)viewModel);
}

/// <summary>
/// Full-bleed 1280x800 Explorer package transfer surface matching TRANSFER-B01 (export-vi.png).
/// </summary>
public sealed class TransferSurfaceView : UserControl
{
    private readonly TransferViewModel _vm;
    private readonly DynamicScopeBinder _scope;
    private readonly ExplorerTopBottomFrameView _frame = new();
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly Dictionary<string, TextBox> _rBoxes = new(StringComparer.Ordinal);
    private readonly TextBlock _title, _zoneLbl, _sha, _cmtPrev, _sum, _rcp, _status, _stageDet;
    private readonly TextBlock _leftHdr, _zoneHdr, _pkgHdr, _pkgLbl, _cmtLbl, _stageLbl;
    private readonly CheckBox _depCheck;
    private readonly TextBox _pkgBox, _cmtBox, _dxfId, _dxfName, _dxfV, _dxfRad, _dxfAng;
    private readonly StackPanel _expPanel, _inspPanel;
    private readonly WrapPanel _filesPanel;
    private readonly Button _menuBtn, _expBtn, _impBtn, _stageBtn, _refBtn, _inspBtn;
    private readonly Button _locBtn, _usbBtn, _smbBtn, _okBtn, _canBtn, _dxfKind;
    private readonly IndustrialModalCard _card;
    private readonly Border _modal;
    private string _lastSig = "<init>";
    private bool _sub, _syncing;

    public TransferSurfaceView(TransferViewModel vm, Control? facadeOwner = null)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        DataContext = vm; Width = Pal.ViewportWidth; Height = Pal.ViewportHeight;
        _scope = new DynamicScopeBinder(this, facadeOwner);

        _expBtn = Out("Transfer_DirExportBtn", "Export", () => _vm.SetDirection("EXPORT"), new(16, 8), 15);
        _impBtn = Out("Transfer_DirImportBtn", "Import", () => _vm.SetDirection("IMPORT"), new(16, 8), 15);
        _title = Txt("Transfer_PageTitleText", 26, Pal.BodyInkBrush, true, HA.Center);
        _zoneLbl = Txt("Transfer_ZoneLabelText", 12, Pal.ContextInkBrush, true);
        _status = Txt("Transfer_StatusText", 12, Pal.ErrorInkBrush, true);
        var topBar = Kit.RowGrid("Auto,Auto,*,Auto,Auto,Auto", 10, new(0, 0, 0, 10),
            _expBtn, _impBtn, _title, _zoneLbl, _status, Out("Transfer_BackBtn", "←", () => _vm.NavigateBack(), new(12, 6), 15));

        _leftHdr = Hdr(16);
        _expPanel = Reg(new StackPanel { Name = "Transfer_ExportItemsPanel", Spacing = 4 });
        _depCheck = Reg(new CheckBox { Name = "Transfer_DepConsentCheck", Foreground = Pal.BodyInkBrush, FontSize = 13 });
        _depCheck.IsCheckedChanged += (_, _) => { if (!_syncing) _vm.IncludeDependenciesConsent = _depCheck.IsChecked == true; };

        var restWrap = new WrapPanel { Margin = new(0, 4, 0, 0) };
        foreach (string rg in _vm.RestrictedGroups)
        {
            string grp = rg, n = grp == "parameters" ? "Transfer_RestrictedParamsBtn" : $"Transfer_RestrictedBtn_{grp.Replace('-', '_')}";
            var rb = Out(n, $"{grp} 🔒", () => _vm.TapRestrictedGroup(grp), new(8, 4), 11);
            rb.Opacity = 0.55; rb.Margin = new(0, 0, 4, 4); restWrap.Children.Add(rb);
        }

        _dxfKind = Out("Transfer_DxfKindToggleBtn", "PUNCH", () => { _vm.DxfToolKind = _vm.DxfToolKind == "PUNCH" ? "DIE" : "PUNCH"; Refresh(); }, new(8, 4), 11);
        _dxfId = Box("Transfer_DxfIdBox", 118, v => _vm.DxfToolIdRaw = v, "DXF ID");
        _dxfName = Box("Transfer_DxfNameBox", 136, v => _vm.DxfToolNameRaw = v, "DXF Name");
        _dxfV = Box("Transfer_DxfVBox", 76, v => _vm.DxfVOpeningRaw = v, "V");
        _dxfRad = Box("Transfer_DxfRadiusBox", 76, v => _vm.DxfRadiusRaw = v, "R");
        _dxfAng = Box("Transfer_DxfAngleBox", 76, v => _vm.DxfAngleRaw = v, "α");
        var dxfGo = Reg(Kit.SolidBtn("Transfer_DxfImportBtn", "DXF", Pal.SkyPrimaryBtnTealBrush, Pal.WhiteBrush, () => _ = _vm.ImportDxfToolAsync(), new(10, 5), 11));
        var dxfCard = Kit.Card(Kit.VStack(4, Kit.HStack(4, _dxfKind, _dxfId, dxfGo), Kit.HStack(4, _dxfName, _dxfV), Kit.HStack(4, _dxfRad, _dxfAng)), new(8, 6), Pal.ExplorerCanvasBrush);
        dxfCard.Margin = new(0, 6, 0, 0);

        var leftCard = Kit.Card(new ScrollViewer { Content = Kit.VStack(6, _leftHdr, _expPanel, _depCheck, restWrap, dxfCard) }, new(12, 10));

        _stageLbl = new TextBlock { FontFamily = _font, FontSize = 13, FontWeight = FontWeight.SemiBold, Foreground = Pal.ConfirmButtonInkBrush, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
        _stageBtn = Reg(Kit.SolidBtn("Transfer_StageBtn", "", Pal.ConfirmButtonBackgroundBrush, Pal.ConfirmButtonInkBrush,
            () => _ = _vm.Direction == "EXPORT" ? _vm.BeginStageExport() : _vm.BeginStageImport(), new(6, 8), 13));
        _stageBtn.Content = _stageLbl; _stageBtn.Width = 104; _stageBtn.Height = 92;
        _stageBtn.VerticalAlignment = VA.Center; _stageBtn.HorizontalAlignment = HA.Center;

        _zoneHdr = Hdr(15);
        _locBtn = ZoneBtn("Transfer_ZoneLocalBtn", "NC", TransferZoneKind.Local);
        _usbBtn = ZoneBtn("Transfer_ZoneUsbBtn", "USB", TransferZoneKind.Usb);
        _smbBtn = ZoneBtn("Transfer_ZoneSmbBtn", "SMB_LAN2", TransferZoneKind.SmbLan2);
        var zoneCol = new Border
        { BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 1, 0), Padding = new(10), Child = Kit.VStack(8, _zoneHdr, _locBtn, _usbBtn, _smbBtn) };

        _pkgHdr = Hdr(15);
        _refBtn = Out("Transfer_RefreshZoneBtn", "Refresh", () => _ = _vm.RefreshZoneAsync(), new(10, 5), 12);
        _inspBtn = Out("Transfer_InspectBtn", "Inspect", () => _ = _vm.InspectPackageAsync(), new(10, 5), 12);
        _sha = Txt("Transfer_Sha256BadgeText", 11, Pal.ReceiptInkBrush, true);
        _cmtPrev = Txt("Transfer_InspectedCommentText", 12, Pal.ContextInkBrush);
        _filesPanel = Reg(new WrapPanel { Name = "Transfer_ZoneFilesPanel" });
        _inspPanel = Reg(new StackPanel { Name = "Transfer_InspectItemsPanel", Spacing = 4 });
        _sum = Txt("Transfer_SummaryText", 12, Pal.ContextInkBrush);
        _rcp = Txt("Transfer_ReceiptsText", 12, Pal.ReceiptInkBrush); _rcp.TextWrapping = TextWrapping.Wrap;

        var pkgCol = new Border
        {
            Padding = new(12, 10),
            Child = Kit.VStack(6, Kit.RowGrid("*,Auto,Auto", 8, default, _pkgHdr, _refBtn, _inspBtn),
                Kit.RowGrid("*,Auto", 8, default, _sha, _cmtPrev),
                new ScrollViewer { MaxHeight = 380, Content = Kit.VStack(6, _filesPanel, _inspPanel) }, _sum, _rcp),
        };
        var mainGrid = Kit.RowGrid("298,112,*", 10, default, leftCard, _stageBtn, Kit.Card(Kit.RowGrid("190,*", 0, default, zoneCol, pkgCol), default));

        _pkgLbl = Kit.Text(null, _font, 12, Pal.ContextInkBrush); _cmtLbl = Kit.Text(null, _font, 12, Pal.ContextInkBrush);
        _pkgBox = Box("Transfer_PackageNameBox", 320, v => _vm.PackageNameRaw = v, "Package name");
        _cmtBox = Box("Transfer_CommentBox", 360, v => _vm.CommentRaw = v, "Comment (max 160)");
        _menuBtn = Out("Transfer_MenuBtn", "↶ Menu", () => _vm.NavigateBack(), new(18, 9), 15);
        _menuBtn.VerticalAlignment = VA.Bottom;
        var bottomBar = new Border
        {
            BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 1, 0, 0), Padding = new(0, 8, 0, 0), Margin = new(0, 10, 0, 0),
            Child = Kit.RowGrid("Auto,Auto,*,Auto", 14, default, Kit.VStack(3, _pkgLbl, _pkgBox), Kit.VStack(3, _cmtLbl, _cmtBox), new Border(), _menuBtn),
        };

        _frame.BodyHost.Content = new Border
        { Background = Pal.ExplorerCanvasBrush, Padding = new(16, 10, 16, 10), Child = Kit.FrameGrid(topBar, mainGrid, bottomBar) };

        _stageDet = Reg(new TextBlock { Name = "Transfer_StagingDetailText", FontFamily = _font, FontSize = 15, Foreground = Pal.BodyInkBrush, TextWrapping = TextWrapping.Wrap });
        _okBtn = Reg(IndustrialModalCard.CreateActionButton("Confirm", ActionButtonKind.Confirm, "Transfer_StageConfirmBtn", null,
            () => _ = _vm.Direction == "EXPORT" ? _vm.ExecuteExportAsync() : _vm.ExecuteImportAsync()));
        _canBtn = Reg(IndustrialModalCard.CreateActionButton("Cancel", ActionButtonKind.Cancel, "Transfer_StageCancelBtn", null, _vm.CancelStaging));
        _card = Kit.CreateFittedModal("Staging", false, _vm.CancelStaging, Pal.ViewportWidth, ExplorerTopBottomFrameView.BodyHeight,
            Kit.VStack(10, _stageDet, IndustrialModalCard.CreateButtonRow(_okBtn, _canBtn)));
        _modal = Reg(new Border { Name = "Transfer_StagingModal", Width = Pal.ViewportWidth, Height = ExplorerTopBottomFrameView.BodyHeight, IsVisible = false, Child = _card });
        Canvas.SetTop(_modal, ExplorerTopBottomFrameView.BarHeight);
        _frame.OverlayHost.Children.Add(_modal);
        Content = _frame;

        AttachedToVisualTree += (_, _) => { if (!_sub) { _vm.Shell.PropertyChanged += OnShellChanged; _sub = true; } Refresh(); };
        DetachedFromVisualTree += (_, _) => { if (_sub) { _vm.Shell.PropertyChanged -= OnShellChanged; _sub = false; } };
        Refresh();
    }

    public TransferViewModel ViewModel => _vm;
    private void OnShellChanged(object? sender, PropertyChangedEventArgs e) { if (Dispatcher.UIThread.CheckAccess()) Refresh(); else Dispatcher.UIThread.Post(Refresh); }

    public void Refresh()
    {
        _syncing = true;
        try
        {
            var l = _vm.Shell.Localizer; bool en = l.CurrentLanguage == "EN";
            _frame.RefreshStatusFooter(_vm.Shell);
            _frame.TopLeftText.Text = en ? "SIMULATION · GAP12 · SHA-256 FIXTURE" : "MÔ PHỎNG · GAP12 · SHA-256 TRÊN BYTES FIXTURE";
            _title.Text = l["tr.title"]; _menuBtn.Content = $"↶ {l["pb09.menu"]}"; _depCheck.Content = l["tr.dep_consent"];
            _expBtn.Content = $"↗ {l["tr.export"]}"; _impBtn.Content = $"↙ {l["tr.import"]}";
            _stageLbl.Text = $"→\n{l["tr.stage"]}"; _refBtn.Content = l["info.refresh"]; _inspBtn.Content = l["tr.inspect"];
            _leftHdr.Text = en ? "Data groups" : "Nhóm dữ liệu"; _zoneHdr.Text = en ? "TARGET ZONE" : "ĐÍCH GÓI";
            _pkgHdr.Text = en ? "Packages" : "Gói dữ liệu"; _pkgLbl.Text = en ? "New package name" : "Tên gói mới";
            _cmtLbl.Text = en ? "Comment · max 160 chars" : "Comment · tối đa 160 ký tự";

            StyleAct(_expBtn, _vm.Direction == "EXPORT", Pal.ConfirmButtonBackgroundBrush, Pal.ConfirmButtonInkBrush);
            StyleAct(_impBtn, _vm.Direction == "IMPORT", Pal.ConfirmButtonBackgroundBrush, Pal.ConfirmButtonInkBrush);
            StyleAct(_locBtn, _vm.SelectedZone == TransferZoneKind.Local, Pal.MenuRowTealBrush, Pal.WhiteBrush, true);
            StyleAct(_usbBtn, _vm.SelectedZone == TransferZoneKind.Usb, Pal.MenuRowTealBrush, Pal.WhiteBrush, true);
            StyleAct(_smbBtn, _vm.SelectedZone == TransferZoneKind.SmbLan2, Pal.MenuRowTealBrush, Pal.WhiteBrush, true);

            _zoneLbl.Text = $"{_vm.Direction} · {_vm.ZoneDisplayAlias} · {_vm.Phase}";
            _sha.Text = _vm.LastSha256Badge is { } h ? $"SHA256:{h}" : "SHA256:—";
            _cmtPrev.Text = _vm.InspectedComment is { Length: > 0 } ic ? $"[{ic}]" : string.Empty;
            _depCheck.IsChecked = _vm.IncludeDependenciesConsent;
            Kit.SyncBox(_pkgBox, _vm.PackageNameRaw); Kit.SyncBox(_cmtBox, _vm.CommentRaw);
            Kit.SyncBox(_dxfId, _vm.DxfToolIdRaw); Kit.SyncBox(_dxfName, _vm.DxfToolNameRaw);
            Kit.SyncBox(_dxfV, _vm.DxfVOpeningRaw); Kit.SyncBox(_dxfRad, _vm.DxfRadiusRaw); Kit.SyncBox(_dxfAng, _vm.DxfAngleRaw);
            _dxfKind.Content = _vm.DxfToolKind; _dxfV.IsVisible = _vm.DxfToolKind == "DIE";

            RebuildDynamicLists();
            foreach (var kv in _rBoxes) Kit.SyncBox(kv.Value, _vm.GetRenameRaw(kv.Key));
            _sum.Text = $"Files:{_vm.ZoneFiles.Count} Sel:{_vm.SelectedFileName ?? "—"} Items:{_vm.InspectedItems.Count}";
            _rcp.Text = string.Join(", ", _vm.LastReceipts.Select(r => $"{r.SourceKey} -> {r.LocalId ?? "—"} ({r.Action})"));

            var tk = _vm.StagedTicket;
            _card.Title = en ? "Confirm staged transfer" : "Xác nhận chuyển gói";
            _stageDet.Text = tk is null ? "" : $"{tk.Direction} {tk.Zone} '{tk.TargetName}' Consent:{tk.IncludeDepsConsent} [{string.Join(", ", tk.Keys)}]";
            bool comm = _vm.Phase == "COMMITTING";
            _okBtn.Content = l["kp.confirm"]; _canBtn.Content = l["kp.cancel"];
            _okBtn.IsEnabled = !comm; _canBtn.IsEnabled = !comm; _modal.IsVisible = _vm.IsStagingOrCommitting;
            _status.Text = _vm.LastErrorCode ?? string.Empty;
        }
        finally { _syncing = false; }
    }

    private void RebuildDynamicLists()
    {
        string sig = $"{_vm.Direction}|{string.Join(',', _vm.AvailableExportKeys)}|{string.Join(',', _vm.SelectedExportKeys)}|"
            + $"{string.Join(',', _vm.ZoneFiles.Select(f => f.FileName))}|{_vm.SelectedFileName}|"
            + $"{string.Join(',', _vm.InspectedItems.Select(i => $"{i.Key}:{_vm.SelectedImportKeys.Contains(i.Key)}:{_vm.GetAction(i.Key)}"))}";
        if (sig == _lastSig) return;
        _lastSig = sig;
        _expPanel.Children.Clear(); _filesPanel.Children.Clear(); _inspPanel.Children.Clear(); _rBoxes.Clear();
        _expPanel.IsVisible = _vm.Direction == "EXPORT";
        _filesPanel.IsVisible = _vm.Direction == "IMPORT"; _inspPanel.IsVisible = _vm.Direction == "IMPORT";

        var ns = _scope.RebuildScope();
        foreach (string k in _vm.AvailableExportKeys)
        {
            string key = k;
            var cb = Dyn(ns, new CheckBox { Name = $"Transfer_ExpCheck_{Kit.SafeId(key)}", Content = key, Foreground = Pal.BodyInkBrush, FontSize = 13, IsChecked = _vm.SelectedExportKeys.Contains(key) });
            cb.IsCheckedChanged += (_, _) => { if (!_syncing) _vm.ToggleExportKey(key); };
            _expPanel.Children.Add(cb);
        }
        foreach (var f in _vm.ZoneFiles)
        {
            string fn = f.FileName;
            var fb = Dyn(ns, Kit.OutlineBtn($"Transfer_FileBtn_{Kit.SafeId(fn)}", $"{fn} ({f.SizeBytes}B)", () => _vm.SelectZoneFile(fn), new(10, 5), 12));
            StyleAct(fb, fn == _vm.SelectedFileName, Pal.MenuRowTealBrush, Pal.WhiteBrush);
            fb.Margin = new(0, 0, 6, 6); _filesPanel.Children.Add(fb);
        }
        foreach (var it in _vm.InspectedItems)
        {
            string key = it.Key, sid = Kit.SafeId(key); int act = _vm.GetAction(key);
            var cb = Dyn(ns, new CheckBox
            { Name = $"Transfer_ImpCheck_{sid}", Content = $"{it.Key} ({it.Name} r{it.Revision})", Foreground = Pal.BodyInkBrush, FontSize = 12, IsChecked = _vm.SelectedImportKeys.Contains(key) });
            cb.IsCheckedChanged += (_, _) => { if (!_syncing) _vm.ToggleImportKey(key); };
            var rBox = Dyn(ns, Kit.Box($"Transfer_RenameBox_{sid}", 132, () => _syncing, v => _vm.SetRenameRaw(key, v), "New name"));
            rBox.Text = _vm.GetRenameRaw(key); rBox.IsEnabled = act == 2; _rBoxes[key] = rBox;
            Button DBtn(string n, string t, int a)
            {
                var b = Dyn(ns, Kit.OutlineBtn(n, t, () => _vm.SetConflictDecision(key, a), new(7, 3), 11));
                StyleAct(b, act == a, Pal.MenuRowTealBrush, Pal.WhiteBrush); return b;
            }
            _inspPanel.Children.Add(Kit.HStack(4, cb, DBtn($"Transfer_ActSkip_{sid}", "SKIP", 1),
                DBtn($"Transfer_ActRename_{sid}", "RENAME", 2), DBtn($"Transfer_ActOverwrite_{sid}", "OVERWRITE", 3), rBox));
        }
    }

    private TextBlock Hdr(double sz) => Kit.Text(null, _font, sz, Pal.BodyInkBrush, true);
    private TextBox Box(string name, double w, Action<string> set, string wm) => Reg(Kit.Box(name, w, () => _syncing, set, wm));
    private Button Out(string name, string text, Action tap, Thickness pad, double fs) => Reg(Kit.OutlineBtn(name, text, tap, pad, fs));
    private TextBlock Txt(string name, double sz, IBrush fg, bool bold = false, HA ha = HA.Left) => Reg(Kit.Text(name, _font, sz, fg, bold, ha));
    private Button ZoneBtn(string name, string lbl, TransferZoneKind z) { var b = Out(name, lbl, () => _vm.SelectZone(z), new(12, 10), 14); b.HorizontalAlignment = HA.Stretch; b.HorizontalContentAlignment = HA.Left; return b; }
    private static void StyleAct(Button b, bool on, IBrush bg, IBrush fg, bool bold = false)
    { b.Background = on ? bg : Kit.SoftBtnBg; b.Foreground = on ? fg : Pal.BodyInkBrush; if (bold) b.FontWeight = on ? FontWeight.SemiBold : FontWeight.Normal; }
    private static T Dyn<T>(INameScope ns, T c) where T : Control => DynamicScopeBinder.RegisterDynamic(ns, c);
    private T Reg<T>(T control) where T : Control => _scope.RegisterStatic(control);
}
