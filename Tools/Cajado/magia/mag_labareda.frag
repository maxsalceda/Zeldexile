#version 300 es
precision highp float; precision highp int;
// vU: ao longo (0 na raiz, 1 na ponta), de través (-1 a 1), semente, comprimento em larguras
// vK: calor na raiz, escuro do miolo (0 véu lilás, 1 corpo anil), quanto já se desfez (0 a 1), farpas
in vec4 vU,vK; in float vL; out vec4 o; uniform float uT;
//TINTA
void main(){
  float u=vU.x,x=vU.y/vL,sm=vU.z,comp=vU.w; int s=int(sm*97.0);
  float lado=x<0.0?0.0:1.0, corre=uT*1.3, m0=u*comp;
  // a silhueta: ponta de pincel lisa, com poucos ganchos compridos; cada lado no seu passo
  float dente=m0*.24+sm*7.0+lado*.5-corre*.25; float g=fract(dente); float gancho=pow(g,2.4)*(1.0-smoothstep(.90,1.0,g));
  float borda=1.0-vK.w*(.40-.40*gancho)*smoothstep(.02,.30,u);
  float n=ruido(vec2(m0*.45-corre,x*2.4+sm*31.0),0,s), m=ruido(vec2(m0*.75-corre*1.4,x*6.0+sm*13.0),0,s+3);
  borda-=(ruido(vec2(m0*.40-corre*.6,sm*17.0+lado*9.0),0,s+11)-.3)*.22*vK.w;
  float d=borda-abs(x);                                  // 0 na beira, cresce para dentro
  float come=vK.z*1.22-(n*.66+m*.34)-.16*(1.0-abs(x))-.10*u;    // desfazer: some em línguas compridas, no sentido da pincelada
  float a=corte(d,0.0)*(1.0-corte(come,0.0)); if(a<.004)discard;
  float beira=min(d,vK.z>.01?-come*1.3:9.0);
  float fio=.10+.08*n;
  vec3 c=mix(FUNDO,ANIL,corte(n*.55+m*.45,.47)); c=mix(c,mix(ANIL,ROXO,.55),corte(n*.4+m*.6,.60)); c=mix(mix(ROXO,LILAS,.18),c,corte(beira,fio*2.7));
  // nervuras: fios claros que correm com a pincelada e se afinam
  for(int k=0;k<3;k++){float eixo=(ruido(vec2(m0*.22-corre*.4,sm*9.0+float(k)*4.3),0,s+5+k)-.5)*1.5; float g2=(.055-.012*float(k))*smoothstep(1.0,.55,u)*(.3+.9*ruido(vec2(m0*.5-corre*.7,sm*3.0+float(k)*7.0),0,s+15+k)); float f=abs(x-eixo);
    c=mix(c,ROXO,(1.0-corte(f,g2*2.6))*.7); if(k<2)c=mix(c,LILAS,1.0-corte(f,g2)); else {float qn=vK.x*(1.05-u); c=mix(c,AZUL,(1.0-corte(f,g2*2.2))*step(.15,qn)); c=mix(c,CIANO,(1.0-corte(f,g2*.9))*step(.30,qn));}}
  c=mix(LILAS,c,corte(beira,fio)); c=mix(ROSA,c,corte(beira,fio*.34));
  vec3 veu=mix(LILAS,ROSA,.25+.55*corte(n*.5+m*.5,.52)); c=mix(veu,c,vK.y);
  // o calor sobe da raiz em línguas finas: azul, ciano, branco
  float q=vK.x*(1.0-u*1.15)+(m-.5)*.85*min(vK.x,1.0)-.10*abs(x); c=mix(c,AZUL,corte(q,.70)); c=mix(c,CIANO,corte(q,.92)); c=mix(c,LUZ,corte(q,1.06));
  float fim=1.0-.45*(1.0-vK.y)-.25*vK.z;
  o=vec4(c*a*fim,a*fim);
}
