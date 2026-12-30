#version 300 es
precision highp float; precision highp int;
// vU.xy: lugar na chapa (-1 a 1), z: tipo (0 luz macia, 1 estrela, 2 anel, 3 lasca), w: semente. vK: idade 0 a 1, força, livre, livre
in vec4 vU,vK; out vec4 o; uniform float uT;
//TINTA
void main(){
  vec2 p=vU.xy; float r=length(p),an=atan(p.y,p.x); int s=int(vU.w*97.0); int tipo=int(vU.z+.5);
  if(tipo==0){float k=max(0.0,1.0-r);k=k*k*k*vK.y;o=vec4(mix(ROXO,CIANO,vK.z)*k,k*.25);return;}
  if(tipo==1){ // estrela: raios finos e desiguais em volta de um clarão branco, sem contorno
    float t=an/6.2831853*13.0+vU.w*13.0; float i=floor(t),f=abs(fract(t)-.5)*2.0; float ponta=.30+.70*pow(sorte(ivec2(int(mod(i,13.0)),1),s),1.6);
    float fio=1.0-smoothstep(0.0,1.0,f*r*4.2/max(.05,1.0-r/ponta)/.55); fio*=step(r,ponta); float nucleo=1.0-smoothstep(.10,.30,r); float a=clamp(max(fio,nucleo),0.0,1.0)*vK.y; if(a<.004)discard; vec3 c=mix(CIANO,LUZ,smoothstep(.25,.75,max(fio*(1.0-r),nucleo))); o=vec4(c*a,a*.9);return;}
  if(tipo==2){ // anel: dois fios que se cruzam e se partem
    float onda=.012*sin(an*3.0+vU.w*9.0)+.007*sin(an*7.0-uT*3.0); float n=ruido(vec2(an/6.2831853*17.0+17.0,uT*1.2),17,s),m=ruido(vec2(an/6.2831853*5.0+5.0,vU.w*7.0),5,s+2);
    float g=(.016+.020*m)*(1.0-.55*vK.x); float d1=abs(r-.93-onda),d2=abs(r-.875+onda*1.6); float vivo=1.0-corte(vK.x*1.45-.30-(n*.55+m*.45),0.0);
    float a1=1.0-corte(d1,g),a2=(1.0-corte(d2,g*.62)); float a=max(a1,a2)*vivo; if(a<.004)discard; vec3 c=mix(LILAS,ROSA,max(1.0-corte(d1,g*.45),a2*.6)); float q=a*vK.y; o=vec4(c*q,q);return;}
  float d=1.0-abs(p.x)-pow(abs(p.y),.8); float a=corte(d,0.0); if(a<.004)discard; vec3 c=mix(ROXO,LILAS,corte(d,.30)); c=mix(c,vK.z>.5?CIANO:ROSA,corte(d,.62)); o=vec4(c*a*vK.y,a*vK.y);
}
