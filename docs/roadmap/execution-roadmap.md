# Execution Roadmap — Lộ trình Thực thi & Cơ chế Khóa bám Roadmap (`pressbrake`)

- **Trạng thái:** `CURRENT_EXECUTION_ROADMAP` (Tầng 2 — điểm vào duy nhất cho thứ tự thực thi kỹ thuật `E0 → E6`)
- **Ngày cập nhật:** 2026-11-22
- **Nguồn máy đọc được:** [milestones.json](milestones.json) · [modules.json](../structure/modules.json) · [MANUAL_GAP_TASKS.json](../MANUAL_GAP_TASKS.json) · [APPROVALS.md](../APPROVALS.md)
- **Đặc tả tham chiếu:** [2026-11-22-offline-hmi-mvp-design.md](../superpowers/specs/2026-11-22-offline-hmi-mvp-design.md) (`v2.1`)

---

## 1. Bản đồ Thực thi theo Outcome Batch Dài (`E0 → E3` / `B0 → B3`)

Thay vì duyệt từng micro-task vụn, Nhánh 1 (Offline HMI MVP) được thực thi qua **4 Outcome Batch Dài**. Mỗi Batch chỉ cần chủ dự án duyệt Grant **1 lần**, bên trong tự chia thành các Review Unit nhỏ (`≤ 800` dòng diff, tách Feature vs Refactor, ưu tiên 1 repo/unit trên isolated git worktree):

| Outcome | Batch ID | Prerequisites bắt buộc | Chuỗi Review Units nội bộ | Repo chạm tới | Risk cao nhất | Exit Criteria bắt buộc để đóng Milestone |
|---|---|---|---|---|---|---|
| **`E0`** | **`B0`** | `C46` (`verify_approvals.py` `29/29` PASS) + Spec v2.1 duyệt | `B0-U1` (Toolchain + 5 repos + `PROJECT_LOCATION.md`) → `B0-U2` (Governance V4: `DEBT.md`, `CURRENT_STATE.md`, `ADR-001..005`, `lock_rules.py`, `gate_local`) → `B0-U3` (`repo-contracts v1.0.0` + NuGet pack + negative version tests) → `B0-U4` (Skeleton `repo-core`/`repo-hmi`/`repo-hardware` + consumer build + `gate_local --strict`) | `pressbrake-docs`, `repo-contracts`, `repo-core`, `repo-hmi`, `repo-hardware` | **`R3`** *(Governance seal & repo init)* | 5 repo Git độc lập sạch; `verify_approvals.py` `29/29` PASS; governance sealed PASS; `Pressbrake.Contracts.1.0.0.nupkg` pass negative versions (`fail-closed`); `repo-hmi` & `repo-hardware` build độc lập không cần `repo-core`. |
| **`E1`** | **`B1`** | `E0` (`B0`) có bằng chứng `DONE` trong `CURRENT_STATE.md` | `B1-U1` (`repo-hardware`: `FakeTransport` SMC606) → `B1-U2` (`repo-core`: `Domain`) → `B1-U3` (`repo-core`: `Calculation` + Datum + Force Advisory + Step/Expand) → `B1-U4` (`repo-core`: `Simulation.Geometry` 2D/3D + collision) → `B1-U5` (`repo-core`: `Storage.Sqlite` CAS + Audit + Flywheel `bend_observations` + crash test) → `B1-U6` (`repo-core`: `Application` cốt lõi + `Pressbrake.Core` Local IPC + `0 path leaks`) | `repo-hardware`, `repo-core` | **`R3`** *(Datum/Y1-Y2 contracts, Core binary boundary)* | `gate_local --strict` PASS; 100% TDD `xUnit` (bao gồm 5 golden cases, crash SQLite, `SMC606` fake semantics, 2D collision) PASS; `repo-core` publish binary **`0 source/path leaks`**; mọi unit `R3` gắn cờ `PENDING_HUMAN_SAFETY_REVIEW`. |
| **`E2`** | **`B2`** | `E1` (`B1`) `DONE` | `B2-U1` (`repo-hmi`: `IpcMockServer` + Local IPC Client + Shell `1280×800` VI/EN + Custom Keypad) → `B2-U2` (`PB01`, `PB02`, `PB02-PART-MENU`, `PB03`, `PB04`) → `B2-U3` (`PB05`, `PB06`, `PB07`, `PB07-CUSTOM`, `PB08`) → `B2-U4` (`PB09`, `PB10`, `PB12`) → `B2-U5` (`Skia 2D` + `OpenGL 3D` on-demand renderer + `128 MB` GPU cap + 2D fallback) → `B2-U6` (End-to-end integration `Pressbrake.Hmi.Avalonia` ↔ `Pressbrake.Core` `--transport=fake`) | `repo-hmi` (tích hợp read-only với binary `repo-core`) | **`R2`** | `repo-hmi` chứng minh standalone build & test 100% **không cần `repo-core`/`repo-hardware`**; đủ `13/13` baseline vận hành cốt lõi + mô phỏng 2D/3D Cấp 1; chạy trọn vòng tạo Part → mô phỏng → chạy `FakeTransport` → đo góc & bù góc (ghi Flywheel `SIM_DEMO`) → restart giữ SQLite; `gate_local --strict` PASS. |
| **`E3`** | **`B3`** | `E2` (`B2`) `DONE` | `B3-U1` (`repo-core`: `FileTransferService` Local/USB/SMB mount cô lập + pure C# `DxfProfileImporter`) → `B3-U2` (`repo-core`: `AuthService` 3 cấp + First-Boot PIN + `EventCursorService` + `PARAMETERS-QUIT` + `MachineProfile`) → `B3-U3` (`repo-hmi`: `NAV-MENU`, `PB11`, `PB11-P1..P6`, `PB11-CLOCK`) → `B3-U4` (`repo-hmi`: `TRANSFER`, `BACKUP-RESTORE`, `INFORMATION`) → `B3-U5` (`repo-hmi`: `STATISTICS`, `SERVICE-LOGS`, `PARAMETERS-QUIT` + so ảnh `28/28` baseline `C46`) → `B3-U6` (Chạy bộ `110` ca acceptance offline + crash recovery + Ubuntu Soak Test 48–72h) | `repo-core`, `repo-hmi`, `pressbrake-docs` (báo cáo kết quả) | **`R3`** *(Auth/PIN, MachineProfile, Quit lifecycle)* | `gate_local --strict` PASS; **100% ca phạm vi phần mềm offline PASS** (`CLOSED_OFFLINE_SOFTWARE`); Soak Test Ubuntu 48–72h ổn định RSS RAM/VRAM; các ca đòi hỏi dữ liệu thật `GAP23` hoặc panel thật giữ trung thực **`NOT_RUN (blocked_by: GAP23 / physical_panel)`**; `hardware_authorized = false`. |

---

## 2. Chặng sau Nhánh 1 (`E4 → E6`, chỉ mở bằng Spec & Grant riêng)
- **`E4` (Wave 2 — `TouchProfile 2D`):** Mở `PB-GAP-29` & `PB-GAP-30` cơ bản sau khi xong `E3`; bắt buộc có bản thiết kế/duyệt UI ngắn cho màn vẽ 2D trước khi code.
- **`E5` (Nhánh 2 — `PB-GAP-23` Dữ liệu & Hiệu chuẩn vật lý):** Thu thập mẫu chấn thật (calibration + holdout), nạp vào `PHYSICAL_VERIFIED` + Data Flywheel, chốt machine datum và chạy lại hồi quy nhóm ca `NOT_RUN` của `110` acceptance + đóng `PB-GAP-41`.
- **`E6` (Nhánh 3 — `PB-GAP-28 live` + `PB-GAP-42 H0–H5`):** Xác minh bench `SMC606 v1.3` (Modbus TCP + BASIC đa nhiệm, `LAN 1`), kiểm chứng đồng bộ `Y1–Y2` & mạch an toàn cứng `ISO 12622 / ISO 13849-1 PL d/e`, nghiệm thu phần cứng theo cổng riêng.

---

## 3. 5 Cơ chế Khóa cứng bảo đảm Thực thi KHÔNG Lạc Roadmap

1. **Khóa đầu vào (`Batch Grant` gắn `milestones.json`):** Mọi Batch Grant (`docs/plans/BATCH-<ID>-grant.json`) bắt buộc khai báo đúng `milestone_id`, danh sách `unit_ids` tồn tại trong [milestones.json](milestones.json) và xác minh `prerequisites` đã có bằng chứng `DONE` trong `CURRENT_STATE.md`.
2. **Khóa chống lan man (`Scope Fence` + `DEBT.md`):** Trong lúc chạy Batch, mỗi unit chỉ sửa trong `files_allowed` với trần `≤ 800` dòng diff; mọi lỗi phụ hoặc ý tưởng cải tiến ngoài scope **cấm sửa lan man**, ghi ngay 1 dòng vào `DEBT.md` rồi tiếp tục đúng đường ray Roadmap.
3. **Khóa tự động bằng máy (`scripts/gate_local --strict`):** Kiểm chéo tự động `milestones.json ↔ modules.json ↔ MANUAL_GAP_TASKS.json ↔ APPROVALS.md`, kiểm `verify_approvals.py`, kiểm checksum file niêm phong, quét ranh giới 5 repo / cấm DLL-socket trong Fake mode / license MIT-Apache-BSD, và chạy `100%` build/test Release.
4. **Khóa soát chéo độc lập (`brand-spec-reviewer` & `brand-code-reviewer`):** Mọi unit `R2/R3` đều qua 2 subagent read-only đối chiếu trực tiếp diff thực tế với Spec + Grant + Roadmap Exit Criteria; bất kỳ hành vi tự thêm tính năng ngoài roadmap (scope creep) hoặc thiếu requirement đều bị gắn `BLOCKER`/`MAJOR` chặn commit.
5. **Khóa chuyển chặng (`Milestone Exit Gate` + `New Thread`):** Chỉ đóng Milestone khi đủ 100% file bằng chứng cho từng dòng `Exit Criteria`; hết mỗi Batch cập nhật `CURRENT_STATE.md`, `DEBT.md`, checkpoint và mở **New Thread** đọc lại từ đầu `AGENTS.md → CURRENT_STATE.md → execution-roadmap.md`.
