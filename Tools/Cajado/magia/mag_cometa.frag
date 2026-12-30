#version 300 es
precision highp float; precision highp int;
in vec3 vL,vN,vW; out vec4 o;
uniform vec3 uOlho; uniform float uT,uSemente,uMiudo,uForca;
//TINTA
void main(){
  vec3 p=normalize(vL); int s=int(uSemente*17.0);
  float teta=acos(clamp(p.z,-1.0,1.0)), fi=atan(p.y,p.x);
  // L: 0 na cintura, cai para o olho do redemoinho, na frente; as mechas são retas em (volta, L) e por isso espirais na bola
  float L=log(tan(teta*.5)+.06), giro=1.55, gira=uT*2.3, corre=uT*1.1;
  float a=(fi+giro*L+gira)/6.2831853;
  // fios: muito mais compridos do que largos, para nunca virarem mancha
  float w0=(ruido(vec2(a*5.0,L*.9+corre*.6),5,s)-.5);
  float n1=ruido(vec2((a+w0*.05)*24.0,L*.55+corre),24,s+1), n2=ruido(vec2((a+w0*.07)*58.0,L*.9+corre*1.5),58,s+2), n3=ruido(vec2((a+w0*.04)*110.0,L*1.2+corre*1.9),110,s+3), massa=ruido(vec2(a*7.0,L*.7+corre*.5),7,s+7);
  float v=massa*.34+n1*.32+n2*.22+n3*.12;
  vec3 c=mix(FUNDO,ANIL,corte(v,.47)); c=mix(c,mix(ANIL,ROXO,.55),corte(v,.565)); c=mix(c,ROXO,corte(v,.635)); c=mix(c,mix(ROXO,LILAS,.55),corte(v,.71));
  // mechas claras: braços que saem do olho, afinam para fora e se partem em dois
  float fora=smoothstep(.12,1.35,teta), fecho=1.0-smoothstep(1.7,2.7,teta);
  float br=0.0,mi=0.0,ha=0.0;
  for(int k=0;k<3;k++){float N=k==0?5.0:k==1?7.0:9.0, tw=k==0?1.55:k==1?1.18:1.95; float x=(fi+tw*L+gira+float(k)*1.3)/6.2831853*N+(ruido(vec2(a*float(4+k*2),L*1.1+corre*.5+float(k)*9.0),4+k*2,s+10+k)-.5)*(.55+.5*fora);
    float f=1.0-abs(fract(x)-.5)*2.0; float dono=sorte(ivec2(int(mod(floor(x+.5),N)),k),s+20); float vivo=smoothstep(.34,.60,ruido(vec2(a*N,L*1.3+corre*.8+float(k)*5.0),int(N),s+30+k)+.22*dono-.10*float(k));
    float g=(k==0?.105:.070)*vivo*fecho*(.45+.55*sin(3.14159*clamp(fora*.8+.15,0.0,1.0)));
    ha=max(ha,(1.0-corte(f,g*2.6+.0))*step(.004,g)); br=max(br,(1.0-corte(f,g))*step(.004,g)); mi=max(mi,(1.0-corte(f,g*.36))*step(.02,g));}
  c=mix(c,ROXO,ha*.8); c=mix(c,LILAS,br); c=mix(c,ROSA,mi);
  // azul: três veias que saem do olho e morrem antes da borda, cada uma com o seu nervo
  float perto=1.0-smoothstep(.30,1.45,teta); float az=(fi+1.42*L+gira+.55)/6.2831853*3.0+(ruido(vec2(a*6.0,L*1.2+corre*.7),6,s+41)-.5)*.42; float fa=1.0-abs(fract(az)-.5)*2.0; float la=(.05+.17*n1*massa*2.0)*perto;
  c=mix(c,AZUL,(1.0-corte(fa,la))*step(.012,la)); c=mix(c,CIANO,(1.0-corte(fa,la*.34))*step(.02,la)); float fb=1.0-abs(fract(az*3.0+.3)-.5)*2.0; c=mix(c,CIANO,(1.0-corte(fb,.20*perto*perto*n2))*step(.03,perto));
  // o olho: ponto quente de onde saem raios finos, torcidos como as mechas
  float raios=pow(.5+.5*sin((fi+1.55*L+gira)*7.0+3.0*w0),6.0); c=mix(c,CIANO,1.0-corte(teta,.13+.30*raios)); c=mix(c,LUZ,1.0-corte(teta,.075+.17*raios)); 
  // borda da bola: a tinta fica fina e clareia, em lascas
  vec3 V=normalize(uOlho-vW); float beira=1.0-abs(dot(normalize(vN),V))+(n2-.5)*.30; c=mix(c,mix(c,ROXO,.75),corte(beira,.60)); c=mix(c,LILAS,corte(beira,.80)); 
  c=mix(c,LUZ,uForca);
  o=vec4(c,1.0);
}
