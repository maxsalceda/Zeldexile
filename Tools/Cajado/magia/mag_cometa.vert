#version 300 es
// O corpo do cometa: uma esfera de raio 1 com a frente em +z; atrás ela se afina e vira cauda.
layout(location=0) in vec3 aP;
uniform mat4 uVP; uniform mat4 uM; uniform float uGota, uT;
out vec3 vL, vN, vW;
void main(){
  vec3 p=aP; vL=p; float tras=max(0.0,-p.z);
  float fino=1.0-.34*uGota*tras*tras; vec3 q=vec3(p.xy*fino,p.z*(1.0+.42*uGota*tras));
  // a tinta respira: ondas largas que andam para trás
  q*=1.0+.035*sin(p.z*5.0+uT*9.0+atan(p.y,p.x)*3.0)*(1.0-.6*p.z);
  vec4 w=uM*vec4(q,1.0); vW=w.xyz; vN=normalize(mat3(uM)*p); gl_Position=uVP*w;
}
