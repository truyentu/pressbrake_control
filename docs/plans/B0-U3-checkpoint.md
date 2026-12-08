# B0-U3 Checkpoint — `repo-contracts` (`Pressbrake.Contracts v1.0.0` + NuGet + Fail-Closed Tests)

- **Trạng thái:** `COMMITTED_LOCAL` (`R2` — `brand-spec-reviewer` Round 2 `PASS` 0/0/0 & `brand-code-reviewer` Round 2 `PASS` 0/0/0; đã commit cục bộ trên `b0/u3-contracts-v1`)
- **Commit Hash (`repo-contracts`, `b0/u3-contracts-v1`):** `2f6a6a1c5ab4f50f24a75b538c2e53be35fbffb0`
- **Ngày thực hiện:** 2026-11-22
- **Batch Grant:** [BATCH-B0-grant.md](BATCH-B0-grant.md) (`APPROVED_BY_USER`)
- **Risk:** `R2` (versioned public contracts & relocatable NuGet packaging)
- **Repo / Nhánh cô lập:** `repo-contracts` · nhánh `b0/u3-contracts-v1` (parent `f11b1f5e36959320274eb3d256ba1bb2366e7860` của `b0/u1-repo-init`)

## 1. Files staged trong `B0-U3` (`repo-contracts` — `15 files, +794 <= 800`)
1. `repo-contracts/.gitignore` — bổ sung `*.snupkg` cạnh `*.nupkg`.
2. `repo-contracts/global.json` — Pin `.NET SDK 10.0.404` (`rollForward: latestPatch`).
3. `repo-contracts/Directory.Build.props` — `net10.0`, `Nullable=enable`, `TreatWarningsAsErrors=true`, `RestorePackagesWithLockFile=true`, `Deterministic=true`, `PublishTrimmed=false`.
4. `repo-contracts/Pressbrake.Contracts.slnx` — Solution `src` + `tests`.
5. `repo-contracts/src/Pressbrake.Contracts/Pressbrake.Contracts.csproj` — `Version=1.0.0`, `MIT`, `DebugType=none`, `DebugSymbols=false`, `ContinuousIntegrationBuild=true`, `PathMap`.
6. `repo-contracts/src/Pressbrake.Contracts/Protocol/ContractJson.cs` — `ContractJson.DefaultOptions` (read-only, `RespectNullableAnnotations=true`, `RespectRequiredConstructorParameters=true`), `StrictStringEnumConverter<TEnum>` (`allowIntegerValues: false`), `ContractGuard` (`RequireExact`, `RequireFinite`, `Snapshot`, `SeqEq`, `AddSeq`).
7. `repo-contracts/src/Pressbrake.Contracts/Protocol/ProtocolVersion.cs` — `ProtocolVersion(1, 0)`, `public const string MismatchRejectionCode = "PROTOCOL_VERSION_MISMATCH"`, `CheckCompatibility(ProtocolVersion?, ProtocolVersion?)` fail-closed cả khi `null` hoặc `serverVersion` không hợp lệ.
8. `repo-contracts/src/Pressbrake.Contracts/Protocol/IpcMessages.cs` — `SessionBinding`, `CommandEnvelope`, `OperationOutcome` (`Unknown = 0` fail-closed + `StrictStringEnumConverter`), `OperationReceipt`, `CommandResult` (defensive snapshot + structural equality), `HandshakeRequest` (`long? LastSeenSnapshotRevision`), `HandshakeResponse` (có `string? FullStateSnapshotJson` + defensive snapshot + structural equality), `HeartbeatPing/Pong`.
9. `repo-contracts/src/Pressbrake.Contracts/Transport/ITransport.cs` — `AxisFeedbackDto` (finite double guard), `TelemetryFrame` (defensive snapshot + structural equality), `TransportCommand`, `TransportReceipt`, `ITransport`.
10. `repo-contracts/src/Pressbrake.Contracts/Dto/PressbrakeDtos.cs` — `ForceAdvisoryDto` (enforce `RequiredBadge = "ESTIMATED_ADVISORY"` + finite guards + snapshot/equality), `Point2DDto` (finite guards), `Polygon2DDto`, `ExtrudedMesh3DDto`, `CollisionMarkerDto`, `RenderSceneDto` (enforce `RequiredCollisionBadge = "SIM_2D_COLLISION_ADVISORY"` + snapshot/equality), `FlywheelRecordDto` (`string? MeasuredLocation` + finite guards).
11. `repo-contracts/tests/Pressbrake.Contracts.Tests/{Pressbrake.Contracts.Tests.csproj, ProtocolVersionTests.cs, ContractRoundTripTests.cs}` + 2 `packages.lock.json`.
12. Artifact cục bộ (bị `.gitignore` loại trừ): `.local-nuget/Pressbrake.Contracts.1.0.0.nupkg` (`23,590 bytes`).

*(0 thuật toán trong `repo-contracts`; `pressbrake-docs`, `repo-core`, `repo-hmi`, `repo-hardware` không sửa code.)*

## 2. Raw Verification Evidence (Round 1 + Round 2 TDD RED → GREEN & `gate_local --strict`)
```text
=== ROUND 1 TDD RED ===
ContractRoundTripTests.cs(2,28): error CS0234: The type or namespace name 'Dto' does not exist in the namespace 'Pressbrake.Contracts'
ProtocolVersionTests.cs(1,28): error CS0234: The type or namespace name 'Protocol' does not exist in the namespace 'Pressbrake.Contracts'
TDD_RED_EXIT=1

=== ROUND 2 TDD RED (after adding FullStateSnapshotJson, ContractJson, MismatchRejectionCode, null/badge/enum/immutability/finite tests) ===
ContractRoundTripTests.cs(11,62): error CS0103: The name 'ContractJson' does not exist in the current context
ProtocolVersionTests.cs(27,38): error CS0117: 'ProtocolVersion' does not contain a definition for 'MismatchRejectionCode'
ContractRoundTripTests.cs(44,13): error CS1739: The best overload for 'HandshakeResponse' does not have a parameter named 'FullStateSnapshotJson'
TDD_R2_RED_EXIT=1

=== ROUND 2 TDD GREEN ===
Build succeeded. 0 Warning(s), 0 Error(s)
Passed!  - Failed: 0, Passed: 18, Skipped: 0, Total: 18, Duration: 1 s - Pressbrake.Contracts.Tests.dll (net10.0)
Successfully created package 'C:\Users\Kamira Industries\Documents\pressbrake\.local-nuget\Pressbrake.Contracts.1.0.0.nupkg'.
NUPKG_BYTES=23590

=== GATE_LOCAL.PS1 --STRICT ===
[1/5] Approvals: PASS (29/29 active baselines, 0 errors)
[2/5] Protected governance checksums: 13/13 PASS
[3/5] Traceability (42 GAPs, 29 baselines, 14 modules) + Boundary + License: PASS (0 violations)
[4/5] BUILD+TEST repo-contracts (Pressbrake.Contracts.slnx): 0 Warning(s), 0 Error(s), Passed: 18, Failed: 0, Skipped: 0
[5/5] Zero-Leak Audit: PASS (scanned=5 files/entries, 0 leaks)
GATE_LOCAL_RESULT=PASS (Strict=True)

=== GIT STAGED STATS ===
15 files changed, 794 insertions(+)
DIFF_CHECK_EXIT=0
```
