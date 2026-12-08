# CT-CORR-001 - Bù góc, Y1/Y2, pinch point, chiều dày và cữ

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Tách dữ liệu nominal của part khỏi hiệu chỉnh từ kết quả đo.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 37 / in 38/97](../assets/pages/R01/pdf-037.png), [PDF 62 / in 63/97](../assets/pages/R01/pdf-062.png), [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png), [PDF 64 / in 65/97](../assets/pages/R01/pdf-064.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=62). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-CORR-001-S01 | Trang correction | Các mode Y chung, Y1/Y2 riêng và Y1/crowning/Y2; axes corrections ở dưới. | [Ảnh X00715](../assets/embedded/R01/xref-00715.png) |
| CT-CORR-001-S02 | Nhập góc đo | Keypad cho measured angle, không phải nhập delta vào cùng ô. | [Ảnh X00736](../assets/embedded/R01/xref-00736.png) |
| CT-CORR-001-S03 | Correction trên Numerical | Các giá trị bù cữ/Y xuất hiện bên cạnh giá trị lập trình. | [Ảnh X00749](../assets/embedded/R01/xref-00749.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00715](../assets/embedded/R01/xref-00715.png)

X00715: 952 x 556 px; [PDF 62 / in 63/97](../assets/pages/R01/pdf-062.png).

![R01 X00736](../assets/embedded/R01/xref-00736.png)

X00736: 206 x 286 px; [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png).

![R01 X00749](../assets/embedded/R01/xref-00749.png)

X00749: 952 x 556 px; [PDF 64 / in 65/97](../assets/pages/R01/pdf-064.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| correction.measured_angle | Góc thực đo | bend/measurement | degree | Nhập góc đo; hệ nguồn tự tính các bù Y. Không dùng quy ước delta Delem cho ô này. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png) |
| correction.mode | Mode correction | bend | coupled/separate/crowning | Có thể không hiện một số mode tùy cấu hình máy. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 62 / in 63/97](../assets/pages/R01/pdf-062.png) |
| correction.y | Y1 / Y2 correction | bend | length | Có thể fine-tune theo vị trí phôi; giữ tách với nominal target. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 62 / in 63/97](../assets/pages/R01/pdf-062.png), [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png) |
| correction.crowning | Crowning correction | bend | length | Thêm bù cho giá trị crowning, chỉ khi có cơ cấu/feature tương ứng. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png) |
| correction.pinch | Pinch-point correction | bend | length | Giá trị xám bên cạnh là PP do hệ nguồn tính, bù áp dụng lên đó. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png) |
| correction.thickness | Thickness correction | ảnh trang correction | length | Có nhãn trong hình; manual chưa giải thích đủ cách phân bố/lưu và ảnh hưởng tính toán. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 62 / in 63/97](../assets/pages/R01/pdf-062.png) |
| correction.axes | Bù X/R/Z và các trục | bend | đơn vị trục | Có thể dương/âm và được cộng vào vị trí theo nguồn; cữ cũng sửa trực tiếp trên Numerical. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 64 / in 65/97](../assets/pages/R01/pdf-064.png) |
| correction.estimate | Degrees/mm indicative | UI/calculation | degree per length | Số chỉ dẫn phụ thuộc tool; không phải hệ số cố định cho mọi vật liệu/máy. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 62 / in 63/97](../assets/pages/R01/pdf-062.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-CORR-001-A01 | Mở Corrections và chọn mode | Đã nhập bending length; mode được machine config cho phép | Hiện các ô correction tương ứng | Nguồn lưu corrections riêng với program data. | manual-text | [PDF 62 / in 63/97](../assets/pages/R01/pdf-062.png) |
| CT-CORR-001-A02 | Nhập góc thực đo | Có kết quả đo sau bend | Hệ nguồn tính bù Y1/Y2 | Không ghi đè góc nominal của part. | manual-text | [PDF 62 / in 63/97](../assets/pages/R01/pdf-062.png), [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png) |
| CT-CORR-001-A03 | Fine tune Y1/Y2 / crowning / pinch / axes | Đúng trường/mode | Thay correction riêng | Các bù có thể đưa hai đầu tới giới hạn synchronism; nguồn có lỗi cảnh báo. | manual-text | [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png), [PDF 64 / in 65/97](../assets/pages/R01/pdf-064.png) |
| CT-CORR-001-A04 | Reset angle corrections | Dùng nút reset tại nhập góc theo nguồn | Xóa/reset các angle corrections | Không tự suy reset cả bù BDC global hoặc mọi axes correction. | manual-text | [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png) |
| CT-CORR-001-A05 | Copy to all correction filters | Chỉ khi ngữ cảnh nguồn cho phép; hình mô tả visible khi one angle correction | Mở bộ lọc áp dụng nhiều bước | Cần lưu phạm vi bù và bộ lọc tách biệt. | manual-text | [PDF 37 / in 38/97](../assets/pages/R01/pdf-037.png), [PDF 63 / in 64/97](../assets/pages/R01/pdf-063.png) |

## Lưu ý chuyển sang máy đích

- R01 không cung cấp thuật toán đổi measured angle sang dịch chuyển vít me; mô phỏng phải ghi rõ khi kết quả là dữ liệu giả.
- BDC correction toàn cục ở Preferences vẫn áp dụng nhưng không hiện tại đây theo PDF 16.
- R02 phân biệt ô nhập delta và cửa sổ Calculate corrections; xem DELEM_CROSSCHECK.md, không trộn semantics.

## Còn mở

- USR-04: mức tính thật/bảng đo mẫu; USR-02: profile Y hay Y1-Y2.
- SRC-13: thiếu quy tắc cộng dồn và phạm vi reset/copy đầy đủ cho mọi correction.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
