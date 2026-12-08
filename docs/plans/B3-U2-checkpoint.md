# Checkpoint `B3-U2` (`R3`) — `repo-core` (`AuthService` PBKDF2 First-Boot PIN, `MachineProfile` Switch, `EventCursorService` & `PARAMETERS-QUIT`)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E3` (`Batch B3` — Unit `15/19` hoàn tất; khép lại 100% code `repo-core`)
- **Repo / Branch:** `repo-core` · `e3/u2-auth-profile-quit`
- **Risk Tier & Flag:** **`R3` — `COMMITTED_LOCAL_PENDING_HUMAN_SAFETY_REVIEW`**
- **Commits:**
  - `B3-U2a`: `cfc91f8d5135fd3677f36c71d0e84ba759ae1c22` (`759 <= 800` dòng — `AuthService`, `EventCursorService`, `ParametersQuitService`)
  - `B3-U2b`: `214b36f27836f10153a5607171849dd47fca35d3` (`754 <= 800` dòng — nối IPC `CoreApplicationService` / `Program.cs` / `LocalIpcDaemon.cs` + 4 nhóm safety tests `R3`)

## 1. Thành phần đã hoàn thiện & Kiểm chứng
1. **`AuthService` 3 Cấp & First-Boot PIN (`Spec v2.1 §5.5 & §6.3`):**
   - `PBKDF2-SHA256` `100,000` vòng lặp + 3 muối ngẫu nhiên CSPRNG `16-byte` đôi một phân biệt + `CryptographicOperations.FixedTimeEquals` + xóa bộ đệm `ZeroMemory` + `HMAC-SHA256` per-DB key cho `operations.request_digest` của lệnh `Auth*`.
   - Khởi tạo lần đầu `FirstBootPinRequired = true` (`0` PIN mặc định sản xuất); cờ CLI `--dev-seed=DEV_SEED_ONLY` fail-closed; tự khóa đơn điệu `10 phút` (`600,000 ms`) và khóa chờ `30 giây` sau `5` lần sai; staging 2 pha nguyên tử với SQLite CAS.
2. **Đổi `MachineProfile` (`SingleY <-> DualY1Y2` — `G18-R03`):**
   - Khóa cứng `Service`-only + máy `STOPPED` tươi + `0` dirty owners + `0` pending operations + không chờ restart/verify; tăng `ProfileRevision` nguyên tử trong SQLite, đặt `ValidationRequired = true` và xóa sạch cả `Calculation` lẫn lượng bù cũ (`DepthCorrectionMm = 0`, `AngleCorrectionDeg = 0`, `Y1IndepCorrMm = null`, `Y2IndepCorrMm = null`) trên mọi `Part` (kể cả khi sửa `Punch`/`Die`/`Material` theo `_pinnedPartRevisions`).
3. **`EventCursorService` (`STATISTICS` `C43` & `SERVICE-LOGS` `C44`) & `PARAMETERS-QUIT` (`C45`):**
   - `STATISTICS`: tách `Lifetime`/`Period`/`Session`, giữ cạnh lên `Completed`, reset kỳ bằng bookmark (`"RESET"`, `Service`-only).
   - `SERVICE-LOGS`: `Service`-only, `NonBacktracking` redaction ngay tại ingress, lọc UTC/severity/text chống tràn số `long skip`, xóa/rotate bảo vệ bản ghi `IsProtected`, xuất RAM JSON `DEMO_SERVICE_LOGS/1`.
   - `PARAMETERS-QUIT`: khóa cứng tham số thật `REAL_PARAMETERS_NO_SCHEMA_LOCKED` (`NO_SCHEMA`), tách `DEMO_EDITOR/1` (preview/apply/restart-marker/readback qua boot mới), và `QUIT` 2 pha bất đồng bộ (`PrepareQuit` -> `ConfirmQuitAsync` thu hồi lease -> recheck -> `CLOSED_SIM`, tuần tự hóa `HandleHandshakeAsync` qua `_commandGate`, không tắt OS/process).
4. **Đủ 4 nhóm Safety Tests `R3` & Cổng Nghiêm ngặt:**
   - `AuthProfileQuitSafetyR3Tests.cs`: đủ 4 nhóm `Unit`, `Property`, `Fuzz` (`1,500` payloads PRNG seed `20261123`), `TimingResource` (`PBKDF2 < 1,000 ms`, `2,000` vòng `< 5,000 ms` & `< 8 MB`).
   - `scripts/gate_local.ps1 --strict`: **`PASS`** (`66/66` xUnit PASS trong `repo-core`, `131/131` toàn workspace, `Zero-Leak Audit: PASS` `54` files/entries `0` leaks).
   - Dual Review `R3` Round 2: `brand-spec-reviewer` **`PASS (0/0/0)`** · `brand-code-reviewer` **`PASS (0/0/0)`**.
