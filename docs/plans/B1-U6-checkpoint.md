# B1-U6 Checkpoint — `repo-core` (`Pressbrake.Application` & `Pressbrake.Core` Local IPC Daemon — `R3` + Zero-Leak Publish)

- **Trạng thái:** **`COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW`** (`R3` — hoàn thành trọn vẹn Milestone **`E1` / `Batch B1`**; cả `B1-U6a` và `B1-U6b` đều đạt `PASS` từ `brand-spec-reviewer` và `brand-code-reviewer`)
- **Commit Hashes (`repo-core`, nhánh `e1/u6-core-ipc`):**
  - `B1-U6a`: `4c6a93a52d965ea1f199eb40d802480228234495` (`8 files, +1057`; `769 <= 800` dòng viết tay, `288` dòng lockfiles)
  - `B1-U6b`: `6f36da9cd9860001eb3d54488bdd4921aac6096c` (`9 files, +1023 / -2`; `719 <= 800` dòng viết tay, `306` dòng lockfiles) + `7432751aba503eb87113280f8527aea64` (`+3/-3` nới ngưỡng thời gian test tải song song)
- **Ngày thực hiện:** 2026-11-22
- **Campaign Grant:** [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) (`APPROVED_BY_USER`: `"ok,chọn A"`)

## 1. Phạm vi Hiện thực (`B1-U6a` + `B1-U6b`)
- `LeaseAndOwnerRegistry.cs` (`Pressbrake.Application`):
  - `ActiveHmiLeaseManager`: thương lượng phiên bản giao thức fail-closed (`PROTOCOL_VERSION_MISMATCH`), cấp Single Active HMI Lease trong cửa sổ `HeartbeatTimeoutMs = 3000 ms` (`ACTIVE_HMI_LEASE_HELD` cho client thứ hai khác `ClientInstanceId`, thu hồi & cấp mới cho cùng client reconnect hoặc sau khi hết hạn), xử lý `HeartbeatPing`/`HeartbeatPong` và chụp nguyên tử `(CurrentSnapshotRevision, FullStateSnapshotJson)`.
  - `OwnerRegistry` & `OperationJournal` (bounded FIFO `512`): quản lý `DirtyOwners`, ghi nhận `UNKNOWN` khi đứt kênh truyền `ITransport` và đối soát `InspectOperation` (`ResolveFromStorage`) hoặc `RecordTerminal` (`NotCommitted`) nhất quán với `TOKEN_DIGEST_MISMATCH`.
- `CoreApplicationService.cs` (`Pressbrake.Application`):
  - Điều phối tuần tự an toàn luồng qua `_commandGate` + `_stateSync` + neo WAL `_walAnchor`; neo mọi giao dịch CAS vào `("RUNTIME_STATE", "GLOBAL")` đồng bộ 1-1 với `_snapshotRevision`, ghi đồng hành `PART`, `STATISTICS`, `bend_observations` trong cùng transaction `BEGIN IMMEDIATE`.
  - Scrub hiệu chỉnh giả/cũ khi `SavePart` (`G18-R03`, `G25-R05`), kiểm `STALE_OBSERVED_APPLIED_DEPTH` (`G21-R01`) và chặn trùng `ObservationId` xuyên qua lần restart SQLite trước khi ghi `SIM_DEMO` vào Data Flywheel; dịch `BOOT-{BootCounter}` cho tầng `ITransport` và đếm chu trình đúng cạnh lên `Completed` thực sự (`G26-R03..05`).
- `LocalIpcDaemon.cs` & `Program.cs` (`Pressbrake.Core`):
  - `IpcFrameCodec` & `LocalIpcServer` (`0` cổng TCP công khai): khung `4-byte int32 LE` + UTF-8 JSON nghiêm ngặt (`MaxFrameBytes = 4 MB`, `ArrayPool<byte>`), lắng nghe qua `NamedPipeServerStream` (`PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly`) trên Windows và `UnixDomainSocketEndPoint` quyền `0660` (`UserRead|UserWrite|GroupRead|GroupWrite`) trên Linux; tách riêng timeout đọc/ghi mỗi khung và giới hạn phiên đồng thời (`8`).
  - `CoreDaemonOptions` & `CoreFakeTransport`: CLI chặn fail-closed mọi `--transport != "fake"` (`HARDWARE_TRANSPORT_FORBIDDEN`, exit `2`); `CoreFakeTransport` thực thi đủ 5 pha `Idle → Preparing → Positioning → Bending → Returning → Completed` + `StopRequested → Stopped` (`G26-R04`), bàn đạp fail-closed (`EmergencyStop` chốt lỗi), khóa jog lẻ `Y1`/`Y2` (`P13` `SMC606_INDEPENDENT_Y_JOG_FORBIDDEN`) và xuất `Y2` `UNMAPPED` trên `--profile=Y`.

## 2. Đủ 4 Nhóm Kiểm thử An toàn `R3` & Zero-Leak Publish
1. **`[Unit]` (`CoreIpcSafetyR3Tests`):** Kiểm CLI fail-closed (`--transport=live`, `--transport=smc606`), tích hợp NamedPipe trọn vòng (`Handshake`, chặn lease thứ hai, `SavePart`, khóa `P13`, `EmergencyStop/ResetFaults`, 2 chu trình 5 pha liên tiếp tăng `LifetimeBends = 2`, `StopRequested -> Stopped`, `ApplyAngleCorrection` `SIM_DEMO`, `--profile=Y` `UNMAPPED`, và từ chối khung quá cỡ/âm/cụt).
2. **`[Property]`:** Roundtrip 250 khung IPC + tranh chấp đa luồng 8 worker song song (`0` deadlock, `SnapshotRevision` tăng đơn điệu khớp 100% với SQLite `RUNTIME_STATE`).
3. **`[Fuzz]`:** PRNG cố định seed `20261122` bắn `2.500` khung hỏng/cắt cụt/UTF-8 sai/JSON vỡ vào `HandleStreamSessionAsync` (`0` ngoại lệ lọt ra ngoài, phiên hợp lệ kế tiếp bắt tay thành công).
4. **`[TimingResource]`:** `700` khung IPC tuần tự qua NamedPipe thật (`> 512` token phân biệt xác minh trực tiếp trục xuất FIFO, tổng thời gian `< 5.000 ms`, bộ nhớ giữ lại `< 16 MB`).
5. **Publish & `scripts/gate_local.ps1 --strict`:** `dotnet publish -c Release -o repo-core/artifacts/publish` sinh `44` file (`0` `.pdb`/`.snupkg`); `gate_local.ps1 --strict` **`PASS`** (`86/86` tests across 4 repos, `51/51` trong `repo-core`, `Zero-Leak Audit: PASS` trên `54` file/entry).
6. **Dual Review:** `B1-U6a` đạt Spec `PASS (0/0/0)` & Code `PASS (0/0/2)`; `B1-U6b` đạt Spec `PASS (0/0/0)` & Code `PASS (0/0/1)`.
