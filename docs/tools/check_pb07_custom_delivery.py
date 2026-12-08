"""Validate current PB-GAP-02 delivery. Reads approved packages; writes only this draft evidence."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit,unquote
import hashlib,json,re
from verify_approvals import verify
R=Path(__file__).resolve().parents[2];D=R/"docs";W=D/"drafts/v0.1";A=W/"assets/pb07-custom"
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
read=lambda p:json.loads(p.read_text(encoding="utf-8"))
before=read(A/"BEFORE.json")
actual={p.relative_to(D/"approved").as_posix():sha(p) for p in (D/"approved").rglob("*") if p.is_file()}
assert actual==before["approved_files"],"Approved files drifted"
text=(D/"APPROVALS.md").read_text(encoding="utf-8")
reg=json.loads(re.search(r"<!-- APPROVAL_REGISTRY -->\s*\x60{3}json\s*(.*?)\x60{3}",text,re.S)[1])
assert {k:v for k,v in reg.items() if k!="draft_reviews"}=={k:v for k,v in before["active_registry_before"].items() if k!="draft_reviews"},"Active registry/history drifted"
delta=reg["draft_reviews"];assert len(delta)==1 and delta[0]["id"]=="PB07-CUSTOM-GAP02"
d=read(W/"PB07_CUSTOM_REVIEW.json")
assert d["review_status"]=="NOT_REVIEWED" and d["readiness"]=="REVIEW_READY"
assert d["based_on"]=="PB07-CUSTOM-B01" and d["parent_baseline"]=="PB07-B02"
assert (len(d["functions"]),len(d["data"]),len(d["manual_audit"]),len(d["scenarios"]),len(d["native_images"]))==(28,14,22,24,50)
assert len(set(x["id"] for x in d["functions"]))==28
assert delta[0]["changed_function_ids"]==d["changed_existing_ids"] and delta[0]["new_function_ids"]==d["new_function_ids"]
for s in d["sources"]:assert sha(D/s["path"])==s["sha256"],s["path"]
for s in d["native_images"]:assert sha(W/s["path"])==s["sha256"],s["path"]
assert sha(D/"references/manuals/cybtouch-v16.pdf")==before["manual_sha256"]
for own,approved in [("materials-base.js","model.js"),("materials-base.css","panel.css")]:
 assert sha(A/own)==sha(D/"approved/PB07/B02/assets/pb07-materials"/approved)
model=read(A/"MODEL_VALIDATION.json");browser=read(A/"BROWSER_VALIDATION.json")
assert model["status"]=="PASS" and model["tests"]==model["pass"]==20 and model["fail"]==0
assert browser["status"]=="PASS" and len(browser["checks"])==17 and browser["review_checked"] and browser["native_images"]==50 and not browser["errors"]
plan=read(D/"MANUAL_GAP_TASKS.json")
assert plan["tasks"][0]["status"]=="DONE" and plan["tasks"][1]["status"]=="REVIEW_READY" and plan["tasks"][2]["status"]=="PLANNED"
assert plan["next_task"]=="PB-GAP-02" and len(plan["tasks"])==42
v=verify(D);assert v["status"]=="PASS",v.get("errors")
class Page(HTMLParser):
 def __init__(self):super().__init__();self.refs=[];self.ids=set()
 def handle_starttag(self,tag,attrs):
  a=dict(attrs)
  for k in ("id","name"):
   if k in a:self.ids.add(a[k])
  for k in ("href","src"):
   if k in a and tag in ("a","img","link","script"):self.refs.append(a[k])
files=[R/"OPEN-REVIEW.html",D/"drafts/INDEX.html",W/"REVIEW-PB07-CUSTOM.html",W/"PB07-CUSTOM.html",W/"PB07_CUSTOM_REVIEW.md",W/"PB07_CUSTOM_WORK_PLAN.md",D/"plan-manual-gap-completion.md",D/"NEXT_TASK_BRIEF.md",D/"PROJECT_STATUS.md",D/"APPROVALS.md",D/"approved/PB07/B02/REVIEW.html",D/"approved/PB07/B02/PB07-MATERIALS.html"]
checked=0;anchors=0;spa_routes=0
for file in files:
 s=file.read_text(encoding="utf-8")
 if file.suffix==".html":
  page=Page();page.feed(s);refs=page.refs
 else:refs=re.findall(r"!?\[[^\]\n]*\]\(([^)\n]+)\)",s)
 for ref in refs:
  u=urlsplit(ref)
  if u.scheme or u.netloc:continue
  target=(file.parent/unquote(u.path)).resolve() if u.path else file
  assert target.is_relative_to(R),f"Outside project {file}: {ref}"
  if target==A/"FINAL_VALIDATION.json":continue
  assert target.is_file(),f"Missing {file}: {ref}"
  checked+=1
  if u.fragment and target.suffix==".html":
   content=target.read_text(encoding="utf-8");other=Page();other.feed(content);fragment=unquote(u.fragment)
   if target.name=="REVIEW-PREFERENCES.html" and fragment not in other.ids:
    # This established viewer uses validated page IDs as hash routes, not DOM anchors.
    payload=json.loads(re.search(r"const data=(\{.*?\});",content,re.S)[1])
    assert fragment in {x["id"] for x in payload["pages"]}|{"PB11-P1"}
    assert "const initial=location.hash.slice(1)" in content and "ui.page=initial;render()" in content
    spa_routes+=1
   else:assert fragment in other.ids,f"Missing anchor {file}: {ref}"
   anchors+=1
  if u.fragment and target.name=="plan-manual-gap-completion.md":
   assert 'id="'+unquote(u.fragment)+'"' in target.read_text(encoding="utf-8");anchors+=1
# The index builder hashes read_text() content, with Windows newlines normalized.
assert hashlib.sha256(text.encode("utf-8")).hexdigest().upper() in (D/"drafts/INDEX.html").read_text(encoding="utf-8")
payload=dict(status="PASS",date="2026-11-10",task="PB-GAP-02",readiness=d["readiness"],review_status=d["review_status"],approved_files_unchanged=len(actual),active_registry_and_history_unchanged=True,active_approved_entries=22,active_function_entries=sum(x["functions"] for x in v["checked"]),pending_deltas=1,model_tests=20,browser_check_groups=17,native_renderer_images=50,local_references_checked=checked,anchors_checked=anchors,established_preferences_hash_routes_checked=spa_routes,full_manual_parity=False,product_acceptance="60 NOT_RUN",hardware_requests=False,approval_verifier=v,evidence_hashes={p.relative_to(R).as_posix():sha(p) for p in [D/"APPROVALS.md",W/"PB07_CUSTOM_REVIEW.json",W/"REVIEW-PB07-CUSTOM.html",W/"PB07-CUSTOM.html",A/"model.js",A/"panel.js",A/"panel.css",A/"CAPTURES.json",A/"MODEL_VALIDATION.json",A/"BROWSER_VALIDATION.json",A/"VISUAL_REVIEW.json",A/"VISUAL_REVIEW.md",W/"tools/check_pb07_custom_model.cjs",W/"tools/check_pb07_custom_browser.cjs",D/"MANUAL_GAP_TASKS.json"]})
(A/"FINAL_VALIDATION.json").write_text(json.dumps(payload,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
print(json.dumps({k:v for k,v in payload.items() if k not in ("approval_verifier","evidence_hashes")},ensure_ascii=False))
