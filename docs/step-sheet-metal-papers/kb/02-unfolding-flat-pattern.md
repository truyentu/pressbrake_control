# 02 — Trải Phẳng Phôi 2D (`Unfolding Tree`), `Border Trihedron`, Trải Lỗ Xuyên Uốn & `BDT / K-Factor`

**Chặng áp dụng:** `STEP-3D-U2` (Trải phẳng chính xác ra biên dạng 2D DXF + danh sách đường chấn + bảng trừ tôn `BDT`/`K-Factor` + kiểm chứng chống tự chồng lấn 2D).  
**Tài liệu gốc đã đọc sâu (4 bài chính + 4 bài liên kết chéo):**  
`P10_LiuTai2007`, `P11_Kannan2009b`, `P12_LiuXiWu2013`, `P13_Schmid2026` *(+ liên kết chéo `P02_Kannan2009a`, `P16_Slyadnev2026`, `P31_Vorkov2018Circ`, `P37_BenDFM2025`)*.  
**Quy ước chung:** Tuân thủ tuyệt đối [`00-notation-and-frames.md`](./00-notation-and-frames.md).

---

## 1. Đầu Vào / Đầu Ra & Cấu Trúc Dữ Liệu

### 1.1. Đầu vào (`Input`)
- `SheetMetalAnalysisResult` từ [`01-step-brep-aag.md`](./01-step-brep-aag.md) (mặt vỏ tham chiếu `ref_skin`, `base_web_face_id`, `thickness_mm`, danh sách `bends`, lỗ & rãnh cắt).
- Cấu hình bù giãn tôn (`BendCompensationSpec`) — hỗ trợ 3 chế độ chuẩn:
  1. **`K_FACTOR`:** hệ số $K \in (0, 0.5]$ (hoặc tự tính từ `DIN 6935`).
  2. **`BEND_DEDUCTION` (`BD` xưởng VN):** nhập độ trừ tôn $BD_{90}$ (`mm`) theo cặp `(material, t, V)`, tự suy ngược $K$ hiệu dụng cho mọi góc.
  3. **`BDT_TABLE` (`[P13_Schmid2026]`):** bảng tra thực nghiệm `(material, t, V, R_p, θ) → BD` có nội suy tuyến tính/hàm mũ theo góc $45^\circ\text{–}135^\circ$.

### 1.2. Cấu trúc Dữ liệu Cốt lõi (`Data Structures`)

```python
@dataclass
class BorderTrihedron:
    origin_mm: tuple[float, float, float]  # điểm chuẩn trên biên tiếp xúc phẳng–trụ [P16 p.6]
    vx: tuple[float, float, float]         # dọc trục đường chấn (unit vector)
    vy: tuple[float, float, float]         # nằm trong mặt bích, hướng VÀO lòng bích
    vz: tuple[float, float, float]         # vx × vy (pháp tuyến mặt bích)

@dataclass
class UnfoldingTreeNode:
    flange_face_id: int
    parent_face_id: Optional[int]
    connecting_bend_id: Optional[str]
    local_transform_4x4: list[list[float]]   # T_local = T_BA · R · T_R [P16 p.8]
    world_to_flat_4x4: list[list[float]]     # tích lũy đệ quy về mặt phẳng XY của Base Web
    is_seam_cut: bool                        # True nếu cạnh nối bị xẻ (cycle breaker) [P10]

@dataclass
class FlatPattern2DResult:
    outer_contour_2d: list[tuple[float, float]]          # polyline/arc khép kín, CCW
    inner_hole_loops_2d: list[list[tuple[float, float]]] # CW, đã lọc countersink → lỗ nhỏ nhất
    bend_lines_2d: list[dict]                            # {bend_id, p1, p2, beta_deg, theta_deg, dir, ba_mm, bd_mm, k_eff}
    bounding_box_mm: tuple[float, float]                 # (W_flat, H_flat)
    flat_area_mm2: float
    has_2d_self_overlap: bool                            # kiểm tra bằng [P10] + 2D polygon intersection
    overlap_pairs: list[tuple[int, int]]                 # cặp flange_id chồng chập 2D
    dxf_layers: dict[str, list]                          # "0" (CUT), "BEND_UP", "BEND_DOWN", "COUNTERSINK"
```

---

## 2. Thuật Toán & Pseudocode Cài Đặt

### 2.1. Dựng Cây Khung Trải Phẳng Chống Tự Chồng Lấn (`[P10_LiuTai2007]` + `[P16_Slyadnev2026]`)

```python
def build_unfolding_tree_and_flatten(part: SheetMetalAnalysisResult, comp: BendCompensationSpec) -> FlatPattern2DResult:
    # BƯỚC 1: Dựng Đồ thị Mặt Bích G_flange = (V_flanges, E_bends) [P10 p.4, P16 p.6]
    G = build_flange_bend_graph(part.ref_skin, part.bends)

    # BƯỚC 2: Xử lý đồ thị có chu trình (hộp kín cạnh hàn / non-tree topology) [P10 p.4-8]
    # Số cạnh nếp gấp Ef = F - 1; số đường xẻ Es = Ec - F + 1 [P10 Eqs. 1-2 p.4]
    if has_cycles(G):
        # 2a. Xóa trước các liên kết "Inadmissible" (khoảng cách đồ thị = 1 gây đè chắc chắn) [P10 p.6]
        G_pruned = remove_inadmissible_edges(G)
        # 2b. Tìm cây khung tối ưu theo trao đổi Cut(T\f) / Cyc(T∪g) [P10 Eqs. 3-4 p.5]
        #     Tỉa các cặp "Exclusive links" (dist-2 overlap) & kiểm tra dây cung Hyper-common edge (LIFO) [P10 p.7-8]
        tree = find_best_non_overlapping_spanning_tree(
            G_pruned,
            root=part.base_web_face_id,
            objective="MAX_TOTAL_BEND_LENGTH_AND_COMPACTNESS"  # Area/P^2 & min(W*H) [P10 p.10, P21 p.9]
        )
    else:
        tree = bfs_spanning_tree(G, root=part.base_web_face_id)

    # BƯỚC 3: Duyệt BFS từ Base Web, tính ma trận biến đổi T = T_BA · R · T_R [P16 p.6-8]
    T_flat = {part.base_web_face_id: align_face_to_xy_plane(part.base_web_face_id)}
    bend_lines_2d = []
    for parent_id, child_id, bend in bfs_edges(tree, part.base_web_face_id):
        tri_p = compute_border_trihedron(parent_id, bend)
        tri_c = compute_border_trihedron(child_id, bend)
        k_eff, ba, bd = resolve_bend_compensation(bend, part.thickness_mm, comp)

        # T_R: đưa cạnh ranh giới của bích con khớp gốc tri_c
        # R  : xoay quanh trục V_x một góc -σ_dir * θ_rad để đồng phẳng với bích cha
        # T_BA: tịnh tiến theo hướng (-tri_p.vy) đúng đoạn chiều dài cung trung hòa BA
        T_local = matmul(translate(-tri_p.vy * ba), matmul(rotate_about_axis(tri_p.vx, -bend.direction_sign * bend.theta_rad), align_trihedron(tri_c, tri_p)))
        T_flat[child_id] = matmul(T_flat[parent_id], T_local)

        # Đường chấn 2D đặt tại trung điểm dải BA (cách mép bích cha BA/2)
        bend_lines_2d.append(project_bend_centerline_to_2d(tri_p, ba / 2.0, T_flat[parent_id], bend, ba, bd, k_eff))

    # BƯỚC 4: Trải lỗ & rãnh cắt xuyên qua vùng uốn (Cutout across bend) [P11 p.10-11, Blueprint §2.4]
    flat_polygons = []
    for fid in tree.nodes:
        flat_polygons.append(transform_face_wires_2d(fid, T_flat[fid]))
    for bend in tree.bends:
        if bend.has_cutout_across_bend:
            # Chiếu cạnh trên mặt trụ vào hệ (u, v): giữ nguyên v (dọc trục), co giãn u theo (Ri + K*t)/R_surf
            flat_polygons.append(unroll_cylindrical_cutout_uv(bend, k_eff, part.thickness_mm, T_flat[bend.parent_id]))

    # BƯỚC 5: Kiểm chứng chồng chập 2D (Geometric Feasibility) & Hàn liền biên DXF [P10, P37 p.14]
    overlaps = detect_2d_polygon_intersections(flat_polygons, eps_mm=0.05)
    merged_outer, merged_holes = boolean_union_2d_with_tangent_smoothing(flat_polygons)  # [P11 p.10]
    return pack_flat_pattern(merged_outer, merged_holes, bend_lines_2d, overlaps)
```

### 2.2. Dự Phòng Cho Mặt Cong Không Khả Triển (`Non-Developable Fallback` — `[P12_LiuXiWu2013]`)
Chỉ kích hoạt khi chi tiết có mặt cong 2 chiều (dập vuốt / bề mặt tự do không phải mặt trụ/côn):
1. Chia lưới tam giác, chọn tam giác hạt giống trung tâm và trải sóng (`wavefront`) ra ngoài (`[P12 p.6]`).
2. Dùng mô hình lò xo-khối lượng đơn vị độ cứng (`unit-stiffness spring-mass`, `[P12 Eqs. 12-13 p.4-5]`): tính hướng dịch chuyển $\vec{n}(v_i)$ tại mỗi đỉnh tự do, cập nhật bước thích nghi $\vec{\text{step}}_i = \mu L_{\max}^i \vec{n}(v_i)$ (`[P12 Eqs. 14-16 p.7]`).
3. Sửa chồng chập cục bộ 2 trường hợp (`[P12 p.7-8]`), dừng khi sai số chiều dài/diện tích hội tụ (`[P12 Eqs. 8-11 p.3-4]`: đạt sai số diện tích `0.00–4.50%`, chiều dài `0.00–1.80%`, `[P12 Table 1 p.10]`).

---

## 3. Công Thức Đã Kiểm Chứng & Trích Dẫn Nguồn

| Đại lượng | Công thức chuẩn (tất cả góc trong $\sin/\cos/\tan$ đổi sang `rad`) | Trích dẫn chính xác |
| :--- | :--- | :--- |
| **Bend Allowance (`BA`, dương)** | $BA = \theta_{\text{rad}} \cdot (R_i + K \cdot t) = \dfrac{\pi}{180}\,(180^\circ - \beta)\,(R_i + K \cdot t)$ | `[P16_Slyadnev2026, p.8]`, `[P37_BenDFM2025, p.12]` |
| **Outside Setback (`OSSB`)** | $OSSB = (R_i + t)\tan\!\left(\dfrac{\theta_{\text{rad}}}{2}\right)$ *(chỉ dùng khi $\theta < 180^\circ$)* | Chuẩn hình học tấm / DIN 6935 |
| **Bend Deduction (`BD`) & DIN `v`** | $BD = 2\,OSSB - BA, \qquad v_{\text{DIN}} = -BD = BA - 2\,OSSB < 0$ | `[P13_Schmid2026, p.5-6]`, `[P31_Vorkov2018Circ, p.6, Eq.30]` |
| **Quy đổi ngược `BD → K`** | $K = \dfrac{2(R_i + t)\tan(\theta_{\text{rad}}/2) - BD}{\theta_{\text{rad}} \cdot t} - \dfrac{R_i}{t}$ | Cầu nối bảng trừ tôn xưởng VN ↔ CAD |
| **Hệ số trung hòa DIN 6935** | $k_{\text{DIN}} = \text{clamp}\!\left(0.65 + 0.5\log_{10}\!\left(\dfrac{R_i}{t}\right),\; 0.50,\; 1.00\right)$ *(với $R_i = 0$: kẹp $k_{\text{DIN}} = 0.50$)*, $K_{\text{ISO}} = \dfrac{k_{\text{DIN}}}{2} \in [0.25,\; 0.50]$ | `[P13_Schmid2026, p.6]` (`Section 5`: tái kiểm `Ri=3, t=1 → 0.4443 ≈ 0.4445`; bắt buộc kẹp cận dưới `0.50` để không ra $K < 0$ khi $R_i/t < 0.05$!) |
| **Quy đổi hệ số Kannan (`P11`)** | $L_a = (r_{\text{mid}} - k_{\text{Kannan}} t)\theta_{\text{rad}} \iff K_{\text{ISO}} = 0.5 - k_{\text{Kannan}}$ ($0.33$ nếu $R_i < 2t$, $0.50$ nếu $R_i \ge 2t$) | `[P11_Kannan2009b, p.5]` |
| **Bán kính & `v` sau Springback** | $R_{BA} = R_A \dfrac{\theta_{\text{half}}}{\theta'_{\text{half}}},\quad v_{\text{Vorkov}} = 2\theta'_{\text{half}} R_{BA} - 2\!\left(R_{BA} + \dfrac{t}{2}\right)\tan\theta'_{\text{half}}$ *(yêu cầu $\theta'_{\text{half}} > 0$)* | `[P31_Vorkov2018Circ, p.6, Eqs. 29-30]` |
| **Ma trận trải phẳng nút cây** | $T_{\text{local}} = T_{BA} \cdot R \cdot T_R$ | `[P16_Slyadnev2026, p.8]` |
| **Số đường xẻ & nếp gấp** | $E_f = F - 1,\qquad E_s = E_c - F + 1$ | `[P10_LiuTai2007, p.4, Eqs. 1-2]` |
| **Mặt cong xuyến (Pappus)** | Diện tích mặt tròn xoay từ tâm trọng lực dây cung `Appendix Eqs. A1–A10a/b` (fallback khi $a > b$) | `[P11_Kannan2009b, p.21-23, Eqs. A1-A9b]` (`A10a/A10b` tại `p.23`) |

---

## 4. Các Bẫy Công Nghiệp & Trường Hợp Biên (`Industrial Pitfalls`)

1. **Bẫy DIN 6935 so với thực nghiệm Air Bending (`[P13_Schmid2026, p.7-10]`):** Trên EN AW-6082 T6 ($t=1\text{ mm}, R_i=3\text{ mm}$, TRUMPF TruBend 7050), DIN 6935 ($K=0.4445$) **sai lệch tới `0.20 mm` ở $45^\circ$ và `0.38 mm` ở $135^\circ$** do 3 hiện tượng vật lý: (a) lớp không biến dạng ($\varepsilon=0$) khác lớp không ứng suất ($\sigma=0$), (b) mỏng hóa chiều dày vùng uốn, và (c) độ cong thực không phải cung tròn đều (đặc biệt phụ thuộc miệng cối $V$ — xác nhận thêm bởi `[P26_DeVin1996, p.4-5]`). **Khuyến nghị triển khai:** Luôn thiết kế kiến trúc hỗ trợ **Bảng trừ tôn thực nghiệm `BDT` dạng hàm mũ/bảng nội suy theo `(Vật liệu, t, V, θ)`** ($R^2 = 0.9985$ trong `[P13 p.7]`), lấy `DIN 6935` làm giá trị khởi tạo mặc định khi chưa có đo thực tế.
2. **Bẫy kỳ dị $\tan(90^\circ) \to \infty$ và nhầm `BD_hem` thành `BA_hem` tại Gập Gấu (`Hem`, $\theta = 180^\circ, \beta = 0^\circ$):** Tuyệt đối **KHÔNG** tính `OSSB = (R_i+t)*tan(θ/2)` khi $\theta > 175^\circ$! Thay bằng hình học bán nguyệt liên tục với khe hở trong $g_{\text{hem}} \ge 0$ ($R_i = g_{\text{hem}}/2$, $OSSB_{\text{hem}} = R_o = t + g_{\text{hem}}/2$):
   - **Bend Allowance (cộng vào 2 đoạn thẳng $L_{\text{straight}}$):** $BA_{\text{hem}} = \pi\!\left(\dfrac{g_{\text{hem}}}{2} + K_{\text{hem}}\,t\right) > 0$.
   - **Bend Deduction (trừ từ kích thước phủ bì ngoài $L_{1,\text{out}} + L_{2,\text{out}}$):** $BD_{\text{hem}} = 2 R_o - BA_{\text{hem}} = 2\!\left(t + \dfrac{g_{\text{hem}}}{2}\right) - \pi\!\left(\dfrac{g_{\text{hem}}}{2} + K_{\text{hem}}\,t\right)$.
   - **CẢNH BÁO PHẾ PHẨM XƯỞNG:** Quy tắc truyền miệng *"closed hem = `0.43 * t`"* thực chất là **`BD_hem` (với $K_{\text{hem}} = 0.50$: $BD_{\text{hem}} = 2t - \frac{\pi}{2}t = 0.4292\,t \approx 0.43\,t$, còn $BA_{\text{hem}} = 1.5708\,t$)**! Nếu gán nhầm `0.43*t` vào `BA_hem` trong phép trải $T_{BA}$ sẽ gây hụt phôi **`1.53–2.28 mm`** trên tôn `2 mm` và tạo nhảy bậc gián đoạn khi $g_{\text{hem}} \to 0^+$! (Với $K_{\text{hem}} = 0.38$ cho tôn bị nén mỏng nhẹ: $BA_{\text{hem}} = 1.1938\,t$, $BD_{\text{hem}} = 0.8062\,t$, liên tục mượt với Open Hem $g_{\text{hem}} > 0$.)
3. **Bẫy `Vorkov BA < 0` vs `ISO BA > 0`:** Như đã cảnh báo ở [`00-notation-and-frames.md`](./00-notation-and-frames.md), `Eq. 30` của `[P31_Vorkov2018Circ]` trả về số **ÂM** ($v_{\text{DIN}} = -BD$). Khi tích hợp vào bộ trải phẳng `T_BA`, dịch chuyển tịnh tiến phải dùng **`BA_ISO = +2 * θ'_half * R_BA > 0`**, không dùng số âm!
4. **Bẫy biến đổi `BD` giữa các góc khác $90^\circ$:** Nhiều phần mềm xưởng sai khi lấy $BD_{90}$ nhân tuyến tính $\theta / 90^\circ$ — sai hoàn toàn vì `OSSB` tỉ lệ theo $\tan(\theta/2)$ (phi tuyến mạnh ở góc nhọn $\beta = 45^\circ$, nơi $BD = 14.33\text{ mm}$ gấp `3.6×` góc vuông $3.99\text{ mm}$!). Bắt buộc quy đổi `BD_90 → K_eff` rồi tính lại `BD(θ)` theo công thức $\tan(\theta/2)$ hoặc tra thẳng `BDT(θ)`.
5. **Bẫy lỗ cắt ngang đường chấn (`Slot / Hole Across Bend`):** Nếu chỉ trải 2 mặt phẳng 2 bên mà bỏ qua đoạn cạnh nằm trên mặt trụ, biên cắt sẽ bị đứt hở (`open wire`) hoặc sai vị trí lỗ chốt lắp ráp. Bắt buộc chiếu `(u, v)` co giãn theo tỉ số $(R_i + K t)/R_{\text{surface}}$ rồi hàn liền biên (`tangent fillet smoothing` `[P11 p.10]`).
6. **Phôi trải phẳng tự chồng chập (`2D Self-Overlap`):** Nếu chi tiết có 2 bích khi mở phẳng đâm vào nhau (`has_2d_self_overlap == True`), đây là lỗi **bất khả thi hình học tuyệt đối** (`Geometric Feasibility`, `[P37_BenDFM2025, p.7, 14]`): phải báo lỗi đỏ DFM ngay lập tức, không cho phép chuyển sang sinh chương trình chấn.

---

## 5. Phân Tầng Kiến Trúc & Ranh Giới Bản Quyền

| Thành phần | Vị trí triển khai | Công nghệ / License | Lý do phân tầng |
| :--- | :--- | :--- | :--- |
| **Unfolding Tree, Border Trihedron, UV Cutout Unrolling, 2D Wire Merging, DXF Export** | `sidecar-g2-overlay/backend/src/machine_sim/builder/step_sheet_unfolder.py` (`127.0.0.1:8000`) | Python + `pythonocc-core` / `OCCT` (**`LGPL-2.1` cô lập**) | Phụ thuộc trực tiếp vào `BRepAdaptor_Surface`, `TopoDS_Face`, `Geom2d`, `gp_Trsf`. |
| **Bend Compensation Engine (`K ↔ BD`, `DIN 6935`, `BDT` Interpolation)** | `repo-core/src/Pressbrake.Calculation/` | `.NET 10` (`Owner IP`, 0 LGPL) | Thuần toán học đại số, thuộc sở hữu trí tuệ lõi; Sidecar nhận `k_eff` / `ba_mm` đã tính từ `repo-core` hoặc dùng chung công thức chuẩn. |
| **2D Flat Pattern Preview & BDT Editor UI** | `repo-hmi` (Avalonia 11) | `.NET 10` (`MIT/Apache/BSD`) | Hiển thị đường cắt (`Layer 0`) + đường chấn `BEND_UP`/`BEND_DOWN` + highlight đỏ vùng tự chồng lấn 2D. |

---

## 6. Bộ Test Số Mẫu (`Unit-Test Oracle`)

*(Kiểm chứng tự động 100% PASS trong [`tools/verify_formulas.py`](../tools/verify_formulas.py) — Benchmark chuẩn `S235, t=2.0 mm, V=16.0 mm`)*

| Test Case | Tham số đầu vào | Kết quả chuẩn (`Oracle`) | Sai số cho phép |
| :--- | :--- | :--- | :---: |
| **`T02-1` S235 chuẩn $90^\circ$ (bán kính tự nhiên $0.16V$)** | $t=2.0, R_i=2.56\text{ mm}, \beta=90^\circ$ ($\theta=90^\circ$), $K_{\text{DIN}}=0.3518$ | $BA = 5.1265\text{ mm}$, $OSSB = 4.5600\text{ mm}$, $BD = 3.9935\text{ mm}$, $v_{\text{DIN}} = -3.9935\text{ mm}$ | $\pm 0.001\text{ mm}$ |
| **`T02-2` S235 chuẩn $90^\circ$ ($R_i=t, K=0.44$ xưởng)** | $t=2.0, R_i=2.00\text{ mm}, \beta=90^\circ, K=0.44$ | $BA = 4.5239\text{ mm}$, $OSSB = 4.0000\text{ mm}$, $BD = 3.4761\text{ mm}$; kiểm tra `K_from_BD(BD) == 0.44` | $\pm 10^{-9}$ |
| **`T02-3` Quy đổi Kannan (`P11 p.5`)** | $t=2.0, R_i=2.00\text{ mm} < 2t \Rightarrow k_{\text{Kannan}}=0.17$ ($K=0.33$) | $BA = L_a = 4.1783\text{ mm}$, $BD = 3.8217\text{ mm}$ | $\pm 0.001\text{ mm}$ |
| **`T02-4` Đối chiếu `P13_Schmid2026` DIN 6935 & kẹp cận dưới** | (a) $t=1.0, R_i=3.0\text{ mm}$; (b) $t=2.0, R_i \in \{0.0, 0.01, 0.05\}\text{ mm}$ | (a) $K_{\text{ISO}} = 0.4443$ (`P13 p.6` ghi `0.4445`); (b) kẹp mượt $K_{\text{ISO}} = 0.2500 > 0$ (KHÔNG âm!) | $\pm 0.0005$ |
| **`T02-5` Biên góc nhọn $\beta=45^\circ$ ($\theta=135^\circ$)** | $t=2.0, R_i=2.56, K=0.3518, \beta=45^\circ$ | $BA = 7.6897\text{ mm}$, $OSSB = 11.0088\text{ mm}$, $BD = 14.3279\text{ mm}$ | $\pm 0.001\text{ mm}$ |
| **`T02-6` Biên góc tù $\beta=135^\circ$ ($\theta=45^\circ$)** | $t=2.0, R_i=2.56, K=0.3518, \beta=135^\circ$ | $BA = 2.5632\text{ mm}$, $OSSB = 1.8888\text{ mm}$, $BD = 1.2144\text{ mm}$ | $\pm 0.001\text{ mm}$ |
| **`T02-7` Biên bán kính sắc $R_i = 0$ & Closed/Open Hem** | (a) $R_i=0, t=2, K=0.33, \beta=90^\circ$; (b) Closed Hem $t=2, g=0$ với $K=0.50$ & $K=0.38$ | (a) $BA = 1.0367\text{ mm}, BD = 2.9633\text{ mm}$; (b) $K=0.50 \Rightarrow BA_{\text{hem}}=3.1416\text{ mm}, BD_{\text{hem}}=0.8584\text{ mm} (=0.4292t)$; $K=0.38 \Rightarrow BA_{\text{hem}}=2.3876\text{ mm}, BD_{\text{hem}}=1.6124\text{ mm}$ (liên tục khi $g \to 0^+$, không nổ `tan 90°`) | $\pm 0.001\text{ mm}$ |
| **`T02-8` Tôpô hộp lập phương (`P10 Eqs. 1-2`)** | $F = 6$ mặt, $E_c = 12$ cạnh chung | $E_f = 5$ đường chấn, $E_s = 7$ đường xẻ hàn | Exact int |
