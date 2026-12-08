"""Read-only integrity check for the approval registry and active design baselines."""
from pathlib import Path
import hashlib,json,re,sys

def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest().upper()

def verify(root=None):
    root=Path(root or Path(__file__).resolve().parents[1]).resolve()
    errors=[];checks=[]
    def require(ok,message):
        if not ok:errors.append(message)
    def inside(rel):
        p=(root/rel).resolve()
        if not p.is_relative_to(root) or Path(rel).is_absolute():raise ValueError('Path outside docs: '+rel)
        return p
    text=(root/'APPROVALS.md').read_text(encoding='utf-8')
    blocks=re.findall(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)\s*```',text,re.S)
    require(len(blocks)==1,'Expected exactly one authoritative registry block')
    if len(blocks)!=1:return dict(status='FAIL',errors=errors,checked=[])
    registry=json.loads(blocks[0]);entries=registry['screens']
    require(bool(entries) and len({e['id'] for e in entries})==len(entries),'Duplicate/empty screen IDs')
    require(registry['authority']=='APPROVALS.md','Wrong authority file')
    require(registry['approval_is_not_implementation_test'] is True,'Approval/test distinction')
    for entry in entries:
        row='| '+' | '.join([entry['id'],entry['name'],entry['layout'],entry['functions'],entry.get('baseline_id') or '—'])+' |'
        require(row in text,'Visible table does not match registry: '+entry['id'])
        if not entry.get('baseline'):
            require(entry['layout']!='APPROVED' and entry['functions']!='APPROVED','Approval has no active baseline: '+entry['id'])
            continue
        manifest=inside(entry['baseline'])
        require(manifest.exists(),'Missing baseline: '+entry['id'])
        if not manifest.exists():continue
        require(digest(manifest)==entry['manifest_sha256'],'Pinned baseline hash mismatch: '+entry['id'])
        data=json.loads(manifest.read_text(encoding='utf-8'))
        require(data['baseline_id']==entry['baseline_id'],'Baseline ID mismatch')
        require(data['screen_id']==entry['id'],'Screen ID mismatch')
        require(data['approval']['layout']==entry['layout'] and data['approval']['function_map']==entry['functions'],'Approval scope mismatch')
        require(isinstance(data.get('implementation_verified'),bool),'Missing implementation verification status')
        if data.get('implementation_verified'):require(bool(data.get('verification_evidence')),'Verification claim has no evidence')
        for item in data['artifacts']:
            p=(manifest.parent/item['path']).resolve()
            require(p.is_relative_to(manifest.parent.resolve()),'Baseline artifact escapes package')
            require(p.exists(),'Missing approved artifact: '+item['path'])
            if p.exists():require(digest(p)==item['sha256'],'Approved artifact changed: '+item['path'])
        functions=data['functions'];require(len({a['id'] for a in functions})==len(functions),'Duplicate function IDs')
        if entry['functions']=='APPROVED':require(bool(functions),'Approved function map is empty')
        if entry['baseline_id']=='PB01-B01':
            require(len(functions)==49,'PB01-B01 function count')
            require({a['id'] for a in functions if a['audit_status']=='DIFFERENT_ROUTE'}=={'A02','A03','A10','A11'},'PB01-B01 route corrections changed')
        if entry['functions']=='PARTIALLY_APPROVED':
            approved=set(entry.get('approved_function_ids',[]));unreviewed=set(entry.get('unreviewed_function_ids',[]))
            require(bool(approved) and bool(unreviewed) and not approved.intersection(unreviewed),'Invalid partial approval partition')
            require(approved=={a['id'] for a in functions},'Partial approved rule IDs mismatch')
            require(approved==set(data.get('approved_function_ids',[])) and unreviewed==set(data.get('unreviewed_function_ids',[])),'Partial registry/manifest scope mismatch')
            require(approved|unreviewed==set(data.get('function_inventory',[])),'Partial scope does not cover inventory')
            scoped=json.loads((manifest.parent/'FUNCTIONS.json').read_text(encoding='utf-8'))
            require(scoped['functions']==functions and set(scoped['approved_function_ids'])==approved and set(scoped['unreviewed_function_ids'])==unreviewed,'Scoped FUNCTIONS snapshot mismatch')
        if data.get('design_review_complete') is True:
            approved=set(entry.get('approved_function_ids',[]));inventory=set(data.get('function_inventory',[]))
            require(entry['functions']=='APPROVED' and bool(inventory),'Completed design approval state')
            require(approved==inventory=={a['id'] for a in functions}==set(data.get('approved_function_ids',[])),'Completed design inventory mismatch')
            require(entry.get('unreviewed_function_ids')==[] and data.get('unreviewed_function_ids')==[],'Completed design has unreviewed IDs')
            scoped=json.loads((manifest.parent/'FUNCTIONS.json').read_text(encoding='utf-8'))
            require(scoped['functions']==functions and scoped['approved_function_ids']==data['approved_function_ids'] and scoped['unreviewed_function_ids']==[],'Completed FUNCTIONS snapshot mismatch')
        for action in functions:
            require(bool(action['target_rule']) and bool(action['decision']),'Incomplete target rule: '+action['id'])
            if action['decision'].startswith('OPEN'):
                require(action['implementation_gate']=='HOLD_UNRESOLVED_PART','Open item has no gate: '+action['id'])
            require(action['prototype_current_behavior_is_approved'] is False,'Draft behavior incorrectly approved: '+action['id'])
        for source in data['sources']:
            p=inside(source['path']);require(p.exists(),'Missing pinned source')
            if p.exists():require(digest(p)==source['sha256'],'Pinned reference changed: '+source['path'])
        require(data['approval']['destination_screen_layouts_approved'] is False,'Destination approval incorrectly cascaded')
        checks.append({'screen':entry['id'],'baseline':entry['baseline_id'],'artifacts':len(data['artifacts']),'functions':len(functions),'open_items':sum(a['decision'].startswith('OPEN') for a in functions)})
    return dict(status='PASS' if not errors else 'FAIL',authority='APPROVALS.md',screens=len(entries),checked=checks,errors=errors)

if __name__=='__main__':
    try:result=verify(sys.argv[1] if len(sys.argv)>1 else None)
    except Exception as exc:result={'status':'FAIL','errors':[str(exc)]}
    print(json.dumps(result,ensure_ascii=False,indent=2))
    raise SystemExit(result['status']!='PASS')
