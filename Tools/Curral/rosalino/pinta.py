"""pintura do Rosalino em tinta chapada: cor limpa por peça, sombra e luz recortadas pelas dobras da escultura, costuras e vincos da arte do dono"""
import sys,os,numpy as np,time
sys.path.insert(0,os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../Moradores')); from mor_face import borra
from PIL import Image
T0=time.time(); W,H=4096,2048; A=np.load('assado.npz'); iy,ix=A['iy'].astype(int),A['ix'].astype(int); ao=np.load('ao.npy')
G={k:A[k] for k in ('r3','r10','r40','r160','r480','ka','rot','conta','pos','nh','nn')}; Hq=A['H'].astype(np.float32); cor=A['cor'].astype(np.float32)/255; tipo=np.load('rot.npz')['tipo']
def img(v,fill=0.): M=np.full((H,W)+v.shape[1:],fill,np.float32); M[iy,ix]=v; return M
def le(M): return M[iy,ix]
def ss(a,b,x): t=np.clip((x-a)/(b-a),0,1); return t*t*(3-2*t)
def mix(C,c,m): m=np.asarray(m,np.float32)[:,None]; return C*(1-m)+np.array(c,np.float32)/255*m
tem=img(np.ones(len(iy),np.float32)); l=Hq.argmax(1); rot=G['rot']
# na borda da ilha o rótulo do triângulo manda: sem lasca da peça vizinha
def bl(v,s):
    a=img(v.astype(np.float32)); q=borra(tem,s); return le(borra(a,s)/np.maximum(q,1e-4))
AO=le(ao); AO=bl(AO,1.6); r3,r10,r40,r160=G['r3'],G['r10'],G['r40'],G['r160']; r3s=r3
lum=cor@np.array((.3,.59,.11),np.float32); sat=cor.max(1)-cor.min(1); l1=bl(lum,.8); alto=l1-bl(lum,7.); claro=alto; print('campos',round(time.time()-T0))
N=dict(pele=0,camisa=1,colete=2,jeans=3,bota=4,sola=5,cinto=6,metal=7,corda=8,lenco=9,contas=10,chapeu=11,fita=12,cabelo=13,botao=14)
def voto(q,P,ch=(0,1,2,9),mm=.0015,sg=2.6):
    """borda entre pescoço, lenço, gola e colete decidida em volta do ponto, em 3D: o triângulo que cruza a dobra fazia dentes"""
    lo=np.array((-.27,-.17,1.30)); hi=np.array((.27,.22,1.60)); t=np.where(((P>lo)&(P<hi)).all(1))[0]; u=(P[t]-lo)/mm; n=np.ceil((hi-lo)/mm).astype(int)+2; b=np.floor(u).astype(int); f=(u-b).astype(np.float32); g=np.exp(-.5*(np.arange(-7,8)/sg)**2); g/=g.sum(); r=[]
    vz=b[:,0]*n[1]*n[2]+b[:,1]*n[2]+b[:,2]; m=int(n.prod()); cont=np.bincount(vz,minlength=m)
    for c in ch:
        A=(np.bincount(vz,q[t,c],m)/np.maximum(cont,1)).astype(np.float32).reshape(n)
        for ax in range(3):
            B=np.zeros_like(A)
            for d,w in zip(range(-7,8),g): B+=np.roll(A,d,ax)*np.float32(w)
            A=B
        e=np.zeros(len(t),np.float32)
        for dx in (0,1):
            for dy in (0,1):
                for dz in (0,1): e+=A[b[:,0]+dx,b[:,1]+dy,b[:,2]+dz]*np.abs(1-dx-f[:,0])*np.abs(1-dy-f[:,1])*np.abs(1-dz-f[:,2])
        r.append(e)
    r=np.stack(r,1); tot=q[t][:,ch].sum(1); q=q.copy(); q[t[:,None],np.array(ch)[None]]=r/(r.sum(1)[:,None]+1e-9)*tot[:,None]; return q
C=np.zeros((len(iy),3),np.float32); X_,Y_,Z_=G['pos'].T
def pesponto(a,b,x,larga=.33):
    """linha de costura da arte: clara e fina; mancha larga (corda, camisa que vazou na pintura) não é costura"""
    m=ss(a,b,x); return m*(1-ss(larga,larga+.12,bl(m,5.)))
def folha(base,sombra,fundo,luz,ks=(-.45,-1.3),kl=1.6,ao1=.52,ao2=.30,larg=.16,peso=.35):
    """tecido e couro: três tons com beirada nítida; a dobra vem do relevo médio somado ao largo"""
    f=r40+peso*np.clip(r160,-3,3)*.45; X=np.tile(np.array(base,np.float32)/255,(len(iy),1)); X=mix(X,luz,ss(kl-larg,kl+larg,f)*ss(.5,.6,AO)); X=mix(X,sombra,np.maximum(ss(ks[0]+larg,ks[0]-larg,f),ss(ao1+.03,ao1-.03,AO))); return mix(X,fundo,np.maximum(ss(ks[1]+larg,ks[1]-larg,f),ss(ao2+.03,ao2-.03,AO)))
def vinco(X,c,a=-.30,b=-.42,f=None): return mix(X,c,ss(a,b,r10 if f is None else f))
camada={}
X=folha((246,228,200),(222,192,166),(180,142,124),(255,243,222),ks=(-.75,-1.7),kl=2.0); X=vinco(X,(150,108,92),-.62,-.72); camada['camisa']=mix(X,(120,84,72),ss(-.13,-.19,alto)*ss(-.1,-.25,r3+0*r3))
X=folha((122,66,28),(92,46,20),(62,30,16),(150,88,42),ks=(-.75,-1.5),kl=1.9); X=vinco(X,(54,26,14),-.46,-.56); camada['colete']=mix(X,(226,184,128),ss(.075,.105,alto)*ss(.2,.17,sat))
camada['colete']=mix(X,(226,184,128),pesponto(.055,.085,alto-(sat-.33)*.12,.45))
X=folha((52,68,116),(36,48,90),(24,32,64),(66,85,136),ks=(-.6,-1.45),kl=2.25); X=vinco(X,(20,26,54),-.46,-.58); camada['jeans']=mix(X,(196,158,96),pesponto(.045,.07,alto,.36)*ss(1.112,1.105,Z_)*(1-ss(.18,.4,bl(((cor[:,0]>cor[:,2]*1.25)&(lum>.25)).astype(np.float32),9.))))
X=folha((138,78,34),(104,56,24),(68,34,16),(168,104,52),ks=(-.45,-1.1),kl=2.2); X=vinco(X,(58,28,14),-.40,-.52); camada['bota']=mix(X,(224,182,124),pesponto(.055,.085,alto-(sat-.33)*.12,.45))
camada['sola']=folha((92,72,58),(66,50,42),(42,32,28),(112,90,74),ks=(-.4,-1.))
X=folha((96,48,22),(68,32,16),(42,20,12),(124,70,34),ks=(-.6,-1.4),kl=2.0); X=vinco(X,(38,18,10),-.42,-.54); camada['cinto']=mix(X,(206,164,108),pesponto(.075,.105,alto-(sat-.3)*.12,.4)*ss(1.045,1.03,Z_))
q=l1; X=np.tile(np.array((172,122,50),np.float32)/255,(len(iy),1)); X=mix(X,(104,64,24),ss(.34,.29,q)); X=mix(X,(58,34,16),ss(.20,.16,q)); X=mix(X,(214,168,84),ss(.50,.55,q)); camada['metal']=mix(X,(250,226,160),ss(.72,.78,q))
X=folha((206,158,98),(172,120,68),(118,76,42),(232,190,132),ks=(.10,-.9),kl=1.75,ao1=.42,ao2=.24); X=mix(X,(150,100,56),ss(.02,-.10,r10-.12*r40)); camada['corda']=mix(X,(98,62,36),ss(-.18,-.30,r10))
X=folha((190,28,32),(144,16,28),(98,10,24),(222,58,50),ks=(-.6,-1.35),kl=2.2); camada['lenco']=vinco(X,(84,8,20),-.52,-.64)
nz=G['nh']@(np.array((-.35,-.62,.70))/1.0); t=np.where(G['conta']>=0,tipo[np.clip(G['conta'],0,33)],0); X=np.zeros_like(C); print('tipos',np.unique(tipo))
for k,(b,s,h) in {2:((248,240,226),(206,190,178),(255,252,244)),0:((30,122,66),(16,82,50),(92,178,112)),1:((196,34,34),(140,18,30),(236,96,80))}.items():
    q=t==k; Y=np.tile(np.array(b,np.float32)/255,(len(iy),1)); Y=mix(Y,s,np.maximum(ss(-.08,-.18,nz),ss(.45,.38,AO))); Y=mix(Y,h,ss(.86,.90,nz)); X[q]=Y[q]
camada['contas']=mix(X,(60,34,30),ss(.17,.10,AO))
X=folha((178,106,50),(142,78,36),(100,52,24),(206,136,74),ks=(-.95,-2.2),kl=1.9,ao1=.46,ao2=.2); X=vinco(X,(88,44,20),-.55,-.68); camada['chapeu']=mix(X,(238,200,146),ss(.055,.085,alto-(sat-.42)*.12)*ss(1.42,1.5,np.hypot(X_/.121,(Y_-.01)/.143)))
X=folha((62,46,40),(40,28,26),(22,16,16),(96,76,64),ks=(.05,-.6),kl=1.35,ao1=.4,ao2=.2); camada['fita']=mix(X,(16,11,12),ss(-.22,-.36,r10))
f=r10*1.2+.35*r40; X=np.tile(np.array((50,42,42),np.float32)/255,(len(iy),1)); X=mix(X,(30,24,27),ss(.1,-.05,f)); X=mix(X,(16,12,15),np.maximum(ss(-.65,-.8,f),ss(.22,.16,AO))); X=mix(X,(86,76,76),ss(.95,1.08,f)); camada['cabelo']=mix(X,(140,128,126),ss(.10,.14,alto)*ss(.5,.7,f))
X=folha((226,196,150),(186,150,108),(130,94,68),(250,232,200),ks=(1.,.0),kl=2.3); camada['botao']=X
PELE=(212,142,88); X=np.tile(np.array(PELE,np.float32)/255,(len(iy),1)); f=r40+.25*np.clip(r160,-3,3); X=mix(X,(226,160,106),ss(2.2,2.5,f)*(np.abs(X_)>.7)*.5); X=mix(X,(184,108,66),np.maximum(ss(-.55,-.8,f),ss(.40,.34,AO))); X=mix(X,(140,74,48),np.maximum(ss(-.62,-.74,r10),ss(.2,.14,AO))); camada['pele']=X
# sem lascas: dentro da ilha de uma peça só entram as vizinhas de verdade
q=Hq.copy(); q[np.arange(len(q)),rot]+=.02; q=np.stack([bl(q[:,k],.7 if k in (7,10,12,14) else 1.9) if q[:,k].max()>.05 else q[:,k] for k in range(15)],1); q=voto(q,np.stack([X_,Y_,Z_],1)); q[(Z_<1.589)&(Y_>.03)&(np.abs(X_)<.07),13]=0; o=np.argsort(q,1)[:,::-1]; a,b=o[:,0],o[:,1]; d=q[np.arange(len(q)),a]-q[np.arange(len(q)),b]
cs=np.stack([camada[k] for k in N],0); nuca=(a==11)&(Y_>.045)&(Z_<1.722)&(np.hypot(X_/.121,(Y_-.01)/.143)<1.); a=np.where(nuca,13,a); a=np.where((X_>.060)&(X_<.0745)&(Y_>-.006)&(Y_<.042)&(Z_>1.588)&(Z_<1.624),0,a); a=np.where((a==0)&(np.abs(X_)>.040)&(np.abs(X_)<.068)&(Z_>1.602)&(Z_<1.632)&(Y_<-.022),13,a); Ca=cs[a,np.arange(len(a))]; Cb=cs[b,np.arange(len(a))]; w=(.5+.5*np.clip(d/.10,0,1))[:,None]; C=Ca*w+Cb*(1-w)
# risco fino onde uma peça encosta na outra
par=np.isin(a,(1,2,3,6,9,0,8,11,13))&(d<.16)&(q[np.arange(len(q)),b]>.25)&(a!=b); C=np.where(par[:,None],C*.72,C)
np.save('corpo_cor.npy',C.astype(np.float32)); np.save('final_l.npy',a.astype(np.int8)); print('corpo',round(time.time()-T0))
import importlib; 
try: import rosto; importlib.reload(rosto); C=rosto.pinta(C,A,a)
except ImportError as e: print('sem rosto',e)
M=np.zeros((H,W,3),np.float32); M[iy,ix]=C; te=tem>0
for _ in range(12):   # sangra a cor para fora das ilhas
    s=np.zeros_like(M); n=np.zeros((H,W),np.float32)
    for dy,dx in ((0,1),(0,-1),(1,0),(-1,0)): r=np.roll(te,(dy,dx),(0,1)); s+=np.roll(M,(dy,dx),(0,1))*r[...,None]; n+=r
    k=~te&(n>0); M[k]=s[k]/n[k][:,None]; te=te|k
M[~te]=np.array((120,80,50))/255
Image.fromarray((np.clip(M,0,1)*255+.5).astype(np.uint8)[::-1]).save('boiadeiro_cor.png'); print('salvo',round(time.time()-T0))
