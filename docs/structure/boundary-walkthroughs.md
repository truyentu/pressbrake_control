# Boundary Walkthroughs — 4 Luồng Xuyên Biên giới 5 Repo (`pressbrake`)

- **Trạng thái:** `CURRENT_STRUCTURE_WALKTHROUGH`
- **Ngày cập nhật:** 2026-11-22
- **Tham chiếu:** [module-layout.md](module-layout.md) · [modules.json](modules.json) · [Spec v2.1](../superpowers/specs/2026-11-22-offline-hmi-mvp-design.md)

Mục đích: chứng minh trước khi code rằng mọi luồng nghiệp vụ chính đều đi qua **`repo-contracts`** có phiên bản, giữ **100% thuật toán & dữ liệu lõi trong `repo-core`**, và xử lý lỗi theo nguyên tắc **fail-closed**.

---

## Walkthrough 1 — Tạo Part, Tính Góc–Độ Sâu, Datum `Y_i` & Lực Chấn `ESTIMATED_ADVISORY`

```text
[repo-hmi: M-HMI-OPS (PB01/PB02/PB03)]
   │ 1. Operator/Setup nhập góc alpha=90°, L=500 mm, t=3 mm, chọn Punch/Die/Material ID
   │    → Đóng gói CommandEnvelope(token, binding, expectedRevision, action="UpdateBend") [M-CON]
   ▼ Local IPC (UDS/NamedPipe, protocolVersion=1.0)
[repo-core: M-CORE → M-APP (CommandRouter + AuthService)]
   │ 2. Xác thực role (Setup/Service) + kiểm Single Active HMI Lease + kiểm expectedRevision
   ▼
[repo-core: M-DOM → M-CALC]
   │ 3. Nạp immutable snapshots của Punch/Die/Material (không tự đổi khi thư viện sửa sau)
   │ 4. Tra bảng monotone depth↔angle (DEMO_CALIBRATION ở MVP; thiếu bảng → NEEDS_CALIBRATION)
   │ 5. Đổi datum Y_i = y0_i + s_i*(d - d0_i) (thiếu datum → Y_i = null, cấm gán d làm Y)
   │ 6. Tính lực chấn nội bộ N & N/mm (k=1.33, UTS nominal); kiểm ngưỡng 6T/12T & tool maxLoad
   │    → Gắn bắt buộc badge ESTIMATED_ADVISORY; Crowning = null (NOT_APPLICABLE)
   ▼
[repo-core: M-STOR (SQLite BEGIN IMMEDIATE)]
   │ 7. Ghi nguyên tử objects + operations(token, requestDigest) + audit trong 1 transaction
   ▼ Trả CommandResult(Receipt, StateSnapshotDto, ForceAdvisoryDto) [M-CON]
[repo-hmi: M-HMI-OPS]
   │ 8. Hiển thị kết quả từ DTO bất biến; nếu IPC timeout → giữ trạng thái UNKNOWN và chờ Inspect(token)
```

---

## Walkthrough 2 — Mô phỏng 2D/3D Cấp 1 (`RenderSceneDto`, Không Lộ Toán Hình học sang `repo-hmi`)

```text
[repo-core: M-DOM + M-GEO (Pressbrake.Simulation.Geometry)]
   │ 1. Khi snapshotRevision đổi (hoặc bước chấn được chọn), M-GEO tính thuần C#:
   │    • Đa giác mặt cắt 2D (chày, dầm trên, cối V, bàn cối, phôi từng bước, ngón cữ X/R)
   │    • Lưới đùn 3D (extrusion theo chiều dài L và vị trí ngón Z1/Z2)
   │    • Kiểm va chạm đa giác 2D tĩnh → cờ SIM_2D_COLLISION_ADVISORY + danh sách điểm chạm
   │ 2. Đóng gói thành RenderSceneDto(renderSceneRevision, polygons2D, meshes3D, collisionMarkers) [M-CON]
   ▼ Local IPC Event/Response
[repo-hmi: M-HMI-SVC (Skia 2D + OpenGL 3D Renderer)]
   │ 3. Chỉ vẽ lại (on-demand) khi renderSceneRevision đổi, người dùng xoay/zoom camera,
   │    hoặc TelemetryFrame báo trục đang chuyển động (tối đa 20–30 Hz)
   │ 4. SkiaOptions.MaxGpuResourceSizeBytes = 128 MB; nếu thiếu OpenGL context → tự hạ 2D-only
   │ 5. Đóng overlay 2D/3D → quay lại đúng caller context PB01-B03 (G18-R04)
```

---

## Walkthrough 3 — Chu trình Mô phỏng `FakeTransport`, Đo Góc, Bù Góc & Data Flywheel

```text
[repo-hmi: M-HMI-OPS (PB01/PB09/PB10)]
   │ 1. Yêu cầu chạy chu trình mô phỏng (Auto/Semi theo chooser A09) → CommandEnvelope [M-CON]
   ▼
[repo-core: M-APP → M-CORE]
   │ 2. Gửi ITransport.SendCommandAsync(CMD_SEQ) [M-CON]
   ▼
[repo-hardware: M-HW-SIM (Pressbrake.Transport.Fake — 0 socket/serial/DLL)]
   │ 3. Mô phỏng SMC606: trả ACK_SEQ + đẩy TelemetryFrame (6 encoder, BOOT_COUNTER, seq, phase)
   │    • Nếu lệch Y1–Y2 vượt ngưỡng / mất heartbeat / sai BOOT_COUNTER → phát fault/STALE fail-closed
   ▼
[repo-hmi: M-HMI-OPS (PB08 Corrections)]
   │ 4. Operator nhập góc đo thực sau nhả (measuredAngle + location) với observationID mới
   ▼
[repo-core: M-CALC → M-STOR]
   │ 5. Tính deltaD = inverse(alpha_target) - inverse(alpha_measured) (G21-R02); 1 góc đo chỉ bù chung
   │ 6. Trong cùng 1 transaction BEGIN IMMEDIATE:
   │    • Tiêu thụ observationID đúng 1 lần, lưu correction tách khỏi nominal
   │    • Append 1 bản ghi bất biến vào bảng bend_observations (origin = SIM_DEMO) — Data Flywheel
```

---

## Walkthrough 4 — Transfer Local/USB/SMB, Auth 3 Cấp, `PARAMETERS-QUIT` & Khôi phục sau Crash UI

```text
[repo-hmi: M-HMI-SVC (TRANSFER / BACKUP / PARAMETERS-QUIT)]
   │ 1. Setup/Service nhập PIN (hoặc First-Boot Provisioning) → AuthService kiểm hash PBKDF2-SHA256
   │ 2. Chọn import file từ USB (/media/pressbrake-usb/*) hoặc SMB (/mnt/pressbrake-smb trên LAN 2)
   ▼
[repo-core: M-FILE (FileTransferService + DxfProfileImporter)]
   │ 3. Kiểm realpath chống path-traversal/symlink, I/O timeout riêng (đứt LAN 2 không treo Core),
   │    copy sang staging, kiểm whitelist (.pbpart.json/.pblib.json/.pbcfg.json/.dxf) & ≤10 MB
   │ 4. Nếu là .dxf → pure C# DxfProfileImporter kiểm $INSUNITS + LINE/ARC/LWPOLYLINE
   │ 5. Preview xung đột → người dùng xác nhận → commit nguyên tử vào SQLite + audit ledger
   │
   │ 6. Kịch bản UI crash hoặc Quit (C45):
   │    • Quit chạy chuỗi 2 pha (OwnerRegistry dirty → fresh STOPPED → release lease → CLOSED_SIM)
   │    • Nếu UI crash giữa lúc có lệnh UNKNOWN: systemd mở lại HMI → Handshake gửi
   │      lastSeenBootId/lastSeenSnapshotRevision → Core trả FullStateSnapshot + PendingOperations
   │      để HMI khóa retry mù và đối soát Inspect(token) an toàn
```
