# CT-SEQUENCE-001 - Thứ tự chấn và Simulation Criteria

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Chọn thứ tự chấn thủ công hoặc duyệt lời giải tự động của part đồ họa.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 51 / in 52/97](../assets/pages/R01/pdf-051.png), [PDF 52 / in 53/97](../assets/pages/R01/pdf-052.png), [PDF 53 / in 54/97](../assets/pages/R01/pdf-053.png), [PDF 54 / in 55/97](../assets/pages/R01/pdf-054.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=51). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-SEQUENCE-001-S01 | Manual sequence | Chọn từng góc; đoạn đầu màu xanh để nhận biết hướng phôi. | [Ảnh X00593](../assets/embedded/R01/xref-00593.png) |
| CT-SEQUENCE-001-S02 | Các lời giải tự động | Duyệt các thứ tự, chọn lời giải. | [Ảnh X00606](../assets/embedded/R01/xref-00606.png) |
| CT-SEQUENCE-001-S03 | Đổi hai bend | Ví dụ đổi bend 1 và 3. | [Ảnh X00618](../assets/embedded/R01/xref-00618.png) |
| CT-SEQUENCE-001-S04 | Simulation Criteria | Ràng buộc chính/phụ của việc tìm thứ tự. | [Ảnh X00623](../assets/embedded/R01/xref-00623.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00593](../assets/embedded/R01/xref-00593.png)

X00593: 866 x 468 px; [PDF 51 / in 52/97](../assets/pages/R01/pdf-051.png).

![R01 X00610](../assets/embedded/R01/xref-00610.png)

X00610: 425 x 229 px; [PDF 52 / in 53/97](../assets/pages/R01/pdf-052.png).

![R01 X00606](../assets/embedded/R01/xref-00606.png)

X00606: 868 x 470 px; [PDF 52 / in 53/97](../assets/pages/R01/pdf-052.png).

![R01 X00617](../assets/embedded/R01/xref-00617.png)

X00617: 1256 x 708 px; [PDF 53 / in 54/97](../assets/pages/R01/pdf-053.png).

![R01 X00618](../assets/embedded/R01/xref-00618.png)

X00618: 1260 x 711 px; [PDF 53 / in 54/97](../assets/pages/R01/pdf-053.png).

![R01 X00623](../assets/embedded/R01/xref-00623.png)

X00623: 866 x 452 px; [PDF 54 / in 55/97](../assets/pages/R01/pdf-054.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| sequence.order | Thứ tự các bend | part | ordered bend references | Là thứ tự thao tác, không thay đổi định nghĩa hình học của bend. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 51 / in 52/97](../assets/pages/R01/pdf-051.png), [PDF 53 / in 54/97](../assets/pages/R01/pdf-053.png) |
| sequence.solutions | Tập lời giải | transient | list | Hệ nguồn có thể tính nhiều lời giải; thuật toán chưa có trong manual. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 52 / in 53/97](../assets/pages/R01/pdf-052.png) |
| simulation.main | Tiêu chí chính | simulation | bool/%/face | Gauging trên đoạn nghiêng, flexibility, face chứa sai số chiều dài. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 54 / in 55/97](../assets/pages/R01/pdf-054.png) |
| simulation.secondary | Tiêu chí phụ | simulation | priorities/count | Ưu tiên giảm swing/return/flipover và giới hạn số bend giữa cữ với bend đang làm. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 54 / in 55/97](../assets/pages/R01/pdf-054.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-SEQUENCE-001-A01 | Chạm các góc lần lượt | Hình học đã xác định | Gán thứ tự thủ công; gán xong bend cuối chuyển Bend 2D | Tạo sequence. | manual-text | [PDF 51 / in 52/97](../assets/pages/R01/pdf-051.png) |
| CT-SEQUENCE-001-A02 | Automatic sequence; duyệt; validate | Hình học/tool/cấu hình hợp lệ theo nguồn | Tìm nhiều lời giải và chọn một | Không có lời giải có thể cảnh báo collision/design/criteria; nguồn gợi ý Numerical. | manual-text | [PDF 52 / in 53/97](../assets/pages/R01/pdf-052.png) |
| CT-SEQUENCE-001-A03 | Delete last / Delete all / Unbending order | Đang xây/sửa sequence | Lùi lựa chọn, xóa toàn bộ thứ tự hoặc quan sát quá trình tháo bend | Không tự hiểu Delete all là xóa part. | manual-text | [PDF 51 / in 52/97](../assets/pages/R01/pdf-051.png), [PDF 52 / in 53/97](../assets/pages/R01/pdf-052.png) |
| CT-SEQUENCE-001-A04 | Chọn bend thứ nhất rồi bend thứ hai | Đang đổi sequence theo ví dụ | Đổi vị trí hai bend | Ảnh minh họa kết quả; policy khi gây collision chưa có. | manual-text | [PDF 53 / in 54/97](../assets/pages/R01/pdf-053.png) |

## Lưu ý chuyển sang máy đích

- Collision checking, flexibility và search optimization là chức năng tính toán riêng, chưa thể suy triển khai từ ảnh.
- Không coi cảnh báo mô phỏng là chứng nhận an toàn hoặc khả năng chấn của cơ cấu thực.

## Còn mở

- USR-01: nhóm mở rộng cần quyết định phạm vi.
- SRC-12: thiếu solver/collision model và tiêu chí chính xác của lời giải.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
