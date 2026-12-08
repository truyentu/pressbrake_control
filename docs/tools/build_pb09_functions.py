from pathlib import Path
from html import escape
import argparse,hashlib,json,re,runpy
parser=argparse.ArgumentParser();parser.add_argument('--docs',type=Path,default=Path(__file__).resolve().parents[1]);D=parser.parse_args().docs.resolve();O=D/'drafts/v0.1'
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest().upper()
r=(D/'APPROVALS.md').read_text(encoding='utf-8');reg=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',r,re.S).group(1));entry=next(e for e in reg['screens'] if e['id']=='PB09')
assert entry['layout']=='APPROVED' and entry['functions']=='NOT_REVIEWED','Respect the active UI/function approval boundary.'
assert runpy.run_path(str(D/'tools/verify_approvals.py'))['verify'](D)['status']=='PASS'
protected={p:sha(p) for p in (D/'approved').rglob('*') if p.is_file()}
cases=[]
def add(element,title,kind,bbox,pages,evidence,known,not_proven,trigger,allow,change,end,proposal,open_questions,example):
    cases.append(dict(id=f'MF{len(cases)+1:02}',element=element,title=title,kind=kind,bbox=bbox,source_pages=pages,source_evidence=evidence,source_confirms=known,source_does_not_confirm=not_proven,trigger=trigger,preconditions=allow,state_and_data_changes=change,end_or_cancel=end,target_proposal=proposal,open_questions=open_questions,walkthrough=example,function_status='NOT_REVIEWED'))
add('brand','Dấu PB / icon góc trên trái','Hiển thị / loại chức năng nguồn',[14,22,72,72],[22,61],'PDF61 xác định icon pump; PDF22 cho thấy cùng vị trí trong Manual.',
'Máy nguồn có thể dùng icon motor bơm. Điều này không tạo chức năng pump cho máy servo điện.',
'Không có cơ sở đổi nó thành Servo Enable, Power On hoặc nút reset khi chuyển sang máy đích.',
'Đề xuất tại PB09: không có lệnh khi chạm dấu PB.','Không có precondition motion vì không tạo yêu cầu.','Không đổi enable, mode, request hoặc part.','Không có yêu cầu cần kết thúc.',
'Giữ dấu PB theo loại trừ hydraulics đã ghi ở PB01-B01; không gán một chức năng mới chỉ vì có icon.',[],
'Chạm dấu PB → không phát lệnh bơm/servo; bản atlas chỉ chọn mục giải thích.')
add('beam-actual','Số vị trí Y / Y1 / Y2','Dữ liệu hiển thị',[410,65,440,55],[22],'Ảnh cho thấy hai giá trị Y1/Y2; cách diễn giải readback là thiết kế đích, không có mô tả register trong đoạn nguồn.',
'Có hai vị trí hiển thị trong cấu hình dầm đôi. Số 345.07 chỉ là ví dụ trên ảnh.',
'Không có xác nhận nguồn tín hiệu, datum, dấu, độ phân giải hoặc việc chạm số có mở một ô nhập hay không.',
'Đề xuất: nhận bản cập nhật vị trí; chạm số không mở keypad.','Có vị trí kèm nguồn, đơn vị và tính hợp lệ; khi thiếu dùng —, không dùng 0 để che dữ liệu mất.',
'Chỉ cập nhật các số đang hiển thị. Không đổi target, offset hoặc correction của chương trình. Không chép giá trị Y1 sang Y2 khi chọn Linked.',
'Mất dữ liệu → đánh dấu unknown/stale theo chính sách còn cần chốt; không giữ số cũ như thể còn hợp lệ.',
'Dùng actual/readback ở hai ô riêng, profile Y chỉ một ô. Nguồn lấy từ encoder/drive/controller và trạng thái stale phải nghiên cứu riêng.',
['Chốt nguồn vị trí, datum/dấu và điều kiện stale.','Có cần hiển thị thêm target không? Đề xuất giữ ô hiện tại chỉ đọc, chưa thêm chức năng Go-to.'],
'Y1=345.07, Y2=345.20 → hiển thị hai giá trị khác nhau; đổi nhóm không làm chúng tự bằng nhau.')
add('beam-group','Hàng Y1–khóa đóng–Y2 / Y đơn','Chọn phạm vi điều khiển dầm',[496,126,230,55],[22],'PDF22: linked axis và chọn dòng khóa mở; ảnh có hàng khóa đóng.',
'Các trục được liên kết có chuyển động interlocked trong hệ nguồn. Hàng khóa đóng là chế độ/nhóm, không phải nút chạy.',
'Không mô tả thuật toán đồng bộ, tự cân bằng, cách xóa độ lệch hoặc tốc độ của hai phía.',
'Chạm hàng nhóm để chọn phạm vi dầm; profile đơn dùng Y.','Không chuyển scope khi còn yêu cầu chuyển động chưa được kết thúc; capability nhóm phải được cấu hình.',
'Đổi beam scope. Không phát jog, không đặt lại tọa độ hoặc cưỡng ép hai feedback bằng nhau.','Đổi scope kết thúc yêu cầu cũ; cần thao tác mới để yêu cầu tiếp.',
'P13 đề xuất bản đầu dùng nhóm Y1–Y2. Đây vẫn là quyết định chức năng đang chờ duyệt, dù hình thức hàng nhóm đã được duyệt UI.',
['Chốt P13 group-only cho vận hành thường.','Motion layer phải định nghĩa ý nghĩa nhóm và điều kiện lệch cho máy vít me.'],
'Chọn hàng Linked → các lệnh dầm sau đó mang scope Y1–Y2; máy không tự di chuyển chỉ vì chọn hàng.')
for element,side,y in [('beam-y1','Y1',199),('beam-y2','Y2',266)]:
    add(element,'Hàng khóa mở — chỉ '+side,'Chọn riêng một phía dầm',[510,y,224,59],[22],'PDF22 Desynchronized Beam: chọn một dòng khóa mở để chỉ move Y1 hoặc Y2.',
    'Dòng tương ứng cho phép chọn riêng '+side+' trong hệ nguồn. Đây là một lựa chọn điều khiển, không phải tháo khóa cơ khí.',
    'Không mô tả quyền, giới hạn lệch, recovery, công thức song song hoặc quan hệ với phanh/STO của máy đích.',
    'Nếu chức năng được đưa vào scope: chọn dòng '+side+', rồi dùng cơ chế điều khiển dầm đã được chốt.',
    'Cần capability, mode/quyền commissioning và điều kiện motion riêng đã xác minh. Hiện chưa đủ để bật.',
    'Chọn scope '+side+'Only; không tự chạy, không nhả phanh hoặc enable một drive vì icon khóa mở.',
    'Thoát mode/đổi dòng/Stop/mất điều kiện phải kết thúc request; không tự quay sang phía kia khi vẫn giữ lệnh.',
    'UI đã duyệt hiển thị dòng mờ. Đề xuất P13 chưa bật thao tác riêng trong bản đầu; phần chức năng vẫn cần duyệt riêng.',
    ['Giữ để giai đoạn commissioning hay cần ở bản đầu?','Nếu bật: quy trình, quyền, giới hạn lệch và cách khôi phục phải được đặc tả.'],
    'Chọn '+side+'Only → mới đổi phạm vi; không được hiểu là lệnh cân dầm tự động.')
add('force','Trường lực manual','Đầu vào công nghệ của nguồn',[526,346,180,42],[22],'Chú thích PDF22 nói đặt bending force áp dụng cho manual movement.',
'Đây là giá trị lực manual được đặt; không phải giá trị tốc độ hoặc vị trí.',
'Không xác nhận đó là force limit hay vòng force regulation; không có công thức servo-force, phản hồi lực hoặc khoảng nhập cho máy này.',
'Nguồn: đặt giá trị lực. Đích: chỉ mở nhập nếu có capability lực đã xác minh.','Cần đơn vị được chốt, model/measurement và giới hạn được cấu hình. Hiện chưa có nên ô hiển thị —.',
'Nếu hỗ trợ, giá trị nhập là yêu cầu/cấu hình lực manual, tách khỏi lực đo thực và target vị trí. Không chép ton 10 làm mặc định.',
'Xác nhận/hủy input là luồng riêng cần thiết kế; giá trị không hợp lệ không được áp vào yêu cầu mới.',
'Tạm giữ Force —. Khi nghiên cứu motion làm rõ máy hỗ trợ giới hạn hay điều khiển lực rồi mới thiết kế keypad/validation.',
['Chọn đơn vị và loại capability lực.','Xác minh nguồn đo/ước lượng và miền áp dụng; chưa chọn bất kỳ giá trị lực mặc định nào.'],
'Ô nguồn ton 10 không có nghĩa máy 6 tấn được phép nhập 10; bản đích không lấy số ảnh làm cấu hình.')
add('beam-up','Nút mũi tên nâng dầm','Yêu cầu chuyển động dầm',[114,65,132,114],[22,18],'PDF22 nói High Speed Up và ẩn khi không được phép. PDF18 liệt kê ba Up variants trong Preferences, ngữ cảnh khác.',
'Manual có chức năng nâng dầm; nút có thể không hiện khi chuyển động không được phép.',
'Không đủ để chọn giữ/liên tục, đến TDC max hay next TDC cho Manual. Ba mode Preferences không tự chứng minh mode của nút Manual.',
'Đề xuất giữ để yêu cầu nâng scope dầm đang chọn; nhả kết thúc yêu cầu.',
'Cần permit của manual mode và scope hợp lệ, điều kiện chiều nâng và dữ liệu cần thiết theo motion mode. Homing/reference chưa có không tự suy cấm mọi jog; có thể cần một mode riêng để lấy chuẩn.',
'Tạo yêu cầu nâng dầm, không sửa setpoint của part. UI chỉ báo requested; moving/stopped cần trạng thái từ phần xử lý chuyển động.',
'Nhả/Stop/mất permit/mất liên lạc/rời context kết thúc request; phản ứng thật và thời gian dừng chưa chốt.',
'Giữ Up là đề xuất UX. Tốc độ, đích, xử lý phanh/giữ tải và mode trước/sau reference thuộc khảo sát motion riêng, không gán từ chữ High Speed.',
['Chốt giữ để nâng hay một biến thể tới đích.','Chốt quy tắc hiển thị/cho phép và mode chưa reference.'],
'Nhấn giữ Up → yêu cầu nâng; nhả → yêu cầu kết thúc. Không tự hiện Stopped trước khi có xác nhận trạng thái cần thiết.')
add('axis-selector','Dropdown trục cữ X/R/Z1/Z2','Chọn đối tượng thao tác',[560,452,172,52],[22],'Nguồn hướng dẫn chọn axis từ dropdown; không chụp trạng thái danh sách đang mở.',
'Dropdown chọn trục sẵn có để thao tác. Chọn trục tự nó không phải lệnh chạy.',
'Không xác nhận toàn bộ danh sách, thứ tự, popup layout hoặc Y có nằm trong dropdown nguồn hay không.',
'Chạm selector → chọn trục. Đích đề xuất X, R, Z1, Z2 theo cấu hình đã chốt.',
'Trục thuộc capability của profile; nếu đang có request cũ cần kết thúc trước khi gán request mới sang trục khác.',
'Đổi trục được chọn và số vị trí theo trục. Không ghi target/offset. Không đổi beam scope ở vùng trên.',
'Hủy/đóng popup giữ selection. Đổi selection không được tự tiếp tục lệnh đang giữ sang trục mới.',
'Popup và danh sách đã được duyệt hình thức; semantics chọn, hủy và ngắt request vẫn chờ duyệt function.',
['Chốt thao tác đổi chọn trong lúc đang giữ.','Khi capability thay đổi, cần quyết định trục mặc định/selection không còn hợp lệ.'],
'Đang yêu cầu X+ mà đổi sang R → kết thúc yêu cầu X; R không tự chạy nếu chưa có lần nhấn mới.')
add('axis-actual','Số vị trí dưới selector','Dữ liệu trục đang chọn',[538,563,180,59],[22],'Ảnh có giá trị 198.62 dưới X; đoạn manual không nói chạm số để nhập một vị trí đích.',
'Có một giá trị vị trí ứng với trục được chọn.',
'Không có bằng chứng đây là ô nhập lệnh Go-to hoặc Teach; nguồn feedback và datum cũng chưa đủ.',
'Đích đề xuất chỉ cập nhật từ dữ liệu vị trí; chạm không mở keypad.',
'Giá trị kèm axis ID, đơn vị và valid/stale. Chỉ hiển thị nếu khớp trục đang chọn.',
'Cập nhật actual của trục; không sửa nominal X/R/Z hoặc correction trong chương trình.','Unknown/stale hiện — hoặc trạng thái được chốt, không giả 0.',
'Giữ read-only; nếu cần Go-to/Teach về sau phải có yêu cầu và UI riêng, không gán lén cho số này.',
['Chốt readback và quy tắc stale; Go-to/Teach chưa thuộc function draft này.'],
'Đổi X→Z1 chỉ đổi nhãn và số actual đang xem; target X của bend vẫn giữ nguyên.')
for element,direction,x in [('minus','âm',450),('plus','dương',619)]:
    add(element,'Nút '+('−' if element=='minus' else '+'),'Yêu cầu jog trục được chọn',[x,640,169,104],[22],
    'PDF22 nói chạm −/+ để move trục được chọn; chưa mô tả đủ dạng giữ, latch hoặc từng bước.',
    'Cụm nút dùng cho đối tượng vừa chọn trong vùng dưới. Dấu '+('−' if element=='minus' else '+')+' không tự mô tả hướng cơ khí.',
    'Không có tốc độ, gia tốc, khoảng step, phản ứng khi giữ hai nút hoặc timeout liên lạc.',
    'Đề xuất giữ để yêu cầu jog theo chiều '+direction+'; không chạy chỉ vì đổi selection.',
    'Manual mode được cho phép; đối tượng/capability đúng; điều kiện hướng/giới hạn theo motion contract. Thiếu reference không được biến thành một quy tắc khóa chung chưa thiết kế. Không cho hai yêu cầu đối nghịch cùng tồn tại.',
    'Tạo request theo đúng axis và chiều; không sửa part target/correction hoặc tự lưu Teach. Các vị trí hiển thị vẫn lấy từ nguồn trạng thái độc lập.',
    'Nhả, mất chạm/capture/focus, đổi trục/mode/trang, Stop hoặc mất permit/liên lạc phải kết thúc request. Có hai yêu cầu đối nghịch thì hủy/reject theo policy cần chốt, không tự lật chiều.',
    'Ưu tiên UX giữ/nhả cho bản mô phỏng. Nếu muốn nhích từng bước cần một mode có step size riêng; không suy từ manual này. Dấu âm/dương chờ mapping máy.',
    ['Duyệt giữ/nhả hay cần thêm step mode.','Chốt điều kiện cho phép theo mode và xử lý hai nút cùng lúc.','Thời gian/độ dừng thật và cách truyền intent thuộc motion research, chưa có số.'],
    'Chọn R, giữ '+('−' if element=='minus' else '+')+' → yêu cầu R '+direction+'; nhả kết thúc. Không gán dấu đó thành lên/xuống khi chưa có mapping.')
add('stop','STOP / DỪNG','Kết thúc yêu cầu manual',[1138,644,138,114],[22],'Nút STOP đỏ hiện trong ảnh; PDF22 không đặc tả phạm vi, stop class hoặc completion feedback.',
'Có một nút STOP rõ ràng ở Manual.',
'Không có cơ sở suy dừng tức thời, disable drive, nhả phanh hoặc reset mọi lỗi từ màu đỏ của nút.',
'Đề xuất chạm Stop kết thúc tất cả yêu cầu manual đang hoạt động trong session.','Luôn có thể yêu cầu kết thúc; đừng bắt người dùng có dữ liệu vị trí hợp lệ mới nhận thao tác Stop.',
'Đánh dấu yêu cầu kết thúc và hủy intent đang giữ. Giữ part/selection; không tự xóa fault, reference hoặc đổi thành Ready.',
'Chỉ công bố trạng thái đã dừng theo feedback/contract được xác minh. Thả Stop không tự khởi động lại một yêu cầu cũ.',
'Tách StopRequested khỏi Stopped. Cơ chế dừng thật/giữ tải chưa được chốt. Nút này không thay E-stop phần cứng.',
['Phạm vi Stop cho các thiết bị phụ khi có capability.','Chốt completion feedback và trạng thái cần thao tác mới sau Stop.'],
'Đang giữ X+ → Stop → request X bị kết thúc; đóng thông báo hoặc thả tay không làm X+ tự chạy lại.')
for element,label,y in [('clamp-punch','Kẹp dao trên',432),('clamp-die','Kẹp cối dưới',544)]:
    add(element,label,'Chọn thiết bị phụ theo capability',[261,y,55,70],[22],'Nguồn đặt các icon kẹp trong phần chọn đối tượng nếu thiết bị có sẵn.',
    'Có lối chọn thiết bị kẹp khi cấu hình máy hỗ trợ.',
    'Chưa đủ để suy chạm icon là kẹp ngay, + là đóng, − là mở hoặc state I/O/polarity tương ứng.',
    'Nếu capability có: chọn thiết bị; thao tác tiếp theo phải theo function map thiết bị được xác minh.',
    'Xác nhận cơ cấu, I/O, feedback và điều kiện vận hành. Không suy có/không chỉ từ máy servo điện.',
    'Có thể đổi selected device; không tự phát output lúc chạm icon khi chưa có mapping.',
    'Release/Stop/đổi context xử lý theo semantics thiết bị; không giả kẹp nhả là cùng cơ chế jog trục.',
    'Hiện giữ slot mờ. Chỉ bật sau khi có capability và workflow kẹp/mở/xác nhận riêng.',
    ['Máy có cơ cấu kẹp điều khiển được không?','Cần dữ liệu thao tác/feedback từ nhà chế tạo; chưa chọn trạng thái output.'],
    'Chạm icon kẹp không được mặc định đảo một output; trước hết phải biết thao tác tiếp theo là chọn hay điều khiển trực tiếp.')
add('crowning','Crowning cơ khí','Chọn cơ cấu bù võng',[994,448,82,55],[22],'PDF22 chỉ rõ icon chọn crowning axis, chỉ mechanical crowning.',
'Icon là lối chọn cơ cấu/trục crowning cơ khí trong hệ nguồn.',
'Không có công thức tính bù võng tự động, calibration hoặc mapping vị trí/lực của cơ cấu máy đích.',
'Nếu hỗ trợ: chọn cơ cấu rồi thao tác theo motion/capability đã chốt.','Có cơ cấu thật và mapping cùng giới hạn/feedback được xác minh.',
'Đổi đối tượng manual; không tự tính lại part hoặc áp một giá trị bù võng.','Kết thúc yêu cầu theo loại cơ cấu và context; chưa có mapping thật.',
'Giữ mờ cho tới khi capability được chốt; không loại hay thêm chỉ từ số trục controller.',
['Có crowning cơ khí không, điều khiển bằng trục hay cơ cấu khác?','Chốt đơn vị/vị trí/giới hạn trước khi bật.'],
'Chọn icon crowning không đồng nghĩa tự sửa góc chấn của chương trình.')
add('menu','Nút Menu dưới trái','Điều hướng ngữ cảnh',[12,673,75,82],[12,22],'PDF12 nói menu đổi theo context; PDF22 chỉ cho icon, không có ảnh menu đang mở tại Manual.',
'Nút mở lựa chọn trang theo ngữ cảnh. Policy về caller đã được chốt ở NAV-MENU-B01.',
'Chưa có danh sách chính xác của menu khi ở Manual. Không chứng minh nó là nút Back trực tiếp.',
'Chạm Menu để mở context navigator của Manual khi danh sách được đặc tả.',
'Đề xuất kết thúc intent giữ trước khi chuyển context; không nhầm việc mở popup với xác nhận trục đã dừng thật.',
'Mở menu; chọn trang thì đổi page theo navigation context và giữ part/bend. Không thay dữ liệu công nghệ.',
'Hủy menu giữ trang Manual. Nếu rời trang, intent cũ không được tồn tại ẩn phía sau.',
'Chưa tự thêm Numerical/…/Quit vào popup mới bằng suy đoán. Tách đường về caller đã duyệt với danh sách menu còn OPEN.',
['Cần ảnh/nguồn menu Manual hoặc duyệt một danh sách đích do ta thiết kế.'],
'Chạm Menu mở lựa chọn trang; chỉ khi chọn một đích mới rời Manual, không mặc định bấm một lần là về mainpage.')
add('right-tab','Tab xám bên phải','Chức năng OEM chưa xác định',[1250,516,30,84],[22,32],'PDF32 mô tả User button tab cấu hình bởi nhà chế tạo. Vị trí/hình tab Manual tương tự, nhưng PDF22 không chú thích riêng.',
'Nguồn có tab xám; có khái niệm tab chức năng OEM ở ngữ cảnh khác.',
'Chưa xác nhận tab này đúng là tab OEM trên Manual, hoặc bên trong gồm những lệnh gì. Customization đó không có trên CybTouch theo nguồn.',
'Chưa gán thao tác đích.','Cần xác định đúng tab và function map/capability máy.',
'Không đổi state hoặc phát lệnh theo phỏng đoán.','Không có request đích đang được định nghĩa.',
'Giữ mờ; chỉ thu hẹp giả thuyết từ vị trí/nguồn, chưa đánh dấu đã xác minh.',
['Xác minh tab Manual cụ thể và các chức năng bên trong nếu cần sử dụng.'],
'Không tự đổi tab này thành quick access chỉ vì nó nằm ở cạnh phải.')
add('pedal','Pedal dầm xuống — ngoài màn hình','Đầu vào vật lý của nguồn',None,[22,35,61],'PDF22: foot switch cho beam down ở press speed. PDF35/61 là ngữ cảnh chu kỳ khác, không tự áp sang Manual.',
'Nguồn dùng foot switch để yêu cầu dầm xuống ở manual press speed.',
'Chưa có sơ đồ chân/polarity, số cấp pedal, nhấn/nhả/dừng, chuyển trạng thái lỗi hoặc tốc độ định lượng. Logic nhả pedal ở chu kỳ tự động không tự thành logic Manual.',
'Khi được thiết kế: nhận ý định pedal từ đường input đã xác minh; không giả click − của cữ là pedal.',
'Scope dầm đã chọn và permit Manual; yêu cầu Up/Down không đồng thời; điều kiện công nghệ/máy còn phải chốt.',
'Tạo yêu cầu xuống dầm riêng; không đổi selection cữ và không tạo một chu kỳ Auto chỉ vì đang ở Manual.',
'Nhả/Stop/mất permit xử lý theo contract được thiết kế; phản ứng thật chưa có nguồn đầy đủ.',
'Không thêm nút Down mới vào UI đã duyệt. Xác định riêng intent pedal, mode và người xử lý; bản xem tài liệu không nhận pedal.',
['Chốt đặc tính pedal và hành vi nhấn/nhả trong Manual.','Chốt phối hợp Up/Down, reference và completion feedback.'],
'Chọn X rồi nhấn pedal ở hệ nguồn vẫn liên quan dầm theo cơ chế Manual; không phải một lệnh X−.')
add('manual-mark','Bàn tay / vùng Status trên thanh trái','Biểu tượng trang và vùng điều hướng',[14,316,72,133],[12,13,22],'PDF22 thấy bàn tay. PDF12–13 nói Status Pages Zone có thể truy cập từ mọi trang; việc gán đúng hit region tại Manual là đối chiếu vị trí.',
'Bàn tay biểu thị Manual; nguồn có vùng Status dùng chung ở thanh trái.',
'Không nên khẳng định toàn bộ vùng này chỉ hiển thị. Chưa có chú thích Manual riêng chỉ đúng hitbox; hold bán tự động có mâu thuẫn >2 s / >1 s ở nguồn.',
'Đề xuất tap vùng Status mở PB10 và quay lại Manual theo caller; gesture hold chưa bật.',
'Cần xác minh vùng hit; trước chuyển trang chấm dứt request giữ. Không đổi Auto/Semi từ một tap xem trạng thái.',
'Mở diagnostics read-only, giữ part/bend và selection context; không làm homing hoặc reset lỗi.',
'Back từ Status trở về Manual theo policy C14; không tự khôi phục request chuyển động đã kết thúc.',
'Điểm bổ sung sau rà sâu: icon trang và hit region chung có thể cùng một vùng. Giữ kết luận location inference, không coi đoạn mô tả cũ “chỉ hiển thị” là function đã duyệt.',
['Chốt hit region và tap → Status; xác minh/cắt bỏ hold đổi mode trong Manual.'],
'Tap xem I/O rồi Back → lại Manual; không tiếp tục yêu cầu X+ cũ nếu trước đó đã ngừng để chuyển trang.')
add('status','Dòng trạng thái dưới','Thông tin vận hành',[190,768,900,28],[13,22],'Ảnh Manual có thông báo; PDF13 mô tả cycle/status messages ở chẩn đoán.',
'Có thông báo trạng thái của hệ nguồn; ví dụ Beam in TDCMax không phải datum mặc định.',
'Không có bằng chứng dòng này là nút reset, xác nhận lỗi hoặc một lệnh dừng.',
'Đề xuất cập nhật từ request + trạng thái thực + lý do chặn có nguồn, không từ màu nút.','Tách thông tin request của UI khỏi moving/stopped/fault của chuyển động; unknown vẫn là unknown.',
'Chỉ đổi thông tin hiển thị; không đổi machine state vì thay chuỗi thông báo.','Chạm/đóng thông báo không tự clear điều kiện đang chặn.',
'Không báo đã dừng chỉ vì người dùng vừa nhả nút/nhấn Stop. Mẫu preview hiện tại chỉ mô tả ý định, chưa kiểm chứng runtime thật.',
['Chốt bộ trạng thái/nguồn và cách hiển thị request, moving, stopping, blocked, stale.'],
'StopRequested và Stopped là hai ý nghĩa; giữ phân biệt khi thiết kế mô phỏng/phần mềm sau này.')

mapping={c['element']:c for c in cases}
mapping['force']['source_pages']=[22,35]
mapping['force']['source_does_not_confirm']+=' PDF35 nói tính lực trong Bending Attributes; không tự chứng minh trường lực Manual luôn tự tính theo part đang mở.'
mapping['manual-mark']['source_pages']=[12,13,22,32]
common=[
 'C15 duyệt UI-only. Toàn bộ contract chức năng trong tập này vẫn NOT_REVIEWED; không tự xác nhận P13 hoặc policy của viewer.',
 'Chọn đối tượng, yêu cầu chuyển động và trạng thái chuyển động là ba phần khác nhau. Chọn trục/nhóm không tự chạy; nhả yêu cầu chưa chứng minh cơ cấu đã dừng.',
 'Reference/homing chưa có không tự suy khóa mọi jog: mode lấy chuẩn/commissioning phải có quy tắc riêng. Chưa chốt điều kiện cho phép thật từ một state mẫu.',
 'Mỗi yêu cầu có phạm vi rõ. Đổi trục, scope, trang hoặc mode phải giải quyết yêu cầu cũ; không chuyển một lệnh đang giữ sang đối tượng mới.',
 'Cách phát intent, nơi chạy motion, phản hồi dừng, xử lý mất liên lạc và timing chưa được chọn. Không ánh xạ SDK SMC606 hoặc thử hardware trong tập hồ sơ này.',
 'Không nhập lực, tốc độ, min/max, độ lệch Y1–Y2, debounce hoặc timeout bằng số giả định. Các con số ảnh chỉ phục vụ đối chiếu UI.'
]
data=dict(screen='PB09',ui_baseline='PB09-B01',ui_status='APPROVED',function_status='NOT_REVIEWED',revision='PB09-FUNCTION-DRAFT-1',cases=cases,common_rules=common,source_review_pages=[12,13,18,22,32,35,60,61],review_order=['axis-selector','axis-actual','minus','plus','stop','beam-group','beam-y1','beam-y2','beam-up','pedal','force','clamp-punch','clamp-die','crowning','menu','manual-mark','right-tab','beam-actual','status','brand'],source_manual='../../references/manuals/cybtouch-v16.pdf',documentation_only=True,implementation_or_hardware_verified=False)
(O/'PB09_FUNCTIONS.json').write_text(json.dumps(data,ensure_ascii=False,indent=2),encoding='utf-8')
md='''# PB09 — đào sâu từng chức năng Manual

UI đã duyệt theo C15 / [PB09-B01](../../approved/PB09/B01/SPEC.md). **Function map vẫn NOT_REVIEWED**. Tài liệu này là bản làm việc để duyệt chức năng, không sửa UI đã chốt. [APPROVALS.md](../../APPROVALS.md) là nguồn kiểm soát phê duyệt.

[Mở atlas có vùng bấm trên UI đã duyệt](REVIEW-PB09-FUNCTIONS.html). [Dữ liệu máy đọc](PB09_FUNCTIONS.json). 20 mục gồm button, selector, field, icon/vùng dùng chung và pedal ngoài màn hình; không phải 20 button hoạt động.

## Các phân biệt quyết định thiết kế

'''+''.join('- '+s+'\n' for s in common)+'''
## Phát hiện sau rà sâu

- Khóa mở là chọn riêng một phía/nhóm, không đồng nghĩa lệnh nhả khóa cơ khí/phanh/STO và không phải auto-level.
- PDF18 có ba Up variants; PDF22 nói Manual High Speed Up. Không lấy semantics một context áp vào context khác.
- Kẹp/crowning được nguồn trình bày như chọn thiết bị; chạm icon không tự chứng minh một output phải đảo trạng thái.
- Bàn tay có ý nghĩa chỉ trang, nhưng vùng thanh trái còn phải đối chiếu Status Pages Zone dùng chung (PDF12–13). Phần “chỉ hiển thị” trong audit cũ chưa được duyệt chức năng; tap → PB10 là đề xuất có đánh dấu suy luận vị trí.
- Tab phải có thể liên quan User button tab OEM (PDF32), chưa xác nhận riêng trên Manual. Không tự biến thành quick access.

## Bảng tra 20 mục

| ID | Vùng / nút | Loại | Nguồn PDF |
| --- | --- | --- | --- |
'''
for c in cases:md+='| '+c['id']+' | '+c['title']+' | '+c['kind']+' | '+','.join(map(str,c['source_pages']))+' |\n'
for c in cases:
    md+='\n## '+c['id']+' — '+c['title']+'\n\n'
    for label,key in [('Bằng chứng','source_evidence'),('Nguồn xác nhận','source_confirms'),('Nguồn chưa đủ','source_does_not_confirm'),('Thao tác','trigger'),('Điều kiện cần chốt','preconditions'),('Thay đổi state/dữ liệu','state_and_data_changes'),('Kết thúc/hủy','end_or_cancel'),('Đề xuất đích','target_proposal'),('Ví dụ thao tác','walkthrough')]:md+='**'+label+':** '+c[key]+'\n\n'
    md+='**Cần quyết định:** '+(' '.join(c['open_questions']) if c['open_questions'] else 'Không có câu hỏi riêng ngoài việc rà function map; giữ quyết định nguồn/đích trong đúng phạm vi đã ghi.')+'\n\n'
    md+='Nguồn: '+', '.join('[R01 PDF'+str(p)+'](../../references/manuals/cybtouch-v16.pdf#page='+str(p)+')' for p in c['source_pages'])+'.\n'
md+='''
## Cách duyệt tiếp

Ưu tiên nhóm selector → actual → −/+ → Stop trước; sau đó dầm nhóm/riêng, Up/pedal/lực; cuối cùng thiết bị phụ và navigation. Chốt từng function hoặc nhóm rõ ràng, không cần chờ đủ dữ liệu máy để duyệt phần đã có bằng chứng. Thiếu nguồn giữ OPEN; thiếu lựa chọn sản phẩm giữ PROPOSED, không đồng nhất hai loại.

Bản viewer chỉ phục vụ đọc và so vùng. Các trace ví dụ là expected behavior, chưa phải các ca acceptance đã chạy. 60 acceptance sản phẩm vẫn NOT_RUN.
'''
(O/'PB09_FUNCTIONS.md').write_text(md,encoding='utf-8')
opts=''.join('<option value="'+c['id']+'">'+c['id']+' · '+escape(c['title'])+'</option>' for c in cases)
table=''.join('<tr><td><button class="pick" data-pick="'+c['id']+'">'+c['id']+'</button></td><td>'+escape(c['title'])+'</td><td>'+escape(c['kind'])+'</td></tr>' for c in cases)
html='''<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>PB09 · Từng chức năng Manual</title><style>
*{box-sizing:border-box}body{margin:0;background:#edf2ef;color:#243f45;font:16px/1.5 "Segoe UI",Arial,sans-serif}a{color:#216c7b}header{padding:22px 26px;background:#193f47;color:white}header h1{margin:6px 0;font-size:28px}header p{margin:6px 0;color:#dfebe6}header a{color:#d3ecf0}.tag{display:inline-block;padding:5px 10px;background:#7a6426;border-radius:4px;font-size:13px}nav{background:white;padding:14px 24px;display:flex;align-items:center;gap:10px;flex-wrap:wrap}button,select{font:inherit}button{cursor:pointer}nav button,nav select,.pick{padding:8px 12px;border:1px solid #b5cdc1;border-radius:4px;background:#f1f7f3;color:#284f57}nav label{display:flex;gap:7px;flex-wrap:wrap;max-width:100%}nav select{max-width:100%}.compare{display:grid;grid-template-columns:1fr 1fr;gap:20px;padding:20px 24px}.card,.section{background:white;border:1px solid #cbded3;padding:17px;min-width:0}.card h2,.section h2{font-size:20px;margin:0 0 12px}.source-crop{position:relative;width:100%;aspect-ratio:952/555;overflow:hidden}.source-crop img{position:absolute;width:100%;height:auto;top:-3.423424%;left:0}.map{position:relative;width:100%;aspect-ratio:1.6}.map img{position:absolute;inset:0;width:100%;height:100%}.hotspot{position:absolute;border:2px solid transparent;background:transparent;padding:0;text-align:left}.hotspot span{display:none;position:absolute;left:0;top:0;background:#f7dd7a;color:#233f42;font-size:12px;padding:1px 3px;line-height:1.2}.map.zones .hotspot{border-color:#dbb45688;background:#f4d8680c}.map.zones .hotspot span,.hotspot.selected span{display:block}.hotspot.selected{border:3px solid #f2c74d;background:#f6d65f33}.hotspot:focus-visible{outline:2px solid #a86617}.section{margin:0 24px 18px}.detail{display:grid;grid-template-columns:1fr 1fr;gap:18px}.detail article{border:1px solid #d8e1dc;padding:15px;background:#fcfdfc}.detail h3{margin:0 0 7px;font-size:16px;color:#30606a}.detail p{margin:0}.lead{padding:14px 17px;border-left:4px solid #ad862d;background:#fff8df}.note{font-size:14px;color:#5d7477;margin:10px 0 0}.reference{display:flex;gap:8px;flex-wrap:wrap}.tablewrap{overflow:auto}table{border-collapse:collapse;width:100%;font-size:14px}th,td{padding:10px;text-align:left;border-bottom:1px solid #d5e0d9;vertical-align:top}th{background:#edf5ef}.pick{padding:5px 9px}tr.selected{background:#fff7d9}.trace{margin-top:15px;padding:14px;background:#eaf3f1}.section li{margin:7px 0}footer{font-size:14px;padding:0 24px 24px}@media(max-width:950px){.compare{grid-template-columns:1fr;padding:14px}.section{margin:0 14px 14px}.detail{grid-template-columns:1fr}header{padding:18px}nav{padding:12px}}
</style><header><span class="tag">PB09 · UI ĐÃ DUYỆT C15 · FUNCTION CHƯA DUYỆT</span><h1>Từng chức năng trong trang Manual movement</h1><p>Rà thao tác, điều kiện cho phép, dữ liệu thay đổi và cách kết thúc. Bấm vùng trên ảnh để đọc contract; việc bấm ở đây không vận hành máy.</p><p><a href="../../APPROVALS.md">Sổ duyệt</a> · <a href="../../approved/PB09/B01/SPEC.md">UI chốt PB09-B01</a> · <a href="PB09_FUNCTIONS.md">Hồ sơ đầy đủ</a> · <a href="REVIEW-PB09.html">Bản xem UI và preview</a></p></header>
<nav><label>Mục <select id="choose">__OPTS__</select></label><button id="prev">Mục trước</button><button id="next">Mục sau</button><label>UI <select id="profile"><option value="dual">Y1–Y2</option><option value="single">Y đơn</option></select></label><label>Ngôn ngữ <select id="lang"><option value="vi">Việt</option><option value="en">English</option></select></label><button id="zones">Hiện vùng đối chiếu</button></nav>
<main class="compare"><section class="card"><h2>Manual · R01 PDF22 / in 23/97</h2><a href="../../ui-reference/assets/embedded/R01/xref-00161.png" target="_blank"><div class="source-crop"><img src="../../ui-reference/assets/embedded/R01/xref-00161.png" alt="Manual gốc"></div></a><p class="note">Ảnh được giữ nguyên; khung so sánh ẩn title bar Windows. Các bằng chứng ngữ cảnh khác được liên kết trong mục đang chọn.</p></section><section class="card"><h2>UI đã duyệt · chọn vùng để xem chức năng</h2><div class="map" id="map"><img id="layout" alt="UI PB09 đã duyệt"></div><p class="note" id="location-note"></p></section></main>
<section class="section"><h2 id="title"></h2><p class="lead" id="summary"></p><div class="reference" id="sources"></div><div class="detail" id="details"></div><div class="trace"><strong>Ví dụ thao tác:</strong><p id="trace"></p></div><h3>Cần quyết định trước khi chốt function</h3><ul id="open"></ul></section>
<section class="section"><h2>Các quy tắc chung đang đề xuất</h2><ul>__RULES__</ul><p>Không lấy UI đã duyệt làm bằng chứng P13/gesture/mode đã được duyệt. Không có dữ liệu máy thật được điền hoặc lệnh SMC606 được phát trong bản này.</p></section>
<section class="section"><h2>20 mục chức năng và vùng hiển thị</h2><div class="tablewrap"><table><thead><tr><th>ID</th><th>Mục</th><th>Loại</th></tr></thead><tbody>__TABLE__</tbody></table></div></section>
<footer>UI: APPROVED / PB09-B01. Function map: NOT_REVIEWED. Các ví dụ chỉ là expected behavior để duyệt; 60 acceptance sản phẩm vẫn NOT_RUN.</footer>
<script>
const data=__DATA__;let currentId='MF08',profile='dual',lang='vi';
function draw(){const map=document.getElementById('map');map.querySelectorAll('.hotspot').forEach(e=>e.remove());document.getElementById('layout').src='../../approved/PB09/B01/'+(profile==='dual'?'dual':'single')+'-ready-'+lang+'.png';for(const c of data.cases){if(!c.bbox||(profile==='single'&&['beam-y1','beam-y2'].includes(c.element)))continue;const [x,y,w,h]=c.bbox,b=document.createElement('button');b.className='hotspot';b.dataset.id=c.id;b.setAttribute('aria-label',c.id+' '+c.title);Object.assign(b.style,{left:x/1280*100+'%',top:y/800*100+'%',width:w/1280*100+'%',height:h/800*100+'%'});const s=document.createElement('span');s.textContent=c.id;b.appendChild(s);b.onclick=()=>show(c.id);map.appendChild(b)}show(currentId)}
function show(id){const c=data.cases.find(c=>c.id===id);if(!c)return;currentId=id;document.getElementById('choose').value=id;document.getElementById('title').textContent=id+' · '+c.title;document.getElementById('summary').textContent=c.kind+' · Nguồn: '+c.source_evidence;document.getElementById('location-note').textContent=!c.bbox?'Mục này là đầu vào vật lý ngoài màn hình; không có hotspot trên UI.':profile==='single'&&['beam-y1','beam-y2'].includes(c.element)?'Profile Y đơn không có hàng riêng Y1/Y2; đọc mục này như tham chiếu profile đôi.':'Vùng vàng chỉ dùng đối chiếu; không phải một phần của UI đã duyệt.';const sources=document.getElementById('sources');sources.replaceChildren();for(const n of c.source_pages){const a=document.createElement('a');a.href='../../references/manuals/cybtouch-v16.pdf#page='+n;a.target='_blank';a.textContent='R01 PDF'+n+' / in '+(n+1)+'/97';sources.appendChild(a)}const details=document.getElementById('details');details.replaceChildren();for(const [label,key]of [['Nguồn xác nhận','source_confirms'],['Nguồn chưa đủ — không tự suy','source_does_not_confirm'],['Thao tác','trigger'],['Điều kiện cần chốt','preconditions'],['Thay đổi trạng thái / dữ liệu','state_and_data_changes'],['Kết thúc / hủy','end_or_cancel'],['Thiết kế đích đề xuất','target_proposal']]){const article=document.createElement('article'),h=document.createElement('h3'),p=document.createElement('p');h.textContent=label;p.textContent=c[key];article.append(h,p);details.appendChild(article)}document.getElementById('trace').textContent=c.walkthrough;const list=document.getElementById('open');list.replaceChildren();for(const t of c.open_questions.length?c.open_questions:['Không có câu hỏi riêng ngoài việc duyệt function map; phần hiển thị/loại trừ phải giữ đúng phạm vi đã ghi.']){const li=document.createElement('li');li.textContent=t;list.appendChild(li)}document.querySelectorAll('.hotspot').forEach(e=>e.classList.toggle('selected',e.dataset.id===id));document.querySelectorAll('tr').forEach(e=>e.classList.toggle('selected',!!e.querySelector('[data-pick="'+id+'"]')))}
document.getElementById('choose').onchange=e=>show(e.target.value);document.getElementById('profile').onchange=e=>{profile=e.target.value;draw()};document.getElementById('lang').onchange=e=>{lang=e.target.value;draw()};document.getElementById('zones').onclick=()=>document.getElementById('map').classList.toggle('zones');document.getElementById('prev').onclick=()=>show(data.cases[(data.cases.findIndex(c=>c.id===currentId)+data.cases.length-1)%data.cases.length].id);document.getElementById('next').onclick=()=>show(data.cases[(data.cases.findIndex(c=>c.id===currentId)+1)%data.cases.length].id);document.querySelectorAll('[data-pick]').forEach(e=>e.onclick=()=>show(e.dataset.pick));window.show=show;draw();if(data.cases.some(c=>c.id===location.hash.slice(1)))show(location.hash.slice(1));
</script></html>'''
html=html.replace('__OPTS__',opts).replace('__RULES__',''.join('<li>'+escape(s)+'</li>' for s in common)).replace('__TABLE__',table).replace('__DATA__',json.dumps(data,ensure_ascii=False))
(O/'REVIEW-PB09-FUNCTIONS.html').write_text(html,encoding='utf-8')
for p,h in protected.items():assert sha(p)==h
print(json.dumps({'cases':len(cases),'image_hotspots':sum(c['bbox'] is not None for c in cases),'ui_baseline':'PB09-B01','functions':'NOT_REVIEWED','approved_files_unchanged':True},ensure_ascii=False))
