# Work Order `M2-U2` — `VirtualPlcModbusTwin` (`127.0.0.1` Loopback, 10-Phase FSM, `16-Slot` & `PlcFaultInjector`)

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M2-U2",
  "milestone_id": "M2",
  "branch_name": "p2/m2-u2-virtual-plc-twin",
  "target_repos": ["pressbrake-docs", "repo-hardware"],
  "files_allowed": [
    "docs/plans/phase2/*",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/PlcFaultInjector.cs",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/VirtualPlcStateEngine.cs",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/VirtualPlcModbusTwin.cs",
    "repo-hardware/tests/Pressbrake.Hardware.Tests/VirtualPlcModbusTwinTests.cs"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Điều Kiện Tiên Quyết (`Prerequisites`) & Mục Tiêu
- **Tiên quyết:** `M2-U1` (`ModbusTcpClient` & `DintRegisterCodec`) đã được kiểm toán `APPROVED` và đóng `DONE`.
- **Nhánh làm việc:** Tạo nhánh `p2/m2-u2-virtual-plc-twin` từ `p2/m2-u1-modbus-tcp-client` trên `pressbrake-docs` và `repo-hardware`.
- **Mục tiêu:** Xây dựng bản sao số thời gian thực **`VirtualPlcModbusTwin`** chạy máy chủ `Modbus TCP` trên `127.0.0.1:0` (hoặc cổng loopback cấu hình), giữ mảng `DDS[0..4999]` trong RAM, thực thi chính xác **Máy Trạng Thái Chu Trình 10 Pha** (`OperatorPedal` + `RobotAutoCell` `H1–H3`), kiểm chứng `CRC32` cho cả Recipe và Machine Config, giám sát an toàn chéo `Y1–Y2` / trượt đai / `AOPD` / `Anti-Panic`, và cung cấp **`PlcFaultInjector`** để kiểm thử tiêm lỗi tất định.
- **CẤM (`Scope OUT`):** Không chạm `Pressbrake.Transport.Fake`; tuyệt đối chỉ cho phép bind trên `IPAddress.Loopback` / `IPAddress.IPv6Loopback` (từ chối `IPAddress.Any` hay IP mạng ngoài với `SMC606_HARDWARE_NOT_AUTHORIZED`).

## 2. Yêu Cầu Kỹ Thuật Chính Xác (Tách 3 Lớp Mô-đun `<= 260` Dòng/File)
1. **`PlcFaultInjector.cs` (`<= 140` dòng):**
   - Bộ điều khiển tiêm lỗi & tín hiệu ngoại vi an toàn luồng (`lock`):
     - Tiêm độ lệch dầm `InjectedSkewNm` (`|Y1 - Y2|`), tiêm độ trượt đai `InjectedBeltSlipUm` (`|MotorEquivUm - ActPosUm|`), kích `PedalEmergencyStop` (bàn đạp nấc 3 `Anti-Panic` + chốt `SafetyStoLatched`), kích `EStopActive`, kích `AopdBeamBlocked`.
     - Lỗi truyền thông & dữ liệu: `DropNextClientFrame` (đóng cưỡng bức socket để thử kết nối lại), `CorruptNextStagedCrc` (làm sai CRC vùng đệm trước khi commit), `RemainingTornReads` (cố tình trả `SeqHead != SeqTail` trong $N$ lần đọc đầu để kiểm chứng retry).
     - Giả lập tín hiệu Robot `H1–H3` (`PartSeated`, `RobotPermitApproach`, `RobotReadyToBend`, `RobotHoldingPart`) và `SimulateWarmReboot()` (tăng `BootCounter`, giữ nguyên cấu hình `PERSISTENT RETAIN` đã commit!).
2. **`VirtualPlcStateEngine.cs` (`<= 260` dòng):**
   - Quản lý mảng `DDS[0..4999]` khởi tạo sẵn `MagicHeader = 0x50423630`, `MapSchemaVersion = 1`, `SchemaFingerprintCrc32 = Smc606RegisterMap.SchemaFingerprintCrc32`, `BootCounter = 1`, cấu hình mặc định `7 trục` đã Homed ở trạng thái `Idle` (`StoppedEvidence = true`).
   - Hỗ trợ bước quét tất định `StepTick(int dtMs = 2)` (cho phép test điều khiển từng mili-giây không phụ thuộc `Thread.Sleep`!):
     - Xử lý lệnh tại `DDS[15..21]` (`HostCmd.*` khi `HostCmdSeq` đổi) cũng như `RecipeCommitCmdSeq` (`DDS[459]`) và `ConfigCommitCmdSeq` (`DDS[744]`):
       - Kiểm tra `StoppedEvidence` và `DintRegisterCodec.ComputeDintCrc32` trên `31` thanh ghi Recipe (`DDS[300] + DDS[302..331]`) hoặc `PayloadDints` của Config (`DDS[504..504+count-1]`); nếu sai `CRC32` hoặc đang chạy thì từ chối `fail-closed` (`HostCmdResult.RecipeCrcMismatch` / `ConfigCrcMismatch` / `AxisMoving`).
     - Thực thi đủ **Máy Trạng Thái 10 Pha** khớp Mục 5 [01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md](../../simulation-handoff/01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md):
       `Idle -> Preparing -> Positioning -> Bending(WaitLoadAndTrigger [H1] -> FastApproach -> MuteTransition -> PinchPointClamp [H2 + BackgaugeRetractXUm] -> BendingPress -> Dwell -> WaitUnloadHold [H3] -> Decompression) -> Returning(FastReturn) -> Completed -> Idle`.
     - Nhả bàn đạp (`Pedal != DownBend`) hoặc mất `RobotPermitApproach` khi đang chạy -> chuyển `StopRequested -> Stopped` (`MC_Halt`), đạp lại tiếp tục chạy.
     - Vi phạm an toàn (`EStop`, `PedalEmergencyStop`, `AopdBeamBlocked` dưới `Mute`, `|Skew| > CriticalSkewTrip`, `|BeltSlip| > MaxBeltSlip`) -> chốt ngay `FaultStopped` (`StoppedEvidence = true`, bật bit `ActiveFaultBitmask` tương ứng); lệnh `ResetFaults` chỉ xóa lỗi khi nguồn lỗi đã hết và bàn đạp ở `Released`!
     - Mọi lần cập nhật vùng `AxisTelemetry (DDS[64..191])` đều tăng đồng bộ `TelemetryFrameSeqHead (DDS[13])` và `TelemetryFrameSeqTail (DDS[192])`.
3. **`VirtualPlcModbusTwin.cs` (`<= 220` dòng):**
   - Máy chủ `TcpListener` chỉ lắng nghe trên `IPAddress.Loopback` (`127.0.0.1`, mặc định port `0`), xử lý các khung `Modbus TCP` `FC03` & `FC16` (`<= 120` words, địa chỉ 0-based `10000..19999` ánh xạ vào `DDS[0..4999]`, trả ngoại lệ Modbus `0x02 Illegal Data Address` nếu đọc/ghi ngoài vùng `DDS` hoặc lẻ word!). Hỗ trợ tùy chọn timer nền `autoTickIntervalMs` và giải phóng sạch qua `IAsyncDisposable`.

## 3. Kiểm Thử TDD Bắt Buộc (`VirtualPlcModbusTwinTests.cs` — Viết Trước Khi Code)
1. Kết nối `ModbusTcpClient` thật qua socket `127.0.0.1:0` tới `VirtualPlcModbusTwin`: nạp `StepRecipe` hợp lệ (`CRC32` khớp) và chạy trọn vẹn chu trình 10 pha ở chế độ `OperatorPedal` (kiểm chứng `BackgaugeRetractXUm` tại `PinchPointClamp`, nhả bàn đạp dừng `Stopped` rồi đạp tiếp về `Completed -> Idle`).
2. Kiểm chứng trọn vẹn chế độ `RobotAutoCell` qua đủ 3 cổng bắt tay `H1` (`ReadyToLoad` chờ `PartSeated + Permit`), `H2` (`AtPinchPoint` chờ `RobotReadyToBend`), và `H3` (`AtBdcWaitGrip` giữ đáy tới khi `RobotHoldingPart = true` mới xả nén `Decompression` và mở dầm).
3. Kiểm chứng `PlcFaultInjector`: từ chối Recipe/Config sai `CRC32`, ngắt khẩn `FaultStopped` khi bơm lệch `Y1/Y2` vượt ngưỡng, trượt đai vượt ngưỡng, đạp nấc 3 `EmergencyStop` (`SafetyStoLatched`), ngắt socket tự kết nối lại, `SimulateWarmReboot()` bảo toàn cấu hình Retain, và từ chối `ResetFaults` khi nguồn lỗi chưa gỡ hoặc bàn đạp chưa `Released`.

## 4. Lệnh Kiểm Chứng Nghiệm Thu (`Verification Gate`)
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/gate_phase2.py --unit M2-U2
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
