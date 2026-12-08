# Phạm vi bản UI dạng số đầu tiên

> Chọn thiết kế có hiệu lực qua [APPROVALS.md](APPROVALS.md). PB01 structure/UI và function map đã duyệt theo PB01-B01; các trang khác chưa duyệt. Nội dung brief/draft lịch sử không tự ghi đè bản chốt.

Ngày 08/11/2026. Bản tổng hợp yêu cầu; chưa phải thiết kế hoàn chỉnh hoặc kế hoạch implementation được duyệt. Các lựa chọn người dùng đã trả lời được ghi ở mục 1; các đề xuất ở mục 2-4 chưa tự trở thành quyết định sản phẩm.

## 1. Đã được người dùng chọn

| Hạng mục | Quyết định |
| --- | --- |
| Hướng phát triển đầu | UI mô phỏng và khảo sát motion riêng |
| Cách lập chương trình | Dạng số trước: tạo/lưu chương trình, nhập bend, bù góc và trạng thái mô phỏng |
| Cấu hình dầm | Hỗ trợ cả Y và Y1-Y2 |
| Cữ sau | X + R + Z1 + Z2: tiến/lùi, nâng/hạ và dịch ngang hai ngón cữ |
| Tổng số trục trong hai cấu hình | Y/X/R/Z1/Z2: 5 trục; Y1/Y2/X/R/Z1/Z2: 6 trục |
| Ngôn ngữ UI | Chuyển đổi Việt/Anh |
| Đơn vị chiều dài | mm |
| Mức tính công nghệ | **Tính góc thành độ sâu và tính bù góc thật ngay từ bản đầu** |
| Phương pháp chấn cho bộ tính đầu | **Air bending trước**; bottoming để giai đoạn sau |
| Ca vật liệu ban đầu | Thép tấm 3 mm do người dùng xác nhận; thông số còn lại dùng bộ tham chiếu có nguồn, xem AIR_BENDING_3MM_REFERENCE |
| Thiết bị HMI | Panel chuyên dụng, chưa chọn hãng/model/runtime |
| Phần 2D | Giai đoạn sau; giữ đầy đủ catalogue để tham khảo |

Số lượng trục trên là từ cấu hình UI đã chọn; chưa định nghĩa số kênh, mapping axis ID, chiều chuyển động, datum hoặc tham số của SMC606. Hỗ trợ Y1-Y2 chưa tự xác định quyền jog riêng từng phía hoặc chính sách bù hai đầu.

Yêu cầu tính thật bổ sung phạm vi phát triển bộ tính công nghệ; chu trình/trạng thái motion trong mốc đầu vẫn là mô phỏng. Chưa có thuật toán được chọn hoặc xác minh độ chính xác thực tế. Xem [CALCULATION_REQUIREMENTS.md](CALCULATION_REQUIREMENTS.md).

## 2. Luồng nghiệp vụ dự kiến để đặc tả tiếp

| Luồng | Kết quả cần hướng tới | Phần chưa chốt |
| --- | --- | --- |
| Tạo chương trình | Chọn cấu hình Y hoặc Y1-Y2, dao/cối/vật liệu, chiều dày; tạo nhiều bend | Khi nào đổi cấu hình, thuộc tính cấp part hay bend |
| Nhập một bend | Nhập góc đặt và target cữ X/R/Z1/Z2; xem kết quả tính Y | Quy ước góc, tọa độ/datum, mode X và giới hạn field |
| Tính góc thành độ sâu | Kết quả từ mô hình công nghệ có nguồn và phạm vi áp dụng | Kiểu chấn, thuật toán, dữ liệu tool/material và ánh xạ độ sâu sang Y |
| Lưu/mở | Giữ nguyên nominal, correction, cấu hình và dữ liệu công nghệ cần tái lập | File/schema, snapshot thư viện hay reference, version, dirty state |
| Mô phỏng chu trình | Xem bước hiện tại, vị trí và trạng thái trục thay đổi | State machine giả lập và các nút/operator event |
| Hiệu chỉnh | Nhập góc thực đo, tính bù và hiển thị ảnh hưởng | Đo một hay nhiều vị trí; bù chung/riêng, cộng dồn, reset, copy |
| Đổi Việt/Anh | Cùng dữ liệu và cùng thao tác dưới hai bộ nhãn | Ngôn ngữ mặc định, nhớ lựa chọn, đổi khi popup đang mở |

Đây là luồng đề xuất từ catalogue. Phạm vi tính thật được chốt nhưng không có nghĩa mọi công thức, quy tắc lưu/hủy hoặc chính sách hiệu chỉnh trong bảng đã được duyệt.

## 3. Quy tắc thiết kế cần làm rõ

- Trình bày riêng góc đặt, góc đo, độ bù và vị trí trục. Nhập measured angle theo flow CybTouch không đồng nghĩa nhập delta của Delem.
- Thể hiện trục Y trong cấu hình đơn; xem xét cách thể hiện target và actual Y1/Y2 trong cấu hình đôi. Cách phối hợp hai phía cần đặc tả riêng.
- Tính công nghệ phải có trạng thái thiếu dữ liệu/ngoài miền mô hình; không điền kết quả mẫu rồi trình bày như tính thật.
- Dữ liệu vị trí/trạng thái trong quá trình mô phỏng có nhãn phù hợp; kết quả tính công nghệ có nguồn dữ liệu/model/version riêng.
- Bộ nhãn Việt/Anh dùng chung nghĩa trường và số liệu mm. Chuẩn hiển thị số lẻ, dấu thập phân, đơn vị lực và vị trí phôi vẫn cần thống nhất.
- Chưa chọn framework hoặc công nghệ HMI từ cấu hình trục/ngôn ngữ. Khả năng của panel sẽ là một đầu vào thiết kế.

## 4. Tiêu chí để soạn thiết kế có thể duyệt

1. Các màn hình trong phạm vi có ảnh R01 đã mở, đối chiếu nguồn và danh sách thay đổi chủ động.
2. Có part mẫu cho từng cấu hình 5/6 trục, nhưng thông số mẫu không là thông số máy.
3. Mỗi thao tác nhập, hủy, lưu/mở, hiệu chỉnh có kết quả dữ liệu và nhánh lỗi rõ.
4. Bộ tính có mô hình/nguồn, đơn vị/datum, miền áp dụng, bộ dữ liệu đối chiếu và tiêu chí sai số được thống nhất.
5. Chưa khẳng định bộ tính dự đoán chính xác máy thực khi mới kiểm tra số học hoặc công thức hình học.

## 5. Quyết định cần tiếp theo

Đã chọn air bending trước và thép tấm 3 mm. Bộ mặc định theo yêu cầu người dùng đã được lập trong [AIR_BENDING_3MM_REFERENCE](AIR_BENDING_3MM_REFERENCE.md). Tiếp tục nghiên cứu mô hình và bổ sung hình học/datum/phương án đối chiếu khi cần; không hỏi lại bộ ca mẫu như chưa được trả lời. Không yêu cầu người dùng chuẩn bị tất cả dữ liệu cơ khí trong một lần.

Tham chiếu: [Catalogue](ui-reference/INDEX.md), [luồng nguồn](ui-reference/NAVIGATION.md), [câu hỏi còn mở](ui-reference/OPEN_QUESTIONS.md), [checkpoint](PROJECT_STATUS.md).

## Cập nhật hồ sơ ngày 08/11/2026

Đã soạn [đặc tả đích v0.1](drafts/v0.1/INDEX.md), [bộ xem 12 nhóm / 18 bản phác](drafts/v0.1/REVIEW-ALL-PAGES.html) và 60 kịch bản NOT_RUN. Khung tạm 1280 × 800 ngang/chạm và lưu tường minh với Lưu/Bỏ thay đổi/Hủy đã được chọn. Các P02–P14 tiếp tục là đề xuất. Bước hiện tại là người dùng duyệt trang/luồng; chưa coi thiết kế, bộ tính hoặc nền tảng HMI là hoàn tất để triển khai.
