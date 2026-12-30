// Piso em metros, independente da grade ortográfica de medição.
let floorOn=true;
try{floorOn=localStorage.getItem('exzel-piso')!=='0'}catch{}
function setFloor(on){
 floorOn=on;$('clipFloor').checked=on;$('floorGrid').setAttribute('aria-pressed',on);
 try{localStorage.setItem('exzel-piso',on?'1':'0')}catch{}
 sujo=true;
}
setFloor(floorOn);
$('floorGrid').onclick=()=>setFloor(!floorOn);
$('clipFloor').onchange=()=>setFloor($('clipFloor').checked);
const floorShader=faz(`uniform mat4 M,S;uniform float radius,level;out vec2 st;out vec4 light;
void main(){
 vec2 corner=vec2((gl_VertexID==1||gl_VertexID==3)?1.:-1.,gl_VertexID>=2?1.:-1.);
 st=corner*radius;vec4 pos=vec4(st,level,1.);light=S*pos;gl_Position=M*pos;
}`,`in vec2 st;in vec4 light;uniform float radius;uniform sampler2DShadow Z;out vec4 color;
float line(float unit){
 vec2 p=st/unit,d=max(fwidth(p),vec2(.0001)),a=abs(fract(p-.5)-.5)/d;
 return (1.-smoothstep(.1,1.,min(a.x,a.y)))*(1.-smoothstep(.15,.8,max(d.x,d.y)));
}
void main(){
 float fade=1.-smoothstep(.28,1.,length(st)/radius);
 vec2 axis=1.-smoothstep(vec2(.25),vec2(1.5),abs(st)/max(vec2(.0001),fwidth(st)));
 vec3 c=mix(vec3(.23,.21,.19),vec3(.58,.19,.14),axis.y);
 c=mix(c,vec3(.05,.38,.27),axis.x);
 vec3 h=light.xyz/light.w*.5+.5;
 float shade=0.;
 if(all(greaterThan(h,vec3(0)))&&all(lessThan(h,vec3(1))))shade=1.-texture(Z,vec3(h.xy,h.z-.001));
 float a=.14*line(.1)+.28*line(1.)+.30*max(axis.x,axis.y)+.22*shade;
 color=vec4(c,a*fade);
}`);
function drawFloor(M,S){
 const {p,u}=floorShader;
 gl.useProgram(p);gl.bindVertexArray(null);
 gl.uniformMatrix4fv(u.M,false,M);gl.uniformMatrix4fv(u.S,false,S);
 gl.uniform1f(u.level,D.gente||D.grupo==='Criaturas'?0:lo[2]);
 gl.uniform1f(u.radius,Math.max(2,RT*4,cam.d*1.25));gl.uniform1i(u.Z,1);
 gl.enable(gl.BLEND);gl.blendFuncSeparate(gl.SRC_ALPHA,gl.ONE_MINUS_SRC_ALPHA,gl.ONE,gl.ONE_MINUS_SRC_ALPHA);
 gl.depthMask(false);gl.drawArrays(gl.TRIANGLE_STRIP,0,4);gl.depthMask(true);gl.disable(gl.BLEND);
}

// As amostras guardam o giro mundial relativo ao repouso e o centro de cada junta.
let clip=null,clipNames=null,clipRequest=0,clipWasRig=false,clipWasPose=false;
const clipCache=new Map();
const clipLabel=k=>{
 const own=k.startsWith('anahi_');
 const s=k.replace(/^(heroi|anahi|bugio|goblin|cachorro|vaca|cavalo|flamirubu|ipupiara|mapinguari|troll)_/,'').replaceAll('_',' ');
 const label=s.replace(/\b(ataque basico|cajado lanca|comecar|rapido|tras|irromper|pisao|escudada|fucar|cocar)\b/g,v=>({
  'ataque basico':'ataque básico','cajado lanca':'cajado lança',comecar:'começar',rapido:'rápido',tras:'trás',pisao:'pisão',fucar:'fuçar',cocar:'coçar'
 })[v]||v).replace(/ ([de])(45|90|135|180)$/i,(_,side,n)=>' '+(side.toLowerCase()==='d'?'direita':'esquerda')+' '+n+'°');
 return label.charAt(0).toUpperCase()+label.slice(1)+(own?' · Anahí':'');
};
function listClips(){
 const q=normalizeText($('clipSearch').value.trim()),list=$('clipList');list.replaceChildren();
 for(const k of clipNames||[])if(normalizeText(clipLabel(k)+' '+k).includes(q)){
  const opt=new Option(clipLabel(k),k);opt.title=k;list.add(opt);
 }
 list.value=clip?.key||'';
 $('clipStatus').textContent=list.length?list.length+' movimentos disponíveis. Selecione para reproduzir.':'Nenhum movimento encontrado.';
}
async function openAnimations(){
 if(clipNames)return;
 $('clipStatus').textContent='Localizando movimentos…';
 try{clipNames=await quer('/clipes?peca='+encodeURIComponent(D.id));listClips()}
 catch(e){$('clipStatus').textContent=e.message}
}
$('clipSearch').oninput=listClips;
function clipPlay(value){
 if(!clip)return;
 clip.running=value;
 if(!value)setClipTime(+$('clipFrame').value*clip.duration/(clip.frames-1));
 editorMode();clip.tick=performance.now();$('clipPlay').textContent=value?'Pausar':'Reproduzir';
 $('tool-animation').classList.toggle('running',value);
}
function stopClip(restore=true){
 ++clipRequest;
 if(!clip)return;
 clip.editing=false;clipPlay(false);clip=null;historyOverride='';syncHistory();$('transport').hidden=true;$('clipList').value='';
 if(restore&&!clipWasRig&&rigOpen)$('rig').click();
 else if(restore&&clipWasRig&&!clipWasPose)changeMode(false);
 dirtyRig();
}
function aimRotation(from,to){
 const a=un(from),b=un(to),axis=cruz(a,b);
 return mag(axis)<1e-7?identity:spin(un(axis),Math.atan2(mag(axis),dot(a,b)));
}
function prepareClip(key,buffer){
 const end=new Uint8Array(buffer).indexOf(10);
 const c=JSON.parse(new TextDecoder().decode(buffer.slice(0,end)));
 c.key=key;c.data=new Float32Array(buffer,end+1);c.time=0;
 const names=c.names.map(n=>n.toLowerCase()),modern=byName.has('Spine2');
 const source=name=>{
  if(modern&&names.includes('spine02'))name=({Spine:'Spine02',Spine1:'Spine01',Spine2:'Spine'})[name]||name;
  return names.indexOf(name.toLowerCase());
 };
 c.map=joints.map(j=>source(j.name));c.adjust=[];
 if(!c.map.some(i=>i>=0))throw Error('Este clipe não possui juntas em comum com o modelo.');
 c.hips=source('Hips');c.scale=1;
 if(c.hips>=0&&byName.has('Hips')){
  const first=n=>c.data.slice(7*source(n)+4,7*source(n)+7);
  const leg=['LeftUpLeg','LeftLeg','LeftFoot'];
  const length=pts=>mag(sub(pts[0],pts[1]))+mag(sub(pts[1],pts[2]));
  if(leg.every(n=>source(n)>=0&&byName.has(n)))c.scale=length(leg.map(n=>bones[byName.get(n)].head))/length(leg.map(first));
  for(const side of ['Left','Right']){
   let previous=identity;
   for(const [a,b] of [['Arm','ForeArm'],['ForeArm','Hand'],['Hand',null],['UpLeg','Leg'],['Leg','Foot']]){
    const i=byName.get(side+a),j=byName.get(side+b);
    if(i==null||c.map[i]<0)continue;
    if(j!=null&&c.map[j]>=0)previous=aimRotation(sub(joints[j].head,joints[i].head),sub(c.rest[c.map[j]],c.rest[c.map[i]]));
    c.adjust[i]=previous;
    if(a==='Hand')for(const [name,id] of byName){
     if(name.startsWith(side+'Hand')&&id!==i&&c.map[id]>=0)c.adjust[id]=previous;
    }
   }
  }
 }
 return c;
}
async function selectClip(){
 const key=$('clipList').value;if(!key)return;
 const request=++clipRequest;
 $('clipStatus').textContent='Preparando '+clipLabel(key)+'…';
 try{
  let buffer=clipCache.get(key);
  if(!buffer){
   const res=await fetch('/clipe?peca='+encodeURIComponent(D.id)+'&nome='+encodeURIComponent(key));
   if(!res.ok)throw Error((await res.json()).erro);
   buffer=await res.arrayBuffer();
   if(clipCache.size>=12)clipCache.delete(clipCache.keys().next().value);
   clipCache.set(key,buffer);
  }
  if(request!==clipRequest||$('animation').hidden)return;
  const next=prepareClip(key,buffer);
  if(!clip){
   clipWasRig=rigOpen;clipWasPose=poseMode;
   if(!rigOpen)$('rig').click();
   else if(!poseMode)changeMode(true);
  }
  if(clip){clip.editing=false;editorMode()}
  stopMotion();clip=next;setMoving(false);initClipEditor();
  $('clipStatus').textContent=clip.frames+' quadros · '+clip.duration.toFixed(2).replace('.',',')+' s';
  $('transport').hidden=false;$('clipFrame').max=clip.frames-1;
  $('clipName').textContent=clipLabel(key);clipPlay(true);setClipTime(0);
 }catch(e){if(request===clipRequest)$('clipStatus').textContent='Não abriu o clipe. '+e.message}
}
$('clipList').onchange=selectClip;
$('clipStop').onclick=()=>stopClip();
$('clipLoop').onclick=()=>solta($('clipLoop'));
$('clipPlay').onclick=()=>{if(clip.time>=clip.duration)setClipTime(0);clipPlay(!clip.running)};
$('clipFixed').onchange=$('clipBones').onchange=dirtyRig;
function setClipTime(time){
 clip.time=Math.max(0,Math.min(clip.duration,time));
 const frame=Math.round(clip.time/clip.duration*(clip.frames-1));
 $('clipFrame').value=frame;if(editingClip())syncClipEditor();$('clipTime').textContent=(frame+1)+' / '+clip.frames;
 dirtyRig();
}
function stepClip(n){clipPlay(false);setClipTime((+$('clipFrame').value+n)*clip.duration/(clip.frames-1))}
$('clipFrame').oninput=()=>stepClip(0);
$('prevFrame').onclick=()=>stepClip(-1);$('nextFrame').onclick=()=>stepClip(1);
function advanceClip(now){
 if(!clip?.running)return;
 let t=clip.time+Math.max(0,now-clip.tick)*.001*(+$('clipRate').value);clip.tick=now;
 if(t>=clip.duration){
  if($('clipLoop').getAttribute('aria-pressed')==='true')t%=clip.duration;
  else clipPlay(false);
 }
 setClipTime(t);
}
function sampleClip(){
 const c=clip,f=c.time/c.duration*(c.frames-1),frame=Math.min(c.frames-2,Math.floor(f)),t=f-frame;
 const stride=c.names.length*7,d=c.data;
 function solve(i){
  if(frames[i])return frames[i];
  const j=joints[i],parent=j.parent<0?null:solve(j.parent);
  let p=parent?parent.map(j.head):j.head,r=parent?.r||identity;
  const index=c.map[i];
  if(index>=0){
   const a=stride*frame+7*index,b=a+stride;
   const sign=d[a]*d[b]+d[a+1]*d[b+1]+d[a+2]*d[b+2]+d[a+3]*d[b+3]<0?-1:1;
   const [w,x,y,z]=un([0,1,2,3].map(k=>d[a+k]*(1-t)+sign*t*d[b+k]));
   r=[1-2*(y*y+z*z),2*(x*y-w*z),2*(x*z+w*y),2*(x*y+w*z),1-2*(x*x+z*z),2*(y*z-w*x),2*(x*z-w*y),2*(y*z+w*x),1-2*(x*x+y*y)];
   if(c.adjust[i])r=product(r,c.adjust[i]);
   const pos=[4,5,6].map(k=>d[a+k]*(1-t)+d[b+k]*t);
   if(index===c.hips){
    const fixed=$('clipFixed').checked;
    p=pos.map((v,k)=>k===2?v*c.scale:j.head[k]+(fixed?0:(v-d[index*7+4+k])*c.scale));
   }else if(c.hips>=0&&c.shifts?.[index]){
    const shifts=c.shifts[index],a=shifts[frame]||zero(),b=shifts[frame+1]||zero();
    p=add3(p,a.map((x,k)=>c.scale*(x*(1-t)+b[k]*t)));
   }else if(c.hips<0){
    p=pos;
    if($('clipFixed').checked)for(let k=0;k<2;k++)p[k]-=d[frame*stride+4+k]*(1-t)+d[(frame+1)*stride+4+k]*t-d[4+k];
   }
  }
  const shift=sub(p,rotate(r,j.head)),map=v=>add3(rotate(r,v),shift);
  return frames[i]={p,r,map,end:map(j.end),matrix:[...r,...shift]};
 }
 frames=[];joints.forEach((_,i)=>solve(i));
 if(editingClip()||c.hasChanges)applyCorrections(frame+1,t);
}
