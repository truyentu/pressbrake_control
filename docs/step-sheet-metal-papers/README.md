# Kho Tri Thức Kỹ Thuật Pressbrake CAD/CAM/CNC (`38/38` PDFs + `kb/00..07`)

**Thư mục lưu trữ:** `docs/step-sheet-metal-papers/`  
**Chỉ mục chủ & bảng định tuyến tác vụ (`STEP-3D-U1..U4`, `CAM-U5`, `CNC-U6`):** [`MASTER_INDEX.md`](./MASTER_INDEX.md) · [`INDEX.json`](./INDEX.json)  
**Bản đồ di chuyển & checksum SHA-256 (`38/38` PDF):** [`MIGRATION_MAP.json`](./MIGRATION_MAP.json)  
**Tài liệu khảo sát nền tảng:** [`RESEARCH-PRESSBRAKE-6-GAPS.md`](./RESEARCH-PRESSBRAKE-6-GAPS.md) · [`research-step-sheet-metal-unfolding.md`](./research-step-sheet-metal-unfolding.md)  
**Trạng thái kho tài liệu:** **`38/38` file PDF hợp lệ** (0 file mất, 0 file trùng, đã đọc sâu toàn văn và chuẩn hóa thành 8 đặc tả kỹ thuật sẵn sàng lập trình).

---

## 1. Cấu Trúc Thư Mục & Đặc Tả Kỹ Thuật Sẵn Sàng Code (`kb/00..07`)

Toàn bộ `38` file PDF đã được phân cụm vào `7` thư mục chủ đề (mọi bài đa chủ đề được gắn nhãn chéo `secondary_topics` trong [`INDEX.json`](./INDEX.json) và [`MASTER_INDEX.md`](./MASTER_INDEX.md)):

| Cụm chủ đề | Thư mục PDF | Số PDF | Đặc tả kỹ thuật (`kb/`) | Task Code định tuyến |
| :--- | :--- | :-: | :--- | :--- |
| **Quy ước chung** | *(Áp dụng toàn bộ 38 PDF)* | 38 | [`kb/00-notation-and-frames.md`](./kb/00-notation-and-frames.md) | Tất cả (`STEP-3D-U1..U4`, `CAM-U5`, `CNC-U6`) |
| **01. STEP / B-Rep / AAG** | `01_step_brep_aag/` | 9 | [`kb/01-step-brep-aag.md`](./kb/01-step-brep-aag.md) | `STEP-3D-U1` |
| **02. Unfolding & Flat Pattern** | `02_unfolding_flat_pattern/` | 4 | [`kb/02-unfolding-flat-pattern.md`](./kb/02-unfolding-flat-pattern.md) | `STEP-3D-U2` |
| **03. Foil Kinematics & Collision** | `03_foil_kinematics_collision/` | 3 | [`kb/03-foil-kinematics-collision.md`](./kb/03-foil-kinematics-collision.md) | `STEP-3D-U3`, `STEP-3D-U4` |
| **04. Bend Sequence & Backgauge** | `04_bend_sequence_backgauge/` | 5 | [`kb/04-bend-sequence-backgauge.md`](./kb/04-bend-sequence-backgauge.md) | `STEP-3D-U4`, `CAM-U5` |
| **05. Tooling, Segmentation & Stations** | `05_tooling_segmentation_stations/` | 4 | [`kb/05-tooling-segmentation-stations.md`](./kb/05-tooling-segmentation-stations.md) | `CAM-U5` |
| **06. Air Bending Mechanics & Crowning** | `06_air_bending_mechanics_crowning/` | 7 | [`kb/06-air-bending-mechanics-crowning.md`](./kb/06-air-bending-mechanics-crowning.md) | `CNC-U6` |
| **07. Bump, Hemming, ML & DFM** | `07_bump_hemming_ml_dfm/` | 6 | [`kb/07-bump-hemming-ml-dfm.md`](./kb/07-bump-hemming-ml-dfm.md) | `CNC-U6` |

> **Lưu ý cho kỹ sư / coding agent:** Bắt đầu từ [`MASTER_INDEX.md`](./MASTER_INDEX.md) để tra đúng `1–2` file `kb/*.md` cần đọc cho mỗi gói công việc và xem **Bảng Cảnh Báo Lỗi Ấn Bản** (`P34_Cruz2021 Eq. 2`, `P35_YuGuan2021 Eq. 15`, `P31_Vorkov2018Circ BA < 0`, `P11_Kannan2009b k = 0.5 - K`, v.v.).

---

## 2. Bộ Công Cụ Kiểm Chứng Độc Lập (`tools/`)

- [`tools/verify_kb.py`](./tools/verify_kb.py): Kiểm tra đủ `38/38` PDF hợp lệ qua `PyMuPDF`, khớp `SHA-256` với [`MIGRATION_MAP.json`](./MIGRATION_MAP.json) & [`INDEX.json`](./INDEX.json), xác nhận `0` file trùng, `0` liên kết hỏng trong toàn bộ `.md`/`.json`, và đủ `6` mục bắt buộc trong `kb/01..07`.
- [`tools/verify_formulas.py`](./tools/verify_formulas.py): Kiểm chứng thứ nguyên và tính số độc lập cho các công thức lõi trên bài toán chuẩn (`S235 t=2 mm, V=16 mm, 90°, b=1000 mm`: `BA/BD`, `d_Y`, `F_b`, `Δβ`, `Crowning`, `Bump N/pitch`, `Tolerance Conversion`, `Verlinden Multi-Station z_i`, và đối chứng lỗi `P34/P35`).

---

## 3. Ghi Chú Về Tài Liệu Bổ Trợ Mã Nguồn (Không Cần PDF)

- **AAGNet (`10.1016/j.rcim.2023.102661`):** Bài báo gốc thiên về nhận diện đặc trưng phay CNC cắt gọt (`machining pockets/slots`), không trực tiếp giải bài toán trải phẳng kim loại tấm. Cách trích xuất đồ thị hình học `gAAG` từ STEP có mã nguồn mở tại `https://github.com/whjdark/AAGNet`, kết hợp với 2 bài ML/DFM kim loại tấm đã có trong cụm `07_bump_hemming_ml_dfm/` (`P37_BenDFM2025` và `P38_Ballegeer2026`).
- **4 dự án mã nguồn mở tham chiếu (`LGPL-2.1` / `BSD-3`):** Danh sách gốc được lưu tại [`4 github project.txt`](./4%20github%20project.txt); mọi thành phần `LGPL-2.1` (`OCCT`, `pythonocc`, `FreeCAD_SheetMetal`) bắt buộc cô lập trong Python Sidecar (`127.0.0.1:8000`), tách biệt hoàn toàn với `.NET 10` (`repo-core`/`repo-hmi`).
