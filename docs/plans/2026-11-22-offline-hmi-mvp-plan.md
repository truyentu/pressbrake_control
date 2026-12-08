# Pressbrake Offline HMI MVP Implementation Plan (`B0 → B3`)

> **For agentic workers:** Follow the **Antigravity V4 Outcome Batch Autonomy** workflow defined in [2026-11-22-offline-hmi-mvp-design.md](../superpowers/specs/2026-11-22-offline-hmi-mvp-design.md) (`v2.1`) and [execution-roadmap.md](../roadmap/execution-roadmap.md). Execute **only** inside an explicitly approved Batch Grant (`docs/plans/BATCH-<ID>-grant.json`). Steps use checkbox (`- [ ]`) syntax for tracking. For `R2`/`R3` units, run `scripts/gate_local.ps1 --strict` and independent read-only review (`brand-spec-reviewer` + `brand-code-reviewer`) before local commit.

**Goal:** Build and verify the complete Offline HMI Product MVP (`Nhánh 1`, `--transport=fake`) for the electric servo press brake across 5 IP-isolated Git repositories (`pressbrake-docs`, `repo-contracts`, `repo-core`, `repo-hmi`, `repo-hardware`) covering all 28 approved UI/Service baselines, Level-1 2D/3D simulation, Air-Bending Force Advisory, SQLite atomic CAS + Data Flywheel, and Ubuntu 24/7 readiness.

**Architecture:** Two-process supervisory architecture (`Pressbrake.Core` systemd daemon in Owner-Only `repo-core` + `Pressbrake.Hmi.Avalonia` native Kiosk UI in Outsource-Safe `repo-hmi`) communicating strictly through SemVer-pinned `Pressbrake.Contracts` Local IPC (`UDS`/`NamedPipe`), with `Pressbrake.Transport.Fake` isolated in Outsource-Safe `repo-hardware`, and zero modification to the immutable `docs/approved/` (`5,675` files, `C46`).

**Tech Stack:** `.NET 10 LTS` (`C#`, `Nullable=enable`, `TreatWarningsAsErrors=true`, `Deterministic=true`), `Avalonia UI` (MIT), `SkiaSharp` (MIT), `Silk.NET.OpenGL` (MIT), `Microsoft.Data.Sqlite` (MIT), `xUnit` (Apache-2.0), `Git`, `Python 3` (governance/approval scripts), target deployment `Ubuntu 24.04 LTS x86_64` (dev on Windows `win-x64`).

---

## Master Batch Map (`B0 → B3`)

| Batch | Outcome | Scope Summary | Detailed Execution Source |
|---|---|---|---|
| **`Batch B0`** | `E0` | Toolchain (`Git` + `.NET 10 SDK`), 5 independent Git repos, Governance V4 (`DEBT.md`, `CURRENT_STATE.md`, `ADR-001..005`, `lock_rules.py`, `gate_local`), `repo-contracts v1.0.0` NuGet + standalone skeletons | **Tasks 1–4 below** + [BATCH-B0-grant.md](BATCH-B0-grant.md) |
| **`Batch B1`** | `E1` | `repo-hardware` `FakeTransport (SMC606)` + `repo-core` (`Domain`, `Calculation`, `Simulation.Geometry`, `Storage.Sqlite` + Flywheel, `Application` + `Core` IPC + `0 path leaks`) | Dedicated Grant `BATCH-B1-grant.md` & unit plans `B1-U1..U6` (opened after `E0` Exit Gate PASS) |
| **`Batch B2`** | `E2` | `repo-hmi` (`IpcMockServer`, IPC Client, Shell `1280×800` VI/EN, Custom Keypad, `13` operational baselines `PB01..PB10/PB12`, `Skia 2D + OpenGL 3D` on-demand renderer + end-to-end integration) | Dedicated Grant `BATCH-B2-grant.md` & unit plans `B2-U1..U6` (opened after `E1` Exit Gate PASS) |
| **`Batch B3`** | `E3` | `repo-core` (`FileTransfer` Local/USB/SMB, pure C# `DXF`, `Auth` 3-role + First-Boot PIN, `PARAMETERS-QUIT`) + `repo-hmi` (`15` remaining baselines) + `110` offline acceptance cases + Ubuntu 48–72h Soak Test | Dedicated Grant `BATCH-B3-grant.md` & unit plans `B3-U1..U6` (opened after `E2` Exit Gate PASS) |

---

## Batch B0 — Detailed Executable Tasks (`B0-U1` → `B0-U4`)

> **Prerequisite Gate:** User must explicitly approve [BATCH-B0-grant.md](BATCH-B0-grant.md) (including permission to install `Git` and `.NET 10 SDK` via `winget`) before executing Step 1.

---

### Task 1 (`B0-U1`): Install Toolchain (`Git` + `.NET 10 SDK`), Initialize 5 Independent Git Repos & Update `PROJECT_LOCATION.md`

**Risk:** `R3` (workspace & repository initialization) · **Repo:** `pressbrake-docs` + 4 sibling repo roots

**Files:**
- Create: `.gitignore` (root `pressbrake-docs` — excludes `repo-contracts/`, `repo-core/`, `repo-hmi/`, `repo-hardware/`, `.local-nuget/`, `debug_output/`)
- Create: `repo-contracts/.gitignore`, `repo-core/.gitignore`, `repo-hmi/.gitignore`, `repo-hardware/.gitignore`
- Modify: `docs/PROJECT_LOCATION.md` (append canonical relocation note for `C:\Users\Kamira Industries\Documents\pressbrake` without deleting historical `E:` audit paragraphs)

- [ ] **Step 1: Verify `verify_approvals.py` baseline BEFORE any workspace change**

Run (PowerShell):
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B docs/tools/verify_approvals.py
```
Expected: `"status": "PASS"`, `"screens": 29`, `"errors": []`.

- [ ] **Step 2: Install `Git` and `.NET 10 SDK` via `winget` (user-authorized by Batch B0 Grant)**

Run (PowerShell):
```powershell
winget install --id Git.Git -e --source winget --accept-package-agreements --accept-source-agreements
winget install --id Microsoft.DotNet.SDK.10 -e --source winget --accept-package-agreements --accept-source-agreements
```
Verify installed executables (refreshing PATH in session):
```powershell
$env:Path = [System.Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [System.Environment]::GetEnvironmentVariable("Path","User")
git --version
dotnet --info
dotnet --list-sdks
```
Expected: `git version 2.x` and `.NET SDK 10.0.x` printed cleanly. Record the exact `10.0.x` version string for `global.json`.

- [ ] **Step 3: Write root `.gitignore` and initialize the 5 independent Git repositories**

Create `C:\Users\Kamira Industries\Documents\pressbrake\.gitignore`:
```gitignore
# Independent sibling Git repositories (each has its own .git and ACL)
/repo-contracts/
/repo-core/
/repo-hmi/
/repo-hardware/

# Local NuGet feed & ephemeral debug/build outputs
/.local-nuget/
/debug_output/
__pycache__/
*.pyc
```

Create identical `.NET` `.gitignore` in each of `repo-contracts/`, `repo-core/`, `repo-hmi/`, `repo-hardware/`:
```gitignore
bin/
obj/
.vs/
*.user
*.suo
TestResults/
artifacts/
*.nupkg
```

Initialize 5 independent Git repos on branch `main`:
```powershell
git init -b main
foreach ($r in @("repo-contracts", "repo-core", "repo-hmi", "repo-hardware")) {
    New-Item -ItemType Directory -Force -Path $r | Out-Null
    git -C $r init -b main
}
```
Verify isolation:
```powershell
foreach ($r in @(".", "repo-contracts", "repo-core", "repo-hmi", "repo-hardware")) {
    Write-Output ($r + " -> " + (git -C $r rev-parse --show-toplevel))
}
```
Expected: 5 distinct repository roots; `git status` at root does NOT list any files inside `repo-*`.

- [ ] **Step 4: Append current machine canonical location section to `docs/PROJECT_LOCATION.md`**

Append cleanly to the end of `docs/PROJECT_LOCATION.md` (preserving all lines 1–38 verbatim):
```markdown

## Cập nhật máy phát triển & Kiến trúc 5 Repo — 22/11/2026
Trên máy phát triển hiện tại chỉ tồn tại ổ `C:\`; thư mục gốc canonical là `C:\Users\Kamira Industries\Documents\pressbrake` (đóng vai trò `pressbrake-docs` giữ nguyên toàn bộ `docs/approved/` gồm 5.675 file bất biến). Bốn kho mã nguồn độc lập đặt bên trong cùng workspace nhưng tách `.git` và được `.gitignore` loại trừ khỏi `pressbrake-docs`: `repo-contracts/`, `repo-core/`, `repo-hmi/`, `repo-hardware/`. Chi tiết tại [module-layout.md](structure/module-layout.md).
```

- [ ] **Step 5: Verify `verify_approvals.py` PASS and make initial baseline commits on isolated setup branch**

Run:
```powershell
& $py -B docs/tools/verify_approvals.py
```
Expected: `"status": "PASS"`, `"screens": 29`.
Create branch `b0/u1-repo-init` in `pressbrake-docs` (after establishing baseline commit on `main` only for the existing tracked docs or directly initializing clean base commit per Grant) and record checkpoint `docs/plans/B0-U1-checkpoint.md`.

---

### Task 2 (`B0-U2`): Establish Antigravity V4 Governance (`DEBT.md`, `CURRENT_STATE.md`, `ADR-001..005`, `lock_rules.py`, `gate_local.ps1/.sh`) & Seal Checksums

**Risk:** `R3` (governance & sealing) · **Repo:** `pressbrake-docs`

**Files:**
- Create: `DEBT.md`
- Create: `CURRENT_STATE.md`
- Create: `docs/decisions/ADR-001-five-repo-ip-split.md`
- Create: `docs/decisions/ADR-002-ubuntu-avalonia-two-process.md`
- Create: `docs/decisions/ADR-003-local-ipc-lease-and-versioning.md`
- Create: `docs/decisions/ADR-004-smc606-modbus-basic-boundary.md`
- Create: `docs/decisions/ADR-005-sqlite-cas-and-data-flywheel.md`
- Create: `scripts/lock_rules.py`
- Create: `scripts/gate_local.ps1`
- Create: `scripts/gate_local.sh`
- Create (via `lock_rules.py`): `.audit/protected_checksums.sha256`

- [ ] **Step 1: Write `DEBT.md` and `CURRENT_STATE.md`**

`DEBT.md` starts with clean table header (`ID | Task phát hiện | Repo / file | Vấn đề và ảnh hưởng | Hướng xử lý | Ưu tiên | Trạng thái / owner`) and logs known open items inherited honestly from `C46` (`PB-DEBT-01`: `GAP23` physical calibration dataset pending Phase 2; `PB-DEBT-02`: `SMC606 v1.3` bench verification & `Y1–Y2` sync pending Phase 3; `PB-DEBT-03`: Ubuntu real-panel 48–72h soak test pending `E3`).

`CURRENT_STATE.md` records evidence-only progress: `PHASE-0` DONE (`C46`, `29/29` active baselines), `E0/B0` IN_PROGRESS, `E1..E3` PLANNED, `implementation_started=false`, `hardware_authorized=false`, exact repo `HEAD` hashes table for all 5 repos.

- [ ] **Step 2: Write immutable Accepted ADRs (`ADR-001..005`)**

Each ADR has standard header (`Trạng thái: Accepted`, `Date: 2026-11-22`, `Deciders: Chủ dự án`, `Supersedes: —`, `Superseded by: —`, `Context`, `Decision`, `Consequences`) capturing the exact locked decisions from [2026-11-22-offline-hmi-mvp-design.md](../superpowers/specs/2026-11-22-offline-hmi-mvp-design.md):
- `ADR-001`: 5-Repo Split & IP Protection (`repo-contracts`, `repo-core` Owner-Only, `repo-hmi` Outsource-Safe, `repo-hardware` Outsource-Safe, `pressbrake-docs`).
- `ADR-002`: Ubuntu 24.04 LTS x86_64 IPC + `.NET 10 LTS` + `Avalonia UI` (`Skia 2D` + `OpenGL 3D` on-demand, `128 MB` GPU cap, 2D fallback) + 2-process isolation (`systemd` `Core` vs `HMI`).
- `ADR-003`: Local IPC (`UDS`/`NamedPipe`, 0 TCP) + `SemVer` fail-closed Version Negotiation + Single Active HMI Lease + Reconnect Handshake + `1s/3s` Heartbeat.
- `ADR-004`: 3-Tier Safety (`ISO 12622` / `ISO 13849-1` PL d/e hardwired safety independent of IPC/SMC606) + `SMC606 v1.3` Dual-LAN (`LAN 1` isolated Ethernet Modbus TCP + Multi-task BASIC; `LAN 2` SMB OS mount).
- `ADR-005`: SQLite `WAL/FULL` Single-Transaction `BEGIN IMMEDIATE` CAS + Audit Ledger + `bend_observations` Data Flywheel (`SIM_DEMO` strictly isolated from `PHYSICAL_VERIFIED`).

- [ ] **Step 3: Write `scripts/lock_rules.py` (SHA-256 governance seal — never overwrites an existing manifest without explicit archive)**

```python
#!/usr/bin/env python3
"""Seal or verify protected governance files for pressbrake V4."""
import hashlib, pathlib, sys

PROTECTED = (
    "AGENTS.md",
    "docs/APPROVALS.md",
    "docs/superpowers/specs/2026-11-22-offline-hmi-mvp-design.md",
    "docs/roadmap/milestones.json",
    "docs/structure/modules.json",
    "docs/decisions/ADR-001-five-repo-ip-split.md",
    "docs/decisions/ADR-002-ubuntu-avalonia-two-process.md",
    "docs/decisions/ADR-003-local-ipc-lease-and-versioning.md",
    "docs/decisions/ADR-004-smc606-modbus-basic-boundary.md",
    "docs/decisions/ADR-005-sqlite-cas-and-data-flywheel.md",
    "scripts/lock_rules.py",
    "scripts/gate_local.ps1",
    "scripts/gate_local.sh",
)

def sha256_file(path: pathlib.Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()

def verify(root: pathlib.Path) -> int:
    manifest = root / ".audit" / "protected_checksums.sha256"
    if not manifest.is_file():
        print("FAIL: missing .audit/protected_checksums.sha256", file=sys.stderr)
        return 2
    entries = {}
    for line in manifest.read_text(encoding="utf-8").splitlines():
        parts = line.split("  ", 1)
        if len(parts) != 2 or parts[1] in entries:
            print(f"FAIL: malformed/duplicate manifest line: {line}", file=sys.stderr)
            return 2
        entries[parts[1]] = parts[0]
    if set(entries) != set(PROTECTED):
        print("FAIL: protected file set mismatch", file=sys.stderr)
        return 2
    for rel, expected in entries.items():
        p = root / rel
        if not p.is_file() or sha256_file(p) != expected:
            print(f"FAIL: checksum mismatch for {rel}", file=sys.stderr)
            return 2
    print(f"Protected governance checksums: {len(PROTECTED)}/{len(PROTECTED)} PASS")
    return 0

def seal(root: pathlib.Path) -> int:
    audit_dir = root / ".audit"
    audit_dir.mkdir(exist_ok=True)
    manifest = audit_dir / "protected_checksums.sha256"
    lines = []
    for rel in PROTECTED:
        p = root / rel
        if not p.is_file():
            print(f"FAIL: missing protected file {rel}", file=sys.stderr)
            return 2
        lines.append(f"{sha256_file(p)}  {rel}\n")
    with manifest.open("x", encoding="utf-8", newline="\n") as fh:
        fh.writelines(lines)
    print(f"SEALED: {manifest} ({len(PROTECTED)} files)")
    return 0

if __name__ == "__main__":
    root = pathlib.Path(__file__).resolve().parent.parent
    mode = sys.argv[1] if len(sys.argv) > 1 else "--verify"
    if mode == "--seal":
        sys.exit(seal(root))
    if mode == "--verify":
        sys.exit(verify(root))
    print("Usage: lock_rules.py [--verify|--seal]", file=sys.stderr)
    sys.exit(2)
```

- [ ] **Step 4: Write `scripts/gate_local.ps1` and `scripts/gate_local.sh` (`--strict`)**

Both scripts perform 5 deterministic checks in order and exit non-zero on ANY failure:
1. Run `python -B docs/tools/verify_approvals.py` (`29/29` active baselines PASS).
2. Run `python -B scripts/lock_rules.py --verify` (`13/13` protected governance checksums PASS).
3. Run traceability + static boundary check (Python inline):
   - Cross-check every `PB-GAP-*`, `baseline`, and `module_id` across `docs/roadmap/milestones.json`, `docs/structure/modules.json`, `docs/MANUAL_GAP_TASKS.json`, and `docs/APPROVALS.md`.
   - Enforce `forbidden_static_rules` from `docs/structure/modules.json` across all `.cs` and `.csproj` files in `repo-hmi/`, `repo-hardware/`, `repo-core/` (0 forbidden references, 0 live socket/serial/DLL calls in `Pressbrake.Transport.Fake`, 0 `sudo`/`mount`/`Process.Start` in `repo-core/src/`).
   - Verify no `GPL`/`LGPL` packages appear in any `packages.lock.json`.
4. For every sibling code repo containing a `.slnx` or `.sln` (`repo-contracts`, `repo-hardware`, `repo-core`, `repo-hmi`), run `dotnet build -c Release --nologo` (0 warnings) and `dotnet test -c Release --no-build --nologo` (`100%` PASS).
5. When `repo-core/src/Pressbrake.Core` exists, verify published binary has `0` `.pdb` files and `0` host workspace path leaks (`C:\Users\`, `pressbrake\repo-core`).

- [ ] **Step 5: Seal governance checksums, run `gate_local.ps1 --strict` & subagent review (`R3`)**

Run:
```powershell
& $py -B scripts/lock_rules.py --seal
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/gate_local.ps1 --strict
```
Expected: `29/29` approvals PASS, `13/13` governance checksums PASS, traceability PASS, boundary scan PASS, exit code `0`.
Run read-only `brand-spec-reviewer` + `brand-code-reviewer`, resolve all `BLOCKER`/`MAJOR`, commit locally on `b0/u2-governance-v4` (`COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW`), and write `docs/plans/B0-U2-checkpoint.md`.

---

### Task 3 (`B0-U3`): Implement `repo-contracts` (`Pressbrake.Contracts v1.0.0`), Pack Relocatable NuGet & Fail-Closed Version Tests

**Risk:** `R2` · **Repo:** `repo-contracts` (branch `b0/u3-contracts-v1`)

**Files:**
- Create: `repo-contracts/global.json` (pinned to exact installed `10.0.x` SDK)
- Create: `repo-contracts/Directory.Build.props`
- Create: `repo-contracts/Pressbrake.Contracts.slnx`
- Create: `repo-contracts/src/Pressbrake.Contracts/Pressbrake.Contracts.csproj`
- Create: `repo-contracts/src/Pressbrake.Contracts/Protocol/ProtocolVersion.cs`
- Create: `repo-contracts/src/Pressbrake.Contracts/Protocol/IpcMessages.cs`
- Create: `repo-contracts/src/Pressbrake.Contracts/Transport/ITransport.cs`
- Create: `repo-contracts/src/Pressbrake.Contracts/Dto/PressbrakeDtos.cs`
- Create: `repo-contracts/tests/Pressbrake.Contracts.Tests/Pressbrake.Contracts.Tests.csproj`
- Create: `repo-contracts/tests/Pressbrake.Contracts.Tests/ProtocolVersionTests.cs`
- Create: `repo-contracts/tests/Pressbrake.Contracts.Tests/ContractRoundTripTests.cs`

- [ ] **Step 1: Write `Directory.Build.props`, solution and `.csproj` files**

`repo-contracts/Directory.Build.props`:
```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>
    <Deterministic>true</Deterministic>
    <PublishTrimmed>false</PublishTrimmed>
  </PropertyGroup>
</Project>
```

`repo-contracts/src/Pressbrake.Contracts/Pressbrake.Contracts.csproj`:
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <PackageId>Pressbrake.Contracts</PackageId>
    <Version>1.0.0</Version>
    <IsPackable>true</IsPackable>
    <PackageLicenseExpression>MIT</PackageLicenseExpression>
    <Description>Versioned IPC, DTO and ITransport contracts for Pressbrake (zero algorithms).</Description>
    <DebugType>none</DebugType>
    <ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>
    <PathMap>$(MSBuildThisFileDirectory)=/src/contracts/</PathMap>
  </PropertyGroup>
</Project>
```

- [ ] **Step 2: Write failing TDD tests FIRST (`ProtocolVersionTests.cs` & `ContractRoundTripTests.cs`)**

`repo-contracts/tests/Pressbrake.Contracts.Tests/ProtocolVersionTests.cs`:
```csharp
using Pressbrake.Contracts.Protocol;
using Xunit;

namespace Pressbrake.Contracts.Tests;

public sealed class ProtocolVersionTests
{
    [Fact]
    public void ExactCurrentVersion_IsCompatible()
    {
        var check = ProtocolVersion.CheckCompatibility(new ProtocolVersion(1, 0), new ProtocolVersion(1, 0));
        Assert.True(check.IsCompatible);
        Assert.Null(check.RejectionCode);
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(0, 9)]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void UnsupportedClientVersion_FailsClosed(int major, int minor)
    {
        var check = ProtocolVersion.CheckCompatibility(new ProtocolVersion(1, 0), new ProtocolVersion(major, minor));
        Assert.False(check.IsCompatible);
        Assert.Equal("PROTOCOL_VERSION_MISMATCH", check.RejectionCode);
    }

    [Fact]
    public void OlderCompatibleMinor_IsAcceptedWhenMajorMatches()
    {
        var check = ProtocolVersion.CheckCompatibility(new ProtocolVersion(1, 2), new ProtocolVersion(1, 0));
        Assert.True(check.IsCompatible);
    }
}
```

`repo-contracts/tests/Pressbrake.Contracts.Tests/ContractRoundTripTests.cs`:
```csharp
using System.Text.Json;
using Pressbrake.Contracts.Dto;
using Pressbrake.Contracts.Protocol;
using Pressbrake.Contracts.Transport;
using Xunit;

namespace Pressbrake.Contracts.Tests;

public sealed class ContractRoundTripTests
{
    [Fact]
    public void CommandEnvelope_RoundTripsWithAllBindingFields()
    {
        var binding = new SessionBinding("M01", "Y1Y2", "S-1", "BOOT-7");
        var env = new CommandEnvelope(
            Token: "tok-001",
            Protocol: new ProtocolVersion(1, 0),
            Binding: binding,
            ExpectedRevision: 4,
            ActorSessionId: "actor-setup",
            Action: "UpdateBend",
            PayloadJson: "{\"angleDeg\":90.0}");

        var json = JsonSerializer.Serialize(env);
        var back = JsonSerializer.Deserialize<CommandEnvelope>(json);

        Assert.Equal(env, back);
    }

    [Fact]
    public void TelemetryFrame_PreservesNullEncoderValuesWithoutCoercingZero()
    {
        var frame = new TelemetryFrame(
            BootCounter: 3,
            Sequence: 42,
            SourceMonoMs: 12000,
            ReceiveMonoMs: 12005,
            ClockQuality: "VALID_SIM",
            CyclePhase: "Idle",
            StoppedEvidence: true,
            Axes: [new AxisFeedbackDto("Y1", CommandMm: 10.0, EncoderMm: null, Quality: "UNMAPPED")]);

        var json = JsonSerializer.Serialize(frame);
        var back = JsonSerializer.Deserialize<TelemetryFrame>(json);

        Assert.NotNull(back);
        Assert.Null(back!.Axes[0].EncoderMm);
        Assert.Equal("UNMAPPED", back.Axes[0].Quality);
    }

    [Fact]
    public void FlywheelRecordDto_KeepsSimDemoOriginExplicit()
    {
        var rec = new FlywheelRecordDto(
            ObservationId: "obs-1",
            RecordedUtc: "2026-11-22T09:00:00Z",
            MachineId: "M01",
            MachineProfile: "Y1Y2",
            Origin: "SIM_DEMO",
            SchemaVersion: 1,
            MaterialId: "MAT-S235",
            ThicknessMm: 3.0,
            DieOpeningMm: 24.0,
            BendLengthMm: 500.0,
            TargetAngleUnloadedDeg: 90.0,
            AppliedDepthMm: 12.1,
            MeasuredAngleUnloadedDeg: 91.2,
            MeasuredLocation: "CENTER",
            OutcomeStatus: "APPLIED");

        var json = JsonSerializer.Serialize(rec);
        var back = JsonSerializer.Deserialize<FlywheelRecordDto>(json);
        Assert.Equal("SIM_DEMO", back!.Origin);
    }
}
```

- [ ] **Step 3: Run RED test build to verify compilation fails before implementation**

Run:
```powershell
dotnet test repo-contracts/Pressbrake.Contracts.slnx -c Release
```
Expected: FAIL (`Pressbrake.Contracts.Protocol` / types not yet defined).

- [ ] **Step 4: Implement minimal, zero-algorithm contract types (`ProtocolVersion.cs`, `IpcMessages.cs`, `ITransport.cs`, `PressbrakeDtos.cs`)**

Implement `ProtocolVersion.cs`:
```csharp
namespace Pressbrake.Contracts.Protocol;

public sealed record ProtocolVersion(int Major, int Minor)
{
    public static readonly ProtocolVersion Current = new(1, 0);

    public static ProtocolCompatibilityResult CheckCompatibility(
        ProtocolVersion serverVersion,
        ProtocolVersion clientVersion)
    {
        if (serverVersion.Major != clientVersion.Major || clientVersion.Minor > serverVersion.Minor || clientVersion.Major <= 0 || clientVersion.Minor < 0)
        {
            return new ProtocolCompatibilityResult(false, "PROTOCOL_VERSION_MISMATCH");
        }
        return new ProtocolCompatibilityResult(true, null);
    }
}

public sealed record ProtocolCompatibilityResult(bool IsCompatible, string? RejectionCode);
```

Implement `IpcMessages.cs`, `ITransport.cs`, and `PressbrakeDtos.cs` with immutable C# `sealed record` types covering: `SessionBinding`, `CommandEnvelope`, `OperationOutcome`, `OperationReceipt`, `HandshakeRequest`, `HandshakeResponse`, `HeartbeatPing`, `HeartbeatPong`, `AxisFeedbackDto`, `TelemetryFrame`, `TransportReceipt`, `ITransport`, `ForceAdvisoryDto` (`StrengthDefinition`, `ForceN`, `ForcePerLengthNPerMm`, `Badge = "ESTIMATED_ADVISORY"`, `Warnings`), `RenderSceneDto` (`RenderSceneRevision`, `Polygons2D`, `Meshes3D`, `CollisionBadge = "SIM_2D_COLLISION_ADVISORY"`, `CollisionMarkers`), and `FlywheelRecordDto`.

- [ ] **Step 5: Run GREEN tests, pack `Pressbrake.Contracts.1.0.0.nupkg` to `.local-nuget/` & audit 0 source/path leaks**

Run:
```powershell
dotnet build repo-contracts/Pressbrake.Contracts.slnx -c Release
dotnet test repo-contracts/Pressbrake.Contracts.slnx -c Release --no-build
New-Item -ItemType Directory -Force -Path .local-nuget | Out-Null
dotnet pack repo-contracts/src/Pressbrake.Contracts/Pressbrake.Contracts.csproj -c Release --no-build -o .local-nuget
```
Expected: `6/6` xUnit tests PASS, `.local-nuget/Pressbrake.Contracts.1.0.0.nupkg` produced with `0` warnings, `0` `.pdb` files, `0` host paths inside `.nupkg`.
Run `gate_local.ps1 --strict` + read-only `brand-spec-reviewer` & `brand-code-reviewer`, commit locally on `b0/u3-contracts-v1`, write `docs/plans/B0-U3-checkpoint.md`.

---

### Task 4 (`B0-U4`): Create Buildable Skeletons for `repo-hardware`, `repo-core`, `repo-hmi` + Standalone Consumer Proof + Full `gate_local --strict`

**Risk:** `R2` · **Repos:** `repo-hardware` (`b0/u4-skeleton`), `repo-core` (`b0/u4-skeleton`), `repo-hmi` (`b0/u4-skeleton`)

**Files:**
- Create: `repo-hardware/{global.json,Directory.Build.props,nuget.config,Pressbrake.Hardware.slnx}` + skeleton `src/Pressbrake.Transport.Fake` & `tests/Pressbrake.Hardware.Tests/ContractSmokeTests.cs`
- Create: `repo-core/{global.json,Directory.Build.props,nuget.config,Pressbrake.Core.slnx}` + skeleton `src/Pressbrake.Domain` & `tests/Pressbrake.Domain.Tests/ContractSmokeTests.cs`
- Create: `repo-hmi/{global.json,Directory.Build.props,nuget.config,Pressbrake.Hmi.slnx}` + skeleton `src/Pressbrake.Hmi.Avalonia` (MIT Avalonia ref or headless contract smoke), `tools/Pressbrake.IpcMockServer` & `tests/Pressbrake.Hmi.Tests/ContractSmokeTests.cs`

- [ ] **Step 1: Configure each consumer repo's `nuget.config` to consume `Pressbrake.Contracts` `1.0.0` ONLY via NuGet package (ZERO cross-repo `<ProjectReference>`)**

Each repo's `nuget.config` points to `../.local-nuget` (plus `nuget.org` for MIT/Apache-2.0 packages). Each `.csproj` uses `<PackageReference Include="Pressbrake.Contracts" Version="1.0.0" />`.

- [ ] **Step 2: Write minimal standalone contract smoke tests in each of `repo-hardware`, `repo-core`, and `repo-hmi`**

Each smoke test instantiates `ProtocolVersion.Current`, verifies `CheckCompatibility(1.0, 1.0)` is `true` and `CheckCompatibility(1.0, 2.0)` fails closed with `PROTOCOL_VERSION_MISMATCH`.

- [ ] **Step 3: Prove standalone outsource build in isolated temp directory (WITHOUT `repo-core` present)**

Copy ONLY `repo-hmi/` and `.local-nuget/` into `%TEMP%\pb-b0-standalone-hmi\` (confirming `repo-core` and `repo-hardware` are ABSENT), run `dotnet restore && dotnet test -c Release`. Repeat for `repo-hardware/` in `%TEMP%\pb-b0-standalone-hw\`.
Expected: Both build and pass 100% tests independently without `repo-core` checkout.

- [ ] **Step 4: Run full `scripts/gate_local.ps1 --strict`, run subagent review (`brand-spec-reviewer` & `brand-code-reviewer`), commit locally & close `Batch B0` (`E0`)**

Run:
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/gate_local.ps1 --strict
```
Expected: `verify_approvals.py` `29/29` PASS, `13/13` governance checksums PASS, traceability PASS, static boundary scan `0` violations, all 4 code repos build with `0` warnings and `100%` tests PASS.
Update `CURRENT_STATE.md`, `DEBT.md`, write `docs/plans/B0-U4-checkpoint.md` and `docs/plans/BATCH-B0-report.md` (highlighting `R3` commits awaiting Human Safety Review before merge to `main`).

---

## Self-Review Checklist (Run After Writing Plan)
- **Spec coverage:** All 6 deltas (`D1–D6`), all 5 repos, all 14 modules, all 28 UI/Service baselines + `GAP18-42-BATCH`, Data Flywheel, Dual-LAN/SMB OS mount, GPU cap/2D fallback, V4 governance & Outcome Batches `B0–B3` are mapped cleanly across [milestones.json](../roadmap/milestones.json), [modules.json](../structure/modules.json), and this plan.
- **Placeholder scan:** Zero `TBD`/`TODO`/`FIXME` placeholders. Every `Batch B0` unit has exact file paths, concrete code, exact commands, and expected outputs.
- **Type consistency:** `ProtocolVersion`, `ProtocolCompatibilityResult`, `SessionBinding`, `CommandEnvelope`, `TelemetryFrame`, `AxisFeedbackDto`, `FlywheelRecordDto` match identically across `B0-U3` tests and implementation.
