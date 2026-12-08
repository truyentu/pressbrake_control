# Plan `B1-U5` — `Pressbrake.Storage.Sqlite` (Atomic CAS, Audit Ledger, Data Flywheel & Crash Recovery)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E1` (`Batch B1`)
- **Repo / Branch:** `repo-core` · `e1/u5-sqlite-flywheel` (từ `e1/u4-geometry`)
- **Risk Tier:** `R2` (SQLite `WAL/FULL`, single-tx `BEGIN IMMEDIATE` CAS, immutable audit & `bend_observations` Data Flywheel)
- **Diff Ceiling:** `<= 800` dòng viết tay mỗi commit (được phép tách `B1-U5a` + `B1-U5b` nếu cần để giữ sạch dưới `800` dòng)

## 1. Mục tiêu & Ràng buộc Bất biến
1. Khởi tạo `src/Pressbrake.Storage.Sqlite/Pressbrake.Storage.Sqlite.csproj` (dùng gói MIT `Microsoft.Data.Sqlite`) và `tests/Pressbrake.Storage.Tests/Pressbrake.Storage.Tests.csproj` trong `repo-core/Pressbrake.Core.slnx`.
2. Cấu hình mọi kết nối SQLite bật bắt buộc: `PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL; PRAGMA foreign_keys=ON; PRAGMA busy_timeout=5000;` (`ADR-005`, Spec §6.1).
3. **Single-Transaction `BEGIN IMMEDIATE` CAS & Idempotency (`G25-R02`, `G25-R03`, Spec §6.1):**
   - Ghi đồng thời `objects`, `operations(token PRIMARY KEY, owner_scope, request_digest, outcome, expected_revision, new_revision, result_json, updated_utc)` và `audit_ledger` (append-only, không có API xóa/sửa, có trigger SQLite chặn `UPDATE`/`DELETE`!) trong cùng 1 transaction `BEGIN IMMEDIATE`.
   - Sai `expectedRevision` -> `Conflict` (giữ nguyên dữ liệu cũ); trùng `token` + cùng `requestDigest` -> trả `OperationReceipt` đã lưu; trùng `token` + khác `requestDigest` -> `Rejected` (`TOKEN_DIGEST_MISMATCH`); hỗ trợ `InspectOperation(token)` phục vụ đối soát `UNKNOWN`.
4. **Bảng `bend_observations` Data Flywheel (`ADR-005`, Spec §5.4):**
   - Đủ 34 cột dữ liệu Spec §5.4, append-only (trigger SQLite chặn `UPDATE`/`DELETE`), `CHECK (origin IN ('SIM_DEMO', 'PHYSICAL_MEASURED'))`.
   - Cô lập tuyệt đối: truy vấn tập hiệu chuẩn `PHYSICAL_VERIFIED` tự động loại trừ `SIM_DEMO`; xuất JSONL `PB_FLYWHEEL/1` (`FlywheelExportRecordDto`) chỉ cho vai trò `UserRole.Service` (`0` PII, `0` credentials, `0` host path).
5. **Schema Migration & Crash Recovery:**
   - Sao lưu file DB dự phòng nguyên vẹn trước khi chạy migration; nếu migration lỗi, mở lại bản cũ ở chế độ chỉ đọc và giữ nguyên journal.
   - Kiểm thử giả lập ngắt giữa transaction (`fault injection` rollback trước `COMMIT`) xác nhận DB không bao giờ ghi nửa vời (không có `objects` mới mà thiếu `operations`/`audit` hoặc ngược lại).

## 2. Tiêu chí Hoàn thành (`Done Criteria`)
- TDD RED → GREEN (`100%` xUnit PASS, gồm CAS conflict, idempotency, SQLite trigger chống xóa audit/flywheel, cách ly `SIM_DEMO`, export `PB_FLYWHEEL/1`, migration backup/fallback & crash rollback test).
- `Pressbrake.Storage.Sqlite.dll` `0` `.pdb` & `0` leaks; `scripts/gate_local.ps1 --strict` PASS + dual review `0 BLOCKER / 0 MAJOR`.
