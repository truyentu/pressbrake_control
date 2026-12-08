# 00 — Quy Ước Toán Học, Ký Hiệu Chuẩn & Hệ Tọa Độ Máy Chấn CNC (`Unified Notation & Coordinate Frames`)

**Phạm vi:** Tài liệu chuẩn hóa ký hiệu duy nhất cho toàn bộ Kho Tri Thức Kỹ Thuật (`kb/01..07-*.md`), tầng tính toán `.NET 10` (`repo-core`, `repo-contracts`, `repo-hmi`) và Python Geometry Sidecar (`127.0.0.1:8000`).  
**Mục tiêu an toàn (`industrial-domain-safety`):** Triệt tiêu hoàn toàn lỗi nhầm lẫn **góc trong vs góc gập**, **dấu cộng/trừ của `BA`/`BD`/`v_DIN`**, **chiều trục `Y`/`X`/`Z`/`R`/`V`**, và các lỗi in ấn/quy ước khác biệt giữa 38 bài báo nguồn.

---

## 1. Hệ Đơn Vị Chuẩn (Canonical Engineering Units)

| Đại lượng | Đơn vị chuẩn nội bộ (`repo-core` / Sidecar) | Quy đổi cần cảnh giác khi đọc STEP / bài báo |
| :--- | :---: | :--- |
| Chiều dài, chiều dày, bán kính, tọa độ trục | `mm` | STEP có thể xuất `INCH` ($\times 25.4$) hoặc `METRE` ($\times 1000$); luôn chuẩn hóa sang `mm` ngay tại `STEPCAFControl_Reader`. |
| Góc trong giao tiếp UI / DTO / JSON | `deg` (`°`) | Công thức lượng giác & tích phân độ cong luôn đổi sang **`rad`** ($\text{rad} = \text{deg} \cdot \pi/180$). |
| Ứng suất, mô-đun Young ($E, \sigma_y, \sigma_{\text{UTS}}, K_S$) | `MPa` (`N/mm²`) | Bài báo thường viết $E$ theo `GPa` ($\times 1000 \to \text{MPa}$). |
| Lực chấn tổng ($F_b$) | `kN` (tính nội bộ bằng `N`, chia `1000`) | Đổi sang tấn lực xưởng: $\text{tonf} = F_b\text{ [kN]} / 9.80665$ (khớp hằng số `GravityNPerKgf = 9.80665` trong `repo-core`). |
| Lực chấn trên đơn vị chiều dài ($q = F_b / b$) | `kN/m` (`= N/mm`) | Kiểm tra tải giới hạn dao theo chuẩn catalog (`tonf/m` hoặc `kN/m`): $1\text{ tonf/m} = 9.80665\text{ kN/m}$. |
| Mô-men uốn ($M_A$), mô-men đơn vị ($\sigma_A^*$) | `N·mm` và `MPa` | $M_A = \sigma_A^* \cdot b \cdot t^2$ (`[N/mm²]·[mm]·[mm²] = [N·mm]`). |
| Độ võng dầm, chiều sâu chày, độ bù võng | `mm` | Sai số $0.10\text{ mm}$ trục `Y` gây sai lệch góc $\sim 0.9^\circ\text{–}1.2^\circ$ ở $V=16\text{ mm}, 90^\circ$. |

---

## 2. Bộ Ký Hiệu Toán Học Thống Nhất (Canonical Symbol Standard)

### 2.1. Góc chấn — Quy ước bắt buộc (KHÔNG BAO GIỜ NHẦM LẪN)

```
       Flange 2
          \   β (Included interior angle, 0° < β < 180°)
           \  /
            \/________  Flange 1 (horizontal)
            : \
            :  \  θ = 180° - β (Bend / Deflection angle, 0° < θ < 180°)
            :   \
```

| Ký hiệu chuẩn | Tên gọi tiếng Anh / Việt | Phạm vi | Liên hệ toán học & `repo-core` |
| :---: | :--- | :---: | :--- |
| **$\beta$** | **Included Interior Angle** (Góc trong giữa 2 mặt bích) | $(0^\circ, 180^\circ)$ | Khớp **`TargetAngleDeg`** trong `BendSnapshot`, `BendCalculationRequest`, `StepBendExpander`, `MultiStationCollisionEvaluator` (`90°` = vuông góc, `180°` = phẳng, `<90°` = góc nhọn). |
| **$\beta_{\text{load}}$** | **Loaded Included Angle** (Góc trong khi còn tải chày) | $(0^\circ, \beta)$ | $\beta_{\text{load}} = \beta_{\text{target}} - \Delta\beta$ (chấn lố `overbend` để bù đàn hồi ngược). |
| **$\beta'$** | **Final Unloaded Product Angle** (Góc trong thực tế sau nhả chày) | $(\beta_{\text{load}}, 180^\circ)$ | $\beta' = \beta_{\text{load}} + \Delta\beta$. |
| **$\Delta\beta$** | **Springback Angle** (Góc đàn hồi ngược dương) | $\ge 0$ | $\Delta\beta = \beta' - \beta_{\text{load}} > 0$ (`[P31_Vorkov2018Circ, p.2]`). |
| **$\theta$** | **Bend / Deflection / Turn Angle** (Góc gập xoay bích từ trạng thái phẳng) | $(0^\circ, 180^\circ]$ | $\theta = 180^\circ - \beta$ (`rad`: $\theta = \pi - \beta$). Dùng trực tiếp trong $BA = \theta_{\text{rad}}(R_i + K t)$ và phép quay trải phẳng `Unfolding`. |
| **$\theta_{\text{half}}$** | **Half Bend Angle** (Nửa góc gập so với phương ngang) | $(0^\circ, 90^\circ)$ | $\theta_{\text{half}} = \frac{\theta}{2} = \frac{\pi - \beta}{2} = 90^\circ - \frac{\beta}{2}$. Chú ý: $\sin\theta_{\text{half}} = \cos(\beta/2)$, $\cos\theta_{\text{half}} = \sin(\beta/2)$, $\tan\theta_{\text{half}} = \cot(\beta/2)$. |
| **$\sigma_{\text{dir}}$** | **Bend Direction Sign** (Chiều chấn Lên/Xuống so với mặt chuẩn) | $\{+1, -1\}$ | $+1$ = `UP` (gập lên về phía `+n_base` / chày), $-1$ = `DOWN` (gập xuống về phía cối). |

> [!CAUTION]
> **3 BẪY ĐẶT TÊN & NGƯỢC DẤU HIỆN HỮU TRONG `repo-core` / `repo-contracts` (ĐÃ ĐỐI CHIẾU MÃ NGUỒN C#):**
> 1. **`StepBendExpander.cs` (`L9, L53, L104`):** Cả thuộc tính công khai `StepExpandResult.TurnAngleBetaDeg` (`L9`), biến cục bộ `double betaDeg = 180.0 - parentBend.TargetAngleDeg;` (`L53`) lẫn tham số `ComputeChord(double rMm, double betaDeg, int n)` (`L104`) thực chất đều lưu **góc gập $\theta$** (turn/deflection angle), **KHÔNG PHẢI** góc trong $\beta$! Ngoài ra `StepBendExpander.cs` (`L75, L92`) tiến cữ sau theo **bước dây cung** `ChordPitchMm = 2 R_n sin(Δθ/2)` (`+ (i - 1) * chordPitchMm`), khác với bước cung `ArcIncrementMm = R_n Δθ`.
> 2. **`UiV2StepAndSequenceDtos.cs` (`L10`) & `StepSheetMetalUnfolder.cs` (`L119, L151`):** Trường `StepBendFeatureDto.BendAngleDeg` tuy tên là `BendAngleDeg` nhưng thực tế lưu **góc trong $\beta$ (`includedDeg`)**, khớp với `TargetAngleDeg`!
> 3. **`AngleCorrectionCalculator.cs` (`L127`):** Định nghĩa **`AngleErrorDeg = obs.TargetUnloadedAngleDeg - obs.MeasuredUnloadedAngleDeg`** (`Target − Measured`): khi phôi bị **thiếu góc (underbent)** ví dụ `Target = 90°`, `Measured = 92°` thì `AngleErrorDeg = -2.0°` (âm), còn lượng tăng chiều sâu `DeltaDepthMm = dTarget - dMeasured > 0` (dương — đâm sâu thêm). Mọi công thức bù hành trình từ học thuật viết theo $(\beta_{\text{meas}} - \beta_{\text{target}})$ phải **đảo dấu tường minh** khi ánh xạ vào `CorrectionPreview.AngleErrorDeg`!
>
> Mọi code mới phải dùng tên tường minh `includedAngleBetaDeg` ($\beta$) và `deflectionAngleThetaDeg` ($\theta = 180^\circ - \beta$).

### 2.2. Hình học Tấm, Trải Phẳng & Dụng Cụ Chấn

| Ký hiệu chuẩn | Ý nghĩa | Hệ thức chuẩn |
| :---: | :--- | :--- |
| **$t$** | Chiều dày tấm kim loại (`Sheet Thickness`, `mm`) | Đo từ cặp mặt đối diện `fs` ↔ `fm` trên B-Rep. |
| **$b$** (hoặc $L_b$) | Chiều dài đường chấn dọc trục $Z$ (`Bend Length`, `mm`) | Tổng chiều dài thực đoạn tiếp xúc tôn (không tính phần hở rãnh cắt). |
| **$R_i$** | Bán kính cong trong (`Inside Bend Radius`, `mm`) | Trong air bending tự do: $R_{i,\text{nat}} \approx 0.16\,V$ (`0.15–0.17 V` với thép carbon). |
| **$R_o$** | Bán kính cong ngoài (`Outside Bend Radius`, `mm`) | $R_o = R_i + t$. |
| **$K$** | Hệ số trục trung hòa chuẩn ISO/CAD (`K-Factor`) | $K \in (0, 0.5]$; $R_n = R_i + K t$. Liên hệ DIN 6935: $K = k_{\text{DIN}} / 2$. |
| **$R_n$** (hoặc $R_A$) | Bán kính lớp trung hòa (`Neutral Radius`, `mm`) | $R_n = R_i + K t$; xấp xỉ mặt giữa `Vorkov [P31]`: $R_A = R_p + t/2$ (tức $K = 0.5$). |
| **$BA$** | **Bend Allowance** (Chiều dài cung trung hòa, **LUÔN DƯƠNG** $>0$) | $BA = \theta_{\text{rad}} \cdot (R_i + K t) > 0$. Dùng với kích thước lọt lòng: $L_{\text{flat}} = L_{1,\text{in}} + L_{2,\text{in}} + BA$. |
| **$OSSB$** | **Outside Setback** (Khoảng lùi đỉnh ảo ngoài, $>0$) | $OSSB = (R_i + t)\tan(\theta_{\text{rad}}/2)$ (chỉ xác định khi $\theta < 180^\circ$). Với gập gấu $\theta = 180^\circ$ (`Hem`, khe hở $g_{\text{hem}} \ge 0$, $R_i = g_{\text{hem}}/2$): $OSSB_{\text{hem}} = R_o = t + g_{\text{hem}}/2$, **$BA_{\text{hem}} = \pi(g_{\text{hem}}/2 + K_{\text{hem}} t) > 0$**, và **$BD_{\text{hem}} = 2 R_o - BA_{\text{hem}}$** (ở Closed Hem $g=0, K=0.5$: $BA = 1.571 t$, **$BD = 0.429 t \approx 0.43 t$** — tuyệt đối không gán `0.43t` làm `BA`!). |
| **$BD$** | **Bend Deduction** (Độ trừ tôn xưởng, **DƯƠNG** với góc thường) | $BD = 2\,OSSB - BA$. Dùng với kích thước phủ bì ngoài: $L_{\text{flat}} = L_{1,\text{out}} + L_{2,\text{out}} - BD$. |
| **$v_{\text{DIN}}$** | **DIN 6935 Length Correction** (**ÂM** $<0$) | $v_{\text{DIN}} = -BD = BA - 2\,OSSB < 0$, nên $L_{\text{flat}} = L_{1,\text{out}} + L_{2,\text{out}} + v_{\text{DIN}}$. |
| **$V$** (hoặc $w_0$) | Bề rộng miệng cối danh nghĩa (`Nominal V-Die Opening`, `mm`) | Quy tắc xưởng an toàn: $6 \le V/t \le 12$ (tối ưu `6–10` theo `[P34_Cruz2021, p.6-7]`). |
| **$w$** | Khoảng cách tâm 2 bán kính vai cối (`Shoulder Center-to-Center`, `mm`) | $w = w_0 + 2 R_d \tan\!\left(45^\circ - \alpha_d/4\right)$ (`[P31_Vorkov2018Circ, p.3, Eq.3]`). |
| **$R_d, \alpha_d$** | Bán kính vai cối (`Die Shoulder Radius`, `mm`) & góc cối (`Die Angle`, `deg`) | Cối chuẩn air-bending thường có $\alpha_d \in \{85^\circ, 86^\circ, 88^\circ\}$ hoặc nhọn $30^\circ$ cho pre-hem. |
| **$R_p, \alpha_p$** | Bán kính mũi chày (`Punch Tip Radius`, `mm`) & góc mũi chày (`deg`) | Hai ràng buộc bắt buộc cho Air Bending: **$\alpha_p < \beta_{\text{load}}$** (không kẹp thành chày) **VÀ $\alpha_d < \beta_{\text{load}}$** (không chạm đáy thành cối / bottoming!). |
| **$d_Y$** | Chiều sâu xuống chày tính từ mặt trên phôi phẳng đặt trên vai cối (`mm`, $\ge 0$) | Khớp `depthMm >= 0` trong `DatumAndBendCalculator.cs`. |
| **$F_b, \mu$** | Lực chấn tổng (`kN`) & hệ số ma sát Coulomb tôn–vai cối | $\mu \approx 0.20$ (thép thường/inox), $\mu \approx 0.30$ (thép nhám/Strenx 1300 `[P31, p.7]`, S355 `[P29, p.4]`). |

---

## 3. Hệ Tọa Độ Chuẩn Máy Chấn CNC (`Canonical Pressbrake Frames`)

Đứng tại **vị trí người vận hành (Operator Front)** nhìn thẳng vào mặt trước máy chấn:

```
                         +Y (Lên trên — về phía TDC / Dầm trên)
                          ^
                          |    [Upper Ram / Punch]
                          |           \/
        -X (Phía công nhân) <---------+---------> +X (Lùi về phía sau — Backgauge)
        Operator Side     |    [Die / Table]     Backgauge Side
                          v
                         -Y (Đi xuống — chiều đâm chày d_Y tăng)

        +Z: Từ TRÁI sang PHẢI dọc theo chiều dài dầm máy (0 .. L_bed)
            (Left upright = Z_min = 0, Center = L_bed/2, Right upright = Z_max = L_bed)
```

### 3.1. Ánh xạ 7 Trục CNC & Khớp Chính Xác Với `repo-core` / `repo-contracts`

| Trục CNC | Phương chuyển động & Điểm 0 chuẩn | Quy ước trong `repo-core` / `repo-contracts` | Ghi chú an toàn |
| :---: | :--- | :--- | :--- |
| **`Y1`, `Y2`** | Xi-lanh trái (`Y1`) & phải (`Y2`) dẫn động dầm trên (`Upper Beam`). | `DatumAndBendCalculator.cs`: $Y_{\text{machine}} = Y_0 + \text{Sign}\cdot(d_Y - D_0)$ với `depthMm` $= d_Y \ge 0$ tăng khi chày đi sâu vào cối (`DualY1Y2` hoặc `SingleY`). | Khi `Sign = -1`: $Y_{\text{machine}}$ giảm khi $d_Y$ tăng (tọa độ giảm về phía bàn cối). Bắt buộc kiểm tra `Pinch Point`, `Mute Point`, `BDC` và `TDC/Open Height`. |
| **`X` (`X1, X2`)** | Khoảng cách ngang từ **tâm rãnh cối V** về phía sau (`+X`) đến mặt tỳ ngón cữ. | `UiV2StepAndSequenceDtos.cs` (`StepCollisionEntryDto`): `BackgaugeX1Mm, BackgaugeX2Mm` (cữ sau độc lập góc nghiêng nếu `X1 != X2`). | Khi phôi vung xuống/lùi trong lúc dập, bắt buộc kích hoạt **`X-Retract`** tại `Pinch Point`. |
| **`R` (`R1, R2`)** | Cao độ đứng của thanh ngang/ngón cữ sau so với mặt trên cối (`+R` đi lên). | `UiV2StepAndSequenceDtos.cs` (`StepCollisionEntryDto`): `BackgaugeRMm`. | Phải kiểm tra va chạm giữa thân ngón cữ ở cao độ `R` với các bích đã gập xuống dưới mặt cối. |
| **`Z1`, `Z2`** | Vị trí trái (`Z1`) & phải (`Z2`) của 2 ngón cữ dọc theo chiều dài bàn máy (`0 .. L_bed`). | `StepCollisionEntryDto`: `FingerZ1Mm, FingerZ2Mm`; `MultiStationCollisionEvaluator.cs`: `ZStartMm, LengthMm`; `Verlinden [P25]`: tâm trạm $z_i \in [0, L_{\text{bed}}]$. | Ràng buộc an toàn: $Z_1 < Z_2$, khoảng cách $|Z_2 - Z_1| \ge \max(0.45 L_b, 60\text{ mm})$, và tránh vùng giao cắt giữa các trạm dao. |
| **`V` (`Crowning`)** | Trục bù võng bàn máy (nêm cơ khí / xi-lanh thủy lực), giá trị $\ge 0$ (`mm` nâng tâm bàn). | `MachineKinematicsCalculator.ComputeCrowningTargetMm`: $\text{tonPerM} = \frac{F_b / 9.80665}{b / 1000}$, $V_{\text{crown}} = \text{round}(\text{tonPerM} \cdot K_{\text{gain}}, 4)$. | Tỉ lệ với tải đơn vị $\text{tonf/m}$ và vị trí lệch tâm của trạm dao. |

### 3.2. Hệ Tọa Độ Cục Bộ Đường Chấn (`Border Trihedron` — `[P16_Slyadnev2026, p.6]`)
Tại mỗi đường chấn trên mô hình B-Rep 3D (trong Python Sidecar), định nghĩa bộ ba trực chuẩn thuận $(\mathbf{V}_x, \mathbf{V}_y, \mathbf{V}_z)$ trên ranh giới mặt trụ–mặt phẳng:
- $\mathbf{V}_x$: vector đơn vị dọc theo trục đường chấn (khớp trục `+Z` máy chấn khi gá).
- $\mathbf{V}_y$: vector đơn vị nằm trong mặt phẳng `Flange`, vuông góc $\mathbf{V}_x$ và **hướng vào trong lòng mặt phẳng `Flange`**.
- $\mathbf{V}_z = \mathbf{V}_x \times \mathbf{V}_y$: trùng hoặc đối dấu với pháp tuyến ngoài của mặt `Flange`.

---

## 4. Bảng Quy Đổi Ký Hiệu Của Toàn Bộ 38 Bài Báo Về Chuẩn Chung (`Per-Paper Translation Table`)

> [!WARNING]
> **4 BẪY ĐỌC KÝ HIỆU NGUY HIỂM NHẤT ĐÃ PHÁT HIỆN KHI ĐỌC SÂU 38 PDF:**
> 1. **`P31_Vorkov2018Circ` & `P32_Vorkov2018Reg`:** Ký hiệu `BA` trong 2 bài này là **giá trị ÂM** ($BA = l_0 - l_1 - l_2 < 0$), tức thực chất là **$v_{\text{DIN}} = -BD$**, **KHÔNG PHẢI** Bend Allowance dương ($BA_{\text{ISO}} = \theta R_n > 0$)! Đồng thời góc $\theta$ trong `P31` là **nửa góc gập** $\theta_{\text{half}} = (\pi - \beta)/2$!
> 2. **`P34_Cruz2021` (p.6, Eq. 2):** Công thức chiều sâu chày $Y_{JBP}$ bị **in nhầm dấu `+`** thay vì dấu **`-`** trước số hạng $(r_i + t + r_m)\frac{1-\sin(\alpha/2)}{\sin(\alpha/2)}$. Cài dấu `+` sẽ gây **đâm lố $+5\text{ mm}$ phá nát cối** (đã chứng minh bằng `verify_formulas.py` so với `P26` Table 2 và `P35` Table 5)!
> 3. **`P35_YuGuan2021` (p.12, Eq. 15):** Công thức Buckingham-$\pi$ có số mũ $(\Delta\alpha_0)^{-0.1584}$ do tác giả quên ghi phép chuẩn hóa miền biến trước khi hồi quy log-tuyến tính $\Rightarrow$ **bùng nổ ra $+\infty$ khi $\Delta\alpha_0 \to 0^+$ và trả về số phức/NaN khi $\Delta\alpha_0 < 0$**! Không được dùng trực tiếp Eq. 15; thay bằng Jacobian giải tích $\Delta d_Y = \frac{\partial d_Y}{\partial (-\beta)}\Delta\beta_{\text{meas}}$ (đã kiểm chứng khớp bảng thực nghiệm Table 10 tới $<0.01\text{ mm}$).
> 4. **`P11_Kannan2009b` (p.5):** Định nghĩa hệ số $k$ tính từ **mặt giữa** $L_a = (r_{\text{mid}} - k t)\theta$ với $k = 0.17$ ($R_i < 2t$) hoặc $0$ ($R_i \ge 2t$). Quy đổi về K-factor chuẩn ISO: **$K_{\text{ISO}} = 0.5 - k$** (tức $0.33$ hoặc $0.50$).

| Paper ID | Ký hiệu gốc trong bài báo | Quy đổi sang chuẩn chung (`00-notation-and-frames`) | Cảnh báo / Lưu ý khi lập trình |
| :--- | :--- | :--- | :--- |
| `P01_Joshi1988` | $G=(N,A,T)$; $t=0$ concave, $t=1$ convex | Cạnh AAG: `0` = lõm (`Concave`), `1` = lồi (`Convex`) | `P01` chỉ xét góc sắc (machining), cần bổ sung nhãn `Smooth (G1)` cho mặt trụ chấn. |
| `P02_Kannan2009a` | $\theta_i$ (góc quét trụ), $t_d$ (khoảng cách 2 mặt trung tâm hem), $h, w$ | $\theta_i \equiv \theta$ (góc gập), $R_i = 0$ nếu trụ không ghép cặp | Bảng 3 (`p.16`) PDF dùng font `AdvPi1` mã hóa `<` thành `'5'` (và bản in dòng `Open hem` in nhầm `td < t` thay vì `td > t` như minh họa tại Fig. 7a!). |
| `P03_Gupta2013` | `CWEF, CBEF, BSSF, BCSF, ISSF, ICSF`, `BDFG` | Phân loại 6 nhóm mặt & đồ thị đặc trưng dập nổi `BDFG` | Phân biệt `SimpleBend` vs `SBend` bằng dấu độ cong chính $\kappa_1, \kappa_2$. |
| `P04_Gupta2014` | `CEE, IEE, CIE, IIE`; $H_1, H_2, F_s, F_d, F_h$ | Chiều sâu cắt/vuốt $H_1=t/3, H_2=h-H_1$; lực cắt/vuốt/giữ | Đơn vị `N`, `MPa`, `mm`; $K_d = 1/3$ cho thép carbon thấp. |
| `P05_Slyadnev2020` | $G=(V,E)$, $\text{cc}(G\setminus F)$, `FTG`, `HAG` | AAG trên OCCT; $\text{cc}(G\setminus \tau) = 2$ (tách 2 vỏ) | Tổng góc vector bán kính quanh chu trình `FTG` $= 2\pi \Rightarrow$ ống kín không trải được. |
| `P06_Ghaffarishahri2020` | `sheet_faces`, `trim_faces`, `web/bend/wall/connect` | 2 vỏ tấm ($G^1$ đồng hướng pháp tuyến) + mặt biên cắt | Chọn vỏ ngoài (convex/outside) bằng tổng diện tích lớn hơn. |
| `P07_Ghaffarishahri2021` | `MDI` (`Commonality / Differed / Added / Removed`) | Đối sánh ngữ nghĩa B-Rep qua `web + flanges + holes` | Hữu ích để phát hiện chi tiết trùng/đối xứng gương trong STEP Assembly. |
| `P08_Ghaffarishahri2022` | Kế thừa `P06` + sửa lỗi `Appendix B & D` | Chuẩn hóa 6 loại mặt vỏ, 4 loại cạnh, 4 loại biên lỗ/gân | Đạt 100% trên 26 chi tiết STEP AP242 Bombardier DHC-8-102. |
| `P09_Yang2021` | $T$ (thickness), `TFC`, `FsTF` (fan-shaped thickness face) | $T \equiv t$; góc khối $\theta_1,\theta_2 < 180^\circ$ lọc mặt biên dày | Xử lý tốt trường hợp đường chấn bị cắt đứt bởi lỗ/rãnh (`FsTF`). |
| `P10_LiuTai2007` | $F$ (số mặt), $E_c$ (cạnh chung), $E_f$ (nếp gấp), $E_s$ (đường xẻ) | $E_f = F - 1$, $E_s = E_c - F + 1$ | Loại cạnh không khả thi bậc 1 (`inadmissible`) và loại trừ cặp bậc 2 (`exclusive`). |
| `P11_Kannan2009b` | $r$ (bán kính mặt giữa), $k \in \{0.17, 0\}$, $\theta$ (góc gập) | **$r = R_i + t/2$; $K_{\text{ISO}} = 0.5 - k$; $L_a \equiv BA$** | **BẪY:** Không nhầm $k=0.17$ của Kannan với $K_{\text{ISO}}=0.33$! |
| `P12_LiuXiWu2013` | Lưới tam giác phẳng hóa năng lượng $\mu, L_{\max}^i, \vec{n}(v_i)$ | Chỉ áp dụng cho mặt cong tự do không khả triển (dập vuốt) | Sai số diện tích `0–4.5%`, không thay thế trải giải tích `BA/BD` cho chấn thẳng. |
| `P13_Schmid2026` | $v$ (DIN 6935), `BDT`, $k = 0.4445$ | $v \equiv v_{\text{DIN}} = -BD$; $K_{\text{ISO}} = k_{\text{DIN}}/2$ | Góc thực nghiệm `45°–135°` là góc gập/chấn; BDT thực nghiệm chính xác hơn DIN 6935 tới `0.38 mm`. |
| `P14_Salem2017` | Chế độ 2D (đường chấn song song) vs 3D (giao tham số) | Phương trình đường–mặt phẳng / đường–mặt trụ + tổng diện tích tam giác | Dùng làm bộ phân luồng nhanh 2D vs 3D cho `kb/03`. |
| `P15_Prasanth2018` | `AABB-BVH`, `RAPID` (PCA-OBB), `MOB` (3D hull + calipers) | Hệ 4 tầng `Part → Flange/Bend → Surface → Triangle` | `AABB-BVH` nhanh hơn `OBB` 5× và `MOB` 50× khi cập nhật động từng góc chấn. |
| `P16_Slyadnev2026` | $\sigma_1, \sigma_2, \tau$; $\alpha$ (góc gập), $R_N = r + k t$, $BA = R_N \alpha$ | $\alpha \equiv \theta$ (rad), $r \equiv R_i$, $k \equiv K$, $R_N \equiv R_n$ | $x = t/\cos(\alpha_{\text{cut}} - \pi/2)$ cho mép cắt nghiêng; $T = T_{BA}\cdot R\cdot T_R$. |
| `P17_DeVin1994` | $\alpha$ (góc trong khi có tải), $\Delta L, \Delta P, \Delta\alpha$, $W, W_R$ | $\alpha \equiv \beta_{\text{load}}$, $\text{tol}_3 \ge \frac{1}{2}\Delta L + \Delta P$ | `FTU-rule`: với chày cổ ngỗng, thay $\frac{1}{2}W$ bằng $W_R < 0$. |
| `P18_Ong1997` | $W[R] = \{1.0, 0.8, 0.6, 0.4, 0.2\}$, $HC(B)$, $apc_m = SV \times M$ | Điểm phạt mờ cho thao tác gá & độ ổn định cữ (**tối thiểu 33% phôi phải nằm phía thợ**, tức >67% sau máy $\Rightarrow M=0$) | `SV` ưu tiên giữ độ dư dung sai lớn nhất ở 2 kích thước chặt nhất (`p.5`). |
| `P19_WangBourne1997` | Dấu `+`/`-` (gập lên/xuống), ràng buộc `(* b1 * b2 *)` | `+` $\equiv \sigma_{\text{dir}}=+1$, `-` $\equiv \sigma_{\text{dir}}=-1$ | Kênh `(-,+,+)`/`(+,-,-)` ưu tiên thứ tự `(2, 1, 3)` vượt luật outside-first; hem tách `120°+60°` (hoặc `150°+30°`). |
| `P20_Gupta1998` | **CẢNH BÁO TRỤC CMU:** `Y-gaging` = độ sâu cữ, `X-gaging` = cữ ngang | **CMU `Y-gage` $\equiv$ Pressbrake `X`-axis; CMU `X-gage` $\equiv$ `Z`-axis!** | Đọc `P20` p.19–20 phải đổi trục CMU `(X, Y)` sang chuẩn máy chấn `(Z, X)`. |
| `P21_Duflou2005SotA` | $\beta$ (góc đo), $f(i)=w g(i)+(1-w)h(i)$, $t \approx 1.6 n^{1.42}$ | Tổng hợp toàn bộ khảo sát CAPP; độ nhạy góc $8.98^\circ/\text{mm}$ | Tham chiếu chuẩn về Foil Model (giảm 80% dung lượng, tăng tốc 100×) và các chuẩn công nghiệp. |
| `P22_AlvaGupta2001` | $L_1..L_{10}$ (tham số chày cổ ngỗng), $F = 1.33 S t^2 / L$ | $S \equiv \sigma_{\text{UTS}}$, $L \equiv V$ (bản PDF OCR mất số mũ 2 trên $t$, công thức đúng là $t^2$!) | Chuyển ràng buộc `OR` thành MILP qua biến nhị phân Big-$M$ ($I_1..I_4$, $T_1..T_3$). |
| `P23_Duflou2005CIRP` | 5 mẫu `Z, U, Inner, Ω, Hidden corner`; `C-feature` | `C-side ∈ {-1,+1}`, `C-depth`, `C-low`, `C-high` | Lưu ý trong `P23 Fig. 1`: trục `Y` hướng lên trên dọc chiều cao chày, `X` ngang họng chày, `Z` dọc đường chấn — khớp 100% chuẩn máy chấn! |
| `P24_Nguyen2005` | Ma trận nhị phân $B$ (Hard), ma trận ưu tiên $P$ (Soft), $B'=B\odot P$ | Giải `SCP` $\min \sum c_j x_j$ + thay thế dao tương đồng Euclid | Pha 2 gán phạt $+\infty$ cắt tỉa nhánh khi không đổi được dao hợp lệ. |
| `P25_Verlinden2007` | $z_i$ (tâm trạm), $w_i$ (rộng trạm), $l_i, r_i$ (hở trái/phải) | $z_j - z_i \ge (w_i+w_j)/2 + \max(r_i, l_j)$, $\min \sum |z_{S_{k+1}}-z_{S_k}|$ | Khớp trực tiếp trục `Z` trong `MultiStationCollisionEvaluator.cs`. |
| `P26_DeVin1996` | $s$ (thickness), $H$ (die center-center), $Z$ (punch stroke), $\Delta L_0$ | $s \equiv t$, $H \equiv w$, $Z \equiv d_Y$, $\Delta L_0 \equiv v_{\text{DIN}} = -BD$ | $E'$ suy giảm tuyến tính 16% trong $[\varepsilon_{ep}, \varepsilon_{ep}+0.07]$; $Z / Z_{rp} < 1$. |
| `P27_Wang2005` | Tóm tắt 1 trang hội nghị JSME (`PLF-18`) | Đo góc có tải/không tải tăng dần để nhận dạng vật liệu trực tuyến | Không có phương trình đóng trong PDF 1 trang này (bản đầy đủ là `10.1016/j.manpro.2007.09.001`). |
| `P28_Alhammadi2018` | $W_d$ (die opening), $\theta_1$ (góc trước springback), `MBT` | $W_d \equiv V$; giữ tải tại BDC (`dwell time`) làm giảm springback | Dữ liệu thực nghiệm trên Al, Brass, Stainless Steel (`t = 2..10 mm`). |
| `P29_Domitner2018` | `PEEQ`, `CPRESS`, `CSHEAR`, $\mu=0.30$ (thép), $\mu=0.15$ (insert) | Cơ chế hằn vết chấn (`bending marks`) tại vai cối | Lót cối nhựa kỹ thuật (`E=3.2–4.1 GPa`) giảm đỉnh áp suất tiếp xúc 5×. |
| `P30_Zhang2018` | $\rho$ (bán kính cong trung hòa), $t_s$ (nửa dày vùng đàn hồi) | $\rho \equiv R_n$; **LỖI IN `Eq.4` p.6:** viết $t_s = 2\rho\sigma_s/E$ (đúng phải là $t_s = \rho\sigma_s/E$)! | Quy đổi tấm gân hàng không (ORM) sang tấm phẳng tương đương (SPM) theo 3 nguyên lý `Eqs. 22-24`. |
| `P31_Vorkov2018Circ` | $\beta$ (góc trong có tải), $\beta'$ (góc trong sau nhả), $\theta = (\pi-\beta)/2$, `BA` | **$\theta_{\text{P31}} \equiv \theta_{\text{half}}$; $BA_{\text{P31}} \equiv v_{\text{DIN}} = -BD < 0$!** | Kiểm chứng trên **515 mẫu thực nghiệm** (`St-37, AISI 304/316L, Strenx 700/1300`). |
| `P32_Vorkov2018Reg` | $w_0, w, w_{\text{ef}}, l_{cp}, F_p, \Delta\beta_p, BA_p$ | $w_0 \equiv V$, $l_c$ là nửa khoảng cách 2 điểm tiếp xúc chày–tôn (uốn 4 điểm) | Chế độ bán kính lớn khi $R_p / w_0 > 1/4$ (`multi-breakage`). |
| `P33_Swillo2013` | 3 bước: `Flanging → Pre-hemming → Final hemming`; `ALM` | Biến dạng cực đại tập trung trong dải $< 50\,\mu\text{m}$ ở mép gập gấu | Đánh giá nứt vi mô bề mặt gập gấu bằng chỉ số chiều dài vết nứt trung bình. |
| `P34_Cruz2021` | $\alpha$ (góc trong), $y_p$ (hành trình chày), $V$ (= khoảng tâm vai $w$, Table 5 `p.17`), $r_m$ (bán kính vai cối), $Y_{JBP}$ | $\alpha \equiv \beta$, $y_p \equiv d_Y$, $V_{\text{P34}} \equiv w$, $V_{\text{nom}} \equiv w_0$, $r_m \equiv R_d$; **SỬA DẤU `-` TRONG `Eq.2`!** | Quy tắc tỉ số an toàn $6 \le V/t \le 10$ ($<6$ hằn lún/nứt, $>10$ springback lớn). |
| `P35_YuGuan2021` | $B_V$ (miệng cối), $D$ (hành trình chày), $\alpha_0$ (góc trong sau springback) | $B_V \equiv V$, $D \equiv d_Y$, $\alpha_0 \equiv \beta'$; **KHÔNG DÙNG `Eq.15` chưa chuẩn hóa!** | Dùng `Table 5` & `Table 10` làm dữ liệu thực nghiệm đối chiếu cho bộ hiệu chỉnh 1 nhát thử. |
| `P36_Molitor2023` | $\alpha_{\text{des,u}}, \alpha_{\text{pre,l}}$ (góc gập/uốn $30^\circ\text{–}50^\circ$), $s_{\text{act}}$ | Lưu ý: góc $\alpha$ trong `P36` là **góc gập $\theta$** (hoặc nửa góc gập tăng dần từ $0^\circ$), nên $\alpha_l > \alpha_u$! | Điều khiển vòng kín camera 40 Hz + lực 10 kHz + 1D-CNN (~203 ms), sai số `< 0.5°`. |
| `P37_BenDFM2025` | $\theta$ (góc gập), $BA = \frac{\pi}{180}\theta(r+Kt)$, $d_{i,i-1}, \Delta\theta_{i,i-1}$ | Khớp 100% chuẩn ISO; phân loại 4 góc phần tư DFM (`Geo/Config × Feas/Comp`) | 20,000 cặp STEP 3D↔2D (PythonOCC); lật phôi khi $\Delta\theta_{i,i-1} > 90^\circ$. |
| `P38_Ballegeer2026` | 28D rule-recognized features + 64D UV-Net/FoV-Net + 3D global | Dự đoán thời gian chấn thực tế (`KUL-bend` 503 chi tiết: `FoV-Net(MF) MAE = 20.38s`) | Xác nhận lai hóa `Rule-based AAG + GNN` luôn vượt trội thuần hình học. |

---

## 5. Ranh Giới Kiến Trúc & Bản Quyền Toàn Dự Án (`ADR-001` & `ADR-002`)

```
┌────────────────────────────────────────────────────────────────────────────┐
│  .NET 10 Application Tier (Owner IP — MIT/Apache/BSD ONLY, ZERO LGPL/GPL)  │
│  ├─ repo-hmi (Avalonia 11) : 2D/3D Viewer, Bend Sequence UI, Tool Setup UI │
│  ├─ repo-contracts (NuGet) : DTOs (UiV2StepAndSequenceDtos, ToolingDtos)   │
│  ├─ repo-core (Owner IP)   : AirBendingForceEstimator, DatumAndBendCalc,   │
│  │                           MachineKinematicsCalculator, StepBendExpander,│
│  │                           MultiStationCollisionEvaluator, Sequencing,   │
│  │                           Backgauge/Tolerance/Segmentation/Crowning     │
│  └─ repo-hardware          : PLC/Servo/EtherCAT (hardware_authorized=false)│
└───────────────────────────┬────────────────────────────────────────────────┘
                            │ Localhost HTTP/JSON (`127.0.0.1:8000`)
                            │ Strict Process & IPC Boundary (ADR-002)
┌───────────────────────────▼────────────────────────────────────────────────┐
│  Python Geometry Sidecar (`sidecar-g2-overlay`, LGPL-2.1 ISOLATED HERE)    │
│  ├─ OpenCASCADE (`pythonocc-core` / `OCP` — LGPL-2.1)                      │
│  ├─ XCAF STEP Assembly Reader + AAG Builder + Skin/Thickness Separator     │
│  ├─ Unfolding Spanning Tree + Cutout-Across-Bend UV Mapper + DXF Export    │
│  └─ Triangle Foil Mesh Exporter + Optional B-Rep Boolean Verification      │
└────────────────────────────────────────────────────────────────────────────┘
```

- **Tuyệt đối cấm:** Không bao giờ nhúng DLL/static-link `OCCT`, `pythonocc-core`, `FreeCAD_SheetMetal` hoặc bất kỳ mã `LGPL/GPL` nào vào `repo-core`, `repo-hmi`, `repo-contracts`, hay `repo-hardware`.
- **An toàn phần cứng (`hardware_authorized=false`):** Mọi công thức chiều sâu `Y`, lực chấn `F_b`, bù võng `V` và gập gấu chỉ xuất ra mô phỏng / chương trình kiểm thử khô (`dry-run`) cho đến khi có phê duyệt phần cứng riêng biệt và kiểm chứng khóa liên động quá tải dao/máy.
