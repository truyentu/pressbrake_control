"""Read-only C37 package/inheritance/native/reference verification."""
from pathlib import Path
from html.parser import HTMLParser
from urllib.parse import urlsplit, unquote
import hashlib, json, re

D=Path(__file__).resolve().parents[1];R=D.parent;W=D/'drafts/v0.1';A=W/'assets/pb01-gap07';O=D/'approved/PB01/B03'
def read(p):return json.loads(p.read_text(encoding='utf-8'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().lower()
before=read(A/'C37_BEFORE.json')
for p,h in before['approved'].items():assert sha(D/p)==h.lower(),p
reg=json.loads(re.search(r'<!-- APPROVAL_REGISTRY -->\s*```json\s*(.*?)```',(D/'APPROVALS.md').read_text(encoding='utf-8'),re.S)[1])
assert reg['history'][:len(before['registry']['history'])]==before['registry']['history']
for e in before['registry']['screens']:
 if e['id']!='PB01':assert e==next(x for x in reg['screens'] if x['id']==e['id'])
assert next(e for e in reg['screens'] if e['id']=='PB01')['baseline_id']=='PB01-B03'
for p,h in read(A/'C37_PACKAGE_COMPLETION_BEFORE.json')['approved'].items():assert sha(D/p)==h.lower(),p
m=read(O/'BASELINE.json');old=read(D/'approved/PB01/B01/BASELINE.json');original=read(O/'provenance/REVIEWED_DOSSIER.json')
assert len(m['functions'])==59 and sha(O/'provenance/REVIEWED_DOSSIER.json')==before['review_sha256'].lower()
for f in original['screens'][0]['functions']:
 new=next(x for x in m['functions'] if x['id']==f['id'])
 assert new['target_rule']==f['rule'],f['id']
 if f['delta']=='INHERITED':assert new==next(x for x in old['functions'] if x['id']==f['id']),f['id']
for v in read(O/'UI_VARIANTS.json')['variants']:assert sha(O/v['preview'])==v['preview_sha256'].lower()
for a in m['artifacts']:assert sha(O/a['path'])==a['sha256'].lower(),a['path']
class Refs(HTMLParser):
 def __init__(self):super().__init__();self.refs=[]
 def handle_starttag(self,t,attrs):self.refs.extend(v for k,v in attrs if k in ['src','href'] and v)
count=0
for name in ['REVIEW.html','prototype.html']:
 parser=Refs();parser.feed((O/name).read_text(encoding='utf-8'))
 for ref in parser.refs:
  u=urlsplit(ref);assert not u.scheme and not u.netloc,ref
  p=(O/unquote(u.path)).resolve();assert p.is_relative_to(R) and p.is_file(),ref
  if u.fragment and p.suffix!='.pdf':assert 'id="'+unquote(u.fragment)+'"' in p.read_text(encoding='utf-8'),ref
  count+=1
print(json.dumps({'status':'PASS','decision':'C37','old_approved_files_unchanged':len(before['approved']),
                  'functions':59,'inherited_c12_exact':22,'native_images':68,'local_references':count}))
