# CT-PUNCH-001 - Thư viện punch: xem, sửa, lưu và thay thế

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Chọn/chỉnh hình học punch và quản lý thư viện phục vụ tính bend.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 38 / in 39/97](../assets/pages/R01/pdf-038.png), [PDF 39 / in 40/97](../assets/pages/R01/pdf-039.png), [PDF 40 / in 41/97](../assets/pages/R01/pdf-040.png), [PDF 41 / in 42/97](../assets/pages/R01/pdf-041.png), [PDF 45 / in 46/97](../assets/pages/R01/pdf-045.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=38). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-PUNCH-001-S01 | Punch basic | Dữ liệu trái, hình tool phải, mounting orientation và bottoming. | [Ảnh X00401](../assets/embedded/R01/xref-00401.png) |
| CT-PUNCH-001-S02 | Punch More | Các kích thước L1-Lx và sơ đồ tham chiếu. | [Ảnh X00402](../assets/embedded/R01/xref-00402.png) |
| CT-PUNCH-001-S03 | Menu operator | Một số thao tác bị mờ khi thiếu level 2. | [Ảnh X00428](../assets/embedded/R01/xref-00428.png) |
| CT-PUNCH-001-S04 | Menu edit level | Save/Delete/Import hiện cho quyền phù hợp. | [Ảnh X00433](../assets/embedded/R01/xref-00433.png) |
| CT-PUNCH-001-S05 | Replace filter | Lọc profile trước khi thay tool. | [Ảnh X00440](../assets/embedded/R01/xref-00440.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00401](../assets/embedded/R01/xref-00401.png)

X00401: 865 x 503 px; [PDF 38 / in 39/97](../assets/pages/R01/pdf-038.png).

![R01 X00402](../assets/embedded/R01/xref-00402.png)

X00402: 865 x 504 px; [PDF 38 / in 39/97](../assets/pages/R01/pdf-038.png).

![R01 X00428](../assets/embedded/R01/xref-00428.png)

X00428: 952 x 556 px; [PDF 39 / in 40/97](../assets/pages/R01/pdf-039.png).

![R01 X00433](../assets/embedded/R01/xref-00433.png)

X00433: 952 x 556 px; [PDF 39 / in 40/97](../assets/pages/R01/pdf-039.png).

![R01 X00440](../assets/embedded/R01/xref-00440.png)

X00440: 228 x 306 px; [PDF 40 / in 41/97](../assets/pages/R01/pdf-040.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| punch.identity | Tên / type / orientation | tool library | text/enum | Straight, normal, gooseneck; tên ??? nếu thư viện chưa có; tên tool thiếu ở part hiện đỏ. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 38 / in 39/97](../assets/pages/R01/pdf-038.png), [PDF 39 / in 40/97](../assets/pages/R01/pdf-039.png) |
| punch.geometry | Alpha, H1, H2, radius, reference | tool library | degree/length | Các đặc tính cơ bản; kích thước chi tiết L1-Lx theo sơ đồ, không suy hình học riêng của mọi tool. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 38 / in 39/97](../assets/pages/R01/pdf-038.png), [PDF 39 / in 40/97](../assets/pages/R01/pdf-039.png) |
| punch.capacity | Max load và bottoming flag | tool library | force/length;bool | Sức chịu tải và quyền bottoming của tool nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 39 / in 40/97](../assets/pages/R01/pdf-039.png) |
| punch.safety | Safety XS / X correction | tool library | length | Khoảng cách tool-cữ và bù lệch alignment theo source. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 39 / in 40/97](../assets/pages/R01/pdf-039.png) |
| punch.replace_filter | Replace by filter | operation | angle/punch/die/length | Áp dụng thay tool cho các profile phù hợp bộ lọc. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 40 / in 41/97](../assets/pages/R01/pdf-040.png) |
| punch.dxf | DXF tool contour | import | ASCII geometry | Nguồn nhận LINE/ARC, POLYLINE, LWPOLYLINE; yêu cầu contour kín. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 41 / in 42/97](../assets/pages/R01/pdf-041.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-PUNCH-001-A01 | Chạm punch; duyệt mũi tên; trở về | Có tool trong thư viện | Chọn punch cho part/bend nguồn | Tool được dùng trong tính bend. | manual-text | [PDF 38 / in 39/97](../assets/pages/R01/pdf-038.png) |
| CT-PUNCH-001-A02 | Tên punch > Edit tool | Level 2 nguồn | Nhập basic/More, đảo hướng, type, bottoming và safety | Sửa dữ liệu đang làm việc; cần Save/Save as để giữ. | manual-text | [PDF 39 / in 40/97](../assets/pages/R01/pdf-039.png), [PDF 40 / in 41/97](../assets/pages/R01/pdf-040.png) |
| CT-PUNCH-001-A03 | Save / Save as | Level 2 và dữ liệu đã sửa | Save ghi đè tool hiện tại; Save as lưu tên khác | Rời trang không save sẽ mất thay đổi theo source. | manual-text | [PDF 40 / in 41/97](../assets/pages/R01/pdf-040.png) |
| CT-PUNCH-001-A04 | Load / Replace by | Operator được phép trong nguồn | Chọn tool khác hoặc thay theo filter | Replace có phạm vi nhiều profile; không đồng nhất load tool đơn lẻ. | manual-text | [PDF 39 / in 40/97](../assets/pages/R01/pdf-039.png), [PDF 40 / in 41/97](../assets/pages/R01/pdf-040.png) |
| CT-PUNCH-001-A05 | Delete / Import DXF | Level 2; DXF contour kín khi import | Xóa bản ghi / nhập hình học | Chưa có policy tham chiếu tool đang dùng hoặc lỗi import chi tiết. | manual-text | [PDF 39 / in 40/97](../assets/pages/R01/pdf-039.png), [PDF 41 / in 42/97](../assets/pages/R01/pdf-041.png) |

## Lưu ý chuyển sang máy đích

- Bắt buộc đã có punch và die trước lập part theo manual.
- PDF 39 mô tả lưu tên khác còn PDF 40 nói Save ghi đè; catalogue tách Save và Save as, không coi Edit tự tạo clone.
- Quy ước đặt tên ở PDF 45 là gợi ý của hãng, chưa phải khóa/định dạng tên bắt buộc.

## Còn mở

- USR-04/USR-06: thư viện dao thật, quyền sửa và mức hỗ trợ DXF.
- SRC-11: dirty-state, trùng tên, delete tool có tham chiếu chưa nêu đủ.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
