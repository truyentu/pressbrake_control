# Kế hoạch task bổ sung sau rà soát manual

> Dành cho phiên thực hiện: dùng superpowers:executing-plans để làm tuần tự theo task. Các task viết sản phẩm phải có implementation plan cụ thể từ PB-GAP-24 trước khi sửa source app. Không tự chia agent hoặc mở rộng scope đã để sau.

**Ngày lập/cập nhật:** 2026-11-11 · Asia/Saigon. Đầu vào là audit ngày 09/11/2026.

**Mục tiêu:** bổ sung các khoảng thiếu đã xác định, ưu tiên hoàn thiện Numerical/air bending, rồi mở rộng các nhánh manual theo cấu hình được chọn.

**Cách tổ chức:** 42 task có thứ tự, dependency, đầu ra và điều kiện hoàn tất. Thiết kế bổ sung đi trong draft, sau đó nghiên cứu/kiểm chứng bộ tính, chọn HMI và triển khai ứng dụng. Các extension giữ backlog riêng.

**Công cụ hiện có:** Markdown/JSON, HTML/CSS/JavaScript offline, Python cho hồ sơ và Playwright cho kiểm bản mẫu. Hãng/model/runtime HMI và framework sản phẩm chưa chọn, task 24 phải quyết định trước khi lập đường dẫn source/build/test sản phẩm.

**Trạng thái:** 17 task thiết kế đã duyệt/DONE. PB-GAP-18 là draft kế tiếp theo kế hoạch, chưa bắt đầu; active baseline theo APPROVALS.md. GAP10 đã chốt C38/PB12-B02. Task 29–40 đang để sau, task 42 thuộc giai đoạn hardware riêng.

[Báo cáo audit và so ảnh](drafts/v0.1/APPROVED_MANUAL_AUDIT.html) · [Dữ liệu task](MANUAL_GAP_TASKS.json) · [Sổ baseline active](APPROVALS.md) · [Checkpoint](PROJECT_STATUS.md)

## Phạm vi và cách thực hiện

- Kế thừa mọi quyết định C12–C34 còn hiệu lực. Chỉ trình duyệt các delta mới, không hỏi lại rule đã chốt chỉ vì chưa có engine hoặc storage.
- Giữ Numerical, Y hoặc Y1/Y2, X/R/Z1/Z2, VI/EN, mm và air bending là cấu hình đầu. Viewport 1280 × 800 là khung review tạm, không phải model panel đã mua.
- Góc–độ sâu và bù thật là yêu cầu bản đầu. Lực/crowning, bend allowance và flange-X có phạm vi riêng, chỉ thành dependency cứng khi có căn cứ và quyết định tương ứng.
- Số thứ tự là hàng đợi mặc định. Dependency là điều kiện bắt buộc, không ép task nghiên cứu 19–23 chờ toàn bộ các trang Service nếu đầu vào cần thiết đã đủ. Ghi lại thay đổi thứ tự trong checkpoint khi gặp nguồn/dữ liệu còn thiếu.
- Hoàn thiện và kiểm một dossier cụ thể trước khi trình phần mới cần duyệt. User approval cho từng scope được ghi ngay khi có, không phải đợi task 18 mới được freeze.
- Khi được duyệt thay đổi, tạo baseline kế tiếp, giữ package trước bất biến, cập nhật APPROVALS.md và chạy build_drafts_index.py. Draft delta đang trình được theo dõi bằng draft_reviews trong cùng sổ, active approvals chỉ đổi sau user approval thật.
- Danh sách này quản lý công việc. Danh sách UI đang trình duyệt duy nhất vẫn là docs/drafts/INDEX.html, không coi 42 task là 42 trang UI đang chờ duyệt.
- Không dùng nguồn controller đã bị AGENTS.md loại trừ, không mua/chọn thiết bị từ screenshot và không phát lệnh hardware trong các task hồ sơ/offline.

## Hàng đợi tổng thể

| Đợt | Task | Kết quả |
| --- | --- | --- |
| A | 01–06 | Dữ liệu và thiết lập nền |
| B | 07–11 | Hoàn thiện luồng Numerical và file |
| C | 12–18 | Trang dịch vụ và rà luồng thiết kế |
| D | 19–23 | Nghiên cứu và kiểm chứng bộ tính |
| E | 24–28 | Nền tảng, triển khai và kiểm offline |
| F | 29–40 | Nhánh mở rộng đã để sau |
| G | 41–42 | Rà đóng gap và chuẩn bị hardware riêng |

| Thứ tự | Task | Loại | Sau task | Trạng thái |
| --- | --- | --- | --- | --- |
| 1 | [PB-GAP-01](#pb-gap-01) PB07 — Thêm, sửa, xóa vật liệu | Thiết kế bổ sung | Bắt đầu | Hoàn tất |
| 2 | [PB-GAP-02](#pb-gap-02) PB07-CUSTOM — Preset và bảng hệ số vật liệu | Thiết kế bổ sung | [PB-GAP-01](#pb-gap-01) | Hoàn tất |
| 3 | [PB-GAP-03](#pb-gap-03) PB05 — Bổ sung dữ liệu và thao tác chày | Thiết kế bổ sung | [PB-GAP-01](#pb-gap-01) | Hoàn tất |
| 4 | [PB-GAP-04](#pb-gap-04) PB06 — Bổ sung dữ liệu và thao tác cối | Thiết kế bổ sung | [PB-GAP-03](#pb-gap-03) | Hoàn tất |
| 5 | [PB-GAP-05](#pb-gap-05) PB11 P1–P4 / Clock — Policy thiết lập còn mở | Thiết kế bổ sung | [PB-GAP-01](#pb-gap-01) · [PB-GAP-02](#pb-gap-02) · [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) | Hoàn tất |
| 6 | [PB-GAP-06](#pb-gap-06) PB11 P5/P6 — Cấu hình cột và nút | Thiết kế bổ sung | [PB-GAP-05](#pb-gap-05) | Hoàn tất |
| 7 | [PB-GAP-07](#pb-gap-07) PB01 — Control Numerical và thành phần nhập dùng chung | Thiết kế bổ sung | [PB-GAP-05](#pb-gap-05) · [PB-GAP-06](#pb-gap-06) | Hoàn tất |
| 8 | [PB-GAP-08](#pb-gap-08) PB03 / PB04 — Các gap còn lại của List và Attributes | Thiết kế bổ sung | [PB-GAP-06](#pb-gap-06) · [PB-GAP-07](#pb-gap-07) | Hoàn tất |
| 9 | [PB-GAP-09](#pb-gap-09) PB09 / PB10 — Hoàn thiện contract Manual và Status | Thiết kế bổ sung | [PB-GAP-07](#pb-gap-07) | Hoàn tất |
| 10 | [PB-GAP-10](#pb-gap-10) PB12 — Wizard, No Axis và policy sự kiện | Thiết kế bổ sung | [PB-GAP-05](#pb-gap-05) · [PB-GAP-07](#pb-gap-07) · [PB-GAP-09](#pb-gap-09) | Hoàn tất |
| 11 | [PB-GAP-11](#pb-gap-11) PB02 / thư viện — File Management và nhập/xuất | Thiết kế bổ sung | [PB-GAP-01](#pb-gap-01) · [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-05](#pb-gap-05) · [PB-GAP-07](#pb-gap-07) | Hoàn tất |
| 12 | [PB-GAP-12](#pb-gap-12) Transfer — Import/Export theo gói | Thiết kế bổ sung | [PB-GAP-11](#pb-gap-11) | Hoàn tất |
| 13 | [PB-GAP-13](#pb-gap-13) Backup / Restore — Cấu hình máy | Thiết kế bổ sung | [PB-GAP-05](#pb-gap-05) · [PB-GAP-11](#pb-gap-11) | Hoàn tất |
| 14 | [PB-GAP-14](#pb-gap-14) Information — Thông tin hệ thống | Thiết kế bổ sung | [PB-GAP-05](#pb-gap-05) · [PB-GAP-09](#pb-gap-09) | Hoàn tất |
| 15 | [PB-GAP-15](#pb-gap-15) Statistics — Thống kê thời gian và chu kỳ | Thiết kế bổ sung | [PB-GAP-05](#pb-gap-05) · [PB-GAP-09](#pb-gap-09) · [PB-GAP-10](#pb-gap-10) | Hoàn tất |
| 16 | [PB-GAP-16](#pb-gap-16) Service Logs — Nhật ký chẩn đoán | Thiết kế bổ sung | [PB-GAP-10](#pb-gap-10) · [PB-GAP-11](#pb-gap-11) · [PB-GAP-14](#pb-gap-14) | Hoàn tất |
| 17 | [PB-GAP-17](#pb-gap-17) Parameters / Quit — Phạm vi Service và thoát ứng dụng | Thiết kế bổ sung | [PB-GAP-05](#pb-gap-05) · [PB-GAP-09](#pb-gap-09) · [PB-GAP-13](#pb-gap-13) · [PB-GAP-14](#pb-gap-14) · [PB-GAP-16](#pb-gap-16) | Hoàn tất |
| 18 | [PB-GAP-18](#pb-gap-18) Rà luồng thiết kế xuyên trang và bàn giao phần delta | Thiết kế bổ sung | [PB-GAP-01](#pb-gap-01) · [PB-GAP-02](#pb-gap-02) · [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-05](#pb-gap-05) · [PB-GAP-06](#pb-gap-06) · [PB-GAP-07](#pb-gap-07) · [PB-GAP-08](#pb-gap-08) · [PB-GAP-09](#pb-gap-09) · [PB-GAP-10](#pb-gap-10) · [PB-GAP-11](#pb-gap-11) · [PB-GAP-12](#pb-gap-12) · [PB-GAP-13](#pb-gap-13) · [PB-GAP-14](#pb-gap-14) · [PB-GAP-15](#pb-gap-15) · [PB-GAP-16](#pb-gap-16) · [PB-GAP-17](#pb-gap-17) | Đã lập task |
| 19 | [PB-GAP-19](#pb-gap-19) Bộ tính — Quy ước và hợp đồng đầu vào/đầu ra | Nghiên cứu | [PB-GAP-01](#pb-gap-01) · [PB-GAP-02](#pb-gap-02) · [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-05](#pb-gap-05) · [PB-GAP-08](#pb-gap-08) | Đã lập task |
| 20 | [PB-GAP-20](#pb-gap-20) Bộ tính — Góc–độ sâu, springback và Step/Expand | Nghiên cứu | [PB-GAP-19](#pb-gap-19) | Đã lập task |
| 21 | [PB-GAP-21](#pb-gap-21) Bộ tính — Bù góc, hai phía và chiều dày | Nghiên cứu | [PB-GAP-02](#pb-gap-02) · [PB-GAP-19](#pb-gap-19) · [PB-GAP-20](#pb-gap-20) | Đã lập task |
| 22 | [PB-GAP-22](#pb-gap-22) Bộ tính — Lực, crowning và tra tải dụng cụ | Nghiên cứu | [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-05](#pb-gap-05) · [PB-GAP-19](#pb-gap-19) | Đã lập task |
| 23 | [PB-GAP-23](#pb-gap-23) Bộ tính — Bộ dữ liệu chuẩn và kiểm chứng độc lập | Kiểm chứng | [PB-GAP-19](#pb-gap-19) · [PB-GAP-20](#pb-gap-20) · [PB-GAP-21](#pb-gap-21) | Đã lập task |
| 24 | [PB-GAP-24](#pb-gap-24) Chọn nền tảng HMI và lập implementation plan | Lựa chọn nền tảng | [PB-GAP-18](#pb-gap-18) · [PB-GAP-19](#pb-gap-19) | Đã lập task |
| 25 | [PB-GAP-25](#pb-gap-25) Triển khai ứng dụng — Dữ liệu, điều hướng, lưu trữ | Triển khai | [PB-GAP-18](#pb-gap-18) · [PB-GAP-24](#pb-gap-24) | Đã lập task |
| 26 | [PB-GAP-26](#pb-gap-26) Tích hợp bộ tính, Corrections, sự kiện và chu trình mô phỏng | Triển khai | [PB-GAP-23](#pb-gap-23) · [PB-GAP-25](#pb-gap-25) | Đã lập task |
| 27 | [PB-GAP-27](#pb-gap-27) Nghiệm thu sản phẩm offline và hồi quy toàn luồng | Kiểm chứng | [PB-GAP-25](#pb-gap-25) · [PB-GAP-26](#pb-gap-26) | Đã lập task |
| 28 | [PB-GAP-28](#pb-gap-28) Hợp đồng controller, capability và feedback — offline | Nghiên cứu | [PB-GAP-09](#pb-gap-09) · [PB-GAP-10](#pb-gap-10) · [PB-GAP-17](#pb-gap-17) · [PB-GAP-19](#pb-gap-19) · [PB-GAP-24](#pb-gap-24) | Đã lập task |
| 29 | [PB-GAP-29](#pb-gap-29) Profile 2D — TouchProfile, L-Alpha, U-W, sections | Nhánh mở rộng | [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-18](#pb-gap-18) | Để sau / cần chọn capability |
| 30 | [PB-GAP-30](#pb-gap-30) Sequence / Simulation Criteria / Bend 2D / collision | Nhánh mở rộng | [PB-GAP-29](#pb-gap-29) | Để sau / cần chọn capability |
| 31 | [PB-GAP-31](#pb-gap-31) Group — Chuỗi chương trình | Nhánh mở rộng | [PB-GAP-11](#pb-gap-11) · [PB-GAP-18](#pb-gap-18) | Để sau / cần chọn capability |
| 32 | [PB-GAP-32](#pb-gap-32) Batch — Số lượng, ngắt và tiếp tục | Nhánh mở rộng | [PB-GAP-15](#pb-gap-15) · [PB-GAP-26](#pb-gap-26) · [PB-GAP-31](#pb-gap-31) | Để sau / cần chọn capability |
| 33 | [PB-GAP-33](#pb-gap-33) Stations / Advanced tools | Nhánh mở rộng | [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-29](#pb-gap-29) | Để sau / cần chọn capability |
| 34 | [PB-GAP-34](#pb-gap-34) MPG / Teach / Bend No Axis | Nhánh mở rộng | [PB-GAP-09](#pb-gap-09) · [PB-GAP-10](#pb-gap-10) · [PB-GAP-28](#pb-gap-28) | Để sau / cần chọn capability |
| 35 | [PB-GAP-35](#pb-gap-35) Slanted bend — Hai X độc lập | Nhánh mở rộng | [PB-GAP-19](#pb-gap-19) · [PB-GAP-28](#pb-gap-28) | Để sau / cần chọn capability |
| 36 | [PB-GAP-36](#pb-gap-36) Bending aids A/H và sheet support | Nhánh mở rộng | [PB-GAP-28](#pb-gap-28) · [PB-GAP-30](#pb-gap-30) | Để sau / cần chọn capability |
| 37 | [PB-GAP-37](#pb-gap-37) Trace / Beam trace / Scope recorder | Nhánh mở rộng | [PB-GAP-09](#pb-gap-09) · [PB-GAP-24](#pb-gap-24) · [PB-GAP-28](#pb-gap-28) | Để sau / cần chọn capability |
| 38 | [PB-GAP-38](#pb-gap-38) CAM / 3D viewer và ảnh theo bend | Nhánh mở rộng | [PB-GAP-29](#pb-gap-29) · [PB-GAP-30](#pb-gap-30) | Để sau / cần chọn capability |
| 39 | [PB-GAP-39](#pb-gap-39) Manual mở rộng — Y1/Y2 độc lập và capability phụ | Nhánh mở rộng | [PB-GAP-09](#pb-gap-09) · [PB-GAP-28](#pb-gap-28) | Để sau / cần chọn capability |
| 40 | [PB-GAP-40](#pb-gap-40) Hemming / Bottoming / multi-die output | Nhánh mở rộng | [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-08](#pb-gap-08) · [PB-GAP-19](#pb-gap-19) · [PB-GAP-22](#pb-gap-22) · [PB-GAP-28](#pb-gap-28) | Để sau / cần chọn capability |
| 41 | [PB-GAP-41](#pb-gap-41) Rà soát lại độ phủ manual và đóng từng khoảng thiếu | Rà soát | [PB-GAP-18](#pb-gap-18) · [PB-GAP-23](#pb-gap-23) · [PB-GAP-27](#pb-gap-27) | Đã lập task |
| 42 | [PB-GAP-42](#pb-gap-42) Chuẩn bị nghiệm thu máy thật theo phạm vi riêng | Lập procedure hardware | [PB-GAP-23](#pb-gap-23) · [PB-GAP-27](#pb-gap-27) · [PB-GAP-28](#pb-gap-28) | Giai đoạn riêng |

## Quy tắc hoàn tất chung

Task thiết kế có hai mốc riêng. REVIEW_READY là hồ sơ/bản mẫu đã đủ để xem. DONE chỉ dùng khi scope bổ sung đã có quyết định tương ứng và việc đóng gói cần thiết đã hoàn tất. Task nghiên cứu có thể hoàn tất báo cáo mà chưa xác minh mô hình, khi đó gap tính toán vẫn mở. Task triển khai/kiểm chứng chỉ hoàn tất khi có kết quả chạy thực tế đúng phạm vi.

- [ ] Xác minh lại registry và hash bằng python docs/tools/verify_approvals.py trước khi lấy baseline.
- [ ] Mở ảnh full-page liên quan và ảnh native thực sự, ghi PDF vật lý, printed label, SHA và vùng che/mờ. Không suy hành vi từ icon không đủ nguồn.
- [ ] Giữ ID function cũ, ghi delta cho từng thao tác, dữ liệu/đơn vị/source, caller/return, precondition, commit/cancel, lỗi và dependency.
- [ ] Với UI bổ sung, có bản thao tác VI/EN, các profile liên quan và so ảnh manual ↔ UI đặt ở vị trí dễ thấy. Nguồn thiếu ảnh được đánh dấu, không dựng ảnh giả làm OEM.
- [ ] Kiểm input/dirty/revision/reference/caller, nhánh hủy/lỗi và scope từng nút. Kiểm layout/link/ảnh tương ứng thay đổi. Không viết test hình thức lặp lại implementation.
- [ ] Kiểm guard authoring cũ trước khi sửa companion đã chốt. Làm delta trong draft hiện hành, không chạy script lịch sử để ghi lại approved hoặc refresh hash.
- [ ] Sau thay đổi, kiểm approved và registry bất biến trước khi có user approval mới, cập nhật checkpoint, lưu bằng chứng và task kế tiếp.

## Chi tiết từng task

<a id="pb-gap-01"></a>

### PB-GAP-01 — PB07 — Thêm, sửa, xóa vật liệu

**Đợt:** A · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** Không có task trước, đọc registry và audit hiện hành.

**Phạm vi:** Hoàn thiện thư viện vật liệu và liên hệ với part đang mở. Đơn vị mm và sigma N/mm² đã chọn được kế thừa.

**Thực hiện:**

- [ ] Đọc PB07-B01, DATA_SOURCES và ảnh R01 PDF 15–16. Lập delta cho table/add/delete/custom, giữ ID cũ và thêm ID cho editor mới.
- [ ] Thiết kế sửa tên/K/sigma/chiều dày/min/max, thêm, tên trùng, hủy, quyền sửa và xác nhận xóa. Chỉ đặt miền dữ liệu có căn cứ, dữ liệu chưa biết giữ trạng thái chưa biết.
- [ ] Định nghĩa material ID/revision, thư viện và snapshot của part, xử lý vật liệu còn được tham chiếu và thời điểm kết quả tính hết hiệu lực.
- [ ] Dựng mẫu VI/EN, mở ảnh nguồn và ảnh native, đặt cạnh nhau, kiểm thao tác hợp lệ/sai/hủy/quay về caller.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/PB07_MATERIALS_REVIEW.md`.
- Sửa `docs/drafts/v0.1/PB07_MATERIALS_REVIEW.json`.
- Sửa `docs/drafts/v0.1/PB07-MATERIALS.html`.
- Sửa `docs/drafts/v0.1/REVIEW-PB07-MATERIALS.html`.
- Dùng thư mục `docs/drafts/v0.1/assets/pb07-materials/`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có thể diễn tập thêm → sửa → hủy/xác nhận → xóa với kết quả dữ liệu quan sát được, xử lý tên trùng và bản ghi còn tham chiếu.
- [ ] Chọn/sửa thư viện không tự thay snapshot của part. Hồ sơ thể hiện rõ delta cần duyệt và các rule C20 được kế thừa.

**Đối chiếu:** G01 · [CT-MAT-001](ui-reference/screens/CT-MAT-001.md) · [CT-INPUT-001](ui-reference/screens/CT-INPUT-001.md) · [CT-PREF-001](ui-reference/screens/CT-PREF-001.md).

**Trang manual liên quan:** [PDF 15](references/manuals/cybtouch-v16.pdf#page=15) · [PDF 16](references/manuals/cybtouch-v16.pdf#page=16) · [PDF 33](references/manuals/cybtouch-v16.pdf#page=33).

<a id="pb-gap-02"></a>

### PB-GAP-02 — PB07-CUSTOM — Preset và bảng hệ số vật liệu

**Đợt:** A · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-01](#pb-gap-01).

**Phạm vi:** Hoàn thiện editor dữ liệu, Default/fallback và quan hệ với PB08. Công thức bù thuộc task 21.

**Thực hiện:**

- [ ] Đối chiếu từng trường preset, springback và thickness factor với nguồn, ghi đơn vị và ý nghĩa đã xác minh.
- [ ] Thiết kế thêm/sửa/xóa hàng, thứ tự hoặc khóa trùng theo trục của bảng, giá trị thiếu, hủy và revision riêng từng vật liệu.
- [ ] Đề xuất phạm vi Default/fallback, miền hiệu lực của preset và hành vi khi dữ liệu ngoài miền. Chưa nội suy hoặc kích hoạt tính bù khi chưa có model.
- [ ] Dựng các tình huống VI/EN và so ảnh trực tiếp, kiểm Back về đúng hàng Materials.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/PB07_CUSTOM_REVIEW.md`.
- Sửa `docs/drafts/v0.1/PB07_CUSTOM_REVIEW.json`.
- Sửa `docs/drafts/v0.1/PB07-CUSTOM.html`.
- Sửa `docs/drafts/v0.1/REVIEW-PB07-CUSTOM.html`.
- Dùng thư mục `docs/drafts/v0.1/assets/pb07-custom/`.

**Điều kiện hoàn tất phần việc:**

- [ ] Bảng có quy tắc nhập, revision và Default/fallback rõ ràng. Thiếu model không được trả về số bù giả.
- [ ] Chỉnh một vật liệu không làm đổi preset của vật liệu khác hoặc âm thầm đổi part đang mở.

**Đối chiếu:** G01, G05 · [CT-MAT-001](ui-reference/screens/CT-MAT-001.md) · [CT-CORR-001](ui-reference/screens/CT-CORR-001.md).

**Trang manual liên quan:** [PDF 16](references/manuals/cybtouch-v16.pdf#page=16) · [PDF 33](references/manuals/cybtouch-v16.pdf#page=33) · [PDF 64](references/manuals/cybtouch-v16.pdf#page=64).

<a id="pb-gap-03"></a>

### PB-GAP-03 — PB05 — Bổ sung dữ liệu và thao tác chày

**Đợt:** A · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-01](#pb-gap-01).

**Phạm vi:** Rà H1/H2, reference, tải, type, L, XS/X correction và Replace. File Management/DXF liên kết task 11, công nghệ đặc biệt ở task 40.

**Thực hiện:**

- [ ] Đối chiếu từng trường đang chỉ đọc/để sau với ảnh và text, làm rõ H danh nghĩa so với H1/H2, datum và revision dụng cụ.
- [ ] Thiết kế editor và kiểm tra dữ liệu cho các trường đã xác định nghĩa, cùng quyền sửa, lưu/xóa/Replace và part còn tham chiếu.
- [ ] Mô tả candidate/Use/return/last-used và hủy/lỗi khi caller hoặc revision đã thay đổi, kế thừa quy tắc C23.
- [ ] Cập nhật draft PB05 hiện hành, ảnh native và bảng manual ↔ UI, kiểm các delta mới và hồi quy luồng đã chốt.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/PB05_PUNCHES_REVIEW.md`.
- Sửa `docs/drafts/v0.1/PB05_DATA_SOURCES.md`.
- Sửa `docs/drafts/v0.1/PB05_MANUAL_AUDIT.json`.
- Sửa `docs/drafts/v0.1/REVIEW-PB05-PUNCHES.html`.

**Điều kiện hoàn tất phần việc:**

- [ ] Mỗi trường được phân loại rõ có editor/có dữ liệu/chưa đủ nguồn, không dùng H danh nghĩa để lấp H1/H2.
- [ ] Replace có phạm vi tham chiếu và khả năng hủy/lỗi rõ ràng. C23 và native đã approved giữ bất biến.

**Đối chiếu:** G04 · [CT-PUNCH-001](ui-reference/screens/CT-PUNCH-001.md) · [CT-INPUT-001](ui-reference/screens/CT-INPUT-001.md) · [CT-FILES-001](ui-reference/screens/CT-FILES-001.md).

**Trang manual liên quan:** [PDF 38](references/manuals/cybtouch-v16.pdf#page=38) · [PDF 39](references/manuals/cybtouch-v16.pdf#page=39) · [PDF 40](references/manuals/cybtouch-v16.pdf#page=40) · [PDF 41](references/manuals/cybtouch-v16.pdf#page=41) · [PDF 45](references/manuals/cybtouch-v16.pdf#page=45).

<a id="pb-gap-04"></a>

### PB-GAP-04 — PB06 — Bổ sung dữ liệu và thao tác cối

**Đợt:** A · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-03](#pb-gap-03).

**Phạm vi:** Hoàn thiện semantics V/Ve, tải theo góc, graph, hình học và Replace cho air bending. Engine tra tải thuộc task 22.

**Thực hiện:**

- [ ] Xác minh V/Ve/giá trị ngoặc, hai dòng tải–góc, L1–L9, XS/RS và hình lắp, giữ rõ điểm chưa có bằng chứng.
- [ ] Thiết kế editor cần thiết, đơn vị tải/chiều dài, curve data và điều kiện không có kết quả tra. Không suy contour từ hình minh họa.
- [ ] Hoàn thiện Replace, reference integrity, caller return và giới hạn retract/clearance ở mức hợp đồng dữ liệu.
- [ ] Cập nhật draft R2 hiện hành, so ảnh và kiểm chức năng delta cùng luồng Use/Save/Delete đã duyệt C24.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/PB06_DIES_REVIEW.md`.
- Sửa `docs/drafts/v0.1/PB06_DATA_SOURCES.md`.
- Sửa `docs/drafts/v0.1/PB06_MANUAL_AUDIT.json`.
- Sửa `docs/drafts/v0.1/REVIEW-PB06-DIES.html`.

**Điều kiện hoàn tất phần việc:**

- [ ] V/Ve, đơn vị và curve có nguồn hoặc target proposal rõ ràng. Không trình bày graph như một engine đã kiểm chứng.
- [ ] Các thay đổi hình học làm stale kết quả liên quan, không âm thầm đổi snapshot đang dùng.

**Đối chiếu:** G04, G05 · [CT-DIE-001](ui-reference/screens/CT-DIE-001.md) · [CT-INPUT-001](ui-reference/screens/CT-INPUT-001.md) · [CT-FILES-001](ui-reference/screens/CT-FILES-001.md).

**Trang manual liên quan:** [PDF 42](references/manuals/cybtouch-v16.pdf#page=42) · [PDF 43](references/manuals/cybtouch-v16.pdf#page=43) · [PDF 44](references/manuals/cybtouch-v16.pdf#page=44) · [PDF 45](references/manuals/cybtouch-v16.pdf#page=45).

<a id="pb-gap-05"></a>

### PB-GAP-05 — PB11 P1–P4 / Clock — Policy thiết lập còn mở

**Đợt:** A · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-01](#pb-gap-01) · [PB-GAP-02](#pb-gap-02) · [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04).

**Phạm vi:** Chốt thiết lập cần cho Numerical, đơn vị lực/force-length, BDC, cleaning, re-index, retract/pinch/Up, touch/calibration, USB, Show L first/recalc, counter default, directories và đồng hồ. Trace có task 37 riêng.

**Thực hiện:**

- [ ] Lập ma trận từng gate P1–P4/Clock, phân biệt lựa chọn đã chốt với mục mới. Tìm thêm bằng chứng cho các hàng bị che khi cần, không tự hoàn tất nhãn.
- [ ] Đề xuất policy mặc định, phạm vi part/máy/user, quyền sửa, thời điểm có hiệu lực và lưu/hủy. Tách các nghĩa Up và default counter khỏi chế độ counter PB04.
- [ ] Thiết kế working-directory alias và clock/calendar/timezone/commit ở mức dữ liệu, chưa trỏ storage vào thư mục project hay sửa OS clock.
- [ ] Cập nhật từng child trong draft Preferences, ảnh VI/EN và kiểm Next/Previous/Menu/Back đúng phạm vi.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/PREFERENCES_REVIEW.md`.
- Sửa `docs/drafts/v0.1/PREFERENCES_REVIEW.json`.
- Sửa `docs/drafts/v0.1/REVIEW-PREFERENCES.html`.

**Điều kiện hoàn tất phần việc:**

- [ ] Mỗi setting có đơn vị, nguồn, owner, default và hiệu lực rõ hoặc có gate chưa giải quyết được công bố cụ thể.
- [ ] Không lấy kN/capability fixture C25 làm quyết định đơn vị toàn máy. Nhãn nguồn bị che không được gọi là đã khớp OEM.

**Đối chiếu:** G06 · [CT-PREF-001](ui-reference/screens/CT-PREF-001.md) · [CT-MAT-001](ui-reference/screens/CT-MAT-001.md) · [CT-RUN-001](ui-reference/screens/CT-RUN-001.md).

**Trang manual liên quan:** [PDF 14](references/manuals/cybtouch-v16.pdf#page=14) · [PDF 15](references/manuals/cybtouch-v16.pdf#page=15) · [PDF 16](references/manuals/cybtouch-v16.pdf#page=16) · [PDF 17](references/manuals/cybtouch-v16.pdf#page=17) · [PDF 18](references/manuals/cybtouch-v16.pdf#page=18) · [PDF 19](references/manuals/cybtouch-v16.pdf#page=19).

<a id="pb-gap-06"></a>

### PB-GAP-06 — PB11 P5/P6 — Cấu hình cột và nút

**Đợt:** A · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-05](#pb-gap-05).

**Phạm vi:** Giải quyết reset/default/capacity, create/delete, lần xem cuối và chế độ Numerical. Kế thừa editor giới hạn C26.

**Thực hiện:**

- [ ] Hòa giải nội dung ba cấu hình mặc định/có thể tạo/tối đa ba. Ghi rõ customization thuộc VisiTouch.
- [ ] Đề xuất capacity, reset và default của sản phẩm đích, ID cấu hình, lưu/thay thế/xóa và khôi phục khi cấu hình không còn hợp lệ.
- [ ] Đối chiếu từng nút/cột với function map và quyền/capability, không cho chọn control chưa có contract.
- [ ] Kiểm đổi cấu hình, trở lại caller và revision giữa Preferences và Bend List, không cascade layout sang PB01/PB09.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/PREFERENCES_REVIEW.md`.
- Sửa `docs/drafts/v0.1/PREFERENCES_REVIEW.json`.
- Sửa `docs/drafts/v0.1/PB03_BEND_LIST_REVIEW.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Mẫu ba slot / tám nút được tách rõ khỏi policy sản phẩm. Reset/default/create/delete có kết quả xác định.
- [ ] Mọi control được cung cấp trong Selected/Available có function ID và giới hạn tương ứng.

**Đối chiếu:** G06, G07 · [CT-PREF-001](ui-reference/screens/CT-PREF-001.md) · [CT-BENDLIST-001](ui-reference/screens/CT-BENDLIST-001.md) · [CT-NAV-001](ui-reference/screens/CT-NAV-001.md).

**Trang manual liên quan:** [PDF 20](references/manuals/cybtouch-v16.pdf#page=20) · [PDF 21](references/manuals/cybtouch-v16.pdf#page=21) · [PDF 32](references/manuals/cybtouch-v16.pdf#page=32).

<a id="pb-gap-07"></a>

### PB-GAP-07 — PB01 — Control Numerical và thành phần nhập dùng chung

**Đợt:** B · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-05](#pb-gap-05) · [PB-GAP-06](#pb-gap-06).

**Phạm vi:** Rà Semi-auto, Up, ngón cữ, Back-gauge setting, F1–F4, Page More, mode Y/X, cleaning/capture và input/Copy.

**Thực hiện:**

- [ ] Lập delta theo A08/A09/A22/A33/A35 và các mục liên quan, dùng active PB01 và quyết định PB12 MS01/C28.
- [ ] Xác minh nguồn cho gesture, đặc biệt thời gian giữ Semi-auto PDF 12/32. Chỗ chưa rõ có target proposal và gate, không tự chọn timer máy.
- [ ] Đặc tả keypad/buffer/decimal/sign/cancel/Copy cùng điều kiện mode, caller, quyền và capability cho từng field.
- [ ] Dựng bản thao tác và so ảnh cho delta ở draft hiện hành, kiểm cả Y và Y1/Y2, VI/EN, không sửa native PB01-B01.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/MAINPAGE_ACTIONS.md`.
- Sửa `docs/drafts/v0.1/MAINPAGE_ACTIONS.json`.
- Sửa `docs/drafts/v0.1/REVIEW-MAINPAGE-ACTIONS.html`.
- Sửa `docs/drafts/v0.1/NUMERICAL_INPUT_CONTRACT.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Từng control thiếu có trigger/điều kiện/đích/tác động dữ liệu/hủy/lỗi rõ ràng.
- [ ] Giữ bốn sửa route đã duyệt C12 và route Messages C28, không hỏi duyệt lại chúng.

**Đối chiếu:** G07 · [CT-NUM-001](ui-reference/screens/CT-NUM-001.md) · [CT-INPUT-001](ui-reference/screens/CT-INPUT-001.md) · [CT-NAV-001](ui-reference/screens/CT-NAV-001.md).

**Trang manual liên quan:** [PDF 12](references/manuals/cybtouch-v16.pdf#page=12) · [PDF 29](references/manuals/cybtouch-v16.pdf#page=29) · [PDF 30](references/manuals/cybtouch-v16.pdf#page=30) · [PDF 31](references/manuals/cybtouch-v16.pdf#page=31) · [PDF 32](references/manuals/cybtouch-v16.pdf#page=32) · [PDF 60](references/manuals/cybtouch-v16.pdf#page=60) · [PDF 61](references/manuals/cybtouch-v16.pdf#page=61).

<a id="pb-gap-08"></a>

### PB-GAP-08 — PB03 / PB04 — Các gap còn lại của List và Attributes

**Đợt:** B · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-06](#pb-gap-06) · [PB-GAP-07](#pb-gap-07).

**Phạm vi:** Hidden copy fields/defaults/reset/last-view, Page More, dữ liệu bù nhận từ PB08, dwell SRC-09 và glyph PA49.

**Thực hiện:**

- [ ] Rà BL01–BL47 và PA01–PA57 với các gate của C25/C26, giữ nguyên target rules đã chốt.
- [ ] Thiết kế trường ẩn khi Copy, dữ liệu khởi tạo bước và reset/last-view theo policy task 5–6, cùng invalidation/revision/Undo.
- [ ] Xác minh thêm dwell/glyph nếu có nguồn. Khi nguồn vẫn chưa đủ, ghi khác biệt OEM với lựa chọn đích đã duyệt, không tạo yêu cầu duyệt lại rule cũ.
- [ ] Kiểm luồng List ↔ Attributes ↔ Corrections theo bend ID và tác động đến dữ liệu part, so ảnh delta.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/PB03_BEND_LIST_REVIEW.md`.
- Sửa `docs/drafts/v0.1/PB03_MANUAL_AUDIT.json`.
- Sửa `docs/drafts/v0.1/PB04_REVIEW.md`.
- Sửa `docs/drafts/v0.1/PB04_MANUAL_AUDIT.md`.
- Sửa `docs/drafts/v0.1/NUMERICAL_FLOW_CONTRACT.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Các dữ liệu ẩn/copy/reset có policy, mọi subset/receipt được ghi đúng giới hạn.
- [ ] Không dùng fixture Step/force/crowning làm bằng chứng mô hình tính hoặc motion.

**Đối chiếu:** G07, G05 · [CT-BENDLIST-001](ui-reference/screens/CT-BENDLIST-001.md) · [CT-ATTR-001](ui-reference/screens/CT-ATTR-001.md) · [CT-INPUT-001](ui-reference/screens/CT-INPUT-001.md).

**Trang manual liên quan:** [PDF 20](references/manuals/cybtouch-v16.pdf#page=20) · [PDF 21](references/manuals/cybtouch-v16.pdf#page=21) · [PDF 33](references/manuals/cybtouch-v16.pdf#page=33) · [PDF 34](references/manuals/cybtouch-v16.pdf#page=34) · [PDF 35](references/manuals/cybtouch-v16.pdf#page=35) · [PDF 36](references/manuals/cybtouch-v16.pdf#page=36) · [PDF 37](references/manuals/cybtouch-v16.pdf#page=37) · [PDF 57](references/manuals/cybtouch-v16.pdf#page=57).

<a id="pb-gap-09"></a>

### PB-GAP-09 — PB09 / PB10 — Hoàn thiện contract Manual và Status

**Đợt:** B · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-07](#pb-gap-07).

**Phạm vi:** Đóng khoảng trống MF16/MF17, cycle-phase và ngữ nghĩa dữ liệu Status trong cấu hình đã chọn. Trace ở task 37, jog Y riêng ở task 39.

**Thực hiện:**

- [ ] Rà MF01–MF20 và 18 mục Status, giữ vận hành dầm theo nhóm P13 và semantics C18.
- [ ] Xác định caller/tab/menu, capability của field force/clamp/crowning, trạng thái không có mapping và hiển thị dữ liệu lỗi/hết hạn.
- [ ] Hoàn thiện contract hold/release/StopRequested/Stopped, mất focus/kết nối, feedback và timestamp ở mức mô phỏng/thiết kế.
- [ ] Kiểm bản mẫu hai profile VI/EN và đối chiếu ảnh nguồn, không gán kênh I/O hoặc phát lệnh motion.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/PB09_REVIEW.md`.
- Sửa `docs/drafts/v0.1/PB10_REVIEW.md`.
- Sửa `docs/drafts/v0.1/MACHINE_FEEDBACK_CONTRACT.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Không dùng trạng thái yêu cầu như feedback đã dừng. Giá trị chưa có mapping giữ unavailable/stale có lý do.
- [ ] Điều khiển riêng Y1/Y2 và Trace tiếp tục có task riêng, không tự được bật bởi việc hoàn thiện contract.

**Đối chiếu:** G07 · [CT-MANUAL-001](ui-reference/screens/CT-MANUAL-001.md) · [CT-STATUS-001](ui-reference/screens/CT-STATUS-001.md) · [CT-RUN-001](ui-reference/screens/CT-RUN-001.md).

**Trang manual liên quan:** [PDF 11](references/manuals/cybtouch-v16.pdf#page=11) · [PDF 13](references/manuals/cybtouch-v16.pdf#page=13) · [PDF 17](references/manuals/cybtouch-v16.pdf#page=17) · [PDF 22](references/manuals/cybtouch-v16.pdf#page=22).

<a id="pb-gap-10"></a>

### PB-GAP-10 — PB12 — Wizard, No Axis và policy sự kiện

**Đợt:** B · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-05](#pb-gap-05) · [PB-GAP-07](#pb-gap-07) · [PB-GAP-09](#pb-gap-09).

**Phạm vi:** Hoàn thiện phần thiếu nhìn thấy, policy history/retention/export và hợp đồng catalogue/recovery, giữ route MS01 đã chốt.

**Thực hiện:**

- [ ] Đọc audit 17 điểm C28, bổ sung wizard index và vùng cữ mờ/tam giác No Axis theo ảnh nguồn.
- [ ] Thiết kế retention/dung lượng/xóa/xuất, quyền và timestamp, phân biệt read/ACK/source-clear/latch/reset.
- [ ] Lập catalogue logic của sản phẩm với family/source/cause/recovery requirement, chưa gán mã Cybelec thành mã controller đích.
- [ ] Kiểm hàng đợi, popup/dòng/list/history, lỗi lưu, nguồn còn hiệu lực và Back về caller, so native và crop trực tiếp.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/PB12_REVIEW.md`.
- Sửa `docs/drafts/v0.1/PB12_REVIEW.json`.
- Sửa `docs/drafts/v0.1/REVIEW-PB12-MESSAGES.html`.
- Sửa `docs/drafts/v0.1/EVENT_CATALOGUE_CONTRACT.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Các phần UI còn thiếu được trình với ảnh nguồn cạnh ảnh đích, history OEM thiếu ảnh vẫn ghi đúng giới hạn.
- [ ] ACK/reset không xóa nguyên nhân đang tồn tại. Danh sách sự kiện dùng ID/family riêng có provenance.

**Đối chiếu:** G08 · [CT-ALARM-001](ui-reference/screens/CT-ALARM-001.md) · [CT-CORR-001](ui-reference/screens/CT-CORR-001.md) · [CT-RUN-001](ui-reference/screens/CT-RUN-001.md).

**Trang manual liên quan:** [PDF 19](references/manuals/cybtouch-v16.pdf#page=19) · [PDF 29](references/manuals/cybtouch-v16.pdf#page=29) · [PDF 36](references/manuals/cybtouch-v16.pdf#page=36) · [PDF 63](references/manuals/cybtouch-v16.pdf#page=63) · [PDF 71](references/manuals/cybtouch-v16.pdf#page=71) · [PDF 83](references/manuals/cybtouch-v16.pdf#page=83) · [PDF 90](references/manuals/cybtouch-v16.pdf#page=90) · [PDF 91](references/manuals/cybtouch-v16.pdf#page=91) · [PDF 92](references/manuals/cybtouch-v16.pdf#page=92) · [PDF 93](references/manuals/cybtouch-v16.pdf#page=93) · [PDF 94](references/manuals/cybtouch-v16.pdf#page=94) · [PDF 95](references/manuals/cybtouch-v16.pdf#page=95).

<a id="pb-gap-11"></a>

### PB-GAP-11 — PB02 / thư viện — File Management và nhập/xuất

**Đợt:** B · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-01](#pb-gap-01) · [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-05](#pb-gap-05) · [PB-GAP-07](#pb-gap-07).

**Phạm vi:** NC/USB/network/favorite, thư mục, Import/Export/Move, multi-select, schema/version và nhánh DXF của dụng cụ.

**Thực hiện:**

- [ ] Thiết kế chọn nguồn, danh sách/thư mục và quyền, alias lưu trữ logic thay cho đường dẫn OS chưa chọn.
- [ ] Định nghĩa giao dịch copy/move/delete/overwrite, hủy, mất thiết bị, thiếu dung lượng, schema không tương thích và tham chiếu.
- [ ] Định nghĩa schema/version/migration, history revision của tool/material, reference index và cách giữ snapshot cũ khi thư viện đổi, thống nhất với giao dịch file.
- [ ] Đóng M29/M30 bằng bằng chứng hoặc target proposal rõ. Thiết kế DXF được hỗ trợ theo định dạng/đơn vị/contour và báo không hỗ trợ, chưa viết parser.
- [ ] Đưa các màn mới vào draft PB02, kiểm đi/đến từ Punches/Dies và snapshot thư viện cùng dirty guard.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/PB02_PROGRAMS_REVIEW.md`.
- Sửa `docs/drafts/v0.1/PB02_MANUAL_AUDIT.json`.
- Sửa `docs/drafts/v0.1/REVIEW-PB02-PROGRAMS.html`.
- Sửa `docs/drafts/v0.1/FILE_STORAGE_CONTRACT.md`.
- Sửa `docs/drafts/v0.1/TOOL_IMPORT_CONTRACT.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có luồng quan sát được từ chọn nguồn tới kết quả giao dịch, xử lý lỗi/hủy không làm mất bản gốc.
- [ ] Transfer theo gói và Backup/Restore không bị gộp vào File Management. Graphical part được giữ ở task 29.

**Đối chiếu:** G03 · [CT-FILES-001](ui-reference/screens/CT-FILES-001.md) · [CT-PARTS-001](ui-reference/screens/CT-PARTS-001.md) · [CT-PUNCH-001](ui-reference/screens/CT-PUNCH-001.md) · [CT-DIE-001](ui-reference/screens/CT-DIE-001.md).

**Trang manual liên quan:** [PDF 40](references/manuals/cybtouch-v16.pdf#page=40) · [PDF 41](references/manuals/cybtouch-v16.pdf#page=41) · [PDF 44](references/manuals/cybtouch-v16.pdf#page=44) · [PDF 45](references/manuals/cybtouch-v16.pdf#page=45) · [PDF 65](references/manuals/cybtouch-v16.pdf#page=65) · [PDF 66](references/manuals/cybtouch-v16.pdf#page=66) · [PDF 67](references/manuals/cybtouch-v16.pdf#page=67) · [PDF 68](references/manuals/cybtouch-v16.pdf#page=68) · [PDF 69](references/manuals/cybtouch-v16.pdf#page=69).

<a id="pb-gap-12"></a>

### PB-GAP-12 — Transfer — Import/Export theo gói

**Đợt:** C · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-11](#pb-gap-11).

**Phạm vi:** Trang đích riêng cho Transfer, chọn nhóm dữ liệu và trao đổi package.

**Thực hiện:**

- [ ] Đối chiếu màn nguồn, chọn nhóm part/tool/dữ liệu, vị trí nhập/xuất và quyền.
- [ ] Định nghĩa manifest/version/checksum, preview xung đột, dữ liệu phụ thuộc và kết quả từng mục.
- [ ] Thiết kế hủy, package lỗi/không tương thích, đường dẫn không hợp lệ, mất thiết bị và rollback.
- [ ] Dựng viewer VI/EN, so ảnh và kiểm caller Menu/Tool return.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/TRANSFER_REVIEW.md`.
- Sửa `docs/drafts/v0.1/TRANSFER_REVIEW.json`.
- Sửa `docs/drafts/v0.1/REVIEW-TRANSFER.html`.

**Điều kiện hoàn tất phần việc:**

- [ ] Transfer có gói dữ liệu và chính sách lỗi riêng, không chỉ là link menu.
- [ ] Luồng import không ghi đè dữ liệu trước khi preview/xác nhận và kiểm tra hợp lệ hoàn tất.

**Đối chiếu:** G02, G03 · [CT-TRANSFER-001](ui-reference/screens/CT-TRANSFER-001.md) · [CT-FILES-001](ui-reference/screens/CT-FILES-001.md).

**Trang manual liên quan:** [PDF 24](references/manuals/cybtouch-v16.pdf#page=24) · [PDF 25](references/manuals/cybtouch-v16.pdf#page=25) · [PDF 26](references/manuals/cybtouch-v16.pdf#page=26).

<a id="pb-gap-13"></a>

### PB-GAP-13 — Backup / Restore — Cấu hình máy

**Đợt:** C · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-05](#pb-gap-05) · [PB-GAP-11](#pb-gap-11).

**Phạm vi:** Thiết kế sao lưu/khôi phục cấu hình, tách dữ liệu chương trình và tool.

**Thực hiện:**

- [ ] Định nghĩa nội dung backup, version, capability/profile, checksum và thông tin tương thích.
- [ ] Thiết kế chọn bản, preview thay đổi, quyền, trạng thái cho phép và xác nhận restore.
- [ ] Định nghĩa dry-run, rollback/recovery khi lỗi giữa chừng và dữ liệu không được restore chéo máy.
- [ ] So ảnh VI/EN và kiểm bản mẫu bằng dữ liệu mô phỏng, không áp tham số máy thật.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/BACKUP_RESTORE_REVIEW.md`.
- Sửa `docs/drafts/v0.1/BACKUP_RESTORE_REVIEW.json`.
- Sửa `docs/drafts/v0.1/REVIEW-BACKUP-RESTORE.html`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có giới hạn dữ liệu, kiểm tương thích, preview và phục hồi khi lỗi rõ ràng.
- [ ] UI không coi việc mở Backup là quyền ghi tham số lên controller.

**Đối chiếu:** G02 · [CT-BACKUP-001](ui-reference/screens/CT-BACKUP-001.md) · [CT-SERVICE-001](ui-reference/screens/CT-SERVICE-001.md).

**Trang manual liên quan:** [PDF 28](references/manuals/cybtouch-v16.pdf#page=28).

<a id="pb-gap-14"></a>

### PB-GAP-14 — Information — Thông tin hệ thống

**Đợt:** C · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-05](#pb-gap-05) · [PB-GAP-09](#pb-gap-09).

**Phạm vi:** Trang phiên bản và thông tin nguồn/capability có provenance.

**Thực hiện:**

- [ ] Lập danh sách field theo nguồn, chủ sở hữu, quyền xem và trạng thái không sẵn có.
- [ ] Thiết kế version ứng dụng/model/schema/controller, profile và thông tin hệ thống phù hợp thiết bị đích.
- [ ] Thiết kế Menu/caller return và bản VI/EN, dữ liệu mẫu có nhãn.
- [ ] So ảnh và kiểm dữ liệu chưa có/mất kết nối, không suy giá trị từ máy đang chạy Codex.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/INFORMATION_REVIEW.md`.
- Sửa `docs/drafts/v0.1/INFORMATION_REVIEW.json`.
- Sửa `docs/drafts/v0.1/REVIEW-INFORMATION.html`.

**Điều kiện hoàn tất phần việc:**

- [ ] Từng field có source plan, giá trị thực và mẫu được phân biệt rõ.
- [ ] Trang có UI/contract riêng ngoài entry NAV-MENU.

**Đối chiếu:** G02 · [CT-SERVICE-001](ui-reference/screens/CT-SERVICE-001.md) · [CT-NAV-001](ui-reference/screens/CT-NAV-001.md).

**Trang manual liên quan:** [PDF 11](references/manuals/cybtouch-v16.pdf#page=11) · [PDF 23](references/manuals/cybtouch-v16.pdf#page=23).

<a id="pb-gap-15"></a>

### PB-GAP-15 — Statistics — Thống kê thời gian và chu kỳ

**Đợt:** C · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-05](#pb-gap-05) · [PB-GAP-09](#pb-gap-09) · [PB-GAP-10](#pb-gap-10).

**Phạm vi:** Trang thống kê máy, tách counter của part/bend.

**Thực hiện:**

- [ ] Xác định từng chỉ số nguồn, đơn vị, owner và phạm vi lifetime/session/resettable.
- [ ] Thiết kế reset có quyền/xác nhận, lưu trữ, rollover, thời gian mất nguồn và dữ liệu thiếu.
- [ ] Định nghĩa nguồn cycle event để tránh đếm hai lần và trạng thái mô phỏng.
- [ ] So ảnh và kiểm tăng/reset/hủy/lỗi trong mẫu.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/STATISTICS_REVIEW.md`.
- Sửa `docs/drafts/v0.1/STATISTICS_REVIEW.json`.
- Sửa `docs/drafts/v0.1/REVIEW-STATISTICS.html`.

**Điều kiện hoàn tất phần việc:**

- [ ] Các số thống kê có định nghĩa và event tạo số rõ, không thay bằng bốn mode counter PB04.
- [ ] Reset không ảnh hưởng chỉ số tích lũy không được phép reset hoặc tiến độ part.

**Đối chiếu:** G02 · [CT-STATS-001](ui-reference/screens/CT-STATS-001.md) · [CT-SERVICE-001](ui-reference/screens/CT-SERVICE-001.md).

**Trang manual liên quan:** [PDF 27](references/manuals/cybtouch-v16.pdf#page=27).

<a id="pb-gap-16"></a>

### PB-GAP-16 — Service Logs — Nhật ký chẩn đoán

**Đợt:** C · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-10](#pb-gap-10) · [PB-GAP-11](#pb-gap-11) · [PB-GAP-14](#pb-gap-14).

**Phạm vi:** Trang Logs độc lập với danh sách thông báo operator PB12, nguồn OEM còn thiếu ảnh chi tiết.

**Thực hiện:**

- [ ] Tìm bằng chứng bổ sung của Logs hoặc ghi rõ bố cục đích là đề xuất.
- [ ] Thiết kế lọc/thời gian/nguồn/severity, chi tiết, retention/rotation/export và quyền xóa.
- [ ] Định nghĩa liên kết event ID với PB12, timestamp, record lỗi và dữ liệu không có mapping.
- [ ] Dựng viewer VI/EN và kiểm caller, tập log trống/lớn/lỗi đọc.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/SERVICE_LOGS_REVIEW.md`.
- Sửa `docs/drafts/v0.1/SERVICE_LOGS_REVIEW.json`.
- Sửa `docs/drafts/v0.1/REVIEW-SERVICE-LOGS.html`.

**Điều kiện hoàn tất phần việc:**

- [ ] Logs có scope và lifecycle riêng, không đổi tên PB12 thành Logs.
- [ ] Phần không có bằng chứng OEM được gắn nhãn target adaptation và review riêng.

**Đối chiếu:** G02, G08 · [CT-SERVICE-001](ui-reference/screens/CT-SERVICE-001.md) · [CT-ALARM-001](ui-reference/screens/CT-ALARM-001.md).

**Trang manual liên quan:** [PDF 11](references/manuals/cybtouch-v16.pdf#page=11) · [PDF 19](references/manuals/cybtouch-v16.pdf#page=19) · [PDF 90](references/manuals/cybtouch-v16.pdf#page=90) · [PDF 91](references/manuals/cybtouch-v16.pdf#page=91) · [PDF 92](references/manuals/cybtouch-v16.pdf#page=92) · [PDF 93](references/manuals/cybtouch-v16.pdf#page=93) · [PDF 94](references/manuals/cybtouch-v16.pdf#page=94) · [PDF 95](references/manuals/cybtouch-v16.pdf#page=95).

<a id="pb-gap-17"></a>

### PB-GAP-17 — Parameters / Quit — Phạm vi Service và thoát ứng dụng

**Đợt:** C · **Loại:** Thiết kế bổ sung · **Trạng thái:** Hoàn tất.

**Phụ thuộc:** [PB-GAP-05](#pb-gap-05) · [PB-GAP-09](#pb-gap-09) · [PB-GAP-13](#pb-gap-13) · [PB-GAP-14](#pb-gap-14) · [PB-GAP-16](#pb-gap-16).

**Phạm vi:** Đặc tả Parameter Page và Quit theo dữ liệu/capability được phép, không dựng giả tham số controller.

**Thực hiện:**

- [ ] Lập nhóm tham số đã có nguồn và mục chưa đủ nguồn, định nghĩa read-only/editable theo role/profile/stopped feedback.
- [ ] Thiết kế edit buffer, validation đơn vị/miền, diff/apply/cancel/restart-required và log thay đổi.
- [ ] Thiết kế Quit với dirty guard, lỗi thoát và điều kiện không được thoát, phân biệt đóng HMI với lệnh dừng máy.
- [ ] So ảnh nếu có source, còn thiếu thì ghi target proposal và kiểm các nhánh trong mẫu.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/PARAMETERS_REVIEW.md`.
- Sửa `docs/drafts/v0.1/PARAMETERS_REVIEW.json`.
- Sửa `docs/drafts/v0.1/REVIEW-PARAMETERS.html`.
- Sửa `docs/drafts/v0.1/QUIT_CONTRACT.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Mọi tham số được đưa vào UI có nghĩa, owner và điều kiện đọc/ghi rõ, không tự gán register.
- [ ] Quit không tự giả định máy đã dừng. Các hành vi mới được trình riêng với phạm vi nguồn rõ.

**Đối chiếu:** G02, G06 · [CT-SERVICE-001](ui-reference/screens/CT-SERVICE-001.md) · [CT-NAV-001](ui-reference/screens/CT-NAV-001.md) · [CT-PREF-001](ui-reference/screens/CT-PREF-001.md).

**Trang manual liên quan:** [PDF 11](references/manuals/cybtouch-v16.pdf#page=11) · [PDF 14](references/manuals/cybtouch-v16.pdf#page=14) · [PDF 23](references/manuals/cybtouch-v16.pdf#page=23) · [PDF 28](references/manuals/cybtouch-v16.pdf#page=28).

<a id="pb-gap-18"></a>

### PB-GAP-18 — Rà luồng thiết kế xuyên trang và bàn giao phần delta

**Đợt:** C · **Loại:** Thiết kế bổ sung · **Trạng thái:** Đã lập task.

**Phụ thuộc:** [PB-GAP-01](#pb-gap-01) · [PB-GAP-02](#pb-gap-02) · [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-05](#pb-gap-05) · [PB-GAP-06](#pb-gap-06) · [PB-GAP-07](#pb-gap-07) · [PB-GAP-08](#pb-gap-08) · [PB-GAP-09](#pb-gap-09) · [PB-GAP-10](#pb-gap-10) · [PB-GAP-11](#pb-gap-11) · [PB-GAP-12](#pb-gap-12) · [PB-GAP-13](#pb-gap-13) · [PB-GAP-14](#pb-gap-14) · [PB-GAP-15](#pb-gap-15) · [PB-GAP-16](#pb-gap-16) · [PB-GAP-17](#pb-gap-17).

**Phạm vi:** Chốt hợp đồng dữ liệu và điều hướng toàn luồng Numerical sau các bổ sung thiết kế.

**Thực hiện:**

- [ ] Diễn tập New → vật liệu/tool → nhiều bend → Attributes → tính/thiếu tính → Corrections → Save/Load và Messages.
- [ ] Đối chiếu program/bend ID, revision, snapshot, nominal/correction/target/actual và context quay lại ở mọi đường đi.
- [ ] Lập acceptance bổ sung cho delta, giữ liên kết với 60 ca cũ và quyết định nào đã được duyệt.
- [ ] Trình từng scope mới còn cần duyệt. Sau lời duyệt thật mới freeze baseline kế tiếp, cập nhật registry và rebuild pending theo công cụ project.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Sửa `docs/drafts/v0.1/NUMERICAL_FLOW_CONTRACT.md`.
- Tạo `docs/drafts/v0.1/MANUAL_GAP_ACCEPTANCE.md`.
- Tạo `docs/drafts/v0.1/MANUAL_GAP_HANDOFF.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Không còn route chỉ ghi receipt nhưng được mô tả như nghiệp vụ đã tích hợp.
- [ ] Phạm vi thiết kế mới, đã duyệt, chưa duyệt và dependency được đối chiếu theo từng action/screen. Thiết kế chưa thành nghiệm thu sản phẩm.

**Đối chiếu:** G10 · [CT-NAV-001](ui-reference/screens/CT-NAV-001.md) · [CT-NUM-001](ui-reference/screens/CT-NUM-001.md) · [CT-RUN-001](ui-reference/screens/CT-RUN-001.md) · [CT-PARTS-001](ui-reference/screens/CT-PARTS-001.md) · [CT-INPUT-001](ui-reference/screens/CT-INPUT-001.md).

**Trang manual liên quan:** [PDF 10](references/manuals/cybtouch-v16.pdf#page=10) · [PDF 11](references/manuals/cybtouch-v16.pdf#page=11) · [PDF 12](references/manuals/cybtouch-v16.pdf#page=12) · [PDF 29](references/manuals/cybtouch-v16.pdf#page=29) · [PDF 32](references/manuals/cybtouch-v16.pdf#page=32) · [PDF 61](references/manuals/cybtouch-v16.pdf#page=61) · [PDF 65](references/manuals/cybtouch-v16.pdf#page=65) · [PDF 66](references/manuals/cybtouch-v16.pdf#page=66).

<a id="pb-gap-19"></a>

### PB-GAP-19 — Bộ tính — Quy ước và hợp đồng đầu vào/đầu ra

**Đợt:** D · **Loại:** Nghiên cứu · **Trạng thái:** Đã lập task.

**Phụ thuộc:** [PB-GAP-01](#pb-gap-01) · [PB-GAP-02](#pb-gap-02) · [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-05](#pb-gap-05) · [PB-GAP-08](#pb-gap-08).

**Phạm vi:** Tiếp nối K01/K05, xác định góc/depth/datum, model data và provenance trước khi viết engine.

**Thực hiện:**

- [ ] Đọc CALCULATION_REQUIREMENTS, ca 3 mm và K01–K06, kế thừa các lựa chọn đã được người dùng giao.
- [ ] Lập sơ đồ góc chịu tải/sau nhả, depth hình học, datum tool stack, dấu Y/Y1/Y2 và tách simulation mapping.
- [ ] Định nghĩa required inputs, missing/invalid/out-of-domain, đơn vị và model/input revision, không điền datum máy giả.
- [ ] Chuẩn bị dữ liệu/nguồn còn thiếu có lý do, dùng NotebookLM nếu có notebook phù hợp rồi nguồn hãng/nghiên cứu gốc.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/research-air-bending-conventions.md`.
- Sửa `docs/drafts/v0.1/DATA_AND_CALC_CONTRACT.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Mọi đại lượng có nghĩa/đơn vị/dấu/reference và nguồn. Kết quả depth không bị gọi là target máy khi thiếu datum.
- [ ] Chốt phạm vi bài toán và bộ đầu vào cần thiết, chưa tuyên bố đã chọn công thức hoặc đạt sai số máy.

**Đối chiếu:** G05 · [CT-NUM-001](ui-reference/screens/CT-NUM-001.md) · [CT-ATTR-001](ui-reference/screens/CT-ATTR-001.md) · [CT-CORR-001](ui-reference/screens/CT-CORR-001.md) · [CT-MAT-001](ui-reference/screens/CT-MAT-001.md) · [CT-PUNCH-001](ui-reference/screens/CT-PUNCH-001.md) · [CT-DIE-001](ui-reference/screens/CT-DIE-001.md).

**Trang manual liên quan:** [PDF 30](references/manuals/cybtouch-v16.pdf#page=30) · [PDF 33](references/manuals/cybtouch-v16.pdf#page=33) · [PDF 38](references/manuals/cybtouch-v16.pdf#page=38) · [PDF 42](references/manuals/cybtouch-v16.pdf#page=42) · [PDF 60](references/manuals/cybtouch-v16.pdf#page=60) · [PDF 62](references/manuals/cybtouch-v16.pdf#page=62) · [PDF 63](references/manuals/cybtouch-v16.pdf#page=63) · [PDF 64](references/manuals/cybtouch-v16.pdf#page=64).

<a id="pb-gap-20"></a>

### PB-GAP-20 — Bộ tính — Góc–độ sâu, springback và Step/Expand

**Đợt:** D · **Loại:** Nghiên cứu · **Trạng thái:** Đã lập task.

**Phụ thuộc:** [PB-GAP-19](#pb-gap-19).

**Phạm vi:** So sánh mô hình hình học, bảng đo và mô hình phối hợp cho air bending, tiếp nối K02/K03. Bổ sung mô hình phân đoạn Step/Expand theo dữ liệu PB04, không mở ngầm khai triển cả part.

**Thực hiện:**

- [ ] Thu thập phương trình và miền áp dụng từ nguồn gốc, so sánh giả định/tool contact/material/springback.
- [ ] Chọn hoặc đề xuất mô hình có đủ bằng chứng, định nghĩa forward/inverse, nghiệm không tồn tại và giới hạn ngoại suy.
- [ ] Xác định mô hình Step/Expand, đầu vào/miền hợp lệ và đầu ra các bước con theo quy tắc C25, kiểm cấu trúc nhóm và hình học có nguồn thay cho số fixture.
- [ ] Lập bộ ca số học có kết quả tham chiếu độc lập, phân biệt kiểm công thức và dự đoán máy.
- [ ] Viết kế hoạch engine cụ thể theo mô hình được chọn, chưa lấy số fixture trong HTML làm oracle.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/research-air-bending-model.md`.
- Tạo `docs/plan-air-bending-engine.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Mô hình có nguồn, biến và miền rõ, giải được ca được hỗ trợ hoặc trả lỗi có lý do.
- [ ] Không dùng hệ số góc cố định hoặc default tooling để chứng minh springback của mọi vật liệu.
- [ ] Step/Expand có mô hình, oracle và giới hạn riêng khi được triển khai, không chỉ đổi số dòng hoặc trả kết quả mẫu.

**Đối chiếu:** G05 · [CT-NUM-001](ui-reference/screens/CT-NUM-001.md) · [CT-MAT-001](ui-reference/screens/CT-MAT-001.md) · [CT-ATTR-001](ui-reference/screens/CT-ATTR-001.md).

**Trang manual liên quan:** [PDF 30](references/manuals/cybtouch-v16.pdf#page=30) · [PDF 33](references/manuals/cybtouch-v16.pdf#page=33) · [PDF 34](references/manuals/cybtouch-v16.pdf#page=34) · [PDF 60](references/manuals/cybtouch-v16.pdf#page=60) · [PDF 62](references/manuals/cybtouch-v16.pdf#page=62).

<a id="pb-gap-21"></a>

### PB-GAP-21 — Bộ tính — Bù góc, hai phía và chiều dày

**Đợt:** D · **Loại:** Nghiên cứu · **Trạng thái:** Đã lập task.

**Phụ thuộc:** [PB-GAP-02](#pb-gap-02) · [PB-GAP-19](#pb-gap-19) · [PB-GAP-20](#pb-gap-20).

**Phạm vi:** Tiếp nối K04/K05 và các gate CR11/đo riêng hai phía, giữ Reset/Copy C27.

**Thực hiện:**

- [ ] Định nghĩa phép đo gắn bend/setup/revision và vị trí phôi, cách lấy bù từ góc đo theo model.
- [ ] Xác định replacement/increment semantics, Apply một lần, stale preview và Copy tính riêng theo đích.
- [ ] Nghiên cứu bù Y1/Y2, độ/mm và bảng chiều dày/springback với miền hiệu lực, không nội suy ngoài dữ liệu đã xác minh.
- [ ] Lập ca đúng dấu, đo chung/riêng, thiếu model, sai setup và giới hạn đồng bộ, tách mapping máy khỏi model công nghệ.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/research-angle-correction.md`.
- Tạo `docs/plan-correction-engine.md`.
- Tạo `docs/drafts/v0.1/PB08_DATA_SOURCES.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Phản hồi bù không còn phụ thuộc bảng 90°/92° mẫu, mỗi kết quả có model/data/version rõ.
- [ ] Giữ Reset/Copy đã chốt và không gọi bù chép là phép đo tại đích. Bù hai phía/chiều dày chỉ hợp lệ trong miền được kiểm chứng.

**Đối chiếu:** G05 · [CT-CORR-001](ui-reference/screens/CT-CORR-001.md) · [CT-MAT-001](ui-reference/screens/CT-MAT-001.md).

**Trang manual liên quan:** [PDF 16](references/manuals/cybtouch-v16.pdf#page=16) · [PDF 62](references/manuals/cybtouch-v16.pdf#page=62) · [PDF 63](references/manuals/cybtouch-v16.pdf#page=63) · [PDF 64](references/manuals/cybtouch-v16.pdf#page=64).

<a id="pb-gap-22"></a>

### PB-GAP-22 — Bộ tính — Lực, crowning và tra tải dụng cụ

**Đợt:** D · **Loại:** Nghiên cứu · **Trạng thái:** Đã lập task.

**Phụ thuộc:** [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-05](#pb-gap-05) · [PB-GAP-19](#pb-gap-19).

**Phạm vi:** Nghiên cứu riêng lực/crowning/curve và điều kiện dùng chúng, không mở ngầm bend allowance hoặc flange-X.

**Điều kiện mở:** Tính góc–độ sâu và bù thật là yêu cầu bản đầu đã chốt. Lực/crowning/khai triển được xét riêng theo dependency và scope, không tự nâng thành yêu cầu đã được duyệt.

**Thực hiện:**

- [ ] Xác định các đầu ra thực sự cần cho bản đầu và các dependency của angle-depth/capability.
- [ ] Thu thập phương trình/datasheet cho force, tải theo góc và crowning theo cấu hình máy, ghi đơn vị và miền.
- [ ] Tách giới hạn tool, dự đoán công nghệ và mapping actuator, lập ca đối chiếu độc lập khi đủ nguồn.
- [ ] Nếu chưa đủ bằng chứng, giữ field không có kết quả với lý do và ghi gate cụ thể thay cho 42 kN/0,2 mm mẫu.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/research-force-crowning-tool-load.md`.
- Tạo `docs/plan-force-crowning-engine.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có báo cáo mô hình, dữ liệu cần, miền và quyết định đầu ra nào được bật ở sản phẩm đầu.
- [ ] Không tuyên bố validated chỉ từ graph hoặc số fixture. Chỉ đầu ra được xác minh mới đưa vào engine thật.

**Đối chiếu:** G05, G04 · [CT-ATTR-001](ui-reference/screens/CT-ATTR-001.md) · [CT-DIE-001](ui-reference/screens/CT-DIE-001.md) · [CT-PUNCH-001](ui-reference/screens/CT-PUNCH-001.md).

**Trang manual liên quan:** [PDF 33](references/manuals/cybtouch-v16.pdf#page=33) · [PDF 34](references/manuals/cybtouch-v16.pdf#page=34) · [PDF 42](references/manuals/cybtouch-v16.pdf#page=42) · [PDF 43](references/manuals/cybtouch-v16.pdf#page=43) · [PDF 44](references/manuals/cybtouch-v16.pdf#page=44).

<a id="pb-gap-23"></a>

### PB-GAP-23 — Bộ tính — Bộ dữ liệu chuẩn và kiểm chứng độc lập

**Đợt:** D · **Loại:** Kiểm chứng · **Trạng thái:** Đã lập task.

**Phụ thuộc:** [PB-GAP-19](#pb-gap-19) · [PB-GAP-20](#pb-gap-20) · [PB-GAP-21](#pb-gap-21).

**Phạm vi:** Tiếp nối K06, kiểm chứng các mô hình được chọn trước tích hợp sản phẩm.

**Thực hiện:**

- [ ] Lập cases với nguồn, input/output/units/version, tách tập hiệu chuẩn và tập đối chiếu độc lập.
- [ ] Đề xuất tolerance theo mục tiêu sản phẩm và chất lượng dữ liệu, không tự coi ngưỡng tùy ý là đã duyệt.
- [ ] Kiểm số học, nghịch đảo, Step/Expand, biên miền, missing input, stale revision và quy ước dấu, báo sai số theo từng miền.
- [ ] Thực hiện kế hoạch engine chi tiết theo task 20/21 sau khi điều kiện đầu vào đã đủ và phạm vi triển khai được thống nhất, lưu kết quả tái lập.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/calculation-validation.md`.
- Tạo `docs/calculation-reference-cases.json`.
- Tạo `docs/plan-calculation-verification.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có kết quả đối chiếu độc lập, độ phủ miền và sai số, những miền chưa chứng minh vẫn gated.
- [ ] Phân biệt kiểm chứng số học/dữ liệu với kiểm chứng máy thật. Các model lực/crowning chỉ bổ sung khi task 22 đủ điều kiện.

**Đối chiếu:** G05 · [CT-NUM-001](ui-reference/screens/CT-NUM-001.md) · [CT-ATTR-001](ui-reference/screens/CT-ATTR-001.md) · [CT-CORR-001](ui-reference/screens/CT-CORR-001.md).

**Trang manual liên quan:** [PDF 30](references/manuals/cybtouch-v16.pdf#page=30) · [PDF 60](references/manuals/cybtouch-v16.pdf#page=60) · [PDF 62](references/manuals/cybtouch-v16.pdf#page=62) · [PDF 63](references/manuals/cybtouch-v16.pdf#page=63) · [PDF 64](references/manuals/cybtouch-v16.pdf#page=64).

<a id="pb-gap-24"></a>

### PB-GAP-24 — Chọn nền tảng HMI và lập implementation plan

**Đợt:** E · **Loại:** Lựa chọn nền tảng · **Trạng thái:** Đã lập task.

**Phụ thuộc:** [PB-GAP-18](#pb-gap-18) · [PB-GAP-19](#pb-gap-19).

**Phạm vi:** Đánh giá panel/runtime tương thích nhu cầu và tooling trước scaffold sản phẩm.

**Thực hiện:**

- [ ] Đọc HMI_CRITERIA và lựa chọn panel chuyên dụng đã có, không hỏi lại như chưa chọn.
- [ ] Kiểm tài liệu chính thức/current cho Việt/Anh, touch, storage, simulator, khả năng author bằng code và kết nối controller đúng version.
- [ ] So phương án và quyết định nền tảng cho phạm vi được giao, ghi phần cần người dùng quyết định bằng bằng chứng.
- [ ] Viết implementation plan với repo, file source, interface, lệnh build/test và phân rã task nhỏ theo runtime được chọn.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/hmi-platform-decision.md`.
- Tạo `docs/plan-product-integration.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có nền tảng và công cụ được xác nhận đủ yêu cầu trước khi tạo source app.
- [ ] Implementation plan có đường dẫn/lệnh cụ thể từ môi trường thật, không chọn framework chỉ vì draft dùng HTML.

**Đối chiếu:** G10 · [CT-NAV-001](ui-reference/screens/CT-NAV-001.md) · [CT-PREF-001](ui-reference/screens/CT-PREF-001.md) · [CT-RUN-001](ui-reference/screens/CT-RUN-001.md).

**Trang manual liên quan:** [PDF 10](references/manuals/cybtouch-v16.pdf#page=10) · [PDF 11](references/manuals/cybtouch-v16.pdf#page=11) · [PDF 14](references/manuals/cybtouch-v16.pdf#page=14) · [PDF 29](references/manuals/cybtouch-v16.pdf#page=29).

<a id="pb-gap-25"></a>

### PB-GAP-25 — Triển khai ứng dụng — Dữ liệu, điều hướng, lưu trữ

**Đợt:** E · **Loại:** Triển khai · **Trạng thái:** Đã lập task.

**Phụ thuộc:** [PB-GAP-18](#pb-gap-18) · [PB-GAP-24](#pb-gap-24).

**Phạm vi:** Tạo ứng dụng tích hợp theo implementation plan, nối các màn đã được duyệt trong scope bản đầu.

**Thực hiện:**

- [ ] Thực hiện các task nhỏ trong plan-product-integration, tạo model program/bend/material/tool, revision và snapshot.
- [ ] Triển khai shell/router/caller, shared input/dirty guard, role/capability, settings và storage theo thiết kế đã chốt.
- [ ] Triển khai giao dịch file và import theo subset đã chốt, gồm DXF khi được chọn, kiểm đơn vị/closed contour/định dạng không hỗ trợ và giữ bản gốc khi lỗi. Transfer và Backup dùng hợp đồng riêng.
- [ ] Tích hợp thư viện/file/service được chọn, kiểm giao dịch lỗi và khôi phục bằng dữ liệu offline.
- [ ] Chạy build và kiểm tra các thay đổi có tác động, so native UI với baseline được registry chọn.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/product-integration-results.md`.
- Source ứng dụng và tests tại các đường dẫn chính xác được task 24 quyết định trong docs/plan-product-integration.md.

**Điều kiện hoàn tất phần việc:**

- [ ] Luồng thật giữ dữ liệu qua đóng/mở lại, chọn/đổi tool/material không làm sai snapshot hoặc revision.
- [ ] Các route không còn là trang receipt hoặc bản subset bị trình bày như sản phẩm hoàn chỉnh.

**Đối chiếu:** G10, G03 · [CT-NAV-001](ui-reference/screens/CT-NAV-001.md) · [CT-INPUT-001](ui-reference/screens/CT-INPUT-001.md) · [CT-PREF-001](ui-reference/screens/CT-PREF-001.md) · [CT-FILES-001](ui-reference/screens/CT-FILES-001.md) · [CT-PARTS-001](ui-reference/screens/CT-PARTS-001.md) · [CT-MAT-001](ui-reference/screens/CT-MAT-001.md) · [CT-PUNCH-001](ui-reference/screens/CT-PUNCH-001.md) · [CT-DIE-001](ui-reference/screens/CT-DIE-001.md).

**Trang manual liên quan:** [PDF 10](references/manuals/cybtouch-v16.pdf#page=10) · [PDF 11](references/manuals/cybtouch-v16.pdf#page=11) · [PDF 29](references/manuals/cybtouch-v16.pdf#page=29) · [PDF 65](references/manuals/cybtouch-v16.pdf#page=65) · [PDF 66](references/manuals/cybtouch-v16.pdf#page=66) · [PDF 67](references/manuals/cybtouch-v16.pdf#page=67) · [PDF 68](references/manuals/cybtouch-v16.pdf#page=68) · [PDF 69](references/manuals/cybtouch-v16.pdf#page=69).

<a id="pb-gap-26"></a>

### PB-GAP-26 — Tích hợp bộ tính, Corrections, sự kiện và chu trình mô phỏng

**Đợt:** E · **Loại:** Triển khai · **Trạng thái:** Đã lập task.

**Phụ thuộc:** [PB-GAP-23](#pb-gap-23) · [PB-GAP-25](#pb-gap-25).

**Phạm vi:** Nối model được kiểm chứng vào ứng dụng, giữ chu trình motion ở mô phỏng.

**Thực hiện:**

- [ ] Nối required inputs/model revision vào request/result và invalidation, loại bảng trả lời cố định khỏi đường tính thật.
- [ ] Tích hợp PB08 preview/Apply/Reset/Copy theo bend ID và data version, kiểm đúng dấu và không Apply lặp.
- [ ] Nối Messages/Logs/Statistics với event chung, lifecycle ACK/clear/reset và lưu trữ theo policy đã chốt.
- [ ] Triển khai state machine chu trình mô phỏng với StopRequested/Stopped, mất dữ liệu và lỗi, không phát lệnh controller.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/calculation-integration-results.md`.
- Tạo `docs/simulation-integration-results.md`.
- Source và tests theo docs/plan-product-integration.md.

**Điều kiện hoàn tất phần việc:**

- [ ] Có thể tạo part, tính thật trong miền hỗ trợ, nhập góc đo, áp/reset/copy bù rồi lưu/mở lại với provenance còn đủ.
- [ ] Kết quả công nghệ thật và feedback motion mô phỏng được phân biệt, thiếu engine không trả số fixture như kết quả hợp lệ.

**Đối chiếu:** G10, G05, G08 · [CT-NUM-001](ui-reference/screens/CT-NUM-001.md) · [CT-ATTR-001](ui-reference/screens/CT-ATTR-001.md) · [CT-CORR-001](ui-reference/screens/CT-CORR-001.md) · [CT-RUN-001](ui-reference/screens/CT-RUN-001.md) · [CT-ALARM-001](ui-reference/screens/CT-ALARM-001.md) · [CT-STATUS-001](ui-reference/screens/CT-STATUS-001.md).

**Trang manual liên quan:** [PDF 13](references/manuals/cybtouch-v16.pdf#page=13) · [PDF 29](references/manuals/cybtouch-v16.pdf#page=29) · [PDF 33](references/manuals/cybtouch-v16.pdf#page=33) · [PDF 36](references/manuals/cybtouch-v16.pdf#page=36) · [PDF 61](references/manuals/cybtouch-v16.pdf#page=61) · [PDF 62](references/manuals/cybtouch-v16.pdf#page=62) · [PDF 63](references/manuals/cybtouch-v16.pdf#page=63) · [PDF 64](references/manuals/cybtouch-v16.pdf#page=64).

<a id="pb-gap-27"></a>

### PB-GAP-27 — Nghiệm thu sản phẩm offline và hồi quy toàn luồng

**Đợt:** E · **Loại:** Kiểm chứng · **Trạng thái:** Đã lập task.

**Phụ thuộc:** [PB-GAP-25](#pb-gap-25) · [PB-GAP-26](#pb-gap-26).

**Phạm vi:** Chạy 60 ca gốc được hòa giải với baseline hiện hành và các ca bổ sung của task 18.

**Thực hiện:**

- [ ] Đối chiếu từng ca cũ với quyết định C12–C28 và delta mới, không dùng tài liệu C01–C12 để ghi đè rule hiện hành.
- [ ] Chạy các ca trên app thật cho VI/EN, hai profile dầm, storage, shared input, bộ tính và xử lý lỗi.
- [ ] So ảnh đúng viewport, kiểm phóng/thu cửa sổ phù hợp runtime, restart/persistence và dữ liệu invalid/stale.
- [ ] Ghi PASS/FAIL/NOT_RUN kèm bằng chứng và lỗi còn lại, sửa lỗi thuộc scope rồi chạy lại ca bị ảnh hưởng.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/product-acceptance-results.md`.
- Tạo `docs/product-acceptance-results.json`.
- Tạo `docs/drafts/v0.1/MANUAL_GAP_ACCEPTANCE.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Không còn dùng kết quả kiểm draft để thay product acceptance, mỗi ca có kết quả tái lập.
- [ ] Chỉ các phần đã thực sự kiểm có thể được công bố đạt, kiểm máy thật tiếp tục là phạm vi riêng.

**Đối chiếu:** G10 · [CT-NAV-001](ui-reference/screens/CT-NAV-001.md) · [CT-NUM-001](ui-reference/screens/CT-NUM-001.md) · [CT-ATTR-001](ui-reference/screens/CT-ATTR-001.md) · [CT-CORR-001](ui-reference/screens/CT-CORR-001.md) · [CT-RUN-001](ui-reference/screens/CT-RUN-001.md) · [CT-PARTS-001](ui-reference/screens/CT-PARTS-001.md) · [CT-ALARM-001](ui-reference/screens/CT-ALARM-001.md).

**Trang manual liên quan:** [PDF 10](references/manuals/cybtouch-v16.pdf#page=10) · [PDF 11](references/manuals/cybtouch-v16.pdf#page=11) · [PDF 29](references/manuals/cybtouch-v16.pdf#page=29) · [PDF 33](references/manuals/cybtouch-v16.pdf#page=33) · [PDF 61](references/manuals/cybtouch-v16.pdf#page=61) · [PDF 62](references/manuals/cybtouch-v16.pdf#page=62) · [PDF 63](references/manuals/cybtouch-v16.pdf#page=63) · [PDF 65](references/manuals/cybtouch-v16.pdf#page=65) · [PDF 66](references/manuals/cybtouch-v16.pdf#page=66).

<a id="pb-gap-28"></a>

### PB-GAP-28 — Hợp đồng controller, capability và feedback — offline

**Đợt:** E · **Loại:** Nghiên cứu · **Trạng thái:** Đã lập task.

**Phụ thuộc:** [PB-GAP-09](#pb-gap-09) · [PB-GAP-10](#pb-gap-10) · [PB-GAP-17](#pb-gap-17) · [PB-GAP-19](#pb-gap-19) · [PB-GAP-24](#pb-gap-24).

**Phạm vi:** Khảo sát primitive và mapping theo nguồn controller được phép của project, chuẩn bị adapter offline.

**Điều kiện mở:** Task khảo sát/offline riêng, không thuộc nghiệm thu UI hoặc quyền phát lệnh motion. Không đọc thư mục reference bị AGENTS.md loại trừ.

**Thực hiện:**

- [ ] Đọc hồ sơ controller hiện có được project cho phép, xác minh version/đơn vị/coordinate/axis map và input/output ownership.
- [ ] Lập hợp đồng command/ACK/feedback, timeout/disconnect/Stop, homing/index và cycle phase cùng capability profile.
- [ ] Dùng fake transport/log-only để kiểm protocol contract khi có tài liệu đủ, không chạy vendor sample hoặc tác động I/O máy.
- [ ] Liên kết mapping sự kiện và capability với PB09/PB10/PB12/Parameters, ghi các mục cần dữ liệu thực.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/controller-interface-contract.md`.
- Tạo `docs/controller-capability-matrix.md`.
- Tạo `docs/plan-controller-offline-adapter.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Mỗi giá trị/lệnh có nguồn và trạng thái mapping, không suy register/API từ ảnh.
- [ ] Có lỗi/timeout/feedback rõ trong offline adapter. Không thay quyền vận hành máy hoặc P13.

**Đối chiếu:** G07, G10, G08 · [CT-STATUS-001](ui-reference/screens/CT-STATUS-001.md) · [CT-MANUAL-001](ui-reference/screens/CT-MANUAL-001.md) · [CT-RUN-001](ui-reference/screens/CT-RUN-001.md) · [CT-ALARM-001](ui-reference/screens/CT-ALARM-001.md).

**Trang manual liên quan:** [PDF 13](references/manuals/cybtouch-v16.pdf#page=13) · [PDF 17](references/manuals/cybtouch-v16.pdf#page=17) · [PDF 22](references/manuals/cybtouch-v16.pdf#page=22) · [PDF 29](references/manuals/cybtouch-v16.pdf#page=29) · [PDF 61](references/manuals/cybtouch-v16.pdf#page=61) · [PDF 90](references/manuals/cybtouch-v16.pdf#page=90) · [PDF 91](references/manuals/cybtouch-v16.pdf#page=91) · [PDF 92](references/manuals/cybtouch-v16.pdf#page=92) · [PDF 93](references/manuals/cybtouch-v16.pdf#page=93) · [PDF 94](references/manuals/cybtouch-v16.pdf#page=94) · [PDF 95](references/manuals/cybtouch-v16.pdf#page=95).

<a id="pb-gap-29"></a>

### PB-GAP-29 — Profile 2D — TouchProfile, L-Alpha, U-W, sections

**Đợt:** F · **Loại:** Nhánh mở rộng · **Trạng thái:** Để sau / cần chọn capability.

**Phụ thuộc:** [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-18](#pb-gap-18).

**Phạm vi:** Nhánh đồ họa đã để sau, cần dossier và mô hình hình học riêng.

**Điều kiện mở:** ĐỂ SAU, chỉ mở khi người dùng chọn nhánh đồ họa.

**Thực hiện:**

- [ ] Lập thao tác sketch/table/sections, đơn vị và mô hình contour/profile có nguồn.
- [ ] Thiết kế nhập/sửa/hủy/validation và chuyển Numerical ↔ Graphical với dữ liệu lưu rõ.
- [ ] Lập plan hình học, native VI/EN và ca nghiệm thu cho từng phương thức.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/drafts/v0.1/PROFILE_2D_REVIEW.md`.
- Tạo `docs/plan-profile-2d.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có workflow đầy đủ và dữ liệu hình học thật khi triển khai, không dùng sơ đồ PB03 để thay editor profile.

**Đối chiếu:** G09 · [CT-PROFILE-001](ui-reference/screens/CT-PROFILE-001.md).

**Trang manual liên quan:** [PDF 46](references/manuals/cybtouch-v16.pdf#page=46) · [PDF 47](references/manuals/cybtouch-v16.pdf#page=47) · [PDF 48](references/manuals/cybtouch-v16.pdf#page=48) · [PDF 49](references/manuals/cybtouch-v16.pdf#page=49) · [PDF 50](references/manuals/cybtouch-v16.pdf#page=50).

<a id="pb-gap-30"></a>

### PB-GAP-30 — Sequence / Simulation Criteria / Bend 2D / collision

**Đợt:** F · **Loại:** Nhánh mở rộng · **Trạng thái:** Để sau / cần chọn capability.

**Phụ thuộc:** [PB-GAP-29](#pb-gap-29).

**Phạm vi:** Thứ tự chấn thủ công/tự động, criteria, hướng đặt phôi/cữ và collision.

**Điều kiện mở:** ĐỂ SAU theo nhánh đồ họa.

**Thực hiện:**

- [ ] Đặc tả lựa chọn thứ tự, criteria, chi tiết/hủy lời giải và trạng thái không có lời giải.
- [ ] Lập mô hình hình học/collision và thuật toán solver với nguồn và miền phù hợp.
- [ ] Dựng viewer và test oracle hình học, tách thông báo PB12 khỏi workflow solver.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/drafts/v0.1/SEQUENCE_BEND2D_REVIEW.md`.
- Tạo `docs/plan-sequence-collision.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có solver/kiểm hình học độc lập khi triển khai và kết quả giải thích được, schematic hoặc popup không được xem là đã có chức năng.

**Đối chiếu:** G09 · [CT-SEQUENCE-001](ui-reference/screens/CT-SEQUENCE-001.md) · [CT-BEND2D-001](ui-reference/screens/CT-BEND2D-001.md).

**Trang manual liên quan:** [PDF 51](references/manuals/cybtouch-v16.pdf#page=51) · [PDF 52](references/manuals/cybtouch-v16.pdf#page=52) · [PDF 53](references/manuals/cybtouch-v16.pdf#page=53) · [PDF 54](references/manuals/cybtouch-v16.pdf#page=54) · [PDF 55](references/manuals/cybtouch-v16.pdf#page=55) · [PDF 56](references/manuals/cybtouch-v16.pdf#page=56) · [PDF 58](references/manuals/cybtouch-v16.pdf#page=58) · [PDF 59](references/manuals/cybtouch-v16.pdf#page=59).

<a id="pb-gap-31"></a>

### PB-GAP-31 — Group — Chuỗi chương trình

**Đợt:** F · **Loại:** Nhánh mở rộng · **Trạng thái:** Để sau / cần chọn capability.

**Phụ thuộc:** [PB-GAP-11](#pb-gap-11) · [PB-GAP-18](#pb-gap-18).

**Phạm vi:** Group part có sẵn để đưa vào Batch, tách nhóm Step/prebend.

**Điều kiện mở:** ĐỂ SAU, không tự bật mục Group mờ.

**Thực hiện:**

- [ ] Thiết kế tạo/sắp thứ tự/thêm/xóa part, tên trùng, lưu/mở và reference revision.
- [ ] Định nghĩa lỗi part bị sửa/xóa và chuyển sang Batch, Group tự nó không chạy.
- [ ] Dựng mẫu và acceptance dữ liệu xuyên Save/Load.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/drafts/v0.1/GROUP_REVIEW.md`.
- Tạo `docs/plan-group.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Group có workflow và dữ liệu lưu riêng, không tái dùng nhầm Step group trong PB04.

**Đối chiếu:** G09 · [CT-GROUP-001](ui-reference/screens/CT-GROUP-001.md) · [CT-PARTS-001](ui-reference/screens/CT-PARTS-001.md).

**Trang manual liên quan:** [PDF 65](references/manuals/cybtouch-v16.pdf#page=65) · [PDF 70](references/manuals/cybtouch-v16.pdf#page=70).

<a id="pb-gap-32"></a>

### PB-GAP-32 — Batch — Số lượng, ngắt và tiếp tục

**Đợt:** F · **Loại:** Nhánh mở rộng · **Trạng thái:** Để sau / cần chọn capability.

**Phụ thuộc:** [PB-GAP-15](#pb-gap-15) · [PB-GAP-26](#pb-gap-26) · [PB-GAP-31](#pb-gap-31).

**Phạm vi:** Chạy danh sách part/group trong mô phỏng, chính sách tiến độ và phục hồi.

**Điều kiện mở:** ĐỂ SAU, không tự bật mục Batch mờ.

**Thực hiện:**

- [ ] Thiết kế tạo/lưu batch, số lượng và thứ tự, start/interrupt/resume/quit với dirty/reference guard.
- [ ] Định nghĩa counter/progress, restart/recovery và liên hệ Statistics.
- [ ] Kiểm lifecycle popup và queue PB12 với timer riêng Batch, không thay bằng popup đơn lẻ.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/drafts/v0.1/BATCH_REVIEW.md`.
- Tạo `docs/plan-batch.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có workflow dữ liệu và progress thật khi triển khai, interrupt/resume không lặp hoặc bỏ mất sản lượng.

**Đối chiếu:** G09 · [CT-BATCH-001](ui-reference/screens/CT-BATCH-001.md) · [CT-PARTS-001](ui-reference/screens/CT-PARTS-001.md) · [CT-RUN-001](ui-reference/screens/CT-RUN-001.md) · [CT-ALARM-001](ui-reference/screens/CT-ALARM-001.md).

**Trang manual liên quan:** [PDF 71](references/manuals/cybtouch-v16.pdf#page=71) · [PDF 72](references/manuals/cybtouch-v16.pdf#page=72).

<a id="pb-gap-33"></a>

### PB-GAP-33 — Stations / Advanced tools

**Đợt:** F · **Loại:** Nhánh mở rộng · **Trạng thái:** Để sau / cần chọn capability.

**Phụ thuộc:** [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-29](#pb-gap-29).

**Phạm vi:** Nhiều cặp dao/cối, vị trí và chiều dài, tính năng VisiTouch phụ thuộc cấu hình.

**Điều kiện mở:** ĐỂ SAU, cần chọn capability station.

**Thực hiện:**

- [ ] Định nghĩa station ID, tool pairs, vị trí/chiều dài và assignment theo bend.
- [ ] Thiết kế thay tool/reference, kiểm giao nhau/không đủ chiều dài và lỗi dữ liệu.
- [ ] Lập dossier và plan mô hình station, kiểm geometry trước tích hợp sequence.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/drafts/v0.1/STATIONS_REVIEW.md`.
- Tạo `docs/plan-stations.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Quản lý nhiều station có dữ liệu/kiểm tra riêng, cột Trạm trống trong List không được tính là đã có.

**Đối chiếu:** G09 · [CT-STATION-001](ui-reference/screens/CT-STATION-001.md) · [CT-BENDLIST-001](ui-reference/screens/CT-BENDLIST-001.md) · [CT-PUNCH-001](ui-reference/screens/CT-PUNCH-001.md) · [CT-DIE-001](ui-reference/screens/CT-DIE-001.md).

**Trang manual liên quan:** [PDF 73](references/manuals/cybtouch-v16.pdf#page=73) · [PDF 74](references/manuals/cybtouch-v16.pdf#page=74).

<a id="pb-gap-34"></a>

### PB-GAP-34 — MPG / Teach / Bend No Axis

**Đợt:** F · **Loại:** Nhánh mở rộng · **Trạng thái:** Để sau / cần chọn capability.

**Phụ thuộc:** [PB-GAP-09](#pb-gap-09) · [PB-GAP-10](#pb-gap-10) · [PB-GAP-28](#pb-gap-28).

**Phạm vi:** Workflow tay quay/teach và rotary switch theo capability, khác bổ sung hình No Axis ở task 10.

**Điều kiện mở:** ĐỂ SAU, cần phần cứng MPG/OEM phù hợp.

**Thực hiện:**

- [ ] Xác minh chọn trục, step/scale/direction, teach/apply/cancel và điều kiện No Axis.
- [ ] Định nghĩa ownership, input feedback, giới hạn/trạng thái mất thiết bị và ưu tiên Stop.
- [ ] Dựng mô phỏng và lập plan adapter theo thiết bị thực được chọn.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/drafts/v0.1/MPG_TEACH_REVIEW.md`.
- Tạo `docs/plan-mpg-teach.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có workflow/capability rõ và offline tests, UI No Axis không tự trở thành điều khiển MPG.

**Đối chiếu:** G09 · [CT-HANDWHEEL-001](ui-reference/screens/CT-HANDWHEEL-001.md) · [CT-MANUAL-001](ui-reference/screens/CT-MANUAL-001.md).

**Trang manual liên quan:** [PDF 81](references/manuals/cybtouch-v16.pdf#page=81) · [PDF 82](references/manuals/cybtouch-v16.pdf#page=82) · [PDF 83](references/manuals/cybtouch-v16.pdf#page=83) · [PDF 84](references/manuals/cybtouch-v16.pdf#page=84) · [PDF 85](references/manuals/cybtouch-v16.pdf#page=85).

<a id="pb-gap-35"></a>

### PB-GAP-35 — Slanted bend — Hai X độc lập

**Đợt:** F · **Loại:** Nhánh mở rộng · **Trạng thái:** Để sau / cần chọn capability.

**Phụ thuộc:** [PB-GAP-19](#pb-gap-19) · [PB-GAP-28](#pb-gap-28).

**Phạm vi:** Template A-B-C và hai ngón cữ X motorized độc lập.

**Điều kiện mở:** ĐỂ SAU, cấu hình đích hiện tại không có hai X motorized độc lập.

**Thực hiện:**

- [ ] Kiểm cấu hình máy, nguồn hình học và dấu/đơn vị A-B-C/X1-X2.
- [ ] Thiết kế nhập, tính/ngoài miền, preview và giới hạn hành trình/va chạm.
- [ ] Lập plan solver và bộ ca độc lập trước adapter.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/drafts/v0.1/SLANTED_BEND_REVIEW.md`.
- Tạo `docs/plan-slanted-bend.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có cấu hình hai X và mô hình đã xác minh nếu mở chức năng, không ánh xạ lên X/R/Z1/Z2 hiện hành.

**Đối chiếu:** G09 · [CT-SLANT-001](ui-reference/screens/CT-SLANT-001.md).

**Trang manual liên quan:** [PDF 86](references/manuals/cybtouch-v16.pdf#page=86) · [PDF 87](references/manuals/cybtouch-v16.pdf#page=87).

<a id="pb-gap-36"></a>

### PB-GAP-36 — Bending aids A/H và sheet support

**Đợt:** F · **Loại:** Nhánh mở rộng · **Trạng thái:** Để sau / cần chọn capability.

**Phụ thuộc:** [PB-GAP-28](#pb-gap-28) · [PB-GAP-30](#pb-gap-30).

**Phạm vi:** Thiết bị đỡ/nâng phôi và trục phụ.

**Điều kiện mở:** ĐỂ SAU, cần chọn cơ cấu và capability.

**Thực hiện:**

- [ ] Xác định cơ khí, kinematics, workspace và capability từ nguồn được phép.
- [ ] Thiết kế sync/manual/automatic, trạng thái lỗi và giao diện dữ liệu với chu trình.
- [ ] Lập plan mô phỏng/kiểm kinematics riêng trước bất kỳ tích hợp máy.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/drafts/v0.1/BENDING_AIDS_REVIEW.md`.
- Tạo `docs/plan-bending-aids.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có mô hình và cấu hình cơ khí cụ thể, không thêm trục phụ vào profile hiện hành qua ảnh nguồn.

**Đối chiếu:** G09 · [CT-AIDS-001](ui-reference/screens/CT-AIDS-001.md).

**Trang manual liên quan:** [PDF 75](references/manuals/cybtouch-v16.pdf#page=75) · [PDF 76](references/manuals/cybtouch-v16.pdf#page=76) · [PDF 77](references/manuals/cybtouch-v16.pdf#page=77) · [PDF 78](references/manuals/cybtouch-v16.pdf#page=78) · [PDF 79](references/manuals/cybtouch-v16.pdf#page=79) · [PDF 80](references/manuals/cybtouch-v16.pdf#page=80).

<a id="pb-gap-37"></a>

### PB-GAP-37 — Trace / Beam trace / Scope recorder

**Đợt:** F · **Loại:** Nhánh mở rộng · **Trạng thái:** Để sau / cần chọn capability.

**Phụ thuộc:** [PB-GAP-09](#pb-gap-09) · [PB-GAP-24](#pb-gap-24) · [PB-GAP-28](#pb-gap-28).

**Phạm vi:** Bổ sung nhánh Trace đã để sau và thiết lập liên quan.

**Điều kiện mở:** ĐỂ SAU, recorder phải có nguồn và capability.

**Thực hiện:**

- [ ] Định nghĩa channel/unit/timestamp/sample rate, trigger/capture/stop và nguồn buffer.
- [ ] Thiết kế biểu đồ/zoom/cursor/export/retention cùng mất dữ liệu/không có channel.
- [ ] Lập plan recorder và kiểm offline với tín hiệu có oracle thời gian.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/drafts/v0.1/TRACE_REVIEW.md`.
- Tạo `docs/plan-trace-recorder.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Trace có dữ liệu và recorder thật khi triển khai, không chỉ có nút mờ hoặc ảnh đồ thị tĩnh.

**Đối chiếu:** G07 · [CT-STATUS-001](ui-reference/screens/CT-STATUS-001.md) · [CT-PREF-001](ui-reference/screens/CT-PREF-001.md).

**Trang manual liên quan:** [PDF 13](references/manuals/cybtouch-v16.pdf#page=13) · [PDF 17](references/manuals/cybtouch-v16.pdf#page=17).

<a id="pb-gap-38"></a>

### PB-GAP-38 — CAM / 3D viewer và ảnh theo bend

**Đợt:** F · **Loại:** Nhánh mở rộng · **Trạng thái:** Để sau / cần chọn capability.

**Phụ thuộc:** [PB-GAP-29](#pb-gap-29) · [PB-GAP-30](#pb-gap-30).

**Phạm vi:** Phân biệt mô hình 3D tương tác, ảnh CAM và định dạng/plugin được hỗ trợ.

**Điều kiện mở:** ĐỂ SAU, phụ thuộc lựa chọn CAM/plugin.

**Thực hiện:**

- [ ] Xác minh format/plugin/version/license theo nguồn chính thức khi mở task.
- [ ] Thiết kế import, liên kết bend, tương tác/ảnh, lỗi dữ liệu và giới hạn hỗ trợ.
- [ ] Lập plan viewer với sample có nguồn và kiểm correspondence từng bend.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/drafts/v0.1/CAM_3D_REVIEW.md`.
- Tạo `docs/plan-cam-3d.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Kết quả hiển thị có provenance/format/miền rõ, ảnh cố định không được gọi là 3D solver.

**Đối chiếu:** G09 · [CT-VIEW3D-001](ui-reference/screens/CT-VIEW3D-001.md).

**Trang manual liên quan:** [PDF 88](references/manuals/cybtouch-v16.pdf#page=88) · [PDF 89](references/manuals/cybtouch-v16.pdf#page=89).

<a id="pb-gap-39"></a>

### PB-GAP-39 — Manual mở rộng — Y1/Y2 độc lập và capability phụ

**Đợt:** F · **Loại:** Nhánh mở rộng · **Trạng thái:** Để sau / cần chọn capability.

**Phụ thuộc:** [PB-GAP-09](#pb-gap-09) · [PB-GAP-28](#pb-gap-28).

**Phạm vi:** Xem xét quyền jog riêng hai phía, clamp/force/crowning theo capability mới.

**Điều kiện mở:** ĐỂ SAU, P13 vẫn là phương án active cho bản đầu.

**Thực hiện:**

- [ ] Đọc lại P13, chỉ đề xuất thay đổi mới khi có yêu cầu capability rõ.
- [ ] Đặc tả liên động/ownership/giữ-nhả/giới hạn và feedback cho từng chế độ riêng.
- [ ] Dựng mô phỏng và review delta, lập plan kiểm riêng trước adapter máy.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/drafts/v0.1/MANUAL_EXTENDED_REVIEW.md`.
- Tạo `docs/plan-manual-extended.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có lựa chọn rõ cho capability mới và evidence phù hợp, không vô hiệu quyết định dầm theo nhóm đã duyệt.

**Đối chiếu:** G07 · [CT-MANUAL-001](ui-reference/screens/CT-MANUAL-001.md) · [CT-RUN-001](ui-reference/screens/CT-RUN-001.md).

**Trang manual liên quan:** [PDF 22](references/manuals/cybtouch-v16.pdf#page=22).

<a id="pb-gap-40"></a>

### PB-GAP-40 — Hemming / Bottoming / multi-die output

**Đợt:** F · **Loại:** Nhánh mở rộng · **Trạng thái:** Để sau / cần chọn capability.

**Phụ thuộc:** [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-08](#pb-gap-08) · [PB-GAP-19](#pb-gap-19) · [PB-GAP-22](#pb-gap-22) · [PB-GAP-28](#pb-gap-28).

**Phạm vi:** Công nghệ đặc biệt, bảng hemming, closure/tool limits và output nhiều cối.

**Điều kiện mở:** ĐỂ SAU, air bending vẫn là scope bộ tính đầu.

**Thực hiện:**

- [ ] Lập đặc tả công nghệ/tool/capability riêng, phân biệt fixture Offset PP và chu trình sản phẩm.
- [ ] Nghiên cứu model/giới hạn/clearance và điều kiện chuyển chế độ, mapping I/O chưa có phải giữ gate.
- [ ] Dựng UI/data/acceptance riêng và plan engine/chu trình, kiểm các chuyển mode không còn hợp lệ.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/drafts/v0.1/SPECIAL_BENDING_REVIEW.md`.
- Tạo `docs/plan-special-bending.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Có mô hình và capability cụ thể trước khi bật, không dùng air-bending model hoặc fixture để chứng minh bottoming/hemming.

**Đối chiếu:** G09, G04 · [CT-ATTR-001](ui-reference/screens/CT-ATTR-001.md) · [CT-PUNCH-001](ui-reference/screens/CT-PUNCH-001.md) · [CT-DIE-001](ui-reference/screens/CT-DIE-001.md).

**Trang manual liên quan:** [PDF 34](references/manuals/cybtouch-v16.pdf#page=34) · [PDF 35](references/manuals/cybtouch-v16.pdf#page=35) · [PDF 36](references/manuals/cybtouch-v16.pdf#page=36) · [PDF 37](references/manuals/cybtouch-v16.pdf#page=37) · [PDF 41](references/manuals/cybtouch-v16.pdf#page=41) · [PDF 44](references/manuals/cybtouch-v16.pdf#page=44) · [PDF 45](references/manuals/cybtouch-v16.pdf#page=45).

<a id="pb-gap-41"></a>

### PB-GAP-41 — Rà soát lại độ phủ manual và đóng từng khoảng thiếu

**Đợt:** G · **Loại:** Rà soát · **Trạng thái:** Đã lập task.

**Phụ thuộc:** [PB-GAP-18](#pb-gap-18) · [PB-GAP-23](#pb-gap-23) · [PB-GAP-27](#pb-gap-27).

**Phạm vi:** Cập nhật kết luận theo baseline mới và kết quả thật, giữ baseline audit 09/11 làm lịch sử.

**Điều kiện mở:** Chạy sau mốc Numerical đầu và lặp lại sau các extension được chọn, không cần chờ các option không áp dụng.

**Thực hiện:**

- [ ] Rà đủ 30 nhóm nguồn và từng gap G01–G10, liên kết task/screen/action/kết quả test mới.
- [ ] Với task 29–40, ghi đã triển khai/chưa làm/không áp dụng/chưa đủ nguồn theo capability và quyết định thực tế.
- [ ] So lại ảnh native và function/data/navigation của scope mới, kiểm registry bằng verifier.
- [ ] Xuất audit kế tiếp với phạm vi rõ, không sửa số liệu/hash của audit cũ để hợp thức hóa tiến độ.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/manual-gap-closure.md`.
- Tạo `docs/manual-gap-closure.json`.

**Điều kiện hoàn tất phần việc:**

- [ ] Mỗi gap có bằng chứng đóng hoặc lý do còn mở, không dùng số trang đã duyệt hay số task DONE làm phần trăm tương đương OEM.
- [ ] Chỉ tuyên bố đầy đủ trong scope đã thực sự đóng; các nhánh chưa mở tiếp tục được công bố.

**Đối chiếu:** G01, G02, G03, G04, G05, G06, G07, G08, G09, G10 · [CT-NAV-001](ui-reference/screens/CT-NAV-001.md) · [CT-INPUT-001](ui-reference/screens/CT-INPUT-001.md) · [CT-STATUS-001](ui-reference/screens/CT-STATUS-001.md) · [CT-PREF-001](ui-reference/screens/CT-PREF-001.md) · [CT-MAT-001](ui-reference/screens/CT-MAT-001.md) · [CT-MANUAL-001](ui-reference/screens/CT-MANUAL-001.md) · [CT-SERVICE-001](ui-reference/screens/CT-SERVICE-001.md) · [CT-TRANSFER-001](ui-reference/screens/CT-TRANSFER-001.md) · [CT-STATS-001](ui-reference/screens/CT-STATS-001.md) · [CT-BACKUP-001](ui-reference/screens/CT-BACKUP-001.md) · [CT-NUM-001](ui-reference/screens/CT-NUM-001.md) · [CT-ATTR-001](ui-reference/screens/CT-ATTR-001.md) · [CT-PUNCH-001](ui-reference/screens/CT-PUNCH-001.md) · [CT-DIE-001](ui-reference/screens/CT-DIE-001.md) · [CT-PROFILE-001](ui-reference/screens/CT-PROFILE-001.md) · [CT-SEQUENCE-001](ui-reference/screens/CT-SEQUENCE-001.md) · [CT-BEND2D-001](ui-reference/screens/CT-BEND2D-001.md) · [CT-BENDLIST-001](ui-reference/screens/CT-BENDLIST-001.md) · [CT-RUN-001](ui-reference/screens/CT-RUN-001.md) · [CT-CORR-001](ui-reference/screens/CT-CORR-001.md) · [CT-PARTS-001](ui-reference/screens/CT-PARTS-001.md) · [CT-FILES-001](ui-reference/screens/CT-FILES-001.md) · [CT-GROUP-001](ui-reference/screens/CT-GROUP-001.md) · [CT-BATCH-001](ui-reference/screens/CT-BATCH-001.md) · [CT-STATION-001](ui-reference/screens/CT-STATION-001.md) · [CT-AIDS-001](ui-reference/screens/CT-AIDS-001.md) · [CT-HANDWHEEL-001](ui-reference/screens/CT-HANDWHEEL-001.md) · [CT-SLANT-001](ui-reference/screens/CT-SLANT-001.md) · [CT-VIEW3D-001](ui-reference/screens/CT-VIEW3D-001.md) · [CT-ALARM-001](ui-reference/screens/CT-ALARM-001.md).

**Trang manual liên quan:** [PDF 10](references/manuals/cybtouch-v16.pdf#page=10) · [PDF 11](references/manuals/cybtouch-v16.pdf#page=11) · [PDF 13](references/manuals/cybtouch-v16.pdf#page=13) · [PDF 14](references/manuals/cybtouch-v16.pdf#page=14) · [PDF 15](references/manuals/cybtouch-v16.pdf#page=15) · [PDF 16](references/manuals/cybtouch-v16.pdf#page=16) · [PDF 17](references/manuals/cybtouch-v16.pdf#page=17) · [PDF 18](references/manuals/cybtouch-v16.pdf#page=18) · [PDF 19](references/manuals/cybtouch-v16.pdf#page=19) · [PDF 20](references/manuals/cybtouch-v16.pdf#page=20) · [PDF 21](references/manuals/cybtouch-v16.pdf#page=21) · [PDF 22](references/manuals/cybtouch-v16.pdf#page=22) · [PDF 23](references/manuals/cybtouch-v16.pdf#page=23) · [PDF 24](references/manuals/cybtouch-v16.pdf#page=24) · [PDF 25](references/manuals/cybtouch-v16.pdf#page=25) · [PDF 26](references/manuals/cybtouch-v16.pdf#page=26) · [PDF 27](references/manuals/cybtouch-v16.pdf#page=27) · [PDF 28](references/manuals/cybtouch-v16.pdf#page=28) · [PDF 29](references/manuals/cybtouch-v16.pdf#page=29) · [PDF 30](references/manuals/cybtouch-v16.pdf#page=30) · [PDF 31](references/manuals/cybtouch-v16.pdf#page=31) · [PDF 32](references/manuals/cybtouch-v16.pdf#page=32) · [PDF 33](references/manuals/cybtouch-v16.pdf#page=33) · [PDF 34](references/manuals/cybtouch-v16.pdf#page=34) · [PDF 35](references/manuals/cybtouch-v16.pdf#page=35) · [PDF 36](references/manuals/cybtouch-v16.pdf#page=36) · [PDF 37](references/manuals/cybtouch-v16.pdf#page=37) · [PDF 38](references/manuals/cybtouch-v16.pdf#page=38) · [PDF 39](references/manuals/cybtouch-v16.pdf#page=39) · [PDF 40](references/manuals/cybtouch-v16.pdf#page=40) · [PDF 41](references/manuals/cybtouch-v16.pdf#page=41) · [PDF 42](references/manuals/cybtouch-v16.pdf#page=42) · [PDF 43](references/manuals/cybtouch-v16.pdf#page=43) · [PDF 44](references/manuals/cybtouch-v16.pdf#page=44) · [PDF 45](references/manuals/cybtouch-v16.pdf#page=45) · [PDF 46](references/manuals/cybtouch-v16.pdf#page=46) · [PDF 47](references/manuals/cybtouch-v16.pdf#page=47) · [PDF 48](references/manuals/cybtouch-v16.pdf#page=48) · [PDF 49](references/manuals/cybtouch-v16.pdf#page=49) · [PDF 50](references/manuals/cybtouch-v16.pdf#page=50) · [PDF 51](references/manuals/cybtouch-v16.pdf#page=51) · [PDF 52](references/manuals/cybtouch-v16.pdf#page=52) · [PDF 53](references/manuals/cybtouch-v16.pdf#page=53) · [PDF 54](references/manuals/cybtouch-v16.pdf#page=54) · [PDF 55](references/manuals/cybtouch-v16.pdf#page=55) · [PDF 56](references/manuals/cybtouch-v16.pdf#page=56) · [PDF 57](references/manuals/cybtouch-v16.pdf#page=57) · [PDF 58](references/manuals/cybtouch-v16.pdf#page=58) · [PDF 59](references/manuals/cybtouch-v16.pdf#page=59) · [PDF 60](references/manuals/cybtouch-v16.pdf#page=60) · [PDF 61](references/manuals/cybtouch-v16.pdf#page=61) · [PDF 62](references/manuals/cybtouch-v16.pdf#page=62) · [PDF 63](references/manuals/cybtouch-v16.pdf#page=63) · [PDF 64](references/manuals/cybtouch-v16.pdf#page=64) · [PDF 65](references/manuals/cybtouch-v16.pdf#page=65) · [PDF 66](references/manuals/cybtouch-v16.pdf#page=66) · [PDF 67](references/manuals/cybtouch-v16.pdf#page=67) · [PDF 68](references/manuals/cybtouch-v16.pdf#page=68) · [PDF 69](references/manuals/cybtouch-v16.pdf#page=69) · [PDF 70](references/manuals/cybtouch-v16.pdf#page=70) · [PDF 71](references/manuals/cybtouch-v16.pdf#page=71) · [PDF 72](references/manuals/cybtouch-v16.pdf#page=72) · [PDF 73](references/manuals/cybtouch-v16.pdf#page=73) · [PDF 74](references/manuals/cybtouch-v16.pdf#page=74) · [PDF 75](references/manuals/cybtouch-v16.pdf#page=75) · [PDF 76](references/manuals/cybtouch-v16.pdf#page=76) · [PDF 77](references/manuals/cybtouch-v16.pdf#page=77) · [PDF 78](references/manuals/cybtouch-v16.pdf#page=78) · [PDF 79](references/manuals/cybtouch-v16.pdf#page=79) · [PDF 80](references/manuals/cybtouch-v16.pdf#page=80) · [PDF 81](references/manuals/cybtouch-v16.pdf#page=81) · [PDF 82](references/manuals/cybtouch-v16.pdf#page=82) · [PDF 83](references/manuals/cybtouch-v16.pdf#page=83) · [PDF 84](references/manuals/cybtouch-v16.pdf#page=84) · [PDF 85](references/manuals/cybtouch-v16.pdf#page=85) · [PDF 86](references/manuals/cybtouch-v16.pdf#page=86) · [PDF 87](references/manuals/cybtouch-v16.pdf#page=87) · [PDF 88](references/manuals/cybtouch-v16.pdf#page=88) · [PDF 89](references/manuals/cybtouch-v16.pdf#page=89) · [PDF 90](references/manuals/cybtouch-v16.pdf#page=90) · [PDF 91](references/manuals/cybtouch-v16.pdf#page=91) · [PDF 92](references/manuals/cybtouch-v16.pdf#page=92) · [PDF 93](references/manuals/cybtouch-v16.pdf#page=93) · [PDF 94](references/manuals/cybtouch-v16.pdf#page=94) · [PDF 95](references/manuals/cybtouch-v16.pdf#page=95).

<a id="pb-gap-42"></a>

### PB-GAP-42 — Chuẩn bị nghiệm thu máy thật theo phạm vi riêng

**Đợt:** G · **Loại:** Lập procedure hardware · **Trạng thái:** Giai đoạn riêng.

**Phụ thuộc:** [PB-GAP-23](#pb-gap-23) · [PB-GAP-27](#pb-gap-27) · [PB-GAP-28](#pb-gap-28).

**Phạm vi:** Chuẩn bị procedure, dữ liệu thực và điều kiện cho giai đoạn hardware, không phát lệnh máy trong kế hoạch này.

**Điều kiện mở:** GIAI ĐOẠN RIÊNG. Chưa được ủy quyền vận hành máy, ghi tham số thật hoặc chạy vendor sample.

**Thực hiện:**

- [ ] Xác định đúng máy/controller/firmware/tool/material/datum và dữ liệu đo có sẵn cần cho miền nghiệm thu.
- [ ] Lập procedure với trạng thái ban đầu, emergency stop/manual override, giới hạn thử, feedback và tiêu chí dừng.
- [ ] Đề xuất tiêu chí sai số/tải/đồng bộ/khôi phục theo dữ liệu và kết quả offline, phân biệt từng scope được phép kiểm.
- [ ] Trình procedure cụ thể khi chuyển giai đoạn, chỉ thực hiện phần hardware sau chỉ dẫn/ủy quyền riêng của người dùng.

**Đầu ra / file sẽ sửa hoặc tạo:**

- Tạo `docs/plan-hardware-acceptance.md`.
- Tạo `docs/hardware-acceptance-prerequisites.md`.

**Điều kiện hoàn tất phần việc:**

- [ ] Procedure và cấu hình thử có thể review, các điều kiện bắt đầu/dừng và bằng chứng cần lưu đầy đủ.
- [ ] Việc hoàn tất task lập procedure không được ghi là máy đã nghiệm thu hoặc đã được cho phép vận hành.

**Đối chiếu:** G10, G07 · [CT-MANUAL-001](ui-reference/screens/CT-MANUAL-001.md) · [CT-STATUS-001](ui-reference/screens/CT-STATUS-001.md) · [CT-RUN-001](ui-reference/screens/CT-RUN-001.md) · [CT-CORR-001](ui-reference/screens/CT-CORR-001.md) · [CT-ALARM-001](ui-reference/screens/CT-ALARM-001.md).

**Trang manual liên quan:** [PDF 13](references/manuals/cybtouch-v16.pdf#page=13) · [PDF 22](references/manuals/cybtouch-v16.pdf#page=22) · [PDF 29](references/manuals/cybtouch-v16.pdf#page=29) · [PDF 61](references/manuals/cybtouch-v16.pdf#page=61) · [PDF 62](references/manuals/cybtouch-v16.pdf#page=62) · [PDF 63](references/manuals/cybtouch-v16.pdf#page=63) · [PDF 64](references/manuals/cybtouch-v16.pdf#page=64).

## Ma trận gap → task

| Gap audit | Task xử lý |
| --- | --- |
| G01 — Thư viện vật liệu chưa đủ thao tác | [PB-GAP-01](#pb-gap-01) · [PB-GAP-02](#pb-gap-02) · [PB-GAP-41](#pb-gap-41) |
| G02 — Các trang Service và trao đổi dữ liệu mới có đường vào | [PB-GAP-12](#pb-gap-12) · [PB-GAP-13](#pb-gap-13) · [PB-GAP-14](#pb-gap-14) · [PB-GAP-15](#pb-gap-15) · [PB-GAP-16](#pb-gap-16) · [PB-GAP-17](#pb-gap-17) · [PB-GAP-41](#pb-gap-41) |
| G03 — Quản lý file còn thiếu nhánh mở rộng | [PB-GAP-11](#pb-gap-11) · [PB-GAP-12](#pb-gap-12) · [PB-GAP-25](#pb-gap-25) · [PB-GAP-41](#pb-gap-41) |
| G04 — Chày/cối chưa bao phủ hết trường và nghiệp vụ nguồn | [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-22](#pb-gap-22) · [PB-GAP-40](#pb-gap-40) · [PB-GAP-41](#pb-gap-41) |
| G05 — Góc–độ sâu, lực, crowning và bù vẫn là mẫu | [PB-GAP-02](#pb-gap-02) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-08](#pb-gap-08) · [PB-GAP-19](#pb-gap-19) · [PB-GAP-20](#pb-gap-20) · [PB-GAP-21](#pb-gap-21) · [PB-GAP-22](#pb-gap-22) · [PB-GAP-23](#pb-gap-23) · [PB-GAP-26](#pb-gap-26) · [PB-GAP-41](#pb-gap-41) |
| G06 — Preferences còn nhiều lựa chọn và nhãn chưa chốt | [PB-GAP-05](#pb-gap-05) · [PB-GAP-06](#pb-gap-06) · [PB-GAP-17](#pb-gap-17) · [PB-GAP-41](#pb-gap-41) |
| G07 — Một số control Numerical và Manual chưa có đủ nghĩa | [PB-GAP-06](#pb-gap-06) · [PB-GAP-07](#pb-gap-07) · [PB-GAP-08](#pb-gap-08) · [PB-GAP-09](#pb-gap-09) · [PB-GAP-28](#pb-gap-28) · [PB-GAP-37](#pb-gap-37) · [PB-GAP-39](#pb-gap-39) · [PB-GAP-41](#pb-gap-41) · [PB-GAP-42](#pb-gap-42) |
| G08 — Messages còn wizard, hình No Axis và dữ liệu vận hành | [PB-GAP-10](#pb-gap-10) · [PB-GAP-16](#pb-gap-16) · [PB-GAP-26](#pb-gap-26) · [PB-GAP-28](#pb-gap-28) · [PB-GAP-41](#pb-gap-41) |
| G09 — Các chức năng đồ họa và tùy chọn OEM chưa được dựng đầy đủ | [PB-GAP-29](#pb-gap-29) · [PB-GAP-30](#pb-gap-30) · [PB-GAP-31](#pb-gap-31) · [PB-GAP-32](#pb-gap-32) · [PB-GAP-33](#pb-gap-33) · [PB-GAP-34](#pb-gap-34) · [PB-GAP-35](#pb-gap-35) · [PB-GAP-36](#pb-gap-36) · [PB-GAP-38](#pb-gap-38) · [PB-GAP-40](#pb-gap-40) · [PB-GAP-41](#pb-gap-41) |
| G10 — Các bản thiết kế chưa tạo thành ứng dụng tích hợp | [PB-GAP-18](#pb-gap-18) · [PB-GAP-24](#pb-gap-24) · [PB-GAP-25](#pb-gap-25) · [PB-GAP-26](#pb-gap-26) · [PB-GAP-27](#pb-gap-27) · [PB-GAP-28](#pb-gap-28) · [PB-GAP-41](#pb-gap-41) · [PB-GAP-42](#pb-gap-42) |

## Kiểm đủ 30 nhóm manual

| Nhóm nguồn | Task liên quan |
| --- | --- |
| [CT-NAV-001](ui-reference/screens/CT-NAV-001.md) — Điều hướng chung, menu và thanh trạng thái | [PB-GAP-06](#pb-gap-06) · [PB-GAP-07](#pb-gap-07) · [PB-GAP-14](#pb-gap-14) · [PB-GAP-17](#pb-gap-17) · [PB-GAP-18](#pb-gap-18) · [PB-GAP-24](#pb-gap-24) · [PB-GAP-25](#pb-gap-25) · [PB-GAP-27](#pb-gap-27) · [PB-GAP-41](#pb-gap-41) |
| [CT-INPUT-001](ui-reference/screens/CT-INPUT-001.md) — Bàn phím số, chọn giá trị và Copy to all | [PB-GAP-01](#pb-gap-01) · [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-07](#pb-gap-07) · [PB-GAP-08](#pb-gap-08) · [PB-GAP-18](#pb-gap-18) · [PB-GAP-25](#pb-gap-25) · [PB-GAP-41](#pb-gap-41) |
| [CT-STATUS-001](ui-reference/screens/CT-STATUS-001.md) — Machine Status, trace và beam trace | [PB-GAP-09](#pb-gap-09) · [PB-GAP-26](#pb-gap-26) · [PB-GAP-28](#pb-gap-28) · [PB-GAP-37](#pb-gap-37) · [PB-GAP-41](#pb-gap-41) · [PB-GAP-42](#pb-gap-42) |
| [CT-PREF-001](ui-reference/screens/CT-PREF-001.md) — User Preferences và bố trí giao diện | [PB-GAP-01](#pb-gap-01) · [PB-GAP-05](#pb-gap-05) · [PB-GAP-06](#pb-gap-06) · [PB-GAP-17](#pb-gap-17) · [PB-GAP-24](#pb-gap-24) · [PB-GAP-25](#pb-gap-25) · [PB-GAP-37](#pb-gap-37) · [PB-GAP-41](#pb-gap-41) |
| [CT-MAT-001](ui-reference/screens/CT-MAT-001.md) — Thư viện vật liệu và bảng bù vật liệu | [PB-GAP-01](#pb-gap-01) · [PB-GAP-02](#pb-gap-02) · [PB-GAP-05](#pb-gap-05) · [PB-GAP-19](#pb-gap-19) · [PB-GAP-20](#pb-gap-20) · [PB-GAP-21](#pb-gap-21) · [PB-GAP-25](#pb-gap-25) · [PB-GAP-41](#pb-gap-41) |
| [CT-MANUAL-001](ui-reference/screens/CT-MANUAL-001.md) — Di chuyển trục thủ công và trục liên kết | [PB-GAP-09](#pb-gap-09) · [PB-GAP-28](#pb-gap-28) · [PB-GAP-34](#pb-gap-34) · [PB-GAP-39](#pb-gap-39) · [PB-GAP-41](#pb-gap-41) · [PB-GAP-42](#pb-gap-42) |
| [CT-SERVICE-001](ui-reference/screens/CT-SERVICE-001.md) — Service, Information và Parameter Page được nhắc trong sơ đồ | [PB-GAP-13](#pb-gap-13) · [PB-GAP-14](#pb-gap-14) · [PB-GAP-15](#pb-gap-15) · [PB-GAP-16](#pb-gap-16) · [PB-GAP-17](#pb-gap-17) · [PB-GAP-41](#pb-gap-41) |
| [CT-TRANSFER-001](ui-reference/screens/CT-TRANSFER-001.md) — Transfer theo gói import/export | [PB-GAP-12](#pb-gap-12) · [PB-GAP-41](#pb-gap-41) |
| [CT-STATS-001](ui-reference/screens/CT-STATS-001.md) — Statistics / Counters | [PB-GAP-15](#pb-gap-15) · [PB-GAP-41](#pb-gap-41) |
| [CT-BACKUP-001](ui-reference/screens/CT-BACKUP-001.md) — Backup / Restore tham số máy | [PB-GAP-13](#pb-gap-13) · [PB-GAP-41](#pb-gap-41) |
| [CT-NUM-001](ui-reference/screens/CT-NUM-001.md) — Bend Numerical: màn hình làm việc chính và lập trình dạng số | [PB-GAP-07](#pb-gap-07) · [PB-GAP-18](#pb-gap-18) · [PB-GAP-19](#pb-gap-19) · [PB-GAP-20](#pb-gap-20) · [PB-GAP-23](#pb-gap-23) · [PB-GAP-26](#pb-gap-26) · [PB-GAP-27](#pb-gap-27) · [PB-GAP-41](#pb-gap-41) |
| [CT-ATTR-001](ui-reference/screens/CT-ATTR-001.md) — Bending Attributes, step bending và các chế độ bend đặc biệt | [PB-GAP-08](#pb-gap-08) · [PB-GAP-19](#pb-gap-19) · [PB-GAP-20](#pb-gap-20) · [PB-GAP-22](#pb-gap-22) · [PB-GAP-23](#pb-gap-23) · [PB-GAP-26](#pb-gap-26) · [PB-GAP-27](#pb-gap-27) · [PB-GAP-40](#pb-gap-40) · [PB-GAP-41](#pb-gap-41) |
| [CT-PUNCH-001](ui-reference/screens/CT-PUNCH-001.md) — Thư viện punch: xem, sửa, lưu và thay thế | [PB-GAP-03](#pb-gap-03) · [PB-GAP-11](#pb-gap-11) · [PB-GAP-19](#pb-gap-19) · [PB-GAP-22](#pb-gap-22) · [PB-GAP-25](#pb-gap-25) · [PB-GAP-33](#pb-gap-33) · [PB-GAP-40](#pb-gap-40) · [PB-GAP-41](#pb-gap-41) |
| [CT-DIE-001](ui-reference/screens/CT-DIE-001.md) — Thư viện die: hình học, tải theo góc và hemming | [PB-GAP-04](#pb-gap-04) · [PB-GAP-11](#pb-gap-11) · [PB-GAP-19](#pb-gap-19) · [PB-GAP-22](#pb-gap-22) · [PB-GAP-25](#pb-gap-25) · [PB-GAP-33](#pb-gap-33) · [PB-GAP-40](#pb-gap-40) · [PB-GAP-41](#pb-gap-41) |
| [CT-PROFILE-001](ui-reference/screens/CT-PROFILE-001.md) — Tạo profile 2D: TouchProfile, L-Alpha, U-W và nhiều section | [PB-GAP-29](#pb-gap-29) · [PB-GAP-41](#pb-gap-41) |
| [CT-SEQUENCE-001](ui-reference/screens/CT-SEQUENCE-001.md) — Thứ tự chấn và Simulation Criteria | [PB-GAP-30](#pb-gap-30) · [PB-GAP-41](#pb-gap-41) |
| [CT-BEND2D-001](ui-reference/screens/CT-BEND2D-001.md) — Bend 2D và thao tác/hướng cữ theo từng bend | [PB-GAP-30](#pb-gap-30) · [PB-GAP-41](#pb-gap-41) |
| [CT-BENDLIST-001](ui-reference/screens/CT-BENDLIST-001.md) — Bảng danh sách bend và các tính năng VisiTouch mở rộng | [PB-GAP-06](#pb-gap-06) · [PB-GAP-08](#pb-gap-08) · [PB-GAP-33](#pb-gap-33) · [PB-GAP-41](#pb-gap-41) |
| [CT-RUN-001](ui-reference/screens/CT-RUN-001.md) — Trạng thái Index / Position / Ready và lặp bước | [PB-GAP-05](#pb-gap-05) · [PB-GAP-09](#pb-gap-09) · [PB-GAP-10](#pb-gap-10) · [PB-GAP-18](#pb-gap-18) · [PB-GAP-24](#pb-gap-24) · [PB-GAP-26](#pb-gap-26) · [PB-GAP-27](#pb-gap-27) · [PB-GAP-28](#pb-gap-28) · [PB-GAP-32](#pb-gap-32) · [PB-GAP-39](#pb-gap-39) · [PB-GAP-41](#pb-gap-41) · [PB-GAP-42](#pb-gap-42) |
| [CT-CORR-001](ui-reference/screens/CT-CORR-001.md) — Bù góc, Y1/Y2, pinch point, chiều dày và cữ | [PB-GAP-02](#pb-gap-02) · [PB-GAP-10](#pb-gap-10) · [PB-GAP-19](#pb-gap-19) · [PB-GAP-21](#pb-gap-21) · [PB-GAP-23](#pb-gap-23) · [PB-GAP-26](#pb-gap-26) · [PB-GAP-27](#pb-gap-27) · [PB-GAP-41](#pb-gap-41) · [PB-GAP-42](#pb-gap-42) |
| [CT-PARTS-001](ui-reference/screens/CT-PARTS-001.md) — Menu Part, New, Save, Save as và Load | [PB-GAP-11](#pb-gap-11) · [PB-GAP-18](#pb-gap-18) · [PB-GAP-25](#pb-gap-25) · [PB-GAP-27](#pb-gap-27) · [PB-GAP-31](#pb-gap-31) · [PB-GAP-32](#pb-gap-32) · [PB-GAP-41](#pb-gap-41) |
| [CT-FILES-001](ui-reference/screens/CT-FILES-001.md) — File management: import, export, move và thư mục | [PB-GAP-03](#pb-gap-03) · [PB-GAP-04](#pb-gap-04) · [PB-GAP-11](#pb-gap-11) · [PB-GAP-12](#pb-gap-12) · [PB-GAP-25](#pb-gap-25) · [PB-GAP-41](#pb-gap-41) |
| [CT-GROUP-001](ui-reference/screens/CT-GROUP-001.md) — Group: danh sách part theo thứ tự | [PB-GAP-31](#pb-gap-31) · [PB-GAP-41](#pb-gap-41) |
| [CT-BATCH-001](ui-reference/screens/CT-BATCH-001.md) — Batch: số lượng, tạm ngắt và tiếp tục | [PB-GAP-32](#pb-gap-32) · [PB-GAP-41](#pb-gap-41) |
| [CT-STATION-001](ui-reference/screens/CT-STATION-001.md) — Station management và Advanced tools | [PB-GAP-33](#pb-gap-33) · [PB-GAP-41](#pb-gap-41) |
| [CT-AIDS-001](ui-reference/screens/CT-AIDS-001.md) — Bending aids A/H và sheet support | [PB-GAP-36](#pb-gap-36) · [PB-GAP-41](#pb-gap-41) |
| [CT-HANDWHEEL-001](ui-reference/screens/CT-HANDWHEEL-001.md) — Handwheel, Teach và Bend No Axis | [PB-GAP-34](#pb-gap-34) · [PB-GAP-41](#pb-gap-41) |
| [CT-SLANT-001](ui-reference/screens/CT-SLANT-001.md) — Slanted bend và template A-B-C | [PB-GAP-35](#pb-gap-35) · [PB-GAP-41](#pb-gap-41) |
| [CT-VIEW3D-001](ui-reference/screens/CT-VIEW3D-001.md) — 3D Viewer và ảnh CAM theo bend | [PB-GAP-38](#pb-gap-38) · [PB-GAP-41](#pb-gap-41) |
| [CT-ALARM-001](ui-reference/screens/CT-ALARM-001.md) — Thông báo, warning và danh mục lỗi | [PB-GAP-10](#pb-gap-10) · [PB-GAP-16](#pb-gap-16) · [PB-GAP-26](#pb-gap-26) · [PB-GAP-27](#pb-gap-27) · [PB-GAP-28](#pb-gap-28) · [PB-GAP-32](#pb-gap-32) · [PB-GAP-41](#pb-gap-41) · [PB-GAP-42](#pb-gap-42) |

## Baseline đầu vào được registry chọn khi cập nhật kế hoạch

Đây là snapshot tham chiếu, không là registry thay thế. Mỗi lần bắt đầu task phải đọc APPROVALS.md để giải quyết thay đổi có thể xảy ra sau kế hoạch.

| ID | Baseline | Mục function |
| --- | --- | --- |
| PB01 | [PB01-B03](approved/PB01/B03/SPEC.md) | 59 |
| NAV-MENU | [NAV-MENU-B01](approved/NAV-MENU/B01/SPEC.md) | 21 |
| PB02 | [PB02-B02](approved/PB02/B02/SPEC.md) | 59 |
| PB02-PART-MENU | [PB02-PART-MENU-B01](approved/PB02-PART-MENU/B01/SPEC.md) | 8 |
| PB03 | [PB03-B03](approved/PB03/B03/SPEC.md) | 59 |
| PB04 | [PB04-B02](approved/PB04/B02/SPEC.md) | 65 |
| PB05 | [PB05-B04](approved/PB05/B04/SPEC.md) | 45 |
| PB06 | [PB06-B03](approved/PB06/B03/SPEC.md) | 51 |
| PB07 | [PB07-B02](approved/PB07/B02/SPEC.md) | 24 |
| PB08 | [PB08-B01](approved/PB08/B01/SPEC.md) | 20 |
| PB09 | [PB09-B04](approved/PB09/B04/SPEC.md) | 28 |
| PB10 | [PB10-B02](approved/PB10/B02/SPEC.md) | 29 |
| PB11 | [PB11-B01](approved/PB11/B01/SPEC.md) | 8 |
| PB11-P1 | [PB11-P1-B02](approved/PB11-P1/B02/SPEC.md) | 20 |
| PB11-P2 | [PB11-P2-B02](approved/PB11-P2/B02/SPEC.md) | 12 |
| PB11-P3 | [PB11-P3-B02](approved/PB11-P3/B02/SPEC.md) | 7 |
| PB11-P4 | [PB11-P4-B02](approved/PB11-P4/B02/SPEC.md) | 6 |
| PB11-P5 | [PB11-P5-B02](approved/PB11-P5/B02/SPEC.md) | 11 |
| PB11-P6 | [PB11-P6-B02](approved/PB11-P6/B02/SPEC.md) | 13 |
| PB11-CLOCK | [PB11-CLOCK-B02](approved/PB11-CLOCK/B02/SPEC.md) | 6 |
| PB07-CUSTOM | [PB07-CUSTOM-B02](approved/PB07-CUSTOM/B02/SPEC.md) | 28 |
| PB12 | [PB12-B02](approved/PB12/B02/SPEC.md) | 42 |
| TRANSFER | [TRANSFER-B01](approved/TRANSFER/B01/SPEC.md) | 34 |
| BACKUP-RESTORE | [BACKUP-RESTORE-B01](approved/BACKUP-RESTORE/B01/SPEC.md) | 32 |
| INFORMATION | [INFORMATION-B01](approved/INFORMATION/B01/SPEC.md) | 24 |
| STATISTICS | [STATISTICS-B01](approved/STATISTICS/B01/SPEC.md) | 32 |
| SERVICE-LOGS | [SERVICE-LOGS-B01](approved/SERVICE-LOGS/B01/SPEC.md) | 36 |
| PARAMETERS-QUIT | [PARAMETERS-QUIT-B01](approved/PARAMETERS-QUIT/B01/SPEC.md) | 40 |

## Đọc tiếp cho từng nhóm

- [Yêu cầu bộ tính](CALCULATION_REQUIREMENTS.md), [K01–K06](drafts/v0.1/CALC_RESEARCH_PLAN.md), [ca tham chiếu 3 mm](AIR_BENDING_3MM_REFERENCE.md).
- [Hợp đồng data/calc](drafts/v0.1/DATA_AND_CALC_CONTRACT.md), [tiêu chí HMI](drafts/v0.1/HMI_CRITERIA.md), [60 ca nghiệm thu ban đầu](drafts/v0.1/ACCEPTANCE.md).
- [Brief hiện hành cho task tiếp theo](NEXT_TASK_BRIEF.md), [quy tắc vị trí](PROJECT_LOCATION.md).

## Kết luận mốc và điều kiện chuyển giai đoạn

1. Task 01–18 hoàn thiện thiết kế Numerical và các trang dịch vụ được chọn. Các scope được chốt riêng theo từng dossier.
2. Task 19–23 chứng minh bộ tính trong miền được hỗ trợ, dữ liệu đo/nguồn còn thiếu được ghi cụ thể. Không yêu cầu chạy máy để hoàn tất tài liệu nghiên cứu.
3. Task 24–28 tạo nền tảng và ứng dụng tích hợp, nghiệm thu offline, khảo sát interface controller riêng. Chỉ cập nhật kết quả test khi đã chạy.
4. Task 29–40 chỉ mở theo yêu cầu/capability. Task 41 rà lại độ phủ sau mỗi mốc, task 42 chuẩn bị procedure hardware cho ủy quyền riêng.

Trạng thái dossier, user approval và kết quả sản phẩm được ghi riêng. REVIEW_READY chưa là DONE hoặc triển khai đã được nghiệm thu. Không đặt ngày hoàn thành hoặc phần trăm OEM khi chưa có dữ liệu ước lượng và kết quả thực thi.
