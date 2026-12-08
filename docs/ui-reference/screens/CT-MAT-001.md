# CT-MAT-001 - Thư viện vật liệu và bảng bù vật liệu

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Định nghĩa vật liệu dùng khi lập trình part và các bảng tùy chọn.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 15 / in 16/97](../assets/pages/R01/pdf-015.png), [PDF 16 / in 17/97](../assets/pages/R01/pdf-016.png), [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=15). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-MAT-001-S01 | Danh sách vật liệu | Hàng vật liệu, hệ số K, sigma, chiều dày, min/max và nút thêm/xóa. | [Ảnh X00094](../assets/embedded/R01/xref-00094.png) |
| CT-MAT-001-S02 | Custom configuration | Chiều dày định trước, springback correction và thickness compensation factor. | [Ảnh X00105](../assets/embedded/R01/xref-00105.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00094](../assets/embedded/R01/xref-00094.png)

X00094: 865 x 486 px; [PDF 15 / in 16/97](../assets/pages/R01/pdf-015.png).

![R01 X00105](../assets/embedded/R01/xref-00105.png)

X00105: 866 x 486 px; [PDF 16 / in 17/97](../assets/pages/R01/pdf-016.png).

![R01 X00328](../assets/embedded/R01/xref-00328.png)

X00328: 332 x 261 px; [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| material.name | Tên vật liệu | thư viện | text | Nguồn có steel, stainless steel, aluminium và cho phép thêm. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 15 / in 16/97](../assets/pages/R01/pdf-015.png), [PDF 16 / in 17/97](../assets/pages/R01/pdf-016.png) |
| material.k_din | K DIN6935 | thư viện | hệ số | Nguồn gọi multiplicator factor; không cung cấp đầy đủ thuật toán khai triển. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 15 / in 16/97](../assets/pages/R01/pdf-015.png) |
| material.sigma | Default sigma | thư viện | pref sigma unit | Giá trị khởi tạo khi chọn vật liệu. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 15 / in 16/97](../assets/pages/R01/pdf-015.png), [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png) |
| material.thickness | Default thickness / min / max | thư viện | pref length unit | Giới hạn chiều dày được chấp nhận cho vật liệu theo nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 15 / in 16/97](../assets/pages/R01/pdf-015.png) |
| material.presets | Predefined thickness | thư viện | danh sách chiều dày | Bật để chọn chiều dày từ danh sách trong phần lập trình. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 16 / in 17/97](../assets/pages/R01/pdf-016.png), [PDF 33 / in 34/97](../assets/pages/R01/pdf-033.png) |
| material.springback | Springback correction | thư viện | bảng theo góc | Bảng hiệu chỉnh theo kinh nghiệm công nghệ; nguồn chưa nêu công thức nội suy. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 16 / in 17/97](../assets/pages/R01/pdf-016.png) |
| material.thickness_factor | Thickness compensation factor | thư viện | bảng theo góc | Các hệ số theo góc; không tự suy giới hạn từ ảnh. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 16 / in 17/97](../assets/pages/R01/pdf-016.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-MAT-001-A01 | Thêm vật liệu | Level 2 theo nguồn | Nhập tên rồi các đặc tính | Thêm bản ghi thư viện. | manual-text | [PDF 15 / in 16/97](../assets/pages/R01/pdf-015.png), [PDF 16 / in 17/97](../assets/pages/R01/pdf-016.png) |
| CT-MAT-001-A02 | Xóa vật liệu | Chọn vật liệu | Xác nhận xóa | Xóa bản ghi; ảnh hưởng part đang dùng chưa được nguồn giải thích. | manual-text | [PDF 16 / in 17/97](../assets/pages/R01/pdf-016.png) |
| CT-MAT-001-A03 | Mở Custom configuration | Vật liệu đang chọn | Sửa bảng/preset tương ứng | Cập nhật dữ liệu vật liệu. | manual-text | [PDF 16 / in 17/97](../assets/pages/R01/pdf-016.png) |

## Lưu ý chuyển sang máy đích

- Giá trị 45, 1.00, 0.50, 99.00 trong screenshot là ví dụ, không dùng làm bộ vật liệu mặc định của sản phẩm.
- Công thức springback, bend allowance và cách chuyển sigma sang lực cần nghiên cứu riêng.

## Còn mở

- USR-04: cần bộ vật liệu thật của xưởng khi chạy tính toán thật.
- SRC-05: thiếu xử lý vật liệu bị xóa nhưng còn part tham chiếu.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
