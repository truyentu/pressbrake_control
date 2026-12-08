# Plan `B2-U6` — `repo-hmi` (Kiểm thử Tích hợp End-to-End qua `PRESSBRAKE_CORE_BINARY` & Standalone `%TEMP%` Proof)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E2` (`Batch B2` — Unit đóng Milestone `E2`)
- **Repo / Branch:** `repo-hmi` · `e2/u6-e2e` (từ `e2/u5-render-2d3d`)
- **Risk Tier:** `R2` (Cross-process Local IPC E2E integration & strict outsource standalone proof)
- **Diff Ceiling:** `<= 800` dòng viết tay

## 1. Mục tiêu & Ràng buộc Bất biến
1. **Tuyệt đối tuân thủ `NO_CORE_IN_HMI`:** Không chứa bất kỳ chuỗi cấm nào (`repo-core`, `repo-hardware`, `Pressbrake.Domain`, v.v.) trong `repo-hmi`! Đường dẫn thực thi daemon được nhận hoàn toàn qua biến môi trường `PRESSBRAKE_CORE_BINARY`:
   - Khi `PRESSBRAKE_CORE_BINARY` được trỏ tới binary đã publish của daemon: test khởi chạy tiến trình daemon thực (`--transport=fake` + NamedPipe/UDS + file SQLite thực) và kết nối `LocalIpcClient` của `Pressbrake.Hmi.Avalonia` qua Local IPC thật!
   - Khi `PRESSBRAKE_CORE_BINARY` trống (chế độ đội outsource UI độc lập): cùng kịch bản E2E chạy mượt 100% với `Pressbrake.IpcMockServer` nội bộ!
2. **Kịch bản Tích hợp Trọn Vòng (`Spec §8 Batch B2`):**
   - Handshake nhận lease → Tạo/Lưu `Part` → Chọn `Tool / Material` → Nhận `BendCalculationDto` (`ESTIMATED_ADVISORY`) & `RenderSceneDto` (`SIM_2D_COLLISION_ADVISORY`) render 2D/3D → Chạy chu trình chấn giả lập (`SetPedal` + `StartCycle` → `Completed`, tăng bộ đếm chu trình) → Nhập góc đo & Áp bù góc (`ApplyAngleCorrection` ghi `SIM_DEMO` vào bảng `bend_observations`) → Đóng và khởi động lại daemon trên cùng file SQLite → Handshake lại xác nhận giữ nguyên toàn bộ `Part` đã bù góc, `Statistics` và `Flywheel`!
3. **Standalone Outsource Proof:** Copy riêng `repo-hmi` + `.local-nuget` ra `%TEMP%` hoàn toàn không có `repo-core` và `repo-hardware`, chạy `dotnet restore --locked-mode` + `dotnet test -c Release --no-restore -p:TreatWarningsAsErrors=true` đạt `100% PASS`.
