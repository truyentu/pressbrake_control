# Điều hướng và đặc tả luồng thao tác v0.1

Các luồng dưới đây tổng hợp **hành vi manual mô tả**, chưa được chạy kiểm tra trên phần mềm hãng. Phần dành cho máy đích luôn ghi rõ đề xuất/chưa duyệt. Mỗi mục catalogue có nguồn từng trường và từng thao tác; [FUNCTION_MATRIX.csv](FUNCTION_MATRIX.csv) là bảng tra chi tiết.

## Cây nhóm chức năng

```mermaid
flowchart TD
    NAV[Menu / thanh chung] --> NUM[Bend Numerical]
    NUM --> ATTR[Attributes / keypad / Copy to all]
    NUM --> CORR[Corrections]
    NUM --> TOOL[Punch / Die / Material]
    NUM --> PART[Menu theo tên Part]
    PART --> NEW[New: Numerical hoặc Graphical 2D]
    PART --> STORE[Save / Save as / Load]
    STORE --> FILES[File management]
    PART --> SERIES[Group / Batch]
    NEW --> PROFILE[TouchProfile / L-Alpha / U-W]
    PROFILE --> SEQ[Bend sequencing / Simulation Criteria]
    SEQ --> BEND2D[Bend 2D]
    BEND2D --> NUM
    NUM --> RUN[Index / Position / Ready / lặp bước]
    NAV --> MANUAL[Manual movement]
    NAV --> PREF[User preferences]
    NAV --> SERVICE[Service / Information / Transfer / Statistics / Backup]
    STATUS[Vùng Status dùng chung] --> DIAG[Machine Status / Trace]
```

Đây là sơ đồ khái quát theo nhóm, không khẳng định mọi nhóm là mục của cùng một menu. Menu phụ thuộc context; Screen Map tại [PDF10](assets/pages/R01/pdf-010.png) và [PDF11](assets/pages/R01/pdf-011.png) là bằng chứng bố trí nguồn.

## F01 - Tạo, sửa và lưu chương trình dạng số

Nguồn: [CT-NUM-001](screens/CT-NUM-001.md), [CT-ATTR-001](screens/CT-ATTR-001.md), [CT-INPUT-001](screens/CT-INPUT-001.md), [CT-PARTS-001](screens/CT-PARTS-001.md); R01 PDF29-37, 60, 65-66.

| Bước | Tác vụ | Điều kiện / kết quả | Tác động dữ liệu |
| --- | --- | --- | --- |
| 1 | Tên part > New > Numerical | Tạo part dạng số, mở Numerical | Tạo bản làm việc; chính sách part chưa lưu cũ chưa rõ |
| 2 | Chọn punch, die, material, thickness | Có dữ liệu thư viện tương ứng | Gán tham chiếu/tool và công nghệ cho part/bend theo trường |
| 3 | Chọn mode góc/BDC và mode cữ | Mode quyết định nghĩa giá trị nhập | Không coi chuyển mode chỉ là đổi nhãn |
| 4 | Chạm góc, chiều dài/X và thuộc tính | Mở keypad hoặc danh sách tương ứng | Ghi dữ liệu theo trường sau thao tác xác nhận đã thiết kế |
| 5 | Thêm bend; chọn/sửa/xóa/skip bước | Numerical và graphic có quy tắc khác nhau | Đổi danh sách bend; skip khác xóa |
| 6 | Save hoặc Save as > tên > xác nhận | Save dùng tên hiện tại; Save as dùng tên mới | Lưu bản part |

Nhánh cần đặc tả trước coding: hủy nhập, giá trị ngoài khoảng, trùng tên, thay đổi chưa lưu, part không hợp lệ. Manual không đủ để tự chốt autosave/undo. Dữ liệu mô phỏng phải có nhãn; công thức góc thành BDC hoặc flange thành X chưa nằm trong hồ sơ này.

## F02 - Thử bước, nhập góc đo và bù

Nguồn: [CT-CORR-001](screens/CT-CORR-001.md), [CT-RUN-001](screens/CT-RUN-001.md); R01 PDF32, 62-64.

| Bước | Tác vụ | Kết quả / dữ liệu |
| --- | --- | --- |
| 1 | Chọn bend; mở Corrections | Giữ góc/target nominal và dữ liệu bù riêng |
| 2 | Chọn mode chung / Y1-Y2 / có crowning | Chỉ hiện mode được cấu hình nguồn cho phép |
| 3 | Nhập **góc thực đo** | Nguồn tính bù Y; không phải ô nhập delta góc |
| 4 | Fine tune Y/cữ/pinch/crowning theo trường | Đổi correction tương ứng; có thể có giới hạn đồng bộ nguồn |
| 5 | Lặp cùng bend trong Semi-Automatic | Cho thử/chỉnh, chuyển bend do operator chọn |
| 6 | Reset angle correction hoặc Copy to all có bộ lọc | Phạm vi tác động theo context; không tự reset mọi bù |

**Cập nhật phạm vi đã chốt:** chu trình motion mô phỏng, nhưng tính góc-độ sâu và bù góc phải là tính thật, air bending trước. Chưa có thuật toán được chọn/xác minh. Giữ riêng kết quả tính, góc đo nhập vào và trạng thái giả lập; xem [yêu cầu bộ tính](../CALCULATION_REQUIREMENTS.md).

## F03 - Chọn hoặc biên tập thư viện dao/cối/vật liệu

Nguồn: [CT-PUNCH-001](screens/CT-PUNCH-001.md), [CT-DIE-001](screens/CT-DIE-001.md), [CT-MAT-001](screens/CT-MAT-001.md); R01 PDF15-16, 38-45.

| Bước | Tác vụ | Kết quả / nhánh |
| --- | --- | --- |
| 1 | Chạm tool hoặc Materials trong Preferences | Mở thư viện tương ứng; quyền nguồn khác nhau |
| 2 | Chọn mục có sẵn | Áp dụng tool/material cho context hiện tại |
| 3 | Mở biên tập / tạo mới | Nhập hình học và dữ liệu được hỗ trợ; DXF là nhánh riêng |
| 4 | Save / Save as / thay thế theo tool flow nguồn | Lưu thư viện; không suy tự cập nhật tất cả part đang tham chiếu |
| 5 | Trở lại Numerical / Attributes | Xác minh lựa chọn hiển thị và context bend |

Chưa đủ quy tắc về dữ liệu có tham chiếu bị xóa/đổi tên, file DXF lỗi, hình học không hợp lệ và load curve. Bản đầu có thể chỉ chọn tool mẫu và sửa thuộc tính cơ bản nếu người dùng duyệt phạm vi này.

## F04 - Part 2D đến thứ tự chấn và Bend 2D

Nguồn: [CT-PROFILE-001](screens/CT-PROFILE-001.md), [CT-SEQUENCE-001](screens/CT-SEQUENCE-001.md), [CT-BEND2D-001](screens/CT-BEND2D-001.md); R01 PDF46-56, 58-59.

| Bước | Tác vụ | Kết quả / nhánh |
| --- | --- | --- |
| 1 | New > Graphical 2D | Chọn vật liệu/dao/cối/chiều dày rồi dựng profile |
| 2 | TouchProfile hoặc L-Alpha / U-W | Định nghĩa hình học; U/W là tham chiếu hình học, không trục máy |
| 3 | Thêm section khi cần | Nhiều profile trong cùng part |
| 4 | Gán thứ tự thủ công hoặc chọn lời giải tự động | Có thể không tìm được lời giải; manual gợi ý numerical |
| 5 | Xem Bend 2D và đổi hướng/phương án gauging | Đổi dữ liệu handling, khác quay camera |
| 6 | Đi tới Numerical / Attributes / Corrections | Giữ part và bend context |

Thiếu thuật toán geometry, bend allowance, collision và tìm sequence. **2D để giai đoạn sau theo lựa chọn dạng số trước của người dùng.** Không dựng lời giải giả rồi ghi như đã có solver thật.

## F05 - Load, Save as, Delete và tổ chức file

Nguồn: [CT-PARTS-001](screens/CT-PARTS-001.md), [CT-FILES-001](screens/CT-FILES-001.md); R01 PDF65-69.

| Nhánh | Thao tác nguồn | Kết quả |
| --- | --- | --- |
| Load | Tên part > Load > lọc/chọn > xác nhận | Nạp work memory; không tự chạy |
| Save as | Tên part > Save as > tên > xác nhận | Tạo bản lưu tên mới |
| Delete part | Chọn trong Load > Delete > popup confirm | Xóa bản lưu; khác bỏ bend/group member |
| Export file | Chọn NC source và đích ngoài > Transfer | Sao chép part/tool ra USB/network/favorite |
| Import file | Chọn nguồn ngoài và NC destination > Transfer | Nạp file; cần policy trùng tên/version |
| Move | Tạo/chọn thư mục dưới parts/tools > chọn file > chuyển | Đổi vị trí file; cần giữ tính toàn vẹn tham chiếu |

Nhánh lỗi chưa đủ: ổ đầy, quyền ghi, USB mất kết nối, file hỏng, nạp part chứa tool thiếu. Các nhánh này cần được đặc tả cho sản phẩm, không thể kết luận từ screenshot.

## F06 - Manual movement và chẩn đoán

Nguồn: [CT-MANUAL-001](screens/CT-MANUAL-001.md), [CT-STATUS-001](screens/CT-STATUS-001.md); R01 PDF12-13, 17, 22.

1. Menu > Manual movement > chọn trục/nhóm. Hiển thị trục đang chọn và khả năng thao tác.
2. Các nút +/- trong nguồn gắn với motion; source chưa đủ để chốt click/hold/increment. Prototype chỉ thay trạng thái giả lập theo đặc tả được duyệt.
3. Chạm Status zone > Machine Status: I/O, vị trí, cycle message. Không copy địa chỉ I/O nguồn sang máy đích.
4. Nếu Beam trace được bật trong Preferences: bật ghi/quan sát trace theo nguồn. Tần số recorder chưa đủ bằng chứng.
5. Mũi tên trái thoát Status; không tự suy thoát trang là Stop hoặc clear lỗi.

Unlock Y1-Y2 để jog riêng là khả năng của nguồn. Việc hỗ trợ trên máy vít me cần thiết kế điều khiển riêng, chưa được duyệt bởi catalogue.

## F07 - Package transfer và backup tham số

Nguồn: [CT-TRANSFER-001](screens/CT-TRANSFER-001.md), [CT-BACKUP-001](screens/CT-BACKUP-001.md); R01 PDF24-26, 28.

| Luồng | Các bước | Phạm vi |
| --- | --- | --- |
| Package export | Direction export > folder > loại dữ liệu > start > comment/confirm | Gói dữ liệu theo lựa chọn |
| Package import | Direction import > folder/package > xem nội dung > chọn loại > start | Có thể thay dữ liệu NC; quyền theo loại |
| Machine backup | Create backup > chọn bản > restore hoặc delete | **Chỉ tham số máy**, không chứa parts/tools theo nguồn |

Không gộp trình duyệt file, package và machine backup thành cùng một thao tác “lưu tất cả”. Cần thiết kế kiểm tra tương thích và khôi phục riêng trước khi triển khai thật.

## F08 - Group, Batch và tiếp tục công việc dở

Nguồn: [CT-GROUP-001](screens/CT-GROUP-001.md), [CT-BATCH-001](screens/CT-BATCH-001.md); R01 PDF70-72.

1. Tạo/lưu các part trước.
2. Group > New > thêm part > sắp thứ tự > Save group as. Group chỉ định nghĩa nội dung.
3. Batch > New > thêm part/group > quantity/mode > Save batch as; nguồn có nút bắt đầu series.
4. Khi sản xuất theo batch, tên hiển thị gồm batch và part hiện tại; popup nêu part/quantity.
5. Interrupt để làm job khác. Batch > Select Batch > chọn mục đánh dấu vàng > xác nhận để tiếp tục.
6. Review Batch > Quit để rời mode; không tự suy xóa batch hoặc kết thúc số lượng chưa làm.

Chưa đủ semantics quantity lồng và resume sau mất nguồn. Không coi load batch là quyền tự động chạy motion.

## F09 - Các nhánh tùy chọn

| Nhánh | Nguồn | Luồng và giới hạn |
| --- | --- | --- |
| Stations | [CT-STATION-001](screens/CT-STATION-001.md), PDF73-74 | Định nghĩa trạm/tool/vị trí; Advanced; tool trực tiếp bị khóa khi stations active. Không có trên CybTouch theo manual |
| Bending aids | [CT-AIDS-001](screens/CT-AIDS-001.md), PDF75-80 | Bật A/H > tracking/return/corrections; cần cơ cấu và thuật toán riêng |
| Handwheel | [CT-HANDWHEEL-001](screens/CT-HANDWHEEL-001.md), PDF81-85 | Chọn mode/trục > trạng thái cho phép > quay > Teach; chu trình nguồn, chưa là procedure máy đích |
| Slanted bend | [CT-SLANT-001](screens/CT-SLANT-001.md), PDF86-87 | Hai cữ X độc lập > template > nhập đủ A/B/C; deactivate để dừng cấu hình thiếu |
| 3D / ảnh CAM | [CT-VIEW3D-001](screens/CT-VIEW3D-001.md), PDF88-89 | Part có dữ liệu > viewer; zoom/rotate hoặc xem ảnh; không sửa shape/sequence |

## F10 - Message, từ chối lệnh và hồi phục

Nguồn: [CT-ALARM-001](screens/CT-ALARM-001.md); R01 PDF19, 36, 90-95.

1. Nhận sự kiện với nguồn/namespace, code và context. Không tra bằng số code đơn lẻ khi controller/beam có thể trùng số.
2. Hiển thị nội dung, severity và context phù hợp. Severity trong bảng nguồn chưa là policy SMC606/application.
3. Người dùng đọc trợ giúp nếu có; không suy dismiss popup đã xử lý nguyên nhân.
4. Acknowledge, clear, latch, retry và quyền chạy lại là khoảng trống phải thiết kế. Manual không cung cấp đầy đủ alarm center.

**Đề xuất cho prototype, chưa duyệt:** tạo một số sự kiện giả lập để kiểm tra cách hiển thị và thao tác đóng thông báo; giữ riêng trạng thái lỗi và thao tác đóng hộp thoại. Không dùng logic recovery của máy nguồn cho cơ cấu đích.

## Điều kiện nghiệm thu tài liệu và bước kế tiếp

- Mỗi thao tác được tra về nhóm, trang PDF và ảnh liên quan.
- Những kết quả phụ thuộc thuật toán/motion có nhãn rõ; không chốt bằng hình tĩnh.
- Sau khi chọn phạm vi, cần đặc tả tiếp các nhánh hủy, nhập sai, dữ liệu chưa lưu, lỗi lưu và tính năng không có trên cấu hình máy; đó là **thiết kế đích** để người dùng duyệt trước coding.
- Chưa có state machine motion được phê duyệt. Các nhãn Index/Ready/Stop trong catalogue chưa phải định nghĩa liên động thực.

## Bản rà chi tiết cây Menu hệ thống

Ngày 08/11/2026 đã đọc lại Screen Map và các đường dẫn theo trang: [cây và audit draft](../drafts/v0.1/NAVIGATION_STRUCTURE.md), [bản so sánh ba tầng](../drafts/v0.1/REVIEW-NAVIGATION.html). Sơ đồ nhóm tổng quát ở đầu file này không thay cây menu ngữ cảnh chi tiết và không chọn bản đích được duyệt.

Cập nhật C14: cấu trúc Menu đích đã được người dùng duyệt trong [NAV-MENU-B01](../approved/NAV-MENU/B01/SPEC.md). Catalogue nguồn này không chọn baseline thay APPROVALS.md; layout/nghiệp vụ trang con và các mục OPEN vẫn riêng.
