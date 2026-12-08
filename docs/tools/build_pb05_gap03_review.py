"""Build PB-GAP-03 dossier and direct source/C23/native comparison. Approved files read-only."""
from pathlib import Path
from html import escape
from PIL import Image,ImageDraw
import ast,copy,hashlib,json,re
R=Path(__file__).resolve().parents[2];D=R/"docs";W=D/"drafts/v0.1";A=W/"assets/pb05-gap03"
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
h=lambda x:escape(str(x),quote=True)
read=lambda p:json.loads(p.read_text(encoding="utf-8"))
reg=json.loads(re.search(r"<!-- APPROVAL_REGISTRY -->\s*\x60{3}json\s*(.*?)\x60{3}",(D/"APPROVALS.md").read_text(encoding="utf-8"),re.S)[1])
assert next(x for x in reg["screens"] if x["id"]=="PB05")["baseline_id"]=="PB05-B02","Scope frozen; author next delta separately"
caps=read(A/"CAPTURES.json");assert len(caps["images"])==66
for im in caps["images"]:assert sha(A/im["path"])==im["sha256"] and Image.open(A/im["path"]).size==(1280,800)
old=read(D/"approved/PB05/B02/FUNCTIONS.json")["functions"]
changed={
"PC06":("H1/H2 và punch reference","H1 Shoulder/H2 Head là metadata mm độc lập, nhập dương hoặc để trống. Punch reference chọn H1/H2/chưa biết là target policy; chọn mốc không tự tạo chiều cao. H nominal H120 giữ riêng, không suy datum/Y.","R01 PDF38–39 / X00401; target-proposal"),
"PC08":("Basic/More và bộ đệm chung","Basic/More giữ cùng candidate/buffer. More nhập XS/X/type; raw L1–L13 chỉ có schema ví dụ gooseneck, không render contour hay tự lưu.","R01 PDF38–39 / X00402"),
"PC09":("Loại Straight/Normal/Gooseneck","Cho chọn ba loại dưới dạng metadata. Không tự phân loại BIU-013. Giữ riêng cache raw gooseneck khi đổi type; Straight/Normal chưa có editor L vì thiếu schema.","R01 PDF39/45; target-proposal"),
"PC11":("Tải giới hạn nguồn ton/m","Cho nhập metadata tải dương hoặc chưa biết, giữ đúng nhãn đơn vị nguồn ton/m. Chưa xác minh provenance/load mapping, không đổi sang lực tính hoặc xác nhận đủ tải/an toàn.","R01 PDF39 / X00401"),
"PC13":("Safety XS","Cho nhập khoảng cách XS mm không âm hoặc chưa biết. Không điền0 mặc định và không dùng giá trị này làm liên động/collision clearance đã xác minh.","R01 PDF39"),
"PC14":("X correction của tool","Cho nhập metadata X correction có dấu, mm hoặc chưa biết. Giữ riêng với bend correction/actual X; chưa chốt dấu/datum/mapping nên không cộng vào target X.","R01 PDF39; target data-only"),
"PC15":("Quyền Operator/Setup","Operator được Load và Replace trong phạm vi profile mẫu được nêu rõ. Setup mẫu mới Edit/Save/Save as/Delete. Recheck quyền lúc ghi; toolbar không là auth thật, trạng thái dừng/schema/index chỉ fixture.","R01 PDF39"),
"PC17":("Validation và dữ liệu thiếu","Metadata dùng finite decimal dot/comma, blank=null. 0<alpha<180; radius/XS>=0; H nominal/H1/H2/load>0 khi có. X correction và raw L cho signed/0/null; không áp miền dương cho L7/L9. Save giữ được cấu hình thiếu dữ liệu, không trở thành compute-ready.","R01 PDF38–39; target domain policy"),
"PC30":("Replace by + bốn filter","Mở filter Angle/Punch/Die/Length, Punch mặc định candidate nguồn; điều kiện AND và exact Length là target policies. Xem trước từng profile/bend và source/target revision. Chỉ phạm vi chỉ mục mẫu P1/P2/P3 đã nạp, không khẳng định mọi file lưu. Confirm thay snapshot các bend liệt kê nguyên tử; giữ tool nguồn/library, nominal và bù; affected results stale/Ready=false.","R01 PDF40 / Replace by; target transaction policy")}
functions=[]
for f in old:
 x=copy.deepcopy(f);x["inherited_from"]="PB05-B02/C23";x["source"]=x.get("source",x.get("reviewed_contract",{}).get("source_confirms","C23"))
 x["reviewed_limit"]=x.get("open_dependency",x.get("reviewed_contract",{}).get("open_dependency","C23 retained limits"))
 x["cancel_or_failure"]=x.get("cancel_or_failure",x.get("reviewed_contract",{}).get("cancel_or_failure","Hủy không ghi. Lỗi giữ buffer và snapshot."))
 if x["id"] in changed:
  title,rule,source=changed[x["id"]];x.update(title=title,target_rule=rule,source=source,status="TASK_SCOPE_APPROVED_PENDING_FREEZE",delta_kind="CHANGED_C23",reviewed_limit="Metadata/transaction RAM; OEM parity, datum/load/geometry/auth/storage/hardware chưa xác minh.")
 else:x["delta_kind"]="INHERITED_C23"
 functions.append(x)
new=[
("PC35","Raw L và schema theo loại","L1–L13 giữ raw signed/0/null trong cache gooseneck theo ví dụ X00402, thứ tự cột L1–L7/L8–L13. Không suy contour, quan hệ kích thước hoặc schema cho loại khác.","X00402 / target-proposal"),
("PC36","Mốc chiều cao và trạng thái unknown","Reference H1/H2 không lấp chiều cao thiếu. H1/H2/H nominal/provenance/datum mapping là dữ liệu riêng; mechanical applicability giữ chưa xác minh.","R01 PDF38–39"),
("PC37","Save/overwrite và history","Recheck source revision, quyền/stopped mẫu và target revision nếu overwrite; ghi một record revision hoặc không ghi gì. RAM history giữ before/after đầy đủ. Save as tên mới có ID mới; không cập nhật snapshot profile.","C23 PC18/19/21 + target revision policy"),
("PC38","Tên và identity","Tên 1–80 ký tự NFC không control chars, trim và so trùng không phân biệt hoa thường; ID bền vững tách display name. 80 là giới hạn mẫu, không là capacity OEM.","C23 PC20 + target-proposal"),
("PC39","Caller, Use và last-used","Candidate browse/Load/Back không đổi part/last-used. Use xác nhận một bend với caller ID/revision và tool revision; thay đổi caller không được retarget. Last-used chỉ cập nhật sau Use thành công trong RAM.","C23 PC01–04; target guarded context"),
("PC40","Bộ lọc và phạm vi Replace","Filter là dữ liệu metadata exact Angle/Length, Punch ID, Die ID và AND. Cần ít nhất một điều kiện; đích khác nguồn và tồn tại. Preview0 match không ghi; liệt kê cả scope đã kiểm kê và các bend matched.","R01 PDF40 + target filter semantics"),
("PC41","Preview/commit Replace nguyên tử","Giữ ticket nội bộ và recheck index complete/revision, tool revisions, profile revisions/schema/stopped. Ticket bị sửa, stale hoặc ghi lỗi không được đổi một phần; retry ticket còn hợp lệ. Không xóa tool nguồn.","Target transaction policy"),
("PC42","Gate tính toán/phần cứng","Schema/profile/stopped và reference index đều là fixture, không readback hoặc auth thật. Mọi Use/Replace giữ Ready=false; không Y/force/collision/XS/X calculation hoặc machine command.","C23 PC33/34 + current constraints"),
("PC43","Delete và index","Preview hiển thị refs/unknown, recheck revision/index/quyền/stopped trước xóa. Có refs hoặc index chưa đủ thì chặn. Lỗi ghi giữ record/snapshots; retry không xóa chương trình.","C23 PC25–27 + target recheck policy"),
("PC44","Rời buffer và hủy","Back/browse/Load/Replace/Delete xử lý Save/Bỏ/Hủy khi bẩn; Cancel giữ context/buffer. Save thất bại không được tiếp tục navigation. Popup Confirm chỉ sửa buffer, Escape/Hủy không ghi.","C23 PC22 + target data-only editor")]
for fid,title,rule,source in new:functions.append(dict(id=fid,title=title,target_rule=rule,source=source,cancel_or_failure="Hủy không ghi. Lỗi/stale giữ dữ liệu lưu và context; phải xem lại revision khi conflict.",reviewed_limit="Bản mẫu RAM, product acceptance NOT_RUN; không chứng minh ứng dụng hoặc hardware.",delta_kind="NEW_GAP03"))
data_specs=[
("PGD01","Tool identity / name","ID bền vững, tên/revision/source tách nhau.","Library RAM / C23","text / integer","Setup Save/Save as","NFC/trim/duplicate;80 là fixture policy."),
("PGD02","H nominal","Chiều cao danh nghĩa từ reference H120, không gán H1/H2.","AIR_BENDING_3MM_REFERENCE / C23","mm","Setup buffer","positive/null; không suy datum."),
("PGD03","H2 Head","Chiều cao Head nguồn, dữ liệu nhập chưa xác minh.","R01 PDF39/X00401","mm","Setup buffer","positive/null, độc lập H1."),
("PGD04","H1 Shoulder","Chiều cao Shoulder nguồn, dữ liệu nhập chưa xác minh.","R01 PDF39/X00401","mm","Setup buffer","positive/null, không lấy H120."),
("PGD05","Punch reference","H1/H2/unknown là target choice.","X00401 / target policy","enum","Setup buffer","Chọn mốc không điền chiều cao hoặc xác minh mounting."),
("PGD06","Angle / radius","Góc/bán kính đầu chày, tách góc bend.","C23 / R01 PDF39","° / mm","Setup buffer","0<angle<180;radius>=0/null."),
("PGD07","Load","Giới hạn tải theo nhãn nguồn.","R01 PDF39","ton/m source","Setup raw metadata","positive/null; loadVerified=false; không conversion hoặc force safety."),
("PGD08","Type / orientation","Straight/Normal/Gooseneck; hướng normal/inverted/unknown.","R01 PDF39/45","enum","Setup buffer","Không suy BIU type/contour/capability."),
("PGD09","Raw L1–L13","Ký hiệu kích thước theo ví dụ gooseneck, giữ cache riêng.","X00402","raw mm","Setup khi gooseneck","finite signed/0/null; chưa reconstruct contour."),
("PGD10","Safety XS","Khoảng cách tool–cữ theo X nguồn.","R01 PDF39","mm","Setup metadata",">=0/null; không là interlock đã xác minh."),
("PGD11","Tool X correction","Metadata bù lệch alignment tool.","R01 PDF39","signed mm","Setup buffer","finite/null; không cộng vào target X/PB08."),
("PGD12","Candidate / buffer / snapshot","Ba lớp ownership độc lập.","C23 PC01–04/16/18","record","Browse / edit / Use","Save library không đổi profile snapshots."),
("PGD13","Profile/bend/caller","Stable IDs/revisions; current P1/B2 và hai profile mẫu khác.","Target fixture","ID / integer","Use / Replace","Guard revision trước commit; không coi P1–P3 là mọi file."),
("PGD14","Replace filters / ticket","AND Punch/Angle/Die/Length exact; scope/matches/version pins.","R01 PDF40 + target","metadata keys","Operator Preview/Confirm","Ít nhất1filter, target khác/source valid; zero không ghi."),
("PGD15","Reference index","Known/unknown/revision và scope liệt kê.","Target fixture","state / integer","Read/recheck","Không đủ thì chặn Replace/Delete; không scan filesystem."),
("PGD16","History / atomicity","Before/after Save/Delete/Use/Replace trong RAM.","Target transaction","events","Commit","Write failure không đổi profile/library một phần; chưa durable storage."),
("PGD17","Role/stopped/schema","Operator/Setup và gate mẫu.","R01 PDF39 + target","state","Reviewer controls","Không auth/motion/status thật."),
("PGD18","Calculation state","dirty/stale/Ready=false, nominal/bù giữ nguyên.","C23 PC04/34","state","Use/Replace matched bends","computeReady=false; không output tính hoặc hardware.")]
data=[dict(id=i,title=t,meaning=m,source=s,units=u,write=w,validity=v) for i,t,m,s,u,w,v in data_specs]
topics=[
("H2 Head / H1 Shoulder","R01 PDF39","manual-text","Editor mm độc lập, blank unknown","Mounting/datum máy đích chưa xác minh."),
("H nominal H120","C23 / reference BIU-013","user-approved","Giữ riêng H nominal","Không suy H1/H2 từ H120."),
("Punch reference","X00401","image-observation + target-proposal","H1/H2/unknown metadata","Nguồn chỉ ví dụH1; enum/policy và mechanical mapping là proposal."),
("Ton/m","R01 PDF39/X00401","manual-text","Raw positive/null theo nhãn nguồn","75 không là tải BIU hoặc máy; chưa force-unit binding."),
("Type","R01 PDF39/45","manual-text","Ba enum và cache riêng","Không tự dựng contour theo type."),
("Signed L","X00402","image-observation","L7/L9 có thể âm, raw signed","Các số nguồn không là calibration fixture."),
("L schema","R01 PDF39/X00402","target-proposal","Chỉ gooseneck example metadata","Straight/Normal L schema chưa có."),
("Safety XS","R01 PDF39","manual-text","Metadata khoảng cách mm","Không collision/interlock đã xác minh."),
("X correction","R01 PDF39","manual-text + target-proposal","Metadata signed mm riêng","Dấu/datum/quan hệ PB08 chưa đủ để áp dụng."),
("Operator Replace","R01 PDF39","manual-text","Operator Load/Replace được mở","Auth thật chưa có."),
("Setup edits","R01 PDF39","manual-text","Setup sửa/lưu/xóa, recheck","Level2 chỉ là role fixture."),
("Save","R01 PDF40 / C23","manual-text + user-approved","Revision library / history","Storage atomic transaction thật chưa có."),
("Save as / naming","R01 PDF40/45","manual-text + target-proposal","New ID/Unicode/overwrite guard","80 chars/naming policy là target."),
("Browse / Use","R01 PDF38 / C23","user-approved adaptation","Explicit Use khác browse-return OEM","Không suy source có confirm một bend."),
("Caller / last-used","R01 PDF39 / C23","manual-text + target-proposal","ID/revision guard và RAM last-used","App router/persistence chưa tích hợp."),
("Four filters","R01 PDF40","manual-text","Angle/Punch/Die/Length","AND/exact Length là target policies."),
("Replace scope","R01 PDF40","source gap + target-proposal","P1/P2/P3 listed / matched bends","All profiles nguồn không chứng minh mọi file đã lưu."),
("Index completeness","C23 / target","target-proposal","Unknown chặn commit","Chưa project-wide scan/storage."),
("Stale preview","C23 / target","target-proposal","Check source/target/index/profile revision","Chưa concurrent backend transaction."),
("Rollback/retry","C23 / target","target-proposal","Atomic RAM update hoặc không ghi","Không chứng nhận durability/transport."),
("Delete refs","R01 PDF40 / C23","user-approved target","Reference preview/recheck","Không xóa profile theo tool."),
("DXF / Transfer","R01 PDF39/41","manual-text deferred","Giữ link task11","Chưa parser/entity/closed-contour check."),
("Naming vs geometry","R01 PDF45","manual-text","Gợi ý tên không buộc geometry/type","Không parse tên thành contour hoặc capability."),
("Bottoming / calculation","R01 PDF39 / constraints","deferred + target limit","Bottoming task40, computeReady=false","Air-only; engine/mapping/hardware giữ riêng.")]
audit=[dict(id="PGA"+str(i+1).zfill(2),topic=t,source=s,classification=c,covered=cov,remaining=r) for i,(t,s,c,cov,r) in enumerate(topics)]
expect={
"basic":"Giữ layout Basic C23, H1/H2/reference/load unknown không lấy H120.",
"more":"More source-like: XS/X/type và hai cột L1–L7/L8–L13, raw data only.",
"field-h1":"Confirm chỉ đổi buffer H1, Save library không đổi part snapshot.",
"field-raw-l":"Cho số âm raw L7, không dựng contour/solver.",
"replace-filter":"Operator chọn4filter AND, Punch mặc định nguồn; exact Length là target.",
"replace-preview":"Liệt kê scope3profile và từng bend matched trước Confirm.",
"replace-zero":"0match khóaConfirm, không ghi.",
"replace-unknown":"Index chưa đủ chặnPreview/commit.",
"replace-stale":"Index/tool/profile đổi chặnConfirm.",
"replace-error":"Ghi lỗi không cập nhật một phần, retry được khi pins còn hợp lệ.",
"replace-done":"Chỉ matched bends đổi snapshot, source library/nominal/bù giữ nguyên, stale/Ready=false.",
"use-stale":"Caller thay đổi không được áp sang bend/context khác.",
"operator-revoked":"Khóa ghi, Discard/Back vẫn dùng được.",
"delete-blocked":"Có refs/unknown không xóa.",
"delete-free":"Xóa record unreferenced không đổi profile snapshots."}
states=[]
for im in caps["images"]:
 if im["profile"]=="dual" and im["lang"]=="vi":states.append(dict(id=im["state"],acceptance_id="PGT"+str(len(states)+1).zfill(2),title=im["state"],expected=expect.get(im["state"],"Thử đúng trạng thái "+im["state"]+", giữ buffer/candidate/snapshot riêng; hủy/lỗi không ghi ngoài phạm vi, missing/null giữ unknown."),product_acceptance="NOT_RUN"))
sources=[("R01","references/manuals/cybtouch-v16.pdf","manual",None,None)]
for n in [38,39,40,41,45]:sources.append(("R01-P"+str(n),"ui-reference/assets/pages/R01/pdf-"+str(n).zfill(3)+".png","full_page",n,{38:"39/97",39:"40/97",40:"41/97",41:"42/97",45:"46/97"}[n]))
for n in ["00401","00402","00433"]:sources.append(("R01-X"+n,"ui-reference/assets/embedded/R01/xref-"+n+".png","native_source",38 if n in ["00401","00402"] else 39,None))
for name in ["basic-vi.png","basic-en.png","more-vi.png","more-en.png"]:sources.append(("C23-"+name,"approved/PB05/B02/"+name,"active_ui",None,None))
sources+=[("C23","approved/PB05/B02/BASELINE.json","active_baseline",None,None),("REFERENCE","references/data/AIR_BENDING_3MM_REFERENCE.json","nominal_reference",None,None)]
limits=[
"H1/H2/reference chỉ là metadata nhập. H120 không thành datum; chưa cơ khí/mounting/solver/Y.",
"Tải ton/m chỉ giữ nhãn/giá trị nguồn chưa xác minh; không lực tính, conversion hoặc xác nhận an toàn.",
"XS/X correction là data-only, chưa dấu/datum/mapping/va chạm/liên động thật.",
"Raw L1–L13 chỉ schema ví dụ gooseneck, chưa contour hoặc schema Straight/Normal.",
"Default naming, AND/exact Length, cache/transaction/last-used và popup là target policies, chưa chứng minh full OEM parity.",
"Replace chỉ3profile mẫu đã nạp; không quét mọi file lưu. Auth/storage/index/concurrency/stopped/schema thật chưa có.",
"Parent Numerical/Corrections giữ context subset, chưa app router/calc/invalidation tích hợp.",
"Import/Transfer/File Management/DXF thuộc task11; bottoming/công nghệ đặc biệt task40. Không tự bật nhánh đã để sau.",
"Full manual parity=false,60 acceptance sản phẩm NOT_RUN,computeReady=false,không hardware."]
d=dict(schema_version=1,screen_id="PB05",task_id="PB-GAP-03",draft_id="PB05-GAP03",date="2026-11-10",based_on="PB05-B02",active_decision="C23",review_status="APPROVAL_RECEIVED",readiness="REVIEW_READY",user_statement="duyệt PB05 PP-GAP-03 và tiến hành fix gap tiếp theo",approval_timing="User approved task03 scope while final verification/dossier was in progress. New native captures document the completed authorized scope; do not claim user had inspected each final image.",full_manual_parity=False,product_implementation=False,persistence_implemented=False,hardware_requests_implemented=False,native_size=[1280,800],
 changed_existing_ids=list(changed),inherited_function_ids=[f["id"] for f in functions if f["delta_kind"]=="INHERITED_C23"],new_function_ids=[x[0] for x in new],functions=functions,data=data,manual_audit=audit,inherited_manual_audit="approved/PB05/B02/MANUAL_AUDIT.json",scenarios=states,open_items=limits,sources=[dict(id=i,path=p,role=r,pdf_page=n,printed_label=l,sha256=sha(D/p)) for i,p,r,n,l in sources],native_images=[{**im,"path":"assets/pb05-gap03/"+im["path"]} for im in caps["images"]],validation=dict(model="assets/pb05-gap03/MODEL_VALIDATION.json",browser="assets/pb05-gap03/BROWSER_VALIDATION.json",product_acceptance="60 NOT_RUN"))
(W/"PB05_PUNCHES_REVIEW.json").write_text(json.dumps(d,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
md=["# PB05 — PB-GAP-03","",d["approval_timing"],"","User: “"+d["user_statement"]+"”. Active vẫn PB05-B02/C23 trước đóng gói.44rule,18data,24audit,32case,66native.","","[So ba bản](REVIEW-PB05-PUNCHES.html) · [Thử thao tác](PB05-PUNCHES.html)","","## Function map",""]
for f in functions:md+=["### "+f["id"]+" — "+f["title"],"",f["target_rule"],"","Scope: "+f["delta_kind"]+". Hủy/lỗi: "+f["cancel_or_failure"],""]
md+=["## Giới hạn",""]+["- "+x for x in limits]
(W/"PB05_PUNCHES_REVIEW.md").write_text("\n".join(md)+"\n",encoding="utf-8")
(W/"PB05_DATA_SOURCES.md").write_text("# PB-GAP-03 — nguồn/ý nghĩa dữ liệu\n\n| ID / nhóm | Nghĩa / nguồn | Unit / ghi | Hợp lệ / giới hạn |\n| --- | --- | --- | --- |\n"+"\n".join("| "+x["id"]+" / "+x["title"]+" | "+x["meaning"]+" / "+x["source"]+" | "+x["units"]+" / "+x["write"]+" | "+x["validity"]+" |" for x in data)+"\n",encoding="utf-8")
(W/"PB05_MANUAL_AUDIT.json").write_text(json.dumps(dict(task_id=d["task_id"],items=audit,inherited_c23=d["inherited_manual_audit"],full_manual_parity=False),ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
(W/"PB05_MANUAL_AUDIT.md").write_text("# PB-GAP-03 — audit bổ sung\n\n24điểm targeted;40điểm C23 giữ trong package cũ. Full manual parity=false.\n\n"+"\n\n".join("## "+x["id"]+" — "+x["topic"]+"\n\n"+x["source"]+" / "+x["classification"]+"\n\nĐã có: "+x["covered"]+"\n\nCòn thiếu: "+x["remaining"] for x in audit)+"\n",encoding="utf-8")
for start in range(0,len(caps["images"]),6):
 sheet=Image.new("RGB",(1280,596),"#edf3f1");draw=ImageDraw.Draw(sheet)
 for i,im in enumerate(caps["images"][start:start+6]):
  pic=Image.open(A/im["path"]).convert("RGB");pic.thumbnail((416,260));x=(i%3)*426+5;y=(i//3)*298+28;sheet.paste(pic,(x,y));draw.text((x,y-20),im["path"],fill="#173c48")
 sheet.save(A/("contact-"+str(start//6+1)+".png"))
tree=ast.parse((D/"tools/build_pb07_custom_review.py").read_text(encoding="utf-8"))
css=next(ast.literal_eval(n.value) for n in tree.body if isinstance(n,ast.Assign) and any(isinstance(t,ast.Name) and t.id=="css" for t in n.targets))
css+="\n#limits li{overflow-wrap:anywhere}\n"
def img(path,label,attr=""):return '<a href="'+h(path)+'"><img loading="lazy" src="'+h(path)+'" alt="'+h(label)+'" '+attr+'></a>'
def native(state,lang="vi"):return "assets/pb05-gap03/"+state+"-"+lang+".png"
def figure(caption,path,attr=""):return "<figure><figcaption>"+caption+"</figcaption>"+img(path,caption,attr)+"</figure>"
rows="".join("<tr><td><strong>"+h(f["id"]+" / "+f["title"])+"</strong><br><small>"+h(f["delta_kind"])+"</small></td><td>"+h(f["target_rule"])+"</td><td>"+h(f["cancel_or_failure"])+"</td><td>"+h(f["reviewed_limit"])+"</td></tr>" for f in functions)
data_rows="".join("<tr><td>"+h(x["id"]+" / "+x["title"])+"</td><td>"+h(x["meaning"]+" / "+x["source"])+"</td><td>"+h(x["units"]+" / "+x["write"])+"</td><td>"+h(x["validity"])+"</td></tr>" for x in data)
audit_rows="".join("<tr><td>"+h(x["id"]+" / "+x["topic"])+"</td><td>"+h(x["source"]+" / "+x["classification"])+"</td><td>"+h(x["covered"])+"</td><td>"+h(x["remaining"])+"</td></tr>" for x in audit)
gallery="".join('<details class="case"><summary>'+h(s["acceptance_id"]+" · "+s["title"])+'</summary><p>'+h(s["expected"])+'</p><div class="pair">'+''.join(figure(lang.upper()+' · <a href="PB05-PUNCHES.html?state='+s["id"]+'&amp;lang='+lang+'">Thử tình huống</a>',native(s["id"],lang)) for lang in ["vi","en"])+'</div></details>' for s in states)
js="""document.documentElement.classList.add('js');function setLang(lang){document.querySelectorAll('[data-swap]').forEach(e=>{const v=e.dataset.swap;e.src=v==='baseline'?'../../approved/PB05/B02/basic-'+lang+'.png':v==='baseline-more'?'../../approved/PB05/B02/more-'+lang+'.png':'assets/pb05-gap03/'+v+'-'+lang+'.png';e.parentElement.href=e.src;});}document.getElementById('vi').onclick=()=>setLang('vi');document.getElementById('en').onclick=()=>setLang('en');document.getElementById('expand').onclick=()=>document.querySelectorAll('.case').forEach(e=>e.open=true);document.getElementById('collapse').onclick=()=>document.querySelectorAll('.case').forEach(e=>e.open=false);"""
html='<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>PB05 · gap03 · So manual / C23 / bản bổ sung</title><style>'+css+'</style></head><body><header><p class="eyebrow">PB-GAP-03 · PB05 Punches · 10/11/2026</p><h1>Dữ liệu chày và Replace có xem trước</h1><p class="notice"><strong>Đã nhận lời duyệt task03.</strong> Đang hoàn tất kiểm và đóng gói. PB05-B02/C23 còn active tới khi registry chọn baseline tiếp theo. User duyệt trong lúc thực hiện; không khẳng định từng ảnh cuối đã được người dùng xem.</p><p>44rule:9delta C23,25kế thừa và10mới · 18nhóm dữ liệu · 24điểm audit bổ sung · 32tình huống · 66native VI/EN. Data-only/transaction RAM;không tính hoặc lệnh máy.</p><div class="links"><a class="button" href="#comparison">So manual ↔ UI</a><a class="button" href="PB05-PUNCHES.html">Thử thao tác</a><a href="../../approved/PB05/B02/REVIEW.html">C23 active</a><a href="PB05_PUNCHES_REVIEW.md">44rule</a><a href="PB05_DATA_SOURCES.md">Nguồn dữ liệu</a><a href="PB05_PUNCHES_REVIEW.json">JSON/hashes</a></div></header><nav><a href="#comparison">So ba bản</a><a href="#more">More / Replace</a><a href="#functions">Chức năng</a><a href="#data">Dữ liệu</a><a href="#audit">Manual audit</a><a href="#gallery">Tình huống</a><a href="#limits">Giới hạn / kiểm</a></nav><main>'
html+='<section class="box" id="comparison"><h2>Manual ↔ PB05-B02/C23 ↔ task03</h2><p>Giữ vùng dữ liệu trái, ký hiệu phải, Basic/More và menu theo tên. H120 giữ riêng H1/H2; source có H2 Head/H1 Shoulder nhưng datum máy đích chưa xác minh.</p><div class="controls"><button id="vi">Tiếng Việt</button><button id="en">English</button></div><div class="triple">'+figure("Manual · X00401 / PDF38,in39/97","../../ui-reference/assets/embedded/R01/xref-00401.png")+figure("C23 · UI đã chốt","../../approved/PB05/B02/basic-vi.png",'data-swap="baseline"')+figure("Task03 · Basic",native("basic"),'data-swap="basic"')+'</div><p><a href="../../ui-reference/assets/pages/R01/pdf-038.png">PDF38 toàn trang</a> · <a href="../../ui-reference/assets/pages/R01/pdf-039.png">PDF39 / text quyền và trường</a> · <a href="../../ui-reference/assets/pages/R01/pdf-040.png">PDF40 / Save và Replace</a></p></section>'
html+='<section class="box" id="more"><h2>More và Replace: phần bổ sung có giới hạn nguồn</h2><div class="triple">'+figure("Manual · More X00402","../../ui-reference/assets/embedded/R01/xref-00402.png")+figure("C23 · More đã chốt","../../approved/PB05/B02/more-vi.png",'data-swap="baseline-more"')+figure("Task03 · editor metadata / raw L",native("edit-more"),'data-swap="edit-more"')+'</div><p>L signed chỉ là dữ liệu ví dụ gooseneck. Chưa schema loại khác/contour/datum/load/XS/X mapping; không tái dựng hình hoặc áp bù.</p><div class="pair"><div class="proposal"><h3>Replace by / PDF40</h3><p>Manual nêu4filter và all profiles. Chưa mô tả đủ AND/exact Length, phạm vi file, transaction hoặc lỗi. Bản đích trình policy AND, exact metadata, scope P1/P2/P3 và atomic confirmation riêng.</p><p><a href="../../ui-reference/assets/pages/R01/pdf-040.png">Mở hình Replace OEM</a>. Chưa có ảnh popup OEM của bảng preview và stale/error/retry.</p></div>'+figure("Task03 · preview các bend và scope",native("replace-preview"),'data-swap="replace-preview"')+'</div></section>'
html+='<section class="box" id="functions"><h2>44quy tắc, giữ ID C23 và delta rõ ràng</h2><div class="tablewrap"><table><tr><th>ID / scope</th><th>Rule</th><th>Hủy/lỗi</th><th>Giới hạn</th></tr>'+rows+'</table></div></section>'
html+='<section class="box" id="data"><h2>18nhóm dữ liệu / ownership / units</h2><div class="tablewrap"><table><tr><th>Nhóm</th><th>Nghĩa / nguồn</th><th>Unit / ghi</th><th>Giới hạn</th></tr>'+data_rows+'</table></div></section>'
html+='<section class="box" id="audit"><h2>24điểm bổ sung,40điểm C23 giữ trong gói cũ</h2><p><a href="../../approved/PB05/B02/MANUAL_AUDIT.json">Audit C23</a> · <a href="PB05_MANUAL_AUDIT.md">Audit task03</a> · <a href="../../ui-reference/assets/pages/R01/pdf-041.png">PDF41 / DXF để task11</a> · <a href="../../ui-reference/assets/pages/R01/pdf-045.png">PDF45 / naming</a></p><div class="tablewrap"><table><tr><th>Mục</th><th>Nguồn / loại</th><th>Đã có</th><th>Còn thiếu</th></tr>'+audit_rows+'</table></div></section>'
html+='<section class="box" id="gallery"><h2>32tình huống VI/EN và hai profileYđơn</h2><div class="controls"><button id="expand">Mở tất cả</button><button id="collapse">Thu gọn</button></div>'+gallery+'<details><summary>Context Yđơn</summary><div class="pair">'+figure("Basic VI / Y","assets/pb05-gap03/basic-vi-single.png")+figure("More EN / Y","assets/pb05-gap03/more-en-single.png")+'</div></details></section>'
html+='<section class="box" id="limits"><h2>Giới hạn được giữ</h2><ul>'+''.join('<li>'+h(x)+'</li>' for x in limits)+'</ul><p><a href="assets/pb05-gap03/MODEL_VALIDATION.json">Model RED/GREEN</a> · <a href="assets/pb05-gap03/BROWSER_VALIDATION.json">Browser</a> · <a href="assets/pb05-gap03/CAPTURES.json">66ảnh/SHA</a> · <a href="assets/pb05-gap03/VISUAL_REVIEW.md">Rà ảnh</a> · <a href="PB05_GAP03_WORK_PLAN.md">Work plan</a></p></section></main><script>'+js+'</script></body></html>'
(W/"REVIEW-PB05-PUNCHES.html").write_text(html,encoding="utf-8")
print(json.dumps(dict(status="BUILT",functions=len(functions),data=len(data),audit=len(audit),scenarios=len(states),native=66,approval_received=True)))
