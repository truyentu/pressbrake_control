"""Assess batching from current project scope; does not execute or approve remaining tasks."""
from pathlib import Path
import hashlib,json,re
R=Path(__file__).resolve().parents[2];D=R/'docs'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
t=read(D/'MANUAL_GAP_TASKS.json');remaining=t['tasks'][17:];assert len(remaining)==25
reg=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',(D/'APPROVALS.md').read_text(encoding='utf-8'),re.S)[1]);assert reg['history'][-1]['decision']=='C45'
assert sum(x['status']=='DONE' for x in t['tasks'])==17
# Each task gets a concrete, reviewable draft output and a distinct completion requirement.
policy={
18:('DESIGN','Luồng xuyên trang,ownership/context/revision/invalidation,delta acceptance và handoff','Diễn tập theo active baselines;không dùng receipt proxy làm tích hợp thật'),
19:('RESEARCH_DESIGN','Quy ước góc/depth/datum,dấu/đơn vị,input/output và provenance','Thiếu datum/material phải giữ missing;không gán depth thành target Y'),
20:('RESEARCH_DESIGN','So model angle-depth/springback và Step/Expand,chọn miền,forward/inverse và plan engine','Cần nguồn phương trình/oracle độc lập;không dùng số fixture làm chuẩn'),
21:('RESEARCH_DESIGN','Bù góc/đo chung hoặc hai phía/thickness,Apply/Reset/Copy và plan engine','Cần model20 và vị trí đo/setup;giữ miền chưa có dữ liệu'),
22:('RESEARCH_DESIGN','Lực/crowning/tool-load:đầu ra nào bật,nguồn/miền và plan riêng','Không tự mở scope force/crowning;actuator/machine curve chưa có không dựng giả'),
23:('EXECUTION_EVIDENCE','Dataset schema,nguồn ca chuẩn,calibration/holdout,tolerance đề xuất và plan verification','Kết quả sai số/PASS phải chạy engine với dữ liệu độc lập sau model19–21'),
24:('RESEARCH_DESIGN','So panel/runtime đúng model bằng nguồn chính thức,quyết định nền tảng và implementation plan','Đã chọn dedicated panel nhưng chưa model/runtime;phải xác minh tooling/build/interface trước code app'),
25:('EXECUTION_EVIDENCE','Plan app/data/storage/router/roles/file integration với file và lệnh theo24','Task25 là triển khai;durable persistence và build chỉ được ghi đạt sau chạy app thật'),
26:('EXECUTION_EVIDENCE','Plan nối calculator/Corrections/event/Logs/Statistics/cycle simulation','Task26 là triển khai;phụ thuộc23+25,không trả fixture như kết quả engine'),
27:('EXECUTION_EVIDENCE','Hòa giải60 ca gốc+delta18,ma trận VI/EN/profile/storage/error/native và cách lưu evidence','Product acceptance phải chạy app thật sau25/26;không duyệt trước PASS'),
28:('RESEARCH_DESIGN','Controller interface/capability/feedback/offline-adapter plan từ tài liệu được phép','Manual Leadshine bản sao có sẵn;board/firmware/SDK/units mapping cần xác minh;không dùng reference bị loại trừ'),
29:('DEFERRED_OPTION','Option Profile2D/sketch/table/sections và schema/flow/geometry/plan','Giữ DEFERRED;chưa coi bản sơ đồ là geometry editor'),
30:('DEFERRED_OPTION','Option sequence/criteria/Bend2D/collision và solver/oracle plan','Phụ thuộc29;solver/collision cần geometry đúng,không dùng schematic chứng minh'),
31:('DEFERRED_OPTION','Option Group part/order/revision/SaveLoad/Batch link','Giữ DEFERRED;Group khác Step group và không tự chạy'),
32:('DEFERRED_OPTION','Option Batch quantity/progress/interrupt/resume/recovery','Giữ DEFERRED;phụ thuộc15/26/31,tiến độ cần kiểm không lặp/bỏ sản lượng'),
33:('DEFERRED_OPTION','Option Stations/toolpairs/positions/length/assignment và geometry plan','Giữ DEFERRED;cần chọn station capability,không bật qua cột trống'),
34:('DEFERRED_OPTION','Option MPG/Teach/NoAxis ownership/input/scale/limit và adapter plan','Giữ DEFERRED;chưa chọn thiết bị/feedback,ảnh NoAxis không là điều khiển MPG'),
35:('DEFERRED_OPTION','Option slanted A-B-C/X1-X2,miền geometry và điều kiện cấu hình','Máy đích hiện không có hai X motorized độc lập;giữ unavailable/DEFERRED,không ánh xạ lên X/R/Z'),
36:('DEFERRED_OPTION','Option support A/H workspace/sync/manual/error và kinematics plan','Chưa chọn cơ cấu/capability;giữ DEFERRED,không tự thêm trục'),
37:('DEFERRED_OPTION','Option Trace channels/units/clock/trigger/zoom/export và recorder plan','Giữ DEFERRED;cần nguồn signal/sample clock/buffer cụ thể'),
38:('DEFERRED_OPTION','Option CAM/3D import/format/bend correspondence/viewer và plan','Giữ DEFERRED;cần chọn plugin/format/license,sau đó kiểm bằng nguồn hiện hành'),
39:('DEFERRED_OPTION','Option jog Y1/Y2 riêng và manual capability,delta so P13','Giữ DEFERRED;P13 jog dầm đôi theo nhóm vẫn active,không ngầm đổi'),
40:('DEFERRED_OPTION','Option hemming/bottoming/multi-die UI/data/model/capability và plan','Giữ DEFERRED;air bending là scope đầu,không dùng model air cho công nghệ khác'),
41:('EXECUTION_EVIDENCE','Closure matrix30 nhóm nguồn/G01–G10,cách chứng minh closed/open/not-applicable','Kết luận đóng gap phải dựa kết quả18/23/27 và extension được chọn;không phê duyệt full parity trước'),
42:('SEPARATE_PROCEDURE','Khung procedure máy thật,prerequisites,dữ liệu/giới hạn/thứ tự/điều kiện dừng và evidence','Procedure cụ thể cần machine/controller/tool/setup và offline results;review plan không cấp quyền chạy máy')}
rows=[]
for x in remaining:
 n=x['order'];kind,draft,gate=policy[n];rows.append(dict(id=x['id'],title=x['title'],current_status=x['status'],task_kind=x['kind'],depends_on=x['depends_on'],batch_class=kind,draft_can_present=draft,completion_gate=gate,canonical_deliverables=x['deliverables'],approval_now=False,execution_done=False))
ids={x['id'] for x in t['tasks']};assert all(dep in ids for x in remaining for dep in x['depends_on'])
sources=['APPROVALS.md','MANUAL_GAP_TASKS.json','CALCULATION_REQUIREMENTS.md','AIR_BENDING_3MM_REFERENCE.md','drafts/v0.1/HMI_CRITERIA.md','RESEARCH-SMC606-BAS.md','VERIFY-SMC606-Y1-Y2.md']
report=dict(status='ASSESSMENT_COMPLETE_NOT_A_DRAFT_BUNDLE',date='2026-11-11',based_on_decision='C45',approved_design_tasks=17,remaining_tasks=25,possible_single_design_plan_review=True,possible_preapproval_of_results=False,remaining_bundle_started=False,hardware_execution_authorized=False,full_manual_parity=False,product_acceptance='60 NOT_RUN',sources={p:sha(D/p) for p in sources},tasks=rows)
(D/'remaining-gaps-batch-assessment.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
intro='''# Đánh giá gom GAP18–42 thành một đợt review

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
'''
table='\n'.join('| '+str(int(x['id'][-2:])).zfill(2)+' · '+x['title']+' | '+x['task_kind']+' / '+x['current_status']+' | '+x['draft_can_present']+' | '+x['completion_gate']+' |' for x in rows)
tail='''

## Điều kiện để gọi bộ chung là sẵn sàng duyệt

- Mỗi GAP có phạm vi quyết định và artifact cụ thể;không dùng một trang tóm tắt chung thay toàn bộ nghiên cứu/thiết kế cần có.
- Đối chiếu source/active/target cho UI mới;native VI/EN/profile phù hợp đã capture/mở xem/kiểm link và tương tác. Thuật toán có nguồn,đơn vị/miền/oracle rõ;chưa có kết quả thì ghi đúng trạng thái.
- Panel/runtime và controller proposal có bằng chứng theo model/version được phép;không phỏng đoán API hoặc dùng nguồn bị loại trừ. Nguồn phần mềm/model/license phải xác minh hiện hành khi thực sự nghiên cứu.
- Implementation plan chỉ rõ file/interface/build/test từ runtime được chọn;acceptance plan chỉ rõ kỳ vọng và evidence cần lưu. Fixture/RAM test không thay product test.
- Ma trận25 mục đánh dấu READY/CONDITIONAL/DEFERRED theo thực tế. Một lời duyệt chỉ chốt đúng phạm vi liệt kê của revision đó;mọi nguồn thiếu,option để sau và hardware gate vẫn rõ.

**Đề xuất:** chuẩn bị một bộ review chung cho phạm vi thiết kế/kế hoạch nói trên,giữ các option29–40 ở trạng thái để sau. User có thể quyết định một lần cho phần đã trình đủ;giai đoạn triển khai sẽ thực hiện theo dependency và báo kết quả kiểm riêng. Báo kết quả không có nghĩa phải xin duyệt lại từng task không đổi scope.

Nguồn của đánh giá là tài liệu project được pin hash trong JSON đi kèm. Lượt này không làm nghiên cứu phương trình/panel/SDK hiện hành,không tạo engine/app và không kiểm máy thật. 60 product acceptance vẫn NOT_RUN;full_manual_parity=false.
'''
(D/'plan-remaining-gaps-batch-review.md').write_text(intro+table+tail,encoding='utf-8')
print(json.dumps(dict(status=report['status'],remaining=len(rows),research_design=sum(x['batch_class'] in ['DESIGN','RESEARCH_DESIGN'] for x in rows),execution_evidence=sum(x['batch_class']=='EXECUTION_EVIDENCE' for x in rows),deferred=sum(x['batch_class']=='DEFERRED_OPTION' for x in rows),separate=1),ensure_ascii=False))
