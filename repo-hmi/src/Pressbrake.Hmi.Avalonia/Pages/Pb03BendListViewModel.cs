using System.Globalization;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Keypad;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed record BendListRowVm(string BendId, int StepNumber, bool IsSelected, bool IsSkipped, bool IsLocked, string? StepGroupId, IReadOnlyDictionary<string, string> Cells);
public sealed record BendListMutationTicket(string TicketId, string Kind, string PartId, long InputRevision, string PartSignature, string ProfileCode, string SourceBendId, int TargetIndex) { public bool Consumed { get; internal set; } }

public sealed class Pb03BendListViewModel(KioskShellViewModel shell) : IDisposable
{
    private long _txSeq;

    public KioskShellViewModel Shell { get; } = shell ?? throw new ArgumentNullException(nameof(shell));
    public bool IsDualYProfile => Shell.CurrentProfileCode == "Y1Y2";
    public WorkingBendState? SelectedBend => Shell.WorkingPart?.Bends.FirstOrDefault(b => b.BendId == Shell.ActiveBendId) ?? Shell.WorkingPart?.Bends.FirstOrDefault();
    public int SelectedIndex => Shell.WorkingPart is { Bends.Count: > 0 } wp && SelectedBend is { } sb ? Math.Max(0, wp.Bends.FindIndex(b => b.BendId == sb.BendId)) : -1;
    public ColumnViewConfig ActiveColumnView => Shell.ConfigStore.GetActiveColumnView(Shell.CurrentProfileCode, Shell.WorkingPart?.PartId);
    public IReadOnlyList<ColumnViewConfig> AvailableColumnViews => Shell.ConfigStore.GetColumnViews(Shell.CurrentProfileCode);
    public ShortcutSetConfig ActiveShortcutSet => Shell.ConfigStore.GetActiveShortcutSet(Shell.CurrentProfileCode);
    public BendListMutationTicket? ActiveMutationTicket { get; private set; }
    public bool CanUndo => Shell.WorkingPart is { LastListUndo: { } u } wp && wp.PartId == u.PartId && Shell.CurrentProfileCode == u.ProfileCode && wp.InputRevision == u.PostRevision && wp.ComputeSignature() == u.PostSignature;
    public int ScrollTop => Shell.ConfigStore.GetViewScrollOffset(Shell.CurrentProfileCode, Shell.WorkingPart?.PartId, ActiveColumnView.ViewId).ScrollTop;
    public int ScrollLeft => Shell.ConfigStore.GetViewScrollOffset(Shell.CurrentProfileCode, Shell.WorkingPart?.PartId, ActiveColumnView.ViewId).ScrollLeft;
    public string? LastErrorCode { get; private set; }
    public IReadOnlyList<BendListRowVm> Rows => Shell.WorkingPart is not { } wp ? [] : wp.Bends.Select((b, i) => new BendListRowVm(b.BendId, i + 1, b.BendId == SelectedBend?.BendId, b.IsSkipped, b.IsLocked, b.StepGroupId, ActiveColumnView.Columns.ToDictionary(c => c, c => FormatCell(b, i + 1, c), StringComparer.Ordinal))).ToArray();

    public string CompDetailNominalAngleText => SelectedBend is { } b ? $"{TickNumberParser.FormatTicks(b.AngleTicks, 1)}°" : "—";
    public string CompDetailMeasuredAngleText => SelectedBend?.LastMeasuredAngleDeg is double m ? $"{m.ToString("0.0", CultureInfo.InvariantCulture)}°" : "—";
    public string CompDetailAngleDerivedCorrMmText => SelectedBend is { } b && (b.HasAngleCorrectionApplied || b.LastMeasuredAngleDeg is not null || b.DepthCorrectionMm != 0 || b.Y1IndepCorrMm is not null || b.Y2IndepCorrMm is not null) ? (IsDualYProfile && (b.Y1IndepCorrMm is not null || b.Y2IndepCorrMm is not null) ? $"{(b.Y1IndepCorrMm ?? b.DepthCorrectionMm).ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture)} / {(b.Y2IndepCorrMm ?? b.DepthCorrectionMm).ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture)} mm" : $"{b.DepthCorrectionMm.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture)} mm") : "—";
    public string CompDetailNominalAndCorrXText => SelectedBend is { } b ? $"{TickNumberParser.FormatTicks(b.XTicks, 2)} / {TickNumberParser.FormatTicks(b.CxTicks, 2)} mm" : "—";
    public string CompDetailDepthCalcActualText => IsDualYProfile ? $"Y1: {CalcY(SelectedBend, false)}/{ActAxis("Y1")} | Y2: {CalcY(SelectedBend, true)}/{ActAxis("Y2")}" : $"Y: {CalcY(SelectedBend, false)}/{ActAxis("Y1")}";

    public bool ReturnToCaller() => ActiveMutationTicket is not null ? Fail("PREVIEW_TICKET_OPEN") : Shell.ReturnToCaller(Shell.CreatePageViewModel);
    public bool ToggleToNumerical() => ActiveMutationTicket is not null ? Fail("PREVIEW_TICKET_OPEN") : Shell.ReturnStack.FirstOrDefault()?.ScreenId == "PB01" ? ReturnToCaller() : Shell.NavigateTo("PB01", new Pb01NumericalViewModel(Shell));
    public bool OpenBendingAttributes() => ActiveMutationTicket is not null ? Fail("PREVIEW_TICKET_OPEN") : Shell.NavigateTo("PB04", new Pb04AttributesViewModel(Shell));
    public bool SwitchColumnView(string viewId) => ActiveMutationTicket is not null || Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive ? Fail("PREVIEW_OR_MODAL_LOCKED") : Shell.ConfigStore.TrySelectActiveView(Shell.CurrentProfileCode, Shell.WorkingPart?.PartId, viewId, out string? err) ? Ok() : Fail(err!);
    public void SetScrollOffset(int scrollTop, int scrollLeft) { Shell.ConfigStore.SetViewScrollOffset(Shell.CurrentProfileCode, Shell.WorkingPart?.PartId, ActiveColumnView.ViewId, scrollTop, scrollLeft); Shell.RaiseShellChanged(); }
    public bool SelectBend(string bendId) => ActiveMutationTicket is not null ? Fail("PREVIEW_SELECTION_LOCKED") : Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive || Shell.WorkingPart is not { } wp || wp.Bends.All(b => b.BendId != bendId) ? Fail("BEND_SELECTION_BLOCKED") : SelectOk(bendId);
    public bool TapCell(string bendId, string columnId) => !string.IsNullOrWhiteSpace(columnId) && SelectBend(bendId);
    public bool PreviousBend() => ActiveMutationTicket is null && !Shell.Keypad.IsOpen && !Shell.ScreenCleaning.IsActive && Shell.WorkingPart is { } wp && SelectedIndex > 0 && SelectOk(wp.Bends[SelectedIndex - 1].BendId);
    public bool NextOrPreviewInsert() => ActiveMutationTicket is null && !Shell.Keypad.IsOpen && !Shell.ScreenCleaning.IsActive && Shell.WorkingPart is { Bends.Count: > 0 } wp && (SelectedIndex < wp.Bends.Count - 1 ? SelectOk(wp.Bends[SelectedIndex + 1].BendId) : PreviewInsertAfterSelected());

    public bool PreviewInsertAfterSelected() => ActiveMutationTicket is not null ? Fail("PREVIEW_TICKET_OPEN") : CheckWriteGates() is { } g ? Fail(g) : Shell.WorkingPart is not { } wp ? Fail("NO_ACTIVE_PART") : wp.Bends.Count == 0 ? Pin("INSERT", wp, string.Empty, 0) : SelectedBend is not { } sb ? Fail("NO_ACTIVE_BEND") : sb.StepGroupId is not null ? Fail("GROUP_CHILD_LOCKED") : Pin("INSERT", wp, sb.BendId, SelectedIndex + 1);
    public bool PreviewDeleteSelected() => ActiveMutationTicket is not null ? Fail("PREVIEW_TICKET_OPEN") : CheckWriteGates() is { } g ? Fail(g) : Shell.WorkingPart is not { } wp || SelectedBend is not { } sb ? Fail("NO_ACTIVE_BEND") : wp.Bends.Count <= 1 ? Fail("LAST_BEND_DELETE_BLOCKED") : sb.IsLocked || sb.StepGroupId is not null ? Fail("LOCKED_OR_GROUP_BEND_DELETE_BLOCKED") : Pin("DELETE", wp, sb.BendId, SelectedIndex);
    public bool PreviewReorderSelected(int oneBasedStep) => ActiveMutationTicket is not null ? Fail("PREVIEW_TICKET_OPEN") : CheckWriteGates() is { } g ? Fail(g) : Shell.WorkingPart is not { } wp || SelectedBend is not { } sb ? Fail("NO_ACTIVE_BEND") : oneBasedStep < 1 || oneBasedStep > wp.Bends.Count || oneBasedStep - 1 == SelectedIndex ? Fail("REORDER_OUT_OF_RANGE") : sb.IsLocked || sb.StepGroupId is not null || wp.Bends[oneBasedStep - 1].IsLocked || wp.Bends[oneBasedStep - 1].StepGroupId is not null ? Fail("GROUP_OR_LOCKED_REORDER_BLOCKED") : Pin("REORDER", wp, sb.BendId, oneBasedStep - 1);
    public void CancelMutationPreview() { ActiveMutationTicket = null; LastErrorCode = null; Shell.RaiseShellChanged(); }

    public bool ConfirmInsert()
    {
        if (ActiveMutationTicket is not { Kind: "INSERT", Consumed: false } t) return Fail("NO_INSERT_TICKET");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (Shell.WorkingPart is not { } wp || wp.PartId != t.PartId || wp.InputRevision != t.InputRevision || wp.ComputeSignature() != t.PartSignature || Shell.CurrentProfileCode != t.ProfileCode) return Fail("MUTATION_TICKET_STALE");
        WorkingBendState? src = t.SourceBendId.Length == 0 ? null : wp.Bends.FirstOrDefault(b => b.BendId == t.SourceBendId);
        if ((t.SourceBendId.Length > 0 && src is null) || src?.StepGroupId is not null) return Fail("MUTATION_TICKET_STALE");
        var prior = SnapshotBends(wp); string newId = Shell.NextBendId(wp);
        var ins = src?.CloneForInsert(newId) ?? new WorkingBendState(newId, 900, 50_000, 0, punchId: wp.PunchId, dieId: wp.DieId) { CalculationStatus = CalculationStatus.NeedsData };
        int at = Math.Clamp(t.TargetIndex, 0, wp.Bends.Count); wp.Bends.Insert(at, ins);
        for (int i = at + 1; i < wp.Bends.Count; i++) { wp.Bends[i].Calculation = null; wp.Bends[i].CalculationStatus = CalculationStatus.Stale; }
        t.Consumed = true; ActiveMutationTicket = null; CommitListMutation(wp, ins.BendId, prior, src?.BendId ?? ins.BendId); return true;
    }

    public bool ConfirmDelete()
    {
        if (ActiveMutationTicket is not { Kind: "DELETE", Consumed: false } t) return Fail("NO_DELETE_TICKET");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (!MatchesTicket(t, out var wp, out var src) || wp!.Bends.Count <= 1 || src!.IsLocked || src.StepGroupId is not null) return Fail("MUTATION_TICKET_STALE");
        var prior = SnapshotBends(wp); int idx = wp.Bends.IndexOf(src); wp.Bends.RemoveAt(idx);
        foreach (var b in wp.Bends) { b.Calculation = null; b.CalculationStatus = CalculationStatus.Stale; }
        t.Consumed = true; ActiveMutationTicket = null; CommitListMutation(wp, wp.Bends[Math.Min(idx, wp.Bends.Count - 1)].BendId, prior, src.BendId); return true;
    }

    public bool ConfirmReorder()
    {
        if (ActiveMutationTicket is not { Kind: "REORDER", Consumed: false } t) return Fail("NO_REORDER_TICKET");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (!MatchesTicket(t, out var wp, out var src) || t.TargetIndex < 0 || t.TargetIndex >= wp!.Bends.Count || src!.IsLocked || src.StepGroupId is not null || wp.Bends[t.TargetIndex].IsLocked || wp.Bends[t.TargetIndex].StepGroupId is not null) return Fail("MUTATION_TICKET_STALE");
        var prior = SnapshotBends(wp); int idx = wp.Bends.IndexOf(src); wp.Bends.RemoveAt(idx); wp.Bends.Insert(t.TargetIndex, src);
        foreach (var b in wp.Bends) { b.Calculation = null; b.CalculationStatus = CalculationStatus.Stale; }
        t.Consumed = true; ActiveMutationTicket = null; CommitListMutation(wp, src.BendId, prior, src.BendId); return true;
    }

    public bool MoveSelectedUp() => MoveSelected(-1);
    public bool MoveSelectedDown() => MoveSelected(1);
    private bool MoveSelected(int delta) { if (ActiveMutationTicket is not null) return Fail("PREVIEW_TICKET_OPEN"); if (CheckWriteGates() is { } g) return Fail(g); if (Shell.WorkingPart is not { } wp || SelectedBend is not { } sb) return Fail("NO_ACTIVE_BEND"); int idx = SelectedIndex, dst = idx + delta; if (dst < 0 || dst >= wp.Bends.Count) return Fail("REORDER_OUT_OF_RANGE"); if (sb.IsLocked || sb.StepGroupId is not null || wp.Bends[dst].IsLocked || wp.Bends[dst].StepGroupId is not null) return Fail("GROUP_OR_LOCKED_REORDER_BLOCKED"); var prior = SnapshotBends(wp); (wp.Bends[idx], wp.Bends[dst]) = (wp.Bends[dst], wp.Bends[idx]); foreach (var b in wp.Bends) { b.Calculation = null; b.CalculationStatus = CalculationStatus.Stale; } CommitListMutation(wp, sb.BendId, prior, sb.BendId); return true; }

    public bool UndoLastListMutation()
    {
        if (ActiveMutationTicket is not null) return Fail("PREVIEW_TICKET_OPEN");
        if (CheckWriteGates() is { } g) return Fail(g);
        if (Shell.WorkingPart is not { LastListUndo: { } u } wp) return Fail("NOTHING_TO_UNDO");
        if (wp.PartId != u.PartId || Shell.CurrentProfileCode != u.ProfileCode || wp.InputRevision != u.PostRevision || wp.ComputeSignature() != u.PostSignature) return Fail("UNDO_BLOCKED_BY_SUBSEQUENT_EDIT");
        var postById = u.PostBends.ToDictionary(b => b.BendId, StringComparer.Ordinal); wp.Bends.Clear();
        foreach (var pb in u.PriorBends) { var c = pb.Clone(); c.Calculation = null; c.CalculationStatus = CalculationStatus.Stale; if (postById.TryGetValue(c.BendId, out var p) && (p.AngleTicks != c.AngleTicks || p.BendLengthTicks != c.BendLengthTicks || p.OffsetTicks != c.OffsetTicks || p.PunchId != c.PunchId || p.DieId != c.DieId || p.BendLengthEnabled != c.BendLengthEnabled)) c.ApplyScopedInvalidation(); wp.Bends.Add(c); }
        wp.LastListUndo = null; wp.InputRevision++; wp.MachineReady = false; Shell.IsPartDirty = true;
        Shell.SelectWorkflowBend(wp.Bends.Any(b => b.BendId == u.PriorSelectedBendId) ? u.PriorSelectedBendId : wp.Bends.FirstOrDefault()?.BendId);
        Shell.SyncWorkflowPartCommit(); return Ok();
    }

    private bool Pin(string kind, WorkingPartState wp, string srcBendId, int targetIdx) { ActiveMutationTicket = new($"bl-{++_txSeq:D4}", kind, wp.PartId, wp.InputRevision, wp.ComputeSignature(), Shell.CurrentProfileCode, srcBendId, targetIdx); return Ok(); }
    private void CommitListMutation(WorkingPartState wp, string nextSel, List<WorkingBendState> prior, string priorSel) { wp.InputRevision++; wp.MachineReady = false; Shell.IsPartDirty = true; Shell.SelectWorkflowBend(nextSel); Shell.SyncWorkflowPartCommit(); wp.LastListUndo = new(wp.PartId, Shell.CurrentProfileCode, wp.InputRevision, wp.ComputeSignature(), priorSel, prior, SnapshotBends(wp)); LastErrorCode = null; Shell.RaiseShellChanged(); }
    private bool MatchesTicket(BendListMutationTicket t, out WorkingPartState? wp, out WorkingBendState? src) { wp = Shell.WorkingPart; src = wp?.Bends.FirstOrDefault(b => b.BendId == t.SourceBendId); return wp is not null && src is not null && wp.PartId == t.PartId && wp.InputRevision == t.InputRevision && wp.ComputeSignature() == t.PartSignature && Shell.CurrentProfileCode == t.ProfileCode; }
    private static List<WorkingBendState> SnapshotBends(WorkingPartState wp) => wp.Bends.Select(b => b.Clone()).ToList();
    private static string FormatCell(WorkingBendState b, int step, string col) => col switch
    {
        "Index" => step.ToString(CultureInfo.InvariantCulture), "Angle" => $"{TickNumberParser.FormatTicks(b.AngleTicks, 1)}°",
        "BendLength" => b.BendLengthEnabled ? TickNumberParser.FormatTicks(b.BendLengthTicks, 2) : "—", "Opening" => b.OpeningEnabled ? TickNumberParser.FormatTicks(b.OpeningTicks, 2) : "—",
        "RearRetract" => b.RearRetractEnabled ? TickNumberParser.FormatTicks(b.RearRetractTicks, 2) : "—", "Dwell" => b.DwellEnabled ? $"{b.DwellMs}" : "—",
        "Punch" => b.PunchId, "Die" => b.DieId, "Repeat" => $"{b.RepeatCount}", "Y" or "Y1" => CalcY(b, false), "Y2" => CalcY(b, true),
        "Force" => !b.BendLengthEnabled ? "—" : b.ManualForceOverrideKn is double ov ? $"{ov.ToString("0.0", CultureInfo.InvariantCulture)} kN (MANUAL)" : b.Calculation is { Status: CalculationStatus.CalculatedSim, ForceAdvisory: { ForceN: double fn, Badge: string bdg } } ? $"{(fn / 1000.0).ToString("0.0", CultureInfo.InvariantCulture)} kN ({bdg})" : "—",
        _ => TickNumberParser.FormatTicks(b.GetTicks(col), 2)
    };
    private static string CalcY(WorkingBendState? b, bool right) => b is { CalculationStatus: CalculationStatus.CalculatedSim, Calculation: { } c } && (right ? c.TargetYRightMm : c.TargetYLeftMm) is double y ? y.ToString("0.00", CultureInfo.InvariantCulture) : "—";
    private string ActAxis(string id) => Shell.LatestSnapshot?.LatestTelemetry?.Axes.FirstOrDefault(a => a.AxisId == id && a.Quality == "VALID_SIM")?.EncoderMm is double mm ? mm.ToString("0.00", CultureInfo.InvariantCulture) : "—";
    private string? CheckWriteGates() => Shell.Keypad.IsOpen ? "KEYPAD_BUFFER_OPEN" : Shell.ScreenCleaning.IsActive ? "SCREEN_CLEANING_ACTIVE" : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : Shell.HasPendingUnknown || Shell.IsIpcBusy ? "PENDING_UNKNOWN_OPERATION" : Shell.CurrentRole is not (UserRole.Setup or UserRole.Service) ? IpcProtocolV1.AuthRoleForbiddenCode : !Shell.IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode : null;
    private bool SelectOk(string bendId) { LastErrorCode = null; Shell.SelectWorkflowBend(bendId); return true; }
    private bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { }
}
