# MPG / Teach / Bend No Axis — plan-mpg-teach

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: DEFERRED_OPTION. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP34](drafts/v0.1/gap18-42/GAP-34.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G34-R01 · MPG scope

Keep MPG/Teach DEFERRED;require actual device and capabilities. NoAxis image approved in PB12 does not permit handwheel motion.

### G34-R02 · Input mapping

Each selector position maps explicit axis/group,step/scale/direction and feedback source under binding/revision. Undefined selector or disconnected device yields NoAxis/disabled.

### G34-R03 · Ownership

Only one jog/MPG owner;lost enable/release/disconnect or Stop intent invalidates input. Re-enable requires fresh conditions,not replay of buffered wheel counts.

### G34-R04 · Teach

Teach captures qualified actual position and datum into a proposed target buffer. Apply checks profile/bend/setup/role and bounds;Cancel preserves nominal values.

### G34-R05 · UI concept

Propose selected-axis/scale/owner/qualified actual/teach preview;no real device signals or executable vendor command in this review.

### G34-R06 · Checks

Offline wheel overflow,late packet,selector bounce,NoAxis,wrong boot,deadman loss and Stop-priority cases precede any separately authorized hardware adapter.

## Hợp đồng dữ liệu

deviceID, selector, axisGroup, step_mm, direction, deadman, actualEvidence, teachCandidate. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Có workflow/capability rõ và offline tests, UI No Axis không tự trở thành điều khiển MPG.

Dependency: PB-GAP-09, PB-GAP-10, PB-GAP-28. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G34 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
