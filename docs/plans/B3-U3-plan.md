# Plan `B3-U3` — `repo-hmi` (Màn hình Hệ thống `NAV-MENU`, `PB11`, `PB11-P1..P6`, `PB11-CLOCK` & `NI10` Screen Cleaning)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E3` (`Batch B3`)
- **Repo / Branch:** `repo-hmi` · `e3/u3-sys-nav-preferences` (từ `e2/u6-e2e`)
- **Risk Tier:** `R2` (System navigation hub, 6-page Preferences C33/C34, Display Clock offset & 10s monotonic screen cleaning)
- **Diff Ceiling:** `<= 800` dòng viết tay mỗi commit (tách `B3-U3a` / `B3-U3b`)

## 1. Mục tiêu & Ràng buộc Bất biến
1. **`NAV-MENU` (`NAV-MENU-B01` `C14` — `NM01–NM20`):**
   - Menu hệ thống 3 lớp điều hướng đầy đủ tới các đích đã duyệt (`PB01`, `PB02`, `PB05`, `PB06`, `PB07`, `PB09`, `PB10`, `PB11`, `PB12`, `TRANSFER`, `BACKUP-RESTORE`, `INFORMATION`, `STATISTICS`, `SERVICE-LOGS`, `PARAMETERS-QUIT`, `NI10` Screen Cleaning), đồng thời giữ khóa tường minh các cổng mở `NM03/07/10/18/19` theo đúng `FUNCTIONS.json`.
2. **`PB11` (`PB11-B01`) & `PB11-P1..P6` (`B02` `C33`/`C34`):**
   - Khung cha `PB11` điều hướng chuỗi trang `1..6` bằng `Next`/`Previous` (trang 6 chỉ có `Previous`, trả đúng `ReturnTicket` về màn gọi).
   - 6 trang cấu hình `PB11-P1..P6` nối trực tiếp với `HmiLocalizer` (`VI/EN`), `IndexationAids`, `ListAndShortcutConfigStore`, cấu hình đơn vị/hiển thị, đăng nhập/đổi PIN `Operator / Setup / Service` (`FirstBootPinRequired`) và chọn `MachineProfile` (`Service`-only khi `STOPPED`).
3. **`PB11-CLOCK` (`PB11-CLOCK-B02` `C33`) & `NI10` Screen Cleaning:**
   - `PB11-CLOCK` chỉnh độ lệch thời gian hiển thị trên HMI mà tuyệt đối không gọi quyền root/OS để sửa đồng hồ phần cứng RTC.
   - Nút kích hoạt `ScreenCleaningOverlay` (`NI10` đếm ngược đơn điệu `10s` nuốt thao tác chạm thường nhưng giữ nút `STOP` khẩn cấp luôn khả dụng).

## 2. Tiêu chí Hoàn thành (`Done Criteria`)
- Avalonia Headless tests trên khung `1280×800` qua đủ 4 tổ hợp `VI/EN × SingleY/DualY1Y2` đạt `100% PASS`, `0` warnings, `0` chuỗi cấm `NO_CORE_IN_HMI`.
- `scripts/gate_local.ps1 --strict` PASS + dual review `0 BLOCKER / 0 MAJOR`.
