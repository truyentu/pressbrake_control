# B0-U4 Checkpoint — Buildable Skeletons (`repo-hardware`, `repo-core`, `repo-hmi`) + Standalone Outsource Consumer Proof

- **Trạng thái:** `COMMITTED_LOCAL` (`R2` — `brand-spec-reviewer` `PASS` `0/0/2` & `brand-code-reviewer` `PASS` `0/0/3`; đã commit cục bộ trên nhánh `b0/u4-skeleton` của cả 3 repo)
- **Commit Hashes (`b0/u4-skeleton`):**
  - `repo-hardware`: `2af51385ead8f5603f7e65901b5271d48fe70754`
  - `repo-core`: `d01c56e0c08982ae2ac2c47c2971bf7f6bbd9ed9`
  - `repo-hmi`: `9f661a9a755b59d36e47a2159c93d37b6897c9c0`
- **Ngày thực hiện:** 2026-11-22
- **Batch Grant:** [BATCH-B0-grant.md](BATCH-B0-grant.md) (`APPROVED_BY_USER`)
- **Risk:** `R2` (multi-repo build skeletons, NuGet-only consumption & outsource isolation proof)
- **Các repo / nhánh cô lập:**
  - `repo-hardware` · `b0/u4-skeleton` (parent `6bbfc9f4f736c4d07d09290d92d4d0d87ea64d19`)
  - `repo-core` · `b0/u4-skeleton` (parent `cbe2b1fe84019581b7e3df75aff4735a56d0e489`)
  - `repo-hmi` · `b0/u4-skeleton` (parent `70d8cc3548841c21b124d0c045b931e9242226c8`)

## 1. Files staged trong `B0-U4` (`36 files, +791 <= 800` gồm cả 7 `packages.lock.json`; `406` dòng viết tay)
- **`repo-hardware` (`11 files, +238`, hand-authored `116`, lockfiles `122`):**
  - `.gitignore` (+`*.snupkg`), `global.json` (`10.0.404`), `Directory.Build.props`, `nuget.config` (`<packageSourceMapping>` ánh xạ `Pressbrake.Contracts` độc quyền về `../.local-nuget`), `Pressbrake.Hardware.slnx`
  - `src/Pressbrake.Transport.Fake/{Pressbrake.Transport.Fake.csproj, FakeTransportAnchor.cs, packages.lock.json}` (chỉ `<PackageReference Include="Pressbrake.Contracts" Version="1.0.0" />`, 0 socket/serial/DLL/logic mô phỏng)
  - `tests/Pressbrake.Hardware.Tests/{Pressbrake.Hardware.Tests.csproj, ContractSmokeTests.cs, packages.lock.json}`
- **`repo-core` (`11 files, +243`, hand-authored `121`, lockfiles `122`):**
  - `.gitignore` (+`*.snupkg`), `global.json`, `Directory.Build.props`, `nuget.config` (`<packageSourceMapping>`), `Pressbrake.Core.slnx`
  - `src/Pressbrake.Domain/{Pressbrake.Domain.csproj, DomainContractAnchor.cs, packages.lock.json}` (`DebugType=none`, `DebugSymbols=false`, `ContinuousIntegrationBuild=true`, `PathMap`, `<PackageReference Include="Pressbrake.Contracts" Version="1.0.0" />`, 0 thuật toán nghiệp vụ/SQLite)
  - `tests/Pressbrake.Domain.Tests/{Pressbrake.Domain.Tests.csproj, ContractSmokeTests.cs, packages.lock.json}`
- **`repo-hmi` (`14 files, +310`, hand-authored `169`, lockfiles `141`):**
  - `.gitignore` (+`*.snupkg`), `global.json`, `Directory.Build.props`, `nuget.config` (`<packageSourceMapping>`), `Pressbrake.Hmi.slnx`
  - `src/Pressbrake.Hmi.Avalonia/{Pressbrake.Hmi.Avalonia.csproj, HmiContractAnchor.cs, packages.lock.json}` (`<PackageReference Include="Pressbrake.Contracts" Version="1.0.0" />`, 0 tham chiếu `repo-core`/`repo-hardware`)
  - `tools/Pressbrake.IpcMockServer/{Pressbrake.IpcMockServer.csproj, MockHandshakeHandler.cs, packages.lock.json}` (skeleton handshake mock trả `FullStateSnapshotJson` khi `1.0` hoặc fail-closed `PROTOCOL_VERSION_MISMATCH`)
  - `tests/Pressbrake.Hmi.Tests/{Pressbrake.Hmi.Tests.csproj, ContractSmokeTests.cs, packages.lock.json}`

*(0 cross-repo `<ProjectReference>` ở mọi repo; 0 thuật toán sản phẩm; 0 sửa đổi trên `docs/approved/` hay 13 file governance đã seal.)*

## 2. Raw Verification Evidence
```text
=== STANDALONE OUTSOURCE CONSUMER PROOF (isolated %TEMP%, ZERO repo-core & ZERO repo-contracts) ===
STANDALONE_hw_DIR=C:\Users\KAMIRA~1\AppData\Local\Temp\pb-b0-standalone-hw-20261122104102 core_absent=True contracts_absent=True
  dotnet restore Pressbrake.Hardware.slnx --locked-mode -> Restored 2 projects
  dotnet test Pressbrake.Hardware.slnx -c Release --no-restore -p:TreatWarningsAsErrors=true
  Passed!  - Failed: 0, Passed: 2, Skipped: 0, Total: 2, Duration: 630 ms - Pressbrake.Hardware.Tests.dll (net10.0)
STANDALONE_TEST_hw_EXIT=0

STANDALONE_hmi_R2_DIR=C:\Users\KAMIRA~1\AppData\Local\Temp\pb-b0-standalone-hmi-r2-20261122104329 core_absent=True contracts_absent=True
  dotnet restore Pressbrake.Hmi.slnx --locked-mode -> Restored 3 projects
  dotnet test Pressbrake.Hmi.slnx -c Release --no-restore -p:TreatWarningsAsErrors=true
  Passed!  - Failed: 0, Passed: 2, Skipped: 0, Total: 2, Duration: 711 ms - Pressbrake.Hmi.Tests.dll (net10.0)
STANDALONE_TEST_hmi_R2_EXIT=0

=== FULL GATE_LOCAL.PS1 --STRICT (4/4 CODE REPOS) ===
[1/5] Approvals: PASS (29/29 active baselines, 0 errors)
[2/5] Protected governance checksums: 13/13 PASS
[3/5] Traceability (42 GAPs, 29 baselines, 14 modules) + Boundary + License: PASS (0 violations)
[4/5] .NET Release Build & Test Across Code Repos:
  BUILD+TEST repo-contracts (Pressbrake.Contracts.slnx): 0 Warning(s), 0 Error(s), Passed: 18, Failed: 0, Skipped: 0
  BUILD+TEST repo-hardware  (Pressbrake.Hardware.slnx):  0 Warning(s), 0 Error(s), Passed:  2, Failed: 0, Skipped: 0
  BUILD+TEST repo-core      (Pressbrake.Core.slnx):      0 Warning(s), 0 Error(s), Passed:  2, Failed: 0, Skipped: 0
  BUILD+TEST repo-hmi       (Pressbrake.Hmi.slnx):       0 Warning(s), 0 Error(s), Passed:  2, Failed: 0, Skipped: 0
  Dotnet repos built & tested: 4
[5/5] Zero-Leak Audit: PASS (scanned=5 files/entries, 0 leaks)
GATE_LOCAL_RESULT=PASS (Strict=True)

=== BONUS BINARY ZERO-LEAK CHECK ON repo-core SKELETON DLL ===
CORE_DLL_PDB_EXISTS=False CORE_DLL_LEAKS=[]

=== GIT STAGED DIFF STATS ===
repo-hardware: 11 files changed, 238 insertions(+)  DIFF_CHECK_repo-hardware=0
repo-core:     11 files changed, 243 insertions(+)  DIFF_CHECK_repo-core=0
repo-hmi:      14 files changed, 310 insertions(+)  DIFF_CHECK_repo-hmi=0
Total staged:  36 files changed, 791 insertions(+) <= 800 (hand-authored: 406, lockfiles: 385)
```
