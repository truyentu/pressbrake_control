# Đặc tả Thiết kế Kỹ thuật: `Machine Settings` (`PARAMETERS-QUIT-B02`) cho Máy Chấn Điện Servo `6+1` Trục trên `Leadshine SMC606-IEC`

- **Ngày lập:** 2026-11-24
- **Trạng thái:** `DRAFT_FOR_USER_REVIEW` (**Giai đoạn 1** — Thiết kế Đặc tả & Giao diện trước khi code C# ở Giai đoạn 2 và PLC ST ở Giai đoạn 3)
- **Nhánh Git:** `e6/smc606-iec-reference` (`hardware_authorized = false`)
- **Tài liệu nền tảng:** [ADR-006](../../decisions/ADR-006-smc606-iec-pulse-servo-architecture.md), [smc606-iec-capability-playbook.md](../../hardware/smc606-iec-capability-playbook.md), [research-electric-servo-pressbrake-and-linear-scales.md](../../hardware/research-electric-servo-pressbrake-and-linear-scales.md), [PARAMETERS-QUIT-B01](../../approved/PARAMETERS-QUIT/B01/SPEC.md)

---

## 1. Mục tiêu & Ranh giới Bảo toàn Di sản (`Zero-Breakage Boundary`)

1. **Mở khóa 2 phân khu tham số máy thực tế** từng bị khóa `NO_SCHEMA` trong `PARAMETERS-QUIT-B01` (`CP03`, `CP24`):
   - Phân khu A: **`Controller / Drive`** (`schemaId = "MACHINE_DRIVE/1"`) — Cấu hình khung máy, `6+1` trục xung chiều, chuỗi động học `Servo → Hộp số → Puly Đai Răng → Vitme`, chế độ phản hồi (`Có thước quang` / `Không thước quang`), và kênh khống chế lực (`3 cấp`).
   - Phân khu B: **`Calibration / Limits`** (`schemaId = "MACHINE_CALIB/1"`) — Tọa độ gốc chuẩn, đường cong bù giãn đàn hồi cơ khí / giám sát trượt đai, chu trình tốc độ an toàn `ISO 12622`, xả nén `Decompression`, giới hạn nhiệt `$I^2t$` khi giữ đáy `Dwell`, bù võng `Crowning`, và bảo vệ lệch chéo `Y1–Y2`.
2. **Bảo toàn tuyệt đối `v0.1.0-offline-mvp`:**
   - Không sửa đổi bất kỳ file nào trong `docs/approved/` (`5.675` file, `verify_approvals.py = 29/29 PASS`) hay 13 file niêm phong trong `scripts/lock_rules.py` (`13/13 PASS`).
   - Giữ nguyên hàng 1 (`HMI Preferences` — chỉ đọc) và hàng 4 (`DEMO_EDITOR/1` — phục vụ hồi quy hợp đồng `C45`) trên bảng danh mục `Service → Parameters`.
   - Kế thừa trọn vẹn máy trạng thái giao dịch an toàn 2 pha của `C45` (`CP04..CP23`): chỉ vai trò **`Service`** mới xem/sửa được bản nháp, bắt buộc có bằng chứng tươi **`STOPPED`** + quyền điều khiển **`OWNED`** + xem bảng đối chiếu **`Diff Preview`** trước khi lưu, tách biệt trạng thái `Stored (SQLite)` với `Controller Runtime Verified (Readback)`.

---

## 2. Kiến trúc Luồng Dữ liệu & Đồng bộ 2 Pha (`HMI` ↔ `Core` ↔ `SMC606-IEC`)

```text
[Pressbrake.Hmi.Avalonia]  ◄── Local IPC (Pipe / UDS) ──►  [Pressbrake.Core (Win/Linux)]
 • 8 Sub-tab cảm ứng 1280×800                               • Kiểm tra miền giá trị & liên động chéo
 • Hiển thị thông số dẫn xuất Read-Only                     • Rút gọn phân số GCD 64-bit -> 32-bit DINT
 • Bảng Diff Preview (Before/After/Impact)                  • Lưu nguyên tử SQLite CAS + Audit Ledger
                                                            • Nội suy bù đàn hồi (No-Scale) & Crowning
                                                                          │
                                                    LAN 1 Ethernet (192.168.1.3:502 Modbus TCP)
                                                                          ▼
                                                            [Leadshine SMC606-IEC (PLC ST)]
                                                             • Vùng đệm cấu hình `DDS/DR/DWU` + `CRC32`
                                                             • Bắt tay `CFG_CMD_SEQ` -> `CFG_ACK_SEQ`
                                                             • Lưu `PERSISTENT RETAIN` (32-bit) + `UsrConfig`
```

### 2.1 Hai Mức Độ Tác Động Khi Áp Dụng (`Activation Impact Classification`)
Mọi trường trong `Machine Settings` được gắn cứng 1 trong 2 nhãn tác động, hiển thị ngay trên bảng `Diff Preview`:
1. **`REHOME_REQUIRED` (Mọi trường thuộc `MACHINE_DRIVE/1` + thay đổi `ReferencePositionMm` / `ScaleInvert`):**
   - Thay đổi cấu trúc trục, tỉ số truyền hoặc nguồn phản hồi làm mất hiệu lực hệ tọa độ hiện hành.
   - Ngay khi commit thành công: `Pressbrake.Core` và `SMC606-IEC` **hạ cờ `IsHomed = false` và `IsReady = false`**, tăng `profileRevision` (nếu đổi `Single Y` ↔ `Dual Y1+Y2` hoặc bật/tắt trục phụ), buộc thực hiện lại chu trình **Homing / Reference Index Search** trước khi cho phép chạy `Semi / Auto`.
2. **`HOT_APPLY_STOPPED` (Các trường giới hạn tốc độ, `Decompression`, `Dwell`, đường cong bù đàn hồi, `Crowning`, `Skew` thuộc `MACHINE_CALIB/1`):**
   - Áp dụng trực tiếp khi máy đang ở trạng thái **`STOPPED`** và không có lệnh chuyển động treo; sau khi đọc đối chiếu (`Readback`) khớp `CRC32` và `configRevision`, máy giữ nguyên gốc tọa độ đã Homing và cho phép chấn tiếp ngay.

---

## 3. Công thức Toán học Chính xác & Chống Tràn Số (`Exact Kinematics & Compensation Math`)

### 3.1 Rút gọn Phân số Nguyên cho Tỉ số Truyền (`Exact Rational Gear Reduction`)
Để tránh sai số làm tròn dấu phẩy động khi hộp số hoặc số răng puly có tỉ số lẻ (ví dụ hộp số `7:1`, puly `24:38` răng), mỗi trục $a$ nhập 5 số nguyên dương tường minh:
- $P_{\text{enc}} \in [200, 16\,777\,216]$: Số xung lệnh motor cần để quay đúng **1 vòng trục motor** (đã tính hộp số điện tử trên Servo Drive).
- $N_g, D_g \in [1, 10\,000]$: Tử số và mẫu số tỉ số truyền hộp số ($i_{\text{gear}} = N_g / D_g$).
- $Z_{\text{motor}}, Z_{\text{screw}} \in [8, 500]$: Số răng puly phía đầu ra hộp số ($Z_1$) và puly gắn trục vitme ($Z_2$), tức $i_{\text{belt}} = Z_{\text{screw}} / Z_{\text{motor}}$.
- $p_{\text{um}} \in [500, 200\,000]$: Bước vitme tính bằng **micromet nguyên (`µm/vòng`)** (ví dụ bước `16.000 mm` lưu chính xác là `16000 µm` để tính phân số nguyên tuyệt đối!).

Quy ước **1 đơn vị lệnh nội bộ của SoftMotion = `1 µm` (`0.001 mm`)** (hoặc `0.001 mm` quy đổi ra xung):
Số xung phát ra trên mỗi `1 mm` (`1000 µm`) dịch chuyển cơ khí bằng phân số hữu tỉ chính xác trên kiểu số nguyên `Int128`:
$$\frac{\text{Pulses}}{\text{mm}} = \frac{1000 \cdot P_{\text{enc}} \cdot N_g \cdot Z_{\text{screw}}}{p_{\text{um}} \cdot D_g \cdot Z_{\text{motor}}} = \frac{U}{V}$$
Chia cả tử và mẫu cho ước chung lớn nhất $g = \gcd(U, V)$ thu được cặp phân số tối giản $(N_{\text{opt}}, D_{\text{opt}}) = (U/g, V/g)$:
- **Kiểm tra giới hạn `DINT` 32-bit có dấu của `SMC606-IEC` (`Axis_Ratio_Nume[n]`, `Axis_Ratio_Denom[n]` $\le 2\,147\,483\,647$):** Nếu $\max(N_{\text{opt}}, D_{\text{opt}}) > 2 \times 10^9$, thuật toán tự dùng phân số liên tục (*Continued Fraction Best Rational Approximation*) ép mẫu số $\le 10^7$ với sai số tương đối $< 10^{-12}$ (nhỏ hơn `0.000001 µm` trên hành trình `1 m`), hoặc từ chối nếu cấu hình vật lý vô lý (ví dụ vượt tần số phát xung cực đại **`2.0 MHz`** của `SMC606-IEC` ở tốc độ chạy nhanh!).
- **Kiểm tra trần tần số xung phần cứng (`2 MHz` Hard Gate):**
  $$f_{\text{pulse,max}} = v_{\text{max,mm/s}} \cdot \left(\frac{\text{Pulses}}{\text{mm}}\right) \le 1\,800\,000\text{ Hz} \quad (\text{dự phòng an toàn } 10\% \text{ dưới trần } 2\text{ MHz})$$
  Nếu vượt `1.8 MHz`, trình kiểm tra báo lỗi cụ thể trên trường `MotorPulsesPerRev` / `FastApproachSpeed` và gợi ý giảm độ phân giải nhận xung điện tử trên Drive!

### 3.2 Toán học cho 2 Chế độ Phản hồi Trục Chấn (`Y` / `Y1, Y2`)
1. **Chế độ `WITHOUT_LINEAR_SCALE` (Phản hồi `OA/OB/OZ` từ Servo + Bù Đàn Hồi Phần Mềm):**
   - Với lực chấn dự kiến $F_{\text{kN}}$ (từ bộ tính `ForceAdvisory` hoặc đọc thực từ Cấp 2/3), độ sâu ép mục tiêu gửi xuống motor được cộng thêm lượng bù đàn hồi dương (ép sâu hơn để bù giãn đai + banh khung chữ C):
     $$\Delta d_{\text{comp}}(F_{\text{kN}}) = \min\!\Big(\Delta d_{\text{cap}},\; c_1 \cdot F_{\text{kN}} + c_2 \cdot F_{\text{kN}}^2\Big)$$
     *(hỗ trợ nhập đơn giản 1 hệ số tuyến tính `LinearComplianceMmPerTon` hoặc nội suy đa tuyến 3 điểm tải hiệu chuẩn thực tế `25% / 50% / 100% MaxTonnage`; khóa cứng trần an toàn `MaxCompensationCapMm`, mặc định `2.50 mm`, để không bao giờ bù lố đâm hỏng khuôn!).*
2. **Chế độ `WITH_LINEAR_SCALE` (Phản hồi Thước Quang `RS-422 ABZ` vào `SMC606-IEC`):**
   - $\Delta d_{\text{comp}} = 0$ ở tầng `Core` vì thước quang gắn trên thanh tham chiếu độc lập đã đo trực tiếp khoảng hở thực bàn–dầm!
   - Tại tầng PLC `SMC606-IEC`:
     - Trong pha `Fast Approach` xuống `Mute Point`: chạy theo quỹ đạo xung mượt.
     - Trong pha `Working` tiến vào `BDC`: vòng ngoài đọc `ScalePosMm = Axis_Encoder[n] * ScaleResMm`, tính sai lệch $\varepsilon_n = Y_{\text{target},n} - \text{ScalePosMm}_n$ và thực hiện **bù hội tụ có giới hạn tốc độ (`Outer Trim`, giới hạn vận tốc bù $\le 2.0\text{ mm/s}$ và vùng chết `±InPositionWindowMm`)** để triệt tiêu `100%` độ giãn đai/khung mà **không gây tự kích dao động dây đai răng**.
     - **Giám sát đứt / nhảy răng dây đai thời gian thực:** Mỗi chu kỳ quét (`2–4 ms`), nếu
       $$\big|\text{MotorCmdPosMm}_n - \text{ScalePosMm}_n\big| > \text{MaxMotorToScaleSlipMm}$$
       thì lập tức kích hoạt lỗi khẩn **`BELT_SLIP_OR_SCALE_FAULT`** (`MC_GearOut` + `MC_Stop` mọi trục!).

---

## 4. Đặc tả Chi tiết Schema Dữ liệu (`MachineDriveConfigV1` & `MachineCalibrationLimitsV1`)

### 4.1 Schema A: `Controller / Drive` (`MACHINE_DRIVE/1` — Tác động: `REHOME_REQUIRED`)

| Sub-Tab | Tên trường | Kiểu & Đơn vị | Miền hợp lệ & Luật kiểm tra chéo |
| :--- | :--- | :--- | :--- |
| **A1. Khung & Trục** | `RamTopology` | Enum | `SINGLE_SCREW_Y` \| `DUAL_SCREW_Y1_Y2` *(đồng bộ `MachineProfile` toàn cục)* |
| | `BendingLengthMm` | `double` (`mm`) | `[300.0 .. 6000.0]` |
| | `ScrewCenterDistanceMm` | `double` (`mm`) | Bắt buộc khi `DUAL_SCREW_Y1_Y2`: `[300.0 .. 6500.0]` |
| | `ScaleCenterDistanceMm` | `double` (`mm`) | Bắt buộc khi `WITH_LINEAR_SCALE` + `DUAL`: `[300.0 .. 6500.0]` |
| | `MaxDaylightMm` / `MaxStrokeMm` | `double` (`mm`) | `[50.0 .. 1000.0]`, bắt buộc `MaxStrokeMm < MaxDaylightMm` |
| | `EnabledAuxAxes` | Flags / Map | Bật độc lập từng trục `X`, `R`, `Z1`, `Z2`, `Crowning` |
| | `ChannelBinding[Axis]` | Enum + Index | Gán `DB25_AXIS_0..5` (kiểm tra **cấm trùng cổng giữa 2 trục đang bật**!); riêng `Crowning` khi `DUAL_SCREW` + đủ `X,R,Z1,Z2` chỉ cho chọn `ETHERCAT_EM02DP_0`, `CANOPEN_NODE`, hoặc `RS485_ACTUATOR` |
| **A2. Truyền Động** *(mỗi trục bật)* | `PulseOutputMode` | Enum (`0..5`) | `0..3` (`Pulse + Dir` các cực tính cạnh/mức), `4..5` (`CW / CCW`) khớp `Axis_SetPulseMode` |
| | `MotorPulsesPerRev` | `int` (`pulse/rev`) | `[200 .. 16777216]` (kiểm tra tổng tần số xung $\le 1.8\text{ MHz}$) |
| | `GearboxRatioNum` / `Denom` | `int` | `[1 .. 10000]` |
| | `PulleyTeethMotor` / `Screw` | `int` (`răng`) | `[8 .. 500]` |
| | `ScrewLeadUm` | `int` (`µm/rev`) | `[500 .. 200000]` (hiển thị UI theo `mm` với 3 chữ số thập phân, vd `16.000 mm`) |
| | `InvertPulseDir` | `bool` | Đảo chiều chuyển động dương |
| **A3. Phản Hồi & I/O** | `YFeedbackMode` | Enum | `WITH_LINEAR_SCALE` \| `WITHOUT_LINEAR_SCALE_SERVO_OAOB` |
| | `YScaleResolutionUm` | Enum (`µm`) | `0.5`, `1.0`, `5.0`, `10.0` *(khi `WITH_LINEAR_SCALE`)* |
| | `ServoFeedbackPulsesPerRev` | `int` (`pulse/rev`) | Xung chia `OA/OB` sau giải mã `4×` trả về từ Servo Drive *(khi `WITHOUT_LINEAR_SCALE` và cho các trục `X,R,Z1,Z2`)* |
| | `InvertEncoderDir[Axis]` | `bool` | Đảo chiều đếm `Axis_Encoder[n]` |
| | `HomingMethod[Axis]` | Enum | `ORG_AND_EZ_LATCH` (khuyến nghị chuẩn) \| `ORG_SWITCH_ONLY` |
| | `SpecialIoPolarity[Axis]` | Bitmask/Enum | Cực tính `EL+`, `EL-`, `ORG`, `ALM` (`LowActive=0` / `HighActive=1`) |
| | `AopdLaserGuardInstalled` | `bool` | Cờ xác nhận có lắp hệ thống bảo vệ ngón tay `AOPD` hợp chuẩn |
| **A4. Kênh Lực & Phanh** | `ForceControlTier` | Enum | `TIER_1_DRIVE_FIXED` \| `TIER_2_RS485_MODBUS` \| `TIER_3_ANALOG_EM06AX` |
| | `DualTorqueDoPin` | `int?` (`0..15`) | Tùy chọn chân `OUT[0..15]` chuyển 2 mức moment ở `TIER_1` (cấm đụng `OUT16/17` nếu dùng `CMP`) |
| | `Rs485Config` | Object | `BaudRate (9600..115200)`, `Parity`, `Y1SlaveId`, `Y2SlaveId`, `TorqueLimitRegAddr`, `ActualTorqueRegAddr`, `ErrorCodeRegAddr` *(khi `TIER_2`)* |
| | `AnalogEm06AxConfig` | Object | `Bus (ETHERCAT_ETH1 | CANOPEN_CAN0)`, `DaChY1/Y2`, `AdChY1/Y2`, `FullScaleVoltageV (10.0)`, `PercentTorqueAt10V (100..300%)` *(khi `TIER_3`)* |
| | `ServoRatedRpm` / `MaxRpm` | `int` (`rpm`) | `[500 .. 6000]`, `MaxRpm >= RatedRpm` |
| | `ServoRatedTorqueNm` | `double` (`N·m`) | `[0.1 .. 500.0]` |
| | `ServoMaxPeakTorquePercent` | `int` (`%`) | `[100 .. 350]` |
| | `BrakeReleaseDelayMs` / `EngageDelayMs` | `int` (`ms`) | `[20 .. 1000]` (trình tự chống sụt dầm khi bật/tắt `SRVON`) |

---

### 4.2 Schema B: `Calibration / Limits` (`MACHINE_CALIB/1` — Tác động: `HOT_APPLY_STOPPED`, trừ đổi `RefPos`)

| Sub-Tab | Tên trường | Kiểu & Đơn vị | Miền hợp lệ & Luật kiểm tra an toàn |
| :--- | :--- | :--- | :--- |
| **B1. Gốc & Bù Đàn Hồi** | `ReferencePositionMm[Axis]` | `double` (`mm`) | Tọa độ nạp tại điểm gốc `ORG/Z` *(riêng đổi trường này gắn nhãn `REHOME_REQUIRED`)* |
| | `BacklashCompMm[AuxAxis]` | `double` (`mm`) | `[0.000 .. 2.000]` cho các trục cử sau `X, R, Z1, Z2` |
| | `NoScaleComplianceMmPerTon` | `double` (`mm/t`) | `[0.000 .. 0.250]` *(hiển thị & hiệu lực khi `WITHOUT_LINEAR_SCALE`)* |
| | `NoScaleCurve3PtMm` | `double[3]` (`mm`) | Bù phi tuyến tùy chọn tại `25% / 50% / 100% MaxTonnage` (tăng đơn điệu) |
| | `MaxCompensationCapMm` | `double` (`mm`) | `[0.10 .. 5.00]` — trần cứng bảo vệ chống cộng bù lố |
| | `MaxMotorToScaleSlipMm` | `double` (`mm`) | `[0.20 .. 5.00]` *(hiển thị & hiệu lực khi `WITH_LINEAR_SCALE` — phát hiện nhảy răng/đứt đai)* |
| **B2. Tốc Độ & Xả Nén** | `FastApproachSpeedMmS` | `double` (`mm/s`) | `[5.0 .. 250.0]` (không vượt tốc độ ứng với `ServoMaxRpm`) |
| | `DefaultMuteOffsetMm` | `double` (`mm`) | `[1.5 .. 25.0]` — điểm đổi tốc an toàn phía trên mặt phôi |
| | `MaxWorkingSpeedMmS` | `double` (`mm/s`) | **Khóa cứng `<= 10.0 mm/s` khi `AopdLaserGuardInstalled = false` (`ISO 12622`)**; tới `25.0 mm/s` khi `true` |
| | `DecompressionDistanceMm` | `double` (`mm`) | `[0.05 .. 5.00]` — quãng đường xả thế năng đàn hồi khung + đai ở đáy BDC |
| | `DecompressionSpeedMmS` | `double` (`mm/s`) | `[0.5 .. 15.0]` |
| | `FastReturnSpeedMmS` | `double` (`mm/s`) | `[5.0 .. 250.0]` |
| | `RamAccMmS2` / `Dec` / `EStopDec` | `double` (`mm/s²`) | `[50.0 .. 5000.0]`, `EStopDec >= RamDecMmS2` |
| | `SCurveJerkMs` | `int` (`ms`) | `[10 .. 500]` (cấm `= 0` để tránh lỗi nội suy Leadshine) |
| **B3. Lực, Nhiệt I²t & Crowning** | `DrivetrainEfficiency` | `double` | `[0.50 .. 0.98]` (mặc định `0.85`, hiệu chuẩn thực tế bằng Load Cell) |
| | `MaxMachineTonnageTon` | `double` (`t`) | `[1.0 .. 500.0]`, kiểm tra chéo $\le$ lực cực đại sinh được bởi Servo ở `ServoMaxPeakTorquePercent` |
| | `MaxSingleScrewTonnageTon` | `double` (`t`) | `[1.0 .. 300.0]` (bảo vệ chấn lệch tâm trên máy `2 vitme`) |
| | `HighLoadDwellThresholdPct` | `int` (`% Rated`) | `[100 .. 250]` (ngưỡng dòng tĩnh bắt đầu tính giới hạn nhiệt `$I^2t$`) |
| | `MaxHighLoadDwellSec` | `double` (`s`) | `[0.10 .. 5.00]` — tự cắt/giới hạn thời gian ngâm đáy BDC tránh cháy cuộn dây motor |
| | `CrowningGainMmPerTonPerM` | `double` | `[0.000 .. 0.500]` *(khi bật trục thứ 7 `Crowning`)* |
| **B4. Đồng Bộ Y1–Y2 & Bảo Trì** | `SoftLimitMinMm` / `MaxMm` | `double` (`mm`) | `SoftLimitMinMm < SoftLimitMaxMm` cho từng trục bật |
| | `InPositionWindowMm` | `double` (`mm`) | `[0.002 .. 0.100]` (mặc định `0.005 mm` có thước, `0.015 mm` không thước) |
| | `MaxAllowedTiltMm` | `double` (`mm`) | `[0.00 .. 5.00]` *(khi `DUAL_SCREW` — giới hạn nghiêng dầm chấn côn bảo vệ ray trượt & đai ốc)* |
| | `DynamicSkewWarningMm` | `double` (`mm`) | `[0.05 .. 2.00]` — vượt ngưỡng thì hãm tốc kéo đồng bộ lại |
| | `CriticalSkewTripMm` | `double` (`mm`) | `[0.20 .. 5.00]`, bắt buộc `> DynamicSkewWarningMm` — vượt ngưỡng thì PLC cắt khẩn `MC_GearOut` + `MC_Stop` cả `Y1, Y2`! |
| | `AutoLubeWipeEveryStrokes` | `int` (`strokes`) | `0` (tắt) hoặc `[50 .. 5000]` — chu kỳ nhắc/chạy mở hết hành trình phủ lại màng mỡ rãnh bi vitme |

---

## 5. Giao thức Đồng bộ Thanh ghi với `SMC606-IEC` & Bảo toàn Mất điện

Để tránh mọi bẫy dữ liệu của `SMC606-IEC` (lệch địa chỉ Modbus `+1`, biến `PERSISTENT RETAIN` chỉ an toàn với kiểu `32-bit`, và lỗi áp dụng nửa chừng khi đang truyền):
1. **Đóng gói Khung Cấu hình 32-bit Chuẩn (`DDS` / `DDU` / `DR` — Stride 2 trên Modbus TCP `4x`):**
   - Toàn bộ tham số chuyển xuống PLC được chuẩn hóa thành khối mảng 32-bit liên tiếp (`DINT` đơn vị nguyên `µm`, `µm/s`, `ms`, `xung` và `UDINT` cho cờ bitmask + `CRC32` IEEE 802.3).
2. **Bắt tay 2 Pha Nguyên tử (`Staging Buffer -> Atomic Commit`):**
   - Bước 1: `Pressbrake.Core` kiểm tra máy đang `STOPPED`, lưu bản ghi mới vào SQLite CAS (trạng thái `STORED_PENDING_PLC_SYNC`), ghi khối dữ liệu vào vùng đệm Staging `DDU[100..259]` kèm `ConfigRevision` và `CRC32`.
   - Bước 2: `Pressbrake.Core` tăng thanh ghi `CFG_CMD_SEQ` (`DDU[98]`).
   - Bước 3: Chương trình ST trên `SMC606-IEC` phát hiện `CFG_CMD_SEQ <> CFG_ACK_SEQ`:
     - Kiểm tra `bAllAxesStopped = TRUE` **và** tự tính lại `CRC32` trên toàn vùng `DDU[100..259]`.
     - Nếu khớp `CRC32`: chép nguyên tử sang biến `VAR_GLOBAL PERSISTENT RETAIN` (kiểu `ARRAY OF DINT/UDINT` 32-bit an toàn mất điện) + bật cờ cho `Task_FileManage (250ms, prio=20)` ghi bản sao dự phòng vào `UsrConfig/machine_cfg.bin`; cập nhật `Axis_Ratio_Nume/Denom`, `SoftLimit`, `SpecialIO`, hạ `bIsHomed := FALSE` nếu có cờ `REHOME_REQUIRED`, rồi ghi `CFG_ACTIVE_CRC32` và `CFG_ACK_SEQ := CFG_CMD_SEQ`.
     - Nếu sai `CRC32` hoặc trục đang nhúc nhích: giữ nguyên cấu hình cũ, ghi mã lỗi từ chối vào `CFG_ERR_CODE` và cập nhật `CFG_ACK_SEQ`.
   - Bước 4: `Pressbrake.Core` đọc lại (`Readback`) `CFG_ACTIVE_CRC32` và `CFG_ACTIVE_REV`; khi khớp tuyệt đối mới chuyển trạng thái hiển thị trên HMI sang **`VERIFIED_RUNTIME`**! (Ở chế độ Offline `--transport=fake`, `Smc606FakeTransport` mô phỏng đầy đủ bộ kiểm tra `CRC32` + `CFG_ACK_SEQ` này).

---

## 6. Chiến lược Kiểm thử & Tiêu chí Nghiệm thu theo Giai đoạn

1. **Giai đoạn 1 (Hiện tại — Thiết kế & Duyệt Giao diện):**
   - Chủ dự án duyệt tài liệu đặc tả này cùng bản nháp giao diện tương tác `1280×800` tại `docs/drafts/v0.1/PARAMETERS-MACHINE-SETTINGS-B02.html`.
2. **Giai đoạn 2 (Triển khai Phần mềm Offline C# trên 4 Repo Code):**
   - Unit tests `Pressbrake.Contracts.Tests`: serialization & version compatibility cho `MachineDriveConfigDto` / `MachineCalibrationLimitsDto`.
   - Unit tests `Pressbrake.Calculation.Tests` & `Application.Tests`: kiểm thử rút gọn phân số `GCD` (`Int128` $\rightarrow$ `DINT`), bắt lỗi vượt tần số `1.8 MHz`, khóa cứng `Working Speed <= 10.0 mm/s` khi `AOPD = false`, tính bù đàn hồi `No-Scale` có trần an toàn `Cap`, tính `Crowning`, và máy trạng thái 2 pha `REHOME_REQUIRED` vs `HOT_APPLY_STOPPED` + `DEMO_EDITOR/1` không suy giảm (`155/155` test cũ vẫn xanh).
   - Visual & Desktop tests `Pressbrake.Hmi.Tests`: render đủ 8 sub-tab `VI/EN` ở `1280×800`, kiểm chứng ẩn/hiện động khi chuyển `1 Vitme` ↔ `2 Vitme` và `Có thước quang` ↔ `Không thước quang`.
3. **Giai đoạn 3 (PLC `SMC606-IEC` ST & Nghiệm thu Tủ điện Thật — cần cấp quyền `hardware_authorized = true` riêng):**
   - Xuất project CODESYS ST chuẩn nạp `SMC606-IEC` + driver `Smc606IecModbusTransport`; test bench không tải trước khi nối cơ khí (`H0–H5`).
