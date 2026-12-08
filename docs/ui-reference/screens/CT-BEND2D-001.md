# CT-BEND2D-001 - Bend 2D và thao tác/hướng cữ theo từng bend

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Quan sát phôi/dụng cụ/cữ và đặt hướng thao tác của từng bend đồ họa.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 55 / in 56/97](../assets/pages/R01/pdf-055.png), [PDF 56 / in 57/97](../assets/pages/R01/pdf-056.png), [PDF 58 / in 59/97](../assets/pages/R01/pdf-058.png), [PDF 59 / in 60/97](../assets/pages/R01/pdf-059.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=55). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-BEND2D-001-S01 | Bend 2D | Duyệt bend, swap hướng phôi/cữ, stop/support và navigation. | [Ảnh X00636](../assets/embedded/R01/xref-00636.png) |
| CT-BEND2D-001-S02 | Perspective 3D | Biểu diễn phối cảnh từ mô hình 2D, chỉ để quan sát. | [Ảnh X00649](../assets/embedded/R01/xref-00649.png) |
| CT-BEND2D-001-S03 | Hemming setup | Góc pre-bend và tool cho hemming. | [Ảnh X00673](../assets/embedded/R01/xref-00673.png) |
| CT-BEND2D-001-S04 | Pre-bend setup | Góc và tool cho pre-bend. | [Ảnh X00684](../assets/embedded/R01/xref-00684.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00636](../assets/embedded/R01/xref-00636.png)

X00636: 864 x 465 px; [PDF 55 / in 56/97](../assets/pages/R01/pdf-055.png).

![R01 X00634](../assets/embedded/R01/xref-00634.png)

X00634: 385 x 217 px; [PDF 55 / in 56/97](../assets/pages/R01/pdf-055.png).

![R01 X00637](../assets/embedded/R01/xref-00637.png)

X00637: 385 x 217 px; [PDF 55 / in 56/97](../assets/pages/R01/pdf-055.png).

![R01 X00648](../assets/embedded/R01/xref-00648.png)

X00648: 626 x 337 px; [PDF 56 / in 57/97](../assets/pages/R01/pdf-056.png).

![R01 X00649](../assets/embedded/R01/xref-00649.png)

X00649: 626 x 337 px; [PDF 56 / in 57/97](../assets/pages/R01/pdf-056.png).

![R01 X00671](../assets/embedded/R01/xref-00671.png)

X00671: 864 x 468 px; [PDF 58 / in 59/97](../assets/pages/R01/pdf-058.png).

![R01 X00673](../assets/embedded/R01/xref-00673.png)

X00673: 556 x 230 px; [PDF 58 / in 59/97](../assets/pages/R01/pdf-058.png).

![R01 X00683](../assets/embedded/R01/xref-00683.png)

X00683: 869 x 471 px; [PDF 59 / in 60/97](../assets/pages/R01/pdf-059.png).

![R01 X00684](../assets/embedded/R01/xref-00684.png)

X00684: 550 x 230 px; [PDF 59 / in 60/97](../assets/pages/R01/pdf-059.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| handling.orientation | Hướng phôi / hướng cữ | bend | enum | Các lựa chọn phụ thuộc tool và backgauge được cấu hình. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 55 / in 56/97](../assets/pages/R01/pdf-055.png) |
| handling.gauging | Stop hay support | bend | enum | Chuyển giữa các ngón cữ có khả năng tương ứng. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 55 / in 56/97](../assets/pages/R01/pdf-055.png) |
| view.visibility | Machine/tools/backgauge visibility | UI | flags | Ẩn/hiện thành phần; 2D hoặc 3D perspective chỉ là visualization. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 56 / in 57/97](../assets/pages/R01/pdf-056.png) |
| graphic.special_tool | Tool/góc pre-bend và hemming | bend | tool reference/degree | Hemming tùy chọn và cần dụng cụ đặc thù. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 58 / in 59/97](../assets/pages/R01/pdf-058.png), [PDF 59 / in 60/97](../assets/pages/R01/pdf-059.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-BEND2D-001-A01 | Duyệt bend | Có sequence | Hiển thị handling tương ứng | Đổi selection, không mặc định chạy trục. | manual-text | [PDF 55 / in 56/97](../assets/pages/R01/pdf-055.png) |
| CT-BEND2D-001-A02 | Swing part / swing backgauge / switch gauging | Theo các khả năng được lập trình | Đổi orientation hoặc điểm gauging | Cập nhật cách thao tác cho bend. | manual-text | [PDF 55 / in 56/97](../assets/pages/R01/pdf-055.png) |
| CT-BEND2D-001-A03 | Ẩn hiện; rotate; zoom; reset view | Trong chế độ hiển thị | Đổi camera/đối tượng nhìn thấy | Chỉ UI view; không đổi sequence chỉ vì quay góc nhìn. | manual-text | [PDF 56 / in 57/97](../assets/pages/R01/pdf-056.png) |
| CT-BEND2D-001-A04 | Sửa hemming/pre-bend qua More hoặc chọn tool | Chức năng/tool hỗ trợ | Đổi cấu hình bend đặc biệt | Hệ nguồn tính pre-bend/final tương ứng; thuật toán còn thiếu. | manual-text | [PDF 58 / in 59/97](../assets/pages/R01/pdf-058.png), [PDF 59 / in 60/97](../assets/pages/R01/pdf-059.png) |
| CT-BEND2D-001-A05 | Tới Numerical / Attributes / Sequencing | Từ Bend 2D | Đi tới trang tương ứng | Giữ part/bend context. | manual-text | [PDF 55 / in 56/97](../assets/pages/R01/pdf-055.png) |

## Lưu ý chuyển sang máy đích

- Không nhầm phối cảnh 3D ở trang này với CT-VIEW3D-001 chứa dữ liệu CAM.
- Các nút ở đây tham khảo hình thức và semantics nguồn; quan hệ hình học-cữ thật cần thiết kế riêng.

## Còn mở

- USR-01/USR-02: mức hiển thị đồ họa và loại cữ thực.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
