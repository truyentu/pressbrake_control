#!/usr/bin/env python3
"""Sync and validate the Pressbrake-only 3D simulation sidecar package (M4-U4 + UI-V2 G2).

Copies ONLY the allowlisted Pressbrake + core geometry/kinematics modules pinned in
`docs/contracts/sim_studio_pin.json` plus the git-tracked `sidecar-g2-overlay/` G2 modules,
while rejecting all grinder, MR-AE20, G-code, CAM, operator HMI, and React frontend SPA files.
"""
from __future__ import annotations

import argparse
import hashlib
import importlib.util
import json
import pathlib
import re
import shutil
import subprocess
import sys

HEX40_RE = re.compile(r"^[0-9a-f]{40}$")

ALLOWLIST_REL_PATHS: tuple[str, ...] = (
    "backend/pyproject.toml", "backend/src/machine_sim/__init__.py",
    "backend/src/machine_sim/pressbrake_sidecar_app.py",
    "backend/src/machine_sim/core/__init__.py", "backend/src/machine_sim/core/collision_engine.py",
    "backend/src/machine_sim/core/geometry_builder.py", "backend/src/machine_sim/core/kinematic_tree.py",
    "backend/src/machine_sim/core/manifest_schema.py", "backend/src/machine_sim/core/virtual_sensors.py",
    "backend/src/machine_sim/builder/__init__.py", "backend/src/machine_sim/builder/assembly_ops.py",
    "backend/src/machine_sim/builder/cad_importer.py", "backend/src/machine_sim/builder/package_archive.py",
    "backend/src/machine_sim/builder/pressbrake_variant_generator.py",
    "backend/src/machine_sim/builder/step_sheet_unfolder.py",
    "backend/src/machine_sim/builder/step_sheet_unfolder_clustering.py",
    "backend/src/machine_sim/builder/step_unfold_math.py",
    "backend/src/machine_sim/builder/step_brep_parser.py",
    "backend/src/machine_sim/builder/step_aag_classifier.py",
    "backend/src/machine_sim/builder/step_flat_tree_helpers.py",
    "backend/src/machine_sim/builder/step_flat_pattern_2d.py",
    "backend/src/machine_sim/builder/step_foil_hinge_builder.py",
    "backend/src/machine_sim/drivers/__init__.py", "backend/src/machine_sim/drivers/plc_config_mapper.py",
    "backend/src/machine_sim/drivers/pressbrake_hil_driver.py", "backend/src/machine_sim/drivers/pressbrake_replay.py",
    "backend/src/machine_sim/drivers/pressbrake_telemetry.py", "backend/src/machine_sim/drivers/smc606_bridge.py",
    "backend/src/machine_sim/drivers/trajectory_player.py",
    "backend/src/machine_sim/plugins/__init__.py", "backend/src/machine_sim/plugins/base_plugin.py",
    "backend/src/machine_sim/plugins/pressbrake_bending.py", "backend/src/machine_sim/plugins/pressbrake_g2_hooks.py",
    "backend/src/machine_sim/plugins/pressbrake_hooker.py", "backend/src/machine_sim/plugins/pressbrake_plasticity.py",
    "backend/src/machine_sim/routers/__init__.py", "backend/src/machine_sim/routers/pressbrake.py",
    "backend/src/machine_sim/routers/pressbrake_v2.py",
    "backend/src/machine_sim/tooling/__init__.py", "backend/src/machine_sim/tooling/pressbrake_tooling.py",
    "machines/electric_servo_pressbrake_7axis/machine.json",
    "machines/electric_servo_pressbrake_7axis/sample_program.json",
)

G2_OVERLAY_REL_PATHS: tuple[str, ...] = (
    "backend/src/machine_sim/builder/step_sheet_unfolder.py",
    "backend/src/machine_sim/builder/step_sheet_unfolder_clustering.py",
    "backend/src/machine_sim/builder/step_unfold_math.py",
    "backend/src/machine_sim/builder/step_brep_parser.py",
    "backend/src/machine_sim/builder/step_aag_classifier.py",
    "backend/src/machine_sim/builder/step_flat_tree_helpers.py",
    "backend/src/machine_sim/builder/step_flat_pattern_2d.py",
    "backend/src/machine_sim/builder/step_foil_hinge_builder.py",
    "backend/src/machine_sim/plugins/pressbrake_g2_hooks.py",
    "backend/src/machine_sim/routers/pressbrake_v2.py",
    "backend/tests/test_g2_sidecar_step_and_sequence.py",
)

FORBIDDEN_PATH_TOKENS: tuple[str, ...] = (
    "mr_ae20", "grinding", "grinder", "gcode", "/cam/", "frontend",
    "laser_tube", "welder_3p2r", "painter_3p2r", "/hmi/", "certification",
    "headless_batch", "tool_library", "server/app.py", "606bas", "dmc_motion",
)


def is_forbidden_rel_path(rel_posix: str) -> str | None:
    norm = "/" + rel_posix.replace("\\", "/").lstrip("/").lower()
    if "/../" in norm or norm.endswith("/..") or "\x00" in norm:
        return "path_traversal"
    return next((tok for tok in FORBIDDEN_PATH_TOKENS if tok in norm), None)


def validate_pin(root: pathlib.Path) -> tuple[dict, list[str]]:
    errors: list[str] = []
    pin_path = root / "docs/contracts/sim_studio_pin.json"
    if not pin_path.is_file():
        return {}, [f"Missing pin file: {pin_path}"]
    pin = json.loads(pin_path.read_text(encoding="utf-8"))

    commit = str(pin.get("commit", ""))
    if not HEX40_RE.match(commit):
        errors.append(f"Invalid pinned commit SHA: {commit!r}")
    if pin.get("hardware_authorized") is not False:
        errors.append("sim_studio_pin.json must enforce hardware_authorized=false")
    if pin.get("register_map_crc32") != "0xE7FE7A80":
        errors.append(f"Unexpected register_map_crc32: {pin.get('register_map_crc32')!r}")
    asgi_entry = str(pin.get("sidecar_asgi_entry", ""))
    if asgi_entry != "machine_sim.pressbrake_sidecar_app:app":
        errors.append(f"Unexpected sidecar_asgi_entry: {asgi_entry!r}")
    bind = str(pin.get("sidecar_bind", ""))
    if not bind.startswith(("127.0.0.1:", "[::1]:", "localhost:")):
        errors.append(f"Non-loopback sidecar_bind rejected: {bind!r}")

    for rel in ALLOWLIST_REL_PATHS:
        bad = is_forbidden_rel_path(rel)
        if bad is not None:
            errors.append(f"Allowlist entry '{rel}' matched forbidden token '{bad}'")

    overlay_root = root / "sidecar-g2-overlay"
    for rel in G2_OVERLAY_REL_PATHS:
        bad = is_forbidden_rel_path(rel)
        if bad is not None:
            errors.append(f"Overlay entry '{rel}' matched forbidden token '{bad}'")
        ov_file = overlay_root / rel
        if not ov_file.is_file():
            errors.append(f"Missing git-tracked G2 sidecar overlay file: sidecar-g2-overlay/{rel}")
        elif len(ov_file.read_text(encoding="utf-8").splitlines()) > 280:
            errors.append(f"Overlay file exceeds 280-line limit: sidecar-g2-overlay/{rel}")

    svc_path = root / "docs/deploy/systemd/pressbrake-sim.service"
    if not svc_path.is_file():
        errors.append(f"Missing systemd unit: {svc_path}")
    else:
        svc_txt = svc_path.read_text(encoding="utf-8")
        for token in (asgi_entry, "--host 127.0.0.1", "MemoryMax=512M", "CPUQuota=50%"):
            if token not in svc_txt:
                errors.append(f"pressbrake-sim.service missing required directive '{token}'")
        if "NoNewPrivileges=true" not in svc_txt and "NoNewPrivileges=yes" not in svc_txt:
            errors.append("pressbrake-sim.service missing NoNewPrivileges=true")

    return pin, errors


def resolve_studio_root(source: pathlib.Path, pin: dict) -> pathlib.Path:
    subdir = str(pin.get("studio_subdir", "machine_sim_studio")).strip("/")
    direct = source / subdir
    return direct.resolve() if direct.is_dir() else source.resolve()


def validate_source_tree(
    source: pathlib.Path, overlay_root: pathlib.Path, pin: dict
) -> tuple[pathlib.Path, list[str]]:
    errors: list[str] = []
    studio_root = resolve_studio_root(source, pin)
    if not studio_root.is_dir():
        return studio_root, [f"Source studio directory not found: {studio_root}"]
    if (source / ".git").exists():
        head = subprocess.check_output(
            ["git", "-C", str(source), "rev-parse", "HEAD"], text=True, encoding="utf-8"
        ).strip()
        if head != pin.get("commit"):
            errors.append(f"Source HEAD {head} does not match pinned commit {pin.get('commit')}")

    for rel in ALLOWLIST_REL_PATHS:
        if not (overlay_root / rel).is_file() and not (studio_root / rel).is_file():
            errors.append(f"Missing pinned pressbrake engine file: {rel}")

    pkg_arch = studio_root / "backend/src/machine_sim/builder/package_archive.py"
    if pkg_arch.is_file() and "\nfrom machine_sim.gcode." in pkg_arch.read_text(encoding="utf-8"):
        errors.append("package_archive.py contains top-level gcode import (must stay lazy)")
    return studio_root, errors


def _load_g2_patcher(overlay_root: pathlib.Path):
    hook_py = overlay_root / "backend/src/machine_sim/plugins/pressbrake_g2_hooks.py"
    spec = importlib.util.spec_from_file_location("pressbrake_g2_hooks", hook_py)
    if spec is None or spec.loader is None:
        raise RuntimeError(f"Cannot load G2 hooks from {hook_py}")
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod.apply_g2_source_patches


def sync_engine(
    studio_root: pathlib.Path | None,
    overlay_root: pathlib.Path,
    output_dir: pathlib.Path,
    pin: dict,
    dry_run: bool,
) -> dict:
    out_res = output_dir.resolve()
    if studio_root is not None:
        for rel in ALLOWLIST_REL_PATHS:
            if is_forbidden_rel_path(rel) is not None:
                raise ValueError(f"Refusing forbidden path '{rel}'")
            src_file = (overlay_root / rel) if (overlay_root / rel).is_file() else (studio_root / rel)
            src_res = src_file.resolve()
            if not dry_run:
                dst_file = (output_dir / rel).resolve()
                if not dst_file.is_relative_to(out_res):
                    raise ValueError(f"Refusing write outside output root: {rel}")
                dst_file.parent.mkdir(parents=True, exist_ok=True)
                if src_res != dst_file:
                    shutil.copy2(src_res, dst_file)

    if not dry_run:
        for rel in G2_OVERLAY_REL_PATHS:
            src_ov = (overlay_root / rel).resolve()
            dst_ov = (output_dir / rel).resolve()
            if not dst_ov.is_relative_to(out_res):
                raise ValueError(f"Refusing write outside output root: {rel}")
            dst_ov.parent.mkdir(parents=True, exist_ok=True)
            if src_ov != dst_ov:
                shutil.copy2(src_ov, dst_ov)
        _load_g2_patcher(overlay_root)(out_res)

    sha_map: dict[str, str] = {}
    for rel in ALLOWLIST_REL_PATHS:
        probe = (output_dir / rel) if not dry_run or studio_root is None else (
            (overlay_root / rel) if (overlay_root / rel).is_file() else (studio_root / rel)
        )
        sha_map[rel] = hashlib.sha256(probe.read_bytes()).hexdigest()

    manifest = {
        "schema_version": "1.1",
        "unit_id": "UI-V2-G2",
        "commit": pin.get("commit"),
        "sidecar_asgi_entry": pin.get("sidecar_asgi_entry"),
        "hardware_authorized": False,
        "file_count": len(sha_map),
        "sha256": sha_map,
    }
    if not dry_run:
        output_dir.mkdir(parents=True, exist_ok=True)
        (output_dir / "sync_manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    return manifest


def main() -> int:
    parser = argparse.ArgumentParser(description="Sync Pressbrake-only 3D sidecar engine.")
    parser.add_argument("--check", action="store_true", help="Validate pin, allowlist, G2 overlay, and service")
    parser.add_argument("--dry-run", action="store_true", help="Verify sync plan without writing")
    parser.add_argument("--overlay-only", action="store_true", help="Sync git-tracked G2 overlay onto --output")
    parser.add_argument("--source", type=pathlib.Path, help="Path to pinned grinding_system clone")
    parser.add_argument("--output", type=pathlib.Path, help="Destination pressbrake-sim-engine dir")
    args = parser.parse_args()

    root = pathlib.Path(__file__).resolve().parent.parent
    overlay_root = root / "sidecar-g2-overlay"
    pin, errors = validate_pin(root)

    studio_root: pathlib.Path | None = None
    if args.source is not None:
        studio_root, src_errs = validate_source_tree(args.source, overlay_root, pin)
        errors.extend(src_errs)

    if errors:
        for err in errors:
            print(f"FAIL: {err}", file=sys.stderr)
        return 1

    if args.check or args.output is None:
        mode = "DRY-RUN" if args.dry_run else "CHECK"
        print(
            f"Pressbrake Sim Engine Sync ({mode}): PASS "
            f"(pin={pin['commit'][:12]}, files={len(ALLOWLIST_REL_PATHS)}, g2_overlay={len(G2_OVERLAY_REL_PATHS)}, 0 forbidden)"
        )
        return 0

    if studio_root is None and not args.overlay_only:
        print("FAIL: --source or --overlay-only is required when --output is specified", file=sys.stderr)
        return 1

    manifest = sync_engine(studio_root, overlay_root, args.output, pin, dry_run=args.dry_run)
    action = "DRY-RUN" if args.dry_run else "SYNCED"
    print(f"Pressbrake Sim Engine {action}: PASS (files={manifest['file_count']}, commit={pin['commit'][:12]})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
