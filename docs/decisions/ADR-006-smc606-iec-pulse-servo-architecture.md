# ADR-006: Kiến trúc Điều khiển Máy Chấn Điện Servo Mô-đun (Tối ưu Chi phí `6+1` Trục & Lộ trình Mở rộng `16 Khe Trục / Automation`) trên `Leadshine SMC606-IEC`

- **Trạng thái:** `APPROVED_BY_USER` (Cập nhật v2.0 ngày 2026-11-24; mở rộng cho Giai đoạn sau `v0.1.0-offline-mvp`, thay thế giả định `SMC606-BAS` trong `ADR-004` cho nhánh phần cứng thực tế mà không sửa đổi file `ADR-004` đã niêm phong checksum)
- **Ngày lập / Cập nhật:** 2026-11-24
- **Liên quan:** [01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md](../simulation-handoff/01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md), [smc606-iec-capability-playbook.md](../hardware/smc606-iec-capability-playbook.md), [research-electric-servo-pressbrake-and-linear-scales.md](../hardware/research-electric-servo-pressbrake-and-linear-scales.md), [PARAMETERS-QUIT-B01](../approved/PARAMETERS-QUIT/B01/SPEC.md)

## 1. Bối cảnh
Trong giai đoạn MVP Offline (`v0.1.0-offline-mvp`), `ADR-004` giả định sử dụng board `SMC606-BAS` chạy script BASIC thông dịch và khóa cứng hai phân khu tham số máy (`Controller / Drive` và `Calibration / Limits`) ở trạng thái `NO_SCHEMA`.

Chủ dự án đã chốt định hướng sản phẩm cho dòng **Máy Chấn Điện Thuần Servo (`All-Electric Servo Press Brake`)** vừa tối ưu chi phí tủ điện ở cấu hình thương mại tiêu chuẩn (`0 USD` module mở rộng phụ), vừa sẵn sàng mở rộng số trục và tích hợp tự động hóa (`Robotic Bending Cell`, `Sheet Followers`, `In-Process Angle Sensor`) mà không phải đập đi viết lại phần mềm hay giao thức truyền thông:
1. **Bộ điều khiển chuyển động:** **Leadshine `SMC606-IEC`** (ARM 1 GHz + Linux + FPGA + CODESYS V3.5 SoftMotion / `IEC 61131-3 ST + LD` + `PLCopen`, IP mặc định `192.168.1.3`). Tuyệt đối **không dùng G-code**; điều khiển bằng **Bảng Tham số Bước Chấn (`Structured Step Recipe`)** và **Máy trạng thái thời gian thực `2 ms`**.
2. **Chuỗi cơ khí trục chấn đứng:** `AC Servo Motor (có phanh từ 24VDC)` $\rightarrow$ `Hộp số giảm tốc` $\rightarrow$ `Puly + Dây đai răng (Timing Belt)` $\rightarrow$ `Vitme tải nặng`, chuẩn công nghiệp **2 vitme hai bên (`Dual Gantry Y1 + Y2`)** *(vẫn giữ tương thích lùi cấu hình 1 vitme `Single Y` cho máy mini)*.
3. **Chiến lược Phần cứng Mô-đun `0 USD` Module Mở rộng ở Giai đoạn 1:** Phân vai độc lập 4 kênh tích hợp sẵn trên mặt board (`6× DB25 FPGA` + `LAN Ethernet` + `RS485` + `CAN0 CANopen`), giữ trống hoàn toàn cổng **`eth1 (EtherCAT Master)`** làm xa lộ nâng cấp Giai đoạn 2–3.

## 2. Quyết định Kiến trúc

### 2.1 Phân vai 5 Kênh Vật lý & Ba Gói Cấu hình Máy Dùng Chung 1 Bộ Code
1. **Gói Phổ thông Tối ưu BOM (`4–5` trục — `100% DB25`):** `Axis_0 = Y1`, `Axis_1 = Y2`, `Axis_2 = X`, `Axis_3 = R`, `Axis_4 = CROWN` (xung `Pulse/Dir` thường, dư `Axis_5`; ngón `Z1, Z2` trượt tay khóa nhanh `Quick-Lock`).
2. **Gói Chuẩn Công Nghiệp Đủ Trục (`6 + 1 = 7` trục — `0 USD` module mở rộng PLC):**
   - `DB25 Axis_0..5`: Kín 6 trục `Y1, Y2, X, R, Z1, Z2`.
   - Trục thứ 7 **`CROWN`** (chỉ định vị điểm tĩnh trước nhát chấn): Đấu thẳng bộ Step vòng kín / Servo tích hợp **`CANopen` vào cổng `CAN0` có sẵn trên `SMC606-IEC`** (ưu tiên số 1 về chi phí & độ ổn định vì không tốn tiền mua module xung `EM02DP-E1`, không tranh chấp bus `RS485` của `Y1/Y2` và không chiếm tải `MainTask 2ms`).
3. **Gói Cao cấp Mở rộng & Tự động hóa (`8 – 12+` trục qua `eth1 EtherCAT`):**
   - Toàn bộ Bản đồ Thanh ghi Modbus `DDS[]` và mảng trục trong PLC (`ARRAY[0..15] OF POINTER TO AXIS_REF_SM3`) được quy hoạch sẵn **16 Khe Trục cố định (`Slot 0..15`: `Y1, Y2, X/X1, R/R1, Z1, Z2, CROWN, X2, R2, SF1, SF2, Y3, Y4, AUX1..3`)**.
   - Khi mở rộng lên cữ sau 6 trục (`X2, R2`), tay đỡ phôi tự động phía trước (`SF1, SF2` chạy `MC_CamIn` bám theo `Y1/Y2`), hoặc đa vitme (`Y3, Y4`), chỉ cần nối chuỗi Servo `EtherCAT CoE` vào cổng `eth1` và bật cờ `Enabled` mà không đổi giao thức PC $\leftrightarrow$ PLC. *(Trần tối ưu của 1 CPU ARM 1 GHz là `≤ 10–12 trục`; vượt ngưỡng này nối tầng qua `CAN1 Cascade` hoặc nâng lên IPC CODESYS đa nhân giữ nguyên mã nguồn `ST`).*

### 2.2 Cổng Chờ Tự Động Hóa & Robotic Bending Cell Ngay Trong Máy Trạng Thái Chu Trình
Máy trạng thái chu trình chấn trong `SMC606-IEC` hỗ trợ cả **`TriggerMode = OperatorPedal`** và **`TriggerMode = RobotAutoCell`** thông qua **3 cổng bắt tay chuẩn (`H1: ReadyToLoad/PartSeated`, `H2: AtPinchPointClamped + BackgaugeRetract`, `H3: AtBdcWaitRobotGrip`)** cùng nhánh chờ **Đo góc trực tuyến & Chấn bù (`AngleCheckReHit`)**. Ở chế độ chạy tay thông thường, các cổng Robot được bypass mượt (riêng `H2` cho phép thợ bật tùy chọn dừng nhấp tại điểm kẹp tôn để soi vạch lấy dấu).

### 2.3 Phản hồi Kép (`Có Thước Quang` & Dự phòng `Limp-Home Servo OA/OB`) + Quản lý Lực `RS485`
- **Phản hồi `Y1, Y2` (tuân thủ `MG08`):** Mặc định dùng **2 thước quang `RS-422 ABZ` (`WithLinearScale`)** gắn trên giá chữ C độc lập + chốt gốc FPGA `EzLatch` + giám sát lệch dầm & trượt dây đai; giữ chế độ **`WithoutLinearScaleServoOaOb`** (`OA±/OB±/OZ±` từ Drive + bù độ lún đàn hồi `mm/Tấn`) cho máy mini và làm chế độ chạy dự phòng khẩn khi hỏng thước quang ngoài xưởng.
- **Quản lý lực chấn trên hệ xung chiều:** Cổng **`RS485`** dành riêng nối `Modbus RTU` xuống Servo Drive `Y1, Y2` (`Tier 2`) để ghi `% Max Torque` và đọc `% tải thực + nhiệt độ` mà không tốn module Analog (vẫn giữ tùy chọn `Tier 1 Fixed` và `Tier 3 Analog EM06AX`).

### 2.4 Giao tiếp Đa Nền Tảng `Windows x64` & `Ubuntu Linux x64` + Bảo vệ An toàn Bắt buộc
- `Pressbrake.Core` giao tiếp điểm–điểm với `SMC606-IEC` (`192.168.1.3:502`) bằng C# thuần qua `Modbus TCP` (mảng `DDS[]` 32-bit `DINT` + `CRC32`), không dùng `LTSMC.dll`.
- Mạch an toàn cứng độc lập (`E-Stop + Laser AOPD + Anti-Panic Pedal + Robot E-Stop`) ngắt trực tiếp `STO` và đóng phanh từ 24VDC (`BRK-OFF` từ Drive). Code `ST` trên PLC tuân thủ 15 quy tắc Playbook (`PD606_IO_Cmd` cuối chu kỳ, nhả khóa `MC_Stop(Execute:=FALSE)`, Retain 32-bit + `CRC32`, ngắt đồng thời `MC_GearOut + MC_Stop` khi vi phạm `CriticalSkewTripMm` hoặc `MaxBeltSlipMm`).
