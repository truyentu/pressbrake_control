# CT-INPUT-001 - Bàn phím số, chọn giá trị và Copy to all

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Các hộp nhập dùng lại trên nhiều trường; tách nhập giá trị khỏi áp dụng sang nhiều bước.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 29 / in 30/97](../assets/pages/R01/pdf-029.png), [PDF 31 / in 32/97](../assets/pages/R01/pdf-031.png), [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png), [PDF 34 / in 35/97](../assets/pages/R01/pdf-034.png), [PDF 37 / in 38/97](../assets/pages/R01/pdf-037.png), [PDF 43 / in 44/97](../assets/pages/R01/pdf-043.png), [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=29). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-INPUT-001-S01 | Numeric keypad | Chữ số, dấu, thập phân, xóa, hủy, xác nhận; có nút Reset và Copy to all ở trường phù hợp. | [Ảnh X00392](../assets/embedded/R01/xref-00392.png) |
| CT-INPUT-001-S02 | Bộ lọc Copy to all | Các tiêu chí theo góc, punch, die, length thay đổi theo ngữ cảnh. | [Ảnh X00393](../assets/embedded/R01/xref-00393.png) |
| CT-INPUT-001-S03 | Danh sách chiều dày định trước | Chọn giá trị có sẵn hoặc mở nhập tay. | [Ảnh X00328](../assets/embedded/R01/xref-00328.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00338](../assets/embedded/R01/xref-00338.png)

X00338: 865 x 486 px; [PDF 34 / in 35/97](../assets/pages/R01/pdf-034.png).

![R01 X00392](../assets/embedded/R01/xref-00392.png)

X00392: 275 x 362 px; [PDF 37 / in 38/97](../assets/pages/R01/pdf-037.png).

![R01 X00393](../assets/embedded/R01/xref-00393.png)

X00393: 542 x 302 px; [PDF 37 / in 38/97](../assets/pages/R01/pdf-037.png).

![R01 X00328](../assets/embedded/R01/xref-00328.png)

X00328: 332 x 261 px; [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png).

![R01 X00477](../assets/embedded/R01/xref-00477.png)

X00477: 236 x 194 px; [PDF 43 / in 44/97](../assets/pages/R01/pdf-043.png).

![R01 X00736](../assets/embedded/R01/xref-00736.png)

X00736: 206 x 286 px; [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| input.value | Giá trị đang nhập | buffer nhập | theo trường | Phải giữ ngữ nghĩa trường gốc: đo góc, độ bù, chiều dài hoặc chỉ số bước. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png), [PDF 34 / in 35/97](../assets/pages/R01/pdf-034.png), [PDF 37 / in 38/97](../assets/pages/R01/pdf-037.png), [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png) |
| copy.filter | Bộ lọc đích | thao tác nhiều bước | angle/tool/length | Xác định tập bước nhận cùng giá trị; tùy trường có các tiêu chí khác nhau. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 37 / in 38/97](../assets/pages/R01/pdf-037.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-INPUT-001-A01 | Chạm giá trị | Trường cho phép nhập trong ngữ cảnh hiện tại | Mở bàn phím hoặc danh sách tương ứng | Chưa tự coi giá trị buffer là đã ghi vào chương trình. | manual-text | [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png), [PDF 34 / in 35/97](../assets/pages/R01/pdf-034.png), [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png) |
| CT-INPUT-001-A02 | Copy to all | Chỉ xuất hiện với trường hỗ trợ | Mở bộ lọc và áp dụng giá trị cho tập bước được chọn | Có thể thay đổi nhiều bước của chương trình hiện tại. | manual-text | [PDF 37 / in 38/97](../assets/pages/R01/pdf-037.png) |
| CT-INPUT-001-A03 | Reset giá trị tự tính | Trường optional axis đã bị chỉnh tay | Khôi phục giá trị do hệ nguồn tính | Bỏ override của trường, không đồng nghĩa reset toàn chương trình. | manual-text | [PDF 31 / in 32/97](../assets/pages/R01/pdf-031.png) |
| CT-INPUT-001-A04 | Dùng dấu X / dấu tick trên keypad | Chỉ xác nhận biểu tượng từ hình; ngữ nghĩa commit/cancel cần thiết kế | Đóng/hủy hoặc xác nhận là cách hiểu giao diện cần được đặc tả riêng | Không suy chính sách autosave từ hình. | image-observation | [PDF 34 / in 35/97](../assets/pages/R01/pdf-034.png), [PDF 37 / in 38/97](../assets/pages/R01/pdf-037.png), [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png) |

## Lưu ý chuyển sang máy đích

- Keypad nhập đo góc ở PDF 63 không phải ô nhập delta góc; xem CT-CORR-001.
- Source không đủ bằng chứng cho toàn bộ bàn phím chữ, locale thập phân, min/max từng trường và xử lý giá trị ngoài khoảng.

## Còn mở

- SRC-02: thiếu trạng thái lỗi nhập, số chữ số, giới hạn field và hành vi mất focus.
- USR-03: ngôn ngữ, đơn vị và kiểu nhập số phải được người dùng chọn.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
