"""Freeze the exact five task05 child scopes, then activate all five in one registry update."""
from pathlib import Path
from html import escape
import copy,hashlib,json,re,sys,os
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/pb11-gap05';REG=D/'APPROVALS.md'
IDS=['PB11-P1','PB11-P2','PB11-P3','PB11-P4','PB11-CLOCK'];COMMON=D/'approved/PB11-P1/B02'
DEC='C33';APR='APR-023';DATE='2026-11-10';EVIDENCE='duyệt PP-GAP-05 và tiếp tục gap tiếp theo'
PAT=r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(\s*```)'
read=lambda p:json.loads(p.read_text(encoding='utf-8'));sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest().upper()
def write(p,s):
 p.parent.mkdir(parents=True,exist_ok=True)
 with p.open('x',encoding='utf-8') as f:f.write(s)
def jw(p,x):write(p,json.dumps(x,ensure_ascii=False,indent=2)+'\n')
def freeze(src,p):
 p.parent.mkdir(parents=True,exist_ok=True)
 with p.open('xb') as f:f.write(src.read_bytes())
 assert sha(src)==sha(p)
def registry():
 s=REG.read_text(encoding='utf-8');m=re.search(PAT,s,re.S);return s,m,json.loads(m[2])
def rel(p,base=COMMON):return os.path.relpath(p,base).replace('\\','/')
def screen_of(state):
 if state in ['p1','p1-unloaded','force-policy','bdc-info','clean-confirm','cleaning','clean-done','menu','return-status']:return 'PB11-P1'
 if state in ['p2','retract-edit','reindex-info','usb-info','touch-info','pinch-info','up-policy','dirty-guard','save-failed','stale','role-revoked']:return 'PB11-P2'
 if state in ['p3','counter-edit','lfirst-info','recalc-info','retract-sequence']:return 'PB11-P3'
 if state in ['p4','directory-edit','directory-unavailable','obscured-info']:return 'PB11-P4'
 return 'PB11-CLOCK'
def stage():
 s,m,reg=registry();d=read(W/'PREFERENCES_REVIEW.json');v=read(A/'FINAL_VALIDATION.json')
 assert d['task_id']=='PB-GAP-05' and d['review_status']=='NOT_REVIEWED' and d['readiness']=='REVIEW_READY' and v['status']=='PASS'
 assert not any(x['decision']==DEC for x in reg['history'])
 for sid in IDS:assert next(x for x in reg['screens'] if x['id']==sid)['baseline_id']==sid+'-B01' and not (D/'approved'/sid/'B02').exists()
 for p in ['PREFERENCES_REVIEW.json','REVIEW-PREFERENCES.html']:assert sha(W/p)==v['evidence_hashes']['docs/drafts/v0.1/'+p].upper()
 assert read(A/'MODEL_VALIDATION.json')['pass']==32 and read(A/'BROWSER_VALIDATION.json')['review_checked']
 for im in d['native_images']:assert sha(W/im['path'])==im['sha256'].upper()
 for src in d['sources']:assert sha(D/src['path'])==src['sha256'].upper()
 prior={p.relative_to(D).as_posix():sha(p) for p in (D/'approved').rglob('*') if p.is_file()};assert len(prior)==1474
 funcs=[]
 for f in d['functions']:
  x=copy.deepcopy(f);x['presented_contract']=copy.deepcopy(f);x['prototype_current_behavior_is_approved']=False;x['status']='APPROVED';x['review_status']='APPROVED'
  if f['delta_kind']=='INHERITED':
   old=next(y for y in read(D/'approved'/f['screen_id']/'B01/BASELINE.json')['functions'] if y['id']==f['id']);assert f['target_rule']==old['target_rule'];x['decision']=old['decision'];x['inherited_from']=f['screen_id']+'-B01'
  else:x.update(decision='APPROVED_DESIGN_C33',implementation_gate='DESIGN_ONLY_DEPENDENCIES_REMAIN')
  funcs.append(x)
 # One immutable shared viewer lives inside P1; every child has its own manifest/scope/images.
 COMMON.mkdir(parents=True)
 for im in d['native_images']:freeze(W/im['path'],COMMON/'ui'/Path(im['path']).name)
 mapping={}
 for src in d['sources']:
  if src['path'].endswith('.png'):
   dst='sources/'+src['id']+'.png';freeze(D/src['path'],COMMON/dst);mapping['../../'+src['path']]=dst
 for sc in d['screens']:
  if sc['crop']:
   name=sc['page']+'-manual-crop.png';freeze(A/name,COMMON/'sources'/name);mapping['assets/pb11-gap05/'+name]='sources/'+name
 for name in ['model.js','panel.js','panel.css','policies.js']:freeze(A/name,COMMON/'assets/pb11-gap05'/name)
 write(COMMON/'PREFERENCES-GAP05.html',(W/'PREFERENCES-GAP05.html').read_text(encoding='utf-8').replace('href="REVIEW-PREFERENCES.html"','href="REVIEW.html"'))
 for n in ['PREFERENCES_REVIEW.json','PREFERENCES_REVIEW.md','PB11_GAP05_WORK_PLAN.md','PB11_GAP05_MANUAL_AUDIT.json']:freeze(W/n,COMMON/'provenance'/n)
 freeze(W/'REVIEW-PREFERENCES.html',COMMON/'provenance/PRESENTED_REVIEW.html.txt')
 for n in ['FINAL_VALIDATION.json','MODEL_VALIDATION.json','BROWSER_VALIDATION.json','CAPTURES.json','HOTSPOTS.json','VISUAL_REVIEW.json','VISUAL_REVIEW.md','TDD_RED.log','TDD_GREEN.log','NUMERIC_RED.log','POLICIES.json']:freeze(A/n,COMMON/'provenance'/n)
 freeze(REG,COMMON/'provenance/APPROVALS_BEFORE_C33.md');jw(COMMON/'provenance/PRIOR_APPROVED.json',prior)
 approved=copy.deepcopy(d);approved.update(review_status='APPROVED',readiness='APPROVED',decision=DEC,functions=funcs,scope_note='C33 approves these five child packages only; this aggregate is frozen viewer context, not a separate registry.');jw(COMMON/'TASK05_REVIEW.json',approved)
 write(COMMON/'TASK05_SCOPE.md','# PB-GAP-05 — đã duyệt C33\n\nUser: “'+EVIDENCE+'”. PP-GAP-05 được hiểu là PB-GAP-05 đúng dossier vừa trình.\n\nNăm child P1/P2/P3/P4/Clock lên B02; parent/P5/P6 và mọi baseline khác giữ nguyên.51rule(18inherited/23changed/10new),34data,41audit,34case,68native giữ nguyên byte. Nhãn chưa duyệt trong raster/prototype là bản chụp trước approval, không render lại. Không duyệt prototype-as-is, sản phẩm, engine hoặc hardware.\n\n'+''.join('## '+f['screen_id']+' / '+f['id']+' — '+f['title']+'\n\n'+f['target_rule']+'\n\n' for f in funcs))
 html=(W/'REVIEW-PREFERENCES.html').read_text(encoding='utf-8')
 for src,dst in mapping.items():html=html.replace(src,dst)
 html=html.replace('assets/pb11-gap05/','ui/')
 for n in ['MODEL_VALIDATION.json','BROWSER_VALIDATION.json','CAPTURES.json','HOTSPOTS.json','VISUAL_REVIEW.md']:html=html.replace('ui/'+n,'provenance/'+n)
 for src in d['sources']:
  if src['path'].endswith('.png'):html=html.replace('"../../'+src['path']+'"','"sources/'+src['id']+'.png"')
 for e in reg['screens']:
  oldroot='../../'+str(Path(e['baseline']).parent).replace('\\','/')+'/'
  html=html.replace(oldroot+'SPEC.md',rel(D/Path(e['baseline']).parent/'SPEC.md'))
 html=html.replace('href="PREFERENCES_REVIEW.md"','href="TASK05_SCOPE.md"').replace('href="PREFERENCES_REVIEW.json"','href="TASK05_REVIEW.json"').replace('href="PB11_GAP05_WORK_PLAN.md"','href="provenance/PB11_GAP05_WORK_PLAN.md"').replace('href="../INDEX.html"','href="../../../drafts/INDEX.html"')
 html=re.sub(r'<a href="REVIEW-PREFERENCES-C20-COMPANION.html#[^"]+">Companion lịch sử C20</a> chỉ tra ảnh cũ, không chọn baseline.','Các scope C20 xem package riêng đã liên kết.',html)
 html=html.replace('<strong>Delta chưa duyệt.</strong> PB11-P1-B01/C19 và P2–P4/Clock-B01/C20 vẫn active.','<strong>Đã chốt C33.</strong> P1–P4/Clock chọn B02 riêng từng child; C19/C20 là lịch sử.').replace('Đang trình51rule','Đã duyệt51rule').replace('delta chưa duyệt','native chốt C33').replace('23rule thay đổi và10mới chưa duyệt.','23rule thay đổi và10mới đã duyệt trong phạm vi C33.')
 # Dynamic language switches use frozen sources, never a draft or active selection guessed by filename.
 for sc in d['screens']:
  for lang,src in sc['baseline_images'].items():html=html.replace('../../'+src,'sources/'+sc['id']+'-'+lang+'.png')
 write(COMMON/'REVIEW.html',html)
 for sid in IDS:
  P=D/'approved'/sid/'B02';P.mkdir(parents=True,exist_ok=True);base=sid+'-B02';page=next(sc['page'] for sc in d['screens'] if sc['id']==sid);own=[f for f in funcs if f['screen_id']==sid];variants=[]
  for im in d['native_images']:
   if screen_of(im['state'])!=sid:continue
   dst='ui/'+Path(im['path']).name
   if sid!='PB11-P1':freeze(W/im['path'],P/dst)
   variants.append({**im,'path':dst,'sha256':im['sha256'].upper()})
  ids=[f['id'] for f in own];scope=dict(screen_id=sid,baseline_id=base,supersedes=sid+'-B01',decision=DEC,decision_id=APR,date=DATE,user_statement=EVIDENCE,statement_alias='PP-GAP-05 means the presented PB-GAP-05',scope='Task05 child '+sid+' only: layout and recorded function/data/navigation/acceptance proposals with retained dependencies. Other child scopes have separate C33 packages.',approved_function_ids=ids,counts=dict(functions=len(own),native_images=len(variants)),reviewed_dossier_sha256=sha(W/'PREFERENCES_REVIEW.json'),reviewed_html_sha256=sha(W/'REVIEW-PREFERENCES.html'),retained_limits=d['open_items'],destination_screen_layouts_approved=False,implementation_verified=False,hardware_authorized=False,full_manual_parity=False,product_acceptance='60 NOT_RUN')
  jw(P/'APPROVAL_SCOPE.json',scope);jw(P/'FUNCTIONS.json',dict(screen_id=sid,baseline_id=base,functions=own,approved_function_ids=ids,unreviewed_function_ids=[]));jw(P/'UI_VARIANTS.json',variants)
  jw(P/'DATA_SOURCES.json',dict(status='APPROVED_DESIGN_C33',fields=[r for r in d['data'] if r['page']==page],mapping_verified=False));jw(P/'MANUAL_AUDIT.json',dict(items=[x for x in d['manual_audit'] if x['function_id'] in ids],full_manual_parity=False));jw(P/'ACCEPTANCE.json',dict(criteria=[x for x in d['scenarios'] if screen_of(x['state'])==sid],product_acceptance='60 NOT_RUN'))
  jw(P/'REVIEW.json',dict(schema_version=1,screen_id=sid,baseline_id=base,decision=DEC,review_status='APPROVED',functions=own,native_images=variants,scope=scope,shared_frozen_comparison=rel(COMMON/'REVIEW.html',P)+'#'+sid))
  spec='# '+base+' — C33 đã duyệt\n\nUser: “'+EVIDENCE+'”.\n\n'+scope['scope']+'\n\n[So manual/bản chốt]('+rel(COMMON/'REVIEW.html',P)+'#'+sid+') · [68native/51rule theo năm scope]('+rel(COMMON/'TASK05_SCOPE.md',P)+') · [Scope](APPROVAL_SCOPE.json)\n\nKhông duyệt prototype-as-is hoặc sản phẩm/engine/storage/auth/router/RTC/controller/hardware. Các target proposals task05 nay đã được duyệt thiết kế đúng phạm vi; source gaps và dependencies còn mở.\n\n'
  for f in own:spec+='## '+f['id']+' — '+f['title']+'\n\n'+f['target_rule']+'\n\nGate: '+f['implementation_gate']+'\n\n'
  spec+='## Giới hạn giữ lại\n\n'+'\n'.join('- '+x for x in d['open_items'])+'\n';write(P/'SPEC.md',spec)
  if sid!='PB11-P1':
   pic='ui/'+page+'-vi.png';write(P/'REVIEW.html','<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>'+base+' / C33</title><style>body{font:18px/1.6 Segoe UI,Arial;background:#edf3f1;color:#214951;max-width:1250px;margin:24px auto;padding:20px}img{width:100%}a{color:#126575}</style><h1>'+base+' · đã duyệt C33</h1><p>'+escape(scope['scope'])+'</p><p><a href="'+rel(COMMON/'REVIEW.html',P)+'#'+sid+'">So manual ↔ baseline ↔ bản chốt</a> · <a href="SPEC.md">Rule đã chốt</a> · <a href="'+rel(COMMON/'PREFERENCES-GAP05.html',P)+'?state='+page+'">Mẫu RAM đã giữ</a></p><img src="'+pic+'" alt="'+base+' VI native đã chốt"><p>Ảnh giữ nguyên byte trước approval; mọi giới hạn theo SPEC. Không là nghiệm thu sản phẩm/hardware.</p></html>')
  manifest=dict(baseline_id=base,screen_id=sid,date=DATE,supersedes=sid+'-B01',approval=dict(layout='APPROVED',function_map='APPROVED',logical_data='APPROVED',decision=DEC,evidence=EVIDENCE,scope=scope['scope'],destination_screen_layouts_approved=False),functions=own,function_inventory=ids,approved_function_ids=ids,unreviewed_function_ids=[],design_review_complete=True,full_manual_parity=False,implementation_verified=False,hardware_authorized=False,product_acceptance='60 NOT_RUN',sources=[dict(path=x['path'],sha256=x['sha256'].upper()) for x in d['sources']],artifacts=[dict(path=p.relative_to(P).as_posix(),sha256=sha(p)) for p in sorted(P.rglob('*')) if p.is_file()]);jw(P/'BASELINE.json',manifest)
 assert all(sha(D/p)==v for p,v in prior.items()) and REG.read_text(encoding='utf-8')==s
 print(json.dumps(dict(status='STAGED',decision=DEC,child_packages=5,functions=51,native_images=68,prior_approved_unchanged=1474)))
def activate():
 s,m,reg=registry();assert not any(x['decision']==DEC for x in reg['history']);assert read(A/'C33_PACKAGE_BROWSER.json')['status']=='PASS'
 assert s==(COMMON/'provenance/APPROVALS_BEFORE_C33.md').read_text(encoding='utf-8')
 for p,h in read(COMMON/'provenance/PRIOR_APPROVED.json').items():assert sha(D/p)==h
 for sid in IDS:
  P=D/'approved'/sid/'B02';b=read(P/'BASELINE.json');e=next(e for e in reg['screens'] if e['id']==sid);assert e['baseline_id']==sid+'-B01'
  for a in b['artifacts']:assert sha(P/a['path'])==a['sha256']
  old=e['baseline_id'];e.update(baseline_id=sid+'-B02',baseline=f'approved/{sid}/B02/BASELINE.json',manifest_sha256=sha(P/'BASELINE.json'),approved_function_ids=b['function_inventory'],unreviewed_function_ids=[],design_review_complete=True,full_manual_parity=False,scope=b['approval']['scope'],open_items=[f['id'] for f in b['functions'] if f['decision'].startswith('OPEN')],technical_dependency_function_ids=[f['id'] for f in b['functions'] if f['implementation_gate']!='NONE'])
  s=s.replace('| '+sid+' | '+e['name']+' | APPROVED | APPROVED | '+old+' |','| '+sid+' | '+e['name']+' | APPROVED | APPROVED | '+e['baseline_id']+' |',1)
 reg['history'].append(dict(id=APR,decision=DEC,screen=', '.join(IDS),baseline_ids=[sid+'-B02' for sid in IDS],date=DATE,evidence=EVIDENCE,scope='PB-GAP-05 exact five child scopes;51rules/34data/41audit/34cases/68native unchanged. No cascade to parent,P5/P6 or other pages.'))
 reg['draft_reviews']=[x for x in reg['draft_reviews'] if x['screen_id'] not in IDS];reg['updated']=DATE
 m=re.search(PAT,s,re.S);s=s[:m.start(2)]+json.dumps(reg,ensure_ascii=False,indent=2)+s[m.end(2):]
 s=re.sub(r'## Delta đang trình — PB-GAP-05.*?(?=## Bản đang có hiệu lực)','## Preferences P1–P4 / Clock — đã duyệt C33, 10/11/2026\n\n- User: “'+EVIDENCE+'”. Năm child chọn B02 riêng; [so ảnh chốt](approved/PB11-P1/B02/REVIEW.html).51rule(18inherited/23changed/10new),34data,41audit,34case và68native nguyên byte.\n- Target proposals đã duyệt đúng scope; nguồn bị che và dependencies engine/máy/storage/RTC/auth vẫn giữ. Parent/P5/P6 và các package cũ bất biến. Full manual parity=false,60product acceptance NOT_RUN.\n- Task05 DONE thiết kế; user giao tiếp PB-GAP-06 — P5/P6 cấu hình cột và nút.\n\n',s,flags=re.S);REG.write_text(s,encoding='utf-8');print(json.dumps(dict(status='ACTIVATED',decision=DEC,child_packages=5,functions=51)))
if __name__=='__main__':
 if sys.argv[1:]==['--stage']:stage()
 elif sys.argv[1:]==['--activate']:activate()
 else:raise SystemExit('Use --stage, verify immutable packages, then --activate')
