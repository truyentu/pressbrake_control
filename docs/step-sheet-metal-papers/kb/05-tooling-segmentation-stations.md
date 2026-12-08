# 05 — Chọn Dao Tự Động (`5 Mẫu Va Chạm`, `C-Feature`, `SCP`), Ghép Đoạn Dao + Tai Sừng (`Horn`) & Bố Trí Đa Trạm Tọa Độ `z_i`

**Chặng áp dụng:** `CAM-U5` (Chọn bộ chày/cối tối thiểu hóa số trạm, ghép đoạn dao chấn hộp có tai sừng, và xếp tọa độ `z_i` đa trạm trên bàn máy tối ưu quãng đường công nhân & cân bằng võng dầm).  
**Tài liệu gốc đã đọc sâu (4 bài chính + 4 bài liên kết chéo):**  
`P22_AlvaGupta2001`, `P23_Duflou2005CIRP`, `P24_Nguyen2005`, `P25_Verlinden2007` *(+ liên kết chéo `P14_Salem2017`, `P19_WangBourne1997`, `P20_Gupta1998`, `P21_Duflou2005SotA`)*.  
**Quy ước chung:** Tuân thủ tuyệt đối [`00-notation-and-frames.md`](./00-notation-and-frames.md).

---

## 1. Đầu Vào / Đầu Ra & Cấu Trúc Dữ Liệu

### 1.1. Đầu vào (`Input`)
- Đồ thị mặt bích `FlangeBendGraph` + thông số công nghệ `(material, t, R_i, β, L_b, F_b/b)` của từng đường chấn.
- Thư viện dao máy chấn xưởng (`ToolCatalog`: biên dạng 2D chày/cối, góc mũi $\alpha_p$, bán kính $R_p$, tải giới hạn `kN/m`, chiều cao đóng `ShutHeightMm`, danh sách **`C-Features`**, tồn kho đoạn dao tiêu chuẩn & tai sừng `LeftHorn / RightHorn`).
- Thông số bàn máy (`BedLengthMm`, khoảng cách 2 xi-lanh $L_c$, điểm neo tâm cân bằng lực).

### 1.2. Cấu trúc Dữ liệu Cốt lõi (`Data Structures`)

```csharp
// Khớp trực tiếp với repo-contracts/Dto/UiV2StepAndSequenceDtos.cs & MultiStationCollisionEvaluator.cs
public sealed record PunchCFeature(
    int CSide,                    // -1 (phía trước/công nhân -X) hoặc +1 (phía sau +X) [P23 Fig. 1, 3]
    double CDepthMm,              // độ sâu hốc lõm có dấu theo trục X
    double CLowMm,                // cao độ đáy hốc tính từ mũi chày (+Y lên trên)
    double CHighMm                // cao độ đỉnh hốc tính từ mũi chày
);

public sealed record ToolCatalogEntry(
    string ToolId,
    string Kind,                  // "PUNCH" | "DIE"
    double TipAngleDeg,           // α_p hoặc α_d
    double TipRadiusMm,           // R_p hoặc R_d
    double? DieOpeningVMm,        // V (w_0) cho cối
    double ShutHeightMm,          // bắt buộc đồng nhất giữa các trạm cùng setup! [P21 p.18, P23 p.3]
    double MaxLoadKnPerM,         // giới hạn tải trọng dao [kN/m]
    bool HasHornEndSegments,      // hỗ trợ tai sừng 2 đầu cho hộp kín
    IReadOnlyList<PunchCFeature> CFeatures,
    double ShopPreferenceScore,   // điểm ưu tiên [0,1] theo tần suất sử dụng xưởng [P24 p.4]
    IReadOnlyDictionary<int, int> SegmentStockByLengthMm // ví dụ {500:2, 200:2, 100:2, 50:2, 25:2, 15:2, 10:2}
);

public sealed record MultiStationLayoutPlan(
    IReadOnlyList<ToolStationSegmentDto> Stations, // ZStartMm, LengthMm, FlippedOrientation, HornClearanceMm, SegmentLengthsMm
    double TotalOperatorWalkMm,                    // D_walk = Σ |z_{S_{k+1}} - z_{S_k}| [P25 Eq. 3]
    bool BalancedCenterDeflection,                 // True nếu trạm dài nhất/tải lớn nhất nằm gần tâm L_bed/2
    string SolverMode                              // "ENUM_P" | "ENUM_C" | "MULTI_START_INS"
);
```

---

## 2. Thuật Toán & Pseudocode Cài Đặt

### 2.1. Chọn Dao 3 Pha (`Preselection + SCP → Refined Selection → Similarity Merge`, `[P23]` + `[P24]`)

```python
def select_and_optimize_tooling(part: FoilPart, catalog: list[ToolCatalogEntry]) -> ToolSelectionPlan:
    # PHA 1 — SƠ TUYỂN CÔNG NGHỆ & 5 MẪU VA CHẠM CỤC BỘ [P23 p.1-3, P24 p.2-5]
    # 1a. Lọc công nghệ (Hard Tech Constraints):
    #     - Kỹ thuật (Air bend vs Hem special die)
    #     - Tải trọng: F_b / b <= tool.MaxLoadKnPerM
    #     - Hình học góc/bán kính: punch.TipAngleDeg < beta_load; 6*t <= die.V <= 12*t; min_flange >= 0.7*die.V
    # 1b. Khớp đồ thị con đa thức nhận diện 5 Mẫu Va Chạm Cục Bộ [P23 Fig. 2 p.3]:
    #     (1) Z (α*β < 0): chạm cối/bàn TRƯỚC chấn -> cối thân mảnh / cối cao
    #     (2) U (α*β > 0): chạm chày/dầm SAU chấn -> chày cổ ngỗng C-Feature đủ [C-low, C-high, C-depth]
    #     (3) Inner face (đường chấn trong lỗ kín): chày mảnh / horn / tool windowing
    #     (4) Ω (α1*β1<=0, αn*βn<=0, αi*α_{i+1}>0): chạm 2 phía -> chày cao cổ hẹp / cổ ngỗng 2 phía
    #     (5) Hidden corner (αi*βi>0, α1*α2>0, ∠(α1,α2)<=90°): chạm cạnh bên -> Horn punch
    local_details = match_5_local_collision_patterns(part.flange_bend_graph)

    # 1c. Nối ràng buộc Hard B (nhị phân) ⊙ Soft P (ưu tiên xưởng) -> Ma trận B' [P24 Fig. 1 p.4-5]
    B = build_hard_feasibility_matrix(part.bends, catalog, local_details)  # verify 3D collision sơ bộ
    P = build_preference_matrix(part.bends, catalog)                       # lịch sử + cùng lot + cùng part
    B_prime = mask_and_binarize(B, P, min_pref_threshold=0.05)

    # 1d. Giải bài toán Phủ Tập (Set Covering Problem — SCP) [P23 p.3, P24 p.6]:
    #     min Σ c_j x_j  s.t.  Σ a_ij x_j >= 1 (mọi bend i), ràng buộc cùng ShutHeightMm (Common Shut Height!)
    initial_assignment = solve_scp_common_shut_height(B_prime, catalog)

    # PHA 2 — TINH CHỈNH TRONG BRANCH-AND-BOUND TRÌNH TỰ CHẤN [P23 Fig. 5 p.4, P24 p.5-7]
    # Khi kb/04 gặp va chạm tại nút bend i:
    #   - Trích xuất hộp cắt InterferenceRegion3D (X_min..X_max, Y_min..Y_max, Z_min..Z_max) [P23 Fig. 1b p.2]
    #   - Truy vấn C-Feature:
    #       [(C-side == -1) AND (C-depth >= X_max_neg) AND (C-low <= Y_min) AND (C-high >= Y_max)]
    #       OR [(C-side == +1) AND (C-depth <= X_min_pos) AND (C-low <= Y_min) AND (C-high >= Y_max)]
    #   - Nếu tìm được dao đã có trong setup -> tool_penalty = 0
    #   - Nếu phải mở trạm mới -> cộng penalty theo PreferenceScore
    #   - Nếu không có dao nào thỏa -> trả về penalty = +inf để cắt tỉa nhánh trình tự!
    sequence, refined_assignment = run_integrated_sequencing_with_refinement(part, initial_assignment, catalog)

    # PHA 3 — GỘP DAO TƯƠNG ĐỒNG (EUCLIDEAN SIMILARITY) + SCP LẦN 2 [P23 p.3-4, P24 p.5]
    # Tính khoảng cách Euclid giữa vector đặc trưng hình học dao (height, C-high, C-depth, tip_angle)
    # Thử thay thế dao ít dùng bằng dao gần nhất đã có trong setup -> kiểm tra va chạm lại -> giải SCP tối giản
    final_assignment = merge_similar_tools_and_rescore_scp(part, sequence, refined_assignment, catalog)
    return final_assignment
```

### 2.2. Ghép Đoạn Dao Chấn Hộp + Tai Sừng (`Bounded Knapsack DP` — `[P20 p.11-12]`, `[P21 Fig. 13 p.18]`)

```python
def synthesize_tool_segments(
    bend_length_mm: float,
    box_inner_width_mm: Optional[float],
    sheet_t_mm: float,
    stock: list[tuple[int, int]],     # [(len_mm, qty_in_stock), ...]
    use_horns: bool,
    horn_len_mm: int = 100,
    side_clearance_mm: float = 3.0,
) -> list[int]:
    # Ràng buộc độ dài trạm dao hợp lệ [P20 p.11-12, Gap 2]:
    # L_min = ceil(L_b - 2*t) (tránh để hụt đầu tôn quá 2t)
    # L_max = floor(W_box - 2*side_clearance) nếu nằm giữa 2 thành hộp đã gập, ngược lại lấy L_b + 50
    l_min = math.ceil(max(10.0, bend_length_mm - 2.0 * sheet_t_mm))
    l_max = math.floor(box_inner_width_mm - 2.0 * side_clearance_mm) if box_inner_width_mm else math.ceil(bend_length_mm + 50.0)
    if l_min > l_max:
        raise ToolingInfeasibleError(f"Box clearance conflict: L_min={l_min} > L_max={l_max}")

    # Nếu cần tai sừng 2 đầu cho hộp kín 4 cạnh: dành sẵn LeftHorn + RightHorn đặt ra 2 mép ngoài cùng
    middle_min = max(0, l_min - 2 * horn_len_mm) if use_horns else l_min
    middle_max = l_max - 2 * horn_len_mm if use_horns else l_max

    # Quy hoạch động Bounded Subset-Sum tối thiểu hóa SỐ MỐI GHÉP (count), tie-break chọn tổng chiều dài lớn nhất <= middle_max
    middle_segs = bounded_min_count_dp(middle_min, middle_max, stock)
    return ([horn_len_mm] + middle_segs + [horn_len_mm]) if use_horns else middle_segs
```

### 2.3. Bố Trí Tọa Độ `z_i` Đa Trạm Trên Bàn Máy (`EnumC` + `Multi-Start INS`, `[P25_Verlinden2007, Sec. 3, p.9-13]`)

```python
def optimize_multi_station_z_layout(
    stations: list[StationSpec],   # mỗi trạm i có (w_i, l_i, r_i, max_force_kn)
    station_sequence: list[int],   # S = [s_1, ..., s_m] từ trình tự chấn kb/04
    bed_length_mm: float,
    nw_center_fixed: int = 1,      # cố định 1 trạm lớn/lực cao nhất vào giữa để chống võng lệch tâm [P25 Table 1 p.12]
) -> MultiStationLayoutPlan:
    def compute_z_coords(perm: list[int]) -> tuple[dict[int, float], float]:
        # Đặt sát nhau tối đa thỏa mãn đồng thời Eqs. (1)-(2) [P25 p.9-10]:
        # z_{π_1} = l_{π_1} + w_{π_1}/2
        # z_{π_k} = z_{π_{k-1}} + w_{π_{k-1}}/2 + max(r_{π_{k-1}}, l_{π_k}) + w_{π_k}/2
        z = {}
        for k, st_id in enumerate(perm):
            st = stations[st_id]
            if k == 0:
                z[st_id] = st.l_i + st.w_i / 2.0
            else:
                prev = stations[perm[k - 1]]
                z[st_id] = z[perm[k - 1]] + prev.w_i / 2.0 + max(prev.r_i, st.l_i) + st.w_i / 2.0
        total_span = z[perm[-1]] + stations[perm[-1]].w_i / 2.0 + stations[perm[-1]].r_i
        # Dịch toàn bộ cụm layout vào chính giữa bàn máy (L_bed - total_span) / 2 để cân bằng xi-lanh Y1/Y2
        shift = (bed_length_mm - total_span) / 2.0
        z_centered = {k: v + shift for k, v in z.items()}
        return z_centered, total_span

    # Với n <= 8: liệt kê toàn bộ EnumP/EnumC mất < 1 s [P25 p.12]
    # Với n > 8 (tối đa 10 trạm thực tế): chạy Multi-Start Descent (8 seeds) dùng lân cận INS ((n-1)^2 láng giềng -> 47/48 tối ưu, ARD 0.02% [P25 Table 2 p.13])
    best_perm = solve_enum_c_or_multistart_ins(stations, station_sequence, nw_center_fixed, compute_z_coords)
    z_map, span = compute_z_coords(best_perm)
    if span > bed_length_mm:
        raise BedLengthExceededError(f"Required multi-station span {span:.1f} mm > bed {bed_length_mm:.1f} mm -> split into 2 setups")
    d_walk = sum(abs(z_map[station_sequence[k + 1]] - z_map[station_sequence[k]]) for k in range(len(station_sequence) - 1))
    return pack_layout_plan(best_perm, z_map, d_walk)
```

---

## 3. Công Thức Đã Kiểm Chứng & Trích Dẫn Nguồn

| Hạng mục | Công thức toán học | Trích dẫn chính xác |
| :--- | :--- | :--- |
| **Bài toán Phủ Tập Chọn Dao (`SCP`)** | $\min \sum_{j \in \mathcal{T}} c_j x_j \quad \text{s.t.} \quad \sum_{j \in \mathcal{T}} a_{ij} x_j \ge 1\;\; \forall i \in \mathcal{B},\;\; x_j \in \{0,1\}$ | `[P23_Duflou2005CIRP, p.3]`, `[P24_Nguyen2005, p.4-6]` |
| **Truy vấn hốc cổ ngỗng `C-Feature`** | `[(C-side = -1) ∧ (C-depth ≥ X_max) ∧ (C-low ≤ Y_min) ∧ (C-high ≥ Y_max)] ∨ [(C-side = +1) ∧ (C-depth ≤ X_min) ∧ ...]` | `[P23_Duflou2005CIRP, p.2-3, Figs. 1 & 3]` |
| **Bất đẳng thức không giao đa trạm `z_i`** | $z_j \ge z_i + \dfrac{w_i + w_j}{2} + l_j$ và $z_i \le z_j - \dfrac{w_i + w_j}{2} - r_i \iff z_j - z_i \ge \dfrac{w_i + w_j}{2} + \max(r_i, l_j)$ | `[P25_Verlinden2007, p.9, Eqs. 1-2]` |
| **Hàm mục tiêu quãng đường công nhân** | $\min D_{\text{walk}} = \sum_{k=1}^{m-1} \left|z_{S_{k+1}} - z_{S_k}\right|$ | `[P25_Verlinden2007, p.9, Eq. 3]` |
| **Số tổ hợp của `EnumC` & hiệu năng `INS`** | $2^{\lfloor n_w/2 \rfloor}(n - n_w)!$; cố định $n_w=1$ trạm dài nhất ở tâm chỉ tăng `10.43%` quãng đường (`EnumT` tăng `54.84%`); `INS` đạt **`47/48` tối ưu (`ARD 0.02%`)** trong `< 1 s` | `[P25_Verlinden2007, p.11-13, Tables 1-2]` |
| **Chặn dài/ngắn đoạn dao hộp & tương thích ghép** | $L_{\min} = L_b - \text{tol}$, $L_{\max} = G_r + G_l + L_b - \text{clearance}$; tương thích đa trạm: $X_j - X_i \le X_{Rj,i}$ & $X_i - X_j \le -X_{Lj,i}$ | `[P20_Gupta1998, p.11-12]` |
| **Tối ưu hình học chày tham số (MILP)** | Chuyển ràng buộc không giao đoạn 2D `OR` ($u_A<0 \lor u_A>1 \lor u_B<0 \lor u_B>1$) sang `AND` bằng Big-$M$ ($I_1+I_2+I_3+I_4=3$, $T_1+T_2+T_3=2$), tỉa 75% ràng buộc nhờ phân đôi cạnh A/B | `[P22_AlvaGupta2001, p.5-9]` |
| **Lập lịch cụm nhiều lệnh (`TPP / GTSP / VNS`)** | `VNS` 5 lân cận (`swap/shift task/job/sheet`) giảm **`50.7%`** thời gian đổi dao và **`5.6%`** makespan trong `< 1 s` | `[P25_Verlinden2007, p.31-33, Tables 8-9]` |

---

## 4. Các Bẫy Công Nghiệp & Trường Hợp Biên (`Industrial Pitfalls`)

1. **Bẫy khác chiều cao đóng giữa các trạm (`Mismatched Common Shut-Height`):** Trên cùng một hành trình dầm trên của máy chấn, mọi trạm lắp song song **BẮT BUỘC phải có cùng chiều cao chày và cùng chiều cao cối** (hoặc dùng đế nâng `Die Riser / Adapter` bù đủ chiều cao) (`[P21_Duflou2005SotA, p.18]`, `[P23_Duflou2005CIRP, p.3]`). Nếu bỏ qua ràng buộc này, khi dập ở trạm ngắn, trạm dài hơn bên cạnh sẽ **đâm chày thẳng xuống cối gây nổ vỡ dao**!
2. **Bẫy đặt trạm lực lớn ra sát mép ngoài bàn máy (`Asymmetric Ram Deflection`):** Dù đặt trạm dài nhất ra ngoài biên có thể giảm vài cm quãng đường đi bộ, lực chấn lớn lệch tâm gây xoắn lệch xi-lanh `Y1–Y2` và hỏng dẫn hướng dầm. Luôn ưu tiên chế độ **`EnumC` ($n_w = 1$)** khóa trạm lực/chiều dài lớn nhất gần tâm bàn máy (`[P25_Verlinden2007, p.12, Table 1]`).
3. **Bẫy chày cổ ngỗng quá mảnh bị gãy khi chịu lực (`Punch Tonnage Strength`):** Chày cổ ngỗng có hốc `C-Feature` sâu hoặc cổ cao (`high gooseneck`) có tải giới hạn `MaxLoadKnPerM` thấp hơn chày thẳng tới **50–70%** (ví dụ chỉ `300–500 kN/m` thay vì `1000 kN/m`). Luôn đối chiếu $F_b / b \le \text{MaxLoadKnPerM}$ của đúng biên dạng dao (`[P22_AlvaGupta2001, p.2]`, `[P23 p.2]`).
4. **Bẫy quên kiểm tra chiều dày khe ghép đoạn dao & tai sừng đảo chiều:** Khi xếp đoạn `[LeftHorn, seg_1, ..., RightHorn]`, phải đảm bảo 2 tai sừng nằm đúng hai đầu ngoài cùng và chiều tai hướng ra ngoài để tránh cấn thành hộp bên trong; đồng thời kiểm tra tổng chiều dài đoạn cộng dồn không vượt tồn kho thực tế trong tủ dao xưởng!
5. **Bẫy khoảng hở trái/phải $l_i, r_i$ bất đối xứng:** Đổi vị trí 2 trạm `[2, 1] ↔ [1, 2]` làm thay đổi khoảng cách tâm vì $\max(r_2, l_1) \ne \max(r_1, l_2)$ (`[P25 p.10]`). Phải luôn tính lại toàn bộ tọa độ $z_i$ mỗi khi hoán vị trạm trong thuật toán `INS/GPI`.

---

## 5. Phân Tầng Kiến Trúc & Ranh Giới Bản Quyền

| Thành phần | Vị trí triển khai | Công nghệ / License | Ghi chú ranh giới |
| :--- | :--- | :--- | :--- |
| **5 Local Pattern Matcher, C-Feature Query, SCP Solver, Tool Segmentation DP, Multi-Station `z_i` Optimizer (`EnumC/INS`)** | `repo-core/src/Pressbrake.Simulation.Geometry/` & `Pressbrake.Planning/` (mở rộng `MultiStationCollisionEvaluator.cs`) | Thuần `.NET 10` (`Owner IP`, **0 `LGPL-2.1`**) | Hoàn toàn độc lập với OCCT (`LGPL-2.1` cô lập trong Python Sidecar `127.0.0.1:8000`); sử dụng trực tiếp `ToolStationSegmentDto` (`StationId, PunchId, DieId, ZStartMm, LengthMm, FlippedOrientation, HornClearanceMm, SegmentLengthsMm`). |
| **Trích xuất tự động `C-Feature` từ biên dạng DXF/STEP của catalog dao** | Python Sidecar (`127.0.0.1:8000`, offline STEP importer) hoặc C# 2D polygon concave-vertex detector (`[P23 p.3]`) | `.NET 10` (ưu tiên cho DXF 2D) / Sidecar `LGPL-2.1` OCCT (chỉ nếu nhập dao dạng STEP 3D) | Phát hiện đỉnh lõm đa giác 2D không cần OCCT $\Rightarrow$ giữ trong `repo-core`; mọi bước đọc `.STEP` của dao phải đi qua Python Sidecar `LGPL-2.1`. |
| **Giao diện Setup Trạm Dao & Bản vẽ Ghép Đoạn (`Tooling Setup Sheet`)** | `repo-hmi` (Avalonia 11) | `.NET 10` (`MIT/Apache/BSD`) | Hiển thị sơ đồ bố trí trạm trên thanh thước `0..L_bed`, đánh dấu màu từng đoạn `[100H, 100, 40, 100H]` và kiểm tra `Common Shut-Height`. |

---

## 6. Bộ Test Số Mẫu (`Unit-Test Oracle`)

*(Đã kiểm chứng tự động 100% PASS trong [`tools/verify_formulas.py`](../tools/verify_formulas.py))*

| Test Case | Tham số đầu vào | Kết quả chuẩn (`Oracle`) | Sai số cho phép |
| :--- | :--- | :--- | :---: |
| **`T05-1` Bố trí 2 trạm `P25_Verlinden2007 p.10`** | Trạm 1: $w_1=100, l_1=90, r_1=70$; Trạm 2: $w_2=80, l_2=80, r_2=50$; trình tự $S=[1, 2, 1]$ | Thứ tự `[2, 1]`: $z_2=120.0, z_1=300.0, D_{\text{walk}}=360.0\text{ mm}$; Thứ tự **`[1, 2]`**: $z_1=140.0, z_2=310.0, D_{\text{walk}}=\mathbf{340.0\text{ mm}}$ (tối ưu) | $\pm 10^{-6}\text{ mm}$ |
| **`T05-2` Ghép đoạn chuẩn `repo-core` DP** | Hộp lọt lòng $W_{\text{box}}=350\text{ mm}$, $c_{\text{side}}=3\text{ mm} \Rightarrow L \in [340, 344]$; kho `[500, 200, 100, 50, 25, 15, 10]` (mỗi loại 2 cái) | **`4` đoạn:** `[200, 100, 25, 15]`, tổng $= 340\text{ mm}$ | Exact sum & min count |
| **`T05-3` Ghép đoạn hộp có 2 tai sừng (EU Set)** | Hộp $W_{\text{box}}=350\text{ mm}$, `LeftHorn=100`, `RightHorn=100`, kho giữa `[200,100,50,40,20,15,10]` | **`[100H, 100, 40, 100H]`**, tổng $= 340\text{ mm}$ (2 đoạn giữa) | Exact |
| **`T05-4` Truy vấn `C-Feature` (`P23 Fig. 1 p.2`)** | Vùng cắt phía `-1`: $X \in [-10, -2.1213]$, $Y \in [46.3887, 54.9744]$ | Chày cổ ngỗng thỏa mãn `C-side=-1`, `C-depth >= -2.1213`, `C-low <= 46.3887`, `C-high >= 54.9744` $\Rightarrow$ **`PASS`** | $\pm 0.001\text{ mm}$ |
| **`T05-5` Khóa an toàn `Common Shut-Height`** | 2 trạm cùng setup có `PunchHeight = 120 mm` và `160 mm` (không có riser) | Từ chối gộp chung setup, yêu cầu chọn lại chày cùng chiều cao hoặc tách 2 setup riêng | Exact reject |
