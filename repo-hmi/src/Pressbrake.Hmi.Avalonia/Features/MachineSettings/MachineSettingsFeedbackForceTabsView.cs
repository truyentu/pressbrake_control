using Avalonia.Controls;
using Pressbrake.Contracts.Dto;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Kit = Pressbrake.Hmi.Avalonia.Features.Service.ServiceUiKit;

namespace Pressbrake.Hmi.Avalonia.Features.MachineSettings;

internal sealed class MachineSettingsFeedbackForceTabsView
{
    private static readonly YFeedbackModeKind[] FeedbackModes =
        [YFeedbackModeKind.WithLinearScale, YFeedbackModeKind.WithoutLinearScaleServoOaOb];
    private static readonly double[] ScaleResOptions = [0.5, 1.0, 5.0, 10.0];
    private static readonly HomingMethodKind[] HomingModes =
        [HomingMethodKind.OrgAndEzLatch, HomingMethodKind.OrgSwitchOnly];
    private static readonly ForceControlTierKind[] ForceTiers =
        [ForceControlTierKind.Tier1DriveFixed, ForceControlTierKind.Tier2Rs485Modbus, ForceControlTierKind.Tier3AnalogEm06Ax];

    private readonly MachineSettingsViewModel _vm;
    private readonly MachineSettingsUiScope _ui;
    private readonly Dictionary<string, Button> _fbAxisBtns;
    private readonly ComboBox _fbCombo, _scaleResCombo, _homingCombo, _forceCombo;
    private readonly TextBox _servoPprBox, _ioMaskBox, _doPinBox, _baudBox, _y1SlvBox, _y2SlvBox, _anScaleBox;
    private readonly TextBox _rRpmBox, _mRpmBox, _rNmBox, _pkPctBox, _bRelBox, _bEngBox;
    private readonly CheckBox _invEncChk, _aopdChk;
    private readonly Border _scaleResRow, _servoPprRow, _doPinRow, _rs485Row, _analogRow;

    public MachineSettingsFeedbackForceTabsView(MachineSettingsViewModel vm, MachineSettingsUiScope ui)
    {
        _vm = vm; _ui = ui;
        _fbCombo = _ui.Combo("Ms_Drive_YFeedbackCombo", FeedbackModes,
            v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { YFeedbackMode = (YFeedbackModeKind)v }));
        _scaleResCombo = _ui.Combo("Ms_Drive_ScaleResCombo", ScaleResOptions,
            v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { YScaleResolutionUm = (double)v }));
        _servoPprBox = _ui.IntBox("Ms_Drive_ServoPprBox", 130,
            v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { ServoFeedbackPulsesPerRev = v }));

        var fbAxisBar = _ui.CreateAxisBar("Ms_FbAxisBtn_", _vm, out _fbAxisBtns);
        _homingCombo = _ui.Combo("Ms_Drive_HomingCombo", HomingModes,
            v => _vm.MutateState(s => s.UpdateDriveAxis(_vm.SelectedAxisId, a => a with { HomingMethod = (HomingMethodKind)v })), 175);
        _invEncChk = _ui.Reg(new CheckBox { Name = "Ms_Drive_InvertEncCheck", FontSize = 12, Foreground = Pal.BodyInkBrush });
        _invEncChk.IsCheckedChanged += (_, _) =>
        {
            if (!_ui.IsSyncing) _vm.MutateState(s => s.UpdateDriveAxis(_vm.SelectedAxisId, a => a with { InvertEncoderDir = _invEncChk.IsChecked == true }));
        };
        _ioMaskBox = _ui.IntBox("Ms_Drive_SpecialIoMaskBox", 96,
            v => _vm.MutateState(s => s.UpdateDriveAxis(_vm.SelectedAxisId, a => a with { SpecialIoLowActiveMask = v })));

        _aopdChk = _ui.Reg(new CheckBox { Name = "Ms_Drive_AopdCheck", FontSize = 13, Foreground = Pal.BodyInkBrush });
        _aopdChk.IsCheckedChanged += (_, _) =>
        {
            if (!_ui.IsSyncing) _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { AopdLaserGuardInstalled = _aopdChk.IsChecked == true });
        };

        _scaleResRow = _ui.Row("Độ phân giải Thước quang", "Linear Scale Resolution", _scaleResCombo, "µm (4× RS-422)", "Ms_Drive_ScaleResRow");
        _servoPprRow = _ui.Row("Xung chia OA/OB Servo", "Servo OA/OB Pulses/Rev", _servoPprBox, "pulses/rev (No-Scale)", "Ms_Drive_ServoPprRow");
        Tab2 = Kit.VStack(2,
            _ui.Row("Phản hồi vị trí dầm Y", "Y Position Feedback", _fbCombo, "Scale vs Servo OA/OB"),
            _scaleResRow, _servoPprRow, fbAxisBar,
            _ui.Row("Homing & Chiều Encoder", "Axis Homing & Enc Dir", Kit.HStack(8, _homingCombo, _invEncChk), "Selected axis"),
            _ui.Row("Mặt nạ I/O Low-Active", "Special I/O Low Mask", _ioMaskBox, "0..255 (EL+/EL-/ORG/ALM)"),
            _ui.Row("Bảo vệ Laser AOPD", "AOPD Laser Guard", _aopdChk, "ISO 12622 speed gate"));

        _forceCombo = _ui.Combo("Ms_Drive_ForceTierCombo", ForceTiers,
            v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { ForceTier = (ForceControlTierKind)v }));
        _doPinBox = _ui.NullIntBox("Ms_Drive_DualTorquePinBox", 96,
            v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { DualTorqueDoPin = v }));
        _baudBox = _ui.IntBox("Ms_Drive_Rs485BaudBox", 88, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { Rs485BaudRate = v }));
        _y1SlvBox = _ui.IntBox("Ms_Drive_Y1SlaveBox", 56, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { Rs485Y1SlaveId = v }));
        _y2SlvBox = _ui.IntBox("Ms_Drive_Y2SlaveBox", 56, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { Rs485Y2SlaveId = v }));
        _anScaleBox = _ui.NumBox("Ms_Drive_AnalogScaleBox", 110, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { AnalogFullScalePercent = v }));
        _rRpmBox = _ui.IntBox("Ms_Drive_RatedRpmBox", 96, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { ServoRatedRpm = v }));
        _mRpmBox = _ui.IntBox("Ms_Drive_MaxRpmBox", 96, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { ServoMaxRpm = v }));
        _rNmBox = _ui.NumBox("Ms_Drive_RatedTorqueBox", 96, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { ServoRatedTorqueNm = v }));
        _pkPctBox = _ui.IntBox("Ms_Drive_PeakTorquePctBox", 96, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { ServoMaxPeakTorquePercent = v }));
        _bRelBox = _ui.IntBox("Ms_Drive_BrakeRelBox", 96, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { BrakeReleaseDelayMs = v }));
        _bEngBox = _ui.IntBox("Ms_Drive_BrakeEngBox", 96, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { BrakeEngageDelayMs = v }));

        _doPinRow = _ui.Row("Chân DO 2 mức Moment", "Dual-Torque DO Pin", _doPinBox, "0..15 (-1 = tắt/off)", "Ms_Drive_DualTorquePinRow");
        _rs485Row = _ui.Row("RS485 Baud / ID Y1,Y2", "RS485 Baud / Slave IDs", Kit.HStack(6, _baudBox, _y1SlvBox, _y2SlvBox), "Modbus RTU");
        _analogRow = _ui.Row("Thang Analog 10V (%)", "Analog Full-Scale (%)", _anScaleBox, "100–300 %");
        Tab3 = Kit.VStack(0,
            _ui.Row("Cấp khống chế Lực", "Force Control Tier", _forceCombo, "Tier 1 / 2 / 3"),
            _doPinRow, _rs485Row, _analogRow,
            _ui.Row("Tốc độ Định mức / Max", "Servo Rated / Max RPM", _ui.Pair(_rRpmBox, "/", _mRpmBox), "rpm"),
            _ui.Row("Moment (Nm) / Đỉnh (%)", "Rated Nm / Peak %", _ui.Pair(_rNmBox, "/", _pkPctBox), "Nm / %"),
            _ui.Row("Trễ Nhả / Đóng Phanh", "Brake Release / Engage", _ui.Pair(_bRelBox, "/", _bEngBox), "ms (24V hold)"));
    }

    public StackPanel Tab2 { get; }
    public StackPanel Tab3 { get; }

    public void Refresh(bool en, MachineDriveConfigDto d, AxisDrivetrainConfigDto sel)
    {
        bool dual = d.RamTopology == RamTopologyKind.DualScrewY1Y2;
        bool isScale = d.YFeedbackMode == YFeedbackModeKind.WithLinearScale;
        MachineSettingsUiScope.SetSel(_fbCombo, d.YFeedbackMode);
        _scaleResRow.IsVisible = isScale; _servoPprRow.IsVisible = !isScale;
        MachineSettingsUiScope.SetSel(_scaleResCombo, d.YScaleResolutionUm);
        MachineSettingsUiScope.SyncInt(_servoPprBox, d.ServoFeedbackPulsesPerRev);

        MachineSettingsUiScope.RefreshAxisBar(_fbAxisBtns, d, _vm.SelectedAxisId);
        MachineSettingsUiScope.SetSel(_homingCombo, sel.HomingMethod);
        _invEncChk.Content = en ? "Invert Enc" : "Đảo Encoder";
        _invEncChk.IsChecked = sel.InvertEncoderDir;
        MachineSettingsUiScope.SyncInt(_ioMaskBox, sel.SpecialIoLowActiveMask);
        _aopdChk.Content = en ? "AOPD Laser Guard Installed" : "Có lắp Laser AOPD hợp chuẩn";
        _aopdChk.IsChecked = d.AopdLaserGuardInstalled;

        MachineSettingsUiScope.SetSel(_forceCombo, d.ForceTier);
        _doPinRow.IsVisible = d.ForceTier == ForceControlTierKind.Tier1DriveFixed;
        _rs485Row.IsVisible = d.ForceTier == ForceControlTierKind.Tier2Rs485Modbus;
        _analogRow.IsVisible = d.ForceTier == ForceControlTierKind.Tier3AnalogEm06Ax;
        MachineSettingsUiScope.SyncNullInt(_doPinBox, d.DualTorqueDoPin);
        MachineSettingsUiScope.SyncInt(_baudBox, d.Rs485BaudRate);
        MachineSettingsUiScope.SyncInt(_y1SlvBox, d.Rs485Y1SlaveId);
        MachineSettingsUiScope.SyncInt(_y2SlvBox, d.Rs485Y2SlaveId);
        _y2SlvBox.IsEnabled = dual;
        MachineSettingsUiScope.SyncNum(_anScaleBox, d.AnalogFullScalePercent);
        MachineSettingsUiScope.SyncInt(_rRpmBox, d.ServoRatedRpm);
        MachineSettingsUiScope.SyncInt(_mRpmBox, d.ServoMaxRpm);
        MachineSettingsUiScope.SyncNum(_rNmBox, d.ServoRatedTorqueNm);
        MachineSettingsUiScope.SyncInt(_pkPctBox, d.ServoMaxPeakTorquePercent);
        MachineSettingsUiScope.SyncInt(_bRelBox, d.BrakeReleaseDelayMs);
        MachineSettingsUiScope.SyncInt(_bEngBox, d.BrakeEngageDelayMs);
    }
}
