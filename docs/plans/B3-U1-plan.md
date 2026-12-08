# Plan `B3-U1` — `repo-core` (`FileTransferService`, Backup/Restore & Pure C# `DxfProfileImporter`)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E3` (`Batch B3`)
- **Repo / Branch:** `repo-core` · `e3/u1-transfer-dxf` (từ `e1/u6-core-ipc`)
- **Risk Tier:** `R2` (Isolated file-system I/O, path traversal defense, staging & pure C# DXF geometry parser)
- **Diff Ceiling:** `<= 800` dòng viết tay mỗi commit (tách `B3-U1a` / `B3-U1b` nếu cần)

## 1. Mục tiêu & Ràng buộc Bất biến
1. **Ranh giới Bảo mật Hệ thống (`Spec v2.1 §6.2`, `NO_OS_MOUNT_EXEC_IN_CORE`, `G26` / `C40`, `G27` / `C41`):**
   - **Tuyệt đối `0`** chuỗi cấm `"sudo"`, `"mount.cifs"`, `"Process.Start"` trong `repo-core/src` và **`0` lệnh xóa file** (`File.Delete`, `Directory.Delete`).
   - `Pressbrake.Storage.FileTransfer` (`FileTransferService`) chỉ đọc/ghi trên 3 thư mục vùng cô lập đã cấu hình (`Local`, `Usb`, `SmbLan2`), bọc `CancellationToken` timeout I/O bất đồng bộ chống treo SMB, chuẩn hóa `Path.GetFullPath` + từ chối symlink/reparse-point (`FileAttributes.ReparsePoint`) và chặn mọi đường dẫn thoát khỏi gốc vùng (`PATH_TRAVERSAL_REJECTED`).
   - Whitelist đuôi file `.pbpart.json`, `.pblib.json`, `.pbcfg.json`, `.dxf`; trần kích thước `<= 10 MB`; kiểm tra manifest SHA-256 (`TransferManifestDto`), phát hiện xung đột phụ thuộc chày/cối/vật liệu và ghi qua tệp staging nguyên tử.
2. **Sao lưu & Khôi phục Cấu hình (`BACKUP-RESTORE-B01` `C41`):**
   - Hỗ trợ `ListBackups`, `CreateBackup`, `DryRunRestore`, `ApplyRestore` (kèm chụp preimage trước khi áp, tự rollback khi lỗi, cờ `RestartRequired` và `PostVerify`), tách biệt opaque DEMO config với controller parameter schema.
3. **Bộ nhập biên dạng `DxfProfileImporter` thuần C# (`0` `netDxf` / thư viện ngoài):**
   - Phân tích cú pháp group-code DXF ASCII chuẩn (`HEADER $INSUNITS`, `ENTITIES`: `LINE`, `ARC`, `LWPOLYLINE` kèm `bulge`), quy đổi đơn vị sang `mm`, kiểm tra biên dạng khép kín và không tự cắt (`SELF_INTERSECTING_CONTOUR` / `OPEN_CONTOUR`), sinh đối tượng nháp với `GeometryUsable = false` cho tới khi người dùng xác nhận đủ metadata hình học/tải trọng.
4. **Tích hợp `CoreApplicationService` & Re-Publish:**
   - Gắn các action IPC mới vào `CoreApplicationService`, nới trần thời gian thực của test `CalculationSafetyR3Tests` (`1500 ms -> 5000 ms`, giữ nguyên `< 4096 B/cycle`) và truyền đồng hồ đơn điệu tất định `monoClockMs` cho 2 ca kiểm thử chịu tải song song trong `CoreIpcSafetyR3Tests` chống nhiễu I/O đĩa OS, đồng thời **`dotnet publish` lại `repo-core/artifacts/publish`** đạt `Zero-Leak Audit: PASS`.

## 2. Tiêu chí Hoàn thành (`Done Criteria`)
- Unit & integration tests cho `FileTransferService` (Local/USB/SMB isolation, timeout, path traversal/reparse rejection, `10 MB` cap, SHA-256 mismatch, Backup/Restore dry-run/rollback) và `DxfProfileImporter` (`$INSUNITS`, `LINE`/`ARC`/`LWPOLYLINE`, open/self-intersecting rejection) đạt `100% PASS`.
- `scripts/gate_local.ps1 --strict` PASS + dual review `0 BLOCKER / 0 MAJOR`.
