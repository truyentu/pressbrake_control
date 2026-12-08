# CT-TRANSFER-001 - Transfer theo gói import/export

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Chuyển nhóm dữ liệu giữa hệ nguồn và bộ nhớ USB/network theo package.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 13 / in 14/97](../assets/pages/R01/pdf-013.png), [PDF 24 / in 25/97](../assets/pages/R01/pdf-024.png), [PDF 25 / in 26/97](../assets/pages/R01/pdf-025.png), [PDF 26 / in 27/97](../assets/pages/R01/pdf-026.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=24). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-TRANSFER-001-S01 | Trang chọn gói và loại dữ liệu | Direction, danh mục dữ liệu, folder/package và mũi tên chuyển. | [Ảnh X00189](../assets/embedded/R01/xref-00189.png) |
| CT-TRANSFER-001-S02 | Package list | Tên gói, dung lượng và ngày. | [Ảnh X00223](../assets/embedded/R01/xref-00223.png) |
| CT-TRANSFER-001-S03 | Package content | Xem thông tin bên trong gói để chọn loại dữ liệu. | [Ảnh X00224](../assets/embedded/R01/xref-00224.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00189](../assets/embedded/R01/xref-00189.png)

X00189: 954 x 536 px; [PDF 24 / in 25/97](../assets/pages/R01/pdf-024.png).

![R01 X00221](../assets/embedded/R01/xref-00221.png)

X00221: 241 x 130 px; [PDF 26 / in 27/97](../assets/pages/R01/pdf-026.png).

![R01 X00223](../assets/embedded/R01/xref-00223.png)

X00223: 526 x 100 px; [PDF 26 / in 27/97](../assets/pages/R01/pdf-026.png).

![R01 X00224](../assets/embedded/R01/xref-00224.png)

X00224: 305 x 165 px; [PDF 26 / in 27/97](../assets/pages/R01/pdf-026.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| transfer.direction | Direction | thao tác | import/export | Chọn hướng trước khi chọn nội dung. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 24 / in 25/97](../assets/pages/R01/pdf-024.png), [PDF 26 / in 27/97](../assets/pages/R01/pdf-026.png) |
| transfer.categories | Data categories | thao tác | set | Parameters/offline parameters, punches, dies, programs, user config, traces, backups, screenshots, parameter pictures. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 24 / in 25/97](../assets/pages/R01/pdf-024.png) |
| transfer.package | Package / comment | tệp | metadata | Nguồn xuất gói nén từ phiên bản V3; không có schema mở của gói. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 24 / in 25/97](../assets/pages/R01/pdf-024.png), [PDF 26 / in 27/97](../assets/pages/R01/pdf-026.png) |
| transfer.location | Vị trí lưu | tệp | controller/USB/network | Network đòi setting level trong hệ nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 26 / in 27/97](../assets/pages/R01/pdf-026.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-TRANSFER-001-A01 | Export; chọn folder và dữ liệu | Có dữ liệu và đích hợp lệ | Mũi tên xanh; bắt đầu, nhập comment, xác nhận | Tạo package mới. | manual-text | [PDF 26 / in 27/97](../assets/pages/R01/pdf-026.png) |
| CT-TRANSFER-001-A02 | Import; chọn folder và package | Có package | Hiển thị nội dung; cho bỏ chọn loại không muốn; bắt đầu chuyển | Có thể thay dữ liệu NC. | manual-text | [PDF 26 / in 27/97](../assets/pages/R01/pdf-026.png) |
| CT-TRANSFER-001-A03 | Import machine parameters / export traces | Đúng quyền nguồn | Thực hiện chức năng có kiểm soát quyền | Nguồn yêu cầu level 3 hoặc restore password cho import parameters; trace dành kỹ thuật. | manual-text | [PDF 13 / in 14/97](../assets/pages/R01/pdf-013.png), [PDF 24 / in 25/97](../assets/pages/R01/pdf-024.png) |

## Lưu ý chuyển sang máy đích

- Full offline backup trong Transfer không được dùng để chuyển cấu hình máy này sang máy khác theo manual.
- Nguồn có giới hạn path USB 255 ký tự; đây là giới hạn hệ nguồn, chưa phải yêu cầu storage của sản phẩm mới.

## Còn mở

- SRC-07: định dạng package, xung đột phiên bản/tên, hủy giữa chừng và rollback chưa có.
- USR-05: bản đầu cần lưu nội bộ hay cả USB/network; không mặc định panel có các khả năng này.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
