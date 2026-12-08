using System.Collections;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Pressbrake.Contracts.Dto;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Kit = Pressbrake.Hmi.Avalonia.Features.Service.ServiceUiKit;

namespace Pressbrake.Hmi.Avalonia.Features.MachineSettings;

internal sealed class MachineSettingsUiScope(Func<Control, Control> reg)
{
    private readonly List<(TextBlock Lbl, string Vi, string En)> _labels = [];
    public FontFamily Font { get; } = new(Pal.DefaultFontFamily);
    public bool IsSyncing { get; set; }

    public T Reg<T>(T control) where T : Control => (T)reg(control);

    public void RefreshLabels(bool en)
    {
        foreach (var (lbl, vi, enTxt) in _labels) lbl.Text = en ? enTxt : vi;
    }

    public ComboBox Combo(string name, IEnumerable items, Action<object> onSel, double minW = 190)
    {
        var cb = Reg(new ComboBox { Name = name, MinWidth = minW, MinHeight = 32, ItemsSource = items, FontSize = 13 });
        cb.SelectionChanged += (_, _) => { if (!IsSyncing && cb.SelectedItem is { } v) onSel(v); };
        return cb;
    }

    public TextBox NumBox(string name, double w, Action<double> onVal) =>
        Reg(Kit.Box(name, w, () => IsSyncing, s => { if (MachineSettingsViewModel.TryNum(s, out double v)) onVal(v); }));

    public TextBox IntBox(string name, double w, Action<int> onVal) =>
        Reg(Kit.Box(name, w, () => IsSyncing, s => { if (MachineSettingsViewModel.TryInt(s, out int v)) onVal(v); }));

    public TextBox NullIntBox(string name, double w, Action<int?> onVal) =>
        Reg(Kit.Box(name, w, () => IsSyncing, s =>
        {
            if (string.IsNullOrWhiteSpace(s)) onVal(null);
            else if (MachineSettingsViewModel.TryInt(s, out int v)) onVal(v < 0 ? null : v);
        }));

    public Border Row(string vi, string en, Control input, string unit, string? rowName = null)
    {
        var lbl = Kit.Text(null, Font, 13, Pal.BodyInkBrush, true);
        _labels.Add((lbl, vi, en));
        var u = Kit.Text(null, Font, 12, Pal.ContextInkBrush);
        u.Text = unit;
        var b = new Border
        {
            Name = rowName, BorderBrush = Pal.TableDividerBorderBrush,
            BorderThickness = new(0, 0, 0, 1), Padding = new(10, 5),
            Child = Kit.RowGrid("225,*,155", 8, default, lbl, input, u),
        };
        return rowName is null ? b : Reg(b);
    }

    public Control Pair(Control a, string sep, Control b)
    {
        var t = Kit.Text(null, Font, 13, Pal.ContextInkBrush);
        t.Text = sep;
        return Kit.HStack(6, a, t, b);
    }

    public Border CreateAxisBar(string btnPrefix, MachineSettingsViewModel vm, out Dictionary<string, Button> map)
    {
        map = new Dictionary<string, Button>(StringComparer.Ordinal);
        var bar = Kit.HStack(6);
        foreach (string axId in MachineSettingsSessionState.CanonicalAxes)
        {
            string id = axId;
            var b = Reg(Kit.OutlineBtn($"{btnPrefix}{id}", id, () => vm.SelectAxis(id), new(10, 4), 12));
            map[id] = b;
            bar.Children.Add(b);
        }
        return new Border { Background = Pal.ServiceTableHeaderBrush, Padding = new(8, 4), Child = bar };
    }

    public static void RefreshAxisBar(Dictionary<string, Button> map, MachineDriveConfigDto d, string selectedId)
    {
        bool dual = d.RamTopology == RamTopologyKind.DualScrewY1Y2;
        foreach (var ax in d.Axes)
        {
            var b = map[ax.AxisId];
            b.IsVisible = ax.Enabled;
            b.Content = ax.AxisId == "Y1" && !dual ? "Y" : ax.AxisId;
            b.Background = selectedId == ax.AxisId ? Pal.MenuRowTealBrush : Kit.SoftBtnBg;
            b.Foreground = selectedId == ax.AxisId ? Pal.WhiteBrush : Pal.BodyInkBrush;
        }
    }

    public static void SetSel(ComboBox cb, object v)
    {
        if (!Equals(cb.SelectedItem, v)) cb.SelectedItem = v;
    }

    public static void SyncNum(TextBox b, double v)
    {
        if (!string.IsNullOrEmpty(b.Text) && MachineSettingsViewModel.TryNum(b.Text, out double cur) && Math.Abs(cur - v) < 1e-9) return;
        b.Text = v.ToString("0.######", CultureInfo.InvariantCulture);
    }

    public static void SyncInt(TextBox b, int v)
    {
        if (!string.IsNullOrEmpty(b.Text) && MachineSettingsViewModel.TryInt(b.Text, out int cur) && cur == v) return;
        b.Text = v.ToString(CultureInfo.InvariantCulture);
    }

    public static void SyncNullInt(TextBox b, int? v)
    {
        string target = v?.ToString(CultureInfo.InvariantCulture) ?? "-1";
        if (v is null && (string.IsNullOrWhiteSpace(b.Text) || (MachineSettingsViewModel.TryInt(b.Text, out int n) && n < 0))) return;
        if (v is { } iv && !string.IsNullOrEmpty(b.Text) && MachineSettingsViewModel.TryInt(b.Text, out int cur) && cur == iv) return;
        b.Text = target;
    }
}
