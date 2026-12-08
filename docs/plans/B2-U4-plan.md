# Plan `B2-U4` — `repo-hmi` (Màn hình Vận hành `PB09`, `PB10`, `PB12` & Headless Tests)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E2` (`Batch B2`)
- **Repo / Branch:** `repo-hmi` · `e2/u4-ops-manual-status-messages` (từ `e2/u3-ops-tooling-materials-corr`)
- **Risk Tier:** `R2` (3 operational baselines at `1280×800`, VI/EN, `Y` & `Y1–Y2` — khép đủ 13/13 baseline vận hành cốt lõi)
- **Diff Ceiling:** `<= 800` dòng viết tay

## 1. Mục tiêu & Ràng buộc Bất biến
1. Bám sát đặc tả đã duyệt trong `docs/approved/{PB09/B04, PB10/B02, PB12/B02}/{SPEC.md, FUNCTIONS.json}`:
   - **`PB09` (`PB09-B04` Manual Movement):** Vận hành dầm theo nhóm `P13` (`Y_GROUP`), khóa jog riêng lẻ `Y1`/`Y2`, hiển thị các slot thiếu capability ở chế độ mờ/chỉ đọc, nút `MF16` mở Menu, Stop ưu tiên.
   - **`PB10` (`PB10-B02` Machine Status):** Hiển thị tách biệt vị trí lệnh `CommandMm` vs `EncoderMm` và chất lượng kênh (`VALID_SIM` / `UNMAPPED` ở `SingleY`), trạng thái bàn đạp/STO/heartbeat/skew, giữ khóa các kênh `Trace`/`24V`/`Analog` chưa map phần cứng.
   - **`PB12` (`PB12-B02` Messages):** Dải cảnh báo + trang danh sách/chi tiết/lịch sử cảnh báo (`MS01–MS42`), tách rõ `ACK` khỏi `source-clear` / `Reset` (không tự bật `MachineReady` khi bấm `ACK`), điều hướng về caller context.
2. Song ngữ `VI / EN`, cả 2 profile `Y` và `Y1–Y2`, `0` chuỗi cấm `NO_CORE_IN_HMI`.

## 2. Tiêu chí Hoàn thành (`Done Criteria`)
- Avalonia Headless xUnit tests kiểm chứng `1280×800` + tương tác `VI/EN × Y/Y1Y2` cho `PB09`, `PB10`, `PB12` (`100%` PASS, `0` warnings).
- `scripts/gate_local.ps1 --strict` PASS + dual review `0 BLOCKER / 0 MAJOR`.
