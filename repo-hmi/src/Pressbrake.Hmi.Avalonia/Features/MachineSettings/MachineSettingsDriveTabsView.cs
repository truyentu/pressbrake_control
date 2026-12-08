using Avalonia.Controls;
using Pressbrake.Contracts.Dto;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Kit = Pressbrake.Hmi.Avalonia.Features.Service.ServiceUiKit;

namespace Pressbrake.Hmi.Avalonia.Features.MachineSettings;

internal sealed class MachineSettingsDriveTabsView : UserControl
{
    private static readonly RamTopologyKind[] Topologies = [RamTopologyKind.DualScrewY1Y2, RamTopologyKind.SingleScrewY];
    private static readonly AxisChannelKind[] Db25Channels =
        [AxisChannelKind.Db25Axis0, AxisChannelKind.Db25Axis1, AxisChannelKind.Db25Axis2,
         AxisChannelKind.Db25Axis3, AxisChannelKind.Db25Axis4, AxisChannelKind.Db25Axis5];
    private static readonly PulseOutputModeKind[] AllPulseModes =
        [PulseOutputModeKind.PulseDirMode0, PulseOutputModeKind.PulseDirMode1, PulseOutputModeKind.PulseDirMode2,
         PulseOutputModeKind.PulseDirMode3, PulseOutputModeKind.CwCcwMode4, PulseOutputModeKind.CwCcwMode5];

    private readonly MachineSettingsViewModel _vm;
    private readonly MachineSettingsUiScope _ui;
    private readonly MachineSettingsFeedbackForceTabsView _fbForce;
    private readonly StackPanel _t0, _t1;
    private readonly Dictionary<string, Button> _axisBtns;
    private readonly Dictionary<string, CheckBox> _auxChecks = new(StringComparer.Ordinal);
    private readonly ComboBox _topoCombo, _crownChCombo, _axisChCombo, _pulseCombo;
    private readonly TextBox _bendLenBox, _screwDistBox, _scaleDistBox, _daylightBox, _strokeBox;
    private readonly TextBox _pprBox, _ngBox, _dgBox, _zmBox, _zsBox, _leadMmBox;
    private readonly CheckBox _invDirChk;

    public MachineSettingsDriveTabsView(MachineSettingsViewModel vm, Func<Control, Control> reg)
    {
        _vm = vm;
        _ui = new MachineSettingsUiScope(reg);
        _fbForce = new MachineSettingsFeedbackForceTabsView(_vm, _ui);

        _topoCombo = _ui.Combo("Ms_Drive_RamTopologyCombo", Topologies, v => _vm.MutateState(s => s.SwitchRamTopology((RamTopologyKind)v)));
        _bendLenBox = _ui.NumBox("Ms_Drive_BendingLenBox", 96, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { BendingLengthMm = v }));
        _screwDistBox = _ui.NumBox("Ms_Drive_ScrewDistBox", 96, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { ScrewCenterDistanceMm = v }));
        _scaleDistBox = _ui.NumBox("Ms_Drive_ScaleDistBox", 110, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { ScaleCenterDistanceMm = v }));
        _daylightBox = _ui.NumBox("Ms_Drive_DaylightBox", 96, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { MaxDaylightMm = v }));
        _strokeBox = _ui.NumBox("Ms_Drive_MaxStrokeBox", 96, v => _vm.MutateState(s => s.DraftDrive = s.DraftDrive with { MaxStrokeMm = v }));

        var auxPanel = Kit.HStack(8);
        foreach (string axId in new[] { "X", "R", "Z1", "Z2", "CROWN" })
        {
            string id = axId;
            var chk = _ui.Reg(new CheckBox { Name = $"Ms_Drive_AxisCheck_{id}", Content = id, FontSize = 13, Foreground = Pal.BodyInkBrush });
            chk.IsCheckedChanged += (_, _) => { if (!_ui.IsSyncing) _vm.MutateState(s => s.ToggleAuxAxis(id, chk.IsChecked == true)); };
            _auxChecks[id] = chk;
            if (id != "CROWN") auxPanel.Children.Add(chk);
        }
        _crownChCombo = _ui.Combo("Ms_Drive_CrownChannelCombo", _vm.State.GetAvailableCrownChannels(),
            v => _vm.MutateState(s => s.UpdateDriveAxis("CROWN", a => a with { Channel = (AxisChannelKind)v })));

        _t0 = Kit.VStack(0,
            _ui.Row("Cấu trúc Vitme Dầm", "Ram Screw Topology", _topoCombo, "Dual Y1+Y2 / Single Y"),
            _ui.Row("Dài chấn / Tâm 2 Vitme", "Bending / Screw Dist", _ui.Pair(_bendLenBox, "/", _screwDistBox), "mm"),
            _ui.Row("Tâm 2 Thước quang", "Linear Scale Spacing", _scaleDistBox, "mm (Dual + Scale)"),
            _ui.Row("Daylight / Hành trình", "Max Daylight / Stroke", _ui.Pair(_daylightBox, "/", _strokeBox), "mm (Stroke < Daylight)"),
            _ui.Row("Trục cử sau DB25", "Enabled Backgauge Axes", auxPanel, "X, R, Z1, Z2"),
            _ui.Row("Trục 7: Bù võng Crown", "7th Axis: Crowning", Kit.HStack(8, _auxChecks["CROWN"], _crownChCombo), "Channel"));

        var axisBar = _ui.CreateAxisBar("Ms_AxisBtn_", _vm, out _axisBtns);
        _axisChCombo = _ui.Combo("Ms_Drive_AxisChannelCombo", Db25Channels, v => UpdSelAx(a => a with { Channel = (AxisChannelKind)v }), 140);
        _pulseCombo = _ui.Combo("Ms_Drive_PulseModeCombo", AllPulseModes, v => UpdSelAx(a => a with { PulseMode = (PulseOutputModeKind)v }), 140);
        _pprBox = _ui.IntBox("Ms_Drive_MotorPprBox", 120, v => UpdSelAx(a => a with { MotorPulsesPerRev = v }));
        _ngBox = _ui.IntBox("Ms_Drive_GearNumBox", 84, v => UpdSelAx(a => a with { GearboxNum = v }));
        _dgBox = _ui.IntBox("Ms_Drive_GearDenomBox", 84, v => UpdSelAx(a => a with { GearboxDenom = v }));
        _zmBox = _ui.IntBox("Ms_Drive_PulleyMotorBox", 84, v => UpdSelAx(a => a with { PulleyTeethMotor = v }));
        _zsBox = _ui.IntBox("Ms_Drive_PulleyScrewBox", 84, v => UpdSelAx(a => a with { PulleyTeethScrew = v }));
        _leadMmBox = _ui.NumBox("Ms_Drive_ScrewLeadMmBox", 110, v => UpdSelAx(a => a with { ScrewLeadUm = (int)Math.Round(v * 1000.0) }));
        _invDirChk = _ui.Reg(new CheckBox { Name = "Ms_Drive_InvertDirCheck", FontSize = 12, Foreground = Pal.BodyInkBrush });
        _invDirChk.IsCheckedChanged += (_, _) => { if (!_ui.IsSyncing) UpdSelAx(a => a with { InvertPulseDir = _invDirChk.IsChecked == true }); };

        _t1 = Kit.VStack(2, axisBar,
            _ui.Row("Cổng & Kiểu phát xung", "Channel & Pulse Mode", Kit.HStack(6, _axisChCombo, _pulseCombo), "Mode 0..5"),
            _ui.Row("Xung lệnh / vòng Motor", "Motor Pulses / Rev", _pprBox, "pulses/rev (≤ 1.8 MHz)"),
            _ui.Row("Tỉ số Hộp số (N : D)", "Gearbox Ratio (N : D)", _ui.Pair(_ngBox, ":", _dgBox), "i_gear"),
            _ui.Row("Răng Puly (Z_m : Z_s)", "Pulley Teeth (Z_m : Z_s)", _ui.Pair(_zmBox, ":", _zsBox), "i_belt"),
            _ui.Row("Bước Vitme & Chiều", "Screw Lead & Dir", Kit.HStack(8, _leadMmBox, _invDirChk), "mm/rev (µm exact)"));

        Content = new Grid { Children = { _t0, _t1, _fbForce.Tab2, _fbForce.Tab3 } };
    }

    public void Refresh(bool en)
    {
        _ui.IsSyncing = true;
        try
        {
            var d = _vm.DraftDrive;
            bool dual = d.RamTopology == RamTopologyKind.DualScrewY1Y2;
            bool isScale = d.YFeedbackMode == YFeedbackModeKind.WithLinearScale;
            int tab = _vm.DriveSubTab;
            _t0.IsVisible = tab == 0; _t1.IsVisible = tab == 1;
            _fbForce.Tab2.IsVisible = tab == 2; _fbForce.Tab3.IsVisible = tab == 3;
            _ui.RefreshLabels(en);

            MachineSettingsUiScope.SetSel(_topoCombo, d.RamTopology);
            MachineSettingsUiScope.SyncNum(_bendLenBox, d.BendingLengthMm);
            MachineSettingsUiScope.SyncNum(_screwDistBox, d.ScrewCenterDistanceMm);
            MachineSettingsUiScope.SyncNum(_scaleDistBox, d.ScaleCenterDistanceMm);
            _screwDistBox.IsEnabled = dual;
            _scaleDistBox.IsEnabled = dual && isScale;
            MachineSettingsUiScope.SyncNum(_daylightBox, d.MaxDaylightMm);
            MachineSettingsUiScope.SyncNum(_strokeBox, d.MaxStrokeMm);
            foreach (var (id, chk) in _auxChecks) chk.IsChecked = d.Axes.First(a => a.AxisId == id).Enabled;

            var crownOptions = _vm.State.GetAvailableCrownChannels();
            if (!ReferenceEquals(_crownChCombo.ItemsSource, crownOptions)) _crownChCombo.ItemsSource = crownOptions;
            var crownAx = d.Axes[6];
            _crownChCombo.IsEnabled = crownAx.Enabled;
            if (crownAx.Enabled) MachineSettingsUiScope.SetSel(_crownChCombo, crownAx.Channel);

            MachineSettingsUiScope.RefreshAxisBar(_axisBtns, d, _vm.SelectedAxisId);
            var sel = d.Axes.FirstOrDefault(a => a.AxisId == _vm.SelectedAxisId) ?? d.Axes[0];
            var selChSrc = sel.AxisId == "CROWN" ? crownOptions : Db25Channels;
            if (!ReferenceEquals(_axisChCombo.ItemsSource, selChSrc)) _axisChCombo.ItemsSource = selChSrc;
            MachineSettingsUiScope.SetSel(_axisChCombo, sel.Channel);
            MachineSettingsUiScope.SetSel(_pulseCombo, sel.PulseMode);
            MachineSettingsUiScope.SyncInt(_pprBox, sel.MotorPulsesPerRev);
            MachineSettingsUiScope.SyncInt(_ngBox, sel.GearboxNum);
            MachineSettingsUiScope.SyncInt(_dgBox, sel.GearboxDenom);
            MachineSettingsUiScope.SyncInt(_zmBox, sel.PulleyTeethMotor);
            MachineSettingsUiScope.SyncInt(_zsBox, sel.PulleyTeethScrew);
            MachineSettingsUiScope.SyncNum(_leadMmBox, sel.ScrewLeadUm / 1000.0);
            _invDirChk.Content = en ? "Invert Dir" : "Đảo chiều";
            _invDirChk.IsChecked = sel.InvertPulseDir;

            _fbForce.Refresh(en, d, sel);
        }
        finally { _ui.IsSyncing = false; }
    }

    private void UpdSelAx(Func<AxisDrivetrainConfigDto, AxisDrivetrainConfigDto> fn) =>
        _vm.MutateState(s => s.UpdateDriveAxis(_vm.SelectedAxisId, fn));
}
