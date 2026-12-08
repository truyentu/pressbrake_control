# ĐẶC TẢ KIẾN TRÚC ĐIỀU KHIỂN TỔNG QUÁT, LỘ TRÌNH MỞ RỘNG 16 TRỤC & TỰ ĐỘNG HÓA MÁY CHẤN ĐIỆN SERVO
*(Phiên bản v2.0 — Kim chỉ nam cho cả Hệ điều khiển `Pressbrake.Core + SMC606-IEC` lẫn Project `3D Machine Simulation / Digital Twin`)*

- **Hệ thống mục tiêu:** Máy chấn tôn CNC thuần điện (**All-Electric Servo Press Brake**) dùng chuỗi truyền động `AC Servo -> Hộp số hành tinh -> Puly & Timing Belt -> Vitme bi tải nặng`.
- **Chiến lược Kiến trúc ("1 Bộ Phần Mềm Mô-đun — 3 Thế Hệ Phần Cứng Mở Rộng"):**
  - **Cấu hình cơ sở tối ưu chi phí (`0 USD` module mở rộng PLC):** Khai thác trọn vẹn các cổng có sẵn trên **1 board `Leadshine SMC606-IEC` duy nhất** (`6× DB25 FPGA` + `LAN Ethernet` + `RS485` + `CAN0 CANopen`), hỗ trợ linh hoạt từ máy **5 trục (`Y1, Y2, X, R, CROWN`)** đến máy chuẩn công nghiệp **7 trục (`Y1, Y2, X, R, Z1, Z2 + CROWN`)**.
  - **Kiến trúc mở rộng tương lai đã đặt móng sẵn:** Quy hoạch sẵn **Khung `16 Khe Trục (Axis Slots 0..15)`**, dùng cổng **`eth1 (EtherCAT Master)`** dự phòng sẵn cho **cữ sau 6 trục (`X1, X2, R1, R2, Z1, Z2`)**, **tay đỡ tôn tự động (`Sheet Followers SF1, SF2` chạy Cam điện tử)**, **dầm siêu trường `3–4 vitme`**, cùng **Chuỗi bắt tay 6 điểm cho Robot cấp phôi (`Robotic Bending Cell`)** và **Đo góc Laser chấn bù trực tuyến (`In-Process Angle Re-Hit`)**.
- **Tài liệu đi kèm:** Xem file số 02 (`02-ELECTRIC-SERVO-PRESSBRAKE-MECHANICAL-3D-SPEC.md`) để lấy chi tiết cấu tạo cơ khí 3D, hệ tọa độ không gian `World (X, Y, Z)` và danh mục 26 phần tử `Scene Graph`.

---

## 1. Nguyên Lý Kiến Trúc Phân Quyền "Split-Brain" & Vai Trò Digital Twin

### 1.1 Phân tách rạch ròi 3 Tầng Trách Nhiệm An Toàn
Nguyên tắc bất biến của máy chấn công nghiệp (`EN ISO 12622`) là **tách biệt hoàn toàn "Bộ não tính toán công nghệ" khỏi "Bộ não chấp hành thời gian thực" và "Mạch cắt an toàn phần cứng"**:

1. **Tầng PC / Industrial Panel (`Pressbrake.Hmi.Avalonia` + `Pressbrake.Core` .NET 10 + `3D Simulation`):**
   - Chạy trên Windows x64 hoặc Ubuntu 24.04 LTS (**Non-Realtime**).
   - Đảm nhiệm: Giao diện cảm ứng `1280×800`, CSDL chương trình/khuôn/vật liệu (`SQLite CAS`), giải bài toán vật lý uốn tấm (từ góc mục tiêu $\alpha$, chiều dày $t$, cối $V$ $\rightarrow$ tính độ sâu ép $d$, tọa độ đích `Y1, Y2`, điểm đổi tốc `Mute`, độ vồng `CROWN`, bù đàn hồi tôn `Springback`, bù giãn đai/khung `mm/Tấn`), học dữ liệu `Data Flywheel`, kết nối `MES/ERP/QR`, và chạy **Mô phỏng Va chạm 3D**.
   - **Giới hạn an toàn cứng:** PC **KHÔNG BAO GIỜ** phát xung trực tiếp, không giữ vòng lặp bàn đạp chân qua mạng, và **KHÔNG gửi G-code**. PC chỉ đóng gói **"Đề bài của 1 bước chấn" (`Structured Bend Step Recipe` có `SequenceId + CRC32`)** nạp xuống PLC khi máy đang dừng an toàn.
2. **Tầng Bộ Điều Khiển Chuyển Động Thời Gian Thực (`Leadshine SMC606-IEC` — CODESYS V3.5):**
   - Chạy chu kỳ quét cứng **`2 ms` (`Priority = 0`)** bằng ngôn ngữ **`Structured Text (ST)` + khối hàm `PLCopen Motion`** kết hợp **POU Khóa Liên Động An Toàn (`LD / ST`)**.
   - Tự chủ **100%** việc đọc bàn đạp chân vật lý / tín hiệu Robot, đọc thước quang `4 MHz`, phát xung `2 MHz` / điều khiển `EtherCAT`, đồng bộ `Y1–Y2`, canh Laser `AOPD`, chống trượt dây đai và ngắt khẩn trong **`≤ 2 ms`**. Dù PC bị treo hay tuột cáp mạng LAN ngay giữa lúc dầm đang lao xuống, PLC vẫn kiểm soát và dừng máy an toàn tuyệt đối.
3. **Tầng An Toàn Phần Cứng Độc Lập (`Hardwired Safety Relay` — Độc lập với cả PC và PLC):**
   - Vì `SMC606-IEC` là Motion PLC tiêu chuẩn (không phải Safety PLC `SIL3 / PLe`), mạch **Nút dừng khẩn `E-Stop` + Ngõ ra OSSD của Laser `AOPD` + Bàn đạp chân nấc 3 (`Anti-Panic`) + Liên động cửa/Robot** bắt buộc đi qua **Rơ-le An toàn Phần cứng** cắt trực tiếp chân **`STO (Safe Torque Off)`** của các Servo Drive trục chấn và kích đóng **Phanh từ trục đứng 24VDC** (Drive điều khiển chân `BRK-OFF` theo trình tự chống trôi dầm `Anti-Drop Brake Sequence`).

### 1.2 Tại sao TUYỆT ĐỐI KHÔNG dùng G-code trên `SMC606-IEC` cho Máy Chấn?
1. **Bẫy giới hạn cứng khi nội suy G-code *(SMC600 Programming Manual V2.1 p.215)*:** Khi chạy nội suy đa trục / G-code trên `SMC606-IEC`, nếu 1 trục chạm `EL+`/`EL-`, chỉ trục đó dừng còn **các trục khác vẫn chạy tiếp theo buffer look-ahead** $\rightarrow$ gây vặn xoắn khung và cong vitme `Y1–Y2` ngay lập tức.
2. **Không tương thích bàn đạp `Hold-to-Run` & `AOPD`:** Chu trình chấn đòi hỏi nhả bàn đạp là dừng ngay (`MC_Halt`), đạp kịch nấc 3 là ngắt khẩn, qua `Mute Point` mới được ép chậm, chạm `Pinch Point` có thể tạm dừng cho thợ căn phôi hoặc Robot đổi tay kẹp.
3. **Không đóng được vòng bảo vệ chéo 2ms:** G-code không thể vừa chạy vừa kiểm tra lệch chéo 2 thước quang `|Scale_Y1 - Scale_Y2| > CriticalSkewTrip` hay độ trượt đai `|Pos_Motor - Pos_Scale| > MaxBeltSlip`.

### 1.3 Hai Chế độ Hoạt động của Project `3D Machine Simulation`
1. **`Standalone / Offline Cycle Predictor`:** Nhận `MachineSettings` + `Tooling` + `PartProgram`, tự chạy bộ mô phỏng chu trình nội bộ bám sát đúng **Máy Trạng Thái Chu Trình 10 Pha** tại Mục 5 để dự báo thời gian chu kỳ, góc gập tôn và phát hiện mọi va chạm 3D trước khi chạy thật.
2. **`Live Telemetry Digital Twin`:** Nhận luồng `TelemetryFrame` (`25–60 Hz`) từ `Pressbrake.Core` (lấy từ `FakeTransport` hoặc `SMC606-IEC` thật), cập nhật trực tiếp vị trí các trục `Slot 0..15`, góc nghiêng dầm `Y1–Y2`, trạng thái bàn đạp, tia `AOPD` và cờ bắt tay Robot lên cảnh 3D thời gian thực.

---

## 2. Chiến Lược Phần Cứng Tối Ưu Chi Phí & Phân Vai 5 Cổng Giao Tiếp Trên `SMC606-IEC`

### 2.1 Phân chia 5 Đường Truyền Vật Lý Độc Lập (Không xung đột, Không nghẽn bus)

Trên thân **1 board `SMC606-IEC` tiêu chuẩn** có sẵn 5 nhóm cổng độc lập. Ta quy hoạch mỗi cổng chuyên trách đúng 1 nhiệm vụ để đạt **độ ổn định công nghiệp tối đa với `0 USD` chi phí mua thêm module mở rộng** ở cấu hình tiêu chuẩn:

| Kênh vật lý trên `SMC606-IEC` | Nhiệm vụ chuyên trách trong Kiến trúc | Lý do tối ưu Chi phí & Độ ổn định |
| :--- | :--- | :--- |
| **1. `6× Cổng DB25` (`Axis_0..5`, FPGA `2 MHz` Pulse / `4 MHz` Encoder)** | Điều khiển xung vi sai `26LS31` cho 6 trục servo chính + đọc trực tiếp **2 Thước quang `RS-422 ABZ`** (hoặc xung `Servo OA/OB` dự phòng `Limp-Home`). | Chạy bằng mạch cứng FPGA độc lập, miễn nhiễm nhiễu công nghiệp, độ trễ chốt gốc `EzLatch` = `0` (`≤ 1 xung`). Nếu hỏng thước quang ngoài xưởng, chuyển mềm sang `Servo OA/OB` máy vẫn chạy tiếp không đứt sản xuất. |
| **2. `Cổng LAN Ethernet` (`100 Mbps`, IP `192.168.1.3:502`)** | Nối cáp `Cat6 STP` điểm–điểm riêng với PC `Pressbrake.Core` qua **`Modbus TCP`** (và sẵn sàng mở thêm kênh `Raw TCP` cho cảm biến thông minh). | Tách biệt hoàn toàn khỏi mạng văn phòng nhà máy (mạng nhà máy cắm vào cổng LAN thứ 2 / Wi-Fi của PC!), đảm bảo gói lệnh & telemetry không bao giờ rớt gói. |
| **3. `Cổng RS485 On-Board`** | Nối riêng chuỗi `Modbus RTU` xuống các Servo Drive trục chấn chính (`Y1, Y2`) để ghi **`% Max Torque`** trước mỗi bước chấn và đọc **`% Tải thực + Nhiệt độ + Mã lỗi Drive`**. | **Tiết kiệm `~150–200 USD`** không phải mua module Analog `EM06AX`. Vì dành riêng cổng này cho Servo `Y1/Y2` (không nhồi nhét thiết bị khác chung bus) nên không bao giờ bị lỗi trễ khung truyền hay lệch baudrate. |
| **4. `Cổng CAN0 On-Board` (`CANopen Master 1 Mbps`)** | Điều khiển **Trục thứ 7 `CROWN`** (dùng bộ Step vòng kín / Servo tích hợp `CANopen` như `CL57-CAN / DM556-CAN`) + mở rộng thêm module I/O giá rẻ `EM32DX-C1` khi cần. | Trục `CROWN` chỉ định vị điểm tĩnh trước nhát chấn. Dùng `CAN0` có sẵn trên board giúp **tốn `0 USD` mua module phát xung phụ**, dây xoắn vi sai siêu bền, có encoder vòng kín báo kẹt nêm và không ăn tải `MainTask 2ms`. |
| **5. `Cổng eth1 On-Board` (`EtherCAT Master`) & `CAN1`** | **Giữ trống 100% ở máy tiêu chuẩn làm "Xa lộ Mở rộng Tương lai"** cho các trục thứ `8..12+` (`X2, R2, SF1, SF2, Y3, Y4`), kẹp khuôn tự động và giao tiếp I/O tốc độ cao với **Robot Cell**. | Khi khách hàng đặt máy nhiều trục hoặc dây chuyền Robot, chỉ cần cắm thêm cáp mạng từ `eth1` nối chuỗi các bộ Servo EtherCAT (`CiA 402`) mà **không phải thay tủ điều khiển chính**. |

### 2.2 Ba Phân Khúc Máy Thương Mại Dùng Chung 1 Bộ Code Duy Nhất

Nhờ cơ chế bật/tắt từng trục qua cờ `enabled` và ánh xạ kênh linh hoạt trong `Machine Settings`:

1. **Phân khúc 1 — Máy Phổ thông Siêu Tối Ưu BOM (`4–5 Trục`, `100% DB25`):**
   - `Y1 (Axis_0)`, `Y2 (Axis_1)`, `X (Axis_2)`, `R (Axis_3)`, `CROWN (Axis_4 — dùng xung Pulse/Dir thường!)`, dư `Axis_5`. Hai ngón cữ `Z1, Z2` trượt tay nhẹ trên ray tuyến tính có khóa gạt nhanh (`Quick-Lock`) $\rightarrow$ **giảm mạnh giá thành và triệt tiêu đứt ngầm cáp động trên dầm cữ**.
2. **Phân khúc 2 — Máy Chuẩn Công Nghiệp Đủ Trục (`6 + 1 = 7 Trục` — Mặc định cho mô hình 3D Simulation):**
   - `Y1, Y2, X, R, Z1, Z2` trên `DB25 Axis_0..5` + `CROWN` trên **`CAN0 CANopen`** (`0 USD` module mở rộng PLC).
3. **Phân khúc 3 — Máy Cao Cấp Đa Trục & Tự Động Hóa Robot (`8 – 12+ Trục`):**
   - Bổ sung cữ 6 trục `X2, R2`, tay đỡ phôi tự động `SF1, SF2`, hoặc đa vitme `Y3, Y4` qua **`eth1 EtherCAT`** *(lưu ý trần phần cứng: 1 CPU ARM 1GHz của `SMC606-IEC` gánh tối ưu `≤ 10–12 trục`; nếu vượt `> 12 trục` có thể ghép tầng cục thứ 2 qua `CAN1 Cascade` hoặc nâng lên IPC CODESYS đa nhân mà giữ nguyên 100% code `ST` và `Pressbrake.Core`)*.

### 2.3 Sơ đồ Kiến trúc Tổng thể (Hiện tại & Đường chờ Mở rộng)

```mermaid
flowchart TB
    subgraph L4["TẦNG 4: GIAO DIỆN, DIGITAL TWIN 3D & KẾT NỐI NHÀ MÁY"]
        UI["Pressbrake.Hmi.Avalonia (1280x800 Touch UI)"]
        SIM["3D Machine Simulation / Digital Twin (Đọc 16-Slot Telemetry + MachineSettings)"]
        MES["Tương lai: MES / ERP / OPC-UA / QR Job Scanner"]
    end

    subgraph L3["TẦNG 3: BỘ TÍNH TOÁN & ĐIỀU PHỐI (Pressbrake.Core - .NET 10)"]
        SOLVER["Solver Góc -> Độ sâu Y1..Y4, Cam đỡ tôn SF1/SF2, Bù đàn hồi + Data Flywheel"]
        CFG["Machine Settings 16-Slot Staging (DINT[] + CRC32)"]
        TR["ITransport: FakeTransport (Offline) | Smc606ModbusTransport (Online)"]
    end

    subgraph L2["TẦNG 2: LÕI THỜI GIAN THỰC (Leadshine SMC606-IEC - CODESYS V3.5)"]
        COMM["CommTask (10ms, Prio 10): Modbus TCP (Port 502) + RS485 Torque + CAN0 Crowning"]
        subgraph MAIN["MainTask (2ms Cứng, Prio 0 - Mảng trừu tượng AXIS_REF_SM3[0..15])"]
            P1["POU_01_SafetyGuard (LD/ST): E-Stop, AOPD, ALM, EL, Skew Y1-Y2, Belt Slip"]
            P2["POU_02_ScaleAndLatch (ST): Encoder/Thước quang 4MHz + FPGA EzLatch"]
            P3["POU_03_BackgaugeAux (ST): Định vị chống va cối X1,X2, R1,R2, Z1,Z2, CROWN"]
            P4["POU_04_SheetFollowerCam (ST): MC_CamIn đồng bộ tay đỡ tôn SF1,SF2 theo Y1,Y2"]
            P5["POU_05_RamCycleAndCell (ST): Chu trình 10 pha (hỗ trợ cả Bàn đạp & Robot 6-bước)"]
            P6["POU_06_HardwareCommit (ST): Quản lý MC_Power, nhả khóa MC_Stop & PD606_IO_Cmd"]
        end
        RET["StorageTask (250ms, Prio 20): Lưu PERSISTENT RETAIN 32-bit + CRC32"]
    end

    subgraph L1["TẦNG 1: AN TOÀN CỨNG ĐỘC LẬP, CHẤP HÀNH HIỆN TẠI & MỞ RỘNG TƯƠNG LAI"]
        SAFE["Rơ-le An toàn Cứng (E-Stop + AOPD + Anti-Panic + Robot E-Stop) ==> Cắt thẳng STO & Đóng phanh 24V"]
        DB25["Hiện tại (DB25 + RS485): 6 Trục Servo chính (Y1, Y2, X, R, Z1, Z2) + 2 Thước quang"]
        CAN0["Hiện tại (CAN0 CANopen): Trục thứ 7 CROWN + Module I/O phụ EM32DX-C1"]
        ECAT["Mở rộng Tương lai (eth1 EtherCAT): Trục 8..12 (X2, R2, SF1, SF2, Y3, Y4) + Robot Cell I/O + Laser Đo Góc"]
    end

    UI <-->|"Local IPC (Lease)"| SOLVER
    SIM <-->|"TelemetryFrame + Scene Config"| SOLVER
    MES -.-> SOLVER
    SOLVER --> CFG --> TR
    TR <-->|"LAN Point-to-Point (192.168.1.3:502)"| COMM
    COMM <--> MAIN
    P1 --> P2 --> P3 --> P4 --> P5 --> P6
    MAIN <--> RET
    P6 ==> DB25
    COMM ==> CAN0
    P6 -.->|"Khi bật mở rộng"| ECAT
    SAFE ==> DB25
    SAFE -.-> ECAT
```

---

## 3. Quy Hoạch Cố Định `16 Khe Trục Chuẩn (16-Axis Slot Table)`

Để giao thức giữa `Pressbrake.Core`, `SMC606-IEC` và `3D Simulation` **không bao giờ phải đập đi sửa lại khi thêm trục mới**, toàn hệ thống thống nhất đánh chỉ số cố định **16 khe trục (`Slot 0 .. Slot 15`)** như sau *(cấu hình máy chuẩn hiện tại bật `Slot 0..6`, các `Slot 7..15` để `enabled = false`)*:

| Slot | `AxisId` | Phân nhóm & Vai trò cơ khí | Kênh mặc định (Cấu hình `7 trục` chuẩn) | Thông số Động học Mặc định *(khi bật)* | Giới hạn Mềm `[Min, Max]` (`mm`) | Chiều Dương (`+`) |
| :---: | :--- | :--- | :--- | :--- | :---: | :--- |
| **`0`** | **`Y1`** | **Dầm chấn chính — Vitme Trái** | `Db25Axis0` | Servo `3kW`, Hộp số `5:1`, Puly `24:48`, Vitme `16 mm` ($\text{Lead}_{\text{eff}} = 1.6\text{ mm}$) | `[5.0, 355.0]` (`Ref = 350`) | **Đi LÊN** (mở khoảng sáng) |
| **`1`** | **`Y2`** | **Dầm chấn chính — Vitme Phải** | `Db25Axis1` | Giống hệt `Y1` (đồng bộ Gantry với `Y1`, bù nghiêng `±1.5 mm`) | `[5.0, 355.0]` (`Ref = 350`) | **Đi LÊN** |
| **`2`** | **`X`** *(hoặc `X1`)* | **Cữ sau — Chiều sâu** *(chung hoặc Trái)* | `Db25Axis2` | Hộp số `1:1`, Puly `20:40`, Vitme `10 mm` ($\text{Lead}_{\text{eff}} = 5.0\text{ mm}$) | `[10.0, 650.0]` (`Ref = 600`) | **Lùi ra SAU** tâm cối V |
| **`3`** | **`R`** *(hoặc `R1`)* | **Cữ sau — Chiều cao** *(chung hoặc Trái)* | `Db25Axis3` | Hộp số `5:1`, Puly `20:20`, Vitme `5 mm` ($\text{Lead}_{\text{eff}} = 1.0\text{ mm}$) | `[0.0, 200.0]` (`Ref = 150`) | **Nâng LÊN** từ đỉnh cối |
| **`4`** | **`Z1`** | **Cữ sau — Ngón cữ ngang Trái** | `Db25Axis4` | Hộp số `1:1`, Puly `20:30`, Đai `20 mm` ($\text{Lead}_{\text{eff}} = 13.333\text{ mm}$) | `[50.0, 1200.0]` (`Ref = 200`) | Dịch sang **PHẢI** từ mép trái bàn |
| **`5`** | **`Z2`** | **Cữ sau — Ngón cữ ngang Phải** | `Db25Axis5` | Giống `Z1` (`invertPulseDir = true`) | `[1300.0, 2450.0]` (`Ref = 2300`) | Dịch sang **PHẢI** từ mép trái bàn |
| **`6`** | **`CROWN`** | **Bàn nêm bù võng dưới cối** | **`CanOpenNode` (`CAN0`)** *(hoặc `Db25Axis4` ở gói 5 trục)* | Step/Servo vòng kín, Hộp số `10:1`, Vitme `4 mm` ($\text{Lead}_{\text{eff}} = 0.4\text{ mm}$) | `[0.0, 5.0]` *(độ vồng `0..0.50 mm`)* | **Nâng vồng** giữa bàn cối |
| **`7`** | **`X2`** *(Dự phòng)* | Cữ sau 6 trục — Chiều sâu Phải (`Delta-X`) | `EtherCatCoe` (`eth1`) | Giống `X` (cho phép tỳ phôi vát chéo `|X1 - X2| <= MaxDeltaXMm`) | `[10.0, 650.0]` | **Lùi ra SAU** |
| **`8`** | **`R2`** *(Dự phòng)* | Cữ sau 6 trục — Chiều cao Phải độc lập | `EtherCatCoe` (`eth1`) | Giống `R` (cho phép đỡ tôn trên 2 cối cao-thấp lệch bậc) | `[0.0, 200.0]` | **Nâng LÊN** |
| **`9`** | **`SF1`** *(Dự phòng)* | Tay đỡ tôn tự động trước Trái (`Sheet Follower`) | `EtherCatCoe` (`eth1`) | Bám `MC_CamIn` theo `Y1` nâng góc $\theta_{\text{wing}} \in [0^\circ, 75^\circ]$ | `[0.0, 75.0]` (`deg` hoặc `mm`) | **Nâng bàn đỡ LÊN** theo cánh tôn |
| **`10`** | **`SF2`** *(Dự phòng)* | Tay đỡ tôn tự động trước Phải (`Sheet Follower`) | `EtherCatCoe` (`eth1`) | Bám `MC_CamIn` theo `Y2` nâng góc $\theta_{\text{wing}} \in [0^\circ, 75^\circ]$ | `[0.0, 75.0]` (`deg` hoặc `mm`) | **Nâng bàn đỡ LÊN** theo cánh tôn |
| **`11`** | **`Y3`** *(Dự phòng)* | Vitme dầm chấn thứ 3 (Máy siêu trường) | `EtherCatCoe` (`eth1`) | Giống `Y1/Y2` | `[5.0, 355.0]` | **Đi LÊN** |
| **`12`** | **`Y4`** *(Dự phòng)* | Vitme dầm chấn thứ 4 (Máy siêu trường) | `EtherCatCoe` (`eth1`) | Giống `Y1/Y2` | `[5.0, 355.0]` | **Đi LÊN** |
| **`13..15`** | **`AUX1..3`** *(Dự phòng)* | Trục phụ tự động hóa (Bàn định tâm phôi / Thay khuôn ATC) | `EtherCatCoe` / `CanOpen` | Tùy cấu hình trạm tự động hóa | Cấu hình động | Theo cơ cấu phụ |

---

## 4. Bản Đồ Vùng Nhớ Giao Tiếp `Modbus TCP` Chuẩn Hóa (`16-Slot Register Map`)

`Pressbrake.Core` và `SMC606-IEC` trao đổi dữ liệu qua mảng thanh ghi 32-bit có dấu **`DDS[0..4999]` (`DINT`, ánh xạ Modbus `4x_10001+`, stride 2 word)** của thư viện `HMI`. Mọi đơn vị chiều dài trên thanh ghi đều quy về **nanomet hoặc micromet số nguyên 32-bit (`1 µm = 0.001 mm`)** để tránh tuyệt đối sai số dấu phẩy động giữa ARM và x64:

| Phân vùng | Dải `DDS[]` (PLC) | Chiều truyền | Nội dung chính & Cơ chế toàn vẹn dữ liệu |
| :--- | :---: | :---: | :--- |
| **Vùng A — System & Cell Header** | `DDS[0 .. 63]` | 2 chiều | `BootCounter`, `CoreHeartbeatSeq`, `PlcAckSeq`, `CyclePhaseCode`, `PedalState`, `SafetyFlags` (`STO`, `AOPD`, `Door`), **`AutomationHandshakeBits`** (`ReadyToLoad`, `AtPinchPoint`, `AtBdcHold`, `RobotPermit*`), `ActiveFaultBitmask`, `Y1Y2Skew_nm`. |
| **Vùng B — Live 16-Axis Telemetry** | `DDS[64 .. 191]` *(16 slot × 8 `DINT`)* | `PLC -> PC` (`25–50 Hz`) | Mỗi khe trục `Slot k` có đúng 8 thanh ghi cố định: `CmdPos_um`, `ActPos_um` (Thước quang/Encoder), `MotorCmdEquiv_um` (tính trượt đai), `ActVel_um_s`, `ActTorque_permille`, `AxisStateCode`, `AxisErrorCode`, `Reserved`. Đọc nguyên tử kèm `FrameSeq` đầu–cuối. |
| **Vùng C — Active Bend Step Recipe** | `DDS[300 .. 459]` | `PC -> PLC` *(Chỉ nạp khi `STOPPED`)* | Gồm: `RecipeSeqId`, `ExpectedCrc32`, `TriggerMode` (`0=Pedal`, `1=RobotCell`), `MuteY_um`, `PinchPointY_um`, `PinchPauseEnable`, `BackgaugeRetractX_um`, `PressSpeed_um_s`, `Dwell_ms`, `DecompDist_um`, `DecompSpeed_um_s`, `ReturnY_um`, `TorqueLimit_permille`, `SheetThickness_um`, `DieVOpening_um` (để tính Cam `Sheet Follower`), và mảng đích **`TargetPos_um[0..15]`** cho cả 16 khe trục! |
| **Vùng D — Machine Settings Staging** | `DDS[500 .. 755]` | `PC -> PLC` *(Chỉ nạp khi `STOPPED` + `Service`)* | Vùng đệm cấu hình máy (`ConfigRevision`, `ExpectedCrc32`, cờ `RehomeRequired`, thông số khung/tốc độ/bảo vệ chéo và cấu hình truyền động từng khe trục). PLC kiểm đúng `CRC32` mới chép sang `PERSISTENT RETAIN` và trả về `ReadbackCrc32`. |

---

## 5. Máy Trạng Thái Chu Trình Chấn 10 Pha (Hợp Nhất Cả Vận Hành Tay & Tự Động Hóa Robot)

Điểm đặc sắc của kiến trúc v2.0 là **dùng chung 1 Máy Trạng Thái 10 Pha duy nhất** cho cả người đứng đạp bàn đạp chân lẫn dây chuyền Robot cấp phôi & Đo góc trực tuyến (nhờ 3 cổng bắt tay `H1, H2, H3` tự động cho đi thẳng `Bypass` khi ở chế độ `OperatorPedal` thông thường):

```mermaid
stateDiagram-v2
    [*] --> Idle
    Idle --> Preparing : StartCycle (Đã Homed, Không lỗi STO, CRC32 Recipe hợp lệ)
    Preparing --> Positioning : Nạp đích X/X1/X2, R/R1/R2, Z1, Z2, CROWN (lùi X an toàn trước nếu cần)

    Positioning --> WaitLoadAndTrigger : Tất cả trục phụ In-Position -> Bật cờ [H1: ReadyToLoad]
    WaitLoadAndTrigger --> FastApproach : (Chế độ Tay: Đạp DownBend) HOẶC (Chế độ Robot: PartSeated + RobotPermitApproach)

    FastApproach --> MuteTransition : Chạm điểm Mute (Y = t + DefaultMuteOffsetMm)
    MuteTransition --> PinchPointClamp : AOPD Laser OK -> Đổi tốc mượt <= 10 mm/s chạm mặt trên tôn (Y = +t)

    PinchPointClamp --> Bending : [H2: AtPinchPoint] Rút nhẹ cữ X (Backgauge Retract) + (Đi thẳng HOẶC chờ Thợ căn vạch / Robot Re-Grip)
    Bending --> Dwell : Ép đồng bộ Y1/Y2 (+ SF1/SF2 nâng theo Cam) chạm đáy BDC (±0.005 mm)

    Dwell --> AngleCheckReHit : Hết DwellMs (Nếu bật cảm biến đo góc trực tuyến In-Process Laser)
    AngleCheckReHit --> Bending : Nhả nhẹ đo góc -> Cần nhấp bù thêm Δd (Re-Hit Trim)
    AngleCheckReHit --> WaitUnloadHold : Góc đã đạt chuẩn!

    Dwell --> WaitUnloadHold : Hết DwellMs (Không dùng đo góc trực tuyến) -> Bật cờ [H3: AtBdcWaitGrip]
    WaitUnloadHold --> Decompression : (Chế độ Tay: Đi thẳng) HOẶC (Chế độ Robot: RobotHoldingPart_SafeToOpen)

    Decompression --> Returning : Nhấc chậm 0.60 mm @ 4.0 mm/s xả êm thế năng dây đai & khung C (Tôn nhả Springback)
    Returning --> Completed : Rút nhanh (110 mm/s) về cao độ mở Return/Opening (+ hạ SF1/SF2 về 0)
    Completed --> Idle : Tăng bộ đếm chu kỳ -> Chuyển sang bước chấn kế tiếp

    FastApproach --> StopRequested : Nhả bàn đạp (Pedal = Released) / Mất RobotPermit / Bấm STOP
    MuteTransition --> StopRequested : Nhả bàn đạp / Chắn tia Laser AOPD
    Bending --> StopRequested : Nhả bàn đạp / Bấm STOP
    StopRequested --> Stopped : Giảm tốc dừng êm (MC_Halt)
    Stopped --> FastApproach : Đạp lại DownBend / Khôi phục Permit

    FastApproach --> FaultStopped : E-Stop / Bàn đạp nấc 3 Anti-Panic / Lệch |Y1-Y2| > 1.0mm / Trượt đai > 1.5mm
    Bending --> FaultStopped : E-Stop / Anti-Panic / Lệch |Y1-Y2| > 1.0mm / Quá tải nhiệt I2t
    FaultStopped --> Idle : Nguồn lỗi đã gỡ + Bàn đạp Released + Lệnh ResetFaults
```

### Bảng Tóm tắt 3 Cổng Bắt Tay Tự Động Hóa (`Automation Handshake Gates H1–H3`)
| Cổng | Trạng thái PLC phát ra | Hành vi ở Chế độ Tay (`OperatorPedal`) | Hành vi ở Chế độ Tự động (`RobotAutoCell`) |
| :---: | :--- | :--- | :--- |
| **`H1`** | `PB_ReadyToLoad` (tại `WaitLoadAndTrigger`) | Đứng chờ người thợ đút tôn vào mỏ cữ và nhấn bàn đạp `DownBend`. | Mời Robot đưa phôi vào; kiểm tra cảm biến chạm phôi trên mỏ cữ `Z1 & Z2` + nhận cờ `Robot_PermitDown` mới hạ dầm. |
| **`H2`** | `PB_AtPinchPoint` (tại $Y_{\text{tip}} = +t$) | Mặc định đi xuyên mượt xuống `Bending`; nếu thợ bật **"Tạm dừng điểm kẹp (`Mute/Pinch Stop`)"** thì dừng chờ nhấp bàn đạp lần 2 để kiểm tra vạch lấy dấu, đồng thời rút nhẹ trục `X` lùi ra (`Backgauge Retract`) tránh cạ tôn. | Dầm giữ kẹp nhẹ tấm tôn không xê dịch để **Robot nhả giác hút đổi thế kẹp (`Re-grip`)** hoặc kích hoạt chế độ Robot bám theo cánh tôn, nhận `Robot_ReadyToBend` mới ép xuống `BDC`. |
| **`H3`** | `PB_AtBdcWaitGrip` (sau `Dwell`) | Chuyển thẳng sang `Decompression` và rút dầm lên. | Giữ chày/cối kẹp chi tiết tại đáy cho đến khi Robot xác nhận đã kẹp chắc sản phẩm (`Robot_HoldingPart = TRUE`) rồi mới mở dầm để phôi không rơi. |

### Tương thích nhãn `CyclePhase` trên `TelemetryFrame`
- Bộ nhãn cơ sở hiện hành trong `Pressbrake.Core` (`"Idle"`, `"Preparing"`, `"Positioning"`, `"Bending"`, `"Returning"`, `"Completed"`, `"StopRequested"`, `"Stopped"`, `"FaultStopped"`) được giữ tương thích 100%; các pha chi tiết mở rộng (`"WaitLoadAndTrigger"`, `"FastApproach"`, `"MuteTransition"`, `"PinchPointClamp"`, `"Dwell"`, `"AngleCheckReHit"`, `"WaitUnloadHold"`, `"Decompression"`) ánh xạ trực tiếp làm trạng thái con (`subPhase`) hoặc trạng thái chi tiết cho bộ `3D Simulation`.

---

## 6. Phương Trình Động Học Cho Bộ Dựng Cảnh 3D & Các Trục Mở Rộng

### 6.1 Cao độ Tâm Dầm, Độ Sâu Ép $d$ & Góc Nghiêng Dầm `Y1–Y2`
Đặt mặt phẳng đỉnh vai cối dưới tại **$Y_{\text{world}} = 0$** và đường tâm rãnh cối V tại **$X_{\text{world}} = 0$**:
- Khi chưa chạm tôn ($d = 0$): $Y_{\text{punch\_tip}} = t + \text{OpeningMm}$.
- Khi chạm điểm kẹp `Pinch Point` ($d = 0$): $Y_{\text{punch\_tip}} = +t$.
- Khi mũi chày ép sâu $d = \text{CurrentPenetrationMm} > 0$ tạo góc kẹp tức thời $\alpha(t) \in (0^\circ, 180^\circ]$, với nửa góc nâng mỗi cánh tôn $\theta_{\text{wing}}(t) = \frac{180^\circ - \alpha(t)}{2}$:
  $$Y_{\text{punch\_tip}} = -d + \frac{t}{\max(0.15,\, \cos\theta_{\text{wing}})}$$
- Với 2 trục độc lập `Y1` (tại $Z_{Y1}$) và `Y2` (tại $Z_{Y2}$, cách nhau $D_{\text{screws}} = \text{screwCenterDistanceMm}$):
  $$Y_{\text{center}} = \frac{Y_1 + Y_2}{2}, \qquad \theta_{\text{tilt}} = \arctan\!\left(\frac{Y_2 - Y_1}{D_{\text{screws}}}\right)$$

### 6.2 Góc Quay Thực Của Cụm Truyền Động (`Servo -> Gearbox -> Pulleys -> Ball Screw`)
Ứng với độ dịch chuyển $\Delta Y_k$ (`mm`) của trục thứ $k$:
$$\theta_{\text{screw}} = 2\pi \cdot \frac{\Delta Y_k}{p_{\text{screw}}}, \qquad \theta_{\text{driver\_pulley}} = \theta_{\text{screw}} \cdot \frac{Z_{\text{screw}}}{Z_{\text{motor}}}, \qquad \theta_{\text{motor}} = \theta_{\text{driver\_pulley}} \cdot \frac{N_g}{D_g}$$

### 6.3 Động Học Cho Các Trục Mở Rộng Tương Lai (`Delta-X` & `Sheet Followers`)
1. **Cữ sau 6 trục (`X1, X2` và `R1, R2`):**
   - Nếu `X2.enabled == false` và `R2.enabled == false` *(máy chuẩn 4 trục cữ `X, R, Z1, Z2`)*: Dầm cữ luôn song song trục $Z$ tại chiều sâu `X` và cao độ `R`.
   - Nếu bật `X2` và/hoặc `R2`: Ngón cữ trái `Z1` nhận độ sâu/cao nội suy bên trái $(X_1, R_1)$, ngón cữ phải `Z2` nhận $(X_2, R_2)$ (hoặc dầm ngang xoay góc vát nhỏ $\psi_X = \arctan\frac{X_2 - X_1}{D_{\text{bg}}}$ qua khớp bản lề trượt).
2. **Tay đỡ phôi tự động phía trước (`Sheet Followers SF1, SF2` — Cam điện tử `MC_CamIn`):**
   - Tâm bản lề xoay của bàn đỡ đặt ngay giao điểm giữa mặt phẳng đỉnh cối ($Y_{\text{world}} = 0$) và mép vai trước cối V ($X_{\text{pivot}} = -\frac{V}{2}$).
   - Trong suốt pha `Bending` $\rightarrow$ `Decompression`, góc nâng bàn đỡ bám đồng bộ theo nửa góc gập cánh trước của tấm tôn:
     $$\theta_{\text{SF}}(t) = \theta_{\text{wing}}(t) = \frac{180^\circ - \alpha(t)}{2}$$

---

## 7. Hợp Đồng Dữ Liệu JSON Chuẩn (`Canonical Wire Schemas v2.0`)

Các cấu trúc JSON dưới đây giữ tương thích ngược 100% với `Pressbrake.Contracts v1.2.0` đang chạy trong hệ thống chính, đồng thời mở sẵn các trường tùy chọn cho lộ trình 16 trục & tự động hóa:

### 7.1 Cấu hình Máy & Danh sách Trục Mô-đun (`MachineDriveConfigDto` + `MachineCalibrationLimitsDto`)
```json
{
  "drive": {
    "schemaId": "MACHINE_DRIVE/1",
    "revision": 2,
    "ramTopology": "DualScrewY1Y2",
    "bendingLengthMm": 2500.0,
    "screwCenterDistanceMm": 2150.0,
    "scaleCenterDistanceMm": 2050.0,
    "maxDaylightMm": 420.0,
    "maxStrokeMm": 200.0,
    "yFeedbackMode": "WithLinearScale",
    "yScaleResolutionUm": 1.0,
    "aopdLaserGuardInstalled": true,
    "forceTier": "Tier2Rs485Modbus",
    "rs485BaudRate": 115200,
    "rs485Y1SlaveId": 1,
    "rs485Y2SlaveId": 2,
    "servoRatedRpm": 2000,
    "servoMaxRpm": 3000,
    "servoRatedTorqueNm": 19.1,
    "servoMaxPeakTorquePercent": 250,
    "brakeReleaseDelayMs": 80,
    "brakeEngageDelayMs": 150,
    "axes": [
      { "slotIndex": 0, "axisId": "Y1",    "enabled": true,  "channel": "Db25Axis0",   "motorPulsesPerRev": 10000, "gearboxNum": 5,  "gearboxDenom": 1, "pulleyTeethMotor": 24, "pulleyTeethScrew": 48, "screwLeadUm": 16000, "invertPulseDir": false },
      { "slotIndex": 1, "axisId": "Y2",    "enabled": true,  "channel": "Db25Axis1",   "motorPulsesPerRev": 10000, "gearboxNum": 5,  "gearboxDenom": 1, "pulleyTeethMotor": 24, "pulleyTeethScrew": 48, "screwLeadUm": 16000, "invertPulseDir": false },
      { "slotIndex": 2, "axisId": "X",     "enabled": true,  "channel": "Db25Axis2",   "motorPulsesPerRev": 10000, "gearboxNum": 1,  "gearboxDenom": 1, "pulleyTeethMotor": 20, "pulleyTeethScrew": 40, "screwLeadUm": 10000, "invertPulseDir": false },
      { "slotIndex": 3, "axisId": "R",     "enabled": true,  "channel": "Db25Axis3",   "motorPulsesPerRev": 10000, "gearboxNum": 5,  "gearboxDenom": 1, "pulleyTeethMotor": 20, "pulleyTeethScrew": 20, "screwLeadUm": 5000,  "invertPulseDir": false },
      { "slotIndex": 4, "axisId": "Z1",    "enabled": true,  "channel": "Db25Axis4",   "motorPulsesPerRev": 10000, "gearboxNum": 1,  "gearboxDenom": 1, "pulleyTeethMotor": 20, "pulleyTeethScrew": 30, "screwLeadUm": 20000, "invertPulseDir": false },
      { "slotIndex": 5, "axisId": "Z2",    "enabled": true,  "channel": "Db25Axis5",   "motorPulsesPerRev": 10000, "gearboxNum": 1,  "gearboxDenom": 1, "pulleyTeethMotor": 20, "pulleyTeethScrew": 30, "screwLeadUm": 20000, "invertPulseDir": true  },
      { "slotIndex": 6, "axisId": "CROWN", "enabled": true,  "channel": "CanOpenNode", "motorPulsesPerRev": 4000,  "gearboxNum": 10, "gearboxDenom": 1, "pulleyTeethMotor": 20, "pulleyTeethScrew": 20, "screwLeadUm": 4000,  "invertPulseDir": false },
      { "slotIndex": 7, "axisId": "X2",    "enabled": false, "channel": "Unassigned",  "motorPulsesPerRev": 10000, "gearboxNum": 1,  "gearboxDenom": 1, "pulleyTeethMotor": 20, "pulleyTeethScrew": 40, "screwLeadUm": 10000, "invertPulseDir": false },
      { "slotIndex": 8, "axisId": "R2",    "enabled": false, "channel": "Unassigned",  "motorPulsesPerRev": 10000, "gearboxNum": 5,  "gearboxDenom": 1, "pulleyTeethMotor": 20, "pulleyTeethScrew": 20, "screwLeadUm": 5000,  "invertPulseDir": false },
      { "slotIndex": 9, "axisId": "SF1",   "enabled": false, "channel": "Unassigned",  "motorPulsesPerRev": 10000, "gearboxNum": 10, "gearboxDenom": 1, "pulleyTeethMotor": 20, "pulleyTeethScrew": 40, "screwLeadUm": 10000, "invertPulseDir": false },
      { "slotIndex": 10,"axisId": "SF2",   "enabled": false, "channel": "Unassigned",  "motorPulsesPerRev": 10000, "gearboxNum": 10, "gearboxDenom": 1, "pulleyTeethMotor": 20, "pulleyTeethScrew": 40, "screwLeadUm": 10000, "invertPulseDir": false }
    ]
  },
  "calibration": {
    "schemaId": "MACHINE_CALIB/1",
    "revision": 2,
    "noScaleComplianceMmPerTon": 0.014,
    "maxCompensationCapMm": 2.0,
    "maxMotorToScaleSlipMm": 1.5,
    "fastApproachSpeedMmS": 100.0,
    "defaultMuteOffsetMm": 4.0,
    "maxWorkingSpeedMmS": 10.0,
    "decompressionDistanceMm": 0.6,
    "decompressionSpeedMmS": 4.0,
    "fastReturnSpeedMmS": 110.0,
    "ramAccMmS2": 800.0,
    "ramDecMmS2": 800.0,
    "eStopDecMmS2": 2000.0,
    "sCurveJerkMs": 60,
    "maxMachineTonnageTon": 32.0,
    "maxAllowedTiltMm": 1.5,
    "dynamicSkewWarningMm": 0.3,
    "criticalSkewTripMm": 1.0
  }
}
```

### 7.2 Gói Telemetry & Bắt Tay Tự Động Hóa Thời Gian Thực (`TelemetryFrame`)
```json
{
  "bootCounter": 1,
  "sequence": 2085,
  "sourceMonoMs": 83400,
  "clockQuality": "VALID_SIM",
  "cyclePhase": "Bending",
  "subPhase": "PinchPointClamp",
  "triggerMode": "OperatorPedal",
  "stoppedEvidence": false,
  "pedal": "DownBend",
  "safetyStoLatched": false,
  "y1Y2SkewMm": 0.003,
  "automationHandshake": {
    "readyToLoad": false,
    "partSeatedOnFingers": true,
    "atPinchPointClamped": true,
    "atBdcWaitRobotGrip": false,
    "robotPermitMotion": true
  },
  "activeFaultCodes": [],
  "axes": [
    { "axisId": "Y1",    "commandMm": 153.000, "encoderMm": 153.001, "quality": "VALID_SIM" },
    { "axisId": "Y2",    "commandMm": 153.000, "encoderMm": 152.998, "quality": "VALID_SIM" },
    { "axisId": "X",     "commandMm": 100.000, "encoderMm": 100.000, "quality": "VALID_SIM" },
    { "axisId": "R",     "commandMm": 20.000,  "encoderMm": 20.000,  "quality": "VALID_SIM" },
    { "axisId": "Z1",    "commandMm": 450.000, "encoderMm": 450.000, "quality": "VALID_SIM" },
    { "axisId": "Z2",    "commandMm": 2050.000,"encoderMm": 2050.000,"quality": "VALID_SIM" },
    { "axisId": "CROWN", "commandMm": 0.120,   "encoderMm": 0.120,   "quality": "VALID_SIM" },
    { "axisId": "X2",    "commandMm": null,    "encoderMm": null,    "quality": "UNMAPPED"  },
    { "axisId": "R2",    "commandMm": null,    "encoderMm": null,    "quality": "UNMAPPED"  },
    { "axisId": "SF1",   "commandMm": null,    "encoderMm": null,    "quality": "UNMAPPED"  },
    { "axisId": "SF2",   "commandMm": null,    "encoderMm": null,    "quality": "UNMAPPED"  }
  ]
}
```
