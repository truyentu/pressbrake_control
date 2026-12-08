# Work Order `M2-U3` — `Smc606ModbusTransport`, `BlackboxFlightRecorder` & Bộ 12 Ca Kiểm Thử E2E HIL-in-Software

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M2-U3",
  "milestone_id": "M2",
  "branch_name": "p2/m2-u3-transport-and-blackbox",
  "target_repos": ["pressbrake-docs", "repo-hardware", "repo-core"],
  "files_allowed": [
    "docs/plans/phase2/*",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md",
    "repo-hardware/*packages.lock.json",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/Pressbrake.Transport.Smc606Modbus.csproj",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/VirtualPlcStateEngine.cs",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/Smc606ModbusOptions.cs",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/Smc606ModbusMapper.cs",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/Smc606ModbusTransport.cs",
    "repo-core/nuget.config",
    "repo-core/*packages.lock.json",
    "repo-core/src/Pressbrake.Application/BlackboxFlightRecorder.cs",
    "repo-core/src/Pressbrake.Application/FlightRecordingTransport.cs",
    "repo-core/src/Pressbrake.Core/Program.cs",
    "repo-core/tests/Pressbrake.Core.Tests/Pressbrake.Core.Tests.csproj",
    "repo-core/tests/Pressbrake.Core.Tests/Smc606HilCycleAndConfigTests.cs",
    "repo-core/tests/Pressbrake.Core.Tests/Smc606HilFaultAndBlackboxTests.cs"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Điều Kiện Tiên Quyết (`Prerequisites`) & Mục Tiêu
- **Tiên quyết:** `M2-U2` (`VirtualPlcModbusTwin` & `PlcFaultInjector`) đã được kiểm toán `APPROVED` và đóng `DONE`.
- **Nhánh làm việc:** Tạo nhánh `p2/m2-u3-transport-and-blackbox` trên `pressbrake-docs` (từ `p2/m2-u2-virtual-plc-twin`), `repo-hardware` (từ `p2/m2-u2-virtual-plc-twin`), và `repo-core` (từ `p2/m1-u3-core-16slot-recipe`).
- **Mục tiêu:**
  1. Hoàn thiện bộ điều hợp **`Smc606ModbusTransport : ITransport`** trong `repo-hardware` kết nối `Pressbrake.Core` với `SMC606-IEC` qua `ModbusTcpClient` (khóa cứng loopback khi `hardware_authorized == false` với lỗi `SMC606_HARDWARE_NOT_AUTHORIZED`).
  2. Xây dựng **`BlackboxFlightRecorder`** (`RingBuffer` cố định `512` khung không cấp phát rác GC lúc chạy thường) + **`FlightRecordingTransport`** trong `Pressbrake.Application` tự động xả file `blackbox-<utc>-<reason>.jsonl` khi xảy ra `FaultStopped`, dừng khẩn `StopRequested`/`SafetyStoLatched`, hoặc mất kết nối Modbus (không chạm file legacy `CoreApplicationService.cs` 912 dòng!).
  3. Đóng gói `.local-nuget/Pressbrake.Transport.Smc606Modbus.1.3.0.nupkg` (`MIT`, `0` `.pdb`, `0` path leaks) để `Pressbrake.Core.Tests` chạy trọn bộ **12 ca kiểm thử E2E HIL-in-Software** (`Core <-> FlightRecordingTransport <-> Smc606ModbusTransport <-> TCP Socket 127.0.0.1:0 <-> VirtualPlcModbusTwin`) mà giữ `repo-core/src` chỉ phụ thuộc `Pressbrake.Contracts`.

## 2. Yêu Cầu Kỹ Thuật Chính Xác
1. **`Smc606ModbusTransport` (`Smc606ModbusOptions.cs`, `Smc606ModbusMapper.cs`, `Smc606ModbusTransport.cs` — mỗi file `<= 250` dòng):**
   - Khóa cứng `Options.HardwareAuthorized` (mặc định `false`): từ chối mọi `IPEndPoint` không phải `IPAddress.Loopback` / `IPv6Loopback` ngay lập tức với `SMC606_HARDWARE_NOT_AUTHORIZED`!
   - Kiểm chứng đầy đủ `SessionBinding` (`MachineId`, `BootId == "BOOT-" + BootCounter`, `Profile`), bộ nhớ đệm idempotency token (`4096` mục), và `CommandSequence` đơn điệu tăng.
   - Ánh xạ toàn bộ thao tác `ITransport`: `"Heartbeat"`, `"SetPedal"`, `"SetRobotSignals"`, `"StageStepRecipe"` (`Smc606StepRecipeDto` -> `DDS[300..331]` + `DDS[459]`), `"StartCycle"` (hỗ trợ cả chạy Recipe đã nạp lẫn JSON `StartCycle` chuẩn của `CoreApplicationService`), `"JogAxis"` (cấm `"Y1"`/`"Y2"` lẻ -> `SMC606_INDEPENDENT_Y_JOG_FORBIDDEN`), `"RequestStop"`, `"ResetFaults"`, `"HomeAllAxes"`, và `"SyncMachineSettings"` (`Smc606PlcConfigEnvelopeDto` -> `DDS[500..744]` + kiểm `ConfigReadbackActiveCrc32`).
   - `ReadTelemetryAsync`: gọi `ReadAtomicSnapshotAsync` đọc nguyên tử `16-Slot` sang `TelemetryFrame` v1.3 đầy đủ (`SubPhase`, `TriggerMode`, `Pedal`, `SafetyStoLatched`, `Y1Y2SkewMm`, `AutomationHandshake`, `ActiveFaultCodes`).
   - Bật `<IsPackable>true</IsPackable>`, `<Version>1.3.0</Version>`, `<PackageLicenseExpression>MIT</PackageLicenseExpression>` trong `Pressbrake.Transport.Smc606Modbus.csproj` và pack `.local-nuget/Pressbrake.Transport.Smc606Modbus.1.3.0.nupkg` (`0` `.pdb`, `0` leaks).
2. **`BlackboxFlightRecorder.cs` (`<= 220` dòng) & `FlightRecordingTransport.cs` (`<= 150` dòng) trong `Pressbrake.Application`:**
   - `BlackboxFlightRecorder`: Mảng vòng `TelemetryFrame[512]` cấp phát 1 lần duy nhất khi khởi tạo (`Record(TelemetryFrame)` chỉ ghi đè chỉ số vòng dưới `lock`, `0` cấp phát heap!). Khi phát hiện cạnh lên vào `"FaultStopped"`, `SafetyStoLatched == true`, `"StopRequested"` khẩn, hoặc gọi `FlushOnDisconnect(string errorCode)`, tự động xuất các khung theo thứ tự thời gian ra `<outputDirectory>/blackbox-<yyyyMMddTHHmmssfffZ>-<sanitizedReason>.jsonl` (mặc định `debug_output/flight-recorder`, cho phép truyền thư mục sandbox khi test).
   - `FlightRecordingTransport`: Bọc `ITransport` (và chuyển tiếp `IProfileSwitchableTransport`), tự động ghi nhận mọi khung `ReadTelemetryAsync` và xả hộp đen khi gặp lỗi/ngắt kết nối; tích hợp vào `Program.cs` và xuất bản lại `repo-core/artifacts/publish` sạch `0` leaks.
   - Trong `repo-core/nuget.config`, thêm `<package pattern="Pressbrake.Transport.Smc606Modbus" />` vào `local-pressbrake`, và chỉ tham chiếu gói này từ `Pressbrake.Core.Tests.csproj`.

## 3. Bộ 12 Ca Kiểm Thử TDD E2E HIL-in-Software (`Smc606HilCycleAndConfigTests.cs` [6 ca] + `Smc606HilFaultAndBlackboxTests.cs` [6 ca], mỗi file `<= 260` dòng)
1. Chặn IP ngoài `192.168.1.3:502` với `SMC606_HARDWARE_NOT_AUTHORIZED` khi `HardwareAuthorized == false`.
2. Toàn tuyến `StepRecipeBuilder -> StageStepRecipe -> StartCycle` hoàn tất 10 pha `OperatorPedal` qua socket TCP thật.
3. Toàn tuyến `RobotAutoCell` vượt qua đủ 3 cổng bắt tay `H1`, `H2` (+ `BackgaugeRetract`), `H3` đến `Completed`.
4. `CoreApplicationService` `MachineSettingsApplyDrive` / `ApplyCalib` (`16-Slot` `190` DINTs) đồng bộ `CRC32` qua `Modbus TCP` + `HomeAllAxes` mở khóa `VERIFIED_RUNTIME`.
5. Từ chối `StageStepRecipe` có `CRC32` hỏng (`CorruptNextStagedCrc`), giữ máy đứng yên an toàn.
6. Vượt qua đọc rách khung `RemainingTornReads = 2` nhờ kiểm `SeqHead == SeqTail` không lọt dữ liệu bẩn.
7. Bơm lệch dầm `|Y1 - Y2| > CriticalSkewTrip` đang chấn -> ngắt `FaultStopped` + sinh file `blackbox-*-FAULT_STOPPED.jsonl`.
8. Bơm trượt đai `|Motor - Scale| > MaxBeltSlip` -> ngắt `FaultStopped` + sinh file `.jsonl` hộp đen chứa đúng mã lỗi `BELT_SLIP`.
9. Đạp bàn đạp nấc 3 `EmergencyStop` (`SafetyStoLatched`) -> sinh hộp đen; từ chối `ResetFaults` khi chưa nhả bàn đạp, cho phép Reset khi đã gỡ lỗi & `Released`.
10. Chắn tia `AOPD` dưới `Mute` -> ngắt an toàn + ghi hộp đen `.jsonl`; kiểm tra cấm `JogAxis` lẻ `"Y1"`/`"Y2"` (`SMC606_INDEPENDENT_Y_JOG_FORBIDDEN`).
11. Đứt kết nối TCP giữa chừng (`DropNextClientFrame`) -> tự xả `blackbox-*-DISCONNECT*.jsonl` và tự kết nối lại thành công ở lệnh kế tiếp.
12. `SimulateWarmReboot()` tăng `BootCounter` (chặn lệnh mang `BootId` cũ với `SMC606_BOOT_COUNTER_MISMATCH` nhưng giữ nguyên cấu hình `PERSISTENT RETAIN`), đồng thời xác minh `RingBuffer` ghi `650` khung giữ đúng `512` khung mới nhất theo thứ tự.

## 4. Lệnh Kiểm Chứng Nghiệm Thu (`Verification Gate`)
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/gate_phase2.py --unit M2-U3
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
