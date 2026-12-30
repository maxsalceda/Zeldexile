// Correções locais por quadro, independentes da pose livre e do cache original.
const drafts=new Map(),editingClip=()=>!!clip?.editing&&!clip.running;
window.addEventListener('beforeunload',e=>{
 if([...drafts.values()].some(d=>d.dirty||d.saving)){e.preventDefault();e.returnValue=''}
});
const currentFrame=()=>1+Number($('clipFrame').value);
function jointAngles(){
 return editingClip()?clip.edits[currentFrame()]?.[selected]?.slice(0,3)||zero():angles[selected]||zero();
}
function writeAngles(value){
 const v=boundAngles(selected,value);
 if(!clip){angles[selected]=v;return}
 if(!editingClip()||clip.map[selected]<0)return;
 writeFrame(v,moveValue());
}
function writeFrame(angles,offset){
 const row=clip.edits[currentFrame()]??={};
 const v=[...angles,...offset];
 if(mag(v))row[selected]=v;else delete row[selected];
 if(!Object.keys(row).length)delete clip.edits[currentFrame()];
 changed();
}
function changed(){
 clip.dirty=JSON.stringify(clip.edits)!==(clip.snapshot||'{}');
 $('clipMessage').textContent=clip.dirty?'Alterações locais. Salve uma cópia antes de sair.':'Sem alterações pendentes.';
 refreshChanges();dirtyRig();
}
function applyCorrections(frame,t){
 const original=frames,first=clip.edits[frame],next=clip.edits[frame+1];
 frames=[];
 function solve(i){
  if(frames[i])return frames[i];
  const j=joints[i],old=original[i],parent=j.parent<0?null:solve(j.parent);
  const moved=old.p.map((x,k)=>x+(first?.[i]?.[k+3]||0)*(1-t)+(next?.[i]?.[k+3]||0)*t);
  const p=parent?parent.warp(moved):moved;
  const base=parent?product(parent.delta,old.r):old.r;
  const basis=bones[i]?.basis||identity,editBase=product(base,basis);
  const a=first?.[i],b=next?.[i];
  const v=[0,1,2].map(k=>(a?.[k]||0)*(1-t)+(b?.[k]||0)*t);
  const r=mag(v)?product(product(editBase,rotation(v)),transpose(basis)):base;
  const delta=product(r,transpose(old.r)),shift=sub(p,rotate(r,j.head));
  const warp=x=>add3(p,rotate(delta,sub(x,old.p))),map=x=>add3(shift,rotate(r,x));
  return frames[i]={p,r,delta,warp,editBase,map,end:map(j.end),matrix:[...r,...shift]};
 }
 joints.forEach((_,i)=>solve(i));
}
for(const [i,axis] of axes.entries()){
 const label=document.createElement('label'),input=document.createElement('input');
 input.id='clip'+axis;input.type='number';input.step='0.1';input.setAttribute('aria-label','Giro '+axis);
 input.oninput=()=>{if(editingClip()&&Number.isFinite(input.valueAsNumber))moving()?(saveEdit(),setMoveComponent(i,input.valueAsNumber/100)):changeAxis(i,input.valueAsNumber)};
 input.onblur=()=>{if(editingClip())input.value=clipValue(i)};
 label.append(axis,input);$('clipAxes').append(label);
}
function clipValue(k){return moving()?roundCm(moveValue()[k]):+jointAngles()[k].toFixed(3)}
function syncClipEditor(){
 $('clipBone').value=selected;
 axes.forEach((axis,k)=>{
  const input=$('clip'+axis);
  input.setAttribute('aria-label',(moving()?'Deslocamento em cm ':'Giro ')+axis);
  if(document.activeElement!==input)input.value=clipValue(k);
 });
 $('undoBone').disabled=!clip.edits[currentFrame()]?.[selected];
 $('undoFrame').disabled=!clip.edits[currentFrame()];
}
function editorMode(){
 const active=editingClip();
 $('clipEditor').hidden=!active;
 $('clipEdit').disabled=clip.running;
 $('clipEdit').setAttribute('aria-pressed',active);
 $('clipEdit').textContent=active?'Sair da edição':'Editar quadro';
 if(active){
  if($('clipMessage').textContent==='Pause para editar um quadro.')$('clipMessage').textContent='Somente este quadro será alterado.';

  if(clip.map[selected]<0||clip.map[selected]==null)selected=clip.map.findIndex(v=>v>=0);
  if(!clip.forcedBones){clip.previousBones=$('clipBones').checked;clip.forcedBones=true}
  $('clipBones').checked=true;
 }else if(clip.forcedBones){
  $('clipBones').checked=clip.previousBones;clip.forcedBones=false;
 }
 $('clipBones').disabled=active;
 dirtyRig();
}
function refreshChanges(){
 syncHistory();
 const keys=Object.keys(clip.edits);
 clip.hasChanges=!!keys.length;
 $('clipSave').disabled=!clip.hasChanges||clip.saving;
 const list=$('clipChanges');list.hidden=!keys.length;
 list.replaceChildren(new Option('Quadros editados · '+keys.length,''));
 for(const k of keys)list.add(new Option('Quadro '+k+' · '+Object.keys(clip.edits[k]).map(i=>joints[i].name).join(', '),k));
}
function initClipEditor(){
 historyOverride='';
 const c=clip,prev=drafts.get(c.key);
 c.edits=prev?.edits||{};c.snapshot=prev?.snapshot;c.dirty=prev?.dirty||false;
 drafts.set(c.key,c);
 for(const [k,d] of drafts)if(d!==c){
  if(d.hasChanges||d.dirty)drafts.set(k,{edits:d.edits,dirty:d.dirty,snapshot:d.snapshot});else drafts.delete(k);
 }
 $('clipMessage').textContent=c.dirty?'Alterações locais recuperadas.':'Pause para editar um quadro.';
 const list=$('clipBone');list.replaceChildren();
 joints.forEach((j,i)=>{if(c.map[i]>=0)list.add(new Option(j.name,i))});
 refreshChanges();loadVersions(c);
}
const editUrl='/edicoes?peca='+encodeURIComponent(D.id);
async function loadVersions(c){
 const list=$('clipVersions');list.hidden=true;
 try{
  const res=await fetch(editUrl+'&nome='+encodeURIComponent(c.key));
  if(!res.ok)throw Error('Não foi possível listar as cópias.');
  const versions=(await res.json()).filter(x=>x.originalHash===c.originalHash);
  if(c!==clip||!versions.length)return;
  list.replaceChildren(new Option('Reabrir cópia temporária…',''));
  versions.forEach((v,i)=>list.add(new Option(v.file,i)));
  list.hidden=false;
  list.onchange=()=>{
   if(!list.value)return;
   const version=versions[+list.value];list.value='';
   if(c.dirty&&!confirm('Substituir as alterações não salvas deste clipe?'))return;
   const rows={};
   for(const e of version.edits){
    const i=c.map.indexOf(c.names.indexOf(e.source));
    if(i<0)return $('clipMessage').textContent='Osso indisponível nesta versão.';
    (rows[e.frame]??={})[i]=[...e.angles,...(e.offset||zero())];
   }
   saveEdit();c.edits=rows;c.snapshot=JSON.stringify(rows);c.dirty=false;refreshChanges();goToEdit(version.edits[0].frame);
   $('clipMessage').textContent=version.file;
  };
 }catch(e){if(c===clip)$('clipMessage').textContent=e.message}
}
function goToEdit(frame){
 if(!frame)return;
 clip.editing=true;selected=+Object.keys(clip.edits[frame])[0];
 $('clipFrame').value=frame-1;stepClip(0);$('clipChanges').value='';
}
$('clipEdit').onclick=()=>{clip.editing=!clip.editing;editorMode()};
$('clipBone').onchange=e=>selectBone(+e.target.value);
$('clipChanges').onchange=e=>goToEdit(e.target.value);
$('undoBone').onclick=()=>{saveEdit();writeFrame(zero(),zero())};
$('undoFrame').onclick=()=>{saveEdit();delete clip.edits[currentFrame()];changed()};
$('clipSave').onclick=async()=>{
 const c=clip,edits=[];
 for(const [frame,row] of Object.entries(c.edits))for(const [i,values] of Object.entries(row)){
  const angles=values.slice(0,3),offset=values.slice(3);
  const b=product(c.adjust[i]||identity,bones[i]?.basis||identity);
  edits.push({frame:+frame,bone:joints[i].name,source:c.names[c.map[i]],angles,offset,translation:times(offset,1/c.scale),
   rotation:product(product(b,rotation(angles)),transpose(b))});
 }
 c.saving=true;refreshChanges();
 const snapshot=JSON.stringify(c.edits);
 $('clipMessage').textContent='Salvando e verificando o FBX…';
 try{
  const res=await fetch(editUrl,{method:'POST',headers:{'X-Exzel':'1','Content-Type':'application/json'},
   body:JSON.stringify({key:c.key,originalHash:c.originalHash,edits})});
  const result=await res.json();
  if(!res.ok)throw Error(result.erro);
  c.snapshot=snapshot;c.dirty=snapshot!==JSON.stringify(c.edits);
  if(c===clip){
   $('clipMessage').textContent='Salvo em Anim_Temp-EXZELEDIT/'+result.file+(c.dirty?' · Há alterações posteriores.':'');
   loadVersions(c);
  }
 }catch(e){if(c===clip)$('clipMessage').textContent='Não salvou. '+e.message}
 finally{c.saving=false;if(c===clip)refreshChanges()}
};
