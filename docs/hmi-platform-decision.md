# Chọn nền tảng HMI và lập implementation plan — hmi-platform-decision

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: RESEARCH_DESIGN. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP24](drafts/v0.1/gap18-42/GAP-24.md). Không là kết quả thực hiện sản phẩm/máy.

## Đề xuất nền tảng để duyệt

| Model cụ thể | Bằng chứng phần cứng/phần mềm | Đánh giá |
|---|---|---|
| BeckhoffCP2713-0030 | 12.1inch1280x800,multi-touch,Atomx6,Win11IoT2024LTSC option,8GB option | **Ưu tiên đề xuất** cho app code-native;chưa đặt mua/chưa thửSMC |
| BeckhoffCP2713-0010 | Cùng nhóm panel,Windows10IoT options,đờiCPU cũ | Phương án dự phòng,cần kiểm runtime/performance/lifecycle theo order |
| WeintekcMT2128X | 12.1inch1024x768,resistive,EasyBuilderPro6.08.01+,CODESYS option | HMI hãng;khác viewport và chưa có bằng chứng deploy WPF/custom engine,không ưu tiên |

Nguồn:[0030](https://www.beckhoff.com/en-gb/products/ipc/panel-pcs/cp2xxx-cp3xxx-multi-touch-panel-pcs/cp27xx-0030.html),[0010](https://www.beckhoff.com/en-gb/products/ipc/panel-pcs/cp2xxx-cp3xxx-multi-touch-panel-pcs/cp27xx-0010.html),[cMT2128X](https://dl.weintek.com/public/cMT/eng/Datasheet/cMT2128X_Datasheet_ENG.pdf). Đây là so kỹ thuật theo nguồn hãng,không khuyến nghị mua kèm giá/tồn kho. Dedicated panel vẫn là lựa chọn của user;không thay bằng desktopPC đại trà.

**Runtime đề xuất:**C#/WPF.NET10LTS,Windowsx64,custom keypad/resourceVIEN và1280x800 design coordinate có DPI transform. WPF làWindows-only,[Microsoft](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/overview/)..NET10/Windows support phải khớp OS edition,[matrix](https://learn.microsoft.com/en-us/dotnet/core/install/windows);lifecycle hiện hành yêu cầu supported patch,[policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).

HMI không làm vòng điều khiển hard-real-time. Controller adapter cách ly;DLL khác bitness dùng bridge process **chỉ sau** xác minh ABI/header/library/firmware. Không giả LTSMC WindowsDLL chạy được trên RISC cMT hoặcLinux.

**Kiểm môi trường host đã chạy:**`dotnet --list-sdks`→8.0.303;runtime8.0.34 có,SDK10 không có. Chưa cài gì,không build.NET10,không panel simulator/touch/persistence/vendor connection. Trước scaffold cần SDK10+Desktop target pack,package lock và panel spike. Các gate là điều kiện triển khai,không ngăn review lựa chọn có điều kiện này.

## Quy tắc trình duyệt

### G24-R01 · Panel proposal

Propose Beckhoff CP2713-0030,12.1inch1280x800,multi-touch,Windows11 IoT Enterprise2024 LTSC option;8GB RAM option. No purchase or board/controller compatibility is implied by display specifications.

### G24-R02 · Alternatives

Compare CP2713-0010 Windows10IoT option and Weintek cMT2128X/EasyBuilder against code-authoring,custom engine,Unicode,storage,simulator and controller requirements. Dedicated HMI product does not prove arbitrary.NET/DLL deployment support.

### G24-R03 · Runtime proposal

Propose C#/WPF on supported.NET10 LTS,win-x64. WPF/XAML resources own VI/EN and custom keypad semantics;domain/calculation assemblies remain UI-independent. Framework choice is proposed for this bundle,not inherited from HTML drafts.

### G24-R04 · Toolchain gate

Observed host SDK is8.0.303 with desktop runtimes through8.0.34;no.NET10 SDK. Install/pin supported.NET10 SDK and restore packages only in later authorized implementation. Product build/simulator/touch tests are NOT_RUN.

### G24-R05 · Compatibility spike

Before full app verify panel OS/runtime,touch/capture,DPI/font Vietnamese,transaction persistence,powerloss procedure and allowed fake-transport integration. Vendor DLL ABI/calling convention/bitness must match verified header/binary;use isolated bridge if needed.

### G24-R06 · Lifecycle and licensing

Deployment is self-contained offline with version/manifest/migration/rollback evidence. OS/editor/runtime/package licences,device sizing and lifecycle must be checked for the actual order. No runtime timing claim for real-time motion control.

## Hợp đồng dữ liệu

panelModel, osEdition, displayPixels, touchType, runtimeTFM, sdkProbe, ABIStatus, licenseStatus. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Có nền tảng và công cụ được xác nhận đủ yêu cầu trước khi tạo source app.
- Implementation plan có đường dẫn/lệnh cụ thể từ môi trường thật, không chọn framework chỉ vì draft dùng HTML.

Dependency: PB-GAP-18, PB-GAP-19. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.
