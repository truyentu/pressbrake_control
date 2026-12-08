# Plan `B3-U4` — `repo-hmi` (Màn hình Dịch vụ `TRANSFER`, `BACKUP-RESTORE` & `INFORMATION`)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E3` (`Batch B3`)
- **Repo / Branch:** `repo-hmi` · `e3/u4-svc-transfer-backup-info` (từ `e3/u3-sys-nav-preferences`)
- **Risk Tier:** `R2` (Isolated USB/SMB/DXF transfer UI, Service backup/restore dry-run/rollback UI & provenance Information UI)
- **Diff Ceiling:** `<= 800` dòng viết tay mỗi commit (tách `B3-U4a` / `B3-U4b` nếu cần)

## 1. Mục tiêu & Ràng buộc Bất biến
1. **Cập nhật `MockIpcServer` đồng bộ hợp đồng IPC Chặng `E3`:** Hỗ trợ đầy đủ các lệnh giả lập cho `Transfer`, `DxfImport`, `BackupRestore`, `Auth`, `SwitchProfile`, `Statistics`, `ServiceLogs` và `ParametersQuit` để `repo-hmi` tiếp tục build/test độc lập 100% không cần `repo-core`.
2. **`TRANSFER` (`TRANSFER-B01` `C40`):**
   - Duyệt vùng cô lập `Local / Usb / SmbLan2`, kiểm tra manifest + SHA-256, đối chiếu phụ thuộc thư viện chày/cối/vật liệu, xử lý xung đột tên/revision, báo cáo kết quả từng phần/rollback, và luồng nhập nháp `.dxf` (`GeometryUsable = false` cho đến khi hoàn tất thông số trên `PB05`/`PB06`).
3. **`BACKUP-RESTORE` (`BACKUP-RESTORE-B01` `C41`):**
   - Giới hạn quyền `Service` + máy `STOPPED`; hiển thị ràng buộc `MachineId`/`Profile`, trạng thái tin cậy chữ ký/SHA-256, chạy bắt buộc `DryRun` trước `ApplyRestore`, hiển thị preimage/rollback, cờ `RestartRequired` và kết quả `PostVerify`; giữ rõ biên giới gói cấu hình DEMO khác với controller parameter schema.
4. **`INFORMATION` (`INFORMATION-B01` `C42`):**
   - Hiển thị chỉ đọc phiên bản phần mềm/giao thức, `MachineId`, `BootId`, ma trận capabilities (`SIM_ONLY`, `ESTIMATED_ADVISORY`, `SIM_2D_COLLISION_ADVISORY`, `NO_SCHEMA`), provenance dữ liệu hiệu chuẩn, chất lượng kênh truyền, nút làm mới (`Refresh`), xem chi tiết và hoàn trả `ReturnTicket` về màn gọi.

## 2. Tiêu chí Hoàn thành (`Done Criteria`)
- Avalonia Headless tests trên khung `1280×800` qua đủ 4 tổ hợp `VI/EN × SingleY/DualY1Y2` đạt `100% PASS`, `0` warnings, `0` chuỗi cấm `NO_CORE_IN_HMI`.
- `scripts/gate_local.ps1 --strict` PASS + dual review `0 BLOCKER / 0 MAJOR`.
