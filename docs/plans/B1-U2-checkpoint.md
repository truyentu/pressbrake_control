# B1-U2 Checkpoint — `repo-core` (`Pressbrake.Domain` Aggregates, Immutable Snapshots & Invalidation Laws)

- **Trạng thái:** `COMMITTED_LOCAL` (`R2` — `brand-spec-reviewer` Round 2 `PASS` `0/0/1` & `brand-code-reviewer` Round 2 `PASS` `0/0/1`)
- **Commit Hash (`repo-core`, `e1/u2-domain`):** `575390164377ee39d9f17b539f0eac107588ed73` (parent `main` `d01c56e0c08982ae2ac2c47c2971bf7f6bbd9ed9`)
- **Ngày thực hiện:** 2026-11-22
- **Campaign Grant:** [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) (`APPROVED_BY_USER`: `"ok,chọn A"`)

## 1. Files Staged & Committed (`9 files, +778 / -11`; `777 <= 800` dòng viết tay)
1. `repo-core/nuget.config` (`<clear />` trong `<packageSourceMapping>` — đóng phần `repo-core` của `PB-DEBT-05`)
2. `repo-core/src/Directory.Build.props` (kế thừa `../Directory.Build.props`, cấu hình tập trung `DebugType=none`, `DebugSymbols=false`, `ContinuousIntegrationBuild=true`, `Deterministic=true`, `PathMap`)
3. `repo-core/src/Pressbrake.Domain/Pressbrake.Domain.csproj` (`Pressbrake.Contracts 1.1.0`)
4. `repo-core/src/Pressbrake.Domain/DomainPrimitives.cs` (`DomainException`, `DomainGuard.Snapshot` dùng `ReadOnlyCollection<T>`, `RequestKey` SHA-256, `ReceiptEvaluator`, `ReturnTicket.ResolveSurvivingBendId`, `AxisDatum` bộ ba nguyên tử, `MachineProfileState` chặn `SingleY` mang `RightDatum`/`Y2`)
5. `repo-core/src/Pressbrake.Domain/LibraryAggregates.cs` (`MaterialSnapshot` & `MaterialAggregate` bảo vệ default + `CloneAsCustom`, `PunchSnapshot` & `DieSnapshot` + `CreateDxfDraft`, `ScopedToolReplaceFilter`)
6. `repo-core/src/Pressbrake.Domain/PartAggregate.cs` (`BendSnapshot` chặn `CrowningMm != null` & `CalculatedSim` rỗng, `SavedPartSnapshot` gắn `SavedProfileRevision`, `PartAggregate` tách `Saved` vs `Work`, `G18-R03` invalidation vs display-only, `ScopedToolReplacer` nguyên tử `fail-none`)
7. `repo-core/tests/Pressbrake.Domain.Tests/DomainAggregatesTests.cs` (`10` test suites mới + `2` smoke tests cũ = `12/12` xUnit tests)
8. `repo-core/src/Pressbrake.Domain/packages.lock.json` & `repo-core/tests/Pressbrake.Domain.Tests/packages.lock.json`

## 2. Kết quả Kiểm chứng (`TDD RED -> GREEN`, `gate_local.ps1 --strict` & Dual Review)
- **TDD RED (Round 1 & Round 2):** Lỗi compile `CS0246` trước khi cài đặt từng vòng.
- **TDD GREEN:** `dotnet build -c Release -p:TreatWarningsAsErrors=true` (`0` warnings), `dotnet test -c Release` **`12/12 PASS`** (`0` `.pdb`, `0` path leaks trong `Pressbrake.Domain.dll`).
- **`scripts/gate_local.ps1 --strict`:** **`PASS`** (`29/29` baselines, `13/13` checksums, `0` boundary/license violations, `4/4` code repos PASS, `0` leaks).
- **`brand-spec-reviewer` (Round 2):** **`PASS`** (`0 BLOCKER / 0 MAJOR / 1 MINOR`).
- **`brand-code-reviewer` (Round 2):** **`PASS`** (`0 BLOCKER / 0 MAJOR / 1 MINOR`).
