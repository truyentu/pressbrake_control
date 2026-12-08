# CT-BATCH-001 - Batch: số lượng, tạm ngắt và tiếp tục

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Danh sách part/group với số lượng và tiến độ sản xuất.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 71 / in 72/97](../assets/pages/R01/pdf-071.png), [PDF 72 / in 73/97](../assets/pages/R01/pdf-072.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=71). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-BATCH-001-S01 | Batch editor | Thành viên, quantity, mode và nút bắt đầu. | [Ảnh X00812](../assets/embedded/R01/xref-00812.png) |
| CT-BATCH-001-S02 | Thông báo part/quantity | Popup khi nạp part. | [Ảnh X00815](../assets/embedded/R01/xref-00815.png) |
| CT-BATCH-001-S03 | Batch trên Numerical | Tên batch và part hiện tại. | [Ảnh X00817](../assets/embedded/R01/xref-00817.png) |
| CT-BATCH-001-S04 | Chọn lại Batch | Ô vàng đánh dấu batch/part đang dở. | [Ảnh X00821](../assets/embedded/R01/xref-00821.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00812](../assets/embedded/R01/xref-00812.png)

X00812: 952 x 556 px; [PDF 71 / in 72/97](../assets/pages/R01/pdf-071.png).

![R01 X00815](../assets/embedded/R01/xref-00815.png)

X00815: 486 x 195 px; [PDF 71 / in 72/97](../assets/pages/R01/pdf-071.png).

![R01 X00817](../assets/embedded/R01/xref-00817.png)

X00817: 260 x 153 px; [PDF 71 / in 72/97](../assets/pages/R01/pdf-071.png).

![R01 X00821](../assets/embedded/R01/xref-00821.png)

X00821: 381 x 168 px; [PDF 72 / in 73/97](../assets/pages/R01/pdf-072.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| batch.members | Part / Group và số lượng | batch | ordered references/count | Thêm/bỏ/đổi thứ tự. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 71 / in 72/97](../assets/pages/R01/pdf-071.png) |
| batch.mode | Suite of groups / suite of programs | batch | enum | Hình minh họa; quantity lồng cần xác minh thêm. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 71 / in 72/97](../assets/pages/R01/pdf-071.png) |
| batch.progress | Part và tiến độ đang làm | production | position/count | Interrupt rồi reload để tiếp tục vị trí dừng. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 71 / in 72/97](../assets/pages/R01/pdf-071.png), [PDF 72 / in 73/97](../assets/pages/R01/pdf-072.png) |
| batch.popup_time | Thời gian popup | batch | time chưa rõ unit | 0 thì không hiện popup quantity reached theo annotation. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 71 / in 72/97](../assets/pages/R01/pdf-071.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-BATCH-001-A01 | Tên part > Batch > New Batch | Có part/group | Mở editor | Tạo batch. | manual-text | [PDF 71 / in 72/97](../assets/pages/R01/pdf-071.png) |
| CT-BATCH-001-A02 | Thêm > quantity > mode > Save batch as | Đang biên tập | Lưu và trở về Numerical | Có nút Start batch; không coi lưu file là chạy máy. | manual-text | [PDF 71 / in 72/97](../assets/pages/R01/pdf-071.png) |
| CT-BATCH-001-A03 | Interrupt; load/create part khác | Batch đang dở | Làm job khác | Giữ khả năng tiếp tục theo nguồn. | manual-text | [PDF 72 / in 73/97](../assets/pages/R01/pdf-072.png) |
| CT-BATCH-001-A04 | Batch > Select Batch > chọn ô vàng > confirm | Có batch dở | Tiếp tục tiến độ | Không đủ bằng chứng phục hồi sau mất điện. | manual-text | [PDF 72 / in 73/97](../assets/pages/R01/pdf-072.png) |
| CT-BATCH-001-A05 | Batch > Review Batch > Quit | Muốn kết thúc mode | Thoát batch mode | Khác xóa file batch. | manual-text | [PDF 72 / in 73/97](../assets/pages/R01/pdf-072.png) |

## Lưu ý chuyển sang máy đích

- Resume batch không tự chứng minh khôi phục trục hoặc bỏ qua homing/position.

## Còn mở

- SRC-17: thiếu crash recovery và quy tắc quantity lồng.
- USR-01/USR-05: batch và lưu tiến độ.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
