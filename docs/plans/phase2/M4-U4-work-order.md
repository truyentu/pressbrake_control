# Work Order `M4-U4` — Nhúng Trực Tiếp Native OpenGL 3D Pressbrake, Sidecar Pressbrake-Only & Cấu Hình Đa Biến Thể Trong `Machine Settings`

> **Trạng thái:** `DONE — AUDITED APPROVED (Đợt A & Đợt B)` — Đã hoàn tất trọn vẹn Đợt A (`grinding_system:feat/shared-pressbrake-v1.3` @ `250a8b9493a81952fc63a7e5161fdfa6adf80132`, `APPROVED`) và Đợt B (`p2/m4-u4-native-embedded-sim-and-config`, `272/272` xUnit PASS, `56/56` PNG parity, `Zero-Leak Audit = PASS`, `APPROVED`; xem thiết kế chi tiết tại [M4-U4-native-embedded-sim-architecture.md](M4-U4-native-embedded-sim-architecture.md)).

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M4-U4",
  "milestone_id": "M4",
  "branch_name": "p2/m4-u4-native-embedded-sim-and-config",
  "target_repos": ["pressbrake-docs", "repo-core", "repo-hmi"],
  "external_repo_branch": "grinding_system:feat/shared-pressbrake-v1.3",
  "files_allowed": [
    "docs/plans/phase2/*",
    "docs/contracts/sim_studio_pin.json",
    "docs/deploy/systemd/pressbrake-sim.service",
    "docs/deploy/systemd/README.md",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md",
    "scripts/sync_pressbrake_sim_engine.py",
    "repo-core/src/Pressbrake.Application/MachineSimStudioPublisher.cs",
    "repo-core/src/Pressbrake.Application/SimPublishingTransport.cs",
    "repo-core/src/Pressbrake.Application/Core/CoreApplicationService.TransportAndSettings.cs",
    "repo-core/tests/Pressbrake.Core.Tests/MachineSimStudioPublisherTests.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Program.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Rendering/SimMeshBinaryCodec.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Rendering/NativePressbrakeSceneStore.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Rendering/NativeSimStreamClient.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Rendering/PressbrakeGlMeshRenderer.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Rendering/OpenGlScene3DControl.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Simulation/ExternalSimStudioConfig.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Simulation/PressbrakeSimSidecarSupervisor.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Simulation/NativeSimViewportToolbar.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Numerical/Pb01Preview2D3DSurfaceView.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Operations/Pb09ManualSurfaceView.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Operations/Pb09ManualSurfaceView.Layout.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineSettingsViewModel.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineSettingsEditorView.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineSettingsSimApiClient.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineSettingsSimConfigViewModel.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineSettingsSimTabView.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/MachineSettings/MachineSettingsToolingCadPanel.cs",
    "repo-hmi/tests/Pressbrake.Hmi.Tests/NativePressbrakeSimRendererTests.cs",
    "repo-hmi/tests/Pressbrake.Hmi.Tests/MachineSettingsSimConfigTests.cs"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Phạm vi & Ranh giới Bất biến
- **Mục tiêu:** Đưa trọn vẹn mô phỏng 3D Pressbrake (`E01..E28`, biến dạng dẻo có nhớ `E22`, 12 luật va chạm, khuôn phân đoạn, CAD `.STL`/`.STEP`, gói `.msim`, đa biến thể `3/5/7/8/12` trục) **trực tiếp vào bên trong 1 cửa sổ `Pressbrake.Hmi.Avalonia`** qua `OpenGlScene3DControl` (`Silk.NET.OpenGL`, OpenGL 3.3 Core / OpenGL ES 3.0) chạy đồng nhất trên **Ubuntu 24.04 Kiosk (Wayland/X11) ↔ `SMC606-IEC`** và Windows x64, cùng sidecar **Pressbrake-only** (0% Grinder / `MR-AE20` / G-code).
- **Ranh giới bất biến (`Scope OUT`):**
  1. Giữ `hardware_authorized = false` trên mọi kho; mọi kết nối HTTP/WS/Modbus khóa cứng loopback `127.0.0.1` / `::1`.
  2. Giữ nguyên `repo-contracts` (`Pressbrake.Contracts v1.3.0`, 0 sửa), `repo-hardware` (0 sửa), và `docs/contracts/smc606_register_map.json` (`0xE7FE7A80`).
  3. Không chạm `docs/approved/`, 13 file niêm phong (`scripts/lock_rules.py`), hay thư mục loại trừ `606bas/docs`; **0 `Process.Start`** trong `repo-core/src`; **0 gói NuGet mới / 0 GPL/LGPL** trong `repo-hmi`; **0 xóa file/nhánh cũ**; **0 `git push`** nếu chưa có lệnh riêng.
  4. Bảo toàn 100% **`56/56` PNG baselines** (`ParametersQuit` overview, `PB01-PREVIEW` & `PB09` mặc định không đổi 1 pixel) và trần **`128 MB` GPU**.
  5. Mọi file code dirty tuân thủ `<= 280` dòng, `avg <= 115`, `max <= 180` chars.

## 2. Hai Đợt Thực Thi & Kiểm Toán Độc Lập

### Đợt A — Pressbrake-Only Sidecar Engine & Binary Link Mesh Bundle (`grinding_system:feat/shared-pressbrake-v1.3`)
1. Trên nhánh `feat/shared-pressbrake-v1.3` (vẫn giữ **0 sửa đổi** 3 đường dẫn đóng băng `docs/contracts/`, `backend/src/machine_sim/core/`, `machines/mr_ae20_4axis_grinder/machine.json` và giữ diff `server/app.py` tối thiểu):
   - Bổ sung vào `routers/pressbrake.py`:
     - `GET /api/pressbrake/machines/{machine_id}/scene-bundle` (metadata `E01..E28`: `element_code`, `scene_group`, `visibility_group`, `default_visibility`, `xray_alpha`, `feature_flag`, `base_color_rgb`, `initial_matrix4x4`, `mesh_url`).
     - `GET /api/pressbrake/machines/{machine_id}/links/{link_id}/mesh.bin` (xuất nhị phân 12-byte `<B3xII` + interleaved `float32[V*6]` + `uint32[I]` khớp 1:1 `encode_workpiece_mesh_binary`).
   - Tạo điểm vào độc lập **`backend/src/machine_sim/pressbrake_sidecar_app.py`** (`Pressbrake-only FastAPI app`): chỉ nạp Pressbrake routes (`/api/pressbrake/*`, `/ws/sim`, `/ws/telemetry`, `/api/machines/{id}/{program,cad-assets,assembly/op,package/export,package/import}`) và chặn hoàn toàn mọi route/asset `mr_ae20` / `grinding` / `gcode` / `cam` / frontend React (`404`).
   - Viết test TDD `backend/tests/test_pressbrake_sidecar_only.py` xác minh Zero-Grinder Isolation, `scene-bundle` + `mesh.bin` 12-byte header/vertex/index parity, và non-loopback `HTTP 403`.

### Đợt B — Native Embedded OpenGL 3D, Sidecar Supervisor & In-Controller `Machine Settings` (`pressbrake` `.NET 10`)
1. **`pressbrake-docs`:**
   - Thêm `docs/deploy/systemd/pressbrake-sim.service` (`127.0.0.1`, `MemoryMax=512M`, `CPUQuota=50%`, tách biệt `pressbrake-core.service`) + cập nhật `docs/deploy/systemd/README.md`.
   - Thêm `scripts/sync_pressbrake_sim_engine.py` (đóng gói/đồng bộ sạch đúng phần Pressbrake từ `sim_studio_pin.json`, từ chối mọi file Grinder/MR-AE20) và cập nhật `docs/contracts/sim_studio_pin.json`.
2. **`repo-core` (`0` `Process.Start`):**
   - Nối tự động đồng bộ `MachineDriveConfigDto` + `MachineCalibrationLimitsDto` sang `POST /api/pressbrake/variants/generate` qua `MachineSimStudioPublisher` khi `CoreApplicationService` commit cấu hình máy mới (non-blocking, loopback-only).
3. **`repo-hmi` (`0` NuGet mới, `<= 128 MB` GPU, `56/56` PNG parity):**
   - **Native OpenGL 3D Streaming (`Rendering/`):** Tạo `SimMeshBinaryCodec.cs`, `NativePressbrakeSceneStore.cs`, `NativeSimStreamClient.cs`, `PressbrakeGlMeshRenderer.cs`; nâng cấp `OpenGlScene3DControl.cs` render 2 pass (Opaque + Translucent `XRAY_GHOST`/`AOPD`), highlight va chạm `CRITICAL`/`WARNING`, khóa `GpuResourceBudget <= 128 MB`, fallback `Native Sidecar 3D -> Analytical 3D -> Skia 2D`.
   - **Sidecar Supervisor & Viewport Controls (`Features/Simulation/`):** Tạo `PressbrakeSimSidecarSupervisor.cs` (tự khởi chạy/dừng sạch sidecar Pressbrake-only khi có cấu hình, loopback-only) & `NativeSimViewportToolbar.cs` (`ISO/FRONT/SIDE/TOP`, `XRAY`, `PLAY/PAUSE/STEP/RESET`, HUD `SubPhase`/`H1–H3`/va chạm); nối vào `Pb01Preview2D3DSurfaceView.cs` và `Pb09ManualSurfaceView.cs` (ẩn mặc định khi chưa cấu hình để giữ `56/56` PNG parity).
   - **Cấu hình Đa biến thể trong Controller (`Features/MachineSettings/`):** Thêm sub-tab thứ 5 `5. 3D & Mô phỏng` (`5. 3D & Simulation`) trong `MachineSettingsEditorView.cs` / `MachineSettingsViewModel.cs` cùng 4 file modular (`MachineSettingsSimApiClient.cs`, `MachineSettingsSimConfigViewModel.cs`, `MachineSettingsSimTabView.cs`, `MachineSettingsToolingCadPanel.cs`) hỗ trợ đầy đủ preset `3/5/7/8/12` trục + kích thước + `throatDepthMm`, nạp `.STL`/`.STEP` từng cụm `E01..E28` + `Pivot-Only`, khuôn phân đoạn `ToolSet`/`Tooling`, xuất/nhập `.msim`, và chọn 4 chế độ nguồn mô phỏng (`Offline / HIL / Live RO / Replay`).
   - **TDD Tests:** `NativePressbrakeSimRendererTests.cs` & `MachineSettingsSimConfigTests.cs`.

## 3. Lệnh Kiểm Chứng Nghiệm Thu
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/export_plcopen_xml.py --check
& $py -B scripts/gate_phase2.py --unit M4-U4
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
