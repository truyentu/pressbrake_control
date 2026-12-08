# 03 — Lưới Bản Lề `Foil Mesh`, Va Chạm Lai 2D/3D, `AABB/OBB-BVH`, Góc Quét Động & Kiểm Tra Rút Phôi

**Chặng áp dụng:** `STEP-3D-U3` (Mô phỏng động học gập từng bước, phát hiện va chạm 6 nhóm vật thể theo góc quét động + overbend, kiểm tra rút phôi `Part Extraction`).  
**Tài liệu gốc đã đọc sâu (3 bài chính + 4 bài liên kết chéo):**  
`P14_Salem2017`, `P15_Prasanth2018`, `P16_Slyadnev2026` *(+ liên kết chéo `P17_DeVin1994`, `P20_Gupta1998`, `P21_Duflou2005SotA`, `P37_BenDFM2025`)*.  
**Quy ước chung:** Tuân thủ tuyệt đối [`00-notation-and-frames.md`](./00-notation-and-frames.md).

---

## 1. Đầu Vào / Đầu Ra & Cấu Trúc Dữ Liệu

### 1.1. Đầu vào (`Input`)
- `UnfoldingTree` + danh sách đường chấn từ `kb/01` & `kb/02` (mô hình **Foil Model** thu gọn kích thước dữ liệu còn **20%** và tăng tốc kiểm tra va chạm **100×** so với khối đặc B-Rep `[P21_Duflou2005SotA, p.10]`).
- Tập hình học 6 nhóm vật thể môi trường máy chấn (`MachineScene`):
  1. `PUNCH` (Chày + tai kẹp dao, hỗ trợ đùn tham số theo chiều dài đoạn $L_{\text{seg}}$ và lật mặt `FlippedOrientation` `[P16 p.11-12]`).
  2. `DIE` (Cối + đế cối).
  3. `UPPER_BEAM` (Dầm trên / Ram).
  4. `LOWER_TABLE` (Bàn dưới / Bed).
  5. `SIDE_FRAMES` (Khung chữ C / họng máy).
  6. `BACKGAUGE_FINGERS` (Ngón cữ sau tại tọa độ `X1, X2, R, Z1, Z2` + các mặt bích khác của chính phôi cho **self-collision**).

### 1.2. Cấu trúc Dữ liệu Cốt lõi (`Data Structures`)

```csharp
// Khớp định hướng với repo-core / MultiStationCollisionEvaluator.cs (thuần .NET 10, 0 LGPL)
public sealed record FoilTriangle(Vec3 V0, Vec3 V1, Vec3 V2, int FlangeId);

public sealed record FoilFlangeMesh(
    int FlangeId,
    IReadOnlyList<FoilTriangle> Triangles,
    Aabb3D LocalBounds,
    double ThicknessOffsetHalfMm   // ±t/2 để phồng hộp bao dày thực tế khi check sát dao
);

public sealed record CollisionSampleResult(
    int StepIndex,
    string BendId,
    double SampledDeflectionThetaDeg,  // góc gập lấy mẫu ∈ [0, θ_target + Δβ_springback]
    bool HasCollision,
    string CollidingGroup,             // "NONE"|"PUNCH"|"DIE"|"RAM"|"TABLE"|"FRAME"|"BACKGAUGE"|"SELF"
    int? CollidingFlangeId,
    Aabb3D? InterferenceRegion3D,      // vùng hộp cắt phục vụ truy vấn C-Feature ở kb/05 [P23 p.2]
    double MinClearanceMm              // < 0 nếu đâm xuyên
);

public sealed record PartExtractionResult(
    bool CanExtract,
    string ExtractionMode,             // "DIE_CONTACT"|"PUNCH_CONTACT"|"Z_SLIDE_LEFT"|"Z_SLIDE_RIGHT"|"LOCKED_TRAP"
    double RequiredOpenHeightMm
);
```

---

## 2. Thuật Toán & Pseudocode Cài Đặt

### 2.1. Bộ Kiểm Tra Va Chạm Lai 2D/3D + Thác Lọc 4 Tầng (`[P14]` + `[P15]` + `[P16]` + `[P21]`)

```python
def evaluate_bend_step_collision(
    foil_model: FoilPart,
    bend_id: str,
    target_theta_deg: float,
    springback_deg: float,
    machine_scene: MachineScene,
    station_z_mm: float,
    punch_length_mm: float,
) -> list[CollisionSampleResult]:
    # BƯỚC 0: Đóng khung góc quét động có tính góc Overbend [kb/06] + Lấy mẫu 5-18 điểm [P37 p.13, Gap 4]
    max_theta_deg = target_theta_deg + max(springback_deg, 0.0)
    # Lấy mẫu dày 5° khi gần cuối hoặc tập tối thiểu {0, 0.25, 0.5, 0.75, 1.0} * max_theta
    sample_angles = sorted(set([0.0, 0.25*max_theta_deg, 0.5*max_theta_deg, 0.75*max_theta_deg, target_theta_deg, max_theta_deg]))

    # BƯỚC 1: Phân luồng nhanh 2D nếu toàn bộ đường chấn song song [P14_Salem2017 p.5]
    if foil_model.all_bend_lines_parallel():
        return run_fast_2d_profile_collision(foil_model, bend_id, sample_angles, machine_scene)

    # BƯỚC 2: Tách lưới Foil Mesh làm 2 nửa Trái / Phải theo đường chấn hiện hành [P16 p.11, P21 p.15]
    left_flanges, right_flanges = split_foil_mesh_across_bend(foil_model, bend_id)
    # Chú ý: bỏ qua kiểm tra va chạm cục bộ với 2 mặt bích trực tiếp kề đường chấn trong vùng tiếp xúc rãnh V (±0.6*V)!

    results = []
    for theta_i in sample_angles:
        # Cập nhật ma trận quay cứng O(N_flanges) quanh trục đường chấn V_x (phía giữ phôi quay ±theta_i/2 đối xứng trên rãnh V)
        poses = compute_air_bend_flange_poses(left_flanges, right_flanges, bend_id, theta_i, station_z_mm)

        # BƯỚC 3: Tầng lọc 1 — Refit SAH AABB-BVH (nhanh hơn OBB 5x, MOB 50x [P15 p.11])
        # Kiến trúc 4 tầng: Part -> Flange/Bend -> Surface -> Triangle [P15 p.5]
        # Refit AABB từ OBB/LocalBounds của từng Flange mất < 0.5 ms!
        part_bvh = refit_4level_aabb_bvh(foil_model, poses, inflate_mm=foil_model.thickness / 2.0)

        # BƯỚC 4: Tầng lọc 2 — Mini-Max & Half-Plane Cascade [P21 p.15-16 Fig. 11]
        # + Tầng lọc 3 — Triangle-Triangle (Möller) / Line-Plane-Cylinder [P14 Eqs. 1-3 p.5]
        hit = traverse_bvh_against_6_groups(part_bvh, machine_scene, exclude_active_contact_zone=True)
        # Kiểm tra tự va chạm giữa nửa trái và nửa phải (chỉ xét các bích lấn sang nửa không gian đối diện [P21 p.15])
        if not hit.has_collision:
            hit = check_left_right_self_collision(left_flanges, right_flanges, poses)

        # Tùy chọn dịch dọc trục Z (Left / Center / Right alignment) để tránh báo va chạm giả [P37 p.13 Fig. 7a]
        results.append(hit)
    return results
```

### 2.2. Kiểm Tra Rút Phôi Sau Khi Mở Dầm (`Part Extraction` — `[P20_Gupta1998, p.17-19]`)

```python
def check_part_extraction(folded_part_at_target: FoilPart, punch_profile: ToolProfile, station: ToolStation, open_height_mm: float) -> PartExtractionResult:
    # Tier 1: Kiểm tra chế độ "Die Contact" (phôi hạ cùng bàn cối) vs "Punch Contact" (phôi bám theo mũi chày nâng +50mm) [P20 p.17]
    if is_clear_vertical_drop(folded_part_at_target, punch_profile, clearance_mm=5.0):
        if folded_part_at_target.max_height_above_die() + 20.0 <= open_height_mm:
            return PartExtractionResult(True, "DIE_CONTACT", folded_part_at_target.max_height_above_die() + 20.0)

    # Tier 2: Kiểm tra phôi bọc quanh thân chày (dạng chữ C / Ω / hộp 4 cạnh): có rút trượt dọc trục ±Z ra đầu trạm được không?
    if is_clear_z_slide(folded_part_at_target, punch_profile, station, direction="-Z"):
        return PartExtractionResult(True, "Z_SLIDE_LEFT", open_height_mm)
    if is_clear_z_slide(folded_part_at_target, punch_profile, station, direction="+Z"):
        return PartExtractionResult(True, "Z_SLIDE_RIGHT", open_height_mm)

    # Tier 3: Phôi bị khóa kín quanh chày (ví dụ ống vuông 4 cạnh không thể trượt khỏi trạm kẹp liền) -> BÁO KHÓA!
    return PartExtractionResult(False, "LOCKED_TRAP", open_height_mm)
```

---

## 3. Công Thức Đã Kiểm Chứng & Trích Dẫn Nguồn

| Hạng mục | Công thức / Chỉ số hiệu năng | Trích dẫn chính xác |
| :--- | :--- | :--- |
| **Biến đổi cứng Foil Mesh khi gập/mở** | $T = T_{BA} \cdot R(\pm \theta) \cdot T_R$; chia 2 nửa quanh trục đường chấn $\mathbf{V}_x$ | `[P16_Slyadnev2026, p.8, 11]` |
| **Giao đoạn thẳng–mặt phẳng / trụ 3D** | Tham số $t = \dfrac{(\mathbf{P}_0 - \mathbf{L}_0)\cdot \mathbf{n}}{\mathbf{d}\cdot\mathbf{n}}$; kiểm tra điểm nằm trong tam giác bằng tổng diện tích $D + H + G = A$ | `[P14_Salem2017, p.5-6, Eqs. 1-3]` |
| **Tốc độ 3 loại BVH trên 10 chi tiết** | `AABB-BVH`: dựng cây **`3 ms`**, check **`< 5 ms`** (tri/box = `0.25`); `RAPID` (PCA-OBB): **`13 ms`** (`0.08`); `MOB`: **`173 ms`** (`0.03`). **AABB nhanh hơn OBB 5× và MOB 50×!** | `[P15_Prasanth2018, p.11-13, Table 4]` |
| **Luật va chạm giải tích `FTU-rule`** | Va chạm chày xảy ra khi $\dfrac{1}{2}W > D_b \sin\!\left(\dfrac{\beta}{2}\right) + L_s \sin(\beta_{\text{adj}})\cos\!\left(\dfrac{\beta}{2}\right)$ *(chày cổ ngỗng: thay $\frac{1}{2}W$ bằng $W_R < 0$)* | `[P17_DeVin1994, p.7-8]` |
| **Hiệu năng Foil Model vs Volumetric** | Dữ liệu Foil giảm còn **`20%`** khối đặc, tốc độ tính toán tăng **`100×`**; benchmark 950 chi tiết thực đạt **`0.24–1.2 s`** | `[P21_Duflou2005SotA, p.10]`, `[P16_Slyadnev2026, p.14, Table 1]` |
| **Phân bổ trung gian Bend Allowance động** | Tại góc trung gian $\theta_i$: phần cong nhận $BA(\theta_i)$, phần dư $BA(\theta) - BA(\theta_i)$ chia đều ra 2 bên bích phẳng để giữ dao luôn đúng tâm | `[P37_BenDFM2025, p.12, Fig. 5]` |

---

## 4. Các Bẫy Công Nghiệp & Trường Hợp Biên (`Industrial Pitfalls`)

1. **Bẫy bỏ qua góc `Overbend` (chỉ check tại $90^\circ$ thay vì $90^\circ + \Delta\beta$):** Với thép cường độ cao (`Strenx 700/1300`) có springback $8^\circ\text{–}15^\circ$ (`[P31 p.10]`), ở góc $90^\circ$ bích không chạm dầm trên nhưng ở góc đè sâu $76^\circ$ bích **đâm sầm vào thân chày / dầm trên**! Bắt buộc lấy mẫu tới $\theta_{\max} = \theta_{\text{target}} + \Delta\beta$.
2. **Bẫy chỉ kiểm tra trạng thái đầu & cuối (bỏ qua va chạm quét trung gian):** Nhiều mặt bích hộp/chữ Z đi qua trạng thái $0^\circ$ và $90^\circ$ hoàn toàn không chạm, nhưng tại góc trung gian **$40^\circ\text{–}60^\circ$** lại quét trúng vai cối, thành ngón cữ sau hoặc khung họng chữ C (`[P37_BenDFM2025, p.11, 13]`).
3. **Bẫy báo va chạm giả tại vùng tiếp xúc hợp lệ (`Active Contact Zone`):** Nếu không loại trừ (hoặc tách vùng đệm) giữa mặt bích đang chấn với mũi chày và vai cối trong khoảng cách $\pm 0.6 V$ quanh đường chấn hiện hành, thuật toán BVH sẽ báo va chạm 100% ở mọi bước!
4. **Bẫy quên dịch chuyển định vị dọc trục `Z` (`Left / Center / Right Alignment`):** Như `[P37_BenDFM2025, p.13, Fig. 7a]` chứng minh, đặt phôi ở giữa trạm dao có thể cấn thành bên, nhưng dịch phôi sát mép trái hoặc mép phải đoạn dao lại hoàn toàn thông thoáng. Chỉ kết luận va chạm không giải được nếu cả 3 vị trí căn chỉnh dọc trục `Z` đều chạm.
5. **Bẫy quên kiểm tra "Bích chưa chấn ở trạng thái phẳng" (`Post-hoc Global Check`):** Tại bước chấn đầu tiên, các bích tương lai vẫn đang **nằm duỗi phẳng kéo dài ra rất xa** (`[P37_BenDFM2025, p.13-14, Fig. 7b]`) và cực dễ quét trúng bàn cối, ngón cữ sau hoặc cột máy! Do đó kiểm tra va chạm phải luôn dùng **toàn bộ lưới phôi trung gian đầy đủ** tại bước $k$.
6. **Bẫy `Defeature` lỗ lưới trước mô phỏng:** Chi tiết tủ điện có >500 lỗ thông gió làm tăng số tam giác từ ~200 lên >50,000, phá vỡ tốc độ `< 5 ms` của `AABB-BVH`. Phải dùng lưới Foil đã **khử lỗ trong lòng bích** (`[P16_Slyadnev2026, p.13-14]`) cho kiểm tra va chạm (vẫn giữ nguyên lỗ cho bước kiểm tra tỳ cữ `Backgauge CPF` ở `kb/04`!).

---

## 5. Phân Tầng Kiến Trúc & Ranh Giới Bản Quyền

| Thành phần | Vị trí triển khai | Công nghệ / License | Ghi chú ranh giới |
| :--- | :--- | :--- | :--- |
| **Xuất lưới `Foil Mesh` (đã khử lỗ phụ) + `Border Trihedron`** | Python Sidecar (`sidecar-g2-overlay`, `127.0.0.1:8000`) | Python + `OCCT` (`BRepMesh_IncrementalMesh`, **`LGPL-2.1` cô lập**) | Xuất JSON tam giác nhẹ (`~20%` dung lượng) về `.NET 10`; không chạy vòng lặp tìm kiếm sequence nặng bên Python nếu không cần. |
| **Động học gập, `4-Level AABB-BVH`, va chạm 2D/3D lai & kiểm tra rút phôi** | `repo-core/src/Pressbrake.Simulation.Geometry/` (mở rộng `MultiStationCollisionEvaluator.cs`) | Thuần `.NET 10` (`Owner IP`, 0 LGPL) | Tốc độ native C# SIMD `< 5 ms`/bước, gọi trực tiếp từ bộ tối ưu `Branch-and-Bound` (`kb/04`) và `Refined Tool Selection` (`kb/05`). |
| **Trực quan hóa 3D mô phỏng góc quét & highlight đỏ mặt va chạm** | `repo-hmi` (Avalonia 11) | `.NET 10` (`MIT/Apache/BSD`) | Hiển thị slider mô phỏng góc $\theta_i \in [0, \theta_{\max}]$ và hộp giao cắt `InterferenceRegion3D`. |

---

## 6. Bộ Test Số Mẫu (`Unit-Test Oracle`)

*(Đã kiểm chứng tự động bằng [`tools/verify_formulas.py`](../tools/verify_formulas.py))*

| Test Case | Đầu vào | Kết quả chuẩn (`Oracle`) | Sai số cho phép |
| :--- | :--- | :--- | :---: |
| **`T03-1` Biến đổi cứng `T = T_BA · R · T_R` (`P16 p.8`)** | Phôi chữ L phủ bì $L_1=50, L_2=40, R_i=2.0, t=2.0\text{ mm}, K=0.44, \beta=90^\circ$ | Tọa độ đầu mút bích 2 sau trải phẳng $= (86.5239,\; 0.0000)\text{ mm} \equiv L_1 + L_2 - BD$, khe hở mối nối $= 0.0000\text{ mm}$ | $\pm 10^{-6}\text{ mm}$ |
| **`T03-2` Luật va chạm `FTU-rule` (`P17 p.7-8`)** | $D_b = 15, L_s = 25\text{ mm}, \beta = \beta_{\text{adj}} = 90^\circ$ | Ngưỡng $\text{RHS} = 28.2843\text{ mm}$; Chày thẳng $W=60$ ($W/2=30 > 28.2843$) $\to$ **`COLLIDE`**; Chày cổ ngỗng $W_R=-15$ $\to$ **`CLEAR`** | $\pm 10^{-4}\text{ mm}$ |
| **`T03-3` Ngân sách hiệu năng `AABB-BVH` (`P15 Table 4`)** | Chi tiết hộp 8 đường chấn, ~1,500 tam giác Foil đã defeature | Refit BVH + check 6 nhóm vật thể trên 6 mẫu góc quét $\le 15\text{ ms}$ / bước chấn (trên `.NET 10`) | $\le 15\text{ ms}$ |
| **`T03-4` Phát hiện va chạm quét trung gian & Overbend** | Kênh chữ U sâu, bích hồi $h=35\text{ mm}$, springback $\Delta\beta = 10^\circ$ | Tại $\theta=90^\circ$: `CLEAR`; tại $\theta=100^\circ$ (`overbend`): **`COLLIDE (PUNCH)`** kèm `InterferenceRegion3D` | Exact bool |
| **`T03-5` Kiểm tra rút phôi `LOCKED_TRAP` (`P20 p.17`)** | Hộp 4 cạnh khép kín ôm quanh chày liền dài hơn chiều dài hộp | `CanExtract == False`, `ExtractionMode == "LOCKED_TRAP"` $\to$ kích hoạt tách đoạn dao ở `kb/05` | Exact enum |
