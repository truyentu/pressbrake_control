using System.Globalization;
using System.Reflection;
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.IpcMockServer;

internal sealed class MockMachineSettingsStore
{
    private static readonly JsonSerializerOptions CmdJson =
        new(ContractJson.DefaultOptions) { PropertyNameCaseInsensitive = true };
    private static readonly PropertyInfo[] DriveProps = typeof(MachineDriveConfigDto)
        .GetProperties().Where(p => p.Name is not ("SchemaId" or "Revision" or "Axes")).ToArray();
    private static readonly PropertyInfo[] CalibProps = typeof(MachineCalibrationLimitsDto)
        .GetProperties().Where(p => p.Name is not ("SchemaId" or "Revision" or "AxisCalibrations")).ToArray();
    private sealed record DriveWire(long? ExpectedRevision = null, MachineDriveConfigDto? Drive = null);
    private sealed record CalibWire(long? ExpectedRevision = null, MachineCalibrationLimitsDto? Calib = null, MachineCalibrationLimitsDto? Calibration = null);

    private MachineDriveConfigDto _drive;
    private MachineCalibrationLimitsDto _calib;
    private IReadOnlyList<DerivedAxisKinematicsDto> _derived;
    private string _syncStage = "DEFAULT_SEED";
    private uint _storedCrc;
    private uint? _verifiedCrc;
    private bool _rehomeNeeded;

    public MockMachineSettingsStore(MachineProfileKind initialProfile)
    {
        _drive = CreateDefaultDrive(initialProfile == MachineProfileKind.SingleY ? RamTopologyKind.SingleScrewY : RamTopologyKind.DualScrewY1Y2);
        _calib = CreateDefaultCalib();
        _derived = MockMachineSettingsValidator.ComputeAllDerived(_drive, _calib);
        _storedCrc = ComputeSimpleCrc(_drive, _calib);
    }

    public bool RehomeNeeded => _rehomeNeeded;
    public MachineSettingsBundleDto GetBundle() => new(_drive, _calib, _derived, _syncStage, _storedCrc, _verifiedCrc, _rehomeNeeded);
    public MachineSettingsSummaryDto GetSummary() => new(
        _drive.Revision, _calib.Revision, _drive.RamTopology, _drive.YFeedbackMode, _drive.ForceTier,
        _drive.Axes.Count(a => a.Enabled), _drive.Axes.Any(a => a.AxisId == "CROWN" && a.Enabled), _syncStage, _storedCrc, _verifiedCrc, _rehomeNeeded);

    public void MarkHomed()
    {
        if (!_rehomeNeeded) return;
        _rehomeNeeded = false;
        if (_verifiedCrc == _storedCrc) _syncStage = "VERIFIED_RUNTIME";
    }

    public void SyncFromProfileSwitch(MachineProfileKind nextKind)
    {
        var target = nextKind == MachineProfileKind.SingleY ? RamTopologyKind.SingleScrewY : RamTopologyKind.DualScrewY1Y2;
        if (_drive.RamTopology == target) return;
        var axes = _drive.Axes.ToArray();
        if (target == RamTopologyKind.SingleScrewY)
            axes[1] = axes[1] with { Enabled = false, Channel = AxisChannelKind.Unassigned };
        else
        {
            if (axes[6].Enabled && axes[6].Channel is >= AxisChannelKind.Db25Axis0 and <= AxisChannelKind.Db25Axis5)
                axes[6] = axes[6] with { Channel = AxisChannelKind.EtherCatEm02DpCh0 };
            int holder = Array.FindIndex(axes, a => a.AxisId != "Y2" && a.Enabled && a.Channel == AxisChannelKind.Db25Axis1);
            if (holder >= 0)
            {
                var used = axes.Where((a, k) => k != 1 && k != holder && a.Enabled).Select(a => a.Channel).ToHashSet();
                var free = Enumerable.Range((int)AxisChannelKind.Db25Axis2, 4).Select(v => (AxisChannelKind)v)
                    .FirstOrDefault(ch => !used.Contains(ch), AxisChannelKind.Db25Axis5);
                axes[holder] = axes[holder] with { Channel = free };
            }
            axes[1] = axes[1] with { Enabled = true, Channel = AxisChannelKind.Db25Axis1 };
        }
        _drive = _drive with { Revision = _drive.Revision + 1, RamTopology = target, Axes = axes };
        _derived = MockMachineSettingsValidator.ComputeAllDerived(_drive, _calib);
        _storedCrc = ComputeSimpleCrc(_drive, _calib);
        _verifiedCrc = null; _syncStage = "STORED_PENDING_PLC_SYNC";
    }

    public (bool BadJson, string? Error, bool Mutates, string DataJson, MachineProfileKind? NextProfile) Execute(
        string action, string? payloadJson, UserRole role, bool isStopped, bool hasPending, bool restartBlocked)
    {
        if (action == "MachineSettingsGet") return (false, null, false, ToJson(GetBundle()), null);
        if (action == "MachineSettingsVerifyPlc")
        {
            if (CheckGate(role, isStopped, hasPending, restartBlocked, 0, 0) is { } vg) return (false, vg, false, string.Empty, null);
            _verifiedCrc = _storedCrc; _syncStage = _rehomeNeeded ? "VERIFIED_PLC_REHOME_NEEDED" : "VERIFIED_RUNTIME";
            return (false, null, true, ToJson(GetBundle()), null);
        }
        bool isDrive = action is "MachineSettingsPreviewDrive" or "MachineSettingsApplyDrive";
        bool isPreview = action is "MachineSettingsPreviewDrive" or "MachineSettingsPreviewCalib";
        if (isDrive)
        {
            var dw = TryJson<DriveWire>(payloadJson);
            if (dw?.Drive is not { } cand) return (true, "INVALID_PAYLOAD_JSON", false, string.Empty, null);
            if (CheckGate(role, isStopped, hasPending, !isPreview && restartBlocked, dw.ExpectedRevision ?? cand.Revision, _drive.Revision) is { } dg)
                return (false, dg, false, string.Empty, null);
            if (MockMachineSettingsValidator.Validate(cand, _calib, out var der) is { } vErr) return (false, vErr, false, string.Empty, null);
            var diffs = BuildDiffs(_drive, cand, DriveProps, ActivationImpactKind.RehomeRequired);
            for (int i = 0; i < 7; i++)
                if (!_drive.Axes[i].Equals(cand.Axes[i]))
                    diffs.Add(new($"Axes[{cand.Axes[i].AxisId}]", $"{_drive.Axes[i]}", $"{cand.Axes[i]}", ActivationImpactKind.RehomeRequired));
            if (isPreview) return (false, null, false, ToJson(new MachineSettingsPreviewDto("DRIVE", _drive.Revision, ActivationImpactKind.RehomeRequired, diffs, der)), null);
            if (diffs.Count == 0) return (false, "MACHINE_SETTINGS_NO_OP", false, string.Empty, null);
            _drive = cand with { Revision = _drive.Revision + 1 }; _derived = der; _rehomeNeeded = true;
            _storedCrc = ComputeSimpleCrc(_drive, _calib); _verifiedCrc = _storedCrc; _syncStage = "VERIFIED_PLC_REHOME_NEEDED";
            return (false, null, true, ToJson(GetBundle()), _drive.RamTopology == RamTopologyKind.SingleScrewY ? MachineProfileKind.SingleY : MachineProfileKind.DualY1Y2);
        }
        var cw = TryJson<CalibWire>(payloadJson);
        if ((cw?.Calib ?? cw?.Calibration) is not { } cCand) return (true, "INVALID_PAYLOAD_JSON", false, string.Empty, null);
        if (CheckGate(role, isStopped, hasPending, !isPreview && restartBlocked, cw!.ExpectedRevision ?? cCand.Revision, _calib.Revision) is { } cg)
            return (false, cg, false, string.Empty, null);
        if (MockMachineSettingsValidator.Validate(_drive, cCand, out var cDer) is { } cErr) return (false, cErr, false, string.Empty, null);
        var cDiffs = BuildDiffs(_calib, cCand, CalibProps, ActivationImpactKind.HotApplyStopped);
        for (int i = 0; i < 7; i++)
        {
            var x = _calib.AxisCalibrations[i]; var y = cCand.AxisCalibrations[i]; string p = $"AxisCalibrations[{y.AxisId}]";
            if (x.ReferencePositionMm != y.ReferencePositionMm)
                cDiffs.Add(new($"{p}.ReferencePositionMm", Fmt(x.ReferencePositionMm), Fmt(y.ReferencePositionMm), ActivationImpactKind.RehomeRequired));
            if (x.BacklashCompMm != y.BacklashCompMm)
                cDiffs.Add(new($"{p}.BacklashCompMm", Fmt(x.BacklashCompMm), Fmt(y.BacklashCompMm), ActivationImpactKind.HotApplyStopped));
            if (x.SoftLimitMinMm != y.SoftLimitMinMm)
                cDiffs.Add(new($"{p}.SoftLimitMinMm", Fmt(x.SoftLimitMinMm), Fmt(y.SoftLimitMinMm), ActivationImpactKind.HotApplyStopped));
            if (x.SoftLimitMaxMm != y.SoftLimitMaxMm)
                cDiffs.Add(new($"{p}.SoftLimitMaxMm", Fmt(x.SoftLimitMaxMm), Fmt(y.SoftLimitMaxMm), ActivationImpactKind.HotApplyStopped));
        }
        var imp = cDiffs.Any(d => d.Impact == ActivationImpactKind.RehomeRequired) ? ActivationImpactKind.RehomeRequired : ActivationImpactKind.HotApplyStopped;
        if (isPreview) return (false, null, false, ToJson(new MachineSettingsPreviewDto("CALIB", _calib.Revision, imp, cDiffs, cDer)), null);
        if (cDiffs.Count == 0) return (false, "MACHINE_SETTINGS_NO_OP", false, string.Empty, null);
        _calib = cCand with { Revision = _calib.Revision + 1 }; _derived = cDer; _rehomeNeeded |= imp == ActivationImpactKind.RehomeRequired;
        _storedCrc = ComputeSimpleCrc(_drive, _calib); _verifiedCrc = _storedCrc;
        _syncStage = _rehomeNeeded ? "VERIFIED_PLC_REHOME_NEEDED" : "VERIFIED_RUNTIME";
        return (false, null, true, ToJson(GetBundle()), null);
    }

    private static string? CheckGate(UserRole r, bool stop, bool pend, bool rst, long exp, long cur)
        => rst ? "RESTART_REQUIRED_PENDING" : r != UserRole.Service ? IpcProtocolV1.AuthRoleForbiddenCode
        : pend ? "PENDING_OPERATION_BLOCKED" : !stop ? IpcProtocolV1.MachineNotStoppedCode
        : exp != cur ? IpcProtocolV1.RevisionConflictCode : null;

    private static List<MachineSettingsDiffItemDto> BuildDiffs(object b, object a, PropertyInfo[] props, ActivationImpactKind k) =>
        props.Where(p => !Equals(p.GetValue(b), p.GetValue(a))).Select(p => new MachineSettingsDiffItemDto(p.Name, Fmt(p.GetValue(b)), Fmt(p.GetValue(a)), k)).ToList();
    private static string Fmt(object? v) => Convert.ToString(v, CultureInfo.InvariantCulture) ?? string.Empty;
    private static string ToJson<T>(T v) => JsonSerializer.Serialize(v, ContractJson.DefaultOptions);
    private static T? TryJson<T>(string? s) where T : class { try { return string.IsNullOrWhiteSpace(s) ? null : JsonSerializer.Deserialize<T>(s, CmdJson); } catch { return null; } }
    private static uint ComputeSimpleCrc(MachineDriveConfigDto d, MachineCalibrationLimitsDto c) => (uint)(HashCode.Combine(d.Revision, c.Revision, d.RamTopology, d.YFeedbackMode) & 0x7FFF_FFFF) | 0x1000_0000u;

    public static MachineDriveConfigDto CreateDefaultDrive(RamTopologyKind topo)
    {
        bool dual = topo == RamTopologyKind.DualScrewY1Y2;
        static AxisDrivetrainConfigDto Ax(string id, bool en, AxisChannelKind ch, int ppr, int ng, int zm, int zs, int lead, bool inv = false) =>
            new(id, en, ch, PulseOutputModeKind.PulseDirMode0, ppr, ng, 1, zm, zs, lead, inv, false, HomingMethodKind.OrgAndEzLatch, 0x0F);
        return new(MachineDriveConfigDto.RequiredSchemaId, 1, topo, 2500.0, 2150.0, 2050.0, 420.0, 200.0,
            YFeedbackModeKind.WithLinearScale, 1.0, 10000, false, ForceControlTierKind.Tier2Rs485Modbus, null, 115200, 1, 2, 250.0, 2000, 3000, 19.1, 250, 80, 150,
            [Ax("Y1", true, AxisChannelKind.Db25Axis0, 10000, 5, 24, 48, 16000), Ax("Y2", dual, dual ? AxisChannelKind.Db25Axis1 : AxisChannelKind.Unassigned, 10000, 5, 24, 48, 16000),
             Ax("X", true, dual ? AxisChannelKind.Db25Axis2 : AxisChannelKind.Db25Axis1, 10000, 1, 20, 40, 10000), Ax("R", true, dual ? AxisChannelKind.Db25Axis3 : AxisChannelKind.Db25Axis2, 10000, 5, 20, 20, 5000),
             Ax("Z1", true, dual ? AxisChannelKind.Db25Axis4 : AxisChannelKind.Db25Axis3, 10000, 1, 20, 30, 20000), Ax("Z2", true, dual ? AxisChannelKind.Db25Axis5 : AxisChannelKind.Db25Axis4, 10000, 1, 20, 30, 20000, true),
             Ax("CROWN", true, dual ? AxisChannelKind.EtherCatEm02DpCh0 : AxisChannelKind.Db25Axis5, 4000, 10, 20, 20, 4000)]);
    }

    public static MachineCalibrationLimitsDto CreateDefaultCalib() => new(
        MachineCalibrationLimitsDto.RequiredSchemaId, 1, 0.014, 2.00, 1.50, 100.0, 4.0, 10.0, 0.60, 4.0, 110.0,
        800.0, 800.0, 2000.0, 60, 0.85, 32.0, 16.0, 130, 1.50, 0.045, 0.005, 1.50, 0.30, 1.00, 300,
        [new("Y1", 350, 0, 5, 355), new("Y2", 350, 0, 5, 355), new("X", 600, 0.02, 10, 650), new("R", 150, 0.015, 0, 200),
         new("Z1", 200, 0.03, 50, 1200), new("Z2", 2300, 0.03, 1300, 2450), new("CROWN", 0, 0.01, 0, 5)]);
}
