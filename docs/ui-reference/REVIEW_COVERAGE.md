# Phạm vi rà soát và giới hạn bằng chứng

Ngày 08/11/2026. Hồ sơ v0.1 phục vụ duyệt UI và chức năng tham chiếu, không phải xác nhận tương thích hoặc nghiệm thu máy.

## Nguồn chính R01

- PDF có **96 trang vật lý**. Nhãn in được trích riêng từng trang; phần thân dùng nhãn /97. Xem PAGE_INDEX thay vì tự cộng/trừ số trang.
- Đã đọc phần nội dung PDF7-96, kiểm kê bìa/xuất bản/mục lục PDF1-6; các bảng lỗi bị cắt khi trích đã được đọc lại. Nội dung xuất bản/closing không tạo nhóm UI riêng.
- Đã mở xem 8 contact sheet chứa toàn bộ 96 trang và 28 contact sheet chứa toàn bộ 166 raster ứng viên, bao gồm lớp trong suốt.
- Một số trang được mở riêng để đọc bố cục/chú thích: PDF12 (mẫu pilot), PDF13, PDF29, PDF62. Một số ảnh gốc cũng được mở riêng, gồm navigation/menu, indexation popup và group/batch/Bend No Axis. **Không có nghĩa đã soi pixel từng ảnh trên mọi trang.**
- Trích xuất được 166 ảnh ứng viên ở 186 lượt đặt. 152 ảnh có nội dung nhìn thấy; 14 ảnh là lớp alpha trong suốt được đánh dấu `visible_figure=false` trong manifest và không dùng làm ảnh UI.
- Ảnh gồm screenshot, sơ đồ, ảnh phần cứng và các mảnh hình. Không được báo thành “152 màn hình”.
- Full-page PNG render ở 144 DPI giữ chú thích, mũi tên và hình vector mà trích raster có thể bỏ sót. PNG ảnh nhúng giữ kích thước gốc, không phóng to tạo chi tiết giả.
- PDF gốc SHA-256: `AC02C5BCF1E370F368A8852103F0DA98CB2A8D6EBF16EB10484680DD5879E5D4`.

## Nguồn đối chiếu R02

Chỉ đọc PDF32, 130, 131, 139, 140, 174; xem contact sheet sáu trang và mở PDF140 riêng. Không tuyên bố đã kiểm kê hết 268 trang hoặc toàn bộ chức năng Delem.

## Đầu ra ngữ nghĩa

- 30 nhóm màn hình/thành phần/trạng thái, 98 mục trạng thái hoặc biến thể.
- 114 mục thao tác trong FUNCTION_MATRIX; đây là mức mô tả nguồn, chưa exhaustive cho mọi error/cancel/role.
- 146 mục dữ liệu theo nhóm, tương ứng 145 khóa tài liệu riêng biệt; `part.name` được dùng ở cả Numerical và Part menu. Chưa là schema implementation.
- 10 luồng tổng hợp trong NAVIGATION; phần hành vi đề xuất cho prototype được ghi rõ.
- Các states không có screenshot riêng có `xref=null`; không tạo ảnh tưởng tượng để lấp khoảng trống.

## Chưa thực hiện

Chưa chạy phần mềm/vendor simulator, chưa test tương tác GUI của hãng, chưa chọn HMI/framework, chưa tạo UI sản phẩm, chưa kết nối controller/drive và chưa xác minh thuật toán chấn/Y1-Y2. Không có hoạt động Computer Use trong phần kiểm kê nguồn này; hình tĩnh được xem bằng công cụ xem ảnh.

Việc kiểm tra hồ sơ gồm liên kết/trang/ảnh, checksum và consistency cấu trúc. Kết quả chi tiết ghi trong VALIDATION_REPORT. Điều đó không chứng minh mọi nội dung nghiệp vụ đã hết khoảng trống, hoặc ảnh tĩnh đã đủ để tái hiện chính xác 100% phần mềm nguồn.

## Chỉnh các cách hiểu dễ sai

- Semi-auto hold hơn 2 s ở PDF12 và hơn 1 s ở PDF32: giữ mâu thuẫn.
- PDF29 nói “3 actions” nhưng minh họa bốn thao tác: giữ danh sách có thật, ghi lỗi đếm của nguồn.
- Dwell/auto-return TDC-BDC ở PDF35: ghi rõ câu chưa thống nhất.
- Legend PDF13 không cung cấp đủ khác biệt động giữa hai indicator đỏ. Không tự ghi “xám là đang chạy”.
- Bend List cơ bản khác tính năng customization/extra numerical bend chỉ VisiTouch; không loại toàn bộ nhóm khỏi CybTouch.
- Correction R01 nhập góc đo; Delem có cả delta trực tiếp và calculator nhập góc đo.
- Machine-parameter backup không chứa parts/tools; package Transfer và File management là các luồng khác.

- Rà ảnh native trong bước ui-spec: sửa mapping CT-PARTS-001-S03 New = X00778, S04 Load = X00777; hai nhãn ảnh trước đó bị đảo. Xem drafts/v0.1/SOURCE_REVIEW_LOG.md. Ảnh và checksum nguồn không đổi.
