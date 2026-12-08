using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;
using PathShape = Avalonia.Controls.Shapes.Path;

namespace Pressbrake.Hmi.Avalonia.Features.DelemCad;

/// <summary>
/// <c>DM01-PRODUCTS</c> (<c>B01</c>): Graphical 2D/3D Grid (4 cols on widescreen, 3 cols on 1280px)
/// &amp; Detailed List Library Views, Type Filter (<c>ALL/P3D/P2D/STEP</c>), and entry points for
/// <c>UP-01</c> <c>.STEP</c> 3D B-Rep Unfolding &amp; <c>2D .DXF</c> Layer Converter.
/// </summary>
public sealed class Dm01ProductsModeView : UserControl
{
    private readonly DelemShellViewModel _vm;

    public Dm01ProductsModeView(DelemShellViewModel vm)
    {
        _vm = vm;
        Name = "DelemV2_Dm01ProductsView";
        Refresh();
    }

    public void Refresh()
    {
        var m = _vm.Metrics;
        var loc = _vm.Localizer;
        var root = new Grid { ColumnDefinitions = new ColumnDefinitions($"*,{m.ActionSoftkeyWidth}"), Background = Pal.WorkspaceBg };

        var ws = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Margin = new(14, 10) };
        var filterBar = BuildFilterBar(m, loc);
        var filtered = _vm.Products
            .Select((p, idx) => (Item: p, Index: idx))
            .Where(x => _vm.ProductTypeFilter == "ALL" || x.Item.TypeCode == _vm.ProductTypeFilter)
            .ToList();

        Control body = _vm.ProductListView
            ? BuildListView(filtered, m)
            : BuildGridView(filtered, m);

        Grid.SetRow(filterBar, 0);
        Grid.SetRow(body, 1);
        ws.Children.Add(filterBar);
        ws.Children.Add(body);

        var softkeys = BuildSoftkeys(m, loc);
        Grid.SetColumn(ws, 0);
        Grid.SetColumn(softkeys, 1);
        root.Children.Add(ws);
        root.Children.Add(softkeys);

        var host = new Grid { Children = { root } };
        if (_vm.ActiveModal is "step" or "dxf")
            host.Children.Add(Dm01StepAndDxfModalsView.Build(_vm));
        Content = host;
    }

    private Border BuildFilterBar(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        string workDirTxt = loc.IsVi
            ? $"Thư mục: \\User\\Delem\\Products ({_vm.Products.Count} sản phẩm)"
            : $"Work dir.: \\User\\Delem\\Products ({_vm.Products.Count} items)";
        left.Children.Add(new TextBlock
        {
            Text = workDirTxt, FontSize = m.BaseFontSize, FontWeight = FontWeight.Bold,
            Foreground = Pal.TextPrimary, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 6, 0),
        });
        foreach (string f in new[] { "ALL", "P3D", "P2D", "STEP" })
        {
            string cap = f;
            left.Children.Add(MakePill($"DelemV2_ProdFilter_{f}", f, _vm.ProductTypeFilter == f, m, () =>
            {
                _vm.ProductTypeFilter = cap;
                _vm.RaiseChanged();
            }));
        }

        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        right.Children.Add(MakePill("DelemV2_ProdViewGridBtn", loc["prod.viewGrid"], !_vm.ProductListView, m, () => { _vm.ProductListView = false; _vm.RaiseChanged(); }));
        right.Children.Add(MakePill("DelemV2_ProdViewListBtn", loc["prod.viewList"], _vm.ProductListView, m, () => { _vm.ProductListView = true; _vm.RaiseChanged(); }));

        Grid.SetColumn(left, 0); Grid.SetColumn(right, 1);
        g.Children.Add(left); g.Children.Add(right);
        return new Border
        {
            Background = Pal.ChromeTopBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(1),
            CornerRadius = new(3), Padding = new(10, 6), Margin = new(0, 0, 0, 8), Child = g,
        };
    }

    private Control BuildGridView(List<(DelemProductItem Item, int Index)> items, DelemViewportMetrics m)
    {
        var ug = new UniformGrid { Columns = m.ProductGridColumns };
        foreach (var (p, idx) in items)
        {
            bool sel = idx == _vm.SelectedProductIndex;
            int cap = idx;
            var thumbGrid = new Grid { Height = m.IsCompactStack ? 76 : 98, Background = Pal.SettingBarBg };
            thumbGrid.Children.Add(BuildProductThumb(p.ThumbKind));
            thumbGrid.Children.Add(new Border
            {
                Background = p.TypeCode == "STEP" ? Pal.UpgradeTeal : Pal.DelemBlue,
                CornerRadius = new(2), Padding = new(6, 1), Margin = new(4),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock { Text = p.TypeCode, FontSize = 10, FontWeight = FontWeight.ExtraBold, Foreground = Pal.TextWhite },
            });

            var meta1 = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var dTb = new TextBlock { Text = p.Desc, FontSize = 11.2, Foreground = Pal.TextSecondary, TextTrimming = TextTrimming.CharacterEllipsis };
            var bTb = new TextBlock { Text = $"{p.Bends} bends", FontSize = 11.2, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary };
            Grid.SetColumn(dTb, 0); Grid.SetColumn(bTb, 1); meta1.Children.Add(dTb); meta1.Children.Add(bTb);

            double.TryParse(p.ThickMm, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double tkMm);
            double.TryParse(p.LenMm, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double lnMm);
            var meta2 = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var tTb = new TextBlock { Text = $"T={_vm.FormatLen(tkMm, "F2")} {_vm.UnitLen} · L={_vm.FormatLen(lnMm)}", FontSize = 11.2, Foreground = Pal.TextSecondary };
            var dtTb = new TextBlock { Text = p.DateText, FontSize = 11.2, Foreground = Pal.TextSecondary };
            Grid.SetColumn(tTb, 0); Grid.SetColumn(dtTb, 1); meta2.Children.Add(tTb); meta2.Children.Add(dtTb);

            var cardBtn = new Button
            {
                Name = $"DelemV2_ProdCard_{p.Id}",
                Theme = IndustrialControlThemes.TileButton,
                Margin = new(4), Padding = new(8),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = sel ? Pal.InfoBannerBg : Pal.WorkspaceBg,
                BorderBrush = sel ? Pal.DelemBlue : Pal.BorderSubtle,
                BorderThickness = new(sel ? 2 : 1), CornerRadius = new(3),
                Content = new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        new Border { BorderBrush = Pal.BorderRow, BorderThickness = new(1), Child = thumbGrid },
                        new TextBlock { Text = p.Id, FontSize = m.BaseFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary },
                        meta1, meta2,
                    },
                },
            };
            cardBtn.Click += (_, _) => _vm.SelectProduct(cap);
            ug.Children.Add(cardBtn);
        }
        return new ScrollViewer { Content = ug };
    }

    private Control BuildListView(List<(DelemProductItem Item, int Index)> items, DelemViewportMetrics m)
    {
        const string prodCols = "1.35*,2.25*,0.75*,0.65*,0.85*,0.85*,1.0*";
        var stack = new StackPanel();
        stack.Children.Add(DelemV2Widgets.MakeProportionalHeader(
            prodCols, ["Product ID", "Description", "No.bend", "Type", $"Thick ({_vm.UnitLen})", $"Length ({_vm.UnitLen})", "Date"], m));

        foreach (var (p, idx) in items)
        {
            bool sel = idx == _vm.SelectedProductIndex;
            int cap = idx;
            var fg = sel ? Pal.TextWhite : Pal.TextPrimary;
            double.TryParse(p.ThickMm, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double tkMm);
            double.TryParse(p.LenMm, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double lnMm);
            string[] cells = [p.Id, p.Desc, p.Bends.ToString(), p.TypeCode, _vm.FormatLen(tkMm, "F2"), _vm.FormatLen(lnMm), p.DateText];
            var rowGrid = DelemV2Widgets.MakeProportionalCells(prodCols, cells, fg, sel, m);
            var b = new Button
            {
                Name = $"DelemV2_ProdListRow_{p.Id}", Theme = IndustrialControlThemes.TileButton, MinHeight = m.MinTouchPx - 8,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = sel ? Pal.DelemBlue : Pal.WorkspaceBg, BorderBrush = Pal.BorderRow, BorderThickness = new(0, 0, 0, 1), Padding = new(0), Content = rowGrid,
            };
            b.Click += (_, _) => _vm.SelectProduct(cap);
            stack.Children.Add(b);
        }
        return new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Child = new ScrollViewer { Content = stack } };
    }

    private Border BuildSoftkeys(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var g = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,Auto,Auto,*,Auto") };
        Control[] btns =
        [
            DelemV2Widgets.MakeSoftkey("DelemV2_ProdImportStepBtn", loc["prod.impStep"], m, () => _vm.OpenModal("step"), SoftkeyTone.Upgrade),
            DelemV2Widgets.MakeSoftkey("DelemV2_ProdImportDxfBtn", loc["prod.impDxf"], m, () => _vm.OpenModal("dxf")),
            DelemV2Widgets.MakeSoftkey("DelemV2_ProdNewBtn", loc["prod.newProd"], m, () => _vm.RequestNavigateMode("DM02-DRAWING")),
            DelemV2Widgets.MakeSoftkey("DelemV2_ProdNewProgBtn", loc["prod.newProg"], m, () => _vm.RequestNavigateMode("DM05-PROGRAM"), SoftkeyTone.Secondary),
            DelemV2Widgets.MakeSoftkey("DelemV2_ProdToggleViewBtn", loc["prod.viewBtn"], m, () => { _vm.ProductListView = !_vm.ProductListView; _vm.RaiseChanged(); },
                SoftkeyTone.Secondary),
            DelemV2Widgets.MakeSoftkey("DelemV2_ProdEditBtn", loc["prod.editBtn"], m, () => { }, SoftkeyTone.Secondary),
            new Border(),
            DelemV2Widgets.MakeSoftkey("DelemV2_ProdChgDirBtn", loc["prod.chgDir"], m, () => { }, SoftkeyTone.Secondary),
        ];
        for (int i = 0; i < btns.Length; i++) { btns[i].Margin = new(0, 0, 0, 5); Grid.SetRow(btns[i], i); g.Children.Add(btns[i]); }
        return new Border { Background = Pal.SoftkeyColBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(1, 0, 0, 0), Padding = new(8), Child = g };
    }

    private static Control BuildProductThumb(string kind)
    {
        string path = kind switch
        {
            "2d" => "M12 18 L6 32 L22 48 H84 V22 H72",
            "box" => "M18 36 L50 18 L82 34 L50 52 Z M18 36 V20 L50 6 V18 M50 18 L82 34 V20 L50 6",
            "cage" => "M16 40 L48 24 L84 40 L52 54 Z M48 24 V8 L76 18 V36",
            "step" => "M14 34 L50 14 L88 36 L52 56 Z M14 34 V20 L50 4 V14 M32 24 L70 46",
            "arc" => "M14 18 L26 40 Q50 56 74 40 L86 18",
            "hem" => "M18 16 H30 V48 H84 V42 H70",
            "z" => "M16 48 H48 V16 H84",
            _ => "M32 10 H68 V50 H32 Z M40 22 H60 M40 32 H60 M40 42 H52",
        };
        return new PathShape
        {
            Width = 92, Height = 54, Stretch = Stretch.Uniform, Data = DelemV2Icons.ParseCached(path),
            Stroke = kind == "step" ? Pal.UpgradeTeal : Pal.DelemBlue, StrokeThickness = 2.2,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
    }

    internal static Button MakePill(string name, string txt, bool active, DelemViewportMetrics m, Action onClick)
    {
        var b = new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton,
            MinHeight = Math.Max(34, m.MinTouchPx - 10), Padding = new(12, 3),
            Background = active ? Pal.DelemBlue : Pal.WorkspaceBg,
            BorderBrush = active ? Pal.DelemDarkBlue : Pal.BorderSubtle, BorderThickness = new(1), CornerRadius = new(2),
            Content = new TextBlock { Text = txt, FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold, Foreground = active ? Pal.TextWhite : Pal.TextPrimary },
        };
        b.Click += (_, _) => onClick();
        return b;
    }
}
