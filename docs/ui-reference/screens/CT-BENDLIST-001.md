# CT-BENDLIST-001 - Bảng danh sách bend và các tính năng VisiTouch mở rộng

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Xem nhiều bend trong bảng; phân biệt bảng cơ bản với tùy biến/extra numerical bend.

**Khả dụng nguồn:** Mixed: bảng tổng quan có trong manual; customization và extra numerical bend được loại khỏi CybTouch

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 20 / in 21/97](../assets/pages/R01/pdf-020.png), [PDF 21 / in 22/97](../assets/pages/R01/pdf-021.png), [PDF 57 / in 58/97](../assets/pages/R01/pdf-057.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=20). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-BENDLIST-001-S01 | Bảng bend | Tổng quan các bước và dữ liệu theo cột. | [Ảnh X00152](../assets/embedded/R01/xref-00152.png) |
| CT-BENDLIST-001-S02 | Cấu hình cột | Selected/Available; riêng VisiTouch theo nguồn. | [Ảnh X00146](../assets/embedded/R01/xref-00146.png) |
| CT-BENDLIST-001-S03 | Extra numerical bend trong graphic part | Bend chèn có biểu tượng riêng; riêng VisiTouch theo nguồn. | [Ảnh X00660](../assets/embedded/R01/xref-00660.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00152](../assets/embedded/R01/xref-00152.png)

X00152: 706 x 410 px; [PDF 21 / in 22/97](../assets/pages/R01/pdf-021.png).

![R01 X00146](../assets/embedded/R01/xref-00146.png)

X00146: 865 x 486 px; [PDF 20 / in 21/97](../assets/pages/R01/pdf-020.png).

![R01 X00660](../assets/embedded/R01/xref-00660.png)

X00660: 865 x 486 px; [PDF 57 / in 58/97](../assets/pages/R01/pdf-057.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| bend_list.view | Bộ cột đang xem | UI preference | view id | Nguồn nói tối đa 3 list views; customization không có trên CybTouch. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 20 / in 21/97](../assets/pages/R01/pdf-020.png), [PDF 21 / in 22/97](../assets/pages/R01/pdf-021.png) |
| bend_list.extra | Extra numerical bend | graphic part | bend marker | Bend số thêm vào graphic part, phân biệt với bend hình học. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 57 / in 58/97](../assets/pages/R01/pdf-057.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-BENDLIST-001-A01 | List toggle | Từ Numerical | Chuyển Numerical <-> Bend list | Đổi view, không đổi dữ liệu chương trình. | manual-text | [PDF 20 / in 21/97](../assets/pages/R01/pdf-020.png) |
| CT-BENDLIST-001-A02 | Thêm view/chuyển cột/sắp xếp | Tùy biến VisiTouch, không có CybTouch | Đổi cấu hình bảng | Lưu UI config. | manual-text | [PDF 20 / in 21/97](../assets/pages/R01/pdf-020.png) |
| CT-BENDLIST-001-A03 | Chọn bend + Add/Remove/Up/Down | Extra numerical bend feature; không có trên CybTouch | Chèn bản sao bend, xóa hoặc đổi vị trí | Graphic part có thêm bước số; sửa dữ liệu tại Numerical. | manual-text | [PDF 57 / in 58/97](../assets/pages/R01/pdf-057.png) |

## Lưu ý chuyển sang máy đích

- Không đánh dấu toàn bộ Bend List là unavailable. Nguồn chỉ ghi rõ exclusions cho tùy biến cột/nút và phần thêm numerical bend trong graphic part.
- PDF 29 cấm insert/delete thông thường trên TouchProfile; PDF 57 mô tả ngoại lệ extra-bend. Không gộp chúng thành một rule không điều kiện.

## Còn mở

- USR-01: có cần bảng tổng quan và tính năng mở rộng ở bản đầu không?

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
