# Work Order `M1-U1` — Nguồn Sự Thật Duy Nhất Bản Đồ Thanh Ghi `16-Slot` (`smc606_register_map.json`) & Bộ Sinh Mã C# / IEC ST

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M1-U1",
  "milestone_id": "M1",
  "branch_name": "p2/m1-u1-register-codegen",
  "target_repos": ["pressbrake-docs", "repo-contracts", "repo-hardware"],
  "files_allowed": [
    "docs/contracts/smc606_register_map.json",
    "scripts/gen_smc606_registers.py",
    "repo-contracts/src/Pressbrake.Contracts/Transport/Smc606RegisterMap.g.cs",
    "repo-contracts/tests/Pressbrake.Contracts.Tests/Smc606RegisterMapTests.cs",
    "repo-hardware/plc-smc606-iec/gvl/GVL_Smc606RegisterMap.g.st",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Điều Kiện Tiên Quyết (`Prerequisites`) & Mục Tiêu
- **Tiên quyết:** `M0-U1` đã hoàn tất (`main` tại `v0.2.0-machine-settings` trên cả 5 repo). Tạo nhánh mới `p2/m1-u1-register-codegen` từ `main` trên `pressbrake-docs`, `repo-contracts`, và `repo-hardware`.
- **Mục tiêu:** Thiết lập **Single Source of Truth** cho toàn bộ giao thức `Modbus TCP` giữa `Pressbrake.Core` và `SMC606-IEC` theo đúng Mục 3 & Mục 4 của [01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md](../../simulation-handoff/01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md) để **triệt tiêu vĩnh viễn lỗi lệch địa chỉ thanh ghi 0-based/1-based hoặc sai stride 2-word của `DINT`**.

## 2. Yêu Cầu Kỹ Thuật Chính Xác (Không Tự Đoán)

### 2.1 File đặc tả `docs/contracts/smc606_register_map.json`
1. **Quy tắc ánh xạ phần cứng `SMC606-IEC` (`HMI` Library — Playbook Mục 4.9):**
   - Mảng PLC `DDS[k]` (`DINT` 32-bit có dấu, `k = 0..4999`) ánh xạ sang địa chỉ Holding Register Modbus:
     - **0-based Modbus Word Offset (dùng trên khung truyền TCP raw):** `word_offset_0 = 10000 + (k * 2)`! *(Vì `DDS[0]` ứng với HMI 1-based `4x_10001`, tức 0-based offset `10000`, mỗi `DINT` chiếm `2` thanh ghi 16-bit).*
2. **Định nghĩa đủ `16 Khe Trục cố định (`Slot 0..15`)`:**
   - `["Y1", "Y2", "X", "R", "Z1", "Z2", "CROWN", "X2", "R2", "SF1", "SF2", "Y3", "Y4", "AUX1", "AUX2", "AUX3"]`.
3. **Định nghĩa đủ 4 Phân vùng `DDS[]` không chồng lấn (`Zero Overlap`):**
   - **Region A (`SystemHeader`, `DDS[0..63]`):** `MagicHeader` (`0x5042_3630` = `"PB60"`), `MapSchemaVersion` (`1`), `BootCounter`, `CoreHeartbeatSeq`, `PlcAckSeq`, `CyclePhaseCode`, `SubPhaseCode`, `TriggerModeCode`, `PedalStateCode`, `SafetyFlags`, `AutomationHandshakeBits` (`ReadyToLoad=bit0`, `PartSeated=bit1`, `AtPinchPoint=bit2`, `AtBdcWaitGrip=bit3`, `RobotPermitApproach=bit8`, `RobotReadyToBend=bit9`, `RobotHoldingPart=bit10`), `ActiveFaultBitmask`, `Y1Y2SkewNm`, `TelemetryFrameSeqHead`.
   - **Region B (`AxisTelemetry`, `DDS[64..191]`, `16 slots × 8 DINTs`, kèm `TelemetryFrameSeqTail` tại `DDS[192]` để đọc nguyên tử Torn-Read Check!):** Mỗi slot có offset `0..7`: `CmdPosUm`, `ActPosUm`, `MotorEquivUm`, `ActVelUmS`, `ActTorquePermille`, `AxisStateCode`, `AxisErrorCode`, `SlotFlags`.
   - **Region C (`ActiveStepRecipe`, `DDS[300..459]`):** `RecipeSeqId`, `ExpectedCrc32`, `TriggerMode`, `MuteYUm`, `PinchPointYUm`, `PinchPauseEnable`, `BackgaugeRetractXUm`, `PressSpeedUmS`, `DwellMs`, `DecompDistUm`, `DecompSpeedUmS`, `ReturnYUm`, `TorqueLimitPermille`, `SheetThicknessUm`, `DieVOpeningUm`, `TargetPosUm[0..15]` (tại `DDS[316..331]`), và cờ kích hoạt `RecipeCommitCmdSeq` tại cuối vùng.
   - **Region D (`MachineConfigStaging`, `DDS[500..755]`):** `ConfigRevision`, `ExpectedCrc32`, `RehomeRequired`, `PayloadDintCount`, `PayloadDints[0..239]`, `ReadbackActiveRevision`, `ReadbackActiveCrc32`, `ReadbackSyncState`.

### 2.2 Script sinh mã `scripts/gen_smc606_registers.py` (`≤ 280` dòng)
- Hỗ trợ 2 chế độ:
  - Chạy thường: Đọc `smc606_register_map.json`, kiểm tra không trùng tên / không chồng lấn dải `DDS[]`, sinh ra:
    1. `repo-contracts/src/Pressbrake.Contracts/Transport/Smc606RegisterMap.g.cs` (`public static class Smc606RegisterMap` chứa toàn bộ hằng số `DdsIndex`, hàm `DdsToModbusWordOffset0(int ddsIndex) => 10000 + checked(ddsIndex * 2)`, tên 16 slot, cờ bitmask, và `MapCrc32` phiên bản schema);
    2. `repo-hardware/plc-smc606-iec/gvl/GVL_Smc606RegisterMap.g.st` (hằng số `VAR_GLOBAL CONSTANT` kiểu `DINT` / `UDINT` chuẩn CODESYS V3.5 khớp 100% từng con số và cùng mã `MAP_SCHEMA_CRC32`).
  - Chạy với cờ **`--check`**: Không ghi file mà so sánh byte-for-byte nội dung sinh ra với 2 file `.g.cs` / `.g.st` trên đĩa; trả về `exit code != 0` nếu lệch dù chỉ 1 ký tự!

## 3. Các Ca Kiểm Thử TDD Bắt Buộc (`Smc606RegisterMapTests.cs` — Viết Trước Khi Sinh Code)
1. Kiểm tra `CanonicalSlotIds` có đúng `16` phần tử theo thứ tự chuẩn (`0=Y1 .. 6=CROWN .. 15=AUX3`).
2. Kiểm tra công thức `DdsToModbusWordOffset0(0) == 10000`, `DdsToModbusWordOffset0(64) == 10128`, và ném ngoại lệ khi `ddsIndex < 0` hoặc `> 4999` (`fail-closed`).
3. Kiểm tra không có bất kỳ 2 trường hay 2 phân vùng nào chồng lấn chỉ số `DDS[]`, và `TelemetryFrameSeqHead` (`DDS[13]`) bao bọc trước vùng `AxisTelemetry` (`DDS[64..191]`) còn `TelemetryFrameSeqTail` (`DDS[192]`) nằm ngay sau để bảo đảm đọc nguyên tử không rách khung (`torn-frame detection`).
4. Kiểm tra mã `SchemaFingerprintCrc32` giữa file JSON, file `.g.cs` và file `.g.st` khớp nhau 100%.

## 4. Lệnh Kiểm Chứng Nghiệm Thu (`Verification Gate`)
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/gate_phase2.py --unit M1-U1
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
