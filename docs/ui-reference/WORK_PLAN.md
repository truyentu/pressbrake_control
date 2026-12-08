# Kế hoạch kiểm kê UI và đặc tả luồng

- Người dùng đã đồng ý thực hiện ngày 08/11/2026.
- Phạm vi chính: toàn bộ 96 trang vật lý R01; kiểm kê chức năng có và không có trên CybTouch trong manual kết hợp VisiTouch/CybTouch.
- R02 Delem chỉ đối chiếu có mục tiêu khi cần làm rõ nghiệp vụ; không coi đã kiểm kê toàn bộ 268 trang.
- Đầu ra: chỉ mục trang/ảnh, catalogue theo nhóm màn hình/trạng thái, đặc tả từng nhóm, luồng thao tác, bảng chức năng/dữ liệu, câu hỏi cần người dùng quyết định và hướng dẫn tiếp nhận cho Codex.

## Trình tự

1. Cố định PDF/checksum và baseline các file hồ sơ có sẵn.
2. Render toàn bộ R01; trích ảnh nhúng theo kích thước, giữ ảnh nguyên trang và tọa độ nguồn.
3. Đọc chữ toàn bộ R01; mở xem contact sheet tất cả trang và các ảnh lớn, mở riêng ảnh cần soi chi tiết. Ghi riêng mức kiểm tra hình; không tuyên bố font/pixel chính xác khi chưa có căn cứ.
4. Đặc tả màn hình, trạng thái, trường nhập, điều kiện, tác động dữ liệu, điều hướng và các chỗ manual chưa nói đủ.
5. Đối chiếu một số mục R02 khi hữu ích; giữ rõ nguồn và không trộn quy tắc hai hãng thành một yêu cầu đã chốt.
6. Rà soát liên kết, page mapping, ảnh, các dấu phụ thuộc máy/tùy chọn và câu hỏi còn mở.
7. Xuất bộ tài liệu để người dùng duyệt quyết định sản phẩm; đồng bộ về docs chính với kiểm tra thay đổi độc lập/checksum.

## Giới hạn

Không tạo UI sản phẩm, chọn framework/panel, chạy phần mềm hãng, tải DLL hoặc kết nối controller. Chưa nhập thuật toán/tín hiệu thủy lực của máy nguồn thành yêu cầu máy servo điện. Những nội dung chưa đủ bằng chứng được ghi rõ, không tự điền.

## Kết quả v0.1

Đã thực hiện các bước kiểm kê, đọc ảnh/chữ, lập 30 nhóm, 98 trạng thái/biến thể, 114 thao tác, 146 mục dữ liệu và 10 luồng. R02 đối chiếu sáu trang. Phạm vi rà soát ghi trong REVIEW_COVERAGE; kiểm tra và đồng bộ ghi trong VALIDATION_REPORT. Người dùng đã chọn bản mô phỏng dạng số trước. Đã chọn cả hai cấu hình dầm Y và Y1-Y2 cho bản mô phỏng. Đã chọn X/R/Z1/Z2, Việt/Anh, mm và tính góc-độ sâu/bù thật với air bending trước. Phần tiếp theo là nghiên cứu bộ tính và thiết kế hành vi sản phẩm đích; không cần kiểm kê lại nguồn từ đầu.
