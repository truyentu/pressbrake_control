# B2-U1 Checkpoint — `repo-hmi` (`Pressbrake.IpcMockServer`, `LocalIpcClient`, `1280×800` Shell & Custom Keypad `C37`)

- **Trạng thái:** `COMMITTED_LOCAL` (`R2` — hoàn thành trọn vẹn Unit **`B2-U1`** trên `repo-hmi` nhánh `e2/u1-shell-ipc`; cả `B2-U1a` và `B2-U1b` đều đạt **`PASS (0/0/0)`** tuyệt đối từ `brand-spec-reviewer` và `brand-code-reviewer`; đóng khoản nợ `PB-DEBT-05`)
- **Commit Hashes (`repo-hmi`, nhánh `e2/u1-shell-ipc`):**
  - `B2-U1a`: `00c82120a377ce02b8caa71ff8221d1d150c6ca5` (`13 files, +1238 / -14`; `783 <= 800` dòng viết tay, còn lại là `packages.lock.json`)
  - `B2-U1b`: `123faf7b2ca862ce91e00a89c71ce95ca9870d4d` (`10 files, +772`; `772 <= 800` dòng viết tay)
- **Ngày thực hiện:** 2026-11-22
- **Campaign Grant:** [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) (`APPROVED_BY_USER`: `"ok,chọn A"`)

## 1. Phạm vi Hiện thực (`B2-U1a` + `B2-U1b`)
- **Hardening `PB-DEBT-05` & Ranh giới `NO_CORE_IN_HMI`:** Thêm `<clear />` vào `<packageSourceMapping>` trong `repo-hmi/nuget.config`; nâng `Pressbrake.Contracts` lên `1.1.0`; dùng `Avalonia* 11.3.23` (MIT, `0` lỗ hổng `NU1903`), `SkiaSharp 2.88.9`, `Silk.NET.OpenGL 2.22.0`; chặn `ClientInstanceId` rỗng/whitespace trong `HmiContractAnchor` & `MockHandshakeHandler`; `0` chuỗi cấm `NO_CORE_IN_HMI`.
- **`MockIpcServer` & `LocalIpcClient` (`ADR-003`, Spec §5.1):**
  - Kênh truyền NamedPipe (`CurrentUserOnly`), Linux UDS (`0660`) và custom stream connector (`MaxFrameBytes = 4 MB`, `StrictUtf8`).
  - `LocalIpcClient`: thương lượng phiên bản hai chiều fail-closed, kiểm cửa sổ heartbeat `3s` trước khi ghi xuống wire, tự động bật `CORE_DISCONNECTED` khi đứt kênh/quá hạn nhịp tim, đóng stream ngay trên mọi ngoại lệ I/O/hủy chống lệch khung, và xác minh lease còn hiệu lực bằng `HeartbeatPing/Pong` trước khi chốt `NotCommitted` trong đối soát `InspectOperation` (`UNKNOWN`).
  - `MockIpcServer`: đồng bộ 100% quy ước dấu `AngleCorrectionDeg = Target - Measured`, tách `ApplyAngleCorrection` (`CENTER`) / `ApplyDualAngleCorrection`, kiểm kiểu số `JogAxis` (`"Y"`), sentinel `StepCount == 99`, chu trình 5 pha `G26-R04` + khóa `P13` + `SingleY` `UNMAPPED`.
- **Avalonia Kiosk Shell `1280×800` & Custom Touch Numeric/Text Keypad (`PB01-B03 / C37`, `NI01–NI10`):**
  - Cố định `1280×800`, `SkiaOptions.MaxGpuResourceSizeBytes = 128 MB`, `0` hiệu ứng blur/shadow nặng, giải phóng sạch `IDisposable` khi chuyển trang, song ngữ tức thời `VI / EN` giữ nguyên buffer & lựa chọn Copy (`G18-R03`), mặc định fail-closed `IsMachineStopped == false` khi thiếu telemetry, cổng `A09` cho `TrySetOperatingMode`, và `ReturnTicket` kiểm `InputRevision`/`PartSignature` + quét toàn dải bước sống sót gần nhất (`G18-R04`, `GF08`).
  - `TouchKeypadController` & `TouchKeypadOverlayView`: parser integer-tick `Int128` chính xác không tự làm tròn (`NI02`), `Reset` về giá trị lúc mở (`NI03`), No-op không tăng revision (`NI04`), Copy nguyên tử một lần với bộ lọc AND mặc định `Angle = ON` (`NI05–NI09`), chế độ bàn phím chữ cảm ứng `OpenText` (NFC, `Rune`, tên file portable `FM03`/`ML05`), và lớp phủ lau màn hình `NI10` `10s` monotonic có `DispatcherTimer` tự thoát & khóa `_body.IsEnabled`.

## 2. Kết quả Kiểm chứng
- **Standalone Outsource `%TEMP%` Proof:** Copy riêng `.local-nuget` + `repo-hmi` ra `%TEMP%\pb-b2u1-r2-standalone-9fd6b76be47f426cb413c15fabc11e77` (không có `repo-core`, `repo-hardware`, `repo-contracts`), chạy `dotnet restore --locked-mode` + `dotnet test -c Release --no-restore -p:TreatWarningsAsErrors=true` đạt **`11/11 PASS` (`0` warnings)**.
- **`scripts/gate_local.ps1 --strict`:** **`PASS`** (`95/95` tests across 4 repos, `11/11` trong `repo-hmi`, `29/29` baselines, `13/13` checksums, `Zero-Leak Audit: PASS` `0` leaks).
- **Dual Review:** `B2-U1a` đạt Spec `PASS (0/0/0)` & Code `PASS (0/0/0)`; `B2-U1b` đạt Spec `PASS (0/0/0)` & Code `PASS (0/0/0)`.
