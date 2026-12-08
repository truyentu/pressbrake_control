# Plan `B2-U3` — `repo-hmi` (Màn hình Vận hành `PB05`, `PB06`, `PB07`, `PB07-CUSTOM`, `PB08` & Headless Tests)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E2` (`Batch B2`)
- **Repo / Branch:** `repo-hmi` · `e2/u3-ops-tooling-materials-corr` (từ `e2/u2-ops-programs-bends`)
- **Risk Tier:** `R2` (5 operational baselines at `1280×800`, VI/EN, `Y` & `Y1–Y2`)
- **Diff Ceiling:** `<= 800` dòng viết tay mỗi commit (được phép tách sub-unit nếu cần)

## 1. Mục tiêu & Ràng buộc Bất biến
1. Bám sát đặc tả đã duyệt trong `docs/approved/{PB05/B04, PB06/B03, PB07/B02, PB07-CUSTOM/B02, PB08/B01}/{SPEC.md, FUNCTIONS.json}`:
   - **`PB05` (`PB05-B04` Punches) & `PB06` (`PB06-B03` Dies):** Quản lý danh sách chày/cối, chi tiết hình học & tải `MaxLoadTonPerMeter` (`null` hiển thị `TOOL_LIMIT_UNKNOWN`), dirty guard, Replace nguyên tử theo phạm vi (`PC40/41`, `PD48/49`), bản nháp DXF `GeometryUsable = false` khóa chọn sản xuất.
   - **`PB07` (`PB07-B02` Materials) & `PB07-CUSTOM` (`PB07-CUSTOM-B02`):** Bảng vật liệu, bảo vệ vật liệu mặc định hệ thống, nhân bản sang Custom, chỉnh sửa UTS/E/KFactor, lưu theo revision.
   - **`PB08` (`PB08-B01` Corrections):** Sáu luồng hiệu chỉnh sau chấn (`CR01–CR20`), Preview/Apply 1 lần theo `ObservationId`, Reset giữ provenance, Copy sang các bước đích khác (`CR15`), tách bù chung (`CENTER`) với bù 2 phía (`Y1/Y2` trên profile `DualY1Y2`), giữ khóa `CR11` bù chiều dày.
2. Song ngữ `VI / EN`, cả 2 profile `Y` và `Y1–Y2`, `0` chuỗi cấm `NO_CORE_IN_HMI`.

## 2. Tiêu chí Hoàn thành (`Done Criteria`)
- Avalonia Headless xUnit tests kiểm chứng `1280×800` + tương tác `VI/EN × Y/Y1Y2` cho đủ 5 baseline (`100%` PASS, `0` warnings).
- `scripts/gate_local.ps1 --strict` PASS + dual review `0 BLOCKER / 0 MAJOR`.
