using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Features.DelemCad;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemProduction;

/// <summary>
/// <c>DM06-AUTO</c> (<c>B01</c>): Authentic Delem DA-69S 3-Zone Widescreen / DA-69T 2-Band Compact Stack
/// Auto execution mode with Y/X/# Readout, 6-Tile Graphical Quick-Correction Strip, CAS Flywheel Hint
/// (<c>UP-06</c>), Collision START Interlock, and SMC606 16-Slot Diagnostics (<c>UP-05</c>).
/// </summary>
public sealed class Dm06AutoModeView : UserControl
{
    private static readonly (string Key, string LabelKey, string IconKey)[] SubTabs =
    [
        ("main", "sub.main", "tab_main"),
        ("all_bends", "sub.all_bends", "tab_all_bends"),
        ("graphical", "sub.graphical", "tab_graphical"),
        ("manual_pos", "sub.manual_pos", "tab_manual_pos"),
        ("corrections", "sub.corrections", "tab_corrections"),
        ("diagnostics", "sub.diagnostics", "tab_diagnostics"),
    ];

    private readonly DelemShellViewModel _vm;
    private readonly DelemRight3DAndToolDock _dock;

    public Dm06AutoModeView(DelemShellViewModel vm, DelemRight3DAndToolDock dock)
    {
        _vm = vm;
        _dock = dock;
        Name = "DelemV2_Dm06AutoView";
    }

    public void Refresh()
    {
        var m = _vm.Metrics;
        var loc = _vm.Localizer;
        var b = _vm.CurrentBend;

        var subnav = DelemProductionTablesHelper.BuildSubnavRail(_vm, _vm.AutoSubTab, SubTabs);
        Control inner = _vm.AutoSubTab switch
        {
            "all_bends" => DelemProductionTablesHelper.BuildAllBendsTable(_vm),
            "corrections" => DelemProductionTablesHelper.BuildCorrectionsTable(_vm),
            "diagnostics" => DelemProductionTablesHelper.BuildDiagnostics16SlotTable(_vm),
            "graphical" => _vm.FoilSim.HasImportedRealStep && _vm.FoilSim.LatestFrame is { } ff
                ? Dm02FlatAnd3DCanvasRenderer.RenderFoilFrame2DProjection(ff, _vm.GhostUpperTool, _vm.ToolingFocus, 640, 380)
                : DelemRight3DAndToolDock.BuildVector3DStage(b, _vm.GhostUpperTool, _vm.ToolingFocus),
            "manual_pos" => Dm07ManualModeView.BuildJogWorkspace(_vm),
            _ => BuildAutoMainCenter(m, loc, b),
        };

        var center = new Border
        {
            Padding = m.IsCompactStack ? new Thickness(10, 4) : new Thickness(14, 8),
            Child = inner,
        };
        Content = DelemProductionTablesHelper.WrapMainWithDock(m, subnav, center, _dock);
    }

    private Control BuildAutoMainCenter(DelemViewportMetrics m, DelemV2Localizer loc, DelemBendRow b)
    {
        var stack = new StackPanel { Spacing = m.IsCompactStack ? 3 : 6 };

        if (b.HasCollision)
        {
            string bannerTxt = _vm.FoilSim.HasImportedRealStep && _vm.FoilSim.ActiveDiagnostic is { HasCollision: true } ad
                ? $"⚠ {ad.DiagnosticMessage} — START INTERLOCKED!"
                : (_vm.FoilSim.HasImportedRealStep
                    ? (loc.IsVi ? $"⚠ CẢNH BÁO VA CHẠM BƯỚC {b.Step}: Đã khóa nút START — kiểm tra DM04!" : $"⚠ COLLISION STEP {b.Step}: START interlocked — inspect DM04!")
                    : loc["auto.colBanner"]);
            stack.Children.Add(new Border
            {
                Name = "DelemV2_AutoCollisionBanner",
                Background = Pal.CollisionRowBg, BorderBrush = Pal.BorderCollision, BorderThickness = new(1),
                CornerRadius = new(3), Padding = new(8, 4),
                Child = new TextBlock
                {
                    Text = bannerTxt, FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold,
                    Foreground = Pal.TextCollisionDark, TextTrimming = TextTrimming.CharacterEllipsis,
                },
            });
        }

        if (Dm05PhysicsPanelHelper.BuildInterlockBanner(_vm, m, loc) is { } physBanner)
            stack.Children.Add(physBanner);

        // 1. Big Y / # / X Readout Banner
        var readout = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto"), Margin = new(0, 0, 0, 2) };
        var yItem = MakeReadoutItem("Y =", _vm.FormatLen(b.YMm, "F2"), refLocked: true, m);
        var counterTb = new TextBlock
        {
            Text = $"#{_vm.StockCount}", FontSize = m.ReadoutFontSize * 0.62, FontWeight = FontWeight.Bold,
            Foreground = Pal.Brush(0x3B, 0x59, 0x78), VerticalAlignment = VerticalAlignment.Center, Margin = new(18, 0),
        };
        var xItem = MakeReadoutItem("X =", _vm.FormatLen(b.X1Mm, "F2"), refLocked: false, m);
        var stTb = new TextBlock
        {
            Text = $"Station {b.Station}", FontSize = m.BaseFontSize, Foreground = Pal.TextSecondary, VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(yItem, 0); Grid.SetColumn(counterTb, 1); Grid.SetColumn(xItem, 2); Grid.SetColumn(stTb, 3);
        readout.Children.Add(yItem); readout.Children.Add(counterTb); readout.Children.Add(xItem); readout.Children.Add(stTb);
        stack.Children.Add(new Border { BorderBrush = Pal.BorderRow, BorderThickness = new(0, 0, 0, 1), Padding = new(4, 2, 4, 4), Child = readout });
        stack.Children.Add(Dm05PhysicsPanelHelper.BuildSixPhaseStrip(_vm, m, loc));

        // 2. 6-Tile Graphical Quick-Correction Strip
        var tiles = new UniformGrid { Rows = 1, Columns = 6 };
        tiles.Children.Add(MakeQuickTile("DelemV2_TileCorrA1", "diag_alpha", "α1 ±", $"{b.CorrA1Deg:F2}°", m,
            () => _vm.OpenKeypad("corrA1", "Corr. α1 (°)", b.CorrA1Deg, v => b.CorrA1Deg = v)));
        tiles.Children.Add(MakeQuickTile("DelemV2_TileCorrA2", "diag_alpha", "α2 ±", $"{b.CorrA2Deg:F2}°", m,
            () => _vm.OpenKeypad("corrA2", "Corr. α2 (°)", b.CorrA2Deg, v => b.CorrA2Deg = v)));
        tiles.Children.Add(MakeQuickTile("DelemV2_TileCorrX", "diag_x", "X ±", $"{_vm.FormatLen(b.CorrXMm, "F2")}{_vm.UnitLen}", m,
            () => _vm.OpenLengthKeypad("corrX", "Corr. X", b.CorrXMm, v => b.CorrXMm = Math.Round(v, 3))));
        tiles.Children.Add(MakeQuickTile("DelemV2_TileCrown", "diag_crown", "DF ±", $"{_vm.FormatLen(_vm.CrowningMm, "F2")}{_vm.UnitLen}", m,
            () => _vm.OpenLengthKeypad("crown", "Deflect", _vm.CrowningMm, _vm.SetCrowningMm)));
        tiles.Children.Add(MakeQuickTile("DelemV2_TileLen", "diag_len", "(x)", $"{_vm.FormatLen(b.LenMm, "F0")}{_vm.UnitLen}", m, null));
        tiles.Children.Add(MakeQuickTile("DelemV2_TileStock", "diag_count", "#/#", _vm.StockCount.ToString(), m,
            () => _vm.OpenKeypad("stock", "Stock #", _vm.StockCount, v => _vm.SetStockCount((int)Math.Round(v)))));

        stack.Children.Add(new Border
        {
            Background = Pal.SummaryCardBg, BorderBrush = Pal.Brush(0xDF, 0xDD, 0xD4), BorderThickness = new(1),
            CornerRadius = new(3), Padding = new(6, m.IsCompactStack ? 3 : 6), Child = tiles,
        });

        // 3. Two-Column Parameter & Correction Form
        var cols = new Grid { ColumnDefinitions = new ColumnDefinitions("*,16,*") };
        var colL = new StackPanel();
        colL.Children.Add(DelemV2Widgets.MakeGroupTitle(loc["auto.toolsHdr"], m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.punch"], string.IsNullOrWhiteSpace(b.PunchLabel) ? "Delem 05 H170-A28-R10" : b.PunchLabel!, "", false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.die"], string.IsNullOrWhiteSpace(b.DieLabel) ? "Delem 04 H120-A30-V124" : b.DieLabel!, "", false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeGroupTitle(loc["auto.bendHdr"], m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.method"], loc["auto.airBend"], "", false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.bendLen"], _vm.FormatLen(b.LenMm), _vm.UnitLen, false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.effLen"], _vm.FormatLen(b.LenMm), _vm.UnitLen, false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.prodPos"], _vm.FormatLen(b.PosMm), _vm.UnitLen, false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.prefR"], _vm.FormatLen(0.10, "F2"), _vm.UnitLen, false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_RowAngle", loc["auto.angle"], $"{b.AngleDeg:F2}", "°", true,
            _vm.IsKeypadOpen && _vm.KeypadFieldKey == "angle", m,
            () => _vm.OpenKeypad("angle", "Angle (°)", b.AngleDeg, v => _vm.UpdateStepGeometry(newAngleDeg: v))));
        string autoForceVal = _vm.CurrentStepPhysics is { } csp
            ? $"{_vm.FormatForce(csp.ForceBdcKn)} / {_vm.FormatForce(csp.ForcePeakStrokeKn)}"
            : _vm.FormatForce(b.ForceKn);
        colL.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_AutoRowForce", loc["auto.force"], autoForceVal, _vm.UnitForce, false, false, m));

        var colR = new StackPanel();
        colR.Children.Add(DelemV2Widgets.MakeGroupTitle(loc["auto.corrHdr"], m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_RowCorrA1", "Corr. α1", $"{b.CorrA1Deg:F2}", "°", true,
            _vm.IsKeypadOpen && _vm.KeypadFieldKey == "corrA1", m,
            () => _vm.OpenKeypad("corrA1", "Corr. α1 (°)", b.CorrA1Deg, v => b.CorrA1Deg = v)));
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_RowCorrA2", "Corr. α2", $"{b.CorrA2Deg:F2}", "°", true,
            _vm.IsKeypadOpen && _vm.KeypadFieldKey == "corrA2", m,
            () => _vm.OpenKeypad("corrA2", "Corr. α2 (°)", b.CorrA2Deg, v => b.CorrA2Deg = v)));
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_RowCorrX1", "Corr. X1-axis", _vm.FormatLen(b.CorrXMm, "F2"), _vm.UnitLen, true,
            _vm.IsKeypadOpen && _vm.KeypadFieldKey == "corrX", m,
            () => _vm.OpenLengthKeypad("corrX", "Corr. X1", b.CorrXMm, v => b.CorrXMm = Math.Round(v, 3))));
        colR.Children.Add(DelemV2Widgets.MakeParamRow(null, "Corr. X2-axis", _vm.FormatLen(b.CorrXMm, "F2"), _vm.UnitLen, false, false, m));
        colR.Children.Add(DelemProductionTablesHelper.BuildCasHintBanner(_vm, m, loc));
        colR.Children.Add(DelemV2Widgets.MakeGroupTitle(loc["auto.genCorrHdr"], m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow(null, "G-corr. thickness", _vm.FormatLen(_vm.GeneralThickCorrMm, "F2"), _vm.UnitLen, false, false, m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow(null, "G-corr. α", "0.00", "°", false, false, m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow(null, "G-corr. X", _vm.FormatLen(0.0, "F2"), _vm.UnitLen, false, false, m));

        Grid.SetColumn(colL, 0); Grid.SetColumn(colR, 2);
        cols.Children.Add(colL); cols.Children.Add(colR);
        stack.Children.Add(cols);
        return new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Padding = new(0, 0, 6, 0), Content = stack };
    }

    internal static StackPanel MakeReadoutItem(string axis, string val, bool refLocked, DelemViewportMetrics m) =>
        new()
        {
            Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = axis, FontSize = m.ReadoutFontSize * 0.72, FontWeight = FontWeight.SemiBold, Foreground = Pal.DelemBlue,
                    VerticalAlignment = VerticalAlignment.Center },
                new Border
                {
                    Background = refLocked ? Pal.DelemBlue : Pal.ReadoutBoxBg,
                    BorderBrush = refLocked ? Pal.DelemDarkBlue : Pal.Brush(0xC6, 0xDC, 0xF0),
                    BorderThickness = new(1), CornerRadius = new(3), Padding = new(10, 1),
                    Child = new TextBlock
                    {
                        Text = val, FontSize = m.ReadoutFontSize, FontWeight = FontWeight.Bold,
                        Foreground = refLocked ? Pal.TextWhite : Pal.DelemDarkBlue,
                    },
                },
            },
        };

    internal static Button MakeQuickTile(string name, string icon, string lbl, string val, DelemViewportMetrics m, Action? onClick)
    {
        var btn = new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton,
            MinHeight = m.IsCompactStack ? 40 : m.MinTouchPx, Margin = new(2, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = Pal.WorkspaceBg, BorderBrush = Pal.Brush(0xDC, 0xD9, 0xCF), BorderThickness = new(1),
            CornerRadius = new(2), Padding = new(4, 2),
            Content = new StackPanel
            {
                Spacing = 1, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    DelemV2Icons.Create(icon, m.IsCompactStack ? 16 : 20, Pal.DelemBlue),
                    new TextBlock { Text = lbl, FontSize = 10, Foreground = Pal.TextSecondary, HorizontalAlignment = HorizontalAlignment.Center },
                    new TextBlock { Text = val, FontSize = m.BaseFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary,
                        HorizontalAlignment = HorizontalAlignment.Center },
                },
            },
        };
        if (onClick is not null) btn.Click += (_, _) => onClick();
        return btn;
    }
}
