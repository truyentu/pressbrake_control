from pathlib import Path
from html import escape
import hashlib,json,re,runpy
D=Path(__file__).resolve().parents[1];O=D/'drafts/v0.1'
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest().upper()
assert runpy.run_path(str(D/'tools/verify_approvals.py'))['verify'](D)['status']=='PASS'
protected={p:sha(p) for p in (D/'approved').rglob('*') if p.is_file()}
_registry=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',(D/'APPROVALS.md').read_text(encoding='utf-8'),re.S).group(1))
assert not any(e['id']=='NAV-MENU' and e['layout']=='APPROVED' for e in _registry['screens']), 'NAV-MENU is approved. Do not replay the old generator; follow the change/approval process.'

nodes=[]
def node(id,label,path,pages,evidence,meaning,gap,view=None,image=None,gate='PROPOSED_STRUCTURE'):
    nodes.append(dict(id=id,label=label,path=path,pdf_pages=pages,evidence=evidence,meaning=meaning,current_draft=gap,draft_view=view,source_image=image,gate=gate))
node('manual','Manual movement','Menu → Manual movement',[11,12,22],'Screen Map và đường dẫn chữ PDF22','Trang di chuyển trục bằng tay. Ở mốc đầu chỉ mô phỏng.','Có PB09 draft; chỉ entry point từ main được duyệt, layout/chính sách jog chưa duyệt.','manual','../../ui-reference/assets/embedded/R01/xref-00161.png','ENTRY_APPROVED_PB01_ONLY')
node('more','…','Menu → …',[11,12],'Hàng … trong X00045 và mũi tên Screen Map','Mở tầng menu bổ sung; không phải một trang nghiệp vụ.','Demo cũ chưa có tầng …; đang đưa ra để duyệt cấu trúc.')
node('quit','Quit','Menu → Quit',[11,12],'Có nhãn trong ảnh menu; không có mô tả đích trong phần đã rà','Chưa gán nghĩa đóng menu, thoát ứng dụng hay về màn khác.','Demo cũ không có; cần xác minh nghĩa và hành vi trước khi nối.',gate='OPEN_QUIT_SEMANTICS')
node('preferences','User preferences','Menu → … → User preferences',[11,14,15,16,17,18,19,20,21],'Đường dẫn chữ PDF14; montage và mô tả từng thiết lập','Mở nhóm User preferences; nguồn có bốn trang cơ bản và hai trang cấu hình thêm.','Có một PB11 draft; chưa phản ánh đủ các trang nguồn.','preferences','../../ui-reference/assets/embedded/R01/xref-00080.png')
node('service','Service','Menu → … → Service',[11,23,27,28],'Screen Map; đường dẫn các trang con có chữ trong manual','Mở tầng menu bảo trì. Đây là menu chọn trang, không phải một màn cấu hình duy nhất.','Demo cũ chưa có tầng Service.')
node('transfer','Transfer','Menu → … → Transfer',[11,24,25,26],'Đường dẫn chữ PDF24; mô tả gói Export/Import','Chuyển các nhóm dữ liệu bằng package; khác File management và Backup machine parameters.','Chưa có draft. Hình Transfer trong map PDF11 là trình duyệt thư mục; PDF24 mô tả package từ software V3, cần theo đúng phiên bản khi dựng trang.',image='../../ui-reference/assets/pages/R01/pdf-024.png')
node('parameters','Parameters','Menu → … → Service → Parameters',[11],'Screen Map: mũi tên từ Parameters tới màn nhập password','Chỉ xác nhận entry point và password gate được vẽ. Chưa có danh sách tham số hoặc giao diện sau đăng nhập.','Chưa có draft; không tự tạo danh sách machine parameters từ ảnh thu nhỏ.',image='../../ui-reference/assets/embedded/R01/xref-00036.png',gate='OPEN_PARAMETER_SCHEMA_AND_ACCESS')
node('information','Information','Menu → … → Service → Information',[11,23],'Đường dẫn chữ PDF23 và ảnh Information','Hiển thị thông tin/phiên bản phần mềm. Dữ liệu vendor không dùng làm thông tin máy đích.','Chưa có draft.',image='../../ui-reference/assets/embedded/R01/xref-00182.png')
node('statistics','Statistics','Menu → … → Service → Statistics',[11,27],'Đường dẫn chữ PDF27 và ảnh bộ đếm','Hiển thị các bộ đếm thống kê; nội dung/cách tích lũy trên máy đích cần đặc tả.','Chưa có draft.',image='../../ui-reference/assets/pages/R01/pdf-027.png')
node('logs','Logs','Menu → … → Service → Logs',[11],'Chỉ có nhãn Logs trong menu Service của Screen Map','Nhận diện được một mục menu; chưa đủ ảnh trang đích hoặc hành vi để tái hiện.','Chưa có draft; không coi PB12 Messages là Logs và không tự nối chung.',image='../../ui-reference/assets/embedded/R01/xref-00036.png',gate='OPEN_LOGS_DESTINATION')
node('backup','Backup and Restore','Menu → … → Service → Backup and Restore',[11,28],'Đường dẫn chữ PDF28; nội dung backup được nêu rõ','Backup/Restore cấu hình máy. Nguồn nói KHÔNG bao gồm parts/tools; chúng đi qua Transfer.','Chưa có draft. Phạm vi sao lưu/khôi phục đích và quyền chưa chốt.',image='../../ui-reference/assets/pages/R01/pdf-028.png')
node('pref1','User preference 1','Menu → … → User preferences → trang 1',[11,14,15,16],'Montage PDF11/14 và mô tả bằng chữ','Ngôn ngữ, đơn vị, hiển thị trục, Materials, BDC correction và vị trí menu.','Có PB11 một trang giản lược; chưa đối chiếu đủ trang 1.','preferences','../../ui-reference/assets/embedded/R01/xref-00080.png')
node('pref2','User preference 2','Menu → … → User preferences → trang 2',[11,17,18],'Montage và mô tả bằng chữ','Các tùy chọn trace, retraction, đồng hồ, hiển thị nút Up… Không tự sao hành vi máy thủy lực sang servo.','Chưa có bản phác trang 2.',image='../../ui-reference/assets/embedded/R01/xref-00080.png')
node('pref3','User preference 3','Menu → … → User preferences → trang 3',[11,18,19],'Montage và mô tả bằng chữ','Program counter mode, Show L first, indexation aids, recalculation và retraction behavior.','Chưa có bản phác trang 3.',image='../../ui-reference/assets/embedded/R01/xref-00080.png')
node('pref4','User preference 4','Menu → … → User preferences → trang 4',[11,14],'Ảnh montage có Working directories và đường dẫn mặc định','Xác nhận có trang thư mục làm việc; không suy toàn bộ field bị che.','Chưa có bản phác trang 4; cần đặc tả storage/runtime đích.',image='../../ui-reference/assets/embedded/R01/xref-00080.png')
node('materials','Materials','Menu → … → User preferences → Materials',[11,15,16],'Đường dẫn nhánh trên map và chữ PDF15–16','Mở thư viện vật liệu; nguồn yêu cầu level 2. Phân quyền máy đích chưa được chốt.','Có PB07 draft, chưa duyệt.','materials','../../ui-reference/assets/pages/R01/pdf-015.png')
node('clock','Set clock','Menu → … → User preferences → Set clock',[11,18],'Mũi tên trên map và chữ PDF18','Mở màn chọn ngày/giờ, chọn trường rồi tăng/giảm.','Chưa có draft.',image='../../ui-reference/assets/embedded/R01/xref-00131.png')
node('columns','Bend list columns configuration','Menu → … → User preferences → cấu hình cột Bend list',[11,20],'PDF20: customization not available on CybTouch','Trang cấu hình cột thuộc khả năng VisiTouch trong nguồn. Không đồng nghĩa Bend List không có trên CybTouch.','Chưa có draft; chưa chọn đưa customization này vào bản đầu.',image='../../ui-reference/assets/embedded/R01/xref-00146.png',gate='SOURCE_VISITOUCH_ONLY_SCOPE_OPEN')
node('buttons','Bending pages buttons configuration','Menu → … → User preferences → cấu hình nút',[11,21],'PDF21: customization not available on CybTouch','Trang cấu hình nút thuộc VisiTouch. Không suy toàn bộ nút OEM đã được xác minh.','Chưa có draft; scope đích chưa chốt.',image='../../ui-reference/assets/embedded/R01/xref-00155.png',gate='SOURCE_VISITOUCH_ONLY_SCOPE_OPEN')
menus={
 'root':dict(title='Menu chính',parent=None,items=['manual','more','quit'],source='../../ui-reference/assets/embedded/R01/xref-00045.png',source_size=[866,486],crop=[0,0,866,486],top=572),
 'more':dict(title='Menu → …',parent='root',items=['preferences','service','transfer'],source='../../ui-reference/assets/embedded/R01/xref-00036.png',source_size=[1354,1844],crop=[11,313,313,177],top=572),
 'service':dict(title='Menu → … → Service',parent='more',items=['parameters','information','statistics','logs','backup'],source='../../ui-reference/assets/embedded/R01/xref-00036.png',source_size=[1354,1844],crop=[11,1311,313,177],top=444)
}
edges=[dict(source='main-menu-button',target='root')]
for mid,m in menus.items():
    edges += [dict(source=mid,target=i) for i in m['items']]
edges += [dict(source='preferences',target=f'pref{i}') for i in range(1,5)]
edges += [dict(source='pref1',target='materials'),dict(source='pref2',target='clock'),dict(source='preferences',target='columns'),dict(source='preferences',target='buttons')]
data=dict(status='PROPOSED_NOT_APPROVED',source_revision='R01 V1.6 Jan 2024',menus=menus,nodes=nodes,edges=edges,source_is_not_target_approval=True,contextual_menu=True,return_policy=dict(status='PROPOSED',rule='Back returns to previous menu or calling page and preserves part/bend context. Closing menu preserves context. Do not map Quit to Back or Stop.',source_limit='Small return arrows are visible in the map. Exact exit gestures for every page are not fully described; target policy is not yet approved.'),existing_prototype_audit=dict(menu_items=['Thủ công → manual','Chương trình → programs','Cài đặt → preferences','Thông báo → messages'],finding='Only Manual matches the source root destination. Programs and Messages are extra shortcuts; Preferences is flattened across the missing … tier. No …/Service/Transfer hierarchy exists. Keep current prototype as historical draft, not authority.'),sources=[dict(path=p,sha256=sha(D/p)) for p in ['references/manuals/cybtouch-v16.pdf','ui-reference/assets/embedded/R01/xref-00036.png','ui-reference/assets/embedded/R01/xref-00045.png']])
(O/'NAVIGATION_STRUCTURE.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
md='''# Cấu trúc điều hướng từ nút Menu — đối chiếu manual

Trạng thái: **PROPOSED_NOT_APPROVED** cho cây đích. Nguồn đã kiểm tra từ ảnh, chưa chạy phần mềm hãng. [APPROVALS.md](../../APPROVALS.md) vẫn chọn bản có hiệu lực: PB01 và component menu theo tên chương trình đã duyệt, toàn bộ menu hệ thống bên dưới chưa được duyệt tự động.

[Mở bản so sánh và thử các tầng menu](REVIEW-NAVIGATION.html). File máy đọc: [NAVIGATION_STRUCTURE.json](NAVIGATION_STRUCTURE.json).

## Ba cửa vào cần phân biệt

1. Tên chương trình → menu Part: Save/Save as/New/Load/Delete/X/Group/Batch. Component PB02-PART-MENU-B01 đã duyệt.
2. Nút Menu dưới trái → cây menu ngữ cảnh Manual/…/Quit và các nhánh cài đặt/bảo trì. Đây là phần đang rà.
3. Vùng Status, icon dao/cối, Corrections, Attributes và Bend List là các cửa vào khác từ mainpage; không tự đưa tất cả thành mục của cùng một menu. Xem [Screen Map PDF10](../../ui-reference/assets/pages/R01/pdf-010.png).

## Cây nguồn đã xác nhận

```text
Menu (góc dưới trái; thay theo trang/ngữ cảnh)
├─ Manual movement → Manual page (PB09 draft)
├─ …
│  ├─ User preferences (PB11 draft chưa đủ các trang nguồn)
│  │  ├─ User preference 1–4
│  │  ├─ Materials → PB07 draft
│  │  ├─ Set clock → chưa có draft
│  │  ├─ Bend list columns configuration [VisiTouch; không có customization trên CybTouch]
│  │  └─ Bending pages buttons configuration [VisiTouch; không có customization trên CybTouch]
│  ├─ Service (menu)
│  │  ├─ Parameters → có password gate trên map; thiếu parameter schema/UI sau đăng nhập
│  │  ├─ Information → phiên bản/thông tin hệ thống
│  │  ├─ Statistics → bộ đếm
│  │  ├─ Logs → có nhãn; chưa đủ ảnh/semantics trang đích
│  │  └─ Backup and Restore → chỉ tham số máy theo nguồn
│  └─ Transfer → package Import/Export; khác Backup và File management
└─ Quit → có nhãn; chưa xác định chính xác semantics
```

Các mũi tên về menu cha và đường quay lại cần đặc tả theo context. Đề xuất đích: giữ stack gọi, trở về menu/trang gọi trước và giữ part/bend. Không coi Quit là Back, đóng menu hoặc Stop khi nguồn chưa xác nhận. Đây chưa là policy được duyệt.

## Sai khác của demo hiện tại

Menu cũ trong REVIEW-ALL-PAGES có Thủ công / Chương trình / Cài đặt / Thông báo. Manual movement phù hợp đích gốc; Programs và Messages là shortcut được thêm, còn Cài đặt bỏ qua tầng … của nguồn. Chưa có tầng …, Service hoặc Transfer. Không dùng menu cũ làm kiến trúc đã duyệt.

12 nhóm PB01–PB12 là tập draft ban đầu, không phải toàn bộ cây chức năng của hãng. Những trang hệ thống thiếu được ghi theo ID ổn định trong bảng dưới; chưa tự thêm chúng vào phạm vi implementation. Nội dung nguồn và đề xuất sản phẩm đích phải được xét riêng khi duyệt.

## Chi tiết từng nhánh

| ID | Đường vào | Nguồn PDF | Bằng chứng / gate | Tình trạng draft |
| --- | --- | --- | --- | --- |
'''
for n in nodes:md+='| '+n['id']+' | '+n['path']+' | '+','.join(map(str,n['pdf_pages']))+' | '+n['evidence']+'; '+n['gate']+' | '+n['current_draft']+' |\n'
md+='''
## Giới hạn quan trọng

- PDF12 nói menu đổi theo ngữ cảnh. Cây này mô tả đường từ mainpage; không ép nguyên danh sách vào mọi trang.
- PDF11 là Screen Map với một số ảnh nhỏ. Bản xem dùng CSS phóng vùng ảnh gốc cho hai menu con; không khẳng định đủ chi tiết pixel của toàn bộ trang.
- PDF24 nêu Transfer package từ software V3, trong khi ảnh Transfer ở map trông như file browser. Không trộn hai phiên bản UI rồi coi là một bản hoàn chỉnh.
- PDF28 nêu Backup and Restore chỉ có machine parameters, không có parts/tools. Logs không tự đồng nhất với Messages/alarms.
- Parameter page và Logs cần thêm nguồn nếu tái hiện sâu. Hai trang customization PDF20–21 không có trên CybTouch theo manual; đó không phải lý do loại toàn bộ Bend List.
- Phân quyền, cấu hình thực máy servo, schema tham số, nội dung package/backup và side effects còn cần thiết kế. Không nối API máy trong bản xem tài liệu.

## Bước duyệt cấu trúc

Duyệt lần lượt tầng Menu chính, tầng …, rồi Service và nhánh Preferences. Chốt nhãn/thứ bậc/đích/đường về trước khi duyệt layout từng trang con. Hiện chưa có phê duyệt mới cho cây này; 60 acceptance sản phẩm vẫn NOT_RUN.
'''
(O/'NAVIGATION_STRUCTURE.md').write_text(md,encoding='utf-8')
tree=''.join('<button class="tree-node" data-node="'+n['id']+'">'+escape(n['path'])+'</button>' for n in nodes)
html='''<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Nút Menu · Cấu trúc điều hướng</title><style>
*{box-sizing:border-box}body{margin:0;font:16px/1.5 "Segoe UI",Arial,sans-serif;color:#243f45;background:#edf2ef}a{color:#216e7c}header{background:#193f47;color:white;padding:22px 26px}header h1{font-size:28px;margin:6px 0}header p{margin:6px 0;color:#dcebe7}header a{color:#d4edf0}.tag{background:#8a6521;padding:5px 9px;border-radius:4px;font-size:13px}nav{display:flex;flex-wrap:wrap;gap:10px;align-items:center;background:white;padding:14px 24px}button{font:inherit;cursor:pointer}nav button,.tree-node{background:#f0f6f2;border:1px solid #bacfc5;color:#264e56;padding:9px 14px;border-radius:4px}nav button.active,.tree-node.active{background:#286d7a;color:white}.compare{display:grid;grid-template-columns:1fr 1fr;gap:20px;padding:20px 24px}.card,.section{background:white;border:1px solid #cbded5;padding:17px;min-width:0}.card h2,.section h2{font-size:20px;margin:0 0 12px}.sourcecrop{position:relative;width:100%;aspect-ratio:866/486;overflow:hidden;background:#edf2ef}.sourcecrop img{position:absolute;height:auto;max-width:none}.frame{position:relative;width:100%;aspect-ratio:1.6;overflow:hidden;background:#f0f0f0}.device{position:absolute;width:1280px;height:800px;transform-origin:top left}.base{position:absolute;width:1280px;height:800px;inset:0}.dim{position:absolute;left:100px;right:0;top:28px;bottom:24px;background:#0008}.menu{position:absolute;left:100px;width:444px;display:flex;flex-direction:column}.entry{height:66px;text-align:left;white-space:nowrap;padding:0 15px 0 30px;background:#4b97a7;color:white;font:37px "Segoe UI",Arial;border:0;border-bottom:3px solid #929b9b}.entry.selected{outline:4px solid #ffdc72;outline-offset:-4px}.return{position:absolute;left:100px;width:444px;height:66px;background:#4b97a7;border:0;border-bottom:3px solid #929b9b;color:white;font-size:37px;text-align:left;padding-left:88px}.trigger{position:absolute;left:12px;top:673px;width:75px;height:82px;background:transparent;border:0}.note{font-size:14px;color:#5c7376;margin:10px 0 0}.section{margin:0 24px 18px}.detail{display:grid;grid-template-columns:1fr 1fr;gap:20px}.detail p{margin:6px 0}.preview{max-width:100%;max-height:390px;object-fit:contain;object-position:left top}.tree{display:grid;gap:7px}.tree-node{text-align:left}.warning{background:#fff7df;padding:12px 15px;border-left:4px solid #ba8d29}footer{padding:0 24px 24px;font-size:14px}.path{font-size:19px;font-weight:600}pre{overflow:auto;background:#f3f7f4;padding:15px;font:15px/1.65 Consolas,monospace}.capture header,.capture nav,.capture .section,.capture footer{display:none}.capture .compare{padding:0;gap:20px}.capture .card{border:0}.capture .note{display:none}@media(max-width:950px){.compare{grid-template-columns:1fr;padding:14px}.section{margin:0 14px 14px}.detail{grid-template-columns:1fr}header{padding:18px}nav{padding:12px}}
</style><header><span class="tag">CẤU TRÚC ĐỀ XUẤT · CHƯA DUYỆT</span><h1>Nút Menu dưới trái dẫn đến đâu?</h1><p>Đối chiếu từng tầng với Screen Map R01 PDF11 / in 12/97 và phần mô tả từng trang. Menu theo tên chương trình đã duyệt là một cửa vào riêng.</p><p><a href="../../APPROVALS.md">Sổ duyệt</a> · <a href="NAVIGATION_STRUCTURE.md">Hồ sơ chi tiết</a> · <a href="../../ui-reference/assets/embedded/R01/xref-00036.png" target="_blank">Mở toàn bộ Screen Map</a></p></header>
<nav><strong>Tầng menu:</strong><button data-menu="root">1 · Menu chính</button><button data-menu="more">2 · …</button><button data-menu="service">3 · Service</button><button id="back">Quay lại tầng cha</button><button id="reopen">Mở lại Menu</button></nav>
<main class="compare"><section class="card"><h2>Manual · <span id="source-title"></span></h2><a id="source-link" target="_blank"><div class="sourcecrop"><img id="source-image" alt="Ảnh menu gốc trong manual"></div></a><p class="note" id="source-note"></p></section><section class="card"><h2>Bản đề xuất · <span id="target-title"></span></h2><div class="frame"><div class="device"><img class="base" src="../../approved/PB01/B01/layout.png" alt="Nền PB01 đã duyệt"><div class="dim"></div><button class="trigger" aria-label="Menu dưới trái"></button><button class="return" aria-label="Về tầng cha">↩</button><div class="menu"></div></div></div><p class="note">Bấm … hoặc Service để mở tầng kế. Bấm mục trang để xem đích/bằng chứng bên dưới. Đây là bản xem cấu trúc; không chạy nghiệp vụ hay lệnh máy.</p></section></main>
<section class="section"><h2 id="detail-title">Chọn một mục menu</h2><div class="detail"><div><p class="path" id="path"></p><p id="meaning">Duyệt đường vào, tầng menu, trang đích và đường về trước khi dựng từng trang.</p><p id="evidence"></p><p id="gap"></p><p id="gate"></p><a id="draft-link" hidden>Mở draft cũ để tra cứu</a><p class="note" id="return-note"></p></div><div><a id="destination-link" target="_blank"><img class="preview" id="destination-image" alt="Bằng chứng trang đích" hidden></a></div></div></section>
<section class="section"><h2>Khoảng thiếu của demo hiện tại</h2><p class="warning">Menu cũ đang có Thủ công / Chương trình / Cài đặt / Thông báo. Cây nguồn có tầng …, Service và Transfer. Programs/Messages là shortcut được thêm; Cài đặt bị đưa thẳng lên tầng chính. Cây cũ chưa là cấu trúc đã duyệt.</p><p>12 nhóm PB01–PB12 là tập draft ban đầu. Các trang Parameters, Information, Statistics, Logs, Backup, Transfer, Set clock và nhiều trang Preferences chưa có draft đầy đủ.</p><p>Quit: chưa đủ semantics. Logs: mới thấy nhãn. Parameters: chỉ thấy password gate. Transfer package và Backup machine parameters là hai chức năng khác nhau.</p></section>
<section class="section"><h2>Tra từng nhánh, gồm các trang con Preferences</h2><div class="tree">__TREE__</div><p class="note">Hai trang customization cột/nút thuộc VisiTouch, không có customization này trên CybTouch theo PDF20–21. Việc có trong manual không tự đưa vào phạm vi sản phẩm.</p></section>
<footer>Đường quay lại đề xuất: về tầng/trang gọi trước và giữ part/bend; policy này chờ duyệt. Không đồng nhất Quit với Back/Stop. <a href="REVIEW-PB02.html">Menu theo tên chương trình đã duyệt</a>.</footer>
<script>
const data=__DATA__;let currentMenu='root',opened=true;const node=id=>data.nodes.find(n=>n.id===id);
function fit(){document.querySelector('.device').style.transform='scale('+document.querySelector('.frame').clientWidth/1280+')'}new ResizeObserver(fit).observe(document.querySelector('.frame'));
function showMenu(id){currentMenu=id;opened=true;const m=data.menus[id];document.getElementById('source-title').textContent=m.title;document.getElementById('target-title').textContent=m.title;const im=document.getElementById('source-image'),box=document.querySelector('.sourcecrop'),[x,y,w,h]=m.crop;im.src=m.source;im.style.width=(m.source_size[0]/w*100)+'%';im.style.left=(-x/w*100)+'%';im.style.top=(-y/h*100)+'%';box.style.aspectRatio=w+'/'+h;document.getElementById('source-link').href=m.source;document.getElementById('source-note').textContent=id==='root'?'X00045 · PDF12 / in 13/97, ảnh menu ngữ cảnh.':'X00036 · PDF11 / in 12/97. Phóng vùng thumbnail của Screen Map; bấm ảnh để xem toàn bộ sơ đồ.';const menu=document.querySelector('.menu');menu.replaceChildren();menu.style.top=m.top+'px';for(const nid of m.items){const n=node(nid),b=document.createElement('button');b.className='entry';b.dataset.entry=nid;b.textContent=n.label;b.onclick=()=>{if(data.menus[nid])showMenu(nid);inspect(nid)};menu.appendChild(b)}const back=document.querySelector('.return');back.hidden=!m.parent;back.style.top=(m.top-66)+'px';document.getElementById('back').disabled=!m.parent;document.querySelectorAll('[data-menu]').forEach(e=>e.classList.toggle('active',e.dataset.menu===id));document.querySelector('.dim').hidden=false;menu.hidden=false;menu.style.display='flex';fit()}
function inspect(id){const n=node(id);document.getElementById('detail-title').textContent=n.label;document.getElementById('path').textContent=n.path;document.getElementById('meaning').textContent=n.meaning;document.getElementById('evidence').textContent='Nguồn PDF '+n.pdf_pages.join(', ')+': '+n.evidence;document.getElementById('gap').textContent='Draft: '+n.current_draft;document.getElementById('gate').textContent='Trạng thái: '+n.gate;document.getElementById('return-note').textContent='Đường về đích đề xuất: trở lại trang/menu gọi trước, giữ context part/bend; chưa duyệt policy tổng thể.';const link=document.getElementById('draft-link');link.hidden=!n.draft_view;if(n.draft_view)link.href='REVIEW-ALL-PAGES.html#'+n.draft_view;const im=document.getElementById('destination-image');im.hidden=!n.source_image;if(n.source_image){im.src=n.source_image;document.getElementById('destination-link').href=n.source_image}document.querySelectorAll('[data-node]').forEach(e=>e.classList.toggle('active',e.dataset.node===id));document.querySelectorAll('[data-entry]').forEach(e=>e.classList.toggle('selected',e.dataset.entry===id))}
document.querySelectorAll('[data-menu]').forEach(e=>e.onclick=()=>showMenu(e.dataset.menu));document.querySelectorAll('[data-node]').forEach(e=>e.onclick=()=>{const id=e.dataset.node;for(const [mid,m]of Object.entries(data.menus))if(m.items.includes(id)){showMenu(mid);break}inspect(id)});const back=()=>{const p=data.menus[currentMenu].parent;if(p)showMenu(p)};document.getElementById('back').onclick=back;document.querySelector('.return').onclick=back;document.getElementById('reopen').onclick=()=>showMenu('root');document.querySelector('.trigger').onclick=()=>{if(!opened)showMenu('root');else{document.querySelector('.menu').style.display='none';document.querySelector('.dim').hidden=true;document.querySelector('.return').hidden=true;opened=false}};window.showMenu=showMenu;window.inspect=inspect;showMenu('root');
</script></html>'''.replace('__TREE__',tree).replace('__DATA__',json.dumps(data,ensure_ascii=False))
(O/'REVIEW-NAVIGATION.html').write_text(html,encoding='utf-8')
for p,h in protected.items():assert sha(p)==h
print(json.dumps(dict(nodes=len(nodes),edges=len(edges),menu_layers=len(menus),approved_packages_unchanged=True),ensure_ascii=False))
