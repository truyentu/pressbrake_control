# ADR-001: Tách 5 Kho Git Độc lập & Ranh giới Bảo vệ IP (Outsource-Safe)

- **Trạng thái:** `Accepted` (bất biến; thay đổi phải bằng ADR mới có `Supersedes: ADR-001`)
- **Date:** 2026-11-22 · **Deciders:** Chủ dự án (`Spec v2.1` + `EXC-02`)
- **Supersedes:** — · **Superseded by:** —

## Context
Dự án cần phát triển song song tầng lõi thuật toán máy chấn (bộ tính góc–độ sâu, bù springback, hiệu chuẩn, hình học/va chạm 2D-3D, lưu trữ SQLite & Data Flywheel) với giao diện HMI Avalonia và tầng driver phần cứng (`FakeTransport`, `SMC606`, `grblHAL`). Nếu gộp vào 1 monorepo duy nhất, việc thuê ngoài làm UI hoặc phần cứng sẽ làm lộ toàn bộ mã nguồn IP lõi.

## Decision
Tách thành **5 kho Git độc lập** đặt trong workspace `C:\Users\Kamira Industries\Documents\pressbrake`:
1. **`repo-contracts`** *(Shared Read-Only)*: Chỉ chứa DTOs, IPC protocol v1.0, `ITransport` và tests — `0` thuật toán; phân phối qua gói NuGet SemVer (`Pressbrake.Contracts.<ver>.nupkg`).
2. **`repo-core`** *(Owner-Only IP — cấm outsource truy cập)*: `Domain`, `Calculation`, `Simulation.Geometry` (xuất `RenderSceneDto`), `Storage.Sqlite` (CAS + Flywheel), `Application` (kèm pure C# DXF), `Pressbrake.Core` daemon. Phân phối chỉ bằng binary biên dịch đã xác minh `0 source/path leaks` & `0 .pdb`.
3. **`repo-hmi`** *(Outsource-Safe UI)*: `Pressbrake.Hmi.Avalonia` (`28` baseline UI/Service + Skia/OpenGL renderer vẽ `RenderSceneDto`) + `Pressbrake.IpcMockServer`. Chỉ phụ thuộc `Pressbrake.Contracts` NuGet + thư viện UI giấy phép `MIT/Apache-2.0/BSD`; bắt buộc build/test độc lập không cần `repo-core` hay `repo-hardware`.
4. **`repo-hardware`** *(Outsource-Safe HW)*: `Pressbrake.Transport.Fake` (MVP) và live adapters Nhánh 3. Chỉ phụ thuộc `Pressbrake.Contracts` NuGet; bắt buộc build/test độc lập không cần `repo-core`.
5. **`pressbrake-docs`** *(tại root `pressbrake/`, Owner Governance)*: Giữ nguyên tại chỗ `docs/approved/` (`5.675` file bất biến) và quản trị `roadmap/`, `structure/`, `decisions/`, `plans/`, `DEBT.md`, `CURRENT_STATE.md`, `scripts/`, `.audit/`.

### Ràng buộc vận hành cho kho nhị phân bất biến (`EXC-02` đã được chủ dự án xác nhận)
Root `.gitignore` loại trừ `/repo-*/` và 5 kho nhị phân/lịch sử (~465 MB: `/archives/`, `/docs/approved/`, `/docs/drafts/`, `/docs/references/`, `/docs/ui-reference/assets/`) để giữ lịch sử Git của `pressbrake-docs` gọn nhẹ. Vì vậy **`verify_approvals.py` và `scripts/gate_local` phải chạy tại workspace chính `pressbrake/`** (không chạy trên `git clone`/`git worktree` trần của `pressbrake-docs` khi chưa đồng bộ out-of-band kho nhị phân). Bốn repo code (`repo-contracts`, `repo-core`, `repo-hmi`, `repo-hardware`) dùng `git worktree` / `git clone` độc lập hoàn toàn bình thường.

## Consequences
- **Tích cực:** Cô lập IP tuyệt đối, thuê ngoài UI/HW không lộ source lõi, `gate_local --strict` kiểm tự động ranh giới phụ thuộc và `0 path leaks`.
- **Đánh đổi:** Thay đổi contract liên repo phải đi qua SemVer (`minor` tương thích ngược, `major` + ADR mới) và đóng gói lại `Pressbrake.Contracts.*.nupkg`.
