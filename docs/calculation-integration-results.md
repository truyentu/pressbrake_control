# Tích hợp bộ tính, Corrections, sự kiện và chu trình mô phỏng — calculation-integration-results

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: EXECUTION_EVIDENCE. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP26](drafts/v0.1/gap18-42/GAP-26.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G26-R01 · Calculation broker

Run immutable calculation requests off UI thread;result must match input/model/dataset/setup/version before publication. Missing engine/dataset is NEEDS_DATA/NEEDS_CALIBRATION,never a canned successful result.

### G26-R02 · Corrections integration

Apply/Reset/Copy use active PB08 scope and measurement-bound preview. Nominal,stored correction,predicted target and actual feedback remain separate fields;input invalidation clears Ready without deleting historical evidence.

### G26-R03 · Event bus

Canonical event identity includes machine/boot/source namespace/instance/cursor. PB12 owns active/latch/ACK/history,Logs stores redacted diagnostics,Statistics counts completed cycles. ACK does not clear cause or increment cycles.

### G26-R04 · Simulation cycle

Fake transport permits Idle→Preparing→Positioning→Bending→Returning→Completed only with matched evidence. StopRequested→Stopped requires distinct feedback;disconnect/unknown holds. Fake mode cannot select a live controller endpoint.

### G26-R05 · Recovery and queues

Bounded replayable event queue reports gaps/overflow,does not fabricate lost events. Submitted operations belong to service owners beyond page closure/role change;generation prevents late read responses overwriting new state.

### G26-R06 · Integration evidence

Run through multi-bend save/load/calculate/correct/abort/recover in both profiles/languages after23/25. Simulation results remain distinct from target-machine qualification and motion permission.

## Hợp đồng dữ liệu

requestToken, inputRevision, modelRevision, eventNamespace, cycleID, phase, feedbackQuality, queueGap. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Có thể tạo part, tính thật trong miền hỗ trợ, nhập góc đo, áp/reset/copy bù rồi lưu/mở lại với provenance còn đủ.
- Kết quả công nghệ thật và feedback motion mô phỏng được phân biệt, thiếu engine không trả số fixture như kết quả hợp lệ.

Dependency: PB-GAP-23, PB-GAP-25. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.
