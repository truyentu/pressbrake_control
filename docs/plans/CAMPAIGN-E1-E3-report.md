# Báo cáo Tổng kết Chiến dịch Tự hành — `CAMPAIGN-E1-E3` (Nhánh 1: Offline HMI Product MVP `E1 → E2 → E3`)

- **Mã Chiến dịch:** `CAMPAIGN-E1-E3` (Phương án A — thực thi theo phê duyệt `"ok,chọn A"` tại [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) & [CAMPAIGN-E1-E3-grant.json](CAMPAIGN-E1-E3-grant.json))
- **Ngày hoàn tất:** 2026-11-24
- **Phạm vi hoàn thành:** **`19 / 19` Units (`Batch B1` + `Batch B2` + `Batch B3`) = 100% phạm vi phần mềm Nhánh 1 Offline HMI Product MVP (`--transport=fake`)**
- **Độ phủ Baselines:** **`28 / 28` UI/Service Active Baselines** (+ baseline quy hoạch `GAP18-42-BATCH-B01` = **`29 / 29`** active baselines trong [APPROVALS.md](../APPROVALS.md))
- **Trạng thái Nghiệm thu Sản phẩm (`G27-R05` & `G41-R03`):** **`PARTIAL_OFFLINE_MVP_VERIFIED`**
  - `implementation_started = true`
  - `full_manual_parity = false` *(giữ trung thực 12 tùy chọn `GAP29–40` ở `DEFERRED` và các khoảng trống tài liệu gốc OEM)*
  - `hardware_authorized = false` *(cấm tuyệt đối kết nối / điều khiển board thực `SMC606`; toàn bộ vận hành chạy qua `--transport=fake`)*
  - `deferred_options_enabled = false`
- **Cam kết Toàn vẹn Bất biến:**
  - **`0` file bị xóa** trên toàn workspace (`delete_files = false`).
  - **`5.675 / 5.675` file trong `docs/approved/` nguyên vẹn từng byte** (`verify_approvals.py`: `PASS 29/29 active baselines, 0 errors`).
  - **`13 / 13` file quản trị niêm phong SHA-256 nguyên vẹn** (`scripts/lock_rules.py --verify`: `13/13 PASS`).
  - **Nhánh `main` của cả 5 kho Git độc lập được giữ nguyên 100% tại mốc nền `E0`** (`0` `git push`, `0` `git merge` vào `main`).

---

## 1. Trạng thái 5 Kho Git Độc lập & Chuỗi Nhánh Cô lập

| Kho Git | Mốc `main` (`E0` nguyên trạng) | Nhánh cuối của Chiến dịch | `HEAD` Commit SHA | Kiểm thử Tự động (`Release -warnaserror`) | Ghi chú Quản trị |
|---|---|---|---|---|---|
| `pressbrake-docs` | `5884f789dd2c062a757aa0df195b28453cbb9df5` | `e1-e3/campaign-progress` | *(commit đóng `B3-U6`)* | `29/29` approvals PASS · `13/13` checksums PASS | Hồ sơ kế hoạch, checkpoints `B1-U0..B3-U6`, mẫu `systemd`, sổ `110` ca acceptance & báo cáo này |
| `repo-contracts` | `2f6a6a1c5ab4f50f24a75b538c2e53be35fbffb0` | `e1/u0-contracts-v1.1` | `12857c93a64e7c49e049b2cbe16cfcb583f31b0e` | **`23 / 23` PASS** | Mở rộng tương thích ngược `Pressbrake.Contracts v1.1.0` + `.local-nuget/Pressbrake.Contracts.1.1.0.nupkg` |
| `repo-hardware` | `2af51385ead8f5603f7e65901b5271d48fe70754` | `e1/u1-fake-transport` | `02ccfa6bf2ead56cf7ae52316bb8b1fa95dab3c8` | **`10 / 10` PASS** | `Pressbrake.Transport.Fake` giả lập tất định `SMC606` (`0` socket/serial/DLL, `PB-DEBT-05` `<clear />`) |
| `repo-core` | `d01c56e0c08982ae2ac2c47c2971bf7f6bbd9ed9` | `e3/u6-ipc-lease-renewal` | `b233be9502b38a8648a5ec734fab9e968f065225` | **`67 / 67` PASS** (`6` test assemblies) | Chứa các module `R3` gắn cờ **`COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW`**; `0` source/path/PDB leaks |
| `repo-hmi` | `9f661a9a755b59d36e47a2159c93d37b6897c9c0` | `e3/u6-bundles-acceptance-soak` | `b746fa88779aa04b3e331b670c224375fedf3075` | **`55 / 55` PASS** (cả standalone `%TEMP%` & E2E Core) | Đủ `28/28` UI/Service baselines `LEVEL-0` (`1280×800` VI/EN, `SKBitmap` pixel-zone verified + Live Desktop QA), `Skia 2D`/`OpenGL 3D`, `110`-case suite & `60m` soak |

- **Tổng số ca kiểm thử tự động toàn workspace trong `scripts/gate_local.ps1 --strict`:** **`155 / 155 PASS`** (`23` Contracts + `10` Hardware + `67` Core + `55` HMI, `0` warnings, `0` errors).

---

## 2. Bảng Tổng hợp Toàn bộ `19 / 19` Units (`E1 → E2 → E3`)

| Chặng | Unit | Repo & Nhánh | Tier | Commits chính | Kết quả chính & Checkpoint |
|---|---|---|---|---|---|
| **E1 (`B1`)** | `B1-U0` | `repo-contracts` (`e1/u0-contracts-v1.1`) | `R2` | `12857c93` | Additive DTOs & IPC framing `v1.1.0` bảo toàn 100% chữ ký `v1.0.0` ([B1-U0-checkpoint.md](B1-U0-checkpoint.md)) |
| **E1 (`B1`)** | `B1-U1` | `repo-hardware` (`e1/u1-fake-transport`) | `R2` | `02ccfa6b` | `SMC606` deterministic `FakeTransport` 5 pha, 6 encoder, bàn đạp 3 vị trí ([B1-U1-checkpoint.md](B1-U1-checkpoint.md)) |
| **E1 (`B1`)** | `B1-U2` | `repo-core` (`e1/u2-domain`) | `R2` | `57539016` | Aggregates bất biến, `RequestKey`/`Receipt`, vô hiệu hóa phụ thuộc `G18-R03` ([B1-U2-checkpoint.md](B1-U2-checkpoint.md)) |
| **E1 (`B1`)** | `B1-U3` | `repo-core` (`e1/u3-calculation`) | **`R3`** | `23f66ca`, `437dcda` | `DEMO_CALIBRATION` đơn điệu `d ↔ α`, `5/5` golden cases, datum `Y_i`, bù góc `observationID`, `Step/Expand`, lực `ESTIMATED_ADVISORY` + 4 nhóm safety ([B1-U3-checkpoint.md](B1-U3-checkpoint.md)) |
| **E1 (`B1`)** | `B1-U4` | `repo-core` (`e1/u4-geometry`) | `R2` | `c2b87838` | Mặt cắt 2D, lưới đùn 3D, kiểm va chạm đa giác 2D `SIM_2D_COLLISION_ADVISORY` ([B1-U4-checkpoint.md](B1-U4-checkpoint.md)) |
| **E1 (`B1`)** | `B1-U5` | `repo-core` (`e1/u5-sqlite-flywheel`) | `R2` | `d2d49a1`, `276189b` | SQLite `WAL/FULL` `BEGIN IMMEDIATE` CAS, audit ledger bất biến, `bend_observations` Flywheel `PB_FLYWHEEL/1` ([B1-U5-checkpoint.md](B1-U5-checkpoint.md)) |
| **E1 (`B1`)** | `B1-U6` | `repo-core` (`e1/u6-core-ipc`) | **`R3`** | `4c6a93a`, `6f36da9`, `7432751`, `a7dbff0` | `CoreApplicationService` + daemon `Pressbrake.Core` Local IPC (`NamedPipe`/`UDS`, `0` TCP), Single Lease `1s/3s`, `0`-leak publish ([B1-U6-checkpoint.md](B1-U6-checkpoint.md)) |
| **E2 (`B2`)** | `B2-U1` | `repo-hmi` (`e2/u1-shell-ipc`) | `R2` | `00c8212`, `123faf7` | `LocalIpcClient`, `Pressbrake.IpcMockServer`, Kiosk Shell `1280×800` VI/EN, Keypad `C37` `NI01–NI10`, đóng `PB-DEBT-05` ([B2-U1-checkpoint.md](B2-U1-checkpoint.md)) |
| **E2 (`B2`)** | `B2-U2` | `repo-hmi` (`e2/u2-ops-programs-bends`) | `R2` | `580fbec`, `9256a71` | 5 màn hình `PB01`, `PB02-PART-MENU`, `PB02`, `PB03`, `PB04` ([B2-U2-checkpoint.md](B2-U2-checkpoint.md)) |
| **E2 (`B2`)** | `B2-U3` | `repo-hmi` (`e2/u3-ops-tooling-materials-corr`) | `R2` | `9152c7d`, `9a3650c`, `6759848` | 5 màn hình `PB05`, `PB06`, `PB07`, `PB07-CUSTOM`, `PB08` ([B2-U3-checkpoint.md](B2-U3-checkpoint.md)) |
| **E2 (`B2`)** | `B2-U4` | `repo-hmi` (`e2/u4-ops-manual-status-messages`) | `R2` | `dab1273`, `8b2bcba` | 3 màn hình `PB09` (`P13` group jog), `PB10`, `PB12` — đủ `13/13` màn vận hành ([B2-U4-checkpoint.md](B2-U4-checkpoint.md)) |
| **E2 (`B2`)** | `B2-U5` | `repo-hmi` (`e2/u5-render-2d3d`) | `R2` | `a86f08f` | `Skia 2D` + `OpenGL 3D` (`Silk.NET.OpenGL`) on-demand, trần `128 MB` GPU + fallback `2D-only`, overlay `Delta D2` ([B2-U5-checkpoint.md](B2-U5-checkpoint.md)) |
| **E2 (`B2`)** | `B2-U6` | `repo-hmi` (`e2/u6-e2e`) | `R2` | `13939ea` | Tích hợp E2E liên tiến trình qua `PRESSBRAKE_CORE_BINARY` + bằng chứng build/test độc lập trong `%TEMP%` ([B2-U6-checkpoint.md](B2-U6-checkpoint.md)) |
| **E3 (`B3`)** | `B3-U1` | `repo-core` (`e3/u1-transfer-dxf`) | `R2` | `5e8f24f`, `aa01278` | `FileTransferService` 3 vùng cô lập (`realpath`, timeout, `10 MB` cap), `ConfigBackupRestoreService` (`C41`), `DxfProfileImporter` thuần C# ([B3-U1-checkpoint.md](B3-U1-checkpoint.md)) |
| **E3 (`B3`)** | `B3-U2` | `repo-core` (`e3/u2-auth-profile-quit`) | **`R3`** | `cfc91f8`, `214b36f` | `AuthService` (`PBKDF2-SHA256` `100k`, First-Boot PIN, `10m` auto-lock), đổi `MachineProfile` khi `STOPPED`, `EventCursorService`, `PARAMETERS-QUIT` (`C45`) + 4 nhóm safety ([B3-U2-checkpoint.md](B3-U2-checkpoint.md)) |
| **E3 (`B3`)** | `B3-U3` | `repo-hmi` (`e3/u3-sys-nav-preferences`) | `R2` | `4221be0`, `e06c258` | 9 màn hình `NAV-MENU`, `PB11`, `PB11-P1..P6`, `PB11-CLOCK` + màn lau cảm ứng `NI10` `10s` monotonic ([B3-U3-checkpoint.md](B3-U3-checkpoint.md)) |
| **E3 (`B3`)** | `B3-U4` | `repo-hmi` (`e3/u4-svc-transfer-backup-info`) | `R2` | `88a7bb0`, `464e488` | 3 màn hình `TRANSFER` (`C40`), `BACKUP-RESTORE` (`C41`), `INFORMATION` (`C42`) ([B3-U4-checkpoint.md](B3-U4-checkpoint.md)) |
| **E3 (`B3`)** | `B3-U5` | `repo-hmi` (`e3/u5-svc-stats-logs-params-visual`) | `R2` | `3f5f01b`, `6bc0085` | 3 màn hình `STATISTICS` (`C43`), `SERVICE-LOGS` (`C44`), `PARAMETERS-QUIT` (`C45`), `ThemeVariant.Dark` + `56/56` ảnh `1280×800` đối chiếu đủ `28/28` baselines ([B3-U5-checkpoint.md](B3-U5-checkpoint.md)) |
| **E3 (`B3`)** | `B3-U6` | `pressbrake-docs` + `repo-hmi`/`repo-core` | `R2` *(+ vá `R3`)* | `376cb44`, `b233be95` (`R3`), `8f03ebb4` | Gói self-contained `win-x64` & `linux-x64` + mẫu `systemd`, đối soát `110` ca (`79 CLOSED_OFFLINE / 31 NOT_RUN`), Endurance Soak `60.5 phút` (`0` lỗi) ([B3-U6-checkpoint.md](B3-U6-checkpoint.md)) |

---

## 3. Danh mục Các Đơn vị `R3` Đã Được Chủ Dự Án Duyệt An toàn (`HUMAN_SAFETY_REVIEW_APPROVED` — 2026-11-24)

Theo quy tắc quản trị an toàn công nghiệp của dự án, cả 4 đơn vị `R3` dưới đây đã vượt qua đủ **4 nhóm kiểm thử an toàn tự động (`Unit` / `Property` / `Fuzz` / `TimingResource`)** kèm review độc lập `0 BLOCKER / 0 MAJOR`, và đã được chủ dự án chính thức phê duyệt (`"Duyệt R3, đóng UI đang chạy và merge E1–E3 vào main kèm tag v0.1.0-offline-mvp"`) để hợp nhất vào nhánh `main` (`v0.1.0-offline-mvp`):

1. **`B1-U3` (`Pressbrake.Calculation` — `repo-core` nhánh `e1/u3-calculation`, commits `23f66ca` & `437dcda`):**
   - Bộ kiểm thử an toàn: [CalculationSafetyR3Tests.cs](../../repo-core/tests/Pressbrake.Calculation.Tests/CalculationSafetyR3Tests.cs) (`11/11` PASS — đơn điệu nghiêm ngặt không ngoại suy, tách datum `Y1`/`Y2`, chặn nghiêng 1 bên, bù góc gắn `observationID`, gắn nhãn `[ESTIMATED_ADVISORY]` và `Crowning = null`).
2. **`B1-U6` (`Pressbrake.Application` & `Pressbrake.Core` IPC — `repo-core` nhánh `e1/u6-core-ipc`, commits `4c6a93a`, `6f36da9`, `7432751`, `a7dbff0`):**
   - Bộ kiểm thử an toàn: [CoreIpcSafetyR3Tests.cs](../../repo-core/tests/Pressbrake.Core.Tests/CoreIpcSafetyR3Tests.cs) (`2.500` khung fuzz nhị phân hỏng/quá khổ, tranh chấp đồng thời 8 worker giữ nguyên đơn điệu revision SQLite, chặn tuyệt đối `--transport=live`, chặn jog độc lập `Y1`/`Y2` theo `P13`).
3. **`B3-U2` (`AuthService`, `MachineProfile`, `EventCursorService`, `PARAMETERS-QUIT` — `repo-core` nhánh `e3/u2-auth-profile-quit`, commits `cfc91f8` & `214b36f`):**
   - Bộ kiểm thử an toàn: [AuthProfileQuitSafetyR3Tests.cs](../../repo-core/tests/Pressbrake.Core.Tests/AuthProfileQuitSafetyR3Tests.cs) (`PBKDF2-SHA256` `100.000` vòng so sánh thời gian hằng, chống tràn đồng hồ monotonic, khóa cứng `REAL_PARAMETERS_NO_SCHEMA_LOCKED`, chuyển đổi `Y ↔ Y1–Y2` chỉ khi `STOPPED` tươi, và đóng phiên 2 pha `CLOSED_SIM`).
4. **`B3-U6b` (Gia hạn `InFlight` Lease tuần tự & Cô lập Zone I/O — `repo-core` nhánh `e3/u6-ipc-lease-renewal`, commit `b233be9502b38a8648a5ec734fab9e968f065225`):**
   - Cặp `BeginValidatedCommand` / `EndValidatedCommand` (`InFlightCount`) bảo vệ lease trong khi thực thi lệnh hợp lệ đã xác thực `SessionBinding` mà không bao giờ hồi sinh lease đã hết hạn sau `3.000 ms` im lặng hoặc đã nhả qua `QuitConfirm`.

---

## 4. Gói Xuất bản Self-Contained (`win-x64` & `linux-x64`), Kiểm toán `0` Rò rỉ & Bằng chứng Outsource `%TEMP%`

### 4.1. Kiểm toán Gói Xuất bản (`artifacts/bundles/{win-x64,linux-x64}/{core,hmi}`)
- **Tổng tệp đóng gói:** **`853` tệp** (`win-x64/core`, `win-x64/hmi`, `linux-x64/core`, `linux-x64/hmi`), chi tiết mã băm tại [bundles-manifest.json](../../debug_output/bundles-manifest.json).
- **Kiểm toán `Zero-Leak`:** Quét toàn bộ `853` tệp và nội dung nhị phân của **`30` tệp `Pressbrake.*`**:
  - Số file `.pdb` / `.snupkg`: **`0`**
  - Số rò rỉ đường dẫn máy phát triển / tên người dùng / tên kho mã nguồn (`C:\Users`, `Kamira`, `repo-core`, `repo-hmi`, ...): **`0`**
- **Kiểm tra chạy độc lập không cần .NET Runtime cài sẵn (`DOTNET_ROOT=""`):**
  - `artifacts/bundles/win-x64/hmi/Pressbrake.Hmi.Avalonia.exe --self-check` → **`PRESSBRAKE_HMI_SELF_CHECK=OK (exit=0)`**.
- **Mẫu cấu hình triển khai Ubuntu 24.04 LTS `systemd`:** [docs/deploy/systemd/README.md](../deploy/systemd/README.md) (`pressbrake-core.service`, `pressbrake-hmi.service`, `mnt-pressbrake-smb.mount`, `var-lib-pressbrake-zones-smb/x2dlan2.mount`, `mnt-pressbrake-smb.automount`, `99-pressbrake-usb.rules`).

| Thành phần Chính | Đường dẫn Gói | Kích thước | Mã băm `SHA-256` |
|---|---|---:|---|
| Daemon Lõi (`Windows x64`) | `win-x64/core/Pressbrake.Core.exe` | `162.304 B` | `0baa9bbc48a5efa02026b258e8757e7867e5f002cc68c9d258be102cd77e9e8c` |
| Thư viện Ứng dụng Lõi (`win/linux`) | `*/core/Pressbrake.Application.dll` | `361.984 B` | `f7dbe0b6d609e97cdb1b5d020ace4f921f1aebf15e71574604c30ecb5e876b42` |
| Thư viện Tính toán (`win/linux`) | `*/core/Pressbrake.Calculation.dll` | `71.168 B` | `0cbb02ecbc11cf2b1aea68387d955fd9ed426ca052feb5ff44d81a90528701b7` |
| Kiosk HMI (`Windows x64`) | `win-x64/hmi/Pressbrake.Hmi.Avalonia.exe` | `162.816 B` | `57cf14b98e74d286379623009b4024d94947e8574b5156bf1570d9a91237aef2` |
| Daemon Lõi (`Ubuntu Linux x64`) | `linux-x64/core/Pressbrake.Core` | `78.192 B` | `6a4e6204bb1b9b01bfb4f4ed4a83186e04825e3e3fc7539305df1af245542ab1` |
| Kiosk HMI (`Ubuntu Linux x64`) | `linux-x64/hmi/Pressbrake.Hmi.Avalonia` | `78.192 B` | `e3a4cc9693a9c4acb1571c838978b92e3527f57bead4459247ed0f0dd8b53cf0` |
| Thư viện HMI (`win/linux`) | `*/hmi/Pressbrake.Hmi.Avalonia.dll` | `1.388.544 B` | `b7c54b49e5754ad710e58cf0fe09586c03a4bb5703e088f8a7a11a6eba311dc2` |

### 4.2. Bằng chứng Cô lập Sở hữu Trí tuệ (`ADR-001` Outsource Proof trong `%TEMP%`)
- Nhân bản riêng `repo-hmi` cùng thư mục gói hợp đồng `.local-nuget/` sang thư mục tạm hoàn toàn tách rời `%TEMP%\pressbrake-hmi-b3u6-final-standalone-ad3d0fb2\repo-hmi` (**không có `repo-core`, không có `repo-hardware`, không có biến `PRESSBRAKE_CORE_BINARY`**):
  - `dotnet test Pressbrake.Hmi.slnx -c Release -warnaserror`: **`PASS` (`0` warnings, `0` errors)** — chứng minh đối tác gia công giao diện có thể phát triển và kiểm thử 100% màn hình HMI mà không cần tiếp cận bất kỳ dòng mã thuật toán chấn hay điều khiển phần cứng nào.

---

## 5. Đối chiếu Trực quan `28 / 28` UI/Service Baselines (`C46` — `LEVEL-0` Inspire Strangler Remediation)

Chi tiết đầy đủ và mã băm SHA-256 của từng ảnh được lưu tại [B3-U5-visual-audit.md](B3-U5-visual-audit.md), [DISCREPANCY_LEDGER.md](DISCREPANCY_LEDGER.md) và [INSPIRE_LOOP_STATE.json](INSPIRE_LOOP_STATE.json):
- Trình kiểm thử [VisualBaselineAuditTests.cs](../../repo-hmi/tests/Pressbrake.Hmi.Tests/VisualBaselineAuditTests.cs) + [VisualParityAssertions.cs](../../repo-hmi/tests/Pressbrake.Hmi.Tests/VisualParityAssertions.cs) + [VisualWave2ParityAssertions.cs](../../repo-hmi/tests/Pressbrake.Hmi.Tests/VisualWave2ParityAssertions.cs) kết xuất thực tế bằng `Avalonia.Headless` + `Skia` (`ThemeVariant.Light` phẳng công nghiệp, 4 họ giao diện `#EEEEEE`, `#F0F3F2`, `#A9C5DF`, `#D9E4E8` + 19 icon SVG) ở độ phân giải cứng **`1280 × 800`** cho toàn bộ **`28` UI/Service baselines × `2` ngôn ngữ (`VI`, `EN`) = `56 / 56` ảnh PNG đạt `MIGRATED_PARITY_VERIFIED` (`LEVEL-0`)**, kèm kiểm chứng trực tiếp trên cửa sổ thật qua **Windows Desktop Use (`dxcam` `1280×800`)**.
- Ghi nhận minh bạch 2 nhóm khác biệt có chủ đích đã được phê duyệt trong thiết kế:
  - **`Delta D2` (`PB01-B03` `C37`):** Nút và lớp phủ xem trước `Skia 2D` / `OpenGL 3D` theo yêu cầu (`128 MB` trần GPU, tự động hạ về `2D-only` khi không có OpenGL context, bảo toàn `ReturnTicket` về đúng ngữ cảnh gọi).
  - **`Delta D4` (`GAP18-42-BATCH-B01` `C46`):** Gắn nhãn tường minh `SIM_ONLY`, `DEMO_CALIBRATION`, lực chấn `[ESTIMATED_ADVISORY]` (`Crowning = null`), cảnh báo va chạm `SIM_2D_COLLISION_ADVISORY`, `STATISTICS` hiển thị `Pump = N/A` cho servo điện, `SERVICE-LOGS` chỉ xuất RAM `DEMO_SERVICE_LOGS/1` đã che dữ liệu nhạy cảm, và `PARAMETERS-QUIT` khóa `[NO_SCHEMA]` cho tham số máy thật.

---

## 6. Báo cáo Đối soát Trung thực Bộ `110` Ca Nghiệm thu Sản phẩm (`G27-R05` & `G41-R03`)

Sổ đối soát máy đọc được kèm chữ ký SHA-256 cho từng ca nghiệm thu được xuất tại [CAMPAIGN-E1-E3-acceptance-ledger.json](CAMPAIGN-E1-E3-acceptance-ledger.json) (`commitSha = contracts:12857c93+hw:02ccfa6b+core:b233be95+hmi:8f03ebb4`, `executionBackend = EXTERNAL_CORE_DAEMON_FAKE_TRANSPORT`, `ledgerSha256Hex = 55611f4c8047262b15a1a2070228708931add1e57efaace82ee0af53c3c4d739`):

| Phân nhóm Trạng thái | Số lượng Ca | Tỷ trọng / `110` | Chi tiết Mã Ca & Rào cản Thực tế (`BlockedBy`) |
|---|---:|---:|---|
| **`CLOSED_OFFLINE`** *(Đã kiểm chứng tự động E2E trên phần mềm offline)* | **`79`** | `71.8%` | **`59 / 60` ca gốc `AT`** (`AT01–AT28`, `AT30–AT60`) + **`20 / 50` ca mở rộng `DX`** (`DX18A/B`, `DX19A/B`, `DX20A/B`, `DX21A/B`, `DX22A/B`, `DX25A/B`, `DX26A/B`, `DX27A/B`, `DX28A/B`, `DX41A/B`) chạy thật qua NamedPipe giữa Kiosk HMI và `Pressbrake.Core.exe --transport=fake` trên cả hai cấu hình `Y` & `Y1–Y2`, song ngữ `VI` & `EN` |
| **`NOT_RUN` — `OPEN_PHYSICAL_CALIBRATION`** | **`3`** | `2.7%` | `AT29`, `DX23A`, `DX23B` — `5/5` golden cases toán học `DEMO_CALIBRATION` đã PASS offline, nhưng giữ `NOT_RUN` chờ bộ mẫu đo chấn vật lý (`holdout`) và ký duyệt dung sai góc/độ sâu trên máy thực thuộc Nhánh 2 (`E5 / PB-GAP-23` · `PB-DEBT-01`) |
| **`NOT_RUN` — `OPEN_TARGET_PANEL_SPIKE`** | **`2`** | `1.8%` | `DX24A`, `DX24B` — giữ `NOT_RUN` chờ kiểm định cảm ứng thực tế, rút nguồn đột ngột flash và chạy bền bỉ `48–72 giờ` trên panel công nghiệp mục tiêu Ubuntu 24.04 LTS (`PB-GAP-24` · `PB-DEBT-03`) |
| **`NOT_RUN` — `DEFERRED`** | **`24`** | `21.8%` | `DX29A`..`DX40B` (`12` nhóm tính năng mở rộng `GAP29–40` × `2` ca: `Profile2D`, `3D Auto-Sequence`, `Part Group`, `Batch Queue`, `Multi-Station`, `MPG/Teach`, `Dual-X Slanted`, `Bending Aids`, `Scope/Trace`, `STEP/IGES 3D`, `Indep Y1/Y2 Jog`, `Hemming/Bottoming`) — đã kiểm chứng khóa an toàn tại `DX41B`, giữ nguyên mẫu số `110` ca không cắt gọt |
| **`NOT_RUN` — `SEPARATE_HARDWARE_PHASE`** | **`2`** | `1.8%` | `DX42A`, `DX42B` — nghiệm thu trên máy thật `H0–H5` với board `SMC606` (`PB-GAP-42` · `PB-DEBT-02`, `hardware_authorized = false`) |
| **TỔNG CỘNG ĐỐI SOÁT** | **`110`** | **`100.0%`** | **`79 CLOSED_OFFLINE` + `31 NOT_RUN` (`overallProductStatus = PARTIAL_OFFLINE_MVP_VERIFIED`)** |

---

## 7. Kết quả Kiểm thử Sức bền Thực tế `60.5 Phút` (`Endurance Memory/GC Soak Test`)

Bài kiểm thử [EnduranceSoakTests.cs](../../repo-hmi/tests/Pressbrake.Hmi.Tests/EnduranceSoakTests.cs) đã chạy liên tục suốt **`3.631,00 giây` (`60,52 phút` đồng hồ thực, `2026-11-24T07:36:52Z → 08:37:30Z`)** giữa tiến trình `Pressbrake.Hmi.Avalonia` (`1280×800`) và tiến trình rời `artifacts/bundles/win-x64/core/Pressbrake.Core.exe --transport=fake`, liên tục xoay vòng qua đủ `28` màn hình, đảo ngôn ngữ `VI ↔ EN`, chuyển đổi cấu hình `SingleY ↔ DualY1Y2`, dựng hình `Skia 2D` + lưới tam giác `3D`, chạy chu kỳ chấn 5 pha `FakeTransport`, ghi bù góc vào bảng SQLite `bend_observations` (`SIM_DEMO`) và xoay vòng nhật ký dịch vụ. Toàn bộ 62 dòng mẫu theo từng phút được lưu tại [soak-60m-metrics.jsonl](../../debug_output/soak-60m-metrics.jsonl):

| Mốc Thời gian | Giây thực (`elapsedSec`) | Vòng lặp (`iterations`) | Khung hình `1280×800` (`screenRenders`) | Chu kỳ Chấn / Ghi Flywheel | `Core WorkingSet` (`MB`) | `HMI WorkingSet` (`MB`) | `HMI GC Heap` (`MB`) | `GPU Cache` (`Bytes`) | OS Handles (`Core / HMI`) | Lỗi (`errors`) |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| **Phút 0** *(Khởi tạo)* | `1.03 s` | `0` | `0` | `0 / 0` | `54.531` | `111.793` | `5.260` | `0` | `270 / 410` | **`0`** |
| **Phút 10** *(Mốc Warmup)* | `600.38 s` | `411` | `11.508` | `411 / 411` | `84.648` | `139.707` | `9.112` | `256.000` | `274 / 422` | **`0`** |
| **Phút 20** | `1.200.70 s` | `833` | `23.324` | `833 / 833` | `88.750` | `140.848` | `7.295` | `256.000` | `268 / 425` | **`0`** |
| **Phút 30** | `1.800.80 s` | `1.257` | `35.196` | `1.257 / 1.257` | `92.836` | `139.879` | `9.118` | `256.000` | `274 / 426` | **`0`** |
| **Phút 40** | `2.400.67 s` | `1.674` | `46.872` | `1.674 / 1.674` | `89.434` | `142.121` | `9.207` | `256.000` | `274 / 423` | **`0`** |
| **Phút 50** | `3.000.53 s` | `2.087` | `58.436` | `2.087 / 2.087` | `98.082` | `140.148` | `7.235` | `256.000` | `274 / 426` | **`0`** |
| **Phút 60** *(Trước ép GC)* | `3.600.01 s` | `2.497` | `69.916` | `2.497 / 2.497` | `88.449` | `141.789` | `7.227` | `256.000` | `271 / 426` | **`0`** |
| **Kết thúc (`60.5m` sau `GC.Collect`)** | **`3.631.00 s`** | **`2.518`** | **`70.504`** | **`2.518 / 2.518`** | **`89.160`** | **`135.777`** | **`6.288`** | **`256.000`** | **`271 / 423`** | **`0`** |

- **Đánh giá Độ ổn định Bộ nhớ & Tài nguyên:**
  - Tăng trưởng `HMI GC Heap` sau giai đoạn làm nóng (`Phút 10 → Kết thúc`): **`-2,824 MB`** (`9,112 MB → 6,288 MB`, thấp hơn rất xa ngưỡng chặn `< 64 MB`).
  - Tăng trưởng ` HMI Working Set` (`Phút 10 → Kết thúc`): **`-3,930 MB`** (`139,707 MB → 135,777 MB`).
  - Tăng trưởng `Core Working Set` (`Phút 10 → Kết thúc` sau hơn `25.000` giao dịch SQLite WAL): **`+4,512 MB`** (`84,648 MB → 89,160 MB`, thấp hơn rất xa ngưỡng chặn `< 128 MB`).
  - Bộ đệm `GPU Cache`: giữ phẳng tuyệt đối ở **`256.000 bytes` (`0,244 MB <= 128 MB`)** và OS Handles hoàn toàn không rò rỉ (`Core: 274 → 271`, `HMI: 422 → 423`).
- ** Tuyên bố Trung thực về Giới hạn Môi trường (`PB-DEBT-03`):**
  - Bài kiểm thử bền bỉ `60,5 phút` trên đây xác minh không rò rỉ bộ nhớ quản lý `.NET 10`, bộ đệm dựng hình `Skia/3D`, handle IPC và kết nối SQLite trên máy phát triển Windows (`win-x64`).
  - Mục nợ kỹ thuật **`PB-DEBT-03` vẫn giữ trạng thái `OPEN`**: trước khi xuất xưởng sản phẩm thương mại, bắt buộc triển khai gói `artifacts/bundles/linux-x64/` kèm `docs/deploy/systemd/` lên phần cứng IPC mục tiêu chạy **Ubuntu 24.04 LTS `x86_64`** để thực hiện bài kiểm thử sức bền **`48–72 giờ` liên tục** cùng kiểm thử gắn/rút USB, mất mạng SMB3 `LAN2` và sụt nguồn thực tế.

---

## 8. Khuyến nghị Các Bước Tiếp theo cho Chủ Dự án

1. **Rà soát An toàn Con người (`Human Safety Review`) cho các commit `R3` trên `repo-core`** (`B1-U3`, `B1-U6`, `B3-U2`, `B3-U6b`) trước khi quyết định merge chuỗi nhánh `e1/* → e2/* → e3/*` và `e1-e3/campaign-progress` vào nhánh `main` của 5 repo.
2. **Triển khai Thử nghiệm trên Panel Ubuntu 24.04 LTS (`PB-DEBT-03`):** Chép `artifacts/bundles/linux-x64/{core,hmi}` và cấu hình [docs/deploy/systemd/](../deploy/systemd/README.md) lên IPC công nghiệp mục tiêu (như Beckhoff CP2713 / panel tương đương) để chạy bài soak `48–72 giờ` và đóng `DX24A/B`.
3. **Chuẩn bị Nhánh 2 (`E5 / PB-GAP-23` — `PB-DEBT-01`) & Nhánh 3 (`E6 / PB-GAP-42` — `PB-DEBT-02`):** Thu thập dữ liệu chấn thực nghiệm tại xưởng để nạp bảng `PHYSICAL_VERIFIED` (mở khóa `AT29`, `DX23A/B`), và cấp quyền phần cứng riêng biệt trước khi thực hiện bench test không tải `H0–H5` với board `SMC606`.
