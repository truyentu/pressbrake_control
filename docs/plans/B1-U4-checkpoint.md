# B1-U4 Checkpoint — `repo-core` (`Pressbrake.Simulation.Geometry` — 2D/3D Geometry & 2D Collision Advisory)

- **Trạng thái:** `COMMITTED_LOCAL` (`R2` — `brand-spec-reviewer` Round 2 `PASS` `0/0/0` & `brand-code-reviewer` Round 2 `PASS` `0/0/0`)
- **Commit Hash (`repo-core`, `e1/u4-geometry`):** `c2b87838befe94a0433e1e583532982ee6c4b4db` (parent `B1-U3b` `437dcdacd1c89f8423e7f059f606055ab2bbb825`)
- **Ngày thực hiện:** 2026-11-22
- **Campaign Grant:** [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) (`APPROVED_BY_USER`: `"ok,chọn A"`)

## 1. Files Staged & Committed (`8 files, +853`; `718 <= 800` dòng viết tay, `135` dòng lockfiles)
1. `repo-core/Pressbrake.Core.slnx` (`+2` dòng đăng ký `Pressbrake.Simulation.Geometry` & `Pressbrake.Simulation.Tests`)
2. `repo-core/src/Pressbrake.Simulation.Geometry/Pressbrake.Simulation.Geometry.csproj` (`Pressbrake.Contracts 1.1.0` + `Pressbrake.Domain`, `0` phụ thuộc UI/Skia/OpenGL)
3. `repo-core/src/Pressbrake.Simulation.Geometry/PolygonCollision2D.cs` (`TrySegmentIntersection` bắt cả góc cắt cực nhỏ lệch tâm + chống tràn `Hypot` đến `1e160`, `IsPointStrictlyInsidePolygon` Ray-Casting chuẩn hóa thứ tự `(low, high)` qua đỉnh lõm, `FindPolygonCollision` kèm `HasInteriorSlabWitness` bắt 100% đa giác trùng khít / lọt trọn không cắt cạnh)
4. `repo-core/src/Pressbrake.Simulation.Geometry/SimulationSceneBuilder.cs` (dựng đủ 6 đa giác mặt cắt 2D `UPPER_BEAM`, `PUNCH`, `SHEET`, `DIE`, `LOWER_BED`, `BACKGAUGE_FINGER`, đùn lưới 3D `ExtrudedMesh3DDto`, kiểm trực tiếp đủ `13/13` cặp cơ khí không vùng mù, cổng `UNVERIFIED_GEOMETRY` khi `GeometryUsable == false`, xuất `RenderSceneDto` mang nhãn `SIM_2D_COLLISION_ADVISORY`)
5. `repo-core/tests/Pressbrake.Simulation.Tests/Pressbrake.Simulation.Tests.csproj` & `SimulationGeometryTests.cs` (`6/6` oracle test suites hai chiều)
6. `packages.lock.json` (`src` & `tests`)

## 2. Kết quả Kiểm chứng (`TDD RED -> GREEN`, `gate_local.ps1 --strict` & Dual Review)
- **TDD RED (Round 1 & Round 2):** Lỗi compile `CS0234/CS0246` ở Round 1 và 3 ca fail đúng kỳ vọng ở Round 2 trước khi sửa `src/`.
- **TDD GREEN:** `dotnet build -c Release -p:TreatWarningsAsErrors=true` (`0` warnings), `dotnet test -c Release` **`6/6` Simulation + `11/11` Calculation + `12/12` Domain = `29/29 PASS`** (`0` `.pdb`, `0` path leaks trong `Pressbrake.Simulation.Geometry.dll`).
- **`scripts/gate_local.ps1 --strict`:** **`PASS`** (`64/64` tests across 4 repos, `29/29` baselines, `13/13` checksums, `0` leaks).
- **`brand-spec-reviewer` (Round 2):** **`PASS`** (`0 BLOCKER / 0 MAJOR / 0 MINOR`).
- **`brand-code-reviewer` (Round 2):** **`PASS`** (`0 BLOCKER / 0 MAJOR / 0 MINOR`).
