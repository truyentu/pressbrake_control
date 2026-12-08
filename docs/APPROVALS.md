# Sổ phê duyệt và bản thiết kế có hiệu lực

Đây là **file chính duy nhất chọn bản đã duyệt hiện hành**. Codex phải đọc file này trước khi chọn ảnh, đặc tả hoặc function map để phát triển. Không lấy file mới nhất trong thư mục làm chuẩn.

Cập nhật 11/11/2026. **Hiện mainpage PB01 đã duyệt cấu trúc UI và function map**, baseline active `PB01-B03/C37`; B01/C12 và B02 giữ lịch sử. Component menu theo tên chương trình `PB02-PART-MENU-B01` cũng đã duyệt ở C13; Cấu trúc Menu hệ thống `NAV-MENU-B01` được duyệt ở C14. PB09-B03 hoàn tất duyệt UI và 20/20 mục function Manual ở C17, kế thừa UI C15 và năm rule C16; các gate OPEN/deferred/capability và phụ thuộc motion được giữ rõ. PB10-B01 được duyệt toàn bộ UI, 18 mục chức năng và nguồn/ý nghĩa dữ liệu ở C18; mapping/capability máy thật vẫn chưa xác minh. PB11 trang 1 giữ C19/PB11-P1-B01; tám trang còn lại và nhóm PB11 đã duyệt C20, baseline riêng từng ID. PB02 đã duyệt toàn bộ hồ sơ cập nhật C21, baseline PB02-B01: UI, 35 contract và audit manual, giữ rõ deferred/OPEN. PB05 hoàn tất duyệt toàn bộ hồ sơ double-check C23/PB05-B02: 34 contract, 12 nhóm dữ liệu và 40 điểm manual; kế thừa UI C22, giữ rõ giới hạn/deferred và full manual parity false. PB06 đã duyệt toàn bộ hồ sơ R2 C24/PB06-B01: UI, 41 contract, 13 nhóm dữ liệu và42 điểm manual; giữ giới hạn, full manual parity false. PB04 đã duyệt toàn bộ bản completion C25/PB04-B01:57 contract,18 nhóm dữ liệu và126 native; giữ source gaps/fixture/technical limits, full manual parity false. PB03 đã duyệt toàn bộ bản cập nhật C26/PB03-B01:47 chức năng,18 nhóm dữ liệu,59 tình huống,120 native và39 nhóm điều khiển; giữ khác biệt/thiếu/gate và full manual parity=false. PB08 Corrections đã duyệt C27/PB08-B01. PB12 Messages đã duyệt C38/PB12-B02, kế thừa C28. Cả12 nhóm PB01–PB12 hoàn tất duyệt thiết kế trong phạm vi từng baseline.

**GAP11 active tại C39:** PB02-B02,PB05-B04 vàPB06-B03. Chỉ37 delta đã trình đổi;118 rule kế thừa và mọi package cũ giữ nguyên. Chi tiết scope tại mục GAP11 và registry dưới.

**C46 active (22/11/2026):** `GAP18-42-BATCH-B01` đã chốt (29/29 active baselines, 0 mục pending, hoàn tất giai đoạn `inspire`). Đã đồng bộ sạch metadata `deferred_function_ids` (PB02, PB05, PB06, PB01, PB02-PART-MENU, PB09, PB10) và bảng lịch sử hiển thị (`APR-001..APR-036`) khớp 100% với các `BASELINE.json` bất biến; không thay đổi bất kỳ byte nào trong `docs/approved/`.

## PB07 — Materials bổ sung đã duyệt C29, 10/11/2026

- [PB07-B02](approved/PB07/B02/REVIEW.html) thay PB07-B01 làm active theo lời duyệt PB-GAP-01. Chốt 24 rule,12 nhóm dữ liệu,20 điểm manual,20 tình huống và42 native giữ nguyên byte.
- PB07-table/add/delete và ML05–ML24 đã duyệt đúng bản trình, PB07-custom kế thừa C20. Full manual parity=false, auth/storage/model/router/hardware giữ các giới hạn trong SPEC. 60 acceptance sản phẩm NOT_RUN.
- Task 01 DONE về thiết kế được duyệt, không là nghiệm thu sản phẩm. Người dùng giao bắt đầu PB-GAP-02 — PB07-CUSTOM, child vẫn PB07-CUSTOM-B01/C20 tới khi delta riêng được duyệt. Các package cũ giữ bất biến.

## PB07-CUSTOM — Material Custom đã duyệt C30, 10/11/2026

- [PB07-CUSTOM-B02](approved/PB07-CUSTOM/B02/REVIEW.html) thay child B01/C20 theo lời duyệt PB-GAP-02. Chốt28 rule,14 nhóm dữ liệu,22 điểm audit,24 tình huống và50 native nguyên byte.
- Chốt các target proposals Default/own/editor/Save/revision trong hồ sơ. Full manual parity=false; factor unit/model, engine/auth/storage/router và hardware giữ giới hạn. 60 acceptance sản phẩm NOT_RUN.
- Task02 DONE về thiết kế; user giao tiếp PB-GAP-03 — dữ liệu/thao tác chày. Parent PB07-B02/C29 và mọi package trước giữ nguyên.

## PB05 — dữ liệu/thao tác chày đã duyệt C31, 10/11/2026

- User duyệt PB05 task03 trong lúc hoàn thiện kiểm và giao tiếp task04. [PB05-B03](approved/PB05/B03/REVIEW.html) chốt44rule,18data,24audit bổ sung,32tình huống và66native cuối. Không khẳng định user đã xem từng ảnh cuối.
-25rule C23 kế thừa,9thay đổi và10mới; metadata H1/H2/load/type/L/XS/X và Replace scoped/atomic. Full manual parity=false; datum/load/geometry/auth/storage/index/engine/hardware giữ giới hạn.60acceptance sản phẩm NOT_RUN.
- B02/C23 và mọi package cũ bất biến. Task03 DONE về thiết kế; bắt đầu PB-GAP-04 — PB06 Dies.

## PB06 — dữ liệu/thao tác cối đã duyệt C32, 10/11/2026

- User: “duyệt tiếp PB06,chuyển sang GAP tiếp theo”. [PB06-B02](approved/PB06/B02/REVIEW.html) thay B01/C24;51rule,20data,24audit bổ sung,36tình huống và74native nguyên byte.
-34rule C24 kế thừa,7thay đổi và10mới; giữ giới hạn V/Ve/load/raw lookup, dirty guard, provenance và scoped atomic Replace. Full manual parity=false; engine/auth/storage/motion/hardware chưa xác minh;60product acceptance NOT_RUN.
- Task04 DONE thiết kế. User giao tiếp PB-GAP-05 — Preferences P1–P4/Clock. Các package trước giữ nguyên.

## Preferences P1–P4 / Clock — đã duyệt C33, 10/11/2026

- User: “duyệt PP-GAP-05 và tiếp tục gap tiếp theo”. Năm child chọn B02 riêng; [so ảnh chốt](approved/PB11-P1/B02/REVIEW.html).51rule(18inherited/23changed/10new),34data,41audit,34case và68native nguyên byte.
- Target proposals đã duyệt đúng scope; nguồn bị che và dependencies engine/máy/storage/RTC/auth vẫn giữ. Parent/P5/P6 và các package cũ bất biến. Full manual parity=false,60product acceptance NOT_RUN.
- Task05 DONE thiết kế; user giao tiếp PB-GAP-06 — P5/P6 cấu hình cột và nút.

## P5/P6 và config integration — đã duyệt C34, 10/11/2026

- User: “ok,duyệt PB-GAP-06 P5/P6,gap tiếp theo”. P5/P6 chọn B02; [so ảnh chốt](approved/PB11-P5/B02/REVIEW.html). PB03-B02 chỉ cập nhật đúng config integration đã trình,9changed/2new và38C26 rules kế thừa nguyên; layout/actions ngoài config giữ C26.
-73rule(38inherited/27changed/8new),16data,27audit,34case và68native mới nguyên byte. Bản C26 gốc và120native giữ byte trong package PB03-B02, config snapshots cũ ghi superseded/history. Không cascade PB01/PB09.
- Task06 DONE thiết kế; user giao tiếp PB-GAP-07 — PB01 Numerical và input dùng chung. Full manual parity=false;60product acceptance NOT_RUN, dependencies/hardware giữ nguyên.

## PB01 — GAP07 đã duyệt C37

- User: “duyệt GAP-07 và tiến hành fix gap tiếp theo”. [PB01-B03](approved/PB01/B03/REVIEW.html) active (C37; B02 giữ lịch sử gói thiếu hai file báo cáo);59rule/18data/24audit/34states/68native giữ byte.22C12 inherited vàMS01/C28 giữ nguyên;26changed/10new chốt đúng bản trình.
- Source conflict Semi vàgate Up/gauge/F/More/engine/auth/storage/router/hardware giữ nguyên. Full manual parity=false;60product acceptance NOT_RUN.
- Task07 DONE thiết kế. User giao tiếp GAP10 PB12; các baseline cũ bất biến.

## PB03 / PB04 — GAP08 đã duyệt C35

- User: “duyệt GAP-08 — PB03/PB04,và tiến hành fix gap tiếp theo”. [PB03-B03](approved/PB03/B03/REVIEW.html) và[PB04-B02](approved/PB04/B02/REVIEW.html) chọn active;106rule trước giữ nguyên target_rule,12delta chung/6trace kế thừa/14data/18audit/62native nguyên byte.
- Phê duyệt đúng subset đã trình, giữ source gaps SRC-09/PA49/Page More/OEM hidden schema và dependencies. PB08/C27 vàGAP07 không cascade; GAP07 vẫn REVIEW_READY/NOT_REVIEWED, C35 chỉ task08.
- Task08 DONE thiết kế. User giao task09 — PB09/PB10 Manual/Status.60product acceptance NOT_RUN;full_manual_parity=false.

## PB09 / PB10 — GAP09 đã duyệt C36

- User: “ok,duyệt GAP-09 — PB09/PB10,next gap còn lại là những gap nào”. [PB09-B04](approved/PB09/B04/REVIEW.html) và [PB10-B02](approved/PB10/B02/REVIEW.html) chọn active. MF16 CHANGED/13NEW/7inherited traces;37rule khác nguyên,16data/21audit/64native giữ byte.
- MF16 target Menu đã duyệt; danh sách OEM vẫn thiếu nguồn. MF17/P13/capability/Trace và dependencies máy thật giữ gate. SIM threshold/source/stream không thành cấu hình máy.
- Task09 DONE thiết kế. GAP07 vẫn REVIEW_READY/NOT_REVIEWED; mục kế trong kế hoạch là task10 PB12, chưa bắt đầu.60product acceptance NOT_RUN;full_manual_parity=false.

## PB12 — GAP10 đã duyệt C38

- User: “ok,duyệt , GAP-10/PB12,draft tiếp là fix gap nào”. [PB12-B02](approved/PB12/B02/REVIEW.html) active.24 rule C28 nguyên;18 mới MS25–MS42,15 data,18 audit,27 states và58 native giữ byte.
- Chốt đúng target design đã trình; OEM Wizard/history/recovery và mapping/auth/storage/hardware vẫn giữ giới hạn. Không tự Ready/Run; ACK khác source-clear/latch/reset/completion. Full manual parity=false;60 product acceptance NOT_RUN.
- Task10 DONE thiết kế. GAP11 — PB02/thư viện File Management và nhập/xuất là draft kế tiếp trong kế hoạch, chưa bắt đầu. Các package trước giữ nguyên.

## GAP11 — File Management đã duyệt C39

- User: “ok,duyệt GAP-11”. Active [PB02-B02](approved/PB02/B02/REVIEW.html),[PB05-B04](approved/PB05/B04/REVIEW.html),[PB06-B03](approved/PB06/B03/REVIEW.html).37 delta đúng bản trình:12 changed/25 new;118 rule kế thừa nguyên.22 data,22 audit mới/32 C21 lịch sử,38 states/80 native giữ byte.
- PB02 PF24/PF28–35 đổi,FM01–24 mới;PB05 PC31 đổi/PC45 mới;PB06 PD38–39 đổi. Layout/action ngoài subset giữ baseline trước. M29/M30 target commands đã duyệt, OEM source gaps vẫn mở.
- Task11 DONE thiết kế, rời pending.11/42 task đã chốt;GAP12 Transfer theo gói là task kế tiếp,chưa bắt đầu. DXF/parser/storage/auth/durability/mapping/hardware giữ giới hạn;full manual parity=false,60 product acceptance NOT_RUN. Mọi package cũ giữ nguyên.

## GAP12 — Transfer đã duyệt C40

- User: “duyệt GAP 12,tiếp tục fix gap tiếp theo”. [TRANSFER-B01](approved/TRANSFER/B01/REVIEW.html) active;34 rule/20 data/18 audit/40 states/84 native giữ byte. Các target proposals được chốt đúng bản trình;OEM SRC-07 vàdependencies/parser/storage/auth/hardware giữ giới hạn.
- Task12 DONE thiết kế,rời pending.12/42 task đã chốt. User giao tiếp GAP13 Backup/Restore cấu hình máy;không tự cấp quyền áp cấu hình lên controller. Parent C39/NM06 vàmọi package cũ giữ nguyên.60productacceptanceNOT_RUN;full_manual_parity=false.

## GAP13 — Backup / Restore đã duyệt C41

- User: “duyệt GAP-13 — Backup/Restore,fix gap tiếp theo”. [BACKUP-RESTORE-B01](approved/BACKUP-RESTORE/B01/REVIEW.html) active;32 rule/18data/16audit/40states/84native giữ byte. Target Service/binding/trust/dry-run/preimage/rollback/restart/post-verify chốt đúng bản trình;opaque DEMO không làparameter schema hoặchardware authorization.
- Task13 DONE thiết kế,rời pending.13/42 task đã chốt. User giao tiếp GAP14 Information. Mọi package cũ vàparent C33/C39/C40/NM11 giữ nguyên;source/auth/storage/durability/controller/hardware giữ giới hạn.60productacceptanceNOT_RUN;full_manual_parity=false.

## GAP14 — Information đã duyệt C42

- User: “duyệt GAP 14,tiếp tục gap tiếp”. [INFORMATION-B01](approved/INFORMATION/B01/REVIEW.html) active;24rule/11fields/12audit/24states/52native đúng byte bản trình. Version/capability/provenance/quality/read-refresh/detail/return được duyệt;DEMO/provider/auth/OS/controller/per-axis/time/trust giữ giới hạn.
- Task14 DONE thiết kế,rời pending.14/42task đã chốt. User giao tiếp GAP15 Statistics;NM08 vàmọi package cũ giữ nguyên.60product acceptance NOT_RUN;full_manual_parity=false.

## GAP15 — Statistics đã duyệt C43

- User: “duyệt GAP-15 — Statistic,tiếp tục **GAP-16 — Service Logs**.”. [STATISTICS-B01](approved/STATISTICS/B01/REVIEW.html) active;32rule/16data/14audit/32states/68native đúng byte bản trình. Lifetime/period/session/cycle/time/journal/reset/return được duyệt;DEMO/provider/auth/journal/CAS/queue/replay/timebase/rollover giữ giới hạn.
- Task15 DONE thiết kế,rời pending.15/42task đã chốt. User giao tiếp GAP16 Service Logs;NM09 vàmọi package cũ giữ nguyên.60product acceptance NOT_RUN;full_manual_parity=false.

## GAP16 — Service Logs đã duyệt C44

- User: “duyệt GAP-16,tiếp tục **GAP-17 — Parameters/Quit**.”. [SERVICE-LOGS-B01](approved/SERVICE-LOGS/B01/REVIEW.html) active;36rule/18data/14audit/32states/68native đúng byte bản trình. Service-only Logs target adaptation được duyệt;OEMdestination/NM10 OPEN/HOLD vàprovider/auth/clock/storage/export/PB12scope giữ giới hạn.
- Task16 DONE thiết kế,rời pending.16/42task đã chốt. User giao tiếp GAP17 Parameters/Quit;NM10 vàmọi package cũ giữ nguyên.60product acceptance NOT_RUN;full_manual_parity=false.

## GAP17 — Parameters / Quit đã duyệt C45

- User: “ok,duyệt GAP-17 — Parameters/Quit và check xem có thể làm draft toàn bộ các GAP còn lại 1 lần để tôi duyệt 1 lần luôn dc ko ?”. [PARAMETERS-QUIT-B01](approved/PARAMETERS-QUIT/B01/REVIEW.html) active;40 rule/20 data/16 audit/32 states/68 native đúng byte bản trình. Chốt cả Parameters và Quit contract. Real parameters NO_SCHEMA/khóa;DEMO_EDITOR/1 không là tham số máy. Quit HMI_CLOSE proposal không là Stop hoặc đóng OS/process thật.
- NM03/NM07 OPEN/HOLD và mọi parent/package cũ giữ nguyên. Production auth/schema/config journal/runtime/boot/ownership/lifecycle/owner registry/hardware giữ giới hạn. Task17 DONE thiết kế,rời pending;17/42 task đã chốt. User yêu cầu đánh giá gom draft các GAP còn lại;chưa duyệt scope mới.60 product acceptance NOT_RUN;full_manual_parity=false.

## GAP18–42 — Bộ review gộp 25 GAP còn lại đã duyệt C46 (APR-036)

- User: “ok,duyệt”. [GAP18-42-BATCH-B01](approved/GAP18-42-BATCH/B01/REVIEW.html) active (`C46/APR-036`), khép lại toàn bộ giai đoạn `inspire` / tư liệu thiết kế, nghiên cứu và kế hoạch trước khi bàn phương án code.
- Chốt đúng phạm vi bản trình D01: 25 GAP (150 rules `G18-R01`..`G42-R06`, 200 data fields, 54 tài liệu canonical, 110 ca acceptance `NOT_RUN`). 7 GAP thiết kế/nghiên cứu/nền tảng (`18–22, 24, 28`) chốt đề xuất; 5 GAP thực thi/kiểm chứng (`23, 25–27, 41`) chốt plan & tiêu chí (kết quả `NOT_RUN`); 12 nhánh mở rộng (`29–40`) giữ `DEFERRED` không dựng UI native mới; `GAP42` chốt khung `H0–H5` riêng (không quyền phần cứng).
- Toàn bộ 28 active baselines C45 (`5.540` file trong `docs/approved/`) giữ bất biến từng byte. `implementation_started=false`, `full_manual_parity=false`, `hardware_authorized=false`.

## Bản đang có hiệu lực

| ID | Trang | Structure / UI | Function map | Baseline active |
| --- | --- | --- | --- | --- |
| PB01 | Mainpage / Numerical | APPROVED | APPROVED | PB01-B03 |
| NAV-MENU | System menu navigation | APPROVED | APPROVED | NAV-MENU-B01 |
| PB02 | Programs | APPROVED | APPROVED | PB02-B02 |
| PB02-PART-MENU | Part menu (component PB02) | APPROVED | APPROVED | PB02-PART-MENU-B01 |
| PB03 | Bend List | APPROVED | APPROVED | PB03-B03 |
| PB04 | Attributes | APPROVED | APPROVED | PB04-B02 |
| PB05 | Punches | APPROVED | APPROVED | PB05-B04 |
| PB06 | Dies | APPROVED | APPROVED | PB06-B03 |
| PB07 | Materials | APPROVED | APPROVED | PB07-B02 |
| PB08 | Corrections | APPROVED | APPROVED | PB08-B01 |
| PB09 | Manual simulation | APPROVED | APPROVED | PB09-B04 |
| PB10 | Machine status | APPROVED | APPROVED | PB10-B02 |
| PB11 | Preferences | APPROVED | APPROVED | PB11-B01 |
| PB11-P1 | Preferences / Page 1 | APPROVED | APPROVED | PB11-P1-B02 |
| PB11-P2 | Preferences / Page 2 | APPROVED | APPROVED | PB11-P2-B02 |
| PB11-P3 | Preferences / Page 3 | APPROVED | APPROVED | PB11-P3-B02 |
| PB11-P4 | Preferences / Page 4 | APPROVED | APPROVED | PB11-P4-B02 |
| PB11-P5 | Preferences / Page 5 | APPROVED | APPROVED | PB11-P5-B02 |
| PB11-P6 | Preferences / Page 6 | APPROVED | APPROVED | PB11-P6-B02 |
| PB11-CLOCK | Preferences / Set clock | APPROVED | APPROVED | PB11-CLOCK-B02 |
| PB07-CUSTOM | Materials / Custom configuration | APPROVED | APPROVED | PB07-CUSTOM-B02 |
| PB12 | Messages | APPROVED | APPROVED | PB12-B02 |
| TRANSFER | Transfer / Package Import-Export | APPROVED | APPROVED | TRANSFER-B01 |
| BACKUP-RESTORE | Backup / Restore configuration | APPROVED | APPROVED | BACKUP-RESTORE-B01 |
| INFORMATION | Information / System versions and capabilities | APPROVED | APPROVED | INFORMATION-B01 |
| STATISTICS | Statistics / Machine time and cycle counters | APPROVED | APPROVED | STATISTICS-B01 |
| SERVICE-LOGS | Service Logs / Diagnostic log viewer | APPROVED | APPROVED | SERVICE-LOGS-B01 |
| PARAMETERS-QUIT | Parameters / Quit - Service editing and HMI exit | APPROVED | APPROVED | PARAMETERS-QUIT-B01 |
| GAP18-42-BATCH | GAP18–42 Combined Review (Design / Research / Plans / Deferred Scope) | APPROVED | APPROVED | GAP18-42-BATCH-B01 |

## PB12 — Messages đã duyệt C28 (lịch sử; active B02/C38)

- [PB12-B01](approved/PB12/B01/SPEC.md) chốt đúng bản so ảnh đã sửa, 24 quy tắc MS01–MS24, tám nhóm dữ liệu,17 điểm audit và29 tình huống. [Bản chốt có ảnh](approved/PB12/B01/REVIEW.html).
- Giữ nguyên58 native,6 crop popup và2 crop dải cảnh báo đã trình. Chốt các thích nghi và target rules, gồm đường dòng thông báo → PB12 tại MS01. Bằng chứng OEM về trang lịch sử/ACK/Reset, wizard index, No Axis, catalogue/mapping/recovery thật và retention vẫn giữ giới hạn đã ghi.
- Full manual parity=false. Thiết kế và kết quả kiểm bản mẫu giữ phạm vi riêng với triển khai, phần cứng và60 nghiệm thu sản phẩm NOT_RUN. PB12 rời pending. Cả12 nhóm trang đã duyệt thiết kế theo scope từng baseline.

## PB08 — Hiệu chỉnh sau chấn đã duyệt C27

- [PB08-B01](approved/PB08/B01/SPEC.md) chốt sáu luồng, CR01–CR20, tám nhóm dữ liệu và 30 ảnh VI/EN. [Bản chốt có ảnh](approved/PB08/B01/REVIEW.html).
- Chốt phạm vi Reset, Copy, mode bù và điều kiện nhập. Sáu nhóm thông báo là đầu vào cho PB12. Các phụ thuộc bộ tính, phép đo từng phía, bù chiều dày, mapping và đồng bộ máy thật vẫn mở. Nghiệm thu sản phẩm vẫn NOT_RUN.

## PB03 — Bend List đã duyệt toàn bộ bản cập nhật C26

- [PB03-B01](approved/PB03/B01/SPEC.md) active: UI/function/data APPROVED đúng bản vừa cập nhật và đối chiếu;47/47 BL01–BL47,18 nhóm dữ liệu,59 tình huống,120 native,40 điểm manual và39 nhóm nút/vùng thao tác. [Bản chốt có ảnh](approved/PB03/B01/REVIEW.html).
- Chấp thuận các thích nghi/đề xuất/subset/receipt/gate đã trình. Không nâng thành tương đương đầy đủ OEM: Menu/Part, Numerical/Attributes/Status, graphic schematic, keypad và các nút phụ/máy giữ đúng giới hạn trong báo cáo39 nhóm.
- Hidden copy fields/defaults/Reset/last-view/capacity/Page More/Semi-auto vẫn chưa xác minh. Các policy mẫu3slot/8nút, browser config storage, ngưỡng chặn hold và dữ liệu số không thành defaults, storage hoặc capability máy thật. C19/C20/C25 và mọi baseline khác giữ nguyên.
- Các target rules đã chốt không cần hỏi lại vì dependency chưa triển khai; DESIGN01 nay là đề xuất đích đã duyệt, không còn chờ duyệt. Source gaps và các mục để sau giữ rõ. Full manual parity=false;60 nghiệm thu sản phẩm NOT_RUN.
- Giữ120 native nguyên byte, không render lại khi chốt. C26 không duyệt prototype-as-is, implementation/solver/runtime/HMI/controller hoặc hardware; không cascade layout sang trang khác. PB03 rời pending; còn PB08 vàPB12.

## PB04 — Attributes đã duyệt toàn bộ C25

- [PB04-B01](approved/PB04/B01/SPEC.md) active: UI/function/data APPROVED đúng bản completion đã trình;57/57 PA01–PA57,18 nhóm dữ liệu,62 tình huống và126 native. [Bản chốt có ảnh](approved/PB04/B01/REVIEW.html).
- Chốt các target rules cho lực/crowning/counter/Step/special, gồm Hủy/lỗi/revision/nhóm/undo và các khác biệt nguồn đã ghi. Số liệu tính và capability là fixture; C25 không xác minh solver hoặc thay C19/C20/default máy.
- Giữ PA26/SRC-09 và PA49/nghĩa-vùng chạm glyph OEM chưa xác minh; duyệt phương án đích đã trình, không tự kết luận nguồn. Offset PP/bottoming chỉ fixture riêng; initial air scope không đổi. Hemming closure/tool/máy thật và motion/runtime/storage/router còn phụ thuộc kỹ thuật.
- Full manual parity=false;60acceptance sản phẩm NOT_RUN. Không duyệt prototype-as-is, implementation, HMI/controller hoặc hardware. Không cascade tới PB01/PB03/PB08/Preferences.
- PB04 rời pending. Giữ126 native nguyên byte, không render lại khi chốt. Không hỏi duyệt lại57rule chỉ vì dependency chưa thực thi.

## PB06 — Cối R2 đã duyệt C24 (lịch sử, hiện active B02/C32)

- [PB06-B01](approved/PB06/B01/SPEC.md) là bản C24 lịch sử: UI/function APPROVED,41/41 PD01–PD41,13 nhóm dữ liệu và42 điểm manual. [Bản chốt có ảnh](approved/PB06/B01/REVIEW.html).
- Giữ nguyên51 native của R2,25 tình huống và các khác biệt/giới hạn đã trình. Full manual parity=false; tải/curve, contour/V–Ve, hemming/bottoming/I/O, Replace/Transfer/File Management/DXF giữ đúng scope chỉ đọc/để sau/chưa có. Không duyệt layout mở rộng chưa trình.
- Caller return/last-used, schema/profile/auth/stopped/ACK/timeout, reference index/history/storage và solver vẫn là dependency kỹ thuật. C24 không duyệt implementation sản phẩm, HMI/runtime/controller hoặc hardware;60 acceptance vẫn NOT_RUN.
- PB06 rời pending. Không hỏi lại các rule đã chốt C24; các baseline trước giữ nguyên.

## PB05 — hồ sơ double-check đã duyệt toàn bộ C23

- [PB05-B02](approved/PB05/B02/SPEC.md) active: UI/function APPROVED, 34/34 PC01–PC34, 12 nhóm nguồn/ý nghĩa dữ liệu và 40 điểm manual. [Bản chốt có ảnh](approved/PB05/B02/REVIEW.html).
- UI kế thừa C22/PB05-B01 nguyên 43 native; B01 và các package trước giữ bất biến. Không hỏi lại các rule đã duyệt.
- Chốt đúng trạng thái chỉ đọc/để sau/chưa dựng và khoảng thiếu đã trình. Full manual parity vẫn false; không mở ngầm H1/H2/load/type/L/XS/X correction, bottoming, Replace/Transfer/File Management/DXF hoặc duyệt layout các nhánh chưa trình.
- Caller return/last-used, full revision history, schema/profile/stopped/ACK/timeout, storage/reference index/model và hardware vẫn là dependency kỹ thuật; không phải chứng nhận hiện thực từ kết quả HTML.
- PB05 rời pending. C23 không duyệt implementation sản phẩm, solver, HMI/runtime hoặc hardware; 60 acceptance sản phẩm vẫn NOT_RUN.

## PB02 — hồ sơ cập nhật đã duyệt toàn bộ C21

- [PB02-B01](approved/PB02/B01/SPEC.md) active: UI/function APPROVED, đủ 35/35 mục PF01–PF35, 12 nhóm ý nghĩa/source dữ liệu và bảng đối chiếu 32 điểm manual.
- 34 ảnh native và ảnh comparison giữ nguyên byte của bản vừa trình. Menu Part PB02-PART-MENU-B01/C13 và các baseline trước giữ nguyên.
- Các mục file manager mở rộng đang mờ/để sau được duyệt đúng trạng thái đó; không tự duyệt layout source chooser/cây thư mục/Import/Export/Move/multi-select/Transfer chưa dựng. Full manual parity vẫn false.
- Hai khoảng thiếu M29/M30 giữ gate không gán sort hoặc xóa thư mục từ ảnh. HMI/storage/IME/schema/quyền/model/controller/hardware là dependency kỹ thuật riêng. Không hỏi lại các rule đã chốt C21.

## PB11 — hoàn tất duyệt nhóm C20
- [PB11-B01](approved/PB11/B01/SPEC.md): sáu trang, hai nhánh con trong screen map và nhánh sâu Material Custom; điều hướng chung đã chốt.
- P1 giữ PB11-P1-B01/C19. P2–P6, PB07, PB11-CLOCK và PB07-CUSTOM chốt baseline B01 riêng theo C20, tổng 50 rule trang con; các gate OPEN/deferred vẫn giữ.
- Vị trí trong UI: Menu → … → Preferences; Next/Previous đi qua trang 1–6; Materials ở trang 1, Set clock ở trang 2, Custom từ … trong hàng Materials.
- Trang 6 chỉ còn Previous về trang 5; Next không đổi nghĩa thành Back. Menu là nút thoát Preferences.
- Design approval không xác minh công nghệ, motion, HMI, persistence hoặc phần cứng.

## Trạng thái máy — hoàn tất duyệt hồ sơ PB10

- [PB10-B01](approved/PB10/B01/SPEC.md) active: UI/function APPROVED, 18/18 mục và 12 ảnh native giữ nguyên byte.
- [Nguồn dữ liệu](approved/PB10/B01/DATA_SOURCES.md) đã duyệt về ý nghĩa/source plan; mapping API/register/channel, capability và ownership thực thi vẫn chưa xác minh/chọn.
- Trace để sau, analog/24V/overload giữ gate, Stop cần feedback và không force output. Các khoảng thiếu đã được ghi nhận trong bản chốt, không phải mục chờ duyệt lại.

## Manual movement — hoàn tất duyệt thiết kế

- [PB09-B03](approved/PB09/B03/SPEC.md) là baseline active: UI APPROVED, function map APPROVED, 20/20 mục. C17 duyệt nốt 15 mục; năm rule MF08–MF12 giữ nguyên C16.
- [Rule và gate máy đọc](approved/PB09/B03/FUNCTIONS.json): P13 chốt vận hành dầm theo nhóm trong bản đầu; điều khiển riêng để sau. Các slot chưa đủ capability tiếp tục mờ/chỉ đọc. MF16/MF17 giữ OPEN có gate, không còn ID chưa được duyệt thiết kế.
- Phụ thuộc motion và dữ liệu máy thật còn là việc kỹ thuật riêng; không phải phần UI/function cần hỏi duyệt lại. PB10/trang đích vẫn có scope riêng.
- PB09-B01/B02 giữ nguyên lịch sử; UI C15 và các package khác không thay đổi.

## Cấu trúc Menu hệ thống đã chốt

- [NAV-MENU-B01](approved/NAV-MENU/B01/SPEC.md): ba tầng menu, 19 mục / 20 liên kết, đường vào và policy quay lại/đóng menu; có snapshot ảnh + cây máy đọc.
- Giữ năm mục OPEN cho Quit, Parameters, Logs và scope hai customization; layout/nghiệp vụ trang con chưa duyệt. Không lấy shortcut của demo cũ thay cây đã chốt.

## Menu theo tên chương trình đã chốt

- [PB02-PART-MENU-B01](approved/PB02-PART-MENU/B01/SPEC.md): menu Part, hai ngôn ngữ, tám mục và function map.
- C13 chỉ chốt component menu. Programs/Load/New/Save as và các dialog đã trình hiện chọn riêng qua PB02-B01/C21; không cascade tới các trang chưa dựng.

## Mainpage đã chốt

- [Đặc tả PB01-B01](approved/PB01/B01/SPEC.md): quy tắc có hiệu lực và 49 mục chức năng.
- [Ảnh layout đã duyệt](approved/PB01/B01/layout.png): PB01-R2, VI/Y1–Y2, 1280 × 800.
- [Manifest và function map máy đọc](approved/PB01/B01/BASELINE.json): version, phạm vi duyệt, hash và các mục còn mở.
- [Bản đồ đối chiếu manual](drafts/v0.1/REVIEW-MAINPAGE-ACTIONS.html): tài liệu tra cứu, không thay baseline.

**Duyệt function map không phải duyệt các binding sai hiện tại của demo.** Bốn luồng phải theo bản chốt: Part → menu; Next/Add → đổi/thêm bước; Material → chọn tại chỗ; Thickness → popup đúng field. Những chức năng nguồn thiếu mapping vẫn có mục OPEN rõ ràng trong baseline.

## Thứ tự ưu tiên và cách Codex đọc

1. Đọc sổ này, chọn đúng ID màn hình và baseline active.
2. Kiểm tra hash bằng [công cụ kiểm tra chỉ đọc](tools/verify_approvals.py). Nếu baseline không khớp, báo lệch file và giữ bản chốt; không tự đổi hash để hợp thức hóa sửa đổi.
3. Đọc SPEC và mở ảnh trong package approved; dùng function map đi kèm.
4. Chỉ dùng drafts làm bản làm việc, ui-reference/manual làm bằng chứng. File lịch sử hoặc draft không được ghi đè quyết định trong baseline.
5. Trang đích/popup/keypad không tự được duyệt vì mainpage có đường dẫn đến chúng. Khi đến lượt, tạo mục duyệt riêng theo page/component/action ID.

Yêu cầu mới trực tiếp của người dùng có thể thay quyết định cũ trong phạm vi được nêu; ghi lại vào sổ và baseline mới khi được duyệt. Không hỏi lại những phần đã được duyệt. Không nâng phê duyệt hình thức thành bằng chứng kiểm thử, thuật toán, phần cứng hoặc chọn HMI.

## Trạng thái và quản lý thay đổi

- `NOT_REVIEWED`: chưa duyệt; chỉ làm draft theo nhiệm vụ được giao.
- `PARTIALLY_APPROVED`: chỉ các `approved_function_ids`/rule được chỉ rõ đã duyệt; các ID còn lại và phụ thuộc vẫn chưa chốt. Không coi toàn bộ draft là đã duyệt.
- `APPROVED`: phần thiết kế được chấp thuận trong đúng phạm vi của baseline. OPEN/dependency bên trong không được tự đoán.
- `OPEN_*`: giữ phần chưa rõ; các phần đã chốt khác vẫn có hiệu lực.
- `DEFERRED/EXCLUDED`: chức năng để sau hoặc không áp dụng trong bản đầu.
- Khi thay đổi một phần đã duyệt: sửa draft, ghi rõ action/page nào đổi, trình bản cụ thể. Sau phê duyệt tạo baseline mới, cập nhật entry active; baseline cũ chuyển lịch sử, không xóa hoặc chỉnh lại.
- Mỗi màn giữ một draft hiện hành; không tạo v1/v2/v3 cho từng sửa nhỏ. Chỉ tạo baseline khi có phê duyệt. Các file draft cũ đã có được giữ để tra cứu, không tự thu dọn/xóa.

## PB07 C29 và lịch sử

C29 chọn PB07-B02, PB07-B01/C20 giữ lịch sử. Approval này không thay PB07-CUSTOM-B01 hoặc các setting/model liên quan.

## Thư mục và vai trò

| Nơi | Vai trò |
| --- | --- |
| APPROVALS.md | Quyết định baseline nào có hiệu lực |
| approved/&lt;screen&gt;/&lt;baseline&gt;/ | Bản chốt bất biến: SPEC + ảnh + manifest/function map |
| drafts/v0.1/ | Bản làm việc để so sánh/sửa; không tự là bản đã duyệt |
| ui-reference/ và references/ | Nguồn hãng, ảnh, manual; không phải quyết định sản phẩm |
| PROJECT_STATUS.md | Tiến độ và việc đang làm; không chọn version thay sổ này |

## Lịch sử phê duyệt

Bảng tóm tắt đồng bộ với `history` trong block JSON bên dưới (đủ `APR-001/C11` đến `APR-036/C46`).

| Mã | Ngày | Phạm vi |
| --- | --- | --- |
| APR-001 / C11 | 08/11/2026 | Layout PB01-R2 approved |
| APR-002 / C12 | 08/11/2026 | Structure/UI + function map approved; freeze PB01-B01, open items explicit |
| APR-003 / C13 | 08/11/2026 | Approve part-name menu UI, entry point and its eight functions; destination screens not approved |
| APR-004 / C14 | 08/11/2026 | System menu structure, three layers, topology, entry points and target return policy only |
| APR-005 / C15 | 08/11/2026 | UI only: shown layout, labels and visual variants; all manual function behavior remains unapproved |
| APR-006 / C16 | 08/11/2026 | Approve only MF08–MF12 presented interaction rules; inherit C15 UI unchanged; remaining manual functions and motion dependencies stay open |
| APR-007 / C17 | 08/11/2026 | Approve remaining 15 design entries; PB09-B03 completes UI/function review for all 20 entries, preserving explicit unresolved/deferred/capability and motion dependencies |
| APR-008 / C18 | 08/11/2026 | Complete PB10 UI, all 18 function entries and logical data meanings/intended sources; retain explicit deferred/unverified capability and hardware mapping dependencies |
| APR-009 / C19 | 08/11/2026 | Presented page 1 UI, 18 design entries and logical data semantics only; explicit gates and destination approvals remain separate |
| APR-010 / C20 | 08/11/2026 | Approve the eight presented remaining pages, all 50 recorded page rules and shared navigation; retain all unresolved/deferred gates and C19 P1 unchanged |
| APR-011 / C21 | 09/11/2026 | Approve the entire updated PB02 dossier: presented UI, PF01–PF35, data meanings and manual audit; accept explicit deferred/open gates, not unshown File Management pages or implementation/… |
| APR-012 / C22 | 09/11/2026 | Approve presented UI only; double-check all PB05 functions against the manual before functional approval |
| APR-013 / C23 | 09/11/2026 | Approve entire double-checked PB05 dossier, 34 contracts/data/manual audit including explicit missing/deferred/technical gates; inherit C22 UI unchanged |
| APR-014 / C24 | 09/11/2026 | Entire presented PB06 R2 design dossier: 51 native images, 41 contracts, 13 logical data groups and42 manual points; read-only/deferred/missing/technical limits retained |
| APR-015 / C25 | 09/11/2026 | Entire presented PB04 completion design dossier:126 native images,62 states,57 contracts and18 logical data groups; retain accepted target proposals, source gaps, synthetic results and te… |
| APR-016 / C26 | 09/11/2026 | Entire presented PB03 update:120 native images,59 states,47 contracts,18 logical data groups,40 manual points and39 control families; approve the presented adaptations/proposals/subsets/g… |
| APR-017 / C27 | 09/11/2026 | Thiết kế PB08 Corrections đã trình: sáu luồng, 20 quy tắc CR01–CR20, tám nhóm dữ liệu, sáu nhóm thông báo và 30 ảnh VI/EN của 15 tình huống cho F5/F6. Giữ các giới hạn và phụ thuộc đã nêu… |
| APR-018 / C28 | 09/11/2026 | Toàn bộ hồ sơ PB12 đã trình sau khi sửa phần so ảnh, gồm UI,24 quy tắc MS01–MS24,8 nhóm dữ liệu,17 điểm đối chiếu,29 tình huống với58 native VI/EN,6 crop popup và2 crop dải cảnh báo. Chấp… |
| APR-019 / C29 | 10/11/2026 | Entire presented PB-GAP-01 Materials design dossier:24 rules,12 logical data groups,20 manual points,20 scenarios and42 native images; accept stated target proposals/adaptations and retai… |
| APR-020 / C30 | 10/11/2026 | Entire presented PB-GAP-02 Material Custom design dossier:28 rules,14 data groups,22 manual points,24 scenarios and50 unchanged native images; stated proposals/adaptations and retained li… |
| APR-021 / C31 | 10/11/2026 | PB-GAP-03 Punches design scope:44 rules (25 C23 inherited,9 changed,10 new),18 data groups,24 targeted audit points,32 scenarios and66 final native captures. Retained limits and data-only… |
| APR-022 / C32 | 10/11/2026 | PB-GAP-04 Dies design scope:51 rules (34 C24 inherited,7 changed,10 new),20 data groups,24 targeted audit points,36 scenarios and74 final native captures. Retained limits and data-only/tr… |
| APR-023 / C33 | 10/11/2026 | PB-GAP-05 exact five child scopes;51rules/34data/41audit/34cases/68native unchanged. No cascade to parent,P5/P6 or other pages. |
| APR-024 / C34 | 10/11/2026 | PB-GAP-06 P5/P6 and reviewed PB03 config integration only;73rules/16data/27audit/34cases/68native unchanged.38C26 rules and layout outside config inherited. No PB01/PB09 cascade. |
| APR-025 / C35 | 10/11/2026 | GAP08 presented12delta/6inherited traces,106 prior target rules unchanged,14data/18audit/62native unchanged. No GAP07/PB01/PB08 approval cascade; source gaps and technical dependencies re… |
| APR-026 / C36 | 10/11/2026 | GAP09 presented scope: MF16 changed,13 new,7 inherited traces;37 other baseline target rules unchanged;16data/21audit/64native unchanged. MF16 target approved, OEM list remains unknown; M… |
| APR-027 / C37 | 10/11/2026 | Presented GAP07 Numerical/shared input/Copy design delta. C12 inherited rules and C28 MS01 unchanged; destination layouts, OEM conflicts and technical gates retain their separate scope. U… |
| APR-027-PACKAGE / C37-PACKAGE | 10/11/2026 | B02 preserved. B03 supplies two evidence href targets;59 rules and68 native unchanged. No new design approval. |
| APR-028 / C38 | 10/11/2026 | Presented GAP10 PB12 design:18 new rules,15 logical data groups,18 audit points,27 states,58 native images;24 C28 rules inherited unchanged. Target policies approved within stated scope;… |
| APR-029 / C39 | 10/11/2026 | Presented GAP11 scope:12 changed/25 new and118 inherited exact rules;22 data,22 audit new/32 inherited,38 states/80 native images preserved. PB02 full File Management subset;PB05 PC31/PC4… |
| APR-030 / C40 | 11/11/2026 | Presented GAP12 Transfer destination:34new rules,20data,18audit,40states,84native bytes preserved. Target manifest/SHA-256/dependency/conflict/partial/rollback policies approved as presen… |
| APR-031 / C41 | 11/11/2026 | Presented GAP13 Backup/Restore destination:32 new rules,18 data,16 audit,40 states,84 native bytes preserved. Target Service/binding/trust/dry-run/preimage/rollback/restart/post-verify po… |
| APR-032 / C42 | 11/11/2026 | Presented GAP14 Information destination:24 new rules,11 data fields,12 audit,24 states,52 native bytes preserved. Read-only versions/capabilities/provenance/quality/refresh/detail/caller-… |
| APR-033 / C43 | 11/11/2026 | Presented GAP15 Statistics destination:32 new rules,16 data,14 audit,32 states,68 native bytes preserved. Lifetime/period/session,completed cycles/durations,volatile/checkpoint/powerloss… |
| APR-034 / C44 | 11/11/2026 | Presented GAP16 Service Logs target adaptation:36 new rules,18 data,14 audit,32 states,68 native bytes preserved. Service-onlysnapshot/filter/UTC/detail/exactPB12read-onlycontext,redactio… |
| APR-035 / C45 | 11/11/2026 | Presented GAP17 Parameters/Quit target proposals:40 new rules CP01-CP24/QT01-QT16,20 data,16 audit,32 states,68 native bytes preserved. Real controller/calibration/limits remain NO_SCHEMA… |
| APR-036 / C46 | 22/11/2026 | Combined D01 review bundle for GAP18-42 approved C46 (Phương án A, inspire/design/research/plan phase complete): 25 tasks, 150 rules (G18-R01..G42-R06), 200 data fields, 54 canonical deli… |

## Registry có cấu trúc

Bảng trên được tạo từ block này; validator kiểm tra hai phần khớp nhau. Đây vẫn là một file chính, không có một JSON registry thứ hai để cập nhật độc lập.

<!-- APPROVAL_REGISTRY -->
```json
{
  "schema_version": 1,
  "authority": "APPROVALS.md",
  "updated": "2026-11-22",
  "approval_is_not_implementation_test": true,
  "screens": [
    {
      "id": "PB01",
      "name": "Mainpage / Numerical",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB01-B03",
      "baseline": "approved/PB01/B03/BASELINE.json",
      "manifest_sha256": "D482A8F6A9344E0ED35771FBA8180B358D1323359837738F4057D957A07161D9",
      "open_items": [
        "A08",
        "A09",
        "A22",
        "A32",
        "A33",
        "A35",
        "A36",
        "A37",
        "A38",
        "A39",
        "A41",
        "A42"
      ],
      "approved_function_ids": [
        "A01",
        "A02",
        "A03",
        "A04",
        "A05",
        "A06",
        "A07",
        "A08",
        "A09",
        "A10",
        "A11",
        "A12",
        "A13",
        "A14",
        "A15",
        "A16",
        "A17",
        "A18",
        "A19",
        "A20",
        "A21",
        "A22",
        "A23",
        "A24",
        "A25",
        "A26",
        "A27",
        "A28",
        "A29",
        "A30",
        "A31",
        "A32",
        "A33",
        "A34",
        "A35",
        "A36",
        "A37",
        "A38",
        "A39",
        "A40",
        "A41",
        "A42",
        "A43",
        "A44",
        "A45",
        "A46",
        "A47",
        "A48",
        "A49",
        "NI01",
        "NI02",
        "NI03",
        "NI04",
        "NI05",
        "NI06",
        "NI07",
        "NI08",
        "NI09",
        "NI10"
      ],
      "unreviewed_function_ids": [],
      "design_review_complete": true,
      "full_manual_parity": false,
      "scope": "Presented GAP07 Numerical/shared input/Copy design delta. C12 inherited rules and C28 MS01 unchanged; destination layouts, OEM conflicts and technical gates retain their separate scope.",
      "deferred_function_ids": [
        "A12"
      ]
    },
    {
      "id": "NAV-MENU",
      "name": "System menu navigation",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "NAV-MENU-B01",
      "baseline": "approved/NAV-MENU/B01/BASELINE.json",
      "manifest_sha256": "81AC8AA6D1D9AF9347F25EB2472F219784236D2E10257A7EE4AAE896DB492276",
      "scope": "System menu structure, three layers, topology, entry points and target return policy only",
      "open_items": [
        "NM03",
        "NM07",
        "NM10",
        "NM18",
        "NM19"
      ]
    },
    {
      "id": "PB02",
      "name": "Programs",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB02-B02",
      "baseline": "approved/PB02/B02/BASELINE.json",
      "manifest_sha256": "A0285099C7B46C5E91087217BFFA30C63E71EF59EEE90E5A0C3BC80075C648FE",
      "scope": "Presented GAP11 PB02 subset only. Shared File Management design, logical data, navigation and DXF draft-entry contracts approved as presented; all unrelated parent layout/actions retain prior approval. M29/M30 target commands approved, OEM meanings remain unverified. No OEM format/parser, durable storage, authentication, calculation, motion or hardware acceptance.",
      "approved_function_ids": [
        "PF01",
        "PF02",
        "PF03",
        "PF04",
        "PF05",
        "PF06",
        "PF07",
        "PF08",
        "PF09",
        "PF10",
        "PF11",
        "PF12",
        "PF13",
        "PF14",
        "PF15",
        "PF16",
        "PF17",
        "PF18",
        "PF19",
        "PF20",
        "PF21",
        "PF22",
        "PF23",
        "PF24",
        "PF25",
        "PF26",
        "PF27",
        "PF28",
        "PF29",
        "PF30",
        "PF31",
        "PF32",
        "PF33",
        "PF34",
        "PF35",
        "FM01",
        "FM02",
        "FM03",
        "FM04",
        "FM05",
        "FM06",
        "FM07",
        "FM08",
        "FM09",
        "FM10",
        "FM11",
        "FM12",
        "FM13",
        "FM14",
        "FM15",
        "FM16",
        "FM17",
        "FM18",
        "FM19",
        "FM20",
        "FM21",
        "FM22",
        "FM23",
        "FM24"
      ],
      "unreviewed_function_ids": [],
      "open_items": [
        "M29",
        "M30"
      ],
      "deferred_function_ids": [],
      "design_review_complete": true,
      "full_manual_parity": false
    },
    {
      "id": "PB02-PART-MENU",
      "name": "Part menu (component PB02)",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB02-PART-MENU-B01",
      "baseline": "approved/PB02-PART-MENU/B01/BASELINE.json",
      "manifest_sha256": "961273E6F8DE16F8DFEBAFA247656FC8C86ADA05DC693E619044E780FA9EBF45",
      "parent_screen": "PB02",
      "scope": "Part-name menu only; destination layouts remain unreviewed",
      "deferred_function_ids": [
        "PM07",
        "PM08"
      ]
    },
    {
      "id": "PB03",
      "name": "Bend List",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB03-B03",
      "baseline": "approved/PB03/B03/BASELINE.json",
      "manifest_sha256": "B7630E35F15ACB56A7338D67F8D7F5A69056FBC1FF865121787C58FAF1AD7959",
      "scope": "Only presented GAP08 delta for PB03. Source gaps and technical dependencies retained. PB01/GAP07/PB08 are not approved by cascade.",
      "approved_function_ids": [
        "BL01",
        "BL02",
        "BL03",
        "BL04",
        "BL05",
        "BL06",
        "BL07",
        "BL08",
        "BL09",
        "BL10",
        "BL11",
        "BL12",
        "BL13",
        "BL14",
        "BL15",
        "BL16",
        "BL17",
        "BL18",
        "BL19",
        "BL20",
        "BL21",
        "BL22",
        "BL23",
        "BL24",
        "BL25",
        "BL26",
        "BL27",
        "BL28",
        "BL29",
        "BL30",
        "BL31",
        "BL32",
        "BL33",
        "BL34",
        "BL35",
        "BL36",
        "BL37",
        "BL38",
        "BL39",
        "BL40",
        "BL41",
        "BL42",
        "BL43",
        "BL44",
        "BL45",
        "BL46",
        "BL47",
        "LC07",
        "LC08",
        "GF01",
        "GF02",
        "GF03",
        "GF04",
        "GF05",
        "GF06",
        "GF08",
        "GF09",
        "GF12",
        "GF13"
      ],
      "unreviewed_function_ids": [],
      "open_items": [
        "BL11"
      ],
      "design_review_complete": true,
      "full_manual_parity": false,
      "technical_dependency_function_ids": [
        "BL01",
        "BL02",
        "BL03",
        "BL04",
        "BL05",
        "BL06",
        "BL07",
        "BL08",
        "BL09",
        "BL10",
        "BL11",
        "BL12",
        "BL13",
        "BL14",
        "BL15",
        "BL16",
        "BL17",
        "BL18",
        "BL19",
        "BL20",
        "BL21",
        "BL22",
        "BL23",
        "BL24",
        "BL25",
        "BL26",
        "BL27",
        "BL28",
        "BL29",
        "BL30",
        "BL31",
        "BL32",
        "BL33",
        "BL34",
        "BL35",
        "BL36",
        "BL37",
        "BL38",
        "BL39",
        "BL40",
        "BL41",
        "BL42",
        "BL43",
        "BL44",
        "BL45",
        "BL46",
        "BL47",
        "LC07",
        "LC08"
      ]
    },
    {
      "id": "PB04",
      "name": "Attributes",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB04-B02",
      "baseline": "approved/PB04/B02/BASELINE.json",
      "manifest_sha256": "521DB8231D164005F4748FD0AA0006559311CDC3913F8590B92A5B464B5C7FC0",
      "scope": "Only presented GAP08 delta for PB04. Source gaps and technical dependencies retained. PB01/GAP07/PB08 are not approved by cascade.",
      "approved_function_ids": [
        "PA01",
        "PA02",
        "PA03",
        "PA04",
        "PA05",
        "PA06",
        "PA07",
        "PA08",
        "PA09",
        "PA10",
        "PA11",
        "PA12",
        "PA13",
        "PA14",
        "PA15",
        "PA16",
        "PA17",
        "PA18",
        "PA19",
        "PA20",
        "PA21",
        "PA22",
        "PA23",
        "PA24",
        "PA25",
        "PA26",
        "PA27",
        "PA28",
        "PA29",
        "PA30",
        "PA31",
        "PA32",
        "PA33",
        "PA34",
        "PA35",
        "PA36",
        "PA37",
        "PA38",
        "PA39",
        "PA40",
        "PA41",
        "PA42",
        "PA43",
        "PA44",
        "PA45",
        "PA46",
        "PA47",
        "PA48",
        "PA49",
        "PA50",
        "PA51",
        "PA52",
        "PA53",
        "PA54",
        "PA55",
        "PA56",
        "PA57",
        "GF04",
        "GF05",
        "GF08",
        "GF09",
        "GF10",
        "GF11",
        "GF12",
        "GF13"
      ],
      "unreviewed_function_ids": [],
      "open_items": [
        "PA26",
        "PA49"
      ],
      "design_review_complete": true,
      "full_manual_parity": false
    },
    {
      "id": "PB05",
      "name": "Punches",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB05-B04",
      "baseline": "approved/PB05/B04/BASELINE.json",
      "manifest_sha256": "B9A1CA27ECB7B90DFF28AE5220D37FFDC5F6895E1EA473A4378629C1DF48F2FF",
      "scope": "Presented GAP11 PB05 subset only. Shared File Management design, logical data, navigation and DXF draft-entry contracts approved as presented; all unrelated parent layout/actions retain prior approval. M29/M30 target commands approved, OEM meanings remain unverified. No OEM format/parser, durable storage, authentication, calculation, motion or hardware acceptance.",
      "approved_function_ids": [
        "PC01",
        "PC02",
        "PC03",
        "PC04",
        "PC05",
        "PC06",
        "PC07",
        "PC08",
        "PC09",
        "PC10",
        "PC11",
        "PC12",
        "PC13",
        "PC14",
        "PC15",
        "PC16",
        "PC17",
        "PC18",
        "PC19",
        "PC20",
        "PC21",
        "PC22",
        "PC23",
        "PC24",
        "PC25",
        "PC26",
        "PC27",
        "PC28",
        "PC29",
        "PC30",
        "PC31",
        "PC32",
        "PC33",
        "PC34",
        "PC35",
        "PC36",
        "PC37",
        "PC38",
        "PC39",
        "PC40",
        "PC41",
        "PC42",
        "PC43",
        "PC44",
        "PC45"
      ],
      "unreviewed_function_ids": [],
      "design_review_complete": true,
      "deferred_function_ids": [
        "PC12",
        "PC32"
      ],
      "full_manual_parity": false
    },
    {
      "id": "PB06",
      "name": "Dies",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB06-B03",
      "baseline": "approved/PB06/B03/BASELINE.json",
      "manifest_sha256": "B57627484D248E806BA08D2DC8B3EFE73F3B9BBF757B784B86CE98D72BE53069",
      "scope": "Presented GAP11 PB06 subset only. Shared File Management design, logical data, navigation and DXF draft-entry contracts approved as presented; all unrelated parent layout/actions retain prior approval. M29/M30 target commands approved, OEM meanings remain unverified. No OEM format/parser, durable storage, authentication, calculation, motion or hardware acceptance.",
      "approved_function_ids": [
        "PD01",
        "PD02",
        "PD03",
        "PD04",
        "PD05",
        "PD06",
        "PD07",
        "PD08",
        "PD09",
        "PD10",
        "PD11",
        "PD12",
        "PD13",
        "PD14",
        "PD15",
        "PD16",
        "PD17",
        "PD18",
        "PD19",
        "PD20",
        "PD21",
        "PD22",
        "PD23",
        "PD24",
        "PD25",
        "PD26",
        "PD27",
        "PD28",
        "PD29",
        "PD30",
        "PD31",
        "PD32",
        "PD33",
        "PD34",
        "PD35",
        "PD36",
        "PD37",
        "PD38",
        "PD39",
        "PD40",
        "PD41",
        "PD42",
        "PD43",
        "PD44",
        "PD45",
        "PD46",
        "PD47",
        "PD48",
        "PD49",
        "PD50",
        "PD51"
      ],
      "unreviewed_function_ids": [],
      "deferred_function_ids": [
        "PD11",
        "PD13",
        "PD37"
      ],
      "read_only_function_ids": [
        "PD12",
        "PD14"
      ],
      "gated_function_ids": [
        "PD10",
        "PD40"
      ],
      "design_review_complete": true,
      "full_manual_parity": false
    },
    {
      "id": "PB07",
      "name": "Materials",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB07-B02",
      "baseline": "approved/PB07/B02/BASELINE.json",
      "manifest_sha256": "B4CF8A7E884A798A6F48BE49609E5496AA05BA177537B4502C42D53EDC9112C8",
      "approved_function_ids": [
        "PB07-table",
        "PB07-add",
        "PB07-delete",
        "PB07-custom",
        "ML05",
        "ML06",
        "ML07",
        "ML08",
        "ML09",
        "ML10",
        "ML11",
        "ML12",
        "ML13",
        "ML14",
        "ML15",
        "ML16",
        "ML17",
        "ML18",
        "ML19",
        "ML20",
        "ML21",
        "ML22",
        "ML23",
        "ML24"
      ],
      "unreviewed_function_ids": [],
      "open_items": [
        "Chưa có ảnh OEM của popup thêm/sửa/xóa Materials, các dialog và guard mới là target proposals.",
        "Chưa có auth, storage/reference-index transaction, history retention, router sản phẩm hoặc mapping controller.",
        "Chưa chọn HMI/runtime/IME native. Viewport chỉ là khung review tạm.",
        "Chưa tính DIN6935, góc–độ sâu/springback/thickness compensation. Custom editor thuộc task02.",
        "Luồng cập nhật material snapshot và invalidation ở PB01/PB04 mới là hợp đồng tích hợp, chưa triển khai.",
        "Context Custom và Preferences là ảnh nền approved với hotspot return trong mẫu, không là nghiệm thu các trang đó.",
        "Dấu ✓ trong ảnh nguồn chưa xác minh nghĩa toggle, không tạo chức năng bật/tắt vật liệu.",
        "Product acceptance 60 ca vẫn NOT_RUN, không có hardware authorization."
      ],
      "design_review_complete": true,
      "full_manual_parity": false,
      "scope": "Entire presented PB-GAP-01 Materials design dossier:24 rules,12 logical data groups,20 manual points,20 scenarios and42 native images; accept stated target proposals/adaptations and retained limits"
    },
    {
      "id": "PB08",
      "name": "Corrections",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB08-B01",
      "baseline": "approved/PB08/B01/BASELINE.json",
      "manifest_sha256": "F7B06B8830442F2E5E64CD92D6BCA25AC26CC2485CE5F4410D468A5AB8BD896E",
      "approved_function_ids": [
        "CR01",
        "CR02",
        "CR03",
        "CR04",
        "CR05",
        "CR06",
        "CR07",
        "CR08",
        "CR09",
        "CR10",
        "CR11",
        "CR12",
        "CR13",
        "CR14",
        "CR15",
        "CR16",
        "CR17",
        "CR18",
        "CR19",
        "CR20"
      ],
      "unreviewed_function_ids": [],
      "design_review_complete": true,
      "full_manual_parity": false,
      "scope": "Thiết kế PB08 Corrections đã trình: sáu luồng, 20 quy tắc CR01–CR20, tám nhóm dữ liệu, sáu nhóm thông báo và 30 ảnh VI/EN của 15 tình huống cho F5/F6. Giữ các giới hạn và phụ thuộc đã nêu trong hồ sơ."
    },
    {
      "id": "PB09",
      "name": "Manual simulation",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB09-B04",
      "baseline": "approved/PB09/B04/BASELINE.json",
      "manifest_sha256": "626F07782D06088510B7A008BA86CD73CFCC0D69F69EA6A903CB819C6D2E8750",
      "scope": "Only presented GAP09 PB09 design delta. MF16 target popup is approved; OEM list remains unknown. MF17, capability, Trace and hardware gates remain. No GAP07/PB01 or NAV-MENU approval cascade.",
      "approved_function_ids": [
        "MF01",
        "MF02",
        "MF03",
        "MF04",
        "MF05",
        "MF06",
        "MF07",
        "MF08",
        "MF09",
        "MF10",
        "MF11",
        "MF12",
        "MF13",
        "MF14",
        "MF15",
        "MF16",
        "MF17",
        "MF18",
        "MF19",
        "MF20",
        "MG01",
        "MG02",
        "MG03",
        "MG07",
        "MG10",
        "MG11",
        "MG12",
        "MG13"
      ],
      "unreviewed_function_ids": [],
      "open_items": [
        "MF17"
      ],
      "design_review_complete": true,
      "full_manual_parity": false,
      "source_open_items": [
        "MF16_OEM_POPUP_LIST"
      ],
      "deferred_function_ids": [
        "MF04",
        "MF05"
      ]
    },
    {
      "id": "PB10",
      "name": "Machine status",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB10-B02",
      "baseline": "approved/PB10/B02/BASELINE.json",
      "manifest_sha256": "70524FDA7A90CE1B15272D225C0D18262E03FABACA9462E0CBC4A8EBB37E5216",
      "scope": "Only presented GAP09 PB10 design delta. MF16 target popup is approved; OEM list remains unknown. MF17, capability, Trace and hardware gates remain. No GAP07/PB01 or NAV-MENU approval cascade.",
      "approved_function_ids": [
        "SF01",
        "SF02",
        "SF03",
        "SF04",
        "SF05",
        "SF06",
        "SF07",
        "SF08",
        "SF09",
        "SF10",
        "SF11",
        "SF12",
        "SF13",
        "SF14",
        "SF15",
        "SF16",
        "SF17",
        "SF18",
        "MG02",
        "MG03",
        "MG04",
        "MG05",
        "MG06",
        "MG07",
        "MG08",
        "MG09",
        "MG11",
        "MG12",
        "MG13"
      ],
      "unreviewed_function_ids": [],
      "open_items": [
        "SF07",
        "SF08",
        "SF11",
        "SF12",
        "SF17"
      ],
      "design_review_complete": true,
      "full_manual_parity": false,
      "deferred_function_ids": [
        "SF03",
        "SF04"
      ]
    },
    {
      "id": "PB11",
      "name": "Preferences",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB11-B01",
      "baseline": "approved/PB11/B01/BASELINE.json",
      "manifest_sha256": "EBE3BC8C3D15640B015D2BF6BBDDBBC083DFCF24C5BAEEA43D3F509F6D344CDE",
      "approved_children": [
        "PB11-P1",
        "PB11-P2",
        "PB11-P3",
        "PB11-P4",
        "PB11-P5",
        "PB11-P6",
        "PB11-CLOCK"
      ],
      "scope": "Six Preferences pages and shared navigation complete; explicit Materials, Set clock and Material Custom entries approved C20; OPEN/deferred gates retained",
      "approved_function_ids": [
        "PG01",
        "PG02",
        "PG03",
        "PG04",
        "PG05",
        "PG06",
        "PG07",
        "PG08"
      ],
      "unreviewed_function_ids": [],
      "open_items": [
        "PG07"
      ],
      "design_review_complete": true,
      "related_screens": [
        "PB07",
        "PB07-CUSTOM"
      ]
    },
    {
      "id": "PB11-P1",
      "name": "Preferences / Page 1",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB11-P1-B02",
      "baseline": "approved/PB11-P1/B02/BASELINE.json",
      "manifest_sha256": "25A06F72750A12E7DA6780121515821A699CDD67283A6FB3E30084A3D143C090",
      "parent_screen": "PB11",
      "approved_function_ids": [
        "UF01",
        "UF02",
        "UF03",
        "UF04",
        "UF05",
        "UF06",
        "UF07",
        "UF08",
        "UF09",
        "UF10",
        "UF11",
        "UF12",
        "UF13",
        "UF14",
        "UF15",
        "UF16",
        "UF17",
        "UF18",
        "PF01",
        "PF02"
      ],
      "unreviewed_function_ids": [],
      "open_items": [],
      "design_review_complete": true,
      "full_manual_parity": false,
      "scope": "Task05 child PB11-P1 only: layout and recorded function/data/navigation/acceptance proposals with retained dependencies. Other child scopes have separate C33 packages.",
      "technical_dependency_function_ids": [
        "UF01",
        "UF02",
        "UF03",
        "UF04",
        "UF05",
        "UF06",
        "UF07",
        "UF08",
        "UF09",
        "UF10",
        "UF11",
        "UF12",
        "UF13",
        "UF14",
        "UF15",
        "UF16",
        "UF17",
        "UF18",
        "PF01",
        "PF02"
      ]
    },
    {
      "id": "PB11-P2",
      "name": "Preferences / Page 2",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB11-P2-B02",
      "baseline": "approved/PB11-P2/B02/BASELINE.json",
      "manifest_sha256": "AA31B4BC03177B5ADADB2C01555188DB6CC049F8994176140565E83153CB06A1",
      "parent_screen": "PB11",
      "approved_function_ids": [
        "PB11-P2-clear",
        "PB11-P2-usb",
        "PB11-P2-trace",
        "PB11-P2-autotrace",
        "PB11-P2-retract",
        "PB11-P2-clock",
        "PB11-P2-touch",
        "PB11-P2-pinch",
        "PB11-P2-showup",
        "PB11-P2-upmode",
        "PF03",
        "PF04"
      ],
      "unreviewed_function_ids": [],
      "open_items": [],
      "design_review_complete": true,
      "full_manual_parity": false,
      "scope": "Task05 child PB11-P2 only: layout and recorded function/data/navigation/acceptance proposals with retained dependencies. Other child scopes have separate C33 packages.",
      "technical_dependency_function_ids": [
        "PB11-P2-clear",
        "PB11-P2-usb",
        "PB11-P2-trace",
        "PB11-P2-autotrace",
        "PB11-P2-retract",
        "PB11-P2-clock",
        "PB11-P2-touch",
        "PB11-P2-pinch",
        "PB11-P2-showup",
        "PB11-P2-upmode",
        "PF03",
        "PF04"
      ]
    },
    {
      "id": "PB11-P3",
      "name": "Preferences / Page 3",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB11-P3-B02",
      "baseline": "approved/PB11-P3/B02/BASELINE.json",
      "manifest_sha256": "3D99A20D1FE765983195EC858DAFA79B2A37042EB3818AED3EE8C79ECCB692B0",
      "parent_screen": "PB11",
      "approved_function_ids": [
        "PB11-P3-count",
        "PB11-P3-lfirst",
        "PB11-P3-indexaid",
        "PB11-P3-recalc",
        "PB11-P3-beamretract",
        "PF05",
        "PF06"
      ],
      "unreviewed_function_ids": [],
      "open_items": [],
      "design_review_complete": true,
      "full_manual_parity": false,
      "scope": "Task05 child PB11-P3 only: layout and recorded function/data/navigation/acceptance proposals with retained dependencies. Other child scopes have separate C33 packages.",
      "technical_dependency_function_ids": [
        "PB11-P3-count",
        "PB11-P3-lfirst",
        "PB11-P3-indexaid",
        "PB11-P3-recalc",
        "PB11-P3-beamretract",
        "PF05",
        "PF06"
      ]
    },
    {
      "id": "PB11-P4",
      "name": "Preferences / Page 4",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB11-P4-B02",
      "baseline": "approved/PB11-P4/B02/BASELINE.json",
      "manifest_sha256": "F74B8929AC4BBD4927F01EA3C7F9145D7F0E1C46C6ACB3F67A47AAADAFF8D6D5",
      "parent_screen": "PB11",
      "approved_function_ids": [
        "PB11-P4-partsdir",
        "PB11-P4-toolsdir",
        "PB11-P4-allownew",
        "PB11-P4-allowdefault",
        "PF07",
        "PF10"
      ],
      "unreviewed_function_ids": [],
      "open_items": [
        "PB11-P4-allownew",
        "PB11-P4-allowdefault"
      ],
      "design_review_complete": true,
      "full_manual_parity": false,
      "scope": "Task05 child PB11-P4 only: layout and recorded function/data/navigation/acceptance proposals with retained dependencies. Other child scopes have separate C33 packages.",
      "technical_dependency_function_ids": [
        "PB11-P4-partsdir",
        "PB11-P4-toolsdir",
        "PB11-P4-allownew",
        "PB11-P4-allowdefault",
        "PF07",
        "PF10"
      ]
    },
    {
      "id": "PB11-P5",
      "name": "Preferences / Page 5",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB11-P5-B02",
      "baseline": "approved/PB11-P5/B02/BASELINE.json",
      "manifest_sha256": "9ADCC005859BFDBC1536FCD788E6B2F48E5D0C928D7578AB7E665FD5F36AA145",
      "parent_screen": "PB11",
      "approved_function_ids": [
        "PB11-P5-views",
        "PB11-P5-add",
        "PB11-P5-remove",
        "PB11-P5-selected",
        "PB11-P5-available",
        "PB11-P5-transfer",
        "PB11-P5-order",
        "PB11-P5-reset",
        "LC01",
        "LC02",
        "LC03"
      ],
      "unreviewed_function_ids": [],
      "open_items": [],
      "design_review_complete": true,
      "full_manual_parity": false,
      "scope": "Task05 child PB11-P5 only: layout and recorded function/data/navigation/acceptance proposals with retained dependencies. Other child scopes have separate C34 packages.",
      "technical_dependency_function_ids": [
        "PB11-P5-views",
        "PB11-P5-add",
        "PB11-P5-remove",
        "PB11-P5-selected",
        "PB11-P5-available",
        "PB11-P5-transfer",
        "PB11-P5-order",
        "PB11-P5-reset",
        "LC01",
        "LC02",
        "LC03"
      ]
    },
    {
      "id": "PB11-P6",
      "name": "Preferences / Page 6",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB11-P6-B02",
      "baseline": "approved/PB11-P6/B02/BASELINE.json",
      "manifest_sha256": "59B81C485F8E7F17F022936C3AA06BE5544E73F92B48718C0DC4435E70DF2E8A",
      "parent_screen": "PB11",
      "approved_function_ids": [
        "PB11-P6-sets",
        "PB11-P6-add",
        "PB11-P6-remove",
        "PB11-P6-selected",
        "PB11-P6-available",
        "PB11-P6-transfer",
        "PB11-P6-order",
        "PB11-P6-reset",
        "PB11-P6-graphic",
        "PB11-P6-preview",
        "LC04",
        "LC05",
        "LC06"
      ],
      "unreviewed_function_ids": [],
      "open_items": [],
      "design_review_complete": true,
      "full_manual_parity": false,
      "scope": "Task05 child PB11-P6 only: layout and recorded function/data/navigation/acceptance proposals with retained dependencies. Other child scopes have separate C34 packages.",
      "technical_dependency_function_ids": [
        "PB11-P6-sets",
        "PB11-P6-add",
        "PB11-P6-remove",
        "PB11-P6-selected",
        "PB11-P6-available",
        "PB11-P6-transfer",
        "PB11-P6-order",
        "PB11-P6-reset",
        "PB11-P6-graphic",
        "PB11-P6-preview",
        "LC04",
        "LC05",
        "LC06"
      ]
    },
    {
      "id": "PB11-CLOCK",
      "name": "Preferences / Set clock",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB11-CLOCK-B02",
      "baseline": "approved/PB11-CLOCK/B02/BASELINE.json",
      "manifest_sha256": "811063B1FFC061729F5426653359C8A47A2288BDC08D8EBBF48526FA3E17E038",
      "parent_screen": "PB11",
      "approved_function_ids": [
        "PB11-CLOCK-fields",
        "PB11-CLOCK-up",
        "PB11-CLOCK-down",
        "PB11-CLOCK-back",
        "PF08",
        "PF09"
      ],
      "unreviewed_function_ids": [],
      "open_items": [],
      "design_review_complete": true,
      "full_manual_parity": false,
      "scope": "Task05 child PB11-CLOCK only: layout and recorded function/data/navigation/acceptance proposals with retained dependencies. Other child scopes have separate C33 packages.",
      "technical_dependency_function_ids": [
        "PB11-CLOCK-fields",
        "PB11-CLOCK-up",
        "PB11-CLOCK-down",
        "PB11-CLOCK-back",
        "PF08",
        "PF09"
      ]
    },
    {
      "id": "PB07-CUSTOM",
      "name": "Materials / Custom configuration",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB07-CUSTOM-B02",
      "baseline": "approved/PB07-CUSTOM/B02/BASELINE.json",
      "manifest_sha256": "18F0D4FD5A00F626E27B73C1C8AFC8A498F7720893906346093F8D8C3EDB9884",
      "parent_screen": "PB07",
      "approved_function_ids": [
        "PB07-CUSTOM-presets",
        "PB07-CUSTOM-springback",
        "PB07-CUSTOM-thicknessfactor",
        "PB07-CUSTOM-default",
        "PB07-CUSTOM-back",
        "CC06",
        "CC07",
        "CC08",
        "CC09",
        "CC10",
        "CC11",
        "CC12",
        "CC13",
        "CC14",
        "CC15",
        "CC16",
        "CC17",
        "CC18",
        "CC19",
        "CC20",
        "CC21",
        "CC22",
        "CC23",
        "CC24",
        "CC25",
        "CC26",
        "CC27",
        "CC28"
      ],
      "unreviewed_function_ids": [],
      "open_items": [
        "Default semantics, own/template policy, editor popup và dirty guard là target proposals, chưa có bằng chứng OEM đầy đủ.",
        "Chưa xác minh đơn vị/nghĩa factor đủ để áp dụng, raw values không là mm hoặc dimensionless đã xác nhận.",
        "Chưa engine góc–độ sâu/bù, interpolation hoặc extrapolation. Exact lookup chỉ trả dữ liệu và calculatedCorrection=null.",
        "Chưa storage/auth/transport/concurrent transaction hoặc global template editor thực.",
        "Parent Materials context chỉ đọc để kiểm route/selection, chưa app CRUD C29 tích hợp trong child.",
        "Part/calc snapshots không tự đổi. Cập nhật snapshot/invalidation từ PB01/PB04 và PB08 còn là tích hợp sau.",
        "Capacity/profile panel/IME native chưa chọn. Cột nhìn thấy không là giới hạn OEM.",
        "Full manual parity=false, 60 acceptance sản phẩm NOT_RUN, không có hardware authorization."
      ],
      "design_review_complete": true,
      "scope": "Entire presented PB-GAP-02 Material Custom design dossier:28 rules,14 data groups,22 manual points,24 scenarios and50 unchanged native images; stated proposals/adaptations and retained limits accepted",
      "full_manual_parity": false
    },
    {
      "id": "PB12",
      "name": "Messages",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PB12-B02",
      "baseline": "approved/PB12/B02/BASELINE.json",
      "manifest_sha256": "020E8D42F59A2563410C23FE7331D7B2538E762B6ED79BDE43A9E37B25411ACC",
      "approved_function_ids": [
        "MS01",
        "MS02",
        "MS03",
        "MS04",
        "MS05",
        "MS06",
        "MS07",
        "MS08",
        "MS09",
        "MS10",
        "MS11",
        "MS12",
        "MS13",
        "MS14",
        "MS15",
        "MS16",
        "MS17",
        "MS18",
        "MS19",
        "MS20",
        "MS21",
        "MS22",
        "MS23",
        "MS24",
        "MS25",
        "MS26",
        "MS27",
        "MS28",
        "MS29",
        "MS30",
        "MS31",
        "MS32",
        "MS33",
        "MS34",
        "MS35",
        "MS36",
        "MS37",
        "MS38",
        "MS39",
        "MS40",
        "MS41",
        "MS42"
      ],
      "unreviewed_function_ids": [],
      "design_review_complete": true,
      "full_manual_parity": false,
      "scope": "Presented GAP10 PB12 design:18 new rules,15 logical data groups,18 audit points,27 states,58 native images;24 C28 rules inherited unchanged. Target policies approved within stated scope; OEM/mapping/storage/auth/runtime/hardware limits remain. Destination layouts and other gaps are not approved by cascade."
    },
    {
      "id": "TRANSFER",
      "name": "Transfer / Package Import-Export",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "TRANSFER-B01",
      "baseline": "approved/TRANSFER/B01/BASELINE.json",
      "manifest_sha256": "437BC5DA5A824E99123EB847D12CB77C912DDAEEC1D0860A90B5FA0BB908CD71",
      "approved_function_ids": [
        "TR01",
        "TR02",
        "TR03",
        "TR04",
        "TR05",
        "TR06",
        "TR07",
        "TR08",
        "TR09",
        "TR10",
        "TR11",
        "TR12",
        "TR13",
        "TR14",
        "TR15",
        "TR16",
        "TR17",
        "TR18",
        "TR19",
        "TR20",
        "TR21",
        "TR22",
        "TR23",
        "TR24",
        "TR25",
        "TR26",
        "TR27",
        "TR28",
        "TR29",
        "TR30",
        "TR31",
        "TR32",
        "TR33",
        "TR34"
      ],
      "unreviewed_function_ids": [],
      "scope": "Presented GAP12 Transfer destination:34new rules,20data,18audit,40states,84native bytes preserved. Target manifest/SHA-256/dependency/conflict/partial/rollback policies approved as presented. OEM SRC-07,ZIP/parser/auth/storage/durability/calc/hardware limits remain;parent layouts/rules unchanged. No product/hardware acceptance.",
      "readiness": "APPROVED",
      "review": "approved/TRANSFER/B01/REVIEW.html"
    },
    {
      "id": "BACKUP-RESTORE",
      "name": "Backup / Restore configuration",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "BACKUP-RESTORE-B01",
      "baseline": "approved/BACKUP-RESTORE/B01/BASELINE.json",
      "manifest_sha256": "04C28AEFC7FBE9A6A3C9F62BB3C65A559F666B7B853FD4BA4D88D7FDD89A8B21",
      "approved_function_ids": [
        "BR01",
        "BR02",
        "BR03",
        "BR04",
        "BR05",
        "BR06",
        "BR07",
        "BR08",
        "BR09",
        "BR10",
        "BR11",
        "BR12",
        "BR13",
        "BR14",
        "BR15",
        "BR16",
        "BR17",
        "BR18",
        "BR19",
        "BR20",
        "BR21",
        "BR22",
        "BR23",
        "BR24",
        "BR25",
        "BR26",
        "BR27",
        "BR28",
        "BR29",
        "BR30",
        "BR31",
        "BR32"
      ],
      "unreviewed_function_ids": [],
      "readiness": "APPROVED",
      "review": "approved/BACKUP-RESTORE/B01/REVIEW.html",
      "scope": "Presented GAP13 Backup/Restore destination:32 new rules,18 data,16 audit,40 states,84 native bytes preserved. Target Service/binding/trust/dry-run/preimage/rollback/restart/post-verify policies approved as presented. Opaque DEMO tokens are not actual parameter schema;OEM/auth/storage/durability/controller/hardware limits remain. Parent layouts/rules unchanged;no product/hardware acceptance."
    },
    {
      "id": "INFORMATION",
      "name": "Information / System versions and capabilities",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "INFORMATION-B01",
      "baseline": "approved/INFORMATION/B01/BASELINE.json",
      "manifest_sha256": "BEA8F0E8CDFF496AD30B1B293D485ECEE65A6488C471428304F008990F125A86",
      "approved_function_ids": [
        "IF01",
        "IF02",
        "IF03",
        "IF04",
        "IF05",
        "IF06",
        "IF07",
        "IF08",
        "IF09",
        "IF10",
        "IF11",
        "IF12",
        "IF13",
        "IF14",
        "IF15",
        "IF16",
        "IF17",
        "IF18",
        "IF19",
        "IF20",
        "IF21",
        "IF22",
        "IF23",
        "IF24"
      ],
      "unreviewed_function_ids": [],
      "readiness": "APPROVED",
      "review": "approved/INFORMATION/B01/REVIEW.html",
      "scope": "Presented GAP14 Information destination:24 new rules,11 data fields,12 audit,24 states,52 native bytes preserved. Read-only versions/capabilities/provenance/quality/refresh/detail/caller-return target rules approved as presented. DEMO values,TTL/roles/provider/per-axis mapping/trust/OS/auth/controller remain technical dependencies. NM08 andall prior parent scopes unchanged. No product/hardware acceptance."
    },
    {
      "id": "STATISTICS",
      "name": "Statistics / Machine time and cycle counters",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "STATISTICS-B01",
      "baseline": "approved/STATISTICS/B01/BASELINE.json",
      "manifest_sha256": "423620C01A7E2303252F69B3B52E7DEC0CD6E164F582D19CF7059D7E49281112",
      "approved_function_ids": [
        "ST01",
        "ST02",
        "ST03",
        "ST04",
        "ST05",
        "ST06",
        "ST07",
        "ST08",
        "ST09",
        "ST10",
        "ST11",
        "ST12",
        "ST13",
        "ST14",
        "ST15",
        "ST16",
        "ST17",
        "ST18",
        "ST19",
        "ST20",
        "ST21",
        "ST22",
        "ST23",
        "ST24",
        "ST25",
        "ST26",
        "ST27",
        "ST28",
        "ST29",
        "ST30",
        "ST31",
        "ST32"
      ],
      "unreviewed_function_ids": [],
      "readiness": "APPROVED",
      "review": "approved/STATISTICS/B01/REVIEW.html",
      "scope": "Presented GAP15 Statistics destination:32 new rules,16 data,14 audit,32 states,68 native bytes preserved. Lifetime/period/session,completed cycles/durations,volatile/checkpoint/powerloss andperiod-only baseline reset policies approved as presented. DEMO providers,independent stopped evidence,auth/journal/CAS/queue/replay/timebase/rollover/corruptload remain technical dependencies. NM09,PB04/PB12 andall prior parent scopes unchanged. No product/hardware acceptance."
    },
    {
      "id": "SERVICE-LOGS",
      "name": "Service Logs / Diagnostic log viewer",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "SERVICE-LOGS-B01",
      "baseline": "approved/SERVICE-LOGS/B01/BASELINE.json",
      "manifest_sha256": "25CC02D08E07B13BADE61CCFDC85E5CE77A9B7B0E379185A92E8CB81D1B7D45F",
      "approved_function_ids": [
        "SL01",
        "SL02",
        "SL03",
        "SL04",
        "SL05",
        "SL06",
        "SL07",
        "SL08",
        "SL09",
        "SL10",
        "SL11",
        "SL12",
        "SL13",
        "SL14",
        "SL15",
        "SL16",
        "SL17",
        "SL18",
        "SL19",
        "SL20",
        "SL21",
        "SL22",
        "SL23",
        "SL24",
        "SL25",
        "SL26",
        "SL27",
        "SL28",
        "SL29",
        "SL30",
        "SL31",
        "SL32",
        "SL33",
        "SL34",
        "SL35",
        "SL36"
      ],
      "unreviewed_function_ids": [],
      "readiness": "APPROVED",
      "review": "approved/SERVICE-LOGS/B01/REVIEW.html",
      "scope": "Presented GAP16 Service Logs target adaptation:36 new rules,18 data,14 audit,32 states,68 native bytes preserved. Service-onlysnapshot/filter/UTC/detail/exactPB12read-onlycontext,redaction/retention/export/exact-IDdelete/rotation/receipt/reconcile policies approved as presented. OEM Logs destination andNM10 OPEN/HOLD sourcegap remain. PB12/Transfer/parents unchanged. Production collector/auth/clock/redactionpolicy/durableaudit/storage/CAS/export/hardware unverified. No product/hardware acceptance."
    },
    {
      "id": "PARAMETERS-QUIT",
      "name": "Parameters / Quit - Service editing and HMI exit",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "PARAMETERS-QUIT-B01",
      "baseline": "approved/PARAMETERS-QUIT/B01/BASELINE.json",
      "manifest_sha256": "106DA0B63DDB60132E5E2748742F5FF6F227372C4D1C86C714E5B5F15C136966",
      "approved_function_ids": [
        "CP01",
        "CP02",
        "CP03",
        "CP04",
        "CP05",
        "CP06",
        "CP07",
        "CP08",
        "CP09",
        "CP10",
        "CP11",
        "CP12",
        "CP13",
        "CP14",
        "CP15",
        "CP16",
        "CP17",
        "CP18",
        "CP19",
        "CP20",
        "CP21",
        "CP22",
        "CP23",
        "CP24",
        "QT01",
        "QT02",
        "QT03",
        "QT04",
        "QT05",
        "QT06",
        "QT07",
        "QT08",
        "QT09",
        "QT10",
        "QT11",
        "QT12",
        "QT13",
        "QT14",
        "QT15",
        "QT16"
      ],
      "unreviewed_function_ids": [],
      "readiness": "APPROVED",
      "review": "approved/PARAMETERS-QUIT/B01/REVIEW.html",
      "scope": "Presented GAP17 Parameters/Quit target proposals:40 new rules CP01-CP24/QT01-QT16,20 data,16 audit,32 states,68 native bytes preserved. Real controller/calibration/limits remain NO_SCHEMA/locked. DEMO_EDITOR/1 only tests Service/raw/validation/diff/Save/Cancel/revision/receipt/runtime/restart/audit contracts. Root-menu HMI Quit checks dirty owners/fresh independent Stopped/pending jobs/binding/ownership release/lifecycle receipts/error/unknown/reconcile;not physical Stop or real process/OS close. NM07/NM03 source OPEN/HOLD and all parent scope unchanged. Production auth/schema/config journal/CAS/storage/runtime/boot/ownership/lifecycle/owner registry/hardware unverified. Both Parameters and Quit contracts included. No product/hardware acceptance"
    },
    {
      "id": "GAP18-42-BATCH",
      "name": "GAP18–42 Combined Review (Design / Research / Plans / Deferred Scope)",
      "layout": "APPROVED",
      "functions": "APPROVED",
      "baseline_id": "GAP18-42-BATCH-B01",
      "baseline": "approved/GAP18-42-BATCH/B01/BASELINE.json",
      "manifest_sha256": "D31AC3EC71AD803446AB1352C547904804EEB6C8BA2F6B4EABE5A9DFD23BBE21",
      "approved_function_ids": [
        "G18-R01",
        "G18-R02",
        "G18-R03",
        "G18-R04",
        "G18-R05",
        "G18-R06",
        "G19-R01",
        "G19-R02",
        "G19-R03",
        "G19-R04",
        "G19-R05",
        "G19-R06",
        "G20-R01",
        "G20-R02",
        "G20-R03",
        "G20-R04",
        "G20-R05",
        "G20-R06",
        "G21-R01",
        "G21-R02",
        "G21-R03",
        "G21-R04",
        "G21-R05",
        "G21-R06",
        "G22-R01",
        "G22-R02",
        "G22-R03",
        "G22-R04",
        "G22-R05",
        "G22-R06",
        "G23-R01",
        "G23-R02",
        "G23-R03",
        "G23-R04",
        "G23-R05",
        "G23-R06",
        "G24-R01",
        "G24-R02",
        "G24-R03",
        "G24-R04",
        "G24-R05",
        "G24-R06",
        "G25-R01",
        "G25-R02",
        "G25-R03",
        "G25-R04",
        "G25-R05",
        "G25-R06",
        "G26-R01",
        "G26-R02",
        "G26-R03",
        "G26-R04",
        "G26-R05",
        "G26-R06",
        "G27-R01",
        "G27-R02",
        "G27-R03",
        "G27-R04",
        "G27-R05",
        "G27-R06",
        "G28-R01",
        "G28-R02",
        "G28-R03",
        "G28-R04",
        "G28-R05",
        "G28-R06",
        "G29-R01",
        "G29-R02",
        "G29-R03",
        "G29-R04",
        "G29-R05",
        "G29-R06",
        "G30-R01",
        "G30-R02",
        "G30-R03",
        "G30-R04",
        "G30-R05",
        "G30-R06",
        "G31-R01",
        "G31-R02",
        "G31-R03",
        "G31-R04",
        "G31-R05",
        "G31-R06",
        "G32-R01",
        "G32-R02",
        "G32-R03",
        "G32-R04",
        "G32-R05",
        "G32-R06",
        "G33-R01",
        "G33-R02",
        "G33-R03",
        "G33-R04",
        "G33-R05",
        "G33-R06",
        "G34-R01",
        "G34-R02",
        "G34-R03",
        "G34-R04",
        "G34-R05",
        "G34-R06",
        "G35-R01",
        "G35-R02",
        "G35-R03",
        "G35-R04",
        "G35-R05",
        "G35-R06",
        "G36-R01",
        "G36-R02",
        "G36-R03",
        "G36-R04",
        "G36-R05",
        "G36-R06",
        "G37-R01",
        "G37-R02",
        "G37-R03",
        "G37-R04",
        "G37-R05",
        "G37-R06",
        "G38-R01",
        "G38-R02",
        "G38-R03",
        "G38-R04",
        "G38-R05",
        "G38-R06",
        "G39-R01",
        "G39-R02",
        "G39-R03",
        "G39-R04",
        "G39-R05",
        "G39-R06",
        "G40-R01",
        "G40-R02",
        "G40-R03",
        "G40-R04",
        "G40-R05",
        "G40-R06",
        "G41-R01",
        "G41-R02",
        "G41-R03",
        "G41-R04",
        "G41-R05",
        "G41-R06",
        "G42-R01",
        "G42-R02",
        "G42-R03",
        "G42-R04",
        "G42-R05",
        "G42-R06"
      ],
      "unreviewed_function_ids": [],
      "readiness": "APPROVED",
      "review": "approved/GAP18-42-BATCH/B01/REVIEW.html",
      "scope": "Combined D01 review bundle for GAP18-42 approved C46 (Phương án A, inspire/design/research/plan phase complete): 25 tasks, 150 rules (G18-R01..G42-R06), 200 data fields, 54 canonical deliverables, 110 reconciled acceptance cases (NOT_RUN). 7 design/research/platform proposals (18-22, 24, 28) approved as presented; 5 execution/validation tasks (23, 25-27, 41) have plans/criteria approved only (execution NOT_RUN); 12 extension options (29-40) remain DEFERRED with no destination UI or activation; GAP42 is hardware procedure framework H0-H5 only (zero hardware authorization). All 28 C45 active baselines and 5,540 approved files unchanged. Next step: code strategy discussion before implementation.",
      "design_review_complete": true,
      "full_manual_parity": false
    }
  ],
  "history": [
    {
      "id": "APR-001",
      "decision": "C11",
      "screen": "PB01",
      "scope": "Layout PB01-R2 approved",
      "date": "2026-11-08"
    },
    {
      "id": "APR-002",
      "decision": "C12",
      "screen": "PB01",
      "scope": "Structure/UI + function map approved; freeze PB01-B01, open items explicit",
      "date": "2026-11-08"
    },
    {
      "id": "APR-003",
      "decision": "C13",
      "screen": "PB02-PART-MENU",
      "scope": "Approve part-name menu UI, entry point and its eight functions; destination screens not approved",
      "date": "2026-11-08"
    },
    {
      "id": "APR-004",
      "decision": "C14",
      "screen": "NAV-MENU",
      "scope": "System menu structure, three layers, topology, entry points and target return policy only",
      "date": "2026-11-08"
    },
    {
      "id": "APR-005",
      "decision": "C15",
      "screen": "PB09",
      "scope": "UI only: shown layout, labels and visual variants; all manual function behavior remains unapproved",
      "date": "2026-11-08"
    },
    {
      "id": "APR-006",
      "decision": "C16",
      "screen": "PB09",
      "scope": "Approve only MF08–MF12 presented interaction rules; inherit C15 UI unchanged; remaining manual functions and motion dependencies stay open",
      "date": "2026-11-08"
    },
    {
      "id": "APR-007",
      "decision": "C17",
      "screen": "PB09",
      "scope": "Approve remaining 15 design entries; PB09-B03 completes UI/function review for all 20 entries, preserving explicit unresolved/deferred/capability and motion dependencies",
      "date": "2026-11-08"
    },
    {
      "id": "APR-008",
      "decision": "C18",
      "screen": "PB10",
      "scope": "Complete PB10 UI, all 18 function entries and logical data meanings/intended sources; retain explicit deferred/unverified capability and hardware mapping dependencies",
      "date": "2026-11-08"
    },
    {
      "id": "APR-009",
      "decision": "C19",
      "screen": "PB11-P1",
      "scope": "Presented page 1 UI, 18 design entries and logical data semantics only; explicit gates and destination approvals remain separate",
      "date": "2026-11-08"
    },
    {
      "id": "APR-010",
      "decision": "C20",
      "screen": "PB11, PB11-P2–P6, PB07, PB11-CLOCK, PB07-CUSTOM",
      "scope": "Approve the eight presented remaining pages, all 50 recorded page rules and shared navigation; retain all unresolved/deferred gates and C19 P1 unchanged",
      "date": "2026-11-08"
    },
    {
      "id": "APR-011",
      "decision": "C21",
      "screen": "PB02",
      "scope": "Approve the entire updated PB02 dossier: presented UI, PF01–PF35, data meanings and manual audit; accept explicit deferred/open gates, not unshown File Management pages or implementation/hardware",
      "date": "2026-11-09",
      "evidence": "đồng ý duyệt PB02 file đã cập nhật  toàn bộ"
    },
    {
      "id": "APR-012",
      "decision": "C22",
      "screen": "PB05",
      "date": "2026-11-09",
      "scope": "Approve presented UI only; double-check all PB05 functions against the manual before functional approval",
      "evidence": "UI đã ok,nhưng cần double check lại tất cả các function của PB05 xem có khớp với manual chưa"
    },
    {
      "id": "APR-013",
      "decision": "C23",
      "screen": "PB05",
      "date": "2026-11-09",
      "baseline_id": "PB05-B02",
      "scope": "Approve entire double-checked PB05 dossier, 34 contracts/data/manual audit including explicit missing/deferred/technical gates; inherit C22 UI unchanged",
      "evidence": "ok,đồng ý duyệt toàn bộ version đã double check này"
    },
    {
      "id": "APR-014",
      "decision": "C24",
      "screen": "PB06",
      "date": "2026-11-09",
      "baseline_id": "PB06-B01",
      "scope": "Entire presented PB06 R2 design dossier: 51 native images, 41 contracts, 13 logical data groups and42 manual points; read-only/deferred/missing/technical limits retained",
      "evidence": "ok,đồng ý duyệt"
    },
    {
      "id": "APR-015",
      "decision": "C25",
      "screen": "PB04",
      "date": "2026-11-09",
      "baseline_id": "PB04-B01",
      "scope": "Entire presented PB04 completion design dossier:126 native images,62 states,57 contracts and18 logical data groups; retain accepted target proposals, source gaps, synthetic results and technical limits",
      "evidence": "đồng ý và duyệt PB04"
    },
    {
      "id": "APR-016",
      "decision": "C26",
      "screen": "PB03",
      "date": "2026-11-09",
      "baseline_id": "PB03-B01",
      "scope": "Entire presented PB03 update:120 native images,59 states,47 contracts,18 logical data groups,40 manual points and39 control families; approve the presented adaptations/proposals/subsets/gates while retaining OEM evidence gaps and technical dependencies",
      "evidence": "ok,đồng ý duyệt toàn bộ PB03 vừa được cập nhật"
    },
    {
      "id": "APR-017",
      "decision": "C27",
      "date": "2026-11-09",
      "screen": "PB08",
      "baseline_id": "PB08-B01",
      "scope": "Thiết kế PB08 Corrections đã trình: sáu luồng, 20 quy tắc CR01–CR20, tám nhóm dữ liệu, sáu nhóm thông báo và 30 ảnh VI/EN của 15 tình huống cho F5/F6. Giữ các giới hạn và phụ thuộc đã nêu trong hồ sơ.",
      "evidence": "ok,đồng ý duyệt PB08"
    },
    {
      "id": "APR-018",
      "decision": "C28",
      "date": "2026-11-09",
      "screen": "PB12",
      "baseline_id": "PB12-B01",
      "scope": "Toàn bộ hồ sơ PB12 đã trình sau khi sửa phần so ảnh, gồm UI,24 quy tắc MS01–MS24,8 nhóm dữ liệu,17 điểm đối chiếu,29 tình huống với58 native VI/EN,6 crop popup và2 crop dải cảnh báo. Chấp thuận các thích nghi, đề xuất và giới hạn đã trình.",
      "evidence": "ok,duyệt PB12"
    },
    {
      "id": "APR-019",
      "decision": "C29",
      "screen": "PB07",
      "date": "2026-11-10",
      "baseline_id": "PB07-B02",
      "scope": "Entire presented PB-GAP-01 Materials design dossier:24 rules,12 logical data groups,20 manual points,20 scenarios and42 native images; accept stated target proposals/adaptations and retained limits",
      "evidence": "duyệt PB-GAP-01 — **PB07 Materials**  ,và bắt đầu gap tiếp theo"
    },
    {
      "id": "APR-020",
      "decision": "C30",
      "screen": "PB07-CUSTOM",
      "date": "2026-11-10",
      "baseline_id": "PB07-CUSTOM-B02",
      "scope": "Entire presented PB-GAP-02 Material Custom design dossier:28 rules,14 data groups,22 manual points,24 scenarios and50 unchanged native images; stated proposals/adaptations and retained limits accepted",
      "evidence": "duyệt,PB-GAP-02 — Material Custom..và tiếp tục task fix gap tiếp theo"
    },
    {
      "id": "APR-021",
      "decision": "C31",
      "screen": "PB05",
      "date": "2026-11-10",
      "baseline_id": "PB05-B03",
      "scope": "PB-GAP-03 Punches design scope:44 rules (25 C23 inherited,9 changed,10 new),18 data groups,24 targeted audit points,32 scenarios and66 final native captures. Retained limits and data-only/transaction proposals recorded.",
      "evidence": "duyệt PB05 PP-GAP-03 và tiến hành fix gap tiếp theo"
    },
    {
      "id": "APR-022",
      "decision": "C32",
      "screen": "PB06",
      "date": "2026-11-10",
      "baseline_id": "PB06-B02",
      "scope": "PB-GAP-04 Dies design scope:51 rules (34 C24 inherited,7 changed,10 new),20 data groups,24 targeted audit points,36 scenarios and74 final native captures. Retained limits and data-only/transaction proposals recorded.",
      "evidence": "duyệt tiếp PB06,chuyển sang GAP tiếp theo"
    },
    {
      "id": "APR-023",
      "decision": "C33",
      "screen": "PB11-P1, PB11-P2, PB11-P3, PB11-P4, PB11-CLOCK",
      "baseline_ids": [
        "PB11-P1-B02",
        "PB11-P2-B02",
        "PB11-P3-B02",
        "PB11-P4-B02",
        "PB11-CLOCK-B02"
      ],
      "date": "2026-11-10",
      "evidence": "duyệt PP-GAP-05 và tiếp tục gap tiếp theo",
      "scope": "PB-GAP-05 exact five child scopes;51rules/34data/41audit/34cases/68native unchanged. No cascade to parent,P5/P6 or other pages."
    },
    {
      "id": "APR-024",
      "decision": "C34",
      "screen": "PB11-P5, PB11-P6, PB03",
      "baseline_ids": [
        "PB11-P5-B02",
        "PB11-P6-B02",
        "PB03-B02"
      ],
      "date": "2026-11-10",
      "evidence": "ok,duyệt PB-GAP-06 P5/P6,gap tiếp theo",
      "scope": "PB-GAP-06 P5/P6 and reviewed PB03 config integration only;73rules/16data/27audit/34cases/68native unchanged.38C26 rules and layout outside config inherited. No PB01/PB09 cascade."
    },
    {
      "id": "APR-025",
      "decision": "C35",
      "date": "2026-11-10",
      "screen": "PB03, PB04",
      "baseline_ids": [
        "PB03-B03",
        "PB04-B02"
      ],
      "evidence": "duyệt GAP-08 — PB03/PB04,và tiến hành fix gap tiếp theo",
      "scope": "GAP08 presented12delta/6inherited traces,106 prior target rules unchanged,14data/18audit/62native unchanged. No GAP07/PB01/PB08 approval cascade; source gaps and technical dependencies retained."
    },
    {
      "id": "APR-026",
      "decision": "C36",
      "date": "2026-11-10",
      "screen": "PB09, PB10",
      "baseline_ids": [
        "PB09-B04",
        "PB10-B02"
      ],
      "evidence": "ok,duyệt GAP-09 — PB09/PB10,next gap còn lại là những gap nào",
      "scope": "GAP09 presented scope: MF16 changed,13 new,7 inherited traces;37 other baseline target rules unchanged;16data/21audit/64native unchanged. MF16 target approved, OEM list remains unknown; MF17/capability/Trace/engineering gates retained. GAP07/PB01/NAV-MENU not approved by cascade. User asked remaining gaps; task10 not started."
    },
    {
      "id": "APR-027",
      "decision": "C37",
      "date": "2026-11-10",
      "screen": "PB01",
      "baseline_ids": [
        "PB01-B02"
      ],
      "evidence": "duyệt GAP-07 và tiến hành fix gap tiếp theo",
      "scope": "Presented GAP07 Numerical/shared input/Copy design delta. C12 inherited rules and C28 MS01 unchanged; destination layouts, OEM conflicts and technical gates retain their separate scope. User authorizes next GAP10 design work."
    },
    {
      "id": "APR-027-PACKAGE",
      "decision": "C37-PACKAGE",
      "date": "2026-11-10",
      "screen": "PB01",
      "baseline_ids": [
        "PB01-B03"
      ],
      "evidence": "Same user C37 approval; agent packaging correction only.",
      "scope": "B02 preserved. B03 supplies two evidence href targets;59 rules and68 native unchanged. No new design approval."
    },
    {
      "id": "APR-028",
      "decision": "C38",
      "date": "2026-11-10",
      "screen": "PB12",
      "baseline_ids": [
        "PB12-B02"
      ],
      "evidence": "ok,duyệt , GAP-10/PB12,draft tiếp là fix gap nào",
      "scope": "Presented GAP10 PB12 design:18 new rules,15 logical data groups,18 audit points,27 states,58 native images;24 C28 rules inherited unchanged. Target policies approved within stated scope; OEM/mapping/storage/auth/runtime/hardware limits remain. Destination layouts and other gaps are not approved by cascade. User asked which draft comes next; GAP11 identified, not started."
    },
    {
      "id": "APR-029",
      "decision": "C39",
      "date": "2026-11-10",
      "screen": "PB02, PB05, PB06",
      "baseline_ids": [
        "PB02-B02",
        "PB05-B04",
        "PB06-B03"
      ],
      "evidence": "ok,duyệt GAP-11",
      "scope": "Presented GAP11 scope:12 changed/25 new and118 inherited exact rules;22 data,22 audit new/32 inherited,38 states/80 native images preserved. PB02 full File Management subset;PB05 PC31/PC45 andPB06 PD38/PD39 entries only. M29/M30 target commands approved, OEM gaps and all technical gates remain. No parser/storage/hardware acceptance. GAP12 is next planned task, not started."
    },
    {
      "id": "APR-030",
      "decision": "C40",
      "date": "2026-11-11",
      "screen": "TRANSFER",
      "baseline_ids": [
        "TRANSFER-B01"
      ],
      "evidence": "duyệt GAP 12,tiếp tục fix gap tiếp theo",
      "scope": "Presented GAP12 Transfer destination:34new rules,20data,18audit,40states,84native bytes preserved. Target manifest/SHA-256/dependency/conflict/partial/rollback policies approved as presented. OEM SRC-07,ZIP/parser/auth/storage/durability/calc/hardware limits remain;parent layouts/rules unchanged. No product/hardware acceptance. User explicitly requests the next gap13 draft."
    },
    {
      "id": "APR-031",
      "decision": "C41",
      "date": "2026-11-11",
      "screen": "BACKUP-RESTORE",
      "baseline_ids": [
        "BACKUP-RESTORE-B01"
      ],
      "evidence": "duyệt GAP-13 — Backup/Restore,fix gap tiếp theo",
      "scope": "Presented GAP13 Backup/Restore destination:32 new rules,18 data,16 audit,40 states,84 native bytes preserved. Target Service/binding/trust/dry-run/preimage/rollback/restart/post-verify policies approved as presented. Opaque DEMO tokens are not actual parameter schema;OEM/auth/storage/durability/controller/hardware limits remain. Parent layouts/rules unchanged;no product/hardware acceptance. User explicitly requests the next GAP14 draft."
    },
    {
      "id": "APR-032",
      "decision": "C42",
      "date": "2026-11-11",
      "screen": "INFORMATION",
      "baseline_ids": [
        "INFORMATION-B01"
      ],
      "evidence": "duyệt GAP 14,tiếp tục gap tiếp",
      "scope": "Presented GAP14 Information destination:24 new rules,11 data fields,12 audit,24 states,52 native bytes preserved. Read-only versions/capabilities/provenance/quality/refresh/detail/caller-return target rules approved as presented. DEMO values,TTL/roles/provider/per-axis mapping/trust/OS/auth/controller remain technical dependencies. NM08 andall prior parent scopes unchanged. No product/hardware acceptance. User requests next GAP15 Statistics draft."
    },
    {
      "id": "APR-033",
      "decision": "C43",
      "date": "2026-11-11",
      "screen": "STATISTICS",
      "baseline_ids": [
        "STATISTICS-B01"
      ],
      "evidence": "duyệt GAP-15 — Statistic,tiếp tục **GAP-16 — Service Logs**.",
      "scope": "Presented GAP15 Statistics destination:32 new rules,16 data,14 audit,32 states,68 native bytes preserved. Lifetime/period/session,completed cycles/durations,volatile/checkpoint/powerloss andperiod-only baseline reset policies approved as presented. DEMO providers,independent stopped evidence,auth/journal/CAS/queue/replay/timebase/rollover/corruptload remain technical dependencies. NM09,PB04/PB12 andall prior parent scopes unchanged. No product/hardware acceptance. User requests next GAP16 Service Logs draft."
    },
    {
      "id": "APR-034",
      "decision": "C44",
      "date": "2026-11-11",
      "screen": "SERVICE-LOGS",
      "baseline_ids": [
        "SERVICE-LOGS-B01"
      ],
      "evidence": "duyệt GAP-16,tiếp tục **GAP-17 — Parameters/Quit**.",
      "scope": "Presented GAP16 Service Logs target adaptation:36 new rules,18 data,14 audit,32 states,68 native bytes preserved. Service-onlysnapshot/filter/UTC/detail/exactPB12read-onlycontext,redaction/retention/export/exact-IDdelete/rotation/receipt/reconcile policies approved as presented. OEM Logs destination andNM10 OPEN/HOLD sourcegap remain. PB12/Transfer/parents unchanged. Production collector/auth/clock/redactionpolicy/durableaudit/storage/CAS/export/hardware unverified. No product/hardware acceptance. User requests next GAP17 Parameters/Quit draft."
    },
    {
      "id": "APR-035",
      "decision": "C45",
      "date": "2026-11-11",
      "screen": "PARAMETERS-QUIT",
      "baseline_ids": [
        "PARAMETERS-QUIT-B01"
      ],
      "evidence": "ok,duyệt GAP-17 — Parameters/Quit và check xem có thể làm draft toàn bộ các GAP còn lại 1 lần để tôi duyệt 1 lần luôn dc ko ?",
      "scope": "Presented GAP17 Parameters/Quit target proposals:40 new rules CP01-CP24/QT01-QT16,20 data,16 audit,32 states,68 native bytes preserved. Real controller/calibration/limits remain NO_SCHEMA/locked. DEMO_EDITOR/1 only tests Service/raw/validation/diff/Save/Cancel/revision/receipt/runtime/restart/audit contracts. Root-menu HMI Quit checks dirty owners/fresh independent Stopped/pending jobs/binding/ownership release/lifecycle receipts/error/unknown/reconcile;not physical Stop or real process/OS close. NM07/NM03 source OPEN/HOLD and all parent scope unchanged. Production auth/schema/config journal/CAS/storage/runtime/boot/ownership/lifecycle/owner registry/hardware unverified. Both Parameters and Quit contracts included. No product/hardware acceptance User asks assessment of one combined draft/review for remaining GAPs;no approval of unpresented scope."
    },
    {
      "id": "APR-036",
      "decision": "C46",
      "date": "2026-11-22",
      "screen": "GAP18-42-BATCH",
      "baseline_ids": [
        "GAP18-42-BATCH-B01"
      ],
      "evidence": "ok,duyệt",
      "scope": "Combined D01 review bundle for GAP18-42 approved C46 (Phương án A, inspire/design/research/plan phase complete): 25 tasks, 150 rules (G18-R01..G42-R06), 200 data fields, 54 canonical deliverables, 110 reconciled acceptance cases (NOT_RUN). 7 design/research/platform proposals (18-22, 24, 28) approved as presented; 5 execution/validation tasks (23, 25-27, 41) have plans/criteria approved only (execution NOT_RUN); 12 extension options (29-40) remain DEFERRED with no destination UI or activation; GAP42 is hardware procedure framework H0-H5 only (zero hardware authorization). All 28 C45 active baselines and 5,540 approved files unchanged. Next step: code strategy discussion before implementation."
    }
  ],
  "draft_reviews": []
}
```

## Vị trí draft hiện hành
Bản làm việc và nguồn trình duyệt tập trung tại docs/drafts/v0.1. Mở [danh sách chờ duyệt](drafts/INDEX.html); chỉ mục được sinh từ registry trong sổ này. Các trang đã duyệt được chọn ở danh sách bản chốt, không còn là mục chờ duyệt.
Khi người dùng duyệt, chốt đúng phần đã trình vào approved/<ID>/<baseline>, cập nhật registry và sinh lại chỉ mục. Không coi việc đổi thư mục là phê duyệt mới. Các HTML cũ tại ui-spec chỉ chuyển hướng; một JSON provenance lịch sử PB01 được giữ nguyên để tham chiếu.
