# Handoff Thực thi Kỹ thuật `/boost` — Triển khai `G2` $\rightarrow$ `G3` $\rightarrow$ `G4` (`UI-V2 Delem DA-69S 1920×1080 Responsive`)

- **Ngày chốt Handoff Thiết kế `G1`:** `2026-12-06`
- **Trạng thái Thiết kế `UI-V2`:** **`11/11` Baselines `B01` đã đóng băng SHA-256 (`0` mục pending)** tại `docs/ui-v2-da69s/docs/APPROVALS.md`.
- **Master Roadmap & State Tracker (ĐỌC ĐẦU TIÊN):**
  1. [UI-V2-DA69S-MASTER-ROADMAP.md](../UI-V2-DA69S-MASTER-ROADMAP.md)
  2. [ui-v2-da69s-milestones.json](../../roadmap/ui-v2-da69s-milestones.json)
  3. [G0-ARCHITECTURE-AND-PARITY-SPEC.md](G0-ARCHITECTURE-AND-PARITY-SPEC.md)
  4. [G0-PARITY-DISPOSITION-MATRIX.json](G0-PARITY-DISPOSITION-MATRIX.json)
  5. [DISCREPANCY_LEDGER_UI_V2.md](DISCREPANCY_LEDGER_UI_V2.md)

---

## 1. Danh sách 11 Baselines `B01` Đã Đóng Băng (Implementation Authority)

Trích xuất thông số màu sắc, layout, SVG icons và rules cho từng màn hình bằng công cụ chuẩn của `inspire-implement`:

```powershell
$py = "C:\Users\Kamira Industries\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
$ext = "C:\Users\Kamira Industries\.gemini\config\plugins\brand-dev-kit\skills\inspire-implement\scripts\extract_inspire_spec.py"
& $py -B $ext --project-root docs/ui-v2-da69s --list
& $py -B $ext --project-root docs/ui-v2-da69s --screen DM06-AUTO
```

*(Lưu ý: Các file CSS/JS/HTML prototype làm việc chi tiết nằm tại `docs/ui-v2-da69s/docs/drafts/{g1-w1,g1-w2,g1-w3}/` để tham chiếu trực tiếp toàn bộ `--tokens`, `@media` 5-tier và 32+ vector SVG icons riêng biệt).*

| Thứ tự | Screen ID | Active Baseline | Quyết định phê duyệt | Prototype Tham chiếu |
|---|---|---|---|---|
| 1 | `DM-SHELL` | `B01` | `V2-APR-G1W1-01` | `docs/ui-v2-da69s/docs/drafts/g1-w1/G1-W1-PROTOTYPE.html` |
| 2 | `DM06-AUTO` | `B01` | `V2-APR-G1W1-02` | `docs/ui-v2-da69s/docs/drafts/g1-w1/G1-W1-PROTOTYPE.html` |
| 3 | `DM05-PROGRAM` | `B01` | `V2-APR-G1W1-03` | `docs/ui-v2-da69s/docs/drafts/g1-w1/G1-W1-PROTOTYPE.html` |
| 4 | `DM07-MANUAL` | `B01` | `V2-APR-G1W1-04` | `docs/ui-v2-da69s/docs/drafts/g1-w1/G1-W1-PROTOTYPE.html` |
| 5 | `DM01-PRODUCTS` | `B01` | `V2-APR-G1W2-01` | `docs/ui-v2-da69s/docs/drafts/g1-w2/G1-W2-PROTOTYPE.html` |
| 6 | `DM02-DRAWING` | `B01` | `V2-APR-G1W2-02` | `docs/ui-v2-da69s/docs/drafts/g1-w2/G1-W2-PROTOTYPE.html` |
| 7 | `DM03-TOOL-SETUP` | `B01` | `V2-APR-G1W2-03` | `docs/ui-v2-da69s/docs/drafts/g1-w2/G1-W2-PROTOTYPE.html` |
| 8 | `DM04-BEND-SEQ` | `B01` | `V2-APR-G1W2-04` | `docs/ui-v2-da69s/docs/drafts/g1-w2/G1-W2-PROTOTYPE.html` |
| 9 | `DM08-SETTINGS` | `B01` | `V2-APR-G1W3-01` | `docs/ui-v2-da69s/docs/drafts/g1-w3/G1-W3-PROTOTYPE.html` |
| 10 | `DM09-MACHINE` | `B01` | `V2-APR-G1W3-02` | `docs/ui-v2-da69s/docs/drafts/g1-w3/G1-W3-PROTOTYPE.html` |
| 11 | `DM10-HELP` | `B01` | `V2-APR-G1W3-03` | `docs/ui-v2-da69s/docs/drafts/g1-w3/G1-W3-PROTOTYPE.html` |

---

## 2. Môi trường Máy Phát triển & Các Ràng buộc Bắt buộc

- **`.NET 10 SDK`:** `$env:DOTNET_ROOT = "$env:LOCALAPPDATA\Microsoft\dotnet"` (`C:\Users\Kamira Industries\AppData\Local\Microsoft\dotnet\dotnet.exe`).
- **Python (`inspire-venv`):** `C:\Users\Kamira Industries\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe`.
- **Ranh giới Bất biến (Cấm Vi phạm):**
  1. **Không sửa đổi** `AGENTS.md`, `docs/APPROVALS.md` (V1), `docs/approved/` (`5.675` file V1) hay bất kỳ file nào trong `scripts/lock_rules.py` (`13/13 PASS`).
  2. **Không xóa bất kỳ file nào** nếu chưa giải thích rõ và được chủ dự án phê duyệt xóa tường minh.
  3. **Giữ cứng `hardware_authorized = false`** trên toàn bộ code, config và test.
  4. **Giới hạn độ dài file code:** Mọi file `.cs` / `.axaml` / `.py` mới hoặc chỉnh sửa phải **`<= 280` dòng/file**.
  5. **Cấm dùng `<Viewbox>` bao toàn cửa sổ HMI:** Triển khai `ResponsiveViewportService` trên Avalonia 11 theo 5 Tier (`1920×1080`, `1600×900`, `1366×768` chạy `DA-69S` 3-Zone Widescreen; `1280×800`, `1280×1024` chạy `DA-69T` 2-Band Compact Stack), giữ OpenGL 3D framebuffer render đúng pixel vật lý 1:1.
  6. **Khởi chạy GUI tương tác trên Windows:** Luôn mở qua `brand-windows-desktop` `App(mode="launch_executable", ...)` theo skill `windows-desktop-use` để cửa sổ hiển thị thật trên `Desktop 1` (không bị ẩn trong background job của PowerShell).

---

## 3. Thứ tự Thực thi Kỹ thuật cho Phiên `/boost`

1. **Chặng `G2` (`G2-U1` $\rightarrow$ `G2-U3`):**
   - Sửa 2 lỗi runtime 3D hiện hữu (`HUD` giữ `Bend 1 (0 done)` sau one-shot `PLAY`, và bộ đếm `VRAM` tụt về `0.2 / 128 MB` sau gói `E22`).
   - Bổ sung pipeline đọc `.STEP` & trải phẳng tấm kim loại (`UP-01`), ma trận va chạm đa trạm dao, đảo/lật bước chấn (`UP-02`) và camera *Ghost Tool / Crease Highlight* (`UP-03`), khóa bằng bộ test định lượng `GB-01..GB-06`.
2. **Chặng `G3` (`G3-U1` $\rightarrow$ `G3-U5` — `brand-dev-kit:inspire-implement`):**
   - Triển khai `DesignSystem` + `ResponsiveViewportService` + `DelemShellView` trước (`G3-U1`), sau đó triển khai cuốn chiếu các chế độ `G3-U2..U5` với vòng review kép (`brand-spec-reviewer` + `brand-code-reviewer`), đảm bảo pass `scripts/gate_local.ps1 -Strict`.
3. **Chặng `G4` (`G4-U1` $\rightarrow$ `G4-U2` — `brand-dev-kit:inspire-debug` + `windows-desktop-use`):**
   - Khởi chạy thật bộ 3 tiến trình (`Sidecar 3D + Virtual-PLC Core + Avalonia HMI`), chụp và thao tác kiểm định độc lập đủ **11/11 màn hình × 5 độ phân giải × `VI/EN`**, điền bằng chứng đạt `100% LEVEL-0` vào [DISCREPANCY_LEDGER_UI_V2.md](DISCREPANCY_LEDGER_UI_V2.md), rồi đóng gói self-contained bundles `win-x64` & `linux-x64`.
