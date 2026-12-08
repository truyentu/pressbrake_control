using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Transport;

namespace Pressbrake.Hmi.Avalonia.Features.MachineSettings;

public sealed class MachineSettingsSessionState
{
    public const double MaxSafePulseFreqHz = 1_800_000.0;
    public const int MaxPlcDintTerm = 2_000_000_000;
    public static readonly string[] CanonicalAxes = ["Y1", "Y2", "X", "R", "Z1", "Z2", "CROWN"];
    private static readonly AxisChannelKind[] AllCrownChannels =
        [AxisChannelKind.Db25Axis5, AxisChannelKind.EtherCatEm02DpCh0, AxisChannelKind.CanOpenNode, AxisChannelKind.Rs485Actuator];
    private static readonly AxisChannelKind[] ExpansionCrownChannels =
        [AxisChannelKind.EtherCatEm02DpCh0, AxisChannelKind.CanOpenNode, AxisChannelKind.Rs485Actuator];

    public MachineSettingsSessionState(MachineProfileKind initialProfile)
    {
        var topo = initialProfile == MachineProfileKind.SingleY ? RamTopologyKind.SingleScrewY : RamTopologyKind.DualScrewY1Y2;
        var drive = CreateDefaultDrive(topo);
        var calib = CreateDefaultCalib();
        Bundle = new(drive, calib, ComputeAllDerived(drive, calib), "DEFAULT_SEED", 0x1000_0001u, null, false);
        DraftDrive = drive;
        DraftCalib = calib;
    }

    public MachineSettingsBundleDto Bundle { get; private set; }
    public MachineDriveConfigDto DraftDrive { get; set; }
    public MachineCalibrationLimitsDto DraftCalib { get; set; }
    public string ActiveSection { get; set; } = "OVERVIEW";
    public int DriveSubTab { get; set; }
    public int CalibSubTab { get; set; }
    public string SelectedAxisId { get; set; } = "Y1";

    public bool IsDriveDirty => !DraftDrive.Equals(Bundle.StoredDrive);
    public bool IsCalibDirty => !DraftCalib.Equals(Bundle.StoredCalib);
    public bool IsDirty => IsDriveDirty || IsCalibDirty;

    public IReadOnlyList<AxisChannelKind> GetAvailableCrownChannels() =>
        DraftDrive.RamTopology == RamTopologyKind.DualScrewY1Y2 && DraftDrive.Axes.Skip(2).Take(4).All(a => a.Enabled)
            ? ExpansionCrownChannels : AllCrownChannels;

    public void ApplyServerBundle(MachineSettingsBundleDto next, bool resetDrive, bool resetCalib)
    {
        Bundle = next;
        if (resetDrive) DraftDrive = next.StoredDrive;
        if (resetCalib) DraftCalib = next.StoredCalib;
        EnsureValidSelectedAxis();
    }

    public void DiscardDrive() { DraftDrive = Bundle.StoredDrive; EnsureValidSelectedAxis(); }
    public void DiscardCalib() => DraftCalib = Bundle.StoredCalib;
    public void DiscardAll() { DraftDrive = Bundle.StoredDrive; DraftCalib = Bundle.StoredCalib; EnsureValidSelectedAxis(); }

    public void EnsureValidSelectedAxis()
    {
        if (!DraftDrive.Axes.Any(a => a.AxisId == SelectedAxisId && a.Enabled)) SelectedAxisId = "Y1";
    }

    public void SwitchRamTopology(RamTopologyKind nextTopo)
    {
        if (DraftDrive.RamTopology == nextTopo) return;
        var axes = DraftDrive.Axes.ToArray();
        bool dual = nextTopo == RamTopologyKind.DualScrewY1Y2;
        axes[0] = axes[0] with { Enabled = true, Channel = AxisChannelKind.Db25Axis0 };
        axes[1] = axes[1] with { Enabled = dual, Channel = dual ? AxisChannelKind.Db25Axis1 : AxisChannelKind.Unassigned };
        int nextDb25 = dual ? (int)AxisChannelKind.Db25Axis2 : (int)AxisChannelKind.Db25Axis1;
        for (int i = 2; i <= 5; i++)
            axes[i] = axes[i] with { Channel = axes[i].Enabled ? (AxisChannelKind)(nextDb25++) : AxisChannelKind.Unassigned };
        if (!dual)
            axes[6] = axes[6] with { Channel = axes[6].Enabled ? AxisChannelKind.Db25Axis5 : AxisChannelKind.Unassigned };
        else if (axes[6].Enabled && axes[6].Channel is >= AxisChannelKind.Db25Axis0 and <= AxisChannelKind.Db25Axis5)
            axes[6] = axes[6] with { Channel = AxisChannelKind.EtherCatEm02DpCh0 };
        DraftDrive = DraftDrive with { RamTopology = nextTopo, Axes = axes };
        EnsureValidSelectedAxis();
    }

    public void ToggleAuxAxis(string axisId, bool enabled)
    {
        var axes = DraftDrive.Axes.ToArray();
        int idx = Array.FindIndex(axes, a => a.AxisId == axisId);
        if (idx < 2) return;
        bool dual = DraftDrive.RamTopology == RamTopologyKind.DualScrewY1Y2;
        if (!enabled)
            axes[idx] = axes[idx] with { Enabled = false, Channel = AxisChannelKind.Unassigned };
        else if (axisId == "CROWN")
        {
            bool db255Used = axes.Where((a, k) => k != idx && a.Enabled).Any(a => a.Channel == AxisChannelKind.Db25Axis5);
            bool allAuxOn = dual && axes.Skip(2).Take(4).All(a => a.Enabled);
            axes[idx] = axes[idx] with { Enabled = true, Channel = (allAuxOn || db255Used) ? AxisChannelKind.EtherCatEm02DpCh0 : AxisChannelKind.Db25Axis5 };
        }
        else
        {
            if (dual && axes.Skip(2).Take(4).Where((_, k) => k + 2 != idx).All(a => a.Enabled)
                && axes[6].Enabled && axes[6].Channel == AxisChannelKind.Db25Axis5)
                axes[6] = axes[6] with { Channel = AxisChannelKind.EtherCatEm02DpCh0 };
            var used = axes.Where((a, k) => k != idx && a.Enabled).Select(a => a.Channel).ToHashSet();
            var free = Enumerable.Range((int)AxisChannelKind.Db25Axis1, 5).Select(v => (AxisChannelKind)v)
                .FirstOrDefault(ch => !used.Contains(ch), AxisChannelKind.Db25Axis5);
            axes[idx] = axes[idx] with { Enabled = true, Channel = free };
        }
        DraftDrive = DraftDrive with { Axes = axes };
        EnsureValidSelectedAxis();
    }

    public void UpdateDriveAxis(string axisId, Func<AxisDrivetrainConfigDto, AxisDrivetrainConfigDto> update)
    {
        DraftDrive = DraftDrive with { Axes = DraftDrive.Axes.Select(a => a.AxisId == axisId ? update(a) : a).ToArray() };
    }

    public void UpdateCalibAxis(string axisId, Func<AxisCalibrationItemDto, AxisCalibrationItemDto> update)
    {
        DraftCalib = DraftCalib with { AxisCalibrations = DraftCalib.AxisCalibrations.Select(a => a.AxisId == axisId ? update(a) : a).ToArray() };
    }

    public DerivedAxisKinematicsDto ComputeLiveDerived(string axisId)
    {
        var d = ActiveSection == "CALIB" ? Bundle.StoredDrive : DraftDrive;
        var c = ActiveSection == "DRIVE" ? Bundle.StoredCalib : DraftCalib;
        return ComputeSingleDerived(d.Axes.FirstOrDefault(a => a.AxisId == axisId) ?? d.Axes[0], d, c);
    }

    public static bool HasAnyPulseFreqError(MachineDriveConfigDto d, MachineCalibrationLimitsDto c)
    {
        double maxRapid = Math.Max(0.0, Math.Max(c.FastApproachSpeedMmS, c.FastReturnSpeedMmS));
        foreach (var ax in d.Axes)
        {
            if (!ax.Enabled) continue;
            var k = ComputeSingleDerived(ax, d, c);
            if (k.ExceedsSafePulseFreq || maxRapid * k.PulsesPerMm > MaxSafePulseFreqHz) return true;
        }
        return false;
    }

    public static IReadOnlyList<DerivedAxisKinematicsDto> ComputeAllDerived(MachineDriveConfigDto d, MachineCalibrationLimitsDto c) =>
        d.Axes.Select(ax => ComputeSingleDerived(ax, d, c)).ToArray();

    private static DerivedAxisKinematicsDto ComputeSingleDerived(
        AxisDrivetrainConfigDto ax, MachineDriveConfigDto d, MachineCalibrationLimitsDto c)
    {
        int ng = Math.Max(1, ax.GearboxNum), dg = Math.Max(1, ax.GearboxDenom);
        int zm = Math.Max(1, ax.PulleyTeethMotor), zs = Math.Max(1, ax.PulleyTeethScrew);
        int leadUm = Math.Max(1, ax.ScrewLeadUm), ppr = Math.Max(1, ax.MotorPulsesPerRev);
        double iTot = ((double)ng / dg) * ((double)zs / zm), leadMm = (leadUm / 1000.0) / iTot;
        Int128 rn = (Int128)1000 * ppr * ng * zs, rd = (Int128)leadUm * dg * zm, a = rn, b = rd;
        while (b != 0) { Int128 t = b; b = a % b; a = t; }
        Int128 g = a <= 0 ? 1 : a, n = rn / g, dn = rd / g;
        var (plcN, plcD) = BoundToDint(n, dn);
        double ppm = (double)n / (double)dn, freq = Math.Max(0.0, c.FastApproachSpeedMmS) * ppm;
        double maxRapid = Math.Max(0.0, Math.Max(c.FastApproachSpeedMmS, c.FastReturnSpeedMmS));
        double peakNm = Math.Max(0.1, d.ServoRatedTorqueNm) * (Math.Max(1, d.ServoMaxPeakTorquePercent) / 100.0);
        double ton = (2.0 * Math.PI * peakNm * iTot * Math.Max(0.1, c.DrivetrainEfficiency)) / (leadUm * 1e-6) / 9806.65;
        return new(ax.AxisId, iTot, leadMm, ppm, plcN, plcD,
            (Math.Max(1, d.ServoMaxRpm) / 60.0) * leadMm, freq, ton, Math.Max(freq, maxRapid * ppm) > MaxSafePulseFreqHz);
    }

    public static (int Num, int Den) BoundToDint(Int128 n, Int128 d)
    {
        if (n <= MaxPlcDintTerm && d <= MaxPlcDintTerm) return ((int)n, (int)d);
        Int128 a = n, b = d, p0 = 0, q0 = 1, p1 = 1, q1 = 0;
        while (b != 0)
        {
            Int128 q = a / b, r = a % b, p2 = q * p1 + p0, q2 = q * q1 + q0;
            if (p2 > MaxPlcDintTerm || q2 > MaxPlcDintTerm)
            {
                Int128 tp = p1 == 0 ? q : (MaxPlcDintTerm - p0) / p1;
                Int128 tq = q1 == 0 ? q : (MaxPlcDintTerm - q0) / q1;
                Int128 t = Int128.Min(tp, tq);
                if (t > 0)
                {
                    Int128 ps = t * p1 + p0, qs = t * q1 + q0;
                    if (p1 == 0 || q1 == 0 || (a - t * b) * q1 < b * qs) { p1 = ps; q1 = qs; }
                }
                break;
            }
            p0 = p1; q0 = q1; p1 = p2; q1 = q2; a = b; b = r;
        }
        return ((int)Int128.Clamp(p1, 1, MaxPlcDintTerm), (int)Int128.Clamp(q1, 1, MaxPlcDintTerm));
    }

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
        [new("Y1", 350, 0, 5, 355), new("Y2", 350, 0, 5, 355), new("X", 600, 0.02, 10, 650),
         new("R", 150, 0.015, 0, 200), new("Z1", 200, 0.03, 50, 1200), new("Z2", 2300, 0.03, 1300, 2450), new("CROWN", 0, 0.01, 0, 5)]);
}
