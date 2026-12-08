# Plan `B1-U1` — `Pressbrake.Transport.Fake` Giả lập Tất định `SMC606` (`0` Socket/Serial/DLL)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E1` (`Batch B1`)
- **Repo / Branch:** `repo-hardware` · `e1/u1-fake-transport` (từ `main` `2af51385ead8f5603f7e65901b5271d48fe70754`)
- **Risk Tier:** `R2` (Deterministic hardware transport simulator & outsource boundary isolation)
- **Diff Ceiling:** `<= 800` dòng viết tay (không tính `packages.lock.json`)

## 1. Mục tiêu & Ràng buộc Bất biến
1. Hiện thực `Smc606FakeTransport : ITransport` trong `repo-hardware/src/Pressbrake.Transport.Fake` giả lập tất định hợp đồng `SMC606` (`G26-R04`, `G28-R01..R05`, `ADR-004`):
   - Bắt tay `CMD_SEQ / ACK_SEQ` tăng nghiêm ngặt, tách `Accepted` khỏi `Completed`, từ chối replay sai thứ tự hoặc sai `BOOT_COUNTER` (`BOOT-<n>`).
   - 6 kênh encoder độc lập với vị trí lệnh (`Y1, Y2, X, R, Z1, Z2`; kênh không ánh xạ ở profile `SingleY` trả `EncoderMm = null`, `Quality = "UNMAPPED"` — null không biến thành 0).
   - Chu trình `Idle → Preparing → Positioning → Bending → Returning → Completed` gắn điều kiện bàn đạp 3 vị trí (`Released`, `ReadyMid`, `DownBend`, `EmergencyStop`), và `StopRequested → Stopped` cần bước giảm tốc có `StoppedEvidence` tách biệt.
   - Giám sát watchdog heartbeat (`DefaultWatchdogTimeoutMs = 500 ms`) và độ lệch dầm kép `|Y1 - Y2| > MaxY1Y2SkewMm` (`0.5 mm`) chốt lỗi STO an toàn.
   - Hỗ trợ giả lập đứt kết nối (`SimulateLinkDrop`) ném lỗi rõ ràng để `Core` giữ `UNKNOWN`.
2. **Hardening `PB-DEBT-05`:** Thêm `<clear />` vào `<packageSourceMapping>` trong `repo-hardware/nuget.config`; nâng tham chiếu `Pressbrake.Contracts` lên `1.1.0` và thêm `<DebugType>none</DebugType>`, `<DebugSymbols>false</DebugSymbols>`.
3. **Ranh giới tĩnh (`gate_local.ps1`):** `0` chuỗi `System.Net.Sockets`, `System.IO.Ports`, `DllImport`, `LibraryImport`, `Process.Start`, và `0` chuỗi `repo-core`, `repo-hmi`, `Pressbrake.Domain`, `Pressbrake.Calculation`, `Pressbrake.Storage.Sqlite`, `Pressbrake.Hmi.Avalonia`.
4. **0 xóa file:** Bảo toàn nguyên trạng `FakeTransportAnchor.cs` và `ContractSmokeTests.cs`.

## 2. Danh sách Files Dự kiến
- `repo-hardware/nuget.config` (`<clear />` trong `<packageSourceMapping>`)
- `repo-hardware/src/Pressbrake.Transport.Fake/Pressbrake.Transport.Fake.csproj` (`Pressbrake.Contracts 1.1.0`, `DebugType=none`, `DebugSymbols=false`)
- `repo-hardware/src/Pressbrake.Transport.Fake/Smc606FakeOptions.cs`
- `repo-hardware/src/Pressbrake.Transport.Fake/Smc606FakeTransport.cs`
- `repo-hardware/tests/Pressbrake.Hardware.Tests/Smc606FakeTransportTests.cs`
- Cập nhật `packages.lock.json` qua `dotnet restore --force-evaluate`

## 3. Tiêu chí Hoàn thành (`Done Criteria`)
- Bằng chứng TDD RED → GREEN (`100%` xUnit PASS, `0` warnings).
- Chứng minh build & test độc lập trong `%TEMP%` không có `repo-core` và `repo-contracts`.
- `scripts/gate_local.ps1 --strict` PASS + `brand-spec-reviewer` & `brand-code-reviewer` đạt `0 BLOCKER / 0 MAJOR`.
