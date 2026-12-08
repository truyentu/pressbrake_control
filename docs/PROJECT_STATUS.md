# Trạng thái dự án controller máy chấn CNC servo điện

## Checkpoint hiện hành — Hoàn tất Chặng D (`TOOLING-U7`: Hệ sinh thái 28+ Dao/Cối SQLite Amada-Promecam / Wila, 2D→3D/STL, `Holder`/`Die Riser`/Multi-Setup & `Tool Picker` Live — `365/365` xUnit `PASS`)

07/12/2026. Hoàn tất trọn vẹn **Chặng D (`TOOLING-U7`)** trên cả 3 kho mã nguồn (`repo-contracts`, `repo-core`, `repo-hmi`) theo đặc tả [kb/08-amada-tooling-holders-special-dies.md](step-sheet-metal-papers/kb/08-amada-tooling-holders-special-dies.md) và bộ seed chuẩn [amada_euro_catalog_seed.json](step-sheet-metal-papers/kb/amada_euro_catalog_seed.json) (`28` dao/cối + `3` bầu kẹp + `4` đế nâng, `hardware_authorized = false`, `0` phụ thuộc `LGPL-2.1` trong `.NET 10`, `0` chạm 13 file `lock_rules`):

- **Kho tri thức & Oracle `Topic 08` (`bc52ae4240c4`):** Đã chuẩn hóa `kb/08`, bổ sung định tuyến `TOOLING-U7` vào `MASTER_INDEX.md` / `INDEX.json`, và kiểm chứng độc lập `verify_kb.py` (`0` lỗi, `0` link gãy) + `verify_formulas.py` (`8/8 TOPICS PASS`, `T08-1..T08-6`, `28/28` đa giác CCW manifold `1.004` tam giác).
- **Lõi `.NET 10` + SQLite (`repo-contracts v1.3.5` + `repo-core`):** `SqliteToolCatalogStore` lưu bền bỉ dao/cối/bầu kẹp/đế nâng + `PLANNED_STATIONS` qua restart; `ToolGeometryExtruder` + `ToolDxfAndStlImporter` chuẩn hóa CCW, đùn kín `4n - 4` tam giác kèm tai sừng `Left/Right Horn`, xuất Binary `.STL` chuẩn và đọc `.DXF`/`.STL`/`.JSON`; bổ sung khối va chạm `HOLDER`, bề rộng thân cối thực (`Narrow T-Die ±14 mm` vs `4V 60×60 ±30 mm`), bù `TipOffsetX` (`-2·e_x`), bù mòn dao `ΔH_wear`, khóa tải `4.0×` (`Spring Hemming`) / `4.5×` (`Offset Z`), bích tối thiểu `Rolla-V`, `ToolCandidateEvaluator` (`Xanh/Vàng/Đỏ` + Top-3) và `MultiSetupPartitioner` kiểm chồng lấn trạm tách bạch theo `SetupNumber`.
- **HMI `DA-69S` & OpenGL 3D thực (`repo-hmi`):** Nối thật `DM09-MACHINE` (28+ dao SQLite, mặt cắt 2D thực, `Tạo mới`/`Nhập DXF/STL`/`Xuất .STL 3D`/`Sửa H đo`/`Xóa dao`), `DM03-TOOL-SETUP` (`Thêm/Xóa/Đổi/Đảo trạm`, `Holder`/`Die Riser`, `2 Setups` xếp lane sạch không chồng hình/crash), `DmToolPickerModalView` (mở từ `DM04`/`DM05`/`DM03`), và `FoilOpenGlRenderer.ToolingMesh.cs` đùn 3D biên dạng thực + tai sừng Sutherland-Hodgman + lọc đúng Setup đang hoạt động.
- **Mốc Commit sạch & Kết quả Gate (`scripts/gate_local.ps1 -Strict = PASS (Strict=True)`):**
  - `repo-contracts` (`p2/m1-u2-contracts-v1.3` @ `ce2bf892a28b`, `v1.3.5`): `43/43` PASS · `repo-hardware` (`0d6c78561c11`): `47/47` PASS · `repo-core` (`p2/m4-u4-native-embedded-sim-and-config` @ `36605861e41f`): `173/173` PASS · `repo-hmi` (`p2/m4-u4-native-embedded-sim-and-config` @ `eae730297783`): `102/102` PASS → **`365/365` xUnit PASS**, `0` warnings, `66/66` file `.cs` `<= 280` dòng, `29/29` approvals PASS, `13/13` lock_rules PASS, `Zero-Leak Audit: PASS (288 entries, 0 leaks)`, `0` `.pdb`, `PRESSBRAKE_HMI_SELF_CHECK=OK`.
  - **Kiểm chứng Live Computer Use (`debug_output/tooling-u7-review-live/` & `tooling-u7-review-live-r3/`):** Đạt cả `1600×900 (VI)` lẫn `1280×800 (EN)`; xuất Binary `.STL` thật (`SHOP-PUNCH-86-29_L100_LEFT.stl`, `3.584 bytes`, `F=70, V=37, E=105, Euler=2, non2manifold=0`).

---

## Checkpoint — Hoàn tất Kho Tri Thức 38 Paper, Chặng A–C (`STEP-3D-U1..U4`, `CAM-U5`, `CNC-U6`) & Kiểm thử Live Computer-Use (`335/335` xUnit `PASS`)

07/12/2026. Hoàn tất trọn vẹn chiến dịch chuẩn hóa Kho Tri Thức Kỹ Thuật Pressbrake (`38/38` PDF trong `docs/step-sheet-metal-papers/` → `MASTER_INDEX.md`, `kb/00..07-*.md`, `verify_kb.py`, `verify_formulas.py`), triển khai đầy đủ **3 chặng động cơ CNC chuẩn thương mại (Chặng A `STEP-3D-U1..U3`, Chặng B `STEP-3D-U4 + CAM-U5`, Chặng C `CNC-U6`)**, và kiểm chứng live trực tiếp trên bộ 3 tiến trình build phát hành qua Computer Use (`hardware_authorized = false`, `0` chạm 13 file `lock_rules`):

- **Chặng A (`STEP-3D-U1..U3`):** Bộ `23` chi tiết `Golden STEP` (`L1–L4`) tại `sidecar-g2-overlay/backend/tests/golden_step/parts/`, Sidecar Python OpenCASCADE (`LGPL-2.1` cô lập tuyệt đối `127.0.0.1:8000`, `32/32` pytest PASS, `sync_pressbrake_sim_engine.py --check = PASS`), lõi `Fast2DParallelCollisionProbe` + `AabbBvh4Level` + `SweptAngleCollisionEngine` + `FoilKinematicsSolver`, và OpenGL 3D `FoilOpenGlRenderer` + Win32 OS File Picker trên `DM01`/`DM02`/`DM04`/`DM06`.
- **Chặng B (`STEP-3D-U4 + CAM-U5`):** `ToolingCatalog` + trích xuất hốc cổ ngỗng `C-Feature` từ `.DXF`/`.JSON` + hình học 3D hốc lõm thật trên OpenGL, chọn dao 2 pha `SCP` (`Z/U/Inner/Ω/Hidden corner`), ghép đoạn DP + tai sừng `Left/Right Horn`, tối ưu đa trạm `z_i` (`Verlinden EnumC/INS`), `BackgaugeCpfPlanner (X1/X2, R, Z1/Z2 + X-Retract)`, `BendSequencePlanner (Branch-and-Bound / Weighted A*)` + `Manual Mirror (*1/*2)`.
- **Chặng C (`CNC-U6`):** Động cơ vật lý Air-Bending (`Vorkov Circular + De Vin E'-Drop`), khóa an toàn cứng `DIE_BOTTOMING_INTERLOCK` / `PUNCH_ANGLE_COLLISION` / `TONNAGE_OVERLOAD_LOCK` (khóa cả UI `IsStartPermitted` lẫn Core `StartCycle`), `F_peak`, `Crowning V`, `ShopBdtCalibrationStore` (SQLite), `Bump/Step`, `2-Stage Hemming`, hiệu chuẩn 1 nhát thử `Jacobian` (`< 0.01 mm` + `SECANT_2TRIAL` lưu SQLite), `DFM/Effort`, và chu kỳ chấn 6 pha live trên `DM06`/`DM08`.
- **Kiểm thử Live Computer Use & 3 bản vá Polish:** Chạy live End-to-End `DM01 → Win32 File Dialog (L4_05) → DM02 3D/Flat → DM04 va chạm 70.4° → Tính tự động + (114 ms, 3/3 CLEAR ✓ chày cổ ngỗng S1) → Unbend/Bend/Mirror/Mosaic UP-02 → DM03 → DM05 → DM06 6 pha & Jacobian → DM08 SQLite`; đã sửa triệt để 3 điểm phát hiện live: (1) đồng bộ tức thì CNC physics sau `ComputeCamSequence` (hết `DIE_BOTTOMING_INTERLOCK` giả), (2) tự đóng modal `.STEP` về thẳng `DM02-DRAWING` khi chuyển đổi thành công, (3) Mosaic `UP-02` dựng hình 3D Foil tiến trình thật `#1..#N` & nút động `Tính tự động (CAM)`.
- **Mốc Commit sạch & Kết quả Gate (`scripts/gate_local.ps1 -Strict = PASS (Strict=True)`):**
  - `repo-contracts` (`p2/m1-u2-contracts-v1.3` @ `5648a858e231`, `v1.3.4`): `42/42` PASS · `repo-hardware` (`0d6c78561c11`): `47/47` PASS · `repo-core` (`p2/m4-u4-native-embedded-sim-and-config` @ `e0d69bbfcb79`): `154/154` PASS · `repo-hmi` (`p2/m4-u4-native-embedded-sim-and-config` @ `4ae6d69848df`): `92/92` PASS → **`335/335` xUnit PASS**, `0` warnings, `29/29` approvals PASS, `13/13` lock_rules PASS, `Zero-Leak Audit: PASS (95 entries, 0 leaks)`, `0` `.pdb`, `PRESSBRAKE_HMI_SELF_CHECK=OK`.
- **Bước kế tiếp (đã duyệt):** Xây dựng `kb/08-amada-tooling-holders-special-dies.md` (Amada-Promecam AFH / Euro / Multi-V / Holder / Die Riser / TipOffsetX / Special Dies) rồi mở **Chặng D (`TOOLING-U7`)** — hệ sinh thái Thư viện Dao SQLite + xuất `.STL` từ 2D Contour + `Tool Picker` đa trạm thật trên `DM03`/`DM04`/`DM05`/`DM09`.

---

## Checkpoint — Hoàn tất Chiến dịch `UI-V2 Delem DA-69S` (`G0 → G4`: `1920×1080` Responsive 5 Độ phân giải × `VI/EN`, `.STEP` Unfold, Multi-Station Collision & `100% LEVEL-0`)

06/12/2026. Theo phê duyệt Gate `G0` (`"xác nhận duyệt Gate G0"`) và 3 đợt `G1-W1..W3` (`"duyệt,sẵn sàng bật boost"` — đóng băng `11/11` baselines `B01` tại [docs/ui-v2-da69s/docs/APPROVALS.md](ui-v2-da69s/docs/APPROVALS.md)), đã thực thi trọn vẹn **Chặng `G2 → G3 → G4`** ([UI-V2-DA69S-MASTER-ROADMAP.md](plans/UI-V2-DA69S-MASTER-ROADMAP.md) · [ui-v2-da69s-milestones.json](roadmap/ui-v2-da69s-milestones.json) · [DISCREPANCY_LEDGER_UI_V2.md](plans/ui-v2-da69s/DISCREPANCY_LEDGER_UI_V2.md)) với `hardware_authorized = false` khóa cứng và `0` chạm 13 file `lock_rules`:

- **`G2` (`3D Runtime Bugfixes & CAD/CAM Backend`):** Sửa 2 lỗi runtime 3D (`HUD` kẹt `None | H0 | Bend 1` sau one-shot `PLAY` & `VRAM` tụt sau cập nhật lưới động `E22`), bổ sung nhập & trải phẳng phôi tấm `.STEP` (`UP-01`, chuẩn hóa góc nhọn/tù `0°..180°` + thành phần liên thông + `GB-02 ±0.05° / <= 0.05 mm`, lưu vết đầy đủ trong `sidecar-g2-overlay/` + `sync_pressbrake_sim_engine.py` `36` files allowlist), ma trận va chạm đa trạm & đảo bước/lật phôi (`UP-02`, khóa interlock từ `>= 1` bước chấn), cùng OpenGL 3D `Ghost Tool (alpha=0.32f) / 3D Crease Ribbons (#FF6D00 & #00BFA5) / Tooling Focus` (`UP-03`). Phát hành `.local-nuget/Pressbrake.Contracts.1.3.1.nupkg` (`0` leaks), `10/10` `pytest` Sidecar PASS, `114/114` xUnit `repo-core` PASS.
- **`G3` (`Responsive Avalonia 11 HMI <= 280 dòng/file`):** Triển khai đủ `11/11` màn hình `B01` (`DM-SHELL`, `DM01..DM10` qua `DelemModeRegistry`) trên 5 độ phân giải (`1920×1080`, `1600×900`, `1366×768`, `1280×800`, `1280×1024`) × `VI/EN`, nối thật `DelemStepBrepClientEngine` (`GB-02` hội tụ cả B-Rep có fillet, góc nhọn `45°`, mép hồi C-channel & `.INCH.`) + IPC `ImportStepPart` / `ConfigureToolStations` / `ReorderBendSequence` (`SWAP/MOVE/FLIP_PART`), `11/11` thẻ Mosaic, quy đổi đầy đủ `FormatLen`/`FormatForce` + `OpenLengthKeypad` (`inch ↔ mm` hai chiều), bảng `Grid` tỷ lệ không cắt chữ, `0` `<Viewbox>`, `36/36` icon SVG độc nhất (`[ThreadStatic]` cache `Geometry`), toàn bộ file G2/G3 `<= 280` dòng (`audit_modularity = PASS`), giữ nguyên `--ui=v1` (`82/82` xUnit `repo-hmi` PASS).
- **`G4` (`Nghiệm thu 3 Tiến trình Sống & Bundles win-x64/linux-x64`):** Kiểm chứng trực tiếp bộ 3 tiến trình (`Sidecar 3D + Virtual-PLC Core + Avalonia HMI`), xử lý vòng kín `FIX-G4-01..16` tới **`100% LEVEL-0`** (`21/21` dòng `CAP-01..CAP-21`, `26` ảnh cửa sổ WGC sống tại `1600×900`/`1366×768`/`1280×800` + `130` ảnh `matrix-5res` đủ 5 độ phân giải × `VI/EN`), xuất bản self-contained `artifacts/bundles/{win-x64,linux-x64}` (`1.334` file, `0` `.pdb`, `0` path leaks, `PRESSBRAKE_HMI_SELF_CHECK=OK`), `scripts/gate_local.ps1 -Strict = PASS` (`283/283` xUnit PASS).

---

## Checkpoint — Phê duyệt `Human Safety Review (R3)`, Hợp nhất `E1–E3` vào nhánh `main` & Phát hành Tag `v0.1.0-offline-mvp` trên cả 5 kho Git

24/11/2026. Sau khi kiểm thử trực tiếp giao diện ứng dụng chạy thật, chủ dự án phê duyệt: `"Duyệt R3, đóng UI đang chạy và merge E1–E3 vào main kèm tag v0.1.0-offline-mvp"`. Đã hoàn tất đóng cổng `Human Safety Review` cho cả 4 đơn vị `R3` (`B1-U3`, `B1-U6`, `B3-U2`, `B3-U6b`), fast-forward merge toàn bộ thành quả `Milestone E1 → E2 → E3` + giao diện Strangler Seam `28/28 LEVEL-0` vào nhánh **`main`** của cả 5 kho Git độc lập và gắn annotated tag **`v0.1.0-offline-mvp`** (`hardware_authorized = false`, `full_manual_parity = false`).

- **Mốc `main` (`v0.1.0-offline-mvp`) trên 5 kho Git:** `repo-contracts` (`12857c93`), `repo-hardware` (`02ccfa6b`), `repo-core` (`b233be95`), `repo-hmi` (`b746fa88`), `pressbrake-docs` (xem `git rev-parse main`). Các nhánh chiến dịch lịch sử (`b0/*`, `e1/*`, `e2/*`, `e3/*`, `ui/*`) vẫn được giữ nguyên để truy vết.
- **Bước tiếp theo của dự án (mở trên phiên mới từ `main`):** Mở `Milestone E4` (`TouchProfile 2D` — `PB-GAP-29/30`, bắt đầu bằng `inspire` duyệt UI 2D), hoặc đem `artifacts/bundles/linux-x64` kiểm định Soak `48–72h` trên Panel Ubuntu 24.04 LTS (`PB-DEBT-03`), hoặc mở `E5` (`PB-GAP-23`) / `E6` (`SMC606 v1.3` bench test).

---

## Checkpoint — Hoàn tất Chuẩn hóa Giao diện Strangler Seam `28/28` Baselines `LEVEL-0` & Đóng gói lại Bundles trên `e3/u6-bundles-acceptance-soak`

24/11/2026. Chủ dự án phê duyệt Golden Screen Gate (`"mục 1. Duyệt ..mục 2: hiển thị tên vật liệu đầy đủ từ thư viện...tiếp tục wave tiếp theo"`) và phê duyệt chốt Bước 1 (`"Đồng ý Bước 1 (bao gồm xóa 3 file tạm pressbrake-core.db*)"`). Đã hoàn tất dứt điểm `Wave 1 + Wave 2` khắc phục giao diện trên `repo-hmi` theo kiến trúc 3-Layer Strangler Seam (`DesignSystem/` + `Shell/{Chrome,Overlays,Registry}/` + `Features/{Numerical,Navigation,Bending,Tooling,Materials,Operations,Preferences,Service}/`), gộp fast-forward vào nhánh chiến dịch `e3/u6-bundles-acceptance-soak` (`b746fa88779aa04b3e331b670c224375fedf3075`) và đóng gói lại hai bộ tự chứa `win-x64` & `linux-x64`.

- **Hồ sơ bằng chứng & kiểm chứng cuối cùng (`scripts/gate_local.ps1 -Strict = PASS`):**
  - Sổ đối soát & trạng thái vòng lặp: [DISCREPANCY_LEDGER.md](plans/DISCREPANCY_LEDGER.md) · [INSPIRE_LOOP_STATE.json](plans/INSPIRE_LOOP_STATE.json) (`28/28` baselines `LEVEL-0`) · Bảng mã băm `56/56` ảnh `1280×800` `MIGRATED_PARITY_VERIFIED`: [B3-U5-visual-audit.md](plans/B3-U5-visual-audit.md).
  - `verify_approvals.py`: **`29/29 PASS`** (`0` byte đổi trong `docs/approved/`); `lock_rules.py --verify`: **`13/13 PASS`**; `audit_modularity.py` trên toàn bộ `36` file mới: **`PASS (fail: 0, warn: 0, legacy_debt: 0)`**; `repo-contracts`, `repo-hardware`, `repo-core` giữ nguyên `100%`; nhánh `main` của cả 5 repo giữ nguyên tại mốc `E0`.
  - **Build, Test & Bundles:** **`155/155` xUnit tests `PASS`** (`23` Contracts + `10` Hardware + `67` Core + `55` HMI gồm kiểm định `SKBitmap` pixel-zone trên cả 4 họ giao diện công nghiệp `#EEEEEE`, `#F0F3F2`, `#A9C5DF`, `#D9E4E8` và `VI != EN`); gói `artifacts/bundles/{win-x64,linux-x64}/{core,hmi}` (`853` tệp tại [bundles-manifest.json](../debug_output/bundles-manifest.json)) đạt **`0` `.pdb`, `0` rò rỉ đường dẫn** và `PRESSBRAKE_HMI_SELF_CHECK=OK`; đã kiểm chứng trực tiếp qua **Windows Desktop Use (`dxcam` `1280×800`)** trên tiến trình chạy thật.

---

## Checkpoint — Hoàn tất trọn vẹn Chiến dịch `CAMPAIGN-E1-E3` (`Milestone E1 → E2 → E3`, `19/19` Units) trên chuỗi nhánh cô lập; bảo toàn `main` tại `E0`

24/11/2026. Thực thi trọn vẹn Chiến dịch tự hành dài `CAMPAIGN-E1-E3` theo phê duyệt `"ok,chọn A"` ([CAMPAIGN-E1-E3-grant.md](plans/CAMPAIGN-E1-E3-grant.md) · [CAMPAIGN-E1-E3-grant.json](plans/CAMPAIGN-E1-E3-grant.json)), hoàn thành **100% phạm vi phần mềm của Nhánh 1 — Offline HMI Product MVP (`--transport=fake`)** qua đủ `19/19` Units của `Batch B1`, `Batch B2` và `Batch B3`.

- **Báo cáo tổng kết & hồ sơ bằng chứng:**
  - Báo cáo tổng kết toàn chiến dịch: [CAMPAIGN-E1-E3-report.md](plans/CAMPAIGN-E1-E3-report.md) · Trạng thái 5 repo: [CURRENT_STATE.md](../CURRENT_STATE.md) · Sổ nợ kỹ thuật: [DEBT.md](../DEBT.md) (`PB-DEBT-05` `CLOSED`; `PB-DEBT-01..03` giữ `OPEN` trung thực).
  - Sổ đối soát `110` ca acceptance có mã băm SHA-256: [CAMPAIGN-E1-E3-acceptance-ledger.json](plans/CAMPAIGN-E1-E3-acceptance-ledger.json) · Đối chiếu hình ảnh `28/28` UI/Service baselines (`56/56` ảnh PNG `1280×800` VI/EN): [B3-U5-visual-audit.md](plans/B3-U5-visual-audit.md) · Mẫu triển khai cô lập Ubuntu 24.04 LTS `systemd`: [docs/deploy/systemd/README.md](deploy/systemd/README.md).
- **Kết quả kiểm chứng chốt chiến dịch (`scripts/gate_local.ps1 --strict = PASS`):**
  - `verify_approvals.py`: **`PASS` (`29/29` active baselines, `0` lỗi; `5.675/5.675` file `docs/approved/` nguyên vẹn từng byte)**; `scripts/lock_rules.py --verify`: **`13/13` file luật niêm phong SHA-256 `PASS`**; **`0` file bị xóa** trên toàn workspace.
  - **5 kho Git độc lập giữ nguyên nhánh `main` tại mốc `E0`**, làm việc hoàn toàn trên chuỗi nhánh cô lập: `repo-contracts` (`e1/u0-contracts-v1.1` `12857c93`, `23/23` PASS), `repo-hardware` (`e1/u1-fake-transport` `02ccfa6b`, `10/10` PASS), `repo-core` (`e3/u6-ipc-lease-renewal` `b233be95`, `67/67` PASS), `repo-hmi` (`e3/u6-bundles-acceptance-soak` `8f03ebb4`, `54/54` PASS cả E2E lẫn standalone `%TEMP%` không có `repo-core`/`repo-hardware`) → **`154/154` tests toàn workspace `PASS`**.
  - **Gói self-contained `win-x64` & `linux-x64`:** `853` file trong `artifacts/bundles/{win-x64,linux-x64}/{core,hmi}` ([bundles-manifest.json](../debug_output/bundles-manifest.json): **`0` `.pdb`, `0` rò rỉ đường dẫn**, smoke check `DOTNET_ROOT=""` đạt `PRESSBRAKE_HMI_SELF_CHECK=OK`).
  - **Đối soát trung thực `110` ca (`G27-R05` & `G41-R03`):** **`79 / 110 CLOSED_OFFLINE`** (`59` `AT` + `20` `DX`) và **`31 / 110 NOT_RUN`** (`24 DEFERRED` + `3 OPEN_PHYSICAL_CALIBRATION` + `2 OPEN_TARGET_PANEL_SPIKE` + `2 SEPARATE_HARDWARE_PHASE`); `overallProductStatus = PARTIAL_OFFLINE_MVP_VERIFIED`, `full_manual_parity = false`, `hardware_authorized = false`.
  - **Endurance Memory/GC Soak Test thực tế `60.5 phút` (`3.631s`):** **`PASS` (`errors = 0`)** qua `2.518` chu kỳ chấn, `70.504` khung hình `1280×800` và `2.518` bản ghi SQLite Flywheel ([soak-60m-metrics.jsonl](../debug_output/soak-60m-metrics.jsonl): sau GC `HMI GC Heap = 6.288 MB`, `HMI WorkingSet = 135.78 MB`, `Core WorkingSet = 89.16 MB`, `GPU Cache = 256 KB`).
- **Bước kế tiếp chờ quyết định của chủ dự án:** (1) Rà soát an toàn con người (`Human Safety Review`) cho các đơn vị `R3` gắn cờ `COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW` (`B1-U3`, `B1-U6`, `B3-U2`, `B3-U6b`) trước khi merge vào `main`; (2) Chạy bài soak `48–72 giờ` trên phần cứng panel Ubuntu 24.04 LTS thực tế (`PB-DEBT-03`); (3) Mở Nhánh 2 (`E5 / PB-GAP-23`) khi có mẫu đo chấn xưởng và Nhánh 3 (`E6 / PB-GAP-42`) khi cấp quyền phần cứng riêng.

---

## Checkpoint — Hoàn tất Milestone E0 (`Batch B0`) trên `main` cục bộ; sẵn sàng mở `Batch B1` (`E1`)

22/11/2026. User: “ok,duyệt” (Grant `B0`) · “đồng ý” (`EXC-01/02` & chốt merge `b0/*` vào `main` cục bộ). Đã hoàn tất trọn vẹn **Milestone `E0` (`Batch B0` — Foundation 5 Repos, Governance V4 & `Pressbrake.Contracts v1.0.0`)** theo [Spec Kiến trúc v2.1](superpowers/specs/2026-11-22-offline-hmi-mvp-design.md).

- **Nguồn trạng thái & điều phối thực thi hiện hành (đọc đầu tiên khi mở phiên mới):**
  - Trạng thái bằng chứng 5 repo & tiến độ `E0 → E6`: [CURRENT_STATE.md](../CURRENT_STATE.md) · Sổ nợ kỹ thuật: [DEBT.md](../DEBT.md) (`PB-DEBT-01..05`).
  - Lộ trình thực thi & khóa bám Roadmap: [execution-roadmap.md](roadmap/execution-roadmap.md) · [milestones.json](roadmap/milestones.json) · [module-layout.md](structure/module-layout.md) · [modules.json](structure/modules.json).
  - Báo cáo đóng `Batch B0`: [BATCH-B0-report.md](plans/BATCH-B0-report.md) · Bộ 5 quyết định kiến trúc bất biến: `docs/decisions/ADR-001..005-*.md`.
- **Kết quả kiểm chứng `E0` (`scripts/gate_local.ps1 --strict` = `PASS`):**
  - `verify_approvals.py`: **PASS (`29/29` active baselines, `0` lỗi; `5.675` file `docs/approved/` nguyên vẹn 100%)**.
  - `scripts/lock_rules.py --verify`: **`13/13` file luật gốc niêm phong SHA-256 `PASS`**.
  - **5 kho Git độc lập trên nhánh `main` cục bộ (`0` untracked/dirty, chưa `git push`):** `pressbrake-docs`, `repo-contracts` (`Pressbrake.Contracts v1.0.0`, `18/18` xUnit PASS, `.local-nuget/Pressbrake.Contracts.1.0.0.nupkg` sạch `0` leak), `repo-core` (`2/2` PASS, `0` PDB/leak), `repo-hmi` (`2/2` PASS cả standalone `%TEMP%` không có `repo-core`), `repo-hardware` (`2/2` PASS cả standalone `%TEMP%` không có `repo-core`).
  - **Cờ ranh giới giữ trung thực:** `implementation_started = false` *(mới có contracts v1.0 & skeletons, chưa viết thuật toán sản phẩm)* · `hardware_authorized = false` · `full_manual_parity = false` · `110` ca acceptance `NOT_RUN`.
- **Bước kế tiếp (Đã được chủ dự án duyệt Phương án A — `"ok,chọn A"`):** Mở luồng mới và chạy lệnh `/goal` thực thi chiến dịch dài `10–13 giờ` theo Grant đã phê duyệt sẵn tại [CAMPAIGN-E1-E3-grant.md](plans/CAMPAIGN-E1-E3-grant.md) · [CAMPAIGN-E1-E3-grant.json](plans/CAMPAIGN-E1-E3-grant.json) để hoàn thành trọn tuyến **`Milestone E1 → E2 → E3`** (toàn bộ phần mềm Offline HMI Product MVP `28/28` màn hình + mô phỏng 2D/3D + Data Flywheel + gói `win-x64`/`linux-x64` + acceptance offline).

---

## Checkpoint — C46 đã chốt GAP18-42-BATCH-B01; hoàn tất toàn bộ giai đoạn Inspire

22/11/2026. User: “ok,duyệt”. [GAP18-42-BATCH-B01](approved/GAP18-42-BATCH/B01/REVIEW.html) active (`C46 / APR-036`), khép lại toàn bộ giai đoạn `inspire` / tư liệu thiết kế, nghiên cứu và kế hoạch trước khi thảo luận phương án code.

- **Bản chốt bất biến:** [REVIEW.html](approved/GAP18-42-BATCH/B01/REVIEW.html) · [explorer.html](approved/GAP18-42-BATCH/B01/explorer.html) · [SPEC.md](approved/GAP18-42-BATCH/B01/SPEC.md) · [APPROVAL_SCOPE.json](approved/GAP18-42-BATCH/B01/APPROVAL_SCOPE.json) · [FUNCTIONS.json](approved/GAP18-42-BATCH/B01/FUNCTIONS.json).
- **Toàn vẹn & thống kê sau C46:**
  - `verify_approvals.py`: **PASS (`29/29` active baselines)**; **0 mục pending** trong [APPROVALS.md](APPROVALS.md) và [docs/drafts/INDEX.html](drafts/INDEX.html).
  - Toàn bộ **`5.540` file approved trước C46** và lịch sử `APR-001..APR-035` bất biến từng byte; tổng `docs/approved/` hiện là **`5.675` file** (`+135` file gói `GAP18-42-BATCH/B01`).
  - `check_gap18_42_c46_frozen.py` ([C46_BROWSER_VALIDATION.json](drafts/v0.1/assets/gap18-42-batch/C46_BROWSER_VALIDATION.json)): **PASS (`5/5` kiểm frozen)** — `explorer.html` chạy thật `28/28` PASS (`hardwareCalls=0`, `machineReady=false`), banner `ĐÃ DUYỆT C46`, responsive `1600/1024/500` 0 overflow, no-JS đầy đủ; đã mở xem 3 ảnh chụp frozen `C46-*.png`.
  - `check_gap18_42_c46_delivery.py` ([C46_DELIVERY_VALIDATION.json](drafts/v0.1/assets/gap18-42-batch/C46_DELIVERY_VALIDATION.json)): **PASS** — `548/548` local references hợp lệ (0 link ngoài, 0 link trỏ ngược vào `drafts/v0.1` từ gói frozen).
- **Trạng thái 42 task sau C46 ([MANUAL_GAP_TASKS.json](MANUAL_GAP_TASKS.json)):**
  - **24 / 42 `DONE`** về thiết kế / nghiên cứu / nền tảng (`GAP01–17` UI + `GAP18–22, 24, 28` thiết kế/nghiên cứu/đề xuất nền tảng).
  - **5 / 42 `PLANNED`** với `review_status = PLAN_APPROVED` (`GAP23, 25, 26, 27, 41` — chỉ `DONE` sau khi code & chạy kiểm chứng thực tế).
  - **12 / 42 `DEFERRED`** (`GAP29–40` — khóa phạm vi, không dựng UI native mới, `deferred_options_enabled=false`).
  - **1 / 42 `SEPARATE_PHASE`** (`GAP42` — khung thủ tục máy thật `H0–H5`, `hardware_authorized=false`).
  - `implementation_started=false`, `full_manual_parity=false`, `product_acceptance = 110 NOT_RUN`.
- **Bước kế tiếp:** Thảo luận & chốt phương án CODE (chốt phần cứng HMI & tech stack thật theo hoặc điều chỉnh từ `GAP24`, khởi tạo repo/git, cài toolchain trên máy, rồi mới bắt đầu triển khai ứng dụng offline `--transport=fake`).
- **Kiểm chứng chỉ-đọc hiện hành (không replay `--prepare`/`--publish` sau C46):**
  - `<inspire-venv>\python.exe -B docs/tools/verify_approvals.py`
  - `<inspire-venv>\python.exe -B docs/tools/check_gap18_42_c46_delivery.py`
  - `<inspire-venv>\python.exe -B docs/drafts/v0.1/tools/check_gap18_42_c46_frozen.py`

## Checkpoint trước C46 — lịch sử

## Checkpoint — Bộ review gộp GAP18–42 (D01) đã REVIEW_READY; C45 giữ nguyên

22/11/2026. User: “đồng ý đề xuất” (Phương án A — chỉ hoàn thiện trọn bộ tư liệu `inspire` / thiết kế / nghiên cứu / kế hoạch cho 25 GAP còn lại `GAP18–42`, chưa code sản phẩm, giữ 12 nhánh `GAP29–40` ở `DEFERRED`).

- **Điểm mở duyệt 1 lần:** [REVIEW-GAP18-42.html](drafts/v0.1/REVIEW-GAP18-42.html) · [RAM Contract Explorer](drafts/v0.1/GAP18-42-EXPLORER.html) · [Manifest D01](drafts/v0.1/GAP18_42_REVIEW.json) · [Handoff tổng](drafts/v0.1/MANUAL_GAP_HANDOFF.md) · [110 ca Acceptance](drafts/v0.1/MANUAL_GAP_ACCEPTANCE.md).
- **Đăng ký pending:** đã thêm đúng **1 mục pending duy nhất** `GAP18-42-BATCH` (`NOT_REVIEWED` / `REVIEW_READY`) vào [APPROVALS.md](APPROVALS.md), dựng lại [docs/drafts/INDEX.html](drafts/INDEX.html) và cập nhật [OPEN-REVIEW.html](../OPEN-REVIEW.html). Toàn bộ **28 active baselines C45 và 5.540 file trong `docs/approved/` giữ nguyên từng byte**; lịch sử đến `APR-035/C45` bất biến.
- **Nội dung bộ trình D01:** 25 GAP (`18–42`), 150 rules (`G18-R01`..`G42-R06`), 200 data fields, 54 tài liệu canonical, 25 dossier (`drafts/v0.1/gap18-42/GAP-18..42.{md,json}`), 110 ca acceptance hòa giải (`60` gốc `AT01–60` + `50` delta `DX18A–DX42B`, 100% `NOT_RUN`).
  - 7 GAP thiết kế/nghiên cứu/nền tảng (`18–22, 24, 28`): quy ước góc–độ sâu/datum, bảng nội suy đơn điệu `d → α_unloaded` không ngoại suy, bù góc 1 lần theo `observationID`, đề xuất `Beckhoff CP2713-0030` + `C#/WPF .NET 10 LTS` + SQLite CAS + `--transport=fake`, hợp đồng Leadshine offline (không đọc thư mục loại trừ `dmc_motion/606bas/docs`).
  - 5 GAP kế hoạch & tiêu chí (`23, 25–27, 41`): trình plan/criteria; chỉ `DONE` sau thực hiện có bằng chứng.
  - 12 nhánh mở rộng (`29–40`): giữ `DEFERRED`, không dựng UI native mới, `option_enabled=false`.
  - 1 khung nghiệm thu máy thật (`42`): khung `H0–H5` và prerequisites riêng, `hardware_authorized=false`.
- **Kiểm chứng & sửa lỗi trực quan:** `28/28` RAM contract tests PASS (chạy cả trong [MODEL_VALIDATION.json](drafts/v0.1/assets/gap18-42-batch/MODEL_VALIDATION.json) lẫn trực tiếp trong V8/Edge headless ở `GAP18-42-EXPLORER.html?selftest=1`); `6/6` nhóm kiểm browser offline PASS ([BROWSER_VALIDATION.json](drafts/v0.1/assets/gap18-42-batch/BROWSER_VALIDATION.json): DOM, no-JS, responsive 0 overflow ở `1600`/`1024`/`500`, 8 ảnh chụp); đã mở xem trực tiếp 17 file ảnh chụp/nguồn Leadshine + 14 trang R01 + 5 ảnh active baseline ([VISUAL_REVIEW.json](drafts/v0.1/assets/gap18-42-batch/VISUAL_REVIEW.json)) — phát hiện & sửa caption nhầm trên `R01 pdf-088.png` (đích thực là 3D Viewer/GAP38), sửa lỗi tràn ngang mobile và lỗi lazy/hash blank khi chụp.
- **Delivery check cuối:** `check_gap18_42_batch_delivery.py` PASS ([FINAL_VALIDATION.json](drafts/v0.1/assets/gap18-42-batch/FINAL_VALIDATION.json)): `5.540` approved files bất biến, `28/28` active baselines `verify_approvals.py` PASS, `543/543` local references & fragment anchors hợp lệ (0 link ngoài).
- **Trạng thái task giữ trung thực:** `17/42` task `DONE` (C45); `GAP18–28` & `41` vẫn `PLANNED`, `GAP29–40` vẫn `DEFERRED`, `GAP42` vẫn `SEPARATE_PHASE`; `implementation_started=false`, `full_manual_parity=false`, `hardware_authorized=false`, `110` ca sản phẩm `NOT_RUN`.
- **Lưu ý môi trường máy hiện tại:** đang làm việc trực tiếp tại `c:\Users\Kamira Industries\Documents\pressbrake` (đường dẫn trong HTML đều tương đối); Python chạy qua `%USERPROFILE%\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe`, kiểm browser offline qua Microsoft Edge headless (`docs/drafts/v0.1/tools/check_gap18_42_batch_browser.py`).
- **Lệnh kiểm hiện hành:**
  - `<inspire-venv>\python.exe -B docs/tools/verify_approvals.py`
  - `<inspire-venv>\python.exe -B docs/drafts/v0.1/tools/check_gap18_42_batch_browser.py`
  - `<inspire-venv>\python.exe -B docs/tools/check_gap18_42_batch_delivery.py`

## Checkpoint trước bộ review gộp GAP18–42 — lịch sử

## Checkpoint — C45 đã chốt; đã đánh giá gom GAP18–42

11/11/2026. User: “ok,duyệt GAP-17 — Parameters/Quit và check xem có thể làm draft toàn bộ các GAP còn lại 1 lần để tôi duyệt 1 lần luôn dc ko ?”. [PARAMETERS-QUIT-B01](approved/PARAMETERS-QUIT/B01/REVIEW.html) active C45/APR-035. Chốt đúng40 rule CP01–CP24/QT01–QT16,20 data,16 audit,32 states và68 native đã trình;bao gồm cả PARAMETERS_CONTRACT.md và QUIT_CONTRACT.md. Gói được kiểm15 browser groups/exact native bytes,source/active/target/VIEN/noJS/responsive. Giữ nguyên5.444 approved files trước C45;hiện28 active scopes/5.540 approved files. 17/42 task thiết kế DONE,pending index0. Ghi nhận lời duyệt không đổi test/implementation/hardware thành đã đạt.

Real controller/calibration/limits NO_SCHEMA/khóa. Ba field DEMO_EDITOR/1 chỉ thử Service/raw/validation/diff/Save/Cancel/revision/receipt/runtime/restart/audit. Root Menu Quit là đề xuất HMI_CLOSE,kiểm dirty-owner registry,capability,fresh matching STOPPED,pending jobs,binding/lease;trả quyền rồi mới chờ lifecycle close receipt. UNKNOWN giữ operation;old boot/session/lease receipt không ghi đè scope mới. Không Stop/reboot/drive-disable/force kill hoặc đóng process/OS thật. NM03/NM07 OPEN/HOLD và mọi baseline parent/cũ bất biến. Production auth/schema/journal/CAS/storage/runtime/boot/ownership/lifecycle/owner-registry vẫn chưa triển khai/xác minh.46 model tests thuộc evidence bản đã trình;không là product acceptance.

Đã đọc đủ25 task18–42 và lập [đánh giá gom đợt review](plan-remaining-gaps-batch-review.md) · [ma trận25 mục](remaining-gaps-batch-assessment.json). **Có thể gom thiết kế/nghiên cứu/đề xuất/kế hoạch vào một bộ để duyệt chung sau khi soạn và kiểm đầy đủ.** Dependency vẫn thực hiện bên trong theo thứ tự;không cần dừng xin duyệt từng GAP không đổi scope. Một decision có thể chốt nhiều scope cụ thể,nhưng registry/baseline vẫn ghi đúng screen/action/revision/hash. Đánh giá này chưa là bộ draft GAP18–42 hoàn tất hoặc được duyệt.

Phân loại:7 task18/19/20/21/22/24/28 có thể trình thiết kế/nghiên cứu và plan sau khi đủ nguồn;5 task23/25/26/27/41 chỉ có thể duyệt plan/criteria trước,kết quả và DONE cần evidence thực hiện;12 extension29–40 vẫn DEFERRED,trình phạm vi/option/capability có điều kiện;42 chỉ procedure/prerequisites giai đoạn riêng,không quyền chạy máy. Đề xuất một entry review chung,ưu tiên Numerical/air bending18–28,liệt kê rõ option để sau và closure/hardware criteria41–42. Không tự chọn bật extension hoặc đổi P13/cấu hình trục.

Đầu vào đã kiểm:CALCULATION_REQUIREMENTS,ca3mm,HMI_CRITERIA và nghiên cứu controller local được phép. Air bending/thép tấm3mm/dedicated panel đã chọn;model/tolerance/datum và model/runtime panel còn cần nguồn/quyết định. Leadshine local manuals có thể dùng cho nghiên cứu offline,board/firmware/SDK thực chưa xác minh tương ứng. Không đọc/use dmc_motion/606bas/docs. Lượt này không nghiên cứu web/phương trình/panel hiện hành,không tạo engine/app hoặc draft UI mới. NotebookLM chưa projectID.

GAP18 vẫn PLANNED,next_task PB-GAP-18;19–28/41 PLANNED,29–40 DEFERRED,42 SEPARATE_PHASE. Giữ nguyên toàn bộ25 trạng thái/dependency/scope/acceptance. Chưa bắt đầu bộ draft chung. 60 product acceptance NOT_RUN;full_manual_parity=false;không quyền hardware. Việc duyệt plan chung sau này không phải nghiệm thu kết quả engine/app/offline audit/máy thật. Chỉ trình delta nếu phát sinh thay đổi ngoài scope đã duyệt.

Root OPEN-REVIEW.html và docs/drafts/INDEX.html trỏ C45 và đánh giá đợt kế tiếp. Kiểm hiện hành: `python docs/tools/verify_approvals.py`; `python docs/tools/check_parameters_gap17_c45_delivery.py` kiểm package/hash/registry/task/assessment/links. C45 freeze validator chỉ đọc: record_parameters_gap17_approval_c45.validate(). Frozen browser: `node docs/drafts/v0.1/tools/check_parameters_gap17_c45.cjs --review` với offline NODE_PATH;capture bị cấm. Evidence C45 ở drafts/v0.1/assets/parameters-gap17/C45_*. Không replay --prepare/--publish,registration hoặc checker REVIEW_READY cũ sau approval. Working companions giữ nhãn authoring lịch sử;chỉ registry/package chọn bản active. Mở E: review tại project.

## Checkpoint trước C45 — lịch sử

## Checkpoint — C44 đã chốt; GAP17 Parameters / Quit chờ duyệt

11/11/2026. User: “duyệt GAP-16,tiếp tục **GAP-17 — Parameters/Quit**.”, sau đó “tiếp tục”. [SERVICE-LOGS-B01](approved/SERVICE-LOGS/B01/REVIEW.html) active C44/APR-034: 36 rule,18 data,14 audit,32 states và68 native đúng byte bản đã trình. Freeze giữ5.350 approved files trước C44; hiện27 active scopes/5.444 approved files. C44_PREPARE/C44_BROWSER/C44_FREEZE_VALIDATION ở assets/service-logs-gap16. OEM Logs destination/NM10 source gap và production collector/auth/clock/storage/export giữ giới hạn. C44 là duyệt thiết kế, không nghiệm thu sản phẩm/hardware.

GAP17 [review nguồn / active / đề xuất](drafts/v0.1/REVIEW-PARAMETERS.html) · [prototype RAM](drafts/v0.1/PARAMETERS-GAP17.html) · [Parameters contract](drafts/v0.1/PARAMETERS_CONTRACT.md) · [Quit contract](drafts/v0.1/QUIT_CONTRACT.md). PARAMETERS-QUIT là scope mới NOT_REVIEWED/REVIEW_READY:40 rule CP01–CP24/QT01–QT16,20 data,16 audit,32 states/68 native VI/EN,Y/Y1Y2. Chưa C45. Pending index chỉ có scope này; root OPEN-REVIEW đã cập nhật C44 + GAP17.

Đã mở R01 full PDF11/14/23/28 (in12/15/24/29). NM07 chỉ entry/password gate, chưa schema/access phía sau; NM03 chỉ label/entry Quit. OPEN/HOLD của NAV-MENU-B01 giữ nguyên. HMI Preferences C33,Backup C41,Information C42 và Logs C44 giữ owner/scope riêng. Controller/Drive,Calibration/Limits NO_SCHEMA và khóa chỉnh sửa. Không suy ra register,giới hạn,default hoặc mật khẩu thật từ ảnh thu nhỏ.

Ba field DEMO_EDITOR/1 chỉ thử hợp đồng: label1–24 Unicode codepoints,integer100–5000ms và enumA/B với restart marker. Service fixture,raw validation/diff/unit/domain/Apply/Cancel,matching binding/revision/auth/Stopped/lease và pending guards. Save request khác matching commit receipt; stored khác runtime/readback; restart marker cần boot mới. Preimage/audit chỉ RAM,backup recommendation không ghi vào C41/C44. Error/CONFLICT giữ gốc/raw; UNKNOWN giữ operation,không retry/discard/Back giả. Owner reconcile độc lập với quyền viewer.

Quit là đề xuất HMI_CLOSE từ root Menu,capability mặc định UNRESOLVED. Dirty guard theo owner hiện hành,unknown registry khóa; không Save All hoặc hủy part từ Quit. Cần fresh matching STOPPED độc lập,không motion/pending jobs và ownership rõ. Release request → matching release receipt → recheck guards/binding → close request → matching lifecycle receipt. Sau release mà điều kiện đổi thì giữ HMI mở; lỗi close không giả đã lấy lại quyền. Timeout/UNKNOWN giữ phase để reconcile. Boot/session mới hoặc lease thay thế không bị receipt cũ ghi đè. Chỉ CLOSED_SIM; không Stop/reboot/drive-disable/force kill hoặc đóng process/OS thật.

46 model tests/15 browser groups PASS;68 native kiểm exact byte/dimensions,VIEN/raw/focus/diff/Save/unknown/runtime/role/dirty owner/release/lifecycle. 3 comparisons,link local,noJS và review responsive1600/1024/390 được kiểm. Đã mở12contact sheets đủ68native,5native fullsize,3comparison và reviewdesktop/mobile;VISUAL_REVIEW pin22ảnh. [Final evidence](drafts/v0.1/assets/parameters-gap17/FINAL_VALIDATION.json) · [Ghi chú kiểm và lỗi đã sửa](drafts/v0.1/assets/parameters-gap17/VERIFICATION_NOTES.md).

16/42 task đã chốt thiết kế. GAP17 chờ quyết định; GAP18 rà luồng xuyên trang/context/revision và bàn giao delta vẫn PLANNED. Tasks19–23 bộ tính,24–28 triển khai/kiểm offline,29–40 deferred,41 rà đóng gap,42 nghiệm thu máy thật riêng. 60 product acceptance NOT_RUN;full_manual_parity=false. Không product/controller/hardware implementation. Auth/schema/clock/complete owner registry/journal/CAS/durability/audit/runtime/boot/ownership/lifecycle adapters thật chưa được triển khai hoặc xác minh. NotebookLM chưa projectID; không dùng thư mục dmc_motion reference bị loại trừ.

Kiểm hiện hành: `python docs/tools/verify_approvals.py`; `python docs/tools/check_parameters_gap17_delivery.py`; `node docs/drafts/v0.1/tools/test_parameters_gap17.cjs`; `node docs/drafts/v0.1/tools/check_parameters_gap17_browser.cjs --review` (NODE_PATH offline runtime). Hash check đọc toàn bộ approved cần môi trường được phép đọc metadata bảo vệ; không thay hash để sửa drift. C44 freeze validator chỉ đọc qua record_service_logs_gap16_approval_c44.validate(); không replay --prepare/--publish. Sau user duyệt GAP17 mới freeze đúng phạm vi và native/evidence được trình,bao gồm cả PARAMETERS_CONTRACT.md và QUIT_CONTRACT.md; không tự đóng parent OPEN hoặc cấp quyền hardware. Mở review E: từ project,không C: tabs cũ.

## Checkpoint trước C44 — lịch sử

## Checkpoint — C43 đã chốt; GAP16 Service Logs chờ duyệt

11/11/2026. User: “duyệt GAP-15 — Statistic,tiếp tục **GAP-16 — Service Logs**.” [STATISTICS-B01](approved/STATISTICS/B01/REVIEW.html) active C43/APR-033;32rule/16data/14audit/32states/68native nguyênbyte bản trình. Freeze giữ5.256approved trướcC43;hiện5.350approvedfiles/26active scopes. C43_PREPARE/C43_BROWSER/C43_FREEZE_VALIDATION trong assets/statistics-gap15. Lifetime/period/session/previous-state time/completed cycles/checkpoint/powerloss/period-only reset đúngscope;production provider/auth/journal/CAS/clock/rollover/hardware giữgates. Khôngsửaapproved hoặcduyệtC44.

GAP16 [source/active/target review](drafts/v0.1/REVIEW-SERVICE-LOGS.html) · [RAMprototype](drafts/v0.1/SERVICE-LOGS-GAP16.html) · [contract](drafts/v0.1/SERVICE_LOGS_CONTRACT.md). SERVICE-LOGS mới NOT_REVIEWED/REVIEW_READY.36rules SL01–SL36,18data,14audit,32states/68native VI/EN,Y/Y1Y2. R01fullPDF11/19/90–95(in12/20/91–96) đãmở;selectedmanual/catalogue chỉcóLogs entry,khôngdestinationlayout/action đầyđủ. NM10/C14 OPEN/HOLD sourcegap vàmọiparent giữnguyên. Errorcatalogue khônglàLogsUI;axis/beamnumericcodeskhácnamespace. ToànbộLogs layout làtargetadaptation,khôngđổitênPB12.

Service-onlyfixture viewer,snapshotgeneration/token/auth/view/machine/profile/session/revision,lastknownreaderror/timeouts,ordinalsort/paging6,206recordsstress,ID/code/source/severity/nullableUTCfilters. Unknown/unverifiedtimekhôngbiến0;invalidrangelưu raw/caret/VIENbuffers. ExactPB12 namespace/instance/session/machine/profile chỉcontextproxy readonly,noACK/reset/recovery/latch/historychange. Khôngnốiproceduremáythật từcode/bảngmanual.

Ingresswhitelist bỏfreeformmessage/path/secrets/unknownpayload;safeDEMOcodetemplates,unknownmapping giữcode/UNKNOWN. Dedupidentity,bad/conflictingrecordquarantine/fullincomingrejectloss count,khôngsilentlydropoldlogs. Retention30days/10000records proposal,capacity128/stress300/rotationmaxRecords3fixtures;hold/active/unknownref vàunverifiedtime khôngautopurge. Delete/rotate/export exactIDspreview,Service/gates/confirmation/request/matchingreceipt,UNKNOWN giữoperation+records đểreconcile,noretry/cancelgiả. NativeoperationstatusmởlạiđượcsaunútClose. Newappend khôngbịcapture/xóa bởioperationcũ;role revoke/Backhủyview/readpreview nhưngowner giữsubmittedreceipt. ProtectedRAMauditledger khôngcóAPIdelete,durabilitychưakiểm. Export chỉredactedJSONRAMschemaDEMO_SERVICE_LOGS/1 vàDEMO://alias,khôngfile/download/USB/network/ZIP/Transferadapter thật.

41model tests/15browsergroups PASS;68stored-native exactbytes/dimensions,VIEN/focus/range/raw,largepaging,PB12readonly/exactref,redaction,export/delete/rotation/error/unknown/role/caller,3comparisons/links/noJS/responsive.12contactsheets đủ68native,5native fullsize,3comparisons vàreviewdesktop/mobile đãmở;visualhashpin. [Final evidence](drafts/v0.1/assets/service-logs-gap16/FINAL_VALIDATION.json).15/42task thiết kế DONE;GAP16 chờquyếtđịnh,GAP17 Parameters/Quit chưa bắt đầu. PendingindexchỉLogs;root OPEN-REVIEW hiệnC43+GAP16.

Sourcegaps NM10/SRC-06/SRC-22/TECH-05/USR-06 giữrõ. Productionauth/collector/clock/redactionpolicy/durableaudit/atomicCAS/storage/recovery/exportadapter chưa triểnkhai/validate. KhôngOSlogs/hosttime/hostpathprobe,network/storage thật/controller/hardwarecalls.60product acceptance NOT_RUN;full_manual_parity=false. NotebookLM chưa projectID;excluded dmc_motion reference khôngdùng.

Kiểm hiện hành: `python docs/tools/verify_approvals.py`; `python docs/tools/check_service_logs_gap16_delivery.py`; `node docs/drafts/v0.1/tools/test_service_logs_gap16.cjs`; `node docs/drafts/v0.1/tools/check_service_logs_gap16_browser.cjs --review` (NODE_PATH offline runtime). Khôngreplay freeze/registration scripts hoặccheckerREVIEW_READY cũ sauapproval. C43 packagevalidate chỉđọc qua record_statistics_gap15_approval_c43.validate(),không --prepare/--publish. KhiuserduyệtGAP16mới freeze đúngreviewedbytes;NM10sourcegapkhôngtựđóng,noapprovalcascadeparent/PB12/hardware. Mở E: OPEN-REVIEW.html,không C:tabs cũ.

## Checkpoint trước C43 — lịch sử


## Checkpoint — C42 đã chốt; GAP15 Statistics chờ duyệt

11/11/2026. User: “duyệt GAP 14,tiếp tục gap tiếp”; thêm “tiếp tục” khi đang soạn. [INFORMATION-B01](approved/INFORMATION/B01/REVIEW.html) active C42/APR-032;24rule/11fields/12audit/24states/52native nguyên byte bản đã trình. Freeze giữ5.178approved cũ;hiện5.256approvedfiles/25active scopes. C42_PREPARE/C42_BROWSER/C42_FREEZE_VALIDATION trong assets/information-gap14. Metadata/read-only design được duyệt,provider/auth/OS/controller/trust/per-axis/time/hardware giữ giới hạn. Không sửa approved hoặc phê duyệt C43.

GAP15 [review manual/active/draft](drafts/v0.1/REVIEW-STATISTICS.html) · [RAM prototype](drafts/v0.1/STATISTICS-GAP15.html) · [contract](drafts/v0.1/STATISTICS_CONTRACT.md). STATISTICS mới NOT_REVIEWED/REVIEW_READY;NM09/C14 chỉ navigation/return.32rule ST01–ST32,16data,14audit,32states/68native VI/EN vàY/Y1Y2. Source R01PDF27/in28,native229 đã mở. Source chỉ xem counters;reset/time/event/durability làtarget proposals. Pump N/A cho servo điện,không tự chọn metric servo hoặc option OFT-ST/OFT-I4M.

Lifetime/Period/Session tách PB04/PB12/part progress. Duration integer ms theo previous-state monotonic intervals;mode exclusive,running/alarm independent overlap;unknown/gap không nội suy. Chỉ completedcycle cursor hợp lệ tăngbends một lần;request/ACK/duplicate không đếm. Machine/epoch/profile/boot/seq/time/origin binding,overflow fail-held,incomplete giữ qua checkpoint. TTL/gap2s,freshness3s,requesttimeout5s chỉfixture.

Durable snapshot khácRAM;checkpoint receipt chốt candidate không đè event mới. Mất dữ liệu chưa lưu khi boot phải báo loss/incomplete;pending unknown phải reconcile. Reset chỉ đổi baseline7metric Period,sau matching journal COMMITTED receipt;không xóa totals/session/part. Service/fresh independent STOPPED permit/complete/stored/matching revision/typedRESET;stats fresh không renewstopped permit,running contradiction khóa. UNKNOWN giữ mốc cũ/operation,khôngretry/cancel giả. Pendingreset serialize ingestion BUSY_RETRY,productionadapter cầnqueue/replay. Role revoked/Back trước dispatch hủy preview;sau dispatch owner vẫn reconcile receipt.

41model tests/15browser groups PASS;68stored native exactbytes/dimensions,VIEN/raw/cancel/reset/error/reconcile/role/context/permit/3comparisons/local-only/noJS/responsive.12contact sheets đủ68native,4native fullsize,3comparison vàdesktop/mobile đã mở;visualhashpin. [Final evidence](drafts/v0.1/assets/statistics-gap15/FINAL_VALIDATION.json). Newplan/registry/index/root current.14/42task thiết kế DONE;GAP15 chờ quyết định,GAP16 Service Logs chưa bắt đầu.

Production trusted provider/auth/journal/checksum/atomicCAS/recovery/corruptload/boundedqueue/replay/rollover/timebase chưa triển khai;prototype RAM không chứng minh durability. Không network/storage/OS probe/controller/hardware calls.60product acceptance NOT_RUN;full_manual_parity=false. NotebookLM chưa projectID;excluded dmc_motion reference không dùng.

Kiểm hiện hành: `python docs/tools/verify_approvals.py`; `python docs/tools/check_statistics_gap15_delivery.py`; `node docs/drafts/v0.1/tools/test_statistics_gap15.cjs`; `node docs/drafts/v0.1/tools/check_statistics_gap15_browser.cjs --review` (NODE_PATH offline runtime). Không replay freeze/registration scripts hoặcchecker REVIEW_READY cũ sau khi scope đã approved. C42 package validate read-only qua record_information_gap14_approval_c42.validate(),không --prepare/--publish. Khi user duyệt GAP15 mới freeze đúng reviewedbytes vàgiao GAP16;không cascade parent/hardware. Mở E: OPEN-REVIEW.html,không C: tabs cũ.

## Checkpoint trước C42 — lịch sử


## Checkpoint — C41 đã chốt; GAP14 Information chờ duyệt

11/11/2026. User: “duyệt GAP-13 — Backup/Restore,fix gap tiếp theo”. [BACKUP-RESTORE-B01](approved/BACKUP-RESTORE/B01/REVIEW.html) active C41/APR-031;32rule/18data/16audit/40states/84native đúng byte bản trình. Freeze giữ5.067approved trướcC41;hiện5.178approvedfiles/24active scopes. Không sửa approved. Opaque DEMO không là parameter schema hoặc quyền controller/hardware. C41_BROWSER_VALIDATION/C41_FREEZE_VALIDATION trong assets/backup-gap13.

GAP14 [review manual/active/draft](drafts/v0.1/REVIEW-INFORMATION.html) · [RAM read-only](drafts/v0.1/INFORMATION-GAP14.html) · [contract](drafts/v0.1/INFORMATION_CONTRACT.md). INFORMATION mới NOT_REVIEWED/REVIEW_READY, chưa baseline/chưa C42. NM08/C14 chỉ entry/return;24active entries vàhistory C41 giữ nguyên.24rule IF01–IF24,11field,12audit,24states/52native VI/EN vàY/Y1Y2. R01 PDF11/in12,PDF23/in24,native182 đã mở;source facts khác target proposals.

Version theo application/definition/controller/platform owner;capability khai báo/báo về,unknown/false/unavailable/stale/partial/mismatch tách rõ. Refresh async matching binding/token/generation/auth/seq/time,frame atomic,role revoke/return clear pending/cache đúngscope. Caller/work/raw/dirty giữ nguyên. Target DEMO không lấy host Codex;aliasService-only,OS protection nullable,TTL1s/10s fixture,auth/adapter/per-axis mapping/trust máy thật chưa chọn. Không auto Ready,motionAllowed hoặc ghi config.

29model/12browser groups PASS;52stored native exact-byte vàdimensions;3comparison/source-active-draft/no-JS/VIEN/responsive/local refs PASS. Đã mở9sheets đủ52native vànative chọn lọc,3comparison/desktop/mobile;visual hashes pin. [Delivery evidence](drafts/v0.1/assets/information-gap14/FINAL_VALIDATION.json).13/42task thiết kế DONE;GAP14 chờ quyết định,GAP15 Statistics chưa bắt đầu.60product acceptance NOT_RUN;full_manual_parity=false;không implementation hoặc hardware authorization.

Kiểm: `python docs/tools/verify_approvals.py`; `python docs/tools/check_information_gap14_delivery.py`; `node docs/drafts/v0.1/tools/test_information_gap14.cjs`; `node docs/drafts/v0.1/tools/check_information_gap14_browser.cjs --review` (NODE_PATH offline runtime). Không replay freeze/registration scripts. Khi duyệt GAP14 mới freeze đúng reviewed bytes;không cascade15 hoặc parent. Mở E: OPEN-REVIEW.html,không C: tab cũ. Excluded dmc_motion reference không dùng. NotebookLM chưa có projectID.

## Checkpoint trước C41 — lịch sử


**File chọn bản đã duyệt hiện hành: [APPROVALS.md](APPROVALS.md).** Đã duyệt PB01-B01 (C12), PB02-PART-MENU-B01 (C13), NAV-MENU-B01 (C14), PB09-B03 (C17), PB10-B01 (C18), nhóm PB11 và các trang con theo C19/C20. PB02: [PB02-B01](approved/PB02/B01/SPEC.md) (C21), UI/function APPROVED đủ 35/35 mục cùng nguồn/ý nghĩa dữ liệu và audit manual. PB05 đã duyệt toàn bộ hồ sơ double-check C23 / PB05-B02, 34/34 function, nguồn dữ liệu và manual audit; giữ giới hạn/deferred. PB06 R2 đã duyệt C24/PB06-B01,41 chức năng và13 nhóm dữ liệu; giữ giới hạn/deferred. PB04 completion đã duyệt C25/PB04-B01,57 chức năng/18 nhóm dữ liệu/126native, giữ source gaps/fixture/technical limits. PB03 đã chốt C26/PB03-B01:47 chức năng,18 nhóm dữ liệu,120 native và39 nhóm điều khiển; giữ các khác biệt/thiếu/gate đã trình, full manual parity=false. PB08 Corrections đã chốt [PB08-B01](approved/PB08/B01/REVIEW.html) theo C27. PB12 Messages đã chốt [PB12-B01](approved/PB12/B01/REVIEW.html) theo C28, hoàn tất duyệt12 nhóm trang. PB07 bổ sung đã chốt [PB07-B02](approved/PB07/B02/REVIEW.html) theo C29. Mỗi bản có phạm vi riêng; giữ gate/phụ thuộc kỹ thuật và các mục còn mở. Không lấy draft mới nhất làm chuẩn.

- Cập nhật: 11/11/2026, Asia/Saigon.
- Project chính: E:\DEV_CONTEXT_PROJECTs\pressbrake.
- Giai đoạn: nghiên cứu, xác định phạm vi và chuẩn bị thiết kế. Chưa có phần mềm sản phẩm hoặc kế hoạch implementation được duyệt.
- Trạng thái hiện tại: 12 task thiết kế DONE (01–12). GAP11 đã duyệt C39;active PB02-B02,PB05-B04,PB06-B03. GAP12 đã chốt C40/TRANSFER-B01;GAP13 Backup/Restore REVIEW_READY/NOT_REVIEWED;chưa C41. GAP10 C38/PB12-B02 giữ nguyên.
- Hồ sơ nền:  đã soạn [hồ sơ đặc tả UI dạng số v0.1](drafts/v0.1/INDEX.md), 12 nhóm trang và [18 bản phác có nguồn đối chiếu](drafts/v0.1/REVIEW-ALL-PAGES.html), 60 kịch bản NOT_RUN; thiết kế từng nhóm đã chốt theo baseline, các delta tiếp theo nằm trong kế hoạch task. Đã hoàn thành catalogue nguồn v0.1; người dùng đã chọn dạng số trước và cả hai cấu hình dầm Y/Y1-Y2; đã chọn cữ X/R/Z1/Z2, chuyển Việt/Anh và mm; yêu cầu tính góc-độ sâu/bù thật, air bending trước. Tiếp tục các delta theo kế hoạch task và nghiên cứu mô hình tính. Mốc đã chọn vẫn là **UI mô phỏng + khảo sát motion riêng**.

## Checkpoint hiện hành — C40 đã chốt / GAP13 sẵn sàng duyệt,11/11/2026

- User: “duyệt GAP 12,tiếp tục fix gap tiếp theo”. [TRANSFER-B01](approved/TRANSFER/B01/REVIEW.html) active C40/APR-030;34rule/20data/18audit/40states/84native giữ byte.4.948 approved file trướcC40 bất biến,84 frozen render/12 browser groups PASS. Task12 DONE thiết kế,rời pending;12/42 đã chốt.
- [GAP13 so manual/active/draft](drafts/v0.1/REVIEW-BACKUP-RESTORE.html),[prototype RAM](drafts/v0.1/BACKUP-RESTORE-GAP13.html) đã REVIEW_READY/NOT_REVIEWED.32 rule mới,18data,16audit,40states/84native VI/EN,Y/Y1-Y2;NM11 chỉ navigation,parent C33/C39/C40 không đổi. BACKUP-RESTORE làdestination mới chưa baseline/chưa C41. Task14 Information PLANNED.
- Đã đọc/mở R01V1.6 PDF28 physical/in29 vànative235. Source chỉ backup machine parameters,parts/tools quaTransfer;year/month/week vídụ chưa schedules/retention. Service auth/independent trust/same-machine/binding/compatibility/preimage/rollback/restart/post-verify làtarget proposals,không suy hidden OEM behavior.
- Model38 tests PASS:hash/schema/field whitelist,binding/trust/Service/known-state/lease/dirty guards,Create/Delete/protected copies,dry-run/typedconfirmation/preimage receipt,stale/replay/unknown/partial/rollback,stored-vs-runtime/new boot/post-verify drift vàReadyfalse. Browser13 groups PASS:actualDOM,buffers/language/caller,84native byte comparisons,3comparisons,responsive expanded/no-JS/local-only.
- Backup payload3opaqueDEMOtokens,khôngactualparameters/credentials/runtime/parts/tools. Storedconfig chỉ đổi saureceipt;runtime giữ trước tới newbootreceipt rồipostverify;không Ready/Run/homing/drive-enable/reset/reboot/controller write thật. ProgramValidationRequired giữ saurestore. Auth/storage/durablejournal/OEMschema/hardware cònunverified;60productacceptanceNOT_RUN,fullmanualparity=false.
- BEFORE pin5.067 approved files sauC40;delivery kiểm inventory/hash,23activeentries/history,nguồn/native/model/browser/visual vàlinks. Evidence tại drafts/v0.1/assets/backup-gap13;C40 freezeevidence tại assets/transfer-gap12/C40_*. NotebookLM chưa projectID;không dùng nguồn bị AGENTS loại trừ.

## Checkpoint trước C40 — GAP12 sẵn sàng duyệt,11/11/2026

- User: “ok,bắt đầu fix gap 12”,sau đó “tiếp tục task”. [Mở so ảnh](drafts/v0.1/REVIEW-TRANSFER.html),[thử RAM](drafts/v0.1/TRANSFER-GAP12.html). TRANSFER là destination mới NOT_REVIEWED/REVIEW_READY;chưa C40.11/42 task thiết kế DONE,task13 PLANNED.
- 34 rule mới,20 data,18 audit,40 trạng thái/84 native VI/EN,Y/Y1-Y2. NM06/C14 giữ navigation;PB02-B02/PB05-B04/PB06-B03 và22 active approved entries giữ nguyên toàn rule/layout/hash. Thêm một pending screen TRANSFER,không tự duyệt destination hoặc parent entry mới.
- R01V1.6 PDF24/25/26 physical,in25/26/27 đã đọc/mở;native189/223/224 đã mở. Package ZIP/group/comment là source facts;checksum/manifest/conflict/dependency/partial/rollback là target proposals. Materials là dependency bổ sung,không suy OEM có icon;SRC-07 còn mở.
- Model31 tests PASS:SHA-256 known vector/bytes/manifest tamper,path/resource/type/schema/profile,dependency closure/consent,snapshot catalog roundtrip,reference overwrite,tickets/session/caller/role,staging/cancel/receipt/replay,unknown/reconcile/partial/rollback. Browser12 groups PASS:actual DOM actions,84 native byte comparisons,VI/EN/Y/Y1-Y2,3 comparisons,responsive/no-JS/local-only.
- Prototype dùng envelope JSON fixture vớiSHA-256 thật,chưa ZIP decoding/OEM adapter/filesystem/USB/network/auth/durable transaction. Import identity mới vàunbound snapshot provenance/catalog,không Load/Use/Ready;tool geometryUsable=false. Machine parameters/offline-full/config/traces/backup/screenshots/parameter pictures đều gated,kể cả Setup;GAP13/16 riêng.
- BEFORE pin4.948 approved files trước sửa;delivery checker kiểm registry/history,nguồn,native,links vàvisual evidence. Một lượt đọc bổ sung metadata từng bị auto-review lỗi hạn mức;verifier đã chạy lại PASS sau đó,không bỏ qua review gate. Evidence tại drafts/v0.1/assets/transfer-gap12. NotebookLM chưa projectID;không dùng nguồn bị AGENTS loại trừ.60 product acceptance NOT_RUN;full_manual_parity=false.

## Checkpoint trước GAP12 — GAP11 đã duyệt C39, 10/11/2026

- User: “ok,duyệt GAP-11”. C39/APR-029 chọn [PB02-B02](approved/PB02/B02/REVIEW.html),[PB05-B04](approved/PB05/B04/REVIEW.html),[PB06-B03](approved/PB06/B03/REVIEW.html).11/42 task thiết kế DONE;GAP11 rời pending. GAP12 Transfer theo gói là task kế tiếp,PLANNED/chưa bắt đầu; không suy lời duyệt thành giao triển khai task12.
- Chốt đúng37 delta đã trình:PB02 PF24/PF28–35 changed vàFM01–24 new;PB05 PC31 changed/PC45 new;PB06 PD38/PD39 changed.118 rule inherited giữ nguyên toàn object,155 rule tổng.22 data,22 audit mới/32 C21 audit lịch sử,38 trạng thái/80 native giữ nguyên byte. Layout/actions ngoài entry tool không cascade.
- Bản trình trước freeze đạt model43 tests/browser15 groups. Ba candidate packages đã kiểm240 render frames khớp80 original mỗi gói,3 caller returns/owner,COMMITTING–UNKNOWN–reconcile,DXF draft-only,4comparisons/VI-EN/responsive/no-JS/local links.3.119 file approved cũ bất biến; C21/C31/C32 được copy nguyên byte trong từng inherited package. Hồ sơ C39_* tại drafts/v0.1/assets/pb02-gap11.
- Các working companions giữ byte trước duyệt làm provenance; không còn pending theo registry. Active chỉ là package được APPROVALS.md chọn. Prototype RAM chỉ phục vụ kiểm thiết kế, không được duyệt as-is thành phần mềm sản phẩm.
- Target sort/xóa thư mục rỗng M29/M30 đã duyệt; OEM gesture/icon vẫn thiếu bằng chứng. DXF chỉ receipt fixture tạo draft tool geometryUsable=false/metadata null, chưa parser/geometry engine hoặc native OEM compatibility. Storage/auth/durable transaction/recovery/controller/mapping/hardware vẫn chưa xác minh.60 product acceptance NOT_RUN;full_manual_parity=false.
- Transfer Import/Export theo gói/checksum/conflict/rollback thuộc GAP12;Backup/Restore thuộc GAP13. NotebookLM chưa có projectID. Không dùng nguồn bị AGENTS loại trừ; các checkpoint dưới giữ lịch sử tại thời điểm ghi.

## Checkpoint trước C39 — GAP11 sẵn sàng duyệt, 10/11/2026

- User: “ok,tiếp tục fix GAP 11 — PB02/thư viện: File Management và nhập/xuất”, sau đó “tiếp tục”. Đã dựng thiết kế và prototype RAM, chưa C39. [Mở so ảnh](drafts/v0.1/REVIEW-PB02-PROGRAMS.html) / [thử thao tác](drafts/v0.1/PB02-FILES-GAP11.html). Work plan tại drafts/v0.1/PB02_GAP11_WORK_PLAN.md.
- Active vẫn PB02-B01/C21,PB05-B03/C31,PB06-B02/C32;130 rule baseline có118 inherited nguyên,12 changed,25 new,tổng155. PB02:9changed/24new;PB05:PC31changed/PC45new;PB06:PD38/39changed. Các layout/action ngoài subset giữ baseline.
- 22 data,22 audit mới và32 C21 audit lịch sử;38 trạng thái/80 native VI/EN,Y/Y1-Y2;4 so sánh manual/active/delta. Đã mở9 full R01 PDF40/41/44/45/65–69,4 source natives và3 active natives. Hai context basic-single-EN được chụp mới từ frozen C31/C32, lưu tại draft và ghi provenance rõ.
- Model43 tests và browser15 groups PASS; kiểm actual DOM, local-only requests,80 byte comparisons,VI/EN,responsive,no-JS. Các log RED và kết quả nằm assets/pb02-gap11; delivery checker đối chiếu3.119 approved files với BEFORE, active registry/history và118 inherited rules.
- Preview/conflict/rename/skip/overwrite/schema/profile/role/stopped/caller/session/index đều có guard; STAGING có Hủy, COMMITTING/UNKNOWN cần receipt/reconcile. Import không Load/Use; snapshots giữ nguyên. DXF chỉ receipt fixture tạo draft tool geometryUsable=false/metadata thiếu null; chưa parser hoặc storage/hardware thật.
- M29/M30 OEM vẫn source gap, target sort/xóa thư mục rỗng đang trình; native schema chỉ fixture, chưa OEM compatibility/durable transaction. 60 product acceptance NOT_RUN;full_manual_parity=false.10/42 task thiết kế DONE,11 REVIEW_READY;12 Transfer và13 Backup chưa bắt đầu. NotebookLM chưa có projectID; không dùng nguồn bị AGENTS loại trừ.

## Checkpoint trước GAP11 — GAP10 đã duyệt C38, 10/11/2026

- User: “ok,duyệt , GAP-10/PB12,draft tiếp là fix gap nào”. C38/APR-028 chọn [PB12-B02](approved/PB12/B02/REVIEW.html). Chốt đúng hồ sơ GAP10 đã trình:24 rule C28 kế thừa nguyên,18 mới MS25–MS42,15 nhóm dữ liệu,18 audit,27 trạng thái và58 native VI/EN,Y/Y1-Y2 giữ byte.
- Wizard,No Axis,history/retention/delete/export và ACK/reset/recovery được duyệt đúng scope target design. Khoảng thiếu OEM, catalogue/mapping/clock/auth/storage/controller/HMI/motion/hardware giữ nguyên. 5s/30ngày/1000records không trở thành thông số máy đã xác minh. Full manual parity=false;60 product acceptance NOT_RUN.
- Kiểm trước freeze: model35/browser15 PASS. Gói candidate được kiểm đủ58 frozen↔source render frames trong cùng runtime,3comparison,VI/EN,local links/images/responsive vàACK/request/Stop. Giữ nguyên toàn bộ2.920 approved cũ, copy C28 trong inherited-c28; không render lại ảnh reviewed. Chứng cứ tại drafts/v0.1/assets/pb12-gap10/C38_*.
- Task10 DONE thiết kế, PB12 rời pending.10/42 task đã chốt. Draft kế tiếp theo kế hoạch là GAP11 — PB02/thư viện File Management và nhập/xuất: sourcesNC/USB/Network/Favorite,thư mục,Import/Export/Move,multi-select,schema/version/reference snapshots vàDXF tool contract. Task11 vẫn PLANNED/chưa bắt đầu: user đang hỏi gap kế tiếp, chưa giao bắt đầu.
- Transfer theo gói/checksum/conflict/rollback thuộc task12; Backup/Restore task13; không gộp vào File Management. NotebookLM chưa projectID. Các checkpoint dưới giữ lịch sử tại thời điểm ghi.

## Checkpoint trước C38 — C37 đã chốt / GAP10 REVIEW_READY,10/11/2026

- User: “duyệt GAP-07 và tiến hành fix gap tiếp theo”. C37/APR-027 duyệt đúng GAP07,59rule/18data/24audit/34states/68native.22C12 inherited vàMS01/C28 nguyên target_rule. PB01-B03 active; PB01-B02 có hai evidence href thiếu đích, được giữ nguyên vàB03 bổ sung hai file đó, không đổi scope hoặc ảnh. APR-027-PACKAGE ghi sửa gói, không suy approval mới.
- Model36 vàbrowser13 nhóm GAP07 PASS, C37 inheritance/native/166links PASS; browser68 frozen↔source PASS ởB03;22active registry PASS. B03 bổ sung đúng hai evidence href, C37 scope không đổi. Toàn bộ2.732approved trướcC37 vàB02 giữ byte. SourceSemi/gates/engine/auth/storage/hardware giữ phạm vi;60product acceptance NOT_RUN.
- GAP10 đã được giao: plan drafts/v0.1/PB12_GAP10_WORK_PLAN.md. Active PB12-B01/C28, PB01-B03/C37, P2C33 vàPB09/PB10C36. Nguồn local PDF19/83 vàcatalogue90–95; wizard OEM thiếu đủstep vàhistory OEM thiếu ảnh. Draft delta chưaduyệt, khôngC38.
- NotebookLM chưaprojectID; không controller/hardware hoặc sảnphẩm. Các checkpoint bên dưới giữ lịch sử tại thời điểm ghi.

### GAP10 — bản trình bổ sung cuối

- [Manual / C28 / delta](drafts/v0.1/REVIEW-PB12-MESSAGES.html) · [Prototype RAM](drafts/v0.1/PB12-GAP10.html) · [Event contract](drafts/v0.1/EVENT_CATALOGUE_CONTRACT.md). PB12-B01/C28 vẫn active;24 target_rule kế thừa nguyên,18 rule mới MS25–MS42,15 data,18 audit,27 states và58 native. REVIEW_READY/NOT_REVIEWED, chưa C38.
- Wizard chỉ đọc phản hồi; Indexation Aids OFF/UNKNOWN hoặc bị đổi thì không xác nhận từ helper. Nguồn đúng instance/session/seq/profile/axis, freshness mẫu5s; COMPLETE không Ready/Run. NoAxis/UNKNOWN làm vùng cữ mờ; rotary switch/handwheel/Teach và task34 giữ deferred.
- ACK/source-clear/latch/recovery/request/completion tách riêng. Reset recheck fresh matching evidence, event/version/revision/role, không fault active; fatal/unmapped giữ khóa. History30ngày/1000records là proposal; active/latch/unread/queue không purge. Delete exact-ID preview atomic; Export chỉ JSON snapshot clone, chưa file/USB hoặc package checksum.
- Storage lỗi giữ RAM và báo volatile; delete/policy lỗi giữ dữ liệu cũ. Auth/storage/controller/motion/HMI sản phẩm chưa triển khai. 60 product acceptance NOT_RUN; full_manual_parity=false. Service Logs/Transfer/Backup giữ task riêng.
- Model35 PASS; browser15 nhóm PASS gồm58stored-native byte comparisons, VI/EN,Y/Y1-Y2, queue/Stop/reset/delete/role/storage/export,review links/images/no-JS/responsive. Đã mở10contact sheets cuối đủ58native, native chọn lọc,3comparison vàdesktop/mobile/root/pending. VISUAL_REVIEW.json pinảnh đã xem.
- Lỗi policy invalid làm mấtbuffer được RED→GREEN; export thiếu code/severity vàhelper không recheck preference được tái hiện rồi sửa. Native cuối sửaStop che hếtIndex nền vàbannercondition đãclear. Logs trong assets/pb12-gap10. Không sửa package cũ. Index chỉ cònPB12 GAP10;9/42 task thiết kế đã chốt, GAP11 chưa bắt đầu.

## Checkpoint trước C37 — GAP09 đã duyệt C36,10/11/2026

- User: “ok,duyệt GAP-09 — PB09/PB10,next gap còn lại là những gap nào”. C36/APR-026 chọn [PB09-B04](approved/PB09/B04/REVIEW.html) và [PB10-B02](approved/PB10/B02/REVIEW.html). 64 native giữ nguyên byte; MF16 thay đúng target proposal,37 rule khác nguyên;13 NEW chia theo ownership (PB09 tổng28,PB10 tổng29).16data/21audit/7inherited traces giữ scope.
- MF16 Menu đích đã duyệt; thiếu nguồn danh sách OEM vẫn ghi riêng. MF17 giữ OPEN/HOLD_UNRESOLVED_PART. P13/grouped Y,force/clamp/crown/Trace và điều khiển máy thật giữ gate. Thresholds/source/stream/phase chỉ SIM; không hardware hoặc implementation sản phẩm.60product acceptance NOT_RUN;full_manual_parity=false.
- Freeze giữ toàn bộ2.521 approved cũ và224 prior draft files; original HTML/dossier/registry trước duyệt nằm trong assets/pb09-pb10-gap09/C36_*. Các package trước bất biến. Verification sau freeze dùng docs/tools/check_gap09_c36_approval.py và tools/check_gap09_c36_packages.cjs; kết quả trong assets/pb09-pb10-gap09/C36_*.
- Verification cuối C36 PASS: registry22active,451local references,64native hashes và128so sánh renderer frozen↔source trong cùng runtime; viewerVI/EN/responsive vàSIMhold/Stop PASS. Chi tiết [C36_FINAL_VALIDATION.json](drafts/v0.1/assets/pb09-pb10-gap09/C36_FINAL_VALIDATION.json). Có sai khác raster rất nhỏ ở viền logo khi so capture mới với ảnh archival, tái hiện cả trên draft; ghi trong C36_RASTER_DIAGNOSTIC.md, không thay ảnh reviewed hoặc hash.
- GAP07 vẫn REVIEW_READY/NOT_REVIEWED, là mục duy nhất còn trong pending index. GAP10–18 là các task thiết kế còn lại;19–23 bộ tính,24–28 nền tảng/triển khai/offline,29–40 deferred,41 rà đóng manual,42 hardware riêng. GAP10 PB12 là mục kế trong kế hoạch, có dependency07 chưa duyệt. User đang hỏi danh sách, chưa giao bắt đầu task10. NotebookLM chưa có projectID.

## Checkpoint trước C36 — GAP09 REVIEW_READY,10/11/2026

- User duyệt GAP08 và giao tiếp task kế; thêm “tiếp tục task”. C35 đã chọn PB03-B03/PB04-B02. Freeze giữ62native,2.095approved cũ vàGAP07 bytes; frozen package browser/links/lang PASS. Tổng approved2.521files. GAP07 vẫn chờ duyệt.
- GAP09: [manual/active/delta](drafts/v0.1/REVIEW-PB09-PB10-GAP09.html) · [SIM RAM](drafts/v0.1/PB09-PB10-GAP09.html) · [contract](drafts/v0.1/MACHINE_FEEDBACK_CONTRACT.md). Active PB09-B03/C17/PB10-B01/C18.38baseline refs,1changed MF16/13new/7inherited traces,16data/21audit/29scenario/64native VI/EN vàhai profile.39model/21browser groups PASS.
- Đã mở fullPDF11/12/13/17/22,nativeX00161/X00064/X00113,activePB09/PB10;8contact sheets đủ64native,fullnatives chọn lọc,3comparison vàmobile. MF16 Menu tối thiểu làproposal;MF17/right tab vẫn OPEN/mờ,không dựng nghĩaOEM. P13,force/clamp/crown/pedal/Trace giữscope/gate.
- Request hold cópointer owner,release/cancel/lostcapture/leave/blur/hidden/menu/route/permit/link/lease kếtthúc. Request/ACK khônglàStopped; freshmatchingSIMevidence/session/scope/seq mới xácnhận. Telemetryframeatomic/source/units/quality/time,actualkháccommand;Busy khôngMoving;noauto faultclear. Stop vẫnnhậnchạmtrênpopup.
- Các lỗi source-owner/stale flags/nullframe/DOMhold/overlay/focus/title/neutralstream được RED→GREEN; notes/evidence trong assets/pb09-pb10-gap09. BEFORE.json pin2.521approved và224prior draft files. KhôngC36,hardware/SDK/API/transport/mapping hoặc sảnphẩm.60product acceptance NOT_RUN. Task10 chưa làm;NotebookLM chưa projectID.

## Checkpoint trước GAP09 ready — C35 đã chốt

- User: “duyệt GAP-08 — PB03/PB04,và tiến hành fix gap tiếp theo”; thêm “tiếp tục task”. C35/APR-025 chọn PB03-B03 vàPB04-B02.106prior target_rule nguyên,12delta chung/6trace inherited/14data/18audit/62native không render lại.2.095approved cũ và120GAP07file giữ byte. Package viewer/prototype/links/lang PASS; approval verifier PASS. Tổng approved2.521files.
- GAP07 vẫn NOT_REVIEWED; user giao task09 riêng, không approval cascade. PB09-B03/C17/PB10-B01/C18/NAV-MENU-B01/C14 là inputs. Plan ở drafts/v0.1/PB09_PB10_GAP09_WORK_PLAN.md; BEFORE.json pin2.521approved và224prior draft files sauC35.
- Đã đọc/open R01PDF11/12/13/17/22, native X00161/X00064/X00113 vàactive native PB09/PB10. Thiết kế delta Menu riêng/manualhold lifecycle/request-vs-feedback/quality/time/phase; MF17/right tab vẫn thiếu nguồn, P13/force/clamp/crown/Trace giữ gate. ChưaC36, khônghardware/engine/runtime/storage/auth.60product acceptance NOT_RUN.

## Checkpoint trước C35 — GAP08 REVIEW_READY,10/11/2026

- User: “tiến hành fix GAP-08-PB03/PB04”. Task08 được ưu tiên trong khi task07 vẫn NOT_REVIEWED; không C35. Active PB03-B02/C34 (ngoài config kế thừa C26), PB04-B01/C25, PB08-B01/C27 và Preferences C33/C34 giữ nguyên.
- [So manual/active/delta](drafts/v0.1/REVIEW-PB03-PB04-GAP08.html) · [subset RAM](drafts/v0.1/PB03-PB04-GAP08.html) · [contract](drafts/v0.1/NUMERICAL_FLOW_CONTRACT.md).12delta mới/6mục inherited,106target_rule active nguyên,14data/18audit/28scenario/62native VI/EN và hai profile. Model31PASS/browser15nhómPASS; đã mở8contact sheets đủ62native, native full-size chọn lọc và4comparison/mobile. Chỉ kiểm hồ sơ/prototype.
- Copy có whitelist cả field ẩn và fail-closed schema; Insert/Create không tiêu ID trước commit; Undo/atomic/role/stopped/revision/signature. List/Attributes/Corrections chung RAM và caller refresh khi owned commit; List hiển thị snapshot bù đúng bend, không sửa nominal. Length/offset invalidates angle result/force-crown overrides; không engine.
- C34 Reset dùng nguyên model frozen; PA50 reset filters all OFF giữ C25, không đổi theo GAP07. Lỗi Copy target selection qua Retry/lang và keypad first-digit được tái hiện RED rồi sửa; logs/notes trong assets/pb03-pb04-gap08. SRC-09/PA49/OEM hidden schema/Page More vẫn giữ source gaps/gates.
- BEFORE.json pin2.095approved vàGAP07 bytes; docs/tools/check_pb03_pb04_gap08_delivery.py kiểm active/history/inherited/source/native/links. Không baseline mới, sản phẩm/storage/auth/engine/controller/hardware;60product acceptance NOT_RUN. NotebookLM chưa projectID. Task09 chưa thực hiện; GAP07/GAP08 cần quyết định scope riêng.

## Checkpoint trước GAP08 — C34 đã chốt, task07 REVIEW_READY, 10/11/2026

- User: “ok,duyệt PB-GAP-06 P5/P6,gap tiếp theo”. C34/APR-024 chốt P5/P6-B02 và đúng config integration PB03-B02 đã trình (9changed/2new,38C26 inherited); ngoài config giữ C26.73rule/16data/27audit/34case/68native mới nguyên byte. Package checker68renderer/Apply/caller/120C26native/links/lang/responsive PASS;1.690file trướcC34 giữ nguyên, tổng approved2.095file.
- Bản C26 gốc được copy byte-for-byte dưới PB03-B02/inherited-c26; các config snapshots cũ ghi SUPERSEDED_CONFIG_HISTORY. Không replay tools lịch sử. Một staging bị ngắt vì log stderr phụ chưa lưu; resume chỉ xác nhận file đã có trùng byte. Link JSON của candidate chưa active được finalize, lưu manifest/HTML trước sửa trong assets/pb11-gap06. Không sửa package đã được registry chọn.
- Task07 PB01 Numerical/input; active PB01-B01/C12, routeMessages theoPB12MS01/C28, Preferences C33 và configC34 làm dependencies. Đã đọc R01PDF12/29/30/31/32/60/61 và PDF37Copy; đã mở full page/native246 và baselineC12. Hai nguồn Semi hold>2s/>1s khác nhau được ghi source gap.
- Assets/pb01-gap07/BEFORE.json pin2.095approved vàregistry sauC34; PRIOR_MAINPAGE_ACTIONS.* giữ nguồn trước task07. Task07 đã REVIEW_READY/NOT_REVIEWED:59rule(22C12 inherited,1C28 inherited,26changed,10new),18data/24audit/34states/68native. Model36PASS/browser13groupsPASS;9contact sheets,fullnatives và3comparison đượcxem. Chưa C35. Không implementation sản phẩm, engine, auth/storage/router/runtime/controller/hardware.60product acceptance NOT_RUN.

- Bản xem: [manual/C12/draft](drafts/v0.1/REVIEW-MAINPAGE-ACTIONS.html). Keypad/Copy có validation, revision và atomic commit; thickness không Copy, filter Reset, dirty info guard và hold gestures đã kiểm RED→GREEN. Semi PDF12/32 giữ source conflict rõ; Up/gauge/F/More khóa. Bốn route C12 và MS01/C28 kế thừa nguyên. Final check ở assets/pb01-gap07/FINAL_VALIDATION.json; task08 chưa bắt đầu.

## Checkpoint lịch sử — task06 trước C34, 10/11/2026

- User: “duyệt PP-GAP-05 và tiếp tục gap tiếp theo”; ngữ cảnh xác định PB-GAP-05, không hỏi lại. Năm child B02 active ở C33/APR-023;51rule,34data,41audit,34case,68native nguyên byte.1.474file trướcC33 giữ hash; tổng approved1.690file. Package checker68renderer/clock/child partition/link/lang/responsive PASS.
- Common frozen viewer trong approved/PB11-P1/B02/REVIEW.html, các child có manifest/scope/native riêng; parent/P5/P6 không cascade. Mọi old baseline giữ nguyên. Native/prototype giữ nhãn trước approval; C33 duyệt thiết kế, không prototype-as-is/sản phẩm/hardware.
- Task06 theo PB11_GAP06_WORK_PLAN.md. Đã xem fullPDF20/21/32 (in21/97,22/97,33/97), X00146/X00155 và4native C20/C26. Source nói3defaults/create/up to3views; ghi interpretation và OEM gap rõ. Button capacity8 là demo C26, chưa policy sản phẩm.
- Working draft dùng assets/pb11-gap06, BEFORE.json pin1.690approved + registry sauC33, PRIOR_* giữ task05 và PB03 MD. Chuẩn P5/P6 C20, PB03 C26; không chọn draft theo tên mới nhất. Task06 REVIEW_READY/NOT_REVIEWED, chưa C34.73rule(38inherited/27changed/8new),16data,27audit,34case,68native. Model35PASS/browser15groupsPASS; source/approved/link proof trong assets/pb11-gap06/FINAL_VALIDATION.json.

- Đã kiểm thêm malformed/null/template/ID, restore dirty, profile return, scroll và selection identity bằng RED→GREEN. Browser kiểm shared buffer, stableID/quota,overwrite/reset/default/last,anchors/gates,caller/config revisions,restore,VI/EN,source comparisons,responsive/noJS.12contact sheets,fullnative chọn lọc và3comparison được xem. Product60NOT_RUN, engine/auth/storage/router/hardware còn dependency.

## Checkpoint lịch sử — task05 trước C33, 10/11/2026

- User: “duyệt tiếp PB06,chuyển sang GAP tiếp theo”. Chốt PB06-B02/C32:51rule/20data/24audit/36case/74native nguyên byte,125artifact/126file.34C24 inherited nguyên target rule/decision,7changed/10new. Bản mẫu package/link/renderer PASS,1.348file trướcC32 giữ nguyên; tổng approved1.474file.
- Task05 theo kế hoạch: năm child P1/P2/P3/P4/Clock,51rule gồm18inherited/23changed/10new;34data/41audit/34case/68native. Đã đọc/so fullPDF12,14–19,montage X00080 vàClock X00131 cùng5baseline native; nguồn bị che không dựng lại.
- kN/kN/m là proposal riêng, giữUNKNOWN dữ liệu cũ; default retract chưa đặt, counter UP/RESET chỉ seed part mới. BDC/index/touch/Up/pinch/retract sequence vẫn khóa theo dependency cụ thể. Clock calendar2000–2099, fixed UTC/+07 và Save RAM rõ ràng, không sửa OS/RTC. Aliases không chứa path.
- Model32PASS, browser14nhómPASS;68renderer,language/links/images/responsive/noJS, Next/Previous/Clock/dirty/Save/alias/defaults/gates đã kiểm. Đã mở12contact sheets chứa68native, cácnativefull-size và5comparison desktop/mobile. Check approved integrity/source/links cuối ở assets/pb11-gap05/FINAL_VALIDATION.json. Task05 REVIEW_READY chưa là user approval; không tạo baseline Preferences mới. Đang dùng inspire/project-dev-workflow/executing-plans/TDD/verification; project canonical không có git, không agent hoặc GUI.
- Generator/checker mới: prepare_pb11_gap05_dossier.py,build_pb11_gap05_review.py,check_pb11_gap05_model.cjs/check_pb11_gap05_browser.cjs. Trước task pin1.474approved và registry vào assets/pb11-gap05/BEFORE.json. P5/P6/parent/Materials baseline giữ nguyên.60product acceptance NOT_RUN, không implementation/engine/hardware.

## Lịch sử trước C32 — rà PB06, 10/11/2026

- User: “duyệt B05,tiếp tục gap PB06”. PB05 đã được duyệt ở C31/PB05-B03; đây là nhắc lại authorization đó, không tạo quyết định mới hoặc suy thành duyệt PB06. Giữ task04 REVIEW_READY/NOT_REVIEWED, task05 PLANNED.
- Tái hiện4 lỗi/case mới bằng RED trước sửa: Delete/Replace đã có preview vẫn commit khi buffer trở nên dirty; Save/Save as giữ nhãn REFERENCE trên dữ liệu đã nhập sửa. Ghi nhận tại assets/pb06-gap04/CONTINUATION_RED.log, draft/evidence trước rà giữ trong continuation-01.
- Đã chặn dirty tại model commit trước mọi ghi Delete/Replace; Cancel/Discard rồi thử lại vẫn được theo ticket hợp lệ. Save bản mới/sửa mang OPERATOR_INPUT_UNVERIFIED, derivedFrom ghi ID/revision nguồn, referenceEvidence giữ số gốc riêng. Snapshot chương trình và các cờ chưa xác minh giữ đúng trạng thái.
- Model26PASS, browser15nhómPASS;74native giữ nguyên byte và khớp renderer. Chỉ cập nhật contract/data đang trình và phần ghi nhận rà tiếp;34rule inherited C24 giữ nguyên,51rule/20data/24audit/36case không đổi. Bản so ảnh vẫn ở REVIEW-PB06-DIES.html.
- Hồ sơ/các liên kết/approval integrity được kiểm lại bởi check_pb06_gap04_delivery.py; toàn bộ1.348file approved và active registry/history C31 giữ nguyên. Product60NOT_RUN, không engine/controller/hardware.

## Checkpoint lịch sử — C30/C31, trước C32, 10/11/2026

- User duyệt Material Custom và giao gap kế tiếp, sau đó duyệt PB05 task03 khi đang hoàn thiện kiểm và giao tiếp task04. Đã chọn PB07-CUSTOM-B02/C30 và PB05-B03/C31; parent Materials PB07-B02/C29 giữ nguyên. Không khẳng định user đã xem từng native cuối của task03; timing/phạm vi được ghi trong C31 APPROVAL_SCOPE.
- C30:28rule/14data/22audit/24case/50native nguyên byte,91artifact/92file. C31:44rule gồm25C23 inherited/9changed/10new,18data/24audit bổ sung/32case/66native cuối nguyên byte,111artifact/112file. Các1.144file trướcC30 và1.236file trướcC31 giữ hash. Package renderer/link/Save/Replace/return PASS, task02/03 DONE thiết kế.
- Task04 đã REVIEW_READY trong draft: [so manual ↔ C24 ↔ gap04](drafts/v0.1/REVIEW-PB06-DIES.html), [thử VI/EN](drafts/v0.1/PB06-DIES.html), [MD](drafts/v0.1/PB06_DIES_REVIEW.md), [JSON](drafts/v0.1/PB06_DIES_REVIEW.json).51rule gồm34C24 inherited/7changed/10new PD42–PD51,20data,24audit targeted,36case và74native gồm2contextYđơn.42audit C24 giữ trong package cũ.
- V reference,Ve OEM,ngoặc và convention tách; không suy V24 sang Ve/ngoặc. Tải chỉ2rows kiểm pairing/angle distinct, graph vẽ marker dữ liệu, lookup trả raw/status với calculatedLimit=null. Manual60° có50 ởPDF42 và60 ởPDF43, không chọn một số làm calibration hoặc dựng70°→73. Model engine task22 chưa thực hiện.
- More/Basic giữ C24: More chỉBack, Basic Back candidate khác mở confirm một bend. Giữ punch/nominal/bù/actual, Ready=false. XS/RS/retract/L chỉmetadata, không contour/interlock. Operator được Replace, Die default filter; AND/exactLength/scopeP1–P3/ticket/stamps/atomicity là target proposals. C24 referenced-target overwrite và64Unicode code points được giữ, có regressionRED trước sửa.
- Model26/26PASS sau rà tiếp; browser15nhóm (13native/interaction+review+delivery),74renderer khớp. Kiểm input/unknown/role/caller/revision/Replace/Delete/failure, direct comparison/VI–EN/gallery/links/images/responsive/no-JS và pending/root. [Model](drafts/v0.1/assets/pb06-gap04/MODEL_VALIDATION.json), [browser](drafts/v0.1/assets/pb06-gap04/BROWSER_VALIDATION.json), [visual](drafts/v0.1/assets/pb06-gap04/VISUAL_REVIEW.md).
- Đã mở fullPDF42/43/44/45,nativeX00449/X00448/X00476/X00477 vàC24context,13contact sheets74ảnh, cácnativefull-size chọn lọc vàreviewdesktop/mobile. Caption chưa xác minh không bịnútche; C24nativeCSS có!important ẩn caption đã được override riêng trong draft, không sửa approved.
- Registry chỉ thêm PB06-GAP04 NOT_REVIEWED/REVIEW_READY;22active/503functions và historyC31 giữ nguyên.1.348approved files được đối chiếu với BEFORE.json; [FINAL_VALIDATION.json](drafts/v0.1/assets/pb06-gap04/FINAL_VALIDATION.json) ghi verifier/hash/link counts. Pending chỉ1PB06delta. Chưa C32/PB06-B02. Task05 PLANNED: PB11 P1–P4/Clock policy.
- Full manual parity=false. Transport/read failures,ACK/timeout,durable storage/concurrency/auth/index/schema/stopped thật còn dependency, chưaIO/hardware.60acceptance sản phẩm NOT_RUN; NotebookLM chưa projectID.

## Checkpoint lịch sử — C30 đã chốt, PB-GAP-03 đang thực hiện, 10/11/2026

- User duyệt PB-GAP-02 và giao tiếp gap kế tiếp. Đã chốt PB07-CUSTOM-B02/C30:28 rule,14 data,22 audit,24 tình huống,50 native nguyên byte; package91 artifact/92 file. 1.144 approved files cũ giữ hash. Package renderer, Save/return và viewer đã PASS. Parent C29 giữ nguyên.
- Task02 DONE về thiết kế. Task03 IN_PROGRESS theo plan: PB05 dữ liệu/thao tác chày. Đầu vào PB05-B02/C23, R01 PDF38/39/40/41/45 và X00401/X00402/X00433. Đã mở full-page và native, phân biệt H2 Head/H1 Shoulder với H nominal; ký hiệu L có số âm trong ví dụ nguồn.
- Đã pin1.236 approved files và registry C30 vào assets/pb05-gap03/BEFORE.json; giữ companion PB05 cũ trong BEFORE_* cùng thư mục. Đang làm delta, chưa có approval PB05 mới hoặc application/hardware thực.

## Checkpoint lịch sử — C29 đã chốt, PB-GAP-02 REVIEW_READY, 10/11/2026

- User duyệt nguyên văn “duyệt PB-GAP-01 — **PB07 Materials**  ,và bắt đầu gap tiếp theo”. Đã chốt PB07-B02/C29,42 native nguyên byte, package84 artifact/85 file. 1.059 file approved cũ giữ hash; package runtime/link/context đã PASS. Task01 DONE về thiết kế, không là nghiệm thu sản phẩm.
- Task02 đã dựng và kiểm trong draft: [hồ sơ so ba bản](drafts/v0.1/REVIEW-PB07-CUSTOM.html), [mẫu thao tác](drafts/v0.1/PB07-CUSTOM.html), [MD](drafts/v0.1/PB07_CUSTOM_REVIEW.md), [JSON](drafts/v0.1/PB07_CUSTOM_REVIEW.json). 28 rule gồm năm ID C20 được trình delta và23 ID mới CC06–CC28;14 nhóm dữ liệu,22 điểm audit,24 tình huống và50 native VI/EN, gồm hai context Y đơn.
- Giữ material/Default, ba bảng và Back của X00105. Có CRUD preset/điểm theo góc, signed input, blank khác0, khóa trùng decimal, Min/Max, bộ đệm theo material, Default snapshot/own cache, dirty guard, Save nguyên tử, quyền và conflict/retry. Template/effective data cũng kiểm theo material. Save tăng config revision riêng, không sửa library/part/calc snapshot.
- Manual PDF16/33/64, X00105 và child C20 đã mở; PDF64 là bù cữ, không là unit factor Custom. Đã mở chín contact sheet đủ50 ảnh và bảy native chọn lọc full-size, ảnh review desktop/mobile. Bảng so manual ↔ C20 ↔ delta đặt ngay phần đầu. Popup/Default/Save policy còn là target proposals, unit factor chưa xác minh, raw data không tạo số bù. [Ghi nhận visual](drafts/v0.1/assets/pb07-custom/VISUAL_REVIEW.md).
- Model có RED trước implementation, hai regression Default RED trước sửa và GREEN20/20. Browser17 nhóm PASS,50 ảnh khớp renderer; kiểm VI/EN/keypad/buffer/hủy/quyền/conflict/failure/empty/scroll, direct comparison, responsive/no-JS và delivery. [Model](drafts/v0.1/assets/pb07-custom/MODEL_VALIDATION.json), [browser](drafts/v0.1/assets/pb07-custom/BROWSER_VALIDATION.json).
- Registry thêm đúng một draft_reviews Custom NOT_REVIEWED/REVIEW_READY;22 active screens và history C29 giữ nguyên. Parent PB07-B02/C29, child PB07-CUSTOM-B01/C20 vẫn có hiệu lực riêng. Không tạo C30/child B02; task03 chưa bắt đầu. Root và pending trỏ đúng hồ sơ mới, approved PB07 mở đúng package C29.
- Kiểm cuối bảo toàn1.144 file approved so BEFORE.json, nguồn/dependency hashes và verifier; [FINAL_VALIDATION.json](drafts/v0.1/assets/pb07-custom/FINAL_VALIDATION.json) ghi kết quả và số liên kết thực tế. Work plan/checkpoint được cập nhật cho tiếp tục khi user xem/sửa/duyệt delta.
- Full manual parity=false. Chưa có storage/auth/engine/controller/hardware thực,60 acceptance sản phẩm NOT_RUN. Nội suy/bộ tính và tích hợp snapshot PB01/PB04/PB08 thuộc các task sau. NotebookLM chưa có project ID.

## Checkpoint lịch sử — PB-GAP-01 đã sẵn sàng duyệt, 10/11/2026

- Người dùng giao “ok,thực hiện task đầu tiên”. Đã thực hiện PB-GAP-01 trong draft, chưa tạo approval mới, chưa triển khai sản phẩm. [Hồ sơ so ảnh](drafts/v0.1/REVIEW-PB07-MATERIALS.html), [đặc tả](drafts/v0.1/PB07_MATERIALS_REVIEW.md), [JSON](drafts/v0.1/PB07_MATERIALS_REVIEW.json) và [bản thao tác](drafts/v0.1/PB07-MATERIALS.html).
- Có 24 rule gồm PB07-table/add/delete thay đổi, PB07-custom kế thừa C20 và 20 rule ML05–ML24 mới; 12 nhóm dữ liệu, 20 điểm manual, 20 tình huống và 42 native VI/EN, có hai context profile Y đơn. Chạm ô sửa, + nhập tên rồi đặc tính, trash xác nhận và chặn khi có tham chiếu hoặc index chưa đủ. Tên Unicode/kiểm trùng, đơn vị/chưa biết, validation range, quyền, revision, cancel/no-op, stale và lỗi ghi/retry có hành vi RAM thực.
- Thay thư viện không sửa current/saved/tool/calculation snapshots hoặc nominal của part, không làm stale kết quả khi input snapshot chưa đổi. Flow chủ động cập nhật snapshot/invalidate ở PB01/PB04 mới là hợp đồng tích hợp sau. Custom và Preferences là ảnh context approved có hotspot return, không mở editor task 02 hoặc thay thiết kế các trang đó.
- Đã mở source PDF vật lý 15/16/33 và X00094, native C20/C19 liên quan, bảy contact sheet chứa 42 ảnh và mười native chọn lọc đầy đủ; đã mở lại popup tên sau bổ sung hàng số và ảnh review desktop/mobile. Manual không có ảnh popup Materials add/edit/delete, các popup và policy chi tiết là target proposals. Full manual parity=false, không suy dấu ✓ thành toggle enable/disable OEM.
- Model có TDD RED trước implementation và GREEN 16/16. Browser kiểm native/VI/EN, thao tác cảm ứng tên S355, Unicode, range, quyền, reference/stale, ghi lỗi/retry, empty/scroll/reset, caller return, renderer, links/images/responsive/no-JS đã PASS cho bản mẫu. [Model](drafts/v0.1/assets/pb07-materials/MODEL_VALIDATION.json), [browser](drafts/v0.1/assets/pb07-materials/BROWSER_VALIDATION.json), [ghi nhận visual](drafts/v0.1/assets/pb07-materials/VISUAL_REVIEW.md).
- APPROVALS.md chỉ thêm phần draft_reviews/PB07-GAP01 để theo dõi scope đang trình; screens/history, manifest pins và 22 approval active giữ nguyên. Builder pending hỗ trợ delta của trang đã duyệt, sinh đúng một hàng PB07 bổ sung và vẫn giữ PB07-B01 ở bảng approved. OPEN-REVIEW có đường mở riêng, không có registry hoặc danh sách UI chờ duyệt thứ hai.
- Task 01 là REVIEW_READY, chưa DONE vì delta chưa có user approval. Task 02 vẫn PLANNED, không tự thực hiện. Không có auth/storage/backend/engine/controller/hardware thực, 60 nghiệm thu sản phẩm NOT_RUN. NotebookLM chưa có project ID.
- Kiểm cuối PASS, model 16/16 và 16 nhóm browser, 42 ảnh khớp renderer, 1.311 liên kết local hợp lệ. Đối chiếu byte đủ 1.059 file approved nguyên vẹn, screens/history trong registry giữ nguyên, chỉ có draft_reviews mới. [Bằng chứng cuối](drafts/v0.1/assets/pb07-materials/FINAL_VALIDATION.json) ghim source/dossier/review hashes. Đường từ pending và OPEN-REVIEW đều tới đúng dossier PB07 mới.

## Checkpoint lịch sử — lập task bổ sung sau audit, 10/11/2026

- Người dùng yêu cầu “vậy cần lên các task lần lượt để bổ sung các phần thiếu này”. Đã lập [kế hoạch 42 task](plan-manual-gap-completion.md) và [dữ liệu công việc](MANUAL_GAP_TASKS.json), bao phủ G01–G10 và đủ 30 nhóm catalogue nguồn. Đây là kế hoạch công việc, chưa phê duyệt các delta mới hoặc triển khai sản phẩm.
- Thứ tự gồm 01–06 dữ liệu/thiết lập, 07–11 luồng Numerical/file, 12–18 dịch vụ và rà thiết kế, 19–23 bộ tính/kiểm chứng, 24–28 HMI/triển khai/nghiệm thu offline/interface, 29–40 các nhánh mở rộng đã để sau, 41–42 rà đóng gap và chuẩn bị procedure hardware riêng. Dependency được ghi ở từng task, nghiên cứu bộ tính có thể bắt đầu khi đầu vào đã đủ mà không phải chờ các trang Service.
- Mỗi task có phạm vi, action checklist, đầu ra cụ thể, trang manual, dependency và điều kiện hoàn tất. 1 task READY, 28 PLANNED, 12 DEFERRED và 1 SEPARATE_PHASE, chưa có task bổ sung DONE. Không đặt thời hạn hoặc phần trăm tương đương OEM khi chưa có dữ liệu.
- Task tiếp theo PB-GAP-01 đọc PB07-B01/C20, làm delta thêm/sửa/xóa vật liệu và snapshot/reference policy. Đầu ra khi thực hiện sẽ ở drafts/v0.1/PB07_MATERIALS_REVIEW.md/json, PB07-MATERIALS.html, REVIEW-PB07-MATERIALS.html và assets/pb07-materials. Chỉ lập task trong lượt này, chưa tạo các dossier/ảnh mẫu đó.
- [NEXT_TASK_BRIEF.md](NEXT_TASK_BRIEF.md) đã có đầu mục hiện hành, brief 08/11 giữ lại làm lịch sử. OPEN-REVIEW có đường vào kế hoạch. Kế thừa các quyết định C12–C28, không hỏi duyệt lại rule đã chốt. Sau user approval thật cho delta mới mới tạo baseline kế tiếp và cập nhật pending.
- Numerical, air bending, hai cấu hình Y/Y1-Y2, X/R/Z1/Z2, VI/EN và mm giữ nguyên. Góc–độ sâu/bù thật là yêu cầu bản đầu; lực/crowning/khai triển có scope riêng. Chưa chọn runtime/panel model, task 24 phải giải quyết trước scaffold. Task 28 chỉ khảo sát/offline, task 42 chỉ lập procedure. Chưa có ủy quyền hardware.
- NotebookLM chưa có project ID. Nguồn audit R01 và các hồ sơ bộ tính/HMI hiện có được giữ làm đầu vào. APPROVALS.md, các package approved, ảnh/audit đã chốt và danh sách UI pending không được thay đổi bởi kế hoạch này.
- Kiểm kế hoạch PASS, đủ 42 ID/anchor, dependency không có vòng lặp, G01–G10 và cả 30 nhóm nguồn đều có task cụ thể ngoài task audit tổng kết. Đã kiểm 1.033 liên kết local trong kế hoạch/brief. 1.059 file approved, registry, manual và HTML audit nguyên hash. Không tạo dossier/ảnh PB07 hoặc chạy sản phẩm trong lượt lập task. [Bằng chứng kiểm tra](MANUAL_GAP_PLAN_VALIDATION.json).

## Checkpoint lịch sử — rà toàn bộ approved với manual, 09/11/2026

- Theo yêu cầu rà toàn bộ docs/approved, chọn đúng 22 entry active từ APPROVALS.md và kiểm kê 450 mục chức năng. Ba gói PB05-B01, PB09-B01 và PB09-B02 chỉ là lịch sử. Không tạo phê duyệt mới, không thay scope hoặc baseline.
- [Báo cáo](drafts/v0.1/APPROVED_MANUAL_AUDIT.html) có bảng từng gói, đối chiếu 30 nhóm catalogue nguồn, 21 cặp ảnh manual ↔ UI đã duyệt và danh sách 450 target rules có thể tìm kiếm. [JSON bằng chứng](drafts/v0.1/APPROVED_MANUAL_AUDIT.json) giữ kiểm kê, hashes, giới hạn phương pháp và tham chiếu nguồn.
- Kết luận chưa đầy đủ so với toàn bộ manual. Có 16 nhóm được bao phủ một phần, 4 nhóm mới có đường vào và 10 nhóm để sau hoặc cần cấu hình khác. Đây là số nhóm tài liệu, không là phần trăm hoàn thành. Thiếu đáng chú ý gồm CRUD/bảng bù vật liệu, các trang Service/Transfer/Statistics/Backup, file manager mở rộng, trường chày/cối, policy Preferences, một số control Numerical và wizard/dữ liệu Messages. Engine góc–độ sâu/lực/crowning/bù và ứng dụng tích hợp chưa có.
- Đã hòa giải A47 → MS01/C28, các dialog PB02/C21 và editor giới hạn PB03/C26. Các quy tắc đích đã duyệt giữ hiệu lực, bằng chứng OEM còn thiếu được ghi riêng. Group/Batch, đồ họa/sequence/collision, Stations và các tùy chọn cơ khí giữ backlog đã để sau. Phạm vi đầu Numerical, air bending, X/R/Z1/Z2 không đổi.
- Kiểm integrity active PASS, kiểm artifact nội bộ cả 25 package PASS. Giữ nguyên 1.059 file approved và APPROVALS.md, hash toàn cây 1b2ce09e2757daaeec1621b7bf091aa4bd73de8d2f582e22b8193a1a134dd272. Bốn contact sheet với 21 ảnh đại diện và các trang nguồn chọn lọc đã được mở để rà, không khẳng định kiểm pixel toàn bộ native/manual. Cả 22 manifest implementation_verified=false, 60 nghiệm thu sản phẩm vẫn NOT_RUN theo hồ sơ.
- Kiểm báo cáo trên trình duyệt PASS, 1.122 liên kết/anchor hợp lệ, 42 ảnh so sánh tải được, đủ 450 target_rule khớp manifest. Tìm kiếm và bố cục 1440/1024/768/390 px, chế độ không JavaScript và link từ OPEN-REVIEW đã kiểm. Đã mở ảnh báo cáo desktop/mobile và cặp vật liệu để rà. [Kết quả kiểm](drafts/v0.1/assets/approved-manual-audit/BROWSER_VALIDATION.json). Đây là kiểm hồ sơ, không là nghiệm thu sản phẩm.
- Ưu tiên đề xuất tiếp theo là đóng thiếu sót phục vụ Numerical/air bending, trước hết vật liệu, trường dụng cụ và policy thiết lập cần cho bộ tính. Báo cáo chưa tự mở scope hoặc triển khai các nhánh để sau.

## Checkpoint lịch sử — PB12 đã duyệt C28, 09/11/2026

- Người dùng xác nhận “ok,duyệt PB12”. APR-018/C28 chọn [PB12-B01](approved/PB12/B01/REVIEW.html) đúng bản vừa sửa so ảnh trực tiếp. Có24 quy tắc MS01–MS24,8 nhóm dữ liệu,17 audit,29 tình huống và66 ảnh (58 native VI/EN,6 popup,2 dải cảnh báo). Ảnh giữ nguyên byte; gói111 file/110 artifact.
- Chốt các target rules và thích nghi đã trình, gồm route dòng thông báo → PB12 ở MS01. Bằng chứng OEM về lịch sử/ACK/Reset vẫn thiếu theo audit; wizard index, No Axis, catalogue/mapping/recovery máy thật và retention giữ phụ thuộc đã ghi trong [SPEC](approved/PB12/B01/SPEC.md).
- Cả12 nhóm trang hoàn tất duyệt thiết kế trong scope từng baseline, pending trống. Thiết kế PB12 được chốt với các giới hạn đã trình. Full manual parity=false;60 nghiệm thu sản phẩm NOT_RUN. Việc triển khai sản phẩm, tính toán và hardware vẫn có phạm vi/phụ thuộc riêng.
- Bản thao tác trong package dùng ảnh nền đã giữ cùng gói. Native UI và logic mẫu giữ đúng bản đã trình, chỉ đổi đường dẫn nền cho gói tự mở được. Các phê duyệt trước C28 được bảo toàn.
- Kiểm sau chốt PASS. 948 file approved trước C28 giữ nguyên hash, 66 ảnh khớp byte và render lại trong bộ nhớ khớp toàn bộ; 22 entry approved, pending0. Các link, popup EN/ACK/nguồn hết điều kiện/quay về, mobile và no-JS đã kiểm. Báo cáo tại drafts/v0.1/assets/pb12/C28_VALIDATION.json, ảnh c28-approved-desktop.png đã mở để rà.

## Checkpoint lịch sử — PB12 đã dựng draft và rà manual, 09/11/2026

- Theo phản hồi của người dùng về phần so ảnh khó thấy, đã đưa năm cặp manual–draft lên trước bảng audit, mở đầu bằng popup sản lượng; thêm nút So UI manual ↔ UI draft, VI/EN và link full-page manual. Dải cảnh báo sync có hai crop lấy từ DOM thật. Mục lịch sử có khung trái ghi rõ chưa có ảnh UI OEM. 58 native và sáu popup giữ nguyên hash.

- Người dùng giao triển khai PB12 và yêu cầu so với manual để tìm phần thiếu. [Bộ so ảnh PB12](drafts/v0.1/REVIEW-PB12-MESSAGES.html) có 17 điểm audit, 24 quy tắc MS01–MS24, tám nhóm dữ liệu, 29 tình huống và 58 ảnh native VI/EN cùng sáu ảnh popup cắt theo vùng thực. [Thử thao tác](drafts/v0.1/PB12-MESSAGES.html).
- Đã dựng dòng thông báo trên Numerical, popup vàng sản lượng/lấy chuẩn/Batch, hàng đợi, timer riêng Batch, hiện hành/lịch sử/chi tiết, ACK và Reset mô phỏng. Có sáu nhóm C27, ví dụ warning/simple/fatal và mã Controller13/Beam13 khác family. Bổ sung thông báo graphic/sequencing/station/no-axis khi rà sâu.
- Đã đọc tập nguồn R01 ghi ở PB12_REVIEW.json. Đã mở toàn trang 13/19/29/30/36/37/52/63/71/74/83/90–95 và các ảnh nhúng liên quan. Đã mở các native/popup và ảnh review chọn lọc, không khẳng định mở từng ảnh native ở kích thước gốc. Nguồn, hashes và kiểm tra layout có trong assets/pb12/SOURCES.json và VALIDATION.json.
- PB12 còn các khác biệt/thiếu đã liệt kê. Lịch sử/ACK/clear/latch/reset OEM chưa có ảnh và mô tả đầy đủ; A47 → Messages vẫn là đề xuất PB12. Wizard index, vùng cữ mờ/tam giác No Axis, Batch/counter, cycle phase, catalogue/mapping lỗi thật và recovery chưa tích hợp. Retention ngoài RAM, dung lượng, xóa/xuất và quyền quản trị còn mở.
- Kiểm bản mẫu gồm tám nhóm logic và bảy nhóm browser PASS, 66 ảnh có hash, gồm hai crop dải cảnh báo bổ sung. Full manual parity=false. PB12 vẫn NOT_REVIEWED, registry/baseline C27 giữ nguyên, 60 ca nghiệm thu sản phẩm NOT_RUN. Người dùng xem bản cụ thể rồi cho quyết định tiếp.

## Checkpoint lịch sử — PB08 Corrections đã duyệt C27, 09/11/2026

- Quyết định APR-017/C27 ghi nhận lời duyệt “ok,đồng ý duyệt PB08”. [PB08-B01](approved/PB08/B01/REVIEW.html) là hồ sơ có hiệu lực cho sáu luồng, 20 quy tắc CR01–CR20, tám nhóm dữ liệu và 30 ảnh VI/EN của 15 tình huống trên F5/F6. Ảnh giữ nguyên byte từ bản đã trình.
- Reset chỉ xóa bù từ góc của bước hiện tại. Copy giữ nguồn đo, tính kết quả riêng cho từng đích đủ điều kiện. Giá trị trong PB08-SAMPLE-01 là mẫu. Bộ tính, phép đo độc lập từng phía, bù chiều dày, giới hạn đồng bộ, mapping và phần cứng vẫn có các phụ thuộc đã ghi trong [đặc tả chốt](approved/PB08/B01/SPEC.md).
- PB12 Messages là nhóm cuối còn chờ duyệt. Sáu nhóm thông báo trong hồ sơ PB08 là đầu vào cho PB12. 60 ca nghiệm thu sản phẩm vẫn NOT_RUN.

## Checkpoint lịch sử — PB08 Corrections trước C27, 09/11/2026

- Đã dựng [hồ sơ đối chiếu PB08](drafts/v0.1/REVIEW-PB08-CORRECTIONS.html) và [bản thao tác](drafts/v0.1/PB08-CORRECTIONS.html) theo thứ tự người dùng đã chọn. Sáu luồng gồm tổng quan, góc đo, mode bù, bù trục, Reset/Copy, lỗi và quay về Numerical. Pending còn PB08 rồi PB12.
- Đã xem toàn trang R01 PDF vật lý 37, 62–64 và ảnh nhúng X00715/X00736/X00749. Hồ sơ có 20 quy tắc, 8 nhóm dữ liệu, 6 nhóm thông báo để đối chiếu khi làm PB12 và 30 ảnh Việt/Anh 1280 × 800 của 15 tình huống. Có F5/Y và F6/Y1–Y2. Các trang đi/đến Numerical và Bend List là bản rút gọn phục vụ kiểm tra ngữ cảnh.
- Bộ trả lời PB08-SAMPLE-01 chỉ dùng dữ liệu mẫu. Chưa xác minh solver, quy ước đo nhiều vị trí, chính sách bù chiều dày, mapping, giới hạn hoặc khả năng máy thật. Bù chép theo bước nguồn, chưa có phép đo vật lý tại đích. Phiên thử lưu trong RAM; hồ sơ PB08 chờ duyệt UI/function, chưa có baseline. 60 ca nghiệm thu sản phẩm vẫn NOT_RUN.
- Kiểm bản mẫu và hash ảnh nằm trong [báo cáo PB08](drafts/v0.1/assets/pb08/VALIDATION.json). Bước tiếp theo là rà bản cụ thể, tập trung phạm vi Reset và Copy, ba mode và các ô bị khóa. C26/PB03 cùng các phê duyệt trước giữ phạm vi đã ghi.

## Checkpoint lịch sử — PB03 đã chốt C26, 09/11/2026

- Người dùng: “ok,đồng ý duyệt toàn bộ PB03 vừa được cập nhật”. Các xác nhận lặp cùng nội dung được ghi một lần APR-016/C26. [PB03-B01](approved/PB03/B01/SPEC.md) active: UI/function/data APPROVED đúng bản đã trình.
- [Bản chốt có ảnh](approved/PB03/B01/REVIEW.html):47/47 BL01–BL47,18 nhóm dữ liệu,59 tình huống,120 native1280×800,40 điểm manual và39 nhóm điều khiển; navigation/entry và27 tiêu chí thiết kế đúng scope đã trình. Package234 file/233 artifact.120 native và9 ảnh nguồn sao nguyên byte, không render lại.661 approved trước C26 giữ nguyên.
- Chấp thuận các UI thích nghi, target proposals, subset/receipt/gate và giới hạn đã trình. DESIGN01 nay là target proposals đã duyệt, không hỏi lại47 rule vì dependency chưa thực thi. Hidden copy fields/defaults/Reset/last-view/capacity/Page More/Semi-auto vẫn chưa xác minh; Numerical/Attributes/Status/graphic/keypad và các nút máy/phụ giữ đúng scope riêng.
- Full manual parity=false;60 nghiệm thu sản phẩm NOT_RUN. Không duyệt prototype-as-is, solver/implementation/runtime/HMI/controller hoặc hardware. Không cascade sang PB01/PB04/PB10/PB11; C19/C20/C25 và initial Numerical/air giữ nguyên.
- Companion có nhãn C26 trỏ package; native prototype/PNG không thay đổi. Builder/capture có guard ngăn authoring sau duyệt. Kiểm sau chốt ở assets/pb03-bend-list/C26_VALIDATION.json vàC26_BROWSER_VALIDATION.json.
- Kiểm sau chốt:2653 kiểm integrity/guard PASS và718 kiểm browser/link/layout PASS.120 native/9 ảnh nguồn khớp hash,661 approved cũ và895 approved tổng giữ nguyên; ghi một C26, pending chỉ PB08/PB12. Đã mở ảnh c26-approved-desktop.png để rà trang chốt.
- Pending còn PB08/PB12. Ưu tiên kế tiếp PB08 — Corrections; chưa bắt đầu draft mới trong lượt ghi phê duyệt. NotebookLM chưa ID; không đổi xác thực.

## Checkpoint lịch sử — PB03 rà UI/function/button trước C26, 09/11/2026

- Người dùng yêu cầu đối chiếu UI/function/button PB03 với manual gốc trước khi duyệt, rồi nhắc tiếp tục. Đã rà47 chức năng BL01–BL47 và39 nhóm điều khiển, gồm vùng/nút toàn cục có trong nguồn. **Kết luận: chưa khớp toàn bộ OEM.** PB03 vẫn NOT_REVIEWED; không tạo approval/baseline hoặc sửa registry.
- [Báo cáo so ảnh, từng nút và các khác biệt](drafts/v0.1/PB03_PREAPPROVAL_AUDIT.html) · [Bộ xem hiện hành](drafts/v0.1/REVIEW-PB03-BEND-LIST.html) · [Thử thao tác](drafts/v0.1/PB03-BEND-LIST.html). Hiện47 chức năng,18 nhóm dữ liệu,40 điểm manual,59 tình huống,120 native1280×800 VI/EN và viewY đơn. Bản36/78 trong các checkpoint trước là lịch sử.
- Đọc R01 V1.6 PDF vật lý12–13/20/21/29–32/37/57; mở full-page12/13/20/21/29/30/32/37/57. Rà10 contact sheets và6 native hiện hành chọn lọc; đã xem3 ảnh report desktop/differences/mobile. Không tuyên bố mở từng120ảnh ở kích thước gốc. PREAPPROVAL_VISUAL_REVIEW.json ghi ảnh/hash thật.
- Tái hiện8 lỗi trước sửa (PREAPPROVAL_FAIL.json), sau sửa9/9 ca đạt: toolbar giữ nhóm Beam/List/Gauge trái và Attributes/graphic/Start phải; Undo trong khoảng trống; thêm preview buffer nút; highlight số extra; Enter Goto/final đúng action; mũi tên Status Back về caller; hold Numerical dùng chung gate với List; giữ scroll Selected/Available. Ngưỡng1s trong fixture chỉ chặn click, không chốt OEM/Semi-auto. Hai pin ảnh Skip đã đồng bộ sau capture.
- BEFORE_PREAPPROVAL_AUDIT.zip giữ188 file trước sửa.19 model OEM,21 browser mở rộng,21 hồi quy trước và9 ca lần này PASS; kiểm viewer/native/link/protection1847 PASS; kiểm report39 nhóm/47function/responsive/links/pins/protected1166 PASS.240 pin nguồn/đích khớp;671 approved/registry/manual và1081 protected cũ giữ nguyên. Verifier approval được chạy lại khi bàn giao. Đây là kiểm bản mẫu/tài liệu,60 acceptance sản phẩm NOT_RUN.
- Chưa khớp UI nguồn: nhãn chữ thay icon cột, Undo/slider/sticky header bổ sung; editor dùng+/− chung cho context active, dropdown và Apply/Cancel/Save; popup/keypad là thiết kế đích; Numerical/Attributes/Status là subset; graphic schematic và glyph⊕ thích nghi. Source có hàng Selected trống nhưng chưa đủ bằng chứng khẳng định spacer/default. Không tự sửa các package C20/C25/PB01/PB10.
- Các phần chưa đủ: Menu/Part chỉ receipt; Quick access/F1–F4/cleaning/capture, Page More/Manual/Aux/gauge/Beam/Start còn gate/thiếu destination. Chưa full keypad Reset/Copy-to-all hoặc mọi mode Y/X,3D/geometry/solver/runtime. Hidden copy fields/defaults/Reset/last-view/capacity/Semi-auto chưa xác minh trên OEM đúng version. Full manual parity=false; không lấy số PASS để tự kết luận tương đương hoặc duyệt.
- Bước tiếp: người dùng kiểm báo cáo39 nhóm và47function, phân biệt chỗ theo manual, thích nghi đích, thiếu/gate và chưa xác minh. Nếu yêu cầu khớp toàn OEM, còn phải xử lý các mục nêu rõ; không ghi rằng bản này đã đạt yêu cầu đó. Chỉ freeze đúng scope/ảnh sau phê duyệt thật. NotebookLM chưa ID; không đổi xác thực. Chưa triển khai sản phẩm hoặc chạy máy.

## Checkpoint lịch sử — PB03 đã double-check 36 chức năng, 09/11/2026

- Người dùng yêu cầu double-check các function/thao tác PB03 với manual rồi nhắc tiếp tục task. Đã rà36contract BL01–BL36, sửa10nhóm lệch/lỗi/mô tả thiếu rõ ngay trong draft. PB03 vẫn NOT_REVIEWED, không ghi phê duyệt/baseline mới; registry và661fileapproved giữ nguyên.
- [Báo cáo từng function và trước/sau](drafts/v0.1/PB03_FUNCTION_DOUBLECHECK.html) · [So ảnh hiện hành](drafts/v0.1/REVIEW-PB03-BEND-LIST.html) · [Thử thao tác](drafts/v0.1/PB03-BEND-LIST.html). Có16nhóm dữ liệu,34điểm manual,38tình huống và78native1280×800 VI/EN + viewYđơn.
- Lệch nguồn rõ nhất BL30: PDF12/in13 xác định khung mũi tên là Status pages zone, tap từ mọi trang mở Status. Đã sửa tap→PB10 receipt theo A07. Không còn SRC04 chưa biết nghĩa. Long hold vẫn giữ A08 OPEN: PDF12>2s/Status vàPDF32>1s/nút khác; fixture chặn giữ từ1s chỉ để giải thích, không chọn threshold/chuyển Semi-auto sản phẩm. Không sửa PB01 hoặc PA49.
- Sửa mất scroll sau chọn/popup/Hủy/language/view; Next đưa dòng vào vùng nhìn; note đổi VI/EN đúng; graphic nominal warning theo PDF30; gate colors đúng; ANGLE/X ABS rõ theo A17/A21; Skip=false khác null; cả link prototype vàPDF đi đúng state/lang/profile/page. Function metadata không áp mutation gates cho read/view/route.
- BEFORE_DOUBLECHECK.zip giữ99file của draft trước; DOUBLECHECK_BEFORE.json ghi13case FAIL/21trước sửa. Sau sửa21/21case bổ sung PASS;14modelcase PASS;1613browser/pin/protection checks PASS.78native khớp renderer,36functioncards đủ, report responsive/no-JS/local links, không browser/network error.1081protectedfile nguyên byte; verifier approval PASS. Báo cáo trung gian giữ để tra cứu.
- Đã đọc lại General Navigation, List customization/overview, Numerical, mode/X, special/Step và Corrections; mở PDF12/20/21/30/37/57/63,7contact sheets cuối vànative/report chọn lọc. VISUAL_REVIEW.json ghi ảnh cụ thể. RootOPEN-REVIEW vàpendingindex cập nhật đúng draft; pendingvẫn3nhóm PB03/PB08/PB12,19entryapproved.
- Giữ các giới hạn: default3/create-new vs up-to3 vàPreferences C20; copy/reset/preview/Undo/last-row/role/stopped là target proposals; graphicbase reorder/chuyển final giới hạn C25; routes dùng receipt, chưa editor/router/storage. Fullmanualparity=false;60acceptance sản phẩmNOT_RUN. Chưa implementation/solver/HMI/runtime/controller/hardware. NotebookLM chưa ID, không đổi xác thực.
- Bước tiếp: anh kiểm bản double-check hiện hành, phản hồi theo BL/F/state. Chỉ freeze đúng bản đã trình khi có phê duyệt; không dùng PASS của fixture để tự tạo approval.

## Checkpoint lịch sử — PB03 draft sẵn để kiểm tra, 09/11/2026

- Người dùng yêu cầu tiếp tục sau PB04. Đã soạn [PB03 — Bend List](drafts/v0.1/REVIEW-PB03-BEND-LIST.html), [prototype tương tác](drafts/v0.1/PB03-BEND-LIST.html) và [dossier](drafts/v0.1/PB03_DOSSIER.html) tại E:. PB03 UI/function/data vẫn NOT_REVIEWED; không có approval hoặc baseline PB03.
- Có36contract BL01–BL36,16nhóm dữ liệu,30điểm manual,32tình huống và66native1280×800 Việt/Anh + viewYđơn. [Đặc tả](drafts/v0.1/PB03_BEND_LIST_REVIEW.md) / [kế hoạch](drafts/v0.1/PB03_WORK_PLAN.md). Tất cả authoring/model/checker/images/evidence ở drafts/v0.1.
- Đã đọc và mở R01 PDF20/21/29/57 (in21/22/30/58) vànativeX00146/152/660. Giữ strip/header/bảng/highlight/toolbar nguồn; VI/EN, snapshot tool, slider, Undo và các popup là thích nghi/đề xuất ghi rõ. Không sửa ô inline; Numerical/Attributes/Preferences dùng return receipt, chưa router sản phẩm.
- Numerical/air là luồng đầu; extra-in-graphic là fixture riêng cho nhánh để sau. Add/reset/delete/reorder/preview/Undo/role/stopped/revision/error là target contracts. Nhóm pre/final,6×15°Step vàhemming dùng số mẫu riêng, giữ original/group/child IDs và bảo vệ ràng buộc C25; không importPB04 hoặc solver.
- Mâu thuẫn default3/create-new(PDF20) vs up-to3(PDF21) giữSRC03 vàOPENPB11-P5C20. Ba fixture không xác định maximum/defaultmáy. Glyph vòng List giữSRC04/annotation; không gán reset/recompute/reverse/repeat. BendModeOEM chưa mapping, TDC/axis/correction/force unknown hiển thị—; kN chỉ nhãnfixture, không chốt lạiC19/C20.
-14kiểm hành vi model PASS;1500kiểm browser/pins/protection PASS.66native render lại trong bộ nhớ khớp pin,36functioncards,VI/EN/4viewport/no-JS/local links; không lỗi browser/network.1081file protected gồm661fileapproved vàregistry/companion giữ nguyên. verify_approvals.py PASS. Lỗi tràn390px do text dài được tái hiện/sửa wrap; failure report vẫn ở assets/pb03-bend-list.
- Đã mở6contact sheets, native chọn lọc vàcomparison; ghi [VISUAL_REVIEW.json](drafts/v0.1/assets/pb03-bend-list/VISUAL_REVIEW.json). Chưa có human fidelity approval. RootOPEN-REVIEW vàpendingindex dẫn đúngPB03; pendingvẫn3nhóm PB03/PB08/PB12,19entryapproved.
- Bước tiếp: anh kiểm bảng→view→thêm/xóa/dời/Undo→nhómPB04→graphicextra vàBL01–BL36. Chỉ freeze sau phê duyệt đúng bản này; giữmọi packagecũ bấtbiến. Fullmanualparity=false,60acceptance sản phẩmNOT_RUN; chưa implementation/solver/runtime/HMI/controller/hardware. NotebookLM chưa cónotebookID, không đổi xác thực.

## Checkpoint lịch sử — PB04 đã chốt C25, 09/11/2026

- Người dùng: “đồng ý và duyệt PB04”. Đã ghi một lần APR-015/C25, [PB04-B01](approved/PB04/B01/SPEC.md) active; UI/function/data APPROVED đúng bản completion vừa trình.
- [Bản chốt có ảnh](approved/PB04/B01/REVIEW.html):57/57 PA01–PA57,18 nhóm dữ liệu,62 tình huống và126native1280×800. Package200file/199artifact,126ảnh sao nguyên byte; không render lại sau duyệt.461fileapproved trước C25 giữ nguyên.
- C25 chốt các target rules và khác biệt/gate đã trình, gồm force/crown/counter/Step/special/group/undo/dwell. Force42kN/crown0.2mm/maximum6×/segment0.65mm/child15° vẫn là dữ liệu mô phỏng, không solver đã xác minh. C19/C20/default máy giữ scope riêng.
- PA26/SRC-09 và PA49/nghĩa-vùng chạm glyph OEM vẫn chưa xác minh; phương án đích được duyệt rõ, không tự kết luận nguồn. OffsetPP chỉ fixture bottoming riêng, initialairkhôngđổi; closure hemming không giả góc số. Motion/runtime/storage/router/capability/datum/limits/model thật còn dependency kỹ thuật.
- Không hỏi lại57rule đã chốt chỉ vì dependency chưa triển khai. Không duyệt prototype-as-is, triển khai sản phẩm, HMI/controller hoặc hardware; không cascade tới PB01/PB03/PB08/Preferences. Full manual parity=false;60acceptance sản phẩmNOT_RUN.
- Companion có nhãn C25 vàtrỏ package. Native HTML/capture giữ nguyên; builder/capture chặn sau phê duyệt. Kiểm sau C25 dùng verify_pb04_approval_c25.py/check_pb04_approved_c25.cjs; báo cáo nằm ở assets/pb04-attributes.
- Kiểm sau chốt:2537 integrity/guard checks PASS và589 browser checks PASS;62 state/57function đủ,126native render trong bộ nhớ khớp bản frozen;no browser/network error,ảnh hoạt động cảno-JS và3viewport.461fileapproved cũ/661fileapproved tổng và658protectedfile ngoài registry giữ nguyên.
- Pending còn3nhóm PB03/PB08/PB12; PB03 — Bend List là ưu tiên tiếp theo. Chưa bắt đầu công việc mới trong lượt ghi phê duyệt này. NotebookLM chưa cóID; không đổi xác thực.

## Checkpoint lịch sử — PB04 đã bổ sung các luồng trước C25, 09/11/2026

- Người dùng đồng ý thực hiện lực/crowning và counter → Step → special → rà ảnh/function, yêu cầu xong đợt này mới duyệt PB04. Đã hoàn tất đợt bổ sung trong draft; KHÔNG coi đồng ý làm là duyệt thiết kế, PB04 vẫn NOT_REVIEWED.
- [Bộ so sánh hiện hành](drafts/v0.1/REVIEW-PB04-ATTRIBUTES.html):57contract PA01–PA57,18nhóm dữ liệu,62tình huống và126native VI/EN1280×800, thêm quick navigation theo thứ tự đã thống nhất. [Rà từng function](drafts/v0.1/PB04_FUNCTION_DOUBLECHECK.html); [bằng chứng và giới hạn](drafts/v0.1/PB04_COMPLETION_EVIDENCE.md).
- Có Auto/override/Trở lại Auto/Copy force, request ID và revision;103kiểm hành vi bổ sung PASS. Force42kN/crown0.2mm/maximum6×/segment0.65mm/child15° đều là phản hồi mẫu PB04-SAMPLE-01, không solver.
- Counter có bốn mode, target/policy preview, ACK/Reset/event dedup/unexpected completion và per-program progress/RAM recovery; không tự Start. C19 lực vàC20 counter policy vẫn giữ scope/open, chưa chọn default máy.
- Step có99request/candidate/Hủy/lỗi/count/segment, Expand/thu nhóm/undo vàgiữ original/child IDs. Special có preview/create/edit child angles/reorder final pre-bend, hemming dùngtool tổng hợp; closure hemming không gán góc số. OffsetPP chỉ áp fixture bottoming tách biệt, không mở scope air bending đầu. Manual-gauge là tham số RAM.
- Dwell SRC-09 vẫn chưa được OEM xác minh: trình quy tắc đích hồi tự động/chờ lệnh tạiBDC riêng. Glyph Advanced chỉ annotation, chưa xác minh vùng chạm OEM; không thêm lệnh Reset/recompute/reverse.
- Đã sửa các lỗi tìm trong kiểm mở rộng: popup counter rerender khi inputblur làm mất apply; edit unknown đi nhầm calc popup; serial thay đổi dù Z gate; no-angle hemming/render vàmàu gated không khớp action. Failure reports giữ trong assets/pb04-attributes.21hồi quy hiện hành PASS, gồm selection/context vàmapping mọi action; FR11 cập nhật theo glyph annotation có ghi lý do.
- Capture908PASS; bản xem1171PASS/95local links/126native render khớp pin, bốn viewport vàno-JS; không browser/network errors. Đã mở sourcePDF34–37, cả bảy contact sheet cuối vànative/comparison/report chọn lọc.461fileapproved và659fileprotected nguyên byte; verifierPASS.
- Hồ sơ/pin/nguồn/ảnh/checker đều ở drafts/v0.1. BEFORE_COMPLETION.zip giữ98file PB04 trước bổ sung. [Kế hoạch đã thực hiện](drafts/v0.1/PB04_COMPLETION_WORK_PLAN.md). Không cóbaseline PB04 mới, implementation sản phẩm, validated solver/runtime/hardware;60acceptance sản phẩmNOT_RUN. NotebookLM chưa cóID; không đổi xác thực.
- Bước tiếp theo: người dùng kiểm tra bản cụ thể vàduyệt/đề nghị sửa. Chỉ sau phê duyệt mới freeze đúng scope +126native vàcập nhật registry; approved hiện tại bất biến.

## Checkpoint lịch sử — PB04 có lộ trình xử lý các khoảng thiếu, 09/11/2026

- Người dùng hỏi cách hoàn thiện force/crowning, maximum99×/segment/expand, hemming/pre-bend/Offset PP, counter và hai bất định dwell/glyph. Đã lập [lộ trình hoàn thiện PB04](drafts/v0.1/PB04_COMPLETION_ROADMAP.md), đề xuất chờ thảo luận; chưa duyệt PB04.
- Tách ba mốc: thiết kế UI/quy tắc đủ để duyệt; bộ tính được kiểm chứng; vận hành máy được xác minh. Có thể dựng đầy đủ luồng bằng fixture có nhãn mà chưa giả solver thật. Force thật chưa thuộc scope tính toán đã chọn; bottoming vẫn để sau.
- Roadmap có xử lý/tiêu chí riêng cho từng nhóm, bốn tổ hợp counter, lifecycle Auto/override/Trở lại Auto, Step request/result/Expand/remove và các quan hệ bước đặc biệt. Đây là đề xuất, không phải hành vi đã hiện thực hay đã PASS.
- Đọc lại text R01 PDF18/29/33–37 và mở ảnh PDF34/35/29. PA49 phải xem lại giả thuyết nút độc lập: callout Bend steps trỏ vào số, glyph tương tự trên Numerical không chứng minh nghĩa tại Advanced. Dwell SRC-09 chưa giải quyết; nguồn Cybelec cũ tìm được vẫn lặp BDC/TDC.
- Không sửa 50 contract, 36 tình huống, 74 native, authoring hoặc các pin của PB04 trong lượt lập roadmap. Registry, approved và companion PB05/PB06 giữ nguyên. PB04 NOT_REVIEWED, 60 acceptance sản phẩm NOT_RUN. NotebookLM chưa có ID; lỗi xác thực trước đó chưa được thay đổi.
- Bước được đề xuất tiếp theo: trình và bổ sung các luồng cụ thể trong cùng draft theo thứ tự của roadmap, rồi rà/chụp ảnh lại và xin duyệt đúng scope. Chưa tạo baseline hoặc triển khai sản phẩm.

## Checkpoint lịch sử — PB04 đã hoàn tất double-check chức năng,09/11/2026

- Người dùng hỏi cácfunction tươngứngUI PB04 cònmismatch không. Đã tái hiện lỗi trong draft, sửa trongdraft; registry/approved giữ nguyên. Không có phê duyệt mới.
- Các nhóm phát hiện: keypadselection/caret/backspace; toolheader sai bend; Step dùngchung; đổi partchỉđổi tên; Goto/gate ngoài đèbuffer; counterselector lệchstate; dirtylẫnstale; chưa demoZcapability riêng; Reset/glyphthiếucontract; distributionđổi nhãn nhưngkhôngđổi hình.
- Có50contract PA01–PA50,15nhómdữliệu,36tìnhhuống/74native. [Báo cáo UI/function/manual](drafts/v0.1/PB04_FUNCTION_DOUBLECHECK.html), mỗi contract có source-confirms/actualUI/bindings/gate riêng.13casefail ban đầu được giữ; glyphdistribution tái hiện riêng.21hồi quy sau sửa PASS, gồm kiểm mọi action hiện hữu cócontract.
- Force/crown/ResetOEM,Stepmaximum/segment/expand,hemming/pre-bend/PP/manualgauge,router vàcounterpolicy vẫn gate; Goto ngoàiHMI.SRC-09 vàglyphAdvanced còn thiếunguồn.Không gọi làfullmanualparity hoặcuserduyệt bỏnhánh.
- Bản xem 1057kiểm traPASS,21hồi quy chức năngPASS,74native khớp renderer vàsource pin; không lỗi browser/network.461fileapproved và659fileprotected nguyên byte; verifierPASS. [Bộ so sánh](drafts/v0.1/REVIEW-PB04-ATTRIBUTES.html) là draft đang trình.60acceptance sảnphẩmNOT_RUN; không cóNotebookLM ID.

## Checkpoint lịch sử — PB04 draft ban đầu trước double-check,09/11/2026

- Người dùng giao “đồng ý,tiến hành làm draft PB04 — Attributes”, sau đó “tiếp tục”. Chỉ chuẩn bị hồ sơ; PB04 UI/function NOT_REVIEWED, registry không đổi.
- Bộ xem: [REVIEW-PB04-ATTRIBUTES.html](drafts/v0.1/REVIEW-PB04-ATTRIBUTES.html). Có48 contract PA01–PA48,15 nhóm dữ liệu và31 tình huống. Nguồn/authoring/checker/ảnh/report đều dưới drafts/v0.1. [Kế hoạch](drafts/v0.1/PB04_WORK_PLAN.md).
- Phát hiện ảnh Attributes trong Screen Map PDF10/in11,X00032 crop[621,829,306,172]. Thumbnail chỉ306×172; bố cục nhìn được, chữ chưa rõ không suy đoán. PDF33–37/in34–38 có icon/strip/popup và text. Đã thay nhận định sơ bộ “không có overview” bằng bằng chứng này.
- Lưới4cột,strip trái,Back/Start theo nguồn; nhãn Việt/Anh/cell bổ sung là thích nghi. Tách part/bend, buffer/commit, Copy current program/AND/atomic, unknown≠0 và invalidation. Chỉ fixture RAM, không storage/network/controller.
- Force/crowning chưa model/unit/capability;99x/segment/expand chưa solver. Hemming/pre-bend/PP/manual-gauge giữ gate. SRC-09 dwell BDC/TDC và counter policy C20 giữ mở; Goto diễn tập riêng context Numerical, không sửa PB01.
- Đã có64native1280×800 (31tình huống×VI/EN +2overviewY), source fallback offline, gallery,48điểm audit và hồ sơ nguồn/ý nghĩa dữ liệu. Đã mở ảnh nguồn/ảnh mẫu/contact sheets và comparison, sửa preset/strip/Z icon rồi bỏ Menu không có trong thumbnail. [Ghi nhận visual](drafts/v0.1/assets/pb04-attributes/VISUAL_REVIEW.md).
- Kiểm tra hồ sơ cuối1021PASS: hành vi input/Copy/counter/gate,64ảnh render lại trong bộ nhớ khớp ảnh ghim,59local links và bốn cỡ cửa sổ; không browser/network error. [Báo cáo](drafts/v0.1/assets/pb04-attributes/VALIDATION.json).461file approved và registry/companion PB05/PB06 nguyên byte trong659file bảo vệ. Verifier approval PASS. Root OPEN-REVIEW và pending index đều mở đúng draft PB04 tại E:.
- Người dùng kiểm tra [bộ so sánh](drafts/v0.1/REVIEW-PB04-ATTRIBUTES.html), đi Tổng quan→popup nhập→Step/counter→Copy/gate, phản hồi theoPA/state. Chưa ghi approval PB04 hoặc tạo baseline; pending vẫn4nhóm.60acceptance sản phẩm NOT_RUN; chưa NotebookLM ID.

## Checkpoint lịch sử — PB06 đã chốt C24,09/11/2026

- Người dùng: “ok,đồng ý duyệt”, xác nhận toàn bộ bản PB06 R2 vừa trình. Ghi một lần APR-014/C24; [PB06-B01](approved/PB06/B01/SPEC.md) active, UI/function/data đã duyệt trong phạm vi trình.
- Có41/41 PD01–PD41,25 tình huống,13 nhóm dữ liệu và42 điểm manual. [Bản chốt có ảnh](approved/PB06/B01/REVIEW.html) · [Function map](approved/PB06/B01/FUNCTIONS.json). Không còn function ID chờ duyệt trong hồ sơ PB06.
- Package111 file/110 artifact, nguyên51 native và6 ảnh review; không render lại sau phê duyệt. 350 file approved trước C24 giữ nguyên; PB05-B02/C23 và các package trước bất biến.
- Full manual parity vẫn false. Tải/curve/kết quả tra, WILA V/Ve/contour/mounting, hemming/bottoming/I/O và Replace/Transfer/File Management/DXF giữ đúng trạng thái chưa có/chỉ đọc/để sau đã trình. Không duyệt ngầm layout chưa trình hoặc mở chức năng đang khóa.
- Back-confirm một bend, tách library/snapshot, tên/guard/lỗi và các rule R2 đã chốt. Caller router/last-used, auth/stopped/schema/profile/ACK/timeout, reference index/history/storage/model còn là dependency kỹ thuật. Không hỏi lại các rule đã duyệt chỉ vì dependency chưa được hiện thực.
- Companion có marker C24 và trỏ bản chốt. Builder/capture trước C24 được chặn để giữ ảnh; kiểm sau duyệt bằng verify_pb06_approval_c24.py / check_pb06_approved_c24.cjs, báo cáo C24_VALIDATION.json / C24_BROWSER_VALIDATION.json trong assets/pb06-dies.
- Pending còn4 nhóm: PB04/PB03/PB08/PB12. PB04 là ưu tiên kế tiếp, chưa bắt đầu. Không có implementation sản phẩm, chọn HMI/runtime/controller, xác minh tính toán hoặc hardware. 60 acceptance NOT_RUN; chưa có NotebookLM project ID.

## Lịch sử PB06 R2 trước phê duyệt C24

- Người dùng phản hồi một số UI PB06 chưa bám manual và yêu cầu rà từng page/function, sau đó yêu cầu tiếp tục. [Draft PB06 R2](drafts/v0.1/REVIEW-PB06-DIES.html) đã sửa; [báo cáo từng màn / function](drafts/v0.1/PB06_MANUAL_DOUBLECHECK.html) có ảnh trước/sau. UI/function/data vẫn NOT_REVIEWED; không có approval mới. PB05-B02/C23 và mọi baseline trước giữ nguyên.
- Có 41 contract PD01–PD41, 25 tình huống, 13 nhóm dữ liệu, 42 điểm manual và 51 native Việt/Anh + Basic Y. [Hồ sơ](drafts/v0.1/PB06_DIES_REVIEW.md) · [Manual audit](drafts/v0.1/PB06_MANUAL_AUDIT.md) · [Nguồn dữ liệu](drafts/v0.1/PB06_DATA_SOURCES.md) · [Kế hoạch](drafts/v0.1/PB06_DIES_WORK_PLAN.md).
- Đọc text và mở PDF42–45, nhãn in43–46/97; mở X00449/448/476/477 và đối chiếu menu toàn trang. Đọc lại Transfer24–25/Tools38/File Management67–69. Source/natives được pin trong REVIEW_ASSETS.json sau capture cuối.
- Điểm riêng: V/Ve/quy ước WILA chưa ánh xạ OEM; tải đơn và hai cặp angle/load chỉ metadata. Manual Basic ghi60°→50, detail60°→60; popup70°→73 không đủ suy công thức. Nhập góc tra chưa trả kết quả số, không fake nội suy/curve.
- More có editor XS/RS/Retr. zone/L1–L9 nhưng chưa là contour/interlock/quỹ đạo. Hemming ba loại và Opening/Reference còn gate, không auto suy bàn điện từ máy servo điện. Out M Die1–4 chỉ đọc, không mapping/force I/O. Bottoming/Replace/Transfer/file tools/DXF còn đề xuất để sau; không được duyệt ngầm.
- Basic phục hồi hai dòng tải/graph, outputs dọc, icon hemming/bottoming và Opening/Reference riêng. Basic chỉ More/Back; Edit/Save qua menu tên cối. More chỉ Back, không browse/đảo hướng; L1–L7 trái/L8–L9 phải và vị trí sơ đồ L7/L3–L6 đã sửa. Keypad tra góc theo X00477; nhãn Import DXF riêng. Dời provenance ra ngoài native.
- Tách candidate/editor/library/part snapshot; Basic Back mở confirm đích khi ID/revision candidate khác snapshot, confirm đổi đúng một bend rồi trả context mẫu. Giữ punch/nominal/bù/actual/profile, dirty/stale và Ready=false. Save chỉ cập nhật current record/tăng revision, chưa retention history. Caller return chưa router PB01 thật. Role chỉ fixture, stopped/ACK/timeout chưa thực thi.
- Sửa tên MISSING-DIE đỏ ở tiêu đề; kiểm trùng góc chuẩn hóa90,0/90 và xóa ô tải/góc tùy chọn về null. Kiểm viewer 704 PASS, 71 link, 51 native; source alignment 14 PASS; entry/no-script/audit 43 PASS, bao phủ 25 màn/41 function và ba cỡ cửa sổ. Các kiểm tra link/tương tác không chứng minh fidelity hoặc full parity. Xem VALIDATION.json / MANUAL_ALIGNMENT_VALIDATION.json / ENTRY_VALIDATION.json / DELIVERY_VALIDATION.json trong assets/pb06-dies; VISUAL_REVIEW.json ghi ảnh thực sự đã mở. 420 file protected bảo toàn; verifier đọc-only PASS.
- R1 trước rà được giữ trong BEFORE_MANUAL_REVIEW.zip và ảnh before-*; các số PASS703/entry11/delivery1091 là lịch sử R1, không là bằng chứng bản R2 đã bám manual.
- PB06 đứng đầu năm nhóm pending: PB06/PB04/PB03/PB08/PB12. Chưa bắt đầu PB04. Root OPEN-REVIEW.html trỏ draft E:, không bản C:. Không sửa registry hoặc tạo baseline mới trong lượt này.
- 60 acceptance sản phẩm vẫn NOT_RUN. HMI/runtime/storage/schema/datum/model/solver/controller và hardware chưa chọn/xác minh; không có NotebookLM project ID.

## Hoàn tất PB05 — đã chốt C23, 09/11/2026

- Người dùng duyệt: “ok,đồng ý duyệt toàn bộ version đã double check này”. Đã ghi một lần APR-013/C23; [PB05-B02](approved/PB05/B02/SPEC.md) active, UI/function APPROVED, đủ 34 PC01–PC34 và 12 nhóm dữ liệu, 40 điểm manual. Không còn function ID chờ duyệt trong hồ sơ PB05.
- UI C22 kế thừa nguyên 43 native. Package B02 có 89 file, gồm snapshot trước duyệt, effective functions/data/audit, nguồn và bản chốt có ảnh. PB05-B01/C22 cùng 261 file approved trước giữ nguyên hash.
- Phê duyệt giữ các phần chỉ đọc/để sau/chưa dựng và khoảng thiếu đã trình; full manual parity false. Không mở ngầm H1/H2/tải/type/L/XS/X correction, bottoming, Replace/package Transfer/File Management/DXF hoặc duyệt layout chưa trình.
- Caller return/last-used, full revision history, schema/profile/stopped/ACK/timeout, reference index/storage và tính toán vẫn là dependency kỹ thuật, không phải approval sản phẩm/hardware. 60 acceptance sản phẩm vẫn NOT_RUN.
- Companion có marker C23 và dẫn về package selected; PB05 rời pending, còn 5 nhóm PB06/PB04/PB03/PB08/PB12. PB06 là ưu tiên chuẩn bị tiếp theo đã thống nhất, chưa bắt đầu trong lượt ghi approval này.
- [Bản chốt có ảnh](approved/PB05/B02/REVIEW.html) · [Sổ duyệt](APPROVALS.md) · [Danh sách pending](drafts/INDEX.html). Builder draft phải chặn sau C23, checker không ghi native đã chốt. Kết quả sau duyệt nằm ở assets/pb05-punches/C23_VALIDATION.json và các báo cáo viewer/entry/audit.

## Lịch sử rà sau C22 — trước quyết định C23

- Đã ghi một lần APR-012/C22 theo lời người dùng “UI đã ok,nhưng cần double check lại tất cả các function của PB05 xem có khớp với manual chưa”. PB05-B01 chốt riêng UI 43 native; 59 file trong package, không có function được duyệt. APPROVALS.md chọn baseline; không hỏi lại UI.
- [Báo cáo rà PC01–PC34](drafts/v0.1/PB05_FUNCTIONS_DOUBLECHECK.html): kết luận chưa khớp đầy đủ manual. Có 40 điểm manual, 34 contract, 21 tình huống, 12 nhóm dữ liệu; tất cả PC/data vẫn NOT_REVIEWED. Các nút mờ/deferred chưa duyệt quyết định bỏ chức năng.
- Đọc lại PDF24–25, 38–41, 45 và 67–69; đối chiếu ảnh toàn trang/ảnh nhúng. Thiếu sửa H1/H2/tải/type/L/XS/X correction, Replace và ba luồng package Transfer / File Management tools / DXF. Operator được Replace theo manual; default Punch filter là tool trước cần thay. All profiles chưa chứng minh mọi chương trình đã lưu.
- Caller return về Numerical, last-used, full revision history, stopped/schema/profile/ACK/timeout là phần chưa có. Save mẫu chỉ tăng revision/thay record hiện hành, giữ snapshot part; chưa lưu toàn bộ revision cũ. Các guard/confirm/tên/quyền/snapshot mới là đề xuất đích cần duyệt riêng.
- Đã tái hiện hai lỗi draft bằng kiểm tra thất bại trước sửa: Edit lại mất buffer/dirty, và filter rỗng vẫn chọn record ẩn. Đã sửa logic tối thiểu; không thay 43 native đã chốt. Xem [hồi quy function](drafts/v0.1/assets/pb05-punches/FUNCTION_REGRESSIONS.json) và [kiểm tra viewer](drafts/v0.1/assets/pb05-punches/VALIDATION.json) để biết kết quả mới nhất.
- Builder cho phép sửa envelope/function khi UI đã chốt và function pending; xác minh hash package và native. Checker render native trong bộ nhớ để so PB05-B01, không ghi lại ảnh đã duyệt. [Bảo toàn file](drafts/v0.1/assets/pb05-punches/AUDIT_PRESERVATION.json) và [pin tài sản](drafts/v0.1/assets/pb05-punches/REVIEW_ASSETS.json) được tạo sau kiểm tra cuối.
- Sửa lỗi mở ảnh trước đó đã hoàn tất: template chuyển về REVIEW, hai ảnh ban đầu nhúng nguyên byte và có nhãn tĩnh/tương tác. Canonical E: viewer giữ hoạt động. Package approved bất biến; các envelope/capture mutable có thể đổi nhãn.
- PB05 còn trong sáu nhóm pending vì function chưa duyệt; chưa bắt đầu PB06. Chưa có implementation sản phẩm/HMI/schema/storage/solver/hardware. 60 acceptance sản phẩm vẫn NOT_RUN; không có NotebookLM project ID.

## Hoàn tất ghi nhận C21 — 09/11/2026

- Người dùng xác nhận: “đồng ý duyệt PB02 file đã cập nhật  toàn bộ”. Đã ghi một lần tại APR-011/C21, chọn PB02-B01 trong APPROVALS.md; không hỏi duyệt lại.
- [Gói PB02-B01](approved/PB02/B01/SPEC.md) chốt UI, 35 contract PF01–PF35, 12 nhóm dữ liệu và bảng đối chiếu 32 điểm manual. Có 34 biến thể native cùng ảnh comparison giữ nguyên byte bản đã trình, tổng 46 file trong package.
- PF24/PF28–PF35 được duyệt ở trạng thái mờ/để sau đã trình. Các màn source chooser/cây thư mục/Import/Export/Move/multi-select/Transfer chưa dựng không được duyệt ngầm. Graphical 2D/Group/Batch tiếp tục để sau. Full manual parity vẫn false; M29/M30 giữ gate thiếu bằng chứng, không suy gesture sort hoặc Delete folder từ ảnh.
- Companion [PB02 Programs](drafts/v0.1/REVIEW-PB02-PROGRAMS.html), dữ liệu/audit và nguồn vẫn nằm trong docs/drafts/v0.1, có marker C21; chỉ package selected trong registry là chuẩn. Builder có chặn sau phê duyệt; checker không ghi lại ảnh đã chốt.
- Chỉ mục đã sinh lại từ registry: 6 nhóm pending, 16 entry approved. PB02 đã rời danh sách chờ duyệt; các baseline trước không đổi.
- Kiểm tra sau C21: verifier PASS; viewer 344 mục PASS, 59 liên kết, 34 native, không lỗi trình duyệt/tràn chữ. Đối chiếu hash: 156 file approved trước và 46 file PB02-B01 giữ nguyên, tổng 202 file approved. Đây là kiểm tra hồ sơ/bản xem; 60 acceptance sản phẩm vẫn NOT_RUN.
- Chưa có implementation sản phẩm, xác minh tính toán hoặc hardware; HMI/runtime, storage/schema/IME/quyền và mapping/controller tiếp tục là phụ thuộc kỹ thuật riêng. NotebookLM project ID chưa có.

Các checkpoint và ghi chú “chờ duyệt/NOT_REVIEWED” bên dưới giữ lịch sử tại thời điểm soạn; trạng thái hiện hành theo C24 và APPROVALS.md.

## Lịch sử tiếp nhận sau C20 — 08/11/2026

- Người dùng xác nhận cách cộng tác: đọc manual trong docs/references/manuals, mở ảnh thực tế, cùng thảo luận và chuẩn bị draft các page lấy cảm hứng từ controller tham chiếu; hoàn thiện hồ sơ trước khi giao Codex triển khai.
- APPROVALS.md/C20 là nguồn chọn bản chốt. Các đoạn C19 hoặc ghi chú “chờ duyệt” bên dưới là lịch sử tại thời điểm soạn, không thay trạng thái hiện hành.
- docs/drafts/v0.1 giữ cả draft chờ duyệt và companion đã từng trình. Chỉ bảng pending trong docs/drafts/INDEX.html xác định các nhóm còn chờ duyệt; không coi mọi file còn trong drafts là chưa duyệt.
- Đã kiểm tra verifier PASS; đọc hướng dẫn tiếp nhận/catalogue, xem ảnh PB01, menu Part, PB09, PB10, PB11-P2 và draft Programs; đọc trực tiếp R01 PDF14/22/65/66 cùng ảnh toàn trang PDF12/66. Đây là tiếp nhận có chọn lọc, không tuyên bố đã đọc/xem lại toàn bộ tám manual.
- Làm mới chỉ mục draft từ registry C20 và sửa nhãn trạng thái tại điểm mở project; không có approval mới. Các package approved, manual gốc, OPEN/deferred và yêu cầu kỹ thuật giữ nguyên.
- Giai đoạn tiếp theo vẫn là chuẩn bị thiết kế: mỗi trang có nguồn/ảnh đối chiếu, UI, function map, ý nghĩa dữ liệu, luồng và điểm còn mở. Chưa chọn HMI/runtime/stack hoặc implementation plan; chưa triển khai sản phẩm hay thử phần cứng. NotebookLM project ID chưa có.

## Đã chốt

- Máy chấn servo điện, servo truyền động vít me; không thủy lực.
- Hai cấu hình sản phẩm dự kiến: dưới 6 tấn dùng một servo/vít me giữa, Y; 6-12 tấn dùng hai servo/vít me độc lập, Y1-Y2. Đây là phân loại sản phẩm của người dùng.
- Controller dự kiến SMC606/SMC606S, 6 trục. Exact model/revision/firmware chưa xác minh.
- Tự lập trình chức năng máy chấn bằng motion primitive/lệnh sẵn. Không yêu cầu một hàm press-brake/Y1-Y2 chuyên dụng làm sẵn.
- Tham chiếu UI chính: CybTouch 15PS Win / VisiTouch, V1.6 tháng 01/2024; Delem DA-66T V3.3 là nguồn đối chiếu chức năng.
- Người dùng chọn mốc đầu: UI mô phỏng + khảo sát motion riêng. Khảo sát hiện tại gồm đọc tài liệu, thiết kế và mô phỏng; chưa phải yêu cầu chạy phần cứng.
- Người dùng chọn bản UI mô phỏng đầu tiên **dạng số trước**: tạo/lưu chương trình, nhập bend, bù góc và trạng thái mô phỏng. 2D để giai đoạn sau; chưa duyệt toàn bộ tính năng của 14 nhóm đề xuất.
- Bản mô phỏng đầu hỗ trợ **cả hai cấu hình dầm Y và Y1-Y2**. Đã chọn cữ **X + R + Z1 + Z2**. Hai cấu hình UI là Y/X/R/Z1/Z2 (5 trục) và Y1/Y2/X/R/Z1/Z2 (6 trục); cách chọn cấu hình, nhập target/bù từng phía và quyền thao tác sẽ được đặc tả riêng.
- Ngôn ngữ UI: **chuyển đổi Việt/Anh**; đơn vị chiều dài: **mm**. Đơn vị lực/độ phân giải hiển thị chưa chọn.
- Yêu cầu **tính góc thành độ sâu và bù góc thật ngay bản đầu**, ưu tiên **air bending**. Motion vẫn mô phỏng trong mốc đầu; chưa chọn/xác minh thuật toán.
- Người dùng chọn panel HMI chuyên dụng, hiện chưa chọn hãng/model. Chưa suy ra hệ điều hành, runtime, công cụ lập trình hoặc khả năng chạy ứng dụng tùy biến.

- Đã chọn khung thiết kế tạm **1280 × 800, ngang, chạm**; kèm phác bố cục cạnh ảnh manual. Người dùng đã thấy bộ xem ban đầu và yêu cầu bổ sung các trang khác.
- Chính sách lưu đã chốt: **bấm Lưu; Lưu / Bỏ thay đổi / Hủy khi rời chương trình đang sửa**.

## Đã hoàn thành phần chuẩn bị

- [Bản thảo v0.9](DRAFT-CNC-PRESS-BRAKE.md): tổng hợp quyết định, nguồn và quy trình đọc ảnh UI.
- [Hướng dẫn người dùng đóng góp dữ liệu](USER-CONTRIBUTION-GUIDE.md).
- [Khảo sát SMC606/BASIC](RESEARCH-SMC606-BAS.md): manual/SDK/code mẫu, bằng chứng và phạm vi chưa xác minh.
- [Phương pháp đánh giá Y1-Y2](VERIFY-SMC606-Y1-Y2.md): tập trung vào primitive, timing, cập nhật hai trục và thử nghiệm thuật toán tự viết.
- Có tám PDF R01-R08. Sáu PDF controller có [chỉ mục nguồn/checksum](references/manuals/leadshine/SOURCE_INDEX.json). Tất cả giữ nguyên bản; việc đọc hình/trang chưa hoàn tất toàn bộ.
- Đã nhận diện primitive đọc encoder, online speed/target update, timer/ngắt. Đây là cơ sở thiết kế, chưa phải kết quả nghiệm thu hệ Y1-Y2 khi có tải.
- Đã lập [catalogue nguồn v0.1](ui-reference/INDEX.md): 30 nhóm, 98 trạng thái/biến thể, 114 thao tác, 146 mục dữ liệu theo nhóm (145 khóa), 10 luồng; ảnh toàn bộ 96 trang R01 và ảnh nhúng có metadata/checksum. Xem [bản có ảnh](ui-reference/CATALOGUE.html), [phạm vi rà soát](ui-reference/REVIEW_COVERAGE.md) và [phần người dùng duyệt](ui-reference/USER_REVIEW.md). Chỉ đối chiếu sáu trang R02; chưa test phần mềm hãng hoặc tạo UI sản phẩm.

## Cần chốt cho bản UI đầu tiên

| Quyết định | Tình trạng và người bổ sung |
| --- | --- |
| Model và môi trường HMI | Đã chọn loại panel HMI chuyên dụng; chưa chọn model. Cần kiểm tra runtime/công cụ hãng, khả năng UI tùy biến, giao thức với SMC606 và cách Codex có thể tạo/sửa project cho panel. Không mặc định dùng DLL máy tính trên panel |
| Màn hình và thao tác | Đã chọn khung thiết kế tạm 1280 × 800, ngang, chạm; bố cục chi tiết trong 18 bản phác chờ duyệt. Panel thực chưa chọn |
| Profile và trục mô phỏng | Đã chốt prototype hỗ trợ cả Y và Y1-Y2. Đã chọn X/R/Z1/Z2; cấu hình đơn 5 trục và cấu hình đôi 6 trục. Chưa chốt mapping/chiều/datum hoặc quyền thao tác |
| Phạm vi màn hình/chức năng | Cần thống nhất tập màn hình đầu tiên và mức hành vi. Bộ ứng viên: nhập chương trình dạng số, dao/cối/vật liệu, hiệu chỉnh, manual/auto mô phỏng và chẩn đoán. Đã chọn dạng số trước; 2D/CAD/tự động thứ tự chấn/va chạm để giai đoạn sau |
| Dữ liệu và mức tính toán | Đã chọn Việt/Anh, mm và tính góc-độ sâu/bù thật với air bending trước. Cần bộ tool/material mẫu, mô hình, dữ liệu đối chiếu và tiêu chí sai số; không suy thuật toán từ screenshot |
| Trách nhiệm HMI/controller | Codex cần đề xuất sau khi rõ panel/phạm vi: ai tính công nghệ/tạo quỹ đạo, ai chạy chu trình/hiệu chỉnh, giao tiếp yêu cầu-trạng thái và xử lý mất liên lạc. Chưa chốt vị trí thực thi từng phần hoặc bên sở hữu motion |
| Tiêu chí nghiệm thu | Đã soạn 60 kịch bản NOT_RUN cho bản đích và fixture hai profile. Cần duyệt hành vi; dung sai hình thức và tính thật vẫn chưa chốt |

Người dùng quyết định ưu tiên sản phẩm, điều kiện sử dụng và dữ liệu máy thật. Codex phải tự đọc nguồn, kiểm kê màn hình và đề xuất lựa chọn kỹ thuật có lý do; không yêu cầu người dùng mô tả lại nội dung đã đọc được từ manual.

Các điểm trên được chốt theo từng câu hỏi, không cần người dùng chuẩn bị toàn bộ dữ liệu cùng lúc. Có thể bắt đầu phân tích tài liệu ngay; cần thống nhất thiết kế/phạm vi bản đầu trước khi scaffold hoặc implementation.

Chưa chọn HMI không ngăn việc lập catalogue màn hình, mô tả dữ liệu và thiết kế luồng thao tác. Trước khi triển khai UI đích, phải xác định panel cho chạy ứng dụng tùy biến hay phải làm bằng môi trường/runtime của hãng, khả năng mô phỏng/xuất project và cách kiểm chứng giao tiếp. Không chốt C#/WPF, web hay bất kỳ framework nào chỉ từ SDK motion có ví dụ tương ứng.

## Khảo sát motion riêng và điều kiện trước tích hợp máy

- Nghiên cứu cách tự xây vòng ngoài theo thước và phối hợp Y1-Y2; không dùng việc thiếu chức năng làm sẵn làm điều kiện loại controller.
- Đối chiếu điều kiện motion mode: online target update là point-to-point; không tự áp dụng lên trục đang chạy cam/nội suy.
- Xác minh lấy mẫu hai encoder, timing/jitter của vòng tính, độ lệch cập nhật hai trục, replanning và phản ứng khi lệnh/drive lỗi.
- Trước tích hợp phần cứng tương ứng: cần exact board/firmware/SDK, model motor/drive/thước, giao tiếp, cơ khí/tỉ lệ/đơn vị, datum, giới hạn, I/O, giữ dầm và chức năng an toàn thực tế.
- Thông số tuning, ngưỡng lỗi và timing được thiết kế/đo theo yêu cầu; không lấy số ví dụ trong manual làm thông số máy.
- Thiếu dữ liệu máy thật không ngăn việc phân tích nguồn hoặc dựng UI mô phỏng với dữ liệu được ghi rõ là giả lập.

## Thứ tự đọc khi tiếp nhận project

1. APPROVALS.md, chạy python docs/tools/verify_approvals.py rồi đọc PROJECT_STATUS.md này.
2. DRAFT-CNC-PRESS-BRAKE.md, nhất là quyết định, nguồn và quy trình phân tích UI.
3. RESEARCH-SMC606-BAS.md và VERIFY-SMC606-Y1-Y2.md để giữ đúng hướng tự phát triển trên primitive.
4. USER-CONTRIBUTION-GUIDE.md để biết phần dữ liệu cần người dùng cung cấp.
5. Với UI: đọc package approved được registry chọn; ui-reference/CODEX_HANDOFF.md, INDEX, USER_REVIEW, OPEN_QUESTIONS và nhóm đang làm để đối chiếu nguồn. Mở PNG thực tế rồi đối chiếu R01/R02 khi cần. Với motion: R03/R05 và R04 theo chức năng; R06 hỗ trợ IDE. Giữ nguồn và mức bằng chứng.

## Ràng buộc làm việc

- Chỉ đọc tham khảo thư mục E:\DEV_CONTEXT_PROJECTs\dmc_motion\606bas. **Loại trừ toàn bộ 606bas/docs** vì thuộc project khác.
- Không nhập architecture/checkpoint/revision đã chốt của project khác làm baseline máy chấn.
- Không chạy ví dụ, DLL, installer hoặc kết nối hardware chỉ để xem tài liệu; một số ví dụ tự kết nối và có enable/motion.
- Không đoán API, polarity, đơn vị, timing, giới hạn hoặc safe state. UI mô phỏng không phát lệnh máy thật.
- Ngôn ngữ phản hồi: tiếng Việt; tài liệu dự án nằm trong docs.

## Kế hoạch và bước kế tiếp

- Chưa có implementation plan được duyệt; chưa chốt framework/ngôn ngữ HMI hoặc kiến trúc motion chi tiết.
- USR-01 đã chốt: dạng số trước, gồm tạo/lưu chương trình, nhập bend, bù góc và trạng thái mô phỏng. USR-02 phần dầm đã chốt cả Y và Y1-Y2. Trục cữ đã chọn X/R/Z1/Z2; USR-03 đã chọn Việt/Anh và mm. USR-04 chọn tính thật với air bending trước; người dùng xác nhận thép tấm 3 mm và giao chọn thông số tham chiếu còn lại. Đã chọn V24, hình học chày BIU-013/cối OZU-013 từ nguồn WILA; mác/lô thép và mô hình/dữ liệu kiểm chứng còn mở. Chi tiết tính năng của 14 nhóm trong USER_REVIEW vẫn cần đặc tả và duyệt. Các mục USR khác được chốt lần lượt; chưa hỏi lại các lựa chọn mốc đầu, loại panel và tình trạng chưa chọn model.
- Theo phạm vi dạng số đã chọn, đặc tả behavior đích (nhập/hủy/lỗi/lưu), profile trục, dữ liệu mẫu và tiêu chí so sánh ảnh; trình thiết kế và kế hoạch implementation. Khảo sát motion tiếp tục là nhánh riêng theo phạm vi đã thống nhất.
- Catalogue nguồn và các luồng tham chiếu đã hoàn thành ở mức v0.1; đặc tả sản phẩm đích chưa hoàn thành. Chưa tạo component library, prototype hoặc code điều khiển máy. Phiên sau phải thực sự mở PNG của nhóm đang làm, không chỉ đọc Markdown.

## NotebookLM và bản sao hồ sơ

- Chưa có NotebookLM notebook ID của dự án. Tài liệu local đủ cho công việc chuẩn bị hiện tại.
- Hồ sơ chính: E:\DEV_CONTEXT_PROJECTs\pressbrake\docs.
- Bản C: của phiên cũ chỉ giữ làm lịch sử/bản sao; từ nay ghi trực tiếp tại project E:. Không tự đồng bộ C: ngược lại E:. Xem [PROJECT_LOCATION.md](PROJECT_LOCATION.md).
- Các file cập nhật: DRAFT-CNC-PRESS-BRAKE.md v0.9, PROJECT_STATUS.md và bộ ui-reference v0.1. Đồng bộ có kiểm tra hash; không sửa project nguồn dmc_motion.
- Kế hoạch nguồn: ui-reference/WORK_PLAN.md; việc kiểm kê/xuất hồ sơ đã xong. Kết quả kiểm tra: ui-reference/VALIDATION_REPORT.md. Không có NotebookLM ID mới.


## Các khoảng trống cần giữ khi bàn giao

- Hold semi-auto mâu thuẫn >2 s / >1 s; câu dwell/auto-return TDC-BDC chưa thống nhất.
- Indicator PDF13: không đủ phân biệt moving và inactive/outside từ hai hình đỏ; không gán xám là moving.
- Không loại toàn bộ Bend List khỏi CybTouch; các exclusions cụ thể nằm ở catalogue.
- Góc đo R01 khác delta correction trực tiếp của Delem; Delem còn có calculator nhập góc đo riêng.
- Backup machine parameters không có parts/tools; file management khác package Transfer.
- Image/font/pixel và toàn bộ trạng thái động chưa được kiểm tra exhaustive. Source không cung cấp thuật toán chấn, force, 2D solver hoặc nghiệm thu Y1-Y2.

## Phạm vi và yêu cầu tính mới nhất

- [NUMERICAL_UI_SCOPE.md](NUMERICAL_UI_SCOPE.md): tổng hợp các lựa chọn đã chốt và luồng cần đặc tả.
- [CALCULATION_REQUIREMENTS.md](CALCULATION_REQUIREMENTS.md): yêu cầu bộ tính thật, nguồn chính thức đã mở, dữ liệu và cách kiểm chứng cần có. Chưa là thuật toán được duyệt.
- Không còn câu hỏi ca mẫu đang chờ. Người dùng đã trả lời: thép tấm 3 mm, thông số khác chọn theo thông lệ công nghiệp. [AIR_BENDING_3MM_REFERENCE.md](AIR_BENDING_3MM_REFERENCE.md) phân biệt xác nhận của người dùng và các mặc định có nguồn do Codex chọn.
- Bộ tham chiếu: mild steel/sigma 420 N/mm² là giả định; V24; chày 86°/R1/H120; cối 80°/R2,5/H55. Chưa xác nhận mác thép thực, thuật toán springback hoặc target máy.
- Bước tiếp theo: nghiên cứu mô hình tính và thiết kế UI đích dựa trên dữ liệu tham chiếu, ghi rõ miền áp dụng/giới hạn; không tự coi toàn bộ thiết kế đã được duyệt.

## Việc tiếp theo sau bản phác

[Hồ sơ UI đích v0.1](drafts/v0.1/INDEX.md) và 18 bản phác đã soạn để người dùng duyệt trang/luồng. [NEXT_TASK_BRIEF.md](NEXT_TASK_BRIEF.md) giữ các task nghiên cứu bộ tính thật và tiêu chí HMI trước chọn công nghệ. Chưa là thiết kế hoặc implementation plan đã được duyệt.

## Hồ sơ đích và bản xem cập nhật ngày 08/11/2026

- [Đặc tả v0.1](drafts/v0.1/INDEX.md): 18 yêu cầu, 12 nhóm trang, TR01–TR17, hợp đồng dữ liệu/bộ tính và 60 ca đều NOT_RUN.
- [Bản xem toàn bộ trang](drafts/v0.1/REVIEW-ALL-PAGES.html): 18 bản phác, gồm 12 nhóm đại diện, biến thể Y/English và bốn hộp thoại. [Chỉ mục/mức bằng chứng](drafts/v0.1/ALL_PAGES.md). Chưa vẽ hết mọi trạng thái nguồn hoặc error/dynamic branch.
- [Quyết định](drafts/v0.1/DECISIONS.md): C01–C12 và P01 CONFIRMED; P03/P05 được chốt trong phạm vi PB01-B01; P02–P14 PROPOSED. Việc xem bản phác không tự duyệt các policy đó.
- Sửa mapping nguồn New = X00778 / Load = X00777, asset gốc không đổi.
- Mốc tiếp theo: người dùng rà luồng PB02 → PB03 → PB01 → PB04, sau đó tooling/material/correction và các trang phụ; chốt chính sách trước implementation. Các task model/datum/oracle/tolerance/HMI vẫn còn mở.

## Phê duyệt bố cục và audit mainpage

- C11 xác nhận bố cục PB01-R2; C11 là phê duyệt layout; C12 tiếp theo duyệt function map mainpage. Các trang phụ vẫn chưa duyệt.
- Audit 49 mục (nút/field/gesture/state), 41 vùng bấm giải thích. Có 4 flow khác nguồn: Next/Add, Part name, Material, Thickness. Target/correction cữ hiện chưa nối nhập.
- Source mới xác minh: icon góc trên là nút motor bơm thủy lực nếu có; không chuyển chức năng này sang máy servo điện. Station là VisiTouch, không có trên CybTouch theo nguồn.
- Các mapping Back gauge setting/F1–F4/mũi tên nhỏ và gesture chưa đủ dữ liệu giữ mở. Không có thao tác phần cứng hoặc chạy phần mềm vendor. 60 acceptance vẫn NOT_RUN.

## Xác minh vị trí hồ sơ

Ngày 08/11/2026 đã đối chiếu 437 file hồ sơ, kiểm tra liên kết và chạy các trang xem trực tiếp từ E:. Dữ liệu làm việc cũ được lưu trong archives của project; bản đã duyệt giữ nguyên. Xem [PROJECT_LOCATION.md](PROJECT_LOCATION.md). Vị trí cuộc chat C: chưa tự chuyển theo hồ sơ.

## Đang duyệt PB02 — menu Part

Người dùng đồng ý duyệt nhóm PB02 tiếp theo, bắt đầu từ menu Part khi chạm tên chương trình. Đã tạo [bản so ảnh manual ↔ menu đích](drafts/v0.1/REVIEW-PB02.html), [ghi chú phạm vi](drafts/v0.1/PB02_REVIEW.md) và manifest PB02_REVIEW.json. Có English/Việt, tám hàng và ảnh native 1280 × 800. Group/Batch hiện mờ theo phạm vi đã chốt. Đã kiểm tra ảnh, nhãn, mapping, nút đóng/mở lại, link và ba viewport; kết quả trong assets/pb02/VALIDATION.json, chỉ là kiểm tra bản phác. Nguồn: R01 PDF65–66, X00756/758/777/778 đã mở thực tế.

**Cập nhật C13:** người dùng đã duyệt menu mở theo tên chương trình và function map tám mục; chốt component PB02-PART-MENU-B01 trong APPROVALS.md. Toàn bộ Programs PB02 vẫn NOT_REVIEWED; chưa duyệt layout/nghiệp vụ Load/New/Save as/dialog. Người dùng yêu cầu ưu tiên rà cây nút Menu hệ thống vì là cấu trúc chính. PB01-B01 giữ nguyên; 60 acceptance vẫn NOT_RUN.

## Cấu trúc nút Menu hệ thống đã duyệt C14

[Bản xem ba tầng](drafts/v0.1/REVIEW-NAVIGATION.html) và [hồ sơ cây điều hướng](drafts/v0.1/NAVIGATION_STRUCTURE.md) đối chiếu R01 PDF11–12, các đường dẫn chữ PDF14/22–24/27–28 và nhánh Preferences. Có 19 mục, 20 liên kết trong cây nguồn/đề xuất và 3 tầng menu để bấm thử. Đây là menu ngữ cảnh từ góc dưới trái, riêng với menu theo tên chương trình đã duyệt.

Sai khác đã tìm thấy: menu cũ có Thủ công/Chương trình/Cài đặt/Thông báo, thiếu tầng …/Service/Transfer. Programs/Messages là shortcut thêm; Preferences bị làm phẳng. Bộ 12 nhóm draft cũ không bao phủ toàn bộ cây nguồn. Cây đã duyệt ở C14 và chốt NAV-MENU-B01; không tự mở rộng scope implementation hoặc duyệt layout/nghiệp vụ trang đích.

Nguồn chưa đủ: Quit semantics; Logs chỉ thấy nhãn; Parameters chỉ có password gate trong map; policy quay lại đích đã duyệt, gesture thoát từng trang vendor còn thiếu nguồn. Phân biệt Transfer package (PDF24, software V3) với hình file browser trong Screen Map; Backup chỉ machine parameters theo PDF28; hai trang customization cột/nút không có trên CybTouch. Bước tiếp theo: thiết kế và duyệt layout/nghiệp vụ từng trang con theo cây đã chốt, người dùng đã đồng ý bắt đầu Manual movement / PB09. Nhánh Load/New/Save as thuộc menu Part vẫn cần lượt duyệt riêng.

Kiểm tra bản xem/nguồn/đường đi có báo cáo ở assets/navigation/VALIDATION.json; chỉ kiểm tra tài liệu. Không chạy vendor software hoặc hardware; 60 acceptance sản phẩm vẫn NOT_RUN.

## Cập nhật phê duyệt C14

Đã lưu NAV-MENU-B01 với SPEC, STRUCTURE.json và ba ảnh giữ nguyên byte của lượt duyệt. Sổ APPROVALS có entry và lịch sử C14; PB01-B01 / PB02-PART-MENU-B01 giữ nguyên. 19 nhánh/20 liên kết và policy về tầng/trang gọi trước được duyệt; năm mục OPEN vẫn có gate rõ. Toàn bộ trang đích chưa được duyệt bởi việc chốt navigation.

## PB09 — UI đã duyệt C15, đang rà sâu chức năng

Người dùng đồng ý làm PB09 rồi báo để kiểm tra. [Bản xem](drafts/v0.1/REVIEW-PB09.html), [ghi chú](drafts/v0.1/PB09_REVIEW.md) và PB09_REVIEW.json là draft hiện hành. Có 20 mục audit (không phải 20 nút), tám nhóm dữ liệu, 13 ảnh native cho hai profile/Việt–Anh/state và popup cữ. Đã mở nguồn X00161 và PDF22; so lại draft cũ. Giữ bố cục hai vùng dầm/cữ, không gán nút − của cữ thành dầm xuống. Bản xem chỉ đổi nhãn trạng thái minh họa giữ/nhả, không tính/chạy vị trí, không kết nối hardware.

P13 group-only, hold/release, vị trí readonly, không Teach là đề xuất cần duyệt; chưa được nâng từ approval menu thành hành vi PB09. Lực/model/đơn vị, Up/pedal, kẹp/crowning, unlock riêng, tab và menu context riêng của Manual giữ rõ phần OPEN. Bản unknown không dùng zero thay dữ liệu thiếu. Source ton 10 và tọa độ ví dụ không là thông số máy.

Kiểm tra tài liệu có báo cáo ở assets/pb09/VALIDATION.json, không phải acceptance sản phẩm. Cập nhật C15: UI đã chốt PB09-B01, function map NOT_REVIEWED. Package mới chỉ có UI/ảnh/manifest, không có chức năng được duyệt. Các package cũ PB01-B01, PB02-PART-MENU-B01, NAV-MENU-B01 giữ nguyên. 60 acceptance sản phẩm vẫn NOT_RUN. Bước tiếp theo: duyệt contract từng function theo PB09_FUNCTIONS; không hỏi lại phần UI đã chốt.

## C15 — UI-only và hồ sơ function Manual

Người dùng duyệt riêng UI và yêu cầu đào sâu chức năng. Đã chốt PB09-B01: 13 ảnh native, ảnh so sánh, UI_VARIANTS và SPEC; manifest layout APPROVED / function_map NOT_REVIEWED, mảng functions trống có chủ ý. Không tự chốt P13/hold/release/lực/Stop/Up hoặc điều kiện chặn từ hình thức UI.

[Atlas 20 mục](drafts/v0.1/REVIEW-PB09-FUNCTIONS.html), [hồ sơ chi tiết](drafts/v0.1/PB09_FUNCTIONS.md), PB09_FUNCTIONS.json mô tả nguồn, chỗ chưa đủ, trigger, điều kiện, state/data, end/cancel, ví dụ và câu hỏi quyết định. Có 19 vùng trên ảnh UI đã duyệt; pedal là mục ngoài màn hình. Dữ liệu chỉ đọc và các button được phân biệt rõ.

Nguồn đọc lại: R01 PDF12/13/18/22/32/35/60/61. Điểm mới: hàng khóa mở chọn riêng phía, không nhả khóa cơ; không tự áp Up Preferences lên Manual; kẹp/crowning là lối chọn cơ cấu, chưa chứng minh click là phát I/O; bàn tay cần đối chiếu Status zone toàn cục; tab phải mới là giả thuyết OEM. Không áp logic pedal chu kỳ Auto sang Manual. Không dùng thiếu reference làm quy tắc khóa mọi jog chưa được thiết kế.

Chức năng vẫn NOT_REVIEWED. Ưu tiên duyệt selector → actual → −/+ → Stop, sau đó dầm nhóm/riêng → Up/pedal/lực, rồi thiết bị phụ/navigation. Không chọn API/mapping controller hoặc chạy hardware. 60 acceptance sản phẩm vẫn NOT_RUN.

## C16 — duyệt nhóm cữ và Dừng, PB09-B02 active

Người dùng “ok,chốt duyệt” sau đề xuất duyệt MF08–MF12 và bốn quy tắc được nêu. Chốt đúng nhóm đã trình; không duyệt cả 20 mục hoặc toàn bộ contract chi tiết. Registry PARTIALLY_APPROVED, năm rule và 15 ID chưa duyệt được liệt kê rõ. B02 kế thừa UI C15 bằng ảnh nguyên byte; B01 và các package cũ giữ nguyên. Atlas và dossier hiện hành hiển thị C16 trên từng mục đã chốt.

Chọn X/R/Z1/Z2 chỉ đổi selection; vị trí chỉ hiển thị; giữ −/+ tạo yêu cầu, nhả kết thúc, đổi trục/rời trang không tiếp tục yêu cầu cũ; Dừng kết thúc yêu cầu Manual và chỉ báo đã dừng khi có phản hồi tương ứng. Tốc độ/giới hạn, datum/readback/stale, permits, đa chạm/mất focus/liên lạc, phương pháp/thời gian dừng và cách xử lý từng thiết bị phụ còn mở. P13/Up/pedal/lực/capability/navigation khác chưa được duyệt.

Bước tiếp theo: rà dầm nhóm/riêng → Up/pedal/lực; sau đó thiết bị phụ và navigation. Không hỏi lại MF08–MF12 trong phạm vi rule đã chốt. 60 acceptance sản phẩm vẫn NOT_RUN; chưa triển khai hoặc thử hardware.

## C17 — hoàn tất duyệt PB09, 20/20 mục

Người dùng yêu cầu “ok,duyệt nốt 15 mục còn lại để finished phần này”. Đã chốt PB09-B03 active, UI/function APPROVED. UI C15 và năm rule C16 được giữ nguyên; 15 mục còn lại duyệt theo dossier hiện hành, có rule và gate rõ. Không còn ID NOT_REVIEWED trong PB09; không hỏi duyệt lại các lựa chọn này.

P13 đã chốt cho bản đầu: dầm đôi vận hành theo nhóm; điều khiển riêng từng phía để sau. Up giữ/nhả theo rule, Force/các slot phụ giữ chỉ đọc/mờ tới khi đủ capability. Status tap → PB10 là lựa chọn đích, bằng chứng location inference vẫn giữ riêng. MF16 Menu context và MF17 tab OEM giữ OPEN/gate vì thiếu nguồn. Đây là các khoảng thiếu đã được ghi nhận trong thiết kế chốt, không phải 15 mục vẫn chờ duyệt.

Khảo sát motion/dữ liệu máy tiếp tục riêng (speed/limits/datum/feedback/Y1–Y2/pedal/stop/permits/timing). PB10 và các trang đích chưa tự được duyệt. Lượt catalogue/UI/function của PB09 hoàn tất; trang kế tiếp đề xuất PB10 Machine status theo luồng đã chốt, chờ người dùng chọn tiếp. Không triển khai sản phẩm/hardware ở task này. 60 acceptance sản phẩm vẫn NOT_RUN.

Các file hiện hành: APPROVALS.md, approved/PB09/B03, PB09_FUNCTIONS/PB09_REVIEW và hai viewer, DECISIONS/INDEX/README, verifier/checker và báo cáo. B01/B02 cùng các package khác giữ nguyên hash.

Kiểm tra C17: registry/baseline PASS; 112 kiểm tra bản xem và 51 kiểm tra atlas PASS; 13 ảnh native khớp UI C15. 48 file approved trước C17 giữ nguyên; năm rule C16 được kế thừa nguyên dữ liệu. Đây là kiểm tra tài liệu, 60 acceptance sản phẩm vẫn NOT_RUN.

## PB10 — đã chuẩn bị bản so sánh, chờ người dùng kiểm tra

Người dùng đồng ý duyệt PB10 Machine status sau Manual và giao làm xong báo kiểm tra. Đã đọc R01 PDF12/13/17 và đối chiếu X00064/X00113/X00114; PDF61 dùng bằng chứng pump đã có ở baseline trước. Dựng lại ba cột DI/DO/Axis+Analog và đúng Back/Tracer/Beam trace/Stop, không đưa menu/shortcut của draft cũ vào native.

File hiện hành: drafts/v0.1/REVIEW-PB10.html, PB10_REVIEW.md, PB10_REVIEW.json; ảnh/report assets/pb10; công cụ build_pb10_review.py và check_pb10_review.cjs. Có 18 mục tra nghĩa và 12 biến thể native 1280 × 800 cho hai profile/Việt–Anh/sample–unknown–mixed. Đường Back có minh họa PB09/PB01 với context giữ nguyên; Stop không tự tạo xác nhận dừng.

Điểm nguồn quan trọng: số nguồn có nhãn Set position; hai cột Đặt/Thực là đề xuất đích. Hai dòng moving/inactive-outside cùng màu đỏ trong legend tĩnh nên không suy màu động. Scope tracer khác Beam trace; cả hai đề xuất giữ mờ/để sau. IO/analog dùng namespace SIM, 24V/Overload/limits/tolerance chưa cấu hình, không force output hoặc giả hardware.

Kiểm tra tài liệu: 207 kiểm tra PASS, 12 native đúng kích thước, 26 liên kết, 66 file approved giữ nguyên. Không chạy vendor/hardware; 60 acceptance sản phẩm NOT_RUN. PB10 UI/function vẫn NOT_REVIEWED, chưa tạo baseline. Bước tiếp theo: người dùng kiểm tra bố cục 1:1, phản hồi/duyệt UI, rồi chốt function map trong phạm vi rõ. Không hỏi lại các quyết định PB09 đã duyệt.

## PB10 — bổ sung nguồn dữ liệu dự kiến

Sau câu hỏi về chỉ inspire UI hay cần chỉ rõ dữ liệu SMC606, đã thêm drafts/v0.1/PB10_DATA_SOURCES.md và link từ viewer/INDEX/REVIEW/JSON. Mức hiện tại là ý nghĩa/nguồn dự kiến/chiều đọc-ghi/validity, chưa API/register/channel hoặc ownership thực thi. Tách target, command counter và feedback thực; input/output readback khác phản hồi cơ cấu; phase/in-tolerance có thể do chương trình máy chấn tự viết; analog/24V/overload cần capability. HMI context không mặc định từ SMC606. Dữ liệu hiện tại vẫn fixture-only. Bản bổ sung PROPOSED, PB10 UI/function chưa được duyệt; không tự nâng thành quyết định kiến trúc hoặc thử hardware.

## C18 — PB10 được duyệt toàn bộ; đề xuất PB11 tiếp theo

Người dùng duyệt toàn bộ hồ sơ PB10 và yêu cầu cập nhật/check trang tiếp theo. Đã chốt PB10-B01: UI APPROVED, 18/18 function, DATA_SOURCES về ý nghĩa và nguồn dự kiến đã duyệt. 12 ảnh native/comparison sao nguyên byte; mọi baseline trước giữ nguyên. Không còn mục chờ duyệt thiết kế PB10. Scope/Beam trace để sau; analog/24V/overload giữ gate; source semantics không thành API/register/wiring/ownership đã xác minh. Không thử controller/hardware; 60 acceptance sản phẩm NOT_RUN.

Đã kiểm tra NAV-MENU-B01: Menu → … → User preferences. Trang tiếp theo đề xuất PB11, bắt đầu User preference 1 (ngôn ngữ, đơn vị, hiển thị trục và các nhánh tùy chọn). Nguồn có bốn trang cơ bản, Materials/Set clock và hai customization VisiTouch riêng; không coi cả nhóm là một trang. PB11 vẫn NOT_REVIEWED, C18 không tự giao dựng hoặc duyệt trang này.

## PB11-P1 — đã chuẩn bị trang 1, chờ người dùng kiểm tra

Người dùng đồng ý thực hiện PB11 User preferences, bắt đầu trang 1 và yêu cầu báo kiểm tra khi xong. Đã đọc nguồn R01 PDF14–17/PDF12, mở X00080 và PDF14/15/16; dựng danh sách 11 hàng, 18 mục đối chiếu chức năng và tài liệu nguồn/ý nghĩa dữ liệu. **Đây là chuẩn bị draft, không có quyết định phê duyệt mới:** PB11-P1 UI/function NOT_REVIEWED; parent PB11 và registry giữ nguyên.

File hiện hành: [viewer đối chiếu](drafts/v0.1/REVIEW-PB11-P1.html), [hồ sơ 18 mục](drafts/v0.1/PB11_P1_REVIEW.md), PB11_P1_REVIEW.json và [nguồn dữ liệu](drafts/v0.1/PB11_P1_DATA_SOURCES.md). Công cụ build_pb11_p1_review.py/check_pb11_p1_review.cjs; báo cáo assets/pb11-p1/VALIDATION.json. Bốn native Việt/Anh × mẫu/chưa nạp dùng cùng layout cho hai profile; toolbar chọn context chỉ phục vụ duyệt.

Ảnh nguồn là montage bị trang 2 che một phần trang 1; có hatch và chế độ toàn montage, không giả screenshot đầy đủ. mm giữ lựa chọn C03; sigma N/mm², yes2 và trái/dưới được ghi đúng mức đề xuất/phạm vi hiện hành. Đơn vị lực và BDC giữ —, phôi đồ họa để sau. Language chỉ đổi trong phiên minh họa; policy lưu settings chưa chốt. Materials/Next/Menu/Status dùng route card giữ context, chưa tích hợp hoặc sửa prototype đã duyệt; cleaning chưa có luồng khóa chạm/thoát.

Kiểm tra tài liệu/bản xem: 156 mục PASS, 19 liên kết, bốn ảnh đúng 1280 × 800 và 85 file approved giữ nguyên. Đã mở ảnh so sánh, native Việt và bản English chưa nạp để kiểm tra bố cục. Không thử sản phẩm/controller/hardware; 60 acceptance vẫn NOT_RUN.

Bước tiếp theo: người dùng đối chiếu PB11-P1 với manual, phản hồi/duyệt UI và các rule trong phạm vi được nêu. Không tự làm trang 2 hoặc chốt toàn nhóm PB11; trang 2–4, Materials, Set clock và hai customization giữ scope riêng. Không hỏi lại PB01/PB09/PB10/NAV-MENU đã duyệt. NotebookLM project ID vẫn chưa có; tài liệu local đủ cho lượt này.

## C19 — duyệt PB11 trang 1; đã bổ sung toàn nhánh để duyệt lần lượt

Người dùng “duyệt PB11, sau đó bổ sung lần lượt các page còn thiếu”. Chốt đúng phần đã được trình: **PB11-P1-B01 APPROVED**, UI, 11 hàng/18 rule và source semantics. Parent PB11 PARTIALLY_APPROVED; mỗi child P2–P6/Set clock và PB07/Custom vẫn NOT_REVIEWED. Không coi các trang chưa trình là đã được duyệt. Bốn ảnh native P1 và comparison được sao nguyên byte; 85 file baseline trước C19 giữ nguyên. Tổng approved hiện có 96 file.

Đã kiểm kê lại screen map: sáu trang nối tiếp, hai nhánh Materials/PB07 và Set clock/PB11-CLOCK. Đọc sâu Materials còn có Custom configuration/PB07-CUSTOM. Vì vậy có tám màn trong screen map và thêm một nhánh sâu, không lẫn giới hạn customization của CybTouch với số màn được minh họa. Trang 5–6 giữ trong catalogue, khả dụng sản phẩm đích chưa chốt.

File hiện hành: [bộ đối chiếu](drafts/v0.1/REVIEW-PREFERENCES.html), [catalogue/50 mục bổ sung](drafts/v0.1/PREFERENCES_REVIEW.md), PREFERENCES_REVIEW.json, PREFERENCES_WORK_PLAN.md; tools build_preferences_review.py, templates/preferences_review.html và check_preferences_review.cjs. Bộ xem có chín tab, P1 dùng ảnh baseline và tám trang mới chờ duyệt; mở mặc định P2. P1/Materials và P2/Set clock có entry minh họa từ toolbar; P2→Clock, Materials→Custom và Back hoạt động trong draft. Native P1 không bị thêm hotspot mới.

Đã đọc text R01 PDF14–21 và mở X00080/94/105/131/146/155 cùng trang nguồn liên quan. Source P2/P3/P4 chỉ có montage, crop và hatch đánh dấu che; P4 hai nhãn Allow “New”… / Allow “Default”… chưa đủ chữ, không tự đoán. Nhãn/giá trị read-only — cho settings chưa xác nhận; force/BDC/trace tiếp tục gate đã chốt. Clear indexation, Up, PP/retraction, storage/clock/calibration/material model có nguồn/contract riêng, chưa ánh xạ API SMC606.

Kiểm tra: viewer mới **294 mục PASS**, 18 ảnh native Việt–Anh, 39 liên kết, 96 file approved giữ nguyên; P1 **158 mục PASS**, bốn ảnh native nguyên trạng. Đã mở ảnh native của từng trang và ảnh so sánh; chỉnh source crop/occlusion P2/P3, directories header P4 và tháng ở Clock, sau đó kiểm tra lại PASS. Chỉ kiểm tra tài liệu; chưa thử sản phẩm/controller/hardware, 60 acceptance vẫn NOT_RUN.

Bước tiếp theo: người dùng kiểm tra **PB11-P2** trong bộ xem; duyệt/sửa UI và từng function theo phạm vi cụ thể, rồi P3/P4/P5/P6 và các nhánh. Các trang còn lại đã có draft nên không phải dựng lại từ đầu. Không hỏi duyệt lại P1/PB09/PB10 hoặc quyết định đã chốt. NotebookLM ID vẫn chưa có; local manual đủ cho lượt này. Chưa chọn HMI/runtime/stack hoặc implementation plan sản phẩm.

## Kiểm tra lại vị trí hồ sơ sau C19

Người dùng yêu cầu thống nhất mọi hồ sơ tại pressbrake vì liên kết chat vừa qua ở Documents/Codex. Đã kiểm tra 30 file Preferences mới nhất và 437 file mirror cũ: mọi file đều đã có tại E:, không kéo tài liệu cũ C: ghi đè E:. Các launcher C: chỉ chuyển hướng và bốn PNG P1/P2 khớp project.

Đã thêm OPEN-REVIEW.html / OPEN-PREFERENCES.html / OPEN-PB11-P2.html / OPEN-PB11-P1.html ngay tại gốc pressbrake; đọc bản xem từ các điểm này. Toàn bộ công cụ/template/data để dựng bản xem đang ở docs/tools và docs/ui-spec; không cần payload phiên C: để sử dụng hồ sơ. Nguồn soạn thảo của các lượt Preferences cùng bản trình đã được lưu ở archives/session-preferences-work-2026-11-08.zip, có manifest SHA-256; các script lưu trữ không được chạy lại.

Báo cáo: docs/LOCATION_AUDIT.md/json. 96 file approved giữ nguyên và verifier PASS. Công việc thiết kế tiếp theo không đổi: kiểm tra PB11-P2; P1 đã duyệt C19, các trang mới giữ NOT_REVIEWED. Không có phê duyệt mới hoặc thử hardware trong lượt rà vị trí.

## Tập trung draft vào một thư mục
Người dùng yêu cầu mọi draft có một nơi để kiểm tra trước khi chốt approved. Đã chuyển workspace 142 file sang docs/drafts/v0.1 và cập nhật đường dẫn trong công cụ, hồ sơ và các điểm mở. docs/drafts/INDEX.html là danh sách chờ duyệt sinh từ APPROVALS.md.
PB11-P1 vẫn APPROVED C19 tại docs/approved/PB11-P1/B01; trang 2-6 và các nhánh mới tiếp tục NOT_REVIEWED. Khi duyệt, tạo package đúng scope trong approved, cập nhật registry và loại khỏi pending index. Không có phê duyệt mới trong lượt sắp thư mục.
Thư mục ui-spec cũ chỉ giữ chuyển hướng cho tab đang mở và tài liệu provenance lịch sử PB01; không soạn tiếp ở đó. Bước thiết kế tiếp theo vẫn là kiểm tra PB11-P2.

Kiểm tra sau khi chuyển thư mục: Preferences 294 mục PASS, P1 158 mục PASS, kiểm tra chỉ mục/ảnh/redirect 53 mục PASS. Đã mở ảnh chỉ mục để rà bố cục: 15 mục chờ duyệt, 6 package đã duyệt; P1 chỉ ở nhóm đã duyệt. Đủ 142 file workspace tại vị trí mới; 96 file approved giữ nguyên byte. Báo cáo: DRAFTS_MIGRATION.json. Bản xem cũ redirect giữ đúng page/hash, không tạo workspace draft thứ hai.


## PB02 Programs — đã chuẩn bị bản chi tiết, chờ người dùng kiểm tra

Người dùng giao bám theo công việc hiện tại, tạo các phần cần duyệt tiếp trong drafts rồi báo kiểm tra. Lượt này hoàn thiện nhóm PB02 Programs/Load và các nhánh New, Save/Save as, ghi đè, xóa, Lưu/Bỏ thay đổi/Hủy và lỗi đọc/ghi/xóa. Không tự giao tiếp PB03–PB12 hoặc nâng approval từ yêu cầu dựng draft.

- Điểm mở: [OPEN-PB02.html](drafts/v0.1/OPEN-PB02.html) hoặc [REVIEW-PB02-PROGRAMS.html](drafts/v0.1/REVIEW-PB02-PROGRAMS.html). PB02 trong pending index trỏ vào dossier mới; menu Part C13 giữ companion riêng.
- Hồ sơ: PB02_PROGRAMS_REVIEW.md/json, PB02_PROGRAMS_WORK_PLAN.md trong drafts/v0.1; nguồn riêng trong drafts/v0.1/tools gồm build_pb02_programs_review.py, templates/pb02_programs_review.html và check_pb02_programs_review.cjs. Không chạy lại build_pb02_review.py vì menu Part đã được duyệt.
- Đã đọc trực tiếp R01 PDF65–66 và mở X00756/758/777/778. Giữ bố cục file manager, thay preview đồ họa/cột KB bằng metadata Numerical/profile/bước; import/export/move/folder CRUD giữ mờ. Popup guard/overwrite/lỗi ghi rõ là đề xuất, không giả ảnh manual tương ứng.
- Có 26 contract, 12 nhóm dữ liệu và 16 tình huống; 34 ảnh native Việt/Anh và Load cho profile đơn. Tương tác chỉ thay fixture trong bộ nhớ trang, không LocalStorage/file/network/controller.
- Kiểm tra viewer: 232 mục PASS, 48 liên kết, không lỗi trình duyệt/tràn chữ, context giữ khi Hủy/lỗi, nested Save as không tự tiếp tục Load, tên trùng/profile và xác nhận xóa đúng luồng minh họa. Đã mở ảnh native và comparison để kiểm tra bố cục. Báo cáo assets/pb02-programs/VALIDATION.json; đây là kiểm tra tài liệu/bản xem.
- PB02 UI/function vẫn NOT_REVIEWED. Tên tối đa/Unicode, default New, overwrite/delete, validation/quyền, storage/transaction, soft keyboard/IME và recovery giữ đúng mức đề xuất/OPEN. Các package approved và APPROVALS.md giữ nguyên. 60 acceptance sản phẩm vẫn NOT_RUN; chưa chọn HMI/runtime hoặc chạy hardware.
- Bước tiếp theo: người dùng kiểm tra Load trước, rồi New → Save as → ghi đè/xóa/guard/lỗi; phản hồi theo state/PF01–PF26. Sau phê duyệt mới freeze đúng scope và cập nhật registry; không hỏi lại C13 hoặc các baseline khác đã chốt.


## Điều chỉnh vị trí nguồn draft PB02 theo yêu cầu người dùng

Toàn bộ file của draft PB02 Programs nằm trong docs/drafts/v0.1, gồm HTML xem, Markdown/JSON, work plan, ảnh/báo cáo, shortcut OPEN-PB02.html và nguồn dựng/kiểm tra/template tại tools/ bên trong workspace draft. Đã chuyển bốn file trước đây ở gốc project/docs/tools vào đây và sửa cách xác định đường dẫn tương đối; không duy trì bản sao nguồn riêng ở vị trí cũ.

Điểm người dùng kiểm tra là docs/drafts/v0.1/REVIEW-PB02-PROGRAMS.html hoặc docs/drafts/INDEX.html. OPEN-REVIEW.html là chỉ mục chung của project theo AGENTS.md. Các công cụ chung verify_approvals.py/build_drafts_index.py vẫn ở docs/tools. Việc sắp vị trí không phê duyệt PB02 hoặc đổi package approved/registry.


## Rà lại độ bao phủ manual của PB02 — 09/11/2026

Theo yêu cầu kiểm tra tất cả function tương ứng manual, đã đọc lại text và mở ảnh toàn trang R01 PDF65–69, đối chiếu native Load; đọc thêm PDF70–72 để giữ ranh giới Group/Batch đã để sau. Kết luận: **PB02 chưa tương đương toàn bộ manual**. Có luồng Numerical cơ bản, còn các màn File Management mở rộng chưa dựng.

- Hồ sơ mới trong drafts/v0.1: PB02_MANUAL_AUDIT.json/md; viewer PB02 có bảng 32 điểm đối chiếu nguồn và mức bao phủ. Các điểm bao gồm thao tác, dữ liệu, chi tiết ảnh và nhánh ngoài phạm vi, không phải 32 function đã triển khai.
- Bổ sung Refresh danh sách/vùng thư mục và đếm hàng; sửa nhãn/thứ tự Export trước Import; bỏ suy đoán Delete folder tại icon vùng cây. Refresh giữ work copy, buffer tên, bộ lọc và bản lưu mẫu; không làm sống lại bản đã xóa. Đã sửa lỗi vẽ lại danh sách làm nút Xóa bật trong Save as.
- Dossier tăng từ 26 lên 35 contract PF01–PF35. PF27 là Refresh; PF28–PF35 tách nguồn NC/Network/Favorite, thư mục, Export, Import, Move, Transfer/multi-select; chúng mới có contract/slot mờ, không phải màn hoặc chức năng đã hoạt động đầy đủ.
- Bảng nguồn: 10 điểm có draft/minh họa, 6 thích nghi, 2 mới bổ sung, 9 đang đề xuất để sau, 3 để sau đã chốt (Graphical 2D/Group/Batch), 2 thiếu bằng chứng (dấu cạnh Name và thùng rác vùng thư mục). Không gán gesture sort hoặc xóa thư mục từ ảnh tĩnh.
- Kiểm tra bản xem sau cập nhật: 274 mục PASS, 58 liên kết, 34 native, không lỗi trình duyệt/tràn chữ. Các rule bổ sung vẫn NOT_REVIEWED, không có approval mới; approved và registry giữ nguyên. 60 acceptance sản phẩm vẫn NOT_RUN.
- Muốn PB02 đủ toàn bộ File Management trong manual cần lượt draft riêng cho các màn hai vùng/source chooser/cây thư mục/Import/Export/Move/multi-select/Transfer và các popup/quyền/lỗi. Giữ tách biệt với nhánh package Transfer của NAV-MENU và không hỏi lại Graphical 2D/Group/Batch đã chốt để sau.
