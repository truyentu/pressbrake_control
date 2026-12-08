# Bộ tính — Quy ước và hợp đồng đầu vào/đầu ra — research-air-bending-conventions

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: RESEARCH_DESIGN. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP19](drafts/v0.1/gap18-42/GAP-19.md). Không là kết quả thực hiện sản phẩm/máy.

## Quy ước được đề xuất

| Đại lượng | Nghĩa và đơn vị | Owner / điều kiện |
|---|---|---|
| alpha | Góc trong giữa hai cánh,độ;0<alpha<180 | Target/measured phải ghi loaded hoặc unloaded |
| theta | Góc quay so phẳng,180-alpha | Không trộn với ký hiệu alpha của nguồn khác |
| d | Penetration dương theo tool/setup reference,mm | Model source quyết định mặt chuẩn;không phải tọa độ máy |
| y0,d0,s | Datum điểm tham chiếu và chiều s∈{-1,+1} | Calibration/setup owner,riêng từng phía |
| Y_i | y0_i+s_i*(d-d0_i) | Null nếu thiếu datum/revision/mapping |
| actual_i | Vị trí đo có sequence/timebase/quality | State provider,không lấy từ target/request |

Đề xuất springback ký hiệu Delta_alpha=alpha_unloaded-alpha_loaded. Khi vật liệu mở ra sau nhả,Delta_alpha dương theo quy ước này;nguồn dùng góc quay có dấu ngược. SSAB giải thích ảnh hưởng độ bền và tỷ lệ miệng cối/chiều dày;không cung cấp model chung cho vật liệu của project.[WEB01](https://www.ssab.com/en/support/how-to-process/how-to-bend/how-to-press-brake/how-to-set-up-the-press-brake/springback).

K01–K06 được nối bằng input/model/dataset/setup revision. Ca3mm/V24/WILA đã có là reference nghiên cứu;không tự điền E,yield,neutral radius,springback hoặc datum chưa biết. Missing data được liệt kê theo field,không đổi thành0.

## Quy tắc trình duyệt

### G19-R01 · Angle convention

Use included angle alpha in degrees:flat=180;deflection theta=180-alpha. Record loaded/unloaded explicitly. For ordinary positive springback alpha_unloaded exceeds alpha_loaded;do not reuse a paper’s complementary angle without conversion.

### G19-R02 · Depth and datum

d is positive penetration in the declared tool/setup reference. Absolute Y requires per-side y0,d0,sign and datum revision:Y_i=y0_i+s_i*(d-d0_i). Missing mapping yields null Y,not a guessed target.

### G19-R03 · Required inputs

Request carries part/bend/input revision,profile,angle,thickness,material lot/snapshot,punch/die snapshots,bend length/position,setup reference and model/dataset version. Numeric values are finite with explicit mm/degree/N units.

### G19-R04 · Result algebra

Result is NEEDS_DATA,NEEDS_CALIBRATION,INVALID,OUT_OF_DOMAIN,STALE or CALCULATED_SIM. d/Y/force/crowning each have independent nullable quality. Computed depth is not actual feedback or physical Ready.

### G19-R05 · Evidence identity

Calibration keys include machine/setup,tool geometry/material lot/thickness/length/position and measurement convention. Thickness or tool change selects a different validated dataset;no automatic interpolation across lots/setups.

### G19-R06 · Provenance

Every number has owner/unit/origin/revision/domain/uncertainty. The approved3mm reference is a research setup,not a material certificate,datum calibration or universal tool default.

## Hợp đồng dữ liệu

alphaLoaded_deg, alphaUnloaded_deg, depth_mm, yDatum, sign, setupRevision, modelID, datasetID. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Mọi đại lượng có nghĩa/đơn vị/dấu/reference và nguồn. Kết quả depth không bị gọi là target máy khi thiếu datum.
- Chốt phạm vi bài toán và bộ đầu vào cần thiết, chưa tuyên bố đã chọn công thức hoặc đạt sai số máy.

Dependency: PB-GAP-01, PB-GAP-02, PB-GAP-03, PB-GAP-04, PB-GAP-05, PB-GAP-08. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.
