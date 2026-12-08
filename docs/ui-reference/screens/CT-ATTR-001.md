# CT-ATTR-001 - Bending Attributes, step bending và các chế độ bend đặc biệt

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Tập thuộc tính bend/part; không phải mọi field đều xuất hiện trên mọi máy.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png), [PDF 34 / in 35/97](../assets/pages/R01/pdf-034.png), [PDF 35 / in 36/97](../assets/pages/R01/pdf-035.png), [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png), [PDF 37 / in 38/97](../assets/pages/R01/pdf-037.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=33). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-ATTR-001-S01 | Chiều dày định trước | Danh sách preset và nhập tay. | [Ảnh X00328](../assets/embedded/R01/xref-00328.png) |
| CT-ATTR-001-S02 | Advanced step bending | Radius, correction, số step, phân bố và chiều cao segment. | [Ảnh X00335](../assets/embedded/R01/xref-00335.png) |
| CT-ATTR-001-S03 | Goto step bending | Popup nhập chỉ số step khi nhấn giữ >1 s. | [Ảnh X00338](../assets/embedded/R01/xref-00338.png) |
| CT-ATTR-001-S04 | Quantity reached | Popup vàng khi đạt số lượng. | [Ảnh X00373](../assets/embedded/R01/xref-00373.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00328](../assets/embedded/R01/xref-00328.png)

X00328: 332 x 261 px; [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png).

![R01 X00335](../assets/embedded/R01/xref-00335.png)

X00335: 551 x 148 px; [PDF 34 / in 35/97](../assets/pages/R01/pdf-034.png).

![R01 X00338](../assets/embedded/R01/xref-00338.png)

X00338: 865 x 486 px; [PDF 34 / in 35/97](../assets/pages/R01/pdf-034.png).

![R01 X00373](../assets/embedded/R01/xref-00373.png)

X00373: 482 x 192 px; [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| part.material | Material | part | library reference | Nguồn xác định rõ là tham số part, không phải riêng sequence; chạm để duyệt thư viện. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png) |
| part.thickness | Material thickness | dữ liệu phôi | length | Lấy default từ vật liệu và cho đổi; phạm vi lưu cụ thể cần chốt theo model dữ liệu đích. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png) |
| part.sigma | Material sigma | dữ liệu phôi | sigma unit | Default từ vật liệu, có thể chỉnh. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png) |
| bend.retraction | Backgauge retraction | bend | length | Bật/tắt rear/lateral; Z chỉ có khi NC quản lý Z. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png) |
| bend.press_speed | Bending speed | bend | length/time | Tốc độ từ pinch point tới BDC trong hệ nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png) |
| bend.change_speed_offset | Change speed threshold distance | bend | length | Tăng độ cao change-speed point; giá trị 0 theo minimum máy nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png) |
| bend.bend_length | Bending length | bend/công nghệ | length | Chiều dài đường chấn dọc dao/cối, dùng tính lực; khác chiều dài flange. Tắt field thì nguồn không tính force/crowning. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png) |
| bend.position_offset | Vị trí phôi trong máy | bend/công nghệ | length | Vị trí đặt phôi; chưa đủ để gán một chiều/gốc tọa độ máy đích. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png) |
| bend.step_bending | Step bending | bend | radius/length/count | Radius, bù radius, số step, phân bố, chiều cao segment; lệnh 99 x tính số step tối đa theo tool của hệ nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 34 / in 35/97](../assets/pages/R01/pdf-034.png) |
| bend.slow_return | Slow return | bend | speed/% | Nguồn mô tả 20-150% khoảng PP-BDC; 100% tới PP. Không lấy làm giới hạn máy đích. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 35 / in 36/97](../assets/pages/R01/pdf-035.png) |
| bend.dwell | Dwell time | bend | time | Thời gian giữ ở BDC; khi tắt field dùng default của máy nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 35 / in 36/97](../assets/pages/R01/pdf-035.png) |
| bend.force | Force | bend/công nghệ | force unit | Nguồn tính từ material/thickness/sigma/bend length và cho override; chưa có mô hình đo/giới hạn lực servo. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 35 / in 36/97](../assets/pages/R01/pdf-035.png) |
| bend.opening | Opening / TDC | bend | length | Đồ họa tự tính khoảng lấy phôi; Numerical dùng minimum nguồn; tắt thì trả lên maximum. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 35 / in 36/97](../assets/pages/R01/pdf-035.png) |
| bend.crowning | Crowning | bend | length | Có thể bật, tự tính hoặc chỉnh tay; đổi dữ liệu nền có thể tính lại. Tắt không tự đưa cơ cấu về 0. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png) |
| production.part_quantity | Number of parts | part/run | count | Cập nhật khi bước cuối trở về bước đầu ở auto; chiều đếm theo preference. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png) |
| production.bend_counter | Quantity / Bend counter | run | count | Đếm bend độc lập, có thể tiếp tục khi load part khác cho tới khi set/disable. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png) |
| bend.manual_backgauge_start | Backgauge manual positioning | bend/run | bool | Auto nhưng cữ đợi lệnh operator thay vì tự khởi động. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png) |
| bend.pinch_offset | Offset Pinch Point | bend | length | Dời PP và các điểm liên quan; nguồn ép bottoming và không tính angle khi bật. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png) |
| bend.special_bend | Hemming / Pre-bend | bend | enum/angle | Hemming cần tool phù hợp và sinh hai bend; pre-bend cũng sinh hai bước, góc có thể lập trình. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 37 / in 38/97](../assets/pages/R01/pdf-037.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-ATTR-001-A01 | Mở Attributes; bật/sửa field | Tùy cấu hình máy | Cập nhật thuộc tính; nhiều field cũng có trong Quick access | Áp dụng cho phạm vi part/bend của từng field. | manual-text | [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png) |
| CT-ATTR-001-A02 | Mở Advanced step bending / Go to substep | Đã có large radius; Go to giữ >1 s | Đổi tiêu chí hoặc chọn step trong quá trình step bending | Không đồng nhất bend index với substep. | manual-text | [PDF 34 / in 35/97](../assets/pages/R01/pdf-034.png) |
| CT-ATTR-001-A03 | Bật Hemming | Đã chọn hemming tool | Sinh pre-bend và hemming | Góc pre-bend 30 độ là default nguồn, chưa được chọn cho máy đích. | manual-text | [PDF 37 / in 38/97](../assets/pages/R01/pdf-037.png) |
| CT-ATTR-001-A04 | Bật Pre-bend | Chức năng nguồn khả dụng | Sinh pre-bend và final bend | Default pre-bend nguồn 135 độ; các góc cho lập trình. | manual-text | [PDF 37 / in 38/97](../assets/pages/R01/pdf-037.png) |

## Lưu ý chuyển sang máy đích

- Nguồn PDF 35 mô tả dwell ở BDC nhưng một câu về vô hiệu auto-return lại ghi sau TDC; giữ thành SRC-09, không tự sửa logic điều khiển.
- Lực, pinch/change-speed, crowning, hemming và slow return phải được thiết kế lại theo cơ cấu servo điện thực tế.

## Còn mở

- SRC-09: câu về auto-return TDC/BDC chưa thống nhất.
- USR-01/USR-04: chọn thuộc tính bản đầu, dữ liệu giả lập và mức tính thật.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
