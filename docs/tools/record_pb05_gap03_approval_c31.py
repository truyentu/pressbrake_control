"""Freeze PB05 task03 scope approved during completion, retaining exact final captures and C23 inheritance."""
from pathlib import Path
import copy,hashlib,json,re,sys
R=Path(__file__).resolve().parents[2];D=R/"docs";W=D/"drafts/v0.1";A=W/"assets/pb05-gap03";P=D/"approved/PB05/B03";REG=D/"APPROVALS.md"
BASE="PB05-B03";DEC="C31";APR="APR-021";DATE="2026-11-10";EVIDENCE="duyệt PB05 PP-GAP-03 và tiến hành fix gap tiếp theo"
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
 s,m,reg=registry();e=next(x for x in reg["screens"] if x["id"]=="PB05")
 assert e["baseline_id"]=="PB05-B02" and not P.exists() and not any(x["decision"]==DEC for x in reg["history"])
 d=read(W/"PB05_PUNCHES_REVIEW.json");v=read(A/"FINAL_VALIDATION.json")
 assert d["review_status"]=="APPROVAL_RECEIVED" and d["user_statement"]==EVIDENCE and v["status"]=="PASS"
 assert read(A/"BROWSER_VALIDATION.json")["review_checked"] and read(A/"MODEL_VALIDATION.json")["pass"]==23
 assert sha(W/"PB05_PUNCHES_REVIEW.json")==v["dossier_sha256"] and sha(W/"REVIEW-PB05-PUNCHES.html")==v["review_sha256"]
 for im in d["native_images"]:assert sha(W/im["path"])==im["sha256"].upper()
 for src in d["sources"]:assert sha(D/src["path"])==src["sha256"].upper()
 prior={p.relative_to(D).as_posix():sha(p) for p in (D/"approved").rglob("*") if p.is_file()};assert len(prior)==1236
 old={x["id"]:x for x in read(D/"approved/PB05/B02/FUNCTIONS.json")["functions"]};funcs=[]
 for f in d["functions"]:
  x=copy.deepcopy(f);x["reviewed_contract"]=copy.deepcopy(f);x["prototype_current_behavior_is_approved"]=False
  if f["id"] in d["inherited_function_ids"]:
   assert f["target_rule"]==old[f["id"]]["target_rule"];x["decision"]=old[f["id"]]["decision"];x["inherited_decision"]="C23";x["inherited_from"]="PB05-B02"
  else:x.update(decision="APPROVED_TASK_SCOPE_C31",implementation_gate="DESIGN_ONLY_DEPENDENCIES_REMAIN")
  x["status"]="APPROVED";funcs.append(x)
 ids=[x["id"] for x in funcs];P.mkdir(parents=True)
 scope=dict(baseline_id=BASE,screen_id="PB05",decision=DEC,decision_id=APR,date=DATE,user_statement=EVIDENCE,supersedes="PB05-B02",scope="PB-GAP-03 Punches design scope:44 rules (25 C23 inherited,9 changed,10 new),18 data groups,24 targeted audit points,32 scenarios and66 final native captures. Retained limits and data-only/transaction proposals recorded.",approval_timing=d["approval_timing"],approved_function_ids=ids,changed_existing_ids=d["changed_existing_ids"],inherited_function_ids=d["inherited_function_ids"],new_function_ids=d["new_function_ids"],retained_limits=d["open_items"],reviewed_dossier_sha256=sha(W/"PB05_PUNCHES_REVIEW.json"),final_validation_sha256=sha(A/"FINAL_VALIDATION.json"),implementation_verified=False,hardware_authorized=False,full_manual_parity=False,product_acceptance="60 NOT_RUN")
 jwrite("APPROVAL_SCOPE.json",scope);jwrite("FUNCTIONS.json",dict(screen_id="PB05",baseline_id=BASE,functions=funcs,approved_function_ids=ids,unreviewed_function_ids=[],implementation_verified=False))
 jwrite("DATA_SOURCES.json",dict(status="APPROVED_LOGICAL_MEANINGS_C31",fields=d["data"],mapping_verified=False))
 jwrite("MANUAL_AUDIT.json",dict(status="APPROVED_RECORDED_LIMITS_C31",items=d["manual_audit"],inherited_c23=d["inherited_manual_audit"],full_manual_parity=False))
 jwrite("ACCEPTANCE.json",dict(status="APPROVED_DESIGN_CRITERIA_C31",criteria=d["scenarios"],product_acceptance="60 NOT_RUN"))
 variants=[]
 for im in d["native_images"]:rel="ui/"+Path(im["path"]).name;freeze(W/im["path"],rel);variants.append({**im,"path":rel,"sha256":im["sha256"].upper()})
 jwrite("UI_VARIANTS.json",variants);approved=copy.deepcopy(d);approved.update(baseline_id=BASE,decision=DEC,review_status="APPROVED",readiness="APPROVED",functions=funcs,native_images=variants);jwrite("REVIEW.json",approved)
 mapping={}
 for src in d["sources"]:
  if src["path"].endswith(".png"):
   dest="sources/"+src["id"].replace(".png","")+".png";freeze(D/src["path"],dest);mapping["../../"+src["path"]]=dest
 for n in ["base.css","panel.css","model.js","panel.js"]:freeze(A/n,"assets/pb05-gap03/"+n)
 write("PB05-PUNCHES.html",(W/"PB05-PUNCHES.html").read_text(encoding="utf-8").replace('href="REVIEW-PB05-PUNCHES.html"','href="REVIEW.html"'))
 for n in ["PB05_PUNCHES_REVIEW.json","PB05_PUNCHES_REVIEW.md","PB05_DATA_SOURCES.md","PB05_MANUAL_AUDIT.json","PB05_MANUAL_AUDIT.md","PB05_GAP03_WORK_PLAN.md"]:freeze(W/n,"provenance/"+n)
 freeze(W/"REVIEW-PB05-PUNCHES.html","provenance/PRESENTED_REVIEW.html.txt")
 for n in ["FINAL_VALIDATION.json","MODEL_VALIDATION.json","BROWSER_VALIDATION.json","CAPTURES.json","VISUAL_REVIEW.md","VISUAL_REVIEW.json","TDD_RED.log","GUARD_RED.log","TDD_GREEN.log","STYLE_SOURCE.json"]:freeze(A/n,"provenance/"+n)
 freeze(REG,"provenance/APPROVALS_BEFORE_C31.md");jwrite("provenance/PRIOR_APPROVED.json",prior)
 spec=["# PB05-B03 — task03 đã duyệt C31","",APR+" / "+DEC+" / "+DATE+" · User: “"+EVIDENCE+"”.","",d["approval_timing"],"",
 "44rule:25 kế thừa C23 nguyên target rule,9 thay đổi,10 mới.18data/24audit/32scenario/66native cuối giữ nguyên byte sau kiểm. B02/C23 và mọi package cũ bất biến.",
 "","[So manual / bản chốt](REVIEW.html) · [Mẫu RAM đã giữ](PB05-PUNCHES.html) · [Scope](APPROVAL_SCOPE.json) · [Function map](FUNCTIONS.json)","","## Giới hạn",""]+["- "+x for x in d["open_items"]]+["","Thiết kế không là duyệt prototype-as-is, sản phẩm/solver/auth/storage/concurrency/controller/hardware. Native captures ghi nhận phiên bản hoàn tất theo scope đã được user duyệt trong lúc kiểm, không được mô tả là từng ảnh đã được user trực tiếp xem.","","## Function map",""]
 for f in funcs:spec+=["### "+f["id"]+" — "+f["title"],"",f["target_rule"],"","Hủy/lỗi: "+f["cancel_or_failure"],"","Giới hạn: "+f["reviewed_limit"],""]
 write("SPEC.md","\n".join(spec))
 html=(W/"REVIEW-PB05-PUNCHES.html").read_text(encoding="utf-8")
 for src,dest in mapping.items():html=html.replace(src,dest)
 html=html.replace("assets/pb05-gap03/","ui/")
 for n in ["MODEL_VALIDATION.json","BROWSER_VALIDATION.json","CAPTURES.json","VISUAL_REVIEW.md"]:html=html.replace("ui/"+n,"provenance/"+n)
 html=html.replace("'../../approved/PB05/B02/basic-'","'sources/C23-basic-'").replace("'../../approved/PB05/B02/more-'","'sources/C23-more-'")
 html=html.replace("../../approved/PB05/B02/REVIEW.html","../B02/REVIEW.html").replace("../../approved/PB05/B02/MANUAL_AUDIT.json","../B02/MANUAL_AUDIT.json")
 html=html.replace('href="PB05_PUNCHES_REVIEW.md"','href="SPEC.md"').replace('href="PB05_PUNCHES_REVIEW.json"','href="REVIEW.json"').replace('href="PB05_DATA_SOURCES.md"','href="provenance/PB05_DATA_SOURCES.md"').replace('href="PB05_MANUAL_AUDIT.md"','href="provenance/PB05_MANUAL_AUDIT.md"').replace('href="PB05_GAP03_WORK_PLAN.md"','href="provenance/PB05_GAP03_WORK_PLAN.md"')
 html=html.replace("<strong>Đã nhận lời duyệt task03.</strong> Đang hoàn tất kiểm và đóng gói. PB05-B02/C23 còn active tới khi registry chọn baseline tiếp theo.","<strong>Đã chốt C31 / PB05-B03.</strong> Thay B02/C23 làm active. Giữ rõ thời điểm và phạm vi user approval.")
 write("REVIEW.html",html)
 manifest=dict(baseline_id=BASE,screen_id="PB05",date=DATE,supersedes="PB05-B02",approval=dict(layout="APPROVED",function_map="APPROVED",logical_data="APPROVED",decision=DEC,evidence=EVIDENCE,scope=scope["scope"],destination_screen_layouts_approved=False,prototype_as_is_approved=False),functions=funcs,function_inventory=ids,approved_function_ids=ids,unreviewed_function_ids=[],design_review_complete=True,full_manual_parity=False,implementation_verified=False,hardware_authorized=False,product_acceptance="60 NOT_RUN",sources=[dict(path=x["path"],sha256=x["sha256"].upper()) for x in d["sources"]],artifacts=[dict(path=p.relative_to(P).as_posix(),sha256=sha(p)) for p in sorted(P.rglob("*")) if p.is_file()])
 jwrite("BASELINE.json",manifest);assert all(sha(D/path)==hash for path,hash in prior.items()) and REG.read_text(encoding="utf-8")==s
 print(json.dumps(dict(status="STAGED",baseline=BASE,artifacts=len(manifest["artifacts"]),native=66,prior_files_unchanged=len(prior))))
def activate():
 s,m,reg=registry();e=next(x for x in reg["screens"] if x["id"]=="PB05");b=read(P/"BASELINE.json");assert e["baseline_id"]=="PB05-B02" and not any(x["decision"]==DEC for x in reg["history"])
 assert read(A/"C31_PACKAGE_BROWSER.json")["status"]=="PASS";assert all(sha(D/path)==hash for path,hash in read(P/"provenance/PRIOR_APPROVED.json").items())
 for x in b["artifacts"]:assert sha(P/x["path"])==x["sha256"]
 e.update(baseline_id=BASE,baseline="approved/PB05/B03/BASELINE.json",manifest_sha256=sha(P/"BASELINE.json"),approved_function_ids=b["function_inventory"],unreviewed_function_ids=[],design_review_complete=True,scope=b["approval"]["scope"],full_manual_parity=False,deferred_function_ids=["PC12","PC31","PC32"])
 reg["history"].append(dict(id=APR,decision=DEC,screen="PB05",date=DATE,baseline_id=BASE,scope=b["approval"]["scope"],evidence=EVIDENCE));reg["draft_reviews"]=[x for x in reg.get("draft_reviews",[]) if x["id"]!="PB05-GAP03"];reg["updated"]=DATE
 s=s[:m.start(2)]+json.dumps(reg,ensure_ascii=False,indent=2)+s[m.end(2):];s=s.replace("| PB05 | Punches | APPROVED | APPROVED | PB05-B02 |","| PB05 | Punches | APPROVED | APPROVED | PB05-B03 |",1)
 note="## PB05 — dữ liệu/thao tác chày đã duyệt C31, 10/11/2026\n\n- User duyệt PB05 task03 trong lúc hoàn thiện kiểm và giao tiếp task04. [PB05-B03](approved/PB05/B03/REVIEW.html) chốt44rule,18data,24audit bổ sung,32tình huống và66native cuối. Không khẳng định user đã xem từng ảnh cuối.\n-25rule C23 kế thừa,9thay đổi và10mới; metadata H1/H2/load/type/L/XS/X và Replace scoped/atomic. Full manual parity=false; datum/load/geometry/auth/storage/index/engine/hardware giữ giới hạn.60acceptance sản phẩm NOT_RUN.\n- B02/C23 và mọi package cũ bất biến. Task03 DONE về thiết kế; bắt đầu PB-GAP-04 — PB06 Dies.\n\n"
 s=s.replace("## Bản đang có hiệu lực",note+"## Bản đang có hiệu lực",1);REG.write_text(s,encoding="utf-8");print(json.dumps(dict(status="ACTIVATED",baseline=BASE,decision=DEC,functions=44)))
if __name__=="__main__":
 if sys.argv[1:]==["--stage"]:stage()
 elif sys.argv[1:]==["--activate"]:activate()
 else:raise SystemExit("Use --stage once, verify package, then --activate")
