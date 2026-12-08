# ROADMAP — Lộ trình Chiến lược Sản phẩm Máy Chấn Điện Servo (`pressbrake`)

- **Trạng thái:** `CURRENT_STRATEGIC_PLAN` (Tầng 1 — bức tranh dài hạn; tiến độ thực tế có bằng chứng nằm tại `CURRENT_STATE.md` / [PROJECT_STATUS.md](../PROJECT_STATUS.md))
- **Ngày cập nhật:** 2026-11-22
- **Nền tảng tham chiếu:** [Spec Kiến trúc v2.1](../superpowers/specs/2026-11-22-offline-hmi-mvp-design.md) · [APPROVALS.md](../APPROVALS.md) (`C46`, `29/29` active baselines)
- **Điểm vào thực thi (Tầng 2):** [execution-roadmap.md](execution-roadmap.md) · [milestones.json](milestones.json)

---

## 1. Tầm nhìn & Lợi thế cạnh tranh (North Star)

Xây dựng bộ điều khiển **máy chấn điện servo** công nghiệp (1 trục `Y` <6 tấn & 2 trục `Y1–Y2` 6–12 tấn, cữ sau `X/R/Z1/Z2`, song ngữ Việt/Anh, đơn vị `mm`) theo 4 nguyên tắc dài hạn:

1. **An toàn tách tầng vật lý:** Tầng An Toàn Cứng (`ISO 12622` / `ISO 13849-1` PL d/e) độc lập hoàn toàn với controller chuyển động (`SMC606` BASIC) và tầng giám sát HMI Ubuntu Linux.
2. **Bảo vệ IP lõi & sẵn sàng thuê ngoài (`5-Repo Split`):** Thuật toán bộ tính góc–độ sâu, bù springback, hiệu chuẩn, hình học/va chạm 2D-3D và lõi SQLite/Flywheel nằm trong `repo-core` *(Owner-Only)*. Đội UI (`repo-hmi`) và đội phần cứng (`repo-hardware`) chỉ giao tiếp qua `repo-contracts` có phiên bản (`SemVer`) — không bao giờ cần checkout mã nguồn lõi.
3. **Ổn định 24/7 & tối ưu chi phí triển khai:** Chạy native trên **Ubuntu Linux IPC (`x86_64`)** bằng `.NET 10 LTS + Avalonia UI` (tách 2 tiến trình `Core` + `HMI`, vẽ 2D/3D on-demand, giấy phép 100% MIT/Apache-2.0/BSD).
4. **Data Flywheel từ ngày 1:** Lưu trữ có cấu trúc mọi cặp thông số chấn + đo góc thực sau hồi đàn hồi (`bend_observations` trong SQLite, cách ly tuyệt đối `SIM_DEMO` khỏi `PHYSICAL_VERIFIED`) để tích lũy tài sản dữ liệu tự hiệu chuẩn và dự đoán springback cho xưởng về sau.

---

## 2. Sơ đồ Tổng quan các Giai đoạn (`Phase 0 → E7+`)

```text
[Phase 0: Inspire] ──► [Nhánh 1: Offline HMI MVP] ──► [Wave 2] ──► [Nhánh 2] ──► [Nhánh 3] ──► [Wave 3]
  C46 (29/29 DONE)       E0(B0) → E1(B1) → E2(B2)       E4           E5            E6            E7+
                         → E3(B3) [--transport=fake]  Touch2D      GAP23 Đo      SMC606 Live   Multi-board
                         + 2D/3D Cấp 1 + Flywheel     GAP29-30     chấn thật     + H0–H5 HW    + AI Flywheel
```

| Milestone | Nhánh / Pha | Tên chặng | Mục tiêu vận hành quan sát được | Trạng thái hiện tại |
|---|---|---|---|---|
| **`Phase 0`** | Inspire | Hồ sơ thiết kế & Baseline `C46` | Hoàn tất `29/29` active baselines (`969` rules, `0` pending) và bộ hợp đồng `GAP01–28` | **DONE** (`C46 / APR-036`) |
| **`E0`** (`Batch B0`) | Nhánh 1 (MVP) | Nền tảng 5 Repo, Governance V4 & `Contracts v1.0` | Khởi tạo 5 repo độc lập, niêm phong governance, phát hành `Pressbrake.Contracts.1.0.0.nupkg`, kiểm chứng consumer độc lập | `PLANNED` (sẵn sàng trình Grant `B0`) |
| **`E1`** (`Batch B1`) | Nhánh 1 (MVP) | Lõi `Core`, `FakeTransport` & Hình học 2D/3D | Bộ tính góc–độ sâu/bù/lực advisory, hình học/va chạm 2D-3D, SQLite CAS + Flywheel, `Pressbrake.Core` Local IPC, `0 path leaks` | `PLANNED` (chờ `E0`) |
| **`E2`** (`Batch B2`) | Nhánh 1 (MVP) | HMI Vận hành Cốt lõi (`13` baselines) & Renderer 2D/3D | App Avalonia `1280×800` chạy độc lập bằng Mock Server và nối trọn vòng với `Pressbrake.Core` + mô phỏng 2D/3D Cấp 1 | `PLANNED` (chờ `E1`) |
| **`E3`** (`Batch B3`) | Nhánh 1 (MVP) | Đủ `28` Baselines, USB/SMB/DXF, Acceptance & Ubuntu Soak 48–72h | Đủ `28/28` baseline UI/Service, Transfer Local/USB/SMB, DXF pure C#, Auth 3 cấp, `CLOSED_OFFLINE_SOFTWARE` + Soak Test Ubuntu | `PLANNED` (chờ `E2`) |
| **`E4`** | Wave 2 | `TouchProfile 2D` & Trình tự chấn cơ bản | Mở nhánh `GAP29` & `GAP30` cơ bản (qua vòng duyệt UI ngắn riêng trước khi code) | `DEFERRED` (sau `E3`) |
| **`E5`** | Nhánh 2 | Dữ liệu & Hiệu chuẩn Vật lý (`GAP23`) | Đo mẫu chấn thực (calibration + holdout), chốt datum máy `(y0, d0, sign)`, chạy hồi quy các ca `NOT_RUN` của `110` acceptance | `SEPARATE_BRANCH` (chờ `E3` + dữ liệu xưởng) |
| **`E6`** | Nhánh 3 | Live Controller `SMC606 v1.3` & Nghiệm thu Máy thật (`GAP42`) | Bench test `SMC606` Modbus TCP + BASIC đa nhiệm trên `LAN 1`, kiểm chứng `Y1–Y2` & mạch an toàn cứng `PL d/e`, nghiệm thu `H0–H5` | `SEPARATE_PHASE` (`hardware_authorized = false`) |
| **`E7+`** | Wave 3 | Mở rộng hệ sinh thái & AI Data Flywheel | Adapter `grblHAL`/`DMC3800`, tự học springback từ Data Flywheel, chọn lọc nhánh `GAP31–40` theo nhu cầu thị trường | `FUTURE_BACKLOG` |

---

## 3. Quy tắc Quản trị Roadmap
- Mọi tiến độ thực tế chỉ đọc từ `CURRENT_STATE.md` / [PROJECT_STATUS.md](../PROJECT_STATUS.md); **không dùng kế hoạch trong file này làm bằng chứng đã hoàn thành**.
- Không tự kéo nhánh `DEFERRED` (`GAP31–40`) hoặc bật phần cứng thật (`E6`) khi chưa có phê duyệt và Grant riêng.
- Mọi thay đổi kiến trúc lớn làm thay đổi định hướng 5 repo / safety / công nghệ lõi phải đi qua `ADR` mới có trường `Supersedes`.
