// Eixos da cena. O deslocamento de uma pose não altera o esqueleto de repouso.
function moving(){return $(clip?'clipMove':'rigMove').getAttribute('aria-pressed')==='true'}
function setMoving(enabled){
 dragJoint=null;moveHandles=[];
 $(clip?'clipMove':'rigMove').setAttribute('aria-pressed',enabled);
 arrowDrag=null;
 if(enabled&&!clip)$('showBones').checked=true;
 $('clipUnit').textContent=clip&&enabled?'Deslocamento em cm. Arraste as setas ou a junta.':'Ajuste em graus ou arraste os arcos 3D.';
 dirtyRig();
}
for(const id of ['rigMove','clipMove'])$(id).onclick=()=>{stopMotion();setMoving(!moving());syncRig()};
function moveValue(){
 if(clip)return clip.edits[currentFrame()]?.[selected]?.slice(3)||zero();
 return poseMode?poseMoves[selected]||zero():joints[selected].offset;
}
function setMove(offset){
 if(clip){
  if(editingClip())writeFrame(jointAngles(),offset);
 }else if(poseMode){
  manualPose();poseMoves[selected]=offset;
 }else joints[selected].offset=offset;
}
function setMoveComponent(k,value){
 const v=moveValue().slice();v[k]=value;setMove(v);
}
const moveCanvas=$('move3d'),moveButtons=[];
let arrowDrag=null;
function drawMove(V){
 const W=moveCanvas.clientWidth,H=W;
 if(!W)return;
 const pen=moveCanvas.getContext('2d'),pixels=Math.round(W*devicePixelRatio);
 if(moveCanvas.width!==pixels)moveCanvas.width=moveCanvas.height=pixels;
 pen.setTransform(pixels/W,0,0,pixels/W,0,0);pen.clearRect(0,0,W,H);
 moveHandles=[];
 moveButtons.forEach((btn,k)=>btn.textContent=axes[k]+' '+(+roundCm(moveValue()[k]).toFixed(1)));
 const a=[W/2,H/2],colors=['#eb423b','#27bb62','#2588ff'],size=W/2-22;
 const scale=2*cam.d*Math.tan(FOV/2)/cv.clientHeight;
 const vec=axes.map((_,k)=>[V[k*4],-V[k*4+1]]);
 pen.save();pen.translate(...a);pen.lineJoin='round';pen.textAlign='center';pen.textBaseline='middle';pen.font='bold 13px system-ui';
 function shape(points,color,width=1.6){
  pen.beginPath();points.forEach(pt=>pen.lineTo(...pt));pen.closePath();
  pen.fillStyle=color;pen.fill();pen.strokeStyle='#172331e8';pen.lineWidth=width;pen.stroke();
 }
 for(let k=0;k<3;k++){
  const i=(k+1)%3,j=(k+2)%3,u=vec[i],v=vec[j],det=u[0]*v[1]-u[1]*v[0];
  if(Math.abs(det)<.25)continue;
  const lo=size*.19,hi=size*.41;
  const solve=(x,y)=>[(x*v[1]-y*v[0])/det,(y*u[0]-x*u[1])/det];
  const points=[[lo,lo],[hi,lo],[hi,hi],[lo,hi]].map(([x,y])=>add3(times(u,x),times(v,y)));
  shape(points,colors[k]+'a8',1);
  moveHandles.push({hit:(x,y)=>solve(x-a[0],y-a[1]).every(n=>n>=lo&&n<=hi),
   drag:(x,y)=>{const d=zero(),[s,t]=solve(x,y);d[i]=s*scale;d[j]=t*scale;return d}});
 }
 for(const k of [0,1,2].sort((i,j)=>V[i*4+2]-V[j*4+2])){
  const v=vec[k],length=mag(v),color=colors[k];
  // Um eixo visto de frente ganha uma direção diagonal para arrastar em profundidade.
  const endOn=length<.18,dir=endOn?[-.707,.707]:times(v,1/length);
  const len=endOn?size*.8:Math.max(size*.72,size*length),along=(x,y)=>x*dir[0]+y*dir[1];
  pen.save();pen.rotate(Math.atan2(dir[1],dir[0]));
  shape([[7,-2.7],[len-16,-2.7],[len-16,-7],[len,0],[len-16,7],[len-16,2.7],[7,2.7]],color);
  pen.restore();
  const b=times(dir,len+9);
  pen.beginPath();pen.arc(...b,10,0,2*Math.PI);pen.fillStyle='#152330';pen.fill();
  pen.strokeStyle=color;pen.lineWidth=2;pen.stroke();
  pen.fillStyle='white';pen.fillText(axes[k],...b);
  moveHandles.unshift({hit:(x,y)=>{
   x-=a[0];y-=a[1];const s=along(x,y);
   return s>9&&s<len+20&&Math.abs(x*dir[1]-y*dir[0])<(s>len-18?11:6);
  },drag:(x,y)=>{const d=zero();d[k]=along(x,y)*scale/(endOn?1:length);return d}});
 }
 pen.beginPath();pen.arc(0,0,7,0,Math.PI*2);pen.fillStyle='#fff8dd';pen.fill();pen.strokeStyle='#172331';pen.stroke();
 pen.restore();
}
function pickMove(x,y){return moveHandles.find(h=>h.hit(x,y))}

function bindMove(el,getHandle){
 const hit=e=>{
  const rect=el.getBoundingClientRect();
  return getHandle(e.clientX-rect.left,e.clientY-rect.top);
 };
 el.onpointerdown=e=>{
  if(e.button||arrowDrag||!moving())return;
  const handle=hit(e);if(!handle)return;
  e.preventDefault();stopMotion();el.setPointerCapture(e.pointerId);
  arrowDrag={id:e.pointerId,index:selected,x:e.clientX,y:e.clientY,handle,offset:moveValue().slice()};
  el.style.cursor='grabbing';
 };
 el.onpointermove=e=>{
  const g=arrowDrag;
  if(!g){el.style.cursor=hit(e)?'grab':'default';return}
  if(e.pointerId!==g.id||!el.hasPointerCapture(g.id)||selected!==g.index||!moving())return;
  const x=e.clientX-g.x,y=e.clientY-g.y;
  if(!g.changed&&!x&&!y)return;
  if(!g.changed)saveEdit();
  g.changed=true;
  const step=times(g.handle.drag(x,y),e.shiftKey?.1:1);
  g.offset=add3(g.offset,step);g.x=e.clientX;g.y=e.clientY;
  setMove(g.offset);structureChanged();
 };
 el.onpointerup=el.onlostpointercapture=el.onpointercancel=e=>{
  if(arrowDrag?.id===e.pointerId){arrowDrag=null;el.style.cursor='grab'}
 };
}
bindMove(moveCanvas,pickMove);
axes.forEach((axis,k)=>{
 const btn=document.createElement('button');
 btn.title='Mover em '+axis+' (cm). Arraste ou use as setas. Duplo clique para zerar.';
 btn.setAttribute('aria-label','Mover eixo '+axis+' em centímetros');
 $('moveValues').append(btn);moveButtons.push(btn);
 bindMove(btn,()=>({drag:x=>{const d=zero();d[k]=x*.001;return d}}));
 const edit=v=>{saveEdit();setMoveComponent(k,v);structureChanged()};
 btn.ondblclick=()=>edit(0);
 btn.onkeydown=e=>{
  if(['ArrowLeft','ArrowRight'].includes(e.key)){
   e.preventDefault();edit(moveValue()[k]+(e.key==='ArrowLeft'?-1:1)*(e.shiftKey?.0001:.001));
  }
 };
});
