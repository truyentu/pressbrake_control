# CT-ALARM-001 - Thông báo, warning và danh mục lỗi

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Tham khảo thông báo operator và nhóm lỗi; không gán mã Cybelec cho SMC606.

**Khả dụng nguồn:** Tham khảo cách trình bày/phân loại; mã và recovery không tái sử dụng mặc định

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 19 / in 20/97](../assets/pages/R01/pdf-019.png), [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png), [PDF 71 / in 72/97](../assets/pages/R01/pdf-071.png), [PDF 90 / in 91/97](../assets/pages/R01/pdf-090.png), [PDF 91 / in 92/97](../assets/pages/R01/pdf-091.png), [PDF 92 / in 93/97](../assets/pages/R01/pdf-092.png), [PDF 93 / in 94/97](../assets/pages/R01/pdf-093.png), [PDF 94 / in 95/97](../assets/pages/R01/pdf-094.png), [PDF 95 / in 96/97](../assets/pages/R01/pdf-095.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=19). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-ALARM-001-S01 | Indexation-aid popup | Hướng dẫn khi index beam chưa đúng; lời nhắc pedal thuộc máy nguồn. | [Ảnh X00134](../assets/embedded/R01/xref-00134.png) |
| CT-ALARM-001-S02 | Quantity reached | Thông báo sản lượng. | [Ảnh X00373](../assets/embedded/R01/xref-00373.png) |
| CT-ALARM-001-S03 | Controller errors | PDF90-94 là bảng text, chưa có alarm center screenshot. | Chỉ mô tả text/map; chưa có ảnh trạng thái riêng. |
| CT-ALARM-001-S04 | Beam errors | PDF95 là danh mục lỗi/từ chối lệnh dầm. | Chỉ mô tả text/map; chưa có ảnh trạng thái riêng. |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00134](../assets/embedded/R01/xref-00134.png)

X00134: 469 x 246 px; [PDF 19 / in 20/97](../assets/pages/R01/pdf-019.png).

![R01 X00373](../assets/embedded/R01/xref-00373.png)

X00373: 482 x 192 px; [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| message.identity | Source / code / description | diagnostic | namespace/code/text | Code controller và beam có thể trùng số nhưng khác nghĩa. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 90 / in 91/97](../assets/pages/R01/pdf-090.png), [PDF 91 / in 92/97](../assets/pages/R01/pdf-091.png), [PDF 92 / in 93/97](../assets/pages/R01/pdf-092.png), [PDF 93 / in 94/97](../assets/pages/R01/pdf-093.png), [PDF 94 / in 95/97](../assets/pages/R01/pdf-094.png), [PDF 95 / in 96/97](../assets/pages/R01/pdf-095.png) |
| message.severity | Warning / simple / fatal | source diagnostic | enum | Ảnh hưởng mô tả cho hệ nguồn, không policy đích. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 90 / in 91/97](../assets/pages/R01/pdf-090.png), [PDF 91 / in 92/97](../assets/pages/R01/pdf-091.png), [PDF 92 / in 93/97](../assets/pages/R01/pdf-092.png), [PDF 93 / in 94/97](../assets/pages/R01/pdf-093.png), [PDF 94 / in 95/97](../assets/pages/R01/pdf-094.png) |
| message.context | Axis / beam / command / part | diagnostic | references | Giữ context để truy nguyên. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 90 / in 91/97](../assets/pages/R01/pdf-090.png), [PDF 95 / in 96/97](../assets/pages/R01/pdf-095.png) |
| message.history | History / acknowledge / clear | chưa đặc tả | unknown | Chưa đủ alarm center, retention và điều kiện clear. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 90 / in 91/97](../assets/pages/R01/pdf-090.png), [PDF 95 / in 96/97](../assets/pages/R01/pdf-095.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-ALARM-001-A01 | Information/quantity event | Feature nguồn | Hiện nội dung | Một số popup có thời gian; không suy mọi popup tự đóng. | manual-text | [PDF 19 / in 20/97](../assets/pages/R01/pdf-019.png), [PDF 36 / in 37/97](../assets/pages/R01/pdf-036.png), [PDF 71 / in 72/97](../assets/pages/R01/pdf-071.png) |
| CT-ALARM-001-A02 | Tra mã | Biết namespace controller/beam | Đọc bảng description/comment | Bảng không exhaustive. | manual-text | [PDF 90 / in 91/97](../assets/pages/R01/pdf-090.png), [PDF 95 / in 96/97](../assets/pages/R01/pdf-095.png) |
| CT-ALARM-001-A03 | Reset/acknowledge | Thiếu đặc tả | Chưa xác định đích | Dismiss popup không chứng minh hết nguyên nhân hoặc được chạy lại. | source-gap | [PDF 90 / in 91/97](../assets/pages/R01/pdf-090.png), [PDF 95 / in 96/97](../assets/pages/R01/pdf-095.png) |

## Lưu ý chuyển sang máy đích

- Beam248 ví dụ lỗi lệch Y1/Y2; threshold nguồn không có giá trị mục tiêu máy đích.
- Chỉ dẫn tăng threshold/chạy tay một phía/thao tác thủy lực của nguồn không trở thành procedure máy đích.
- Motion task riêng xác định lỗi/latch/recovery theo control logic thực.

## Còn mở

- SRC-22: thiếu alarm screen/history/ack/clear specification.
- TECH-05: namespace và mapping SMC/drive/application chưa thiết kế.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
