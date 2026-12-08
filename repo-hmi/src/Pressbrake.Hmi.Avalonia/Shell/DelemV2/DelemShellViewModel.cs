using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.DesignSystem.DelemV2;
using Pressbrake.Hmi.Avalonia.Features.Simulation;
using Pressbrake.Hmi.Avalonia.Ipc;
using Pressbrake.Hmi.Avalonia.Rendering;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Central view-model for Delem DA-69S UI-V2 (<c>DM-SHELL</c> + <c>DM01..DM10</c>).
/// Enforces <c>HardwareAuthorized = false</c>, dirty-navigation guard, collision START interlock,
/// PB12 ACK-vs-Source-Clear separation, and live Core IPC + 3D Sidecar synchronization.
/// </summary>
public sealed partial class DelemShellViewModel : IDisposable
{
    public static readonly string[] AllModeIds =
    [
        "DM01-PRODUCTS", "DM02-DRAWING", "DM03-TOOL-SETUP", "DM04-BEND-SEQ", "DM05-PROGRAM",
        "DM06-AUTO", "DM07-MANUAL", "DM08-SETTINGS", "DM09-MACHINE", "DM10-HELP"
    ];

    private readonly LocalIpcClient? _ipc;
    private Action<double>? _keypadCommit;

    public DelemShellViewModel(LocalIpcClient? ipc = null, DelemV2Localizer? localizer = null,
        ExternalSimStudioConfig? simConfig = null, NativePressbrakeSceneStore? sceneStore = null)
    {
        _ipc = ipc; Localizer = localizer ?? new DelemV2Localizer();
        SimConfig = simConfig ?? ExternalSimStudioConfig.Disabled; GpuBudget = new GpuResourceBudget();
        SceneStore = sceneStore ?? new NativePressbrakeSceneStore();
        SceneStore.ToggleGhostUpperTool(true); SceneStore.ToggleCreaseHighlight(true);
        if (SimConfig.Enabled)
        {
            StreamClient = new NativeSimStreamClient(SimConfig, SceneStore);
            _ = SyncSidecarViewportFocusAsync();
        }
        if (_ipc is not null) _ipc.StateChanged += RaiseTelemetryUpdated;
        SceneStore.SceneChanged += RaiseTelemetryUpdated;
        InitializeFoilSubsystem();
        InitializeCncPhysicsSubsystem();
        InitializeToolingSubsystem();
    }

    public bool HardwareAuthorized => false;
    public DelemV2Localizer Localizer { get; }
    public ExternalSimStudioConfig SimConfig { get; }
    public GpuResourceBudget GpuBudget { get; }
    public NativePressbrakeSceneStore SceneStore { get; }
    public NativeSimStreamClient? StreamClient { get; }

    public DelemViewportMetrics Metrics { get; private set; } = ResponsiveViewportService.Build(DelemViewportTier.TierXl1920x1080);
    public string ActiveMode { get; private set; } = "DM06-AUTO";
    public string PreviousMode { get; private set; } = "DM06-AUTO";
    public string AutoSubTab { get; private set; } = "main";
    public string ProgramSubTab { get; private set; } = "bend_params";
    public string ManualSubTab { get; private set; } = "manual_pos";
    public string SettingsTab { get; private set; } = "general";
    public string MachineTab { get; private set; } = "frame_3d";
    public string HelpTab { get; private set; } = "alarms";

    public List<DelemBendRow> Bends { get; } = DelemV2DemoCatalog.CreateDefaultBends();
    public List<DelemProductItem> Products { get; } = DelemV2DemoCatalog.CreateProducts();
    public List<DelemToolStationItem> Stations { get; } = DelemV2DemoCatalog.CreateStations();
    public List<DelemSegmentItem> Segments { get; } = DelemV2DemoCatalog.CreateSegments();
    public List<DelemMaterialItem> Materials { get; } = DelemV2DemoCatalog.CreateMaterials();
    public List<DelemPunchItem> Punches { get; } = DelemV2DemoCatalog.CreatePunches();
    public List<DelemSmcSlotItem> SmcSlots { get; } = DelemV2DemoCatalog.CreateSmc606Slots();
    public List<DelemAlarmItem> Alarms { get; } = DelemV2DemoCatalog.CreateAlarms();

    public int SelectedBendIndex { get; private set; } = 6;
    public int SelectedProductIndex { get; set; } = 2;
    public string ProductTypeFilter { get; set; } = "ALL";
    public bool ProductListView { get; set; }
    public string DrawingViewMode { get; set; } = "3d";
    public bool ExtraFlangeAdded { get; set; }
    public bool FoilEnabled { get; set; } = true;
    public double DrawingFlangeLenMm { get; set; } = 600.0;
    public double DrawingBendAngleDeg { get; set; } = 90.0;
    public bool ToolSegmentsView { get; set; }
    public int SelectedToolRow { get; set; } = 2;
    public bool ToolS3Flipped { get; private set; }
    public bool CollisionResolved { get; private set; }
    public bool PartFlipped { get; private set; }
    public int? MosaicSwapSourceIndex { get; set; }
    public bool GhostUpperTool { get; private set; } = true;
    public bool ToolingFocus { get; private set; }
    public bool Keylocked { get; private set; }
    public string? ActiveModal { get; private set; }
    public string? StepUnfoldSummary { get; private set; }
    public bool StepUnfoldIsError { get; private set; }

    public int StockCount { get; private set; } = 20;
    public int CycleDoneCount { get; private set; } = 6;
    public string CycleStatusText { get; private set; } = "STOPPED";
    public double ManualY { get; private set; } = 123.45;
    public double ManualTargetY { get; set; } = 516.07;
    public double ManualX1 { get; private set; } = 250.00;
    public double ManualX2 { get; private set; } = 250.00;
    public double ManualR1 { get; private set; } = 0.00;
    public double ManualR2 { get; private set; } = 0.00;
    public string ActiveJogAxis { get; set; } = "Y-axis";
    public double GeneralThickCorrMm { get; set; } = 0.20;
    public double CrowningMm { get; set; } = 0.10;
    public bool CasHintApplied { get; private set; }

    public int SelectedMaterialIndex { get; set; }
    public int SelectedPunchIndex { get; set; } = 3;
    public int SelectedAlarmIndex { get; set; }
    public int SelectedHelpTopic { get; set; }
    public string UnitLen { get; private set; } = "mm";
    public string UnitForce { get; private set; } = "kN";
    public string KeySound { get; private set; } = "on";
    public string CommandPanelSide { get; private set; } = "right";
    public bool FlightRecorderActive { get; private set; } = true;
    public bool SafeQuitVerified { get; private set; }

    public bool IsKeypadOpen { get; private set; }
    public string KeypadFieldKey { get; private set; } = "";
    public string KeypadBaseLabel { get; private set; } = "";
    public string KeypadLabel { get; private set; } = "";
    public KeypadUnitKind KeypadUnit { get; private set; }
    public string KeypadBuffer { get; private set; } = "0";
    public double KeypadMemory { get; private set; }
    public string? PendingTargetMode { get; private set; }

    public event Action? Changed;
    public event Action? TelemetryUpdated;
    public event Action? SafeQuitRequested;

    public DelemBendRow CurrentBend => Bends[Math.Clamp(SelectedBendIndex, 0, Bends.Count - 1)];
    public DelemProductItem CurrentProduct => Products[Math.Clamp(SelectedProductIndex, 0, Products.Count - 1)];
    public int UnackedAlarmCount => Alarms.Count(a => !a.Acked);
    public bool AnyStepCollision => Bends.Any(b => b.HasCollision);
    public bool IsStartPermitted =>
        !CurrentBend.HasCollision
        && !Alarms.Any(a => a.Severity == "crit" && !a.SourceCleared)
        && ActivePartPhysics is not ({ AnyDieBottomingInterlock: true } or { AnyPunchAngleCollision: true } or { AnyTonnageOverload: true });
    public string ResolveActiveMaterialCode()
    {
        if (SelectedMaterialIndex > 0 && SelectedMaterialIndex < Materials.Count)
            return MapMaterialNameToCode(Materials[SelectedMaterialIndex].Name);
        if (!FoilSim.HasImportedRealStep && !string.IsNullOrWhiteSpace(CurrentProduct.Desc))
        {
            string fromProd = MapMaterialNameToCode(CurrentProduct.Desc);
            if (fromProd != "S235JR") return fromProd;
        }
        return Materials.Count > 0 ? MapMaterialNameToCode(Materials[Math.Clamp(SelectedMaterialIndex, 0, Materials.Count - 1)].Name) : "S235JR";
    }
    public double ResolveActiveThicknessMm()
        => double.TryParse(CurrentProduct.ThickMm, NumberStyles.Float, CultureInfo.InvariantCulture, out double t) && t is >= 0.2 and <= 25.0 ? t : 2.0;
    public void SelectMaterial(int index)
    {
        SelectedMaterialIndex = Math.Clamp(index, 0, Math.Max(0, Materials.Count - 1));
        BdtDraftMaterial = ResolveActiveMaterialCode();
        ClearTrialHistory();
        _ = RefreshCncPhysicsFromCoreAsync();
        RaiseChanged();
    }
    private static string MapMaterialNameToCode(string? raw)
    {
        string s = (raw ?? string.Empty).ToUpperInvariant();
        if (s.Contains("1300", StringComparison.Ordinal) || s.Contains("HARDOX", StringComparison.Ordinal)) return "STRENX1300";
        if (s.Contains("700", StringComparison.Ordinal) || s.Contains("STRENX", StringComparison.Ordinal)) return "STRENX700MC";
        if (s.Contains("316", StringComparison.Ordinal)) return "AISI316L";
        if (s.Contains("304", StringComparison.Ordinal) || s.Contains("STAINLESS", StringComparison.Ordinal) || s.Contains("INOX", StringComparison.Ordinal)) return "AISI304";
        if (s.Contains("ALUM", StringComparison.Ordinal) || s.Contains("5052", StringComparison.Ordinal)) return "AL5052";
        return "S235JR";
    }
    public string ClockHeaderText => DateTime.Now.ToString("dd-MM-yyyy\nHH:mm", CultureInfo.InvariantCulture);
    public string ClockFullText => DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    public string FormatLen(double mm, string fmt = "F1") =>
        (UnitLen == "inch" ? mm / 25.4 : mm).ToString(
            UnitLen == "inch" ? (fmt == "F0" ? "F1" : (fmt == "F1" ? "F2" : "F3")) : fmt,
            CultureInfo.InvariantCulture);
    public string FormatForce(double kn) =>
        UnitForce == "Ton" ? (kn / 9.80665).ToString("F1", CultureInfo.InvariantCulture) : Math.Round(kn).ToString("0", CultureInfo.InvariantCulture);

    public void UpdateViewportSize(double width, double height)
    {
        var next = ResponsiveViewportService.Resolve(width, height);
        if (next != Metrics) { Metrics = next; RaiseChanged(); }
    }

    public void SetLanguage(string lang)
    {
        Localizer.SetLanguage(lang);
        _ = SendIpcFireAndForgetAsync("SetLanguage", new { languageCode = Localizer.Language });
        RaiseChanged();
    }

    public bool RequestNavigateMode(string modeId)
    {
        string norm = NormalizeModeId(modeId);
        if (IsKeypadOpen) { PendingTargetMode = norm; RaiseChanged(); return false; }
        ApplyModeSwitch(norm);
        return true;
    }

    public void ConfirmDiscardAndNavigate()
    { string? t = PendingTargetMode; CancelKeypad(); PendingTargetMode = null; if (t is not null) ApplyModeSwitch(t); else RaiseChanged(); }
    public void StayOnCurrentMode() { PendingTargetMode = null; RaiseChanged(); }
    public void SetSubTab(string sub)
    {
        if (ActiveMode == "DM06-AUTO") AutoSubTab = sub; else if (ActiveMode == "DM05-PROGRAM") ProgramSubTab = sub;
        else if (ActiveMode == "DM07-MANUAL") ManualSubTab = sub; else if (ActiveMode == "DM08-SETTINGS") SettingsTab = sub;
        else if (ActiveMode == "DM09-MACHINE") MachineTab = sub; else if (ActiveMode == "DM10-HELP") HelpTab = sub;
        RaiseChanged();
    }
    public void SelectBend(int index) { SelectedBendIndex = Math.Clamp(index, 0, Bends.Count - 1); _partCycleCompleted = false; CustomTrialMeasuredAngleDeg = null; SyncActiveSetupFilterToCurrentBend(); SyncFoilFrameToCurrentBend(); RaiseChanged(); }
    public void SetStockCount(int count) { StockCount = Math.Clamp(count, 0, 9999); RaiseChanged(); }
    public void ToggleKeylock() { Keylocked = !Keylocked; if (Keylocked) CancelKeypad(); RaiseChanged(); }
    public void ToggleGhostTool()
    {
        GhostUpperTool = !GhostUpperTool; SceneStore.ToggleGhostUpperTool(GhostUpperTool);
        _ = SendIpcFireAndForgetAsync("SetViewportFocus", new { ghostUpperTool = GhostUpperTool, creaseHighlight = true });
        _ = SyncSidecarViewportFocusAsync(); RaiseChanged();
    }
    public void ToggleToolingFocus()
    {
        ToolingFocus = !ToolingFocus; string preset = ToolingFocus ? "TOOLING_FOCUS" : "ISO_FRONT_RIGHT";
        SceneStore.SetCameraPreset(preset); _ = SendIpcFireAndForgetAsync("SetViewportFocus", new { cameraPreset = preset });
        _ = SyncSidecarViewportFocusAsync(); RaiseChanged();
    }

    public static string NormalizeModeId(string? raw) => (raw ?? "").Trim().ToUpperInvariant() switch
    {
        "DM01" or "DM01-PRODUCTS" or "PRODUCTS" => "DM01-PRODUCTS",
        "DM02" or "DM02-DRAWING" or "DRAWING" => "DM02-DRAWING",
        "DM03" or "DM03-TOOL-SETUP" or "TOOL_SETUP" => "DM03-TOOL-SETUP",
        "DM04" or "DM04-BEND-SEQ" or "BEND_SEQ" => "DM04-BEND-SEQ",
        "DM05" or "DM05-PROGRAM" or "PROGRAM" => "DM05-PROGRAM",
        "DM07" or "DM07-MANUAL" or "MANUAL" => "DM07-MANUAL",
        "DM08" or "DM08-SETTINGS" or "SETTINGS" => "DM08-SETTINGS",
        "DM09" or "DM09-MACHINE" or "MACHINE" => "DM09-MACHINE",
        "DM10" or "DM10-HELP" or "HELP" => "DM10-HELP",
        _ => "DM06-AUTO",
    };

    private void ApplyModeSwitch(string norm)
    {
        if (norm == "DM10-HELP" && ActiveMode != "DM10-HELP")
            SelectedHelpTopic = ActiveMode switch { "DM01-PRODUCTS" => 1, "DM04-BEND-SEQ" => 2, "DM07-MANUAL" or "DM09-MACHINE" => 3, _ => 0 };
        PreviousMode = ActiveMode;
        ActiveMode = norm;
        ActiveModal = null;
        MosaicSwapSourceIndex = null;
        if (norm is "DM04-BEND-SEQ" or "DM05-PROGRAM" or "DM06-AUTO") { SyncActiveSetupFilterToCurrentBend(); SyncFoilFrameToCurrentBend(); }
        RaiseChanged();
    }

    private async Task SendIpcFireAndForgetAsync(string action, object payload)
    {
        if (_ipc is not { IsConnected: true }) return;
        try { _ = await _ipc.SendCommandAsync(action, JsonSerializer.Serialize(payload, ContractJson.DefaultOptions)); } catch { }
    }

    public void RaiseChanged() => Changed?.Invoke();
    public void RaiseTelemetryUpdated() => TelemetryUpdated?.Invoke();

    public void Dispose()
    {
        if (_ipc is not null) { _ipc.StateChanged -= RaiseTelemetryUpdated; _ipc.StateChanged -= OnIpcStateChangedSyncPhysics; }
        SceneStore.SceneChanged -= RaiseTelemetryUpdated;
        SixPhase.TelemetryChanged -= OnSixPhaseTelemetry; SixPhase.CycleCompleted -= OnSixPhaseCompleted; SixPhase.Dispose();
        FoilSim.FrameUpdated -= RaiseTelemetryUpdated; FoilSim.AnimationStateChanged -= RaiseChanged;
        FoilSim.Dispose();
        StreamClient?.Dispose();
    }
}
