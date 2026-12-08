using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.Shell.Chrome;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Kit = Pressbrake.Hmi.Avalonia.Features.Service.ServiceUiKit;

namespace Pressbrake.Hmi.Avalonia.Features.MachineSettings;

internal sealed class MachineSettingsEditorView
{
    private static readonly (string Vi, string En)[] DriveTabs =
    [
        ("1. Khung & Trục", "1. Frame & Axes"),
        ("2. Chuỗi Truyền Động", "2. Drivetrain"),
        ("3. Phản Hồi & I/O", "3. Feedback & I/O"),
        ("4. Kênh Lực & Phanh", "4. Force Bus & Brake"),
        ("5. 3D & Mô phỏng", "5. 3D & Simulation"),
    ];
    private static readonly (string Vi, string En)[] CalibTabs =
    [
        ("1. Gốc & Bù Đàn Hồi", "1. Datum & Deflection"),
        ("2. Tốc Độ & Xả Nén", "2. Speeds & Decomp"),
        ("3. Lực, Nhiệt I²t & Crown", "3. Force, I²t & Crown"),
        ("4. Đồng Bộ Y1–Y2 & Lube", "4. Gantry Sync & Lube"),
    ];

    private readonly MachineSettingsViewModel _vm;
    private readonly Func<Control, Control> _reg;
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly Button[] _driveTabBtns = new Button[5];
    private readonly Button[] _calibTabBtns = new Button[4];
    private readonly StackPanel _driveTabBar, _calibTabBar;
    private readonly Border _freqBanner, _isoBanner, _diffModal;
    private readonly IndustrialModalCard _modalCard;
    private readonly TextBlock _freqBannerTb, _isoBannerTb, _sideHdr, _leadKeyTb, _vmaxKeyTb, _tonKeyTb;
    private readonly TextBlock _ratTb, _leadTb, _plcTb, _vmaxTb, _freqTb, _tonTb, _syncTb, _footHint, _diffTb;
    private readonly MachineSettingsDriveTabsView _driveView;
    private readonly MachineSettingsCalibTabsView _calibView;
    private readonly MachineSettingsSimTabView _simTabView;
    private readonly Button _previewBtn, _discardBtn, _verifyPlcBtn, _backOverviewBtn, _applyBtn, _cancelDiffBtn;

    public MachineSettingsEditorView(MachineSettingsViewModel vm, Func<Control, Control> reg, Canvas overlayHost)
    {
        _vm = vm; _reg = reg;
        _driveTabBar = Kit.HStack(6);
        _calibTabBar = Kit.HStack(6);
        for (int i = 0; i < DriveTabs.Length; i++)
        {
            int idx = i;
            _driveTabBtns[i] = (Button)_reg(Kit.OutlineBtn($"Ms_DriveTab_{idx}", DriveTabs[i].Vi, () => _vm.SetDriveTab(idx), new(10, 6), 12));
            _driveTabBar.Children.Add(_driveTabBtns[i]);
        }
        for (int i = 0; i < CalibTabs.Length; i++)
        {
            int idx = i;
            _calibTabBtns[i] = (Button)_reg(Kit.OutlineBtn($"Ms_CalibTab_{idx}", CalibTabs[i].Vi, () => _vm.SetCalibTab(idx), new(12, 6), 13));
            _calibTabBar.Children.Add(_calibTabBtns[i]);
        }

        _freqBanner = ErrBanner("Ms_PulseFreqBanner", out _freqBannerTb);
        _isoBanner = ErrBanner("Ms_Iso12622Banner", out _isoBannerTb);

        _driveView = new MachineSettingsDriveTabsView(_vm, _reg);
        _calibView = new MachineSettingsCalibTabsView(_vm, _reg);
        _simTabView = new MachineSettingsSimTabView(_vm, _reg) { IsVisible = false };
        var leftCard = Kit.Card(new ScrollViewer { Content = new Grid { Children = { _driveView, _calibView, _simTabView } } }, new(4), Pal.ServiceCardBrush);

        _sideHdr = RegTb("Ms_SidebarHeaderText", 15, Pal.BodyInkBrush, true);
        _ratTb = RegTb("Ms_Derived_RatioText", 13, Pal.BodyInkBrush, true);
        _leadTb = RegTb("Ms_Derived_LeadText", 13, Pal.BodyInkBrush, true);
        _plcTb = RegTb("Ms_Derived_PlcRatioText", 13, Pal.SkyPrimaryBtnTealBrush, true);
        _vmaxTb = RegTb("Ms_Derived_MaxSpeedText", 13, Pal.BodyInkBrush, true);
        _freqTb = RegTb("Ms_Derived_FreqText", 13, Pal.ReceiptInkBrush, true);
        _tonTb = RegTb("Ms_Derived_PeakTonText", 13, Pal.BodyInkBrush, true);
        _syncTb = RegTb("Ms_SyncStatusText", 12, Pal.ClockInkBrush);
        _syncTb.TextWrapping = TextWrapping.Wrap;

        var sideCard = Kit.Card(Kit.VStack(5,
            _sideHdr,
            CalcRow("i_total (Gear×Belt)", _ratTb, out _),
            CalcRow("Bước hiệu dụng", _leadTb, out _leadKeyTb),
            CalcRow("SMC606 Nume/Denom", _plcTb, out _),
            CalcRow("V_max", _vmaxTb, out _vmaxKeyTb),
            CalcRow("F_pulse @ Approach", _freqTb, out _),
            CalcRow("Đỉnh 1 vitme / Tổng", _tonTb, out _tonKeyTb),
            new Border { BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 1, 0, 0), Padding = new(0, 6, 0, 0), Child = _syncTb }),
            new(12, 10), Pal.ExplorerPaneBgBrush);

        var midGrid = Kit.RowGrid("*,320", 12, new(0, 6, 0, 6), leftCard, sideCard);

        _footHint = Kit.Text(null, _font, 12, Pal.ContextInkBrush);
        _previewBtn = (Button)_reg(Kit.SolidBtn("Ms_PreviewDiffBtn", "", Kit.GreenDryRunBrush, Pal.WhiteBrush, () => _ = _vm.PreviewDiffAsync(), new(14, 7), 13));
        _discardBtn = (Button)_reg(Kit.OutlineBtn("Ms_DiscardBtn", "", _vm.DiscardActiveSectionDraft, new(12, 7), 13));
        _verifyPlcBtn = (Button)_reg(Kit.OutlineBtn("Ms_VerifyPlcBtn", "", () => _ = _vm.VerifyPlcAsync(), new(12, 7), 13));
        _backOverviewBtn = (Button)_reg(Kit.OutlineBtn("Ms_BackOverviewBtn", "", _vm.BackToOverview, new(12, 7), 13));
        var botBar = new Border
        {
            BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 1, 0, 0), Padding = new(0, 8, 0, 0),
            Child = Kit.RowGrid("*,Auto,Auto,Auto,Auto", 8, default, _footHint, _previewBtn, _discardBtn, _verifyPlcBtn, _backOverviewBtn),
        };

        var topStack = Kit.VStack(4, _driveTabBar, _calibTabBar, _freqBanner, _isoBanner);
        HostBorder = (Border)_reg(new Border { Name = "Ms_EditorHost", Child = Kit.FrameGrid(topStack, midGrid, botBar) });

        _diffTb = (TextBlock)_reg(new TextBlock
        { Name = "Ms_DiffSummaryText", FontFamily = _font, FontSize = 13, Foreground = Pal.BodyInkBrush, TextWrapping = TextWrapping.Wrap });
        _applyBtn = (Button)_reg(Kit.SolidBtn("Ms_ApplyConfirmBtn", "", Kit.GreenDryRunBrush, Pal.WhiteBrush, () => _ = _vm.ApplyAsync(), new(16, 9), 14));
        _cancelDiffBtn = (Button)_reg(Kit.OutlineBtn("Ms_CancelDiffBtn", "", _vm.CancelDiffPreview, new(14, 9), 14));
        var modalBody = Kit.VStack(10, new ScrollViewer { MaxHeight = 360, Content = _diffTb }, Kit.HStack(10, _applyBtn, _cancelDiffBtn));
        _modalCard = Kit.CreateFittedModal("Đối chiếu Thay đổi Trước Khi Nạp (2-Phase Commit)", true, _vm.CancelDiffPreview,
            ServiceSlimChromeView.BodyWidth, ServiceSlimChromeView.BodyHeight, modalBody);
        _diffModal = (Border)_reg(new Border
        {
            Name = "Ms_DiffModal", Width = ServiceSlimChromeView.BodyWidth, Height = ServiceSlimChromeView.BodyHeight,
            IsVisible = false, Child = _modalCard,
        });
        Canvas.SetLeft(_diffModal, Pal.ServiceSlimRailWidth);
        Canvas.SetTop(_diffModal, ServiceSlimChromeView.BarHeight);
        overlayHost.Children.Add(_diffModal);
    }

    public Border HostBorder { get; }

    public void Refresh(bool en, bool busy)
    {
        bool active = _vm.IsEditorActive, isDrive = _vm.IsDriveSection;
        HostBorder.IsVisible = active;
        _diffModal.IsVisible = active && _vm.IsDiffPreviewOpen && _vm.ActivePreview is not null;
        if (!active) return;

        _driveTabBar.IsVisible = isDrive;
        _driveView.IsVisible = isDrive && _vm.DriveSubTab < 4;
        _simTabView.IsVisible = isDrive && _vm.DriveSubTab == 4;
        _calibTabBar.IsVisible = _calibView.IsVisible = !isDrive;
        for (int i = 0; i < DriveTabs.Length; i++)
            StyleTab(_driveTabBtns[i], en ? DriveTabs[i].En : DriveTabs[i].Vi, _vm.DriveSubTab == i);
        for (int i = 0; i < CalibTabs.Length; i++)
            StyleTab(_calibTabBtns[i], en ? CalibTabs[i].En : CalibTabs[i].Vi, _vm.CalibSubTab == i);
        _driveView.Refresh(en);
        _simTabView.Refresh(en, busy);
        _calibView.Refresh(en);

        _freqBanner.IsVisible = _vm.HasPulseFreqError;
        _freqBannerTb.Text = en
            ? "HARDWARE LIMIT: Peak pulse frequency exceeds 1.80 MHz safe limit of SMC606-IEC!"
            : "GIỚI HẠN PHẦN CỨNG: Tần số xung đỉnh vượt ngưỡng an toàn 1.80 MHz của SMC606-IEC!";
        _isoBanner.IsVisible = _vm.HasIso12622Warning;
        _isoBannerTb.Text = en
            ? "ISO 12622 SAFETY GATE: Working speed must be <= 10.0 mm/s without AOPD Laser Guard!"
            : "CỔNG AN TOÀN ISO 12622: Chưa lắp Laser AOPD nên tốc độ chấn bắt buộc <= 10.0 mm/s!";

        var k = _vm.CurrentDerivedAxis;
        var y1k = _vm.State.ComputeLiveDerived("Y1");
        var dRef = _vm.IsCalibSection ? _vm.StoredDrive : _vm.DraftDrive;
        int nScrews = dRef.RamTopology == RamTopologyKind.DualScrewY1Y2 ? 2 : 1;
        _sideHdr.Text = en ? $"Auto-Derived Check ({k.AxisId})" : $"Kiểm chứng Tự động ({k.AxisId})";
        _leadKeyTb.Text = en ? "Effective Lead" : "Bước hiệu dụng";
        _vmaxKeyTb.Text = $"V_max @ {dRef.ServoMaxRpm} rpm";
        _tonKeyTb.Text = en ? "Peak Tonnage" : "Đỉnh 1 vitme / Tổng";
        _ratTb.Text = string.Format(CultureInfo.InvariantCulture, "{0:F4} : 1", k.TotalReductionRatio);
        _leadTb.Text = string.Format(CultureInfo.InvariantCulture, "{0:F4} mm/rev", k.EffectiveLeadMmPerRev);
        _plcTb.Text = string.Format(CultureInfo.InvariantCulture, "{0} / {1}", k.PlcRatioNumerator, k.PlcRatioDenominator);
        _vmaxTb.Text = string.Format(CultureInfo.InvariantCulture, "{0:F1} mm/s", k.MaxSpeedAtMaxRpmMmS);
        _freqTb.Text = string.Format(CultureInfo.InvariantCulture, "{0:F1} kHz ({1:F1} p/mm)", k.PeakPulseFreqAtApproachHz / 1000.0, k.PulsesPerMm);
        _tonTb.Text = string.Format(CultureInfo.InvariantCulture, "{0:F1} T (Σ {1:F1} T)", y1k.SingleScrewPeakTonnageTon, y1k.SingleScrewPeakTonnageTon * nScrews);
        string crcHex = _vm.PlcVerifiedCrc32 is { } vc ? $"0x{vc:X8}" : "UNVERIFIED";
        _syncTb.Text = $"Stage: {_vm.SyncStage} | StoredCRC: 0x{_vm.StoredCrc32:X8} | PLC: {crcHex} | Rehome: {_vm.RehomeNeeded}";

        _footHint.Text = _vm.IsDirty
            ? (en ? "Unsaved Machine Settings draft — Preview Diff before commit."
                  : "Có thay đổi nháp chưa lưu — Bấm Xem thay đổi trước khi nạp.")
            : (en ? $"Rev D{_vm.StoredDrive.Revision}/C{_vm.StoredCalib.Revision} synchronized."
                  : $"Đang đồng bộ Rev D{_vm.StoredDrive.Revision}/C{_vm.StoredCalib.Revision}.");
        _previewBtn.Content = en ? "Preview Diff & Save" : "Xem thay đổi & Lưu";
        _discardBtn.Content = en ? "Discard Draft" : "Hủy bản nháp";
        _verifyPlcBtn.Content = en ? "Verify PLC" : "Đối chiếu PLC";
        _backOverviewBtn.Content = en ? "Overview" : "Danh mục";
        _modalCard.Title = en ? "Review Configuration Diff (2-Phase Commit)" : "Đối chiếu Thay đổi Trước Khi Nạp (2-Phase Commit)";
        _applyBtn.Content = en ? "Confirm Save & Sync PLC" : "Xác nhận Ghi & Đồng bộ PLC";
        _cancelDiffBtn.Content = en ? "Keep Editing" : "Quay lại sửa";
        _previewBtn.IsEnabled = _verifyPlcBtn.IsEnabled = _applyBtn.IsEnabled = !busy;
        _discardBtn.IsEnabled = _backOverviewBtn.IsEnabled = !_vm.IsCommitting;

        if (_vm.ActivePreview is { } pv)
        {
            var lines = pv.Diffs.Take(10).Select(d => $"• {d.FieldPath}: {d.BeforeValue} -> {d.AfterValue} [{d.Impact}]");
            var y0 = pv.DerivedAxes[0];
            _diffTb.Text = $"{pv.SectionKind} r{pv.ExpectedRevision} -> r{pv.ExpectedRevision + 1} | Impact: {pv.OverallImpact}" +
                $" | Y1 PLC Ratio: {y0.PlcRatioNumerator}/{y0.PlcRatioDenominator}\n" + string.Join("\n", lines);
        }
    }

    private Border ErrBanner(string name, out TextBlock tb)
    {
        tb = new TextBlock
        { FontFamily = _font, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = Pal.ErrorInkBrush, TextWrapping = TextWrapping.Wrap };
        return (Border)_reg(new Border
        {
            Name = name, Background = Pal.ErrorBackgroundBrush, BorderBrush = Pal.ErrorBorderBrush,
            BorderThickness = new(4, 1, 1, 1), Padding = new(10, 6), Margin = new(0, 2, 0, 2), Child = tb,
        });
    }

    private Border CalcRow(string label, TextBlock valTb, out TextBlock keyTb)
    {
        keyTb = Kit.Text(null, _font, 12, Pal.ContextInkBrush); keyTb.Text = label;
        return new()
        { BorderBrush = Pal.TableDividerBorderBrush, BorderThickness = new(0, 0, 0, 1), Padding = new(0, 4), Child = Kit.RowGrid("*,Auto", 6, default, keyTb, valTb) };
    }

    private TextBlock RegTb(string name, double fs, IBrush fg, bool bold = false) =>
        (TextBlock)_reg(Kit.Text(name, _font, fs, fg, bold));

    private static void StyleTab(Button b, string text, bool sel)
    {
        b.Content = text;
        b.Background = sel ? Pal.MenuRowTealBrush : Kit.SoftBtnBg;
        b.Foreground = sel ? Pal.WhiteBrush : Pal.BodyInkBrush;
    }
}
