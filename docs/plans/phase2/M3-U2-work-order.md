# Work Order `M3-U2` — Firmware PLC `SMC606-IEC` (Đợt 2): `POU_02_ScaleAndLatch` & `POU_03_BackgaugeAux` (`CAN0` Crown)

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M3-U2",
  "milestone_id": "M3",
  "branch_name": "p2/m3-u2-plc-scale-and-backgauge",
  "target_repos": ["pressbrake-docs", "repo-hardware"],
  "files_allowed": [
    "docs/plans/phase2/*",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md",
    "repo-hardware/plc-smc606-iec/dut/DUT_PressbrakeTypes.st",
    "repo-hardware/plc-smc606-iec/gvl/GVL_PressbrakeRuntime.st",
    "repo-hardware/plc-smc606-iec/pou/POU_02_ScaleAndLatch.st",
    "repo-hardware/plc-smc606-iec/pou/POU_03_BackgaugeAux.st",
    "repo-hardware/tests/Pressbrake.Hardware.Tests/PlcFirmwareM3U2Tests.cs"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Điều Kiện Tiên Quyết (`Prerequisites`) & Mục Tiêu
- **Tiên quyết:** `M3-U1` đã được kiểm toán `APPROVED` và đóng `DONE`.
- **Nhánh làm việc:** Tạo nhánh `p2/m3-u2-plc-scale-and-backgauge` từ `p2/m3-u1-plc-safety-and-wrapper` trên `pressbrake-docs` và `repo-hardware`.
- **Mục tiêu:** Viết `POU_02_ScaleAndLatch.st` (đọc thước quang `4 MHz` / `Servo OA-OB` dự phòng + quy trình Homing chốt cứng FPGA `ZeroLatch` / `EzLatch` 2 bên `Y1, Y2`) và `POU_03_BackgaugeAux.st` (định vị chống va cối `Safe-X-First` cho `X/X2, R/R2, Z1, Z2`, bù rơ `Backlash`, rút `BackgaugeRetract` tại điểm kẹp `H2`, và điều khiển trục thứ 7 `CROWN` qua cả `CAN0 CANopen` lẫn `DB25`).
- **Quy tắc Tra cứu Bắt buộc:** Đối chiếu trực tiếp chữ ký chân FB (`VAR_INPUT` vs `VAR_OUTPUT` `=>`, kiểu `SMC_ERROR` dùng `TO_DINT`) trong `smc606 docs/SMC600_IEC_Exported/` và [smc606-iec-capability-playbook.md](../../hardware/smc606-iec-capability-playbook.md) trước khi viết mã `.st` (tuyệt đối không đọc thư mục cấm `E:/DEV_CONTEXT_PROJECTs/dmc_motion/606bas/docs`).

## 2. Yêu Cầu Kỹ Thuật Chính Xác (Mỗi File `.st` `<= 250` Dòng)
1. **`pou/POU_02_ScaleAndLatch.st` (`<= 250` dòng):**
   - Khởi tạo kênh phản hồi `Encoder_SetWorkMode` cho `EncoderNum 0..5` (đúng chữ ký chân thư viện `SMC606`).
   - Mỗi chu kỳ `2 ms`: đọc `Axis_Encoder[0..5]` và `Axis_Pos[0..5]`, hỗ trợ cả 2 chế độ phản hồi của `Y1, Y2` (`WithLinearScale` tính theo độ phân giải thước quang `0.5/1/5/10 µm`, và `WithoutLinearScaleServoOaOb` tính từ xung phản hồi `OA/OB` của Servo Drive), cập nhật nguyên tử `diActPosUm`, `diMotorEquivUm`, `diY1Y2SkewNm` vào `GVL_PressbrakeRuntime` để `POU_01_SafetyGuard` khóa chéo `Skew` & `BeltSlip`.
   - **State Machine Homing chính xác cao:**
     - Với `SMC_Homing`: **BẮT BUỘC đảo cực tính công tắc gốc `bReferenceSwitch := NOT Axis_Org[n]`** (Playbook Rule #6!).
     - Không bao giờ đọc trực tiếp biến trôi nổi `Axis_EZ[n]`; thực hiện chốt phần cứng FPGA qua khối hàm Latch chuẩn của `SMC606` (`ZeroLatch` / `EzLatch` / `HighSpeedLatch-NEW` đúng tên chân trong `smc606 docs/SMC600_IEC_Exported/`), nạp `diRefPosUm` bằng `MC_SetPosition` + `Encoder_SetVal`, cập nhật `astSlotRt[i].bHomed := TRUE` và tổng hợp `stSafety.bAllAxesHomed`.
     - Khi `stSafety.bForceStopAll` kích hoạt giữa lúc đang Homing -> hủy ngay state machine Homing về trạng thái dừng an toàn!
2. **`pou/POU_03_BackgaugeAux.st` (`<= 250` dòng):**
   - Quản lý các khe trục cữ & phụ đang `bEnabled = TRUE`: `X (Slot 2)`, `R (Slot 3)`, `Z1 (Slot 4)`, `Z2 (Slot 5)`, `CROWN (Slot 6)`, `X2 (Slot 7)`, `R2 (Slot 8)` (và kiểm tra `|TargetX1 - TargetX2| <= diMaxDeltaXUm` khi bật `X2`).
   - **Trình tự Chống Va Cối Tự Động (`Safe-X-First Anti-Collision`):** Khi đích `R/R2` hoặc `Z1/Z2` thay đổi mà `ActPos_X < diSafeZoneXUm`, bắt buộc chạy bước 1 lùi `X` (và `X2` nếu bật) ra `>= diSafeZoneXUm` -> chờ `X` `InPosition` -> bước 2 định vị đồng thời `R/R2, Z1, Z2` -> bước 3 tiến `X/X2` tới đích cuối (kèm bù rơ một chiều `diBacklashCompUm` theo Playbook §2).
   - **Hỗ trợ Rút Cữ Tại Điểm Kẹp `H2` (`PinchPoint Backgauge Retract`):** Khi `POU_05` phát cờ rút cữ tại `SUBPHASE_PINCH_POINT_CLAMP` và `diBackgaugeRetractXUm > 0`, dịch trục `X` (và `X2` nếu bật) lùi dương `+diBackgaugeRetractXUm` và báo `bRetractDone`.
   - **Điều khiển Trục thứ 7 `CROWN (Slot 6)`:** Hỗ trợ cả kênh `CanOpenNode` (`CAN0` — xuất `TargetPosUm` / `ControlWord` ra PDO cầu nối và kiểm tra `StatusWord / ActualPosUm` trong cửa sổ `±diInPosWindowUm`) lẫn kênh xung `DB25` (gói `5 trục` dùng `MC_MoveAbsolute` trên `apAxisRef[6]^`).

## 3. Kiểm Thử TDD Tự Động (`PlcFirmwareM3U2Tests.cs` — Viết Trước Khi Code)
1. Kiểm tra cân bằng 100% từ khóa khối IEC 61131-3 ST, giới hạn `<= 250` dòng/file, không có lỗi gọi hàm `VOID` bằng `:=` hay `WORD_TO_DINT` trên `SMC_ERROR`, và 100% hằng số `GVL_Smc606RegisterMap.*` hợp lệ.
2. Kiểm tra `POU_02_ScaleAndLatch.st` có `NOT Axis_Org[`, hỗ trợ cả hai nhánh `WithLinearScale` và `WithoutLinearScale`, dùng đúng FB chốt cứng FPGA, không đọc trôi nổi `Axis_EZ[`, và hủy Homing ngay khi `bForceStopAll = TRUE`.
3. Kiểm tra `POU_03_BackgaugeAux.st` thực thi đúng máy trạng thái `Safe-X-First` trước khi dịch `R/Z`, có bù rơ `diBacklashCompUm`, có nhánh rút cữ `diBackgaugeRetractXUm`, và hỗ trợ cả 2 chế độ kênh `CROWN` (`CAN0` PDO & `DB25` SoftMotion).

## 4. Lệnh Kiểm Chứng Nghiệm Thu (`Verification Gate`)
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/gate_phase2.py --unit M3-U2
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
