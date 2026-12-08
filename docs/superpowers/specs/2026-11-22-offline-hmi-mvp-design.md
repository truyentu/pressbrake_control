# Đặc tả Kiến trúc & Quản trị Kỹ thuật — Offline HMI Product MVP (Nhánh 1)

- **Ngày lập:** 2026-11-22 (**Bản v2.1** — kiến trúc **5-Repo bảo vệ IP**, **Kỷ luật chống nợ Antigravity V4**, **Data Flywheel từ ngày 1**, và **cơ chế vận hành Outcome Batch Dài `B0 → B3`**)
- **Trạng thái:** `DRAFT_FOR_USER_REVIEW` (sẵn sàng chốt để chuyển sang `writing-plans`)
- **Nền tảng tham chiếu bất biến:** `C46 / APR-036` (`28` baseline UI/Service + `1` baseline tích hợp `GAP18-42-BATCH-B01` = `29/29` active baselines trong [APPROVALS.md](../../APPROVALS.md); `5.675` file trong `docs/approved/` giữ nguyên từng byte)
- **Trạng thái triển khai & phần cứng:** `implementation_started = false` · `hardware_authorized = false` · `full_manual_parity = false` · `110` ca acceptance `NOT_RUN`

---

## 1. Mục tiêu sản phẩm & Tách phạm vi 3 nhánh độc lập

Xây dựng nền tảng điều khiển **máy chấn điện servo** (`Y` <6 tấn & `Y1–Y2` 6–12 tấn, cữ `X/R/Z1/Z2`, song ngữ Việt/Anh, đơn vị `mm`, Numerical + air bending) theo định hướng **chống nợ kỹ thuật dài hạn, mở rộng đa dòng máy bằng cấu hình (config-driven), bảo vệ tuyệt đối bí mật công nghệ lõi khi thuê ngoài (IP isolation) và tích lũy dữ liệu chấn thực xưởng (Data Flywheel) ngay từ ngày 1**.

Lộ trình sau `C46` được tách thành **3 nhánh độc lập**:

1. **Nhánh 1 — Offline HMI Product MVP *(phạm vi của spec này)*:** Dựng hệ thống 5 repo chạy thật ở chế độ `--transport=fake`, triển khai trọn vẹn `28` baseline UI/Service cùng hợp đồng tích hợp/bộ tính/offline của baseline thứ 29 (`GAP18-42-BATCH-B01`) cộng thêm **Mô phỏng 2D/3D Cấp 1** và **Data Flywheel schema**, đạt nghiệm thu phần mềm offline và **Soak Test 48–72 giờ trên Ubuntu Linux**.
2. **Nhánh 2 — Dữ liệu & Hiệu chuẩn vật lý (`GAP23`, spec riêng):** Thu thập mẫu chấn thật (calibration + holdout) nạp vào Data Flywheel / bảng `PHYSICAL_VERIFIED`, xác nhận machine datum `(y0, d0, sign)` từng phía và chạy lại hồi quy các ca nghiệm thu phụ thuộc dữ liệu vật lý.
3. **Nhánh 3 — Live Motion Controller & Nghiệm thu máy thật (`GAP28 live` + `GAP42 H0–H5`, spec & cấp quyền riêng):** Xác minh firmware/port/timing trên board thật (`SMC606 v1.3` ưu tiên 1, mở rộng `grblHAL`/`DMC3800`), viết script Leadshine BASIC đa nhiệm trong `repo-hardware`, triển khai live `ModbusTcpTransport` và chạy kiểm thử an toàn phần cứng `H0–H5`.

**Phạm vi ngoài MVP (không làm ẩn trong Nhánh 1):**
- **Đợt kế tiếp (Wave 2 sau M3):** **Mô phỏng & biên tập 2D Cấp 2 (`TouchProfile 2D` — `GAP29` & `GAP30` cơ bản)**; sẽ có vòng thiết kế UI ngắn riêng trước khi code.
- **Giữ `DEFERRED`:** Các nhánh mở rộng còn lại trong `GAP31–40` (Group, Batch, Stations, MPG/Teach, Slanted bend, Bending aids A/H, Trace/Scope, CAM 3D STEP/IGES, Manual independent Y1/Y2, Hemming/Bottoming).

---

## 2. Ghi nhận Delta chính thức so với `C46`

Toàn bộ `5.675` file trong `docs/approved/` giữ **bất biến 100%**. Sáu quyết định chiến lược so với đề xuất ban đầu trong [hmi-platform-decision.md](../../hmi-platform-decision.md) (`GAP24`), [research-force-crowning-tool-load.md](../../research-force-crowning-tool-load.md) (`GAP22`) và [OPEN_QUESTIONS.md](../../ui-reference/OPEN_QUESTIONS.md):

| # | Mục gốc `C46` | Quyết định mới đã chốt | Lý do kỹ thuật |
|---|---|---|---|
| D1 | `GAP24`: Beckhoff Windows 11 IoT + C#/WPF | **Ubuntu Linux IPC (`x86_64`, Ubuntu 24.04 LTS) + C# .NET 10 LTS + Avalonia UI (`Skia 2D` + `OpenGL 3D` on-demand) + SQLite**, tách 2 tiến trình (`Pressbrake.Core` + `Pressbrake.Hmi.Avalonia`) | Bỏ phí bản quyền Windows IoT, nhẹ, ổn định 24/7 native (tiền lệ Schneider Electric), 100% giấy phép MIT/Apache-2.0 cho sản phẩm mã nguồn đóng (tránh GPLv3 của Qt Quick 3D và rò rỉ VRAM 24/7 của Chromium WebGL). |
| D2 | `GAP29–30` / `GAP38`: 2D/3D để sau | Kéo **Mô phỏng 2D/3D Cấp 1** vào ngay **M1** (nhân hình học & va chạm 2D nằm trong `repo-core`, `repo-hmi` chỉ render `RenderSceneDto`) | Tăng giá trị trực quan ngay bản đầu, không phá vỡ 28 baseline UI/Service và không lộ toán học hình học/va chạm cho đội UI bên ngoài. `TouchProfile 2D` Cấp 2 làm ngay đợt kế tiếp. |
| D3 | `USR-05`: Chưa mặc định Network | Bật **Local + USB + Network Share (SMB/LAN)** ngay từ MVP, bắt buộc cô lập vật lý trên **`LAN 2`** riêng | Cho phép đẩy file chương trình/DXF từ văn phòng xuống máy chấn mà không ảnh hưởng đường mạng điều khiển `LAN 1`. |
| D4 | `GAP22`: Lực chấn để `null` | Bật **ước lượng lực chấn air bending tiêu chuẩn** gắn nhãn bắt buộc **`ESTIMATED_ADVISORY`** ngay từ MVP (`Crowning` giữ `null / NOT_APPLICABLE`) | Cảnh báo sớm vượt tải máy (`6T`/`12T`) và giới hạn tải chày/cối (`t/m`); độc lập hoàn toàn với góc–độ sâu và không thay cảm biến lực thật. |
| D5 | `PROJECT_LOCATION.md` & `GAP25`: 1 Monorepo ổ `E:` | Tách **5 repo Git độc lập** đặt trong workspace `C:\Users\Kamira Industries\Documents\pressbrake` (`pressbrake-docs` tại root giữ nguyên `docs/approved/`, cùng 4 repo con `repo-contracts`, `repo-core`, `repo-hmi`, `repo-hardware`) | Cho phép thuê ngoài làm UI (`repo-hmi`) hoặc driver phần cứng (`repo-hardware`) mà **tuyệt đối không lộ 1 dòng mã nguồn bộ tính, calibration, hình học hay Core IP** (`repo-core`); bảo toàn 100% đường dẫn `docs/approved/` hiện hữu. |
| D6 | Quản trị & Dữ liệu dài hạn | Áp dụng trọn bộ **Kỷ luật chống nợ V4** (`DEBT.md`, `ADR` bất biến, `Scope Fence ≤ 800 dòng`, `R1/R2/R3`, `gate_local --strict`, niêm phong checksum) và **Data Flywheel** (`bend_observations` trong SQLite) | Chống phình nợ kỹ thuật khi dự án lớn dần và xây dựng lợi thế dữ liệu chấn thực xưởng (moat) ngay từ ngày 1. |

---

## 3. Kiến trúc 3 tầng an toàn & Tách 2 tiến trình

### 3.1 Ba tầng độc lập theo chuẩn an toàn máy chấn (`ISO 12622` + `ISO 13849-1`)
1. **Tầng An Toàn Cứng (`PL d / PL e`, Cat 3–4 — ngoài phần mềm):** Rơ-le an toàn 2 kênh (Safety Relay) hoặc Safety PLC nối thẳng mạch cắt **STO (Safe Torque Off)** vào servo drive + đóng phanh cơ khí (holding brake) cho: E-stop, rèm quang/laser bảo vệ ngón tay, bàn đạp 3 vị trí deadman và khóa chuyển chế độ cơ khí. Tầng này bảo vệ người vận hành độc lập hoàn toàn với Ubuntu IPC và SMC606.
2. **Tầng Chuyển Động Thời Gian Thực (Nhánh 3 — chưa kích hoạt ở MVP):**
   - Mục tiêu chính: **Leadshine SMC606 v1.3** nối `LAN 1` Point-to-Point (`192.168.5.11`), giao tiếp **Ethernet Modbus TCP Slave** (Station ID `8`, `BIT00000~09999`, `REG00000~09999`, hệ thống `BIT10000~11399` & 6 kênh encoder `REG10400~10511`) + **Leadshine BASIC đa nhiệm** (`AUTO:`, `RUN tasknum, label`, ngắt DI/Limit/Timer) — xác minh từ [smc600-basic-hardware-v1.0.pdf](../../references/manuals/leadshine/smc600-basic-hardware-v1.0.pdf) (`R03` p.9, 34–35), [smc-api-v1.5.pdf](../../references/manuals/leadshine/smc-api-v1.5.pdf) (`R04` p.69–71) và [smc-basic-v1.5.pdf](../../references/manuals/leadshine/smc-basic-v1.5.pdf) (`R05` p.114, 173, 254–259).
   - Cơ chế an toàn phần mềm trên SMC606 (Nhánh 3): Task an toàn giám sát E-stop/limit/servo alarm, độ lệch `|Y1 - Y2|` và heartbeat từ IPC; Task chu trình đọc tham số qua bắt tay `CMD_SEQ / ACK_SEQ` + `BOOT_COUNTER`.
   - Mở rộng tương lai qua `ITransport` trong `repo-hardware`: `grblHAL` (Serial/TCP cho máy mẫu 1 trục `<6T`) và `DMC3800` (PCI/PCIe).
   - Trong toàn bộ Nhánh 1 (MVP), tầng này được thay hoàn toàn bằng **`Pressbrake.Transport.Fake` (`--transport=fake`)**.
3. **Tầng Phần Mềm Giám Sát trên Ubuntu IPC (`Non-Safety Supervisory`, tách 2 tiến trình):**
   - **Phần cứng IPC mục tiêu:** Công nghiệp `x86_64` (Intel N97 / N100 / Core i3, RAM ≥ 8 GB, SSD công nghiệp, **bắt buộc 2 cổng Ethernet RJ45 độc lập**, màn hình cảm ứng `1280×800`, Ubuntu 24.04 LTS).
   - **Tiến trình 1 — `Pressbrake.Core` (`systemd` daemon, build từ `repo-core`):** Nắm 100% trạng thái chuẩn, bộ tính, hình học/va chạm 2D-3D, SQLite + Data Flywheel, phân quyền, transfer và nạp `ITransport`. Không phụ thuộc X11/Wayland/GPU.
   - **Tiến trình 2 — `Pressbrake.Hmi.Avalonia` (Native Kiosk App, build từ `repo-hmi`):** Chạy fullscreen trên Linux Wayland/DRM-KMS (hoặc Windows khi dev), không lưu trạng thái gốc và không chứa thuật toán lõi; giao tiếp với `Pressbrake.Core` qua **Local IPC**.

```text
+---------------------------------------------------------------------------------+
| TẦNG AN TOÀN CỨNG (ISO 12622 / ISO 13849-1 PL d/e)                              |
| E-Stop · Rèm quang/Laser · Bàn đạp 3 vị trí · Khóa chế độ ──► Servo STO + Phanh |
+---------------------------------------------------------------------------------+
                                   (Cô lập vật lý)
+------------------------------------+       +------------------------------------+
| [repo-hmi] — Outsource-Safe        |       | [repo-core] — OWNER-ONLY IP        |
| Pressbrake.Hmi.Avalonia (Kiosk UI) |◄─IPC─►| Pressbrake.Core (systemd daemon)   |
| • 28 baseline UI/Service (1280×800)| UDS / | • Domain + Immutable Snapshots     |
| • Custom Touch Keypad VI/EN        | Pipe  | • Calculation + Force Advisory     |
| • Skia 2D + OpenGL 3D Renderer     | Lease | • Simulation.Geometry (2D/3D math) |
|   (chỉ vẽ RenderSceneDto on-demand)|       | • SQLite CAS + Audit + Flywheel DB |
| • Không có source/binary lõi       |       | • Auth (Op/Setup/Service) + DXF    |
+------------------------------------+       | • FileTransfer (Local/USB/SMB-LAN2)|
               ▲                             +-----------------+------------------+
               │ (Chỉ phụ thuộc NuGet)                         │ (Chỉ phụ thuộc NuGet)
               └──────────────► [repo-contracts] ◄─────────────┘
                                (SemVer DTO/IPC/ITransport — 0 thuật toán)
                                                               ▲
                                             +-----------------+------------------+
                                             | [repo-hardware] — Outsource-Safe   |
                                             | • FakeTransport (MVP — 0 socket)   |
                                             | • Nhánh 3: SMC606 Modbus/BASIC     |
                                             |   [LAN 1 Point-to-Point], grblHAL  |
                                             +------------------------------------+
```

---

## 4. Kiến trúc 5 Repo Độc lập & Ranh giới Bảo vệ IP (Outsource-Safe)

Mỗi repo có `.git`, `.gitignore`, cấu hình build, CI và quyền truy cập (Git ACL) riêng. Đặt tại workspace `C:\Users\Kamira Industries\Documents\pressbrake` (không di chuyển hay sửa bất kỳ byte nào trong `docs/approved/`):

| # | Repo & Thư mục vật lý | Quyền truy cập / IP | Nội dung chính | Giao diện bàn giao & Kiểm chứng IP |
|---|---|---|---|---|
| 1 | **`pressbrake-contracts`** (`repo-contracts/`) | **Mọi team & outsource được đọc** | `Pressbrake.Contracts` (DTOs, `IpcProtocolV1`, `ITransport`, `TelemetryFrame`, `CommandEnvelope`, `Receipt`, `RenderSceneDto`, `ForceAdvisoryDto`, `FlywheelRecordDto`) + `Pressbrake.Contracts.Tests`. **0 thuật toán.** | Đóng gói thành NuGet cục bộ **`Pressbrake.Contracts.<SemVer>.nupkg`** (`SameMinorVersion`); test round-trip JSON + **negative version tests `fail-closed`** (lệch major/minor bị từ chối). |
| 2 | **`pressbrake-core`** (`repo-core/`) | **OWNER-ONLY (cấm tuyệt đối outsource đọc)** | `Pressbrake.Domain`, `Pressbrake.Calculation`, `Pressbrake.Simulation.Geometry`, `Pressbrake.Storage.Sqlite` (gồm Data Flywheel), `Pressbrake.Application` (gồm pure C# `DxfProfileImporter`), `Pressbrake.Core` daemon + 5 test projects (`Domain`, `Calculation`, `Simulation`, `Storage`, `Application`). | Chỉ xuất ra ngoài bản **binary biên dịch độc lập** (`Deterministic=true`, `PathMap` xóa đường dẫn máy dev, strip PDB) hoặc **không cấp cả binary** cho đội UI khi dùng Mock Server. Bắt buộc qua bài test **`0 source/path leaks`**. |
| 3 | **`pressbrake-hmi`** (`repo-hmi/`) | **An toàn giao outsource UI** | `Pressbrake.Hmi.Avalonia` (`28` baseline UI/Service `1280×800`, custom keypad, Local IPC client, lớp vẽ `Skia 2D` & `OpenGlControlBase` + `Silk.NET.OpenGL 3D` chỉ vẽ `RenderSceneDto`), `Pressbrake.IpcMockServer` (mock cho đội UI) + `Pressbrake.Hmi.Tests`. | Chỉ tham chiếu **`Pressbrake.Contracts.nupkg`** + thư viện UI MIT. Bắt buộc chứng minh **standalone build & test 100% trên máy sạch không có `repo-core` lẫn `repo-hardware`**. |
| 4 | **`pressbrake-hardware`** (`repo-hardware/`) | **An toàn giao outsource phần cứng/PLC** | MVP: `Pressbrake.Transport.Fake` (giả lập deterministic kịch bản `SMC606`, 0 socket/serial/DLL) + `Pressbrake.Hardware.Tests`. Nhánh 3: `Pressbrake.Transport.Smc606Modbus`, `smc606-basic/`, `GrblHal`, `Dmc3800`. | Chỉ tham chiếu **`Pressbrake.Contracts.nupkg`**; xuất plugin/package `ITransport` biên dịch. Bắt buộc chứng minh **standalone build & conformance test không cần `repo-core`**. |
| 5 | **`pressbrake-docs`** (root `pressbrake/`, `.gitignore` loại trừ `repo-*`) | **Chủ dự án quản trị** (chia sẻ chọn lọc tài liệu UI/spec cho từng team) | Giữ nguyên tại chỗ `AGENTS.md`, `OPEN-*.html`, `docs/` (`docs/approved/` 5.675 file bất biến, `APPROVALS.md`, `PROJECT_STATUS.md`, `superpowers/specs/`), thêm mới `DEBT.md`, `CURRENT_STATE.md`, `docs/decisions/ADR-*.md`, `scripts/gate_local.*`, `scripts/lock_rules.py`, `.audit/`. | Bảo toàn 100% `verify_approvals.py` (`29/29` PASS) và checksum niêm phong governance. |

**Chính sách giấy phép & Cấu hình build dùng chung:**
- **License NuGet:** Chỉ chấp nhận giấy phép tự do thương mại **`MIT` / `Apache-2.0` / `BSD`** (`Avalonia`, `SkiaSharp`, `Silk.NET.OpenGL`, `Microsoft.Data.Sqlite`, `xUnit`). Cấm kéo gói `GPL`/`LGPL` vào ứng dụng.
- **`Directory.Build.props` (mỗi repo code):** `TargetFramework=net10.0`, `Nullable=enable`, `TreatWarningsAsErrors=true`, `RestorePackagesWithLockFile=true`, `Deterministic=true`, `ContinuousIntegrationBuild=true` (khi publish/pack, kèm `PathMap` chống lộ đường dẫn nguồn), `PublishTrimmed=false` (đánh giá Native AOT riêng ở M3). Pin chính xác `.NET 10 SDK` trong `global.json` và phụ thuộc trong `packages.lock.json`.

---

## 5. Hợp đồng Luồng dữ liệu, Bộ tính, Mô phỏng 2D/3D & Data Flywheel

### 5.1 Giao thức Local IPC (`repo-hmi` ↔ `repo-core`, định nghĩa tại `repo-contracts`)
- **Kênh truyền & Bảo mật:** `Unix Domain Socket` (`/run/pressbrake/core.sock`, quyền `0660`, group `pressbrake`) trên Ubuntu Linux; `Named Pipe` (`pressbrake-core-ipc`, `PipeSecurity` chỉ current-user) khi dev Windows. **Tuyệt đối không mở cổng TCP công khai cho Core IPC.**
- **Version Negotiation (`fail-closed`):** Mọi kết nối gửi `protocolVersion` (vd `1.0`); lệch `major` hoặc `minor` vượt mức Core hỗ trợ → từ chối ngay (`PROTOCOL_VERSION_MISMATCH`).
- **Single Active HMI Lease:** `Pressbrake.Core` chỉ cấp quyền điều khiển cho **1 tiến trình HMI chủ động** (`clientInstanceId`); kết nối trùng bị từ chối hoặc phải thu hồi lease cũ sạch sẽ.
- **Khung bản tin & Reconnect Handshake:** Length-prefixed UTF-8 JSON (tối đa `4 MB`/gói):
  1. **Handshake khi kết nối / UI tự khởi động lại:** HMI gửi `Handshake(protocolVersion, clientInstanceId, lastSeenBootId, lastSeenSnapshotRevision)` → Core trả `FullStateSnapshot` + danh sách `PendingOperations` (gồm mọi lệnh `UNKNOWN` chờ reconcile theo `G25-R03`, `G26-R05`).
  2. **Request/Response:** HMI gửi `CommandEnvelope(token, binding, expectedRevision, actorSessionId, action, payload)` → Core trả `CommandResult(receipt, updatedSnapshot, validationErrors)`.
  3. **Event/Telemetry Stream:** Core đẩy `TelemetryFrame` (tối đa `20 Hz` khi trục chạy, `2 Hz` khi `IDLE`) và thông báo đổi `snapshotRevision` / `renderSceneRevision`.
- **Heartbeat IPC riêng:** Ping mỗi `1 s`, timeout `3 s`. Mất nhịp → HMI lập tức hiện banner **`CORE_DISCONNECTED`** và khóa phát lệnh cho tới khi handshake lại thành công.

### 5.2 Bộ tính góc–độ sâu, datum, bù góc & ước lượng lực chấn (`repo-core / Pressbrake.Calculation`)
1. **Mô hình góc–độ sâu (`GAP19` & `GAP20`):**
   - Quy ước góc trong `alpha` (`0 < alpha < 180°`, phẳng = `180°`, góc quay `theta = 180 - alpha`), ghi rõ `loaded`/`unloaded` (`G19-R01`).
   - Bảng hiệu chuẩn gắn chặt khóa `(machineSetupId, materialId, materialLot, thickness_mm, dieId, punchId, datasetRevision, datasetKind)` với `datasetKind ∈ { DEMO, PHYSICAL_VERIFIED }` (`G19-R05`).
   - Tập nút `(d_i, alpha_i)` tăng nghiêm ngặt theo `d` (`d_{i+1} > d_i`), giảm nghiêm ngặt theo `alpha` (`alpha_{i+1} < alpha_i`); nội suy tuyến tính trong đoạn kín `[d_min, d_max]`, **cấm ngoại suy**.
   - **Tách `depth d` khỏi tọa độ máy `Y_i` (`G19-R02`):** $Y_i = y_{0,i} + s_i \cdot (d - d_{0,i})$ ($s_i \in \{-1, +1\}$) riêng từng phía. Thiếu datum/revision/mapping bắt buộc trả **`Y_i = null`**, không đưa `d` làm tọa độ máy.
   - **6 trạng thái kết quả chuẩn (`G19-R04`):** `NEEDS_DATA`, `NEEDS_CALIBRATION`, `INVALID`, `OUT_OF_DOMAIN`, `STALE`, `CALCULATED_SIM`.
   - MVP chạy bằng bộ `DEMO_CALIBRATION` cô lập rõ nhãn `DEMO` (thép thường 3 mm / V24) + `5` golden cases toán học; mục tiêu dung sai dự kiến cho Nhánh 2 (`GAP23`) là `±0.5°` góc và `±0.02 mm` độ sâu.
2. **Bù góc đo thực (`GAP21`) & `Step/Expand`:**
   - Công thức `G21-R02`: $\Delta d = \text{inverse}(\alpha_{\text{target}}) - \text{inverse}(\alpha_{\text{measured}})$, tiêu thụ `observationID` đúng 1 lần nguyên tử (`G21-R03`), giữ Reset/Copy đúng `PB08` (`G21-R04`).
   - **Bù 2 phía `Y1/Y2` (`G21-R05`):** 1 góc đo chỉ đề xuất bù chung; bù độc lập `Y1/Y2` yêu cầu 2 phép đo định vị và mô hình ghép trục hợp lệ (cấm suy nghiêng từ 1 góc đo hay lấy trung bình 2 góc).
   - **Bù chiều dày (`G21-R06`):** Giữ khóa `CR11` đúng baseline `C46`.
   - `Step/Expand`: Chỉ phân đoạn cung tròn đều theo bán kính trung hòa `r_n`; báo lỗi và không publish nếu vi phạm min pitch hoặc thiếu miền góc nhỏ.
3. **Ước lượng lực chấn Air Bending (`ESTIMATED_ADVISORY` — Delta D4, tuân thủ `G22-R02..R05`):**
   - Tính nội bộ theo hệ SI (`N`, `N/mm`) khớp data contract `G22`, rồi quy đổi hiển thị:
     $$F_{\text{N}} = \frac{k \cdot \sigma_u \cdot L \cdot t^2}{V}, \qquad q_{\text{N/mm}} = \frac{F_{\text{N}}}{L}, \qquad F_{\text{kN}} = \frac{F_{\text{N}}}{1000}, \qquad F_{\text{ton}} = \frac{F_{\text{kN}}}{9.80665}, \qquad q_{\text{t/m}} = \frac{F_{\text{ton}}}{L / 1000}$$
     với `strengthDefinition = "UTS_TENSILE_NOMINAL"` ($\sigma_u$ đơn vị `N/mm² = MPa`, không đánh tráo yield strength), $L, t, V$ tính bằng `mm`, $k = 1.33$.
   - Đầu vào thiếu / không hữu hạn / `≤ 0` → trả `force_N = null` (`FORCE_MISSING_INPUT` / `FORCE_INVALID_INPUT`) **độc lập hoàn toàn**, không làm lỗi góc–độ sâu (`G22-R05`).
   - Ngoài miền $6 \le V/t \le 12$ bật **`FORCE_DOMAIN_WARNING`**; tải lệch tâm / tool chia đoạn bật **`FORCE_ECCENTRIC_OR_SEGMENTED_WARNING`** (`G22-R03`); tool chưa có `maxLoad_t_per_m` giữ **`TOOL_LIMIT_UNKNOWN`** (`null`). So $F_{\text{ton}}$ với định mức máy (`6T` profile `Y`, `12T` profile `Y1–Y2`). Mọi nơi hiển thị kèm nhãn **`ESTIMATED_ADVISORY`**.
   - **Crowning (`G22-R04`):** Giữ **`crowning = null (NOT_APPLICABLE)`** cho máy chấn điện servo `<6T–12T`.

### 5.3 Mô phỏng 2D/3D Cấp 1 (`Simulation.Geometry` trong `repo-core` → `Renderer` trong `repo-hmi`)
- **Bảo vệ IP hình học:** `repo-core / Pressbrake.Simulation.Geometry` tính toàn bộ đa giác mặt cắt 2D, lưới đùn 3D (*extrusion*) chày/cối/phôi/cữ `Z1–Z2` và phát hiện va chạm 2D, rồi đóng gói thành `RenderSceneDto` gửi qua IPC. `repo-hmi` chỉ vẽ `RenderSceneDto` (không nắm thuật toán hình học).
- **Vị trí UI & Bảo toàn `PB01-B03`:** Gắn vào vùng preview chuyên biệt / overlay toàn màn hình có nút 2D↔3D và nút Đóng trả đúng caller context (`G18-R04`), giữ nguyên bố cục nút đã duyệt của `PB01-B03` (ghi intentional delta D2).
- **Giới hạn va chạm (`SIM_2D_COLLISION_ADVISORY`):** Chỉ kiểm tra va chạm mặt cắt 2D tĩnh/nội suy (phôi vs chày, dầm trên, cối V, bàn cối, ngón cữ `X/R`); chưa gồm va chạm 3D theo trục `Z`, trạm chia đoạn hay biến dạng đàn hồi thực.
- **Vẽ On-Demand & Fallback GPU:** Chỉ vẽ lại khi `renderSceneRevision` đổi, người dùng xoay/zoom camera, hoặc trục đang di chuyển (tối đa `20–30 Hz`). Môi trường thiếu OpenGL context tự hạ sạch sang **2D-only** có cảnh báo thay vì crash.

### 5.4 Data Flywheel từ ngày 1 (`bend_observations` trong `repo-core / Pressbrake.Storage.Sqlite` — Delta D6)
- Bảng phụ **`bend_observations` (append-only, bất biến, tách biệt khỏi bảng Part/Program):** ghi có cấu trúc mọi lần chấn & nhập đo góc/bù góc:
  - Định danh & nguồn: `observation_id` (UUID), `recorded_utc`, `machine_id`, `machine_profile` (`Y` | `Y1Y2`), `origin` (`SIM_DEMO` | `PHYSICAL_MEASURED`), `schema_version`.
  - Ngữ cảnh công nghệ: `material_id`, `material_grade`, `material_lot`, `strength_uts_mpa`, `thickness_mm`, `bend_length_mm`, `punch_id/radius/angle`, `die_id/v_mm/radius/angle`, `bend_speed_mm_s`, `dwell_ms`.
  - Lệnh, đo thực & can thiệp: `target_angle_unloaded_deg`, `model_id`, `dataset_id/revision`, `nominal_depth_mm`, `applied_correction_mm`, `applied_depth_mm`, `predicted_force_n`, `measured_angle_unloaded_deg`, `measured_location` (`CENTER` | `LEFT_Y1` | `RIGHT_Y2`), `computed_delta_d_mm`, `springback_error_deg`, `outcome_status` (`APPLIED` | `REJECTED` | `SCRAPPED` | `OK`).
- **Quy tắc cách ly dữ liệu:** Bản ghi `SIM_DEMO` **tuyệt đối không bao giờ trộn vào** tập hiệu chuẩn `PHYSICAL_VERIFIED` (`G19-R05`, `G20-R03`). Chỉ vai trò `Service` được xuất JSONL đã lọc (`PB_FLYWHEEL/1`, 0 PII, 0 thông tin đăng nhập, 0 đường dẫn host) để phục vụ tự hiệu chuẩn và AI dự đoán springback về sau.

---

## 6. Xử lý lỗi, Bảo mật, Chính sách mở & Kỷ luật 24/7

### 6.1 Tính nguyên tử SQLite & Khôi phục sau lỗi
- SQLite bật `PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000;`.
- Mọi thao tác ghi đồng thời `objects`, `operations`, `audit` (và `bend_observations` khi có sự kiện đo/chấn) trong **1 transaction `BEGIN IMMEDIATE`**.
- **CAS & Idempotency:** Sai `expectedRevision` → `Conflict` (giữ bản cũ); trùng `token` + cùng `requestDigest` → trả `Receipt` đã lưu; trùng `token` + khác `requestDigest` → `Rejected`.
- **`UNKNOWN` reconcile:** Timeout chuyển lệnh sang `UNKNOWN`, khóa retry/discard mù tới khi `Inspect(token)` từ `Pressbrake.Core` đối soát rõ `Committed`/`NotCommitted`.
- **Schema Migration:** Tạo bản sao toàn vẹn trước khi nâng cấp; lỗi migration mở lại kho cũ chỉ đọc và không xóa journal.

### 6.2 Bảo mật Dual-LAN, Mount USB/SMB & DXF Parser (`USR-05`)
- **Dual-LAN trên Ubuntu IPC:** `LAN 1 (eth0 — Motion-only, 192.168.5.10/24)` cắm thẳng `SMC606`, `net.ipv4.ip_forward=0`, `ufw` chỉ mở Modbus TCP tới đúng IP controller; `LAN 2 (eth1 — Factory/Office LAN)` chỉ mở cho SMB Transfer/Backup.
- **Mount OS không cần `root` trong C# & sạch bản quyền:**
  - **SMB:** `systemd-mount` CIFS vào `/mnt/pressbrake-smb` dùng `credentials=/etc/pressbrake/smb.cred` (`0600`), cờ `noexec,nosuid,nodev,_netdev,x-systemd.automount,x-systemd.idle-timeout=60,soft,timeo=50`.
  - **USB:** `udev`/`udisks2` tự mount chỉ dữ liệu (`noexec,nosuid,nodev`) vào `/media/pressbrake-usb/*`.
  - **`FileTransferService` (`repo-core`):** Chỉ đọc/ghi qua 3 vùng cô lập (`/var/lib/pressbrake`, `/media/pressbrake-usb/*`, `/mnt/pressbrake-smb`, hoặc thư mục mock khi dev Windows); **cấm gọi `sudo`/`mount` từ C#**, áp dụng **I/O timeout riêng** (đứt `LAN 2` không treo `Core`), kiểm chuẩn `realpath` chống path-traversal/symlink escape, whitelist phần mở rộng (`.pbpart.json`, `.pblib.json`, `.pbcfg.json`, `.dxf`), giới hạn `10 MB`/file và đi qua staging trước khi commit.
- **DXF Parser (`DxfProfileImporter` trong `repo-core`):** Tự viết parser ASCII DXF 2D subset (`HEADER $INSUNITS`, `LINE`, `ARC`, `LWPOLYLINE`) thuần C# (0 dependency ngoài, 0 rủi ro LGPL/GPL).

### 6.3 Phân quyền (`USR-06`), First-Boot PIN, `MachineProfile`, `PARAMETERS-QUIT` & Open Items
- **3 vai trò (`USR-06`):** `Operator` (mặc định, 0 PIN), `Setup` (PIN 4–8 số + tự khóa sau `10 phút` nhàn rỗi mặc định), `Service` (PIN hash `PBKDF2-SHA256` kèm salt trong SQLite + khe khóa vật lý/USB key; mọi thao tác đặc quyền & đăng nhập sai ghi audit ledger không có API xóa).
- **First-Boot Provisioning PIN:** DB sản xuất trống bắt buộc đặt PIN `Setup`/`Service` lần đầu; cấm hardcode PIN mặc định tĩnh hay mật khẩu hãng trong bản release (môi trường test tự động dùng cờ tường minh `DEV_SEED_ONLY`).
- **Đổi `MachineProfile` (`Y` ↔ `Y1–Y2`):** Chỉ `Service` khi `STOPPED` và không có operation mở; tăng `profileRevision` và làm mất hiệu lực `Ready`/snapshot cũ (`G18-R03`).
- **`PARAMETERS-QUIT` (`C45`):** `Parameters` thật giữ `NO_SCHEMA`/khóa chỉnh sửa (chỉ chạy 3 field `DEMO_EDITOR/1` thử hợp đồng); `Quit` (`HMI_CLOSE`) chạy đúng chuỗi 2 pha `CLOSED_SIM` (không tắt OS, không kill `Core` khi còn `UNKNOWN`).
- **Open Items `C46`:** Tuân thủ [PB01-B03/SPEC.md](../../approved/PB01/B03/SPEC.md) (`A08/A09` chooser `AUTO/SEMI`, `NI10` Screen Cleaning `10 s` monotonic chỉ khóa cảm ứng UI); `PB11-P4` (`allownew = true` cho `Setup/Service`, `allowdefault = false`); các nút OEM chưa có sơ đồ tủ điện (`F1–F4`, `Up`, `Page More`, `Finger Catalogue`, `PB10` 24V/Analog) giữ khóa kèm giải thích.

### 6.4 Kỷ luật vận hành 24/7 trên Ubuntu Linux
- **Avalonia / Skia / OpenGL:** `SkiaOptions { MaxGpuResourceSizeBytes = 128 * 1024 * 1024 }`; cấm blur/shadow nặng; giải phóng sạch `IDisposable` cho ViewModel/binding/OpenGL buffer khi đổi màn hình.
- **`systemd`:** Hai unit độc lập (`pressbrake-core.service`, `pressbrake-hmi.service`), `Restart=on-failure`, log xoay vòng giới hạn dung lượng, ghi định kỳ `RSS RAM` / `GC heap` mỗi giờ; tách nhị phân thực thi (sẵn sàng read-only/overlayfs) với `/var/lib/pressbrake`.

---

## 7. Quản trị Chống Nợ Kỹ Thuật & Cơ chế Vận hành Batch Dài (`Antigravity V4` — Delta D6)

### 7.1 Mô hình 2 tầng: Outcome Batch Dài (Macro) + Review Unit nhỏ (Micro)
Để triển khai theo tiến độ **milestone/batch dài** mà không bắt chủ dự án duyệt lắt nhắt từng micro-task, đồng thời **không bị phình technical debt hay lạc roadmap**:

1. **Tầng Người dùng — `Outcome Batch Grant` (Macro):**
   - Lộ trình điều phối bám theo **Outcome Milestones (`B0 → B3`)** với kết quả vận hành quan sát được và exit criteria rõ ràng, không duyệt từng micro-task lẻ.
   - Chủ dự án duyệt **1 lần cho cả Batch hữu hạn** (`3–8` units liên tiếp) theo mẫu Grant chuẩn gồm: `Batch ID`, `Goal`, `Roadmap Outcome`, danh sách `Unit ID` & thứ tự phụ thuộc, `Repo / Branch / Base HEAD`, `Files/Folder Allowed`, `Scope OUT`, `Done Criteria`, `Risk Tier` từng unit (`R1/R2/R3`) và cờ `local_commit`.
   - Khi Grant đã duyệt, agent tự chạy xuyên suốt từ Unit 1 đến Unit N (tự lập `docs/plans/<UNIT>.md`, tự code, tự test, tự chạy gate, tự gọi subagent review, tự sửa lỗi trong scope, tự commit cục bộ nối tiếp trên `HEAD` vừa pass) mà **không dừng hỏi lại từng bước nhỏ**.
2. **Tầng Nội bộ bên trong Batch — `Review Unit` chặt chẽ (Micro):**
   - Mỗi unit trong Batch vẫn giữ **tách riêng Feature và Refactor**, **trần product diff `≤ 800` dòng thêm+xóa**, mục tiêu `2–6` file và **ưu tiên mỗi unit chỉ sửa 1 repo** (đi theo chiều phụ thuộc `contracts → hardware/core → hmi`) trên **isolated git worktree/branch** để không bao giờ tạo commit đa repo dở dang.
   - Hết mỗi unit đạt chuẩn: commit cục bộ đích danh file (cấm `git add .`) + ghi `docs/plans/<UNIT>-checkpoint.md` rồi tự chuyển ngay sang unit kế tiếp.
3. **Cổng dừng theo ngoại lệ (*Stop-on-Exception*) & Bàn giao 1 lần cuối Batch:**
   - **Tự xử lý & đi tiếp:** Lỗi compile/test, finding `BLOCKER/MAJOR/MINOR` từ subagent review nằm trong scope.
   - **Dừng ngay báo chủ dự án:** Cần sửa file ngoài `Files Allowed`, diff unit vượt `800` dòng không tách được trong grant, đụng file quản trị niêm phong / `ADR` đã `Accepted`, hoặc cần quyền cài tool / chạy phần cứng thật.
   - **Tách `Local Commit` khỏi `Human Safety Review & Merge` (`R3`):** Unit `R3` vẫn chạy đủ 4 nhóm test safety + subagent review + **commit cục bộ trên nhánh cô lập** gắn cờ `COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW` để cả Batch chạy thông mạch; chỉ merge vào `main` hoặc nối máy thật sau khi con người kiểm duyệt cuối đợt.
   - **Bàn giao cuối Batch:** Trình **1 báo cáo tổng hợp duy nhất** (chuỗi commit, bằng chứng `gate_local --strict`, kết quả `brand-spec-reviewer`/`brand-code-reviewer`, nợ mới ghi nhận và danh sách nhánh `R3` chờ duyệt merge), cập nhật đồng bộ `CURRENT_STATE.md` và `DEBT.md`.

### 7.2 6 Chốt chặn Chống Nợ Kỹ Thuật Bắt Buộc
1. **Niêm phong luật gốc bằng SHA-256 (`scripts/lock_rules.py` → `.audit/protected_checksums.sha256`):**
   - `docs/approved/` (`5.675` file) tiếp tục do `docs/tools/verify_approvals.py` bảo vệ bất biến.
   - Bổ sung niêm phong các file quản trị cốt lõi (`AGENTS.md`, `docs/APPROVALS.md`, spec kiến trúc đã chốt, `scripts/gate_local.*`, `scripts/lock_rules.py` và các `ADR` đã `Accepted`). Mọi thay đổi file niêm phong phải tách thành task governance riêng được chủ dự án duyệt, sao lưu manifest cũ rồi reseal.
2. **Sổ nợ `DEBT.md` & Trạng thái bằng chứng `CURRENT_STATE.md`:**
   - Lỗi/thiếu phát hiện ngoài Scope Fence hiện tại **ghi ngay vào `DEBT.md`** (`PB-DEBT-01...`), cấm sửa lan man; không dùng ghi nợ để né lỗi safety hoặc hard gate.
   - Tiến độ thực tế bám theo bằng chứng test/build/commit trong `CURRENT_STATE.md` (đồng bộ cùng `docs/PROJECT_STATUS.md`).
3. **Accepted ADR bất biến (`docs/decisions/ADR-*.md`):** Khởi tạo bộ ADR gốc ở `Batch B0` (`ADR-001` 5-Repo & IP Protection, `ADR-002` Ubuntu + Avalonia 2-Process, `ADR-003` Local IPC & Lease, `ADR-004` SMC606 Modbus/BASIC Boundary, `ADR-005` SQLite Atomic CAS & Data Flywheel). Quyết định đã `Accepted` không sửa lén — chỉ thay thế bằng ADR mới có `Supersedes`.
4. **Kỷ luật Git an toàn:** Chỉ thực thi trên nhánh/worktree cô lập; cấm xóa file, `git reset --hard`, `git clean`, `amend`, `force`, `push`, `merge` khi chưa có phê duyệt tường minh.
5. **Phân tầng rủi ro `R1 / R2 / R3` & Soát chéo độc lập:**
   - **`R1`** (tài liệu, checkpoint, layout tĩnh không motion/auth): kiểm chứng liên quan + self-review.
   - **`R2`** (contracts, bộ tính, hình học 2D/3D, SQLite, Transfer/DXF, packaging/IP leak tests): plan + TDD tests + `gate_local --strict` PASS + **soát chéo read-only bằng `brand-spec-reviewer` và `brand-code-reviewer`** (giải quyết hết `BLOCKER`/`MAJOR` trước commit).
   - **`R3`** (an toàn, phân quyền/PIN, `MachineProfile`/datum/`Y1–Y2` contracts, `repo-hardware` live, governance): đủ `R2` + **4 nhóm test safety** (Unit / Property / Fuzz / Timing-Resource) + **bắt buộc human safety review** trước merge hoặc chạy phần cứng.
6. **Cổng kiểm tự động `scripts/gate_local.ps1` (Windows) & `scripts/gate_local.sh` (Ubuntu) với cờ `--strict`:**
   - (1) `verify_approvals.py` (`29/29` PASS) + (2) checksum file quản trị niêm phong PASS + (3) quét ranh giới tĩnh (`repo-hmi` không tham chiếu `repo-core`/`repo-hardware`; `Pressbrake.Transport.Fake` có `0` `System.Net.Sockets`/`SerialPort`/`DllImport`/`Process.Start`; `FileTransferService` có `0` lời gọi `sudo`/`mount`; NuGet chỉ `MIT/Apache-2.0/BSD`) + (4) `dotnet build -c Release` (0 warning) & `100%` `dotnet test` PASS + (5) kiểm chứng **standalone consumer build** của `repo-hmi` & `repo-hardware` không cần `repo-core`, và **`0 source/path leaks`** trên binary xuất xưởng của `repo-core`.

---

## 8. Lộ trình 4 Outcome Batch Dài (`B0 → B1 → B2 → B3`) & Cổng Nghiệm thu

Toàn bộ Nhánh 1 (Offline HMI MVP, tương ứng `M0 → M3`) được tổ chức thành **4 Outcome Batch Dài** (mỗi Batch chỉ duyệt Grant 1 lần, bên trong tự chia thành các Review Unit ≤ 800 dòng):

### `Batch B0` (`M0`) — Nền tảng 5 Repo, Governance V4 & `repo-contracts v1.0`
- **Các Review Unit nối tiếp dự kiến:** `B0-U1` (xin duyệt cài `Git` + `.NET 10 SDK`, khởi tạo 5 repo Git độc lập giữ nguyên `docs/approved/`, cập nhật [PROJECT_LOCATION.md](../../PROJECT_LOCATION.md)) → `B0-U2` (lập `DEBT.md`, `CURRENT_STATE.md`, `ADR-001..005`, `scripts/lock_rules.py`, `scripts/gate_local.ps1/.sh` và niêm phong governance) → `B0-U3` (hoàn thiện **`repo-contracts v1.0.0`** + pack `Pressbrake.Contracts.1.0.0.nupkg` + round-trip & negative version tests `fail-closed`) → `B0-U4` (skeleton `repo-core`/`repo-hmi`/`repo-hardware` tiêu thụ NuGet độc lập + chạy `gate_local --strict` lần đầu).
- **Exit Criteria `B0`:** `5/5` repo sạch; `verify_approvals.py` `29/29` PASS; governance niêm phong SHA-256 PASS; `Pressbrake.Contracts.1.0.0.nupkg` pass negative version tests và chứng minh consumer build độc lập không cần `repo-core`.

### `Batch B1` (`M1-Backend`) — Lõi `repo-core`, `FakeTransport` & `Simulation.Geometry`
- **Các Review Unit nối tiếp dự kiến:** `B1-U1` (`repo-hardware`: `Pressbrake.Transport.Fake` mô phỏng `SMC606` — `CMD_SEQ/ACK_SEQ`, `BOOT_COUNTER`, 6 encoder, heartbeat timeout, lệch `Y1–Y2`, bàn đạp; 0 socket/serial/DLL) → `B1-U2` (`repo-core`: `Pressbrake.Domain` immutable snapshots & revision rules) → `B1-U3` (`repo-core`: `Pressbrake.Calculation` — 5 golden cases + `DEMO_CALIBRATION` + datum `Y_i` + lực chấn `ESTIMATED_ADVISORY` + `Step/Expand`) → `B1-U4` (`repo-core`: `Pressbrake.Simulation.Geometry` 2D/3D + kiểm va chạm đa giác `SIM_2D_COLLISION_ADVISORY`) → `B1-U5` (`repo-core`: `Pressbrake.Storage.Sqlite` — atomic CAS + audit + bảng `bend_observations` Data Flywheel + crash test) → `B1-U6` (`repo-core`: `Pressbrake.Application` cốt lõi + `Pressbrake.Core` Local IPC Version Negotiation/Lease/Handshake/Heartbeat + kiểm chứng **`0 source/path leaks`** trên binary xuất xưởng).
- **Exit Criteria `B1`:** `gate_local --strict` PASS; toàn bộ TDD `xUnit` của `repo-hardware` & `repo-core` PASS; `repo-core` binary `0 path leaks`; mọi unit `R3` gắn cờ `PENDING_HUMAN_SAFETY_REVIEW`.

### `Batch B2` (`M1-UI`) — Cụm HMI Vận hành Cốt lõi (`13` baseline) + Renderer 2D/3D & Tích hợp M1
- **Các Review Unit nối tiếp dự kiến:** `B2-U1` (`repo-hmi`: `Pressbrake.IpcMockServer` + Local IPC Client + Shell `1280×800` VI/EN + Custom Touch Keypad) → `B2-U2..U4` (`repo-hmi`: dựng đủ **13 baseline vận hành cốt lõi** `PB01`, `PB02`, `PB02-PART-MENU`, `PB03`, `PB04`, `PB05`, `PB06`, `PB07`, `PB07-CUSTOM`, `PB08`, `PB09`, `PB10`, `PB12` + Avalonia headless tests) → `B2-U5` (`repo-hmi`: lớp vẽ `Skia 2D` & `OpenGlControlBase` + `Silk.NET.OpenGL 3D` on-demand vẽ `RenderSceneDto`, GPU cache cap `128 MB`, fallback 2D-only) → `B2-U6` (kiểm thử tích hợp end-to-end `Pressbrake.Hmi.Avalonia` ↔ `Pressbrake.Core` `--transport=fake`).
- **Exit Criteria `B2`:** Chứng minh `repo-hmi` build & test độc lập 100% **không cần `repo-core` lẫn `repo-hardware`**; chạy trọn vòng tích hợp tạo Part → chọn tool/material → mô phỏng 2D/3D + lực/va chạm → chạy `FakeTransport` → đo góc & bù góc (ghi `bend_observations` nhãn `SIM_DEMO`) → đóng/mở lại giữ nguyên SQLite; `gate_local --strict` PASS.

### `Batch B3` (`M2 + M3`) — Đủ `28` Baseline Hệ thống/Dịch vụ, Transfer/SMB/DXF, Offline Acceptance & Soak Test Ubuntu
- **Các Review Unit nối tiếp dự kiến:** `B3-U1` (`repo-core`: `FileTransferService` Local/USB/SMB mount cô lập có I/O timeout & kiểm `realpath` + pure C# `DxfProfileImporter`) → `B3-U2` (`repo-core`: `AuthService` 3 vai trò + First-Boot PIN Provisioning + `EventCursorService` + `PARAMETERS-QUIT` `NO_SCHEMA` / 2-phase `CLOSED_SIM` + `MachineProfile`) → `B3-U3..U5` (`repo-hmi`: dựng đủ **15 baseline hệ thống & dịch vụ còn lại** `NAV-MENU`, `PB11`, `PB11-P1`, `PB11-P2`, `PB11-P3`, `PB11-P4`, `PB11-P5`, `PB11-P6`, `PB11-CLOCK`, `TRANSFER`, `BACKUP-RESTORE`, `INFORMATION`, `STATISTICS`, `SERVICE-LOGS`, `PARAMETERS-QUIT` — đủ `13 + 15 = 28` baseline UI/Service + `GAP18-42-BATCH-B01` = `29/29` active baselines + so ảnh baseline `C46` ghi intentional delta D2/D4) → `B3-U6` (chạy bộ **`110` ca acceptance (`AT01–60` + `DX18–42`)** trên bản publish self-contained `--transport=fake` cho `win-x64` & `linux-x64`, kiểm crash recovery SQLite & HMI restart, và chuẩn bị/chạy **Soak Test 48–72 giờ trên Ubuntu Linux**).
- **Exit Criteria `B3` (trung thực theo `G27-R05` & `G41-R03`):**
  - `gate_local --strict` PASS; **100% ca thuộc phạm vi phần mềm offline** phải **`PASS`** (`CLOSED_OFFLINE_SOFTWARE`), kèm hash build/test/artifact theo `G27-R03`.
  - Soak Test 48–72 giờ trên Ubuntu Linux (xoay vòng đủ `28` baseline UI/Service + cập nhật 2D/3D + chu trình `FakeTransport`) xác nhận `RSS RAM` và bộ nhớ GPU đi ngang, không rò rỉ.
  - Các ca phụ thuộc **dữ liệu đo vật lý `GAP23`** (`PHYSICAL_VERIFIED` holdout / machine datum thực) hoặc **panel/tủ điện thật** giữ nguyên **`NOT_RUN (blocked_by: GAP23 / physical_panel)`** — tuyệt đối không báo `110/110 PASS` gộp hay đóng sớm `GAP23`/`GAP41` sản xuất trước Nhánh 2.
  - Nhánh 2 (`GAP23`) và Nhánh 3 (`GAP42` `H0–H5`) giữ nguyên cổng tách biệt và `hardware_authorized = false`.
