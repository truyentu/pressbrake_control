# Plan `B1-U2` — `Pressbrake.Domain` Aggregates, Immutable Snapshots & Invalidation Laws

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E1` (`Batch B1`)
- **Repo / Branch:** `repo-core` · `e1/u2-domain` (từ `main` `d01c56e0c08982ae2ac2c47c2971bf7f6bbd9ed9`)
- **Risk Tier:** `R2` (Core domain invariants, optimistic CAS & invalidation rules)
- **Diff Ceiling:** `<= 800` dòng viết tay (không tính `packages.lock.json`)

## 1. Mục tiêu & Ràng buộc Bất biến
1. Hiện thực `Pressbrake.Domain` thuần C# (`0` SQLite, `0` IPC, `0` UI, `0` I/O) tuân thủ `G18-R01..R05`, `G25-R02`, `GAP01–04`:
   - `RequestKey` & `ReceiptValidator`: băm SHA-256 tất định cho `(action, payload)` phục vụ đối chiếu idempotency (`trùng token + cùng digest` -> trả receipt cũ; `trùng token + khác digest` -> `TOKEN_DIGEST_MISMATCH`; lệch `ExpectedRevision` -> `REVISION_CONFLICT`).
   - `ReturnTicket`: ghim `PartId`, `BendId`, `ProfileKind`, `WorkRevision`, `CallerRoute`, `ScrollIndex`, `FocusedField`, `RawBuffer`; giải quyết `BendId` sống sót gần nhất khi bước chấn bị xóa (`G18-R04`, cấm gán mù theo số dòng).
   - Thư viện `MaterialRecord` (`PB07`/`PB07-CUSTOM`, bảo vệ vật liệu mặc định hệ thống, tách tên hiển thị khỏi `MaterialId`), `PunchRecord` (`PB05`, hỗ trợ bản nháp DXF `GeometryUsable = false`), `DieRecord` (`PB06`), và kiểm tra `ReplaceTool` nguyên tử theo phạm vi.
   - `PartAggregate` & `BendRecord`: tách biệt **Saved Immutable Snapshot** (`SavedRevision`) với **Work Copy** (`WorkRevision`, `IsDirty`, `Discard`, `Commit(expectedSavedRevision)`), ghim snapshot bất biến của `Material`/`Punch`/`Die` theo `(Id, Revision)`, cấp `BendId` mới khi `Insert`/`Copy` và xóa sạch measurement/correction cache trên bước mới (`G18-R02`).
   - **Luật vô hiệu hóa `G18-R03`:** Thay đổi tham số vật lý/công nghệ/tool/material/profile làm tăng `InputRevision`, vô hiệu hóa kết quả tính/bù và hạ `MachineReady = false`; thay đổi chỉ hiển thị (`LanguageHint`, filter/navigation) **không** tăng `InputRevision`, **không** bật `IsDirty` và **không** xóa kết quả tính.
   - `MachineProfileState`: quản lý `SingleY` (`6T`) / `DualY1Y2` (`12T`), datum từng phía `(y0, d0, sign ∈ {-1, +1})` nullable, tăng `ProfileRevision` khi chuyển profile.
2. **Hardening `PB-DEBT-05` & Zero-Leak:**
   - Thêm `<clear />` trong `<packageSourceMapping>` của `repo-core/nuget.config`.
   - Tạo `repo-core/src/Directory.Build.props` kế thừa `../Directory.Build.props` và bật `DebugType=none`, `DebugSymbols=false`, `ContinuousIntegrationBuild=true`, `PathMap` cho mọi assembly trong `repo-core/src/*`.
   - Nâng `Pressbrake.Domain.csproj` lên `Pressbrake.Contracts 1.1.0`.
3. **0 xóa file:** Giữ nguyên `DomainContractAnchor.cs` và `ContractSmokeTests.cs`.

## 2. Danh sách Files Dự kiến
- `repo-core/nuget.config`
- `repo-core/src/Directory.Build.props`
- `repo-core/src/Pressbrake.Domain/Pressbrake.Domain.csproj`
- `repo-core/src/Pressbrake.Domain/DomainPrimitives.cs` (`RequestKey`, `ReceiptCheckResult`, `ReturnTicket`, `MachineProfileState`)
- `repo-core/src/Pressbrake.Domain/LibraryAggregates.cs` (`MaterialRecord`, `PunchRecord`, `DieRecord`)
- `repo-core/src/Pressbrake.Domain/PartAggregate.cs` (`PinnedToolingSnapshots`, `BendRecord`, `PartAggregate` + DTO mapping)
- `repo-core/tests/Pressbrake.Domain.Tests/DomainAggregatesTests.cs`
- Cập nhật `packages.lock.json`

## 3. Tiêu chí Hoàn thành (`Done Criteria`)
- TDD RED → GREEN (`100%` xUnit PASS, `0` warnings).
- `Pressbrake.Domain.dll` không sinh `.pdb` và `0` path leaks.
- `scripts/gate_local.ps1 --strict` PASS + `brand-spec-reviewer` & `brand-code-reviewer` đạt `0 BLOCKER / 0 MAJOR`.
