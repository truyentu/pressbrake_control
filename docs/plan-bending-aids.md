# Bending aids A/H và sheet support — plan-bending-aids

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: DEFERRED_OPTION. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP36](drafts/v0.1/gap18-42/GAP-36.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G36-R01 · Mechanism required

Keep aids A/H DEFERRED. Choose mechanism/axis topology/workspace and load specification before deriving support position;do not add A/H to current profiles.

### G36-R02 · Kinematic frame

Store pivot/frame/linkage/limits/workpiece-contact geometry and calibration revision. H-only,A-only and coupled modes are capability-specific,not interchangeable.

### G36-R03 · State flow

Proposed Disabled→Prepared→Manual/Follow→Stopped/Fault distinguishes request/feedback. Synchronization is owned by control layer,not HMI animation.

### G36-R04 · Payload

Target/actual/support mode/phase/quality/timestamp have separate units and source. Unknown position/contact/load keeps operation unavailable.

### G36-R05 · UI concept

Propose mechanism drawing,qualified actual/mode and preview target;manual source illustrates alternatives and does not choose the target mechanism.

### G36-R06 · Checks

Offline singularity/workspace/contact loss/stale feedback/phase/Stop tests require a concrete mechanism oracle before enabling.

## Hợp đồng dữ liệu

mechanismID, pivotFrame, linkageRevision, A_deg, H_mm, contactState, mode, quality. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Có mô hình và cấu hình cơ khí cụ thể, không thêm trục phụ vào profile hiện hành qua ảnh nguồn.

Dependency: PB-GAP-28, PB-GAP-30. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G36 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
