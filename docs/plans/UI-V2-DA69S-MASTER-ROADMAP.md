# Master Roadmap — Nâng cấp Giao diện Thế hệ 2: Delem `DA-69S` Full HD (`1920×1080`) Responsive & 3D Simulation (`UI-V2`)

- **Mã chiến dịch:** `CAMPAIGN_UI_V2_DA69S_1080P_RESPONSIVE`
- **Ngày khởi tạo:** `2026-12-06`
- **Trạng thái hiện tại:** `G0 APPROVED` · `G1 COMPLETED & FROZEN (11/11 Baselines B01)` · **`G2 → G3 → G4 COMPLETED & VERIFIED (100% LEVEL-0 · v0.3.0-da69s-1080p-responsive)`**
- **Bản bàn giao Handoff cho `/boost`:** [G1-FREEZE-HANDOFF-FOR-BOOST.md](ui-v2-da69s/G1-FREEZE-HANDOFF-FOR-BOOST.md)
- **Theo dõi trạng thái máy đọc (Single Source of Progress):** [ui-v2-da69s-milestones.json](../roadmap/ui-v2-da69s-milestones.json)
- **Tài liệu nguồn quy chiếu (`docs/references/manuals/`):** [DELEM_SOURCE_INDEX.json](../references/manuals/DELEM_SOURCE_INDEX.json)
  - `D02` — [delem-da69t-v34.pdf](../references/manuals/delem-da69t-v34.pdf) (`8076-9119A`, Manual `V0317`, `Operation of Version 3.4`, 296 trang — nguồn chuẩn 100% luồng nghiệp vụ, thông số & quy trình 3D)
  - `D03` — [delem-da69s-datasheet.pdf](../references/manuals/delem-da69s-datasheet.pdf) (`8097-910A` — nguồn chuẩn cấu hình & giao diện phẳng `24" 1920×1080` `16:9` `DA•60S`)
  - `D04` — [delem-profile-s-datasheet.pdf](../references/manuals/delem-profile-s-datasheet.pdf) (`8600-910` — ảnh chụp màn hình gốc `16:9` của hệ `DA-60S / Profile-S3D`)
  - `D01` — [delem-da66t-v33.pdf](../references/manuals/delem-da66t-v33.pdf) (`8075-9102A`, `V0716`, 268 trang — đối chiếu chéo 2D)
  - Peer Benchmark (`UPGRADE`): Phân tích frame-by-frame **SyntecBend 3D** (`STEP` import trực tiếp, unfold phôi 3D, lưới hoán đổi/lật bước chấn, chế độ camera *Tooling Focus*).

---

## 1. Nguyên tắc Quản trị & Ranh giới Bất biến (Governance Invariants)

1. **Bảo toàn 100% Thế hệ 1 (`CybTouch v1` — `C46`) & 13 File Niêm phong V4:**
   - Tuyệt đối không sửa đổi dù chỉ 1 byte trong `docs/APPROVALS.md`, `docs/approved/` (`29/29` baselines, `5.675` file) hay bất kỳ file nào thuộc danh sách `PROTECTED` của `scripts/lock_rules.py`.
   - Toàn bộ không gian thiết kế, phê duyệt và đóng băng baseline của Thế hệ 2 được đặt cô lập tại **`docs/ui-v2-da69s/`** (`docs/ui-v2-da69s/docs/APPROVALS.md`, `docs/ui-v2-da69s/docs/drafts/`, `docs/ui-v2-da69s/docs/approved/`), tương thích trực tiếp 100% với bộ công cụ chuẩn `inspire` / `inspire-implement` (`--project-root docs/ui-v2-da69s`).
2. **An toàn Công nghiệp & Phần cứng:**
   - Giữ cứng `hardware_authorized = false` trên mọi kho mã và cấu hình. Mọi thử nghiệm chạy qua `--transport=virtual-plc` hoặc `--transport=fake` cùng Sidecar 3D nội bộ (`127.0.0.1:8000`).
3. **Kỷ luật Modularity & Sạch Mã nguồn:**
   - Mọi file mã nguồn mới/cập nhật trong `repo-hmi`, `repo-core`, `repo-contracts`, `repo-hardware` bắt buộc tuân thủ **`<= 280` dòng/file** (`max_avg_chars_per_line <= 115`, `max_single_line_chars <= 180`), `0` God-ViewModel, `0` xóa file khi chưa được chủ dự án phê duyệt tường minh.
4. **Kỷ luật 3-Skill Khép kín (`inspire` $\rightarrow$ `inspire-implement` $\rightarrow$ `inspire-debug`):**
   - Không viết code giao diện `UI-V2` trong `repo-hmi` trước khi màn hình tương ứng được duyệt trực quan và đóng băng SHA-256 ở chặng `G1`.
   - Không tuyên bố hoàn thành nếu chưa có ảnh chụp nghiệm thu thực tế trên tiến trình chạy thật ở đủ **5 độ phân giải mục tiêu** và **2 ngôn ngữ (`VI` / `EN`)**.

---

## 2. Ma trận 5 Độ phân giải Mục tiêu (Responsive Target Matrix)

Thay vì dùng `Viewbox` phóng/thu bitmap gây nhòe phông chữ và lệch tọa độ chuột OpenGL 3D, `UI-V2` sử dụng **Adaptive Layout Grid + Responsive Design Tokens** theo 2 tầng bố cục thực tế của chính hãng Delem (`DA-69S` màn rộng `16:9` và `DA-69T` màn thu gọn `5:4`/`16:10`):

| Mã Tier | Độ phân giải kiểm chuẩn | Tỉ lệ | Chế độ bố cục (Layout Archetype) | Quy tắc thích ứng chính |
|---|---|---|---|---|
| **`TIER-XL`** *(Chuẩn gốc)* | **`1920×1080` (Full HD)** | `16:9` | **`DA-69S` 3-Zone Widescreen** | Cột tab phụ trái (`220px`) + Vùng thông số/bảng trung tâm (`1160px`) + Cột phải neo cố định **3D Live Sim (trên) + Bản đồ trạm dao 2D (dưới)** (`540px`); nút cảm ứng `>= 48×48 px`. |
| **`TIER-L1`** | **`1600×900` (HD+)** | `16:9` | **`DA-69S` 3-Zone Scaled** | Giữ nguyên bố cục 3 cột ngang của `DA-69S`; thu gọn tỷ lệ token khoảng cách/cột (`184px | flex | 440px`), nút cảm ứng `>= 44×44 px`. |
| **`TIER-L2`** | **`1366×768` (WXGA)** | `16:9` | **`DA-69S` 3-Zone Dense** | Bố cục 3 cột gọn (`160px | flex | 380px`), thanh header/chevron nén chiều cao hợp lý để giữ trọn bảng thông số không tràn dọc; nút cảm ứng `>= 44×44 px`. |
| **`TIER-M1`** | **`1280×800` (WXGA Panel)** | `16:10` | **`DA-69T` Compact Split-Stack** | Tự động chuyển sang bố cục `DA-69T`: khung **3D Sim + Bản đồ dao 2D** xếp lên dải ngang phía trên bảng thông số; cột tab phụ thu gọn thành `icon + nhãn ngắn` (`76px`); tương thích ngược 100% panel Phase 1. |
| **`TIER-M2`** | **`1280×1024` (SXGA Classic)** | `5:4` | **`DA-69T` Native Tall-Stack** | Bố cục chuẩn gốc `17"` của `DA-69T V3.4`: dải đồ họa 3D/2D phía trên cao rộng + bảng thông số nhiều dòng phía dưới + thanh 10 chế độ dưới đáy. |

---

## 3. Lộ trình Tổng thể 5 Chặng (`G0` $\rightarrow$ `G4`)

```mermaid
flowchart LR
    G0["G0: Kiến trúc, Parity Matrix & Responsive Spec"] --> G1["G1: HTML Mockups 5-Res & Đóng băng Baseline V2"]
    G1 --> G2["G2: Sửa lỗi 3D & Mở rộng STEP/Unfold/Collision API"]
    G1 --> G3A["G3-U1..U2: Vỏ Responsive Shell & Chế độ Sản xuất"]
    G2 --> G3B["G3-U3..U5: Chế độ 3D CAD/CAM, Tooling & Hệ thống"]
    G3A --> G3B
    G3B --> G4["G4: Inspire-Debug Đa độ phân giải & Đóng gói Release"]
```

### Chặng `G0` — Kiến trúc Quy chiếu, Zero-Omission Parity Matrix & Đặc tả Responsive (`inspire` Bước 1–2)
- **`G0-U1`:** Thiết lập Master Roadmap, bộ theo dõi `ui-v2-da69s-milestones.json`, ánh xạ đầy đủ `29` baselines cũ (`PB01..PB12` + `Service`) sang **10 chế độ chuẩn Delem (`DM01..DM10`)**, phân loại 100% tính năng theo **`ADOPT / UPGRADE / ADAPT_INTENTIONAL / DEFER`**, chốt thông số **Responsive Tokens & Breakpoints** và khởi tạo sổ đối soát 6 trục `DISCREPANCY_LEDGER_UI_V2.md`.
- **Cổng khóa `Gate G0`:** Chủ dự án duyệt kiến trúc `G0` trước khi dựng mockup HTML ở `G1`.

### Chặng `G1` — Dựng Prototype HTML/SVG Đa độ phân giải & Đóng băng Baseline V2 (`inspire` Bước 3–6)
Mọi trang mockup trong `docs/ui-v2-da69s/docs/drafts/v2.0/` đều tích hợp **thanh công cụ kiểm thử trực tiếp 5 độ phân giải (`1920×1080`, `1600×900`, `1366×768`, `1280×800`, `1280×1024`) + chuyển đổi song ngữ `VI / EN`** để chủ dự án xem trước chính xác hành vi co giãn:
- **`G1-W1` (Đợt duyệt 1 — Global Shell & Vận hành Sản xuất):**
  - `DM-SHELL` (Top Header, Product Strip, Chevron Bend Bar, Adaptive Sub-Nav, 10-Mode Bottom Bar, Numeric Keypad & Popups)
  - `DM06-AUTO` (*Automatic Mode* — 3-Zone Widescreen + Compact Stack, 7 sub-views)
  - `DM05-PROGRAM` (*Product Programming* — thông số bước chấn, trục phụ, bù góc, ghi chú)
  - `DM07-MANUAL` (*Manual Mode* — di chuyển trục, teach-in, live I/O & handwheel)
- **`G1-W2` (Đợt duyệt 2 — Thư viện Phôi, Thiết kế 2D/3D, Chày Cối & Mô phỏng Chuỗi Chấn):**
  - `DM01-PRODUCTS` (*Product Library* — lưới thumbnail 2D/3D, tìm kiếm/lọc, nhập `.DXF` & **`UP-01` nhập `.STEP` trực tiếp**)
  - `DM02-DRAWING` (*2D / 3D / 3D Unfolded Drawing* — vẽ biên dạng cảm ứng, thêm mặt bích 3D, xem phôi trải phẳng)
  - `DM03-TOOL-SETUP` (*Tool Configuration* — lắp nhiều trạm dao trên băng máy, phân đoạn segment `4.4–4.5`, thư viện chày/cối/adapter)
  - `DM04-BEND-SEQ` (*3D Bend Sequence & Simulation* — tính tự động, kiểm va chạm, **`UP-02` lưới `Bend sequence overview` đảo/lật bước trực quan**, **`UP-03` camera *Tooling Focus* tô nổi đường chấn**)
- **`G1-W3` (Đợt duyệt 3 — Cài đặt, Cấu hình Máy 3D/SMC606 & Chẩn đoán):**
  - `DM08-SETTINGS` (*User/Program/Calculation Settings*, đơn vị, ngôn ngữ, vật liệu `Materials`, sao lưu/khôi phục chương trình & dao)
  - `DM09-MACHINE` (*Machine Geometry 3D, Backgauge Finger 3D Library, SMC606 16-Slot Axis/IO Diagnostics, Backup/Restore, Service Logs, Statistics*)
  - `DM10-HELP` (*Context-Sensitive Integrated Help, Alarm/Message Center & System Information*)
- **Cổng khóa `Gate G1`:** Sau mỗi đợt được duyệt, chạy `freeze_baseline.py` đóng băng SHA-256 vào `docs/ui-v2-da69s/docs/approved/<DM-ID>/B01/` và kiểm định bằng `verify_approvals.py` + `extract_inspire_spec.py`.

### Chặng `G2` — Khắc phục Lỗi 3D Hiện hữu & Nâng cấp Lõi Backend / Sidecar 3D (`repo-contracts` + `repo-core` + `sidecar`)
- **`G2-U1` (Sửa 2 lỗi Runtime 3D thực tế & Đồng bộ HUD):**
  - Sửa lỗi HUD góc trái dưới giữ nguyên `None | H0 | Bend 1 (0 done)` sau khi hoàn tất chu kỳ `PLAY` one-shot.
  - Sửa lỗi bộ đếm `VRAM` tụt từ `2.9 / 128 MB` xuống `0.2 / 128 MB` sau gói cập nhật lưới động `E22`.
- **`G2-U2` (Pipeline `.STEP` Import & Sheet-Metal Unfolding — phục vụ `UP-01`):**
  - Tích hợp bộ đọc `.STEP`/`.STP` trong Sidecar Python (OpenCascade/trimesh pipeline cô lập), trích xuất các mặt phẳng tấm + bán kính trong + góc chấn $\rightarrow$ sinh biên dạng trải phẳng 2D/3D + danh sách đường chấn chuyển về `Pressbrake.Core`.
- **`G2-U3` (API Mô phỏng Đa trạm Dao, Va chạm 3D & Lưới Thumbnail Chuỗi Chấn — phục vụ `UP-02`, `UP-03`):**
  - Mở rộng hợp đồng IPC/DTO cho phân đoạn trạm dao (`ToolStationSegment`), cảnh báo va chạm phôi–khung–chày–cử sau theo từng bước chấn, chế độ camera *Tooling Focus* (tô nổi đường chấn đang chọn `#FF6D00` / đã chấn `#00BFA5`), và chụp nhanh thumbnail từng bước cho hộp thoại `Show bendseq.`.
- **Cổng khóa `Gate G2`:** Pass 100% pytest/xUnit liên quan và toàn bộ bài kiểm tra Golden Quantitative Benchmarks (`GB-*`).

### Chặng `G3` — Triển khai Giao diện Avalonia 11 Responsive (`inspire-implement` Swarm Closed-Loop)
Tất cả các Unit trong `repo-hmi` tuân thủ quy trình khép kín: `extract_inspire_spec.py` $\rightarrow$ `brand-implementer` (`<= 280` dòng/file) $\rightarrow$ `brand-spec-reviewer` $\rightarrow$ `brand-code-reviewer`:
- **`G3-U1` (`Shell & Responsive Design System`):** Bộ token màu/chữ `DA-69S`, `ResponsiveViewportService` (phát hiện breakpoint `TIER-XL / L1 / L2 / M1 / M2`), `DelemShellView` 10-mode, `ChevronBendStrip`, bàn phím số công nghiệp nổi không che vùng 3D, song ngữ `VI/EN`, công tắc chọn theme `UI-V2 (DA-69S)` mặc định kèm khả năng giữ test tương thích gói cũ nếu cần.
- **`G3-U2` (`Production Modes`: `DM06-AUTO`, `DM05-PROGRAM`, `DM07-MANUAL`):** Khung 3 cột Widescreen `1920×1080` tự gập sang Compact Stack ở `1280×800`/`1280×1024`, nhúng trực tiếp OpenGL 3D Twin + Sơ đồ trạm dao 2D đồng bộ thời gian thực với thông số đang gõ.
- **`G3-U3` (`Products & 2D/3D Drawing`: `DM01-PRODUCTS`, `DM02-DRAWING`):** Thư viện sản phẩm có hình thu nhỏ 2D/3D, hộp thoại nhập `.DXF`/`.STEP` (`UP-01`), trình vẽ cảm ứng 2D/3D/Unfolded.
- **`G3-U4` (`Tool Setup & 3D Bend Sequence`: `DM03-TOOL-SETUP`, `DM04-BEND-SEQ`):** Bàn gá lắp đa trạm dao kéo-thả/chọn đoạn, mô phỏng chuỗi chấn 3D trực quan, lưới `Bend sequence overview` cho phép `swap bends` / `move bend` / lật mặt phôi (`UP-02`) và camera *Tooling Focus* (`UP-03`).
- **`G3-U5` (`Settings, Machine & Help`: `DM08-SETTINGS`, `DM09-MACHINE`, `DM10-HELP`):** Toàn bộ cài đặt hệ thống, thư viện vật liệu `Materials`, cấu hình khung máy 3D & cử sau 3D, giám sát 16-slot SMC606, sao lưu/khôi phục, nhật ký dịch vụ & trợ giúp ngữ cảnh.
- **Cổng khóa `Gate G3`:** `dotnet build` `0 warning / 0 error`, `audit_modularity.py` `PASS` (`0` file `> 280` dòng), toàn bộ xUnit tests `PASS`, `gate_local.ps1 -Strict` `PASS`.

### Chặng `G4` — Nghiệm thu Độc lập Đa độ phân giải & Đóng gói Phát hành (`inspire-debug` + `windows-desktop-use`)
- **`G4-U1` (Cold Independent Visual & Behavioral Audit trên 5 Độ phân giải):**
  - Chạy thật bộ 3 tiến trình (`Sidecar 3D + Virtual-PLC Core + Avalonia HMI`).
  - Dùng `brand-windows-desktop` chụp và thao tác thực tế từng màn hình `DM01..DM10` ở cả **5 độ phân giải** (`1920×1080`, `1600×900`, `1366×768`, `1280×800`, `1280×1024`) × **2 ngôn ngữ (`VI`, `EN`)**.
  - Điền đầy đủ bằng chứng vào `DISCREPANCY_LEDGER_UI_V2.md`; xử lý triệt để mọi lệch lạc về `LEVEL-0` (`0` chữ bị cắt, `0` tràn khung, `0` icon trùng lặp, `0` sai lệch công thức/đơn vị).
- **`G4-U2` (Đóng gói Self-Contained Bundles & Chốt Chiến dịch):**
  - Xuất gói tự chứa `win-x64` và `linux-x64`, kiểm định Zero-Leak (`0` `.pdb`, `0` rò rỉ đường dẫn máy dev), chạy kiểm tra ổn định bộ nhớ/VRAM và bàn giao bản phát hành **`v0.3.0-da69s-1080p-responsive`**.

---

## 4. Quy tắc Cập nhật Tiến độ (Checkpoint Discipline)

Sau khi hoàn tất mỗi Unit (`G*-U*` hoặc `G1-W*`), agent thực thi **bắt buộc** cập nhật đồng thời:
1. Trạng thái, commit SHA và đường dẫn bằng chứng trong [ui-v2-da69s-milestones.json](../roadmap/ui-v2-da69s-milestones.json).
2. Sổ đối soát 6 trục [DISCREPANCY_LEDGER_UI_V2.md](ui-v2-da69s/DISCREPANCY_LEDGER_UI_V2.md) (từ chặng `G1` đóng băng trở đi).
3. Chạy kiểm chứng chỉ-đọc `lock_rules.py --verify` (`13/13 PASS`) và `verify_approvals.py` (`29/29 PASS` cho V1 + `PASS` cho V2) trước khi báo cáo hoàn thành bước.
