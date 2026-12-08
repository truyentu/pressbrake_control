# Overnight Campaign Grant — `CAMPAIGN-E1-E3` (Nhánh 1: Trọn bộ Offline HMI Product MVP `E1 → E2 → E3`)

- **Trạng thái:** `APPROVED_BY_USER` (`"ok,chọn A"`, 2026-11-22)
- **Ngày phê duyệt:** 2026-11-22
- **Thời lượng mục tiêu:** Ca chạy tự hành dài `10–13 giờ` bằng lệnh `/goal`
- **Roadmap Outcomes:** `E1` (`Batch B1`) → `E2` (`Batch B2`) → `E3` (`Batch B3`) trong [milestones.json](../roadmap/milestones.json) & [execution-roadmap.md](../roadmap/execution-roadmap.md)
- **Prerequisites đã đạt (`DONE`):** `PHASE-0` (`C46`, `29/29` active baselines) & `E0` (`Batch B0` trên nhánh `main` cục bộ của cả 5 repo — xem [CURRENT_STATE.md](../../CURRENT_STATE.md))
- **Đặc tả nguồn bất biến:** [2026-11-22-offline-hmi-mvp-design.md](../superpowers/specs/2026-11-22-offline-hmi-mvp-design.md) (`v2.1`)
- **JSON Grant máy đọc được:** [CAMPAIGN-E1-E3-grant.json](CAMPAIGN-E1-E3-grant.json)

---

## 1. Mục tiêu Chiến dịch (`Campaign Goal`)
Hoàn thành trọn vẹn **100% phạm vi phần mềm của Nhánh 1 — Offline HMI Product MVP (`--transport=fake`)** xuyên suốt 3 Milestone nối tiếp (`E1 → E2 → E3`) mà **không cần dừng hỏi giữa chừng**, đồng thời giữ nghiêm kỷ luật chống nợ kỹ thuật Antigravity V4:
1. **`Milestone E1` (`Batch B1` — Backend Lõi & `FakeTransport`):**
   - `B1-U0` (`repo-contracts`): Mở rộng tương thích ngược **`Pressbrake.Contracts v1.1.0`** (chỉ thêm mới additive DTOs cho `Part`, `Bend`, `Punch`, `Die`, `Material`, `MachineProfile`, `AngleCorrection`, `Transfer`, `Auth`, `SystemInfo`, `Statistics`, `ServiceLog`, IPC Event/Framing constants; bảo toàn 100% hợp đồng `v1.0.0`) và đóng gói `.local-nuget/Pressbrake.Contracts.1.1.0.nupkg` (`0` leaks).
   - `B1-U1` (`repo-hardware`): `Pressbrake.Transport.Fake` giả lập tất định `SMC606` (`CMD_SEQ/ACK_SEQ`, `BOOT_COUNTER`, 6 encoder, heartbeat timeout, độ lệch `|Y1 - Y2|`, bàn đạp 3 vị trí; `0` socket/serial/DLL).
   - `B1-U2` (`repo-core`): `Pressbrake.Domain` aggregates, immutable snapshots, `Binding/RequestKey/Receipt`, luật tăng revision & vô hiệu hóa (`G18-R03`, `GAP01–04`).
   - `B1-U3` (`repo-core`, **`R3`**): `Pressbrake.Calculation` — bảng đơn điệu `d ↔ α` (`DEMO_CALIBRATION`), `5` golden cases (`docs/calculation-reference-cases.json`), tách datum `Y_i` (`G19-R02`), bù góc 1 lần theo `observationID` (`GAP21`), `Step/Expand`, ước lượng lực `ESTIMATED_ADVISORY` (`GAP22`, `Crowning=null`) + đủ 4 nhóm test safety (`Unit / Property / Fuzz / Timing`).
   - `B1-U4` (`repo-core`): `Pressbrake.Simulation.Geometry` thuần C# — mặt cắt 2D, lưới đùn 3D, kiểm va chạm đa giác 2D (`SIM_2D_COLLISION_ADVISORY`) xuất `RenderSceneDto`.
   - `B1-U5` (`repo-core`): `Pressbrake.Storage.Sqlite` — `WAL/FULL`, single-tx `BEGIN IMMEDIATE` CAS, idempotency, audit ledger không có API xóa, bảng **`bend_observations` Data Flywheel** (cách ly tuyệt đối `SIM_DEMO` khỏi `PHYSICAL_VERIFIED`, đủ cột Spec §5.4 + export `PB_FLYWHEEL/1`), sao lưu migration & test giả lập crash.
   - `B1-U6` (`repo-core`, **`R3`**): `Pressbrake.Application` (`OwnerRegistry`, `CommandRouter`, `OperationJournal`) + daemon `Pressbrake.Core` Local IPC (`UDS`/`NamedPipe`, `0` TCP, Version Negotiation fail-closed, Single Active HMI Lease, Handshake trả `FullStateSnapshotJson` + `PendingOperations`, Heartbeat `1s/3s`) + `dotnet publish` vào `repo-core/artifacts/publish` đạt **`0 source/path leaks`**.
2. **`Milestone E2` (`Batch B2` — 13 Màn hình Vận hành Avalonia & Renderer 2D/3D):**
   - `B2-U1` (`repo-hmi`): Hoàn chỉnh `Pressbrake.IpcMockServer`, `LocalIpcClient` (`CORE_DISCONNECTED` banner, đối soát `UNKNOWN`), Kiosk Shell `1280×800` song ngữ Việt/Anh + Custom Touch Keypad (`C37`).
   - `B2-U2..U4` (`repo-hmi`): Dựng đủ **13 baseline vận hành cốt lõi** (`PB01`, `PB02`, `PB02-PART-MENU`, `PB03`, `PB04`, `PB05`, `PB06`, `PB07`, `PB07-CUSTOM`, `PB08`, `PB09`, `PB10`, `PB12`) bám sát `docs/approved/<ID>/*/SPEC.md` & `FUNCTIONS.json` + Avalonia headless tests cho cả 2 profile `Y` và `Y1–Y2`.
   - `B2-U5` (`repo-hmi`): Renderer `Skia 2D` & `OpenGlControlBase` + `Silk.NET.OpenGL 3D` vẽ `RenderSceneDto` on-demand (`MaxGpuResourceSizeBytes = 128 MB`, tự hạ về 2D-only khi thiếu OpenGL context, overlay `PB01-B03` delta D2 trả đúng caller context).
   - `B2-U6` (`repo-hmi` + runner kịch bản tích hợp): Kiểm thử End-to-End (`Part → Tool/Material → 2D/3D + Lực/Va chạm → Chu trình FakeTransport → Đo góc & Bù góc → Ghi bend_observations SIM_DEMO → Restart giữ SQLite`) + chứng minh `repo-hmi` build/test độc lập trong `%TEMP%` hoàn toàn không có `repo-core` và `repo-hardware`.
3. **`Milestone E3` (`Batch B3` — 15 Màn hình Hệ thống/Dịch vụ, USB/SMB/DXF, Acceptance Offline & Endurance Soak):**
   - `B3-U1` (`repo-core`): `FileTransferService` (3 vùng cô lập Local/USB/SMB, I/O timeout riêng, kiểm `realpath` chống path-traversal/symlink, whitelist `.pbpart.json`/`.pblib.json`/`.pbcfg.json`/`.dxf`, trần `10 MB`/file, staging; `0` `sudo`/`mount`/`Process.Start`), Backup/Restore & pure C# `DxfProfileImporter` (`HEADER $INSUNITS`, `LINE`, `ARC`, `LWPOLYLINE`, `0` thư viện ngoài).
   - `B3-U2` (`repo-core`, **`R3`**): `AuthService` 3 vai trò (`Operator` / `Setup` tự khóa `10 phút` / `Service` `PBKDF2-SHA256` + First-Boot PIN, `DEV_SEED_ONLY` chỉ cho test), chuyển đổi `MachineProfile` (`Y ↔ Y1–Y2` khi `STOPPED`), `EventCursorService` & `PARAMETERS-QUIT` (`NO_SCHEMA` + `DEMO_EDITOR/1` + chuỗi 2 pha `CLOSED_SIM`) + 4 nhóm test safety.
   - `B3-U3..U5` (`repo-hmi`): Dựng đủ **15 baseline hệ thống/dịch vụ còn lại** (`NAV-MENU`, `PB11`, `PB11-P1..P6`, `PB11-CLOCK` + `NI10` `10 s` monotonic cleaning, `TRANSFER`, `BACKUP-RESTORE`, `INFORMATION`, `STATISTICS`, `SERVICE-LOGS`, `PARAMETERS-QUIT`) — hoàn tất trọn **`28/28` UI/Service baselines** + chụp ảnh đối chiếu tự động và ghi nhận intentional deltas `D2`/`D4`.
   - `B3-U6` (`pressbrake-docs` + self-contained publish): Xuất bản self-contained `--transport=fake` cho cả **`win-x64` và `linux-x64`** (kèm unit mẫu `systemd`), chạy toàn bộ ca phần mềm offline trong bộ **`110` ca acceptance (`AT01–60` + `DX18–42`)**, chạy **kiểm thử bền bỉ tự động (Endurance Memory/GC Soak Test `60–90 phút`)** trên Windows đo ổn định `RSS RAM` / `GC Heap`, và lập báo cáo đóng trung thực `GAP27`/`GAP41` (`CLOSED_OFFLINE_SOFTWARE`, giữ các ca phụ thuộc `GAP23` vật lý & panel Ubuntu 48–72h ở trạng thái `NOT_RUN` tường minh).

---

## 2. Quy tắc Điều phối Chống Mục Ngữ Cảnh & Tránh Bẫy Gate Lúc Nửa Đêm

1. **Điều phối nhẹ qua Subagent (`Orchestrator + Subagent per Unit`):**
   - Luồng chính (`/goal`) giữ ngữ cảnh gọn nhẹ: ở mỗi unit chỉ đọc checkpoint trước đó + lập plan ngắn của unit hiện tại → giao **`brand-implementer`** viết TDD tests & code trên nhánh cô lập → luồng chính chạy `scripts/gate_local.ps1 --strict` → gọi song song **`brand-spec-reviewer`** & **`brand-code-reviewer`** (read-only) → sửa hết `BLOCKER`/`MAJOR` → commit cục bộ đích danh file (`git add -- <files>`) → ghi `docs/plans/<UNIT>-checkpoint.md` + cập nhật `CURRENT_STATE.md` → sang unit kế tiếp.
2. **Quyền tự động tách Sub-Unit (`Sub-Unit Splitting`) để giữ cứng trần `≤ 800` dòng product diff:**
   - Bất kỳ unit lớn nào (đặc biệt các cụm nhiều màn hình như `B2-U2..U4`, `B3-U3..U5`, hoặc `B1-U3`/`B1-U5`) **được phép và bắt buộc tự chia thành các sub-unit nối tiếp** (`B2-U2a`, `B2-U2b`, `B3-U3a`, `B3-U3b`, ...) sao cho **mỗi commit có product diff viết tay `≤ 800` dòng** (không tính file khóa sinh tự động `packages.lock.json`). Không sửa `docs/roadmap/milestones.json` (vì file này đã niêm phong SHA-256).
3. **3 Bẫy kỹ thuật của `gate_local.ps1 --strict` phải tránh ngay từ dòng code đầu tiên:**
   - **Bẫy 1 (`NO_CORE_IN_HMI`):** Không được xuất hiện chuỗi `"repo-core"`, `"repo-hardware"`, `"Pressbrake.Domain"`, `"Pressbrake.Calculation"`, `"Pressbrake.Storage.Sqlite"`, `"Pressbrake.Simulation.Geometry"`, `"Pressbrake.Transport.Fake"` trong bất kỳ file `.cs`/`.csproj`/`.props`/`.slnx` nào của `repo-hmi` (kể cả trong string literal của test!). Ở `B2-U6`, `repo-hmi` nhận đường dẫn daemon qua biến môi trường `PRESSBRAKE_CORE_BINARY` (khi biến này trống thì chạy với `Pressbrake.IpcMockServer` nội bộ để luôn pass standalone).
   - **Bẫy 2 (`CORE_PUBLISH_MISSING` & Zero-Leak ở `B1-U6`):** Ngay khi tạo thư mục `repo-core/src/Pressbrake.Core`, bắt buộc tạo `repo-core/src/Directory.Build.props` bật `<DebugType>none</DebugType>`, `<DebugSymbols>false</DebugSymbols>`, `<ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>`, `<Deterministic>true</Deterministic>`, `<PathMap>$(MSBuildProjectDirectory)=/src/core/$(MSBuildProjectName)/</PathMap>` và luôn chạy `dotnet publish` ra `repo-core/artifacts/publish` (không sinh `.pdb` ngay từ lúc build/publish nhờ `DebugType=none` & `DebugSymbols=false`; tuyệt đối không xóa file) trước khi gọi `gate_local.ps1 --strict`.
   - **Bẫy 3 (`NuGet License & Source Mapping`):** Thêm `<clear />` bên trong `<packageSourceMapping>` của `nuget.config` ở `repo-core`, `repo-hmi`, `repo-hardware` (`PB-DEBT-05`); chỉ dùng các gói `MIT` / `Apache-2.0` / `BSD` đã duyệt (`Microsoft.Data.Sqlite`, `Avalonia*`, `SkiaSharp*`, `Silk.NET.OpenGL*`, `xunit*`).
4. **Chiến lược Nhánh Git An toàn (Bảo vệ `main` ở mốc `E0`):**
   - Giữ nguyên nhánh `main` của cả 5 repo tại mốc `E0`.
   - Chuỗi nhánh cô lập nối tiếp nhau:
     - `repo-contracts`: `e1/u0-contracts-v1.1` (từ `main`)
     - `repo-hardware`: `e1/u1-fake-transport` (từ `main`)
     - `repo-core`: `e1/u2-domain` → `e1/u3-calculation` (`R3`) → `e1/u4-geometry` → `e1/u5-sqlite-flywheel` → `e1/u6-core-ipc` (`R3`) → `e3/u1-transfer-dxf` → `e3/u2-auth-profile-quit` (`R3`)
     - `repo-hmi`: `e2/u1-shell-ipc` → `e2/u2..u4-*` → `e2/u5-render-2d3d` → `e2/u6-e2e` → `e3/u3..u5-*`
     - `pressbrake-docs`: `e1-e3/campaign-progress` (chỉ cập nhật `CURRENT_STATE.md`, `DEBT.md`, `docs/PROJECT_STATUS.md`, `docs/plans/*` và báo cáo nghiệm thu mới; **tuyệt đối không đụng 13 file đã seal SHA-256**).
   - Mọi unit **`R3`** (`B1-U3`, `B1-U6`, `B3-U2`) phải chạy đủ 4 nhóm test safety và gắn cờ **`COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW`** chờ chủ dự án duyệt trước khi merge vào `main`.

---

## 3. Cấp quyền Tường minh đã được Chủ dự án Phê duyệt (`"ok,chọn A"`)
- **Ủy quyền Subagent (`Delegation`):** Được phép gọi `brand-implementer`, `brand-spec-reviewer` (read-only), `brand-code-reviewer` (read-only) và `research` (read-only nếu cần tra cứu cục bộ) xuyên suốt chiến dịch.
- **Tải gói NuGet (`MIT`/`Apache-2.0`):** `Microsoft.Data.Sqlite`, `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`, `Avalonia.Skia`, `Avalonia.Headless`, `Avalonia.Headless.XUnit`, `SkiaSharp`, `SkiaSharp.NativeAssets.Linux`, `SkiaSharp.NativeAssets.Win32`, `Silk.NET.OpenGL` (và các gói phụ thuộc trực tiếp chuẩn MIT/Apache-2.0/BSD của chúng).
- **Nâng cấp tương thích ngược `Pressbrake.Contracts`:** Từ `1.0.0` lên `1.1.0` (chỉ thêm kiểu/trường mới tương thích ngược, không xóa/đổi chữ ký `1.0.0`).
- **Commit cục bộ (`local_commit = true`):** Trên các nhánh `e1/*`, `e2/*`, `e3/*`, `e1-e3/*` sau khi pass `gate_local.ps1 --strict` + review.

---

## 4. Phạm vi Cấm Tuyệt Đối (`Scope OUT`)
- **CẤM** sửa bất kỳ byte nào trong `docs/approved/**` (`5.675` file), `docs/APPROVALS.md`, `docs/MANUAL_GAP_TASKS.json`, hoặc bất kỳ file nào trong **13 file đã niêm phong tại `.audit/protected_checksums.sha256`**.
- **CẤM** xóa bất kỳ file người dùng nào (`delete_files = false`), cấm `git reset --hard`, `git clean`, `amend`, `force`, cấm `git push`, cấm `git merge` vào `main`.
- **CẤM** mở `E4` (`TouchProfile 2D`), `E5` (`GAP23` vật lý), `E6` (`SMC606` phần cứng thật `H0–H5`, `hardware_authorized = false`), hoặc `GAP31–40` (`DEFERRED`), và cấm đọc `E:/DEV_CONTEXT_PROJECTs/dmc_motion/606bas/docs`.
- **CẤM** tuyên bố khống `110/110 PASS` hoặc tuyên bố đã chạy Soak Test 48–72h trên Ubuntu Linux thật khi đang chạy trên Windows.
