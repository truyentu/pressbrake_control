# CT-AIDS-001 - Bending aids A/H và sheet support

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Hỗ trợ nâng/đỡ phôi; tùy chọn cơ khí chưa thuộc cấu hình đã chốt.

**Khả dụng nguồn:** Tùy chọn cần cơ cấu và trục phụ; chưa xác định cho máy đích

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 75 / in 76/97](../assets/pages/R01/pdf-075.png), [PDF 76 / in 77/97](../assets/pages/R01/pdf-076.png), [PDF 77 / in 78/97](../assets/pages/R01/pdf-077.png), [PDF 78 / in 79/97](../assets/pages/R01/pdf-078.png), [PDF 79 / in 80/97](../assets/pages/R01/pdf-079.png), [PDF 80 / in 81/97](../assets/pages/R01/pdf-080.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=75). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-AIDS-001-S01 | A/H trên Numerical | Enable aid/support. | [Ảnh X00849](../assets/embedded/R01/xref-00849.png) |
| CT-AIDS-001-S02 | Advanced parameters | Bending/tracking/return/corrections. | [Ảnh X00858](../assets/embedded/R01/xref-00858.png) |
| CT-AIDS-001-S03 | Return modes | Không theo phôi hoặc theo toàn phần. | [Ảnh X00867](../assets/embedded/R01/xref-00867.png) |
| CT-AIDS-001-S04 | Partial return | Theo phôi một phần. | [Ảnh X00884](../assets/embedded/R01/xref-00884.png) |
| CT-AIDS-001-S05 | Pre-bend / H correction | Tình huống đặc biệt. | [Ảnh X00888](../assets/embedded/R01/xref-00888.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00849](../assets/embedded/R01/xref-00849.png)

X00849: 683 x 384 px; [PDF 75 / in 76/97](../assets/pages/R01/pdf-075.png).

![R01 X00858](../assets/embedded/R01/xref-00858.png)

X00858: 865 x 486 px; [PDF 76 / in 77/97](../assets/pages/R01/pdf-076.png).

![R01 X00860](../assets/embedded/R01/xref-00860.png)

X00860: 295 x 253 px; [PDF 76 / in 77/97](../assets/pages/R01/pdf-076.png).

![R01 X00863](../assets/embedded/R01/xref-00863.png)

X00863: 262 x 182 px; [PDF 77 / in 78/97](../assets/pages/R01/pdf-077.png).

![R01 X00864](../assets/embedded/R01/xref-00864.png)

X00864: 253 x 194 px; [PDF 77 / in 78/97](../assets/pages/R01/pdf-077.png).

![R01 X00867](../assets/embedded/R01/xref-00867.png)

X00867: 304 x 246 px; [PDF 78 / in 79/97](../assets/pages/R01/pdf-078.png).

![R01 X00872](../assets/embedded/R01/xref-00872.png)

X00872: 385 x 142 px; [PDF 78 / in 79/97](../assets/pages/R01/pdf-078.png).

![R01 X00884](../assets/embedded/R01/xref-00884.png)

X00884: 267 x 206 px; [PDF 79 / in 80/97](../assets/pages/R01/pdf-079.png).

![R01 X00888](../assets/embedded/R01/xref-00888.png)

X00888: 579 x 332 px; [PDF 80 / in 81/97](../assets/pages/R01/pdf-080.png).

![R01 X00891](../assets/embedded/R01/xref-00891.png)

X00891: 606 x 258 px; [PDF 80 / in 81/97](../assets/pages/R01/pdf-080.png).

![R01 X00896](../assets/embedded/R01/xref-00896.png)

X00896: 588 x 263 px; [PDF 80 / in 81/97](../assets/pages/R01/pdf-080.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| aids.mode | A / H / A+H | bend/config | enum | Cơ cấu kết hợp nguồn không cho A một mình; H dùng riêng được. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 75 / in 76/97](../assets/pages/R01/pdf-075.png) |
| aids.prebend | Force stop at pinch / Prebend angle | bend | bool/degree | Dừng ngắn ở PP để đồng bộ; góc đã pre-bend. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 76 / in 77/97](../assets/pages/R01/pdf-076.png), [PDF 80 / in 81/97](../assets/pages/R01/pdf-080.png) |
| aids.tracking | Slow return / upward distance / speed / end angle | bend | bool/%/length per s/degree | Upward distance liên hệ với downward angle trong hệ nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 76 / in 77/97](../assets/pages/R01/pdf-076.png), [PDF 77 / in 78/97](../assets/pages/R01/pdf-077.png) |
| aids.return | End return downward angle / Downward speed | bend | degree/% | Góc trống khác góc 0 ở ví dụ: chờ TDC hoặc về cùng lúc. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 77 / in 78/97](../assets/pages/R01/pdf-077.png), [PDF 78 / in 79/97](../assets/pages/R01/pdf-078.png) |
| aids.correction | Final angle / height correction | bend | degree/length | Bù cuối hành trình aid khác bù góc chấn chính. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 77 / in 78/97](../assets/pages/R01/pdf-077.png) |
| aids.h_override | H chỉnh tay | bend | length | Đen sau override; Reset khôi phục giá trị tính. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 80 / in 81/97](../assets/pages/R01/pdf-080.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-AIDS-001-A01 | Chạm A hoặc H | Có cơ cấu tương ứng | Bật aid/support | Phụ thuộc kinematic OEM. | manual-text | [PDF 75 / in 76/97](../assets/pages/R01/pdf-075.png) |
| CT-AIDS-001-A02 | Sửa advanced tracking/return | Đã có aid | Đổi pha/tốc độ/góc dừng | Nguồn tính field liên hệ; chưa có thuật toán đồng bộ đầy đủ. | manual-text | [PDF 76 / in 77/97](../assets/pages/R01/pdf-076.png), [PDF 77 / in 78/97](../assets/pages/R01/pdf-077.png), [PDF 78 / in 79/97](../assets/pages/R01/pdf-078.png), [PDF 79 / in 80/97](../assets/pages/R01/pdf-079.png) |
| CT-AIDS-001-A03 | Nhập pre-bend hoặc sửa H | Phôi đặc biệt | Đổi start angle/H | Reset H về tính tự động. | manual-text | [PDF 80 / in 81/97](../assets/pages/R01/pdf-080.png) |

## Lưu ý chuyển sang máy đích

- Khoảng số trong manual thuộc hệ nguồn, không là giới hạn máy đích.
- Chưa suy đủ 6 trục cho mọi tùy chọn A/H.

## Còn mở

- USR-02: máy có aid/support không?
- SRC-19: thiếu kinematic/tracking algorithm.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
