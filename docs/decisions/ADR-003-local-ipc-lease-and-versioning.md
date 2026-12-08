# ADR-003: Hợp đồng Local IPC, Version Negotiation Fail-Closed & Single Active HMI Lease

- **Trạng thái:** `Accepted` (bất biến)
- **Date:** 2026-11-22 · **Deciders:** Chủ dự án (`Spec v2.1` §5.1)
- **Supersedes:** — · **Superseded by:** —

## Context
Tách `Pressbrake.Core` và `Pressbrake.Hmi.Avalonia` thành 2 tiến trình đòi hỏi kênh giao tiếp cục bộ an toàn, không mở bề mặt tấn công mạng, chống xung đột khi nhiều cửa sổ HMI cùng kết nối, và phục hồi chắc chắn khi UI restart giữa lúc có giao dịch `UNKNOWN`.

## Decision
1. **Kênh truyền cục bộ (0 TCP công khai):** `Unix Domain Socket` (`/run/pressbrake/core.sock`, quyền `0660`, group `pressbrake`) trên Ubuntu Linux; `Named Pipe` (`pressbrake-core-ipc`, `PipeSecurity` chỉ current-user) khi dev trên Windows.
2. **Đóng khung & Đàm phán phiên bản (`fail-closed`):** Length-prefixed UTF-8 JSON (tối đa `4 MB`/gói). Mọi kết nối gửi `ProtocolVersion(Major, Minor)`; sai `Major` hoặc `Minor > server.Minor` → từ chối ngay (`PROTOCOL_VERSION_MISMATCH`).
3. **Single Active HMI Lease:** `Pressbrake.Core` chỉ cấp quyền gửi lệnh cho 1 `clientInstanceId` chủ động tại một thời điểm.
4. **Reconnect Handshake & Heartbeat:** Khi mở/tự mở lại, HMI gửi `Handshake(protocolVersion, clientInstanceId, lastSeenBootId, lastSeenSnapshotRevision)` để nhận `FullStateSnapshot` + danh sách `PendingOperations` (gồm các lệnh `UNKNOWN` chờ `Inspect(token)`). Ping mỗi `1 s`, timeout `3 s` → HMI bật banner `CORE_DISCONNECTED` và khóa toàn bộ lệnh ghi.

## Consequences
- **Tích cực:** Không thể có hai UI cùng phát lệnh đè nhau; HMI crash/restart không mất trạng thái `UNKNOWN`; đội UI outsource kiểm thử độc lập 100% qua `Pressbrake.IpcMockServer`.
- **Đánh đổi:** Mọi lệnh UI đi qua vòng serialized IPC và yêu cầu `expectedRevision` + `token` tường minh.
