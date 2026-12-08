# CT-STATUS-001 - Machine Status, trace và beam trace

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Quan sát I/O, vị trí trục và thông tin chu trình; hỗ trợ truy vết chẩn đoán.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 13 / in 14/97](../assets/pages/R01/pdf-013.png), [PDF 17 / in 18/97](../assets/pages/R01/pdf-017.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=13). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-STATUS-001-S01 | Machine Status | Các cột digital input/output; vị trí trục; analog input/output; nút Stop. | [Ảnh X00064](../assets/embedded/R01/xref-00064.png) |
| CT-STATUS-001-S02 | Trạng thái có Beam trace | Nút ghi trace xuất hiện khi preference tương ứng bật. | [Ảnh X00113](../assets/embedded/R01/xref-00113.png) |
| CT-STATUS-001-S03 | Beam trace mở | Đồ thị nhiều tín hiệu và thông tin pha chu trình. | [Ảnh X00114](../assets/embedded/R01/xref-00114.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00064](../assets/embedded/R01/xref-00064.png)

X00064: 952 x 535 px; [PDF 13 / in 14/97](../assets/pages/R01/pdf-013.png).

![R01 X00113](../assets/embedded/R01/xref-00113.png)

X00113: 865 x 486 px; [PDF 17 / in 18/97](../assets/pages/R01/pdf-017.png).

![R01 X00114](../assets/embedded/R01/xref-00114.png)

X00114: 865 x 486 px; [PDF 17 / in 18/97](../assets/pages/R01/pdf-017.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| status.io | Digital/analog I/O | runtime | bit/giá trị analog | Các địa chỉ và tên trong ảnh thuộc máy nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 13 / in 14/97](../assets/pages/R01/pdf-013.png) |
| status.axes | Vị trí và chỉ báo trục | runtime | đơn vị trục | Nguồn nêu active/in tolerance, moving, inactive và/hoặc ngoài tolerance. Hình legend dùng xanh cho trạng thái đầu và đều hiện đỏ ở hai dòng sau; ảnh tĩnh chưa phân biệt đủ moving với inactive/outside. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 13 / in 14/97](../assets/pages/R01/pdf-013.png) |
| status.cycle_phase | Thông báo pha | runtime | text | Có thể xuất hiện tùy trạng thái chu trình. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 13 / in 14/97](../assets/pages/R01/pdf-013.png) |
| trace.recording | Đang ghi trace | runtime/chẩn đoán | bool | Beam trace bật/tắt tại Status khi preference cho phép. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 17 / in 18/97](../assets/pages/R01/pdf-017.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-STATUS-001-A01 | Chạm vùng Status | Từ bất kỳ trang theo mô tả nguồn | Mở Status | Đọc/hiển thị trạng thái. | manual-text | [PDF 13 / in 14/97](../assets/pages/R01/pdf-013.png) |
| CT-STATUS-001-A02 | Chạm mũi tên bên trái | Đang ở Status | Thoát Status | Không tự suy Stop hoặc reset lỗi. | manual-text | [PDF 13 / in 14/97](../assets/pages/R01/pdf-013.png) |
| CT-STATUS-001-A03 | Tracer / Beam trace | Tính năng được cấu hình | Bắt đầu ghi; nguồn mô tả ghi qua chu kỳ chấn; beam trace có thể tự mở cuối ghi | Sinh dữ liệu chẩn đoán; xuất Scope trace qua Transfer đòi level 3 trong hệ nguồn. | manual-text | [PDF 13 / in 14/97](../assets/pages/R01/pdf-013.png), [PDF 17 / in 18/97](../assets/pages/R01/pdf-017.png) |

## Lưu ý chuyển sang máy đích

- Không chuyển tên I/O bơm, van, analog pressure và địa chỉ X2.x của hình sang SMC606.
- Tần số lấy mẫu, số điểm, định dạng trace và thao tác xóa không được đặc tả đủ trong user manual.

## Còn mở

- SRC-03: thiếu specification recorder và trang trace chi tiết.
- SRC-10: legend màu tĩnh chưa phân biệt rõ moving với inactive/outside.
- TECH-01: mapping trạng thái SMC/drive, timing và lỗi thuộc task motion riêng.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
