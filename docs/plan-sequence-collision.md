# Sequence / Simulation Criteria / Bend 2D / collision — plan-sequence-collision

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: DEFERRED_OPTION. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP30](drafts/v0.1/gap18-42/GAP-30.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G30-R01 · Sequence candidate

Keep sequence/collision DEFERRED;candidate includes ordered bend IDs,orientation,tool/station/grip state,criteria revision and source geometry digest.

### G30-R02 · Manual/automatic

Manual assignment and auto solver produce the same preview schema. Solver cancellation never publishes partial sequence;no solution returns conflicts/reasons while retaining old accepted order.

### G30-R03 · Collision semantics

Define sheet/tool/machine geometry,thickness,clearance tolerance,frames and swept phases. UNKNOWN geometry is unverified,not collision-free;simple2D schematic cannot certify3D collision freedom.

### G30-R04 · Commit

Accept pins geometry/tool/material/station/criteria revisions. Any source edit marks candidate stale;recheck before publishing. Numerical target state is derived only after accepted sequence.

### G30-R05 · UI concept

Source order table/simulation centre/criteria dialog remain concept references. No solver run or destination native layout is approved in this option-scope review.

### G30-R06 · Oracle

Use separately modelled clear/intersect/tangent/near-clearance and reverse-orientation cases;record false-negative coverage before selecting algorithm or claiming supported parts.

## Hợp đồng dữ liệu

sequenceID, bendOrder, orientation, stationRevision, clearance_mm, geometryDigest, criteriaRevision, solutionQuality. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Có solver/kiểm hình học độc lập khi triển khai và kết quả giải thích được, schematic hoặc popup không được xem là đã có chức năng.

Dependency: PB-GAP-29. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G30 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
