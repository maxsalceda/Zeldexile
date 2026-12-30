// Hair tests run on the original bind pose. Keep experimental rig edits separate.
const hairIds=new Set(),hairState=new Map(),hairUsed=new Set();
function activeHair(){
 hairUsed.clear();
 for(const m of hairMeshes)if(vis(m)&&m.chain)for(const id of m.chain)hairUsed.add(id);
 if(!curlHair)$('hairInfo').textContent=hairUsed.size?hairUsed.size+' ossos nas mechas. Ative Puxar mecha, arraste o cabelo e solte.':'Sem mechas articuladas visíveis.';
 $('hairBones').hidden=!hairUsed.size;
 $('pullHair').hidden=!hairUsed.size&&!curlHair;
}
let grabHair=null,hairAnchor=zero(),hairPull=zero(),hairSpeed=zero(),hairDirty=false;
const curlHair=hairMeshes.some(m=>m.mexe==='cabelo');
for(const m of hairMeshes){
 if(m.skin==null||m.mexe==='cabelo')continue;
 m.chain=new Set();
 const w=m.hairWeights=new Uint16Array(B,m.skin,m.n*m.stride*2);
 for(let k=0;k<w.length;k+=2)if(w[k+1]&&/^(Cabelo|Solto|JaCabelo|VqCabelo|JaSolto|VqSolto)/i.test(bones[w[k]].name)){hairIds.add(w[k]);m.chain.add(w[k])}
 m.normals=new Int16Array(B,m.nr,m.n*4);m.newNormals=new Int16Array(m.normals.length);
}
for(const i of hairIds){
 let p=initial[i].parent,depth=1;
 while(p>=0&&p!==byName.get('Head')&&!major.test(initial[p].name)){
  hairIds.add(p);depth++;p=initial[p].parent;
 }
 hairState.set(i,{depth,swing:zero(),velocity:zero()});
}
for(const m of hairMeshes)if(m.chain)for(const i of m.chain){
 const parent=initial[i].parent;
 if(hairIds.has(parent))m.chain.add(parent);
}
const canWind=hairIds.size>0||curlHair;
$('hairPanel').hidden=!hairMeshes.length;
$('hairBones').hidden=!hairIds.size;
$('pullHair').hidden=!canWind;
$('hairInfo').textContent=hairIds.size?hairIds.size+' ossos nas mechas. Ative Puxar mecha, arraste o cabelo e solte.':
 curlHair?'Os cachos acompanham o vento e o mouse. Este cabelo está preso à cabeça, sem ossos próprios.':'Esta peça não possui mechas articuladas.';
activeHair();
const windActive=()=>!rigOpen&&!medindo&&!marca;
const hairOverlay=()=>windActive()&&$('hairBones').getAttribute('aria-pressed')==='true'&&hairMeshes.some(vis);
const handOn=()=>windActive()&&$('pullHair').getAttribute('aria-pressed')==='true';
function ventoV(){
 const a=+$('windDir').value*Math.PI/180,f=windActive()?+$('vento').value/100:0;
 return [Math.cos(a)*f*2.7,Math.sin(a)*f*2.7,.16*f,tempo];
}
function windControls(){
 const f=+$('vento').value,d=+$('windDir').value;
 $('vento').nextElementSibling.textContent=f+'%';
 $('windDir').nextElementSibling.textContent=d+'°';
 $('windHint').textContent='Sopra para '+['+X','+X e trás','trás','−X e trás','−X','−X e frente','frente','+X e frente'][(Math.round(d/45)+8)%8]+'. A frente do modelo é −Y.';
 sujo=true;
}
for(const [n,v] of [['Sem',0],['Fraco',20],['Médio',55],['Forte',100]]){
 $('windPresets').append(bot(n,null,()=>{$('vento').value=v;windControls()}));
}
$('vento').oninput=$('windDir').oninput=windControls;windControls();
function restoreHair(){
 for(const m of hairMeshes)if(m.hairWeights){m.P.set(m.R);upload(m,m.normals)}
 hairDirty=false;sujo=true;
}
function resetHair(){
 grabHair=null;hairSpeed=hairPull=zero();
 for(const state of hairState.values()){state.swing=zero();state.velocity=zero()}
 if(hairDirty)restoreHair();
 $('pullHair').setAttribute('aria-pressed','false');cv.style.cursor='';
}
$('pullHair').onclick=()=>{
 if(!windActive())return;
 const on=solta($('pullHair'));if(on&&est.balanca)$('balanca').click();
 if(on){Bm=null;forca=0}
 cv.style.cursor=on?'grab':'';sujo=true;
};
$('hairBones').onclick=()=>{solta($('hairBones'));sujo=true};
cv.addEventListener('pointerdown',e=>{
 if(!handOn()||!e.isPrimary||e.button!==0||e.shiftKey)return;
 const p=localFita(e),hit=acerta(...p);if(!hit||!hairMeshes.includes(hit.mesh))return;
 e.stopImmediatePropagation();cv.setPointerCapture(e.pointerId);alvo=null;
 hairAnchor=hit.p;
 let index=-1,dist=Infinity;
 for(const i of hairUsed){
  const f=frames[i],d=mag(sub((hairDirty&&f?f.p:initial[i].head),hairAnchor));
  if(d<dist){index=i;dist=d}
 }
 grabHair={index,id:e.pointerId,n:telaV(tela().V,2),pull:zero()};
 cv.style.cursor='grabbing';sujo=true;
},true);
cv.addEventListener('pointermove',e=>{
 if(grabHair?.id!==e.pointerId)return;
 e.stopImmediatePropagation();
 const pos=pontoPlano(...localFita(e),hairAnchor,grabHair.n);
 if(!pos)return;
 const delta=sub(pos,hairAnchor);
 grabHair.pull=times(delta,Math.min(1,.32/(mag(delta)||1)));sujo=true;
},true);
for(const event of ['pointerup','pointercancel','lostpointercapture'])cv.addEventListener(event,e=>{
 if(grabHair?.id!==e.pointerId)return;
 e.stopImmediatePropagation();grabHair=null;cv.style.cursor=handOn()?'grab':'';sujo=true;
},true);
function spring(pos,speed,target,dt){
 // Semi-implicit damped springs keep the tips moving briefly after release.
 const steps=Math.max(1,Math.ceil(dt*120)),h=dt/steps;
 for(let step=0;step<steps;step++)for(let k=0;k<3;k++){
  speed[k]+=((target[k]-pos[k])*185-speed[k]*15)*h;
  pos[k]+=speed[k]*h;
 }
}
let pausedHair=false;
function updateHair(dt){
 const paused=!windActive()||sketchOpen;
 if(paused!==pausedHair){
  pausedHair=paused;
  for(const el of $('hairPanel').querySelectorAll('input,button'))el.disabled=paused||!canWind;
  if(paused)resetHair();
 }
 if(!canWind||paused)return;
 const wind=ventoV().slice(0,3),force=mag(wind),active=force||grabHair||mag(hairPull)+mag(hairSpeed)>.0001;
 if(!active&&!hairDirty&&!hairOverlay())return;
 spring(hairPull,hairSpeed,grabHair?.pull||zero(),dt);
 if(curlHair){if(active)sujo=true;return}
 if(!hairMeshes.some(vis)){if(hairDirty)restoreHair();return}
 if(!active&&!hairDirty&&hairOverlay()&&!sujo)return;
 let moving=false;
 for(const [i,state] of hairState){
  const j=initial[i],depth=state.depth,short=!/_\d+$/.test(j.name);
  const wave=tempo*3.1-depth*.45+j.head[0]*6;
  const breeze=times(wind,(.68+.22*Math.sin(wave)+.10*Math.sin(wave*2.11))*(short?.18:.046));
  const distance=mag(sub(j.head,hairAnchor));
  const touch=times(hairPull,(short?4.5:1.5)*Math.exp(-distance*distance/.024));
  const torque=cruz(un(direction(j)),add3(breeze,touch));
  spring(state.swing,state.velocity,torque,dt);
  if(mag(state.swing)+mag(state.velocity)>.0001)moving=true;
 }
 if(!moving&&!active&&hairDirty)restoreHair();
 const rest={r:identity,matrix:[...identity,0,0,0],map:p=>p};
 frames=initial.map(()=>rest);
 const solve=i=>{
  if(!hairIds.has(i)||frames[i]!==rest)return frames[i]||rest;
  const j=initial[i],parent=solve(j.parent),p=parent.map(j.head),s=hairState.get(i).swing;
  const r=product(spin(un(s),mag(s)),parent.r);
  const shift=sub(p,rotate(r,j.head)),map=v=>add3(rotate(r,v),shift);
  return frames[i]={p,end:map(j.end),r,map,matrix:[...r,...shift]};
 };
 for(const i of hairIds)solve(i);
 if(moving||active){deform(true);hairDirty=true;sujo=true}
}
