using System.Globalization;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record CounterConfigTicket(string TicketId, string PartId, string ProfileCode, string Mode, int Target, bool AutoReload) { public bool Consumed { get; internal set; } }
public sealed record StepExpandTicket(string TicketId, string Mode, string PartId, long InputRevision, string PartSignature, string ProfileCode, string ParentBendId, int ParentIndex, double RadiusMm, double MaxPitchMm, int RequestedStepCount, int ResolvedStepCount, double SubAngleDeg, double PitchMm) { public bool Consumed { get; internal set; } }

public sealed class Pb04AttributesViewModel(KioskShellViewModel shell) : IDisposable
{
    private long _txSeq;

    public KioskShellViewModel Shell { get; } = shell ?? throw new ArgumentNullException(nameof(shell));
    public WorkingBendState? ActiveBend => Shell.WorkingPart?.Bends.FirstOrDefault(b => b.BendId == Shell.ActiveBendId) ?? Shell.WorkingPart?.Bends.FirstOrDefault();
    public bool IsForceOverridden => ActiveBend?.ManualForceOverrideKn is not null;
    public string ForceAdvisoryBadge => ActiveBend is { BendLengthEnabled: true } b && (b.ManualForceOverrideKn is not null || b.Calculation is { Status: CalculationStatus.CalculatedSim, ForceAdvisory: not null }) ? ForceAdvisoryDto.RequiredBadge : "—";
    public string ForceDisplayText => ActiveBend is not { BendLengthEnabled: true } b ? "—" : b.ManualForceOverrideKn is double ov ? $"{ov.ToString("0.0", CultureInfo.InvariantCulture)} kN" : b.Calculation is { Status: CalculationStatus.CalculatedSim, ForceAdvisory: { ForceN: double fn, ForceTon: double ft } } ? $"{(fn / 1000.0).ToString("0.0", CultureInfo.InvariantCulture)} kN ({ft.ToString("0.00", CultureInfo.InvariantCulture)} t)" : "—";
    public string CrowningStatusCode => "NOT_APPLICABLE";
    public CounterConfigTicket? ActiveCounterTicket { get; private set; }
    public StepExpandTicket? ActiveStepTicket { get; private set; }
    public string? PendingCollapseGroupId { get; private set; }
    public bool IsBatchTargetReached => Shell.WorkingPart is { } wp && ((wp.CounterMode == "BATCH_TARGET" && wp.CounterTarget > 0 && wp.CounterCurrent >= wp.CounterTarget) || (wp.CounterMode == "DOWN" && wp.CounterTarget > 0 && wp.CounterCurrent <= 0));
    public bool IsQuantityReachedPendingAck => Shell.WorkingPart?.IsQuantityReachedPendingAck == true;
    public string? LastGateNoticeCode { get; private set; }
    public string? LastErrorCode { get; private set; }

    public bool ReturnToCaller() => HasOpenPreview() ? Fail("PREVIEW_TICKET_OPEN") : Shell.ReturnToCaller(Shell.CreatePageViewModel);
    public bool CycleMaterial() { if (CheckWriteGates() is { } g) return Fail(g); if (Shell.WorkingPart is not { } wp) return Fail("NO_ACTIVE_PART"); var mats = Shell.Materials.GetMaterials(); if (mats.Count < 2) { LastGateNoticeCode = "SINGLE_MATERIAL_CONFIGURED"; Shell.RaiseShellChanged(); return false; } int cur = mats.ToList().FindIndex(m => m.MaterialId == wp.MaterialId); var next = mats[(cur + 1) % mats.Count]; wp.MaterialId = next.MaterialId; if (next.NominalUtsMpa is double uts) wp.SigmaTicks = ToTicks(uts, 10.0); wp.InvalidateAllBends(); return CommitPartMutation(wp); }
    public bool SelectThicknessPreset(double thicknessMm) => CheckWriteGates() is { } g ? Fail(g) : Shell.WorkingPart is not { } wp ? Fail("NO_ACTIVE_PART") : !double.IsFinite(thicknessMm) || thicknessMm <= 0 || thicknessMm > 100 ? Fail("THICKNESS_OUT_OF_RANGE") : ToTicks(thicknessMm, 100.0) is var next && wp.ThicknessTicks == next ? Ok() : ApplyPartPreset(wp, next);
    private bool ApplyPartPreset(WorkingPartState wp, long thickTicks) { wp.ThicknessTicks = thickTicks; wp.InvalidateAllBends(); return CommitPartMutation(wp); }
    public bool EditThicknessKeypad() => Shell.Keypad.Open("PB04", ActiveBend?.BendId, KeypadFieldSpecs.Thickness);
    public bool EditSigmaKeypad() => Shell.Keypad.Open("PB04", ActiveBend?.BendId, KeypadFieldSpecs.Sigma);
    public bool SetRearRetractEnabled(bool enabled) => MutateEditableBend((_, b) => { if (b.RearRetractEnabled == enabled) return false; if (enabled && b.RearRetractTicks == 0) Shell.Preferences.TrySeedNewBendRetract(b); b.RearRetractEnabled = enabled; b.Calculation = null; b.CalculationStatus = CalculationStatus.Stale; return true; });
    public bool EditRearRetractKeypad() => OpenBendKeypad(KeypadFieldSpecs.RearRetract);
    public bool TryToggleLateralZRetract() { LastGateNoticeCode = "LATERAL_Z_CAPABILITY_GATED"; Shell.RaiseShellChanged(); return false; }
    public bool EditSpeedKeypad() => OpenBendKeypad(KeypadFieldSpecs.Speed);
    public bool EditChangeSpeedDistKeypad() => OpenBendKeypad(KeypadFieldSpecs.ChangeSpeedDist);
    public bool SetBendLengthEnabled(bool enabled) => MutateEditableBend((_, b) => { if (b.BendLengthEnabled == enabled) return false; b.BendLengthEnabled = enabled; b.ApplyScopedInvalidation(); return true; });
    public bool EditBendLengthKeypad() => OpenBendKeypad(KeypadFieldSpecs.BendLength);
    public bool EditOffsetKeypad() => OpenBendKeypad(KeypadFieldSpecs.Offset);
    public bool SetDwellEnabled(bool enabled) => MutateEditableBend((_, b) => { if (b.DwellEnabled == enabled) return false; b.DwellEnabled = enabled; b.Calculation = null; b.CalculationStatus = CalculationStatus.Stale; return true; });
    public bool EditDwellKeypad() => OpenBendKeypad(KeypadFieldSpecs.Dwell);
    public bool SetOpeningEnabled(bool enabled) => MutateEditableBend((_, b) => { if (b.OpeningEnabled == enabled) return false; b.OpeningEnabled = enabled; b.Calculation = null; b.CalculationStatus = CalculationStatus.Stale; return true; });
    public bool EditOpeningKeypad() => OpenBendKeypad(KeypadFieldSpecs.Opening);
    public bool EditForceOverrideKeypad() => OpenBendKeypad(KeypadFieldSpecs.ForceOverride);

    public bool SetManualForceOverride(double forceKn) => CheckWriteGates() is { } g ? Fail(g) : Shell.WorkingPart is not { } wp || ActiveBend is not { IsLocked: false } b ? Fail("BEND_NOT_EDITABLE") : !b.BendLengthEnabled ? Fail("BEND_LENGTH_DISABLED") : !double.IsFinite(forceKn) || forceKn <= 0 || forceKn > 50_000 ? Fail("FORCE_OUT_OF_RANGE") : (b.ManualForceOverrideKn = Math.Round(forceKn, 2)) is var _ && CommitPartMutation(wp);
    public bool ReturnToAutoForce() => MutateEditableBend((_, b) => { if (b.ManualForceOverrideKn is null) return false; b.ManualForceOverrideKn = null; return true; });

    public bool CopyManualForceOverride(IReadOnlyList<string> targetBendIds)
    {
        if (CheckWriteGates() is { } g) return Fail(g);
        if (Shell.WorkingPart is not { } wp || ActiveBend is not { IsLocked: false, BendLengthEnabled: true } src) return Fail("BEND_NOT_EDITABLE");
        if (src.ManualForceOverrideKn is not double ov) return Fail("FORCE_OVERRIDE_REQUIRED");
        if (targetBendIds is not { Count: > 0 }) return Fail("COPY_TARGETS_EMPTY");
        var seen = new HashSet<string>(StringComparer.Ordinal); var targets = new List<WorkingBendState>(targetBendIds.Count);
        foreach (string id in targetBendIds) { if (string.IsNullOrWhiteSpace(id) || id == src.BendId || !seen.Add(id) || wp.Bends.FirstOrDefault(x => x.BendId == id) is not { IsLocked: false } tb) return Fail("COPY_TARGET_FORBIDDEN"); if (!tb.BendLengthEnabled) return Fail("TARGET_BEND_LENGTH_DISABLED"); targets.Add(tb); }
        foreach (var tb in targets) tb.ManualForceOverrideKn = ov;
        return CommitPartMutation(wp);
    }

    public bool PreviewCounterConfig(string mode, int target, bool autoReload = false) { if (CheckCounterGates() is { } g) return Fail(g); if (Shell.WorkingPart is not { } wp) return Fail("NO_ACTIVE_PART"); if (mode is not ("OFF" or "UP" or "DOWN" or "BATCH_TARGET")) return Fail("INVALID_COUNTER_MODE"); if ((mode is "DOWN" or "BATCH_TARGET" && target <= 0) || target < 0) return Fail("COUNTER_TARGET_REQUIRED"); ActiveCounterTicket = new($"cnt-{++_txSeq:D4}", wp.PartId, Shell.CurrentProfileCode, mode, target, autoReload); return Ok(); }
    public bool ConfirmCounterConfig() { if (ActiveCounterTicket is not { Consumed: false } t) return Fail("NO_COUNTER_TICKET"); if (CheckCounterGates() is { } g) return Fail(g); if (Shell.WorkingPart is not { } wp || wp.PartId != t.PartId || Shell.CurrentProfileCode != t.ProfileCode) return Fail("COUNTER_TICKET_STALE"); t.Consumed = true; ActiveCounterTicket = null; wp.CounterMode = t.Mode; wp.CounterTarget = t.Target; wp.CounterAutoReload = t.AutoReload; wp.IsQuantityReachedPendingAck = false; wp.CounterCurrent = t.Mode == "DOWN" ? t.Target : 0; return Ok(); }
    public void CancelCounterPreview() { ActiveCounterTicket = null; LastErrorCode = null; Shell.RaiseShellChanged(); }
    public bool ResetCounter() { if (CheckCounterGates() is { } g) return Fail(g); if (Shell.WorkingPart is not { } wp) return Fail("NO_ACTIVE_PART"); wp.CounterCurrent = wp.CounterMode == "DOWN" ? wp.CounterTarget : 0; wp.IsQuantityReachedPendingAck = false; return Ok(); }
    public bool AckQuantityReached() { if (CheckCounterGates() is { } g) return Fail(g); if (Shell.WorkingPart is not { IsQuantityReachedPendingAck: true } wp) return Fail("NO_PENDING_COUNTER_ACK"); wp.IsQuantityReachedPendingAck = false; if (wp.CounterAutoReload) wp.CounterCurrent = wp.CounterMode == "DOWN" ? wp.CounterTarget : 0; return Ok(); }
    public bool RecordCompletedPartCycle(string eventId) { if (Shell.WorkingPart is not { } wp || !wp.TryRecordCycleEvent(eventId) || wp.IsQuantityReachedPendingAck) return false; if (wp.CounterMode == "UP") wp.CounterCurrent++; else if (wp.CounterMode == "DOWN") { wp.CounterCurrent = Math.Max(0, wp.CounterCurrent - 1); if (wp.CounterCurrent <= 0 && wp.CounterTarget > 0) wp.IsQuantityReachedPendingAck = true; } else if (wp.CounterMode == "BATCH_TARGET" && wp.CounterTarget > 0) { if (wp.CounterCurrent < wp.CounterTarget) wp.CounterCurrent++; if (wp.CounterCurrent >= wp.CounterTarget) wp.IsQuantityReachedPendingAck = true; } Shell.RaiseShellChanged(); return true; }

    public bool PreviewStepExpand(double radiusMm, double maxPitchMm, int stepCount = 99, string distributionMode = "UNIFORM_CIRCULAR")
    {
        if (ActiveStepTicket is { Consumed: false } cur && IsStepTicketFresh(cur)) return Fail("PREVIEW_TICKET_OPEN");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (distributionMode != "UNIFORM_CIRCULAR") return Fail("MODEL_MISSING");
        if (Shell.WorkingPart is not { } wp || ActiveBend is not { IsLocked: false, StepGroupId: null } b) return Fail("STEP_SOURCE_INVALID");
        if (!double.IsFinite(radiusMm) || radiusMm <= 0 || !double.IsFinite(maxPitchMm) || maxPitchMm <= 0 || (stepCount != 99 && stepCount is < 1 or > 98)) return Fail("STEP_DOMAIN_INVALID");
        double targetDeg = b.AngleTicks / 10.0, betaDeg = 180.0 - targetDeg; if (betaDeg <= 0.1) return Fail("STEP_ANGLE_OUT_OF_DOMAIN");
        double arcMm = radiusMm * Math.PI * betaDeg / 180.0;
        int resolved = stepCount == 99 ? Math.Clamp((int)Math.Ceiling(arcMm / maxPitchMm), 2, 98) : stepCount;
        double deltaDeg = betaDeg / resolved, pitch = Math.Round(2.0 * radiusMm * Math.Sin((deltaDeg * Math.PI / 180.0) / 2.0), 3), subAngRaw = 180.0 - deltaDeg;
        if (subAngRaw is < 30.0 or > 179.0) return Fail("STEP_ANGLE_OUT_OF_DOMAIN");
        if (stepCount != 99 && pitch > maxPitchMm + 1e-6) return Fail("STEP_PITCH_EXCEEDS_MAX");
        ActiveStepTicket = new($"stp-{++_txSeq:D4}", "UNIFORM_CIRCULAR", wp.PartId, wp.InputRevision, wp.ComputeSignature(), Shell.CurrentProfileCode, b.BendId, wp.Bends.IndexOf(b), radiusMm, maxPitchMm, stepCount, resolved, Math.Round(subAngRaw, 3), pitch);
        return Ok();
    }

    public bool ConfirmStepExpand()
    {
        if (ActiveStepTicket is not { Consumed: false } t) return Fail("NO_STEP_TICKET");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (!IsStepTicketFresh(t) || Shell.WorkingPart is not { } wp) return Fail("STEP_TICKET_STALE");
        if (wp.Bends.FirstOrDefault(b => b.BendId == t.ParentBendId) is not { IsLocked: false, StepGroupId: null } parent) return Fail("STEP_SOURCE_INVALID");
        int idx = wp.Bends.IndexOf(parent); string groupId = $"STEP-{idx + 1}"; while (wp.ArchivedStepParents.ContainsKey(groupId)) groupId += "X";
        var arch = parent.Clone(); arch.Calculation = null; arch.CalculationStatus = CalculationStatus.Stale; wp.ArchivedStepParents[groupId] = arch; wp.Bends.RemoveAt(idx);
        var kids = new List<WorkingBendState>(t.ResolvedStepCount);
        for (int k = 0; k < t.ResolvedStepCount; k++) { var ch = parent.CloneForInsert(Shell.NextBendId(wp)); ch.AngleTicks = ToTicks(t.SubAngleDeg, 10.0); ch.XTicks = parent.XTicks + ToTicks(k * t.PitchMm, 100.0); ch.StepGroupId = groupId; kids.Add(ch); }
        wp.StepGroupBaselineSigs[groupId] = kids.Select(x => x.FormatSig()).ToArray(); wp.Bends.InsertRange(idx, kids);
        for (int i = idx + kids.Count; i < wp.Bends.Count; i++) { wp.Bends[i].Calculation = null; wp.Bends[i].CalculationStatus = CalculationStatus.Stale; }
        t.Consumed = true; ActiveStepTicket = null; PendingCollapseGroupId = null; Shell.SelectWorkflowBend(kids[0].BendId); return CommitPartMutation(wp);
    }

    public void CancelStepPreview() { ActiveStepTicket = null; PendingCollapseGroupId = null; LastErrorCode = null; Shell.RaiseShellChanged(); }

    public bool CollapseStepGroup(string? stepGroupId = null, bool confirmDiscardModified = false)
    {
        if (HasOpenPreview()) return Fail("PREVIEW_TICKET_OPEN");
        if (CheckWriteGates() is { } g) return Fail(g);
        string? gid = stepGroupId ?? PendingCollapseGroupId ?? ActiveBend?.StepGroupId;
        if (Shell.WorkingPart is not { } wp || string.IsNullOrWhiteSpace(gid) || !wp.ArchivedStepParents.TryGetValue(gid, out var arch)) return Fail("STEP_GROUP_NOT_FOUND");
        int first = wp.Bends.FindIndex(b => b.StepGroupId == gid); if (first < 0) return Fail("STEP_GROUP_NOT_FOUND");
        var curSigs = wp.Bends.Where(b => b.StepGroupId == gid).Select(b => b.FormatSig()).ToArray();
        if ((!wp.StepGroupBaselineSigs.TryGetValue(gid, out var baseSigs) || !curSigs.SequenceEqual(baseSigs, StringComparer.Ordinal)) && !confirmDiscardModified) { PendingCollapseGroupId = gid; return Fail("STEP_GROUP_MODIFIED_CONFIRM_REQUIRED"); }
        wp.Bends.RemoveAll(b => b.StepGroupId == gid); wp.ArchivedStepParents.Remove(gid); wp.StepGroupBaselineSigs.Remove(gid); PendingCollapseGroupId = null;
        var restored = arch.Clone(); restored.StepGroupId = null; restored.Calculation = null; restored.CalculationStatus = CalculationStatus.Stale;
        wp.Bends.Insert(Math.Min(first, wp.Bends.Count), restored);
        for (int i = first; i < wp.Bends.Count; i++) { wp.Bends[i].Calculation = null; wp.Bends[i].CalculationStatus = CalculationStatus.Stale; }
        Shell.SelectWorkflowBend(restored.BendId); return CommitPartMutation(wp);
    }

    private bool HasOpenPreview() => ActiveCounterTicket is not null || (ActiveStepTicket is { Consumed: false } st && IsStepTicketFresh(st));
    private bool IsStepTicketFresh(StepExpandTicket t) => Shell.WorkingPart is { } wp && wp.PartId == t.PartId && wp.InputRevision == t.InputRevision && wp.ComputeSignature() == t.PartSignature && Shell.CurrentProfileCode == t.ProfileCode;
    private bool OpenBendKeypad(KeypadFieldSpec spec) { if (ActiveBend is not { } b) return Fail("NO_ACTIVE_BEND"); if (Shell.Keypad.Open("PB04", b.BendId, spec)) { LastErrorCode = null; return true; } return Fail(Shell.Keypad.LastRejectedOpenCode ?? "KEYPAD_OPEN_REJECTED"); }
    private bool MutateEditableBend(Func<WorkingPartState, WorkingBendState, bool> edit) { if (CheckWriteGates() is { } g) return Fail(g); if (Shell.WorkingPart is not { } wp || ActiveBend is not { IsLocked: false } b) return Fail("BEND_NOT_EDITABLE"); return edit(wp, b) ? CommitPartMutation(wp) : Ok(); }
    private bool CommitPartMutation(WorkingPartState wp) { wp.InputRevision++; wp.MachineReady = false; Shell.IsPartDirty = true; Shell.SyncWorkflowPartCommit(); return Ok(); }
    private static long ToTicks(double v, double scale) => (long)Math.Round(v * scale, MidpointRounding.AwayFromZero);
    private string? CheckCounterGates() => Shell.Keypad.IsOpen ? "KEYPAD_BUFFER_OPEN" : Shell.ScreenCleaning.IsActive ? "SCREEN_CLEANING_ACTIVE" : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : Shell.HasPendingUnknown || Shell.IsIpcBusy ? "PENDING_UNKNOWN_OPERATION" : !Shell.IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode : null;
    private string? CheckWriteGates() => CheckCounterGates() ?? (Shell.CurrentRole is not (UserRole.Setup or UserRole.Service) ? IpcProtocolV1.AuthRoleForbiddenCode : null);
    private bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { }
}
