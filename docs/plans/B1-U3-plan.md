# Plan `B1-U3` (`B1-U3a` + `B1-U3b`) — `Pressbrake.Calculation` (`R3` Safety-Critical Calculation Engine)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E1` (`Batch B1`)
- **Repo / Branch:** `repo-core` · `e1/u3-calculation` (từ `e1/u2-domain`)
- **Risk Tier:** **`R3`** (`COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW` — bắt buộc đủ 4 nhóm test safety: `Unit / Property / Fuzz / Timing-Resource`)
- **Sub-Unit Split (`allow_subunit_splitting = true`):** Chia thành 2 commit nối tiếp `B1-U3a` và `B1-U3b`, mỗi commit `<= 800` dòng viết tay.

## 1. Phân tách 2 Sub-Unit Nối tiếp
### `B1-U3a`: Bảng nội suy đơn điệu `d ↔ α`, `DEMO_CALIBRATION`, Datum `Y_i` (`G19-R02`), Lực chấn `ESTIMATED_ADVISORY` (`G22`) & Golden Cases `M01–M03`
- Khởi tạo project `src/Pressbrake.Calculation/Pressbrake.Calculation.csproj` (tham chiếu `Pressbrake.Contracts` + `Pressbrake.Domain`) và `tests/Pressbrake.Calculation.Tests/Pressbrake.Calculation.Tests.csproj`, đăng ký vào `Pressbrake.Core.slnx`.
- `MonotoneCalibrationTable` & `DemoCalibrationCatalog` (`G19-R01..R06`, `G20-R01..R03`):
  - Quy ước góc trong `alpha` (`0 < alpha < 180°`, phẳng = `180°`, `theta = 180 - alpha`); khóa `(MachineId, MaterialId, MaterialLot, ThicknessMm, DieId, PunchId, DatasetRevision, DatasetKind)` cô lập tuyệt đối `DEMO` khỏi `PHYSICAL_VERIFIED`.
  - Kiểm nghiêm ngặt nút `d_{i+1} > d_i` và `alpha_{i+1} < alpha_i` (chặn trùng/phẳng/không đơn điệu/`NaN`); nội suy tuyến tính thuận & nghịch trên cùng đoạn `[d_min, d_max]`, **cấm ngoại suy** (`OutOfDomain`).
  - Hàm tham chiếu hình học `ComputeIdealZeroThicknessDepthMm(vOpeningMm, includedAngleDeg)` cho `M03` (tách biệt rõ khỏi bảng hiệu chuẩn thực).
- `DatumAxisMapper` & `BendCalculationEngine` (`G19-R02..R04`):
  - $Y_i = y_{0,i} + s_i \cdot (d - d_{0,i})$ riêng từng phía (`SingleY` chỉ tính `TargetYLeftMm`, `TargetYRightMm = null`; thiếu datum ở phía bắt buộc trả `null`, không gán `d` làm `Y`).
  - Trả đúng 6 trạng thái `CalculationStatus` (`NeedsData`, `NeedsCalibration`, `Invalid`, `OutOfDomain`, `Stale`, `CalculatedSim`), luôn giữ `CrowningMm = null` (`G22-R04`).
- `AirBendingForceEstimator` (`G22-R02..R05`, Spec §5.2.3):
  - $F_{\text{N}} = \frac{1.33 \cdot \sigma_u \cdot L \cdot t^2}{V}$, `strengthDefinition = "UTS_TENSILE_NOMINAL"`, quy đổi `ForcePerLengthNPerMm`, `ForceTon` (`/ 9806.65`), `ToolLoadTonPerMeter`, cảnh báo `FORCE_DOMAIN_WARNING` ngoài $6 \le V/t \le 12$, `FORCE_ECCENTRIC_OR_SEGMENTED_WARNING`, `FORCE_EXCEEDS_MACHINE_LIMIT`, `FORCE_EXCEEDS_TOOL_LIMIT`, `TOOL_LIMIT_UNKNOWN`, gắn nhãn bắt buộc `ESTIMATED_ADVISORY`; lỗi đầu vào lực trả `null` độc lập không làm hỏng kết quả góc–độ sâu.
- Kiểm thử `M01`, `M02`, `M03` (đọc trực tiếp `docs/calculation-reference-cases.json`, sai số `<= 1e-9`) + Unit/Property tests cho `Table`, `Datum`, `Force`.

### `B1-U3b`: Bù góc 1 lần theo `observationID` (`GAP21`, `M04`), `Step/Expand` (`G20-R04..R06`, `M05`) & Đủ 4 Nhóm Test Safety `R3`
- `AngleCorrectionCalculator` (`G21-R01..R06`, `PB08`):
  - $\Delta d = \text{inverse}(\alpha_{\text{target}}) - \text{inverse}(\alpha_{\text{measured}}) + \dots$, `candidateDepth = observedAppliedDepth + deltaD`, `replacementTotal = candidateDepth - nominalDepth` (`M04` khớp `2/3`).
  - Preview ghim revision + `observationID`; Apply tiêu thụ nguyên tử `observationID` đúng 1 lần (gọi lặp cùng ID + cùng tham số trả idempotent, dùng lại ID cho phép đo khác bị từ chối); hỗ trợ `Reset` và `Copy` theo `PB08`.
  - `G21-R05`: 1 góc đo (`CENTER`) chỉ đề xuất bù chung; bù độc lập `Y1/Y2` bắt buộc đủ 2 phép đo định vị `LEFT_Y1` + `RIGHT_Y2` ở profile `DualY1Y2` (cấm lấy trung bình 2 góc hoặc suy nghiêng từ 1 góc). Giữ khóa `CR11` bù chiều dày (`G21-R06`).
- `StepBendExpander` (`G20-R04..R06`):
  - Chỉ cho phân bố cung tròn đều (`UNIFORM_CIRCULAR`): $\beta = 180 - \alpha$, $\Delta = \beta / N$, $\text{pitch} = 2 \cdot r_n \cdot \sin(\Delta / 2)$ (`M05`: `r_n=100, turn=60, N=1 -> pitch=100`); phân bố khác trả `MODEL_MISSING`; kiểm `minPitchMm` và miền góc nhỏ của bảng hiệu chuẩn trước khi sinh sub-bends có ID con mới + `StepGroupId`, xóa sạch measurement/correction con.
- **Đủ 4 nhóm kiểm thử an toàn `R3`:** (1) `Unit` (5 golden cases `M01..M05` + biên nghiệp vụ), (2) `Property` (tính đơn điệu `inverse(forward(d)) == d`, bảo toàn dấu datum, bất biến tiêu thụ `observationID` 1 lần), (3) `Fuzz` (hàng nghìn đầu vào ngẫu nhiên có seed cố định gồm `NaN`, `±Infinity`, `double.MaxValue`, subnormal, knots loạn, chuỗi rỗng — `0` unhandled crash, luôn trả trạng thái an toàn), (4) `Timing-Resource` (đo thời gian thực thi tất định 10.000 lượt tính dưới ngưỡng ms chặt chẽ và bộ nhớ cấp phát có trần ổn định).

## 2. Tiêu chí Hoàn thành (`Done Criteria`)
- Cả `B1-U3a` và `B1-U3b` đều pass TDD RED → GREEN, `scripts/gate_local.ps1 --strict` PASS, `0` `.pdb` / `0` leaks, pass `brand-spec-reviewer` & `brand-code-reviewer` (`0 BLOCKER / 0 MAJOR`), và gắn cờ `COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW`.
