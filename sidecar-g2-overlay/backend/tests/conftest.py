"""Ensure pytest always resolves local `sidecar-g2-overlay` and synced `artifacts/sim-engine` sources."""

from __future__ import annotations

import sys
from pathlib import Path

_TESTS_DIR = Path(__file__).resolve().parent
_OVERLAY_SRC = _TESTS_DIR.parent / "src"
_REPO_ROOT = _TESTS_DIR.parents[2]
_SYNCED_SRC = _REPO_ROOT / "artifacts" / "sim-engine" / "backend" / "src"

for _src in (_SYNCED_SRC, _OVERLAY_SRC):
    _s = str(_src)
    if _src.is_dir() and _s not in sys.path:
        sys.path.insert(0, _s)

# Evict any pre-imported machine_sim loaded from an external editable venv path
_loaded = sys.modules.get("machine_sim")
if _loaded is not None:
    _loaded_file = str(getattr(_loaded, "__file__", "") or "")
    if str(_REPO_ROOT).lower() not in _loaded_file.lower():
        for _name in [k for k in sys.modules if k == "machine_sim" or k.startswith("machine_sim.")]:
            del sys.modules[_name]
