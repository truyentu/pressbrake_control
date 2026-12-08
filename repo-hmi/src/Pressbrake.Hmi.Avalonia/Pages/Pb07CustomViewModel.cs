using System.Globalization;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Hmi.Avalonia.Shell;

namespace Pressbrake.Hmi.Avalonia.Pages;

public sealed class Pb07CustomViewModel : IDisposable
{
    private const decimal NormOne = 1.000000000000000000000000000000000m;
    private readonly List<(decimal Dec, double Val)> _ownPresets = [];
    private readonly List<SpringbackPoint> _ownSpringback = [];
    private readonly List<ThicknessFactorPoint> _ownFactors = [];
    private MaterialCustomSnapshot? _pinnedTemplateSnap;
    private bool _ownPresetsEnabled, _ownSbEnabled, _ownTfEnabled;
    private string _cleanSig = string.Empty;
    private string? _pendingDirtyIntent, _stagedSwitchMatId;
    private (bool IsSpringback, string PointId)? _pendingDeletePoint;
    private long _ptSeq = 10;

    public Pb07CustomViewModel(KioskShellViewModel shell, string? materialId = null)
    {
        Shell = shell ?? throw new ArgumentNullException(nameof(shell));
        LoadMaterialSession(materialId ?? Shell.Materials.LastSelectedMaterialId ?? Shell.Materials.GetMaterials().FirstOrDefault()?.MaterialId ?? string.Empty);
    }

    public KioskShellViewModel Shell { get; } public string MaterialId { get; private set; } = string.Empty;
    public long PinnedMaterialRevision { get; private set; } public long PinnedConfigRevision { get; private set; } public long? PinnedTemplateRevision { get; private set; }
    public bool UseDefaultTemplate { get; private set; }
    public bool PresetsEnabled => EffectiveSnap().PresetsEnabled; public IReadOnlyList<double> EffectivePresetsMm => EffectiveSnap().PresetsMm;
    public bool SpringbackEnabled => EffectiveSnap().SpringbackEnabled; public IReadOnlyList<SpringbackPoint> EffectiveSpringbackPoints => EffectiveSnap().SpringbackPoints;
    public bool ThicknessFactorEnabled => EffectiveSnap().ThicknessFactorEnabled; public IReadOnlyList<ThicknessFactorPoint> EffectiveThicknessFactorPoints => EffectiveSnap().ThicknessFactorPoints;
    public string? SelectedCustomKind { get; private set; } public string? SelectedCustomKey { get; private set; }
    public string? PopupKind { get; private set; } public string? PopupTargetKey { get; private set; }
    public string PopupAngleOrPresetText { get; private set; } = string.Empty; public string PopupValueText { get; private set; } = string.Empty;
    public bool IsPopupImeComposing { get; private set; } public bool IsPointPopupOpen => PopupKind is not null;
    public string UnitStatusCode => "UNCONFIRMED_UNIT"; public bool ComputeReady => false;
    public bool IsDirty => DraftSig() != _cleanSig;
    public bool IsDirtyGuardOpen => _pendingDirtyIntent is not null; public bool IsDeletePointConfirmOpen => _pendingDeletePoint is not null;
    public string? LastErrorCode { get; private set; }
    public string SummaryText => $"Mat:{MaterialId} Presets:[{(EffectivePresetsMm.Count == 0 ? "—" : string.Join(", ", EffectivePresetsMm.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture))))}] SB:{EffectiveSpringbackPoints.Count} TF:{EffectiveThicknessFactorPoints.Count} ({UnitStatusCode})";

    private void LoadMaterialSession(string matId)
    {
        MaterialId = matId; var mat = Shell.Materials.GetMaterial(matId); PinnedMaterialRevision = mat?.Revision ?? 0;
        var cfg = string.IsNullOrWhiteSpace(matId) ? new(string.Empty, 1, false, null, new(false, [], false, [], false, [], false, []), null) : Shell.Materials.GetOrCreateCustomConfig(matId);
        PinnedConfigRevision = cfg.ConfigRevision; UseDefaultTemplate = cfg.UseDefaultTemplate; PinnedTemplateRevision = cfg.PinnedTemplateRevision; _pinnedTemplateSnap = cfg.PinnedTemplateSnapshot;
        _ownPresetsEnabled = cfg.Own.PresetsEnabled; _ownPresets.Clear();
        var pk = cfg.Own.PresetKeys; for (int i = 0; i < cfg.Own.PresetsMm.Count; i++) { double v = cfg.Own.PresetsMm[i]; decimal dc = pk is not null && pk.Count == cfg.Own.PresetsMm.Count ? pk[i] / NormOne : (decimal)v / NormOne; _ownPresets.Add((dc, v)); }
        _ownPresets.Sort((a, b) => a.Dec.CompareTo(b.Dec));
        _ownSbEnabled = cfg.Own.SpringbackEnabled; _ownSpringback.Clear(); _ownSpringback.AddRange(cfg.Own.SpringbackPoints.OrderBy(p => p.CanonicalAngle));
        _ownTfEnabled = cfg.Own.ThicknessFactorEnabled; _ownFactors.Clear(); _ownFactors.AddRange(cfg.Own.ThicknessFactorPoints.OrderBy(p => p.CanonicalAngle));
        _pendingDirtyIntent = null; _stagedSwitchMatId = null; _pendingDeletePoint = null; PopupKind = null; PopupTargetKey = null; SelectedCustomKind = null; SelectedCustomKey = null; _cleanSig = DraftSig();
        if (!string.IsNullOrWhiteSpace(matId)) Shell.Materials.SetLastSelectedMaterialId(mat is not null ? matId : null);
    }

    public bool SelectCustomItem(string kind, string key) { if (kind is not ("PRESET" or "SB" or "TF") || string.IsNullOrWhiteSpace(key)) return Fail("INVALID_SELECTION"); SelectedCustomKind = kind; SelectedCustomKey = key; return Ok(); }
    public bool OpenPresetPopup(int? index = null) { if (CheckOwnWriteGates() is { } g) return Fail(g); if (index is int i && (i < 0 || i >= _ownPresets.Count)) return Fail("PRESET_INDEX_OUT_OF_RANGE"); PopupKind = "PRESET"; PopupTargetKey = index?.ToString(CultureInfo.InvariantCulture); PopupAngleOrPresetText = index is int ix ? _ownPresets[ix].Dec.ToString(CultureInfo.InvariantCulture) : string.Empty; PopupValueText = string.Empty; IsPopupImeComposing = false; return Ok(); }
    public bool OpenPointPopup(bool isSpringback, string? pointId = null)
    {
        if (CheckOwnWriteGates() is { } g) return Fail(g);
        if (pointId is not null && !(isSpringback ? _ownSpringback.Any(p => p.Id == pointId) : _ownFactors.Any(p => p.Id == pointId))) return Fail("POINT_NOT_FOUND");
        PopupKind = isSpringback ? "SB" : "TF"; PopupTargetKey = pointId; IsPopupImeComposing = false;
        if (pointId is null) { PopupAngleOrPresetText = string.Empty; PopupValueText = string.Empty; return Ok(); }
        if (isSpringback) { var p = _ownSpringback.First(x => x.Id == pointId); PopupAngleOrPresetText = p.CanonicalAngle.ToString(CultureInfo.InvariantCulture); PopupValueText = p.CompDeg is double cv ? ((decimal)cv / NormOne).ToString(CultureInfo.InvariantCulture) : string.Empty; }
        else { var p = _ownFactors.First(x => x.Id == pointId); PopupAngleOrPresetText = p.CanonicalAngle.ToString(CultureInfo.InvariantCulture); PopupValueText = p.RawFactor is double fv ? ((decimal)fv / NormOne).ToString(CultureInfo.InvariantCulture) : string.Empty; }
        return Ok();
    }
    public void SetPopupInput(string first, string? second = null, bool imeComposing = false) { PopupAngleOrPresetText = first ?? string.Empty; PopupValueText = second ?? string.Empty; IsPopupImeComposing = imeComposing; Shell.RaiseShellChanged(); }
    public bool ConfirmPopup()
    {
        if (!IsPointPopupOpen) return Fail("NO_POPUP_OPEN");
        if (IsPopupImeComposing) return false;
        bool ok = PopupKind switch { "PRESET" => PopupTargetKey is { } k && int.TryParse(k, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx) ? UpdatePreset(idx, PopupAngleOrPresetText) : AddPreset(PopupAngleOrPresetText), "SB" => UpsertSpringbackPoint(PopupTargetKey, PopupAngleOrPresetText, PopupValueText), "TF" => UpsertThicknessFactorPoint(PopupTargetKey, PopupAngleOrPresetText, PopupValueText), _ => false };
        if (ok) CancelPopup();
        return ok;
    }
    public void CancelPopup() { PopupKind = null; PopupTargetKey = null; PopupAngleOrPresetText = string.Empty; PopupValueText = string.Empty; IsPopupImeComposing = false; LastErrorCode = null; Shell.RaiseShellChanged(); }

    public bool SetUseDefaultTemplate(bool useDefault)
    {
        if (CheckSetupGates() is { } g) return Fail(g);
        UseDefaultTemplate = useDefault; PinnedTemplateRevision = useDefault ? Shell.Materials.GlobalTemplateRevision : null;
        _pinnedTemplateSnap = useDefault ? Shell.Materials.GlobalDefaultTemplate : null; return Ok();
    }

    public bool SetPresetsEnabled(bool enabled) => CheckOwnWriteGates() is { } g ? Fail(g) : SetFlag(ref _ownPresetsEnabled, enabled);
    public bool AddPreset(string rawMm) => CheckOwnWriteGates() is { } g ? Fail(g) : !MaterialLibraryStore.TryParseCanonicalDecimal(rawMm, false, false, out decimal? dec, out double? val) || !dec.HasValue ? Fail("INVALID_PRESET_THICKNESS") : _ownPresets.Any(x => x.Dec == dec.Value) ? Fail("DUPLICATE_PRESET") : PutPreset(-1, dec.Value, val!.Value);
    public bool UpdatePreset(int index, string rawMm) => CheckOwnWriteGates() is { } g ? Fail(g) : index < 0 || index >= _ownPresets.Count ? Fail("PRESET_INDEX_OUT_OF_RANGE") : !MaterialLibraryStore.TryParseCanonicalDecimal(rawMm, false, false, out decimal? dec, out double? val) || !dec.HasValue ? Fail("INVALID_PRESET_THICKNESS") : _ownPresets.Where((_, i) => i != index).Any(x => x.Dec == dec.Value) ? Fail("DUPLICATE_PRESET") : PutPreset(index, dec.Value, val!.Value);
    private bool PutPreset(int idx, decimal dec, double val) { if (idx >= 0) _ownPresets[idx] = (dec, val); else _ownPresets.Add((dec, val)); _ownPresets.Sort((a, b) => a.Dec.CompareTo(b.Dec)); return Ok(); }
    public bool DeletePreset(int index) { if (CheckOwnWriteGates() is { } g) return Fail(g); if (index < 0 || index >= _ownPresets.Count) return Fail("PRESET_INDEX_OUT_OF_RANGE"); _ownPresets.RemoveAt(index); return Ok(); }

    public bool SetSpringbackEnabled(bool enabled) => CheckOwnWriteGates() is { } g ? Fail(g) : SetFlag(ref _ownSbEnabled, enabled);
    public bool UpsertSpringbackPoint(string? pointId, string rawAngleDeg, string? rawCompDeg)
    {
        if (CheckOwnWriteGates() is { } g) return Fail(g);
        if (!TryParseAngleKey(rawAngleDeg, out decimal aDec, out double aDbl)) return Fail("INVALID_SPRINGBACK_ANGLE");
        if (!MaterialLibraryStore.TryParseCanonicalDecimal(rawCompDeg, true, true, out _, out double? comp)) return Fail("INVALID_SPRINGBACK_VALUE");
        if (_ownSpringback.Any(p => p.Id != pointId && p.CanonicalAngle == aDec)) return Fail("DUPLICATE_SPRINGBACK_ANGLE");
        int idx = pointId is null ? -1 : _ownSpringback.FindIndex(p => p.Id == pointId); if (pointId is not null && idx < 0) return Fail("POINT_NOT_FOUND");
        var pt = new SpringbackPoint(pointId ?? $"sb-{++_ptSeq:D3}", aDbl, comp, aDec); if (idx >= 0) _ownSpringback[idx] = pt; else _ownSpringback.Add(pt);
        _ownSpringback.Sort((a, b) => a.CanonicalAngle.CompareTo(b.CanonicalAngle)); return Ok();
    }

    public bool SetThicknessFactorEnabled(bool enabled) => CheckOwnWriteGates() is { } g ? Fail(g) : SetFlag(ref _ownTfEnabled, enabled);
    public bool UpsertThicknessFactorPoint(string? pointId, string rawAngleDeg, string? rawFactor)
    {
        if (CheckOwnWriteGates() is { } g) return Fail(g);
        if (!TryParseAngleKey(rawAngleDeg, out decimal aDec, out double aDbl)) return Fail("INVALID_FACTOR_ANGLE");
        if (!MaterialLibraryStore.TryParseCanonicalDecimal(rawFactor, true, true, out _, out double? fac)) return Fail("INVALID_FACTOR_VALUE");
        if (_ownFactors.Any(p => p.Id != pointId && p.CanonicalAngle == aDec)) return Fail("DUPLICATE_FACTOR_ANGLE");
        int idx = pointId is null ? -1 : _ownFactors.FindIndex(p => p.Id == pointId); if (pointId is not null && idx < 0) return Fail("POINT_NOT_FOUND");
        var pt = new ThicknessFactorPoint(pointId ?? $"tf-{++_ptSeq:D3}", aDbl, fac, aDec); if (idx >= 0) _ownFactors[idx] = pt; else _ownFactors.Add(pt);
        _ownFactors.Sort((a, b) => a.CanonicalAngle.CompareTo(b.CanonicalAngle)); return Ok();
    }

    public bool RequestDeletePoint(bool isSpringback, string pointId) => CheckOwnWriteGates() is { } g ? Fail(g) : !(isSpringback ? _ownSpringback.Any(p => p.Id == pointId) : _ownFactors.Any(p => p.Id == pointId)) ? Fail("POINT_NOT_FOUND") : (_pendingDeletePoint = (isSpringback, pointId)) is not null && Ok();
    public bool ConfirmDeletePoint() { if (_pendingDeletePoint is not { } d) return Fail("NO_DELETE_CONFIRM"); if (CheckOwnWriteGates() is { } g) return Fail(g); if (d.IsSpringback) _ownSpringback.RemoveAll(p => p.Id == d.PointId); else _ownFactors.RemoveAll(p => p.Id == d.PointId); _pendingDeletePoint = null; return Ok(); }
    public void CancelDeletePoint() { _pendingDeletePoint = null; LastErrorCode = null; Shell.RaiseShellChanged(); }
    public CustomAngleQueryResult QueryAtAngle(double queryAngleDeg) => MaterialLibraryStore.EvaluateCustomSnapshot(EffectiveSnap(), queryAngleDeg);

    public bool Save() => IsPointPopupOpen || IsDeletePointConfirmOpen || IsDirtyGuardOpen ? Fail("MODAL_OPEN") : SaveCore();
    private bool SaveCore()
    {
        if (CheckSetupGates() is { } g) return Fail(g);
        if (!Shell.Materials.TryCommitCustomConfig(MaterialId, PinnedMaterialRevision, PinnedConfigRevision, UseDefaultTemplate, PinnedTemplateRevision, OwnSnap(), out var committed, out string? err)) return Fail(err!);
        PinnedConfigRevision = committed!.ConfigRevision; _pinnedTemplateSnap = committed.PinnedTemplateSnapshot; _cleanSig = DraftSig();
        if (_pendingDirtyIntent is { } intent) { _pendingDirtyIntent = null; return CompleteDirtyIntent(intent); }
        return Ok();
    }

    public bool SwitchMaterial(string targetMaterialId) => IsPointPopupOpen || IsDeletePointConfirmOpen || IsDirtyGuardOpen ? Fail("MODAL_OPEN") : Shell.Materials.GetMaterial(targetMaterialId) is null ? Fail("MATERIAL_NOT_FOUND") : targetMaterialId == MaterialId ? Ok() : IsDirty ? StageSwitch(targetMaterialId) : LoadOk(targetMaterialId);
    private bool StageSwitch(string id) { _stagedSwitchMatId = id; _pendingDirtyIntent = "SWITCH_MAT"; Shell.RaiseShellChanged(); return false; }
    private bool LoadOk(string id) { LoadMaterialSession(id); return Ok(); }
    public bool NavigateBack() { if (IsPointPopupOpen || IsDeletePointConfirmOpen || IsDirtyGuardOpen) return Fail("MODAL_OPEN"); if (IsDirty) { _pendingDirtyIntent = "BACK"; Shell.RaiseShellChanged(); return false; } Shell.Materials.SetLastSelectedMaterialId(Shell.Materials.GetMaterial(MaterialId) is not null ? MaterialId : null); return Shell.ReturnToCaller(Shell.CreatePageViewModel); }
    public bool DirtyGuardSave() => _pendingDirtyIntent is not null && !IsPointPopupOpen && !IsDeletePointConfirmOpen && SaveCore();
    public bool DirtyGuardDiscard() { string? intent = _pendingDirtyIntent; _pendingDirtyIntent = null; LoadMaterialSession(MaterialId); return intent is null ? Ok() : CompleteDirtyIntent(intent); }
    public void DirtyGuardCancel() { _pendingDirtyIntent = null; _stagedSwitchMatId = null; LastErrorCode = null; Shell.RaiseShellChanged(); }
    private bool CompleteDirtyIntent(string intent) => intent == "SWITCH_MAT" && _stagedSwitchMatId is { } nextId ? LoadOk(ClearSwitch(nextId)) : intent == "BACK" && NavigateBack();
    private string ClearSwitch(string id) { _stagedSwitchMatId = null; return id; }

    private MaterialCustomSnapshot OwnSnap() => new(_ownPresetsEnabled, _ownPresets.Select(x => x.Val).ToArray(), _ownSbEnabled, _ownSpringback.ToArray(), _ownTfEnabled, _ownFactors.ToArray(), false, _ownPresets.Select(x => x.Dec).ToArray());
    private MaterialCustomSnapshot EffectiveSnap() => UseDefaultTemplate ? (_pinnedTemplateSnap ?? Shell.Materials.GlobalDefaultTemplate) : OwnSnap();
    private string DraftSig() => FormattableString.Invariant($"{UseDefaultTemplate}|{PinnedTemplateRevision}|{_ownPresetsEnabled}:{string.Join(';', _ownPresets.Select(x => x.Dec.ToString(CultureInfo.InvariantCulture)))}|{_ownSbEnabled}:{string.Join(';', _ownSpringback.Select(p => FormattableString.Invariant($"{p.Id}:{p.CanonicalAngle}:{(decimal?)p.CompDeg}")))}|{_ownTfEnabled}:{string.Join(';', _ownFactors.Select(p => FormattableString.Invariant($"{p.Id}:{p.CanonicalAngle}:{(decimal?)p.RawFactor}")))}");
    private static bool TryParseAngleKey(string? raw, out decimal dec, out double dbl) { dec = 0m; dbl = 0; return MaterialLibraryStore.TryParseCanonicalDecimal(raw, false, false, out decimal? d, out double? v) && d is > 0m and <= 180m && v is > 0.0 and <= 180.0 && (dec = d.Value) > 0m && (dbl = v.Value) > 0.0; }
    private bool SetFlag(ref bool f, bool v) { f = v; return Ok(); }
    private string? CheckOwnWriteGates() => CheckSetupGates() ?? (UseDefaultTemplate ? "DEFAULT_TEMPLATE_READONLY" : null);
    private string? CheckSetupGates() => Shell.Keypad.IsOpen ? "KEYPAD_BUFFER_OPEN" : Shell.ScreenCleaning.IsActive ? "SCREEN_CLEANING_ACTIVE" : Shell.CurrentRole is not (UserRole.Setup or UserRole.Service) ? "ROLE_FORBIDDEN" : Shell.IsCoreDisconnected ? IpcProtocolV1.CoreDisconnectedCode : Shell.HasPendingUnknown || Shell.IsIpcBusy ? "PENDING_UNKNOWN_OPERATION" : !Shell.IsMachineStopped ? IpcProtocolV1.MachineNotStoppedCode : null;
    private bool Ok() { LastErrorCode = null; Shell.RaiseShellChanged(); return true; }
    private bool Fail(string code) { LastErrorCode = code; Shell.RaiseShellChanged(); return false; }
    public void Dispose() { }
}
