# CT-VIEW3D-001 - 3D Viewer và ảnh CAM theo bend

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Quan sát dữ liệu CAM; phân biệt mô hình tương tác và ảnh cố định.

**Khả dụng nguồn:** Phụ thuộc CAM/plugin/version; AutoPOL 3D option ghi không có trên CybTouch

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 88 / in 89/97](../assets/pages/R01/pdf-088.png), [PDF 89 / in 90/97](../assets/pages/R01/pdf-089.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=88). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-VIEW3D-001-S01 | MX interactive 3D | Zoom/rotate/ẩn hiện; không sửa hình hay sequence. | [Ảnh X00962](../assets/embedded/R01/xref-00962.png) |
| CT-VIEW3D-001-S02 | AutoPOL 3D optional | Option tùy version; nguồn ghi không có trên CybTouch. | [Ảnh X00965](../assets/embedded/R01/xref-00965.png) |
| CT-VIEW3D-001-S03 | MX image | Ảnh cố định. | [Ảnh X00966](../assets/embedded/R01/xref-00966.png) |
| CT-VIEW3D-001-S04 | AutoPOL image | Ảnh không chứng minh có model tương tác. | [Ảnh X00967](../assets/embedded/R01/xref-00967.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00962](../assets/embedded/R01/xref-00962.png)

X00962: 865 x 486 px; [PDF 88 / in 89/97](../assets/pages/R01/pdf-088.png).

![R01 X00965](../assets/embedded/R01/xref-00965.png)

X00965: 865 x 486 px; [PDF 89 / in 90/97](../assets/pages/R01/pdf-089.png).

![R01 X00966](../assets/embedded/R01/xref-00966.png)

X00966: 865 x 486 px; [PDF 89 / in 90/97](../assets/pages/R01/pdf-089.png).

![R01 X00967](../assets/embedded/R01/xref-00967.png)

X00967: 865 x 486 px; [PDF 89 / in 90/97](../assets/pages/R01/pdf-089.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| cam.payload_kind | 3D data / fixed picture | part/bend | enum | Khả năng phụ thuộc dữ liệu part và phần mềm nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 88 / in 89/97](../assets/pages/R01/pdf-088.png), [PDF 89 / in 90/97](../assets/pages/R01/pdf-089.png) |
| cam.bend | Bend selection | view | bend reference | Tên part và số bend. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 88 / in 89/97](../assets/pages/R01/pdf-088.png), [PDF 89 / in 90/97](../assets/pages/R01/pdf-089.png) |
| cam.camera | Zoom / rotation / visibility | UI | view state | Không sửa geometry hoặc thứ tự. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 88 / in 89/97](../assets/pages/R01/pdf-088.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-VIEW3D-001-A01 | Viewer button | Part có viewer data tương thích | Mở viewer/ảnh | Danh sách CAM là thông tin tại thời điểm manual. | manual-text | [PDF 88 / in 89/97](../assets/pages/R01/pdf-088.png) |
| CT-VIEW3D-001-A02 | Zoom/rotate/hide/show | Interactive viewer | Đổi cách nhìn | Không phải editor CAD/sequence. | manual-text | [PDF 88 / in 89/97](../assets/pages/R01/pdf-088.png) |
| CT-VIEW3D-001-A03 | Back Numerical | Đang xem | Về Numerical | Giữ part context. | manual-text | [PDF 88 / in 89/97](../assets/pages/R01/pdf-088.png), [PDF 89 / in 90/97](../assets/pages/R01/pdf-089.png) |

## Lưu ý chuyển sang máy đích

- Danh sách CAM tháng 01/2024 chưa là xác minh tương thích hiện tại.
- Exclusion ghi rõ cho AutoPOL optional; không gán tất cả viewer/ảnh đều không có trên CybTouch.
- Ảnh viewer không chứng minh đã có collision engine.

## Còn mở

- USR-01: 3D/CAM là mở rộng.
- SRC-21: thiếu format, plugin license và import spec.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
