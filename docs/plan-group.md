# Group — Chuỗi chương trình — plan-group

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: DEFERRED_OPTION. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP31](drafts/v0.1/gap18-42/GAP-31.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G31-R01 · Group identity

Keep Group DEFERRED. GroupID/revision/name/comments and ordered entry IDs reference existing partID+savedRevision;Group is not a Step group and does not itself start production.

### G31-R02 · Editor

Add/remove/reorder work copy;duplicates have distinct entry IDs even when referencing one part. Portable Unicode name and explicit Save/Cancel guards apply.

### G31-R03 · Reference drift

Changed/deleted/mismatched-profile part becomes unresolved;load does not silently switch to newest revision. Resolve by explicit revision preview or remove entry.

### G31-R04 · Batch handoff

Send a frozen Group snapshot to Batch;later Group edits cannot alter an already submitted Batch. No Group action increments counts or sends motion.

### G31-R05 · UI concept

Propose name/comment header,ordered list,add/delete/up/down toolbar and Back guard. Final layout and storage integration wait for option selection.

### G31-R06 · Checks

Test SaveLoad order,duplicate references,missing part,cancel,reorder selection and snapshot recovery;failures preserve previous saved group.

## Hợp đồng dữ liệu

groupID, entryID, partID, savedPartRevision, order, name, comments, groupRevision. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Group có workflow và dữ liệu lưu riêng, không tái dùng nhầm Step group trong PB04.

Dependency: PB-GAP-11, PB-GAP-18. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G31 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
