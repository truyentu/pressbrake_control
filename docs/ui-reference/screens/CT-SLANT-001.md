# CT-SLANT-001 - Slanted bend và template A-B-C

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Tính vị trí hai ngón cữ X độc lập từ template bend nghiêng.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 86 / in 87/97](../assets/pages/R01/pdf-086.png), [PDF 87 / in 88/97](../assets/pages/R01/pdf-087.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=86). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-SLANT-001-S01 | Enable và template | Chọn cấu hình bend. | [Ảnh X00944](../assets/embedded/R01/xref-00944.png) |
| CT-SLANT-001-S02 | Nhập A-B-C | Các mẫu hình học và kết quả cữ. | [Ảnh X00949](../assets/embedded/R01/xref-00949.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00944](../assets/embedded/R01/xref-00944.png)

X00944: 368 x 220 px; [PDF 86 / in 87/97](../assets/pages/R01/pdf-086.png).

![R01 X00945](../assets/embedded/R01/xref-00945.png)

X00945: 865 x 486 px; [PDF 86 / in 87/97](../assets/pages/R01/pdf-086.png).

![R01 X00942](../assets/embedded/R01/xref-00942.png)

X00942: 865 x 486 px; [PDF 86 / in 87/97](../assets/pages/R01/pdf-086.png).

![R01 X00943](../assets/embedded/R01/xref-00943.png)

X00943: 368 x 220 px; [PDF 86 / in 87/97](../assets/pages/R01/pdf-086.png).

![R01 X00950](../assets/embedded/R01/xref-00950.png)

X00950: 368 x 220 px; [PDF 87 / in 88/97](../assets/pages/R01/pdf-087.png).

![R01 X00949](../assets/embedded/R01/xref-00949.png)

X00949: 368 x 220 px; [PDF 87 / in 88/97](../assets/pages/R01/pdf-087.png).

![R01 X00957](../assets/embedded/R01/xref-00957.png)

X00957: 789 x 255 px; [PDF 87 / in 88/97](../assets/pages/R01/pdf-087.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| slant.enabled | Slanted on/off | bend | bool | Nguồn yêu cầu hai ngón cữ X motorized. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 86 / in 87/97](../assets/pages/R01/pdf-086.png) |
| slant.template | Bend configuration | bend | template | Quyết định nghĩa các ô A/B/C. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 86 / in 87/97](../assets/pages/R01/pdf-086.png), [PDF 87 / in 88/97](../assets/pages/R01/pdf-087.png) |
| slant.dimensions | A / B / C | bend/template | length | Nhập theo từng hình; không cùng nghĩa cho mọi mẫu. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 87 / in 88/97](../assets/pages/R01/pdf-087.png) |
| slant.result | Gauges position / bending length | calculation | length | Nguồn tự tính; thiếu equations/coordinate conventions đầy đủ. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 87 / in 88/97](../assets/pages/R01/pdf-087.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-SLANT-001-A01 | Slanted icon > template | Có hai cữ X motorized | Mở ô hình học | Bật tính năng. | manual-text | [PDF 86 / in 87/97](../assets/pages/R01/pdf-086.png) |
| CT-SLANT-001-A02 | Nhập đủ A-B-C | Đúng template | Tính vị trí cữ và chiều dài chấn | Không cho thoát khi thiếu tham số. | manual-text | [PDF 87 / in 88/97](../assets/pages/R01/pdf-087.png) |
| CT-SLANT-001-A03 | Deactivate | Muốn dừng cấu hình | Tắt slanted | Policy giữ/xóa số cũ chưa rõ. | manual-text | [PDF 87 / in 88/97](../assets/pages/R01/pdf-087.png) |

## Lưu ý chuyển sang máy đích

- Hai cữ X độc lập khác hai trục dầm Y1-Y2.
- A/B/C không là axis mapping.

## Còn mở

- USR-02: chưa chọn loại cữ.
- SRC-20: thiếu phương trình, hướng trục và validation từng template.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
