#!/usr/bin/env python3
"""Phase 2 Governance, Scope-Fence, Anti-God-File & SMC606-IEC ST Safety Linter."""
from __future__ import annotations

import argparse
import fnmatch
import json
import pathlib
import re
import subprocess
import sys

SEALED_PHASE1 = {
    "AGENTS.md",
    "docs/APPROVALS.md",
    "docs/superpowers/specs/2026-11-22-offline-hmi-mvp-design.md",
    "docs/roadmap/milestones.json",
    "docs/structure/modules.json",
    "docs/decisions/ADR-001-five-repo-ip-split.md",
    "docs/decisions/ADR-002-ubuntu-avalonia-two-process.md",
    "docs/decisions/ADR-003-local-ipc-lease-and-versioning.md",
    "docs/decisions/ADR-004-smc606-modbus-basic-boundary.md",
    "docs/decisions/ADR-005-sqlite-cas-and-data-flywheel.md",
    "scripts/lock_rules.py",
    "scripts/gate_local.ps1",
    "scripts/gate_local.sh",
}

SUBREPOS = ("repo-contracts", "repo-hardware", "repo-core", "repo-hmi")
CODE_EXTS = {".cs", ".st", ".py"}
FORBIDDEN_ST_GCODE = (
    "LT_3AxisGCode",
    "LT_4AxisGCode",
    "LT_6AxisGCode",
    "SMC_ReadNCFile",
    "SMC_Interpreter",
)
ST_TYPO_TRAPS = {
    "LimitAxisSpeedJump": "Use Leadshine exact spelling 'LimtAxisSpeedJump'",
    "TrajectoryError": "Use Leadshine exact spelling 'TrojecityError'",
    "LookAhead_Enable": "Use Leadshine exact spelling 'LookAhead_Inable'",
    "CircleRadius": "Use Leadshine exact spelling 'CircleRadiual'",
}
RETAIN_BLOCK_RE = re.compile(
    r"VAR_GLOBAL\s+PERSISTENT\s+RETAIN\b(.*?)END_VAR",
    re.IGNORECASE | re.DOTALL,
)
SMALL_IEC_TYPE_RE = re.compile(
    r":\s*(?:ARRAY\s*\[[^\]]+\]\s*OF\s+)?(BOOL|BYTE|SINT|USINT|INT|UINT|WORD)\b",
    re.IGNORECASE,
)
META_BLOCK_RE = re.compile(
    r"<!--\s*WORK_ORDER_META\s*```json\s*(.*?)\s*```\s*-->",
    re.DOTALL,
)


def load_roadmap(root: pathlib.Path) -> dict:
    p = root / "docs/roadmap/phase2-milestones.json"
    if not p.is_file():
        raise RuntimeError(f"Missing Phase 2 manifest: {p}")
    data = json.loads(p.read_text(encoding="utf-8"))
    if data.get("hardware_authorized") is not False:
        raise RuntimeError("hardware_authorized must remain false until explicit user hardware signoff")
    seen_units: set[str] = set()
    for ms in data.get("milestones", []):
        for u in ms.get("units", []):
            uid = u["id"]
            if uid in seen_units:
                raise RuntimeError(f"Duplicate unit id in phase2-milestones.json: {uid}")
            seen_units.add(uid)
            wo = u.get("work_order")
            if wo and not (root / wo).is_file():
                raise RuntimeError(f"Missing work_order file referenced by {uid}: {wo}")
    return data


def git_changed_files(repo_dir: pathlib.Path, prefix: str) -> list[str]:
    out = subprocess.check_output(
        ["git", "-C", str(repo_dir), "status", "--porcelain", "-uall"],
        text=True,
        encoding="utf-8",
    )
    changed: list[str] = []
    for raw in out.splitlines():
        if len(raw) < 4:
            continue
        rel = raw[3:].strip().strip('"').replace("\\", "/")
        if " -> " in rel:
            rel = rel.split(" -> ", 1)[1].strip()
        full_rel = f"{prefix}/{rel}" if prefix else rel
        changed.append(full_rel)
    return changed


def collect_all_dirty(root: pathlib.Path) -> list[str]:
    dirty = git_changed_files(root, "")
    for sub in SUBREPOS:
        sdir = root / sub
        if (sdir / ".git").exists():
            dirty.extend(git_changed_files(sdir, sub))
    return sorted(set(dirty))


def lint_st_file(rel_path: str, text: str, errors: list[str]) -> None:
    for m in RETAIN_BLOCK_RE.finditer(text):
        body = re.sub(r"//[^\n]*|\(\*[\s\S]*?\*\)", "", m.group(1))
        for bad in SMALL_IEC_TYPE_RE.finditer(body):
            errors.append(
                f"ST_RETAIN_WIDTH_TRAP ({rel_path}): '{bad.group(1)}' forbidden in PERSISTENT RETAIN; use DINT/UDINT/DWORD/REAL/LREAL"
            )
    for gcode_fb in FORBIDDEN_ST_GCODE:
        if gcode_fb in text:
            errors.append(f"ST_FORBIDDEN_GCODE ({rel_path}): '{gcode_fb}' is prohibited on press brake")
    for wrong_name, hint in ST_TYPO_TRAPS.items():
        if re.search(rf"\b{re.escape(wrong_name)}\b", text):
            errors.append(f"ST_LEADSHINE_TYPO_TRAP ({rel_path}): '{wrong_name}' -> {hint}")


def check_code_file(
    root: pathlib.Path,
    rel_path: str,
    max_lines: int,
    max_avg: float,
    max_line: int,
    errors: list[str],
) -> None:
    p = root / rel_path
    if not p.is_file() or p.suffix.lower() not in CODE_EXTS:
        return
    is_generated = p.name.lower().endswith((".g.cs", ".g.st"))
    text = p.read_text(encoding="utf-8", errors="replace")
    lines = text.splitlines()
    if not is_generated:
        if len(lines) > max_lines:
            errors.append(f"GOD_FILE_LIMIT ({rel_path}): {len(lines)} lines > {max_lines}")
        non_empty = [ln for ln in lines if ln.strip()]
        if non_empty:
            avg_len = sum(len(ln) for ln in non_empty) / len(non_empty)
            if avg_len > max_avg:
                errors.append(
                    f"HORIZONTAL_PACKING ({rel_path}): avg_chars_per_line={avg_len:.1f} > {max_avg}"
                )
            longest = max(len(ln) for ln in non_empty)
            if longest > max_line:
                errors.append(f"LINE_TOO_LONG ({rel_path}): max_line_chars={longest} > {max_line}")
    if p.suffix.lower() == ".st":
        lint_st_file(rel_path, text, errors)


def load_work_order_meta(root: pathlib.Path, unit_id: str) -> dict:
    wo_path = root / f"docs/plans/phase2/{unit_id}-work-order.md"
    if not wo_path.is_file():
        raise RuntimeError(f"Work order not found: {wo_path}")
    m = META_BLOCK_RE.search(wo_path.read_text(encoding="utf-8"))
    if not m:
        raise RuntimeError(f"Missing WORK_ORDER_META JSON block in {wo_path}")
    return json.loads(m.group(1))


def matches_allowed(rel_path: str, patterns: list[str]) -> bool:
    return any(fnmatch.fnmatch(rel_path, pat) for pat in patterns)


def main() -> int:
    parser = argparse.ArgumentParser(description="Phase 2 governance & modularity gate.")
    parser.add_argument("--unit", help="Validate dirty files & modularity against <UNIT>-work-order.md")
    parser.add_argument("--check-files", nargs="*", default=[], help="Explicit relative paths to check")
    args = parser.parse_args()

    root = pathlib.Path(__file__).resolve().parent.parent
    roadmap = load_roadmap(root)
    limits = roadmap["modularity_limits"]
    max_lines = int(limits["max_lines_per_new_code_file"])
    max_avg = float(limits["max_avg_chars_per_line"])
    max_line = int(limits["max_single_line_chars"])

    errors: list[str] = []
    dirty = collect_all_dirty(root)
    for d in dirty:
        if d in SEALED_PHASE1:
            errors.append(f"SEALED_PHASE1_MODIFIED: {d}")

    targets = list(args.check_files)
    if args.unit:
        meta = load_work_order_meta(root, args.unit)
        if meta.get("unit_id") != args.unit:
            errors.append(f"WORK_ORDER_ID_MISMATCH: expected {args.unit}, got {meta.get('unit_id')}")
        max_lines = int(meta.get("max_lines_per_file", max_lines))
        allowed = meta.get("files_allowed", [])
        for d in dirty:
            if not matches_allowed(d, allowed):
                errors.append(f"SCOPE_VIOLATION ({args.unit}): '{d}' not in files_allowed")
        targets.extend(dirty)

    for rel in sorted(set(targets)):
        check_code_file(root, rel.replace("\\", "/"), max_lines, max_avg, max_line, errors)

    plc_dir = root / "repo-hardware/plc-smc606-iec"
    if plc_dir.is_dir():
        for st_file in sorted(plc_dir.rglob("*.st")):
            rel_st = st_file.relative_to(root).as_posix()
            check_code_file(root, rel_st, max_lines, max_avg, max_line, errors)

    if errors:
        for e in errors:
            print(f"FAIL: {e}", file=sys.stderr)
        return 1

    unit_tag = f" unit={args.unit}" if args.unit else ""
    print(f"Phase 2 Gate: PASS ({len(roadmap['milestones'])} milestones verified,{unit_tag} 0 violations)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
