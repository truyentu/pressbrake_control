# Bản Thiết kế Kiến trúc `M4-U4` — Nhúng Trực Tiếp 3D Pressbrake Native OpenGL, Sidecar Pressbrake-Only & Cấu Hình Đa Biến Thể Trong Controller (`Linux HMI ↔ SMC606-IEC`)

- **Trạng thái:** `APPROVED_DIRECTION — READY_FOR_SWARM_EXECUTION` (Chủ dự án đã duyệt Hướng 1 ngày `2026-12-04`; `hardware_authorized = false`)
- **Đơn vị mở rộng:** `M4-U4` (kế thừa trực tiếp `M4-U3` Đợt A `grinding_system:feat/shared-pressbrake-v1.3` @ `0b97b3a3755e45ce53cb7858edc7d4898c518125` và Đợt B `p2/m4-u3-shared-sim-studio-integration`)
- **Nền tảng mục tiêu:** **Ubuntu 24.04 LTS `x86_64` Kiosk HMI** (Wayland & X11, Intel N97/N100 iGPU, cảm ứng `1280×800`, 24/7) giao tiếp Modbus TCP với **`Leadshine SMC606-IEC`** + đồng nhất 100% trên **Windows x64** (phát triển/QA).

---

## 1. Mục tiêu Cốt lõi & Ranh giới Kiến trúc

1. **Một cửa sổ App Desktop duy nhất (`Pressbrake.Hmi.Avalonia`):**
   - Đưa toàn bộ hình ảnh 3D máy chấn (`E01..E28`, chày/cối phân đoạn, tấm tôn `E22` biến dạng dẻo có nhớ đa bước `Step 1..N`, vỏ `XRAY_GHOST`, hộp tia `AOPD`, cảnh báo 12 luật va chạm) **nằm lọt hẳn bên trong viewport của `Pressbrake.Hmi.Avalonia`** qua **`OpenGlScene3DControl` (`Silk.NET.OpenGL` — OpenGL 3.3 Core / OpenGL ES 3.0)**.
   - **0 trình duyệt rời bắt buộc, 0 WebView2, 0 WebKitGTK (LGPL), 0 Chromium/CEF.**
   - Nút **`STOP` khẩn cấp (`MG12`)** luôn là lớp Avalonia trên cùng tuyệt đối; trần **`MaxGpuCacheBytes = 128 MB`** được đo trực tiếp từng byte VBO/EBO qua `GpuResourceBudget`.
2. **Chỉ lấy phần Pressbrake (0% Grinder / `MR-AE20` / G-code):**
   - Trích xuất hồ sơ vận hành **`pressbrake-sim-engine`** (sidecar chỉ nạp lõi toán `manifold3d` + bộ module Pressbrake từ `feat/shared-pressbrake-v1.3`, **loại bỏ hoàn toàn** `mr_ae20`, `grinding`, `gcode`, `cam`, giao diện web React).
   - Cách ly tuyệt đối với `pressbrake-core.service` (`SMC606-IEC` Modbus TCP `:502`): `pressbrake-sim.service` chạy ưu tiên thấp hơn (`MemoryMax=512M`, `CPUQuota=50%`, khóa cứng `127.0.0.1`), hỏng/restart không bao giờ làm rớt nhịp điều khiển PLC.
3. **1 Controller — Đa Biến Thể Máy Chấn (Cấu hình ngay bên trong Controller):**
   - Bổ sung phân mục **`5. 3D & Mô phỏng` (`5. 3D & Simulation`)** ngay bên trong `Machine Settings` (`MachineSettingsEditorView`) đồng bộ 1:1 với `MachineDriveConfigDto` & `MachineCalibrationLimitsDto`, cho phép 1 controller duy nhất cấu hình đủ mọi dòng máy chấn (`3/5/7/8/12` trục, kích thước bàn/vitme/họng C, `.STL`/`.STEP`, khuôn phân đoạn `ToolSet`/`Tooling`, gói tự chứa `.msim`, và chế độ mô phỏng `Offline / HIL / Live RO / Replay`).
   - **Bảo toàn 100% `56/56` PNG baselines** trong `docs/approved/` (không đổi 1 pixel trên các màn hình overview/mặc định).

---

## 2. Thiết kế 3 Trụ cột Kỹ thuật

### 2.1. Trụ cột 1 — `pressbrake-sim-engine` (Sidecar Pressbrake-Only, 0% Grinder)

1. **Đóng gói tách sạch khỏi máy mài (`pressbrake-sim-engine/` + `scripts/sync_pressbrake_sim_engine.py`):**
   - Tạo điểm vào FastAPI nhẹ `pressbrake_sim_engine/app.py` chỉ đăng ký:
     - `routers/pressbrake.py` (`/api/pressbrake/*`)
     - Endpoint khung cảnh tối ưu cho Native OpenGL:
       - **`GET /api/pressbrake/machines/{machine_id}/scene-bundle`**: trả JSON metadata cho từng link `E01..E28` (`linkId`, `elementCode`, `sceneGroup`, `visibilityGroup`, `defaultVisibility`, `xrayAlpha`, `featureFlag`, `baseColorRgb`, `initialMatrix4x4`) + URL tải mesh nhị phân.
       - **`GET /api/pressbrake/machines/{machine_id}/links/{link_id}/mesh.bin`**: trả thẳng định dạng nhị phân **12-byte `<B3xII` (`frameType=0x01`, `vertexCount`, `indexCount`) + interleaved `float32[V*6]` (`pos3, norm3`) + `uint32[I]`** khớp 1:1 với `encode_workpiece_mesh_binary` của `E22_sheet_metal` (tốc độ nạp VBO/EBO tức thì, 0 phụ thuộc thư viện glTF nặng!).
     - Các endpoint tương thích đã kiểm định: `WS /ws/sim` (`60 Hz` `SimStateFrame` link matrices + `<= 20 Hz` `0x01` binary `E22_sheet_metal`), `WS /ws/telemetry` (`16-Slot v1.3.0`), `POST /api/machines/{id}/program`, `POST /api/machines/{id}/cad-assets`, `POST /api/machines/{id}/assembly/op`, `GET/POST /api/machines/{id}/package/export|import` (`.msim`).
   - **Kiểm định lọc sạch (Zero-Grinder Gate):** Test tự động khẳng định `pressbrake-sim-engine` **không chứa** route/asset `mr_ae20`, `grinding`, `gcode`, `cam`, `flute`, `wheel` và từ chối mọi địa chỉ non-loopback (`HTTP 403`).
2. **Tự khởi động sạch trên Linux Kiosk & Windows:**
   - **Ubuntu 24.04 LTS:** Bổ sung [docs/deploy/systemd/pressbrake-sim.service](../../deploy/systemd/pressbrake-sim.service) (`Bind 127.0.0.1:8000`, `MemoryMax=512M`, `CPUQuota=50%`, `Restart=on-failure`, `NoNewPrivileges=true`).
   - **Windows & Linux Desktop (`repo-hmi`):** Bổ sung `PressbrakeSimSidecarSupervisor.cs` trong `repo-hmi` (`Features/Simulation/`, giữ **0 `Process.Start`** trong `repo-core/src`!), tự kiểm tra `SimStudioHealthProbe` trước khi khởi động sidecar nội bộ (nếu truyền `--sim-sidecar-cmd=` hoặc phát hiện gói sidecar đi kèm) và tắt sạch khi thoát app.

### 2.2. Trụ cột 2 — Nâng cấp `OpenGlScene3DControl` Thành Native 3D Pressbrake Renderer Trong App HMI

Tách modular 4 lớp dưới `repo-hmi/src/Pressbrake.Hmi.Avalonia/Rendering/` (mỗi file `<= 240` dòng, `avg <= 115`, `max <= 180` chars, **0 gói NuGet mới**, thuần `Silk.NET.OpenGL` + `.NET 10 BCL`):

1. **`SimMeshBinaryCodec.cs` (`<= 140` dòng):**
   - Giải mã zero-copy little-endian khung nhị phân 12-byte `<B3xII` (`frameType == 0x01`, `vertexCount`, `indexCount`) thành `(float[] InterleavedPosNorm, uint[] Indices, long EstimatedGpuBytes)` với kiểm tra tràn số `checked` & chặn index vượt biên fail-closed.
2. **`NativePressbrakeSceneStore.cs` (`<= 220` dòng):**
   - Kho trạng thái thread-safe giữ:
     - Danh sách static link meshes (`E01..E28`) kèm `4×4` world matrix hiện tại, `baseColorRgb`, `xrayAlpha`, `visibilityGroup`, `isVisible`.
     - Dynamic mesh `E22_sheet_metal` (`meshVersion`, `InterleavedPosNorm`, `Indices`).
     - Trạng thái `pressbrake_state` (`subPhase`, `triggerMode`, `automationHandshake`, `activeBendIndex`, `committedBends`, `hookerMode`, `motionSourceMode`) và danh sách link đang cảnh báo va chạm (`CRITICAL` đỏ, `WARNING` vàng hổ phách).
     - Envelope `(bendingLengthMm, maxDaylightMm, throatDepthMm)` để căn tự động camera preset (`ISO_FRONT_RIGHT`, `FRONT`, `SIDE`, `REAR`, `TOP`) cho mọi khổ máy `300..6000 mm`.
3. **`NativeSimStreamClient.cs` (`<= 230` dòng):**
   - Client thuần .NET 10 (`HttpClient` + `ClientWebSocket`, khóa cứng `IsLoopbackHost`) tải `scene-bundle` + `links/{id}/mesh.bin`, giữ kết nối `/ws/sim` với reconnect backoff `500 ms -> 5 s`, cập nhật `NativePressbrakeSceneStore` không block UI thread và gọi `RequestNextFrameRendering()` qua `OnDemandRenderGate`.
4. **`PressbrakeGlMeshRenderer.cs` (`<= 250` dòng) & nối gọn vào `OpenGlScene3DControl.cs` (`<= 220` dòng):**
   - Shader `OpenGL 3.3 Core` / `OpenGL ES 3.0` (`aPos` + `aNorm`, uniform `uMvp`, `uModel`, `uNormalMat`, `uColor`, `uAlpha`, 2 nguồn sáng key+fill Phong giúp nhìn rõ rãnh V, mép tôn gập, chày cổ ngỗng, cữ sau).
   - **Render 2 lượt chuẩn xác:**
     - *Pass 1 (Opaque):* Sàn lưới tham chiếu + các cụm rắn (`E01..E23`, `E26..E28`, `E22_sheet_metal`), màu highlight trực tiếp theo `collision_report` (`CRITICAL`/`WARNING`).
     - *Pass 2 (Translucent):* Bật `Blend (SrcAlpha, OneMinusSrcAlpha)`, `DepthMask(false)` vẽ `E24_top_hood` (`0.18`), `E25_side_guards` (`0.15`), và hộp tia `E12_aopd_laser_guard` (đỏ khi `GUARD_TRIP`, xanh lam khi armed).
   - **Quản trị trần `128 MB` GPU tuyệt đối:** Mọi VBO/EBO của từng link và `E22` đều phải đi qua `Budget.TryReserve(bytes)` / `Budget.Release(bytes)`; nếu vượt `MaxGpuCacheBytes` (`128 MB`) hoặc mất GL context → giải phóng toàn bộ handle và tự chuyển về **Analytical Internal 3D → Skia 2D** trong `< 1 frame`.
5. **Tích hợp trên `PB01-PREVIEW` & `PB09` (giữ nguyên 100% `56/56` PNG parity):**
   - **`PB01-PREVIEW`:** Khi sidecar sẵn sàng, chế độ **`3D`** render trực tiếp full máy chấn 3D ngay trong khung giữa của `PB01-PREVIEW` (nút **`STOP`** luôn nổi trên cùng), kèm dải điều khiển gọn khi sidecar active: preset góc nhìn (`ISO / FRONT / SIDE / TOP`), nút bật/tắt vỏ `XRAY`, nút chạy chu trình offline (`PLAY / PAUSE / STEP / RESET`), và HUD ngắn hiển thị `SubPhase`, `H1–H3`, trạng thái va chạm. Giữ nguyên chế độ fallback `Native Sidecar 3D -> Analytical Internal 3D -> Skia 2D` (và giữ tùy chọn mở rộng `CompanionBrowserSimHost` nếu cần debug).
   - **`PB09` (Manual Movement):** Khi sidecar hoạt động và người dùng bật nút **`3D LIVE`** (ẩn hoàn toàn khi chưa bật để giữ `56/56` PNG parity), hiện khung `OpenGlScene3DControl` live ngay trong màn `PB09` theo dõi tức thời các trục `Y1/Y2/X/R/Z1/Z2` khi nhấn giữ jog.

### 2.3. Trụ cột 3 — Cấu Hình Đa Biến Thể & Mô Phỏng Trực Tiếp Trong `Machine Settings`

Mở rộng sạch bên trong `Features/MachineSettings/` (không sửa 1 pixel nào trên `ParametersQuit` overview hay bất kỳ ảnh baseline nào trong `56/56` PNG!):

1. **Tab thứ 5 trong `Machine Settings` (`DRIVE`): `5. 3D & Mô phỏng` (`5. 3D & Simulation`):**
   - **`MachineSettingsSimConfigViewModel.cs` (`<= 240` dòng):** Quản lý trạng thái cấu hình biến thể 3D, kết nối HTTP loopback tới `/api/pressbrake/*`, giữ đồng bộ 1:1 với `DraftDrive` (`MachineDriveConfigDto`) & `DraftCalib` (`MachineCalibrationLimitsDto`).
   - **`MachineSettingsSimTabView.cs` (`<= 240` dòng):** Giao diện cảm ứng `1280×800` `VI/EN` gồm 4 khu vực gọn trong 1 `ScrollViewer`:
     1. **Preset Biến thể & Khung máy:** Nút chọn nhanh **`3T Mini (SingleY)` · `5T Tiết kiệm` · `7T Chuẩn` · `8T Delta-X` · `12T Automation (SF1/SF2)`**, chỉnh `throatDepthMm`, bật/tắt `LinearScale`, `AOPD`, `Crown`, `SF1/SF2`, và nút **`Sinh lại mô hình 3D` (`Generate 3D Variant`)** gọi `POST /api/pressbrake/variants/generate` từ chính `MachineDriveConfigDto` + `MachineCalibrationLimitsDto` hiện hành.
     2. **Nạp CAD `.STL`/`.STEP` theo cụm `E01..E28`:** ComboBox chọn cụm chuẩn (`E01_side_frame_L/R`, `E09_upper_ram`, `E14_upper_punch`, `E16_lower_vdie`, `E24_top_hood`, `E25_side_guards`, `E27/E28`...), chọn file `.STL`/`.STEP` (có lọc đường dẫn an toàn), đặt `Pivot-Only` (`X/Y/Z`), bật `XRAY_GHOST`, và bấm **`Nạp & Thay cụm Mesh`**.
     3. **Khuôn phân đoạn (`ToolSet`/`Tooling`) & Gói `.msim`:** Chọn mã chày/cối từ thư viện (2D/DXF hoặc 3D STL), thêm/chỉnh đoạn khuôn (`z_start_mm`, `length_mm`, `flipped_180_z`, tai sừng `horn_left/right`), bấm **`Áp dụng khuôn phân đoạn`**, và 2 nút **`Xuất gói .msim`** / **`Nhập gói .msim`** để nhân bản trọn bộ cấu hình máy sang tủ controller khác.
     4. **Chế độ nguồn mô phỏng (`Motion Source`):** Chọn **`Offline Preview`** · **`VirtualPLC HIL (127.0.0.1)`** · **`Live SMC606 Twin (Read-Only)`** · **`Blackbox .jsonl Replay`** (`Load / Play / Pause / Step / Jump-to-Fault`), kèm hiển thị trạng thái kết nối sidecar & ngân sách VRAM thực tế (`MB / 128 MB`).
   - **`MachineSettingsSimApiClient.cs` (`<= 200` dòng):** Client HTTP loopback gọi toàn bộ `/api/pressbrake/*` + `/api/machines/{id}/cad-assets` + `/api/machines/{id}/assembly/op` + `.msim` import/export.
2. **Đồng bộ `Pressbrake.Core` (`repo-core`):**
   - Bổ sung tùy chọn nhẹ trên `MachineSimStudioPublisher` để khi `MachineSettingsService` commit cấu hình `DRIVE`/`CALIB` mới, tự động đồng bộ lại biến thể 3D qua `POST /api/pressbrake/variants/generate` (nếu `--sim-studio-url` đang bật), bảo đảm thông số chạy `SMC606-IEC` và hình học 3D luôn khớp tuyệt đối 1:1.

---

## 3. Kế hoạch Kiểm định Toàn diện (`Verification Plan`)

1. **Zero-Grinder & Sidecar Gate (`pytest`):**
   - `pressbrake-sim-engine` chạy độc lập 100% không import/expose route `mr_ae20` / `grinding` / `gcode`; kiểm `GET /api/pressbrake/machines/{id}/scene-bundle` & `links/{id}/mesh.bin` khớp định dạng 12-byte `<B3xII` với `E22_sheet_metal`; kiểm non-loopback `HTTP 403`.
2. **Native OpenGL 3D & GPU Cap (`Pressbrake.Hmi.Tests` xUnit):**
   - `SimMeshBinaryCodecTests`: kiểm giải mã 12-byte `<B3xII`, chống tràn số, chống index vượt biên.
   - `NativePressbrakeSimRendererTests`: kiểm nạp `scene-bundle` + `0x01` binary mesh, cập nhật `4×4` matrix & highlight va chạm `CRITICAL`/`WARNING`, kiểm `GpuResourceBudget` khóa cứng `<= 128 MB` và tự fallback `Native Sidecar 3D -> Analytical 3D -> Skia 2D`, kiểm `56/56` PNG parity giữ nguyên 100%.
   - `MachineSettingsSimConfigTests`: kiểm preset `3/5/7/8/12` trục đồng bộ `MachineDriveConfigDto`, gọi mock `/api/pressbrake/variants/generate`, nạp CAD `.STL`/`.STEP`, áp khuôn phân đoạn, xuất/nhập `.msim`, chuyển 4 chế độ mô phỏng, và xác nhận `ParametersQuit` overview giữ `0` pixel thay đổi.
3. **Cổng Quản trị & Zero-Leak (`pressbrake`):**
   - `scripts/gen_smc606_registers.py --check`, `scripts/export_plcopen_xml.py --check`, `scripts/gate_phase2.py --unit M4-U4` (`0` vi phạm, mọi file code `<= 280L / avg <= 115 / max <= 180`), `scripts/gate_local.ps1 -Strict` (`0` leaks, `0` `Process.Start` trong `repo-core/src`, `0` GPL/LGPL, `29/29` approvals, `13/13` checksums), `Pressbrake.Hmi.Avalonia.exe --self-check = OK`.
   - *(Kiểm thử thực địa Ubuntu 24.04 Wayland/X11 + soak test 48–72h Intel N97/N100 gộp vào `PB-DEBT-03` khi triển khai lên panel IPC thật).*
