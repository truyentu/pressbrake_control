# Plan `B2-U2` — `repo-hmi` (Màn hình Vận hành `PB01`, `PB02`, `PB02-PART-MENU`, `PB03`, `PB04` & Headless Tests)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E2` (`Batch B2`)
- **Repo / Branch:** `repo-hmi` · `e2/u2-ops-programs-bends` (từ `e2/u1-shell-ipc`)
- **Risk Tier:** `R2` (5 operational baselines at `1280×800`, VI/EN, `Y` & `Y1–Y2`)
- **Diff Ceiling:** `<= 800` dòng viết tay mỗi commit (được phép tách `B2-U2a` `PB01 + PB02 + PB02-PART-MENU` và `B2-U2b` `PB03 + PB04` để giữ dưới trần `800` dòng)

## 1. Mục tiêu & Ràng buộc Bất biến
1. Bám sát đặc tả đã duyệt trong `docs/approved/{PB01/B03, PB02/B02, PB02-PART-MENU/B01, PB03/B03, PB04/B02}/{SPEC.md, FUNCTIONS.json}`:
   - **`PB01` (`PB01-B03`):** Mainpage Numerical `1280×800`, bốn luồng bắt buộc (`Part → PB02-PART-MENU`, `Next/Add → đổi/thêm bước`, `Material → chọn tại chỗ`, `Thickness → keypad đúng field`), `A08/A09` chooser `AUTO/SEMI`, hiển thị lực `ESTIMATED_ADVISORY` (delta D4), `Crowning` ẩn/`NOT_APPLICABLE`, nút mở preview 2D/3D (delta D2), các nút OEM chưa map (`F1–F4`, `Up`, `Page More`, `Finger Catalogue`) giữ khóa kèm giải thích.
   - **`PB02` (`PB02-B02`) & `PB02-PART-MENU` (`B01`):** Danh sách chương trình, File Management subset (`Load`, `New` có dirty guard, `Save`, `Save As`, `Delete`, `Sort`/`Empty Folder` M29/M30, `Import/Export/Move` multi-select, `DXF` draft entry).
   - **`PB03` (`PB03-B03`):** Bend List cấu hình cột/nút tích hợp từ `PB11-P5/P6`, thêm/xóa/chép bước chấn theo `BendId`, giữ chọn sống sót gần nhất khi xóa.
   - **`PB04` (`PB04-B02`):** Attributes (`Force` `ESTIMATED_ADVISORY`, `Crowning` `NOT_APPLICABLE`, `Counter`, `Step/Expand` `UNIFORM_CIRCULAR` & sentinel `99`, `Opening`, `Speed`, `Dwell`).
2. Hỗ trợ đầy đủ cả 2 ngôn ngữ `VI / EN` và cả 2 profile `Y` (`SingleY`) / `Y1–Y2` (`DualY1Y2`); `0` chuỗi cấm `NO_CORE_IN_HMI`.

## 2. Tiêu chí Hoàn thành (`Done Criteria`)
- Avalonia Headless xUnit tests kiểm chứng render `1280×800` + tương tác `VI/EN × Y/Y1Y2` cho đủ 5 baseline (`100%` PASS, `0` warnings).
- `scripts/gate_local.ps1 --strict` PASS + dual review `0 BLOCKER / 0 MAJOR`.
