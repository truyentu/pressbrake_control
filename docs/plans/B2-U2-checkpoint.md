# B2-U2 Checkpoint — `repo-hmi` (Màn hình Vận hành `PB01`, `PB02`, `PB02-PART-MENU`, `PB03`, `PB04` & Headless Tests)

- **Trạng thái:** `COMMITTED_LOCAL` (`R2` — hoàn thành trọn vẹn 5/5 baseline của **`B2-U2`** trên `repo-hmi` nhánh `e2/u2-ops-programs-bends`; cả `B2-U2a` và `B2-U2b` đều đạt `PASS` từ `brand-spec-reviewer` và `brand-code-reviewer`)
- **Commit Hashes (`repo-hmi`, nhánh `e2/u2-ops-programs-bends`):**
  - `B2-U2a`: `580fbec2292edfac18640dacabb48ceec63347bc` (`11 files, +773 / -13`; `773 <= 800` dòng viết tay — `PB01`, `PB02-PART-MENU`, `PB02`)
  - `B2-U2b`: `9256a711f953409af292a72930fcafa13bc3b057` (`12 files, +769 / -47`; `769 <= 800` dòng viết tay — `PB03`, `PB04`, `ListAndShortcutConfigStore`)
- **Ngày thực hiện:** 2026-11-22
- **Campaign Grant:** [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) (`APPROVED_BY_USER`: `"ok,chọn A"`)

## 1. Phạm vi Hiện thực (`B2-U2a` + `B2-U2b`)
- **`PB01` (`PB01-B03` Mainpage Numerical):** Đủ 4 luồng bắt buộc (`Part → PB02-PART-MENU`, `Next/Add` tách popup `Step 1/N` & ẩn `Previous` ở bước 1, xoay `Material` tại chỗ trên danh mục thật `A10`, keypad `Thickness` khóa Copy `A11`), `A08` vs `A09` (`AUTO/SEMI`), cột dẫn xuất chỉ đọc `Y` (`SingleY` ẩn `Y2`) / `Y1–Y2` (`DualY1Y2`), huy hiệu lực `ESTIMATED_ADVISORY` (delta D4), `Crowning = NOT_APPLICABLE`, nút `PB01-PREVIEW-2D3D` (delta D2), khóa chỉnh sửa cấu trúc bước nhóm `STEP-*`, và giữ khóa các nút OEM chưa map (`F1–F4`, `Up`, `Page More`, `USB_UNAVAILABLE`).
- **`PB02-PART-MENU` (`B01`) & `PB02` (`PB02-B02` Programs + Child File Management):** `Save` / `Save As` ghi IPC thật kèm xác nhận ghi đè `PF14` & nối tiếp `DirtyGuardSaveAsync` (`PF19`); đúng thứ tự `PF01 → PF05 → PF20` (vào `PB02` giữ dirty, kiểm ứng viên `Load` trước rồi qua Dirty Guard & quay sạch về `PB01`); sắp xếp `M29`, xóa thư mục rỗng `M30`, 2 vùng `Export / Import / Move` (`Import != Load`, chặn `OVERWRITE` lên part đang mở & bản nháp `DXF`), và `ImportDxfDraft` (`GeometryUsable = false`).
- **`PB03` (`PB03-B03` Bend List) & `ListAndShortcutConfigStore` (`PB11-P5/P6`):** Cấu hình `<= 3` column views (`2..12` cột, `Index` đầu tiên, quarantine lệch profile) + `<= 3` bộ nút Numerical (`<= 6` shortcuts + 4 anchors bất biến), nhớ `LastViewId`/scroll trong RAM không làm dirty part (`GF06`), chọn dòng theo `BendId` chỉ đọc (`BL09`), `Insert/Delete/Reorder` qua preview ticket (chặn xóa bước cuối `BL13`), `UndoLastListMutation` an toàn một bước (`GF05`), cột `Force` đơn vị `kN (ESTIMATED_ADVISORY)`, và dải chi tiết bù chỉ đọc `GF09`.
- **`PB04` (`PB04-B02` Bending Attributes):** Hiển thị `"—"` & khóa mở keypad khi tắt `BendLength/RearRetract/Opening/Dwell` (`PA06/11/25/29`); scoped invalidation `GF10` & subset copy `GF11`; keypad `ForceOverride` + `CopyManualForceOverride` nguyên tử (`PA52`); Counter 4 chế độ giữ dedup FIFO `<= 512` qua `ResetCounter` (`PA54`) + `BendCounter` độc lập chương trình (`PA36/55`); `Step/Expand` đúng công thức dây cung $2 r_n \sin(\delta/2)$ (`M05`), hỗ trợ sentinel `99`, chặn `"MODEL_MISSING"` (`PA19`), và xác nhận bỏ sửa khi `CollapseStepGroup` (`PA21/56`).

## 2. Kết quả Kiểm chứng
- **`scripts/gate_local.ps1 --strict`:** **`PASS`** (`100/100` xUnit tests across 4 repos, `16/16` trong `repo-hmi` trên khung `1280×800` qua đủ tổ hợp `VI/EN × SingleY/DualY1Y2`, `0` warnings, `Zero-Leak Audit: PASS` `0` leaks, `0` chuỗi cấm `NO_CORE_IN_HMI`).
- **Dual Review:** `B2-U2a` đạt Spec `PASS (0/0/1)` & Code `PASS (0/0/0)`; `B2-U2b` đạt Spec `PASS (0/0/1)` & Code `PASS (0/0/0)`.
