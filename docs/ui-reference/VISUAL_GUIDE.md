# Ghi chú hình thức UI từ ảnh nguồn

Đây là quan sát ban đầu để đọc ảnh có hệ thống, chưa phải bộ design token, font/icon library hoặc tiêu chí pixel được duyệt. Khi làm một nhóm cụ thể phải mở lại ảnh nhóm đó, không chỉ dùng mô tả chữ này.

## Bố cục quan sát được

Ảnh [Numerical/navigation X00043](assets/embedded/R01/xref-00043.png), nguồn [PDF12](assets/pages/R01/pdf-012.png): thanh dọc trái; vùng nội dung nền sáng; part/material/tool ở trên; góc chấn nổi bật; cữ và trục ở vùng giữa; dải nút thao tác sát đáy; nút Start riêng bên phải; đồng hồ/trạng thái ở viền dưới. Ảnh [menu X00045](assets/embedded/R01/xref-00045.png) cho thấy nền bị làm tối khi menu mở.

Đây là một cách bố trí nguồn. Preferences có khả năng thay vị trí menu/thanh và tùy biến một số nút trong VisiTouch; chưa chọn cấu hình bố trí sản phẩm đích.

## Màu đo trên một ảnh cụ thể

Các mã dưới đây được lấy trực tiếp từ pixel PNG X00043, không đo trên hình thu nhỏ trong trình duyệt. Chúng chỉ mô tả ảnh này; chưa xác nhận palette gốc trong runtime hoặc các theme/version khác.

| Mã màu PNG | Khu vực quan sát trong X00043 |
| --- | --- |
| `#F0F0F0` | Phần lớn nền nội dung |
| `#4A96A6` | Thanh/viền xanh |
| `#6A8F8F` | Nhiều nền nút chức năng |
| `#1DC41D` | Nút Start trong ảnh này |
| `#92CC47` | Nền một nút chuyển chế độ hiển thị |
| `#323232` | Một phần chữ/biểu tượng tối |

Không gán một ý nghĩa duy nhất cho mọi phần tử cùng màu. Ví dụ xám có thể là giá trị tính, bị tắt hoặc không khả dụng tùy trường; xanh không luôn là cùng một trạng thái. Legend status và handwheel có mô tả riêng trong catalogue.

## Chữ, icon và mật độ

Chữ số góc/lệnh cữ có độ lớn cao hơn nhãn và giá trị phụ; ảnh dùng nhiều icon mô tả dao/cối/cữ và thao tác. Chưa xác định tên font, file icon gốc, cỡ chữ vật lý, kích thước chạm tối thiểu hay quy tắc scaling. Không tự khẳng định một font phổ biến là font nguồn chỉ vì hình dạng gần giống.

X00043 có 952 x 535 pixel; ảnh menu X00045 có kích thước khác. Đây là kích thước raster trong PDF, không chứng minh panel có độ phân giải đó. Phóng lớn PNG không tạo thêm chi tiết thật; mở bản toàn trang để đọc chú thích, và cần nguồn tốt hơn nếu một icon/nhãn vẫn không rõ.

## Những gì cần đối chiếu khi dựng sau này

1. Đúng nhóm/trạng thái và cùng context part/bend, không so ảnh menu mở với màn hình nền.
2. Cấu trúc vùng, thứ tự thông tin, tỉ lệ, khoảng cách và phân cấp chữ.
3. Màu/biểu tượng theo đúng nghĩa; field calculated khác manual override, nominal khác correction.
4. Các popup, keypad và trạng thái unavailable/selected/active được đặc tả riêng.
5. Dùng viewport đã thống nhất; chụp prototype rồi mở xem cạnh reference. Sai khác được giữ hay sửa phải có lý do và trạng thái duyệt.

Catalogue ảnh này là đầu vào cho bước thiết kế. Chưa tạo một thư viện component dùng trực tiếp cho framework hoặc panel cụ thể.
