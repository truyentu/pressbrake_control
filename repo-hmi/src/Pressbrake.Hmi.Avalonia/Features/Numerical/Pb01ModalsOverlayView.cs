using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Pressbrake.Hmi.Avalonia.DesignSystem.Controls;
using Pressbrake.Hmi.Avalonia.DesignSystem.Tokens;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Pages;
using Card = Pressbrake.Hmi.Avalonia.DesignSystem.Controls.IndustrialModalCard;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;

namespace Pressbrake.Hmi.Avalonia.Features.Numerical;

/// <summary>
/// Hosts PB01-B03 ViewModel-driven modals (Step, NewType, DirtyGuard, DeleteConfirm, OverwriteConfirm)
/// and local interactive dialogs (semi, y-modes, x-modes, finger, quick, and bilingual gated info).
/// </summary>
public sealed class Pb01ModalsOverlayView : Grid
{
    private readonly Pb01NumericalViewModel _vm;
    private readonly FontFamily _font = new(Pal.DefaultFontFamily);
    private readonly Card _stepModal, _newTypeModal, _dirtyModal, _deleteModal, _overwriteModal, _localModal;
    private readonly TextBlock _stepContext, _gateNoticeText;
    private readonly WrapPanel _gotoRow = new() { Orientation = Orientation.Horizontal };
    private readonly Button _stepSkipBtn;
    private string? _localDialogId;

    public Pb01ModalsOverlayView(Pb01NumericalViewModel vm, INameScope scope)
    {
        _vm = vm ?? throw new ArgumentNullException(nameof(vm));
        Width = Pal.ViewportWidth;
        Height = Pal.ViewportHeight;

        _gateNoticeText = DesignNameScope.Register(scope, new TextBlock
        {
            Name = "GateNoticeText", IsVisible = false, FontFamily = _font,
        });
        Children.Add(_gateNoticeText);

        _stepContext = Card.CreateContextLine();
        var insBtn = Opt("Insert", null, OptionRowState.Normal, "StepInsertBtn", scope, () => _vm.InsertBendAfterCurrent());
        var delBtn = Opt("Delete", null, OptionRowState.Normal, "StepDeleteBtn", scope, () => _vm.DeleteCurrentBend());
        _stepSkipBtn = Opt("Skip", null, OptionRowState.Normal, "StepSkipBtn", scope, () => _vm.ToggleSkipCurrentBend());
        var stepCancel = Act("Cancel", ActionButtonKind.Cancel, "StepCloseBtn", scope, () => _vm.CloseStepActionPopup());
        _stepModal = BuildVmModal("StepActionPopup", scope, () => _vm.CloseStepActionPopup(),
            Body(8, _stepContext, insBtn, delBtn, _gotoRow, _stepSkipBtn, Card.CreateButtonRow(stepCancel)));

        var g2dBtn = Opt("Graphical 2D", "Deferred", OptionRowState.Locked, "NewGraphical2DBtn", scope);
        g2dBtn.IsEnabled = false;
        _newTypeModal = BuildVmModal("NewTypePopup", scope, () => _vm.ClosePartMenu(),
            Body(8,
                Opt("Numerical", null, OptionRowState.Normal, "NewNumericalBtn", scope, () => _vm.SelectNewPartType("NUMERICAL")),
                g2dBtn,
                Card.CreateButtonRow(Act("Cancel", ActionButtonKind.Cancel, "NewTypeCancelBtn", scope, () => _vm.ClosePartMenu()))));

        _dirtyModal = BuildVmModal("DirtyGuardModal", scope, () => _vm.DirtyGuardCancel(),
            Body(12,
                Card.CreateNoticeBanner("Unsaved changes in the active program."),
                Card.CreateButtonRow(
                    Act("Save", ActionButtonKind.Confirm, "DirtySaveBtn", scope, () => _ = _vm.DirtyGuardSaveAsync()),
                    Act("Discard", ActionButtonKind.Primary, "DirtyDiscardBtn", scope, () => _vm.DirtyGuardDiscard()),
                    Act("Cancel", ActionButtonKind.Cancel, "DirtyCancelBtn", scope, () => _vm.DirtyGuardCancel()))));

        _deleteModal = BuildVmModal("DeleteConfirmModal", scope, () => _vm.ClosePartMenu(),
            Body(12,
                Card.CreateNoticeBanner("Confirm deletion of the selected program."),
                Card.CreateButtonRow(
                    Act("Cancel", ActionButtonKind.Cancel, "DeleteCancelBtn", scope, () => _vm.ClosePartMenu()),
                    Act("Delete", ActionButtonKind.Confirm, "DeleteConfirmBtn", scope, () => _ = _vm.ConfirmDeletePartAsync()))));

        _overwriteModal = BuildVmModal("OverwriteConfirmModal", scope, () => _vm.CancelSaveAsOverwrite(),
            Body(12,
                Card.CreateNoticeBanner("Program name already exists. Overwrite?"),
                Card.CreateButtonRow(
                    Act("Cancel", ActionButtonKind.Cancel, "OverwriteCancelBtn", scope, () => _vm.CancelSaveAsOverwrite()),
                    Act("Overwrite", ActionButtonKind.Confirm, "OverwriteConfirmBtn", scope, () => _ = _vm.ConfirmSaveAsOverwriteAsync()))));

        _localModal = new Card(string.Empty, wide: false, offsetForShellChrome: true, onClose: CloseLocalDialog) { IsVisible = false };

        Children.Add(_stepModal);
        Children.Add(_newTypeModal);
        Children.Add(_dirtyModal);
        Children.Add(_deleteModal);
        Children.Add(_overwriteModal);
        Children.Add(_localModal);
        Refresh();
    }

    public bool HasLocalDialogOpen => _localDialogId is not null;

    public void OpenLocalDialog(string dialogId)
    {
        if (_vm.Shell.Keypad.IsOpen || _vm.Shell.ScreenCleaning.IsActive) return;
        _localDialogId = dialogId;
        Refresh();
    }

    public void CloseLocalDialog()
    {
        if (_localDialogId is null) return;
        _localDialogId = null;
        _localModal.IsVisible = false;
    }

    public void Refresh()
    {
        bool isEn = _vm.Shell.Localizer.CurrentLanguage == "EN";
        _gateNoticeText.Text = _vm.LastGateNoticeCode ?? string.Empty;

        _stepModal.IsVisible = _vm.IsStepPopupOpen;
        _newTypeModal.IsVisible = _vm.IsNewTypePopupOpen && !_vm.IsDirtyGuardOpen;
        _dirtyModal.IsVisible = _vm.IsDirtyGuardOpen;
        _deleteModal.IsVisible = _vm.IsDeleteConfirmOpen && !_vm.IsDirtyGuardOpen;
        _overwriteModal.IsVisible = _vm.IsOverwriteConfirmOpen;

        _stepModal.Title = isEn ? "Step menu" : "Menu bước";
        _newTypeModal.Title = isEn ? "New part" : "Tạo chương trình mới";
        _dirtyModal.Title = isEn ? "Unsaved changes" : "Thay đổi chưa lưu";
        _deleteModal.Title = isEn ? "Delete part" : "Xóa chương trình";
        _overwriteModal.Title = isEn ? "Overwrite part" : "Ghi đè chương trình";

        if (_vm.IsStepPopupOpen) RefreshStepGoto(isEn);
        if (_localDialogId is not null) RenderLocalDialog(_localDialogId, isEn);
        else _localModal.IsVisible = false;
    }

    private void RefreshStepGoto(bool isEn)
    {
        _stepContext.Text = BuildContext(isEn);
        _gotoRow.Children.Clear();
        int count = _vm.Shell.WorkingPart?.Bends.Count ?? 0;
        for (int s = 1; s <= count; s++)
        {
            int step = s;
            bool cur = step == _vm.ActiveBendIndex + 1;
            var b = Act($"{(isEn ? "Goto" : "Đi tới")} {step}", cur ? ActionButtonKind.Confirm : ActionButtonKind.Primary, onClick: () => _vm.GoToBend(step));
            b.Padding = new(14, 10);
            b.Margin = new(0, 0, 8, 6);
            _gotoRow.Children.Add(b);
        }

        _stepSkipBtn.IsEnabled = _vm.ActiveBend is not null;
    }

    private void RenderLocalDialog(string id, bool en)
    {
        _localModal.IsVisible = true;
        string ctx = BuildContext(en);
        string sel = en ? "Selected" : "Đã chọn";
        var cancelBtn = Act(en ? "Cancel" : "Hủy", ActionButtonKind.Cancel, onClick: CloseLocalDialog);

        if (id == "semi")
        {
            _localModal.Title = en ? "Cycle mode" : "Chế độ chu trình";
            string m = _vm.Shell.OperatingMode;
            _localModal.BodyContent = Body(8,
                Card.CreateContextLine(ctx),
                Opt("AUTO", m == "AUTO" ? sel : null, m == "AUTO" ? OptionRowState.Selected : OptionRowState.Normal, onClick: () => { if (_vm.SelectOperatingMode("AUTO")) CloseLocalDialog(); }),
                Opt("SEMI", m == "SEMI" ? sel : null, m == "SEMI" ? OptionRowState.Selected : OptionRowState.Normal, onClick: () => { if (_vm.SelectOperatingMode("SEMI")) CloseLocalDialog(); }),
                Card.CreateNoticeBanner(en ? "Selection requires stopped state and edit access." : "Chỉ chọn khi dừng và được phép sửa."),
                Card.CreateButtonRow(cancelBtn));
            return;
        }

        if (id == "y-modes")
        {
            _localModal.Title = en ? "Beam mode" : "Chế độ dầm";
            _localModal.BodyContent = Body(8,
                Opt(en ? "Angle · air bending" : "Góc · chấn gió", sel, OptionRowState.Selected, onClick: CloseLocalDialog),
                Opt(en ? "Direct BDC" : "Điểm chết dưới trực tiếp", en ? "Model / datum unverified" : "Chưa xác minh mô hình / datum", OptionRowState.Locked, onClick: () => _vm.SelectBeamMode("BDC")),
                Opt("Bottoming", en ? "Requires punch/die capability" : "Cần khả năng chày và cối", OptionRowState.Locked, onClick: () => _vm.SelectBeamMode("BOTTOMING")),
                Opt(en ? "No beam" : "Không dầm", en ? "Does not mean Stop" : "Không dùng như lệnh dừng", OptionRowState.Locked, onClick: () => _vm.SelectBeamMode("NO_BEAM")),
                Card.CreateButtonRow(cancelBtn));
            return;
        }

        if (id == "x-modes")
        {
            _localModal.Title = en ? "X gauge mode" : "Chế độ cữ X";
            _localModal.BodyContent = Body(8,
                Opt("ABS", sel, OptionRowState.Selected, onClick: CloseLocalDialog),
                Opt("REL", en ? "Prior ABS and datum required" : "Cần ABS trước và datum", OptionRowState.Locked, onClick: () => _vm.SelectXMode("REL")),
                Opt(en ? "External flange" : "Kích thước mép", en ? "Requires angle / V / thickness model" : "Cần mô hình góc / V / chiều dày", OptionRowState.Locked, onClick: () => _vm.SelectXMode("FLANGE")),
                Card.CreateButtonRow(cancelBtn));
            return;
        }

        if (id == "finger")
        {
            _localModal.Title = en ? "Gauge finger" : "Ngón cữ";
            string k = _vm.ActiveBend?.FingerStopKind ?? "UNKNOWN";
            _localModal.BodyContent = Body(8,
                Card.CreateContextLine(ctx),
                Opt(en ? "Stop" : "Chặn", k == "STOP" ? sel : null, k == "STOP" ? OptionRowState.Selected : OptionRowState.Normal, onClick: () => { if (_vm.SelectFingerKind("STOP")) CloseLocalDialog(); }),
                Opt(en ? "Support" : "Đỡ", k == "SUPPORT" ? sel : null, k == "SUPPORT" ? OptionRowState.Selected : OptionRowState.Normal, onClick: () => { if (_vm.SelectFingerKind("SUPPORT")) CloseLocalDialog(); }),
                Card.CreateNoticeBanner(en ? "Finger selection does not change X or move the gauge." : "Chọn ngón không thay tọa độ X hoặc di chuyển cữ."),
                Card.CreateButtonRow(cancelBtn));
            return;
        }

        if (id == "quick")
        {
            _localModal.Title = en ? "Quick access" : "Truy cập nhanh";
            _localModal.BodyContent = BuildQuickAccessBody(ctx, en, cancelBtn);
            return;
        }

        var (title, text) = ResolveGateInfo(id, en);
        _localModal.Title = title;
        _localModal.BodyContent = Body(12,
            Card.CreateContextLine(ctx),
            new TextBlock { Text = text, FontSize = 18, Foreground = Pal.BodyInkBrush, FontFamily = _font, TextWrapping = TextWrapping.Wrap },
            Card.CreateButtonRow(cancelBtn, Act(en ? "Close" : "Đóng", ActionButtonKind.Confirm, onClick: CloseLocalDialog)));
    }

    private Control BuildQuickAccessBody(string ctx, bool en, Button cancelBtn)
    {
        var ab = _vm.ActiveBend;
        var qGrid = new Grid { ColumnDefinitions = new("*,*"), RowDefinitions = new("Auto,Auto,Auto,Auto,Auto"), ColumnSpacing = 12, RowSpacing = 10 };
        KeypadFieldSpec[] specs =
        [
            KeypadFieldSpecs.Angle, KeypadFieldSpecs.X, KeypadFieldSpecs.R, KeypadFieldSpecs.Z1, KeypadFieldSpecs.Z2,
            KeypadFieldSpecs.CX, KeypadFieldSpecs.CR, KeypadFieldSpecs.CZ1, KeypadFieldSpecs.CZ2,
        ];
        for (int i = 0; i < specs.Length; i++)
        {
            var sp = specs[i];
            string val = ab is null ? "—" : TickNumberParser.FormatTicks(ab.GetTicks(sp.FieldId), sp.Decimals);
            var btn = new Button
            {
                Theme = IndustrialControlThemes.TileButton, Background = Pal.QuickTileBackgroundBrush,
                BorderBrush = Pal.QuickTileBorderBrush, BorderThickness = new(1), Foreground = Pal.BodyInkBrush,
                FontSize = 22, Padding = new(14, 12), HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left, Content = $"{sp.FieldId}   {val}",
            };
            btn.Click += (_, _) => { CloseLocalDialog(); _vm.EditBendField(sp); };
            Grid.SetRow(btn, i / 2); Grid.SetColumn(btn, i % 2);
            qGrid.Children.Add(btn);
        }

        var ro = new TextBlock
        {
            Text = $"{(_vm.IsDualYProfile ? "Y1 / Y2" : "Y")} = {_vm.DerivedY1TargetText} · {(en ? "Read-only" : "Chỉ đọc")}",
            FontSize = 20, Foreground = Pal.ReadOnlyRowInkBrush, FontFamily = _font,
        };
        return Body(12, Card.CreateContextLine(ctx), qGrid, ro,
            Card.CreateButtonRow(cancelBtn, Act(en ? "Close" : "Đóng", ActionButtonKind.Confirm, onClick: CloseLocalDialog)));
    }

    private string BuildContext(bool en) =>
        $"{_vm.PartDisplayName} · {_vm.ActiveBend?.BendId ?? "—"} · {(_vm.IsDualYProfile ? "Y1–Y2" : "Y")} · {(en ? "Rev" : "Bản nhập")} {_vm.Shell.WorkingPart?.InputRevision ?? 0}";

    private static (string Title, string Body) ResolveGateInfo(string id, bool en) => id switch
    {
        "up" => (en ? "Up" : "Đi lên",
            en ? "Locked under approved P2. No motion without verified TDC, stopped state and watchdog."
               : "Khóa theo cấu hình P2 đã duyệt. Không phát lệnh khi chưa có TDC, trạng thái dừng và watchdog."),
        "gauge" => ("Backgauge setting",
            en ? "Locked until target-machine function map, datum, limits and cancel rules are verified."
               : "Khóa tới khi xác minh function map, datum, giới hạn và quy tắc hủy của máy đích."),
        "f1" => ("F1–F4 / User buttons",
            en ? "Manufacturer-configured keys only. No default pump, clamp or motion assignment."
               : "Chỉ có khi nhà sản xuất cấu hình. Không gán mặc định bơm, kẹp hoặc chuyển động."),
        "more" => ("Page More",
            en ? "Toolbar paging arrows; source page count/order remains open. Does not step bends."
               : "Mũi tên chuyển trang thanh nút; không dùng làm Tiếp/Lùi bước."),
        "capture" => (en ? "Screen capture" : "Chụp màn hình",
            en ? "Hold above clock ≥2s while stopped. USB storage unavailable: no image written."
               : "Giữ vùng trên đồng hồ ≥2 giây khi dừng. Chưa có USB khả dụng: không tạo file."),
        "readonly" => (en ? "Read-only value" : "Giá trị chỉ đọc",
            en ? "Derived Y/Y1/Y2 target and actual readback are read-only; missing data shows —."
               : "Kết quả tính Y/Y1/Y2 và vị trí thực tế chỉ đọc; chưa có dữ liệu hiển thị —."),
        "semi-source" => ("Semi · source gap",
            en ? "PDF12 >2s vs PDF32 >1s hold remains open. Use explicit AUTO/SEMI chooser; Status tap keeps PB10."
               : "PDF12 >2s và PDF32 >1s còn mở. Dùng hộp chọn AUTO/SEMI rõ ràng; chạm Status giữ PB10."),
        "station" => ("Station",
            en ? "VisiTouch station management is deferred from the initial CybTouch scope."
               : "Quản lý trạm VisiTouch để sau, không bật trong phạm vi CybTouch bản đầu."),
        _ => (en ? "Requirements missing" : "Chưa đủ điều kiện",
            en ? "Capability or target-machine contract unavailable. Does not set Ready or command motion."
               : "Chưa có capability hoặc hợp đồng máy đích đầy đủ. Không làm Ready hoặc chuyển động."),
    };

    private static Card BuildVmModal(string name, INameScope scope, Action onClose, Control body) =>
        DesignNameScope.Register(scope, new Card(string.Empty, wide: false, offsetForShellChrome: true, onClose: onClose) { Name = name, BodyContent = body });

    private static Button Opt(string t, string? sub, OptionRowState st, string? name = null, INameScope? s = null, Action? onClick = null) =>
        Card.CreateOptionRow(t, sub, st, name, s, onClick);

    private static Button Act(string t, ActionButtonKind k, string? name = null, INameScope? s = null, Action? onClick = null) =>
        Card.CreateActionButton(t, k, name, s, onClick);

    private static StackPanel Body(double spacing, params Control[] items)
    {
        var sp = new StackPanel { Spacing = spacing };
        foreach (var c in items) sp.Children.Add(c);
        return sp;
    }
}
