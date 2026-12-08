using Avalonia.Controls;
using Avalonia.Media;
using Pressbrake.Contracts.Dto;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Kit = Pressbrake.Hmi.Avalonia.Features.Service.ServiceUiKit;

namespace Pressbrake.Hmi.Avalonia.Features.MachineSettings;

/// <summary>
/// Touch UI view for sub-tab 5 (5. 3D &amp; Simulation) inside Machine Settings (DRIVE):
/// 3/5/7/8/12-axis machine variant presets, throatDepthMm &amp; feature flags, CAD/Tooling/.msim
/// panel, 4 motion source modes (Offline / HIL / Live RO / Replay), and sidecar VRAM status.
/// </summary>
internal sealed class MachineSettingsSimTabView : UserControl
{
    private static readonly (string Mode, string BtnId, string Vi, string En)[] MotionModes =
    [
        (MachineSettingsSimConfigViewModel.ModeOfflinePreview, "Ms_Sim_Mode_Offline", "Offline Preview", "Offline Preview"),
        (MachineSettingsSimConfigViewModel.ModeVirtualPlcHil, "Ms_Sim_Mode_Hil", "VirtualPLC HIL (127.0.0.1)", "VirtualPLC HIL (127.0.0.1)"),
        (MachineSettingsSimConfigViewModel.ModeLiveSmc606Ro, "Ms_Sim_Mode_LiveRo", "Live SMC606 Twin (RO)", "Live SMC606 Twin (RO)"),
        (MachineSettingsSimConfigViewModel.ModeBlackboxReplay, "Ms_Sim_Mode_Replay", "Blackbox .jsonl Replay", "Blackbox .jsonl Replay"),
    ];

    private readonly MachineSettingsViewModel _vm;
    private readonly MachineSettingsSimConfigViewModel _sim;
    private readonly MachineSettingsUiScope _ui;
    private readonly MachineSettingsToolingCadPanel _cadToolPanel;
    private readonly Dictionary<string, Button> _presetBtns = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Button> _modeBtns = new(StringComparer.Ordinal);
    private readonly TextBox _variantIdBox, _throatBox, _replayPathBox;
    private readonly CheckBox _scaleChk, _aopdChk, _crownChk, _sf1Chk, _sf2Chk;
    private readonly Button _genBtn, _probeBtn, _repLoadBtn, _repPlayBtn, _repPauseBtn, _repStepBtn, _repFaultBtn;
    private readonly TextBlock _hdr1, _hdr4, _statusTb, _vramTb;

    public MachineSettingsSimTabView(MachineSettingsViewModel vm, Func<Control, Control> reg)
    {
        _vm = vm;
        _sim = vm.SimConfig;
        _ui = new MachineSettingsUiScope(reg);
        _cadToolPanel = new MachineSettingsToolingCadPanel(_sim, _ui);

        _hdr1 = Kit.Text(null, _ui.Font, 13, Pal.SkyPrimaryBtnTealBrush, true);
        var presetBar = Kit.HStack(6);
        foreach (var p in MachineSettingsSimConfigViewModel.Presets)
        {
            string pid = p.Id;
            var btn = _ui.Reg(Kit.OutlineBtn($"Ms_Sim_Preset_{pid}", p.ViLabel, () => _sim.ApplyPreset(pid), new(10, 6), 12));
            _presetBtns[pid] = btn;
            presetBar.Children.Add(btn);
        }

        _variantIdBox = _ui.Reg(Kit.Box("Ms_Sim_VariantIdBox", 250, () => _ui.IsSyncing, s => _sim.MachineVariantId = s));
        _throatBox = _ui.NumBox("Ms_Sim_ThroatDepthBox", 96, v => _sim.ThroatDepthMm = v);
        _scaleChk = MakeFlagCheck("Ms_Sim_Flag_LinearScale", "LinearScale", "LINEAR_SCALE");
        _aopdChk = MakeFlagCheck("Ms_Sim_Flag_Aopd", "AOPD", "AOPD");
        _crownChk = MakeFlagCheck("Ms_Sim_Flag_Crown", "Crown", "CROWN");
        _sf1Chk = MakeFlagCheck("Ms_Sim_Flag_Sf1", "SF1", "SF1");
        _sf2Chk = MakeFlagCheck("Ms_Sim_Flag_Sf2", "SF2", "SF2");
        _genBtn = _ui.Reg(Kit.SolidBtn("Ms_Sim_GenerateBtn", "", Kit.GreenDryRunBrush, Pal.WhiteBrush,
            () => _ = _sim.Generate3DVariantAsync(), new(14, 7), 13));

        _hdr4 = Kit.Text(null, _ui.Font, 13, Pal.SkyPrimaryBtnTealBrush, true);
        var modeBar = Kit.HStack(6);
        foreach (var (mode, btnId, vi, _) in MotionModes)
        {
            string m = mode;
            var btn = _ui.Reg(Kit.OutlineBtn(btnId, vi, () => _ = _sim.SetMotionSourceModeAsync(m), new(10, 6), 12));
            _modeBtns[m] = btn;
            modeBar.Children.Add(btn);
        }

        _replayPathBox = _ui.Reg(Kit.Box("Ms_Sim_ReplayPathBox", 220, () => _ui.IsSyncing, s => _sim.ReplayFilePath = s));
        _repLoadBtn = _ui.Reg(Kit.OutlineBtn("Ms_Sim_ReplayLoadBtn", "Load", () => _ = _sim.LoadReplayAsync(), new(9, 5), 12));
        _repPlayBtn = _ui.Reg(Kit.OutlineBtn("Ms_Sim_ReplayPlayBtn", "Play", () => _ = _sim.ControlReplayAsync("play"), new(9, 5), 12));
        _repPauseBtn = _ui.Reg(Kit.OutlineBtn("Ms_Sim_ReplayPauseBtn", "Pause", () => _ = _sim.ControlReplayAsync("pause"), new(9, 5), 12));
        _repStepBtn = _ui.Reg(Kit.OutlineBtn("Ms_Sim_ReplayStepBtn", "Step", () => _ = _sim.ControlReplayAsync("step"), new(9, 5), 12));
        _repFaultBtn = _ui.Reg(Kit.OutlineBtn("Ms_Sim_ReplayFaultBtn", "Jump-to-Fault", () => _ = _sim.ControlReplayAsync("jump_to_fault"), new(9, 5), 12));
        _probeBtn = _ui.Reg(Kit.OutlineBtn("Ms_Sim_ProbeHealthBtn", "Check Sidecar", () => _ = _sim.RefreshHealthAsync(), new(10, 5), 12));

        _statusTb = _ui.Reg(Kit.Text("Ms_Sim_StatusText", _ui.Font, 12, Pal.ClockInkBrush, true));
        _statusTb.TextWrapping = TextWrapping.Wrap;
        _vramTb = _ui.Reg(Kit.Text("Ms_Sim_VramText", _ui.Font, 12, Pal.SkyPrimaryBtnTealBrush, true));

        Content = Kit.VStack(5,
            _hdr1,
            _ui.Row("Preset Biến thể Máy", "Machine Variant Presets", presetBar, "3/5/7/8/12T"),
            _ui.Row("Mã Biến thể / Họng C", "Variant ID / Throat Depth",
                Kit.HStack(8, _variantIdBox, _throatBox, _genBtn), "mm"),
            _ui.Row("Cờ Phần cứng 3D", "3D Hardware Features",
                Kit.HStack(10, _scaleChk, _aopdChk, _crownChk, _sf1Chk, _sf2Chk), "Sync Drive"),
            _cadToolPanel,
            _hdr4,
            _ui.Row("Nguồn Mô phỏng", "Motion Source Mode", modeBar, "127.0.0.1"),
            _ui.Row("Blackbox .jsonl Replay", "Blackbox .jsonl Replay",
                Kit.HStack(6, _replayPathBox, _repLoadBtn, _repPlayBtn, _repPauseBtn, _repStepBtn, _repFaultBtn), ".jsonl"),
            _ui.Row("Sidecar & Ngân sách GPU", "Sidecar & GPU Budget",
                Kit.HStack(10, _probeBtn, _vramTb, _statusTb), "<= 128 MB"));
    }

    public void Refresh(bool en, bool busy)
    {
        _ui.IsSyncing = true;
        try
        {
            _ui.RefreshLabels(en);
            _hdr1.Text = en ? "1. Multi-Variant Machine Preset & Parametric Frame"
                : "1. Preset Biến thể Máy & Khung Máy Tham Số (3/5/7/8/12 Trục)";
            _hdr4.Text = en ? "4. Motion Source Mode & Sidecar Telemetry"
                : "4. Chế độ Nguồn Mô phỏng (Motion Source) & Trạng thái Sidecar";
            _genBtn.Content = en ? "Generate 3D Variant" : "Sinh lại mô hình 3D";
            _probeBtn.Content = en ? "Check Sidecar" : "Kiểm Sidecar";

            foreach (var p in MachineSettingsSimConfigViewModel.Presets)
            {
                var b = _presetBtns[p.Id];
                b.Content = en ? p.EnLabel : p.ViLabel;
                bool active = _sim.ActivePresetId.Equals(p.Id, StringComparison.OrdinalIgnoreCase);
                b.Background = active ? Pal.MenuRowTealBrush : Kit.SoftBtnBg;
                b.Foreground = active ? Pal.WhiteBrush : Pal.BodyInkBrush;
            }
            foreach (var (mode, _, vi, enTxt) in MotionModes)
            {
                var b = _modeBtns[mode];
                b.Content = en ? enTxt : vi;
                bool active = _sim.MotionSourceMode == mode;
                b.Background = active ? Pal.MenuRowTealBrush : Kit.SoftBtnBg;
                b.Foreground = active ? Pal.WhiteBrush : Pal.BodyInkBrush;
            }

            if (_variantIdBox.Text != _sim.MachineVariantId) _variantIdBox.Text = _sim.MachineVariantId;
            MachineSettingsUiScope.SyncNum(_throatBox, _sim.ThroatDepthMm);
            if (_replayPathBox.Text != _sim.ReplayFilePath) _replayPathBox.Text = _sim.ReplayFilePath;

            var d = _vm.DraftDrive;
            _scaleChk.IsChecked = d.YFeedbackMode == YFeedbackModeKind.WithLinearScale;
            _aopdChk.IsChecked = d.AopdLaserGuardInstalled;
            _crownChk.IsChecked = d.Axes.First(a => a.AxisId == "CROWN").Enabled;
            _sf1Chk.IsChecked = _sim.Sf1Installed;
            _sf2Chk.IsChecked = _sim.Sf2Installed;

            _vramTb.Text = $"VRAM: {_sim.VramBudgetDisplay}";
            string detail = string.IsNullOrWhiteSpace(_sim.LastStatusMessage) ? "" : $" | {_sim.LastStatusMessage}";
            _statusTb.Text = $"{_sim.SidecarStatus}{detail}";
            _genBtn.IsEnabled = !busy;
            _cadToolPanel.Refresh(en, busy);
        }
        finally { _ui.IsSyncing = false; }
    }

    private CheckBox MakeFlagCheck(string name, string label, string flagKey)
    {
        var chk = _ui.Reg(new CheckBox { Name = name, Content = label, FontSize = 12, Foreground = Pal.BodyInkBrush });
        chk.IsCheckedChanged += (_, _) => { if (!_ui.IsSyncing) _sim.SetFeatureFlag(flagKey, chk.IsChecked == true); };
        return chk;
    }
}
