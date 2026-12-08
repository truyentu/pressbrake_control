# CT-STATS-001 - Statistics / Counters

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Trang số liệu đếm thời gian và số chu kỳ theo hệ nguồn.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 27 / in 28/97](../assets/pages/R01/pdf-027.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=27). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-STATS-001-S01 | Counters | Giờ tổng, giờ pump, bends, giờ manual/program/auto/running/alarm. | [Ảnh X00229](../assets/embedded/R01/xref-00229.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00229](../assets/embedded/R01/xref-00229.png)

X00229: 1368 x 769 px; [PDF 27 / in 28/97](../assets/pages/R01/pdf-027.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| stats.counters | Counters | runtime/persistent chưa nêu đủ | hours/count | Các bộ đếm từ screenshot; thêm dữ liệu qua option OFT-ST/OFT-I4M theo nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 27 / in 28/97](../assets/pages/R01/pdf-027.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-STATS-001-A01 | Menu > ... > Service > Statistics | Theo route nguồn | Mở các số đếm | Trang đọc thông tin; manual chưa nêu reset hoặc export. | manual-text | [PDF 27 / in 28/97](../assets/pages/R01/pdf-027.png) |

## Lưu ý chuyển sang máy đích

- Pump hours không phù hợp nguyên trạng với máy không thủy lực; thay bằng metric được người dùng chọn khi cần.
- Không coi tên option thương mại của hãng là dependency của dự án.

## Còn mở

- USR-07: metric sản xuất cần dùng; chưa cần chốt trước catalogue.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
