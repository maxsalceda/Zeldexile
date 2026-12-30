// Luz ambiente de Exzel. GLSL 4.30, sem texturas adicionais ou estado entre quadros.
// 'uv' usa origem no topo esquerdo. Uma prancha pode ter mais de nove desenhos.
// Os perfis seguem os motivos pintados em cada desenho e o relógio do curta.

vec3 exL_hash(vec2 cell) {
    vec3 q=fract(vec3(cell.xyx)*vec3(.1031,.11369,.13787));
    q+=dot(q,q.yzx+19.19);
    return fract((q.xxy+q.yzz)*q.zyx);
}
float exL_halo(vec2 p, vec2 radii) {
    vec2 d=p/radii;
    return exp2(-dot(d,d));
}

// Partículas em três distâncias. Cada centro continua dentro da célula mesmo
// com a oscilação do ar. Isso elimina o aparecimento brusco nas bordas.
float exL_dust(vec2 p,float t,float z,float phase,float thick) {
    vec2 d=vec2(16.,9.)*z;
    vec2 v=p*d+vec2(t*.13+.15*sin(.83*t+phase),t*.166)+phase;
    vec3 r=exL_hash(floor(v));
    vec2 c=.26+.48*r.xy+.072*vec2(sin(1.47*t+43.*r.y),cos(1.13*t+29.*r.x));
    vec2 u=(fract(v)-c)/(.007+.018*r.x);
    float g=dot(u,u);
    float bright=.5+.5*sin((1.34+1.74*r.y)*t+61.*r.z);
    float alpha=smoothstep(.72-.3*thick,.94-.25*thick,r.z);
    return alpha*(.09+.91*bright*bright)*(exp2(-g)+.105*exp2(-.073*g));
}

float exL_fireflies(vec2 p,float t) {
    vec2 f=p*vec2(8.,4.)+vec2(.037*t,.051*t);
    vec3 h=exL_hash(floor(f));
    vec2 xy=fract(f)-.29-.42*h.xy-.133*vec2(sin(.94*t+41.*h.x),cos(1.29*t+51.*h.y));
    float d=dot(xy,xy);
    float on=smoothstep(.08,.95,sin(1.94*t+27.*h.z)) * smoothstep(.39,.75,h.y);
    return on*(exp2(-d*12100.)+.18*exp2(-d*485.));
}

// A origem das brasas é a área logo acima da chama. O calor dispersa as
// faíscas em leque. A intensidade já cai a zero antes do fim de cada volta.
float exL_embers(vec2 p,float t) {
    vec2 cell=vec2(p.x*36.,p.y*16.+t*1.64);
    vec3 h=exL_hash(floor(cell));
    vec2 u=fract(cell)-.32-.36*h.xy;
    u.x+=.113*sin(4.46*t+11.*h.z);
    u/=vec2(.028,.052);
    float d=dot(u,u);
    float plume=exL_halo(p+vec2(.0,.11),vec2(.031-.09*min(p.y,0.),.105));
    return plume*smoothstep(-.017,.055,-p.y)*smoothstep(.37,.89,h.z)*(exp2(-d)+.16*exp2(-d*.09));
}

// Luz da vela e da fogueira. A máscara de cor faz o reflexo acompanhar
// o desenho mesmo quando a câmera muda o enquadramento.
vec3 exL_flame(vec3 c,vec2 q,float t,float amount,float fire) {
    float f=.57*sin(t*5.21+2.7*sin(t*1.077))+.28*sin(t*8.73)+.15*sin(t*13.2);
    float local=exL_halo(q,vec2(.198,.29));
    float core=exL_halo(q,vec2(.081,.143));
    float warm=smoothstep(.019,.255,c.r-c.b);
    float bright=smoothstep(.42,.96,c.r);
    float pulse=.072*f*(.18+local)*(.19+.81*warm)*(.61+.39*bright);
    float glint=(.05+.04*f)*core*(.31+.69*bright);
    float sparks=0.;
    if(fire>.0) sparks=fire*exL_embers(q,t);
    return vec3(1.,.615,.267)*amount*(pulse+glint+sparks*.92);
}

// Leve cintilação horizontal. Limitada ao azul e à prata da superfície
// para que o barco, o cais e as pessoas em primeiro plano não se movam.
vec3 exL_water(vec3 c,vec2 p,float t,float level,float sunX) {
    float mask=smoothstep(level,level+.09,p.y)*smoothstep(.019,.118,c.b-c.r);
    float silver=smoothstep(.21,.83,c.b)*smoothstep(.04,.33,c.g);
    float fringe=sin(p.y*358.+3.43*t+1.97*sin(p.x*32.+t))*.58
                +sin(p.y*561.-t*3.715+2.32*sin(p.x*82.-.43*t))*.42;
    float glitter=smoothstep(.65,.955,fringe);
    float lane=exp2(-46.*(p.x-sunX)*(p.x-sunX));
    return vec3(.676,.877,1.)*(mask*silver)*(.054*fringe+(.072+.13*lane)*glitter);
}

// Vapor que se desfaz acima da borda da caneca. Fios divergentes, uma
// pequena corrente de ar lateral e perda de contraste conforme ele sobe.
float exL_steam(vec2 q,float t) {
    float h=-q.y;
    float range=smoothstep(.003,.061,h)*(1.-smoothstep(.138,.345,h));
    float drift=.011*sin(19.*h-2.13*t)+h*.127*sin(1.43*t-9.*h);
    float width=.015+.053*max(h,0.);
    vec2 x=(q.x-drift+vec2(.019,-.019+.019*sin(23.*h-3.07*t)))/width;
    vec2 haze=exp2(-x*x);
    return dot(haze,vec2(.81,.58))*range*(.65+.31*sin(18.*h-2.42*t));
}

vec3 iluminar(vec3 cor, vec2 uv, float t, int plano) {
    int s=plano/100;
    int i=plano-s*100;
    float clockL=t+float(plano)*.237;
    vec2 p=uv;

    vec3 fx=vec3(0.);
    vec3 amber=vec3(1.,.744,.378);
    vec3 pearl=vec3(.558,.795,1.);
    vec2 lamp=vec2(-2.);
    float fire=0.;
    float warmth=1.;
    float dust=0.;
    float fairy=0.;
    float pollen=0.;
    float sea=2.;
    float axis=.66;
    float magic=0.;
    vec2 mug=vec2(-2.);
    float red=0.;
    float glint=0.;
    vec2 glow=vec2(-2.);
    float pulse=.5+.5*sin(clockL*1.21+.71*sin(clockL*.75));

    if(s==1) {
        if(i==1) {
            float stars=smoothstep(.48,.82,cor.b)*smoothstep(.086,.217,cor.b-cor.r);
            float wink=sin(uv.x*126.+uv.y*77.+t*2.1);
            fx+=pearl*(stars*.129*wink*(1.-smoothstep(.16,.48,uv.y)));
        }
        if(i==2 || i==3) lamp=vec2(.92,.23);
        if(i==4) lamp=vec2(.068,.216);
        if(i==5) { lamp=vec2(1.08,.15); warmth=.58; }
        if(i==6) { magic=1.; glow=vec2(.72,.137); }
        if(i==7) { lamp=vec2(.97,.39); warmth=.55; }
        if(i==8) { lamp=vec2(.96,.26); warmth=.52; }
        if(i==9) { glow=vec2(.667,.35); dust=.31; }
    } else if(s==2) {
        dust=.235;
        if(i==1) lamp=vec2(.954,.283);
        if(i==2) glint=.745;
        if(i==3) glow=vec2(.74,.54);
        if(i==4) { glow=vec2(.31,.239); pollen=.19; }
        if(i==5) lamp=vec2(.86,.672);
        if(i==6) { glow=vec2(.615,.335); dust=.57; }
        if(i==7) lamp=vec2(.918,.097);
        if(i==8) glint=.52;
        if(i==9) lamp=vec2(.904,.654);
    } else if(s==3) {
        dust=.285;
        if(i==1 || i==2) glow=vec2(.799,.345);
        if(i==3) glow=vec2(.872,.27);
        if(i==4 || i==5 || i==6) {
            dust=.0;
            magic=i==4?1.55:1.13;
            glow=i==6?vec2(.17,.48):vec2(.47,.37);
        }
        if(i==7) { glow=vec2(.786,.717); magic=.35; }
        if(i==8) { glow=vec2(.701,.344); glint=.76; }
        if(i==9) { dust=.123; glint=.48; }
    } else if(s==4) {
        dust=.267;
        if(i==1 || i==3) glow=vec2(.936,.232);
        if(i==4) glow=vec2(.117,.336);
        if(i==6 || i==7 || i==8) glint=.89;
        if(i==7) { lamp=vec2(.937,.759); fire=.6; }
        if(i==9) {
            lamp=vec2(.94,.295); fire=.86;
            fx+=exL_flame(cor,p-vec2(.048,.358),t,.89,.8);
        }
    } else if(s==5) {
        if(i==1) { lamp=vec2(.492,.812); fire=1.; fairy=.49; }
        if(i==2) { lamp=vec2(.913,.85); fire=.74; mug=vec2(.513,.387); }
        if(i==3) { lamp=vec2(.047,.74); warmth=.76; }
        if(i==4 || i==5) { lamp=vec2(.738,.503); warmth=.54; }
        if(i==6) { lamp=vec2(.153,.483); fire=.48; fairy=.39; }
        if(i==7) { sea=.553; axis=.71; fairy=.32; }
        if(i==8) { lamp=vec2(.287,.576); warmth=.64; }
        if(i==9) { sea=.0; axis=.853; }
    } else if(s==6) {
        sea=.435;
        if(i==1) { lamp=vec2(.746,.677); axis=.707; }
        if(i==2) lamp=vec2(.926,.229);
        if(i==3) { sea=2.; lamp=vec2(-.1,.72); warmth=.46; }
        if(i==4) { sea=2.; lamp=vec2(.263,.43); warmth=.68; glint=.97; }
        if(i==5) { lamp=vec2(.96,.282); sea=.0; }
        if(i==6) { lamp=vec2(-.045,.6); warmth=.66; }
        if(i>=7) { sea=.14; axis=.64; }
    } else if(s==7) {
        if(i==1) { lamp=vec2(.06,.749); sea=.539; axis=.788; }
        if(i==2) { fairy=.26; glow=vec2(.832,.118); }
        if(i==3) { dust=.42; glint=.8; }
        if(i==4 || i==5) {
            float edge=abs(fract(.28*t-.72*uv.x+.13*uv.y)-.5);
            float light=smoothstep(.48,.91,cor.b)*smoothstep(-.13,.058,cor.b-cor.r);
            fx+=pearl*light*(.038+.166*exp2(-322.*edge*edge));
            dust=.45;
        }
        if(i==6) glint=.84;
        if(i==7) { lamp=vec2(.872,.208); warmth=.58; }
        if(i==8) dust=.19;
        if(i==9) { dust=.98; glint=1.; }
    } else if(s==8 || s==10) {
        red=.78;
        dust=.14;
        if(s==10) {
            if(i==1) lamp=vec2(.426,.733);
            if(i==2) lamp=vec2(.19,.41);
            if(i==4) glint=.88;
            if(i==6) lamp=vec2(.374,.316);
            if(i==8 || i==9) lamp=vec2(.931,.575);
        } else {
            if(i==1) { lamp=vec2(.649,.431); red=1.12; }
            if(i==4) lamp=vec2(.941,.329);
            if(i==5 || i==6) glint=.81;
            if(i==7 || i==8) red=.35;
            if(i==9) {
                float rust=smoothstep(.153,.272,cor.r-cor.g)*(1.-smoothstep(.43,.641,cor.r));
                fx+=vec3(.096,-.018,-.021)*rust*pulse*exL_halo(p-vec2(.336,.47),vec2(.114,.44));
            }
        }
    } else if(s==9) {
        if(i==1) {
            sea=.683; axis=.19;
            vec2 q=p-vec2(.67,.202);
            float beam=q.y-(.197+.24*sin(1.54*t))*abs(q.x);
            float range=smoothstep(.005,.16,-q.x)*(1.-smoothstep(.47,.74,-q.x));
            float cone=beam/(.024+.132*abs(q.x));
            fx+=amber*(.198*range*exp2(-cone*cone)+.137*exL_halo(q,vec2(.053,.086)))*pulse;
        }
        if(i==2 || i==3) { lamp=vec2(.943,.38); warmth=.8; }
        if(i>=4) dust=.326;
        if(i==6) { sea=.339; axis=.23; }
        if(i==7 || i==8) pollen=.209;
        if(i==4 || i==9) glow=vec2(.092,.53);
    } else if(s==11) {
        dust=.298;
        glow=vec2(.048,.21);
        if(i==1) { lamp=vec2(.045,.711); warmth=.576; dust=.53; }
        if(i==5) { glint=.66; glow=vec2(-2.); }
        if(i==8 || i==9) dust=.11;
    } else if(s==12) {
        dust=.19;
        if(i==1) { sea=.562; axis=.08; }
        if(i==3) { mug=vec2(.426,.68); glow=vec2(.958,.187); }
        if(i==4) glow=vec2(.856,.226);
        if(i==5) {
            float pass=sin(1.81*t);
            float broad=exp2(-25.*pass*pass);
            float beam=exL_halo(p-vec2(.566,.258+pass*.066),vec2(.113,.068));
            float path=uv.x+.233*uv.y-.628+.54*pass;
            float sweep=exp2(-48.*path*path)*smoothstep(.091,.67,p.y);
            fx+=vec3(1.,.915,.738)*(.153*beam+.092*sweep+.053*broad);
        }
        if(i==6) {
            red=1.14; dust=0.;
            float wake=exL_halo(p-vec2(.784,.571),vec2(.077,.143));
            float ripple=sin(271.*p.y+23.*p.x-4.54*t);
            fx+=vec3(1.,.288,.167)*(.102*ripple*wake);
            float sweep=exL_halo(p-vec2(.164,.092),vec2(.07,.095));
            fx+=amber*(sweep*.114*pulse);
        }
        if(i==7) { glow=vec2(.841,.498); sea=.54; axis=.841; }
        if(i==8) glow=vec2(.919,.214);
        if(i==9) glow=vec2(.832,.363);
    } else if(s==13) {
        if(i==1 || i==2) glow=vec2(i==1?.186:.908,.578);
        if(i==1) sea=.578;
        if(i==3 || i==4 || i==5) { sea=.37; dust=.19; }
        if(i==6) { sea=.45; axis=.717; }
        if(i==7) { lamp=vec2(.334,.618); sea=.628; }
        if(i==8) { sea=.329; glow=vec2(.724,.311); }
        if(i==9) pollen=.32;
    } else if(s>=14) {
        pollen=.188;
        if(s==14 && i==1) { lamp=vec2(.903,.501); fire=1.26; }
        if(s==14 && i==5) { lamp=vec2(.073,.723); fire=.81; }
        if(s==14 && i==6) { glow=vec2(.1,.249); pollen=.38; }
        if(s==15) {
            if(i==1) { lamp=vec2(.887,.814); fire=.978; mug=vec2(.611,.308); }
            if(i==4) { lamp=vec2(.965,.679); fire=.622; }
            if(i==6) mug=vec2(.668,.598);
            if(i==7) { pollen=0.; mug=vec2(.716,.741); }
            if(i==8) { lamp=vec2(.819,.324); fire=.683; mug=vec2(.214,.236); }
            if(i==9) { lamp=vec2(.856,.868); fire=.983; }
        }
    }

    float sunlit=smoothstep(.31,.93,cor.r);
    float skin=smoothstep(.036,.176,cor.r-cor.g)*(1.-smoothstep(.386,.496,cor.r-cor.b));
    float focus=exL_halo(p-vec2(.49,.395),vec2(.234,.342));
    float clearAir=(1.-.91*focus)*(1.-.87*skin);
    if(mug.x>-1.) {
        float steam=exL_steam(p-mug,clockL)*(1.-.956*skin);
        fx+=vec3(1.,.935,.849)*steam*.088;
    }
    if(lamp.x>-1.) fx+=exL_flame(cor,p-lamp,clockL,warmth,fire);
    if(glow.x>-1.) {
        float local=exL_halo(p-glow,vec2(.284,.402));
        fx+=amber*(local*(.012+.047*pulse)*(.312+.69*sunlit));
    }
    if(glint>0.) {
        float sc=fract(.276*clockL)-.5;
        float x=uv.x+.186*uv.y-.577-sc*1.68;
        float k=smoothstep(.464,.99,cor.g)*smoothstep(.016,.224,cor.g-cor.b);
        fx+=vec3(1.,.864,.51)*(glint*.176*k*exp2(-211.*x*x));
    }
    if(red>0.) {
        float luna=smoothstep(.146,.363,cor.r-cor.g)*(.565+.43*sunlit);
        fx+=vec3(1.,.141,.055)*red*(pulse-.46)*luna*.106;
    }
    if(sea<1.) fx+=exL_water(cor,p,clockL,sea,axis);
    if(fairy>0.) {
        float side=1.-exL_halo(p-vec2(.562,.534),vec2(.258,.271));
        fx+=vec3(.886,1.,.307)*(fairy*exL_fireflies(p,clockL)*side*clearAir);
    }
    if(dust+pollen+magic>0.) {
        vec2 q=p;
        q.y-=pollen*clockL*.183;
        float speed=(magic>0.)?.91:.466;
        float fine=exL_dust(q,clockL*speed,1.53,4.5,magic);
        float mid=exL_dust(q,clockL*speed,1.,.36,magic);
        float soft=exL_dust(q,clockL*speed,.578,8.21,magic);
        vec3 tint=mix(vec3(1.,.844,.571),pearl,(s==7 && (i==4||i==5))?1.:0.);
        float ratio=clearAir*(.637*fine+.919*mid+.433*soft);
        fx+=tint*(dust+pollen)*ratio;
        if(magic>0.) {
            float area=exL_halo(p-glow,vec2(.41,.443));
            float gilded=smoothstep(.53,.936,cor.g)*smoothstep(.17,.344,cor.r-cor.b);
            float flicker=sin((p.x*194.+p.y*132.)+4.5*clockL);
            fx+=amber*magic*area*(ratio*.926+gilded*(.061+.083*flicker));
        }
    }
    return clamp(cor+fx*(1.-.62*cor),0.,1.);
}
