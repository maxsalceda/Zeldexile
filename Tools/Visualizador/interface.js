$('brandIcon').src=document.querySelector('link[rel="icon"]').href;
// Navigation is independent of mesh loading. A saved link always opens the same piece.
const node=(tag,cls,text)=>{
 const e=document.createElement(tag);if(cls)e.className=cls;if(text!=null)e.textContent=text;return e;
};
const action=(title,fn,pressed)=>{
 const e=node('button','',title);e.type='button';e.onclick=fn;
 if(pressed!==undefined)e.setAttribute('aria-pressed',pressed);return e;
};
const normalizeText=t=>t.normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase();
const readList=k=>{try{const a=JSON.parse(localStorage.getItem('exzel-'+k));return Array.isArray(a)?a:[]}catch{return []}};
const saveList=(k,a)=>{try{localStorage.setItem('exzel-'+k,JSON.stringify(a))}catch{}};
let wardrobe=null;
let catalog=[],currentPiece,filters={},favorites=readList('favoritos'),recent=readList('recentes');
const categoryOrder=['Heróis','Cabelos','Roupas','Moradores','Boss','Mobs comuns','Animais domésticos','Objetos','Árvores','Plantas e pedras','Esculturas e ruínas','Peixes','Em aprovação'];
const groupOf=p=>p.categoria||p.grupo;
const unique=(list,k)=>[...new Set(list.map(p=>p[k]).filter(Boolean))];
// O nome da malha continua disponível para vestir a peça e buscar pelo nome original.
function garmentLabel(p,filtered=false){
 const name=p.titulo.split(',')[0];
 if(p.tipo!=='Peitoral')return name;
 const suffix=name.slice(p.parte.length).trim();
 if(!filtered||!suffix)return ('Peitoral '+suffix).trim();
 const variant=suffix.replace(/^(da|de|do|das|dos) /i,'');
 return variant.charAt(0).toUpperCase()+variant.slice(1);
}
const isHero=p=>p.grupo==='Heróis';
const listForHero=dono=>catalog.filter(p=>isHero(p)&&p.dono===dono);

function locatePiece(p){
 filters={category:groupOf(p)};
 if(isHero(p))Object.assign(filters,{dono:p.dono,section:p.id.endsWith('_solto')?'Cabelos':'Trajes'});
 if(p.grupo==='Cabelos')filters.style=p.dono+' · '+p.penteado;
 if(groupOf(p)==='Roupas')filters.tipo=p.tipo;
 $('busca').value='';
}
function rememberPath(p){
 try{sessionStorage.setItem('exzel-catalogo',JSON.stringify({target:p.id,filters,query:$('busca').value}))}catch{}
}
function categoryLink(p){
 const a=node('a');a.href='?peca='+encodeURIComponent(p.id);
 a.onclick=()=>rememberPath(p);
 return a;
}
// CDS de referência das capturas zxmapinguari e zxipupiara. O ponto de
// espera fica sob a água, antes da primeira aparição visível.
const bossPlaces={
 mapinguari:[['Mesa Norte','78.00, 382.00, 212.92, 172.0']],
 ipupiara:[['Saída do mar','455.34, -1292.19, 77.33, 92.5'],
           ['Entrada na areia','423.23, -1294.98, 78.82, 93.1'],
           ['Espera submersa','505.00, -1288.00, 75.58, 92.5']]
};
function placeRow([name,cds]){
 const row=node('div','bossCds'),text=node('code','',cds);
 const button=action('Copiar CDS',async()=>{
  let copied=false;
  try{await navigator.clipboard.writeText(cds);copied=true}
  catch{
   const range=document.createRange(),selection=getSelection();
   range.selectNodeContents(text);selection.removeAllRanges();selection.addRange(range);
   try{copied=document.execCommand('copy')}catch{}
   if(copied)selection.removeAllRanges();
  }
  button.textContent=copied?'Copiado ✓':'Use Ctrl+C';
  clearTimeout(button.reset);button.reset=setTimeout(()=>button.textContent='Copiar CDS',1800);
 });
 button.title='Copiar X, Y, Z, H · '+name;
 button.setAttribute('aria-label','Copiar CDS · '+name);
 text.title='X, Y, Z, H';
 row.append(node('span','',name),button,text);return row;
}
function showPieceHeader(){
 const p=currentPiece;
 if($('tool-requests')){
  if(p.pedidos)$('tool-requests').dataset.count=p.pedidos;
  else delete $('tool-requests').dataset.count;
 }
 $('pieceType').textContent=[groupOf(p),!isHero(p)&&p.dono].filter(Boolean).join('  /  ');
 $('favorite').hidden=false;
 const star=favorites.includes(p.id);
 $('favorite').textContent=star?'★':'☆';
 $('favorite').setAttribute('aria-pressed',star);
 $('favorite').title=star?'Remover dos favoritos':'Adicionar aos favoritos';
 $('favorite').setAttribute('aria-label',$('favorite').title);
 $('favorite').onclick=()=>{
  favorites=star?favorites.filter(id=>id!==p.id):[p.id,...favorites];
  saveList('favoritos',favorites);showPieceHeader();renderCatalog();
 };
 const relations=$('related');relations.replaceChildren();
 if(bossPlaces[p.id]){
  const places=node('details','bossPlaces');
  places.append(node('summary','','CDS de aparição'),...bossPlaces[p.id].map(placeRow));
  relations.append(places);
 }
 if(p.conjunto&&p.conjunto!==p.id){
  const whole=catalog.find(q=>q.id===p.conjunto);
  if(whole){
   const link=node('a','','Abrir conjunto ↗');link.href='?peca='+encodeURIComponent(whole.id);link.title=whole.titulo;relations.append(link);
  }
 }
}
function renderCatalog(){
 const area=$('filters'),results=$('todas'),shortcuts=$('shortcuts');
 const query=normalizeText($('busca').value.trim()),scope=filters.quick||'Catálogo';
 const jump=(state,focus)=>{
  filters=state;$('busca').value='';$('catalogBody').scrollTop=0;renderCatalog();
  if(focus)$(focus)?.focus({preventScroll:true});
 };
 shortcuts.replaceChildren(...['Catálogo','Favoritos','Recentes'].map(name=>
  action(name,()=>jump(name==='Catálogo'?{}:{quick:name}),!query&&scope===name)));
 area.replaceChildren();results.replaceChildren();
 let list=catalog;
 function select(label,key,values,all,change){
  const block=node('label','field',label),input=node('select');
  input.id='filter-'+key;
  if(all)input.add(new Option(all,''));
  for(const v of values)input.add(new Option(v,v));
  input.value=filters[key]||'';input.onchange=()=>change(input.value,input.id);
  block.append(input);area.append(block);
 }
 function segment(names,key){
  const bar=node('div','segments');
  for(const v of names)bar.append(action(v,()=>jump({category:filters.category,dono:filters.dono,[key]:v}),filters[key]===v));
  area.append(bar);
 }
 function field(title,key,all){
  const options=unique(list,key);
  if(options.length<2&&!filters[key])return;
  if(!options.includes(filters[key]))delete filters[key];
  select(title,key,options,all,(v,id)=>{
   const next={...filters,[key]:v};
   const keys=['tipo','dono','traje','nomePeca','familia'];
   for(const after of keys.slice(keys.indexOf(key)+1))if(!(after==='dono'&&filters.category==='Heróis'))delete next[after];
   jump(next,id);
  });
  if(filters[key])list=list.filter(p=>p[key]===filters[key]);
 }
 let view='normal';
 if(query){
  const terms=query.split(/\s+/);
  list=catalog.filter(p=>{
   const text=normalizeText([p.titulo,p.id,p.grupo,p.categoria,p.dono,p.traje,p.penteado,p.parte,p.tipo,p.variacao].filter(Boolean).join(' '));
   return terms.every(term=>text.includes(term));
  });
  area.append(node('p','sectionLabel','Busca em todo o catálogo'));
 }else if(scope!=='Catálogo'){
  list=scope==='Pedidos'?catalog.filter(p=>p.pedidos):(scope==='Favoritos'?favorites:recent).map(id=>catalog.find(p=>p.id===id)).filter(Boolean);
  if(scope==='Pedidos')area.append(node('p','sectionLabel','Com pedidos em aberto'));
  field('Categoria','categoria','Todas as categorias');
 }else{
  const cats=unique(catalog,'categoria').sort((a,b)=>categoryOrder.indexOf(a)-categoryOrder.indexOf(b));
  if(!filters.category){
   area.append(node('p','sectionLabel','Categorias'));
   const open=catalog.filter(p=>p.pedidos);
   if(open.length){
    const pending=action('Com pedidos',()=>jump({quick:'Pedidos'}));
    pending.className='categoryRow';pending.append(node('span','',open.length+'  ›'));area.append(pending);
   }
   for(const category of cats){
    const sub=catalog.filter(p=>p.categoria===category);
    const b=action(category,()=>jump({category}));
    b.className='categoryRow';b.append(node('span','',sub.length+'  ›'));area.append(b);
   }
   $('resultHead').hidden=true;return;
  }
  select('Categoria','category',cats,null,(category,id)=>jump({category},id));
  list=catalog.filter(p=>groupOf(p)===filters.category);
  if(filters.category==='Heróis'){
   const heroes=unique(list,'dono');
   if(!heroes.includes(filters.dono)){
    list=list.filter(p=>p.conjunto===p.id&&!p.id.includes('_'));view='chooseHero';
   }else{
    const owner=filters.dono;
    select('Herói','dono',heroes,null,dono=>{
     const options=listForHero(dono);
     const next=options.find(p=>p.traje===currentPiece.traje)||options[0];
     filters={category:'Heróis',dono,section:filters.section};
     rememberPath(next);location.assign('?peca='+encodeURIComponent(next.id));
    });
    filters.section||='Trajes';segment(['Trajes','Cabelos','Peças'],'section');
    if(filters.section==='Trajes'){
     list=list.filter(p=>p.dono===owner&&!p.id.endsWith('_solto'));view='outfit';
    }else if(filters.section==='Cabelos'){
     list=catalog.filter(p=>p.dono===owner&&p.grupo==='Cabelos');view='wornHair';
     field('Penteado','penteado','Todos os penteados');
    }else{
     list=catalog.filter(p=>p.dono===owner&&groupOf(p)==='Roupas');
     field('Parte da roupa','tipo','Todas as partes');field('Traje','traje','Todos os trajes');view='garment';
    }
   }
  }else if(filters.category==='Cabelos'){
   for(const p of list)p.style=p.dono+' · '+p.penteado;
   select('Personagem e penteado','style',unique(list,'style'),'Todos os cabelos',(style,id)=>jump({category:'Cabelos',style},id));
   if(filters.style){
    list=list.filter(p=>p.style===filters.style);view='hair';
   }else{
    list=unique(list,'style').map(style=>list.find(p=>p.style===style&&p.variacao==='Sem chapéu')||list.find(p=>p.style===style));
    view='chooseHair';
   }
  }else if(filters.category==='Roupas'){
   field('Parte da roupa','tipo','Todas as partes');field('Personagem','dono','Todos os personagens');
   field('Traje','traje','Todos os trajes');field('Peça','nomePeca','Todas as peças');view='garment';
  }else if(filters.category==='Boss'){
   list.sort((a,b)=>a.titulo.localeCompare(b.titulo,'pt-BR'));
  }else if(list.some(p=>p.tipo)){
   field('Tipo','tipo','Todos os tipos');
   if(filters.tipo&&list.some(p=>p.familia))field('Família','familia','Todas as famílias');
  }
 }

 $('resultHead').hidden=false;
 const caption=({chooseHero:'Escolha um herói',chooseHair:'Penteados',hair:'Variações',wornHair:'No personagem',outfit:'Conjuntos',garment:'Peças'})[view]||'Resultados';
 $('found').textContent=caption+' · '+list.length;
 $('clearFilters').onclick=()=>jump(query?filters:filters.quick?{quick:filters.quick}:{category:filters.category});
 if(!list.length)results.append(node('p','empty',query?'Nenhuma peça encontrada. Tente outro termo.':scope==='Favoritos'?'Use a estrela ao lado do nome para guardar uma peça.':'Nenhuma peça com estes filtros.'));
 for(const p of list){
  let title=p.titulo,detail=query||scope!=='Catálogo'?groupOf(p):'';
  let target=p;
  if(view==='chooseHero'){title=p.dono;detail='Trajes, cabelos e peças'}
  if(view==='outfit')title=p.traje;
  if(view==='chooseHair'){
   const n=catalog.filter(q=>q.style===p.style).length;
   title=p.penteado;detail=p.dono+' · '+n+(n===1?' variação':' variações');
  }
  if(groupOf(p)==='Roupas'){
   title=garmentLabel(p,view==='garment'&&filters.tipo==='Peitoral')+' · '+p.dono;
   detail='';
  }
  if(view==='hair'||view==='wornHair'){
   title=p.variacao;detail=view==='hair'?p.style:p.penteado;
   if(view==='wornHair')target=catalog.find(q=>q.id===p.conjunto)||p;
  }
  const a=categoryLink(target),label=node('span','resultText',title);
  if(detail)label.append(node('small','',detail));
  if(view==='chooseHair'){a.href+='&vestir=0';a.onclick=()=>{filters.style=p.style;rememberPath(target)}}
  if(view==='garment'||view==='hair')a.href+=filters.category==='Heróis'?'&vestir=1':'&vestir=0';
  a.title=groupOf(p)==='Roupas'?title:target.titulo;
  a.append(label);
  const wear=wardrobe?.matches(p,view);
  if(wear){
   a.onclick=e=>{
    if(e.ctrlKey||e.metaKey||e.shiftKey||e.altKey)return;
    e.preventDefault();
    if(view==='chooseHero'){locatePiece(p);renderCatalog();return}
    wardrobe.apply(p,view);
   };
   a.title='Aplicar · '+title;
  }
  const selected=wear?wardrobe.selected(p,view):target.id===currentPiece.id;
  if(selected)a.setAttribute('aria-current','page');
  if(target.pedidos){const count=node('b','',target.pedidos);count.title='Pedidos em aberto';a.append(count)}
  else if(selected)a.append(node('span','check','✓'));
  else if(view==='chooseHero'||view==='chooseHair')a.append(node('span','','›'));
  results.append(a);
  if(bossPlaces[p.id])results.append(placeRow(bossPlaces[p.id][0]));
 }
}
async function listaPecas(atual){
 const {pecas}=await quer('/lista');
 catalog=pecas;
 // Mude só a navegação. O grupo original continua ligando os clipes e o renderizador.
 const bossNames={mapinguari:'Ciclope',ipupiara:'Tubarão'};
 for(const p of catalog)if(p.grupo==='Criaturas'){
  p.categoria=p.tipo==='Chefes'?'Boss':p.tipo==='Animais domésticos'?p.tipo:'Mobs comuns';
  if(bossNames[p.id])p.titulo=bossNames[p.id]+' · '+p.titulo;
  if(p.tipo==='Outras criaturas')p.tipo='Terrestres';
 }

 for(const p of catalog)if(groupOf(p)==='Roupas'){
  if(p.tipo==='Camisas, peitorais e jaquetas')p.tipo='Peitoral';
  p.nomePeca=p.tipo==='Peitoral'?'Peitoral':p.parte;
 }
 const requested=atual||new URLSearchParams(location.search).get('peca');
 let saved;try{saved=localStorage.getItem('exzel-ultima')}catch{}
 currentPiece=catalog.find(p=>p.id===requested)||catalog.find(p=>p.id===saved)||catalog[0];
 if(!atual){
  recent=[currentPiece.id,...recent.filter(i=>i!==currentPiece.id)].slice(0,20);
  saveList('recentes',recent);
  locatePiece(currentPiece);
  let previous;
  try{previous=JSON.parse(sessionStorage.getItem('exzel-catalogo'));sessionStorage.removeItem('exzel-catalogo')}catch{}
  if(previous?.target===currentPiece.id){
   filters=previous.filters;
   if(filters.category==='Criaturas')filters={category:groupOf(currentPiece)};
   if(filters.tipo==='Camisas, peitorais e jaquetas')filters.tipo='Peitoral';$('busca').value=previous.query;
   if(filters.category==='Heróis'&&!filters.dono){filters.dono=currentPiece.dono;filters.section='Trajes'}
  }
  $('busca').oninput=()=>{$('catalogBody').scrollTop=0;renderCatalog()};
  $('locate').onclick=()=>{locatePiece(currentPiece);renderCatalog();$('todas').querySelector('[aria-current]')?.scrollIntoView({block:'nearest'})};
  $('closeNav').onclick=()=>document.body.classList.remove('lista');
  addEventListener('keydown',e=>{
   if(e.key==='Escape')document.body.classList.remove('lista');
   if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='k'){e.preventDefault();document.body.classList.add('lista');$('busca').focus();$('busca').select()}
  });
 }
 showPieceHeader();renderCatalog();
 if(!atual)$('todas').querySelector('[aria-current]')?.scrollIntoView({block:'nearest'});
 return currentPiece;
}
function setupTools(openAnimations,leaveAnimation){
 const tools=$('tools'),pages=$('panels'),body=document.querySelector('aside');
 $('lamps').append($('luz').parentNode,$('alt').parentNode);
 $('partBox').append($('partes').previousElementSibling,$('partes'));
 $('measureButtons').append($('grade'),$('trena'));
 $('measuring').prepend(node('h2','','Medições'));
 $('appearance').append($('helpView'));
 $('lookButtons').prepend($('vestida'));
 for(const b of $('vistas').children)b.addEventListener('click',()=>{
  for(const v of $('vistas').children)v.setAttribute('aria-pressed',v===b);
 });
 $('c').addEventListener('pointermove',e=>{if(e.buttons)for(const v of $('vistas').children)v.removeAttribute('aria-pressed')});
 if(!APP)$('pieceType').textContent=D.grupo||'Exzel Editor';
 if(!$('vestida').hidden)$('related').prepend($('vestida'));
 if(!$('partes').children.length)$('partBox').hidden=true;
 const definitions=[
  ['appearance','Visual','M2 12Q12 -3 22 12Q12 27 2 12ZM15 12A3 3 0 1 1 9 12A3 3 0 1 1 15 12'],
  ['animation','Animações','M3 4H21V20H3ZM3 8H21M7 4V8M12 4V8M17 4V8M10 11L15 14L10 17Z'],
  ['moving','Movimento','M3 8H15C21 8 20 2 16 3M2 12H20C23 12 22 8 21 8M5 16H14C19 16 18 22 14 21'],
  ['measuring','Medir','M3 16L16 3L21 8L8 21ZM7 12L10 15M10 9L12 11M13 6L16 9'],
  ['posing','Rig e poses','M9 6A3 3 0 1 1 3 6A3 3 0 1 1 9 6M21 8A3 3 0 1 1 15 8A3 3 0 1 1 21 8M14 19A3 3 0 1 1 8 19A3 3 0 1 1 14 19M9 6L15 8M16 11L13 16'],
  ['drawing','Desenhar','M3 21L4 15L16 3Q18 1 21 5L21 7L9 19ZM14 5L19 10M4 15L9 19'],
  ['requests','Pedidos','M3 4H21V17H10L5 21V17H3ZM7 9H17M7 13H14']
 ];
 const buttons=new Map();
 let current='appearance',previous='appearance';
 function show(id){
  if(!buttons.has(id))id='appearance';
  if(id!==current)previous=current;
  current=id;
  for(const [key,b] of buttons){
   b.setAttribute('aria-pressed',key===id);
   $(key).hidden=key!==id;
  }
  pages.scrollTop=0;
 }
 function activate(id){
  if(id!=='drawing'&&!$('sketchPanel').hidden)$('closeSketch').click();
  if(id==='drawing'&&$('sketchPanel').hidden)$('sketch').click();
  if(id!=='drawing'&&!$('sketchPanel').hidden)return;
  if(id==='animation')openAnimations();
  if(id==='posing')leaveAnimation();
  if(id==='posing'&&$('rigPanel').hidden)$('rig').click();
  if(id==='measuring'&&$('fita').hidden)$('trena').click();
  if(id==='moving'){
   if(!$('rigPanel').hidden)$('rig').click();
   if(!$('fita').hidden)$('trena').click();
   if($('marcar').getAttribute('aria-pressed')==='true')$('marcar').click();
  }
  show(id);
 }
 for(const [id,title,path] of definitions){
  if(id==='animation'&&(!APP||!D.bones?.length||D.foco||!['Heróis','Moradores','Criaturas'].includes(D.grupo)))continue;
  if(id==='posing'&&$('rig').hidden||id==='moving'&&$('mv').hidden&&!$('cx'))continue;
  const b=action(title,()=>activate(id),false);
  const icon=document.createElementNS('http://www.w3.org/2000/svg','svg');
  icon.setAttribute('viewBox','0 0 24 24');icon.setAttribute('aria-hidden','true');
  const line=document.createElementNS(icon.namespaceURI,'path');line.setAttribute('d',path);icon.append(line);
  b.prepend(icon);b.setAttribute('aria-controls',id);b.id='tool-'+id;
  buttons.set(id,b);tools.append(b);
 }
 $('posing').prepend($('rig'));
 const updateRigButton=()=>$('rig').textContent=$('rigPanel').hidden?'Ativar rig':'Sair do rig';
 new MutationObserver(updateRigButton).observe($('rigPanel'),{attributes:true,attributeFilter:['hidden']});updateRigButton();
 $('drawing').prepend($('sketch'));$('sketch').hidden=true;
 $('trena').textContent='Trena';
 $('closeSketch').addEventListener('click',()=>{if($('sketchPanel').hidden)show(previous)});
 $('saveRig').addEventListener('click',()=>{if($('rigStatus').textContent.startsWith('Adicionado'))show('requests')});
 $('requests').prepend(node('h2','','Pedidos e esboços'));
 $('sketches').nextElementSibling.hidden=true;
 if(buttons.size===4)tools.classList.add('four');
 $('measuring').append(node('p','leve','A grade e a trena podem ser usadas separadamente. Desative a trena para voltar a explorar sem marcar pontos.'));
 for(const [id,trigger] of [['measuring','trena'],['posing','rig'],['requests','marcar']]){
  const b=buttons.get(id);if(!b)continue;
  const update=()=>b.classList.toggle('running',$(trigger).getAttribute('aria-pressed')==='true');
  new MutationObserver(update).observe($(trigger),{attributes:true,attributeFilter:['aria-pressed']});update();
 }
 if(currentPiece?.pedidos)buttons.get('requests').dataset.count=currentPiece.pedidos;
 const wear=new URLSearchParams(location.search).get('vestir');
 if(!$('vestida').hidden&&wear!==null&&($('vestida').getAttribute('aria-pressed')==='true')!==(wear==='1'))$('vestida').click();
 const toolForHair=D.grupo==='Cabelos'&&buttons.has('moving');
 show(toolForHair?'moving':'appearance');
 body.classList.add('ready');
}
