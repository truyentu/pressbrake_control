# Plan `B1-U4` — `Pressbrake.Simulation.Geometry` (2D Cross-Section, 3D Extrusion & 2D Collision Advisory)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E1` (`Batch B1`)
- **Repo / Branch:** `repo-core` · `e1/u4-geometry` (từ `e1/u3-calculation`)
- **Risk Tier:** `R2` (Pure C# 2D/3D geometry generation & 2D polygon intersection `SIM_2D_COLLISION_ADVISORY`)
- **Diff Ceiling:** `<= 800` dòng viết tay (không tính `packages.lock.json`)

## 1. Mục tiêu & Ràng buộc Bất biến
1. Khởi tạo `src/Pressbrake.Simulation.Geometry/Pressbrake.Simulation.Geometry.csproj` và `tests/Pressbrake.Simulation.Tests/Pressbrake.Simulation.Tests.csproj` trong `repo-core/Pressbrake.Core.slnx` (`0` phụ thuộc UI/OpenGL/Skia; chỉ phụ thuộc `Pressbrake.Contracts` + `Pressbrake.Domain`).
2. Dựng mặt cắt 2D (`Polygon2DDto`) cho: `UPPER_BEAM`, `PUNCH`, `SHEET` (phôi gập 2 cánh theo góc `alpha` và độ sâu `d` quanh đỉnh cối V), `DIE`, `LOWER_BED`, `BACKGAUGE_FINGER` (`X`, `R`).
3. Dựng lưới đùn 3D (`ExtrudedMesh3DDto`) từ các mặt cắt 2D theo chiều dài cối/bàn máy `BedLengthMm`, chiều dài chấn `BendLengthMm` và vị trí ngón cữ `Z1`, `Z2`.
4. Kiểm tra va chạm đa giác 2D tĩnh/nội suy (`SIM_2D_COLLISION_ADVISORY` — Spec §5.3, `G30-R03`, `G30-R06`):
   - Cài đặt thuật toán giao cắt đoạn thẳng / điểm trong đa giác thuần C# cho các cặp không được phép xuyên cắt (cánh phôi `SHEET` vs thân chày `PUNCH_BODY` / `UPPER_BEAM` / thân ngoài cối `DIE` / `LOWER_BED` / ngón cữ `BACKGAUGE_FINGER`).
   - Trường hợp `GeometryUsable == false` (vd tool DXF nháp) không tuyên bố sạch va chạm mà gắn marker cảnh báo `UNVERIFIED_GEOMETRY` (`G30-R03`).
   - Đóng gói thành `RenderSceneDto` bất biến mang nhãn bắt buộc `RenderSceneDto.RequiredCollisionBadge = "SIM_2D_COLLISION_ADVISORY"`.

## 2. Tiêu chí Hoàn thành (`Done Criteria`)
- TDD RED → GREEN (`100%` xUnit PASS, kiểm đủ ca clear / intersect / tangent-clearance / reverse-orientation / unverified geometry theo `G30-R06`, `0` warnings).
- `Pressbrake.Simulation.Geometry.dll` `0` `.pdb` & `0` path leaks; `scripts/gate_local.ps1 --strict` PASS + dual review `0 BLOCKER / 0 MAJOR`.
