# Plan `B2-U1` — `repo-hmi` (`Pressbrake.IpcMockServer`, `LocalIpcClient`, `1280×800` VI/EN Shell & Custom Touch Keypad `C37`)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E2` (`Batch B2`)
- **Repo / Branch:** `repo-hmi` · `e2/u1-shell-ipc` (từ `main` `9f661a9a755b59d36e47a2159c93d37b6897c9c0`)
- **Risk Tier:** `R2` (Outsource-safe HMI shell, Local IPC client/mock & custom touch keypad)
- **Diff Ceiling:** `<= 800` dòng viết tay mỗi commit (được phép tách `B2-U1a` IPC Mock/Client + `B2-U1b` Avalonia Kiosk Shell & Keypad `C37`)

## 1. Mục tiêu & Ràng buộc Bất biến
1. **Tuyệt đối tránh Bẫy `NO_CORE_IN_HMI`:** Không được xuất hiện bất kỳ chuỗi nào trong `["repo-core", "repo-hardware", "Pressbrake.Domain", "Pressbrake.Calculation", "Pressbrake.Storage.Sqlite", "Pressbrake.Simulation.Geometry", "Pressbrake.Transport.Fake"]` trong mọi file `.cs`/`.csproj`/`.props`/`.slnx` của `repo-hmi`.
2. **Hardening `PB-DEBT-05`:** Thêm `<clear />` vào `<packageSourceMapping>` trong `repo-hmi/nuget.config`; nâng `Pressbrake.Contracts` lên `1.1.0`; chặn `ClientInstanceId` rỗng/whitespace trong `MockHandshakeHandler` và `HmiContractAnchor`.
3. **`Pressbrake.IpcMockServer` & `LocalIpcClient` (`ADR-003`, Spec §5.1):**
   - Hỗ trợ cả kênh In-Process/NamedPipe/UnixDomainSocket với khung Length-prefixed UTF-8 JSON (`MaxFrameBytes = 4 MB`).
   - Handshake trả `FullStateSnapshotJson` (`FullStateSnapshotDto`) + `PendingOperations`, Single Active HMI Lease, Heartbeat `1s / 3s` (mất nhịp lập tức bật banner `CORE_DISCONNECTED` và khóa lệnh ghi), và `InspectOperation` đối soát trạng thái `UNKNOWN`.
4. **Avalonia Kiosk Shell `1280×800` Song ngữ Việt/Anh & Custom Touch Keypad (`PB01-B03 / C37`, `NI01–NI10`):**
   - Cố định khung `1280×800`, `SkiaOptions { MaxGpuResourceSizeBytes = 128 * 1024 * 1024 }`, không dùng blur/shadow nặng, quản lý sạch `IDisposable` khi chuyển trang.
   - Từ điển song ngữ `VI / EN` chuyển tức thời không làm mất raw buffer hay tăng `InputRevision` (`G18-R03`).
   - Custom Numeric/Text Touch Keypad (`NI01–NI09` `C37`): giữ raw buffer, kiểm biên số học trước Apply, Hủy trả nguyên giá trị cũ.

## 2. Tiêu chí Hoàn thành (`Done Criteria`)
- TDD RED → GREEN với Avalonia Headless xUnit tests (`100%` PASS, `0` warnings).
- Chứng minh build/test độc lập trong `%TEMP%` không có `repo-core` và `repo-hardware`.
- `scripts/gate_local.ps1 --strict` PASS + dual review `0 BLOCKER / 0 MAJOR`.
