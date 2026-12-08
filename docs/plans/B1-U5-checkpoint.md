# B1-U5 Checkpoint — `repo-core` (`Pressbrake.Storage.Sqlite` — Atomic CAS, Audit Ledger & Data Flywheel)

- **Trạng thái:** `COMMITTED_LOCAL` (`R2` — cả `B1-U5a` và `B1-U5b` đều pass `brand-spec-reviewer` `0/0/0` & `brand-code-reviewer` `0/0/1` / `0/0/0`)
- **Commit Hashes (`repo-core`, `e1/u5-sqlite-flywheel`):**
  - `B1-U5a`: `d2d49a1a8a45cee351c5f3cbed0bb7e43423457b` (`8 files, +1015`; `772 <= 800` dòng viết tay, `243` dòng lockfiles)
  - `B1-U5b`: `276189b6624cde9d4b6c8096107cecffe5bf122c` (`3 files, +592 / -2`; `594 <= 800` dòng viết tay)
- **Ngày thực hiện:** 2026-11-22
- **Campaign Grant:** [CAMPAIGN-E1-E3-grant.md](CAMPAIGN-E1-E3-grant.md) (`APPROVED_BY_USER`: `"ok,chọn A"`)

## 1. Phạm vi Hiện thực (`B1-U5a` + `B1-U5b`)
- `SqliteDatabaseManager.cs`: bật và xác minh `PRAGMA journal_mode=WAL; synchronous=FULL; foreign_keys=ON; busy_timeout=5000;`; khởi tạo schema trong `BEGIN IMMEDIATE` kèm từ chối `UNSUPPORTED_SCHEMA_VERSION` (`G25-R02`) và `:memory:`; sao lưu Online Backup `.bak` kiểm tra `PRAGMA integrity_check == "ok"` trước migration, lỗi migration rollback sạch và chuyển sang `ReadOnly` fallback trên bản backup `journal_mode=DELETE`.
- `SqliteAtomicStore.cs`: single-transaction `BEGIN IMMEDIATE` CAS ghi đồng thời `objects`, `operations` (đối chiếu đủ 6 trường trước `IdempotentReplay`), `audit_ledger` (có SQLite triggers `BEFORE UPDATE/DELETE` chặn sửa/xóa, `0` API xóa); hỗ trợ `InspectOperation(token)` đối soát `UNKNOWN`.
- `BendObservationFlywheelStore.cs`: bảng `bend_observations` đủ 34 cột Spec §5.4 + SQLite triggers bất biến; ghi đồng hành trong cùng transaction `BEGIN IMMEDIATE` với `ExecuteCasMutation`; cách ly tuyệt đối `SIM_DEMO` khỏi `PHYSICAL_VERIFIED` (`QueryPhysicalCalibrationRecords`); xuất JSONL `PB_FLYWHEEL/1` chỉ cho `UserRole.Service` kèm bộ lọc chống lộ host path / PII / credential (`FLYWHEEL_REDACTION_VIOLATION`).

## 2. Kết quả Kiểm chứng (`TDD RED -> GREEN`, `gate_local.ps1 --strict` & Dual Review)
- **TDD GREEN:** `dotnet build -c Release -p:TreatWarningsAsErrors=true` (`0` warnings), `Pressbrake.Storage.Tests` **`14/14 PASS`** (gồm 8 luồng tranh chấp CAS, crash trước `COMMIT` rollback cả 3–4 bảng, migration 2 bước lỗi rollback về `v1`, cách ly `SIM_DEMO`, và phân quyền xuất `PB_FLYWHEEL/1`), tổng `repo-core` `43/43 PASS`.
- **Binary Zero-Leak:** `Pressbrake.Storage.Sqlite.dll` có `0` `.pdb`, `0` path leaks.
- **`scripts/gate_local.ps1 --strict`:** **`PASS`** (`78/78` tests across 4 repos, `29/29` baselines, `13/13` checksums, `0` leaks).
- **Dual Review:** `brand-spec-reviewer` **`PASS` (`0/0/0`)** & `brand-code-reviewer` **`PASS` (`0/0/0` ở `B1-U5b`, `0/0/1` đã đóng từ `B1-U5a`)**.
