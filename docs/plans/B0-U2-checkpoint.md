# B0-U2 Checkpoint — Antigravity V4 Governance, `ADR-001..005`, `lock_rules.py` & `gate_local`

- **Trạng thái:** `COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW` (`R3` — `brand-spec-reviewer` Round-2 `PASS` 0/0/0 & `brand-code-reviewer` Round-2 `PASS` 0/0)
- **Ngày thực hiện:** 2026-11-22
- **Batch Grant:** [BATCH-B0-grant.md](BATCH-B0-grant.md) (`APPROVED_BY_USER`)
- **Risk:** `R3` (governance & SHA-256 sealing)
- **Repo / Nhánh cô lập:** `pressbrake-docs` · nhánh `b0/u2-governance-v4` (parent `a01611c7c55f62d67034e630f301aa0b9e96da49` của `b0/u1-repo-init`)

## 1. Files tạo mới trong `B0-U2` (13 files, gồm manifest R1 archive — không xóa file)
1. `DEBT.md` — Sổ nợ kỹ thuật mở (`PB-DEBT-01`..`PB-DEBT-04`, gồm ràng buộc `EXC-02`).
2. `CURRENT_STATE.md` — Trạng thái hiện hành có bằng chứng (bảng Milestone, 5 repo HEAD 40-hex, toolchain `B0-U1`).
3. `docs/decisions/ADR-001-five-repo-ip-split.md` — Accepted ADR: 5 repo độc lập, bảo vệ IP & ràng buộc kho binary `EXC-02`.
4. `docs/decisions/ADR-002-ubuntu-avalonia-two-process.md` — Accepted ADR: Ubuntu IPC `x86_64`, `.NET 10 LTS`, Avalonia 2 tiến trình, kỷ luật 24/7.
5. `docs/decisions/ADR-003-local-ipc-lease-and-versioning.md` — Accepted ADR: Local IPC UDS/NamedPipe, SemVer fail-closed, Single Lease, Heartbeat.
6. `docs/decisions/ADR-004-smc606-modbus-basic-boundary.md` — Accepted ADR: 3 tầng an toàn `ISO 12622`/`ISO 13849-1`, Dual-LAN, `systemd-mount` SMB, `SMC606` Modbus TCP + BASIC.
7. `docs/decisions/ADR-005-sqlite-cas-and-data-flywheel.md` — Accepted ADR: SQLite `WAL/FULL` atomic CAS (kèm `bend_observations` cùng `BEGIN IMMEDIATE` transaction khi có sự kiện đo/chấn) & Data Flywheel.
8. `scripts/lock_rules.py` — Niêm phong & xác minh SHA-256 cho `13` file quản trị (`^[0-9a-f]{64}$`, chặn đối số thừa, kiểm containment `.audit`/manifest trong root, tạo exclusive `'x'`).
9. `scripts/gate_local.ps1` — Cổng kiểm tự động Windows (`-Strict` / `--strict`, từ chối đối số lạ): `[1/5]` `verify_approvals.py` (`29/29`), `[2/5]` `lock_rules.py --verify` (`13/13`), `[3/5]` traceability đủ `42 GAPs / 29 baselines từ APPROVALS.md / 14 modules` + 1-pass C# string/comment tokenizer + kiểm containment `<ProjectReference>`/`<HintPath>` across `*.csproj/*.props/*.targets` + quét `packages.lock.json` chặn copyleft/GPL, `[4/5]` build/test `*.slnx/*.sln` với `-p:TreatWarningsAsErrors=true` (fail nếu có `.csproj` mà thiếu solution), `[5/5]` quét byte thô UTF-8 & UTF-16LE trên `.nupkg` & `repo-core/artifacts/publish` bằng dynamic leak needles (0 hardcode username, fail-closed khi `Pressbrake.Core` tồn tại nhưng chưa publish). *(Ghi chú: kiểm chứng standalone consumer build nằm ở `B0-U4` Step 3 theo Plan Task 4.)*
10. `scripts/gate_local.sh` — Cổng kiểm tự động Ubuntu Linux (`--strict`) đồng bộ 100% 5 bước với bản PowerShell (0 `assert`, 0 backslash trong f-string, đã kiểm `ast.parse`).
11. `.audit/protected_checksums.b0u2-r1.sha256` — Lưu trữ bản manifest R1 trước khi sửa các finding review (không xóa file).
12. `.audit/protected_checksums.sha256` — Manifest niêm phong SHA-256 `13/13` file quản trị (bản R2).
13. `docs/plans/B0-U2-checkpoint.md` — Checkpoint & raw evidence của `B0-U2`.

*(Toàn bộ 4 sibling repo giữ nguyên sạch; `docs/approved/`, `docs/APPROVALS.md`, `docs/MANUAL_GAP_TASKS.json` không đổi 1 byte.)*

## 2. Raw Verification Evidence — Round 2 (đã chạy thực tế)
```text
PYTHON_AST_PARITY_CHECK=PASS (lock_rules.py + gate_local.sh 3 blocks + gate_local.ps1 2 blocks)
ARCHIVED=.audit/protected_checksums.b0u2-r1.sha256
SEALED: C:\Users\Kamira Industries\Documents\pressbrake\.audit\protected_checksums.sha256 (13 protected files)
NEG_LOCK_EXTRA_ARG_EXIT=2
NEG_LOCK_OVERWRITE_EXIT=2
NEG_GATE_BAD_ARG_EXIT=1
=== FULL GATE_LOCAL.PS1 --STRICT ===
=== [1/5] Verify Immutable Approved Baselines ===
Approvals: PASS (29/29 active baselines, 0 errors)
=== [2/5] Verify Sealed Governance Checksums ===
Protected governance checksums: 13/13 PASS
=== [3/5] Traceability (GAP/Baseline/Module), 5-Repo Boundary & License Scan ===
Traceability (42 GAPs, 29 baselines, 14 modules) + Boundary + License: PASS (0 violations)
=== [4/5] .NET Release Build & Test Across Code Repos ===
SKIP repo-contracts (no .slnx/.sln yet)
SKIP repo-hardware (no .slnx/.sln yet)
SKIP repo-core (no .slnx/.sln yet)
SKIP repo-hmi (no .slnx/.sln yet)
Dotnet repos built & tested: 0
=== [5/5] NuGet & Core Binary Zero-Leak Audit ===
Zero-Leak Audit: PASS (scanned=0 files/entries, 0 leaks)
GATE_LOCAL_RESULT=PASS (Strict=True)
GATE_STRICT_EXIT=0
```
