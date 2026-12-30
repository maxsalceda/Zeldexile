// O efeito inteiro é função do tempo: a mesma hora dá sempre o mesmo desenho. No jogo vira um componente que chama estas contas com Time.time.
// ---- medidas (metros e segundos): é isto que se afina
const M={raio:.17, cauda:2.0, veloc:12, junta:.20, solta:.55, alcance:8, freio:.07, petalas:16, petala:.95, anel:.66, estilhaco:.88};
const V={s:(a,b)=>[a[0]-b[0],a[1]-b[1],a[2]-b[2]],m:(a,b)=>[a[0]+b[0],a[1]+b[1],a[2]+b[2]],k:(a,k)=>[a[0]*k,a[1]*k,a[2]*k],mk:(a,b,k)=>[a[0]+b[0]*k,a[1]+b[1]*k,a[2]+b[2]*k],d:(a,b)=>a[0]*b[0]+a[1]*b[1]+a[2]*b[2],
 x:(a,b)=>[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]],l:a=>Math.hypot(a[0],a[1],a[2]),u:a=>{const l=Math.hypot(a[0],a[1],a[2])||1;return[a[0]/l,a[1]/l,a[2]/l]},i:(a,b,t)=>[a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t,a[2]+(b[2]-a[2])*t]};
const sat=x=>x<0?0:x>1?1:x, suave=(a,b,x)=>{x=sat((x-a)/(b-a));return x*x*(3-2*x)}, dado=(i,s)=>{let h=(Math.imul(i+1,374761393)+Math.imul(s+7,668265263))|0;h=Math.imul(h^(h>>>13),1274126177);h^=h>>>16;return(h>>>0)/4294967296};
function base(z){const a=Math.abs(z[1])>.95?[1,0,0]:[0,1,0];const x=V.u(V.x(a,z));return[x,V.x(z,x),z]}
function noEixo(B,o,x,y,z){return[o[0]+B[0][0]*x+B[1][0]*y+B[2][0]*z,o[1]+B[0][1]*x+B[1][1]*y+B[2][1]*z,o[2]+B[0][2]*x+B[1][2]*y+B[2][2]*z]}

class Pincel{ // junta fitas e chapas numa malha só por quadro
  constructor(){this.f=[];this.c=[]}
  limpa(olho){this.f.length=0;this.c.length=0;this.olho=olho}
  // pts: pontos do caminho; larg(u): meia largura; calor, corpo, desfaz, farpas: ver mag_labareda.frag
  fita(pts,larg,sem,calor,corpo,desfaz,farpas){
    if(desfaz>=.995)return;const n=pts.length;let comp=0;for(let i=1;i<n;i++)comp+=V.l(V.s(pts[i],pts[i-1]));let W=0;for(let i=0;i<n;i++)W=Math.max(W,larg(i/(n-1)));if(W<1e-4||comp<1e-4)return;const c=comp/W;let a0,b0,w0=0,ant=null;
    for(let i=0;i<n;i++){const u=i/(n-1),t=V.s(pts[Math.min(n-1,i+1)],pts[Math.max(0,i-1)]);let s=V.x(t,V.s(this.olho,pts[i]));const l=V.l(s);s=l>1e-7?V.k(s,1/l):ant||[0,1,0];if(ant){if(V.d(s,ant)<0)s=V.k(s,-1);s=V.u(V.i(ant,s,.75))}ant=s;const w=larg(u),a=V.mk(pts[i],s,-w),b=V.mk(pts[i],s,w);
      if(i){const u0=(i-1)/(n-1);this.v(a0,u0,-1,w0);this.v(b0,u0,1,w0);this.v(a,u,-1,w);this.v(a,u,-1,w);this.v(b0,u0,1,w0);this.v(b,u,1,w)}a0=a;b0=b;w0=w;this.k=[sem,c,calor,corpo,desfaz,farpas]}
  }
  v(p,u,x,w){const k=this.k;w=Math.max(w,1e-5);this.f.push(p[0],p[1],p[2],u,x*w,k[0],k[1],k[2],k[3],k[4],k[5],w)}   // de través vai multiplicado pela largura, para a pintura não quebrar onde a fita afina
  chapa(o,x,y,tipo,sem,idade,forca,extra=0){const q=(a,b)=>this.c.push(o[0]+x[0]*a+y[0]*b,o[1]+x[1]*a+y[1]*b,o[2]+x[2]*a+y[2]*b,a,b,tipo,sem,idade,forca,extra,0,1);q(-1,-1);q(1,-1);q(1,1);q(-1,-1);q(1,1);q(-1,1)}
  deFrente(o,r,tipo,sem,idade,forca,extra){const B=base(V.u(V.s(this.olho,o)));this.chapa(o,V.k(B[0],r),V.k(B[1],r),tipo,sem,idade,forca,extra)}
  lasca(o,dir,comp,larg,sem,forca,azul){let s=V.x(dir,V.s(this.olho,o));s=V.u(s);this.chapa(o,V.k(V.u(dir),comp),V.k(s,larg),3,sem,0,forca,azul)}
}

// redemoinho miúdo: vírgulas que saem do olho, viradas para quem olha
function vortice(P,c,r,t,sem,forca=1){const B=base(V.u(V.s(P.olho,c)));P.deFrente(c,r*3.0,0,0,0,.45*forca,.6);
  for(let i=0;i<7;i++){const f0=6.2832*i/7-t*7+sem*2,ab=.75+.5*dado(i,71+sem),pts=[];for(let j=0;j<=10;j++){const u=j/10,ra=r*(.06+1.22*ab*u),fi=f0+2.1*Math.pow(u,.7);pts.push(noEixo(B,c,Math.cos(fi)*ra,Math.sin(fi)*ra,r*.02*i))}const w=r*(.30+.12*dado(i,72));P.fita(pts,u=>w*Math.pow(Math.sin(Math.PI*Math.pow(.06+.94*u,.7)),.85),dado(i,73+sem),1.15,i%3?1:.35,1-forca,.35)}
  P.deFrente(V.mk(c,B[2],r*.25),r*.85,1,.2+sem*.13,0,forca,0)}

// o cometa em voo. o: lugar; dir: rumo; R: raio; t: hora; forma: 0 a 1 enquanto nasce; rastro: metros já andados
function cometa(P,bolas,o,dir,R,t,forma,rastro,Kc,achata=1,cauda=true){
  const B=base(dir),r=R*forma;if(r<.004)return;
  bolas.push({o,B,r,achata,sem:1,miudo:0,gota:sat(rastro/.6)});
  P.deFrente(o,r*2.9,0,0,0,.42,0);P.deFrente(noEixo(B,o,0,0,r*.95),r*.95,0,0,0,.55,1);
  // garras em volta da bola: nascem coladas nela, varrem para trás e se soltam
  for(let i=0;i<46;i++){const vida=(t*(1.3+.6*dado(i,2))+dado(i,1))%1,ab=Math.sin(Math.PI*vida),teta=.42+1.55*dado(i,3)+vida*.55,f0=6.2832*(i*.618+dado(i,4)*.2)-t*2.3,var_=1.15+.85*dado(i,5),pts=[];
    for(let j=0;j<=12;j++){const u=j/12,te=teta+u*.62,ra=r*(1.0+.50*Math.pow(u,1.6)*(.5+.9*dado(i,6))-.04*(1-u)),fi=f0-var_*u,z=Math.cos(te)*r*(1+.3*sat(-Math.cos(te)))-u*u*r*.45*sat(rastro);pts.push(noEixo(B,o,Math.sin(te)*Math.cos(fi)*ra,Math.sin(te)*Math.sin(fi)*ra,z))}
    const w=r*(.10+.10*dado(i,7))*ab;P.fita(pts,u=>w*Math.pow(Math.sin(Math.PI*Math.min(1,.10+u*.9)),.8)*(1-u*.35),dado(i,8),0,.55+.45*dado(i,9)*(1-vida),sat(vida*1.2-.75)*2,.55)}
  // três satélites que giram em volta, cada um com a sua vírgula
  for(let i=0;i<3;i++){const g=x=>6.2832*i/3-x*3.4+.5,ra=x=>r*(1.36+.10*Math.sin(x*4+i*2)),zz=x=>r*(.10+.55*Math.sin(x*2.1+i*2.1)),em=(x,at)=>noEixo(B,o,Math.cos(g(x))*ra(x)*(1+at*.10),Math.sin(g(x))*ra(x)*(1+at*.10),zz(x)-at*r*.42*sat(rastro));
    const c=em(t,0),pq=r*.215;    for(let q=0;q<3;q++){const pts=[],L=[.46,.36,.28][q],de=[0,.8,-.7][q];for(let j=0;j<=14;j++){const u=j/14,p=em(t-u*L,u),B2=V.u(V.s(p,o));pts.push(V.mk(p,B2,pq*de*(1-u*.4)))}const w=pq*[1.0,.55,.5][q];P.fita(pts,u=>w*Math.pow(1-u,.75)*(.35+.65*suave(0,.16,u)),.2+i*.21+q*.07,q?0:.55,q?.25:.95,0,.6)}vortice(P,c,pq*1.12,t,i)}
  // cauda: cordões trançados. A onda é presa ao mundo, então o cometa passa por ela em vez de arrastá-la
  const C=cauda?Math.min(M.cauda*Kc,rastro*.96):0;if(C>.05){
    const fio=(k,am,fr,fa,ini)=>{const pts=[],n=44;for(let j=0;j<=n;j++){const u=j/n,s=ini*r+u*C,q=(rastro-s),ab=suave(0,.22,u)*(1-.35*u),v=6.2832*fr*q+fa;pts.push(noEixo(B,o,(Math.cos(v)*am+Math.sin(q*3.1+k*.25)*.058*ab)*ab,(Math.sin(v)*am+Math.cos(q*2.3+k*.25)*.046*ab)*ab,-s))}return pts};
    P.fita(fio(0,.012,.75,0,.55),u=>r*(.62*Math.pow(1-u,9)+.135*Math.pow(1-u,.8)),.13,.50,1,0,.42);
    P.fita(fio(1,.026,.95,2.1,.35),u=>r*(.30*Math.pow(1-u,7)+.075*Math.pow(1-u,.8)),.37,.35,.85,0,.55);
    P.fita(fio(2,.030,.95,5.2,.35),u=>r*(.24*Math.pow(1-u,7)+.050*Math.pow(1-u,.8)),.61,0,.12,0,.6);
    P.fita(fio(3,.040,.62,3.6,.2),u=>r*(.16*Math.pow(1-u,6)+.036*Math.pow(1-u,.7)),.83,0,.05,0,.6);
    for(let i=0;i<7;i++){const id=(t*1.6+dado(i,21))%1,s=C*(.80+.32*dado(i,22)+.16*id),a=6.28*dado(i,23);if(C<M.cauda*Kc*.5)break;const p=noEixo(B,o,Math.cos(a)*(.03+.05*id),Math.sin(a)*(.03+.05*id),-s);P.lasca(p,dir,.026*(1-id*.6),.0075*(1-id*.6),dado(i,24),Math.sin(Math.PI*id),0)}}
}

// o choque. h: ponto; n: normal da superfície; dir: rumo que ele trazia; a: segundos desde o toque; e: tamanho
function choque(P,bolas,h,n,dir,a,e,sem=0,simples=false){
  if(a<0||a>1.15)return;const volta=V.u(V.mk(dir,n,-2*V.d(dir,n))),eixo=V.u(V.i(n,volta,.45)),B=base(eixo),O=V.mk(h,n,.03*e),abre=1-Math.exp(-a/.055);
  if(a<.30){const f=a<.03?.6+.4*a/.03:1-suave(.09,.30,a);P.deFrente(V.mk(O,n,.06*e),.50*e,1,.31+sem,0,f,0);P.deFrente(V.mk(O,n,.06*e),.30*e,1,.77+sem,0,f,0)}
  P.deFrente(V.mk(O,n,.12*e),1.25*e,0,0,0,.75*(1-suave(.04,.42,a)),.35);
  // anel, deitado na superfície
  if(a<.62){const N=base(n),q=M.anel*e*(1-Math.exp(-a/.065))*(1+.14*a);P.chapa(V.mk(h,n,.022),V.k(N[0],q),V.k(N[1],q),2,.42+sem,sat((a-.12)/.46),.95,0)}
  // pétalas: abrem rente à superfície e dobram para trás; depois largam o centro e se desfazem em véus
  const np=simples?7:M.petalas;for(let i=0;i<np;i++){const g=6.2832*(i+.55*dado(i,31+sem))/np*(i%2?1:1)+sem*2,grande=i%3!==1,L=M.petala*e*(grande?.78+.42*dado(i,32):.42+.25*dado(i,33))*abre*(1+.22*a),b0=1.36-.18*dado(i,34),b1=-.05+.50*dado(i,35),tor=(.35+.5*dado(i,36))*(1+a*.9),solta=suave(.13,.55,a),ini=solta*(.45+.3*dado(i,37)),des=suave(.17+.10*dado(i,38),.62+.24*dado(i,39),a),pts=[];
    let p=[0,0,0];const N_=20,cam=[];for(let j=0;j<=N_;j++){const u=j/N_,b=b0+(b1-b0)*Math.pow(u,.85),f=g+tor*u*u,k=L/N_;cam.push(noEixo(B,O,p[0],p[1],p[2]));p=[p[0]+Math.sin(b)*Math.cos(f)*k,p[1]+Math.sin(b)*Math.sin(f)*k,p[2]+Math.cos(b)*k]}
    // nada atravessa a superfície
    for(let j=0;j<=N_;j++){const u=ini+(1-ini)*j/N_,x=u*N_,q=Math.min(N_-1,Math.floor(x));let c=V.i(cam[q],cam[q+1],x-q);const alt=V.d(V.s(c,h),n);if(alt<.03)c=V.mk(c,n,.03-alt);c=V.mk(c,[0,1,0],.10*solta*u*e);pts.push(c)}
    const w=e*(grande?.150+.06*dado(i,40):.080+.03*dado(i,41))*(1-.45*solta);const corpo=1-.85*suave(.22,.55,a),calor=1.25*(1-suave(.10,.34,a)),perfil=u=>Math.pow(Math.sin(Math.PI*Math.pow(.05+u*.95,.62)),.9)*(1-solta+solta*suave(0,.45,u));
    // ganchos: saem da beira da pétala e curvam para fora, como galho
    if(!simples)for(let q=0;q<(grande?2+(i%2):1);q++){const uq=[.40,.58,.24][q]+.08*dado(i*3+q,43),k0=Math.floor(uq*N_),p0=pts[k0],tg=V.u(V.s(pts[k0+1],pts[k0])),s=(q+i)%2?1:-1;let la=V.x(tg,V.s(P.olho,p0));la=V.k(V.u(la),s);const Lq=L*(.40-.07*q)*(.75+.5*dado(i*3+q,44)),g=[];for(let j=0;j<=12;j++){const u=j/12,x=V.mk(V.mk(p0,tg,Lq*(u*.95-.28*u*u)),la,w*perfil(uq)*.45+Lq*.55*u*u);const alt=V.d(V.s(x,h),n);g.push(alt<.03?V.mk(x,n,.03-alt):x)}P.fita(g,u=>w*.40*Math.pow(1-u,.85)*(.7+.3*suave(0,.2,u)),dado(i*3+q,45),calor*.35,corpo,des,.3)}
    P.fita(pts,u=>w*perfil(u),dado(i,42),calor,corpo,des,.6)}
  if(simples)return;
  // os três satélites são jogados para trás, girando, com a vírgula apontada para o centro
  for(let i=0;i<3;i++){const g=6.2832*i/3+.9,v=x=>{const s=e*(.20+(M.estilhaco-.20)*(1-Math.exp(-x/.16))),f=g+x*1.5;return noEixo(B,O,Math.cos(f)*s*.80,Math.sin(f)*s*.80,.10*e+s*(.62+.2*i%.3))},c=v(a),k=1-suave(.34,.66,a);if(k<=0)continue;const pq=.060*e*(.55+.45*k);
    vortice(P,c,pq*1.25,a+1,i,k);for(let q=0;q<3;q++){const pts=[];for(let j=0;j<=12;j++){const u=j/12,x=Math.max(0,a-u*[.13,.09,.07][q]),pp=v(x),s=V.u(V.x(V.s(c,O),[.3,1,.2]));pts.push(V.mk(pp,s,pq*[0,.9,-.8][q]*(1-u)))}P.fita(pts,u=>pq*[1.1,.6,.5][q]*Math.pow(1-u,.8),.3+i*.2+q*.05,q?0:.6,q?.2:.85,sat(1-k),.7)}}
  for(let i=0;i<30;i++){const vd=.38+.55*dado(i,51),k=a/vd;if(k>=1)continue;const g=6.2832*dado(i,52),b=.25+1.15*dado(i,53),v0=(1.6+3.2*dado(i,54))*e,s=v0*.20*(1-Math.exp(-a/.20)),d=[Math.sin(b)*Math.cos(g),Math.sin(b)*Math.sin(g),Math.cos(b)],p=noEixo(B,O,d[0]*s,d[1]*s,d[2]*s);p[1]-=.55*a*a*e;const mundo=V.s(noEixo(B,O,d[0],d[1],d[2]),O),t_=.034*e*(.6+.8*dado(i,55))*(1-k*k);P.lasca(p,V.mk(mundo,[0,1,0],-1.1*a/(v0*.4)),t_,t_*.27,dado(i,56),1,i%5===0?1:0)}
}

// passou do alcance sem acertar nada: freia, míngua e se solta em véus. Sem faísca nem anel, para não parecer que bateu
function desfazer(P,bolas,o,dir,R,t,a,rastro,Kc){
  if(a<0||a>.75)return;const k=sat(a/.34),B=base(dir);if(k<1)cometa(P,bolas,o,dir,R,t,Math.pow(1-k,.8),rastro,Kc*(1-k));
  for(let i=0;i<16;i++){const nasce=.10*dado(i,81),x=a-nasce;if(x<=0)continue;const vd=.36+.26*dado(i,82),q=x/vd;if(q>=1)continue;const f0=6.2832*i*.618-t*1.6,ra0=R*(.75+.35*dado(i,83)),L=R*(2.6+2.4*dado(i,84)),pts=[];
    for(let j=0;j<=14;j++){const u=j/14,ra=ra0+R*(1.5*q+.9*u*u)*(.5+dado(i,85)),fi=f0-u*1.5-q*.8,p=noEixo(B,o,Math.cos(fi)*ra,Math.sin(fi)*ra,R*.4-u*L*(.45+.55*q));p[1]+=.10*q*q;pts.push(p)}
    const w=R*(.20+.16*dado(i,86))*suave(0,.18,q);P.fita(pts,u=>w*Math.pow(Math.sin(Math.PI*(.04+.94*u)),.9),dado(i,87),0,.75*(1-.8*q),suave(.25,1,q),.6)}
  for(let i=0;i<12;i++){const q=a/(.35+.38*dado(i,91));if(q>=1)continue;const g=6.2832*dado(i,92),s=R*(.8+2.6*dado(i,93)*(1-Math.exp(-a/.18))),p=noEixo(B,o,Math.cos(g)*s,Math.sin(g)*s,-R*2.5*dado(i,94));p[1]-=.25*a*a;const m=.022*(.6+.8*dado(i,95))*Math.sin(Math.PI*Math.sqrt(q));P.lasca(p,V.mk(dir,[0,1,0],-a),m,m*.27,dado(i,96),1,i%5===0?1:0)}
}

// a magia se junta na ponta do cajado antes de sair
function juntar(P,bolas,o,dir,R,t){
  const k=sat((t-M.junta)/(M.solta-M.junta));if(k<=0||t>=M.solta)return;const B=base(dir),ab=Math.sin(Math.PI*Math.min(1,k*1.05));
  for(let i=0;i<11;i++){const id=(k*1.9+dado(i,61))%1,f0=6.2832*i*.618,pts=[];for(let j=0;j<=12;j++){const u=j/12,x=sat(id-.30*u),ra=R*(2.7*(1-x)*(1-x)+.25),fi=f0-x*3.6;pts.push(noEixo(B,o,Math.cos(fi)*ra,Math.sin(fi)*ra,(dado(i,62)-.5)*R*2.2*(1-x)))}const w=R*.13*Math.sin(Math.PI*id)*ab;P.fita(pts,u=>w*Math.pow(1-u,.8)*suave(-.05,.15,u),dado(i,63),.5,.35+.5*dado(i,64),0,.5)}
}
