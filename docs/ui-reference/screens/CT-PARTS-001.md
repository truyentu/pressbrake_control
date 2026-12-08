# CT-PARTS-001 - Menu Part, New, Save, Save as và Load

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Quản lý chương trình làm việc và bản lưu; điểm vào cho part số, đồ họa, group và batch.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 65 / in 66/97](../assets/pages/R01/pdf-065.png), [PDF 66 / in 67/97](../assets/pages/R01/pdf-066.png), [PDF 69 / in 70/97](../assets/pages/R01/pdf-069.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=65). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-PARTS-001-S01 | Menu theo tên part | New/Load/Save/Save as/Delete và Group/Batch. | [Ảnh X00756](../assets/embedded/R01/xref-00756.png) |
| CT-PARTS-001-S02 | Save as | Tên và xác nhận. | [Ảnh X00758](../assets/embedded/R01/xref-00758.png) |
| CT-PARTS-001-S03 | New part | Numerical hoặc Graphical 2D. | [Ảnh X00778](../assets/embedded/R01/xref-00778.png) |
| CT-PARTS-001-S04 | Load part | Danh sách, lọc tên và xác nhận. | [Ảnh X00777](../assets/embedded/R01/xref-00777.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00756](../assets/embedded/R01/xref-00756.png)

X00756: 952 x 556 px; [PDF 65 / in 66/97](../assets/pages/R01/pdf-065.png).

![R01 X00758](../assets/embedded/R01/xref-00758.png)

X00758: 1256 x 711 px; [PDF 65 / in 66/97](../assets/pages/R01/pdf-065.png).

![R01 X00777](../assets/embedded/R01/xref-00777.png)

X00777: 817 x 481 px; [PDF 66 / in 67/97](../assets/pages/R01/pdf-066.png).

![R01 X00778](../assets/embedded/R01/xref-00778.png)

X00778: 449 x 294 px; [PDF 66 / in 67/97](../assets/pages/R01/pdf-066.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| part.name | Tên part | part | text | Tên hiển thị trên nhiều trang; Save as lưu tên mới. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 65 / in 66/97](../assets/pages/R01/pdf-065.png) |
| part.kind | Numerical / Graphical 2D | part | enum | Lựa chọn khi tạo mới quyết định editor. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 66 / in 67/97](../assets/pages/R01/pdf-066.png) |
| part.working | Part trong work memory | session | part | Load nạp bộ nhớ làm việc, chưa phải lệnh motion. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 66 / in 67/97](../assets/pages/R01/pdf-066.png) |
| part.folder | Thư mục parts | storage | path | Mặc định dưới parts; tổ chức lại qua File management. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 65 / in 66/97](../assets/pages/R01/pdf-065.png), [PDF 69 / in 70/97](../assets/pages/R01/pdf-069.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-PARTS-001-A01 | Tên part > Save | Part đang làm việc | Lưu thay đổi vào tên hiện tại | Ghi bản lưu. | manual-text | [PDF 65 / in 66/97](../assets/pages/R01/pdf-065.png) |
| CT-PARTS-001-A02 | Save as > tên > xác nhận | Đang quản lý part | Lưu tên mới | Trùng tên chưa có policy đầy đủ. | manual-text | [PDF 65 / in 66/97](../assets/pages/R01/pdf-065.png) |
| CT-PARTS-001-A03 | New > Numerical / Graphical 2D | Menu part | Mở CT-NUM-001 / CT-PROFILE-001 | Tạo chương trình mới; xử lý thay đổi chưa lưu còn thiếu. | manual-text | [PDF 66 / in 67/97](../assets/pages/R01/pdf-066.png) |
| CT-PARTS-001-A04 | Load > chọn > xác nhận | Danh sách part | Nạp vào work memory | Thay part làm việc; chưa biết autosave trước khi thay. | manual-text | [PDF 66 / in 67/97](../assets/pages/R01/pdf-066.png) |
| CT-PARTS-001-A05 | Chọn part > thùng rác > confirm | Trang load | Xóa part đã chọn | Có popup xác nhận; không có bằng chứng undo. | manual-text | [PDF 66 / in 67/97](../assets/pages/R01/pdf-066.png) |

## Lưu ý chuyển sang máy đích

- Save part khác Backup machine parameters.
- Tên và chương trình trong screenshot là ví dụ.

## Còn mở

- SRC-14: thiếu autosave, dirty state, trùng tên, lỗi lưu và phục hồi mất nguồn.
- USR-05: persistence và quyền thao tác prototype.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
