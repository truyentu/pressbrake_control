using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Shell.DelemV2;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemProduction;

/// <summary>
/// Real CNC-U6 Physics visual helpers for <c>DM05-PROG-NUM</c> (Air-Bending Vorkov/De Vin metrics,
/// <c>DIE_BOTTOMING_INTERLOCK</c> banner with one-click recommended die swap, DFM &amp; Cycle Time)
/// and shared 6-Phase Cycle Control Strip for <c>DM06-AUTO</c> &amp; <c>DM07-MANUAL</c>.
/// </summary>
public static class Dm05PhysicsPanelHelper
{
    public static Control? BuildInterlockBanner(DelemShellViewModel vm, DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var sp = vm.CurrentStepPhysics;
        if (sp is null || (!sp.DieBottomingInterlock && !sp.TonnageOverloadLock && !sp.PunchAngleCollision && !sp.ElasticOnlyUnload))
            return null;

        bool isVi = loc.IsVi;
        string msg = sp.DieBottomingInterlock
            ? (isVi
                ? $"⚠ KHÓA ĐỤNG ĐÁY CỐI (DIE_BOTTOMING_INTERLOCK): α_d={sp.DieAngleDeg:F1}° ≥ β_load={sp.LoadedAngleBetaDeg:F2}° — Đổi cối góc nhỏ hơn!"
                : $"⚠ DIE_BOTTOMING_INTERLOCK: α_d={sp.DieAngleDeg:F1}° ≥ β_load={sp.LoadedAngleBetaDeg:F2}° — Switch to acute/85° die!")
            : sp.TonnageOverloadLock
                ? (isVi
                    ? $"⚠ QUÁ TẢI LỰC ĐỈNH F_peak={sp.ForcePeakStrokeKn:F1} kN ({sp.LoadPerMeterKnPerM:F0} kN/m) — TONNAGE_OVERLOAD_LOCK!"
                    : $"⚠ TONNAGE_OVERLOAD_LOCK: Peak {sp.ForcePeakStrokeKn:F1} kN ({sp.LoadPerMeterKnPerM:F0} kN/m) exceeds limit!")
                : sp.PunchAngleCollision
                    ? (isVi
                        ? $"⚠ KHÓA CHÀY ĐỤNG CẠNH (PUNCH_ANGLE_COLLISION): α_p={sp.PunchAngleDeg:F1}° ≥ β_load={sp.LoadedAngleBetaDeg:F2}° — Đổi chày góc nhọn hơn!"
                        : $"⚠ PUNCH_ANGLE_COLLISION: α_p={sp.PunchAngleDeg:F1}° ≥ β_load={sp.LoadedAngleBetaDeg:F2}° — Switch to narrower punch!")
                    : sp.ElasticOnlyUnload
                        ? (isVi ? "⚠ ĐÀN HỒI HOÀN TOÀN (ELASTIC_ONLY_UNLOAD): β' ≥ 180° — Không thể uốn dẻo!" : "⚠ ELASTIC_ONLY_UNLOAD: β' ≥ 180° — Pure elastic rebound!")
                        : (sp.SafetyWarnings.FirstOrDefault() ?? "PHYSICS_INTERLOCK_ACTIVE");

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var tb = new TextBlock
        {
            Text = msg, FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold,
            Foreground = Pal.TextCollisionDark, VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 8, 0),
        };
        Grid.SetColumn(tb, 0);
        grid.Children.Add(tb);

        if (sp.DieBottomingInterlock && !string.IsNullOrWhiteSpace(sp.RecommendedDieId))
        {
            string recId = sp.RecommendedDieId!;
            string recLbl = isVi ? $"Đổi → {sp.RecommendedDieName ?? recId}" : $"Switch → {sp.RecommendedDieName ?? recId}";
            var btn = new Button
            {
                Name = "DelemV2_Dm05SwitchDieBtn",
                Theme = IndustrialControlThemes.TileButton,
                MinHeight = Math.Max(30, m.MinTouchPx - 14),
                Padding = new(10, 2),
                Background = Pal.DelemBlue,
                CornerRadius = new(2),
                Content = new TextBlock { Text = recLbl, FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Pal.TextWhite },
            };
            btn.Click += (_, _) => _ = vm.ApplyRecommendedDieViaCoreAsync(recId);
            Grid.SetColumn(btn, 1);
            grid.Children.Add(btn);
        }

        return new Border
        {
            Name = "DelemV2_Dm05InterlockBanner",
            Background = Pal.CollisionRowBg, BorderBrush = Pal.BorderCollision, BorderThickness = new(1),
            CornerRadius = new(3), Padding = new(8, 5), Child = grid,
        };
    }

    public static void AppendRealPhysicsRows(
        StackPanel colL, StackPanel colR, DelemShellViewModel vm, DelemBendRow b, DelemViewportMetrics m, DelemV2Localizer loc)
    {
        var sp = vm.CurrentStepPhysics;
        var sum = vm.ActivePartPhysics;

        string hdrTitle = sum is not null ? $"{loc["phys.hdr"]} · {sum.MaterialCode} t={sum.ThicknessMm:F2}mm" : loc["phys.hdr"];
        colL.Children.Add(DelemV2Widgets.MakeGroupTitle(hdrTitle, m));
        string regimeTxt = sp is not null ? $"{sp.Regime} ({sp.UnitMomentModelUsed})" : "SMALL_RADIUS_3PT (Pending Core)";
        colL.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowRegime", loc["phys.regime"], regimeTxt, "", false, false, m));

        string fBdcTxt = sp is not null ? vm.FormatForce(sp.ForceBdcKn) : vm.FormatForce(b.ForceKn);
        string fPeakTxt = sp is not null ? vm.FormatForce(sp.ForcePeakStrokeKn) : vm.FormatForce(b.ForceKn);
        colL.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowForceBdc", "F_BDC / F_peak", $"{fBdcTxt} / {fPeakTxt}", vm.UnitForce, false, false, m));

        string loadTxt = sp is not null ? $"{sp.LoadPerMeterKnPerM:F1}" : "—";
        colL.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowLoadM", "Load (kN/m)", loadTxt, "kN/m", false, false, m));

        string sbTxt = sp is not null ? $"{sp.PredictedSpringbackDeg:F2}° (β_load={sp.LoadedAngleBetaDeg:F2}°)" : "—";
        colL.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowSpringback", "Springback Δβ", sbTxt, "", false, false, m));

        string sensTxt = sp is not null ? $"{sp.AngleSensitivityDegPerMm:F2}" : "—";
        colL.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowSens", "|∂β/∂d_Y|", sensTxt, "°/mm", false, false, m));

        // Right column: Y1/Y2, Crowning V + Timoshenko δ_max, DFM Score & Cycle Time
        string y1y2Txt = sp is { MachineY1Mm: double y1 }
            ? (sp.MachineY2Mm is double y2 ? $"{vm.FormatLen(y1, "F2")} / {vm.FormatLen(y2, "F2")}" : vm.FormatLen(y1, "F2"))
            : vm.FormatLen(b.YMm, "F2");
        string dyTxt = sp is not null ? $" (d_Y={vm.FormatLen(sp.PunchDepthMm, "F2")})" : "";
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowY1Y2", "Y1 / Y2", y1y2Txt + dyTxt, vm.UnitLen, false, false, m));

        string crownTxt = sp is not null
            ? $"{vm.FormatLen(sp.CrowningTargetMm, "F3")} (δ={vm.FormatLen(sp.BeamDeflectionTotalMm, "F3")})"
            : vm.FormatLen(vm.CrowningMm, "F3");
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowCrown", loc["auto.crown"], crownTxt, vm.UnitLen, false, false, m));

        string dfmTxt = sum is not null
            ? $"{sum.DfmEffort.DfmScore0To100}/100 · {sum.DfmEffort.EstimatedBendTimeSec:F1}s"
            : $"— · {vm.EffectiveCycleTimeSec:F1}s";
        colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowDfm", "DFM / Cycle", dfmTxt, "", false, false, m));

        if (sum is not null)
            colR.Children.Add(DelemV2Widgets.MakeParamRow("DelemV2_ProgRowBdt", "Shop BDT", sum.BdtSourceSummary, "", false, false, m));

        if (sum is { BumpPlans.Count: > 0 })
        {
            var bp = sum.BumpPlans[0];
            colR.Children.Add(DelemV2Widgets.MakeParamRow(
                "DelemV2_ProgRowBumpPlan", "Bump / Step",
                $"N={bp.HitCountN} · Δθ={bp.StepAngleThetaDeg:F2}° · p={bp.ChordPitchMm:F1}mm · sag={bp.ActualSagittaErrMm:F3}mm · ΣΔβ={bp.CumulativeSpringbackDeg:F1}°",
                "", false, false, m));
        }
        if (sum is { HemPlans.Count: > 0 })
        {
            var hp = sum.HemPlans[0];
            colR.Children.Add(DelemV2Widgets.MakeParamRow(
                "DelemV2_ProgRowHemPlan", "2-Stage Hem",
                $"{hp.HemKind}: Pre {hp.PreBendIncludedBetaDeg:F0}°→h={hp.FlattenCloseHeightMm:F1}mm · F={hp.EstimatedHemForceKn:F0}kN · BA={hp.FlatBendAllowanceMm:F2}/BD={hp.FlatBendDeductionMm:F2}",
                "", false, false, m));
        }
    }

    public static Border BuildSixPhaseStrip(DelemShellViewModel vm, DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var root = new StackPanel { Spacing = 4 };
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto") };
        var lbl = new TextBlock
        {
            Name = "DelemV2_SixPhaseStatusText", FontSize = m.SmallFontSize - 0.2, FontWeight = FontWeight.Bold,
            Foreground = Pal.DelemDarkBlue, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis, Margin = new(0, 0, 6, 0),
        };
        var playLbl = new TextBlock { FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = Pal.TextWhite };
        var playBtn = new Button
        {
            Name = "DelemV2_SixPhasePlayBtn", Theme = IndustrialControlThemes.TileButton,
            MinHeight = Math.Max(28, m.MinTouchPx - 16), Padding = new(8, 2), Margin = new(3, 0, 0, 0),
            CornerRadius = new(2), Content = playLbl,
        };
        playBtn.Click += (_, _) => { if (vm.SixPhase.IsRunning) vm.SixPhase.Stop(); else vm.TriggerSixPhaseCycle(); };
        var stepBtn = MakeMiniBtn("DelemV2_SixPhaseStepBtn", isVi ? "Bước pha →" : "Step Phase →", Pal.UpgradeTeal, m, vm.StepSixPhaseCycle);
        var rstBtn = MakeMiniBtn("DelemV2_SixPhaseResetBtn", "TDC", Pal.Brush(0x52, 0x60, 0x6D), m, () => { vm.SixPhase.ResetToIdle(); vm.SyncFoilFrameToCurrentBend(); vm.RaiseChanged(); });

        Grid.SetColumn(lbl, 0); Grid.SetColumn(playBtn, 1); Grid.SetColumn(stepBtn, 2); Grid.SetColumn(rstBtn, 3);
        top.Children.Add(lbl); top.Children.Add(playBtn); top.Children.Add(stepBtn); top.Children.Add(rstBtn);
        root.Children.Add(top);

        var pills = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*,*,*") };
        string[] names = ["1.Fast", "2.Mute", "3.Pinch/X", "4.Bend/Dw", "5.Decomp", "6.TDC"];
        var pillPairs = new (Border Box, TextBlock Txt)[6];
        for (int i = 0; i < 6; i++)
        {
            var tb = new TextBlock { Text = names[i], FontSize = 9.5, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var pill = new Border { BorderThickness = new(1), CornerRadius = new(2), Padding = new(3, 2), Margin = new(i == 0 ? 0 : 2, 0, 0, 0), Child = tb };
            pillPairs[i] = (pill, tb);
            Grid.SetColumn(pill, i);
            pills.Children.Add(pill);
        }
        root.Children.Add(pills);

        void ApplyInPlace()
        {
            var t = vm.SixPhase.Latest;
            lbl.Text = t.Phase == BendCyclePhase.Idle
                ? (isVi ? $"Chu kỳ 6 pha: {t.LabelVi}" : $"6-Phase Cycle: {t.LabelEn}")
                : $"{(isVi ? t.LabelVi : t.LabelEn)} · Ram+{vm.FormatLen(t.RamOffsetAbovePinchMm, "F1")} · θ={t.FoldAngleThetaDeg:F1}°"
                  + (t.RetractActive ? $" · X-Ret+{vm.FormatLen(t.BackgaugeRetractOffsetMm, "F1")}" : "")
                  + (t.DwellActive ? " · DWELL" : "");
            playLbl.Text = t.IsRunning ? (isVi ? "❚❚ Tạm dừng" : "❚❚ Pause") : (isVi ? "▶ Chạy 6 Pha" : "▶ 6-Phase");
            playBtn.Background = t.IsRunning ? Pal.BorderWarn : Pal.DelemBlue;
            for (int i = 0; i < 6; i++)
            {
                int pNum = i + 1;
                bool isActive = (int)t.Phase == pNum, isDone = (int)t.Phase > pNum || t.Code == "COMPLETED";
                pillPairs[i].Box.Background = isActive ? Pal.DelemBlue : (isDone ? Pal.StatusValidGreen : Pal.SettingBarBg);
                pillPairs[i].Box.BorderBrush = isActive ? Pal.DelemDarkBlue : Pal.BorderSubtle;
                pillPairs[i].Txt.FontWeight = isActive ? FontWeight.Bold : FontWeight.SemiBold;
                pillPairs[i].Txt.Foreground = (isActive || isDone) ? Pal.TextWhite : Pal.TextSecondary;
            }
        }

        ApplyInPlace();
        long lastUiMs = 0;
        BendCyclePhase lastPhase = vm.SixPhase.Latest.Phase;
        double lastTheta = vm.SixPhase.Latest.FoldAngleThetaDeg;
        void OnTel()
        {
            var cur = vm.SixPhase.Latest;
            long now = Environment.TickCount64;
            bool force = cur.Phase != lastPhase || cur.Phase == BendCyclePhase.Idle || Math.Abs(cur.FoldAngleThetaDeg - lastTheta) >= 1.0;
            if (!force && now - Interlocked.Read(ref lastUiMs) < 30) return;
            lastPhase = cur.Phase; lastTheta = cur.FoldAngleThetaDeg;
            Interlocked.Exchange(ref lastUiMs, now);
            if (Dispatcher.UIThread.CheckAccess()) ApplyInPlace();
            else Dispatcher.UIThread.Post(ApplyInPlace);
        }

        var strip = new Border
        {
            Name = "DelemV2_SixPhaseStrip",
            Background = Pal.InfoBannerBg, BorderBrush = Pal.BorderInfo, BorderThickness = new(1),
            CornerRadius = new(3), Padding = new(7, 4), Child = root,
        };
        vm.TelemetryUpdated += OnTel;
        strip.DetachedFromVisualTree += (_, _) => vm.TelemetryUpdated -= OnTel;
        return strip;
    }

    private static Button MakeMiniBtn(string name, string text, IBrush bg, DelemViewportMetrics m, Action onClick)
    {
        var b = new Button
        {
            Name = name, Theme = IndustrialControlThemes.TileButton,
            MinHeight = Math.Max(28, m.MinTouchPx - 16), Padding = new(8, 2), Margin = new(3, 0, 0, 0),
            Background = bg, CornerRadius = new(2),
            Content = new TextBlock { Text = text, FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = Pal.TextWhite },
        };
        b.Click += (_, _) => onClick();
        return b;
    }
}
