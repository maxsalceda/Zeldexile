// Fuga de Tekoa. O tempo de cena é dado em segundos.
uniform float t, height;
out vec4 pixel;
float blood, flash;
vec3 light, haze;
const float r = 0.148;
const vec2 moon = vec2(-0.029,0.329);
float sat(float a) {return clamp(a,0.,1.);}
float sq(float a){return a*a;}
float hash(vec2 p) {
    vec3 v=fract(p.xyx*vec3(.1031,.1030,.0973));
    v+=dot(v,v.yzx+33.33);
    return fract((v.x+v.y)*v.z);
}
float n(vec2 p) {
    vec2 k=floor(p), a=fract(p);
    a=a*a*(3.-2.*a);
    return mix(mix(hash(k),hash(k+vec2(1,0)),a.x),
               mix(hash(k+vec2(0,1)),hash(k+vec2(1,1)),a.x),a.y);
}
float fb(vec2 p) {
    float sum=0.;
    mat2 m=mat2(1.67,-1.23,1.23,1.67);
    float weight=.512;
    for(int i=0;i<6;i++) {
        sum+=weight*n(p);
        p=m*p+5.888;
        weight*=.5;
    }
    return sum;
}
float star(vec2 p,float scale,float seed) {
    p=p*scale+seed;
    vec2 k=floor(p);
    vec2 d=fract(p)-.14-.72*vec2(hash(k+2.4345),hash(k+7.653));
    float a=hash(k);
    float s=hash(k+6.453);
    float twinkle=.64+.36*sin(6.283*s+t*(.56+1.41*s));
    vec2 q=d/scale;
    float z=length(q);
    float f=exp(-sq(z*1330./(.6+1.3*s)));
    if(a>.975 && scale<27.) {
        f+=.7*exp(-150.*z);
        f+=.7*exp(-160.*abs(q.y)-1800.*abs(q.x))+
           .7*exp(-240.*abs(q.x)-2000.*abs(q.y));
    }
    vec2 fade=smoothstep(vec2(.0),vec2(.12),min(fract(p),1.-fract(p)));
    return f*twinkle*smoothstep(.6,.94,a)*fade.x*fade.y;
}

// Halo perolado, mares e crateras. O terminador curvo avança a partir da esquerda.
vec3 disk(vec2 p,vec3 sky) {
    vec2 q=(p-moon)/r;
    float d=length(q);
    float limb=exp(-18.*abs(d-1.));
    sky+=light*(.34*limb+.16*exp(-3.6*abs(d-1.)));
    if(d>1.015) return sky;
    vec2 a=q/(1.12+.17*sqrt(max(0.,1.-d*d)));
    a+=vec2(fb(a*5.6),fb(a*4.3+6.45))*.21-.1;
    float stone=fb(a*4.7+53.)*.75+fb(a*23.)*.25;
    float maria=smoothstep(.53,.568,stone)*.34+smoothstep(.535,.72,stone)*.58;
    float grain=fb(a*63.)-.47;
    float shadow=.68*maria+.31*stone+.18*grain;
    for(int j=0;j<9;j++){
        vec2 c=(vec2(hash(vec2(j,75)),hash(vec2(j,44)))-.5)*1.5;
        float dist=length(a-c)/(.028+.068*hash(vec2(j,100)));
        shadow+=.16*(1.-smoothstep(.5,1.,dist))-.11*exp(-sq((dist-1.)*8.));
    }
    shadow=sat(shadow+.14*d-.44*limb);
    vec3 milk=mix(vec3(1.035,1.047,.944),vec3(.48,.725,.90),shadow);
    vec3 red=mix(vec3(1.21,.265,.091),vec3(.43,.008,.055),shadow*1.12);
    red+=vec3(.45,.41,.18)*(limb+.25*exp(-6.*abs(d-1.)));
    float edge=q.x+.34*q.y*q.y-.16*q.y+.078*(stone-.5)-mix(-1.18,1.34,(t-4.)/3.);
    vec3 rock=mix(red,milk,smoothstep(-.12,.12,edge));
    rock+=vec3(.44,.124,.043)*exp(-sq(edge*12.));
    return mix(rock,sky,smoothstep(.993,1.009,d));
}

// Nuvens em camadas. A luz rasante recorta as bordas.
vec3 bank(vec2 p,vec3 sky,float level,float thick,float speed,float seed,float opacity) {
    vec2 a=p-vec2(t*speed,level);
    a.y+=.03*sin(6.*a.x+seed)+a.x*.047;
    float l=length(p-moon);
    float proximity=1.-smoothstep(.055,.243,l);
    float fog=abs(a.y)/thick;
    if(fog>1.7)return sky;
    vec2 u=a*vec2(3.1,5.3)+seed;
    float field=fb(u+vec2(.01*t,.22*fb(u*2.4)));
    float fray=fb(u*vec2(2.5,6.8)+vec2(-.027*t,seed));
    float m=field+.35*fray-.499-.32*fog-.327*proximity;
    float occ=smoothstep(-.014,.015,m);
    float value=1.-smoothstep(.005,.38,m+.105*fray);
    float rim=1.-smoothstep(.002,.044,m);
    float silver=exp(-l*3.15);
    vec3 body=mix(vec3(.027,.054,.127),vec3(.068,.102,.202),value);
    body+=haze*(.1+.22*silver)*value;
    body+=light*(.51*silver*value+.62*rim*(silver+.071))*(.42+fray);
    float stripe=1.-smoothstep(.025,.16,abs(m+.039));
    sky+=light*stripe*silver*.103;
    return mix(sky,body,occ*opacity);
}

vec3 skyColor(vec2 p) {
    float l=length(p-moon);
    float h=sat(p.y*1.48);
    vec3 top=mix(vec3(.011,.039,.112),vec3(.048,.024,.113),blood);
    vec3 horizon=mix(vec3(.155,.315,.442),vec3(.277,.143,.258),blood);
    vec3 sky=mix(top,horizon,exp(-4.4*h));
    float vapor=fb(p*vec2(3.,12.)-t*.006)*.57+fb(p*vec2(8.,28.)-t*.009)*.43;
    sky+=haze*(vapor-.42)*.30;
    sky+=haze*exp(-l*4.1)*(.67+.43*vapor)+light*exp(-l*6.)*.31;
    sky+=vec3(.83,.9,1.)*(star(p,23.,4.)*1.46+star(p,46.,79.)*1.01+star(p,82.,30.)*.52)*
        smoothstep(.16,.37,l)*smoothstep(.025,.24,p.y);
    sky=disk(p,sky);
    sky=bank(p,sky,.592,.16,.017,1.,.9);
    sky=bank(p,sky,.378,.112,.012,32.,.93);
    sky=bank(p,sky,.213,.052,.009,106.,.80);
    sky=bank(p,sky,.104,.123,.007,43.,.91);
    sky=bank(p,sky,.017,.070,.005,67.,.80);
    float mist=exp(-abs(p.y)*30.);
    sky=mix(sky,horizon*.88+light*exp(-3.35*abs(p.x-moon.x))*.43,mist*.82);
    // Escarpas distantes vistas do canal.
    float x=abs(p.x-.02);
    for(int i=0;i<2;i++){
        float rock=(fb(vec2(p.x*7.4,float(i)*43.6))-.48)*.125;
        float hill=(x-.28-.25*i)*.115+rock;
        hill+=.004*n(vec2(p.x*258.,1.));
        hill*=smoothstep(.195,.407,x);
        hill*=smoothstep(.38,.65,x)+.15;
        vec3 far=mix(vec3(.064,.123,.210),vec3(.010,.026,.074),float(i));
        far+=haze*exp(-13.*p.y)*(.23-.14*i);
        sky=mix(sky,far,1.-smoothstep(hill-.0009,hill+.0006,p.y));
    }
    return sky;
}

// Para cada raio procuramos a primeira interseção com o mar. As
// componentes das ondas viajam à velocidade de fase sqrt(g / k).
const vec4 amp=vec4(.095,.058,.034,.022);
const vec4 kx=vec4(.72,-1.46,.97,-3.1);
const vec4 kz=vec4(2.02,3.56,5.1,7.4);
const vec4 w=vec4(4.587,6.149,7.136,8.87);
float seaHeight(vec2 point,float time) {
    vec4 s=sin(point.x*kx+point.y*kz+time*w);
    return dot(amp,s+.155*s*s);
}
vec3 seaColor(vec2 p,float time) {
    vec2 ray=vec2(p.x,1.06);
    float dive=max(.001,-p.y);
    float eye=1.13+.065*sin(time*1.8);
    float start=(eye-.269)/dive;
    float stride=min(.266,.525/(dive*23.));
    vec2 drift=vec2(.036*time,.109*time);
    float depth=start;
    if(dive>.017) {
        for(int i=0;i<36;i++) {
            float test=seaHeight(ray*depth+drift,time)+dive*depth-eye;
            if(test>0.) break;
            depth+=stride;
        }
        for(int i=0;i<6;i++) {
            stride*=.5;
            depth+=((seaHeight(ray*depth+drift,time)+dive*depth-eye>0.)?-stride:stride);
        }
    } else depth=eye/dive;
    vec2 xz=ray*depth+drift;
    vec4 phase=xz.x*kx+xz.y*kz+time*w;
    vec4 s=sin(phase);
    vec4 slope=amp*cos(phase)*(1.+.31*s);
    vec2 tilt=vec2(dot(slope,kx),dot(slope,kz));
    float swell=dot(amp,s+.155*s*s);
    vec2 uv=xz*vec2(4.3,9.8);
    float chop=n(uv+vec2(.41*time,1.92*time));
    float grain=n(uv*vec2(3.,2.9)+vec2(.24*time,2.71*time));
    vec2 turbulent=vec2(chop-.5,grain-.5);
    float fade=smoothstep(.014,.107,dive);
    tilt+=fade*vec2(.22,.41)*turbulent+
        vec2(.048,.091)*sin(uv.yx+vec2(6.3*time,-4.3*time)+turbulent*.44);
    vec3 normal=normalize(vec3(-tilt.x,1.,-tilt.y));
    vec3 view=normalize(vec3(-ray.x,dive,-ray.y));
    vec3 sun=normalize(vec3(moon.x,moon.y,1.06));
    vec3 mid=normalize(sun+view);
    float incidence=length((mid.xz-normal.xz)*vec2(1.09,.70));
    float dist=abs(p.x-moon.x);
    float trail=exp(-sq(dist/(.115+.40*dive)));
    float wet=smoothstep(.014,.129,tilt.y);
    float ripple=smoothstep(.002,.067,tilt.y+.082*grain);
    vec3 base=mix(vec3(.008,.034,.101),vec3(.042,.168,.258),wet*.72+.28*ripple);
    base*=mix(1.,.72,blood);
    base+=haze*(.07+.11*wet)*(.35+.65*trail);
    base+=vec3(.033,.090,.108)*smoothstep(.037,.174,swell+.02*grain);
    float flicker=1.-smoothstep(.223,.310,incidence);
    float gleam=1.-smoothstep(.101,.147,incidence);
    float spec=1.-smoothstep(.050,.074,incidence);
    float shine=(flicker*.33+gleam*.45+spec*.89)*(.23+.77*trail);
    shine+=pow(max(0.,dot(mid,normal)),14.)*.14*trail;
    vec2 spray=uv*vec2(3.,2.)+vec2(time*.91,time*5.4);
    float spume=n(spray)+.51*n(spray*4.)-.75;
    float froth=smoothstep(.157,.177,swell+.082*(chop-.52)+.031*(grain-.5)+.08*spume);
    base+=mix(vec3(.29,.515,.62),vec3(.325,.179,.227),blood)*froth;
    vec3 reflection=base+light*shine;
    // Após certa distância, as cristas medem menos de um pixel.
    float fine=n(vec2(p.x*98.,p.y*630.+time*3.41));
    float farSpec=smoothstep(.39,.88,fine);
    vec3 far=vec3(.055,.113,.192)+haze*.104+light*(.21+.73*farSpec)*trail;
    return mix(far,reflection,fade);
}
void main() {
    vec2 uv=gl_FragCoord.xy/height-vec2(8./9.,.358);
    flash=exp(-sq((t-6.925)*3.2));
    blood=smoothstep(4.,7.,t);
    light=mix(vec3(.83,.965,1.),vec3(1.29,.143,.061),blood)*(1.+flash*.36);
    haze=mix(vec3(.155,.407,.610),vec3(.662,.112,.193),blood);
    // Avanço de câmera. A lua fica no mesmo eixo, a linha d'água desce.
    vec2 p=(uv-moon*.7)/(1.+.0105*t)+moon*.7;
    vec3 color=vec3(0.);
    if(p.y>0.) color=skyColor(p);
    else {
        // Obturador de 180 graus para as cristas das ondas.
        for(int i=-2;i<=2;i++) color+=.2*seaColor(p,t+float(i)/240.);
    }
    float vignette=smoothstep(.40,1.05,length(uv-vec2(0,.126)));
    color*=1.-.34*vignette;
    color+=(hash(gl_FragCoord.xy)-.5)*.012;
    pixel=vec4(clamp(color,0.,1.),1.);
}
