# Pressbrake Control — Industrial CNC Pressbrake Software Suite (`.NET 10` + `DA-69S` UI-V2)

Complete offline/online industrial pressbrake CNC controller, CAM bend-sequence & tooling ecosystem, 60+ fps OpenGL 3D Foil simulation HMI (`Avalonia 11.3` + `Silk.NET.OpenGL`), and SMC606 Modbus hardware transport boundary.

> **Hardware Safety:** `hardware_authorized=false` is enforced by default across Core, HMI, and Simulation layers (`--transport=virtual-plc` / `--transport=fake`). Physical machine motion requires explicit hardware authorization.

## Repository Layout (5-Module IP Boundary)

| Folder | Role | Stack |
|---|---|---|
| `repo-contracts/` | Versioned IPC, DTO, 16-slot telemetry & `ITransport` contracts (`v1.3.5`) | Pure `.NET 10` (MIT) |
| `repo-core/` | Domain, Air-Bending Physics (`CNC-U6`), SQLite Tooling Catalog (`28+` Amada/Wila tools + holders/risers), 4-level BVH Swept Collision & Multi-Station/Multi-Setup CAM Planner (`CAM-U5`, `TOOLING-U7`), Local IPC Host | Pure `.NET 10` + SQLite |
| `repo-hardware/` | SMC606 Modbus TCP/RTU transport & deterministic Fake/Virtual-PLC transport | Pure `.NET 10` |
| `repo-hmi/` | `DA-69S` UI-V2 HMI (`DM01..DM10`), interactive Tool Picker, 6-phase auto-cycle & 60+ fps OpenGL 3D Foil renderer (`LowLatencyDxgiSwapChain` + GPU VAO cache + 2-pass CAD depth prepass) | `.NET 10` + Avalonia 11.3 + OpenGL |
| `sidecar-g2-overlay/` | Git-tracked G2 `.STEP` B-Rep/AAG/Unfold/Foil sidecar modules + 23 golden `.STEP` fixtures (`L1..L4`) | Python 3.12+ (loopback `127.0.0.1:8000` only) |
| `docs/` & `scripts/` | Knowledge base (`kb/01..08`), 28-tool catalog seed, formula oracle verifier, governance checksums (`lock_rules.py`), strict CI gate (`gate_local.ps1/.sh`), and standalone simulation exporter | Markdown / Python / PowerShell |

## Companion Machine Simulation Repository

The standalone 3D machine simulation sidecar & OpenGL viewer is mirrored on:
- `https://github.com/truyentu/grinding_system` (branch `feat/pressbrake-machine-sim-v1.3.5`, pinned in `docs/contracts/sim_studio_pin.json`)

Sync the Python sidecar into `artifacts/sim-engine/`:
```bash
python scripts/sync_pressbrake_sim_engine.py --check
python scripts/sync_pressbrake_sim_engine.py --source <path-to-grinding_system-clone> --output artifacts/sim-engine
```

## Quick Start (Build & Test All 373 xUnit Tests)

### 1. Bootstrap local NuGet packages (`Pressbrake.Contracts` & `Pressbrake.Transport.Smc606Modbus`)
```bash
dotnet pack repo-contracts/src/Pressbrake.Contracts/Pressbrake.Contracts.csproj -c Release -o .local-nuget
dotnet pack repo-hardware/src/Pressbrake.Transport.Smc606Modbus/Pressbrake.Transport.Smc606Modbus.csproj -c Release -o .local-nuget
```

### 2. Build & test all 4 `.NET 10` solutions (`373` xUnit tests)
```bash
dotnet test repo-contracts/Pressbrake.Contracts.slnx -c Release
dotnet test repo-hardware/Pressbrake.Hardware.slnx -c Release
dotnet test repo-core/Pressbrake.Core.slnx -c Release
dotnet test repo-hmi/Pressbrake.Hmi.slnx -c Release
```

### 3. Run Governance & Formula Oracle Verification
```bash
python scripts/lock_rules.py --verify
python scripts/sync_pressbrake_sim_engine.py --check
python docs/step-sheet-metal-papers/tools/verify_formulas.py
```

### 4. Run Local Stack (Virtual-PLC Safe Mode)
```bash
# Terminal 1: Pressbrake Core (virtual-plc, hardware_authorized=false)
dotnet run --project repo-core/src/Pressbrake.Core/Pressbrake.Core.csproj -c Release -- --transport=virtual-plc

# Terminal 2: Pressbrake HMI UI-V2 DA-69S (1600x900)
dotnet run --project repo-hmi/src/Pressbrake.Hmi.Avalonia/Pressbrake.Hmi.Avalonia.csproj -c Release -- --ui=v2 --resolution=1600x900
```
