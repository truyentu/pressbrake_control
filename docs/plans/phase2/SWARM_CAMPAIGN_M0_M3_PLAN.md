# Kế Hoạch Triển Khai Chi Tiết Chiến Dịch Swarm Giai Đoạn 2A (`M0 → M3`: Hệ Điều Khiển Lõi `SMC606-IEC` & PLC Ảo HIL)

- **Trạng thái:** `PLAN_READY_FOR_SWARM_EXECUTION`
- **Phạm vi Chiến dịch Đợt 1 (`M0 → M3`, gồm `11` Units từ `M0-U1` đến `M3-U4`):** Hoàn thành **100% kiến trúc điều khiển phần mềm + giao thức `Modbus TCP` 16-Slot + PLC Ảo HIL + Hộp đen Debug + trọn bộ Firmware PLC `SMC606-IEC` (`IEC 61131-3 ST/LD`)** ở chế độ an toàn `hardware_authorized = false` (`127.0.0.1` loopback). *(Các mốc `M4` ghép 3D Simulation ngoài & `M5` đấu tủ điện thật sẽ chạy ở Chiến dịch Đợt 2).*
- **Tài liệu gốc bắt buộc bám sát:**
  - [01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md](../../simulation-handoff/01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md)
  - [smc606-iec-capability-playbook.md](../../hardware/smc606-iec-capability-playbook.md)
  - [PHASE2_MASTER_ROADMAP.md](../../roadmap/PHASE2_MASTER_ROADMAP.md)
  - [CARBON_NEON_PROTOCOL.md](CARBON_NEON_PROTOCOL.md)

---

## 1. Quy Trình Vận Hành Của `Carbon High` Coordinator Trong Chiến Dịch Này

1. Đọc `CURRENT_STATE.md`, `phase2-milestones.json`, `CARBON_NEON_PROTOCOL.md` và `swarm_pane/SKILL.md`.
2. Gọi `swarm(action="models", all=true)` để xác định đúng tên model của **`Neon xHigh`** và **`Carbon High`**.
3. Khởi tạo đội hình Swarm (`workspace: "inherit"` cho tất cả):
   - `neon-impl` (ghim model **`Neon xHigh`**): Chuyên gia thực thi TDD, viết code C# / Python / IEC ST, chạy `gate_phase2.py` & `gate_local.ps1 -Strict`, commit vào nhánh `p2/<unit-id>-*`.
   - `carbon-auditor` (ghim model **`Carbon High`**): Kiểm toán viên độc lập chỉ-đọc, soi từng dòng `git diff` đối chiếu với Spec, `ISO 12622` và 15 quy tắc Playbook Leadshine.
4. Thực thi tuần tự từng Unit dưới đây (`M0-U1` và `M1-U1` đã có sẵn file `*-work-order.md`; từ `M1-U2` đến `M3-U4`, trước khi giao `@neon-impl`, Coordinator tạo file `docs/plans/phase2/<UNIT>-work-order.md` chứa khối `WORK_ORDER_META` khóa danh sách `files_allowed` dựa trên đặc tả dưới đây):

---

## 2. Đặc Tả Kỹ Thuật Từng Unit (`M0-U1` $\rightarrow$ `M3-U4`)

### Milestone `M0` — Chốt Nền Móng `v0.2.0-machine-settings`
- **`M0-U1`** *(Đã có [M0-U1-work-order.md](M0-U1-work-order.md))*: Commit bộ tài liệu Phase 2 trên `pressbrake-docs`, fast-forward merge chuỗi nhánh `e6/*` vào `main` trên cả 5 repo (giữ nguyên các nhánh cũ, `0` xóa file), gắn annotated tag `v0.2.0-machine-settings` trên cả 5 repo, xác nhận `193/193` tests & cả 2 Gate `PASS`.

### Milestone `M1` — Bản Đồ Thanh Ghi `16-Slot`, Codegen & `Contracts v1.3.0`
- **`M1-U1`** *(Đã có [M1-U1-work-order.md](M1-U1-work-order.md))*: Tạo `docs/contracts/smc606_register_map.json` (4 phân vùng `DDS[0..755]`, `16` khe trục `Y1, Y2, X, R, Z1, Z2, CROWN, X2, R2, SF1, SF2, Y3, Y4, AUX1..3`, cờ `AutomationHandshakeBits`, `TelemetryFrameSeqHead/Tail`) + script `scripts/gen_smc606_registers.py` sinh `Smc606RegisterMap.g.cs` & `GVL_Smc606RegisterMap.g.st` + unit tests chống drift.
- **`M1-U2` (`Pressbrake.Contracts v1.3.0`):**
  - Nhánh: `p2/m1-u2-contracts-v1.3` trên `repo-contracts`.
  - Bổ sung các kiểu dữ liệu bất biến tương thích ngược 100%:
    - Mở rộng `AxisChannelKind` thêm `EtherCatCoe = 10` (cho trục mở rộng `8..15`), giữ nguyên các giá trị enum `0..9`.
    - Thêm `TriggerModeKind` (`OperatorPedal = 0`, `RobotAutoCell = 1`), `AutomationHandshakeDto`, và `Smc606StepRecipeDto` (chứa `RecipeSeqId`, `ExpectedCrc32`, `TriggerMode`, `MuteYUm`, `PinchPointYUm`, `PinchPauseEnable`, `BackgaugeRetractXUm`, `PressSpeedUmS`, `DwellMs`, `DecompDistUm`, `DecompSpeedUmS`, `ReturnYUm`, `TorqueLimitPermille`, `SheetThicknessUm`, `DieVOpeningUm`, `IReadOnlyList<int> SlotTargetPosUm` 16 phần tử).
  - Nâng version gói NuGet lên `1.3.0` (giữ `ProtocolVersion` tương thích lùi), đóng gói `.local-nuget/Pressbrake.Contracts.1.3.0.nupkg` (`0` `.pdb`, `0` path leaks) + viết đầy đủ round-trip & negative validation tests.
- **`M1-U3` (`Pressbrake.Core` `16-Slot` & Recipe Builder):**
  - Nhánh: `p2/m1-u3-core-16slot-recipe` trên `repo-core` (và cập nhật reference `1.3.0` trên `repo-hardware`, `repo-hmi`).
  - Mặc định hóa cấu hình chuẩn công nghiệp `7 trục` (`CROWN` dùng `CanOpenNode` trên `CAN0` tốn `0 USD` module mở rộng) và hỗ trợ preset `5 trục` (`CROWN` trên `Db25Axis4`) + hỗ trợ ánh xạ tới `16` khe trục.
  - Tạo `StepRecipeBuilder.cs` (`≤ 220` dòng) trong `Pressbrake.Application` chuyển đổi `BendStepDto + Punch + Die + MachineSettings` thành `Smc606StepRecipeDto` có tính `CRC32` chuẩn IEEE 802.3. Publish lại `repo-core/artifacts/publish` sạch `0` leaks.

### Milestone `M2` — Giao Thức `Modbus TCP` Thật, `VirtualPlcModbusTwin` & Hộp Đen Debug
- **`M2-U1` (`ModbusTcpClient` & `DintRegisterCodec` trong `repo-hardware`):**
  - Tạo project mới `repo-hardware/src/Pressbrake.Transport.Smc606Modbus/Pressbrake.Transport.Smc606Modbus.csproj` (thêm vào `Pressbrake.Hardware.slnx`, chỉ phụ thuộc `Pressbrake.Contracts`, **KHÔNG** chạm `Pressbrake.Transport.Fake` để giữ nguyên luật cấm socket ở Fake).
  - Cài đặt framing `Modbus TCP` chuẩn MBAP (`FC03` Read Holding Registers tối đa `120` words/gói, `FC16` Write Multiple Registers tối đa `120` words/gói), giải mã chính xác thứ tự Low-Word / High-Word 32-bit `DINT` của `SMC606-IEC`, timeout cấu hình chặt, chống đọc rách khung bằng cặp `TelemetryFrameSeqHead == TelemetryFrameSeqTail`.
- **`M2-U2` (`VirtualPlcModbusTwin` & `PlcFaultInjector` trong `repo-hardware`):**
  - Xây dựng máy chủ `Modbus TCP` chạy trên `127.0.0.1:0` (cổng động cho test song song hoặc cổng cấu hình cho chạy live demo) giữ mảng `DDS[0..4999]` trong RAM, thực thi đúng **Máy Trạng Thái 10 Pha** (`Idle -> Preparing -> Positioning -> WaitLoadAndTrigger -> FastApproach -> MuteTransition -> PinchPointClamp -> Bending -> Dwell -> WaitUnloadHold -> Decompression -> Returning -> Completed`), kiểm tra `CRC32`, khóa lệch dầm `|Y1 - Y2| > CriticalSkewTrip`, kiểm tra trượt đai, và hỗ trợ `PlcFaultInjector` (ngắt kết nối đột ngột, làm hỏng `CRC32`, bơm độ lệch `Y1/Y2`, giả lập đạp nấc 3 `EmergencyStop`, giả lập tín hiệu Robot `H1–H3`).
- **`M2-U3` (`Smc606ModbusTransport` + `BlackboxFlightRecorder`):**
  - Hoàn thiện `Smc606ModbusTransport : ITransport` kết nối `Pressbrake.Core` với `SMC606-IEC` (khóa cứng guard: khi `hardware_authorized == false`, chỉ cho phép kết nối tới `IPAddress.Loopback` `127.0.0.1` / `::1`, từ chối mọi IP mạng ngoài với mã lỗi `SMC606_HARDWARE_NOT_AUTHORIZED`!).
  - Trong `repo-core`, thêm `BlackboxFlightRecorder` (`RingBuffer` 512 khung Telemetry không cấp phát GC thừa) tự động ghi file `debug_output/flight-recorder/blackbox-<utc>-<reason>.jsonl` mỗi khi chuyển sang `FaultStopped`, `StopRequested` khẩn hoặc mất kết nối Modbus.
  - Viết bộ 12 ca kiểm thử E2E HIL-in-Software chạy toàn tuyến `Core <-> Modbus TCP Socket <-> VirtualPlcModbusTwin`.

### Milestone `M3` — Firmware PLC `SMC606-IEC` Chuẩn Công Nghiệp (`6 POUs ST/LD` + `PLCopen XML`)
- **`M3-U1` (`FB_AxisSlotWrapper` & `POU_01_SafetyGuard`):**
  - Trong `repo-hardware/plc-smc606-iec/`, viết:
    - `GVL_PressbrakeRuntime.st` & `GVL_PersistentConfig.st` (vùng `VAR_GLOBAL PERSISTENT RETAIN` **chỉ dùng `DINT / UDINT`** kèm kiểm chứng `CRC32` khi khởi động).
    - `FB_AxisSlotWrapper.st`: Bọc con trỏ `POINTER TO AXIS_REF_SM3`, thực hiện bật 2 bước (`Axis_SetServOn` + `MC_Power`), và **luôn gọi `MC_Stop` ở ngoài nhánh điều kiện** để tự nhả `Execute := FALSE` sau khi `Done = TRUE` (triệt tiêu vĩnh viễn lỗi `SMC_BLOCKING_MC_STOP_WASNT_CALLED = 184`).
    - `POU_01_SafetyGuard.st`: Quét đầu mỗi chu kỳ `2 ms` toàn bộ `IN[]` (nhớ đảo cực tính Active-Low của `SMC606-IEC`!), `Axis_Alrm[]`, `Axis_ElP/ElN[]`, `|Y1 - Y2 - Tilt| <= CriticalSkewTrip`, `|MotorMm - ScaleMm| <= MaxBeltSlip`, `Watchdog`; khi vi phạm kích đồng thời `MC_GearOut` + `MC_Stop` tất cả các khe trục đang bật.
- **`M3-U2` (`POU_02_ScaleAndLatch` & `POU_03_BackgaugeAux`):**
  - `POU_02_ScaleAndLatch.st`: Đọc `Axis_Encoder[0..5]` (hỗ trợ cả `WithLinearScale` lẫn dự phòng `WithoutLinearScaleServoOaOb`), cài đặt state machine Homing siêu chính xác bằng chốt cứng FPGA `ZeroLatch` / `EzLatch` (nhớ đảo `NOT Axis_Org[n]` cho `SMC_Homing`), nạp `RefPosition_um`.
  - `POU_03_BackgaugeAux.st`: Điều khiển định vị các trục cữ đang `Enabled` (`X/X1/X2, R/R1/R2, Z1, Z2`) có bước lùi `X` chống va cối tự động + giao tiếp PDO `CANopen` (`CAN0`) điều khiển trục thứ 7 `CROWN`.
- **`M3-U3` (`POU_04_SheetFollowerCam`, `POU_05_RamCycleAndCell`, `POU_06_HardwareCommit` & `Comm/Storage Tasks`):**
  - `POU_04_SheetFollowerCam.st`: Khởi tạo động `DUT_CAMTABLE` + `MC_CamTableSelect / MC_CamIn` để `SF1, SF2` (khi bật) bám theo vị trí `Y1, Y2`.
  - `POU_05_RamCycleAndCell.st`: Máy trạng thái 10 pha chuẩn (`MC_GearIn` đồng bộ `Y1–Y2`, `LT_MoveAbsChangePosVel` chuyển tốc mượt tại `Mute Point` `≤ 10 mm/s`, `MC_MoveSuperImposed` bù thước quang cuối hành trình, bảo vệ tích phân nhiệt `$I^2t$` tại `Dwell`, cổng bắt tay Robot `H1–H3` + `Backgauge Retract` + `AngleCheckReHit`, xả nén `Decompression` mượt).
  - `POU_06_HardwareCommit.st` (cuối `MainTask 2ms`): Gọi mọi `FB_AxisSlotWrapper` và gọi `PD606_IO_Cmd` (đúng chính tả `LimtAxisSpeedJump`).
  - `PRG_CommTask_10ms.st` (`Task_EtherNet_ModbusTCPIP` + kiểm `CRC32` staging + đọc/ghi `RS485` Torque Drive) & `PRG_StorageTask_250ms.st`.
- **`M3-U4` (`PLCopen XML Exporter` & Kiểm Định Cú Pháp ST Toàn Diện):**
  - Viết `scripts/export_plcopen_xml.py` (`≤ 260` dòng) đóng gói toàn bộ các file `.st` trong `repo-hardware/plc-smc606-iec/` thành 1 file chuẩn `repo-hardware/plc-smc606-iec/dist/Pressbrake_SMC606_IEC_v1.plcopen.xml` để import trực tiếp vào **SMC IEC Studio (CODESYS V3.5)**, kèm tài liệu hướng dẫn chạy **CODESYS SoftMotion Offline Simulation** và cấu hình `Trace` tại `docs/hardware/smc606-iec-studio-simulation-guide.md`.

---

## 3. Tiêu Chí Đóng Chiến Dịch Đợt 1 (`Campaign M0–M3 Exit Criteria`)
1. Toàn bộ `11/11` Units (`M0-U1` .. `M3-U4`) đạt trạng thái `DONE` trong `docs/roadmap/phase2-milestones.json` và được kiểm toán độc lập bởi `Carbon High`.
2. `scripts/gate_phase2.py` và `scripts/gate_local.ps1 -Strict` đạt **`PASS` (`0` lỗi, `0` cảnh báo, `0` rò rỉ đường dẫn, mọi file mới `≤ 280` dòng)**.
3. File `Pressbrake_SMC606_IEC_v1.plcopen.xml` được xuất sạch và khớp 100% mã băm bản đồ thanh ghi `SchemaFingerprintCrc32` với `Pressbrake.Contracts` và `VirtualPlcModbusTwin`.
