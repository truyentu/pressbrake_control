# Ca tham chiếu air bending thép tấm 3 mm

Ngày 08/11/2026. Người dùng xác nhận **thép tấm, dày 3 mm** và giao chọn các thông số còn lại theo thông lệ công nghiệp. Bộ dưới đây là dữ liệu tham chiếu để nghiên cứu/đặc tả, có thể thay đổi; không phải một bộ thông số bắt buộc của mọi máy hoặc chứng nhận mác thép thực.

## Dữ liệu được chọn

| Thông số | Giá trị | Nguồn / mức xác nhận |
| --- | --- | --- |
| Phương pháp | Air bending | Người dùng đã chọn |
| Vật liệu / chiều dày | Thép tấm / 3,00 mm | Người dùng xác nhận; chưa biết mác và lô |
| Nhóm vật liệu tham chiếu | Mild steel / thép carbon thấp | Giả định ban đầu do Codex chọn theo yêu cầu dùng mặc định; chưa xác nhận vật liệu thực |
| Tham số sigma tham chiếu | 420 N/mm² | Giá trị Steel mặc định của WILA Tool Advisor; không là cơ tính được chứng nhận của phôi |
| Miệng V | 24,00 mm | Codex chọn V = 8 × 3 mm trong khoảng kinh nghiệm 6-8 lần chiều dày; có model cối tương ứng |
| Hình học chày tham chiếu | WILA BIU-013: góc 86°, mũi R1 mm, chiều cao làm việc 120 mm | Trang thông số chính thức |
| Hình học cối tham chiếu | WILA OZU-013: V24 mm, góc 80°, bán kính vai 2,5 mm, chiều cao làm việc 55 mm | Trang thông số chính thức |
| Ca góc khởi đầu | Góc trong 90° sau nhả tải | Ca nghiên cứu do Codex chọn; chưa phải toàn bộ miền nghiệm thu |
| Springback / bù ban đầu | Chưa gán một số cố định | Cần mô hình và/hoặc dữ liệu hiệu chuẩn |
| Giới hạn chảy, E, đường cong hóa bền | Chưa xác định | Chọn theo mô hình và nguồn vật liệu; không suy từ sigma tham chiếu |
| Target Y/Y1/Y2 tuyệt đối | Chưa xác định | Còn datum/lắp đặt và quy ước máy |

Tên model dụng cụ ở đây chỉ khóa hình học có nguồn để nghiên cứu. Đây chưa là lựa chọn mua dụng cụ, xác nhận bộ gá phù hợp hoặc nghiệm thu lực chấn của máy đích.

## Nguồn chính thức đã mở

WILA nêu khoảng kinh nghiệm V bằng 6-8 lần chiều dày khi air bending thép và phân biệt bán kính phôi hình thành với bán kính mũi chày. Vì vậy chọn V24 cho ca 3 mm là một mặc định có căn cứ; không gán bán kính trong của phôi bằng R1 của chày. Trang này có một nhãn đơn vị độ bền đáng nghi; hồ sơ chỉ dùng hướng dẫn V/t, không dùng con số/đơn vị độ bền tại đó. [WILA - V-opening](https://www.wilatooling.com/en-us/knowledge-innovation/knowledge-articles/v-opening/)

- Hình học chày: [WILA BIU-013](https://www.wilatooling.com/products/press-brake-tooling/new-standard-tooling/new-standard-premium/biu-013/).
- Hình học cối: [WILA OZU-013](https://www.wilatooling.com/products/press-brake-tooling/new-standard-tooling/new-standard-premium/ozu-013/).
- Tham số vật liệu mặc định: [WILA - Bending information](https://www.wilatooling.com/en-us/tooladvisor/bending-information/). Giá trị sigma tham chiếu chưa đủ để xác định mô hình springback của một mác/lô thép.

Trang sản phẩm cung cấp các kích thước chính. Chưa lấy được toàn bộ contour/DXF và các bán kính/phần chuyển tiếp còn lại; không khẳng định model đầy đủ chỉ từ bảng này.

## Cách dùng trong bộ tính và UI

1. Cho phép chọn ca tham chiếu và nhìn thấy nguồn/trạng thái dữ liệu. Các giá trị do người dùng xác nhận khác các giá trị mặc định kỹ thuật.
2. Nghiên cứu mô hình angle-depth với quy ước góc, mốc độ sâu, tiếp xúc dao/phôi/cối và bán kính phôi rõ ràng.
3. Xác định phương án springback/bù và dữ liệu kiểm chứng. Không ghi kết quả minh họa là kết quả đã nghiệm thu.
4. Chuyển độ sâu hình học sang tọa độ Y bằng thông tin máy/lắp dụng cụ khi có đủ dữ liệu.
5. Giữ dữ liệu hiệu chỉnh gắn với part/bend, tool/material và điều kiện đo để tái lập.

[JSON dữ liệu tham chiếu](references/data/AIR_BENDING_3MM_REFERENCE.json) phục vụ đọc lại có cấu trúc; chưa là schema sản phẩm. [Yêu cầu bộ tính](CALCULATION_REQUIREMENTS.md) vẫn giữ những điều kiện và khoảng trống cần giải quyết.
