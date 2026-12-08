# 08 — Thư Viện Dao/Cối Chuẩn Amada-Promecam / Wila, Bầu Kẹp (`Holder`), Đế Nâng (`Die Riser`), `Multi-V`, Dao Chuyên Dụng & Xuất 3D/`.STL`

**Chặng áp dụng:** `TOOLING-U7` (Hệ sinh thái Thư viện Dao SQLite bền bỉ, nguồn 2D Contour chuẩn xác tự động đùn 3D Mesh / `.STL`, kiểm va chạm Bầu kẹp & Thân cối thực, `TipOffsetX`, `Die Riser`, Dao chuyên dụng, Tách Đa Setup & `Tool Picker` tương tác trên `DM03/DM04/DM05/DM09`).  
**Tài liệu liên kết lõi trong kho:** [`kb/00-notation-and-frames.md`](./00-notation-and-frames.md), [`kb/05-tooling-segmentation-stations.md`](./05-tooling-segmentation-stations.md) (`[P20_Gupta1998, p.11-12]`, `[P21_Duflou2005SotA, p.18]`, `[P22_AlvaGupta2001, p.2]`, `[P23_Duflou2005CIRP, p.2-3]`, `[P24_Nguyen2005, p.4-6]`, `[P25_Verlinden2007, p.9-13]`) + tiêu chuẩn công nghiệp Amada AFH / Promecam European Style / Wila New Standard / Rolla-V.  
**Tệp catalog chuẩn đi kèm (28 dao/cối + 3 bầu kẹp + 4 đế nâng):** [`amada_euro_catalog_seed.json`](./amada_euro_catalog_seed.json).

---

## 1. Kiến Trúc Nguồn Dữ Liệu Dao (`2D Contour Source of Truth` → `3D Extruded Mesh / .STL`)

> [!IMPORTANT]
> **Quy tắc kiến trúc bắt buộc (đồng nhất Delem DA-69S / Profile-T3D / Amada AMNC / Wila):**
> 1. **TUYỆT ĐỐI KHÔNG dùng file `.STL` cố định chiều dài làm định dạng gốc (Source of Truth)** của thư viện dao.
> 2. **Nguồn gốc duy nhất** là **biên dạng mặt cắt 2D khép kín (`.DXF` 1:1 mm hoặc `Contour2DMm` JSON)** gắn gốc tọa độ chuẩn `(0, 0)` tại **mũi chày** (`+Y` hướng lên ngàm kẹp) hoặc **tâm miệng rãnh V cối** (`-Y` hướng xuống đáy cối), kèm đầy đủ metadata công nghệ.
> 3. **Engine tự động đùn (`extrude`) biên dạng 2D → 3D Mesh / Binary `.STL`** theo từng độ dài đoạn ghép thực tế (`10, 15, 20, 40, 50, 100, 200, 415, 835 mm`) cộng thêm **vát tai sừng 3D (`Left/Right Horn`)** hai đầu mà không bao giờ scale biến dạng tai sừng.
> 4. Chỉ hỗ trợ import `.STL`/`.STEP` ngoài như **ngoại lệ** cho dao khoét cửa sổ 3D dọc trục `Z` (`Windowed Punch`) — khi nhập phải tách lát cắt 2D đại diện + gắn gốc mũi `(0, 0)` tường minh.

### 1.1. Cấu trúc Dữ liệu Mở rộng (`repo-contracts` + SQLite `ToolCatalogStore`)

```csharp
public sealed record ToolHolderSpecDto(
    string HolderId,              // "HOLDER-PROMECAM-H100" | "HOLDER-PROMECAM-H150" | "HOLDER-WILA-NSCL-H100"
    string Name,
    string ClampingStandard,      // "AMADA_PROMECAM" | "WILA_NEW_STANDARD"
    double HeightMm,              // 100.0 hoặc 150.0 mm
    double FrontProtrusionXMm,    // độ lồi kẹp phía trước (-X), ví dụ 26.0 mm (kẹp cam/lever lồi!)
    double RearProtrusionXMm,     // độ lồi phía sau (+X), ví dụ 20.0 mm
    double TangSlotWidthMm,       // 13.0 mm (Promecam) hoặc 20.0 mm (Wila)
    double MaxLoadKnPerM          // 800..1000 kN/m
);

public sealed record DieRiserSpecDto(
    string RiserId,               // "RISER-H20" | "RISER-H30" | "RISER-H45" | "RISER-H50"
    string Name,
    double HeightMm,              // bù trực tiếp vào Shut-Height: H_eff = H_punch + H_die + H_riser
    double HalfWidthMm,           // độ rộng nửa thân đế nâng (kiểm va chạm mặt bích gập xuống!)
    double MaxLoadKnPerM          // giới hạn tải trọng đế nâng [kN/m]
);

public sealed record ToolCatalogExtendedMetadataDto(
    string ClampingStandard,      // "AMADA_PROMECAM" | "WILA_NEW_STANDARD"
    double TipOffsetXMm,          // độ lệch tâm mũi so với tâm ngàm (0.0 cho Wila/thẳng; +7.0 mm cho nhiều chày Amada-Promecam!)
    double NominalHeightMm,       // chiều cao danh định trên catalog (vd: 120.0, 160.0, 170.0 mm)
    double MeasuredHeightMm,      // chiều cao đo thực tế sau mài dao (hụt 0.2..1.5 mm -> dùng cho tính trục Y!)
    string ToolCategory,          // "AIR_BEND" | "MULTI_V" | "SPRING_HEMMING" | "OFFSET_Z" | "LARGE_RADIUS" | "ROLLA_V"
    double TonnageMultiplier,     // 1.0 (Air), 4.0 (Hem), 4.2..5.0 (Offset Z-Bend)
    double? MinOutsideFlangeMm,   // null -> dùng 0.7*V; Rolla-V M1=3.0, M2=8.5, M2.5=16.8 mm
    double? MultiVBlockWidthMm,   // 60.0 hoặc 80.0 mm cho cối 4V (khối bao va chạm ngoài không đổi khi xoay rãnh!)
    double MultiVGrooveOffsetXMm, // độ lệch tâm rãnh V đang chọn so với tâm khối cối
    double? SpringHemStrokeMm,    // 12.0 mm hành trình lò xo cho Spring-Loaded Hemming Die
    double? HornEarHeightMm,      // cao độ phần tai sừng chồi ra ở 2 đầu đoạn 100H (vd: 32..40 mm)
    double? HornReliefWidthMm     // bề rộng cắt thụt hông trên đoạn 100H (vd: 25..35 mm)
);
```

---

## 2. 6 Quy Tắc Kỹ Thuật Bổ Khuyết Cho `P22..P25` & Thuật Toán Cài Đặt

### 2.1. Bù Lệch Tâm Mũi Khi Đảo Chiều Chày Amada-Promecam (`TipOffsetX`)
Nhiều chày chuẩn **Amada / Promecam (`Tang 13 mm`)** đặt mặt chuẩn phía trước ngàm, làm tâm mũi chày lệch $e_x = \text{TipOffsetXMm}$ (thường $+7.0\text{ mm}$) so với trục tâm kẹp máy (`X = 0`):
- Khi lắp bình thường (`Flipped = false`): vị trí mũi theo trục `X` máy là $x_{\text{tip}} = +e_x$.
- Khi xoay ngược $180^\circ$ (`Flipped = true`): vị trí mũi dịch sang $x_{\text{tip}} = -e_x$, tức dịch chuyển tương đối **$\Delta x_{\text{tip}} = -2 e_x$** (`-14.0 mm` với $e_x = +7.0\text{ mm}$!).
- **Bắt buộc bù tự động vào tọa độ cữ sau `X1/X2`:**
  $$X_{\text{cmd}} = X_{\text{flange}} + \Delta x_{\text{tip,rel}}, \quad \text{với } \Delta x_{\text{tip,rel}} = \begin{cases} 0 & \text{khi lắp thuận (`normal`)} \\ -2 e_x & \text{khi lắp ngược (`reversed`, so với gốc thuận)} \end{cases}$$
  *(Hoặc chuẩn hóa trực tiếp so với trục tâm máy $X_{\text{machine}} = X_{\text{flange}} + (\text{Flipped} ? -e_x : +e_x)$ để cữ sau luôn đúng đến `0.01 mm` ở cả hai chiều lắp!).*

### 2.2. Chiều Cao Đóng Chung (`Common Shut-Height`) có `Die Riser` & Chiều Cao Đo Sau Mài (`MeasuredHeightMm`)
Mở rộng quy tắc `Common Shut-Height` từ `[P21_Duflou2005SotA, p.18]` và `[P23_Duflou2005CIRP, p.3]`:
1. **Chiều cao đóng hình học của trạm $s$:**
   $$H_{\text{shut},s} = H_{\text{punch,nom},s} + H_{\text{holder},s} + H_{\text{die,nom},s} + H_{\text{riser},s}$$
   Hai trạm $s_1, s_2$ chỉ được phép lắp chung trong cùng 1 Setup khi:
   $$\left|H_{\text{shut},s_1} - H_{\text{shut},s_2}\right| \le 0.5\text{ mm}$$
   *Ví dụ chuẩn xưởng:* Trạm `S1` dùng chày **Amada AFH `H120`** + cối **`H60`** + **Đế nâng `RISER-H50` (`+50 mm`)** $\Rightarrow H_{\text{shut}} = 120 + 60 + 50 = 230\text{ mm}$, ghép đồng bộ an toàn 100% cùng Trạm `S2` dùng chày **Wila `H170`** + cối **`H60`** (`170 + 60 = 230 mm`)!
2. **Bù mòn dao / mài lại (`Reground Tool Height Offset`) vào trục `Y` CNC:**
   $$\Delta H_{\text{wear}} = \left(H_{\text{punch,nom}} - H_{\text{punch,meas}}\right) + \left(H_{\text{die,nom}} - H_{\text{die,meas}}\right) \ge 0$$
   Khi dao bị mài hụt $\Delta H_{\text{wear}} > 0$, chày ngắn hơn danh định $\Rightarrow$ máy phải hạ dầm sâu thêm đúng $\Delta H_{\text{wear}}$ (`Y_target_eff = Y_target_nom - ΔH_wear`, hay $d_{Y,\text{eff}} = d_{Y,\text{nom}} + \Delta H_{\text{wear}}$) để giữ đúng góc chấn $\beta$. Phải kẹp cảnh báo nếu $\Delta H_{\text{wear}} > 3.0\text{ mm}$ (vượt giới hạn mài lại an toàn).

### 2.3. Khối Bao Va Chạm Bầu Kẹp (`Intermediate Holder`) & Thân Cối Thực (`Multi-V` / `Narrow T-Die`)
Bổ sung 2 nhóm va chạm mới vào `PressbrakeMachineScene3D` & `SweptAngleCollisionEngine` (`kb/03`):
1. **Nhóm `HOLDER` (Bầu kẹp trung gian `H100` / `H150`):**
   - Đặt ngay phía trên đỉnh chày: $y \in [y_{\text{tip}} + H_{\text{punch}},\; y_{\text{tip}} + H_{\text{punch}} + H_{\text{holder}}]$.
   - Bề rộng bất đối xứng vì **tay gạt/nắp kẹp lồi phía trước** (`x ∈ [-FrontProtrusionXMm, +RearProtrusionXMm]`, ví dụ `[-26, +20] mm`).
   - Dầm trên `RAM` tự động nâng lên vị trí $y_{\text{ram,min}} = y_{\text{tip}} + H_{\text{punch}} + H_{\text{holder}}$.
   - **Tác dụng thực chiến:** Một bích cao có thể lọt gọn trong hốc `C-Feature` của chày cổ ngỗng nhưng lại **đâm vào nắp kẹp trước của `HOLDER`** ở cuối hành trình — chỉ phát hiện được khi mô hình hóa đúng khối bao `HOLDER`!
2. **Nhóm `DIE` theo độ rộng thân thực + lệch tâm rãnh `Multi-V`:**
   - Thay vì fix cứng nửa chiều rộng cối `±34 mm`, lấy chính xác từ catalog:
     $$x_{\text{die,min}} = -\frac{W_{\text{block}}}{2} - e_{\text{groove}}, \qquad x_{\text{die,max}} = +\frac{W_{\text{block}}}{2} - e_{\text{groove}}$$
     với `Narrow T-Die` ($W_{\text{block}} = 28\text{ mm} \Rightarrow \pm 14\text{ mm}$ né va chạm mẫu chữ `Z`), `4-Way 60×60` ($\pm 30\text{ mm}$ không đổi khi xoay `V10/V16/V22/V35`), và `4-Way 80×80` ($\pm 40\text{ mm}$).

### 2.4. Quy Tắc Lực & Bích Tối Thiểu Cho Dao Chuyên Dụng (`Offset Z`, `Spring Hemming`, `Rolla-V`)
| Loại dao | Hệ số lực so với Air-Bending (`F_air`) | Chiều dài bích ngoài tối thiểu (`L_flange,min`) | Khóa an toàn bắt buộc |
| :--- | :---: | :---: | :--- |
| **Air-Bending V-Die chuẩn** | $1.0\times$ (`Vorkov / De Vin`) | $b_{\min} = \dfrac{V}{2\sin(\beta/2)} + 1.5\text{ mm} \approx 0.7\,V$ | `DIE_BOTTOMING_INTERLOCK`, `TONNAGE_OVERLOAD_LOCK` |
| **Spring-Loaded Hemming (`2 tầng`)** | Pha 1: $1.0\times$; Pha 2 ép phẳng: $4.0\times$ | Theo rãnh `30°` ở Pha 1 | Kiểm tải `4×` đối với `MaxLoadKnPerM` của cả chày & cối lò xo; bù chiều cao nén lò xo `SpringHemStrokeMm` |
| **Offset / Z-Bend (`1 nhát`)** | **$4.2\times \text{ đến } 5.0\times$** (uốn 2 góc đồng thời + ép phẳng bậc + lực đẩy ngang) | Theo bậc `h_joggle ∈ [1.5t, 6t]` | Khóa cứng `OFFSET_TONNAGE_OVERLOAD` nếu $F_Z / b > \min(q_{\text{punch}}, q_{\text{die}})$ |
| **Rolla-V (`Con lăn chống hằn`)** | $\approx 0.85\times \text{ đến } 1.0\times$ (giảm ma sát vai cối) | **Model 1 (`t ≤ 1.5 mm`): `3.0 mm`** · **Model 2 (`t ≤ 3.4 mm`): `8.5 mm`** · **Model 2.5 (`t ≤ 5.0 mm`): `16.8 mm`** | Khóa `ROLLA_V_THICKNESS_EXCEEDED` nếu $t > t_{\max}$ của model |

### 2.5. Thuật Toán Đùn Biên Dạng 2D → 3D Mesh & Xuất Binary `.STL` Có Tai Sừng `Horn`
```python
def extrude_tool_segment_to_mesh(contour_2d: list[tuple[float, float]], z0: float, z1: float,
                                  horn_side: str = "NONE", horn_ear_h: float = 36.0, horn_relief_w: float = 28.0):
    # 1. Xác thực đa giác 2D khép kín CCW (signed_area > 0, 0 cạnh tự cắt)
    # 2. Nếu horn_side == "NONE":
    #      - Đùn thẳng (z0 -> z1): 2 nắp tam giác hóa ear-clipping (z0, z1) + tường hông nối từng cạnh (i -> i+1)
    #      - Số tam giác kín manifold: 2*(n-2) nắp + 2*n tường = 4*n - 4 tam giác!
    # 3. Nếu horn_side in ("LEFT", "RIGHT"):
    #      - Cắt đoạn 2D tại cao độ y_cut = horn_ear_h thành 2 dải kín:
    #        + Dải mũi dưới (y <= horn_ear_h): đùn đủ chiều dài [z0, z1] (tạo tai sừng chồi ra ngoài!)
    #        + Dải thân trên (y >= horn_ear_h): đùn thụt vào [z0 + horn_relief_w, z1] (LEFT) hoặc [z0, z1 - horn_relief_w] (RIGHT)
    # 4. Ghi Binary STL chuẩn (80-byte header + uint32 tri_count + 50 bytes/triangle: normal3 + v1 + v2 + v3 + uint16 attr)
```

### 2.6. Chiến Lược Gợi Ý Top-3 Dao Thay Thế & Tách Đa Setup (`Multi-Setup Partitioning`)
1. **Xếp hạng ứng viên trong `Tool Picker` (Xanh / Vàng / Đỏ) cho bước đang chọn `k`:**
   - **XANH (`SAFE_SAME_SETUP`):** Cùng `Common Shut-Height` (hoặc ghép được với `Die Riser` sẵn có), đủ lực $F_{\text{peak}}/b \le q_{\max}$, không đụng đáy cối, và `SweptAngleCollisionEngine` trả `CLEAR` (`0` va chạm cả `PUNCH`, `HOLDER`, `DIE`, `RAM`, `BACKGAUGE`).
   - **VÀNG (`NEEDS_RISER_OR_NEW_SETUP`):** Không va chạm và đủ lực, nhưng cần lắp thêm `Die Riser` hoặc tách sang `Setup 2` (hoặc mở thêm Trạm `S2` mới).
   - **ĐỎ (`BLOCKED`):** Va chạm hình học tại góc $\theta_{\text{stop}}^\circ$ (ghi rõ đụng `PUNCH`/`HOLDER`/`DIE`), hoặc `DIE_BOTTOMING_INTERLOCK`, hoặc `TONNAGE_OVERLOAD_LOCK`.
2. **Tách Đa Setup (`Setup 1 / Setup 2`) mở rộng từ `[P25_Verlinden2007, p.9-13]`:**
   - Khi tổng độ dài các trạm $\sum w_i + \sum \max(r_i, l_{i+1}) > L_{\text{bed}}$, hoặc 2 đường chấn bắt buộc dùng 2 chiều cao đóng không có `Die Riser` bù được:
   - Chia chuỗi bước đã tìm `[1..N]` theo điểm cắt $c \in [1..N-1]$ sao cho tập trạm của `[1..c]` lắp vừa $L_{\text{bed}}$ trong `Setup 1`, và tập trạm của `[c+1..N]` lắp vừa $L_{\text{bed}}$ trong `Setup 2`, tối thiểu hóa số Setup và giữ nguyên tính rút phôi + tì cữ sau ở cả 2 Setup!

---

## 3. Công Thức Đã Kiểm Chứng & Trích Dẫn Nguồn

| Hạng mục | Công thức / Điều kiện chuẩn | Nguồn / Chuẩn tham chiếu |
| :--- | :--- | :--- |
| **Bù lệch tâm mũi Amada-Promecam** | $x_{\text{tip}}(\text{flip}) = \pm e_x \Rightarrow \Delta x_{\text{flip}} = -2 e_x$ (với $e_x = 7.0\text{ mm} \Rightarrow -14.0\text{ mm}$) | Chuẩn Amada-Promecam Tang `13 mm` |
| **Common Shut-Height có `Die Riser`** | $H_{\text{shut}} = H_{\text{punch}} + H_{\text{holder}} + H_{\text{die}} + H_{\text{riser}}$, sai lệch giữa các trạm $\le 0.5\text{ mm}$ | `[P21_Duflou2005SotA, p.18]`, `[P23_Duflou2005CIRP, p.3]` |
| **Bù chiều cao đo sau mài dao** | $\Delta H_{\text{wear}} = (H_{p,\text{nom}} - H_{p,\text{meas}}) + (H_{d,\text{nom}} - H_{d,\text{meas}})$; $d_{Y,\text{eff}} = d_{Y,\text{nom}} + \Delta H_{\text{wear}}$ | Chuẩn vận hành Delem DA-69S / Amada |
| **Lực chấn Offset / Z-Bend 1 nhát** | $F_{Z} = k_Z \cdot F_{\text{air}}$, với $k_Z \in [4.0, 5.0]$ (mặc định an toàn $k_Z = 4.5$) | Công nghiệp Offset/Z-Bend (`[P22_AlvaGupta2001, p.2]`) |
| **Bích tối thiểu Rolla-V vs V-Die** | V-Die: $b_{\min} \approx 0.7 V$; Rolla-V: M1 `3.0 mm`, M2 `8.5 mm`, M2.5 `16.8 mm` | Rolla-V RVP/RVS/RVM Data Sheet |
| **Số tam giác kín khi đùn đa giác 2D `n` đỉnh** | $T_{\text{manifold}} = 2(n - 2) + 2n = 4n - 4$ tam giác, thể tích $V = A_{2D} \cdot (z_1 - z_0)$ | Hình học 3D Manifold / Binary `.STL` |

---

## 4. Các Bẫy Công Nghiệp & Trường Hợp Biên (`Industrial Pitfalls`)

1. **Bẫy quên bù `TipOffsetX` khi lật chày Amada-Promecam:** Lật chày lệch tâm `7 mm` mà không bù `14 mm` vào trục `X` sẽ cắt/chấn sai hàng loạt ngay từ phôi đầu tiên.
2. **Bẫy va bầu kẹp trung gian (`Holder Front Protrusion`):** Phôi có mặt bích hồi cao vượt đỉnh chày cổ ngỗng `120 mm` sẽ đâm vào tay kẹp phía trước của bầu kẹp `H100/H150` — bắt buộc đổi sang chày `H160/H170` hoặc bỏ bầu kẹp trung gian!
3. **Bẫy xoay cối 4V (`Multi-V 60×60`) mà tưởng cối nhỏ lại:** Dù đang chọn rãnh `V10` trên khối `60×60 mm`, thân cối vẫn rộng `60 mm` (`±30 mm`), khác hẳn cối đơn mảnh `Narrow V16` (`±14 mm`) — dễ va chạm bích gập ngược mẫu `Z`.
4. **Bẫy ép lực Offset Z-Bend / Hemming lên chày cổ ngỗng:** Lực gấp `4.0–5.0×` sẽ gãy cổ ngỗng ngay lập tức (`MaxLoad = 350–450 kN/m < 600 kN/m`); bắt buộc khóa cứng tải trọng theo đúng `TonnageMultiplier`!
5. **Bẫy xuất `.STL` ngược pháp tuyến (`CW` thay vì `CCW`):** Đa giác 2D nhập từ `.DXF` có thể theo chiều kim đồng hồ (`Area < 0`); bắt buộc chuẩn hóa sang `CCW` (`Area > 0`) trước khi đùn 3D/STL để pháp tuyến hướng ra ngoài và tránh hỏng shading OpenGL / cắt va chạm.

---

## 5. Phân Tầng Kiến Trúc & Ranh Giới Bản Quyền

| Thành phần | Vị trí triển khai | Công nghệ / License | Ghi chú ranh giới |
| :--- | :--- | :--- | :--- |
| **SQLite `ToolCatalogStore`, 28-Tool Amada/Wila Seed, `ToolGeometryExtruder` (2D → 3D Mesh + Binary `.STL`), `Holder`/`Multi-V`/`TipOffsetX` Collision & `MultiSetupPartitioner`** | `repo-core` (`Pressbrake.Storage.Sqlite`, `Pressbrake.Simulation.Geometry/Planning`, `Pressbrake.Application`) | Thuần `.NET 10` (`Owner IP`, **0 `LGPL-2.1`**) | 100% tính toán thuần `.NET 10`; không phụ thuộc OCCT cho đọc `.DXF` 2D hay xuất `.STL`. Chỉ gọi Python Sidecar (`LGPL-2.1`) nếu người dùng nhập dao dạng `.STEP` 3D. |
| **OpenGL 3D Extruded Contour Renderer + `DM09` Tool Library + `DM03` Multi-Station + `DM04/DM05` `Tool Picker`** | `repo-hmi` (Avalonia 11 + Silk.NET OpenGL) | `.NET 10` (`MIT/Apache/BSD`) | Hiển thị thật toàn bộ 28+ dao từ Core IPC, preview 2D + 3D, gắn màu Xanh/Vàng/Đỏ theo đánh giá va chạm & tải trọng của Core. |

---

## 6. Bộ Test Số Mẫu (`Unit-Test Oracle — Topic 08`)

*(Đã kiểm chứng tự động 100% PASS trong [`tools/verify_formulas.py`](../tools/verify_formulas.py))*

| Test Case | Tham số đầu vào | Kết quả chuẩn (`Oracle`) | Sai số cho phép |
| :--- | :--- | :--- | :---: |
| **`T08-1` Bù lệch tâm chày Amada-Promecam** | `TipOffsetX = +7.0 mm`, `X_flange = 50.0 mm`, lật từ `normal → reversed` | `x_tip: +7.0 → -7.0 mm`, `ΔX_flip = -14.0 mm`, `X_cmd_reversed = 36.0 mm` | `±1e-6 mm` |
| **`T08-2` `Common Shut-Height` có `Die Riser` + Mòn dao** | `S1`: `H120` + `Die H60` + `Riser +50 mm` vs `S2`: `H170` + `Die H60`; chày mài hụt `0.45 mm` | `H_shut = 230.0 mm` (khớp `0.0 mm` → `VALID`), `ΔH_wear = +0.45 mm` | `±1e-6 mm` |
| **`T08-3` Va chạm Bầu kẹp trung gian (`HOLDER`)** | Chày cổ ngỗng `H120`, `Holder H100` lồi trước `26 mm`; mặt bích cao `135 mm` tại `x = -22 mm` | Né hốc `C-Feature` nhưng đụng `HOLDER` (`y=135 ∈ [120, 220]`, `x=-22 ∈ [-26, 20]`) → **`COLLISION_HOLDER`** | Exact |
| **`T08-4` Lực `Offset Z-Bend` & Bích tối thiểu `Rolla-V`** | `S235 t=2.0, V=16, b=1000 mm` (`F_air=133 kN`), `k_Z=4.5`; bích `9.0 mm` | `F_Z = 598.5 kN/m` (chặn trên cổ ngỗng `450 kN/m` → `OVERLOAD_LOCK`); bích `9.0 mm < 11.2 mm` (V16 chặn) nhưng `>= 8.5 mm` (`Rolla-V M2 PASS`) | `±0.1 kN/m` |
| **`T08-5` Toàn vẹn 28 biên dạng 2D → 3D/STL trong `amada_euro_catalog_seed.json`** | Đọc đủ `28` dao/cối + `3` holder + `4` riser | `28/28` đa giác 2D khép kín `CCW` (`Area > 0`), `0` cạnh tự cắt, mũi/rãnh đúng gốc `(0,0)`, đùn `L=100 mm` đúng `4n-4` tam giác manifold & thể tích `A*L` | Exact |
| **`T08-6` Tách Đa Setup khi vượt chiều dài bàn máy** | 3 trạm tổng dài `2950 mm` trên bàn `L_bed = 2500 mm` | Tách thành `Setup 1` (`<= 2500 mm`) + `Setup 2` (`<= 2500 mm`), `0` trạm tràn bàn | Exact |
