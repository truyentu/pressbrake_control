# CT-MANUAL-001 - Di chuyển trục thủ công và trục liên kết

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Trang chọn trục và điều khiển jog của hệ nguồn; chỉ đặc tả UI tham chiếu.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 22 / in 23/97](../assets/pages/R01/pdf-022.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=22). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-MANUAL-001-S01 | Trục liên kết / độc lập | Khóa đóng/mở cạnh Y1-Y2; chọn trục phụ; nút +/- và Stop. | [Ảnh X00161](../assets/embedded/R01/xref-00161.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00161](../assets/embedded/R01/xref-00161.png)

X00161: 952 x 574 px; [PDF 22 / in 23/97](../assets/pages/R01/pdf-022.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| manual.axis | Trục đang chọn | runtime | axis id | Danh sách trục tùy cấu hình; có thể là nhóm liên kết. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 22 / in 23/97](../assets/pages/R01/pdf-022.png) |
| manual.force | Lực manual | runtime | force unit | Lực áp dụng trong manual của hệ nguồn; chưa có mô hình servo-force cho máy đích. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 22 / in 23/97](../assets/pages/R01/pdf-022.png) |
| manual.link | Trạng thái liên kết | runtime | linked/individual | Nguồn cho chọn riêng Y1 hoặc Y2 khi biểu tượng khóa mở. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 22 / in 23/97](../assets/pages/R01/pdf-022.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-MANUAL-001-A01 | Menu > Manual movement; chọn trục | Trục có trong cấu hình | Hiển thị trục/nhóm được chọn | Chỉ chọn đối tượng điều khiển. | manual-text | [PDF 22 / in 23/97](../assets/pages/R01/pdf-022.png) |
| CT-MANUAL-001-A02 | Nút +/- | Trục được chọn và điều kiện nguồn cho phép | Jog trục hoặc nhóm | Có motion trong hệ nguồn; chưa ánh xạ API. | manual-text | [PDF 22 / in 23/97](../assets/pages/R01/pdf-022.png) |
| CT-MANUAL-001-A03 | Chọn dòng khóa mở | Máy nguồn cho phép desynchronized beam | Chọn/move riêng một phía | Không mặc định đây là quyền vận hành thường của máy vít me. | manual-text | [PDF 22 / in 23/97](../assets/pages/R01/pdf-022.png) |
| CT-MANUAL-001-A04 | Pedal down / Up button / clamping / crowning | Phụ thuộc cấu hình và quyền di chuyển | Thực hiện chức năng nguồn; nút Up có thể bị ẩn khi không được phép | Cần motion design riêng; prototype chỉ mô phỏng. | manual-text | [PDF 22 / in 23/97](../assets/pages/R01/pdf-022.png) |

## Lưu ý chuyển sang máy đích

- Không suy jog là click một lần, giữ nút hay incremental step nếu nguồn không nêu đầy đủ.
- Desynchronizing hai vít me trên dầm thật là yêu cầu commissioning riêng, không chỉ là việc hiện biểu tượng khóa.

## Còn mở

- USR-02: trục nào phải có trong UI prototype?
- TECH-02: quyền jog, tốc độ, liên động và phối hợp dừng cần thiết kế khi tích hợp máy.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
