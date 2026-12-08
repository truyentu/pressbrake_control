# Bộ tính — Góc–độ sâu, springback và Step/Expand — plan-air-bending-engine

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: RESEARCH_DESIGN. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP20](drafts/v0.1/gap18-42/GAP-20.md). Không là kết quả thực hiện sản phẩm/máy.

## So sánh và chọn đề xuất cho bản đầu

| Hướng | Dữ liệu cần | Ưu điểm | Giới hạn / quyết định |
|---|---|---|---|
| Hình học+springback giải tích | Full contact/tool/material law | Giải thích được,ít bảng | Chưa có luật vật liệu/contact đã xác minh;giữ nghiên cứu |
| Bảng d→alpha sau nhả có miền | Các cặp đo/simulation được xác nhận cùng setup | Kiểm toán được,monotone,inverse đơn giản | **Đề xuất đầu tiên**,cần calibration/holdout độc lập |
| Hybrid / NN | Dataset rộng và validation | Có thể bù nonlinear | Chưa có weights/data phù hợp;không chọn ở bản đầu |

Nghiên cứu sơ cấp[Yu2021](https://www.mdpi.com/1996-1944/14/17/4790) xem prediction và stroke correction như hai bài toán gắn dữ liệu. Đây là bằng chứng cần xác định domain và calibration,không là implementation hoặc xác nhận công thức của project. Bảng nội suy là **target proposal của project**,không nói rằng tác giả đã chứng minh thuật toán này cho máy đích.

Với hai knot(d0,a0),(d1,a1),u=(d-d0)/(d1-d0),a=a0+u*(a1-a0);inverse d=d0+(a-a0)*(d1-d0)/(a1-a0). Điều kiện d1>d0,a1<a0,finite;chỉ trong đoạn. Giới hạn đo/uncertainty và tốc độ/thickness/lot/setup nằm trong dataset identity. Curve đổi version làm result/correction stale. Không tự fit smoothing hoặc extrapolate.

**Step/Expand:**neutral radius r_n phải được xác định từ model;beta=180-alpha;N là integer hợp lệ;delta=beta/N;chord pitch=2*r_n*sin(delta*pi/360). Arc increment=r_n*delta*pi/180;hai đại lượng không thay thế nhau. Từng child dùng target included angle180-delta và model của nó. Không có curve vùng góc nhỏ/min pitch/tool clearance thì preview có lỗi và không publish group. Đây chỉ phân đoạn bump đã có ởPB04,không mở khai triển whole part.

Oracle hình học giới hạn toán học d=(V/2)*cot(alpha/2) chỉ dành cho t=0,radii=0 và point supports. Ví dụV24/alpha90→d12 trong mô hình lý tưởng đó;**không phải kết quả chấn3mm hoặc targetY**. Published physical holdout phù hợp máy đích hiện chưa có.

## Quy tắc trình duyệt

### G20-R01 · Model decision

Propose monotone calibrated depth→unloaded-included-angle tables for the first bounded model. Keep geometric and material-analytic/hybrid alternatives documented;no universal springback constant or untrained neural network in production.

### G20-R02 · Forward and inverse

Knots d strictly increase while included angle strictly decreases. Piecewise-linear interpolation within adjacent knots only;inverse uses the same segment. Exact endpoints accepted;duplicates,plateaus/nonmonotone/NaN rejected;no extrapolation.

### G20-R03 · Missing calibration

No valid dataset for exact setup returns NEEDS_CALIBRATION with required fields. Numerical DEMO tables are isolated from physical datasets;fixtures never create valid machine targets.

### G20-R04 · Step/Expand geometry

For uniform circular bump distribution only,define neutral radius r_n,turn beta=180-alpha and count N:delta=beta/N,pitch=2*r_n*sin(delta/2). Arc increment differs from chord pitch. Other active PA19 distribution tokens return MODEL_MISSING until a sourced model exists;99 is a maximum request,not literal count.

### G20-R05 · Expand transaction

Preserve the original bend identity and group identity as required by active PA21;newly created subbends receive fresh child IDs with parentGroupID/order. New child measurement/correction/results are empty. Preview validates domain/clearance/pitch/group revision before atomic publication;do not replace the approved collapse/undo policy.

### G20-R06 · Engine gate

Sample arithmetic checks geometry/interpolation only. Actual child depths require calibrated small-angle domain and geometry constraints. If those fail,return unsupported instead of generating plausible strokes.

## Hợp đồng dữ liệu

knotsDepthAngle, domain, uncertainty, neutralRadius_mm, turn_deg, count, pitch_mm, parentGroupID. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Mô hình có nguồn, biến và miền rõ, giải được ca được hỗ trợ hoặc trả lỗi có lý do.
- Không dùng hệ số góc cố định hoặc default tooling để chứng minh springback của mọi vật liệu.
- Step/Expand có mô hình, oracle và giới hạn riêng khi được triển khai, không chỉ đổi số dòng hoặc trả kết quả mẫu.

Dependency: PB-GAP-19. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G20 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
