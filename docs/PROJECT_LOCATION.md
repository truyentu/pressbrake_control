# Vị trí chính của dự án

Cập nhật 08/11/2026. Thư mục chính duy nhất là `E:\DEV_CONTEXT_PROJECTs\pressbrake`; tài liệu ở `docs` bên trong project. Từ đây các thay đổi phải viết trực tiếp tại project này. C: là bản sao/lịch sử của phiên cũ, không phải nguồn để tự đồng bộ ngược trở lại E:.

- Điểm vào cho Codex: `AGENTS.md` tại gốc project, rồi [APPROVALS.md](APPROVALS.md), rồi [PROJECT_STATUS.md](PROJECT_STATUS.md).
- Mainpage đã duyệt: [PB01-B01](approved/PB01/B01/SPEC.md). Các mục OPEN và phạm vi phê duyệt giữ nguyên.
- Bộ xem: [tất cả trang](drafts/v0.1/REVIEW-ALL-PAGES.html), [so mainpage](drafts/v0.1/REVIEW-MAINPAGE.html), [chức năng mainpage](drafts/v0.1/REVIEW-MAINPAGE-ACTIONS.html). Mở các file HTML tại E:; đóng tab C: cũ nếu đang xem nhầm bản.
- Kiểm tra chỉ đọc từ gốc project: `python docs/tools/verify_approvals.py`.

## Kiểm tra trước khi hợp nhất

437/437 file tài liệu đã có trên E: và khớp SHA-256 với bản bàn giao C:. Đã kiểm tra 2.175 tham chiếu local: không thiếu đích, không trỏ ra ngoài project. Đã chạy trực tiếp bộ xem trên E: với 75 lượt kiểm tra ảnh/biến thể, gồm 18 view, 49 mục audit, 5 phác cũ, 2 trạng thái so ảnh và catalogue; không lỗi script/ảnh hoặc tải file từ bản project C:. Đây là kiểm tra tài liệu, không phải nghiệm thu UI sản phẩm; 60 ca sản phẩm vẫn NOT_RUN.

Đã lưu 187 file làm việc của phiên cũ trong [gói lịch sử](../archives/session-work-2026-11-08.zip), kiểm tra từng hash bên trong. Các công cụ lịch sử chưa chuyển đổi đường dẫn được ghi rõ ở [hướng dẫn lưu trữ](../archives/README.md); không coi chúng là công cụ đang vận hành. File công cụ kiểm tra approval hiện hành đã hoạt động độc lập tại E:.

Không xóa bản C:. Các ảnh và package đã duyệt giữ nguyên hash. File này xác nhận vị trí hồ sơ; không thay sổ phê duyệt.

## Vị trí cuộc chat

Cuộc chat hiện vẫn khởi chạy ở thư mục C: của ứng dụng. Việc lưu đầy đủ hồ sơ tại E: không tự đổi thư mục làm việc hay liên kết project của cuộc chat. Phiên tiếp theo phải mở project `E:\DEV_CONTEXT_PROJECTs\pressbrake` hoặc được chỉ rõ đọc AGENTS.md tại đó.

## Kiểm tra lại sau Preferences C19 — 08/11/2026

Đã đối chiếu lại vì liên kết trả trong chat dẫn tới thư mục phiên C:. Bản chính vẫn ở pressbrake: 30/30 file của lượt Preferences mới nhất khớp E:, không file thiếu hoặc khác. Toàn bộ 437 file trong bản mirror C: cũ đều có đích tại E:; 10 file khác nội dung được giữ như lịch sử, không ghi đè tài liệu mới tại E:. Bốn ảnh P1/P2 đã gửi khớp ảnh project. Ba launcher ở C: đều chỉ chuyển hướng về E:.

Đã thêm điểm mở ngay tại gốc project:
- [OPEN-REVIEW.html](../OPEN-REVIEW.html): chỉ mục các hồ sơ hiện hành.
- [OPEN-PREFERENCES.html](../OPEN-PREFERENCES.html): bộ Preferences, mở trang 2.
- [OPEN-PB11-P2.html](../OPEN-PB11-P2.html) và [OPEN-PB11-P1.html](../OPEN-PB11-P1.html): điểm mở theo trang.

Các HTML/PNG/đặc tả/manual hiện hành được đọc từ docs/ tại E:. Phần làm việc và bản trình của hai lượt Preferences đã được lưu trong archives/session-preferences-work-2026-11-08.zip, kiểm tra hash từng mục. Giữ bản C: làm lịch sử, không xóa hoặc đồng bộ ngược. Từ nay dùng điểm mở tại project để tránh nhầm nơi làm việc.

Xem [báo cáo đối chiếu](LOCATION_AUDIT.md) và LOCATION_AUDIT.json. Phê duyệt vẫn theo APPROVALS.md; kiểm tra vị trí không thay đổi trạng thái duyệt.

## Thống nhất thư mục draft
Theo yêu cầu mới của người dùng, toàn bộ 142 file của workspace UI đã được chuyển thực tế từ ui-spec/v0.1 sang drafts/v0.1 bên trong docs. Điểm vào là [docs/drafts/INDEX.html](drafts/INDEX.html).
UI, ảnh và hồ sơ đang chờ duyệt dùng chung thư mục drafts. Khi duyệt, đóng gói bản chốt trong approved và bỏ trang đó khỏi danh sách chờ duyệt. PB11-P1 đã duyệt C19, nằm tại approved/PB11-P1/B01.
Thư mục ui-spec cũ chỉ giữ redirect của các trang xem và tham chiếu lịch sử, không giữ một workspace UI thứ hai. Các package đã duyệt được bảo toàn nguyên byte.

## Cập nhật máy phát triển & Kiến trúc 5 Repo — 22/11/2026
Trên máy phát triển hiện tại chỉ tồn tại ổ `C:\`; thư mục gốc canonical là `C:\Users\Kamira Industries\Documents\pressbrake` (đóng vai trò `pressbrake-docs` giữ nguyên toàn bộ `docs/approved/` gồm 5.675 file bất biến). Bốn kho mã nguồn độc lập đặt bên trong cùng workspace nhưng tách `.git` và được `.gitignore` loại trừ khỏi `pressbrake-docs`: `repo-contracts/`, `repo-core/`, `repo-hmi/`, `repo-hardware/`. Chi tiết tại [module-layout.md](structure/module-layout.md).
