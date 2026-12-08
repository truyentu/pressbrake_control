# Work Order `M2-U1` — `Pressbrake.Transport.Smc606Modbus`: `ModbusTcpClient` & `DintRegisterCodec` Thuần C#

<!-- WORK_ORDER_META
```json
{
  "unit_id": "M2-U1",
  "milestone_id": "M2",
  "branch_name": "p2/m2-u1-modbus-tcp-client",
  "target_repos": ["pressbrake-docs", "repo-hardware"],
  "files_allowed": [
    "docs/plans/phase2/*",
    "docs/roadmap/phase2-milestones.json",
    "CURRENT_STATE.md",
    "DEBT.md",
    "repo-hardware/Pressbrake.Hardware.slnx",
    "repo-hardware/*packages.lock.json",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/Pressbrake.Transport.Smc606Modbus.csproj",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/DintRegisterCodec.cs",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/ModbusTcpException.cs",
    "repo-hardware/src/Pressbrake.Transport.Smc606Modbus/ModbusTcpClient.cs",
    "repo-hardware/tests/Pressbrake.Hardware.Tests/Pressbrake.Hardware.Tests.csproj",
    "repo-hardware/tests/Pressbrake.Hardware.Tests/ModbusTcpClientAndCodecTests.cs"
  ],
  "max_lines_per_file": 280
}
```
-->

## 1. Điều Kiện Tiên Quyết (`Prerequisites`) & Mục Tiêu
- **Tiên quyết:** Milestone `M1` (`M1-U1..M1-U3`) đã hoàn tất và đóng `DONE`.
- **Nhánh làm việc:** Tạo nhánh `p2/m2-u1-modbus-tcp-client` từ nhánh `p2/m1-u3-core-16slot-recipe` trên `pressbrake-docs` và `repo-hardware`.
- **Mục tiêu:** Xây dựng thư viện giao thức nền tảng **`Pressbrake.Transport.Smc606Modbus`** thuần C# (`System.Net.Sockets`, `0` gói thứ ba bên ngoài, chỉ tham chiếu `Pressbrake.Contracts 1.3.0`) cài đặt đầy đủ framing `Modbus TCP` MBAP, giải mã `DINT` stride-2 của Leadshine `SMC606-IEC`, chia gói `<= 120` words, kiểm tra đọc nguyên tử chống rách khung (`TelemetryFrameSeqHead == TelemetryFrameSeqTail`), và khóa cứng loopback khi `hardware_authorized == false`.
- **CẤM (`Scope OUT`):** Tuyệt đối **KHÔNG chạm bất kỳ file nào trong `Pressbrake.Transport.Fake`** (bảo toàn luật `NO_LIVE_IO_IN_FAKE_TRANSPORT`); không tham chiếu `repo-core` hay `repo-hmi` (`NO_CORE_IN_HARDWARE`).

## 2. Yêu Cầu Kỹ Thuật Chính Xác
1. **Khởi tạo Project `Pressbrake.Transport.Smc606Modbus.csproj`:**
   - Cấu hình giống `Pressbrake.Transport.Fake.csproj`: `<IsPackable>false</IsPackable>`, `<ContinuousIntegrationBuild>true</ContinuousIntegrationBuild>`, `<PathMap>$(MSBuildThisFileDirectory)=/src/hardware/</PathMap>`, `<DebugType>none</DebugType>`, `<DebugSymbols>false</DebugSymbols>`, chỉ chứa `<PackageReference Include="Pressbrake.Contracts" Version="1.3.0" />`.
   - Thêm project vào `repo-hardware/Pressbrake.Hardware.slnx` và thêm `<ProjectReference>` từ `Pressbrake.Hardware.Tests.csproj`.
2. **Bộ Giải Mã Thanh Ghi & Framing MBAP (`DintRegisterCodec.cs` & `ModbusTcpException.cs`, mỗi file `<= 220` dòng):**
   - **Thứ tự Word 32-bit `DINT` trên `SMC606-IEC` (`DDS[k]` tại `word_offset_0 = 10000 + 2*k`):**
     - `Word[0]` (`offset + 0`) = **Low 16-bit Word** (`(ushort)(value & 0xFFFF)`), truyền Big-Endian trên khung TCP.
     - `Word[1]` (`offset + 1`) = **High 16-bit Word** (`(ushort)((uint)value >> 16)`), truyền Big-Endian trên khung TCP.
   - **MBAP + PDU Framing:**
     - `FC03 (0x03)` Read Holding Registers (tối đa `120` words = `60` `DINT`s/gói = `Smc606RegisterMap.MaxModbusWordsPerFrame`).
     - `FC16 (0x10)` Write Multiple Registers (tối đa `120` words = `60` `DINT`s/gói).
     - Kiểm chứng nghiêm ngặt phản hồi: khớp `TransactionId`, `ProtocolId == 0`, `UnitId`, bắt mã lỗi ngoại lệ Modbus (`FC | 0x80` -> `SMC606_MODBUS_EXCEPTION_<code>`), từ chối khung thiếu/thừa byte (`SMC606_MODBUS_MALFORMED_FRAME`).
   - **IEEE 802.3 `CRC32`:** Hàm tĩnh `ComputeDintCrc32(ReadOnlySpan<int> dints)` khớp tuyệt đối từng bit với `StepRecipeBuilder` & `Smc606ConfigStagingSimulator` (đa thức `0xEDB88320`, little-endian 4 byte/DINT).
3. **Trình Khách `ModbusTcpClient.cs` (`<= 260` dòng):**
   - Khóa an toàn phần cứng ngay tại điểm kết nối (`bool hardwareAuthorized = false`): khi `hardwareAuthorized == false`, chỉ cho phép `IPAddress.IsLoopback(endpoint.Address)` (`127.0.0.1` / `::1`); mọi IP khác (vd `192.168.1.3`) bị từ chối tức thì với `ModbusTcpException("SMC606_HARDWARE_NOT_AUTHORIZED")` trước khi mở socket!
   - Quản lý `SemaphoreSlim(1, 1)` tuần tự hóa request/response trên kết nối TCP (`NoDelay = true`), áp đặt `ConnectTimeoutMs` & `IoTimeoutMs` chặt chẽ qua `CancellationToken`, tự đóng socket hỏng để không rò rỉ tài nguyên (`IAsyncDisposable`).
   - Tự động chia khung (`chunking`) khi `ReadDintsAsync(int startDds, int count, ...)` hoặc `WriteDintsAsync(int startDds, ReadOnlyMemory<int> values, ...)` vượt `60` `DINT`s (ví dụ vùng `AxisTelemetry` `129` `DINT`s tách thành `60 + 60 + 9`; `MachineConfigStaging` `190` `DINT`s tách thành `60 + 60 + 60 + 10`).
   - Hỗ trợ `ReadAtomicSnapshotAsync(int maxAttempts = 3, CancellationToken ct = default)` đọc `SystemHeader (DDS[0..22])` + `AxisTelemetry + Tail (DDS[64..192])`, kiểm tra `MagicHeader == Smc606RegisterMap.MagicHeaderValue`, `SchemaFingerprintCrc32 == Smc606RegisterMap.SchemaFingerprintCrc32`, và **`TelemetryFrameSeqHead == TelemetryFrameSeqTail`**; tự thử lại tối đa `maxAttempts` nếu rách khung, quá số lần thì ném `ModbusTcpException("SMC606_TELEMETRY_TORN_FRAME")`.

## 3. Kiểm Thử TDD Bắt Buộc (`ModbusTcpClientAndCodecTests.cs` — Viết Trước Khi Code)
1. Kiểm tra round-trip `DintRegisterCodec` với `0`, `1`, `-1`, `int.MinValue`, `int.MaxValue`, `0x50423630` (đúng thứ tự Low-Word trước, High-Word sau, mỗi word Big-Endian) và khớp vector `ComputeDintCrc32`.
2. Kiểm tra từ chối tức thì `192.168.1.3:502` với mã `SMC606_HARDWARE_NOT_AUTHORIZED` khi `hardwareAuthorized == false` mà không phát sinh gói tin mạng.
3. Dùng `TcpListener(IPAddress.Loopback, 0)` nội bộ trong test: kiểm chứng đọc/ghi đa khung `> 60` `DINT`s (`190` `DINT`s tách 4 khung `FC16`/`FC03`), lệch `TransactionId`, phản hồi ngoại lệ `0x83`, đóng kết nối giữa chừng (EOF), và timeout socket đều `fail-closed`.
4. Kiểm chứng chống đọc rách khung: giả lập `SeqHead != SeqTail` ở lần đọc 1 rồi khớp ở lần đọc 2 (`PASS`), và lệch liên tiếp cả `3` lần (`SMC606_TELEMETRY_TORN_FRAME`).

## 4. Lệnh Kiểm Chứng Nghiệm Thu (`Verification Gate`)
```powershell
$py = "$env:USERPROFILE\.gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
& $py -B scripts/gen_smc606_registers.py --check
& $py -B scripts/gate_phase2.py --unit M2-U1
powershell -ExecutionPolicy Bypass -File scripts/gate_local.ps1 -Strict
```
