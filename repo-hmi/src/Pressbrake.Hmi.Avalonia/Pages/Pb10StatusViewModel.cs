using System.Globalization;
using Pressbrake.Contracts.Dto;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record SimAxisSample(string AxisId, double? CommandMm, double? EncoderMm, string Quality = "VALID_SIM", bool Active = true, bool Moving = false, bool Busy = false, string Source = "SIM_FEEDBACK", string Unit = "mm", double? ToleranceMm = 0.02);
public sealed record SimIoSample(string ChannelId, string Label, bool? State, string Quality = "VALID_SIM", string Source = "SIM_IO_READBACK");
public sealed record SimAnalogSample(string ChannelId, string Label, double? Value, string Unit = "V", bool Configured = false, string Quality = "UNCONFIGURED", string Source = "SIM_ANALOG");
public sealed record SimStatusFrame(string SessionEpoch, long Sequence, long SampledAtMs, long ReceivedAtMs, string Source = "SIM-MAP-1", string ClockDomain = "SIM_MONOTONIC", string SequencerPhase = "IDLE", bool StoppedEvidence = true, IReadOnlyList<SimAxisSample>? Axes = null, IReadOnlyList<SimIoSample>? DigitalInputs = null, IReadOnlyList<SimIoSample>? DigitalOutputs = null, IReadOnlyList<SimAnalogSample>? AnalogInputs = null, IReadOnlyList<SimAnalogSample>? AnalogOutputs = null, bool IsCorrelatedStopEvidence = false, string? CorrelatedStopId = null, string? StopScope = null);
public sealed record AxisStatusRow(string AxisId, string SetText, string ActualText, string TagCode, string TagDisplayText);
public sealed record IoStatusRow(string ChannelId, string Label, string StateText, string Quality, string Source);
public sealed record AnalogStatusRow(string ChannelId, string Label, string ValueText, bool Configured, string Quality);
public sealed record AxisDetailSnapshot(string AxisId, string TargetText, string CommandText, string ActualFeedbackText, string LastRawValueText, string Quality, string ReasonCode, string Source, long? SampleAgeMs, long Sequence, string SessionEpoch, string ToleranceText);

public sealed class Pb10StatusViewModel(KioskShellViewModel shell) : IDisposable
{
    private static readonly string[] SingleOrder = ["Y", "X", "R", "Z1", "Z2"], DualOrder = ["Y1", "Y2", "X", "R", "Z1", "Z2"], ValidPhases = ["IDLE", "POSITIONING", "APPROACH", "BEND", "DWELL", "RETURN", "COMPLETE", "FAULT"];
    private static readonly SimIoSample[] FallbackDi = [new("DI.SIM1", "Safety Loop", null, "UNKNOWN")], FallbackDo = [new("DO.SIM1", "Brake Release", null, "UNKNOWN")];
    private string? _detailAxisId;

    public KioskShellViewModel Shell { get; } = shell ?? throw new ArgumentNullException(nameof(shell));
    public bool IsDualYProfile => Shell.CurrentProfileCode == "Y1Y2";
    public string TopBannerText => HasFreshFrame(out _) ? Shell.Localizer["pb10.sim_ready"] : Shell.Localizer["pb10.sim_nodata"];
    public string ClockDisplay => "08:00";
    public string FooterProfileMark => $"{Shell.CurrentProfileCode} · SIM";
    public string Supply24VDisplay => "—";
    public string IoOverloadDisplay => "—";
    public PendingStopRecord? PendingStop => Shell.PendingStop;
    public string StopState => Shell.StopState;
    public string SequencerPhaseCode => HasFreshFrame(out var f) && ValidPhases.Contains(f.SequencerPhase, StringComparer.Ordinal) ? f.SequencerPhase : "UNMAPPED_PHASE";
    public string SequencerPhaseDisplay => SequencerPhaseCode == "UNMAPPED_PHASE" ? "—" : SequencerPhaseCode;
    public string StatusLineDisplay => $"PHASE:{SequencerPhaseDisplay} | STOP:{StopState}";
    public string? InspectedIoChannelId { get; private set; }
    public string InspectedIoSummaryText => InspectedIoChannelId is { } id && DigitalInputs.Concat(DigitalOutputs).FirstOrDefault(x => x.ChannelId == id) is { } ch ? $"{ch.ChannelId} ({ch.Label}) = {ch.StateText} [{ch.Quality}/{ch.Source}]" : string.Empty;
    public string DiagnosticsSummaryText => BuildDiagnosticsSummary();
    public string? LastErrorCode { get; private set; }
    public string? LastNoticeCode { get; private set; }

    public IReadOnlyList<AxisStatusRow> AxisRows => (IsDualYProfile ? DualOrder : SingleOrder).Select(BuildAxisRow).ToArray();
    public IReadOnlyList<IoStatusRow> DigitalInputs => MapIo(Shell.LatestSimFrame?.DigitalInputs ?? FallbackDi);
    public IReadOnlyList<IoStatusRow> DigitalOutputs => MapIo(Shell.LatestSimFrame?.DigitalOutputs ?? FallbackDo);
    public IReadOnlyList<AnalogStatusRow> AnalogInputs => MapAnalog(Shell.LatestSimFrame?.AnalogInputs ?? [new("AI.SIM1", "Ref Input", null)]);
    public IReadOnlyList<AnalogStatusRow> AnalogOutputs => MapAnalog(Shell.LatestSimFrame?.AnalogOutputs ?? [new("AO.SIM1", "Drive Setpoint", null)]);
    public AxisDetailSnapshot? SelectedAxisDetail => _detailAxisId is { } id && (IsDualYProfile ? DualOrder : SingleOrder).Contains(id, StringComparer.Ordinal) ? BuildDetail(id) : null;

    public bool TryIngestSimFrame(SimStatusFrame frame) { if (Shell.TryIngestSimFrame(frame, out string? err)) { LastErrorCode = null; return true; } LastErrorCode = err; Shell.RaiseShellChanged(); return false; }
    public bool SelectAxisRow(string axisId) { if (!(IsDualYProfile ? DualOrder : SingleOrder).Contains(axisId, StringComparer.Ordinal)) return FailNotice("AXIS_UNMAPPED"); _detailAxisId = axisId; LastNoticeCode = null; Shell.RaiseShellChanged(); return true; }
    public void CloseAxisDetail() { _detailAxisId = null; Shell.RaiseShellChanged(); }
    public bool TryEditOrTeachAxis(string _) => FailNotice("AXIS_STATUS_READONLY");
    public bool InspectIoChannel(string channelId) { if (string.IsNullOrWhiteSpace(channelId) || DigitalInputs.Concat(DigitalOutputs).All(x => x.ChannelId != channelId)) return false; InspectedIoChannelId = channelId; Shell.RaiseShellChanged(); return true; }
    public bool TryForceDigitalOutput(string _) => FailNotice("OUTPUT_FORCE_FORBIDDEN");
    public bool TryOpenScopeTracer() => FailNotice("DEFERRED_SCOPE_RECORDER");
    public bool TryOpenBeamTrace() => FailNotice("DEFERRED_BEAM_TRACE");
    public bool TryWriteAnalogOutput(string _, double __) => FailNotice("ANALOG_WRITE_FORBIDDEN");
    public bool TapBrandMark() => FailNotice("EXCLUDED_HYDRAULICS");
    public bool TapTopBanner() => FailNotice("TOP_LABEL_READONLY");
    public bool TapClock() => FailNotice("CLOCK_EDIT_IN_PREFERENCES");
    public bool TapFooterMark() => FailNotice("FOOTER_MARK_READONLY");

    public bool NavigateBack() { if (_detailAxisId is not null) { CloseAxisDetail(); return true; } bool ok = Shell.ReturnToCaller(Shell.CreatePageViewModel); if (!ok) { LastNoticeCode = Shell.NavigationRejectionCode ?? "RETURN_CONTEXT_INVALIDATED"; Shell.RaiseShellChanged(); } return ok; }
    public Task<bool> RequestStopAsync(CancellationToken ct = default) => Shell.RequestCorrelatedStopAsync("PB10_STATUS", ct);
    public bool ConfirmCorrelatedStopEvidence(long seq, string sessionEpoch, bool stopped, bool anyMoving, string? stopId = null, string? scope = null) => Shell.ConfirmCorrelatedStopEvidence(seq, sessionEpoch, stopped, anyMoving, stopId, scope);

    private string BuildDiagnosticsSummary()
    {
        string hb = Shell.IsCoreDisconnected ? "DISCONNECTED" : HasFreshFrame(out var f) ? "FRESH" : "STALE";
        string sto = DigitalInputs.FirstOrDefault(d => d.ChannelId == "DI.SIM1")?.StateText ?? "?", ped = DigitalInputs.FirstOrDefault(d => d.ChannelId == "DI.SIM2")?.StateText ?? "?";
        string skew = IsDualYProfile && HasFreshFrame(out f) && f.Axes?.FirstOrDefault(a => a.AxisId == "Y1") is { Quality: "VALID_SIM", Source: "SIM_FEEDBACK", Unit: "mm", EncoderMm: double y1 } && f.Axes.FirstOrDefault(a => a.AxisId == "Y2") is { Quality: "VALID_SIM", Source: "SIM_FEEDBACK", Unit: "mm", EncoderMm: double y2 } ? $"{Fmt(Math.Abs(y1 - y2))} mm" : "—";
        return $"HB:{hb} | STO:{sto} | PEDAL:{ped} | SKEW:{skew}";
    }

    private AxisStatusRow BuildAxisRow(string axisId)
    {
        double? setMm = GetTargetMm(axisId); string setText = setMm is double sm ? Fmt(sm) : "—";
        bool fresh = HasFreshFrame(out var f); var smp = f?.Axes?.FirstOrDefault(a => a.AxisId == axisId);
        bool validActual = fresh && smp is { Quality: "VALID_SIM", Source: "SIM_FEEDBACK", Unit: "mm", EncoderMm: not null };
        string actualText = validActual ? Fmt(smp!.EncoderMm!.Value) : "—";
        string tag = !validActual ? "?" : smp!.Moving ? "MOVING" : !smp.Active ? "OUT" : setMm is not double tgt || smp.ToleranceMm is not double tol || tol < 0 ? "?" : Math.Abs(ToTicks(smp.EncoderMm!.Value) - ToTicks(tgt)) <= ToTicks(tol) ? "TOL" : "OUT";
        string tagDisp = tag switch { "TOL" => Shell.Localizer["pb10.tol"], "MOVING" => Shell.Localizer["pb10.moving"], "OUT" => Shell.Localizer["pb10.out"], _ => "?" };
        return new(axisId, setText, actualText, tag, tagDisp);
    }

    private AxisDetailSnapshot BuildDetail(string axisId)
    {
        double? setMm = GetTargetMm(axisId); var f = Shell.LatestSimFrame; var smp = f?.Axes?.FirstOrDefault(a => a.AxisId == axisId);
        long? age = f is not null && f.SessionEpoch == Shell.SessionEpoch ? Shell.NowMonoMs - f.SampledAtMs : null;
        bool fresh = !Shell.IsCoreDisconnected && f is { ClockDomain: "SIM_MONOTONIC", Source: "SIM-MAP-1" } && f.SessionEpoch == Shell.SessionEpoch && age is >= 0 and <= 1_000;
        bool okAct = fresh && smp is { Quality: "VALID_SIM", Source: "SIM_FEEDBACK", Unit: "mm", EncoderMm: not null };
        string reason = Shell.IsCoreDisconnected ? "CORE_DISCONNECTED" : f is null || f.SessionEpoch != Shell.SessionEpoch ? "NO_EPOCH_FRAME" : f.ClockDomain != "SIM_MONOTONIC" || f.Source != "SIM-MAP-1" ? "FRAME_SOURCE_OR_CLOCK_INVALID" : age is null or < 0 or > 1_000 ? "STALE_SAMPLE" : smp is null ? "AXIS_MISSING" : smp.Source != "SIM_FEEDBACK" ? "SOURCE_MISMATCH" : smp.Unit != "mm" ? "UNIT_MISMATCH" : smp.Quality != "VALID_SIM" || smp.EncoderMm is null ? smp.Quality : "OK";
        double? raw = smp?.EncoderMm ?? Shell.GetLastRawAxisMm(axisId);
        return new(axisId, setMm is double sm ? Fmt(sm) : "—", fresh && smp is { Quality: "VALID_SIM", Unit: "mm", CommandMm: double cm } ? Fmt(cm) : "—", okAct ? Fmt(smp!.EncoderMm!.Value) : "—", raw is double rv ? Fmt(rv) : "—", smp?.Quality ?? "UNKNOWN", reason, smp?.Source ?? "UNMAPPED", age, f?.Sequence ?? 0, Shell.SessionEpoch, smp?.ToleranceMm is double tl ? Fmt(tl) : "—");
    }

    private IReadOnlyList<IoStatusRow> MapIo(IReadOnlyList<SimIoSample> src) { bool fresh = HasFreshFrame(out _); return src.Select(x => new IoStatusRow(x.ChannelId, x.Label, fresh && x.Quality == "VALID_SIM" && x.Source == "SIM_IO_READBACK" && x.State is bool b ? (b ? "ON" : "OFF") : "?", x.Quality, x.Source)).ToArray(); }
    private IReadOnlyList<AnalogStatusRow> MapAnalog(IReadOnlyList<SimAnalogSample> src) { bool fresh = HasFreshFrame(out _); return src.Select(x => new AnalogStatusRow(x.ChannelId, x.Label, fresh && x.Configured && x.Quality == "VALID_SIM" && x.Source == "SIM_ANALOG" && x.Value is double v ? $"{Fmt(v)} {x.Unit}" : "—", x.Configured, x.Quality)).ToArray(); }
    private bool HasFreshFrame(out SimStatusFrame frame) { frame = Shell.LatestSimFrame!; return !Shell.IsCoreDisconnected && Shell.LatestSimFrame is { ClockDomain: "SIM_MONOTONIC", Source: "SIM-MAP-1" } f && f.SessionEpoch == Shell.SessionEpoch && Shell.NowMonoMs - f.SampledAtMs is >= 0 and <= 1_000; }

    private double? GetTargetMm(string axisId)
    {
        if ((Shell.WorkingPart?.Bends.FirstOrDefault(x => x.BendId == Shell.ActiveBendId) ?? Shell.WorkingPart?.Bends.FirstOrDefault()) is not { } b) return null;
        return axisId switch { "Y" => b.Calculation is { Status: CalculationStatus.CalculatedSim, TargetYLeftMm: double y } ? y + b.ManualYTrimMm : null, "Y1" => b.Calculation is { Status: CalculationStatus.CalculatedSim, TargetYLeftMm: double y1 } ? y1 + (b.BeamCorrectionMode == "COMMON_Y" ? b.ManualYTrimMm : b.ManualY1TrimMm) : null, "Y2" => b.Calculation is { Status: CalculationStatus.CalculatedSim, TargetYRightMm: double y2 } ? y2 + (b.BeamCorrectionMode == "COMMON_Y" ? b.ManualYTrimMm : b.ManualY2TrimMm) : null, "X" => (b.XTicks + b.CxTicks) / 100.0, "R" => (b.RTicks + b.CrTicks) / 100.0, "Z1" => (b.Z1Ticks + b.Cz1Ticks) / 100.0, "Z2" => (b.Z2Ticks + b.Cz2Ticks) / 100.0, _ => null };
    }

    private static long ToTicks(double mm) => (long)Math.Round(mm * 100.0, MidpointRounding.AwayFromZero);
    private static string Fmt(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
    private bool FailNotice(string code) { LastNoticeCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { }
}
