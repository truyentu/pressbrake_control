# CT-FILES-001 - File management: import, export, move và thư mục

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Chuyển part/tool giữa NC và USB/network/favorite; tổ chức thư mục nội bộ.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 67 / in 68/97](../assets/pages/R01/pdf-067.png), [PDF 68 / in 69/97](../assets/pages/R01/pdf-068.png), [PDF 69 / in 70/97](../assets/pages/R01/pdf-069.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=67). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-FILES-001-S01 | File manager | Hai vùng chọn vị trí/file. | [Ảnh X00787](../assets/embedded/R01/xref-00787.png) |
| CT-FILES-001-S02 | Export | NC là nguồn. | [Ảnh X00801](../assets/embedded/R01/xref-00801.png) |
| CT-FILES-001-S03 | Import | NC là đích. | [Ảnh X00799](../assets/embedded/R01/xref-00799.png) |
| CT-FILES-001-S04 | Move | Tổ chức dưới parts/tools. | [Ảnh X00805](../assets/embedded/R01/xref-00805.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00787](../assets/embedded/R01/xref-00787.png)

X00787: 1259 x 709 px; [PDF 67 / in 68/97](../assets/pages/R01/pdf-067.png).

![R01 X00801](../assets/embedded/R01/xref-00801.png)

X00801: 805 x 451 px; [PDF 68 / in 69/97](../assets/pages/R01/pdf-068.png).

![R01 X00799](../assets/embedded/R01/xref-00799.png)

X00799: 1252 x 712 px; [PDF 68 / in 69/97](../assets/pages/R01/pdf-068.png).

![R01 X00805](../assets/embedded/R01/xref-00805.png)

X00805: 1263 x 708 px; [PDF 69 / in 70/97](../assets/pages/R01/pdf-069.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| files.operation | Export / Import / Move | transfer | enum | Nguồn/đích và tác động phải phân biệt. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 67 / in 68/97](../assets/pages/R01/pdf-067.png), [PDF 68 / in 69/97](../assets/pages/R01/pdf-068.png), [PDF 69 / in 70/97](../assets/pages/R01/pdf-069.png) |
| files.selection | Các file đã chọn | transfer | part/tool references | Không suy cùng format package Transfer ở Service. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 67 / in 68/97](../assets/pages/R01/pdf-067.png), [PDF 68 / in 69/97](../assets/pages/R01/pdf-068.png) |
| files.favorite | Favorite folder | preference | path | Setting level tạo favorite; operator sau đó truy cập theo nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 67 / in 68/97](../assets/pages/R01/pdf-067.png) |
| files.destination | NC / USB / Network / Favorite | transfer | path | Network access cần Setting level trong nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 67 / in 68/97](../assets/pages/R01/pdf-067.png), [PDF 68 / in 69/97](../assets/pages/R01/pdf-068.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-FILES-001-A01 | Mở từ Save as hoặc Load | Menu part/tool | Mở File management | Giữ loại dữ liệu. | manual-text | [PDF 67 / in 68/97](../assets/pages/R01/pdf-067.png) |
| CT-FILES-001-A02 | Export > file trái > đích phải > Transfer | Có đích | Sao chép ra ngoài | Không suy xóa nguồn. | manual-text | [PDF 68 / in 69/97](../assets/pages/R01/pdf-068.png) |
| CT-FILES-001-A03 | Import > nguồn ngoài > file > đích trái > Transfer | Có dữ liệu đọc được | Nhập vào NC | Trùng tên/khác version chưa đủ policy. | manual-text | [PDF 68 / in 69/97](../assets/pages/R01/pdf-068.png) |
| CT-FILES-001-A04 | Tạo thư mục > tên > chọn file > đích > Move | Dưới parts/tools | Chuyển file vào thư mục | Quan hệ với group/batch tham chiếu còn thiếu. | manual-text | [PDF 69 / in 70/97](../assets/pages/R01/pdf-069.png) |

## Lưu ý chuyển sang máy đích

- Khác CT-TRANSFER-001 và CT-BACKUP-001.
- Storage/USB/network thật hay giả lập chưa được chọn.

## Còn mở

- SRC-15: thiếu progress/cancel, ghi đè, giao dịch và lỗi mất kết nối.
- USR-05: phạm vi file/USB/network prototype.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
