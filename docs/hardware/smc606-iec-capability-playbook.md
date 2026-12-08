# Leadshine SMC606-IEC — Capability Playbook & Engineering Reference

> **Mục đích tài liệu:** Tài liệu chuẩn hóa năng lực thực tế của bộ điều khiển chuyển động **Leadshine SMC606-IEC** (nền tảng ARM/Linux + FPGA + CODESYS V3.5 / SMC IEC Studio), được tổng hợp và kiểm chứng chéo từ **6/6 tài liệu PDF chính hãng IEC**, **tài liệu đối chiếu SMC606-BAS (`LTSMC.dll`)** và **toàn bộ 73/73 project ví dụ chính hãng** trong `SMC600_IEC_Exported/`.
>
> **Cách dùng cho AI ở các phiên thiết kế mới:** Đính kèm file này ngay từ đầu phiên để đánh giá nhanh **Go / No-Go**, chọn kiến trúc (**SMC606-IEC thuần / SMC606-BAS / Hybrid PC + SMC606-IEC**), nắm đúng **boilerplate bắt buộc, bẫy thư viện Leadshine (kể cả lỗi chính tả tên pin)**, và dùng **Mục 5 (Index)** để biết cần đính kèm thêm PDF/project mẫu nào cho từng phân hệ chuyên sâu.

---

## 1. Đánh giá khả thi nhanh (Go / No-Go Matrix) & Giới hạn cứng phần cứng

### 1.1 Thông số phần cứng đã kiểm chứng (SMC606-IEC vs SMC604 / SMC604A)

*(Nguồn: SMC600 IEC User Manual V2.0 Table 1-1 pp.15–16, Programming Manual V2.1, Studio User Manual V2.1)*

| Hạng mục | SMC606-IEC (Trọng tâm) | Ghi chú / Khác biệt SMC604 & SMC604A |
| :--- | :--- | :--- |
| **CPU / OS / Runtime** | ARM 1 GHz, Linux OS, CODESYS V3.5 SoftMotion (`Target 3.5.7.0`, ID `109D 0002`) | IDE: SMC IEC Studio V2.x / V3.5 (tương thích CODESYS 3.5.5 / 3.5.9.50) |
| **Bộ nhớ** | **128 MB RAM**, **64 MB Flash**, **64 KB Retain NV** (chỉ bền với biến 32-bit+), RTC (cần pin lưu giờ) | File G-code tối đa **64 MB** |
| **Số trục xung on-board** | **6 trục** (`Axis_0..Axis_5` qua `SM_Drive_Virtual`) | SMC604 / SMC604A: 4 trục (`Axis_0..Axis_3`) |
| **Tần số xung đầu ra** | **0.1 Hz ~ 2 MHz** (±0.1 Hz), đếm 32-bit có dấu (`-2,147,483,647..+2,147,483,648`) | 7 chế độ (`Axis_SetPulseMode`: 0–3 P/D, 4–5 CW/CCW, 6 AB); vi sai 26LS31 (330Ω) hoặc đơn cực 5V |
| **Encoder phản hồi** | **6 kênh**, tối đa **4 MHz** (AB 4× hoặc Pulse/Dir + pha Z) | Abs encoder (`Axis_AbsEncoderSet`): **chỉ hỗ trợ Yaskawa SGDV-R70F01A (`Type=0`)**, pin 12 DB25 `SEN` (+5V) |
| **DI / DO cách ly on-board** | **24 DI** (`IN[0..23]`, 2.5 mA) / **18 DO** (`OUT[0..17]`, 500 mA, OD) — **Tích cực mức THẤP** | SMC604: 30 DI / 18 DO; SMC604A: 30 iso DI + 16 non-iso DI / 18 iso DO + 16 non-iso DO (`ACC25_EX`) |
| **I/O chuyên dụng từng trục** | 6× `ORG`, 6× `EL+`, 6× `EL-`, 6× `ALM`, 6× `SRVON`, 6× `RESET`, 6× `SEN` | Độc lập hoàn toàn với 24 DI / 18 DO chung |
| **Handwheel (`ENC` DB25)** | 1 cổng (**KHÔNG cách ly**), AB hoặc P/D, chọn 6 trục (`0-S..5-S`), `X1/X10/X100`, `EMGN` | FW ≥ V3.0 có thể dùng cổng handwheel làm encoder thứ 7 (`HandWheel_AsEncoder_*`) |
| **PWM cách ly** | **2 kênh** (`PWM0`, `PWM1`), **1 Hz ~ 500 kHz**, duty 0–100%, biên độ 5V | Dùng cho laser/van tỷ lệ/biến tần |
| **High-Speed Compare (`CMP`)** | **2 bộ phần cứng (`CMP0`, `CMP1`)**, dùng chung chân **`OUT16` / `OUT17`** (optocoupler ≤ 200 kHz, độ phân giải 1 µs) | 7 mode (`0..6`): đơn điểm (`=`, `<`, `>`), FIFO thời gian (**128 điểm**, xung 0–20s), Linear (**128 điểm**), FIFO mức (**256 điểm**) |
| **High-Speed Latch (`LTC`)** | **4 kênh phần cứng (`LTC0..LTC3`)**, dùng chung chân **`IN20..IN23`**, sai số ~1 xung, độ trễ 0 | API mới hỗ trợ ánh xạ tự do trục & **FIFO liên tục 256 mẫu** (đọc 32 mẫu/lần); thêm `ZeroLatch` (`ORG`) & `EzLatch` (`Z`) |
| **Ethernet (100 Mbps)** | 1 cổng, IP mặc định **`192.168.1.3`**, nối mạng tối đa 254 bộ điều khiển | Modbus TCP Slave (port 502), API register (`LTSMC.dll` chỉ R/W thanh ghi), Raw TCP Server (tối đa **50 client**), TCP Client, UDP (broadcast) |
| **EtherCAT Master (`eth1`)** | 1 cổng 100 Mbps, chu kỳ **250 µs / 500 µs / 1 ms / 2 ms / 4 ms** | Hỗ trợ slave ETG chuẩn: IO (`EM32DX-E1/E4`, `EM96DX-E1`), AD/DA (`EM06AX-E1`), Encoder (`EM03DE-E4`), Positioning (`EM02DP-E1`), Drive CoE (`L6E`, `DM3E`, Panasonic...) |
| **CAN ×2 (`CAN0`, `CAN1`)** | 125 kbps – 1 Mbps | **CANopen Master** (IO `EM32DX-C1/C2/C4`, AD/DA `EM06AX-C1`, drive `DM556-CAN`...) hoặc **CAN Cascade** (P2P hoặc Bus tối đa **31 slave**, 8 byte/node) |
| **RS232 (`COM0`) & RS485** | 2400–115200 bps | RS232 mặc định **Modbus RTU Slave (ID=8, 115200-8-E-1)**; RS485 mặc định **Free Protocol** (gọi `Task_RS485` để chuyển Modbus Slave ID=8, 9600-8-E-1) |
| **USB 3.0** | 1 cổng — **chỉ hỗ trợ phân vùng FAT** (không đọc NTFS) | FW ≥ V1.05 bỏ giới hạn 8 GB; thư mục cố định `UsrData` và `UsrConfig` |
| **Chu kỳ Task chuẩn** | Mặc định **4 ms** (prio 1); Look-ahead `MCLA_INPOL`: **2 ms** (prio 0); `IpoRobot`: **5 ms**; `FileManage`: **250 ms** (prio 20) | Tác vụ motion + EtherCAT bắt buộc ưu tiên cao nhất (`prio 0/1`) |

### 1.2 Ma trận phân loại khả thi (Go / Conditional / No-Go → Hybrid)

| Phân loại | Bài toán / Yêu cầu kỹ thuật | Kết luận & Lý do kỹ thuật |
| :--- | :--- | :--- |
| **🟢 GO — Mạnh native trên SMC606-IEC** | Máy tự động hóa 1–6 trục xung + mở rộng trục/IO/AD-DA qua EtherCAT hoặc CANopen | Nền tảng IEC 61131-3 + PLCopen đầy đủ, đa nhiệm deterministic, chẩn đoán online + Trace oscilloscope |
| **🟢 GO — Mạnh native** | Nội suy 2D/3D (Line, Arc 2D/3D, Helix, Ellipse) & chạy G-code DIN 66025 3/4/6 trục (file tới 64 MB) | Có sẵn `IpoLib` (`LT_*AxisGCode_File`) và `MCLA_INPOL` (look-ahead 5000 đoạn, tối ưu đoạn ngắn, đồng bộ IO trên quỹ đạo) |
| **🟢 GO — Mạnh native** | Đồng bộ tốc độ/vị trí chính xác: Electronic Gear, Electronic Cam (vẽ đồ thị hoặc nạp động `DUT_CAMTABLE`), Tappet, theo Encoder | `MC_GearIn`, `MC_GearInPos`, `MC_CamIn`, `SMC_GetTappetValue`, `Encoder_SetAxisMove` |
| **🟢 GO — Mạnh native** | Chụp ảnh bay (flying trigger), đo probe, bắn xung vị trí tốc độ cao (≤ 200 kHz, 1 µs) | 2 bộ `CMP` (FIFO 128/256, Linear 128) + 4 kênh `LTC` (FIFO 256) chạy trực tiếp trên FPGA |
| **🟢 GO — Mạnh native** | Hệ độc lập (standalone) giao tiếp HMI Modbus TCP/RTU, truyền TCP/UDP (tới 50 client), lưu/chép recipe qua USB | Thư viện `HMI`, `SMC_Communication`, `TCPIP`, `FileManage`, 64 KB Retain |
| **🟡 CONDITIONAL — Có giới hạn cần cân nhắc** | Nội suy 4–6 trục đồng thời | Trong `IpoLib` (`LT_4/5/6AxisLine*`): **chỉ trục 0–2 nội suy không gian 3D, trục 3–5 chỉ đồng bộ khởi/dừng theo**; `LT_4AxisMoveSequence` có vận tốc trục U gián đoạn ở góc cua. Cần nội suy mượt 6 trục phải dùng **`MCLA_INPOL`** hoặc **`IpoRobot` (`LT_6AxisIpo`)** |
| **🟡 CONDITIONAL — Có giới hạn** | Quỹ đạo PVT tùy biến | SMC606-IEC chỉ hỗ trợ **`MC_PositionProfile` / `VelocityProfile` / `AccelerationProfile` đơn trục, tối đa 100 điểm** (không có PVT đa trục 5000 điểm như bản BAS). Nếu cần quỹ đạo điểm dày → chuyển sang `MCLA_INPOL` (5000 đoạn) hoặc streaming `LT_6AxisIpo` |
| **🟡 CONDITIONAL — Có giới hạn** | Biến đổi động học Robot (Kinematics) | `IpoRobot` **CHỈ có sẵn 3 bộ biến đổi**: Cartesian 1:1 (`Geo`), SCARA 2 khâu (`SCARA2`), và tọa độ cực (`Polar`). Mọi động học khác (5-DOF nghiêng đầu mài/hàn, 6-DOF khớp nối, Delta) **không có sẵn trong thư viện** |
| **🟡 CONDITIONAL — Có giới hạn** | Giảm tốc / dừng an toàn khi chạm giới hạn cứng (`EL+`/`EL-`) trong nội suy | **CẢNH BÁO AN TOÀN:** Khi 1 trục chạm hard limit trong lúc nội suy đa trục, **các trục còn lại VẪN CHẠY TIẾP** nếu code người dùng không chủ động bắt tín hiệu dừng cả nhóm nội suy! |
| **🟡 CONDITIONAL — Có giới hạn** | Encoder tuyệt đối (Absolute Encoder) trên cổng xung | `Axis_AbsEncoderSet` **chỉ hỗ trợ duy nhất Yaskawa SGDV-R70F01A**. Nếu dùng hãng khác (Panasonic, Delta, Leadshine L6E...) → **bắt buộc chuyển sang trục EtherCAT CoE** |
| **🟡 CONDITIONAL — Có giới hạn** | Chức năng thiếu so với SMC606-BAS | Không có sẵn FB bù rơ (backlash compensation), không có 2D compare phần cứng, không cho remap chân `EL`/`ORG`/`EMG` tùy ý, không cho PC gọi trực tiếp API chuyển động qua `LTSMC.dll` |
| **🔴 NO-GO trực tiếp trên PLC — Dùng kiến trúc Hybrid PC + SMC606-IEC** | **5-DOF / 6-DOF CNC / Máy mài có RTCP, biến đổi IK/FK phức tạp, bù dao 3D, đường chạy dao NURBS / Spline / CAD-CAM trực tiếp** | **Không viết kernel CAM/RTCP/NURBS trong PLC.** Giải pháp chuẩn: **PC (C++/C#/Python)** xử lý CAD/CAM, bù đá mài, giải IK 5-DOF & nội suy rời rạc hóa thành đoạn ngắn (hoặc G-code 6 trục / mảng điểm `BlendStru`), đẩy xuống SMC606-IEC qua TCP/Modbus/File để PLC thực thi look-ahead (`MCLA_INPOL` / `LT_6AxisIpo`) và quản lý an toàn/I/O thời gian thực |
| **🔴 NO-GO trực tiếp trên PLC** | Machine Vision, xử lý Point Cloud / 3D Scan (Open3D/PCL), AI/ML, cơ sở dữ liệu lớn, Web/UI phức tạp | RAM chỉ 128 MB, Flash 64 MB, không có GPU/OpenCV. Chạy hoàn toàn trên PC công nghiệp, trao đổi tọa độ/trạng thái với SMC606-IEC qua **Raw TCP/UDP (`TCPIP`)** hoặc **Modbus TCP (`HMI`)** |
| **🔴 NO-GO trực tiếp trên PLC** | Điều khiển vòng kín lực/moment tần số cao (> 1 kHz) hoặc đồng bộ > 6 trục xung nội suy cứng | Chu kỳ PLC thực tế 2–5 ms (200–500 Hz); với > 6 trục chỉ mở rộng được qua EtherCAT/CANopen và phụ thuộc tải CPU ARM 1 GHz |

---

## 2. Khi nào chọn SMC606-IEC vs SMC606-BAS (`LTSMC.dll`)?

Cả hai dùng chung phần cứng vỏ máy 6 trục xung, nhưng **firmware, hệ sinh thái bus và mô hình lập trình khác nhau hoàn toàn**:

| Tiêu chí so sánh | SMC606-IEC (CODESYS V3.5) | SMC606-BAS (`LTSMC.dll` / BASIC / G-code) |
| :--- | :--- | :--- |
| **Chuẩn lập trình** | **IEC 61131-3** (ST, LD, FBD, CFC, SFC, IL) + **PLCopen** | Script **BASIC** thông dịch (~50 µs/lệnh, chỉ 1 kiểu số dấu phẩy tĩnh) + G-code + API PC |
| **IDE & Mô phỏng** | **SMC IEC Studio** (CODESYS 3.5): có **Simulation offline**, Breakpoint, **Trace đồ thị**, đóng gói `.compiled-library` | **SMCBasic Studio** (.NET 4.0): nhẹ, chạy ngay không cần cài, có plugin CAD (mua riêng), không có mô phỏng PLC chuẩn |
| **Điều khiển trực tiếp từ PC (`LTSMC.dll`)** | ❌ **KHÔNG hỗ trợ lệnh chuyển động!** `LTSMC.dll` qua `Task_EtherNet_API` **chỉ đọc/ghi thanh ghi Modbus (`0x`/`4x`)** | ✅ **Hỗ trợ toàn diện như Motion Card** (`smc_pmove_unit`, `smc_line_unit`, `smc_conti_*`, `smc_pvt_*`) trên Windows 32/64, WinCE, macOS |
| **Cổng EtherCAT Master** | ✅ **HOẠT ĐỘNG ĐẦY ĐỦ** (250 µs–4 ms, CoE Servo/Step + IO/AD/DA) | ❌ **Khóa / Dự phòng** (*"保留"* theo SMC600 BAS User Manual V1.0 p.9) |
| **Cổng CAN0 / CAN1** | ✅ Cả 2 cổng hoạt động: **CANopen Master chuẩn** + CAN Cascade (tới **31 slave**) | ⚠️ Chỉ mở **CAN0** (CAN1 *"暂不开放"*), giao thức **riêng của Leadshine** (tối đa 15–16 node), không phải CANopen Master chuẩn |
| **IP mặc định / Kết nối LAN** | `192.168.1.3` — Raw TCP Server tối đa **50 client** + TCP Client + UDP + Modbus TCP | `192.168.5.11` — tối đa **8 kết nối** (Modbus / API `LTSMC.dll`) |
| **RAM / Flash (theo từng manual)** | 128 MB RAM / 64 MB Flash (IEC UM V2.0) | 256 MB RAM / 128 MB Flash (BAS UM V1.0) |
| **Chu kỳ hoạch định vận tốc** | Theo chu kỳ Task PLC (thường **2 ms** look-ahead, **4 ms** chuẩn, **5 ms** Robot) | Nội bộ firmware **500 µs** |
| **Nội suy liên tục & Hệ tọa độ** | `MCLA_INPOL` (**5000 đoạn** look-ahead, 2–6 trục) + `IpoRobot` (`LT_6AxisIpo` 6 trục) + `IpoLib` | **2–4 hệ tọa độ chạy đồng thời**, mỗi hệ **5000 lệnh** look-ahead, hỗ trợ thêm đường xoắn ốc 2D, đồng tâm, quét chữ nhật, **CMP 1 µs gắn trực tiếp trên đoạn nội suy** |
| **PVT (Quỹ đạo điểm-thời gian)** | ⚠️ **Đơn trục, tối đa 100 điểm** (`MC_PositionProfile` / `Velocity` / `Acceleration`) | ✅ **Đa trục 5000 điểm** (4 chế độ PTT, PTS, PVT, PVTS spline bậc 3) |
| **Electronic Gear / Electronic Cam** | ✅ **Rất mạnh** (`MC_GearIn`, `MC_GearInPos`, `MC_CamIn`, Cam Editor đồ họa + `DUT_CAMTABLE` động + Tappet) | ⚠️ Cơ bản (`smc_cam_table_unit`, không có bộ PLCopen đồng bộ pha/Cam Editor chuyên sâu) |
| **File G-code** | 1 file tối đa **64 MB** (DIN 66025 qua `SM3_CNC`) | Tối đa **1000 file**, mỗi file tối đa **2 MB** |
| **So sánh vị trí (Compare)** | 2 bộ **HW CMP 1D** (FIFO 128/256, Linear 128) | 2 bộ HW CMP 1D (FIFO 127, Linear) + **6 bộ SW CMP 1D** + **1 bộ SW CMP 2D** (256 điểm, < 1 ms) |
| **Bù rơ (Backlash) & Remap IO trục** | ❌ Không có sẵn trong thư viện (phải tự viết trong ST) | ✅ Có sẵn (`smc_set_backlash_unit`, remap chân `EL`/`ORG`/`EMG`/`INP` tùy ý, đếm xung 24 DI, đảo mức trễ DO) |
| **Độ tin cậy cho logic máy lớn** | ✅ **Rất cao:** kiểu dữ liệu chặt (`STRUCT`, `ENUM`, `POINTER`, `LREAL`), đa task, tách module dễ bảo trì | ⚠️ Thấp với logic lớn (biến BASIC toàn cục, thiếu struct/OOP; thường phải viết logic trên PC) |

**Quy tắc chọn nhanh:**
- **Chọn SMC606-IEC** khi cần: máy chạy độc lập chuẩn PLC, logic phức tạp, **EtherCAT / CANopen Master**, **Electronic Cam / Gear đồng bộ trục**, giao tiếp Raw TCP/UDP nhiều thiết bị, hoặc file G-code lớn (> 2 MB).
- **Chọn SMC606-BAS** khi: đã có PC công nghiệp chạy C#/C++/Python muốn điều khiển chuyển động trực tiếp bằng `LTSMC.dll` mà **không muốn viết chương trình PLC**, cần **PVT đa trục 5000 điểm**, **2D Compare**, **bù rơ**, hoặc chạy **2–4 tổ hợp nội suy song song** bằng 6 trục xung thuần (không dùng EtherCAT/CANopen chuẩn).
- **Chọn Hybrid PC + SMC606-IEC** khi: cần cả **tính toán nặng trên PC** (CAD/CAM, IK 5-DOF/RTCP, Vision, UI hiện đại) **LẪN** độ tin cậy công nghiệp, EtherCAT/CANopen, an toàn thời gian thực và khả năng vận hành tách rời tại tầng PLC.

---

## 3. Khung xương bắt buộc (Mandatory Boilerplate) & Các "Bẫy" riêng của Leadshine

SMC606-IEC chạy CODESYS V3.5 nhưng có **rất nhiều quy ước đặc thù của Leadshine**. Nếu bỏ sót các quy tắc dưới đây, chương trình sẽ **không xuất xung, báo lỗi biên dịch khó hiểu, mất dữ liệu khi mất điện, hoặc gây mất an toàn cơ khí**.

### 3.1 15 Quy tắc & Bẫy kỹ thuật đã kiểm chứng

1. **BẮT BUỘC gọi `PD606_IO_Cmd` mỗi chu kỳ quét + giữ thiết bị `M_Trg` trong Device Tree:**
   - Mọi project dùng trục xung, `IN[]`/`OUT[]`, I/O chuyên dụng, PWM, Latch, Compare, LED hay tín hiệu servo đều phải có thiết bị `M_Trg` và gọi `PD606_IO_Cmd(Axis0:=Axis_0, ..., Axis5:=Axis_5)` liên tục trong `MainTask`. Không gọi = không có xung và không cập nhật I/O vật lý!
   - Tên 6 trục truyền vào phải khớp chính xác tên trục trong `SoftMotion General Axis Pool` (mặc định `Axis_0..Axis_5`; lưu ý `LookAhead0` đặt tên `Axis0..Axis5`, còn `Continuous interpolation` đặt tên `X_Drive..W_Drive`).
2. **Bật Servo bắt buộc 2 bước tách biệt:**
   - Bước phần cứng (kích chân `SRVON` ra driver): `Axis_SetServOn(AxisNum:=n, Enable:=TRUE)`.
   - Bước phần mềm (bật trục ảo SoftMotion): `MC_Power(Axis:=Axis_n, Enable:=TRUE, bRegulatorOn:=TRUE, bDriveStart:=TRUE)` → phải chờ `MC_Power.Status = TRUE` rồi mới phát lệnh chuyển động.
3. **Bẫy xung đột phiên bản Device & Thư viện (Studio User Manual V2.1 Ch. 4.3.3 & 4.9–4.10):**
   - Có **2 bộ phiên bản KHÔNG tương thích lẫn nhau** (trộn sẽ gây lỗi `C0180: duplicate SM3_BASIC/SM3_CNC` và `C0136: ambiguous MC_Power`):
     - *Bộ cũ (73 project mẫu đang dùng):* Device `3.5.5.20` + Thư viện chung `3.5.5.0` + SoftMotion `3.5.5.0`.
     - *Bộ khuyến nghị cho dự án mới:* Device `3.5.9.50` + Thư viện chung `3.5.9.50` + SoftMotion `4.1.0.0`.
   - Khi nâng Device lên `3.5.9.50`, phải vào `Project Settings` đổi Compiler=`3.5.9.50`, SoftMotion=`4.1.0.0`, **và tự tay đổi phiên bản từng thư viện đóng gói không tự chuyển** (như `IpoLib`, `TCPIP`) sang `3.5.9.50`.
4. **CẢNH BÁO AN TOÀN — Giới hạn cứng (`EL+`/`EL-`) khi nội suy đa trục (Programming Manual V2.1 p.215):**
   - Khi một trục chạm giới hạn cứng trong lúc đang nội suy đa trục, chỉ trục đó bị chặn xung — **các trục còn lại VẪN CHẠY TIẾP** nếu chương trình người dùng không chủ động đọc `Axis_ElP[n]` / `Axis_ElN[n]` (hoặc `Axis_Alrm[n]`) để phát lệnh dừng toàn bộ cụm nội suy!
   - Ngoài ra, tín hiệu hard limit chỉ giữ trục dừng **trong khi công tắc còn đang tác động** — nếu nhả công tắc mà không dừng lệnh nội suy/chuyển động, trục có thể chạy tiếp. Luôn cài `Axis_SetHardLimit[n] := 1` và viết interlock dừng khẩn trong code.
5. **Bẫy khóa trục của `MC_Stop` (xác minh trong `ZeroLatch`, `Modbus-RS232`, `RS485-Modbus`, `CAMOrder`):**
   - Sau khi `MC_Stop.Done = TRUE`, **BẮT BUỘC phải gọi lại `MC_Stop(Axis:=..., Execute:=FALSE)` ít nhất 1 chu kỳ** để nhả khóa trục. Nếu bỏ qua (ví dụ bọc `MC_Stop` trong `IF bStop THEN ... END_IF` rồi tắt `bStop`), mọi lệnh chạy sau đó sẽ lỗi `SMC_BLOCKING_MC_STOP_WASNT_CALLED (184)`!
6. **Bẫy đảo logic cực tính `IN`/`OUT` & `SMC_Homing`:**
   - Tất cả `IN[0..23]` và `OUT[0..17]` tích cực **mức THẤP** (`TRUE` = mức thấp / đèn LED sáng; `FALSE` = mức cao / tắt).
   - Khi dùng PLCopen `SMC_Homing`, chân `bReferenceSwitch` **BẮT BUỘC đảo logic**: `bReferenceSwitch := NOT Axis_Org[n]`!
   - Không đọc `Axis_EZ[n]` nếu không đấu dây pha Z ngoài (chân trôi nổi, giá trị không ổn định).
7. **Bẫy biến lưu mất điện (Retain / Persistent — Programming Manual p.103 & Studio Manual p.13):**
   - Vùng `VAR_GLOBAL PERSISTENT RETAIN` (64 KB) **CHỈ bảo toàn tin cậy với kiểu 32-bit / 64-bit (`DINT`, `UDINT`, `DWORD`, `REAL`, `LREAL`, `TIME`)**. Khai báo `BOOL`, `INT`, `BYTE` có nguy cơ lỗi dữ liệu khi mất điện!
   - `Warm Reset` giữ Retain; `Cold Reset` xóa Retain về giá trị khởi tạo; `Origin Reset` xóa toàn bộ app + boot + Retain. **Online Change** KHÔNG tự lưu qua mất điện nếu không chạy `Create Boot Application`!
8. **Bẫy ĐƠN VỊ CHU KỲ (`ms` vs `µs`) giữa `MCLA_INPOL` và `IpoLib` / `IpoRobot`:**
   - `IpoLib` (`LT_*`) và `IpoRobot` (`LT_6AxisIpo`): chân `IpoCycle` tính bằng **micro-giây (`µs`)** (ví dụ `4000` cho task `4ms`, `5000` cho task `5ms`).
   - `MCLA_INPOL` (`command_set_config_paras`): chân `Sample_period` tính bằng **mili-giây (`ms`, `LREAL`)** (ví dụ `2.0` cho task `2ms`). Nhập nhầm đơn vị sẽ làm sai tốc độ gấp 1000 lần hoặc lỗi ngay lập tức!
9. **Bẫy tham số bằng `0` trong `IpoLib` / `IpoRobot`:**
   - Đặt bằng `0` bất kỳ tham số nào sau đây sẽ gây lỗi nội suy: `IpoCycle`, `Velocity`, `Acceleration`, `Deceleration`, `Jerk` (khi dùng S-curve), `LimitVel`, `LimitAccDec`, `LimitMaxAcc`, `LimitMaxAccJerk`, `RoundDiameter`, `PreProcessGCodeNum`.
10. **Bẫy cách ly Task cho `FileManage` và gộp Task cho `EtherCAT`:**
    - `FileManage` là thao tác blocking trên Flash/USB → **BẮT BUỘC đặt trong Task riêng ưu tiên thấp (`prio ≥ 20`, chu kỳ `200~400ms`)**, giao tiếp qua biến cờ GVL với `MainTask`. Tuyệt đối không gọi trong `MainTask` motion!
    - `EtherCAT_Master.EtherCAT_Task` **BẮT BUỘC nằm chung Task với motion (`MainTask`, `prio = 0`)** và đặt `Always update variables = Enabled 2 (always in bus cycle task)` cho mọi slave.
11. **Bẫy chế độ xung & tỉ số truyền toàn cục:**
    - Luôn gọi `Axis_SetPulseMode` khớp với driver trước khi chạy; chú ý `Axis_Ratio_Nume[0..5]` / `Axis_Ratio_Denom[0..5]` nhân trực tiếp vào mọi lệnh xung (`xung_thực = lệnh * Nume / Denom`).
12. **Bẫy xung đột tài nguyên phần cứng (Multiplexed Pins):**
    - `CMP0`/`CMP1` dùng chung chân `OUT16`/`OUT17` (FW ≤ V1.06: bật CMP thì `OUT[16..17]` thường ngừng hoạt động).
    - `LTC0..LTC3` dùng chung chân `IN20..IN23`.
    - `RS232` mặc định chạy Modbus RTU Slave; muốn dùng Free Protocol (`RS232_Open/Read/Write`) **phải gọi `RS232_CloseModbus(CloseEnable:=TRUE)` trước**.
    - `RS485` timeout (`m_Timeout`) phải khớp timeout phía HMI nếu không sẽ dính byte rác cuối khung.
13. **Bẫy địa chỉ Modbus 1-based (HMI) vs 0-based (PLC):**
    - `M0` (`%MX0.0`) ↔ HMI `0x_1`; `DWS[0]` ↔ `4x_1`; `DWU[0]` ↔ `4x_5001`; `DDS[0]` ↔ `4x_10001` (bước 2); `DDU[0]` ↔ `4x_20001` (bước 2); `DR[0]` ↔ `4x_30001` (bước 2); `DS[0]` ↔ `4x_35001` (bước 16).
14. **Bẫy lỗi copy-paste trong chính project mẫu của Leadshine (KHÔNG copy mù):**
    - `2Axis_Circle_Abs`: `CASE` bước 3 nhảy thẳng sang `5` bỏ qua bước `4`, và bước `4` gán lại `State:=4` (vòng lặp vô hạn).
    - `CanopenAD`: `CASE 1` và `CASE 2` cùng ghi `CANopen_DA0:=1000` dù comment ghi 2V và 5V.
    - `HighSpeedLatch.project` (API cũ): khai báo `SelLatchPos : ARRAY[0..2] OF UINT` khác với manual ghi `UINT` → **nên bỏ API cũ, chỉ dùng API mới `HighSpeedLatch-NEW`**.
    - `MoveRelative` / `EL` / `Alrm`: một số mẫu không bật `Axis_SetServOn` (chỉ test trục ảo) → máy thật bắt buộc thêm `Axis_SetServOn`.
15. **Bảng lỗi chính tả BẮT BUỘC GHI ĐÚNG trong thư viện Leadshine (viết đúng tiếng Anh sẽ lỗi biên dịch!):**

| Thư viện | Tên FB / Chân đúng theo thư viện (có typo) | Sai thường gặp khi AI tự đoán |
| :--- | :--- | :--- |
| `SMC606` | `PD606_IO_Cmd(..., LimtAxisSpeedJump:=...)` | `LimitAxisSpeedJump` |
| `SMC606` | `HandWheel_GetPara(..., Emgery=>...)` | `Emergency` |
| `IpoLib` | `LT_2AxisCircle*(..., CircleRadiual:=...)` | `CircleRadius` |
| `IpoRobot` | `BlendStru.CricleStopAngle` | `CircleStopAngle` |
| `MCLA_INPOL` | `command_set_config_paras(..., TrojecityError:=..., LookAhead_Inable:=...)` | `TrajectoryError`, `LookAhead_Enable` |
| `TCPIP` | `TCP_SetIpAddress` / `TCP_GetIpAddress(..., IpSegmengt1..4:=...)` | `IpSegment1..4` |
| `FileManage` | `CreatDir`, `GetFileInformation(..., CreatTime=>...)` | `CreateDir`, `CreateTime` |
| `FileManage` | `UDisk_GetDirectoyFile` | `UDisk_GetDirectoryFile` |

### 3.2 Skeleton ST tối thiểu chuẩn cho mọi dự án SMC606-IEC

```iecst
PROGRAM PLC_PRG
VAR
    bInitDone   : BOOL := FALSE;
    bPowerReady : BOOL := FALSE;
    fbPower     : ARRAY[0..5] OF MC_Power;
    fbStop      : ARRAY[0..5] OF MC_Stop;
    bEStopReq   : BOOL := FALSE;
    i           : SINT;
END_VAR

// 1) Khởi tạo một lần: chế độ xung, cực tính I/O đặc biệt, bật Hard Limit
IF NOT bInitDone THEN
    FOR i := 0 TO 5 DO
        Axis_SetPulseMode(AxisNum := i, PulseMode := 0);
        Axis_SetSpecialIOState(AxisNum := i, SetElP := 0, SetElN := 0, SetOrg := 0, SetAlrm := 0);
        Axis_SetHardLimit[i] := 1;
        Axis_SetServOn(AxisNum := i, Enable := TRUE); // Bước 1: Kích chân SRVON phần cứng
    END_FOR
    bInitDone := TRUE;
END_IF

// 2) Bước 2: Bật trục ảo SoftMotion
fbPower[0](Axis := Axis_0, Enable := TRUE, bRegulatorOn := TRUE, bDriveStart := TRUE);
// ... tương tự Axis_1..Axis_5
bPowerReady := fbPower[0].Status; // AND các trục sử dụng

// 3) Bảo vệ an toàn: đọc ALM / EL để dừng toàn cụm nội suy; luôn gọi MC_Stop cả khi FALSE để nhả khóa!
bEStopReq := Axis_Alrm[0] OR Axis_ElP[0] OR Axis_ElN[0];
fbStop[0](Axis := Axis_0, Execute := bEStopReq, Deceleration := 500000);
IF fbStop[0].Done AND NOT bEStopReq THEN
    fbStop[0](Axis := Axis_0, Execute := FALSE, Deceleration := 500000); // Bắt buộc nhả khóa!
END_IF

// 4) Logic máy / State Machine chuyển động (chỉ chạy khi bPowerReady = TRUE)
IF bPowerReady AND NOT bEStopReq THEN
    // ... gọi MC_Move* / LT_* / MCLA_INPOL / LT_6AxisIpo ...
END_IF

// 5) BẮT BUỘC gọi cuối mỗi chu kỳ để đẩy xung & cập nhật I/O phần cứng qua FPGA (M_Trg)
PD606_IO_Cmd(Axis0 := Axis_0, Axis1 := Axis_1, Axis2 := Axis_2,
             Axis3 := Axis_3, Axis4 := Axis_4, Axis5 := Axis_5);
```

---

## 4. Danh mục Thư viện & Function / Function Block theo phân hệ (73/73 project)

### 4.1 Bản đồ thư viện & Các cặp thư viện bắt buộc đi kèm

| Thư viện | Nhóm chức năng | Yêu cầu đi kèm / Ghi chú |
| :--- | :--- | :--- |
| `SMC606` (`3.5.5.0` / `3.5.9.50`) | Core phần cứng: `PD606_IO_Cmd`, DI/DO, Servo, Encoder, HandWheel, PWM, CMP, Latch, RS232, LED, Version | Bắt buộc có thiết bị `M_Trg` trong Device Tree |
| `#SM3_Basic`, `#SM3_CNC`, `#IoStandard`, `Standard` | PLCopen chuyển động chuẩn, Cam/Gear, PVT, CNC DIN 66025, Timer/Counter/String | Tự động nạp khi tạo `SMC standard project` |
| `SingleAxisLib` | Đơn trục nâng cao Leadshine (`LT_MoveAbsChangePosVel`, `LT_MoveChangeVel`, `LT_MoveAbs/Rel/Vel`, `LT_ResetVirtualAxis`) | Dùng kèm `SMC606` + `#SM3_Basic` |
| `HomeLib` | Về gốc 11 chế độ Leadshine (`SMC_Home`) | Thay thế/bổ sung cho `SM3_Basic.SMC_Homing` |
| `IpoLib` | Nội suy 2–6 trục (Line, Circle 2D/3D, Ellipse, Helical, Sequence 500 điểm, G-code 3/4/6 trục, Follow) | **BẮT BUỘC nạp kèm `#IpoLibModule`** |
| `MCLA_INPOL` | Nội suy liên tục đoạn ngắn có Look-Ahead (2–6 trục, 5000 đoạn) | Chạy tối ưu ở `MainTask = 2ms (prio=0)` |
| `IpoRobot` | Nội suy liên tục 6 trục (`LT_6AxisIpo`, `BlendStru`), G-code Robot, biến đổi Geo/SCARA2/Polar | **BẮT BUỘC nạp kèm `#IpoLibModule`**; thường chạy task `5ms` |
| `HMI` | Ánh xạ sẵn vùng `%M` cho Modbus (`M0..M3999`, `DWS`, `DWU`, `DDS`, `DDU`, `DR`, `DS`) | Đi kèm `SMC_Communication` (hoặc RS232 Modbus mặc định) |
| `SMC_Communication` | `Task_EtherNet`, `Task_EtherNet_API`, `Task_EtherNet_ModbusTCPIP(_FB)`, `Task_RS485` | Cần nạp kèm `HMI` để dùng các mảng thanh ghi chuẩn |
| `TCPIP` (`3.5.5.2`+) | Raw TCP Server (1 hoặc 50 client), TCP Client, UDP, đổi/đọc IP | **BẮT BUỘC nạp kèm `#IpoLibModule`** |
| `RS485` | Giao thức tự do RS485 (`RS485_Open/Read/Write/Close`, FW ≥ V1.04) | Tách riêng với `SMC_Communication.Task_RS485` (Modbus) |
| `CAN_CQ` | CAN Cascade P2P & Bus (tới 31 slave) | **BẮT BUỘC nạp kèm `CAN API`** (và dùng `CAN.CANBus_11bit`) |
| `FileManage` | Đọc/ghi/xóa/copy file Flash (`UsrData`, `UsrConfig`) & USB (FAT) | **BẮT BUỘC chạy trong Task riêng `250ms, prio=20`** |
| `sysDateTime` | Đọc/ghi RTC (`Get_DateAndTime_1`, `Set_DateAndTime`) | Không cần `PD606_IO_Cmd` nếu chỉ đọc giờ |
| `IoDrvEtherCAT`, `IoDrvCANopen`, `CANOpenLib`, `DP02_E`, `IpoWinding*` | Master fieldbus EtherCAT / CANopen, điều khiển drive CANopen (`LT_CANOpen_*`), module định vị `EM02DP-E1`, máy quấn dây | Cấu hình qua Device Tree (`EtherCAT_Master` / `CANbus` + `CANopen_Manager`) |

---

### 4.2 Khởi tạo phần cứng, I/O chung, Servo chuyên dụng, Giới hạn & Reset trục

- **Biến toàn cục `SMC606` (`GVL_mPLC_M606_User`):**
  - `IN[0..23] : BOOL`, `OUT[0..17] : BOOL` (mức thấp = `TRUE`).
  - `Axis_Pos[0..5] : DINT` (vị trí lệnh xung), `Axis_Speed[0..5] : DINT` (tốc độ lệnh), `Axis_Encoder[0..5] : DINT` (giá trị encoder).
  - `Axis_ElP[0..5]`, `Axis_ElN[0..5]`, `Axis_Org[0..5]`, `Axis_Alrm[0..5]`, `Axis_EZ[0..5] : BOOL`.
  - `Axis_SetHardLimit[0..5] : UINT` (`1` = bật giới hạn cứng, `0` = tắt).
  - `Axis_Ratio_Nume[0..5]`, `Axis_Ratio_Denom[0..5] : DINT` (tỉ số hộp số xung toàn cục).
  - Giới hạn mềm (thuộc tính trục SoftMotion): `Axis_n.bSWLimitEnable := TRUE; Axis_n.fSWLimitNegative := ...; Axis_n.fSWLimitPositive := ...;`

| FB / Function | Thư viện | Chân chính (Input / Output) | Vai trò & Quy trình gọi |
| :--- | :--- | :--- | :--- |
| `PD606_IO_Cmd` | `SMC606` | `IN_OUT: Axis0..Axis5`; `IN: ClearErr, LimtAxisSpeedJump`; `OUT: bError, nErrorID, LimitAxisMoveFlag` | Bắt buộc gọi cuối mỗi chu kỳ quét để đồng bộ xung & I/O FPGA |
| `Axis_SetPulseMode` | `SMC606` | `AxisNum:SINT, PulseMode:USINT (0..6)` | 0–3: P/D các tổ hợp cạnh/mức; 4–5: CW/CCW; 6: AB phase |
| `Axis_SetServOn` | `SMC606` | `AxisNum:SINT, Enable:BOOL => bError` | Kích chân vật lý `SRVON` tới driver servo |
| `Axis_ClearWarning` | `SMC606` | `AxisNum:SINT, Enable:BOOL => bError` | Xuất tín hiệu chân `RESET` xóa báo động driver |
| `Axis_SetSpecialIOState` | `SMC606` | `AxisNum, SetElP, SetElN, SetOrg, SetAlrm (0=mức thấp TRUE, 1=mức cao TRUE)` | Cấu hình cực tính logic của cảm biến giới hạn/gốc/báo động |
| `Axis_AbsEncoderSet` / `Axis_AbsEncoderState` | `SMC606` | `AxisNum, Enable, AbsEncoderType (0=Yaskawa SGDV), AbsEncoderPara => AbsEncoderState` | Kích chân `SEN` đọc encoder tuyệt đối (chỉ Yaskawa SGDV-R70F01A) |
| `LT_ResetVirtualAxis` | `SingleAxisLib` | `IN_OUT: Axis`; `IN: Execute => Done, Busy, Error, ErrorID` | Reset trục ảo SoftMotion bị kẹt lỗi (ví dụ chạm Soft Limit): đọc `MC_ReadStatus.Errorstop AND FBErrorOccured` → trễ `TON(T#1S)` → kích `Execute` |

---

### 4.3 Chuyển động đơn trục, Homing, HandWheel, Encoder & PVT

| FB / Function | Thư viện | Chân chính | Chức năng & Lưu ý thực tế |
| :--- | :--- | :--- | :--- |
| `MC_Power`, `MC_Reset`, `MC_ReadStatus`, `MC_ReadActualPosition/Velocity`, `MC_SetPosition` | `SM3_Basic` | Chuẩn PLCopen (`Axis`, `Enable`/`Execute`) | Bật trục, reset lỗi, đọc trạng thái, gán tọa độ 0 (`Mode:=FALSE` tuyệt đối, `TRUE` cộng dồn) |
| `MC_MoveAbsolute`, `MC_MoveRelative`, `MC_MoveVelocity`, `MC_Stop`, `MC_Halt`, `MC_Jog`, `SMC_Inch` | `SM3_Basic` | `Axis, Execute, Position/Distance, Velocity, Acceleration, Deceleration, Jerk, Direction` | Chuyển động điểm/tốc độ chuẩn; nhớ quy tắc nhả khóa `MC_Stop(Execute:=FALSE)` |
| `MC_MoveAdditive` / `MC_MoveSuperImposed` | `SM3_Basic` | `Axis, Execute, Distance, Velocity/VelocityDiff, Acceleration, Deceleration` | `Additive`: cộng thêm quãng đường vào lệnh đang chạy; `SuperImposed`: chồng thêm độ dịch chuyển độc lập lên quỹ đạo nền |
| `LT_MoveAbsChangePosVel` / `LT_MoveChangeVel` | `SingleAxisLib` | `Axis, Execute, Position, Velocity, Acceleration, Deceleration, Direction` | Đổi vị trí/tốc độ/chiều **trực tuyến khi trục đang chạy** (giữ `Execute` TRUE hoặc cạnh lên) |
| `LT_MoveAbs` / `LT_MoveRel` / `LT_MoveVel` | `SingleAxisLib` | Thêm `StartVel`, `EndSecondVel` | Hỗ trợ vận tốc khởi/dừng bước nhảy cho động cơ bước — **chỉ chạy đường cong hình thang (T-curve)**, không đổi tốc online |
| `SMC_Homing` | `SM3_Basic` | `Axis, bExecute, fHomePosition, fVelocitySlow/Fast, nDirection, bReferenceSwitch, nHomingMode (6 mode), bReturnToZero` | **Lưu ý:** `bReferenceSwitch := NOT Axis_Org[n]`! Mode hay dùng: `FAST_BSLOW_S_STOP` |
| `SMC_Home` | `HomeLib` | `Axis, Execute, HomeMode (0..10), Dir, LowVel, HighVel, Acc, Dec, Offset` | 11 chế độ về gốc đặc thù Leadshine (hỗ trợ ORG, tìm cạnh, bắt pha Z/EZ latch) |
| `Encoder_SetWorkMode` / `Encoder_SetVal` / `Encoder_SetAxisMove` | `SMC606` | `EncoderNum (0..5), SetWorkMode (0=AB, 1=P/D), SetABPhase`; `SetAxisMove(SelAxis, Exec, EncodeNum, Ratio_Nume/Denom, FilterPara, PosAdditive_*)` | Đọc `Axis_Encoder[n]`; xóa đếm (`Encoder_SetVal`); kéo trục chạy bám theo encoder ngoài có lọc mượt (`FilterPara`) & cộng bù vị trí |
| `HandWheel_SetWorkMode` / `HandWheel_GetPara` / `HandWheel_SetAxisMove` / `HandWheel_AsEncoder_*` | `SMC606` | `GetPara => GetAxisSignal (bitmask 1,2,4,8,16,32), GetRatioSignal (1,2,4), Emgery`; `SetAxisMove(SelAxis, Ratio)` | **Lưu ý:** Phải tự quy đổi `rat`: `1→1`, `2→10` (`*5`), `4→100` (`*25`), và dùng 6 instance `HandWheel_SetAxisMove` tương ứng 6 bit `axisnum` |
| `MC_PositionProfile` / `MC_VelocityProfile` / `MC_AccelerationProfile` | `SM3_Basic` | `Axis, TimePosition:MC_TP_REF` (`ARRAY[1..100] OF SMC_TP`), `Execute, ArraySize, PositionScale, Offset` | **GIỚI HẠN:** Chỉ đơn trục, tối đa **100 điểm** (`delta_time:TIME`, `position/velocity/acceleration:LREAL`), `IsAbsolute` chọn tương đối/tuyệt đối |

---

### 4.4 Chuyển động đồng bộ (Electronic Gear, Electronic Cam & Follow)

| FB / Function | Thư viện | Chân chính & State Machine chuẩn |
| :--- | :--- | :--- |
| `MC_GearIn` / `MC_GearInPos` / `MC_GearOut` | `SM3_Basic` | `Master, Slave, Execute, RatioNumerator, RatioDenominator` (+ `MasterSyncPosition, SlaveSyncPosition, MasterStartDistance, AvoidReversal` với `GearInPos`). **Chu trình:** Bật Master+Slave → kích `GearIn` (nhiều Slave có thể bám 1 Master với tỉ số âm/dương khác nhau) → chạy Master → khi tách: kích `MC_GearOut(Slave)` |
| `MC_CamTableSelect` / `MC_CamIn` / `MC_CamOut` / `SMC_GetTappetValue` | `SM3_Basic` | **Cách 1 (Đồ họa — `CAM`):** Tạo đối tượng `ExampleCam` trong cây dự án → `MC_CamTableSelect(Periodic, MasterAbsolute, SlaveAbsolute)` → `MC_CamIn(CamTableID:=Select.CamTableID, Tappets=>...)` → đọc công tắc cam `SMC_GetTappetValue(iID:=1)`. **Cách 2 (Nạp bằng code ST — `CAMOrder`):** Khai báo `CamTable:DUT_CAMTABLE` + `CAM:MC_CAM_REF` (`byType:=2` không đều, `byVarType:=5` REAL, `pce:=ADR(CamTable)`, `nElements`, `xStart/xEnd`) → chờ `Select.Done AND CamIn.InSync` → chạy Master → thoát: `MC_CamOut` Done → reset `MC_CamOut` → `MC_Stop` cả Master & Slave → reset `MC_Stop` |
| `LT_LineFollowAbs` / `LT_LineFollowRel` | `IpoLib` | `AxisMaster, AxisSlave, Exec, Halt, Stop, IpoCycle (µs), EndPos:ARRAY[0..1], VelocityMode, Velocity, Acceleration, Deceleration`. Đồng bộ khởi/dừng 2 trục điểm-điểm theo trục Master |

---

### 4.5 Nội suy đa trục tổng quát (`IpoLib` — bắt buộc kèm `#IpoLibModule`)

> **Quy tắc chung `IpoLib`:** `IpoCycle` tính bằng **`µs`** (thường `4000` cho task 4 ms); `VelocityMode`: `0`=T-curve, `1`=S-curve; `Exec` giữ `TRUE` tới khi `Done=TRUE` rồi mới hạ `FALSE` để nạp đoạn tiếp theo; đọc tốc độ hợp thực qua output `.Vel`.

| FB (`IpoLib`) | Khả năng & Chân đặc thù | Giới hạn quan trọng |
| :--- | :--- | :--- |
| `LT_2..6AxisLineAbs` / `LT_2..6AxisLineRel` | Nội suy thẳng 2–6 trục (`Axis0..5`, `EndPos:ARRAY[0..n-1] OF LREAL`) | Với **4/5/6 trục**, chỉ trục 0–2 nội suy 3D; trục 3–5 chỉ đồng bộ khởi/dừng theo! |
| `LT_2AxisLineAbs_Ratio` / `LT_2AxisLineRel_Ratio` | Thêm chân `VelRatio:LREAL` (`0.01..2.0`) đổi tỉ lệ tốc độ trực tuyến | **Chỉ có cho nội suy thẳng 2 trục** |
| `LT_2AxisCircleAbs/Rel` & `LT_3AxisCircleAbs/Rel` | `ArcIpo_dir (0=CCW, 1=CW)`, `Circle_Mode` (`0`=3 điểm, `1`=tâm+góc, `2`=bán kính `CircleRadiual`+điểm cuối, `3`=tâm+điểm cuối), `AuxPos`, `EndPos`, `RunCycle` (số vòng thêm) | `LT_3AxisCircle*` (cung tròn không gian 3D) **chỉ hỗ trợ Mode 0 (3 điểm)** |
| `LT_2AxisCircleAbs/Rel_Helical` | Cung tròn 2 trục (`Axis0, Axis1`) + tuyến tính trục 3 (`Axis2`, `HelicalPos`) | `RunCycle` là số vòng nguyên **cộng thêm** ngoài cung đến `EndPos` |
| `LT_2AxisEllipsesAbs/Rel` | Nội suy elip 2D (`CenPos`, `EndPos`, `K` góc nghiêng độ, `Rcorp` tỉ lệ trục ngắn/dài) | Chỉ hỗ trợ mặt phẳng 2D |
| `LT_3AxisMoveSequence` / `LT_4AxisMoveSequence` | `MoveSequencePoint:ARRAY[0..MoveSequence_MAX] OF MoveSequence`, `PointsNum`, `RoundDiameter`, `LimitMaxAcc`, `LimitMaxAccJerk`, `LineCurrent` | Tối đa **500 điểm**, **chỉ đoạn thẳng** (`DataType:=1`), bo góc bằng `RoundDiameter`; trục U (4th) vận tốc không liên tục tại góc cua |
| `LT_PositionToVelocity` | Đơn trục chuyển tiếp tốc độ mượt qua 2 đoạn (`ENDPOS/RunSpeed/RunAcc/RunDec : ARRAY[0..1]`, `MoveMode`) | Dùng cho chuyển động 2 cấp tốc độ không dừng giữa chừng |
| `LT_3AxisGCode(_File)` / `LT_4AxisGCode(_File)` / `LT_4AxisGCodeAxisP(_File)` / `LT_6AxisGCodeAxisUVW_File` / `LT_6Axis_ZeroOffset` | Chạy G-code DIN 66025 từ đối tượng `CNC_1` (`CNC_Ref:=ADR(CNC_1)`) hoặc từ file trên Flash/USB (`CNC_FileName:='XYZ.g'`, tới 64 MB). Tham số: `PreProcessGCodeNum` (vd `10`), `DefaultVel/Acc/Dec`, `DefaultVelFF/AccFF/DecFF`, `VelRatio`, `LimitVel`, `LimitAccDec`, `LimitMaxAcc`, `LimitMaxAccJerk`. Bản 6 trục có thêm `wM`/`AcknM` (M-code), `SingleStep`, G54 offset, `SMC_VarList` | File G-code **phải đánh số dòng `N`**; tốc độ chạy không tải G00 dùng **`FF`/`EF`**, chạy cắt G01/G02/G03 dùng **`F`/`E`** (vd: `N1 G00 X50000 Y50000 Z0 FF50000` / `N2 G01 X0 Y0 Z0 F30000`) |

---

### 4.6 Nội suy liên tục đoạn ngắn có Look-Ahead (`MCLA_INPOL`)

Dành cho quỹ đạo **nhiều đoạn ngắn mật độ cao (2–6 trục, tối đa 5000 đoạn look-ahead)** cần duy trì tốc độ cao, bo góc khống chế sai số quỹ đạo (`TrojecityError`), giới hạn tốc độ cung nhỏ (`ArcLimitEnable`), tối ưu hợp đoạn thẳng (`line_opti`), đồng bộ IO trên đường chạy và cộng bù vị trí thời gian thực (`addpos_0..5`).

- **Cấu hình Task khuyến nghị (từ `LookAhead0`):** `MainTask = Cyclic t#2ms, prio = 0`, `Sample_period := 2.0` (**đơn vị `ms`**!).
- **Vòng lặp gọi liên tục mỗi chu kỳ quét (sau khi `command_MCLA_Init_Module.bDone = TRUE`):**
  1. `Continus_pre_interpolation(bCoor := m_iliner)` — tiền xử lý & tính look-ahead.
  2. `Conti_post_interpolation(AxisX..AxisC, bCoor:=0, VelRatio:=1.0, addpos_0..5 => CurVel, LineCurrent, Run_State)` — phát xung ra trục.
- **State Machine chuẩn 8 bước (xác minh từ `LookAhead0` + Motion Manual Ch. 7):**
  1. **Init Module (1 lần):** `command_MCLA_Init_Module(bExec:=1, In:=ADR(IN[0]), Out:=ADR(OUT[0]))` → chờ `bDone = TRUE`.
  2. **Mở bộ đệm (`Open_List`):** Điền mảng khởi tạo `m_startpos[0..5]`, `m_maxspeed[0..5]`, `m_maxacc[0..5]`, `m_maxstartspeed[0..5]` → gọi `Command_Conti_Open_List(m_iliner:=0, bExec:=1, axis_num:=2..6, ...)` → **chờ `bDone = TRUE` (mất 2 chu kỳ quét!)**.
  3. **Cấu hình tham số Look-Ahead:** Gán `axis_equ[0..5]` (tỉ lệ xung/đơn vị, vd `1.0`) → gọi `command_set_config_paras(LookaheadSegments:=200..5000, TrojecityError, MaxAcc, Motion_acc, Plan_Mode, StopTime, Smooth_Time, Sample_period:=2.0, LookAhead_Inable:=1, ArcLimitEnable:=1, axis_equ:=ADR(axis_equ[0]), line_opti:=1)` → kiểm tra `bError = FALSE`.
  4. **Cấu hình vận tốc đoạn:** `command_set_speed_paras(m_iliner, bExec:=1, Acc_Time [ms], Dec_Time [ms], Start_Vel, Steady_Vel, End_Vel)` (có thể gọi lại giữa các nhóm đoạn để đổi tốc độ).
  5. **Nạp dữ liệu quỹ đạo & sự kiện IO vào buffer:**
     - `command_Conti_Add_Line(m_iliner, bExec, RelativeFlag, AimPos:=ADR(linepos[0]), Un_dec)`
     - `command_Conti_Add_ArcHelix(m_iliner, bExec, RelativeFlag, MidPos:=ADR(midpos[0]), Radius, m_Circle, m_bIfAnticlockwise, m_imode, m_Plane, AimPos:=ADR(aimpos[0]))`
     - Đồng bộ trên quỹ đạo: `command_Conti_Add_Io_Action` (bật/tắt DO tại vị trí/thời điểm đoạn), `command_Conti_Add_Io_WaitIn` (chờ DI có timeout), `command_Conti_Add_Delay` (dừng trễ ms).
  6. **Khởi chạy:** `command_Conti_Start(m_iliner, bExec:=1)` (hỗ trợ nạp cuốn chiếu khi đang chạy, kiểm soát bằng `Halt`/`Stop`/`StopImd`).
  7. **Đánh dấu kết thúc đoạn:** `command_Conti_Segment_End` (khi hết quỹ đạo để giảm tốc dừng êm về điểm cuối).
  8. **Đóng bộ đệm:** `command_Conti_Close(m_iliner, bExec:=1)`.

---

### 4.7 Chuyển động Robot & Nội suy liên tục 6 trục (`IpoRobot` — bắt buộc kèm `#IpoLibModule`)

- **Kiến trúc đường ống 3 khối CFC (xác minh từ `Continuous interpolation`, Task `5ms`, `IpoCycle := 5000` µs):**
  `LT_TRAFOF_*` (động học thuận: đọc vị trí khớp → `CurrPos`) **→** `LT_6AxisIpo` (nội suy & blend quỹ đạo 6 trục → `Ipo_PosInfo`, `Ipo_iStatus`, `Ipo_bEnable`, `Ipo_ParaTriggerStates`) **→** `LT_TRAFO_*` (động học nghịch: tính setpoint khớp & xuất ra `X_Drive..W_Drive`, hồi tiếp `bStop_IPO`).
- **Các bộ biến đổi động học có sẵn (GIỚI HẠN CỨNG):**
  - `LT_TRAFOF_Geo` / `LT_TRAFO_Geo`: Tọa độ Descartes 1:1 (6 trục thẳng/quay độc lập).
  - `LT_TRAFOF_SCARA2` / `LT_TRAFO_SCARA2` + `LT_SCARA2_Jog` / `LT_SCARA2_Jog_Joint`: Robot SCARA 2 khâu phẳng.
  - `LT_TRAFOF_Polar` / `LT_TRAFO_Polar`: Hệ tọa độ cực.
  - ❌ **KHÔNG CÓ** biến đổi 5-axis RTCP, 6-DOF articulated arm, hay Delta.
- **Giao thức streaming `LT_6AxisIpo` & Cấu trúc `BlendStru` (19 tham số trong `AddPoint_conti[k, 0..18]`):**
  - `LineNum`, `DataType` (thẳng 6 trục / cung 2D / xoắn ốc 3D / cung 3D + 3 trục đồng bộ), `CircleDir`, `CircleMode`, `CircleAxisList`, `CircleCycle`, `CricleStopAngle`, `X/Y/Z/U/V/W_EndPos`, `Vel`, `Acc`, `Dec`, `Aux_Pos[0..2]`, `Blend_PL` (`0..10` mức độ làm mượt góc), kèm danh sách DO đồng bộ theo đoạn (`pOutList`/`pOutStateList`).
  - **Handshake nạp điểm cuốn chiếu:** Khi `LT_6AxisIpo.SpareBuffer > 1` → điền `point:BlendStru` → đặt `InputTrigger := TRUE` → gọi `ACT_Robot()` ngay trong chu kỳ đó → hạ `InputTrigger := FALSE` → tăng chỉ số `k`.
- **G-code Robot trong `IpoRobot`:** `LT_6AxisGCodeIpo_file` (XYZUVW) và `LT_6AxisGCodeIpo_file_ABC` (XYZABC).

---

### 4.8 I/O tốc độ cao: High-Speed Compare (`CMP`), Latch (`LTC`/`ORG`/`EZ`) & `PWM`

| Chức năng | FB (`SMC606`) | Cách dùng & State Machine chuẩn |
| :--- | :--- | :--- |
| **High-Speed Compare (`CMP0`/`CMP1` ↔ `OUT16`/`OUT17`)** | `CMP_ClearPara`, `CMP_SetWorkPara`, `CMP_GetWorkPara`, `CMP_SetCmpPos`, `CMP_SetLinearPara`, `CMP_SetFIFOPos`, `CMP_SetFIFOPos_Type2`, `CMP_GetCurState` | **7 mode `SetWorkMode`:** `0`=Off, `1`=`=`, `2`=`<`, `3`=`>`, `4`=FIFO xung thời gian (`CMP_SetFIFOPos`, tối đa **128 điểm**, `SetOutStateTime` 0–20,000,000 µs), `5`=Linear (`CMP_SetLinearPara`, tối đa **128 điểm**), `6`=FIFO mức logic (`CMP_SetFIFOPos_Type2`, tối đa **256 điểm**). `SelCmpSour`: `0`=lệnh, `1`=encoder. **Trình tự:** `CMP_ClearPara(TRUE)` → `CMP_ClearPara(FALSE)` → `CMP_SetWorkPara` → nạp vị trí (`SetCmpPos` / `SetLinearPara` / `SetFIFOPos` chờ `.bDone` rồi tắt `.Exec`) → chạy trục → đọc `CMP_GetCurState.GetFinishedCount`. **Bẫy FIFO:** Điểm nào bị bỏ qua thì mọi điểm sau sẽ không kích hoạt! |
| **High-Speed Latch MỚI — Khuyến nghị (`LTC0..3` ↔ `IN20..23`)** | `HighSpeedLatch_SetWorkMode`, `HighSpeedLatch_SetSource`, `HighSpeedLatch_ReadState`, `HighSpeedLatch_ReadVal`, `HighSpeedLatch_FIFOReadNumber`, `HighSpeedLatch_FIFOReadVal` | **Ánh xạ tự do kênh → bất kỳ trục nào; hỗ trợ cả đơn điểm (`SetMod=0`) & FIFO liên tục 256 mẫu (`SetMod=1`, đọc 32 mẫu/lần `ARRAY[0..31] OF DINT`), lọc nhiễu `SetFilterTime ≥ 1 µs`. Trình tự (`HighSpeedLatch-NEW`):** (1) `SetWorkMode(ClearLatch:=TRUE)` → (2) `SetWorkMode(ClearLatch:=FALSE, SetMod:=0/1, SelFollow:=0/1/2)` → (3) `SetSource(LatchChannel, AxisNum, SetSource:=0 lệnh / 1 encoder)` → (4) Poll `ReadState` / `FIFOReadNumber` → đọc `ReadVal` / `FIFOReadVal`. |
| **High-Speed Latch CŨ (Tránh dùng mới)** | `HighSpeedLatch_SetPara`, `HighSpeedLatch_GetState` → `HighSpeedLatch_Axis_Pos[0..5]` | Chỉ đơn điểm; cố định `LTC0→Axis0`, `LTC1→Axis1`, `LTC2→Axis2`, `LTC3→Axis3~5`; `SelLatchPos` trong project mẫu là `ARRAY[0..2] OF UINT` (khác manual). |
| **ZeroLatch (`ORG`) & EzLatch (`Z`)** | `ZeroLatch_SetPara/GetState` (`ZeroLatch_Axis_Pos[0..5]`), `EzLatch_SetPara/GetState` (`EzLatch_Axis_Pos[0..5]`) | **Trình tự về gốc siêu chính xác (`ZeroLatch`):** `SetPara(Enable:=FALSE)` xóa → `SetPara(Enable:=TRUE, SelFollow:=1, SelLatchPos:=0)` → chạy `MC_MoveVelocity` → khi `GetState.State=TRUE` lưu `ZeroLatch_Axis_Pos[0]` → `MC_Stop` + **nhả khóa `MC_Stop(FALSE)`** → `MC_MoveAbsolute(ZeroLatchPos0)` → `MC_SetPosition(0)`. |
| **PWM (`PWM0`, `PWM1`)** | `PWM_SetVal(PWMNum:=0..1, Enable, Frequency:=1..500000, Ratio:=0..100)` | 2 kênh cách ly 5V; kiểm tra `PWM_SetVal.bError` để tắt nếu vượt dải. |

---

### 4.9 Truyền thông & Bản đồ thanh ghi Modbus HMI

#### A. Bản đồ vùng nhớ Modbus chuẩn (`HMI` lib — chú ý lệch +1 giữa PLC 0-based và HMI 1-based)

| Biến PLC (`HMI` lib) | Kiểu & Địa chỉ `%M` | Địa chỉ Modbus phía HMI / PC | Bước nhảy / Ghi chú |
| :--- | :--- | :--- | :--- |
| `M0..M3999` | `BOOL` (`%MX0.0..%MX499.7`) | `0x_1 .. 0x_4000` | Coil bit (1 bit) |
| `ByteToM[0..499]` | `BYTE` (`%MB500..%MB999`) | `0x_4001 .. 0x_8000` | 4000 bit tiếp theo |
| `DWS[0..4999]` | `INT` (`%MB1000..%MB10998`) | `4x_1 .. 4x_5000` | 16-bit có dấu (stride 1) |
| `DWU[0..4999]` | `UINT` (`%MB11000..%MB20998`) | `4x_5001 .. 4x_10000` | 16-bit không dấu (stride 1) |
| `DDS[0..4999]` | `DINT` (`%MB21000..%MB40996`) | `4x_10001 .. 4x_19999` | 32-bit có dấu (**stride 2**) |
| `DDU[0..4999]` | `UDINT` (`%MB41000..%MB60996`) | `4x_20001 .. 4x_29999` | 32-bit không dấu (**stride 2**) |
| `DR[0..2499]` | `REAL` (`%MB61000..%MB70996`) | `4x_30001 .. 4x_34999` | Float 32-bit (**stride 2**) |
| `DS[0..149]` | `STRING(31)` (`%MB71000..%MB75768`) | `4x_35001 .. 4x_37385` | Chuỗi 32 byte (**stride 16**) |

#### B. Các kênh truyền thông & FB tương ứng

| Giao thức / Kênh | Thư viện & FB chính | Quy trình & Lưu ý quan trọng |
| :--- | :--- | :--- |
| **Ethernet Modbus TCP / PC API** | `SMC_Communication` + `HMI`: `Task_EtherNet` (port 502), `Task_EtherNet_ModbusTCPIP` (1 HMI), `Task_EtherNet_ModbusTCPIP_FB` (đa kết nối), `Task_EtherNet_API` (port cấu hình cho `LTSMC.dll`) | Gọi cyclically mỗi scan. Với `LTSMC.dll` trên PC C#/C++: `smc_board_init(1, 2, "192.168.1.3", 1000000)` → chỉ gọi được `smc_set/get_modbus_0x/4x*` (không có hàm chuyển động). |
| **Raw TCP/IP (Server / Client)** | `TCPIP` + `#IpoLibModule`: `TCP_SetIpAddress` (FW ≥ V1.05 lưu ngay), `TCP_GetIpAddress`, `TCP_SetServer` (1 client), `TCP_SetServer1` (**tối đa 50 client**), `TCP_SetClient`, `TCP_WriteData`, `TCP_ReadData` | Kiểm tra `TCP_GetIpAddress` khớp IP trước khi bật Server/Client; chờ `.Active=TRUE` rồi bật `TCP_ReadData`; khi `.Error=TRUE` phải hạ `Exec:=FALSE` 1 chu kỳ rồi bật lại để reconnect sạch. |
| **Raw UDP/IP** | `TCPIP` + `#IpoLibModule`: `UDP_SetConnect`, `UDP_WriteData`, `UDP_ReadData` | Hỗ trợ broadcast (`255.255.255.0`); đọc `ipFrom`, `uiPortFrom`, `ReadRealSize`. |
| **RS232 (`COM0`)** | Mặc định: Modbus RTU Slave (`ID=8, 115200-8-E-1`, không cần gọi FB). Free Protocol (`SMC606`): `RS232_CloseModbus(TRUE)` → `RS232_Open` → `RS232_Write` / `RS232_Read` → `RS232_Close` | Xóa vùng đệm `dataBuf[Size..127]:=0` nếu gói mới ngắn hơn gói cũ. |
| **RS485** | Modbus (`SMC_Communication`): `Task_RS485(m_SlaveID:=8, m_Timeout:=T#5000ms, m_Baudrate:=9600, m_ByteSize:=8, m_StopBits:=0, m_Parity:=0)`. Free Protocol (`RS485` lib): `RS485_Open/Write/Read/Close` | Mặc định là Free Protocol; `m_Timeout` Modbus phải khớp HMI. |
| **CAN Cascade (Nối tầng nhiều SMC606)** | `CAN_CQ` + `CAN API`: `CAN0/1_LocalNodeID`, `CAN0/1_Baudrate`, `CAN0/1_Ini`, `CAN0/1_Rece`, `CAN0/1_send`, `CAN0/1_GetBusDiagnosis`, `CAN0/1_ResetBusAlarm`, `CAN0/1_Close`, `CAN0/1_Data[1..32].CAN_DataIn/Out[0..7]` | **Chế độ P2P:** S201-2/3 OFF, Node A dùng `CAN0_*` (ID=1), Node B dùng `CAN1_*` (ID=2). **Chế độ Bus (tới 31 slave):** S201-2/3 ON (nối tắt CAN0+CAN1), tất cả chỉ gọi `CAN0_*`, truyền 8 byte/node. Luôn có khối xử lý lỗi `GetBusDiagnosis → ResetBusAlarm → (nếu lỗi) Close`. |
| **CANopen Master** | Device Tree: `CANbus` → `CANopen_Manager` → Slave EDS (`EM32DX-C1/C2/C4`, `EM96DX-C1`, `EM06AX-C1`, `DM556-CAN`...) + `CANOpenLib` (`LT_CANOpen_*`) | Ánh xạ trực tiếp biến I/O / AD / DA vào PDO (vd `EM32DX-C1`: SW0 baud 125k–1M, SW1 Node ID 1–15, SW2 mức khởi tạo + điện trở đầu cuối 120Ω, PDO `0x6100`/`0x6300`). |
| **EtherCAT Master** | Device Tree: `EtherCAT_Master` (`eth1`) → Slave ESI (`EM32DX-E1/E4`, `EM06AX-E1`, `L6E`, `DM3E`, `MADHT1105B01`...) | **BẮT BUỘC** gán `EtherCAT_Task` chung với `MainTask` (`prio=0`) và đặt `Always update variables = Enabled 2`; vẫn giữ `PD606_IO_Cmd` nếu dùng thêm tài nguyên on-board. |

---

### 4.10 Hệ thống & Quản lý File (`FileManage`, `PersistentVars`, `SysDateTime`, `Sys_FunctionMask`)

| Chức năng | Thư viện & FB | Lưu ý triển khai |
| :--- | :--- | :--- |
| **Thư mục `UsrData` (G-code / dữ liệu)** | `FileManage`: `CreatDir`, `FileWrite`, `FileWriteAppend`, `FileRead`, `FileCopy`, `FileRename`, `FileDelete`, `FileDeleteAll`, `GetFileInformation`, `GetDirectoryFile`, `UDisk_CopyToUDisk`, `UDisk_CopyFromUDisk`, `UDisk_GetDirectoyFile` | Chạy trong Task riêng **`Task_FileManage = 250ms, prio=20`**, kích cờ từ `MainTask` rồi tự hạ cờ sau 1 lần gọi. USB bắt buộc định dạng **FAT**. |
| **Thư mục `UsrConfig` (cấu hình)** | `FileManage`: `ConfigFile_Write`, `ConfigFile_WriteAppend`, `ConfigFile_Read`, `ConfigFile_GetDirectoryFile`, `ConfigFile_CopyToUDisk`, `ConfigFile_CopyFromUDisk`, `ConfigFile_Del` | Cấu trúc 2 Task y hệt `UsrData`. |
| **Biến lưu mất điện** | `VAR_GLOBAL PERSISTENT RETAIN` (64 KB) | Chỉ khai báo kiểu **32-bit/64-bit** (vd `D_INT: ARRAY[0..8] OF DINT`). |
| **Đồng hồ thời gian thực (RTC)** | `sysDateTime`: `Get_DateAndTime_1(Exec => Year, Month, Day, Hour, Minute, Second, Error, ErrorID)`, `Set_DateAndTime` | Cần pin đồng xu để lưu giờ khi tắt nguồn. |
| **Tắt tính năng FPGA dư thừa** | `SMC606.Sys_FunctionMask(Close_PWM01, Close_PWM23, Close_Handwheel, Close_EzLatch, Close_HighLatch, Close_ZeroLatch, Close_CMP0, Close_CMP1, Close_ModbusStrClear)` | Giúp giảm tải CPU khi không dùng các khối phần cứng tốc độ cao. |
| **Đọc phiên bản & điều khiển LED** | `SMC606`: `Get_ControllerVer_Hex`, `Get_CPUID`, `Get_HardWareVer_Hex` (FPGA), `Get_SoftWareVer_Hex` (ARM); `LED_Alarm`, `LED_Run`, `LED_CanStatus`, `LED_CanLink` | Yêu cầu gọi kèm `PD606_IO_Cmd`. |

---

### 4.11 Tra cứu nhanh mã lỗi trọng yếu

| Nhóm mã lỗi | Dải số | Các mã hay gặp nhất & Ý nghĩa |
| :--- | :--- | :--- |
| **`GVL_mPLC_M606_ErrID`** (`SMC606` / phần cứng) | `9900..9985` | `9900`: No error; `9901..9906`: Lỗi tham số trục/kênh/tần số/PWM/CMP/Latch; `9910+`: Lỗi giao tiếp FPGA / `M_Trg` chưa cấu hình; `9950+`: Lỗi RS232/TCP/UDP/File |
| **`SMC_ERROR`** (`SM3_Basic` PLCopen) | `0..5002` | `0`: No error; `10`: Axis not powered; `12`: Soft limit exceeded; `184`: **`SMC_BLOCKING_MC_STOP_WASNT_CALLED`** (quên gọi `MC_Stop(Execute:=FALSE)`); `201+`: Lỗi tham số tốc độ/gia tốc (`=0`); `1000+`: Lỗi Cam/Gear/CNC |
| **`ERR_CODE_DMC1`** (`MCLA_INPOL` / `IpoLib` / `IpoRobot`) | `20000..20059` | `20000`: OK; `20001..20010`: Chưa Init / chưa Open_List / trục chưa Enable / sai `IpoCycle` (`=0`); `20011..20025`: Tràn buffer / tham số cung tròn không hợp lệ / `RoundDiameter`/`Limit*` bằng `0`; `20030+`: Lỗi file G-code không tồn tại hoặc sai cú pháp dòng `N` |
| **Kết nối IDE / Ethernet** | `8`, `258` | `8` / `258` (Timeout): Sai subnet với `192.168.1.3` hoặc trùng IP trên cùng mạng LAN |

---

## 5. Chỉ mục đính kèm PDF & Danh mục đầy đủ 73/73 Project mẫu

### 5.1 Bảng hướng dẫn: "Cần làm phân hệ X → Đính kèm PDF nào & Mở ví dụ nào?"

*(Thư mục PDF: `smc606 docs/SMC600_IEC/` — Thư mục mã nguồn đã export: `smc606 docs/SMC600_IEC_Exported/`)*

| Phân hệ cần thiết kế / lập trình | PDF nên đính kèm thêm (và chương/trang trọng yếu) | Ví dụ mẫu ưu tiên mở trong `SMC600_IEC_Exported/` |
| :--- | :--- | :--- |
| **Đấu nối phần cứng, chân DB25, nguồn, cực tính, chọn model** | `Leadshine SMC600 Series Motion Controller (IEC Version) User Manual V2.0.pdf` (Ch. 1–4, Phụ lục chân) | `General-Purpose IO Functionality\Input`, `Servo-specific functions\Sevon` |
| **Cài IDE, cập nhật Device/Lib `3.5.9.50`, Trace, Simulation, tạo Library** | `Leadshine SMC IEC Studio User Manual V2.1.pdf` (Ch. 4.3.3, 4.9–4.10 pp.59–60 & 73–74; Ch. 6.8 Trace; Ch. 7 Library) | `Quick Start\AddSum`, `Quick Start\AddSum0` |
| **Cú pháp ST/LD/FBD/SFC/IL & lệnh PLC cơ bản** | `Leadshine SMC IEC Studio Basic Instruction Manual V2.0.pdf` (Ch. 2–3) | `Quick Start\AddSum`, `General-Purpose IO Functionality\Output` |
| **I/O chung, Servo, Encoder, HandWheel, PWM, CMP, Latch, Limit, Retain, RTC, FileManage** | `Leadshine SMC600 Series Motion Controller (IEC Version) Programming Manual V2.1.pdf` (Ch. 3–7 & Phụ lục A/B) | `Latch function\HighSpeedLatch-NEW`, `Latch function\ZeroLatch`, `High-speed comparison function\Queue Mode`, `File operation functions\FileManage_UsrData`, `System Functions\PersistentVars` |
| **Truyền thông (Modbus TCP/RTU, `LTSMC.dll` API, Raw TCP/UDP, RS232, RS485, CAN Cascade)** | `Programming Manual V2.1.pdf` (Ch. 8–10 & Phụ lục A bảng chân `TCPIP`/`RS485`/`CAN_CQ`/`SMC_Communication`) | `Modbus over Ethernet\EthernetModbus`, `TCPIP\TCPIP-Server.project`, `TCPIP\TCPIP-Client`, `UDPIP\UDPIP-Terminal`, `CAN Cascaded Communication\Bus-based\CAN_JiLian_A`, `RS-485 communication function\RS485-Modbus` |
| **Mở rộng CANopen (`EM32DX-C1`, `EM06AX-C1`) & EtherCAT** | `EM32DX-C1_UM.pdf` + `Programming Manual V2.1.pdf` (Ch. 9–10) | `CANOpen\CanopenIO`, `CANOpen\CanopenAD`, `EtherCAT\EtherCAT_IO`, `EtherCAT\EtherCAT_AD` |
| **Chuyển động đơn trục, Homing, Gear, Cam, PVT** | `Leadshine SMC600 Series Motion Controller (IEC Version) – Motion Instruction Manual V2.0.pdf` (Ch. 1–4) | `Single-axis motion\Homing`, `Single-axis motion\MoveAbsChangePosVel`, `Synchronous motion\Electronic Cam\CAMOrder`, `Synchronous motion\Electronic Gear\GearInPos`, `PVT\PT` |
| **Nội suy Line / Circle / Helical / Ellipse / Sequence / G-code** | `Motion Instruction Manual V2.0.pdf` (Ch. 5 `IpoLib` & Phụ lục A) | `Interpolated motion\Linear interpolation motion\4Axis_Line_Rel`, `Circular-helical interpolation\3Axis_Circle_Helical_Abs`, `G-code continuous interpolation\FILE\3Axis_G_File`, `Continuous interpolation\3Axis_Sequence` |
| **Nội suy đoạn ngắn Look-Ahead 5000 đoạn (`MCLA_INPOL`)** | `Motion Instruction Manual V2.0.pdf` (Ch. 7 `MCLA_INPOL` & Phụ lục mã lỗi `ERR_CODE_DMC1`) | `Look-ahead continuous interpolation for short line segments\LookAhead0` |
| **Nội suy liên tục 6 trục & Robot (`IpoRobot`)** | `Motion Instruction Manual V2.0.pdf` (Ch. 6 `IpoRobot`) | `Robot Locomotion Capabilities\6-axis continuous interpolation in a Cartesian coordinate system\Continuous interpolation` |
| **So sánh chuyển sang SMC606-BAS (`LTSMC.dll` / BASIC)** | `SMC600 Series (BASIC Version) User Manual V1.0(Hardware Bible).pdf` + `Motion Controller API Function Programming Manual V1.5(Host Computer API).pdf` | `smc606 docs\SMC608-BAS_DLL\LTSMC_头文件_20210514\VC\LTSMC.h` |

---

### 5.2 Danh mục kiểm kê toàn bộ 73/73 Project mẫu (`SMC600_IEC_Exported/`)

*(Trạng thái export: **70 XML đầy đủ + 73 MD đầy đủ**; 3 project `[PARTIAL]` đã kiểm chứng bổ sung 100% qua `.md`, chuỗi nội bộ `.project` và hình chụp trong Programming Manual V2.1.)*

| # | Đường dẫn Project (`.project`) | Ngôn ngữ | Thư viện / FB & Điểm đặc thù trọng yếu |
| :-: | :--- | :---: | :--- |
| 1 | `CAN Cascaded Communication\Bus-based\CAN_JiLian_A.project` | ST | `CAN_CQ`+`CAN API`: Master Bus ID=1 trao đổi 8 byte với ID=2 & ID=3 qua `CAN0_*` |
| 2 | `CAN Cascaded Communication\Bus-based\CAN_JiLian_B.project` | ST | `CAN_CQ`+`CAN API`: Slave Bus ID=2 nhận/gửi với Master ID=1 qua `CAN0_*` |
| 3 | `CAN Cascaded Communication\Bus-based\CAN_JiLian_C.project` | ST | `CAN_CQ`+`CAN API`: Slave Bus ID=3 nhận/gửi với Master ID=1 qua `CAN0_*` |
| 4 | `CAN Cascaded Communication\P2P-style\CAN_JiLian_A.project` | ST | `CAN_CQ`+`CAN API`: Node A P2P dùng `CAN0_*` (ID=1 → ID=2) |
| 5 | `CAN Cascaded Communication\P2P-style\CAN_JiLian_B.project` | ST | `CAN_CQ`+`CAN API`: Node B P2P dùng `CAN1_*` (ID=2 → ID=1) |
| 6 | `CANOpen\CanopenAD.project` | ST | CANopen Master + `EM06AX-C1` (ánh xạ PDO `CANopen_AD0`/`CANopen_DA0`) |
| 7 | `CANOpen\CanopenIO.project` | ST | CANopen Master + `EM32DX-C1` (ánh xạ PDO `CANopen_In0`/`CANopen_OUT0`) |
| 8 | `Encoder\Encoder.project` | ST+LD | `Encoder_SetWorkMode(1=P/D)`, đọc `Axis_Encoder[0]`, xóa `Encoder_SetVal` |
| 9 | `EtherCAT\EtherCAT_AD.project` | ST | EtherCAT Master + `EM06AX-E1` (`AD_NUM:=65`, `DA_OUT0`, `AD_IN0`) + `PD606_IO_Cmd` |
| 10 | `EtherCAT\EtherCAT_IO.project` | LD | EtherCAT Master + `EM32DX-E1` (`EtherCAT_IN0`→`EtherCAT_OUT0`) + `PD606_IO_Cmd` |
| 11 | `File operation functions\FileManage_UsrConfig.project` | ST | 2 Task (`4ms` + `250ms prio=20`); 7 lệnh `ConfigFile_*` trên `UsrConfig` + USB |
| 12 | `File operation functions\FileManage_UsrData.project` | ST+LD | 2 Task (`4ms` + `250ms prio=20`); 13 lệnh `CreatDir`/`File*`/`UDisk_*` trên `UsrData` |
| 13 | `General-Purpose IO Functionality\Input.project` | ST | `PD606_IO_Cmd`, đọc `IN[0]` (low-active), chạy đèn đuổi `OUT[0..17]` |
| 14 | `General-Purpose IO Functionality\Output.project` | LD | `PD606_IO_Cmd`, nháy `OUT[0]` bằng `TP(2s)` + `TOF(1s)` |
| 15 | `HMI-RS232 Functionality\Modbus-RS232.project` | ST+LD | `HMI` (`M0..M3`, `DWS[0]`, `DDS[0..11]`), con trỏ trục `SelAxis^`, RS232 Modbus mặc định |
| 16 | `High-speed comparison function\Greater-than mode\Greater-than mode.project` | ST+LD | `CMP_GetWorkPara`, `CMP_ClearPara`, `CMP_SetWorkPara(Mode=3)`, `CMP_SetCmpPos` |
| 17 | `High-speed comparison function\Linear mode\Linear mode.project` | ST+LD | `CMP_SetWorkPara(Mode=5)`, `CMP_SetCmpPos`, `CMP_SetLinearPara`, `CMP_GetCurState` |
| 18 | `High-speed comparison function\Queue Mode\Queue Mode.project` | ST+LD | `CMP_SetWorkPara(Mode=4)`, `CMP_SetFIFOPos` (chờ `.bDone`), `CMP_GetCurState` |
| 19 | `Interpolated motion\Circular interpolation\2Axis_Circle_Abs.project` | ST+LD | `LT_2AxisCircleAbs` (Mode 2 bán kính `CircleRadiual`; lưu ý có lỗi nhảy bước CASE) |
| 20 | `Interpolated motion\Circular-helical interpolation\3Axis_Circle_Helical_Abs.project` | ST+FBD+LD | `LT_2AxisCircleAbs_Helical` (`RunCycle:=3`, `HelicalPos`, `IpoCycle:=4000`) |
| 21 | `Interpolated motion\Continuous interpolation\3Axis_Sequence.project` | ST+FBD+LD | `LT_3AxisMoveSequence` (`ARRAY[0..MoveSequence_MAX]`, `RoundDiameter:=100`) |
| 22 | `Interpolated motion\Elliptic interpolation\2Axis_Elipses_Abs.project` | ST+LD | `LT_2AxisEllipsesAbs` (2 nửa elip góc `K:=0` & `K:=90`, `Rcorp:=0.8`) |
| 23 | `Interpolated motion\Follow the movement\2Axis_FollowMoveRel.project` | ST+LD | `LT_LineFollowRel` (Master `Axis_0`, Slave `Axis_1`, `EndPos[0..1]`) |
| 24 | `Interpolated motion\G-code continuous interpolation\CODE\3Axis_G_Code.project` | ST+FBD+LD | `LT_3AxisGCode` chạy đối tượng CNC nội bộ `ADR(CNC_1)` |
| 25 | `Interpolated motion\G-code continuous interpolation\FILE\3Axis_G_File.project` | ST+FBD+LD | `LT_3AxisGCode_File` chạy file `'XYZ.g'` (`FF` cho G00, `F` cho G01) |
| 26 | `Interpolated motion\Linear interpolation motion\4Axis_Line_Rel.project` | ST+FBD+LD | `LT_4AxisLineRel` (2 đoạn liên tiếp; trục 0–2 3D, trục 3 đồng bộ) |
| 27 | `Interpolated motion\Linear interpolation with adjustable speed\2Axis_Line_Rel_ChangeSpeed.project` | ST+FBD+LD | `LT_2AxisLineRel_Ratio` đổi `VelRatio` trực tuyến `0.5 → 1.5 → 1.0` |
| 28 | `Interpolated motion\Single-axis, fixed-point, constant-speed\PositionToVelocity.project` | ST+LD | `LT_PositionToVelocity` chuyển tiếp 2 đoạn tốc độ liên tục |
| 29 | `Latch function\EzLatch.project` | ST+LD | `EzLatch_SetPara`, `EzLatch_GetState`, đọc `EzLatch_Axis_Pos[0]` |
| 30 | `Latch function\HighSpeedLatch-NEW.project` | ST+LD | **API mới khuyến nghị:** `HighSpeedLatch_SetWorkMode/SetSource/ReadState/ReadVal` |
| 31 | `Latch function\HighSpeedLatch.project` | ST+LD | `[PARTIAL XML, MD OK]` API cũ: `HighSpeedLatch_SetPara/GetState` (`arSelLatchPos:ARRAY[0..2]`) |
| 32 | `Latch function\ZeroLatch.project` | ST+LD | `ZeroLatch_SetPara/GetState` + dừng `MC_Stop` + nhả khóa + quay về `ZeroLatchPos0` + `MC_SetPosition(0)` |
| 33 | `Limit function\EL.project` | ST+LD | Bật giới hạn cứng `Axis_SetHardLimit[0]:=1` với `MC_MoveRelative` |
| 34 | `Limit function\SL.project` | ST+LD | Tắt hard limit, bật soft limit `Axis_0.bSWLimitEnable`, `fSWLimitNegative/Positive` |
| 35 | `Look-ahead continuous interpolation for short line segments\LookAhead0.project` | ST+FBD | `MCLA_INPOL` đầy đủ 8 bước trong task **`2ms prio=0`** (`Sample_period:=2.0`, 3 cung tròn) |
| 36 | `Modbus over Ethernet\EthernetModbus.project` | ST | `Task_EtherNet_ModbusTCPIP` + `HMI` (`DWS[0..17]`→`OUT[0..17]`) + `LED_Run` (+ demo PC C# `LTSMC.dll`) |
| 37 | `PVT\AT.project` | ST+LD | `MC_AccelerationProfile` (`MC_TA_REF`, `ARRAY[1..100] OF SMC_TA`) |
| 38 | `PVT\PT.project` | ST+LD | `MC_PositionProfile` (`MC_TP_REF`, `ARRAY[1..100] OF SMC_TP`) |
| 39 | `PVT\VT.project` | ST+LD | `MC_VelocityProfile` (`MC_TV_REF`, `ARRAY[1..100] OF SMC_TV`) |
| 40 | `PWM\PWM.project` | ST+LD | `PWM_SetVal` cho `PWM0` (10 Hz, 30%) và `PWM1` (100 Hz, 50%) |
| 41 | `Quick Start\AddSum.project` | ST | Thuật toán sắp xếp mảng 5 phần tử `FOR..IF` cơ bản |
| 42 | `Quick Start\AddSum0.project` | LD | `[PARTIAL XML, MD OK]` LD cộng tổng số lẻ `1+3+...+99=2500` (Programming Manual pp.19–20) |
| 43 | `RS-485 communication function\RS485-Modbus.project` | ST+FBD+LD | `Task_RS485(ID=8, 9600-8-N-1, T#5000ms)` + `HMI` + con trỏ trục `SelAxis^` |
| 44 | `RS-485 communication function\RS485-NoProtocol.project` | ST | `RS485` lib: `RS485_Open/Write/Read/Close` (9600-8-N-1, tự do) |
| 45 | `RS232 Communication\RS232.project` | ST | `RS232_CloseModbus(TRUE)` → `RS232_Open/Write/Read/Close` (115200-8-E-1) |
| 46 | `Reset axis\RESETAXIS.project` | ST+LD | Reset trục ảo sau lỗi Soft Limit: `MC_ReadStatus` → `TON(1s)` → `LT_ResetVirtualAxis` |
| 47 | `Robot Locomotion Capabilities\6-axis continuous interpolation in a Cartesian coordinate system\Continuous interpolation.project` | ST+FBD+CFC | `IpoRobot` task **`5ms`**: `LT_TRAFOF_Geo` → `LT_6AxisIpo` (`BlendStru` 19 cột) → `LT_TRAFO_Geo` |
| 48 | `Servo-specific functions\Alrm.project` | ST+LD | `[PARTIAL XML, MD OK]` `Axis_SetSpecialIOState` + bắt `Axis_Alrm[0]` → gọi `MC_Stop0` |
| 49 | `Servo-specific functions\RESET.project` | ST+LD | `Axis_ClearWarning(AxisNum:=0, Enable:=TRUE)` |
| 50 | `Servo-specific functions\SEN.project` | ST+LD | `Axis_AbsEncoderState` + `Axis_AbsEncoderSet` (chân `SEN` Yaskawa) |
| 51 | `Servo-specific functions\Sevon.project` | ST+LD | Vòng `FOR` gọi `Axis_SetServOn(AxisNum:=0..5, Enable:=TRUE)` |
| 52 | `Single-axis motion\HandWheel.project` | ST+FBD+LD | `HandWheel_SetWorkMode`, `HandWheel_GetPara` (đổi tỉ lệ `1/2/4`→`1/10/100`), 6× `HandWheel_SetAxisMove` |
| 53 | `Single-axis motion\Homing.project` | ST+FBD+LD | `SMC_Homing` (`bReferenceSwitch:=NOT Axis_Org[0]`, `FAST_BSLOW_S_STOP`) |
| 54 | `Single-axis motion\MoveAbsChangePosVel.project` | ST+LD | `MC_MoveAbsolute` → sau `TON(2s)` kích `LT_MoveAbsChangePosVel` đổi đích & tốc độ |
| 55 | `Single-axis motion\MoveAdditive.project` | ST+LD | `MC_MoveRelative` → sau `TON(2s)` kích `MC_MoveAdditive` cộng thêm hành trình |
| 56 | `Single-axis motion\MoveChangeVel.project` | ST+LD | `MC_MoveVelocity` → sau `TON(2s)` kích `LT_MoveChangeVel` đổi tốc độ & đảo chiều |
| 57 | `Single-axis motion\MoveENC.project` | LD | `Encoder_SetWorkMode(Enc=1, AB)` + `Encoder_SetAxisMove` (lọc `FilterPara:=5`) |
| 58 | `Single-axis motion\MoveRelative.project` | ST+FBD+LD | `MC_MoveRelative` chạy tiến/lùi 2 bước có nghỉ giữa |
| 59 | `Single-axis motion\MoveStartVel.project` | ST+FBD+LD | `SingleAxisLib`: `LT_MoveAbs`, `LT_MoveRel`, `LT_MoveVel` có `StartVel`/`EndSecondVel` |
| 60 | `Single-axis motion\MoveSuperImposed.project` | ST+LD | `MC_MoveRelative` → sau `TON(2s)` kích `MC_MoveSuperImposed` chồng dịch chuyển |
| 61 | `Single-axis motion\MoveVel.project` | ST+FBD+LD | 2 instance `MC_MoveVelocity` đảo chiều trực tiếp + dừng `MC_Stop` |
| 62 | `Synchronous motion\Electronic Cam\CAM.project` | ST+FBD+LD | Bảng cam đồ họa `ExampleCam` + `MC_CamTableSelect`/`MC_CamIn`/`SMC_GetTappetValue`/`MC_CamOut` |
| 63 | `Synchronous motion\Electronic Cam\CAMOrder.project` | ST+FBD+LD | Tạo cam động bằng code (`DUT_CAMTABLE` + `MC_CAM_REF`) + quy trình thoát `CamOut`→`MC_Stop` sạch |
| 64 | `Synchronous motion\Electronic Gear\Gear.project` | ST+FBD+LD | 1 Master (`Axis_0`) kéo 2 Slave (`Axis_1` tỉ số `-2/1`, `Axis_2` tỉ số `1/2`) qua `MC_GearIn` |
| 65 | `Synchronous motion\Electronic Gear\GearInPos.project` | ST+FBD+LD | `MC_GearInPos` đồng bộ pha chính xác tại `MasterSyncPosition`/`SlaveSyncPosition` |
| 66 | `System Functions\CLOSE.project` | LD | `Sys_FunctionMask(Close_PWM01:=TRUE, ...)` tắt khối FPGA không dùng |
| 67 | `System Functions\Light.project` | ST | Nháy 4 đèn mặt trước (`LED_Alarm`, `LED_Run`, `LED_CanStatus`, `LED_CanLink`) |
| 68 | `System Functions\PersistentVars.project` | ST | GVL `save_data` lưu mất điện `D_INT : ARRAY[0..8] OF DINT` |
| 69 | `System Functions\READ.project` | LD | `Get_ControllerVer_Hex`, `Get_CPUID`, `Get_HardWareVer_Hex`, `Get_SoftWareVer_Hex` |
| 70 | `System Functions\SystemTime.project` | ST | `sysDateTime.Get_DateAndTime_1` ghi `Year..Second` ra thanh ghi HMI `DWU[0..5]` |
| 71 | `TCPIP\TCPIP-Client.project` | ST+CFC | `TCP_SetIpAddress`/`GetIpAddress` + `TCP_SetClient` + `TCP_WriteData`/`ReadData` + auto-reconnect |
| 72 | `TCPIP\TCPIP-Server.project.project` | ST+CFC | `TCP_SetIpAddress`/`GetIpAddress` + `TCP_SetServer` (port 5000) + `TCP_WriteData`/`ReadData` |
| 73 | `UDPIP\UDPIP-Terminal.project` | ST+CFC | `UDP_SetConnect` (port 5000) + `UDP_WriteData` (port 5010) + `UDP_ReadData` |
