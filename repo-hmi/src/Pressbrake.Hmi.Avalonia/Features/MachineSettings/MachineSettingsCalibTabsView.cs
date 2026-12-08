using Avalonia.Controls;
using Pressbrake.Contracts.Dto;
using Kit = Pressbrake.Hmi.Avalonia.Features.Service.ServiceUiKit;

namespace Pressbrake.Hmi.Avalonia.Features.MachineSettings;

internal sealed class MachineSettingsCalibTabsView : UserControl
{
    private readonly MachineSettingsViewModel _vm;
    private readonly MachineSettingsUiScope _ui;
    private readonly StackPanel _t0, _t1, _t2, _t3;
    private readonly Dictionary<string, Button> _b1AxisBtns, _b4AxisBtns;
    private readonly TextBox _axRefBox, _axBlBox, _y1RefBox, _y2RefBox, _xBlBox, _rBlBox, _compBox, _capBox, _slipBox;
    private readonly TextBox _appBox, _retBox, _muteBox, _workBox, _decDistBox, _decSpdBox;
    private readonly TextBox _accBox, _decBox, _estopDecBox, _jerkBox;
    private readonly TextBox _effBox, _maxTonBox, _sTonBox, _dwPctBox, _dwSecBox, _crownGainBox;
    private readonly TextBox _axSwMinBox, _axSwMaxBox, _swMinYBox, _swMaxYBox, _inPosBox, _tiltBox, _skWarnBox, _skTripBox, _lubeBox;
    private readonly Border _compRow, _capRow, _slipRow;

    public MachineSettingsCalibTabsView(MachineSettingsViewModel vm, Func<Control, Control> reg)
    {
        _vm = vm;
        _ui = new MachineSettingsUiScope(reg);

        var b1AxisBar = _ui.CreateAxisBar("Ms_CalibAxisBtn_", _vm, out _b1AxisBtns);
        _axRefBox = _ui.NumBox("Ms_Calib_AxisRefBox", 96, v => UpdSelCal(a => a with { ReferencePositionMm = v }));
        _axBlBox = _ui.NumBox("Ms_Calib_AxisBacklashBox", 96, v => UpdSelCal(a => a with { BacklashCompMm = v }));
        _y1RefBox = _ui.NumBox("Ms_Calib_Y1RefBox", 96, v => _vm.MutateState(s => s.UpdateCalibAxis("Y1", a => a with { ReferencePositionMm = v })));
        _y2RefBox = _ui.NumBox("Ms_Calib_Y2RefBox", 96, v => _vm.MutateState(s => s.UpdateCalibAxis("Y2", a => a with { ReferencePositionMm = v })));
        _xBlBox = _ui.NumBox("Ms_Calib_XBacklashBox", 96, v => _vm.MutateState(s => s.UpdateCalibAxis("X", a => a with { BacklashCompMm = v })));
        _rBlBox = _ui.NumBox("Ms_Calib_RBacklashBox", 96, v => _vm.MutateState(s => s.UpdateCalibAxis("R", a => a with { BacklashCompMm = v })));
        _compBox = _ui.NumBox("Ms_Calib_ComplianceBox", 120, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { NoScaleComplianceMmPerTon = v }));
        _capBox = _ui.NumBox("Ms_Calib_CompCapBox", 120, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { MaxCompensationCapMm = v }));
        _slipBox = _ui.NumBox("Ms_Calib_BeltSlipBox", 120, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { MaxMotorToScaleSlipMm = v }));

        _compRow = _ui.Row("Hệ số Bù Giãn Đai + Khung", "Belt + Frame Compliance", _compBox, "mm / Ton (No-Scale)", "Ms_Calib_ComplianceRow");
        _capRow = _ui.Row("Trần Cứng Lượng Bù Đàn Hồi", "Max Deflection Cap", _capBox, "mm (No-Scale)", "Ms_Calib_CompCapRow");
        _slipRow = _ui.Row("Ngưỡng Cắt Nhảy Răng Đai", "Belt Slip Trip Window", _slipBox, "mm (Linear Scale)", "Ms_Calib_BeltSlipRow");
        _t0 = Kit.VStack(2, b1AxisBar,
            _ui.Row("Gốc / Bù rơ Trục đang chọn", "Selected Axis Ref / Backlash", _ui.Pair(_axRefBox, "/", _axBlBox), "mm (Ref=REHOME)"),
            _ui.Row("Tọa độ gốc Y1 / Y2", "Y1 / Y2 Reference Datum", _ui.Pair(_y1RefBox, "/", _y2RefBox), "mm (REHOME_REQUIRED)"),
            _ui.Row("Bù rơ đảo chiều X / R", "X / R Backlash Comp", _ui.Pair(_xBlBox, "/", _rBlBox), "mm"),
            _compRow, _capRow, _slipRow);

        _appBox = _ui.NumBox("Ms_Calib_ApproachSpeedBox", 96, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { FastApproachSpeedMmS = v }));
        _retBox = _ui.NumBox("Ms_Calib_ReturnSpeedBox", 96, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { FastReturnSpeedMmS = v }));
        _muteBox = _ui.NumBox("Ms_Calib_MuteOffsetBox", 110, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { DefaultMuteOffsetMm = v }));
        _workBox = _ui.NumBox("Ms_Calib_WorkingSpeedBox", 110, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { MaxWorkingSpeedMmS = v }));
        _decDistBox = _ui.NumBox("Ms_Calib_DecompDistBox", 96, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { DecompressionDistanceMm = v }));
        _decSpdBox = _ui.NumBox("Ms_Calib_DecompSpeedBox", 96, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { DecompressionSpeedMmS = v }));
        _accBox = _ui.NumBox("Ms_Calib_RamAccBox", 82, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { RamAccMmS2 = v }));
        _decBox = _ui.NumBox("Ms_Calib_RamDecBox", 82, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { RamDecMmS2 = v }));
        _estopDecBox = _ui.NumBox("Ms_Calib_EStopDecBox", 82, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { EStopDecMmS2 = v }));
        _jerkBox = _ui.IntBox("Ms_Calib_JerkMsBox", 96, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { SCurveJerkMs = v }));
        _t1 = Kit.VStack(0,
            _ui.Row("Lao nhanh / Rút nhanh", "Approach / Return Speed", _ui.Pair(_appBox, "/", _retBox), "mm/s"),
            _ui.Row("Điểm đổi tốc (Mute)", "Default Mute Offset", _muteBox, "mm"),
            _ui.Row("Tốc độ Chấn tối đa", "Max Working Speed", _workBox, "ISO 12622 ≤ 10 mm/s"),
            _ui.Row("Xả nén đáy (Quãng @ Tốc)", "Decompression Dist @ Spd", _ui.Pair(_decDistBox, "@", _decSpdBox), "mm @ mm/s"),
            _ui.Row("Gia tốc / Giảm tốc / E-Stop", "Acc / Dec / EStop Dec", Kit.HStack(6, _accBox, _decBox, _estopDecBox), "mm/s² (EStop≥Dec)"),
            _ui.Row("Độ mượt S-Curve Jerk", "S-Curve Jerk Time", _jerkBox, "10..500 ms"));

        _effBox = _ui.NumBox("Ms_Calib_EfficiencyBox", 110, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { DrivetrainEfficiency = v }));
        _maxTonBox = _ui.NumBox("Ms_Calib_MaxMachineTonBox", 96, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { MaxMachineTonnageTon = v }));
        _sTonBox = _ui.NumBox("Ms_Calib_MaxSingleScrewTonBox", 96, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { MaxSingleScrewTonnageTon = v }));
        _dwPctBox = _ui.IntBox("Ms_Calib_DwellPctBox", 96, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { HighLoadDwellThresholdPct = v }));
        _dwSecBox = _ui.NumBox("Ms_Calib_DwellSecBox", 96, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { MaxHighLoadDwellSec = v }));
        _crownGainBox = _ui.NumBox("Ms_Calib_CrowningGainBox", 110, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { CrowningGainMmPerTonPerM = v }));
        _t2 = Kit.VStack(0,
            _ui.Row("Hiệu suất truyền động (η)", "Drivetrain Efficiency (η)", _effBox, "0.50 – 0.98"),
            _ui.Row("Trần lực Máy / 1 Vitme", "Max Machine / 1-Screw Ton", _ui.Pair(_maxTonBox, "/", _sTonBox), "Ton"),
            _ui.Row("Nhiệt I²t Ngâm đáy (% / s)", "Dwell I²t Cap (% / sec)", _ui.Pair(_dwPctBox, "/", _dwSecBox), "% / s"),
            _ui.Row("Hệ số Bù võng Crown", "Crowning Gain", _crownGainBox, "mm / (Ton/m)"));

        var b4AxisBar = _ui.CreateAxisBar("Ms_SyncAxisBtn_", _vm, out _b4AxisBtns);
        _axSwMinBox = _ui.NumBox("Ms_Calib_AxisSwMinBox", 96, v => UpdSelCal(a => a with { SoftLimitMinMm = v }));
        _axSwMaxBox = _ui.NumBox("Ms_Calib_AxisSwMaxBox", 96, v => UpdSelCal(a => a with { SoftLimitMaxMm = v }));
        _swMinYBox = _ui.NumBox("Ms_Calib_SwMinYBox", 96, v => _vm.MutateState(s =>
        {
            s.UpdateCalibAxis("Y1", a => a with { SoftLimitMinMm = v });
            s.UpdateCalibAxis("Y2", a => a with { SoftLimitMinMm = v });
        }));
        _swMaxYBox = _ui.NumBox("Ms_Calib_SwMaxYBox", 96, v => _vm.MutateState(s =>
        {
            s.UpdateCalibAxis("Y1", a => a with { SoftLimitMaxMm = v });
            s.UpdateCalibAxis("Y2", a => a with { SoftLimitMaxMm = v });
        }));
        _inPosBox = _ui.NumBox("Ms_Calib_InPosWinBox", 96, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { InPositionWindowMm = v }));
        _tiltBox = _ui.NumBox("Ms_Calib_MaxTiltBox", 96, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { MaxAllowedTiltMm = v }));
        _skWarnBox = _ui.NumBox("Ms_Calib_SkewWarnBox", 96, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { DynamicSkewWarningMm = v }));
        _skTripBox = _ui.NumBox("Ms_Calib_SkewTripBox", 96, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { CriticalSkewTripMm = v }));
        _lubeBox = _ui.IntBox("Ms_Calib_AutoLubeBox", 110, v => _vm.MutateState(s => s.DraftCalib = s.DraftCalib with { AutoLubeWipeEveryStrokes = v }));
        _t3 = Kit.VStack(2, b4AxisBar,
            _ui.Row("Giới hạn mềm Trục đang chọn", "Selected Axis SW Min..Max", _ui.Pair(_axSwMinBox, "..", _axSwMaxBox), "mm"),
            _ui.Row("Hành trình mềm Y (Min..Max)", "Y Gantry SW Limits (Min..Max)", _ui.Pair(_swMinYBox, "..", _swMaxYBox), "mm"),
            _ui.Row("Cửa sổ tới đích / Max Tilt", "In-Pos Window / Max Tilt", _ui.Pair(_inPosBox, "/", _tiltBox), "mm"),
            _ui.Row("Lệch Y1–Y2: Cảnh báo / Cắt", "Skew Warn / Critical Trip", _ui.Pair(_skWarnBox, "/", _skTripBox), "mm"),
            _ui.Row("Chu kỳ bôi trơn Vitme", "Auto-Lube Wipe Interval", _lubeBox, "strokes (0=off)"));

        Content = new Grid { Children = { _t0, _t1, _t2, _t3 } };
    }

    public void Refresh(bool en)
    {
        _ui.IsSyncing = true;
        try
        {
            var d = _vm.DraftDrive; var c = _vm.DraftCalib;
            bool dual = d.RamTopology == RamTopologyKind.DualScrewY1Y2;
            bool isScale = d.YFeedbackMode == YFeedbackModeKind.WithLinearScale;
            int tab = _vm.CalibSubTab;
            _t0.IsVisible = tab == 0; _t1.IsVisible = tab == 1; _t2.IsVisible = tab == 2; _t3.IsVisible = tab == 3;
            _ui.RefreshLabels(en);

            MachineSettingsUiScope.RefreshAxisBar(_b1AxisBtns, d, _vm.SelectedAxisId);
            MachineSettingsUiScope.RefreshAxisBar(_b4AxisBtns, d, _vm.SelectedAxisId);
            var selCal = c.AxisCalibrations.FirstOrDefault(a => a.AxisId == _vm.SelectedAxisId) ?? c.AxisCalibrations[0];

            MachineSettingsUiScope.SyncNum(_axRefBox, selCal.ReferencePositionMm);
            MachineSettingsUiScope.SyncNum(_axBlBox, selCal.BacklashCompMm);
            _axBlBox.IsEnabled = selCal.AxisId is not ("Y1" or "Y2");
            MachineSettingsUiScope.SyncNum(_y1RefBox, c.AxisCalibrations[0].ReferencePositionMm);
            MachineSettingsUiScope.SyncNum(_y2RefBox, c.AxisCalibrations[1].ReferencePositionMm);
            _y2RefBox.IsEnabled = dual;
            MachineSettingsUiScope.SyncNum(_xBlBox, c.AxisCalibrations[2].BacklashCompMm);
            MachineSettingsUiScope.SyncNum(_rBlBox, c.AxisCalibrations[3].BacklashCompMm);
            _compRow.IsVisible = _capRow.IsVisible = !isScale;
            _slipRow.IsVisible = isScale;
            MachineSettingsUiScope.SyncNum(_compBox, c.NoScaleComplianceMmPerTon);
            MachineSettingsUiScope.SyncNum(_capBox, c.MaxCompensationCapMm);
            MachineSettingsUiScope.SyncNum(_slipBox, c.MaxMotorToScaleSlipMm);

            MachineSettingsUiScope.SyncNum(_appBox, c.FastApproachSpeedMmS);
            MachineSettingsUiScope.SyncNum(_retBox, c.FastReturnSpeedMmS);
            MachineSettingsUiScope.SyncNum(_muteBox, c.DefaultMuteOffsetMm);
            MachineSettingsUiScope.SyncNum(_workBox, c.MaxWorkingSpeedMmS);
            MachineSettingsUiScope.SyncNum(_decDistBox, c.DecompressionDistanceMm);
            MachineSettingsUiScope.SyncNum(_decSpdBox, c.DecompressionSpeedMmS);
            MachineSettingsUiScope.SyncNum(_accBox, c.RamAccMmS2);
            MachineSettingsUiScope.SyncNum(_decBox, c.RamDecMmS2);
            MachineSettingsUiScope.SyncNum(_estopDecBox, c.EStopDecMmS2);
            MachineSettingsUiScope.SyncInt(_jerkBox, c.SCurveJerkMs);

            MachineSettingsUiScope.SyncNum(_effBox, c.DrivetrainEfficiency);
            MachineSettingsUiScope.SyncNum(_maxTonBox, c.MaxMachineTonnageTon);
            MachineSettingsUiScope.SyncNum(_sTonBox, c.MaxSingleScrewTonnageTon);
            MachineSettingsUiScope.SyncInt(_dwPctBox, c.HighLoadDwellThresholdPct);
            MachineSettingsUiScope.SyncNum(_dwSecBox, c.MaxHighLoadDwellSec);
            MachineSettingsUiScope.SyncNum(_crownGainBox, c.CrowningGainMmPerTonPerM);
            _crownGainBox.IsEnabled = d.Axes[6].Enabled;

            MachineSettingsUiScope.SyncNum(_axSwMinBox, selCal.SoftLimitMinMm);
            MachineSettingsUiScope.SyncNum(_axSwMaxBox, selCal.SoftLimitMaxMm);
            MachineSettingsUiScope.SyncNum(_swMinYBox, c.AxisCalibrations[0].SoftLimitMinMm);
            MachineSettingsUiScope.SyncNum(_swMaxYBox, c.AxisCalibrations[0].SoftLimitMaxMm);
            MachineSettingsUiScope.SyncNum(_inPosBox, c.InPositionWindowMm);
            MachineSettingsUiScope.SyncNum(_tiltBox, c.MaxAllowedTiltMm);
            MachineSettingsUiScope.SyncNum(_skWarnBox, c.DynamicSkewWarningMm);
            MachineSettingsUiScope.SyncNum(_skTripBox, c.CriticalSkewTripMm);
            _tiltBox.IsEnabled = _skWarnBox.IsEnabled = _skTripBox.IsEnabled = dual;
            MachineSettingsUiScope.SyncInt(_lubeBox, c.AutoLubeWipeEveryStrokes);
        }
        finally { _ui.IsSyncing = false; }
    }

    private void UpdSelCal(Func<AxisCalibrationItemDto, AxisCalibrationItemDto> fn) =>
        _vm.MutateState(s => s.UpdateCalibAxis(_vm.SelectedAxisId, fn));
}
