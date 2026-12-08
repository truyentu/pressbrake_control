from pathlib import Path
from html import escape
import argparse, hashlib, json, re, runpy

args=argparse.ArgumentParser()
args.add_argument('--docs',type=Path,default=Path(__file__).resolve().parents[1])
DOCS=args.parse_args().docs.resolve()
OUT=DOCS/'drafts/v0.1'
registry=(DOCS/'APPROVALS.md').read_text(encoding='utf-8')
match=re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',registry,re.S)
pb02=next(e for e in json.loads(match.group(1))['screens'] if e['id']=='PB02')
assert not any(e['id']=='PB02-PART-MENU' and e['layout']=='APPROVED' for e in json.loads(match.group(1))['screens']), 'Part menu is approved. Do not replay the original draft generator; follow the approval process for changes.'
assert pb02['layout']=='NOT_REVIEWED' and pb02['functions']=='NOT_REVIEWED', 'PB02 approval state changed; review the active baseline before rebuilding.'
assert runpy.run_path(str(DOCS/'tools/verify_approvals.py'))['verify'](DOCS)['status']=='PASS'
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
protected={p:sha(p) for p in (DOCS/'approved').rglob('*') if p.is_file()}
source=DOCS/'ui-reference/assets/embedded/R01/xref-00756.png'
background=DOCS/'approved/PB01/B01/layout.png'
actions=[
 dict(id='save',en='Save part',vi='Lưu chương trình',effect='Lưu thay đổi vào chương trình hiện tại. Nếu chương trình chưa có tên, chuyển sang Lưu thành theo đề xuất đích.',destination='Trở về mainpage; hoặc Save as nếu chưa có tên.',evidence='PDF65: Save part. Nhánh chưa có tên là quy tắc đích chờ duyệt.'),
 dict(id='save-as',en='Save part as...',vi='Lưu chương trình thành...',effect='Mở màn Save as để nhập tên và xác nhận lưu thành bản mới.',destination='PB02 · Save as; R01 X00758.',evidence='PDF65: chạm Save part as, nhập tên, xác nhận. Trùng tên/lỗi ghi cần duyệt riêng.'),
 dict(id='new',en='New part',vi='Tạo chương trình mới',effect='Mở lựa chọn kiểu chương trình. Phạm vi bản đầu chỉ bật Numerical; Graphical 2D để sau.',destination='PB02 · New; R01 X00778, rồi Numerical.',evidence='PDF66 mô tả Numerical / Graphical 2D. Giới hạn dạng số là quyết định sản phẩm đã chốt.'),
 dict(id='load',en='Load part...',vi='Mở chương trình...',effect='Mở danh sách; chọn chương trình rồi xác nhận mới nạp vào bộ nhớ làm việc.',destination='PB02 · Load; R01 X00777.',evidence='PDF66: Load → chọn → xác nhận. Nạp chương trình không tự phát lệnh chuyển động.'),
 dict(id='delete',en='Delete part...',vi='Xóa chương trình...',effect='Menu có mục Delete. Đường xóa được manual mô tả rõ là chọn chương trình ở trang Load, chạm thùng rác rồi xác nhận. Giữ đường menu Delete tới danh sách chọn/xóa là đề xuất cần duyệt.',destination='Đề xuất: danh sách chọn/xóa → xác nhận. Hộp xác nhận chưa có ảnh riêng trong đoạn manual này.',evidence='PDF65 X00756 chứng minh menu Delete; PDF66 mô tả đường xóa ở Load. Không suy hai đường là một hành vi đã được thử.'),
 dict(id='close',en='×',vi='×',effect='Đóng menu, trở lại Numerical và giữ chương trình/bend đang làm việc.',destination='PB01 · Numerical.',evidence='Nút X đỏ trên X00756. Trong bản xem này X đóng menu; bấm tên chương trình hoặc Mở lại menu để mở lại.'),
 dict(id='group',en='Group ...',vi='Nhóm chương trình ...',effect='Chức năng nguồn có trong menu; ngoài phạm vi bản đầu, giữ vị trí và hiển thị mờ.',destination='Chưa triển khai trong phạm vi hiện tại.',evidence='PDF65 menu và PDF67–68. Chưa duyệt hành vi bên trong Group.',deferred=True),
 dict(id='batch',en='Batch...',vi='Lô chương trình...',effect='Chức năng nguồn có trong menu; ngoài phạm vi bản đầu, giữ vị trí và hiển thị mờ.',destination='Chưa triển khai trong phạm vi hiện tại.',evidence='PDF65 menu và PDF68. Chưa duyệt hành vi bên trong Batch.',deferred=True)
]
rows=''.join('<button class="menu-row '+('deferred ' if a.get('deferred') else '')+('close' if a['id']=='close' else '')+'" data-action="'+a['id']+'"'+(' disabled' if a.get('deferred') else '')+'>'+escape(a['en'])+'</button>' for a in actions)
table=''.join('<tr data-row="'+a['id']+'"><td><button class="pick" data-inspect="'+a['id']+'">'+escape(a['en'])+'</button></td><td>'+escape(a['vi'])+'</td><td>'+escape(a['destination'])+'</td></tr>' for a in actions)
html='''<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>PB02 · Menu Part · Manual và draft</title>
<style>
*{box-sizing:border-box}body{margin:0;font:16px/1.5 "Segoe UI",Arial,sans-serif;color:#243e43;background:#edf2ef}a{color:#216e7c}button{font:inherit;cursor:pointer}header{padding:22px 28px;background:#193f47;color:#fff}header h1{font-size:27px;margin:4px 0}header p{margin:6px 0;color:#dce9e8}header a{color:#cce8ed}.tag{display:inline-block;padding:4px 10px;background:#8a6521;color:white;border-radius:4px;font-size:13px}nav{display:flex;flex-wrap:wrap;align-items:center;gap:10px;background:white;padding:14px 24px;border-bottom:1px solid #ccdcd7}nav button,.pick{border:1px solid #b7cfc8;background:#f0f5f2;color:#254b53;padding:8px 14px;border-radius:4px}nav button.active{background:#286978;color:white}.compare{display:grid;grid-template-columns:1fr 1fr;gap:20px;padding:20px 24px}.card{background:white;border:1px solid #cfddd8;padding:16px;min-width:0}.card h2{margin:0 0 12px;font-size:19px}.manual{display:block;width:100%;height:auto}.frame{position:relative;width:100%;aspect-ratio:1.6;overflow:hidden;background:#f0f0f0}.device{position:absolute;left:0;top:0;width:1280px;height:800px;transform-origin:top left;background:#f0f0f0}.base{position:absolute;inset:0;width:1280px;height:800px;pointer-events:none}.dim{position:absolute;left:100px;top:28px;right:0;bottom:24px;background:#0008}.part-trigger{position:absolute;left:110px;top:35px;width:235px;height:46px;border:0;background:transparent}.menu{position:absolute;left:100px;top:244px;width:507px;display:flex;flex-direction:column}.menu-row{height:66px;flex:none;text-align:left;padding:0 0 1px 36px;font:40px/1 "Segoe UI",Arial,sans-serif;border:0;border-bottom:3px solid #929b9b;background:#4b97a7;color:white;white-space:nowrap}.menu-row.close{color:#f12919;font-size:65px;font-weight:700;padding-left:129px}.menu-row.deferred{color:#ffffff69;background:#4b97a7;cursor:default}.menu-row.selected{outline:4px solid #f4d063;outline-offset:-4px}.note{font-size:14px;color:#61767a;margin:12px 0 0}.review{margin:0 24px 20px;padding:20px 24px;background:white;border:1px solid #cfddd8}.review h2{font-size:20px;margin:0 0 10px}.review h3{margin:0 0 8px;font-size:18px}.review p{margin:7px 0}.review ul{padding-left:22px}.detail{display:grid;grid-template-columns:1fr 1fr;gap:20px}.tablewrap{overflow:auto}table{border-collapse:collapse;width:100%;font-size:14px}td,th{padding:10px;border-bottom:1px solid #d6e2dd;text-align:left;vertical-align:top}th{background:#ecf3ef}.pick{padding:5px 9px;white-space:nowrap}tr.selected{background:#fff7d9}footer{padding:0 24px 24px;font-size:14px}.capture body,.capture{background:#f0f0f0}.capture header,.capture nav,.capture .source,.capture .review,.capture footer,.capture .draft h2,.capture .draft .note{display:none}.capture .compare{display:block;margin:0;padding:0}.capture .draft{border:0;padding:0;width:1280px}.capture .frame{width:1280px;height:800px}.capture .device{transform:none!important}@media(max-width:950px){.compare{grid-template-columns:1fr;padding:14px;gap:14px}.review{margin:0 14px 14px;padding:16px}.detail{grid-template-columns:1fr}header{padding:18px}nav{padding:12px}}
</style>
<header><span class="tag">PB02 · DRAFT · CHỜ DUYỆT</span><h1>Menu Part — ảnh manual và bản đề xuất</h1><p>Bước 1 của nhóm quản lý chương trình: chạm tên part trên mainpage để mở menu.</p><p>Trái: R01 PDF65 / trang in 66/97 · X00756. Phải: nền PB01-B01 đã duyệt + menu mới chờ duyệt. <a href="../../APPROVALS.md">Sổ duyệt</a></p></header>
<nav><strong>Ngôn ngữ menu:</strong><button data-lang="en" class="active">English · so nhãn nguồn</button><button data-lang="vi">Tiếng Việt</button><button id="reopen">Mở lại menu</button><button id="clear">Bỏ đánh dấu</button><a href="assets/pb02/part-menu-en.png" id="native" target="_blank">Mở ảnh draft 1280 × 800</a><a href="../../references/manuals/cybtouch-v16.pdf#page=65" target="_blank">Mở trang manual</a></nav>
<main class="compare"><section class="card source"><h2>Manual · menu Part</h2><a href="../../ui-reference/assets/embedded/R01/xref-00756.png" target="_blank"><img class="manual" src="../../ui-reference/assets/embedded/R01/xref-00756.png" alt="Menu Part gốc từ manual CybTouch và VisiTouch"></a><p class="note">Ảnh gốc 952 × 556. Giữ nguyên tỉ lệ; có các trục/tùy chọn của máy nguồn. Bấm ảnh để xem độ phân giải gốc.</p></section>
<section class="card draft"><h2>Draft · menu Part trên PB01-B01 · <span id="language">English</span></h2><div class="frame"><div class="device" id="draft"><img class="base" src="../../approved/PB01/B01/layout.png" alt="Nền mainpage PB01-B01 đã duyệt"><button class="part-trigger" aria-label="Mở menu Part"></button><div class="dim" id="dim"></div><div class="menu" id="menu">__ROWS__</div></div></div><p class="note">Khung đích 1280 × 800. Đối chiếu từng màn và thứ tự nút; chưa khẳng định khớp từng pixel. Bấm mục trong draft để đọc tác dụng ở dưới; X đóng menu. Bản xem không lưu/xóa chương trình.</p></section></main>
<section class="review"><h2>Anh kiểm tra phần này trước</h2><ul><li>Vị trí menu bên trái, lớp tối trên nền và tám hàng theo đúng thứ tự ảnh manual.</li><li>Cỡ chữ, màu nền, đường phân cách và vị trí X đỏ.</li><li>Group/Batch giữ hàng nhưng hiển thị mờ theo phạm vi bản đầu; đây là khác biệt có chủ ý so với nguồn.</li></ul><p>Nền mainpage giữ ảnh đã duyệt; bộ đếm bước/trục/dữ liệu khác ảnh nguồn do cấu hình máy đích. Các giá trị không phải kết quả tính được xác minh. Bảng dưới là mapping cần rà khi duyệt PB02; các dependency bên trong từng luồng vẫn giữ riêng.</p></section>
<section class="review"><h2 id="action-title">Chọn một mục để xem tác dụng</h2><div class="detail"><div><h3>Tác dụng và nơi dẫn đến</h3><p id="effect">Bấm menu hoặc tên mục trong bảng dưới.</p><p id="destination"></p></div><div><h3>Bằng chứng và giới hạn</h3><p id="evidence">Nguồn: manual PDF65–66, catalogue CT-PARTS-001 và phạm vi sản phẩm đã chốt.</p></div></div></section>
<section class="review"><h2>Đối chiếu từng mục</h2><div class="tablewrap"><table><thead><tr><th>Nhãn nguồn / English</th><th>Nhãn Việt đề xuất</th><th>Nơi dẫn đến / phạm vi</th></tr></thead><tbody>__TABLE__</tbody></table></div></section>
<footer>Phần tiếp theo: <a href="REVIEW-ALL-PAGES.html#programs">Load / danh sách chương trình — draft cũ để tra cứu</a> · <a href="REVIEW-ALL-PAGES.html#new-program">New — draft cũ</a> · <a href="REVIEW-ALL-PAGES.html#save-as">Save as — draft cũ</a>. Chúng sẽ được sửa và duyệt lần lượt. <a href="PB02_REVIEW.md">Ghi chú bản duyệt PB02</a>.</footer>
<script>
const actions=__ACTIONS__;let lang='en';
function fit(){const frame=document.querySelector('.frame');document.querySelector('.device').style.transform='scale('+(document.documentElement.classList.contains('capture')?1:frame.clientWidth/1280)+')'}new ResizeObserver(fit).observe(document.querySelector('.frame'));
function openMenu(){document.getElementById('menu').hidden=false;document.getElementById('menu').style.display='flex';document.getElementById('dim').hidden=false}
function inspect(id){const a=actions.find(a=>a.id===id);document.getElementById('action-title').textContent=a.en+' · '+a.vi;document.getElementById('effect').textContent=a.effect;document.getElementById('destination').textContent='Đích: '+a.destination;document.getElementById('evidence').textContent=a.evidence;document.querySelectorAll('[data-row]').forEach(e=>e.classList.toggle('selected',e.dataset.row===id));document.querySelectorAll('[data-action]').forEach(e=>e.classList.toggle('selected',e.dataset.action===id))}
function setLanguage(value){lang=value;document.querySelectorAll('[data-action]').forEach(e=>e.textContent=actions.find(a=>a.id===e.dataset.action)[lang]);document.getElementById('language').textContent=lang==='en'?'English':'Tiếng Việt';document.getElementById('native').href='assets/pb02/part-menu-'+lang+'.png';document.querySelectorAll('[data-lang]').forEach(e=>e.classList.toggle('active',e.dataset.lang===lang))}
document.querySelectorAll('[data-action]').forEach(e=>e.onclick=()=>{inspect(e.dataset.action);if(e.dataset.action==='close'){document.getElementById('menu').style.display='none';document.getElementById('dim').hidden=true}});document.querySelectorAll('[data-inspect]').forEach(e=>e.onclick=()=>inspect(e.dataset.inspect));document.querySelectorAll('[data-lang]').forEach(e=>e.onclick=()=>setLanguage(e.dataset.lang));document.getElementById('reopen').onclick=openMenu;document.querySelector('.part-trigger').onclick=openMenu;document.getElementById('clear').onclick=()=>document.querySelectorAll('.selected').forEach(e=>e.classList.remove('selected'));window.setLanguage=setLanguage;window.openMenu=openMenu;fit();
</script></html>'''.replace('__ROWS__',rows).replace('__TABLE__',table).replace('__ACTIONS__',json.dumps(actions,ensure_ascii=False))
OUT.mkdir(parents=True,exist_ok=True)
(OUT/'assets/pb02').mkdir(parents=True,exist_ok=True)
(OUT/'REVIEW-PB02.html').write_text(html,encoding='utf-8')
manifest=dict(screen='PB02',component='part-menu',status='NOT_REVIEWED',document_design_only=True,product_implementation=False,source=dict(manual='../../references/manuals/cybtouch-v16.pdf',pdf_page=65,printed_label='66/97',image='../../ui-reference/assets/embedded/R01/xref-00756.png',width=952,height=556,sha256=sha(source)),background=dict(baseline='PB01-B01',image='../../approved/PB01/B01/layout.png',sha256=sha(background)),target_size=[1280,800],actions=actions)
(OUT/'PB02_REVIEW.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2),encoding='utf-8')
note='''# PB02 — bản đối chiếu Menu Part

Trạng thái: **NOT_REVIEWED**. Người dùng đã đồng ý tiếp tục nhóm PB02 và yêu cầu UI cạnh ảnh manual để tự kiểm tra; chưa duyệt layout hoặc toàn bộ hành vi PB02. [APPROVALS.md](../../APPROVALS.md) là nguồn chọn baseline; PB01-B01 giữ nguyên.

## Mở để duyệt

[REVIEW-PB02.html](REVIEW-PB02.html) mở ngay tại project E:. Trái là ảnh R01 X00756, PDF65 / in 66/97; phải là menu mới phủ trên ảnh nền PB01-B01 đã duyệt. Có English để so nhãn nguồn và Việt để duyệt cách dịch. Hai ảnh xuất native: [English](assets/pb02/part-menu-en.png), [Việt](assets/pb02/part-menu-vi.png). Đây là đối chiếu trạng thái tương ứng, không tuyên bố pixel-perfect.

## Phạm vi lượt này

- Chỉ sửa bản phác **menu Part**. Tám hàng: Save, Save as, New, Load, Delete, X đóng, Group, Batch. Group/Batch hiển thị mờ theo phạm vi đã chốt.
- Nền PB01 dùng ảnh đã duyệt, không sửa file hoặc thay binding của demo cũ. Menu trong bản xem chỉ chọn mục để đọc mapping; X đóng menu và chạm tên/mở lại menu để trở lại.
- Load / New / Save as và các hộp thoại ở bộ xem cũ vẫn là bản nháp cũ, chưa sửa đồng loạt. Sẽ duyệt từng màn sau menu.
- Source cho thấy mục Delete ở menu nhưng chỉ mô tả chi tiết xóa qua Load → thùng rác → confirm. Đường menu Delete tới danh sách chọn/xóa là đề xuất có ghi nhãn, chưa coi đã xác minh từ manual.
- Chính sách Lưu / Bỏ thay đổi / Hủy đã chốt; nó sẽ áp dụng khi New/Load làm rời chương trình đang sửa. Không tự coi các quy tắc trùng tên, lỗi ghi, quyền hoặc nội dung dialog đã duyệt.

## Cần anh duyệt

Vị trí/kích thước menu và hàng, màu/chữ/đường phân cách, thứ tự tám mục, X đỏ, cách dịch Việt và cách hiển thị mờ Group/Batch. Sau khi anh duyệt, ghi rõ phạm vi component/menu vào sổ; không nâng thành phê duyệt các màn Load/New/Save as còn lại.

## Nguồn đã kiểm tra

Đã mở ảnh X00756, X00777, X00778, X00758 và bản Programs hiện có; đọc toàn bộ phần text PDF65–66. [Catalogue nguồn](../../ui-reference/screens/CT-PARTS-001.md) và [manifest bản xem](PB02_REVIEW.json) giữ nguồn/hash. Chưa chạy phần mềm hãng, thao tác lưu/xóa file hoặc phần cứng. 60 acceptance sản phẩm vẫn NOT_RUN.
'''
(OUT/'PB02_REVIEW.md').write_text(note,encoding='utf-8')
for p,digest in protected.items():assert sha(p)==digest, f'Approved file changed: {p}'
print(json.dumps(dict(written=['REVIEW-PB02.html','PB02_REVIEW.json','PB02_REVIEW.md'],menu_rows=len(actions),protected_hashes_unchanged=True),ensure_ascii=False))
