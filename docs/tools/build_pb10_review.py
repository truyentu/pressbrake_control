"""Build the PB10 review dossier only; never a controller or product UI."""
from pathlib import Path
from html import escape
import argparse,hashlib,json,re,runpy

parser=argparse.ArgumentParser()
parser.add_argument('--docs',type=Path,default=Path(__file__).resolve().parents[1])
parser.add_argument('--out',type=Path)
args=parser.parse_args();D=args.docs.resolve();O=(args.out or D/'drafts/v0.1').resolve()
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest().upper()
authority=(D/'APPROVALS.md').read_text(encoding='utf-8')
registry=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',authority,re.S)[1])
entry=next(e for e in registry['screens'] if e['id']=='PB10')
assert entry['layout']=='NOT_REVIEWED' and entry['functions']=='NOT_REVIEWED','PB10 already approved; do not replay its draft generator.'
assert runpy.run_path(str(D/'tools/verify_approvals.py'))['verify'](D)['status']=='PASS'
frozen={p:sha(p) for p in (D/'approved').rglob('*') if p.is_file()}
O.mkdir(parents=True,exist_ok=True)

actions=[]
def add(element,title,box,pages,known,unknown,target,effect,gate='PROPOSED_DESIGN',kind='Vùng / dữ liệu'):
    actions.append(dict(id=f'SF{len(actions)+1:02}',element=element,title=title,bbox=box,source_pages=pages,source_confirms=known,source_does_not_confirm=unknown,target_rule=target,state_and_data_effect=effect,gate=gate,kind=kind,status='NOT_REVIEWED'))
add('brand','Dấu PB / icon nguồn',[12,20,76,76],[13,61],
 'Ảnh nguồn có icon motor bơm ở góc trên; nhận diện pump đã có ở PB01/PB09.',
 'Không có cơ sở dùng nó làm enable/reset servo của máy điện.',
 'Giữ dấu PB không phát lệnh theo quyết định loại hydraulics đã chốt ở các trang trước.',
 'Chạm trong tài liệu chỉ chọn lời giải thích; không đổi trạng thái máy.','EXCLUDED_HYDRAULICS','Hiển thị')
add('back','Mũi tên quay lại',[12,348,76,76],[13],
 'PDF13 chỉ rõ mũi tên trái để thoát Status.',
 'Nguồn không đặc tả đầy đủ context/bend/selection được khôi phục.',
 'Đề xuất quay về đúng trang gọi PB09 hoặc PB01 theo NAV-MENU-B01; giữ part/bend/selection, không tự khởi động yêu cầu cũ.',
 'Bản xem mở bảng minh họa trang đích và context giữ nguyên, không sửa prototype đã duyệt.',kind='Điều hướng')
add('scope','Tracer / Scope tracer',[12,470,76,76],[13],
 'Nguồn mô tả ghi trạng thái máy và I/O phục vụ chẩn đoán chu kỳ; xuất Scope traces qua Transfer cần level 3 trong hệ nguồn.',
 'Thiếu sampling, định dạng, bộ đệm, quyền của máy đích; không tự chép level/password nguồn.',
 'Giữ slot riêng và mờ trong bản đầu; ghi trace thật là task sau. Không gán cùng hành vi với Beam trace.',
 'Không tạo recording, file, USB hoặc lệnh chuyển động.','DEFERRED_SCOPE_RECORDER','Nút để sau')
add('beam-trace','Beam trace',[12,578,76,76],[13,17],
 'PDF17: preference Beam trace cho hiện nút; bật/tắt nút để bắt đầu/dừng ghi, preference Auto open cho mở đồ thị khi kết thúc.',
 'Không có recorder/sampling hoặc đủ các thao tác đồ thị cho máy đích.',
 'Giữ slot Beam trace riêng, mờ. Đồ thị nguồn chỉ là ảnh tham khảo; chưa dựng biểu đồ giả hoặc recorder.',
 'Không bật preference/ghi trace/chạy chu kỳ.','DEFERRED_BEAM_TRACE','Nút để sau')
add('digital-in','Đầu vào số',[114,92,382,672],[13,17],
 'Nguồn có cột digital input với địa chỉ, tên và chỉ báo trạng thái.',
 'Địa chỉ X2.x, tên và polarity của máy nguồn không xác minh mapping SMC606.',
 'Hiển thị chỉ đọc ID, tên và ON/OFF/?; dữ liệu mẫu dùng namespace SIM, unknown không tự thành OFF.',
 'Chọn hàng chỉ xem ý nghĩa. Không đảo bit, không tạo input phần cứng.',kind='Dữ liệu chỉ đọc')
add('digital-out','Đầu ra số',[496,92,382,672],[13,17],
 'Nguồn có cột digital output riêng.',
 'Màu sáng của ảnh không chứng minh output máy đích hay trạng thái an toàn.',
 'Hiển thị chỉ đọc output snapshot cùng ID/tên/validity; không có thao tác force/toggle output.',
 'Dữ liệu chương trình và mọi bit fixture giữ nguyên khi chạm.',kind='Dữ liệu chỉ đọc')
add('supply','Chỉ báo 24V I/O',[657,94,107,31],[13],
 'Ảnh có hai ô màu cạnh nhãn 24V_IO.',
 'Không có định nghĩa đầy đủ từng ô/nguồn đo, ngưỡng và mapping máy đích.',
 'Giữ vị trí báo 24V I/O nhưng dùng — khi chưa cấu hình. Không biến hai ô nguồn thành kênh đã xác minh.',
 'Chỉ hiển thị, không đóng nguồn hoặc cấp quyền motion.','OPEN_IO_SUPPLY_MAPPING','Chỉ báo chưa cấu hình')
add('overload','Chỉ báo quá tải I/O',[766,94,107,31],[13],
 'Ảnh có ô Overload cạnh trạng thái cấp I/O.',
 'Thiếu logic/polarity/phạm vi. Không được coi đó là giới hạn lực chấn hay torque servo.',
 'Giữ vị trí chỉ báo, — khi chưa cấu hình; độc lập với lực Manual và trạng thái trục.',
 'Không reset lỗi hoặc cho phép chuyển động.','OPEN_IO_OVERLOAD_MAPPING','Chỉ báo chưa cấu hình')
add('axis-values','Bảng vị trí trục',[878,92,384,242],[13],
 'Ảnh nguồn có Y1/Y2/X/R/Z1/Z2 và một cột mang nhãn Set position.',
 'Không chứng minh cột đó là actual/encoder; chưa có datum hoặc register máy đích.',
 'Đề xuất trong cùng khối hiển thị hai cột Đặt/Thực (mm), đọc riêng từ dữ liệu tương ứng. Profile Y chỉ có Y; Y1–Y2 có hai phía. Không nhập/Teach.',
 'Unknown/stale hiện —; không sao setpoint sang actual hoặc xóa dữ liệu part.',kind='Dữ liệu chỉ đọc')
add('axis-state','Chỉ báo trạng thái từng trục',[914,163,66,170],[13],
 'Nguồn nêu active/in tolerance, moving, inactive và/hoặc outside tolerance; artwork tĩnh dùng xanh cho dòng đầu, đỏ cho cả hai dòng sau.',
 'Không phân biệt đủ moving và inactive/outside bằng màu ảnh; không có quy tắc nhấp nháy được chứng minh.',
 'Đề xuất tag có chữ: ĐẠT/CHẠY/NGOÀI/?; xanh/lam/đỏ/xám là thiết kế đích cần duyệt, không khẳng định palette động của hãng.',
 'Trạng thái mẫu được chọn độc lập; không suy dung sai từ sai lệch số hoặc màu.',kind='Chỉ báo theo dữ liệu')
add('analog-in','Đầu vào analog',[878,334,384,128],[13],
 'Nguồn có Analog inputs, ảnh minh họa Crowning và đơn vị V.',
 'Không chứng minh máy đích có kênh analog/crowning hoặc sensor lực tương ứng.',
 'Giữ khối analog input, chỉ hiển thị kênh được cấu hình với đơn vị nguồn; bản mẫu có AI.SIM1 ghi rõ mẫu. Chưa có dữ liệu dùng —.',
 'Không đọc ADC thật hoặc hiệu chuẩn sensor.','OPEN_ANALOG_CAPABILITY','Dữ liệu chỉ đọc')
add('analog-out','Đầu ra analog',[878,462,384,173],[13],
 'Nguồn có Analog outputs, ví dụ speed setpoint và pressure thuộc máy nguồn.',
 'Không suy máy servo điện dùng analog speed/pressure từ ảnh.',
 'Giữ khối analog output cho dữ liệu chỉ đọc theo capability; tên AO.SIM chỉ là fixture. Không sao pressure/pump vào chức năng đích.',
 'Chạm không ghi DAC/voltage hoặc đổi setpoint.','OPEN_ANALOG_CAPABILITY','Dữ liệu chỉ đọc')
add('stop','STOP / DỪNG',[1128,652,136,110],[13],
 'Ảnh Status có nút STOP đỏ dưới phải.',
 'PDF13 không đặc tả stop class, phạm vi hay completion feedback.',
 'Đề xuất gửi yêu cầu dừng context mô phỏng hiện tại; luôn nhận thao tác kể cả dữ liệu unknown. Chỉ báo đã dừng khi có phản hồi, không tự reset fault/reference.',
 'Preview đổi duy nhất nhãn yêu cầu dừng, không sửa actual/state/part/bend/selection.','PROPOSED_STOP_FEEDBACK_CONTRACT','Yêu cầu dừng')
add('phase','Thông báo chu trình / trạng thái',[110,770,1030,30],[13],
 'Chú thích cho biết có thể hiện cycle message nêu pha máy đang thực thi.',
 'Danh sách phase và mapping controller chưa đầy đủ.',
 'Hiển thị phase và dữ liệu nguồn; tách StopRequested khỏi phản hồi Stopped. Không dùng câu trạng thái để reset lỗi.',
 'Chỉ đổi nội dung hiển thị theo snapshot/request.',kind='Thông tin vận hành')
add('clock','Đồng hồ',[5,770,90,30],[13],
 'Ảnh có giờ ở góc trái dưới.',
 'Không có bằng chứng chạm giờ mở Set clock tại đây.',
 'Giữ đồng hồ hiển thị; mẫu cố định cho so ảnh, chỉnh giờ thuộc Preferences.',
 'Không đổi thời gian hệ thống.',kind='Hiển thị')
add('top-label','Dòng nhỏ trên cùng',[100,0,1180,30],[13],
 'Ảnh có dòng Archive alarms nhỏ trên cùng.',
 'Không có mô tả tap/hitbox để kết luận là cửa vào alarm history.',
 'Bản xem dùng dòng này để ghi MÔ PHỎNG · DỮ LIỆU MẪU/CHƯA CÓ DỮ LIỆU. Không tự nối PB12 từ nhãn nguồn.',
 'Không acknowledge/clear alarm hoặc đổi mode.',kind='Hiển thị nguồn dữ liệu')
add('footer-mark','Vùng icon nhỏ dưới phải',[1140,770,140,30],[13],
 'Ảnh có icon khóa và thanh màu ở góc dưới phải.',
 'Ý nghĩa cụ thể chưa được chú thích tại PDF13; không xác nhận role, enable hoặc tình trạng an toàn.',
 'Đề xuất dùng vị trí này ghi profile và nhãn mẫu; chưa gán lệnh/quyền dựa trên khóa/thanh màu của ảnh nguồn.',
 'Không unlock hoặc tạo quyền motion.','OPEN_SOURCE_FOOTER_ICONS','Hiển thị / khác nguồn')
add('entry','Vào Status và giữ trang gọi',None,[12,13],
 'Status Pages Zone truy cập được từ mọi trang; mũi tên thoát nằm bên trái.',
 'Hold đổi semi-auto có mâu thuẫn >2 s / >1 s; không tự đưa gesture đó vào PB10.',
 'Vào từ PB09/PB01 qua vùng Status, giữ caller và context. Rời PB09 không tiếp tục request đang giữ theo rule C16 đã chốt.',
 'Bản xem có lựa chọn trang gọi ở ngoài khung HMI; không thêm menu/shortcut vào native PB10.',kind='Luồng ngoài màn hình')

variants=[dict(id=f'{p}-{s}-{l}',profile=p,state=s,lang=l) for p in ['dual','single'] for s in ['sample','unknown','mixed'] for l in ['vi','en']]
inputs=[('SIM.I01','Pedal xuống','Pedal down',False),('SIM.I02','Pedal lên','Pedal up',False),('SIM.I03','Yêu cầu dừng','Stop request',False),('SIM.I04','Mốc X','X reference',True),('SIM.I05','Mốc R','R reference',True),('SIM.I06','Mốc Z1','Z1 reference',False),('SIM.I07','Mốc Z2','Z2 reference',False)]
outputs=[('SIM.O01','Cho phép Y1','Y1 enable',True),('SIM.O02','Cho phép Y2','Y2 enable',True),('SIM.O03','Cho phép X','X enable',True),('SIM.O04','Cho phép R','R enable',True),('SIM.O05','Cho phép Z1','Z1 enable',False),('SIM.O06','Cho phép Z2','Z2 enable',False),('SIM.O07','Tín hiệu mẫu 7','Example signal 7',False),('SIM.O08','Tín hiệu mẫu 8','Example signal 8',False)]
sources=[dict(path='ui-reference/assets/embedded/R01/'+f,sha256=sha(D/'ui-reference/assets/embedded/R01'/f),pdf_page=n) for f,n in [('xref-00064.png',13),('xref-00113.png',17),('xref-00114.png',17)]]
data=dict(screen='PB10',revision='PB10-DRAFT-R1',layout_status='NOT_REVIEWED',function_status='NOT_REVIEWED',documentation_only=True,product_implementation=False,native_size=[1280,800],source_manual='../../references/manuals/cybtouch-v16.pdf',source_manual_sha256=sha(D/'references/manuals/cybtouch-v16.pdf'),sources=sources,source_review_pages=[12,13,17,61],actions=actions,views=variants,inputs=inputs,outputs=outputs,axis_fixture=dict(Y=345.07,Y1=345.07,Y2=345.07,X=198.62,R=20.0,Z1=40.0,Z2=160.0),fixture_only=True,mapped_hardware_channels=[],io_supply=None,io_overload=None,limits=None,axis_tolerance=None,recorders_implemented=False,callers=['PB09','PB01'],approved_dependencies=['PB09-B03','NAV-MENU-B01'],source_aspect=[952,535],layout_note='Đối chiếu từng vùng, không pixel-identical: nguồn 952×535; đích 1280×800. Giữ ba cột và thứ tự nút. Thêm Đặt/Thực trong cùng khối trục và chữ đi kèm màu là đề xuất đích.')
data.update(data_contract='PB10_DATA_SOURCES.md',data_contract_status='PROPOSED_SOURCE_PLAN_UNVERIFIED_MAPPING',data_origin_stage='fixture-only',hardware_data_bindings_implemented=False)
(O/'PB10_REVIEW.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')

def icon(name):
    bodies={
    'back':'<path d="M52 31H14m0 0 13-12M14 31l13 12m25-12c15 1 14 20-8 20"/>',
    'scope':'<path d="M26 12l6 4 7-1 4 7 6 3-1 8-5 5-8 1-6-4-7 1-5-7 1-8 7-3z"/><path d="M22 27l6-5m2 13 8-9m6 14 15 14"/>',
    'trace':'<rect x="10" y="10" width="49" height="42"/><path d="M17 18v27h35M18 33l7-8 9 12 8-6 10 9M18 43l8-6 9 7 8-4 9 3"/>'}
    return '<svg viewBox="0 0 70 65" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="4" stroke-linecap="round" stroke-linejoin="round">'+bodies[name]+'</svg>'
native='''<div class="hmi" id="draft" aria-label="PB10 bản phác 1280 × 800">
<div class="topline region" data-region="top-label" id="native-top"></div><div class="blue-body"></div>
<div class="pb region" data-region="brand">PB</div>
<button class="back region" data-region="back" id="back" aria-label="Quay về trang gọi">__BACK__</button>
<button class="trace scope region" data-region="scope" disabled aria-label="Scope tracer để sau">__SCOPE__</button>
<button class="trace beam region" data-region="beam-trace" disabled aria-label="Beam trace để sau">__TRACE__</button>
<h1 id="native-title"></h1>
<section class="io input region" data-region="digital-in"><h2 id="in-title"></h2><div id="in-rows"></div></section>
<section class="io output region" data-region="digital-out"><h2 id="out-title"></h2><div class="supply region" data-region="supply">24V I/O <b>—</b></div><div class="overload region" data-region="overload"><span id="overload-label"></span> <b>—</b></div><div id="out-rows"></div></section>
<section class="axes region" data-region="axis-values"><h2 id="axes-title"></h2><div class="axis-head"><span></span><span id="state-label"></span><span id="set-label"></span><span id="actual-label"></span></div><div id="axis-rows"></div></section>
<section class="analog ain region" data-region="analog-in"><h2 id="ai-title"></h2><div id="ai-rows"></div></section>
<section class="analog aout region" data-region="analog-out"><h2 id="ao-title"></h2><div id="ao-rows"></div></section>
<button class="stop region" data-region="stop" id="stop"></button>
<span class="clock region" data-region="clock">13:12:07</span><span class="phase region" data-region="phase" id="native-phase"></span><span class="footermark region" data-region="footer-mark" id="native-footer"></span>
</div>'''.replace('__BACK__',icon('back')).replace('__SCOPE__',icon('scope')).replace('__TRACE__',icon('trace'))
css='''*{box-sizing:border-box}body{margin:0;color:#243f45;background:#edf2ef;font:16px/1.5 "Segoe UI",Arial,sans-serif}a{color:#216c7b}header{padding:20px 26px;background:#193f47;color:white}header h1{font-size:27px;margin:7px 0}header p{margin:6px 0}header a{color:#d6edf1}.tag{display:inline-block;background:#7a6426;padding:5px 10px;font-size:13px}.toolbar{display:flex;gap:12px;flex-wrap:wrap;padding:14px 24px;background:white;align-items:center}.toolbar label{display:flex;align-items:center;gap:6px;max-width:100%}button,select{font:inherit}button{cursor:pointer}button:disabled{cursor:default}.toolbar select,.toolbar button{padding:7px 9px;max-width:100%;background:#f4f8f6;color:#244c55;border:1px solid #bad0c8;border-radius:3px}.compare{display:grid;grid-template-columns:1fr 1fr;gap:18px;padding:20px 24px}.card,.section{background:white;border:1px solid #cadcd1;padding:17px;min-width:0}.card h2,.section h2{margin:0 0 13px;font-size:19px}.source img{display:block;width:100%;height:auto}.note{font-size:14px;color:#566d73}.stage{position:relative;width:100%;aspect-ratio:1.6;overflow:hidden}.hmi{width:1280px;height:800px;position:absolute;transform-origin:0 0;background:#4a99a9;color:#101c22;line-height:1.2;font-family:Arial,"Segoe UI",sans-serif;font-size:18px}.blue-body{position:absolute;left:100px;right:0;top:30px;bottom:30px;background:#aacbea}.topline{position:absolute;left:110px;top:3px;height:22px;font-size:13px;color:#f0f7f8;letter-spacing:.3px}.pb{position:absolute;left:14px;top:20px;width:73px;height:73px;border:3px solid white;border-radius:50%;display:grid;place-items:center;font:bold 29px Arial;color:white}.hmi h1{position:absolute;left:114px;top:47px;margin:0;font-size:30px;line-height:34px;font-weight:400}.hmi h2{font-size:22px;line-height:29px;font-weight:400;margin:0 0 8px}.hmi button{border:0;border-radius:0;background:transparent;padding:0;color:#ecf3f5}.back{position:absolute;left:12px;top:348px;width:76px;height:76px}.hmi svg{width:100%;height:100%;display:block;pointer-events:none}.trace{position:absolute;left:12px;width:76px;height:76px;opacity:.42}.scope{top:470px}.beam{top:578px}.io{position:absolute;top:92px;height:672px;border:1px solid #819eb1;padding:6px}.input{left:114px;width:382px}.output{left:496px;width:382px}.output h2{font-size:20px;max-width:143px}.supply,.overload{position:absolute;top:6px;font-size:12px;line-height:25px;background:transparent;white-space:nowrap}.supply{left:161px;width:107px}.overload{left:270px;width:107px}.supply b,.overload b{display:inline-block;min-width:16px;background:#bdc6ca;color:#304b56;text-align:center}.io-rows{margin-top:6px}.bitrow{display:grid;grid-template-columns:20px 87px 1fr 32px;gap:5px;align-items:center;min-height:29px;font-size:16px}.bit{width:18px;height:19px;border:1px solid #72929e;background:#8299a4}.bit.on{background:#19e72b}.bit.unknown{background:#c7d0d4}.bitvalue{font-size:11px;color:#243e49;text-align:center}.iocode{font-size:13px;letter-spacing:-.2px}.ioname{white-space:nowrap;font-size:15px}.axes{position:absolute;left:878px;top:92px;width:384px;height:242px;border:1px solid #819eb1;padding:6px}.axes h2{margin-bottom:3px}.axis-head,.axis-row{display:grid;grid-template-columns:36px 65px 130px 130px;align-items:center}.axis-head{height:29px;font-size:14px;color:#4d6879;text-align:right}.axis-head span:nth-child(2){text-align:center;font-size:12px}.axis-row{height:28px;font-size:17px;text-align:right}.axis-name{text-align:left}.axis-state{font-size:11px;text-align:center;line-height:21px;white-space:nowrap;border:1px solid #7a929e;margin:0 6px 0 0;font-weight:bold}.axis-state.tol{background:#19e72b;color:#163c22}.axis-state.moving{background:#176fbd;color:white}.axis-state.out{background:#cc3c3b;color:white}.axis-state.unknown{background:#c5d0d6;color:#415b69}.analog{position:absolute;left:878px;width:384px;border:1px solid #819eb1;padding:6px}.ain{top:334px;height:128px}.aout{top:462px;height:173px}.analogrow{display:grid;grid-template-columns:93px 1fr 81px;gap:4px;height:29px;align-items:center;font-size:14px}.analogrow span:last-child{text-align:right}.hmi .stop{position:absolute;left:1128px;top:652px;width:136px;height:110px;background:#ff0800;color:white;border-radius:4px;font-size:27px;font-weight:bold}.clock{position:absolute;left:5px;top:777px;font-size:13px;color:#133c48}.phase{position:absolute;left:110px;top:776px;width:1030px;font-size:14px;color:#123e4b}.footermark{position:absolute;right:8px;top:777px;width:132px;text-align:right;font-size:12px;color:#153d49}.hmi.zones .region{outline:2px solid #d99716;outline-offset:-2px}.hmi.zones .region:hover{background-color:#f9d35e55}.section{margin:0 24px 18px}.lead{background:#fff7dc;border-left:4px solid #b18b24;padding:13px}.detail{display:grid;grid-template-columns:1fr 1fr;gap:14px}.detail article{border:1px solid #d3dfd9;padding:13px}.detail h3{margin:0 0 6px;font-size:16px}.detail p{margin:0}.reference{display:flex;flex-wrap:wrap;gap:12px;margin:12px 0}.tablewrap{overflow:auto}table{width:100%;border-collapse:collapse;font-size:14px}th,td{text-align:left;padding:10px;vertical-align:top;border-bottom:1px solid #d8e2dc}th{background:#edf4ef}.pick{border:1px solid #b5cdc0;background:#eff6f1;color:#305e68;padding:5px 7px}.flow{display:flex;gap:10px;align-items:center;flex-wrap:wrap}.chip{background:#edf5f0;border:1px solid #c8d9cf;padding:7px 11px}.return-demo{padding:14px;border:1px solid #bccfc4;background:#f3f9f4;margin-top:13px}.return-demo pre{white-space:pre-wrap;overflow-wrap:anywhere;font-size:13px}.section li{margin:7px 0}footer{padding:0 24px 24px;font-size:14px}.capture .stage{width:1280px;height:800px}.capture .hmi{transform:none!important}.capture .card{overflow:visible}@media(max-width:1100px){.compare{grid-template-columns:1fr;padding:14px}.section{margin:0 14px 14px}.detail{grid-template-columns:1fr}.toolbar{padding:12px}header{padding:18px}}
'''
# Pin the capture to integer viewport coordinates; fractional document Y otherwise
# gives an 801-pixel raster for an exactly 800 CSS-pixel panel.
css+='\n.capture .hmi{position:fixed;left:0;top:0;z-index:1000;transform:none!important}'
opts=''.join('<option value="'+a['id']+'">'+a['id']+' · '+escape(a['title'])+'</option>' for a in actions)
rows=''.join('<tr><td><button class="pick" data-pick="'+a['id']+'">'+a['id']+'</button></td><td>'+escape(a['title'])+'</td><td>'+escape(a['target_rule'])+'</td><td>'+escape(a['gate'])+'</td></tr>' for a in actions)
html='''<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>PB10 · Status · Đối chiếu manual</title><style>__CSS__</style>
<header><span class="tag">PB10 · BẢN ĐỀ XUẤT · UI/FUNCTION NOT_REVIEWED</span><h1>Trạng thái máy — so sánh UI và tác dụng từng vùng</h1><p>Nguồn bên trái, bản đích 1280 × 800 bên phải. Có thể chọn profile, ngôn ngữ và dữ liệu mẫu để kiểm tra bố cục.</p><p><a href="../../APPROVALS.md">Sổ duyệt</a> · <a href="PB10_REVIEW.md">Hồ sơ PB10</a> · <a href="PB10_DATA_SOURCES.md">Nguồn dữ liệu dự kiến / SMC606</a> · <a href="../../references/manuals/cybtouch-v16.pdf#page=13">Manual PDF13 / in 14/97</a> · <a href="REVIEW-PB09.html">Manual PB09 đã chốt</a></p></header>
<nav class="toolbar"><label>Nguồn <select id="source"><option value="0">Status · PDF13</option><option value="1">Status + nhiều I/O · PDF17</option></select></label><label>Profile <select id="profile"><option value="dual">Y1–Y2</option><option value="single">Y đơn</option></select></label><label>Ngôn ngữ <select id="lang"><option value="vi">Việt</option><option value="en">English</option></select></label><label>Dữ liệu <select id="state"><option value="sample">Ví dụ tĩnh</option><option value="unknown">Chưa có dữ liệu</option><option value="mixed">Chỉ báo khác nhau · mẫu</option></select></label><label>Trang gọi <select id="caller"><option value="PB09">Manual PB09</option><option value="PB01">Mainpage PB01</option></select></label><button id="zones">Hiện vùng đối chiếu</button></nav>
<main class="compare"><section class="card source"><h2 id="source-title">Nguồn R01 · Status PDF13 / in 14/97</h2><a id="source-link" href="../../ui-reference/assets/embedded/R01/xref-00064.png"><img id="source-image" src="../../ui-reference/assets/embedded/R01/xref-00064.png" alt="Status trong manual CybTouch"></a><p class="note">Ảnh nguồn giữ nguyên, đúng tỉ lệ gốc. So từng vùng tương ứng; đích 1280 × 800 có tỉ lệ và dữ liệu khác nguồn.</p><p class="note"><a href="../../ui-reference/assets/pages/R01/pdf-013.png">Mở toàn trang có chú thích PDF13</a> · <a href="../../ui-reference/assets/pages/R01/pdf-017.png">PDF17: Beam trace</a></p></section><section class="card proposal"><h2>Bản đề xuất PB10 · <span id="variant-label"></span></h2><div class="stage">__NATIVE__</div><p class="note">Khung gốc 1280 × 800 · số và tên SIM là fixture, chưa ánh xạ I/O hoặc encoder máy thật. <a id="native-link" href="assets/pb10/dual-sample-vi.png">Mở ảnh native</a></p></section></main>
<section class="section"><h2>Đường vào / quay lại để kiểm tra</h2><div class="flow"><span class="chip" id="caller-chip">PB09 · Manual</span><span>→ vùng Status →</span><span class="chip">PB10 · Trạng thái</span><span>→ mũi tên trái →</span><span class="chip" id="return-chip">PB09 · Manual</span></div><p>Chọn trang gọi ở thanh phía trên rồi bấm mũi tên trong UI để xem đích quay lại và context được giữ. Nút Dừng chỉ minh họa yêu cầu, không tạo xác nhận đã dừng.</p><div class="return-demo" id="return-demo" hidden><strong id="return-title"></strong><pre id="return-context"></pre><a id="return-link" href="REVIEW-PB09.html">Mở hồ sơ trang gọi</a><p>Đây là minh họa luồng tài liệu; không mở editor hoặc khôi phục lệnh chuyển động.</p><button id="return-close" class="pick">Đóng minh họa quay lại</button></div></section>
<section class="section"><h2>Tra ý nghĩa nút, dữ liệu và chỉ báo</h2><label>Mục <select id="action-choose">__OPTS__</select></label><h3 id="action-title"></h3><p class="lead" id="action-gate"></p><div class="reference" id="sources"></div><div class="detail" id="details"></div></section>
<section class="section"><h2>Những điểm cần phân biệt khi duyệt</h2><ul><li>Giữ ba cột và thanh trái theo nguồn; không thêm Menu, shortcut Chương trình hay Thông báo vào native PB10.</li><li>Nguồn ghi Set position; hai cột Đặt/Thực trong bản đích là đề xuất bổ sung, không coi số trong ảnh hãng là actual.</li><li>Tracer và Beam trace là hai nút khác nhau. Bản đầu đề xuất giữ mờ; chưa có recorder hoặc đồ thị đích.</li><li>Legend tĩnh của nguồn chưa phân biệt rõ hai trạng thái đỏ. Tag có chữ và màu lam cho CHẠY là thiết kế đích, không kết luận hành vi màu của hãng.</li><li>ON/OFF khác unknown; màu sáng không tự là tín hiệu an toàn. Nguồn analog/24V/Overload và dung sai vẫn chưa cấu hình.</li><li>Không sao tên pump, van, pressure hoặc địa chỉ X2.x sang SMC606. Các tên SIM chỉ phục vụ kiểm tra bản phác.</li></ul><p><a href="../../ui-reference/assets/embedded/R01/xref-00114.png">Ảnh đồ thị Beam trace nguồn</a> · <a href="assets/all-pages/status.png">Bản PB10 cũ chỉ giữ làm lịch sử</a></p></section>
<section class="section"><h2>18 mục đối chiếu</h2><div class="tablewrap"><table><thead><tr><th>ID</th><th>Vùng / nút</th><th>Đề xuất đích</th><th>Gate</th></tr></thead><tbody>__ROWS__</tbody></table></div></section>
<footer>PB10: UI NOT_REVIEWED / function NOT_REVIEWED. PB09-B03 và các baseline đã chốt giữ nguyên. Đây là bản xem tài liệu, không là sản phẩm hoặc thử nghiệm phần cứng; 60 acceptance sản phẩm vẫn NOT_RUN.</footer>
<script>
const data=__DATA__;
let profile='dual',lang='vi',state='sample',caller='PB09',stopRequested=false,activeAction='SF09';
const contexts={PB09:{page:'PB09',part:'DEMO-3MM',bend:2,selection:{beam:'Y1–Y2',backgauge:'R'},dirty:true},PB01:{page:'PB01',part:'DEMO-3MM',bend:2,selection:{backgauge:'X'},dirty:true}};
const tr=(vi,en)=>lang==='vi'?vi:en;
function fit(){document.getElementById('draft').style.transform='scale('+(document.querySelector('.stage').clientWidth/1280)+')'}
function bits(rows){return rows.filter(r=>!(profile==='single'&&r[0]==='SIM.O02')).map(r=>{const name=profile==='single'?tr(r[1],r[2]).replace('Y1','Y'):tr(r[1],r[2]),v=state==='unknown'?null:r[3];return '<div class="bitrow"><span class="bit '+(v===null?'unknown':v?'on':'off')+'"></span><span class="iocode">'+r[0]+'</span><span class="ioname">'+name+'</span><span class="bitvalue">'+(v===null?'?':v?'ON':'OFF')+'</span></div>'}).join('')}
function render(){
document.getElementById('return-demo').hidden=true;
document.getElementById('native-title').textContent=tr('Trạng thái máy','Machine status');document.getElementById('native-top').textContent=state==='unknown'?tr('MÔ PHỎNG · CHƯA CÓ DỮ LIỆU','SIMULATION · NO DATA'):tr('MÔ PHỎNG · DỮ LIỆU MẪU','SIMULATION · EXAMPLE DATA');
for(const[id,v,e]of [['in-title','Đầu vào số','Digital inputs'],['out-title','Đầu ra số','Digital outputs'],['axes-title','Vị trí trục · mm','Axes position · mm'],['ai-title','Đầu vào analog','Analog inputs'],['ao-title','Đầu ra analog','Analog outputs'],['overload-label','Quá tải','Overload'],['state-label','Trạng thái','State'],['set-label','Đặt','Set'],['actual-label','Thực','Actual']])document.getElementById(id).textContent=tr(v,e);
document.getElementById('in-rows').innerHTML=bits(data.inputs);document.getElementById('out-rows').innerHTML=bits(data.outputs);
const axes=profile==='dual'?['Y1','Y2','X','R','Z1','Z2']:['Y','X','R','Z1','Z2'];
document.getElementById('axis-rows').innerHTML=axes.map((a,i)=>{const s=state==='unknown'?'unknown':state==='mixed'?['tol','moving','out','unknown','tol','tol'][i]:'tol',n=state==='unknown'?'—':data.axis_fixture[a].toFixed(2),value=s==='unknown'?'—':state==='mixed'&&s==='moving'?(data.axis_fixture[a]+.05).toFixed(2):state==='mixed'&&s==='out'?(data.axis_fixture[a]+1).toFixed(2):n,text={tol:tr('ĐẠT','TOL'),moving:tr('CHẠY','MOVE'),out:tr('NGOÀI','OUT'),unknown:'?'}[s];return '<div class="axis-row" data-axis="'+a+'"><span class="axis-name">'+a+'</span><span class="axis-state '+s+' region" data-region="axis-state">'+text+'</span><span class="axis-target">'+n+'</span><span class="axis-actual">'+value+'</span></div>'}).join('');
const av=state==='unknown'?'—':'0.00 V',an=tr('Tín hiệu mẫu','Example signal');document.getElementById('ai-rows').innerHTML='<div class="analogrow"><span>AI.SIM1</span><span>'+an+'</span><span>'+av+'</span></div>';document.getElementById('ao-rows').innerHTML=[1,2,3,4].map(i=>'<div class="analogrow"><span>AO.SIM'+i+'</span><span>'+an+'</span><span>'+av+'</span></div>').join('');
document.getElementById('stop').textContent=tr('DỪNG','STOP');document.getElementById('native-phase').textContent=stopRequested?tr('Yêu cầu dừng · chưa có xác nhận','Stop requested · awaiting feedback'):state==='unknown'?tr('Trạng thái chưa có dữ liệu','Status unavailable'):state==='mixed'?tr('Các trạng thái trục là ví dụ tĩnh','Axis states are static examples'):tr('Đang dừng · trạng thái mẫu','Stopped · example feedback');
document.getElementById('native-footer').textContent=(profile==='dual'?'Y1–Y2 · 6':'Y · 5')+' · SIM';document.getElementById('variant-label').textContent=profile+' / '+state+' / '+lang;
const variant=profile+'-'+state+'-'+lang;document.getElementById('native-link').href='assets/pb10/'+(data.views.some(v=>v.id===variant)?variant:profile+'-sample-'+lang)+'.png';
document.getElementById('caller-chip').textContent=caller;document.getElementById('return-chip').textContent=caller;fit();}
function inspect(id){const a=data.actions.find(x=>x.id===id);if(!a)return;activeAction=id;document.getElementById('action-choose').value=id;document.getElementById('action-title').textContent=id+' · '+a.title;document.getElementById('action-gate').textContent='NOT_REVIEWED · '+a.gate+' · '+a.kind;const refs=document.getElementById('sources');refs.replaceChildren();for(const n of a.source_pages){const link=document.createElement('a');link.href='../../references/manuals/cybtouch-v16.pdf#page='+n;link.textContent='R01 PDF'+n+' / in '+(n+1)+'/97';refs.appendChild(link)}const detail=document.getElementById('details');detail.replaceChildren();for(const[label,key]of [['Nguồn xác nhận','source_confirms'],['Nguồn chưa chứng minh','source_does_not_confirm'],['Đề xuất cho máy đích','target_rule'],['Tác động dữ liệu / luồng','state_and_data_effect']]){const item=document.createElement('article'),h=document.createElement('h3'),p=document.createElement('p');h.textContent=label;p.textContent=a[key];item.append(h,p);detail.appendChild(item)}}
function showVariant(v){profile=v.profile;lang=v.lang;state=v.state;stopRequested=false;for(const id of ['profile','lang','state'])document.getElementById(id).value=({profile,lang,state})[id];render()}
document.getElementById('source').onchange=e=>{const n=Number(e.target.value),s=data.sources[n],name=s.path.split('/').pop();document.getElementById('source-image').src='../../ui-reference/assets/embedded/R01/'+name;document.getElementById('source-link').href=document.getElementById('source-image').src;document.getElementById('source-title').textContent='Nguồn R01 · Status PDF'+s.pdf_page+' / in '+(s.pdf_page+1)+'/97'};
for(const id of ['profile','lang','state'])document.getElementById(id).onchange=()=>showVariant({profile:document.getElementById('profile').value,lang:document.getElementById('lang').value,state:document.getElementById('state').value});
document.getElementById('caller').onchange=e=>{caller=e.target.value;render()};document.getElementById('zones').onclick=()=>document.getElementById('draft').classList.toggle('zones');
document.getElementById('back').onclick=()=>{inspect('SF02');document.getElementById('return-demo').hidden=false;document.getElementById('return-title').textContent='Đích quay lại: '+caller;document.getElementById('return-context').textContent=JSON.stringify(contexts[caller],null,2);document.getElementById('return-link').href=caller==='PB09'?'REVIEW-PB09.html':'REVIEW-MAINPAGE.html'};
document.getElementById('stop').onclick=()=>{stopRequested=true;render();inspect('SF13')};document.getElementById('return-close').onclick=()=>document.getElementById('return-demo').hidden=true;
document.getElementById('action-choose').onchange=e=>inspect(e.target.value);document.querySelectorAll('[data-pick]').forEach(b=>b.onclick=()=>inspect(b.dataset.pick));document.getElementById('draft').addEventListener('click',ev=>{const e=ev.target.closest('[data-region]');if(!e||e.closest('button[disabled]'))return;const a=data.actions.find(a=>a.element===e.dataset.region);if(a)inspect(a.id)});
window.addEventListener('resize',fit);window.showVariant=showVariant;window.inspect=inspect;render();inspect(data.actions.some(a=>a.id===location.hash.slice(1))?location.hash.slice(1):activeAction);
</script></html>'''
html=html.replace('__CSS__',css).replace('__NATIVE__',native).replace('__OPTS__',opts).replace('__ROWS__',rows).replace('__DATA__',json.dumps(data,ensure_ascii=False))
(O/'REVIEW-PB10.html').write_text(html,encoding='utf-8')

md='''# PB10 — Trạng thái máy: bản đối chiếu để duyệt

UI **NOT_REVIEWED**, function map **NOT_REVIEWED**. Người dùng đã đồng ý chuẩn bị PB10 sau khi chốt PB09; chưa phê duyệt bản phác này. [APPROVALS.md](../../APPROVALS.md) là nguồn chọn bản chốt; PB09-B03 và các package khác giữ nguyên.

[Mở bản so sánh có vùng bấm](REVIEW-PB10.html) · [Dữ liệu máy đọc](PB10_REVIEW.json).

## Phạm vi và hướng bố cục

Lượt hiện tại: nghiên cứu nguồn, bản phác có ảnh 1:1 theo vùng, contract sơ bộ và đường vào/quay lại. Chưa triển khai sản phẩm hoặc controller. Dùng 1280 × 800 ngang/chạm, hai profile Y/X/R/Z1/Z2 và Y1/Y2/X/R/Z1/Z2, Việt/Anh như đầu vào đã chốt.

Đã đối chiếu ba hướng: dashboard dạng card của draft cũ (khác source nhiều), giữ nguyên ảnh hãng làm UI (không thích ứng dữ liệu/khung và không thành đặc tả đích), dựng lại ba cột theo source (chọn). Giữ thanh trái có Back/Tracer/Beam trace, ba cột DI/DO/Axis+Analog, Stop dưới phải; không thêm Menu/shortcut mới. Khung nguồn 952 × 535 và đích 1280 × 800 khác tỉ lệ; đây là đối chiếu vùng tương ứng, không phải xác nhận pixel-identical.

## Nguồn đã mở thực tế

R01 CybTouch/VisiTouch V1.6 January 2024: đọc text PDF12/13/17, mở toàn trang PNG PDF13/17 và native X00064, X00114. X00113 được kiểm tra trong toàn trang PDF17. PDF61 hỗ trợ nhận diện pump đã có ở PB01/PB09. PDF13 in 14/97; PDF17 in 18/97. Ảnh nguồn và PDF không sửa, hash pin trong JSON.

- PDF13: Status xem I/O và vị trí trục, vào từ Status zone, mũi tên trái thoát, có Tracer và Beam trace riêng; Stop chỉ có trong ảnh, chưa có stop contract đầy đủ.
- Cột số nguồn có nhãn **Set position**, không tự gọi đó là encoder actual. Hai cột Đặt/Thực trong bản đích là bổ sung cần duyệt.
- Legend nguồn: xanh active/in-tolerance; cả moving và inactive/outside cùng có ảnh đỏ. Chưa suy nhấp nháy hoặc tự gọi xám là moving. Đích đề xuất tag có chữ và palette riêng.
- Scope tracer ghi machine states/I/O cho chẩn đoán chu kỳ; export Scope traces qua Transfer có level 3 ở hệ nguồn. Không nhập password/role đó sang máy đích.
- PDF17: Beam trace preference cho hiện nút; kích hoạt/hủy để start/stop recording; Auto open chỉ có khi bật tùy chọn. Sampling, buffer, format và mapping recorder chưa có.

## Nguồn dữ liệu cho Codex

Đọc [PB10_DATA_SOURCES.md](PB10_DATA_SOURCES.md) để phân biệt nguồn controller/feedback/application/context và trạng thái mapping chưa xác minh. Không tự coi mọi ô đều lấy từ SMC606.

## Dữ liệu mẫu và semantics

DI/DO chỉ đọc; nhãn SIM/AI.SIM/AO.SIM là ứng dụng fixture, không là channel SMC606. Không sao X2.x, pump, van hoặc pressure của nguồn. Không force output và không suy capability analog từ ảnh hãng. 24V/Overload giữ — vì chưa xác minh; overload I/O không đồng nhất lực/torque servo.

Đặt và Thực là hai trường độc lập, không sao lẫn nhau. Profile đơn không có Y2. Unknown dùng null/— hoặc ?, không giả 0/OFF. Mixed chỉ là fixture trạng thái độc lập, không có thuật toán dung sai hoặc chuyển động. Các số không phải datum/limit/tolerance của máy.

Native Back minh họa đích PB09/PB01 theo caller và giữ context part/bend/selection/dirty. Không bật lại request cũ khi quay lại. Stop chỉ đổi stopRequested; không đổi vị trí/phản hồi, không báo Stopped từ thao tác này. Luồng caller dùng chính sách đã chốt NAV-MENU-B01; layout/hành vi cụ thể PB10 vẫn chờ duyệt.

Trace/Beam trace giữ slot mờ và đề xuất để sau; chưa recorder hoặc đồ thị đích. Nhãn Archive alarms và icon khóa/thanh màu nguồn thiếu mapping giữ rõ; không gán quyền motion/clear fault. Không có nút Menu ở source Status X00064, nên không chèn menu của mainpage vào native.

## Các biến thể để kiểm tra

12 ảnh native: hai profile × Việt/Anh × ba state sample/unknown/mixed. Trên bản xem có thể đổi state/caller ngoài khung HMI và bấm Back/Stop để xem lời giải thích. Các control duyệt tài liệu không là chức năng thêm vào sản phẩm.

## 18 mục cần rà

| ID | Vùng / nút | Loại | Gate |
| --- | --- | --- | --- |
'''
for a in actions:md+='| '+a['id']+' | '+a['title']+' | '+a['kind']+' | '+a['gate']+' |\n'
for a in actions:
    md+='\n### '+a['id']+' — '+a['title']+'\n\n'
    for lab,key in [('Nguồn xác nhận','source_confirms'),('Nguồn chưa chứng minh','source_does_not_confirm'),('Đề xuất đích','target_rule'),('Tác động','state_and_data_effect')]:md+='**'+lab+':** '+a[key]+'\n\n'
    md+='Nguồn: '+', '.join('[R01 PDF'+str(n)+'](../../references/manuals/cybtouch-v16.pdf#page='+str(n)+')' for n in a['source_pages'])+'.\n'
md+='''
## Checklist lượt chuẩn bị

- [x] Đọc registry và các baseline phụ thuộc; xác minh package đã chốt.
- [x] Đọc nguồn và mở ảnh thật, phân biệt source/đích/thiếu bằng chứng.
- [x] Dựng draft theo source; không sửa UI approved.
- [ ] Kiểm tra bản xem, native và đường quay lại; báo cáo assets/pb10/VALIDATION.json.
- [ ] Người dùng kiểm tra và duyệt UI trước, sau đó xác nhận function map trong phạm vi rõ.

60 acceptance sản phẩm vẫn NOT_RUN. Kiểm tra tài liệu không thay nghiệm thu motion, safety hoặc lựa chọn HMI.
'''
(O/'PB10_REVIEW.md').write_text(md,encoding='utf-8')
for p,h in frozen.items():assert sha(p)==h,p
print(json.dumps(dict(screen='PB10',status='DRAFT',actions=len(actions),native_variants=len(variants),approved_files_unchanged=len(frozen)),ensure_ascii=False))
