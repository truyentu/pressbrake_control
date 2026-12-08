# Work Order `M1-U3` — Nâng Cấp `Pressbrake.Core` Lên `16-Slot` (`5 / 7 / 12 Trục`) & Bộ Tạo Đề Bài Chấn `StepRecipeBuilder`

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M1-U3",
  "milestone_id": "M1",
  "branch_name": "p2/m1-u3-core-16slot-recipe",
  "target_repos": ["pressbrake-docs", "repo-core", "repo-hardware", "repo-hmi"],
  "files_allowed": [
    "docs/plans/phase2/*",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md",
    "repo-core/*.csproj",
    "repo-core/*packages.lock.json",
    "repo-hardware/*.csproj",
    "repo-hardware/*packages.lock.json",
    "repo-hmi/*.csproj",
    "repo-hmi/*packages.lock.json",
    "repo-hardware/src/Pressbrake.Transport.Fake/Smc606ConfigStagingSimulator.cs",
    "repo-hardware/tests/Pressbrake.Hardware.Tests/Smc606ConfigStagingTests.cs",
    "repo-core/src/Pressbrake.Application/MachineSettingsDefaults.cs",
    "repo-core/src/Pressbrake.Application/MachineSettingsValidator.cs",
    "repo-core/src/Pressbrake.Application/MachineSettingsDiffBuilder.cs",
    "repo-core/src/Pressbrake.Application/StepRecipeBuilder.cs",
    "repo-core/tests/Pressbrake.Domain.Tests/ContractSmokeTests.cs",
    "repo-hardware/tests/Pressbrake.Hardware.Tests/ContractSmokeTests.cs",
    "repo-hmi/tests/Pressbrake.Hmi.Tests/ContractSmokeTests.cs",
    "repo-core/tests/Pressbrake.Application.Tests/MachineSettingsServiceTests.cs",
    "repo-core/tests/Pressbrake.Application.Tests/StepRecipeAnd16SlotTests.cs"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Điều Kiện Tiên Quyết (`Prerequisites`) & Mục Tiêu
- **Tiên quyết:** `M1-U2` đã được kiểm toán `APPROVED` và đóng `DONE` (`Pressbrake.Contracts 1.3.0` đã có trong `.local-nuget/`).
- **Nhánh làm việc:** Tạo nhánh `p2/m1-u3-core-16slot-recipe` trên `pressbrake-docs` (từ `p2/m1-u2-contracts-v1.3`), `repo-hardware` (từ `p2/m1-u1-register-codegen`), `repo-core` (từ `main`), và `repo-hmi` (từ `main`).
- **Mục tiêu:**
  1. Đồng bộ toàn bộ `.csproj` trong `repo-core`, `repo-hardware`, `repo-hmi` sang `Pressbrake.Contracts` phiên bản `1.3.0`.
  2. Chuẩn hóa 3 phân khúc cấu hình máy trên cùng 1 codebase (`5 trục DB25`, `7 trục chuẩn CAN0 Crowning 0 USD`, và `8–16 khe trục mở rộng EtherCatCoe`) theo Mục 2.2 & Mục 3 của [01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md](../../simulation-handoff/01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md).
  3. Xây dựng `StepRecipeBuilder.cs` (`<= 220` dòng) đóng gói `Smc606StepRecipeDto` 16-slot có tính `CRC32` IEEE 802.3 khớp sơ đồ `DDS[300..331]`.
  4. Xuất bản lại `repo-core/artifacts/publish` sạch (`-p:DebugType=none -p:DebugSymbols=false`, `0` `.pdb`, `0` path leaks, `0` xóa file).

## 2. Yêu Cầu Kỹ Thuật Chính Xác
1. **Cấu hình Mặc định `7 Trục CAN0`, Preset `5 Trục` & Khung `16-Slot` (`MachineSettingsDefaults.cs`, `Validator.cs`, `DiffBuilder.cs`):**
   - Trong `CreateDefaultDrive(RamTopologyKind.DualScrewY1Y2)`: đổi kênh mặc định của trục thứ 7 `CROWN` thành **`AxisChannelKind.CanOpenNode`** (`CAN0` tốn `0 USD` module mở rộng; khi `SingleScrewY` vẫn giữ `Db25Axis5` để tương thích 100% test HMI hiện hữu). Cập nhật `AdaptDriveForProfile` tương ứng.
   - Bổ sung `CreateFiveAxisDrive()` (`Y1=Db25Axis0`, `Y2=Db25Axis1`, `X=Db25Axis2`, `R=Db25Axis3`, `Z1/Z2` `Enabled=false, Unassigned`, `CROWN=Enabled, Db25Axis4`) và `CreateExpanded16SlotDrive(...)` / `CreateExpanded16SlotCalibration()` ánh xạ đủ `16` khe `Smc606RegisterMap.CanonicalSlotIds` (`Y1..AUX3`).
   - Nâng `MaxStagingRegisters = Smc606RegisterMap.ConfigPayloadMaxDints` (`240`) ở cả `MachineSettingsDefaults` và `Smc606ConfigStagingSimulator` (vì `46 + 16 * 9 = 190 <= 240`).
   - Trong `MachineSettingsValidator.Validate`: chấp nhận cả danh sách `7` trục chuẩn (`CanonicalAxisIds`) lẫn danh sách đủ `16` khe (`Smc606RegisterMap.CanonicalSlotIds`); kiểm tra không trùng cổng đơn (`Db25Axis0..Db25Axis5`, `EtherCatEm02DpCh0`, `Rs485Actuator`), đồng thời **cho phép nhiều trục mở rộng dùng chung bus đa nút `EtherCatCoe` (cho `Slot 6..15`) và `CanOpenNode` (cho `CROWN` và `AUX1..3`)**.
2. **Bộ Đóng Gói Bước Chấn `StepRecipeBuilder.cs` (`<= 220` dòng, trong `Pressbrake.Application`):**
   - Nhận `recipeSeqId`, `BendStepDto`, `PunchDto`, `DieDto`, `sheetThicknessMm`, `MachineDriveConfigDto`, `MachineCalibrationLimitsDto` (+ tùy chọn `TriggerModeKind`, `pinchPauseEnable`, `backgaugeRetractXMm`, `extTargetsUm`).
   - Kiểm tra `fail-closed` nếu `BendStepDto.Calculation` chưa hợp lệ (`TargetY1Mm` null), cấu hình máy không hợp lệ, `|Y1 - Y2| > calib.MaxAllowedTiltMm`, hoặc tọa độ đích của trục đang `Enabled` nằm ngoài `[SoftLimitMinMm, SoftLimitMaxMm]`.
   - Quy đổi chính xác sang đơn vị nguyên (`µm`, `µm/s`, `ms`, `permille`):
     - Cộng bù lún không thước quang `MachineKinematicsCalculator.ComputeNoScaleDeflectionMm` vào độ sâu ép (`Y_target = rawTargetY - compMm` vì `+Y` đi lên; bằng `0` khi `WithLinearScale`).
     - Tính đích `CROWN` (`Slot 6`) qua `MachineKinematicsCalculator.ComputeCrowningTargetMm`.
     - `PinchPointYUm = Round(sheetThicknessMm * 1000)`, `MuteYUm = Round((sheetThicknessMm + muteOffsetMm) * 1000)`, `ReturnYUm = Round((sheetThicknessMm + openingMm) * 1000)`.
     - Khóa tốc độ ép `PressSpeedUmS <= min(calib.MaxWorkingSpeedMmS, !drive.AopdLaserGuardInstalled ? 10.0 : 25.0) * 1000` (`ISO 12622`) và giới hạn `DwellMs` theo trần bảo vệ nhiệt `$I^2t$` khi tải vượt `HighLoadDwellThresholdPct`.
     - Tính `ExpectedCrc32` chuẩn IEEE 802.3 (`MachineKinematicsCalculator.ComputeStagingCrc32`) trên mảng `31` thanh ghi `DINT` theo đúng thứ tự `DDS[300]` + `DDS[302..315]` (`optionFlags = 0` tại `DDS[315]`) + `DDS[316..331]` (`SlotTargetPosUm[0..15]`). Cung cấp hàm tĩnh `PackRecipeDintsWithoutCrc` & `ComputeRecipeCrc32` để kiểm chứng nhất quán với `M2`/`M3`.

## 3. Kiểm Thử TDD Bắt Buộc (`StepRecipeAnd16SlotTests.cs` — Viết Trước Khi Code)
1. Kiểm chứng cấu hình mặc định `7 trục` dùng `CROWN = CanOpenNode`, preset `5 trục` (`CROWN = Db25Axis4`, `Z1/Z2` tắt), và cấu hình mở rộng `12 trục` trên `16-Slot` (`X2, R2, SF1, SF2, Y3` cùng bật trên bus `EtherCatCoe`) đều vượt qua `MachineSettingsValidator` và đóng gói `190` thanh ghi `CRC32` hợp lệ.
2. Kiểm chứng `StepRecipeBuilder` với cả 2 chế độ `WithLinearScale` (không cộng bù lún) và `WithoutLinearScaleServoOaOb` (ép sâu thêm đúng `compMm`), tính đúng `CROWN` `µm`, khóa tốc độ `ISO 12622` `<= 10000 µm/s`, giới hạn nhiệt `$I^2t$` `DwellMs`, và khớp `ExpectedCrc32` trên `31` thanh ghi `DINT`.
3. Kiểm chứng `fail-closed` khi bước chấn thiếu `Calculation`, lệch `|Y1 - Y2| > MaxAllowedTiltMm`, hoặc tọa độ đích vượt `SoftLimitMin/Max`.

## 4. Lệnh Kiểm Chứng Nghiệm Thu (`Verification Gate`)
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/gate_phase2.py --unit M1-U3
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
