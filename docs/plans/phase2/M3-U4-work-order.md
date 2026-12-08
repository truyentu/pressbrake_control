# Work Order `M3-U4` — Công Cụ Đóng Gói `PLCopen XML` (`SMC IEC Studio`) & Hướng Dẫn Mô Phỏng Offline / Trace

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M3-U4",
  "milestone_id": "M3",
  "branch_name": "p2/m3-u4-plcopen-xml-export",
  "target_repos": ["pressbrake-docs", "repo-hardware"],
  "files_allowed": [
    "docs/plans/phase2/*",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md",
    "scripts/export_plcopen_xml.py",
    "docs/hardware/smc606-iec-studio-simulation-guide.md",
    "repo-hardware/plc-smc606-iec/dist/Pressbrake_SMC606_IEC_v1.plcopen.xml",
    "repo-hardware/tests/Pressbrake.Hardware.Tests/PlcOpenXmlExportTests.cs"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Điều Kiện Tiên Quyết (`Prerequisites`) & Mục Tiêu
- **Tiên quyết:** `M3-U3` đã được kiểm toán `APPROVED` và đóng `DONE` (trọn bộ `13` file `.st` trong `repo-hardware/plc-smc606-iec/{dut,gvl,pou,task}` đã hoàn thiện và vượt qua toàn bộ kiểm định an toàn).
- **Nhánh làm việc:** Tạo nhánh `p2/m3-u4-plcopen-xml-export` từ `p2/m3-u3-plc-cycle-cam-tasks` trên `pressbrake-docs` và `repo-hardware`.
- **Mục tiêu:**
  1. Xây dựng script tất định `scripts/export_plcopen_xml.py` (`<= 260` dòng) đóng gói toàn bộ `13` file `.st` thành 1 gói chuẩn **`repo-hardware/plc-smc606-iec/dist/Pressbrake_SMC606_IEC_v1.plcopen.xml`** tương thích trực tiếp với trình `Project -> PLCopenXML -> Import...` của **Leadshine SMC IEC Studio (CODESYS V3.5)**.
  2. Biên soạn tài liệu hướng dẫn kỹ thuật chi tiết tại `docs/hardware/smc606-iec-studio-simulation-guide.md` cho quy trình nạp XML, cấu hình Device `3.5.9.50` / `3.5.5.20`, chạy **CODESYS SoftMotion Offline Simulation** (`hardware_authorized = false`, loopback `127.0.0.1`), và thiết lập **Trace Oscilloscope** (`2 ms`) đo đồng bộ `Y1–Y2`, `Mute Transition`, `PinchPoint`, `Decompression`, và `SF1/SF2 Cam`.
- **Quy tắc Tra cứu Bắt buộc:** Đọc trực tiếp ít nhất 2 file `.xml` thực tế do SMC IEC Studio xuất ra trong `smc606 docs/SMC600_IEC_Exported/` để bám sát 100% namespace `http://www.plcopen.org/xml/tc6_0200`, cấu trúc tách `<interface>` (khai báo biến / `<addData><data name="http://www.3s-software.com/plcopenxml/interfaceasplaintext">`) với `<body><ST><xhtml xmlns="http://www.w3.org/1999/xhtml">`, cấu trúc `<globalVars>` (`constant="true"` / `persistent="true" retain="true"`), `<dataTypes>`, và `<taskConfiguration>`!

## 2. Yêu Cầu Kỹ Thuật Chính Xác
1. **Công Cụ Xuất `scripts/export_plcopen_xml.py` (`<= 260` dòng, `avg <= 115`, `max <= 180`):**
   - Đọc tất định toàn bộ các file `.st` trong `repo-hardware/plc-smc606-iec/{dut,gvl,pou,task}` (sắp xếp cố định, không ghi timestamp động gây lệch hash khi chạy lại; dùng hằng mốc phiên bản cố định để `--check` tái lập từng byte!).
   - Kiểm tra chéo mã băm `MAP_SCHEMA_CRC32` trong `GVL_Smc606RegisterMap.g.st` khớp 100% với `docs/contracts/smc606_register_map.json` (`0xE7FE7A80`); báo lỗi `exit != 0` nếu lệch hoặc thiếu bất kỳ POU/GVL/DUT/Task nào.
   - Tách sạch phần khai báo (`TYPE..END_TYPE`, `VAR_GLOBAL..END_VAR`, `PROGRAM/FUNCTION_BLOCK/FUNCTION` header + `VAR*..END_VAR`) với phần thân lệnh ST thực thi để CODESYS V3.5 import không bị nhân đôi khai báo trong phần thân `<body><ST>`.
   - Đóng gói đầy đủ cấu hình 3 Task chuẩn (`MainTask`: `t#2ms`, `priority="0"` gọi `PRG_MainTask_2ms`; `CommTask`: `t#10ms`, `priority="10"` gọi `PRG_CommTask_10ms`; `StorageTask`: `t#250ms`, `priority="20"` gọi `PRG_StorageTask_250ms`).
   - Hỗ trợ cờ **`--check`**: Tạo XML trong RAM và so sánh byte-for-byte với `repo-hardware/plc-smc606-iec/dist/Pressbrake_SMC606_IEC_v1.plcopen.xml`; trả `exit code 0` khi khớp 100%, `!= 0` khi lệch.
2. **Tài Liệu `docs/hardware/smc606-iec-studio-simulation-guide.md`:**
   - Ranh giới an toàn rõ ràng: giữ `hardware_authorized = false` (chỉ chạy `Simulation Mode` trên PC `127.0.0.1`, tuyệt đối chưa kết nối IP tủ điện `192.168.1.3` trước mốc `M5-U2`).
   - Hướng dẫn từng bước: (1) Khởi tạo `SMC standard project` + chọn bộ phiên bản thư viện nhất quán tránh lỗi `C0180`/`C0136` (Playbook Rule #3) + giữ `M_Trg` & `Axis_0..Axis_5` trong SoftMotion Pool; (2) Import `Pressbrake_SMC606_IEC_v1.plcopen.xml` và ánh xạ `apAxisRef[0..5] := ADR(Axis_0)..ADR(Axis_5)`; (3) Bật `Online -> Simulation`, Login & Start, kết nối thử với `Pressbrake.Core` qua loopback `127.0.0.1`; (4) Cấu hình **CODESYS Trace (`MainTask 2ms`)** gồm danh sách biến bắt buộc (`astSlotRt[0..1].diCmdPosUm/diActPosUm`, `stSafety.diY1Y2SkewNm`, `diCyclePhaseCode`, `diSubPhaseCode`, `udiHandshakeOutBits`, `stSafety.bForceStopAll`) và tiêu chí đọc đồ thị nghiệm thu.

## 3. Kiểm Thử TDD Tự Động (`PlcOpenXmlExportTests.cs` — Viết Trước Khi Code)
1. Parse `Pressbrake_SMC606_IEC_v1.plcopen.xml` bằng `XDocument`: xác nhận XML hợp lệ chuẩn TC6 `http://www.plcopen.org/xml/tc6_0200`, đủ `5` `STRUCT` (`ST_SlotConfig`, `ST_SlotRuntime`, `ST_StepRecipeRuntime`, `ST_SafetyInterlockState`, `DUT_CAMTABLE`), đủ `3` `GVL` (giữ đúng thuộc tính `constant` và `persistent`/`retain` 32-bit), đủ `11` đơn vị code (`FC_ComputeDintCrc32`, `FB_AxisSlotWrapper`, `POU_01..POU_06`, `PRG_MainTask_2ms`, `PRG_CommTask_10ms`, `PRG_StorageTask_250ms`), và đủ `3` Task (`2ms/0`, `10ms/10`, `250ms/20`).
2. Xác nhận phần `<body><ST><xhtml>` của mọi POU/Program chỉ chứa thân lệnh thực thi (không lọt từ khóa `END_PROGRAM` / `END_FUNCTION_BLOCK` hay khai báo `VAR_INPUT` trùng lặp gây lỗi import CODESYS) và bảo toàn nguyên vẹn nội dung lệnh gốc (`PD606_IO_Cmd`, `LimtAxisSpeedJump`, `NOT Axis_Org`, `fbStop` ngoài nhánh điều kiện).
3. Kiểm chứng **Exit Criterion #3 của Chiến dịch `M0–M3`**: Mã `SchemaFingerprintCrc32` (`0xE7FE7A80`) khớp tuyệt đối trên cả 4 nơi: `Smc606RegisterMap.SchemaFingerprintCrc32` (`Pressbrake.Contracts`), `VirtualPlcModbusTwin` (`DDS[14]` đọc thực tế), `GVL_Smc606RegisterMap.g.st`, và `Pressbrake_SMC606_IEC_v1.plcopen.xml`!

## 4. Lệnh Kiểm Chứng Nghiệm Thu (`Verification Gate`)
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/export_plcopen_xml.py --check
& $py -B scripts/gate_phase2.py --unit M3-U4
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
