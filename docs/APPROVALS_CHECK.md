# Kiểm tra sổ phê duyệt

Ngày 08/11/2026. Trạng thái active đọc từ APPROVALS.md; các mốc dưới ghi lịch sử kiểm tra theo từng lần duyệt. Đây là kiểm tra tính toàn vẹn hồ sơ, không phải test UI hay motion.

- Registry: APPROVALS.md; PB01-B01, layout và function map APPROVED.
- 49 mục chức năng, phần OPEN/dependency giữ riêng; không duyệt nhầm binding sai của demo.
- Hash manifest/spec/layout và PDF nguồn khớp. Bảng người đọc khớp block dữ liệu trong cùng file.
- Công cụ chỉ đọc được đóng gói trong docs/tools để Codex tiếp nhận tự kiểm tra.

## Thử cơ chế phát hiện lệch

Các thử nghiệm dùng bản sao trong work, không sửa package approved thật.

- unchanged copy accepted: PASS
- approved spec drift rejected: PASS
- silent function manifest change rejected: PASS
- visible table/registry mismatch rejected: PASS

## Khi xuất hồ sơ

Publisher gọi kiểm tra approval trước khi copy và kiểm tra lại thư mục đích sau khi copy; giữ hash guard cho các chỉnh sửa riêng của người dùng. Không tự cập nhật hash để hợp thức hóa drift.

## Duyệt nối tiếp

PASS: thêm một trang được duyệt trong bản sao kiểm tra được chấp nhận mà không thay PB01. Dữ liệu thật vẫn chỉ có PB01 approved; công cụ không khóa cứng tất cả trang sau là chưa duyệt.

## C13 — component menu theo tên chương trình

Đã chốt PB02-PART-MENU-B01 với SPEC, hai ảnh giữ nguyên byte từ lượt duyệt và tám mục chức năng. Registry thêm component riêng, trong khi parent Programs PB02 giữ NOT_REVIEWED. Công cụ verify_approvals.py dùng cùng schema kiểm tra cả hai package. Không thay bất kỳ file PB01-B01 nào. Các nguồn/destination layouts và các dependency chưa được nâng scope.

## C14 — cấu trúc Menu hệ thống

NAV-MENU-B01 chốt SPEC, cây JSON và ba ảnh giữ nguyên byte. Registry thêm scope navigation riêng; không duyệt các trang con. Giữ năm mục OPEN có gate cho Quit, Parameters, Logs và hai customization. PB01-B01 và PB02-PART-MENU-B01 không đổi. Công cụ chỉ đọc verify_approvals.py xác minh các package và nguồn được pin; generator cũ đã có guard để không phát lại draft chưa duyệt lên trạng thái hiện hành.

## C15 — PB09 chỉ duyệt UI

PB09-B01 chốt 13 ảnh native, ảnh so sánh, UI_VARIANTS và SPEC; tổng 16 artifact. Registry dùng layout APPROVED / functions NOT_REVIEWED; manifest functions trống vì người dùng chưa duyệt hành vi. Đây là trường hợp approval UI-only, không được nâng thành duyệt P13 hoặc preview behavior. Công cụ verify_approvals.py kiểm tra package theo đúng scope. Các baseline đã chốt trước giữ nguyên.

## C16 — PB09 duyệt một phần chức năng

PB09-B02 kế thừa UI C15 nguyên byte và thêm năm rule MF08–MF12. Registry PARTIALLY_APPROVED, ghi rõ approved_function_ids và 15 unreviewed_function_ids. Công cụ kiểm tra đối chiếu hai tập ID với function inventory và FUNCTIONS.json, không cho nâng scope nhầm. Các package approved trước C16 được giữ nguyên, gồm PB09-B01. Kết quả kiểm tra bản xem hiện hành trong assets/pb09-functions/VALIDATION.json; đây là kiểm tra hồ sơ, không phải acceptance sản phẩm.

## C17 — hoàn tất function map PB09

PB09-B03 chốt đủ 20/20 mục; rule C16 và UI C15 giữ nguyên. FUNCTIONS.json khớp registry/manifest, có hai mục OPEN với HOLD_UNRESOLVED_PART (MF16/MF17), và deferred/capability gate riêng. Không còn ID chưa duyệt; các phụ thuộc kỹ thuật vẫn rõ. Công cụ kiểm tra scope cho full approval, atlas hiển thị đúng C16/C17 và rule/gate, nguồn và ảnh giữ hash. Lịch sử B01/B02 không sửa. Kết quả chỉ là kiểm tra hồ sơ, không nghiệm thu sản phẩm hoặc motion.

## C18 — duyệt toàn bộ PB10

PB10-B01 lưu 12 ảnh native, ảnh so sánh, SPEC/FUNCTIONS/REVIEW/UI_VARIANTS và DATA_SOURCES. Registry UI/function APPROVED, đủ 18 ID; data semantics/source plan đã chốt, các mapping/capability còn OPEN có gate riêng. Kiểm tra read-only đối chiếu manifest/artifact/nguồn; checker bản xem đối chiếu native/rule/gate với package active và không sửa ảnh/hash approved. Các package trước C18 giữ nguyên. Đây là kiểm tra hồ sơ, 60 acceptance sản phẩm vẫn NOT_RUN.
