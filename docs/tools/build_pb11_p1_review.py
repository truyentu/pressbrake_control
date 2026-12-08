"""Prepare the PB11 page-1 design dossier, not a machine application."""
from pathlib import Path
from html import escape
import argparse,hashlib,json,re,runpy

parser=argparse.ArgumentParser();parser.add_argument('--docs',type=Path,default=Path(__file__).resolve().parents[1]);parser.add_argument('--out',type=Path)
args=parser.parse_args();D=args.docs.resolve();O=(args.out or D/'drafts/v0.1').resolve()
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest().upper()
reg=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',(D/'APPROVALS.md').read_text(encoding='utf-8'),re.S)[1])
assert next(e for e in reg['screens'] if e['id']=='PB11')['layout']=='NOT_REVIEWED'
assert not any(e['id']=='PB11-P1' and e.get('baseline') for e in reg['screens']),'Do not replay a draft generator over approved page 1.'
assert runpy.run_path(str(D/'tools/verify_approvals.py'))['verify'](D)['status']=='PASS'
protected={p:sha(p) for p in (D/'approved').rglob('*') if p.is_file()}
O.mkdir(parents=True,exist_ok=True)
actions=[]
def add(element,title,box,pages,known,missing,target,effect,origin,gate='PROPOSED_DESIGN'):
    actions.append(dict(id=f'UF{len(actions)+1:02}',element=element,title=title,bbox=box,source_pages=pages,source_confirms=known,source_does_not_confirm=missing,target_rule=target,state_and_data_effect=effect,data_source=origin,gate=gate,status='NOT_REVIEWED'))
add('next','Trang Preferences kế tiếp',[14,132,70,66],[14],
 'Montage X00080 có mũi tên Next trên trang 1; trang 2 có thêm Previous.',
 'Không có toàn bộ flow chuyển trang và lưu preference trong phần chữ.',
 'Giữ Next tới PB11 trang 2; page 1 không có Previous. Lượt này chỉ minh họa đích trang 2, chưa dựng hoặc bật thiết lập của trang đó.',
 'Không đổi part/bend, profile hoặc yêu cầu chuyển động.','Navigation context của ứng dụng','DESTINATION_P2_NOT_REVIEWED')
add('status','Vùng biểu tượng người / Status',[16,320,66,98],[12,14],
 'Trang Preferences có icon người bên trái; PDF12 nói Status zone truy cập từ mọi trang.',
 'Mapping vùng icon người sang Status là suy luận vị trí, không có chú thích hitbox riêng trên montage.',
 'Đề xuất tap vùng này mở PB10 rồi quay lại đúng PB11 trang 1; không bật gesture giữ đổi Auto/Semi.',
 'Giữ context part/bend và giá trị preference đang xem. Bản xem chỉ minh họa route, không sửa PB10 đã duyệt.','Caller + navigation context; không là I/O SMC606','PROPOSED_STATUS_ZONE_LOCATION_INFERENCE')
add('menu','Menu / thoát Preferences',[14,668,72,88],[14],
 'PDF14 chỉ rõ chạm Menu để thoát User Preference.',
 'Không có ảnh popup khi Menu được nhấn riêng tại trang này.',
 'Đề xuất trở về tầng Menu → … theo policy NAV-MENU-B01, giữ trang gọi và context. Không tự coi nó là Quit hoặc thêm các lệnh Service vào native page.',
 'Bản xem minh họa đích Menu → …; không lưu/đổi dữ liệu part.','Navigation context đã có policy NAV-MENU-B01')
add('clean','Nút tam giác lau màn hình',[1222,30,44,48],[12,14],
 'Có tab tam giác góc trên phải trên montage; PDF12 mô tả nút Screen cleaning.',
 'Việc gán icon nhỏ ở montage là đối chiếu hình/vị trí; chưa có mô tả đủ thời gian/cách thoát cleaning.',
 'Giữ slot tham chiếu; hiện chỉ mở lời giải thích. Luồng khóa chạm, điều kiện và cách thoát cleaning phải chốt riêng trước khi bật.',
 'Không khóa giao diện thật, không phát lệnh máy hoặc đặt timeout giả.','Sự kiện hiển thị/HMI, không đọc SMC606','OPEN_CLEANING_FLOW')
add('language','Ngôn ngữ',[154,118,1044,38],[14],
 'Chạm Language để duyệt các ngôn ngữ sẵn có trong hệ nguồn.',
 'Danh sách nguồn không chứng minh hỗ trợ tiếng Việt hoặc cơ chế ghi/lỗi lưu của máy đích.',
 'Dùng Việt/Anh đã chốt. Đề xuất chạm đổi VI ↔ EN và đổi nhãn hiển thị ngay; chỉ đổi giá trị phiên minh họa khi settings đã nạp.',
 'Không dịch/đổi tên part, material/tool, số mm, nominal, correction hoặc mapping. Bản xem không lưu persistent.','Preference ui.language của ứng dụng; không là giá trị đọc SMC606')
add('length','Đơn vị chiều dài',[154,160,1044,38],[14],
 'Nguồn có mm/inch/none; none vẫn dùng mm.',
 'Không suy bản đầu phải hỗ trợ mọi lựa chọn nguồn.',
 'Giữ mm theo C03; bản đầu không cho đổi sang inch/none. Chạm chỉ xem lời giải thích.',
 'Không quy đổi hoặc ghi lại tọa độ, kích thước, datum hay chương trình.','Hằng lựa chọn sản phẩm mm, không là tham số controller','FIXED_CONFIRMED_MM')
add('force','Đơn vị lực',[154,202,1044,38],[14],
 'Nguồn cho chọn ton/kN/tons.',
 'Quy ước metric/US, đơn vị dùng trên máy đích và cơ chế chuyển đổi chưa chốt; đơn vị không chứng minh có force feedback.',
 'Giữ trường và hiển thị —; chưa bật chọn đơn vị. Chốt quy ước/đơn vị ở task công nghệ lực rồi mới mở.',
 'Không đổi torque/force limit, đọc lực hoặc phát output.','Đơn vị công nghệ/hiển thị của ứng dụng; không mặc định lấy từ SMC606','OPEN_FORCE_UNIT_SELECTION')
add('force-length','Đơn vị lực / chiều dài',[154,244,1044,38],[15],
 'Nguồn có ton/m, kN/m, tons/ft.',
 'Đơn vị sức chịu tải tool và quy đổi của máy đích chưa chốt.',
 'Giữ —, chưa bật chỉnh. Quy ước lực trên chiều dài phải thống nhất dữ liệu tool và mô hình tính trước khi sử dụng.',
 'Không thay load rating, tooling hoặc kết quả tính lực từ một lần chạm.','Đơn vị tool/process metadata của ứng dụng','OPEN_FORCE_PER_LENGTH_UNIT')
add('sigma','Đơn vị sigma',[154,286,1044,38],[15],
 'Nguồn cho kg/mm², N/mm² và psi (*1000) cho tensile strength.',
 'Đổi đơn vị hiển thị không xác nhận mác/lô thép hoặc giá trị sigma thực.',
 'Đề xuất N/mm² cho khớp bộ dữ liệu tham chiếu hiện tại; hiển thị chỉ đọc ở bản đầu. Đây là lựa chọn cần duyệt, không chọn sigma số mới.',
 'Không đổi material properties hoặc giá trị tham chiếu 420 đã ghi là giả định; chưa có chuyển đổi đơn vị được thực thi.','Đơn vị metadata thư viện vật liệu, không là analog measurement','PROPOSED_SIGMA_DISPLAY_N_PER_MM2')
add('axis-display','Hiển thị vị trí trục',[154,328,1044,38],[15],
 'no: Y1/X/R hiện khi dầm chuyển động; yes1: Y1/Y2 hiện trong chuyển động tương ứng; yes2: các vị trí hiện thường trực dưới setpoint.',
 'no không có nghĩa ẩn tất cả. Chưa đủ semantics cho các trục/profile đích hoặc refresh/stale từ tên mode.',
 'Đề xuất cố định yes2 trong bản đầu để giữ hình thức actual dưới target đã chốt ở PB01. Chưa bật các mode no/yes1 ở trang này.',
 'Không đổi motion mode, target, polling/servo-loop rate hoặc ẩn số bằng một chuyển động giả.','Render preference của UI, dùng dữ liệu runtime qua contract PB10','PROPOSED_FIXED_ALWAYS_SHOW')
add('bent-part','Hiển thị phôi sau chấn',[154,370,1044,38],[15],
 'Nguồn cho xem trạng thái phôi trước/sau bend ở Bend Sequencing.',
 'Nguồn không cung cấp solver/thuật toán hình học cho máy đích.',
 'Giữ hàng mờ với nhãn Để sau vì mốc đầu dạng số, 2D để sau. Không bật đồ họa chỉ từ một lựa chọn yes.',
 'Không sinh hình 2D, trình tự chấn hoặc collision check.','Tùy chọn hiển thị đồ họa của ứng dụng, không phải trạng thái SMC606','DEFERRED_GRAPHICAL_PART')
add('materials','Mở thư viện vật liệu',[154,412,1044,38],[15,16],
 'Chạm Materials mở thư viện sửa defaults/thêm material; nguồn yêu cầu level 2.',
 'Không chuyển password/level nguồn sang phân quyền đích; PB07 chưa được duyệt layout/nghiệp vụ.',
 'Giữ cửa vào PB07 theo cây đã chốt. Lượt này chỉ minh họa destination và link tài liệu, không mở CRUD hoặc dùng mật khẩu mẫu.',
 'Không thêm/xóa/sửa material hoặc snapshot của part hiện tại.','Navigation tới thư viện vật liệu của ứng dụng','DESTINATION_PB07_NOT_REVIEWED')
add('bdc','Bù BDC chung',[154,454,1044,38],[16],
 'Nguồn mô tả bù BDC cố định luôn áp dụng và không hiển thị trong trang Corrections.',
 'Thiếu cách phối hợp với datum, bù từng bend, phép tính angle-depth và quyền sửa trên máy vít me.',
 'Giữ trường chỉ đọc — mm. Không nhập số hoặc áp một bù cố định cho tới khi mapping/calibration và quy tắc phối hợp bù được đặc tả.',
 'Không dùng 0 thay unknown; không cộng bù hai lần hoặc ghi tọa độ/motion từ Preferences.','Calibration/process mapping của ứng dụng; chưa chốt nơi thực thi','OPEN_GLOBAL_BDC_CORRECTION')
add('align-horizontal','Căn thanh menu trái / phải',[154,496,1044,38],[16],
 'Nguồn cho chọn bên Left/Right của sidebar chứa Menu.',
 'Không tự cho phép mirror các layout đã duyệt.',
 'Giữ Trái theo bố cục hiện hành, chỉ đọc ở bản đầu. Bật Right sau này phải đánh giá layout liên quan.',
 'Không đổi vị trí rail/Menu trong PB01/PB09/PB10 đã chốt.','UI layout preference; không là tham số SMC606','FIXED_CURRENT_LEFT_LAYOUT')
add('align-vertical','Căn popup menu trên / dưới',[154,538,1044,38],[17],
 'Nguồn cho chọn popup Menu ở Bottom hoặc Top, không phải thay đổi toàn bộ tọa độ máy.',
 'Giá trị của hàng cuối trong trang 1 bị montage che; không coi giá trị minh họa là đọc được từ ảnh.',
 'Đề xuất giữ Dưới theo menu mainpage đã duyệt; không bật Top hoặc sửa menu context của trang khác trong lượt này.',
 'Không dời layout hoặc thay cấu trúc menu đã chốt.','UI popup placement, không là tín hiệu phần cứng','FIXED_CURRENT_BOTTOM_MENU')
add('clock','Đồng hồ góc dưới trái',[4,770,90,30],[14],
 'Góc dưới trái của screenshot có giờ.',
 'Không có mô tả chạm giờ ở trang 1 để mở Set clock.',
 'Giữ đồng hồ hiển thị; Set clock là nhánh khác của Preferences, không thêm vào page 1.',
 'Không thay thời gian hệ thống.','Clock hiển thị của HMI/ứng dụng')
add('top-label','Nhãn nguồn dữ liệu trên cùng',[100,0,1180,30],[14],
 'Montage có dòng Archive alarms nhỏ phía trên.',
 'Không có bằng chứng đây là nút vào alarm history của trang 1.',
 'Dùng nhãn MÔ PHỎNG · TUỲ CHỌN MẪU/CHƯA NẠP CÀI ĐẶT trong tài liệu; không tự nối PB12.',
 'Không clear/ack alarm hoặc đổi mode.','Metadata của bản xem tài liệu')
add('entry','Đường vào và nguồn preference',None,[14],
 'Nguồn ghi Menu → … → User preference; page 1 đứng đầu bốn trang cơ bản trong montage.',
 'Chưa có schema storage, khôi phục lỗi lưu hoặc ownership HMI/controller cho tất cả lựa chọn.',
 'Giữ scope PB11-P1; caller/part/bend không đổi khi vào/ra. Dữ liệu là preference ứng dụng hoặc process/library metadata, không gán mặc định tất cả cho SMC606.',
 'Không thay profile, lưu settings thật, ghi machine parameters, hoặc khởi động chương trình controller.','Application settings/session context, technical ownership còn mở')

fields=[
 dict(element='language',vi='Ngôn ngữ',en='Language',sample='dynamic-language',mode='session-toggle'),
 dict(element='length',vi='Đơn vị chiều dài',en='Length units',sample='mm',mode='fixed'),
 dict(element='force',vi='Đơn vị lực',en='Force units',sample='—',mode='unavailable'),
 dict(element='force-length',vi='Đơn vị lực / chiều dài',en='Force/length units',sample='—',mode='unavailable'),
 dict(element='sigma',vi='Đơn vị sigma',en='Sigma units',sample='N/mm²',mode='proposed-readonly'),
 dict(element='axis-display',vi='Hiển thị vị trí trục',en='Show axes position values',sample='yes2',mode='proposed-readonly'),
 dict(element='bent-part',vi='Hiển thị phôi sau chấn',en='Show bent part',sample='deferred',mode='deferred'),
 dict(element='materials',vi='Vật liệu',en='Materials',sample='icon',mode='destination'),
 dict(element='bdc',vi='Bù BDC chung',en='BDC correction',sample='— mm',mode='unavailable'),
 dict(element='align-horizontal',vi='Căn menu theo chiều ngang',en='Menu horizontal alignment',sample='left',mode='fixed'),
 dict(element='align-vertical',vi='Căn popup menu trên / dưới',en='Menu vertical alignment',sample='bottom',mode='fixed')]
views=[dict(id=state+'-'+lang,state=state,lang=lang) for state in ['sample','unloaded'] for lang in ['vi','en']]
source='ui-reference/assets/embedded/R01/xref-00080.png'
data=dict(screen='PB11',page_id='PB11-P1',page_number=1,revision='PB11-P1-DRAFT-R1',layout_status='NOT_REVIEWED',function_status='NOT_REVIEWED',document_design_only=True,product_implementation=False,native_size=[1280,800],actions=actions,fields=fields,views=views,profiles=['dual','single'],source=dict(path=source,sha256=sha(D/source),width=866,height=719,pdf_page=14,printed_label='15/97',focus_rect=[20,15,296,167],occluded_rect_in_focus=[107,108,189,59],source_is_montage=True,crop_is_css_only=True),manual=dict(path='references/manuals/cybtouch-v16.pdf',sha256=sha(D/'references/manuals/cybtouch-v16.pdf')),review_pages=[12,14,15,16,17],approved_dependencies=['PB01-B01','NAV-MENU-B01','PB09-B03','PB10-B01'],scope='Only User preference page 1; no page 2–4, Material CRUD or hardware configuration implementation',default_language='vi',length_unit='mm',force_unit=None,force_per_length_unit=None,global_bdc_offset=None,persistence_implemented=False,hardware_requests_implemented=False,data_source_contract='PB11_P1_DATA_SOURCES.md')
(O/'PB11_P1_REVIEW.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')

def icon(body,view='0 0 70 70'):
    return '<svg viewBox="'+view+'" fill="none" stroke="currentColor" stroke-width="3.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">'+body+'</svg>'
next_icon=icon('<path d="M15 10L58 35L15 60Z" fill="currentColor" stroke="none"/>')
person=icon('<circle cx="35" cy="13" r="7" fill="currentColor" stroke="none"/><path d="M22 61V30h26v31M35 30v31M16 32v18M54 32v18"/>')
menu=icon('<rect x="13" y="9" width="43" height="51"/><path d="M20 19h29M20 28h29M20 37h29M20 46h29"/>')
stack=icon('<path d="M11 31L42 11L60 19L29 39Z" fill="currentColor" stroke="none"/><path d="M12 40l17 8 31-20M12 49l17 8 31-20"/>')
clean=icon('<path d="M8 8H62V62Z" fill="#dadbe5" stroke="#929bb3"/><path d="M24 14h30v30M34 18h16v16" stroke="#aeb5c7"/>')
native='''<div class="hmi" id="draft"><div class="body-blue"></div><div class="topline" id="native-top" data-region="top-label"></div><h1 id="native-title"></h1>
<button class="next" id="next" data-region="next" aria-label="Trang kế tiếp">__NEXT__</button><button class="person" id="status" data-region="status" aria-label="Trạng thái máy">__PERSON__</button><button class="menu" id="menu" data-region="menu" aria-label="Thoát Preferences">__MENU__</button><button class="clean" id="clean" data-region="clean" aria-label="Lau màn hình, xem giải thích">__CLEAN__</button>
<div class="pref-list" id="pref-list"></div><span class="clock" data-region="clock">13:12:07</span></div>'''.replace('__NEXT__',next_icon).replace('__PERSON__',person).replace('__MENU__',menu).replace('__CLEAN__',clean)
css='''*{box-sizing:border-box}body{margin:0;background:#edf2ef;color:#233f45;font:16px/1.5 "Segoe UI",Arial,sans-serif}a{color:#206d7b}header{background:#193f47;color:white;padding:20px 26px}header h1{font-size:27px;margin:7px 0}header p{margin:7px 0}header a{color:#d5ecf1}.tag{display:inline-block;background:#7a6426;padding:5px 10px;font-size:13px}.toolbar{display:flex;gap:12px;flex-wrap:wrap;align-items:center;background:white;padding:14px 24px}.toolbar label{display:flex;align-items:center;gap:7px;max-width:100%}button,select{font:inherit}button{cursor:pointer}.toolbar button,.toolbar select,.pick{border:1px solid #b5cec2;background:#f2f8f4;color:#284e58;padding:7px 10px;max-width:100%;border-radius:3px}.compare{display:grid;grid-template-columns:1fr 1fr;gap:18px;padding:20px 24px}.card,.section{background:white;border:1px solid #c9dcd0;padding:17px;min-width:0}.card h2,.section h2{font-size:19px;margin:0 0 12px}.source-focus{position:relative;width:100%;aspect-ratio:296/167;overflow:hidden;background:#e7efee}.source-focus img{position:absolute;width:292.567568%;height:auto;max-width:none;left:-6.756757%;top:-8.982036%}.source-occlusion{position:absolute;left:36.148649%;top:64.670659%;width:63.851351%;height:35.329341%;border:2px dashed #b47520;background:repeating-linear-gradient(135deg,#fff3dbee 0 8px,#f3dbadee 8px 16px);display:grid;place-items:center;text-align:center;padding:8px;color:#74491b;font-size:14px}.source-focus.full{aspect-ratio:866/719}.source-focus.full img{position:static;width:100%;height:auto}.source-focus.full .source-occlusion{display:none}.note{font-size:14px;color:#576f74}.stage{position:relative;width:100%;aspect-ratio:1.6;overflow:hidden}.hmi{position:absolute;width:1280px;height:800px;transform-origin:0 0;background:#4a99a9;color:#101c22;font:21px/1.2 Arial,"Segoe UI",sans-serif}.body-blue{position:absolute;left:100px;right:0;top:30px;bottom:30px;background:#aacbea}.topline{position:absolute;left:111px;top:4px;font-size:13px;color:#f1f7f9;letter-spacing:.3px}.hmi h1{position:absolute;left:160px;top:57px;margin:0;font-size:29px;line-height:35px;font-weight:400}.hmi button{border:0;border-radius:0;padding:0;background:transparent;color:inherit}.hmi svg{display:block;width:100%;height:100%;pointer-events:none}.hmi .next{position:absolute;left:14px;top:132px;width:70px;height:66px;color:#eef4f6}.hmi .person{position:absolute;left:16px;top:320px;width:66px;height:98px;color:#eef4f6}.hmi .menu{position:absolute;left:14px;top:668px;width:72px;height:88px;color:#eef4f6}.hmi .clean{position:absolute;left:1222px;top:30px;width:44px;height:48px;opacity:.7}.pref-list{position:absolute;left:154px;top:118px;width:1044px}.hmi .pref-row{display:grid;grid-template-columns:486px 1fr;align-items:center;text-align:left;width:1044px;height:42px;font-size:21px;line-height:30px}.pref-label{padding-left:6px;white-space:nowrap}.pref-value{display:flex;align-items:center;min-height:30px;white-space:nowrap}.pref-value.muted{color:#627b8b}.pref-row[data-behavior="session-toggle"] .pref-value{color:#101c22}.pref-row[data-behavior="destination"] .pref-value{width:40px;height:30px;color:#263d49}.clock{position:absolute;left:5px;top:777px;font-size:13px;color:#183e4a}.hmi.zones [data-region]{outline:2px solid #d2a122;outline-offset:-2px}.hmi.zones [data-region]:hover{background-color:#f4d76c55}.section{margin:0 24px 18px}.lead{background:#fff5d9;border-left:4px solid #a97c22;padding:13px}.detail{display:grid;grid-template-columns:1fr 1fr;gap:14px}.detail article{border:1px solid #d3e0d8;padding:13px}.detail h3{font-size:16px;margin:0 0 7px}.detail p{margin:0}.refs{display:flex;gap:12px;flex-wrap:wrap;margin:12px 0}.route{border:1px solid #c1d5c7;padding:14px;background:#f3f9f5;margin-top:14px}.route pre{white-space:pre-wrap;overflow-wrap:anywhere;font-size:13px}.chips{display:flex;align-items:center;gap:10px;flex-wrap:wrap}.chip{border:1px solid #c8dacf;background:#eff7f1;padding:7px 10px}.tablewrap{overflow:auto}table{border-collapse:collapse;width:100%;font-size:14px}th,td{padding:10px;border-bottom:1px solid #d2dfd6;text-align:left;vertical-align:top}th{background:#edf5ef}.section li{margin:7px 0}footer{padding:0 24px 24px;font-size:14px}.capture .hmi{position:fixed;left:0;top:0;transform:none!important;z-index:1000}.capture .stage{width:1280px;height:800px}.capture .card{overflow:visible}@media(max-width:1100px){.compare{grid-template-columns:1fr;padding:14px}.section{margin:0 14px 14px}.detail{grid-template-columns:1fr}header{padding:18px}.toolbar{padding:12px}}
'''
opts=''.join('<option value="'+a['id']+'">'+a['id']+' · '+escape(a['title'])+'</option>' for a in actions)
rows=''.join('<tr><td><button class="pick" data-pick="'+a['id']+'">'+a['id']+'</button></td><td>'+escape(a['title'])+'</td><td>'+escape(a['target_rule'])+'</td><td>'+escape(a['data_source'])+'</td><td>'+escape(a['gate'])+'</td></tr>' for a in actions)
html='''<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>PB11 · User preferences 1 · So sánh manual</title><style>__CSS__</style>
<header><span class="tag">PB11-P1 · BẢN ĐỀ XUẤT · UI/FUNCTION NOT_REVIEWED</span><h1>Tùy chọn người dùng — trang 1</h1><p>Giữ danh sách thiết lập và thanh trái theo manual. Chỉ chuẩn bị trang 1; các trang 2–4 và thư viện vật liệu duyệt riêng.</p><p><a href="../../APPROVALS.md">Sổ duyệt</a> · <a href="PB11_P1_REVIEW.md">Hồ sơ trang 1</a> · <a href="PB11_P1_DATA_SOURCES.md">Nguồn và phạm vi dữ liệu</a> · <a href="../../references/manuals/cybtouch-v16.pdf#page=14">Manual PDF14 / in 15/97</a></p></header>
<nav class="toolbar"><label>Ảnh nguồn <select id="source-mode"><option value="focus">Phần trang 1 nhìn thấy</option><option value="full">Montage đầy đủ</option></select></label><label>Nhãn UI <select id="lang"><option value="vi">Việt</option><option value="en">English</option></select></label><label>Dữ liệu <select id="settings-state"><option value="sample">Tùy chọn mẫu</option><option value="unloaded">Chưa nạp cài đặt</option></select></label><label>Context mẫu <select id="profile"><option value="dual">Y1–Y2</option><option value="single">Y đơn</option></select></label><button id="reset">Đặt lại bản xem</button><button id="zones">Hiện vùng đối chiếu</button></nav>
<main class="compare"><section class="card"><h2>Nguồn · User preference 1 trong montage</h2><a href="../../ui-reference/assets/embedded/R01/xref-00080.png"><div class="source-focus" id="source-focus"><img src="../../ui-reference/assets/embedded/R01/xref-00080.png" alt="Montage gốc Preferences trong manual"><div class="source-occlusion">Phần trang 1 bị trang 2 che trong ảnh gốc</div></div></a><p class="note">Manual chỉ có ảnh ghép 866 × 719; vùng trang 1 khoảng 296 × 167. Không có ảnh toàn trang 1 không bị che. Phần che được đánh dấu, không khôi phục bằng suy đoán.</p><p class="note"><a href="../../ui-reference/assets/pages/R01/pdf-014.png">Mở PDF14 có đường vào/thoát</a> · <a href="../../ui-reference/assets/pages/R01/pdf-015.png">PDF15: các thiết lập</a> · <a href="../../ui-reference/assets/pages/R01/pdf-016.png">PDF16: BDC/menu</a></p></section><section class="card"><h2>Đề xuất PB11-P1 · <span id="variant-label"></span></h2><div class="stage">__NATIVE__</div><p class="note">1280 × 800 · Việt/Anh · mm cố định. <a id="native-link" href="assets/pb11-p1/sample-vi.png">Mở ảnh native</a>. Chạm Language để xem đổi ngôn ngữ trong phiên minh họa.</p></section></main>
<section class="section"><h2>Luồng và dữ liệu để kiểm tra</h2><div class="chips"><span class="chip">Menu → …</span><span>→</span><span class="chip">User preferences → trang 1</span><span>→ Menu để thoát</span></div><p id="session-note">Chỉ thay đổi bản xem trong bộ nhớ; chưa có lưu cài đặt thật.</p><p>Profile ở thanh duyệt tài liệu chỉ chọn context mẫu, không phải chức năng đổi cấu hình máy trên trang này. Language không đổi part/bend, đơn vị mm hoặc tọa độ.</p><div class="route" id="route-demo" hidden><strong id="route-title"></strong><p id="route-text"></p><pre id="route-context"></pre><a id="route-link" href="REVIEW-NAVIGATION.html">Mở tài liệu đích</a><p class="note">Đây là minh họa destination/caller, không tích hợp hoặc sửa các prototype đã được duyệt.</p><button class="pick" id="route-close">Đóng minh họa</button></div></section>
<section class="section"><h2>Tra tác dụng và nguồn dữ liệu từng mục</h2><label>Mục <select id="action-choose">__OPTS__</select></label><h3 id="action-title"></h3><p class="lead" id="action-gate"></p><div class="refs" id="source-links"></div><div class="detail" id="details"></div></section>
<section class="section"><h2>Điểm cần kiểm tra khi duyệt</h2><ul><li>Danh sách 11 hàng và Next / vùng người / Menu / tab lau màn hình theo vùng nhìn thấy trong nguồn; không thêm nút đổi profile, Save, Start hoặc Stop vào native.</li><li>Việt/Anh và mm đã chốt. Force units và force/length còn —; không tự chọn ton/tons/kN. N/mm² và yes2 là đề xuất giữ cố định, không phải mở mọi lựa chọn nguồn.</li><li>Show axes = no không có nghĩa ẩn mọi vị trí; manual vẫn mô tả Y1/X/R xuất hiện khi dầm di chuyển.</li><li>Show bent part để sau theo mốc dạng số. Materials chỉ là cửa vào PB07, chưa mở sửa thư viện hoặc dùng mật khẩu level 2 của hãng.</li><li>BDC là bù chung luôn áp dụng trong nguồn, khác bù từng bend; bản đích giữ — mm tới khi đủ mapping/calibration và quy tắc phối hợp.</li><li>Giữ rail trái / menu dưới theo bố cục hiện hành; chạm không mirror UI đã duyệt. Giá trị hàng menu vertical trong ảnh nguồn bị che, không khẳng định đã đọc được Bottom từ ảnh.</li></ul></section>
<section class="section"><h2>18 mục đối chiếu của trang 1</h2><div class="tablewrap"><table><thead><tr><th>ID</th><th>Mục</th><th>Đề xuất đích</th><th>Nguồn dữ liệu</th><th>Gate</th></tr></thead><tbody>__ROWS__</tbody></table></div></section>
<footer>PB11-P1: UI NOT_REVIEWED / function NOT_REVIEWED. Các baseline đã duyệt giữ nguyên. Bản xem không lưu settings hoặc phát lệnh SMC606; 60 acceptance sản phẩm vẫn NOT_RUN.</footer>
<script>
const data=__DATA__;
const stackIcon=__STACK__;let lang='vi',settingsState='sample',profile='dual',selected='UF05';
const partContext={part:'DEMO-3MM',bend:2,dirty:true,selection:{backgauge:'R'},nominal:{X:198.62,R:20,Z1:40,Z2:160}};
const sessionPreferences={language:'vi',lengthUnit:'mm',forceUnit:null,forcePerLengthUnit:null,bdcOffset:null};
const tr=(vi,en)=>lang==='vi'?vi:en;
function fit(){document.getElementById('draft').style.transform='scale('+(document.querySelector('.stage').clientWidth/1280)+')'}
function displayValue(f){if(f.sample==='icon')return stackIcon;if(f.sample==='dynamic-language')return settingsState==='unloaded'?'—':sessionPreferences.language==='vi'?'VI':'EN';if(f.sample==='left')return tr('Trái','Left');if(f.sample==='bottom')return tr('Dưới','Bottom');if(f.sample==='deferred')return tr('Để sau','Deferred');if(settingsState==='unloaded'&&['proposed-readonly'].includes(f.mode))return '—';return f.sample}
function render(){document.getElementById('native-title').textContent=tr('Tùy chọn người dùng 1','User preference 1');document.getElementById('native-top').textContent=settingsState==='unloaded'?tr('MÔ PHỎNG · CHƯA NẠP CÀI ĐẶT','SIMULATION · SETTINGS NOT LOADED'):tr('MÔ PHỎNG · TUỲ CHỌN MẪU','SIMULATION · EXAMPLE PREFERENCES');document.getElementById('pref-list').innerHTML=data.fields.map(f=>'<button class="pref-row" data-region="'+f.element+'" data-behavior="'+f.mode+'"><span class="pref-label">'+tr(f.vi,f.en)+'</span><span class="pref-value '+(['fixed','unavailable','deferred','proposed-readonly'].includes(f.mode)?'muted':'')+'">'+displayValue(f)+'</span></button>').join('');document.getElementById('variant-label').textContent=settingsState+' / '+lang;document.getElementById('native-link').href='assets/pb11-p1/'+settingsState+'-'+lang+'.png';fit()}
function inspect(id){const a=data.actions.find(a=>a.id===id);if(!a)return;selected=id;document.getElementById('action-choose').value=id;document.getElementById('action-title').textContent=id+' · '+a.title;document.getElementById('action-gate').textContent='NOT_REVIEWED · '+a.gate;const refs=document.getElementById('source-links');refs.replaceChildren();for(const n of a.source_pages){const link=document.createElement('a');link.href='../../references/manuals/cybtouch-v16.pdf#page='+n;link.textContent='R01 PDF'+n+' / in '+(n+1)+'/97';refs.appendChild(link)}const details=document.getElementById('details');details.replaceChildren();for(const[label,key]of [['Nguồn xác nhận','source_confirms'],['Nguồn chưa đủ','source_does_not_confirm'],['Đề xuất cho trang đích','target_rule'],['Tác động dữ liệu','state_and_data_effect'],['Nguồn / trách nhiệm logic','data_source']]){const item=document.createElement('article'),h=document.createElement('h3'),p=document.createElement('p');h.textContent=label;p.textContent=a[key];item.append(h,p);details.appendChild(item)}}
function showRoute(type){const routes={next:['Đích: PB11 trang 2','Trang 2 sẽ được rà ở lượt khác; bản xem này không tạo trang 2 hoặc bật các thiết lập của nó.','../../references/manuals/cybtouch-v16.pdf#page=17'],status:['Đích: PB10 → trở lại PB11 trang 1','Đề xuất giữ caller PB11-P1 và preference đang xem. Link dưới chỉ mở hồ sơ PB10 đã duyệt, chưa tích hợp caller vào prototype cũ.','REVIEW-PB10.html'],menu:['Đích: Menu → …','Thoát Preferences về tầng menu trước theo NAV-MENU-B01; không thực hiện Quit hoặc lưu chương trình.','REVIEW-NAVIGATION.html'],materials:['Đích: PB07 — Vật liệu','PB07 chưa rà riêng. Chỉ minh họa cửa vào, không sửa/xóa/thêm material hoặc dùng mật khẩu của hãng.','REVIEW-ALL-PAGES.html#materials'],clean:['Lau màn hình — luồng còn mở','Chưa chốt cách khóa/thoát cleaning. Bản xem chỉ giải thích, không khóa thao tác hoặc dùng timeout giả.','../../references/manuals/cybtouch-v16.pdf#page=12']};const r=routes[type];if(!r)return;document.getElementById('route-demo').hidden=false;document.getElementById('route-title').textContent=r[0];document.getElementById('route-text').textContent=r[1];document.getElementById('route-link').href=r[2];document.getElementById('route-context').textContent=JSON.stringify({caller:'PB11-P1',profile,partContext,preferences:sessionPreferences},null,2)}
function showVariant(v){lang=v.lang;settingsState=v.state;sessionPreferences.language=settingsState==='sample'?lang:null;document.getElementById('lang').value=lang;document.getElementById('settings-state').value=settingsState;document.getElementById('route-demo').hidden=true;document.getElementById('session-note').textContent='Chỉ thay đổi bản xem trong bộ nhớ; chưa có lưu cài đặt thật.';render()}
document.getElementById('draft').addEventListener('click',e=>{const node=e.target.closest('[data-region]');if(!node)return;const a=data.actions.find(a=>a.element===node.dataset.region);if(a)inspect(a.id);const key=node.dataset.region;if(key==='language'){if(settingsState==='sample'){sessionPreferences.language=sessionPreferences.language==='vi'?'en':'vi';lang=sessionPreferences.language;document.getElementById('lang').value=lang;render();document.getElementById('session-note').textContent='Đã đổi ngôn ngữ trong phiên minh họa; chưa lưu settings thật.'}else document.getElementById('session-note').textContent='Cài đặt chưa nạp; chưa nhận thay đổi ngôn ngữ hoặc tạo mặc định đã lưu.'}else if(['next','status','menu','materials','clean'].includes(key))showRoute(key)});
document.getElementById('source-mode').onchange=e=>document.getElementById('source-focus').classList.toggle('full',e.target.value==='full');document.getElementById('lang').onchange=e=>showVariant({lang:e.target.value,state:settingsState});document.getElementById('settings-state').onchange=e=>showVariant({lang,state:e.target.value});document.getElementById('profile').onchange=e=>{profile=e.target.value;document.getElementById('route-demo').hidden=true};document.getElementById('reset').onclick=()=>showVariant({lang:'vi',state:'sample'});document.getElementById('zones').onclick=()=>document.getElementById('draft').classList.toggle('zones');document.getElementById('route-close').onclick=()=>document.getElementById('route-demo').hidden=true;document.getElementById('action-choose').onchange=e=>inspect(e.target.value);document.querySelectorAll('[data-pick]').forEach(b=>b.onclick=()=>inspect(b.dataset.pick));window.addEventListener('resize',fit);window.showVariant=showVariant;window.inspect=inspect;render();inspect(data.actions.some(a=>a.id===location.hash.slice(1))?location.hash.slice(1):selected);
</script></html>'''
html=html.replace('__CSS__',css).replace('__NATIVE__',native).replace('__OPTS__',opts).replace('__ROWS__',rows).replace('__DATA__',json.dumps(data,ensure_ascii=False)).replace('__STACK__',json.dumps(stack))
(O/'REVIEW-PB11-P1.html').write_text(html,encoding='utf-8')

source_doc='''# PB11-P1 — nguồn và phạm vi dữ liệu của trang 1

**DRAFT / PROPOSED.** PB11/PB11-P1 chưa được duyệt UI/function. [APPROVALS.md](../../APPROVALS.md) chọn baseline, không dùng mới nhất làm chuẩn. Đây là nguồn/ý nghĩa logic cho Codex, chưa chọn transport, SDK/register, framework hoặc nơi chạy thuật toán.

| Thiết lập / nhóm | Nguồn dự kiến | Có lấy trực tiếp từ SMC606 không? | Phạm vi bản phác |
| --- | --- | --- | --- |
| Language | Application preferences + tài nguyên Việt/Anh | Không mặc định | Đổi nhãn trong phiên; không dịch tên part/tool hoặc đổi số |
| Length units | mm theo lựa chọn C03 | Không | Chỉ đọc mm; không thực thi conversion |
| Force / Force-length units | Đơn vị công nghệ và tool metadata | Không mặc định là unit controller | Chưa chọn, giữ —; cần quy ước metric/US và conversion rõ |
| Sigma units | Đơn vị dữ liệu thư viện vật liệu | Không là cảm biến/analog SMC | Đề xuất N/mm²; không chọn sigma vật liệu mới |
| Show axes position values | Render preference của HMI; giá trị vị trí từ runtime contract PB10 | Preference là application; feedback có đường thu nhận riêng | Đề xuất yes2 cố định, không thay poll rate/servo loop hoặc datum |
| Show bent part | Tùy chọn đồ họa của ứng dụng | Không | Để sau theo mốc dạng số |
| Materials | Thư viện/tool-material snapshots và quyền ứng dụng | Không là bảng vật liệu có sẵn trong SMC | Chỉ cửa vào PB07; không CRUD hoặc áp password level 2 của hãng |
| BDC correction | Bù chung/calibration/process mapping | Chưa chốt nơi thực thi; không đoán một register offset | Read-only — mm; cần datum/đơn vị/dấu, thứ tự áp bù, version, quyền và validation |
| Menu horizontal / vertical | Bố cục sidebar/popup UI | Không | Giữ trái/dưới, không mirror baseline hiện hành |
| Next / Menu / Status | Navigation/caller của ứng dụng | Không là motion request | Chỉ minh họa route; giữ part/bend/preferences và không khởi động lại request |
| Cleaning / clock | Input/display subsystem và clock của HMI | Không mặc định | Cleaning còn flow mở; clock chỉ hiển thị, chỉnh giờ ở nhánh khác |

## Quy tắc dữ liệu quan trọng

- Giá trị chưa nạp khác mặc định đã lưu. Force units, Force/Length và BDC chưa xác định giữ null/—, không tự điền tấn hoặc 0.
- Mốc hiện tại chỉ giữ sessionPreferences trong bộ nhớ bản xem; không ghi persistent storage, machine parameter, I/O hoặc controller. Cơ chế lưu/rollback/lỗi ghi preference phải đặc tả theo runtime HMI sau; chính sách bấm Lưu đã chốt cho part không tự chứng minh preference cũng dùng cùng cơ chế.
- Đổi Việt/Anh chỉ đổi nhãn/chọn language; không thay unit/datum, part/bend, nominal, tool/material hoặc correction. Profile ở toolbar là context duyệt tài liệu, không là field đổi cấu hình máy trên page 1.
- BDC correction nguồn là bù cố định luôn áp dụng và không hiện ở Corrections. Không suy công thức cộng bù từ screenshot; cần định nghĩa mapping/calibration, version và chỗ áp để tránh cộng hai lần với bù từng bend hoặc springback.
- Show axes mode là policy hiển thị, không là chế độ chuyển động hoặc lệnh đồng bộ. Nguồn no vẫn mô tả vài giá trị khi dầm chuyển động; không ánh xạ no thành boolean hide-all.
- Force, Sigma và Force/Length là đơn vị khác nhau; sigma không là lực chấn hoặc tín hiệu cảm biến. Đơn vị hiển thị và đặc tính vật liệu/thực tế máy là các dữ liệu riêng.
- Bật Right/Top, cleaning thật, chỉnh BDC hoặc mode hiển thị mới là thay đổi có scope cần đặc tả; không âm thầm sửa các baseline đã được duyệt.

## Phần kỹ thuật còn cần chốt khi triển khai

Settings schema/version; persistence và lỗi ghi; quyền đối với dữ liệu công nghệ; cách apply/revert; unit conventions và conversions; cách thay đổi preference khi đang có motion; datum/calibration/BDC và fingerprint kết quả; caller/dirty preference khi điều hướng; cleaning flow; runtime HMI. Chưa chọn giá trị lực mặc định, role/password, ngưỡng, timeout hoặc API/register nào.

Nguồn tham chiếu: [PB11 trang 1](PB11_P1_REVIEW.md), [PB10 data meanings đã duyệt](../../approved/PB10/B01/DATA_SOURCES.md), [hợp đồng dữ liệu chung](DATA_AND_CALC_CONTRACT.md), [khảo sát SMC606](../../RESEARCH-SMC606-BAS.md). Không chạy SDK, vendor sample hoặc phần cứng trong task này.
'''
(O/'PB11_P1_DATA_SOURCES.md').write_text(source_doc,encoding='utf-8')
md='''# PB11-P1 — User preferences / Tùy chọn người dùng, trang 1

**UI NOT_REVIEWED / function NOT_REVIEWED.** Người dùng giao chuẩn bị trang 1 và báo để kiểm tra; chưa duyệt các đề xuất bên trong. [APPROVALS.md](../../APPROVALS.md) là authority. PB11 là nhóm nhiều trang; duyệt trang 1 sau này không tự duyệt toàn bộ nhóm, trang 2–4 hoặc thư viện Materials.

[Mở bản đối chiếu](REVIEW-PB11-P1.html) · [Metadata](PB11_P1_REVIEW.json) · [Nguồn/ý nghĩa dữ liệu](PB11_P1_DATA_SOURCES.md).

## Hướng bố cục và phạm vi đã được giao

Dùng 1280 × 800, Việt/Anh và mm theo lựa chọn hiện hành. So ba hướng: card dashboard cũ (khác nguồn), dùng ảnh hãng làm UI (không tạo đặc tả đích), dựng lại danh sách page 1 theo vùng nhìn thấy và chữ manual (chọn). Giữ Next / icon người / Menu và tab cleaning; không tự thêm logo PB, nút Save/Stop hoặc chọn profile vào native vì không có ở phần source trang 1 đang nhìn thấy.

Chỉ trang 1. Trang 2–4, Set clock, Material CRUD, customization cột/nút và machine parameters không thuộc lượt dựng này. Các prototype/baseline PB01/PB09/PB10/NAV-MENU giữ nguyên.

## Nguồn và giới hạn ảnh

R01 V1.6 January 2024: đọc PDF14–17, đối chiếu PDF12 cho Status/Cleaning; mở PNG toàn trang PDF14/15/16 và X00080 (866 × 719). PDF14 in 15/97 chỉ có montage xếp các trang chồng nhau. Khung đầu khoảng x20/y15/w296/h167; vùng x107/y108/w189/h59 bên trong khung bị trang 2 che. Bản xem dùng CSS focus crop và hatch đánh dấu phần che, ảnh gốc giữ nguyên. Có nút xem toàn montage và link nguyên trang. Không tuyên bố có ảnh trang 1 đầy đủ hoặc khôi phục chữ bị che.

Các hàng và semantics lấy thêm từ chữ PDF14–17. Giá trị menu vertical không đọc được trong vùng che; Dưới ở đích là đề xuất theo bố cục đang có, không là giá trị OEM đã xác minh. Không chọn đơn vị lực hoặc sigma số từ chữ/ảnh mẫu.

## 11 hàng và hành vi đề xuất

Language: chạm đổi VI/EN trong phiên minh họa khi settings đã nạp. Length mm cố định. Force/Force-length —. Sigma đề xuất N/mm², Show axes đề xuất yes2 cố định để khớp actual hiện dưới target của PB01. Show bent part để sau, Materials chỉ mở mô tả route PB07. BDC chỉ đọc — mm; giữ trái/dưới cho menu. Các giá trị cần quyết định chưa được nâng thành APPROVED bởi việc dựng bản xem.

Nguồn no/yes1/yes2 có ý nghĩa khác nhau: no vẫn hiển thị Y1/X/R khi dầm chuyển động, yes1 hiển thị Y1/Y2 trong chuyển động tương ứng, yes2 thường trực. Không dùng một boolean hide-all. BDC nguồn luôn áp dụng và không hiện trong Corrections; phải tách khỏi bù từng bend và mapping servo trước khi cho sửa.

Profile toolbar chỉ chọn context mẫu, không thay cấu hình máy. Page 1 dùng cùng layout cho hai profile nên chỉ tạo bốn ảnh native: Việt/Anh × sample/unloaded, tránh ảnh trùng cho cùng UI. Chưa nạp dùng — cho thiết lập động; mm/trái/dưới là lựa chọn phạm vi được ghi riêng, không giả thành cấu hình vừa đọc được từ máy.

Menu đề xuất thoát về tầng … theo policy NAV-MENU-B01. Next chỉ minh họa trang 2. Icon người tap → PB10 là suy luận vị trí vùng Status; giữ dấu suy luận và chưa bật hold đổi mode. Cleaning chỉ giải thích, không khóa chạm hoặc chọn timeout giả. Link tới trang khác dùng để tra hồ sơ, không tự tích hợp caller vào prototype cũ.

## 18 mục đối chiếu

| ID | Mục | Gate |
| --- | --- | --- |
'''
for a in actions:md+='| '+a['id']+' | '+a['title']+' | '+a['gate']+' |\n'
for a in actions:
    md+='\n### '+a['id']+' — '+a['title']+'\n\n'
    for label,key in [('Nguồn xác nhận','source_confirms'),('Nguồn chưa đủ','source_does_not_confirm'),('Đề xuất đích','target_rule'),('Tác động','state_and_data_effect'),('Nguồn dữ liệu logic','data_source')]:md+='**'+label+':** '+a[key]+'\n\n'
    md+='Nguồn: '+', '.join('[R01 PDF'+str(n)+'](../../references/manuals/cybtouch-v16.pdf#page='+str(n)+')' for n in a['source_pages'])+'.\n'
md+='''
## Checklist chuẩn bị và duyệt

- [x] Đọc registry/baseline và scope người dùng giao.
- [x] Đọc nguồn/mở ảnh, đánh dấu montage occlusion và phân biệt source/đích.
- [x] Dựng danh sách, route và source contract sơ bộ; không thay baseline.
- [ ] Kiểm tra native, các field, luồng và viewport; report assets/pb11-p1/VALIDATION.json.
- [ ] Người dùng kiểm tra/duyệt trang 1; parent PB11 và các trang khác giữ scope riêng.

Lượt này chỉ là hồ sơ/bản xem, không sản phẩm hoặc mapping controller. 60 acceptance sản phẩm vẫn NOT_RUN.
'''
(O/'PB11_P1_REVIEW.md').write_text(md,encoding='utf-8')
for p,h in protected.items():assert sha(p)==h,p
print(json.dumps(dict(page='PB11-P1',status='DRAFT',actions=len(actions),fields=len(fields),native_variants=len(views),approved_files_unchanged=len(protected)),ensure_ascii=False))
