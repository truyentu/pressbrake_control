# ADR-005: SQLite Atomic CAS, Audit Ledger & Data Flywheel từ Ngày 1

- **Trạng thái:** `Accepted` (bất biến)
- **Date:** 2026-11-22 · **Deciders:** Chủ dự án (`Spec v2.1` §5.4, §6.1 & Delta D6)
- **Supersedes:** — · **Superseded by:** —

## Context
Mất điện đột ngột tại xưởng hoặc trùng/lệch phiên bản khi ghi Part/Library/Correction có thể làm hỏng dữ liệu sản xuất. Đồng thời, dữ liệu chấn thực tế (vật liệu, độ dày, chày, cối, độ sâu ép, góc đo thực sau hồi đàn hồi) là tài sản dài hạn để xây dựng mô hình hiệu chuẩn và AI dự đoán springback riêng cho xưởng.

## Decision
1. **SQLite Durability & Atomic CAS:** Mọi kết nối bật `WAL`, `synchronous=FULL`, `foreign_keys=ON`, `busy_timeout=5000`. Ghi `objects`, `operations(token PRIMARY KEY, requestDigest, state, expectedRevision, newRevision, resultDigest)`, `audit` (và `bend_observations` khi có sự kiện đo/chấn) trong **1 transaction `BEGIN IMMEDIATE`**. Sai `expectedRevision` → `Conflict`; trùng `token` + cùng `digest` → trả `Receipt` cũ (idempotent); trùng `token` + khác `digest` → `Rejected`. Lỗi timeout giữ trạng thái `UNKNOWN` tới khi `Inspect(token)` đối soát xong.
2. **Schema Migration an toàn:** Luôn sao lưu dự phòng trước khi nâng cấp; lỗi migration mở lại kho cũ ở chế độ chỉ đọc và không xóa journal.
3. **Bảng `bend_observations` (Data Flywheel append-only):** Lưu bất biến mọi sự kiện chấn và nhập góc đo thực/bù góc (kèm `origin ∈ { SIM_DEMO, PHYSICAL_MEASURED }`, ngữ cảnh vật liệu/lot/chày/cối/tốc độ/lực ước lượng và góc đo/sai số). Bản ghi `SIM_DEMO` **cấm tuyệt đối** trộn vào bảng hiệu chuẩn `PHYSICAL_VERIFIED`; xuất JSONL (`PB_FLYWHEEL/1`, 0 PII/credential/host path) chỉ dành cho vai trò `Service`.

## Consequences
- **Tích cực:** Đảm bảo tính nguyên tử chống hỏng DB, giữ audit ledger bất biến, và tích lũy sẵn dữ liệu Flywheel ngay từ bản đầu.
- **Đánh đổi:** Cần test ngắt tiến trình giữa transaction ở `B1-U5` và xác minh mất điện thực tế trên SSD công nghiệp của Ubuntu IPC ở `B3-U6`.
