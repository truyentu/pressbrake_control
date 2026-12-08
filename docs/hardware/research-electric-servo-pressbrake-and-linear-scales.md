# Nghiên cứu Kỹ thuật: Máy Chấn Điện Servo (All-Electric Servo Press Brake), Thước Quang & Định hướng Kiến trúc `Machine Settings`

- **Ngày lập:** 2026-11-24
- **Nhánh làm việc:** `e6/smc606-iec-reference` (`hardware_authorized = false` — giai đoạn nghiên cứu & thiết kế kiến trúc trước khi chốt phần cứng `E6`)
- **Cấu hình cơ khí mục tiêu của dự án:**
  `AC Servo Motor` $\rightarrow$ `Hộp số giảm tốc (Gearbox)` $\rightarrow$ `Puly + Dây đai răng (Timing Belt)` $\rightarrow$ `Vitme tải nặng (Ball Screw / Roller Screw)`
  *(Hỗ trợ cả 2 biến thể khung máy: **1 vitme trung tâm (`Single Y`)** hoặc **2 vitme hai bên (`Dual Gantry Y1 + Y2`)**, điều khiển bởi **Leadshine `SMC606-IEC`**).*

---

## 1. Bức tranh công nghệ Máy Chấn Điện (Servo-Electric Press Brake) của các hãng trên thế giới

Khác với máy chấn thủy lực truyền thống (dùng bơm dầu, van tỷ lệ servo Y1/Y2 và xi lanh thủy lực), máy chấn điện thuần servo biến đổi trực tiếp điện năng thành lực ép cơ học, giúp tiết kiệm **50%–60% điện năng** (chỉ tiêu thụ dòng lớn trong vài trăm mili-giây ép thực sự), **không dùng dầu thủy lực** (loại bỏ trôi góc do nóng dầu buổi sáng) và đạt độ lặp lại vị trí rất cao (**$\pm 0.001\text{ mm} \sim \pm 0.005\text{ mm}$**).

### 1.1 Đối chiếu các kiến trúc truyền động thương mại tiêu biểu

| Hãng & Dòng máy | Cấu trúc truyền động chính | Giải lực chấn & Khổ chấn | Hành trình / Tốc độ (`Approach` / `Work` / `Return`) | Đặc điểm kỹ thuật rút ra cho dự án |
| :--- | :--- | :--- | :--- | :--- |
| **CoastOne** *(C-Series: C9, C12, C15; G-Series / Bull)* | **AC Servo + Đai/Khớp nối + Vitme bi (`Ball Screw`)**: C9 nhỏ (`850–900 mm`) dùng **1 vitme giữa**; C12/C15 dùng **2 vitme 2 bên (`Y1, Y2`)**; máy lớn dùng 3–4 vitme đồng bộ | `22T – 160T` (`850 mm – 4.000 mm`) | Stroke `200–280 mm`; `40–100` / `10` (tới `20`) / `100 mm/s`; lặp lại `±0.002 mm` | **Sát nhất với cấu hình của bạn:** chứng minh thực tế kiến trúc `1 vitme trung tâm` (máy mini `< 1 m`, `≤ 25–30T`) và `2 vitme 2 bên` (`≥ 1.2 m`, `35–100T+`). |
| **Amada** *(EG-4010 / EG-6013 DSP)* | **Dual Servo Power (DSP)**: 2 servo mỗi bên (tổng 4 servo) kéo cơ cấu truyền động tốc độ/lực kép | `40T – 67T` (`1.000 – 1.300 mm`) | Tiếp cận tới `220 mm/s`; độ phân giải tiến dầm `0.001 mm` (`1 µm`) | Tách bài toán tốc độ cao khi chạy không tải và moment lớn khi ép chậm. |
| **SafanDarley** *(E-Brake 35T–300T)* | **Servo + Hệ ròng rọc đa puly & đai dẹt sợi thép (Block-and-Tackle Pulley Belt)** + lò xo hồi dầm an toàn, khung O-Frame | `35T – 300T` (`1.250 – 4.100 mm`) | Lặp lại `±0.005 mm`; cho phép nghiêng dầm `Y1/Y2` `±2.5 mm` | Khung O-Frame giảm banh họng; có lò xo cơ khí kéo dầm lên khi mất điện. |
| **Prima Power** *(eP-0520 .. eP-2040)* & **Dener** *(DDM)* | **Dual Servo + Puly đai chịu kéo lõi thép** phân bố lực dọc dầm trên | `40T – 200T` (`1.530 – 4.100 mm`) | Stroke `120–310 mm`; `90–180` / `10–20` / `90–180 mm/s`; lặp lại `±0.005 mm` | Luôn khống chế tốc độ chấn làm việc mặc định `10 mm/s` (hoặc `20 mm/s` khi có laser AOPD). |
| **TRUMPF** *(TruBend Series 7000)* | **Servo-Electric Spindle / Torque Drive** tốc độ gia tốc cực cao cho chi tiết nhỏ | `36T – 50T` (`1.020 – 1.530 mm`) | Tối ưu chu kỳ ngắn, không trôi nhiệt dầu | Tích hợp chặt đo/bù đàn hồi thời gian thực. |

---

## 2. Đặc tính kỹ thuật & Nguyên lý hoạt động của AC Servo trong bài toán Máy Chấn Điện

Khảo sát các dòng AC Servo công nghiệp phổ biến hiện nay (**Inovance `SV660N / SV670`**, **Delta `ASDA-B3 / ASDA-A3`**, **Yaskawa `Sigma-7 / Sigma-X`**, **Leadshine `EL7-EC / L6E`**) cho thấy 6 đặc tính vật lý quyết định trực tiếp cách thiết kế phần mềm điều khiển và `Machine Settings`:

### 2.1 Đường đặc tính Moment – Tốc độ (`Rated Torque` vs `Peak Overload Torque`)
- Động cơ AC Servo có **2 vùng làm việc tách biệt**:
  1. **Vùng làm việc liên tục (`Continuous Duty Zone` — `100% Rated Torque`, thường tại `1500 / 2000 / 3000 rpm`):** Dùng cho pha chạy nhanh tiếp cận (`Approach`) và rút về (`Return`). Ở tốc độ cao trên tốc độ định mức, moment khả dụng suy giảm theo đường cong công suất không đổi ($P = \tau \cdot \omega$).
  2. **Vùng quá tải ngắn hạn (`Peak / Intermittent Zone` — `250% ~ 350% Rated Torque` trong `1 ~ 3 giây`):** Khi chày chạm tôn, tốc độ dầm giảm xuống rất thấp (`1–10 mm/s`, tương ứng motor quay chậm vài chục đến vài trăm `rpm`). Lúc này servo có thể bơm dòng $I_q$ gấp `2.5–3.0 lần` dòng định mức để tạo lực chấn lớn mà không cần chọn motor quá khổ.
- **Hệ quả thiết kế:** Khi quy hoạch thông số máy, phải phân biệt rõ **Lực chấn liên tục (`Continuous Tonnage` ở `100%–120%` moment định mức)** và **Lực chấn đỉnh ngắn hạn (`Max Peak Tonnage` ở `200%–250%` moment định mức, có giới hạn thời gian giữ đáy)**.

### 2.2 Giới hạn nhiệt tích lũy `$I^2t$` khi Ngâm Tải tại Đáy Chấn (`BDC Dwell`) — Khác biệt sống còn so với Thủy lực!
- Trên **máy thủy lực**, giữ áp suất 50 tấn ở đáy chấn (`Dwell Time = 2–5 s`) rất nhẹ nhàng nhờ van tràn/van tỷ lệ giữ dầu trong xi lanh.
- Trên **máy chấn điện vitme**, khi dầm dừng đứng im ở điểm chết dưới (`BDC`, $\omega = 0$) để khử đàn hồi tôn (`Springback Dwell`), **động cơ đứng yên nhưng phải cấp dòng tĩnh $I_q$ cực lớn liên tục trên cuộn dây chỉ tại 1 pha điện từ cố định** để chống lại lực bung của tấm tôn và độ căng khung máy!
- Mọi bộ Servo Drive đều chạy thuật toán bảo vệ nhiệt mô phỏng tích phân $\int (I / I_{\text{rated}})^2 \, dt$ (**`$I^2t$ Thermal Overload`**): nếu người vận hành cài lực ép sát trần quá tải mà đặt `Dwell Time` dài hoặc chấn liên tục chu kỳ ngắn không nghỉ, Drive sẽ ngắt báo lỗi quá tải nhiệt (ví dụ `AL.006` / `Er.620` / `OL`).
- **Hệ quả cho `Machine Settings`:** Bắt buộc có tham số **`Max Dwell Time at High Load`** (ví dụ giới hạn `0.5–2.0 s` khi tải `> 120% Rated Torque`) và ngưỡng cảnh báo tải nhiệt.

### 2.3 Phanh từ trục đứng (`24 VDC Holding Brake`) & Trình tự chống sụt dầm (`Anti-Drop Sequence`)
- Vì dầm trên nặng chịu trọng lực thẳng đứng và vitme bi có hiệu suất cao (`> 90%`, **tự trôi ngược — back-drivable!**), nếu mất điện hoặc ngắt `STO`/`SRVON` mà không có phanh cơ khí, trọng lượng dầm sẽ làm vitme tự quay ngược và **rơi dầm tự do xuống cối**!
- Mọi tài liệu hãng (Delta `ASDA-B3/A3`, Inovance `SV660N`, Yaskawa) đều quy định nghiêm ngặt:
  - Phanh từ 24V tích hợp đuôi motor **CHỈ là phanh giữ tĩnh (`Holding Brake` khi tốc độ = 0)**, tuyệt đối không dùng để hãm giảm tốc đang chạy (sẽ cháy má phanh sau vài lần dừng khẩn).
  - Phải cấu hình **Brake Timing Sequence** trong Drive (kết hợp đầu ra `BRK-OFF` của Drive đóng rơ-le phanh, không điều khiển phanh trễ qua PLC thông thường):
    - *Khi bật Servo:* Kích `SRVON` bơm dòng giữ dầm trước $\rightarrow$ chờ `Brake Release Delay (50–150 ms)` $\rightarrow$ mới nhả phanh.
    - *Khi tắt Servo:* Giữ dòng đứng yên $\rightarrow$ đóng phanh trước $\rightarrow$ chờ `Brake Engage Delay (100–200 ms)` $\rightarrow$ mới cắt dòng `SRVON`.
  - Một số dòng như Inovance `SV660N` hỗ trợ thêm **Dynamic Brake (ngắn mạch cuộn dây động cơ nội bộ)** khi lỗi/mất nguồn điều khiển để hãm ghì tốc độ rơi khẩn cấp.

### 2.4 Năng lượng đàn hồi xả ngược (`Decompression`) & Điện trở xả (`Regenerative Braking Resistor`)
- Khi ép ở tải lớn, khung máy, dây đai răng, hộp số và vitme tích trữ thế năng đàn hồi như một chiếc lò xo khổng lồ.
- Ngay khoảnh khắc hết thời gian giữ đáy (`Dwell`) và đảo chiều đi lên, lực đàn hồi bung ra đẩy ngược vitme quay cùng chiều đi lên, cộng thêm pha giảm tốc gắt từ tốc độ tiếp cận `150 mm/s` xuống tốc độ chấn `10 mm/s`: động cơ biến thành máy phát bơm năng lượng ngược về tụ `DC Bus` của Servo Drive.
- **Hệ quả:**
  1. Tủ điện bắt buộc tính chọn **Điện trở xả ngoài (`External Braking Resistor`)** đủ công suất đỉnh & công suất trung bình.
  2. Phần mềm bắt buộc có pha **Xả nén mượt (`Decompression Distance` + `Decompression Speed` theo đường cong S-curve)** trước khi rút nhanh (`Fast Return`), tránh tiếng nổ cơ khí (*"bang"*), tránh nhảy răng dây đai và tránh vọt áp `DC Bus Overvoltage`.

### 2.5 Khác biệt giữa giao tiếp **EtherCAT (`CiA 402` qua cổng `eth1`)** và **Xung `DB25` (`Pulse/Dir`)** trên `SMC606-IEC`

| Năng lực điều khiển cho Máy Chấn Điện | Giao tiếp **EtherCAT CoE (`eth1`, 1–2 ms)** | Giao tiếp **Xung vi sai `DB25` (`Axis_0..5`)** |
| :--- | :--- | :--- |
| **Đọc Lực Chấn Thực Tế (`Actual Tonnage`)** | ✅ Đọc trực tiếp PDO `6077h Torque Actual Value` (`0.1%` moment định mức) mỗi chu kỳ `1–2 ms` mà không tốn dây phụ. | ❌ Kênh xung mù thông tin moment! Phải lắp thêm module Analog `AD` đọc chân `MON (0..10V)` của từng Drive hoặc đọc RS485 chậm. |
| **Khống chế Lực Chấn Động (`Dynamic Tonnage Limit`)** | ✅ Ghi trực tiếp PDO `6072h Max Torque` / `60E0h` / `60E1h` theo từng bước chấn (bảo vệ khuôn mỏng, chống quá tải cơ khí, hỗ trợ ép chạm đáy `Bottoming`). | ❌ Không giới hạn được moment động theo từng góc chấn nếu không thêm module Analog `DA` xuất `T-REF (0..10V)` vào từng Drive. |
| **Encoder tuyệt đối nhiều vòng (`23-bit Multi-turn Abs`)** | ✅ Đọc thẳng vị trí tuyệt đối qua EtherCAT với **mọi hãng** (Inovance, Delta, Leadshine, Yaskawa, Panasonic). | ⚠️ Cổng xung `SMC606-IEC` (`Axis_AbsEncoderSet`) **chỉ hỗ trợ duy nhất Yaskawa SGDV đời cũ**; các hãng khác mất vị trí tuyệt đối khi tắt nguồn. |
| **Mã lỗi chi tiết của Drive (`Error Code`)** | ✅ Đọc trực tiếp mã lỗi chi tiết (`603Fh`, nhiệt độ, dòng `Iq`, trạng thái phanh) lên màn hình `Diagnostics / Logs` của HMI. | ⚠️ Chỉ có 1 chân nhị phân `ALM` (`Có lỗi / Không lỗi`), không biết lỗi quá dòng, quá áp hay đứt encoder. |
| **Độ tin cậy đấu dây tủ điện** | ✅ 1 sợi cáp mạng bọc kim `Cat5e/Cat6 STP` nối chuỗi Daisy-Chain. | ⚠️ Hàn cáp `DB25` nhiều sợi cho từng trục (`PUL±, DIR±, EA±, EB±, EZ±, SRVON, ALM, RESET...`). |

---

## 3. Phân tích Chuỗi Truyền Động của Bạn (`Servo → Hộp số → Puly Timing Belt → Vitme`)

### 3.1 Mô hình toán học động học & lực học (Nền tảng cho `Machine Settings`)

Gọi các thông số vật lý của **một nhánh truyền động trục đứng** (`Y` đơn hoặc từng bên `Y1`, `Y2`):
- $i_{\text{gear}} = \dfrac{N_{\text{gear,in}}}{N_{\text{gear,out}}}$: tỉ số truyền hộp số (ví dụ `5:1` hoặc `10:1`), hiệu suất $\eta_{\text{gear}} \approx 0.94\text{–}0.97$.
- $i_{\text{belt}} = \dfrac{Z_{\text{screw\_pulley}}}{Z_{\text{gear\_pulley}}}$: tỉ số răng puly bị dẫn (trên trục vitme) chia cho puly chủ động (trên đầu ra hộp số), hiệu suất $\eta_{\text{belt}} \approx 0.95\text{–}0.98$.
- $p_{\text{screw}}$ (`mm/vòng`): bước xoắn danh nghĩa của vitme (ví dụ `10 mm`, `16 mm`, `20 mm`), hiệu suất $\eta_{\text{screw}} \approx 0.90\text{–}0.95$.

Khi đó:
1. **Tỉ số giảm tốc tổng & Quãng đường dịch chuyển dầm trên mỗi vòng quay motor:**
   $$i_{\text{total}} = i_{\text{gear}} \cdot i_{\text{belt}}, \qquad \text{Lead}_{\text{eff}} = \frac{p_{\text{screw}}}{i_{\text{total}}} \quad [\text{mm / vòng motor}]$$
2. **Tốc độ dầm theo tốc độ quay motor $n_m$ (`rpm`):**
   $$v_{\text{ram}} = \frac{n_m}{60} \cdot \frac{p_{\text{screw}}}{i_{\text{total}}} \quad [\text{mm/s}]$$
3. **Lực ép dọc trục sinh ra trên 1 cây vitme theo moment motor $\tau_m$ (`N·m`):**
   $$F_{\text{screw}} = \frac{2\pi \cdot \tau_m \cdot i_{\text{total}} \cdot \eta_{\text{total}}}{p_{\text{screw}} \times 10^{-3}} \quad [\text{N}], \qquad \eta_{\text{total}} = \eta_{\text{gear}}\eta_{\text{belt}}\eta_{\text{screw}}$$

> **Ví dụ kiểm tra thực tế:** Motor Servo `3.0 kW` (`1500 rpm`, $\tau_{\text{rated}} = 19.1\text{ N}\cdot\text{m}$, $\tau_{\text{peak, 250\%}} = 47.7\text{ N}\cdot\text{m}$), qua hộp số hành tinh $i_{\text{gear}} = 5$, puly đai răng $i_{\text{belt}} = 2$ ($i_{\text{total}} = 10$), vitme bước $p_{\text{screw}} = 16\text{ mm}$, $\eta_{\text{total}} \approx 0.85$:
> - Tốc độ chạy nhanh ở `2500 rpm`: $v_{\text{ram}} = \frac{2500}{60} \times \frac{16}{10} \approx \mathbf{66.7\text{ mm/s}}$ (nếu $i_{\text{total}} = 6$ đạt **`111 mm/s`**).
> - Lực ép liên tục 1 vitme: $F_{\text{cont}} \approx \frac{2\pi \times 19.1 \times 10 \times 0.85}{0.016} \approx 63.7\text{ kN} \approx \mathbf{6.5\text{ tấn/vitme}}$.
> - Lực ép đỉnh (`250%`) 1 vitme: $F_{\text{peak}} \approx 159\text{ kN} \approx \mathbf{16.2\text{ tấn/vitme}}$ $\Rightarrow$ Máy **2 vitme (`Y1 + Y2`)** đạt khoảng **`32 tấn`**!

### 3.2 Đặc thù cơ học của 2 biến thể `1 Vitme giữa` vs `2 Vitme 2 bên`

| Tiêu chí | Cấu hình A: **1 Vitme ở giữa (`Single Axis Y`)** | Cấu hình B: **2 Vitme 2 bên (`Dual Gantry Y1 + Y2`)** |
| :--- | :--- | :--- |
| **Phạm vi máy phù hợp** | Máy chấn mini/compact (khổ chấn `≤ 800–1.000 mm`, lực chấn `≤ 15–30 tấn`). | Máy chấn công nghiệp tiêu chuẩn (khổ `1.000 – 3.200+ mm`, lực chấn `30 – 135+ tấn`). |
| **Khả năng chịu chấn lệch tâm (`Off-Center Bending`)** | ⚠️ **Rất nhạy cảm!** Khi đặt phôi lệch sang trái/phải, phản lực chấn tạo moment lật đổ dồn toàn bộ vào 2 ray trượt dẫn hướng (`Linear Guides`) và bẻ ngang đai ốc vitme $\rightarrow$ gây kẹt, mòn lệch ray và sai góc trái/phải. | ✅ **Rất tốt:** Mỗi bên `Y1` và `Y2` gánh tỷ lệ tải tương ứng vị trí đặt phôi (ví dụ chấn bên trái thì `Y1` gánh 75% tải, `Y2` giữ 25% tải để giữ dầm song song tuyệt đối theo 2 thước quang). |
| **Bù góc trái/phải & Chấn côn (`Y1/Y2 Offset & Tilt`)** | ❌ Không thể chỉnh riêng góc trái/phải bằng phần mềm (phải căn chêm cối cơ khí); trên UI `PB01/PB02` dùng profile `Single Y`. | ✅ Cho phép vi chỉnh độc lập `Y1` và `Y2` tới `0.01 mm` ngay trên màn hình vận hành (đúng thiết kế `Y1 / Y2` đã duyệt trong `PB01..PB04`) và cho phép chấn nghiêng dầm trong giới hạn an toàn (`Max Tilt`). |
| **Rủi ro cơ khí khi lỗi điều khiển** | Thấp hơn (không có hiện tượng 2 motor vặn xoắn khung). | ⚠️ **Rủi ro vặn gãy khung (`Gantry Racking`):** Nếu 1 bên lỗi driver, đứt/nhảy răng dây đai hoặc chạm cữ mà bên kia vẫn chạy $\rightarrow$ **bắt buộc phải có bảo vệ chéo phần mềm + phần cứng (`Max Skew Trip`)** ngắt đồng thời cả 2 trục! |

### 3.3 Các điểm yếu vật lý của chuỗi `Hộp số + Timing Belt + Vitme` cần lưu ý khi thiết kế điều khiển
1. **Độ giãn đàn hồi của dây đai răng dưới tải lớn (`Belt Compliance`):** Dù dùng đai PU lõi thép bản rộng (`HTD 8M/14M`, `RPP`, `AT10/AT20`), dưới tải hàng chục kN, nhánh căng của đai vẫn giãn đàn hồi + lún sườn răng đáng kể, tạo ra **sai lệch vị trí phụ thuộc lực ép** và **độ trễ pha cơ học** giữa trục motor với trục vitme.
2. **Nguy cơ nhảy răng đai (`Belt Tooth Jump`):** Nếu căng đai (`Belt Pretension`) không đủ hoặc xả nén đáy chấn quá đột ngột, đai nhảy 1 răng sẽ làm lệch gốc cơ khí hàng mili-mét ngay lập tức! Nếu chỉ dùng encoder motor thì máy sẽ chấn sai sâu/cạn nguy hiểm ở nhát tiếp theo; nếu có **thước quang gắn dầm**, PLC phát hiện ngay độ lệch giữa `Pos_Motor` và `Pos_LinearScale` (`Mechanical Slip Detection`!) để dừng máy báo lỗi bảo trì!
3. **Bôi trơn điểm chết dưới của Vitme (`Short-Stroke Lubrication Starvation`):** Máy chấn lặp đi lặp lại vùng ép nặng chỉ trong vài mili-mét cuối hành trình (`BDC`). Nếu không có chu trình trả dầm đủ hành trình định kỳ hoặc bơm mỡ tự động theo số nhát chấn, màng dầu trong rãnh bi tại điểm BDC bị ép khô gây tróc rỗ (`spalling`) vitme rất nhanh.

---

## 4. Thước Quang (`Linear Scale`) Hoạt Động Ra Sao Trên Máy Chấn?

Đây là câu hỏi cốt lõi nhất để hiểu tại sao mọi máy chấn CNC chính xác (cả thủy lực lẫn điện servo) đều dùng thước quang chuyên dụng như **Givi Misure (`GVS 200 / GVS 202 S / PBS-HR`)** hoặc **Heidenhain (`LS 487 / LS 187`)** thay vì tin vào encoder của động cơ.

### 4.1 Bốn sai số mà Encoder 23-bit trên đuôi Servo hoàn toàn "MÙ" (không nhìn thấy!)
Encoder gắn ở đuôi động cơ chỉ đo góc quay trục rotor $\theta_{\text{motor}}$. Giữa rotor và khe hở thật giữa **Mũi Chày (Punch Tip)** với **Mặt Cối (Die Bed)** tồn tại **4 nguồn biến dạng nối tiếp**:
1. **Độ rơ & xoắn đàn hồi hộp số** ($\Delta x_{\text{gear}}$).
2. **Độ giãn dây đai răng & biến dạng puly dưới lực ép** ($\Delta x_{\text{belt}}$ — tăng tỷ lệ thuận với lực chấn!).
3. **Độ nén dọc trục của thân vitme, độ lún ổ bi đỡ chặn góc (`Angular Contact Support Bearings`) & giãn nở nhiệt vitme** ($\Delta x_{\text{screw}} \approx 11.7\,\mu\text{m/m/}^\circ\text{C}$ khi vitme ấm lên trong ca làm việc).
4. **Độ banh họng khung chữ C (`C-Frame Throat Deflection / Yawning` — $\Delta x_{\text{frame}}$):** Khi ép 30–100 tấn, hai vách hông chữ C của máy bị lực phản hồi kéo giãn và mở ngoác ra (`0.2 mm` đến `1.5 mm`), đẩy cụm dầm trên nhô cao lên so với bàn cối dưới!

👉 **Tổng sai số cộng dồn dưới tải có thể lên tới `0.3 mm – 1.5 mm`** (tương đương sai lệch góc chấn **`2° – 8°`** trên cối V nhỏ!), dù trên màn hình Servo Drive báo sai số bám vị trí của motor = **`0 xung`**!

### 4.2 Bí quyết gá đặt cơ khí của Thước Quang Máy Chấn: **Khung Tham Chiếu Độc Lập Cách Ly Biến Dạng (`Deflection-Compensated Reference Mounting`)**
Nếu bắt vít cứng thân thước quang dọc theo vách hông khung chữ C:
- Khi khung C banh ra, thân thước quang bị kéo giãn và uốn cong theo khung $\rightarrow$ vừa đo sai chiều sâu thực, vừa hỏng thanh kính quang học!

Do đó, trên máy chấn chuẩn công nghiệp, thước quang `Y1` (trái) và `Y2` (phải) được lắp theo nguyên lý **Đo Trực Tiếp Khe Hở Dầm Trên – Bàn Dưới**:
1. **Thanh giá đỡ tham chiếu phụ (`Reference Arm / Auxiliary C-Bracket`):** Một khung/thanh thép phụ đặt song song bên cạnh họng khung C, nhưng **chân dưới bắt cố định đúng tại cao độ bàn gá cối dưới (`Lower Bed`)**, còn phần thân trên thả tự do (hoàn toàn **không chịu một Newton lực chấn nào**!). Thân thước quang gắn trên thanh tham chiếu không chịu tải này (hoặc treo qua khớp bản lề đàn hồi).
2. **Đầu đọc tự lựa có khớp cầu/lò xo (`Self-Aligned Sliding Carriage + Ball/Wire Joint` như dòng Givi Misure `GVS`):** Đầu đọc gắn vào dầm trên (`Upper Ram`) qua cơ cấu khớp cầu/khớp kép cho phép hấp thụ độ nghiêng góc nhỏ và chuyển động ngang khi họng khung C banh ra mà chỉ truyền đúng thành phần dịch chuyển thẳng đứng $Y$ vào con trượt quang học.
3. **Kết quả vật lý kỳ diệu:** Dù dây đai giãn `0.4 mm`, vitme nóng giãn `0.1 mm` và khung chữ C banh ra `0.6 mm`, thước quang vẫn báo chính xác tọa độ thực của dầm trên so với mặt bàn cối dưới tới từng **`1 µm` hoặc `5 µm`**, giúp bộ điều khiển tự động đẩy thêm số vòng quay motor tương ứng để mũi chày xuống **đúng chiều sâu mục tiêu tuyệt đối**!

### 4.3 Tín hiệu điện & Quy trình Tìm Gốc (`Reference Mark Homing`) của Thước Quang
- **Chuẩn tín hiệu phổ biến nhất trên máy chấn:** Xung vuông vi sai **`TTL RS-422 Line Driver (5 VDC)`** gồm 6 dây tín hiệu chống nhiễu: **`A+, A-, B+, B-, Z+ (I0+), Z- (I0-)`**.
- **Độ phân giải sau giải mã `4×` (`AB Quadrature`):** Thường chọn **`0.005 mm` (`5 µm`)** hoặc **`0.001 mm` (`1 µm`)**.
  - Kiểm chứng tốc độ đếm với `SMC606-IEC` (tối đa **`4 MHz`** mỗi kênh encoder FPGA): Ở tốc độ dầm cực đại `200 mm/s` với thước `1 µm`, tần số xung là $200\,\text{mm/s} / 0.001\,\text{mm} = 200\,\text{kHz}$ (chỉ bằng **5%** trần `4 MHz` của `SMC606-IEC` — cực kỳ dư dả!).
- **Cơ chế lấy gốc `Y1 / Y2 Reference` khi mở máy:**
  - Vì thước quang phổ biến là loại tương đối (`Incremental`), khi mới bật điện máy chưa biết tọa độ tuyệt đối.
  - Trên thước Givi Misure / Heidenhain có **Vạch gốc `Z` (`Reference Index I0`)** đặt gần điểm trên cùng (hoặc vạch gốc mã hóa khoảng cách `Distance-Coded Reference Marks` chỉ cần nhích `10–20 mm` là biết vị trí tuyệt đối).
  - Khi bấm **Start Homing / Index Search**: Dầm đi lên chậm qua công tắc giới hạn gốc `ORG` $\rightarrow$ mạch chốt phần cứng tốc độ cao (**`EzLatch`** trên FPGA của `SMC606-IEC` hoặc `Touch Probe` trên Servo Drive) bắt chính xác sườn xung `Z` của từng bên `Y1` và `Y2` với sai số `≤ 1 xung (1–5 µm)` $\rightarrow$ nạp tọa độ chuẩn **`Y1_Ref_Position`** và **`Y2_Ref_Position`** đã hiệu chuẩn cơ khí từ `Machine Settings` $\rightarrow$ khóa song song 2 trục!

### 4.4 Bẫy Dao Động Cộng Hưởng & Kiến trúc **Vòng Kín Lai (`Dual-Feedback Hybrid Loop`)**
> **CẢNH BÁO KỸ THUẬT RẤT QUAN TRỌNG:** Với hệ truyền động có **`Hộp số + Puly Dây Đai Răng + Vitme`**, **TUYỆT ĐỐI KHÔNG** đóng vòng tốc độ/vị trí đơn thuần chỉ bằng thước quang mà bỏ qua encoder motor!

- **Lý do:** Giữa motor và thước quang tồn tại độ đàn hồi của dây đai + khe hở hộp số (`Non-collocated flexible coupling`). Nếu bộ điều khiển nhìn thước quang thấy thiếu `0.02 mm` rồi thúc mạnh tốc độ motor, dây đai căng ra tích năng lượng rồi búng dầm vọt lố qua điểm đích $\rightarrow$ hệ thống đảo chiều kéo lại $\rightarrow$ dầm **rung bần bật (`Limit-Cycle Hunting`)** ở đáy chấn, nóng motor và hỏng bề mặt chi tiết!
- **Giải pháp chuẩn công nghiệp — Phản Hồi Kép (`Dual-Loop Control`):**
  1. **Vòng trong tốc độ cao (`Inner Current + Velocity Loop` ở `3–4.5 kHz`):** Luôn bám theo **Encoder quay 23-bit trên đuôi Servo Motor** để giữ động cơ cứng vững, êm tuyệt đối và lọc cộng hưởng dây đai.
  2. **Vòng ngoài vị trí chính xác (`Outer Position & Deflection Compensation Loop`):** Dùng **Thước quang `Y1, Y2`** để triệt tiêu toàn bộ độ giãn đai, rơ hộp số và độ banh khung C. Có **2 phương án tích hợp thực tế trên `SMC606-IEC`**:
     - **Phương án L1 — Đấu Thước Quang thẳng vào cổng Full-Closed (`CN2`) của Servo Drive cao cấp** *(ví dụ Delta `ASDA-A3-E`, Inovance `SV670N`, Yaskawa `Sigma-7`)*: Drive có sẵn bộ lọc lai phần cứng (`Hybrid Dual-Feedback Filter`) trộn 2 encoder ở chu kỳ micro-giây và giao tiếp `EtherCAT` với `SMC606-IEC`. *(Tốt nhất cho độ êm ở tải nặng, nhưng giá Drive cao hơn dòng phổ thông).*
     - **Phương án L2 — Đấu Thước Quang `RS-422 ABZ` thẳng vào cổng Encoder FPGA của `SMC606-IEC` (`Axis_Encoder[0..1]` + `EzLatch`) + Dùng Servo EtherCAT tiêu chuẩn** *(ví dụ Inovance `SV660N`, Delta `ASDA-B3-E`, Leadshine `EL7-EC`)*: Servo đóng vòng cứng theo encoder motor; `SMC606-IEC` đọc trực tiếp 2 thước quang mỗi `1–2 ms` để:
       - Thực hiện bù vị trí vòng ngoài có giới hạn băng thông (`Outer-Loop Position Trim` qua `MC_MoveSuperImposed` / bù setpoint êm, không gây tự kích dây đai);
       - Giám sát **Trượt đai / Gãy cơ khí (`|Pos_Motor_Scaled - Pos_LinearScale| > MaxComplianceWindow`)**;
       - Giám sát **Lệch chéo cứng dầm `Y1–Y2` (`|Scale_Y1 - Scale_Y2| > MaxSkew`)** độc lập với Drive!

---

## 5. Đề xuất Phân Nhóm Kiến Trúc `Machine Settings` (OEM Parameters) cho Máy Chấn Điện của Bạn

Từ toàn bộ nguyên lý vật lý trên và đối chiếu với chuẩn tham số máy của `Delem` / `Cybelec` / `ESA` (nhưng loại bỏ hoàn toàn các tham số van dầu thủy lực `Dither / Valve Overlap / Pressure DAC` không cần thiết, thay bằng các tham số đặc thù **Truyền động Servo – Đai – Vitme – Thước quang**), trang `Parameters -> Machine Settings` (cấp quyền `Service / OEM`, tuân thủ hợp đồng giao dịch 2 pha + `STOPPED` gate của `PARAMETERS-QUIT-B01`) nên được tổ chức thành **7 nhóm rõ ràng**:

### Nhóm 1 — Cấu hình Khung Máy & Topology Trục (`Machine Topology & Geometry`)
- `RamDriveTopology`: `SINGLE_CENTRAL_SCREW (Y)` | `DUAL_SIDE_SCREWS (Y1_Y2)` *(quyết định bật/ẩn các tham số đồng bộ `Y2` trên toàn hệ thống)*.
- `BendingLengthMm`: Chiều dài bàn chấn danh nghĩa (`mm`).
- `DistanceBetweenScrewsMm` & `DistanceBetweenScalesMm`: Khoảng cách tâm 2 vitme và tâm 2 thước quang (`mm` — dùng để quy đổi góc nghiêng dầm `Tilt` và tính phân bố tải chấn lệch tâm!).
- `MaxDaylightMm` (Khoảng sáng mở tối đa bàn–dầm khi không lắp dao cối), `MaxStrokeMm` (Hành trình tối đa trục `Y`), `ThroatDepthMm` (Độ sâu họng khung C).
- `BackgaugeTopology`: Số trục cử sau kích hoạt (`NONE`, `X`, `X_R`, `X_R_Z1_Z2`).
- `CrowningType`: `NONE` | `MANUAL_HANDWHEEL` | `CNC_MOTORIZED_AXIS` (trục nêm bù võng bàn dưới).

### Nhóm 2 — Chuỗi Truyền Động Động Học từng Trục (`Axis Kinematics & Drivetrain` cho `Y / Y1 / Y2 / X / R / Z / Crowning`)
- `DriveBusType`: `ETHERCAT_CIA402` | `PULSE_DIR_DB25`.
- `MotorEncoderPulsesPerRev` (hoặc `GearElectronicNum / Denom` quy đổi về đơn vị người dùng).
- **Khai báo tường minh 3 khâu cơ khí** *(để kỹ sư lắp máy nhập đúng con số cơ khí thực tế trên bản vẽ thay vì tự bấm máy tính nhẩm ra số lẻ dễ sai!)*:
  - `GearboxRatioNum` / `GearboxRatioDenom` (ví dụ `5` / `1` hoặc `7` / `1`).
  - `PulleyTeethMotorSide` ($Z_1$, ví dụ `24` răng) & `PulleyTeethScrewSide` ($Z_2$, ví dụ `48` răng).
  - `ScrewLeadMm` ($p_{\text{screw}}$, ví dụ `16.000 mm/rev`).
  - $\Rightarrow$ Hệ thống **tự động tính và hiển thị Read-Only**: `EffectiveLeadMmPerMotorRev`, `PulsesPerMm`, và `MaxRamSpeedAtRatedRpm` để kỹ sư kiểm tra chéo ngay lập tức!
- `MotorDirectionInvert` (`Normal / Inverted`), `BacklashCompMm` *(chỉ áp dụng cho trục cử sau `X, R, Z` không có thước quang)*.

### Nhóm 3 — Thước Quang & Chuẩn Hóa Điểm Gốc (`Linear Scale & Reference Calibration`)
- `YFeedbackMode`:
  1. `MOTOR_ENCODER_ONLY` *(dành cho cấu hình máy nhỏ không lắp thước quang — dùng kèm hệ số bù giãn đàn hồi `ComplianceMmPerTon`)*;
  2. `SMC606_FPGA_OUTER_SCALE` *(thước quang về thẳng `SMC606-IEC`)*;
  3. `SERVO_DRIVE_FULL_CLOSED` *(thước quang về cổng `CN2` của Servo Drive)*.
- `ScaleResolutionUm`: Độ phân giải sau `4×` (`1.0 µm`, `5.0 µm`, `0.5 µm`, `10.0 µm`) & `ScaleDirectionInvert`.
- `ScaleIndexType`: `SINGLE_Z_MARK` | `DISTANCE_CODED_Z` | `NO_Z_HOME_SWITCH_ONLY`.
- `Y1ReferencePositionMm` & `Y2ReferencePositionMm`: Giá trị tọa độ tuyệt đối nạp vào bộ đếm ngay tại vạch gốc `Z` *(được hiệu chuẩn thực tế bằng quy trình đặt khối căn chuẩn song song / đồng hồ so giữa dầm trên và bàn dưới)*.
- `MaxMotorToScaleSlipMm`: Ngưỡng sai lệch tối đa cho phép giữa hành trình tính từ vòng quay motor và hành trình đọc từ thước quang (ví dụ `1.80 mm` bao gồm giãn đai + banh khung cực đại; vượt ngưỡng này = **đứt đai / nhảy răng puly / tuột khớp nối** $\rightarrow$ ngắt khẩn cấp!).

### Nhóm 4 — Đặc Tính Servo, Hiệu Chuẩn Lực Chấn (`Tonnage`), Nhiệt `$I^2t$` & Phanh Từ
- `MotorRatedSpeedRpm`, `MotorMaxSpeedRpm`, `MotorRatedTorqueNm`, `MotorPeakTorqueLimitPercent` (`100%..300%`).
- `DrivetrainEfficiencyFactor` ($\eta_{\text{total}}$, mặc định lý thuyết `0.85`, cho phép hiệu chuẩn lại bằng đồng hồ đo lực ép `Load Cell / Pressure Gauge` thực tế theo bảng đa điểm `Torque % ↔ Tonnage kN`!).
- `MaxMachineTonnageKn` (Trần lực chấn cơ khí toàn máy) & `MaxSingleScrewTonnageKn` (Trần lực trên 1 bên vitme `Y1` hoặc `Y2` để bảo vệ khi chấn lệch tâm).
- `HighLoadDwellThresholdPercent` & `MaxHighLoadDwellSec`: Giới hạn thời gian ngâm tải đáy BDC khi moment vượt ngưỡng định mức (bảo vệ cháy motor/lỗi `$I^2t$`).
- `DecompressionDistanceMm` (ví dụ `0.30 – 2.00 mm`) & `DecompressionSpeedMmPerSec` (ví dụ `2.0 – 8.0 mm/s`): Quãng đường và tốc độ xả thế năng đàn hồi của khung + dây đai trước khi rút nhanh.
- `VerticalBrakeReleaseDelayMs` & `VerticalBrakeEngageDelayMs`: Thông số đối chiếu/đồng bộ trình tự phanh từ trục đứng.

### Nhóm 5 — Quỹ Đạo Chu Trình Chấn & Tốc Độ An Toàn (`Bend Motion Profile & ISO 12622 Speeds`)
- `FastApproachSpeedMaxMmS` (Tốc độ lao xuống nhanh tối đa).
- `DefaultMuteOffsetAboveSheetMm` (Khoảng cách **Điểm Đổi Tốc / Mute Point** phía trên bề mặt phôi, thường `2.0 – 6.0 mm`).
- `MaxWorkingSpeedNoAopdMmS` (**Khóa cứng `≤ 10.0 mm/s`** theo tiêu chuẩn an toàn máy chấn quốc tế `EN ISO 12622` khi không có laser bảo vệ ngón tay `AOPD`!) & `MaxWorkingSpeedWithAopdMmS` (ví dụ `10.0 – 20.0 mm/s` khi có tín hiệu `AOPD Mute OK`).
- `FastReturnSpeedMaxMmS`, `JogSpeedSlowMmS`, `JogSpeedFastMmS`, `HomingSpeedFastMmS`, `HomingSpeedCreepMmS`.
- `RamAccMmS2`, `RamDecMmS2`, `EmergencyStopDecMmS2`, `SCurveJerkTimeMs`.

### Nhóm 6 — Đồng Bộ Song Song `Y1–Y2` & Giới Hạn Bảo Vệ Cơ Khí (`Gantry Sync & Safety Limits`)
- `SoftwareLimitMinMm` (Chống đâm sập khuôn quá hành trình dưới) & `SoftwareLimitMaxMm` (Điểm dừng trên `TDC`).
- `InPositionWindowMm` (Cửa sổ xác nhận đã tới đích BDC theo thước quang, ví dụ `±0.010 mm`).
- *(Khi `DUAL_SIDE_SCREWS`)*:
  - `MaxAllowedProgramTiltMm`: Độ nghiêng dầm tối đa cho phép người vận hành nhập khi chấn côn (ví dụ `±1.50 mm` hoặc `±2.50 mm`, tùy khe hở khớp tự lựa của dẫn hướng và đai ốc vitme!).
  - `DynamicSkewWarningMm` (ví dụ `0.30 mm` $\rightarrow$ giảm tốc / giữ đồng bộ) & **`CriticalSkewTripMm`** (ví dụ `1.00 mm` $\rightarrow$ PLC thực thi ngay lập tức `MC_GearOut` + `MC_Stop` cả `Y1` lẫn `Y2` + cắt `SRVON` theo chuỗi an toàn để không vặn cong vitme!).
- Cực tính phần cứng `EL+`, `EL-`, `ORG`, `ALM` cho từng trục trên `SMC606-IEC`.

### Nhóm 7 — Thiết Bị Phụ Trợ, I/O Chuẩn Máy Chấn & Bảo Trì Vitme (`Auxiliaries & Preventive Maintenance`)
- Cấu hình logic bàn đạp chân (`FootSwitchDown`, `FootSwitchUp`, `TwoHandOrFootMode`), Laser bảo vệ (`AOPD Installed / Muting Inputs`), khóa cửa hông/sau (`Side/Rear Interlock`).
- **Bộ đếm Bôi Trơn & Hành Trình Rửa Mỡ Tự Động cho Vitme (`Screw Lubrication & Full-Stroke Wipe Cycle`)**:
  - Sau mỗi $N$ chu kỳ chấn ngắn liên tục (ví dụ `200–500` nhát chấn chỉ nhấp ở BDC), nhắc hoặc tự động chạy 1 hành trình mở hết `TDC` và kích bơm mỡ tự động trong `T` giây để phủ lại màng mỡ vào rãnh bi chịu tải nặng!

---

## 6. Nguồn tham khảo đối chiếu
1. **CoastOne Oy** — *Servo-Electric Press Brakes (`C-Series` C9/C12/C15, `G-Series`, `Bull-Series`) Technical Specifications* (Direct ball-screw single/multi-screw architecture, `±0.002 mm` repeatability).
2. **SafanDarley** — *E-Brake 35T–300T Ultra / Dual Drive Specifications* & **Prima Power** — *eP-Series (`eP-0520..eP-2040`) Technical Data* & **Amada** — *EG-Series DSP*.
3. **Givi Misure** — *Optical Linear Scales `GVS 200 / GVS 202 S` & `PBS-HR` for Synchronized Press Brakes* (RS-422 TTL differential `A/B/I0`, `0.1–10 µm` resolution, self-aligning carriage & deflection-decoupled mounting joints) & **Heidenhain** — *Sealed Linear Encoders `LS 487 / LS 187`*.
4. **Inovance (`SV660N / SV670`)**, **Delta (`ASDA-B3 / ASDA-A3`)**, **Yaskawa (`Sigma-7`)**, **Leadshine (`EL7-EC`)** — *Hardware & CiA 402 Motion Control Manuals* (Rated vs `250%–350%` peak torque, `$I^2t$` stall thermal protection, vertical axis holding brake timing, full-closed dual-feedback hybrid control).
5. **Delem (`DA-66T`) / Cybelec / ESA (`S600/S800`)** — *Press Brake Axis Synchronization, Mute/CSP Point, Decompression & Tonnage Calibration Principles*, đối chiếu trực tiếp với [smc606-iec-capability-playbook.md](smc606-iec-capability-playbook.md) và [SPEC.md](../approved/PARAMETERS-QUIT/B01/SPEC.md).
