using System.Globalization;
using Pressbrake.Contracts.Dto;

namespace Pressbrake.Hmi.Avalonia.Features.MachineSettings;

public sealed record MachineVariantPreset(
    string Id, string VariantMachineId, string ViLabel, string EnLabel,
    RamTopologyKind Topology, double BendingLengthMm, double ScrewDistMm, double ScaleDistMm,
    double DaylightMm, double StrokeMm, double ThroatDepthMm,
    bool HasR, bool HasZ1Z2, bool HasCrown, bool HasAopd, bool HasLinearScale, bool HasSf1Sf2);

/// <summary>
/// ViewModel for sub-tab 5 (5. 3D &amp; Simulation) inside Machine Settings:
/// synchronizes 3/5/7/8/12-axis presets with DraftDrive/DraftCalib, drives CAD .STL/.STEP
/// replacement + Pivot-Only, segmented tooling, .msim export/import, and 4 motion source modes.
/// </summary>
public sealed class MachineSettingsSimConfigViewModel
{
    public const string ModeOfflinePreview = "OFFLINE_PREVIEW";
    public const string ModeVirtualPlcHil = "VIRTUAL_PLC_HIL";
    public const string ModeLiveSmc606Ro = "LIVE_SMC606_RO";
    public const string ModeBlackboxReplay = "BLACKBOX_REPLAY";

    public static readonly IReadOnlyList<MachineVariantPreset> Presets =
    [
        new("3T", "electric_servo_pressbrake_3axis_mini", "3T Mini (SingleY)", "3T Mini (SingleY)",
            RamTopologyKind.SingleScrewY, 1250, 0, 0, 320, 150, 260, true, false, false, false, false, false),
        new("5T", "electric_servo_pressbrake_5axis_eco", "5T Tiết kiệm", "5T Economy",
            RamTopologyKind.DualScrewY1Y2, 2000, 1650, 1580, 380, 180, 350, true, false, true, false, true, false),
        new("7T", "electric_servo_pressbrake_7axis", "7T Chuẩn", "7T Standard",
            RamTopologyKind.DualScrewY1Y2, 2500, 2150, 2050, 420, 200, 400, true, true, true, true, true, false),
        new("8T", "electric_servo_pressbrake_8axis_deltax", "8T Delta-X", "8T Delta-X",
            RamTopologyKind.DualScrewY1Y2, 3200, 2750, 2650, 460, 220, 420, true, true, true, true, true, false),
        new("12T", "electric_servo_pressbrake_12axis_auto", "12T Auto (SF1/SF2)", "12T Auto (SF1/SF2)",
            RamTopologyKind.DualScrewY1Y2, 4000, 3550, 3450, 520, 260, 450, true, true, true, true, true, true),
    ];

    public static readonly IReadOnlyList<string> CanonicalCadLinks =
    [
        "E01_side_frame_L", "E01_side_frame_R", "E02_lower_bed", "E09_upper_ram",
        "E12_aopd_laser_guard", "E14_upper_punch", "E16_lower_vdie", "E18_bg_x_carriage",
        "E22_sheet_metal", "E24_top_hood", "E25_side_guards",
        "E27_sf1_arm", "E28_sf2_arm",
    ];

    private readonly MachineSettingsViewModel _owner;
    private readonly MachineSettingsSimApiClient _api;

    public MachineSettingsSimConfigViewModel(
        MachineSettingsViewModel owner,
        MachineSettingsSimApiClient? apiClient = null)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        _api = apiClient ?? new MachineSettingsSimApiClient();
        UpperSegments.Add(new(0.0, 835.0, 25.0, 25.0));
        LowerSegments.Add(new(0.0, 835.0, 0.0, 0.0));
    }

    public string ActivePresetId { get; private set; } = "7T";
    public string MachineVariantId { get; set; } = "electric_servo_pressbrake_7axis";
    public double ThroatDepthMm { get; set; } = 400.0;
    public bool Sf1Installed { get; set; }
    public bool Sf2Installed { get; set; }

    public string SelectedCadLinkId { get; set; } = "E14_upper_punch";
    public string CadFilePath { get; set; } = string.Empty;
    public double PivotXMm { get; set; }
    public double PivotYMm { get; set; }
    public double PivotZMm { get; set; }
    public bool XrayGhostEnabled { get; set; } = true;

    public string UpperToolId { get; set; } = "BIU-013";
    public string LowerToolId { get; set; } = "OZU-013";
    public double SegmentZStartMm { get; set; }
    public double SegmentLengthMm { get; set; } = 835.0;
    public double HornLeftMm { get; set; } = 25.0;
    public double HornRightMm { get; set; } = 25.0;
    public bool SegmentFlipped180Z { get; set; }
    public List<SegmentedToolSegmentSpec> UpperSegments { get; } = [];
    public List<SegmentedToolSegmentSpec> LowerSegments { get; } = [];

    public string MotionSourceMode { get; private set; } = ModeOfflinePreview;
    public string ReplayFilePath { get; set; } = string.Empty;
    public string SidecarStatus { get; private set; } = "IDLE";
    public string LastStatusMessage { get; private set; } = string.Empty;
    public string? LastErrorCode { get; private set; }
    public byte[]? LastExportedMsimBytes { get; private set; }

    public string VramBudgetDisplay => string.Format(
        CultureInfo.InvariantCulture, "{0:F1} / 128.0 MB",
        Math.Max(0.0, _owner.Shell.GpuBudget.AllocatedGpuBytes) / (1024.0 * 1024.0));

    public bool ApplyPreset(string presetId)
    {
        var p = Presets.FirstOrDefault(x => x.Id.Equals(presetId, StringComparison.OrdinalIgnoreCase));
        if (p is null) return false;
        ActivePresetId = p.Id;
        MachineVariantId = p.VariantMachineId;
        ThroatDepthMm = p.ThroatDepthMm;
        Sf1Installed = p.HasSf1Sf2;
        Sf2Installed = p.HasSf1Sf2;

        _owner.MutateState(s =>
        {
            s.SwitchRamTopology(p.Topology);
            s.ToggleAuxAxis("X", true);
            s.ToggleAuxAxis("R", p.HasR);
            s.ToggleAuxAxis("Z1", p.HasZ1Z2);
            s.ToggleAuxAxis("Z2", p.HasZ1Z2);
            s.ToggleAuxAxis("CROWN", p.HasCrown);
            s.DraftDrive = s.DraftDrive with
            {
                BendingLengthMm = p.BendingLengthMm,
                ScrewCenterDistanceMm = p.ScrewDistMm,
                ScaleCenterDistanceMm = p.ScaleDistMm,
                MaxDaylightMm = p.DaylightMm,
                MaxStrokeMm = p.StrokeMm,
                AopdLaserGuardInstalled = p.HasAopd,
                YFeedbackMode = p.HasLinearScale
                    ? YFeedbackModeKind.WithLinearScale
                    : YFeedbackModeKind.WithoutLinearScaleServoOaOb,
            };
        });
        SetStatus($"Preset {p.Id} applied ({p.BendingLengthMm:0} mm)", null);
        return true;
    }

    public void SetFeatureFlag(string flag, bool enabled)
    {
        if (flag == "SF1") { Sf1Installed = enabled; Notify(); return; }
        if (flag == "SF2") { Sf2Installed = enabled; Notify(); return; }
        _owner.MutateState(s =>
        {
            if (flag == "LINEAR_SCALE")
                s.DraftDrive = s.DraftDrive with
                {
                    YFeedbackMode = enabled
                        ? YFeedbackModeKind.WithLinearScale
                        : YFeedbackModeKind.WithoutLinearScaleServoOaOb,
                };
            else if (flag == "AOPD")
                s.DraftDrive = s.DraftDrive with { AopdLaserGuardInstalled = enabled };
            else if (flag == "CROWN")
                s.ToggleAuxAxis("CROWN", enabled);
        });
    }

    public async Task<bool> Generate3DVariantAsync(CancellationToken ct = default)
    {
        var res = await _api.GenerateVariantAsync(
            MachineVariantId, ActivePresetId, _owner.DraftDrive, _owner.DraftCalib,
            ThroatDepthMm, Sf1Installed, Sf2Installed, ct).ConfigureAwait(false);
        return ApplyApiOutcome(res, $"Variant {MachineVariantId} generated");
    }

    public async Task<bool> UploadCadAndPivotAsync(byte[]? payloadBytes = null, CancellationToken ct = default)
    {
        if (!MachineSettingsSimApiClient.TryValidateCadFileName(CadFilePath, out string safeName))
            return Fail("INVALID_CAD_FILENAME", "Invalid .STL/.STEP file path.");

        byte[] data = payloadBytes ?? (File.Exists(CadFilePath) ? await File.ReadAllBytesAsync(CadFilePath, ct).ConfigureAwait(false) : []);
        if (data.Length == 0) return Fail("CAD_FILE_NOT_FOUND", "CAD file missing or empty.");

        string defVis = XrayGhostEnabled ? "XRAY_GHOST" : "SOLID";
        var up = await _api.UploadCadAssetAsync(
            MachineVariantId, SelectedCadLinkId, safeName, data, defVis, ct).ConfigureAwait(false);
        if (!up.Ok) return ApplyApiOutcome(up, "");

        bool hasPivot = Math.Abs(PivotXMm) > 1e-9 || Math.Abs(PivotYMm) > 1e-9 || Math.Abs(PivotZMm) > 1e-9;
        if (!hasPivot)
            return ApplyApiOutcome(up, $"CAD {safeName} -> {SelectedCadLinkId}");

        string? jointId = MachineSettingsSimApiClient.ResolveJointIdForLink(up.Body, SelectedCadLinkId);
        if (string.IsNullOrWhiteSpace(jointId))
        {
            var manRes = await _api.GetMachineManifestAsync(MachineVariantId, ct).ConfigureAwait(false);
            if (manRes.Ok) jointId = MachineSettingsSimApiClient.ResolveJointIdForLink(manRes.Body, SelectedCadLinkId);
        }
        if (string.IsNullOrWhiteSpace(jointId))
            return ApplyApiOutcome(up, $"CAD {safeName} -> {SelectedCadLinkId} (root link)");

        var piv = await _api.ApplyPivotOnlyAsync(
            MachineVariantId, jointId, PivotXMm, PivotYMm, PivotZMm, keepWorldPose: true, ct).ConfigureAwait(false);
        return ApplyApiOutcome(piv, $"CAD {safeName} -> {SelectedCadLinkId} ({jointId})");
    }

    public void AddToolSegment()
    {
        double len = Math.Clamp(SegmentLengthMm, 10.0, 6000.0);
        double offset = UpperSegments.Sum(s => s.LengthMm);
        UpperSegments.Add(new(offset, len, Math.Max(0.0, HornLeftMm), Math.Max(0.0, HornRightMm)));
        LowerSegments.Add(new(offset, len, 0.0, 0.0));
        SetStatus($"Segments: {UpperSegments.Count}", null);
    }

    public void ResetToolSegments()
    {
        UpperSegments.Clear(); LowerSegments.Clear();
        double len = Math.Clamp(SegmentLengthMm, 10.0, 6000.0);
        UpperSegments.Add(new(0.0, len, Math.Max(0.0, HornLeftMm), Math.Max(0.0, HornRightMm)));
        LowerSegments.Add(new(0.0, len, 0.0, 0.0));
        Notify();
    }

    public async Task<bool> ApplySegmentedToolingAsync(CancellationToken ct = default)
    {
        var upper = new SegmentedToolStationSpec("ST-U1", UpperToolId, SegmentZStartMm, SegmentFlipped180Z, UpperSegments);
        var lower = new SegmentedToolStationSpec("ST-L1", LowerToolId, SegmentZStartMm, false, LowerSegments);
        var res = await _api.ApplySegmentedToolingAsync(
            MachineVariantId, _owner.DraftDrive.BendingLengthMm, [upper], [lower], ct).ConfigureAwait(false);
        return ApplyApiOutcome(res, $"Tooling applied ({UpperSegments.Count} seg)");
    }

    public async Task<bool> ExportMsimAsync(CancellationToken ct = default)
    {
        var (res, bytes) = await _api.ExportPackageAsync(MachineVariantId, ct).ConfigureAwait(false);
        if (res.Ok) LastExportedMsimBytes = bytes;
        return ApplyApiOutcome(res, $"Exported .msim ({bytes.Length} B)");
    }

    public async Task<bool> ImportMsimAsync(byte[]? msimBytes = null, CancellationToken ct = default)
    {
        byte[] data = msimBytes ?? LastExportedMsimBytes ?? [];
        var res = await _api.ImportPackageAsync(data, ct).ConfigureAwait(false);
        return ApplyApiOutcome(res, $"Imported .msim ({data.Length} B)");
    }

    public async Task<bool> SetMotionSourceModeAsync(string mode, CancellationToken ct = default)
    {
        if (mode is not (ModeOfflinePreview or ModeVirtualPlcHil or ModeLiveSmc606Ro or ModeBlackboxReplay))
            return Fail("INVALID_MOTION_SOURCE", "Unknown motion source mode.");
        bool wasHil = MotionSourceMode == ModeVirtualPlcHil;
        MotionSourceMode = mode;
        if (wasHil && mode != ModeVirtualPlcHil)
            await _api.SetHilConnectionAsync(MachineVariantId, false, ct: ct).ConfigureAwait(false);
        if (mode == ModeVirtualPlcHil)
        {
            var res = await _api.SetHilConnectionAsync(MachineVariantId, true, "127.0.0.1", 1502, ct).ConfigureAwait(false);
            return ApplyApiOutcome(res, "VirtualPLC HIL connected (127.0.0.1)");
        }
        SetStatus($"Motion source: {mode}", null);
        return true;
    }

    public async Task<bool> LoadReplayAsync(CancellationToken ct = default)
    {
        var res = await _api.LoadReplayAsync(MachineVariantId, ReplayFilePath, ct).ConfigureAwait(false);
        return ApplyApiOutcome(res, "Replay loaded");
    }

    public async Task<bool> ControlReplayAsync(string action, int? index = null, CancellationToken ct = default)
    {
        var res = await _api.ControlReplayAsync(MachineVariantId, action, index, ct).ConfigureAwait(false);
        return ApplyApiOutcome(res, $"Replay: {action}");
    }

    public async Task<bool> RefreshHealthAsync(CancellationToken ct = default)
    {
        var res = await _api.GetHealthAsync(ct).ConfigureAwait(false);
        SidecarStatus = res.Ok ? "ONLINE (127.0.0.1)" : $"OFFLINE ({res.Code})";
        Notify();
        return res.Ok;
    }

    private bool ApplyApiOutcome(SimApiResult res, string okMsg)
    {
        if (res.Ok) { SidecarStatus = "ONLINE (127.0.0.1)"; SetStatus(okMsg, null); return true; }
        if (res.StatusCode == 0) SidecarStatus = $"OFFLINE ({res.Code})";
        return Fail(res.Code, string.IsNullOrWhiteSpace(res.Body) ? res.Code : res.Body);
    }

    private bool Fail(string code, string msg) { SetStatus(msg, code); return false; }
    private void SetStatus(string msg, string? err) { LastStatusMessage = msg; LastErrorCode = err; Notify(); }
    private void Notify() => _owner.Shell.RaiseShellChanged();
}
