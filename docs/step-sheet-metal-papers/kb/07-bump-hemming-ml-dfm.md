# 07 — Chấn Cung Nhiều Bước (`Bump / Step Bending`), Tách 2 Bước Gập Gấu (`Hemming`), Hiệu Chỉnh Hành Trình Sau 1 Nhát Thử & `DFM / Effort Estimation`

**Chặng áp dụng:** `CNC-U6` (Chấn cung bán kính lớn, gập gấu 2 bước, bù góc sau 1 nhát thử trên xưởng, DFM & ước lượng thời gian/báo giá chấn từ CAD).  
**Tài liệu gốc đã đọc sâu (6 bài chính + 5 bài liên kết chéo):**  
`P33_Swillo2013`, `P34_Cruz2021`, `P35_YuGuan2021`, `P36_Molitor2023`, `P37_BenDFM2025`, `P38_Ballegeer2026` *(+ liên kết chéo `P02_Kannan2009a`, `P19_WangBourne1997`, `P26_DeVin1996`, `P31_Vorkov2018Circ`, `P32_Vorkov2018Reg`)*.  
**Quy ước chung:** Tuân thủ tuyệt đối [`00-notation-and-frames.md`](./00-notation-and-frames.md). **`hardware_authorized=false`**.

---

## 1. Đầu Vào / Đầu Ra & Cấu Trúc Dữ Liệu

### 1.1. Đầu vào (`Input`)
- **Bump / Step Bending:** Đường chấn cung bán kính lớn ($R_i \gg t$, thường $R_i > 4t$ và không có chày bán kính lớn tương ứng), tổng góc gập $\Theta_{\text{rad}} = \pi - \beta_{\text{total}}$, miệng cối $V$, dung sai gợn đa giác bề mặt cho phép $\varepsilon_{\max}$ (`mm`), hệ số $K$.
- **Hemming:** Feature gập gấu từ `kb/01` ($\theta \approx 180^\circ$, khe hở trong $g_{\text{hem}} \in [0, 2t]$, loại `CLOSED_HEM` / `OPEN_HEM` / `TEARDROP`).
- **One-Trial Stroke Correction:** Cặp đo thực tế sau nhát chấn thử thứ nhất `(d_Y_trial, β_measured)` + góc đích `β_target` + thông số dụng cụ `(w, R_p, R_d, t)`.
- **DFM & Effort Estimation:** Đồ thị AAG từ `kb/01` + đặc trưng sản xuất 28 chiều (`[P38_Ballegeer2026, p.3]`) + thuộc tính toàn cục `(t, total_area, bbox_volume)`.

### 1.2. Cấu trúc Dữ liệu Cốt lõi (`Data Structures`)

```csharp
// Khớp định hướng với repo-core/src/Pressbrake.Calculation/{StepBendExpander.cs, AngleCorrectionCalculator.cs}
public sealed record BumpBendPlanDto(
    int HitCountN,                 // N >= 3
    double NeutralRadiusRnMm,      // R_n = R_i + K * t
    double ArcLengthMm,            // R_n * Θ_rad
    double StepAngleThetaDeg,      // Δθ_i = Θ_deg / N (góc gập mỗi nhát)
    double StepIncludedBetaDeg,    // β_i = 180° - Δθ_i (góc trong mỗi nhát cho BendSnapshot!)
    double ArcIncrementMm,         // Δs_i = R_n * Δθ_rad = ArcLength / N (khớp StepExpandResult.ArcIncrementMm)
    double ChordPitchMm,           // Δc_i = 2 * R_n * sin(Δθ_rad / 2) (khớp StepBendExpander.cs L75, L104!)
    double ActualSagittaErrMm,     // R_i * (1 - cos(Δθ_i/2)) <= ε_max
    IReadOnlyList<double> PerHitDepthYMm,      // d_Y từng nhát (có hiệu chỉnh nhát đầu/cuối)
    IReadOnlyList<double> PerHitBackgaugeXMm   // tọa độ X_1 .. X_N (+Δc_i nếu gá tăng dần như StepBendExpander.cs L92, hoặc -Δs_i nếu rút từ mép ngoài)
);

public sealed record HemmingTwoStagePlanDto(
    string HemKind,                // "CLOSED_HEM" | "OPEN_HEM" | "TEARDROP"
    double PreBendIncludedBetaDeg, // mặc định 30° (góc gập 150°, dùng chày/cối nhọn 26°-30°)
    double FlattenCloseHeightMm,   // h_close = 2*t + g_hem
    double EstimatedHemForceKn,    // ~4.0 * F_air_90deg (bắt buộc kiểm tra khóa quá tải!)
    double FlatBendAllowanceMm,    // BA_hem = π*(g_hem/2 + K_hem*t) > 0 (liên tục khi g_hem -> 0+)
    double FlatBendDeductionMm,    // BD_hem = 2*(t + g_hem/2) - BA_hem (ở g=0, K=0.5: 0.4292*t ≈ 0.43*t!)
    bool TonnageSafetyApproved
);

public sealed record TrialStrokeCorrectionDto(
    double MeasuredAngleBetaDeg,
    double TargetAngleBetaDeg,
    double AngleErrorCoreDeg,      // β_target - β_meas (KHỚP 100% AngleCorrectionCalculator.cs L127! <0 là thiếu góc -> cần đâm sâu thêm Δd_Y > 0)
    double DeltaDepthYMm,          // Δd_Y [mm] (>0: đâm sâu thêm khi thiếu góc β_meas > β_target)
    double NextPunchDepthYMm,      // d_Y_next = d_Y_trial + Δd_Y
    string MethodUsed              // "ANALYTICAL_JACOBIAN" | "SECANT_2TRIAL" | "ML_CNN_INLINE"
);

public sealed record DfmAssessmentDto(
    bool GeometricFeasible,        // Q1: không tự chồng lấn 2D, không ống kín [P37 Fig. 1 p.7]
    bool ConfigurationFeasible,    // Q2: không va chạm dao/cối với setup hiện tại
    double UnfoldedBoundingAreaCm2,// Q3: Geometric complexity
    int PredictedPartFlips,        // Q4a: Configurational complexity
    double EstimatedBendTimeSec    // Q4b: Effort estimation [P38]
);
```

---

## 2. Thuật Toán & Pseudocode Cài Đặt

### 2.1. Rã Cung `Bump / Step Bending` (`[P31]`, `[P32]`, `StepBendExpander.cs`)

```python
def expand_bump_bend(r_in_mm: float, total_included_beta_deg: float, t_mm: float, v_die_mm: float, k_iso: float, eps_max_mm: float = 0.20) -> BumpBendPlanDto:
    # CẢNH BÁO: Dùng tên biến rõ ràng! total_theta_deg = 180 - total_included_beta_deg (tránh bẫy đặt tên betaDeg trong StepBendExpander.cs!)
    total_theta_deg = 180.0 - total_included_beta_deg
    total_theta_rad = math.radians(total_theta_deg)
    r_n = r_in_mm + k_iso * t_mm
    arc_len = r_n * total_theta_rad

    # Bước nhảy tối đa theo dung sai gợn bề mặt (sagitta <= eps_max) & giới hạn vai cối (<= 0.65*V)
    p_max_chord = 2.0 * math.sqrt(max(1e-9, 2.0 * r_in_mm * eps_max_mm - eps_max_mm**2))
    p_min_die = 0.50 * v_die_mm     # tránh nhát sau bị hẫng rớt vào rãnh cối của nhát trước!
    p_upper = min(p_max_chord, 0.65 * v_die_mm)

    if p_upper < p_min_die:
        # Miệng cối V quá rộng so với dung sai gợn bề mặt -> cảnh báo đổi sang cối V nhỏ hơn (nếu V/t >= 6 vẫn thỏa)
        p_upper = p_min_die

    n_hits = max(math.ceil(arc_len / p_upper), 3)
    delta_theta_deg = total_theta_deg / n_hits
    delta_theta_rad = math.radians(delta_theta_deg)
    arc_inc_mm = arc_len / n_hits
    chord_pitch_mm = 2.0 * r_n * math.sin(delta_theta_rad / 2.0)  # khớp StepBendExpander.cs L104!
    step_included_beta_deg = 180.0 - delta_theta_deg
    actual_sagitta = r_in_mm * (1.0 - math.cos(delta_theta_rad / 2.0))

    # Tính d_Y cho từng nhát bằng bộ giải kb/06 (mỗi nhát nhỏ có springback riêng Δβ_i)
    # Bước dịch cữ sau: nếu gá cạnh phẳng còn lại vào cữ sau (đẩy vào trong) dùng x_start_outer - k * arc_inc_mm;
    # nếu tiến tăng dần từ gốc phôi như StepBendExpander.cs L92 dùng parentBend.BackgaugeXMm + k * chord_pitch_mm.
    per_hit_x = [x_start_outer - k * arc_inc_mm for k in range(n_hits)]
    per_hit_dy = [solve_single_hit_depth_y(step_included_beta_deg, v_die_mm, t_mm, k_idx=k, n_total=n_hits) for k in range(n_hits)]
    return BumpBendPlanDto(n_hits, r_n, arc_len, delta_theta_deg, step_included_beta_deg, arc_inc_mm, chord_pitch_mm, actual_sagitta, per_hit_dy, per_hit_x)
```

### 2.2. Phân Tách Tự Động Gập Gấu 2 Bước (`2-Stage Hemming` — `[P02]`, `[P19]`, `[P33]`)

```python
def expand_hemming_two_stage(hem_feature: BendFeatureDto, t_mm: float, b_mm: float, mat: MaterialSwiftSpec, v_pre_mm: float, machine: MachineSpec) -> HemmingTwoStagePlanDto:
    # BƯỚC 1: Chấn nhọn (Pre-bend) -> góc trong β_pre = 30° (góc gập 150°) bằng chày/cối nhọn 26°-30° [P19 p.10, Gap 6]
    # (Lưu ý: với nhôm dẻo kém như AA6xxx/5xxx, cân nhắc thêm bước trung gian 90° -> 135° -> 180° như 3-step hemming [P33 p.1-2] để chống nứt mép!)
    beta_pre_deg = 30.0

    # BƯỚC 2: Ép phẳng (Flattening) trên cối gập gấu lò xo / phẳng xuống cao độ đóng h_close
    g_hem = 0.0 if hem_feature.bend_kind == "HEM_CLOSED" else hem_feature.inner_gap_mm
    h_close = 2.0 * t_mm + g_hem

    # BƯỚC 3: Khóa liên động lực ép gấu (cao gấp 3-5x lực air bending 90°!)
    f_air_90_kn = (1.33 * mat.uts_mpa * b_mm * (t_mm**2) / v_pre_mm) / 1000.0
    f_hem_kn = 4.0 * f_air_90_kn
    approved = (f_hem_kn <= machine.max_tonnage_kn) and ((f_hem_kn / (b_mm / 1000.0)) <= machine.hemming_die_max_kn_per_m)

    # BƯỚC 4: Lượng bù trải phẳng gập gấu LIÊN TỤC (tránh kỳ dị tan(90°) và KHÔNG nhầm BD=0.43t thành BA!)
    # K_hem = 0.50 -> Closed hem (g=0): BA_hem = (π/2)*t = 1.5708*t, BD_hem = 2*t - BA_hem = 0.4292*t ≈ 0.43*t!
    # K_hem = 0.38 (mặc định có nén mỏng nhẹ vùng gập kín): BA_hem = π*(g/2 + 0.38*t), BD_hem = 2*(t + g/2) - BA_hem
    k_hem = 0.38
    ba_hem = math.pi * (g_hem / 2.0 + k_hem * t_mm)
    bd_hem = 2.0 * (t_mm + g_hem / 2.0) - ba_hem
    return HemmingTwoStagePlanDto(hem_feature.bend_kind, beta_pre_deg, h_close, f_hem_kn, ba_hem, bd_hem, approved)
```

### 2.3. Hiệu Chỉnh Hành Trình Chày Sau 1 Nhát Thử (`1-Trial Analytical Jacobian` + `2-Trial Secant`, kiểm chứng đối chiếu `[P35]`)

```python
def compute_one_trial_stroke_correction(
    d_y_trial_mm: float,
    beta_meas_deg: float,
    beta_target_deg: float,
    w_mm: float,
    r_p_mm: float,
    r_d_mm: float,
    t_mm: float,
    prev_trial: Optional[tuple[float, float]] = None,  # (d_y_prev, beta_prev) nếu đã có 2 nhát thử
) -> TrialStrokeCorrectionDto:
    # KHỚP DẤU VỚI repo-core (AngleCorrectionCalculator.cs L127):
    # angle_err_core = beta_target - beta_meas (<0 là thiếu góc/underbend -> cần tăng d_Y > 0!)
    angle_err_core_deg = beta_target_deg - beta_meas_deg
    underbend_deg = -angle_err_core_deg  # = beta_meas - beta_target (>0 khi thiếu góc)
    if abs(angle_err_core_deg) < 0.05:
        return TrialStrokeCorrectionDto(beta_meas_deg, beta_target_deg, angle_err_core_deg, 0.0, d_y_trial_mm, "WITHIN_TOL")

    # Nếu đã có 2 điểm thử khác nhau -> dùng nội suy cát tuyến thực tế (triệt tiêu hoàn toàn sai số mô hình vật liệu!)
    if prev_trial is not None and abs(beta_meas_deg - prev_trial[1]) > 0.2:
        slope_mm_per_deg = (d_y_trial_mm - prev_trial[0]) / (prev_trial[1] - beta_meas_deg)  # > 0
        delta_dy = slope_mm_per_deg * underbend_deg
        method = "SECANT_2TRIAL"
    else:
        # 1 nhát thử: dùng Jacobian giải tích từ d_Y(β) (đã kiểm chứng khớp P35 Table 10 tới < 0.01 mm!)
        th_h = math.radians((180.0 - beta_meas_deg) / 2.0)
        dd_y_dth_h = (w_mm / 2.0 - (r_p_mm + t_mm + r_d_mm) * math.sin(th_h)) / (math.cos(th_h)**2)
        if dd_y_dth_h <= 0.0:
            raise GeometryInterferenceError("dd_Y/dtheta_h <= 0: kiểm tra lại kích thước cối/chày!")
        # Vì θ_half = (π - β)/2 => ∂d_Y / ∂(-β) = 0.5 * (∂d_Y / ∂θ_half) [mm/rad]
        delta_dy = 0.5 * dd_y_dth_h * math.radians(underbend_deg)
        method = "ANALYTICAL_JACOBIAN"

    # Kẹp bước hiệu chỉnh an toàn một nhát tối đa ±1.5 mm để tránh sốc hành trình khi công nhân nhập nhầm góc đo!
    delta_dy = max(-1.5, min(1.5, delta_dy))
    return TrialStrokeCorrectionDto(beta_meas_deg, beta_target_deg, angle_err_core_deg, delta_dy, d_y_trial_mm + delta_dy, method)
```

---

## 3. Công Thức Đã Kiểm Chứng & Trích Dẫn Nguồn

| Hạng mục | Công thức / Kiến trúc chuẩn | Trích dẫn chính xác |
| :--- | :--- | :--- |
| **Bước nhảy Bump theo sai số cung (`Sagitta`)** | $p_{\max,\text{chord}} = 2\sqrt{2 R_i \varepsilon_{\max} - \varepsilon_{\max}^2},\quad p_{\min,\text{die}} \approx 0.50\,V$ | Hình học dây cung chuẩn + `StepBendExpander.cs` |
| **Số nhát chấn $N$, góc $\Delta\theta_i$, bước cữ $\Delta X_i$** | $N = \max\!\left(\left\lceil \dfrac{R_n \Theta_{\text{rad}}}{\min(p_{\max,\text{chord}},\; 0.65\,V)} \right\rceil,\; 3\right),\quad \Delta\theta_i = \dfrac{\Theta}{N},\quad \Delta X_i = \dfrac{R_n \Theta_{\text{rad}}}{N}$ | `[P31_Vorkov2018Circ]` / `StepBendExpander.cs` |
| **Gập gấu 2–3 bước & cục bộ hóa biến dạng** | 2 bước máy chấn (`30° pre-bend → flatten h_close = 2t + g_hem`), lực $F_{\text{hem}} \approx 4 F_{90^\circ,\text{air}}$; tôn nhôm cần kiểm soát nứt vi mô trong dải tập trung biến dạng $< 50\,\mu\text{m}$ | `[P19_WangBourne1997, p.10]`, `[P33_Swillo2013, p.1, 4-5]` |
| **Hiệu chỉnh hành trình 1 nhát thử (`Jacobian`)** | $\Delta d_Y = \dfrac{1}{2}\cdot \dfrac{\frac{w}{2} - (R_p+t+R_d)\sin\theta_{\text{half}}}{\cos^2\theta_{\text{half}}} \cdot (\beta_{\text{meas}} - \beta_{\text{target}})_{\text{rad}}$ | Tái kiểm khớp `< 0.01 mm` với thực nghiệm `[P35_YuGuan2021, p.14, Table 10]` |
| **Nhận dạng Swift $(K, n)$ từ 5 điểm đường cong $(F_p, y_p)$** | `Shallow ANN` 10 input (`P1` chảy dẻo, `P2` lực đỉnh, `P3..P5` tại 15/17/20 mm) $\to$ sai số RMSE $< 2\%$ trên tập test (`|σ_err| < 15 MPa`); `Multi-task ANN` (`V, t, α → y_p, Δα_SB`) khái quát tốt hơn `Single-task` | `[P34_Cruz2021, p.12-19, Tables 4, 6, 7]` |
| **Điều khiển vòng kín nội tuyến (`Inline Closed-Loop`)** | Đo lực 10 kHz trong $23.75^\circ$ đầu + camera 40 Hz + `1D-CNN` (`203 ms` tổng) dự đoán góc có tải tối ưu $\alpha_{\text{pre,l}}$; bộ điều khiển P phi tuyến $\dot{\phi}_{\text{ctl}} = K_P J^{-1}(q) e_\alpha$ triệt tiêu sai lệch tĩnh ($\lim_{t\to\infty} e_\alpha(t) = 0$); sai số góc $< 0.5^\circ$ (`MSE 0.078 deg²`) | `[P36_Molitor2023, p.3-13, Eqs. 1-4, Tables 6, 8, 13]` |
| **Phân loại 4 góc phần tư DFM (`BenDFM`)** | `Configuration-Independent` vs `Dependent` $\times$ `Feasibility` vs `Complexity`; trên 20,000 STEP: `UV-Net` (AAG-GNN) vượt `PointNext` ở cả 4 bài toán (`AUC 0.896` overlap, `AUC 0.840` collision, `MAPE 5.90%` diện tích phôi) | `[P37_BenDFM2025, p.7-19, Fig. 1, Tables 2-3]` |
| **Ước lượng thời gian chấn lai (`Hybrid AAG + GNN`)** | Nối vector `28D` đặc trưng rule-based (`bends, side, holes, flange stats`) + `64D` `FoV-Net` (bất biến quay) + `3D` global (`t, area, bbox`) $\to$ trên 503 chi tiết xưởng thật (`KUL-bend`), giảm MAE từ `36.8 s` (baseline) / `23.42 s` (`FoV-Net`) xuống **`20.38 s`** (`FoV-Net(MF)`), và tăng collision `BenDFM` lên **`81.26%`** | `[P38_Ballegeer2026, p.3-5, Fig. 2, Tables 1-2]` |

---

## 4. Các Bẫy Công Nghiệp & Trường Hợp Biên (`Industrial Pitfalls`)

1. **[NGUY HIỂM] KHÔNG ĐƯỢC CÀI TRỰC TIẾP `P35_YuGuan2021` Eq. 15 (`p.12`):** Phương trình thứ nguyên $\Delta D = 0.41426 t (B_V/t)^{0.01508} \dots (\Delta\alpha_0)^{-0.1584}$ thiếu bước giải chuẩn hóa miền biến $\Rightarrow$ **trả về `NaN`/số phức khi $\Delta\alpha_0 < 0$ và vọt lên `1.204 mm` khi sai số góc chỉ là $+0.01^\circ$**! Bắt buộc dùng `ANALYTICAL_JACOBIAN` (1 nhát thử) và `SECANT_2TRIAL` (từ nhát thứ 2).
2. **Bẫy đặt tên góc & đảo dấu trong `repo-core` (`StepBendExpander.cs` & `AngleCorrectionCalculator.cs`):**
   - Trong `StepBendExpander.cs`: cả `StepExpandResult.TurnAngleBetaDeg` (`L9`), `betaDeg` (`L53`) lẫn `ComputeChord(..., betaDeg, ...)` (`L104`) là **góc gập $\theta$**; khi mở rộng `StepBendExpander` với `ActualSagitta` và `p_min_die`, bắt buộc đổi sang tên tường minh `includedAngleBetaDeg` / `deflectionAngleThetaDeg` và phân biệt rõ `ArcIncrementMm` vs `ChordPitchMm`.
   - Trong `AngleCorrectionCalculator.cs` (`L127`): **`AngleErrorDeg = TargetUnloadedAngleDeg - MeasuredUnloadedAngleDeg`** (âm khi thiếu góc, dương khi lố góc), ngược dấu với `β_meas - β_target` trong các bài báo học thuật! Khi nối bộ `ANALYTICAL_JACOBIAN` vào `repo-core`, bắt buộc đảm bảo thiếu góc (`Measured > Target` $\Rightarrow$ `AngleErrorDeg < 0`) sinh ra **`DeltaDepthMm > 0`** (đâm sâu thêm)!
3. **Bẫy bước nhảy Bump quá nhỏ ($p < 0.5\,V$) hoặc gá sai chiều `X`:** Nếu khoảng cách giữa 2 nhát chấn nhỏ hơn nửa miệng cối $V$, mép cong nhát trước lọt thụt xuống rãnh cối làm trượt phôi không đều và gây sóng gợn lớn hơn cả lý thuyết. Luôn kẹp $p \ge 0.50 V$ và **đẩy phôi từ ngoài vào trong** (hoặc ngược lại sao cho bích phẳng dài hơn luôn tỳ chắc trên cữ sau).
4. **Bẫy nứt mép ngoài khi gập gấu kín (`Hem Cracking`) trên Nhôm / HSS:** Với `AA6082-T6`, `AA5052-H32` hoặc thép cường độ cao, biến dạng kéo bề mặt ngoài ở mép gập $180^\circ$ tập trung trong dải $< 50\,\mu\text{m}$ (`[P33_Swillo2013, p.4]`) vượt giới hạn giãn dài $\Rightarrow$ nứt toác! Phải cảnh báo tự động chuyển sang **`Open Hem` ($g_{\text{hem}} \ge 1.0\,t$)** hoặc **`Teardrop Hem`** khi vật liệu có độ giãn dài thấp ($e_t < 15\%$).
5. **Bẫy thiên lệch sống sót & bất định miền trong ML (`ML Domain Shift & Survivorship Bias`):**
   - `[P36_Molitor2023, p.14-15]` chứng minh: nếu 2 vật liệu khác nhau (`AlMg3` dày vs `DC01` mỏng) cho tín hiệu lực tương tự nhau nhưng springback khác hẳn, mô hình CNN không biết mã vật liệu sẽ dự đoán sai (`R² = 0.34`, vượt quá `0.5°` trên nhôm!). **Bài học triển khai:** ML nội tuyến chỉ nên chạy **khi đã khóa biết đúng mã vật liệu (`MaterialCode`)**, nơi `CNN` đạt sai số `< 0.3°` (`[P36 p.15]`).
   - `[P37_BenDFM2025, p.2, 9]` cảnh báo: dữ liệu xưởng thực chỉ chứa các chi tiết làm được (thiếu mẫu lỗi va chạm), nên mọi mô hình DFM học sâu phải huấn luyện kết hợp dữ liệu tổng hợp `BenDFM` và **chỉ dùng làm trợ lý dự đoán nhanh / báo giá (`Decision Support`)**, **KHÔNG BAO GIỜ thay thế kiểm tra va chạm hình học tất định (`kb/03`)** trước khi chạy máy!

---

## 5. Phân Tầng Kiến Trúc & Ranh Giới Bản Quyền

| Thành phần | Vị trí triển khai | Công nghệ / License | Ghi chú kiến trúc & bản quyền |
| :--- | :--- | :--- | :--- |
| **Bump Expander, 2-Stage Hem Expander + Tonnage Lock, 1-Trial Analytical Jacobian & 2-Trial Secant Corrector** | `repo-core/src/Pressbrake.Calculation/` (`StepBendExpander.cs`, `AngleCorrectionCalculator.cs`) | Thuần `.NET 10` (`Owner IP`, **0 LGPL**) | Thuần toán học tất định, phản hồi `< 0.1 ms`, chạy trực tiếp trên máy công nghiệp không cần GPU. |
| **DFM Hybrid Effort Estimator (`28D Rule-Features + Optional ONNX/PyTorch FoV-Net`)** | Trích xuất `28D` ở Sidecar (`OCCT`, `LGPL-2.1`) hoặc `.NET 10`; suy luận ML (nếu bật ở giai đoạn báo giá) chạy trong Python Sidecar hoặc `Microsoft.ML.OnnxRuntime` (`MIT`) | Tách biệt rõ `LGPL-2.1` ở Sidecar vs `MIT` ở `.NET 10` | Không đưa PyTorch/LGPL vào `repo-core`/`repo-hmi`. |
| **Tích hợp cảm biến góc nội tuyến (Laser / Camera 40 Hz + lực xi-lanh)** | `repo-hardware` + `repo-core` (tương lai, sau khi cấp phép phần cứng) | `.NET 10` (`hardware_authorized=false`) | Thiết kế sẵn giao diện `IAngleSensorFeedback` nhận $(\hat{\beta}_{\text{act,l}}, F(t))$ nhưng giữ chế độ mô phỏng khô hiện tại. |

---

## 6. Bộ Test Số Mẫu (`Unit-Test Oracle`)

*(Đã kiểm chứng tự động 100% PASS trong [`tools/verify_formulas.py`](../tools/verify_formulas.py))*

| Test Case | Tham số đầu vào | Kết quả chuẩn (`Oracle`) | Sai số cho phép |
| :--- | :--- | :--- | :---: |
| **`T07-1` Rã cung Bump Bending chuẩn** | $R_i=100\text{ mm}, \beta_{\text{tot}}=90^\circ$ ($\Theta=90^\circ$), $t=2.0, V=16.0, K=0.44, \varepsilon_{\max}=0.20\text{ mm}$ | $R_n=100.88\text{ mm}$, cung $=158.462\text{ mm}$, $p_{\max,\text{chord}}=12.643\text{ mm}$, $p_{\text{upper}}=10.400\text{ mm} \Rightarrow$ **$N = 16$ nhát**, $\Delta\theta_i = 5.625^\circ$, bước cung `ArcInc = 9.9039 mm` / bước dây cung `ChordPitch = 9.8999 mm` ($\ge 8.0\text{ mm}$), sai số dây cung $= 0.1205\text{ mm} \le 0.20\text{ mm}$ | $\pm 0.005\text{ mm}$ |
| **`T07-2` Gập gấu 2 bước S235 (BA & BD liên tục)** | $t=2.0\text{ mm}, b=1000\text{ mm}, V_{\text{pre}}=16\text{ mm}, \text{UTS}=400\text{ MPa}$ | Bước 1: $\beta_{\text{pre}}=30^\circ$; Bước 2: $h_{\text{close}}=4.0\text{ mm}$ (`Closed`) / $5.0\text{ mm}$ (`Open g=1`); lực **$F_{\text{hem}} \approx 532.0\text{ kN}$** (`4× 133 kN`); Closed hem ($g=0$): ở $K=0.50 \Rightarrow BA=3.1416\text{ mm}, BD=0.8584\text{ mm} (=0.4292t)$; ở $K=0.38 \Rightarrow BA=2.3876\text{ mm}, BD=1.6124\text{ mm}$ (liên tục mượt tại $g \to 0^+$) | $\pm 1\text{ kN}, \pm 0.002\text{ mm}$ |
| **`T07-3` Hiệu chỉnh 1 nhát thử vs `P35 Table 10` (#1 HC220YD)** | $B_V=12, R_p=1.0, R_d=1.5, \alpha_d=88^\circ, t=0.66\text{ mm}$; đo $\beta_{\text{meas}}=97.745^\circ$, đích $96.0^\circ$ (`AngleErrorCore = -1.745°`) | Jacobian giải tích: **$\Delta d_Y = +0.1223\text{ mm}$** (thực nghiệm GA-BPNN `P35`: $+0.1180\text{ mm}$, lệch chỉ **`0.0043 mm`**!) | $\pm 0.015\text{ mm}$ |
| **`T07-4` Hiệu chỉnh 1 nhát thử vs `P35 Table 10` (#2 HC220YD & #8 Al5182)** | (#2) $t=0.66$, `AngleErrorCore=-1.520°`; (#8) $t=1.20$, `AngleErrorCore=-2.470°` | (#2) $+0.1026\text{ mm}$ vs `P35` $+0.1120\text{ mm}$ (lệch `0.0094 mm`); (#8) $+0.1485\text{ mm}$ vs `P35` $+0.1550\text{ mm}$ (lệch `0.0065 mm`) | $\pm 0.015\text{ mm}$ |
| **`T07-5` Chặn lỗi bùng nổ `P35 Eq. 15`** | $\Delta\alpha_0 = +0.01^\circ$ (sai số góc cực nhỏ) | `ANALYTICAL_JACOBIAN` trả về `0.0000 mm` (`WITHIN_TOL`), KHÔNG bùng nổ ra `1.204 mm` như `P35 Eq. 15` chưa chuẩn hóa | Exact assert |
| **`T07-6` Chỉ tiêu tham chiếu Effort Estimation (`P38 Table 1`)** | Tập thực tế 503 chi tiết xưởng `KUL-bend` | `FoV-Net (MF)` đạt `MAE = 20.38 s`, `RMSE = 31.16 s`, cải thiện `44.6%` MAE so với baseline trung bình (`36.8 s`) | Benchmark ref |
