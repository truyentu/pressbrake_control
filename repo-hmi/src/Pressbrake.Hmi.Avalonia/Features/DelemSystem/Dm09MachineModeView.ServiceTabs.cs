using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemSystem;

public sealed partial class Dm09MachineModeView
{
    private Control BuildSmc606Tab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions($"*,{m.ActionSoftkeyWidth}"),
            Background = Pal.WorkspaceBg,
        };
        var left = new StackPanel { Spacing = 8, Margin = new(14, 10) };

        var kpis = new UniformGrid { Rows = 1, Columns = 4 };
        kpis.Children.Add(MakeKpiCard("Hardware Authorization", "FALSE (LOCKED)", Pal.StatusValidGreen, m));
        kpis.Children.Add(MakeKpiCard("Active Transport", "Virtual-PLC 60Hz", Pal.DelemDarkBlue, m));
        kpis.Children.Add(MakeKpiCard("Register Map CRC32", "16-Slot v1.3 OK", Pal.DelemDarkBlue, m));
        kpis.Children.Add(MakeKpiCard("Flight Recorder (.jsonl)", _vm.FlightRecorderActive ? "RECORDING" : "PAUSED", Pal.DelemBlue, m));
        left.Children.Add(kpis);

        string u = _vm.UnitLen;
        string[][] slotGroups =
        [
            ["S00..S01", "Y1 / Y2 Dual Servo Ram",
                $"{_vm.FormatLen(883.0, "F2")} / {_vm.FormatLen(883.0, "F2")} {u}",
                $"Sync Δ = {_vm.FormatLen(0.0, "F3")} {u} · 4MHz", "READY (Sim)"],
            ["S02..S03", "X1 / X2 Backgauge Depth",
                $"{_vm.FormatLen(84.20, "F2")} / {_vm.FormatLen(84.20, "F2")} {u}",
                $"SoftLimit [{_vm.FormatLen(5.0, "F0")}..{_vm.FormatLen(850.0, "F0")} {u}]", "IN_POSITION"],
            ["S04..S05", "R1 / R2 Finger Height",
                $"{_vm.FormatLen(10.0, "F2")} / {_vm.FormatLen(10.0, "F2")} {u}",
                $"SoftLimit [0..{_vm.FormatLen(220.0, "F0")} {u}]", "IN_POSITION"],
            ["S06..S07", "Z1 / Z2 Finger Lateral",
                $"{_vm.FormatLen(1875.0, "F0")} / {_vm.FormatLen(1970.0, "F0")} {u}",
                $"Min Gap >= {_vm.FormatLen(85.0, "F0")} {u}", "IN_POSITION"],
            ["S08", "CAN0 Active Crowning", $"{_vm.FormatLen(_vm.CrowningMm, "F2")} {u}", "Deflection Curve Linked", "COMPENSATED"],
            ["S09..S11", "Sheet Follower & Robot", "H0 (Idle)", "POU_04 Cam + POU_05 Handshake", "STANDBY"],
        ];
        const string smcCols = "0.8*,1.45*,1.35*,1.7*,1.0*";
        var rows = new StackPanel();
        rows.Children.Add(DelemV2Widgets.MakeProportionalHeader(
            smcCols, ["Slot Group", "Function / Axis", "Live Telemetry", "Safety Invariant", "PLC State"], m));
        foreach (var sg in slotGroups)
        {
            var rowGrid = DelemV2Widgets.MakeProportionalCells(smcCols, sg, Pal.TextPrimary, false, m, greenCol: 4);
            rows.Children.Add(new Border { BorderBrush = Pal.BorderRow, BorderThickness = new(0, 0, 0, 1), Child = rowGrid });
        }
        left.Children.Add(new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Child = rows });

        var sk = Dm08SettingsModeView.BuildSoftkeyCol(m,
            ("DelemV2_SmcRecBtn", _vm.FlightRecorderActive ? "Pause Recorder" : "Start Recorder", SoftkeyTone.Upgrade, _vm.ToggleFlightRecorder),
            ("DelemV2_SmcXmlBtn", isVi ? "Xuất PLCopen" : "export XML", SoftkeyTone.Secondary, () => { }),
            ("DelemV2_SmcGoMaintBtn", isVi ? "Nhật ký lỗi" : "event logs", SoftkeyTone.Secondary, () => _vm.SetSubTab("maintenance")));

        var sc = new ScrollViewer { Content = left };
        Grid.SetColumn(sc, 0);
        Grid.SetColumn(sk, 1);
        root.Children.Add(sc);
        root.Children.Add(sk);
        return root;
    }

    private Control BuildMaintenanceQuitTab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions($"*,{m.SidePreviewWidth},{m.ActionSoftkeyWidth}"),
            Background = Pal.WorkspaceBg,
        };
        var left = new StackPanel { Spacing = 8, Margin = new(14, 10) };

        var kpis = new UniformGrid { Rows = 1, Columns = 4 };
        kpis.Children.Add(MakeKpiCard("Running Hours", "124.7 h", Pal.DelemDarkBlue, m));
        kpis.Children.Add(MakeKpiCard("Pressbeam Strokes", "67,681", Pal.DelemDarkBlue, m));
        kpis.Children.Add(MakeKpiCard("Soak Errors", "0", Pal.StatusValidGreen, m));
        kpis.Children.Add(MakeKpiCard("System Snapshot", "sys_20261206.bak", Pal.DelemBlue, m));
        left.Children.Add(kpis);
        left.Children.Add(DelemV2Widgets.MakeGroupTitle(
            isVi ? "Nhật ký Dịch vụ & Sự kiện Vận hành (SERVICE-LOGS)" : "Controller Event & Service Logs", m));
        left.Children.Add(DelemV2Widgets.MakeSettingBar(
            "DelemV2_LogRow1", "2026-12-06 17:38 · CONFIG_3D", "Verified C-Frame TH=500.0 mm in 3D Sidecar", false, m, () => { }));
        left.Children.Add(DelemV2Widgets.MakeSettingBar(
            "DelemV2_LogRow2", "2026-12-06 17:18 · SAFETY_GATE", "Blocked Auto START due to Step 6 collision", false, m, () => { }));
        left.Children.Add(DelemV2Widgets.MakeSettingBar(
            "DelemV2_LogRow3", "2026-12-06 16:50 · BOOT_TWIN", "Lease acquired; hardware_authorized=false verified", false, m, () => { }));

        string quitDesc = "• Backup/Restore (C41): SHA-256 verified pre-image.\n" +
                          "• Safe HMI Quit (C45): Checks Machine=STOPPED & 0 dirty forms before releasing IPC lease.";
        var sideStack = new StackPanel
        {
            Spacing = 8,
            Children =
            {
                DelemV2Widgets.MakeGroupTitle(isVi ? "Sao lưu Hệ thống & Đóng HMI An toàn (QUIT)" : "System Backup & Safe HMI Quit", m),
                new TextBlock { Text = quitDesc, FontSize = m.SmallFontSize, Foreground = Pal.TextPrimary, TextWrapping = TextWrapping.Wrap, LineHeight = 18 },
            },
        };
        if (_vm.SafeQuitVerified)
        {
            sideStack.Children.Add(new Border
            {
                Name = "DelemV2_SafeQuitPassBanner",
                Background = Pal.OkBannerBg, BorderBrush = Pal.StatusValidGreen, BorderThickness = new(1), Padding = new(8),
                Child = new TextBlock
                {
                    Text = "✓ Pre-check PASS: Machine=STOPPED, DirtyForms=0, Lease Ready.",
                    FontSize = 11.5, FontWeight = FontWeight.Bold, Foreground = Pal.TextOkDark, TextWrapping = TextWrapping.Wrap,
                },
            });
        }
        var side = new Border
        {
            Background = Pal.PanelSideBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(1, 0, 0, 0),
            Padding = new(10), Child = sideStack,
        };

        var sk = Dm08SettingsModeView.BuildSoftkeyCol(m,
            ("DelemV2_MaintBakBtn", isVi ? "Sao lưu Hệ thống" : "backup system", SoftkeyTone.Primary, () => { }),
            ("DelemV2_MaintRestBtn", isVi ? "Khôi phục" : "restore system", SoftkeyTone.Secondary, () => { }),
            ("DelemV2_SafeQuitBtn", isVi ? "Thoát HMI An toàn" : "Safe Quit HMI", SoftkeyTone.Danger, () => _ = _vm.ExecuteSafeQuitAsync()));

        var sc = new ScrollViewer { Content = left };
        Grid.SetColumn(sc, 0);
        Grid.SetColumn(side, 1);
        Grid.SetColumn(sk, 2);
        root.Children.Add(sc);
        root.Children.Add(side);
        root.Children.Add(sk);
        return root;
    }

    private static Border MakeKpiCard(string lbl, string val, IBrush valFg, DelemViewportMetrics m) =>
        new()
        {
            Margin = new(3, 0), Padding = new(10, 8), Background = Pal.SettingBarBg,
            BorderBrush = Pal.DelemBlue, BorderThickness = new(3, 1, 1, 1), CornerRadius = new(3),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = lbl, FontSize = 11, Foreground = Pal.TextSecondary, TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = val, FontSize = m.TargetWidth <= 1366 ? 14.5 : 17, FontWeight = FontWeight.ExtraBold, Foreground = valFg },
                },
            },
        };
}
