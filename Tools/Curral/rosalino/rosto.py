"""o rosto do Rosalino: a arte do dono passada a limpo em formas recortadas, igual dos dois lados"""
import numpy as np
from mor_face import borra
from PIL import Image
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def curva(pts,n=60):
    p=np.array(pts,float); t=np.r_[0,np.cumsum(np.linalg.norm(np.diff(p,axis=0),axis=1))]; t/=t[-1]; q=np.linspace(0,1,n); a=[np.interp(q,t,p[:,k]) for k in range(p.shape[1])]
    a=np.stack(a,1)
    for _ in range(70): a[1:-1]=.25*a[:-2]+.5*a[1:-1]+.25*a[2:]
    return a
def pinta(C,A,l):
    pos=A['pos']; iy,ix=A['iy'].astype(int),A['ix'].astype(int); W0,H0=1330,1400; janela=(ix>=2048)&(ix<2048+W0)&(iy<H0); face=np.load('baixo.npz')['face'][A['t']]; k=np.where(face&janela)[0]; x,y=ix[k]-2048,iy[k]
    MEIO,OZ=-.0002,1.7026; a=np.polyfit(x,(pos[k,0]-MEIO)*1000,1); b=np.polyfit(y,(pos[k,2]-OZ)*1000,1); U,V=np.meshgrid(np.polyval(a,np.arange(W0)),np.polyval(b,np.arange(H0))); PX=1/a[0]
    def img(v): M=np.zeros((H0,W0)+v.shape[1:],np.float32); M[y,x]=v[k]; return M
    tem=img(np.ones(len(ix),np.float32)); fl=ix.max()*0
    def enche(M,s):       # valor com máscara, sem puxar o preto de fora
        q=borra(tem,s); return borra(M*(tem if M.ndim==2 else tem[...,None]),s)/np.maximum(q if M.ndim==2 else q[...,None],1e-3)
    esp=np.clip(np.round((-np.polyval(a,np.arange(W0))-a[1])/a[0]).astype(int),0,W0-1)
    def sim(M,f=.5): t=tem[:,esp]*tem; return np.where(t>0,M*(1-f)+M[:,esp]*f,np.where(tem>0,M,M[:,esp]))
    cor=img(A['cor'].astype(np.float32)/255); L=cor@np.array((.3,.59,.11),np.float32); S=(cor.max(2)-cor.min(2))/(cor.max(2)+.02); r10,r40,r160=(img(A[n]) for n in('r10','r40','r160')); au=np.abs(U)
    P=np.zeros((H0,W0,3),np.float32); PELE=np.array((212,142,88))/255; P[:]=PELE
    def cor_(m,c): nonlocal P; P=P*(1-m[...,None])+np.array(c,np.float32)/255*m[...,None]
    def risco(pts,c,aa=.10,dois=True):
        """traço de pincel: pontos (u, v, meia grossura) em mm"""
        q=curva(pts); m=np.zeros_like(U)
        for X in ((U,-U) if dois else (U,)):
            d=np.full(U.shape,99.,np.float32); cx=(X>q[:,0].min()-3)&(X<q[:,0].max()+3)&(V>q[:,1].min()-3)&(V<q[:,1].max()+3); xu,xv=X[cx],V[cx]; e=np.full(len(xu),99.)
            for p,r in zip(q[:-1],q[1:]): g=r-p; t=np.clip(((xu-p[0])*g[0]+(xv-p[1])*g[1])/(g[0]**2+g[1]**2+1e-9),0,1); e=np.minimum(e,np.hypot(xu-p[0]-t*g[0],xv-p[1]-t*g[1])-(p[2]+t*g[2]))
            d[cx]=e; m=np.maximum(m,ss(aa,-aa,d))
        cor_(m,c)
    # volumes grandes, recortados
    f=sim(enche(r40+.25*np.clip(r160,-3,3),3.)); g=sim(enche(r10,2.5))
    orb=ss(-1.0,-1.2,f+3*ss(22,36,au)+3*ss(-12,-24,V)+3*ss(12,24,V)); cor_(orb*.75,(178,102,64))
    lado=ss(-.6,-.8,f+3*ss(20,30,au)+3*ss(-22,-12,V)+3*ss(-46,-54,V)+3*ss(9,6,au)); cor_(lado*.55,(184,108,66))
    cor_(ss(1.5,1.62,sim(enche(r40,3.))-3*ss(5.5,11,au)-3*ss(-2,8,V)-3*ss(-40,-49,V))*.8,(228,164,110))                                  # dorso e ponta do nariz
    m=np.exp(-(((au-40)/11)**2+((V+24)/8)**2)); 0                                   # maçã
    # nariz
    F=(112,58,40); risco([(-12.6,-37,.2),(-15.6,-41,.45),(-15.9,-46.5,.6),(-13.4,-50.4,.3)],F); risco([(-10.6,-51.2,.35),(-7.6,-48.9,1.15),(-4.2,-50.4,.5)],(78,36,28)); risco([(-4.4,-51.2,.15),(-1.6,-53.6,.35),(0,-54,.4)],(150,84,54))
    risco([(-18.6,-43,.12),(-25,-51,.42),(-31.5,-58,.40),(-34.5,-63,.1)],(150,84,54)); risco([(-2.6,22,.1),(-3.2,16,.42),(-2.7,9.5,.1)],(158,90,58))
    # pálpebra de cima, bolsa e pés de galinha
    risco([(-51,3.4,.1),(-46,8.6,.4),(-36,11.6,.5),(-26,9.6,.42),(-20.5,5.2,.1)],(136,72,50)); risco([(-45,-11.2,.08),(-36,-13.8,.30),(-26,-12.4,.08)],(170,98,64)); risco([(-54.5,2.2,.35),(-59,4.8,.08)],(150,84,54)); risco([(-54.8,-1.4,.32),(-59.5,-2.6,.08)],(150,84,54))
    # sobrancelhas: a mancha da arte, média dos dois lados
    esc=enche(L,2.2); m=((esc<.36)&(V>9)&(V<np.interp(au,(45,50,55,60),(26,23.5,20,15.5)))&(au>7)&(au<62)).astype(np.float32); m=borra(sim(m),3.2); lim=lambda c:ss(.5-c,.5+c,m); zona=(V>8)&(V<37)&(au<61); s=lim(.09)*zona; cor_(s,(44,28,24)); fio=sim(enche(L,.9)-enche(L,5.),0.); cor_(s*ss(.02,.05,fio)*.8,(84,56,44)); cor_(s*ss(-.03,-.06,fio)*.8,(24,14,15))
    # barba e bigode
    pelo=((L<.36)|((S<.42)&(L<.72))).astype(np.float32)*(V<-24); dens=sim(enche(pelo,7.)); fino=enche(L,1.0); alto=fino-enche(L,6.); boca=np.hypot(U/27,(V+77.5)/6.5)
    q=dens-1.1*alto*ss(.15,.35,dens); q=np.maximum(q,.75*ss(1.25,.75,np.hypot((au-50)/9,(V+79)/15))); s=ss(.44,.54,q)*(V<np.where(au>58,-26,-38)); s=s*np.where((V<-52)&(au<24),ss(1.0,1.08,boca),1.)
    s=np.maximum(s,ss(.40,.5,dens)*(V<-84)*(au<9)); rot=np.isin(img(A['H'].argmax(1).astype(np.float32)),(13,)); cor_(s,(52,41,39))
    gris=sim(enche(np.clip((L-.30)*(V<-90),0,1),26.)); cor_(s*ss(.015,.035,alto+gris*.12)*.95,(92,78,73)); gg=ss(.05,.075,alto+gris*.35-.012-.05*ss(46,60,au))*s; cor_(gg,(108,95,89)); cor_(gg*ss(-82,-96,V),(152,140,133)); cor_(s*ss(-.045,-.075,alto),(27,20,21))
    bor=ss(.30,.40,q)*(1-s)*(V<-40)*(au<62)*ss(1.05,1.2,boca); cor_(bor*.55,(158,98,68))                                                                  # a sombra da raiz do pelo
    P2=C.copy(); P2[k]=P[y,x]; ck=l[k]
    # o cabelo que cai na testa e nas têmporas continua o da cabeça; costeleta também
    cab=(ck==13)&(V[y,x]>-27); P2[k[cab]]=C[k[cab]]; cha=(ck==11)|(ck==12); P2[k[cha]]=C[k[cha]]
    # barba fora da ilha da face: mesmas três tintas
    r=np.where((~face)&(l==13)&(pos[:,2]<1.672)&(pos[:,2]>1.55)&(pos[:,1]<.0))[0]; Image.fromarray((np.clip(P[::-1],0,1)*255).astype(np.uint8)).save('rosto_prova.png'); return P2
