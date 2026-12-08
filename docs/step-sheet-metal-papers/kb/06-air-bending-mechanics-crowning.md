# 06 — Cơ Học Chấn Tự Do (`Air Bending`), Mô Hình 3 Vùng De Vin, Circular Vorkov, Chiều Sâu `Y`, Lực Chấn, `Springback` & Bù Võng `Crowning`

**Chặng áp dụng:** `CNC-U6` (Tính toán chiều sâu xuống chày trục `Y1/Y2`, dự đoán đàn hồi ngược `Springback`, kiểm tra tải trọng dao/máy `Tonnage`, và bù võng bàn máy trục `V` `Crowning`).  
**Tài liệu gốc đã đọc sâu (7 bài chính + 4 bài liên kết chéo):**  
`P26_DeVin1996`, `P27_Wang2005` *(tóm tắt 1 trang JSME)*, `P28_Alhammadi2018`, `P29_Domitner2018`, `P30_Zhang2018`, `P31_Vorkov2018Circ`, `P32_Vorkov2018Reg` *(+ liên kết chéo `P21_Duflou2005SotA`, `P34_Cruz2021`, `P35_YuGuan2021`, `P36_Molitor2023`)*.  
**Quy ước chung:** Tuân thủ tuyệt đối [`00-notation-and-frames.md`](./00-notation-and-frames.md). **`hardware_authorized=false`** (chỉ chạy tính toán/mô phỏng khô).

---

## 1. Đầu Vào / Đầu Ra & Cấu Trúc Dữ Liệu

### 1.1. Đầu vào (`Input`)
- Thông số hình học phôi & dụng cụ: $t$ (`mm`), $b$ (`mm`), góc đích sau springback $\beta_{\text{target}} \in (0^\circ, 180^\circ)$, miệng cối danh nghĩa $V \equiv w_0$ (`mm`), bán kính vai cối $R_d$ (`mm`), góc cối $\alpha_d$ (`deg`), bán kính mũi chày $R_p$ (`mm`), hệ số ma sát $\mu$ (`0.20` mặc định, `0.30` cho thép nhám/HSS `[P31 p.7]`).
- Thông số vật liệu (`MaterialConstitutiveModel`):
  - **Nhanh (công thức xưởng `repo-core`):** $\sigma_{\text{UTS}}$, $E$, $\nu$, $\sigma_y$.
  - **Đầy đủ (Vorkov/De Vin Swift & Aerens):** $E$, $E_{\text{sec}}$ (mô-đun cát tuyến ổn định sau biến dạng dẻo), $\nu$, $K_S, n_S, \varepsilon_{0S}$ (Swift) hoặc $K_A, n_A, \varepsilon_{0A}, \sigma_{el}, \varepsilon_{el}$ (Aerens cho HSS Strenx 700/1300 `[P31 Tables 1-4 p.5-6]`).
- Thông số chuẩn máy (`MachineDatumSpec` & `CrowningCalibrationSpec`): khớp `DatumAndBendCalculator.cs` (`Y0Mm, D0Mm, Sign, LeftDatum/RightDatum`) và `MachineKinematicsCalculator.cs` (`GainMmPerTonPerM, ComplianceMmPerTon, MaxCapMm, FeedbackMode`).

### 1.2. Cấu trúc Dữ liệu Cốt lõi (`Data Structures`)

```csharp
// Khớp trực tiếp với repo-core/src/Pressbrake.Calculation/{DatumAndBendCalculator,AirBendingForceEstimator,MachineKinematicsCalculator}.cs
public sealed record MaterialSwiftSpec(
    string MaterialCode,         // "S235JR" | "AISI304" | "AISI316L" | "STRENX700MC" | "STRENX1300"
    double ElasticModulusMPa,    // E [MPa]
    double SecantModulusMPa,     // E_sec [MPa] (giảm 8-35% sau biến dạng dẻo [P31 Table 1])
    double PoissonRatio,         // ν (~0.30)
    double YieldStrengthMPa,     // σ_y [MPa]
    double UtsMPa,               // σ_UTS [MPa]
    double SwiftKMPa,            // K_S [MPa]
    double SwiftN,               // n_S [-]
    double SwiftEps0,            // ε_0S [-]
    double FrictionCoeffMu       // μ (0.20 thường, 0.30 HSS/nhám)
);

public sealed record AirBendingPhysicsResult(
    string Regime,               // "SMALL_RADIUS_3PT" (Rp/V <= 0.25) | "LARGE_RADIUS_4PT" (Rp/V > 0.25) [P31, P32]
    double ShoulderSpanWMm,      // w = w0 + 2*Rd*tan(45° - α_d/4)
    double LoadedAngleBetaDeg,   // β_load = β_target - Δβ
    double PredictedSpringbackDeg, // Δβ [deg]
    double PunchDepthMm,         // d_Y >= 0 (tính từ mặt trên tôn phẳng trên vai cối)
    double MachineY1Mm,          // Y_machine = Y0 + Sign * (d_Y - D0)
    double MachineY2Mm,
    double AngleSensitivityDegPerMm, // |∂β/∂d_Y| [deg/mm] -> cảnh báo độ nhạy điều chỉnh
    double ForceVorkovKn,        // F_b có ma sát [kN] (bảo thủ an toàn)
    double ForceShopEstimateKn,  // F_shop = 1.33*UTS*b*t^2/V [kN] (repo-core)
    double LoadPerMeterKnPerM,   // F_b / (b/1000) -> khóa liên động quá tải dao!
    double CrowningTargetMm,     // V_crown [mm]
    double BeamDeflectionMaxMm,  // δ_max [mm]
    IReadOnlyList<string> SafetyWarnings // ví dụ V/t < 6, V/t > 12, overload, bottoming risk
);
```

---

## 2. Thuật Toán & Pseudocode Cài Đặt

### 2.1. Bộ Giải Cơ Học Air-Bending Vòng Lặp Điểm Bất Động (`Vorkov Circular + De Vin E'-Drop + Crowning`)

```python
def solve_air_bending_physics(req: BendCalcRequest, mat: MaterialSwiftSpec, datum: DatumSpec, machine: MachineSpec) -> AirBendingPhysicsResult:
    warnings = []
    # BƯỚC 1: Kiểm tra vùng công nghệ an toàn V/t [P34 p.6-7, AirBendingForceEstimator.cs]
    vt_ratio = req.v_opening_mm / req.thickness_mm
    if vt_ratio < 6.0:
        warnings.append(f"VT_TOO_SMALL ({vt_ratio:.2f} < 6): nguy cơ hằn lún mũi chày / nứt tôn / quá tải dao [P34 p.7]")
    elif vt_ratio > 12.0:
        warnings.append(f"VT_TOO_LARGE ({vt_ratio:.2f} > 12): đàn hồi ngược lớn & kém chính xác [P34 p.7]")

    # Nhận diện chế độ uốn 3 điểm (nhỏ) vs 4 điểm Multi-Breakage (bán kính lớn) [P31 p.1, P32 p.1-2]
    regime = "LARGE_RADIUS_4PT" if (req.punch_radius_mm / req.v_opening_mm) > 0.25 else "SMALL_RADIUS_3PT"

    # BƯỚC 2: Tính khoảng cách tâm vai cối w [P31 Eq. 3 p.3] & bán kính trục trung hòa R_A
    w = req.v_opening_mm + 2.0 * req.die_radius_mm * math.tan(math.radians(45.0 - req.die_angle_deg / 4.0))
    r_a = req.punch_radius_mm + req.thickness_mm / 2.0
    eps_b = req.thickness_mm / (2.0 * r_a)

    # BƯỚC 3: Tính mô-men đơn vị σ_A* [MPa] theo quy luật hóa bền Swift biến dạng phẳng [P31 Eq. 15 p.4]
    c_ps = (2.0 / math.sqrt(3.0)) ** (mat.swift_n + 1.0)
    sigma_a = c_ps * (mat.swift_k / (2.0 * eps_b**2)) * (
        ((eps_b + mat.swift_eps0)**(mat.swift_n + 2) - mat.swift_eps0**(mat.swift_n + 2)) / (mat.swift_n + 2)
        - mat.swift_eps0 * ((eps_b + mat.swift_eps0)**(mat.swift_n + 1) - mat.swift_eps0**(mat.swift_n + 1)) / (mat.swift_n + 1)
    )
    e_prime = mat.e_mpa / (1.0 - mat.nu**2)
    e_sec_prime = mat.e_sec_mpa / (1.0 - mat.nu**2)

    # BƯỚC 4: Vòng lặp điểm bất động giải β_load sao cho β_load + Δβ(β_load) = β_target (hội tụ < 6 bước)
    beta_load = req.target_angle_beta_deg
    for _ in range(20):
        th_h = math.radians((180.0 - beta_load) / 2.0)           # θ_half [rad]
        l_a = th_h * r_a                                          # [P31 Eq. 1]
        l_d = w / (2.0 * math.cos(th_h)) - (req.die_radius_mm + req.thickness_mm / 2.0 + r_a) * math.tan(th_h)  # [P31 Eq. 2]
        if l_d <= 0.0:
            raise GeometryInterferenceError("l_d <= 0: mũi chày quá lớn so với miệng cối tại góc này!")
        delta_beta_deg = math.degrees((12.0 * sigma_a / req.thickness_mm) * (2.0 * l_a / e_sec_prime + l_d / e_prime))  # [P31 Eq. 28]
        next_beta = req.target_angle_beta_deg - delta_beta_deg
        if abs(next_beta - beta_load) < 1e-6:
            beta_load = next_beta
            break
        beta_load = next_beta

    # Kiểm tra cả 2 ràng buộc góc chày VÀ góc cối (tránh kẹp thành chày & tránh đụng đáy/bottoming cối!)
    if req.punch_angle_deg >= beta_load:
        warnings.append(f"PUNCH_ANGLE_COLLISION: α_p={req.punch_angle_deg}° >= β_load={beta_load:.2f}°")
    if req.die_angle_deg >= beta_load:
        warnings.append(f"DIE_BOTTOMING_INTERLOCK: α_d={req.die_angle_deg}° >= β_load={beta_load:.2f}° (tôn chạm thành cối → bottoming/coining, lực vọt 3-5x; bắt buộc đổi cối góc nhỏ hơn như 85°/86°/30°!)")

    # BƯỚC 5: Tính chiều sâu chày d_Y (DẤU TRỪ ĐÃ KIỂM CHỨNG!) & độ nhạy |∂β/∂d_Y|
    th_h = math.radians((180.0 - beta_load) / 2.0)
    d_y = (w / 2.0) * math.tan(th_h) - (req.punch_radius_mm + req.thickness_mm + req.die_radius_mm) * (1.0 / math.cos(th_h) - 1.0)
    dd_y_dth_h = (w / 2.0 - (req.punch_radius_mm + req.thickness_mm + req.die_radius_mm) * math.sin(th_h)) / (math.cos(th_h)**2)
    if dd_y_dth_h <= 0.0:
        raise GeometryInterferenceError("dd_Y/dtheta_h <= 0: không hợp lệ hình học tại góc/bán kính này!")
    sensitivity_deg_per_mm = math.degrees(2.0 / dd_y_dth_h)

    # BƯỚC 6: Tính lực chấn tại BDC F_b(β_load) VÀ lực đỉnh toàn hành trình F_peak [P31 Eq. 25]
    # LƯU Ý AN TOÀN: Với góc nhọn (β_load < 90°), lực cực đại xảy ra giữa hành trình (~120°-140°), có thể gấp 3-5x lực tại BDC!
    f_b_bdc_kn = eval_vorkov_force_kn(beta_load, w, req, mat, sigma_a)
    f_b_peak_kn = max(
        eval_vorkov_force_kn(b_scan, w, req, mat, sigma_a)
        for b_scan in linspace_inclusive(beta_load, min(170.0, max(beta_load, 165.0)), step_deg=1.0)
    )
    f_shop_kn = (1.33 * mat.uts_mpa * req.bend_length_mm * (req.thickness_mm**2) / req.v_opening_mm) / 1000.0
    # Bảo thủ an toàn: dùng max(F_peak, F_shop) cho khóa liên động quá tải dao/máy; dùng F_b(BDC) cho bù võng tại góc đích!
    f_guard_kn = max(f_b_peak_kn, f_shop_kn)
    load_kn_per_m = f_guard_kn / (req.bend_length_mm / 1000.0)
    if load_kn_per_m > req.tool_max_load_kn_per_m or f_guard_kn > machine.max_tonnage_kn:
        warnings.append("TONNAGE_OVERLOAD_LOCK: vượt tải trọng cho phép của dao hoặc máy chấn!")

    # BƯỚC 7: Ánh xạ Datum Y1/Y2 + Tính bù võng Crowning [MachineKinematicsCalculator.cs]
    y1 = datum.y0_left + datum.sign * (d_y - datum.d0_left)
    y2 = datum.y0_right + datum.sign * (d_y - datum.d0_right)
    # Bù độ võng khung chữ C khi không có thước quang [MachineKinematicsCalculator.ComputeNoScaleDeflectionMm]:
    if machine.feedback_mode != "WithLinearScale":
        d_frame = min(machine.no_scale_cap_mm, (f_b_bdc_kn / 9.80665) * machine.compliance_mm_per_ton)
        y1 += datum.sign * d_frame
        y2 += datum.sign * d_frame
    ton_per_m = (f_b_bdc_kn / 9.80665) / (req.bend_length_mm / 1000.0)
    v_crown = round(ton_per_m * machine.crowning_gain_mm_per_ton_m, 4)
    delta_max = (f_b_bdc_kn * 1000.0 / (48.0 * machine.ei_eq_nmm2)) * (machine.cyl_span_lc**3 - 0.5*machine.cyl_span_lc*req.bend_length_mm**2 + req.bend_length_mm**3 / 8.0)

    return pack_physics_result(...)
```

---

## 3. Công Thức Đã Kiểm Chứng & Trích Dẫn Nguồn

| Đại lượng | Công thức đã kiểm chứng thứ nguyên | Trích dẫn chính xác |
| :--- | :--- | :--- |
| **Khoảng cách tâm 2 vai cối $w$** | $w = w_0 + 2 R_d \tan\!\left(45^\circ - \dfrac{\alpha_d}{4}\right)$ | `[P31_Vorkov2018Circ, p.3, Eq. 3]`, `[P32_Vorkov2018Reg, p.5, Eq. 4]` |
| **Đoạn cong $l_a$ & đoạn thẳng $l_d$** | $R_A = R_p + \dfrac{t}{2},\; l_a = \theta_{\text{half}} R_A,\; l_d = \dfrac{w}{2\cos\theta_{\text{half}}} - \left(R_d + \dfrac{t}{2} + R_A\right)\tan\theta_{\text{half}}$ | `[P31_Vorkov2018Circ, p.2, Eqs. 1-2]` |
| **Chiều sâu xuống chày $d_Y$ (RP chính xác)** | $d_Y = \dfrac{w}{2}\tan\theta_{\text{half}} - (R_p + t + R_d)\left(\dfrac{1}{\cos\theta_{\text{half}}} - 1\right) \equiv \left(\dfrac{w}{2} - (R_p+t+R_d)\sin\theta_{\text{half}}\right)\tan\theta_{\text{half}} + (R_p+t+R_d)(1-\cos\theta_{\text{half}})$ | Khớp `[P26_DeVin1996, p.4-6, Table 2]` ($Z/Z_{rp}\in[0.94,0.99]$) & `[P35_YuGuan2021, p.8, Table 5]` |
| **Độ nhạy góc theo hành trình chày** | $\left\|\dfrac{\partial \beta}{\partial d_Y}\right\| = \dfrac{2 \cos^2\theta_{\text{half}}}{\frac{w}{2} - (R_p + t + R_d)\sin\theta_{\text{half}}}\text{ [rad/mm]}$ *(bội số $\sim 9\text{–}12^\circ/\text{mm}$ ở $V=16\text{ mm}, 90^\circ$)* | `[P21_Duflou2005SotA, p.5]` (`8.98°/mm`), đạo hàm tường minh $d_Y(\beta)$ |
| **Mô-men đơn vị Swift (`Eq. 15` & `16`)** | $\sigma_A^* = \left(\dfrac{2}{\sqrt{3}}\right)^{n_S+1} \dfrac{K_S}{2\varepsilon_b^2}\left[\dfrac{(\varepsilon_b+\varepsilon_{0S})^{n_S+2}-\varepsilon_{0S}^{n_S+2}}{n_S+2} - \varepsilon_{0S}\dfrac{(\varepsilon_b+\varepsilon_{0S})^{n_S+1}-\varepsilon_{0S}^{n_S+1}}{n_S+1}\right]$ | `[P31_Vorkov2018Circ, p.4, Eqs. 15-17]` |
| **Lực chấn tự do có ma sát $F_b$** | $M_A = \sigma_A^* b t^2,\quad F_n = \dfrac{M_A}{l_d + \mu t/2},\quad F_b = 2 F_n \cos\theta_{\text{half}}\,(1 + \mu\tan\theta_{\text{half}})$ | `[P31_Vorkov2018Circ, p.5, Eqs. 20-25]` (515 mẫu thực nghiệm) |
| **Lực chấn nhanh chuẩn xưởng (`repo-core`)** | $F_{\text{shop}} = \dfrac{1.33 \cdot \sigma_{\text{UTS}} \cdot b \cdot t^2}{V}$ (`AirBendingForceEstimator.cs`) | `[P22_AlvaGupta2001, p.2]`, `[P32_Vorkov2018Reg, p.4, Eq. 2]` |
| **Springback $\Delta\beta$ (có $E'_{\text{sec}}$)** | $\Delta\beta\text{ [rad]} = \dfrac{12\,\sigma_A^*}{t}\left(\dfrac{2\,l_a}{E'_{\text{sec}}} + \dfrac{l_d}{E'}\right),\quad E' = \dfrac{E}{1-\nu^2},\; E'_{\text{sec}} = \dfrac{E_{\text{sec}}}{1-\nu^2}$ | `[P31_Vorkov2018Circ, p.6, Eqs. 26-28]` |
| **Suy giảm $E'$ 16% trong mô hình 3 vùng** | $E'I = [E'I]_1 + [E'I]_2 + [E'I]_3$ với $y^* = \min(t/2,\; (0.07+\varepsilon_{ep})R_m)$, $E'$ giảm tuyến tính tới $0.84 E'_0$ | `[P26_DeVin1996, p.3, Eqs. 10-19 & Fig. 4]` |
| **Miệng cối hiệu dụng uốn 4 điểm HSS** | $w_{\text{ef}} = w - R_d \sin\!\left(\dfrac{180^\circ-\beta}{2}\right) - R_p \sin\!\left(\dfrac{l_{cp}}{R_p}\right)$ *(khi $R_p/w_0 > 1/4$; **CHÚ Ý ĐƠN VỊ:** $\frac{180^\circ-\beta}{2}$ tính bằng **`deg`**, còn $\frac{l_{cp}}{R_p}$ là **`rad`**!)* | `[P32_Vorkov2018Reg, p.4-5, Eqs. 1, 3, 5]` |
| **Độ võng dầm giữa & Bù võng `Crowning`** | $\delta_{\max} = \dfrac{F_b}{48 E I_{\text{eq}}}\left(L_c^3 - \dfrac{L_c b^2}{2} + \dfrac{b^3}{8}\right)$; $V_{\text{crown}} = \text{round}\!\left(\dfrac{F_b/9.80665}{b/1000}\cdot K_{\text{gain}}, 4\right)$ | `MachineKinematicsCalculator.cs` + lý thuyết dầm Euler-Bernoulli |
| **Tấm có gân hàng không (ORM → SPM)** | Quy đổi $(\sigma_s, K, n)$ tương đương theo 3 nguyên lý (cùng điểm chảy, cùng ứng suất đỉnh, cùng bán kính sau springback) | `[P30_Zhang2018, p.9, Eqs. 21-24]` *(lỗi in `Eq. 4`: dùng $t_s = \rho\sigma_s/E$)* |

---

## 4. Các Bẫy Công Nghiệp & Trường Hợp Biên (`Industrial Pitfalls`)

1. **[NGUY HIỂM PHÁ MÁY] Lỗi in dấu `+` trong `P34_Cruz2021` Eq. 2 (`p.6`):** Như đã chứng minh bằng số trong `tools/verify_formulas.py`, công thức $Y_{JBP}$ in trong `P34` viết dấu `+` thay vì dấu `-` (lưu ý thêm: `V` trong `P34 Table 5 p.17` là khoảng tâm vai $w$, còn $V_{\text{nom}}$ mới là miệng danh nghĩa $w_0$). Tại $w=16, t=2, R_p=R_d=2, 90^\circ$, dấu `+` cho $10.485\text{ mm}$ thay vì $5.515\text{ mm}$ (**lệch $+4.971\text{ mm}$**, tại $w=17.76\text{ mm}$ cũng lệch đúng $+4.971\text{ mm}$: $11.366$ vs $6.395\text{ mm}$ — **đâm nát cối ngay lập tức!**).
2. **[NGUY HIỂM QUÁ TẢI / BOTTOMING] Thiếu kiểm tra góc cối $\alpha_d < \beta_{\text{load}}$ & lực đỉnh giữa hành trình $F_{\text{peak}}$:**
   - Với `S235 t=2, V=16, 90°`, góc có tải sau bù springback là $\beta_{\text{load}} = 87.34^\circ$: nếu lắp **cối $88^\circ$** sẽ bị **đụng thành cối (`bottoming`)** trước khi đạt góc overbend (lực tăng đột biến 3–5×)! Air bending $90^\circ$ bắt buộc dùng cối $\alpha_d \le 85^\circ\text{–}86^\circ$.
   - Với **góc chấn nhọn** ($\beta_{\text{load}} = 35^\circ$, cối $30^\circ$), lực tại BDC chỉ còn `37.80 kN` do cánh tay đòn $l_d$ mở dài và $\cos\theta_{\text{half}}$ nhỏ, nhưng **lực đỉnh giữa hành trình** (quanh $\beta \approx 135^\circ$) đạt **`146.17 kN` (gấp 3.87× lực BDC!)**. Khóa liên động tải dao/máy bắt buộc dùng $F_{\text{peak}} = \max_{\beta \in [\beta_{\text{load}}, 170^\circ]} F_b(\beta)$!
   - Khi gọi trực tiếp mô hình Vorkov ở góc rất tù (ví dụ $\beta_{\text{load}} = 175^\circ$ trên HSS có $\Delta\beta = 6.5^\circ \Rightarrow \beta' = 181.5^\circ \ge 180^\circ$): tấm đàn hồi hoàn toàn về phẳng, bắt buộc chặn điều kiện $\theta'_{\text{half}} > 0$ trước `Eqs. 29-30` để tránh chia cho `0` hoặc bán kính $R_{BA} < 0$.
3. **Bẫy bỏ qua suy giảm mô-đun Young $E' \to E'_{\text{sec}}$ & ngoại suy mẫu kéo trên HSS:** Dùng $E$ danh nghĩa ($210\text{ GPa}$) thay vì $E_{\text{sec}}$ ($162\text{ GPa}$ với St-37, giảm `10–26%`) luôn làm **dự đoán thiếu springback** (`[P26_DeVin1996, p.4]`, `[P31_Vorkov2018Circ, p.6]`). Với HSS (`Strenx 700/1300`), phép thử kéo chỉ đạt $\varepsilon \approx 4\%$ trong khi uốn đạt $28\%$ nên `[P31 p.5]` khuyến cáo dùng bảng đo trực tiếp mô-men đơn vị (`Tables 3–4`) thay vì ngoại suy `Table 1`. Ngoài ra biến thiên chiều dày tôn (DIN 1541 cho phép $\pm 0.15\text{ mm}$ trên tôn `1.5 mm` `[P21 p.6]`) luôn để lại sai số $\sim 0.9\text{–}1.0^\circ \Rightarrow$ **bắt buộc kết hợp hiệu chỉnh 1 nhát thử ở `kb/07`!**
4. **Bẫy chuyển từ uốn 3 điểm sang uốn 4 điểm (`Multi-Breakage` khi $R_p / V > 1/4$):** Khi chấn bán kính lớn trên HSS (Strenx 700/1300), tấm tôn tách khỏi đỉnh chày và tiếp xúc tại 2 điểm đối xứng cách tâm $l_c = \theta_{\text{half}} R_p$, khiến **lực chấn thực tế tăng mạnh theo góc chấn** thay vì hằng số như công thức $1.33\,\sigma_{\text{UTS}} b t^2/V$ (`[P32_Vorkov2018Reg, p.5, Figs. 9-10]` — công thức $K=1.5$ dự đoán thiếu tới **40–50%** ở góc $90^\circ$!).
5. **Bẫy thời gian giữ tải tại điểm chết dưới (`BDC Dwell Time`):** `[P28_Alhammadi2018, p.8]` *(trang in 7 — lưu ý thí nghiệm phòng lab giữ tải dài `0, 5, 10, 15 phút`)* và `[P29_Domitner2018, Table 2, p.4]` *(chu kỳ công nghiệp chuẩn giữ tải `0.5 s` tại BDC)* cùng `[P21_Duflou2005SotA, p.6]` cho thấy giữ tải ổn định tại BDC giúp giảm dao động springback. Cần duy trì `DwellTimeSec` đồng nhất giữa nhát chấn thử và loạt sản xuất!
6. **Bẫy hằn vết chấn (`Bending Marks`) trên tôn mỹ thuật / Inox bóng:** `[P29_Domitner2018, p.4-6]` (TRUMPF + TU Graz) chứng minh vai cối thép cứng ($\mu = 0.30$) gây đỉnh áp suất tiếp xúc gấp **5×** lót nhựa kỹ thuật ($E = 3.24\text{–}4.08\text{ GPa}$), làm bẹt đỉnh nhám $10\,\mu\text{m}$ thành 2 đường hằn dài. Khi gia công tôn thẩm mỹ, phải cho phép người dùng đánh dấu `UseUrethaneFilm / PolymerInsert` (cộng bù chiều dày phim bảo vệ `0.4–0.8 mm` vào $t_{\text{eff}}$ khi tính `d_Y`!).
7. **Ghi chú trung thực về `P27_Wang2005`:** Tệp PDF trong kho là bản tóm tắt 1 trang hội nghị JSME (`PLF-18`, trang 40) trình bày ý tưởng đo góc có tải/không tải tăng dần để nhận dạng vật liệu trực tuyến; không chứa phương trình đóng (bản bài báo đầy đủ nằm ở DOI đóng phí `10.1016/j.manpro.2007.09.001`).

---

## 5. Phân Tầng Kiến Trúc & Ranh Giới Bản Quyền

| Thành phần | Vị trí triển khai | Công nghệ / License | Ghi chú an toàn & bản quyền |
| :--- | :--- | :--- | :--- |
| **Vorkov Circular Model, De Vin $E'$-Drop, Fixed-Point Springback Solver, Force/Tonnage Interlock, Beam Deflection & Crowning** | `repo-core/src/Pressbrake.Calculation/` (mở rộng `DatumAndBendCalculator.cs`, `AirBendingForceEstimator.cs`, `MachineKinematicsCalculator.cs`) | Thuần `.NET 10` (`Owner IP`, **0 `LGPL-2.1`**) | 100% đại số & lượng giác thuần, tốc độ `< 0.05 ms`/nhát chấn, tách biệt tuyệt đối với Python Sidecar `127.0.0.1:8000` (`OCCT/pythonocc LGPL-2.1`), bảo mật thuật toán lõi trong Owner IP. |
| **Bảng thông số vật liệu (`St-37, S235, SS304/316L, Al5052/6082, Strenx 700/1300`)** | `repo-core` cấu hình JSON / SQLite | `.NET 10` | Có thể cập nhật hệ số sau hiệu chuẩn xưởng mà không cần biên dịch lại code. |
| **Tầng phát lệnh trục `Y1/Y2/V` ra PLC/Servo** | `repo-hardware` | `.NET 10` | **`hardware_authorized=false`:** Khóa tuyệt đối không gửi lệnh máy thật khi chưa có kiểm thử hiện trường và xác nhận khóa liên động quá tải. |

---

## 6. Bộ Test Số Mẫu (`Unit-Test Oracle`)

*(Đã kiểm chứng tự động 100% PASS trong [`tools/verify_formulas.py`](../tools/verify_formulas.py))*

| Test Case | Tham số đầu vào | Kết quả chuẩn (`Oracle`) | Sai số cho phép |
| :--- | :--- | :--- | :---: |
| **`T06-1` Benchmark chuẩn S235 Air-Bending hợp lệ (`α_d=85°`)** | $t=2.0\text{ mm}, V=16.0\text{ mm}, R_d=2.0, \alpha_d=85^\circ, R_p=2.0, b=1000\text{ mm}, \beta_{\text{target}}=90^\circ, \mu=0.20$ (`St-37 P31 Table 1`: `E=220, E_sec=162 GPa, K_S=659, n_S=0.220, e0=0.021, UTS=400`) | $w = 17.7600\text{ mm}$; $\sigma_A^* = 142.18\text{ MPa}$; **$F_b(\text{BDC}) = 140.22\text{ kN}$** (`14.30 t/m`), **$F_{\text{peak}}(\text{stroke}) = 157.27\text{ kN}$** (`16.04 t/m`) vs $F_{\text{shop}} = 133.00\text{ kN}$; **$\Delta\beta = 2.661^\circ$** $\Rightarrow \beta_{\text{load}} = 87.339^\circ > \alpha_d = 85^\circ$ (`AIR_BEND_OK`); **$d_Y(90^\circ)=6.3947\text{ mm}$**, **$d_Y(\beta_{\text{load}})=6.6130\text{ mm}$**; độ nhạy **$12.034^\circ/\text{mm}$**; $v_{\text{Vorkov}}=-3.3257\text{ mm}$ | $F_b \pm 0.5\text{ kN}$, $\Delta\beta \pm 0.02^\circ$, $d_Y \pm 0.005\text{ mm}$ |
| **`T06-2` Ánh xạ Datum `Y_machine` & Khóa Bottoming cối $88^\circ$** | (a) `T06-1` (`α_d=85°`, `Y0=120.0, D0=0, Sign=-1`); (b) cùng bài nhưng dùng cối `α_d=88°` | (a) $Y_{\text{machine}} = 113.3870\text{ mm}$; (b) $\beta_{\text{load}} = 87.348^\circ < \alpha_d = 88^\circ \Rightarrow$ kích hoạt **`DIE_BOTTOMING_INTERLOCK`** | $\pm 0.001\text{ mm}$ & Exact flag |
| **`T06-3` Độ võng dầm & `Crowning`** | `T06-1` (`F_b=140.22 kN`) với `gain=0.015 mm/(t/m)`, $L_c=2600\text{ mm}, EI_{\text{eq}}=2.5\times 10^{14}\text{ N}\cdot\text{mm}^2$ | $V_{\text{crown}} = 0.2145\text{ mm}$; $\delta_{\max} = 0.1916\text{ mm}$ (lỗi võng góc giữa dầm nếu không bù $\approx 2.31^\circ$) | $\pm 0.001\text{ mm}$ |
| **`T06-4` HSS bán kính lớn (`P31 Fig. 22`) & Biên khắc nghiệt** | (a) Strenx 700 MC (`t=4, w0=60, Rp=30, α_d=86°, 90°`); (b) Góc nhọn `S235 β=35°, α_d=30°, Rp=1`; (c) Góc tù `Strenx 700 β_load=175°` | (a) $F_b = 997.5\text{ kN/m}, \Delta\beta = 11.86^\circ$; (b) $F_b(\text{BDC}) = 37.80\text{ kN}$ nhưng **$F_{\text{peak}} = 146.17\text{ kN}$ (`3.87×` BDC!)**; (c) $\beta' = 181.49^\circ \ge 180^\circ \Rightarrow$ chặn `ELASTIC_ONLY_UNLOAD` (không trả $R_{BA} < 0$) | $\pm 5\text{ kN/m}$, Exact guard |
| **`T06-5` Suy giảm độ cứng 16% `De Vin 1996`** | $t=2.0\text{ mm}, R_m=4.0\text{ mm}, \varepsilon_{ep}=0.0015$ (`[P26 Eqs. 14-19]`) | Tỉ số $E'I_{\text{eff}} / E'I_{\text{const}} = 0.8410 \in [0.84, 1.00]$ | $\pm 0.001$ |
| **`T06-6` Bằng chứng chặn lỗi dấu `P34 Eq. 2`** | `P34 Table 5` dùng $V_{\text{P34}} \equiv w = 16.0\text{ mm}$, $t=2, R_p=2, R_d=2, \beta=90^\circ$ (tương tự ở $w=17.76\text{ mm}$) | Đúng (`-`): $5.515\text{ mm}$ (ở $w=17.76$: $6.395\text{ mm}$); Sai (`+` trong P34): $10.485\text{ mm}$ ($11.366\text{ mm}$) — lệch đúng **`+4.971 mm`**! | Exact assert |
