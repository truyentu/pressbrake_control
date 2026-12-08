# Master Index — Kho Tri Thức Kỹ Thuật Pressbrake CAD/CAM/CNC (38/38 PDFs)

**Ngày chuẩn hóa:** 2026-12-07  
**Thư mục gốc:** `docs/step-sheet-metal-papers/`  
**Trạng thái kiểm chứng:** `38/38` PDF hợp lệ (0 mất, 0 trùng, SHA-256 verified trong [`MIGRATION_MAP.json`](./MIGRATION_MAP.json)), `9` đặc tả kỹ thuật sẵn sàng lập trình ([`kb/00..08`](./kb/00-notation-and-frames.md)) + bộ catalog chuẩn 28 dao/cối ([`kb/amada_euro_catalog_seed.json`](./kb/amada_euro_catalog_seed.json)), chỉ mục máy đọc [`INDEX.json`](./INDEX.json), cùng 2 script kiểm chứng độc lập [`tools/verify_kb.py`](./tools/verify_kb.py) và [`tools/verify_formulas.py`](./tools/verify_formulas.py).

> [!IMPORTANT]
> **Ranh giới Kiến trúc & Bản quyền (`ADR-001` / `ADR-002` — Bắt buộc tuân thủ):**
> - **Python Sidecar (`127.0.0.1:8000`, tiến trình độc lập):** Cô lập tuyệt đối toàn bộ hạt nhân **`LGPL-2.1`** (`OpenCASCADE` / `pythonocc-core` / `FreeCAD_SheetMetal` / `STEP XCAF` / `B-Rep AAG` / `Foil Mesh export` / `DXF export`). Không được link tĩnh hoặc nhúng mã `LGPL-2.1` vào assembly `.NET`.
> - **`.NET 10` (`repo-core` / `repo-hmi` / `repo-contracts`, Owner IP thuần):** Thực thi toàn bộ toán học độc quyền — `K-Factor/BD/BDT`, `AABB-BVH` collision engine, `Branch-and-Bound / A*` bend sequencing, `Backgauge CPF (X, R, Z1, Z2)`, `SCP/Tool Segmentation/Multi-Station z_i`, `Air Bending (Y-depth, Force, Springback, Crowning)`, `Bump/Step Bending`, `2-Stage Hemming`, `1-Trial Correction`.
> - **An toàn phần cứng:** Giữ cứng `hardware_authorized=false` (mọi kết quả chỉ dùng cho tính toán/mô phỏng ngoại tuyến cho đến khi có phê duyệt phần cứng riêng biệt).

---

## 1. Bảng Định Tuyến Nhanh (`Task Code → Đọc đúng 1–2 file kb/*.md`)

Khi triển khai bất kỳ gói công việc nào dưới đây, kỹ sư / coding agent chỉ cần đọc **đúng 1–2 tài liệu `kb/*.md`** tương ứng (kèm quy ước ký hiệu chung ở [`kb/00-notation-and-frames.md`](./kb/00-notation-and-frames.md) khi chuyển đổi công thức):

| Task Code | Phạm vi triển khai | Đọc đúng 1–2 file `kb/*.md` | Thư mục PDF chính | Tầng kiến trúc & License Boundary |
| :--- | :--- | :--- | :--- | :--- |
| **`STEP-3D-U1`** | Import STEP Assembly (`XCAF`), xây dựng `AAG`, tách vỏ `Sheet/Thickness`, nhận diện lỗ / relief / joggle / deformation features | 1. [`kb/00-notation-and-frames.md`](./kb/00-notation-and-frames.md)<br>2. [`kb/01-step-brep-aag.md`](./kb/01-step-brep-aag.md) | `01_step_brep_aag/` (`9` PDF) | Python Sidecar (`OCCT LGPL-2.1`) → `repo-contracts` DTO |
| **`STEP-3D-U2`** | `Border Trihedron`, `Unfolding Tree`, trải lỗ xuyên uốn, chống tự chồng lấn 2D, `BDT` / `K-Factor` / `BA` / `BD` & xuất DXF | 1. [`kb/00-notation-and-frames.md`](./kb/00-notation-and-frames.md)<br>2. [`kb/02-unfolding-flat-pattern.md`](./kb/02-unfolding-flat-pattern.md) | `02_unfolding_flat_pattern/` (`4` PDF) | Python Sidecar (`OCCT` unfolding/DXF) + `repo-core` (`K/BD/BDT` math) |
| **`STEP-3D-U3`** | Lưới bản lề `Foil Mesh`, va chạm lai 2D/3D, 4-level `AABB-BVH`, quét góc động (`Swept-Angle` + `Overbend`) & rút phôi (`Part Extraction`) | 1. [`kb/00-notation-and-frames.md`](./kb/00-notation-and-frames.md)<br>2. [`kb/03-foil-kinematics-collision.md`](./kb/03-foil-kinematics-collision.md) | `03_foil_kinematics_collision/` (`3` PDF) | Python Sidecar (`Foil Mesh` export) + `repo-core` (`.NET 10` BVH & collision) |
| **`STEP-3D-U4`** | Mở ngược `Branch-and-Bound / Weighted A*`, `7` luật `PART-S`, hàm chi phí mờ (`Fuzzy Cost`) & cắt tỉa theo chuyển đổi dung sai | 1. [`kb/04-bend-sequence-backgauge.md`](./kb/04-bend-sequence-backgauge.md)<br>2. [`kb/03-foil-kinematics-collision.md`](./kb/03-foil-kinematics-collision.md) | `04_bend_sequence_backgauge/` (`5` PDF) | `repo-core` (`.NET 10` pure Owner IP) |
| **`CAM-U5`** | Quy hoạch ngón cữ sau `CPF` (`X, R, Z1, Z2`), 5 mẫu va chạm `Z/U/Ω`, hốc dao `C-Feature`, phủ tập `SCP`, ghép đoạn dao + `Horn` & bố trí đa trạm `z_i` | 1. [`kb/05-tooling-segmentation-stations.md`](./kb/05-tooling-segmentation-stations.md)<br>2. [`kb/04-bend-sequence-backgauge.md`](./kb/04-bend-sequence-backgauge.md) | `05_tooling_segmentation_stations/` (`4` PDF)<br>+ `04_bend_sequence_backgauge/` | `repo-core` (`.NET 10` pure Owner IP) + `repo-hmi` Setup UI |
| **`CNC-U6`** | Cơ học Air Bending (De Vin 3-section, Vorkov Circular, trục `Y`, lực có ma sát, `Springback`, `Crowning`), `Bump/Step Bending`, `2-Stage Hemming`, bù 1 nhát thử & `DFM / Effort Estimation` | 1. [`kb/06-air-bending-mechanics-crowning.md`](./kb/06-air-bending-mechanics-crowning.md)<br>2. [`kb/07-bump-hemming-ml-dfm.md`](./kb/07-bump-hemming-ml-dfm.md) | `06_air_bending_mechanics_crowning/` (`7` PDF)<br>+ `07_bump_hemming_ml_dfm/` (`6` PDF) | `repo-core` (`.NET 10` pure Owner IP, `hardware_authorized=false`) |
| **`TOOLING-U7`** | Thư viện 28+ dao/cối chuẩn Amada-Promecam / Wila lưu SQLite, nguồn 2D Contour đùn 3D Mesh / `.STL` + `Horn`, `Holder`/`Die Riser`/`Multi-V`/`TipOffsetX`, Dao chuyên dụng (`Offset Z`/`Spring Hem`/`Rolla-V`), Tách Đa Setup & `Tool Picker` tương tác (`DM03/DM04/DM05/DM09`) | 1. [`kb/08-amada-tooling-holders-special-dies.md`](./kb/08-amada-tooling-holders-special-dies.md)<br>2. [`kb/05-tooling-segmentation-stations.md`](./kb/05-tooling-segmentation-stations.md) | `05_tooling_segmentation_stations/` (`4` PDF)<br>+ [`kb/amada_euro_catalog_seed.json`](./kb/amada_euro_catalog_seed.json) | `repo-core` (`.NET 10` pure Owner IP, SQLite + 3D/STL extruder) + `repo-hmi` (`DM09/DM03/DM04/DM05`) |

### Bản đồ toàn bộ 9 đặc tả trong `kb/`

| File đặc tả | Vai trò | Số bài báo chính | Liên kết |
| :--- | :--- | :---: | :--- |
| `kb/00-notation-and-frames.md` | Quy ước toán học duy nhất, hệ tọa độ 7 trục CNC (`X, Y1/Y2, Z1/Z2, R, V`), bảng quy đổi ký hiệu cho đủ 38 bài báo & tổng hợp lỗi ấn bản | 38/38 | [Mở `kb/00`](./kb/00-notation-and-frames.md) |
| `kb/01-step-brep-aag.md` | Đọc `.STEP`, `AAG`, tách vỏ `Sheet/Thickness`, nhận diện lỗ/relief/joggle/deformation | 9 chính (+ cross-links) | [Mở `kb/01`](./kb/01-step-brep-aag.md) |
| `kb/02-unfolding-flat-pattern.md` | `Border Trihedron`, `Unfolding Tree`, trải lỗ xuyên uốn, chống tự chồng lấn 2D, `BDT` / `K-Factor` | 4 chính (+ cross-links) | [Mở `kb/02`](./kb/02-unfolding-flat-pattern.md) |
| `kb/03-foil-kinematics-collision.md` | Lưới bản lề `Foil Mesh`, va chạm lai 2D/3D, `AABB/OBB-BVH`, góc quét động & kiểm tra rút phôi | 3 chính (+ cross-links) | [Mở `kb/03`](./kb/03-foil-kinematics-collision.md) |
| `kb/04-bend-sequence-backgauge.md` | Mở ngược `Branch-and-Bound / A*`, Fuzzy, `7` luật `PART-S`, lập kế hoạch ngón cữ sau `CPF` & chuyển đổi dung sai | 5 chính (+ cross-links) | [Mở `kb/04`](./kb/04-bend-sequence-backgauge.md) |
| `kb/05-tooling-segmentation-stations.md` | 5 mẫu va chạm `Z/U/Ω`, hốc dao `C-Feature`, bài toán phủ tập `SCP`, ghép đoạn dao + `Horn`, bố trí đa trạm `z_i` | 4 chính (+ cross-links) | [Mở `kb/05`](./kb/05-tooling-segmentation-stations.md) |
| `kb/06-air-bending-mechanics-crowning.md` | Mô hình 3 vùng De Vin, Circular Vorkov, chiều sâu trục `Y`, lực chấn có ma sát, `Springback`, độ võng dầm & `Crowning` | 7 chính (+ cross-links) | [Mở `kb/06`](./kb/06-air-bending-mechanics-crowning.md) |
| `kb/07-bump-hemming-ml-dfm.md` | Rã cung `Bump/Step Bending`, tách 2 bước `Hemming`, bù hành trình sau 1 nhát thử & `DFM / Effort Estimation` | 6 chính (+ cross-links) | [Mở `kb/07`](./kb/07-bump-hemming-ml-dfm.md) |
| `kb/08-amada-tooling-holders-special-dies.md` | Thư viện 28 dao/cối Amada-Promecam / Wila, nguồn 2D Contour → 3D/STL + `Horn`, `Holder`, `Die Riser`, `Multi-V`, `TipOffsetX`, Dao chuyên dụng & Tách Đa Setup (`TOOLING-U7`) | 4 (`P22..P25`) + chuẩn công nghiệp | [Mở `kb/08`](./kb/08-amada-tooling-holders-special-dies.md) · [Catalog JSON](./kb/amada_euro_catalog_seed.json) |

---

## 2. Cảnh Báo An Toàn: Các Lỗi Ấn Bản & Bẫy Ký Hiệu Đã Phát Hiện Khi Đọc Sâu 38/38 PDF

> [!CAUTION]
> Tuyệt đối KHÔNG chép thẳng công thức từ PDF gốc vào code mà không kiểm tra bảng đính chính dưới đây (tất cả đã được kiểm chứng giải tích và số học trong [`tools/verify_formulas.py`](./tools/verify_formulas.py)):

| Paper ID / Nguồn | Vị trí lỗi | Hiện tượng sai trong bản in gốc | Hậu quả nếu lập trình nhầm | Cách xử lý chuẩn trong KB |
| :--- | :--- | :--- | :--- | :--- |
| **`P34_Cruz2021`** | `p.6, Eq. 2` (`Y_JBP`) | In dấu **`+`** thay vì **`-`** trước `(ri + t + rm)*(1 - sin(α/2))/sin(α/2)` | Trên `S235 t=2, V=16, 90°` cho `10.485 mm` thay vì `5.515 mm` (**đâm vỡ chày–cối +4.97 mm!**) | Dùng công thức Vorkov/De Vin chuẩn dấu **`-`** trong [`kb/06`](./kb/06-air-bending-mechanics-crowning.md) |
| **`P35_YuGuan2021`** | `p.12, Eq. 15` | Công thức Buckingham-$\pi$ dùng $(\Delta\alpha_0)^{-0.1584}$ chưa chuẩn hóa biến | Trả `NaN`/số phức khi $\Delta\alpha_0 < 0$ và nổ vọt lên `1.204 mm` tại $\Delta\alpha_0 = +0.01^\circ$! | Thay bằng Jacobian giải tích $\Delta d_Y = 0.5\,(\partial d_Y/\partial\theta_{\text{half}})\,\Delta\beta_{\text{rad}}$ (khớp Table 10 tới `0.004–0.009 mm`) trong [`kb/07`](./kb/07-bump-hemming-ml-dfm.md) |
| **`P31_Vorkov2018Circ`** & **`P32_Vorkov2018Reg`** | `p.6, Eq. 30` & toàn bài | Ký hiệu `BA` mang giá trị **ÂM** ($v_{\text{DIN}} = -BD < 0$); $\theta$ là **nửa góc gập** $\theta_{\text{half}} = (\pi - \beta)/2$ | Nhầm `BA` thành lượng dương ISO sẽ cắt phôi sai hoàn toàn; nhầm $\theta$ thành góc gập toàn phần sẽ sai 2× góc | Quy đổi tường minh sang chuẩn `BA > 0`, `BD > 0`, `θ = 180° − β`, `θ_half = θ/2` tại [`kb/00`](./kb/00-notation-and-frames.md) & [`kb/06`](./kb/06-air-bending-mechanics-crowning.md) |
| **`P11_Kannan2009b`** | `p.5` | Hệ số `k = 0.17` (khi $R_i < 2t$) đo từ mặt giữa tôn xuống trục trung hòa | Dùng nhầm `K = 0.17` sẽ tính thiếu chiều dài trải phẳng | Quy đổi $K_{\text{ISO}} = 0.5 - k = 0.33$ tại [`kb/00`](./kb/00-notation-and-frames.md) & [`kb/02`](./kb/02-unfolding-flat-pattern.md) |
| **`P30_Zhang2018`** | `p.6, Eq. 4` | In dư hệ số `2` (`ts = 2*ρ*σ_s/E`) | Sai gấp đôi vùng lõi đàn hồi | Sửa thành $t_s = \rho \sigma_s / E$ tại [`kb/06`](./kb/06-air-bending-mechanics-crowning.md) |
| **`P20_Gupta1998`** | Toàn bài | Hệ trục CMU đặt `Y-gage` dọc chiều tiến/lùi cữ sau, `X-gage` dọc chiều dài dầm máy | Ngược trục `X` và `Z` của máy chấn chuẩn DIN/ISO | Ánh xạ tường minh `CMU Y-gage → Pressbrake X`, `CMU X-gage → Pressbrake Z` trong [`kb/00`](./kb/00-notation-and-frames.md) & [`kb/04`](./kb/04-bend-sequence-backgauge.md) |
| **`P22_AlvaGupta2001`** | `p.2` (`tr.34`) | OCR/font của PDF làm rơi số mũ `^2` trên `t` trong $F = 1.33 S t^2 / L$ | Tính lực chấn tuyến tính theo `t` thay vì `t²` (rất nguy hiểm với tôn dày!) | Khôi phục chính xác $t^2$ tại [`kb/05`](./kb/05-tooling-segmentation-stations.md) & [`kb/06`](./kb/06-air-bending-mechanics-crowning.md) |
| **`P02_Kannan2009a`** | `p.16, Table 3` | Font `AdvPi1` mã hóa `<` thành `'5'`; riêng dòng `Open hem` bản in gốc in nhầm `td < t` thay vì `td > t` (trái với Fig. 7a) | Sai điều kiện biên nhận diện Open/Closed Hem/Teardrop/Curl | Đã đối chiếu font & Fig. 7a để sửa đúng $t_d > t$ cho Open Hem tại [`kb/01`](./kb/01-step-brep-aag.md) |
| **`P27_Wang2005`** | Toàn file (`1` trang) | Chỉ là tóm tắt hội nghị JSME (`PLF-18, p.40`), không có phương trình đầy đủ | Không đủ công thức để triển khai trực tiếp | Ghi rõ giới hạn; bài đầy đủ 7 trang là DOI đóng `10.1016/j.manpro.2007.09.001` |
| **`repo-core` & `repo-contracts`** | `StepBendExpander.cs` (`L9, L53, L104`), `AngleCorrectionCalculator.cs` (`L127`), `StepBendFeatureDto` (`L10`) | (1) `TurnAngleBetaDeg`/`betaDeg` là góc gập $\theta$; (2) `StepBendFeatureDto.BendAngleDeg` là góc trong $\beta$; (3) `AngleErrorDeg = Target - Measured` (ngược dấu `β_meas - β_target`!) | Dễ đảo dấu góc hoặc đảo chiều bù trục `Y` khi tích hợp `CNC-U6` | Đã ghi rõ cả 3 quy ước ánh xạ C# tại [`kb/00`](./kb/00-notation-and-frames.md) và [`kb/07`](./kb/07-bump-hemming-ml-dfm.md) |

---

## 3. Danh Mục Toàn Bộ `38/38` PDF Theo 7 Chủ Đề Chính (Kèm Nhãn Chéo `secondary_topics`)

### Cụm `01_step_brep_aag/` — Đọc `.STEP`, `AAG`, Tách Vỏ & Nhận Diện Đặc Trưng (`9` PDF) → [`kb/01-step-brep-aag.md`](./kb/01-step-brep-aag.md)

| Paper ID | Năm | Tác giả & Tiêu đề (Link PDF) | Trang | DOI / Nguồn | Nhãn chéo (`secondary_topics`) | KB Files |
| :--- | :-: | :--- | :-: | :--- | :--- | :--- |
| **`P01_Joshi1988`** | 1988 | S. Joshi, T.-C. Chang — [Graph-based heuristics for recognition of machined features from a 3D solid model](./01_step_brep_aag/Graph-based%20heuristics%20for%20recognition%20of%20machined%20features%20from%20a%203D%20solid%20model.pdf) | 9 | `10.1016/0010-4485(88)90050-4` | — | `kb/01` |
| **`P02_Kannan2009a`** | 2009 | T. R. Kannan, M. S. Shunmugam — [Processing of 3D sheet metal components in STEP AP-203 format. Part I: feature recognition system](./01_step_brep_aag/Processing%20of%203D%20sheet%20metal%20components%20in%20STEP%20AP-203%20format.%20Part%20I%20feature%20recognition%20system.pdf) | 25 | `10.1080/00207540701510055` | `02_unfolding_flat_pattern` | `kb/01`, `kb/02` |
| **`P03_Gupta2013`** | 2013 | R. K. Gupta, B. Gurumoorthy — [Classification, representation, and automatic extraction of deformation features in sheet metal parts](./01_step_brep_aag/Classification,%20representation,%20and%20automatic%20extraction%20of%20deformation%20features%20in%20sheet%20metal%20parts%20%28Computer-Aided%20Design%29.pdf) | 16 | `10.1016/j.cad.2013.06.010` | `02_unfolding_flat_pattern` | `kb/01`, `kb/02` |
| **`P04_Gupta2014`** | 2014 | R. K. Gupta, B. Gurumoorthy — [Process Information Model for Sheet Metal Operations](./01_step_brep_aag/arXiv_Process_Information_Model_Sheet_Metal_Operations.pdf) | 10 | `10.48550/arXiv.1605.02514` | `04_bend_sequence_backgauge`, `05_tooling_segmentation_stations` | `kb/01`, `kb/04`, `kb/05` |
| **`P05_Slyadnev2020`** | 2020 | S. Slyadnev, A. Malyshev, A. Voevodin, V. Turlapov — [On the Role of Graph Theory Apparatus in a CAD Modeling Kernel](./01_step_brep_aag/2020_Slyadnev_Turlapov_Role_of_Graph_Theory_Apparatus_in_CAD_Kernel.pdf) | 18 | `CEUR-WS Vol-2744 paper70` | — | `kb/01` |
| **`P06_Ghaffarishahri2020`** | 2020 | S. Ghaffarishahri, L. Rivest — [Feature Recognition for Structural Aerospace Sheet Metal Parts](./01_step_brep_aag/2020_Ghaffarishahri_Rivest_Feature_Recognition_Aerospace_Sheet_Metal_Parts.pdf) | 28 | `10.14733/cadaps.2020.16-43` | `02_unfolding_flat_pattern` | `kb/01`, `kb/02` |
| **`P07_Ghaffarishahri2021`** | 2021 | S. Ghaffarishahri, L. Rivest — [Feature-Based Model Difference Identification for Aerospace Sheet Metal Parts](./01_step_brep_aag/2021_Ghaffarishahri_Rivest_Feature_Based_Model_Difference_Sheet_Metal.pdf) | 25 | `10.14733/cadaps.2021.443-467` | `07_bump_hemming_ml_dfm` | `kb/01`, `kb/07` |
| **`P08_Ghaffarishahri2022`** | 2022 | S. Ghaffarishahri, L. Rivest — [A Prototype of an Automated Feature Recognition Algorithm for Aerospace Sheet Metal Parts](./01_step_brep_aag/2022_Ghaffarishahri_Rivest_Prototype_Automated_Feature_Recognition_Sheet_Metal.pdf) | 38 | `10.14733/cadaps.2022.624-661` | `02_unfolding_flat_pattern` | `kb/01`, `kb/02` |
| **`P09_Yang2021`** | 2021 | Y. Yang, S. Hinduja, O. O. Owodunni, R. Heinemann — [Recognition of features in sheet metal parts manufactured using progressive dies](./01_step_brep_aag/Recognition%20of%20features%20in%20sheet%20metal%20parts%20manufactured%20using%20progressive%20die.pdf) | 14 | `10.1016/j.cad.2021.102991` | `02_unfolding_flat_pattern` | `kb/01`, `kb/02` |

### Cụm `02_unfolding_flat_pattern/` — Trải Phẳng, Chống Tự Chồng Lấn 2D & `BDT/K-Factor` (`4` PDF) → [`kb/02-unfolding-flat-pattern.md`](./kb/02-unfolding-flat-pattern.md)

| Paper ID | Năm | Tác giả & Tiêu đề (Link PDF) | Trang | DOI / Nguồn | Nhãn chéo (`secondary_topics`) | KB Files |
| :--- | :-: | :--- | :-: | :--- | :--- | :--- |
| **`P10_LiuTai2007`** | 2007 | W. Liu, K. Tai — [Optimal design of flat patterns for 3D folded structures by unfolding with topological validation](./02_unfolding_flat_pattern/Optimal%20design%20of%20flat%20patterns%20for%203D%20folded%20structures%20by%20unfolding%20with%20topological%20validation.pdf) | 16 | `10.1016/j.cad.2007.05.015` | `01_step_brep_aag` | `kb/02`, `kb/01` |
| **`P11_Kannan2009b`** | 2009 | T. R. Kannan, M. S. Shunmugam — [Processing of 3D sheet metal components in STEP AP-203 format. Part II: feature reasoning system](./02_unfolding_flat_pattern/Processing%20of%203D%20sheet%20metal%20components%20in%20STEP%20AP-203%20format.%20Part%20II%20feature%20reasoning%20syst.pdf) | 23 | `10.1080/00207540701510063` | `01_step_brep_aag`, `04_bend_sequence_backgauge` | `kb/02`, `kb/01`, `kb/04` |
| **`P12_LiuXiWu2013`** | 2013 | Q. Liu, J. Xi, Z. Wu — [An energy-based surface flattening method for flat pattern development of sheet metal components](./02_unfolding_flat_pattern/An%20energy-based%20surface%20flattening%20method%20for%20flat%20pattern%20development%20of%20sheet%20metal%20components.pdf) | 12 | `10.1007/s00170-013-4908-y` | — | `kb/02` |
| **`P13_Schmid2026`** | 2026 | D. Schmid, H. Hagenah — [Calculation of bend deduction in air bending](./02_unfolding_flat_pattern/2026_Schmid_Hagenah_Calculation_Bend_Deduction_Air_Bending.pdf) | 11 | `10.1007/s11740-026-01457-z` | `06_air_bending_mechanics_crowning` | `kb/02`, `kb/06` |

### Cụm `03_foil_kinematics_collision/` — Lưới Bản Lề `Foil Mesh`, Va Chạm Lai 2D/3D, `BVH` & Rút Phôi (`3` PDF) → [`kb/03-foil-kinematics-collision.md`](./kb/03-foil-kinematics-collision.md)

| Paper ID | Năm | Tác giả & Tiêu đề (Link PDF) | Trang | DOI / Nguồn | Nhãn chéo (`secondary_topics`) | KB Files |
| :--- | :-: | :--- | :-: | :--- | :--- | :--- |
| **`P14_Salem2017`** | 2017 | A. A. Salem, T. F. Abdelmaguid, A. S. Wifi, A. Elmokadem — [Automatic tool selection for V-bending with collision detection](./03_foil_kinematics_collision/2017_Salem_Automatic_Tool_Selection_V_Bending_Collision_Detection.pdf) | 6 | `10.1088/1757-899X/239/1/012002` | `05_tooling_segmentation_stations` | `kb/03`, `kb/05` |
| **`P15_Prasanth2018`** | 2018 | D. Raj Prasanth, M. S. Shunmugam — [Collision detection during planning for sheet metal bending by bounding volume hierarchy approaches](./03_foil_kinematics_collision/Collision%20detection%20during%20planning%20for%20sheet%20metal%20bending%20by%20bounding%20volume%20hierarchy%20approaches.pdf) | 15 | `10.1080/0951192X.2018.1466394` | `04_bend_sequence_backgauge` | `kb/03`, `kb/04` |
| **`P16_Slyadnev2026`** | 2026 | S. E. Slyadnev — [Bending Simulation Framework for Rapid Feasibility Checks of Sheet Metal Parts](./03_foil_kinematics_collision/2026_Slyadnev_Bending_Simulation_Framework_Sheet_Metal_Parts.pdf) | 16 | `10.14733/cadaps.2026.85-100` | `01_step_brep_aag`, `02_unfolding_flat_pattern`, `04_bend_sequence_backgauge` | `kb/03`, `kb/01`, `kb/02`, `kb/04` |

### Cụm `04_bend_sequence_backgauge/` — Trình Tự Chấn `B&B/A*`, Fuzzy, `7` Luật `PART-S`, `CPF` Cữ Sau & Dung Sai (`5` PDF) → [`kb/04-bend-sequence-backgauge.md`](./kb/04-bend-sequence-backgauge.md)

| Paper ID | Năm | Tác giả & Tiêu đề (Link PDF) | Trang | DOI / Nguồn | Nhãn chéo (`secondary_topics`) | KB Files |
| :--- | :-: | :--- | :-: | :--- | :--- | :--- |
| **`P17_DeVin1994`** | 1994 | L. J. de Vin, J. de Vries, A. H. Streppel, E. J. W. Klaassen, H. J. J. Kals — [The generation of bending sequences in a CAPP system for sheet metal components](./04_bend_sequence_backgauge/1994_DeVin_Generation_Bending_Sequences_CAPP.pdf) | 9 | `10.1016/0924-0136(94)90169-4` | `03_foil_kinematics_collision`, `05_tooling_segmentation_stations` | `kb/04`, `kb/03`, `kb/05` |
| **`P18_Ong1997`** | 1997 | S. K. Ong, L. J. de Vin, A. Y. C. Nee, H. J. J. Kals — [Fuzzy set theory applied to bend sequencing for sheet metal bending](./04_bend_sequence_backgauge/1997_Ong_DeVin_Nee_Kals_Fuzzy_Set_Bend_Sequencing.pdf) | 8 | `10.1016/S0924-0136(96)00035-0` | — | `kb/04` |
| **`P19_WangBourne1997`** | 1997 | C.-H. Wang, D. A. Bourne — [Design and Manufacturing of Sheet-Metal Parts: Using Features to Aid Process Planning and Resolve Manufacturability Problems](./04_bend_sequence_backgauge/1997_Wang_Bourne_Design_and_Manufacturing_of_Sheet_Metal_Parts.pdf) | 33 | `10.1016/S0736-5845(97)00009-4` | `01_step_brep_aag`, `05_tooling_segmentation_stations`, `07_bump_hemming_ml_dfm` | `kb/04`, `kb/01`, `kb/05`, `kb/07` |
| **`P20_Gupta1998`** | 1998 | S. K. Gupta, D. A. Bourne, K. H. Kim, S. S. Krishnan — [Automated Process Planning for Robotic Sheet Metal Bending Operations](./04_bend_sequence_backgauge/Automated%20Process%20Planning%20for%20Sheet%20Metal%20Bending%20Operations.pdf) | 23 | `10.1016/S0278-6125(98)80002-2` | `03_foil_kinematics_collision`, `05_tooling_segmentation_stations` | `kb/04`, `kb/03`, `kb/05` |
| **`P21_Duflou2005SotA`** | 2005 | J. R. Duflou, J. Vancza, R. Aerens — [Computer aided process planning for sheet metal bending: A state of the art](./04_bend_sequence_backgauge/Computer%20aided%20process%20planning%20for%20sheet%20metal%20bending%20A%20state%20of%20the%20art.pdf) | 25 | `10.1016/j.compind.2005.04.001` | `05_tooling_segmentation_stations`, `06_air_bending_mechanics_crowning` | `kb/04`, `kb/05`, `kb/06` |

### Cụm `05_tooling_segmentation_stations/` — 5 Mẫu Va Chạm, `C-Feature`, `SCP`, Ghép Đoạn Dao & Đa Trạm `z_i` (`4` PDF) → [`kb/05-tooling-segmentation-stations.md`](./kb/05-tooling-segmentation-stations.md)

| Paper ID | Năm | Tác giả & Tiêu đề (Link PDF) | Trang | DOI / Nguồn | Nhãn chéo (`secondary_topics`) | KB Files |
| :--- | :-: | :--- | :-: | :--- | :--- | :--- |
| **`P22_AlvaGupta2001`** | 2001 | U. Alva, S. K. Gupta — [Automated design of sheet metal punches for bending multiple parts in a single setup](./05_tooling_segmentation_stations/Automated%20design%20of%20sheet%20metal%20punches%20for%20bending%20multiple%20parts%20in%20a%20single%20setup.pdf) | 15 | `10.1016/S0736-5845(00)00035-1` | `03_foil_kinematics_collision` | `kb/05`, `kb/03` |
| **`P23_Duflou2005CIRP`** | 2005 | J. R. Duflou, T. H. M. Nguyen, J.-P. Kruth, D. Cattrysse — [Automated Tool Selection for Computer-Aided Process Planning in Sheet Metal Bending](./05_tooling_segmentation_stations/2005_Duflou_Nguyen_Kruth_Cattrysse_Automated_Tool_Selection_CAPP_CIRP.pdf) | 4 | `10.1016/S0007-8506(07)60142-5` | `04_bend_sequence_backgauge` | `kb/05`, `kb/04` |
| **`P24_Nguyen2005`** | 2005 | T. H. M. Nguyen, J. R. Duflou, J.-P. Kruth — [A Framework for Automatic Tool Selection in Integrated CAPP for Sheet Metal Bending](./05_tooling_segmentation_stations/2005_Nguyen_Duflou_Kruth_Framework_Automatic_Tool_Selection_CAPP.pdf) | 9 | `10.4028/www.scientific.net/AMR.6-8.287` | `03_foil_kinematics_collision`, `04_bend_sequence_backgauge` | `kb/05`, `kb/03`, `kb/04` |
| **`P25_Verlinden2007`** | 2007 | B. Verlinden, D. Cattrysse, H. Crauwels, J. R. Duflou, D. Van Oudheusden — [Sequencing and scheduling in the sheet metal shop](./05_tooling_segmentation_stations/2007_Verlinden_Cattrysse_Duflou_Sequencing_Scheduling_Sheet_Metal.pdf) | 38 | `10.5772/5231` | `04_bend_sequence_backgauge` | `kb/05`, `kb/04` |

### Cụm `06_air_bending_mechanics_crowning/` — Cơ Học Air Bending, Trục `Y`, Lực Chấn, `Springback` & `Crowning` (`7` PDF) → [`kb/06-air-bending-mechanics-crowning.md`](./kb/06-air-bending-mechanics-crowning.md)

| Paper ID | Năm | Tác giả & Tiêu đề (Link PDF) | Trang | DOI / Nguồn | Nhãn chéo (`secondary_topics`) | KB Files |
| :--- | :-: | :--- | :-: | :--- | :--- | :--- |
| **`P26_DeVin1996`** | 1996 | L. J. de Vin, A. H. Streppel, U. P. Singh, H. J. J. Kals — [A process model for air bending](./06_air_bending_mechanics_crowning/1996_DeVin_Streppel_Singh_Kals_Process_Model_Air_Bending.pdf) | 7 | `10.1016/0924-0136(95)02043-8` | `07_bump_hemming_ml_dfm` | `kb/06`, `kb/07` |
| **`P27_Wang2005`** | 2005 | J. Wang, S. Verma, R. Alexander — [Springback Control of Sheet Metal Air Bending Process (JSME Abstract PLF-18)](./06_air_bending_mechanics_crowning/2005_Wang_Verma_Alexander_Springback_Control_Air_Bending_JSME.pdf) | 1 | `10.1299/jsmeintmp.2005.40_5` | `07_bump_hemming_ml_dfm` | `kb/06`, `kb/07` |
| **`P28_Alhammadi2018`** | 2018 | A. Alhammadi, H. Rafique, M. Alkaabi, J. Abu Qudeiri — [Experimental investigation of springback in air bending process](./06_air_bending_mechanics_crowning/2018_Alhammadi_Experimental_Springback_Air_Bending.pdf) | 10 | `10.1088/1757-899X/323/1/012021` | — | `kb/06` |
| **`P29_Domitner2018`** | 2018 | J. Domitner, R. Eckhard, D. Schweinzer, H. Leumuller, B. Heller, C. Sommitsch — [Modeling of contact zones in air bending of sheet metals](./06_air_bending_mechanics_crowning/2018_Domitner_Modeling_Contact_Zones_Air_Bending.pdf) | 7 | `10.1088/1742-6596/1063/1/012141` | — | `kb/06` |
| **`P30_Zhang2018`** | 2018 | M. Zhang, X. Tian, W. Li, X. Shi — [An Equivalent Calculation Method for Press-Braking Bending Analysis of Integral Panels](./06_air_bending_mechanics_crowning/2018_Zhang_Tian_Equivalent_Calculation_Press_Braking_Integral_Panels.pdf) | 18 | `10.3390/met8050364` | `07_bump_hemming_ml_dfm` | `kb/06`, `kb/07` |
| **`P31_Vorkov2018Circ`** | 2018 | V. Vorkov, R. Aerens, D. Vandepitte, J. R. Duflou — [Analytical Prediction of Large Radius Bending by Circular Approximation](./06_air_bending_mechanics_crowning/Analytical%20Prediction%20of%20Large%20Radius%20Bending%20by%20Circular%20Approximation.pdf) | 12 | `10.1115/1.4041496` | `02_unfolding_flat_pattern`, `07_bump_hemming_ml_dfm` | `kb/06`, `kb/02`, `kb/07` |
| **`P32_Vorkov2018Reg`** | 2018 | V. Vorkov, R. Aerens, D. Vandepitte, J. R. Duflou — [Two regression approaches for prediction of large radius air bending](./06_air_bending_mechanics_crowning/Two%20regression%20approaches%20for%20prediction%20of%20large%20radius%20air%20bending.pdf) | 12 | `10.1007/s12289-018-1422-7` | `07_bump_hemming_ml_dfm` | `kb/06`, `kb/07` |

### Cụm `07_bump_hemming_ml_dfm/` — `Bump/Step Bending`, `2-Stage Hemming`, Bù 1 Nhát Thử & `DFM / Effort Estimation` (`6` PDF) → [`kb/07-bump-hemming-ml-dfm.md`](./kb/07-bump-hemming-ml-dfm.md)

| Paper ID | Năm | Tác giả & Tiêu đề (Link PDF) | Trang | DOI / Nguồn | Nhãn chéo (`secondary_topics`) | KB Files |
| :--- | :-: | :--- | :-: | :--- | :--- | :--- |
| **`P33_Swillo2013`** | 2013 | S. Swillo — [Experimental apparatus for sheet metal hemming analysis](./07_bump_hemming_ml_dfm/2013_Swillo_Experimental_Apparatus_Sheet_Metal_Hemming.pdf) | 7 | `10.7494/cmms.2013.2.0449` | `06_air_bending_mechanics_crowning` | `kb/07`, `kb/06` |
| **`P34_Cruz2021`** | 2021 | D. J. Cruz, M. R. Barbosa, A. D. Santos, S. S. Miranda, R. L. Amaral — [Application of Machine Learning to Bending Processes and Material Identification](./07_bump_hemming_ml_dfm/2021_Cruz_Barbosa_Santos_Miranda_ML_Bending_Material_Identification.pdf) | 24 | `10.3390/met11091418` | `06_air_bending_mechanics_crowning` | `kb/07`, `kb/06` |
| **`P35_YuGuan2021`** | 2021 | Y. Yu, Z. Guan, M. Ren, J. Song, P. Ma, H. Jia — [A Versatile Punch Stroke Correction Model for Trial V-Bending of Sheet Metals Based on Data-Driven Method](./07_bump_hemming_ml_dfm/2021_Yu_Guan_Punch_Stroke_Correction_Model_V_Bending.pdf) | 16 | `10.3390/ma14174790` | `06_air_bending_mechanics_crowning` | `kb/07`, `kb/06` |
| **`P36_Molitor2023`** | 2023 | D. A. Molitor, V. Arne, C. Kubik, G. Noemark, P. Groche — [Inline closed-loop control of bending angles with machine learning supported springback compensation](./07_bump_hemming_ml_dfm/2023_Molitor_Inline_ClosedLoop_Bending_Angle_Springback_Compensation.pdf) | 16 | `10.1007/s12289-023-01802-y` | `06_air_bending_mechanics_crowning` | `kb/07`, `kb/06` |
| **`P37_BenDFM2025`** | 2026 | M. Ballegeer, D. F. Benoit — [BenDFM: A taxonomy and synthetic CAD dataset for manufacturability assessment in sheet metal bending](./07_bump_hemming_ml_dfm/2025_BenDFM_Taxonomy_and_Synthetic_CAD_Dataset_Sheet_Metal_Bending.pdf) | 25 | `10.48550/arXiv.2603.13102` | `01_step_brep_aag`, `02_unfolding_flat_pattern` | `kb/07`, `kb/01`, `kb/02` |
| **`P38_Ballegeer2026`** | 2026 | M. Ballegeer, T. Van Camp, W. Jaspers, A. Bayar, A. N. Soe, M. Roelfs, D. F. Benoit, B. Decraemer, J. R. Duflou — [CAD-feature enhanced machine learning for manufacturing effort estimation on sheet metal bending parts](./07_bump_hemming_ml_dfm/2026_Ballegeer_CAD_Feature_Enhanced_ML_Sheet_Metal_Bending_Effort_Estimation.pdf) | 6 | `10.48550/arXiv.2605.12266` | `04_bend_sequence_backgauge` | `kb/07`, `kb/04` |

---

## 4. Tài Liệu Bổ Trợ & Lệnh Kiểm Chứng Tự Động

- **Tài liệu tổng quan trong thư mục:**
  - [`README.md`](./README.md) — Cổng vào nhanh của thư mục kho tài liệu.
  - [`RESEARCH-PRESSBRAKE-6-GAPS.md`](./RESEARCH-PRESSBRAKE-6-GAPS.md) — Báo cáo khảo sát 6 mảng khuyết Pressbrake + danh mục 18 DOI bản quyền đóng tham khảo thêm.
  - [`research-step-sheet-metal-unfolding.md`](./research-step-sheet-metal-unfolding.md) — Bản khảo sát kiến trúc nền tảng ban đầu (tách STEP Assembly & trải phẳng 2D).
  - [`MIGRATION_MAP.json`](./MIGRATION_MAP.json) — Bản đồ di chuyển đầy đủ 38 PDF kèm `sha256`, `page_count`, `size_bytes`.
  - [`INDEX.json`](./INDEX.json) — Chỉ mục chuẩn JSON có `task_routing`, `kb_files`, `secondary_topics`, `key_algorithms`.
- **Chạy kiểm chứng toàn vẹn kho tri thức & công thức lõi:**
  ```powershell
  $PY = "C:\Users\Kamira Industries\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
  & $PY "docs/step-sheet-metal-papers/tools/verify_kb.py"
  & $PY "docs/step-sheet-metal-papers/tools/verify_formulas.py"
  & $PY "scripts/lock_rules.py" --verify
  ```
