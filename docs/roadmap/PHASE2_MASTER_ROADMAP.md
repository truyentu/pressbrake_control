# Phase 2 Master Roadmap — Kiến Trúc Điều Khiển `SMC606-IEC`, Digital Twin & Mở Rộng Tự Động Hóa (`M0 → M5`)

- **Trạng thái:** `ACTIVE_PHASE2_ROADMAP` (Mở rộng sau mốc `v0.1.0-offline-mvp` & `Machine Settings B02`; bảo toàn tuyệt đối 13 file niêm phong Phase 1 của `scripts/lock_rules.py`)
- **Ngày thiết lập:** 2026-11-24
- **Tài liệu Kiến trúc Bắc Đẩu (North Star Specs):**
  - Kiến trúc điều khiển v2.0 (`16-Slot` + `0 USD` module phụ + `Robot Handshake`): [01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md](../simulation-handoff/01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md)
  - Giải phẫu cơ khí & 26 phần tử 3D (`Dual Y1–Y2`): [02-ELECTRIC-SERVO-PRESSBRAKE-MECHANICAL-3D-SPEC.md](../simulation-handoff/02-ELECTRIC-SERVO-PRESSBRAKE-MECHANICAL-3D-SPEC.md)
  - Quyết định kiến trúc phần cứng: [ADR-006](../decisions/ADR-006-smc606-iec-pulse-servo-architecture.md) · Sổ tay năng lực `SMC606-IEC`: [smc606-iec-capability-playbook.md](../hardware/smc606-iec-capability-playbook.md)
- **Nguồn máy đọc được:** [phase2-milestones.json](phase2-milestones.json)
- **Giao thức điều phối `Carbon High × Neon xHigh`:** [CARBON_NEON_PROTOCOL.md](../plans/phase2/CARBON_NEON_PROTOCOL.md)

---

## 1. Mục Tiêu Chiến Lược Dài Hạn (`Program Goal`)

Xây dựng hoàn chỉnh hệ điều khiển công nghiệp cho **Máy Chấn Điện Thuần Servo (`All-Electric Ball-Screw Servo Press Brake`)** đạt đồng thời 4 tiêu chuẩn:
1. **An toàn Công nghiệp & Không lệch dữ liệu (`Zero Register Drift`):** Mọi địa chỉ thanh ghi `Modbus TCP`, đơn vị vật lý (`µm`, `nm`, `ms`, `permille`) và mã trạng thái giữa C# (`.NET 10`) và PLC (`CODESYS V3.5 IEC 61131-3 ST/LD`) được sinh tự động từ **1 file đặc tả JSON duy nhất**.
2. **Tối ưu Chi phí Hiện tại & Sẵn sàng Mở rộng Tương lai:** Chạy ngay cấu hình `5 trục` hoặc `6+1 = 7 trục` trên **1 board `SMC606-IEC` không tốn module mở rộng**, nhưng khung dữ liệu đã mở sẵn **16 Khe Trục (`Slot 0..15`)** và **3 Cổng Bắt Tay Robot (`H1–H3`)** cho cữ sau 6 trục `Delta-X`, tay đỡ tôn tự động `Sheet Followers` và trạm Robot cấp phôi.
3. **Siêu Dễ Debug (`Observability & Virtual HIL First`):** Có **PLC Ảo chạy Modbus TCP thật trên `127.0.0.1`**, **Bộ Tiêm Lỗi Chủ Động (`Fault Injector`)** và **Hộp Đen Ghi Hành Trình (`Blackbox Flight Recorder .jsonl`)** để bắt sạch 99% lỗi logic/mạng trên PC trước khi đóng điện tủ máy.
4. **Không Nợ Kỹ Thuật (`Zero New Technical Debt`):** Kiểm soát tự động bằng `scripts/gate_phase2.py` kết hợp `scripts/gate_local.ps1 -Strict`.

---

## 2. Bản Đồ 6 Milestones & 18 Đơn Vị Thực Thi Nguyên Tử (`Atomic Units`)

Mỗi Unit được thiết kế vừa vặn cho **1 lượt giao việc độc lập** từ `Carbon High` sang `Neon xHigh` (`≤ 500` dòng diff thuần, ưu tiên chạm 1–2 repo/unit):

| Milestone | Unit ID | Mục tiêu cụ thể của Unit | Repo tác động | Cấp Rủi ro | Điều kiện Nghiệm thu (Exit Criteria) |
| :---: | :---: | :--- | :--- | :---: | :--- |
| **`M0`**<br>*Chốt Nền Móng v0.2.0* | **`M0-U1`** | Hợp nhất fast-forward chuỗi nhánh `e6/*` (`Machine Settings B02`, `193/193` tests PASS) vào `main` trên cả 5 repo + gắn tag `v0.2.0-machine-settings`. | Cả 5 repo | `R2` | `main` sạch trên 5 repo tại tag `v0.2.0-machine-settings`; `gate_local.ps1 -Strict` + `gate_phase2.py` = `PASS`. |
| **`M1`**<br>*Hợp Đồng Thanh Ghi 16-Slot & Codegen* | **`M1-U1`** | Tạo nguồn sự thật duy nhất `docs/contracts/smc606_register_map.json` (4 phân vùng `DDS[]`, `16 Axis Slots`, cờ `Robot Handshake`) + script `scripts/gen_smc606_registers.py` sinh tự động `C#` & `IEC ST`. | `pressbrake-docs`, `repo-contracts`, `repo-hardware` | `R3` | Chạy `gen_smc606_registers.py --check` chứng minh `0` drift; unit test kiểm tra không chồng lấn địa chỉ `DDS[]` và đúng stride 2-word. |
| | **`M1-U2`** | Nâng cấp `Pressbrake.Contracts v1.3.0`: bổ sung DTO `16-Slot` mở rộng, `BendStepRecipeDto` (gồm `PinchPoint`, `BackgaugeRetract`, `TriggerMode`), `AutomationHandshakeDto` tương thích ngược 100%, đóng gói `.nupkg`. | `repo-contracts` | `R3` | Round-trip JSON + negative fail-closed tests PASS; `.local-nuget/Pressbrake.Contracts.1.3.0.nupkg` `0` `.pdb`, `0` path leaks. |
| | **`M1-U3`** | Nâng cấp `Pressbrake.Core` (`MachineSettings` & `CycleRecipeBuilder`) hỗ trợ ánh xạ `Slot 0..15` (mặc định `CROWN` trên `CanOpenNode` cho gói 7 trục và `Db25Axis4` cho gói 5 trục). | `repo-core` | `R2` | Toàn bộ test cũ + test gói 5 trục / 7 trục / 12 trục PASS; publish Core `0` leaks. |
| **`M2`**<br>*Modbus TCP Thật, PLC Ảo HIL & Hộp Đen Debug* | **`M2-U1`** | Xây dựng `Pressbrake.Transport.ModbusCore`: client/framing `Modbus TCP` thuần C# (`System.Net.Sockets`, zero GPL/external bloat), timeout chặt, đọc/ghi nguyên tử `DDS[]` stride-2 + kiểm `CRC32`. | `repo-hardware` | `R2` | Unit test framing big/little-endian word order của Leadshine `SMC606-IEC`, partial read/write retry & socket timeout fail-closed PASS. |
| | **`M2-U2`** | Xây dựng **`VirtualPlcModbusTwin`** (`127.0.0.1` loopback server) mô phỏng chính xác thanh ghi `DDS[0..755]`, chu trình 10 pha, lệch `Y1–Y2`, trượt đai, bắt tay `H1–H3` + **API Tiêm Lỗi (`FaultInjector`)**. | `repo-hardware` | `R3` | Server chạy độc lập trong tiến trình test; hỗ trợ tiêm lỗi rớt mạng, sai CRC, quá lệch dầm, đạp nấc 3 Anti-Panic. |
| | **`M2-U3`** | Xây dựng **`Smc606ModbusTransport`** (implement `ITransport`) + **`BlackboxFlightRecorder`** trong `Pressbrake.Core` (tự động xả `500` khung gần nhất ra `debug_output/flight-recorder/*.jsonl` khi có lỗi/dừng khẩn). | `repo-hardware`, `repo-core` | `R3` | Bộ E2E HIL-in-Software (`Core <-> Modbus TCP <-> VirtualPlcTwin`) vượt qua 12 kịch bản chuẩn & kịch bản tiêm lỗi; kiểm tra file `.jsonl` hộp đen đầy đủ. |
| **`M3`**<br>*Firmware PLC `SMC606-IEC` Chuẩn Công Nghiệp* | **`M3-U1`** | Khởi tạo cây mã nguồn `repo-hardware/plc-smc606-iec/`: `GVL` sinh tự động, `FB_AxisSlotWrapper` (bọc `AXIS_REF_SM3`, tự nhả khóa `MC_Stop(FALSE)` chống lỗi `184`), và `POU_01_SafetyGuard` (`LD/ST`). | `repo-hardware` | `R3` | Vượt qua bộ kiểm tra tĩnh `gate_phase2.py` (15 quy tắc Playbook Leadshine: 0 biến Retain 8/16-bit, đúng chính tả FB, khóa chéo `Y1+Y2`). |
| | **`M3-U2`** | Viết `POU_02_ScaleAndLatch` (đọc thước quang `4 MHz`, `Servo OA/OB` dự phòng, quy trình Homing chốt cứng FPGA `EzLatch` 2 bên `Y1, Y2`) & `POU_03_BackgaugeAux` (định vị chống va cối + `CAN0 Crowning`). | `repo-hardware` | `R3` | Kiểm tra đầy đủ state machine Homing, bảo vệ `|Motor - Scale| > MaxBeltSlip` và lùi `X` an toàn trước khi đổi `R/Z`. |
| | **`M3-U3`** | Viết `POU_04_SheetFollowerCam` (`DUT_CAMTABLE` + `MC_CamIn` cho `SF1, SF2`), `POU_05_RamCycleAndCell` (chu trình 10 pha + cổng Robot `H1–H3` + `$I^2t$` Dwell guard) & `POU_06_HardwareCommit` (`PD606_IO_Cmd`). | `repo-hardware` | `R3` | Đầy đủ 3 Task (`MainTask 2ms`, `CommTask 10ms` gồm `RS485` Torque, `StorageTask 250ms` Retain `CRC32`). |
| | **`M3-U4`** | Viết công cụ đóng gói `scripts/export_plcopen_xml.py` xuất toàn bộ `.st` thành file import chuẩn cho **SMC IEC Studio** + Tài liệu quy trình kiểm thử Offline Simulation & Trace Oscilloscope. | `pressbrake-docs`, `repo-hardware` | `R2` | Xuất file `.xml` hợp lệ schema PLCopen, kèm checklist kiểm thử từng bước trên `SMC IEC Studio`. |
| **`M4`**<br>*Trả Nợ Kỹ Thuật & Ghép Nối Digital Twin 3D* | **`M4-U1`** | **Backend Refactoring (`Đóng PB-DEBT-06`):** Tách nhỏ các service lớn trong `repo-core` (`CoreApplicationService`, `FileTransferService`...) về chuẩn `≤ 280` dòng/file mà giữ nguyên 100% hành vi & test. | `repo-core` | `R2` | `100%` xUnit tests PASS, `0` file vượt ngưỡng cảnh báo kích thước, binary Core `0` leaks. |
| | **`M4-U2`** | **HMI ViewModel Refactoring (`Đóng PB-DEBT-08`):** Tách gọn `KioskShellViewModel` và dọn sạch cấu trúc ViewModel theo domain feature. | `repo-hmi` | `R2` | `56/56` PNG parity + toàn bộ HMI & Cross-Process E2E tests PASS. |
| | **`M4-U3`** | **Cổng Tích hợp Project `3D Machine Simulation`:** Cắm module/package 3D Simulation của chủ dự án vào `PB01-PREVIEW` & `PB09`, truyền trực tiếp `TelemetryFrame` `16-Slot` + `MachineSettings` ở `60 FPS`. | `repo-contracts`, `repo-core`, `repo-hmi` | `R2` | Xác nhận đồng bộ chuyển động thời gian thực 60 FPS giữa `VirtualPlcModbusTwin` và cảnh máy 3D `Dual Y1–Y2`, giữ giới hạn VRAM `≤ 128 MB`. |
| **`M5`**<br>*Tự Động Hóa Nâng Cao & Nghiệm Thu Máy Thật* | **`M5-U1`** | Bộ tính bảng Cam đỡ tôn tự động (`SheetFollowerCamCalculator`), động học cữ 6 trục `Delta-X1/X2, R1/R2` và chu trình đo góc chấn bù `AngleCheckReHit` trong `Pressbrake.Calculation` & `Application`. | `repo-core`, `repo-hmi` | `R2` | Unit tests toán học lượng giác Cam & bài test E2E chu trình Robot 6 bước trên `VirtualPlcTwin` PASS. |
| | **`M5-U2`** | **Bench Test Tủ Điện `SMC606-IEC` Không Cơ Khí (`H0 → H2`):** Kiểm chứng truyền thông thật `192.168.1.3:502`, mạch cắt cứng `STO`, phanh 24V, `RS485` Drive và `EzLatch` trên bàn thí nghiệm *(yêu cầu bạn cấp quyền riêng `hardware_authorized = true`)*. | `pressbrake-docs`, `repo-hardware` | **`R3`** | Hồ sơ đo sóng `CODESYS Trace` & biên bản an toàn `H0–H2` được bạn ký duyệt. |
| | **`M5-U3`** | **Nghiệm Thu Máy Thật & Hiệu Chuẩn Vật Lý (`H3 → H5` & `E5 / PB-GAP-23`):** Chạy không tải $\rightarrow$ có tải, thu thập mẫu chấn thật nạp `PHYSICAL_VERIFIED` đóng các ca `NOT_RUN` cuối cùng. | `pressbrake-docs`, `repo-core` | **`R3`** | Hoàn tất nghiệm thu sản phẩm công nghiệp. |

---

## 3. Năm Quy Tắc Kỷ Luật Sắt Chống Nợ Kỹ Thuật (`Zero-Debt Guardrails`)

1. **Trần Kích Thước & Chống Nén Ngang (`Modularity Hard Cap`):**
   - Mọi file mã nguồn mới tạo trong Phase 2 (`.cs`, `.st`, `.py`) **BẮT BUỘC `≤ 280` dòng**, độ dài trung bình dòng **`≤ 115` ký tự**, dòng dài nhất **`≤ 180` ký tự** *(nghiêm cấm lách luật trần 280 dòng bằng cách nhồi nhiều câu lệnh trên 1 dòng ngang!)*. Được kiểm tự động bởi `scripts/gate_phase2.py`.
2. **Không Sửa Tay File Sinh Tự Động (`Generated Files Read-Only`):**
   - Các file có đuôi `.g.cs` và `.g.st` chỉ được sinh từ `scripts/gen_smc606_registers.py`. Sửa tay sẽ bị cổng `--check` đánh rớt ngay lập tức.
3. **Hàng Rào Phạm Vi (`Scope Fence`):**
   - Mỗi Work Order liệt kê chính xác mảng `files_allowed`. Agent thực thi chạm ra ngoài danh sách này mà chưa xin phép sẽ bị `gate_phase2.py --unit <ID>` báo lỗi `SCOPE_VIOLATION`. Mọi phát hiện ngoài phạm vi phải ghi vào [DEBT.md](../../DEBT.md).
4. **Cổng Kiểm Chứng Kép Bắt Buộc Trước Mọi Commit:**
   - Bắt buộc chạy xanh cả 2 cổng:
     1. `powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict` *(bảo vệ toàn bộ di sản Phase 1, 29 UI baselines, 13 file khóa, ranh giới 5 repo, build/test Release & zero-leak)*;
     2. `<python> -B scripts/gate_phase2.py --unit <UNIT_ID>` *(kiểm tra Scope Fence, chống God-file, chống nén dòng ngang & kiểm tra an toàn mã PLC `.st`)*.
5. **Ranh Giới Phần Cứng Bất Khả Xâm Phạm:**
   - Từ `M0` đến hết `M5-U1`, cờ `hardware_authorized` giữ cứng bằng **`false`**. Mọi bài test `Modbus TCP` đều chạy với `127.0.0.1` (`VirtualPlcModbusTwin`), tuyệt đối không quét hay gửi gói tin ra IP phần cứng thật `192.168.1.3` khi chưa có phê duyệt bằng văn bản của chủ dự án ở `M5-U2`.
