# Nghiên cứu Chuyên sâu: Cấu trúc Cơ khí Tiêu chuẩn & Danh mục Phần tử 3D (`3D Elements BOM`) của Máy Chấn Điện Servo cho Mô phỏng Viewport 3D

- **Ngày lập:** 2026-11-24
- **Nhánh làm việc:** `e6/smc606-iec-reference` (`hardware_authorized = false` — giai đoạn nghiên cứu & kiến trúc mô phỏng 3D `Digital Twin`)
- **Tài liệu liên kết:**
  - [research-electric-servo-pressbrake-and-linear-scales.md](research-electric-servo-pressbrake-and-linear-scales.md)
  - [ADR-006-smc606-iec-pulse-servo-architecture.md](../decisions/ADR-006-smc606-iec-pulse-servo-architecture.md)
  - [2026-11-24-smc606-iec-machine-settings-design.md](../superpowers/specs/2026-11-24-smc606-iec-machine-settings-design.md)
  - Hiện trạng bộ dựng hình 3D MVP: [SimulationSceneBuilder.cs](../../repo-core/src/Pressbrake.Simulation.Geometry/SimulationSceneBuilder.cs) · [OpenGlScene3DControl.cs](../../repo-hmi/src/Pressbrake.Hmi.Avalonia/Rendering/OpenGlScene3DControl.cs)

---

## 1. Mục tiêu Nghiên cứu & Khoảng trống của Viewport 3D Hiện tại

### 1.1 Hiện trạng trong `v0.1.0-offline-mvp`
Trong kiến trúc hiện tại ([SimulationSceneBuilder.cs](../../repo-core/src/Pressbrake.Simulation.Geometry/SimulationSceneBuilder.cs)), cảnh 3D (`RenderSceneDto.Meshes3D`) mới chỉ là **mô hình đùn mặt cắt 2.5D tối giản (`ExtrudedMesh3DDto`)** dọc theo trục $Z \in [0, \text{BedLengthMm}]$ gồm **6 khối cơ bản**:
1. `UPPER_BEAM` — hộp chữ nhật đơn giản `90 × 100 mm`.
2. `PUNCH` — lăng trụ vát mũi chày suốt chiều dài bàn.
3. `SHEET` — tấm tôn gấp chữ V tại tâm bàn.
4. `DIE` — khối cối rãnh V suốt chiều dài bàn.
5. `LOWER_BED` — hộp bàn dưới cao `80 mm`.
6. `BACKGAUGE_FINGER` (`Z1`, `Z2`) — 2 khối hộp nhỏ `35 × 20 × 24 mm` lơ lửng trong không trung (chưa có dầm cữ, chưa có xe trượt `X/R/Z`).

### 1.2 Tiêu chuẩn của các hệ thống Mô phỏng Máy Chấn 3D Công nghiệp
Khảo sát các nền tảng mô phỏng trên bộ điều khiển CNC (**Delem `DA-66T / DA-69T Profile-T 3D`**, **Cybelec `VisiTouch MX 3D`**, **ESA `S660W / S875 3D`**) và phần mềm CAM chuyên dụng (**Hexagon `Radbend`**, **Metalix `MBend`**, **LVD `CADMAN-B`**, **`AutoPOL`**) cho thấy một mô hình **Machine Simulation (Digital Twin)** chuẩn công nghiệp phải đáp ứng đồng thời **3 nhiệm vụ**:
1. **Kiểm chứng Không gian & Va chạm thật (`Spatial & Collision Verification`):** Phát hiện cánh phôi gập lên đập vào họng khung C (`Throat Crash`), vướng kẹp chày (`Clamp Interference`), đụng dầm trên, vướng sừng chày khi chấn hộp 4 cạnh (`Box Bending`), hoặc mỏ cữ sau va vào cối/chày.
2. **Phản ánh Trung thực Trạng thái Động học từ `Machine Settings` & Bộ Điều Khiển (`Kinematic Fidelity`):** Khi người dùng cấu hình `1 Vitme giữa (Single Y)` hay `2 Vitme hai bên (Dual Y1+Y2)`, có hay không có `Thước quang`, có hay không có `Laser AOPD`, tỷ số puly–đai răng, hành trình trục phụ `X, R, Z1, Z2, Crowning`, mô hình 3D tự động hiển thị và chuyển động khớp chính xác từng milimét.
3. **Tối ưu Thị giác Vận hành (`Visual Clarity & Layer Visibility`):** Phân tách rõ nhóm chi tiết để cho phép **Ẩn vỏ che / Chế độ bán trong suốt (`Ghost / X-Ray Frame`)**, giúp kỹ sư vừa nhìn thấy kết cấu truyền động Servo–Puly–Vitme khi chẩn đoán máy, vừa không bị che khuất vùng mũi chày – rãnh cối khi kiểm tra bước chấn.

---

## 2. Giải phẫu Cơ khí Tiêu chuẩn của Máy Chấn Điện Servo Vitme (`All-Electric Ball-Screw Press Brake`)

Khảo sát kết cấu cơ khí của các hãng máy chấn điện dùng vitme tải nặng (**CoastOne `C-Series` C9 1-vitme & C12/C15 2-vitme, `G-Series`**, **Dener `Servo Electric`**, **Accurl `eB-Series`**, **Prima Power `eP-Series`**) cùng cấu hình mục tiêu của dự án (`AC Servo` $\rightarrow$ `Gearbox` $\rightarrow$ `Timing Belt & Pulleys` $\rightarrow$ `Ball Screw`), một máy chấn điện hoàn chỉnh gồm **8 Phân hệ Cơ khí (`8 Mechanical Subsystems`)**:

### Phân hệ 1 — Khung Thân Chịu Lực Chính (`Main Structural Frame`)
Khác với máy chấn thủy lực gắn 2 xi lanh dầu ở hai đầu vai trên, máy chấn điện vitme chịu **phản lực đẩy ngược thẳng đứng tập trung tại ổ đỡ vitme**. Do đó khung máy có 2 biến thể kết cấu:
- **Kiểu Khung Chữ C (`C-Frame Side Housings` — phổ biến nhất cho máy đa năng `30T – 135T`):**
  - Hai vách thép nguyên tấm dày (`40–80 mm`) hai bên trái/phải, phía trước khoét **Họng chữ C (`C-Throat`)** sâu $D_{\text{throat}} = 250 \sim 450\text{ mm}$ ngay tại tâm đường chấn để cho phép luồn phôi dài vượt khổ vách máy.
  - Phía dưới hàn/ghép cứng với **Dầm Bàn Dưới (`Lower Bed / Stationary Table`)** và **Chân Đế Máy (`Base Plates & Leveling Feet`)**.
  - Phía sau liên kết bằng **Thanh Giằng Hộp Ngang (`Rear Structural Cross-Beams`)** chống xoắn khung.
  - Phía đỉnh hai vách chữ C bắc ngang một **Dầm Cầu Đỡ Truyền Động Cứng Vững (`Top Drive Crown / Upper Bridge Beam`)** — đây là dầm tĩnh cực khỏe dùng để gánh ổ bi chặn dọc trục (`Thrust Bearing Housing`) của 1 vitme giữa hoặc 2 vitme hai bên!
- **Kiểu Khung Chữ O Kín (`Closed O-Frame / Box Frame` — phổ biến trên CoastOne `C9/C12`, SafanDarley, Dener):**
  - Vách hông tạo thành vòng kín trước–sau quanh vùng dầm (không khoét họng sâu), triệt tiêu hiện tượng "banh họng" (`Throat Yawning`), rất hợp với máy chấn điện 1 vitme hoặc nhiều vitme độ chính xác cao, nhưng chiều dài tôn tối đa bị giới hạn trong khoảng lọt lòng giữa hai cột đứng.

### Phân hệ 2 — Dầm Trên Động & Hệ Dẫn Hướng Con Lăn (`Moving Ram & Linear Roller Guideways`)
- **Dầm Trên (`Upper Beam / Moving Ram`):** Tấm dầm thép dày gia công phẳng mặt gá kẹp chày ở đáy, di chuyển lên xuống dọc phương đứng (`Stroke = 150..300 mm`).
- **Hệ Thanh Trượt Con Lăn Tải Nặng (`Heavy-Duty Linear Roller Guideways` — chuẩn `HIWIN RGH` / `THK SRG`):**
  - Do vitme bi không được phép chịu lực cắt ngang (`Radial / Side Load`), toàn bộ lực ngang và moment lật khi chấn lệch tâm được gánh bởi **2 cặp thanh ray trượt con lăn lắp đứng trên mặt trong/mặt trước hai vách khung** và **4 ổ trượt con lăn (`4 Linear Guide Carriages`, 2 trên + 2 dưới mỗi bên)** bắt vào lưng dầm trên.
- **Khớp Cầu / Đệm Đẩy Tự Lựa (`Spherical Thrust Gimbal / Pivot Pad` — bắt buộc cho hệ 2 vitme `Y1 + Y2`):**
  - Khi máy chạy cấu hình `DualScrewY1Y2`, người vận hành được phép chỉnh lệch `Y1 != Y2` (ví dụ nghiêng dầm `±1.5..2.5 mm` để chấn côn hoặc bù góc). Nếu bắt cứng đai ốc vitme vào dầm trên, dầm nghiêng sẽ bẻ cong trục vitme gây kẹt bi ngay lập tức. Vì vậy giữa đai ốc vitme và vai dầm trên có cụm **gối tựa bản lề/cầu tự lựa** cho phép xoay góc nhỏ $\theta_{\text{tilt}}$ êm ái.

### Phân hệ 3 — Cụm Truyền Động Chính `Servo -> Gearbox -> Timing Belt -> Ball Screw` (`Main Ram Drivetrain`)
Trái tim đặc trưng nhất phân biệt máy chấn điện với máy thủy lực trên mô phỏng 3D:
- **Kiến trúc lắp đặt phổ biến nhất cho cấu hình của dự án (`Rotating Ball Screw + Translating Nut`):**
  1. **Động cơ AC Servo có Phanh Từ 24V (`AC Servo Motor + Holding Brake + Encoder Plug`)** lắp đứng (trục quay song song trục vitme để dùng đai thẳng không cần hộp số góc vuông!).
  2. **Hộp số hành tinh đồng trục (`Inline Planetary Gearbox`, tỷ số `i = 3..10`)** nối trực tiếp mặt bích motor, bắt trên **Đế trượt tăng đưa căng đai (`Belt Tensioning Motor Mount`)** gắn trên `Top Bridge Beam`.
  3. **Puly chủ động nhỏ (`Driver Timing Pulley`, răng $Z_1$)** lắp ở trục ra hộp số + **Dây đai răng bản rộng lõi thép (`Heavy-Duty Timing Belt` — `HTD 8M/14M` hoặc `RPP14`, bản rộng `50–85 mm`)** + **Con lăn tỳ lưng đai (`Idler Tensioner Roller`)** kéo **Puly bị dẫn lớn (`Driven Timing Pulley`, răng $Z_2$)** gắn trên đỉnh trục vitme.
  4. **Cụm Ổ Bi Đỡ Chặn Góc Chịu Lực Đẩy Lớn (`Heavy-Duty Axial Thrust Bearing Housing` — dạng `NSK BSBD / TAC`)** bắt cố định vào `Top Bridge Beam`, giữ cứng cao độ trục vitme không dịch chuyển dọc nhưng cho phép quay trơn dưới tải hàng chục tấn.
  5. **Trục Vitme Bi Tải Nặng (`Heavy-Load Ground Ball Screw`, đường kính `Ø40 – Ø80 mm`, bước `10 – 20 mm`)** quay tại chỗ + **Đai Ốc Vitme Bi (`Flanged Ball Nut`)** tịnh tiến lên/xuống kéo theo `Upper Ram`.
  6. **Ống Ruột Gà Xếp Nếp Chắn Bụi (`Telescopic Accordion Bellows Cover`)** bọc kín đoạn trục vitme hở phía trên và phía dưới đai ốc để ngăn vảy sắt oxit cán nóng (`mill scale`) rơi vào rãnh bi.
- **Hai biến thể Topology từ `MachineDriveConfigDto.RamTopology`:**
  - `SingleScrewY` (`1 vitme trung tâm`): **1 tổ hợp truyền động** đặt chính giữa chiều dài dầm ($Z = L_{\text{bed}} / 2$).
  - `DualScrewY1Y2` (`2 vitme hai bên`): **2 tổ hợp truyền động đối xứng trái – phải** đặt cách nhau đúng `ScrewCenterDistanceMm`.

### Phân hệ 4 — Thước Quang & Giá Đỡ Tham Chiếu Độc Lập (`Linear Scales & Reference C-Brackets`)
- Chỉ xuất hiện trên máy (và trên Viewport 3D) khi `YFeedbackMode == WithLinearScale`:
  - **2 Thanh Giá Đỡ Tham Chiếu Độc Lập (`Deflection-Decoupled Reference C-Arms` trái/phải, cách nhau `ScaleCenterDistanceMm`):** Chân dưới bắt vào hông `Lower Bed`, thân vươn dọc theo họng chữ C nhưng **không chạm vào phần trên của vách khung C** để cách ly hoàn toàn khỏi biến dạng banh khung.
  - **Thân Thước Quang Học (`Optical Linear Scale Body` — kiểu Givi Misure `GVS`)** gắn cố định trên giá tham chiếu.
  - **Đầu Đọc Quang Học + Tay Nối Khớp Tự Lựa (`Scale Reader Head + Self-Aligning Link Bracket`)** bắt vào `Upper Ram`, chạy dọc thân thước theo cao độ thực của mũi chày so với mặt bàn cối.

### Phân hệ 5 — Hệ Gá Kẹp Khuôn, Dao Cối & Bàn Bù Võng (`Clamping, Tooling & Crowning System`)
Đây là vùng quan trọng số 1 cho **kiểm tra va chạm hình học 3D (`3D Collision Check`)**:
1. **Cụm Kẹp Chày Trung Gian Kiểu Âu (`Promecam / European Intermediate Punch Clamps`):** Dãy các block kẹp rộng `120–150 mm`, cao `100–150 mm` bắt nối tiếp dưới đáy `Upper Ram`, có cơ cấu nêm chỉnh tinh và tay gạt khóa nhanh (`Quick-Release Lever`) kẹp chuôi chày `13 mm`.
2. **Chày Chấn Phân Đoạn (`Segmented Upper Punches`):** Biên dạng thực (`Straight`, `Gooseneck / Cổ ngỗng`, `Acute 30°`, `Sash`) chia thành nhiều đoạn lắp ghép dọc trục $Z$ (có thể chừa khe hở giữa các trạm khuôn `Multi-Station Tooling` hoặc lắp đoạn sừng hai bên `Left/Right Horn` để chấn hộp 4 cạnh mà vách hộp không đâm vào thân chày!).
3. **Bàn Bù Võng Nêm (`Crowning Table`) / Đế Giữ Cối (`Die Holder Rail`):** Nằm trên mặt đỉnh `Lower Bed` (cao `60–110 mm`), chứa hệ thống hai dãy nêm nghiêng trượt ngược chiều để nâng vồng nhẹ phần giữa cối lên `CrowningMm` (`0.00 – 0.50 mm`). Bên đầu phải bàn bù võng gắn **Động cơ Servo/Step trục thứ 7 (`Motorized Crowning Actuator`)** hoặc **Tay quay cơ khí kèm đồng hồ số (`Manual Crowning Handwheel`)**.
4. **Cối Chấn Dưới (`Lower V-Die` — `Single-V` hoặc `Multi-V` block):** Ngồi trong rãnh định vị của bàn bù võng, mặt vai đỉnh cối định nghĩa mặt phẳng gốc $Y = 0$, đường tâm rãnh V định nghĩa đường gốc $X = 0$.

### Phân hệ 6 — Cụm Cữ Sau CNC 4 Trục (`4-Axis Backgauge Assembly: X, R, Z1, Z2`)
Thay vì chỉ vẽ 2 viên gạch lơ lửng, cụm cữ sau thực tế là một **Chuỗi Động Học Nối Tiếp 4 Bậc Tự Do (`4-DOF Serial/Branched Kinematic Chain`)** đặt ở khoang sau họng máy ($X > 0$):
1. **Khung Đỡ Tĩnh Cữ Sau (`Backgauge Sub-Frame / Mounting Brackets`):** Hai dầm tay vươn bắt cố định vào mặt sau vách máy hoặc thân sau `Lower Bed`, mang **2 thanh trượt + trục vitme bi trục `X` + Động cơ Servo trục `X`**.
2. **Xe Trượt Trục `X` (`X-Axis Carriage Bridge`):** Di chuyển toàn bộ cụm cữ tiến sát vào tâm cối hoặc lùi ra sau theo tọa độ `BackgaugeXMm` ($+X$).
3. **Cụm Trụ Nâng Hạ Trục `R` (`R-Axis Vertical Elevator + R Servo Motor`):** Gắn trên `X-Carriage`, dùng vitme bi/đai đồng bộ nâng hoặc hạ dầm ngang theo phương đứng `BackgaugeRMm` ($+Y$ trong không gian 3D) để mỏ cữ đón đúng mép tôn khi thay cối cao/thấp hoặc chấn bậc Z (`Z-bend / Offset`).
4. **Dầm Ngang Trục `Z` (`Transverse Z-Tie Beam & Linear Guide Rail`):** Thanh dầm nhôm đùn định hình cứng vững hoặc thép hộp mài phẳng bắc ngang suốt chiều dài máy, mặt trước gắn thanh ray trượt tuyến tính + dây đai răng cho các ngón cữ chạy ngang.
5. **Cụm Xe Trượt & Mỏ Cữ `Z1` (Trái) & `Z2` (Phải) (`Z1/Z2 Carriages + Z Servo Motors + Multi-Step Finger Stops`):** Hai cụm chạy độc lập dọc dầm ngang tới tọa độ `FingerZ1Mm` và `FingerZ2Mm`; đầu mỏ cữ vươn về phía trước chạm mép sau tấm phôi, có **2–3 bậc đỡ tôn (`Multi-step stop ledge`)** và khớp lật lên (`Flip-stop`).

### Phân hệ 7 — Phôi Tấm Kim Loại Động Học (`Articulated Sheet Metal Workpiece`)
- Gồm chuỗi các mảnh tấm phẳng có bề dày thật `ThicknessMm` liên kết qua bản lề hình trụ tại từng đường chấn (`Bend Line Hinge` có bán kính trong $R_i$ và chiều dài khai triển `Bend Deduction`).
- Trong một chu kỳ mô phỏng nhát chấn thứ $k$:
  1. **Pha Định vị (`Positioning`):** Tấm phôi (với các cạnh đã chấn từ bước $1 \dots k-1$) lật/xoay hướng theo `ReverseOrientation` và tịnh tiến áp mép sau chạm đúng mặt cữ `BackgaugeXMm` trên mặt đỉnh cối ($Y = 0$).
  2. **Pha Chấn (`Pressing`):** Khi mũi chày đi xuống từ điểm chạm tôn ($Y = +t$) tới đáy chấn ($Y = -d_{\text{target}}$), hai cánh phôi trước (`Front Flange`) và sau (`Rear Flange`) gập đồng thời lên một góc $(\frac{180^\circ - \alpha(t)}{2})$ — đây là thời điểm kiểm tra va chạm quan trọng nhất với chày, kẹp chày, dầm trên và họng khung C!
  3. **Pha Nhả Đàn Hồi (`Decompression & Springback`):** Dầm đi lên, góc phôi mở nhẹ từ $\alpha_{\text{loaded}}$ về $\alpha_{\text{unloaded}}$.

### Phân hệ 8 — Thiết Bị An Toàn `ISO 12622` & Ngoại Vi Người Vận Hành (`Safety & Ergonomics`)
1. **Cụm Laser Bảo Vệ Ngón Tay (`AOPD Laser Guard` — kiểu Lazersafe `IRIS / LZS`):** Gồm **Tay treo Phát (`TX Arm` bên trái)** và **Tay treo Thu (`RX Arm` bên phải)** bắt vào hai đầu `Upper Ram` (chạy lên xuống cùng dầm trên!) + **Vùng tia laser bán trong suốt (`Safety Laser Curtain Volume`)** chiếu ngang ngay dưới mũi chày. Tự động bật/ẩn theo `AopdLaserGuardInstalled`!
2. **Tay Đỡ Tôn Phía Trước (`Front Sheet Support Arms`):** Thanh ray trượt gắn mặt trước `Lower Bed` + 2 tay đỡ chữ T trượt dọc trục $Z$ để đỡ tấm tôn lớn phía người đứng vận hành.
3. **Cửa Bảo Vệ Hai Bên Hông (`Left/Right Interlocked Side Guard Doors` — khung thép + tấm polycarbonate trong suốt)** & **Rào Chắn Phía Sau (`Rear Guard Fence`)**.
4. **Cần Treo Xoay Màn Hình CNC (`Swivel Pendant Arm + 1280×800 HMI Console`)**, **Trạm Bàn Đạp Chân Đôi (`Dual Foot Switch Pedals + E-Stop Mushroom`)**, và **Vỏ Che Nóc Truyền Động (`Top Sheet-Metal Drive Hood` — hỗ trợ chế độ X-Ray/Ẩn vỏ)**.

---

## 3. Quy ước Hệ Tọa Độ Không Gian 3D & Cây Động Học (`Kinematic Scene Graph`)

### 3.1 Chuẩn hóa Hệ Tọa Độ Thế Giới (`Machine World Coordinate Frame`)
Để tương thích **100% không phải đổi dấu** với [SimulationSceneBuilder.cs](../../repo-core/src/Pressbrake.Simulation.Geometry/SimulationSceneBuilder.cs) và [OpenGlScene3DControl.cs](../../repo-hmi/src/Pressbrake.Hmi.Avalonia/Rendering/OpenGlScene3DControl.cs) hiện hữu:
- **Gốc tọa độ `Origin O(0, 0, 0)`:** Đặt tại **Mép trái bàn máy ($Z = 0$), ngay giao tuyến giữa Đường Tâm Rãnh Cối V ($X = 0$) và Mặt Đỉnh Vai Cối ($Y = 0$)**. *(Lưu ý: Khi thay cối khác chiều cao `Die.HeightMm`, cao độ mặt đỉnh `Lower Bed` nằm tại $Y = -\text{Die.HeightMm} - H_{\text{crowning}}$, hoặc chọn gốc cố định theo mặt `Lower Bed` và tịnh tiến đỉnh cối lên $+H_{\text{die}}$).*
- **Ba trục không gian Descartes tay phải (`Right-Handed` hoặc ánh xạ chuẩn với Camera hiện hành):**
  - **Trục `World X` (`mm`, Trước $\rightarrow$ Sau):**
    - $X < 0$: Phía trước máy (nơi người vận hành đứng, tay đỡ tôn trước, cánh phôi trước `FrontFlange`).
    - $X = 0$: Mặt phẳng tâm chấn (`Bend Plane` đi qua mũi chày & đáy rãnh cối V).
    - $X > 0$: Phía sau máy (họng chữ C, khoang cữ sau; tọa độ trục CNC **`X`** = `+World X`).
  - **Trục `World Y` (`mm`, Dưới $\rightarrow$ Trên):**
    - $Y = 0$: Mặt phẳng đỉnh vai cối (`Die Top Plane`).
    - $Y > 0$: Hướng thẳng đứng lên trên (tọa độ mở dầm CNC **`Y / Y1 / Y2`** và chiều cao cữ CNC **`R`** đều chạy dọc `World Y`!).
  - **Trục `World Z` (`mm`, Trái $\rightarrow$ Phải khi đứng trước máy nhìn vào):**
    - $Z = 0$: Mép trái lòng bàn chấn (`Left Bed End`).
    - $Z = \text{BendingLengthMm} / 2$: Tâm đối xứng ngang của máy (vị trí vitme đơn `SingleScrewY`).
    - $Z = \text{BendingLengthMm}$: Mép phải lòng bàn chấn (`Right Bed End`). Tọa độ ngón cữ CNC **`Z1, Z2`** chạy trực tiếp trên trục `World Z`!

### 3.2 Sơ đồ Cây Phân Cấp Cha–Con (`Scene Graph Hierarchy`)

```mermaid
flowchart TD
    WORLD["WORLD_ROOT (Origin: Bed Left, Die V-Center, Die Top)"]

    WORLD --> STATIC_GRP["1. STATIC_MACHINE_BASE"]
    STATIC_GRP --> S1["E01: SideFrame_Left & SideFrame_Right (C-Frame / O-Frame)"]
    STATIC_GRP --> S2["E02: LowerBed_Beam & BaseFeet & RearTieBeams"]
    STATIC_GRP --> S3["E03: TopDriveBridge_Beam (Dầm cầu gánh vitme)"]
    STATIC_GRP --> S4["E04: LinearGuide_Rails_L_R (Ray trượt con lăn đứng)"]
    STATIC_GRP --> S5["E05: ScaleReference_CBrackets_L_R (chỉ bật khi WithLinearScale)"]
    STATIC_GRP --> S6["E22..E25: EnclosureHood, SideDoors, FrontSupportRail, PendantHMI, FootPedal"]

    WORLD --> DRIVETRAIN_GRP["2. TOP_DRIVETRAIN_GROUP (Single Y hoặc Dual Y1+Y2)"]
    DRIVETRAIN_GRP --> D1["E06: ServoMotor_Gearbox_Mount (1 giữa hoặc 2 hai bên)"]
    DRIVETRAIN_GRP --> D2["E07: DriverPulley (quay θ_m / i_gear) + TimingBelt + Idler"]
    DRIVETRAIN_GRP --> D3["E08: DrivenPulley + ThrustBearing_Housing + BallScrew_Shaft (quay θ_s)"]

    WORLD --> RAM_GRP["3. MOVING_RAM_ASSEMBLY (Tịnh tiến Y_center + Nghiêng θ_tilt từ Y1,Y2)"]
    RAM_GRP --> R1["E09: UpperBeam_Ram + GuideCarriages_4x + BallNut_Gimbal + Bellows"]
    RAM_GRP --> R2["E10: ScaleReader_Heads_L_R (chỉ bật khi WithLinearScale)"]
    RAM_GRP --> R3["E11: AopdLaser_Arms_TX_RX + LaserBeamVolume (chỉ bật khi AopdInstalled)"]
    RAM_GRP --> R4["E12: PunchClamps_Promecam_Array (Dãy kẹp chày trung gian)"]
    R4 --> R5["E13: SegmentedPunches_Active (Chày chấn theo biên dạng & trạm Z)"]

    WORLD --> BED_TOOL_GRP["4. LOWER_TOOLING_AND_CROWNING"]
    BED_TOOL_GRP --> B1["E14: CrowningTable_Body + CrowningActuator (Motor/Handwheel)"]
    B1 --> B2["E15: LowerDie_Segmented (Cối V / Multi-V)"]

    WORLD --> BG_X_GRP["5. BACKGAUGE_CHAIN (Chuỗi nối tiếp 4 bậc tự do)"]
    BG_X_GRP --> BG0["E16: Backgauge_FixedSideRails + X_ServoMotor + X_BallScrew"]
    BG0 --> BGX["E17: BG_X_Carriage (Translate +X = BackgaugeXMm)"]
    BGX --> BGR["E18: BG_R_Elevator + Z_TransverseBeam (Translate +Y = BackgaugeRMm)"]
    BGR --> BGZ1["E19: BG_Z1_Carriage + FingerStop_Left (Translate Z = FingerZ1Mm)"]
    BGR --> BGZ2["E20: BG_Z2_Carriage + FingerStop_Right (Translate Z = FingerZ2Mm)"]

    WORLD --> SHEET_GRP["6. WORKPIECE_ASSEMBLY"]
    SHEET_GRP --> W1["E21: SheetMetal_ArticulatedMesh (Tấm phôi phẳng + cung uốn α(t))"]
```

---

## 4. Danh mục Chi tiết 25 Phần tử 3D (`Master 3D Elements Catalog`)

Bảng dưới đây liệt kê đầy đủ **25 phần tử 3D (`E01` – `E25`)** cấu thành máy chấn điện servo tiêu chuẩn, phân loại theo **Mức ưu tiên triển khai (`Tier`)**, **Bậc tự do động học (`DOF`)**, **Vai trò va chạm (`Collision`)**, và **Tham số điều khiển trực tiếp từ `MachineSettings` / `BendStepDto`**:

| Mã | Tên Phần tử 3D (`3D Element`) | Số lượng | Phân tầng Ưu tiên | Bậc tự do / Biến đổi Động học (`Kinematic Transform`) | Kiểm tra Va chạm? | Nguồn Tham số Kích thước & Điều kiện Ẩn/Hiện trong Codebase |
| :--- | :--- | :--- | :--- | :--- | :---: | :--- |
| **`E01`** | **Vách khung hông Trái & Phải (`Side Housings C-Frame / O-Frame`)** | `2` | **MVP Cốt lõi (P1)** | Tĩnh (`Static`) | **CÓ** *(Throat & Inner Wall)* | Đặt tại $Z < 0$ và $Z > L_{\text{bed}}$; chiều sâu họng `ThroatDepthMm`, chiều cao theo `MaxDaylightMm + MaxStrokeMm`. |
| **`E02`** | **Dầm bàn dưới, Chân đế & Thanh giằng sau (`Lower Bed, Feet & Tie Beams`)** | `1 cụm` | **MVP Cốt lõi (P1)** | Tĩnh (`Static`) | **CÓ** *(Mặt trước/trên bàn)* | Dài suốt `BendingLengthMm` + bề dày 2 vách khung. |
| **`E03`** | **Dầm cầu đỡ truyền động đỉnh máy (`Top Drive Crown Bridge`)** | `1` | **MVP Cốt lõi (P1)** | Tĩnh (`Static`) | Không | Bắc ngang đỉnh `E01`, chịu lực phản hồi của 1 hoặc 2 vitme. |
| **`E04`** | **Cặp Ray trượt con lăn đứng (`Vertical Linear Roller Guide Rails`)** | `2` (hoặc `4`) | **Truyền động (P2)** | Tĩnh (`Static`) | Không | Gắn dọc mặt dẫn hướng của `E01` suốt hành trình `MaxStrokeMm`. |
| **`E05`** | **Giá đỡ chữ C tham chiếu & Thân thước quang (`Scale C-Brackets & Bodies`)** | `0` hoặc `2` | **Truyền động (P2)** | Tĩnh (`Static`, cách ly khung C) | Không | **Chỉ hiện khi `YFeedbackMode == WithLinearScale`**; đặt cách nhau `ScaleCenterDistanceMm`. |
| **`E06`** | **Động cơ AC Servo trục đứng + Phanh từ + Hộp số hành tinh (`Y Servo + Gearbox`)** | `1` hoặc `2` | **MVP Cốt lõi (P1)** | Tĩnh trên `Top Bridge` | Không | `RamTopology == SingleScrewY` $\rightarrow$ `1` cụm ở giữa; `DualScrewY1Y2` $\rightarrow$ `2` cụm cách nhau `ScrewCenterDistanceMm`. |
| **`E07`** | **Puly chủ động + Dây đai răng + Con lăn căng đai (`Driver Pulley + Timing Belt`)** | `1` hoặc `2` | **Truyền động (P2)** | Puly quay góc $\theta_{\text{out}} = \theta_m / i_{\text{gear}}$ | Không | Tỷ lệ bán kính `PulleyTeethMotor` : `PulleyTeethScrew` từ `AxisDrivetrainConfigDto`. |
| **`E08`** | **Puly bị dẫn + Ổ đỡ chặn `Thrust Bearing` + Trục Vitme Bi (`Driven Pulley + Ball Screw`)** | `1` hoặc `2` | **MVP Cốt lõi (P1)** | Quay quanh trục đứng $\theta_s = 2\pi \cdot \frac{\Delta Y}{p_{\text{screw}}}$ | Không | Bước xoắn `ScrewLeadUm`, đặt tại tâm hoặc cách nhau `ScrewCenterDistanceMm`. |
| **`E09`** | **Dầm trên động + 4 Con trượt + Đai ốc cầu tự lựa + Ruột gà chắn bụi (`Moving Ram + Nut + Bellows`)** | `1 cụm` | **MVP Cốt lõi (P1)** | Tịnh tiến $Y_c = \frac{Y_1+Y_2}{2}$ + Xoay nghiêng $\theta_{\text{tilt}} = \arctan\frac{Y_2-Y_1}{D_{\text{screws}}}$ | **CÓ** *(Mặt trước/sau dầm)* | Hành trình `MaxStrokeMm`, khoảng sáng `MaxDaylightMm`, giới hạn nghiêng `MaxAllowedTiltMm`; ruột gà co giãn theo $Y$. |
| **`E10`** | **Đầu đọc thước quang & Khớp cầu tự lựa (`Linear Scale Reader Carriages`)** | `0` hoặc `2` | **Truyền động (P2)** | Chạy theo `E09` tại $Y_1, Y_2$ | Không | **Chỉ hiện khi `YFeedbackMode == WithLinearScale`**. |
| **`E11`** | **Tay treo Laser bảo vệ `AOPD` + Chùm tia bảo vệ (`Lazersafe TX/RX & Beam`)** | `0` hoặc `1 bộ` | **An toàn (P2)** | Gắn hai đầu `E09`, di chuyển cùng dầm trên | Cảnh báo che tia | **Chỉ hiện khi `AopdLaserGuardInstalled == true`**. |
| **`E12`** | **Dãy Kẹp chày trung gian kiểu Âu (`Promecam Intermediate Punch Clamps`)** | Mảng theo `L_bed` | **MVP Cốt lõi (P1)** | Gắn dưới đáy `E09` | **CÓ** *(Rất quan trọng khi chấn hộp/cánh cao)* | Chia modul mỗi `150 mm` dọc `BendingLengthMm`. |
| **`E13`** | **Chày chấn phân đoạn (`Segmented Upper Punches`)** | `1..N` đoạn | **MVP Cốt lõi (P1)** | Gắn vào khe `13 mm` của `E12` | **CÓ** *(Biên dạng chính xác)* | Sinh từ `PunchDto` (`HeightMm`, `AngleDeg`, `RadiusMm`, biên dạng thẳng/cổ ngỗng + phân đoạn trạm `Z`). |
| **`E14`** | **Bàn bù võng nêm / Đế giữ cối + Cơ cấu chỉnh `Crowning` (`Crowning Table & Actuator`)** | `1 cụm` | **MVP Cốt lõi (P1)** | Thân tĩnh; mặt đỡ vồng parabol cực nhỏ theo `CrowningMm` | **CÓ** | Kênh `Crowning` `Enabled` $\rightarrow$ hiện Motor đầu bàn; `Unassigned` $\rightarrow$ hiện Tay quay cơ khí. |
| **`E15`** | **Cối chấn dưới (`Lower V-Die / Multi-V`)** | `1..N` đoạn | **MVP Cốt lõi (P1)** | Gắn trên `E14` | **CÓ** *(Vai cối & rãnh V)* | Sinh từ `DieDto` (`VOpeningMm`, `HeightMm`, `AngleDeg`, `RadiusMm`). |
| **`E16`** | **Khung đỡ ray trục `X` + Vitme & Servo trục `X` (`BG Fixed Frame & X-Drive`)** | `1 bộ` | **MVP Cốt lõi (P1)** | Tĩnh phía sau bàn dưới *(ẩn nếu tắt trục X)* | Không | Bật khi trục `X.Enabled == true` trong `MachineSettings`. |
| **`E17`** | **Xe trượt cầu ngang trục `X` (`Backgauge X-Carriage`)** | `1` | **MVP Cốt lõi (P1)** | Tịnh tiến $+X = \text{BackgaugeXMm}$ | **CÓ** | Chạy trong giới hạn `[SoftLimitMinMm, SoftLimitMaxMm]` của trục `X`. |
| **`E18`** | **Cụm nâng hạ trục `R` + Dầm ngang trục `Z` + Servo `R` (`BG R-Elevator & Z-Beam`)** | `1 cụm` | **MVP Cốt lõi (P1)** | Con của `E17`; tịnh tiến $+Y = \text{BackgaugeRMm}$ *(cố định nếu tắt trục R)* | **CÓ** *(Chống đụng cối/phôi)* | Bắc ngang suốt khổ làm việc sau cối; cao độ theo `BackgaugeRMm`. |
| **`E19`** | **Xe trượt + Mỏ cữ bậc Trái `Z1` (`BG Z1 Carriage & Multi-Step Finger`)** | `1` | **MVP Cốt lõi (P1)** | Con của `E18`; tịnh tiến $Z = \text{FingerZ1Mm}$ | **CÓ** *(Va chạm cối/chày/phôi)* | Nếu `Z1.Enabled == false`, giữ tại vị trí gá tay mặc định. |
| **`E20`** | **Xe trượt + Mỏ cữ bậc Phải `Z2` (`BG Z2 Carriage & Multi-Step Finger`)** | `1` | **MVP Cốt lõi (P1)** | Con của `E18`; tịnh tiến $Z = \text{FingerZ2Mm}$ | **CÓ** *(Va chạm cối/chày/phôi)* | Nếu `Z2.Enabled == false`, giữ tại vị trí gá tay mặc định. |
| **`E21`** | **Phôi tấm kim loại biến dạng nhiều bước (`Articulated Sheet Metal Workpiece`)** | `1..M` mặt phẳng + cung uốn | **MVP Cốt lõi (P1)** | Tịnh tiến định vị vào cữ + Gập bản lề dẻo theo $\alpha(t)$ | **CÓ** *(Tự va chạm & va chạm máy)* | Sinh từ `PartProgramDto` (`ThicknessMm`, `BendLengthMm`, chuỗi `Bends`, `ReverseOrientation`). |
| **`E22`** | **Tay đỡ phôi phía trước trên ray trượt (`Front Sheet Support Arms`)** | `2` tay + `1` ray | **Ngoại vi (P3)** | Trượt dọc trục $Z$ mặt trước bàn dưới | Tùy chọn | Giúp trực quan hóa đỡ phôi lớn phía người đứng máy. |
| **`E23`** | **Vỏ che nóc truyền động (`Top Sheet-Metal Drive Enclosure`)** | `1` | **Ngoại vi (P3)** | Tĩnh — **Hỗ trợ bật/tắt `Hide / X-Ray`** | Không | Cho phép làm mờ `Alpha = 0.2` hoặc ẩn hẳn để lộ cụm `Servo – Puly – Đai – Vitme` bên trong! |
| **`E24`** | **Cửa bảo vệ hông trong suốt & Rào sau (`Side Guard Doors & Rear Fence`)** | `2` hông + `1` sau | **Ngoại vi (P3)** | Có thể mở/đóng trạng thái Interlock; mặc định ẩn/mờ | Không | Phản ánh chuẩn an toàn `EN ISO 12622`. |
| **`E25`** | **Cần treo xoay màn hình `HMI Pendant` & Bàn đạp chân (`Pendant & Foot Switch`)** | `1` cần + `1` bàn đạp | **Ngoại vi (P3)** | Tĩnh / Xoay góc trưng bày | Không | Tăng tính nhận diện tổng thể máy hoàn chỉnh khi xoay góc nhìn toàn cảnh (`Full Machine Camera`). |

---

## 5. Phân tích Kỹ thuật để Tích hợp vào Viewport 3D Hiện hữu (`Avalonia + Silk.NET OpenGL`)

### 5.1 Nâng cấp Kiến trúc Dữ liệu Cảnh 3D (`Scene Graph` thay cho chỉ `ExtrudedMesh3DDto`)
Hiện tại `Mesh3DBufferBuilder.cs` chỉ nhận `ExtrudedMesh3DDto` (mặt cắt phẳng $XY$ đùn thẳng dọc trục $Z$) và gom tất cả thành **1 VBO tĩnh duy nhất** mỗi khi `RenderSceneRevision` đổi. Khi đưa đầy đủ máy chấn điện 3D vào:
1. **Bổ sung Kiểu Hình Học Đa Hướng & Khối Tròn Xoay (`Primitive / Mesh Archetypes`):**
   - Các chi tiết như **Puly, Trục Vitme, Động cơ Servo, Hộp số, Con lăn** là các khối trụ/vành khăn dọc trục $Y$ (`Lathe / Cylinder along Y`), không phải đùn dọc trục $Z$.
   - Các chi tiết như **Vách khung C (`E01`), Giá chữ C thước quang (`E05`), Tay đỡ trước (`E22`), Sườn cữ sau (`E16–E20`)** là các biên dạng 2D đùn theo bề dày trục $Z$ hoặc trục $X$.
2. **Tách `Static/Config Mesh Buffer` khỏi `Dynamic Frame Transforms` (Tối ưu 60 FPS & `0` GC Allocation):**
   - Hình học của 25 phần tử (`E01..E20, E22..E25`) **CHỈ phải sinh lại khi thay đổi `MachineSettings`, đổi Khuôn (`Punch/Die`) hoặc đổi Khổ Bàn**!
   - Trong suốt quá trình mô phỏng chuyển động `60 FPS` (`Y1, Y2, X, R, Z1, Z2` chạy liên tục), GPU **KHÔNG cần build lại VBO của thân máy** — chỉ cập nhật `Uniform mat4 uModel` cho từng nhóm nút động (`Moving Ram`, `Screws`, `Pulleys`, `BG_X`, `BG_R`, `BG_Z1`, `BG_Z2`) và chỉ cập nhật mesh động duy nhất của `E21 (Sheet Metal)` + co giãn `Bellows`!
   - Tổng ngân sách bộ nhớ: Toàn bộ 25 phần tử với độ mịn công nghiệp đẹp sắc nét chỉ khoảng **`12.000 – 25.000 triangles`** ($\approx \mathbf{1.2\text{–}2.5\text{ MB}}$ VRAM), nhỏ hơn **50 lần** giới hạn `128 MB` (`MaxGpuCacheBytes`) đã khóa trong `HmiAppBuilder`!

### 5.2 Hai Phương án Tạo Nguồn Hình Học 3D (`3D Asset Authoring Strategy`)

| Tiêu chí | Phương án 1: **100% Parametric Procedural CAD trong C#** *(Khuyến nghị làm cốt lõi)* | Phương án 2: **Lai (`Hybrid`): Khung/Khuôn Parametric C# + Phụ kiện chuẩn `glTF 2.0` nhúng sẵn** |
| :--- | :--- | :--- |
| **Cách thức hoạt động** | Xây dựng thư viện sinh lưới CSG/Extrude/Revolve/Chamfer sạch bằng C# ngay trong `Pressbrake.Simulation.Geometry` cho cả 25 phần tử dựa trực tiếp vào tham số `MachineSettings`. | Toàn bộ phần tử chịu kích thước động (`E01–E05, E08, E09, E12–E15, E17–E21`) sinh Parametric bằng C#; riêng các cụm chi tiết tiêu chuẩn kích thước cố định (`E06 Servo+Gearbox`, `E11 Lazersafe`, `E25 Foot Switch/Pendant`) nạp từ tệp `glTF 2.0 (.glb)` low-poly đóng gói nội bộ. |
| **Độ khớp với `Machine Settings`** | **Tuyệt đối 100%:** Đổi `BendingLengthMm` từ `1250` lên `3200 mm`, đổi `1 vitme` sang `2 vitme`, đổi `ScrewCenterDistanceMm`, đổi răng puly — toàn bộ máy co giãn đúng tỷ lệ kỹ thuật thật không bị méo (`non-uniform scale distortion` = 0!). | **Tuyệt đối 100%** ở khung và hành trình, đồng thời vỏ motor servo/cánh tản nhiệt/hộp đầu cáp trông giống ảnh render catalogue thương mại hơn nữa. |
| **Độ an toàn Phụ thuộc & Offline** | Không cần bất kỳ trình đọc file 3D bên ngoài nào, `0` rủi ro lỗi parse asset, cực nhẹ (`< 40 KB` mã nguồn). | Cần bộ đọc `.glb` tối giản có kiểm giới hạn kích thước nghiêm ngặt theo đúng quy tắc bảo mật `G38-R03`. |

### 5.3 Nâng cấp Giao diện Điều khiển Viewport 3D cho Mô phỏng Máy (`Camera Presets & Visibility Toggles`)
Để người vận hành cảm nhận rõ giá trị của mô phỏng 3D trên màn hình cảm ứng `1280×800`:
1. **4 Góc nhìn Camera Nhanh (`1-Tap Industrial Camera Presets`):**
   - `Front Operator`: Góc nhìn trực diện người đứng chấn.
   - `Iso 3/4 Machine` *(Mặc định 3D)*: Góc nhìn phối cảnh 3/4 thấy toàn bộ khung máy, cụm vitme-servo trên đỉnh và phôi.
   - `Side Tooling Cutaway`: Góc nhìn ngang họng chữ C xuyên qua vùng mũi chày – rãnh cối – ngón cữ sau (tương đương mặt cắt 2D nhưng có chiều sâu 3D).
   - `Rear Backgauge`: Góc nhìn từ phía sau kiểm tra thế đứng của 2 ngón cữ `Z1, Z2` trên mép phôi bất đối xứng.
2. **Công tắc Lớp Hiển thị (`Layer Visibility Toggles` — tuân thủ `G38-R04`):**
   - `Khung máy: Đầy đủ / Khung mờ X-Ray (Ghost) / Chỉ hiện Dao–Cối–Cữ–Phôi` *(giúp nhìn xuyên qua dầm cầu/vách hông khi kiểm tra góc hẹp)*.
   - `Hiển thị cụm truyền động Servo–Đai–Vitme` *(rất trực quan khi xem ở trang `Manual PB09` hoặc xem preview cấu hình từ `Machine Settings`)*.
