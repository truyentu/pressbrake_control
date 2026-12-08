# Hemming / Bottoming / multi-die output — plan-special-bending

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: DEFERRED_OPTION. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP40](drafts/v0.1/gap18-42/GAP-40.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G40-R01 · Technology boundary

Keep Hemming/Bottoming/multi-die DEFERRED;first model remains air bending. Each technology has separate tool compatibility/material/model and capability identifiers.

### G40-R02 · Hemming phases

Propose pre-bend/open/close/hold/release states with measured clearance/closure and validated tool limits. A fixture Offset PP is not a hemming cycle.

### G40-R03 · Bottoming model

Bottoming requires different contact/material/force assumptions and supported tool geometry. Air angle-depth table cannot be relabelled as bottoming.

### G40-R04 · Multi-die output

Die selection command/output/readback/interlocks and configuration are sourced separately;unknown I/O mapping remains disabled.

### G40-R05 · Mode conversion

Changing technology previews incompatible inputs,clears derived results/corrections and requires explicit confirmation. Cancel preserves old mode/part.

### G40-R06 · Checks

Plan incompatible tool/closure/pressure/phase/loss-of-feedback/no-I/O cases;no numeric force or travel default is chosen without machine/tool evidence.

## Hợp đồng dữ liệu

technologyID, toolCompatibility, closure_mm, phase, modelID, dieSelection, outputReadback, modeRevision. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Có mô hình và capability cụ thể trước khi bật, không dùng air-bending model hoặc fixture để chứng minh bottoming/hemming.

Dependency: PB-GAP-03, PB-GAP-04, PB-GAP-08, PB-GAP-19, PB-GAP-22, PB-GAP-28. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.

## Công việc thực hiện sau duyệt

- [ ] Tạo source/test đúng component của [integration plan](plan-product-integration.md);không sửa dossier thành app source.
- [ ] Viết các ca positive/domain/error/stale theo G40 và delta acceptance trước implementation.
- [ ] Chạy component tests ở môi trường toolchain đã kiểm,rồi lưu input/build/runtime/source/artifact hashes trong report của task;mọi ca chưa chạy vẫn NOT_RUN.
- [ ] Tích hợp chỉ sau dependency và báo kết quả thật;không thay scope đã duyệt hoặc tự bật option.
