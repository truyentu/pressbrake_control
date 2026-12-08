using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Features.DelemCad;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;
using PolyShape = Avalonia.Controls.Shapes.Polygon;
using LineShape = Avalonia.Controls.Shapes.Line;

namespace Pressbrake.Hmi.Avalonia.Features.DelemToolAndSeq;

/// <summary>
/// <c>UP-02</c> / <c>BS-F02</c>: Interactive Bend Sequence Mosaic Overview modal displaying
/// distinct per-step 3D thumbnail cards for ALL steps <c>1..N</c> (<c>11/11</c>), supporting
/// arbitrary two-step <c>Swap A ↔ B</c>, <c>Move ◀/▶</c>, <c>Swap 5 ↔ 6</c>, and <c>Flip Part</c>
/// synchronized via <c>ReorderBendSequence</c> IPC (<c>GB-03</c>).
/// </summary>
public static class Dm04SequenceMosaicModalView
{
    public static Control Build(DelemShellViewModel vm)
    {
        var m = vm.Metrics;
        var loc = vm.Localizer;
        bool isVi = loc.IsVi;
        bool allClear = !vm.AnyStepCollision;
        int firstCol = vm.Bends.FirstOrDefault(b => b.HasCollision)?.Step ?? 0;

        var hdr = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var t1 = new TextBlock
        {
            Text = loc["seq.mosaicTitle"], FontSize = m.BaseFontSize, FontWeight = FontWeight.Bold,
            Foreground = Pal.TextPrimary, VerticalAlignment = VerticalAlignment.Center,
        };
        var t2 = new TextBlock
        {
            Name = "DelemV2_MosaicStatusBadge",
            Text = allClear ? $"{vm.Bends.Count}/{vm.Bends.Count} VALID ✓" : $"STEP {firstCol} COLLISION !",
            FontSize = m.BaseFontSize, FontWeight = FontWeight.ExtraBold,
            Foreground = allClear ? Pal.StatusValidGreen : Pal.StatusCollisionRed, VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(t1, 0); Grid.SetColumn(t2, 1); hdr.Children.Add(t1); hdr.Children.Add(t2);

        int cols = Math.Clamp(vm.Bends.Count, 2, m.IsCompactStack ? 3 : 4);
        var grid = new UniformGrid { Name = "DelemV2_MosaicCardGrid", Columns = cols, VerticalAlignment = VerticalAlignment.Top };
        var foilTree = vm.FoilSim.HasImportedRealStep ? vm.FoilSim.ActiveFoilTree : null;
        double thumbW = vm.Bends.Count <= 4 ? (m.IsCompactStack ? 240 : 320) : (m.IsCompactStack ? 190 : 230);
        double thumbH = vm.Bends.Count <= 4 ? (m.IsCompactStack ? 148 : 190) : (m.IsCompactStack ? 76 : 96);
        for (int i = 0; i < vm.Bends.Count; i++)
        {
            int cap = i;
            var b = vm.Bends[i];
            bool sel = i == vm.SelectedBendIndex;
            bool swapPin = vm.MosaicSwapSourceIndex == i;
            bool col = b.HasCollision;

            var cardHdr = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new(0, 0, 0, 2) };
            var lTb = new TextBlock
            {
                Text = $"#{b.Step} (B{b.OrigCrease} · S{b.Station} · {b.HorizontalMirrorTag})",
                FontSize = 11.0, FontWeight = FontWeight.Bold, Foreground = Pal.TextPrimary,
            };
            var rTb = new TextBlock
            {
                Text = swapPin ? "SWAP A ⇄" : (col ? "COLLISION !" : "OK ✓"),
                FontSize = 10.8, FontWeight = FontWeight.ExtraBold,
                Foreground = swapPin ? Pal.DelemBlue : (col ? Pal.StatusCollisionRed : Pal.StatusValidGreen),
            };
            Grid.SetColumn(lTb, 0); Grid.SetColumn(rTb, 1); cardHdr.Children.Add(lTb); cardHdr.Children.Add(rTb);

            Control mini = foilTree is { Flanges.Count: > 0 }
                ? BuildRealFoilStepThumbnail(vm, foilTree, i, thumbW, thumbH)
                : BuildStepThumbnailCanvas(b, i, vm.PartFlipped, m.IsCompactStack);
            var metaTb = new TextBlock
            {
                Text = col && !string.IsNullOrWhiteSpace(b.CollisionDetail)
                    ? b.CollisionDetail!
                    : $"α={b.AngleDeg:F0}° · X={vm.FormatLen(b.X1Mm, "F1")}/{vm.FormatLen(b.X2Mm, "F1")} · R={vm.FormatLen(b.R1Mm, "F0")}{(b.RetractEnabled ? " · X-RET" : "")}",
                FontSize = 10.0, Foreground = col ? Pal.TextCollisionDark : Pal.TextSecondary,
                Margin = new(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis,
            };

            var cardBtn = new Button
            {
                Name = $"DelemV2_MosaicCard_{i + 1}",
                Theme = IndustrialControlThemes.TileButton,
                Margin = new(3), Padding = new(6, 4),
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
                Background = col ? Pal.CollisionRowBg : (swapPin ? Pal.SettingBarSelectedBg : (sel ? Pal.InfoBannerBg : Pal.WorkspaceBg)),
                BorderBrush = col ? Pal.StatusCollisionRed : (swapPin ? Pal.StatusWarnAmber : (sel ? Pal.DelemBlue : Pal.BorderSubtle)),
                BorderThickness = new(2), CornerRadius = new(3),
                Content = new StackPanel { Children = { cardHdr, mini, metaTb } },
            };
            cardBtn.Click += (_, _) =>
            {
                if (vm.MosaicSwapSourceIndex is not null) vm.ToggleMosaicCardSwap(cap);
                else vm.SelectBend(cap);
            };
            grid.Children.Add(cardBtn);
        }

        string markLabel = vm.MosaicSwapSourceIndex is int pinned
            ? (isVi ? $"Chọn đích cho #{pinned + 1}..." : $"Tap target for #{pinned + 1}...")
            : (isVi ? $"Đổi chỗ #{vm.CurrentBend.Step} ⇄ ..." : $"Swap #{vm.CurrentBend.Step} ⇄ ...");
        var markSwapBtn = DelemV2Widgets.MakeSoftkey(
            "DelemV2_MosaicMarkSwapBtn", markLabel, m, () => vm.ToggleMosaicCardSwap(vm.SelectedBendIndex), SoftkeyTone.Secondary);
        var movePrevBtn = DelemV2Widgets.MakeSoftkey(
            "DelemV2_MosaicMovePrevBtn", "◀ Move", m, () => vm.MoveBendStep(vm.CurrentBend.Step, Math.Max(1, vm.CurrentBend.Step - 1)), SoftkeyTone.Secondary);
        var moveNextBtn = DelemV2Widgets.MakeSoftkey(
            "DelemV2_MosaicMoveNextBtn", "Move ▶", m, () => vm.MoveBendStep(vm.CurrentBend.Step, Math.Min(vm.Bends.Count, vm.CurrentBend.Step + 1)), SoftkeyTone.Secondary);
        bool useLegacySwap56 = !vm.FoilSim.HasImportedRealStep && vm.Bends.Count >= 6;
        var swapBtn = useLegacySwap56
            ? DelemV2Widgets.MakeSoftkey("DelemV2_MosaicSwap56Btn", loc["seq.swap56"], m, vm.ResolveSequenceViaSwap56, SoftkeyTone.Upgrade)
            : DelemV2Widgets.MakeSoftkey("DelemV2_MosaicAutoSeqBtn", isVi ? "Tính tự động (CAM)" : "Auto Sequence (CAM)", m, vm.TriggerComputeCamSequence, SoftkeyTone.Upgrade);
        var mirrorBtn = DelemV2Widgets.MakeSoftkey("DelemV2_MosaicMirrorBtn", loc["seq.mirror"], m, () => vm.ToggleStepHorizontalMirror(vm.SelectedBendIndex), SoftkeyTone.Primary);
        var stBtn = DelemV2Widgets.MakeSoftkey("DelemV2_MosaicStationBtn", loc["seq.chgStation"], m, () => vm.CycleStepStation(vm.SelectedBendIndex), SoftkeyTone.Secondary);
        var flipBtn = DelemV2Widgets.MakeSoftkey("DelemV2_MosaicFlipBtn", loc["seq.flipPart"], m, vm.ToggleFlipPart);
        var closeBtn = DelemV2Widgets.MakeSoftkey("DelemV2_MosaicCloseBtn", loc["seq.closeModal"], m, () => vm.OpenModal(null), SoftkeyTone.Secondary);

        markSwapBtn.MinWidth = 126; movePrevBtn.MinWidth = 74; moveNextBtn.MinWidth = 74;
        swapBtn.MinWidth = 152; mirrorBtn.MinWidth = 128; stBtn.MinWidth = 112; flipBtn.MinWidth = 132; closeBtn.MinWidth = 108;

        var ftr = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 5, HorizontalAlignment = HorizontalAlignment.Right,
            Children = { markSwapBtn, movePrevBtn, moveNextBtn, mirrorBtn, stBtn, swapBtn, flipBtn, closeBtn },
        };

        var dlg = new Grid { RowDefinitions = new RowDefinitions("38,*,54") };
        var hdrB = new Border { Background = Pal.ModalHeaderBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 0, 0, 1), Padding = new(14, 0), Child = hdr };
        var bodyB = new Border { Background = Pal.Canvas3dBg, Padding = new(8, 6), Child = new ScrollViewer { Content = grid } };
        var ftrB = new Border { Background = Pal.ModalFooterBg, BorderBrush = Pal.BorderSubtle, BorderThickness = new(0, 1, 0, 0), Padding = new(10, 6), Child = ftr };
        Grid.SetRow(hdrB, 0); Grid.SetRow(bodyB, 1); Grid.SetRow(ftrB, 2);
        dlg.Children.Add(hdrB); dlg.Children.Add(bodyB); dlg.Children.Add(ftrB);

        return new Border
        {
            Name = "DelemV2_SequenceMosaicModal",
            Background = Pal.ModalBackdropBg, Padding = new(18, 10),
            Child = new Border
            {
                MaxWidth = 1260, MaxHeight = 720, Background = Pal.ModalSurfaceBg,
                BorderBrush = Pal.Brush(0x64, 0x74, 0x8B), BorderThickness = new(2), CornerRadius = new(4), Child = dlg,
            },
        };
    }

    private static Border BuildRealFoilStepThumbnail(
        DelemShellViewModel vm, FoilHingeTreeDto ft, int stepIdx, double width, double height)
    {
        var angles = new Dictionary<string, double>(StringComparer.Ordinal);
        string? activeBendId = null;
        for (int k = 0; k <= stepIdx && k < vm.Bends.Count; k++)
        {
            var bk = vm.Bends[k];
            string bid = $"B{bk.OrigCrease}";
            var h = ft.Hinges.FirstOrDefault(x => string.Equals(x.BendId, bid, StringComparison.Ordinal))
                ?? ft.Hinges.ElementAtOrDefault(Math.Clamp(k, 0, Math.Max(0, ft.Hinges.Count - 1)));
            if (h is null) continue;
            angles[h.BendId] = h.TargetDeflectionThetaDeg;
            if (k == stepIdx) activeBendId = h.BendId;
        }
        var cur = vm.Bends[stepIdx];
        int? colFlange = cur.HasCollision
            ? (vm.ActiveCamPlan?.Steps.ElementAtOrDefault(stepIdx)?.Diagnostic?.CollidingFlangeId
                ?? (vm.FoilSim.ActiveDiagnostic?.StepIndex == cur.Step ? vm.FoilSim.ActiveDiagnostic.CollidingFlangeId : null))
            : null;
        double yaw = (cur.FlipPart ^ vm.PartFlipped) ? 146.0 : -34.0;
        var canvas = Dm02FlatAnd3DCanvasRenderer.RenderFoil3DPreview(ft, angles, activeBendId, colFlange, yaw, 24.0, width, height);
        canvas.HorizontalAlignment = HorizontalAlignment.Center;
        return new Border
        {
            Name = $"DelemV2_MosaicFoilPreview_{stepIdx + 1}",
            Background = cur.HasCollision ? Pal.CollisionRowBg : Pal.Brush(0xE2, 0xE8, 0xF0),
            CornerRadius = new(2), ClipToBounds = true, Child = canvas,
        };
    }

    private static Canvas BuildStepThumbnailCanvas(DelemBendRow b, int stepIdx, bool globalFlip, bool compact)
    {
        double h = compact ? 68 : 80;
        var mini = new Canvas { Width = 200, Height = h, Background = Pal.Brush(0xE2, 0xE8, 0xF0), ClipToBounds = true };
        double stShift = (b.Station - 2) * 26.0;
        bool flipped = b.FlipPart ^ globalFlip;
        double dir = flipped ? -1.0 : 1.0;
        double span = Math.Clamp(b.LenMm * 0.36, 22.0, 56.0);
        double rise = b.AngleDeg > 110.0 ? 14.0 : 26.0;
        double cx = 100.0 + stShift;

        mini.Children.Add(new PolyShape { Points = [new(12, h), new(188, h * 0.34), new(200, h * 0.42), new(200, h)], Fill = Pal.Brush(0x2B, 0x4C, 0x7E) });
        mini.Children.Add(new PolyShape
        {
            Points = [new(cx - 18, 0), new(cx + 20, 0), new(cx + 16, h * 0.48), new(cx, h * 0.64), new(cx - 16, h * 0.56)],
            Fill = Pal.Brush(0x64, 0x74, 0x8B), Opacity = 0.72,
        });

        mini.Children.Add(new PolyShape
        {
            Points = [new(cx - span * dir, h * 0.72), new(cx, h * 0.54), new(cx + 38, h * 0.74), new(cx + 38 - span * dir, h * 0.90)],
            Fill = Pal.Brush(0xCF, 0xA4, 0x6E), Stroke = Pal.Brush(0x6D, 0x4C, 0x29), StrokeThickness = 1,
        });
        mini.Children.Add(new PolyShape
        {
            Points = [new(cx, h * 0.54), new(cx + 18 * dir, h * 0.54 - rise), new(cx + 38 + 18 * dir, h * 0.74 - rise), new(cx + 38, h * 0.74)],
            Fill = Pal.Brush(0xAD, 0x82, 0x51), Stroke = Pal.Brush(0x5C, 0x3D, 0x1E), StrokeThickness = 1,
        });

        int doneCount = Math.Min(3, stepIdx);
        for (int k = 0; k < doneCount; k++)
        {
            double off = (k + 1) * 9.0 * dir;
            mini.Children.Add(new LineShape
            {
                StartPoint = new(cx - off, h * 0.58 + k * 3), EndPoint = new(cx + 30 - off, h * 0.76 + k * 3),
                Stroke = Pal.CreaseDoneTeal, StrokeThickness = 2,
            });
        }

        mini.Children.Add(new LineShape
        {
            StartPoint = new(cx, h * 0.54), EndPoint = new(cx + 38, h * 0.74),
            Stroke = b.HasCollision ? Pal.StatusCollisionRed : Pal.CreaseActiveOrange, StrokeThickness = 3.2,
        });
        if (b.HasCollision)
            mini.Children.Add(new PolyShape
            {
                Points = [new(cx - 6, h * 0.18), new(cx + 22, h * 0.12), new(cx + 24, h * 0.44), new(cx - 4, h * 0.48)],
                Fill = Pal.Brush(0xEF, 0x44, 0x44), Opacity = 0.62,
            });
        return mini;
    }
}
