using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemToolAndSeq;

/// <summary>
/// Modal dialog in <c>DM03-TOOL-SETUP</c> for importing commercial Wila/Promecam/Amada punch &amp; die
/// profiles from JSON or 2D <c>.DXF</c> (with automatic <c>C-Feature</c> concave recess extraction).
/// </summary>
public static class Dm03ToolImportModalView
{
    private const string SampleGooseneckDxf =
        "0\nSECTION\n2\nHEADER\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n0\nLWPOLYLINE\n90\n11\n70\n1\n" +
        "10\n0\n20\n0\n10\n10\n20\n18\n10\n16\n20\n22\n10\n16\n20\n128\n10\n22\n20\n136\n10\n22\n20\n170\n" +
        "10\n-22\n20\n170\n10\n-22\n20\n136\n10\n5\n20\n128\n10\n5\n20\n22\n10\n-10\n20\n18\n0\nENDSEC\n0\nEOF";

    private const string SampleWilaJson =
        """{"toolId":"PUNCH-WILA-BIU021","name":"Wila BIU-021 Sash Gooseneck H170","vendor":"WILA","kind":"PUNCH","shape":"GOOSENECK","tipAngleDeg":86,"tipRadiusMm":1.0,"workingHeightMm":170,"bodyHalfWidthMm":9.2,"maxLoadKnPerM":520,"hasHornEndSegments":true,"hornLengthMm":100,"shopPreferenceScore":0.82,"cFeatures":[{"cSide":-1,"cDepthMm":4.8,"cLowMm":20,"cHighMm":130}],"segmentStockMm":{"415":2,"200":2,"100":2,"50":2,"40":2,"20":2,"15":2,"10":2}}""";

    public static Control Build(DelemShellViewModel vm)
    {
        var m = vm.Metrics;
        bool isVi = vm.Localizer.IsVi;
        var titleTb = new TextBlock
        {
            Text = isVi ? "Nạp Biên dạng Dao Thương mại (.DXF / .STL / JSON + Tự trích xuất C-Feature)"
                        : "Import Commercial Tool Profile (.DXF / .STL / JSON + Auto C-Feature Extraction)",
            FontSize = m.BaseFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary, VerticalAlignment = VerticalAlignment.Center,
        };

        var dxfBtn = DelemV2Widgets.MakeSoftkey("DelemV2_ToolImpSampleDxfBtn",
            isVi ? "Nạp mẫu Gooseneck .DXF" : "Import Sample .DXF", m,
            () => _ = vm.ImportToolProfileAsync("DXF", SampleGooseneckDxf, "PUNCH-DXF-GOOSE-H170", "Imported DXF Gooseneck H170"),
            SoftkeyTone.Primary);
        var stlBtn = DelemV2Widgets.MakeSoftkey("DelemV2_ToolImpSampleStlBtn",
            isVi ? "Nạp mẫu Binary .STL" : "Import Sample .STL", m,
            () => _ = vm.ImportToolProfileAsync("STL", DelemToolingOfflineSeed.BuildSamplePunchStlBase64(), "PUNCH-STL-SAMPLE-H120", "Imported Binary STL Punch H120"),
            SoftkeyTone.Primary);
        var jsonBtn = DelemV2Widgets.MakeSoftkey("DelemV2_ToolImpSampleJsonBtn",
            isVi ? "Nạp mẫu Wila JSON" : "Import Wila JSON", m,
            () => _ = vm.ImportToolProfileAsync("JSON", SampleWilaJson, "PUNCH-WILA-BIU021", "Wila BIU-021 Sash Gooseneck H170"),
            SoftkeyTone.Upgrade);

        var browseBtn = new Button
        {
            Name = "DelemV2_ToolImpBrowseBtn", Theme = IndustrialControlThemes.TileButton,
            MinHeight = m.MinTouchPx, Background = Pal.SoftkeySecondaryBg, BorderBrush = Pal.BorderSubtle,
            BorderThickness = new(1), CornerRadius = new(2), Padding = new(12, 6),
            Content = new TextBlock
            {
                Text = isVi ? "Chọn .DXF / .STL / .JSON..." : "Browse .DXF / .STL / .JSON...",
                FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary,
            },
        };
        browseBtn.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(browseBtn) is not { StorageProvider: { } sp }) return;
            var picked = await sp.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false, Title = "Select Tool Profile (.dxf / .stl / .json)",
                FileTypeFilter = [new FilePickerFileType("Tool Profiles") { Patterns = ["*.dxf", "*.stl", "*.json"] }],
            });
            if (picked is not [{ } f]) return;
            await using var st = await f.OpenReadAsync();
            string ext = Path.GetExtension(f.Name).TrimStart('.').ToUpperInvariant();
            string tid = "CUSTOM-" + Path.GetFileNameWithoutExtension(f.Name).ToUpperInvariant();
            if (ext == "STL")
            {
                using var ms = new MemoryStream();
                await st.CopyToAsync(ms);
                await vm.ImportToolProfileAsync("STL", Convert.ToBase64String(ms.ToArray()), tid, Path.GetFileNameWithoutExtension(f.Name));
            }
            else
            {
                using var sr = new StreamReader(st);
                await vm.ImportToolProfileAsync(ext == "DXF" ? "DXF" : "JSON", await sr.ReadToEndAsync(), tid, Path.GetFileNameWithoutExtension(f.Name));
            }
        };

        var statusB = new Border
        {
            Background = vm.ToolImportIsError ? Pal.CollisionRowBg : Pal.OkBannerBg,
            BorderBrush = vm.ToolImportIsError ? Pal.StatusCollisionRed : Pal.StatusValidGreen,
            BorderThickness = new(1), CornerRadius = new(3), Padding = new(10, 6),
            IsVisible = !string.IsNullOrWhiteSpace(vm.ToolImportStatus),
            Child = new TextBlock
            {
                Name = "DelemV2_ToolImpStatusText",
                Text = vm.ToolImportStatus ?? "", FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold,
                Foreground = vm.ToolImportIsError ? Pal.TextCollisionDark : Pal.TextOkDark, TextWrapping = TextWrapping.Wrap,
            },
        };

        var body = new StackPanel
        {
            Spacing = 10, Margin = new(14, 12),
            Children =
            {
                new TextBlock
                {
                    Text = isVi ? "Hệ thống hỗ trợ nhập profile chày/cối từ JSON (Wila/Promecam/Amada) hoặc biên dạng đóng 2D .DXF; tự động trích xuất hốc cổ ngỗng C-Feature (C-side, C-depth, C-low, C-high), chiều cao làm việc và tồn kho đoạn."
                                : "Supports commercial punch/die JSON (Wila/Promecam/Amada) or closed 2D .DXF contours; automatically extracts Gooseneck C-Feature (C-side, C-depth, C-low, C-high), Working Height, and segment stock.",
                    FontSize = m.SmallFontSize, Foreground = Pal.TextSecondary, TextWrapping = TextWrapping.Wrap,
                },
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { dxfBtn, stlBtn, jsonBtn, browseBtn } },
                statusB,
            },
        };

        var closeBtn = DelemV2Widgets.MakeSoftkey("DelemV2_ToolImpCloseBtn", vm.Localizer["prod.cancel"], m, () => vm.OpenModal(null), SoftkeyTone.Secondary);
        closeBtn.MinWidth = 120;
        var dlg = new Grid { RowDefinitions = new RowDefinitions("40,*,52") };
        var hdrB = new Border { Background = Pal.ModalHeaderBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 0, 0, 1), Padding = new(14, 0), Child = titleTb };
        var ftrB = new Border { Background = Pal.ModalFooterBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 1, 0, 0), Padding = new(10, 6), Child = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { closeBtn } } };
        Grid.SetRow(hdrB, 0); Grid.SetRow(body, 1); Grid.SetRow(ftrB, 2);
        dlg.Children.Add(hdrB); dlg.Children.Add(body); dlg.Children.Add(ftrB);

        return new Border
        {
            Name = "DelemV2_ToolImportModal", Background = Pal.ModalBackdropBg, Padding = new(24),
            Child = new Border
            {
                MaxWidth = 780, MaxHeight = 360, Background = Pal.ModalSurfaceBg,
                BorderBrush = Pal.Brush(0x64, 0x74, 0x8B), BorderThickness = new(2), CornerRadius = new(4), Child = dlg,
            },
        };
    }
}
