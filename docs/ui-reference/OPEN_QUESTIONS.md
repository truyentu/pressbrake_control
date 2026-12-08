# Quyết định và khoảng trống còn mở

Đã chốt dạng số trước, cả Y/Y1-Y2, cữ X/R/Z1/Z2, Việt/Anh, mm và tính góc-độ sâu/bù thật với air bending trước; các quyết định chi tiết và khoảng trống còn lại tiếp tục mở, trừ nội dung ghi rõ ở PROJECT_STATUS. Mã USR là quyết định sản phẩm; SRC là thiếu/mâu thuẫn nguồn; TECH là khảo sát thiết kế riêng. Không yêu cầu người dùng giải thích lại nội dung đã đọc được từ PDF.

## Quyết định sản phẩm

| Mã | Quyết định | Đề xuất / thời điểm |
| --- | --- | --- |
| USR-01 | Hướng bản đầu và tập chức năng chi tiết | Đã chọn dạng số trước: tạo/lưu chương trình, nhập bend, bù góc, trạng thái mô phỏng. 2D để sau; chưa duyệt toàn bộ tính năng 14 nhóm |
| USR-02 | Profile Y/Y1-Y2 và cơ cấu/trục cữ | Đã chọn cả Y và Y1-Y2 với X/R/Z1/Z2. Còn mapping, datum, giới hạn và chính sách thao tác |
| USR-03 | Ngôn ngữ, đơn vị, số lẻ và cách nhập | Đã chọn chuyển Việt/Anh và mm; còn đơn vị lực, số lẻ, locale và cách nhập |
| USR-04 | Dữ liệu mẫu và mức tính toán thật | Đã chọn tính góc-độ sâu/bù thật, air bending trước. Đã có ca thép 3 mm và default tool/material có nguồn. Còn mác thực, phương trình/miền áp dụng, dữ liệu kiểm chứng và tiêu chí sai số |
| USR-05 | Persistence, import/export, backup và resume | Chốt theo use case và panel; chưa mặc định USB/network |
| USR-06 | Vai trò, quyền sửa thư viện/tham số và restore | Không sao chép password/level của hãng thành policy đích |
| USR-07 | Thống kê và series production cần dùng | Có thể chốt sau core flow |
| USR-08 | Model HMI, runtime, viewport/touch và tiêu chí bám sát UI | Panel chuyên dụng đã chọn; model chưa chọn. Chưa chốt framework |

## Thiếu hoặc mâu thuẫn trong nguồn

| Mã | Khoảng trống / cách xử lý |
| --- | --- |
| SRC-01 | Hold semi-auto: [PDF12](assets/pages/R01/pdf-012.png) ghi hơn 2 s; [PDF32](assets/pages/R01/pdf-032.png) ghi hơn 1 s. Giữ mâu thuẫn; thiết kế duration đích riêng |
| SRC-02 | Keypad: giới hạn field, số lẻ, locale, nhập sai, mất focus, commit/cancel chưa đủ |
| SRC-03 | Trace: sampling, dung lượng, format, xóa/xuất và recorder chưa đủ |
| SRC-04 | Preferences chủ yếu montage; Parameter/Service chưa có đặc tả đầy đủ |
| SRC-05 | Vật liệu bị xóa/đổi khi còn part tham chiếu |
| SRC-06 | Parameter/Service/roles/password thiếu manual chuyên sâu |
| SRC-07 | Package schema, xung đột version/tên, cancel và rollback |
| SRC-08 | Angle-BDC, flange-X, giới hạn số bước, undo, dữ liệu chưa lưu. PDF29 ghi “3 actions” nhưng liệt kê/bày bốn: Insert/Delete/Go to/Skip |
| SRC-09 | [PDF35](assets/pages/R01/pdf-035.png): dwell mô tả tại BDC nhưng câu auto-return sau đó nhắc TDC; chưa đủ để tự sửa nghĩa nguồn |
| SRC-10 | [PDF13](assets/pages/R01/pdf-013.png): legend xanh cho active/in tolerance; hai dòng moving và inactive/outside đều hiện đỏ trong artwork tĩnh. Chưa phân biệt thêm bằng nhấp nháy |
| SRC-11 | Tool: dirty state/trùng tên/tham chiếu; DXF validation/load curve và lỗi import chưa đủ |
| SRC-12 | 2D: tolerances, shape/sections, solver/collision/sequence chưa được cung cấp |
| SRC-13 | Correction: cộng dồn, reset/copy và phạm vi mọi mode chưa đủ; không đổi measured-angle thành delta |
| SRC-14 | Part: autosave, mất nguồn, trùng tên, dirty state và lỗi lưu |
| SRC-15 | File: progress/cancel, quyền ghi, trùng tên, lỗi thiết bị và giao dịch |
| SRC-16 | Group: reference khi part bị đổi tên/xóa |
| SRC-17 | Batch: quantity lồng, crash recovery và counter sau resume |
| SRC-18 | Stations: kiểm tra khoảng cách/va chạm và copy policy |
| SRC-19 | A/H: kinematic và thuật toán theo phôi |
| SRC-20 | Slanted: phương trình/tọa độ và validation từng template A-B-C |
| SRC-21 | 3D/CAM: format, version/plugin/license/import specification |
| SRC-22 | Alarm: màn hình riêng, history, acknowledge/clear/latch/retry và quyền chạy lại |

## Việc kỹ thuật tách riêng

| Mã | Nội dung |
| --- | --- |
| TECH-01 | Mapping status/I/O/error SMC606 và drive; không dùng địa chỉ nguồn |
| TECH-02 | Jog, quyền lệnh, tốc độ/giới hạn, Y1-Y2 và phối hợp dừng |
| TECH-03 | State machine Index/Position/Ready/cycle; mất liên lạc; chủ sở hữu motion |
| TECH-04 | MPG và Teach: phần cứng, timing, quyền lệnh, dữ liệu được teach |
| TECH-05 | Namespace/mapping lỗi controller/drive/application và recovery |

Khảo sát motion đánh giá primitive, mode áp dụng, timing/jitter, phản hồi và thuật toán tự viết. Không yêu cầu controller phải có sẵn hàm press-brake/gantry hoàn chỉnh; cũng không coi có lệnh đọc encoder là đã chứng minh vòng Y1-Y2 khi chịu tải.

## Nhận định chưa được chuyển thành yêu cầu

- Dạng số trước đã được chọn. Chi tiết tính năng của 14 nhóm và các hành vi đích trong NAVIGATION vẫn là đề xuất cần đặc tả/duyệt.
- Phân loại dưới 6 tấn một vít me, 6-12 tấn hai vít me là mục tiêu người dùng, không phải kết quả tính bền/công suất.
- Ảnh nguồn chưa chứng minh font, icon gốc, độ phân giải panel, trạng thái động hoặc autosave.
- Bend List cơ bản không bị loại toàn bộ khỏi CybTouch. Các exclusions cụ thể: tùy biến cột/nút (PDF20-21), extra numerical bend trong graphic part (PDF57), station management (PDF73), AutoPOL 3D option (PDF89).
