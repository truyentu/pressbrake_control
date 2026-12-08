# Checkpoint `B3-U3` — `repo-hmi` (`NAV-MENU`, `PB11`, `PB11-P1..P6`, `PB11-CLOCK` & `NI10` Screen Cleaning)

- **Campaign / Milestone:** `CAMPAIGN-E1-E3` · `E3` (`Batch B3` — Unit `16/19` hoàn tất; đạt `22/28` UI/Service baselines)
- **Repo / Branch:** `repo-hmi` · `e3/u3-sys-nav-preferences`
- **Risk Tier:** `R2`
- **Commits:**
  - `B3-U3a`: `4221be080da51c7f08ed9ead218cc648019c77dc` (`NAV-MENU` `C14` `NM00–NM20`, `PB11` + `PB11-P1..P4` `C33`, `PB11-CLOCK` `C33`, `NI10` `10s` monotonic screen cleaning + `CleaningEmergencyStopBtn`, IPC `Auth*` & `SwitchMachineProfile`)
  - `B3-U3b`: `e06c258796408184f18326d494fb45470abe1642` (`738 <= 800` dòng — `PB11-P5` & `PB11-P6` `C34` `LC01–LC06` shared customization buffer + E2E `FirstBootPinRequired` / `SwitchMachineProfile` qua khởi động lại daemon)

## 1. Thành phần đã hoàn thiện & Kiểm chứng
1. **`NAV-MENU` (`NAV-MENU-B01` `C14` — `NM00–NM20`):**
   - Nút `Pb01_SystemMenuBtn` (`NM00`) mở cây 3 tầng `ROOT` (`NM01..03`) -> `MORE` (`NM04..06`) -> `SERVICE` (`NM07..11`), giữ nguyên trạng thái gate nguồn mở cho `NM03/07/10/18/19`, không biến `Quit` thành `Back`/`Stop`, và nút `NM20` trả đúng `ReturnTicket` bảo toàn `WorkingPart` / `ActiveBendId` (kể cả sau khi đổi `MachineProfile`).
2. **`PB11` (`PB11-B01`), `PB11-P1..P6` (`C33`/`C34`) & `PB11-CLOCK` (`C33`) + `NI10` (`UF04`):**
   - Chuỗi trang `P1 <-> P2 <-> P3 <-> P4 <-> P5 <-> P6` (`P1` ẩn `Previous`, `P6` ẩn `Next`), dirty guards chặn rời trang / bấm banner `PB12` / mở `NI10` / đổi `MachineProfile` khi buffer bẩn hoặc đang mở modal.
   - `PB11-P1..P4` & `PB11-CLOCK`: đổi `VI <-> EN` tức thì, cặp `kN + kN/m`, nối `PF04` (`DefaultRearRetractMm`) & `PF05` (`SeedInitialNewPart`) sang `PB01`/`PB02`/`PB04`, whitelist alias RAM `PARTS_MAIN`/`PARTS_TRAINING` & `TOOLS_MAIN`/`TOOLS_TRAINING`, lịch Gregorian `2000–2099` không wrap biên và lưu offset UTC trong RAM không chạm đồng hồ OS/RTC, cùng UI cấp PIN lần đầu / đăng nhập / đổi PIN / chuyển `Y <-> Y1Y2`.
   - `PB11-P5` & `PB11-P6`: shared transaction buffer, trần 3 views & 3 Numerical sets, cột `"Index"` neo đầu (`2..12` cột, lọc `Y` vs `Y1/Y2`), 3 ngữ cảnh đồ họa `READONLY_DEFERRED`, bảo vệ `ImmutableAnchors`, `Overwrite` / `FactoryRestore` qua confirm ticket, `LC02` ưu tiên fallback `IsDefault`, `LC03` quarantine payload ngoại lai không xóa nháp bẩn, và tích hợp trực tiếp vào `PB03` Bend List.
3. **Bằng chứng Kiểm chứng:**
   - `scripts/gate_local.ps1 --strict`: **`PASS`** (`37/37` xUnit/Headless PASS trong `repo-hmi`, `136/136` toàn workspace, `0` warnings, `0` vi phạm `NO_CORE_IN_HMI`, `Zero-Leak Audit: PASS`).
   - E2E với `Pressbrake.Core` thật (`PRESSBRAKE_CORE_BINARY`): **`3/3` PASS**.
   - Dual Review Round 2 (`B3-U3a` & `B3-U3b`): `brand-spec-reviewer` **`PASS (0/0/0)`** · `brand-code-reviewer` **`PASS (0/0/0)`**.
