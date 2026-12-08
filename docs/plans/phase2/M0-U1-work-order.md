# Work Order `M0-U1` — Hợp Nhất Baseline `v0.2.0-machine-settings` & Đóng Khóa Nền Tảng Quản Trị Phase 2

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M0-U1",
  "milestone_id": "M0",
  "branch_name": "main",
  "target_repos": ["pressbrake-docs", "repo-contracts", "repo-hardware", "repo-core", "repo-hmi"],
  "files_allowed": [
    "CURRENT_STATE.md",
    "DEBT.md",
    "docs/decisions/ADR-006-smc606-iec-pulse-servo-architecture.md",
    "docs/hardware/research-3d-electric-servo-pressbrake-anatomy.md",
    "docs/simulation-handoff/*",
    "docs/roadmap/PHASE2_MASTER_ROADMAP.md",
    "docs/roadmap/phase2-milestones.json",
    "docs/plans/phase2/*",
    "scripts/gate_phase2.py"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Mục tiêu (`Goal`) & Phạm vi Cấm (`Scope OUT`)
- **Mục tiêu:** Đưa toàn bộ thành quả đã kiểm chứng xanh 100% của đợt `Machine Settings B02` (`193/193` xUnit tests PASS trên chuỗi nhánh `e6/*`) cùng bộ khung **Quản trị Phase 2 (`M0 → M5`)** hợp nhất sạch (**fast-forward merge**) vào nhánh **`main`** của cả 5 kho Git độc lập và gắn annotated tag **`v0.2.0-machine-settings`**, tạo điểm xuất phát thống nhất cho các nhánh `p2/m1-*` tiếp theo.
- **CẤM (`Scope OUT`):**
  - Tuyệt đối **KHÔNG xóa bất kỳ nhánh lịch sử `e6/*` hay file nào**.
  - Không sửa đổi bất kỳ dòng code C# nào trong `repo-contracts`, `repo-hardware`, `repo-core`, `repo-hmi` (chỉ fast-forward merge commit đã nghiệm thu trên `e6/*` vào `main` và xuất bản lại `repo-core/artifacts/publish` nếu cần cho `gate_local.ps1 -Strict`).
  - Không sửa bất kỳ file nào trong danh sách 13 file niêm phong của `scripts/lock_rules.py`.

## 2. Các Bước Thực Thi Bắt Buộc Cho `Neon xHigh`
1. Kiểm tra trạng thái sạch (`git status`) trên 4 repo code (`repo-contracts`, `repo-hardware`, `repo-core`, `repo-hmi`) đang ở các nhánh `e6/*` đã nghiệm thu.
2. Trên repo gốc `pressbrake-docs` (`.`): commit các tài liệu kiến trúc v2.0, `simulation-handoff/`, `PHASE2_MASTER_ROADMAP.md`, `phase2-milestones.json`, `CARBON_NEON_PROTOCOL.md`, `scripts/gate_phase2.py` và các Work Order khởi đầu vào nhánh `e6/smc606-iec-reference`.
3. Thực hiện **`git checkout main && git merge --ff-only <nhánh-e6>`** tuần tự trên cả 5 kho Git:
   - `repo-contracts`: merge `e6/machine-settings-contracts` $\rightarrow$ `main`
   - `repo-hardware`: merge `e6/machine-settings-fake-plc` $\rightarrow$ `main`
   - `repo-core`: merge `e6/machine-settings-core` $\rightarrow$ `main`
   - `repo-hmi`: merge `e6/machine-settings-hmi` $\rightarrow$ `main`
   - `pressbrake-docs` (`.`): merge `e6/smc606-iec-reference` $\rightarrow$ `main`
4. Gắn annotated tag **`v0.2.0-machine-settings`** trên `main` của cả 4 repo code; trên `pressbrake-docs`, cập nhật trạng thái `M0-U1 = DONE` (kèm SHA commit) trong `docs/roadmap/phase2-milestones.json` + `CURRENT_STATE.md`, commit lên `main` rồi gắn tag **`v0.2.0-machine-settings`** và báo cáo ngắn gọn ngay trong phiên chat.

## 3. Lệnh Kiểm Chứng Nghiệm Thu Bắt Buộc (`Verification Gate`)
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gate_phase2.py --unit M0-U1
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
- Cả 2 cổng phải báo **`PASS`**, `193/193` xUnit tests PASS, `git status` trên cả 5 repo sạch `100%` (`0` dirty files), và cả 5 repo đều có tag `v0.2.0-machine-settings` trên `HEAD` của `main`.
