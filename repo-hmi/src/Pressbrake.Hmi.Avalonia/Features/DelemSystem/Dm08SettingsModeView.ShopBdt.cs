using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2.DelemV2Palette;

namespace Pressbrake.Hmi.Avalonia.Features.DelemSystem;

/// <summary>
/// <c>DM08-SETTINGS</c> SQLite Shop BDT (<c>Schmid 2026</c>) &amp; 1-Trial Material Lot Calibration History view.
/// Reads and writes directly through Core IPC (<c>ListShopBdt</c>, <c>UpsertShopBdtEntry</c>, <c>ListLotCalibrations</c>).
/// </summary>
public sealed partial class Dm08SettingsModeView
{
    private const string BdtCols = "1.1*,0.6*,0.6*,0.65*,0.65*,0.8*,0.75*,1.35*";
    private const string CalCols = "1.1*,0.9*,0.7*,0.95*,0.85*,0.8*,1.15*";

    private Control BuildShopBdtTab(DelemViewportMetrics m, DelemV2Localizer loc)
    {
        bool isVi = loc.IsVi;
        var root = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions($"*,{m.SidePreviewWidth},{m.ActionSoftkeyWidth}"),
            Background = Pal.WorkspaceBg,
        };

        var left = new StackPanel { Name = "DelemV2_ShopBdtPanel", Spacing = 8, Margin = new(14, 10) };

        // 1. Empirical Shop Bend Deduction Table (SQLite shop_bdt_entries)
        left.Children.Add(DelemV2Widgets.MakeGroupTitle(
            isVi ? $"Bảng Trừ Tôn Thực Nghiệm Xưởng — Shop BDT (Schmid 2026 · SQLite: {_vm.ShopBdtEntries.Count} dòng)"
                 : $"Empirical Shop Bend Deduction Table — Shop BDT (Schmid 2026 · SQLite: {_vm.ShopBdtEntries.Count} rows)", m));

        var bdtRows = new StackPanel();
        bdtRows.Children.Add(DelemV2Widgets.MakeProportionalHeader(
            BdtCols, ["Material", "t", "V", "β (°)", "Ri", "BD", "K_ISO", "Source"], m));

        if (_vm.ShopBdtEntries.Count == 0)
        {
            bdtRows.Children.Add(new TextBlock
            {
                Text = isVi ? "Chưa đồng bộ bảng BDT từ Core SQLite — bấm 'Tải lại SQLite'." : "No Shop BDT rows loaded yet — tap 'Reload SQLite'.",
                FontSize = m.SmallFontSize, Foreground = Pal.TextSecondary, Margin = new(8, 6),
            });
        }
        else
        {
            foreach (var r in _vm.ShopBdtEntries)
            {
                string[] cells =
                [
                    r.MaterialCode, _vm.FormatLen(r.ThicknessMm, "F1"), _vm.FormatLen(r.DieOpeningVMm, "F1"),
                    $"{r.IncludedAngleBetaDeg:F1}°", _vm.FormatLen(r.InnerRadiusMm, "F2"),
                    $"{_vm.FormatLen(r.BendDeductionMm, "F2")} {_vm.UnitLen}", $"{r.EffectiveKFactor:F3}", r.Source
                ];
                bdtRows.Children.Add(new Border
                {
                    BorderBrush = Pal.BorderRow, BorderThickness = new(0, 0, 0, 1),
                    Child = DelemV2Widgets.MakeProportionalCells(BdtCols, cells, Pal.TextPrimary, false, m),
                });
            }
        }
        left.Children.Add(new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Child = bdtRows });

        // 2. 1-Trial Material Lot Calibration History (SQLite material_lot_calibrations)
        left.Children.Add(DelemV2Widgets.MakeGroupTitle(
            isVi ? $"Lịch Sử Hiệu Chuẩn Lô Vật Liệu 1 Nhát Thử — Jacobian (SQLite: {_vm.LotCalibrations.Count} bản ghi)"
                 : $"1-Trial Jacobian Material Lot Calibration History (SQLite: {_vm.LotCalibrations.Count} records)", m));

        var calRows = new StackPanel();
        calRows.Children.Add(DelemV2Widgets.MakeProportionalHeader(
            CalCols, ["Material / Lot", "t / V", "Target→Meas", "Δd_Y", "Learned Δβ", "Method", "UTC"], m));

        if (_vm.LotCalibrations.Count == 0)
        {
            calRows.Children.Add(new TextBlock
            {
                Text = isVi ? "Chưa có nhát đo hiệu chuẩn nào — nhập góc đo tại DM06-AUTO để lưu vào SQLite."
                            : "No 1-trial calibrations recorded yet — enter measured angle in DM06-AUTO to save to SQLite.",
                FontSize = m.SmallFontSize, Foreground = Pal.TextSecondary, Margin = new(8, 6),
            });
        }
        else
        {
            foreach (var c in _vm.LotCalibrations.Take(12))
            {
                string utcShort = c.RecordedUtc.Length >= 19 ? c.RecordedUtc[..19].Replace('T', ' ') : c.RecordedUtc;
                string[] cells =
                [
                    $"{c.MaterialCode} · {c.LotCode}",
                    $"{c.ThicknessMm:F1}/{c.DieOpeningVMm:F0}",
                    $"{c.TargetAngleDeg:F1}°→{c.MeasuredAngleDeg:F2}°",
                    $"{c.DeltaDepthYMm:+0.000;-0.000}",
                    $"{c.LearnedSpringbackDeltaDeg:+0.00;-0.00}°",
                    c.MethodUsed == "ANALYTICAL_JACOBIAN" ? "JACOBIAN" : c.MethodUsed,
                    utcShort
                ];
                calRows.Children.Add(new Border
                {
                    BorderBrush = Pal.BorderRow, BorderThickness = new(0, 0, 0, 1),
                    Child = DelemV2Widgets.MakeProportionalCells(CalCols, cells, Pal.TextPrimary, false, m),
                });
            }
        }
        left.Children.Add(new Border { BorderBrush = Pal.BorderSubtle, BorderThickness = new(1), Child = calRows });

        // Right-side Quick Editor for Upsert Shop BDT row to SQLite
        var editor = new StackPanel { Spacing = 6 };
        editor.Children.Add(DelemV2Widgets.MakeGroupTitle(
            isVi ? "Thêm / Cập Nhật Dòng Shop BDT" : "Add / Update Shop BDT Entry", m));
        string[] matCycle = ["S235JR", "AISI304", "AISI316L", "AL5052", "STRENX700MC", "STRENX1300"];
        editor.Children.Add(DelemV2Widgets.MakeSettingBar("DelemV2_BdtMatBtn", "Material", _vm.BdtDraftMaterial, true, m, () =>
        {
            int idx = Array.IndexOf(matCycle, _vm.BdtDraftMaterial);
            _vm.BdtDraftMaterial = matCycle[(idx + 1) % matCycle.Length];
            _vm.RaiseChanged();
        }, "0.85*,1.15*"));
        editor.Children.Add(DelemV2Widgets.MakeSettingBar("DelemV2_BdtThickBtn", "Thickness t", $"{_vm.FormatLen(_vm.BdtDraftThicknessMm, "F2")} {_vm.UnitLen}", false, m,
            () => _vm.OpenLengthKeypad("bdt_t", "BDT Thickness", _vm.BdtDraftThicknessMm, v => { _vm.BdtDraftThicknessMm = Math.Clamp(Math.Round(v, 2), 0.4, 20.0); }), "0.85*,1.15*"));
        editor.Children.Add(DelemV2Widgets.MakeSettingBar("DelemV2_BdtVBtn", "Die V-Open", $"{_vm.FormatLen(_vm.BdtDraftDieVMm, "F1")} {_vm.UnitLen}", false, m,
            () => _vm.OpenLengthKeypad("bdt_v", "BDT Die V", _vm.BdtDraftDieVMm, v => { _vm.BdtDraftDieVMm = Math.Clamp(Math.Round(v, 1), 4.0, 120.0); }), "0.85*,1.15*"));
        editor.Children.Add(DelemV2Widgets.MakeSettingBar("DelemV2_BdtBetaBtn", "Angle β (°)", $"{_vm.BdtDraftAngleBetaDeg:F1}°", false, m,
            () => _vm.OpenKeypad("bdt_beta", "BDT Angle β (°)", _vm.BdtDraftAngleBetaDeg, v => { _vm.BdtDraftAngleBetaDeg = Math.Clamp(Math.Round(v, 1), 15.0, 175.0); }), "0.85*,1.15*"));
        editor.Children.Add(DelemV2Widgets.MakeSettingBar("DelemV2_BdtBdBtn", "Bend Ded. BD", $"{_vm.FormatLen(_vm.BdtDraftBendDeductionMm, "F2")} {_vm.UnitLen}", false, m,
            () => _vm.OpenLengthKeypad("bdt_bd", "Shop BD", _vm.BdtDraftBendDeductionMm, v => { _vm.BdtDraftBendDeductionMm = Math.Clamp(Math.Round(v, 3), 0.1, 40.0); }), "0.85*,1.15*"));

        var saveBtn = new Button
        {
            Name = "DelemV2_BdtSaveBtn", Theme = IndustrialControlThemes.TileButton,
            MinHeight = m.MinTouchPx - 6, HorizontalAlignment = HorizontalAlignment.Stretch,
            Background = Pal.DelemBlue, CornerRadius = new(3), Padding = new(10, 4),
            Content = new TextBlock
            {
                Text = isVi ? "Lưu Shop BDT vào SQLite ✓" : "Save Shop BDT to SQLite ✓",
                FontSize = m.SmallFontSize, FontWeight = FontWeight.Bold, Foreground = Pal.TextWhite,
                HorizontalAlignment = HorizontalAlignment.Center,
            },
        };
        saveBtn.Click += (_, _) => _ = _vm.SaveShopBdtDraftToCoreAsync();
        editor.Children.Add(saveBtn);

        editor.Children.Add(new Border
        {
            Background = Pal.InfoBannerBg, BorderBrush = Pal.BorderInfo, BorderThickness = new(1),
            CornerRadius = new(3), Padding = new(8),
            Child = new TextBlock
            {
                Text = isVi
                    ? "Ưu tiên Shop BDT (Schmid 2026) trên DIN 6935; tự động kẹp K_ISO ∈ [0.25, 0.50] và tự động nạp lại từ SQLite sau khi khởi động lại."
                    : "Shop BDT (Schmid 2026) takes priority over DIN 6935; K_ISO clamped to [0.25, 0.50] and persisted across restarts in SQLite.",
                FontSize = m.SmallFontSize - 0.5, Foreground = Pal.DelemDarkBlue, TextWrapping = TextWrapping.Wrap,
            },
        });

        var sideBox = new Border
        {
            Background = Pal.PanelSideBg, BorderBrush = Pal.BorderSubtle,
            BorderThickness = new(1, 0, 0, 0), Padding = new(10), Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = editor },
        };

        var sk = BuildSoftkeyCol(m,
            ("DelemV2_BdtRefreshBtn", isVi ? "Tải lại SQLite" : "Reload SQLite", SoftkeyTone.Primary, () => _ = _vm.RefreshShopBdtAndCalibrationsFromCoreAsync()),
            ("DelemV2_BdtGoMatBtn", isVi ? "Vật liệu" : "Materials", SoftkeyTone.Secondary, () => _vm.SetSubTab("materials")),
            ("DelemV2_BdtGoGenBtn", isVi ? "Cài đặt chung" : "General", SoftkeyTone.Secondary, () => _vm.SetSubTab("general")));

        var sc = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = left };
        Grid.SetColumn(sc, 0); Grid.SetColumn(sideBox, 1); Grid.SetColumn(sk, 2);
        root.Children.Add(sc); root.Children.Add(sideBox); root.Children.Add(sk);
        return root;
    }
}
