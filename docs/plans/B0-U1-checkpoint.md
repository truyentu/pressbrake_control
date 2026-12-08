# B0-U1 Checkpoint — Toolchain Setup, 5 Independent Git Repos & `PROJECT_LOCATION.md`

- **Trạng thái:** `COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW` (`R3` — chủ dự án đã xác nhận 2 ngoại lệ `"đồng ý"`, 2026-11-22; `brand-spec-reviewer` Round-2 `PASS` 0/0 & `brand-code-reviewer` Round-2 `PASS` 0/0)
- **Ngày thực hiện:** 2026-11-22
- **Batch Grant:** [BATCH-B0-grant.md](BATCH-B0-grant.md) (`APPROVED_BY_USER`: `"ok,duyệt"`)
- **Risk:** `R3` (workspace & 5-repo initialization)
- **Nhánh cô lập:** `b0/u1-repo-init` (5 repos; chưa commit, chưa merge `main`, chưa push)

---

## 1. Hai Ngoại lệ Grant (`Stop-on-Exception` — đã được chủ dự án xác nhận `"đồng ý"`)

1. **Ngoại lệ #1 — Kênh cài toolchain (`BATCH-B0-grant.md` §3 & §5):**
   - `winget` không tồn tại trên máy và phiên chạy non-admin (`is_admin = false`). Thay vì `winget`, đã cài chính thức ở mức user-local (`%LOCALAPPDATA%`, không cần UAC) bằng:
     - **`.NET 10 SDK` (`10.0.404`, runtime `10.0.15`, `win-x64`):** tải từ Microsoft `https://dot.net/v1/dotnet-install.ps1` (SHA-256 script: `e8b873e18a81e5c4cd8ab69d84dac8fead291d50b3c44633cd7fddad709a13d6`) vào `%LOCALAPPDATA%\Microsoft\dotnet\`.
     - **`Git` (`2.56.1.windows.1` — `MinGit` 64-bit):** tải từ GitHub release chính thức `https://github.com/git-for-windows/git/releases/download/v2.56.1.windows.1/MinGit-2.56.1-64-bit.zip` vào `%LOCALAPPDATA%\Programs\Git\`.
   - **Bằng chứng xác thực mật mã (đã chạy độc lập):**
     - `MinGit-2.56.1-64-bit.zip` SHA-256 = `4a92850b6e917da4fd010669b614b55dccf5b0ec333a534cc4be4700dfefdafd` (**khớp từng byte** với digest trên GitHub release API).
     - `Get-AuthenticodeSignature dotnet.exe`: **`Status=Valid`** (`CN=.NET, O=Microsoft Corporation, L=Redmond, S=Washington, C=US`).
     - `Get-AuthenticodeSignature git.exe`: **`Status=Valid`** (`CN=Johannes Schindelin, O=Johannes Schindelin, L=Bruehl, C=DE`).
   - Đã nối `%LOCALAPPDATA%\Microsoft\dotnet` và `%LOCALAPPDATA%\Programs\Git\cmd` vào biến `Path` cấp User. *(Lưu ý: `MinGit` không kèm `bash.exe`; trên Windows dùng PowerShell `scripts/gate_local.ps1`.)*

2. **Ngoại lệ #2 — Root `.gitignore` loại trừ các kho nhị phân bất biến (~465 MB) so với Plan L66–79:**
   - Root `.gitignore` (20 dòng) loại trừ:
     - 4 repo con độc lập: `/repo-contracts/`, `/repo-core/`, `/repo-hmi/`, `/repo-hardware/`
     - 5 kho nhị phân/lịch sử (~465 MB): `/archives/`, `/docs/approved/`, `/docs/drafts/`, `/docs/references/`, `/docs/ui-reference/assets/` (`307` ảnh PNG, `35.34 MB`)
     - Output cục bộ & log tạm: `/.local-nuget/`, `/debug_output/`, `/debug.log`, `/logchat.md`, `__pycache__/`, `*.pyc`
   - **Ràng buộc vận hành ghi nhận rõ (sẽ đóng khung vào `ADR-001` ở `B0-U2`):** `docs/approved/` (`5.675` file) và `docs/references/` giữ nguyên bất biến trên đĩa và do `verify_approvals.py` kiểm SHA-256. Vì không track các file nhị phân nặng này trong Git của `pressbrake-docs`, **chỉ chạy `verify_approvals.py` / `gate_local` tại workspace chính `pressbrake/` (không chạy trên `git clone`/`git worktree` trần của `pressbrake-docs` khi chưa đồng bộ on-disk stores)**. Cả 4 repo code (`repo-contracts`, `repo-core`, `repo-hmi`, `repo-hardware`) vẫn hỗ trợ `git worktree` / `git clone` đầy đủ bình thường.

---

## 2. Files thay đổi trong `B0-U1`
- `pressbrake-docs`: `.gitignore` (20 dòng, mới), `docs/PROJECT_LOCATION.md` (41 dòng, append +3 dòng L39–41 giữ nguyên L1–38), `docs/plans/BATCH-B0-grant.md` & `docs/plans/BATCH-B0-grant.json` (cập nhật trạng thái `APPROVED_BY_USER` + `ratified_exceptions` `EXC-01`/`EXC-02`), `docs/plans/B0-U1-checkpoint.md` (mới).
- `repo-contracts`, `repo-core`, `repo-hmi`, `repo-hardware`: mỗi repo tạo `.gitignore` (**8 dòng**: `bin/`, `obj/`, `.vs/`, `*.user`, `*.suo`, `TestResults/`, `artifacts/`, `*.nupkg`).
- `docs/approved/` (`5.675` file), `docs/APPROVALS.md`, `docs/MANUAL_GAP_TASKS.json`: **0 byte thay đổi**.

---

## 3. Raw Verification Evidence (đã chạy thực tế)

```text
=== TOOLCHAIN ===
git version 2.56.1.windows.1
10.0.404 [C:\Users\Kamira Industries\AppData\Local\Microsoft\dotnet\sdk]

=== AUTHENTICODE & DIGEST ===
dotnet.exe -> Status=Valid | CN=.NET, O=Microsoft Corporation, L=Redmond, S=Washington, C=US
git.exe    -> Status=Valid | CN=Johannes Schindelin, O=Johannes Schindelin, L=Bruehl, C=DE
MinGit-2.56.1-64-bit.zip SHA-256 = 4a92850b6e917da4fd010669b614b55dccf5b0ec333a534cc4be4700dfefdafd (EXACT MATCH GitHub API)

=== 5 REPOS TOPLEVEL, BRANCH & STAGED DIFF ===
-- .              | TOP=C:/Users/Kamira Industries/Documents/pressbrake                | BRANCH=b0/u1-repo-init | diff-check-exit=0
-- repo-contracts | TOP=C:/Users/Kamira Industries/Documents/pressbrake/repo-contracts | BRANCH=b0/u1-repo-init | 1 file, 8(+) | diff-check-exit=0
-- repo-core      | TOP=C:/Users/Kamira Industries/Documents/pressbrake/repo-core      | BRANCH=b0/u1-repo-init | 1 file, 8(+) | diff-check-exit=0
-- repo-hmi       | TOP=C:/Users/Kamira Industries/Documents/pressbrake/repo-hmi       | BRANCH=b0/u1-repo-init | 1 file, 8(+) | diff-check-exit=0
-- repo-hardware  | TOP=C:/Users/Kamira Industries/Documents/pressbrake/repo-hardware  | BRANCH=b0/u1-repo-init | 1 file, 8(+) | diff-check-exit=0
(Root git status xác nhận 0 file của repo-contracts/repo-core/repo-hmi/repo-hardware xuất hiện.)

=== VERIFY APPROVALS (docs/tools/verify_approvals.py) ===
  "status": "PASS",
  "screens": 29,
  "errors": []
```
