# Nghiệm thu sản phẩm offline và hồi quy toàn luồng — product-acceptance-results

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: EXECUTION_EVIDENCE. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP27](drafts/v0.1/gap18-42/GAP-27.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G27-R01 · Acceptance source

AT01–AT60 are preserved as original cases and reconciled to current baseline rules. Changed expected semantics get explicit current expectation and delta link;do not overwrite historical acceptance files.

### G27-R02 · Execution matrix

Run VI/EN×Y/Y1Y2,clean/dirty,missing/invalid/stale,storage success/error/unknown,restart and large library/event sets. Every run pins app commit/build/runtime/data versions and exact fixture/profile.

### G27-R03 · Evidence format

Each case stores precondition/action/observed result/PASS-FAIL-NOT_RUN/artifact hash/operator/time. Screenshots complement state/persistence evidence and cannot prove a backend write alone.

### G27-R04 · Regression handling

Record defects by scope/severity/reproducer;fix within approved scope then rerun affected cases and their dependency paths. Do not rerender approved baselines to hide a UI regression.

### G27-R05 · Release rule

Only executed supported cases can pass. Unavailable panel/hardware/model domains remain NOT_RUN/unsupported with reason. No single aggregate PASS while a mandatory first-release case is unexecuted.

### G27-R06 · Current review

This packet supplies expected cases,delta cases and evidence schema;all60 product results are still NOT_RUN. Test results for the document explorer are reported separately.

## Hợp đồng dữ liệu

caseID, buildDigest, runtimeVersion, fixtureDigest, profile, language, observed, status. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Không còn dùng kết quả kiểm draft để thay product acceptance, mỗi ca có kết quả tái lập.
- Chỉ các phần đã thực sự kiểm có thể được công bố đạt, kiểm máy thật tiếp tục là phạm vi riêng.

Dependency: PB-GAP-25, PB-GAP-26. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.
