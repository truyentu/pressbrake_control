# Work Order `M1-U2` — Nâng Cấp `Pressbrake.Contracts v1.3.0` (`16-Slot` Step Recipe, `EtherCatCoe` & `AutomationHandshake`)

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M1-U2",
  "milestone_id": "M1",
  "branch_name": "p2/m1-u2-contracts-v1.3",
  "target_repos": ["pressbrake-docs", "repo-contracts"],
  "files_allowed": [
    "docs/plans/phase2/*",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md",
    "repo-contracts/src/Pressbrake.Contracts/Pressbrake.Contracts.csproj",
    "repo-contracts/src/Pressbrake.Contracts/Protocol/IpcProtocolV1.cs",
    "repo-contracts/src/Pressbrake.Contracts/Dto/MachineSettingsDriveDtos.cs",
    "repo-contracts/src/Pressbrake.Contracts/Dto/Smc606StepRecipeDtos.cs",
    "repo-contracts/src/Pressbrake.Contracts/Transport/ITransport.cs",
    "repo-contracts/tests/Pressbrake.Contracts.Tests/ContractsV11Tests.cs",
    "repo-contracts/tests/Pressbrake.Contracts.Tests/MachineSettingsContractsTests.cs",
    "repo-contracts/tests/Pressbrake.Contracts.Tests/Smc606StepRecipeContractsTests.cs"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Điều Kiện Tiên Quyết (`Prerequisites`) & Mục Tiêu
- **Tiên quyết:** `M1-U1` đã được kiểm toán `APPROVED` và đóng `DONE` trên `p2/m1-u1-register-codegen`. Tạo nhánh mới `p2/m1-u2-contracts-v1.3` từ `p2/m1-u1-register-codegen` trên `pressbrake-docs` và `repo-contracts`.
- **Mục tiêu:** Phát hành gói hợp đồng bất biến **`Pressbrake.Contracts v1.3.0`** tương thích ngược 100% với `v1.2.0` (`ProtocolVersion 1.1`), bổ sung đầy đủ DTO cho `16-Slot Step Recipe`, kênh mở rộng `EtherCatCoe`, và cờ bắt tay tự động hóa `AutomationHandshakeDto` theo đúng Mục 3, 4, 5 & 7 của [01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md](../../simulation-handoff/01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md).
- **CẤM (`Scope OUT`):** Không chứa thuật toán vật lý trong `Pressbrake.Contracts`; không xóa gói `.nupkg` cũ (`1.0.0..1.2.0`) trong `.local-nuget/`; không tạo `.pdb` hay `.snupkg`.

## 2. Yêu Cầu Kỹ Thuật Chính Xác
1. **`AxisChannelKind` (`MachineSettingsDriveDtos.cs`):**
   - Bổ sung `EtherCatCoe = 10` (dành cho các trục mở rộng `Slot 7..15` trên cổng `eth1`), giữ nguyên tuyệt đối các giá trị `0..9` hiện có (`Unassigned = 0` .. `Rs485Actuator = 9`).
2. **DTO Bước Chấn & Tự Động Hóa (`Dto/Smc606StepRecipeDtos.cs`, `<= 240` dòng):**
   - `TriggerModeKind` (`StrictStringEnumConverter<TriggerModeKind>`): `OperatorPedal = 0`, `RobotAutoCell = 1`.
   - `AutomationHandshakeDto(bool ReadyToLoad, bool PartSeatedOnFingers, bool AtPinchPointClamped, bool AtBdcWaitRobotGrip, bool RobotPermitMotion)`.
   - `Smc606StepRecipeDto(long RecipeSeqId, uint ExpectedCrc32, TriggerModeKind TriggerMode, int MuteYUm, int PinchPointYUm, bool PinchPauseEnable, int BackgaugeRetractXUm, int PressSpeedUmS, int DwellMs, int DecompDistUm, int DecompSpeedUmS, int ReturnYUm, int TorqueLimitPermille, int SheetThicknessUm, int DieVOpeningUm, IReadOnlyList<int> SlotTargetPosUm)`:
     - Bất biến hóa `SlotTargetPosUm` qua `ContractGuard.Snapshot` và kiểm tra `fail-closed` bắt buộc đúng `16` phần tử (`Smc606RegisterMap.SlotCount`), `RecipeSeqId >= 1`, `BackgaugeRetractXUm >= 0`, `PressSpeedUmS > 0`, `DwellMs >= 0`, `DecompDistUm >= 0`, `DecompSpeedUmS > 0`, `TorqueLimitPermille` trong `[1..3500]`, `SheetThicknessUm >= 0`, `DieVOpeningUm > 0`.
     - Cài đặt đầy đủ `Equals` và `GetHashCode` theo giá trị (`ContractGuard.SeqEq` / `ContractGuard.AddSeq`).
3. **Mở rộng tương thích lùi `TelemetryFrame` (`Transport/ITransport.cs`, `<= 160` dòng):**
   - Giữ nguyên 8 tham số đầu để tương thích 100% mọi lời gọi hiện hữu, bổ sung các tham số tùy chọn cuối có giá trị mặc định khớp Mục 7.2 Spec: `string? SubPhase = null`, `TriggerModeKind TriggerMode = TriggerModeKind.OperatorPedal`, `string? Pedal = null`, `bool SafetyStoLatched = false`, `double? Y1Y2SkewMm = null` (`RequireFinite`), `AutomationHandshakeDto? AutomationHandshake = null`, `IReadOnlyList<string>? ActiveFaultCodes = null` (snapshot khi khác `null`, cập nhật `Equals`/`GetHashCode`).
4. **Đóng gói NuGet `Pressbrake.Contracts v1.3.0`:**
   - Nâng `<Version>1.3.0</Version>` trong `Pressbrake.Contracts.csproj` và `PackageSemVer = "1.3.0"` trong `IpcProtocolV1.cs` (giữ `ProtocolVersion.Current = new(1, 1)`).
   - Cập nhật kỳ vọng `"1.3.0"` trong `MachineSettingsContractsTests.cs` đồng thời căn chỉnh gọn phần helper khởi tạo mẫu (giữ nguyên 100% cả 5 `[Fact]` và mọi `Assert`) để file đạt `<= 270` dòng (`avg <= 115`, `max <= 180`).
   - Xuất gói `.local-nuget/Pressbrake.Contracts.1.3.0.nupkg` (`-c Release -p:DebugType=none -p:DebugSymbols=false`, `0` `.pdb`, `0` path leaks).

## 3. Kiểm Thử TDD Bắt Buộc (`Smc606StepRecipeContractsTests.cs` — Viết Trước Khi Code)
1. Kiểm tra `AxisChannelKind.EtherCatCoe == (AxisChannelKind)10`, serialize đúng chuỗi `"EtherCatCoe"` và từ chối số nguyên/chuỗi lạ.
2. Kiểm tra round-trip JSON, tính bất biến danh sách `SlotTargetPosUm` (16 phần tử), và `Equals`/`GetHashCode` của `Smc606StepRecipeDto` & `AutomationHandshakeDto`.
3. Kiểm tra `fail-closed` khi `SlotTargetPosUm` có `15` hoặc `17` phần tử, `null`, hoặc các thông số tốc độ/thời gian/chiều dày/cối/moment vi phạm miền an toàn.
4. Kiểm tra `TelemetryFrame` tương thích lùi hoàn toàn với JSON v1.2 (8 trường) và round-trip đầy đủ khi có `SubPhase`, `TriggerMode`, `Y1Y2SkewMm` (từ chối `NaN`/`Infinity`), `AutomationHandshake`, `ActiveFaultCodes`.

## 4. Lệnh Kiểm Chứng Nghiệm Thu (`Verification Gate`)
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/gate_phase2.py --unit M1-U2
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
