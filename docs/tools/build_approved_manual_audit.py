"""Generate a read-only audit report. Never writes approved packages or registry."""
from pathlib import Path
from collections import Counter
from html import escape
from urllib.parse import quote
import hashlib, importlib.util, json, os, re

ROOT=Path(__file__).resolve().parents[2]
DOCS=ROOT/"docs"
OUT=DOCS/"drafts/v0.1"
ASSETS=OUT/"assets/approved-manual-audit"
EXPECTED_TREE="1b2ce09e2757daaeec1621b7bf091aa4bd73de8d2f582e22b8193a1a134dd272"
EXPECTED_MANUAL="ac02c5bcf1e370f368a8852103f0da98cb2a8d6ebf16eb10484680dd5879e5d4"
def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest()
def inventory():
    files={p.relative_to(DOCS/"approved").as_posix():digest(p) for p in sorted((DOCS/"approved").rglob("*")) if p.is_file()}
    return files,hashlib.sha256(json.dumps(files,sort_keys=True).encode()).hexdigest()
files_before,tree_before=inventory()
if tree_before!=EXPECTED_TREE:raise RuntimeError("Approved tree differs from audit start. Stop, do not repair hashes.")
registry_path=DOCS/"APPROVALS.md"
registry_hash=digest(registry_path)
registry=json.loads(re.search(r"<!-- APPROVAL_REGISTRY -->\s*\x60{3}json\s*(.*?)\s*\x60{3}",registry_path.read_text(encoding="utf-8"),re.S)[1])
spec=importlib.util.spec_from_file_location("verify_approvals",DOCS/"tools/verify_approvals.py")
verifier=importlib.util.module_from_spec(spec)
spec.loader.exec_module(verifier)
verification=verifier.verify(DOCS)
if verification["status"]!="PASS":raise RuntimeError(json.dumps(verification,ensure_ascii=False))
findings_path=ASSETS/"FINDINGS.json"
data=json.loads(findings_path.read_text(encoding="utf-8"))
curated={s["id"]:s for s in data["screens"]}
manual=DOCS/"references/manuals/cybtouch-v16.pdf"
if digest(manual)!=EXPECTED_MANUAL:raise RuntimeError("Pinned R01 manual mismatch")
active_paths=set()
screens=[]
for entry in registry["screens"]:
    manifest=DOCS/entry["baseline"]
    active_paths.add(manifest.resolve())
    baseline=json.loads(manifest.read_text(encoding="utf-8"))
    row=dict(curated[entry["id"]])
    row.update(baseline_id=baseline["baseline_id"],baseline_path=manifest.relative_to(ROOT).as_posix(),
        manifest_sha256=digest(manifest),decision=baseline["approval"]["decision"],
        function_count=len(baseline["functions"]),artifact_count=len(baseline["artifacts"]),
        full_manual_parity=baseline.get("full_manual_parity","UNDECLARED"),
        implementation_verified=baseline["implementation_verified"],functions=baseline["functions"],
        package=manifest.parent.relative_to(ROOT).as_posix())
    row["links"]={name:(manifest.parent/name).relative_to(ROOT).as_posix()
        for name in ["SPEC.md","REVIEW.html","FUNCTIONS.json","MANUAL_AUDIT.json","DATA_SOURCES.md"] if (manifest.parent/name).exists()}
    screens.append(row)
assert len(screens)==22 and sum(s["function_count"] for s in screens)==450
packages=[]
for path in sorted((DOCS/"approved").rglob("BASELINE.json")):
    baseline=json.loads(path.read_text(encoding="utf-8"))
    errors=[]
    for artifact in baseline["artifacts"]:
        p=(path.parent/artifact["path"]).resolve()
        if not p.is_relative_to(path.parent.resolve()):errors.append("Artifact escapes package: "+artifact["path"])
        elif not p.is_file() or digest(p).upper()!=artifact["sha256"].upper():errors.append("Missing or changed artifact: "+artifact["path"])
    packages.append(dict(baseline_id=baseline["baseline_id"],path=path.relative_to(ROOT).as_posix(),
        active=path.resolve() in active_paths,artifacts=len(baseline["artifacts"]),status="FAIL" if errors else "PASS",errors=errors))
assert len(packages)==25 and all(p["status"]=="PASS" for p in packages),packages
catalogue=DOCS/"ui-reference/SCREEN_CATALOG.md"
groups=[]
for line in catalogue.read_text(encoding="utf-8").splitlines():
    if not line.startswith("| [CT-"):continue
    cols=[c.strip() for c in line.split("|")[1:-1]]
    gid,rel=re.match(r"\[([^\]]+)\]\(([^)]+)\)",cols[0]).groups()
    mapping,status,conclusion=data["manual_crosswalk"][gid]
    groups.append(dict(id=gid,title=cols[1],purpose=cols[2],pages=[int(n) for n in re.findall(r"\d+",cols[3])],
        availability=cols[4],source=(catalogue.parent/rel).relative_to(ROOT).as_posix(),
        screens=mapping,status=status,conclusion=conclusion))
assert len(groups)==30
visuals=json.loads((ASSETS/"VISUAL_SELECTION.json").read_text(encoding="utf-8"))
assert len(visuals)==21
for item in visuals:assert digest(ROOT/item["image"])==item["sha256"]
data["screens"]=screens
data["source_groups"]=groups
data["integrity"]=dict(active_registry_verification=verification,packages=packages,
    historical=[p["baseline_id"] for p in packages if not p["active"]],protected_file_count=len(files_before),
    protected_tree_sha256=tree_before,protected_files=files_before,approvals_sha256=registry_hash,
    manual_sha256=digest(manual),findings_sha256=digest(findings_path),catalogue_sha256=digest(catalogue),
    manual_parity_counts=dict(Counter(str(s["full_manual_parity"]) for s in screens)),
    source_group_counts=dict(Counter(g["status"] for g in groups)))
data["visual_selection"]=visuals
data["visual_source_overrides"]={"PB03":57}
data["product_verification"]=dict(implementation_verified_count=sum(s["implementation_verified"] for s in screens),
    product_acceptance="60 NOT_RUN per current documents. Not executed in this audit.",
    behavior_execution="Not part of this read-only dossier audit")
def h(value):return escape(str(value),quote=True)
def href(path):return quote(os.path.relpath(ROOT/path,OUT).replace("\\","/"),safe="/:#")
def link(path,label):return '<a href="'+href(path)+'">'+h(label)+"</a>"
def pages(numbers):return " · ".join('<a href="../../references/manuals/cybtouch-v16.pdf#page='+str(n)+'">PDF '+str(n)+"</a>" for n in numbers)
def refs(ids):return " · ".join('<a href="#screen-'+h(s)+'">'+h(s)+"</a>" for s in ids)
def package_links(s):return " · ".join(link(path,name.replace(".md","").replace(".json","")) for name,path in s["links"].items())
def stringify(value):
    if isinstance(value,list):return ", ".join(map(str,value))
    if isinstance(value,dict):return json.dumps(value,ensure_ascii=False)
    return str(value)
priorities=[]
for g in data["gaps"]:
    priorities.append('<article class="gap"><p class="eyebrow">'+h(g["id"]+" · "+g["type"])+"</p><h3>"+h(g["title"])+"</h3><p>"+h(g["finding"])+
        '</p><p class="next"><strong>Việc còn lại</strong> '+h(g["next"])+'</p><p class="small">'+refs(g["screens"])+"<br>"+pages(g["pages"])+"</p></article>")
inventory_rows=[]
for s in screens:
    search=s["id"]+" "+s["title"]+" "+s["covered"]+" "+s["gaps"]+" "+s["reconciliation"]
    inventory_rows.append('<tr data-item="screen" data-search="'+h(search)+'"><td><strong id="screen-'+h(s["id"])+'">'+h(s["id"])+
        "</strong><br>"+h(s["title"])+'<p class="small">'+h(s["baseline_id"]+" · "+s["decision"])+"<br>"+str(s["function_count"])+" mục chức năng</p>"+
        package_links(s)+"</td><td>"+h(s["covered"])+'</td><td class="remaining">'+h(s["gaps"])+"</td><td>"+h(s["reconciliation"])+
        '<p class="small">'+pages(s["pages"])+"</p></td></tr>")
source_rows=[]
for g in groups:
    source_rows.append("<tr><td>"+link(g["source"],g["id"])+"<br><strong>"+h(g["title"])+'</strong><p class="small">'+h(g["availability"])+
        "</p></td><td>"+pages(g["pages"])+'</td><td><span class="badge">'+h(g["status"])+"</span><p>"+h(g["conclusion"])+"</p>"+refs(g["screens"])+"</td></tr>")
by_screen={s["id"]:s for s in screens}
comparisons=[]
for item in sorted(visuals,key=lambda i:(i["id"]!="PB07",i["id"]!="PB12",i["id"])):
    sid=item["id"];s=by_screen[sid]
    page=data["visual_source_overrides"].get(sid,item["pdf_page"])
    source_image="docs/ui-reference/assets/pages/R01/pdf-"+f"{page:03}"+".png"
    assert (ROOT/source_image).exists()
    note="Cặp ảnh đại diện, mở ảnh gốc để đọc chi tiết."
    if sid.startswith("PB11-P"):note+=" Ảnh nguồn có montage hoặc phần bị che, không suy chữ từ vùng không đọc được."
    if sid=="PB04":note+=" Overview nguồn chỉ là thumbnail trong Screen Map, không xác minh được mọi nhãn."
    if sid=="NAV-MENU":note+=" Ảnh bên phải là artifact comparison-service đã chốt của NAV-MENU."
    if sid=="PB03":note+=" PDF 57 minh họa Bend List và extra numerical bend của VisiTouch."
    comparisons.append('<details class="comparison" id="compare-'+h(sid)+'"'+(' open' if sid=="PB07" else '')+'><summary>'+h(sid+" · "+s["title"])+
        ' <span class="small">So manual ↔ bản đã duyệt</span></summary><p class="small">'+h(note)+'</p><div class="pair"><figure><figcaption>Manual R01 · PDF '+
        str(page)+' · <a href="'+href(source_image)+'">Mở ảnh nguồn</a></figcaption><a href="'+href(source_image)+'"><img loading="lazy" src="'+href(source_image)+
        '" alt="Trang nguồn R01 PDF '+str(page)+'"></a></figure><figure><figcaption>'+h(s["baseline_id"])+' · <a href="'+href(item["image"])+
        '">Mở ảnh đã duyệt</a></figcaption><a href="'+href(item["image"])+'"><img loading="lazy" src="'+href(item["image"])+
        '" alt="'+h(sid)+' đã duyệt"></a></figure></div><p><strong>Điểm còn thiếu</strong> '+h(s["gaps"])+"</p><p>"+package_links(s)+"</p></details>")
rules=[]
for s in screens:
    for f in s["functions"]:
        title=f.get("title") or f.get("label") or f.get("element") or f["id"]
        source=f.get("source") or f.get("source_pages") or f.get("sources") or "Xem SPEC và function gốc."
        extras=[]
        for field in ["reviewed_limit","open_evidence","source_conditions","implementation_gate","gate","deferred","limits"]:
            if f.get(field):extras.append("<dt>"+h(field)+"</dt><dd>"+h(stringify(f[field]))+"</dd>")
        rules.append('<details class="rule" data-item="rule" data-search="'+h(s["id"]+" "+json.dumps(f,ensure_ascii=False))+'"><summary>'+
            h(s["id"]+" / "+f["id"]+" · "+title)+'</summary><p class="small">'+h(s["baseline_id"]+" · "+f["decision"])+"</p><p>"+h(f["target_rule"])+
            '</p><dl><dt>Nguồn ghi trong baseline</dt><dd>'+h(stringify(source))+"</dd>"+"".join(extras)+"</dl><p>"+link(s["baseline_path"],"Manifest gốc có hiệu lực")+"</p></details>")
uncertainties="".join("<tr><td>"+h(name)+"</td><td>"+h(source)+"</td><td>"+h(finding)+"</td></tr>" for name,source,finding in data["source_uncertainties"])
style="""
:root{color-scheme:light;--ink:#183a43;--muted:#526b73;--line:#ccdcd9;--accent:#176d76}
*{box-sizing:border-box}html{scroll-behavior:smooth;scroll-padding-top:90px}
body{margin:0;background:#edf3f1;color:var(--ink);font:16px/1.65 'Segoe UI',Arial,sans-serif}
main,header{max-width:1460px;margin:auto;padding:28px 34px}h1{font-size:clamp(28px,3vw,44px);line-height:1.2;margin:10px 0 20px}
h2{font-size:27px;line-height:1.3;margin:0 0 18px}h3{font-size:20px;line-height:1.4;margin:5px 0 12px}
a{color:#116479;text-underline-offset:3px}p{margin:10px 0 14px}.small{font-size:14px;color:var(--muted)}
.eyebrow{font-size:13px;font-weight:700;text-transform:uppercase;letter-spacing:1px;color:var(--accent)}
.verdict{background:#fff6dd;border-left:5px solid #c28a27;padding:18px 22px;font-size:19px}
.cards{display:grid;grid-template-columns:repeat(4,1fr);gap:12px;margin:20px 0}.card{background:white;border:1px solid var(--line);padding:16px}.card strong{font-size:31px;display:block}
nav{position:sticky;top:0;z-index:4;background:#183a43;display:flex;gap:22px;padding:14px 25px;overflow-x:auto;white-space:nowrap}
nav a{color:white;text-decoration:none}section{margin:0 0 35px;padding:24px;background:white;border:1px solid var(--line)}
.gaps{display:grid;grid-template-columns:1fr 1fr;gap:18px}.gap{padding:18px;border:1px solid var(--line);border-top:4px solid #c28a27}
.next{background:#f3f7f6;padding:12px}.tablewrap{overflow-x:auto}table{border-collapse:collapse;width:100%;font-size:15px}
th,td{text-align:left;vertical-align:top;padding:14px;border:1px solid var(--line)}th{background:#e7f0ee}
#inventory table{min-width:1020px}#inventory td:first-child{width:20%}#inventory td:nth-child(2){width:22%}
.remaining{background:#fffaf0}.badge{display:inline-block;background:#f8edcf;color:#775511;font-weight:bold;font-size:12px;padding:3px 8px}
details{border:1px solid var(--line);margin:12px 0;padding:13px 16px}summary{cursor:pointer;font-weight:650}summary .small{font-weight:400;margin-left:10px}
details[open]>summary{padding-bottom:10px;border-bottom:1px solid var(--line)}.pair{display:grid;grid-template-columns:1fr 1fr;gap:18px;align-items:start}
figure{margin:12px 0;background:#f4f7f6;border:1px solid var(--line)}figcaption{padding:10px;font-size:14px;background:#e7f0ee}
figure img{display:block;width:100%;height:auto;max-height:680px;object-fit:contain;object-position:top}
.controls{display:none;background:#eaf2ef;padding:14px;margin-bottom:15px}.js .controls{display:flex;align-items:center;gap:12px;flex-wrap:wrap}
input{font:inherit;padding:10px;border:1px solid #8daaa6;min-width:240px;max-width:100%}
button{font:inherit;padding:8px 14px;background:white;border:1px solid #8daaa6;cursor:pointer}
dl{display:grid;grid-template-columns:180px 1fr;font-size:14px;gap:7px}dt{font-weight:bold}dd{margin:0;overflow-wrap:anywhere}
code{overflow-wrap:anywhere}li{margin:7px 0}[hidden]{display:none!important}
@media(max-width:760px){header,main{padding:20px 14px}section{padding:18px 14px}.cards{grid-template-columns:1fr 1fr}.gaps,.pair{grid-template-columns:1fr}nav{font-size:14px;padding:12px 14px;gap:17px}dl{grid-template-columns:1fr}dd{margin-bottom:10px}.controls input{min-width:0;width:100%}}
@media print{nav,.controls{display:none!important}body{background:white}header,main{max-width:none;padding:0}section{break-inside:avoid}.pair img{max-height:400px}}
"""
javascript="""
document.documentElement.classList.add('js');
const normalize = text => text.toLowerCase().normalize('NFD').replace(/[\\u0300-\\u036f]/g,'').replace(/đ/g,'d');
for(const field of document.querySelectorAll('[data-filter]')){
 const kind=field.dataset.filter, items=[...document.querySelectorAll('[data-item="'+kind+'"]')];
 const update=()=>{const q=normalize(field.value.trim());let count=0;
 for(const item of items){item.hidden=!normalize(item.dataset.search).includes(q);if(!item.hidden)count++;}
 document.getElementById(kind+'-count').textContent=count+' / '+items.length;
 };
 field.addEventListener('input',update);update();
}
document.getElementById('expand-comparisons').addEventListener('click',()=>document.querySelectorAll('.comparison').forEach(e=>e.open=true));
document.getElementById('collapse-comparisons').addEventListener('click',()=>document.querySelectorAll('.comparison').forEach(e=>e.open=false));
"""
html="""<!doctype html><html lang="vi"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Rà soát toàn bộ approved với manual · Pressbrake</title><style>"""+style+"""</style></head><body>
<header><p class="eyebrow">Pressbrake · Rà soát hồ sơ · 09/11/2026</p>
<h1>Danh sách đã duyệt đã đầy đủ so với manual chưa?</h1>
<div class="verdict"><strong>Chưa đầy đủ so với toàn bộ manual.</strong> Cả 12 nhóm PB01–PB12 đã hoàn tất duyệt thiết kế trong phạm vi từng baseline. Hồ sơ vẫn có chức năng chỉ đọc, trang đích chưa dựng, phần đã để sau và các phụ thuộc kỹ thuật chưa hoàn thành.</div>
<div class="cards"><div class="card"><strong>22</strong>gói đang có hiệu lực</div><div class="card"><strong>450</strong>mục function đích được kiểm kê</div><div class="card"><strong>30</strong>nhóm tham chiếu manual</div><div class="card"><strong>3</strong>gói lịch sử giữ nguyên</div></div>
<p>Đối chiếu catalogue nguồn cho thấy <strong>16 nhóm có thiết kế một phần, 4 nhóm chỉ có đường vào và 10 nhóm để sau</strong>. Đây là phân loại theo nhóm tài liệu, không phải phần trăm hoàn thành.</p>
<p class="small">Nguồn R01 · VisiTouch Series/CybTouch 15PS Win · V1.6 · January 2024. Số PDF là trang vật lý.
<a href="../../APPROVALS.md">Sổ duyệt</a> · <a href="../../references/manuals/cybtouch-v16.pdf">Manual</a> · <a href="APPROVED_MANUAL_AUDIT.json">Dữ liệu và bằng chứng kiểm tra</a> · <a href="../../../OPEN-REVIEW.html">Điểm mở project</a></p></header>
<nav aria-label="Mục báo cáo"><a href="#gaps">Phần còn thiếu</a><a href="#comparison">So ảnh trực tiếp</a><a href="#inventory">22 gói hiện hành</a><a href="#sources">30 nhóm manual</a><a href="#rules">450 mục chức năng</a><a href="#method">Bằng chứng và giới hạn</a></nav><main>
<section id="gaps"><h2>Phần còn thiếu và thứ tự xử lý đề xuất</h2>
<p>G01 và G03–G08 liên quan đến hoàn thiện luồng Numerical, dữ liệu hoặc bằng chứng. G02 cần quyết định các trang dịch vụ nào thuộc sản phẩm đầu. G09 giữ backlog đã để sau hoặc khác cấu hình. G10 là bước triển khai và nghiệm thu sau thiết kế. Báo cáo này không mở thêm scope đã duyệt.</p><div class="gaps">"""+ "".join(priorities)+"""</div></section>
<section id="comparison"><h2>Manual ↔ UI đã duyệt</h2>
<p>21 cặp ảnh đại diện, chọn đúng package active. PB07 được mở sẵn để thấy rõ các thao tác thêm/sửa/xóa còn khóa. PB11 parent chỉ là phạm vi điều hướng, không có ảnh trang độc lập. Các cặp khác mở bằng tên trang bên dưới.</p><p class="small">Ảnh native được giữ nguyên từ lúc trình duyệt. Nhãn “chưa duyệt” còn nằm trong một số ảnh là dấu vết lịch sử, trạng thái hiện hành theo package và APPROVALS.md.</p>
<div class="controls"><button id="expand-comparisons">Mở tất cả cặp ảnh</button><button id="collapse-comparisons">Thu gọn tất cả</button></div>"""+ "".join(comparisons)+"""</section>
<section id="inventory"><h2>Rà từng gói đang có hiệu lực</h2><p>Cột thứ hai ghi thiết kế đã duyệt. Cột thứ ba ghi phần chưa bao phủ toàn bộ nguồn hoặc còn phụ thuộc. Cột cuối hòa giải các quyết định cũ với lần duyệt sau.</p>
<div class="controls"><label for="screen-filter">Tìm trang hoặc nội dung</label><input id="screen-filter" data-filter="screen" placeholder="Ví dụ PB07, Transfer, force"><output id="screen-count"></output></div>
<div class="tablewrap"><table><thead><tr><th>Gói / phạm vi tham chiếu</th><th>Đã có trong thiết kế</th><th>Phần chưa đầy đủ</th><th>Quyết định đã hòa giải / nguồn</th></tr></thead><tbody>"""+ "".join(inventory_rows)+"""</tbody></table></div></section>
<section id="sources"><h2>Đối chiếu toàn bộ 30 nhóm catalogue manual</h2><p>Catalogue gồm màn hình, thành phần dùng chung và trạng thái, không tương ứng 30 cửa sổ độc lập. Tính năng chỉ có trên VisiTouch hoặc cần cơ khí khác được ghi riêng. Các nhãn “chưa duyệt” trong catalogue nguồn là lịch sử, baseline hiện hành do APPROVALS.md chọn.</p>
<div class="tablewrap"><table><thead><tr><th>Nhóm nguồn / điều kiện</th><th>Trang nguồn</th><th>Kết luận / gói đích liên quan</th></tr></thead><tbody>"""+ "".join(source_rows)+"""</tbody></table></div></section>
<section id="uncertainties"><h2>Các khoảng thiếu bằng chứng OEM cần giữ rõ</h2><p>Quy tắc đích đã được duyệt vẫn có hiệu lực. Những điểm dưới đây không tự trở thành bằng chứng rằng OEM có cùng hành vi.</p>
<div class="tablewrap"><table><thead><tr><th>Điểm cần xác minh</th><th>Nguồn</th><th>Giới hạn</th></tr></thead><tbody>"""+uncertainties+"""</tbody></table></div>
<p>A47 của PB01 đã có target route ở MS01/C28. Các dialog PB02 đã có C21. Editor giới hạn PB03 đã có C26. Không tính các mục này thành thiết kế cần hỏi duyệt lại. Service → Logs giữ trang riêng với Messages. Counter trong Attributes chưa thay Statistics, file manager chưa thay Transfer/Backup.</p></section>
<section id="rules"><h2>Tra cứu 450 mục chức năng từ baseline hiện hành</h2><p>Trích nguyên target_rule, decision và giới hạn trong manifest đã ghim. Các câu chờ duyệt hoặc đề xuất trong snapshot cũ cần đọc cùng cột hòa giải ở bảng 22 gói. Danh sách này là kiểm kê thiết kế, không là kết quả chạy 450 phép thử.</p>
<div class="controls"><label for="rule-filter">Tìm ID, quy tắc hoặc gate</label><input id="rule-filter" data-filter="rule" placeholder="Ví dụ CR11, A47, storage"><output id="rule-count"></output></div>"""+ "".join(rules)+"""</section>
<section id="method"><h2>Phương pháp, tính nguyên vẹn và giới hạn kiểm tra</h2>
<p>"""+h(data["method"]["scope"])+"</p><p>"+h(data["method"]["visual"])+"</p><p>"+h(data["method"]["prior_source_reading"])+"""</p>
<ul><li>Chọn 22 entry theo APPROVALS.md, kiểm bằng verify_approvals.py trước khi sử dụng, kết quả PASS.</li>
<li>Kiểm nội bộ artifact của đủ 25 package, kết quả PASS. PB05-B01, PB09-B01 và PB09-B02 là lịch sử, không dùng làm chuẩn hiện hành.</li>
<li>Giữ nguyên 1.059 file trong docs/approved và giữ nguyên APPROVALS.md. Hash toàn cây được ghi trong JSON bằng chứng.</li>
<li>7 manifest ghi full_manual_parity=false, 15 manifest không khai báo. Giá trị thiếu không được hiểu là true.</li>
<li>Cả 22 manifest ghi implementation_verified=false. 60 ca nghiệm thu sản phẩm đang NOT_RUN theo hồ sơ. Lượt rà này không chạy nghiệm thu sản phẩm hoặc kiểm máy.</li>
<li>Ảnh nguồn mới đã mở trong lượt rà gồm PDF 11, 14–16, 20–22, 38, 42, 57, 63, 65–67. Bốn contact sheet chứa 21 ảnh đích đại diện đã được mở để rà. Danh sách và SHA có trong dữ liệu bằng chứng.</li></ul>
<p>Ưu tiên tiếp theo đề xuất là đóng thiếu sót trong Numerical/air bending, bắt đầu từ vật liệu, trường dụng cụ và policy thiết lập cần cho bộ tính. Các nhánh đồ họa, Batch, Stations và cơ khí phụ giữ kế hoạch riêng theo cấu hình.</p>
<p>"""+link("docs/drafts/v0.1/APPROVED_MANUAL_AUDIT.json","JSON bằng chứng và kiểm kê")+" · "+link("docs/drafts/v0.1/assets/approved-manual-audit/FINDINGS.json","Nhận xét có cấu trúc")+" · "+link("docs/drafts/v0.1/assets/approved-manual-audit/BROWSER_VALIDATION.json","Kiểm tra báo cáo trên trình duyệt")+""" · <a href="../../ui-reference/SCREEN_CATALOG.md">Catalogue nguồn</a></p>
</section></main><script>"""+javascript+"</script></body></html>"
(OUT/"APPROVED_MANUAL_AUDIT.html").write_text(html,encoding="utf-8")
files_after,tree_after=inventory()
assert files_before==files_after and tree_after==tree_before
assert digest(registry_path)==registry_hash
data["integrity"]["unchanged_after_report_generation"]=True
(OUT/"APPROVED_MANUAL_AUDIT.json").write_text(json.dumps(data,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
print(json.dumps(dict(status="PASS",active_packages=len(screens),historical_packages=3,functions=sum(s["function_count"] for s in screens),
    source_groups=len(groups),group_counts=data["integrity"]["source_group_counts"],comparisons=len(visuals),
    protected_files=len(files_after),tree_sha256=tree_after,report="docs/drafts/v0.1/APPROVED_MANUAL_AUDIT.html"),ensure_ascii=False))

