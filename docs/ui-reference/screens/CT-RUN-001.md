# CT-RUN-001 - Trạng thái Index / Position / Ready và lặp bước

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Nhóm trạng thái vận hành trên Numerical/Bend 2D, không phải một cửa sổ độc lập được mô tả đầy đủ.

**Khả dụng nguồn:** Cần chuyển đổi cho máy servo điện; chưa có procedure motion được duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 29 / in 30/97](../assets/pages/R01/pdf-029.png), [PDF 32 / in 33/97](../assets/pages/R01/pdf-032.png), [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png), [PDF 61 / in 62/97](../assets/pages/R01/pdf-061.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=29). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-RUN-001-S01 | Index | PDF 61 mô tả index beam rồi các trục theo thứ tự OEM; không có screenshot riêng ở trang này. | Chỉ mô tả text/map; chưa có ảnh trạng thái riêng. |
| CT-RUN-001-S02 | Position / Ready | Nút cùng khu vực đổi chức năng theo trạng thái; ảnh nền không đủ chứng minh toàn bộ state machine. | [Ảnh X00689](../assets/embedded/R01/xref-00689.png) |
| CT-RUN-001-S03 | Semi-Automatic | Lặp cùng bước tới khi operator chọn bước kế tiếp. | Chỉ mô tả text/map; chưa có ảnh trạng thái riêng. |
| CT-RUN-001-S04 | Quantity reached | Thông báo đạt số lượng. | [Ảnh X00373](../assets/embedded/R01/xref-00373.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00689](../assets/embedded/R01/xref-00689.png)

X00689: 952 x 498 px; [PDF 60 / in 61/97](../assets/pages/R01/pdf-060.png).

![R01 X00373](../assets/embedded/R01/xref-00373.png)

X00373: 482 x 192 px; [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| run.phase | Pha vận hành | runtime | enum chưa chốt | Index, position axes, ready, bending, stop/lỗi cần được định nghĩa theo controller đích. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 61 / in 62/97](../assets/pages/R01/pdf-061.png) |
| run.repeat_step | Lặp bước | runtime | bool | Semi-auto lặp sequence hiện tại để thử/chỉnh; nếu có handwheel còn liên quan mode đó. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 32 / in 33/97](../assets/pages/R01/pdf-032.png) |
| run.quantity | Tiến độ part/bend | runtime | count | Part counter và bend counter có ngữ nghĩa khác nhau. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-RUN-001-A01 | Chuẩn bị part; index; position; pedal bend | Chuỗi nguồn ở Numerical/Bend 2D; điều kiện máy OEM | Nguồn mô tả chuẩn bị bơm, index, chạy cữ, ready rồi chấn | Chỉ mô tả UI nguồn; chưa là procedure máy vít me. | manual-text | [PDF 61 / in 62/97](../assets/pages/R01/pdf-061.png) |
| CT-RUN-001-A02 | Vào Semi-Automatic; thực hiện lặp; next | Theo chức năng nguồn | Giữ cùng bước để hiệu chỉnh rồi chuyển theo operator | Không đồng nhất với Step mode của Delem. | manual-text | [PDF 32 / in 33/97](../assets/pages/R01/pdf-032.png) |
| CT-RUN-001-A03 | Hoàn tất bước cuối quay bước đầu | Auto mode | Cập nhật part counter và thông báo khi đạt số lượng | Theo chiều đếm/reload preference nguồn. | manual-text | [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png) |

## Lưu ý chuyển sang máy đích

- Máy đích không thủy lực: bước/nút bơm của nguồn không thuộc cấu hình đã chốt.
- Ready/Start/Stop trên màn hình là biểu diễn trạng thái/yêu cầu, không tự chứng minh liên động hoặc trạng thái an toàn.
- Khảo sát motion riêng sẽ xác định state machine, chủ sở hữu lệnh, homing và chuyển pha.

## Còn mở

- TECH-03: state machine vận hành và cơ chế giữ/dừng thuộc thiết kế điều khiển.
- USR-01: prototype chỉ mô phỏng những pha nào?

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
