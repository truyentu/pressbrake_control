using Pressbrake.Hmi.Avalonia.Pages;

namespace Pressbrake.Hmi.Avalonia.Shell;

public sealed partial class KioskShellViewModel
{
    internal object? CreatePageViewModel(string screenId) => screenId switch
    {
        "PB01" => new Pb01NumericalViewModel(this),
        "PB01-PREVIEW-2D3D" => new Pb01Preview2D3DViewModel(this),
        "PB02" => new Pb02ProgramsViewModel(this),
        "PB03" => new Pb03BendListViewModel(this),
        "PB04" => new Pb04AttributesViewModel(this),
        "PB05" => new Pb05PunchesViewModel(this),
        "PB06" => new Pb06DiesViewModel(this),
        "PB07" => new Pb07MaterialsViewModel(this),
        "PB07-CUSTOM" => new Pb07CustomViewModel(this),
        "PB08" => new Pb08CorrectionsViewModel(this),
        "PB09" => new Pb09ManualViewModel(this),
        "PB10" => new Pb10StatusViewModel(this),
        "PB11" or "PB11-P1" => new Pb11PreferencesViewModel(this, "PB11-P1"),
        "PB11-P2" or "PB11-P3" or "PB11-P4" or "PB11-CLOCK" => new Pb11PreferencesViewModel(this, screenId),
        "PB11-P5" or "PB11-P6" => new Pb11CustomizationViewModel(
            this, screenId,
            CurrentPageViewModel is Pb11CustomizationViewModel c56 && c56.ProfileCode == CurrentProfileCode
                ? c56.SharedBuffer : null),
        "PB12" => new Pb12MessagesViewModel(this),
        "NAV-MENU" => new NavMenuViewModel(this),
        "TRANSFER" => new TransferViewModel(this),
        "BACKUP-RESTORE" => new BackupRestoreViewModel(this),
        "INFORMATION" => new InformationViewModel(this),
        "STATISTICS" => new StatisticsViewModel(this),
        "SERVICE-LOGS" => new ServiceLogsViewModel(this),
        "PARAMETERS-QUIT" => new ParametersQuitViewModel(this, "PARAMETERS"),
        _ => null
    };

    public bool OpenMessagesFromBanner()
    {
        bool blocked = CurrentScreenId is "PB10" or "PB12" or "PB01-PREVIEW-2D3D" ||
            CurrentPageViewModel is
                Pb08CorrectionsViewModel { HasActiveSubModal: true } or
                Pb03BendListViewModel { ActiveMutationTicket: not null } or
                Pb09ManualViewModel { IsManualMenuOpen: true } or
                Pb11PreferencesViewModel { IsDirty: true } or
                Pb11PreferencesViewModel { IsDirtyGuardOpen: true } or
                Pb11CustomizationViewModel { IsDirty: true } or
                Pb11CustomizationViewModel { HasActiveModal: true } or
                TransferViewModel { IsBusyOrDirty: true } or
                BackupRestoreViewModel { IsBusyOrDirty: true } or
                InformationViewModel { IsDetailOpen: true } or
                StatisticsViewModel { HasActiveModalOrBusy: true } or
                ServiceLogsViewModel { HasActiveModalOrBusy: true } or
                ParametersQuitViewModel { HasActiveModalOrDirty: true } ||
            (CurrentPageViewModel is Pb01NumericalViewModel p1 &&
                (p1.IsPartMenuOpen || p1.IsStepPopupOpen || p1.IsDirtyGuardOpen ||
                 p1.IsDeleteConfirmOpen || p1.IsOverwriteConfirmOpen || p1.IsNewTypePopupOpen));
        if (blocked)
        {
            NavigationRejectionCode = "BANNER_NAV_BLOCKED_ON_SCREEN";
            return false;
        }
        string? focus = CurrentScreenId == "PB09" ? ManualSelectedBackgaugeAxis : null;
        if (CurrentPageViewModel is Pb09ManualViewModel pb09) pb09.TerminateHold("NAVIGATE_PB12");
        return NavigateTo("PB12", new Pb12MessagesViewModel(this), focusElementId: focus);
    }

    public void LoadWorkingPart(WorkingPartState? part, string? activeBendId = null, bool clearDirty = true)
    {
        WorkingPart = part;
        ActiveBendId = activeBendId ?? part?.Bends.FirstOrDefault()?.BendId;
        if (clearDirty) IsPartDirty = false;
        RaiseShellChanged();
    }

    internal void SelectActiveBend(string? bendId)
    {
        ActiveBendId = bendId;
        RaiseShellChanged();
    }

    public void SelectWorkflowBend(string? bendId)
    {
        ActiveBendId = bendId;
        if (WorkingPart is { } wp && bendId is not null && _returnStack.Count > 0)
        {
            string prof = CurrentProfileCode;
            var items = _returnStack.ToArray();
            Array.Reverse(items);
            _returnStack.Clear();
            foreach (var t in items)
                _returnStack.Push(t.PartId == wp.PartId && t.ProfileCode == prof
                    ? t with { BendId = bendId, NeighborBendIds = BuildNeighbors(bendId) } : t);
        }
        RaiseShellChanged();
    }

    internal void SyncDeletedPartInReturnStack(string deletedPartId)
    {
        Tools.RemoveIndexedPart(deletedPartId);
        if (_returnStack.Count == 0) return;
        string prof = CurrentProfileCode;
        var items = _returnStack.ToArray();
        Array.Reverse(items);
        _returnStack.Clear();
        foreach (var t in items)
            _returnStack.Push(t.PartId == deletedPartId && t.ProfileCode == prof
                ? t with { PartId = null, BendId = null, InputRevision = 0, PartSignature = null, NeighborBendIds = null }
                : t);
    }

    public void SyncWorkflowPartCommit()
    {
        if (WorkingPart is not { } wp || _returnStack.Count == 0) return;
        string sig = wp.ComputeSignature(), prof = CurrentProfileCode;
        var items = _returnStack.ToArray();
        Array.Reverse(items);
        _returnStack.Clear();
        foreach (var t in items)
            _returnStack.Push(t.PartId == wp.PartId && t.ProfileCode == prof
                ? t with
                {
                    InputRevision = wp.InputRevision,
                    PartSignature = sig,
                    NeighborBendIds = BuildNeighbors(t.BendId) ??
                        t.NeighborBendIds?.Where(id => wp.Bends.Any(b => b.BendId == id)).ToArray()
                }
                : t);
    }

    public bool CompleteChildLoadAndReturn(
        WorkingPartState loadedPart, bool isDirty = false, Func<string, object?>? pageFactory = null)
    {
        ArgumentNullException.ThrowIfNull(loadedPart);
        if (Keypad.IsOpen || ScreenCleaning.IsActive) return false;
        LoadWorkingPart(loadedPart, loadedPart.Bends.FirstOrDefault()?.BendId, clearDirty: !isDirty);
        if (isDirty) IsPartDirty = true;
        if (_returnStack.Count > 0 && _returnStack.Peek().ProfileCode == CurrentProfileCode)
        {
            var t = _returnStack.Pop();
            LastRestoredTicket = t;
            object? nextVm = (pageFactory ?? CreatePageViewModel).Invoke(t.ScreenId);
            if (nextVm is NavMenuViewModel nm && t.FocusElementId is { } tier) nm.RestoreTier(tier);
            ReplacePageViewModel(t.ScreenId, nextVm);
        }
        return true;
    }

    public bool NavigateTo(
        string targetScreenId, object? targetPageViewModel = null, bool pushReturnTicket = true,
        string? focusElementId = null, int scrollIndex = 0, string? rawBuffer = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetScreenId);
        if (Keypad.IsOpen) { NavigationRejectionCode = "KEYPAD_BUFFER_OPEN"; return false; }
        if (ScreenCleaning.IsActive) { NavigationRejectionCode = "SCREEN_CLEANING_ACTIVE"; return false; }
        string normId = targetScreenId == "PB11" ? "PB11-P1" : targetScreenId;
        if (pushReturnTicket)
            _returnStack.Push(new ReturnTicket(
                CurrentScreenId, WorkingPart?.PartId, ActiveBendId, WorkingPart?.InputRevision ?? 0,
                WorkingPart?.ComputeSignature(), CurrentProfileCode, focusElementId, scrollIndex,
                rawBuffer, BuildNeighbors(ActiveBendId)));
        ReplacePageViewModel(normId, targetPageViewModel ?? CreatePageViewModel(normId));
        return true;
    }

    public bool ReturnToCaller(Func<string, object?>? pageFactory = null)
    {
        if (Keypad.IsOpen) { NavigationRejectionCode = "KEYPAD_BUFFER_OPEN"; return false; }
        if (ScreenCleaning.IsActive) { NavigationRejectionCode = "SCREEN_CLEANING_ACTIVE"; return false; }
        if (_returnStack.Count == 0) { NavigationRejectionCode = "NO_RETURN_TICKET"; return false; }
        var t = _returnStack.Peek();
        var wp = WorkingPart;
        if (t.ProfileCode != CurrentProfileCode || t.PartId != wp?.PartId ||
            (t.PartId is not null && (wp!.InputRevision != t.InputRevision || wp.ComputeSignature() != t.PartSignature)) ||
            (t.ScreenId == "PB09" && t.FocusElementId is { } expAx && expAx != ManualSelectedBackgaugeAxis))
        {
            NavigationRejectionCode = "RETURN_CONTEXT_INVALIDATED";
            return false;
        }
        _returnStack.Pop();
        LastRestoredTicket = t;
        object? nextVm = (pageFactory ?? CreatePageViewModel).Invoke(t.ScreenId);
        if (nextVm is NavMenuViewModel nm && t.FocusElementId is { } tier) nm.RestoreTier(tier);
        if (nextVm is ParametersQuitViewModel pq && t.RawBuffer is "QUIT" or "PARAMETERS") pq.RestoreEntryMode(t.RawBuffer);
        if (wp is null || wp.Bends.Count == 0) ActiveBendId = null;
        else if (t.BendId is not null)
            ActiveBendId = wp.Bends.Any(b => b.BendId == t.BendId)
                ? t.BendId
                : t.NeighborBendIds?.FirstOrDefault(id => wp.Bends.Any(b => b.BendId == id)) ?? wp.Bends[0].BendId;
        ReplacePageViewModel(t.ScreenId, nextVm);
        return true;
    }

    private IReadOnlyList<string>? BuildNeighbors(string? bendId)
    {
        if (bendId is null || WorkingPart is not { Bends.Count: > 0 } wp ||
            wp.Bends.FindIndex(b => b.BendId == bendId) is var idx && idx < 0)
            return null;
        var list = new List<string>(wp.Bends.Count - 1);
        for (int off = 1; off < wp.Bends.Count; off++)
        {
            if (idx + off < wp.Bends.Count) list.Add(wp.Bends[idx + off].BendId);
            if (idx - off >= 0) list.Add(wp.Bends[idx - off].BendId);
        }
        return list;
    }

    private void ReplacePageViewModel(string screenId, object? nextVm)
    {
        var prev = CurrentPageViewModel;
        CurrentScreenId = screenId;
        CurrentPageViewModel = nextVm;
        NavigationRejectionCode = null;
        if (!ReferenceEquals(prev, nextVm) && prev is IDisposable d) d.Dispose();
        RaiseShellChanged();
    }
}
