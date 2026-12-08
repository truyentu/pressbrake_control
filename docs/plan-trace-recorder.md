# Trace / Beam trace / Scope recorder — plan-trace-recorder

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: DEFERRED_OPTION. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP37](drafts/v0.1/gap18-42/GAP-37.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G37-R01 · Trace source

Keep Trace DEFERRED;recorder schema lists channelID/unit/source/clock/sample rate and revision. HMI display refresh is not controller sampling frequency.

### G37-R02 · Capture

Arm/trigger/capture/freeze/complete have explicit bounded buffer and pre/posttrigger counts. Dropped samples/time gaps/clock skew are marked,not interpolated into valid feedback.

### G37-R03 · Display

Zoom/cursor/channel visibility do not change raw samples. Axis labels distinguish command position,encoder actual and derived error;unknown calibration is shown.

### G37-R04 · Export

Export immutable capture/digest/timebase/channel metadata with redaction and role/retention gates;separate from unrestricted host logs or arbitrary paths.

### G37-R05 · UI concept

Propose source channel list,stacked plot and capture state toolbar inspired by PDF17. No actual recorder or native Trace destination is delivered in the deferred packet.

### G37-R06 · Checks

Use independent synthetic clock/signal oracle for sample count,trigger offset,wrap,gap,cursor/units and snapshot export before selecting a real collector.

## Hợp đồng dữ liệu

captureID, channelID, unit, clockID, sampleInterval, triggerIndex, gapRanges, digest. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Trace có dữ liệu và recorder thật khi triển khai, không chỉ có nút mờ hoặc ảnh đồ thị tĩnh.

Dependency: PB-GAP-09, PB-GAP-24, PB-GAP-28. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G37 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
