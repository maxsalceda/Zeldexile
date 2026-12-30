#version 300 es
// Chapas: a estrela do choque, a luz em volta, o anel e as lascas.
layout(location=0) in vec3 aP; layout(location=1) in vec4 aU; layout(location=2) in vec4 aK;
uniform mat4 uVP; out vec4 vU,vK;
void main(){vU=aU;vK=aK;gl_Position=uVP*vec4(aP,1.0);}
