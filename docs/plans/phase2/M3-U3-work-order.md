# Work Order `M3-U3` — Firmware PLC `SMC606-IEC` (Đợt 3): `POU_04..06` (`Cam`, `10-Phase Ram & Cell`, `PD606_IO_Cmd`) & 3 Tasks (`2ms / 10ms / 250ms`)

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M3-U3",
  "milestone_id": "M3",
  "branch_name": "p2/m3-u3-plc-cycle-cam-tasks",
  "target_repos": ["pressbrake-docs", "repo-hardware"],
  "files_allowed": [
    "docs/plans/phase2/*",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md",
    "repo-hardware/plc-smc606-iec/dut/DUT_PressbrakeTypes.st",
    "repo-hardware/plc-smc606-iec/gvl/GVL_PressbrakeRuntime.st",
    "repo-hardware/plc-smc606-iec/pou/POU_04_SheetFollowerCam.st",
    "repo-hardware/plc-smc606-iec/pou/POU_05_RamCycleAndCell.st",
    "repo-hardware/plc-smc606-iec/pou/POU_06_HardwareCommit.st",
    "repo-hardware/plc-smc606-iec/task/PRG_MainTask_2ms.st",
    "repo-hardware/plc-smc606-iec/task/PRG_CommTask_10ms.st",
    "repo-hardware/plc-smc606-iec/task/PRG_StorageTask_250ms.st",
    "repo-hardware/tests/Pressbrake.Hardware.Tests/PlcFirmwareM3U3Tests.cs"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Điều Kiện Tiên Quyết (`Prerequisites`) & Mục Tiêu
- **Tiên quyết:** `M3-U2` đã được kiểm toán `APPROVED` và đóng `DONE`.
- **Nhánh làm việc:** Tạo nhánh `p2/m3-u3-plc-cycle-cam-tasks` từ `p2/m3-u2-plc-scale-and-backgauge` trên `pressbrake-docs` và `repo-hardware`.
- **Mục tiêu:** Hoàn thiện trọn bộ 6 tầng điều khiển `MainTask (2ms)` (`POU_04_SheetFollowerCam`, `POU_05_RamCycleAndCell`, `POU_06_HardwareCommit`) cùng 3 chương trình tác vụ đa nhiệm (`PRG_MainTask_2ms`, `PRG_CommTask_10ms`, `PRG_StorageTask_250ms`) trên `Leadshine SMC606-IEC`.
- **Quy tắc Tra cứu Bắt buộc:** Đối chiếu trực tiếp chữ ký chân FB trong `smc606 docs/SMC600_IEC_Exported/` (`CAMOrder`, `LT_MoveAbsChangePosVel`, `MC_GearIn`/`MC_GearOut`, `MC_MoveSuperImposed`, `PD606_IO_Cmd`, `Task_EtherNet_ModbusTCPIP`, `RS485`, `FileManage`) trước khi viết `.st`; dùng `TO_DINT` cho mọi `SMC_ERROR`, dùng `LINT` chống tràn `DINT` khi nhân chia `nm`/`um`, và xử lý mọi cờ `.Error` `fail-closed`!

## 2. Yêu Cầu Kỹ Thuật Chính Xác (Mỗi File `.st` `<= 260` Dòng, Không Dùng G-Code)
1. **`pou/POU_04_SheetFollowerCam.st` (`<= 240` dòng):**
   - Nạp động bảng Cam điện tử (`DUT_CAMTABLE` + `MC_CAM_REF`, đúng cấu trúc mẫu `CAMOrder` của Leadshine) theo chiều dày tôn `diSheetThicknessUm` & cối `diDieVOpeningUm`, gọi `MC_CamTableSelect` + `MC_CamIn` để `SF1 (Slot 9)` bám `Y1 (Slot 0)` và `SF2 (Slot 10)` bám `Y2 (Slot 1)` khi `bEnabled = TRUE` và bật `RECIPE_OPT_SHEET_FOLLOWER_ENABLE`.
   - Gọi `MC_CamOut` ở ngoài nhánh điều kiện hẹp để tách đồng bộ sạch (`Execute := FALSE` sau `Done`) ngay khi kết thúc pha ép hoặc khi `stSafety.bForceGearOutAll / bForceStopAll = TRUE`; bắt đủ `.Error` qua `TO_DINT`.
2. **`pou/POU_05_RamCycleAndCell.st` (`<= 260` dòng):**
   - Thực thi trọn vẹn **Máy Trạng Thái Chu Trình 10 Pha** hợp nhất cả `TRIGGER_OPERATOR_PEDAL` và `TRIGGER_ROBOT_AUTO_CELL`:
     - Khóa đồng bộ Gantry `MC_GearIn` (`Y2` bám `Y1` tỉ số `1:1`, cộng bù nghiêng `diTargetTiltNm` nếu có; `MC_GearOut` luôn được quét ngoài nhánh điều kiện để tách ngay khi `bForceGearOutAll = TRUE`).
     - Chuyển tiếp tốc độ trực tuyến mượt qua `Mute Point` bằng `LT_MoveAbsChangePosVel` (`SingleAxisLib`), khóa cứng tốc độ làm việc `<= 10000 um/s` (`10 mm/s` `ISO 12622`) khi không bật `AOPD`.
     - Đủ 3 cổng bắt tay tự động hóa: `H1` (`SUBPHASE_WAIT_LOAD_AND_TRIGGER` bật `HS_BIT_READY_TO_LOAD`, chờ bàn đạp `PEDAL_DOWN_BEND` hoặc `HS_BIT_PART_SEATED + HS_BIT_ROBOT_PERMIT_APPROACH`), `H2` (`SUBPHASE_PINCH_POINT_CLAMP` bật `HS_BIT_AT_PINCH_POINT`, kích `bPinchRetractReq` bên `POU_03`, hỗ trợ `bPinchPauseEnable` & `HS_BIT_ROBOT_READY_TO_BEND`), và `H3` (`SUBPHASE_WAIT_UNLOAD_HOLD` bật `HS_BIT_AT_BDC_WAIT_GRIP`, chờ `HS_BIT_ROBOT_HOLDING_PART` khi chạy Robot).
     - Trong `SUBPHASE_BENDING_PRESS` / `SUBPHASE_DWELL`: gọi `MC_MoveSuperImposed` bù sai lệch thước quang cuối hành trình (giới hạn tốc độ bù `<= 2000 um/s` = `2 mm/s`, vùng chết `±diInPosWindowUm` chống rung đai!), giám sát tích phân nhiệt `$I^2t$` tại `Dwell` (`FAULT_BIT_THERMAL_I2T_FAULT` nếu vượt ngưỡng), hỗ trợ nhánh `SUBPHASE_ANGLE_CHECK_REHIT`, xả nén êm `SUBPHASE_DECOMPRESSION` (`diDecompDistUm` @ `diDecompSpeedUmS`), và rút nhanh `SUBPHASE_FAST_RETURN` về `diReturnYUm` -> `PHASE_COMPLETED -> PHASE_IDLE`.
     - Nhả bàn đạp hoặc mất `Permit` khi đang hạ dầm -> gọi `MC_Halt` chuyển `PHASE_STOP_REQUESTED -> PHASE_STOPPED`, đạp lại tiếp tục chu trình.
3. **`pou/POU_06_HardwareCommit.st` (`<= 220` dòng):**
   - Khởi tạo một lần cho `Axis_0..5` (`Axis_SetPulseMode`, `Axis_SetSpecialIOState`, `Axis_SetHardLimit[i] := 1`, `Axis_Ratio_Nume[i]` / `Axis_Ratio_Denom[i]`).
   - Thực thi mảng `afbSlots : ARRAY[0..15] OF FB_AxisSlotWrapper` cho cả 16 khe trục.
   - **Quy tắc Playbook #1 & #15 BẮT BUỘC:** Cuối cùng gọi `PD606_IO_Cmd(Axis0 := Axis_0, Axis1 := Axis_1, Axis2 := Axis_2, Axis3 := Axis_3, Axis4 := Axis_4, Axis5 := Axis_5, ..., LimtAxisSpeedJump := ...)` với đúng chính tả **`LimtAxisSpeedJump`**!
4. **Ba Chương Trình Task (`task/PRG_MainTask_2ms.st`, `PRG_CommTask_10ms.st`, `PRG_StorageTask_250ms.st` — mỗi file `<= 250` dòng):**
   - `PRG_MainTask_2ms.st` (`2ms, Prio 0`): Tăng `diPlcMonoMs`, giải mã lệnh `HostCmd` từ cầu nối, gọi đúng thứ tự `POU_01_SafetyGuard -> POU_02_ScaleAndLatch -> POU_03_BackgaugeAux -> POU_04_SheetFollowerCam -> POU_05_RamCycleAndCell -> POU_06_HardwareCommit` (tuyệt đối `0` lệnh Flash/File I/O trong `MainTask`!).
   - `PRG_CommTask_10ms.st` (`10ms, Prio 10`): Gọi `Task_EtherNet_ModbusTCPIP` của `SMC_Communication`, cập nhật nguyên tử `DDS[0..192]` với cặp chống rách khung `DDS[13] == DDS[192]` (`TelemetryFrameSeqHead/Tail`), kiểm chứng `FC_ComputeDintCrc32` khi commit Recipe (`DDS[300..331]`, `31` DINTs) và Config Staging (`DDS[500..755]`) chỉ khi `bStoppedEvidence = TRUE`, và quản lý truyền thông `RS485` đọc/ghi giới hạn moment `Y1, Y2`.
   - `PRG_StorageTask_250ms.st` (`250ms, Prio 20`): Đáp ứng yêu cầu lưu `bStorageSaveRequest`, tính lại `udiActiveConfigCrc32 := FC_ComputeDintCrc32(...)` cho vùng `GVL_PersistentConfig` và thực thi lưu file cấu hình không chặn `MainTask` (Playbook Rule #10).

## 3. Kiểm Thử TDD Tự Động (`PlcFirmwareM3U3Tests.cs` — Viết Trước Khi Code)
1. Kiểm tra cân bằng 100% từ khóa khối IEC 61131-3 ST, giới hạn dòng, `0` lỗi gọi hàm `VOID`/`WORD_TO_DINT`, `0` G-code, và 100% hằng số `GVL_Smc606RegisterMap.*` hợp lệ trên toàn bộ 12 file `.st` hiện có.
2. Kiểm tra `PRG_MainTask_2ms.st` gọi tuần tự đúng `POU_01 .. POU_06` và `POU_06_HardwareCommit.st` gọi `PD606_IO_Cmd` với chính tả `LimtAxisSpeedJump` ở cuối chu kỳ.
3. Kiểm tra `POU_04` (`DUT_CAMTABLE`, `MC_CamTableSelect`, `MC_CamIn`, `MC_CamOut`), `POU_05` (`MC_GearIn`, `MC_GearOut` ngoài nhánh hẹp, `LT_MoveAbsChangePosVel`, `MC_MoveSuperImposed`, đủ 10 pha & `H1–H3`, `$I^2t$` guard), `PRG_CommTask_10ms` (`Task_EtherNet_ModbusTCPIP`, `FC_ComputeDintCrc32`, `DDS_TELEMETRY_FRAME_SEQ_HEAD/TAIL`, `RS485`), và xác minh các lời gọi `FileManage` cách ly hoàn toàn ở `PRG_StorageTask_250ms.st`.

## 4. Lệnh Kiểm Chứng Nghiệm Thu (`Verification Gate`)
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/gate_phase2.py --unit M3-U3
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
