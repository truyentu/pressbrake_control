# Work Order `M4-U3` — Nâng Cấp & Tích Hợp Nền Tảng `MachineSim Studio` Đa Biến Thể (`16-Slot v1.3.0`, `60 FPS` Telemetry & Fallback `128 MB` GPU)

> **Trạng thái:** `DONE — AUDITED APPROVED (Đợt A & Đợt B)` — Đã hoàn tất trọn vẹn Đợt A (`grinding_system:feat/shared-pressbrake-v1.3` @ `0b97b3a3755e45ce53cb7858edc7d4898c518125`, `APPROVED`) và Đợt B (`p2/m4-u3-shared-sim-studio-integration`, `264/264` xUnit PASS, `Zero-Leak Audit = PASS`, `APPROVED`; xem thiết kế tại [M4-U3-shared-sim-studio-architecture.md](M4-U3-shared-sim-studio-architecture.md)).

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M4-U3",
  "milestone_id": "M4",
  "branch_name": "p2/m4-u3-shared-sim-studio-integration",
  "target_repos": ["pressbrake-docs", "repo-hardware", "repo-core", "repo-hmi"],
  "external_repo_branch": "grinding_system:feat/shared-pressbrake-v1.3",
  "files_allowed": [
    "docs/plans/phase2/*",
    "docs/contracts/sim_studio_pin.json",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md",
    "repo-hardware/*packages.lock.json",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/Pressbrake.Transport.Smc606Modbus.csproj",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/VirtualPlcVariantConfig.cs",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/VirtualPlcStateEngine.cs",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/VirtualPlcModbusTwin.cs",
    "repo-hardware/tests/Pressbrake.Hardware.Tests/VirtualPlcMultiSlotTests.cs",
    "repo-core/*packages.lock.json",
    "repo-core/src/Pressbrake.Application/SimStudioPublisherOptions.cs",
    "repo-core/src/Pressbrake.Application/MachineSimStudioPublisher.cs",
    "repo-core/src/Pressbrake.Application/SimPublishingTransport.cs",
    "repo-core/src/Pressbrake.Core/Pressbrake.Core.csproj",
    "repo-core/src/Pressbrake.Core/Program.cs",
    "repo-core/src/Pressbrake.Core/VirtualPlcHilBridge.cs",
    "repo-core/tests/Pressbrake.Core.Tests/Pressbrake.Core.Tests.csproj",
    "repo-core/tests/Pressbrake.Core.Tests/MachineSimStudioPublisherTests.cs",
    "repo-core/tests/Pressbrake.Core.Tests/VirtualPlcSimEndToEndTests.cs",
    "repo-hmi/*packages.lock.json",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Program.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Numerical/Pb01Preview2D3DSurfaceView.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Operations/Pb09ManualSurfaceView.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Operations/Pb09ManualSurfaceView.Layout.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Simulation/ExternalSimStudioConfig.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Simulation/SimStudioHealthProbe.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Simulation/IExternalSimViewportHost.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Simulation/CompanionBrowserSimHost.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Simulation/ExternalSimStudioLaunchBar.cs",
    "repo-hmi/tests/Pressbrake.Hmi.Tests/ExternalSimStudioIntegrationTests.cs"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Điều Kiện Tiên Quyết (`Prerequisites`), Phạm Vi & Ranh Giới An Toàn
- **Tiên quyết (Đã chốt `2026-12-04`):**
  1. Chiến dịch Phase 2A (`M0-U1 -> M3-U4`) đã hoàn tất (`241/241` xUnit PASS, `hardware_authorized = false`, `SchemaFingerprintCrc32 = 0xE7FE7A80` khớp 4/4 artifact).
  2. Hoàn tất **`M4-U1`** (`PB-DEBT-06`, tách `CoreApplicationService` trong `repo-core`) và **`M4-U2`** (`PB-DEBT-08`, tách `KioskShellViewModel` & `Pb09ManualSurfaceView` trong `repo-hmi`) trước khi thực thi `M4-U3`. *(Lưu ý: `M4-U3` vẫn dùng mẫu Decorator Seam sạch trên `ITransport`, đồng thời có thể mở thêm điểm kích hoạt `3D TWIN` từ `PB09` sau khi `M4-U2` tách gọn file.)*
- **Các quyết định triển khai đã khóa:**
  - Phát triển `machine_sim_studio` trên nhánh PR `feat/shared-pressbrake-v1.3` trong `truyentu/grinding_system.git` kèm nhánh fallback kiểm tag outer repo cho `verify_gate.ps1` (tách repo độc lập `truyentu/machine_sim_studio.git` sau khi `M4-U3` merge xanh).
  - `VirtualPlcStateEngine` tại `M4-U3` chỉ mở cấu hình `enabledSlotsMask` + `dualScrewMode`; logic Cam `SF1/SF2` & `AngleCheckReHit` trên PLC ảo giữ về `M5-U1`.
  - Nghiệm thu thực địa Ubuntu 24.04 Kiosk (Wayland/X11 + soak test 48–72h trên Intel N97/N100) ghép chung đợt đóng `PB-DEBT-03`.
- **Ranh giới bất biến (`Scope OUT`):**
  1. Giữ `hardware_authorized = false` trên mọi kho; mọi kết nối Modbus TCP / WS / HTTP bị khóa cứng chỉ chấp nhận `127.0.0.1` / `::1` loopback.
  2. Giữ nguyên `Pressbrake.Contracts v1.3.0` (`0` thay đổi `repo-contracts`) và `docs/contracts/smc606_register_map.json` (`0xE7FE7A80`).
  3. Tuyệt đối không chạm `docs/approved/`, 13 file niêm phong (`scripts/lock_rules.py`), hay thư mục loại trừ `E:/DEV_CONTEXT_PROJECTs/dmc_motion/606bas/docs`; không dùng `Process.Start` trong `repo-core/src`; không thêm gói `GPL/LGPL` vào `repo-hmi`.
  4. Phía `grinding_system/machine_sim_studio`: **0 sửa đổi / 0 thêm file** trong `docs/contracts/`, `backend/src/machine_sim/core/`, và `machines/mr_ae20_4axis_grinder/machine.json`; bảo toàn 100% `513/513` cổng kiểm định của `verify_gate.ps1`.
  5. Mọi file code mới/sửa trong `pressbrake` tuân thủ `<= 280` dòng, trung bình `<= 115` ký tự/dòng, tối đa `<= 180` ký tự/dòng.

## 2. Yêu Cầu Kỹ Thuật Theo 2 Phân Hệ Đồng Bộ

### 2.1. Phân hệ A — `grinding_system/machine_sim_studio` (Nhánh `feat/shared-pressbrake-v1.3`)
1. **Hợp đồng v1.3.0 Tương thích Ngược (`pressbrake_telemetry.py`, `sim.ts`, `embedBridge.ts`, `App.tsx`, `PressbrakeStatusPanel.tsx`, `EmbedHud.tsx`):**
   - Mở rộng `TelemetryAxisId` lên đủ 16 slot (`Y1..AUX3`), chấp nhận `commandMm`/`encoderMm = null` khi `quality in ("UNMAPPED", "FAULT", "STALE", "NOT_INSTALLED")` và bỏ qua trục không hữu hạn khỏi `world_axes`/`mergedAxes`.
   - Bổ sung `receiveMonoMs`, `subPhase` (đủ 13 giá trị chuẩn `Smc606RegisterMap.SubPhase`), `triggerMode`, `automationHandshake` (`H1–H3`), nullable `pedal`/`y1Y2SkewMm`/`activeFaultCodes`, `ramTopology` (`SingleScrewY | DualScrewY1Y2`), nullable `maxLoadTonPerMeter`/`y1IndepCorrMm`/`y2IndepCorrMm`, và validator chuẩn hóa đệ quy `PascalCase -> camelCase`.
   - Thêm `"Faulted"`, `"Unknown"` vào `CyclePhase` và `"Unknown"` vào `PedalState` kèm cập nhật exhaustive `PEDAL_STYLE`, `ALERT_PHASE_META` (`PressbrakeStatusPanel.tsx`) và `EmbedHud.tsx`. Giữ nguyên 100% 5 hằng số bị khóa bởi `embedBridge.test.ts:57-89`.
2. **Đường ống Telemetry 60 Hz (3 Chế độ, Không G-code) & Peak Penetration Memory (`plugins/pressbrake_plasticity.py`, `drivers/pressbrake_hil_driver.py`, `drivers/pressbrake_replay.py`):**
   - **Mode A (Offline Multi-Step S-Curve Preview):** Mở rộng `generate_8phase_cycle` thành 10 pha + `subPhase` + `BackgaugeRetractX` + `AngleCheckReHit` + `SF1/SF2` + commit nếp gấp `Step 1..N` (giữ wrapper cũ).
   - **Mode B (Closed-Loop HIL `127.0.0.1`):** Thêm `HOLDING_INT32_CDAB`/`HOLDING_UINT32_CDAB` vào `plc_config_mapper.py`; `pressbrake_hil_driver.py` đọc 4 chunk FC03 `<= 60` DINTs (`DDS[0..22]`, `DDS[64..123]`, `DDS[124..183]`, `DDS[184..192]`), xác minh `0x50423630`, `0xE7FE7A80`, `DDS[13] == DDS[192]` (retry `<= 3`); phản hồi ngược cảm biến qua loopback bridge (`VirtualPlcModbusTwin` `PlcFaultInjector`) hoặc FC16 `DDS[19]=4` / `DDS[15..16]` / `DDS[20]` (`SMC IEC Studio` SoftPLC). Chặn non-loopback với `HTTP 403`.
   - **Mode C (Live Twin Read-Only & `.jsonl` Replay):** Nhận luồng WS `/ws/telemetry` Read-Only và hỗ trợ replay `.jsonl` của `BlackboxFlightRecorder` (PascalCase + lọc metadata rỗng `frameCount: 0`).
   - **`SheetMetalPlasticMemory` (`E22_sheet_metal`):** Lưu đơn điệu `d_peak` chống bung tôn trong `Decompression`/`AngleCheckReHit`, hỗ trợ chuỗi mặt bích đa bước `Step 1..N` (`flipPart`), và nâng cấp `evaluate_pressbrake_safety` (12 rules) nhận `sub_phase` + `SF_CAM_TRACKING_DRIFT`.
3. **Đa Biến thể, CAD `.STL/.STEP`, Tooling Phân đoạn, `.msim` & `IPanelHooker`:**
   - `builder/pressbrake_variant_generator.py`: sinh `machine.json` v1.1 chuẩn `E01..E28` cho `3 / 5 / 7 / 8 / 12` trục khớp `MachineDriveConfigDto` (`mounts.workpiece` tại `[0,0,L/2]`; 2 nhánh `prismatic` độc lập cho `X/X2` & `R/R2` tránh bẫy `dual_gantry_coupled`; `SF1/SF2` `axis=[0,0,1], sign=-1`; tham số thứ 5 optional `envelope?` trong `viewportHelpers.ts`).
   - `builder/assembly_ops.py`: bảo toàn `element_code`, `scene_group`, `visibility_group`, `default_visibility`, `xray_alpha`, `feature_flag` khi `replace_existing=true`; áp ngưỡng decimation theo nhóm link (`<= 3k–5k` tris vùng va chạm nóng, tổng active collision `<= 25k` tris `< 4 ms/frame`).
   - `tooling/pressbrake_tooling.py`: tách `PressbrakeToolCatalog` (2D/DXF/3D) & `PressbrakeToolingSetup` (Segmented Tooling hợp nhất qua `manifold3d.Manifold.compose()` vào `E14_upper_punch`/`E16_lower_vdie`).
   - `builder/package_archive.py`: sửa truyền thiếu `base_dir` tại dòng `334`, đóng gói `tools_meshes/*` và các optional pressbrake entries, giữ `format_version = "1.0"` + `sha256`.
   - `plugins/pressbrake_hooker.py`: `WorkpieceHookerController` Zero-Jump đồng bộ cả `link_matrices["E22_sheet_metal"]`, `collision_engine` (`mount_name=None`, `extra_poses`), và `t_work` trong Rule 2 & Rule 9.
   - `routers/pressbrake.py`: gom toàn bộ `/api/pressbrake/*` qua `register_pressbrake_routes(...)` (diff `~15` dòng trên `server/app.py`).
   - `scripts/verify_gate.ps1`: bổ sung nhánh fallback kiểm tag `studio-v1.1.0-hardened` trên outer repo `grinding_system` khi chạy từ bản clone GitHub không có `machine_sim_studio/.git` lồng (giữ nhánh `.git` lồng làm ưu tiên số 1 để máy local vẫn xanh 100%).

### 2.2. Phân hệ B — Phía `pressbrake` (`.NET 10`)
1. **`repo-core` (`MachineSimStudioPublisher` + `--transport=virtual-plc`):**
   - `Pressbrake.Application`: tạo `SimStudioPublisherOptions.cs`, `MachineSimStudioPublisher.cs` (WS/HTTP camelCase, `Channel(Capacity=1, DropOldest)`, khóa loopback, `0` `Process.Start`), `SimPublishingTransport.cs` (Decorator bọc `FlightRecordingTransport`).
   - `Pressbrake.Core`: tạo `VirtualPlcHilBridge.cs` (loopback-only cầu nối vào `PlcFaultInjector`); cập nhật `Program.cs` (`<= 230` dòng) hỗ trợ `--sim-studio-url=` và `--transport=virtual-plc` (chỉ `127.0.0.1`, giữ `HARDWARE_TRANSPORT_FORBIDDEN` cho mọi transport live); thêm `<PackageReference Include="Pressbrake.Transport.Smc606Modbus" Version="1.3.0" />` chỉ trên `Pressbrake.Core.csproj` (và xuất bản lại `repo-core/artifacts/publish` sạch `0` leaks).
2. **`repo-hardware`:** Tạo `VirtualPlcVariantConfig.cs` (`<= 80` dòng) và nối tham số tùy chọn `enabledSlotsMask` / `dualScrewMode` (mặc định `0x7Fu` / `true`) trên `VirtualPlcStateEngine.cs` & `VirtualPlcModbusTwin.cs` (`<= 270` dòng/file).
3. **`repo-hmi` (`?embed=true` Companion Host + Fallback `OpenGlScene3DControl` / 2D Skia dưới `128 MB`):**
   - Tạo 5 file mới `<= 200` dòng dưới `Features/Simulation/` (`ExternalSimStudioConfig.cs`, `SimStudioHealthProbe.cs`, `IExternalSimViewportHost.cs`, `CompanionBrowserSimHost.cs`, `ExternalSimStudioLaunchBar.cs`, `0` NuGet mới).
   - Nối gọn (`<= 8` dòng) vào `Pb01Preview2D3DSurfaceView.cs` (giữ `<= 272` dòng) & `Program.cs`: mở `?embed=true` tách tiến trình (Windows & Ubuntu Kiosk), giải phóng cả `_view3d.ReleaseReservation()` & `_view2d.ReleaseReservation()` khi bật External Twin, tự động fallback `3D TWIN -> OpenGlScene3DControl (<= 128 MB) -> SkiaScene2DControl 2D`, bảo toàn 100% `56/56` PNG parity.
4. **`pressbrake-docs`:** Ghi file pin `docs/contracts/sim_studio_pin.json` (URL, nhánh, commit SHA, schema version).

## 3. Kiểm Thử TDD Bắt Buộc (Viết Trước Khi Code)
1. **Python (`backend/tests/test_pressbrake_v13_shared_platform.py`):** 16-slot v1.3.0 + `UNMAPPED`/`null` + PascalCase + Peak Penetration Memory (`Decompression` & `AngleCheckReHit`) + 3-step U-box + biến thể `3/5/7/8/12` trục + `HOLDING_INT32_CDAB` + HIL loopback + non-loopback `HTTP 403` + `.jsonl` replay + segmented DXF/STL tooling + `.msim` roundtrip + `IPanelHooker` Zero-Jump collision parity.
2. **TypeScript (`frontend/tests/pressbrakeV13Bridge.test.ts`):** 16-slot nullable `embedBridge`, `"Faulted"/"Unknown"` exhaustive check, tham số thứ 5 `envelope?` trên `viewportHelpers.ts` cho `L=1250/2500/4000 mm`.
3. **C# xUnit (`VirtualPlcMultiSlotTests.cs`, `MachineSimStudioPublisherTests.cs`, `VirtualPlcSimEndToEndTests.cs`, `ExternalSimStudioIntegrationTests.cs`):** cấu hình đa slot `VirtualPlcStateEngine`, camelCase 16-slot WS `60 FPS` non-blocking + loopback guard, E2E `VirtualPlcModbusTwin -> Publisher -> Mock WS`, fallback 3 cấp `3D TWIN -> OpenGL -> 2D` & xác minh `AllocatedGpuBytes == 0` khi mở Twin / `<= 128 MB` ở chế độ nội bộ.

## 4. Lệnh Kiểm Chứng Nghiệm Thu (`Verification Gate`)
```powershell
# 1. Phía machine_sim_studio (bảo toàn 513/513 gates của grinding_system)
powershell -NoProfile -ExecutionPolicy Bypass -File "<studio_root>\scripts\verify_gate.ps1" -Milestone All
cd "<studio_root>\frontend"; npm test; npm run build

# 2. Phía pressbrake (Phase 2 Governance + Strict Local Gate + Zero-Leak)
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/export_plcopen_xml.py --check
& $py -B scripts/gate_phase2.py --unit M4-U3
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
