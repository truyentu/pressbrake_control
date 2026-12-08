"""Freeze PB06 task04 scope approved during completion, retaining exact final captures and C24 inheritance."""
from pathlib import Path
import copy,hashlib,json,re,sys
R=Path(__file__).resolve().parents[2];D=R/"docs";W=D/"drafts/v0.1";A=W/"assets/pb06-gap04";P=D/"approved/PB06/B02";REG=D/"APPROVALS.md"
BASE="PB06-B02";DEC="C32";APR="APR-022";DATE="2026-11-10";EVIDENCE="duyệt tiếp PB06,chuyển sang GAP tiếp theo"
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest().upper()
read=lambda p:json.loads(p.read_text(encoding="utf-8"))
PAT=r"(<!-- APPROVAL_REGISTRY -->\s*\x60{3}json\s*)(.*?)(\s*\x60{3})"
def write(rel,s):
 p=P/rel;p.parent.mkdir(parents=True,exist_ok=True)
 with p.open("x",encoding="utf-8") as f:f.write(s)
def jwrite(rel,obj):write(rel,json.dumps(obj,ensure_ascii=False,indent=2)+"\n")
def freeze(src,rel):
 p=P/rel;p.parent.mkdir(parents=True,exist_ok=True)
 with p.open("xb") as f:f.write(src.read_bytes())
 assert sha(p)==sha(src)
def registry():
 s=REG.read_text(encoding="utf-8");m=re.search(PAT,s,re.S);return s,m,json.loads(m[2])
def stage():
 s,m,reg=registry();e=next(x for x in reg["screens"] if x["id"]=="PB06")
 assert e["baseline_id"]=="PB06-B01" and not P.exists() and not any(x["decision"]==DEC for x in reg["history"])
 d=read(W/"PB06_DIES_REVIEW.json");v=read(A/"FINAL_VALIDATION.json")
 assert d["review_status"]=="NOT_REVIEWED" and d["readiness"]=="REVIEW_READY" and v["status"]=="PASS"
 assert read(A/"BROWSER_VALIDATION.json")["review_checked"] and read(A/"MODEL_VALIDATION.json")["pass"]==26
 assert sha(W/"PB06_DIES_REVIEW.json")==v["evidence_hashes"]["docs/drafts/v0.1/PB06_DIES_REVIEW.json"].upper() and sha(W/"REVIEW-PB06-DIES.html")==v["evidence_hashes"]["docs/drafts/v0.1/REVIEW-PB06-DIES.html"].upper()
 for im in d["native_images"]:assert sha(W/im["path"])==im["sha256"].upper()
 for src in d["sources"]:assert sha(D/src["path"])==src["sha256"].upper()
 prior={p.relative_to(D).as_posix():sha(p) for p in (D/"approved").rglob("*") if p.is_file()};assert len(prior)==1348
 old={x["id"]:x for x in read(D/"approved/PB06/B01/FUNCTIONS.json")["functions"]};funcs=[]
 for f in d["functions"]:
  x=copy.deepcopy(f);x["reviewed_contract"]=copy.deepcopy(f);x["prototype_current_behavior_is_approved"]=False
  if f["id"] in d["inherited_function_ids"]:
   assert f["target_rule"]==old[f["id"]]["target_rule"];x["decision"]=old[f["id"]]["decision"];x["inherited_decision"]="C24";x["inherited_from"]="PB06-B01"
  else:x.update(decision="APPROVED_TASK_SCOPE_C32",implementation_gate="DESIGN_ONLY_DEPENDENCIES_REMAIN")
  x["status"]="APPROVED";funcs.append(x)
 ids=[x["id"] for x in funcs];P.mkdir(parents=True)
 scope=dict(baseline_id=BASE,screen_id="PB06",decision=DEC,decision_id=APR,date=DATE,user_statement=EVIDENCE,supersedes="PB06-B01",scope="PB-GAP-04 Dies design scope:51 rules (34 C24 inherited,7 changed,10 new),20 data groups,24 targeted audit points,36 scenarios and74 final native captures. Retained limits and data-only/transaction proposals recorded.",approval_timing="User explicitly approved the reviewed PB06 gap04 dossier after its continuation verification;74 native captures frozen byte-identical.",approved_function_ids=ids,changed_existing_ids=d["changed_existing_ids"],inherited_function_ids=d["inherited_function_ids"],new_function_ids=d["new_function_ids"],retained_limits=d["open_items"],reviewed_dossier_sha256=sha(W/"PB06_DIES_REVIEW.json"),final_validation_sha256=sha(A/"FINAL_VALIDATION.json"),implementation_verified=False,hardware_authorized=False,full_manual_parity=False,product_acceptance="60 NOT_RUN")
 jwrite("APPROVAL_SCOPE.json",scope);jwrite("FUNCTIONS.json",dict(screen_id="PB06",baseline_id=BASE,functions=funcs,approved_function_ids=ids,unreviewed_function_ids=[],implementation_verified=False))
 jwrite("DATA_SOURCES.json",dict(status="APPROVED_LOGICAL_MEANINGS_C32",fields=d["data"],mapping_verified=False))
 jwrite("MANUAL_AUDIT.json",dict(status="APPROVED_RECORDED_LIMITS_C32",items=d["manual_audit"],inherited_c26=d["inherited_manual_audit"],full_manual_parity=False))
 jwrite("ACCEPTANCE.json",dict(status="APPROVED_DESIGN_CRITERIA_C32",criteria=d["scenarios"],product_acceptance="60 NOT_RUN"))
 variants=[]
 for im in d["native_images"]:rel="ui/"+Path(im["path"]).name;freeze(W/im["path"],rel);variants.append({**im,"path":rel,"sha256":im["sha256"].upper()})
 jwrite("UI_VARIANTS.json",variants);approved=copy.deepcopy(d);approved.update(baseline_id=BASE,decision=DEC,review_status="APPROVED",readiness="APPROVED",functions=funcs,native_images=variants);jwrite("REVIEW.json",approved)
 mapping={}
 for src in d["sources"]:
  if src["path"].endswith(".png"):
   dest="sources/"+src["id"].replace(".png","")+".png";freeze(D/src["path"],dest);mapping["../../"+src["path"]]=dest
 for n in ["base.css","panel.css","model.js","panel.js"]:freeze(A/n,"assets/pb06-gap04/"+n)
 write("PB06-DIES.html",(W/"PB06-DIES.html").read_text(encoding="utf-8").replace('href="REVIEW-PB06-DIES.html"','href="REVIEW.html"'))
 for n in ["PB06_DIES_REVIEW.json","PB06_DIES_REVIEW.md","PB06_DATA_SOURCES.md","PB06_MANUAL_AUDIT.json","PB06_MANUAL_AUDIT.md","PB06_GAP04_WORK_PLAN.md"]:freeze(W/n,"provenance/"+n)
 freeze(W/"REVIEW-PB06-DIES.html","provenance/PRESENTED_REVIEW.html.txt")
 for n in ["FINAL_VALIDATION.json","MODEL_VALIDATION.json","BROWSER_VALIDATION.json","CAPTURES.json","VISUAL_REVIEW.md","VISUAL_REVIEW.json","TDD_RED.log","C24_REGRESSION_RED.log","TDD_GREEN.log","STYLE_SOURCE.json","MODEL_ORIGIN.json","CONTINUATION_RED.log","CONTINUATION_GREEN.log","CONTINUATION_VALIDATION.json"]:freeze(A/n,"provenance/"+n)
 freeze(REG,"provenance/APPROVALS_BEFORE_C32.md");jwrite("provenance/PRIOR_APPROVED.json",prior)
 spec=["# PB06-B02 — task04 đã duyệt C32","",APR+" / "+DEC+" / "+DATE+" · User: “"+EVIDENCE+"”.","",scope["approval_timing"],"",
 "51rule:34 kế thừa C24 nguyên target rule,7 thay đổi,10 mới.20data/24audit/36scenario/74native cuối giữ nguyên byte sau kiểm. B02/C24 và mọi package cũ bất biến.",
 "","[So manual / bản chốt](REVIEW.html) · [Mẫu RAM đã giữ](PB06-DIES.html) · [Scope](APPROVAL_SCOPE.json) · [Function map](FUNCTIONS.json)","","## Giới hạn",""]+["- "+x for x in d["open_items"]]+["","Thiết kế không là duyệt prototype-as-is, sản phẩm/solver/auth/storage/concurrency/controller/hardware. Native captures giữ nguyên byte đúng bản trình được user duyệt; không render lại khi chốt.","","## Function map",""]
 for f in funcs:spec+=["### "+f["id"]+" — "+f["title"],"",f["target_rule"],"","Hủy/lỗi: "+f["cancel_or_failure"],"","Giới hạn: "+f["reviewed_limit"],""]
 write("SPEC.md","\n".join(spec))
 html=(W/"REVIEW-PB06-DIES.html").read_text(encoding="utf-8")
 for src,dest in mapping.items():html=html.replace(src,dest)
 html=html.replace("assets/pb06-gap04/","ui/")
 for n in ["MODEL_VALIDATION.json","BROWSER_VALIDATION.json","CAPTURES.json","VISUAL_REVIEW.md"]:html=html.replace("ui/"+n,"provenance/"+n)
 html=html.replace("'../../approved/PB06/B01/ui/'+v.slice(9)","'sources/C24-'+v.slice(9)")
 html=html.replace("../../approved/PB06/B01/REVIEW.html","../B01/REVIEW.html").replace("../../approved/PB06/B01/MANUAL_AUDIT.json","../B01/MANUAL_AUDIT.json")
 html=html.replace('href="PB06_DIES_REVIEW.md"','href="SPEC.md"').replace('href="PB06_DIES_REVIEW.json"','href="REVIEW.json"').replace('href="PB06_DATA_SOURCES.md"','href="provenance/PB06_DATA_SOURCES.md"').replace('href="PB06_MANUAL_AUDIT.md"','href="provenance/PB06_MANUAL_AUDIT.md"').replace('href="PB06_GAP04_WORK_PLAN.md"','href="provenance/PB06_GAP04_WORK_PLAN.md"').replace('href="../INDEX.html"','href="../../../drafts/INDEX.html"')
 html=html.replace("<strong>Delta chưa duyệt.</strong> PB06-B01/C24 vẫn active.","<strong>Đã chốt PB06-B02 / C32.</strong> B01/C24 giữ làm lịch sử.").replace(">C24 active<",">C24 lịch sử<")
 write("REVIEW.html",html)
 manifest=dict(baseline_id=BASE,screen_id="PB06",date=DATE,supersedes="PB06-B01",approval=dict(layout="APPROVED",function_map="APPROVED",logical_data="APPROVED",decision=DEC,evidence=EVIDENCE,scope=scope["scope"],destination_screen_layouts_approved=False,prototype_as_is_approved=False),functions=funcs,function_inventory=ids,approved_function_ids=ids,unreviewed_function_ids=[],design_review_complete=True,full_manual_parity=False,implementation_verified=False,hardware_authorized=False,product_acceptance="60 NOT_RUN",sources=[dict(path=x["path"],sha256=x["sha256"].upper()) for x in d["sources"]],artifacts=[dict(path=p.relative_to(P).as_posix(),sha256=sha(p)) for p in sorted(P.rglob("*")) if p.is_file()])
 jwrite("BASELINE.json",manifest);assert all(sha(D/path)==hash for path,hash in prior.items()) and REG.read_text(encoding="utf-8")==s
 print(json.dumps(dict(status="STAGED",baseline=BASE,artifacts=len(manifest["artifacts"]),native=74,prior_files_unchanged=len(prior))))
def activate():
 s,m,reg=registry();e=next(x for x in reg["screens"] if x["id"]=="PB06");b=read(P/"BASELINE.json");assert e["baseline_id"]=="PB06-B01" and not any(x["decision"]==DEC for x in reg["history"])
 assert read(A/"C32_PACKAGE_BROWSER.json")["status"]=="PASS";assert all(sha(D/path)==hash for path,hash in read(P/"provenance/PRIOR_APPROVED.json").items())
 for x in b["artifacts"]:assert sha(P/x["path"])==x["sha256"]
 e.update(baseline_id=BASE,baseline="approved/PB06/B02/BASELINE.json",manifest_sha256=sha(P/"BASELINE.json"),approved_function_ids=b["function_inventory"],unreviewed_function_ids=[],design_review_complete=True,scope=b["approval"]["scope"],full_manual_parity=False,deferred_function_ids=["PC12","PC32","PC32"])
 reg["history"].append(dict(id=APR,decision=DEC,screen="PB06",date=DATE,baseline_id=BASE,scope=b["approval"]["scope"],evidence=EVIDENCE));reg["draft_reviews"]=[x for x in reg.get("draft_reviews",[]) if x["id"]!="PB06-GAP04"];reg["updated"]=DATE
 s=s[:m.start(2)]+json.dumps(reg,ensure_ascii=False,indent=2)+s[m.end(2):];s=s.replace("| PB06 | Dies | APPROVED | APPROVED | PB06-B01 |","| PB06 | Dies | APPROVED | APPROVED | PB06-B02 |",1)
 note="## PB06 — dữ liệu/thao tác cối đã duyệt C32, 10/11/2026\n\n- User: “"+EVIDENCE+"”. [PB06-B02](approved/PB06/B02/REVIEW.html) thay B01/C24;51rule,20data,24audit bổ sung,36tình huống và74native nguyên byte.\n-34rule C24 kế thừa,7thay đổi và10mới; giữ giới hạn V/Ve/load/raw lookup, dirty guard, provenance và scoped atomic Replace. Full manual parity=false; engine/auth/storage/motion/hardware chưa xác minh;60product acceptance NOT_RUN.\n- Task04 DONE thiết kế. User giao tiếp PB-GAP-05 — Preferences P1–P4/Clock. Các package trước giữ nguyên.\n\n"
 s=re.sub(r"## Delta đang trình — PB06 / PB-GAP-04.*?(?=## Bản đang có hiệu lực)","",s,flags=re.S)

 s=s.replace("## Bản đang có hiệu lực",note+"## Bản đang có hiệu lực",1);REG.write_text(s,encoding="utf-8");print(json.dumps(dict(status="ACTIVATED",baseline=BASE,decision=DEC,functions=51)))
if __name__=="__main__":
 if sys.argv[1:]==["--stage"]:stage()
 elif sys.argv[1:]==["--activate"]:activate()
 else:raise SystemExit("Use --stage once, verify package, then --activate")
