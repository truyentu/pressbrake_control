# Bộ tham chiếu UI máy chấn - catalogue v0.1

Ngày 08/11/2026. Nguồn chính R01: CybTouch 15PS Win / VisiTouch V1.6, January 2024. Đã kiểm kê 96 trang, lập 30 nhóm, 98 trạng thái/biến thể, 114 thao tác và 146 mục dữ liệu theo nhóm. Đây là hồ sơ tham chiếu để duyệt thiết kế, chưa là đặc tả sản phẩm đã chốt.

## Bắt đầu

1. Người dùng mở [bản xem có ảnh](CATALOGUE.html), rồi đọc [USER_REVIEW.md](USER_REVIEW.md) để xem lựa chọn dạng số trước đã chốt và các quyết định còn lại.
2. Codex đọc [CODEX_HANDOFF.md](CODEX_HANDOFF.md), catalogue và luồng; sau đó **thực sự mở PNG** của từng nhóm đang làm.
3. Đọc [câu hỏi còn mở](OPEN_QUESTIONS.md) trước khi suy thành quy tắc sản phẩm.

## Phạm vi sản phẩm đã chọn

Dạng số trước; cả Y/Y1-Y2 với X/R/Z1/Z2; chuyển Việt/Anh và mm; tính góc-độ sâu/bù thật với air bending trước. Xem [NUMERICAL_UI_SCOPE](../NUMERICAL_UI_SCOPE.md) và [CALCULATION_REQUIREMENTS](../CALCULATION_REQUIREMENTS.md). Thuật toán và thiết kế đích chưa được duyệt.

## Nội dung

| Hồ sơ | Công dụng |
| --- | --- |
| [SCREEN_CATALOG.md](SCREEN_CATALOG.md) | 30 nhóm và link đặc tả từng nhóm |
| [NAVIGATION.md](NAVIGATION.md) | 10 luồng, điều kiện, dữ liệu, nhánh còn thiếu |
| [FUNCTION_MATRIX.csv](FUNCTION_MATRIX.csv) | 114 thao tác có nguồn và tác động |
| [DATA_DICTIONARY.csv](DATA_DICTIONARY.csv) | 146 mục dữ liệu; khóa chỉ dùng cho tài liệu |
| [STATE_INDEX.md](STATE_INDEX.md) / [JSON](STATE_INDEX.json) | Trạng thái có ảnh và text-only |
| [PAGE_INDEX.md](PAGE_INDEX.md) / [JSON](PAGE_INDEX.json) | Trang vật lý, nhãn in, ảnh và nhóm liên quan |
| [VISUAL_INDEX.md](VISUAL_INDEX.md) | Contact sheets để tìm ảnh |
| [VISUAL_GUIDE.md](VISUAL_GUIDE.md) | Bố cục, màu đo từ ảnh mẫu và cách đối chiếu hình thức |
| [ASSET_MANIFEST.json](ASSET_MANIFEST.json) | PDF/PNG hash, kích thước, xref, vị trí hình |
| [SOURCE_MAP.json](SOURCE_MAP.json) | Mapping nhóm-trang-ảnh; giữ metadata pilot cũ |
| [REVIEW_COVERAGE.md](REVIEW_COVERAGE.md) | Những gì đã đọc/xem và giới hạn |
| [VALIDATION_REPORT.md](VALIDATION_REPORT.md) | Kiểm tra liên kết, ảnh, cấu trúc và đồng bộ |
| [DELEM_CROSSCHECK.md](DELEM_CROSSCHECK.md) | Sáu trang Delem đối chiếu, không trộn semantics |
| [USER_REVIEW.md](USER_REVIEW.md) | Các quyết định cần anh bổ sung theo thứ tự |
| [OPEN_QUESTIONS.md](OPEN_QUESTIONS.md) | Khoảng trống nguồn, quyết định sản phẩm, khảo sát kỹ thuật |

## Cách đọc bằng chứng

- `image-observation`: nhìn thấy trong hình, chưa chứng minh tương tác thực.
- `manual-text`: hành vi được manual mô tả, chưa chạy xác nhận trên phần mềm hãng.
- `source-gap`: nguồn chưa đủ.
- Đề xuất thích nghi/prototype được ghi **đề xuất, chưa duyệt**. Quyết định đã chốt ở PROJECT_STATUS của project.

## Ảnh và Computer Use

Markdown và ảnh PNG là hai loại bằng chứng cần đọc cùng nhau. Đường dẫn ảnh trong Markdown không bảo đảm ảnh tự đi vào ngữ cảnh của phiên Codex. Trong phiên này, PNG đã được mở bằng công cụ xem ảnh; phiên nhận tiếp cần dùng công cụ tương đương được cung cấp.

Nếu phiên có Computer Use và phù hợp với việc đang làm: mở PDF gốc, nhập số trang vật lý trong PAGE_INDEX, phóng to và chụp đúng vùng hình; đọc cả chú thích. Chỉ thao tác điều hướng viewer không biến nút vẽ trong PDF thành ứng dụng chạy được. Kiểm tra tương tác cần một prototype hoặc phần mềm nguồn thực sự hoạt động, được phép dùng.

Ưu tiên PNG trích sẵn khi đọc hình tĩnh. Computer Use hữu ích khi đối chiếu prototype chạy với ảnh tham chiếu, xem popup/keyboard/layout; khả năng cụ thể phụ thuộc panel và môi trường phiên. Không cần người dùng screenshot lại 96 trang.

## Giới hạn chuyển sang máy đích

Máy đích là servo điện/vít me. I/O bơm/van, force-pressure assumptions, quy trình thủy lực và mã lỗi nguồn không là cấu hình đích. Chưa chọn panel/model/runtime; chưa chọn framework. Mốc được chọn là UI mô phỏng + khảo sát motion riêng. Hồ sơ này không cấp quyền chạy hardware hoặc tự triển khai toàn bộ UI.
