"""Register only GAP14 pending design; never promotes or edits an approved package."""
from pathlib import Path
import json,re
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/information-gap14'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def save(p,x):p.write_text(json.dumps(x,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
p=D/'APPROVALS.md';s=p.read_text(encoding='utf-8');match=re.search(r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(```)',s,re.S);reg=json.loads(match[2]);before=read(A/'BEFORE.json')['registry'];assert reg['history']==before['history']
assert [x for x in reg['screens'] if x['id']!='INFORMATION']==before['screens']
assert reg.get('draft_reviews',[])==before.get('draft_reviews',[])
assert not any(x['id']=='INFORMATION' for x in reg['screens']),'Do not replay draft registration'
reg['screens'].append(dict(id='INFORMATION',name='Information / System versions and capabilities',layout='NOT_REVIEWED',functions='NOT_REVIEWED',baseline_id=None,baseline=None,manifest_sha256=None,approved_function_ids=[],unreviewed_function_ids=[f'IF{i:02}' for i in range(1,25)],readiness='REVIEW_READY',review='drafts/v0.1/REVIEW-INFORMATION.html',scope='GAP14 new destination only;NM08 navigation/return and24 active C41 parent scopes unchanged. Read-only DEMO metadata;production providers/auth/OS/controller/capability unverified.'))
s=s[:match.start(2)]+json.dumps(reg,ensure_ascii=False,indent=2)+'\n'+s[match.end(2):]
row='| INFORMATION | Information / System versions and capabilities | NOT_REVIEWED | NOT_REVIEWED | — |\n'
found=re.search(r'^\| BACKUP-RESTORE \|.*\n',s,re.M);assert found;s=s[:found.end()]+row+s[found.end():]
note='''## GAP14 — Information đang trình thiết kế mới

- User duyệt GAP13 và giao gap kế tiếp. [So manual / active / draft](drafts/v0.1/REVIEW-INFORMATION.html) · [Prototype RAM chỉ đọc](drafts/v0.1/INFORMATION-GAP14.html). INFORMATION mới NOT_REVIEWED/REVIEW_READY, chưa baseline/chưa C42. NM08 chỉ duyệt navigation/return.
- 24 rule mới,11field,12audit,24states/52native VI/EN vàY/Y1Y2. Version owner/provenance,declared/reported capability,unknown/stale/unavailable/role/partial/late receipt được trình riêng. Mọi target values làDEMO,không đọc host Codex. Auth/provider/OS/schema/time/capability máy thật giữ giới hạn.
- 24 active scopes vàmọi package C41/cũ giữ nguyên;13/42 task thiết kế DONE. GAP15 Statistics chưa bắt đầu.60product acceptance NOT_RUN;full_manual_parity=false.

'''
s=s.replace('## Bản đang có hiệu lực',note+'## Bản đang có hiệu lực',1);p.write_text(s,encoding='utf-8')
root=R/'OPEN-REVIEW.html';h=root.read_text(encoding='utf-8');start=h.index('<div class="box"><strong class="badge">GAP13 · Draft đang chờ duyệt');end=h.index('<div class="box"><strong class="badge">GAP12 đã chốt',start)
cards='''<div class="box"><strong class="badge">GAP14 · Draft đang chờ duyệt</strong><h2><a href="docs/drafts/v0.1/REVIEW-INFORMATION.html">Information / Thông tin hệ thống</a></h2><p>24 rule mới,11field,12audit,24states/52native. Phiên bản theo owner,capability khai báo/báo về vàprovenance/quality.</p><p><a href="docs/drafts/v0.1/INFORMATION-GAP14.html">Thử RAM chỉ đọc</a> · <a href="docs/drafts/v0.1/INFORMATION_CONTRACT.md">Contract</a>. Target data DEMO,không suy từ host. NM08/24active scopes giữ nguyên;chưa C42.</p></div><div class="box"><strong class="badge">GAP13 đã chốt C41</strong><h2><a href="docs/approved/BACKUP-RESTORE/B01/REVIEW.html">BACKUP-RESTORE-B01 · Backup / Restore</a></h2><p>32rule,18data,16audit,40states/84native giữ byte. Target proposals đúng bản trình,source/auth/storage/durability/controller/hardware giữ giới hạn.</p></div>'''
h=h[:start]+cards+h[end:];tableend=h.index('</table>');h=h[:tableend]+'<tr><td>BACKUP-RESTORE · Backup / Restore</td><td><a href="docs/approved/BACKUP-RESTORE/B01/REVIEW.html">BACKUP-RESTORE-B01</a></td></tr>'+h[tableend:]
h=h.replace('12/42 task đã chốt thiết kế. GAP11 C39 đã rời pending;GAP12 C40 đã rời pending;GAP13 REVIEW_READY/NOT_REVIEWED.','13/42 task đã chốt thiết kế. GAP13 C41 đã rời pending;GAP14 Information REVIEW_READY/NOT_REVIEWED. GAP15 Statistics chưa bắt đầu.');root.write_text(h,encoding='utf-8')
tasks=read(D/'MANUAL_GAP_TASKS.json');tasks['tasks'][13].update(status='IN_PROGRESS',review_status='VERIFYING_DRAFT',review='docs/drafts/v0.1/REVIEW-INFORMATION.html',dossier='docs/drafts/v0.1/INFORMATION_REVIEW.json');tasks.update(next_task='PB-GAP-14',next_task_note='GAP13 approved C41;GAP14 new Information destination draft in verification,not approved.');save(D/'MANUAL_GAP_TASKS.json',tasks)
print('Registered only pending INFORMATION;24 approved entries andhistory C41 unchanged.')
