# CT-DIE-001 - Thư viện die: hình học, tải theo góc và hemming

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Chọn/chỉnh die, chiều lắp, giới hạn tải và chức năng phụ thuộc tool.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 42 / in 43/97](../assets/pages/R01/pdf-042.png), [PDF 43 / in 44/97](../assets/pages/R01/pdf-043.png), [PDF 44 / in 45/97](../assets/pages/R01/pdf-044.png), [PDF 45 / in 46/97](../assets/pages/R01/pdf-045.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=42). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-DIE-001-S01 | Die basic | Ve, alpha, height, radius, max load theo góc và hình tool. | [Ảnh X00449](../assets/embedded/R01/xref-00449.png) |
| CT-DIE-001-S02 | Die More | Safety XS/RS, retract zone và kích thước L1-Lx. | [Ảnh X00448](../assets/embedded/R01/xref-00448.png) |
| CT-DIE-001-S03 | Menu operator | Edit/save/delete/import theo quyền. | [Ảnh X00473](../assets/embedded/R01/xref-00473.png) |
| CT-DIE-001-S04 | Menu edit | Các lệnh quản lý thư viện. | [Ảnh X00479](../assets/embedded/R01/xref-00479.png) |
| CT-DIE-001-S05 | Load-angle check | Nhập góc để xem tải được tính theo đường đặc tính nguồn. | [Ảnh X00477](../assets/embedded/R01/xref-00477.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00449](../assets/embedded/R01/xref-00449.png)

X00449: 866 x 505 px; [PDF 42 / in 43/97](../assets/pages/R01/pdf-042.png).

![R01 X00448](../assets/embedded/R01/xref-00448.png)

X00448: 866 x 505 px; [PDF 42 / in 43/97](../assets/pages/R01/pdf-042.png).

![R01 X00473](../assets/embedded/R01/xref-00473.png)

X00473: 952 x 556 px; [PDF 43 / in 44/97](../assets/pages/R01/pdf-043.png).

![R01 X00479](../assets/embedded/R01/xref-00479.png)

X00479: 952 x 556 px; [PDF 43 / in 44/97](../assets/pages/R01/pdf-043.png).

![R01 X00476](../assets/embedded/R01/xref-00476.png)

X00476: 577 x 106 px; [PDF 43 / in 44/97](../assets/pages/R01/pdf-043.png).

![R01 X00477](../assets/embedded/R01/xref-00477.png)

X00477: 236 x 194 px; [PDF 43 / in 44/97](../assets/pages/R01/pdf-043.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| die.identity | Tên và orientation | tool library | text/enum | Duyệt/chọn tương tự punch. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 42 / in 43/97](../assets/pages/R01/pdf-042.png) |
| die.geometry | Ve, alpha, height, radius, L1-Lx | tool library | length/degree | Nguồn minh họa Ve khác kích thước ngoài do radius; không tự suy công thức. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 42 / in 43/97](../assets/pages/R01/pdf-042.png), [PDF 43 / in 44/97](../assets/pages/R01/pdf-043.png) |
| die.load_curve | Max ton/m theo góc | tool library | force/length;degree | Cho nhập các dòng giới hạn và xem đồ thị; source chưa cung cấp thuật toán tổng quát. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 43 / in 44/97](../assets/pages/R01/pdf-043.png) |
| die.hemming | Loại bàn hemming / bottoming | tool library | enum/bool | Các loại hydraulic/electric open-close, spring return hoặc not available trong nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 44 / in 45/97](../assets/pages/R01/pdf-044.png) |
| die.safety | Safety XS, Safety RS, Retr. zone | tool library | length | Khoảng cách và vùng retract theo source. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 44 / in 45/97](../assets/pages/R01/pdf-044.png) |
| die.multi_output | Multi-die output | machine mapping | signal | Nguồn cảnh báo không tự sửa, liên quan machine parameter; không ánh xạ pin SMC. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 42 / in 43/97](../assets/pages/R01/pdf-042.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-DIE-001-A01 | Chạm die; duyệt tool; trở về | Có thư viện | Chọn die | Sử dụng die cho tính bend. | manual-text | [PDF 42 / in 43/97](../assets/pages/R01/pdf-042.png) |
| CT-DIE-001-A02 | Edit/Save/Save as/Delete/Import | Level 2 nguồn; DXF kín khi import | Sửa/lưu/xóa/nhập die | Save ghi đè; Save as tạo tên khác; chưa nêu xử lý tham chiếu. | manual-text | [PDF 43 / in 44/97](../assets/pages/R01/pdf-043.png), [PDF 44 / in 45/97](../assets/pages/R01/pdf-044.png), [PDF 45 / in 46/97](../assets/pages/R01/pdf-045.png) |
| CT-DIE-001-A03 | Load / Replace by | Operator nguồn | Đổi die đơn lẻ hoặc theo filter angle/punch/die/length | Thay dữ liệu tooling theo phạm vi. | manual-text | [PDF 43 / in 44/97](../assets/pages/R01/pdf-043.png), [PDF 44 / in 45/97](../assets/pages/R01/pdf-044.png) |
| CT-DIE-001-A04 | Chạm load graph; nhập góc | Đường đặc tính đã cấu hình | Xem giá trị tải được tính tại góc | Tra cứu; không chứng minh giới hạn lực máy servo. | manual-text | [PDF 43 / in 44/97](../assets/pages/R01/pdf-043.png) |

## Lưu ý chuyển sang máy đích

- Có ghi chú bàn hemming điện trong manual nhưng chưa có cơ cấu đó trong cấu hình máy của dự án.
- Không lấy các nút Out M Die 1..4 trên screenshot làm I/O đã chốt.

## Còn mở

- USR-04: dữ liệu cối/khả năng chịu tải thực.
- SRC-11: thiếu mô hình load-curve đầy đủ và policy lỗi/import.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
