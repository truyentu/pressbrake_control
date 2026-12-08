# Yêu cầu và khảo sát ban đầu cho bộ tính góc/độ sâu/bù

Ngày 08/11/2026. Người dùng đã chọn **tính thật ngay trong bản đầu, air bending trước**. Bottoming để giai đoạn sau. Tài liệu này xác định yêu cầu nghiên cứu và dữ liệu, chưa cung cấp công thức được phê duyệt, thuật toán đã kiểm chứng hoặc mã điều khiển máy.

## 1. Các đầu ra cần xác định

| Đầu ra | Cần phân biệt |
| --- | --- |
| Độ sâu công nghệ | Độ chày đi vào vùng chấn theo mốc hình học đã định nghĩa |
| Target Y hoặc Y1/Y2 | Tọa độ máy suy từ hình học lắp dao/cối và datum, không tự đồng nhất với độ sâu |
| Hiệu chỉnh sau đo góc | Dùng góc mục tiêu, góc đo và điều kiện lần chấn tương ứng để xác định bù; chưa chọn mô hình |
| Kết quả từng bên | Cách dùng một phép đo hay đo nhiều vị trí cho Y1-Y2 chưa chốt |
| Tính hợp lệ | Chỉ ra thiếu dữ liệu, ngoài miền mô hình hoặc chưa có dữ liệu kiểm chứng |

Tính lực, bend allowance, khai triển và tự tính flange-X chưa được người dùng chọn thêm vào yêu cầu tính thật lần này. Phải xác định riêng nếu chúng trở thành dependency của mô hình hoặc flow đã chọn; không mở rộng scope ngầm.

## 2. Nguồn đã kiểm tra

Manual R01 PDF30, 60, 62-64 mô tả nhập góc, hệ tự tính BDC, nhập góc đo và hiệu chỉnh. Nó chưa cung cấp thuật toán đầy đủ để tái tạo bộ tính. Xem [CT-NUM-001](ui-reference/screens/CT-NUM-001.md) và [CT-CORR-001](ui-reference/screens/CT-CORR-001.md).

Nguồn chính thức bổ sung đã mở đọc ngày 08/11/2026:

- WILA mô tả trong air bending, độ chày đi sâu ảnh hưởng góc hình thành; bottom bending dựa vào phôi bị kẹp giữa hình dạng dao/cối. Đây là cơ sở cần chọn phương pháp trước khi chọn mô hình. [WILA - Tool angle](https://www.wilatooling.com/en-us/knowledge-innovation/knowledge-articles/tool-angle/)
- SSAB mô tả springback sau khi bỏ tải và ảnh hưởng của độ bền thép, tỷ lệ bề rộng cối/chiều dày. Không có cơ sở dùng một số bù góc cố định cho mọi vật liệu/setup. Các bảng của SSAB chỉ dành cho sản phẩm/phạm vi mà họ nêu. [SSAB - Springback](https://www.ssab.com/en/support/how-to-process/how-to-bend/how-to-press-brake/how-to-set-up-the-press-brake/springback)
- WILA công bố Tool Advisor dùng các giả định mặc định, dẫn nguồn VM113/DIN 6935 cho một số phép tính và dùng default springback. Đây là hướng tìm nguồn tiếp, không là công thức hoàn chỉnh hoặc dữ liệu máy đích. Chưa lấy được tài liệu VM113 ở bước này; trang yêu cầu email/đăng nhập để nhận tài liệu, chưa gửi thông tin hay đăng ký. [WILA - Bending information](https://www.wilatooling.com/en-us/tooladvisor/bending-information/)

**Giới hạn:** ba trang này giúp xác định bài toán và yêu cầu dữ liệu; chưa đủ chọn phương trình inverse angle-depth hoặc một mô hình bù áp dụng cho máy servo vít me. Người dùng đã giao chọn mặc định tham chiếu cho ca 3 mm; các giá trị được chọn sau đó phải ghi nguồn và trạng thái giả định, không tự coi là dữ liệu thực hoặc mô hình đã kiểm chứng.

## 3. Dữ liệu cần người dùng cung cấp dần

Đây là danh sách kỹ thuật sơ bộ, không yêu cầu điền toàn bộ ngay. Kiểu chấn air bending và thép tấm 3 mm đã được chọn. Người dùng giao chọn các thông số khác theo thông lệ công nghiệp; đã lập [bộ tham chiếu](AIR_BENDING_3MM_REFERENCE.md). Các dữ liệu thực và bằng chứng đối chiếu bên dưới vẫn cần bổ sung theo mô hình.

| Nhóm | Dữ liệu / câu hỏi | Khi cần |
| --- | --- | --- |
| Công nghệ | Đã chọn air bending; còn quy ước góc và cách đo khi còn tải hay sau nhả | Trước chọn mô hình |
| Tool | Một cặp dao/cối cụ thể: V, bán kính/vai cối, góc và bán kính mũi dao, chiều cao/lắp đặt hoặc bản vẽ | Trước mô hình hình học và mapping Y |
| Vật liệu | Một mác cụ thể, chiều dày; tính chất cơ học được biết và nguồn dữ liệu; quy trình/setup của mẫu | Trước xây mô hình vật liệu hoặc chọn dữ liệu thực nghiệm |
| Máy | Mốc Y, dấu chiều, mặt chuẩn, độ cao lắp tool, cách đo hành trình và ảnh hưởng tải theo mô hình được chọn | Trước biến độ sâu thành target máy và đánh giá thực tế |
| Phôi | Chiều dài và vị trí đặt phôi trên bàn; hình dạng cơ bản liên quan bộ dữ liệu đối chiếu | Trước đánh giá ảnh hưởng vị trí/tải và bù hai phía |
| Đối chiếu | Cặp dữ liệu target Y và góc đo sau chấn, tool/material tương ứng; nếu có kết quả controller khác thì ghi nguồn/version | Trước xác nhận sai số và mô hình hiệu chỉnh |
| Nghiệm thu | Sai số góc/chiều sâu mục tiêu, dải chiều dày/góc và các điều kiện được chấp nhận | Trước tuyên bố đạt yêu cầu |

Thiếu dữ liệu thì ghi chưa biết. Không yêu cầu người dùng vận hành máy hoặc tạo thử nghiệm phần cứng chỉ để hoàn thiện tài liệu ở bước này; có thể dùng các kết quả đo sẵn và nguồn chuẩn đã biết.

## 4. Hướng khảo sát để so sánh, chưa chọn

| Hướng | Lợi ích dự kiến | Phần phải kiểm chứng |
| --- | --- | --- |
| Mô hình hình học + mô hình/bảng springback | Giải thích được các đầu vào và có thể xây miền áp dụng | Chất lượng dự đoán vật liệu, tiếp xúc tool, biến dạng máy và dữ liệu hiệu chỉnh |
| Mô hình dựa trên bảng đo chuẩn có nội suy | Bám một máy/tool/material có dữ liệu thực | Cần đủ mẫu, quy tắc nội suy và giới hạn; không ngoại suy tùy ý |
| Mô hình phối hợp hình học và dữ liệu hiệu chuẩn | Có mô hình nền và dữ liệu sửa sai | Cần thiết kế phạm vi/cập nhật/version, tiêu chí kiểm chứng rõ |

Các hướng này là đề xuất nghiên cứu, chưa là kiến trúc được phê duyệt. Phép tính số có thể là thuật toán thật nhưng vẫn chưa dự đoán đủ chính xác máy thực nếu thiếu mô hình và dữ liệu phù hợp.

## 5. Những điểm không được suy từ UI

- Không lấy chỉ dẫn degrees/mm trong ảnh correction làm hệ số cố định.
- Không áp dụng ví dụ delta Delem vào ô measured angle của CybTouch.
- Không suy công thức cộng dồn mọi bù hoặc bù Y1/Y2 chỉ từ màu/label.
- Không suy rằng motor encoder/linear scale cung cấp trực tiếp góc thành phẩm; bài toán lấy phản hồi và đồng bộ motion có khảo sát riêng.
- Không tự biến góc/độ sâu tính toán thành lệnh motion; quyền thực thi vẫn thuộc thiết kế HMI/controller chưa chốt.

## 6. Cách kiểm chứng cần có trong kế hoạch sau này

Kiểm tra số học/đơn vị và giới hạn mô hình bằng các trường hợp có kết quả chuẩn; sau đó đối chiếu bộ dữ liệu độc lập với bộ dùng hiệu chuẩn. Báo riêng sai số góc, sai số độ sâu, điều kiện thử và dải áp dụng. Các ngưỡng cụ thể do yêu cầu sản phẩm và chất lượng dữ liệu quyết định, chưa đặt số tùy ý.

Nguồn UI và web hiện có chưa hoàn tất khảo sát thuật toán. Bước kế tiếp là dùng ca tham chiếu 3 mm để tìm phương trình/nguồn hoặc bộ dữ liệu phù hợp, có giả định và phạm vi được ghi rõ. Mô hình vẫn chưa được chọn hoặc xác nhận chỉ vì đã có default tooling.
