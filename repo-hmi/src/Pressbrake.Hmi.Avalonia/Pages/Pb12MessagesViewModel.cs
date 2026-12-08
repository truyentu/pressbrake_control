using System.Globalization;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed class Pb12MessagesViewModel : IDisposable
{
    private ResetTicket? _resetTicket;
    private int _disposed;
    private long _txSeq;

    public Pb12MessagesViewModel(KioskShellViewModel shell)
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        Store.IndexationAidsChanged += OnIndexationAidsChanged;
        SelectedEventId = Store.ActiveEvents.FirstOrDefault()?.EventId ?? Store.AllEvents.FirstOrDefault()?.EventId;
    }

    public KioskShellViewModel Shell { get; }
    public MessageCenterStore Store => Shell.Messages;
    public string ActiveTab { get; private set; } = "ACTIVE";
    public string? SelectedEventId { get; private set; }
    public IReadOnlyList<MessageEventRecord> DisplayedRows => ActiveTab == "ACTIVE" ? Store.ActiveEvents : Store.AllEvents;
    public MessageEventRecord? SelectedEvent => SelectedEventId is { } id ? Store.AllEvents.FirstOrDefault(e => e.EventId == id) : DisplayedRows.FirstOrDefault();
    public ResetTicket? ActiveResetTicket => _resetTicket is { Consumed: false } t ? t : null;
    public IndexationWizardState? ActiveWizard { get; private set; }
    public DeletePreviewTicket? ActiveDeletePreview { get; private set; }
    public bool IsPolicyModalOpen { get; private set; }
    public string PolicyDaysBuffer { get; private set; } = string.Empty;
    public string PolicyMaxBuffer { get; private set; } = string.Empty;
    public string? ExportPreviewJson { get; private set; }
    public bool HasAnyModal => Store.ActivePopup is not null || ActiveWizard is not null || IsPolicyModalOpen || ActiveDeletePreview is not null || ExportPreviewJson is not null;
    public string? LastErrorCode { get; private set; }

    private void OnIndexationAidsChanged() { if (ActiveWizard is { Phase: not ("COMPLETE" or "CANCELLED" or "FAILED") } w && Store.IndexationAidsState != "ON") { ActiveWizard = w with { Phase = "UNAVAILABLE" }; LastErrorCode = "INDEXATION_AIDS_UNAVAILABLE"; } }

    public bool SelectTab(string tab) { if (tab is not ("ACTIVE" or "HISTORY")) return Fail("INVALID_TAB"); ActiveTab = tab; LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    public bool SelectEvent(string eventId) { if (Store.AllEvents.All(e => e.EventId != eventId)) return Fail("EVENT_NOT_FOUND"); SelectedEventId = eventId; LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    public async Task<bool> AcknowledgeAsync(string? eventId = null, CancellationToken ct = default) { string? tid = eventId ?? SelectedEvent?.EventId; if (string.IsNullOrWhiteSpace(tid)) return Fail("EVENT_NOT_FOUND"); var (ok, err) = await Store.AcknowledgeEventAsync(tid, ct); return ok ? Ok() : Fail(err ?? "ACK_FAILED"); }
    public async Task<bool> ConfirmPopupAsync(CancellationToken ct = default) { var (ok, err) = await Store.ConfirmPopupHeadAsync(ct); return ok ? Ok() : Fail(err ?? "ACK_FAILED"); }
    public bool DismissPopupEscape() { if (!Store.DismissPopupHeadEscape()) return false; LastErrorCode = null; return true; }
    public bool RequestReset(string? eventId = null) { if (Store.TryCreateResetTicket(eventId ?? SelectedEvent?.EventId, $"RST-{++_txSeq:D4}", out string? err) is not { } t) return Fail(err ?? "RESET_REJECTED"); _resetTicket = t; return Ok(); }
    public bool CompleteReset(string ticketId, long completionSeq, string? sourceId = null, string? sourceSession = null) { if (!Store.TryCompleteResetTicket(ActiveResetTicket, ticketId, completionSeq, sourceId, sourceSession, out string? err)) return Fail(err ?? "RESET_COMPLETE_FAILED"); _resetTicket = null; return Ok(); }

    public bool OpenIndexationWizard(string? eventId = null)
    {
        if (HasAnyModal) return Fail("MODAL_OPEN");
        if (Store.IsViewerReadOnly || Shell.IsCoreDisconnected) return Fail(Store.IsViewerReadOnly ? "ROLE_FORBIDDEN" : IpcProtocolV1.CoreDisconnectedCode);
        string? tid = eventId ?? SelectedEvent?.EventId;
        if (string.IsNullOrWhiteSpace(tid) || Store.AllEvents.FirstOrDefault(e => e.EventId == tid) is not { Code: "SIM-INDEX", IsActiveCondition: true } r) return Fail("INDEX_EVENT_REQUIRED");
        if (Store.IndexationAidsState != "ON") return Fail("INDEXATION_AIDS_NOT_ON");
        ActiveWizard = new(r.EventId, r.SourceId, r.SourceSession, r.SourceSequence, "WAIT_SOURCE", Shell.NowMonoMs, r.CallerScreenId, Shell.WorkingPart?.PartId, Shell.ActiveBendId, Shell.CurrentProfileCode, Shell.WorkingPart?.InputRevision ?? 0);
        return Ok();
    }

    public bool ApplyWizardFeedback(string stepSignal, string sourceId, string sourceSession, long seq, string axisId, long? monoMs = null)
    {
        if (ActiveWizard is not { } w || w.Phase is "COMPLETE" or "FAILED" or "UNAVAILABLE" or "STALE") return Fail("WIZARD_NOT_WAITING");
        if (Shell.IsCoreDisconnected || Store.IsViewerReadOnly) return Fail(Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : "ROLE_FORBIDDEN");
        if (w.SourceSession != Shell.SessionEpoch || w.ProfileCode != Shell.CurrentProfileCode || w.PartId != Shell.WorkingPart?.PartId || w.BendId != Shell.ActiveBendId || (Shell.WorkingPart?.InputRevision ?? 0) != w.PinnedInputRevision) { ActiveWizard = w with { Phase = "STALE" }; return Fail("WIZARD_CONTEXT_CHANGED"); }
        if (Store.IndexationAidsState != "ON") { ActiveWizard = w with { Phase = "UNAVAILABLE" }; return Fail("INDEXATION_AIDS_UNAVAILABLE"); }
        long now = monoMs ?? Shell.NowMonoMs;
        if (now - w.LastUpdatedMonoMs is < 0 or > 5_000) { ActiveWizard = w with { Phase = "FAILED" }; return Fail("WIZARD_TTL_EXPIRED"); }
        if (sourceId != w.SourceId || sourceSession != w.SourceSession || seq <= w.LastSequence) return Fail("WIZARD_SOURCE_OR_SEQ_INVALID");
        if (!(Shell.CurrentProfileCode == "Y" ? axisId == "Y" : axisId is "Y1" or "Y2")) return Fail("WIZARD_AXIS_MISMATCH");
        string? next = (w.Phase, stepSignal) switch { ("WAIT_SOURCE", "SOURCE_READY") => "WAIT_REFERENCE", ("WAIT_REFERENCE", "REFERENCE_CONFIRMED") => "WAIT_STOP", ("WAIT_STOP", "STOP_CONFIRMED") => "COMPLETE", (_, "FAULT") => "FAILED", _ => null };
        if (next is null) return Fail("WIZARD_INVALID_STEP");
        ActiveWizard = w with { Phase = next, LastSequence = seq, LastUpdatedMonoMs = now };
        if (next == "COMPLETE" && Store.AllEvents.FirstOrDefault(e => e.EventId == w.EventId) is { } r) { _ = Store.TryClearSourceCondition(sourceId, sourceSession, seq, r.Code, r.Family, out _); if (Shell.WorkingPart is not null) Shell.WorkingPart.MachineReady = false; }
        return next != "FAILED" ? Ok() : Fail("WIZARD_REPORTED_FAULT");
    }

    public void CancelWizard() { ActiveWizard = null; LastErrorCode = null; Shell.RaiseShellChanged(); }
    public bool OpenPolicyModal() { if (HasAnyModal) return Fail("MODAL_OPEN"); if (Store.IsViewerReadOnly || Shell.CurrentRole != UserRole.Service) return Fail("ROLE_FORBIDDEN"); if (!Store.IsConfirmedStopped) return Fail("STOPPED_STATE_REQUIRED"); PolicyDaysBuffer = Store.RetentionDays.ToString(CultureInfo.InvariantCulture); PolicyMaxBuffer = Store.MaxRecords.ToString(CultureInfo.InvariantCulture); IsPolicyModalOpen = true; return Ok(); }
    public void SetPolicyBuffers(string rawDays, string rawMax) { PolicyDaysBuffer = rawDays ?? string.Empty; PolicyMaxBuffer = rawMax ?? string.Empty; Shell.RaiseShellChanged(); }
    public bool SavePolicy() { if (!int.TryParse(PolicyDaysBuffer.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int d) || !int.TryParse(PolicyMaxBuffer.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int m)) return Fail("INVALID_RETENTION_POLICY"); if (!Store.TrySaveRetentionPolicy(d, m, out string? err)) return Fail(err ?? "POLICY_SAVE_FAILED"); IsPolicyModalOpen = false; return Ok(); }
    public void CancelPolicyModal() { IsPolicyModalOpen = false; LastErrorCode = null; Shell.RaiseShellChanged(); }
    public bool PreviewDeleteHistory() { if (Store.ActivePopup is not null || ActiveWizard is not null || IsPolicyModalOpen || ExportPreviewJson is not null) return Fail("MODAL_OPEN"); var t = Store.CreateDeletePreview(out string? err); if (t is null) return Fail(err ?? "PREVIEW_DELETE_FAILED"); ActiveDeletePreview = t; return Ok(); }
    public bool ConfirmDeleteHistory() { if (!Store.ConfirmDeletePreview(ActiveDeletePreview, out string? err)) return Fail(err ?? "DELETE_FAILED"); ActiveDeletePreview = null; return Ok(); }
    public void CancelDeletePreview() { ActiveDeletePreview = null; LastErrorCode = null; Shell.RaiseShellChanged(); }

    public bool OpenExportPreview()
    {
        if (HasAnyModal) return Fail("MODAL_OPEN");
        if (Store.IsViewerReadOnly) return Fail("ROLE_FORBIDDEN");
        var snap = new { schemaVersion = 1, notBackup = true, catalogueVersion = 1, timeBasis = "RECEIVE_UTC_AND_MONOTONIC_AGE", sessionEpoch = Shell.SessionEpoch, storageStatus = Store.StorageStatus, rows = Store.AllEvents.Select(e => new { e.EventId, e.Code, e.Severity, e.Family, e.Owner, e.CycleEffect, e.RecoveryRequirement, e.CatalogueVersion, e.HardwareMapping, e.OemReference, e.AxisScope, e.SourceId, e.SourceSession, e.SourceSequence, e.SourceTimeIso, e.ReceiveUtcIso, e.PartId, e.BendId, e.ProfileCode, e.CallerScreenId, e.IsActiveCondition, e.IsLatched, e.IsRead, e.ReadByRole, e.ReadUtcIso, e.IsDurable, e.StorageStatus }).ToArray(), adminAudit = Store.AdminAudit.ToArray() };
        ExportPreviewJson = JsonSerializer.Serialize(snap, ContractJson.DefaultOptions); return Ok();
    }

    public void CloseExportPreview() { ExportPreviewJson = null; LastErrorCode = null; Shell.RaiseShellChanged(); }
    public bool HandleEscape() { if (Store.ActivePopup is not null) return DismissPopupEscape(); if (ActiveWizard is not null) { CancelWizard(); return true; } if (IsPolicyModalOpen) { CancelPolicyModal(); return true; } if (ActiveDeletePreview is not null) { CancelDeletePreview(); return true; } if (ExportPreviewJson is not null) { CloseExportPreview(); return true; } if (ActiveResetTicket is not null) _resetTicket = null; return NavigateBack(); }
    public bool NavigateBack() { if (HasAnyModal) return Fail("MODAL_OPEN"); bool ok = Shell.ReturnToCaller(Shell.CreatePageViewModel); if (!ok) return Fail(Shell.NavigationRejectionCode ?? "RETURN_CONTEXT_INVALIDATED"); return true; }
    public Task<bool> RequestStopAsync(CancellationToken ct = default) => Shell.RequestCorrelatedStopAsync("PB12_MESSAGES", ct);
    private bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { if (Interlocked.Exchange(ref _disposed, 1) == 0) Store.IndexationAidsChanged -= OnIndexationAidsChanged; }
}
