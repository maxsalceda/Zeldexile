// Previews use absolute rest coordinates, Z up. Never modify the source skeleton.
let rigOpen=false,poseMode=true,rigDirty=false,playing=false,lastTick=0,dragJoint=null;
const bones=D.bones||[],byName=new Map(bones.map((b,i)=>[b.name,i]));
const major=/^(Hips|Spine(0?[12])?|[Nn]eck|Head|(Left|Right)(Shoulder|Arm|ForeArm|Hand|UpLeg|Leg|Foot|ToeBase))$/;
const human=byName.has('LeftArm')&&byName.has('LeftUpLeg');
$('rig').hidden=!bones.length||!!D.foco;
$('motions').hidden=!human;
$('skinCheck').hidden=!MS.some(m=>m.peca==='Corpo'&&m.oculta.length);
$('unmask').onchange=()=>dirtyRig();
const add3=(a,b)=>a.map((x,i)=>x+b[i]),times=(a,k)=>a.map(x=>x*k);
const zero=()=>[0,0,0],mag=a=>Math.hypot(...a);
const initial=bones.map((b,i)=>{
 // FBX tails are often synthetic. Use the next anatomical joint for long bones.
 const next=bones.find(c=>c.parent===b.name&&major.test(c.name)&&
   !(/Shoulder|UpLeg/.test(c.name)));
 const end=next?.head||b.tail;
 return {name:b.name,parent:byName.get(b.parent)??-1,head:b.head,end,offset:zero(),scale:1,source:i};
});
let joints=structuredClone(initial),selected=byName.get('LeftArm')??0,angles={},frames=[],screenJoints=[];
let poseMoves={},moveHandles=[];
const axes=['X','Y','Z'];
const direction=j=>sub(j.end,j.head);
const originalLength=j=>Math.max(.00001,mag(direction(j)));
const visibleBone=(j,i)=>editingClip()?clip.map[i]>=0:!rigOpen?hairUsed.has(i):!human||major.test(j.name)||i>=bones.length||$('allBones').checked||i===selected;
const dirtyRig=()=>{rigDirty=true;sujo=true;$('proposal').hidden=true};
const roundCm=x=>+(x*100).toFixed(3);
function buildList(){
 const list=$('bone');list.replaceChildren();
 for(const main of [true,false])joints.forEach((j,i)=>{
  if((major.test(j.name)||i>=bones.length)===main)list.add(new Option(j.name,i));
 });
 list.value=selected;
}
function syncRig(){
 if(editingClip())syncClipEditor();
 const j=joints[selected];$('bone').value=selected;

 $('splitRig').disabled=originalLength(j)*j.scale<.0002;
 $('lengthRig').value=roundCm(originalLength(j)*j.scale);
 $('rigHint').textContent=(j.parent>=0?'Pai · '+joints[j.parent].name+' · ':'')+
  (poseMode?'Arraste uma junta ou a ponta do osso. Para girar em um eixo, arraste o aro 3D no canto direito. Segure Shift para ajustar com precisão.':'Edição ativa. Arraste a junta para deslocar o osso ou ajuste X, Y e Z.');
 if(moving())$('rigHint').textContent='Arraste a junta ou uma seta. X vermelho, Y verde e Z azul. Shift para ajuste fino. Deslocamento em cm · '+moveValue().map((v,i)=>axes[i]+' '+roundCm(v)).join(' · ');
 const limits=bones[selected]?.limits;
 if(poseMode&&limits)$('rigHint').textContent+=' Limites locais · '+limits.map(([lo,hi],k)=>lo==null&&hi==null?'':axes[k]+' '+(lo==null?'…':+lo.toFixed(2)+'°')+' a '+(hi==null?'…':+hi.toFixed(2)+'°')).filter(Boolean).join(', ');
 axes.forEach((a,k)=>{
  $('joint'+a).value=roundCm(frames[selected].p[k]);
  const v=jointAngles()[k];
  const slider=$('turn'+a),field=$('angle'+a),[lo,hi]=limits?.[k]||[];
  if(document.activeElement!==slider){
   slider.min=lo??Math.min(-180,v-30);slider.max=hi??Math.max(180,v+30);
  }
  slider.disabled=field.disabled=lo!=null&&lo===hi;
  slider.value=v;if(document.activeElement!==field)field.value=+v.toFixed(2);
 });
}
function selectBone(i){selected=i;syncRig();sujo=true}
$('bone').onchange=e=>selectBone(+e.target.value);
for(const id of ['showBones','allBones'])$(id).onchange=()=>{sujo=true};
function structureChanged(){
 dirtyRig();computeFrames();syncRig();
}
axes.forEach((a,k)=>{
 const label=document.createElement('label');
 label.textContent=a;
 const input=document.createElement('input');
 input.id='joint'+a;input.type='number';input.step='0.1';
 label.append(input);$('jointPos').append(label);
 input.onchange=()=>{
  if(!Number.isFinite(input.valueAsNumber))return syncRig();
  saveEdit();joints[selected].offset[k]+=input.valueAsNumber/100-frames[selected].p[k];structureChanged();
 };
 const row=document.createElement('label');row.className='reg';row.textContent=a;
 const slider=document.createElement('input'),out=document.createElement('input');
 out.type='number';out.step='any';out.setAttribute('aria-label','Rotação '+a+' em graus');
 slider.type='range';slider.step='0.1';slider.setAttribute('aria-label','Girar em '+a);slider.id='turn'+a;out.id='angle'+a;
 row.append(slider,out);$('rotations').append(row);
 const setAngle=value=>{
  if(Number.isFinite(value)){
   saveEdit();manualPose();const v=[...(jointAngles())];v[k]=value;writeAngles(v);dirtyRig();
  }
  out.value=+(jointAngles()[k]).toFixed(2);
 };
 slider.oninput=()=>setAngle(slider.valueAsNumber);
 slider.onchange=()=>{slider.blur();syncRig()};
 out.onchange=()=>setAngle(out.valueAsNumber);
});
$('lengthRig').onchange=e=>{
 const j=joints[selected],v=e.target.valueAsNumber;
 if(!Number.isFinite(v)||v<.01)return syncRig();
 saveEdit();j.scale=v/100/originalLength(j);structureChanged();
};
$('splitRig').onclick=()=>{
 saveEdit();
 const j=joints[selected],mid=times(add3(j.head,j.end),.5),i=joints.length;
 const child={...j,name:j.name+'_J'+(i-bones.length+1),parent:selected,head:mid,offset:zero()};
 // Keep proximal helper bones on the first half.
 for(const b of joints)if(b.parent===selected&&dot(sub(b.head,mid),direction(j))>=-1e-10)b.parent=i;
 j.end=mid;joints.push(child);selected=i;
 buildList();structureChanged();
};
$('resetRig').onclick=()=>{
 saveEdit();joints=structuredClone(initial);if(selected>=joints.length)selected=byName.get('LeftArm')??0;
 resetPose();buildList();structureChanged();
};
const identity=[1,0,0,0,1,0,0,0,1];
const rotate=(r,p)=>[0,3,6].map(i=>r[i]*p[0]+r[i+1]*p[1]+r[i+2]*p[2]);
const product=(a,b)=>a.map((_,i)=>{const k=i-i%3,c=i%3;return a[k]*b[c]+a[k+1]*b[c+3]+a[k+2]*b[c+6]});
function rotation(degrees){
 if(!degrees)return identity;
 const [x,y,z]=degrees.map(v=>v*Math.PI/180),c=Math.cos,s=Math.sin;
 return product([c(z),-s(z),0,s(z),c(z),0,0,0,1],product([c(y),0,s(y),0,1,0,-s(y),0,c(y)],[1,0,0,0,c(x),-s(x),0,s(x),c(x)]));
}
const transpose=r=>[r[0],r[3],r[6],r[1],r[4],r[7],r[2],r[5],r[8]];
function boundAngles(i,v){
 const limits=bones[i]?.limits;
 return v.map((a,k)=>Math.min(limits?.[k][1]??Infinity,Math.max(limits?.[k][0]??-Infinity,a)));
}
function localRotation(i){
 if(!poseMode||!angles[i])return identity;
 const basis=bones[i]?.basis,r=rotation(angles[i]);
 return basis?product(product(basis,r),transpose(basis)):r;
}
// Keep angles continuous across the ±180° display seam, even after multiple turns.
function eulerNear(r,previous){
 const deg=180/Math.PI,cy=Math.hypot(r[0],r[3]),y=Math.atan2(-r[6],cy)*deg;
 const x=cy>1e-8?Math.atan2(r[7],r[8])*deg:previous[0];
 const z=cy>1e-8?Math.atan2(r[3],r[0])*deg:Math.atan2(-r[1],r[4])*deg+Math.sign(y)*x;
 const near=a=>a.map((v,k)=>v+360*Math.round((previous[k]-v)/360));
 const a=near([x,y,z]),b=near([x+180,180-y,z+180]);
 return mag(sub(a,previous))<=mag(sub(b,previous))?a:b;
}
function spin(axis,t){
 const [x,y,z]=axis,c=Math.cos(t),s=Math.sin(t),d=1-c;
 return [c+x*x*d,x*y*d-z*s,x*z*d+y*s,y*x*d+z*s,c+y*y*d,y*z*d-x*s,z*x*d-y*s,z*y*d+x*s,c+z*z*d];
}
function computeFrames(){
 if(clip&&poseMode)return sampleClip();
 frames=[];
 function solve(i){
  if(frames[i])return frames[i];
  const j=joints[i],parent=j.parent<0?null:solve(j.parent);
  const rest=parent?parent.map(j.head):j.head,p=add3(add3(rest,rotate(parent?.r||identity,j.offset)),poseMode?poseMoves[i]||zero():zero());
  const r=product(parent?.r||identity,localRotation(i)),axis=un(direction(j));
  const linear=product(r,identity.map((v,k)=>v+(j.scale-1)*axis[Math.floor(k/3)]*axis[k%3]));
  const shift=sub(p,rotate(linear,j.head)),map=x=>add3(rotate(linear,x),shift);
  return frames[i]={p,r,map,end:map(j.end),matrix:[...linear,...shift]};
 }
 joints.forEach((_,i)=>solve(i));
 // Keep the feet planted while the hips descend in the squat.
 if(poseMode&&$('motion').selectedIndex===2&&byName.has('LeftFoot')){
  const foot=byName.get('LeftFoot'),posed=frames;
  poseMode=false;computeFrames();poseMode=true;
  const delta=sub(frames[foot].p,posed[foot].p);frames=posed;
  for(const f of frames){
   f.p=add3(f.p,delta);f.end=add3(f.end,delta);
   for(let k=0;k<3;k++)f.matrix[9+k]+=delta[k];
  }
 }
}
// Remap original influences to the appropriate half when a joint is inserted.
let lastJoints='';
function prepareWeights(){
 const key=JSON.stringify(joints.slice(bones.length).map(j=>[j.source,j.head,j.end]));
 if(key===lastJoints&&MS.every(m=>m.skin==null||m.weights))return;
 lastJoints=key;
 const splits=new Map();
 joints.forEach((j,i)=>{
  if(i<bones.length)return;
  if(!splits.has(j.source))splits.set(j.source,[]);
  splits.get(j.source).push(i);
 });
 for(const m of MS){
  if(m.skin==null)continue;
  const raw=new Uint16Array(B,m.skin,m.n*m.stride*2);
  m.weights=splits.size?raw.slice():raw;
  m.normals=new Int16Array(B,m.nr,m.n*4);m.newNormals=new Int16Array(m.normals.length);
  if(!splits.size)continue;
  for(let k=0;k<raw.length;k+=2){
   const candidates=splits.get(raw[k]);if(!raw[k+1]||!candidates)continue;
   const v=Math.floor(k/(2*m.stride))*3,base=initial[raw[k]],axis=direction(base);
   let best=0;
   for(const i of candidates){
    const h=joints[i].head,d=dot(sub(h,base.head),axis);
    if(d>best&&(m.R[v]-h[0])*axis[0]+(m.R[v+1]-h[1])*axis[1]+(m.R[v+2]-h[2])*axis[2]>=0){
     m.weights[k]=i;best=d;
    }
   }
  }
 }
}
function upload(m,n){
 gl.bindBuffer(gl.ARRAY_BUFFER,m.bp);gl.bufferSubData(gl.ARRAY_BUFFER,0,m.P);
 gl.bindBuffer(gl.ARRAY_BUFFER,m.bn);gl.bufferSubData(gl.ARRAY_BUFFER,0,n);
}
function deform(hairOnly=false){
 if(!hairOnly){computeFrames();prepareWeights()}
 const transforms=frames.map(f=>f.matrix);
 for(const m of MS){
  if(D.armario&&!vis(m))continue;
  if(hairOnly?!hairMeshes.includes(m)||!m.hairWeights:!m.weights)continue;
  const src=hairOnly?m.R:m.rest,out=m.P,n=m.normals,dst=m.newNormals,w=hairOnly?m.hairWeights:m.weights,stride=m.stride*2;
  for(let i=0,j=0,k=0;i<src.length;i+=3,j+=4,k+=stride){
   const x=src[i],y=src[i+1],z=src[i+2],u=n[j],v=n[j+1],t=n[j+2];
   let X=0,Y=0,Z=0,U=0,V=0,T=0,total=0;
   for(let a=k;a<k+stride;a+=2){
    const weight=w[a+1];if(!weight)break;
    const f=transforms[w[a]];total+=weight;
    X+=weight*(f[0]*x+f[1]*y+f[2]*z+f[9]);
    Y+=weight*(f[3]*x+f[4]*y+f[5]*z+f[10]);
    Z+=weight*(f[6]*x+f[7]*y+f[8]*z+f[11]);
    U+=weight*(f[0]*u+f[1]*v+f[2]*t);
    V+=weight*(f[3]*u+f[4]*v+f[5]*t);
    T+=weight*(f[6]*u+f[7]*v+f[8]*t);
   }
   if(!total)continue;
   out[i]=X/total;out[i+1]=Y/total;out[i+2]=Z/total;
   const scale=32766/(Math.sqrt(U*U+V*V+T*T)||1);
   dst[j]=U*scale;dst[j+1]=V*scale;dst[j+2]=T*scale;
  }
  upload(m,dst);
 }
}
const overlay=$('skeleton'),pen=overlay.getContext('2d');
function drawBones(M){
 overlay.hidden=rigOpen&&!clip&&!$('showBones').checked;screenJoints=[];
 if(overlay.hidden)return;
 const W=cv.clientWidth,H=cv.clientHeight;
 if(overlay.width!==cv.width||overlay.height!==cv.height){overlay.width=cv.width;overlay.height=cv.height}
 overlay.style.height=H+'px';pen.setTransform(cv.width/W,0,0,cv.height/H,0,0);pen.clearRect(0,0,W,H);
 const project=p=>{
  const at=k=>p[0]*M[k]+p[1]*M[k+4]+p[2]*M[k+8]+M[k+12],w=at(3);
  return w>0&&Math.abs(at(2))<=w?[(1+at(0)/w)*W/2,(1-at(1)/w)*H/2]:null;
 };
 pen.lineCap='round';
 // Dashed links distinguish parent offsets from the actual lengths of bones.
 pen.setLineDash([3,4]);pen.strokeStyle='#163f42';pen.lineWidth=1.5;
 joints.forEach((j,i)=>{
  if(j.parent<0||!visibleBone(j,i)||!visibleBone(joints[j.parent],j.parent))return;
  const a=project(frames[i].p),b=project(frames[j.parent].end);
  if(!a||!b||mag(sub(a,b))<6)return;
  pen.beginPath();pen.moveTo(...a);pen.lineTo(...b);pen.stroke();
 });
 pen.setLineDash([]);
 const draw=i=>{
  if(!visibleBone(joints[i],i))return;
  const f=frames[i],a=project(f.p),b=project(f.end);if(!a)return;
  screenJoints.push({i,a,b,base:a});
  const active=rigOpen?i===selected:grabHair?.index===i,color=active?'#ffd05c':i>=bones.length?'#ff926c':'#77ebde';
  if(b){
   pen.beginPath();pen.moveTo(...a);pen.lineTo(...b);
   pen.strokeStyle='#25211dcb';pen.lineWidth=active?8:5;pen.stroke();
   pen.strokeStyle=color;pen.lineWidth=active?4:2;pen.stroke();
   if(rigOpen&&poseMode&&mag(sub(a,b))>2){
    screenJoints.push({i,a:b,base:a,tip:true});
    pen.beginPath();pen.arc(...b,active?6:3.5,0,Math.PI*2);
    pen.fillStyle='#25211d';pen.fill();pen.strokeStyle=color;pen.lineWidth=2;pen.stroke();
   }
  }
  pen.beginPath();pen.arc(...a,active?7:4,0,Math.PI*2);
  pen.strokeStyle='#25211d';pen.lineWidth=2;pen.fillStyle=color;pen.fill();pen.stroke();
 };
 joints.forEach((_,i)=>{if(i!==selected)draw(i)});if(joints[selected])draw(selected);

}
cv.addEventListener('pointerdown',e=>{
 if(!rigOpen||(clip?!editingClip():!$('showBones').checked)||e.button!==0||e.shiftKey||!e.isPrimary)return;
 const rect=cv.getBoundingClientRect(),x=e.clientX-rect.left,y=e.clientY-rect.top;
 let hit=null,d=11;
 for(const handle of screenJoints){
  const dist=Math.hypot(x-handle.a[0],y-handle.a[1]);
  // At a shared joint the outer ring controls the selected bone, the centre its child.
  if(handle.tip&&handle.i===selected&&dist>=4&&dist<=8){hit=handle;break}
  if(dist<d||(dist===d&&!handle.tip)){hit=handle;d=dist}
 }
 if(!hit&&moving()){
  for(const h of screenJoints){
   if(!h.b)continue;
   const [u,v]=sub(h.b,h.a),dx=x-h.a[0],dy=y-h.a[1];
   const t=(dx*u+dy*v)/(u*u+v*v);
   const dist=Math.hypot(dx-t*u,dy-t*v);
   if(t>=0&&t<=1&&dist<Math.min(7,d)){hit=h;d=dist}
  }
 }
 if(!hit)return;
 e.stopImmediatePropagation();cv.setPointerCapture(e.pointerId);alvo=null;stopMotion();selectBone(hit.i);
 const t=tela(),depth=est.grade?cam.d:dot(sub(t.E,frames[selected].p),telaV(t.V,2));
 const parent=frames[joints[selected].parent]?.r||identity;
 const basis=frames[selected].editBase||product(parent,bones[selected]?.basis||identity);
 if(!poseMode&&!moving())return;
 const start=[...(moving()?moveValue():jointAngles())];
 dragJoint={id:e.pointerId,x:e.clientX,y:e.clientY,V:t.V,unit:2*depth*Math.tan(FOV/2)/cv.clientHeight,
  start,move:moving(),tip:hit.tip,base:hit.base,origin:[x,y],inverse:transpose(basis),original:rotation(start)};
},true);
cv.addEventListener('pointermove',e=>{
 if(!dragJoint||dragJoint.id!==e.pointerId)return;
 const g=dragJoint,x=e.clientX-g.x,y=e.clientY-g.y;
 if(!g.moved&&Math.hypot(x,y)<3)return;
 if(!g.moved)saveEdit();
 g.moved=true;
 if(g.move){
  const v=[0,1,2].map(k=>(g.V[k*4]*x-g.V[k*4+1]*y)*g.unit);
  setMove(add3(g.start,times(v,e.shiftKey?.1:1)));
  structureChanged();return;
 }
 if(poseMode){
  manualPose();
  let axis,angle;
  if(g.tip){
   // Swing in the view plane around the projected pivot without stretching the bone.
   const [u,v]=sub(g.origin,g.base);
   if(Math.hypot(u+x,v+y)<2)return;
   angle=Math.atan2(v*x-u*y,u*(u+x)+v*(v+y));
   axis=telaV(g.V,2);
  }else{
   // A drag at the pivot itself uses the two screen axes, including depth.
   axis=un([0,1,2].map(k=>g.V[4*k]*y+g.V[4*k+1]*x));
   angle=Math.hypot(x,y)*Math.PI/280;
  }
  const delta=spin(un(rotate(g.inverse,axis)),angle);
  const next=eulerNear(product(delta,g.original),jointAngles());
  writeAngles(next.map(v=>+v.toFixed(5)));
 }
 structureChanged();
},true);
for(const name of ['pointerup','pointercancel','lostpointercapture'])cv.addEventListener(name,e=>{
 if(dragJoint?.id===e.pointerId){dragJoint=null;e.stopImmediatePropagation()}
},true);
function stopMotion(){playing=false;$('playRig').textContent='Reproduzir'}
function manualPose(){if(clip)return;stopMotion();$('motion').value='';$('phase').value=0}
function resetPose(){manualPose();angles={};poseMoves={};structureChanged()}
function changeMode(pose){
 poseMode=pose;dragJoint=null;stopMotion();$('resetRig').hidden=pose;
 $('structure').setAttribute('aria-pressed',!pose);$('pose').setAttribute('aria-pressed',pose);
 setMoving(false);
 $('editRig').hidden=pose;$('testRig').hidden=!pose;
 structureChanged();
}
$('structure').onclick=()=>changeMode(false);$('pose').onclick=()=>changeMode(true);
$('resetPose').onclick=()=>{saveEdit();resetPose()};
function sampleMotion(){
 const mode=$('motion').selectedIndex,t=+$('phase').value/100;
 if(!mode)return resetPose();
 const s=(1-Math.cos(t*Math.PI*2))/2,w=Math.sin(t*Math.PI*2);
 angles={};
 const turn=(name,x=0,y=0,z=0)=>{
  if(byName.has(name)){const i=byName.get(name);angles[i]=boundAngles(i,[x,y,z].map(Math.round))}
 };
 for(const side of ['Left','Right']){
  const sign=side==='Left'?1:-1;
  if(mode===1){turn(side+'Shoulder',0,-sign*18*s);turn(side+'Arm',0,-sign*124*s)}
  if(mode===2){
   turn(side+'UpLeg',-78*s);turn(side+'Leg',108*s);turn(side+'Foot',-30*s);
   turn(side+'Arm',-105*s,sign*18*s);
  }
  if(mode===3){turn(side+'UpLeg',sign*w*39);turn(side+'Leg',Math.max(0,sign*w)*36);turn(side+'Arm',-sign*w*40)}
  if(mode===5)turn(side+'ForeArm',-125*s);
 }
 if(mode===2)turn('Spine',24*s);
 if(mode===4){turn('Spine',0,0,28*w);turn(byName.has('Spine1')?'Spine1':'Spine01',0,0,24*w);turn(byName.has('Spine2')?'Spine2':'Spine02',0,0,14*w)}
 dirtyRig();
}
$('motion').onchange=()=>{
 saveEdit();
 stopMotion();
 if($('motion').selectedIndex===1&&cam.d<dist()*1.38){
  alvo=null;cam.d=dist()*1.38;cam.a=meio.slice();
 }
 $('phase').value=[3,4].includes($('motion').selectedIndex)?25:50;sampleMotion();
};
$('phase').oninput=()=>{saveEdit();stopMotion();if(!$('motion').value){$('motion').selectedIndex=1;$('motion').onchange()}sampleMotion()};
$('playRig').onclick=()=>{
 if(playing)return stopMotion();
 if(!$('motion').value){$('motion').selectedIndex=1;$('motion').onchange()}
 playing=true;lastTick=performance.now();$('playRig').textContent='Pausar';
};
function updateRig(now){
 if(playing&&now-lastTick>=33){
  $('phase').value=(+$('phase').value+Math.max(1,Math.round((now-lastTick)/36)))%101;
  lastTick=now;sampleMotion();
 }
 if(rigDirty){
  deform();rigDirty=false;
  if(poseMode)syncRig();
 }
}
$('rig').onclick=()=>{
 if(medindo)$('trena').click();
 if(marca)$('marcar').click();
 if(clip)stopClip(false);
 resetHair();rigOpen=solta($('rig'));$('rigPanel').hidden=!rigOpen;overlay.hidden=!rigOpen;
 for(const id of ['gira','balanca','vento','puxa',...Array.from($('cx')?.querySelectorAll('input,button')||[],e=>e.id)])if($(id))$(id).disabled=rigOpen;
 if(rigOpen){
  for(const m of MS)if(m.skin!=null)m.rest=m.P.slice();
  buildList();changeMode(true);
 }else{
  stopMotion();dragJoint=null;
  for(const m of MS)if(m.rest){m.P.set(m.rest);upload(m,m.normals||new Int16Array(B,m.nr,m.n*4));delete m.rest}
 }
 sujo=true;
};
$('finishRig').onclick=()=>{
 stopMotion();
 const originalMode=poseMode;poseMode=false;computeFrames();
 const changes=[],coords=p=>p.map(x=>roundCm(x)).join(', ');
 joints.forEach((j,i)=>{
  const orig=initial[i],parent=joints[j.parent]?.name||'raiz';
  if(orig&&orig.parent===j.parent&&j.scale===1&&!mag(j.offset)&&!mag(sub(j.end,orig.end)))return;
  const before=orig?'antes ['+coords(orig.head)+'] → ['+coords(orig.end)+']':'nova junta por divisão de '+initial[j.source].name;
  changes.push(j.name+' (pai '+parent+', '+before+'). Proposta ['+coords(frames[i].p)+'] → ['+coords(frames[i].end)+'], comprimento '+roundCm(originalLength(j)*j.scale)+' cm.');
 });
 poseMode=originalMode;computeFrames();
 const rotations=poseMode?Object.entries(angles).filter(([i,a])=>joints[i]&&mag(a)).map(([i,a])=>joints[i].name+(bones[i]?.basis?' (eixos locais)':'')+' ['+a.join(', ')+']'):[];
 const translations=poseMode?Object.entries(poseMoves).filter(([i,v])=>joints[i]&&mag(v)).map(([i,v])=>joints[i].name+' ['+coords(v)+']'):[];
 $('rigPrompt').value=[
  translations.length?'Deslocamentos de pose em cm [X, Y, Z] — '+translations.join(', ')+'.':'',
  'Avalie a viabilidade de alterar o rig de '+D.titulo+' ('+D.id+', versão '+D.versao+'). Não altere o jogo nem o modelo original sem aprovação.',
  'Coordenadas de repouso em cm [X, Y, Z], frente −Y, altura Z. Os descendentes acompanham o pai.',
  changes.join('\n')||'Sem edição estrutural. Avalie a pose e os possíveis ajustes de rig.',
  'Partes visíveis — '+[...new Set(MS.filter(vis).map(m=>D.armario?.partes[m.peca]?.objetos[0]||m.peca))].join(', ')+'.',
  poseMode&&$('unmask').checked?'Teste com a pele oculta revelada. Compare também com a máscara normal do jogo.':'',
  poseMode&&$('motion').value?'Teste — '+$('motion').value+', fase '+$('phase').value+'%.':'',
  rotations.length?'Rotações de teste em graus [X, Y, Z], relativas ao pai — '+rotations.join(', ')+'.':'',
  'Verifique pesos, torções, vazamento de pele, estiramento da roupa, encaixes e compatibilidade com animações. A prévia estima pesos nas divisões. Indique riscos, alternativas e testes antes de implementar.'
 ].filter(Boolean).join('\n');
 $('proposal').hidden=false;$('rigStatus').textContent='Rascunho gerado. Revise antes de adicionar.';
 $('rigPrompt').scrollIntoView({block:'nearest'});sujo=true;
};
$('copyRig').onclick=async()=>{
 try{await navigator.clipboard.writeText($('rigPrompt').value);$('rigStatus').textContent='Copiado.'}
 catch{$('rigPrompt').select();$('rigStatus').textContent='Use Ctrl+C para copiar.'}
};
$('saveRig').onclick=()=>{
 const text=$('rigPrompt').value.trim(),field=$('geral');
 if(!text)return;
 if(!field.value.includes(text)){
  const full=[field.value,text].filter(Boolean).join('\n\n');
  if(full.length>4000){$('rigStatus').textContent='O pedido geral aceita até 4.000 caracteres. Copie o rascunho completo ou resuma antes de adicionar.';return}
  field.value=full;guarda();
 }
 $('rigStatus').textContent='Adicionado ao pedido geral.';
};


// Miniatura 3D: a câmera tem a mesma orientação da cena e o pivô fica no centro.
const widget=$('axisWidget'),dial=$('axis3d'),axisButtons=[];
const tauAxis=2*Math.PI,ringSteps=128;
let rotating=null,highlight=-1,ringView=[],paintRings=null;
function createRings(){
 const g=dial.getContext('webgl2',{alpha:true,antialias:true,depth:true});
 if(!g)throw Error('Não foi possível abrir o controle 3D.');
 const program=g.createProgram();
 function shader(type,code){
  const s=g.createShader(type);
  g.shaderSource(s,'#version 300 es\nprecision highp float;\n'+code);g.compileShader(s);
  if(!g.getShaderParameter(s,g.COMPILE_STATUS))throw Error(g.getShaderInfoLog(s));
  g.attachShader(program,s);
 }
 shader(g.VERTEX_SHADER,`
 uniform vec3 u,v;
 uniform float radius,width,angle;
 out vec3 normal;
 out float depth,mark;
 void main(){
  int corner=int[6](0,1,2,2,1,3)[gl_VertexID%6];
  int cell=gl_VertexID/6;
  float a=6.2831853*float(cell/12+corner%2)/128.;
  float b=6.2831853*float(cell%12+corner/2)/12.;
  vec3 radial=u*cos(a)+v*sin(a);
  normal=radial*cos(b)+cross(u,v)*sin(b);
  vec3 p=radius*radial+width*(1.+.58*smoothstep(.99,.999,cos(a-angle)))*normal;
  depth=p.z;mark=cos(a-angle);
  gl_Position=vec4(p.xy,-p.z,1.-p.z*.16);
 }`);
 shader(g.FRAGMENT_SHADER,`
 uniform vec3 tint;
 uniform float emphasis;
 in vec3 normal;
 in float depth,mark;
 out vec4 pixel;
 void main(){
  vec3 n=normalize(normal);
  float light=.76+.32*max(0.,dot(n,normalize(vec3(-.4,.65,1.))));
  vec3 c=mix(tint,vec3(1.),.14*emphasis)*light;
  c=mix(c,vec3(.98,.96,.91),.42*smoothstep(.0,.6,-depth));
  pixel=vec4(mix(c,vec3(1.),.70*smoothstep(.994,.998,mark)),1.);
 }`);
 g.linkProgram(program);
 if(!g.getProgramParameter(program,g.LINK_STATUS))throw Error(g.getProgramInfoLog(program));
 const loc=n=>g.getUniformLocation(program,n);
 const colors=[[.94,.22,.18],[.06,.71,.36],[.13,.45,.98]];
 g.useProgram(program);g.enable(g.DEPTH_TEST);
 return ()=>{
  const size=Math.round(dial.clientWidth*Math.max(2,devicePixelRatio));
  if(dial.width!==size||dial.height!==size){dial.width=size;dial.height=size}
  g.viewport(0,0,size,size);g.clear(g.COLOR_BUFFER_BIT|g.DEPTH_BUFFER_BIT);
  ringView.forEach(({u,v,radius},k)=>{
   const active=k===highlight;
   g.uniform3fv(loc('u'),u);g.uniform3fv(loc('v'),v);
   g.uniform3fv(loc('tint'),axisButtons[k].disabled?[.65,.65,.65]:colors[k]);
   g.uniform1f(loc('emphasis'),+active);
   g.uniform1f(loc('width'),active?.051:.033);
   g.uniform1f(loc('radius'),radius);
   g.uniform1f(loc('angle'),(jointAngles()[k])*Math.PI/180);
   g.drawArrays(g.TRIANGLES,0,ringSteps*12*6);
  });
 };
}
function drawAxisWidget(V){
 widget.hidden=!rigOpen||(!poseMode&&!moving())||(!!clip&&!editingClip())||sketchOpen;
 if(widget.hidden)return;
 $('axisJoint').textContent=joints[selected].name;
 dial.hidden=$('axisValues').hidden=moving();
 $('move3d').hidden=$('moveValues').hidden=!moving();
 if(moving())return drawMove(V);
 if(!paintRings)paintRings=createRings();
 const parent=frames[joints[selected].parent]?.r||identity;
 const base=frames[selected].editBase||product(parent,bones[selected]?.basis||identity);
 const view=product([0,1,2].flatMap(i=>telaV(V,i)),base);
 const values=jointAngles();
 // Rz Ry Rx: cada anel segue exatamente os giros que precedem seu eixo.
 ringView=axes.map((a,k)=>{
  const btn=axisButtons[k];
  btn.textContent=a+' '+Math.round(values[k])+'°';
  btn.disabled=$('turn'+a).disabled;
  btn.classList.toggle('current',highlight===k);
  const basis=transpose(product(view,rotation(values.map((d,i)=>i>k?d:0))));
  const column=i=>basis.slice(i*3,i*3+3);
  return {u:column((k+1)%3),v:column((k+2)%3),radius:.89-k*.063};
 });
 paintRings();
}
function dialPoint(e){
 const box=dial.getBoundingClientRect();
 return [2*(e.clientX-box.left)/box.width-1,1-2*(e.clientY-box.top)/box.height];
}
function ringPoint({u,v,radius},a){
 const [x,y,z]=add3(times(u,radius*Math.cos(a)),times(v,radius*Math.sin(a)));
 return [x/(1-.16*z),y/(1-.16*z),z];
}
// Distância ao arco projetado. Em um cruzamento vence o trecho à frente.
function pickRing(point){
 let best=null;
 ringView.forEach((ring,k)=>{
  if(axisButtons[k].disabled)return;
  let prev=ringPoint(ring,0);
  for(let i=1;i<=ringSteps;i++){
   const next=ringPoint(ring,i*tauAxis/ringSteps);
   const x=next[0]-prev[0],y=next[1]-prev[1],dx=point[0]-prev[0],dy=point[1]-prev[1];
   const t=Math.min(1,Math.max(0,(x*dx+y*dy)/(x*x+y*y||1)));
   const d=Math.hypot(dx-t*x,dy-t*y),z=prev[2]+t*(next[2]-prev[2]);
   const score=Math.max(0,d-.032)-z*.015;
   if(d<.097&&(!best||score<best.score))best={k,ring,angle:(i-1+t)*tauAxis/ringSteps,score};
   prev=next;
  }
 });
 return best;
}
function planeAngle({u,v},[x,y]){
 const normal=cruz(u,v),ray=[-.16*x,-.16*y,1],origin=[x,y,0];
 const pos=add3(origin,times(ray,-dot(normal,origin)/dot(normal,ray)));
 return Math.atan2(dot(pos,v),dot(pos,u));
}
function focusRing(k){
 if(k!==highlight){highlight=k;sujo=true}
 dial.style.cursor=rotating?'grabbing':k<0?'default':'grab';
}
function changeAxis(k,degrees){
 if(!Number.isFinite(degrees))return;
 saveEdit();const v=jointAngles().slice();v[k]=degrees;
 manualPose();writeAngles(v);dirtyRig();
}
function startRotation(e,k,hit){
 if(e.button!==0||rotating||axisButtons[k].disabled)return;
 e.preventDefault();e.currentTarget.setPointerCapture(e.pointerId);stopMotion();
 const point=dialPoint(e),g=rotating={id:e.pointerId,k,index:selected,point};
 if(hit){
  g.ring=hit.ring;
  const {u,v}=hit.ring;
  if(Math.abs(cruz(u,v)[2])<.22){
   // Visto de perfil o plano não tem inversa estável. Siga a tangente do lado tocado.
   const a=hit.angle,delta=sub(ringPoint(hit.ring,a+.04),ringPoint(hit.ring,a-.04));
   g.tangent=un(delta.slice(0,2));g.radius=hit.ring.radius;
  }else g.last=planeAngle(hit.ring,point);
 }
 focusRing(k);
}
function moveRotation(e){
 const g=rotating,point=dialPoint(e);
 if(!g){if(e.currentTarget===dial)focusRing(pickRing(point)?.k??-1);return}
 if(e.pointerId!==g.id||g.index!==selected||!e.currentTarget.hasPointerCapture(g.id))return;
 const delta=sub(point,g.point);
 let degrees=delta[0]*dial.clientWidth/2;
 if(g.tangent)degrees=(delta[0]*g.tangent[0]+delta[1]*g.tangent[1])*180/(Math.PI*g.radius);
 else if(g.ring){
  if(Math.hypot(...point)<.06)return;
  const next=planeAngle(g.ring,point),diff=next-g.last;
  degrees=Math.atan2(Math.sin(diff),Math.cos(diff))*180/Math.PI;g.last=next;
 }
 changeAxis(g.k,(jointAngles()[g.k])+degrees*(e.shiftKey?.1:1));
 g.point=point;
}
function bindRotation(area){
 area.onpointermove=moveRotation;
 area.onpointerleave=()=>{if(!rotating)focusRing(-1)};
 area.onlostpointercapture=area.onpointercancel=area.onpointerup=e=>{
  if(rotating?.id===e.pointerId){rotating=null;focusRing(-1)}
 };
}
bindRotation(dial);
dial.onpointerdown=e=>{const hit=pickRing(dialPoint(e));if(hit)startRotation(e,hit.k,hit)};
axes.forEach((a,k)=>{
 const button=document.createElement('button');axisButtons.push(button);
 button.dataset.axis=k;button.title='Girar '+a+' · arraste ou use as setas. Duplo clique para zerar.';
 button.setAttribute('aria-label','Girar eixo '+a);
 $('axisValues').append(button);bindRotation(button);
 button.onpointerdown=e=>startRotation(e,k);
 button.ondblclick=()=>changeAxis(k,0);
 button.onkeydown=e=>{
  if(e.key==='ArrowLeft'||e.key==='ArrowRight'){
   e.preventDefault();changeAxis(k,(jointAngles()[k])+(e.key==='ArrowRight'?1:-1)*(e.shiftKey?.1:1));
  }
 };
});
