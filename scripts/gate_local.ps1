param(
    [switch]$Strict,
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$ExtraArgs
)
$ErrorActionPreference = "Stop"
foreach ($arg in $ExtraArgs) {
    if ($arg -eq "--strict") { $Strict = $true }
    else { throw "Unknown argument: $arg (supported: -Strict / --strict)" }
}
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path

$py = Join-Path $env:USERPROFILE ".gemini\antigravity\plugin_data\brand-dev-kit\inspire-venv\Scripts\python.exe"
if (-not (Test-Path -LiteralPath $py)) {
    $pyCmd = Get-Command python -ErrorAction SilentlyContinue
    if (-not $pyCmd) { throw "Python 3 not found" }
    $py = $pyCmd.Source
}
$dotnet = Join-Path $env:LOCALAPPDATA "Microsoft\dotnet\dotnet.exe"
if (-not (Test-Path -LiteralPath $dotnet)) {
    $dnCmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($dnCmd) { $dotnet = $dnCmd.Source } else { $dotnet = $null }
}

Write-Output "=== [1/5] Verify Immutable Approved Baselines ==="
$appOut = & $py -B (Join-Path $root "docs\tools\verify_approvals.py")
if ($LASTEXITCODE -ne 0) { throw "verify_approvals.py exited with $LASTEXITCODE" }
$appJson = $appOut | ConvertFrom-Json
if ($appJson.status -ne "PASS" -or $appJson.screens -ne 29 -or $null -eq $appJson.errors -or $appJson.errors.Count -ne 0) {
    throw "verify_approvals.py failed: status=$($appJson.status) screens=$($appJson.screens)"
}
Write-Output ("Approvals: PASS (" + $appJson.screens + "/29 active baselines, 0 errors)")

Write-Output "=== [2/5] Verify Sealed Governance Checksums ==="
$prevPref = $ErrorActionPreference
$ErrorActionPreference = "Continue"
& $py -B (Join-Path $root "scripts\lock_rules.py") --verify
$lockExit = $LASTEXITCODE
$ErrorActionPreference = $prevPref
if ($lockExit -ne 0) {
    if ($Strict) { throw "Protected governance checksums verification failed in --strict mode (exit=$lockExit)" }
    Write-Warning "Governance checksums unsealed or failed (non-strict mode, exit=$lockExit)"
}

Write-Output "=== [3/5] Traceability (GAP/Baseline/Module), 5-Repo Boundary & License Scan ==="
$scanScript = @'
import json, pathlib, re, sys

root = pathlib.Path(sys.argv[1]).resolve()
gaps = json.loads((root / "docs/MANUAL_GAP_TASKS.json").read_text(encoding="utf-8"))
ms = json.loads((root / "docs/roadmap/milestones.json").read_text(encoding="utf-8"))
mods = json.loads((root / "docs/structure/modules.json").read_text(encoding="utf-8"))
app_txt = (root / "docs/APPROVALS.md").read_text(encoding="utf-8")
reg_blocks = re.findall(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)\s*```', app_txt, re.S)
if len(reg_blocks) != 1:
    raise SystemExit("FAIL: expected 1 APPROVAL_REGISTRY block in docs/APPROVALS.md")
app_screens = {e["id"] for e in json.loads(reg_blocks[0])["screens"]}

all_gaps = {t["id"] for t in gaps["tasks"]}
ms_gaps = {g for m in ms["milestones"] for g in m.get("gap_ids", [])}
mod_gaps = {g for m in mods["modules"] for g in m.get("gap_ids", [])}
if len(all_gaps) != 42 or all_gaps != ms_gaps or all_gaps != mod_gaps:
    raise SystemExit(f"FAIL: GAP traceability mismatch count={len(all_gaps)} ms={all_gaps^ms_gaps} mod={all_gaps^mod_gaps}")

p0_b = {b for m in ms["milestones"] if m["id"] == "PHASE-0" for b in m.get("baselines", [])}
e_b = {b for m in ms["milestones"] if m["id"] in ("E0", "E1", "E2", "E3") for b in m.get("baselines", [])}
mod_b = {b for m in mods["modules"] for b in m.get("baselines", [])}
if len(app_screens) != 29 or app_screens != p0_b or app_screens != e_b or app_screens != mod_b:
    raise SystemExit(f"FAIL: baseline traceability mismatch app={len(app_screens)} p0={app_screens^p0_b} e03={app_screens^e_b} mod={app_screens^mod_b}")

valid_mods = {m["id"] for m in mods["modules"]}
for m in ms["milestones"]:
    for u in m.get("units", []):
        for mid in u.get("module_ids", []):
            if mid not in valid_mods:
                raise SystemExit(f"FAIL: unknown module {mid} in unit {u['id']}")

CS_TOK = re.compile(r'"""[\s\S]*?"""|@"(?:""|[^"])*"|"(?:\\.|[^"\\])*"|\'(?:\\.|[^\'\\])*\'|//[^\n]*|/\*[\s\S]*?\*/')
def strip_cs_comments(text: str) -> str:
    return CS_TOK.sub(lambda m: " " if m.group(0).startswith(("//", "/*")) else m.group(0), text)

SKIP_DIRS = {"bin", "obj", ".git", "TestResults"}
BAD_PKGS = ("smblibrary", "netdxf", "qtsharp", "qml.net")
violations = []

for rule in mods.get("forbidden_static_rules", []):
    base = root / (rule.get("target_path") or rule.get("target_repo"))
    if not base.exists():
        continue
    for p in base.rglob("*"):
        rel_parts = p.relative_to(root).parts
        if not p.is_file() or any(part in SKIP_DIRS for part in rel_parts):
            continue
        if p.suffix.lower() not in (".cs", ".csproj", ".props", ".targets", ".slnx", ".sln"):
            continue
        raw = p.read_text(encoding="utf-8", errors="replace")
        hay = strip_cs_comments(raw) if p.suffix.lower() == ".cs" else raw
        for pat in rule["forbid_patterns"]:
            if pat in hay:
                violations.append(f"{rule['id']}: '{pat}' in {p.relative_to(root)}")

for rname in ("repo-contracts", "repo-core", "repo-hmi", "repo-hardware"):
    rdir = (root / rname).resolve()
    if not rdir.is_dir():
        continue
    for p in rdir.rglob("*"):
        if not p.is_file() or any(part in SKIP_DIRS for part in p.relative_to(rdir).parts):
            continue
        low_name = p.name.lower()
        if p.suffix.lower() in (".csproj", ".props", ".targets"):
            txt = p.read_text(encoding="utf-8", errors="replace")
            for m in re.finditer(r'<(?:ProjectReference|Reference)[^>]+Include="([^"]+)"|<HintPath>([^<]+)</HintPath>', txt, re.I):
                ref = (m.group(1) or m.group(2) or "").strip()
                if not ref or "$(" in ref:
                    continue
                if re.search(r'[\\/]|\.(csproj|dll)$', ref, re.I):
                    resolved = (p.parent / ref.replace("\\", "/")).resolve()
                    if not resolved.is_relative_to(rdir):
                        violations.append(f"CROSS_REPO_REF '{ref}' in {p.relative_to(root)}")
            for m in re.finditer(r'<PackageReference[^>]+Include="([^"]+)"', txt, re.I):
                pkg = m.group(1).lower()
                if any(b in pkg for b in BAD_PKGS) or "gpl" in pkg:
                    violations.append(f"FORBIDDEN_PACKAGE '{m.group(1)}' in {p.relative_to(root)}")
        elif low_name == "packages.lock.json":
            lock_data = json.loads(p.read_text(encoding="utf-8"))
            for deps in lock_data.get("dependencies", {}).values():
                if not isinstance(deps, dict):
                    continue
                for pkg_name in deps.keys():
                    pl = pkg_name.lower()
                    if any(b in pl for b in BAD_PKGS) or "gpl" in pl:
                        violations.append(f"FORBIDDEN_LOCK_PACKAGE '{pkg_name}' in {p.relative_to(root)}")

if violations:
    for v in violations:
        print("VIOLATION:", v, file=sys.stderr)
    raise SystemExit(1)
print(f"Traceability ({len(all_gaps)} GAPs, {len(app_screens)} baselines, {len(valid_mods)} modules) + Boundary + License: PASS (0 violations)")
'@
$scanScript | & $py -B - $root
if ($LASTEXITCODE -ne 0) { throw "Traceability/boundary/license scan failed" }

Write-Output "=== [4/5] .NET Release Build & Test Across Code Repos ==="
$builtRepos = 0
foreach ($repo in @("repo-contracts", "repo-hardware", "repo-core", "repo-hmi")) {
    $rdir = Join-Path $root $repo
    if (-not (Test-Path -LiteralPath $rdir)) { continue }
    $sols = @(Get-ChildItem -LiteralPath $rdir -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -in @(".slnx", ".sln") } | Sort-Object Name)
    $csprojs = @(Get-ChildItem -LiteralPath $rdir -Recurse -Filter "*.csproj" -File -ErrorAction SilentlyContinue | Where-Object { $_.FullName -notmatch '\\(bin|obj|\.git)\\' })
    if ($sols.Count -eq 0) {
        if ($csprojs.Count -gt 0) { throw "FAIL: $repo has $($csprojs.Count) .csproj file(s) but no .slnx/.sln" }
        Write-Output "SKIP $repo (no .slnx/.sln yet)"
        continue
    }
    if (-not $dotnet) { throw "dotnet SDK required to build $repo" }
    foreach ($sol in $sols) {
        Write-Output ("BUILD+TEST " + $repo + " (" + $sol.Name + ")")
        & $dotnet build $sol.FullName -c Release -p:TreatWarningsAsErrors=true --nologo
        if ($LASTEXITCODE -ne 0) { throw "dotnet build failed in $repo ($($sol.Name))" }
        & $dotnet test $sol.FullName -c Release --no-build --nologo
        if ($LASTEXITCODE -ne 0) { throw "dotnet test failed in $repo ($($sol.Name))" }
    }
    $builtRepos++
}
Write-Output ("Dotnet repos built & tested: " + $builtRepos)

Write-Output "=== [5/5] NuGet & Core Binary Zero-Leak Audit ==="
$strictFlag = if ($Strict) { "1" } else { "0" }
$leakScript = @'
import pathlib, sys, zipfile

root = pathlib.Path(sys.argv[1]).resolve()
strict = sys.argv[2] == "1"
needles = ["C:\\Users\\", "C:/Users/", "/home/", "/Users/", "pressbrake\\repo-core", "pressbrake/repo-core", str(root), root.as_posix()]
home_name = pathlib.Path.home().name
if len(home_name) >= 4:
    needles.append(home_name)
raw_needles = []
for n in dict.fromkeys(needles):
    lo = n.lower()
    raw_needles.append((n, lo.encode("utf-8"), lo.encode("utf-16le")))

def scan_bytes(data: bytes, label: str, out: list[str]) -> None:
    d_utf8 = data.decode("latin-1").lower().encode("latin-1")
    d_u16 = data.decode("utf-16le", errors="ignore").lower().encode("utf-16le")
    for orig, b8, b16 in raw_needles:
        if b8 in d_utf8 or b16 in d_u16:
            out.append(f"PATH_LEAK '{orig}' in {label}")

violations = []
scanned = 0
nuget_dir = root / ".local-nuget"
if nuget_dir.is_dir():
    for snupkg in sorted(nuget_dir.glob("*.snupkg")):
        violations.append(f"FORBIDDEN_SNUPKG: {snupkg.name}")
    for nupkg in sorted(nuget_dir.glob("Pressbrake.*.nupkg")):
        with zipfile.ZipFile(nupkg, "r") as zf:
            for name in zf.namelist():
                if name.lower().endswith(".pdb"):
                    violations.append(f"NUPKG_PDB_LEAK: {name} in {nupkg.name}")
                else:
                    scan_bytes(zf.read(name), f"{nupkg.name}:{name}", violations)
                    scanned += 1

core_proj = root / "repo-core/src/Pressbrake.Core"
pub_dir = root / "repo-core/artifacts/publish"
if core_proj.is_dir():
    if strict and (not pub_dir.is_dir() or not any(p.is_file() for p in pub_dir.rglob("*"))):
        violations.append("CORE_PUBLISH_MISSING: repo-core/src/Pressbrake.Core exists but repo-core/artifacts/publish is empty/missing")
if pub_dir.is_dir():
    for p in sorted(pub_dir.rglob("*")):
        if not p.is_file():
            continue
        if p.suffix.lower() in (".pdb", ".snupkg"):
            violations.append(f"CORE_PUBLISH_PDB_LEAK: {p.relative_to(root)}")
        else:
            scan_bytes(p.read_bytes(), str(p.relative_to(root)), violations)
            scanned += 1

if violations:
    for v in violations:
        print("VIOLATION:", v, file=sys.stderr)
    raise SystemExit(1)
print(f"Zero-Leak Audit: PASS (scanned={scanned} files/entries, 0 leaks)")
'@
$leakScript | & $py -B - $root $strictFlag
if ($LASTEXITCODE -ne 0) { throw "Zero-leak audit failed" }
Write-Output ("GATE_LOCAL_RESULT=PASS (Strict=" + $Strict.IsPresent + ")")
