# Batch — Số lượng, ngắt và tiếp tục — plan-batch

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: DEFERRED_OPTION. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP32](drafts/v0.1/gap18-42/GAP-32.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G32-R01 · Batch identity

Keep Batch DEFERRED. Batch work contains entryID,part/group snapshot,requested quantity,production order and notification timer owned by Batch.

### G32-R02 · Progress

Advance only from deduplicated completed-cycle and completed-part events bound to Batch run/entry/part revision. Reject REQUEST/ACK/aborted cycles;Statistics aggregate is not Batch progress source.

### G32-R03 · Interrupt/resume

Persist cursor and frozen references before exposing resumable state. Resume reconciles last cycle token to avoid repeat/loss;unknown cursor stops with review instead of guessing.

### G32-R04 · Dirty and Quit

Create/Edit/Start/Interrupt/Resume/Quit have separate prompts. Stopped feedback,pending operation and dirty owners gate exit;notification timeout does not Stop or confirm a transaction.

### G32-R05 · UI concept

Propose queue with requested/completed counts and explicit run status;Group expansion visibly previews order. Device/sequence/model gates remain independent.

### G32-R06 · Checks

Test repeated receipt,crash between cycle and checkpoint,modified referenced part,partial Group completion and restart. Task requires26/31 integration before operation.

## Hợp đồng dữ liệu

batchID, runID, entryID, requestedQty, completedQty, cycleCursor, notification_ms, recoveryState. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Có workflow dữ liệu và progress thật khi triển khai, interrupt/resume không lặp hoặc bỏ mất sản lượng.

Dependency: PB-GAP-15, PB-GAP-26, PB-GAP-31. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G32 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
