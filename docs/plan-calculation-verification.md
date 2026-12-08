# Bộ tính — Bộ dữ liệu chuẩn và kiểm chứng độc lập — plan-calculation-verification

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: EXECUTION_EVIDENCE. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP23](drafts/v0.1/gap18-42/GAP-23.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G23-R01 · Three evidence levels

Separate exact mathematical golden cases,independent published/recorded physical holdout and target-machine qualification. Passing the first does not promote the other two.

### G23-R02 · Dataset partition

Dataset carries source/licence/setup/material/tool/datum/measurement metadata. Split by specimen/setup/session before fitting;no calibration knot reused as holdout or test-result tuning without a new model version.

### G23-R03 · Error report

Record per-case depth and angle errors,max absolute,RMSE,coverage and uncertainty by domain. A mean alone cannot pass a failed boundary or unrepresented setup.

### G23-R04 · Tolerance proposal

Numerical float tolerance derives from algorithm scale;machine angle/depth tolerances remain explicit missing product requirements until agreed. Do not adopt a paper’s stated accuracy as the machine acceptance limit.

### G23-R05 · Adversarial cases

Check inverse endpoints,near-flat/acute domain,missing fields,nonmonotone knots,overflow,stale token/revision,Step count and correction sign/idempotency. Failed domain returns a typed reason.

### G23-R06 · Completion evidence

This review approves verification protocol/reference schema only. Real engine execution/holdout results and tolerance decision are required before task23 can become DONE.

## Hợp đồng dữ liệu

caseID, evidenceLevel, sourceID, partition, inputs, expected, error, toleranceStatus. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Có kết quả đối chiếu độc lập, độ phủ miền và sai số, những miền chưa chứng minh vẫn gated.
- Phân biệt kiểm chứng số học/dữ liệu với kiểm chứng máy thật. Các model lực/crowning chỉ bổ sung khi task 22 đủ điều kiện.

Dependency: PB-GAP-19, PB-GAP-20, PB-GAP-21. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G23 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
