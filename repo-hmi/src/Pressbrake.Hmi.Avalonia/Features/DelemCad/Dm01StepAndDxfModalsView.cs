using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;
using PolyShape = Avalonia.Controls.Shapes.Polygon;
using LineShape = Avalonia.Controls.Shapes.Line;
using RectShape = Avalonia.Controls.Shapes.Rectangle;

namespace Pressbrake.Hmi.Avalonia.Features.DelemCad;

/// <summary>
/// Modal wizards for <c>DM01-PRODUCTS</c>: On-Controller 3D <c>.STEP</c> B-Rep Import &amp; Unfolding
/// (<c>UP-01</c> / <c>STEP-3D-U1..U3</c>, OS File Picker + sample fixtures + live 3D Foil preview)
/// and 2D <c>.DXF</c> Layer Converter.
/// </summary>
public static class Dm01StepAndDxfModalsView
{
    public static Control Build(DelemShellViewModel vm) =>
        vm.ActiveModal == "dxf" ? BuildDxfModal(vm) : BuildStepModal(vm);

    private static Control BuildStepModal(DelemShellViewModel vm)
    {
        var m = vm.Metrics;
        var loc = vm.Localizer;
        string selFile = vm.PickedStepFileName
            ?? DelemKeypadEvaluator.StepSampleFiles[Math.Clamp(vm.SelectedStepFileIndex, 0, 3)];

        var leftList = new StackPanel { Spacing = 6 };
        leftList.Children.Add(new TextBlock { Text = "STEP / IGES Files", FontSize = m.BaseFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.DelemDarkBlue });

        var browseBtn = DelemV2Widgets.MakeSoftkey("DelemV2_StepBrowseOsBtn", loc["prod.browseStep"], m, () => { }, SoftkeyTone.Primary);
        browseBtn.MinHeight = Math.Max(36, m.MinTouchPx - 8);
        browseBtn.Click += async (_, _) => await BrowseOsStepFileAsync(browseBtn, vm);
        leftList.Children.Add(browseBtn);

        if (vm.PickedStepFileName is { Length: > 0 } picked)
            leftList.Children.Add(new Border
            {
                Background = Pal.InfoBannerBg, BorderBrush = Pal.DelemBlue, BorderThickness = new(1), CornerRadius = new(3), Padding = new(8, 5),
                Child = new TextBlock
                {
                    Name = "DelemV2_StepPickedFileLabel", Text = $"OS File: {picked}",
                    FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.DelemDarkBlue,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                },
            });

        for (int i = 0; i < DelemKeypadEvaluator.StepSampleFiles.Length; i++)
        {
            int cap = i;
            bool active = vm.PickedStepPreview is null && i == vm.SelectedStepFileIndex;
            var fb = new Button
            {
                Name = $"DelemV2_StepFileBtn_{i}",
                Theme = IndustrialControlThemes.TileButton,
                MinHeight = m.MinTouchPx - 10,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = active ? Pal.DelemBlue : Pal.WorkspaceBg,
                BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), CornerRadius = new(3), Padding = new(10, 5),
                Content = new TextBlock
                {
                    Text = DelemKeypadEvaluator.StepSampleFiles[i], FontSize = m.SmallFontSize,
                    FontWeight = FontWeight.SemiBold, Foreground = active ? Pal.TextWhite : Pal.TextPrimary,
                },
            };
            fb.Click += (_, _) => { vm.SelectedStepFileIndex = cap; vm.OpenModal("step"); };
            leftList.Children.Add(fb);
        }

        var brepPreview = vm.GetActiveStepModalPreview();
        bool isReject = !brepPreview.Ok;
        int holeCnt = brepPreview.FlatPattern2D?.InnerHoleLoops2D.Count ?? 0;
        int cskCnt = brepPreview.FlatPattern2D?.Countersinks.Count ?? 0;
        bool hasOv = brepPreview.FlatPattern2D?.HasSelfOverlap == true;
        string analysisTxt = isReject
            ? $"B-Rep Analysis:\n• Classification: {brepPreview.Classification ?? "NON_SHEET_METAL"}\n• Wall Thickness: NON-UNIFORM / CLOSED\n• Status: {brepPreview.ErrorCode}"
            : $"B-Rep Analysis ({brepPreview.Classification ?? "SHEET_METAL"}):\n" +
              $"• Thickness: {vm.FormatLen(brepPreview.ThicknessMm, "F2")} {vm.UnitLen} · K={brepPreview.KFactor:F2}\n" +
              $"• Bends: {brepPreview.DetectedBends.Count} · Holes: {holeCnt}" + (cskCnt > 0 ? $" · CSK: {cskCnt}" : "") + "\n" +
              $"• Flat Blank: {vm.FormatLen(brepPreview.FlatLengthMm)} × {vm.FormatLen(brepPreview.FlatWidthMm)} {vm.UnitLen}" +
              (hasOv ? "\n• ⚠ 2D SELF-OVERLAP DETECTED" : "");

        leftList.Children.Add(new Border
        {
            Background = isReject || hasOv ? Pal.CollisionRowBg : Pal.OkBannerBg,
            BorderBrush = isReject || hasOv ? Pal.BorderCollision : Pal.Brush(0x86, 0xEF, 0xAC),
            BorderThickness = new(1), CornerRadius = new(3), Padding = new(8), Margin = new(0, 6, 0, 0),
            Child = new TextBlock
            {
                Name = "DelemV2_StepBrepAnalysisText", Text = analysisTxt, FontSize = 11.2,
                Foreground = isReject || hasOv ? Pal.TextCollisionDark : Pal.TextOkDark,
                LineHeight = 15.5, TextWrapping = TextWrapping.Wrap,
            },
        });

        Control previewCanvas = BuildStepPreviewCanvas(brepPreview);
        string statusLine = vm.StepUnfoldSummary
            ?? (isReject
                ? $"{brepPreview.ErrorCode}: Non-uniform solid / closed tube rejected"
                : (loc.IsVi
                    ? $"✓ {brepPreview.DetectedBends.Count}/{brepPreview.DetectedBends.Count} đường chấn B-Rep sẵn sàng trải phẳng ({brepPreview.PartName})"
                    : $"✓ {brepPreview.DetectedBends.Count}/{brepPreview.DetectedBends.Count} B-Rep Bendlines Ready to Unfold ({brepPreview.PartName})"));
        var rightPane = new StackPanel
        {
            Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                previewCanvas,
                new TextBlock
                {
                    Name = "DelemV2_StepStatusText", Text = statusLine, FontSize = m.BaseFontSize, FontWeight = FontWeight.Bold,
                    Foreground = vm.StepUnfoldIsError || isReject ? Pal.StatusCollisionRed : Pal.UpgradeTeal,
                    HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 640, TextAlignment = TextAlignment.Center,
                },
            },
        };

        string rightMeta = vm.PickedStepFilePath ?? $"\\USB\\3DProducts\\{selFile}";
        return WrapModalShell(
            "DelemV2_StepImportModal", loc["prod.stepTitle"], rightMeta,
            new ScrollViewer { Content = leftList }, rightPane, m,
            ("DelemV2_StepCancelBtn", loc["prod.cancel"], SoftkeyTone.Secondary, () => vm.OpenModal(null)),
            ("DelemV2_StepConvertBtn", loc["prod.convert"], SoftkeyTone.Upgrade, vm.ConvertActiveStepSelection));
    }

    private static Control BuildStepPreviewCanvas(StepUnfoldResultDto preview)
    {
        if (!preview.Ok)
        {
            var c = new Canvas { Width = 540, Height = 300 };
            c.Children.Add(new PolyShape { Points = [new(190, 190), new(270, 145), new(350, 190), new(270, 235)], Fill = Pal.Brush(0x94, 0xA3, 0xB8), Stroke = Pal.StatusCollisionRed, StrokeThickness = 2 });
            c.Children.Add(new PolyShape { Points = [new(190, 190), new(190, 100), new(270, 55), new(270, 145)], Fill = Pal.Brush(0xCB, 0xD5, 0xE1), Stroke = Pal.StatusCollisionRed, StrokeThickness = 2 });
            c.Children.Add(new PolyShape { Points = [new(270, 145), new(270, 55), new(350, 100), new(350, 190)], Fill = Pal.Brush(0x64, 0x74, 0x8B), Stroke = Pal.StatusCollisionRed, StrokeThickness = 2 });
            return c;
        }
        if (preview.FoilTree is { Flanges.Count: > 0 } ft)
        {
            var angles = ft.Hinges.ToDictionary(h => h.BendId, h => h.TargetDeflectionThetaDeg, StringComparer.Ordinal);
            return Dm02FlatAnd3DCanvasRenderer.RenderFoil3DPreview(ft, angles, ft.Hinges.FirstOrDefault()?.BendId, null, -36, 26, 540, 300);
        }
        var fb = new Canvas { Width = 540, Height = 300 };
        fb.Children.Add(new PolyShape { Points = [new(80, 195), new(255, 95), new(465, 205), new(290, 290)], Fill = Pal.Brush(0x9A, 0x71, 0x47), Stroke = Pal.Brush(0x4A, 0x33, 0x19), StrokeThickness = 1.8 });
        fb.Children.Add(new LineShape { StartPoint = new(80, 195), EndPoint = new(255, 95), Stroke = Pal.CreaseActiveOrange, StrokeThickness = 4 });
        return fb;
    }

    private static async Task BrowseOsStepFileAsync(Control anchor, DelemShellViewModel vm)
    {
        var top = TopLevel.GetTopLevel(anchor);
        if (top?.StorageProvider is not { CanOpen: true } sp) return;
        var files = await sp.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = vm.Localizer["prod.stepTitle"],
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("STEP 3D CAD (*.step, *.stp)") { Patterns = ["*.step", "*.stp", "*.STEP", "*.STP"] },
                FilePickerFileTypes.All,
            ],
        });
        if (files.Count == 0) return;
        var f = files[0];
        string? localPath = f.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(localPath) && File.Exists(localPath))
            await vm.LoadExternalStepFileAsync(localPath);
        else
        {
            await using var s = await f.OpenReadAsync();
            using var ms = new MemoryStream();
            await s.CopyToAsync(ms);
            await vm.LoadExternalStepBytesAsync(f.Name, ms.ToArray(), f.Path.ToString());
        }
        Dispatcher.UIThread.Post(vm.RaiseChanged);
    }

    private static Control BuildDxfModal(DelemShellViewModel vm)
    {
        var m = vm.Metrics;
        var loc = vm.Localizer;
        var left = new StackPanel { Spacing = 8 };
        left.Children.Add(new TextBlock { Text = "DXF Layers Assignment", FontSize = m.BaseFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.DelemDarkBlue });
        (string Lbl, bool Hi)[] layers = [("Layer 0 → Outer Contour ✓", false), ("Layer BENDLINES → Bend Creases ✓", true), ("Layer HOLES → Inner Cutouts ✓", false), ("Layer DIMENSIONS → Ignored", false)];
        foreach (var (lbl, hi) in layers)
            left.Children.Add(new Border
            {
                Background = hi ? Pal.InfoBannerBg : Pal.WorkspaceBg, BorderBrush = hi ? Pal.DelemBlue : Pal.BorderSubtle,
                BorderThickness = new(1), CornerRadius = new(2), Padding = new(8),
                Child = new TextBlock { Text = lbl, FontSize = m.SmallFontSize, FontWeight = FontWeight.SemiBold, Foreground = Pal.TextPrimary },
            });
        var c = new Canvas { Width = 480, Height = 260 };
        var rOuter = new RectShape { Width = 380, Height = 200, Stroke = Pal.DelemBlue, StrokeThickness = 2.5 };
        Canvas.SetLeft(rOuter, 50); Canvas.SetTop(rOuter, 30); c.Children.Add(rOuter);
        c.Children.Add(new LineShape { StartPoint = new(130, 30), EndPoint = new(130, 230), Stroke = Pal.StatusCollisionRed, StrokeThickness = 2, StrokeDashArray = [6, 4] });
        c.Children.Add(new LineShape { StartPoint = new(350, 30), EndPoint = new(350, 230), Stroke = Pal.StatusCollisionRed, StrokeThickness = 2, StrokeDashArray = [6, 4] });
        var rHole = new RectShape { Width = 90, Height = 70, Stroke = Pal.UpgradeTeal, StrokeThickness = 2 };
        Canvas.SetLeft(rHole, 195); Canvas.SetTop(rHole, 95); c.Children.Add(rHole);

        return WrapModalShell(
            "DelemV2_DxfImportModal", loc["prod.dxfTitle"], "ID: 02_Holder.DXF · Units: mm",
            left, c, m,
            ("DelemV2_DxfCancelBtn", loc["prod.cancel"], SoftkeyTone.Secondary, () => vm.OpenModal(null)),
            ("DelemV2_DxfConvertBtn", loc["prod.convert"], SoftkeyTone.Primary, () => vm.OpenModal(null)));
    }

    private static Border WrapModalShell(
        string name, string title, string rightMeta, Control leftPane, Control rightPane, DelemViewportMetrics m,
        params (string BtnName, string Label, SoftkeyTone Tone, Action Click)[] actions)
    {
        var hdr = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var t1 = new TextBlock { Text = title, FontSize = m.BaseFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var t2 = new TextBlock { Text = rightMeta, FontSize = m.SmallFontSize, FontWeight = FontWeight.SemiBold, Foreground = Pal.TextSecondary, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 360, TextTrimming = TextTrimming.CharacterEllipsis };
        Grid.SetColumn(t1, 0); Grid.SetColumn(t2, 1); hdr.Children.Add(t1); hdr.Children.Add(t2);

        var body = new Grid { ColumnDefinitions = new ColumnDefinitions($"{(m.IsCompactStack ? 260 : 310)},*"), Background = Pal.WorkspaceBg };
        var lp = new Border { Background = Pal.SettingBarBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 0, 1, 0), Padding = new(10), Child = leftPane };
        var rp = new Border { Padding = new(10), Child = rightPane };
        Grid.SetColumn(lp, 0); Grid.SetColumn(rp, 1); body.Children.Add(lp); body.Children.Add(rp);

        var ftr = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        foreach (var (bn, bl, tone, clk) in actions)
        {
            var b = DelemV2Widgets.MakeSoftkey(bn, bl, m, clk, tone);
            b.MinWidth = 140;
            ftr.Children.Add(b);
        }

        var dlgGrid = new Grid { RowDefinitions = new RowDefinitions("38,*,54") };
        var hdrB = new Border { Background = Pal.ModalHeaderBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 0, 0, 1), Padding = new(14, 0), Child = hdr };
        var ftrB = new Border { Background = Pal.ModalFooterBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 1, 0, 0), Padding = new(14, 6), Child = ftr };
        Grid.SetRow(hdrB, 0); Grid.SetRow(body, 1); Grid.SetRow(ftrB, 2);
        dlgGrid.Children.Add(hdrB); dlgGrid.Children.Add(body); dlgGrid.Children.Add(ftrB);

        return new Border
        {
            Name = name, Background = Pal.ModalBackdropBg, Padding = new(24, 16),
            Child = new Border
            {
                MaxWidth = 1180, MaxHeight = 680, Background = Pal.ModalSurfaceBg,
                BorderBrush = Pal.Brush(0x64, 0x74, 0x8B), BorderThickness = new(2), CornerRadius = new(4), Child = dlgGrid,
            },
        };
    }
}
