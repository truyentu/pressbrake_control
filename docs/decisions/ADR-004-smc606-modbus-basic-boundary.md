# ADR-004: Tách 3 Tầng An Toàn (`ISO 12622`/`ISO 13849-1`) & Ranh giới `SMC606` Dual-LAN

- **Trạng thái:** `Accepted` (bất biến)
- **Date:** 2026-11-22 · **Deciders:** Chủ dự án (`Spec v2.1` §3.1, §6.2 & Delta D3)
- **Supersedes:** — · **Superseded by:** —

## Context
Máy chấn điện servo (`6–12` tấn) có vùng dập nguy hiểm cao. Phần mềm HMI trên Linux hay bất kỳ UI framework nào đều không đạt mức an toàn chức năng, và lưu lượng mạng văn phòng (SMB) không được ảnh hưởng tới đường điều khiển controller.

## Decision
1. **Tầng An Toàn Cứng (`PL d / PL e`, Cat 3–4 — ngoài phần mềm):** Mạch rơ-le an toàn 2 kênh / Safety PLC nối thẳng cắt **STO** servo drive + phanh cơ cho E-stop, rèm quang/laser ngón tay, bàn đạp 3 vị trí deadman và khóa chế độ cơ khí.
2. **Tách Dual-LAN vật lý trên Ubuntu IPC:**
   - `LAN 1 (eth0 — Motion-only, 192.168.5.10/24)`: Cắm thẳng Point-to-Point vào `SMC606` (`192.168.5.11`), tắt định tuyến (`net.ipv4.ip_forward=0`), tường lửa `ufw` chỉ mở Modbus TCP tới IP controller.
   - `LAN 2 (eth1 — Factory/Office LAN)`: Chỉ dùng cho SMB Transfer/Backup qua **`systemd-mount` CIFS** (`/mnt/pressbrake-smb`, `credentials=/etc/pressbrake/smb.cred` quyền `0600`, `noexec,nosuid,nodev,soft,timeo=50`). Code C# tuyệt đối không gọi `sudo`/`mount` và không dùng thư viện SMB LGPL.
3. **Giao thức `SMC606 v1.3` (Nhánh 3) & Cô lập MVP:**
   - Dựa trên manual được phép `R03` (p.9, 34–35), `R04` (p.69–71) và `R05` (p.114, 173, 254–259): `Ubuntu IPC` dùng **Modbus TCP Client** giao tiếp vùng `BIT/REG` và 6 kênh encoder (`REG10400~10511`) với script **Leadshine BASIC đa nhiệm** (`AUTO:`, `RUN`) chạy độc lập trên `SMC606` (bắt tay `CMD_SEQ/ACK_SEQ`, `BOOT_COUNTER`, watchdog heartbeat và giám sát lệch `|Y1 - Y2|`).
   - Trong toàn bộ Nhánh 1 (MVP), `Pressbrake.Core` **chỉ chấp nhận `--transport=fake`** (`Pressbrake.Transport.Fake`, `0` socket/serial/DLL); mọi xác minh thực tế `SMC606 v1.3` và `Y1–Y2` thuộc Nhánh 3 (`PB-DEBT-02`, `hardware_authorized = false`).

## Consequences
- **Tích cực:** An toàn bảo vệ người không phụ thuộc OS/HMI; `Ubuntu` không phụ thuộc `libLTSMC.so`; `LAN 2` SMB tách biệt hoàn toàn khỏi `LAN 1`.
- **Đánh đổi:** Bắt buộc phần cứng IPC có 2 cổng Ethernet và cần bài test bench `SMC606 v1.3` ở Nhánh 3.
