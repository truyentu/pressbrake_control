# Work Order `M3-U1` — Firmware PLC `SMC606-IEC` (Đợt 1): `GVL` Retain 32-bit, `FB_AxisSlotWrapper` & `POU_01_SafetyGuard`

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M3-U1",
  "milestone_id": "M3",
  "branch_name": "p2/m3-u1-plc-safety-and-wrapper",
  "target_repos": ["pressbrake-docs", "repo-hardware"],
  "files_allowed": [
    "docs/plans/phase2/*",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md",
    "repo-hardware/plc-smc606-iec/dut/DUT_PressbrakeTypes.st",
    "repo-hardware/plc-smc606-iec/gvl/GVL_PersistentConfig.st",
    "repo-hardware/plc-smc606-iec/gvl/GVL_PressbrakeRuntime.st",
    "repo-hardware/plc-smc606-iec/pou/FC_ComputeDintCrc32.st",
    "repo-hardware/plc-smc606-iec/pou/FB_AxisSlotWrapper.st",
    "repo-hardware/plc-smc606-iec/pou/POU_01_SafetyGuard.st",
    "repo-hardware/tests/Pressbrake.Hardware.Tests/PlcFirmwareM3U1Tests.cs"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Điều Kiện Tiên Quyết (`Prerequisites`) & Mục Tiêu
- **Tiên quyết:** Milestone `M2` (`M2-U1..M2-U3`) đã hoàn tất và đóng `DONE`.
- **Nhánh làm việc:** Tạo nhánh `p2/m3-u1-plc-safety-and-wrapper` từ nhánh `p2/m2-u3-transport-and-blackbox` trên `pressbrake-docs` và `repo-hardware`.
- **Mục tiêu:** Khởi tạo nền móng Firmware `IEC 61131-3 Structured Text (ST)` chuẩn công nghiệp cho **Leadshine `SMC606-IEC` (CODESYS V3.5 SoftMotion)** tuân thủ tuyệt đối 15 quy tắc trong [smc606-iec-capability-playbook.md](../../hardware/smc606-iec-capability-playbook.md) và Kiến trúc `16-Slot` tại [01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md](../../simulation-handoff/01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md).

## 2. Yêu Cầu Kỹ Thuật Chính Xác (Mỗi File `.st` `<= 250` Dòng, Không Dùng G-Code)
1. **`dut/DUT_PressbrakeTypes.st` (`<= 160` dòng):**
   - Định nghĩa các `STRUCT` chuẩn IEC 61131-3 (`TYPE ... END_TYPE`): `ST_SlotConfig`, `ST_SlotRuntime`, `ST_StepRecipeRuntime`, `ST_SafetyInterlockState` dùng đơn vị nguyên `DINT`/`UDINT` (`um`, `nm`, `um/s`, `ms`, `permille`) và `LREAL` cho nội bộ SoftMotion.
2. **`gvl/GVL_PersistentConfig.st` (`<= 140` dòng) & `pou/FC_ComputeDintCrc32.st` (`<= 90` dòng):**
   - **Quy tắc Playbook #7 BẮT BUỘC:** Khối `VAR_GLOBAL PERSISTENT RETAIN` **TUYỆT ĐỐI CHỈ DÙNG `DINT` và `UDINT`** (nghiêm cấm `BOOL`, `BYTE`, `SINT`, `USINT`, `INT`, `UINT`, `WORD` để tránh hỏng vùng nhớ 64 KB Retain của `SMC606-IEC` khi mất điện!).
   - Lưu `diRetainMagic`, `diActiveConfigRevision`, `udiActiveConfigCrc32`, `diPayloadCount`, `adiConfigPayload : ARRAY[0..239] OF DINT`, `diRehomeRequiredFlag`, `diPersistedBootCounter`.
   - `FC_ComputeDintCrc32`: Hàm ST tính `CRC32` IEEE 802.3 (`16#EDB88320`, little-endian 4 byte/DINT) khớp 100% với `DintRegisterCodec.ComputeDintCrc32` trên PC.
3. **`gvl/GVL_PressbrakeRuntime.st` (`<= 180` dòng):**
   - Khai báo `apAxisRef : ARRAY[0..15] OF POINTER TO AXIS_REF_SM3`, `astSlotCfg : ARRAY[0..15] OF ST_SlotConfig`, `astSlotRt : ARRAY[0..15] OF ST_SlotRuntime`, `stRecipe : ST_StepRecipeRuntime`, `stSafety : ST_SafetyInterlockState`, cùng các biến cầu nối nguyên tử giữa `MainTask (2ms)`, `CommTask (10ms)`, và `StorageTask (250ms)`.
4. **`pou/FB_AxisSlotWrapper.st` (`<= 240` dòng):**
   - Bọc `pAxis : POINTER TO AXIS_REF_SM3` (kiểm tra `pAxis <> 0` trước khi dereference `pAxis^`), hỗ trợ cả trục xung `DB25 (AxisNum 0..5)` lẫn trục mở rộng `CANopen / EtherCAT (Slot 6..15)`.
   - **Quy tắc Playbook #2 + Chống Trôi Dầm Đứng (`Anti-Drop Brake`):** Thực hiện bật 2 bước tách biệt (`Axis_SetServOn(AxisNum := siDb25Axis, Enable := ...)` + `MC_Power(Axis := pAxis^, Enable := ..., bRegulatorOn := ..., bDriveStart := ...)`) kết hợp trễ mở/đóng phanh `tonBrakeRelease` / `tonBrakeEngage`, cùng nhánh xóa lỗi `MC_Reset` + `LT_ResetVirtualAxis` + `Axis_ClearWarning`.
   - **Quy tắc Playbook #5 (Chống Lỗi Khóa Trục `184`):** Lời gọi `fbStop(Axis := pAxis^, Execute := bStopExec, Deceleration := lrStopDec, Jerk := lrStopJerk);` **BẮT BUỘC nằm ở cấp ngoài cùng của thân FB (ngoài mọi khối `IF / CASE`)** để mỗi chu kỳ 2ms luôn được quét, và ngay khi `(NOT bStopReq) AND fbStop.Done` thì hạ `bStopExec := FALSE` nhả khóa trục an toàn!
5. **`pou/POU_01_SafetyGuard.st` (`<= 250` dòng):**
   - Chạy đầu tiên ở mỗi chu kỳ `MainTask (2ms, Prio 0)`:
     - Chu kỳ đầu tiên (`NOT bBootChecked`): tăng `diPersistedBootCounter`, kiểm chứng `FC_ComputeDintCrc32` của `GVL_PersistentConfig` (nếu lệch CRC hoặc chưa khởi tạo -> hạ cờ `Homed`, bật `CFGSYNC_DEFAULT_BOOT` / `FAULT_BIT_CONFIG_CRC_FAULT` an toàn).
     - **Quy tắc Playbook #6 (Đảo cực tính Active-Low `IN[0..23]`):** Giải mã rõ ràng các chân `IN[]` mức thấp tích cực (`E-Stop` NC, `STO Feedback` NC, `AOPD OSSD` NC, `GuardDoor` NC, và bàn đạp 3 nấc `ReadyMid` / `DownBend` / `AntiPanic EmergencyStop`).
     - **Quy tắc Playbook #4 (Khóa Chéo Đa Trục):** Quét toàn bộ `Axis_Alrm[0..5]`, `Axis_ElP[0..5]`, `Axis_ElN[0..5]`, độ lệch Gantry `ABS(Y1_nm - Y2_nm - TargetTilt_nm) > CriticalSkewTrip_nm`, độ trượt đai `ABS(MotorEquiv_um - Scale_um) > MaxBeltSlip_um` (khi bật thước quang), và `Heartbeat Watchdog` khi đang chuyển động.
     - Khi bất kỳ điều kiện mất an toàn nào xảy ra: chốt `PHASE_FAULT_STOPPED`, ghi đúng hằng số `GVL_Smc606RegisterMap.FAULT_BIT_*` & `SAFE_BIT_*`, phát cờ cắt đồng thời `bForceGearOutAll := TRUE` + `bForceStopAll := TRUE` cho toàn bộ 16 khe trục! Chỉ cho phép `ResetFaults` khi mọi nguồn lỗi đã gỡ và bàn đạp ở `PEDAL_RELEASED`.

## 3. Kiểm Thử TDD Tự Động (`PlcFirmwareM3U1Tests.cs` — Viết Trước Khi Code)
1. Phân tích cú pháp các file `.st` của `M3-U1`: xác nhận cân bằng 100% các cặp từ khóa khối (`IF/END_IF`, `FOR/END_FOR`, `CASE/END_CASE`, `VAR*/END_VAR`, `TYPE/END_TYPE`, `FUNCTION_BLOCK/END_FUNCTION_BLOCK`, `PROGRAM/END_PROGRAM`).
2. Xác nhận `GVL_PersistentConfig.st` chứa `VAR_GLOBAL PERSISTENT RETAIN` với `0` kiểu dữ liệu 8/16-bit bị cấm, và mọi hằng số `GVL_Smc606RegisterMap.<NAME>` được tham chiếu trong `M3-U1` đều tồn tại thật trong `GVL_Smc606RegisterMap.g.st`!
3. Phân tích cấu trúc `FB_AxisSlotWrapper.st` chứng minh lời gọi `fbStop(` nằm ở **độ sâu lồng điều kiện bằng `0`** (ngoài mọi `IF`/`CASE`), có hạ `Execute := FALSE` sau `Done`, và có đủ 2 bước `Axis_SetServOn` + `MC_Power`.
4. Kiểm chứng vector kết quả thuật toán trong `FC_ComputeDintCrc32.st` khớp logic với `DintRegisterCodec.ComputeDintCrc32`, và `POU_01_SafetyGuard.st` kiểm đủ `IN[]`, `Axis_Alrm`, `Axis_ElP`, `Axis_ElN`, Skew, BeltSlip, Watchdog.

## 4. Lệnh Kiểm Chứng Nghiệm Thu (`Verification Gate`)
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/gate_phase2.py --unit M3-U1
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
