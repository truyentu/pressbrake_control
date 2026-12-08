# B1-U0 Checkpoint — `repo-contracts` (`Pressbrake.Contracts v1.1.0` Additive Contracts)

- **Trạng thái:** `COMMITTED_LOCAL` (`R2` — `brand-spec-reviewer` `PASS` `0/0/0` & `brand-code-reviewer` `PASS` `0/0/2`)
- **Commit Hash (`repo-contracts`, `e1/u0-contracts-v1.1`):** `12857c93a64e7c49e049b2cbe16cfcb583f31b0e` (parent `main` `2f6a6a1c5ab4f50f24a75b538c2e53be35fbffb0`)
- **Ngày thực hiện:** 2026-11-22
- **Campaign Grant:** [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) (`APPROVED_BY_USER`: `"ok,chọn A"`)

## 1. Files Staged & Committed (`6 files, +672 / -1 = 673 <= 800` dòng viết tay)
1. `repo-contracts/src/Pressbrake.Contracts/Pressbrake.Contracts.csproj` (`Version` `1.0.0` -> `1.1.0`)
2. `repo-contracts/src/Pressbrake.Contracts/Protocol/IpcProtocolV1.cs` (`IpcProtocolV1` constants/codes, `IpcFrameKind`, `IpcFrameEnvelope`, `InspectOperationRequest/Response`, `IpcServerEventDto`)
3. `repo-contracts/src/Pressbrake.Contracts/Transport/Smc606ContractDtos.cs` (`PedalState`, `Smc606ContractConstants`, `Smc606StateSnapshotDto`)
4. `repo-contracts/src/Pressbrake.Contracts/Dto/OperationalDtos.cs` (`MachineProfileKind`, `MachineProfileDto`, `CalculationStatus`, `BendCalculationDto`, `BendStepDto`, `PartProgramDto`, `PunchDto`, `DieDto`, `MaterialDto`, `AngleCorrectionDto`, `ActiveMessageDto`)
5. `repo-contracts/src/Pressbrake.Contracts/Dto/ServiceAndSnapshotDtos.cs` (`UserRole`, `AuthSessionDto`, `TransferZoneKind`, `TransferManifestDto`, `BackupEntryDto`, `SystemInfoDto`, `StatisticsSnapshotDto`, `ServiceLogEntryDto`, `ParametersQuitStateDto`, `FlywheelExportRecordDto` `PB_FLYWHEEL/1`, `FullStateSnapshotDto`)
6. `repo-contracts/tests/Pressbrake.Contracts.Tests/ContractsV11Tests.cs` (`5` bộ test mở rộng round-trip, immutability, structural equality, strict string enum, finite double guards, v1.0.0 backward compatibility)

- **Artifact đóng gói cục bộ (`0` xóa file):**
  - Bảo toàn `.local-nuget/Pressbrake.Contracts.1.0.0.nupkg` (`23,590 bytes`)
  - Tạo mới `.local-nuget/Pressbrake.Contracts.1.1.0.nupkg` (`52,141 bytes`, `0` `.pdb`, `0` `.snupkg`, `0` leaks)

## 2. Kết quả Kiểm chứng (`TDD RED -> GREEN`, `gate_local.ps1 --strict` & Dual Review)
- **TDD RED:** `dotnet test` fail với `CS0246` khi mới thêm `ContractsV11Tests.cs`.
- **TDD GREEN:** `dotnet build -c Release -p:TreatWarningsAsErrors=true` (`0` warnings, `0` errors), `dotnet test -c Release` **`23/23 PASS`**.
- **`scripts/gate_local.ps1 --strict`:** **`PASS`** (`29/29` baselines, `13/13` checksums, `42` GAPs / `29` baselines / `14` modules traceability `0` violations, `4/4` code repos build/test PASS, `Zero-Leak Audit: scanned=10, 0 leaks`).
- **`brand-spec-reviewer`:** **`PASS`** (`0 BLOCKER / 0 MAJOR / 0 MINOR`).
- **`brand-code-reviewer`:** **`PASS`** (`0 BLOCKER / 0 MAJOR / 2 MINOR`).
