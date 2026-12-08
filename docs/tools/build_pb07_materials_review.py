"""Build PB-GAP-01 dossier/viewer from captured native previews; never approves designs."""
from pathlib import Path
from html import escape
from PIL import Image,ImageDraw
import hashlib,json,re
ROOT=Path(__file__).resolve().parents[2]
DOCS=ROOT/"docs"
OUT=DOCS/"drafts/v0.1"
ASSETS=OUT/"assets/pb07-materials"
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
def h(s):return escape(str(s),quote=True)
p=OUT/"PB07_MATERIALS_REVIEW.json"
d=json.loads(p.read_text(encoding="utf-8"))
reg=json.loads(re.search(r"<!-- APPROVAL_REGISTRY -->\s*\x60{3}json\s*(.*?)\s*\x60{3}",(DOCS/"APPROVALS.md").read_text(encoding="utf-8"),re.S)[1])
entry=next(e for e in reg["screens"] if e["id"]=="PB07")
if entry["baseline_id"]!="PB07-B01":raise RuntimeError("PB07 baseline changed. Do not regenerate a reviewed/frozen dossier.")
before=json.loads((ASSETS/"BEFORE.json").read_text(encoding="utf-8"))
assert entry==next(e for e in before["active_registry_before"]["screens"] if e["id"]=="PB07")
assert sha(DOCS/"references/manuals/cybtouch-v16.pdf")==before["manual_sha256"]
capture=json.loads((ASSETS/"CAPTURES.json").read_text(encoding="utf-8"))
assert len(capture["images"])==42
for im in capture["images"]:
    assert sha(ASSETS/im["path"])==im["sha256"]
    assert Image.open(ASSETS/im["path"]).size==(1280,800)
d["native_images"]=[{**im,"path":"assets/pb07-materials/"+im["path"]} for im in capture["images"]]
source_specs=[
("R01","references/manuals/cybtouch-v16.pdf","primary_manual",None,None),
("R01-P15","ui-reference/assets/pages/R01/pdf-015.png","full_page",15,"16/97"),
("R01-P16","ui-reference/assets/pages/R01/pdf-016.png","full_page",16,"17/97"),
("R01-P33","ui-reference/assets/pages/R01/pdf-033.png","full_page",33,"34/97"),
("R01-X00094","ui-reference/assets/embedded/R01/xref-00094.png","native_materials",15,"16/97"),
("C20-PB07-VI","approved/PB07/B01/layout-vi.png","active_baseline",None,None),
("C20-PB07-EN","approved/PB07/B01/layout-en.png","active_baseline",None,None),
("C20-CUSTOM-VI","approved/PB07-CUSTOM/B01/layout-vi.png","context_only",None,None),
("C20-CUSTOM-EN","approved/PB07-CUSTOM/B01/layout-en.png","context_only",None,None),
("C19-P1-VI","approved/PB11-P1/B01/sample-vi.png","context_only",None,None),
("C19-P1-EN","approved/PB11-P1/B01/sample-en.png","context_only",None,None)]
d["sources"]=[dict(id=sid,path=path,sha256=sha(DOCS/path),role=role,pdf_page=n,printed_label=printed) for sid,path,role,n,printed in source_specs]
d["source_visual_review"]={"date":"2026-11-10","full_pages_opened":[15,16,33],"native_sources_opened":["R01-X00094","PB07 C20 VI","PB07-CUSTOM C20 VI","PB11-P1 C19 VI"],"popup_source_images_available":False}
d["validation"]={"model":"assets/pb07-materials/MODEL_VALIDATION.json","browser":"assets/pb07-materials/BROWSER_VALIDATION.json","product_acceptance":"NOT_RUN"}
p.write_text(json.dumps(d,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
bt=chr(96)
md=["# PB07 Materials — Bổ sung CRUD / PB-GAP-01","","Ngày 10/11/2026. **Delta chưa duyệt**, baseline active PB07-B01/C20 giữ nguyên.","",
"[So ảnh và hồ sơ](REVIEW-PB07-MATERIALS.html) · [Thử thao tác](PB07-MATERIALS.html) · [Dữ liệu](PB07_MATERIALS_REVIEW.json) · [Bản chốt C20](../../approved/PB07/B01/SPEC.md)","",
"## Phạm vi","",
"24 rule gồm ba rule C20 thay đổi, route Custom C20 được kế thừa và 20 rule bổ sung; 12 nhóm dữ liệu, 20 điểm audit, 20 tình huống và 42 ảnh native. Các số là phạm vi hồ sơ, không là phần trăm tương đương OEM.","",
"Nguồn chính R01 VisiTouch Series/CybTouch 15PS Win V1.6 January 2024. PDF vật lý 15/16/33 có nhãn in 16/97, 17/97, 34/97. Source không có ảnh popup Materials add/edit/delete.","",
"Giữ bảng xanh và vị trí Menu/trash/+, bổ sung chạm ô để nhập, thêm theo tên rồi nhập đặc tính, xóa có guard reference. Popup và policy tên/revision/reference/quyền chi tiết là target proposals.","",
"## ID kế thừa và delta","",
"- Thay đổi cần duyệt: PB07-table, PB07-add, PB07-delete.",
"- Kế thừa: PB07-custom, chỉ context đọc, không mở editor preset/bù.",
"- Mới: ML05–ML24. VI/EN chỉ đổi nhãn, tên người dùng giữ nguyên.","",
"## Quy tắc chức năng","","| ID / mục | Quy tắc đích | Hủy / lỗi | Giới hạn / nguồn |","| --- | --- | --- | --- |"]
for f in d["functions"]:md.append("| "+f["id"]+" — "+f["title"]+" | "+f["target_rule"]+" | "+f["cancel_or_failure"]+" | "+f["reviewed_limit"]+" / "+f["source"]+" |")
md+=["","## Dữ liệu","","| ID / nhóm | Nghĩa, nguồn và đơn vị | Ghi / hợp lệ | Giới hạn |","| --- | --- | --- | --- |"]
for x in d["data"]:md.append("| "+x["id"]+" — "+x["title"]+" | "+x["meaning"]+" / "+x["source"]+" / "+x["units"]+" | "+x["write"]+" / "+x["validity"]+" | "+x["limit"]+" |")
md+=["","## Đối chiếu manual","","| ID / điểm | Nguồn / loại bằng chứng | Đã có trong draft | Còn giới hạn |","| --- | --- | --- | --- |"]
for x in d["manual_audit"]:md.append("| "+x["id"]+" — "+x["topic"]+" | "+x["source"]+" / "+x["classification"]+" | "+x["covered"]+" | "+x["remaining"]+" |")
md+=["","## Điều kiện nghiệm thu thiết kế / bản mẫu","","| Ca | Kết quả quan sát cần có | Product acceptance |","| --- | --- | --- |"]
for x in d["scenarios"]:md.append("| "+x["acceptance_id"]+" — "+x["title"]+" | "+x["expected"]+" | NOT_RUN |")
md+=["","Các kiểm model/browser của bản mẫu được ghi riêng. Capture một state không tự chứng minh toàn bộ workflow OEM, engine hoặc sản phẩm.","","## Các mục giữ mở",""]
md+=["- "+x for x in d["open_items"]]
md+=["","## Quy tắc snapshot / invalidation","",
"Sửa library tạo revision mới và giữ bản cũ trong history. Snapshot của current/saved/tool/calculation vẫn giữ revision cũ. Do input của part chưa đổi nên kết quả gắn snapshot đó không tự mất hiệu lực. Khi module PB01/PB04 chủ động cập nhật material/thickness/sigma thì phải tăng revision input và invalidate calc/preview liên quan, giữ lịch sử đo/bù theo rule C25/C27. Task này chỉ kiểm vế giữ snapshot, chưa triển khai vế cập nhật part.","",
"Index reference phải được provider xác nhận đầy đủ, bao gồm các revision lịch sử còn được tham chiếu. Xóa active record chặn nếu thiếu index hoặc còn owner. Model fixture có version để diễn tập race; sản phẩm cần transaction nguyên tử với source of truth.","",
"## Kiểm tra và bảo toàn baseline","",
"Chạy node --test docs/drafts/v0.1/tools/check_pb07_materials_model.cjs. Chạy browser với capture lần đầu rồi kiểm renderer bằng node docs/drafts/v0.1/tools/check_pb07_materials_browser.cjs --review. Dữ liệu kiểm trong assets/pb07-materials, chưa có phê duyệt mới.","",
"User approval của delta là bước riêng. Chỉ sau phê duyệt đúng hồ sơ/ảnh mới tạo baseline kế tiếp và cập nhật registry/pending. Không render lại approved cũ, không đồng nhất mẫu RAM với implementation hoặc hardware.",""]
(OUT/"PB07_MATERIALS_REVIEW.md").write_text("\n".join(md),encoding="utf-8")
# Contact sheets are visual-review aids, not source evidence.
for i in range(0,len(capture["images"]),6):
    subset=capture["images"][i:i+6]
    sheet=Image.new("RGB",(1280,2*298),"#edf3f1");draw=ImageDraw.Draw(sheet)
    for j,im in enumerate(subset):
        pic=Image.open(ASSETS/im["path"]).convert("RGB");pic.thumbnail((416,260))
        x=(j%3)*426+5;y=(j//3)*298+28
        sheet.paste(pic,(x,y));draw.text((x,y-20),im["path"],fill="#193b49")
    sheet.save(ASSETS/("contact-"+str(i//6+1)+".png"))
def img(path,alt,extra=""):return '<a href="'+h(path)+'"><img loading="lazy" src="'+h(path)+'" alt="'+h(alt)+'" '+extra+'></a>'
def native(state,lang="vi"):return "assets/pb07-materials/"+state+"-"+lang+".png"
function_rows="".join('<tr><td><strong>'+h(f["id"])+'</strong><br>'+h(f["title"])+'<br><small>'+h(f["status"])+'</small></td><td>'+h(f["target_rule"])+'</td><td>'+h(f["cancel_or_failure"])+'</td><td>'+h(f["reviewed_limit"])+'<p><small>'+h(f["source"])+'</small></p></td></tr>' for f in d["functions"])
data_rows="".join("<tr><td>"+h(x["id"])+"<br><strong>"+h(x["title"])+"</strong></td><td>"+h(x["meaning"])+"<p><small>"+h(x["source"])+"</small></p></td><td>"+h(x["units"])+"<br>"+h(x["write"])+"</td><td>"+h(x["validity"])+"<p>"+h(x["limit"])+"</p></td></tr>" for x in d["data"])
audit_rows="".join("<tr><td>"+h(x["id"])+"<br><strong>"+h(x["topic"])+"</strong></td><td>"+h(x["source"])+"<br><small>"+h(x["classification"])+"</small></td><td>"+h(x["covered"])+"</td><td>"+h(x["remaining"])+"</td></tr>" for x in d["manual_audit"])
gallery=[]
for s in d["scenarios"]:
    gallery.append('<details class="case"'+(" open" if s["id"] in ["add","blocked"] else "")+'><summary>'+h(s["acceptance_id"]+" · "+s["title"])+'</summary><p>'+h(s["expected"])+'</p><div class="pair">'+
        "".join('<figure><figcaption>'+lang.upper()+' · <a href="PB07-MATERIALS.html?state='+s["id"]+'&amp;lang='+lang+'">Thử tình huống</a></figcaption>'+img(native(s["id"],lang),s["title"]+" "+lang)+'</figure>' for lang in ["vi","en"])+"</div></details>")
css="""
*{box-sizing:border-box}html{scroll-behavior:smooth;scroll-padding-top:70px}body{margin:0;background:#edf3f1;color:#243e49;font:16px/1.6 'Segoe UI',Arial,sans-serif}
header,main{max-width:1530px;margin:auto;padding:25px 30px}h1{font-size:35px;line-height:1.2;margin:10px 0 16px}h2{font-size:26px;line-height:1.3;margin:0 0 18px}
p{margin:9px 0 15px}a{color:#116878;text-underline-offset:3px}small,.small{font-size:14px;color:#506a73}.eyebrow{text-transform:uppercase;letter-spacing:1px;font-size:13px;font-weight:bold;color:#1f6d79}
.notice{background:#fff4d8;border-left:5px solid #bd8b33;padding:14px 18px}.links{display:flex;gap:13px;flex-wrap:wrap;align-items:center}.button{background:#256b79;color:white;text-decoration:none;padding:10px 16px;display:inline-block}
nav{background:#224650;color:white;position:sticky;top:0;z-index:4;display:flex;gap:22px;padding:13px 25px;overflow:auto;white-space:nowrap}nav a{color:white;text-decoration:none}
section.box{background:white;border:1px solid #cadbd6;padding:23px;margin-bottom:28px}.triple{display:grid;grid-template-columns:1fr 1fr 1fr;gap:14px}.pair{display:grid;grid-template-columns:1fr 1fr;gap:17px;align-items:start}
figure{margin:0;border:1px solid #c6d9d8;background:#f2f7f5}figcaption{padding:10px 13px;background:#e1eeeb;font-size:14px;font-weight:600}
figure img{display:block;width:100%;height:auto;max-height:620px;object-fit:contain;object-position:top}.proposal{background:#fff7e7;padding:18px;border:1px solid #e3d1aa;min-height:210px}
details{border:1px solid #cadbd6;padding:13px 16px;margin:14px 0}summary{cursor:pointer;font-weight:650}details[open]>summary{padding-bottom:10px;border-bottom:1px solid #cadbd6;margin-bottom:14px}
.tablewrap{overflow:auto}table{border-collapse:collapse;width:100%;font-size:15px}td,th{border:1px solid #cadbd6;padding:12px;vertical-align:top;text-align:left}th{background:#e1eeeb}
#functions table{min-width:950px}#audit table,#data table{min-width:820px}.limits{display:grid;grid-template-columns:1fr 1fr;gap:8px 28px}.controls{display:none}.js .controls{display:flex;gap:10px;margin:15px 0}
button{font:inherit;padding:8px 13px;background:#f1f7f5;border:1px solid #9ab5b5;color:#234a55;cursor:pointer}button:focus-visible,a:focus-visible{outline:3px solid #ba7b24;outline-offset:2px}
@media(max-width:850px){header,main{padding:20px 14px}.triple,.pair,.limits{grid-template-columns:1fr}.box{padding:16px!important}h1{font-size:28px}nav{padding:12px 14px;font-size:14px}.triple img{max-height:420px}}
"""
js="""
document.documentElement.classList.add('js');
document.getElementById('vi').onclick=()=>setLang('vi');
document.getElementById('en').onclick=()=>setLang('en');
function setLang(lang){for(const e of document.querySelectorAll('[data-swap]')){const state=e.dataset.swap;const prefix=state==='baseline'?'../../approved/PB07/B01/layout-':'assets/pb07-materials/'+state+'-';e.src=prefix+lang+'.png';e.parentElement.href=e.src;}document.getElementById('current-lang').textContent=lang.toUpperCase();}
document.getElementById('expand').onclick=()=>document.querySelectorAll('.case').forEach(e=>e.open=true);
document.getElementById('collapse').onclick=()=>document.querySelectorAll('.case').forEach(e=>e.open=false);
"""
html="""<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>PB07 Materials · So manual / baseline / delta</title><style>"""+css+"""</style></head><body>
<header><p class="eyebrow">PB-GAP-01 · PB07 Materials · 10/11/2026</p><h1>Bổ sung thêm, sửa, xóa vật liệu</h1>
<p class="notice"><strong>Delta thiết kế chưa duyệt.</strong> PB07-B01/C20 vẫn là baseline active. Chỉ ba rule table/add/delete được thay đổi, Custom kế thừa C20. Các popup và policy mới được trình riêng.</p>
<p>24 quy tắc · 12 nhóm dữ liệu · 20 điểm manual · 20 tình huống · 42 ảnh native Việt/Anh. Bản thao tác giữ dữ liệu trong RAM, số liệu là mẫu, chưa có storage/auth/engine hoặc kết nối máy.</p>
<div class="links"><a class="button" href="#comparison">So manual ↔ UI</a><a class="button" href="PB07-MATERIALS.html">Thử thao tác</a><a href="../../approved/PB07/B01/SPEC.md">Baseline C20</a><a href="PB07_MATERIALS_REVIEW.md">Đặc tả</a><a href="PB07_MATERIALS_REVIEW.json">JSON / hashes</a><a href="../INDEX.html">Danh sách đang trình</a></div></header>
<nav><a href="#comparison">So ảnh trực tiếp</a><a href="#popups">Popup bổ sung</a><a href="#functions">24 quy tắc</a><a href="#data">Nguồn dữ liệu</a><a href="#audit">Đối chiếu manual</a><a href="#gallery">Thử từng tình huống</a><a href="#limits">Giới hạn / kiểm tra</a></nav><main>
<section class="box" id="comparison"><h2>Manual ↔ PB07-B01 ↔ PB07 bổ sung</h2>
<p>Giữ bảng nền xanh, tên/K/sigma/default/min/max và Menu/trash/+. Bản bổ sung cho chạm ô để sửa và hiện kết quả dữ liệu, guard xóa và quyền. Nhãn chưa duyệt trong ảnh B01 là dấu vết lúc trình cũ, C20 vẫn có hiệu lực.</p>
<div class="controls"><button id="vi">Tiếng Việt</button><button id="en">English</button><span id="current-lang">VI</span></div>
<div class="triple"><figure><figcaption>Manual · X00094 · PDF15 / in16/97</figcaption>"""+img("../../ui-reference/assets/embedded/R01/xref-00094.png","Materials source R01")+"""</figure>
<figure><figcaption>PB07-B01 · Đã duyệt C20</figcaption>"""+img("../../approved/PB07/B01/layout-vi.png","Approved PB07 B01",'data-swap="baseline"')+"""</figure>
<figure><figcaption>PB07-GAP01 · Delta chưa duyệt</figcaption>"""+img(native("overview"),"PB07 delta unknown values",'data-swap="overview"')+"""</figure></div>
<p class="small"><a href="../../ui-reference/assets/pages/R01/pdf-015.png">Mở toàn trang PDF15</a> · <a href="../../ui-reference/assets/pages/R01/pdf-016.png">PDF16 / thêm, xóa, Custom</a> · <a href="../../ui-reference/assets/pages/R01/pdf-033.png">PDF33 / default và part</a>. Số PDF là trang vật lý, không là nhãn in.</p></section>
<section class="box" id="popups"><h2>Thao tác nguồn và popup đích mới</h2>
<p>Manual mô tả thêm/sửa/xóa, chưa có ảnh popup Materials tương ứng. Khung trái ghi bằng chứng và phần thiếu, ảnh bên phải là native draft thật. Không dùng popup đích làm bằng chứng OEM.</p>
<div class="pair"><div class="proposal"><h3>Thêm / nhập thuộc tính</h3><p>PDF16 hướng dẫn chạm +, nhập tên rồi nhập đặc tính. PDF15 cho biết đặc tính có thể sửa.</p><p><strong>Chưa có ảnh OEM</strong> cho popup tên, keypad trên trang Materials và thông báo tên trùng. Buffer, validation, 1–40 ký tự và chuẩn hóa là target proposals.</p><a href="../../references/manuals/cybtouch-v16.pdf#page=16">Đọc manual PDF16</a></div><figure><figcaption>Draft · thêm tên / có thể thử và hủy</figcaption>"""+img(native("add"),"Add material proposal",'data-swap="add"')+"""</figure></div>
<div class="pair"><div class="proposal"><h3>Xóa / xác nhận / tham chiếu</h3><p>PDF16 hướng dẫn chọn vật liệu, chạm trash và xác nhận. Nguồn chưa chỉ policy khi part/tool/calculation còn dùng material hoặc index không đầy đủ.</p><p><strong>Guard reference là đề xuất đích.</strong> Không có ảnh dialog OEM để xác minh giống hoàn toàn.</p></div><figure><figcaption>Draft · chặn xóa với danh sách owner</figcaption>"""+img(native("blocked"),"Referenced delete proposal",'data-swap="blocked"')+"""</figure></div></section>
<section class="box" id="functions"><h2>24 quy tắc và phạm vi cần duyệt</h2><p>PB07-table/add/delete là delta so với C20. PB07-custom giữ nguyên ý nghĩa route. ML05–ML24 là các quy tắc bổ sung, không là hành vi OEM đã xác minh.</p><div class="tablewrap"><table><thead><tr><th>ID / scope</th><th>Quy tắc đích</th><th>Hủy / lỗi</th><th>Giới hạn / nguồn</th></tr></thead><tbody>"""+function_rows+"""</tbody></table></div></section>
<section class="box" id="data"><h2>Nguồn, đơn vị và quyền sở hữu dữ liệu</h2><p>Đổi library không tự đổi snapshot part. Khi PB01/PB04 chủ động chọn hoặc cập nhật snapshot về sau phải invalidate input/calc theo revision. Task này không tạo nút áp dụng vật liệu cho part.</p><div class="tablewrap"><table><thead><tr><th>Nhóm</th><th>Ý nghĩa / source</th><th>Đơn vị / quyền ghi</th><th>Hợp lệ / giới hạn</th></tr></thead><tbody>"""+data_rows+"""</tbody></table></div></section>
<section class="box" id="audit"><h2>20 điểm đối chiếu với manual</h2><div class="tablewrap"><table><thead><tr><th>Điểm</th><th>Nguồn / loại bằng chứng</th><th>Đã có trong draft</th><th>Giới hạn còn lại</th></tr></thead><tbody>"""+audit_rows+"""</tbody></table></div></section>
<section class="box" id="gallery"><h2>20 tình huống · ảnh VI/EN và đường thử</h2><p>Mở một tình huống để xem hai ngôn ngữ hoặc vào bản thao tác. Mỗi lần tải lại fixture sẽ bỏ các thay đổi RAM trước đó. Tên dữ liệu không tự dịch. Custom/Preferences chỉ là context đọc có hotspot quay lại.</p><div class="controls"><button id="expand">Mở tất cả tình huống</button><button id="collapse">Thu gọn</button></div>"""+ "".join(gallery)+"""
<details><summary>Hai capture context profile Y đơn</summary><div class="pair"><figure><figcaption>VI · overview · Y đơn</figcaption>"""+img("assets/pb07-materials/overview-vi-single.png","Single Y VI")+"""</figure><figure><figcaption>EN · sample · Y đơn</figcaption>"""+img("assets/pb07-materials/sample-en-single.png","Single Y EN")+"""</figure></div></details></section>
<section class="box" id="limits"><h2>Giới hạn và bằng chứng kiểm tra</h2><ul class="limits">"""+ "".join("<li>"+h(x)+"</li>" for x in d["open_items"])+"""</ul>
<p><a href="assets/pb07-materials/MODEL_VALIDATION.json">Model / TDD</a> · <a href="assets/pb07-materials/BROWSER_VALIDATION.json">Kiểm browser</a> · <a href="assets/pb07-materials/CAPTURES.json">42 ảnh và SHA</a> · <a href="assets/pb07-materials/VISUAL_REVIEW.md">Ghi nhận mở ảnh</a> · <a href="PB07_WORK_PLAN.md">Quá trình / phạm vi task</a></p>
<p>Kiểm RAM và HTML không thay nghiệm thu sản phẩm. 60 ca sản phẩm vẫn NOT_RUN. Phê duyệt delta, lựa chọn model/thiết bị và quyền hardware là các mốc riêng.</p></section></main><script>"""+js+"</script></body></html>"
(OUT/"REVIEW-PB07-MATERIALS.html").write_text(html,encoding="utf-8")
print(json.dumps({"status":"BUILT","functions":len(d["functions"]),"data":len(d["data"]),"manual_points":len(d["manual_audit"]),"scenarios":len(d["scenarios"]),"native_images":len(d["native_images"]),"readiness":d["readiness"]},ensure_ascii=False))

