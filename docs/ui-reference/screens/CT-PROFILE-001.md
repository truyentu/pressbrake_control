# CT-PROFILE-001 - Tạo profile 2D: TouchProfile, L-Alpha, U-W và nhiều section

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Mô tả hình học chi tiết bằng sketch hoặc bảng; chuyển sang chọn thứ tự chấn.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 46 / in 47/97](../assets/pages/R01/pdf-046.png), [PDF 47 / in 48/97](../assets/pages/R01/pdf-047.png), [PDF 48 / in 49/97](../assets/pages/R01/pdf-048.png), [PDF 49 / in 50/97](../assets/pages/R01/pdf-049.png), [PDF 50 / in 51/97](../assets/pages/R01/pdf-050.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=46). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-PROFILE-001-S01 | Profile editor | Bảng length-angle, sketch, tooling, material và unfolded lengths. | [Ảnh X00511](../assets/embedded/R01/xref-00511.png) |
| CT-PROFILE-001-S02 | More của bend | Special tool, fixed length và step bending. | [Ảnh X00532](../assets/embedded/R01/xref-00532.png) |
| CT-PROFILE-001-S03 | L-Alpha table | Bend number, flange ngoài, angle và More. | [Ảnh X00568](../assets/embedded/R01/xref-00568.png) |
| CT-PROFILE-001-S04 | U-W | Tham chiếu segment có điểm vàng; U/W xác định segment tiếp. | [Ảnh X00575](../assets/embedded/R01/xref-00575.png) |
| CT-PROFILE-001-S05 | Section 1 / section tiếp | Nhiều profile trong cùng program; mỗi section có hình học riêng. | [Ảnh X00586](../assets/embedded/R01/xref-00586.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00511](../assets/embedded/R01/xref-00511.png)

X00511: 851 x 476 px; [PDF 46 / in 47/97](../assets/pages/R01/pdf-046.png).

![R01 X00532](../assets/embedded/R01/xref-00532.png)

X00532: 433 x 190 px; [PDF 47 / in 48/97](../assets/pages/R01/pdf-047.png).

![R01 X00568](../assets/embedded/R01/xref-00568.png)

X00568: 334 x 317 px; [PDF 48 / in 49/97](../assets/pages/R01/pdf-048.png).

![R01 X00575](../assets/embedded/R01/xref-00575.png)

X00575: 865 x 380 px; [PDF 49 / in 50/97](../assets/pages/R01/pdf-049.png).

![R01 X00576](../assets/embedded/R01/xref-00576.png)

X00576: 866 x 452 px; [PDF 49 / in 50/97](../assets/pages/R01/pdf-049.png).

![R01 X00586](../assets/embedded/R01/xref-00586.png)

X00586: 866 x 452 px; [PDF 50 / in 51/97](../assets/pages/R01/pdf-050.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| profile.segments | Các đoạn và góc | part/section | length/degree | L-Alpha nhập flange ngoài và angle; sketch cho sửa từng đoạn/góc. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 47 / in 48/97](../assets/pages/R01/pdf-047.png), [PDF 48 / in 49/97](../assets/pages/R01/pdf-048.png) |
| profile.uw | U/W tương đối đoạn tham chiếu | section | length | Nguồn tính chiều dài từ U/W; không là trục máy U/W. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 48 / in 49/97](../assets/pages/R01/pdf-048.png), [PDF 49 / in 50/97](../assets/pages/R01/pdf-049.png) |
| profile.unfolded | Unfolded calculated / real | part/section | length | Real khác calculated có thể chọn đoạn giữ chiều dài; phụ thuộc tooling và K-DIN nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 46 / in 47/97](../assets/pages/R01/pdf-046.png), [PDF 47 / in 48/97](../assets/pages/R01/pdf-047.png) |
| profile.sections | Section list | part | ordered sections | Tạo nhiều profile của một part; ví dụ box trong nguồn không phải kích thước mẫu bắt buộc. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 49 / in 50/97](../assets/pages/R01/pdf-049.png), [PDF 50 / in 51/97](../assets/pages/R01/pdf-050.png) |
| profile.special | More: special tool / large radius | bend | tool/radius/options | Có thể bị giới hạn tool theo station đã định nghĩa. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 47 / in 48/97](../assets/pages/R01/pdf-047.png), [PDF 48 / in 49/97](../assets/pages/R01/pdf-048.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-PROFILE-001-A01 | Tên part > New > Graphical 2D | Tool/material/thickness đã chọn | Mở profile editor | Tạo part đồ họa. | manual-text | [PDF 46 / in 47/97](../assets/pages/R01/pdf-046.png) |
| CT-PROFILE-001-A02 | Chạm canvas thêm đoạn; chọn giữa đoạn/góc để sửa | TouchProfile | Cập nhật sketch và kích thước; undo đoạn cuối, zoom vùng | Chỉ nguồn nêu các thao tác này; không có đầy đủ constraint solver. | manual-text | [PDF 47 / in 48/97](../assets/pages/R01/pdf-047.png) |
| CT-PROFILE-001-A03 | L-Alpha: thêm/xóa/đổi thứ tự | Đang ở bảng | Đổi các đoạn/bend và More | Cập nhật hình học section. | manual-text | [PDF 48 / in 49/97](../assets/pages/R01/pdf-048.png) |
| CT-PROFILE-001-A04 | Chọn đoạn; mở U-W; nhập U/W | Đoạn tham chiếu được đánh dấu vàng | Tính đoạn từ reference | Không coi U/W là tọa độ cơ khí. | manual-text | [PDF 48 / in 49/97](../assets/pages/R01/pdf-048.png), [PDF 49 / in 50/97](../assets/pages/R01/pdf-049.png) |
| CT-PROFILE-001-A05 | Section > thêm section | Đã có section đầu | Chuyển sang section mới để vẽ | Bổ sung section trong cùng part. | manual-text | [PDF 49 / in 50/97](../assets/pages/R01/pdf-049.png), [PDF 50 / in 51/97](../assets/pages/R01/pdf-050.png) |
| CT-PROFILE-001-A06 | Bend sequencing button | Các segment/angle đã chỉnh | Mở CT-SEQUENCE-001 | Chuẩn bị xác định thứ tự, chưa chạy máy. | manual-text | [PDF 47 / in 48/97](../assets/pages/R01/pdf-047.png), [PDF 48 / in 49/97](../assets/pages/R01/pdf-048.png) |

## Lưu ý chuyển sang máy đích

- Tính bend allowance/unfolded, radius, collision và automatic sequence cần thuật toán riêng; screenshot không chứa thuật toán.
- Đây là ứng viên mở rộng; chưa chốt vào bản UI đầu.

## Còn mở

- USR-01 đã chốt: dạng số trước; 2D để giai đoạn sau. Xem USER_REVIEW để biết quyết định mới nhất.
- SRC-12: thiếu tolerances hình học, profile tự cắt, ràng buộc shape và dữ liệu CAD import part.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
