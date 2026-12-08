# Plan `B3-U2` — `repo-core` (`AuthService` PBKDF2 First-Boot PIN, `MachineProfile` Switch, `EventCursorService` & `PARAMETERS-QUIT` — **`R3`**)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E3` (`Batch B3`)
- **Repo / Branch:** `repo-core` · `e3/u2-auth-profile-quit` (từ `e3/u1-transfer-dxf`)
- **Risk Tier:** **`R3`** (Security/Auth PBKDF2, Machine Profile `Y ↔ Y1–Y2` revalidation, 2-phase `QUIT` & Safety Gate — bắt buộc 4 nhóm test safety + gắn cờ `COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW`)
- **Diff Ceiling:** `<= 800` dòng viết tay mỗi commit (tách `B3-U2a` / `B3-U2b` nếu cần)

## 1. Mục tiêu & Ràng buộc Bất biến
1. **`AuthService` 3 Cấp & First-Boot PIN (`GAP14`, `Spec v2.1 §5.5`):**
   - `Operator` mặc định không khóa vận hành thường ngày; `Setup` mở bằng PIN kèm tự khóa theo đồng hồ đơn điệu sau `10 phút` không tương tác (`600_000 ms`); `Service` yêu cầu PIN + key token băm `PBKDF2-SHA256` (`>= 100_000` vòng lặp + muối ngẫu nhiên CSPRNG, so sánh `CryptographicOperations.FixedTimeEquals`).
   - Hỗ trợ luồng khởi tạo PIN lần đầu (`FirstBootPinRequired = true`) không hardcode mật khẩu sản xuất; mọi seed phục vụ test tự động phải đi qua cờ tường minh `DEV_SEED_ONLY`.
2. **Đổi `MachineProfile` (`SingleY ↔ DualY1Y2` — `G18-R03`, `G39`):**
   - Chỉ cho phép vai trò `Service` thực hiện khi máy xác nhận `STOPPED`, `0` thao tác đang mở và `0` dirty owner; tăng `ProfileRevision`, lưu bền SQLite, hủy hiệu lực kết quả tính toán cũ (`ValidationRequired = true` bắt buộc tính lại chương trình) và cập nhật `SessionBinding.Profile`.
3. **`EventCursorService` (`STATISTICS` `C43` & `SERVICE-LOGS` `C44`):**
   - Quản lý bộ đếm `STATISTICS` (lifetime/period/session bends, giờ chạy, cờ gián đoạn mất điện, nhật ký reset kỳ) và con trỏ truy vấn nhật ký chẩn đoán `SERVICE-LOGS` chỉ dành cho `Service` kèm cơ chế che thông tin nhạy cảm (`Redacted = true`) và lọc theo mức độ/thời gian UTC.
4. **`PARAMETERS-QUIT` (`C45` `CP01–CP24` & `QT01–QT16`):**
   - Giữ cứng tham số bộ điều khiển thật ở `SchemaStatus = "NO_SCHEMA"` (chỉ đọc/khóa), tách vùng thử nghiệm `DEMO_EDITOR/1` cô lập.
   - Quy trình `QUIT` 2 pha (`PrepareQuit` kiểm tra `STOPPED` + danh sách `DirtyOwners` -> `ConfirmQuit` chuyển `QuitPhase = "CLOSED_SIM"`) đóng sạch phiên ứng dụng HMI mà tuyệt đối không tắt OS hay phát lệnh dừng giả.
5. **Bắt buộc `R3` Safety Verification & Re-Publish:**
   - Đủ **4 nhóm test safety (`Unit / Property / Fuzz / Timing-Resource`)** và **`dotnet publish` lại `repo-core/artifacts/publish`** đạt `0` leaks.

## 2. Tiêu chí Hoàn thành (`Done Criteria`)
- Toàn bộ tests của `repo-core` (bao gồm 4 nhóm test safety `R3`) đạt `100% PASS`, `0` warnings.
- `scripts/gate_local.ps1 --strict` PASS + dual review `0 BLOCKER / 0 MAJOR` + gắn cờ `COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW`.
