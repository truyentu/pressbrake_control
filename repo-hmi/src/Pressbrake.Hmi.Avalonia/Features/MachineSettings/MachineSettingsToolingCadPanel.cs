using Avalonia.Controls;
using Avalonia.Media;
using Pal = Pressbrake.Hmi.Avalonia.DesignSystem.Tokens.IndustrialPalette;
using Kit = Pressbrake.Hmi.Avalonia.Features.Service.ServiceUiKit;

namespace Pressbrake.Hmi.Avalonia.Features.MachineSettings;

/// <summary>
/// Modular touch UI panel inside sub-tab 5 (5. 3D &amp; Simulation) handling per-link CAD
/// .STL/.STEP replacement + Pivot-Only + XRAY_GHOST, segmented ToolSet/Tooling setup,
/// and .msim self-contained package export/import.
/// </summary>
internal sealed class MachineSettingsToolingCadPanel : UserControl
{
    private readonly MachineSettingsSimConfigViewModel _sim;
    private readonly MachineSettingsUiScope _ui;
    private readonly ComboBox _cadLinkCombo;
    private readonly TextBox _cadPathBox, _pivXBox, _pivYBox, _pivZBox;
    private readonly CheckBox _xrayChk, _flipChk;
    private readonly TextBox _punchBox, _dieBox, _zStartBox, _segLenBox, _hornLBox, _hornRBox;
    private readonly Button _uploadCadBtn, _addSegBtn, _resetSegBtn, _applyToolBtn, _exportBtn, _importBtn;
    private readonly TextBlock _cadHdr, _toolHdr, _segInfoTb;

    public MachineSettingsToolingCadPanel(MachineSettingsSimConfigViewModel sim, MachineSettingsUiScope ui)
    {
        _sim = sim;
        _ui = ui;

        _cadHdr = Kit.Text(null, _ui.Font, 13, Pal.SkyPrimaryBtnTealBrush, true);
        _cadLinkCombo = _ui.Combo("Ms_Sim_CadLinkCombo", MachineSettingsSimConfigViewModel.CanonicalCadLinks,
            v => _sim.SelectedCadLinkId = (string)v, 200);
        _cadPathBox = _ui.Reg(Kit.Box("Ms_Sim_CadPathBox", 250, () => _ui.IsSyncing, s => _sim.CadFilePath = s));
        _pivXBox = _ui.NumBox("Ms_Sim_PivotXBox", 68, v => _sim.PivotXMm = v);
        _pivYBox = _ui.NumBox("Ms_Sim_PivotYBox", 68, v => _sim.PivotYMm = v);
        _pivZBox = _ui.NumBox("Ms_Sim_PivotZBox", 68, v => _sim.PivotZMm = v);
        _xrayChk = _ui.Reg(new CheckBox { Name = "Ms_Sim_XrayGhostCheck", FontSize = 12, Foreground = Pal.BodyInkBrush });
        _xrayChk.IsCheckedChanged += (_, _) => { if (!_ui.IsSyncing) _sim.XrayGhostEnabled = _xrayChk.IsChecked == true; };
        _uploadCadBtn = _ui.Reg(Kit.SolidBtn("Ms_Sim_UploadCadBtn", "", Pal.SkyPrimaryBtnTealBrush, Pal.WhiteBrush,
            () => _ = _sim.UploadCadAndPivotAsync(), new(12, 6), 12));

        _toolHdr = Kit.Text(null, _ui.Font, 13, Pal.SkyPrimaryBtnTealBrush, true);
        _punchBox = _ui.Reg(Kit.Box("Ms_Sim_PunchToolBox", 150, () => _ui.IsSyncing, s => _sim.UpperToolId = s));
        _dieBox = _ui.Reg(Kit.Box("Ms_Sim_DieToolBox", 150, () => _ui.IsSyncing, s => _sim.LowerToolId = s));
        _zStartBox = _ui.NumBox("Ms_Sim_SegZStartBox", 76, v => _sim.SegmentZStartMm = v);
        _segLenBox = _ui.NumBox("Ms_Sim_SegLenBox", 76, v => _sim.SegmentLengthMm = v);
        _hornLBox = _ui.NumBox("Ms_Sim_HornLeftBox", 66, v => _sim.HornLeftMm = v);
        _hornRBox = _ui.NumBox("Ms_Sim_HornRightBox", 66, v => _sim.HornRightMm = v);
        _flipChk = _ui.Reg(new CheckBox { Name = "Ms_Sim_Flip180ZCheck", FontSize = 12, Foreground = Pal.BodyInkBrush });
        _flipChk.IsCheckedChanged += (_, _) => { if (!_ui.IsSyncing) _sim.SegmentFlipped180Z = _flipChk.IsChecked == true; };

        _addSegBtn = _ui.Reg(Kit.OutlineBtn("Ms_Sim_AddSegBtn", "+ Seg", _sim.AddToolSegment, new(10, 5), 12));
        _resetSegBtn = _ui.Reg(Kit.OutlineBtn("Ms_Sim_ResetSegBtn", "Reset", _sim.ResetToolSegments, new(10, 5), 12));
        _applyToolBtn = _ui.Reg(Kit.SolidBtn("Ms_Sim_ApplyToolingBtn", "", Kit.GreenDryRunBrush, Pal.WhiteBrush,
            () => _ = _sim.ApplySegmentedToolingAsync(), new(12, 6), 12));
        _exportBtn = _ui.Reg(Kit.OutlineBtn("Ms_Sim_ExportMsimBtn", "", () => _ = _sim.ExportMsimAsync(), new(12, 6), 12));
        _importBtn = _ui.Reg(Kit.OutlineBtn("Ms_Sim_ImportMsimBtn", "", () => _ = _sim.ImportMsimAsync(), new(12, 6), 12));
        _segInfoTb = _ui.Reg(Kit.Text("Ms_Sim_SegSummaryText", _ui.Font, 12, Pal.ContextInkBrush));

        Content = Kit.VStack(4,
            _cadHdr,
            _ui.Row("Cụm máy E01..E28", "Target Link E01..E28", Kit.HStack(8, _cadLinkCombo, _xrayChk), "XRAY_GHOST"),
            _ui.Row("Đường dẫn .STL / .STEP", "CAD .STL / .STEP Path", _cadPathBox, "Safe path"),
            _ui.Row("Tọa độ Pivot-Only (X/Y/Z)", "Pivot-Only (X/Y/Z)",
                Kit.HStack(6, _pivXBox, _pivYBox, _pivZBox, _uploadCadBtn), "mm"),
            _toolHdr,
            _ui.Row("Chày / Cối (ToolSet)", "Upper Punch / Lower Die", _ui.Pair(_punchBox, "/", _dieBox), "Catalog ID"),
            _ui.Row("Đoạn Z / Chiều dài / Xoay", "Z Start / Length / Flip",
                Kit.HStack(6, _zStartBox, _segLenBox, _flipChk), "mm"),
            _ui.Row("Tai sừng Trái / Phải", "Horn Left / Right",
                Kit.HStack(6, _hornLBox, _hornRBox, _addSegBtn, _resetSegBtn, _segInfoTb), "mm"),
            _ui.Row("Khuôn phân đoạn & .msim", "Segmented Tooling & .msim",
                Kit.HStack(8, _applyToolBtn, _exportBtn, _importBtn), "Clone pkg"));
    }

    public void Refresh(bool en, bool busy)
    {
        _cadHdr.Text = en ? "2. CAD .STL/.STEP Replacement & Pivot-Only (E01..E28)"
            : "2. Nạp CAD .STL/.STEP theo cụm E01..E28 & Pivot-Only";
        _toolHdr.Text = en ? "3. Segmented Tooling (ToolSet) & .msim Package"
            : "3. Khuôn phân đoạn (ToolSet/Tooling) & Gói .msim";
        _xrayChk.Content = "XRAY_GHOST";
        _flipChk.Content = en ? "Flip 180° Z" : "Xoay 180° Z";
        _uploadCadBtn.Content = en ? "Upload & Replace Mesh" : "Nạp & Thay cụm Mesh";
        _applyToolBtn.Content = en ? "Apply Segmented Tooling" : "Áp dụng khuôn phân đoạn";
        _exportBtn.Content = en ? "Export .msim" : "Xuất gói .msim";
        _importBtn.Content = en ? "Import .msim" : "Nhập gói .msim";
        _segInfoTb.Text = $"{_sim.UpperSegments.Count} seg";

        MachineSettingsUiScope.SetSel(_cadLinkCombo, _sim.SelectedCadLinkId);
        if (_cadPathBox.Text != _sim.CadFilePath) _cadPathBox.Text = _sim.CadFilePath;
        MachineSettingsUiScope.SyncNum(_pivXBox, _sim.PivotXMm);
        MachineSettingsUiScope.SyncNum(_pivYBox, _sim.PivotYMm);
        MachineSettingsUiScope.SyncNum(_pivZBox, _sim.PivotZMm);
        _xrayChk.IsChecked = _sim.XrayGhostEnabled;

        if (_punchBox.Text != _sim.UpperToolId) _punchBox.Text = _sim.UpperToolId;
        if (_dieBox.Text != _sim.LowerToolId) _dieBox.Text = _sim.LowerToolId;
        MachineSettingsUiScope.SyncNum(_zStartBox, _sim.SegmentZStartMm);
        MachineSettingsUiScope.SyncNum(_segLenBox, _sim.SegmentLengthMm);
        MachineSettingsUiScope.SyncNum(_hornLBox, _sim.HornLeftMm);
        MachineSettingsUiScope.SyncNum(_hornRBox, _sim.HornRightMm);
        _flipChk.IsChecked = _sim.SegmentFlipped180Z;

        _uploadCadBtn.IsEnabled = _applyToolBtn.IsEnabled = _exportBtn.IsEnabled = _importBtn.IsEnabled = !busy;
    }
}
