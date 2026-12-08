# Work Order `M4-U1` — Tách Modular `CoreApplicationService`, `FileTransferService` & `LocalIpcDaemon` (`PB-DEBT-06`, `repo-core`)

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M4-U1",
  "milestone_id": "M4",
  "branch_name": "p2/m4-u1-core-modular-decomposition",
  "target_repos": ["pressbrake-docs", "repo-core"],
  "files_allowed": [
    "docs/plans/phase2/*",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md",
    "repo-core/src/Pressbrake.Application/CoreApplicationService.cs",
    "repo-core/src/Pressbrake.Application/Core/CoreApplicationService.Payloads.cs",
    "repo-core/src/Pressbrake.Application/Core/CoreApplicationService.Lifecycle.cs",
    "repo-core/src/Pressbrake.Application/Core/CoreApplicationService.Dispatch.cs",
    "repo-core/src/Pressbrake.Application/Core/CoreApplicationService.PartAndCorrection.cs",
    "repo-core/src/Pressbrake.Application/Core/CoreApplicationService.LibraryAndProfile.cs",
    "repo-core/src/Pressbrake.Application/Core/CoreApplicationService.TransportAndSettings.cs",
    "repo-core/src/Pressbrake.Application/Core/CoreApplicationService.Transfer.cs",
    "repo-core/src/Pressbrake.Application/Core/CoreApplicationService.Backup.cs",
    "repo-core/src/Pressbrake.Application/Core/CoreApplicationService.SystemAdmin.cs",
    "repo-core/src/Pressbrake.Application/FileTransferService.cs",
    "repo-core/src/Pressbrake.Application/Transfer/FileTransferContracts.cs",
    "repo-core/src/Pressbrake.Application/Transfer/FileTransferService.Export.cs",
    "repo-core/src/Pressbrake.Application/Transfer/FileTransferService.Import.cs",
    "repo-core/src/Pressbrake.Application/Transfer/FileTransferService.PackageParser.cs",
    "repo-core/src/Pressbrake.Application/Transfer/FileTransferService.ZoneSecurity.cs",
    "repo-core/src/Pressbrake.Core/LocalIpcDaemon.cs",
    "repo-core/src/Pressbrake.Core/IpcFrameCodec.cs",
    "repo-core/src/Pressbrake.Core/CoreFakeTransport.cs",
    "repo-core/tests/Pressbrake.Core.Tests/CoreModularDecompositionParityTests.cs"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Điều Kiện Tiên Quyết (`Prerequisites`) & Mục Tiêu
- **Tiên quyết:** Chiến dịch Phase 2A (`M0-U1 -> M3-U4`) đã đóng `DONE` (`241/241` xUnit PASS); 2 file thiết kế `M4-U3` đã được commit sạch (`cc4676c`) trên `pressbrake-docs`; nhánh `p2/m4-u1-core-modular-decomposition` đã mở trên `pressbrake-docs` và `repo-core`.
- **Mục tiêu:** Giải quyết dứt điểm nhóm God-file trọng yếu của **`PB-DEBT-06`** trong `repo-core` (`CoreApplicationService.cs` 912 dòng, `FileTransferService.cs` 414 dòng, `LocalIpcDaemon.cs` 334 dòng) bằng kiến trúc phân rã modular không xóa file (rút gọn 3 file gốc thành facade/partial sạch `<= 240` dòng + các file con theo miền nghiệp vụ trong `Core/`, `Transfer/` và `Pressbrake.Core/`), bảo toàn `100%` public/internal API, hợp đồng IPC, SQLite CAS/Flywheel, `16-Slot`, `BlackboxFlightRecorder`, `0` `Process.Start`, và xuất bản lại `repo-core/artifacts/publish` sạch `0` leaks.
- **Ranh giới CẤM (`Scope OUT`):**
  - Không xóa bất kỳ file hay nhánh Git cũ nào; không sửa `repo-contracts`, `repo-hardware`, `repo-hmi`, `docs/approved/`, 13 file niêm phong (`scripts/lock_rules.py`) hay thư mục loại trừ `606bas/docs`.
  - Giữ `hardware_authorized = false`. Không đổi hành vi runtime, mã lỗi, hay schema SQLite/JSON.

## 2. Yêu Cầu Kỹ Thuật Chính Xác
1. **`CoreApplicationService` (`<= 240` dòng/file, `avg <= 115`, `max <= 180`):**
   - Tách thành `CoreApplicationService.cs` (entry/fields/ctor/handshake/heartbeat/inspect/dispose) và 9 partial trong `Pressbrake.Application/Core/` (`Payloads`, `Lifecycle`, `Dispatch`, `PartAndCorrection`, `LibraryAndProfile`, `TransportAndSettings`, `Transfer`, `Backup`, `SystemAdmin`) cùng `namespace Pressbrake.Application`.
2. **`FileTransferService` (`<= 240` dòng/file, `avg <= 115`, `max <= 180`):**
   - Tách thành `FileTransferService.cs` và 5 file trong `Pressbrake.Application/Transfer/` (`FileTransferContracts`, `Export`, `Import`, `PackageParser`, `ZoneSecurity`), bảo toàn nguyên vẹn mọi `internal` helper (`StrictJson`, `ValidatePortableName`, `ValidateRunes`, `Sha256Utf8`) trên `FileTransferService`.
3. **`LocalIpcDaemon` (`<= 240` dòng/file, `avg <= 115`, `max <= 180`):**
   - Rút gọn `LocalIpcDaemon.cs` giữ `LocalIpcServer`, tách `IpcFrameCodec.cs` và `CoreFakeTransport.cs` cùng `namespace Pressbrake.Core`.
4. **TDD & Xuất bản Sạch:**
   - Viết `CoreModularDecompositionParityTests.cs` (`<= 220` dòng) kiểm tra public API parity (reflection), cross-slice smoke (IPC + SQLite + Transfer + 16-Slot), và static guard `0` `Process.Start` trong `repo-core/src`.
   - Xuất bản lại `repo-core/artifacts/publish` sạch (`0` `.pdb`, `0` path leaks) để vượt bước `[5/5]` của `scripts/gate_local.ps1 -Strict`.

## 3. Lệnh Kiểm Chứng Nghiệm Thu Bắt Buộc (`Verification Gate`)
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/export_plcopen_xml.py --check
& $py -B scripts/gate_phase2.py --unit M4-U1
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
- Yêu cầu `PASS` 100% trên mọi cổng (`>= 241` xUnit PASS, `0` leaks, `29/29` baselines, `13/13` checksums), sau đó `carbon-auditor-2` kiểm toán độc lập đạt `APPROVED`.
