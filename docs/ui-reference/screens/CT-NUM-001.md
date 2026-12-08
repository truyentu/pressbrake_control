# CT-NUM-001 - Bend Numerical: màn hình làm việc chính và lập trình dạng số

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Màn hình làm việc chính cho part/bend, góc hoặc chiều sâu, cữ sau và các trang liên quan.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 19 / in 20/97](../assets/pages/R01/pdf-019.png), [PDF 29 / in 30/97](../assets/pages/R01/pdf-029.png), [PDF 30 / in 31/97](../assets/pages/R01/pdf-030.png), [PDF 31 / in 32/97](../assets/pages/R01/pdf-031.png), [PDF 32 / in 33/97](../assets/pages/R01/pdf-032.png), [PDF 57 / in 58/97](../assets/pages/R01/pdf-057.png), [PDF 60 / in 61/97](../assets/pages/R01/pdf-060.png), [PDF 62 / in 63/97](../assets/pages/R01/pdf-062.png), [PDF 65 / in 66/97](../assets/pages/R01/pdf-065.png), [PDF 66 / in 67/97](../assets/pages/R01/pdf-066.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=29). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-NUM-001-S01 | Numerical nền | Tên part, bước hiện tại/tổng bước, góc, cữ, tooling, optional axes, corrections và nút vận hành. | [Ảnh X00246](../assets/embedded/R01/xref-00246.png) |
| CT-NUM-001-S02 | Menu bước | Insert/Delete/Go to/Skip và hủy. | [Ảnh X00249](../assets/embedded/R01/xref-00249.png) |
| CT-NUM-001-S03 | Quick access | Các tham số của bend trong dải All in One; vuốt để xem thêm trục. | [Ảnh X00285](../assets/embedded/R01/xref-00285.png) |
| CT-NUM-001-S04 | Numerical part | Ví dụ dữ liệu nhập dạng số; không phải thông số mặc định. | [Ảnh X00689](../assets/embedded/R01/xref-00689.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00246](../assets/embedded/R01/xref-00246.png)

X00246: 952 x 535 px; [PDF 29 / in 30/97](../assets/pages/R01/pdf-029.png).

![R01 X00249](../assets/embedded/R01/xref-00249.png)

X00249: 403 x 308 px; [PDF 29 / in 30/97](../assets/pages/R01/pdf-029.png).

![R01 X00285](../assets/embedded/R01/xref-00285.png)

X00285: 985 x 592 px; [PDF 31 / in 32/97](../assets/pages/R01/pdf-031.png).

![R01 X00689](../assets/embedded/R01/xref-00689.png)

X00689: 952 x 498 px; [PDF 60 / in 61/97](../assets/pages/R01/pdf-060.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| part.name | Program/part name | part | text | Mở menu quản lý part. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 29 / in 30/97](../assets/pages/R01/pdf-029.png), [PDF 65 / in 66/97](../assets/pages/R01/pdf-065.png) |
| bend.index | Bước hiện tại / tổng bước | bend/run | integer | Chọn bước hoặc mở popup thao tác bước. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 29 / in 30/97](../assets/pages/R01/pdf-029.png) |
| bend.beam_mode | Chế độ Y | bend | angle/BDC/bottoming/no beam | Các chế độ có ngữ nghĩa khác nhau; không chỉ đổi nhãn đơn vị. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 30 / in 31/97](../assets/pages/R01/pdf-030.png) |
| bend.angle | Góc yêu cầu | bend | degree | Angle mode: hệ nguồn tính BDC từ góc; thuật toán không có trong user manual. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 30 / in 31/97](../assets/pages/R01/pdf-030.png), [PDF 60 / in 61/97](../assets/pages/R01/pdf-060.png) |
| bend.y_target | Y target / BDC | bend | length | Cho xem/chỉnh vị trí đích; nguồn cảnh báo giá trị có thể bị tính lại khi đổi mode. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 30 / in 31/97](../assets/pages/R01/pdf-030.png) |
| bend.x_mode | Chế độ cữ X | bend | external flange/absolute/relative | External flange chỉ cho numerical; absolute có gốc giữa dụng cụ trong hệ nguồn; relative cần bước absolute trước. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 30 / in 31/97](../assets/pages/R01/pdf-030.png) |
| bend.flange | Chiều dài flange ngoài | bend | length | Liên quan góc, V, chiều dày; không đồng nhất với tọa độ X. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 19 / in 20/97](../assets/pages/R01/pdf-019.png), [PDF 30 / in 31/97](../assets/pages/R01/pdf-030.png) |
| bend.x_target | Vị trí cữ X | bend | length | Nhập vị trí tuyệt đối hoặc dịch chuyển tương đối theo mode. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 30 / in 31/97](../assets/pages/R01/pdf-030.png) |
| bend.optional_axes | Trục tùy chọn | bend | theo trục | Giá trị tự tính màu xám; override tay chuyển đen, có reset tính lại. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 31 / in 32/97](../assets/pages/R01/pdf-031.png) |
| bend.finger_type | Kiểu ngón cữ | machine/bend | enum | Stop/support và kích thước do machine parameters nguồn xác định. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 31 / in 32/97](../assets/pages/R01/pdf-031.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-NUM-001-A01 | Tên part > New program > Numerical | Tool/material đã được cấu hình | Tạo part dạng số, chọn tool/material/thickness rồi nhập bend đầu | Tạo dữ liệu part và các bend. | manual-text | [PDF 60 / in 61/97](../assets/pages/R01/pdf-060.png), [PDF 66 / in 67/97](../assets/pages/R01/pdf-066.png) |
| CT-NUM-001-A02 | Nhập góc và chiều dài; thêm bước | Numerical part | Tạo các bước kế tiếp; có lệnh trở về bước đầu | Cập nhật chuỗi bend. | manual-text | [PDF 60 / in 61/97](../assets/pages/R01/pdf-060.png) |
| CT-NUM-001-A03 | Chạm số bước; Insert/Delete/Go to/Skip | Insert/Delete không dùng cho TouchProfile thông thường; extra numerical bends là trường hợp riêng PDF 57 | Thao tác trên bend hiện tại hoặc điều hướng bước | Insert sau bước hiện tại, Delete xóa bước, Skip bỏ bend theo mô tả nguồn. | manual-text | [PDF 29 / in 30/97](../assets/pages/R01/pdf-029.png), [PDF 57 / in 58/97](../assets/pages/R01/pdf-057.png) |
| CT-NUM-001-A04 | Đổi biểu tượng chế độ Y | Theo mode được nguồn hỗ trợ | Angle / BDC / Bottoming / No beam | Bottoming cần cả punch và die cho phép; No beam chỉ trục điện tới đích. | manual-text | [PDF 30 / in 31/97](../assets/pages/R01/pdf-030.png) |
| CT-NUM-001-A05 | Đổi chế độ X | Relative phải có absolute trước, không được ở bước đầu | Thay ngữ nghĩa giá trị cữ | Relative âm hướng về operator theo hệ nguồn; chưa chuyển dấu cho máy đích. | manual-text | [PDF 30 / in 31/97](../assets/pages/R01/pdf-030.png) |
| CT-NUM-001-A06 | Giữ icon punch/die >=2 s | Trên Numerical theo nguồn | Đảo hướng lắp tool | Thay orientation của tool trong part. | manual-text | [PDF 31 / in 32/97](../assets/pages/R01/pdf-031.png) |
| CT-NUM-001-A07 | Mở Quick access / Corrections / Attributes | Từ Numerical | Mở các nhóm tương ứng | Giữ liên hệ với bend đang chọn. | manual-text | [PDF 29 / in 30/97](../assets/pages/R01/pdf-029.png), [PDF 31 / in 32/97](../assets/pages/R01/pdf-031.png), [PDF 62 / in 63/97](../assets/pages/R01/pdf-062.png) |

## Lưu ý chuyển sang máy đích

- PDF 29 nói 3 actions nhưng liệt kê/ảnh cho thấy 4: Insert, Delete, Go to, Skip. Catalogue giữ cả 4 và ghi lỗi diễn đạt nguồn.
- Manual p19 mô tả liên hệ external/internal dimensions khá khó hiểu; không suy ra công thức chuyển đổi chỉ từ lời mô tả.
- Nguồn có cảnh báo không sửa góc Numerical của graphical part để tránh lệch dữ liệu đồ họa; dùng Corrections.

## Còn mở

- SRC-08: thiếu công thức góc/BDC và flange/X, quy tắc số bước tối đa, undo và dữ liệu chưa lưu.
- USR-01/USR-02/USR-04: chọn phạm vi bản đầu, trục mô phỏng và mức tính toán thật.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
