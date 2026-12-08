# Plan `B3-U5` — `repo-hmi` (`STATISTICS`, `SERVICE-LOGS`, `PARAMETERS-QUIT` & Đối chiếu Hình ảnh `28/28` Baselines `C46`)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E3` (`Batch B3` — Khép kín trọn `28/28` UI/Service Baselines)
- **Repo / Branch:** `repo-hmi` · `e3/u5-svc-stats-logs-params-visual` (từ `e3/u4-svc-transfer-backup-info`)
- **Risk Tier:** `R2` (Statistics counters, redacted Service Logs, locked NO_SCHEMA parameters & 2-phase QUIT, 28/28 C46 visual capture)
- **Diff Ceiling:** `<= 800` dòng viết tay mỗi commit (tách `B3-U5a` / `B3-U5b`)

## 1. Mục tiêu & Ràng buộc Bất biến
1. **`STATISTICS` (`STATISTICS-B01` `C43`):** Hiển thị bộ đếm chu trình chấn tổng (`Lifetime`), theo kỳ (`Period`), theo phiên (`Session`), thời lượng chạy/nguồn, cờ cảnh báo phiên dở dang do mất điện (`IncompletePowerLoss`), nút `Reset Period` có xác nhận + nhật ký audit.
2. **`SERVICE-LOGS` (`SERVICE-LOGS-B01` `C44`):** Dành riêng vai trò `Service` (tự đóng/chặn khi hạ quyền hoặc auto-lock `10 phút`); duyệt snapshot theo con trỏ phân trang, lọc mức độ/nguồn, dấu thời gian UTC chuẩn, panel chi tiết đã che thông tin nhạy cảm (`Redacted`), và mở xem ngữ cảnh chỉ đọc từ `PB12`.
3. **`PARAMETERS-QUIT` (`PARAMETERS-QUIT-B01` `C45` — `CP01–CP24` & `QT01–QT16`):**
   - Vùng tham số bộ điều khiển thật khóa cứng ở `SchemaStatus = "NO_SCHEMA"`, tách bạch hoàn toàn trình sửa thử nghiệm `DEMO_EDITOR/1` (chỉ cho `Service` khi `STOPPED`).
   - Luồng `QUIT` 2 pha (`PREPARING_QUIT -> CLOSED_SIM`) kiểm tra máy dừng, liệt kê `DirtyOwners` chưa lưu, xác nhận thoát phiên HMI mà tuyệt đối không tắt hệ điều hành hoặc phát lệnh Stop giả.
4. **Chụp ảnh tự động & Đối chiếu `28/28` Baselines với `C46` + Standalone `%TEMP%` Proof:**
   - Test Avalonia Headless tự động kết xuất PNG `1280×800` cho **toàn bộ `28/28` UI/Service baselines** ở cả `VI` và `EN` vào thư mục gitignored `repo-hmi/artifacts/screenshots/`, xác minh kích thước chuẩn `1280×800`, không trắng trang/cắt chữ, đối chiếu với `docs/approved/*/B*/` (`C46`) và lập bảng đối chiếu ghi nhận trung thực các khác biệt có chủ đích đã duyệt (`Delta D2`, `Delta D4`).

## 2. Tiêu chí Hoàn thành (`Done Criteria`)
- Đạt đủ **`28/28` UI/Service baselines** (+ `GAP18-42-BATCH` = `29/29`), Avalonia Headless tests + chụp ảnh `1280×800` (`VI` & `EN`) + standalone `%TEMP%` build/test proof đạt `100% PASS`.
- `scripts/gate_local.ps1 --strict` PASS + dual review `0 BLOCKER / 0 MAJOR`.
