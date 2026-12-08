# Chuẩn bị nghiệm thu máy thật theo phạm vi riêng — plan-hardware-acceptance

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: SEPARATE_PROCEDURE. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP42](drafts/v0.1/gap18-42/GAP-42.md). Không là kết quả thực hiện sản phẩm/máy.

## Khung procedure để duyệt,không lệnh máy

| Stage | Điều kiện vào | Evidence cần | Điều kiện dừng |
|---|---|---|---|
| H0 hồ sơ | Exactmachine/controller/firmware/drive/tool/material/safety identity | Signed config+dẫn nguồn+offline results | Bất kỳ identity/limit chưa rõ |
| H1 simulation | All mandatoryoffline cases vàcalculationdomain/tolerance quyết định | Fake event/state/error logs | Sai data/units/sign/ownership |
| H2 bench riêng | Bàn thử tách dầm,procedure riêng đã cho phép | Encoder scaling/timing/latency/fault path | Unknownfeedback/timing hoặc vượt giới hạn bench |
| H3 mechanism không tải | Safety/brake/holding/limits được người đủ chuyên môn xác nhận | ActualY1Y2/command/time/phase/skew | Vượt tolerance đã chốt,bất thường/mấtfeedback |
| H4 tải có giới hạn | Stage trước đạt,material/tool/load envelope vàoperator xác nhận | Angle/depth/skew/overshoot/error theo từng miền | Giới hạn bất kỳ vượt hoặcngười vận hành yêu cầu |
| H5 recovery | Fault scenarios đã mô phỏng vàprocedure riêng cho phép | Detection/stop/held/restart/reconcile evidence | Không xác định được trạng thái an toàn/ownership |

Mỗi stage cần một cấu hình cụ thể và quyền thực hiện riêng. Tolerances hiện lànull,machine datum/stop profile/holding strategy chưa xác minh:điều kiện này **cấm bắt đầu hardware**,không là số0. Không có số trục/tốc độ/lực mặc định để chạy. Không hướng dẫn rút encoder,chặn vít me,cắt servo hoặc tạo lệch dầm thực.

Record form:`stage,configurationHash,operator,observer,instrumentID,calibrationDate,initialState,entryApproved,step,time,observed,expectedLimit,result,abortReason,recoveryAuthority,evidenceHashes`. Chỉ đóng stage sau review bằng chứng;plan approved không là machine accepted.

## Quy tắc trình duyệt

### G42-R01 · Authorization boundary

Review of procedure framework grants no machine operation,controller writes,servo enable,homing or vendor sample execution. Actual commissioning needs separate explicit instruction for a concrete setup.

### G42-R02 · Prerequisites

Record machine/controller/firmware/SDK/drive/encoder/screw/brake/safety circuit/tool/material/fixture/datum identity;offline mandatory cases and competent operator/observer roles must be ready.

### G42-R03 · Procedure sequence

Propose document review→isolated simulation→separate bench→unloaded mechanism→bounded load steps→recovery cases. Each stage has independent entry/stop criteria and previous evidence prerequisite.

### G42-R04 · Measured criteria

Define angle/depth/synchronization/overshoot/load/timing/fault-detection tolerances from actual system and test objectives before a stage starts;null limits prohibit starting,not silently zero.

### G42-R05 · Abort and recovery

Specify physical emergency stop/manual override and safe holding/recovery from actual design. Do not assume disabling both servos holds the beam;do not induce faults on an operating beam for convenience.

### G42-R06 · Evidence and signoff

Procedure record includes configuration hashes,step/instruments/calibration/time/result/anomaly/operator decision. A completed plan is never logged as hardware acceptance or authorization.

## Hợp đồng dữ liệu

machineIdentity, configurationHash, stage, entryCriteria, stopCriteria, instrumentID, operator, result. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Procedure và cấu hình thử có thể review, các điều kiện bắt đầu/dừng và bằng chứng cần lưu đầy đủ.
- Việc hoàn tất task lập procedure không được ghi là máy đã nghiệm thu hoặc đã được cho phép vận hành.

Dependency: PB-GAP-23, PB-GAP-27, PB-GAP-28. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G42 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
