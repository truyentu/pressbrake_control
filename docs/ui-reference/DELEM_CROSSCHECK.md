# Đối chiếu Delem có mục tiêu

R02: DA-66T User Manual V3.3, footer V0716; [PDF gốc](../references/manuals/delem-da66t-v33.pdf). Chỉ đọc sáu trang được liệt kê, không kiểm kê toàn bộ 268 trang. Delem là nguồn đối chiếu nghiệp vụ; R01 vẫn là tham chiếu UI chính.

| Trang R02 | Nội dung đã đọc | Liên hệ R01 và hệ quả |
| --- | --- | --- |
| [PDF32 / in 2.4](assets/pages/R02/pdf-032.png) | New Program dạng số bắt đầu từ thông tin chung rồi các bend | Cùng nhu cầu lập part số; không phải lý do thay layout CybTouch bằng Delem |
| [PDF130 / in 7.2](assets/pages/R02/pdf-130.png) | Angle 1/2 correction là delta; ví dụ đặt 90°, đo 92° thì nhập -2° | Khác ô **measured angle** của R01 PDF63. Tên và đơn vị không đủ để xác định ngữ nghĩa trường |
| [PDF131 / in 7.3](assets/pages/R02/pdf-131.png) | Auxiliary/general corrections; Step mode dừng sau từng bend, cần Start lại | CybTouch Semi-Automatic lặp cùng bước để chỉnh. Không đồng nhất hai mode |
| [PDF139 / in 7.11](assets/pages/R02/pdf-139.png) | Bảng corrections, correction database và Bend Allowance | Tách correction từng bend, dữ liệu dùng lại và bảng công nghệ; chưa chốt database vào sản phẩm |
| [PDF140 / in 7.12](assets/pages/R02/pdf-140.png) | Cửa sổ Calculate corrections cho phép nhập góc đo, xem kết quả rồi Accept | Delem **cũng có** measured-angle flow riêng. Không kết luận hãng chỉ cho nhập delta |
| [PDF174 / in 9.14](assets/pages/R02/pdf-174.png) | Copy/delta/independent khi sửa hai bên, initial/general corrections và Y1Y2 independent | Những quy tắc gắn với setting; không tự sao một rule copy hai bên sang mọi mode R01/máy đích |

## Những phân biệt cần giữ khi giao coding

1. Góc đặt, góc thực đo và delta góc là ba loại dữ liệu khác nhau. Nếu prototype chọn flow CybTouch, ô nhập góc đo phải được ghi nhãn rõ; không dùng ví dụ delta Delem để tính trên chính ô đó.
2. Có cả mức correction theo bend, theo program và dữ liệu công nghệ/library tùy hãng. Không tự gộp tất cả thành một giá trị bù toàn cục.
3. Quy tắc copy/delta/independent của Delem xác nhận cần một policy rõ khi chỉnh hai bên; không xác nhận policy nào phù hợp vít me Y1-Y2 của máy đích.
4. Source UI không cung cấp mô hình lực, độ võng, độ đàn hồi hay timing motion để chuyển trực tiếp sang servo điện.

## Bằng chứng hình

[Contact sheet sáu trang](assets/contact-sheets/R02-crosscheck.jpg). PDF140 được mở xem toàn trang; năm trang còn lại xem ở contact sheet và đọc phần text tương ứng. Chưa chạy phần mềm Delem, chưa kiểm tra tương tác hoặc thuật toán.
