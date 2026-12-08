# CT-PREF-001 - User Preferences và bố trí giao diện

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Thiết lập đơn vị, cách hiển thị và các lựa chọn vận hành trong hệ nguồn.

**Khả dụng nguồn:** Mixed: preference chung; tùy biến cột/nút được đánh dấu không có trên CybTouch

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 14 / in 15/97](../assets/pages/R01/pdf-014.png), [PDF 15 / in 16/97](../assets/pages/R01/pdf-015.png), [PDF 16 / in 17/97](../assets/pages/R01/pdf-016.png), [PDF 17 / in 18/97](../assets/pages/R01/pdf-017.png), [PDF 18 / in 19/97](../assets/pages/R01/pdf-018.png), [PDF 19 / in 20/97](../assets/pages/R01/pdf-019.png), [PDF 20 / in 21/97](../assets/pages/R01/pdf-020.png), [PDF 21 / in 22/97](../assets/pages/R01/pdf-021.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=14). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-PREF-001-S01 | Các trang preference | Nguồn chỉ có ảnh montage nhiều trang, một phần bị che; không đủ layout đầy đủ từng trang. | [Ảnh X00080](../assets/embedded/R01/xref-00080.png) |
| CT-PREF-001-S02 | Set clock | Chọn trường giờ/ngày rồi dùng nút tăng/giảm. | [Ảnh X00131](../assets/embedded/R01/xref-00131.png) |
| CT-PREF-001-S03 | Cấu hình cột bend list | Selected/Available columns và sắp xếp; nguồn loại khỏi CybTouch. | [Ảnh X00146](../assets/embedded/R01/xref-00146.png) |
| CT-PREF-001-S04 | Cấu hình nút bending pages | Các bộ nút theo Numerical/Graphical; nguồn loại khỏi CybTouch. | [Ảnh X00155](../assets/embedded/R01/xref-00155.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00080](../assets/embedded/R01/xref-00080.png)

X00080: 866 x 719 px; [PDF 14 / in 15/97](../assets/pages/R01/pdf-014.png).

![R01 X00131](../assets/embedded/R01/xref-00131.png)

X00131: 830 x 467 px; [PDF 18 / in 19/97](../assets/pages/R01/pdf-018.png).

![R01 X00134](../assets/embedded/R01/xref-00134.png)

X00134: 469 x 246 px; [PDF 19 / in 20/97](../assets/pages/R01/pdf-019.png).

![R01 X00146](../assets/embedded/R01/xref-00146.png)

X00146: 865 x 486 px; [PDF 20 / in 21/97](../assets/pages/R01/pdf-020.png).

![R01 X00155](../assets/embedded/R01/xref-00155.png)

X00155: 704 x 395 px; [PDF 21 / in 22/97](../assets/pages/R01/pdf-021.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| pref.language | Language | global preference | enum | Chạm để duyệt ngôn ngữ nguồn; không có cơ sở coi danh sách này là bản địa hóa máy đích. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 14 / in 15/97](../assets/pages/R01/pdf-014.png) |
| pref.length_unit | Length units | global preference | mm/inch/none | Nguồn nói none vẫn dùng mm. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 14 / in 15/97](../assets/pages/R01/pdf-014.png) |
| pref.force_unit | Force units | global preference | ton/kN/tons | Nguồn dùng các nhãn này; quy ước metric/US và chuyển đổi máy đích cần xác định. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 14 / in 15/97](../assets/pages/R01/pdf-014.png) |
| pref.force_per_length_unit | Force/Length units | global preference | ton/m;kN/m;tons/ft | Đơn vị sức chịu tải/chiều dài. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 15 / in 16/97](../assets/pages/R01/pdf-015.png) |
| pref.sigma_unit | Sigma units | global preference | kg/mm2;N/mm2;psi(*1000) | Đơn vị tensile strength theo manual. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 15 / in 16/97](../assets/pages/R01/pdf-015.png) |
| pref.actual_axes | Show axes position values | global preference | no/yes1/yes2 | Các chế độ hiển thị Y1/Y2 và trục phụ khi di chuyển hoặc thường trực. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 15 / in 16/97](../assets/pages/R01/pdf-015.png) |
| pref.bdc_offset | BDC Correction | máy/preference | chiều dài | Bù cố định luôn áp dụng nhưng không hiển thị trên trang Corrections của nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 16 / in 17/97](../assets/pages/R01/pdf-016.png) |
| pref.menu_placement | Menu alignment | global preference | left/right;top/bottom | Vị trí thanh bên và menu. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 16 / in 17/97](../assets/pages/R01/pdf-016.png), [PDF 17 / in 18/97](../assets/pages/R01/pdf-017.png) |
| pref.default_retraction | Default retraction | global preference | chiều dài | Giá trị khởi tạo khi bật retract; đồ họa có thể tính lại. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 18 / in 19/97](../assets/pages/R01/pdf-018.png) |
| pref.counter | Program counter mode | global preference | up/down;autoreload/reset | Chiều đếm và cách bắt đầu lại khi đạt số lượng. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 18 / in 19/97](../assets/pages/R01/pdf-018.png) |
| pref.show_l_first | Show L first | global preference | yes/no/never | Chọn mặc định hoặc ẩn chế độ nhập flange ngoài cho numerical part. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 19 / in 20/97](../assets/pages/R01/pdf-019.png) |
| pref.disable_recalc | Disable recalculation at product load | global preference | bool | Nếu yes, nguồn không tự tính lại vị trí khi load hoặc đổi part. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 19 / in 20/97](../assets/pages/R01/pdf-019.png) |
| pref.beam_stop_retract | Beam stop during retraction | global preference | bool | Nguồn giữ beam tại pinch point trong khi cữ retract; là hành vi điều khiển cần thiết kế riêng. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 19 / in 20/97](../assets/pages/R01/pdf-019.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-PREF-001-A01 | Menu > ... > User preference | Theo route nguồn | Mở các trang preference | Đổi cấu hình ảnh hưởng cách hiển thị/tính toán. | manual-text | [PDF 14 / in 15/97](../assets/pages/R01/pdf-014.png) |
| CT-PREF-001-A02 | Chạm Materials | Level 2 của hệ nguồn | Mở CT-MAT-001 | Truy cập thư viện vật liệu. | manual-text | [PDF 15 / in 16/97](../assets/pages/R01/pdf-015.png) |
| CT-PREF-001-A03 | Set Clock; chọn trường; tăng/giảm | Đang ở trang đồng hồ | Đổi thời gian nguồn | Thay đổi cấu hình hệ thống. | manual-text | [PDF 18 / in 19/97](../assets/pages/R01/pdf-018.png) |
| CT-PREF-001-A04 | Clear indexation | Hệ nguồn cho phép chức năng | Xóa trạng thái index để tìm lại theo chu trình nguồn | Có thể dẫn tới hành vi máy; chỉ catalogue, chưa ánh xạ motion. | manual-text | [PDF 17 / in 18/97](../assets/pages/R01/pdf-017.png) |
| CT-PREF-001-A05 | Sửa cột/nút bằng thêm, chuyển, sắp xếp | VisiTouch; không có trên CybTouch theo nguồn | Tạo cấu hình hiển thị riêng | Lưu cấu hình UI; số view bend list được mô tả tối đa 3. | manual-text | [PDF 20 / in 21/97](../assets/pages/R01/pdf-020.png), [PDF 21 / in 22/97](../assets/pages/R01/pdf-021.png) |

## Lưu ý chuyển sang máy đích

- Show bent part, Beam trace/Auto open trace, Offset Pinch Point, Show button up và Indexation aids là các công tắc nguồn; availability phụ thuộc máy.
- Không xem trạng thái indexation nguồn là homing procedure cho vít me servo điện.

## Còn mở

- SRC-04: ảnh preference montage không cho đầy đủ từng layout; Parameter Page không có user-manual chi tiết.
- USR-03/USR-06: chốt ngôn ngữ, đơn vị, độ phân quyền và cấu hình UI đích.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
