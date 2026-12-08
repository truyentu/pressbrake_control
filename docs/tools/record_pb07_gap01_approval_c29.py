"""Stage/freeze the exact PB-GAP-01 dossier for explicit user approval C29.
Stage is exclusive-create. Activation is separate, after package browser verification.
"""
from pathlib import Path
import copy,hashlib,json,re,shutil,sys
ROOT=Path(__file__).resolve().parents[2];D=ROOT/"docs";W=D/"drafts/v0.1";A=W/"assets/pb07-materials";P=D/"approved/PB07/B02";REG=D/"APPROVALS.md"
DATE="2026-11-10";BASE="PB07-B02";DECISION="C29";APR="APR-019"
EVIDENCE="duyệt PB-GAP-01 — **PB07 Materials**  ,và bắt đầu gap tiếp theo"
read=lambda p:json.loads(p.read_text(encoding="utf-8"))
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest().upper()
PAT=r"(<!-- APPROVAL_REGISTRY -->\s*\x60{3}json\s*)(.*?)(\s*\x60{3})"
def write(rel,value):
 p=P/rel;p.parent.mkdir(parents=True,exist_ok=True)
 with p.open("x",encoding="utf-8") as f:f.write(value)
def jwrite(rel,value):write(rel,json.dumps(value,ensure_ascii=False,indent=2)+"\n")
def freeze(src,rel):
 dst=P/rel;dst.parent.mkdir(parents=True,exist_ok=True)
 with dst.open("xb") as f:f.write(src.read_bytes())
 assert sha(src)==sha(dst)
def registry():
 text=REG.read_text(encoding="utf-8");match=re.search(PAT,text,re.S);return text,match,json.loads(match[2])
def stage():
 text,match,reg=registry();entry=next(e for e in reg["screens"] if e["id"]=="PB07")
 assert entry["baseline_id"]=="PB07-B01" and not P.exists(),"Do not replay or overwrite a staged/approved package"
 assert not any(h["decision"]==DECISION or h["id"]==APR for h in reg["history"])
 d=read(W/"PB07_MATERIALS_REVIEW.json");v=read(A/"FINAL_VALIDATION.json")
 assert sha(W/"PB07_MATERIALS_REVIEW.json")==v["dossier_sha256"].upper()
 assert sha(W/"REVIEW-PB07-MATERIALS.html")==v["review_sha256"].upper()
 assert d["readiness"]=="REVIEW_READY" and d["review_status"]=="NOT_REVIEWED"
 assert read(A/"BROWSER_VALIDATION.json")["status"]=="PASS" and read(A/"MODEL_VALIDATION.json")["status"]=="PASS"
 prior={p.relative_to(D).as_posix():sha(p) for p in (D/"approved").rglob("*") if p.is_file()}
 assert len(prior)==1059
 for im in d["native_images"]:assert sha(W/im["path"])==im["sha256"].upper()
 for src in d["sources"]:assert sha(D/src["path"])==src["sha256"].upper()
 P.mkdir(parents=True)
 scope=dict(baseline_id=BASE,screen_id="PB07",decision=DECISION,decision_id=APR,date=DATE,user_statement=EVIDENCE,supersedes="PB07-B01",
  approved_function_ids=[f["id"] for f in d["functions"]],changed_existing_ids=d["changed_existing_ids"],new_function_ids=d["new_function_ids"],inherited_function_ids=d["inherited_function_ids"],
  scope="Entire presented PB-GAP-01 Materials design dossier:24 rules,12 logical data groups,20 manual points,20 scenarios and42 native images; accept stated target proposals/adaptations and retained limits",
  reviewed_dossier_sha256=sha(W/"PB07_MATERIALS_REVIEW.json"),reviewed_html_sha256=sha(W/"REVIEW-PB07-MATERIALS.html"),final_validation_sha256=sha(A/"FINAL_VALIDATION.json"),
  retained_limits=d["open_items"],full_manual_parity=False,implementation_verified=False,hardware_authorized=False,product_acceptance="60 NOT_RUN")
 for im in d["native_images"]:freeze(W/im["path"],"ui/"+Path(im["path"]).name)
 mapping={
  "../../ui-reference/assets/embedded/R01/xref-00094.png":"sources/materials-oem.png",
  "../../ui-reference/assets/pages/R01/pdf-015.png":"sources/pdf-015.png",
  "../../ui-reference/assets/pages/R01/pdf-016.png":"sources/pdf-016.png",
  "../../ui-reference/assets/pages/R01/pdf-033.png":"sources/pdf-033.png",
  "../../approved/PB07/B01/layout-vi.png":"sources/previous-vi.png",
  "../../approved/PB07/B01/layout-en.png":"sources/previous-en.png",
  "../../approved/PB07-CUSTOM/B01/layout-vi.png":"sources/custom-vi.png",
  "../../approved/PB07-CUSTOM/B01/layout-en.png":"sources/custom-en.png",
  "../../approved/PB11-P1/B01/sample-vi.png":"sources/preferences-vi.png",
  "../../approved/PB11-P1/B01/sample-en.png":"sources/preferences-en.png"}
 for src,rel in mapping.items():freeze((W/src).resolve(),rel)
 for file in ["model.js","panel.css"]:freeze(A/file,"assets/pb07-materials/"+file)
 panel=(A/"panel.js").read_text(encoding="utf-8")
 panel=panel.replace('"../../approved/PB07-CUSTOM/B01/layout-"+lang+".png"','"sources/custom-"+lang+".png"')
 # The actual source uses single-quoted HTML fragments, with a JavaScript concatenation.
 panel=panel.replace('src="../../approved/PB07-CUSTOM/B01/layout-\'+lang+\'.png"','src="sources/custom-\'+lang+\'.png"')
 panel=panel.replace('src="../../approved/PB11-P1/B01/sample-\'+lang+\'.png"','src="sources/preferences-\'+lang+\'.png"')
 panel=panel.replace('src="../../approved/PB07-CUSTOM/B01/layout-'+chr(39)+"+lang+"+chr(39)+'.png"','src="sources/custom-'+chr(39)+"+lang+"+chr(39)+'.png"')
 # Require relocation success; leave the captured UI itself unchanged.
 assert "../../approved/" not in panel
 write("assets/pb07-materials/panel.js",panel)
 app=(W/"PB07-MATERIALS.html").read_text(encoding="utf-8").replace('href="REVIEW-PB07-MATERIALS.html"','href="REVIEW.html"')
 write("PB07-MATERIALS.html",app)
 frozen_functions=[]
 old=read(D/"approved/PB07/B01/FUNCTIONS.json")
 for f in d["functions"]:
  item=copy.deepcopy(f);item["reviewed_contract"]=copy.deepcopy(f);item["prototype_current_behavior_is_approved"]=False
  if f["id"]=="PB07-custom":
   inherited=next(x for x in old["functions"] if x["id"]==f["id"])
   item.update(decision=inherited["decision"],inherited_from="PB07-B01",inherited_decision="C20",implementation_gate=inherited["implementation_gate"])
   assert item["target_rule"]==inherited["target_rule"]
  else:item.update(decision="APPROVED_PRESENTED_SCOPE_C29",implementation_gate="DESIGN_ONLY_DEPENDENCIES_REMAIN")
  item["status"]="APPROVED";frozen_functions.append(item)
 ids=[f["id"] for f in frozen_functions]
 jwrite("APPROVAL_SCOPE.json",scope)
 jwrite("FUNCTIONS.json",dict(screen_id="PB07",baseline_id=BASE,decision=DECISION,approved_function_ids=ids,unreviewed_function_ids=[],functions=frozen_functions,implementation_verified=False))
 jwrite("DATA_SOURCES.json",dict(status="APPROVED_LOGICAL_MEANINGS_C29",fields=d["data"],mapping_verified=False,calculation_verified=False))
 jwrite("MANUAL_AUDIT.json",dict(status="APPROVED_WITH_RECORDED_LIMITS_C29",items=d["manual_audit"],full_manual_parity=False))
 jwrite("ACCEPTANCE.json",dict(status="APPROVED_DESIGN_CRITERIA_C29",criteria=d["scenarios"],product_acceptance="60 NOT_RUN"))
 variants=[{**im,"path":"ui/"+Path(im["path"]).name,"sha256":im["sha256"].upper()} for im in d["native_images"]]
 jwrite("UI_VARIANTS.json",variants)
 approved=copy.deepcopy(d);approved.update(baseline_id=BASE,decision=DECISION,review_status="APPROVED",readiness="APPROVED",functions=frozen_functions,native_images=variants,approval_scope="APPROVAL_SCOPE.json")
 jwrite("REVIEW.json",approved)
 freeze(W/"PB07_MATERIALS_REVIEW.json","provenance/PRESENTED_REVIEW.json")
 freeze(W/"REVIEW-PB07-MATERIALS.html","provenance/PRESENTED_REVIEW.html.txt")
 freeze(W/"PB07_MATERIALS_REVIEW.md","provenance/PRESENTED_SPEC.md")
 freeze(W/"PB07_WORK_PLAN.md","provenance/PB07_WORK_PLAN.md")
 freeze(REG,"provenance/APPROVALS_BEFORE_C29.md")
 for name in ["MODEL_VALIDATION.json","BROWSER_VALIDATION.json","FINAL_VALIDATION.json","CAPTURES.json","TDD_RED.json","TDD_RED.log","TDD_GREEN.log","TDD_KEYBOARD_RED.log","VISUAL_REVIEW.md","VISUAL_REVIEW.json"]:
  freeze(A/name,"provenance/"+name)
 jwrite("provenance/PRIOR_APPROVED.json",prior)
 for name in ["model.js","panel.js","panel.css"]:freeze(A/name,"provenance/"+name)
 spec=["# PB07-B02 — Materials đã duyệt C29","",APR+" / "+DECISION+" · "+DATE+" · Người dùng: “"+EVIDENCE+"”.","",
  "Thay PB07-B01 làm baseline active sau PB-GAP-01. Giữ nguyên 42 native đã trình,24 rule,12 nhóm dữ liệu,20 điểm manual và20 tình huống. PB07-custom kế thừa C20,23 delta mới/thay đổi được duyệt C29.","",
  "[Bản chốt so ảnh](REVIEW.html) · [Thử mẫu đã giữ](PB07-MATERIALS.html) · [Function map](FUNCTIONS.json) · [Phạm vi](APPROVAL_SCOPE.json)","",
  "## Giới hạn có hiệu lực",""]+["- "+x for x in d["open_items"]]+["",
  "Approval chốt thiết kế trong phạm vi vừa trình, không chứng nhận prototype-as-is, auth/storage/model/router/controller hoặc hardware. Các quy tắc đã duyệt giữ hiệu lực, không hỏi lại vì dependency chưa thực thi.","",
  "## Quy tắc đã duyệt",""]
 for f in frozen_functions:spec+=["### "+f["id"]+" — "+f["title"],"",f["target_rule"],"","Hủy/lỗi: "+f["cancel_or_failure"],"","Giới hạn: "+f["reviewed_limit"],""]
 write("SPEC.md","\n".join(spec))
 html=(W/"REVIEW-PB07-MATERIALS.html").read_text(encoding="utf-8")
 for src,rel in mapping.items():html=html.replace(src,rel)
 html=html.replace("assets/pb07-materials/","ui/")
 # Restore evidence links to provenance rather than native-image folder.
 for name in ["MODEL_VALIDATION.json","BROWSER_VALIDATION.json","CAPTURES.json","VISUAL_REVIEW.md"]:html=html.replace("ui/"+name,"provenance/"+name)
 html=html.replace('href="PB07_MATERIALS_REVIEW.md"','href="SPEC.md"').replace('href="PB07_MATERIALS_REVIEW.json"','href="REVIEW.json"')
 html=html.replace('href="PB07_WORK_PLAN.md"','href="provenance/PB07_WORK_PLAN.md"')
 html=html.replace('href="../INDEX.html"','href="../../../drafts/INDEX.html"').replace('href="../../approved/PB07/B01/SPEC.md"','href="../B01/SPEC.md"')
 html=html.replace('href="../../references/manuals/','href="../../../references/manuals/')
 html=html.replace("Delta thiết kế chưa duyệt.","Đã duyệt C29 / PB07-B02.").replace("PB07-B01/C20 vẫn là baseline active.","PB07-B02 thay PB07-B01 làm baseline active.")
 html=html.replace("Chỉ ba rule table/add/delete được thay đổi, Custom kế thừa C20. Các popup và policy mới được trình riêng.","Duyệt các delta đã trình, giữ route Custom C20 và mọi giới hạn nguồn/kỹ thuật.")
 html=html.replace("Delta chưa duyệt","Đã duyệt C29")
 html=html.replace("PB07-GAP01 · Delta chưa duyệt","PB07-B02 · Đã duyệt C29").replace("24 quy tắc và phạm vi cần duyệt","24 quy tắc đã duyệt đúng phạm vi")
 html=html.replace("PROPOSED_DELTA","APPROVED_C29").replace("INHERITED_C20","INHERITED_C20")
 html=html.replace("Các popup và policy mới được trình riêng.","Các popup và policy mới đã duyệt đúng phạm vi C29.")
 # Language switching in the frozen viewer uses the package's copies.
 html=html.replace("'../../approved/PB07/B01/layout-'","'sources/previous-'").replace("'ui/'+state+'-'","'ui/'+state+'-'")
 html=html.replace('href="sources/previous-vi.png"','href="sources/previous-vi.png"')
 write("REVIEW.html",html)
 manifest=dict(baseline_id=BASE,screen_id="PB07",date=DATE,supersedes="PB07-B01",
  approval=dict(layout="APPROVED",function_map="APPROVED",logical_data="APPROVED",decision=DECISION,evidence=EVIDENCE,scope=scope["scope"],destination_screen_layouts_approved=False,prototype_as_is_approved=False),
  functions=frozen_functions,function_inventory=ids,approved_function_ids=ids,unreviewed_function_ids=[],design_review_complete=True,
  full_manual_parity=False,implementation_verified=False,hardware_authorized=False,product_acceptance="60 NOT_RUN",
  sources=[dict(path=x["path"],sha256=x["sha256"].upper()) for x in d["sources"]],
  artifacts=[dict(path=f.relative_to(P).as_posix(),sha256=sha(f)) for f in sorted(P.rglob("*")) if f.is_file()])
 jwrite("BASELINE.json",manifest)
 assert all(sha(D/path)==hash for path,hash in prior.items())
 assert REG.read_text(encoding="utf-8")==text
 print(json.dumps(dict(status="STAGED",baseline=BASE,artifacts=len(manifest["artifacts"]),native=42,prior_files_unchanged=len(prior)),ensure_ascii=False))
def activate():
 text,match,reg=registry();entry=next(e for e in reg["screens"] if e["id"]=="PB07");manifest=read(P/"BASELINE.json")
 assert entry["baseline_id"]=="PB07-B01" and not any(x["decision"]==DECISION for x in reg["history"])
 check=read(A/"C29_PACKAGE_BROWSER.json");assert check["status"]=="PASS" and check["native_images"]==42
 assert all(sha(D/path)==hash for path,hash in read(P/"provenance/PRIOR_APPROVED.json").items())
 for item in manifest["artifacts"]:assert sha(P/item["path"])==item["sha256"]
 ids=manifest["function_inventory"];entry.update(baseline_id=BASE,baseline="approved/PB07/B02/BASELINE.json",manifest_sha256=sha(P/"BASELINE.json"),
  approved_function_ids=ids,unreviewed_function_ids=[],design_review_complete=True,full_manual_parity=False,scope=manifest["approval"]["scope"],open_items=read(P/"APPROVAL_SCOPE.json")["retained_limits"])
 reg["draft_reviews"]=[x for x in reg.get("draft_reviews",[]) if x["id"]!="PB07-GAP01"]
 reg["history"].append(dict(id=APR,decision=DECISION,screen="PB07",date=DATE,baseline_id=BASE,scope=manifest["approval"]["scope"],evidence=EVIDENCE));reg["updated"]=DATE
 new=text[:match.start(2)]+json.dumps(reg,ensure_ascii=False,indent=2)+text[match.end(2):]
 new=new.replace("| PB07 | Materials | APPROVED | APPROVED | PB07-B01 |","| PB07 | Materials | APPROVED | APPROVED | PB07-B02 |",1)
 note="## PB07 — Materials bổ sung đã duyệt C29, 10/11/2026\n\n- [PB07-B02](approved/PB07/B02/REVIEW.html) thay PB07-B01 làm active theo lời duyệt PB-GAP-01. Chốt 24 rule,12 nhóm dữ liệu,20 điểm manual,20 tình huống và42 native giữ nguyên byte.\n- PB07-table/add/delete và ML05–ML24 đã duyệt đúng bản trình, PB07-custom kế thừa C20. Full manual parity=false, auth/storage/model/router/hardware giữ các giới hạn trong SPEC. 60 acceptance sản phẩm NOT_RUN.\n- Task 01 DONE về thiết kế được duyệt, không là nghiệm thu sản phẩm. Người dùng giao bắt đầu PB-GAP-02 — PB07-CUSTOM, child vẫn PB07-CUSTOM-B01/C20 tới khi delta riêng được duyệt. Các package cũ giữ bất biến.\n\n"
 new=re.sub(r"## Bổ sung đang trình — PB07 / PB-GAP-01, 10/11/2026\n.*?(?=## Bản đang có hiệu lực)",note,new,count=1,flags=re.S)
 new=new.replace("Cập nhật 09/11/2026.","Cập nhật 10/11/2026.",1)
 anchor="## Thư mục và vai trò";new=new.replace(anchor,"## PB07 C29 và lịch sử\n\nC29 chọn PB07-B02, PB07-B01/C20 giữ lịch sử. Approval này không thay PB07-CUSTOM-B01 hoặc các setting/model liên quan.\n\n"+anchor,1)
 history_anchor="| APR-018 / C28 |"
 pos=new.find(history_anchor)
 if pos>=0:
  end=new.find("\n",pos);new=new[:end]+"\n| APR-019 / C29 | 10/11/2026 | Duyệt PB-GAP-01 Materials CRUD,24 rule/12 nhóm dữ liệu/20 điểm manual/42 native; chọn PB07-B02, giữ giới hạn và Custom C20 |"+new[end:]
 REG.write_text(new,encoding="utf-8")
 print(json.dumps(dict(status="ACTIVATED",baseline=BASE,decision=DECISION,functions=len(ids)),ensure_ascii=False))
if __name__=="__main__":
 if sys.argv[1:]==["--stage"]:stage()
 elif sys.argv[1:]==["--activate"]:activate()
 else:raise SystemExit("Use --stage once, then --activate after package verification")

