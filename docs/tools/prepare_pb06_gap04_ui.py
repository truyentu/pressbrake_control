"""Author PB06 gap04 native prototype from current transaction controls and C24 visual regions."""
from pathlib import Path
import json,re,hashlib
D=Path(__file__).resolve().parents[1];W=D/"drafts/v0.1";A=W/"assets/pb06-gap04"
registry=json.loads(re.search(r"<!-- APPROVAL_REGISTRY -->\s*\x60{3}json\s*(.*?)\x60{3}",(D/"APPROVALS.md").read_text(encoding="utf-8"),re.S)[1])
assert next(x for x in registry["screens"] if x["id"]=="PB06")["baseline_id"]=="PB06-B01","Do not rewrite frozen native after approval"
s=(D/"approved/PB05/B03/assets/pb05-gap03/panel.js").read_text(encoding="utf-8").replace('PB05GapModel','PB06GapModel').replace('pb05Gap','pb06Gap').replace('PB-GAP-03','PB-GAP-04')
a=s.index('const labels=');b=s.index('const errors=',a)
s=s[:a]+"""const labels={vOpening:['V / Ve*','V / Ve*','mm'],veOpening:['Ve OEM · metadata','OEM Ve · metadata','mm'],secondaryOpening:['Số trong ngoặc · raw','Parenthesis · raw','mm'],openingConvention:['Quy ước nguồn','Source convention',''],angle:['Góc α','Angle α','°'],radius:['Bán kính','Radius','mm'],height:['Chiều cao','Height','mm'],maxLoad:['Max ton/m 1','Max ton/m 1','ton/m'],loadAngle1:['Góc tải 1','Load angle 1','°'],loadLimit2:['Max ton/m 2','Max ton/m 2','ton/m'],loadAngle2:['Góc tải 2','Load angle 2','°'],xs:['Safety XS','Safety XS','mm'],rs:['Safety RS','Safety RS','mm'],retract:['Retr. zone','Retr. zone','mm'],orientation:['Hướng lắp','Mounting direction','']};
const enums={openingConvention:['UNVERIFIED','WILA_V','OEM_VE'],orientation:['','normal','inverted']};
"""+s[b:]
s=s.replace("const errors={","const errors={geometry:['Cần V/góc/chiều cao/bán kính hợp lệ trước khi dùng.','Valid stored V/angle/height/radius are required.'],loadRows:['Mỗi dòng cần cặp góc/tải. Dòng2 cần dòng1 có góc/tải.','Each row needs its angle/load pair; row2 requires row1.'],duplicateAngle:['Hai góc tải phải khác nhau sau chuẩn hóa.','Load angles must differ after normalization.'],")
s=s.replace("if(!v.modal)v.modal='error';}render();","if(!v.modal)v.modal='error';}if(m.route==='confirm-use'&&!v.modal){try{v.use=m.prepareUse();v.modal='use';}catch(e){m.cancelUse();v.error=message(e.message);v.modal='error';}}render();")
s=s.replace("return labels[f]?labels[f][lang==='vi'?0:1]:f;","return labels[f]?labels[f][lang==='vi'?0:1]:f.toUpperCase();")
s=s.replace("const x=f.startsWith('L')?current().rawGooseneck?.[f]:current()[f];","const x=current()[f];")
s=s.replace("v.filters={punch:m.candidate?.id||'',angle:'',die:'',length:''};","v.filters={die:m.candidate?.id||'',angle:'',punch:'',length:''};")
a=s.index('function row(');b=s.index('function shape()',a)
s=s[:a]+"""function row(f,obj=current(),editing=m.editing){const raw=obj[f],unit=labels[f]?.[2]||(/^l[1-9]$/.test(f)?'mm':'');const disabled=!editing||m.role!=='setup'||!m.stopped;return '<div class="field"><span class="field-label">'+esc(fieldName(f))+'</span><button class="value button-value" data-field="'+f+'"'+(disabled?' disabled':'')+'><span>'+esc(dim(raw))+'</span><small>'+esc(unit)+'</small></button></div>';}
function loadGraph(){const pts=m.loadPoints,max=Math.max(1,...pts.map(p=>p.value));return '<button class="load-graph" data-query aria-label="Load graph query"><svg viewBox="0 0 140 105"><path d="M23 7V80H133" fill="none" stroke="#405b61"/><text x="0" y="10">ton/m</text><text x="25" y="100">60°</text><text x="68" y="100">90°</text><text x="109" y="100">180°</text>'+pts.map(p=>'<circle cx="'+(23+p.angle/180*107)+'" cy="'+(76-p.value/max*59)+'" r="4" fill="#416f45"/>').join('')+(!pts.length?'<text x="74" y="45">—</text>':'')+'</svg><span>'+esc(t('Điểm dữ liệu','Data points'))+'</span></button>';}
function loadRows(){return '<div class="load-block">'+[1,2].map(i=>'<div class="load-row"><span>Max ton/m</span><button data-field="loadAngle'+i+'"'+(!m.editing||m.role!=='setup'||!m.stopped?' disabled':'')+'>'+esc(dim(current()['loadAngle'+i]))+'°</button><button data-field="'+(i===1?'maxLoad':'loadLimit2')+'"'+(!m.editing||m.role!=='setup'||!m.stopped?' disabled':'')+'>'+esc(dim(current()[i===1?'maxLoad':'loadLimit2']))+'</button></div>').join('')+loadGraph()+'</div>';}
"""+s[b:]
a=s.index('function shape()');b=s.index('function dialog()',a)
# Reuse the schematic from C24, with explicit non-contour caption.
source=(D/"approved/PB06/B01/provenance/REVIEW-PB06-DIES.html").read_text(encoding="utf-8")
symbol=source[source.index('function symbol()'):source.index('function icon(kind)')]
symbol=symbol.replace('const e=tool();','const e=current();').replace("S.shapeMode||S.view==='more'||S.view==='edit-more'","v.shape||v.page==='more'")
s=s[:a]+symbol+"""
function shape(){return '<button class="shape" data-shape>'+symbol()+'<span class="symbol-caption">'+esc(t('Ký hiệu chung · contour chưa xác minh','Generic symbol · contour unverified'))+'</span></button>';}
function mainPage(){
 if(m.route==='numerical')return '<div class="sheet"></div><div class="result-caption">'+esc(t('Context caller · ','Caller context · ')+m.currentPart.name+' / '+m.caller.bendId)+'</div><table class="context-table"><tr><th>Bend</th><th>Die snapshot</th><th>Punch</th><th>State</th></tr>'+m.currentPart.bends.map(b=>'<tr><td>'+esc(b.id)+'</td><td>'+esc(b.tool.name+' r'+b.tool.revision)+'</td><td>'+esc(b.punch.name)+'</td><td>'+esc(b.calculation)+' / Ready=false</td></tr>').join('')+'</table><button class="route-back" data-enter>'+esc(t('Mở lại cối · last-used','Reopen dies · last-used'))+'</button>';
 const obj=current(),missing=!m.candidate,can=m.role==='setup'&&m.stopped,more=v.page==='more';
 return '<div class="sheet"><div class="tool-head">'+button(obj.name||(missing&&m.tools.length?m.currentBend.tool.name:'???'),'data-menu',false,'tool-name'+(missing?' missing':''))+'</div><div class="revision" style="position:absolute;top:59px;left:20px">'+esc((m.editing?t('Đang sửa · ','Editing · '):'')+(obj.id||t('Cối mới','New die'))+' · r'+(obj.revision??0)+(m.dirty?t(' · Chưa lưu',' · Unsaved'):''))+'</div>'+
 (more?'':button(obj.orientation||'—','data-orientation',!m.editing||!can,'orient'))+
 '<div class="data '+(more?'more-data':'')+'">'+(more?['xs','rs','retract'].map(f=>row(f)).join('')+'<div class="dimensions">'+[1,8,2,9,3,4,5,6,7].map(i=>row('l'+i)).join('')+'</div><p class="details-note">'+esc(t('L chỉ metadata theo ký hiệu nguồn. Không suy contour/clearance.','L is metadata from source labels. No contour/clearance is inferred.'))+'</p>':
 row('vOpening')+'<button class="opening-note" data-openings>('+esc(dim(obj.secondaryOpening))+') · '+esc(t('V/Ve/nguồn','V/Ve/source'))+'</button>'+['angle','height','radius'].map(f=>row(f)).join('')+loadRows())+'</div>'+shape()+
 (more?'':'<div class="die-outputs">'+[1,2,3,4].map(i=>button('Out M Die '+i,'',true)).join('')+'</div><button class="die-hemming" data-hemming>'+esc(t('Hemming · thông tin','Hemming · information'))+'<br>Opening — mm<br>Reference — mm</button><span class="die-bottoming">'+esc(t('Bottoming · để sau','Bottoming · deferred'))+'</span>')+
 '<div class="die-context">'+esc('P1 / B2 · '+m.currentBend.tool.name+' r'+m.currentBend.tool.revision+' · '+m.currentBend.punch.name)+'</div><div class="actions">'+(more?'':button('▤','data-page="more"',missing,'more'))+button('↶','data-back')+'</div></div>'+
 (more?'':button('▶','data-browse="1"',m.tools.length<2,'side next')+button('◀','data-browse="-1"',m.tools.length<2,'side previous')+'<div class="count">'+(missing?'0':m.tools.findIndex(x=>x.id===m.candidate.id)+1)+' / '+m.tools.length+'</div>');
}
"""+s[b:]
s=s.replace("let body='',actions='',title='',can=m.role==='setup'&&m.stopped;","let body='',actions='',title='',can=m.role==='setup'&&m.stopped;")
s=s.replace("if(v.modal==='field'){","if(v.modal==='openings'){title=t('V / Ve / số trong ngoặc','V / Ve / parenthesized value');body='<p class=\"sub\">'+esc(t('V24 là quy ước WILA đã lưu. Ve OEM và số trong ngoặc là hai trường raw riêng. Chưa ánh xạ hoặc suy từ bán kính/góc.','Stored V24 uses the WILA convention. OEM Ve and parenthesis are separate raw fields. No mapping or radius/angle formula is assumed.'))+'</p>'+['vOpening','veOpening','secondaryOpening','openingConvention'].map(f=>row(f)).join('');actions=close;}\n if(v.modal==='query'){title=t('Tra dữ liệu tải theo góc','Load data by angle');const r=m.lookupLoad(v.query||'');body='<div class=\"load-query\"><section><p>angle: '+esc(v.query||'—')+'°</p><p>'+esc(t('Dữ liệu raw: ','Raw data: '))+dim(r.value)+' ton/m</p><p>'+esc(t('Kết quả tính: —','Calculated result: —'))+'</p><p class=\"sub\">'+esc(r.status)+'</p><p class=\"sub\">'+esc(t('Chưa có model task22. Không nội suy/ngoại suy hoặc xác nhận đủ tải.','Task22 model is unavailable. No interpolation/extrapolation or capacity approval.'))+'</p></section><section><input id=\"query\" value=\"'+esc(v.query||'')+'\" inputmode=\"decimal\" aria-label=\"Lookup angle\"><div class=\"keypad\">'+['7','8','9','⌫','4','5','6','clear','1','2','3',',','0','.'].map(k=>button(k,'data-query-key=\"'+k+'\"')).join('')+'</div></section></div>';actions=close+button(t('Tra dữ liệu','Check data'),'data-query-ok',false,'primary');}\n if(v.modal==='hemming'){title=t('Hemming / outputs · chỉ thông tin','Hemming / outputs · information only');body='<p>Hydraulic/electric open-close<br>Hydraulic spring return<br>Not available</p><p class=\"sub\">'+esc(t('Không tự chọn theo máy servo điện. Opening/Reference chưa có datum. Out M Die 1–4: Do not modify; không ánh xạ pin/channel hoặc lệnh máy.','An electric servo does not identify table type. Opening/Reference datum is missing. Out M Die 1–4: Do not modify; no mapped pins/channels or commands.'))+'</p>';actions=close;}\n if(v.modal==='field'){")
s=s.replace("v.field.startsWith('L')","/^l[1-9]$/.test(v.field)")
s=s.replace("'Chày đích','Destination punch'","'Cối đích','Destination die'")
s=s.replace("'<label>Punch<select data-filter=\"punch\"><option value=\"\">'+esc(t('Không lọc','Any'))+'</option>'+m.tools.map(x=>'<option value=\"'+esc(x.id)+'\"'+(v.filters.punch===x.id?' selected':'')+'>'+esc(x.name)+'</option>').join('')+'</select></label>'","'<label>Punch<select data-filter=\"punch\"><option value=\"\">'+esc(t('Không lọc','Any'))+'</option><option>PUNCH1</option><option>PUNCH2</option></select></label>'")
# Replace exact die-filter/punch-filter fragments without changing target selector.
start=s.index("if(v.modal==='replace-filter')")
end=s.index("if(['replace-preview'",start)
block=s[start:end]
a=block.index('<label>Punch<select');b=block.index('<label>Angle',a)
block=block[:a]+'<label>Punch<select data-filter="punch"><option value="">\\\'+esc(t(\\\'Không lọc\\\',\\\'Any\\\'))+\\\'</option><option\\\'+(v.filters.punch===\\\'PUNCH1\\\'?\\\' selected\\\':\\\'\\\')+\\\'>PUNCH1</option><option\\\'+(v.filters.punch===\\\'PUNCH2\\\'?\\\' selected\\\':\\\'\\\')+\\\'>PUNCH2</option></select></label>'+block[b:]
a=block.index('<label>Die<select');b=block.index('<label>Length',a)
block=block[:a]+'<label>Die<select data-filter="die"><option value="">\\\'+esc(t(\\\'Không lọc\\\',\\\'Any\\\'))+\\\'</option>\\\'+m.tools.map(x=>\\\'<option value="\\\'+esc(x.id)+\\\'"\\\'+(v.filters.die===x.id?\\\' selected\\\':\\\'\\\')+\\\'>\\\'+esc(x.name)+\\\'</option>\\\').join(\\\'\\\')+\\\'</select></label>'+block[b:]
# Undo escaping needed only while composing Python source literals.
block=block.replace("\\'","'")
s=s[:start]+block+s[end:]
a=s.index('function setup(');b=s.index("$('controller').onclick",a)
s=s[:a]+"""
function pointData(){m.beginEdit();for(const [f,x]of Object.entries({loadAngle1:'90',maxLoad:'95',loadAngle2:'60',loadLimit2:'55'}))m.edit(f,x);m.save();m.leaveEditor();}
function setup(state='basic'){m=PB06GapModel.create({role:state==='menu-operator'?'operator':'setup',empty:state==='empty'});v={page:'basic',modal:null,error:'',entry:'',field:null,name:'',shape:false,notice:'',next:null,guardSave:false,query:'70'};$('scenario').value=state;
 if(['more','edit-more','field-l8'].includes(state))v.page='more';
 if(['edit-basic','edit-more','opening-edit','load-incomplete','load-duplicate','field-l8','saveas','overwrite','unsaved','save-error','tool-stale','operator-revoked'].includes(state))m.beginEdit();
 if(['opening-info','opening-edit'].includes(state))v.modal='openings';
 if(state==='field-l8'){openField('l8');v.entry='-2';}
 if(state==='load-single'){m.beginEdit();m.edit('maxLoad','100');m.save();m.leaveEditor();}
 if(['load-points','load-query','load-exact','load-outside','load-invalid'].includes(state)){pointData();if(state!=='load-points'){v.modal='query';v.query=state==='load-exact'?'60':state==='load-outside'?'30':state==='load-invalid'?'abc':'70';}}
 if(state==='load-incomplete'){m.edit('loadAngle2','60');v.error=message('loadRows');v.modal='error';}
 if(state==='load-duplicate'){for(const [f,x]of Object.entries({loadAngle1:'60.0',maxLoad:'95',loadAngle2:'60',loadLimit2:'55'}))m.edit(f,x);v.error=message('duplicateAngle');v.modal='error';}
 if(['unsaved','save-error','tool-stale','operator-revoked'].includes(state)){m.edit('height','56');m.back();v.modal='guard';}
 if(state==='saveas')nameDialog();
 if(state==='overwrite'){nameDialog();v.name='MAU-V-02';v.overwrite={id:'sample',revision:1};v.modal='overwrite';}
 if(state==='save-error'){m.failNextCommit=true;try{m.resolve('save');}catch(e){v.error=message(e.message);}}
 if(state==='tool-stale'){m.simulateToolEdit('reference');v.error=message('staleTool');}
 if(state==='operator-revoked'){m.setRole('operator');v.error=message('permission');}
 if(['menu-operator','menu-setup'].includes(state))v.modal='menu';
 if(state==='library')v.modal='library';if(state==='missing')m.simulateRemove('reference');
 if(['use-confirm','use-stale'].includes(state)){m.choose('sample');m.back();v.use=m.prepareUse();v.modal='use';if(state==='use-stale'){m.simulateCallerChange();v.error=message('staleCaller');}}
 if(state.startsWith('replace-')){openReplace();if(state==='replace-unknown'){m.indexKnown=false;v.error=message('indexUnknown');}else if(state!=='replace-filter'){v.plan=m.prepareReplace(v.target,v.filters);v.modal='replace-preview';if(state==='replace-stale'){m.simulateIndexChange();v.error=message('staleIndex');}if(state==='replace-error'){m.failNextCommit=true;try{m.replace(v.plan);}catch(e){v.error=message(e.message);}}if(state==='replace-done'){m.replace(v.plan);v.modal='replace-done';}}}
 if(state==='delete-free'){m.beginEdit();m.save({name:'UNUSED'});m.leaveEditor();openDelete();}if(state==='delete-blocked')openDelete();render();
}
const states=Object.fromEntries(['basic','more','edit-basic','edit-more','opening-info','opening-edit','load-single','load-points','load-query','load-exact','load-outside','load-invalid','load-incomplete','load-duplicate','field-l8','menu-operator','menu-setup','library','saveas','overwrite','unsaved','save-error','tool-stale','operator-revoked','missing','empty','use-confirm','use-stale','replace-filter','replace-preview','replace-unknown','replace-stale','replace-error','replace-done','delete-blocked','delete-free'].map(x=>[x,x]));
"""+s[b:]
s=s.replace("if(b.hasAttribute('data-menu'))","if(b.hasAttribute('data-query')){v.modal='query';v.query='70';return;}if(b.hasAttribute('data-query-ok'))return;if(b.hasAttribute('data-query-key')){const k=b.dataset.queryKey;if(k==='clear')v.query='';else if(k==='⌫')v.query=v.query.slice(0,-1);else v.query+=k;return;}if(b.hasAttribute('data-openings')){v.modal='openings';return;}if(b.hasAttribute('data-hemming')){v.modal='hemming';return;}\n if(b.hasAttribute('data-menu'))")
s=s.replace("if(b.hasAttribute('data-close')){","if(b.hasAttribute('data-close')){if(v.modal==='use')m.cancelUse();")
s=s.replace("if(b.hasAttribute('data-back')){if(!m.back())v.modal='guard';return;}","if(b.hasAttribute('data-back')){if(v.page==='more'){v.page='basic';return;}if(!m.back())v.modal='guard';return;}")
s=s.replace("if(e.target.id==='value')v.entry=e.target.value;","if(e.target.id==='query')v.query=e.target.value;if(e.target.id==='value')v.entry=e.target.value;")
# Escape from the Use dialog must cancel the context confirmation as well.
s=s.replace("else v.modal=null;});}","else{if(v.modal==='use')m.cancelUse();v.modal=null;}});}").replace("current().rawGooseneck","current().rawGooseneck")
s=s.replace('chày','cối').replace('Chày','Cối').replace('punches','dies').replace('punch configuration','die configuration')
s=s.replace("if(!v.modal)v.modal='error';", "if(!v.modal||v.modal==='menu')v.modal='error';")
s=s.replace("body='<p>'+esc(v.error)+'</p>';", "body='<p class=\"error\">'+esc(v.error)+'</p>';")
s=s.replace("') · '+esc(t('V/Ve/nguồn','V/Ve/source'))", "') ⓘ'")
s=s.replace("Stored V24 uses the WILA convention.", "OZU-013 reference V24 uses the WILA convention.")
s=s.replace("V24 là quy ước WILA đã lưu.", "OZU-013: V24 là quy ước WILA đã lưu.")
s=s.replace("Chưa có model task22.", "Chưa có mô hình tải được xác minh.").replace("Task22 model is unavailable.", "Verified load model is unavailable.")
s=s.replace("1–80", "1–64").replace('maxlength="80"','maxlength="160"')
s=s.replace("Load punch · candidate","Load die · candidate").replace("Delete punch from library?","Delete die from library?").replace("Punch is missing. Select or create a tool.","Die is missing. Select or create a tool.")
s=s.replace("function dialog(){", "function overwriteBlocked(){return !m.indexKnown||!m.tools.some(x=>x.id===v.overwrite?.id)||m.prepareDelete(v.overwrite.id).refs.length>0;}\nfunction dialog(){")
s=s.replace("'data-overwrite',!can,'danger'", "'data-overwrite',!can||overwriteBlocked(),'danger'")
s=s.replace("if(v.modal==='library'){", "if(v.modal==='overwrite'&&overwriteBlocked())body+='<p class=\"sub\">'+esc(t('C24: chặn ghi đè đích còn tham chiếu hoặc index chưa đủ.','C24: overwriting a referenced destination or incomplete index is blocked.'))+'</p>';\n if(v.modal==='library'){")
(A/"panel.js").write_text(s,encoding="utf-8")
app=(W/"PB05-PUNCHES.html").read_text(encoding="utf-8").replace('PB05','PB06').replace('pb05-gap03','pb06-gap04').replace('PB-GAP-03','PB-GAP-04').replace('PUNCHES','DIES')
app=app.replace('H1/H2/reference/load/XS/X and L','V/Ve/parenthesis/load/XS/RS/retraction and L')
app=app.replace('Punches native prototype','Dies native prototype')
(W/"PB06-DIES.html").write_text(app,encoding="utf-8")
# Native style source is the C24 preserved prototype, not its static package envelope.
p=D/"approved/PB06/B01/provenance/REVIEW-PB06-DIES.html"
style=next(x for x in re.findall(r"<style>(.*?)</style>",p.read_text(encoding="utf-8"),re.S) if '.device{' in x)
(A/"base.css").write_text(style,encoding="utf-8")
controls=(D/"approved/PB05/B03/assets/pb05-gap03/panel.css").read_text(encoding="utf-8")
(A/"panel.css").write_text(controls+'''
.data{top:105px}.shape{top:88px;height:590px;padding:14px}.shape svg{width:380px;height:490px}.shape .symbol-caption{font-size:16px}.actions button[data-back]{min-width:110px}.actions .more{font-size:37px}
.opening-note{position:absolute;top:3px;left:340px;width:165px;font-size:16px;background:transparent;text-align:right;transform:translateY(44px)}
.load-block{position:relative;margin-top:15px;min-height:115px;display:block;width:505px}.load-row{display:flex;align-items:center;gap:7px;width:345px;margin:8px 0;font-size:20px}.load-row>span{width:115px;font-size:20px}.load-row button{width:98px;height:42px;background:#e4eae4;font:21px "Segoe UI"}.load-row button:disabled{opacity:1;color:#536d72;background:transparent}
.load-graph{position:absolute;top:-4px;right:0;width:145px;height:122px;background:transparent;padding:0!important}.load-graph svg{width:140px;height:100px;font-size:11px}.load-graph span{font-size:14px;display:block}
.die-outputs{position:absolute;left:26px;top:467px;display:grid;gap:7px;width:185px}.die-outputs button{font-size:16px;height:32px;background:#71989c;color:white;opacity:.7}
.die-hemming{position:absolute;left:237px;top:500px;width:290px;text-align:left;background:transparent;font-size:19px;line-height:1.55;padding:8px}.die-bottoming{position:absolute;left:237px;top:612px;color:#718989;font-size:16px}
.die-context{position:absolute;left:26px;top:657px;font-size:15px;width:500px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.more-data{top:110px}.more-data .dimensions{display:grid;grid-template-columns:1fr 1fr;grid-auto-flow:row;gap:4px 20px}.more-data .dimensions .field:nth-child(n+5){grid-column:1}.more-data .field{min-height:41px}.more-data .dimensions .field{min-height:32px}.more-data .details-note{font-size:16px}
.load-query{display:grid;grid-template-columns:1fr 1.4fr;gap:22px}.load-query input{width:100%}.load-query section p{font-size:20px}.dialog .field{min-height:46px}.opening-note:disabled{opacity:1}
.shape{display:flex;flex-direction:column;align-items:center;justify-content:center;gap:8px}.shape svg{flex:0 0 auto}.shape .symbol-caption{display:block;background:#d3e4dd;padding:4px 7px;max-width:100%}
.opening-note{top:8px;left:420px;width:100px;transform:none;font-size:17px}
.status-line{position:absolute;left:100px;bottom:8px;max-width:1150px;font-size:15px;color:#234c53}
.symbol-caption,.revision,.details-note,.status-line{display:block!important}
.shape{top:6px;height:617px}.shape svg{height:470px}
''',encoding="utf-8")
(A/"STYLE_SOURCE.json").write_text(json.dumps(dict(source=p.relative_to(D).as_posix(),sha256=hashlib.sha256(p.read_bytes()).hexdigest(),scope="C24 native style plus current draft controls"),indent=2)+"\n",encoding="utf-8")
print(json.dumps(dict(status="AUTHORED",native_states=36)))
