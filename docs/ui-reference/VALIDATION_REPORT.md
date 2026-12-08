# Kiểm tra bộ hồ sơ v0.1

Ngày 08/11/2026. Kết quả: **PASS**. Đây là kiểm tra hồ sơ, không phải test máy hoặc thuật toán chấn.

## Kiểm tra cấu trúc và bằng chứng

- families: 30
- states: 98
- actions: 114
- field_entries: 146
- unique_keys: 145
- pages: 96
- asset_hashes: 166
- image_files_opened: 307
- local_links_checked: 1867
- html_images: 124
- html_filter_matches_for_test: 10

## Bản xem HTML

Render tài liệu local ở viewport 1440 x 1100 và 768 x 1024; không lỗi script, không ảnh hỏng, không tràn chiều ngang ở hai viewport. Kiểm tra tìm kiếm và điều hướng reset bộ lọc đã qua. Đã mở xem ảnh render phần đầu, Numerical với bảng chi tiết và bố cục hẹp; chữ/ảnh/bảng không bị đè hoặc cắt do bố cục. Đây không phải prototype sản phẩm.

## Phạm vi checksum

R01 PDF khớp hash đã cố định; 166 PNG ảnh nhúng khớp checksum và kích thước trong manifest. Các file ảnh trong bộ hồ sơ đều mở được. Kiểm tra mapping trang/nhãn và không dùng các lớp trong suốt làm screenshot.

## Đồng bộ

Đã kiểm tra 431 file giữa bản bàn giao và docs chính; checksum khớp. Các file đích được bảo vệ bằng baseline hoặc hash của lần xuất trước. Báo cáo này được xuất trong lượt đồng bộ cuối.

## Giới hạn

Xem REVIEW_COVERAGE và OPEN_QUESTIONS. Liên kết web ngoài không được kiểm tra lại; không tuyên bố mọi semantics đã đủ hoặc ảnh nguồn đã được soi từng pixel. Chưa chạy GUI hãng, UI sản phẩm hay phần cứng.
