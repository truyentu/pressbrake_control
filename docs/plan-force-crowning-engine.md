# Bộ tính — Lực, crowning và tra tải dụng cụ — plan-force-crowning-engine

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: RESEARCH_DESIGN. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP22](drafts/v0.1/gap18-42/GAP-22.md). Không là kết quả thực hiện sản phẩm/máy.

## Quyết định đầu ra có điều kiện

Không thêm lực/crowning thành yêu cầu bắt buộc chỉ vì manual hiển thị. Đề xuất `forceModel=null,crowningModel=null` cho tới khi có model/capability được chọn và kiểm. Field córeason/quality riêng;không điền42kN/0.2mm fixture.

Một model dimensional có dạng F=C*sigma*L*t²/V trong đơn vị N,mm,N/mm² **chưa xác định C hoặc miền** nên không được thực thi như model sản phẩm. Nó là checklist kiểm đơn vị,không công thức được duyệt. Sigma phải nêu tensile/yield/flow;không đổi tên420 reference thành yield. Tool capacity cần đúng N/mm theo supported length,section và góc;off-centre/stations cần nguồn riêng.

Crowning cần curve deflection/load/position cho máy và cơ cấu thực;không suy actuator mm từ bending force. Reference WILA phân biệt natural radius và tip radius,[WEB02](https://www.wilatooling.com/en-us/knowledge-innovation/knowledge-articles/v-opening). Force/crowning tests sẽ dùng nguồn vendor và ca độc lập khớp setup;sai/thiếu nguồn giữnull. Nếu capability chosen yêu cầu tool-load verification như hardgate,readiness vẫn khóa tới khi có.

## Quy tắc trình duyệt

### G22-R01 · Scope decision

First-release mandatory outputs remain angle-depth/correction. Force estimate,tool-load check and crowning each require explicit capability/model enablement;no automatic flange-X/bend-allowance expansion.

### G22-R02 · Force source

Any force model must declare material strength definition,units,V/contact geometry,length/thickness and domain. Do not silently treat the3mm reference sigma as certified yield strength or use ton labels as kN.

### G22-R03 · Tool limit

Compare required total force and force per supported tool length with the verified capacity curve for exact tool/revision/angle/section. Segmented tools and off-centre load require their own source;unknown limits remain unknown.

### G22-R04 · Crowning

Crowning actuator displacement requires machine-specific load/position/deflection calibration and capability. No conversion from force to0.2mm using an arbitrary gain;servo-electric machine does not inherit hydraulic pump/crown parameters.

### G22-R05 · Independent quality

Return force/crowning null with reason independently of angle-depth. If the selected capability requires load verification as a hard precondition,keep machine preparation blocked until it exists.

### G22-R06 · Verification plan

Compare load model against vendor data in matched units/domain;separate numerical evaluation from machine performance. Dataset/test scope is recorded before enabling either output.

## Hợp đồng dữ liệu

strengthDefinition, strength_Nmm2, force_N, capacity_Nmm, loadLength_mm, crown_mm, machineCurveRevision, qualityReason. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Có báo cáo mô hình, dữ liệu cần, miền và quyết định đầu ra nào được bật ở sản phẩm đầu.
- Không tuyên bố validated chỉ từ graph hoặc số fixture. Chỉ đầu ra được xác minh mới đưa vào engine thật.

Dependency: PB-GAP-03, PB-GAP-04, PB-GAP-05, PB-GAP-19. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G22 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
