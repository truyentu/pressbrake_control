# Báo cáo Đối chiếu Hình ảnh `28/28` UI/Service Baselines với `C46` (`B3-U5` — Cập nhật Chuẩn Inspire `LEVEL-0`)

- **Campaign / Milestone / Unit:** `CAMPAIGN-E1-E3` · `E3` (`Batch B3`) · `B3-U5` + **Inspire Strangler Remediation (`Wave 1 + Wave 2`)**
- **Repo / Branch / Commit:** `repo-hmi` · `e3/u6-bundles-acceptance-soak` · `b746fa88779aa04b3e331b670c224375fedf3075` (fast-forward từ `ui/inspire-strangler-golden-pb01` trên nền `8f03ebb4`)
- **Trình kiểm thử kết xuất & Pixel-Zone tự động:** [VisualBaselineAuditTests.cs](../../repo-hmi/tests/Pressbrake.Hmi.Tests/VisualBaselineAuditTests.cs) + [VisualParityAssertions.cs](../../repo-hmi/tests/Pressbrake.Hmi.Tests/VisualParityAssertions.cs) + [VisualWave2ParityAssertions.cs](../../repo-hmi/tests/Pressbrake.Hmi.Tests/VisualWave2ParityAssertions.cs) (`Avalonia.Headless` + `Skia`, `UseHeadlessDrawing = false`, `ThemeVariant.Light` phẳng công nghiệp, độ phân giải cứng `1280×800`)
- **Thư mục xuất ảnh (gitignored):** `repo-hmi/artifacts/screenshots/` (`56/56` file PNG `1280×800` + `visual-audit-manifest.json`, `100% MIGRATED_PARITY_VERIFIED`)

## 1. Tóm tắt Kết quả Kiểm toán `SKBitmap` Pixel-Zone & Live Windows Desktop QA
- **Độ phủ Baselines:** **`28/28` UI/Service baselines** đang có hiệu lực trong [APPROVALS.md](../APPROVALS.md) × **2 ngôn ngữ (`VI`, `EN`)** = **`56/56` ảnh chụp thực tế `1280×800`** đạt `MIGRATED_PARITY_VERIFIED` (+ kiểm chứng riêng `PB01-PREVIEW-2D3D` và các trạng thái tương tác `TouchKeypad`, `Copy Preview`, `Cycle Mode`, `NAV-MENU` 3 tầng, `Screen Cleaning`).
- **Kiểm tra kỹ thuật tự động (`56/56 PASS`, `VI != EN` trên cả `28/28` baselines):**
  - Kích thước PNG `IHDR` và `SKBitmap`: **`1280 × 800`** (`0` lệch kích thước), dung lượng từ **`34.999` bytes** (`PB07_EN.png`) đến **`87.959` bytes** (`PB02-PART-MENU_VI.png`), số màu phân biệt trên lưới lấy mẫu từ **`123` màu** đến **`330` màu**.
  - Kiểm định vùng điểm ảnh (`SKBitmap`) thực sự theo **4 họ giao diện đã duyệt** (tỷ lệ điểm tối legacy `#10141A` `< 2%` trên mọi màn hình):
    1. **Light Gray `#EEEEEE` + `100px` `#4C98A8` Left Rail + 19 SVG Icons:** `PB01` (hiển thị tên vật liệu đầy đủ từ thư viện), `NAV-MENU`, `PB02-PART-MENU`, `PB03`, `PB04`, `PB05`, `PB06`, `PB08`, `PB09`, `PB12`.
    2. **Full-Width Explorer `#F0F3F2` (`0px` Left Rail, dải trên/dưới `#4C98A8` `28px`):** `PB02`, `TRANSFER`, `BACKUP-RESTORE`.
    3. **CybTouch Sky-Blue `#A9C5DF` + `100px` `#4C98A8` Left Rail:** `PB07`, `PB07-CUSTOM`, `PB10`, `PB11`, `PB11-P1..P6`, `PB11-CLOCK`.
    4. **Service Ice-Slate `#D9E4E8` + `64px` `#4C98A8` Slim Rail + nút `↶` `(10, 716)`:** `INFORMATION`, `STATISTICS`, `SERVICE-LOGS`, `PARAMETERS-QUIT`.
  - Đã kiểm chứng trực tiếp cửa sổ chạy thật qua **Windows Desktop Use (`dxcam` `1280×800`)** kết nối NamedPipe tới `Pressbrake.Core.exe --transport=fake` ([DISCREPANCY_LEDGER.md](DISCREPANCY_LEDGER.md) · [INSPIRE_LOOP_STATE.json](INSPIRE_LOOP_STATE.json)).

## 2. Ghi nhận Trung thực các Khác biệt Có Chủ đích Đã Phê duyệt (`Approved Deltas`)
1. **`Delta D2` (`PB01-B03` `C37` — Overlay Xem trước `2D/3D` theo yêu cầu):** Nút mở `Pb01Preview2D3DSurfaceView` (`Skia 2D` / `OpenGL 3D`, trần `128 MB` GPU + tự động hạ cấp `2D-only`) giữ nguyên cấu trúc màn hình số `PB01-B03` và bảo toàn `ReturnTicket`.
2. **`Delta D4` (`GAP18-42-BATCH-B01` `C46` — Nhãn Nguồn gốc Mô phỏng & Tư vấn An toàn Bắt buộc):** Hiển thị rõ `MÔ PHỎNG` / `SIMULATION`, `SIM_ONLY`, `DEMO_CALIBRATION`, lực chấn `[ESTIMATED_ADVISORY]`, va chạm `SIM_2D_COLLISION_ADVISORY`, `Pump = N/A` (`STATISTICS`), xuất RAM `DEMO_SERVICE_LOGS/1` (`SERVICE-LOGS`), và khóa cứng `[NO_SCHEMA]` cho tham số máy thật (`PARAMETERS-QUIT`).

## 3. Bảng Đối chiếu Đủ `28/28` UI/Service Baselines (`VI` & `EN` — `b746fa8`)
| # | Baseline ID | Active Package | Ảnh `VI` (`1280×800`) | SHA-256 (`VI`, 12 ký tự đầu) | Ảnh `EN` (`1280×800`) | SHA-256 (`EN`, 12 ký tự đầu) | Trạng thái |
|---|---|---|---|---|---|---|---|
| 1 | `PB01` | `PB01-B03` (`C37`) | `PB01_VI.png` (`68.263 B`) | `030e1b81b287` | `PB01_EN.png` (`68.123 B`) | `f68b798e5765` | `PASS` (`LEVEL-0`, `Delta D2, D4`) |
| 2 | `NAV-MENU` | `NAV-MENU-B01` (`C14`) | `NAV-MENU_VI.png` (`66.252 B`) | `8c7302987a57` | `NAV-MENU_EN.png` (`64.108 B`) | `6b3942790f1b` | `PASS` (`LEVEL-0`) |
| 3 | `PB02` | `PB02-B02` (`C39`) | `PB02_VI.png` (`46.499 B`) | `8c14e1f024e0` | `PB02_EN.png` (`41.777 B`) | `53cf36987dcb` | `PASS` (`LEVEL-0`) |
| 4 | `PB02-PART-MENU` | `PB02-PART-MENU-B01` (`C13`) | `PB02-PART-MENU_VI.png` (`87.959 B`) | `b31b4b7e95cb` | `PB02-PART-MENU_EN.png` (`78.968 B`) | `90ac7d718486` | `PASS` (`LEVEL-0`) |
| 5 | `PB03` | `PB03-B03` (`C35`) | `PB03_VI.png` (`58.291 B`) | `656c5a515239` | `PB03_EN.png` (`56.644 B`) | `6dfccd0a2fb5` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 6 | `PB04` | `PB04-B02` (`C35`) | `PB04_VI.png` (`82.970 B`) | `4281a18c3e39` | `PB04_EN.png` (`83.503 B`) | `984b6b4df6c5` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 7 | `PB05` | `PB05-B04` (`C39`) | `PB05_VI.png` (`56.939 B`) | `32818e1e7e0e` | `PB05_EN.png` (`55.073 B`) | `caa6c6120154` | `PASS` (`LEVEL-0`) |
| 8 | `PB06` | `PB06-B03` (`C39`) | `PB06_VI.png` (`59.381 B`) | `d5fecc307deb` | `PB06_EN.png` (`57.003 B`) | `cb1b5a8d68f3` | `PASS` (`LEVEL-0`) |
| 9 | `PB07` | `PB07-B02` (`C29`) | `PB07_VI.png` (`37.239 B`) | `ed0ed5a808b4` | `PB07_EN.png` (`34.999 B`) | `47c84faf482e` | `PASS` (`LEVEL-0`) |
| 10 | `PB07-CUSTOM` | `PB07-CUSTOM-B02` (`C30`) | `PB07-CUSTOM_VI.png` (`48.862 B`) | `bfc7b43a736a` | `PB07-CUSTOM_EN.png` (`46.222 B`) | `2aa940da6a80` | `PASS` (`LEVEL-0`) |
| 11 | `PB08` | `PB08-B01` (`C27`) | `PB08_VI.png` (`75.384 B`) | `d8dd25844746` | `PB08_EN.png` (`74.706 B`) | `6d88ac3a15d2` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 12 | `PB09` | `PB09-B04` (`C36`) | `PB09_VI.png` (`35.727 B`) | `c9ace87e335e` | `PB09_EN.png` (`35.704 B`) | `59827ae28a93` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 13 | `PB10` | `PB10-B02` (`C36`) | `PB10_VI.png` (`57.573 B`) | `879b156cf500` | `PB10_EN.png` (`56.452 B`) | `9e26e86cb39f` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 14 | `PB11` | `PB11-B01` (`C20`) | `PB11_VI.png` (`57.343 B`) | `f05ada3ec7f5` | `PB11_EN.png` (`56.041 B`) | `8415655656fb` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 15 | `PB11-P1` | `PB11-P1-B02` (`C33`) | `PB11-P1_VI.png` (`57.343 B`) | `f05ada3ec7f5` | `PB11-P1_EN.png` (`56.041 B`) | `8415655656fb` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 16 | `PB11-P2` | `PB11-P2-B02` (`C33`) | `PB11-P2_VI.png` (`48.809 B`) | `431f1ecc4aa7` | `PB11-P2_EN.png` (`47.405 B`) | `1d79b79121f4` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 17 | `PB11-P3` | `PB11-P3-B02` (`C33`) | `PB11-P3_VI.png` (`38.133 B`) | `f9c1af156c6d` | `PB11-P3_EN.png` (`37.260 B`) | `21e865788bc5` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 18 | `PB11-P4` | `PB11-P4-B02` (`C33`) | `PB11-P4_VI.png` (`39.466 B`) | `434534e21bca` | `PB11-P4_EN.png` (`40.578 B`) | `ba37abe4c6d1` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 19 | `PB11-P5` | `PB11-P5-B02` (`C34`) | `PB11-P5_VI.png` (`46.628 B`) | `b229240d2a3a` | `PB11-P5_EN.png` (`44.819 B`) | `b2e4e4857cd2` | `PASS` (`LEVEL-0`) |
| 20 | `PB11-P6` | `PB11-P6-B02` (`C34`) | `PB11-P6_VI.png` (`55.978 B`) | `6fc38cab6a80` | `PB11-P6_EN.png` (`55.351 B`) | `1045a42c7baa` | `PASS` (`LEVEL-0`) |
| 21 | `PB11-CLOCK` | `PB11-CLOCK-B02` (`C33`) | `PB11-CLOCK_VI.png` (`38.994 B`) | `aa6698be8f68` | `PB11-CLOCK_EN.png` (`38.756 B`) | `20a5695e5333` | `PASS` (`LEVEL-0`) |
| 22 | `PB12` | `PB12-B02` (`C38`) | `PB12_VI.png` (`40.852 B`) | `468a07b32760` | `PB12_EN.png` (`41.016 B`) | `6e05dd15ea2d` | `PASS` (`LEVEL-0`) |
| 23 | `TRANSFER` | `TRANSFER-B01` (`C40`) | `TRANSFER_VI.png` (`50.592 B`) | `0ba01555aac1` | `TRANSFER_EN.png` (`47.268 B`) | `9fd2798226c9` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 24 | `BACKUP-RESTORE` | `BACKUP-RESTORE-B01` (`C41`) | `BACKUP-RESTORE_VI.png` (`70.924 B`) | `1aff2299e85e` | `BACKUP-RESTORE_EN.png` (`69.465 B`) | `cdada410dd9c` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 25 | `INFORMATION` | `INFORMATION-B01` (`C42`) | `INFORMATION_VI.png` (`78.246 B`) | `015b4227e3f7` | `INFORMATION_EN.png` (`79.222 B`) | `94993d392720` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 26 | `STATISTICS` | `STATISTICS-B01` (`C43`) | `STATISTICS_VI.png` (`63.889 B`) | `0c996224f904` | `STATISTICS_EN.png` (`61.328 B`) | `a6afb8a781ca` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 27 | `SERVICE-LOGS` | `SERVICE-LOGS-B01` (`C44`) | `SERVICE-LOGS_VI.png` (`68.152 B`) | `65a15ff5bcad` | `SERVICE-LOGS_EN.png` (`67.676 B`) | `331c81bc2a6c` | `PASS` (`LEVEL-0`, `Delta D4`) |
| 28 | `PARAMETERS-QUIT` | `PARAMETERS-QUIT-B01` (`C45`) | `PARAMETERS-QUIT_VI.png` (`50.913 B`) | `32a93774488d` | `PARAMETERS-QUIT_EN.png` (`46.232 B`) | `9211ead4551a` | `PASS` (`LEVEL-0`, `Delta D4`) |
