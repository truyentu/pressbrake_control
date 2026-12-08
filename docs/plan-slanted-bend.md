# Slanted bend — Hai X độc lập — plan-slanted-bend

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: DEFERRED_OPTION. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP35](drafts/v0.1/gap18-42/GAP-35.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G35-R01 · Unavailable capability

Keep Slanted Bend DEFERRED/unavailable:current target has one motorized X,not two independent X1/X2. Never repurpose R/Z channels to satisfy the diagram.

### G35-R02 · Future geometry

A/B/C/template input has explicit datum/units/handedness and part geometry revision;only valid nondegenerate shapes proceed to preview.

### G35-R03 · Output mapping

Candidate X1/X2 requires verified dual-X kinematics,travel/contact/finger spacing and collision envelope. Missing geometry/mapping returns unavailable.

### G35-R04 · Commit

Accept pins template/tool/setup/bend/revision and capability;mode change invalidates prior targets. Cancel/error preserves existing Numerical part.

### G35-R05 · UI concept

Propose template diagram + A/B/C dimensions + separate X1/X2 preview;no native target screen or additional axis enabled by this packet.

### G35-R06 · Checks

Future oracle covers mirror/sign,degenerate triangle,wrong units,min finger spacing,travel and collision boundaries before opting in.

## Hợp đồng dữ liệu

templateID, A_mm, B_mm, C_mm, frame, X1_mm, X2_mm, capability. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Có cấu hình hai X và mô hình đã xác minh nếu mở chức năng, không ánh xạ lên X/R/Z1/Z2 hiện hành.

Dependency: PB-GAP-19, PB-GAP-28. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G35 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
