using System.Globalization;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Pages;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Features.MachineSettings;

public sealed class MachineSettingsViewModel
{
    private readonly ParametersQuitViewModel _owner;
    private readonly MachineSettingsSessionState _state;
    private MachineSettingsPreviewPin? _previewPin;
    private long _readGen, _abandonedGen;

    public MachineSettingsViewModel(ParametersQuitViewModel owner, MachineSettingsSimApiClient? simApiClient = null)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        _state = owner.Shell.GetOrInitMachineSettings();
        SimConfig = new MachineSettingsSimConfigViewModel(this, simApiClient);
    }

    public KioskShellViewModel Shell => _owner.Shell;
    public MachineSettingsSessionState State => _state;
    public MachineSettingsSimConfigViewModel SimConfig { get; }
    public string ActiveSection => _owner.IsParametersMode && !_owner.IsDemoEditorRestricted ? _state.ActiveSection : "OVERVIEW";
    public bool IsEditorActive => ActiveSection is "DRIVE" or "CALIB";
    public bool IsDriveSection => ActiveSection == "DRIVE";
    public bool IsCalibSection => ActiveSection == "CALIB";
    public int DriveSubTab => _state.DriveSubTab;
    public int CalibSubTab => _state.CalibSubTab;
    public string SelectedAxisId => _state.SelectedAxisId;
    public MachineDriveConfigDto StoredDrive => _state.Bundle.StoredDrive;
    public MachineCalibrationLimitsDto StoredCalib => _state.Bundle.StoredCalib;
    public MachineDriveConfigDto DraftDrive => _state.DraftDrive;
    public MachineCalibrationLimitsDto DraftCalib => _state.DraftCalib;
    public string SyncStage => _state.Bundle.SyncStage;
    public uint StoredCrc32 => _state.Bundle.StoredCrc32;
    public uint? PlcVerifiedCrc32 => _state.Bundle.PlcVerifiedCrc32;
    public bool RehomeNeeded => _state.Bundle.RehomeNeeded;
    public bool IsDriveDirty => !_owner.IsDemoEditorRestricted && _state.IsDriveDirty;
    public bool IsCalibDirty => !_owner.IsDemoEditorRestricted && _state.IsCalibDirty;
    public bool IsDirty => !_owner.IsDemoEditorRestricted && _state.IsDirty;
    public bool IsPendingRead { get; private set; }
    public bool IsCommitting { get; private set; }
    public bool IsDiffPreviewOpen { get; private set; }
    public MachineSettingsPreviewDto? ActivePreview { get; private set; }
    internal bool HasPreviewOrPin => IsDiffPreviewOpen || ActivePreview is not null || _previewPin is not null;

    public bool HasPulseFreqError => MachineSettingsSessionState.HasAnyPulseFreqError(
        IsDriveSection ? DraftDrive : StoredDrive, IsCalibSection ? DraftCalib : StoredCalib);

    public bool HasIso12622Warning =>
        (IsCalibSection && !StoredDrive.AopdLaserGuardInstalled && DraftCalib.MaxWorkingSpeedMmS > 10.0)
        || (IsDriveSection && !DraftDrive.AopdLaserGuardInstalled && StoredCalib.MaxWorkingSpeedMmS > 10.0);

    public DerivedAxisKinematicsDto CurrentDerivedAxis =>
        _state.ComputeLiveDerived(IsDriveSection && DriveSubTab is 1 or 2 ? SelectedAxisId : "Y1");

    public async Task<bool> OpenSectionAsync(string section, CancellationToken ct = default)
    {
        if (!_owner.IsParametersMode || section is not ("DRIVE" or "CALIB"))
            return _owner.ReportMachineSettingsError("WRONG_ENTRY_MODE");
        if (_owner.IsDemoEditorRestricted)
            return _owner.ReportMachineSettingsError(IpcProtocolV1.AuthRoleForbiddenCode);
        if (Shell.Keypad.IsOpen || Shell.ScreenCleaning.IsActive)
            return _owner.ReportMachineSettingsError("MODAL_OPEN");
        if (Shell.HasPendingUnknown || Shell.HasPendingStop)
            return _owner.ReportMachineSettingsError("PENDING_OPERATION_BLOCKED");
        if (_owner.IsCommitting || IsPendingRead || _owner.IsPendingRead || Shell.IsIpcBusy)
            return _owner.ReportMachineSettingsError("IO_BUSY");

        if (!Shell.IsCoreDisconnected && !_owner.IsOwnershipReleased)
        {
            if (!Shell.TryBeginIpcBusy()) return _owner.ReportMachineSettingsError("IO_BUSY");
            long gen = ++_readGen; IsPendingRead = true; Shell.RaiseShellChanged();
            try
            {
                var res = await Shell.IpcClient.SendCommandAsync("MachineSettingsGet", "{}", ct: ct);
                if (_owner.IsDisposed || _abandonedGen >= gen) return false;
                if (_owner.IsDemoEditorRestricted) return _owner.ReportMachineSettingsError(IpcProtocolV1.AuthRoleForbiddenCode);
                if (res.Receipt.Outcome == OperationOutcome.Unknown) return _owner.ReportMachineSettingsUnknown();
                if (res.Receipt.Outcome != OperationOutcome.Committed || MachineSettingsPreviewPin.ParseData<MachineSettingsBundleDto>(res) is not { } b)
                    return _owner.ReportMachineSettingsError(MachineSettingsPreviewPin.FirstErr(res, "MACHINE_SETTINGS_READ_FAILED"));
                _state.ApplyServerBundle(b, !_state.IsDriveDirty, !_state.IsCalibDirty);
            }
            finally { if (_readGen == gen) IsPendingRead = false; Shell.EndIpcBusy(); }
        }
        ClearPreview(); _state.ActiveSection = section;
        return _owner.ReportMachineSettingsSuccess();
    }

    public void BackToOverview() { if (!IsCommitting) { ClearPreview(); _state.ActiveSection = "OVERVIEW"; _owner.ReportMachineSettingsSuccess(); } }
    public void SetDriveTab(int tab) { if (tab is >= 0 and <= 4) { _state.DriveSubTab = tab; Shell.RaiseShellChanged(); } }
    public void SetCalibTab(int tab) { if (tab is >= 0 and <= 3) { _state.CalibSubTab = tab; Shell.RaiseShellChanged(); } }
    public void SelectAxis(string axisId) { if (DraftDrive.Axes.Any(a => a.AxisId == axisId && a.Enabled)) { _state.SelectedAxisId = axisId; Shell.RaiseShellChanged(); } }

    public void MutateState(Action<MachineSettingsSessionState> edit)
    {
        if (!_owner.IsParametersMode || _owner.IsDemoEditorRestricted || _owner.IsCommitting) return;
        edit(_state); ClearPreview(); Shell.RaiseShellChanged();
    }

    public void DiscardActiveSectionDraft()
    {
        if (_owner.IsCommitting) return;
        if (IsDriveSection) _state.DiscardDrive(); else if (IsCalibSection) _state.DiscardCalib(); else _state.DiscardAll();
        ClearPreview(); _owner.ReportMachineSettingsSuccess();
    }

    public void DiscardAllDrafts(bool resetSection = true) { _state.DiscardAll(); if (resetSection) _state.ActiveSection = "OVERVIEW"; ClearPreview(); }

    public void OnScopeOrRoleChanged(bool restricted)
    {
        if (!IsCommitting) ClearPreview();
        if (restricted) { _abandonedGen = _readGen; IsPendingRead = false; _state.DiscardAll(); _state.ActiveSection = "OVERVIEW"; }
    }

    internal void AbandonPendingRead() { _abandonedGen = _readGen; IsPendingRead = false; ClearPreview(); }
    public void CancelDiffPreview() { if (!_owner.IsCommitting) { ClearPreview(); _owner.ReportMachineSettingsSuccess(); } }
    private void ClearPreview() { IsDiffPreviewOpen = false; ActivePreview = null; _previewPin = null; }
    private bool ClearAndFail(string code) { ClearPreview(); return _owner.ReportMachineSettingsError(code); }

    public async Task<bool> PreviewDiffAsync(CancellationToken ct = default)
    {
        if (!IsEditorActive) return _owner.ReportMachineSettingsError("WRONG_ENTRY_MODE");
        string? g = _owner.CheckMachineSettingsGate();
        if (g is not null || Shell.LatestSnapshot is not { } s0) return _owner.ReportMachineSettingsError(g ?? IpcProtocolV1.CoreDisconnectedCode);
        if (!Shell.TryBeginIpcBusy()) return _owner.ReportMachineSettingsError("IO_BUSY");
        long gen = ++_readGen; IsPendingRead = true;
        var pin = MachineSettingsPreviewPin.Capture(this, s0);
        ClearPreview(); _previewPin = pin; Shell.RaiseShellChanged();
        try
        {
            var (cmd, payload) = pin.BuildPayload(preview: true);
            var res = await Shell.IpcClient.SendCommandAsync(cmd, payload, ct: ct);
            if (_owner.IsDisposed || _abandonedGen >= gen) { ClearPreview(); return false; }
            if (_owner.IsDemoEditorRestricted) return ClearAndFail(IpcProtocolV1.AuthRoleForbiddenCode);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { ClearPreview(); return _owner.ReportMachineSettingsUnknown(); }
            if (res.Receipt.Outcome != OperationOutcome.Committed || MachineSettingsPreviewPin.ParseData<MachineSettingsPreviewDto>(res) is not { } pv)
                return ClearAndFail(MachineSettingsPreviewPin.FirstErr(res, "PREVIEW_REJECTED"));
            if (pv.Diffs.Count == 0) return ClearAndFail("MACHINE_SETTINGS_NO_OP");
            if (_previewPin != pin || Shell.LatestSnapshot is not { } s1 || MachineSettingsPreviewPin.Capture(this, s1) != pin)
                return ClearAndFail("PREVIEW_BINDING_CHANGED");
            _previewPin = pin; ActivePreview = pv; IsDiffPreviewOpen = true;
            return _owner.ReportMachineSettingsSuccess();
        }
        finally { if (!IsDiffPreviewOpen) _previewPin = null; if (_readGen == gen) IsPendingRead = false; Shell.EndIpcBusy(); }
    }

    public async Task<bool> ApplyAsync(CancellationToken ct = default)
    {
        if (!IsEditorActive || !IsDiffPreviewOpen || ActivePreview is null) return _owner.ReportMachineSettingsError("PREVIEW_REQUIRED");
        if (_owner.IsDemoEditorRestricted) return ClearAndFail(IpcProtocolV1.AuthRoleForbiddenCode);
        if (_previewPin is not { } pin || Shell.LatestSnapshot is not { } s0 || MachineSettingsPreviewPin.Capture(this, s0) != pin)
            return ClearAndFail("PREVIEW_BINDING_CHANGED");
        if (_owner.CheckMachineSettingsGate() is { } g) return _owner.ReportMachineSettingsError(g);
        if (!Shell.TryBeginIpcBusy()) return _owner.ReportMachineSettingsError("IO_BUSY");
        string prevProf = Shell.CurrentProfileCode;
        bool isDrive = pin.Section == "DRIVE";
        try
        {
            IsCommitting = true; Shell.RaiseShellChanged();
            var (cmd, payload) = pin.BuildPayload(preview: false);
            var res = await Shell.IpcClient.SendCommandAsync(cmd, payload, ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) { ClearPreview(); return _owner.ReportMachineSettingsUnknown(); }
            if (res.Receipt.Outcome != OperationOutcome.Committed || MachineSettingsPreviewPin.ParseData<MachineSettingsBundleDto>(res) is not { } b)
                return _owner.ReportMachineSettingsError(MachineSettingsPreviewPin.FirstErr(res, "APPLY_MACHINE_SETTINGS_REJECTED"));
            _state.ApplyServerBundle(b, resetDrive: isDrive || !_state.IsDriveDirty, resetCalib: !isDrive || !_state.IsCalibDirty);
            if (Shell.CurrentProfileCode != prevProf) Shell.SyncAfterMachineSettingsProfileChange();
            ClearPreview();
            return _owner.ReportMachineSettingsSuccess();
        }
        finally { IsCommitting = false; Shell.EndIpcBusy(); }
    }

    public async Task<bool> VerifyPlcAsync(CancellationToken ct = default)
    {
        if (_owner.CheckMachineSettingsGate() is { } g) return _owner.ReportMachineSettingsError(g);
        if (!Shell.TryBeginIpcBusy()) return _owner.ReportMachineSettingsError("IO_BUSY");
        try
        {
            IsCommitting = true; Shell.RaiseShellChanged();
            var res = await Shell.IpcClient.SendCommandAsync("MachineSettingsVerifyPlc", "{}", ct: ct);
            if (res.Receipt.Outcome == OperationOutcome.Unknown) return _owner.ReportMachineSettingsUnknown();
            if (res.Receipt.Outcome != OperationOutcome.Committed || MachineSettingsPreviewPin.ParseData<MachineSettingsBundleDto>(res) is not { } b)
                return _owner.ReportMachineSettingsError(MachineSettingsPreviewPin.FirstErr(res, "VERIFY_PLC_REJECTED"));
            _state.ApplyServerBundle(b, !_state.IsDriveDirty, !_state.IsCalibDirty);
            return _owner.ReportMachineSettingsSuccess();
        }
        finally { IsCommitting = false; Shell.EndIpcBusy(); }
    }

    public static bool TryNum(string raw, out double v) => double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && double.IsFinite(v);
    public static bool TryInt(string raw, out int v) => int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out v);
}
