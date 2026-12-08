# B1-U3 Checkpoint — `repo-core` (`Pressbrake.Calculation` — `R3` Safety-Critical Calculation Engine)

- **Trạng thái:** **`COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW`** (`R3` — đủ 4 nhóm kiểm thử an toàn `Unit / Property / Fuzz / Timing-Resource`, `brand-spec-reviewer` & `brand-code-reviewer` đều `PASS` `0/0/0` cho cả `B1-U3a` và `B1-U3b`; chờ chủ dự án kiểm duyệt an toàn trước khi merge vào `main`)
- **Commit Hashes (`repo-core`, `e1/u3-calculation`):**
  - `B1-U3a`: `23f66ca0f7f6286c9258d144fe9a87ca8b452fde` (`9 files, +776`; `641 <= 800` dòng viết tay)
  - `B1-U3b`: `437dcdacd1c89f8423e7f059f606055ab2bbb825` (`3 files, +744 <= 800` dòng viết tay)
- **Ngày thực hiện:** 2026-11-22
- **Campaign Grant:** [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) (`APPROVED_BY_USER`: `"ok,chọn A"`)

## 1. Phạm vi Hiện thực (`B1-U3a` + `B1-U3b`)
- `CalibrationTable.cs`: `CalibrationKey` 8 thành phần cô lập tuyệt đối `Demo` vs `PhysicalVerified`, cấm nội suy xuyên lot/thickness/tool; `MonotoneCalibrationTable` kiểm nghiêm ngặt `d_{i+1} > d_i` & `alpha_{i+1} < alpha_i`, cấm ngoại suy; `GeometricAirBendReference` (`M03`).
- `DatumAndBendCalculator.cs`: $Y_i = y_{0,i} + s_i \cdot (d - d_{0,i})$ (`G19-R02`, thiếu datum trả `null`, `SingleY` trả `TargetYRightMm = null`), đủ 6 trạng thái `G19-R04` (`NeedsData`, `NeedsCalibration`, `Invalid`, `OutOfDomain`, `Stale`, `CalculatedSim`), `CrowningMm = null` (`G22-R04`).
- `AirBendingForceEstimator.cs`: $F_{\text{N}} = 1.33 \cdot \sigma_u \cdot L \cdot t^2 / V$, `UTS_TENSILE_NOMINAL`, `/ 9.80665` tấn, nhãn bắt buộc `ESTIMATED_ADVISORY`, chống tràn & subnormal underflow, độc lập hoàn toàn với góc–độ sâu (`G22-R05`).
- `AngleCorrectionCalculator.cs`: `G21-R02` (`M04`), `RequestDigest` băm đầy đủ tham số đo gốc có tiền tố độ dài, `ObservationLedger` FIFO nguyên tử dưới `lock`, `PreviewDualSide` (`G21-R05`), `Reset`/`Copy` (`PB08 CR15`), khóa `CR11` bù chiều dày (`G21-R06`).
- `StepBendExpander.cs`: `G20-R04..R06` (`M05`), giải sentinel `stepCount == 99` thành `resolvedCount ∈ [1..98]`, cổng miền góc nhỏ, sinh bước con ID mới + xóa trắng cache.

## 2. Bằng chứng 4 Nhóm Kiểm thử An toàn `R3` & Cổng Kiểm
- **`[Unit]`:** Đạt `5/5` golden cases `M01..M05` đọc trực tiếp từ `docs/calculation-reference-cases.json` (`<= 1e-9`) + toàn bộ nhánh nghiệp vụ/biên âm.
- **`[Property]`:** Hội tụ bù góc 100 cặp (`<= 1e-9`), đơn điệu nghịch đảo 200 điểm (`<= 1e-12`), bảo toàn dấu `DatumAxisMapper`, bất biến hình học `StepBendExpander`, và tranh chấp đa luồng `24` tasks đồng thời trên `ObservationLedger.ApplyAtomic` (`1` `Ok`, `11` `IdempotentReplay`, `12` `ObservationAlreadyConsumed`).
- **`[Fuzz]`:** `2.500` vòng lặp tất định (`seed=20261122`, `NaN`/`±Infinity`/subnormal/extremes, `validDualPreviewHits = 1682`) → **`unhandledExceptions = 0`**.
- **`[Timing-Resource]`:** `10.000` chu kỳ đầy đủ sau warmup hoàn tất trong **`459.78 ms` (`0.04598 ms/cycle`, `3136.1 B/cycle`)**.
- **`scripts/gate_local.ps1 --strict`:** **`PASS`** (`58/58` tests across 4 repos, `0` warnings, `0` `.pdb`, `0` path leaks).
- **Dual Review:** `brand-spec-reviewer` **`PASS` (`0/0/0`)** & `brand-code-reviewer` **`PASS` (`0/0/0`)** ở cả `B1-U3a` và `B1-U3b`.
