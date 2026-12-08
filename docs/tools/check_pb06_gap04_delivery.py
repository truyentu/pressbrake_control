"""Verify PB-GAP-04 delivery without modifying approvals or approved artifacts."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import hashlib,json,re
from verify_approvals import verify
R=Path(__file__).resolve().parents[2];D=R/"docs";W=D/"drafts/v0.1";A=W/"assets/pb06-gap04"
read=lambda p:json.loads(p.read_text(encoding="utf-8"));sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
before=read(A/"BEFORE.json")
actual={p.relative_to(D/"approved").as_posix():sha(p) for p in (D/"approved").rglob("*") if p.is_file()}
assert actual==before["approved_files"] and len(actual)==1348,"Approved packages changed"
text=(D/"APPROVALS.md").read_text(encoding="utf-8")
reg=json.loads(re.search(r"<!-- APPROVAL_REGISTRY -->\s*\x60{3}json\s*(.*?)\x60{3}",text,re.S)[1])
assert {k:v for k,v in reg.items() if k!="draft_reviews"}=={k:v for k,v in before["registry"].items() if k!="draft_reviews"}
assert len(reg["draft_reviews"])==1 and reg["draft_reviews"][0]["id"]=="PB06-GAP04"
d=read(W/"PB06_DIES_REVIEW.json");assert d["review_status"]=="NOT_REVIEWED" and d["readiness"]=="REVIEW_READY" and d["based_on"]=="PB06-B01"
assert tuple(len(d[k]) for k in ["functions","data","manual_audit","scenarios","native_images"])==(51,20,24,36,74)
assert len(set(f["id"] for f in d["functions"]))==51
assert (len(d["inherited_function_ids"]),len(d["changed_existing_ids"]),len(d["new_function_ids"]))==(34,7,10)
old={f["id"]:f for f in read(D/"approved/PB06/B01/FUNCTIONS.json")["functions"]}
assert all(next(f for f in d["functions"] if f["id"]==i)["target_rule"]==old[i]["target_rule"] for i in d["inherited_function_ids"])
for s in d["sources"]:assert sha(D/s["path"])==s["sha256"],s["path"]
for im in d["native_images"]:assert sha(W/im["path"])==im["sha256"],im["path"]
assert sha(D/"references/manuals/cybtouch-v16.pdf")==before["manual_sha256"]
model=read(A/"MODEL_VALIDATION.json");browser=read(A/"BROWSER_VALIDATION.json")
assert model["status"]=="PASS" and model["tests"]==model["pass"]==26 and model["fail"]==0
assert model["model_sha256"]==sha(A/"model.js")
assert browser["status"]=="PASS" and browser["review_checked"] and len(browser["checks"])==15 and browser["native_images"]==74 and not browser["errors"]
for rel,n in [("pb05-gap03/C31_PACKAGE_BROWSER.json",66),("pb07-custom/C30_PACKAGE_BROWSER.json",50)]:
 v=read(W/"assets"/rel);assert v["status"]=="PASS" and v["native_images"]==n
plan=read(D/"MANUAL_GAP_TASKS.json");assert len(plan["tasks"])==42 and all(t["status"]=="DONE" for t in plan["tasks"][:3])
assert plan["tasks"][3]["status"]=="REVIEW_READY" and plan["tasks"][4]["status"]=="PLANNED" and plan["next_task"]=="PB-GAP-04"
verified=verify(D);assert verified["status"]=="PASS",verified["errors"]
assert sum(x["functions"] for x in verified["checked"])==503
class Page(HTMLParser):
 def __init__(self):super().__init__();self.refs=[];self.ids=set()
 def handle_starttag(self,tag,attrs):
  a=dict(attrs)
  for k in ["id","name"]:
   if k in a:self.ids.add(a[k])
  for k in ["href","src"]:
   if tag in ["a","img","link","script"] and a.get(k):self.refs.append(a[k])
files=[R/"OPEN-REVIEW.html",D/"drafts/INDEX.html",W/"REVIEW-PB06-DIES.html",W/"PB06-DIES.html",W/"PB06_DIES_REVIEW.md",W/"PB06_DATA_SOURCES.md",W/"PB06_MANUAL_AUDIT.md",W/"PB06_GAP04_WORK_PLAN.md",D/"plan-manual-gap-completion.md",D/"NEXT_TASK_BRIEF.md",D/"PROJECT_STATUS.md",D/"APPROVALS.md"]
for pkg,app in [("PB05/B03","PB05-PUNCHES.html"),("PB07-CUSTOM/B02","PB07-CUSTOM.html")]:
 files.extend([D/"approved"/pkg/"REVIEW.html",D/"approved"/pkg/app,D/"approved"/pkg/"SPEC.md"])
checked=anchors=spa=0
for f in files:
 content=f.read_text(encoding="utf-8")
 if f.suffix==".html":p=Page();p.feed(content);refs=p.refs
 else:refs=re.findall(r"!?\[[^\]\n]*\]\(([^)\n]+)\)",content)
 for ref in refs:
  u=urlsplit(ref)
  if u.scheme or u.netloc:continue
  target=(f.parent/unquote(u.path)).resolve() if u.path else f
  assert target.is_relative_to(R),f"Outside project {f}: {ref}"
  if target==A/"FINAL_VALIDATION.json":continue
  assert target.is_file(),f"Missing {f}: {ref}"
  checked+=1
  if u.fragment and target.suffix==".html":
   s=target.read_text(encoding="utf-8");p=Page();p.feed(s);fragment=unquote(u.fragment)
   if target.name=="REVIEW-PREFERENCES.html" and fragment not in p.ids:
    payload=json.loads(re.search(r"const data=(\{.*?\});",s,re.S)[1]);assert fragment in {x["id"] for x in payload["pages"]}|{"PB11-P1"} and "const initial=location.hash.slice(1)" in s;spa+=1
   else:assert fragment in p.ids,f"Missing anchor {f}: {ref}"
   anchors+=1
  if u.fragment and target.name=="plan-manual-gap-completion.md":assert 'id="'+unquote(u.fragment)+'"' in target.read_text(encoding="utf-8");anchors+=1
assert hashlib.sha256(text.encode("utf-8")).hexdigest().upper() in (D/"drafts/INDEX.html").read_text(encoding="utf-8")
paths=[D/"APPROVALS.md",D/"MANUAL_GAP_TASKS.json",D/"PROJECT_STATUS.md",D/"NEXT_TASK_BRIEF.md",R/"OPEN-REVIEW.html",W/"PB06_DIES_REVIEW.json",W/"REVIEW-PB06-DIES.html",W/"PB06-DIES.html",A/"model.js",A/"panel.js",A/"panel.css",A/"CAPTURES.json",A/"MODEL_VALIDATION.json",A/"BROWSER_VALIDATION.json",A/"VISUAL_REVIEW.md",A/"VISUAL_REVIEW.json",W/"tools/check_pb06_gap04_model.cjs",W/"tools/check_pb06_gap04_browser.cjs",D/"tools/prepare_pb06_gap04_ui.py",D/"tools/build_pb06_gap04_review.py"]
assert all(p.is_file() for p in paths)
result=dict(status="PASS",date="2026-11-10",task="PB-GAP-04",readiness="REVIEW_READY",review_status="NOT_REVIEWED",approved_files_unchanged=1348,active_registry_and_history_unchanged=True,active_approved_entries=22,active_function_entries=503,pending_deltas=1,inherited_c24_rules_unchanged=34,changed_c24=7,new_functions=10,model_tests=26,browser_groups=15,native_renderer_images=74,local_references_checked=checked,anchors_checked=anchors,preferences_spa_routes_checked=spa,full_manual_parity=False,product_acceptance="60 NOT_RUN",hardware_requests=False,approval_verifier=verified,evidence_hashes={p.relative_to(R).as_posix():sha(p) for p in paths})
(A/"FINAL_VALIDATION.json").write_text(json.dumps(result,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
print(json.dumps({k:v for k,v in result.items() if k not in ["approval_verifier","evidence_hashes"]},ensure_ascii=False))
