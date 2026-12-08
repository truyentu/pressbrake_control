# CT-STATION-001 - Station management và Advanced tools

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Nhiều cặp dao/cối cùng vị trí và chiều dài trên máy nguồn.

**Khả dụng nguồn:** VisiTouch; manual ghi không có trên CybTouch

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 73 / in 74/97](../assets/pages/R01/pdf-073.png), [PDF 74 / in 75/97](../assets/pages/R01/pdf-074.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=73). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-STATION-001-S01 | Station table | Bảng và biểu diễn vị trí tool. | [Ảnh X00825](../assets/embedded/R01/xref-00825.png) |
| CT-STATION-001-S02 | Advanced tool setup | Origin/size dao/cối và punch offset. | [Ảnh X00842](../assets/embedded/R01/xref-00842.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00825](../assets/embedded/R01/xref-00825.png)

X00825: 952 x 556 px; [PDF 73 / in 74/97](../assets/pages/R01/pdf-073.png).

![R01 X00842](../assets/embedded/R01/xref-00842.png)

X00842: 952 x 556 px; [PDF 74 / in 75/97](../assets/pages/R01/pdf-074.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| station.tools | Punch / Die theo station | part/station | tool references | Dụng cụ mỗi trạm. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 73 / in 74/97](../assets/pages/R01/pdf-073.png) |
| station.location | Position from origin / Length | station | length | Không suy gốc tọa độ máy đích. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 73 / in 74/97](../assets/pages/R01/pdf-073.png), [PDF 74 / in 75/97](../assets/pages/R01/pdf-074.png) |
| station.offset | Punch offset / origin / size | station | length | Advanced riêng tool trên/dưới. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 74 / in 75/97](../assets/pages/R01/pdf-074.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-STATION-001-A01 | Nút stations Numerical > điền từng dòng | Feature VisiTouch | Tạo stations | Thêm/bỏ/di chuyển; copy từ part khác. | manual-text | [PDF 73 / in 74/97](../assets/pages/R01/pdf-073.png) |
| CT-STATION-001-A02 | Nhấn giữ tool >1 s | Tool trong station | Đảo hướng tool theo annotation | Dữ liệu hướng, không motion. | manual-text | [PDF 73 / in 74/97](../assets/pages/R01/pdf-073.png) |
| CT-STATION-001-A03 | Đổi tool trực tiếp tại Numerical | Station active | Bị chặn, có thông báo | Nguồn yêu cầu bỏ hết station trước khi dùng single tool. | manual-text | [PDF 74 / in 75/97](../assets/pages/R01/pdf-074.png) |

## Lưu ý chuyển sang máy đích

- Manual ghi rõ không có trên CybTouch; giữ trong catalogue để nhận diện hình VisiTouch.

## Còn mở

- USR-01: chỉ xét thêm khi cần nhiều station.
- SRC-18: thiếu kiểm tra khoảng cách/va chạm và policy copy.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
