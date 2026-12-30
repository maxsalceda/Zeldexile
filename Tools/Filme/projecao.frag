uniform sampler2D atual, anterior;
uniform vec4 lugar, antes;
uniform float inst, dissolve, entrada, saida;
uniform int plano, previo;
in vec2 tela;
out vec4 filme;

// Interpolação cúbica de Catmull-Rom para a projeção de cada fotograma ilustrado.
vec3 ampliar(sampler2D s, vec2 uv) {
    vec2 dim=textureSize(s,0), px=uv*dim, a=floor(px-.5)+.5, f=px-a;
    vec2 w0=f*(-.5+f*(1.-.5*f)), w1=1.+f*f*(-2.5+1.5*f);
    vec2 w2=f*(.5+f*(2.-1.5*f)), w3=f*f*(-.5+.5*f), w12=w1+w2;
    vec2 m=(a+w2/w12)/dim, l=(a-1.)/dim, r=(a+2.)/dim;
    vec3 c=w0.y*(w0.x*texture(s,l).rgb+w12.x*texture(s,vec2(m.x,l.y)).rgb+w3.x*texture(s,vec2(r.x,l.y)).rgb)
          +w12.y*(w0.x*texture(s,vec2(l.x,m.y)).rgb+w12.x*texture(s,m).rgb+w3.x*texture(s,vec2(r.x,m.y)).rgb)
          +w3.y*(w0.x*texture(s,vec2(l.x,r.y)).rgb+w12.x*texture(s,vec2(m.x,r.y)).rgb+w3.x*texture(s,r).rgb);
    return clamp(c,0.,1.);
}
vec3 lente(sampler2D s,vec4 ret,int id){
    if(id==0)return texture(s,tela).rgb;
    vec2 uv=ret.xy+tela*ret.zw;
    vec3 a=ampliar(s,uv);
    return iluminar(a,tela,inst,id);
}
void main(){
    vec3 cor=lente(atual,lugar,plano);
    if(dissolve<.999)cor=mix(lente(anterior,antes,previo),cor,smoothstep(0.,1.,dissolve));
    vec2 r=tela-.5;
    float vinheta=1.-.275*dot(r,r);
    float grao=fract(52.982*fract(dot(gl_FragCoord.xy+mod(floor(inst*24.),97.),vec2(.06711056,.00583715))))-.5;
    cor=cor*vinheta*(1.012+grao*.014)+grao*.009;
    filme=vec4(cor*entrada*saida,1.);
}
