# Hướng dẫn Codex tiếp nhận catalogue

**Điểm vào bắt buộc: [APPROVALS.md](../APPROVALS.md).** Mainpage PB01 structure/UI và function map đã duyệt, baseline [PB01-B01](../approved/PB01/B01/SPEC.md). Các file catalogue/draft không chọn version thay sổ này. Kiểm tra hash rồi mở ảnh/spec của package active; không đọc bản cũ và hỏi lại những gì đã chốt.

## Trạng thái và thứ tự đọc

1. Đọc APPROVALS.md trước để chọn baseline active; sau đó đọc PROJECT_STATUS ở thư mục docs và DRAFT-CNC-PRESS-BRAKE, giữ các quyết định máy servo điện, hướng tự code motion primitive và mốc UI mô phỏng + khảo sát motion riêng.
2. Đọc INDEX, USER_REVIEW, OPEN_QUESTIONS. Hướng dạng số trước và cả hai cấu hình dầm Y/Y1-Y2 đã được chọn; không hỏi lại hai quyết định này. Trục cữ đã chọn X/R/Z1/Z2; ngôn ngữ Việt/Anh, mm; bộ tính góc-độ sâu/bù thật, air bending trước. Đọc thêm [NUMERICAL_UI_SCOPE](../NUMERICAL_UI_SCOPE.md) và [CALCULATION_REQUIREMENTS](../CALCULATION_REQUIREMENTS.md). Không thay yêu cầu tính thật bằng kết quả mẫu. Người dùng đã xác nhận thép tấm 3 mm và giao chọn thông số tham chiếu còn lại; đọc [AIR_BENDING_3MM_REFERENCE](../AIR_BENDING_3MM_REFERENCE.md), không gán các default đó thành dữ liệu thực. Chi tiết tính năng và thiết kế đích chưa được duyệt toàn bộ.
3. Chọn nhóm trong SCREEN_CATALOG, đọc file screens tương ứng, rồi đọc luồng trong NAVIGATION.
4. **Mở xem thực tế PNG** của nhóm đó. Đọc ảnh toàn trang khi chú thích/hình vector có thể quan trọng. Dùng SOURCE_MAP và ASSET_MANIFEST để truy nguồn.
5. Theo phạm vi dạng số đã chọn, chốt cấu hình trục/dữ liệu còn thiếu rồi đề xuất thiết kế đích và tiêu chí nghiệm thu; chỉ implementation sau khi thiết kế được thống nhất. Catalogue không tự cấp quyền triển khai toàn bộ chức năng hay vận hành máy thật.

## Ví dụ cách lấy đúng hình

Với CT-NAV-001: đọc `screens/CT-NAV-001.md`; mở `assets/embedded/R01/xref-00043.png`, `xref-00045.png`; mở `assets/pages/R01/pdf-012.png` để thấy chú thích. Trang PDF vật lý 12 có nhãn in 13/97. Toạ độ ảnh trong manifest là PDF points, gốc trên trái, X sang phải, Y xuống dưới.

Trong phiên hiện tại đã có công cụ xem ảnh local. Phiên tiếp theo cần kiểm tra công cụ thực tế của phiên; chỉ đọc chuỗi đường dẫn hoặc text OCR không phải đã xem ảnh. Nếu chỉ đọc được chữ, ghi rõ hạn chế và mở ảnh qua công cụ hình ảnh/Computer Use khả dụng trước khi quyết định hình thức UI.

## Dùng Computer Use ở đâu

- Đọc manual: mở PDF viewer, chọn đúng số trang vật lý, zoom hình, chụp phần hiển thị và đọc cả label/chú thích. Không cần người dùng chụp thủ công từng trang.
- Khi có prototype: mở đúng màn hình/trạng thái với dữ liệu tương đương, chụp ảnh, xem cạnh PNG reference và kiểm tra luồng thao tác.
- Khi có project editor HMI phù hợp: có thể hỗ trợ những thao tác editor mà công cụ phiên cho phép. Chưa chọn panel nên chưa kết luận editor nào, độ tự động hóa nào hoặc có thể dùng PC SDK trên panel.
- Không click các hình nút trong PDF rồi coi đó là kiểm tra hành vi phần mềm. Không suy trạng thái chớp, animation, autosave hoặc chu trình máy từ screenshot tĩnh.

Computer Use là cách quan sát/thao tác môi trường khi cần, không thay manual còn thiếu, solver công nghệ hoặc bằng chứng motion. Phần catalogue này không đòi hỏi mở SDK sample, DLL, installer hay kết nối máy.

## Khi chuyển tham chiếu thành thiết kế

Ghi rõ từng quyết định bằng một trong các mức: quan sát hình; manual mô tả; suy luận; đề xuất thích nghi; người dùng đã duyệt. Đặc biệt:

- Tên khóa trong DATA_DICTIONARY là chỉ mục tài liệu, không schema/database/API đã chọn.
- Tham số trong screenshot là ví dụ nguồn, không thông số máy.
- Source có cả CybTouch và VisiTouch; đọc availability ở từng nhóm.
- Tách dữ liệu nominal, measured, correction, calculated, override và simulated.
- Không tự thêm thuật toán angle-BDC, force, bend allowance, collision hoặc auto sequence rồi ghi là chức năng đã xác minh.
- Chưa xác định HMI/runtime thì chưa chọn framework từ SDK PC controller.
- Tự nghiên cứu motion từ primitive và timing; không yêu cầu có sẵn một hàm máy chấn hoàn chỉnh, không coi lệnh encoder là nghiệm thu Y1-Y2.
- Tuyệt đối không dùng thư mục `E:/DEV_CONTEXT_PROJECTs/dmc_motion/606bas/docs`; project khác. Các source controller còn lại chỉ đọc tham khảo theo phạm vi đã chốt.

## Task tiếp theo

Đã soạn [đặc tả UI đích v0.1](../drafts/v0.1/INDEX.md), [bộ xem 12 nhóm / 18 phác](../drafts/v0.1/REVIEW-ALL-PAGES.html) và 60 kịch bản NOT_RUN. Đọc [REVIEW](../drafts/v0.1/REVIEW.md) và quyết định mới nhất trước khi tiếp tục; không kiểm kê hoặc thiết kế lại từ đầu. [NEXT_TASK_BRIEF](../NEXT_TASK_BRIEF.md) giữ các task model/datum/HMI và những gì cần chốt trước implementation. Các P02–P14 chỉ có hiệu lực ở phạm vi đã ghi trong APPROVALS/baseline; không coi các policy toàn dự án đã duyệt chỉ từ mainpage.

## Mẫu giao việc cho phiên sau

> Đọc APPROVALS.md để chọn baseline active, rồi PROJECT_STATUS và ui-reference/INDEX, USER_REVIEW, OPEN_QUESTIONS. Kiểm tra quyết định người dùng mới nhất. Với tập màn hình đã được chọn, đọc đặc tả từng nhóm và mở PNG nguồn thực tế. Đề xuất thiết kế UI mô phỏng: bố cục, dữ liệu, nhánh nhập/hủy/lỗi/lưu, trạng thái và tiêu chí nghiệm thu. Ghi rõ thay đổi so với nguồn; motion mô phỏng, bộ tính góc-độ sâu/bù phải là tính thật theo yêu cầu đã chốt. Chưa tạo product code, chưa chọn framework thay người dùng, chưa kết nối hardware. Nếu còn quyết định sản phẩm cần người dùng thì hỏi từng điểm có tác động, không yêu cầu mô tả lại manual.

## Chứng cứ cần lưu khi phát triển sau này

Mỗi màn hình đang dựng nên có: ID tham chiếu; PNG nguồn đã mở; trạng thái/dữ liệu thử; ảnh prototype tương ứng; khác biệt có chủ đích được duyệt; các khác biệt còn lại. Kiểm tra cả giao diện lẫn kết quả thao tác. Không tuyên bố bám sát 100% nếu chỉ đọc text hoặc chưa đối chiếu trạng thái liên quan.
