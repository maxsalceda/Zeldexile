"""3. onde cada peça pode estar, e o centro de cada conta e botão"""
import numpy as np, time
T=time.time(); D=np.load('alto.npz'); V,F,C=D['V'].astype(float),D['F'],D['C'].astype(float); n=len(V); x,y,z=V.T; G=np.load('graf.npz'); N,E,ka=G['N'],G['E'],G['ka']; a,b=E.T
from rotula_base import *
Lb=lab(C); ax=np.abs(x); r=lambda *c: np.logical_and.reduce(c); rosto=r(z>1.52,z<1.742,ax<.092,y<-.02)
pesc=np.hypot(x,y-.03)
ZONA=dict(pele=(ax>.45)|r(z>1.54,z<1.745,ax<.128,y<.06)|r(z<=1.60,z>1.40,pesc<.088,ax<.085)|r(y<-.03,ax<.075,z>1.33,z<=1.54),
 camisa=r(z>1.10,z<1.60,ax<.66),colete=r(z>1.115,z<1.55,ax<.30),jeans=r(z>.43,z<1.15),bota=(z<.50),sola=z<.045,cinto=r(z>1.035,z<1.118,ax<.32)|r(z>.96,z<1.12,x>.12,x<.32),metal=r(z>1.0,z<1.16,ax<.09,y<-.05),
 corda=r(x>.06,z>.68,z<1.08,x<.35),lenco=r(z>1.27,z<1.62,ax<.24),contas=np.zeros(n,bool),chapeu=(z>1.60)&((ax>.125)|(z>1.725)|(y>.10)),fita=r(z>1.735,ax<.17),cabelo=r(z>1.47,z<1.80,ax<.175)&~r(z>1.605,z<1.72,ax<.085,y<-.055))
# contas: centro de cada esfera pelo voto das normais
q=np.where(r(ax<.125,z>1.17,z<1.475,y<-.02))[0]
melhor=None
for rr in np.arange(.0070,.0105,.0005):
    c=V[q]-rr*N[q]; k=np.round(c/.002).astype(int); u,i,ct=np.unique(k,axis=0,return_inverse=True,return_counts=True); s=np.sort(ct)[-60:].sum()
    if melhor is None or s>melhor[0]: melhor=(s,rr)
    print(round(rr*1000,1),s,end=' ')
rr=melhor[1]; c=V[q]-rr*N[q]; cen=[]
viv=np.ones(len(c),bool)
for _ in range(70):
    k=np.round(c[viv]/.003).astype(int); u,i,ct=np.unique(k,axis=0,return_inverse=True,return_counts=True); j=ct.argmax(); p=u[j]*.003
    if ct[j]<14: break
    for _ in range(4): m=np.linalg.norm(c[viv]-p,axis=1)<.0035; p=c[viv][m].mean(0)
    cen.append((*p,ct[j])); viv&=np.linalg.norm(c-p,axis=1)>rr*1.0
cen=np.array(cen); print('\nraio',rr,'centros',len(cen)); print(cen[np.argsort(-cen[:,2])].round(4))
np.save('cen.npy',cen); np.savez('zona.npz',**ZONA)
