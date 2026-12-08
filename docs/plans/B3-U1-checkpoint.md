# B3-U1 Checkpoint — `repo-core` (`FileTransferService` Local/USB/SMB Cô lập, `ConfigBackupRestoreService` `C41` & Pure C# `DxfProfileImporter`)

- **Trạng thái:** `COMMITTED_LOCAL` (`R2` — hoàn thành trọn vẹn `B3-U1` qua 2 sub-unit `B3-U1a` + `B3-U1b` trên `repo-core` nhánh `e3/u1-transfer-dxf`, đều đạt `PASS` với `0 BLOCKER / 0 MAJOR` từ cả `brand-spec-reviewer` và `brand-code-reviewer`)
- **Commit Hashes (`repo-core`, nhánh `e3/u1-transfer-dxf`):**
  - `B3-U1a`: `5e8f24f239b401f319015f8860c65eb271f643d5` (`5 files changed, +766 / -4`; `766 <= 800` dòng viết tay — `FileTransferService` & `DxfProfileImporter`)
  - `B3-U1b`: `aa012788a59d63e056723336152dc3c4cc083e33` (`8 files changed, +715 / -48`; `715 <= 800` dòng viết tay — `ConfigBackupRestoreService` `C41` & IPC wiring)
- **Ngày thực hiện:** 2026-11-23
- **Campaign Grant:** [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) (`APPROVED_BY_USER`: `"ok,chọn A"`)

## 1. Phạm vi Hiện thực (`B3-U1a` + `B3-U1b`)
- **Ranh giới Bảo mật Hệ thống (`Spec v2.1 §6.2`, `NO_OS_MOUNT_EXEC_IN_CORE`, `delete_files = false`):** `0` chuỗi cấm (`"sudo"`, `"mount.cifs"`, `"Process.Start"`), `0` lệnh xóa tệp/thư mục (`File.Delete`, `Directory.Delete`), `0` gói NuGet mới.
- **`FileTransferService` (`TRANSFER-B01` `C40` `TR01–TR34`):**
  - Cô lập nghiêm ngặt 3 thư mục vùng gốc (`Local`, `Usb`, `SmbLan2`), chặn path traversal (`..`, UNC, ổ đĩa, leading slash), kiểm `LinkTarget` + `FileAttributes.ReparsePoint` xuyên suốt chuỗi thư mục kể cả dangling symlink (`SYMLINK_REPARSE_REJECTED`), bọc timeout I/O bất đồng bộ (`TRANSFER_IO_TIMEOUT`) và ánh xạ sạch ngoại lệ I/O/quyền mà không lộ đường dẫn host OS.
  - Whitelist đuôi `.pbpart.json`, `.pblib.json`, `.pbcfg.json`, `.dxf`; trần `10 MB` tệp thô và `64` mục / `128 KiB` / `2 MiB` cho gói `PB_TRANSFER_FIXTURE/1`; kiểm SHA-256 thực trên UTF-8 từng entry và manifest; bắt buộc bao đóng đủ 3 phụ thuộc (`material`, `punch`, `die`), kiểm bất biến `Pressbrake.Domain`, xóa trạng thái runtime, không tự `Load` khi `Import`, ghim `PinnedPartRevisions`, và ép `GeometryUsable = false` cho mọi chày/cối nhập vào.
- **`DxfProfileImporter` Thuần C# (`FM21`, `PC45`, `PD39`):**
  - Phân tích cú pháp group-code ASCII DXF thuần C# (`HEADER $INSUNITS` quy đổi sang `mm`, `ENTITIES`: `LINE`, `ARC`, `LWPOLYLINE` có `bulge`), trần `MaxContourVertices = 4096`, chặn tọa độ 3D (`Z != 0`) hoặc pháp tuyến OCS lật (`210/220/230 != (0,0,1)`), kiểm biên dạng khép kín (`0.05 mm`) & không tự cắt (lọc AABB + `PolygonCollision2D`), sinh chày/cối nháp với ID/tên khả chuyển và `GeometryUsable = false`.
- **`ConfigBackupRestoreService` (`BACKUP-RESTORE-B01` `C41` `BR01–BR32`) & Nối dây IPC `CoreApplicationService`:**
  - Schema `"PB_CONFIG_BACKUP_FIXTURE/1"` (`<= 32 KiB`) chỉ chứa 3 section DEMO (`MachineDefinition`, `Calibration`, `Preferences`), kiểm SHA-256 kép và ràng buộc cùng `MachineId`/`ProfileCode`; hỗ trợ trọn luồng `BackupList`, `BackupCreate`, `BackupDryRun` (`RESTORE_NO_OP`), `BackupSavePreimage` (`ProtectedCopy = true`), `BackupApplyRestore` (`STALE_PREIMAGE_CONTEXT_DRIFT`, `PENDING_RESTART`, tách biệt stored vs runtime, khóa `SuppressAutoMachineReady` & chặn `StartCycle`/`JogAxis`), `BackupRollback`, `BackupPostVerify` (bắt buộc phiên boot mới -> `VERIFIED_SIM`), và `BackupDelete` tombstone bảo vệ bản recovery/active.
  - Khóa mặc định `allowTestRoleOverride = false` trên daemon sản xuất (`Program.cs`) và bổ sung cờ CLI `--zones-root=<dir>`.

## 2. Kết quả Kiểm chứng
- **`scripts/gate_local.ps1 --strict`:** **`PASS`** (`124/124` xUnit tests across 4 repos, `59/59` trong `repo-core`, `0` warnings, `Zero-Leak Audit: PASS` `0` leaks trên `repo-core/artifacts/publish`).
- **Dual Review:** `B3-U1a` đạt Spec `PASS (0/0/0)` & Code `PASS (0/0/1)`; `B3-U1b` đạt Spec `PASS (0/0/0)` & Code `PASS (0/0/0)`.
