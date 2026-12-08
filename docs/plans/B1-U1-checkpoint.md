# B1-U1 Checkpoint — `repo-hardware` (`Pressbrake.Transport.Fake` SMC606 Deterministic Simulator)

- **Trạng thái:** `COMMITTED_LOCAL` (`R2` — `brand-spec-reviewer` Round 2 `PASS` `0/0/0` & `brand-code-reviewer` Round 2 `PASS` `0/0/1`)
- **Commit Hash (`repo-hardware`, `e1/u1-fake-transport`):** `02ccfa6bf2ead56cf7ae52316bb8b1fa95dab3c8` (parent `main` `2af51385ead8f5603f7e65901b5271d48fe70754`)
- **Ngày thực hiện:** 2026-11-22
- **Campaign Grant:** [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) (`APPROVED_BY_USER`: `"ok,chọn A"`)

## 1. Files Staged & Committed (`7 files, +775 / -7`; `770 <= 800` dòng viết tay)
1. `repo-hardware/nuget.config` (`<clear />` trong `<packageSourceMapping>` — đóng phần `repo-hardware` của `PB-DEBT-05`)
2. `repo-hardware/src/Pressbrake.Transport.Fake/Pressbrake.Transport.Fake.csproj` (`Pressbrake.Contracts 1.1.0`, `DebugType=none`, `DebugSymbols=false`)
3. `repo-hardware/src/Pressbrake.Transport.Fake/Smc606FakeOptions.cs` (cấu hình bất biến, validate finite/positive, snapshot `MappedOptionalAxes`)
4. `repo-hardware/src/Pressbrake.Transport.Fake/Smc606FakeTransport.cs` (`ITransport` tất định theo đồng hồ ảo, Time-Step Invariance tại biên `WatchdogTimeoutMs`, FIFO cap `4096` cho `_tokenCache`, `BOOT-<n>` / `CMD_SEQ` / `ACK_SEQ`, 6 encoder tách `CommandMm` vs `EncoderMm`, chu trình 5 pha + bàn đạp 3 vị trí + E-stop, giám sát lệch `|Y1 - Y2| > 0.5 mm`, `P13` cấm jog lẻ `Y1`/`Y2`, `SimulateLinkDrop`; `0` socket/serial/DLL/`Process.Start`)
5. `repo-hardware/tests/Pressbrake.Hardware.Tests/Smc606FakeTransportTests.cs` (`8` test suites mới + `2` smoke tests cũ = `10/10` xUnit tests, bao gồm test bất biến bước thời gian, FIFO eviction và đa luồng `Task.Run`)
6. `repo-hardware/src/Pressbrake.Transport.Fake/packages.lock.json` & `repo-hardware/tests/Pressbrake.Hardware.Tests/packages.lock.json`

## 2. Kết quả Kiểm chứng (`TDD RED -> GREEN`, Standalone Proof, `gate_local.ps1 --strict` & Dual Review)
- **TDD RED (Round 1 & Round 2):** Lỗi compile `CS0246` ở Round 1 và 4 test fail đúng kỳ vọng ở Round 2 trước khi sửa `AdvanceTime` / `SessionId` / `UnmappedBackgauge`.
- **TDD GREEN:** `dotnet build -c Release -p:TreatWarningsAsErrors=true` (`0` warnings), `dotnet test -c Release` **`10/10 PASS`** (`0` `.pdb`, `0` path leaks trong `Pressbrake.Transport.Fake.dll`).
- **Standalone Consumer Build (`%TEMP%`, không có `repo-core` & `repo-contracts`):** `dotnet restore --locked-mode` + `dotnet test -c Release --no-restore -p:TreatWarningsAsErrors=true` → **`10/10 PASS`**.
- **`scripts/gate_local.ps1 --strict`:** **`PASS`** (`29/29` baselines, `13/13` checksums, `0` boundary/license violations, `4/4` code repos PASS, `0` leaks).
- **`brand-spec-reviewer` (Round 2):** **`PASS`** (`0 BLOCKER / 0 MAJOR / 0 MINOR`).
- **`brand-code-reviewer` (Round 2):** **`PASS`** (`0 BLOCKER / 0 MAJOR / 1 MINOR`).
