# Work Order `M4-U2` — Tách Modular `KioskShellViewModel`, `MessageCenterStore`, `Pb01Preview2D3DViewModel` & `Pb09ManualSurfaceView` (`PB-DEBT-08`, `repo-hmi`)

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M4-U2",
  "milestone_id": "M4",
  "branch_name": "p2/m4-u2-hmi-modular-decomposition",
  "target_repos": ["pressbrake-docs", "repo-hmi"],
  "files_allowed": [
    "docs/plans/phase2/*",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Shell/KioskShellViewModel.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Shell/State/WorkingBendState.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Shell/State/WorkingPartState.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Shell/State/KioskShellViewModel.AuthAndSettings.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Shell/State/KioskShellViewModel.Navigation.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Shell/State/KioskShellViewModel.TelemetryAndSync.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Shell/MessageCenterStore.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Shell/Messages/MessageCenterContracts.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Shell/Messages/MessageCenterStore.Catalogue.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Shell/Messages/MessageCenterStore.Ingest.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Shell/Messages/MessageCenterStore.AdminAndReset.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Pages/Pb01Preview2D3DViewModel.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Operations/Pb09ManualSurfaceView.cs",
    "repo-hmi/src/Pressbrake.Hmi.Avalonia/Features/Operations/Pb09ManualSurfaceView.Layout.cs",
    "repo-hmi/tests/Pressbrake.Hmi.Tests/HmiModularDecompositionParityTests.cs"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Điều Kiện Tiên Quyết (`Prerequisites`) & Mục Tiêu
- **Tiên quyết:** `M4-U1` (`PB-DEBT-06`, `repo-core`) đã được kiểm toán `APPROVED` và đóng `DONE` (`pressbrake-docs` `9efe3c2b911e`, `repo-core` `d5d769136687`, `244/244` xUnit PASS); nhánh `p2/m4-u2-hmi-modular-decomposition` đã mở trên `pressbrake-docs` và `repo-hmi`.
- **Mục tiêu:** Giải quyết dứt điểm nhóm God-file & đóng gói dòng ngang trọng yếu của **`PB-DEBT-08`** trong `repo-hmi` (`KioskShellViewModel.cs` 351L / max 3409, `MessageCenterStore.cs` 305L / max 863, `Pb01Preview2D3DViewModel.cs` 52L / max 405, `Pb09ManualSurfaceView.cs` 277L / max 231) không xóa file, rút mọi file chạm/mới về `<= 240` dòng (`avg <= 115`, `max <= 180`), bảo toàn `100%` public/internal API, `NameScope`, `56/56` PNG parity (`PB09-B04` và đủ 28 baseline) và trần `128 MB` GPU (`HmiAppBuilder.MaxGpuCacheBytes`).
- **Ranh giới CẤM (`Scope OUT`):**
  - Không xóa bất kỳ file hay nhánh Git cũ nào; không sửa `repo-contracts`, `repo-hardware`, `repo-core`, `docs/approved/`, 13 file niêm phong (`scripts/lock_rules.py`) hay thư mục loại trừ `606bas/docs`.
  - Không thay đổi tọa độ pixel, màu sắc, font, kích thước hay cấu trúc visual tree của bất kỳ màn hình baseline nào; giữ `hardware_authorized = false` và `0` gói NuGet mới.

## 2. Yêu Cầu Kỹ Thuật Chính Xác
1. **`KioskShellViewModel` (`<= 240` dòng/file, `avg <= 115`, `max <= 180`):**
   - Rút gọn `Shell/KioskShellViewModel.cs` thành `partial class` sạch và tách sang 5 file trong `Shell/State/` (`WorkingBendState.cs`, `WorkingPartState.cs`, `KioskShellViewModel.AuthAndSettings.cs`, `KioskShellViewModel.Navigation.cs`, `KioskShellViewModel.TelemetryAndSync.cs`), giữ nguyên `namespace Pressbrake.Hmi.Avalonia.Shell`.
2. **`MessageCenterStore` (`<= 240` dòng/file, `avg <= 115`, `max <= 180`):**
   - Rút gọn `Shell/MessageCenterStore.cs` và tách sang 4 file trong `Shell/Messages/` (`MessageCenterContracts.cs`, `MessageCenterStore.Catalogue.cs`, `MessageCenterStore.Ingest.cs`, `MessageCenterStore.AdminAndReset.cs`), giữ nguyên `namespace Pressbrake.Hmi.Avalonia.Shell`.
3. **`Pb01Preview2D3DViewModel` & `Pb09ManualSurfaceView` (`<= 240` dòng/file, `avg <= 115`, `max <= 180`):**
   - Định dạng lại `Pages/Pb01Preview2D3DViewModel.cs` tại chỗ không thêm file vào `Pages/`.
   - Tách `Features/Operations/Pb09ManualSurfaceView.cs` sang `partial class` + `Features/Operations/Pb09ManualSurfaceView.Layout.cs`, giữ nguyên 100% tọa độ, kích thước, màu sắc, `DesignNameScope` và tên control.
4. **TDD Parity Tests:**
   - Thêm `repo-hmi/tests/Pressbrake.Hmi.Tests/HmiModularDecompositionParityTests.cs` (`<= 220` dòng) kiểm tra public API reflection parity, Shell / Preview2D3D / MessageCenter smoke, `HmiAppBuilder.MaxGpuCacheBytes == 128 MB`, `Pb09ManualSurfaceView` control names/scope và static guard kích thước file.

## 3. Lệnh Kiểm Chứng Nghiệm Thu Bắt Buộc (`Verification Gate`)
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/export_plcopen_xml.py --check
& $py -B scripts/gate_phase2.py --unit M4-U2
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
- Yêu cầu `PASS` 100% trên mọi cổng (`>= 244` xUnit PASS, `0` leaks, `29/29` baselines, `13/13` checksums), xác nhận `Pressbrake.Hmi.Avalonia --self-check` trả `PRESSBRAKE_HMI_SELF_CHECK=OK`, sau đó `carbon-auditor-2` kiểm toán độc lập đạt `APPROVED`.
