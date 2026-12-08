# Stations / Advanced tools — plan-stations

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: DEFERRED_OPTION. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP33](drafts/v0.1/gap18-42/GAP-33.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G33-R01 · Station scope

Keep Stations DEFERRED. Each station stores stationID,punch/die snapshots,table-frame start/length,orientation and revision;not inferred from an empty List column.

### G33-R02 · Placement

Check finite positive lengths,known travel/bed extent and interval overlap. Tool segmentation/support/rated length are explicit;unknown geometry blocks usable assignment.

### G33-R03 · Bend assignment

Bend refers stationID+revision and workpiece position. Moving/reversing/replacing a station invalidates sequence/collision/calculation for affected bends.

### G33-R04 · Copy and Save

Copy creates new station IDs with source provenance and preview;no live alias to another part. Save/Cancel retain work/saved separation.

### G33-R05 · UI concept

Propose table top-view strip,ordered station table and positioning/advanced panel. Source VisiTouch-only availability does not establish target capability.

### G33-R06 · Checks

Verify overlap/boundary/orientation/length/tool revision/Copy and undo;station geometry must integrate29/30 before multi-tool operation.

## Hợp đồng dữ liệu

stationID, punchSnapshot, dieSnapshot, start_mm, length_mm, orientation, bendAssignment, revision. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Quản lý nhiều station có dữ liệu/kiểm tra riêng, cột Trạm trống trong List không được tính là đã có.

Dependency: PB-GAP-03, PB-GAP-04, PB-GAP-29. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G33 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
