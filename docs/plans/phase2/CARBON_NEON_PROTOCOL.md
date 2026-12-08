# Giao Thức Tự Động Hóa `/swarm`: `Carbon High` (Coordinator & Auditor) $\times$ `Neon xHigh` (Implementer Workers)

Tài liệu này quy định cơ chế **điều phối tự động 100% bằng công cụ Native Swarm (`swarm`, `post_message`, `read_board`, `swarm_wait`)** của Antigravity — người dùng **chỉ cần khởi động 1 lần trên `Carbon High`**, hệ thống tự gọi và ghim model `Neon xHigh` cho các worker thực thi mà không cần người dùng đổi model thủ công.

---

## 1. Kiến Trúc Tổ Đội Swarm Tự Động (`Roster & Pinning`)

Khi chủ dự án mở **Session mới**, chọn model **`Carbon High`** trên thanh chat và kích hoạt **`/swarm`**:

```mermaid
flowchart TB
    USER["Chủ dự án (Mở Session mới với model CARBON HIGH + gõ /swarm)"]
    COORD["COORDINATOR (Chạy trên CARBON HIGH)\n- Đọc Plan & tạo Work Order cho từng Unit\n- Ghi swarm/plan.json hiển thị tiến độ lên Swarm UI\n- Chờ tin nhắn qua swarm_wait, KHÔNG tự viết code dài"]

    W_IMPL["WORKER: impl-* (Ghim cứng model = NEON xHIGH)\n- Nhận brief @impl-* trên Board\n- Code TDD trong phạm vi files_allowed (<= 280 dòng/file)\n- Chạy gate_phase2.py + gate_local.ps1 -Strict = PASS\n- Commit nhánh riêng & báo cáo SHA lên Board"]

    W_AUDIT["WORKER: auditor (Ghim cứng model = CARBON HIGH)\n- Kiểm toán độc lập git diff + an toàn ISO 12622 / SMC606\n- Báo PASS hoặc danh sách BLOCKER/MAJOR lên Board"]

    USER ==>|"1 câu Prompt khởi chạy duy nhất"| COORD
    COORD ==>|"swarm(action='add', model='<neon-xhigh>', workspace='inherit')"| W_IMPL
    W_IMPL ==>|"post_message('@coordinator DONE + SHA')"| COORD
    COORD ==>|"Tự kiểm toán hoặc gọi @auditor"| W_AUDIT
    W_AUDIT ==>|"post_message('@coordinator APPROVED / FIX_NEEDED')"| COORD
    COORD -.->|"Nếu FIX_NEEDED -> post_message('@impl-*')"| W_IMPL
```

---

## 2. Năm Quy Tắc Bắt Buộc Cho `Carbon High` Coordinator Khi Chạy `/swarm`

1. **Tra cứu đúng định danh Model trước khi thêm Worker (`Dynamic Model Lookup`):**
   - Ngay lượt đầu tiên của Swarm, Coordinator gọi `swarm(action="models", all=true)` để lấy **tên ID chính xác** tương ứng với **`Neon xHigh`** (cho các worker thực thi `impl-*`) và **`Carbon High`** (cho worker kiểm toán `auditor` nếu cần). Tuyệt đối không đoán mò chuỗi tên model!
2. **BẮT BUỘC dùng `workspace: "inherit"` cho mọi Worker trong dự án này (`Tránh bẫy PB-DEBT-04`):**
   - Trong kho `pressbrake`, 4 repo code con (`repo-contracts`, `repo-hardware`, `repo-core`, `repo-hmi`) và thư mục bất biến `docs/approved/` (`5.675` file) nằm trong `.gitignore` của repo gốc `pressbrake-docs`.
   - Nếu tạo worker với `workspace: "branch"` hoặc `"share"`, bản clone mới sẽ thiếu `docs/approved/` và thiếu 4 repo con khiến `gate_local.ps1` thất bại ngay!
   - Vì vậy, **mọi lệnh `swarm(action="add", ...)` BẮT BUỘC để `workspace: "inherit"`**! Để tránh đụng độ file trên cùng workspace:
     - Hoặc chạy tuần tự từng Unit có phụ thuộc (`M0-U1` $\rightarrow$ `M1-U1` $\rightarrow$ `M1-U2`...);
     - Hoặc chỉ chạy song song 2 worker `impl-*` khi chúng chạm **2 repo hoàn toàn tách rời** (ví dụ Worker A chỉ sửa `repo-core`, Worker B chỉ sửa `repo-hmi` hoặc `plc-smc606-iec/`, và chỉ chạy `gate_local.ps1` tổng khi cả hai đã dừng ghi file).
3. **Tái sử dụng Worker thay vì `kill` và `add` liên tục:**
   - Một worker đang ở trạng thái `waiting` tốn **`0` token**! Hãy tạo 1 worker thực thi chính (ví dụ `name: "neon-impl"`, ghim `Neon xHigh`) và 1 worker kiểm toán độc lập (`name: "carbon-auditor"`, ghim `Carbon High`), rồi giao tiếp tiếp nối qua `post_message` (`@neon-impl ...`, `@carbon-auditor ...`) và ngủ chờ bằng `swarm_wait(since=...)`. Chỉ gọi `swarm(action="kill")` khi toàn bộ chiến dịch đã kết thúc hoàn toàn.
4. **Cập nhật Bảng Điều Khiển Trực Quan (`swarm_pane` Skill):**
   - Coordinator đọc skill `swarm_pane`, đặt tiêu đề bằng `swarm(action="title", ...)` và ghi file `<appDataDir>/brain/<conversation-id>/.system_generated/swarm/plan.json` để chủ dự án theo dõi trực quan các nhóm việc trên giao diện Swarm UI.
5. **Kỷ Luật Cổng Kiểm Chứng Kép & Không Nợ Kỹ Thuật:**
   - Không một Unit nào được đánh dấu `DONE` trong `docs/roadmap/phase2-milestones.json` và `CURRENT_STATE.md` nếu chưa vượt qua đồng thời:
     1. `<python> -B scripts/gate_phase2.py --unit <UNIT_ID>` (`0` lỗi Scope Fence, mọi file mới `≤ 280` dòng, `avg ≤ 115` ký tự/dòng, `0` lỗi an toàn mã PLC `.st`);
     2. `powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict` (`100%` build/test Release xanh trên cả 4 repo code, `0` rò rỉ đường dẫn, `13/13` checksums PASS, `29/29` baselines PASS);
     3. Kiểm toán `git diff` độc lập đạt **`APPROVED`**.
