#!/usr/bin/env python3
"""Export a clean, standalone Git repository for Machine Simulation (GitHub A).

Packages BOTH:
  1. `sidecar-python/`: Python 3.12+ 3D Pressbrake sidecar (`machine_sim`, LGPL-2.1 isolated)
     from `artifacts/sim-engine/` + full pytest suite + 23 golden `.STEP` fixtures (`L1..L4`).
  2. `dotnet-sim/`: Pure `.NET 10` simulation engine (`Contracts`, `Domain`, `Calculation`,
     `Simulation.Geometry`), standalone 60+ fps OpenGL 3D Viewer (`Pressbrake.SimViewer.Avalonia`),
     and 77 xUnit physics + geometry + collision + tooling tests.

Enforces zero-junk, zero-grinder, zero-PLC/HMI-leak hygiene, initializes a clean `main` branch
without modifying or pushing anything in the main pressbrake workspace.
"""
from __future__ import annotations

import argparse
import json
import pathlib
import re
import shutil
import subprocess
import sys

SKIP_DIR_NAMES = {"bin", "obj", ".git", ".venv", "__pycache__", ".pytest_cache", "TestResults"}
SKIP_SUFFIXES = {".pdb", ".snupkg", ".pyc", ".pyo", ".db", ".db-shm", ".db-wal"}
FORBIDDEN_PATH_TOKENS = (
    "mr_ae20", "grinding", "grinder", "gcode", "smc606modbus",
    "606bas", "dmc_motion", "delemv2", "kioskshell", "sqlite",
)

RENDERING_FILES_FROM_HMI = (
    "Rendering/FoilHingeKinematicsClient.cs", "Rendering/FoilOpenGlRenderer.cs",
    "Rendering/FoilOpenGlRenderer.Tooling.cs", "Rendering/FoilOpenGlRenderer.ToolingMesh.cs",
    "Rendering/FoilToolingMeshCache.cs", "Rendering/Mesh3DBufferBuilder.cs",
    "Rendering/NativePressbrakeSceneStore.cs", "Rendering/NativePressbrakeSceneStore.Foil.cs",
    "Rendering/NativePressbrakeSceneStore.Parsing.cs", "Rendering/NativeSimStreamClient.cs",
    "Rendering/OpenGlScene3DControl.cs", "Rendering/OpenGlScene3DControl.Foil.cs",
    "Rendering/PressbrakeGlMeshRenderer.cs", "Rendering/PressbrakeGlMeshRenderer.Math.cs",
    "Rendering/SceneRenderBudgetAndState.cs", "Rendering/SimMeshBinaryCodec.cs",
    "Rendering/SkiaScene2DControl.cs", "Rendering/SkiaScene2DRenderer.cs",
    "Features/Simulation/ExternalSimStudioConfig.cs",
    "Features/Simulation/PressbrakeSimSidecarSupervisor.cs",
    "Features/Simulation/SimStudioHealthProbe.cs",
)
RENAMED_HMI_FILES = (("Shell/DelemV2/SixPhaseBendCycleController.cs", "Rendering/SixPhaseBendCycleController.cs"),)

STANDALONE_CONFTEST_PY = '''"""Ensure pytest resolves local `sidecar-python/backend/src` first."""

from __future__ import annotations

import sys
from pathlib import Path

_BACKEND_SRC = Path(__file__).resolve().parent.parent / "src"
_SRC_STR = str(_BACKEND_SRC)
if _BACKEND_SRC.is_dir() and _SRC_STR not in sys.path:
    sys.path.insert(0, _SRC_STR)
'''

STANDALONE_SLNX = """<Solution>
  <Folder Name="/src/">
    <Project Path="src/Pressbrake.Contracts/Pressbrake.Contracts.csproj" />
    <Project Path="src/Pressbrake.Domain/Pressbrake.Domain.csproj" />
    <Project Path="src/Pressbrake.Calculation/Pressbrake.Calculation.csproj" />
    <Project Path="src/Pressbrake.Simulation.Geometry/Pressbrake.Simulation.Geometry.csproj" />
    <Project Path="src/Pressbrake.SimViewer.Avalonia/Pressbrake.SimViewer.Avalonia.csproj" />
  </Folder>
  <Folder Name="/tests/">
    <Project Path="tests/Pressbrake.Calculation.Tests/Pressbrake.Calculation.Tests.csproj" />
    <Project Path="tests/Pressbrake.Simulation.Tests/Pressbrake.Simulation.Tests.csproj" />
  </Folder>
</Solution>
"""

STANDALONE_DIRECTORY_BUILD_PROPS = """<Project>
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <Deterministic>true</Deterministic>
    <PublishTrimmed>false</PublishTrimmed>
  </PropertyGroup>
</Project>
"""


def copy_filtered_tree(src: pathlib.Path, dst: pathlib.Path) -> int:
    count = 0
    for p in sorted(src.rglob("*")):
        rel = p.relative_to(src)
        if any(part in SKIP_DIR_NAMES for part in rel.parts):
            continue
        if p.is_dir():
            continue
        if p.suffix.lower() in SKIP_SUFFIXES or p.name.lower() == "packages.lock.json":
            continue
        out_p = dst / rel
        out_p.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(p, out_p)
        count += 1
    return count


def rewrite_contracts_package_to_project_ref(csproj: pathlib.Path, rel_to_contracts: str) -> None:
    txt = csproj.read_text(encoding="utf-8")
    repl = f'<ProjectReference Include="{rel_to_contracts}" />'
    updated = re.sub(r'<PackageReference\s+Include="Pressbrake\.Contracts"\s+Version="[^"]+"\s*/>', lambda _: repl, txt)
    csproj.write_text(updated, encoding="utf-8", newline="\n")


def patch_golden_step_lookup(cs_file: pathlib.Path) -> None:
    txt = cs_file.read_text(encoding="utf-8")
    patched = txt.replace('"sidecar-g2-overlay"', '"sidecar-python"')
    cs_file.write_text(patched, encoding="utf-8", newline="\n")


def export_python_sidecar(root: pathlib.Path, out_root: pathlib.Path) -> int:
    sim_engine = root / "artifacts" / "sim-engine"
    overlay_tests = root / "sidecar-g2-overlay" / "backend" / "tests"
    if not (sim_engine / "sync_manifest.json").is_file():
        raise FileNotFoundError(f"Missing synced sim-engine manifest: {sim_engine / 'sync_manifest.json'}")

    manifest = json.loads((sim_engine / "sync_manifest.json").read_text(encoding="utf-8"))
    dst_py = out_root / "sidecar-python"
    count = 0
    for rel in manifest["sha256"].keys():
        src_f = sim_engine / rel
        if not src_f.is_file():
            raise FileNotFoundError(f"Missing manifest file in artifacts/sim-engine: {rel}")
        dst_f = dst_py / rel
        dst_f.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src_f, dst_f)
        count += 1

    shutil.copy2(sim_engine / "sync_manifest.json", dst_py / "sync_manifest.json")
    count += 1

    # Copy both sidecar isolation tests and full G2 + 23 golden .STEP test suite
    dst_tests = dst_py / "backend" / "tests"
    dst_tests.mkdir(parents=True, exist_ok=True)
    sidecar_only_test = sim_engine / "backend" / "tests" / "test_pressbrake_sidecar_only.py"
    if sidecar_only_test.is_file():
        shutil.copy2(sidecar_only_test, dst_tests / sidecar_only_test.name)
        count += 1
    count += copy_filtered_tree(overlay_tests, dst_tests)
    (dst_tests / "conftest.py").write_text(STANDALONE_CONFTEST_PY, encoding="utf-8", newline="\n")
    return count


def export_dotnet_simulation(root: pathlib.Path, templates_dir: pathlib.Path, out_root: pathlib.Path) -> int:
    dst_dn = out_root / "dotnet-sim"
    dst_dn.mkdir(parents=True, exist_ok=True)
    (dst_dn / "Directory.Build.props").write_text(STANDALONE_DIRECTORY_BUILD_PROPS, encoding="utf-8", newline="\n")
    (dst_dn / "Pressbrake.MachineSim.slnx").write_text(STANDALONE_SLNX, encoding="utf-8", newline="\n")
    count = 2

    projects = (
        (root / "repo-contracts/src/Pressbrake.Contracts", dst_dn / "src/Pressbrake.Contracts", None),
        (root / "repo-core/src/Pressbrake.Domain", dst_dn / "src/Pressbrake.Domain", r"..\Pressbrake.Contracts\Pressbrake.Contracts.csproj"),
        (root / "repo-core/src/Pressbrake.Calculation", dst_dn / "src/Pressbrake.Calculation", r"..\Pressbrake.Contracts\Pressbrake.Contracts.csproj"),
        (root / "repo-core/src/Pressbrake.Simulation.Geometry", dst_dn / "src/Pressbrake.Simulation.Geometry", r"..\Pressbrake.Contracts\Pressbrake.Contracts.csproj"),
        (root / "repo-core/tests/Pressbrake.Calculation.Tests", dst_dn / "tests/Pressbrake.Calculation.Tests", None),
        (root / "repo-core/tests/Pressbrake.Simulation.Tests", dst_dn / "tests/Pressbrake.Simulation.Tests", None),
    )
    for src_dir, dst_dir, contracts_ref in projects:
        count += copy_filtered_tree(src_dir, dst_dir)
        if contracts_ref:
            for csproj in dst_dir.glob("*.csproj"):
                rewrite_contracts_package_to_project_ref(csproj, contracts_ref)

    # Patch golden STEP relative folder name in Simulation.Tests
    for test_cs in (
        dst_dn / "tests/Pressbrake.Simulation.Tests/CamPlanningOraclesAndGoldenStepTests.cs",
        dst_dn / "tests/Pressbrake.Simulation.Tests/ToolingU7Topic08OracleTests.cs",
    ):
        if test_cs.is_file():
            patch_golden_step_lookup(test_cs)

    # Assemble standalone 60+ fps OpenGL 3D Viewer project
    hmi_src = root / "repo-hmi/src/Pressbrake.Hmi.Avalonia"
    viewer_dst = dst_dn / "src/Pressbrake.SimViewer.Avalonia"
    viewer_dst.mkdir(parents=True, exist_ok=True)
    for src_rel, dst_rel in [*((r, r) for r in RENDERING_FILES_FROM_HMI), *RENAMED_HMI_FILES]:
        src_f = hmi_src / src_rel
        if not src_f.is_file():
            raise FileNotFoundError(f"Missing OpenGL rendering source: {src_f}")
        dst_f = viewer_dst / dst_rel
        dst_f.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src_f, dst_f)
        count += 1

    for tpl_name, dst_name in (
        ("Pressbrake.SimViewer.Avalonia.csproj", "Pressbrake.SimViewer.Avalonia.csproj"),
        ("SimViewerProgram.cs", "Program.cs"),
        ("SimViewerController.cs", "SimViewerController.cs"),
        ("SimViewerWindow.cs", "SimViewerWindow.cs"),
    ):
        shutil.copy2(templates_dir / tpl_name, viewer_dst / dst_name)
        count += 1

    # Include calculation reference dataset required by Calculation.Tests
    calc_ref = root / "docs/calculation-reference-cases.json"
    if calc_ref.is_file():
        dst_docs = out_root / "docs"
        dst_docs.mkdir(parents=True, exist_ok=True)
        shutil.copy2(calc_ref, dst_docs / calc_ref.name)
        count += 1

    return count


def audit_exported_tree(out_root: pathlib.Path) -> list[str]:
    violations: list[str] = []
    for p in sorted(out_root.rglob("*")):
        rel = p.relative_to(out_root)
        if any(part in SKIP_DIR_NAMES for part in rel.parts) or not p.is_file():
            continue
        low = rel.as_posix().lower()
        for bad in FORBIDDEN_PATH_TOKENS:
            if bad in low:
                violations.append(f"FORBIDDEN_TOKEN '{bad}' in {rel.as_posix()}")
        if p.suffix.lower() in SKIP_SUFFIXES:
            violations.append(f"FORBIDDEN_EXT '{p.suffix}' in {rel.as_posix()}")
    return violations


def init_clean_git_repo(root: pathlib.Path, out_root: pathlib.Path) -> str:
    if not (out_root / ".git").exists():
        subprocess.run(["git", "-C", str(out_root), "init", "-b", "main"], check=True)
    for key, fallback in (("user.name", "Pressbrake Maintainer"), ("user.email", "maintainer@pressbrake.local")):
        val = subprocess.run(["git", "-C", str(root), "config", "--get", key], capture_output=True, text=True).stdout.strip() or fallback
        subprocess.run(["git", "-C", str(out_root), "config", key, val], check=True)
    subprocess.run(["git", "-C", str(out_root), "add", "-A"], check=True)
    status = subprocess.check_output(["git", "-C", str(out_root), "status", "--porcelain"], text=True).strip()
    if status:
        rev_count = subprocess.run(["git", "-C", str(out_root), "rev-list", "--count", "HEAD"], capture_output=True, text=True)
        cmd = ["git", "-C", str(out_root), "commit"]
        if rev_count.returncode == 0 and rev_count.stdout.strip() == "1":
            cmd.append("--amend")
        cmd.extend(["-m", "feat: standalone pressbrake machine simulation suite (Python STEP/Foil sidecar + .NET 10 geometry & 60fps OpenGL 3D viewer)"])
        subprocess.run(cmd, check=True)
    return subprocess.check_output(["git", "-C", str(out_root), "rev-parse", "--short", "HEAD"], text=True).strip()


def main() -> int:
    parser = argparse.ArgumentParser(description="Export standalone pressbrake-machine-sim Git repository.")
    parser.add_argument("--output", type=pathlib.Path, default=pathlib.Path("artifacts/export/pressbrake-machine-sim"))
    parser.add_argument("--no-git-init", action="store_true", help="Skip git init/commit")
    args = parser.parse_args()
    root = pathlib.Path(__file__).resolve().parent.parent
    templates_dir = root / "scripts" / "machine_sim_export_templates"
    out_root = (root / args.output).resolve() if not args.output.is_absolute() else args.output.resolve()
    out_root.mkdir(parents=True, exist_ok=True)
    py_count = export_python_sidecar(root, out_root)
    dn_count = export_dotnet_simulation(root, templates_dir, out_root)
    for src_name, dst_name in (("README.md", "README.md"), ("LICENSE-BOUNDARIES.md", "LICENSE-BOUNDARIES.md"), ("gitignore.template", ".gitignore")):
        shutil.copy2(templates_dir / src_name, out_root / dst_name)
    violations = audit_exported_tree(out_root)
    if violations:
        for v in violations:
            print("AUDIT FAIL:", v, file=sys.stderr)
        return 1
    head = "NO_GIT" if args.no_git_init else init_clean_git_repo(root, out_root)
    print(f"EXPORT_MACHINE_SIM=PASS (output={out_root}, python_files={py_count}, dotnet_files={dn_count}, head={head}, 0 violations)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
