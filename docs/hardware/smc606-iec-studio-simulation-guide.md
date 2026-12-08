# Hướng Dẫn Nạp `PLCopen XML`, Mô Phỏng Offline & Trace `SMC606-IEC` (`M3-U4`)

> **Ranh giới An toàn Bắt buộc (`hardware_authorized = false`):**
> Tài liệu này **CHỈ** áp dụng cho môi trường **Mô phỏng Ngoại tuyến (CODESYS SoftMotion Offline Simulation)** trên máy tính kỹ sư qua địa chỉ **loopback `127.0.0.1`**.
> **TUYỆT ĐỐI KHÔNG** kết nối mạng tới địa chỉ IP tủ điện vật lý hoặc bật nguồn servo thật trước khi hoàn thành thủ tục phê duyệt phần cứng `M5-U2` (`hardware_authorized = true`).

---

## 1. Tổng Quan Gói Xuất `PLCopen XML`
- **Tệp đóng gói chuẩn TC6 (`http://www.plcopen.org/xml/tc6_0200`):**
  `repo-hardware/plc-smc606-iec/dist/Pressbrake_SMC606_IEC_v1.plcopen.xml`
- **Công cụ tái sinh & kiểm tra sai lệch byte-for-byte:**
  ```powershell
  python -B scripts/gen_smc606_registers.py --check
  python -B scripts/export_plcopen_xml.py --check
  ```
- **Thành phần bên trong gói XML (đồng bộ 100% mã băm `SCHEMA_FINGERPRINT_CRC32 = 16#E7FE7A80`):**
  1. **5 kiểu `STRUCT` (`DUT`):** `ST_SlotConfig`, `ST_SlotRuntime`, `ST_StepRecipeRuntime`, `ST_SafetyInterlockState`, `DUT_CAMTABLE`.
  2. **3 bảng biến toàn cục (`GVL`):**
     - `GVL_Smc606RegisterMap` (`CONSTANT`, ánh xạ 16-Slot `DDS[0..755]`).
     - `GVL_PersistentConfig` (`PERSISTENT RETAIN`, thuần 32-bit `DINT`/`UDINT` theo Playbook Rule #7).
     - `GVL_PressbrakeRuntime` (cầu nối đa tác vụ, `sModbusIpAddr := '127.0.0.1'`, xung reset `diHwResetPulseMs`).
  3. **11 đơn vị mã nguồn (`POU`):** `FC_ComputeDintCrc32`, `FB_AxisSlotWrapper`, `POU_01_SafetyGuard` → `POU_06_HardwareCommit`, `PRG_MainTask_2ms`, `PRG_CommTask_10ms`, `PRG_StorageTask_250ms`.
  4. **3 tác vụ đa nhiệm (`Task Configuration`):**
     - `MainTask`: `Cyclic t#2ms`, `Priority = 0` → `PRG_MainTask_2ms` (`POU_01` → `POU_06`, kết thúc bằng `PD606_IO_Cmd(..., LimtAxisSpeedJump := FALSE)`).
     - `CommTask`: `Cyclic t#10ms`, `Priority = 10` → `PRG_CommTask_10ms` (`Task_EtherNet_ModbusTCPIP`, `CRC32`, `DDS[13] == DDS[192]`, `RS485`).
     - `StorageTask`: `Cyclic t#250ms`, `Priority = 20` → `PRG_StorageTask_250ms` (`FileManage` cách ly hoàn toàn khỏi `MainTask`).

---

## 2. Bước 1 — Tạo Project Chuẩn trong Leadshine SMC IEC Studio (Tránh Lỗi `C0180`/`C0136`)
1. Mở **Leadshine SMC IEC Studio** → `File -> New Project -> SMC standard project` (chọn thiết bị `SMC606` / `Device ID: 109D 0002`).
2. **Nhất quán bộ phiên bản (Playbook Rule #3 — KHÔNG trộn bộ cũ/mới):**
   - *Bộ khuyến nghị:* Device `3.5.9.50` + Compiler `3.5.9.50` + Thư viện chung `3.5.9.50` + SoftMotion `4.1.0.0`.
   - *Hoặc bộ tương thích 73 project mẫu:* Device `3.5.5.20` + Thư viện chung `3.5.5.0` + SoftMotion `3.5.5.0`.
   - Tuyệt đối không pha trộn hai bộ phiên bản để tránh lỗi biên dịch `C0180: duplicate SM3_BASIC` và `C0136: ambiguous MC_Power`.
3. Xác nhận cây thiết bị (`Device Tree`) giữ nguyên:
   - **`M_Trg`** (thiết bị đồng bộ FPGA bắt buộc cho `PD606_IO_Cmd`).
   - **`SoftMotion General Axis Pool`** chứa đủ 6 trục ảo **`Axis_0` .. `Axis_5`** (chế độ `bVirtual = TRUE` khi chạy Simulation).
4. Trong **Library Manager**, đảm bảo đã nạp đủ bộ thư viện không chứa G-code (`SM3_CNC` không sử dụng):
   - `#IoStandard`, `#SM3_Basic`, `Standard`, `SMC606`, `SingleAxisLib`, `HMI`, `SMC_Communication`, `RS485`, `FileManage`.

---

## 3. Bước 2 — Import `Pressbrake_SMC606_IEC_v1.plcopen.xml` & Kiểm Tra Ánh Xạ
1. Chọn nút `Application` trong cây dự án → `Project -> PLCopenXML -> Import...`.
2. Trỏ tới `repo-hardware/plc-smc606-iec/dist/Pressbrake_SMC606_IEC_v1.plcopen.xml` → chọn toàn bộ các mục (`DUT`, `GVL`, `POU`, `Task Configuration`) → bấm **OK**.
3. Xác nhận trong `Task Configuration` chỉ chạy đúng 3 Task (`MainTask 2ms/0`, `CommTask 10ms/10`, `StorageTask 250ms/20`); xóa hoặc vô hiệu hóa `PLC_PRG` mẫu mặc định nếu còn tồn tại để tránh xung đột `PD606_IO_Cmd`.
4. Kiểm tra ánh xạ con trỏ trục mặc định trong `POU_06_HardwareCommit` (chạy 1 lần khi `bHardwareInitDone = FALSE`):
   - `apAxisRef[0..5]` tự động gắn `ADR(Axis_0)` .. `ADR(Axis_5)` tương ứng `Y1, Y2, X, R, Z1, Z2`.
   - Trục thứ 7 (`SLOT_IDX_CROWN = 6`) chạy qua CANopen `CAN0` PDO (`wCrownCanControlWord`/`wCrownCanStatusWord`) hoặc chuyển sang `DB25` trên máy 5 trục.
5. Nhấn **F11 (`Build -> Generate Code`)** và xác nhận **`0 Errors, 0 Warnings`**.

---

## 4. Bước 3 — Chạy Offline Simulation & Nối Thử Loopback `127.0.0.1`
1. Trên thanh menu chọn **`Online -> Simulation`** (biểu tượng chữ `SIM` đỏ sáng ở góc dưới bên phải; giữ nguyên `hardware_authorized = false`).
2. Nhấn **Alt+F8 (`Online -> Login`)** → chọn *Create and download* → nhấn **F5 (`Start`)**.
3. Kiểm tra nhanh trong **Watch Window**:
   - `GVL_Smc606RegisterMap.SCHEMA_FINGERPRINT_CRC32` = `16#E7FE7A80`.
   - `GVL_PressbrakeRuntime.sModbusIpAddr` = `'127.0.0.1'`.
   - `GVL_PressbrakeRuntime.diPlcMonoMs` tăng đều `+2 ms` mỗi chu kỳ `MainTask`.
   - `DDS[13] = DDS[192]` (`DDS_TELEMETRY_FRAME_SEQ_HEAD == TAIL`) tăng đều mỗi `10 ms`.
4. **Kịch bản kiểm tra vận hành mô phỏng (không dùng phần cứng thật):**
   - Đặt `IN[0] := TRUE; IN[1] := TRUE; IN[2] := TRUE; IN[3] := TRUE; IN[6] := TRUE;` (mô phỏng các tiếp điểm an toàn NC mức thấp đang đóng bình thường).
   - Gửi lệnh `CMD_RESET_FAULTS` → quan sát `diHwResetPulseMs` đếm ngược `250 -> 0 ms` rồi tự kích `bResetFaultsReq` nhả `bSafetyStoLatched`.
   - Bật `bServoEnableMasterReq := TRUE` → xác nhận đủ 2 bước (`SRVON` + `MC_Power.Status`) và trễ nhả phanh `tBrakeReleaseDelay = T#80MS`.
   - Chạy thử 1 chu trình `OperatorPedal` (`diSimPedalCode = 3` `PEDAL_DOWN_BEND`) và 1 chu trình `RobotAutoCell` (`udiSimRobotBits` kích lần lượt `H1 -> H2 -> H3`).
   - Kiểm tra đối chiếu với bộ kiểm thử C# HIL-in-Software của `Pressbrake.Core`:
     `dotnet test repo-core/tests/Pressbrake.Core.Tests/Pressbrake.Core.Tests.csproj --filter Smc606Hil` (kết nối `Smc606ModbusTransport` tới `VirtualPlcModbusTwin` loopback `127.0.0.1:0`).

---

## 5. Bước 4 — Cấu Hình `CODESYS Trace` (`2 ms`) & Tiêu Chí Nghiệm Thu Đồ Thị
Thêm đối tượng `Trace` dưới `Application`, gán **Task = `MainTask` (`2 ms`)**, bộ đệm ≥ `4096` mẫu (`~8.2 s`), và nạp đúng bộ kênh đo sau:

| Nhóm đo | Biến Trace (`GVL_PressbrakeRuntime.*`) | Tiêu chí nghiệm thu trên đồ thị Trace |
| :--- | :--- | :--- |
| **Đồng bộ dầm `Y1–Y2`** | `astSlotRt[0].diCmdPosUm`, `astSlotRt[0].diActPosUm`, `astSlotRt[1].diActPosUm`, `stSafety.diY1Y2SkewNm` | Sai lệch lệch dầm `\|diY1Y2SkewNm\| < 100,000 nm` (`0.10 mm`) suốt `FastApproach -> BendingPress -> FastReturn`; không vọt lố tại điểm `Mute`. |
| **Chuyển tốc `Mute` & `ISO 12622`** | `astSlotRt[0].diActVelUmS`, `diCyclePhaseCode`, `diSubPhaseCode` | Giảm tốc mượt qua `SUBPHASE_MUTE_TRANSITION` bằng `LT_MoveAbsChangePosVel` (không có bậc vận tốc về `0`); khi `bAopdEnabled = FALSE`, tốc độ ép khóa cứng `<= 10,000 um/s` (`10 mm/s`). |
| **Độ chính xác BDC & Nhiệt `$I^2t$`** | `astSlotRt[0].diActTorquePermille`, `diThermalI2tAccum` | Vòng bù thước quang `MC_MoveSuperImposed` giữ tốc độ `<= 2,000 um/s` không gây dao động vùng chết `±diInPosWindowUm`; `diThermalI2tAccum` tích lũy tại `Dwell` và giảm dần ngoài `Dwell`. |
| **Bắt tay `H1–H3` & Cam `SF1/SF2`** | `udiHandshakeOutBits`, `udiRobotInBits`, `bCamEngageReq`, `bCamInSync` | `SUBPHASE_PINCH_POINT_CLAMP` giữ chờ cho tới khi `bPinchRetractDone` và `bCamInSync = TRUE` trước khi bước vào `SUBPHASE_BENDING_PRESS`. |
| **Cắt khẩn & Dừng chu kỳ** | `stSafety.bForceGearOutAll`, `stSafety.bForceStopAll`, `bStopCycleReq` | Khi kích `bStopCycleReq` ở bất kỳ pha nào (kể cả `PHASE_RETURNING`), `diCyclePhaseCode` chuyển ngay sang `PHASE_STOP_REQUESTED -> PHASE_STOPPED`; khi tiêm lỗi skew/E-Stop/AOPD, `bForceGearOutAll` & `bForceStopAll` bật đồng thời trong cùng 1 chu kỳ `2 ms` và `MC_Stop` không phát sinh lỗi `184`. |
