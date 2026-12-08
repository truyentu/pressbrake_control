# Checkpoint `B3-U6` — `pressbrake-docs` & `repo-hmi` / `repo-core` (Self-Contained Bundles `win-x64` & `linux-x64`, `110` Acceptance Suite, `60.5-Min` Endurance Soak & Báo cáo Đóng Chiến dịch `CAMPAIGN-E1-E3`)

- **Campaign / Milestone / Batch:** `CAMPAIGN-E1-E3` · `E3` · `Batch B3` (`19/19` Units hoàn tất cục bộ)
- **Repos / Branches:**
  - `pressbrake-docs` · `e1-e3/campaign-progress`
  - `repo-hmi` · `e3/u6-bundles-acceptance-soak` (`376cb44` + `8f03ebb4` + Inspire Strangler UI `b746fa88`)
  - `repo-core` · `e3/u6-ipc-lease-renewal` (`b233be95`, **`R3`** — `COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW`)
- **Trạng thái:** **`DONE_LOCAL`** (`overallProductStatus = PARTIAL_OFFLINE_MVP_VERIFIED`, `full_manual_parity = false`, `hardware_authorized = false`)

---

## 1. Hạng mục Triển khai & Bản vá Hardening (`B3-U6a` + `B3-U6b`)
1. **`B3-U6a` (`repo-hmi` `376cb44e14627c5c8defc2ab248cec2082e7f791`, product diff `67 <= 800` dòng):**
   - Nâng cấp `Pressbrake.Hmi.Avalonia` thành ứng dụng thực thi Kiosk `1280×800` (`<OutputType>Exe</OutputType>`, `<DebugType>none</DebugType>`, `<DebugSymbols>false</DebugSymbols>`) hỗ trợ `--self-check`, `--pipe=`, `--socket=`, `--machine-id=`, `--lang=VI|EN`.
   - Bổ sung bộ kiểm thử đối soát tự động [OfflineProductAcceptanceSuiteTests.cs](../../repo-hmi/tests/Pressbrake.Hmi.Tests/OfflineProductAcceptanceSuiteTests.cs) (`110` ca `AT01–AT60` + `DX18A–DX42B`) và bộ kiểm thử bền bỉ [EnduranceSoakTests.cs](../../repo-hmi/tests/Pressbrake.Hmi.Tests/EnduranceSoakTests.cs).
2. **`B3-U6b` (`repo-core` `b233be9502b38a8648a5ec734fab9e968f065225` `R3` + `repo-hmi` `8f03ebb4e67472f2df4db36d9ebf83c0c603ca66`):**
   - Phát hiện ở phút thứ 20 của lần chạy soak đầu tiên lỗi **Sequential-Pipe IPC Heartbeat Starvation** khi lệnh nặng (`PBKDF2 100k` + `SQLite WAL`) chia sẻ `_ioGate` tuần tự với `PeriodicTimer` heartbeat.
   - Đã sửa triệt để theo TDD `RED -> GREEN`: bổ sung `BeginValidatedCommand` / `EndValidatedCommand` (`InFlightCount`) và `TouchActiveLease` chặt cửa sổ `3.000 ms` trong [LeaseAndOwnerRegistry.cs](../../repo-core/src/Pressbrake.Application/LeaseAndOwnerRegistry.cs) & [CoreApplicationService.cs](../../repo-core/src/Pressbrake.Application/CoreApplicationService.cs) (không bao giờ hồi sinh lease đã `ReleaseLease` ở `QuitConfirm` hay hết hạn sau `3.001 ms` im lặng), cô lập luồng `LongRunning` kèm bắt `UnobservedTaskException` trong [FileTransferService.cs](../../repo-core/src/Pressbrake.Application/FileTransferService.cs), và tách `gateCt`/`wireCt` + gia hạn `_lastPongMonoMs` trong [LocalIpcClient.cs](../../repo-hmi/src/Pressbrake.Hmi.Avalonia/Ipc/LocalIpcClient.cs).
   - Dual Review Round 2: `brand-spec-reviewer` **`PASS (0/0/0)`**; `brand-code-reviewer` **`PASS (0/0/0)`**.
3. **Mẫu cấu hình triển khai cô lập `systemd` (`Ubuntu 24.04 LTS x86_64`):**
   - Tạo bộ mẫu [docs/deploy/systemd/](../deploy/systemd/README.md) gồm `pressbrake-core.service`, `pressbrake-hmi.service`, `mnt-pressbrake-smb.mount`, `var-lib-pressbrake-zones-smb/x2dlan2.mount`, `mnt-pressbrake-smb.automount`, và `99-pressbrake-usb.rules` (`0` `sudo`/`mount.cifs`/`Process.Start` trong code C#).

---

## 2. Bằng chứng Kiểm chứng Thực tế
- **Self-Contained Release Bundles (`win-x64` & `linux-x64`):**
  - Xuất bản vào `artifacts/bundles/{win-x64,linux-x64}/{core,hmi}` (`853` file tổng cộng, `30` thành phần `Pressbrake.*` được băm SHA-256 tại [bundles-manifest.json](../../debug_output/bundles-manifest.json): **`0` `.pdb`/`.snupkg`, `0` rò rỉ đường dẫn máy chủ**).
  - Kiểm tra tự thân `DOTNET_ROOT=""`: `artifacts/bundles/win-x64/hmi/Pressbrake.Hmi.Avalonia.exe --self-check` → **`PRESSBRAKE_HMI_SELF_CHECK=OK (exit=0)`**.
- **Đối soát Trung thực `110` Ca Acceptance (`G27-R05` & `G41-R03`):**
  - Thực thi trực tiếp với `artifacts/bundles/win-x64/core/Pressbrake.Core.exe` (`--transport=fake`), xuất sổ đối soát băm SHA-256 tại [CAMPAIGN-E1-E3-acceptance-ledger.json](CAMPAIGN-E1-E3-acceptance-ledger.json) (`ledgerSha256Hex = 55611f4c8047262b15a1a2070228708931add1e57efaace82ee0af53c3c4d739`): **`79/110 CLOSED_OFFLINE`** (`59` `AT` + `20` `DX`) và **`31/110 NOT_RUN`** (`24 DEFERRED` + `3 OPEN_PHYSICAL_CALIBRATION` + `2 OPEN_TARGET_PANEL_SPIKE` + `2 SEPARATE_HARDWARE_PHASE`).
- **Endurance Memory/GC Soak Test Thực tế `60.5 Phút` (`3.631s`):**
  - Chuỗi số liệu đầy đủ tại [soak-60m-metrics.jsonl](../../debug_output/soak-60m-metrics.jsonl) (`2026-11-24T07:36:52Z → 08:37:30Z`): **`2.518` vòng lặp**, **`70.504` khung hình `1280×800`** (`28/28` màn hình, `VI/EN`, `SingleY/DualY1Y2`), **`2.518` chu kỳ chấn 5 pha**, **`2.518` bản ghi SQLite Flywheel (`SIM_DEMO`)**, **`errors = 0`**; sau thu gom GC cuối kỳ: `HMI GC Heap = 6.288 MB` (`-2.824 MB` so với mốc warmup phút 10 `9.112 MB`), `HMI WorkingSet = 135.777 MB`, `Core WorkingSet = 89.160 MB` (`+4.512 MB` so với phút 10 `84.648 MB`), `GPU Cache = 256.000 B`, `Handles` phẳng (`Core 271`, `HMI 423`).
- **Standalone Outsource Proof (`%TEMP%`):**
  - Sao chép riêng `repo-hmi` + `.local-nuget` sang `%TEMP%\pressbrake-hmi-b3u6-final-standalone-ad3d0fb2\repo-hmi` (hoàn toàn không có `repo-core` và `repo-hardware`): **`54/54` xUnit/Headless tests `PASS`**.
- **Báo cáo tổng kết toàn chiến dịch:** [CAMPAIGN-E1-E3-report.md](CAMPAIGN-E1-E3-report.md).
