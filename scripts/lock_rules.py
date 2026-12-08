#!/usr/bin/env python3
"""Seal or verify protected V4 governance files for pressbrake."""
import hashlib
import pathlib
import re
import sys

PROTECTED = (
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
)
HEX64_RE = re.compile(r"^[0-9a-f]{64}$")


def sha256_file(path: pathlib.Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def safe_manifest_path(root: pathlib.Path, create_dir: bool = False) -> pathlib.Path:
    root_res = root.resolve()
    audit_dir = root / ".audit"
    if create_dir:
        audit_dir.mkdir(exist_ok=True)
    if audit_dir.exists() and not audit_dir.resolve().is_relative_to(root_res):
        raise ValueError(".audit escapes workspace root")
    manifest = audit_dir / "protected_checksums.sha256"
    if manifest.exists() and not manifest.resolve().is_relative_to(root_res):
        raise ValueError("manifest escapes workspace root")
    return manifest


def verify(root: pathlib.Path) -> int:
    try:
        manifest = safe_manifest_path(root, create_dir=False)
        if not manifest.is_file():
            print("FAIL: missing .audit/protected_checksums.sha256", file=sys.stderr)
            return 2
        entries: dict[str, str] = {}
        for line in manifest.read_text(encoding="utf-8").splitlines():
            parts = line.split("  ", 1)
            if len(parts) != 2 or not HEX64_RE.fullmatch(parts[0]) or parts[1] in entries:
                print(f"FAIL: malformed or duplicate manifest line: {line}", file=sys.stderr)
                return 2
            entries[parts[1]] = parts[0]
        if set(entries) != set(PROTECTED):
            missing = sorted(set(PROTECTED) - set(entries))
            extra = sorted(set(entries) - set(PROTECTED))
            print(f"FAIL: protected set mismatch missing={missing} extra={extra}", file=sys.stderr)
            return 2
        root_res = root.resolve()
        for rel, expected in entries.items():
            p = (root / rel).resolve()
            if not p.is_file() or not p.is_relative_to(root_res):
                print(f"FAIL: missing or outside root: {rel}", file=sys.stderr)
                return 2
            if sha256_file(p) != expected:
                print(f"FAIL: checksum mismatch for {rel}", file=sys.stderr)
                return 2
        print(f"Protected governance checksums: {len(PROTECTED)}/{len(PROTECTED)} PASS")
        return 0
    except (OSError, UnicodeDecodeError, ValueError) as exc:
        print(f"FAIL: {exc}", file=sys.stderr)
        return 2


def seal(root: pathlib.Path) -> int:
    try:
        manifest = safe_manifest_path(root, create_dir=True)
        root_res = root.resolve()
        lines = []
        for rel in PROTECTED:
            p = (root / rel).resolve()
            if not p.is_file() or not p.is_relative_to(root_res):
                print(f"FAIL: missing or outside root: {rel}", file=sys.stderr)
                return 2
            lines.append(f"{sha256_file(p)}  {rel}\n")
        with manifest.open("x", encoding="utf-8", newline="\n") as fh:
            fh.writelines(lines)
        print(f"SEALED: {manifest} ({len(PROTECTED)} protected files)")
        return 0
    except FileExistsError:
        print("FAIL: .audit/protected_checksums.sha256 already exists; archive under a unique name before resealing", file=sys.stderr)
        return 2
    except (OSError, ValueError) as exc:
        print(f"FAIL: {exc}", file=sys.stderr)
        return 2


def main() -> int:
    if len(sys.argv) > 2:
        print("Usage: lock_rules.py [--verify|--seal]", file=sys.stderr)
        return 2
    root = pathlib.Path(__file__).resolve().parent.parent
    mode = sys.argv[1] if len(sys.argv) == 2 else "--verify"
    if mode == "--verify":
        return verify(root)
    if mode == "--seal":
        return seal(root)
    print("Usage: lock_rules.py [--verify|--seal]", file=sys.stderr)
    return 2


if __name__ == "__main__":
    sys.exit(main())
