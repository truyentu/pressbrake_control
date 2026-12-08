"""Build PB-GAP-02 draft dossier/viewer from actual native captures. No approvals."""
from pathlib import Path
from html import escape
from PIL import Image,ImageDraw
import json,re,hashlib
R=Path(__file__).resolve().parents[2];D=R/"docs";W=D/"drafts/v0.1";A=W/"assets/pb07-custom"
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
h=lambda s:escape(str(s),quote=True)
p=W/"PB07_CUSTOM_REVIEW.json";d=json.loads(p.read_text(encoding="utf-8"))
reg=json.loads(re.search(r"<!-- APPROVAL_REGISTRY -->\s*\x60{3}json\s*(.*?)\x60{3}",(D/"APPROVALS.md").read_text(encoding="utf-8"),re.S)[1])
assert next(e for e in reg["screens"] if e["id"]=="PB07-CUSTOM")["baseline_id"]=="PB07-CUSTOM-B01","Approved child changed, stop authoring"
assert next(e for e in reg["screens"] if e["id"]=="PB07")["baseline_id"]=="PB07-B02","Parent changed, review dependency first"
assert sha(A/"materials-base.js")==sha(D/"approved/PB07/B02/assets/pb07-materials/model.js")
assert sha(A/"materials-base.css")==sha(D/"approved/PB07/B02/assets/pb07-materials/panel.css")
caps=json.loads((A/"CAPTURES.json").read_text(encoding="utf-8"));assert len(caps["images"])==50
for im in caps["images"]:assert sha(A/im["path"])==im["sha256"] and Image.open(A/im["path"]).size==(1280,800)
specs=[
("R01","references/manuals/cybtouch-v16.pdf","manual",None,None),
("R01-P16","ui-reference/assets/pages/R01/pdf-016.png","full_page",16,"17/97"),
("R01-P33","ui-reference/assets/pages/R01/pdf-033.png","full_page",33,"34/97"),
("R01-P64","ui-reference/assets/pages/R01/pdf-064.png","full_page",64,"65/97"),
("R01-X00105","ui-reference/assets/embedded/R01/xref-00105.png","native_custom",16,"17/97"),
("C20-VI","approved/PB07-CUSTOM/B01/layout-vi.png","active_child",None,None),
("C20-EN","approved/PB07-CUSTOM/B01/layout-en.png","active_child",None,None),
("C29-PARENT","approved/PB07/B02/ui/sample-vi.png","parent_context",None,None),
("C29-MODEL","approved/PB07/B02/assets/pb07-materials/model.js","parent_model_dependency",None,None),
("C29-CSS","approved/PB07/B02/assets/pb07-materials/panel.css","parent_style_dependency",None,None)]
d["sources"]=[dict(id=sid,path=path,role=role,pdf_page=n,printed_label=label,sha256=sha(D/path)) for sid,path,role,n,label in specs]
d["native_images"]=[{**im,"path":"assets/pb07-custom/"+im["path"]} for im in caps["images"]]
d["validation"]={"model":"assets/pb07-custom/MODEL_VALIDATION.json","browser":"assets/pb07-custom/BROWSER_VALIDATION.json","product_acceptance":"60 NOT_RUN"}
p.write_text(json.dumps(d,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
md=["# PB07-CUSTOM — PB-GAP-02","","Ngày10/11/2026. Delta chưa duyệt, child active PB07-CUSTOM-B01/C20, parent PB07-B02/C29.","",
"[So ba bản và popup](REVIEW-PB07-CUSTOM.html) · [Thử thao tác](PB07-CUSTOM.html) · [Dossier JSON](PB07_CUSTOM_REVIEW.json) · [Child đã chốt](../../approved/PB07-CUSTOM/B01/SPEC.md)","",
"## Phạm vi","",
"28 rule,14 nhóm dữ liệu,22 điểm audit,24 tình huống và50 native VI/EN gồm hai context Y đơn. Năm function ID C20 được giữ để trình delta, CC06–CC28 là các rule bổ sung.","",
"Giữ bố cục X00105: material/Default, ba bảng và Back. CRUD, keypad, dirty guard, own/template semantics và version policy là target proposals. Các glyph độ cạnh bảng factor chưa đủ xác minh ý nghĩa/unit; dữ liệu factor giữ raw, không dùng để tính bù.","",
"## Hợp đồng chức năng","","| ID / mục | Rule | Hủy / lỗi | Giới hạn / nguồn |","| --- | --- | --- | --- |"]
for f in d["functions"]:md.append("| "+f["id"]+" — "+f["title"]+" | "+f["target_rule"]+" | "+f["cancel_or_failure"]+" | "+f["reviewed_limit"]+" / "+f["source"]+" |")
md+=["","## Dữ liệu","","| Nhóm | Nghĩa / source | Unit / ghi | Hợp lệ / giới hạn |","| --- | --- | --- | --- |"]
for x in d["data"]:md.append("| "+x["id"]+" — "+x["title"]+" | "+x["meaning"]+" / "+x["source"]+" | "+x["units"]+" / "+x["write"]+" | "+x["validity"]+" |")
md+=["","## Đối chiếu nguồn","","| ID / điểm | Nguồn / loại | Draft | Còn thiếu |","| --- | --- | --- | --- |"]
for x in d["manual_audit"]:md.append("| "+x["id"]+" — "+x["topic"]+" | "+x["source"]+" / "+x["classification"]+" | "+x["covered"]+" | "+x["remaining"]+" |")
md+=["","## Tiêu chí bản mẫu / thiết kế","","| Ca | Kết quả quan sát | Product acceptance |","| --- | --- | --- |"]
for s in d["scenarios"]:md.append("| "+s["acceptance_id"]+" — "+s["title"]+" | "+s["expected"]+" | NOT_RUN |")
md+=["","## Default và fallback","",
"Default là snapshot template dự án do model sample cung cấp, không là policy OEM được suy từ checkbox. Bật lấy revision vừa xem, bỏ Default phục hồi own cache, không ghi đè own bằng template. Save kiểm cả own và effective Default theo min/max material đã biết. Template đổi sau chọn khiến Save bị chặn, chủ động chọn lại mới ghi nhận revision vừa chọn.","",
"Không tìm được đúng point hoặc điểm không có value thì trả trạng thái riêng, không fallback0 hoặc nội suy. Factor không rõ unit trả UNCONFIRMED_UNIT. EXACT_DATA_ONLY vẫn giữ calculatedCorrection=null. Cấu hình có thể được lưu mà chưa đủ điều kiện dùng cho tính toán.","",
"## Ownership và Save","",
"Popup chỉ sửa draft của material nguồn. Dirty guard xác định đích nhưng không đổi route trước khi commit thành công. Save tăng custom revision, không tăng parent library revision và không sửa part/calc snapshot. Update snapshot/invalidation ở Numerical/Attributes/Corrections vẫn là tích hợp sau.","",
"## Giới hạn còn giữ",""]+["- "+x for x in d["open_items"]]+["",
"Kiểm model/browser là kiểm RAM/HTML, không thay60 ca sản phẩm. Nguồn/hashes, RED/GREEN, lỗi Default đã tái hiện và các native/visual log nằm trong assets/pb07-custom. Chỉ freeze baseline kế tiếp sau user approval đúng dossier/ảnh.",""]
(W/"PB07_CUSTOM_REVIEW.md").write_text("\n".join(md),encoding="utf-8")
for start in range(0,len(caps["images"]),6):
 sheet=Image.new("RGB",(1280,596),"#edf3f1");draw=ImageDraw.Draw(sheet)
 for i,im in enumerate(caps["images"][start:start+6]):
  pic=Image.open(A/im["path"]).convert("RGB");pic.thumbnail((416,260));x=(i%3)*426+5;y=(i//3)*298+28;sheet.paste(pic,(x,y));draw.text((x,y-20),im["path"],fill="#173c48")
 sheet.save(A/("contact-"+str(start//6+1)+".png"))
def img(path,label,attr=""):return '<a href="'+h(path)+'"><img loading="lazy" src="'+h(path)+'" alt="'+h(label)+'" '+attr+'></a>'
def native(state,lang="vi"):return "assets/pb07-custom/"+state+"-"+lang+".png"
rows="".join("<tr><td><strong>"+h(f["id"])+"</strong><br>"+h(f["title"])+"</td><td>"+h(f["target_rule"])+"</td><td>"+h(f["cancel_or_failure"])+"</td><td>"+h(f["reviewed_limit"])+"<p><small>"+h(f["source"])+"</small></p></td></tr>" for f in d["functions"])
data="".join("<tr><td>"+h(x["id"])+"<br><strong>"+h(x["title"])+"</strong></td><td>"+h(x["meaning"])+"<p><small>"+h(x["source"])+"</small></p></td><td>"+h(x["units"])+"<br>"+h(x["write"])+"</td><td>"+h(x["validity"])+"</td></tr>" for x in d["data"])
audit="".join("<tr><td>"+h(x["id"])+"<br><strong>"+h(x["topic"])+"</strong></td><td>"+h(x["source"])+"<br><small>"+h(x["classification"])+"</small></td><td>"+h(x["covered"])+"</td><td>"+h(x["remaining"])+"</td></tr>" for x in d["manual_audit"])
gallery=[]
for s in d["scenarios"]:
 gallery.append('<details class="case"'+(" open" if s["id"] in ["preset-add","guard"] else "")+'><summary>'+h(s["acceptance_id"]+" · "+s["title"])+'</summary><p>'+h(s["expected"])+'</p><div class="pair">'+
  "".join('<figure><figcaption>'+lang.upper()+' · <a href="PB07-CUSTOM.html?state='+s["id"]+'&amp;lang='+lang+'">Thử tình huống</a></figcaption>'+img(native(s["id"],lang),s["title"]+" "+lang)+'</figure>' for lang in ["vi","en"])+"</div></details>")
css="""
*{box-sizing:border-box}html{scroll-behavior:smooth;scroll-padding-top:70px}body{margin:0;background:#edf3f1;color:#213f49;font:16px/1.6 'Segoe UI',Arial,sans-serif}
header,main{max-width:1530px;margin:auto;padding:25px 30px}h1{font-size:35px;line-height:1.2;margin:10px 0 16px}h2{font-size:26px;line-height:1.3;margin:0 0 18px}
a{color:#126575;text-underline-offset:3px}small,.small{font-size:14px;color:#506a73}p{margin:9px 0 15px}.eyebrow{font-size:13px;font-weight:bold;color:#256d78;letter-spacing:1px;text-transform:uppercase}
.notice{background:#fff4d9;border-left:5px solid #c18c32;padding:14px 18px}.links{display:flex;gap:13px;flex-wrap:wrap;align-items:center}.button{background:#236d79;color:white;text-decoration:none;padding:10px 16px}
nav{position:sticky;top:0;z-index:4;display:flex;gap:22px;padding:13px 25px;background:#224750;color:white;overflow:auto;white-space:nowrap}nav a{color:white;text-decoration:none}
.box{background:white;border:1px solid #cadbd6;padding:23px;margin-bottom:28px}.triple{display:grid;grid-template-columns:1fr 1fr 1fr;gap:14px}.pair{display:grid;grid-template-columns:1fr 1fr;gap:17px;align-items:start}
figure{margin:0;border:1px solid #c7d9d7;background:#f3f7f5}figcaption{padding:10px 13px;background:#e1eeeb;font-size:14px;font-weight:650}figure img{display:block;width:100%;height:auto;max-height:620px;object-fit:contain;object-position:top}
.proposal{background:#fff7e9;padding:18px;border:1px solid #e2d0ac;min-height:220px}.tablewrap{overflow:auto}table{border-collapse:collapse;width:100%;font-size:15px}td,th{border:1px solid #cadbd6;text-align:left;vertical-align:top;padding:12px}th{background:#e1eeeb}
#functions table{min-width:950px}#data table,#audit table{min-width:820px}details{border:1px solid #cadbd6;padding:13px 16px;margin:14px 0}summary{font-weight:650;cursor:pointer}details[open]>summary{border-bottom:1px solid #cadbd6;padding-bottom:10px;margin-bottom:14px}
.controls{display:none}.js .controls{display:flex;gap:10px;margin:15px 0}button{font:inherit;padding:8px 13px;background:#eff6f3;border:1px solid #9ab5b5;color:#214852;cursor:pointer}
.limits{display:grid;grid-template-columns:1fr 1fr;gap:9px 28px}button:focus-visible,a:focus-visible{outline:3px solid #bd7c24;outline-offset:2px}
@media(max-width:850px){header,main{padding:20px 14px}.triple,.pair,.limits{grid-template-columns:1fr}.box{padding:16px}h1{font-size:28px}nav{font-size:14px;padding:12px 14px}}
"""
js="""
document.documentElement.classList.add('js');
function setLang(lang){for(const e of document.querySelectorAll('[data-swap]')){const prefix=e.dataset.swap==='baseline'?'../../approved/PB07-CUSTOM/B01/layout-':'assets/pb07-custom/'+e.dataset.swap+'-';e.src=prefix+lang+'.png';e.parentElement.href=e.src;}document.getElementById('current-lang').textContent=lang.toUpperCase();}
document.getElementById('vi').onclick=()=>setLang('vi');document.getElementById('en').onclick=()=>setLang('en');
document.getElementById('expand').onclick=()=>document.querySelectorAll('.case').forEach(e=>e.open=true);
document.getElementById('collapse').onclick=()=>document.querySelectorAll('.case').forEach(e=>e.open=false);
"""
html="""<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>PB07-CUSTOM · So manual / C20 / gap02</title><style>"""+css+"""</style></head><body>
<header><p class="eyebrow">PB-GAP-02 · PB07-CUSTOM · 10/11/2026</p><h1>Preset chiều dày và bảng dữ liệu bù vật liệu</h1>
<p class="notice"><strong>Delta chưa duyệt.</strong> Child vẫn PB07-CUSTOM-B01/C20. Parent Materials đã chốt PB07-B02/C29. Default/own, editor, dirty guard và version policy được trình riêng, không tự áp bù lên part.</p>
<p>28 quy tắc · 14 nhóm dữ liệu · 22 điểm manual · 24 tình huống · 50 ảnh native Việt/Anh. Data và transaction là mẫu RAM, chưa có auth/storage/engine hoặc hardware.</p>
<div class="links"><a class="button" href="#comparison">So manual ↔ UI</a><a class="button" href="PB07-CUSTOM.html">Thử thao tác</a><a href="../../approved/PB07-CUSTOM/B01/SPEC.md">Child C20</a><a href="../../approved/PB07/B02/REVIEW.html">Parent C29</a><a href="PB07_CUSTOM_REVIEW.md">Đặc tả</a><a href="PB07_CUSTOM_REVIEW.json">JSON / hashes</a><a href="../INDEX.html">Đang trình</a></div></header>
<nav><a href="#comparison">So ảnh trực tiếp</a><a href="#details">Editor / guard</a><a href="#functions">28 quy tắc</a><a href="#data">Dữ liệu</a><a href="#audit">Đối chiếu nguồn</a><a href="#gallery">Từng tình huống</a><a href="#limits">Giới hạn / kiểm tra</a></nav><main>
<section class="box" id="comparison"><h2>Manual ↔ PB07-CUSTOM-B01 ↔ bản bổ sung</h2><p>Giữ tên/Default, ba dải bảng và Back. Thêm chạm ô, CRUD điểm, dirty guard và các trạng thái dữ liệu. Source có ví dụ0.00, draft không tự lấy chúng làm calibration thật. Nhãn chưa duyệt trong ảnh C20 là dấu vết lúc trình cũ.</p>
<div class="controls"><button id="vi">Tiếng Việt</button><button id="en">English</button><span id="current-lang">VI</span></div>
<div class="triple"><figure><figcaption>Manual · X00105 · PDF16 / in17/97</figcaption>"""+img("../../ui-reference/assets/embedded/R01/xref-00105.png","Source custom materials")+"""</figure>
<figure><figcaption>Child B01 · đã duyệt C20</figcaption>"""+img("../../approved/PB07-CUSTOM/B01/layout-vi.png","Custom approved C20",'data-swap="baseline"')+"""</figure>
<figure><figcaption>Gap02 · delta chưa duyệt</figcaption>"""+img(native("overview"),"Custom draft unknown data",'data-swap="overview"')+"""</figure></div>
<p class="small"><a href="../../ui-reference/assets/pages/R01/pdf-016.png">Toàn trang PDF16</a> · <a href="../../ui-reference/assets/pages/R01/pdf-033.png">PDF33 / preset dùng trong Attributes</a> · <a href="../../ui-reference/assets/pages/R01/pdf-064.png">PDF64 / back-gauge correction, khác bảng Custom</a>. Số PDF là trang vật lý.</p></section>
<section class="box" id="details"><h2>Editor, Default và Save là phần thiết kế bổ sung</h2><p>Manual có overview và mô tả ngắn. Chưa có ảnh popup editor/dirty guard hoặc policy Default đủ để xác minh giống hoàn toàn. Các cặp dưới đây ghi đúng khoảng thiếu nguồn.</p>
<div class="pair"><div class="proposal"><h3>Preset / điểm theo góc</h3><p>Nguồn cho thấy các cột chiều dày và bảng theo góc, có yes/no. Draft bổ sung ID điểm, thêm/sửa/xóa, validation và buffer.</p><p><strong>Chưa có ảnh popup OEM</strong> tương ứng. Popup góc/value, signed input và kiểm trùng là target proposals.</p></div><figure><figcaption>Draft · editor điểm springback</figcaption>"""+img(native("springback-edit"),"Springback point editor",'data-swap="springback-edit"')+"""</figure></div>
<div class="pair"><div class="proposal"><h3>Default / Lưu–Bỏ thay đổi–Hủy</h3><p>Ảnh nguồn có Default nhưng chưa định nghĩa fallback, ownership hoặc thời điểm ghi. Draft dùng snapshot template theo material, own cache và commit nguyên tử khi rời.</p><p>Giữ raw factor chưa xác minh unit, mọi calculatedCorrection vẫn null. Không có nội suy hay bù được áp dụng.</p></div><figure><figcaption>Draft · Back khi chưa lưu</figcaption>"""+img(native("guard"),"Unsaved guard proposal",'data-swap="guard"')+"""</figure></div></section>
<section class="box" id="functions"><h2>28 quy tắc trong scope delta</h2><p>Năm ID C20 được giữ để mô tả thay đổi, gồm Back thêm dirty guard. Không hỏi duyệt lại quy tắc giữ selected ID, các hành vi mới và điều kiện Save được trình riêng.</p><div class="tablewrap"><table><thead><tr><th>ID / mục</th><th>Quy tắc</th><th>Hủy / lỗi</th><th>Giới hạn / nguồn</th></tr></thead><tbody>"""+rows+"""</tbody></table></div></section>
<section class="box" id="data"><h2>Ownership, đơn vị và revision</h2><p>Save Custom chỉ đổi config revision. Library, material defaults và snapshot chương trình giữ nguyên. Default có snapshot version riêng, missing data không fallback0. Kiểm Min/Max áp dụng cả dữ liệu own và effective Default.</p><div class="tablewrap"><table><thead><tr><th>Nhóm</th><th>Nghĩa / source</th><th>Unit / ghi</th><th>Hợp lệ / giới hạn</th></tr></thead><tbody>"""+data+"""</tbody></table></div></section>
<section class="box" id="audit"><h2>22 điểm đối chiếu manual</h2><div class="tablewrap"><table><thead><tr><th>Điểm</th><th>Nguồn / loại</th><th>Draft đã có</th><th>Còn thiếu</th></tr></thead><tbody>"""+audit+"""</tbody></table></div></section>
<section class="box" id="gallery"><h2>24 tình huống và đường thử</h2><p>Ảnh VI/EN chụp trực tiếp native prototype. Chọn tình huống để kiểm popup/guard/record state, mở lại trang sẽ nạp fixture ban đầu. Các ca máy và sản phẩm vẫn NOT_RUN.</p><div class="controls"><button id="expand">Mở tất cả</button><button id="collapse">Thu gọn</button></div>"""+ "".join(gallery)+"""
<details><summary>Hai context profile Y đơn</summary><div class="pair"><figure><figcaption>VI overview · Y</figcaption>"""+img("assets/pb07-custom/overview-vi-single.png","VI single Y")+"""</figure><figure><figcaption>EN sample · Y</figcaption>"""+img("assets/pb07-custom/sample-en-single.png","EN single Y")+"""</figure></div></details></section>
<section class="box" id="limits"><h2>Giới hạn và bằng chứng kiểm</h2><ul class="limits">"""+ "".join("<li>"+h(x)+"</li>" for x in d["open_items"])+"""</ul>
<p><a href="assets/pb07-custom/MODEL_VALIDATION.json">Model / RED–GREEN</a> · <a href="assets/pb07-custom/BROWSER_VALIDATION.json">Browser</a> · <a href="assets/pb07-custom/CAPTURES.json">50 ảnh / SHA</a> · <a href="assets/pb07-custom/VISUAL_REVIEW.md">Ghi nhận mở ảnh</a> · <a href="PB07_CUSTOM_WORK_PLAN.md">Work plan</a></p>
<p>Không có phê duyệt mới cho Custom hoặc quyền ghi phần cứng trong hồ sơ này. Bản chốt C20/C29 giữ hiệu lực trong scope riêng.</p></section></main><script>"""+js+"</script></body></html>"
(W/"REVIEW-PB07-CUSTOM.html").write_text(html,encoding="utf-8")
print(json.dumps(dict(status="BUILT",rules=len(d["functions"]),data=len(d["data"]),manual_points=len(d["manual_audit"]),scenarios=len(d["scenarios"]),native_images=len(d["native_images"]),readiness=d["readiness"]),ensure_ascii=False))

