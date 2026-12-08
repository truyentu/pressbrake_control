# Sổ Đối Soát Lệch Giao Diện & Kiến Trúc (`DISCREPANCY_LEDGER.md`)

- **Ngày kiểm toán lạnh (Dual Cold Triage):** 2026-11-24
- **Người kiểm toán:** Coordinator (`Carbon High`) — `brand-dev-kit:inspire-debug` + `brand-dev-kit:inspire-implement`
- **Nguồn chuẩn bất biến:** [APPROVALS.md](../APPROVALS.md) (`29/29` active baselines `PASS` qua `docs/tools/verify_approvals.py`, `5.675` file trong `docs/approved/` nguyên vẹn 100%)
- **Nhánh gốc `repo-hmi` được kiểm toán:** `e3/u6-bundles-acceptance-soak` (`8f03ebb4e67472f2df4db36d9ebf83c0c603ca66`)
- **Nhánh làm việc Strangler Seam mới:** `ui/inspire-strangler-golden-pb01` (chỉ tạo trên `repo-hmi`; giữ nguyên `repo-contracts`, `repo-hardware`, `repo-core`)

---

## 1. Kết Quả Kiểm Toán Trung Thực Bài Test Ảnh Cũ (`Anti-Fake-Audit`)

Tệp `repo-hmi/tests/Pressbrake.Hmi.Tests/VisualBaselineAuditTests.cs` báo cáo `PASS` cho `56/56` ảnh (`28` baselines × `VI/EN`), nhưng thực chất là **Fake Visual Audit** vì chỉ kiểm tra:
1. `bytes.Length > 5_000` (dòng 145)
2. Header PNG `1280 × 800` (dòng 146–154)
3. `sampledColors.Count >= 4` trên lưới bước nhảy 8px (dòng 155–164)

**Hệ quả:** Bài test hoàn toàn mù trước việc toàn bộ ứng dụng đang bật `ThemeVariant.Dark` (`HmiApp.cs:12`) với nền đen `#10141A` (`KioskShellWindow.cs:33`), dùng các nút chữ mặc định của `FluentTheme` xếp thành 4 hàng ngang ở góc trên trái (để trống >75% màn hình), thiếu 100% thanh điều hướng dọc màu xanh cổ vịt `#4C98A8`, thiếu thanh trạng thái trên/dưới, thiếu toàn bộ 13 biểu tượng SVG cơ khí chấn tôn và thiếu bố cục ô công nghiệp ở đáy màn hình.

---

## 2. Kết Quả Quét Cấu Trúc & God-File (`audit_modularity.py`)

Quét toàn bộ workspace ghi nhận **`60 FAIL`** trên `102` file sản xuất:
- **`FLAT_SCREEN_DIRECTORY` (`1 FAIL`):** `repo-hmi/src/Pressbrake.Hmi.Avalonia/Pages/` chứa **`44` file UI/VM** trong một thư mục phẳng (vượt trần `<= 12` file).
- **`GOD_FILE_OR_DENSE_PACKING` trong `repo-hmi` (`47 FAIL`):**
  - `Shell/KioskShellViewModel.cs`: `345` dòng nhưng nặng **`49.11 KB`** (`> 22 KB`), `avg_chars_per_line = 144.4 > 120` (`49` dòng dài `> 240` ký tự do nhồi nhiều câu lệnh trên 1 dòng).
  - `Shell/MessageCenterStore.cs`: `30.69 KB`; `Pages/Pb08CorrectionsViewModel.cs`: `418` dòng / `35.63 KB`; `Pages/Pb05PunchesViewModel.cs`: `29.38 KB`; `Pages/ParametersQuitViewModel.cs`: `355` dòng / `26.51 KB`; `Pages/Pb11CustomizationViewModel.cs`: `26.07 KB`; `Pages/TransferViewModel.cs`: `25.48 KB`; `Pages/ServiceLogsViewModel.cs`: `24.36 KB`.
  - Hầu hết các file `*View.cs` (gồm cả `KioskShellWindow.cs`, `Pb01NumericalView.cs`, `TouchKeypadOverlayView.cs`) vi phạm `avg_chars_per_line > 120` hoặc `lines_gt_240_chars >= 5`.
- **Nợ ngoài phạm vi đã khóa vào `DEBT.md` (không sửa lan man trong đợt UI):**
  - `PB-DEBT-06`: 11 file backend trong `repo-core` và `repo-hardware` (`CoreApplicationService.cs` 866 dòng, `Smc606FakeTransport.cs` 425 dòng...).
  - `PB-DEBT-07`: `docs/PROJECT_STATUS.md` (833 dòng, giữ nguyên do validator lịch sử `C39`/`C45` kiểm trực tiếp nội dung).

---

## 3. Phân Loại Độ Lệch Thực Tế (`LEVEL-0..3`) Toàn Bộ 28 Baselines UI/Service

Đối chiếu ảnh chụp cửa sổ chạy thật trên Windows Desktop (`triage-live-pb01-before.png`, màn hình `1600×900`) và bộ ảnh chụp hiện tại trong `repo-hmi/artifacts/screenshots/` với `docs/approved/`:

| Nhóm | Baselines | Mức độ lệch | Lý do khách quan theo tiêu chuẩn `inspire-debug` | Phạm vi xử lý |
|---|---|---|---|---|
| **Shell & Navigation** | `NAV-MENU` (`NAV-MENU-B01`) | **`LEVEL-3 (REBUILD_VIEW)`** | Đang vẽ trang đen toàn màn hình với 4 nút xám thay vì menu ngữ cảnh màu xanh `#4B97A7` rộng `444px` neo sát thanh trái (`x=100`, `top=572/444`, viền `#929B9B`, nút `↩` tầng con) đè trên lớp mờ `#00000088` của màn hình gọi. | **Phiên 1 (Unit 0)** |
| **Golden Screen & Part Menu** | `PB01` (`PB01-B03`), `PB02-PART-MENU` (`PB02-PART-MENU-B01`) | **`LEVEL-3 (REBUILD_VIEW)`** | Đang vẽ nền tối `#10141A` + dải nút chữ `PB03..PB10`, thiếu nền công nghiệp `#EEEEEE`, thanh trái `#4C98A8` (`100×800`, nút tròn `PB`, tam giác Next/Prev, Status `⇅`, Menu `▤`, đồng hồ), thanh thông báo trên/dưới `#4C98A8`, 13 icon SVG cơ khí (góc `α`, dao, cối, ngón cữ, `X/R/Z1/Z2`, `Up`, `List`, `Gauge`, `Attributes`), cụm `F1–F4`, ô `INDEX/START/STOP` `#16C510`, keypad sáng `#F8F8F5` và menu Part 8 hàng `#4B97A7` (`507px` tại `x=100, y=244`). | **Phiên 1 (Unit 1 — Dừng tại Golden Screen Gate)** |
| **Vận hành Cốt lõi còn lại** | `PB02`, `PB03`, `PB04`, `PB05`, `PB06`, `PB07`, `PB07-CUSTOM`, `PB08`, `PB09`, `PB10`, `PB12` | **`LEVEL-3 (REBUILD_VIEW)`** | Nằm trong thư mục phẳng `Pages/` (`44` file), dùng chung theme tối `#10141A` và nút chữ thô, lệch >30% bố cục vùng và thiếu icon/chrome công nghiệp. | Đợt sau (sau khi người dùng duyệt Golden Screen Gate) |
| **Preferences & Service** | `PB11`, `PB11-P1..P6`, `PB11-CLOCK`, `TRANSFER`, `BACKUP-RESTORE`, `INFORMATION`, `STATISTICS`, `SERVICE-LOGS`, `PARAMETERS-QUIT` | **`LEVEL-3 (REBUILD_VIEW)`** | Nằm trong thư mục phẳng `Pages/`, nền tối `#10141A`, thiếu khung giấy xanh sáng `#ACCDE7` (`PB11*`) / khung bảng `#F1F4F1` (`TRANSFER`, `SERVICE*`) và chrome `#4D99A9`. | Đợt sau (sau khi người dùng duyệt Golden Screen Gate) |

---

## 4. Context Fit Matrix & Micro-Spike (Giải Quyết Uncertainty Triggers Trước Khi Chốt Kế Hoạch)

### 4.1 Ba Điểm Khó Kỹ Thuật Đã Phát Hiện
1. **Trigger 1 (Avalonia 11.3 SVG Path & `FluentTheme` Chrome Override):** Gói `Pressbrake.Hmi.Avalonia.csproj` khóa `RestorePackagesWithLockFile=true` và không cài thư viện SVG ngoài; đồng thời `FluentTheme` tự động áp padding, bo góc và màu hover tối làm hỏng các ô công nghiệp phẳng và cắt chữ `64px`/`44px`.
2. **Trigger 3 (Tương thích ngược `54/54` xUnit Headless Tests khi dựng Strangler Seam):** 12 file test hiện hữu gọi trực tiếp `Assert.IsType<Pb01NumericalView>(MainPageHost.Presenter.Child)`, `Assert.IsType<NavMenuView>(...)`, `Assert.IsType<TouchKeypadOverlayView>(...)` và `FindControl<Button>("Bg_CX" | "Pb01_SystemMenuBtn" | "ListPb03Button" | ...)`. Nếu đổi kiểu gốc của `MainPageHost.Presenter.Child`, 12 bộ test sẽ gãy ngay lập tức.
3. **Trigger 1 (Vị trí cửa sổ `1280×800` trên màn hình Windows `1600×900`):** Ảnh chụp thực tế `triage-live-pb01-before.png` cho thấy khi cửa sổ `SystemDecorations.None` mặc định căn giữa ở `y=130`, đáy cửa sổ (`y=930`) bị thanh Taskbar Windows (`y=860..900`) che mất 30px thanh trạng thái dưới.

### 4.2 Ma Trận Đối Chiếu Ràng Buộc Dự Án (3-Column Context Fit Matrix)

| Vấn đề | Mẫu tham khảo bên ngoài (Avalonia 11 Docs) | Ràng buộc dự án `pressbrake` | Quyết định thích nghi + Kiểm chứng Micro-Spike |
|---|---|---|---|
| **Vector SVG cơ khí** | Dùng gói `Avalonia.Svg.Skia` hoặc khai báo `<StreamGeometry>` trong XAML. | Khóa `packages.lock.json`, cấm thêm gói lạ, code-first C# đồng nhất, trần file `<= 300` dòng / `<= 18 KB`. | Dùng trực tiếp `Avalonia.Media.StreamGeometry.Parse(d)` kết hợp `Viewbox` + `Canvas` (`85×80` / `95×100`) trong `DesignSystem/Icons/`. Đã chạy Micro-Spike xác nhận `19/19` chuỗi `<path>` của `PB01-B03` parse và render chính xác trên Skia. |
| **Vô hiệu hóa chrome tối `FluentTheme`** | Viết `Style` ghi đè từng pseudo-class `:pointerover` / `:pressed`. | `FluentTheme` vẫn cần giữ cho các trang legacy `PB02..PARAMETERS-QUIT` chưa chuyển đổi, trong khi màn hình mới phải phẳng tuyệt đối đúng mã màu Hex `panel.css`. | Chuyển `HmiApp` sang `ThemeVariant.Light` cho các màn đã di cư hoặc cấp `ControlTheme(typeof(Button))` phẳng dùng `[~Border.BackgroundProperty] = new TemplateBinding(Button.BackgroundProperty)` trong `DesignSystem/Tokens/IndustrialControlThemes.cs`. |
| **Strangler Seam vs `Assert.IsType` trong 54 bài test** | Tạo View mới hoàn toàn và đổi `DataTemplate` trong `App`. | Phải giữ `54/54` bài test xanh 100% mà không nhồi code mới vào `Pages/`. | Đặt toàn bộ kiến trúc mới tại `DesignSystem/`, `Shell/{Chrome,Registry,Overlays}/`, `Features/{Numerical,Navigation}/` đăng ký qua `IScreenModule`; biến `Pages/Pb01NumericalView.cs` và `Pages/NavMenuView.cs` thành vỏ ủy quyền siêu mỏng (`<= 45` dòng, chia sẻ `NameScope`) bọc `Pb01ScreenView` và `NavMenuScreenView`. |
| **Chống che đáy cửa sổ khi Live QA trên màn `1600×900`** | Chạy fullscreen hoặc căn giữa màn hình. | Kiosk thực tế `1280×800` không viền, nhưng máy dev `1600×900` có Taskbar ở `y=860`. | Bổ sung cờ `--qa-window` (và hỗ trợ `--qa-seed-demo` chỉ cho phiên kiểm thử trực quan độc lập) đặt `WindowStartupLocation = Manual`, `Position = PixelPoint(40, 20)` để toàn bộ vùng `[40, 20, 1320, 820]` hiển thị trọn 100% `1280×800` pixel thực không đụng Taskbar. |


---

## 5. Kết Quả Khắc Phục Toàn Diện (`Wave 1 + Wave 2` — `28/28 LEVEL-0`)

- **Nhánh `repo-hmi`:** `ui/inspire-strangler-golden-pb01` (`217ee56..b746fa8`, 8 commits nguyên tử; `repo-contracts`, `repo-hardware`, `repo-core` giữ nguyên 100%).
- **Quyết định tại Golden Screen Gate (đã áp dụng ở `2ca72d3`):** Hiển thị tên vật liệu đầy đủ từ thư viện `MaterialLibraryStore` (`S235JR 3mm ...`) đồng nhất trên `PB01` và `NAV-MENU`.
- **Kiến trúc Strangler Seam đạt chuẩn `audit_modularity.py` (`fail: 0, warn: 0` trên toàn bộ 36 file mới):**
  - `DesignSystem/{Tokens,Icons,Controls}/`: Bảng màu chuẩn công nghiệp (`#4C98A8`, `#EEEEEE`, `#F0F3F2`, `#A9C5DF`, `#D9E4E8`, `#F8F8F5`), theme phẳng khử sạch `FluentTheme` tối, 19 vector SVG cơ khí, `IndustrialModalCard`.
  - `Shell/{Chrome,Overlays,Registry}/`: 3 khung không gian làm việc (`IndustrialShellChromeView` `100px` rail, `ExplorerTopBottomFrameView` `0px` rail, `ServiceSlimChromeView` `64px` slim rail + `↶` `(10, 716)`), `DynamicScopeBinder`, `IndustrialKeypadDialogView` và `NavMenuSurfaceView`.
  - `Features/{Numerical,Navigation,Bending,Tooling,Materials,Operations,Preferences,Service}/`: Toàn bộ `28/28` baselines UI/Service + `PB01-PREVIEW-2D3D` đạt `LEVEL-0` ở độ phân giải `1280×800` (`VI` & `EN`), còn `Pages/*View.cs` được rút gọn thành các vỏ ủy quyền mỏng (`<= 55` dòng) bảo toàn 100% tương thích ngược với bộ test hiện hữu mà không xóa bất kỳ file nào.
- **Kiểm chứng Hình ảnh Tự động & Thực tế:**
  - `VisualBaselineAuditTests` + `VisualParityAssertions` + `VisualWave2ParityAssertions`: `56/56` ảnh `VI/EN` đạt `MIGRATED_PARITY_VERIFIED` (`0` màn hình legacy còn sót), `VI != EN` SHA-256 trên cả `28/28` baselines, kiểm định `SKBitmap` pixel-zone theo đúng 4 họ giao diện đã duyệt.
  - **Windows Desktop Use (`dxcam` `1280×800`):** Chạy thật `Pressbrake.Core.exe --transport=fake` + `Pressbrake.Hmi.Avalonia.dll --qa-window --qa-seed-demo --lang=VI`, nhập PIN mở khóa `Service` qua Local IPC thật và chụp kiểm chứng trực tiếp xuyên suốt các màn hình `PB01..PB12`, `TRANSFER` và nhóm `Service`.
