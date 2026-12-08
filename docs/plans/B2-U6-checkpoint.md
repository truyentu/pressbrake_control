# B2-U6 Checkpoint — `repo-hmi` (Kiểm thử Tích hợp Đa tiến trình qua `PRESSBRAKE_CORE_BINARY` & Standalone Proof — Khép kín Milestone `E2`)

- **Trạng thái:** `COMMITTED_LOCAL` (`R2` — hoàn thành `B2-U6` trên `repo-hmi` nhánh `e2/u6-e2e`, khép kín trọn vẹn **Milestone `E2` / `Batch B2`**; đạt `PASS (0/0/0)` từ cả `brand-spec-reviewer` và `brand-code-reviewer`)
- **Commit Hash (`repo-hmi`, nhánh `e2/u6-e2e`):** `13939eaa45a1cc583b79d18715f9c27557bd4b0b` (`2 files changed, +388 / -2`; `388 <= 800` dòng viết tay)
- **Ngày thực hiện:** 2026-11-23
- **Campaign Grant:** [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) (`APPROVED_BY_USER`: `"ok,chọn A"`)

## 1. Phạm vi Hiện thực (`B2-U6`)
- **Tuân thủ tuyệt đối `NO_CORE_IN_HMI` & `delete_files = false`:** `0` chuỗi cấm trong toàn bộ `repo-hmi`, `0` thao tác xóa tệp/thư mục. `E2EDaemonInstance` đọc biến môi trường `PRESSBRAKE_CORE_BINARY` (fail-fast `FileNotFoundException` nếu đường dẫn cấu hình không tồn tại, xả an toàn `stdout`/`stderr` qua `DrainSafeAsync`, chờ banner `PRESSBRAKE_CORE_READY`, và đóng sạch cây tiến trình giải phóng khóa SQLite WAL khi reboot).
- **Lưu trữ bền vững nguyên tử cho `MockIpcServer`:** Bổ sung `persistenceFilePath` tùy chọn ghi qua tệp tạm `.tmp` + `File.Move(..., overwrite: true)` và khôi phục `SnapshotRevision + 1` kèm `CurrentBootId` mới để mô phỏng trung thực hành vi `BootRestore` khi test độc lập không có `repo-core`.
- **Kịch bản E2E Trọn Vòng (`CrossProcessE2EIntegrationTests`) trên cả `SingleY` (`Y`) & `DualY1Y2` (`Y1Y2`) + `VI/EN`:**
  1. Bắt tay nhận lease qua OS NamedPipe / UnixDomainSocket thực (tách `(pipe1, sock1)` và `(pipe2, sock2)` trên cùng `dbPath` chống `EADDRINUSE` trên Linux mà không cần `File.Delete`).
  2. Tạo và lưu chương trình `"E2E-PART-01"` qua `PB01 -> PB05 -> PB06 -> PB07 -> TouchKeypad -> SavePart`, kiểm chứng `CalculatedSim`, `ESTIMATED_ADVISORY`, `CrowningMm == null` và `SIM_2D_COLLISION_ADVISORY`.
  3. Mở overlay `PB01-PREVIEW-2D3D`, render pixel `Skia 2D` thực & sinh lưới tam giác `3D` trong trần `128 MB`, đóng trả về `PB01`.
  4. Chạy chu trình chấn mô phỏng `SetPedal(DownBend) -> StartCycle -> 4× Heartbeat -> Completed`, xác minh tăng `Statistics.LifetimeBends == 1`.
  5. Nhập góc đo `92.0°` trên `PB08` và áp bù góc (`ApplyAngleCorrection`), xác minh `DepthCorrectionMm > 0`, `AngleCorrectionDeg == -2.0`, chặn replay `DUPLICATE_OBSERVATION_ID`.
  6. Dừng `daemon1` (HMI bật `CORE_DISCONNECTED`), khởi động `daemon2` trên **cùng tệp SQLite `state.db`**, bắt tay lại với `CurrentBootId` mới và xác minh bảo toàn đầy đủ `"E2E-PART-01"`, `LanguageCode == "EN"`, `CurrentScene`, `LifetimeBends == 1`, chặn `DUPLICATE_OBSERVATION_ID`, cùng sự hiện diện trực tiếp của bản ghi `Origin = "SIM_DEMO"` (`PB_FLYWHEEL/1`, `APPLIED`) trong cả `MockFlywheelRecords` lẫn tệp SQLite `.db`/`.db-wal` thực tế.

## 2. Kết quả Kiểm chứng Đóng Milestone `E2`
- **`scripts/gate_local.ps1 --strict`:** **`PASS`** (`116/116` xUnit tests across 4 repos: `23` contracts + `10` hardware + `51` core + `32` hmi; `0` warnings; `Zero-Leak Audit: PASS` `0` leaks).
- **Cross-Process E2E với `Pressbrake.Core.exe` thực (`PRESSBRAKE_CORE_BINARY`):** **`PASS`** (`2/2` tests, `8 s`).
- **Standalone Outsource `%TEMP%` Proof (`pb-b2u6-r2-standalone-f70a51b8`, chỉ gồm `.local-nuget` + `repo-hmi`, `0` `repo-core` & `0` `repo-hardware`):** `dotnet restore --locked-mode` + `dotnet test -c Release --no-restore -p:TreatWarningsAsErrors=true` đạt **`32/32 PASS` (`0` warnings)**.
- **Dual Review (Round 2):** `brand-spec-reviewer` **`PASS (0 BLOCKER / 0 MAJOR / 0 MINOR)`**; `brand-code-reviewer` **`PASS (0 BLOCKER / 0 MAJOR / 0 MINOR)`**.
