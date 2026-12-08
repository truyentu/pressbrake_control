# Physical Module Layout & 5-Repo Architecture (`pressbrake`)

- **Trạng thái:** `CURRENT_STRUCTURE_MAP` (bản đồ ranh giới 5 repo & 14 module logic; nguồn máy đọc được tại [modules.json](modules.json))
- **Ngày cập nhật:** 2026-11-22
- **Đặc tả nguồn:** [2026-11-22-offline-hmi-mvp-design.md](../superpowers/specs/2026-11-22-offline-hmi-mvp-design.md) (`v2.1`)
- **Luồng xuyên biên giới:** [boundary-walkthroughs.md](boundary-walkthroughs.md)

---

## 1. Cây Thư mục Vật lý của 5 Repo Git Độc lập

Toàn bộ 5 repo đặt trong workspace `C:\Users\Kamira Industries\Documents\pressbrake\`. Repo gốc **`pressbrake-docs`** giữ **bất biến 100%** đường dẫn `docs/approved/` (`5.675` file) và các file `OPEN-*.html` hiện hữu; `.gitignore` tại root loại trừ 4 thư mục `repo-*` để mỗi repo con là một kho Git hoàn toàn độc lập với Git ACL, CI và release riêng:

```text
C:\Users\Kamira Industries\Documents\pressbrake\   [Repo #5: pressbrake-docs — Owner Governance]
├── AGENTS.md · OPEN-*.html                        [hiện hữu, bảo toàn]
├── DEBT.md · CURRENT_STATE.md                     [tạo ở B0-U2]
├── .audit/protected_checksums.sha256              [tạo ở B0-U2 — SHA-256 governance seal]
├── scripts/
│   ├── lock_rules.py                              [tạo ở B0-U2]
│   ├── gate_local.ps1                             [tạo ở B0-U2 — Windows strict gate]
│   └── gate_local.sh                              [tạo ở B0-U2 — Ubuntu strict gate]
├── docs/
│   ├── approved/                                  [BẤT BIẾN 100% — 5.675 file, C46]
│   ├── drafts/ · references/ · tools/             [hiện hữu]
│   ├── decisions/ADR-001..005.md                  [tạo ở B0-U2]
│   ├── roadmap/                                   [ROADMAP.md, execution-roadmap.md, milestones.json]
│   ├── structure/                                 [module-layout.md, modules.json, boundary-walkthroughs.md]
│   ├── superpowers/specs/                         [2026-11-22-offline-hmi-mvp-design.md]
│   └── plans/                                     [Master plan, BATCH-*-grant, unit plans & checkpoints]
│
├── repo-contracts/                                [Repo #1: pressbrake-contracts — Shared Read-Only, 0 thuật toán]
│   ├── Pressbrake.Contracts.slnx · Directory.Build.props · global.json
│   ├── src/Pressbrake.Contracts/
│   │   ├── Protocol/                              [IpcProtocolV1, Handshake, Lease, Heartbeat, ErrorCodes]
│   │   ├── Dto/                                   [Part, Bend, Tool, Material, MachineProfile, ForceAdvisory, RenderScene, Flywheel]
│   │   └── Transport/                             [ITransport, CommandEnvelope, TransportReceipt, TelemetryFrame]
│   └── tests/Pressbrake.Contracts.Tests/          [JSON round-trip + fail-closed negative version tests]
│
├── repo-core/                                     [Repo #2: pressbrake-core — OWNER-ONLY IP (cấm outsource đọc)]
│   ├── Pressbrake.Core.slnx · Directory.Build.props · global.json
│   ├── src/
│   │   ├── Pressbrake.Domain/                     [M-DOM: entities, immutable snapshots, revision/invalidation]
│   │   ├── Pressbrake.Calculation/                [M-CALC: depth↔angle, datum Y_i, Correction, Step/Expand, Force Advisory]
│   │   ├── Pressbrake.Simulation.Geometry/        [M-GEO: pure C# 2D cross-section, 3D extrusion, 2D collision -> RenderSceneDto]
│   │   ├── Pressbrake.Storage.Sqlite/             [M-STOR: BEGIN IMMEDIATE CAS, audit, users PIN hash, bend_observations Flywheel]
│   │   ├── Pressbrake.Application/                [M-APP & M-FILE: Router, OwnerRegistry, Auth, Events, FileTransfer, pure C# DXF]
│   │   └── Pressbrake.Core/                       [M-CORE: systemd/console daemon + Local IPC Server + FakeTransport host]
│   └── tests/                                     [Domain, Calculation, Simulation, Storage, Application, CoreIpc & ZeroLeak Tests]
│
├── repo-hmi/                                      [Repo #3: pressbrake-hmi — Outsource-Safe UI (chỉ phụ thuộc Contracts)]
│   ├── Pressbrake.Hmi.slnx · Directory.Build.props · global.json
│   ├── src/Pressbrake.Hmi.Avalonia/
│   │   ├── Shell/ · Ipc/ · Keypad/ · Resources/   [M-HMI-SHELL: 1280×800 Kiosk, VI/EN, Local IPC client, NAV-MENU, PB11*]
│   │   ├── Views/Operational/                     [M-HMI-OPS: 13 M1 baselines PB01..PB10, PB12]
│   │   ├── Views/Service/                         [M-HMI-SVC: 6 M2 baselines TRANSFER..PARAMETERS-QUIT]
│   │   └── Simulation/                            [M-HMI-SVC: Skia 2D & OpenGL 3D on-demand renderer cho RenderSceneDto]
│   ├── tools/Pressbrake.IpcMockServer/            [Mock Server cho đội UI build/test 100% không cần repo-core]
│   └── tests/Pressbrake.Hmi.Tests/                [Avalonia headless, visual diff, disconnect/UNKNOWN UX tests]
│
└── repo-hardware/                                 [Repo #4: pressbrake-hardware — Outsource-Safe HW (chỉ phụ thuộc Contracts)]
    ├── Pressbrake.Hardware.slnx · Directory.Build.props · global.json
    ├── src/Pressbrake.Transport.Fake/             [M-HW-SIM: deterministic SMC606 simulator, 0 socket/serial/DLL]
    ├── live/                                      [M-HW-LIVE: RESERVED cho Nhánh 3 — SMC606 Modbus TCP, BASIC, grblHAL, DMC3800]
    └── tests/Pressbrake.Hardware.Tests/           [ITransport conformance, fault/heartbeat/skew/boot-mismatch tests]
```

---

## 2. Bảng Phân bổ 14 Module Logic & Quyền Truy cập IP

| Module ID | Repo vật lý | Quyền truy cập IP | Trách nhiệm chính & Phạm vi cấm (Scope OUT) | Phụ thuộc được phép | Baselines / GAPs chính |
|---|---|---|---|---|---|
| **`M-CON`** | `repo-contracts` | Shared Read-Only | Hợp đồng IPC v1.0, DTOs, `ITransport`, SemVer & negative tests. **OUT:** mọi thuật toán. | .NET 10 BCL | `GAP18-42-BATCH`, `PB-GAP-18/28` |
| **`M-DOM`** | `repo-core` | **Owner-Only** | Aggregate `Part/Bend/Punch/Die/Material/Profile`, immutable snapshot, revision/invalidation. **OUT:** SQLite/IPC/UI. | `M-CON` | `PB-GAP-01..04, 18, 25` |
| **`M-CALC`** | `repo-core` | **Owner-Only** | Bảng tra đơn điệu `d↔α`, `DEMO_CALIBRATION`, datum `Y_i`, `Correction`, `Step/Expand`, `AirBendingForceEstimator` (`Crowning=null`). **OUT:** UI/HW. | `M-CON`, `M-DOM` | `PB-GAP-19..23, 26` |
| **`M-GEO`** | `repo-core` | **Owner-Only** | Toán hình học 2D/3D, lưới đùn 3D và kiểm va chạm 2D (`SIM_2D_COLLISION_ADVISORY`) xuất `RenderSceneDto`. **OUT:** OpenGL/Skia/Avalonia. | `M-CON`, `M-DOM` | Delta D2 (Cấp 1 2D/3D) |
| **`M-STOR`** | `repo-core` | **Owner-Only** | SQLite `WAL/FULL`, atomic `BEGIN IMMEDIATE` CAS, `operations`, `audit`, `users` PIN hash, bảng **`bend_observations` Flywheel**, migration. **OUT:** UI/HW. | `M-CON`, `M-DOM`, `Microsoft.Data.Sqlite` (MIT) | `PB-GAP-15, 16, 25`, Delta D6 |
| **`M-APP`** | `repo-core` | **Owner-Only** | `OwnerRegistry`, `CommandRouter`, `OperationJournal`, `AuthService` (3 cấp + First-Boot PIN), `MachineProfile`, `EventCursorService`, `PARAMETERS-QUIT` (`NO_SCHEMA` + `CLOSED_SIM`). | `M-CON`, `M-DOM`, `M-CALC`, `M-GEO`, `M-STOR` | `PB-GAP-10, 14..18, 25, 26` |
| **`M-FILE`** | `repo-core` | **Owner-Only** | `FileTransferService` (Local/USB/SMB OS mount + timeout + `realpath` + staging), Backup/Restore, pure C# `DxfProfileImporter`. **OUT:** `sudo`/`mount`/LGPL libs. | `M-CON`, `M-DOM`, `M-STOR` | `PB-GAP-11, 12, 13, 25` |
| **`M-CORE`** | `repo-core` | **Owner-Only** | Tiến trình `Pressbrake.Core` (`systemd`/console), Local IPC server (`UDS`/`NamedPipe`, Lease, Handshake, Heartbeat), nạp `--transport=fake`. | `M-APP`, `M-FILE`, plugin `ITransport` | `PB-GAP-24..28` |
| **`M-HW-SIM`** | `repo-hardware` | Outsource-Safe HW | `Pressbrake.Transport.Fake` mô phỏng kịch bản `SMC606`. **OUT:** `Sockets`/`SerialPort`/`DllImport`/`Process.Start`/source `repo-core`. | `M-CON` | `PB-GAP-26, 28` |
| **`M-HW-LIVE`** | `repo-hardware` | Outsource-Safe HW *(RESERVED Nhánh 3)* | `SMC606` Modbus TCP + multi-task BASIC, `grblHAL`, `DMC3800`. **Cấm kích hoạt trong MVP.** | `M-CON` | `PB-GAP-28 (live), 42` |
| **`M-HMI-SHELL`** | `repo-hmi` | Outsource-Safe UI | Shell `1280×800`, VI/EN, Custom Keypad, Local IPC Client, `IpcMockServer`, `NAV-MENU`, `PB11`, `PB11-P1..P6`, `PB11-CLOCK`, `NI10` Cleaning. | `M-CON`, `Avalonia` (MIT) | `9` baselines (`NAV-MENU`, `PB11*`), `PB-GAP-05..07` |
| **`M-HMI-OPS`** | `repo-hmi` | Outsource-Safe UI | `13` baseline vận hành cốt lõi: `PB01`, `PB02`, `PB02-PART-MENU`, `PB03`, `PB04`, `PB05`, `PB06`, `PB07`, `PB07-CUSTOM`, `PB08`, `PB09`, `PB10`, `PB12`. | `M-CON`, `M-HMI-SHELL` | `13` baselines M1, `PB-GAP-01..04, 07..10` |
| **`M-HMI-SVC`** | `repo-hmi` | Outsource-Safe UI | `6` baseline dịch vụ (`TRANSFER`, `BACKUP-RESTORE`, `INFORMATION`, `STATISTICS`, `SERVICE-LOGS`, `PARAMETERS-QUIT`) + Renderer `Skia 2D` & `OpenGL 3D` vẽ `RenderSceneDto` on-demand. | `M-CON`, `M-HMI-SHELL`, `SkiaSharp` (MIT), `Silk.NET.OpenGL` (MIT) | `6` baselines M2, `PB-GAP-11..17`, Delta D2 |
| **`M-DOC`** | `pressbrake-docs` | Owner Governance | `docs/approved/` (bất biến), `roadmap/`, `structure/`, `decisions/`, `plans/`, `DEBT.md`, `CURRENT_STATE.md`, `scripts/gate_local.*`, `scripts/lock_rules.py`. | — | Toàn bộ `29` baselines & `42` GAPs (`GAP27/41`) |

---

## 3. Quy tắc Cấm Phụ thuộc Chéo (được `scripts/gate_local --strict` kiểm tự động)
- `repo-hmi` **CẤM** tham chiếu trực tiếp bất kỳ `.csproj`/source/namespace nội bộ nào của `repo-core` hoặc `repo-hardware`.
- `repo-hardware` **CẤM** tham chiếu `repo-core` hoặc `repo-hmi`.
- `repo-contracts` **CẤM** tham chiếu bất kỳ repo nào khác và **CẤM** chứa logic tính toán/SQLite/UI/I/O.
- `Pressbrake.Transport.Fake` **CẤM** dùng `System.Net.Sockets`, `System.IO.Ports`, `DllImport`, `LibraryImport`, `Process.Start`.
- `FileTransferService` **CẤM** gọi `sudo`, `mount`, `umount`, `Process.Start`.
- Toàn bộ `repo-core` xuất xưởng qua `dotnet publish` phải vượt qua kiểm chứng **`0 source/path leaks`** (không lộ đường dẫn máy dev trong binary/package metadata, không đính kèm `.pdb`).
