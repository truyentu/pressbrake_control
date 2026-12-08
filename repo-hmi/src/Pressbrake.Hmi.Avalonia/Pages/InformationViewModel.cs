using System.ComponentModel;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record InfoFieldRow(string Key, string LabelKey, string Value, string Owner, string Origin, string Quality, string Reason, long? ObservedMonoMs, long? AgeMs, string Binding, bool ServiceOnly = false);

public sealed class InformationViewModel : IDisposable
{
    public const long MetadataTtlMs = 10_000, ControllerTtlMs = 1_000;
    private static readonly JsonSerializerOptions WireJson = new(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true };
    private sealed record AppSnap(string AppVer, string ContractsVer, long AtMs);
    private sealed record DefSnap(string MachineId, string Profile, string AxesDecl, string Calib, long AtMs);
    private sealed record CtrlSnap(string Mode, string BootId, string? AxesRep, bool Cap3d, long AtMs);
    private sealed record PlatSnap(string Os, string Alias, long AtMs);

    private AppSnap? _app; private DefSnap? _def; private CtrlSnap? _ctrl; private PlatSnap? _plat;
    private string _pinnedMachine, _pinnedProfile;
    private long _pinnedProfRev, _reqSeq, _lastAcceptedSeq, _abandonedGen;
    private UserRole _pinnedRole;
    private bool _ctrlFailed, _disposed;

    public InformationViewModel(KioskShellViewModel shell)
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        _pinnedMachine = Shell.LatestSnapshot?.MachineId ?? Shell.IpcClient.MachineId ?? "DEMO";
        _pinnedProfile = Shell.CurrentProfileCode; _pinnedProfRev = Shell.LatestSnapshot?.Profile.ProfileRevision ?? 1; _pinnedRole = Shell.CurrentRole;
        Shell.PropertyChanged += OnShellChanged;
    }

    public KioskShellViewModel Shell { get; }
    public long ReadGeneration { get; private set; }
    public long AuthEpoch { get; private set; } = 1;
    public bool IsPendingRead { get; private set; } public bool IsDetailOpen { get; private set; }
    public string? SelectedDetailKey { get; private set; } public string? LastErrorCode { get; private set; }
    public IReadOnlyList<InfoFieldRow> VisibleFields => BuildFields().Where(f => !f.ServiceOnly || Shell.CurrentRole == UserRole.Service).ToArray();
    public InfoFieldRow? GetField(string key) => VisibleFields.FirstOrDefault(f => f.Key == key);
    public InfoFieldRow? SelectedDetail => SelectedDetailKey is { } k ? GetField(k) : null;

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        string mach = Shell.LatestSnapshot?.MachineId ?? _pinnedMachine, prof = Shell.CurrentProfileCode;
        long pRev = Shell.LatestSnapshot?.Profile.ProfileRevision ?? _pinnedProfRev; var role = Shell.CurrentRole;
        bool scopeChg = mach != _pinnedMachine || prof != _pinnedProfile || pRev != _pinnedProfRev, roleChg = role != _pinnedRole;
        if (!scopeChg && !roleChg) return;
        _pinnedMachine = mach; _pinnedProfile = prof; _pinnedProfRev = pRev; _pinnedRole = role; AuthEpoch++; IsDetailOpen = false; SelectedDetailKey = null;
        if (!scopeChg && IsPendingRead && role == UserRole.Operator) return;
        if (IsPendingRead) { _abandonedGen = ReadGeneration; IsPendingRead = false; }
        _app = null; _def = null; _ctrl = null; _plat = null; _ctrlFailed = false;
    }

    public async Task<bool> RefreshAsync(CancellationToken ct = default)
    {
        if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) { LastErrorCode = "MODAL_OPEN"; Shell.RaiseShellChanged(); return false; }
        if (IsPendingRead || Shell.HasPendingUnknown || (!Shell.IsCoreDisconnected && !Shell.TryBeginIpcBusy())) { LastErrorCode = "IO_BUSY"; Shell.RaiseShellChanged(); return false; }
        long gen = ++ReadGeneration, seq = ++_reqSeq, now0 = Shell.NowMonoMs; string mach = _pinnedMachine, prof = Shell.CurrentProfileCode;
        _app = new("Pressbrake.Hmi 1.1.0", IpcProtocolV1.PackageSemVer, now0);
        if (Shell.IsCoreDisconnected) { _ctrlFailed = true; LastErrorCode = IpcProtocolV1.CoreDisconnectedCode; Shell.RaiseShellChanged(); return false; }
        IsPendingRead = true; Shell.RaiseShellChanged();
        try
        {
            var res = await Shell.IpcClient.SendCommandAsync("SystemGetInfo", "{}", ct: ct);
            if (_disposed || _abandonedGen >= gen) return false;
            SystemInfoDto? dto = null;
            if (res.Receipt.Outcome == OperationOutcome.Committed && res.ValidationErrors.FirstOrDefault(x => x.StartsWith("DATA:", StringComparison.Ordinal)) is { } d)
                try { dto = JsonSerializer.Deserialize<SystemInfoDto>(d[5..], WireJson); } catch (JsonException) { dto = null; }
            if (dto is null || !TryApplyProviderReceipt(gen, mach, prof, AuthEpoch, seq, Shell.NowMonoMs, dto)) { _ctrlFailed = true; LastErrorCode = res.ValidationErrors.FirstOrDefault(x => !x.StartsWith("DATA:", StringComparison.Ordinal)) ?? "INFO_READ_FAILED"; return false; }
            LastErrorCode = null; return true;
        }
        finally { if (ReadGeneration == gen) IsPendingRead = false; Shell.EndIpcBusy(); }
    }

    public bool TryApplyProviderReceipt(long generation, string machineId, string profileCode, long authEpoch, long seq, long observedMonoMs, SystemInfoDto? info)
    {
        if (info is null || generation != ReadGeneration || generation <= _abandonedGen || machineId != _pinnedMachine || profileCode != Shell.CurrentProfileCode || authEpoch != AuthEpoch || seq <= _lastAcceptedSeq || observedMonoMs < 0 || observedMonoMs > Shell.NowMonoMs || string.IsNullOrWhiteSpace(info.ApplicationVersion) || string.IsNullOrWhiteSpace(info.ControllerMode)) return false;
        _lastAcceptedSeq = seq; _ctrlFailed = false;
        _app = new($"Pressbrake.Hmi {info.ApplicationVersion}", info.ContractsVersion, observedMonoMs);
        _def = new(machineId, profileCode, profileCode == "Y" ? "Y·X" : "Y1·Y2·X", info.ProvenanceQuality, observedMonoMs);
        _ctrl = new(info.ControllerMode, Shell.LatestSnapshot?.CurrentBootId ?? "—", MapReportedAxes(Shell.LatestSnapshot?.LatestTelemetry), false, observedMonoMs);
        _plat = new(info.PlatformOs, "machine-data://DEMO/config", observedMonoMs);
        Shell.RaiseShellChanged(); return true;
    }

    public bool SelectField(string key) { if (GetField(key) is null) return false; SelectedDetailKey = key; IsDetailOpen = true; Shell.RaiseShellChanged(); return true; }
    public void CloseDetail() { IsDetailOpen = false; SelectedDetailKey = null; Shell.RaiseShellChanged(); }
    public bool NavigateBack() { if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive) return false; if (IsPendingRead) { _abandonedGen = ReadGeneration; IsPendingRead = false; } IsDetailOpen = false; SelectedDetailKey = null; return Shell.ReturnStack.Count > 0 ? Shell.ReturnToCaller(Shell.CreatePageViewModel) : Shell.NavigateTo("PB01", pushReturnTicket: false); }

    private static string? MapReportedAxes(TelemetryFrame? tf)
    {
        if (tf?.Axes is not { Count: > 0 }) return null;
        var map = tf.Axes.Where(a => a is not null && a.Quality != "UNMAPPED").Select(a => a.AxisId).ToHashSet(StringComparer.Ordinal);
        return (map.Contains("Y1") || map.Contains("Y")) && map.Contains("X") ? (map.Contains("Y2") ? "Y1·Y2·X" : "Y·X") : map.Count > 0 ? string.Join("·", map) : null;
    }

    private IReadOnlyList<InfoFieldRow> BuildFields()
    {
        long now = Shell.NowMonoMs; string bind = $"{_pinnedMachine}|{Shell.CurrentProfileCode}|r{_pinnedProfRev}|auth{AuthEpoch}|gen{ReadGeneration}";
        (string Q, string R, long? At, long? Age) Eval(long? at, long ttl, bool disc, string dReason) => at is null ? (disc ? ("UNAVAILABLE", dReason, null, null) : ("UNKNOWN", "UNREAD", null, null)) : disc ? ("STALE", dReason, at, Math.Max(0L, now - at.Value)) : Math.Max(0L, now - at.Value) is var age && age > ttl ? ("STALE", "TTL_EXPIRED", at, age) : ("CURRENT", "OK", at, age);
        var aq = Eval(_app?.AtMs, MetadataTtlMs, false, string.Empty); var dq = Eval(_def?.AtMs, MetadataTtlMs, false, string.Empty); var pq = Eval(_plat?.AtMs, MetadataTtlMs, false, string.Empty);
        var cq = Eval(_ctrl?.AtMs, ControllerTtlMs, Shell.IsCoreDisconnected || _ctrlFailed, Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : "READ_FAILED");
        string? rep = Shell.LatestSnapshot?.LatestTelemetry is null ? null : _ctrl?.AxesRep;
        var rq = rep is null ? ("UNKNOWN", _ctrl is null ? "UNREAD" : "TELEMETRY_NULL", (long?)null, (long?)null) : cq;
        bool mm = dq.Q == "CURRENT" && rq.Item1 == "CURRENT" && rep != _def?.AxesDecl;
        return [new("application", "info.app", _app?.AppVer ?? "—", "APPLICATION", "DEMO:application", aq.Q, aq.R, aq.At, aq.Age, bind), new("contracts", "info.contracts", _app?.ContractsVer ?? "—", "APPLICATION", "DEMO:application", aq.Q, aq.R, aq.At, aq.Age, bind), new("model", "info.model", _def?.MachineId ?? "—", "DEFINITION", "DEMO:definition", dq.Q, dq.R, dq.At, dq.Age, bind), new("profile", "info.profile", _def?.Profile ?? "—", "DEFINITION", "DEMO:definition", dq.Q, dq.R, dq.At, dq.Age, bind), new("schema", "info.schema", _def is null ? "—" : "PB_MACHINE_DEF/1", "DEFINITION", "DEMO:definition", dq.Q, dq.R, dq.At, dq.Age, bind), new("calibration", "info.calib", _def?.Calib ?? "—", "DEFINITION", "DEMO:definition", dq.Q, dq.R, dq.At, dq.Age, bind), new("axesDeclared", "info.axes_decl", _def?.AxesDecl ?? "—", "DEFINITION", "DEMO:definition", dq.Q, mm ? "AXIS_CAPABILITY_MISMATCH" : dq.R, dq.At, dq.Age, bind), new("controllerMode", "info.ctrl", _ctrl?.Mode ?? "—", "CONTROLLER", "DEMO:controller", cq.Q, cq.R, cq.At, cq.Age, bind), new("controllerVersion", "info.ctrl_ver", _ctrl is null ? "—" : $"{_ctrl.Mode}/1.0-DEMO", "CONTROLLER", "DEMO:controller", cq.Q, cq.R, cq.At, cq.Age, bind), new("axisFirmware", "info.axis_fw", _ctrl is null ? "—" : "DEMO_AXIS_FW_AGGREGATE", "CONTROLLER", "DEMO:controller", cq.Q, cq.R, cq.At, cq.Age, bind), new("bootId", "info.boot", _ctrl?.BootId ?? "—", "CONTROLLER", "DEMO:controller", cq.Q, cq.R, cq.At, cq.Age, bind), new("axesReported", "info.axes_rep", rep ?? "—", "CONTROLLER", "DEMO:controller", rq.Item1, mm ? "AXIS_CAPABILITY_MISMATCH" : rq.Item2, rq.Item3, rq.Item4, bind), new("capMode", "info.cap_mode", _ctrl is null ? "—" : "SIM_ONLY", "CONTROLLER", "DEMO:controller", cq.Q, cq.R, cq.At, cq.Age, bind), new("capForce", "info.cap_force", _app is null ? "—" : "ESTIMATED_ADVISORY", "APPLICATION", "DEMO:application", aq.Q, aq.R, aq.At, aq.Age, bind), new("capCollision", "info.cap_coll", _app is null ? "—" : "SIM_2D_COLLISION_ADVISORY", "APPLICATION", "DEMO:application", aq.Q, aq.R, aq.At, aq.Age, bind), new("capParams", "info.cap_params", _ctrl is null ? "—" : "NO_SCHEMA", "CONTROLLER", "DEMO:controller", cq.Q, cq.R, cq.At, cq.Age, bind), new("cap3d", "info.cap3d", _ctrl is null ? "—" : (_ctrl.Cap3d ? "true" : "false"), "CONTROLLER", "DEMO:controller", cq.Q, _ctrl is not null && cq.Q == "CURRENT" && !_ctrl.Cap3d ? "UNSUPPORTED_FALSE" : cq.R, cq.At, cq.Age, bind), new("osPlatform", "info.os", _plat?.Os ?? "—", "PLATFORM", "DEMO:platform", pq.Q, pq.R, pq.At, pq.Age, bind), new("diskProtection", "info.disk", _plat is null ? "—" : "UNAVAILABLE", "PLATFORM", "DEMO:platform", _plat is null ? "UNKNOWN" : "UNAVAILABLE", _plat is null ? "UNREAD" : "PROVIDER_NULL", pq.At, pq.Age, bind), new("dataAlias", "info.alias", _plat?.Alias ?? "—", "PLATFORM", "DEMO:platform", pq.Q, pq.R, pq.At, pq.Age, bind, ServiceOnly: true)];
    }

    public void Dispose() { if (!_disposed) { _disposed = true; Shell.PropertyChanged -= OnShellChanged; if (IsPendingRead) { _abandonedGen = ReadGeneration; IsPendingRead = false; } } }
}
