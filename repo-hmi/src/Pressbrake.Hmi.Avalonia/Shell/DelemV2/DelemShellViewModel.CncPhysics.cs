using System.Text.Json;
using Avalonia.Threading;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Hmi.Avalonia.Shell.DelemV2;

/// <summary>
/// Chặng C (<c>CNC-U6</c>) Live Core IPC integration on <see cref="DelemShellViewModel"/>:
/// real Air-Bending physics (<c>DM05/DM03</c>), <c>DIE_BOTTOMING_INTERLOCK</c> die switching,
/// 1-Trial Analytical Jacobian stroke correction (<c>DM06/DM07</c>), SQLite <c>Shop BDT</c> &amp;
/// Material Lot Calibration history (<c>DM08</c>), and 6-Phase 3D OpenGL bending cycle control.
/// Pure UI orchestration (zero Owner IP algorithms in <c>repo-hmi</c>).
/// </summary>
public sealed partial class DelemShellViewModel
{
    private bool _initialCorePhysicsSynced;
    private readonly Dictionary<int, (double DepthYMm, double MeasuredBetaDeg)> _lastTrialByStep = new();
    internal void ClearTrialHistory() => _lastTrialByStep.Clear();

    public SixPhaseBendCycleController SixPhase { get; } = new();
    public PartPhysicsSummaryDto? ActivePartPhysics { get; private set; }
    public List<ShopBdtEntryDto> ShopBdtEntries { get; } = [];
    public List<MaterialLotCalibrationDto> LotCalibrations { get; } = [];
    public TrialStrokeCorrectionDto? LatestTrialCorrection { get; private set; }
    public double? CustomTrialMeasuredAngleDeg { get; set; }
    public string SelectedLotCode { get; set; } = "LOT-DEMO";
    public string? PhysicsStatusMessage { get; private set; }
    public bool PhysicsStatusIsError { get; private set; }

    public string BdtDraftMaterial { get; set; } = "S235JR";
    public double BdtDraftThicknessMm { get; set; } = 2.0;
    public double BdtDraftDieVMm { get; set; } = 16.0;
    public double BdtDraftAngleBetaDeg { get; set; } = 90.0;
    public double BdtDraftBendDeductionMm { get; set; } = 3.85;

    public AirBendingPhysicsResultDto? CurrentStepPhysics
        => ActivePartPhysics is { StepPhysics.Count: > 0 } p ? p.StepPhysics[Math.Clamp(SelectedBendIndex, 0, p.StepPhysics.Count - 1)] : null;
    public double EffectiveTrialMeasuredAngleDeg => CustomTrialMeasuredAngleDeg ?? Math.Round(CurrentBend.AngleDeg + 0.35, 2);
    public double EffectiveCycleTimeSec => ActivePartPhysics?.DfmEffort.EstimatedBendTimeSec ?? 84.4;

    private void InitializeCncPhysicsSubsystem()
    {
        SixPhase.TelemetryChanged += OnSixPhaseTelemetry;
        SixPhase.CycleCompleted += OnSixPhaseCompleted;
        if (_ipc is not null) _ipc.StateChanged += OnIpcStateChangedSyncPhysics;
    }

    private void OnIpcStateChangedSyncPhysics()
    {
        if (_ipc is { IsConnected: true } && !_initialCorePhysicsSynced)
        {
            _initialCorePhysicsSynced = true;
            _ = RefreshAllCncPhysicsAndBdtFromCoreAsync();
        }
    }

    public async Task RefreshAllCncPhysicsAndBdtFromCoreAsync(string? dieIdOverride = null)
    {
        await RefreshToolingCatalogFromCoreAsync().ConfigureAwait(false);
        await RefreshCncPhysicsFromCoreAsync(dieIdOverride).ConfigureAwait(false);
        await RefreshShopBdtAndCalibrationsFromCoreAsync().ConfigureAwait(false);
    }

    public async Task<PartPhysicsSummaryDto?> RefreshCncPhysicsFromCoreAsync(string? dieIdOverride = null, bool forceSavePart = false)
    {
        if (_ipc is not { IsConnected: true }) return ActivePartPhysics;
        try
        {
            await EnsureCurrentPartRegisteredInCoreAsync(forceSavePart).ConfigureAwait(false);
            string payload = JsonSerializer.Serialize(
                new { partId = ResolveCorePartId(), materialCode = ResolveActiveMaterialCode(), lotCode = SelectedLotCode, dieIdOverride },
                ContractJson.DefaultOptions);
            var res = await _ipc.SendCommandAsync("EvaluatePartPhysics", payload).ConfigureAwait(false);
            if (ExtractIpcDataJson(res) is { } data && JsonSerializer.Deserialize<PartPhysicsSummaryDto>(data, ContractJson.DefaultOptions) is { } phys)
            {
                PostToUi(() => ApplyPartPhysicsSummary(phys));
                return phys;
            }
        }
        catch { }
        return ActivePartPhysics;
    }

    public void ApplyPartPhysicsSummary(PartPhysicsSummaryDto summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        ActivePartPhysics = summary;
        for (int i = 0; i < Math.Min(Bends.Count, summary.StepPhysics.Count); i++)
        {
            var sp = summary.StepPhysics[i];
            Bends[i].ForceKn = Math.Max(1, (int)Math.Round(sp.ForceGuardKn));
            if (sp.MachineY1Mm is double y1) Bends[i].YMm = Math.Round(y1, 2);
        }
        if (CurrentStepPhysics is { } cur)
        {
            CrowningMm = Math.Round(cur.CrowningTargetMm, 4);
            if (cur.MachineY1Mm is double my1) ManualTargetY = Math.Round(my1, 2);
        }
        PhysicsStatusIsError = summary.AnyDieBottomingInterlock || summary.AnyTonnageOverload;
        PhysicsStatusMessage = summary.AnyDieBottomingInterlock
            ? (Localizer.IsVi ? "⚠ KHÓA ĐỤNG ĐÁY CỐI (DIE_BOTTOMING_INTERLOCK): Bắt buộc đổi cối 85°/86°!" : "⚠ DIE_BOTTOMING_INTERLOCK: Switch to 85°/86° die!")
            : summary.AnyTonnageOverload
                ? (Localizer.IsVi ? "⚠ QUÁ TẢI LỰC ĐỈNH F_peak (TONNAGE_OVERLOAD_LOCK)!" : "⚠ PEAK FORCE OVERLOAD (TONNAGE_OVERLOAD_LOCK)!")
                : $"CNC-U6 Physics OK · F_peak={summary.MaxPeakForceKn:F1} kN · DFM={summary.DfmEffort.DfmScore0To100}/100";
        RaiseChanged();
    }

    public async Task<PartPhysicsSummaryDto?> ApplyRecommendedDieViaCoreAsync(string dieId)
    {
        if (string.IsNullOrWhiteSpace(dieId) || _ipc is not { IsConnected: true }) return ActivePartPhysics;
        try
        {
            await EnsureCurrentPartRegisteredInCoreAsync().ConfigureAwait(false);
            string payload = JsonSerializer.Serialize(
                new { partId = ResolveCorePartId(), dieId, materialCode = ResolveActiveMaterialCode(), lotCode = SelectedLotCode },
                ContractJson.DefaultOptions);
            var res = await _ipc.SendCommandAsync("ApplyRecommendedDie", payload).ConfigureAwait(false);
            if (ExtractIpcDataJson(res) is { } data && JsonSerializer.Deserialize<PartPhysicsSummaryDto>(data, ContractJson.DefaultOptions) is { } phys)
            {
                PostToUi(() => { _lastTrialByStep.Clear(); foreach (var b in Bends) b.DieLabel = dieId; ApplyPartPhysicsSummary(phys); });
                return phys;
            }
        }
        catch { }
        return ActivePartPhysics;
    }

    public void ApplyOneTrialJacobianCorrection()
    {
        if (Keylocked) return;
        double meas = EffectiveTrialMeasuredAngleDeg;
        if (_ipc is { IsConnected: true }) { _ = ApplyOneTrialJacobianViaCoreAsync(meas); return; }
        double deltaCorr = Math.Round(meas - CurrentBend.AngleDeg, 2);
        CurrentBend.CorrA1Deg = Math.Round(CurrentBend.CorrA1Deg + deltaCorr, 2);
        CurrentBend.CorrA2Deg = Math.Round(CurrentBend.CorrA2Deg + deltaCorr, 2);
        CasHintApplied = true;
        LatestTrialCorrection = new TrialStrokeCorrectionDto(
            $"OFFLINE-{CurrentBend.Step}", "S235JR", SelectedLotCode, meas, CurrentBend.AngleDeg, Math.Round(CurrentBend.AngleDeg - meas, 3),
            Math.Round(deltaCorr * 0.083, 4), Math.Round(6.6 + deltaCorr * 0.083, 4), Math.Round(-deltaCorr * 0.083, 4), Math.Round(-deltaCorr * 0.083, 4),
            Math.Round(CurrentBend.YMm - deltaCorr * 0.083, 2), Math.Round(CurrentBend.YMm - deltaCorr * 0.083, 2),
            "ANALYTICAL_JACOBIAN", false, false, "Offline UI preview — connect Core IPC to persist to SQLite.");
        CurrentBend.YMm = LatestTrialCorrection.NewMachineY1Mm ?? CurrentBend.YMm;
        RaiseChanged();
    }

    public async Task<TrialStrokeCorrectionDto?> ApplyOneTrialJacobianViaCoreAsync(double measuredAngleBetaDeg)
    {
        if (_ipc is not { IsConnected: true }) { CustomTrialMeasuredAngleDeg = measuredAngleBetaDeg; ApplyOneTrialJacobianCorrection(); return LatestTrialCorrection; }
        try
        {
            await EnsureCurrentPartRegisteredInCoreAsync().ConfigureAwait(false);
            int bendIdx = Math.Clamp(SelectedBendIndex + 1, 1, Math.Max(1, Bends.Count));
            bool hasPrev = _lastTrialByStep.TryGetValue(bendIdx, out var prev);
            string payload = JsonSerializer.Serialize(new
            {
                partId = ResolveCorePartId(), bendIndex = bendIdx, measuredAngleBetaDeg,
                observationId = $"TRIAL-{DateTime.UtcNow:HHmmssfff}-{CurrentBend.Step}",
                materialCode = ResolveActiveMaterialCode(), lotCode = SelectedLotCode,
                previousTrialDepthYMm = hasPrev ? prev.DepthYMm : (double?)null,
                previousMeasuredAngleBetaDeg = hasPrev ? prev.MeasuredBetaDeg : (double?)null,
                persistToSqlite = true,
            }, ContractJson.DefaultOptions);
            var res = await _ipc.SendCommandAsync("ApplyOneTrialJacobian", payload).ConfigureAwait(false);
            if (ExtractIpcDataJson(res) is { } data && JsonSerializer.Deserialize<TrialStrokeCorrectionDto>(data, ContractJson.DefaultOptions) is { } corr)
            {
                double appliedTrialDepth = corr.NextPunchDepthYMm - corr.DeltaDepthYMm;
                PostToUi(() =>
                {
                    _lastTrialByStep[bendIdx] = (appliedTrialDepth, corr.MeasuredAngleBetaDeg);
                    LatestTrialCorrection = corr;
                    double underbend = Math.Round(-corr.AngleErrorCoreDeg, 2);
                    CurrentBend.CorrA1Deg = Math.Round(CurrentBend.CorrA1Deg + underbend, 2);
                    CurrentBend.CorrA2Deg = Math.Round(CurrentBend.CorrA2Deg + underbend, 2);
                    CurrentBend.YMm = corr.NewMachineY1Mm is double ny1 ? Math.Round(ny1, 2) : Math.Round(CurrentBend.YMm + corr.DeltaY1Mm, 2);
                    CasHintApplied = true; PhysicsStatusIsError = false;
                    string tag = corr.MethodUsed == "SECANT_2TRIAL" ? "2-Trial Secant" : "1-Trial Jacobian";
                    PhysicsStatusMessage = $"{tag}: Δd_Y={corr.DeltaDepthYMm:+0.000;-0.000} mm, ΔY1={corr.DeltaY1Mm:+0.000;-0.000} mm (SQLite={(corr.PersistedToSqlite ? "SAVED ✓" : "SIM")})";
                    RaiseChanged();
                });
                await RefreshAllCncPhysicsAndBdtFromCoreAsync().ConfigureAwait(false);
                return corr;
            }
        }
        catch { }
        return LatestTrialCorrection;
    }

    public async Task RefreshShopBdtAndCalibrationsFromCoreAsync()
    {
        if (_ipc is not { IsConnected: true }) return;
        try
        {
            var rBdt = await _ipc.SendCommandAsync("ListShopBdt", "{}").ConfigureAwait(false);
            var rCal = await _ipc.SendCommandAsync("ListLotCalibrations", "{\"limit\":50}").ConfigureAwait(false);
            var bdtList = ExtractIpcDataJson(rBdt) is { } bj ? JsonSerializer.Deserialize<ShopBdtEntryDto[]>(bj, ContractJson.DefaultOptions) : null;
            var calList = ExtractIpcDataJson(rCal) is { } cj ? JsonSerializer.Deserialize<MaterialLotCalibrationDto[]>(cj, ContractJson.DefaultOptions) : null;
            PostToUi(() =>
            {
                if (bdtList is not null) { ShopBdtEntries.Clear(); ShopBdtEntries.AddRange(bdtList); }
                if (calList is not null) { LotCalibrations.Clear(); LotCalibrations.AddRange(calList); }
                RaiseChanged();
            });
        }
        catch { }
    }

    public async Task SaveShopBdtDraftToCoreAsync()
    {
        var entry = new ShopBdtEntryDto(
            $"BDT-{BdtDraftMaterial}-{BdtDraftThicknessMm:0.#}-V{BdtDraftDieVMm:0.#}-{BdtDraftAngleBetaDeg:0.#}",
            BdtDraftMaterial, BdtDraftThicknessMm, BdtDraftDieVMm, BdtDraftAngleBetaDeg,
            Math.Round(0.16 * BdtDraftDieVMm, 2), BdtDraftBendDeductionMm, 0.40, "SHOP_HMI", DateTime.UtcNow.ToString("O"));
        if (_ipc is { IsConnected: true })
        {
            try
            {
                var res = await _ipc.SendCommandAsync("UpsertShopBdtEntry", JsonSerializer.Serialize(entry, ContractJson.DefaultOptions)).ConfigureAwait(false);
                if (ExtractIpcDataJson(res) is { } bj && JsonSerializer.Deserialize<ShopBdtEntryDto[]>(bj, ContractJson.DefaultOptions) is { } rows)
                {
                    PostToUi(() => { ShopBdtEntries.Clear(); ShopBdtEntries.AddRange(rows); RaiseChanged(); });
                    await RefreshCncPhysicsFromCoreAsync().ConfigureAwait(false);
                    return;
                }
            }
            catch { }
        }
        ShopBdtEntries.RemoveAll(e => string.Equals(e.EntryId, entry.EntryId, StringComparison.OrdinalIgnoreCase));
        ShopBdtEntries.Add(entry);
        RaiseChanged();
    }

    private static string? ExtractIpcDataJson(CommandResult res)
        => res.ValidationErrors.FirstOrDefault(e => e.StartsWith("DATA:", StringComparison.Ordinal))?[5..];

    private static void PostToUi(Action act)
    {
        if (Dispatcher.UIThread.CheckAccess()) act();
        else Dispatcher.UIThread.Post(act);
    }
}
