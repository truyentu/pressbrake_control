using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;
using PolyShape = Avalonia.Controls.Shapes.Polygon;

namespace Pressbrake.Hmi.Avalonia.Features.DelemSystem;

/// <summary>
/// Renders true 2D <c>ProfileContour2D</c> cross-sections (origin <c>(0,0)</c> crosshair, <c>TipOffsetX</c>,
/// <c>HOLDER</c> clamp block, <c>Die Riser</c>, and wear <c>ΔH_wear</c> / <c>TonnageMultiplier</c> specs)
/// across <c>DM09-MACHINE</c>, <c>DM03-TOOL-SETUP</c>, and <c>DmToolPickerModalView</c>.
/// </summary>
public static class Dm09ToolContourHelper
{
    public static Canvas BuildContourCanvas(
        ToolCatalogEntryDto? tool, double width = 210, double height = 190,
        bool flipped = false, ToolHolderSpecDto? holder = null, DieRiserSpecDto? riser = null)
    {
        var c = new Canvas { Width = width, Height = height, Background = Pal.WorkspaceBg, ClipToBounds = true };
        var pts = tool?.ProfileContour2D;
        if (pts is null || pts.Count < 3)
        {
            c.Children.Add(new TextBlock { Text = "No 2D Contour", FontSize = 11, Foreground = Pal.TextSecondary, Margin = new(12) });
            return c;
        }

        double signX = flipped ? -1.0 : 1.0;
        var scaled = pts.Select(p => (X: p.XMm * signX, Y: p.YMm)).ToArray();
        double minX = scaled.Min(p => p.X), maxX = scaled.Max(p => p.X);
        double minY = scaled.Min(p => p.Y), maxY = scaled.Max(p => p.Y);
        if (holder is not null && tool!.Kind == "PUNCH")
        {
            minX = Math.Min(minX, -holder.FrontProtrusionXMm);
            maxX = Math.Max(maxX, holder.RearProtrusionXMm);
            maxY = Math.Max(maxY, tool.WorkingHeightMm + Math.Min(38.0, holder.HeightMm * 0.35));
        }
        if (riser is not null && tool!.Kind == "DIE")
        {
            minX = Math.Min(minX, -riser.HalfWidthMm);
            maxX = Math.Max(maxX, riser.HalfWidthMm);
            minY = Math.Min(minY, -tool.WorkingHeightMm - riser.HeightMm);
        }

        double pad = 16.0;
        double spanX = Math.Max(20.0, maxX - minX);
        double spanY = Math.Max(20.0, maxY - minY);
        double sc = Math.Min((width - 2 * pad) / spanX, (height - 2 * pad) / spanY);
        double midX = 0.5 * (minX + maxX), midY = 0.5 * (minY + maxY);
        Point Map(double x, double y) => new(width * 0.5 + (x - midX) * sc, height * 0.5 - (y - midY) * sc);

        // Origin (0,0) axis crosshairs
        var o = Map(0, 0);
        c.Children.Add(new Line { StartPoint = new(4, o.Y), EndPoint = new(width - 4, o.Y), Stroke = Pal.BorderSubtle, StrokeThickness = 0.8, StrokeDashArray = [3, 3] });
        c.Children.Add(new Line { StartPoint = new(o.X, 4), EndPoint = new(o.X, height - 4), Stroke = Pal.BorderSubtle, StrokeThickness = 0.8, StrokeDashArray = [3, 3] });

        // Optional Intermediate Holder block (asymmetric front clamp lever)
        if (holder is not null && tool!.Kind == "PUNCH")
        {
            double y0 = tool.WorkingHeightMm;
            double y1 = y0 + Math.Min(38.0, holder.HeightMm * 0.35);
            c.Children.Add(new PolyShape
            {
                Points = [Map(-holder.FrontProtrusionXMm, y0), Map(holder.RearProtrusionXMm, y0), Map(holder.RearProtrusionXMm, y1), Map(-holder.FrontProtrusionXMm, y1)],
                Fill = Pal.Brush(0xD9, 0x77, 0x06), Opacity = 0.45, Stroke = Pal.Brush(0xB4, 0x53, 0x09), StrokeThickness = 1.2,
            });
        }

        // Optional Die Riser beneath die
        if (riser is not null && tool!.Kind == "DIE")
        {
            double yTop = -tool.WorkingHeightMm;
            double yBot = yTop - riser.HeightMm;
            c.Children.Add(new PolyShape
            {
                Points = [Map(-riser.HalfWidthMm, yTop), Map(riser.HalfWidthMm, yTop), Map(riser.HalfWidthMm, yBot), Map(-riser.HalfWidthMm, yBot)],
                Fill = Pal.Brush(0x0D, 0x94, 0x88), Opacity = 0.45, Stroke = Pal.Brush(0x0F, 0x76, 0x6E), StrokeThickness = 1.2,
            });
        }

        // Main tool 2D polygon
        var fill = tool!.Kind == "DIE"
            ? (tool.Shape is "ROLLA_V" or "HEMMING_DIE" or "MULTI_V" ? Pal.Brush(0x3B, 0x55, 0x78) : Pal.Brush(0x47, 0x55, 0x69))
            : (tool.CFeatures.Count > 0 ? Pal.Brush(0x52, 0x71, 0x96) : Pal.Brush(0x64, 0x74, 0x8B));
        c.Children.Add(new PolyShape
        {
            Points = [.. scaled.Select(p => Map(p.X, p.Y))],
            Fill = fill, Stroke = Pal.TextPrimary, StrokeThickness = 1.6,
        });

        // Origin (0,0) tip / V-mouth datum dot
        var dot = new Ellipse { Width = 6, Height = 6, Fill = Pal.StatusCollisionRed };
        Canvas.SetLeft(dot, o.X - 3); Canvas.SetTop(dot, o.Y - 3);
        c.Children.Add(dot);

        string badge = $"{tool.Shape} · {pts.Count}v{(flipped ? " · FLIP" : "")}";
        var lbl = new TextBlock { Text = badge, FontSize = 9.5, FontFamily = Pal.MonoFont, FontWeight = FontWeight.Bold, Foreground = Pal.DelemDarkBlue };
        Canvas.SetLeft(lbl, 6); Canvas.SetTop(lbl, height - 16);
        c.Children.Add(lbl);
        return c;
    }

    public static StackPanel BuildToolMetadataCard(ToolCatalogEntryDto tool, DelemViewportMetrics m, bool isVi)
    {
        var ext = tool.Extended ?? ToolCatalogExtendedMetadataDto.CreateDefault(tool.WorkingHeightMm);
        double wearMm = Math.Round(ext.NominalHeightMm - ext.MeasuredHeightMm, 3);
        var sp = new StackPanel { Spacing = 3 };
        sp.Children.Add(LineTxt($"Std: {ext.ClampingStandard} · Cat: {ext.ToolCategory}", m, Pal.DelemDarkBlue, true));
        sp.Children.Add(LineTxt($"H_nom={ext.NominalHeightMm:F2} · H_meas={ext.MeasuredHeightMm:F2} (ΔY={wearMm:+0.00;-0.00}mm)", m, Math.Abs(wearMm) > 0.005 ? Pal.TextCollisionDark : Pal.TextPrimary, Math.Abs(wearMm) > 0.005));
        if (tool.Kind == "PUNCH")
        {
            sp.Children.Add(LineTxt($"TipOffsetX={ext.TipOffsetXMm:+0.0;-0.0;0.0}mm · Horn={(tool.HasHornEndSegments ? $"{tool.HornLengthMm:F0}mm" : "None")}", m, Pal.TextSecondary, false));
            if (tool.CFeatures.Count > 0)
            {
                var cf = tool.CFeatures[0];
                sp.Children.Add(LineTxt($"C-Feat: Side={cf.CSide:+0;-0} D={cf.CDepthMm:F1} [{cf.CLowMm:F0}..{cf.CHighMm:F0}]mm", m, Pal.DelemDarkBlue, false));
            }
        }
        else
        {
            string flg = ext.MinOutsideFlangeMm is double mf ? $" · b_min={mf:F1}mm" : "";
            string mv = ext.MultiVBlockWidthMm is double bw ? $" · Block={bw:F0}mm" : "";
            sp.Children.Add(LineTxt($"V={tool.DieOpeningVMm ?? 0:F0}mm · W=±{tool.BodyHalfWidthMm:F0}mm{mv}{flg}", m, Pal.TextSecondary, false));
        }
        if (Math.Abs(ext.TonnageMultiplier - 1.0) > 0.01)
            sp.Children.Add(LineTxt(isVi ? $"Hệ số lực: {ext.TonnageMultiplier:F2}× (Max {tool.MaxLoadKnPerM:F0} kN/m)" : $"Tonnage Mult: {ext.TonnageMultiplier:F2}× (Max {tool.MaxLoadKnPerM:F0} kN/m)", m, Pal.TextCollisionDark, true));
        return sp;
    }

    public static Border BuildHoldersTable(IReadOnlyList<ToolHolderSpecDto> holders, string activeId, DelemViewportMetrics m, Action<string> onSelect)
    {
        const string cols = "1.8*,1.2*,0.75*,1.1*,0.95*";
        var rows = new StackPanel();
        rows.Children.Add(DelemV2Widgets.MakeProportionalHeader(cols, ["Holder ID", "Standard", "H (mm)", "Front/Rear X", "Max Load"], m));
        foreach (var h in holders)
        {
            bool sel = string.Equals(h.HolderId, activeId, StringComparison.OrdinalIgnoreCase);
            var fg = sel ? Pal.TextWhite : Pal.TextPrimary;
            var g = DelemV2Widgets.MakeProportionalCells(cols, [h.HolderId, h.ClampingStandard, $"{h.HeightMm:F0}", $"-{h.FrontProtrusionXMm:F0}/+{h.RearProtrusionXMm:F0}", $"{h.MaxLoadKnPerM:F0} kN/m"], fg, sel, m);
            var btn = new Button
            {
                Name = $"DelemV2_HolderRow_{h.HolderId}", Theme = DesignSystem.Tokens.IndustrialControlThemes.TileButton,
                MinHeight = 30, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = sel ? Pal.DelemBlue : Pal.WorkspaceBg, BorderBrush = Pal.BorderRow, BorderThickness = new(0, 0, 0, 1), Padding = new(0), Content = g,
            };
            string cap = h.HolderId;
            btn.Click += (_, _) => onSelect(cap);
            rows.Children.Add(btn);
        }
        return new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Child = rows };
    }

    public static Border BuildRisersTable(IReadOnlyList<DieRiserSpecDto> risers, string? activeId, DelemViewportMetrics m, Action<string?> onSelect)
    {
        const string cols = "1.4*,2.1*,0.85*,0.9*,1.0*";
        var rows = new StackPanel();
        rows.Children.Add(DelemV2Widgets.MakeProportionalHeader(cols, ["Riser ID", "Description", "+H (mm)", "Half-W", "Max Load"], m));
        foreach (var r in risers)
        {
            bool sel = string.Equals(r.RiserId, activeId, StringComparison.OrdinalIgnoreCase);
            var fg = sel ? Pal.TextWhite : Pal.TextPrimary;
            var g = DelemV2Widgets.MakeProportionalCells(cols, [r.RiserId, r.Name, $"+{r.HeightMm:F0}", $"±{r.HalfWidthMm:F0}mm", $"{r.MaxLoadKnPerM:F0} kN/m"], fg, sel, m);
            var btn = new Button
            {
                Name = $"DelemV2_RiserRow_{r.RiserId}", Theme = DesignSystem.Tokens.IndustrialControlThemes.TileButton,
                MinHeight = 30, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = sel ? Pal.DelemBlue : Pal.WorkspaceBg, BorderBrush = Pal.BorderRow, BorderThickness = new(0, 0, 0, 1), Padding = new(0), Content = g,
            };
            string cap = r.RiserId;
            btn.Click += (_, _) => onSelect(sel ? null : cap);
            rows.Children.Add(btn);
        }
        return new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Child = rows };
    }

    private static TextBlock LineTxt(string text, DelemViewportMetrics m, IBrush fg, bool bold) => new()
    {
        Text = text, FontSize = Math.Max(10.0, m.SmallFontSize - 0.8), FontFamily = Pal.MonoFont,
        FontWeight = bold ? FontWeight.Bold : FontWeight.Normal, Foreground = fg, TextWrapping = TextWrapping.Wrap,
    };
}
