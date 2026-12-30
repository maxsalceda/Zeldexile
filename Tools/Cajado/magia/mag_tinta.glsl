// A tinta da magia da Arara-azul: as cores e o ruído que o cometa, as labaredas, o anel e as lascas têm em comum.
// Escrita para passar a HLSL sem mudar a conta. O sorteio é por inteiros: o por seno vira fileira visto de perto (ficha de shaders).
const vec3 FUNDO=vec3(.085,.030,.270), ANIL=vec3(.165,.060,.560), ROXO=vec3(.345,.125,.830), LILAS=vec3(.640,.360,.965), ROSA=vec3(.915,.745,1.0), AZUL=vec3(.120,.330,1.0), CIANO=vec3(.250,.800,1.0), LUZ=vec3(.930,.990,1.0);
float sorte(ivec2 p,int s){uint h=uint(p.x)*374761393u+uint(p.y)*668265263u+uint(s)*2246822519u;h=(h^(h>>13u))*1274126177u;h^=h>>16u;return float(h&65535u)/65535.0;}
// ruído de valor; em x ele se repete a cada `volta` casas (0: nunca), para fechar ao redor do eixo
float ruido(vec2 p,int volta,int s){
  vec2 i=floor(p),f=p-i;f=f*f*(3.0-2.0*f);ivec2 a=ivec2(i),b=a+1;
  if(volta>0){a.x=((a.x%volta)+volta)%volta;b.x=((b.x%volta)+volta)%volta;}
  return mix(mix(sorte(a,s),sorte(ivec2(b.x,a.y),s),f.x),mix(sorte(ivec2(a.x,b.y),s),sorte(b,s),f.x),f.y);}
// corte de tinta: borda seca, um pixel de passagem
float corte(float x,float e){float w=max(fwidth(x),1e-4);return smoothstep(e-w,e+w,x);}
