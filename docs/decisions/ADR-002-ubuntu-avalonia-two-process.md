# ADR-002: Nền tảng Ubuntu Linux IPC (`x86_64`) + `.NET 10 LTS` + Avalonia UI Tách 2 Tiến trình

- **Trạng thái:** `Accepted` (bất biến; thay thế đề xuất Windows IoT / WPF trong `GAP24` mà không sửa `docs/approved/`)
- **Date:** 2026-11-22 · **Deciders:** Chủ dự án (`Spec v2.1` Delta D1 & D2)
- **Supersedes:** Đề xuất WPF/Windows-only của `docs/hmi-platform-decision.md` (giữ bản duyệt `C46` nguyên trạng lịch sử) · **Superseded by:** —

## Context
Máy chấn công nghiệp vận hành 24/7 cần độ ổn định cao, chi phí triển khai hợp lý (tránh phí bản quyền Windows IoT), hỗ trợ mô phỏng 2D/3D Cấp 1 ngay từ MVP, và giấy phép sạch cho sản phẩm thương mại mã nguồn đóng. Qua xác minh thực tế: Chromium Kiosk + WebGL có rủi ro rò rỉ VRAM/GPU 24/7; `Qt Quick 3D` & `Qt Virtual Keyboard` chỉ cấp phép GPLv3/Commercial (không có LGPLv3).

## Decision
1. **OS & Phần cứng IPC mục tiêu:** Ubuntu 24.04 LTS `x86_64` (Intel N97/N100/Core i3, RAM ≥ 8 GB, SSD công nghiệp, **2 cổng Ethernet RJ45 độc lập**, màn cảm ứng `1280×800`).
2. **Stack phần mềm:** **`.NET 10 LTS` (C#) + `Avalonia UI` (`SkiaSharp` 2D + `OpenGlControlBase`/`Silk.NET.OpenGL` 3D) + `SQLite`**, toàn bộ phụ thuộc bên thứ ba giới hạn trong giấy phép **`MIT` / `Apache-2.0` / `BSD`**.
3. **Tách 2 tiến trình (`systemd`):**
   - `pressbrake-core.service` (`Pressbrake.Core`): daemon không phụ thuộc GPU/Wayland, nắm trạng thái gốc, bộ tính, SQLite, Auth, FileTransfer và `ITransport`.
   - `pressbrake-hmi.service` (`Pressbrake.Hmi.Avalonia`): Kiosk UI native. Nếu UI crash/restart, `Pressbrake.Core` tiếp tục chạy không mất giao dịch hay heartbeat.
4. **Kỷ luật 24/7:** Cố định `SkiaOptions.MaxGpuResourceSizeBytes = 128 MB`, cấm blur/shadow nặng, vẽ 2D/3D **on-demand** (tối đa `20–30 Hz` khi trục chuyển động), tự hạ sạch về chế độ **2D-only** nếu thiếu OpenGL context, và bắt buộc vượt **Soak Test 48–72 giờ trên Ubuntu** ở `Batch B3`.

## Consequences
- **Tích cực:** Miễn phí bản quyền OS & UI thương mại, 1 ngôn ngữ C# xuyên suốt 4 repo code, dev mượt trên Windows và `dotnet publish -r linux-x64` thẳng sang Ubuntu, cách ly lỗi UI khỏi Core.
- **Đánh đổi:** Cần duy trì kỷ luật `IDisposable` cho ViewModel/OpenGL buffer và kiểm chứng thực tế trên Ubuntu IPC ở `Batch B3` (`PB-DEBT-03`).
