# Plan `B1-U0` — Mở rộng tương thích ngược `Pressbrake.Contracts v1.1.0`

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E1` (`Batch B1`)
- **Repo / Branch:** `repo-contracts` · `e1/u0-contracts-v1.1` (từ `main` `2f6a6a1c5ab4f50f24a75b538c2e53be35fbffb0`)
- **Risk Tier:** `R2` (Public versioned contracts & relocatable NuGet packaging)
- **Diff Ceiling:** `<= 800` dòng viết tay (không tính `packages.lock.json`)

## 1. Mục tiêu & Ràng buộc Bất biến
1. Nâng `<Version>` của `Pressbrake.Contracts` từ `1.0.0` lên `1.1.0` theo đúng Grant (`allow_additive_contracts_minor_bump = "1.1.0"`).
2. **Bảo toàn 100% hợp đồng `v1.0.0`:** Không đổi bất kỳ chữ ký kiểu hiện có, giữ nguyên `ProtocolVersion.Current = new(1, 0)` (giao thức dây IPC v1.0) và giữ nguyên 18 test hiện hữu.
3. **0 thuật toán:** Chỉ chứa DTOs, enums (`StrictStringEnumConverter`), constants, `ContractGuard` finite/snapshot/structural equality.
4. **0 xóa file:** Bảo toàn `.local-nuget/Pressbrake.Contracts.1.0.0.nupkg`, xuất thêm `.local-nuget/Pressbrake.Contracts.1.1.0.nupkg` (`0` `.pdb`, `0` `.snupkg`, `0` path leaks).

## 2. Danh sách Files Dự kiến
- `repo-contracts/src/Pressbrake.Contracts/Pressbrake.Contracts.csproj` (`Version` -> `1.1.0`)
- `repo-contracts/src/Pressbrake.Contracts/Protocol/IpcProtocolV1.cs` (IPC constants, error/banner codes, `IpcFrameEnvelope`, `InspectOperationRequest/Response`, `IpcServerEventDto`)
- `repo-contracts/src/Pressbrake.Contracts/Transport/Smc606ContractDtos.cs` (`PedalState`, `Smc606ContractConstants`, `Smc606StateSnapshotDto`)
- `repo-contracts/src/Pressbrake.Contracts/Dto/OperationalDtos.cs` (`MachineProfileKind`, `MachineProfileDto`, `CalculationStatus`, `BendCalculationDto`, `BendStepDto`, `PartProgramDto`, `PunchDto`, `DieDto`, `MaterialDto`, `AngleCorrectionDto`, `ActiveMessageDto`)
- `repo-contracts/src/Pressbrake.Contracts/Dto/ServiceAndSnapshotDtos.cs` (`UserRole`, `AuthSessionDto`, `TransferZoneKind`, `TransferManifestDto`, `BackupEntryDto`, `SystemInfoDto`, `StatisticsSnapshotDto`, `ServiceLogEntryDto`, `ParametersQuitStateDto`, `FlywheelExportRecordDto`, `FullStateSnapshotDto`)
- `repo-contracts/tests/Pressbrake.Contracts.Tests/ContractsV11Tests.cs` (TDD RED -> GREEN round-trip, immutability, structural equality, strict enum, finite double guards, backward compatibility)

## 3. Tiêu chí Hoàn thành (`Done Criteria`)
- Có bằng chứng TDD RED (compile/test fail trước khi cài đặt) → GREEN (`dotnet test -c Release` `0` warnings, `100%` PASS).
- `.local-nuget/Pressbrake.Contracts.1.1.0.nupkg` tạo sạch, pass `scripts/gate_local.ps1 --strict` (`0` leaks).
- Soát chéo read-only bởi `brand-spec-reviewer` và `brand-code-reviewer` đạt `0 BLOCKER / 0 MAJOR`.
