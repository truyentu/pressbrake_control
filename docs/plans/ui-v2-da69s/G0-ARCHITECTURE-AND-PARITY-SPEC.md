# Đặc tả Kiến trúc Chặng `G0` — Delem `DA-69S` (`1920×1080` Responsive) & Bảng Quy chiếu Zero-Omission

- **Thuộc Master Roadmap:** [UI-V2-DA69S-MASTER-ROADMAP.md](../UI-V2-DA69S-MASTER-ROADMAP.md)
- **Ma trận JSON máy đọc:** [G0-PARITY-DISPOSITION-MATRIX.json](G0-PARITY-DISPOSITION-MATRIX.json)
- **Sổ đối soát 6 trục khởi tạo:** [DISCREPANCY_LEDGER_UI_V2.md](DISCREPANCY_LEDGER_UI_V2.md)
- **Nguồn tài liệu gốc (`Provenance`):** `D02` (`delem-da69t-v34.pdf`, `8076-9119A`, 296 tr.) + `D03` (`delem-da69s-datasheet.pdf`, `8097-910A`) + `D04` (`delem-profile-s-datasheet.pdf`, `8600-910`) + Phân tích **SyntecBend 3D** + Kiến trúc **SMC606-IEC 16-Slot (`M1–M4`)**.

---

## 1. Đối chuẩn Nâng cấp Vượt Bản gốc (`Cross-Product Superiority Benchmarking`)

Theo quy tắc `Upgrade-Beyond-Copy` của skill `inspire`, chúng ta giữ **100% mô hình tư duy 10 chế độ của Delem `DA-69S`** làm trục chính, đồng thời gắn tường minh **6 cải tiến vượt trội (`UP-01..UP-06`)** từ phân tích thực tế **SyntecBend 3D** và nền tảng phần cứng **SMC606-IEC + OpenGL Sidecar** của dự án:

| Mã `UP-*` | Hạn chế của Delem `DA-69T/69S` gốc | Nguồn tham chiếu vượt trội | Cơ chế đã kiểm chứng | Thiết kế mục tiêu trong `UI-V2` |
|---|---|---|---|---|
| **`UP-01`** | Nhập file 3D `.STEP`/`.IGES` bị khóa chỉ có trên phần mềm PC rời (`Profile-T3D` / `Profile-S3D` — `D02` mục `2.3`); trên máy chấn chỉ nhận `.DXF` 2D. | **SyntecBend 3D** (`Import .STEP` + `Unfold` trực tiếp trên HMI) | Đọc B-Rep `.STEP` ngay trên bộ điều khiển $\rightarrow$ nhận diện mặt phẳng & góc chấn $\rightarrow$ trải phẳng tự động. | Tích hợp nút **`Import 3D (.STEP)`** ngay tại `DM01-PRODUCTS` bên cạnh `Import 2D (.DXF)`, mở wizard xem khối 3D $\rightarrow$ `Convert / Unfold` sang sản phẩm có đường chấn hoàn chỉnh. |
| **`UP-02`** | Hộp thoại `Show bend sequence` (`D02` tr. `117`) có `swap bends` / `move bend` nhưng thiếu thao tác **lật mặt / xoay đầu phôi 1 chạm** ngay trên thẻ bước. | **SyntecBend 3D** (bảng thứ tự chấn trực quan + nút đảo mặt/xoay đầu nhanh) | Cho phép đảo vị trí 2 bước (`Swap`), dời bước (`Move`), và lật hướng gá phôi (`Flip Front/Back`) kèm tính lại tức thì vị trí cử `X/R/Z`. | Nâng cấp hộp thoại `Bend sequence overview` thành lưới thẻ 3D tương tác có đủ **`Swap` / `Move` / `Flip Part`**, tự động đánh dấu lại cờ va chạm xanh/đỏ. |
| **`UP-03`** | Khung 3D mặc định của Delem hiển thị toàn bộ dầm trên đặc kín đôi khi che khuất đường chấn bên trong hộp sâu. | **SyntecBend 3D** (*Tooling Focus View* + tô màu cạnh chấn) | Cho phép bật chế độ ẩn thân dầm hoặc bán trong suốt chày (`Ghost Upper Tool` giống `Profile-S` `img102`) + tô màu nổi đường chấn đang chọn (`#FF6D00`) và đã chấn (`#00BFA5`). | Nút chuyển nhanh **`Ghost Tool / Crease Highlight`** ngay trên thanh công cụ trái của khung 3D ở `DM04-BEND-SEQ` và `DM06-AUTO`. |
| **`UP-04`** | `DA-69S` thiết kế cố định cho màn `24" 1920×1080`, còn `DA-69T` cố định cho `17" 1280×1024`; không tự thích ứng nếu lắp trên các cỡ panel khác nhau. | **Kiến trúc Avalonia Responsive của dự án** | Kết hợp cả 2 bố cục chính hãng Delem vào một hệ thống **5-Tier Breakpoints** (`1920×1080` $\leftrightarrow$ `1600×900` $\leftrightarrow$ `1366×768` $\leftrightarrow$ `1280×800` $\leftrightarrow$ `1280×1024`). | `ResponsiveViewportService` tự động chuyển giữa **3-Zone Widescreen (`DA-69S`)** và **Compact Top-Stack (`DA-69T`)** sắc nét 1:1 không nhòe chữ. |
| **`UP-05`** | Delem dùng bus độc quyền Modusys HSB (`D03` tr. 2), không hiển thị chi tiết chẩn đoán 16-slot thanh ghi mở hay hộp đen hành trình. | **Nền tảng `SMC606-IEC` + `BlackboxFlightRecorder` (`M1–M4`)** | Đã có sẵn bản đồ 16-slot (`Y1, Y2, X1, X2, R1, R2, Z1, Z2, Crowning, Sheet Follower, Robot Cell`) + ghi nhật ký `.jsonl` 60 FPS. | Tích hợp trực tiếp bảng giám sát **SMC606 16-Slot Diagnostics & Flight Recorder** vào `DM09-MACHINE` và tab `Diagnostics` của `DM06-AUTO` (vẫn giữ khóa `hardware_authorized=false`). |
| **`UP-06`** | Bù góc đàn hồi (*springback*) trên Delem dựa vào bảng hiệu chỉnh thủ công hoặc cảm biến đắt tiền. | **Data Flywheel SQLite CAS (`ADR-005` / `E2`)** | Lưu lịch sử bù góc thực tế theo cặp `(Vật liệu, Chiều dày, Chày, Cối, Góc)` có kiểm soát `observationID` chống cộng dồn kép. | Tích hợp gợi ý bù góc đã học (**Learned Correction Hint**) ngay cạnh ô `Corr. α1 / α2` trên `DM06-AUTO` & `DM05-PROGRAM` (người vận hành chủ động bấm nhận, không tự động ghi đè ngầm). |

---

## 2. Ánh xạ Bảo toàn 100% Nghiệp vụ Cũ (`29` Baselines V1 $\rightarrow$ `10` Chế độ Delem `UI-V2`)

Không một màn hình hay chức năng đã hoàn thiện nào ở Thế hệ 1 (`PB01..PB12` + `Service`) bị bỏ sót khi nâng cấp sang cấu trúc **10 chế độ dưới đáy của Delem `DA-69S`**:

| Mã Chế độ `UI-V2` | Tên trên Thanh Đáy (`EN` / `VI`) | Chương tương ứng trong `D02` (`DA-69T V3.4`) | Các Baselines Thế hệ 1 được quy tụ sang | Phân loại Chính (`Disposition`) |
|---|---|---|---|---|
| **`DM-SHELL`** | *(Khung vỏ chung toàn cục)* | Ch. `1` (*Operation overview*, tr. `9–28`) + `D03/D04` (`DA-60S` chrome) | `NAV-MENU`, bàn phím dùng chung của `PB01`, thanh trạng thái chung | `ADOPT` + `UP-04` (Responsive 5-Tier) |
| **`DM01-PRODUCTS`** | `Products` / `Sản phẩm` | Ch. `2` (*Products, library, DXF & 3D import*, tr. `29–60`) | `PB02` (*Programs*), `PB02-PART-MENU`, `TRANSFER` (nhập/xuất sản phẩm) | `ADOPT` + `UP-01` (On-controller `.STEP` import) |
| **`DM02-DRAWING`** | `Drawing` / `Bản vẽ` | Ch. `3` (*2D & 3D Product drawing + Unfolded*, tr. `61–88`) | Mở rộng trực tiếp từ `PB-GAP-29/30` (*TouchProfile*) lên chuẩn 2D + 3D + Unfolded của Delem | `ADOPT` |
| **`DM03-TOOL-SETUP`** | `Tool setup` / `Gá lắp dao` | Ch. `4` (*Tool configuration & Segmentation*, tr. `89–100`) | Tinh gọn thao tác chọn/lắp chày cối từ `PB05` (*Punches*) & `PB06` (*Dies*) lên bàn kẹp đa trạm trực quan | `ADOPT` |
| **`DM04-BEND-SEQ`** | `Bend sequence` / `Thứ tự chấn` | Ch. `5` (*Bend Sequence & 3D Simulation*, tr. `101–118`) | Nâng cấp toàn diện cửa sổ `Xem trước 2D/3D` (`M4-U4`) thành không gian tính chuỗi chấn & kiểm va chạm 3D | `UPGRADE` (`UP-02`, `UP-03`) |
| **`DM05-PROGRAM`** | `Program` / `Chương trình` | Ch. `6` (*Product programming*, tr. `119–144`) | `PB03` (*Bend Summary*), `PB04` (*Bend Numerical*), `PB08` (*Corrections* cấp chương trình) | `ADOPT` + `UP-06` |
| **`DM06-AUTO`** | `Auto` / `Tự động` | Ch. `7` (*Automatic mode*, tr. `145–160`) + `D03` (`DA-69S` 3-Zone Auto) | `PB01` (*Mainpage Numerical*), `PB08` (*Runtime Corrections*), `PB10` (trạng thái trục runtime) | `ADOPT` + `UP-03`, `UP-04`, `UP-06` |
| **`DM07-MANUAL`** | `Manual` / `Bằng tay` | Ch. `8` (*Manual mode*, tr. `161–178`) | `PB09` (*Manual Axes & Jog/Teach*) | `ADOPT` + `ADAPT_INTENTIONAL` (SMC606 Safety Gate) |
| **`DM08-SETTINGS`** | `Settings` / `Cài đặt` | Ch. `9` (*Settings*, tr. `179–202`) | `PB07` (*Materials*), `PB07-CUSTOM`, `PB11` (`P1..P6`, `PB11-CLOCK`), sao lưu chương trình/dao | `ADOPT` |
| **`DM09-MACHINE`** | `Machine` / `Cấu hình máy` | Ch. `10` (*Machine, Tool/Adapter CAD, 3D Fingers*, tr. `203–284`) | Thư viện gốc `PB05`/`PB06` CAD, Cấu hình khung máy 3D (`M4-U4`), `PB10`, `BACKUP-RESTORE`, `STATISTICS`, `SERVICE-LOGS`, `PARAMETERS-QUIT` | `ADOPT` + `UP-05` (SMC606 16-Slot & Safety Lock) |
| **`DM10-HELP`** | `Help` / `Trợ giúp & Lỗi` | Trợ giúp ngữ cảnh + Hệ thống thông báo lỗi Delem | `PB12` (*Messages / Alarms*), `INFORMATION` (*System & Provenance Info*) | `ADOPT` |

> **Kiểm chứng Zero-Omission đối với Chương 11 (`Profile-T` / `Profile-S` Offline, `D02` tr. `285–292`):**
> - Các tính năng nhập 3D CAD (`2.3`) và xem trước 3D được **đưa thẳng vào controller (`UP-01`)**.
> - Tính năng `Print PDF Setup Sheet` (`11.2.3`) và `OpcUa / Barcode / Protractor phần cứng ngoài` được ghi nhận tường minh là **`DEFER`** (xem [G0-PARITY-DISPOSITION-MATRIX.json](G0-PARITY-DISPOSITION-MATRIX.json)), không bỏ sót ngầm bất kỳ mục nào trong mục lục 296 trang của `D02`.

---

## 3. Đặc tả Hệ thống Giao diện `DA-69S` & Lưới Responsive 5 Độ phân giải

### 3.1. Bảng Token Màu sắc & Thị giác Chuẩn `DA-69S` (`Flat Industrial Light Theme`)

Đối chiếu trực tiếp từ ảnh gốc `16:9` trong `D03` và `D04`:
- `--bg-chrome-top`: `#ECEAE4` (Thanh tiêu đề trên cùng `DA•60S`, đồng hồ, biểu tượng máy tính & khóa)
- `--bg-context-strip`: `#9E9D95` (Dải thông tin sản phẩm chữ trắng sắc nét: *Product, Material, Thickness, Preferred/Computed Radius, Cycle Time*)
- `--bg-chevron-bar`: `#F5F4F0` (Nền dải bước chấn chevron; bước thường `#DFDDD4`, bước đang chọn `#2B689C` chữ trắng, nhãn hợp lệ `#2E8B3C`, nhãn lỗi/va chạm `#C62828`)
- `--bg-workspace`: `#FFFFFF` (Nền vùng thông số chính và canvas bản vẽ 2D/3D sáng sạch, độ tương phản chữ cao ngoài xưởng)
- `--bg-subnav-rail`: `#DDDAD0` (Nền cột tab phụ bên trái; tab đang chọn `#2B689C` chữ trắng)
- `--bg-softkey`: `#2B689C` (Nút lệnh hành động cột phải chữ trắng, góc cắt chéo nhẹ góc trên trái đặc trưng của `DA-60S`, hover/pressed `#1E4E79`)
- `--bg-bottom-bar`: `#EAE7DC` (Thanh 10 chế độ dưới đáy, viền trên `1px solid #C8C4B8`, icon nét mảnh `#5A5852`, chế độ đang chọn viền/nét `#1D5B91` + chữ đậm)
- `--viewport-3d-machine`: Thân máy xanh thép `#2F4F7F`, bàn kẹp/phôi nhôm đồng `#C49A6C`, cử sau cam nổi bật `#E65100`, chày bán trong suốt `#607D8B88`, đường chấn đang chọn `#FF6D00`.

### 3.2. Thông số Kích thước & Điểm Gãy (5-Tier Adaptive Grid Metrics)

| Thành phần Bố cục | `TIER-XL` **`1920×1080`** *(Chuẩn gốc)* | `TIER-L1` **`1600×900`** | `TIER-L2` **`1366×768`** | `TIER-M1` **`1280×800`** *(Compact 16:10)* | `TIER-M2` **`1280×1024`** *(Classic 5:4)* |
|---|---|---|---|---|---|
| **Điều kiện kích hoạt** | `W >= 1800` | `1500 <= W < 1800` | `1340 <= W < 1500` | `W < 1340` và `H < 920` | `W < 1340` và `H >= 920` |
| **Chiều cao Header + Context + Chevron** | `40 + 44 + 48 = 132px` | `36 + 38 + 42 = 116px` | `32 + 34 + 38 = 104px` | `32 + 34 + 38 = 104px` | `36 + 40 + 44 = 120px` |
| **Chiều cao Bottom 10-Mode Bar** | `84px` | `72px` | `64px` | `64px` | `76px` |
| **Chiều cao Vùng Thân Khả dụng** | **`864px`** | **`712px`** | **`600px`** | **`632px`** | **`828px`** |
| **Cấu trúc Cột ở `Auto` / `Program`** | **3-Zone Ngang:**<br>`220px \| 1fr (1160px) \| 540px` | **3-Zone Ngang:**<br>`184px \| 1fr (976px) \| 440px` | **3-Zone Ngang:**<br>`156px \| 1fr (830px) \| 380px` | **2-Band Dọc (`DA-69T`):**<br>Trên: `3D + Tool (250px)`<br>Dưới: `76px Nav \| 1fr Form` | **2-Band Dọc (`DA-69T`):**<br>Trên: `3D + Tool (360px)`<br>Dưới: `84px Nav \| 1fr Form` |
| **Cấu trúc Cột ở `Drawing` / `Bend Seq`** | `60px Icon \| 1fr 3D \| 148px Softkeys` | `54px Icon \| 1fr 3D \| 132px Softkeys` | `48px Icon \| 1fr 3D \| 120px Softkeys` | `48px Icon \| 1fr 3D \| 116px Softkeys` | `52px Icon \| 1fr 3D \| 124px Softkeys` |
| **Cỡ chữ Readout Trục (`Y / X`)** | `38px SemiBold` | `32px SemiBold` | `28px SemiBold` | `28px SemiBold` | `30px SemiBold` |
| **Cỡ chữ Nhãn / Giá trị Thông số** | `15px / 17px` | `14px / 15px` | `13px / 14px` | `13px / 14px` | `14px / 15px` |
| **Kích thước tối thiểu Nút Cảm ứng** | `>= 48×48 px` | `>= 44×44 px` | `>= 44×44 px` | `>= 44×44 px` | `>= 44×44 px` |

**Quy tắc Kỹ thuật Bắt buộc cho Khung OpenGL 3D & Chữ:**
- **Cấm dùng `<Viewbox>` bao ngoài toàn cửa sổ.** Phông chữ, đường viền `1px` và SVG icon luôn render ở hệ tọa độ logic sắc nét của Avalonia.
- Khung `EmbeddedOpenGl3dViewport` luôn lấy đúng `Bounds.Width * RenderScaling` và `Bounds.Height * RenderScaling` của ô Grid chứa nó để cấp phát framebuffer sắc nét 1:1 và ánh xạ chuẩn xác tia chuột `Orbit / Pan / Zoom / Pick Bendline` ở mọi độ phân giải.

---

## 4. Ma trận Kiểm chứng Định lượng Chuẩn Vàng (`Golden Quantitative Benchmarks`)

Được khóa ngay từ `G0` để chặng `G2` (Backend/3D) và `G3/G4` (HMI) mã hóa thành bài test tự động bắt buộc:

| Mã Ca | Phủ Tính năng | Kịch bản & Đầu vào Chuẩn | Kết quả Định lượng Kỳ vọng & Dung sai | Kiểm tra Phủ định / An toàn (`Negative / Safety`) | Đích Kiểm thử Tự động |
|---|---|---|---|---|---|
| **`GB-01`** | `DM06-AUTO`, `DM05-PROGRAM` | Chấn không khí thép tấm `3.0 mm` (`σ = 420 MPa`), cối `V24`, chày `R1.0`, chiều dài chấn `1000 mm`, góc mục tiêu `90.0°`. | Độ sâu `Y`, lực chấn `Force (kN)` và độ mở `Opening` khớp 100% bộ chuẩn `AIR_BENDING_3MM_REFERENCE.json` (dung sai `<= 0.01 mm` / `<= 0.5 kN`). | Từ chối lực vượt tải giới hạn chày/cối (`Max Tonnage/m`), bật cảnh báo đỏ không cho `Start`. | `Pressbrake.Core.Tests` + `Pressbrake.Hmi.Tests` |
| **`GB-02`** | `UP-01` (`.STEP` Import & Unfold) | Nhập mẫu chuẩn phôi chữ U `U_Channel_100x50x3mm.step` (2 đường chấn `90°`, bán kính trong `R2.0`). | Nhận diện đúng `2` đường chấn (`90.0° ± 0.05°`), chiều dài trải phẳng khớp công thức bend allowance hiện hành (`<= 0.05 mm`), sinh lưới 3D hợp lệ. | File `.STEP` khối đặc không phải tấm kim loại (chiều dày không đồng nhất) phải báo lỗi rõ `ERR_NON_SHEET_METAL` và giữ nguyên sản phẩm cũ. | `Sidecar pytest` + `Pressbrake.Core.Tests` |
| **`GB-03`** | `DM04-BEND-SEQ`, `UP-02` | Phôi hộp 4 cạnh có 1 thứ tự chấn gây va chạm cánh hộp vào thân dầm trên ở bước 3; mở `Bend sequence overview` thực hiện `Swap` sang thứ tự hợp lệ. | Trước khi `Swap`: bước 3 gắn cờ đỏ `!` (`Collision = true`); sau khi `Swap`: tất cả các bước gắn cờ xanh `✓` (`Collision = false`), tọa độ `X1/X2` tự cập nhật. | Không cho phép chuyển sang `Auto -> Start` nếu chuỗi chấn đang chọn còn bước mang cờ va chạm chưa xác nhận/xử lý. | `Pressbrake.Core.Tests` + `Pressbrake.Hmi.Tests` |
| **`GB-04`** | `G2-U1` (3D HUD & VRAM Fix) | Chạy chu kỳ `PLAY` one-shot trên chương trình 3 bước và phát gói cập nhật lưới phôi động `E22`. | Sau khi hoàn tất bước 1: HUD cập nhật đúng `Bend 1 (1 done)` / chuyển bước kế; bộ đếm `VRAM` phản ánh đúng tổng bộ đệm tĩnh + động (`>= 2.9 MB`), không tụt giả về `0.2 MB`. | Không rò rỉ VBO/VAO qua 200 lần cập nhật `E22` liên tiếp (`delta VRAM <= 1.0 MB`). | `Pressbrake.Hmi.Tests` + `Sidecar pytest` |
| **`GB-05`** | `UP-04` (Responsive 5-Res) | Khởi chạy toàn bộ `DM01..DM10` lần lượt ở `1920×1080`, `1600×900`, `1366×768`, `1280×800`, `1280×1024` (`VI` & `EN`). | `1920/1600/1366` kích hoạt đúng `3-Zone Widescreen`; `1280×800` & `1280×1024` kích hoạt đúng `2-Band Compact Stack`; `0` phần tử bị cắt chữ hoặc chồng lấn; mọi nút `>= 44×44 px`. | Cấm xuất hiện thanh cuộn ngang ngoài ý muốn ở bảng chính hoặc vùng bị che khuất bởi bàn phím số nổi. | `Pressbrake.Hmi.Tests` (`ResponsiveLayoutTests`) + `G4` Live Audit |
| **`GB-06`** | `UP-05`, `DM07`, `DM09` | Thao tác `Manual Jog`, `Teach-in`, chỉnh thông số `Machine` và xem 16-slot `SMC606` ở chế độ `--transport=virtual-plc`. | Hiển thị chính xác 16-slot telemetry 60 Hz; mọi thao tác ghi tham số có kiểm tra giới hạn hành trình mềm (`Soft Limits`). | `hardware_authorized` luôn bằng `false`; tuyệt đối không mở socket ra IP vật lý ngoài loopback khi chưa cấp quyền phần cứng riêng. | `Pressbrake.Hardware.Tests` + `gate_local.ps1 -Strict` |
