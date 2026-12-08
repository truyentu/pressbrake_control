# Plan `B1-U6` — `Pressbrake.Application` & `Pressbrake.Core` Local IPC Daemon (`R3` + Zero-Leak Publish)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E1` (`Batch B1` — Unit đóng Milestone `E1`)
- **Repo / Branch:** `repo-core` · `e1/u6-core-ipc` (từ `e1/u5-sqlite-flywheel`)
- **Risk Tier:** **`R3`** (`COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW` — bắt buộc đủ 4 nhóm test safety: `Unit / Property / Fuzz / Timing-Resource` + `dotnet publish` đạt `0` source/path/PDB leaks)
- **Diff Ceiling:** `<= 800` dòng viết tay mỗi commit (được phép tách `B1-U6a` `Pressbrake.Application` + `B1-U6b` `Pressbrake.Core` Local IPC & Zero-Leak Publish để mỗi commit giữ gọn dưới `800` dòng)

## 1. Mục tiêu & Ràng buộc Bất biến
1. **`Pressbrake.Application` (`M-APP`):**
   - `OwnerRegistry`: quản lý owner độc lập cho `Part`, `Library`, `Calculation`, `Events`, danh sách `DirtyOwners` và đối chiếu trạng thái `UNKNOWN`.
   - `OperationJournal` & `CommandRouter`: định tuyến lệnh `CommandEnvelope` qua kiểm phiên bản giao thức, Single Active HMI Lease, kiểm `SessionBinding` (`MachineId`, `Profile`, `BootId`), đánh giá idempotency/CAS (`ReceiptEvaluator` + `Pressbrake.Storage.Sqlite`), điều phối `BendCalculationEngine` / `AngleCorrectionCalculator` / `Simulation.Geometry` / `ITransport`, và hỗ trợ `InspectOperationRequest` đối soát `UNKNOWN` (`G25-R03`, `G26-R05`).
2. **`Pressbrake.Core` (`M-CORE` — Local IPC Server & `--transport=fake` Host):**
   - Kênh truyền cục bộ (`0` cổng TCP công khai): `Named Pipe` (`pressbrake-core-ipc`, current-user ACL) trên Windows và `Unix Domain Socket` (`/run/pressbrake/core.sock`) trên Linux (`ADR-003`, Spec §5.1).
   - Khung bản tin Length-prefixed UTF-8 JSON (`MaxFrameBytes = 4 MB` — từ chối ngay frame `<= 0` hoặc `> 4 MB`).
   - Version Negotiation `fail-closed` (`ProtocolVersion.CheckCompatibility` -> `PROTOCOL_VERSION_MISMATCH`).
   - **Single Active HMI Lease:** Chỉ cấp 1 lease chủ động tại một thời điểm (kết nối thứ hai khác `clientInstanceId` khi lease cũ còn sống trong cửa sổ `HeartbeatTimeoutMs = 3000 ms` bị từ chối `ACTIVE_HMI_LEASE_HELD`; cùng `clientInstanceId` reconnect hoặc lease cũ đã hết hạn `3 s` được thu hồi sạch và cấp lease mới).
   - **Reconnect Handshake & Heartbeat (`1 s` / `3 s`):** Trả `FullStateSnapshotJson` (`FullStateSnapshotDto`) + `PendingOperations`; trả `HeartbeatPong` cho `HeartbeatPing`.
   - Chỉ cho phép chạy ở chế độ `--transport=fake` (`hardware_authorized = false` — truyền cờ live bị từ chối fail-closed!).
3. **Đủ 4 nhóm kiểm thử an toàn `R3` (`Unit / Property / Fuzz / Timing-Resource`)** & **`dotnet publish` vào `repo-core/artifacts/publish`** đạt **`0` `.pdb`, `0` `.snupkg`, `0` source/path leaks** trước khi chạy `scripts/gate_local.ps1 --strict`.
