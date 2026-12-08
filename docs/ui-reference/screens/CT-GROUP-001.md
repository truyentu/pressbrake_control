# CT-GROUP-001 - Group: danh sách part theo thứ tự

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Định nghĩa chuỗi part có sẵn để đưa vào Batch; Group tự nó không chạy.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 70 / in 71/97](../assets/pages/R01/pdf-070.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=70). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-GROUP-001-S01 | Group editor | Thêm, bỏ khỏi group, đổi thứ tự và chú thích. | [Ảnh X00808](../assets/embedded/R01/xref-00808.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00808](../assets/embedded/R01/xref-00808.png)

X00808: 952 x 556 px; [PDF 70 / in 71/97](../assets/pages/R01/pdf-070.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| group.name | Tên group | group | text | Đặt qua Save group as. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 70 / in 71/97](../assets/pages/R01/pdf-070.png) |
| group.members | Danh sách part | group | ordered references | Part phải tồn tại trước; bỏ thành viên khác xóa file part. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 70 / in 71/97](../assets/pages/R01/pdf-070.png) |
| group.comment | Chú thích | group | text | Annotation trong hình. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 70 / in 71/97](../assets/pages/R01/pdf-070.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-GROUP-001-A01 | Tên part > Group > New Group | Có part đã lưu | Mở editor | Tạo group. | manual-text | [PDF 70 / in 71/97](../assets/pages/R01/pdf-070.png) |
| CT-GROUP-001-A02 | Add / Delete from group / Up / Down | Đang sửa | Đổi thành viên/thứ tự | Không xóa part gốc. | manual-text | [PDF 70 / in 71/97](../assets/pages/R01/pdf-070.png) |
| CT-GROUP-001-A03 | Save group as > tên > xác nhận > trở lại | Đã chọn thành viên | Lưu, quay Numerical | Chỉ được thực hiện khi đưa vào Batch. | manual-text | [PDF 70 / in 71/97](../assets/pages/R01/pdf-070.png) |

## Lưu ý chuyển sang máy đích

- Group không đồng nghĩa Batch hoặc job tự chạy.

## Còn mở

- SRC-16: thiếu xử lý tham chiếu part bị đổi tên/xóa.
- USR-01: series production là ứng viên mở rộng.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
