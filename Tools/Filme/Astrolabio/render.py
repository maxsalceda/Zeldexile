"""Tomada original do Astrolábio. Windows, OpenGL 4.3, Python 3 com numpy e imageio_ffmpeg."""
from ctypes import *
import time, subprocess, sys, tempfile
from pathlib import Path
import numpy as np
from math import sin,cos,pi

u,g,o = windll.user32,windll.gdi32,windll.opengl32
P,I,U,F=c_void_p,c_int,c_uint,c_float
def win(d,name,r,*args):
    f=getattr(d,name)
    f.argtypes=args
    f.restype=r
    return f
hw=win(u,'CreateWindowExW',P,I,c_wchar_p,c_wchar_p,U,I,I,I,I,P,P,P,P)(0,'STATIC','',0x80000000,0,0,8,8,None,None,None,None)
assert hw
dc=win(u,'GetDC',P,P)(hw)
pfd=(c_ubyte*40)()
pfd[0],pfd[2],pfd[4],pfd[9],pfd[23]=40,1,36,32,24
idx=win(g,'ChoosePixelFormat',I,P,P)(dc,pfd)
assert win(g,'SetPixelFormat',I,P,I,P)(dc,idx,pfd)
rc=win(o,'wglCreateContext',P,P)(dc)
assert win(o,'wglMakeCurrent',I,P,P)(dc,rc)
proc=win(o,'wglGetProcAddress',P,c_char_p)
def gl(name,args='',r=None):
    n='gl'+name
    types=[dict(i=I,u=U,p=P,f=F,l=c_ssize_t,s=c_char_p)[a] for a in args]
    addr=proc(n.encode())
    globals()[name]=WINFUNCTYPE(r,*types)(addr) if addr else win(o,n,r,*types)
gl('GetString','u',c_char_p)
print(GetString(0x1f02),GetString(0x1f01),flush=True)

for row in '''CreateShader u u
ShaderSource uipp
CompileShader u
CreateProgram - u
GetShaderiv uup
GetProgramiv uup
GetShaderInfoLog uipp
GetProgramInfoLog uipp
AttachShader uu
LinkProgram u
UseProgram u
Uniform1f if
Uniform1i ii
GetUniformLocation us i
UniformMatrix4fv iiip
GenBuffers ip
BindBuffer uu
BufferData ulpu
BindFramebuffer uu
GenFramebuffers ip
FramebufferTexture2D uuuui
GenTextures ip
BindTexture uu
ActiveTexture u
TexImage2D uiiiiiuup
TexParameteri uui
GenerateMipmap u
CheckFramebufferStatus u u
EnableVertexAttribArray u
VertexAttribPointer uiuiip
Viewport iiii
DrawArrays uii
Enable u
Disable u
ClearColor ffff
Clear u
ReadPixels iiiiuup
GetError - u'''.splitlines():
    name,args,*r=row.split()
    gl(name,args.strip('-'),U if r else None)
def one(gen):
    uid=U()
    gen(1,byref(uid))
    return uid.value
def program(vs,fs):
    p=CreateProgram()
    for t,src in ((35633,vs),(35632,fs)):
        sh=CreateShader(t)
        ShaderSource(sh,1,byref(c_char_p(('#version 430\n'+src).encode())),None)
        CompileShader(sh)
        AttachShader(p,sh)
        ok=I()
        GetShaderiv(sh,35713,byref(ok))
        if not ok.value:
            b=create_string_buffer(6000)
            GetShaderInfoLog(sh,len(b),None,b)
            raise ValueError(b.value)
    LinkProgram(p)
    GetProgramiv(p,35714,byref(ok))
    if not ok.value:
        b=create_string_buffer(6000)
        GetProgramInfoLog(p,len(b),None,b)
        raise ValueError(b.value)
    return p

def target(w,h,depth=False):
    buf=one(GenFramebuffers)
    BindFramebuffer(36160,buf)
    col=one(GenTextures)
    for dep in range(2 if depth else 1):
        tex=one(GenTextures) if dep else col
        BindTexture(3553,tex)
        TexImage2D(3553,0,33190 if dep else 34842,w,h,0,6402 if dep else 6408,5126,None)
        for k in (10242,10243): TexParameteri(3553,k,33071)
        TexParameteri(3553,10241,9729)
        TexParameteri(3553,10240,9729)
        FramebufferTexture2D(36160,36096 if dep else 36064,3553,tex,0)
    assert CheckFramebufferStatus(36160)==36053
    return buf,col

def norm(a): return a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-10)
eye4=np.eye(4)
def rot(a,i=2):
    m=eye4.copy()
    j,k=(i+1)%3,(i+2)%3
    m[j,j]=m[k,k]=cos(a)
    m[j,k],m[k,j]=-sin(a),sin(a)
    return m
def tr(x=0,y=0,z=0):
    m=eye4.copy()
    m[:3,3]=x,y,z
    return m

def grid(p,n,mat,q):
    p=np.stack(np.broadcast_arrays(*p),axis=-1)
    n=np.stack(np.broadcast_arrays(*n),axis=-1)
    w=np.concatenate((p,n,np.ones_like(p[...,:1])*mat,np.broadcast_to(q,p.shape[:2]+(1,))),axis=-1)
    return np.stack((w[1:,1:],w[:-1,1:],w[:-1,:-1],w[1:,1:],w[:-1,:-1],w[1:,:-1]),axis=-2).reshape(-1,8)

def ring(r,width,z,h,mat,teeth=0,lines=0,b=0.018):
    steps=teeth*8 if teeth else 192
    a=np.linspace(0,2*pi,steps+1)[:,None]
    c,s=np.cos(a),np.sin(a)
    b=min(h*.44,width*.35,b)
    prof=np.array([[-1,b,-1,0],[-1,h-b,-1,0],[-1,h-b,-1,1],[-1+b*2/width,h,-1,1],[-1+b*2/width,h,0,1],[1-b*2/width,h,0,1],[1-b*2/width,h,1,1],[1,h-b,1,1],[1,h-b,1,0],[1,b,1,0],[1,b,1,-1],[1-b*2/width,0,1,-1],[1-b*2/width,0,0,-1],[-1+b*2/width,0,0,-1],[-1+b*2/width,0,-1,-1],[-1,b,-1,-1]])
    side,d,rad,az=prof.T
    rr=side*width*.5+r
    if teeth:
        add=np.resize(np.array([0,0,.04,.105,.105,.105,.04,0])*.14*2*pi*r/teeth/.045,steps+1)[:,None]
        rr=rr+np.maximum(side,0)*add
    nz=az+c*0
    marks=np.broadcast_to(np.where((az>.99)&(rad==0.),float(lines),0.)[None,:,None],nz.shape+(1,))
    return grid((rr*c,rr*s,z+d),(rad*c,rad*s,nz),mat,marks)

def ball(r,mat,w=16,n=8):
    a,b=np.linspace(0,2*pi,w+1)[:,None],np.linspace(-pi*.5,pi*.5,n+1)
    p=(np.cos(a)*np.cos(b),np.sin(a)*np.cos(b),np.sin(b))
    return grid(tuple(r*v for v in p),p,mat,0)

def at(verts,mat):
    v=verts.copy()
    v[:,:3]=v[:,:3]@mat[:3,:3].T + mat[:3,3]
    v[:,3:6]=v[:,3:6]@mat[:3,:3].T
    return v
def place(v,num,r,z,offset=0):
    return np.vstack([at(v,rot(i*2*pi/num+offset)@tr(r,0,z)) for i in range(num)])

def box(l,w,h,mat):
    verts=[]
    for i in range(3):
        j,k=(i+1)%3,(i+2)%3
        for v in (1,-1):
            for a,b in ((-1,-1),(1,-1),(1,1),(-1,-1),(1,1),(-1,1)):
                p=np.zeros(8)
                p[i],p[j],p[k],p[i+3],p[6]=v,a,b,v,mat
                p[:3]*=np.array([l,w,h])/2
                verts.append(p)
    return np.array(verts)

def buf(*vs):
    arr=np.vstack(vs).astype('f')
    bid=one(GenBuffers)
    BindBuffer(34962,bid)
    BufferData(34962,arr.nbytes,arr.ctypes.data,35044)
    return (bid,len(arr))

def bezel(r,w,num,metal=1):
    h=w*.54
    return buf(ring(r,w,0,h,metal,lines=num*12),ring(r-w*.44,w*.12,0,h*1.25,0),
               ring(r+w*.44,w*.12,0,h*1.25,0),ring(r-w*.78,w*.06,0,h*.3,0),
               place(ball(w*.12,0,10,6),num*2,r,h),
               place(ring(0.27*w,w*.13,0,h*.4,0),num,r,h),
               place(ball(.221*w,3),num,r,h*1.35),
               place(box(w*.32,w*.12,h*.48,0),num,r-w*.63,h*.23))

def gear(r,teeth):
    w=.16*r
    return buf(ring(r-w*.5,w,0,.13,0,teeth=teeth),
               ring(r*.84,w*.36,.05,.12,1,lines=84),
               ring(r*.8,w*.11,.12,.08,0),
               place(ball(.025*r,0),16,r*.84,.17),
               place(box(.71*r,.102*r,.106,1),8,r*.49,.065),
               place(box(.7*r,.049*r,.09,0),8,r*.49,.101),
               ring(.26*r,.066*r,0,.169,0),ring(.134*r,.18*r,0,.24,1),ring(.1*r,.09*r,.21,.07,0),
               ball(.14*r,3))

noise_lib="""
uniform float t, blood;
float hash(vec2 p){
    vec3 p3 = fract(vec3(p.xyx)*vec3(.1031,.11369,.13787));
    p3 += dot(p3, p3.yzx+19.19);
    return fract((p3.x+p3.y)*p3.z);
}
float noise(vec2 p){
    vec2 i=floor(p),w=fract(p); w=w*w*(3.-2.*w);
    return mix(mix(hash(i),hash(i+vec2(1.,0.)),w.x),mix(hash(i+vec2(0.,1.)),hash(i+vec2(1.)),w.x),w.y);
}
float fbm(vec2 p){
    float n=0.,v=.5;
    for(int i=0;i<5;i++){
        n+=noise(p)*v;
        p=mat2(1.22,1.59,-1.59,1.22)*p+vec2(6.339,14.57);v*=.51;
    }
    return n;
}
float pos(float x){return max(0.,x);}
float sq(float x){return x*x;}
vec3 cold=vec3(.11,.81,1.);
vec3 gold=vec3(1.,.53,.115);
vec3 ember=vec3(1.,.055,.012);
"""

model_vert="""
layout(location = 0) in vec3 a_pos;
layout(location = 1) in vec3 a_norm;
layout(location = 2) in vec2 a_mat;
uniform mat4 vp,obj;
out vec3 vpos,vnorm,local;
out vec2 mat;
void main(){
    mat=a_mat;local=a_pos;
    vec4 w=obj*vec4(a_pos,1.);
    vpos=w.xyz; vnorm=mat3(obj)*a_norm;
    gl_Position=vp*w;
}
"""
model_frag=noise_lib+"""
in vec3 vpos,vnorm,local;
in vec2 mat;
uniform mat4 cam;
out vec4 frag;
const float PI=3.14159265;
vec3 spec(vec3 n,vec3 ray){
    vec3 r=reflect(ray,n);
    vec3 key=normalize(vec3(.7,.4,.67));
    float k=dot(r,key);
    float b=dot(r,normalize(vec3(-.8,-.2,.5)));
    float w=dot(r,normalize(vec3(-.25,.8,-.45)));
    float facing=abs(dot(ray,n));
    float band=pos(cos(atan(r.x,r.z)*6.5+2.3*sin(r.y*4.0)+.6*vpos.x+.13*t));
    vec3 a=mix(vec3(.07,.06,.072),vec3(.53,.5,.44),.5+r.y*.5);
    a*=.29+.54*pos(r.y)+1.63*pow(band,8.)+.66*(1.-smoothstep(.1,.15,abs(r.y+.22)))+.46*pos(dot(n,key));
    a+=vec3(1.0,.74,.49)*(.68*pow(pos(k),7.)+3.*pow(pos(k),28.)+7.*pow(pos(k),140.));
    a+=vec3(.18,.69,1.)*(2.5*pow(pos(b),9.)+7.*pow(pos(b),85.));
    a+=vec3(.8,.76,.6)*pow(pos(w),17.)*10.;
    return a;
}
float mare(vec3 p){
    vec2 u=p.xz+vec2(.25,.8)*p.y;
    float q=fbm(u*4.29+1.9*fbm(u*2.31))+fbm(p.yz*6.7)*.41;
    return .28*smoothstep(.55,.56,q)+.26*smoothstep(.69,.71,q)+.24*smoothstep(.77,.78,q)+.22*smoothstep(.90,.93,q);
}
vec3 moon(vec3 n,vec3 ray){
    vec3 m=normalize(local);
    float rim=pow(1.-pos(-dot(n,ray)),2.0);
    float lamp=dot(n,normalize(vec3(-.38,.45,.83)));
    float plains=mare(m);
    float eclipse=blood;
    vec3 surface=mix(vec3(.79,.95,1.1),vec3(.13,.41,.56),plains);
    surface*=mix(.16,1.,smoothstep(-.035,.035,lamp))*(.58+pos(lamp)*.85);
    surface+=cold*.75*rim;
    surface+=vec3(1.4,1.5,1.4)*smoothstep(.45,.99,rim);
    vec3 red=mix(vec3(1.85,.067,.022),vec3(.52,.003,.016),plains);
    red*=mix(.25,1.,smoothstep(-.08,.07,lamp))*(.56+.9*pos(lamp));
    red+=vec3(1.5,.19,.025)*rim*1.4;
    float b=smoothstep(-.125,.125,2.8*eclipse-1.37-n.x*.86+n.y*.48+plains*.15);
    float front=1.-abs(b*2.-1.);
    return mix(surface,red,b)+gold*front*front*.86;
}
void main(){
    vec3 p=vpos;
    vec3 n=normalize(vnorm),ray=normalize(p-cam[3].xyz);
    float facing=abs(dot(n,ray));
    vec3 color;
    float radius=length(local.xy);
    if(mat.x>3.5){
        color=moon(n,ray);
    } else if(mat.x>1.5){
        vec3 glow=mat.x>2.5?mix(cold,ember,blood):gold;
        float k=pos(dot(reflect(ray,n),normalize(vec3(-.25,.68,.74))));
        color=glow*(.24+1.76*facing+.45*sin(t*1.81+p.x*6.))
            +vec3(1.1,1.2,1.3)*(pow(k,12.)*2.65+.45*pow(1.-facing,3.));
    } else {
        vec3 base=mat.x<.5 ? vec3(.86,.34,.082) : vec3(.018,.042,.078);
        vec3 s=spec(n,ray);
        vec3 chalk=mix(vec3(.074,.027,.008),vec3(.007,.012,.03),mat.x);
        vec3 fromMoon=normalize(-p);
        float fresnel=pow(1.-facing,3.);
        vec3 back=mix(vec3(.09,.58,.77),vec3(1.38,.048,.013),blood);
        color=chalk+base*s;
        color+=mix(base,vec3(1.,.96,.87),.70)*min(2.1,.75*pow(pos(max(s.x,s.y)*.26),2.5));
        color+=(.32*pos(dot(n,fromMoon))+.39*fresnel)*back*min(1.1,5./dot(p,p));
        color+=vec3(.58,.3,.14)*fresnel*pos(n.y+.45);
        if(mat.y>0.) {
            float a=atan(local.y,local.x)/6.2831853+.5;
            float w=mat.y*a;
            float draw=abs(fract(w+.5)-.5);
            float r=fract(radius*14.);
            float m=1.-smoothstep(.055,.091+fwidth(w)*.31,draw);
            float acc=1.-smoothstep(.19,.23,abs(fract(w/4.+.5)-.5));
            color=mix(color,vec3(.98,.55,.2)*(.6+.93*acc),m*(.34+.61*acc));
        }
        float patina=noise(local.xy*vec2(130.,115.)+local.zz*32.);
        color*=.85+.29*patina;
        color+=vec3(.075,.13,.12)*smoothstep(.76,.9,noise(local.xy*13.)*.76+.25*patina);
        // Raised, sharply defined lips and oxidized lines, clear at long distance.
        color*=.48+.52*smoothstep(.001,.09,facing);
    }
    float fog=1.-exp(-max(0.,-p.z-1.)*.115);
    color=mix(color,vec3(.009,.039,.081),fog);
    float dof=clamp((p.z-1.76)*.80,0.,1.);
    frag=vec4(color,dof);
}
"""
quad="""
out vec2 uv;
void main(){
    uv=vec2((gl_VertexID<<1)&2,gl_VertexID&2);
    gl_Position=vec4(uv*2.-1.,.99,1.);
}
"""
sky=noise_lib+"""
uniform mat4 cam;
in vec2 uv;
out vec4 frag;
vec3 sparkles(vec2 p,float rarity,float rad,float intensity){
    vec2 cell=floor(p);
    float h=hash(cell);
    if(h<rarity) return vec3(0.);
    float d=(h-rarity)/(1.-rarity);
    vec2 st=fract(p)-.5+.58*(vec2(hash(cell+3.),hash(cell+7.))-.5);
    float r=length(st);
    float twinkle=1.+.46*sin(3.0*t+80.*h);
    float width=rad*(.38+d*d*1.17)*twinkle;
    float center=exp(-sq(r/width));
    float cross=exp(-abs(st.x*st.y)*9400.)*exp(-r*19.)*step(.82,d);
    vec3 tint=mix(vec3(.21,.65,1.),vec3(1.,.59,.23),hash(cell+11.));
    return tint*(center*1.91+cross+exp(-r*23.)*.35)*twinkle*intensity;
}
void main(){
    vec2 vp=uv*2.-1.;
    vec3 ray=mat3(cam)*vec3(vp.x*1.777778,vp.y,-2.38);
    vec2 p=ray.xy/(-ray.z)*1.86;
    vec2 st=p+cam[3].xy*.061;
    float mist=fbm(st*1.83+5.5);
    float mist2=fbm(st*3.3+mist*1.7+8.+.012*t);
    float cloud=pow(pos(mist2*.47+mist*.63),2.69);
    vec3 color=vec3(.0035,.006,.027)+cloud*mix(vec3(.022,.008,.09),vec3(.01,.17,.24),mist2);
    color+=vec3(.095,.008,.084)*pow(pos(.85-mist),2.4);
    float radius=length(st);
    float a=atan(st.y,st.x)+t*.017;
    float arc=abs(fract(radius*5.6+.5)-.5);
    float marks=abs(fract(a*60./3.14159+.5)-.5);
    float guide=1.-smoothstep(.001,.007,arc);
    color+=vec3(.044,.125,.163)*guide*.5;
    color+=vec3(.068,.116,.18)*(1.-smoothstep(.018,.04,marks))*(1.-smoothstep(.008,.063,arc));
    float c=cos(t*.019),s=sin(t*.019);
    vec2 stars=mat2(c,-s,s,c)*p;
    color+=sparkles(stars*28.,.92,.023,2.1);
    color+=sparkles(stars*76.,.90,.067,.68);
    vec2 proj=ray.xy*(-cam[3].z/ray.z)+cam[3].xy;
    float d=length(proj);
    color+=mix(vec3(.11,.41,.62),vec3(.92,.067,.011),blood)*(.12*exp(-d*.51)+.35*exp(-d*1.6));
    frag=vec4(color,0.);
}
"""
post=noise_lib+"""
uniform sampler2D pic;
in vec2 uv;
out vec4 frag;
vec3 gather(float level){
    vec2 delta=exp2(level)*.47/vec2(textureSize(pic,0));
    vec2 dx=delta*vec2(1.,1.),dy=delta*vec2(-1.,1.);
    return (textureLod(pic,uv+dx,level).rgb+textureLod(pic,uv-dx,level).rgb
          + textureLod(pic,uv+dy,level).rgb+textureLod(pic,uv-dy,level).rgb)*.25;
}
vec3 film(vec3 x){
    vec3 a=x*(2.51*x+.03);
    vec3 b=x*(2.43*x+.59)+.14;
    return clamp(a/b,0.,1.);
}
void main(){
    vec2 d=(uv-.5)*2.;
    vec4 raw=textureLod(pic,uv,0.);
    vec3 color=raw.rgb;
    if(raw.a>.05) color=mix(color,textureLod(pic,uv,raw.a*4.).rgb,raw.a);
    vec3 bloom=gather(3.)*.105+gather(4.6)*.14+gather(6.65)*.2;
    color+=bloom*.56;
    color*=.985-.335*dot(d,d);
    color=pow(film(color*.76),vec3(.517));
    color+=vec3(.01,.015,.035);
    color+=(hash(gl_FragCoord.xy+t*71.)-.5)*.021;
    frag=vec4(color,1.);
}
"""

def ease(t):
    t=max(0.,min(1.,t))
    return t*t*(3.-2.*t)

def matrix(loc,m):
    x=np.ascontiguousarray(m.T,dtype='f')
    UniformMatrix4fv(loc,1,0,x.ctypes.data)
def loc(p,s):
    return GetUniformLocation(p,s.encode())
def use(p,t,b,cam):
    UseProgram(p)
    Uniform1f(loc(p,'t'),t)
    Uniform1f(loc(p,'blood'),b)
    matrix(loc(p,'cam'),cam)
def draw(geo,transform):
    matrix(objLoc,transform)
    bid,count=geo
    BindBuffer(34962,bid)
    for i,(num,off) in enumerate(((3,0),(3,12),(2,24))):
        VertexAttribPointer(i,num,5126,0,32,off)
    DrawArrays(4,0,count)
def sphere_arm(r):
    return buf(ring(r,.04,-.026,.052,0),ring(r+.084,.018,-.032,.028,0),
               at(ball(.133,2),tr(r)),place(ball(.056,3),3,r+.084,0,.33))
def star_wheel(r):
    return buf(ring(r,.036,0,.04,0),ring(r+.12,.015,0,.05,0),
        place(box(r*.12,.025,.03,0),20,r,0),
        place(box(.10,.10,.04,0),20,r,0),place(ball(.034,2),20,r,.021),
        place(ball(.02,3),120,r+.12,.028))
def build():
    global model,env,fx,sceneF,finalF,vpLoc,objLoc,moon,a,b,c,a1,b1,c1,gear1,gear2,gear3,roundel,spokes,disc,motes,frame,ringSet,outer
    model,env,fx=program(model_vert,model_frag),program(quad,sky),program(quad,post)
    vpLoc,objLoc=loc(model,'vp'),loc(model,'obj')
    sceneF=target(width,height,True)
    finalF=target(width,height)
    moon=buf(ball(1.02,4,128,96))
    a,b,c=bezel(1.38,.13,9),bezel(2.05,.2,12,0),bezel(2.83,.32,12)
    a1,b1,c1=sphere_arm(1.68),sphere_arm(2.4),sphere_arm(3.12)
    gear1,gear2,gear3=gear(1.27,42),gear(1.77,56),gear(.82,27)
    roundel=bezel(3.84,.51,16)
    spokes=buf(place(box(1.25,.080,.065,0),12,3.41,-.1,pi/12),
                  place(box(1.25,.046,.095,0),12,3.41,-.1,pi/12+.04),
                  place(at(box(.176,.176,.064,0),rot(pi/4)),12,3.117,-.062,pi/12+.02),
                  place(ball(.056,2),12,3.117,-.011,pi/12+.02))
    disc=buf(ring(4.72,.24,0,.09,0,124,240),ring(4.29,.28,0,.11,1,0,360),ring(4.50,.073,.0,.14,2),
             place(ball(.115,3),28,4.34,.074),place(box(.27,.016,.10,0),140,4.43,.04))
    frame=star_wheel(3.38)
    ringSet=star_wheel(1.83)
    outer=star_wheel(5.49)
    rng=np.random.default_rng(8927)
    base1=ball(.013,2,6,5)
    base2=ball(.009,3,6,5)
    particles=[]
    for i in range(590):
        ang=rng.uniform(0,pi*2)
        r=rng.uniform(1.6,8.)
        xyz=tr(r*cos(ang),r*sin(ang),rng.uniform(-5.,2.25))
        xyz[:3,:3]*=rng.uniform(.24,1.26)
        particles.append(at(base1 if i%3 else base2,xyz))
    motes=buf(*particles)
    for i in range(3):EnableVertexAttribArray(i)
    print('malhas',GetError(),flush=True)

def render(t,dx=0.,dy=0.):
    wide=ease((t+.2)/7.1)
    close=ease((t-6.5)/6.1)
    blood=ease((t-8.0)/3.1)
    tilt=.86-.98*wide-.34*close
    dip=.35-.33*wide+.18*close
    z=3.85+5.8*wide-5.27*close
    focus=tr(-2.05*(1.-wide)+.12*close,-1.18*(1.-wide),.82*(1.-wide))
    cm=focus@rot(tilt,1)@rot(-dip,0)@rot(-.41+.48*wide-.2*close)@tr(z=z)
    projection=np.array([[2.38*9/16,0,0,0],[0,2.38,0,0],[0,0,-1.008,-.2],[0,0,-1.,0]])
    projection[0,2],projection[1,2]=2.*dx/width,2.*dy/height
    vp=projection@np.linalg.inv(cm)
    Viewport(0,0,width,height)
    BindFramebuffer(36160,sceneF[0])
    Clear(16640)
    use(env,t,blood,cm)
    Disable(2929)
    DrawArrays(4,0,3)
    Enable(2929)
    use(model,t,blood,cm)
    matrix(vpLoc,vp)
    f=t*.64+ease((t-2.)/5.1)*.9+ease((t-8.)/3.6)*1.66
    draw(moon,rot(.3+f*.104,1)@rot(.145,0))
    draw(a,rot(.21*sin(f*.72),1)@rot(.43*cos(f*.74),0)@rot(f*.48))
    draw(a1,rot(.43)@rot(.85,0)@rot(f*.6+.87))
    draw(ringSet,tr(z=-.28)@rot(-.61,1)@rot(-f*.23))
    draw(b,rot(.52*sin(f*.61),0)@rot(.87*cos(f*.64),1)@rot(-f*.39))
    draw(b1,rot(-.84)@rot(1.15,0)@rot(-f*.39))
    draw(c,rot(.58)@rot(.81*cos(f*.51),0)@rot(.72*sin(f*.5),1)@rot(f*.22))
    draw(c1,rot(-.04)@rot(.89,0)@rot(f*.2+1.9))
    draw(roundel,tr(z=-1.19)@rot(-f*.16))
    draw(spokes,tr(z=-1.19)@rot(-f*.16))
    draw(frame,tr(z=-1.19)@rot(-f*.11))
    draw(disc,tr(z=-1.37)@rot(.13*f))
    draw(outer,tr(z=-1.77)@rot(-.079*f))
    for side in (-1,1):
        # Twin gear trains winding in opposite directions.
        root=tr(4.57*side,-1.13,.84)@rot(-.34*side,1)@rot(.09,0)
        draw(gear1,root@rot(.314*f*side))
        draw(gear2,root@tr(.29*side,3.17)@rot(-.314*f*side*42./56.))
        draw(gear3,root@tr(-1.26*side,-1.82)@rot(-.314*f*side*42./27.))
        draw(gear2,tr(6.48*side,-3.18,2.43)@rot(-.32*side,1)@rot(.24*f*side))
        draw(gear1,tr(6.82*side,2.48,2.46)@rot(.25,0)@rot(-.40*f*side))
    draw(motes,rot(.032*t)@rot(.024*t,1))
    Disable(2929)
    BindFramebuffer(36160,finalF[0])
    ActiveTexture(33984)
    BindTexture(3553,sceneF[1])
    TexParameteri(3553,10241,9987)
    GenerateMipmap(3553)
    use(fx,t,blood,cm)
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
        for t in (0,2.5,5.7,8,10,11.95):
            path=Path(tempfile.gettempdir())/f'Exzel_Astro_{t}.jpg'
            Image.fromarray(render(t)).save(path,quality=95)
            print(path)
    else:
        import imageio_ffmpeg as ff
        dst=Path(__file__).resolve().parents[3]/'Art/Filme/planos/astrolabio.mp4'
        dst.parent.mkdir(parents=True,exist_ok=True)
        proc=subprocess.Popen([ff.get_ffmpeg_exe(),'-y','-v','error','-f','rawvideo','-pix_fmt','rgb24','-s',f'{width}x{height}','-r','24','-i','-','-vf','scale=in_range=full:out_range=tv:out_color_matrix=bt709,format=yuv420p','-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709','-c:v','libx264','-crf','15','-threads','4','-preset','veryfast','-movflags','+faststart',str(dst)],stdin=subprocess.PIPE,creationflags=subprocess.CREATE_NO_WINDOW)
        start=time.perf_counter()
        acc=np.empty((height,width,3),np.uint16)
        out=np.empty((height,width,3),np.uint8)
        for i in range(288):
            acc.fill(2)
            # Rotated 4-sample grid over a half-frame shutter.
            for k,(jx,jy) in enumerate(((1,3),(-3,1),(3,-1),(-1,-3))):
                acc+=render((i+.25+.125*k)/24.,jx/8.,jy/8.)
            np.right_shift(acc,2,out=out,casting='unsafe')
            proc.stdin.write(out.tobytes())
            if i%48==0: print(i,time.perf_counter()-start,flush=True)
        proc.stdin.close()
        assert proc.wait()==0
        print(dst, time.perf_counter()-start)
