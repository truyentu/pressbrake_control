# Profile 2D — TouchProfile, L-Alpha, U-W, sections — plan-profile-2d

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: DEFERRED_OPTION. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP29](drafts/v0.1/gap18-42/GAP-29.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G29-R01 · Option scope

Keep Profile2D DEFERRED;propose one contour/profile document with segment IDs and ordered topology. Sketch,L-alpha and U-W are views of the same data,not independent inconsistent parts.

### G29-R02 · Data

Store segment length/turn/units/section/frame/revision and explicit open/closed status. Reject zero-length,nonfinite,disconnected and self-intersecting geometry under declared tolerance.

### G29-R03 · Editing

Create/insert/move/delete edits a preview copy with undo/cancel. Numeric table changes regenerate the drawing;drawing changes preserve stable segment IDs and invalidate derived bends.

### G29-R04 · Conversion

Numerical↔Graphical conversion requires a loss preview and provenance;do not invent contour from only bend angles/X positions. Unsupported data remains intact in its owner.

### G29-R05 · Solver gate

Neutral radius/bend allowance,flat pattern and topology tolerances require model sources. A schematic is not a geometry engine;no hidden allowance calculator enters first Numerical release.

### G29-R06 · Future verification

Proposed UI uses sketch centre/table left/toolbar bottom consistent source;actual destination layout/native mockups are a later option dossier after capability selection. Test round-trip/topology/cancel/units before enabling.

## Hợp đồng dữ liệu

profileID, segmentID, length_mm, turn_deg, frame, topology, sectionID, geometryRevision. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Có workflow đầy đủ và dữ liệu hình học thật khi triển khai, không dùng sơ đồ PB03 để thay editor profile.

Dependency: PB-GAP-03, PB-GAP-04, PB-GAP-18. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G29 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
