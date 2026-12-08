# CAM / 3D viewer và ảnh theo bend — plan-cam-3d

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: DEFERRED_OPTION. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP38](drafts/v0.1/gap18-42/GAP-38.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G38-R01 · Viewer distinction

Keep CAM/3D DEFERRED. Interactive mesh viewer and fixed per-bend CAM pictures are separate asset types;neither is a sequencing or collision solver.

### G38-R02 · Format boundary

Versioned import adapter declares accepted format/units/coordinates/bend correspondence and limits. Legacy manual plugin names are not a current compatibility claim.

### G38-R03 · Security and data

Parse within size/resource limits,validate paths/references and retain original file on rejection. Do not execute embedded scripts or resolve network assets.

### G38-R04 · Interaction

Rotate/zoom/hide machine are view state only. Asset links use bendID+geometry revision;missing/mismatched mapping shows unavailable image,not another bend’s picture.

### G38-R05 · UI concept

Propose centre viewer,bend selector and display controls;licence/plugin/current format research is an explicit gate before selecting a production library.

### G38-R06 · Checks

Future samples with known units/orientation/bend links plus unsupported/corrupt/oversize imports verify correspondence and preservation of old part.

## Hợp đồng dữ liệu

assetID, formatVersion, units, frame, bendID, geometryRevision, resourceLimit, origin. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Kết quả hiển thị có provenance/format/miền rõ, ảnh cố định không được gọi là 3D solver.

Dependency: PB-GAP-29, PB-GAP-30. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G38 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
