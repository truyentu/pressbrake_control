"""Build the pending review list from the single approval registry."""
from pathlib import Path
from html import escape
import hashlib,json,re
D=Path(__file__).resolve().parents[1]
F=D/'drafts'
text=(D/'APPROVALS.md').read_text(encoding='utf-8')
fence=chr(96)*3
pattern=r'<!-- APPROVAL_REGISTRY -->\s*'+fence+r'json\s*(.*?)'+fence
registry=json.loads(re.search(pattern,text,re.S)[1])
groups=json.loads((F/'v0.1/ALL_PAGES.json').read_text(encoding='utf-8'))['views']
order=['PB11-P2','PB11-P3','PB11-P4','PB11-P5','PB11-P6','PB07','PB11-CLOCK','PB07-CUSTOM']
pending=[e for e in registry['screens'] if e['layout']=='NOT_REVIEWED' or e['functions']=='NOT_REVIEWED']
draft_deltas=[]
for delta in registry.get('draft_reviews',[]):
    if delta.get('status')!='NOT_REVIEWED':continue
    base=next(e for e in registry['screens'] if e['id']==delta['screen_id'])
    if delta['based_on']!=base['baseline_id']:raise ValueError('Stale draft delta baseline: '+delta['id'])
    review=(D/delta['review']).resolve()
    if not review.is_relative_to(F.resolve()) or not review.is_file():raise ValueError('Invalid draft review target')
    if any(e['id']==base['id'] for e in pending+draft_deltas):raise ValueError('Duplicate pending scope for '+base['id'])
    item={**base,'layout':'NOT_REVIEWED','functions':'NOT_REVIEWED','_delta':True,
          '_review':review.relative_to(F.resolve()).as_posix()+('#'+delta['anchor'] if delta.get('anchor') else ''),'_summary':delta['summary'],'_delta_id':delta['id']}
    draft_deltas.append(item)
pending+=draft_deltas
priority=['PB05','PB06','PB04','PB03','PB08','PB12','PB11-P1','PB11-P2','PB11-P3','PB11-P4','PB11-CLOCK']
if any(x.get('task')=='PB-GAP-06' for x in registry.get('draft_reviews',[])):priority=['PB11-P5','PB11-P6','PB03']
if any(x.get('task')=='PB-GAP-09' for x in registry.get('draft_reviews',[])):priority=['PB09','PB10','PB01']
if any(x.get('task')=='PB-GAP-11' for x in registry.get('draft_reviews',[])):priority=['PB02','PB05','PB06']
pending.sort(key=lambda e:(priority.index(e['id']) if e['id'] in priority else 100,e['id']))
approved=[e for e in registry['screens'] if e['layout']=='APPROVED' and e['functions']=='APPROVED']
approved.sort(key=lambda e:(0 if e['id']=='PB11-P1' else 1,e['id']))
labels={'PB11-P2':'User preference 2','PB11-P3':'User preference 3','PB11-P4':'User preference 4','PB11-P5':'5 - Cấu hình cột danh sách bend','PB11-P6':'6 - Cấu hình nút trang chấn','PB07':'Materials / Vật liệu','PB11-CLOCK':'Set clock / Ngày giờ','PB07-CUSTOM':'Material Custom / Cấu hình riêng vật liệu'}
def target(e):
    if e.get('_delta'):return e['_review']
    if e['id']=='GAP18-42-BATCH':return 'v0.1/REVIEW-GAP18-42.html'
    if e['id']=='PARAMETERS-QUIT':return 'v0.1/REVIEW-PARAMETERS.html'
    if e['id']=='TRANSFER':return 'v0.1/REVIEW-TRANSFER.html'
    if e['id']=='BACKUP-RESTORE':return 'v0.1/REVIEW-BACKUP-RESTORE.html'
    if e['id']=='INFORMATION':return 'v0.1/REVIEW-INFORMATION.html'
    if e['id']=='STATISTICS':return 'v0.1/REVIEW-STATISTICS.html'
    if e['id']=='SERVICE-LOGS':return 'v0.1/REVIEW-SERVICE-LOGS.html'
    if e['id']=='PB12' and (F/'v0.1/REVIEW-PB12-MESSAGES.html').exists():return 'v0.1/REVIEW-PB12-MESSAGES.html'
    if e['id']=='PB08' and (F/'v0.1/REVIEW-PB08-CORRECTIONS.html').exists():return 'v0.1/REVIEW-PB08-CORRECTIONS.html'
    if e['id']=='PB03' and (F/'v0.1/REVIEW-PB03-BEND-LIST.html').exists():return 'v0.1/REVIEW-PB03-BEND-LIST.html'
    if e['id']=='PB04' and (F/'v0.1/REVIEW-PB04-ATTRIBUTES.html').exists():return 'v0.1/REVIEW-PB04-ATTRIBUTES.html'
    if e['id']=='PB06' and (F/'v0.1/REVIEW-PB06-DIES.html').exists():return 'v0.1/REVIEW-PB06-DIES.html'
    if e['id']=='PB02':return 'v0.1/REVIEW-PB02-PROGRAMS.html'
    if e['id']=='PB05' and (F/'v0.1/REVIEW-PB05-PUNCHES.html').exists():return 'v0.1/REVIEW-PB05-PUNCHES.html'
    if e['id'] in order:return 'v0.1/REVIEW-PREFERENCES.html#'+e['id']
    view=next((v['id'] for v in groups if v['group']==e['id']),None)
    return 'v0.1/REVIEW-ALL-PAGES.html'+('#'+view if view else '')
rows=''
for e in pending:
    if e.get('_delta'):
        rows+='<tr data-id="'+escape(e['id'])+'" data-delta="'+escape(e['_delta_id'])+'"><td>'+escape(e['id'])+'</td><td><a href="'+target(e)+'">'+escape(labels.get(e['id'],e['name']))+' · Bổ sung</a></td><td><span class="pending">Delta chưa duyệt</span><br><small>'+escape(e['baseline_id'])+' vẫn có hiệu lực</small></td><td>'+escape(e['_summary'])+'</td></tr>'
        continue
    state_label='UI đã duyệt · chờ function' if e['layout']=='APPROVED' and e['functions']=='NOT_REVIEWED' else 'Chờ duyệt'
    rows+='<tr data-id="'+escape(e['id'])+'"><td>'+escape(e['id'])+'</td><td><a href="'+target(e)+'">'+escape(labels.get(e['id'],e['name']))+'</a></td><td><span class="pending">'+state_label+'</span></td><td>'+('Hồ sơ chi tiết: basic/More, chọn/sửa/lưu/xóa, audit và lỗi' if e['id']=='PB05' and (F/'v0.1/REVIEW-PB05-PUNCHES.html').exists() else 'Hồ sơ chi tiết: Load/New/Save as và xác nhận/lỗi' if e['id']=='PB02' else 'Đối chiếu manual mới' if e['id'] in order else 'PB03:47 chức năng,120 ảnh;đã rà39 nhóm nút,sửa8lỗi;chưa khớp toàn bộ OEM' if e['id']=='PB03' else 'Phác sơ bộ, cần rà tiếp')+'</td></tr>'
done=''
for e in approved:
    manifest=D/e['baseline']
    m=json.loads(manifest.read_text(encoding='utf-8'))
    root='../'+str(Path(e['baseline']).parent).replace('\\','/')+'/'
    pic=next((a['path'] for a in m['artifacts'] if a['path'].endswith('.png')),None)
    ui_target=('v0.1/REVIEW-PREFERENCES.html#'+('PB11-P1' if e['id']=='PB11' else e['id'])) if e['id'] in order+['PB11','PB11-P1'] else None
    if e['id'].startswith('PB11'):ui_target=root+'SPEC.md'
    if e['id'] in ['PB11-P1','PB11-P2','PB11-P3','PB11-P4','PB11-CLOCK'] and e['baseline_id']==e['id']+'-B02':ui_target=root+'REVIEW.html';pic='ui/'+('clock' if e['id']=='PB11-CLOCK' else e['id'][-2:].lower())+'-vi.png'
    if e['id'] in ['PB11-P5','PB11-P6'] and e['baseline_id']==e['id']+'-B02':ui_target=root+'REVIEW.html';pic='ui/'+('columns' if e['id']=='PB11-P5' else 'buttons')+'-vi.png'
    if e['id']=='PB03' and e['baseline_id']=='PB03-B02':ui_target=root+'REVIEW.html';pic='ui/list-vi.png'
    if e['id']=='PB03' and e['baseline_id']=='PB03-B03':ui_target=root+'REVIEW.html';pic='ui/gap08/list-vi.png'
    if e['id']=='PB02':ui_target=root+'SPEC.md'
    if e['id']=='PB05':ui_target=root+'REVIEW.html';pic=('ui/basic-vi.png' if e['baseline_id']=='PB05-B03' else 'basic-vi.png')
    if e['id']=='PB06':ui_target=root+'REVIEW.html';pic='ui/basic-vi.png'
    if e['id']=='PB02' and e['baseline_id']=='PB02-B02':ui_target=root+'REVIEW.html';pic='assets/pb02-gap11/export-vi.png'
    if e['id']=='PB05' and e['baseline_id']=='PB05-B04':ui_target=root+'REVIEW.html';pic='assets/pb02-gap11/entry-punch-vi.png'
    if e['id']=='PB06' and e['baseline_id']=='PB06-B03':ui_target=root+'REVIEW.html';pic='assets/pb02-gap11/entry-die-vi.png'
    if e['id']=='TRANSFER' and e['baseline_id']=='TRANSFER-B01':ui_target=root+'REVIEW.html';pic='assets/transfer-gap12/export-vi.png'
    if e['id']=='BACKUP-RESTORE' and e['baseline_id']=='BACKUP-RESTORE-B01':ui_target=root+'REVIEW.html';pic='assets/backup-gap13/catalog-vi.png'
    if e['id']=='INFORMATION' and e['baseline_id']=='INFORMATION-B01':ui_target=root+'REVIEW.html';pic='assets/information-gap14/versions-vi.png'
    if e['id']=='STATISTICS' and e['baseline_id']=='STATISTICS-B01':ui_target=root+'REVIEW.html';pic='assets/statistics-gap15/lifetime-vi.png'
    if e['id']=='SERVICE-LOGS' and e['baseline_id']=='SERVICE-LOGS-B01':ui_target=root+'REVIEW.html';pic='assets/service-logs-gap16/list-vi.png'
    if e['id']=='PARAMETERS-QUIT' and e['baseline_id']=='PARAMETERS-QUIT-B01':ui_target=root+'REVIEW.html';pic='assets/parameters-gap17/inventory-vi.png'
    if e['id']=='GAP18-42-BATCH' and e['baseline_id']=='GAP18-42-BATCH-B01':ui_target=root+'REVIEW.html';pic='assets/gap18-42-batch/R03-009.png'
    if e['id']=='PB04':ui_target=root+'REVIEW.html';pic='ui/overview-vi.png'
    if e['id']=='PB04' and e['baseline_id']=='PB04-B02':pic='ui/gap08/attributes-vi.png'
    if e['id']=='PB07' and e['baseline_id']=='PB07-B02':ui_target=root+'REVIEW.html';pic='ui/overview-vi.png'
    if e['id']=='PB07-CUSTOM' and e['baseline_id']=='PB07-CUSTOM-B02':ui_target=root+'REVIEW.html';pic='ui/overview-vi.png'
    if e['id']=='PB08':ui_target=root+'REVIEW.html';pic='ui/overview-vi.png'
    if e['id']=='PB09' and e['baseline_id']=='PB09-B04':ui_target=root+'REVIEW.html';pic='ui/gap09/manual-ready-vi.png'
    if e['id']=='PB10' and e['baseline_id']=='PB10-B02':ui_target=root+'REVIEW.html';pic='ui/gap09/status-ready-vi.png'
    if e['id']=='PB12':ui_target=root+'REVIEW.html';pic='ui/quantity-vi.png'
    if e['id']=='PB12' and e['baseline_id']=='PB12-B02':pic='assets/pb12-gap10/noaxis-vi.png'
    if e['id']=='PB01' and e['baseline_id']=='PB01-B03':ui_target=root+'REVIEW.html';pic='assets/pb01-gap07/overview-vi.png'
    ui_link=(' · <a href="'+ui_target+'">Mở trong UI</a>') if ui_target else ''
    done+='<tr data-id="'+escape(e['id'])+'"><td>'+escape(e['id'])+'</td><td><a href="'+root+'SPEC.md">'+escape(e['baseline_id'])+'</a></td><td>Đã duyệt</td><td>'+('<a href="'+root+pic+'">Ảnh đã chốt</a>' if pic else '')+ui_link+'</td></tr>'
first=target(pending[0]) if pending else '../APPROVALS.md'
css='body{font:17px Segoe UI,Arial,sans-serif;line-height:1.6;max-width:1150px;margin:28px auto;padding:20px;background:#edf3f1;color:#263c42}h1{font-size:29px}h2{font-size:23px;margin-top:30px}a{color:#176c7d}.box{background:white;border:1px solid #bdd4cc;padding:18px;margin:16px 0}.pending{background:#fff0cf;color:#795a24;padding:4px 8px}.start{display:inline-block;background:#286d7b;color:white;padding:12px 18px;text-decoration:none;border-radius:4px}table{width:100%;border-collapse:collapse;background:white}th,td{text-align:left;padding:12px;border:1px solid #c6d7d0}small{color:#607b82}code{overflow-wrap:anywhere}.scroll{overflow:auto}@media(max-width:650px){body{padding:12px;margin:0;font-size:15px}th,td{padding:9px}}'
h='<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>Pressbrake - Drafts chờ duyệt</title><style>'+css+'</style><h1>Drafts - Bản nháp chờ duyệt</h1><p>Một nơi để mở và kiểm tra các bản đang soạn. Khi anh duyệt, bản chốt được đóng gói vào approved và trang đó rời danh sách chờ duyệt.</p><p><a href="../APPROVALS.md">Sổ duyệt có hiệu lực</a> · <a href="../../OPEN-REVIEW.html">Mục lục project</a> · <a href="README.md">Quy tắc thư mục</a></p><div class="box"><strong>PB02 đã duyệt toàn bộ hồ sơ cập nhật C21.</strong> <a href="../approved/PB02/B01/SPEC.md">Mở bản chốt PB02-B01</a> · <a href="v0.1/REVIEW-PB02-PROGRAMS.html">Tra cứu trong bộ xem</a> · <a href="../approved/PB02/B01/load-vi.png">Xem ảnh đã chốt</a><p><a class="start" href="'+first+'">Tiếp tục bản nháp kế tiếp</a></p></div><h2>Đang chờ duyệt ('+str(len(pending))+' mục)</h2><div class="scroll"><table id="pending"><thead><tr><th>ID</th><th>Mở bản nháp</th><th>Trạng thái</th><th>Mức chuẩn bị</th></tr></thead><tbody>'+rows+'</tbody></table></div><h2>Đã duyệt - mở bản chốt</h2><div class="scroll"><table id="approved"><thead><tr><th>ID</th><th>Baseline</th><th>Trạng thái</th><th>Ảnh / Mở UI</th></tr></thead><tbody>'+done+'</tbody></table></div><div class="box"><strong>Quy trình:</strong> mở draft → kiểm tra/sửa → anh duyệt → đóng gói approved → cập nhật sổ duyệt và danh sách này. Các scope OPEN hoặc phụ thuộc kỹ thuật vẫn giữ nguyên theo bản chốt.</div><small>Danh sách sinh từ docs/APPROVALS.md; không có registry phê duyệt thứ hai. SHA-256 của sổ khi sinh chỉ mục: '+hashlib.sha256(text.encode('utf-8')).hexdigest().upper()+'</small></html>'
if any(e['id']=='PB05' and not e.get('_delta') for e in pending) and (F/'v0.1/REVIEW-PB05-PUNCHES.html').exists():
    pb05=next(e for e in pending if e['id']=='PB05')
    audit_count=len(json.loads((F/'v0.1/PB05_MANUAL_AUDIT.json').read_text(encoding='utf-8'))['items'])
    ui_label='UI đã duyệt C22 / '+pb05['baseline_id']+'; chức năng đang chờ duyệt.' if pb05['layout']=='APPROVED' else 'UI và chức năng đang chờ duyệt.'
    focus='<div class="box"><strong>PB05 — Chày: '+escape(ui_label)+'</strong> <a class="start" href="v0.1/REVIEW-PB05-PUNCHES.html">Mở bản xem PB05</a><p>34 contract, 21 tình huống và '+str(audit_count)+' điểm đối chiếu manual. <a href="v0.1/PB05_FUNCTIONS_DOUBLECHECK.html">Kết quả rà từng function và các khoảng thiếu</a>. Replace/Import/DXF và các slot mờ chưa được duyệt về phạm vi chức năng.</p></div>'
    h=h.replace('<h2>Đang chờ duyệt',focus+'<h2>Đang chờ duyệt',1)
(F/'INDEX.html').write_text(h,encoding='utf-8')
if any(e['id']=='PB06' and not e.get('_delta') for e in pending) and (F/'v0.1/REVIEW-PB06-DIES.html').exists():
    dossier=json.loads((F/'v0.1/PB06_DIES_REVIEW.json').read_text(encoding='utf-8'))
    audit_link=' <a href="v0.1/PB06_MANUAL_DOUBLECHECK.html">Bản R2: so trước/sau và rà từng màn/function</a>.' if (F/'v0.1/PB06_MANUAL_DOUBLECHECK.html').exists() else ''
    focus='<div class="box"><strong>Đang trình duyệt: PB06 — Cối.</strong> <a class="start" href="v0.1/REVIEW-PB06-DIES.html">Mở draft PB06</a><p>'+str(len(dossier['actions']))+' contract, '+str(len(dossier['states']))+' tình huống, '+str(len(dossier['manual_audit']['items']))+' điểm manual.'+audit_link+' Basic/More, tải theo góc, sửa/lưu/xóa và lỗi; hemming/multi-die I/O, Replace/Transfer/DXF có giới hạn riêng. UI/function/data đều chưa duyệt.</p></div>'
    h=h.replace('<h2>Đang chờ duyệt',focus+'<h2>Đang chờ duyệt',1)
    row=re.search(r'<tr data-id="PB06">.*?</tr>',h,re.S)
    if row:h=h[:row.start()]+row[0].replace('Phác sơ bộ, cần rà tiếp','Hồ sơ chi tiết: hình học, tải theo góc, More, menu/quyền, lưu/xóa và lỗi')+h[row.end():]
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if any(e['id']=='PB05' for e in approved):
    notice='<div class="box"><strong>PB05 đã duyệt toàn bộ hồ sơ double-check C23 / PB05-B02.</strong> <a href="../approved/PB05/B02/REVIEW.html">Mở bản chốt có ảnh</a> · <a href="v0.1/PB05_FUNCTIONS_DOUBLECHECK.html">Tra cứu từng function</a><p>34/34 contract, 12 nhóm dữ liệu và 40 điểm manual. UI C22 nguyên 43 native; giữ giới hạn/deferred. PB05 đã rời danh sách chờ duyệt.</p></div>'
    if any(e['baseline_id']=='PB05-B03' for e in approved):
        notice='<div class="box"><strong>PB05 bổ sung đã chốt C31 / PB05-B03.</strong> <a href="../approved/PB05/B03/REVIEW.html">Mở bản chốt có ảnh</a><p>44rule,18data,24audit bổ sung và66native. C23 giữ lịch sử, metadata/capacity/hardware giữ giới hạn.</p></div>'
    if any(e['baseline_id']=='PB05-B04' for e in approved):
        notice='<div class="box"><strong>PB05 active C39 / PB05-B04.</strong> <a href="../approved/PB05/B04/REVIEW.html">Bản chốt có ảnh</a><p>PC31 File Management đổi,PC45 entry DXF mới;43 rule C31 nguyên,tổng45. Layout/action ngoài entry giữ C31;không nghiệm thu parser/storage/hardware.</p></div>'
    h=h.replace('<h2>Đang chờ duyệt',notice+'<h2>Đang chờ duyệt',1)
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if any(e['id']=='PB06' for e in approved):
    pb06=next(e for e in approved if e['id']=='PB06');root='../'+str(Path(pb06['baseline']).parent).replace('\\','/')+'/'
    notice='<div class="box"><strong>PB06 R2 đã duyệt toàn bộ C24 / PB06-B01.</strong> <a class="start" href="'+root+'REVIEW.html">Mở bản chốt PB06 có ảnh</a><p>41/41 chức năng,13 nhóm dữ liệu,42 điểm manual và51 native. Giữ các giới hạn/để sau đã trình; PB06 đã rời danh sách chờ duyệt. PB04 đã chốt C25; ưu tiên tiếp theo PB03 — Bend List.</p></div>'
    if pb06['baseline_id']=='PB06-B02':notice='<div class="box"><strong>PB06 đã chốt C32 / PB06-B02.</strong> <a href="'+root+'REVIEW.html">Bản chốt có ảnh</a><p>51rule,20data,24audit bổ sung,36case và74native nguyên byte; B01/C24 là lịch sử. Giữ giới hạn engine/mapping/hardware.</p></div>'
    if pb06['baseline_id']=='PB06-B03':notice='<div class="box"><strong>PB06 active C39 / PB06-B03.</strong> <a href="'+root+'REVIEW.html">Bản chốt có ảnh</a><p>PD38 File Management vàPD39 DXF đổi;49 rule C32 nguyên,tổng51. Layout/action ngoài entry giữ C32;không nghiệm thu parser/storage/hardware.</p></div>'
    h=h.replace('<h2>Đang chờ duyệt',notice+'<h2>Đang chờ duyệt',1)
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if any(e['id']=='PB04' for e in approved):
    pb04=next(e for e in approved if e['id']=='PB04');root='../'+str(Path(pb04['baseline']).parent).replace(chr(92),'/')+'/'
    notice='<div class="box"><strong>PB04 đã duyệt toàn bộ C25 / PB04-B01.</strong> <a class="start" href="'+root+'REVIEW.html">Mở bản chốt PB04 có ảnh</a><p>57/57 function,18 nhóm dữ liệu,62 tình huống và126native nguyên bản. Giữ source gaps/fixture/technical limits; PB04 đã rời pending. PB03 đã chốt C26; ưu tiên tiếp theo PB08 — Corrections.</p></div>'
    h=h.replace('<h2>Đang chờ duyệt',notice+'<h2>Đang chờ duyệt',1)
    (F/'INDEX.html').write_text(h,encoding='utf-8')
(F/'README.md').write_text('# Drafts - nơi kiểm tra bản nháp\n\nMở INDEX.html để xem các mục đang chờ duyệt. Danh sách được sinh từ ../APPROVALS.md bằng công cụ ../tools/build_drafts_index.py.\n\n- v0.1/ chứa nguồn làm việc, ảnh và bản xem hiện hành. Các companion đã từng trình được giữ để tra cứu; chúng không tự là bản đang chờ duyệt. Chỉ các mục trong bảng pending là công việc chờ duyệt.\n- Trang đã duyệt được đóng gói trong ../approved/<ID>/<baseline> và mở riêng ở bảng Đã duyệt. Không sửa package đã chốt; thay đổi sau đó cần bản nháp và baseline mới theo scope được duyệt.\n- PB02 đã duyệt C21, package ../approved/PB02/B01; companion và nguồn soạn vẫn giữ trong v0.1. Các phần deferred/OPEN không tự được bật.\n- PB06 R2 đã duyệt C24, package ../approved/PB06/B01. UI/function/data chốt đúng scope, giữ giới hạn; ảnh không được render lại sau phê duyệt.\n- User preference 1 đã duyệt C19, package ../approved/PB11-P1/B01. Trang 2-6 và các nhánh bổ sung đã duyệt C20, có baseline riêng.\n- Không viết tiếp ở ui-spec hoặc thư mục phiên C:. Vị trí cũ chỉ giữ chuyển hướng và provenance lịch sử.\n',encoding='utf-8')
if any(e['id']=='PB04' for e in pending) and (F/'v0.1/REVIEW-PB04-ATTRIBUTES.html').exists():
    dossier=json.loads((F/'v0.1/PB04_REVIEW.json').read_text(encoding='utf-8'))
    focus='<div class="box"><strong>Đang trình duyệt: PB04 — Attributes.</strong> <a class="start" href="v0.1/REVIEW-PB04-ATTRIBUTES.html">Mở draft PB04 có ảnh so sánh</a><p>'+str(len(dossier['actions']))+' contract, '+str(len(dossier['data']))+' nhóm dữ liệu và '+str(len(dossier['states']))+' tình huống. Tổng quan → nhập thuộc tính → Step / counter → Copy. UI/function/data đều chưa duyệt; các gate và khác biệt manual ghi riêng.</p></div>'
    h=h.replace('<h2>Đang chờ duyệt',focus+'<h2>Đang chờ duyệt',1)
    row=re.search(r'<tr data-id="PB04">.*?</tr>',h,re.S)
    if row:h=h[:row.start()]+row[0].replace('Phác sơ bộ, cần rà tiếp','Hồ sơ chi tiết: part/bend, popup nhập, Step, counter, Copy và gate')+h[row.end():]
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if any(e['id']=='PB03' and not e.get('_delta') for e in pending) and (F/'v0.1/REVIEW-PB03-BEND-LIST.html').exists():
    dossier=json.loads((F/'v0.1/PB03_REVIEW.json').read_text(encoding='utf-8'))['screens'][0]
    focus='<div class="box"><strong>Đang trình: PB03 — Bend List.</strong> <a class="start" href="v0.1/REVIEW-PB03-BEND-LIST.html">Mở so sánh manual / PB03</a><p>'+str(len(dossier['functions']))+' contract, '+str(len(dossier['data']))+' nhóm dữ liệu và '+str(len(dossier['variants']))+' native. Bảng, bộ cột, thêm/xóa/dời/Undo, nhóm PB04 và nhánh extra graphic tách biệt. UI/function/data chưa duyệt; source gaps và giới hạn ghi rõ. <a href="v0.1/PB03_FUNCTION_DOUBLECHECK.html">Kết quả double-check từng function</a>.</p></div>'
    h=h.replace('<h2>Đang chờ duyệt',focus+'<h2>Đang chờ duyệt',1)
    row=re.search(r'<tr data-id="PB03">.*?</tr>',h,re.S)
    if row:h=h[:row.start()]+row[0].replace('Phác sơ bộ, cần rà tiếp','Hồ sơ chi tiết: bảng/view, giao dịch, nhóm, extra graphic và audit manual')+h[row.end():]
    (F/'INDEX.html').write_text(h,encoding='utf-8')

if any(e['id']=='PB03' for e in approved):
    notice='<div class="box"><strong>PB03 đã duyệt toàn bộ C26 / PB03-B01.</strong> <a class="start" href="../approved/PB03/B01/REVIEW.html">Mở bản chốt PB03 có ảnh</a><p>47 chức năng,18 nhóm dữ liệu,120 native,39 nhóm điều khiển. Giữ các khác biệt/thiếu/gate đã trình; chưa xác nhận full OEM equivalence. Còn PB08 và PB12.</p></div>'
    if any(e['baseline_id']=='PB03-B02' for e in approved):
        notice='<div class="box"><strong>PB03 config integration đã chốt C34 / PB03-B02.</strong> <a href="../approved/PB03/B02/REVIEW.html">Mở bản chốt</a><p>Chỉ config integration cập nhật9rule/2mới;38rule và layout ngoài config kế thừa C26.120native C26 giữ nguyên byte trong package; ảnh config cũ là lịch sử.</p></div>'
    h=h.replace('<h2>Đang chờ duyệt',notice+'<h2>Đang chờ duyệt',1)
    (F/'INDEX.html').write_text(h,encoding='utf-8')

if any(e['id']=='PB08' for e in pending) and (F/'v0.1/REVIEW-PB08-CORRECTIONS.html').exists():
    row = re.search(r'<tr data-id="PB08">.*?</tr>',h,re.S)
    if row:
        h = h[:row.start()] + row[0].replace('Phác sơ bộ, cần rà tiếp','Bản thao tác VI/EN, 6 luồng, 20 quy tắc và 30 ảnh đối chiếu') + h[row.end():]
    (F/'INDEX.html').write_text(h,encoding='utf-8')

if any(e['baseline_id']=='PB08-B01' for e in approved):
    h = h.replace('Còn PB08 và PB12.', 'PB08 đã chốt C27.')
    h = h.replace('ưu tiên tiếp theo PB08 — Corrections.', 'PB08 đã chốt C27.')
    notice = '<div class="box"><strong>PB08 · Hiệu chỉnh sau chấn đã duyệt C27 / PB08-B01.</strong> <a class="start" href="../approved/PB08/B01/REVIEW.html">Mở bản chốt có ảnh</a><p>20 quy tắc, 8 nhóm dữ liệu và 30 ảnh Việt/Anh.</p></div>'
    h = h.replace('<h2>Đang chờ duyệt', notice+'<h2>Đang chờ duyệt', 1)
    (F/'INDEX.html').write_text(h,encoding='utf-8')

if any(e['id']=='PB12' for e in pending) and (F/'v0.1/REVIEW-PB12-MESSAGES.html').exists():
    row = re.search(r'<tr data-id="PB12">.*?</tr>',h,re.S)
    if row:
        h = h[:row.start()] + row[0].replace('Phác sơ bộ, cần rà tiếp','Bản thao tác VI/EN, popup và danh sách; 17 điểm đối chiếu manual') + h[row.end():]
    (F/'INDEX.html').write_text(h,encoding='utf-8')

if any(e['baseline_id']=='PB12-B01' for e in approved):
    notice = '<div class="box"><strong>PB12 · Messages đã duyệt C28 / PB12-B01.</strong> <a class="start" href="../approved/PB12/B01/REVIEW.html">Mở so ảnh manual và bản chốt PB12</a><p>24 quy tắc, 8 nhóm dữ liệu, 17 điểm đối chiếu và 66 ảnh giữ nguyên từ bản đã trình. Cả 12 nhóm PB01–PB12 đã hoàn tất duyệt thiết kế theo phạm vi từng baseline.</p></div>'
    h = h.replace('<h2>Đang chờ duyệt', notice+'<h2>Đang chờ duyệt', 1)
    if not pending:
        h = h.replace('Tiếp tục bản nháp kế tiếp', 'Mở sổ phê duyệt')
        h = h.replace('<tbody></tbody></table></div><h2>Đã duyệt', '<tbody><tr><td colspan="4">Không còn nhóm trang chờ duyệt trong bộ PB01–PB12.</td></tr></tbody></table></div><h2>Đã duyệt', 1)
    (F/'INDEX.html').write_text(h,encoding='utf-8')

if any(e['baseline_id']=='PB03-B03' for e in approved) and any(e['baseline_id']=='PB04-B02' for e in approved):
    notice='<div class="box"><strong>GAP08 đã chốt C35.</strong> <a href="../approved/PB03/B03/REVIEW.html">PB03-B03</a> · <a href="../approved/PB04/B02/REVIEW.html">PB04-B02</a><p>62native nguyên byte; các mục C25/C26/C34 bên trên giữ làm lịch sử. Bảng baseline bên dưới theo registry active. GAP07 chưa duyệt.</p></div>'
    if any(e['baseline_id']=='PB01-B03' for e in approved):notice=notice.replace('GAP07 chưa duyệt.','GAP07 đã duyệt C37/PB01-B03.')
    h=h.replace('<h2>Đang chờ duyệt',notice+'<h2>Đang chờ duyệt',1)
    (F/'INDEX.html').write_text(h,encoding='utf-8')

if any(e['baseline_id']=='PB09-B04' for e in approved) and any(e['baseline_id']=='PB10-B02' for e in approved):
    notice='<div class="box"><strong>GAP09 đã chốt C36.</strong> <a href="../approved/PB09/B04/REVIEW.html">PB09-B04</a> · <a href="../approved/PB10/B02/REVIEW.html">PB10-B02</a><p>64native giữ nguyên byte; MF16 target đã duyệt, nguồn OEM/MF17/capability/Trace giữ giới hạn. GAP07 vẫn chờ duyệt riêng; task10 chưa bắt đầu.</p></div>'
    if any(e['baseline_id']=='PB01-B03' for e in approved):notice=notice.replace('GAP07 vẫn chờ duyệt riêng; task10 chưa bắt đầu.','GAP07 đã duyệt C37/PB01-B03; công việc GAP10 theo checkpoint hiện hành.')
    h=h.replace('<h2>Đang chờ duyệt',notice+'<h2>Đang chờ duyệt',1)
    (F/'INDEX.html').write_text(h,encoding='utf-8')

if any(e['baseline_id']=='PB01-B03' for e in approved):
    notice='<div class="box"><strong>GAP07 đã chốt C37 / PB01-B03.</strong> <a href="../approved/PB01/B03/REVIEW.html">Bản chốt Numerical và shared input</a><p>59 rule,68 native giữ byte; B02 giữ lịch sử gói thiếu hai file báo cáo, B03 bổ sung đúng hai file đó. Các package trước bất biến; GAP07 rời pending.</p></div>'
    h=h.replace('<h2>Đang chờ duyệt',notice+'<h2>Đang chờ duyệt',1)
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if any(e['baseline_id']=='PB12-B02' for e in approved):
    notice='<div class="box"><strong>GAP10 đã chốt C38 / PB12-B02.</strong> <a href="../approved/PB12/B02/REVIEW.html">Bản chốt Messages / Wizard / No Axis</a><p>42 rule gồm24 C28 kế thừa và18 mới;58 native giữ byte. Draft kế tiếp theo kế hoạch: GAP11 — PB02/thư viện, File Management và nhập/xuất; chưa bắt đầu.</p></div>'
    h=h.replace('<h2>Đang chờ duyệt',notice+'<h2>Đang chờ duyệt',1)
    if not pending:
        h=h.replace('Tiếp tục bản nháp kế tiếp','Mở sổ phê duyệt')
        h=h.replace('<tbody></tbody></table></div><h2>Đã duyệt','<tbody><tr><td colspan="4">Không có delta đang chờ duyệt. GAP11 chưa bắt đầu.</td></tr></tbody></table></div><h2>Đã duyệt',1)
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if any(x.get('task')=='PB-GAP-11' for x in registry.get('draft_reviews',[])):
    h=h.replace('Draft kế tiếp theo kế hoạch: GAP11 — PB02/thư viện, File Management và nhập/xuất; chưa bắt đầu.','GAP11 đang REVIEW_READY; xem bản bổ sung đang chờ duyệt bên dưới.')
    h=h.replace('<a href="v0.1/REVIEW-PB02-PROGRAMS.html">Tra cứu trong bộ xem</a>','<a href="../approved/PB02/B01/SPEC.md">Đặc tả C21 đã chốt</a>')
    focus='<div class="box"><strong>Đang trình duyệt GAP11 · File Management và nhập/xuất</strong><p><a class="start" href="v0.1/REVIEW-PB02-PROGRAMS.html">Mở so manual / active / delta</a> · <a href="v0.1/PB02-FILES-GAP11.html">Thử thao tác RAM</a></p><p>Một task,ba subset PB02/PB05/PB06.12 changed +25 new;118 rule baseline giữ nguyên;38 trạng thái/80 native. Chưa C39 hoặc parser/storage/hardware thật.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if all(any(e['baseline_id']==b for e in approved) for b in ['PB02-B02','PB05-B04','PB06-B03']):
    h=h.replace('Draft kế tiếp theo kế hoạch: GAP11 — PB02/thư viện, File Management và nhập/xuất; chưa bắt đầu.','GAP11 đã chốt C39;GAP12 Transfer theo gói là task kế tiếp,chưa bắt đầu.')
    h=h.replace('Không có delta đang chờ duyệt. GAP11 chưa bắt đầu.','Không có delta đang chờ duyệt. GAP11 đã chốt C39;GAP12 chưa bắt đầu.')
    h=h.replace('<strong>PB02 đã duyệt toàn bộ hồ sơ cập nhật C21.</strong>','<strong>PB02-B01/C21 — lịch sử trước C39.</strong>')
    h=h.replace('<a href="v0.1/REVIEW-PB02-PROGRAMS.html">Tra cứu trong bộ xem</a>','<a href="../approved/PB02/B01/SPEC.md">Đặc tả C21 lịch sử</a>')
    focus='<div class="box"><strong>GAP11 đã duyệt C39 · File Management và nhập/xuất</strong><p><a class="start" href="../approved/PB02/B02/REVIEW.html">Mở bản chốt PB02-B02</a> · <a href="../approved/PB05/B04/REVIEW.html">PB05-B04</a> · <a href="../approved/PB06/B03/REVIEW.html">PB06-B03</a></p><p>37 delta đúng bản trình;118 rule inherited và80 native giữ byte.11/42 task thiết kế DONE. M29/M30 OEM và các dependencies kỹ thuật giữ giới hạn;GAP12 chưa bắt đầu.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if any(e['id']=='TRANSFER' for e in pending):
    h=h.replace('GAP12 chưa bắt đầu.','GAP12 đang trình duyệt.').replace('GAP12 Transfer theo gói là task kế tiếp,chưa bắt đầu.','GAP12 Transfer theo gói đang trình duyệt.')
    focus='<div class="box"><strong>Đang trình GAP12 · Transfer theo gói</strong><p><a class="start" href="v0.1/REVIEW-TRANSFER.html">Mở so manual / baseline / draft</a> · <a href="v0.1/TRANSFER-GAP12.html">Thử thao tác RAM</a></p><p>34 rule mới,20 data,18 audit,40 states/84 native. SHA-256 trên bytes fixture,dependency/conflict/partial/rollback receipt;chưa ZIP/OEM adapter hoặc storage/hardware thật. Parent C39 vàNM06 giữ nguyên;chưa C40.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
    row=re.search(r'<tr data-id="TRANSFER">.*?</tr>',h,re.S)
    if row:h=h[:row.start()]+row[0].replace('Phác sơ bộ, cần rà tiếp','REVIEW_READY:package/selection/preview/receipt/recovery có scope;source gaps giữ rõ')+h[row.end():]
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if any(e['baseline_id']=='TRANSFER-B01' for e in approved):
    h=h.replace('GAP12 chưa bắt đầu.','GAP12 đã chốt C40.').replace('GAP12 Transfer theo gói là task kế tiếp,chưa bắt đầu.','GAP12 Transfer đã chốt C40;GAP13 theo checkpoint hiện hành.')
    focus='<div class="box"><strong>GAP12 đã chốt C40 / TRANSFER-B01.</strong> <a href="../approved/TRANSFER/B01/REVIEW.html">Mở bản chốt Transfer</a><p>34 rule,20 data,18 audit,84native giữ byte.12/42 task thiết kế DONE;GAP13 Backup/Restore theo checkpoint hiện hành. Source/OEM/parser/storage/hardware giữ giới hạn.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if any(e['id']=='BACKUP-RESTORE' for e in pending):
    focus='<div class="box"><strong>Đang trình GAP13 · Backup / Restore cấu hình máy</strong><p><a class="start" href="v0.1/REVIEW-BACKUP-RESTORE.html">Mở so manual / active / draft</a> · <a href="v0.1/BACKUP-RESTORE-GAP13.html">Thử RAM</a></p><p>32 rule mới,18 data,16 audit,40 states/84 native. Dry-run/same-machine/Service/preimage/rollback/restart/post-verify là target proposals;opaque DEMO config,không parameter thật hoặccontroller write. Parent/C40 giữ nguyên;chưa C41.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
    row=re.search(r'<tr data-id="BACKUP-RESTORE">.*?</tr>',h,re.S)
    if row:h=h[:row.start()]+row[0].replace('Phác sơ bộ, cần rà tiếp','REVIEW_READY:Service/binding/hash/dry-run/preimage/receipt/activation có scope,source gaps giữ rõ')+h[row.end():]
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if any(e['baseline_id']=='BACKUP-RESTORE-B01' for e in approved):
    h=h.replace('12/42 task thiết kế DONE;GAP13 Backup/Restore theo checkpoint hiện hành.','12/42 task tại C40 (lịch sử);GAP13 đã chốt C41.')
    focus='<div class="box"><strong>GAP13 đã chốt C41 / BACKUP-RESTORE-B01.</strong> <a href="../approved/BACKUP-RESTORE/B01/REVIEW.html">Mở bản chốt Backup / Restore</a><p>32 rule,18data,16audit,84native giữ byte.13/42 task thiết kế DONE;source/auth/storage/controller/hardware giữ giới hạn.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
if any(e['id']=='INFORMATION' for e in pending):
    focus='<div class="box"><strong>Đang trình GAP14 · Information / Thông tin hệ thống</strong><p><a class="start" href="v0.1/REVIEW-INFORMATION.html">Mở so manual / active / draft</a> · <a href="v0.1/INFORMATION-GAP14.html">Thử RAM chỉ đọc</a></p><p>24 rule mới,11 field,12 audit,24 states/52 native. Phiên bản theo owner,capability khai báo/báo về,unknown/stale/unavailable có provenance. DEMO,không lấy dữ liệu host. Chưa C42.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
    row=re.search(r'<tr data-id="INFORMATION">.*?</tr>',h,re.S)
    if row:h=h[:row.start()]+row[0].replace('Phác sơ bộ, cần rà tiếp','REVIEW_READY:version/capability/provenance/quality/read-refresh/return;source gaps giữ rõ')+h[row.end():]
    (F/'INDEX.html').write_text(h,encoding='utf-8')
elif any(e['baseline_id']=='BACKUP-RESTORE-B01' for e in approved):
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if any(e['baseline_id']=='INFORMATION-B01' for e in approved):
    h=h.replace('13/42 task thiết kế DONE;source/auth/storage/controller/hardware giữ giới hạn.','13/42 task tại C41 (lịch sử);GAP14 đã chốt C42.')
    focus='<div class="box"><strong>GAP14 đã chốt C42 / INFORMATION-B01.</strong> <a href="../approved/INFORMATION/B01/REVIEW.html">Mở bản chốt Information</a><p>24rule,11fields,12audit,52native giữ byte.14/42task thiết kế DONE;production provider/auth/controller/hardware giữ giới hạn.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
if any(e['id']=='STATISTICS' for e in pending):
    focus='<div class="box"><strong>Đang trình GAP15 · Statistics / Thống kê máy</strong><p><a class="start" href="v0.1/REVIEW-STATISTICS.html">Mở so manual / active / draft</a> · <a href="v0.1/STATISTICS-GAP15.html">Thử RAM</a></p><p>32rule mới,16data,14audit,32states/68native. Lifetime/kỳ/session,completed cycle/duration,volatile/checkpoint/powerloss vàService/confirmed period-only reset. Pump N/A cho servo điện;không reset lifetime hoặcpart progress. Chưa C43.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
    row=re.search(r'<tr data-id="STATISTICS">.*?</tr>',h,re.S)
    if row:h=h[:row.start()]+row[0].replace('Phác sơ bộ, cần rà tiếp','REVIEW_READY:metrics/event/durability/reset/unknown có scope;production source/journal/auth chưa kiểm')+h[row.end():]
    (F/'INDEX.html').write_text(h,encoding='utf-8')
elif any(e['baseline_id']=='INFORMATION-B01' for e in approved):
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if any(e['baseline_id']=='STATISTICS-B01' for e in approved):
    focus='<div class="box"><strong>GAP15 đã chốt C43 / STATISTICS-B01.</strong> <a href="../approved/STATISTICS/B01/REVIEW.html">Mở bản chốt Statistics</a><p>32rule,16data,14audit,68native giữ byte.15/42task thiết kế DONE;production provider/auth/journal/controller/hardware giữ giới hạn.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
if any(e['id']=='SERVICE-LOGS' for e in pending):
    focus='<div class="box"><strong>Đang trình GAP16 · Service Logs / Nhật ký chẩn đoán</strong><p><a class="start" href="v0.1/REVIEW-SERVICE-LOGS.html">Mở so source / active / target adaptation</a> · <a href="v0.1/SERVICE-LOGS-GAP16.html">Thử RAM</a></p><p>36rule mới,18data,14audit,32states/68native. OEM Logs destination vẫn thiếu;NM10 OPEN/HOLD giữ nguyên. Snapshot/filter/UTC/severity/source/detail,PB12 context read-only,redaction vàexact-ID retention/export/delete/reconcile. Chưa C44.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
    row=re.search(r'<tr data-id="SERVICE-LOGS">.*?</tr>',h,re.S)
    if row:h=h[:row.start()]+row[0].replace('Phác sơ bộ, cần rà tiếp','REVIEW_READY:target adaptation,source gap giữ rõ;production collector/auth/storage/export chưa kiểm')+h[row.end():]
    (F/'INDEX.html').write_text(h,encoding='utf-8')
elif any(e['baseline_id']=='STATISTICS-B01' for e in approved):
    (F/'INDEX.html').write_text(h,encoding='utf-8')
if any(e['baseline_id']=='SERVICE-LOGS-B01' for e in approved):
    focus='<div class="box"><strong>GAP16 đã chốt C44 / SERVICE-LOGS-B01.</strong> <a href="../approved/SERVICE-LOGS/B01/REVIEW.html">Mở bản chốt Service Logs</a><p>36 rule,18 data,14 audit,68 native nguyên byte.16/42 task thiết kế DONE;production collector/auth/journal/storage/hardware giữ giới hạn.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
if any(e['id']=='PARAMETERS-QUIT' for e in pending):
    focus='<div class="box"><strong>Đang trình GAP17 · Parameters / Quit</strong><p><a class="start" href="v0.1/REVIEW-PARAMETERS.html">Mở so source / active / target proposals</a> · <a href="v0.1/PARAMETERS-GAP17.html">Thử RAM</a></p><p>40 rule,20 data,16 audit,32 states/68 native. Parameters thật NO_SCHEMA/khóa;DEMO editor thử Service/validation/diff/Save receipt/runtime/restart. Quit từ root Menu kiểm dirty theo owner,Stopped,pending jobs,trả quyền rồi lifecycle;khác Stop máy. NM03/NM07 OPEN/HOLD giữ nguyên;chưa C45,không controller write hoặc OS close thật.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
    row=re.search(r'<tr data-id="PARAMETERS-QUIT">.*?</tr>',h,re.S)
    if row:h=h[:row.start()]+row[0].replace('Phác sơ bộ, cần rà tiếp','REVIEW_READY:Service edit/Save/Cancel và Quit có scope;real schema/auth/lifecycle adapters chưa kiểm')+h[row.end():]
if any(e['baseline_id']=='PARAMETERS-QUIT-B01' for e in approved):
    focus='<div class="box"><strong>GAP17 đã chốt C45 / PARAMETERS-QUIT-B01.</strong> <a href="../approved/PARAMETERS-QUIT/B01/REVIEW.html">Mở bản chốt Parameters / Quit</a><p>40 rule,20 data,16 audit,68 native nguyên byte.17/42 task đã chốt thiết kế. <a href="../plan-remaining-gaps-batch-review.md">Đánh giá gom 25 GAP còn lại để trình chung</a>;đây là đánh giá kế hoạch,chưa là bộ draft còn lại đã hoàn tất hoặc được duyệt. NM03/NM07 OPEN/HOLD và mọi technical gate giữ nguyên.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
    if not pending:h=h.replace('<a class="start" href="'+first+'">Tiếp tục bản nháp kế tiếp</a>','<a class="start" href="../plan-remaining-gaps-batch-review.md">Xem đánh giá đợt draft kế tiếp</a>')
if any(e['id']=='GAP18-42-BATCH' for e in pending):
    focus='<div class="box"><strong>Đang trình duyệt bộ gộp GAP18–42 · 25 GAP còn lại (Revision D01)</strong><p><a class="start" href="v0.1/REVIEW-GAP18-42.html">Mở bộ review tổng hợp GAP18–42</a> · <a href="v0.1/GAP18-42-EXPLORER.html">Mở RAM Contract Explorer</a></p><p>25 GAP (150 rules, 200 data fields, 54 tài liệu canonical, 110 ca acceptance NOT_RUN, 28 RAM contract tests PASS). 7 GAP thiết kế/nghiên cứu/nền tảng (18–22, 24, 28), 5 GAP kế hoạch/tiêu chí (23, 25–27, 41), 12 nhánh giữ DEFERRED (29–40) và 1 khung phần cứng riêng (42). Chưa code sản phẩm; 28 active baselines C45 giữ nguyên.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
    row=re.search(r'<tr data-id="GAP18-42-BATCH">.*?</tr>',h,re.S)
    if row:h=h[:row.start()]+row[0].replace('Phác sơ bộ, cần rà tiếp','REVIEW_READY (D01): 25 GAP / 150 rules / 200 fields / 54 docs / 28 RAM tests PASS; 110 acceptance NOT_RUN; 29–40 DEFERRED')+h[row.end():]
if any(e['baseline_id']=='GAP18-42-BATCH-B01' for e in approved):
    focus='<div class="box"><strong>GAP18–42 đã chốt C46 / GAP18-42-BATCH-B01 · Hoàn tất giai đoạn Inspire.</strong> <a class="start" href="../approved/GAP18-42-BATCH/B01/REVIEW.html">Mở bản chốt GAP18–42</a> · <a href="../approved/GAP18-42-BATCH/B01/explorer.html">Mở RAM Explorer</a><p>25 GAP, 150 rules, 200 data fields, 54 tài liệu canonical và 110 ca acceptance (NOT_RUN) đã đóng băng. 29/29 active baselines; 0 mục chờ duyệt; 24/42 task thiết kế/nghiên cứu DONE; 5 task thực thi (23, 25–27, 41) chốt plan/NOT_RUN; 12 option (29–40) giữ DEFERRED; GAP42 khung phần cứng riêng. Bước kế tiếp: thảo luận phương án code.</p></div>'
    h=h.replace('<div class="box">',focus+'<div class="box">',1)
    if not pending:
        h=h.replace('Không có delta đang chờ duyệt. GAP11 đã chốt C39;GAP12 đã chốt C40.','Không có mục đang chờ duyệt — đã hoàn tất toàn bộ giai đoạn inspire tại C46 (29 active baselines).')
(F/'INDEX.html').write_text(h,encoding='utf-8')
print(json.dumps({'status':'BUILT','pending_items':len(pending),'approved_items':len(approved),'index':str(F/'INDEX.html')},ensure_ascii=False))
