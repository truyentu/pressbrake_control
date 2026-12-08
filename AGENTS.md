# Press brake project entry point

Read `docs/APPROVALS.md` first to resolve which UI/spec/function baseline is active; then read `docs/PROJECT_STATUS.md` for current work.

- Use only the active approved package selected by that registry as the implementation reference. Do not select the newest draft by filename or date.
- Run `python docs/tools/verify_approvals.py` before relying on an approved package; it is read-only. Do not repair drift by silently regenerating approved files or hashes.
- An approved mainpage entry point does not approve the destination page's layout or every popup/component. Respect the per-screen/per-action scope and explicit open items.
- Keep approved baseline packages unchanged. Work in the current draft. After a user-approved change, create the next baseline and update the active registry entry/history; keep previous baselines.
- User approvals already recorded remain authorization for their stated scope. Do not repeatedly ask for the same approval. Follow later explicit user steering and record the resulting decision.
- Approval of a design is separate from implementation, test results, calculation validation and hardware authorization. Read current project constraints before working on those parts.
- The controller reference directory `E:/DEV_CONTEXT_PROJECTs/dmc_motion/606bas/docs` is excluded from this project; do not read/use it.

## Canonical project location

- Work directly in `E:/DEV_CONTEXT_PROJECTs/pressbrake`; project documents belong in its `docs/`. C: session outputs are retained copies/history and must not overwrite newer E: work.
- Read `docs/PROJECT_LOCATION.md` for location verification. Open review HTML files from the project, not old C: browser tabs.
- `archives/` is historical only: old scripts are not path-migrated, and synthetic approval fixtures inside archives are not product approvals. Do not replay historical scripts.

## Review entry and delivery location

- Open and maintain review entries at the project root: OPEN-REVIEW.html, OPEN-PREFERENCES.html and OPEN-PB11-P2.html.
- Canonical review HTML, PNGs, manuals, specs and approval packages are under this project's docs/. Do not publish session Documents/Codex files as the primary project entry or maintain a second active project mirror there.
- Keep runtime project references relative to pressbrake. A file under an app session is only a retained historical copy/alias; never reverse-sync it over newer project documents.
- Session authoring history through Preferences C19 is preserved in archives/session-preferences-work-2026-11-08.zip; scripts inside are historical, not active publishing tools.

## Draft review workflow - current location
- All working UI drafts and review source files live in docs/drafts/v0.1. The single user-facing pending list is docs/drafts/INDEX.html, generated from docs/APPROVALS.md.
- Use docs/drafts for new draft work. docs/ui-spec/v0.1 is only a legacy redirect location plus a preserved historical audit JSON; never use it as a second workspace.
- On user approval, freeze the reviewed scope and native images in a new docs/approved package, update APPROVALS.md, and rebuild the pending list with python docs/tools/build_drafts_index.py.
- The approved page leaves the pending list. Previously reviewed working companions may remain under drafts/v0.1 for reference; only the selected approved package is authoritative.
- Do not change any existing approved package, its hashes or approval scope merely to reorganize draft files.
