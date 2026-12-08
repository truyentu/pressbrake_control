#!/usr/bin/env python3
"""
Independent Knowledge Base Verification Script (verify_kb.py)
Checks:
  1. 38/38 valid PDFs on disk inside 01..07 topic folders (0 at root, 0 duplicates, PyMuPDF + %PDF + SHA-256)
  2. Strict 1-to-1 parity across disk, MIGRATION_MAP.json, and INDEX.json
  3. Zero broken local Markdown links across ALL .md files under docs/step-sheet-metal-papers/
  4. All 6 mandatory sections & LGPL-2.1 vs .NET 10 boundary in kb/01..07-*.md
  5. Complete 38/38 paper_id coverage in MASTER_INDEX.md, kb/00-notation-and-frames.md, and primary kb/0X-*.md
  6. Task routing coverage for STEP-3D-U1..U4, CAM-U5, CNC-U6 (1-2 kb files per task)
"""

from __future__ import annotations

import hashlib
import json
import re
import sys
from pathlib import Path
from urllib.parse import unquote, urlparse

import pymupdf  # PyMuPDF


EXPECTED_TOPICS = {
    "01_step_brep_aag": "kb/01-step-brep-aag.md",
    "02_unfolding_flat_pattern": "kb/02-unfolding-flat-pattern.md",
    "03_foil_kinematics_collision": "kb/03-foil-kinematics-collision.md",
    "04_bend_sequence_backgauge": "kb/04-bend-sequence-backgauge.md",
    "05_tooling_segmentation_stations": "kb/05-tooling-segmentation-stations.md",
    "06_air_bending_mechanics_crowning": "kb/06-air-bending-mechanics-crowning.md",
    "07_bump_hemming_ml_dfm": "kb/07-bump-hemming-ml-dfm.md",
}

EXPECTED_TASKS = [
    "STEP-3D-U1",
    "STEP-3D-U2",
    "STEP-3D-U3",
    "STEP-3D-U4",
    "CAM-U5",
    "CNC-U6",
]


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def strip_fenced_code_blocks(text: str) -> str:
    lines = text.splitlines()
    out = []
    in_fence = False
    for line in lines:
        if re.match(r"^\s*```", line):
            in_fence = not in_fence
            continue
        if not in_fence:
            out.append(line)
    return "\n".join(out)


def extract_markdown_links(text: str) -> list[tuple[str, str]]:
    """Extract (label, target) for Markdown links [label](target), skipping fenced code blocks."""
    clean = strip_fenced_code_blocks(text)
    links: list[tuple[str, str]] = []
    i = 0
    n = len(clean)
    while i < n:
        if clean[i] == "[" and (i == 0 or clean[i - 1] != "\\"):
            # Skip image prefix check (still check image targets if any)
            j = i + 1
            depth = 1
            while j < n and depth > 0:
                if clean[j] == "\\" and j + 1 < n:
                    j += 2
                    continue
                if clean[j] == "[":
                    depth += 1
                elif clean[j] == "]":
                    depth -= 1
                j += 1
            if depth == 0 and j < n and clean[j] == "(":
                label = clean[i + 1 : j - 1]
                k = j + 1
                pdepth = 1
                while k < n and pdepth > 0:
                    if clean[k] == "\\" and k + 1 < n:
                        k += 2
                        continue
                    if clean[k] == "(":
                        pdepth += 1
                    elif clean[k] == ")":
                        pdepth -= 1
                    elif clean[k] == "\n":
                        break
                    k += 1
                if pdepth == 0:
                    raw_target = clean[j + 1 : k - 1].strip()
                    # Strip optional title part: url "title"
                    if raw_target.startswith("<") and ">" in raw_target:
                        target = raw_target[1 : raw_target.index(">")]
                    else:
                        target = re.split(r'\s+(?=["\'])', raw_target, maxsplit=1)[0].strip()
                    if target:
                        links.append((label, target))
                    i = k
                    continue
        i += 1
    return links


def resolve_local_link(md_file: Path, target: str) -> tuple[bool, str]:
    """Return (is_local, resolved_path_or_error_msg). Checks existence on disk."""
    lower = target.lower()
    if lower.startswith(("http://", "https://", "mailto:")) or target.startswith("#"):
        return (False, "")

    if lower.startswith("file:///"):
        parsed = urlparse(target)
        path_str = unquote(parsed.path)
        if re.match(r"^/[A-Za-z]:", path_str):
            path_str = path_str[1:]
        resolved = Path(path_str)
    else:
        path_part = target.split("#", 1)[0]
        if not path_part:
            return (False, "")
        decoded = unquote(path_part)
        resolved = (md_file.parent / decoded).resolve()

    if not resolved.exists():
        return (True, f"MISSING target -> {resolved}")
    return (True, "OK")


def main() -> int:
    base_dir = Path(__file__).resolve().parent.parent
    errors: list[str] = []
    warnings: list[str] = []

    print(f"=== Pressbrake Knowledge Base Independent Audit ===")
    print(f"Base dir: {base_dir}")

    # ------------------------------------------------------------------
    # 1. Disk PDF scan & PyMuPDF + SHA-256 verification
    # ------------------------------------------------------------------
    root_pdfs = sorted(base_dir.glob("*.pdf"))
    if root_pdfs:
        errors.append(f"Found {len(root_pdfs)} PDF(s) left at root: {[p.name for p in root_pdfs]}")

    all_pdfs = sorted(base_dir.rglob("*.pdf"))
    if len(all_pdfs) != 38:
        errors.append(f"Expected exactly 38 PDFs recursively, found {len(all_pdfs)}")

    disk_by_rel: dict[str, dict] = {}
    sha_to_paths: dict[str, list[str]] = {}
    topic_counts: dict[str, int] = {t: 0 for t in EXPECTED_TOPICS}

    for pdf in all_pdfs:
        rel = pdf.relative_to(base_dir).as_posix()
        parts = rel.split("/")
        if len(parts) != 2 or parts[0] not in EXPECTED_TOPICS:
            errors.append(f"PDF outside expected 01..07 topic folders: {rel}")
        else:
            topic_counts[parts[0]] += 1

        with pdf.open("rb") as f:
            header = f.read(5)
        if not header.startswith(b"%PDF"):
            errors.append(f"Invalid %PDF header: {rel} (got {header!r})")

        digest = sha256_file(pdf)
        sha_to_paths.setdefault(digest, []).append(rel)

        try:
            with pymupdf.open(pdf) as doc:
                pc = len(doc)
                if pc <= 0:
                    errors.append(f"Zero pages in PDF: {rel}")
        except Exception as exc:
            errors.append(f"PyMuPDF failed to open {rel}: {exc}")
            pc = -1

        disk_by_rel[rel] = {
            "filename": pdf.name,
            "primary_topic": parts[0] if len(parts) == 2 else "",
            "page_count": pc,
            "size_bytes": pdf.stat().st_size,
            "sha256": digest,
        }

    for digest, paths in sha_to_paths.items():
        if len(paths) > 1:
            errors.append(f"Duplicate PDF SHA-256 {digest[:12]}: {paths}")

    print(f"[1/6] Disk PDFs: {len(all_pdfs)}/38 valid, {len(root_pdfs)} at root, "
          f"{sum(1 for v in sha_to_paths.values() if len(v) > 1)} duplicates")
    print("      Topic distribution:", topic_counts)

    # ------------------------------------------------------------------
    # 2. MIGRATION_MAP.json & INDEX.json strict 1-to-1 parity
    # ------------------------------------------------------------------
    mig_path = base_dir / "MIGRATION_MAP.json"
    idx_path = base_dir / "INDEX.json"

    if not mig_path.is_file():
        errors.append("Missing MIGRATION_MAP.json")
        mig_entries = []
    else:
        mig_data = json.loads(mig_path.read_text(encoding="utf-8"))
        mig_entries = mig_data if isinstance(mig_data, list) else mig_data.get("migrations", [])
        if len(mig_entries) != 38:
            errors.append(f"MIGRATION_MAP.json has {len(mig_entries)} entries, expected 38")
        if isinstance(mig_data, dict):
            if mig_data.get("total_pdfs") != 38:
                errors.append(f"MIGRATION_MAP.json total_pdfs={mig_data.get('total_pdfs')}, expected 38")
            if mig_data.get("topic_counts") != topic_counts:
                errors.append(f"MIGRATION_MAP.json topic_counts mismatch: {mig_data.get('topic_counts')} vs {topic_counts}")

    if not idx_path.is_file():
        errors.append("Missing INDEX.json")
        idx_data = {}
    else:
        idx_data = json.loads(idx_path.read_text(encoding="utf-8"))

    idx_papers = idx_data.get("papers", [])
    if len(idx_papers) != 38:
        errors.append(f"INDEX.json has {len(idx_papers)} papers, expected 38")
    if idx_data.get("total_pdfs") != 38:
        errors.append(f"INDEX.json total_pdfs={idx_data.get('total_pdfs')}, expected 38")

    mig_by_rel: dict[str, dict] = {}
    for entry in mig_entries:
        rel = entry.get("new_path", "").replace("\\", "/")
        mig_by_rel[rel] = entry
        if rel not in disk_by_rel:
            errors.append(f"MIGRATION_MAP.json points to missing PDF: {rel}")
        else:
            d = disk_by_rel[rel]
            for k in ("filename", "primary_topic", "page_count", "size_bytes", "sha256"):
                if entry.get(k) != d[k]:
                    errors.append(f"MIGRATION_MAP mismatch on {rel} field {k}: map={entry.get(k)} vs disk={d[k]}")

    for rel in disk_by_rel:
        if rel not in mig_by_rel:
            errors.append(f"Disk PDF missing from MIGRATION_MAP.json: {rel}")

    idx_by_rel: dict[str, dict] = {}
    all_paper_ids: list[str] = []
    paper_primary_kb: dict[str, str] = {}
    for p in idx_papers:
        pid = p.get("paper_id", "")
        all_paper_ids.append(pid)
        rel = p.get("path", "").replace("\\", "/")
        idx_by_rel[rel] = p
        if rel not in disk_by_rel:
            errors.append(f"INDEX.json points to missing PDF: {rel}")
        else:
            d = disk_by_rel[rel]
            for k in ("filename", "primary_topic", "page_count", "size_bytes", "sha256"):
                if p.get(k) != d[k]:
                    errors.append(f"INDEX.json mismatch on {rel} field {k}: idx={p.get(k)} vs disk={d[k]}")
        pt = p.get("primary_topic", "")
        if pt in EXPECTED_TOPICS:
            paper_primary_kb[pid] = EXPECTED_TOPICS[pt]
        for kbf in p.get("kb_files", []):
            if not (base_dir / kbf).is_file():
                errors.append(f"INDEX.json paper {pid} references missing kb_file: {kbf}")

    for rel in disk_by_rel:
        if rel not in idx_by_rel:
            errors.append(f"Disk PDF missing from INDEX.json: {rel}")
        elif rel in mig_by_rel:
            # Strict cross-JSON parity on paper_id and secondary_topics
            if mig_by_rel[rel].get("paper_id") != idx_by_rel[rel].get("paper_id"):
                errors.append(f"paper_id mismatch between MIGRATION_MAP and INDEX for {rel}")
            if mig_by_rel[rel].get("secondary_topics") != idx_by_rel[rel].get("secondary_topics"):
                errors.append(f"secondary_topics mismatch between MIGRATION_MAP and INDEX for {rel}")

    if len(set(all_paper_ids)) != 38:
        errors.append(f"Duplicate or missing paper_ids in INDEX.json: {len(set(all_paper_ids))} unique")

    # Verify top-level kb_files and task_routing in INDEX.json
    for kbf in idx_data.get("kb_files", []):
        if not (base_dir / kbf).is_file():
            errors.append(f"INDEX.json top-level kb_file missing: {kbf}")

    routing = idx_data.get("task_routing", {})
    for tc in EXPECTED_TASKS:
        if tc not in routing:
            errors.append(f"INDEX.json task_routing missing {tc}")
        else:
            rfiles = routing[tc].get("read_kb_files", [])
            if not (1 <= len(rfiles) <= 2):
                errors.append(f"INDEX.json task_routing[{tc}] has {len(rfiles)} kb files (expected 1-2)")
            for rf in rfiles:
                if not (base_dir / rf).is_file():
                    errors.append(f"INDEX.json task_routing[{tc}] references missing file: {rf}")

    print(f"[2/6] JSON Parity: MIGRATION_MAP ({len(mig_entries)}), INDEX ({len(idx_papers)}), "
          f"task_routing ({len(routing)} tasks)")

    # ------------------------------------------------------------------
    # 3. Check ALL Markdown links across every .md file under base_dir
    # ------------------------------------------------------------------
    md_files = sorted(base_dir.rglob("*.md"))
    total_local_links = 0
    broken_links = 0

    for mdf in md_files:
        text = mdf.read_text(encoding="utf-8")
        rel_md = mdf.relative_to(base_dir).as_posix()

        # Check for known stale path prefix
        if "references/step-sheet-metal-papers/" in text:
            errors.append(f"Stale path 'references/step-sheet-metal-papers/' found in {rel_md}")

        for label, target in extract_markdown_links(text):
            is_local, status = resolve_local_link(mdf, target)
            if is_local:
                total_local_links += 1
                if status != "OK":
                    broken_links += 1
                    errors.append(f"Broken link in {rel_md}: [{label}]({target}) -> {status}")
                elif " " in target:
                    warnings.append(f"Unencoded space in link target in {rel_md}: ({target})")

    print(f"[3/6] Markdown Links: checked {total_local_links} local links across {len(md_files)} .md files, "
          f"{broken_links} broken")

    # ------------------------------------------------------------------
    # 4. Mandatory 6-section structure & license boundary in kb/01..07
    # ------------------------------------------------------------------
    kb_00 = base_dir / "kb" / "00-notation-and-frames.md"
    if not kb_00.is_file():
        errors.append("Missing kb/00-notation-and-frames.md")
        kb_00_text = ""
    else:
        kb_00_text = kb_00.read_text(encoding="utf-8")

    kb_texts: dict[str, str] = {}
    for topic, kb_rel in EXPECTED_TOPICS.items():
        kbf = base_dir / kb_rel
        if not kbf.is_file():
            errors.append(f"Missing {kb_rel}")
            continue
        txt = kbf.read_text(encoding="utf-8")
        kb_texts[kb_rel] = txt
        for sec_num in range(1, 7):
            if not re.search(rf"^##\s+{sec_num}\.", txt, flags=re.MULTILINE):
                errors.append(f"{kb_rel} missing mandatory section '## {sec_num}.'")
        if "LGPL-2.1" not in txt:
            errors.append(f"{kb_rel} missing explicit 'LGPL-2.1' license boundary")
        if ".NET 10" not in txt:
            errors.append(f"{kb_rel} missing explicit '.NET 10' architecture boundary")
        if not re.search(r"P\d{2}_[A-Za-z0-9]+", txt):
            errors.append(f"{kb_rel} has no [Paper_ID] citations")

    print(f"[4/6] KB Specs Structure: verified kb/00 + {len(kb_texts)}/7 domain specs (6 sections + LGPL-2.1/.NET 10)")

    # ------------------------------------------------------------------
    # 5. Complete 38/38 paper_id coverage across MASTER_INDEX, kb/00, primary kb/0X
    # ------------------------------------------------------------------
    master_path = base_dir / "MASTER_INDEX.md"
    if not master_path.is_file():
        errors.append("Missing MASTER_INDEX.md")
        master_text = ""
    else:
        master_text = master_path.read_text(encoding="utf-8")

    for tc in EXPECTED_TASKS:
        if tc not in master_text:
            errors.append(f"MASTER_INDEX.md missing task code {tc}")

    missing_in_master = []
    missing_in_kb00 = []
    missing_in_primary = []

    for pid in sorted(all_paper_ids):
        if pid not in master_text:
            missing_in_master.append(pid)
        if pid not in kb_00_text:
            missing_in_kb00.append(pid)
        pkb = paper_primary_kb.get(pid, "")
        if pkb and pid not in kb_texts.get(pkb, ""):
            missing_in_primary.append(f"{pid} (expected in {pkb})")

    if missing_in_master:
        errors.append(f"paper_ids missing from MASTER_INDEX.md: {missing_in_master}")
    if missing_in_kb00:
        errors.append(f"paper_ids missing from kb/00-notation-and-frames.md: {missing_in_kb00}")
    if missing_in_primary:
        errors.append(f"paper_ids missing from primary kb/0X spec: {missing_in_primary}")

    print(f"[5/6] 38/38 Paper Coverage: MASTER_INDEX={38 - len(missing_in_master)}/38, "
          f"kb/00={38 - len(missing_in_kb00)}/38, primary_kb={38 - len(missing_in_primary)}/38")

    # ------------------------------------------------------------------
    # 5b. Citation Page-Bounds Check across kb/*.md & MASTER_INDEX.md
    # ------------------------------------------------------------------
    pid_to_pages = {p["paper_id"]: p["page_count"] for p in idx_papers}
    short_to_pid = {pid.split("_")[0]: pid for pid in pid_to_pages}
    br_rx = re.compile(r"\[([^\]]*P\d{2}[^\]]*)\]")
    checked_page_cits = 0
    for cfile in sorted((base_dir / "kb").glob("*.md")) + [base_dir / "MASTER_INDEX.md"]:
        if not cfile.is_file():
            continue
        for lineno, line in enumerate(cfile.read_text(encoding="utf-8").splitlines(), 1):
            for m in br_rx.finditer(line):
                for part in re.split(r"(?=\bP\d{2}\b|\bP\d{2}_)", m.group(1)):
                    pm = re.search(r"\b(P\d{2}(?:_[A-Za-z0-9]+)?)\b", part)
                    if not pm:
                        continue
                    raw = pm.group(1)
                    pid = raw if raw in pid_to_pages else short_to_pid.get(raw)
                    if not pid:
                        errors.append(f"Unknown paper citation {raw} in {cfile.name}:{lineno}")
                        continue
                    max_p = pid_to_pages[pid]
                    for p1, p2 in re.findall(r"\bp\.?\s*(\d+)(?:\s*[-–]\s*(\d+))?", part):
                        checked_page_cits += 1
                        a, b = int(p1), int(p2) if p2 else int(p1)
                        if a < 1 or b > max_p or b < a:
                            errors.append(f"Out-of-bounds citation in {cfile.name}:{lineno}: {pid} p.{a}-{b} (max={max_p})")
    print(f"[5b/6] Citation Page Bounds: checked {checked_page_cits} page refs across kb/*.md + MASTER_INDEX.md")

    # ------------------------------------------------------------------
    # 6. Summary
    # ------------------------------------------------------------------
    if warnings:
        print(f"\nWARNINGS ({len(warnings)}):")
        for w in warnings:
            print(f"  [WARN] {w}")

    if errors:
        print(f"\nFAILURES ({len(errors)}):")
        for e in errors:
            print(f"  [FAIL] {e}")
        return 1

    print("\n[6/6] ALL KNOWLEDGE BASE INTEGRITY CHECKS PASSED (0 errors, 0 broken links, 38/38 PDFs verified).")
    return 0


if __name__ == "__main__":
    sys.exit(main())
