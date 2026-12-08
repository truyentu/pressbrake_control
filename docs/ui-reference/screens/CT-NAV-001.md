# CT-NAV-001 - Điều hướng chung, menu và thanh trạng thái

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Cơ chế đi tới các trang; là thành phần dùng chung, không tính thành một trang nghiệp vụ riêng.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 10 / in 11/97](../assets/pages/R01/pdf-010.png), [PDF 11 / in 12/97](../assets/pages/R01/pdf-011.png), [PDF 12 / in 13/97](../assets/pages/R01/pdf-012.png), [PDF 13 / in 14/97](../assets/pages/R01/pdf-013.png), [PDF 32 / in 33/97](../assets/pages/R01/pdf-032.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=10). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-NAV-001-S01 | Nền | Thanh trái, vùng dữ liệu sáng, dải nút dưới và nút Start. | [Ảnh X00043](../assets/embedded/R01/xref-00043.png) |
| CT-NAV-001-S02 | Menu ngữ cảnh mở | Nền tối hơn; các mục menu ở phía dưới bên trái. | [Ảnh X00045](../assets/embedded/R01/xref-00045.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00043](../assets/embedded/R01/xref-00043.png)

X00043: 952 x 535 px; [PDF 12 / in 13/97](../assets/pages/R01/pdf-012.png).

![R01 X00045](../assets/embedded/R01/xref-00045.png)

X00045: 866 x 486 px; [PDF 12 / in 13/97](../assets/pages/R01/pdf-012.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| ui.current_context | Ngữ cảnh menu | UI | enum | Danh sách mục thay đổi theo trang/ngữ cảnh. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 12 / in 13/97](../assets/pages/R01/pdf-012.png) |
| ui.mode | Automatic / Semi-Automatic | vận hành | enum | Bán tự động lặp cùng bước để hiệu chỉnh; đổi bước bằng lệnh riêng. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 12 / in 13/97](../assets/pages/R01/pdf-012.png), [PDF 32 / in 33/97](../assets/pages/R01/pdf-032.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-NAV-001-A01 | Chạm Menu | Từ trang có thanh menu | Mở danh sách chọn trang theo ngữ cảnh | Chỉ thay đổi navigation; chưa có bằng chứng tác động chương trình. | manual-text | [PDF 12 / in 13/97](../assets/pages/R01/pdf-012.png) |
| CT-NAV-001-A02 | Chạm ngắn Status Pages Zone | Theo nguồn có thể dùng từ mọi trang | Mở CT-STATUS-001 | Hiển thị chẩn đoán. | manual-text | [PDF 12 / in 13/97](../assets/pages/R01/pdf-012.png), [PDF 13 / in 14/97](../assets/pages/R01/pdf-013.png) |
| CT-NAV-001-A03 | Nhấn giữ vùng/nút bán tự động | Nguồn mô tả >2 s ở PDF 12 và >1 s ở PDF 32 | Bật/tắt chế độ lặp bước | Thay đổi mode của hệ nguồn; máy đích chưa chốt. | manual-text | [PDF 12 / in 13/97](../assets/pages/R01/pdf-012.png), [PDF 32 / in 33/97](../assets/pages/R01/pdf-032.png) |
| CT-NAV-001-A04 | Nhấn giữ vùng phía trên đồng hồ >=2 s | Nguồn yêu cầu USB trên NC; biểu tượng camera hiện ở maintenance level | Chụp màn hình hiện tại; có dấu xác nhận | Tạo ảnh trên USB theo hệ nguồn. | manual-text | [PDF 32 / in 33/97](../assets/pages/R01/pdf-032.png) |

## Lưu ý chuyển sang máy đích

- Nguồn có menu chính, menu dấu ba chấm và nhánh Service. Xem ảnh Screen Map PDF 10-11 để đối chiếu cây trang.
- Màu xám không có một nghĩa duy nhất trên mọi thành phần: có thể là giá trị tính, chế độ tắt hoặc mục không khả dụng. Không dùng một quy tắc màu chung thay cho nghĩa từng trường.

## Còn mở

- SRC-01: thời gian nhấn giữ bán tự động mâu thuẫn; cần thiết kế hành vi đích rõ ràng.
- Nguồn chưa mô tả đầy đủ đóng menu bằng chạm ngoài, Back hoặc chuyển trang khi đang có thay đổi chưa lưu.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
