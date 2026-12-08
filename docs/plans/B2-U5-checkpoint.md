# B2-U5 Checkpoint — `repo-hmi` (Renderer `Skia 2D` & `OpenGL 3D` On-Demand cho `RenderSceneDto` + `PB01-B03` Delta D2)

- **Trạng thái:** `COMMITTED_LOCAL` (`R2` — hoàn thành `B2-U5` trên `repo-hmi` nhánh `e2/u5-render-2d3d`, đạt `PASS (0/0/0)` từ cả `brand-spec-reviewer` và `brand-code-reviewer`)
- **Commit Hash (`repo-hmi`, nhánh `e2/u5-render-2d3d`):** `a86f08f30f86f4b3bc3c4371989a37446f935bf5` (`14 files changed, +757 / -6`; `757 <= 800` dòng viết tay)
- **Ngày thực hiện:** 2026-11-23
- **Campaign Grant:** [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) (`APPROVED_BY_USER`: `"ok,chọn A"`)

## 1. Phạm vi Hiện thực (`B2-U5`)
- **Tuân thủ tuyệt đối `NO_CORE_IN_HMI` (`ADR-001`):** `repo-hmi` chỉ tiêu thụ `RenderSceneDto` nhận qua Local IPC (`0` thuật toán va chạm/cơ học nội bộ, `0` chuỗi cấm). `ResolveValidScene()` đối chiếu chặt chẽ `!IsCoreDisconnected`, `!WorkingPart.IsUnnamed`, `!IsPartDirty`, `ActivePartId == WorkingPart.PartId` và `Profile.Kind` trước khi vẽ (`G18-R03`, `G18-R05`, `G38-R04`).
- **Renderer `Skia 2D` (`SkiaScene2DRenderer` & `SkiaScene2DControl`):** Vẽ mặt cắt 6 vai trò (`UPPER_BEAM`, `PUNCH`, `SHEET`, `DIE`, `LOWER_BED`, `BACKGAUGE_FINGER`), 3 mức `CollisionMarkers` (`COLLISION_CRITICAL`, `COLLISION_ADVISORY`, `UNVERIFIED_GEOMETRY`), luôn ghim huy hiệu bắt buộc `SIM_2D_COLLISION_ADVISORY` (kèm nhãn `NO_SCENE` khi thiếu scene hợp lệ), chặn biên tọa độ vật lý `|coord| <= 1_000_000 mm`, và tự co giãn theo viewport thực tế `1280×800`.
- **Renderer `OpenGlControlBase` + `Silk.NET.OpenGL 3D` (`Mesh3DBufferBuilder` & `OpenGlScene3DControl`):**
  - Sinh và cache buffer tam giác từ `ExtrudedMesh3DDto` qua `WeakReference<RenderSceneDto>` với kiểm tra trần ngân sách `GpuResourceBudget` cấp Shell `128 MB` (`134_217_728` bytes) ngay trước khi tam giác hóa.
  - Vẽ on-demand (`OnDemandRenderGate` chỉ kích hoạt khi đổi `RenderSceneRevision`, đổi camera, hoặc trục đang di chuyển với nhịp trần chính xác `<= 30 Hz` / `>= 34 ms`), giải phóng reservation của viewport đang ẩn/đóng, và quản lý handle OpenGL đúng ngữ cảnh (`DeleteGlHandlesInContext` vs `ClearHandlesWithoutContext`).
  - Tự động hạ sạch về chế độ `2D-only` (`GL_CONTEXT_UNAVAILABLE` / `GPU_MEMORY_BUDGET_EXCEEDED`) trên môi trường headless hoặc khi vượt ngân sách GPU mà không crash, đồng thời cho phép phục hồi khỏi `GPU_MEMORY_BUDGET_EXCEEDED` khi giảm tải.
- **Overlay `PB01-B03` Delta D2 (`Pb01Preview2D3DView` & `Pb01Preview2D3DViewModel`):** Chuyển đổi `2D ↔ 3D`, thao tác pan/zoom/orbit cảm ứng & chuột, chặn mở đè khi `PB01` đang có modal/keypad/screen-cleaning, ưu tiên `Escape` cho popup `PB12` trước khi đóng overlay, giữ nút `STOP` tương quan luôn chạm được, và hoàn trả đúng `ReturnTicket` (`FocusElementId = "Pb01_Preview2D3DBtn"`, `G18-R04`).

## 2. Kết quả Kiểm chứng
- **`scripts/gate_local.ps1 --strict`:** **`PASS`** (`114/114` xUnit tests across 4 repos, `30/30` trong `repo-hmi` trên khung `1280×800` qua đủ tổ hợp `VI/EN × SingleY/DualY1Y2`, `0` warnings, `Zero-Leak Audit: PASS` `0` leaks, `0` vi phạm boundary/license).
- **Dual Review (Round 2):** `brand-spec-reviewer` **`PASS (0 BLOCKER / 0 MAJOR / 0 MINOR)`**; `brand-code-reviewer` **`PASS (0 BLOCKER / 0 MAJOR / 0 MINOR)`**.
