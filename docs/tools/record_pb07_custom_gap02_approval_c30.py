"""Freeze reviewed PB-GAP-02 for explicit C30 approval. Exclusive stage then checked activation."""
from pathlib import Path
import copy,hashlib,json,re,sys
R=Path(__file__).resolve().parents[2];D=R/"docs";W=D/"drafts/v0.1";A=W/"assets/pb07-custom";P=D/"approved/PB07-CUSTOM/B02";REG=D/"APPROVALS.md"
BASE="PB07-CUSTOM-B02";DEC="C30";APR="APR-020";DATE="2026-11-10"
EVIDENCE="duyệt,PB-GAP-02 — Material Custom..và tiếp tục task fix gap tiếp theo"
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
 s,m,reg=registry();e=next(x for x in reg["screens"] if x["id"]=="PB07-CUSTOM")
 assert e["baseline_id"]=="PB07-CUSTOM-B01" and not P.exists()
 assert not any(x["decision"]==DEC or x["id"]==APR for x in reg["history"])
 d=read(W/"PB07_CUSTOM_REVIEW.json");v=read(A/"FINAL_VALIDATION.json")
 assert d["readiness"]=="REVIEW_READY" and d["review_status"]=="NOT_REVIEWED" and v["status"]=="PASS"
 for name in ["PB07_CUSTOM_REVIEW.json","REVIEW-PB07-CUSTOM.html"]:
  assert sha(W/name)==v["evidence_hashes"][(W/name).relative_to(R).as_posix()].upper()
 for im in d["native_images"]:assert sha(W/im["path"])==im["sha256"].upper()
 for x in d["sources"]:assert sha(D/x["path"])==x["sha256"].upper()
 prior={p.relative_to(D).as_posix():sha(p) for p in (D/"approved").rglob("*") if p.is_file()};assert len(prior)==1144
 P.mkdir(parents=True)
 ids=[x["id"] for x in d["functions"]]
 scope=dict(baseline_id=BASE,screen_id="PB07-CUSTOM",decision=DEC,decision_id=APR,date=DATE,user_statement=EVIDENCE,supersedes="PB07-CUSTOM-B01",
  scope="Entire presented PB-GAP-02 Material Custom design dossier:28 rules,14 data groups,22 manual points,24 scenarios and50 unchanged native images; stated proposals/adaptations and retained limits accepted",
  approved_function_ids=ids,changed_existing_ids=d["changed_existing_ids"],new_function_ids=d["new_function_ids"],
  reviewed_dossier_sha256=sha(W/"PB07_CUSTOM_REVIEW.json"),reviewed_html_sha256=sha(W/"REVIEW-PB07-CUSTOM.html"),
  retained_limits=d["open_items"],full_manual_parity=False,implementation_verified=False,hardware_authorized=False,product_acceptance="60 NOT_RUN")
 jwrite("APPROVAL_SCOPE.json",scope)
 funcs=[]
 for f in d["functions"]:
  item=copy.deepcopy(f);item.update(reviewed_contract=copy.deepcopy(f),decision="APPROVED_PRESENTED_SCOPE_C30",status="APPROVED",implementation_gate="DESIGN_ONLY_DEPENDENCIES_REMAIN",prototype_current_behavior_is_approved=False);funcs.append(item)
 jwrite("FUNCTIONS.json",dict(screen_id="PB07-CUSTOM",baseline_id=BASE,decision=DEC,approved_function_ids=ids,unreviewed_function_ids=[],functions=funcs,implementation_verified=False))
 jwrite("DATA_SOURCES.json",dict(status="APPROVED_LOGICAL_MEANINGS_C30",fields=d["data"],mapping_verified=False,calculation_verified=False))
 jwrite("MANUAL_AUDIT.json",dict(status="APPROVED_WITH_RECORDED_LIMITS_C30",items=d["manual_audit"],full_manual_parity=False))
 jwrite("ACCEPTANCE.json",dict(status="APPROVED_DESIGN_CRITERIA_C30",criteria=d["scenarios"],product_acceptance="60 NOT_RUN"))
 variants=[]
 for im in d["native_images"]:
  rel="ui/"+Path(im["path"]).name;freeze(W/im["path"],rel);variants.append({**im,"path":rel,"sha256":im["sha256"].upper()})
 jwrite("UI_VARIANTS.json",variants)
 approved=copy.deepcopy(d);approved.update(baseline_id=BASE,decision=DEC,review_status="APPROVED",readiness="APPROVED",functions=funcs,native_images=variants,approval_scope="APPROVAL_SCOPE.json")
 jwrite("REVIEW.json",approved)
 for n in ["model.js","panel.js","panel.css","materials-base.js","materials-base.css"]:freeze(A/n,"assets/pb07-custom/"+n)
 app=(W/"PB07-CUSTOM.html").read_text(encoding="utf-8").replace('href="REVIEW-PB07-CUSTOM.html"','href="REVIEW.html"')
 write("PB07-CUSTOM.html",app)
 mapping={
 "../../ui-reference/assets/embedded/R01/xref-00105.png":"sources/custom-oem.png",
 "../../ui-reference/assets/pages/R01/pdf-016.png":"sources/pdf-016.png",
 "../../ui-reference/assets/pages/R01/pdf-033.png":"sources/pdf-033.png",
 "../../ui-reference/assets/pages/R01/pdf-064.png":"sources/pdf-064.png",
 "../../approved/PB07-CUSTOM/B01/layout-vi.png":"sources/previous-vi.png",
 "../../approved/PB07-CUSTOM/B01/layout-en.png":"sources/previous-en.png"}
 for src,rel in mapping.items():freeze((W/src).resolve(),rel)
 for src,rel in [("PB07_CUSTOM_REVIEW.json","PRESENTED_REVIEW.json"),("REVIEW-PB07-CUSTOM.html","PRESENTED_REVIEW.html.txt"),("PB07_CUSTOM_REVIEW.md","PRESENTED_SPEC.md"),("PB07_CUSTOM_WORK_PLAN.md","PB07_CUSTOM_WORK_PLAN.md")]:freeze(W/src,"provenance/"+rel)
 for n in ["MODEL_VALIDATION.json","BROWSER_VALIDATION.json","FINAL_VALIDATION.json","NATIVE_VALIDATION.json","CAPTURES.json","TDD_RED.json","TDD_RED.log","TDD_GREEN.log","DEFAULT_GUARD_RED.log","VISUAL_REVIEW.md","VISUAL_REVIEW.json"]:freeze(A/n,"provenance/"+n)
 for n in ["model.js","panel.js","panel.css"]:freeze(A/n,"provenance/"+n)
 freeze(REG,"provenance/APPROVALS_BEFORE_C30.md");jwrite("provenance/PRIOR_APPROVED.json",prior)
 spec=["# PB07-CUSTOM-B02 — Material Custom đã duyệt C30","",APR+" / "+DEC+" · "+DATE+" · Người dùng: “"+EVIDENCE+"”.","",
  "Thay child B01/C20 sau PB-GAP-02. Chốt28 rule,14 nhóm dữ liệu,22 điểm manual,24 tình huống và50 native nguyên byte. Parent PB07-B02/C29 và mọi package cũ giữ nguyên.",
  "","[So ảnh đã chốt](REVIEW.html) · [Thử mẫu RAM](PB07-CUSTOM.html) · [Scope](APPROVAL_SCOPE.json) · [Function map](FUNCTIONS.json)","",
  "## Giới hạn có hiệu lực",""]+["- "+x for x in d["open_items"]]+["","Đây là duyệt thiết kế đúng phạm vi, không chứng nhận prototype-as-is hoặc engine/auth/storage/controller/hardware. Default/own, editor và Save policy là target rules đã duyệt; chưa xác minh tương đương OEM. Các dependency chưa thực thi không làm mất authorization thiết kế.","","## Quy tắc đã duyệt",""]
 for f in funcs:spec+=["### "+f["id"]+" — "+f["title"],"",f["target_rule"],"","Hủy/lỗi: "+f["cancel_or_failure"],"","Giới hạn: "+f["reviewed_limit"],""]
 write("SPEC.md","\n".join(spec))
 html=(W/"REVIEW-PB07-CUSTOM.html").read_text(encoding="utf-8")
 for src,rel in mapping.items():html=html.replace(src,rel)
 html=html.replace("assets/pb07-custom/","ui/")
 for n in ["MODEL_VALIDATION.json","BROWSER_VALIDATION.json","CAPTURES.json","VISUAL_REVIEW.md"]:html=html.replace("ui/"+n,"provenance/"+n)
 html=html.replace("PB07_CUSTOM_REVIEW.md","SPEC.md").replace("PB07_CUSTOM_REVIEW.json","REVIEW.json").replace("PB07_CUSTOM_WORK_PLAN.md","provenance/PB07_CUSTOM_WORK_PLAN.md")
 html=html.replace("../../approved/PB07-CUSTOM/B01/SPEC.md","../B01/SPEC.md").replace("../../approved/PB07/B02/REVIEW.html","../../PB07/B02/REVIEW.html").replace('href="../INDEX.html"','href="../../../drafts/INDEX.html"')
 html=html.replace("'../../approved/PB07-CUSTOM/B01/layout-'","'sources/previous-'")
 html=html.replace("<strong>Delta chưa duyệt.</strong> Child vẫn PB07-CUSTOM-B01/C20.","<strong>Đã duyệt C30 / PB07-CUSTOM-B02.</strong> Thay child B01/C20.")
 html=html.replace("được trình riêng, không tự áp bù lên part.","đã duyệt đúng phạm vi, không tự áp bù lên part.").replace("Gap02 · delta chưa duyệt","Gap02 · đã duyệt C30")
 html=html.replace("Không có phê duyệt mới cho Custom hoặc quyền ghi phần cứng trong hồ sơ này. Bản chốt C20/C29 giữ hiệu lực trong scope riêng.","C30 duyệt delta Custom đã trình. Parent C29 giữ hiệu lực riêng; không có quyền ghi phần cứng.")
 write("REVIEW.html",html)
 manifest=dict(baseline_id=BASE,screen_id="PB07-CUSTOM",date=DATE,supersedes="PB07-CUSTOM-B01",
  approval=dict(layout="APPROVED",function_map="APPROVED",logical_data="APPROVED",decision=DEC,evidence=EVIDENCE,scope=scope["scope"],destination_screen_layouts_approved=False,prototype_as_is_approved=False),
  functions=funcs,function_inventory=ids,approved_function_ids=ids,unreviewed_function_ids=[],design_review_complete=True,full_manual_parity=False,implementation_verified=False,hardware_authorized=False,product_acceptance="60 NOT_RUN",
  sources=[dict(path=x["path"],sha256=x["sha256"].upper()) for x in d["sources"]],artifacts=[dict(path=f.relative_to(P).as_posix(),sha256=sha(f)) for f in sorted(P.rglob("*")) if f.is_file()])
 jwrite("BASELINE.json",manifest)
 assert all(sha(D/path)==hash for path,hash in prior.items()) and REG.read_text(encoding="utf-8")==s
 print(json.dumps(dict(status="STAGED",baseline=BASE,artifacts=len(manifest["artifacts"]),native=50,prior_files_unchanged=len(prior))))
def activate():
 s,m,reg=registry();e=next(x for x in reg["screens"] if x["id"]=="PB07-CUSTOM");b=read(P/"BASELINE.json")
 assert e["baseline_id"]=="PB07-CUSTOM-B01" and not any(x["decision"]==DEC for x in reg["history"])
 check=read(A/"C30_PACKAGE_BROWSER.json");assert check["status"]=="PASS" and check["native_images"]==50
 assert all(sha(D/path)==hash for path,hash in read(P/"provenance/PRIOR_APPROVED.json").items())
 for x in b["artifacts"]:assert sha(P/x["path"])==x["sha256"]
 e.update(baseline_id=BASE,baseline="approved/PB07-CUSTOM/B02/BASELINE.json",manifest_sha256=sha(P/"BASELINE.json"),scope=b["approval"]["scope"],approved_function_ids=b["function_inventory"],unreviewed_function_ids=[],open_items=read(P/"APPROVAL_SCOPE.json")["retained_limits"],design_review_complete=True,full_manual_parity=False)
 reg["draft_reviews"]=[x for x in reg["draft_reviews"] if x["id"]!="PB07-CUSTOM-GAP02"]
 reg["history"].append(dict(id=APR,decision=DEC,screen="PB07-CUSTOM",date=DATE,baseline_id=BASE,scope=b["approval"]["scope"],evidence=EVIDENCE));reg["updated"]=DATE
 s=s[:m.start(2)]+json.dumps(reg,ensure_ascii=False,indent=2)+s[m.end(2):]
 s=s.replace("| PB07-CUSTOM | Materials / Custom configuration | APPROVED | APPROVED | PB07-CUSTOM-B01 |","| PB07-CUSTOM | Materials / Custom configuration | APPROVED | APPROVED | PB07-CUSTOM-B02 |",1)
 note="## PB07-CUSTOM — Material Custom đã duyệt C30, 10/11/2026\n\n- [PB07-CUSTOM-B02](approved/PB07-CUSTOM/B02/REVIEW.html) thay child B01/C20 theo lời duyệt PB-GAP-02. Chốt28 rule,14 nhóm dữ liệu,22 điểm audit,24 tình huống và50 native nguyên byte.\n- Chốt các target proposals Default/own/editor/Save/revision trong hồ sơ. Full manual parity=false; factor unit/model, engine/auth/storage/router và hardware giữ giới hạn. 60 acceptance sản phẩm NOT_RUN.\n- Task02 DONE về thiết kế; user giao tiếp PB-GAP-03 — dữ liệu/thao tác chày. Parent PB07-B02/C29 và mọi package trước giữ nguyên.\n\n"
 s=re.sub(r"## Delta đang trình — PB-GAP-02 / PB07-CUSTOM, 10/11/2026\n.*?(?=## Bản đang có hiệu lực)",note,s,count=1,flags=re.S)
 pos=s.find("| APR-019 / C29 |")
 if pos>=0:
  end=s.find("\n",pos);s=s[:end]+"\n| APR-020 / C30 | 10/11/2026 | Duyệt PB-GAP-02 Material Custom,28 rule/14 nhóm dữ liệu/22 điểm manual/50 native; chọn PB07-CUSTOM-B02, giữ parent C29 và giới hạn |"+s[end:]
 REG.write_text(s,encoding="utf-8");print(json.dumps(dict(status="ACTIVATED",baseline=BASE,decision=DEC,functions=28)))
if __name__=="__main__":
 if sys.argv[1:]==["--stage"]:stage()
 elif sys.argv[1:]==["--activate"]:activate()
 else:raise SystemExit("Use --stage once, then --activate after package verification")
