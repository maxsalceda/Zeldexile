// Cada ferramenta guarda seu próprio histórico. Um gesto inteiro vale uma ação.
const books=new Map(),historyScope=()=>document.querySelector('#panels>.toolPage:not([hidden])')?.id;
let historyReady=false,restoring=false,gesture=0,historyOverride='';
const labels={posing:'rig e poses',animation:'animação',drawing:'esboço',measuring:'medidas',
 appearance:'aparência',moving:'movimento e expressões',requests:'pedidos'};
function bookFor(scope){
 const key=scope==='animation'?'clip:'+clip?.key:scope;
 if(!books.has(key))books.set(key,{scope,past:[],future:[],gesture:-1});
 return books.get(key);
}
function activeBook(){return bookFor(historyOverride||historyScope())}
function syncHistory(){
 if(!historyReady)return;
 const h=activeBook(),busy=h.scope==='animation'&&(!clip||clip.saving)||h.scope==='drawing'&&saving;
 $('undoRig').disabled=busy||!h.past.length;
 $('redoRig').disabled=busy||!h.future.length;
 $('discardEdits').disabled=busy||(!h.past.length&&!h.modified);
 $('discardEdits').title='Voltar ao início · '+labels[h.scope];
 $('editHistory').setAttribute('aria-label','Histórico · '+labels[h.scope]);
}
function remember(h,snapshot){
 if(h.gesture!==gesture){
  h.past.push(snapshot);
  if(h.past.length>80)h.past.shift();
  h.gesture=gesture;
 }
 h.future.length=0;
 h.modified=true;
 historyOverride=h.scope;
 syncHistory();
}
function rigState(){
 return {selected,poseMode,move:moving(),joints:structuredClone(joints),angles:structuredClone(angles),
  offsets:structuredClone(poseMoves),motion:$('motion').value,phase:$('phase').value};
}
function clipState(){
 return {selected,frame:currentFrame(),move:moving(),edits:structuredClone(clip.edits),snapshot:clip.snapshot};
}
function saveEdit(){
 if(!historyReady||restoring)return;
 const h=bookFor(clip?'animation':'posing');
 if(h.gesture!==gesture)remember(h,clip?clipState():rigState());
}
function panelState(scope){
 switch(scope){
  case 'drawing':return {strokes:strokes.slice(),text:$('sketchText').value};
  case 'requests':return {text:$('geral').value,points:peds.map(({id,p,n,peca,t,versao,estado,resposta})=>({id,p,n,peca,t,versao,estado,resposta}))};
  case 'measuring':{
   const geometry=({alcas,linhas,...rest})=>structuredClone(rest);
   return {lines:fitas.map(geometry),pending:pendente?.a?geometry(pendente):null,serial,oval};
  }
  case 'moving':return {controls:[...document.querySelectorAll('#moving input[type=range]')].map(e=>[e.id,e.value]),swing:est.balanca};
  case 'appearance':return {outfit:wardrobe?.readOutfit?.(),parts:{...lig},light:$('luz').value,alt:$('alt').value,
   flags:Object.fromEntries(['barro','traco','gameLook','vestida'].map(k=>[k,!!est[k]])),floor:floorOn};
 }
}
function rememberPanel(scope){
 if(!historyReady||restoring)return;
 const h=bookFor(scope),next=panelState(scope);
 if(JSON.stringify(h.last)===JSON.stringify(next))return;
 remember(h,h.last);h.last=next;
}
function resetDrawingHistory(){
 if(!historyReady)return;
 books.delete('drawing');
 const h=bookFor('drawing');h.initial=h.last=panelState('drawing');syncHistory();
}
function restorePanel(h,state){
 h.last=state;
 switch(h.scope){
  case 'drawing':
   stroke=null;strokes=state.strokes.slice();$('sketchText').value=state.text;
   unsaved=JSON.stringify(state)!==JSON.stringify(h.initial);repaint();break;
  case 'requests':
   $('geral').value=state.text;
   $('pinos').replaceChildren();peds=[];
   for(const q of state.points)novo({...q});
   lista();guarda();break;
  case 'measuring':
   arrasto=null;fitas.splice(0,fitas.length,...structuredClone(state.lines));pendente=structuredClone(state.pending);
   serial=state.serial;oval=state.oval;informaTrena();break;
  case 'moving':
   for(const [id,value] of state.controls){
    const el=$(id);if(el&&el.value!==value){el.value=value;el.oninput()}
   }
   est.balanca=state.swing;$('balanca').setAttribute('aria-pressed',!!state.swing);break;
  case 'appearance':
   for(const id of ['luz','alt']){$(id).value=id==='luz'?state.light:state.alt;$(id).oninput()}
   for(const [id,value] of Object.entries(state.flags)){est[id]=value;$(id).setAttribute('aria-pressed',value)}
   try{localStorage.setItem('exzel-visual-jogo',String(est.gameLook))}catch{}
   setFloor(state.floor);Object.assign(lig,state.parts);
   if(state.outfit)wardrobe.restoreOutfit(state.outfit);
   else [...$('partes').children].forEach((b,i)=>b.setAttribute('aria-pressed',!!lig[soltas[i]?.nome]));
   dirtyRig();break;
 }
 sujo=true;
}
function putState(h,state){
 restoring=true;
 try{
  dragJoint=rotating=arrowDrag=null;
  if(h.scope==='animation'){
   clip.editing=true;clip.edits=structuredClone(state.edits);clip.snapshot=state.snapshot;
   selected=state.selected;$('clipFrame').value=state.frame-1;stepClip(0);
   setMoving(state.move);changed();structureChanged();
  }else if(h.scope==='posing'){
   if(!rigOpen)$('rig').click();
   joints=structuredClone(state.joints);selected=state.selected;
   angles=structuredClone(state.angles);poseMoves=structuredClone(state.offsets);
   $('motion').value=state.motion;$('phase').value=state.phase;
   buildList();changeMode(state.poseMode);setMoving(state.move);structureChanged();
  }else restorePanel(h,state);
 }finally{restoring=false;gesture++;syncHistory()}
}
function travel(forward){
 const h=activeBook(),from=forward?h.future:h.past,to=forward?h.past:h.future;
 if(!from.length)return;
 const target=from.pop();
 const now=h.scope==='posing'?rigState():h.scope==='animation'?clipState():h.last;
 if(h.scope==='animation'||h.scope==='posing'){
  if(h.scope==='animation'||now.joints[target.selected])now.selected=target.selected;
  now.move=target.move;
  if(h.scope==='animation')now.frame=target.frame;
 }
 to.push(now);putState(h,target);
}
function discardChanges(){
 const h=activeBook();
 const message=h.scope==='animation'?'Descartar as alterações em todos os quadros deste clipe? As cópias salvas serão mantidas.':
  h.scope==='requests'?'Restaurar textos e pontos do início da sessão? A restauração será salva nos pedidos deste modelo.':
  'Descartar as alterações de '+labels[h.scope]+' e voltar ao estado inicial?';
 if(!confirm(message))return;
 gesture++;
 const now=h.scope==='posing'?rigState():h.scope==='animation'?clipState():h.last;
 remember(h,now);
 const state=h.scope==='animation'?{...now,edits:{},snapshot:undefined}:
  h.scope==='posing'?{...now,joints:initial,angles:{},offsets:{},selected:byName.get('LeftArm')??0,motion:'',phase:0}:h.initial;
 putState(h,state);
 if(h.scope==='animation')$('clipMessage').textContent='Animação original restaurada. Cópias salvas preservadas.';
}
function startHistory(){
 for(const scope of ['appearance','moving','measuring','drawing','requests']){
  const h=bookFor(scope);h.initial=h.last=panelState(scope);
 }
 historyReady=true;
 $('undoRig').onclick=()=>travel(false);
 $('redoRig').onclick=()=>travel(true);
 $('discardEdits').onclick=discardChanges;
 const watchPage=new MutationObserver(()=>{historyOverride='';syncHistory()});
 for(const page of document.querySelectorAll('#panels>.toolPage'))watchPage.observe(page,{attributes:true,attributeFilter:['hidden']});
 window.addEventListener('pointerdown',()=>gesture++,true);
 window.addEventListener('focusin',e=>{if(e.target.matches('textarea,input'))gesture++},true);
 window.addEventListener('keydown',e=>{
  const key=e.key.toLowerCase(),shortcut=(e.ctrlKey||e.metaKey)&&!e.altKey&&['z','y'].includes(key);
  if(e.target.matches?.('textarea,[contenteditable=true],input[type=search],input[type=text]'))return;
  if(!e.repeat&&(e.target.type!=='number'||e.key.startsWith('Arrow')))gesture++;
  if(!shortcut||e.defaultPrevented)return;
  e.preventDefault();e.stopPropagation();
  if(e.target.type==='number')e.target.blur();
  const b=$(key==='y'||e.shiftKey?'redoRig':'undoRig');
  if(!b.disabled)b.click();
 },true);
 for(const evt of ['input','click'])$('panels').addEventListener(evt,e=>{
  const scope=e.target.closest('.toolPage')?.id;
  if(['moving','appearance'].includes(scope))rememberPanel(scope);
 });
 syncHistory();
}
