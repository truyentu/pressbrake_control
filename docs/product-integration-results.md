# Triển khai ứng dụng — Dữ liệu, điều hướng, lưu trữ — product-integration-results

12/11/2026 · **NOT_REVIEWED / DRAFT_DESIGN_PLAN**. Phạm vi đang trình: EXECUTION_EVIDENCE. [Bộ review chung](drafts/v0.1/REVIEW-GAP18-42.html) · [Dossier GAP25](drafts/v0.1/gap18-42/GAP-25.md). Không là kết quả thực hiện sản phẩm/máy.


## Quy tắc trình duyệt

### G25-R01 · Repository layout

Propose Pressbrake.slnx with src/Pressbrake.Domain,Application,Calculation,Storage.Sqlite,Transport.Contracts,Transport.Fake and Hmi.Wpf;tests Domain/Calculation/Storage/Integration. No production app source is created by this dossier.

### G25-R02 · Identity and snapshots

Domain aggregates separate immutable snapshot revisions and work copy revisions. Save uses optimistic expectedRevision and one transaction for payload/index/audit/operation receipt. Read failure preserves old work;unsupported schema is rejected.

### G25-R03 · Durable receipt

Persist opID+candidate digest+revision before exposing COMMITTED. On restart inspect journal/idempotency record before retry;uncertain outcomes retain UNKNOWN. SQLite assumptions do not prove every panel flash/controller combination survives powerloss.

### G25-R04 · File service

NC library,Transfer package and config Backup are separate adapters/contracts. Whitelist logical IDs and schema;stage/dry-run/recheck/commit/reconcile with exact IDs,capacity and auth. DXF requires real parser with supported subset and geometry validation.

### G25-R05 · Router and auth

Typed caller context/owner registry prevents child pages saving/discarding parent data. Authorization is rechecked at mutation boundary;UI disabled controls are not access control. Parameters remains NO_SCHEMA until real source exists.

### G25-R06 · Integration acceptance

Storage crash/reopen/conflict/raw-buffer/language/profile/file/error tests run on the app after implementation. Task25 stays PLANNED with a reviewable implementation plan;RAM explorer is not persistence evidence.

## Hợp đồng dữ liệu

objectID, savedRevision, expectedRevision, snapshotDigest, operationID, journalState, authEpoch, storageReceipt. Mỗi field giữ owner/unit/revision/quality theo contract;missing giữ null.

## Điều kiện hoàn tất task

- Luồng thật giữ dữ liệu qua đóng/mở lại, chọn/đổi tool/material không làm sai snapshot hoặc revision.
- Các route không còn là trang receipt hoặc bản subset bị trình bày như sản phẩm hoàn chỉnh.

Dependency: PB-GAP-18, PB-GAP-24. Trạng thái task hoàn tất riêng với readiness của plan. Product/hardware results NOT_RUN.
