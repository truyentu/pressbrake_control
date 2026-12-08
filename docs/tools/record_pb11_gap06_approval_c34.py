"""Freeze the reviewed task06 P5/P6 and scoped PB03 integration, then activate all five in one registry update."""
from pathlib import Path
from html import escape
import copy,hashlib,json,re,sys,os
R=Path(__file__).resolve().parents[2];D=R/'docs';W=D/'drafts/v0.1';A=W/'assets/pb11-gap06';REG=D/'APPROVALS.md'
IDS=['PB11-P5','PB11-P6','PB03'];COMMON=D/'approved/PB11-P5/B02'
DEC='C34';APR='APR-024';DATE='2026-11-10';EVIDENCE='ok,duyệt PB-GAP-06 P5/P6,gap tiếp theo'
RECOVER='--resume-stage' in sys.argv
PAT=r'(<!-- APPROVAL_REGISTRY -->\s*```json\s*)(.*?)(\s*```)'
read=lambda p:json.loads(p.read_text(encoding='utf-8'));sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest().upper()
def write(p,s):
 if p.exists():
  assert RECOVER and p.read_text(encoding='utf-8')==s, str(p)+' existing content mismatch';return
 p.parent.mkdir(parents=True,exist_ok=True)
 with p.open('x',encoding='utf-8') as f:f.write(s)
def jw(p,x):write(p,json.dumps(x,ensure_ascii=False,indent=2)+'\n')
def freeze(src,p):
 data=src.read_bytes()
 if p.exists():
  assert RECOVER and p.read_bytes()==data,str(p)+' existing bytes mismatch';return
 p.parent.mkdir(parents=True,exist_ok=True)
 with p.open('xb') as f:f.write(data)
 assert sha(src)==sha(p)
def registry():
 s=REG.read_text(encoding='utf-8');m=re.search(PAT,s,re.S);return s,m,json.loads(m[2])
def rel(p,base=COMMON):return os.path.relpath(p,base).replace('\\','/')
def screen_of(state):
 if state in ['buttons','button-add','button-limit','button-reset','button-delete','shortcut-capacity','blocked','deferred','buttons-changed']:return 'PB11-P6'
 if state in ['list','list-tools','return','caller-stale']:return 'PB03'
 return 'PB11-P5'
def page_of(sid):return {'PB11-P5':'columns','PB11-P6':'buttons','PB03':'list'}[sid]
def stage():
 s,m,reg=registry();d=read(W/'PREFERENCES_REVIEW.json');v=read(A/'FINAL_VALIDATION.json')
 assert d['task_id']=='PB-GAP-06' and d['review_status']=='NOT_REVIEWED' and d['readiness']=='REVIEW_READY' and v['status']=='PASS'
 assert not any(x['decision']==DEC for x in reg['history'])
 for sid in IDS:assert next(x for x in reg['screens'] if x['id']==sid)['baseline_id']==sid+'-B01' and (not (D/'approved'/sid/'B02').exists() or (RECOVER and not (D/'approved'/sid/'B02/BASELINE.json').exists()))
 for p in ['PREFERENCES_REVIEW.json','REVIEW-PREFERENCES.html']:assert sha(W/p)==v['evidence_hashes']['docs/drafts/v0.1/'+p].upper()
 assert read(A/'MODEL_VALIDATION.json')['pass']==35 and read(A/'BROWSER_VALIDATION.json')['review_checked']
 for im in d['native_images']:assert sha(W/im['path'])==im['sha256'].upper()
 for src in d['sources']:assert sha(D/src['path'])==src['sha256'].upper()
 prior={p:h.upper() for p,h in read(A/'BEFORE.json')['approved'].items()};assert len(prior)==1690 and all(sha(D/p)==h for p,h in prior.items())

 funcs=[]
 for f in d['functions']:
  x=copy.deepcopy(f);x['presented_contract']=copy.deepcopy(f);x['prototype_current_behavior_is_approved']=False;x['status']='APPROVED';x['review_status']='APPROVED'
  if f['delta_kind']=='INHERITED':
   old=next(y for y in read(D/'approved'/f['screen_id']/'B01/BASELINE.json')['functions'] if y['id']==f['id']);assert f['target_rule']==old['target_rule'];x['decision']=old['decision'];x['inherited_from']=f['screen_id']+'-B01'
  else:x.update(decision='APPROVED_DESIGN_C34',implementation_gate='DESIGN_ONLY_DEPENDENCIES_REMAIN')
  funcs.append(x)
 # One immutable shared viewer lives inside P5; every child has its own manifest/scope/images.
 COMMON.mkdir(parents=True,exist_ok=RECOVER)
 for im in d['native_images']:freeze(W/im['path'],COMMON/'ui'/Path(im['path']).name)
 mapping={}
 for src in d['sources']:
  if src['path'].endswith('.png'):
   dst='sources/'+src['id']+'.png';freeze(D/src['path'],COMMON/dst);mapping['../../'+src['path']]=dst
 for name in ['model.js','panel.js','panel.css']:freeze(A/name,COMMON/'assets/pb11-gap06'/name)
 write(COMMON/'PREFERENCES-GAP06.html',(W/'PREFERENCES-GAP06.html').read_text(encoding='utf-8').replace('href="REVIEW-PREFERENCES.html"','href="REVIEW.html"'))
 for n in ['PREFERENCES_REVIEW.json','PREFERENCES_REVIEW.md','PB11_GAP06_WORK_PLAN.md','PB11_GAP06_MANUAL_AUDIT.json']:freeze(W/n,COMMON/'provenance'/n)
 freeze(W/'REVIEW-PREFERENCES.html',COMMON/'provenance/PRESENTED_REVIEW.html.txt')
 for n in ['FINAL_VALIDATION.json','MODEL_VALIDATION.json','BROWSER_VALIDATION.json','CAPTURES.json','HOTSPOTS.json','VISUAL_REVIEW.json','VISUAL_REVIEW.md','TDD_RED.log','TDD_GREEN.log','VALIDATOR_RED.log','PROFILE_RED.log','SCROLL_RED.log','SCROLL_GREEN.log','SELECTION_RED.log','SELECTION_GREEN.log','CONTROL_CONTRACTS.json']:
  if (A/n).is_file():freeze(A/n,COMMON/'provenance'/n)
 jw(COMMON/'provenance/STAGING_RECOVERY.json',dict(reason='Interrupted exclusive-create staging before any BASELINE or registry activation; resumed only after all existing source/native bytes matched. No approved baseline modified.',optional_console_only_logs=[n for n in ['SCROLL_RED.log','SELECTION_RED.log'] if not (A/n).is_file()],empty_failed_open_retained='provenance/SCROLL_RED.log; not test evidence',primary_test_evidence=['MODEL_VALIDATION.json','BROWSER_VALIDATION.json','FINAL_VALIDATION.json']))
 freeze(REG,COMMON/'provenance/APPROVALS_BEFORE_C34.md');jw(COMMON/'provenance/PRIOR_APPROVED.json',prior)
 approved=copy.deepcopy(d);approved.update(review_status='APPROVED',readiness='APPROVED',decision=DEC,functions=funcs,scope_note='C34 approves the exact task06 scope; three packages retain per-screen scope. Aggregate is a frozen viewer, not a registry.');jw(COMMON/'TASK06_REVIEW.json',approved)
 write(COMMON/'TASK06_SCOPE.md','# PB-GAP-06 — đã duyệt C34\n\nUser: “'+EVIDENCE+'”. P5/P6 chọn B02; PB03-B02 chỉ cập nhật config integration đã trình:9changed C26 vàLC07/08,38rule cùng layout ngoài config kế thừa C26.\n\n73rule(38inherited/27changed/8new),16data,27audit,34case,68native mới nguyên byte. Các raster/prototype giữ nhãn trước duyệt. C34 không duyệt prototype-as-is hoặc sản phẩm/engine/auth/storage/router/controller/hardware. OEM max/default/reset/last-view và capability vẫn giữ giới hạn đã ghi.\n\n'+''.join('## '+f['screen_id']+' / '+f['id']+' — '+f['title']+'\n\n'+f['target_rule']+'\n\n' for f in funcs))
 html=(W/'REVIEW-PREFERENCES.html').read_text(encoding='utf-8')
 for src,dst in mapping.items():html=html.replace(src,dst)
 html=html.replace('assets/pb11-gap06/','ui/')
 for n in ['MODEL_VALIDATION.json','BROWSER_VALIDATION.json','CAPTURES.json','HOTSPOTS.json','VISUAL_REVIEW.md','CONTROL_CONTRACTS.json']:html=html.replace('ui/'+n,'provenance/'+n)
 for src in d['sources']:
  if src['path'].endswith('.png'):html=html.replace('"../../'+src['path']+'"','"sources/'+src['id']+'.png"')
 for e in reg['screens']:
  oldroot='../../'+str(Path(e['baseline']).parent).replace('\\','/')+'/'
  html=html.replace(oldroot+'SPEC.md',rel(D/Path(e['baseline']).parent/'SPEC.md')).replace(oldroot+'BASELINE.json',rel(D/e['baseline']))
 html=html.replace('href="PREFERENCES_REVIEW.md"','href="TASK06_SCOPE.md"').replace('href="PREFERENCES_REVIEW.json"','href="TASK06_REVIEW.json"').replace('href="PB11_GAP06_WORK_PLAN.md"','href="provenance/PB11_GAP06_WORK_PLAN.md"').replace('href="../INDEX.html"','href="../../../drafts/INDEX.html"')
 html=re.sub(r'<a href="REVIEW-PREFERENCES-C20-COMPANION.html#[^"]+">Companion lịch sử C20</a> chỉ tra ảnh cũ, không chọn baseline.','Các scope C20 xem package riêng đã liên kết.',html)
 html=html.replace('<strong>Delta chưa duyệt.</strong> P5/P6-B01/C20 và PB03-B01/C26 vẫn active.','<strong>Đã chốt C34.</strong> P5/P6-B02 và phần config integration PB03-B02. C20/C26 là baseline tham chiếu trước delta.').replace('Task05 đã chốt C34 cho năm child khác; không cascade vào task06.','C33 của P1–P4/Clock và parent giữ nguyên.').replace('chưa duyệt','native chốt C34').replace('Scope baseline active','Scope baseline tham chiếu').replace('baseline active','baseline tham chiếu').replace('Contract active','Contract tham chiếu khi trình')
 html=html.replace('"../../approved/PB11-P5/B01/layout-"','"sources/PB11-P5-"').replace('"../../approved/PB11-P6/B01/layout-"','"sources/PB11-P6-"').replace('"../../approved/PB03/B01/ui/overview-"','"sources/C26-overview-"').replace('"../../approved/PB03/B01/ui/"+e.dataset.c26','"sources/C26-"+e.dataset.c26')
 write(COMMON/'REVIEW.html',html)
 for sid in IDS:
  P=D/'approved'/sid/'B02';P.mkdir(parents=True,exist_ok=True);base=sid+'-B02';page=page_of(sid);own=[f for f in funcs if f['screen_id']==sid];variants=[]
  for im in d['native_images']:
   if screen_of(im['state'])!=sid:continue
   dst='ui/'+Path(im['path']).name
   if sid!='PB11-P5':freeze(W/im['path'],P/dst)
   variants.append({**im,'path':dst,'sha256':im['sha256'].upper()})
  ids=[f['id'] for f in own];scope=dict(screen_id=sid,baseline_id=base,supersedes=sid+'-B01',decision=DEC,decision_id=APR,date=DATE,user_statement=EVIDENCE,statement_alias='Approves the task named P5/P6, including only the reviewed PB03 config integration:9changed C26 rules andLC07/08, with38C26 rules unchanged; no whole-page cascade',scope='Task05 child '+sid+' only: layout and recorded function/data/navigation/acceptance proposals with retained dependencies. Other child scopes have separate C34 packages.',approved_function_ids=ids,counts=dict(functions=len(own),new_native_images=len(variants)),reviewed_dossier_sha256=sha(W/'PREFERENCES_REVIEW.json'),reviewed_html_sha256=sha(W/'REVIEW-PREFERENCES.html'),retained_limits=d['open_items'],destination_screen_layouts_approved=False,implementation_verified=False,hardware_authorized=False,full_manual_parity=False,product_acceptance='60 NOT_RUN')
  jw(P/'APPROVAL_SCOPE.json',scope);jw(P/'FUNCTIONS.json',dict(screen_id=sid,baseline_id=base,functions=own,approved_function_ids=ids,unreviewed_function_ids=[]));jw(P/'UI_VARIANTS.json',variants)
  jw(P/'DATA_SOURCES.json',dict(status='APPROVED_DESIGN_C34',fields=d['data'],mapping_verified=False));jw(P/'MANUAL_AUDIT.json',dict(items=[x for x in d['manual_audit'] if x['function_id'] in ids],full_manual_parity=False));jw(P/'ACCEPTANCE.json',dict(criteria=[x for x in d['scenarios'] if screen_of(x['state'])==sid],product_acceptance='60 NOT_RUN'))
  jw(P/'REVIEW.json',dict(schema_version=1,screen_id=sid,baseline_id=base,decision=DEC,review_status='APPROVED',functions=own,native_images=variants,scope=scope,shared_frozen_comparison=rel(COMMON/'REVIEW.html',P)+'#'+sid))
  spec='# '+base+' — C34 đã duyệt\n\nUser: “'+EVIDENCE+'”.\n\n'+scope['scope']+'\n\n[So manual/bản chốt]('+rel(COMMON/'REVIEW.html',P)+'#'+sid+') · [68native/51rule theo năm scope]('+rel(COMMON/'TASK06_SCOPE.md',P)+') · [Scope](APPROVAL_SCOPE.json)\n\nKhông duyệt prototype-as-is hoặc sản phẩm/engine/storage/auth/router/RTC/controller/hardware. Các target proposals task06 nay đã được duyệt thiết kế đúng phạm vi; source gaps và dependencies còn mở.\n\n'
  for f in own:spec+='## '+f['id']+' — '+f['title']+'\n\n'+f['target_rule']+'\n\nGate: '+f['implementation_gate']+'\n\n'
  spec+='## Giới hạn giữ lại\n\n'+'\n'.join('- '+x for x in d['open_items'])+'\n';write(P/'SPEC.md',spec)
  if sid!='PB11-P5':
   pic='ui/'+page+'-vi.png';write(P/'REVIEW.html','<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>'+base+' / C34</title><style>body{font:18px/1.6 Segoe UI,Arial;background:#edf3f1;color:#214951;max-width:1250px;margin:24px auto;padding:20px}img{width:100%}a{color:#126575}</style><h1>'+base+' · đã duyệt C34</h1><p>'+escape(scope['scope'])+'</p><p><a href="'+rel(COMMON/'REVIEW.html',P)+'#'+sid+'">So manual ↔ baseline ↔ bản chốt</a> · <a href="SPEC.md">Rule đã chốt</a> · <a href="'+rel(COMMON/'PREFERENCES-GAP06.html',P)+'?state='+page+'">Mẫu RAM đã giữ</a></p><img src="'+pic+'" alt="'+base+' VI native đã chốt"><p>Ảnh giữ nguyên byte trước approval; mọi giới hạn theo SPEC. Không là nghiệm thu sản phẩm/hardware.</p></html>')
  inherited_ui=None
  if sid=='PB03':
   oldroot=D/'approved/PB03/B01'
   for oldfile in oldroot.rglob('*'):
    if oldfile.is_file():freeze(oldfile,P/'inherited-c26'/oldfile.relative_to(oldroot))
   oldvariants=read(oldroot/'UI_VARIANTS.json');superseded={'columns','columns-changed','buttons','buttons-graphic','config-limit','config-delete','config-reset','buttons-changed'}
   inherited_ui=[{**im,'path':'inherited-c26/'+im['preview'],'current_layout_scope':'SUPERSEDED_CONFIG_HISTORY' if im['state'] in superseded else 'INHERITED_C26_UNCHANGED_LAYOUT'} for im in oldvariants]
   jw(P/'INHERITED_C26_UI.json',dict(variants=inherited_ui,old_package_sha256=sha(oldroot/'BASELINE.json'),unchanged_function_ids=[f['id'] for f in own if f['delta_kind']=='INHERITED'],scope='Original C26 package copied byte-for-byte. Config editor states are historical, superseded by P5/P6 B02. Other original layout/actions inherit unchanged. Do not replay historical tools.'))
   write(P/'INHERITED_SCOPE.md','# C26 kế thừa trong PB03-B02\n\n38target rules giữ nguyên và bản C26 gốc lưu dưới inherited-c26. Các ảnh config C26 được đánh dấu lịch sử/superseded; P5/P6-B02 và config receipt C34 là chuẩn mới cho phần đó. Những layout/action ngoài config giữ C26; không render lại120native đã duyệt.\n\n'+''.join('- ['+im['id']+']('+im['path']+') — '+im['current_layout_scope']+'\n' for im in inherited_ui))
  manifest=dict(baseline_id=base,screen_id=sid,date=DATE,supersedes=sid+'-B01',approval=dict(layout='APPROVED',function_map='APPROVED',logical_data='APPROVED',decision=DEC,evidence=EVIDENCE,scope=scope['scope'],destination_screen_layouts_approved=False),functions=own,function_inventory=ids,approved_function_ids=ids,unreviewed_function_ids=[],design_review_complete=True,full_manual_parity=False,implementation_verified=False,hardware_authorized=False,product_acceptance='60 NOT_RUN',inherited_ui='INHERITED_C26_UI.json' if sid=='PB03' else None,sources=[dict(path=x['path'],sha256=x['sha256'].upper()) for x in d['sources']],artifacts=[dict(path=p.relative_to(P).as_posix(),sha256=sha(p)) for p in sorted(P.rglob('*')) if p.is_file()]);jw(P/'BASELINE.json',manifest)
 assert all(sha(D/p)==v for p,v in prior.items()) and REG.read_text(encoding='utf-8')==s
 print(json.dumps(dict(status='STAGED',decision=DEC,child_packages=3,functions=73,native_images=68,prior_approved_unchanged=1690)))
def activate():
 s,m,reg=registry();assert not any(x['decision']==DEC for x in reg['history']);assert read(A/'C34_PACKAGE_BROWSER.json')['status']=='PASS'
 assert s==(COMMON/'provenance/APPROVALS_BEFORE_C34.md').read_text(encoding='utf-8')
 for p,h in read(COMMON/'provenance/PRIOR_APPROVED.json').items():assert sha(D/p)==h
 for sid in IDS:
  P=D/'approved'/sid/'B02';b=read(P/'BASELINE.json');e=next(e for e in reg['screens'] if e['id']==sid);assert e['baseline_id']==sid+'-B01'
  for a in b['artifacts']:assert sha(P/a['path'])==a['sha256']
  old=e['baseline_id'];e.update(baseline_id=sid+'-B02',baseline=f'approved/{sid}/B02/BASELINE.json',manifest_sha256=sha(P/'BASELINE.json'),approved_function_ids=b['function_inventory'],unreviewed_function_ids=[],design_review_complete=True,full_manual_parity=False,scope=b['approval']['scope'],open_items=[f['id'] for f in b['functions'] if f['decision'].startswith('OPEN')],technical_dependency_function_ids=[f['id'] for f in b['functions'] if f['implementation_gate']!='NONE'])
  s=s.replace('| '+sid+' | '+e['name']+' | APPROVED | APPROVED | '+old+' |','| '+sid+' | '+e['name']+' | APPROVED | APPROVED | '+e['baseline_id']+' |',1)
 reg['history'].append(dict(id=APR,decision=DEC,screen=', '.join(IDS),baseline_ids=[sid+'-B02' for sid in IDS],date=DATE,evidence=EVIDENCE,scope='PB-GAP-06 P5/P6 and reviewed PB03 config integration only;73rules/16data/27audit/34cases/68native unchanged.38C26 rules and layout outside config inherited. No PB01/PB09 cascade.'))
 reg['draft_reviews']=[x for x in reg['draft_reviews'] if x['screen_id'] not in IDS];reg['updated']=DATE
 m=re.search(PAT,s,re.S);s=s[:m.start(2)]+json.dumps(reg,ensure_ascii=False,indent=2)+s[m.end(2):]
 s=re.sub(r'## Delta đang trình — PB-GAP-06.*?(?=## Bản đang có hiệu lực)','## P5/P6 và config integration — đã duyệt C34, 10/11/2026\n\n- User: “'+EVIDENCE+'”. P5/P6 chọn B02; [so ảnh chốt](approved/PB11-P5/B02/REVIEW.html). PB03-B02 chỉ cập nhật đúng config integration đã trình,9changed/2new và38C26 rules kế thừa nguyên; layout/actions ngoài config giữ C26.\n-73rule(38inherited/27changed/8new),16data,27audit,34case và68native mới nguyên byte. Bản C26 gốc và120native giữ byte trong package PB03-B02, config snapshots cũ ghi superseded/history. Không cascade PB01/PB09.\n- Task06 DONE thiết kế; user giao tiếp PB-GAP-07 — PB01 Numerical và input dùng chung. Full manual parity=false;60product acceptance NOT_RUN, dependencies/hardware giữ nguyên.\n\n',s,flags=re.S);REG.write_text(s,encoding='utf-8');print(json.dumps(dict(status='ACTIVATED',decision=DEC,child_packages=3,functions=73)))
if __name__=='__main__':
 if sys.argv[1:] in [['--stage'],['--resume-stage']]:stage()
 elif sys.argv[1:]==['--activate']:activate()
 else:raise SystemExit('Use --stage, verify immutable packages, then --activate')
