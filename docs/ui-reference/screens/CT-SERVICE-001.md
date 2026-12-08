# CT-SERVICE-001 - Service, Information và Parameter Page được nhắc trong sơ đồ

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Nhánh trang bảo trì; Information có dữ liệu phiên bản, Parameter Page chỉ thấy trong Screen Map.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 11 / in 12/97](../assets/pages/R01/pdf-011.png), [PDF 23 / in 24/97](../assets/pages/R01/pdf-023.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=11). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-SERVICE-001-S01 | Information | Tên hệ, phiên bản các thành phần, data folder và trạng thái hệ thống. | [Ảnh X00182](../assets/embedded/R01/xref-00182.png) |
| CT-SERVICE-001-S02 | Service / Parameter map | Chỉ có sơ đồ thu nhỏ; chưa đủ layout và danh sách tham số. | [Ảnh X00036](../assets/embedded/R01/xref-00036.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00036](../assets/embedded/R01/xref-00036.png)

X00036: 1354 x 1844 px; [PDF 11 / in 12/97](../assets/pages/R01/pdf-011.png).

![R01 X00182](../assets/embedded/R01/xref-00182.png)

X00182: 865 x 504 px; [PDF 23 / in 24/97](../assets/pages/R01/pdf-023.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| info.software_versions | Phiên bản thành phần | chẩn đoán | text | Tên/phiên bản phần mềm đang cài trên hệ nguồn. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 23 / in 24/97](../assets/pages/R01/pdf-023.png) |
| info.data_folder | Data folder | chẩn đoán | path | Đường dẫn trong ảnh là của máy nguồn, không phải đường dẫn yêu cầu cho panel đích. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 23 / in 24/97](../assets/pages/R01/pdf-023.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-SERVICE-001-A01 | Menu > ... > Service > Information | Theo đường dẫn manual | Mở Information | Đọc metadata phần mềm. | manual-text | [PDF 23 / in 24/97](../assets/pages/R01/pdf-023.png) |

## Lưu ý chuyển sang máy đích

- Không tạo thêm trường machine parameters dựa trên ảnh thu nhỏ.
- Trang quyền truy cập/password và đầy đủ Parameter Page cần tài liệu service của đúng sản phẩm nếu muốn tái hiện sâu.

## Còn mở

- SRC-06: source chỉ có map cho Parameter/Service, chưa có đặc tả chi tiết.
- USR-06: operator/setup/service cần phân quyền mức nào?

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
