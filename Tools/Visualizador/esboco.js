// Freeze a composited view. Strokes and eraser live on a separate transparent layer.
const ink=$('ink'),paper=document.createElement('canvas'),marks=document.createElement('canvas');
let sketchOpen=false,tool='Livre',strokes=[],redo=[],stroke=null,sketchKey='',unsaved=false,saving=false;
const sketchStatus=msg=>$('sketchStatus').textContent=msg;
for(const [name,color] of [['Vermelho','#df2538'],['Laranja','#ff8d12'],['Amarelo','#ffde21'],['Verde','#18af59'],['Azul','#1866ff'],['Violeta','#ac43e0'],['Branco','#ffffff'],['Preto','#12141a']]){
 const b=bot('',null,()=>{$('inkColor').value=color});
 b.style.background=color;b.title=name;b.setAttribute('aria-label',name);$('swatches').append(b);
}
for(const name of ['Livre','Reta','Seta','Elipse','Borracha']){
 const b=bot(name,name===tool,()=>{
  tool=name;for(const child of $('pens').children)child.setAttribute('aria-pressed',child===b);
 });
 $('pens').append(b);
}
$('inkWidth').oninput=()=>$('inkWidth').nextElementSibling.textContent=$('inkWidth').value+' px';
function paintStroke(ctx,s){
 const [a,b]=s.points[0],[x,y]=s.points.at(-1);
 ctx.save();ctx.strokeStyle=s.color;ctx.fillStyle=s.color;ctx.lineWidth=s.width;
 ctx.lineCap='round';ctx.lineJoin='round';ctx.beginPath();
 if(s.mode==='Borracha')ctx.globalCompositeOperation='destination-out';
 if(s.mode==='Elipse')ctx.ellipse((a+x)/2,(b+y)/2,Math.abs(x-a)/2,Math.abs(y-b)/2,0,0,Math.PI*2);
 else if(s.mode==='Reta'||s.mode==='Seta'){
  ctx.moveTo(a,b);ctx.lineTo(x,y);
  if(s.mode==='Seta'){
   const t=Math.atan2(y-b,x-a),len=Math.min(Math.hypot(x-a,y-b)*.45,s.width*4+10);
   for(const d of [-.5,.5]){ctx.moveTo(x,y);ctx.lineTo(x-len*Math.cos(t+d),y-len*Math.sin(t+d))}
  }
 }else{
  ctx.moveTo(a,b);ctx.lineTo(a+.01,b);
  for(const p of s.points)ctx.lineTo(...p);
 }
 ctx.stroke();ctx.restore();
}
function repaint(){
 const ctx=marks.getContext('2d');ctx.clearRect(0,0,ink.width,ink.height);
 for(const s of strokes)paintStroke(ctx,s);
 if(stroke)paintStroke(ctx,stroke);
 const out=ink.getContext('2d');out.drawImage(paper,0,0);out.drawImage(marks,0,0);
 $('undoInk').disabled=!strokes.length;$('redoInk').disabled=!redo.length;
 $('clearInk').disabled=!strokes.length;
 $('attachSketch').disabled=saving||!strokes.length||!unsaved;
}
function inkPoint(e){
 const box=ink.getBoundingClientRect(),scale=Math.min(box.width/ink.width,box.height/ink.height);
 return [(e.clientX-box.left-box.width/2)/scale+ink.width/2,(e.clientY-box.top-box.height/2)/scale+ink.height/2];
}
ink.onpointerdown=e=>{
 if(e.button!==0||stroke||saving)return;
 ink.setPointerCapture(e.pointerId);
 stroke={id:e.pointerId,mode:tool,width:+$('inkWidth').value*ink.width/cv.clientWidth,color:$('inkColor').value,points:[inkPoint(e)]};
 repaint();
};
ink.onpointermove=e=>{if(stroke?.id===e.pointerId){stroke.points.push(inkPoint(e));repaint()}};
ink.onpointerup=e=>{
 if(stroke?.id!==e.pointerId)return;
 stroke.points.push(inkPoint(e));strokes.push(stroke);stroke=null;redo=[];unsaved=true;repaint();
};
ink.onpointercancel=()=>{stroke=null;repaint()};
$('undoInk').onclick=()=>{if(strokes.length){redo.push(strokes.pop());unsaved=true;repaint()}};
$('redoInk').onclick=()=>{if(redo.length){strokes.push(redo.pop());unsaved=true;repaint()}};
$('clearInk').onclick=()=>{redo.push(...strokes.reverse());strokes=[];unsaved=true;repaint()};
$('sketchText').oninput=()=>{unsaved=true;repaint()};
async function captureView(){
 if(!cv.clientWidth||!cv.clientHeight)return;
 desenha();
 const scale=Math.min(1,2400/Math.max(cv.width,cv.height));
 for(const c of [ink,paper,marks]){c.width=Math.round(cv.width*scale);c.height=Math.round(cv.height*scale)}
 const g=paper.getContext('2d'),w=ink.width,h=ink.height;
 const grad=g.createRadialGradient(w*.5,h*.4,0,w*.5,h*.4,Math.hypot(w*.5,h*.6));
 grad.addColorStop(0,'#c9bda8');grad.addColorStop(1,'#8f8371');g.fillStyle=grad;g.fillRect(0,0,w,h);
 const layer=c=>{if(!c.hidden&&c.width&&c.height)g.drawImage(c,0,0,w,h)};
 layer(grid);layer(cv);layer(overlay);
 if(!grid.hidden){
  const s=w/cv.clientWidth;g.font='bold '+14*s+'px Segoe UI';g.fillStyle='#241c15';g.fillText($('escala').textContent,15*s,24*s);
 }
 if(!fio.hidden){
  const v=svg.cloneNode(true);
  v.setAttribute('width',w);v.setAttribute('height',h);v.setAttribute('viewBox','0 0 '+cv.clientWidth+' '+cv.clientHeight);
  const img=new Image();img.src='data:image/svg+xml;charset=utf-8,'+encodeURIComponent(new XMLSerializer().serializeToString(v));
  try{await img.decode();g.drawImage(img,0,0,w,h)}catch{sketchStatus('A trena não entrou na captura.')}
 }
 for(const [k,p] of peds.entries()){
  if(p.estado==='feito')continue;
  const x=parseFloat(p.el.style.left)*w/cv.clientWidth,y=parseFloat(p.el.style.top)*h/cv.clientHeight;
  g.beginPath();g.arc(x,y,13*w/cv.clientWidth,0,Math.PI*2);g.fillStyle='#a4502f';g.fill();
  g.fillStyle='white';g.textAlign='center';g.font='bold '+13*w/cv.clientWidth+'px Segoe UI';g.fillText(String(k+1),x,y+4*w/cv.clientWidth);
 }
 strokes=[];redo=[];stroke=null;unsaved=false;$('sketchText').value='';repaint();
}
function listSketches(items){
 const key=JSON.stringify(items);if(key===sketchKey)return;sketchKey=key;
 $('sketches').replaceChildren(...items.map((item,i)=>{
  const d=document.createElement('details'),s=document.createElement('summary'),a=document.createElement('a'),img=document.createElement('img'),p=document.createElement('p');
  s.textContent='Esboço '+(i+1)+' · '+(item.estado==='feito'?'atendido':'em aberto');
  a.href='/esboco'+rota+'&id='+item.id;a.target='_blank';a.rel='noopener';img.loading='lazy';img.src=a.href;img.alt='Abrir esboço '+(i+1);
  a.append(img);p.textContent=item.t;d.append(s,a,p);
  if(item.resposta)d.append(feito(item,()=>{}).firstChild||document.createTextNode(item.resposta));
  return d;
 }));
}
function closeSketch(){
 if(saving)return;
 sketchOpen=false;ink.hidden=true;$('sketchPanel').hidden=true;$('sketch').setAttribute('aria-pressed','false');
 for(const e of document.querySelectorAll('[data-freeze]')){e.disabled=false;delete e.dataset.freeze}
 sujo=true;
}
$('sketch').onclick=async()=>{
 if(sketchOpen)return closeSketch();
 sketchOpen=true;$('sketch').setAttribute('aria-pressed','true');$('sketchPanel').hidden=false;
 sketchStatus('A imagem está parada. Desenhe e anexe ao pedido local ou baixe o PNG.');
 if(!unsaved)await captureView();else sketchStatus('Rascunho recuperado. Nova captura substitui este esboço.');
 ink.hidden=false;
 for(const e of document.querySelectorAll('aside button,aside input,aside select,aside textarea,#vistas button')){
  if(!e.disabled&&!e.closest('#sketchPanel,#tools')&&e!==$('sketch')){e.dataset.freeze='1';e.disabled=true}
 }
 $('sketchPanel').scrollIntoView({block:'nearest'});
};
$('newSketch').onclick=async()=>{
 if(unsaved&&!confirm('Substituir o esboço ainda não anexado?'))return;
 await captureView();sketchStatus('Nova imagem capturada.');
};
$('closeSketch').onclick=closeSketch;
$('downloadSketch').onclick=()=>{
 const link=document.createElement('a');link.download=(D.id||'peca')+'-esboco.png';link.href=ink.toDataURL('image/png');link.click();
};
$('attachSketch').hidden=!APP;
$('attachSketch').onclick=async()=>{
 if(saving||!strokes.length)return;
 saving=true;repaint();sketchStatus('Guardando imagem e comentário…');
 const controls=[...$('sketchPanel').querySelectorAll('button:not(:disabled),input,textarea')];
 for(const el of controls)el.disabled=true;
 try{
  const items=await quer('/esboco'+rota,{method:'POST',headers:{'X-Exzel':'1','Content-Type':'application/json'},
    body:JSON.stringify({texto:$('sketchText').value,versao:D.versao,png:ink.toDataURL('image/png').split(',')[1]})});
  unsaved=false;listSketches(items);
  sketchStatus('Esboço '+items.length+' anexado no projeto. Diga no chat “veja os pedidos” para a IA abrir a imagem.');
  listaPecas(D.id);
 }catch(e){sketchStatus('Não foi possível anexar. '+e.message)}
 finally{saving=false;for(const el of controls)el.disabled=false;repaint()}
};
sketchReady=true;listSketches(initialSketches);
addEventListener('beforeunload',e=>{if(saving||(unsaved&&strokes.length)){e.preventDefault();e.returnValue=''}});
