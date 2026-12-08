# Outcome Batch Grant — `Batch B0` (Outcome `E0`: Foundation 5 Repos, Governance V4 & `repo-contracts v1.0`)

- **Trạng thái:** `APPROVED_BY_USER` (`"ok,duyệt"`, 2026-11-22; đã ratify `EXC-01` & `EXC-02` với `"đồng ý"` tại [BATCH-B0-grant.json](BATCH-B0-grant.json) — đang thực thi `B0-U1 → B0-U4`)
- **Ngày trình:** 2026-11-22
- **Roadmap Outcome:** `E0` trong [milestones.json](../roadmap/milestones.json) & [execution-roadmap.md](../roadmap/execution-roadmap.md)
- **Đặc tả nguồn:** [2026-11-22-offline-hmi-mvp-design.md](../superpowers/specs/2026-11-22-offline-hmi-mvp-design.md) (`v2.1`)
- **Kế hoạch thực thi chi tiết:** [2026-11-22-offline-hmi-mvp-plan.md](2026-11-22-offline-hmi-mvp-plan.md) (Tasks 1–4)
- **JSON Grant máy đọc được:** [BATCH-B0-grant.json](BATCH-B0-grant.json)

---

## 1. Mục tiêu Batch (`Goal`)
Thiết lập trọn gói nền tảng phát triển chống nợ kỹ thuật và chống lộ source cho `pressbrake` trong **1 lần duyệt duy nhất**:
1. Cài đặt toolchain dev bắt buộc (`Git` + `.NET 10 SDK`) trên máy Windows hiện tại.
2. Khởi tạo **5 repo Git độc lập** ngay tại `C:\Users\Kamira Industries\Documents\pressbrake` mà **không thay đổi bất kỳ byte nào** trong `docs/approved/` (`5.675` file).
3. Dựng bộ Governance V4 (`DEBT.md`, `CURRENT_STATE.md`, `ADR-001..005`, `scripts/lock_rules.py`, `scripts/gate_local.ps1/.sh`, `.audit/protected_checksums.sha256`).
4. Hoàn thiện **`repo-contracts` (`Pressbrake.Contracts v1.0.0`)** + đóng gói NuGet cục bộ + test round-trip & `4` ca negative version `fail-closed` + dựng skeleton buildable cho `repo-core`, `repo-hmi`, `repo-hardware` và chứng minh `repo-hmi` / `repo-hardware` build & test độc lập **không cần `repo-core`**.

---

## 2. Danh sách Review Units trong Grant (`B0-U1 → B0-U4`)

| Unit ID | Kind | Risk | Repo đích | Nhánh cô lập dự kiến | Files Allowed / Phạm vi | Diff Cap |
|---|---|---|---|---|---|---|
| **`B0-U1`** | `INFRA` | **`R3`** | `pressbrake-docs` + 4 sibling roots | `b0/u1-repo-init` | Cài `Git` + `.NET 10 SDK` via `winget`; `.gitignore` (5 repo); khởi tạo 5 `.git`; append `docs/PROJECT_LOCATION.md`; `docs/plans/B0-U1-checkpoint.md` | ≤ 800 dòng |
| **`B0-U2`** | `GOVERNANCE` | **`R3`** | `pressbrake-docs` | `b0/u2-governance-v4` | `DEBT.md`, `CURRENT_STATE.md`, `docs/decisions/ADR-001..005.md`, `scripts/lock_rules.py`, `scripts/gate_local.ps1/.sh`, `.audit/protected_checksums.sha256`, `docs/plans/B0-U2-checkpoint.md` | ≤ 800 dòng *(trừ ADR tài liệu thuần nếu cần tách rõ)* |
| **`B0-U3`** | `FEATURE` | **`R2`** | `repo-contracts` | `b0/u3-contracts-v1` | `repo-contracts/**` (`global.json`, `Directory.Build.props`, `.slnx`, `src/Pressbrake.Contracts/**`, `tests/Pressbrake.Contracts.Tests/**`), `.local-nuget/Pressbrake.Contracts.1.0.0.nupkg`, `docs/plans/B0-U3-checkpoint.md` | ≤ 800 dòng |
| **`B0-U4`** | `INFRA` | **`R2`** | `repo-hardware`, `repo-core`, `repo-hmi` | `b0/u4-skeleton` *(mỗi repo 1 nhánh)* | Skeleton `.slnx`/`Directory.Build.props`/`nuget.config`/`global.json` + 1 smoke test/repo tiêu thụ `Pressbrake.Contracts 1.0.0`; `docs/plans/B0-U4-checkpoint.md`, `docs/plans/BATCH-B0-report.md`, cập nhật `CURRENT_STATE.md` | ≤ 800 dòng/repo |

---

## 3. Cấp quyền tường minh cần người dùng xác nhận
- **Cài đặt công cụ (Toolchain Install Approval):**
  - `winget install --id Git.Git -e --source winget`
  - `winget install --id Microsoft.DotNet.SDK.10 -e --source winget`
- **Quyền `local_commit`:** `true` (chỉ commit cục bộ trên các nhánh cô lập `b0/*` sau khi từng unit pass `gate_local --strict` + subagent review read-only `brand-spec-reviewer` & `brand-code-reviewer`).
- **Quyền `subagent review`:** Cho phép gọi 2 subagent read-only `brand-spec-reviewer` và `brand-code-reviewer` cho các unit `R2`/`R3`.

---

## 4. Phạm vi Cấm (`Scope OUT`)
- **KHÔNG** sửa, xóa, di chuyển bất kỳ file nào trong `docs/approved/` (`5.675` file) hoặc `docs/APPROVALS.md` hay `docs/MANUAL_GAP_TASKS.json`.
- **KHÔNG** code thuật toán bộ tính, SQLite, UI Avalonia hay `FakeTransport` logic đầy đủ trong `Batch B0` (thuộc `Batch B1–B3`).
- **KHÔNG** tạo kết nối mạng controller thật, không load DLL Leadshine, không đọc thư mục loại trừ `E:/DEV_CONTEXT_PROJECTs/dmc_motion/606bas/docs`.
- **KHÔNG** `git push`, `git merge` vào `main`, `git reset --hard`, `git clean`, `amend`, `force`, hoặc xóa bất kỳ file người dùng nào.

---

## 5. Cổng dừng theo ngoại lệ (*Stop-on-Exception*) & Bàn giao
- Agent tự chạy xuyên suốt **`B0-U1 → B0-U2 → B0-U3 → B0-U4`**, tự sửa lỗi compile/test/review trong phạm vi cho tới khi pass, rồi bàn giao **1 báo cáo tổng hợp cuối `Batch B0`**.
- **Dừng ngay báo anh nếu:** `winget` cài lỗi / bị chặn mạng; diff 1 unit vượt `800` dòng không tách gọn được; cần sửa file ngoài `Files Allowed`; hoặc `verify_approvals.py` báo lỗi.
- Các commit **`R3`** (`B0-U1`, `B0-U2`) được gắn cờ **`COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW`** chờ anh duyệt trước khi merge vào `main`.
