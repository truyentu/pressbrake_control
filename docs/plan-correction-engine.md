# Bộ tính — Bù góc, hai phía và chiều dày — plan-correction-engine

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: RESEARCH_DESIGN. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP21](drafts/v0.1/gap18-42/GAP-21.md). Không là kết quả thực hiện sản phẩm/máy.

## Phép bù được trình

1. Chọn observation O đã đo **sau nhả**,gắn bend/setup/tool/material/model/dataset revision và chiều dài/vị trí phôi. O ghi appliedDepth thật của lần đo,không suy từ nominal hiện tại.
2. Tra inverse cùng curve cho target và measured;deltaD=d(target)-d(measured). Candidate=O.appliedDepth+deltaD. ReplacementTotal=Candidate-currentNominalDepth. Preview giữ signed delta,old/new total và nguồn.
3. Recheck expected work/correction/model/setup revision và observation chưa consume. Apply ghi replacement một lần;cùng ID không cộng lần hai. Cancel giữ gốc;recompute sau stale cần observation/context thích hợp.

Với tableDEMO d4↔120°,d6↔90°,d8↔60°,target90/measured100/applied6:delta=2/3mm,candidate=20/3mm. Dấu dương nghĩa tăng penetration trong fixture,không xác định dấuY. Đây là arithmetic oracle synthetic,không số dự đoán springback máy.

Reset/Copy kế thừaPB08-B01;Copy không tạo measurement tại đích và phải tính lại theo model/setup của từng bend. Hai góc đo riêng chỉ áp dụng khi có location/coupling model;current common-angle mode không suy độ nghiêng từ một điểm. Thickness correction không giả một hệ số tuyến tính;chọn dataset/domain phù hợp hoặc trảNEEDS_CALIBRATION.

## Quy tắc trình duyệt

### G21-R01 · Measurement binding

Measurement includes observationID,bend/input/model/dataset/setup/tool/material revisions,unloaded included angle,location and applied depth. Stale/mismatched/unknown applied depth is rejected before preview.

### G21-R02 · Correction equation

Within one dataset use deltaD=inverse(alpha_target)-inverse(alpha_measured);candidateDepth=observedAppliedDepth+deltaD;replacementTotal=candidateDepth-nominalDepth. This is a bounded local bias correction proposal,not a universal springback law.

### G21-R03 · Apply once

Preview pins old correction/result/input/model/dataset revision and observation ID. Apply rechecks all and consumes that ID atomically. Repeated Apply is idempotent;new measurement needs a new identity. Cancel preserves old data.

### G21-R04 · Reset and Copy

Reset/Copy follow active PB08 rules. Reset clears scoped correction while preserving nominal/measurement provenance. Copy marks copied evidence,not a new target measurement;recompute each target using its own setup/model domain.

### G21-R05 · Two sides

One measured angle may propose common technology correction only. Independent Y1/Y2 corrections require two located observations and a validated coupling/position model;never average two angles or infer tilt from a single measurement.

### G21-R06 · Thickness and limits

CR11 thickness-correction UI remains locked;this research does not unlock it. Nominal thickness changes select matching dataset/domain;no guessed E/sigma conversion. Candidate needs verified correction/depth/synchronization bounds and datum before hardware use,even when DEMO arithmetic succeeds.

## Hợp đồng dữ liệu

observationID, appliedDepth_mm, nominalDepth_mm, replacementTotal_mm, measurementLocation, modelRevision, datasetRevision, consumedID. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Phản hồi bù không còn phụ thuộc bảng 90°/92° mẫu, mỗi kết quả có model/data/version rõ.
- Giữ Reset/Copy đã chốt và không gọi bù chép là phép đo tại đích. Bù hai phía/chiều dày chỉ hợp lệ trong miền được kiểm chứng.

Dependency: PB-GAP-02, PB-GAP-19, PB-GAP-20. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G21 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
