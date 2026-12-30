"""O voo da Mesa Alta. Cena 3D com a câmera logo acima da asa de Bastião.

Execute python Tools/Filme/Voo/voo.py para renderizar o plano inteiro de 9 s.
Com --test, salva nove prévias em Builds/Filme/QA. Requer Pillow para a prévia,
NumPy e imageio_ffmpeg para o filme, Windows e o contexto OpenGL 4.3 do Astrolábio.
"""
import subprocess
import sys
import time
from math import cos, pi, sin
from pathlib import Path
import numpy as np

sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/"Astrolabio"))
from render import (program, target, norm, grid as surface_grid, at, ball, box, buf,
                    loc, matrix, rot, tr, ease, model_vert, noise_lib, quad, eye4, use,
                    EnableVertexAttribArray, VertexAttribPointer, BindBuffer, DrawArrays,
                    Viewport, BindFramebuffer, Clear, Enable, UseProgram, Disable,
                    ActiveTexture, BindTexture, Uniform1i, TexParameteri, GenerateMipmap,
                    ReadPixels, GetError)

def grid(p,n,mat,q):
    arrays=np.broadcast_arrays(*p,*n)
    return surface_grid(arrays[:3],arrays[3:],mat,q)

# Mundo em metros, Y aponta para cima. A enseada se abre para -Z.
def coast(x):
    return 78.+7.*np.sin(.097*x+.25)+2.2*np.sin(.18*x)-8.*np.cos(.052*x)+\
           56.*np.exp(-((x+69.)/18.)**2)+51.*np.exp(-((x-71.)/14.)**2)

def topo(x,z):
    margin=coast(x)+z
    lift=np.clip((margin-8.)/60.,0,1)**1.22
    m=6.*np.sin(x*.11+.033*z)+3.1*np.sin(z*.19-x*.06)+1.8*np.cos(.27*x-.21*z)+.8*np.cos(.66*x+.22*z)+.17*np.sin(.89*x-z)
    ht=margin*.16+lift*(18.+m)+np.clip((margin-8.)/15.,0,1)*(5.+m*.24)
    return ht

def patch(xx,zz):
    y=topo(xx,zz)
    slopeX=(topo(xx+.33,zz)-topo(xx-.33,zz))/.66
    slopeZ=(topo(xx,zz+.33)-topo(xx,zz-.33))/.66
    return grid((xx,y,zz),(-slopeX,1.,-slopeZ),0,0).astype('f')

def span(a,b,r,mat,r1=None,n=12):
    a=np.array(a);b=np.array(b)
    line=b-a
    d=norm(line)
    aux=np.array([0.,1.,0.]) if abs(d[1])<.8 else np.array([1.,0.,0.])
    e=norm(np.cross(d,aux))
    f=np.cross(d,e)
    ang=np.linspace(0,2*pi,n+1)[:,None]
    ns=np.cos(ang)*e+np.sin(ang)*f
    pts=a+line*(np.arange(2)[None,:,None])+ns[:,None,:]*np.array([r,r if r1 is None else r1])[None,:,None]
    return grid(tuple(pts.transpose(2,0,1)),tuple(ns.T[:,:,None]),mat,0).astype('f')

def oval(g,p,scale,mt,grain=0):
    w=g.copy()
    w[:,:3]*=scale
    w[:,:3]+=p
    w[:,3:6]/=scale
    w[:,6]=mt
    w[:,7]=grain
    return w

def terrain():
    return buf(patch(np.linspace(-178.,178.,411)[:,None],np.linspace(-163.,12.,236)[None,:]))

def garden():
    rng=np.random.default_rng(71)
    r=rng.uniform
    sph=ball(1,1,8,5).astype('f')
    lumps=ball(1,1,7,4).astype('f')
    rock=ball(1,1,8,5).astype('f')
    rock[:,:3]*=1.+np.sin(rock[:,0:1]*12+rock[:,1:2]*7+rock[:,2:3]*8)*.19
    rock[:,3:6]=np.repeat(norm(np.cross(rock[1::3,:3]-rock[0::3,:3],rock[2::3,:3]-rock[0::3,:3])),3,axis=0)
    out=[]
    for _ in range(1233):
        x,z=r(-132,132),r(-132,8)
        y=topo(x,z)
        if y<2.78 or (x+32)**2+(z+43)**2<7**2 or abs(x+13.+3.*np.sin(z*.13))<3.5:continue
        s=r(1.35,3.45)
        h=r(4.1,8.9)
        center=np.array([x,y+h,z])
        out.append(span([x,y-2,z],center,.45,1,.21,5))
        out.append(oval(sph,center,[s*1.28,s*.75,s*1.22],2,r(.03,.8)))
        hue=r(0,1)
        if r(0,1)>.94:hue+=1.1
        for i in range(5):
            a=i*pi*.4
            k=s*r(.67,1.17)
            head=center+np.array([.91*s*cos(a),r(-.27,.8)*s,.91*s*sin(a)])
            out.append(oval(lumps,head,[k,k*r(.75,1.21),k],2,hue+r(-.07,.07)))
    for _ in range(278):
        x=r(-155,155)
        if -46.<x<7.:continue
        z=-coast(x)+r(-13,17)
        y=max(-1.2,topo(x,z))
        s=r(1.6,5.3)
        out.append(oval(rock,(x,y-s*.34,z),[s,s*r(.74,1.72),s*r(.6,1.5)],3,r(.12,.93)))
    for _ in range(28):
        x,z=r(-258,258),r(-550,-285)
        s=r(11,42)
        if -125<x<222: continue
        out.append(oval(rock,(x,-s*.52,z),[s*2.1,s*r(.72,1.54),s],3,r(.2,.6)))
    # Arecáceas de copa larga e fustes inclinados na beira da água.
    for _ in range(66):
        x=r(-88,91)
        if -18.<x<-4.:continue
        z=-coast(x)+r(7.,14.)
        y=topo(x,z)-.31
        h=r(6.2,12.1)
        start=np.array([x,y,z])
        end=start+np.array([r(-3,3),h,r(-3,.7)])
        out.append(span(start,end,.27,1,.144,8))
        n=11
        for i in range(n):
            a=i*2*pi/n+r(-.12,.12)
            d=np.array([cos(a),0.,sin(a)])
            side=np.cross(d,[0.,1.,0.])
            length=r(2.8,4.8)
            drop=r(-1.76,1.25)
            t=np.linspace(0,1.,15)[:,None,None]
            hw=np.array([-1.,0.,1.])[None,:,None]
            size=.68*(np.sin(pi*t)**.65)*rng.uniform(.6,1.2,(15,1,1))
            leaf=end+d*length*t+side*hw*size+np.array([0.,1.,0.])*(1.34*np.sin(pi*t)+drop*t-abs(hw)*size*.38)
            normal=np.array([0.,1.,0.])+side*hw*.65+d*(t-.33)*1.13
            out.append(grid(tuple(leaf.transpose(2,0,1)),tuple(normal.transpose(2,0,1)),4,r(.14,1)).astype('f'))
    return buf(*out)

def structure():
    # Farol e casa branca sobre a falésia a bombordo.
    px,pz=-32.,-43.
    y=topo(px,pz)-3.
    out=[]
    def tower(lo,hi,r0,r1,mat):
        out.append(span([0,lo,0],[0,hi,0],r0,mat,r1,32))
    tower(-3,7,4.,3.,5)
    tower(7,10,3.,2.75,6)
    tower(10,19,2.75,2.,5)
    tower(19,21,2.06,2.,6)
    tower(21,21.7,3.,3.,1)
    tower(21.7,25.7,1.89,1.89,7)
    tower(25.7,26.,2.6,2.6,1)
    tower(26.,28.3,2.6,.16,6)
    tower(28.,29.3,.09,.09,1)
    for k in range(10):
        az=rot(pi*k*.2,1)
        out.append(at(span([1.88,21.68,0],[1.88,25.85,0],.088,1),az))
        out.append(at(span([2.9,21.6,0],[2.9,22.8,0],.075,1),az))
        out.append(at(span([2.9,22.75,0],[2.9*cos(pi*.2),22.75,-2.9*sin(pi*.2)],.062,1),az))
    for k in range(6):
        out.append(at(box(.24,2.,.85,8),rot(k*pi/3,1)@tr(2.37,14.4,0)))
    for dx,dz in ((-7,1),(-7,-9)):
        out.append(at(box(7.,9.,7.,5),tr(dx,2,dz)))
        out.append(at(box(5.,.43,8.,6),tr(dx+1.95,7.3,dz)@rot(-.45)))
        out.append(at(box(5.,.43,8.,6),tr(dx-1.95,7.3,dz)@rot(.45)))
    return buf(at(np.vstack(out),tr(px,y,pz)))

def delta():
    out=[]
    apex=np.array([0.,.04,-3.2])
    for side in (-1,1):
        tip=np.array([side*5.3,.18,.53])
        edge=tip-apex
        out.append(span(apex,tip,.071,10,.042,24))
        for s in (.058,.23,.48,.74,.94):
            radius=.084-.029*s
            a=apex+edge*s
            for j in range(6):
                out.append(span(a+edge*j*.0032,a+edge*(j+.97)*.0032,radius,11, n=22))
        u=np.linspace(.0,1.,121)[:,None]
        v=np.linspace(0.,1.,64)[None,:]
        x=side*5.3*u
        z=-3.2+3.73*u+v*(4.23-.57*u)*(1.-u)**.55
        wave=np.sin(v*pi)
        sag=(.34+.017*np.cos(u*42))*(1.-u)**.5
        y=.04+.14*u+wave*sag-.25*v*(1.-u)+.012*np.sin(60*u)*wave
        p=np.stack(np.broadcast_arrays(x,y,z),axis=-1)
        ns=norm(np.cross(np.gradient(p,axis=1),np.gradient(p,axis=0)))*side
        out.append(grid(tuple(p.transpose(2,0,1)),tuple(ns.transpose(2,0,1)),9,0))
    out.append(span([0,.027,-3.29],[0,.14,1.2],.073,10,n=24))
    for j in range(8):
        out.append(span([0,.033,-3.22+.024*j],[0,.033,-3.197+.024*j],.092,11,n=22))
    out.append(at(ball(.086,12),tr(0,.053,-3.23)))
    return buf(*out)

def pier():
    out=[]
    for k in range(28):
        out.append(at(box(2.34,.14,.465,10),tr(0.,.86,-k*.5)))
    for x in (-1.,1.):
        for k in range(5):
            out.append(span([x,-2.,-k*3.2],[x,1.55,-k*3.2],.15,10,n=9))
    return buf(at(np.vstack(out),tr(-11,0,-coast(-11)+3.8)))

def boat():
    out=[]
    u=np.linspace(-1,1,37)[:,None]
    radius=1.31*(1.-u*u)**.79
    for s in (-1.,1.):
        v=np.linspace(0.,1.,7)[None,:]
        out.append(grid((s*radius*(.46+.54*v),-.45+v*1.23+.45*u*u,u*3.21),(s,-.64,1.32*u),10,0))
        out.append(grid((s*radius*v,.13,u*3.21),(0,1,0),1,0))
        for k in range(3):
            out.append(at(box(2.,.12,.34,10),tr(0,.65,(k-1)*1.44)))
    out.append(span([0.,.14,.4],[0.,6.71,.4],.094,10,.051))
    out.append(span([0.,5.24,.4],[0.,2.6,-2.58],.073,10))
    out.append(span([0.,5.3,.4],[0.,2.72,-2.45],.21,5,.12))
    out.append(span([0,6.4,.4],[-1.57,6.53,.29],.19,6,.04))
    return buf(*out)

def gull():
    # Plumagem branca e pontas escuras. As primárias giram depois do braço.
    body=ball(1.,13,14,9)
    core=buf(oval(body,[0.,0.,0.],[.095,.089,.338],13),
             oval(body,[0.,.036,-.287],[.078,.080,.12],13),
             span([0,.025,-.38],[0,.019,-.52],.034,12,.006),
             span([0,-.034,.165],[0,.04,.432],.06,13,.095))
    def part(upper):
        s=np.linspace(0.,1.,15)[:,None]
        v=np.linspace(-1.,1.,9)[None,:]
        x=s*(.537 if upper else .606)
        y=(1.-v*v)*.035+.047*np.sin(s*pi)
        if upper:
            z=-.092*s+v*(.169-.045*s)
        else:
            z=.359*s*s+v*.124*(1.-s*s)**.63
            y*=1.-s*s
        n=(.076*s,1.,.36*v)
        geom=grid((x,y,z),n,13,0)
        if not upper:
            geom[geom[:,0]>.419,6]=8
        return buf(geom)
    return core,part(True),part(False)

def seabirds(t):
    core,arm,winglet=bird
    for j,(x,y,z) in enumerate([(-1,0,0),(-8,2,-3),(7,1,2),(-14,6,-11),(11,7,-9),(-7,1,-19),(12,3,-27)]):
        k=t-6.5
        a=8.8*t+j*1.65
        base=tr(x+9.4*k,16.4+y+.48*sin(k*1.24+j)-.059*sin(a),z-137.-9.82*k)@rot(-.68+.061*cos(k+j),1)@rot(.13*sin(j+1.7*k))
        size=1.26
        base[:3,:3]*=size
        draw(core,base)
        work=.64+.36*sin(1.26*t+3.2*j)
        for side in (-1,1):
            segment=base@np.diag([side,1,1,1])@rot(.13+.395*work*sin(a))
            draw(arm,segment)
            draw(winglet,segment@tr(.537,0,-.092)@rot(-.187+.339*work*sin(a-.941)))

common=noise_lib+"""
uniform mat4 cam;
out vec4 frag;
vec3 sun=normalize(vec3(.32,.155,-1.));
vec3 glow=vec3(1.,.69,.33);
float coast(float x){
    return 78.+7.*sin(.097*x+.25)+2.2*sin(.18*x)-8.*cos(.052*x)
        +56.*exp(-sq((x+69.)/18.))+51.*exp(-sq((x-71.)/14.));
}
float wingShadow(vec3 p) {
    vec2 d=p.xz-cam[3].xz+vec2(.21,.72)*(cam[3].y-p.y);
    float z=d.y-abs(d.x)*.68;
    return 1.-.42*(1.-smoothstep(.08,.56,abs(z)-1.8+.29*abs(d.x)))*(1.-smoothstep(4.2,5.2,abs(d.x)));
}
vec3 mist(vec3 ray,vec3 col,float dist){
    vec3 sky=mix(vec3(.38,.74,.899),vec3(1.,.836,.64),pow(pos(dot(ray,sun)),5.));
    sky+=.26*glow*pow(pos(dot(ray,sun)),27.);
    return mix(col,sky,1.-exp(-.0031*dist));
}
"""

oceansky=common+"""
in vec2 uv;
vec3 heavens(vec3 d){
    float sd=distance(d,sun);
    vec3 c=mix(vec3(1.12,.80,.60),vec3(.234,.745,.922),smoothstep(-.043,.36,d.y));
    c=mix(c,vec3(.082,.34,.696),smoothstep(.23,.77,d.y));
    float h=max(.007,d.y);
    vec2 uv=d.xz/(.18+h)*vec2(1.43,1.91)+cam[3].xz*.00055;
    vec2 p=uv+vec2(12.72+.016*t,57.08);
    float n=fbm(p*1.7+vec2(.25*fbm(p*3.0)));
    n+=.045*noise(p*48.);
    float cloud=smoothstep(.485,.512,n)*smoothstep(.025,.075,h);
    float fall=fbm(p*1.7+vec2(.175,.12));
    vec3 base=mix(vec3(.73,.65,.773),vec3(1.08,.851,.688),smoothstep(.34,.65,fall));
    vec3 col=mix(vec3(1.33,1.21,.89),base,smoothstep(.50,.61,n));
    c=mix(c,col,cloud*.94);
    c+=glow*(.30*exp(-sd*3.2)+.32*exp(-sd*18.)+.22*exp(-sd*39.));
    c+=vec3(2.9,2.2,1.3)*(1.-smoothstep(.038,.041,sd));
    return c;
}
vec3 water(vec3 d){
    float dist=-cam[3].y/min(d.y,-.0003);
    vec2 p=cam[3].xz+d.xz*dist;
    float depth=-p.y-coast(p.x);
    float m=fbm(p*.048+5.7);
    vec3 sea=mix(vec3(.22,.914,.833),vec3(.007,.623,.73),smoothstep(4.,39.,depth+15.*m));
    sea=mix(sea,vec3(.054,.331,.598),smoothstep(20.,120.,depth+43.*m));
    float swell=noise(p*.38+vec2(0.,-.33*t));
    float waves=noise(p*vec2(.82,3.4)+swell*1.65-vec2(.07*t,1.07*t));
    float ripple=noise(p*vec2(1.54,7.1)+.63*swell+.78*t);
    sea+=vec3(.065,.125,.087)*(2.4*m+.44*swell+.48*waves-1.54);
    float l=depth+1.64*(swell-.4)+.38*waves+.96*t;
    float br=abs(fract(l/6.7+.5)-.5)*6.7;
    float foam=(1.-smoothstep(.21,.73,br))*exp(-.142*pos(depth))*.94;
    foam+=1.-smoothstep(-.15,1.54,depth+.93*waves-.42);
    foam+=.38*smoothstep(.64,.76,waves*.64+.36*ripple)*exp(-.032*pos(depth));
    sea=mix(sea,vec3(.92,1.042,1.048),min(1.,foam));
    float activeWaves=smoothstep(.048,.42,-d.y);
    sea=mix(sea,vec3(.477,.842,.972),(.11+.24*activeWaves)*smoothstep(.68,.97,waves+.10*ripple));
    sea*=wingShadow(vec3(p.x,0.,p.y));
    vec2 jet=p-vec2(-11.,-coast(-11.)-3.1);
    sea*=.66+.34*smoothstep(-.08,.51,max(abs(jet.x+.18)-1.19,abs(jet.y)-6.6));
    float boat=length((p-vec2(-7.83,-coast(-11.)-7.13))*vec2(.76,.3));
    sea*=.54+.46*smoothstep(.84,1.51,boat);
    sea+=.17*vec3(.76,1.,1.)*(1.-smoothstep(.02,.11,abs(boat-1.+.1*swell)));
    float x=abs(d.x-.32*abs(d.z));
    float mask=exp(-sq(x/(.066+.21*abs(d.y))))*exp(-sq((d.y+.155)/.49));
    float glitter=smoothstep(.684,.817,.54*waves+.26*ripple+.20*swell);
    float g=2.3*glitter+.24*smoothstep(.6,.83,waves);
    sea+=vec3(1.0,.88,.5)*(.16+mask)*(g*(.12+.88*activeWaves)+.13);
    sea+=glow*mask*(.34+.64*pow(1.-abs(d.y),7.));
    sea=mix(sea,vec3(.46,.714,.836)+glow*.46*mask,.74*smoothstep(-.33,-.029,d.y));
    return mix(sea,vec3(1.05,.85,.74)+glow*.23*mask,smoothstep(-.06,.009,d.y));
}
void main(){
    vec2 q=uv*2.-1.;
    vec3 d=normalize(mat3(cam)*vec3(q.x*1.7777778,q.y,-1.88));
    frag=vec4(d.y>0.?heavens(d):water(d),1.);
}
"""


surface=common+"""
in vec3 vpos,vnorm,local;
in vec2 mat;
uniform sampler2D shade;
uniform mat4 lightVP;
float sunlit(vec3 p){
    vec3 q=(lightVP*vec4(p,1.)).xyz*.5+.5;
    if (any(greaterThan(abs(q.xy-.5),vec2(.5)))) return 1.;
    float s=0.;
    for(int y=-1;y<=1;y++) for(int x=-1;x<=1;x++){
        s+=step(q.z-.00128,texture(shade,q.xy+vec2(x,y)/3072.).r);
    }
    return s/9.;
}
void main(){
    vec3 p=vpos; if(p.y<0.)discard;
    vec3 n=normalize(vnorm);
    vec3 ray=normalize(p-cam[3].xyz);
    float depth=length(p-cam[3].xyz);
    int m=int(mat.x+.5);
    float grain=mat.y;
    vec3 L=normalize(vec3(.47,.78,-.93));
    vec2 pos2=p.xz+p.y*vec2(.31,.67);
    float A=noise(pos2*.48);
    float B=noise(pos2*3.72);
    float light=sunlit(p);
    float edge=pow(1.-abs(dot(n,ray)),3.);
    vec3 C=vec3(.29,.16,.105);
    if(m==0){
        float path=abs(p.x+13.+3.*sin(.13*p.z));
        C=mix(vec3(.2,.50,.185),vec3(.73,.83,.24),A*.66+B*.33);
        C=mix(C,vec3(.89,.605,.328),1.-smoothstep(1.22,1.8,path+.33*B));
        vec3 sand=mix(vec3(.85,.607,.435),vec3(1.04,.832,.63),smoothstep(.03,.46,p.y));
        C=mix(sand*(.91+.08*A+.062*B),C,smoothstep(1.32,2.18,p.y+.42*B+.47*A));
    }else if(m==2 || m==4){
        vec3 shade=mix(vec3(.015,.192,.16),vec3(.056,.384,.166),grain);
        vec3 top=mix(vec3(.202,.596,.157),vec3(.772,.867,.211),grain);
        if(grain>1.06){shade=vec3(.44,.071,.17);top=vec3(1.01,.399,.367);}
        float a=n.y*.57+dot(n,L)*.37+.24+(B-.5)*.69+.57*(A-.5);
        C=mix(shade,top,.59*smoothstep(-.28,1.,a)+.41*smoothstep(.35,.46,a));
        if(m==4) C=mix(vec3(.042,.29,.163),vec3(.78,.89,.182),.19*grain+.68*pos(dot(n,L)));
        C+=vec3(.63,.579,.103)*edge*pos(n.y)*.37;
    }else if(m==3){
        C=mix(vec3(.19,.157,.212),vec3(.685,.567,.473),.53*grain+.37*A+.10*B);
        if(p.y<.5)C*=.67;
        if(n.y>.61 && p.y>3.5)C=mix(C,vec3(.377,.56,.19),.42);
    }else if(m==5) C=vec3(1.,.907,.781);
    else if(m==6) C=vec3(.93,.191,.081);
    else if(m==7) C=vec3(2.51,1.62,.58);
    else if(m==8) C=vec3(.042,.147,.155);
    else if(m==13)C=vec3(1.15,1.07,.88);
    if(m==10 && depth>7.){
        C=mix(vec3(.431,.245,.155),vec3(.877,.49,.225),.21+.48*A+.22*B);
    }else if(m==9 || m==10 || m==11 || m==12){
        vec2 uv=local.xz;
        float x=abs(uv.x);
        float seam=uv.y+3.2-.704*x;
        float lit=pos(dot(n,normalize(vec3(.52,.84,-.24))));
        if(m==9){
            float rough=noise(uv*42.)+.57*noise(uv*171.);
            float shade1=.87+.08*rough+.045*sin(x*30.+sin(uv.y*8.)*.25);
            C=vec3(1.062,.897,.653)*shade1;
            float band=abs(seam-.28);
            if(band<.112||abs(seam-.48)<.014||abs(seam-.083)<.013) C=vec3(.041,.383,.407);
            if(band<.017) C=vec3(.99,.68,.196);
            if(abs(fract(uv.x*1.45+.5)-.5)<.009) C*=.77;
            if(abs(seam-.553)<.013 && fract(uv.x*14.)<.57) C*=.52;
            vec2 emblem=uv-vec2(0.,-2.28);
            float radius=length(emblem);
            float rays=cos(12.*atan(emblem.x,emblem.y));
            if(abs(radius-.187)<.013||abs(radius-.342)<.009||radius<.131) C=vec3(.679,.247,.065);
            if(radius>.221&&radius<.314&&rays>(radius-.248)*12.) C=vec3(.825,.383,.112);
            C*=.90+.11*lit-.33*exp(-pos(seam)*11.);
        }else{
            float grain=noise(vec2(seam*65.+x*.46,x*3.))+noise(uv*231.)*.11;
            C=mix(vec3(.36,.139,.046),vec3(.89,.51,.184),grain);
            if(m==11) C=vec3(.94,.698,.393)*(.76+.32*noise(uv*200.));
            if(m==12) C=vec3(.941,.54,.147)+1.12*pow(pos(dot(reflect(ray,n),L)),23.);
            C*=.49+.54*lit;
        }
        frag=vec4(C,1.);
        return;
    }
    float day=pos(dot(n,L));
    vec3 diffuse=vec3(.428,.573,.691)*(.79+.25*n.y)+light*vec3(.83,.608,.296)*(.37+.63*day);
    C=C*diffuse+vec3(.045,.045,.11)*(1.-light)+.1*edge*glow*light;
    if(m==13) C*=mix(vec3(.79,.82,.86),vec3(.206,.239,.297),smoothstep(-.183,.075,ray.y));
    C*=wingShadow(p);
    C=mist(ray,C,depth);
    frag=vec4(C,1.);
}
"""
grade=noise_lib+"""
in vec2 uv;
out vec4 frag;
uniform sampler2D pic;
void main(){
    vec3 c=texture(pic,uv).rgb;
    vec3 light=textureLod(pic,uv,4.).rgb;
    vec3 b=textureLod(pic,uv,6.5).rgb;
    c+=.165*max(light-.75,0.)+.105*max(b-.71,0.);
    c=mix(c,.86+.14*(1.-exp(-max(c-.86,0.)*7.14)),step(.86,c));
    c=(c-.41)*1.034+.407;
    c*=1.022-.27*dot(uv-.5,uv-.5);
    c+=.011*(hash(gl_FragCoord.xy+t)-.5);
    frag=vec4(c,1.);
}
"""
def draw(geo,transform=eye4):
    matrix(objLoc,transform)
    bid,count=geo
    BindBuffer(34962,bid)
    for i,(num,off) in enumerate(((3,0),(3,12),(2,24))):
        VertexAttribPointer(i,num,5126,0,32,off)
    DrawArrays(4,0,count)

def build():
    global model,env,fx,sceneF,finalF,vpLoc,objLoc,scenery,wing,vessel,depthMap,lightVP,bird
    # O pano responde a rajadas. A bainha presa às varas permanece imóvel.
    wind="""
    vec3 p=a_pos;
    if (a_mat.x==9.) {
        float seam=p.z+3.2-.704*abs(p.x);
        p.y+=smoothstep(0.,1.22,seam)*.018*(sin(seam*7.-t*9.4)+.56*sin(p.x*11.-t*6.3));
    }
    vec4 w=obj*vec4(p,1.);
    """
    vertex='uniform float t;\n'+model_vert.replace('vec4 w=obj*vec4(a_pos,1.);',wind)
    model,env,fx=program(vertex,surface),program(quad,oceansky),program(quad,grade)
    sceneF=target(width,height,True)
    finalF=target(width,height)
    scenery=[terrain(),garden(),structure(),pier()]
    wing=delta()
    bird=gull()
    vessel=boat()
    shadow=program(model_vert,"""out vec4 frag;void main(){frag=vec4(vec3(gl_FragCoord.z),1.);}""")
    depthMap=target(3072,3072,True)
    lightVP=np.diag([1/137,1/90,-1/166,1.])@np.linalg.inv(tr(0,10,-55)@rot(2.674,1)@rot(-.643,0))
    for i in range(3):EnableVertexAttribArray(i)
    Viewport(0,0,3072,3072)
    BindFramebuffer(36160,depthMap[0])
    Clear(16640)
    Enable(2929)
    UseProgram(shadow)
    matrix(loc(shadow,'vp'),lightVP)
    objLoc=loc(shadow,'obj')
    for mesh in scenery: draw(mesh)
    vpLoc,objLoc=loc(model,'vp'),loc(model,'obj')
    print('malhas',GetError(),flush=True)

def render(t,dx=0.,dy=0.):
    yaw=.209-.49*ease((t-.46)/4.57)+.176*ease((t-4.87)/4.4)
    bank=.172*sin(.819*t+.13)-.07
    pitch=-.241-.823*ease((t-.43)/3.14)+.983*ease((t-3.67)/3.53)
    x=-11.-5.7*sin(t*.53)+1.25*t
    z=7.-17.3*t
    h=47.-31.*ease((t+.33)/8.9)
    cm=tr(x,h,z)@rot(yaw,1)@rot(pitch,0)@rot(bank)
    projection=np.array([[1.88*9/16,0,0,0],[0,1.88,0,0],[0,0,-1.00027,-.2],[0,0,-1.,0]])
    projection[0,2],projection[1,2]=2.*dx/width,2.*dy/height
    vp=projection@np.linalg.inv(cm)
    Viewport(0,0,width,height)
    BindFramebuffer(36160,sceneF[0])
    Clear(16640)
    use(env,t,0.,cm)
    Disable(2929)
    DrawArrays(4,0,3)
    Enable(2929)
    use(model,t,0.,cm)
    ActiveTexture(33984)
    BindTexture(3553,depthMap[1])
    Uniform1i(loc(model,'shade'),0)
    matrix(loc(model,'lightVP'),lightVP)
    matrix(vpLoc,vp)
    for g in scenery:draw(g)
    seabirds(t)
    draw(vessel,tr(-7.74,.093*sin(t*1.57),-coast(-11)-7.51)@rot(.166+.121*sin(.47*t),1)@rot(.046*sin(1.5*t)))
    draw(wing,cm@rot(.047*sin(2.31*t)+.019*sin(3.87*t))@tr(.09*sin(1.51*t),-2.15+.059*sin(2.71*t),-2.43)@rot(.096+.014*cos(3.51*t),0))
    Disable(2929)
    BindFramebuffer(36160,finalF[0])
    ActiveTexture(33984)
    BindTexture(3553,sceneF[1])
    TexParameteri(3553,10241,9987)
    GenerateMipmap(3553)
    use(fx,t,0.,cm)
    Uniform1i(loc(fx,'pic'),0)
    DrawArrays(4,0,3)
    img=np.empty((height,width,3),np.uint8)
    ReadPixels(0,0,width,height,6407,5121,img.ctypes.data)
    err=GetError()
    if err: raise RuntimeError(err)
    return img[::-1]

if __name__=='__main__':
    test='--test' in sys.argv
    width,height=(960,540) if test else (1920,1080)
    build()
    if test:
        from PIL import Image
        for t in (0,1.4,2.9,3.7,5,5.8,6.5,7,8.94):
            path=Path(__file__).resolve().parents[3]/f'Builds/Filme/QA/Voo{t}.jpg'
            path.parent.mkdir(exist_ok=True,parents=True)
            Image.fromarray(render(t)).save(path,quality=95)
            print(path)

    else:
        import imageio_ffmpeg as ff
        dst=Path(__file__).resolve().parents[3]/'Art/Filme/planos/voo.mp4'
        dst.parent.mkdir(parents=True,exist_ok=True)
        proc=subprocess.Popen([ff.get_ffmpeg_exe(),'-y','-v','error','-f','rawvideo','-pix_fmt','rgb24','-s',f'{width}x{height}','-r','24','-i','-','-vf','scale=in_range=full:out_range=tv:out_color_matrix=bt709,format=yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-c:v','libx264','-crf','15','-threads','4','-preset','veryfast','-movflags','+faststart',str(dst)],stdin=subprocess.PIPE,creationflags=subprocess.CREATE_NO_WINDOW)
        start=time.perf_counter()
        acc=np.empty((height,width,3),np.uint16)
        out=np.empty((height,width,3),np.uint8)
        for i in range(216):
            acc.fill(2)
            # Quatro amostras por pixel ao longo de meio quadro de exposição.
            for k,(jx,jy) in enumerate(((1,3),(-3,1),(3,-1),(-1,-3))):
                acc+=render((i+.25+.125*k)/24.,jx/8.,jy/8.)
            np.right_shift(acc,2,out=out,casting='unsafe')
            proc.stdin.write(out.tobytes())
            if i%48==0: print(i,time.perf_counter()-start,flush=True)
        proc.stdin.close()
        assert proc.wait()==0
        print(dst, time.perf_counter()-start)

