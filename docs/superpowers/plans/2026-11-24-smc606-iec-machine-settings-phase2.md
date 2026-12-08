# SMC606-IEC Machine Settings (`PARAMETERS-QUIT-B02` Offline Phase 2) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use `brand-dev-kit:subagent-driven-development` (recommended) or `brand-dev-kit:executing-plans` to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Unlock real OEM `Machine Settings` (`Controller / Drive` `MACHINE_DRIVE/1` and `Calibration / Limits` `MACHINE_CALIB/1`) end-to-end across `repo-contracts`, `repo-hardware`, `repo-core`, and `repo-hmi` (running natively on both `win-x64` and `linux-x64`) for the `6+1`-axis Pulse/Dir Servo + Gearbox + Timing Belt + Ball Screw press brake controlled by Leadshine `SMC606-IEC`, while preserving 100% of `v0.1.0-offline-mvp` tests, `29/29` approved baselines, and `13/13` governance checksums.

**Architecture:** Additive `Pressbrake.Contracts v1.2.0` (`ProtocolVersion 1.1`) introduces pure immutable DTOs for `MACHINE_DRIVE/1` and `MACHINE_CALIB/1` with zero algorithm leakage. `Pressbrake.Calculation` computes exact `Int128` GCD rational gear ratios (`Axis_Ratio_Nume/Denom`), `1.8 MHz` pulse-frequency safety gates, `No-Scale` mechanical deflection compensation (`mm/Ton` capped), and optional 7th-axis `Crowning` targets; `Pressbrake.Application` enforces 2-phase SQLite CAS transactions (`REHOME_REQUIRED` vs `HOT_APPLY_STOPPED`, `ISO 12622` `<= 10 mm/s` without `AOPD`, `I²t` dwell cap) synchronized via IEEE 802.3 `CRC32` staging handshake with `Smc606FakeTransport`, rendered in `Pressbrake.Hmi.Avalonia` via modular `1280×800` 8-subtab Strangler panels alongside preserved `DEMO_EDITOR/1` regression fixtures.

**Tech Stack:** C# 13 / `.NET 10.0`, `System.Text.Json` (`StrictStringEnumConverter`), `Microsoft.Data.Sqlite` (WAL + CAS), `Avalonia UI 11.x` (`1280×800` industrial touch), `xUnit`, multi-repo local NuGet feed (`.local-nuget/`).

---

## Pre-Flight Branch & Governance Rules (Mandatory for All Tasks)

1. **Preserve `main` (`v0.1.0-offline-mvp`) untouched across all 5 repos:**
   - `pressbrake-docs` (`.`): work on branch `e6/smc606-iec-reference`.
   - `repo-contracts`: checkout new branch `e6/machine-settings-contracts` from `main`.
   - `repo-hardware`: checkout new branch `e6/machine-settings-fake-plc` from `main`.
   - `repo-core`: checkout new branch `e6/machine-settings-core` from `main`.
   - `repo-hmi`: checkout new branch `e6/machine-settings-hmi` from `main`.
2. **Immutable Governance Boundary:**
   - Do **NOT** modify any file in `docs/approved/` (`5,675` files) or any of the 13 files in `scripts/lock_rules.py`.
   - Do **NOT** delete any file without explicit user approval.
   - Keep every newly created `.cs` file strictly modular (`<= 220` lines, single responsibility) so `audit_modularity.py` passes with `0 fail, 0 warn`.

---

## File Structure Map

- **`repo-contracts` (`Version 1.2.0`, `ProtocolVersion 1.1`):**
  - Create: `repo-contracts/src/Pressbrake.Contracts/Dto/MachineSettingsDtos.cs` — Immutable DTOs & strict string enums for `MACHINE_DRIVE/1`, `MACHINE_CALIB/1`, derived kinematics, diff items, preview, and PLC CRC32 sync payload.
  - Modify: `repo-contracts/src/Pressbrake.Contracts/Dto/ServiceAndSnapshotDtos.cs` — Add optional `MachineSettingsSummaryDto? MachineSettings = null` to `ParametersQuitStateDto` (backward-compatible default parameter).
  - Modify: `repo-contracts/src/Pressbrake.Contracts/Pressbrake.Contracts.csproj` & `Protocol/IpcProtocolV1.cs` & `Protocol/ProtocolVersion.cs` — Bump package SemVer `1.1.0` -> `1.2.0` and `ProtocolVersion.Current` `(1, 0)` -> `(1, 1)`.
  - Create: `repo-contracts/tests/Pressbrake.Contracts.Tests/MachineSettingsContractsTests.cs` — Round-trip JSON, NaN/Infinity rejection, and `1.0`/`1.1` version compatibility tests.

- **`repo-hardware` (`Pressbrake.Transport.Fake`):**
  - Modify: `repo-hardware/src/Pressbrake.Transport.Fake/Pressbrake.Transport.Fake.csproj` (`1.1.0` -> `1.2.0` + `dotnet restore --force-evaluate`).
  - Create: `repo-hardware/src/Pressbrake.Transport.Fake/Smc606ConfigStagingSimulator.cs` — Deterministic simulator of `SMC606-IEC` `DDU` 32-bit staging registers, IEEE 802.3 `CRC32` check, `CFG_CMD_SEQ`/`CFG_ACK_SEQ` commit into simulated `PERSISTENT RETAIN`, and `STOPPED` gate enforcement.
  - Modify: `repo-hardware/src/Pressbrake.Transport.Fake/Smc606FakeTransport.cs` — Route `"SyncMachineSettings"` and `"ReadMachineSettingsPlc"` commands to `Smc606ConfigStagingSimulator` and apply updated `CriticalSkewTripMm` + mapped axes (`SingleY` vs `DualY1Y2`, `CROWN`).
  - Create: `repo-hardware/tests/Pressbrake.Hardware.Tests/Smc606ConfigStagingTests.cs` — Unit tests for CRC32 commit, CRC mismatch rejection, moving-axis rejection, and reboot retain persistence.

- **`repo-core` (`Pressbrake.Calculation` & `Pressbrake.Application`):**
  - Modify: `repo-core` `.csproj` files referencing `Pressbrake.Contracts` (`1.1.0` -> `1.2.0` + `dotnet restore --force-evaluate`).
  - Create: `repo-core/src/Pressbrake.Calculation/MachineKinematicsCalculator.cs` — Exact `Int128` GCD reduction, continued-fraction `DINT` bounding (`<= 2_000_000_000`), `1.8 MHz` pulse frequency check, theoretical screw force (`Ton`), `No-Scale` deflection compensation (`mm`), and motorized `Crowning` target (`mm`).
  - Create: `repo-core/src/Pressbrake.Application/MachineSettingsDefaults.cs` — Canonical factory defaults (`2-screw Y1/Y2 + X/R/Z1/Z2 + Crown`) and strict domain/interlock validator (`MachineSettingsValidator`).
  - Create: `repo-core/src/Pressbrake.Application/MachineSettingsService.cs` — SQLite CAS persistence (`MACHINE_DRIVE_CFG`, `MACHINE_CALIB_CFG`), 2-phase `Preview -> Apply -> SyncPlcCrc32 -> VerifyReadback`, `REHOME_REQUIRED` vs `HOT_APPLY_STOPPED` impact tracking, and profile sync (`SingleY` <-> `DualY1Y2`).
  - Modify: `repo-core/src/Pressbrake.Application/CoreApplicationService.cs` (or IPC command router) — Register `MachineSettingsGet`, `MachineSettingsPreview`, `MachineSettingsApply`, and `MachineSettingsVerifyPlc` while keeping `ParametersWriteReal` / `DEMO_EDITOR/1` contract endpoints intact for existing regression suites.
  - Create: `repo-core/tests/Pressbrake.Calculation.Tests/MachineKinematicsCalculatorTests.cs` & `repo-core/tests/Pressbrake.Application.Tests/MachineSettingsServiceTests.cs`.

- **`repo-hmi` (`Pressbrake.Hmi.Avalonia`):**
  - Modify: `repo-hmi` `.csproj` files referencing `Pressbrake.Contracts` (`1.1.0` -> `1.2.0` + `dotnet restore --force-evaluate`).
  - Create: `repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineSettingsWorkspaceViewModel.cs` — Manages sub-view navigation (`Inventory` / `Drive` 4 tabs / `Calib` 4 tabs / `DemoEditor` C45), live derived check card, diff preview pinning, and dirty-owner reporting (`PARAMETERS_MACHINE`).
  - Create: `repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineDriveTabsView.cs` — 4 compact `1280×800` sub-tabs for `Controller / Drive` (`Topology`, `Drivetrain`, `Feedback & I/O`, `Force Bus & Brake`).
  - Create: `repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineCalibTabsView.cs` — 4 compact `1280×800` sub-tabs for `Calibration / Limits` (`Datum & Deflection/Slip`, `Speeds & Decomp`, `Force/I²t/Crown`, `Gantry Sync & Lube`).
  - Create: `repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineSettingsInventoryAndSidebarView.cs` — Unlocked 4-row Inventory table + `320px` auto-derived kinematics/force verification card + 2-phase Diff modal.
  - Modify: `repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Service/ParametersQuitSurfaceView.cs` & `Pages/ParametersQuitViewModel.cs` — Host the unlocked `Machine Settings` views seamlessly while preserving `DEMO_EDITOR/1` mode and all existing `NameScope` control IDs for `B3-U5` visual parity tests.
  - Create: `repo-hmi/tests/Pressbrake.Hmi.Tests/MachineSettingsHmiTests.cs`.

---

### Task 1: Add `MachineSettingsDtos` & Publish `Pressbrake.Contracts v1.2.0`

**Files:**
- Create: `repo-contracts/src/Pressbrake.Contracts/Dto/MachineSettingsDtos.cs`
- Modify: `repo-contracts/src/Pressbrake.Contracts/Dto/ServiceAndSnapshotDtos.cs`
- Modify: `repo-contracts/src/Pressbrake.Contracts/Protocol/ProtocolVersion.cs`
- Modify: `repo-contracts/src/Pressbrake.Contracts/Protocol/IpcProtocolV1.cs`
- Modify: `repo-contracts/src/Pressbrake.Contracts/Pressbrake.Contracts.csproj`
- Test: `repo-contracts/tests/Pressbrake.Contracts.Tests/MachineSettingsContractsTests.cs`

- [ ] **Step 1: Create branch `e6/machine-settings-contracts` and write failing contract tests**

Run in PowerShell:
```powershell
git -C repo-contracts checkout -b e6/machine-settings-contracts
```

Create `repo-contracts/tests/Pressbrake.Contracts.Tests/MachineSettingsContractsTests.cs`:
```csharp
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Xunit;

namespace Pressbrake.Contracts.Tests;

public sealed class MachineSettingsContractsTests
{
    [Fact]
    public void MachineDriveAndCalibDtos_RoundTripStrictJson_PreservesExactValues()
    {
        var y1 = new AxisDrivetrainConfigDto(
            AxisId: "Y1", Enabled: true, Channel: AxisChannelKind.Db25Axis0,
            PulseMode: PulseOutputModeKind.PulseDirMode0, MotorPulsesPerRev: 10000,
            GearboxNum: 5, GearboxDenom: 1, PulleyTeethMotor: 24, PulleyTeethScrew: 48,
            ScrewLeadUm: 16000, InvertPulseDir: false, InvertEncoderDir: false,
            HomingMethod: HomingMethodKind.OrgAndEzLatch, SpecialIoLowActiveMask: 0x0F);

        var drive = new MachineDriveConfigDto(
            SchemaId: MachineDriveConfigDto.RequiredSchemaId,
            Revision: 1,
            RamTopology: RamTopologyKind.DualScrewY1Y2,
            BendingLengthMm: 2500.0,
            ScrewCenterDistanceMm: 2150.0,
            ScaleCenterDistanceMm: 2050.0,
            MaxDaylightMm: 420.0,
            MaxStrokeMm: 200.0,
            YFeedbackMode: YFeedbackModeKind.WithLinearScale,
            YScaleResolutionUm: 1.0,
            ServoFeedbackPulsesPerRev: 10000,
            AopdLaserGuardInstalled: false,
            ForceTier: ForceControlTierKind.Tier2Rs485Modbus,
            DualTorqueDoPin: null,
            Rs485BaudRate: 115200,
            Rs485Y1SlaveId: 1,
            Rs485Y2SlaveId: 2,
            AnalogFullScalePercent: 250.0,
            ServoRatedRpm: 2000,
            ServoMaxRpm: 3000,
            ServoRatedTorqueNm: 19.1,
            ServoMaxPeakTorquePercent: 250,
            BrakeReleaseDelayMs: 80,
            BrakeEngageDelayMs: 150,
            Axes: [y1]);

        string json = JsonSerializer.Serialize(drive, ContractJson.DefaultOptions);
        var back = JsonSerializer.Deserialize<MachineDriveConfigDto>(json, ContractJson.DefaultOptions);

        Assert.Equal(drive, back);
    }

    [Fact]
    public void ProtocolVersion_Minor1Server_AcceptsMinor0AndMinor1Clients()
    {
        Assert.Equal(new ProtocolVersion(1, 1), ProtocolVersion.Current);
        Assert.True(ProtocolVersion.CheckCompatibility(new(1, 1), new(1, 0)).IsCompatible);
        Assert.True(ProtocolVersion.CheckCompatibility(new(1, 1), new(1, 1)).IsCompatible);
        Assert.False(ProtocolVersion.CheckCompatibility(new(1, 0), new(1, 1)).IsCompatible);
    }
}
```

- [ ] **Step 2: Run contract test to verify it fails**

Run: `dotnet test repo-contracts/Pressbrake.Contracts.slnx -c Release --nologo`
Expected: FAIL (`CS0246: The type or namespace name 'AxisDrivetrainConfigDto' could not be found`).

- [ ] **Step 3: Implement `MachineSettingsDtos.cs` and bump `Pressbrake.Contracts` to `1.2.0`**

Create `repo-contracts/src/Pressbrake.Contracts/Dto/MachineSettingsDtos.cs`:
```csharp
using System.Text.Json.Serialization;
using Pressbrake.Contracts.Protocol;

namespace Pressbrake.Contracts.Dto;

[JsonConverter(typeof(StrictStringEnumConverter<RamTopologyKind>))]
public enum RamTopologyKind { SingleScrewY = 0, DualScrewY1Y2 = 1 }

[JsonConverter(typeof(StrictStringEnumConverter<YFeedbackModeKind>))]
public enum YFeedbackModeKind { WithLinearScale = 0, WithoutLinearScaleServoOaOb = 1 }

[JsonConverter(typeof(StrictStringEnumConverter<ForceControlTierKind>))]
public enum ForceControlTierKind { Tier1DriveFixed = 0, Tier2Rs485Modbus = 1, Tier3AnalogEm06Ax = 2 }

[JsonConverter(typeof(StrictStringEnumConverter<AxisChannelKind>))]
public enum AxisChannelKind
{
    Unassigned = 0, Db25Axis0 = 1, Db25Axis1 = 2, Db25Axis2 = 3, Db25Axis3 = 4, Db25Axis4 = 5, Db25Axis5 = 6,
    EtherCatEm02DpCh0 = 7, CanOpenNode = 8, Rs485Actuator = 9
}

[JsonConverter(typeof(StrictStringEnumConverter<PulseOutputModeKind>))]
public enum PulseOutputModeKind { PulseDirMode0 = 0, PulseDirMode1 = 1, PulseDirMode2 = 2, PulseDirMode3 = 3, CwCcwMode4 = 4, CwCcwMode5 = 5 }

[JsonConverter(typeof(StrictStringEnumConverter<HomingMethodKind>))]
public enum HomingMethodKind { OrgAndEzLatch = 0, OrgSwitchOnly = 1 }

[JsonConverter(typeof(StrictStringEnumConverter<ActivationImpactKind>))]
public enum ActivationImpactKind { HotApplyStopped = 0, RehomeRequired = 1 }

public sealed record AxisDrivetrainConfigDto(
    string AxisId, bool Enabled, AxisChannelKind Channel, PulseOutputModeKind PulseMode,
    int MotorPulsesPerRev, int GearboxNum, int GearboxDenom, int PulleyTeethMotor, int PulleyTeethScrew,
    int ScrewLeadUm, bool InvertPulseDir, bool InvertEncoderDir, HomingMethodKind HomingMethod, int SpecialIoLowActiveMask);

public sealed record MachineDriveConfigDto(
    string SchemaId, long Revision, RamTopologyKind RamTopology,
    double BendingLengthMm, double ScrewCenterDistanceMm, double ScaleCenterDistanceMm,
    double MaxDaylightMm, double MaxStrokeMm, YFeedbackModeKind YFeedbackMode, double YScaleResolutionUm,
    int ServoFeedbackPulsesPerRev, bool AopdLaserGuardInstalled, ForceControlTierKind ForceTier,
    int? DualTorqueDoPin, int Rs485BaudRate, int Rs485Y1SlaveId, int Rs485Y2SlaveId, double AnalogFullScalePercent,
    int ServoRatedRpm, int ServoMaxRpm, double ServoRatedTorqueNm, int ServoMaxPeakTorquePercent,
    int BrakeReleaseDelayMs, int BrakeEngageDelayMs, IReadOnlyList<AxisDrivetrainConfigDto> Axes)
{
    public const string RequiredSchemaId = "MACHINE_DRIVE/1";
    public string SchemaId { get; init => field = ContractGuard.RequireExact(value, RequiredSchemaId, nameof(SchemaId)); } = ContractGuard.RequireExact(SchemaId, RequiredSchemaId, nameof(SchemaId));
    public double BendingLengthMm { get; init => field = ContractGuard.RequireFinite(value, nameof(BendingLengthMm)); } = ContractGuard.RequireFinite(BendingLengthMm, nameof(BendingLengthMm));
    public double ScrewCenterDistanceMm { get; init => field = ContractGuard.RequireFinite(value, nameof(ScrewCenterDistanceMm)); } = ContractGuard.RequireFinite(ScrewCenterDistanceMm, nameof(ScrewCenterDistanceMm));
    public double ScaleCenterDistanceMm { get; init => field = ContractGuard.RequireFinite(value, nameof(ScaleCenterDistanceMm)); } = ContractGuard.RequireFinite(ScaleCenterDistanceMm, nameof(ScaleCenterDistanceMm));
    public double MaxDaylightMm { get; init => field = ContractGuard.RequireFinite(value, nameof(MaxDaylightMm)); } = ContractGuard.RequireFinite(MaxDaylightMm, nameof(MaxDaylightMm));
    public double MaxStrokeMm { get; init => field = ContractGuard.RequireFinite(value, nameof(MaxStrokeMm)); } = ContractGuard.RequireFinite(MaxStrokeMm, nameof(MaxStrokeMm));
    public double YScaleResolutionUm { get; init => field = ContractGuard.RequireFinite(value, nameof(YScaleResolutionUm)); } = ContractGuard.RequireFinite(YScaleResolutionUm, nameof(YScaleResolutionUm));
    public double AnalogFullScalePercent { get; init => field = ContractGuard.RequireFinite(value, nameof(AnalogFullScalePercent)); } = ContractGuard.RequireFinite(AnalogFullScalePercent, nameof(AnalogFullScalePercent));
    public double ServoRatedTorqueNm { get; init => field = ContractGuard.RequireFinite(value, nameof(ServoRatedTorqueNm)); } = ContractGuard.RequireFinite(ServoRatedTorqueNm, nameof(ServoRatedTorqueNm));
    public IReadOnlyList<AxisDrivetrainConfigDto> Axes { get; init => field = ContractGuard.Snapshot(value, nameof(Axes)); } = ContractGuard.Snapshot(Axes, nameof(Axes));

    public bool Equals(MachineDriveConfigDto? o) => o is not null && SchemaId == o.SchemaId && Revision == o.Revision
        && RamTopology == o.RamTopology && BendingLengthMm == o.BendingLengthMm && ScrewCenterDistanceMm == o.ScrewCenterDistanceMm
        && ScaleCenterDistanceMm == o.ScaleCenterDistanceMm && MaxDaylightMm == o.MaxDaylightMm && MaxStrokeMm == o.MaxStrokeMm
        && YFeedbackMode == o.YFeedbackMode && YScaleResolutionUm == o.YScaleResolutionUm && ServoFeedbackPulsesPerRev == o.ServoFeedbackPulsesPerRev
        && AopdLaserGuardInstalled == o.AopdLaserGuardInstalled && ForceTier == o.ForceTier && DualTorqueDoPin == o.DualTorqueDoPin
        && Rs485BaudRate == o.Rs485BaudRate && Rs485Y1SlaveId == o.Rs485Y1SlaveId && Rs485Y2SlaveId == o.Rs485Y2SlaveId
        && AnalogFullScalePercent == o.AnalogFullScalePercent && ServoRatedRpm == o.ServoRatedRpm && ServoMaxRpm == o.ServoMaxRpm
        && ServoRatedTorqueNm == o.ServoRatedTorqueNm && ServoMaxPeakTorquePercent == o.ServoMaxPeakTorquePercent
        && BrakeReleaseDelayMs == o.BrakeReleaseDelayMs && BrakeEngageDelayMs == o.BrakeEngageDelayMs && ContractGuard.SeqEq(Axes, o.Axes);

    public override int GetHashCode() { var h = new HashCode(); h.Add(SchemaId); h.Add(Revision); h.Add(RamTopology); ContractGuard.AddSeq(ref h, Axes); return h.ToHashCode(); }
}

public sealed record AxisCalibrationItemDto(string AxisId, double ReferencePositionMm, double BacklashCompMm, double SoftLimitMinMm, double SoftLimitMaxMm)
{
    public double ReferencePositionMm { get; init => field = ContractGuard.RequireFinite(value, nameof(ReferencePositionMm)); } = ContractGuard.RequireFinite(ReferencePositionMm, nameof(ReferencePositionMm));
    public double BacklashCompMm { get; init => field = ContractGuard.RequireFinite(value, nameof(BacklashCompMm)); } = ContractGuard.RequireFinite(BacklashCompMm, nameof(BacklashCompMm));
    public double SoftLimitMinMm { get; init => field = ContractGuard.RequireFinite(value, nameof(SoftLimitMinMm)); } = ContractGuard.RequireFinite(SoftLimitMinMm, nameof(SoftLimitMinMm));
    public double SoftLimitMaxMm { get; init => field = ContractGuard.RequireFinite(value, nameof(SoftLimitMaxMm)); } = ContractGuard.RequireFinite(SoftLimitMaxMm, nameof(SoftLimitMaxMm));
}

public sealed record MachineCalibrationLimitsDto(
    string SchemaId, long Revision, double NoScaleComplianceMmPerTon, double MaxCompensationCapMm, double MaxMotorToScaleSlipMm,
    double FastApproachSpeedMmS, double DefaultMuteOffsetMm, double MaxWorkingSpeedMmS, double DecompressionDistanceMm,
    double DecompressionSpeedMmS, double FastReturnSpeedMmS, double RamAccMmS2, double RamDecMmS2, double EStopDecMmS2,
    int SCurveJerkMs, double DrivetrainEfficiency, double MaxMachineTonnageTon, double MaxSingleScrewTonnageTon,
    int HighLoadDwellThresholdPct, double MaxHighLoadDwellSec, double CrowningGainMmPerTonPerM,
    double InPositionWindowMm, double MaxAllowedTiltMm, double DynamicSkewWarningMm, double CriticalSkewTripMm,
    int AutoLubeWipeEveryStrokes, IReadOnlyList<AxisCalibrationItemDto> AxisCalibrations)
{
    public const string RequiredSchemaId = "MACHINE_CALIB/1";
    public string SchemaId { get; init => field = ContractGuard.RequireExact(value, RequiredSchemaId, nameof(SchemaId)); } = ContractGuard.RequireExact(SchemaId, RequiredSchemaId, nameof(SchemaId));
    public IReadOnlyList<AxisCalibrationItemDto> AxisCalibrations { get; init => field = ContractGuard.Snapshot(value, nameof(AxisCalibrations)); } = ContractGuard.Snapshot(AxisCalibrations, nameof(AxisCalibrations));

    public bool Equals(MachineCalibrationLimitsDto? o) => o is not null && SchemaId == o.SchemaId && Revision == o.Revision
        && NoScaleComplianceMmPerTon == o.NoScaleComplianceMmPerTon && MaxCompensationCapMm == o.MaxCompensationCapMm
        && MaxMotorToScaleSlipMm == o.MaxMotorToScaleSlipMm && FastApproachSpeedMmS == o.FastApproachSpeedMmS
        && DefaultMuteOffsetMm == o.DefaultMuteOffsetMm && MaxWorkingSpeedMmS == o.MaxWorkingSpeedMmS
        && DecompressionDistanceMm == o.DecompressionDistanceMm && DecompressionSpeedMmS == o.DecompressionSpeedMmS
        && FastReturnSpeedMmS == o.FastReturnSpeedMmS && RamAccMmS2 == o.RamAccMmS2 && RamDecMmS2 == o.RamDecMmS2
        && EStopDecMmS2 == o.EStopDecMmS2 && SCurveJerkMs == o.SCurveJerkMs && DrivetrainEfficiency == o.DrivetrainEfficiency
        && MaxMachineTonnageTon == o.MaxMachineTonnageTon && MaxSingleScrewTonnageTon == o.MaxSingleScrewTonnageTon
        && HighLoadDwellThresholdPct == o.HighLoadDwellThresholdPct && MaxHighLoadDwellSec == o.MaxHighLoadDwellSec
        && CrowningGainMmPerTonPerM == o.CrowningGainMmPerTonPerM && InPositionWindowMm == o.InPositionWindowMm
        && MaxAllowedTiltMm == o.MaxAllowedTiltMm && DynamicSkewWarningMm == o.DynamicSkewWarningMm
        && CriticalSkewTripMm == o.CriticalSkewTripMm && AutoLubeWipeEveryStrokes == o.AutoLubeWipeEveryStrokes
        && ContractGuard.SeqEq(AxisCalibrations, o.AxisCalibrations);

    public override int GetHashCode() { var h = new HashCode(); h.Add(SchemaId); h.Add(Revision); h.Add(MaxWorkingSpeedMmS); ContractGuard.AddSeq(ref h, AxisCalibrations); return h.ToHashCode(); }
}

public sealed record DerivedAxisKinematicsDto(
    string AxisId, double TotalReductionRatio, double EffectiveLeadMmPerRev, double PulsesPerMm,
    int PlcRatioNumerator, int PlcRatioDenominator, double MaxSpeedAtMaxRpmMmS, double PeakPulseFreqAtApproachHz,
    double SingleScrewPeakTonnageTon, bool ExceedsSafePulseFreq);

public sealed record MachineSettingsDiffItemDto(string FieldPath, string BeforeValue, string AfterValue, ActivationImpactKind Impact);

public sealed record MachineSettingsPreviewDto(
    string SectionKind, long ExpectedRevision, ActivationImpactKind OverallImpact,
    IReadOnlyList<MachineSettingsDiffItemDto> Diffs, IReadOnlyList<DerivedAxisKinematicsDto> DerivedAxes)
{
    public IReadOnlyList<MachineSettingsDiffItemDto> Diffs { get; init => field = ContractGuard.Snapshot(value, nameof(Diffs)); } = ContractGuard.Snapshot(Diffs, nameof(Diffs));
    public IReadOnlyList<DerivedAxisKinematicsDto> DerivedAxes { get; init => field = ContractGuard.Snapshot(value, nameof(DerivedAxes)); } = ContractGuard.Snapshot(DerivedAxes, nameof(DerivedAxes));
}

public sealed record Smc606PlcConfigEnvelopeDto(
    long ConfigRevision, uint ExpectedCrc32, bool RehomeRequired,
    RamTopologyKind RamTopology, YFeedbackModeKind YFeedbackMode, bool CrowningEnabled,
    double CriticalSkewTripMm, IReadOnlyList<int> DintStagingRegisters)
{
    public IReadOnlyList<int> DintStagingRegisters { get; init => field = ContractGuard.Snapshot(value, nameof(DintStagingRegisters)); } = ContractGuard.Snapshot(DintStagingRegisters, nameof(DintStagingRegisters));
}

public sealed record Smc606PlcConfigReadbackDto(long ActiveConfigRevision, uint ActiveCrc32, bool IsHomed, string SyncState);

public sealed record MachineSettingsBundleDto(
    MachineDriveConfigDto StoredDrive, MachineCalibrationLimitsDto StoredCalib,
    IReadOnlyList<DerivedAxisKinematicsDto> DerivedAxes, string SyncStage, uint StoredCrc32, uint? PlcVerifiedCrc32, bool RehomeNeeded)
{
    public IReadOnlyList<DerivedAxisKinematicsDto> DerivedAxes { get; init => field = ContractGuard.Snapshot(value, nameof(DerivedAxes)); } = ContractGuard.Snapshot(DerivedAxes, nameof(DerivedAxes));
}
```

Update `Pressbrake.Contracts.csproj` `<Version>1.2.0</Version>`, `IpcProtocolV1.PackageSemVer = "1.2.0"`, and `ProtocolVersion.Current = new(1, 1)`.

- [ ] **Step 4: Run contract tests & pack `Pressbrake.Contracts.1.2.0.nupkg` into `.local-nuget/`**

Run:
```powershell
dotnet test repo-contracts/Pressbrake.Contracts.slnx -c Release --nologo
dotnet pack repo-contracts/src/Pressbrake.Contracts/Pressbrake.Contracts.csproj -c Release -o .local-nuget --nologo
```
Expected: All contract tests PASS (`0` errors, `0` warnings) and `.local-nuget/Pressbrake.Contracts.1.2.0.nupkg` created.

- [ ] **Step 5: Commit `repo-contracts`**

```powershell
git -C repo-contracts add -A
git -C repo-contracts commit -m "feat(contracts): add MachineSettingsDtos for SMC606-IEC B02 and bump v1.2.0"
```

---

### Task 2: Add `SMC606-IEC` `CRC32` Config Staging Simulator to `repo-hardware`

**Files:**
- Modify: `repo-hardware/src/Pressbrake.Transport.Fake/Pressbrake.Transport.Fake.csproj`
- Modify: `repo-hardware/tests/Pressbrake.Hardware.Tests/Pressbrake.Hardware.Tests.csproj`
- Create: `repo-hardware/src/Pressbrake.Transport.Fake/Smc606ConfigStagingSimulator.cs`
- Modify: `repo-hardware/src/Pressbrake.Transport.Fake/Smc606FakeTransport.cs`
- Test: `repo-hardware/tests/Pressbrake.Hardware.Tests/Smc606ConfigStagingTests.cs`

- [ ] **Step 1: Checkout `e6/machine-settings-fake-plc`, update `Pressbrake.Contracts` to `1.2.0`, and write failing tests**

Run:
```powershell
git -C repo-hardware checkout -b e6/machine-settings-fake-plc
```
Update `Pressbrake.Contracts` version to `1.2.0` in `repo-hardware` `.csproj` files and run `dotnet restore repo-hardware/Pressbrake.Hardware.slnx --force-evaluate --nologo`.

Create `repo-hardware/tests/Pressbrake.Hardware.Tests/Smc606ConfigStagingTests.cs`:
```csharp
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Pressbrake.Transport.Fake;
using Xunit;

namespace Pressbrake.Hardware.Tests;

public sealed class Smc606ConfigStagingTests
{
    [Fact]
    public async Task SyncMachineSettings_ValidCrc32WhenStopped_CommitsToRetainAndSurvivesReboot()
    {
        var transport = new Smc606FakeTransport();
        int[] regs = [6250, 1, 1000, 1500];
        uint crc = Smc606ConfigStagingSimulator.ComputeCrc32(regs);
        var env = new Smc606PlcConfigEnvelopeDto(2, crc, true, RamTopologyKind.DualScrewY1Y2, YFeedbackModeKind.WithLinearScale, true, 1.0, regs);
        var binding = new SessionBinding("PB-01", "Y1Y2", "ep-1", 1, "svc");

        var receipt = await transport.SendCommandAsync(new(1, "tok-cfg-1", binding, "SyncMachineSettings", JsonSerializer.Serialize(env, ContractJson.DefaultOptions)), CancellationToken.None);
        Assert.True(receipt.Accepted);

        transport.SimulateControllerReboot();
        var rb = transport.GetPlcConfigReadback();
        Assert.Equal(2, rb.ActiveConfigRevision);
        Assert.Equal(crc, rb.ActiveCrc32);
        Assert.False(rb.IsHomed);
    }

    [Fact]
    public async Task SyncMachineSettings_BadCrc32_RejectsWithoutMutatingActiveRetain()
    {
        var transport = new Smc606FakeTransport();
        var env = new Smc606PlcConfigEnvelopeDto(3, 0xDEADBEEFu, false, RamTopologyKind.SingleScrewY, YFeedbackModeKind.WithoutLinearScaleServoOaOb, false, 1.0, [100, 1]);
        var binding = new SessionBinding("PB-01", "Y", "ep-1", 1, "svc");

        var receipt = await transport.SendCommandAsync(new(1, "tok-cfg-bad", binding, "SyncMachineSettings", JsonSerializer.Serialize(env, ContractJson.DefaultOptions)), CancellationToken.None);
        Assert.False(receipt.Accepted);
        Assert.Equal("SMC606_CFG_CRC32_MISMATCH", receipt.RejectionCode);
    }
}
```

- [ ] **Step 2: Run hardware tests to verify failure**

Run: `dotnet test repo-hardware/Pressbrake.Hardware.slnx -c Release --nologo`
Expected: FAIL (`Smc606ConfigStagingSimulator` does not exist).

- [ ] **Step 3: Implement `Smc606ConfigStagingSimulator.cs` and hook into `Smc606FakeTransport.cs`**

Create `repo-hardware/src/Pressbrake.Transport.Fake/Smc606ConfigStagingSimulator.cs`:
```csharp
using System.Buffers.Binary;
using Pressbrake.Contracts.Dto;

namespace Pressbrake.Transport.Fake;

public sealed class Smc606ConfigStagingSimulator
{
    private long _activeRev = 1;
    private uint _activeCrc32;
    private bool _isHomed = true;
    private double _criticalSkewTripMm = 0.5;
    private int[] _retainDints = [];

    public double CriticalSkewTripMm => _criticalSkewTripMm;
    public bool IsHomed => _isHomed;

    public static uint ComputeCrc32(IReadOnlyList<int> registers)
    {
        uint crc = 0xFFFFFFFFu;
        Span<byte> buf = stackalloc byte[4];
        for (int i = 0; i < registers.Count; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(buf, registers[i]);
            for (int b = 0; b < 4; b++)
            {
                crc ^= buf[b];
                for (int k = 0; k < 8; k++)
                    crc = (crc & 1u) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }
        return ~crc;
    }

    public string? TryApplyStaging(Smc606PlcConfigEnvelopeDto env, bool stoppedEvidence)
    {
        if (!stoppedEvidence) return "SMC606_AXIS_MOVING";
        if (env.DintStagingRegisters.Count == 0 || env.DintStagingRegisters.Count > 160) return "SMC606_CFG_LEN_INVALID";
        uint actual = ComputeCrc32(env.DintStagingRegisters);
        if (actual != env.ExpectedCrc32) return "SMC606_CFG_CRC32_MISMATCH";

        _retainDints = [.. env.DintStagingRegisters];
        _activeRev = env.ConfigRevision;
        _activeCrc32 = actual;
        _criticalSkewTripMm = env.CriticalSkewTripMm;
        if (env.RehomeRequired) _isHomed = false;
        return null;
    }

    public void MarkHomed() => _isHomed = true;

    public Smc606PlcConfigReadbackDto Readback()
        => new(_activeRev, _activeCrc32, _isHomed, _activeCrc32 == 0 ? "DEFAULT_BOOT" : "RETAIN_VERIFIED");
}
```

In `Smc606FakeTransport.cs`, instantiate `private readonly Smc606ConfigStagingSimulator _cfgSim = new();`, expose `public Smc606PlcConfigReadbackDto GetPlcConfigReadback() { lock (_gate) return _cfgSim.Readback(); }`, use `_cfgSim.CriticalSkewTripMm` when `> 0` in `CheckDualYSkew()`, and handle `"SyncMachineSettings"` inside `SendCommandAsync` (updating `_mapped[1]` when `RamTopology` toggles between `SingleScrewY` and `DualScrewY1Y2`).

- [ ] **Step 4: Run hardware tests**

Run: `dotnet test repo-hardware/Pressbrake.Hardware.slnx -c Release --nologo`
Expected: `12/12` PASS (`0` warnings).

- [ ] **Step 5: Commit `repo-hardware`**

```powershell
git -C repo-hardware add -A
git -C repo-hardware commit -m "feat(hardware): simulate SMC606-IEC 32-bit CRC32 config staging and Retain readback"
```

---

### Task 3: Implement Exact GCD Kinematics, Deflection & Crowning Math in `Pressbrake.Calculation`

**Files:**
- Modify: `repo-core` `.csproj` files referencing `Pressbrake.Contracts` (`1.1.0` -> `1.2.0`)
- Create: `repo-core/src/Pressbrake.Calculation/MachineKinematicsCalculator.cs`
- Test: `repo-core/tests/Pressbrake.Calculation.Tests/MachineKinematicsCalculatorTests.cs`

- [ ] **Step 1: Checkout `e6/machine-settings-core`, update `Pressbrake.Contracts` to `1.2.0`, and write failing math tests**

Run:
```powershell
git -C repo-core checkout -b e6/machine-settings-core
```
Update `Pressbrake.Contracts` to `1.2.0` across `repo-core` `.csproj` files and run `dotnet restore repo-core/Pressbrake.Core.slnx --force-evaluate --nologo`.

Create `repo-core/tests/Pressbrake.Calculation.Tests/MachineKinematicsCalculatorTests.cs`:
```csharp
using Pressbrake.Calculation;
using Pressbrake.Contracts.Dto;
using Xunit;

namespace Pressbrake.Calculation.Tests;

public sealed class MachineKinematicsCalculatorTests
{
    [Fact]
    public void ComputeAxisKinematics_OddGear7AndPulley24To38_ProducesExactReducedDintRatio()
    {
        var ax = new AxisDrivetrainConfigDto(
            "Y1", true, AxisChannelKind.Db25Axis0, PulseOutputModeKind.PulseDirMode0,
            MotorPulsesPerRev: 10000, GearboxNum: 7, GearboxDenom: 1,
            PulleyTeethMotor: 24, PulleyTeethScrew: 38, ScrewLeadUm: 16000,
            InvertPulseDir: false, InvertEncoderDir: false, HomingMethodKind.OrgAndEzLatch, 0x0F);

        var d = MachineKinematicsCalculator.ComputeAxis(ax, servoMaxRpm: 3000, ratedTorqueNm: 19.1, peakPct: 250, eff: 0.85, approachMmS: 100.0);

        // Pulses/mm = (1000 * 10000 * 7 * 38) / (16000 * 1 * 24) = 2660000000 / 384000 = 665000 / 96 = 83125 / 12
        Assert.Equal(83125, d.PlcRatioNumerator);
        Assert.Equal(12, d.PlcRatioDenominator);
        Assert.False(d.ExceedsSafePulseFreq);
        Assert.True(d.SingleScrewPeakTonnageTon > 18.0);
    }

    [Fact]
    public void ComputeNoScaleDeflectionMm_CapsAtMaxCompensationAndReturnsZeroWithScale()
    {
        Assert.Equal(0.0, MachineKinematicsCalculator.ComputeNoScaleDeflectionMm(200.0, YFeedbackModeKind.WithLinearScale, 0.015, 2.0));
        double comp20t = MachineKinematicsCalculator.ComputeNoScaleDeflectionMm(20.0 * 9.80665, YFeedbackModeKind.WithoutLinearScaleServoOaOb, 0.015, 2.0);
        Assert.Equal(0.30, comp20t, 4);
        double capped = MachineKinematicsCalculator.ComputeNoScaleDeflectionMm(500.0 * 9.80665, YFeedbackModeKind.WithoutLinearScaleServoOaOb, 0.015, 2.0);
        Assert.Equal(2.0, capped, 6);
    }
}
```

- [ ] **Step 2: Run calculation tests to verify failure**

Run: `dotnet test repo-core/tests/Pressbrake.Calculation.Tests/Pressbrake.Calculation.Tests.csproj -c Release --nologo`
Expected: FAIL (`MachineKinematicsCalculator` not found).

- [ ] **Step 3: Implement `MachineKinematicsCalculator.cs`**

Create `repo-core/src/Pressbrake.Calculation/MachineKinematicsCalculator.cs`:
```csharp
using System.Numerics;
using Pressbrake.Contracts.Dto;

namespace Pressbrake.Calculation;

public static class MachineKinematicsCalculator
{
    public const double MaxSafePulseFrequencyHz = 1_800_000.0;
    public const int MaxPlcDintRatioTerm = 2_000_000_000;
    private const double GravityKnPerTon = 9.80665;

    public static DerivedAxisKinematicsDto ComputeAxis(
        AxisDrivetrainConfigDto ax, int servoMaxRpm, double ratedTorqueNm, int peakPct, double eff, double approachMmS)
    {
        double iTotal = ((double)ax.GearboxNum / ax.GearboxDenom) * ((double)ax.PulleyTeethScrew / ax.PulleyTeethMotor);
        double effLeadMm = (ax.ScrewLeadUm / 1000.0) / iTotal;

        Int128 rawNum = (Int128)1000 * ax.MotorPulsesPerRev * ax.GearboxNum * ax.PulleyTeethScrew;
        Int128 rawDen = (Int128)ax.ScrewLeadUm * ax.GearboxDenom * ax.PulleyTeethMotor;
        Int128 g = Gcd(rawNum, rawDen);
        Int128 n = rawNum / g;
        Int128 d = rawDen / g;

        var (plcNum, plcDen) = BoundToDint(n, d);
        double pulsesPerMm = (double)n / (double)d;
        double maxSpeedMmS = (servoMaxRpm / 60.0) * effLeadMm;
        double freqHz = approachMmS * pulsesPerMm;
        double peakTorqueNm = ratedTorqueNm * (peakPct / 100.0);
        double peakForceN = (2.0 * Math.PI * peakTorqueNm * iTotal * eff) / (ax.ScrewLeadUm * 1e-6);
        double peakTon = (peakForceN / 1000.0) / GravityKnPerTon;

        return new DerivedAxisKinematicsDto(
            ax.AxisId, iTotal, effLeadMm, pulsesPerMm, plcNum, plcDen,
            maxSpeedMmS, freqHz, peakTon, freqHz > MaxSafePulseFrequencyHz);
    }

    public static double ComputeNoScaleDeflectionMm(
        double predictedForceKn, YFeedbackModeKind feedbackMode, double complianceMmPerTon, double maxCapMm)
    {
        if (feedbackMode == YFeedbackModeKind.WithLinearScale || predictedForceKn <= 0.0 || complianceMmPerTon <= 0.0)
            return 0.0;
        double tons = predictedForceKn / GravityKnPerTon;
        return Math.Min(maxCapMm, tons * complianceMmPerTon);
    }

    public static double? ComputeCrowningTargetMm(
        double predictedForceKn, double bendLengthMm, bool crowningEnabled, double gainMmPerTonPerM)
    {
        if (!crowningEnabled || bendLengthMm <= 0.0 || predictedForceKn <= 0.0) return null;
        double tonPerM = (predictedForceKn / GravityKnPerTon) / (bendLengthMm / 1000.0);
        return Math.Round(tonPerM * gainMmPerTonPerM, 4);
    }

    public static uint ComputeStagingCrc32(IReadOnlyList<int> registers)
    {
        uint crc = 0xFFFFFFFFu;
        for (int i = 0; i < registers.Count; i++)
        {
            uint v = (uint)registers[i];
            for (int b = 0; b < 4; b++)
            {
                crc ^= (v >> (b * 8)) & 0xFFu;
                for (int k = 0; k < 8; k++)
                    crc = (crc & 1u) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }
        return ~crc;
    }

    private static Int128 Gcd(Int128 a, Int128 b)
    {
        a = Int128.Abs(a); b = Int128.Abs(b);
        while (b != 0) { Int128 t = b; b = a % b; a = t; }
        return a == 0 ? 1 : a;
    }

    private static (int Num, int Den) BoundToDint(Int128 n, Int128 d)
    {
        if (n <= MaxPlcDintRatioTerm && d <= MaxPlcDintRatioTerm) return ((int)n, (int)d);
        Int128 a = n, b = d, p0 = 0, q0 = 1, p1 = 1, q1 = 0;
        while (b != 0)
        {
            Int128 q = a / b, r = a % b;
            Int128 p2 = q * p1 + p0, q2 = q * q1 + q0;
            if (p2 > MaxPlcDintRatioTerm || q2 > MaxPlcDintRatioTerm) break;
            p0 = p1; q0 = q1; p1 = p2; q1 = q2; a = b; b = r;
        }
        return ((int)Math.Clamp((long)p1, 1, MaxPlcDintRatioTerm), (int)Math.Clamp((long)q1, 1, MaxPlcDintRatioTerm));
    }
}
```

- [ ] **Step 4: Run calculation tests**

Run: `dotnet test repo-core/tests/Pressbrake.Calculation.Tests/Pressbrake.Calculation.Tests.csproj -c Release --nologo`
Expected: PASS (`0` warnings).

- [ ] **Step 5: Commit Task 3 in `repo-core`**

```powershell
git -C repo-core add -A
git -C repo-core commit -m "feat(calculation): add exact Int128 GCD drivetrain kinematics, No-Scale deflection, and crowning math"
```

---

### Task 4: Implement `MachineSettingsService`, Safety Validators & IPC Dispatch in `Pressbrake.Application`

**Files:**
- Create: `repo-core/src/Pressbrake.Application/MachineSettingsDefaults.cs`
- Create: `repo-core/src/Pressbrake.Application/MachineSettingsService.cs`
- Modify: `repo-core/src/Pressbrake.Application/CoreApplicationService.cs`
- Test: `repo-core/tests/Pressbrake.Application.Tests/MachineSettingsServiceTests.cs`

- [ ] **Step 1: Write failing application service tests (`ISO 12622`, `1.8 MHz`, `Channel Clash`, `2-Phase Commit + CRC32`)**

Create `repo-core/tests/Pressbrake.Application.Tests/MachineSettingsServiceTests.cs`:
```csharp
using Pressbrake.Application;
using Pressbrake.Contracts.Dto;
using Pressbrake.Storage.Sqlite;
using Pressbrake.Transport.Fake;
using Xunit;

namespace Pressbrake.Application.Tests;

public sealed class MachineSettingsServiceTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"pb-ms-{Guid.NewGuid():N}.db");
    private readonly SqliteDatabaseManager _mgr;
    private readonly SqliteAtomicStore _store;

    public MachineSettingsServiceTests()
    {
        _mgr = SqliteDatabaseManager.OpenOrCreate(_dbPath);
        _store = new SqliteAtomicStore(_mgr);
    }

    [Fact]
    public void PreviewCalib_WorkingSpeedAbove10WithoutAopd_RejectsIso12622Gate()
    {
        var svc = new MachineSettingsService(_store);
        var badCalib = svc.GetBundle().StoredCalib with { MaxWorkingSpeedMmS = 14.0 };

        var res = svc.PreviewCalibration(UserRole.Service, isStopped: true, hasPending: false, expectedRev: 1, badCalib);
        Assert.False(res.Succeeded);
        Assert.Equal("ISO12622_WORKING_SPEED_EXCEEDS_10MMS_WITHOUT_AOPD", res.ErrorCode);
    }

    [Fact]
    public async Task ApplyDrive_SingleScrewSwitch_CommitsSqliteSyncsPlcCrc32AndMarksRehomeNeeded()
    {
        var transport = new Smc606FakeTransport();
        var svc = new MachineSettingsService(_store);
        var baseDrive = svc.GetBundle().StoredDrive;
        var nextAxes = baseDrive.Axes.Select(a =>
            a.AxisId == "Y2" ? a with { Enabled = false, Channel = AxisChannelKind.Unassigned } :
            a.AxisId == "CROWN" ? a with { Enabled = true, Channel = AxisChannelKind.Db25Axis5 } : a).ToList();
        var cand = baseDrive with { RamTopology = RamTopologyKind.SingleScrewY, Axes = nextAxes };

        var pv = svc.PreviewDrive(UserRole.Service, true, false, baseDrive.Revision, cand);
        Assert.True(pv.Succeeded);
        Assert.Equal(ActivationImpactKind.RehomeRequired, pv.Value!.OverallImpact);

        var ap = await svc.ApplyDriveAsync(UserRole.Service, true, false, baseDrive.Revision, cand, transport, "2026-11-24T12:00:00Z", CancellationToken.None);
        Assert.True(ap.Succeeded);
        Assert.True(ap.Value!.RehomeNeeded);
        Assert.Equal(ap.Value.StoredCrc32, ap.Value.PlcVerifiedCrc32);
    }

    public void Dispose() { _mgr.Dispose(); if (File.Exists(_dbPath)) File.Delete(_dbPath); }
}
```

- [ ] **Step 2: Run application tests to verify failure**

Run: `dotnet test repo-core/tests/Pressbrake.Application.Tests/Pressbrake.Application.Tests.csproj -c Release --nologo`
Expected: FAIL (`MachineSettingsService` not found).

- [ ] **Step 3: Implement `MachineSettingsDefaults.cs`, `MachineSettingsService.cs`, and wire IPC actions**

Create `repo-core/src/Pressbrake.Application/MachineSettingsDefaults.cs` (factory defaults for `Y1, Y2, X, R, Z1, Z2, CROWN` + pure `Validate(MachineDriveConfigDto, MachineCalibrationLimitsDto)` checking:
- `BendingLengthMm` in `[300..6000]`, `MaxStrokeMm < MaxDaylightMm`;
- Unique `Channel` across enabled axes (`DUPLICATE_AXIS_CHANNEL`);
- `!drive.AopdLaserGuardInstalled && calib.MaxWorkingSpeedMmS > 10.0` -> `"ISO12622_WORKING_SPEED_EXCEEDS_10MMS_WITHOUT_AOPD"`;
- Any enabled axis `ExceedsSafePulseFreq` -> `"SMC606_PULSE_FREQ_EXCEEDS_1_8MHZ"`;
- `calib.CriticalSkewTripMm <= calib.DynamicSkewWarningMm` -> `"INVALID_SKEW_THRESHOLDS"`;
- `calib.SCurveJerkMs <= 0` -> `"INVALID_SCURVE_JERK"`).

Create `repo-core/src/Pressbrake.Application/MachineSettingsService.cs` persisting `MACHINE_DRIVE_CFG` and `MACHINE_CALIB_CFG` via `AppCasHelper.CommitStandalone`, building deterministic 32-bit staging `DINT` registers (`[plcNum_0, plcDen_0, ..., maxWorkUmS, decompUm, skewTripUm]`), computing `MachineKinematicsCalculator.ComputeStagingCrc32`, dispatching `"SyncMachineSettings"` over `ITransport`, and updating `PlcVerifiedCrc32` + `RehomeNeeded`.

In `CoreApplicationService.cs`, add IPC handlers for `"MachineSettingsGet"`, `"MachineSettingsPreviewDrive"`, `"MachineSettingsPreviewCalib"`, `"MachineSettingsApplyDrive"`, and `"MachineSettingsApplyCalib"` (updating `MachineProfile` `SingleY` <-> `DualY1Y2` and clearing `MachineReady` when `RehomeNeeded` is true), while leaving `"ParametersWriteReal"` / `"ParametersPreviewDemo"` / `"ParametersApplyDemo"` untouched for `C45` contract tests.

- [ ] **Step 4: Run all `repo-core` tests**

Run: `dotnet test repo-core/Pressbrake.Core.slnx -c Release --nologo`
Expected: All `repo-core` test suites PASS (`70+` tests, `0` warnings).

- [ ] **Step 5: Commit Task 4 in `repo-core`**

```powershell
git -C repo-core add -A
git -C repo-core commit -m "feat(application): implement MachineSettingsService 2-phase CAS, ISO 12622 gates, and PLC CRC32 sync"
```

---

### Task 5: Build Modular `1280×800` `Machine Settings` Strangler UI in `repo-hmi`

**Files:**
- Modify: `repo-hmi` `.csproj` files referencing `Pressbrake.Contracts` (`1.1.0` -> `1.2.0`)
- Create: `repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineSettingsWorkspaceViewModel.cs`
- Create: `repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineDriveTabsView.cs`
- Create: `repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineCalibTabsView.cs`
- Create: `repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineSettingsInventoryAndSidebarView.cs`
- Modify: `repo-hmi/src/Pressbrake.Hmi.Avalonia/Pages/ParametersQuitViewModel.cs`
- Modify: `repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Service/ParametersQuitSurfaceView.cs`
- Test: `repo-hmi/tests/Pressbrake.Hmi.Tests/MachineSettingsHmiTests.cs`

- [ ] **Step 1: Checkout `e6/machine-settings-hmi`, update `Pressbrake.Contracts` to `1.2.0`, and write failing HMI tests**

Run:
```powershell
git -C repo-hmi checkout -b e6/machine-settings-hmi
```
Update `Pressbrake.Contracts` to `1.2.0` in `repo-hmi` `.csproj` files and run `dotnet restore repo-hmi/Pressbrake.Hmi.slnx --force-evaluate --nologo`.

Create `repo-hmi/tests/Pressbrake.Hmi.Tests/MachineSettingsHmiTests.cs` testing:
1. Opening `Parameters` as `Service` displays the unlocked `Controller / Drive` (`Ms_OpenDriveBtn`) and `Calibration / Limits` (`Ms_OpenCalibBtn`) buttons alongside `DEMO_EDITOR/1` (`Ms_OpenDemoBtn`).
2. Switching `RamTopology` to `SingleScrewY` assigns `CROWN` to `Db25Axis5` and updates the auto-derived kinematics card (`6250 / 1`).
3. Switching `YFeedbackMode` between `WithLinearScale` and `WithoutLinearScaleServoOaOb` toggles visibility between `Ms_Calib_BeltSlipBox` and `Ms_Calib_ComplianceBox`.
4. Previewing and applying a change executes the 2-phase IPC flow (`MachineSettingsPreview*` -> `MachineSettingsApply*`) and blocks `Back` with dirty-guard if unsaved.
5. Existing `55/55` `Pressbrake.Hmi.Tests` (including `VisualWave2ParityAssertions` for `PARAMETERS-QUIT`) continue to pass 100%!

- [ ] **Step 2: Run HMI tests to verify failure**

Run: `dotnet test repo-hmi/Pressbrake.Hmi.slnx -c Release --nologo`
Expected: FAIL (`MachineSettingsWorkspaceViewModel` not found).

- [ ] **Step 3: Implement the 4 focused `Features/MachineSettings/*` files and wire into `ParametersQuitSurfaceView`**

Implement each file (`<= 220` lines per file, adhering strictly to `IndustrialPalette` `#4D99A9` / `#DCE9EF` / `#C6DCE2` matching `PARAMETERS-MACHINE-SETTINGS-B02.html`):
- Default view of `ParametersQuitSurfaceView` in `PARAMETERS` mode keeps exact `C45` layout compatibility when `MachineSettingsSubMode == "C45_DEFAULT"` (so `VisualWave2ParityAssertions` pixel zones match `100%`), while exposing clear action buttons on `_lockedRealPanel` (`Ms_OpenDriveBtn` = `"Controller / Drive"`, `Ms_OpenCalibBtn` = `"Calibration / Limits"`) that switch into the full `1280×800` 4-subtab `MachineDriveTabsView` / `MachineCalibTabsView` + `320px` auto-derived check sidebar!
- Register `"PARAMETERS_MACHINE"` in `ParametersQuitViewModel.BuildDirtyOwners()` whenever `MachineSettings.IsDirty` is true so `Quit` (`QT03`/`QT04`) safely guards unsaved `Machine Settings` drafts too!

- [ ] **Step 4: Run all HMI tests**

Run: `dotnet test repo-hmi/Pressbrake.Hmi.slnx -c Release --nologo`
Expected: All HMI tests PASS (`59+` tests, including `56/56` `VI/EN` visual baseline assertions, `0` warnings).

- [ ] **Step 5: Commit `repo-hmi`**

```powershell
git -C repo-hmi add -A
git -C repo-hmi commit -m "feat(hmi): add 1280x800 Machine Settings 8-subtab UI for SMC606-IEC Controller/Drive & Calibration/Limits"
```

---

### Task 6: Cross-Repo End-to-End Verification, Modularity Gate & Dual-OS Publish Check

**Files:**
- Modify: `CURRENT_STATE.md` & `DEBT.md` (record Phase 2 completion evidence on `e6/smc606-iec-reference`)

- [ ] **Step 1: Run full test suite across all 4 code repos + modularity & governance verifiers**

Run in PowerShell:
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
dotnet test repo-contracts/Pressbrake.Contracts.slnx -c Release --nologo
dotnet test repo-hardware/Pressbrake.Hardware.slnx -c Release --nologo
dotnet test repo-core/Pressbrake.Core.slnx -c Release --nologo
dotnet test repo-hmi/Pressbrake.Hmi.slnx -c Release --nologo
& $py -B docs\tools\verify_approvals.py | Select-String '"status"'
& $py -B scripts\lock_rules.py --verify
```
Expected: `100%` xUnit suites PASS (`0` failures, `0` warnings), `verify_approvals.py = PASS` (`29/29`), `lock_rules.py --verify = 13/13 PASS`.

- [ ] **Step 2: Run `inspire-debug` modularity check on all newly created `.cs` files**

Run `audit_modularity.py` against `repo-contracts`, `repo-hardware`, `repo-core/src/Pressbrake.Calculation/MachineKinematicsCalculator.cs`, `repo-core/src/Pressbrake.Application/MachineSettings*.cs`, and `repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/`.
Expected: `0` failures, `0` warnings.

- [ ] **Step 3: Verify cross-platform `win-x64` & `linux-x64` self-contained build & `--self-check`**

Publish `Pressbrake.Core` and `Pressbrake.Hmi.Avalonia` for both `win-x64` and `linux-x64`, restore clean lockfiles (`dotnet restore ... --force-evaluate`), and run `Pressbrake.Hmi.Avalonia.exe --self-check`.
Expected: `PRESSBRAKE_HMI_SELF_CHECK=OK` and `dirty=0` across all 5 Git repositories.

- [ ] **Step 4: Update `CURRENT_STATE.md` & `DEBT.md` and commit `pressbrake-docs`**

```powershell
git add CURRENT_STATE.md DEBT.md
git commit -m "docs(e6): record Phase 2 offline implementation of SMC606-IEC Machine Settings"
```
