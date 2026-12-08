"""Generate only the Preferences review viewer from its current dossier; no product code."""
from pathlib import Path
import argparse,json
p=argparse.ArgumentParser();p.add_argument('--docs',type=Path,default=Path(__file__).resolve().parents[1]);p.add_argument('--out',type=Path);a=p.parse_args()
D=a.docs.resolve();O=(a.out or D/'drafts/v0.1').resolve()
data=json.loads((O/'PREFERENCES_REVIEW.json').read_text(encoding='utf-8'))
p1=json.loads((O/'PB11_P1_REVIEW.json').read_text(encoding='utf-8'))['source'];p1['path']='../../'+p1['path'];p1['rect']=p1['focus_rect'];p1['occlusion']=p1['occluded_rect_in_focus']
template=(D/'tools/templates/preferences_review.html').read_text(encoding='utf-8')
html=template.replace('__DATA__',json.dumps(data,ensure_ascii=False)).replace('__P1SOURCE__',json.dumps(p1,ensure_ascii=False))
(O/'REVIEW-PREFERENCES.html').write_text(html,encoding='utf-8')
print(json.dumps({'status':'BUILT','draft_pages':len(data['pages']),'main_pages':len(data['main_sequence'])}))
