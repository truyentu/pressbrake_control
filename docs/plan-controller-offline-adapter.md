# Hợp đồng controller, capability và feedback — offline — plan-controller-offline-adapter

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: RESEARCH_DESIGN. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP28](drafts/v0.1/gap18-42/GAP-28.md). Không là kết quả thực hiện sản phẩm/máy.

## Kết quả đọc nguồn được phép

R03 SMC600 hardwareV1.0 PDF9/in-4 có cộtSMC606 và6trục/encoder;không đủ xác định firmware boardSMC606S thực. R04 APIV1.5 PDF140/in140 định nghĩa`smc_get_encoder_unit`;PDF197/in197 liệt kê`smc_get_position_unit` và`smc_check_done`. Hai nguồn position không đồng nghĩa. PDF19/in19 có primitive online change vàcác điều kiện chế độ;không kết luận mọi primitive dùng được đồng thời trong gantry/cam. Các mẫu là tài liệu tham khảo,chưa loadDLL/chưa gọi API.

| Logical primitive | Bằng chứng | Trạng thái đích |
|---|---|---|
| Read command position | R04PDF197 | MAPPING_UNVERIFIED,không làencoder actual |
| Read encoder position | R04PDF140 | Scale/direction/timebase/ABI/axis map chưa xác minh |
| Done/state | R04PDF197 | Không tự cấp fresh physical STOPPED |
| Stop intent/completion | R04 primitive+project state contract | Timing/deceleration/holding/controller evidence còn mở |
| Y1Y2 group control | P13/VERIFY-SMC606-Y1-Y2 | Không suy hard-real-time performance từHMI hoặc bảngAPI |

Envelope đề xuất:`{token,machine,profile,session,boot,owner,capabilityRevision,inputRevision,phase,origin}`. Receipt`ACCEPTED` khác`COMPLETED`;state frame`{boot,seq,sourceMono,receiveMono,clockQuality,axes,stoppedEvidence}`. Frame sai boot/seq/source/finite/units bị loại,giữlast-known+STALE. TTL3s/timeout5s trongRAMbench không làtiming máy thật.

No live adapter in first offline integration. Fake has deterministic clock/replay and fixed SIMnamespace;không IP/serial/DLL configuration. ABI/header/library hash/bitness/calling convention vàboard/firmware,scaling,mapping,sample skew phải được xác minh trước realadapter. HMI UIthread không chạy vòng ngoài thước hoặc giữ đồng bộ dầm;ownercontroller/drive/task thực cần nghiên cứu/timing bench riêng. Thư mục reference bị loại trừ không được đọc.

## Quy tắc trình duyệt

### G28-R01 · Logical interface

Command request carries op/token/machine/profile/boot/session/owner/capability/revision;receipt separates accepted from completed. Feedback has source/timebase/sequence/quality and per-axis actual values;null is not zero.

### G28-R02 · Allowed source

R03 hardware V1.0 and R04 API V1.5 are local reference versions,not proof of a particular SMC606S firmware/SDK. API examples stay reference only;never load or execute them during design review.

### G28-R03 · Feedback source

Documented encoder read and command position are different channels. A done flag or command counter does not alone prove independently stopped physical motion. Pulse/encoder unit scaling and timestamp skew require verified mapping.

### G28-R04 · Dual-beam boundary

HMI does not run the hard real-time Y1/Y2 control loop. Identify controller/drive/outer-loop owner and prove timing/jitter/synchrony/load/fault-stop behaviour before integration. Existing P13 group jog remains active.

### G28-R05 · Fake adapter

Use deterministic fake transport/log-only in offline app. Simulated data is namespaced and unable to connect via IP/serial/DLL. Replay rejects wrong boot/sequence/op and reports disconnect/UNKNOWN distinctly.

### G28-R06 · Production gate

Real adapter remains disabled until board/firmware/library ABI/units/axis map/capability and hardware procedure are verified. Excluded dmc_motion/606bas/docs is not a research source.

## Hợp đồng dữ liệu

machineID, bootID, axisID, commandPosition, encoderPosition, sequence, timebase, capabilityRevision. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Mỗi giá trị/lệnh có nguồn và trạng thái mapping, không suy register/API từ ảnh.
- Có lỗi/timeout/feedback rõ trong offline adapter. Không thay quyền vận hành máy hoặc P13.

Dependency: PB-GAP-09, PB-GAP-10, PB-GAP-17, PB-GAP-19, PB-GAP-24. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G28 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
