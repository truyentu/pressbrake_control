# 01 — Đọc `.STEP`, Đồ Thị `AAG`, Tách Vỏ `Sheet/Thickness` & Nhận Diện Đặc Trưng Tấm

**Chặng áp dụng:** `STEP-3D-U1` (Import STEP Assembly, phân loại chi tiết tấm, trích xuất Bends/Flanges/Holes/Reliefs/Deformations).  
**Tài liệu gốc đã đọc sâu (9 bài chính + 2 bài liên quan):**  
`P01_Joshi1988`, `P02_Kannan2009a`, `P03_Gupta2013`, `P04_Gupta2014`, `P05_Slyadnev2020`, `P06_Ghaffarishahri2020`, `P07_Ghaffarishahri2021`, `P08_Ghaffarishahri2022`, `P09_Yang2021` *(+ liên kết chéo `P16_Slyadnev2026`, `P38_Ballegeer2026`)*.  
**Quy ước chung:** Tuân thủ tuyệt đối [`00-notation-and-frames.md`](./00-notation-and-frames.md).

---

## 1. Đầu Vào / Đầu Ra & Cấu Trúc Dữ Liệu

### 1.1. Đầu vào (`Input`)
- Đường dẫn tệp `.STEP` / `.STP` (`ISO 10303-21`: `AP203`, `AP214`, `AP242`) — đơn chi tiết (`Single Solid`), đa khối (`Multi-body`), hoặc cụm lắp ráp (`Assembly`).
- Tham số cấu hình nhận diện:
  - `max_sheet_thickness_mm: float = 25.0` (ngưỡng dày tấm tối đa cho press brake; `P09_Yang2021` dùng ngưỡng cấu hình `6.0 mm` cho khuôn dập liên hoàn, nên để cấu hình linh hoạt).
  - `thickness_tol_mm: float = 0.05` (sai số chấp nhận cho chiều dày không đồng đều nhẹ).
  - `g1_angle_tol_deg: float = 2.0` (ngưỡng tiếp tuyến mượt $G^1$ giữa mặt phẳng và mặt trụ chấn).

### 1.2. Cấu trúc Dữ liệu Cốt lõi (`Data Structures`)

```python
@dataclass
class AagEdgeAttr:
    edge_id: int
    dihedral_type: Literal["CONVEX", "CONCAVE", "SMOOTH_G1", "SLANTED"]
    dihedral_angle_deg: float        # <180 concave, >180 convex, ~180 smooth [P01, P05]
    is_straight: bool
    length_mm: float

@dataclass
class AagFaceNode:
    face_id: int
    surface_type: Literal["PLANE", "CYLINDER", "CONE", "TORUS", "BSPLINE", "OTHER"]
    area_mm2: float
    normal_or_axis: tuple[float, float, float]
    radius_mm: Optional[float]       # cho mặt trụ/côn/xuyến
    role: Literal["SKIN_UPPER", "SKIN_LOWER", "THICKNESS", "DEFORMATION", "UNKNOWN"]
    subtype: Literal[                # phân loại tinh theo [P06, P08]
        "WEB", "WALL", "BEND", "CONNECT", "DETAINED", "INTERNAL", "TRIM", "UNKNOWN"
    ]
    mate_face_id: Optional[int]      # mặt đối diện cách đúng chiều dày t

@dataclass
class BendFeatureDto:
    bend_id: str
    inner_cyl_face_ids: list[int]    # có thể rỗng nếu sharp/zero-radius bend!
    outer_cyl_face_ids: list[int]
    flange_a_face_id: int
    flange_b_face_id: int
    axis_origin_mm: tuple[float, float, float]
    axis_dir: tuple[float, float, float]      # V_x của Border Trihedron
    bend_length_mm: float
    inner_radius_mm: float                    # R_i (>= 0)
    included_angle_beta_deg: float            # β ∈ (0, 180) — khớp repo-core TargetAngleDeg
    bend_angle_theta_deg: float               # θ = 180 - β
    direction_sign: Literal[1, -1]            # +1 UP, -1 DOWN so với mặt gốc Web
    bend_kind: Literal["SIMPLE", "HEM_OPEN", "HEM_CLOSED", "TEARDROP", "CURL", "JOGGLE", "BUMP_ARC"]
    collinear_group_id: Optional[str]         # nhóm đường chấn đồng trục có khe hở/rãnh

@dataclass
class SheetMetalAnalysisResult:
    part_id: str
    part_name: str
    quantity: int                             # bóc từ XCAF Assembly hoặc chữ ký hình học
    classification: Literal["FLAT_PLATE", "BENT_SHEET", "ROLLED_OPEN", "CLOSED_TUBE", "NON_SHEET"]
    thickness_mm: float
    base_web_face_id: int
    skin_upper_ids: list[int]
    skin_lower_ids: list[int]
    thickness_face_ids: list[int]
    bends: list[BendFeatureDto]
    holes_and_cutouts: list[dict]             # phân loại inner loop, hole_bound, countersink, relief
    deformation_features: list[dict]          # bead, dimple, louver, lance, joggle (cô lập khỏi cây trải)
    diagnostics: list[str]
```

---

## 2. Thuật Toán & Pseudocode Cài Đặt

### 2.1. Pipeline Nhận Diện 6 Giai Đoạn (Lai ghép `P05` + `P06/P08` + `P09` + `P16`)

```python
def analyze_step_sheet_metal(step_path: str, cfg: Config) -> list[SheetMetalAnalysisResult]:
    # BƯỚC 1: Đọc XCAF Assembly + Chuẩn hóa đơn vị về mm + Gom nhóm BOM [P07, research blueprint]
    solids_with_qty = read_xcaf_and_deduplicate(step_path)  # dùng chữ ký (V, A, I1, I2, I3, Nf, Ne)
    results = []

    for solid, meta in solids_with_qty:
        # BƯỚC 2: Dựng đồ thị AAG + Hợp nhất mặt bị tách cùng bề mặt [P01 p.2, P05 p.5, P06 p.10]
        aag = build_aag(solid, g1_tol_deg=cfg.g1_angle_tol_deg)
        aag = merge_cosurface_split_faces(aag)  # xử lý lỗi CAD tách 1 mặt phẳng/trụ thành nhiều mảnh

        # BƯỚC 3: Ước lượng chiều dày t & Chọn mặt gốc (Web / Seed Face) [P09 p.5, P16 p.6 Alg.1]
        # 3a. Chọn mặt phẳng diện tích lớn nhất làm ứng viên mặt mầm fs (98% part thực tế là Web [P06 p.5])
        fs = select_largest_planar_face(aag)
        # 3b. Bắn tia ngược pháp tuyến (-n_fs) từ tâm trong lòng fs để tìm mặt đối diện fm [P16 p.6]
        fm, t_ray = raycast_opposite_face(solid, fs)
        # 3c. Đối chiếu chéo bằng histogram chiều dài cạnh thẳng < max_thickness & vòng dày TFC [P09 p.5]
        t_hist = estimate_thickness_from_edge_histogram(aag, cfg.max_sheet_thickness_mm)
        t = validate_thickness(t_ray, t_hist, cfg.thickness_tol_mm)
        if t is None:
            results.append(non_sheet_result(meta, "NO_UNIFORM_THICKNESS"))
            continue

        # BƯỚC 4: Lan truyền G1 tách hai vỏ σ1, σ2 và tập mặt chiều dày τ [P06 p.9-11, P16 p.5-6 Alg.1]
        sigma1 = bfs_propagate_g1_codirectional(aag, seed=fs, tol_deg=cfg.g1_angle_tol_deg)
        sigma2 = bfs_propagate_g1_codirectional(aag, seed=fm, tol_deg=cfg.g1_angle_tol_deg)
        tau = set(aag.nodes) - (sigma1 | sigma2)

        # Kiểm chứng điều kiện tôpô hai vỏ rời nhau: cc(G \ τ) == 2 [P05 p.11-12, P16 p.5]
        if connected_components(aag.subgraph(sigma1 | sigma2)) != 2:
            # Kiểm tra đặc trưng biến dạng cục bộ (bead/dimple/louver/lance) hay ống kín [P03, P05]
            deforms = extract_bdfg_deformations(aag, t)   # [P03 p.10 ConstructBDFG + Traverse]
            sigma1, sigma2, tau = reclassify_after_isolating_deforms(aag, fs, fm, deforms)

        # Phân biệt Ống hàn kín (Closed Tube) vs Tấm lốc hở (Rolled Open Sheet) [P05 p.12, P16 p.5]
        if is_closed_tube_by_ftg_or_tau(aag, sigma1, sigma2, tau):
            results.append(closed_tube_result(meta, t))
            continue

        # Chọn vỏ ngoài/lồi làm vỏ tham chiếu theo tổng diện tích lớn hơn [P06 p.10-11]
        ref_skin = sigma1 if total_area(sigma1) >= total_area(sigma2) else sigma2
        opp_skin = sigma2 if ref_skin is sigma1 else sigma1

        # BƯỚC 5: Nhận diện Đường chấn (Bends), Gập gấu (Hems), Joggle & Rãnh giải ứng suất [P02, P06, P08, P09]
        bends = extract_and_pair_bends(aag, ref_skin, opp_skin, t)
        # Bắt buộc bổ sung: phát hiện Sharp/Zero-Radius Bend (trụ đơn không ghép cặp hoặc cạnh sắc) [P02 p.8]
        bends += detect_sharp_or_unpaired_bends(aag, ref_skin, opp_skin, t)
        # Nhận diện Joggle = {2 connect, 3 bend, 1 wall} [P06 p.12-13] & Hem/Curl/Teardrop [P02 Table 3]
        classify_special_bends_and_joggles(bends, aag, t)

        # BƯỚC 6: Trích xuất lỗ, rãnh cắt, lỗ vát mép (countersink), relief & đặc trưng dập [P03, P06, P08, P09]
        holes = classify_inner_loops_and_cutouts(aag, ref_skin, opp_skin, tau, t)
        results.append(pack_result(meta, t, fs, ref_skin, opp_skin, tau, bends, holes))
    return results
```

### 2.2. Nhận Diện Chiều Chấn (`UP/DOWN`) & Phân Loại Cạnh B-Rep
- **Quy tắc chiều chấn (`[P02_Kannan2009a, p.16-18]`):** Tại ranh giới giữa hai mặt phẳng $P_1, P_2$ kề qua cung chấn có pháp tuyến vỏ cùng phía $\mathbf{N}_{p1}, \mathbf{N}_{p2}$ và hướng co-edge ngược chiều kim đồng hồ $\mathbf{CE}_1$ trên vòng ngoài mặt $P_1$: tính tích có hướng $\mathbf{CP} = \mathbf{N}_{p1} \times \mathbf{N}_{p2}$.
  - Nếu $\mathbf{CP} \cdot \mathbf{CE}_1 > 0$ $\Rightarrow$ đường chấn **Lồi / Gập xuống (`DOWN`, $-1$)**.
  - Nếu $\mathbf{CP} \cdot \mathbf{CE}_1 < 0$ $\Rightarrow$ đường chấn **Lõm / Gập lên (`UP`, $+1$)**.
- **Cô lập Đặc trưng Biến dạng Cục bộ (`BDFG` — `[P03_Gupta2013, p.4-10]`):**
  - Chia các mặt thành 6 lớp (`CWEF, CBEF, BSSF, BCSF, ISSF, ICSF`).
  - Mọi cụm mặt không phẳng có độ cong Gaussian khác 0 (mặt cầu/xuyến/spline của `Dimple`, `Bead`, `Louver`, `Lance`) được nhóm thành nút `DEFORMATION` trong `BDFG` và **tạm che (suppress)** khỏi cây trải phẳng chính (tránh làm hỏng `Unfolding Tree`), đồng thời trích xuất kích thước hộp bao 3D để kiểm tra va chạm cối/chày về sau (`[P19_WangBourne1997, p.10]`).
- **Tăng tốc khớp đồ thị con (`[P05_Slyadnev2020, p.9-11]`):** Trước khi chạy thuật toán đẳng cấu đồ thị con Ullmann $M(MG)^T = P$ (`Eq.1 p.9`), **loại trừ toàn bộ các mặt chỉ có cạnh lồi** (`convex-only face exclusion`) — trên chi tiết 4,906 mặt / 1,225 đặc trưng, thời gian nhận diện giảm từ **`98 s` xuống `0.35 s`** (`280×` speedup, `[P05 Table 1, p.11]`).

---

## 3. Công Thức Đã Kiểm Chứng & Trích Dẫn Nguồn

| Hạng mục | Công thức / Điều kiện toán học | Trích dẫn chính xác |
| :--- | :--- | :--- |
| **Điều kiện tách 2 vỏ tấm** | $\text{cc}(G \setminus \tau) \equiv \text{cc}(\sigma_1 \cup \sigma_2) = 2$, với $\tau = G \setminus (\sigma_1 \cup \sigma_2)$ | `[P05_Slyadnev2020, p.11-12]`, `[P16_Slyadnev2026, p.5]` |
| **Lọc Ống kín vs Tấm cuộn hở** | Tấm cuộn hở $\iff \exists \tau_i \in \tau: (N(\sigma_j) \setminus \phi) \subseteq \tau_i$; Ống kín có chu trình `FTG` với tổng góc bán kính $\sum \Delta\psi = 2\pi$ | `[P05_Slyadnev2020, p.12-13]`, `[P16_Slyadnev2026, p.5]` |
| **Mép cắt vát nghiêng (`Slanted Cut`)** | $x = \dfrac{t}{\cos(\alpha_{\text{cut}} - \pi/2)}$ (bề rộng mặt biên dày khi cắt nghiêng góc $\alpha_{\text{cut}}$) | `[P16_Slyadnev2026, p.5]` |
| **Cặp mặt song song đối diện** | $\|\mathbf{N}_i \times \mathbf{N}_j\| = 0,\; \mathbf{N}_i \cdot \mathbf{N}_j = -1,\; d(P_i, P_j) = t$ | `[P02_Kannan2009a, p.6-9]` |
| **Phân loại Bend / Hem / Curl** | Open Hem: $\theta = 180^\circ, t_d > t$; Closed Hem: $\theta = 180^\circ, t_d = t$; Teardrop: $180^\circ < \theta < 270^\circ, n_c=1$; Curl: $\theta \ge 270^\circ$ | `[P02_Kannan2009a, p.16, Table 3]` |
| **Điều kiện cặp mặt dày hình quạt (`FsTF`)** | Hai mặt biên dày nằm trên cùng cặp mặt phẳng song song có cạnh cung đồng tâm $R_o - R_i = t$ $\Rightarrow$ ghép thành 1 đường chấn ngay cả khi bị cắt đứt bởi lỗ khoét | `[P09_Yang2021, p.6]` |
| **Chữ ký bất biến gộp BOM Multi-body** | $\mathbf{s}(B) = (V, A, I_1, I_2, I_3, N_f, N_e)$ với $I_1 \le I_2 \le I_3$ là 3 mô-men quán tính chính; khớp nếu sai số tương đối $< 10^{-4}$ | `[P07_Ghaffarishahri2021, p.11-12]`, Blueprint §2.1 |
| **Ước lượng thông số dập/cắt cục bộ** | Nếu `#IIE > 0`: $H_1 = t/3,\; H_2 = h - H_1$; ngược lại (`#IIE = 0`): $H_1 = 0,\; H_2 = h$. Lực: $F_s = \tau \cdot t \cdot TL_{\text{IIE}};\; F_d = K_d Y_s t (TL_{\text{CIE}} + TL_{\text{CEE}});\; F_h = 0.2 \max(F_s, F_d)$ | `[P04_Gupta2014, p.7, Step 5]` (không đánh số phương trình; số liệu thực nghiệm tại `p.8, Table 1`) |

---

## 4. Các Bẫy Công Nghiệp & Trường Hợp Biên (`Industrial Pitfalls`)

1. **Đường chấn bán kính bằng 0 (`Sharp / Zero-Radius Bend`):** CAD thiết kế bằng lệnh khối + `Shell` thường bỏ qua bo góc trong ($R_i = 0$), dẫn tới mặt trụ ngoài có bán kính $t$ nhưng bên trong chỉ là **cạnh lõm sắc** không có mặt trụ cặp đôi (`[P02_Kannan2009a, p.8]`). **Xử lý:** Cho phép mặt trụ đơn bán kính $\approx t$ ghép với cạnh lõm sắc đối diện, gán $R_i = 0$ (hoặc nội suy $R_{i,\text{nat}} = 0.16 V$ khi xuống xưởng).
2. **Vát mép / bo tròn cạnh cắt (`Cut-edge Chamfers & Fillets`):** Phá vỡ quy tắc bậc-2 của chuỗi mặt chiều dày $\tau$ (`[P16_Slyadnev2026, p.15]`). **Xử lý:** Trước khi tách vỏ, nhận diện và tạm khử các mặt vát/bo nhỏ có bề rộng $< 0.45\,t$ nằm giữa $\sigma_1$ và $\tau$ (ghi chú lại vào danh sách `CHAMFER/COUNTERSINK` để xuất layer cảnh báo cắt Laser).
3. **Chi tiết đối xứng gương (`Mirrored Parts` trong Assembly):** Có cùng chữ ký $(V, A, I_1, I_2, I_3)$ nhưng định thức phép biến đổi trực giao $\det(R) = -1$. Trong xưởng, 2 chi tiết đối xứng trái/phải dùng **chung 1 phôi cắt phẳng 2D**, nhưng **chấn ngược dấu $\sigma_{\text{dir}}$** (`[P07_Ghaffarishahri2021, p.14-15]`). Không được gộp thành 1 chương trình chấn giống nhau!
4. **Đường chấn đồng trục bị ngắt bởi rãnh khoét (`Collinear Split Bends`):** Nhiều mặt trụ có cùng trục $(\mathbf{O}, \mathbf{V}_x)$, cùng bán kính $R_i$ và cùng góc $\theta$ thực chất là **1 nhát chấn duy nhất** (ví dụ bản lề có lỗ khoét giữa). Phải gom nhóm theo `collinear_group_id` để không đếm sai số nhát chấn và không tách làm 2 bước va chạm nhau (`[P09_Yang2021, p.6]`, `[P16_Slyadnev2026, p.6-8]`).
5. **Tấm có hàng trăm lỗ đột lưới thông gió (`Perforated Panels`):** Giữ nguyên toàn bộ mặt trụ lỗ đột trong AAG và lưới mô phỏng sẽ làm chậm gấp 10–50×. Phải tách danh sách `hole_bound` ngay ở bước `U1` và **tạm loại trừ (defeature) lỗ không cắt qua đường chấn** trước khi đưa vào `U3` mô phỏng va chạm (`[P16_Slyadnev2026, p.13-14]`).
6. **Gập gấu 180° kín (`Closed Hem`):** Hai mặt phẳng song song cùng phía cách nhau $t_d = t$ (khe hở 0) có thể bị `raycast` nhầm là độ dày $2t$. Phải ưu tiên lấy **giá trị nhỏ nhất khác 0 có tần suất cao nhất** trong histogram cạnh chiều dày (`[P09_Yang2021, p.5]`), không lấy khoảng cách tia xa nhất!

---

## 5. Phân Tầng Kiến Trúc & Ranh Giới Bản Quyền

| Thành phần | Vị trí triển khai | Công nghệ / License | Dữ liệu trao đổi |
| :--- | :--- | :--- | :--- |
| **STEP Reader, XCAF, AAG, Skin Separator, Feature Extractor** | `sidecar-g2-overlay/backend/src/machine_sim/` (Python Sidecar `127.0.0.1:8000`) | Python + `pythonocc-core` / `OCCT` (**`LGPL-2.1` cô lập tuyệt đối**) | Nhận file `.STEP` qua HTTP `POST /api/v2/step/analyze`; trả JSON `SheetMetalAnalysisResult`. |
| **DTO Hợp đồng dữ liệu** | `repo-contracts/src/Pressbrake.Contracts/Dto/` | `.NET 10` (`Owner IP`, 0 LGPL) | `StepPartSummaryDto`, `BendFeatureDto`, `FlangeFaceDto`. |
| **Kiểm tra công nghệ & Hậu xử lý** | `repo-core/src/Pressbrake.Calculation/` | `.NET 10` (`Owner IP`, 0 LGPL) | Ánh xạ `BendFeatureDto` sang `BendSnapshot` (`TargetAngleDeg = β`), kiểm tra tỉ số $V/t$, gán danh sách dao ứng viên. |
| **Hiển thị cây BOM & Highlight mặt 3D** | `repo-hmi` (Avalonia 11) | `.NET 10` (`MIT/Apache/BSD`) | Hiển thị danh sách đường chấn, cho phép người dùng chọn lại `Base Web Face` nếu cần. |

---

## 6. Bộ Test Số Mẫu (`Unit-Test Oracle`)

*(Đã kiểm chứng tự động bằng [`tools/verify_formulas.py`](../tools/verify_formulas.py))*

| Test Case | Đầu vào | Kết quả chuẩn (`Oracle`) | Sai số cho phép |
| :--- | :--- | :--- | :---: |
| **`T01-1` Mép cắt nghiêng (`P16 p.5`)** | $t = 2.0\text{ mm}$, $\alpha_{\text{cut}} = 90^\circ$ | $x = 2.0000\text{ mm}$ | $\pm 10^{-6}\text{ mm}$ |
| **`T01-2` Mép cắt nghiêng $120^\circ$ (`P16 p.5`)** | $t = 2.0\text{ mm}$, $\alpha_{\text{cut}} = 120^\circ$ (hoặc $60^\circ$) | $x = 2.3094\text{ mm}$ | $\pm 10^{-4}\text{ mm}$ |
| **`T01-3` Tạo hình có cắt `Row 1` (`P04 Table 1 p.8`)** | $\tau=100, Y_s=210\text{ MPa}, t=2, h=10\text{ mm}, K_d=1/3$, `#IIE=3` ($TL_{\text{IIE}}=130, TL_{\text{CIE}}=30, TL_{\text{CEE}}=0$) | $H_1 = 0.6667\text{ mm}$, $H_2 = 9.3333\text{ mm}$, $F_s = 26000.0\text{ N}$, $F_d = 4200.0\text{ N}$, $F_h = 5200.0\text{ N}$ | $\pm 0.1\text{ N}$ |
| **`T01-4` Tạo hình thuần `#IIE=0` `Row 2` & `Row 3` (`P04 Table 1 p.8`)** | (a) `Row 2` (`#IIE=0`, $TL_{\text{IIE}}=0, TL_{\text{CIE}}=62.83$); (b) `Row 3` (`#IIE=1`, $TL_{\text{IIE}}=50, TL_{\text{CIE}}=71$) | (a) **$H_1 = 0.0\text{ mm}, H_2 = 10.0\text{ mm}$**, $F_s = 0$, $F_d = 8796.2\text{ N}$ (`Table 1` làm tròn `8800`), $F_h = 1759.2\text{ N}$; (b) $H_1 = 0.6667, H_2 = 9.3333$, $F_s = 10000, F_d = 9940, F_h = 2000\text{ N}$ | $\pm 5\text{ N}$ (làm tròn $\pi$) |
| **`T01-5` Lọc ống kín vs tấm lốc (`P05, P16`)** | Ống tròn khép kín $\sum \Delta\psi = 360^\circ$ vs máng chữ C hở khe | Ống $\to$ `CLOSED_TUBE` (từ chối trải phẳng); Máng hở $\to$ `ROLLED_OPEN` (`cc(G\τ)=2`) | Exact enum |
| **`T01-6` Benchmark thực tế STEP AP242 (`P08, P09, P16`)** | Chi tiết tủ hộp chuẩn 4–12 đường chấn, có 2 lỗ khoét & 1 relief | Độ chính xác nhận diện bend/flange $= 100\%$, thời gian `< 1.5 s` / part trên CPU chuẩn | $\le 1.5\text{ s}$ |
