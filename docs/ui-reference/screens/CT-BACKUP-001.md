# CT-BACKUP-001 - Backup / Restore tham số máy

Bản kiểm kê v0.1, ngày 08/11/2026. Đây là mô tả nguồn, chưa phải tính năng sản phẩm đã duyệt.

**Mục đích:** Sao lưu cấu hình máy; phân biệt với chương trình và dao cối.

**Khả dụng nguồn:** Phụ thuộc cấu hình; áp dụng sản phẩm chưa duyệt

## Nguồn

R01 - CybTouch 15PS Win / VisiTouch, V1.6 January 2024. [PDF 28 / in 29/97](../assets/pages/R01/pdf-028.png).

[PDF gốc](../../references/manuals/cybtouch-v16.pdf#page=28). Metadata/checksum/toạ độ: [ASSET_MANIFEST.json](../ASSET_MANIFEST.json).

## Các trạng thái và biến thể

| ID trạng thái | Tên | Ý nghĩa / giới hạn | Bằng chứng |
| --- | --- | --- | --- |
| CT-BACKUP-001-S01 | Danh sách Backup | Danh sách file, metadata bản chọn, create/restore và delete. | [Ảnh X00235](../assets/embedded/R01/xref-00235.png) |

## Ảnh tham chiếu

Ảnh nhúng giữ độ phân giải gốc; kích thước ảnh không xác định độ phân giải panel. Mở ảnh toàn trang khi cần đọc mũi tên, chú thích hoặc hình vector PDF.

![R01 X00235](../assets/embedded/R01/xref-00235.png)

X00235: 764 x 428 px; [PDF 28 / in 29/97](../assets/pages/R01/pdf-028.png).

## Dữ liệu và trường nhập

Tên khóa dưới đây để đối chiếu tài liệu, chưa là schema/API được duyệt.

| Khóa | Nhãn | Phạm vi | Đơn vị/kiểu | Ý nghĩa | Giới hạn chưa đủ | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| backup.selected | Bản backup đang chọn | tệp | name/date/size | Nội dung chỉ machine parameters theo source, không chứa parts/tools. | Nguồn chưa nêu đủ giới hạn/default; không lấy số minh họa làm cấu hình máy. | [PDF 28 / in 29/97](../assets/pages/R01/pdf-028.png) |

## Thao tác và kết quả

| ID | Sự kiện | Điều kiện theo nguồn | Kết quả | Tác động dữ liệu | Mức bằng chứng | Nguồn |
| --- | --- | --- | --- | --- | --- | --- |
| CT-BACKUP-001-A01 | Create backup | Tại trang Backup | Tạo bản sao machine parameters | Không thay thế việc lưu parts/tools qua Transfer. | manual-text | [PDF 28 / in 29/97](../assets/pages/R01/pdf-028.png) |
| CT-BACKUP-001-A02 | Select + Restore | Có bản backup | Khôi phục machine configuration | Nguồn chưa nêu xác nhận/restart và kiểm tra tương thích. | manual-text | [PDF 28 / in 29/97](../assets/pages/R01/pdf-028.png) |
| CT-BACKUP-001-A03 | Select + Delete | Có bản backup | Xóa bản đã chọn | Chính sách xác nhận và khôi phục chưa nêu đủ. | manual-text | [PDF 28 / in 29/97](../assets/pages/R01/pdf-028.png) |

## Lưu ý chuyển sang máy đích

- Tên yearly/monthly/weekly trong hình là ví dụ; lịch backup và retention chưa đủ để coi là chức năng đích đã chốt.

## Còn mở

- USR-05/USR-06: storage, phạm vi backup và quyền restore sẽ quyết định theo HMI/model dữ liệu.

[Catalogue](../SCREEN_CATALOG.md) | [Luồng thao tác](../NAVIGATION.md) | [Câu hỏi](../OPEN_QUESTIONS.md)
