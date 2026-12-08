using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Features.DelemSystem;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemToolAndSeq;

/// <summary>
/// Interactive <c>Tool Picker</c> modal (<c>DM04 / DM05 / DM03</c>, <c>TOOLING-U7</c>):
/// displays Top-3 collision-fix suggestions, full Green (<c>SAFE_SAME_SETUP</c>) /
/// Yellow (<c>NEEDS_RISER_OR_NEW_SETUP</c>) / Red (<c>BLOCKED</c>) scored catalog table,
/// and live 2D <c>ProfileContour2D</c> preview with 1-click live station override &amp; 3D update.
/// </summary>
public static class DmToolPickerModalView
{
    private static readonly IBrush YellowBg = Pal.Brush(0xFE, 0xF9, 0xC3);
    private static readonly IBrush YellowBorder = Pal.Brush(0xCA, 0x8A, 0x04);
    private static readonly IBrush YellowFg = Pal.Brush(0x85, 0x4D, 0x0E);

    public static Control Build(DelemShellViewModel vm)
    {
        var m = vm.Metrics;
        bool isVi = vm.Localizer.IsVi;
        var data = vm.ActiveToolCandidates;
        bool isDie = string.Equals(vm.ToolPickerKind, "DIE", StringComparison.OrdinalIgnoreCase);
        var all = data?.AllCandidates ?? [];
        var top3 = data?.TopSuggestions ?? [];
        var previewCand = all.FirstOrDefault(c => string.Equals(c.ToolId, vm.ToolPickerPreviewToolId, StringComparison.OrdinalIgnoreCase))
            ?? top3.FirstOrDefault() ?? all.FirstOrDefault();
        var previewTool = previewCand is not null ? vm.FindCatalogTool(previewCand.ToolId) : null;

        var hdr = BuildHeader(vm, m, isVi, isDie, data);
        var topStrip = BuildTopSuggestionsStrip(vm, m, isVi, top3);
        var table = BuildCandidateList(vm, m, isVi, all, previewCand?.ToolId);
        var side = BuildPreviewPanel(vm, m, isVi, previewCand, previewTool);

        var leftCol = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        Grid.SetRow(topStrip, 0); Grid.SetRow(table, 1);
        leftCol.Children.Add(topStrip); leftCol.Children.Add(table);

        var mid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,240"), Margin = new(10, 8) };
        Grid.SetColumn(leftCol, 0); Grid.SetColumn(side, 1);
        mid.Children.Add(leftCol); mid.Children.Add(side);

        var footer = BuildFooter(vm, m, isVi, previewCand);
        var dlg = new Grid { RowDefinitions = new RowDefinitions("44,*,50") };
        Grid.SetRow(hdr, 0); Grid.SetRow(mid, 1); Grid.SetRow(footer, 2);
        dlg.Children.Add(hdr); dlg.Children.Add(mid); dlg.Children.Add(footer);

        return new Border
        {
            Name = "DelemV2_ToolPickerModal", Background = Pal.ModalBackdropBg, Padding = new(18),
            Child = new Border
            {
                MaxWidth = 1160, MaxHeight = 640, Background = Pal.ModalSurfaceBg,
                BorderBrush = Pal.DelemDarkBlue, BorderThickness = new(2), CornerRadius = new(4), Child = dlg,
            },
        };
    }

    private static Border BuildHeader(
        DelemShellViewModel vm, DelemViewportMetrics m, bool isVi, bool isDie, StepToolCandidatesResultDto? data)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        string title = isVi
            ? $"Chọn Dao/Cối Bước {data?.StepNumber ?? vm.CurrentBend.Step} · Ref Shut-H={data?.ReferenceShutHeightMm ?? 180:F0} mm · Hiện tại: {data?.CurrentToolId ?? "—"}"
            : $"Tool Picker Step {data?.StepNumber ?? vm.CurrentBend.Step} · Ref Shut-H={data?.ReferenceShutHeightMm ?? 180:F0} mm · Current: {data?.CurrentToolId ?? "—"}";
        var tb = new TextBlock { Text = title, FontSize = m.SmallFontSize + 0.5, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var pTab = MakeTabBtn("DelemV2_ToolPickPunchTab", isVi ? $"Chày ({vm.CatalogPunches.Count})" : $"Punches ({vm.CatalogPunches.Count})", !isDie, m, () => _ = vm.OpenToolPickerAsync("PUNCH", vm.ToolPickerStationOverride));
        var dTab = MakeTabBtn("DelemV2_ToolPickDieTab", isVi ? $"Cối ({vm.CatalogDies.Count})" : $"Dies ({vm.CatalogDies.Count})", isDie, m, () => _ = vm.OpenToolPickerAsync("DIE", vm.ToolPickerStationOverride));
        pTab.Margin = new(8, 4, 4, 4); dTab.Margin = new(0, 4, 0, 4);
        Grid.SetColumn(tb, 0); Grid.SetColumn(pTab, 1); Grid.SetColumn(dTab, 2);
        g.Children.Add(tb); g.Children.Add(pTab); g.Children.Add(dTab);
        return new Border { Background = Pal.ModalHeaderBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 0, 0, 1), Padding = new(12, 0), Child = g };
    }

    private static Control BuildTopSuggestionsStrip(
        DelemShellViewModel vm, DelemViewportMetrics m, bool isVi, IReadOnlyList<ToolCandidateScoreDto> top3)
    {
        var wrap = new StackPanel { Spacing = 4, Margin = new(0, 0, 8, 8) };
        wrap.Children.Add(new TextBlock
        {
            Text = isVi ? "★ TOP-3 GỢI Ý SỬA VA CHẠM & TỐI ƯU (Bấm để áp dụng ngay)" : "★ TOP-3 COLLISION-FIX & OPTIMAL SUGGESTIONS (Click to apply)",
            FontSize = m.SmallFontSize - 0.5, FontWeight = FontWeight.Bold, Foreground = Pal.DelemDarkBlue,
        });
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*") };
        for (int i = 0; i < Math.Min(3, top3.Count); i++)
        {
            var c = top3[i];
            var (bg, brd, fg, badge) = StatusStyle(c.Status, isVi);
            string extra = c.SuggestedRiserId is { Length: > 0 } ? $" + {c.SuggestedRiserId}" : (c.SuggestedRiserId == "" ? " - Riser" : (c.RecommendedFlip ? " · FLIP" : ""));
            var sp = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    new TextBlock { Text = $"#{i + 1} {badge} · {c.ToolId}", FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = fg, TextTrimming = TextTrimming.CharacterEllipsis },
                    new TextBlock { Text = $"{c.Shape} H={c.WorkingHeightMm:F0}{extra} · {c.RequiredLoadKnPerM:F0}/{c.MaxLoadKnPerM:F0}kN", FontSize = 9.8, FontFamily = Pal.MonoFont, Foreground = Pal.TextPrimary, TextTrimming = TextTrimming.CharacterEllipsis },
                    new TextBlock { Text = c.ReasonDetail, FontSize = 9.5, Foreground = fg, TextTrimming = TextTrimming.CharacterEllipsis },
                },
            };
            var cardBtn = new Button
            {
                Name = $"DelemV2_ToolPickTop_{i}", Theme = IndustrialControlThemes.TileButton,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = bg, BorderBrush = brd, BorderThickness = new(1.5), CornerRadius = new(3),
                Padding = new(7, 5), Margin = new(i == 0 ? 0 : 4, 0, 0, 0), Content = sp,
            };
            var cap = c;
            cardBtn.Click += (_, _) => _ = vm.ApplyToolPickerCandidateAsync(cap);
            Grid.SetColumn(cardBtn, i); grid.Children.Add(cardBtn);
        }
        wrap.Children.Add(grid);
        return wrap;
    }

    private static Control BuildCandidateList(
        DelemShellViewModel vm, DelemViewportMetrics m, bool isVi, IReadOnlyList<ToolCandidateScoreDto> all, string? previewId)
    {
        const string cols = "0.58*,2.08*,0.98*,0.66*,0.84*,3.16*";
        var header = MakePickerHeader(cols, ["Status", "Tool ID", "Shape", "H / Δ", "Load kN/m", "Diagnosis / Riser"], m);

        var rows = new StackPanel();
        for (int i = 0; i < all.Count; i++)
        {
            var c = all[i];
            bool isSel = string.Equals(c.ToolId, previewId, StringComparison.OrdinalIgnoreCase);
            var (bg, _, fg, badge) = StatusStyle(c.Status, isVi);
            var rowBg = isSel ? Pal.DelemBlue : bg;
            var rowFg = isSel ? Pal.TextWhite : fg;
            string hDelta = $"{c.WorkingHeightMm:F0} ({c.ShutHeightDeltaMm:+0;-0;0})";
            string[] cells = [badge, c.ToolId, c.Shape, hDelta, $"{c.RequiredLoadKnPerM:F0}/{c.MaxLoadKnPerM:F0}", c.ReasonDetail];
            var g = MakePickerCells(cols, cells, rowFg, isSel || c.Status == ToolCandidateScoreDto.StatusBlocked, m);
            var btn = new Button
            {
                Name = $"DelemV2_ToolPickRow_{i}", Theme = IndustrialControlThemes.TileButton, MinHeight = 32,
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = rowBg, BorderBrush = Pal.BorderRow, BorderThickness = new(0, 0, 0, 1), Padding = new(0), Content = g,
            };
            var cap = c;
            btn.Click += (_, _) => { vm.ToolPickerPreviewToolId = cap.ToolId; vm.RaiseChanged(); };
            btn.DoubleTapped += (_, _) => _ = vm.ApplyToolPickerCandidateAsync(cap);
            rows.Children.Add(btn);
        }
        var scroll = new ScrollViewer
        {
            Name = "DelemV2_ToolPickScroll",
            AllowAutoHide = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = rows,
        };
        var wrap = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        Grid.SetRow(header, 0); Grid.SetRow(scroll, 1);
        wrap.Children.Add(header); wrap.Children.Add(scroll);
        return new Border
        {
            Margin = new(0, 0, 8, 0), BorderBrush = Pal.BorderSubtle, BorderThickness = new(1),
            Child = wrap,
        };
    }

    private static Border MakePickerHeader(string colSpec, string[] cols, DelemViewportMetrics m)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(colSpec) };
        double fontSize = Math.Max(10.5, m.SmallFontSize - 0.5);
        for (int i = 0; i < cols.Length; i++)
        {
            var tb = new TextBlock
            {
                Text = cols[i], FontSize = fontSize, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary,
                Margin = new Thickness(5, 5), VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis,
            };
            Grid.SetColumn(tb, i); g.Children.Add(tb);
        }
        return new Border
        {
            Background = Pal.TableHeaderBg, BorderBrush = Pal.BorderSubtle,
            BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 0, 16, 0), Child = g,
        };
    }

    private static Grid MakePickerCells(string colSpec, string[] cells, IBrush fg, bool bold, DelemViewportMetrics m)
    {
        var g = new Grid { ColumnDefinitions = new ColumnDefinitions(colSpec) };
        double fontSize = Math.Max(10.5, m.SmallFontSize - 0.5);
        for (int i = 0; i < cells.Length; i++)
        {
            var tb = new TextBlock
            {
                Text = cells[i], FontSize = fontSize,
                FontWeight = bold || i == 0 ? FontWeight.Bold : FontWeight.Normal,
                Foreground = fg, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = i == cells.Length - 1 ? new Thickness(5, 4, 10, 4) : new Thickness(5, 4),
            };
            Grid.SetColumn(tb, i);
            g.Children.Add(tb);
        }
        return g;
    }

    private static Border BuildPreviewPanel(
        DelemShellViewModel vm, DelemViewportMetrics m, bool isVi, ToolCandidateScoreDto? cand, ToolCatalogEntryDto? tool)
    {
        var sp = new StackPanel { Spacing = 6 };
        sp.Children.Add(DelemV2Widgets.MakeGroupTitle(cand is not null ? $"Preview: {cand.ToolId}" : "2D Preview", m));
        int stNum = vm.ToolPickerStationOverride ?? vm.CurrentBend.Station;
        var curSt = vm.PlannedStations.FirstOrDefault(s => s.StationNumber == stNum);
        var holder = cand?.Kind == "PUNCH" ? vm.FindCatalogHolder(curSt is not null ? curSt.HolderId : null) : null;
        string? effRiserId = cand?.SuggestedRiserId is null ? curSt?.RiserId : (cand.SuggestedRiserId.Length == 0 ? null : cand.SuggestedRiserId);
        var riser = !string.IsNullOrWhiteSpace(effRiserId) ? vm.FindCatalogDieRiser(effRiserId) : null;
        sp.Children.Add(new Border
        {
            BorderBrush = Pal.BorderSubtle, BorderThickness = new(1),
            Child = Dm09ToolContourHelper.BuildContourCanvas(tool, 224, 185, cand?.RecommendedFlip ?? false, holder, riser),
        });
        if (cand is not null)
        {
            var (bg, brd, fg, badge) = StatusStyle(cand.Status, isVi);
            sp.Children.Add(new Border
            {
                Background = bg, BorderBrush = brd, BorderThickness = new(1), CornerRadius = new(3), Padding = new(7, 5),
                Child = new TextBlock { Text = $"{badge}: {cand.ReasonDetail}", FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = fg, TextWrapping = TextWrapping.Wrap },
            });
        }
        if (tool is not null) sp.Children.Add(Dm09ToolContourHelper.BuildToolMetadataCard(tool, m, isVi));
        return new Border
        {
            Background = Pal.PanelSideBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Padding = new(8),
            Child = new ScrollViewer { Content = sp },
        };
    }

    private static Border BuildFooter(DelemShellViewModel vm, DelemViewportMetrics m, bool isVi, ToolCandidateScoreDto? selected)
    {
        var applyBtn = DelemV2Widgets.MakeSoftkey("DelemV2_ToolPickApplyBtn",
            isVi ? "Áp dụng Dao này ✓" : "Apply Selected Tool ✓", m,
            () => { if (selected is not null) _ = vm.ApplyToolPickerCandidateAsync(selected); },
            SoftkeyTone.Primary);
        applyBtn.MinWidth = 170;
        var closeBtn = DelemV2Widgets.MakeSoftkey("DelemV2_ToolPickCloseBtn", vm.Localizer["prod.cancel"], m, () => vm.OpenModal(null), SoftkeyTone.Secondary);
        closeBtn.MinWidth = 110;
        return new Border
        {
            Background = Pal.ModalFooterBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 1, 0, 0), Padding = new(10, 6),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Children = { applyBtn, closeBtn } },
        };
    }

    private static Button MakeTabBtn(string name, string text, bool active, DelemViewportMetrics m, Action onClick)
    {
        var b = new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton, MinHeight = 32, Padding = new(12, 4),
            Background = active ? Pal.DelemBlue : Pal.SoftkeySecondaryBg, BorderBrush = Pal.DelemDarkBlue, BorderThickness = new(1), CornerRadius = new(3),
            Content = new TextBlock { Text = text, FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold, Foreground = active ? Pal.TextWhite : Pal.TextPrimary },
        };
        b.Click += (_, _) => onClick();
        return b;
    }

    private static (IBrush Bg, IBrush Border, IBrush Fg, string Badge) StatusStyle(string status, bool isVi) => status switch
    {
        ToolCandidateScoreDto.StatusSafeSameSetup => (Pal.OkBannerBg, Pal.StatusValidGreen, Pal.TextOkDark, isVi ? "XANH ✓" : "GREEN ✓"),
        ToolCandidateScoreDto.StatusNeedsRiserOrNewSetup => (YellowBg, YellowBorder, YellowFg, isVi ? "VÀNG ⚠" : "WARN ⚠"),
        _ => (Pal.CollisionRowBg, Pal.StatusCollisionRed, Pal.TextCollisionDark, isVi ? "ĐỎ ✕" : "RED ✕"),
    };
}
