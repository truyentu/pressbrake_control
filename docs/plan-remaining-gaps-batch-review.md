# Đánh giá gom GAP18–42 thành một đợt review

11/11/2026 · sau C45/PARAMETERS-QUIT-B01. **Kết luận: có thể gom thiết kế,nghiên cứu/đề xuất và kế hoạch của 25 GAP còn lại thành một bộ trình duyệt chung.** Cần làm các dependency bên trong theo thứ tự,nhưng không cần dừng xin duyệt sau mỗi GAP. Kết quả engine/app/acceptance/closure chỉ được kết luận khi có bằng chứng thực hiện; không thể duyệt trước kết quả PASS hoặc nghiệm thu máy.

Đây là **đánh giá khả thi và đề xuất cách tổ chức**, chưa phải 25 dossier đã soạn xong hoặc được duyệt. User đã duyệt riêng GAP17; câu hỏi về gom đợt không tự đổi trạng thái/approval của GAP18–42. Hiện17/42 task thiết kế DONE;không có draft REVIEW_READY còn chờ. [Sổ duyệt](APPROVALS.md) · [42 task](plan-manual-gap-completion.md) · [Ma trận máy đọc](remaining-gaps-batch-assessment.json).

## Cách gom để duyệt một lần

Đề xuất một entry review chung,chia mục theo GAP và giữ ID/action/revision/hash riêng. Trang đầu nêu thay đổi cần quyết định,đầu ra dự kiến,nguồn/ảnh so sánh,kịch bản dữ liệu và các giới hạn. Mỗi mục có đường dẫn tới dossier/contract/ảnh/plan/evidence thực có. Chỉ tạo pending qua registry khi bộ trình cụ thể đã sẵn sàng; không lập pending thứ hai trong tài liệu đánh giá này.

1. **Bản đầu Numerical/air bending — GAP18–28:** luồng xuyên trang;quy ước và mô hình tính/bù;dataset/verification;panel/runtime;implementation và offline-acceptance plan;controller contract/offline plan. GAP22 lực/crowning vẫn xét riêng theo scope đã giao.
2. **Các option — GAP29–40:** trình phạm vi,dependency,khả năng áp dụng và phương án thiết kế có điều kiện trong cùng bộ. Giữ DEFERRED theo quyết định hiện hành,không tự bật toàn bộ option hoặc thêm phần cứng. Nếu sau này user chọn triển khai option,cần giải quyết các capability/nguồn còn mở và cập nhật đúng delta.
3. **Đóng gap và máy thật — GAP41–42:** trình closure criteria/matrix và khung procedure/prerequisites. Audit đóng gap cần kết quả engine/app;procedure máy thật hoàn chỉnh cần cấu hình và dữ liệu thử cụ thể. Việc duyệt khung không là kết quả kiểm hoặc quyền vận hành.

Một lời duyệt sau khi xem bộ hoàn chỉnh có thể chốt tất cả scope được liệt kê bằng cùng decision,cùng revision. Registry vẫn ghi theo screen/action và baseline riêng khi cần; các package cũ bất biến. Không cần xin lại các lựa chọn đã duyệt. Khi xuất hiện yêu cầu mới ngoài scope hoặc thay đổi đáng kể do nguồn/dữ liệu thực tế,mới trình delta đó; không thể cam kết trước rằng mọi thay đổi phát sinh đều đã được duyệt.

## Vì sao chưa thể làm tất cả độc lập cùng lúc

- GAP19 cung cấp quy ước cho20/21/22;20 là đầu vào21;23 cần model19–21 và ca đối chiếu độc lập. Các tài liệu hiện có đã chọn air bending,thép tấm3mm và ca tool tham chiếu;chưa chốt mô hình/tolerance/datum máy. Có thể nghiên cứu và đề xuất trong bộ chung;không gán default tooling thành chứng minh độ chính xác.
- GAP24 phụ thuộc18/19 và phải xác minh panel/runtime/tooling trước khi ghi file source/build/test cụ thể cho25/26. Dedicated panel đã chọn;model/runtime chưa chọn. Draft HTML không tự quyết định framework sản phẩm.
- GAP25 là triển khai app;26 nối engine và simulation;27 kiểm app;41 kết luận closure. Cả5 task23/25/26/27/41 có thể duyệt plan/criteria trước,nhưng DONE cần evidence thật sau thực hiện.
- GAP28 có manual Leadshine bản sao được phép trong project để bắt đầu. TênSMC606/SMC606S,góiSDK và firmware thực chưa được xác nhận tương ứng. Không đọc/use `dmc_motion/606bas/docs`,không gọi vendor sample hoặc tác động I/O.
- GAP35 cần hai X motorized độc lập mà cấu hình hiện tại không có;34/36/38 và các option khác cần chọn thiết bị/cơ cấu/plugin hoặc nguồn tương ứng. Có thể trình option/unavailable có điều kiện;không tạo schema/kinematics/controller mapping giả để lấp draft.

## Bảng đủ 25 GAP còn lại

“Có thể trình” là phần có thể soạn để review trong bộ chung,sau nghiên cứu/so nguồn cần thiết. Không có nghĩa phần đó đã được thực hiện trong lượt đánh giá này. Trạng thái task được giữ nguyên.

| GAP | Loại / trạng thái hiện tại | Có thể trình trong bộ chung | Điều kiện để hoàn tất task |
| --- | --- | --- | --- |
| 18 · Rà luồng thiết kế xuyên trang và bàn giao phần delta | DESIGN / PLANNED | Luồng xuyên trang,ownership/context/revision/invalidation,delta acceptance và handoff | Diễn tập theo active baselines;không dùng receipt proxy làm tích hợp thật |
| 19 · Bộ tính — Quy ước và hợp đồng đầu vào/đầu ra | RESEARCH / PLANNED | Quy ước góc/depth/datum,dấu/đơn vị,input/output và provenance | Thiếu datum/material phải giữ missing;không gán depth thành target Y |
| 20 · Bộ tính — Góc–độ sâu, springback và Step/Expand | RESEARCH / PLANNED | So model angle-depth/springback và Step/Expand,chọn miền,forward/inverse và plan engine | Cần nguồn phương trình/oracle độc lập;không dùng số fixture làm chuẩn |
| 21 · Bộ tính — Bù góc, hai phía và chiều dày | RESEARCH / PLANNED | Bù góc/đo chung hoặc hai phía/thickness,Apply/Reset/Copy và plan engine | Cần model20 và vị trí đo/setup;giữ miền chưa có dữ liệu |
| 22 · Bộ tính — Lực, crowning và tra tải dụng cụ | RESEARCH / PLANNED | Lực/crowning/tool-load:đầu ra nào bật,nguồn/miền và plan riêng | Không tự mở scope force/crowning;actuator/machine curve chưa có không dựng giả |
| 23 · Bộ tính — Bộ dữ liệu chuẩn và kiểm chứng độc lập | VALIDATION / PLANNED | Dataset schema,nguồn ca chuẩn,calibration/holdout,tolerance đề xuất và plan verification | Kết quả sai số/PASS phải chạy engine với dữ liệu độc lập sau model19–21 |
| 24 · Chọn nền tảng HMI và lập implementation plan | PLATFORM / PLANNED | So panel/runtime đúng model bằng nguồn chính thức,quyết định nền tảng và implementation plan | Đã chọn dedicated panel nhưng chưa model/runtime;phải xác minh tooling/build/interface trước code app |
| 25 · Triển khai ứng dụng — Dữ liệu, điều hướng, lưu trữ | IMPLEMENTATION / PLANNED | Plan app/data/storage/router/roles/file integration với file và lệnh theo24 | Task25 là triển khai;durable persistence và build chỉ được ghi đạt sau chạy app thật |
| 26 · Tích hợp bộ tính, Corrections, sự kiện và chu trình mô phỏng | IMPLEMENTATION / PLANNED | Plan nối calculator/Corrections/event/Logs/Statistics/cycle simulation | Task26 là triển khai;phụ thuộc23+25,không trả fixture như kết quả engine |
| 27 · Nghiệm thu sản phẩm offline và hồi quy toàn luồng | VALIDATION / PLANNED | Hòa giải60 ca gốc+delta18,ma trận VI/EN/profile/storage/error/native và cách lưu evidence | Product acceptance phải chạy app thật sau25/26;không duyệt trước PASS |
| 28 · Hợp đồng controller, capability và feedback — offline | RESEARCH / PLANNED | Controller interface/capability/feedback/offline-adapter plan từ tài liệu được phép | Manual Leadshine bản sao có sẵn;board/firmware/SDK/units mapping cần xác minh;không dùng reference bị loại trừ |
| 29 · Profile 2D — TouchProfile, L-Alpha, U-W, sections | EXTENSION / DEFERRED | Option Profile2D/sketch/table/sections và schema/flow/geometry/plan | Giữ DEFERRED;chưa coi bản sơ đồ là geometry editor |
| 30 · Sequence / Simulation Criteria / Bend 2D / collision | EXTENSION / DEFERRED | Option sequence/criteria/Bend2D/collision và solver/oracle plan | Phụ thuộc29;solver/collision cần geometry đúng,không dùng schematic chứng minh |
| 31 · Group — Chuỗi chương trình | EXTENSION / DEFERRED | Option Group part/order/revision/SaveLoad/Batch link | Giữ DEFERRED;Group khác Step group và không tự chạy |
| 32 · Batch — Số lượng, ngắt và tiếp tục | EXTENSION / DEFERRED | Option Batch quantity/progress/interrupt/resume/recovery | Giữ DEFERRED;phụ thuộc15/26/31,tiến độ cần kiểm không lặp/bỏ sản lượng |
| 33 · Stations / Advanced tools | EXTENSION / DEFERRED | Option Stations/toolpairs/positions/length/assignment và geometry plan | Giữ DEFERRED;cần chọn station capability,không bật qua cột trống |
| 34 · MPG / Teach / Bend No Axis | EXTENSION / DEFERRED | Option MPG/Teach/NoAxis ownership/input/scale/limit và adapter plan | Giữ DEFERRED;chưa chọn thiết bị/feedback,ảnh NoAxis không là điều khiển MPG |
| 35 · Slanted bend — Hai X độc lập | EXTENSION / DEFERRED | Option slanted A-B-C/X1-X2,miền geometry và điều kiện cấu hình | Máy đích hiện không có hai X motorized độc lập;giữ unavailable/DEFERRED,không ánh xạ lên X/R/Z |
| 36 · Bending aids A/H và sheet support | EXTENSION / DEFERRED | Option support A/H workspace/sync/manual/error và kinematics plan | Chưa chọn cơ cấu/capability;giữ DEFERRED,không tự thêm trục |
| 37 · Trace / Beam trace / Scope recorder | EXTENSION / DEFERRED | Option Trace channels/units/clock/trigger/zoom/export và recorder plan | Giữ DEFERRED;cần nguồn signal/sample clock/buffer cụ thể |
| 38 · CAM / 3D viewer và ảnh theo bend | EXTENSION / DEFERRED | Option CAM/3D import/format/bend correspondence/viewer và plan | Giữ DEFERRED;cần chọn plugin/format/license,sau đó kiểm bằng nguồn hiện hành |
| 39 · Manual mở rộng — Y1/Y2 độc lập và capability phụ | EXTENSION / DEFERRED | Option jog Y1/Y2 riêng và manual capability,delta so P13 | Giữ DEFERRED;P13 jog dầm đôi theo nhóm vẫn active,không ngầm đổi |
| 40 · Hemming / Bottoming / multi-die output | EXTENSION / DEFERRED | Option hemming/bottoming/multi-die UI/data/model/capability và plan | Giữ DEFERRED;air bending là scope đầu,không dùng model air cho công nghệ khác |
| 41 · Rà soát lại độ phủ manual và đóng từng khoảng thiếu | AUDIT / PLANNED | Closure matrix30 nhóm nguồn/G01–G10,cách chứng minh closed/open/not-applicable | Kết luận đóng gap phải dựa kết quả18/23/27 và extension được chọn;không phê duyệt full parity trước |
| 42 · Chuẩn bị nghiệm thu máy thật theo phạm vi riêng | HARDWARE_PLAN / SEPARATE_PHASE | Khung procedure máy thật,prerequisites,dữ liệu/giới hạn/thứ tự/điều kiện dừng và evidence | Procedure cụ thể cần machine/controller/tool/setup và offline results;review plan không cấp quyền chạy máy |

## Điều kiện để gọi bộ chung là sẵn sàng duyệt

- Mỗi GAP có phạm vi quyết định và artifact cụ thể;không dùng một trang tóm tắt chung thay toàn bộ nghiên cứu/thiết kế cần có.
- Đối chiếu source/active/target cho UI mới;native VI/EN/profile phù hợp đã capture/mở xem/kiểm link và tương tác. Thuật toán có nguồn,đơn vị/miền/oracle rõ;chưa có kết quả thì ghi đúng trạng thái.
- Panel/runtime và controller proposal có bằng chứng theo model/version được phép;không phỏng đoán API hoặc dùng nguồn bị loại trừ. Nguồn phần mềm/model/license phải xác minh hiện hành khi thực sự nghiên cứu.
- Implementation plan chỉ rõ file/interface/build/test từ runtime được chọn;acceptance plan chỉ rõ kỳ vọng và evidence cần lưu. Fixture/RAM test không thay product test.
- Ma trận25 mục đánh dấu READY/CONDITIONAL/DEFERRED theo thực tế. Một lời duyệt chỉ chốt đúng phạm vi liệt kê của revision đó;mọi nguồn thiếu,option để sau và hardware gate vẫn rõ.

**Đề xuất:** chuẩn bị một bộ review chung cho phạm vi thiết kế/kế hoạch nói trên,giữ các option29–40 ở trạng thái để sau. User có thể quyết định một lần cho phần đã trình đủ;giai đoạn triển khai sẽ thực hiện theo dependency và báo kết quả kiểm riêng. Báo kết quả không có nghĩa phải xin duyệt lại từng task không đổi scope.

Nguồn của đánh giá là tài liệu project được pin hash trong JSON đi kèm. Lượt này không làm nghiên cứu phương trình/panel/SDK hiện hành,không tạo engine/app và không kiểm máy thật. 60 product acceptance vẫn NOT_RUN;full_manual_parity=false.
