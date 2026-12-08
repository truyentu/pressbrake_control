# Phần anh cần góp sức và duyệt

Catalogue nguồn v0.1 đã được lập. Anh không cần screenshot từng trang hoặc mô tả lại các nút mà manual đã giải thích. Mở [CATALOGUE.html](CATALOGUE.html) để xem hình; mỗi nhóm có phần dữ liệu và thao tác mở rộng.

## Phạm vi đã được anh chọn

**USR-01 - Đã chốt ngày 08/11/2026:** dạng số trước, gồm tạo/lưu chương trình, nhập bend, bù góc và trạng thái mô phỏng. Vòng thao tác sẽ được đặc tả từ tạo part > nhập bend > lưu/mở > mô phỏng hoàn tất bend > nhập góc đo/bù. 2D để giai đoạn sau.

**USR-02 - Phần cấu hình dầm đã chốt ngày 08/11/2026:** bản mô phỏng hỗ trợ cả **Y** và **Y1-Y2**. Đã chọn cữ **X/R/Z1/Z2**: cấu hình đơn Y/X/R/Z1/Z2 (5 trục), cấu hình đôi Y1/Y2/X/R/Z1/Z2 (6 trục).

**USR-03:** đã chọn chuyển đổi **Việt/Anh**, chiều dài **mm**.

**USR-04 - Mức tính đã chốt:** tính góc thành độ sâu và tính bù góc **thật ngay bản đầu**, **air bending trước**. Thuật toán và bộ dữ liệu đối chiếu đang cần nghiên cứu. [Tổng hợp phạm vi](../NUMERICAL_UI_SCOPE.md) / [yêu cầu bộ tính](../CALCULATION_REQUIREMENTS.md).

14 nhóm tham chiếu liên quan; mức tính năng cụ thể dưới đây tiếp tục là đề xuất để đặc tả:

| Nhóm | Mức làm đề xuất cho bản đầu |
| --- | --- |
| NAV, INPUT | Bố cục chung, menu, keypad, xác nhận/hủy và chọn giá trị |
| NUM, ATTR | Chương trình nhiều bend; góc/chiều sâu, cữ và thuộc tính cơ bản; chưa mặc định mọi chế độ đặc biệt |
| MAT, PUNCH, DIE | Chọn/sửa bộ dữ liệu mẫu cơ bản; DXF và load-curve nâng cao để sau |
| PARTS | New/Save/Save as/Load và xác nhận xóa; chính sách dữ liệu cần được duyệt |
| CORR | Nhập góc đo, tính bù thật và hiển thị correction; cần mô hình và dữ liệu kiểm chứng |
| RUN, MANUAL | Các trạng thái và thao tác mô phỏng, không phát lệnh controller |
| STATUS, ALARM | Trạng thái trục/I/O/lỗi mẫu để kiểm tra hiển thị |
| PREF | Ngôn ngữ/đơn vị và một số lựa chọn hiển thị đã chọn |

Các nhóm còn lại vẫn có trong catalogue tham chiếu, **chưa được tự đưa vào implementation**. Quyết định dạng số trước đã có; việc đưa đủ mọi tính năng của 14 nhóm vào bản đầu chưa được chốt.

**USR-04 - Ca mẫu đã trả lời:** thép tấm **3 mm**, thông số còn lại giao chọn theo thông lệ công nghiệp. Đã lập [bộ tham chiếu](../AIR_BENDING_3MM_REFERENCE.md): V24, chày 86°/R1, cối 80°/vai R2,5. Đây là mặc định có nguồn do Codex chọn; mác thép thực và dữ liệu kiểm chứng còn mở. Không cần hỏi lại ca mẫu như chưa có câu trả lời.

## Các quyết định tiếp theo

| Thứ tự | Phần anh bổ sung | Vì sao cần | Có thể để sau không? |
| --- | --- | --- | --- |
| 2 - USR-02 | Đã chọn cả Y/Y1-Y2 và X/R/Z1/Z2; không cần hỏi lại danh sách trục | Quyết định trường nào/nút nào được hiện | Chốt trước thiết kế UI chi tiết; không cần thông số tuning |
| 3 - USR-03 | Đã chọn Việt/Anh và mm; còn đơn vị lực, số lẻ và cách nhập | Chốt nhãn, độ rộng và kiểu nhập | Chốt trước dựng UI |
| 4 - USR-04 | Đã chọn tính thật, air bending và thép tấm 3 mm; default tooling đã lập. Còn mô hình và dữ liệu đối chiếu | Có kịch bản thao tác/kiểm tra có nghĩa | Có thể dùng mẫu được ghi nhãn trong thiết kế trước |
| 5 - USR-05/06 | Lưu nội bộ/USB/network; quyền operator/setup/service | Chốt dữ liệu và thao tác được phép | Chốt khi định nghĩa behavior, chưa cần mua panel |
| 6 - USR-08 | Panel/model/runtime; kích thước, độ phân giải, touch; nếu chưa chọn thì viewport tạm để duyệt hình | Chọn công nghệ và đánh giá khả năng chạy UI | Catalogue không bị chặn; triển khai đích cần xác định |
| Sau - USR-07 | Thống kê, series production và các tùy chọn nâng cao | Xếp thứ tự mở rộng | Để sau bản đầu |

Anh chỉ cần cung cấp điều anh biết. “Chưa biết/chưa chọn” là câu trả lời hợp lệ, không điền số đoán để hoàn thành bảng.

## Cách góp ý khi xem hình

Một ghi chú hữu ích gồm ID nhóm, thao tác/trường muốn đổi và lý do sử dụng. Ví dụ: “CT-NUM-001: bản máy nhỏ chỉ có Y và X, không cần hiện R/Z; muốn luôn thấy góc đặt và góc đo”. Đây chỉ là ví dụ góp ý, chưa phải cấu hình đã chốt.

Nếu có máy/phần mềm nguồn thực tế, những thứ đáng ghi thêm là: một video ngắn cho thao tác nhấn giữ/popup; trạng thái khi nhập sai; thay đổi chưa lưu; mất điện/mở lại; quyền từng người dùng. Ghi model/version, màn hình trước, thao tác, màn hình sau. Chỉ gửi hình/video khi có quyền sử dụng; không cần thực hiện motion để phục vụ việc kiểm kê UI.

## Việc Codex tiếp tục làm trong bước đặc tả

Đề xuất phạm vi chi tiết, trường dữ liệu, nhánh lỗi/hủy và tiêu chí nghiệm thu cho tập màn hình đã chọn; đối chiếu ảnh trước khi dựng. Những gì manual còn thiếu sẽ được thiết kế thành quy tắc đích và trình anh duyệt. Việc này chưa bao gồm chọn thay anh một panel hoặc bắt đầu tích hợp máy thật.
