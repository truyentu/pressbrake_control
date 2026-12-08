# Manual mở rộng — Y1/Y2 độc lập và capability phụ — plan-manual-extended

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: DEFERRED_OPTION. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP39](drafts/v0.1/gap18-42/GAP-39.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G39-R01 · P13 preserved

Keep extended Manual DEFERRED. Active P13 group jog Y1/Y2 remains unchanged;this review does not enable unlock or independent side jog.

### G39-R02 · Capability choice

An explicit commissioning capability and mode would define allowed axis selection,role and verified feedback/limits;UI source alone does not establish permission.

### G39-R03 · Interlocks

Any future independent jog must specify ownership,hold/release,range,skew/load,feedback freshness and coupled Stop response from real mechanical/control design.

### G39-R04 · Force/clamp/crown

Auxiliary manual actions each require their own capability,units and request/feedback contract. No hydraulic controls copied into servo-electric machine by default.

### G39-R05 · UI concept

Record a delta from PB09 group mode with conspicuous capability/mode distinction;no current button/layout/rule is replaced.

### G39-R06 · Checks

Simulate wrong role,stale axes,one-side fault,release,Stop and mode transition;hardware procedure42 is separate before commissioning.

## Hợp đồng dữ liệu

commissioningMode, role, axisGroup, lease, skewLimit, actualEvidence, holdState, capability. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Có lựa chọn rõ cho capability mới và evidence phù hợp, không vô hiệu quyết định dầm theo nhóm đã duyệt.

Dependency: PB-GAP-09, PB-GAP-28. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G39 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
