# Plan `B2-U5` — `repo-hmi` (Renderer `Skia 2D` & `OpenGL 3D` On-Demand cho `RenderSceneDto`)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E2` (`Batch B2`)
- **Repo / Branch:** `repo-hmi` · `e2/u5-render-2d3d` (từ `e2/u4-ops-manual-status-messages`)
- **Risk Tier:** `R2` (2D/3D GPU rendering, `128 MB` GPU cache cap, 2D-only fallback & `IDisposable` discipline)
- **Diff Ceiling:** `<= 800` dòng viết tay

## 1. Mục tiêu & Ràng buộc Bất biến
1. Chỉ vẽ `RenderSceneDto` nhận qua IPC (`0` thuật toán hình học/va chạm trong `repo-hmi`, `0` chuỗi cấm `NO_CORE_IN_HMI`).
2. **Renderer `Skia 2D`:** Vẽ mặt cắt `Polygons2D` (`UPPER_BEAM`, `PUNCH`, `SHEET`, `DIE`, `LOWER_BED`, `BACKGAUGE_FINGER`), các `CollisionMarkers` (`COLLISION_CRITICAL`, `COLLISION_ADVISORY`, `UNVERIFIED_GEOMETRY`) và huy hiệu bắt buộc `SIM_2D_COLLISION_ADVISORY`.
3. **Renderer `OpenGlControlBase` + `Silk.NET.OpenGL 3D`:**
   - Sinh buffer tam giác từ `ExtrudedMesh3DDto` của `RenderSceneDto` với trần bộ nhớ GPU nghiêm ngặt `MaxGpuResourceSizeBytes = 128 * 1024 * 1024` (`128 MB`), xoay/phóng camera on-demand (chỉ vẽ lại khi `RenderSceneRevision` đổi, camera đổi, hoặc trục đang chạy `<= 30 Hz`), giải phóng sạch buffer OpenGL qua `OnOpenGlDeinit` / `IDisposable`.
   - **Tự động hạ về `2D-only`:** Khi môi trường headless / máy thiếu OpenGL context hoặc lỗi khởi tạo GL, tự động chuyển sạch sang chế độ `2D-only` kèm thông báo trạng thái rõ ràng, tuyệt đối không crash!
4. **Overlay `PB01-B03` Delta D2:** Chuyển đổi `2D ↔ 3D` và nút Đóng trả đúng `ReturnTicket` / caller context (`G18-R04`).

## 2. Tiêu chí Hoàn thành (`Done Criteria`)
- Avalonia Headless + unit tests kiểm chứng vẽ `Skia 2D` ra bitmap thực, sinh/giải phóng mesh 3D trong trần `128 MB`, cơ chế tự hạ về `2D-only` khi thiếu GL context, và overlay trả đúng caller context (`100%` PASS, `0` warnings).
- `scripts/gate_local.ps1 --strict` PASS + dual review `0 BLOCKER / 0 MAJOR`.
