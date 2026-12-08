# Checkpoint `B3-U4` — `repo-hmi` (Màn hình Dịch vụ `TRANSFER`, `BACKUP-RESTORE` & `INFORMATION`)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E3` (`Batch B3` — Unit `17/19` hoàn tất; đạt `25/28` UI/Service baselines)
- **Repo / Branch:** `repo-hmi` · `e3/u4-svc-transfer-backup-info`
- **Risk Tier:** `R2`
- **Commits:**
  - `B3-U4a`: `88a7bb0f740b433bbe5e16e85544d5cf53b635bd` (product diff `742 <= 800` dòng — `TRANSFER` `C40` `TR01–TR34`, `INFORMATION` `C42` `IF01–IF24`, `MockIpcServer` & Cross-Process E2E cho Transfer/DXF/SystemGetInfo)
  - `B3-U4b`: `464e488d04932545ad47acdb142aa83d54e78789` (product diff `549 <= 800` dòng — `BACKUP-RESTORE` `C41` `BR01–BR32`, `MockIpcServer` & Multi-Boot Restore/Verify/Rollback E2E)

## 1. Thành phần đã hoàn thiện & Kiểm chứng
1. **`TRANSFER` (`TRANSFER-B01` `C40` — `TR01–TR34`):**
   - Duyệt 3 vùng cô lập `NC`/`USB`/`SMB_LAN2` (`0` host path), phân quyền `Operator` (export & import program-only khi phụ thuộc khớp chính xác snapshot) vs `Setup`/`Service`, kiểm `PB_TRANSFER_FIXTURE/1` SHA-256, xử lý xung đột từng mục `Skip`/`Rename` (giữ raw buffer)/`Overwrite`, nhập nháp `.dxf` khép kín (`GeometryUsable = false`), chặn nhóm restricted, `Import != Load` và bảo toàn caller `ReturnTicket`.
2. **`INFORMATION` (`INFORMATION-B01` `C42` — `IF01–IF24`):**
   - Chỉ đọc tuyệt đối, hiển thị đầy đủ 20 trường theo 4 nhóm provider độc lập (`APPLICATION`, `DEFINITION`, `CONTROLLER`, `PLATFORM`) kèm ma trận capabilities (`SIM_ONLY`, `ESTIMATED_ADVISORY`, `SIM_2D_COLLISION_ADVISORY`, `NO_SCHEMA`, `cap3d = false`), TTL `1,000 ms` vs `10,000 ms`, `DiskProtection = UNAVAILABLE`, bí danh `"machine-data://DEMO/config"` chỉ cho `Service`, popup chi tiết provenance từng dòng, và hủy đọc trễ qua `_abandonedGen` không làm đứt kênh IPC.
3. **`BACKUP-RESTORE` (`BACKUP-RESTORE-B01` `C41` — `BR01–BR32`):**
   - Tách bạch hoàn toàn gói cấu hình máy `PB_CONFIG_BACKUP_FIXTURE/1` khỏi parts/tools/schema controller thật; thực thi chặt chuỗi `DryRun` -> `SavePreimage` (`ProtectedCopy = true`) -> xác nhận `MachineId` + scope -> `ApplyRestore` (`PENDING_RESTART / UNVERIFIED`) -> Reboot sang `BootId` mới (`VERIFY_REQUIRED`, `MachineReady = false`, `ValidationRequired = true`) -> `PostVerify` (`VERIFIED_SIM`) và `Rollback`.
4. **Bằng chứng Kiểm chứng:**
   - `scripts/gate_local.ps1 --strict`: **`PASS`** (`43/43` xUnit/Headless PASS trong `repo-hmi`, `142/142` toàn workspace, `0` warnings, `0` vi phạm `NO_CORE_IN_HMI`, `Zero-Leak Audit: PASS`).
   - E2E xuyên tiến trình với `Pressbrake.Core` thật (`PRESSBRAKE_CORE_BINARY`): **`5/5` PASS**.
   - Dual Review (`B3-U4a` Round 2 & `B3-U4b` Round 1): `brand-spec-reviewer` **`PASS (0 BLOCKER / 0 MAJOR)`** · `brand-code-reviewer` **`PASS (0 BLOCKER / 0 MAJOR)`**.
