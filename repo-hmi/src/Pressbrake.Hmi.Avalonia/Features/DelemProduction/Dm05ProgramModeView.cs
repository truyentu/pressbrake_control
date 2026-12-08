using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.Features.DelemToolAndSeq;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemProduction;

/// <summary>
/// <c>DM05-PROGRAM</c> (<c>B01</c>): DA-60S Numerical Program Editor with 6-Diagram Step Header,
/// Two-Column Parameter Form, Contextual Angled Softkey Column (<c>shift product</c>, <c>shift gauge</c>,
/// <c>notes</c>, <c>add bend</c>), and Live 3D + 2D Tool Dock.
/// </summary>
public sealed class Dm05ProgramModeView : UserControl
{
    private static readonly (string Key, string LabelKey, string IconKey)[] SubTabs =
    [
        ("properties", "sub.properties", "products"),
        ("bend_params", "sub.bend_params", "tab_main"),
        ("all_bends", "sub.all_bends", "tab_all_bends"),
    ];

    private readonly DelemShellViewModel _vm;
    private readonly DelemRight3DAndToolDock _dock;

    public Dm05ProgramModeView(DelemShellViewModel vm, DelemRight3DAndToolDock dock)
    {
        _vm = vm;
        _dock = dock;
        Name = "DelemV2_Dm05ProgramView";
    }

    public void Refresh()
    {
        var m = _vm.Metrics;
        var loc = _vm.Localizer;
        var b = _vm.CurrentBend;

        var subnav = DelemProductionTablesHelper.BuildSubnavRail(_vm, _vm.ProgramSubTab, SubTabs);
        Control inner = _vm.ProgramSubTab == "all_bends"
            ? DelemProductionTablesHelper.BuildAllBendsTable(_vm)
            : BuildProgramEditor(m, loc, b);

        var center = new Border
        {
            Padding = m.IsCompactStack ? new Thickness(10, 4) : new Thickness(14, 8),
            Child = inner,
        };

        var softkeys = BuildProgramSoftkeys(m, loc);
        var main = DelemProductionTablesHelper.WrapMainWithDock(m, subnav, center, _dock, softkeys);
        Content = _vm.ActiveModal == "tool_picker" ? new Grid { Children = { main, DmToolPickerModalView.Build(_vm) } } : main;
    }

    private Control BuildProgramEditor(DelemViewportMetrics m, DelemV2Localizer loc, DelemBendRow b)
    {
        var stack = new StackPanel { Spacing = m.IsCompactStack ? 4 : 8 };
        if (Dm05PhysicsPanelHelper.BuildInterlockBanner(_vm, m, loc) is { } interlockBanner)
            stack.Children.Add(interlockBanner);

        var tiles = new UniformGrid { Rows = 1, Columns = 6 };
        tiles.Children.Add(Dm06AutoModeView.MakeQuickTile("DelemV2_ProgTileLen", "diag_len", loc["auto.bendLen"], $"{_vm.FormatLen(b.LenMm)}{_vm.UnitLen}", m,
            () => _vm.OpenLengthKeypad("len", loc["auto.bendLen"], b.LenMm, v => _vm.UpdateStepGeometry(newLenMm: v))));
        tiles.Children.Add(Dm06AutoModeView.MakeQuickTile("DelemV2_ProgTileAng", "diag_alpha", "α", $"{b.AngleDeg:F1}°", m,
            () => _vm.OpenKeypad("angle", loc["auto.angle"], b.AngleDeg, v => _vm.UpdateStepGeometry(newAngleDeg: v))));
        tiles.Children.Add(Dm06AutoModeView.MakeQuickTile("DelemV2_ProgTileX", "diag_x", "X", $"{_vm.FormatLen(b.X1Mm, "F2")}{_vm.UnitLen}", m,
            () => _vm.OpenLengthKeypad("x1", "X1-axis", b.X1Mm, v => { b.X1Mm = Math.Round(v, 2); b.X2Mm = b.X1Mm; })));
        tiles.Children.Add(Dm06AutoModeView.MakeQuickTile("DelemV2_ProgTileRet", "shift_gauge", "DX", $"{_vm.FormatLen(b.RetractMm, "F2")}{_vm.UnitLen}", m,
            () => _vm.OpenLengthKeypad("retract", loc["auto.retract"], b.RetractMm, v => b.RetractMm = Math.Round(v, 2))));
        string punchTitle = string.IsNullOrWhiteSpace(b.PunchLabel) ? "Delem 05 H170-A28-R10" : b.PunchLabel!;
        string dieTitle = string.IsNullOrWhiteSpace(b.DieLabel) ? "Delem 04 H120-A30-V124" : b.DieLabel!;
        tiles.Children.Add(Dm06AutoModeView.MakeQuickTile("DelemV2_ProgTilePunch", "tool_setup", $"S{b.Station} Punch", punchTitle.Length > 14 ? punchTitle[..14] : punchTitle, m,
            () => _ = _vm.OpenToolPickerAsync("PUNCH")));
        tiles.Children.Add(Dm06AutoModeView.MakeQuickTile("DelemV2_ProgTileDie", "machine", $"S{b.Station} Die", dieTitle.Length > 14 ? dieTitle[..14] : dieTitle, m,
            () => _ = _vm.OpenToolPickerAsync("DIE")));

        stack.Children.Add(new Border
        {
            Background = Pal.SummaryCardBg, BorderBrush = Pal.Brush(0xDF, 0xDD, 0xD4), BorderThickness = new(1),
            CornerRadius = new(3), Padding = new(6, m.IsCompactStack ? 3 : 6), Child = tiles,
        });

        var cols = new Grid { ColumnDefinitions = new ColumnDefinitions("*,16,*") };
        var colL = new StackPanel();
        colL.Children.Add(DelemV2Widgets.MakeGroupTitle(loc["auto.bendHdr"], m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.method"], loc["auto.airBend"], "", false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowLen", loc["auto.bendLen"], _vm.FormatLen(b.LenMm), _vm.UnitLen, true,
            _vm.IsKeypadOpen && _vm.KeypadFieldKey == "len", m,
            () => _vm.OpenLengthKeypad("len", loc["auto.bendLen"], b.LenMm, v => _vm.UpdateStepGeometry(newLenMm: v))));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.effLen"], _vm.FormatLen(b.LenMm), _vm.UnitLen, false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowPos", loc["auto.prodPos"], _vm.FormatLen(b.PosMm), _vm.UnitLen, true,
            _vm.IsKeypadOpen && _vm.KeypadFieldKey == "pos", m,
            () => _vm.OpenLengthKeypad("pos", loc["auto.prodPos"], b.PosMm, v => b.PosMm = Math.Round(v, 2))));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.prefR"], _vm.FormatLen(0.10, "F2"), _vm.UnitLen, false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowAng", loc["auto.angle"], $"{b.AngleDeg:F2}", "°", true,
            _vm.IsKeypadOpen && _vm.KeypadFieldKey == "angle", m,
            () => _vm.OpenKeypad("angle", loc["auto.angle"], b.AngleDeg, v => _vm.UpdateStepGeometry(newAngleDeg: v))));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.parallel"], _vm.FormatLen(0.0, "F2"), _vm.UnitLen, false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.opening"], _vm.FormatLen(b.OpeningMm), _vm.UnitLen, false, false, m));

        var colR = new StackPanel();
        colR.Children.Add(DelemV2Widgets.MakeGroupTitle(loc["auto.toolsHdr"], m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowPunch", loc["auto.punch"], punchTitle, "", true, false, m, () => _ = _vm.OpenToolPickerAsync("PUNCH")));
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowDie", loc["auto.die"], dieTitle, "", true, false, m, () => _ = _vm.OpenToolPickerAsync("DIE")));
        Dm05PhysicsPanelHelper.AppendRealPhysicsRows(colL, colR, _vm, b, m, loc);
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.dwell"], "0.15", "sec", false, false, m));
        colL.Children.Add(DelemV2Widgets.MakeParamRow(null, loc["auto.decomp"], _vm.FormatLen(1.20, "F2"), _vm.UnitLen, false, false, m));
        colR.Children.Add(DelemV2Widgets.MakeGroupTitle(loc["auto.auxHdr"], m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowX1", "X1-axis", _vm.FormatLen(b.X1Mm, "F2"), _vm.UnitLen, true,
            _vm.IsKeypadOpen && _vm.KeypadFieldKey == "x1", m,
            () => _vm.OpenLengthKeypad("x1", "X1-axis", b.X1Mm, v => { b.X1Mm = Math.Round(v, 2); b.X2Mm = b.X1Mm; })));
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowX2", "X2-axis", _vm.FormatLen(b.X2Mm, "F2"), _vm.UnitLen, false, false, m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowR1", "R1-axis", _vm.FormatLen(b.R1Mm, "F2"), _vm.UnitLen, false, false, m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowZ1Z2", "Z1 / Z2", $"{_vm.FormatLen(b.Z1Mm, "F0")} / {_vm.FormatLen(b.Z2Mm, "F0")}", _vm.UnitLen, false, false, m));
        string retVal = b.RetractEnabled || b.RetractMm > 0.1
            ? $"ON ({_vm.FormatLen(b.RetractMm, "F1")})"
            : $"OFF ({_vm.FormatLen(0.0, "F1")})";
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowRetract", loc["auto.retract"], retVal, _vm.UnitLen, false, false, m));
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowMirror", "CPF / Mirror", $"{b.CpfStopKind ?? "EDGE_STOP"} · {b.HorizontalMirrorTag}", "", false, false, m));

        Grid.SetColumn(colL, 0); Grid.SetColumn(colR, 2);
        cols.Children.Add(colL); cols.Children.Add(colR);
        stack.Children.Add(cols);
        return new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Padding = new(0, 0, 6, 0), Content = stack };
    }

    private Border BuildProgramSoftkeys(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var stack = new StackPanel { Spacing = 6 };
        stack.Children.Add(DelemV2Widgets.MakeSoftkey("DelemV2_ProgShiftProdBtn", loc["prog.shiftProd"], m,
            () => { _vm.CurrentBend.PosMm += 25.0; _vm.RaiseChanged(); }, SoftkeyTone.Program, "shift_product"));
        stack.Children.Add(DelemV2Widgets.MakeSoftkey("DelemV2_ProgShiftGaugeBtn", loc["prog.shiftGauge"], m,
            () => { _vm.CurrentBend.X1Mm += 5.0; _vm.RaiseChanged(); }, SoftkeyTone.Program, "shift_gauge"));
        stack.Children.Add(DelemV2Widgets.MakeSoftkey("DelemV2_ProgNotesBtn", loc["prog.notes"], m,
            () => { }, SoftkeyTone.Program, "notes"));
        stack.Children.Add(DelemV2Widgets.MakeSoftkey("DelemV2_ProgAddBendBtn", loc["prog.addBend"], m, () =>
        {
            int next = _vm.Bends.Count + 1;
            _vm.Bends.Add(new DelemBendRow { Step = next, OrigCrease = next, LenMm = 100.0, PosMm = 1476.0, AngleDeg = 90.0, YMm = 883.0, X1Mm = 50.0, X2Mm = 50.0,
                R1Mm = 10.0, Z1Mm = 1400, Z2Mm = 1550, ForceKn = 8, OpeningMm = 95.0, Station = 2 });
            _vm.SelectBend(next - 1);
        }, SoftkeyTone.Primary, "add_bend"));

        return new Border
        {
            Width = m.ProgramSoftkeyWidth,
            Background = Pal.SoftkeyColBg,
            BorderBrush = Pal.BorderSubtle,
            BorderThickness = new Thickness(1, 0, 0, 0),
            Padding = new Thickness(4, 6),
            Child = stack,
        };
    }
}
