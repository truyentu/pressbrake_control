# 04 — Tối Ưu Trình Tự Chấn (`Branch-and-Bound / A* / Fuzzy`), 7 Luật `PART-S`, Lập Kế Hoạch Cữ Sau `CPF` (`X, R, Z1, Z2`) & Chuyển Đổi Dung Sai

**Chặng áp dụng:** `STEP-3D-U4` & `CAM-U5` (Tự động sinh trình tự chấn tối ưu đa tiêu chí, hoạch định ngón cữ sau 2 điểm/góc nghiêng + `X-Retract`, và kiểm chứng/cắt tỉa theo dung sai bản vẽ).  
**Tài liệu gốc đã đọc sâu (5 bài chính + 4 bài liên kết chéo):**  
`P17_DeVin1994`, `P18_Ong1997`, `P19_WangBourne1997`, `P20_Gupta1998`, `P21_Duflou2005SotA` *(+ liên kết chéo `P16_Slyadnev2026`, `P23_Duflou2005CIRP`, `P24_Nguyen2005`, `P37_BenDFM2025`)*.  
**Quy ước chung:** Tuân thủ tuyệt đối [`00-notation-and-frames.md`](./00-notation-and-frames.md) *(LƯU Ý: `P20` gọi độ sâu cữ là `Y-gage` và ngang bàn là `X-gage` — trong chuẩn máy chấn của ta là **`X`** và **`Z`**!)*.

---

## 1. Đầu Vào / Đầu Ra & Cấu Trúc Dữ Liệu

### 1.1. Đầu vào (`Input`)
- Đồ thị mặt bích `FlangeBendGraph` + danh sách `bends` (đã gom `collinear_group_id`) từ `kb/01` & `kb/02`.
- Bộ kiểm tra va chạm nhanh `evaluate_bend_step_collision()` & `check_part_extraction()` từ `kb/03`.
- Tập dao sơ tuyển & hàm tinh chỉnh dao (`PreselectedToolSet`, `refine_tool_on_collision()`) từ `kb/05`.
- Thông số dung sai bản vẽ (`CriticalToleranceSpec`: danh sách kích thước giữa cặp mặt/cạnh $L_k \pm \text{tol}_k$) và sai số đặc trưng máy chấn $(\Delta L, \Delta P, \Delta\alpha)$.
- Tham số cấu hình cữ sau máy chấn (`BackgaugeConfig`: số trục `X1/X2, R, Z1/Z2`, giới hạn hành trình, bề rộng đầu ngón $2 c_f$, tốc độ rút `X-Retract`).

### 1.2. Cấu trúc Dữ liệu Cốt lõi (`Data Structures`)

```csharp
// Tương thích trực tiếp với repo-contracts/Dto/UiV2StepAndSequenceDtos.cs
public sealed record CandidatePositioningFeature(
    string CpfId,
    int EdgeId,
    int HostFlangeId,
    string StopKind,              // "EDGE_STOP" | "LAY_ON_FACE" | "INTERNAL_SLOT_EDGE"
    double XDepthMm,              // tọa độ trục X (+X về phía sau tâm rãnh V)
    double RHeightMm,             // cao độ trục R so với mặt trên cối
    double ValidZMinMm,           // đoạn chiếu hợp lệ dọc trục Z sau khi trừ lỗ/vát/che khuất
    double ValidZMaxMm,
    bool RequiresXRetract,        // True nếu phôi vung xuống/lùi khi dập -> lùi cữ tại Pinch Point
    double StabilityScore         // điểm ổn định mờ [0, 1] [P18]
);

public sealed record BackgaugePoseDto(
    double X1Mm,
    double X2Mm,                  // X1 == X2 khi tỳ song song; X1 != X2 khi tỳ cạnh nghiêng
    double RMm,
    double Z1Mm,
    double Z2Mm,
    bool RetractEnabled,
    double RetractDistanceMm,
    string CpfId
);

public sealed record PlannedBendStepDto(
    int SequenceOrder,            // 1..N (thứ tự gập thuận từ phẳng -> 3D)
    string BendId,
    string StationId,
    string OperatorAction,        // "NONE" | "ROTATE_Z_180" | "FLIP_PART" | "MOVE_STATION"
    BackgaugePoseDto Backgauge,
    double RemainingTolMarginMm,  // độ dư dung sai nhỏ nhất sau chuyển đổi [P17 p.6]
    double StepCost
);
```

---

## 2. Thuật Toán & Pseudocode Cài Đặt

### 2.1. Tìm Kiếm Mở Ngược `Branch-and-Bound / Weighted A*` Tích Hợp Va Chạm, Cữ Sau & Dung Sai (`[P17]` + `[P18]` + `[P19]` + `[P21]` + `[P24]`)

Mở ngược từ trạng thái **3D hoàn chỉnh → Phẳng 2D** hiệu quả hơn gấp bội so với gập thuận vì các va chạm gắt nhất xảy ra ở các bước cuối cùng (`[P17 p.2]`, `[P16 p.9-10]`, `[P21 p.12, 14]`).

```python
def plan_optimal_bend_sequence(part: FoilPart, tools: PreselectedTools, tols: list[TolSpec], bg_cfg: BackgaugeConfig) -> list[PlannedBendStepDto]:
    # BƯỚC 0: Tiền xử lý ràng buộc thứ tự cứng & luật đặc trưng [P19 Table 1 p.29, P17 p.7]
    # - Gom các đường chấn đồng trục bắt buộc (essential collinear bends) thành 1 siêu-nút [P19 p.8, P17 Rule 1]
    # - Nhận diện đặc trưng kênh (-,+,+)/(+,-,-) -> ép ràng buộc (* b2 * b1 *) & (* b2 * b3 *) [P19 p.9]
    # - Tách Hem thành cặp thứ tự cứng: Pre-bend (30°) -> Flattening (180°) [P19 p.10, kb/07]
    hard_precedence = extract_feature_precedence_constraints(part)

    root = SearchState(
        bent_set=frozenset(part.all_bend_groups),  # bắt đầu từ 3D đã gập hết
        tol_budget=init_tolerance_tree(tols),       # ngân sách dung sai ban đầu [P17 p.6]
        g_cost=0.0,
        last_orientation=None,
        last_station=None,
        steps_rev=[]
    )
    best_solution = None
    best_g = float("inf")
    open_pq = PriorityQueue()
    open_pq.push(root, priority=0.0)

    while not open_pq.empty():
        state = open_pq.pop()
        # Cắt tỉa Branch-and-Bound theo chặn trên g_best [P21 p.12-13]
        if state.g_cost >= best_g:
            continue
        if len(state.bent_set) == 0:
            best_g = state.g_cost
            best_solution = list(reversed(state.steps_rev))  # đảo ngược thành trình tự gập thuận 1..N
            continue

        # Duyệt từng nhóm đường chấn ứng viên có thể là "nhát chấn cuối cùng" của trạng thái hiện tại
        for b_group in state.bent_set:
            if violates_hard_precedence(b_group, state.bent_set, hard_precedence):
                continue

            # Thử tối đa 2 hướng gá phôi (phía trái/phải đặt về phía cữ sau)
            for orientation in ["SIDE_A_TO_GAUGE", "SIDE_B_TO_GAUGE"]:
                # (1) HARD REJECT 1 — Kiểm tra cữ sau CPF (X1, X2, R, Z1, Z2) [P17 p.5-6, P20 p.19-20]
                cpf = select_best_backgauge_cpf(part, state.bent_set, b_group, orientation, bg_cfg)
                if cpf is None:
                    continue  # không có cạnh tỳ ổn định -> cắt nhánh

                # (2) HARD REJECT 2 — Chuyển đổi dung sai ngược Worst-Case [P17 p.6]
                ok_tol, next_tol_budget, min_margin = propagate_tolerance_backward(
                    state.tol_budget, b_group, cpf, part.process_errors
                )
                if not ok_tol:
                    continue  # vi phạm tol3 hoặc tol_prev <= 0 -> cắt nhánh ngay

                # (3) HARD REJECT 3 — Va chạm góc quét động + Overbend + Rút phôi [kb/03]
                station_id, tool_penalty = assign_or_refine_tool(part, state.bent_set, b_group, orientation, tools)
                if station_id is None:
                    continue  # gán phạt +inf, cắt nhánh [P23 p.4, P24 p.5]

                # (4) Tính chi phí gia tăng Δg kết hợp 7 luật PART-S + Fuzzy Ong 1997 + Radin/Duflou [P17, P18, P21]
                delta_g = compute_step_cost(
                    state, b_group, orientation, station_id, tool_penalty, cpf, part
                )
                new_g = state.g_cost + delta_g
                if new_g >= best_g:
                    continue

                # (5) Hàm heuristic ước lượng chi phí còn lại h(s) & weighted A* [P21 Eq. 6-7 p.12]
                h_est = estimate_remaining_cost(state.bent_set - {b_group}, tools)
                depth = len(part.all_bend_groups) - len(state.bent_set) + 1
                f_val = (0.65 * new_g + 0.35 * h_est) / (depth ** 1.0)  # thiên tìm sâu nhanh ra nghiệm khả thi đầu tiên

                open_pq.push(make_next_state(state, b_group, next_tol_budget, new_g, ...), priority=f_val)

    return best_solution
```

### 2.2. Lập Kế Hoạch Ngón Cữ Sau `CPF` (`X1, X2, R, Z1, Z2`) — 2 Điểm & Rút Cữ (`[P17]`, `[P18]`, `[P20]`)

```python
def select_best_backgauge_cpf(part, bent_set, bend, orientation, bg_cfg) -> Optional[BackgaugePoseDto]:
    # 1. Lấy nửa phôi nằm về phía sau máy (+X) sau khi định hướng bích tỳ nằm ngang trên mặt cối
    back_subpart = get_back_side_geometry(part, bent_set - {bend}, bend, orientation)

    # 2. Thu thập tất cả cạnh thẳng ứng viên (CPF) trên back_subpart:
    #    - Ưu tiên 1: cạnh thẳng song song đường chấn (X1 == X2) [P20 p.20]
    #    - Ưu tiên 2: 2 đoạn cạnh đồng tuyến hoặc cạnh vát nghiêng (nếu máy có X1, X2 độc lập)
    #    - Loại bỏ vùng lỗ khoét, vát góc, vùng bị bích gập xuống che khuất
    candidates = []
    for edge in back_subpart.eligible_gauge_edges():
        valid_z_intervals = subtract_blocked_zones(edge.z_interval, back_subpart, bg_cfg.finger_half_width_mm)
        if not valid_z_intervals:
            continue
        z1, z2 = place_two_fingers_widest_safe(valid_z_intervals, bg_cfg)
        # Kiểm tra độ ổn định chống xoay phôi [Gap 1, P17, P20]:
        if abs(z2 - z1) < max(0.45 * bend.bend_length_mm, 60.0) and edge.length_mm >= 80.0:
            continue
        # Kiểm tra hành trình giới hạn X, R, Z1, Z2 và va chạm thân ngón cữ với các bích đã gập xuống
        r_height = compute_safe_r_height(edge, back_subpart, bg_cfg)
        if collides_finger_body(z1, z2, edge.x_depth_mm, r_height, back_subpart):
            continue
        # Nếu bích phía sau sẽ vung xuống dưới cao độ ngón cữ hoặc kéo lùi khi dập -> bật X-Retract!
        need_retract = will_sweep_hit_finger_during_stroke(back_subpart, bend, edge.x_depth_mm, r_height)
        score = score_cpf_fuzzy_accuracy(edge, z1, z2, back_subpart, part)  # [P18 Eq. 6 p.6]
        candidates.append((score, make_pose(edge, z1, z2, r_height, need_retract)))

    return max(candidates, key=lambda x: x[0])[1] if candidates else None
```

---

## 3. Công Thức Đã Kiểm Chứng & Trích Dẫn Nguồn

| Hạng mục | Công thức / Quy tắc chuẩn | Trích dẫn chính xác |
| :--- | :--- | :--- |
| **Điều kiện khả thi dung sai cạnh tỳ cữ** | $\text{tol}_3 \ge \dfrac{1}{2}\Delta L + \Delta P$ *(vi phạm $\Rightarrow$ loại `CPF` ngay lập tức)* | `[P17_DeVin1994, p.6]` |
| **Truyền ngược dung sai sang bước trước** | $\text{tol}_{1,\text{prev}} = \text{tol}_1 - \left(\dfrac{1}{2}\Delta L + \Delta P + \dfrac{1}{2}\Delta\alpha_{\text{rad}} \cdot L_3\right) > 0$ | `[P17_DeVin1994, p.6]` |
| **Ràng buộc khoảng rộng 2 ngón cữ** | $\|Z_2 - Z_1\| \ge \max(0.45\,L_b,\; 60\text{ mm}),\quad Z_1, Z_2 \in [z_{\min}+c_f,\; z_{\max}-c_f]$ | `[P17_DeVin1994]`, `[P20_Gupta1998, p.20]` |
| **7 Luật gá xưởng `PART-S`** | (1) Không tách cụm đồng trục (`compound bends`); (2) Giảm số lần xoay/lật phôi; (3) Giữ phần lớn/nặng về phía công nhân/robot; (4) Bích phụ/nhỏ chấn sớm, đường định hình chính chấn sau; (5) Với cặp chữ U gần mép, chấn mép ngoài trước; (6) **Hạn chế dùng dao đặc biệt (như chày cổ ngỗng)** khi dao thẳng chấn được; (7) Dự đoán va chạm sớm bằng `FTU-rule` | `[P17_DeVin1994, p.7]`, `[P21_Duflou2005SotA, p.11]` |
| **Hàm chi phí mờ `Handling Cost` & `apc_m`** | $HC(B) = [S]\cdot W[R]$ với $W[R]=\{1.0, 0.8, 0.6, 0.4, 0.2\}$ (gồm 5 luật: `Parallel Bend`, `Shape-Determining`, `Single Face`, `Combined Rotation`, `Compound`); $apc_m = SV \times M$ (**tối thiểu 33% phôi nằm phía công nhân** $\iff >67\%$ nằm sau máy thì $M=0$, $100\%$ phía công nhân $\Rightarrow M=1$; $SV = \text{avg}(\text{all slacks})\times\text{avg}(\text{2 smallest slacks})$) | `[P18_Ong1997, p.4-6, Eqs. 3-6, Fig. 5]` |
| **Hàm phạt thao tác công nhân (Radin)** | $g = \dfrac{c_1 g_H + c_2 g_{tr} + c_3 g_M + c_4 g_0 + c_5 g_n}{\sum c_i}$ (vị trí trọng tâm, khoảng dịch chuyển, đổi dấu góc, đảo chiều vector hướng, đổi pháp tuyến) | `[P21_Duflou2005SotA, p.19-20, Eq. 9 & Table 1]` |
| **Hàm mục tiêu `Weighted A*` làm sâu** | $f_x(i) = \dfrac{w\,g(i) + (1-w)\,h(i)}{d^x(i)},\quad w\in[0,1],\; x\in\{1,2\}$ | `[P21_Duflou2005SotA, p.12, Eqs. 6-7]` |
| **Độ phức tạp thực nghiệm `Branch-and-Bound`** | $t \approx a \cdot n^{1.42}$ (kiểm chứng tới `n = 32` đường chấn, dùng `TSP` + phạt động) | `[P21_Duflou2005SotA, p.14, Eq. 8]` |
| **Góc xoay & chỉ báo lật phôi (`Flip`)** | $d_{i,i-1} = \|\mathbf{m}_i - \mathbf{m}_{i-1}\|$, $\Delta\theta_{i,i-1} = \arccos(\mathbf{n}_{i-1}^{\theta}\cdot \mathbf{n}_i^0)$; tính là **1 lần lật (`Flip`)** nếu $\Delta\theta_{i,i-1} > 90^\circ$ | `[P37_BenDFM2025, p.14-15]` |

---

## 4. Các Bẫy Công Nghiệp & Trường Hợp Biên (`Industrial Pitfalls`)

1. **Bẫy quá chặt của dung sai Worst-Case (`[P21_Duflou2005SotA, p.16-17]`):** Nếu bản vẽ gán dung sai $\pm 0.1\text{ mm}$ lên *mọi* kích thước thay vì chỉ các kích thước lắp ghép tới hạn (`critical dimensions`), phép trừ worst-case của De Vin sẽ cắt tỉa sạch **100% trình tự** (trả về vô nghiệm!). **Xử lý:** Cho phép cấu hình 2 chế độ: `HARD_PRUNE` cho kích thước tới hạn được đánh dấu, và `SOFT_PENALTY` (cộng điểm phạt theo `SV` của `[P18]`) cho kích thước thường; hoặc hỗ trợ thêm chế độ RSS (`Root-Sum-Square`) tùy chọn.
2. **Bẫy ngoại lệ của luật "Outside-First" trong kênh chữ Z/U bậc (`Channel (-,+,+)`):** `[P19_WangBourne1997, p.9-10, Fig. 8]` chỉ ra rằng với chuỗi 3 đường chấn song song $90^\circ$ dấu `(-,+,+)` hoặc `(+,-,-)`, nếu tuân theo luật chấn ngoài trước `(3, 2, 1)` sẽ tự khóa va chạm; thứ tự khả thi phải là **`(2, 1, 3)`**! Do đó các luật `PART-S` là **soft heuristics**, tuyệt đối không khóa cứng làm mất nghiệm khi đặc trưng kênh xuất hiện. *(Các ví dụ cắt giảm không gian tìm kiếm ở `Table 2–3` của `P19` nằm tại `p.29` cho 4 chi tiết 5–10 đường chấn.)*
3. **Bẫy quên đồng bộ trục `X` khi có 1 cạnh xiên hoặc rãnh (`[P20_Gupta1998, p.20]`):** Trên máy chấn phổ thông chỉ có 1 trục `X` chung (không có `X1, X2` độc lập), 2 ngón cữ luôn tiến/lùi cùng nhau. Nếu tỳ một cạnh nghiêng hoặc gá định vị ngang (`Z-gaging`), bắt buộc kiểm tra **ngón cữ còn lại không đâm vào phần phôi nhô ra**!
4. **Bẫy quên kích hoạt `X-Retract` ở các bích chấn xuống hoặc có mép gập sẵn:** Khi chày ép tôn đi xuống, cạnh tỳ sẽ **kéo trượt về phía tâm cối** đồng thời xoay lên trên; nếu cạnh tỳ nằm trên một bích đã gập ngược xuống dưới mặt phẳng cối, phôi sẽ đè gãy đầu ngón cữ nếu không lùi `X` tại `Pinch Point`!
5. **Bẫy "Tâm trọng lực phía sau máy" (`CoG Back-Heavy`):** Trên chi tiết tôn lớn/nặng (>10 kg), nếu `< 33%` khối lượng phôi nằm về phía người vận hành (tức **`> 67%` nằm phía sau bàn máy** — ngưỡng cắt $M = 0$ của `[P18_Ong1997, p.5, Fig. 5]`), công nhân phải ấn đè mạnh xuống để phôi không trượt tuột vào trong lòng máy — cực kỳ nguy hiểm và sai kích thước! Dùng công thức phân bổ khối lượng đỉnh Foil độ phức tạp $O(n_f + \sum n_{ci})$ (`[P21 Eq. 10 p.20]`) để phạt mạnh mọi bước mất cân bằng.
6. **Bẫy bùng nổ tổ hợp khi $N > 15$ đường chấn:** Không gian toàn bộ là $N! \times 2^N$ (`[P17 p.2]`). Phải đặt **ngân sách thời gian (`time_budget_ms = 5000`)** + cơ chế **2 pha của Radin (`[P21 p.12-13]`)**: Pha 1 chạy `Weighted A*` làm sâu tìm nhanh nghiệm khả thi đầu tiên (`< 1 s`), Pha 2 chạy `Branch-and-Bound` tối ưu hóa từ chặn trên `g_best` cho tới khi hết ngân sách.

---

## 5. Phân Tầng Kiến Trúc & Ranh Giới Bản Quyền

| Thành phần | Vị trí triển khai | Công nghệ / License | Ghi chú ranh giới |
| :--- | :--- | :--- | :--- |
| **Bend Sequence Optimizer (`Branch-and-Bound / Weighted A*`), Backgauge `CPF` Planner, Tolerance Conversion Engine** | `repo-core/src/Pressbrake.Calculation/` & `Pressbrake.Planning/` (mới trong chặng `U4/U5`) | Thuần `.NET 10` (`Owner IP`, **0 LGPL**) | Thuật toán tìm kiếm đồ thị + hình học Foil thuần C#, tách hoàn toàn khỏi OCCT; tái sử dụng trực tiếp DTO `UiV2StepAndSequenceDtos.cs` (`X1, X2, R, Z1, Z2`, `SWAP/MOVE/FLIP_PART/ASSIGN_STATION`). |
| **Trích xuất cạnh biên tỳ cữ (`eligible_gauge_edges` có giữ nguyên lỗ/vát)** | Python Sidecar (`sidecar-g2-overlay`, `127.0.0.1:8000`) | Python + `OCCT` (**`LGPL-2.1` cô lập**) | Sidecar chỉ xuất danh sách đoạn cạnh 2D/3D trên từng mặt bích một lần duy nhất khi import STEP. |
| **Giao diện chỉnh sửa trình tự kéo-thả (`Sequence Editor`) & hiển thị ngón cữ `X/R/Z1/Z2`** | `repo-hmi` (Avalonia 11) | `.NET 10` (`MIT/Apache/BSD`) | Cho phép kỹ sư ghim khóa thứ tự một số bước rồi chạy lại tối ưu phần còn lại. |

---

## 6. Bộ Test Số Mẫu (`Unit-Test Oracle`)

*(Đã kiểm chứng tự động 100% PASS trong [`tools/verify_formulas.py`](../tools/verify_formulas.py))*

| Test Case | Tham số đầu vào | Kết quả chuẩn (`Oracle`) | Sai số cho phép |
| :--- | :--- | :--- | :---: |
| **`T04-1` Chuyển đổi dung sai khả thi (`P17 p.6`)** | $\Delta L = 0.20\text{ mm}, \Delta P = 0.10\text{ mm}, \Delta\alpha = 0.50^\circ$, $L_3 = 50\text{ mm}$, $\text{tol}_3 = 0.30, \text{tol}_1 = 0.50\text{ mm}$ | $\text{tol}_{3,\min} = 0.2000\text{ mm}$ (`PASS`), tổn hao $\text{tol}_1 = 0.4182\text{ mm} \Rightarrow \text{tol}_{1,\text{prev}} = +0.0818\text{ mm} > 0$ (**`PASS`**) | $\pm 0.0005\text{ mm}$ |
| **`T04-2` Cắt tỉa do cạn dung sai tích lũy (`P17 p.6`)** | Giống `T04-1` nhưng $\text{tol}_1 = 0.40\text{ mm}$ | $\text{tol}_{1,\text{prev}} = -0.0182\text{ mm} \le 0$ $\Rightarrow$ **`PRUNE`** | Exact bool |
| **`T04-3` Cắt tỉa do mặt tỳ không đạt $\text{tol}_3$ (`P17 p.6`)** | Giống `T04-1` nhưng $\text{tol}_3 = 0.15\text{ mm}$ | $0.15 < 0.2000\text{ mm}$ $\Rightarrow$ **`PRUNE`** | Exact bool |
| **`T04-4` Khoảng cách 2 ngón cữ chống xoay** | Đường chấn $L_b = 1000\text{ mm}$, $c_f = 12\text{ mm}$ | Ngưỡng tối thiểu $|Z_2 - Z_1| \ge 450.0\text{ mm}$; đặt $Z_1=112, Z_2=888\text{ mm}$ (khoảng cách $776\text{ mm}$) $\Rightarrow$ **`PASS`** | $\pm 0.1\text{ mm}$ |
| **`T04-5` Kênh chữ Z/U `(-,+,+)` (`P19 p.9-10, Fig. 8`)** | 3 đường chấn song song $90^\circ$ dấu `(-, +, +)` | Bộ tối ưu trả về thứ tự **`(2, 1, 3)`** thay vì `(3, 2, 1)` của luật outside-first | Exact sequence |
| **`T04-6` Giới hạn thời gian tìm kiếm (`P21 Eq. 8`)** | Chi tiết hộp 10–14 đường chấn + tích hợp check va chạm `kb/03` | Tìm ra trình tự khả thi đầu tiên trong `< 1.0 s`, tối ưu nhánh cận trong `< 5.0 s` | $\le 5.0\text{ s}$ |
