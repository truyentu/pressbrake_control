# Plan `B3-U6` — `pressbrake-docs` (Self-Contained Bundles `win-x64` & `linux-x64`, `110` Acceptance Suite, `60-Min` Endurance Soak & Báo cáo Tổng kết)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E3` (`Batch B3` — Unit đóng Chiến dịch `CAMPAIGN-E1-E3`)
- **Repo / Branch:** `pressbrake-docs` · `e1-e3/campaign-progress` (+ E2E harness trên `repo-hmi`)
- **Risk Tier:** `R2` (Release bundling, zero-leak verification, honest acceptance & 60-minute endurance soak telemetry)
- **Diff Ceiling:** `<= 800` dòng viết tay cho mọi commit code phát sinh

## 1. Mục tiêu & Ràng buộc Bất biến
1. **Đóng gói Self-Contained `--transport=fake` cho `win-x64` & `linux-x64`:**
   - Publish `Pressbrake.Core` và `Pressbrake.Hmi.Avalonia` dạng self-contained cho cả `win-x64` và `linux-x64` vào thư mục gitignored `artifacts/bundles/{win-x64,linux-x64}` (`-p:DebugType=None -p:DebugSymbols=false`, giữ nguyên `repo-core/artifacts/publish` sạch cho `gate_local.ps1`), kèm bộ file cấu hình mẫu `systemd` (`pressbrake-core.service`, `pressbrake-hmi.service`, mẫu mount cô lập) tại `docs/deploy/systemd/`.
   - Kiểm toán `0` file `.pdb`/`.snupkg` và `0` rò rỉ đường dẫn máy chủ/tên người dùng trên toàn bộ gói xuất bản, ghi nhận mã băm SHA-256.
2. **Thực thi Trung thực Bộ `110` Ca Nghiệm thu (`AT01–60` + `DX18–42` — `G27-R05` & `G41-R03`):**
   - Chạy tự động toàn bộ các ca nghiệm thu phần mềm offline đủ điều kiện với `Pressbrake.Core` (`--transport=fake`) + `Pressbrake.Hmi.Avalonia` trên đủ 28 màn hình.
   - Ghi sổ trung thực từng ca với commit SHA & bằng chứng thực thi: các ca phần mềm đạt chuẩn ghi `CLOSED_OFFLINE_SOFTWARE`; các ca đòi hỏi dữ liệu hiệu chuẩn xưởng `GAP23` hoặc tủ điện/cảm biến/bàn đạp vật lý `SMC606` giữ nguyên `NOT_RUN (blocked_by: GAP23 / physical_panel)` — **tuyệt đối không tuyên bố gian dối `110/110 PASS` hay `full_manual_parity = true`**.
3. **Endurance Memory/GC Soak Test Thực tế `60 Phút` (`>= 60` wall-clock minutes):**
   - Chạy bài kiểm thử sức bền liên tục đủ `60 phút` thực tế xoay vòng qua toàn bộ `28` màn hình (`VI/EN`, `SingleY/DualY1Y2`), cập nhật `Skia 2D`/`3D` `RenderSceneDto`, chu trình `FakeTransport` và ghi `bend_observations` SQLite Flywheel; trích xuất chuỗi mẫu `RSS RAM` (`WorkingSet64`), `GC TotalMemory` và số lượng handle mỗi phút vào `debug_output/soak-60m-metrics.jsonl` để chứng minh bộ nhớ ổn định không rò rỉ (đồng thời nêu rõ giới hạn môi trường Windows dev so với bài soak `48–72h` trên IPC Ubuntu thật trước khi xuất xưởng).
4. **Cập nhật Hồ sơ Quản trị & Báo cáo Tổng kết:**
   - Cập nhật `CURRENT_STATE.md`, `DEBT.md`, `docs/PROJECT_STATUS.md` và lập báo cáo tổng kết [CAMPAIGN-E1-E3-report.md](CAMPAIGN-E1-E3-report.md) liệt kê đầy đủ nhánh/commit của cả 5 repo, các mục `R3` gắn cờ `COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW`, bằng chứng standalone `%TEMP%`, kết quả `110` ca acceptance, biểu đồ số liệu soak `60 phút`, và chạy chốt `scripts/gate_local.ps1 --strict` đạt `PASS`.
