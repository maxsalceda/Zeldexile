#version 300 es
// Uma pincelada: fita virada para o olho, montada no processador.
layout(location=0) in vec3 aP; layout(location=1) in vec4 aU; layout(location=2) in vec4 aK; layout(location=3) in float aL;
uniform mat4 uVP; out vec4 vU,vK; out float vL;
void main(){vU=aU;vK=aK;vL=aL;gl_Position=uVP*vec4(aP,1.0);}
