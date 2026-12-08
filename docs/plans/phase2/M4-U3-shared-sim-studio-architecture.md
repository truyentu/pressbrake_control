# Bản Thiết kế Kiến trúc, Hợp đồng Dữ liệu & Kế hoạch Kiểm định `M4-U3` — Nâng cấp `MachineSim Studio` thành Shared Multi-Machine Simulation Platform (`pressbrake` ↔ `grinding_system`)

- **Trạng thái:** `APPROVED_DESIGN` (Chủ dự án đã chốt 4 quyết định kiến trúc ngày `2026-12-04`; chờ hoàn tất `M4-U1` & `M4-U2` trước khi thực thi mã nguồn; `hardware_authorized = false`)
- **Đơn vị Lộ trình:** `M4-U3` ([phase2-milestones.json](../roadmap/phase2-milestones.json))
- **Tài liệu Gốc Tham chiếu:**
  - `pressbrake`: `AGENTS.md`, `CURRENT_STATE.md`, `docs/roadmap/phase2-milestones.json`, `docs/simulation-handoff/01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md`, `docs/simulation-handoff/02-ELECTRIC-SERVO-PRESSBRAKE-MECHANICAL-3D-SPEC.md`, `docs/decisions/ADR-001-five-repo-ip-split.md`, `docs/decisions/ADR-002-ubuntu-avalonia-two-process.md`, `docs/decisions/ADR-006-smc606-iec-pulse-servo-architecture.md`, `docs/contracts/smc606_register_map.json`, `docs/structure/modules.json`
  - `grinding_system/machine_sim_studio` (`HEAD = f9c41a4`, `v1.1.0-hardened`, `M0–M19`, `513/513` gate checks)
  - `federicocoppa75/MachineSimulation.DX` (`HEAD = ba67aab`, MIT — rút trích có chọn lọc `.jenv`, `ToolSet`/`Tooling`, `IPanelHooker`)

---

## 1. Tổng quan Hiện trạng Đã Kiểm chứng & Nguyên tắc Tiến hóa Tăng tiến

> **Quyết định Kiến trúc Cốt lõi:** **KHÔNG viết lại `machine_sim_studio` từ đầu.** Tiến hóa tăng tiến trực tiếp trên nền `machine_sim_studio` (`v1.1.0-hardened`) theo kiến trúc đa máy dùng chung để đồng bộ 2 chiều sạch với `truyentu/grinding_system.git`, bảo toàn **100% `513/513` cổng kiểm định của máy mài `MR-AE20`**, đồng thời tích hợp mượt với `pressbrake` (`.NET 10`, `Pressbrake.Contracts v1.3.0`, `SMC606-IEC` không dùng G-code).

| Hạng mục | `pressbrake` (Hiện tại sau Phase 2A `M0–M3`) | `grinding_system/machine_sim_studio` (`f9c41a4`) | Mẫu chọn lọc từ `MachineSimulation.DX` |
|---|---|---|---|
| **Trạng thái & Kiểm định** | `M0–M3` DONE (`241/241` xUnit PASS, `29/29` active baselines, `13/13` sealed checksums, 5 repo sạch, `hardware_authorized=false`). | `M0–M19` DONE (`513/513` checks = `286` pytest + `95` FE tests). `server/app.py` dài **7,777 dòng**. | Tham chiếu thuần thiết kế (`0` dependency `.NET 4.7.2/WPF/SharpDX`). |
| **Hợp đồng & Kiểu dữ liệu** | `Pressbrake.Contracts v1.3.0`: **16-Slot canonical** (`Y1..AUX3`), `SchemaFingerprintCrc32 = 0xE7FE7A80`, `ContractJson` mặc định **PascalCase**. | `wire-protocol.v1.1` đóng băng (`docs/contracts/*` bất biến); `pressbrake_telemetry.py` & `embedBridge.ts` đang ở **7 trục v1.2** (`Y1..CROWN`), non-null floats, **camelCase**. | `.jenv` self-contained archive (`MachineLoader.cs`), tách `ToolSet`/`Tooling`, `IPanelHooker` Zero-Jump (`PanelHolderViewModel.cs:251-262`). |
| **Ràng buộc Quản trị** | `gate_phase2.py`: mọi file code dirty `<= 280` dòng, `avg <= 115`, `max <= 180` chars. `modules.json`: cấm `Process.Start` trong `repo-core/src`, cấm `GPL/LGPL`. `ADR-002`: khóa `MaxGpuCacheBytes = 128 MB`. | `verify_gate.ps1` (`M11–M19`): **cấm sửa hoặc thêm file** trong `docs/contracts/`, `backend/src/machine_sim/core/`, và `machines/mr_ae20_4axis_grinder/machine.json` so với tag `v1.1.0-hardened`. | Không sao chép mã nguồn trực tiếp; chuẩn hóa lại theo Python 3.12 / TypeScript / `manifold3d`. |

---

## 2. Trụ cột 1 — Đồng bộ Hợp đồng v1.3.0, Đường ống Telemetry 60 Hz (3 Chế độ, Không G-code) & Peak Penetration Memory (`E22`)

### 2.1. Ma trận Nâng cấp Tương thích Ngược (`v1.2` + `v1.3.0`)

| # | Thành phần Hợp đồng | Thực tế `Pressbrake.Contracts v1.3.0` | Hiện trạng `machine_sim_studio` | Nâng cấp Bắt buộc (Giữ 100% Tương thích Ngược v1.2) |
|---|---|---|---|---|
| **1** | **16-Slot `AxisId`** | `Smc606RegisterMap.CanonicalSlotIds`: `Y1, Y2, X, R, Z1, Z2, CROWN, X2, R2, SF1, SF2, Y3, Y4, AUX1, AUX2, AUX3`. `Smc606ModbusMapper` luôn xuất đủ 16 phần tử. | `pressbrake_telemetry.py` & `sim.ts` chỉ chấp nhận 7 trục `Y1..CROWN`. | Mở rộng `TelemetryAxisId` / `TELEMETRY_AXIS_IDS` lên đủ **16 slot**; chấp nhận mảng `1..16` phần tử (vẫn nhận gói 7 trục v1.2 và 6 trục `CoreFakeTransport`). |
| **2** | **Nullable `commandMm` / `encoderMm`** | `AxisFeedbackDto`: `double? CommandMm`, `double? EncoderMm`. Khi trục chưa gán, `Smc606ModbusMapper` và `CoreFakeTransport` trả `null, null, "UNMAPPED"`. | `pressbrake_telemetry.py` gọi `float(sample.encoderMm)` (lỗi `TypeError`); `embedBridge.ts` đòi finite number; `App.tsx` ghi vào `Record<string, number>`. | Chấp nhận `Optional[float] = None` khi `quality in ("UNMAPPED", "FAULT", "STALE", "NOT_INSTALLED")` (vẫn reject nếu `quality` là `VALID_*`/`GOOD` mà `null`). Trong `ingest_telemetry()` & `App.tsx`, **bỏ qua trục có giá trị `None`/không hữu hạn** khỏi `world_axes`/`mergedAxes`. |
| **3** | **Trường mới v1.3.0 trên `TelemetryFrame`** | `ITransport.cs`: thêm `ReceiveMonoMs`, `SubPhase?` (13 giá trị tại `Smc606RegisterMap.SubPhase`), `TriggerMode` (`OperatorPedal` \| `RobotAutoCell`), `AutomationHandshake?` (5 bool `H1–H3`: `readyToLoad`, `partSeatedOnFingers`, `atPinchPointClamped`, `atBdcWaitRobotGrip`, `robotPermitMotion`). Các trường `Pedal?`, `Y1Y2SkewMm?`, `ActiveFaultCodes?` đều nullable. | `pressbrake_telemetry.py` gọi `abs(tf.y1Y2SkewMm)` (crash khi `None`), đòi non-null `pedal`/`activeFaultCodes`, chưa có 4 trường v1.3.0. | Bổ sung `receiveMonoMs: Optional[int] = None`, `subPhase: Optional[SubPhaseDto] = None`, `triggerMode: TriggerModeDto = "OperatorPedal"`, `automationHandshake: Optional[AutomationHandshakeDto] = None`. Chuyển `pedal: Optional[PedalState] = None` (fallback hiển thị `"Released"`), `y1Y2SkewMm: Optional[float] = None` (`None -> 0.0` khi tính `abs`), `activeFaultCodes: Optional[List[str]] = None` (`None -> []`). |
| **4** | **`CyclePhase` & `PedalState` Enum + Exhaustive TS** | `CoreFakeTransport` phát `"Faulted"`; `Smc606ModbusMapper` có thể phát `"Unknown"` cho `CyclePhase` & `Pedal`. | Thiếu `"Faulted"`, `"Unknown"`. `PressbrakeStatusPanel.tsx` dùng `PEDAL_STYLE: Record<PedalState, ...>` (kiểu exhaustive). | Thêm `"Faulted"`, `"Unknown"` vào `CyclePhase` và `"Unknown"` vào `PedalState` ở cả Python và TS; **bắt buộc cập nhật đồng bộ `PEDAL_STYLE`, `ALERT_PHASE_META` (`PressbrakeStatusPanel.tsx`) và `EmbedHud.tsx`** để `npm run build` (`tsc`) xanh 100%. Không chạm `docs/contracts/wire-protocol.v1.1.schema.json`. |
| **5** | **`PascalCase` vs `camelCase` & Metadata `.jsonl`** | `ContractJson.DefaultOptions` đặt `PropertyNamingPolicy = null` (**PascalCase**). `BlackboxFlightRecorder` ghi `.jsonl` PascalCase, và khi rỗng ghi dòng metadata `{ eventKind, utc, frameCount: 0 }`. | Chỉ chấp nhận **camelCase**. | (a) `MachineSimStudioPublisher` (C#) dùng `JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }` riêng cho HTTP/WS (giữ nguyên `ContractJson` cho IPC/SQLite); (b) Python thêm validator đệ quy `_normalize_keys_to_camel()` trong `model_validator(mode="before")` cho các DTO pressbrake; trình đọc `.jsonl` bỏ qua dòng metadata không có `axes`/`Axes`. |
| **6** | **`RamTopologyKind` & Nullable DTOs** | `MachineSettingsDriveDtos.cs`: `SingleScrewY` \| `DualScrewY1Y2`. `OperationalDtos.cs`: `Y1IndepCorrMm?`, `Y2IndepCorrMm?`, `MaxLoadTonPerMeter?` đều nullable (`DxfProfileImporter.cs` đặt `MaxLoadTonPerMeter = null`). | Khóa cứng `Literal["DualScrewY1Y2"]` và đòi non-null `float`. | Mở rộng `ramTopology: Literal["SingleScrewY", "DualScrewY1Y2"]`; cho phép `y1IndepCorrMm`/`y2IndepCorrMm` nhận `None -> 0.0` và `maxLoadTonPerMeter: Optional[float] = Field(default=None, gt=0.0)` trên cả `PunchDto` và `DieDto`. |
| **7** | **Đầu ra `SimStateFrame` v1.1** | `docs/contracts/wire-protocol.v1.1.schema.json` đóng băng trường gốc nhưng `pressbrake_state` mở rộng an toàn qua `extra_pressbrake_fields`. | Đã hỗ trợ `extra_pressbrake_fields`. | Bổ sung vào `pressbrake_state`: `sub_phase`, `trigger_mode`, `automation_handshake`, `sf1_angle_deg`, `sf2_angle_deg`, `active_bend_index`, `committed_bends`, `hooker_mode`, `motion_source_mode`. Giữ nguyên 100% 5 hằng số bị khóa bởi `embedBridge.test.ts:57-89`. |

### 2.2. Đường ống Telemetry `60 Hz` Thống nhất cho 3 Chế độ (Không G-code)

Theo `ADR-006` và `01-CONTROL-ARCHITECTURE-FOR-SIMULATION.md §1.2`, máy chấn `SMC606-IEC` **cấm tuyệt đối G-code** (tránh bẫy `EL+/EL-` look-ahead gây xoắn dầm `Y1–Y2`). Ba nguồn chuyển động cùng đổ về một đường ống `TelemetryFrame v1.3.0` (`60 Hz` state / `<= 20 Hz` binary mesh `0x01` throttled):

```text
[Mode A: Offline Multi-Step S-Curve Preview]  ──┐
  (PartProgramDto / Smc606StepRecipeDto[])      │
[Mode B: Closed-Loop HIL Modbus TCP (127.0.0.1)]┼──> TelemetryFrame (v1.3.0, 16-Slot)
  (VirtualPlcModbusTwin / SMC IEC SoftPLC)      │              │
[Mode C: Live SMC606 Twin (RO) / .jsonl Replay] ┘              ▼
                                       PressbrakeTelemetryDriver (v1.3.0 Adapter)
                                       - Normalize PascalCase -> camelCase
                                       - Skip UNMAPPED/null -> 16-slot world_axes
                                                              │
                   ┌──────────────────────────────────────────┼──────────────────────────────────┐
                   ▼                                          ▼                                  ▼
         KinematicTreeSolver                   SheetMetalPlasticMemory           WorkpieceHookerController
         (16-slot FK, SingleY/DualY,           (Peak Penetration Memory E22,     (Die / Pinch / SF1-SF2 /
          X1-X2/R1-R2, SF1-SF2)                 Step 1..N + AngleCheckReHit)      Robot H1-H3 Zero-Jump)
                   │                                          │                                  │
                   └──────────────────────────────────────────┼──────────────────────────────────┘
                                                              ▼
                                     evaluate_pressbrake_safety (12 Rules + subPhase)
                                                              │
                   ┌──────────────────────────────────────────┴──────────────────────────────────┐
                   ▼                                                                             ▼
        WS /ws/sim (60 Hz broadcast)                                          [Mode B ONLY, 127.0.0.1]
        -> React Three.js / ?embed=true                                       Reverse HIL Sensor Feedback
                                                                              - VirtualPlc: Loopback FaultInjector
                                                                              - SoftPLC: DDS[19]/DDS[15..16]/DDS[20]
```

#### Chế độ A — Offline Multi-Step `BendStep` S-Curve Preview
- Kế thừa `generate_8phase_cycle` (`plugins/pressbrake_bending.py`, vốn đã dùng S-curve bậc 5 `_quintic_scurve` và lặp đa bước) mở rộng thành `generate_10phase_multistep_cycle` (giữ hàm cũ làm wrapper tương thích ngược).
- Đánh nhãn đầy đủ 13 `SubPhase` chuẩn (`Smc606RegisterMap.SubPhase`): `None`, `WaitLoadAndTrigger`, `FastApproach`, `MuteTransition`, `PinchPointClamp`, `BendingPress`, `Dwell`, `AngleCheckReHit`, `WaitUnloadHold`, `Decompression`, `FastReturn`, `Homing`, `Jogging`.
- Hỗ trợ đủ `BackgaugeRetractX` tại `PinchPointClamp`, nâng/hạ `SF1/SF2` đồng bộ theo góc cánh tôn $\theta_{\text{wing}}$, cổng bắt tay Robot `H1–H3`, bước dập bù `AngleCheckReHit`, và **commit nếp gấp bước `k` vào phôi trước khi chuyển sang bước `k+1`**.
- Chấp nhận nạp cả `PressbrakeProgramRequest` lẫn danh sách `Smc606StepRecipeDto[]` từ `StepRecipeBuilder.cs`.

#### Chế độ B — Closed-Loop HIL (`VirtualPlcModbusTwin` / `SMC IEC Studio` SoftPLC trên `127.0.0.1`)
- **Bổ sung Codec `LowWordFirst (CDAB)` vào `drivers/plc_config_mapper.py`:** Thêm `HOLDING_INT32_CDAB` và `HOLDING_UINT32_CDAB` khớp từng bit với `DintRegisterCodec.cs` (địa chỉ 0-based `10000 + ddsIndex * 2`), giữ xanh 100% test `M9`.
- **Đọc nguyên tử 16-Slot trong `drivers/pressbrake_hil_driver.py` (`<= 60` DINTs / FC03 request, wordCount chẵn `<= 120`):**
  1. Chunk 1: `DDS[0..22]` → `start_word = 10000`, `count = 46` words (Header, `TelemetryFrameSeqHead` tại `DDS[13]`, `SchemaFingerprintCrc32` tại `DDS[14]`, `PlcMonoMs` tại `DDS[22]`).
  2. Chunk 2: `DDS[64..123]` → `start_word = 10128`, `count = 120` words (Slot `0..6` đủ + nửa đầu Slot `7`).
  3. Chunk 3: `DDS[124..183]` → `start_word = 10248`, `count = 120` words (nửa sau Slot `7` + Slot `8..14`).
  4. Chunk 4: `DDS[184..192]` → `start_word = 10368`, `count = 18` words (Slot `15` + `TelemetryFrameSeqTail` tại `DDS[192]`).
- **Kiểm chứng fail-closed:** Bắt buộc `allow_live_hardware=False` (HTTP `403` với mọi địa chỉ không phải `127.0.0.1`/`::1`); kiểm `DDS[0] == 0x50423630`, `uint32(DDS[14]) == 0xE7FE7A80`, và `DDS[13] == DDS[192]` (torn-read retry tối đa 3 lần). Giải mã từng slot `s ∈ 0..15` với stride 8 DINT (`64 + s*8 + {0..7}`): nếu `(slotFlags & 0x03) == 0` xuất `None, None, "UNMAPPED"`.
- **Phản hồi ngược Cảm biến (`AOPD`, `CRITICAL` Crash, `PartSeated`/Robot) giữ nguyên `0xE7FE7A80`:**
  - **Nhánh B1 (`VirtualPlcModbusTwin` .NET Loopback):** `Pressbrake.Core` (`--transport=virtual-plc` chỉ bind `127.0.0.1`) mở loopback bridge (`VirtualPlcHilBridge.cs`) gắn token phiên map thẳng vào `PlcFaultInjector`: `GUARD_TRIP` (`E12_aopd_laser_guard`) → `AopdBeamBlocked = true`; `CRITICAL` crash → `EStopActive = true`; tiếp xúc ngón cữ → `SetRobotSignals(partSeated: true, ...)`.
  - **Nhánh B2 (`SMC IEC Studio` SoftPLC ngoài .NET):** Ghi FC16 hợp lệ vào `DDS[15..20]` (`PRG_CommTask_10ms.st:41-61`): va chạm `CRITICAL` → ghi `DDS[19] = 4` (`PedalCode.EmergencyStop`, chốt ngay `STO + FaultStopped` tại `POU_01_SafetyGuard.st:73-75,141-143`); dừng mềm → ghi `DDS[15..16] = [3 (RequestStop), next_cmd_seq]` (bắt buộc tăng `DDS[16]`); bắt tay Robot → ghi `DDS[20]` đúng bitmask `HandshakeBits` (`PartSeated=0x02`, `RobotPermitApproach=0x100`, `RobotReadyToBend=0x200`, `RobotHoldingPart=0x400`). *(Ghi chú: trên SoftPLC, `AOPD` đọc từ ngõ cứng `NOT IN[2]`, nên khi `GUARD_TRIP` xảy ra trên 3D sẽ ghi `DDS[19]=4` làm đường cắt dự phòng hoặc force `IN[2] := FALSE` trên CODESYS Watch).*

#### Chế độ C — Live `SMC606-IEC` Digital Twin (Read-Only) & Blackbox `.jsonl` Replay
- **Live Twin (`Read-Only Passive Observer`):** `MachineSimStudioPublisher` trong `Pressbrake.Core` đẩy `TelemetryFrame v1.3.0` (`60 Hz` khi chuyển động, `2–5 Hz` khi đứng yên) lên `ws://127.0.0.1:8000/ws/telemetry?machine_id=<variant_id>`. `machine_sim_studio` **tuyệt đối không mở Modbus xuống tủ điện** (`hardware_authorized=false`).
- **Blackbox `.jsonl` Replay:** `drivers/pressbrake_replay.py` + `POST /api/pressbrake/replay/{load,control}` (`play | pause | seek | step | speed | jump_to_fault`) nạp trực tiếp file `.jsonl` xuất từ `BlackboxFlightRecorder.cs` (tự xử lý PascalCase, lọc dòng metadata rỗng `frameCount: 0`, phát theo `sourceMonoMs` qua chính `PressbrakeTelemetryDriver.ingest_telemetry()`).

### 2.3. Mô hình Biến dạng Dẻo Có Nhớ (**Peak Penetration Memory**) cho Tấm tôn `E22_sheet_metal`

Đặt tại `backend/src/machine_sim/plugins/pressbrake_plasticity.py` (**0 dòng sửa `core/`**) để triệt tiêu hoàn toàn hiện tượng "tôn bung như cao su về `180°`" khi `Decompression` / `AngleCheckReHit` giữ `cyclePhase = "Bending"` và giữ hình học đa bước `Step 1..N`:

1. **Trạng thái nếp gấp hoạt động $k$ (`ActiveBendMemory`):**
   - $d_{\text{peak},k} \ge 0$: độ ăn sâu cực đại từng đạt được trên bước $k$ (đơn điệu không giảm trong suốt bước $k$, kể cả qua nhiều vòng `AngleCheckReHit`).
   - $\alpha_{\text{loaded\_min},k} = \alpha_{\text{geom}}(d_{\text{peak},k}) \in [15^\circ, 180^\circ]$ (qua `compute_bend_angle_from_penetration`).
   - Độ hồi góc đàn hồi hiệu dụng:
     $$\Delta\theta_{\text{sb\_eff},k} = \Delta\theta_{\text{sb},k} \cdot \text{clamp}\!\left(\frac{180^\circ - \alpha_{\text{loaded\_min},k}}{\max(1^\circ,\; 180^\circ - \alpha_{\text{target\_loaded},k})},\; 0,\; 1\right)$$
     $$\alpha_{\text{unloaded},k} = \min\!\left(180^\circ,\; \alpha_{\text{loaded\_min},k} + \Delta\theta_{\text{sb\_eff},k}\right)$$
2. **Luật cập nhật từng khung hình (Elasto-Plastic Hysteresis):**
   - Tính $d_{\text{eff}} = \max(0,\; y_{\text{pinch},k} - y_{\text{enc\_center}} - c_{\text{compliance}})$.
   - **Ép tạo dẻo mới ($d_{\text{eff}} > d_{\text{peak},k} + \varepsilon$):** Cập nhật $d_{\text{peak},k} \leftarrow d_{\text{eff}}$, $\alpha_{\text{loaded\_min},k} \leftarrow \alpha_{\text{geom}}(d_{\text{peak},k})$, hiển thị $\alpha_{\text{curr}} = \alpha_{\text{loaded\_min},k}$, $d_{\text{sheet}} = d_{\text{eff}}$.
   - **Nhả tải / Đo góc / Tái tiếp cận nông hơn $d_{\text{peak},k}$ ($d_{\text{eff}} \le d_{\text{peak},k}$):**
     - Nếu $d_{\text{peak},k} \le 10^{-4}\text{ mm}$: tôn phẳng ($\alpha_{\text{curr}} = 180^\circ, d_{\text{sheet}} = 0$).
     - Nếu $d_{\text{peak},k} > 10^{-4}\text{ mm}$: độ xả tải chuẩn hóa $u_{\text{sb}} = \text{clamp}\!\left(\frac{d_{\text{peak},k} - d_{\text{eff}}}{\max(d_{\text{decomp}}, 0.25)},\; 0,\; 1\right)$:
       $$\alpha_{\text{curr}} = \alpha_{\text{loaded\_min},k} + u_{\text{sb}} \cdot \left(\alpha_{\text{unloaded},k} - \alpha_{\text{loaded\_min},k}\right)$$
       Khi chày nhấc hẳn ($d_{\text{eff}} = 0$), giữ nguyên góc dẻo $\alpha_{\text{unloaded},k}$ tựa trên vai cối ($Y \ge 0$).
   - **Bất biến bộ nhớ:** Không bao giờ reset $d_{\text{peak},k}$ khi `cyclePhase` chuyển sang `Idle`/`Positioning`/`Completed`; chỉ reset khi gọi tường minh `POST /api/pressbrake/machines/{id}/workpiece/reset` hoặc nạp chương trình mới.
3. **Chuỗi Đa bước (`Step 1..N`) & Nâng cấp 12 Safety Rules theo `subPhase`:**
   - Mở rộng `_build_articulated_sheet_manifolds` thành chuỗi gân đệ quy (`front_chain[]`, `rear_chain[]`), bảo toàn thể tích $V = \text{const}$ và hỗ trợ lật phôi (`flipPart`) giữa các bước để Rule 8 (`check_self_intersection()`) bắt chính xác tự va chạm trên hộp chữ U/Z/C nhiều bước.
   - `evaluate_pressbrake_safety` ưu tiên đọc `sub_phase` (nếu có): `aopd_active = aopd_installed and sub_phase in ("FastApproach", "MuteTransition")` (khớp 1:1 `POU_01_SafetyGuard.st:163-168` và `VirtualPlcStateEngine.cs:154`); `is_bending_contact` bật trên `PinchPointClamp`, `BendingPress`, `Dwell`, `AngleCheckReHit`, `WaitUnloadHold`, `Decompression`; bổ sung cảnh báo `ADVISORY` (`SF_CAM_TRACKING_DRIFT`) khi `|sf_angle_deg - theta_wing_deg| > 3.0°`.

---

## 3. Trụ cột 2 — Đa Biến thể (`PressbrakeVariantGenerator`), Quy chuẩn CAD `.STL/.STEP`, `ToolSet`/`Tooling` & `IPanelHooker`

### 3.1. `PressbrakeVariantGenerator` Khớp 1:1 `MachineDriveConfigDto` (Chuẩn `E01..E28`)

Đặt tại `backend/src/machine_sim/builder/pressbrake_variant_generator.py` (**0 dòng sửa `core/`**). Nhận `MachineDriveConfigDto` + `MachineCalibrationLimitsDto` + `throatDepthMm: float = 350.0` (optional), kiểm tra khớp `MachineSettingsValidator.cs`, xuất `MachineManifest v1.1` giữ nguyên quy ước tọa độ thế giới `O(0,0,0)` (Mép trái bàn `Z = 0`, Tâm rãnh V `X = 0`, Vai cối `Y = 0`, `+Y` up, `+X` rear, `+Z` right) và bảng mã phần tử chuẩn của `electric_servo_pressbrake_7axis/machine.json`:

| Biến thể | `RamTopology` | Các Slot `Enabled` | Cấu trúc Link & Joint Sinh ra (Chuẩn `E01..E28`) | Ràng buộc An toàn `core/` |
|---|---|---|---|---|
| **3 trục** *(Mini)* | `SingleScrewY` | `Y1, X, R` | `J_RAM_Y1` (`prismatic`, `[0,1,0]`, không tạo `dual_gantry_coupled`); 1 cụm truyền động giữa (`E06_C/E07_C/E08_C/E10_C` tại `Z = L/2`); giữ `E03_top_drive_bridge`; backgauge `J_BG_X -> J_BG_R`, ngón `E20/E21` `fixed`; `J_CROWN` `fixed`. | `y1_y2_skew_mm = 0.0`, không phát lỗi skew giả. |
| **5 trục** *(Tiết kiệm BOM)* | `DualScrewY1Y2` | `Y1, Y2, X, R, CROWN` *(hoặc `Z1`)* | `J_RAM_Y1Y2` (`dual_gantry_coupled`, `span_mm = screwCenterDistanceMm`, `pivot = [0,0,L/2]`, `tilt_sign = -1`); 2 cụm `E06/E07/E08/E10_L,R` tại `Z = (L ± S)/2`; `J_BG_X -> J_BG_R`, `E20/E21` `fixed`; `J_CROWN` (`prismatic`). | Khớp 1:1 `MachineSettingsValidator.cs:37-48` & `ADR-006`. |
| **7 trục** *(Chuẩn)* | `DualScrewY1Y2` | `Y1, Y2, X, R, Z1, Z2, CROWN` | Đầy đủ `E01..E26` tham số hóa theo `(L, S, scaleCenterDistanceMm, throatDepthMm, maxDaylightMm, maxStrokeMm)`, giữ `CRIT-03` (`E10_L/R_bellows` `origin_xyz.y = -110.0`). | Tham số mặc định `2500/2150/2050/350/420/200` tương đương `electric_servo_pressbrake_7axis/machine.json`. |
| **8 trục** *(Delta-X)* | `DualScrewY1Y2` | `Y1, Y2, X, X2, R, Z1, Z2, CROWN` *(+ tùy chọn `R2`)* | Tách cữ sau từ `E17_bg_fixed_frame` thành **2 nhánh `prismatic` độc lập**: Trái (`J_BG_X -> E18_bg_x1_carriage -> J_BG_R -> E19_bg_r1_arm -> J_BG_Z1 -> E20_bg_z1_finger`) & Phải (`J_BG_X2 -> E18_bg_x2_carriage -> J_BG_R2/fixed -> E19_bg_r2_arm -> J_BG_Z2 -> E21_bg_z2_finger`). | **CẤM dùng `dual_gantry_coupled` cho `X/X2`** vì `kinematic_tree.py:454` ghi đè `y1_y2_skew_mm` toàn cục! |
| **12 trục** *(Automation)* | `DualScrewY1Y2` | `Y1, Y2, X, R, Z1, Z2, CROWN, X2, R2, SF1, SF2` (+ tùy chọn `Y3/Y4`/`AUX1`) | Bổ sung **Sheet Followers** `E27_sf1_arm` (`J_SF1`), `E28_sf2_arm` (`J_SF2`), `revolute`, `parent = "E02_base_frame_root"`, `origin_xyz = [-V/2, 0.0, z_sf]`, **`axis = [0.0, 0.0, 1.0], sign = -1`**, `limits = [0.0, 75.0]` (`deg`). | Quy tắc bàn tay phải (`+Y` up, `-X` front): xoay cánh `-X` lên `+Y` là góc âm quanh `+Z` (`sign = -1`). |

**Bất biến Hình học & Camera:**
- `mounts.workpiece` gắn trên `E02_base_frame_root` tại **`[0.0, 0.0, L / 2]`** (tự động cân giữa mọi khổ bàn `300..6000 mm`).
- `E05_linear_scale_L/R` & `E11_scale_reader_L/R` đặt tại `Z = (L ± scaleCenterDistanceMm)/2`, `feature_flag = "LINEAR_SCALE_ENABLED"`.
- `E12_aopd_laser_guard` dài `L - 20`, `feature_flag = "AOPD_ENABLED"`.
- `drivetrain_ratio` tính trực tiếp từ `AxisDrivetrainConfigDto` (`gearboxNum/Denom`, `pulleyTeethMotor/Screw`, `screwLeadUm / 1000.0`, `invertPulseDir`).
- Frontend `viewportHelpers.ts`: mở rộng `getFloorGridTransform(worldUp, machineCategory?, envelope?)` và `getCameraPresetPose(preset, worldUp, machineCategory?, machineId?, envelope?)` (đặt `envelope?` làm **tham số thứ 5** để bảo toàn chữ ký tham số thứ 4 `machineId?: string` và 100% test `pressbrakeUx.test.ts`).

### 3.2. Quy chuẩn Nạp & Thay thế CAD (`.STL`/`.STEP`)

1. **Quy trình 4 Bước `Generate/Clone & Replace Mesh` (dùng đúng route Builder sẵn có):**
   - Bước 1: Sinh biến thể (`POST /api/pressbrake/variants/generate`) hoặc clone máy mẫu (`POST /api/machines/create` với `clone_from_id: "electric_servo_pressbrake_7axis"`).
   - Bước 2: Xuất từng cụm CAD theo hệ tọa độ chuẩn `World O(0,0,0)` (đơn vị `mm`, `+Y` up, `+X` rear, `+Z` right; `import_cad_bytes()` trong `cad_importer.py` tự chuẩn hóa đơn vị qua `cascadio` và giữ nguyên gốc tọa độ, không auto-recenter).
   - Bước 3: Thay thế mesh từng link qua `POST /api/machines/{machine_id}/cad-assets` (`link_id=<canonical_id>`, `replace_existing=true`, `attach_to_tree=true`, `max_faces=<ngưỡng nhóm>`). Cập nhật `attach_imported_cad_link` trong `builder/assembly_ops.py` bảo toàn `element_code`, `scene_group`, `visibility_group`, `default_visibility`, `xray_alpha`, `feature_flag` khi `replace_existing=true`.
   - Bước 4: Hiệu chỉnh tâm khớp bằng `POST /api/machines/{machine_id}/assembly/op` (`op: "set_joint_pivot"`, `pivot_only: true` — đã có bản vá `CRIT-04`).
2. **Tách Vỏ Che (`XRAY_GHOST`) & Tia Laser `AOPD`:**
   - Bắt buộc xuất riêng `E24_top_hood` (`SHELL_HOOD`, `XRAY_GHOST`, `0.18`) và `E25_side_guards` (`SHELL_HOOD`, `XRAY_GHOST`, `0.15`), không gộp vào `E01` hay `E03`.
   - Giữ hình học hộp tia `E12_aopd_laser_guard` (`20×2×(L-20) mm`, `feature_flag="AOPD_ENABLED"`); vỏ TX/RX trang trí (nếu có) gắn link con `IGNORE` va chạm phôi.
3. **Ngưỡng Decimation `max_faces` theo Nhóm Link (Giữ `>= 60 FPS` & Active Collision `< 4 ms/frame`):**

| Nhóm Link Chuẩn (`E01..E28`) | Visual / Import `max_faces` | Chính sách Va chạm | Mục tiêu Hiệu năng |
|---|---|---|---|
| **Cụm công nghệ nóng:** `E14_upper_punch`, `E16_lower_vdie`, `E22_sheet_metal` | `<= 3,000` *(ưu tiên `extruded_profile` giải tích)* | `PROCESS_WHEN_BENDING` / `CRITICAL` | `< 1.0 ms/frame` |
| **Cụm động quanh vùng chấn:** `E09_upper_ram`, `E13_punch_clamps`, `E15_crowning_table`, `E18..E21`, `E23`, `E27/E28` (`SF1/SF2`) | `<= 4,000` *(watertight `manifold3d.simplify`)* | `CRITICAL` / `ADVISORY` | `< 2.0 ms/frame` |
| **Khung tĩnh có họng C:** `E01_side_frame_L/R`, `E02_lower_bed` | `<= 5,000` *(bảo toàn bán kính họng C)* | `CRITICAL` với `E22` | `< 0.8 ms/frame` |
| **Ngoài vùng chấn / Vỏ che:** `E02_base_frame_root`, `E03..E08`, `E10`, `E11`, `E17`, `E24`, `E25`, `E26` | `<= 15,000` | `IGNORE` cặp nóng | `0 ms` hot-path |
| **Ngân sách Toàn máy** | **Visual `<= 180,000` tris (`< 22 MB` GPU)** | **Active Collision `<= 25,000` tris** | **`>= 60 FPS`, `< 4.0 ms`** |

### 3.3. `ToolSet`/`Tooling` Phân đoạn, Gói `.msim` Tự chứa (`.jenv`) & `WorkpieceHookerController` (`IPanelHooker`)

1. **Thư viện Khuôn Tách lớp (`backend/src/machine_sim/tooling/pressbrake_tooling.py`):**
   - **`PressbrakeToolCatalog` (`ToolSet` -> `pressbrake_tools.json`):** Định nghĩa `PunchToolDef` & `DieToolDef` độc lập máy, hỗ trợ 2 chế độ hình học:
     - `profile_2d`: Mặt cắt 2D `(x, y)` từ `PunchDto`/`DieDto` hoặc **`.DXF`** (tương thích 100% `ContourMm` của `DxfProfileImporter.cs`), chuẩn hóa gốc đỉnh chày `(0,0)` / vai cối `Y=0`.
     - `mesh_3d`: Nạp `.STL`/`.GLB` tại `tools_meshes/<tool_id>.stl` (chày cổ ngỗng 3D, tai sừng).
   - **`PressbrakeToolingSetup` (`Tooling` -> `pressbrake_tooling.json`):** Bố trí **Segmented Tooling** (`upper_stations[]`, `lower_stations[]` gồm `z_start_mm`, `flipped_180_z`, `segments: [{ offset_mm, length_mm, horn_left_mm, horn_right_mm }]`). Hợp nhất các đoạn thành 1 `LinkSolid` watertight bằng `manifold3d.Manifold.compose(...)` gắn nóng vào `E14_upper_punch` & `E16_lower_vdie` → tái dụng 100% Rule 2 và `core/collision_engine.py` với **0 dòng sửa `core/`**.
2. **Mở rộng Gói `.msim` Tự chứa (Kiểu `.jenv`, Giữ `format_version = "1.0"`):**
   - Sửa lỗi truyền thiếu `base_dir` tại `builder/package_archive.py:334` và đóng gói kèm `tools_meshes/*` khi tồn tại.
   - **Giữ nguyên `msim_package.json` với `format_version = "1.0"`** (không làm vỡ guard `!= "1.0"` và test `M7–M19`), tận dụng trường `sha256` có sẵn để niêm phong các entry pressbrake tùy chọn: `pressbrake_tools.json`, `pressbrake_tooling.json`, `tools_meshes/*`, `pressbrake_program.json`, `machine_drive_config.json`, `machine_calibration_limits.json`.
3. **`WorkpieceHookerController` (`backend/src/machine_sim/plugins/pressbrake_hooker.py`):**
   - Áp dụng phép đổi khung tham chiếu **Zero-Jump** (`PanelHolderViewModel.cs:251-262`):
     $$^{\text{Dest}}\mathbf{T}_{\text{Sheet}} = \left(^{\text{World}}\mathbf{T}_{\text{Dest}}\right)^{-1} \cdot \,^{\text{World}}\mathbf{T}_{\text{Src}} \cdot \,^{\text{Src}}\mathbf{T}_{\text{Sheet}}$$
   - 4 chế độ ưu tiên: `DIE_SHOULDER` (mặc định trên `E02_base_frame_root` tại `[0,0,L/2]`) → `PINCH_CLAMP` (`PinchPointClamp..WaitUnloadHold` / `H2`) → `SF1_SF2_FOLLOWER` (kiểm đồng bộ góc cánh) → `ROBOT_GRIPPER` (`RobotAutoCell` + `H1/H3` trên `E29_robot_gripper`).
   - **Bất biến đồng bộ Visual ↔ Collision:** Khi `T_world_sheet` khác `mounts.workpiece`, `evaluate_pressbrake_safety` bắt buộc gọi `collision_engine.set_dynamic_solid(SHEET_BODY_ID, sheet_solid, mount_name=None)`, truyền `extra_poses[SHEET_BODY_ID] = T_world_sheet`, và dùng chính `T_world_sheet` làm `t_work` trong Rule 2 & Rule 9.

---

## 4. Trụ cột 3 — Tách `routers/pressbrake.py`, Đồng bộ GitHub 2 chiều & Tích hợp Phía `pressbrake`

### 4.1. Bảo toàn `513/513` Cổng `grinding_system` & Tách dần `routers/pressbrake.py` khỏi `server/app.py` (7,777 dòng)
1. **3 Đường dẫn Bất biến (0 sửa đổi, 0 thêm file):**
   - `machine_sim_studio/docs/contracts/`
   - `machine_sim_studio/backend/src/machine_sim/core/`
   - `machine_sim_studio/machines/mr_ae20_4axis_grinder/machine.json`
2. **Mẫu Router Modular (bám sát tiền lệ `M18` `hmi/api_routes.py`):**
   - Tách toàn bộ endpoint mới sang `backend/src/machine_sim/routers/pressbrake.py` với hàm đăng ký duy nhất `register_pressbrake_routes(app, *, store, pb_manager, ...)`:
     - `POST /api/pressbrake/variants/generate`
     - `GET/POST /api/pressbrake/tooling/catalog` & `PUT /api/pressbrake/machines/{machine_id}/tooling`
     - `POST /api/pressbrake/machines/{machine_id}/workpiece/reset` & `POST .../step/{bend_index}`
     - `POST /api/pressbrake/hil/{connect,disconnect}` & `GET /api/pressbrake/hil/status`
     - `POST /api/pressbrake/replay/{load,control}`
     - `GET /api/pressbrake/health` (`< 5 ms` probe)
   - Diff trên `server/app.py` giới hạn **`~15` dòng**: giữ nguyên 3 endpoint tương thích ngược (`/api/machines/{id}/program`, `/api/machines/{id}/telemetry`, `/ws/telemetry`) ủy quyền sang `pb_manager` v1.3.0 và gọi `register_pressbrake_routes(...)` ngay cạnh `register_operator_hmi_routes(...)` tại dòng `7434`.
3. **Đồng bộ GitHub 2 chiều (`grinding_system` ↔ `pressbrake`):**
   - **Ngắn hạn cho `M4-U3`:** Phát triển nhánh PR `feat/shared-pressbrake-v1.3` trên `truyentu/grinding_system.git` (bắt buộc PASS `verify_gate.ps1 -Milestone All` `513/513` + bộ test Pressbrake v1.3.0). Phía `pressbrake` chỉ ghim commit SHA + URL trong `docs/contracts/sim_studio_pin.json` (tuyệt đối không copy mã Python vào 4 repo C#).
   - **Xử lý `.git` lồng trong `verify_gate.ps1`:** Vì GitHub lưu `machine_sim_studio/` làm thư mục con không có `.git` lồng, bổ sung fallback kiểm tag `studio-v1.1.0-hardened` trên outer repo `grinding_system` (giữ nhánh `.git` lồng cũ làm ưu tiên số 1 để máy local vẫn xanh 100%).
   - **Dài hạn (sau `M4-U3`):** Khi mở rộng máy thứ 3+, dùng `git subtree split --prefix=machine_sim_studio` tách repo độc lập `truyentu/machine_sim_studio.git` và kéo về làm Git Submodule ghim SemVer tag.

### 4.2. Tích hợp Phía `pressbrake` (`.NET 10`, Tuân thủ `ADR-001`, `ADR-002`, `modules.json` & `gate_phase2.py <= 280 dòng/file`)

#### A. Phía `Pressbrake.Core` (`repo-core`) — Mẫu **Decorator Seam** (Không Chạm God-File `CoreApplicationService.cs` 912 dòng)
- **`repo-core/src/Pressbrake.Application/` (chỉ phụ thuộc `Pressbrake.Contracts`, 0 `Process.Start`):**
  1. `SimStudioPublisherOptions.cs` (`~80` dòng): cấu hình `Enabled`, `BaseUri` (khóa cứng `IPAddress.IsLoopback` khi `HardwareAuthorized == false`), `MachineVariantId`, `TargetHz = 60`, và `JsonSerializerOptions` camelCase riêng cho HTTP/WS.
  2. `MachineSimStudioPublisher.cs` (`<= 240` dòng): thuần .NET 10 BCL (`ClientWebSocket`, `HttpClient`, `Channel<TelemetryFrame>` với `Capacity = 1, FullMode = DropOldest`), `TryEnqueueTelemetry()` `< 1 µs` không bao giờ block IPC/điều khiển; nền riêng tự nối lại với backoff `500 ms → 5 s` và cung cấp `SyncMachineAndProgramAsync(...)`.
  3. `SimPublishingTransport.cs` (`<= 90` dòng): Decorator bọc `ITransport` & `IProfileSwitchableTransport` đặt ngay trên `FlightRecordingTransport`:
     `CoreFakeTransport / Smc606ModbusTransport(loopback) -> FlightRecordingTransport -> SimPublishingTransport -> CoreApplicationService`.
- **`repo-core/src/Pressbrake.Core/`:**
  - `VirtualPlcHilBridge.cs` (`<= 160` dòng): cầu nối loopback-only `127.0.0.1` gắn token phiên cho phép `machine_sim_studio` Mode B kích hoạt `PlcFaultInjector` (`AopdBeamBlocked`, `EStopActive`, `SetRobotSignals`) khi chạy `--transport=virtual-plc`.
  - `Program.cs` (hiện `112` dòng -> `<= 230` dòng): thêm `--sim-studio-url=` và `--transport=virtual-plc` (khóa cứng `127.0.0.1` loopback; mọi `--transport` ngoài `fake`/`virtual-plc` như `smc606-live` vẫn bị chặn `HARDWARE_TRANSPORT_FORBIDDEN`). Tham chiếu gói `.local-nuget/Pressbrake.Transport.Smc606Modbus.1.3.0.nupkg` (`MIT`, `0` path leaks) **chỉ trên `Pressbrake.Core.csproj`** (giữ `Pressbrake.Application.csproj` chỉ phụ thuộc `Pressbrake.Contracts`).
- **`repo-hardware` (`VirtualPlcStateEngine.cs` / `VirtualPlcModbusTwin.cs`):** Mở tham số tùy chọn `enabledSlotsMask` (mặc định `0x7Fu`) và `dualScrewMode` (mặc định `true`) để HIL kiểm thử được cả 3/5/7/8/12 trục mà giữ tương thích ngược 100% với 40 test hiện có (tách `VirtualPlcVariantConfig.cs` nếu cần để `VirtualPlcStateEngine.cs` luôn `<= 270` dòng).
- **`repo-contracts`:** **GIỮ NGUYÊN `v1.3.0`** (`0` sửa đổi, tránh churn NuGet không cần thiết; để `throatDepthMm = 350.0` là tham số optional phía generator/publisher cho đến khi `Machine Settings` ở `M5` cần chỉnh trực tiếp).

#### B. Phía `Pressbrake.Hmi.Avalonia` (`repo-hmi`) — Out-of-Process `?embed=true` Song song Fallback `OpenGlScene3DControl`/2D Skia (`<= 128 MB` GPU)
- **Lý do kiến trúc (`ADR-002` + `modules.json`):** `WebKitGTK` vi phạm cấm `LGPL` (`modules.json:43`), `WebView2` không chạy trên Ubuntu Kiosk, và Chromium nhúng trong tiến trình có rủi ro rò rỉ VRAM 24/7 phá vỡ trần `MaxGpuCacheBytes = 128 MB`.
- **Kiến trúc 2 Tầng An toàn 24/7 (`0` gói NuGet mới, 5 file mới `<= 200` dòng dưới `Features/Simulation/`):**
  1. `ExternalSimStudioConfig.cs`: đọc `--sim-studio-url=` / `PRESSBRAKE_SIM_STUDIO_URL` (khóa cứng loopback), sanitize `machine_id`, dựng URL `?embed=true&machine=<id>&camera=ISO_FRONT_RIGHT&frameMode=XRAY_GHOST&hud=minimal`.
  2. `SimStudioHealthProbe.cs`: gọi `GET /api/pressbrake/health` (fallback `GET /api/machines`), timeout cứng `400 ms`, không chặn UI thread.
  3. `IExternalSimViewportHost.cs` & `CompanionBrowserSimHost.cs`:
     - **Windows x64:** mở cửa sổ frameless `--app=<embed_url> --window-size=1024,640` bằng Edge/Chrome sẵn có (tách hẳn tiến trình GPU khỏi HMI; fallback `TopLevel.Launcher.LaunchUriAsync`).
     - **Ubuntu 24.04 Kiosk (`x86_64`):** mở tiến trình Chromium/Firefox `--app=<embed_url>` với cờ tiết kiệm bộ nhớ (`--js-flags=--max-old-space-size=256 --disable-gpu-shader-disk-cache`), giữ nút `STOP` của `Pressbrake.Hmi.Avalonia` luôn nổi trên cùng.
     - **Quản trị Trần `128 MB` GPU:** Khi bật `3D TWIN`, gọi đồng thời **`_view3d.ReleaseReservation()` và `_view2d.ReleaseReservation()`** để tránh cấp phát VRAM kép trong tiến trình HMI; khi đóng màn `PB01-PREVIEW` hoặc `Dispose()`, tự đóng tiến trình cửa sổ phụ → triệt tiêu rò rỉ VRAM WebGL 24/7.
  4. `ExternalSimStudioLaunchBar.cs`: đóng gói nút **`3D TWIN`** + trạng thái probe để chỉ nối `<= 8` dòng vào `Pb01Preview2D3DSurfaceView.cs` (hiện `264` dòng → `<= 272` dòng, an toàn dưới trần `280` dòng và không chạm `KioskShellViewModel.cs` `351` dòng hay `Pb09ManualSurfaceView.cs` `277` dòng, giữ nguyên `56/56` PNG parity!).
- **Chuỗi Fallback Tất định 3 Cấp:**
  `Cấp 1: External 3D TWIN (?embed=true, HMI VRAM = 0)` → *(studio tắt / timeout / lỗi)* → `Cấp 2: OpenGlScene3DControl (nội bộ, <= 128 MB)` → *(GL lỗi / vượt 128 MB)* → `Cấp 3: SkiaScene2DControl (2D)`.

---

## 5. Phản biện Đối kháng Đa Góc nhìn (Adversarial Review)

| Góc nhìn | Nguy cơ / Bẫy Kỹ thuật Đã Phát hiện | Cơ chế Triệt tiêu Bắt buộc |
|---|---|---|
| **An toàn Điều khiển (`EN ISO 12622`)** | (1) HIL kết nối nhầm IP tủ thật `192.168.1.3:502`; (2) Phản hồi ngược AOPD/Collision làm lệch `0xE7FE7A80`; (3) Ẩn vỏ `XRAY_GHOST` làm tắt va chạm khung C; (4) `Process.Start` trong `repo-core/src`. | (1) Khóa `is_loopback_host()` ở cả C# và Python (`HTTP 403` / `HARDWARE_TRANSPORT_FORBIDDEN`); (2) 0 sửa đổi `smc606_register_map.json`; (3) `is_link_feature_enabled()` độc lập hoàn toàn với `default_visibility`; (4) `Pressbrake.Core` thuần client HTTP/WS. |
| **Hiệu năng 60 Hz & VRAM `<= 128 MB`** | (1) Gọi HTTP `POST /telemetry` 60 lần/giây từ `postMessage` gây xếp hàng & nhảy frame ngược; (2) CAD `80,000` tris làm `manifold3d` `> 40 ms/frame`; (3) Chạy song song OpenGL nội bộ + WebGL tràn RAM/VRAM; (4) Đẩy mesh `0x01` 60 Hz nghẽn WS. | (1) Kênh chính là **WS `/ws/telemetry`** có sequence drop-stale; (2) Decimation theo nhóm link (`<= 3k–5k` tris vùng nóng, tổng active collision `<= 25k` tris `< 4 ms`); (3) Gọi `_view3d.ReleaseReservation()` + `_view2d.ReleaseReservation()` & tự đóng cửa sổ phụ; (4) Giữ `throttle_mesh=True` (`<= 20 Hz`) trên `/ws/sim`. |
| **Hình học & Biến dạng Dẻo `E22`** | (1) Tôn bung ngược `180°` trong `Decompression`/`AngleCheckReHit`; (2) Dùng `dual_gantry_coupled` cho `X/X2` ghi đè `y1_y2_skew_mm`; (3) Ngược dấu `SF1/SF2` đâm xuống sàn; (4) Reparenting `E22` lệch khung giữa hiển thị và `CollisionEngine`. | (1) `SheetMetalPlasticMemory` lưu đơn điệu `d_peak` + xả tải đàn hồi có nhớ; (2) 2 nhánh `prismatic` độc lập cho `X/X2` & `R/R2`; (3) `axis=[0,0,1], sign=-1` trong hệ `+Y` up; (4) Đồng bộ `T_world_sheet` vào `set_dynamic_solid(..., mount_name=None)`, `extra_poses`, và `t_work` trong Rule 2 & Rule 9. |
| **Hợp đồng & Build (`v1.2 ↔ v1.3.0`)** | (1) `ContractJson` PascalCase; (2) Nullable `CommandMm`/`ActiveFaultCodes`/`MaxLoadTonPerMeter`/`Y1Y2SkewMm`; (3) Thêm `"Unknown"` vào `PedalState` gây lỗi `tsc` ở `PressbrakeStatusPanel.tsx`; (4) Đổi `format_version` trong `msim_package.json` phá gói cũ. | (1) C# camelCase riêng + Python normalize PascalCase; (2) Mọi trường nullable đều optional + guarded; (3) Cập nhật exhaustive `PEDAL_STYLE`, `ALERT_PHASE_META`, `EmbedHud.tsx`; (4) Giữ `format_version = "1.0"` + dùng `sha256` có sẵn. |
| **Quản trị `gate_phase2.py` & `513/513` Grinder** | Chạm God-file cũ (`CoreApplicationService.cs` 912 dòng, `KioskShellViewModel.cs` 351 dòng, `Pb09ManualSurfaceView.cs` 277 dòng) hoặc chạm 3 vùng đóng băng của `grinding_system`. | Dùng **Decorator Seam** + `ExternalSimStudioLaunchBar` (mọi file dirty `<= 272` dòng); `0` chạm vùng đóng băng `grinding_system`; tách sạch `routers/pressbrake.py` (`~15` dòng diff trên `app.py`). |

---

## 6. Kế hoạch Kiểm định Toàn diện (`Verification & Acceptance Plan`)

### 6.1. Phía `machine_sim_studio` (`pytest` + `npm test` + `npm run build` + `verify_gate.ps1`)
1. **Hợp đồng v1.3.0 & Tương thích Ngược:** Nạp đủ frame v1.2 7 trục, frame v1.3.0 16-slot có `UNMAPPED`/`null`, JSON PascalCase trực tiếp từ `ContractJson`/`BlackboxFlightRecorder`, `PunchDto`/`DieDto` có `maxLoadTonPerMeter=null`, và `CyclePhase="Faulted"/"Unknown"` + `PedalState="Unknown"` → `100%` test mới + `test_pressbrake.py` + `embedBridge.test.ts` + `pressbrakeUx.test.ts` + `npm run build` (`tsc`) PASS.
2. **Peak Penetration Memory & Đa bước `E22`:** Kiểm `Decompression` (`d_eff > 0`) không bung về `180°`; `AngleCheckReHit` giữ góc khi nhấc đo và ăn sâu hơn khi dập bù (`sai số < 0.05°`); bài chấn 3 bước chữ U bảo toàn thể tích `>= 99%` và Rule 8 bắt tự va chạm; `12/12` safety rules PASS với `subPhase`.
3. **Biến thể `3/5/7/8/12` Trục, CAD, Tooling, `.msim` & `IPanelHooker`:** Tất cả 5 biến thể vượt `MachineManifest.model_validate()`, `8`-trục `X1 != X2` không ghi đè `y1_y2_skew_mm`, `SF1/SF2` quay `+45°` nâng cánh `-X` lên `+Y`, decimation `<= 4k` tris đạt `< 4 ms/frame`, ghép khuôn phân đoạn DXF + STL, `.msim` roundtrip giữ `format_version="1.0"` + `sha256`, và `WorkpieceHookerController` Zero-Jump sai số `< 1e-6 mm` khớp 100% giữa visual và collision.
4. **Mode B HIL & Mode C Replay:** `HOLDING_INT32_CDAB` khớp từng bit với `DintRegisterCodec.cs`; đọc nguyên tử 4 chunk `DDS[0..22]` + `DDS[64..192]` từ `VirtualPlcModbusTwin` (`127.0.0.1`), kiểm `0xE7FE7A80`, kiểm torn-read retry, phản hồi ngược AOPD `< 50 ms`, chặn non-loopback `HTTP 403`, và replay file `.jsonl` thật (gồm file rỗng chỉ có metadata).
5. **Bảo toàn `grinding_system`:** `verify_gate.ps1 -Milestone All` PASS **`513/513`**, `git diff` 3 đường dẫn đóng băng = rỗng.

### 6.2. Phía `pressbrake` (`.NET 10` xUnit + `gate_phase2.py` + `gate_local.ps1 -Strict`)
1. **`Pressbrake.Core`:** Unit test `MachineSimStudioPublisher` (camelCase 16-slot, non-blocking `< 1 ms`, khóa loopback); E2E `--transport=virtual-plc` (loopback) đẩy `60 FPS` sang mock WS server + vẫn chặn `--transport=smc606-live` (`HARDWARE_TRANSPORT_FORBIDDEN`); xác nhận `0` `Process.Start` (`NO_OS_MOUNT_EXEC_IN_CORE`).
2. **`Pressbrake.Hmi.Avalonia`:** Unit test `ExternalSimStudioConfig`, `SimStudioHealthProbe`, chuỗi fallback 3 cấp `3D TWIN -> OpenGlScene3DControl -> SkiaScene2DControl`, xác nhận `AllocatedGpuBytes == 0` khi mở External Twin và `MaxGpuCacheBytes == 128 MB`; bảo toàn `56/56` PNG parity.
3. **Cổng Quản trị & Zero-Leak:** `gen_smc606_registers.py --check`, `export_plcopen_xml.py --check`, `gate_phase2.py --unit M4-U3` (`0` vi phạm), và `gate_local.ps1 -Strict` (`0` leaks, `29/29` baselines, `13/13` checksums) đều PASS.

---

## 7. Quyết định Kiến trúc Đã Chốt (`Approved Decisions — 2026-12-04`)

1. **Thứ tự thực thi (`M4-U1` → `M4-U2` → `M4-U3`):** Thực thi dứt điểm `M4-U1` (`PB-DEBT-06`, tách `CoreApplicationService` trong `repo-core`) và `M4-U2` (`PB-DEBT-08`, tách `KioskShellViewModel` & `Pb09ManualSurfaceView` trong `repo-hmi`) trước khi triển khai `M4-U3`, để `M4-U3` tích hợp sạch cả `PB01-PREVIEW` lẫn nút mở `3D TWIN` từ `PB09` mà không vướng nợ God-file.
2. **Chiến lược Git 2 chiều cho `machine_sim_studio` & `verify_gate.ps1`:** Phát triển phân hệ Python/TS trên nhánh PR `feat/shared-pressbrake-v1.3` trong `truyentu/grinding_system.git` kèm bổ sung nhánh fallback kiểm tag outer repo cho `verify_gate.ps1` (do bản clone GitHub không có `.git` lồng); sau khi merge xanh toàn diện mới dùng `git subtree split` tách thành repo độc lập `truyentu/machine_sim_studio.git` cho các dòng máy thứ 3+.
3. **Phạm vi `VirtualPlcStateEngine` tại `M4-U3`:** Chỉ mở cấu hình tùy chọn `enabledSlotsMask` + `dualScrewMode` (`VirtualPlcVariantConfig.cs`, mặc định giữ nguyên `0x7Fu`/`true`) ở `M4-U3`; logic mô phỏng Cam `SF1/SF2` & `AngleCheckReHit` trên PLC ảo giữ đúng về `M5-U1` theo `phase2-milestones.json`.
4. **Nghiệm thu Ubuntu 24.04 Kiosk (`PB-DEBT-03`):** Ở `M4-U3` hoàn tất 100% unit/E2E tests và kiểm chứng vận hành trên Windows x64 (xác nhận chuỗi fallback 3 cấp, giải phóng VRAM `AllocatedGpuBytes == 0` khi mở Twin và `<= 128 MB` ở chế độ nội bộ); bước đo thực địa Wayland/X11 + soak test 48–72h trên IPC Intel N97/N100 ghép chung đợt đóng `PB-DEBT-03`.
