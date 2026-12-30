"""4. a peça de cada ponto (pele, camisa, colete...), sem ilhas nem derrames. Mudou uma zona: apague R3.npy"""
import numpy as np, time
T=time.time(); D=np.load('alto.npz'); V,F,C=D['V'].astype(float),D['F'],D['C'].astype(float); n=len(V); x,y,z=V.T; G=np.load('graf.npz'); N,E,ka=G['N'],G['E'],G['ka']; a,b=E.T
from rotula_base import *
ZN=np.load('zona.npz'); Z={k:ZN[k] for k in ZN}; Lb=lab(C); ax=np.abs(x); r=lambda *c: np.logical_and.reduce(c)
cen=np.load('cen.npy'); bot=cen[(np.abs(cen[:,0])<.012)&(cen[:,2]>1.215)]; con=cen[(np.abs(cen[:,0])<.09)&~((np.abs(cen[:,0])<.012)&(cen[:,2]>1.215))]
# esfera ajustada a cada conta
fit=[]
for c in con[:,:3]:
    for _ in range(4):
        d=V-c; e=np.linalg.norm(d,axis=1); k=(e<.0150)&((d*N).sum(1)>.90*e)&(e>.005); A=np.concatenate([2*V[k],np.ones((k.sum(),1))],1); s=np.linalg.lstsq(A,(V[k]**2).sum(1),rcond=None)[0]; R=np.sqrt(max(s[3]+(s[:3]**2).sum(),0)); 
        if .008<R<.0145 and np.linalg.norm(s[:3]-c)<.006: c=s[:3]
    fit.append((*c,np.clip(R,.0095,.0118)))
fit=np.array(fit); print('raios',np.percentile(fit[:,3],[0,25,50,75,100]).round(4))
conta=np.full(n,-1); best=np.full(n,9.)
for i,c in enumerate(fit): d=V-c[:3]; e=np.linalg.norm(d,axis=1)/c[3]; k=(e<1.42)&((d*N).sum(1)>.30*e*c[3])&(e<best); conta[k]=i; best[k]=e[k]
CC=np.array([(12,92,50),(186,22,26),(250,246,238)]); tipo=[]
for i in range(len(fit)): k=(conta==i)&(N[:,1]<-.3); m=np.array([((Lb[k]-lab(c.astype(float)))**2).sum(1) for c in CC]).argmin(0); tipo.append(np.bincount(m,minlength=3).argmax())
o=np.argsort(-fit[:,2]); print([(round(fit[i,0],3),'GRW'[tipo[i]]) for i in o if fit[i,0]<0],[(round(fit[i,0],3),'GRW'[tipo[i]]) for i in o if fit[i,0]>0])
tras=y>.06; Z['cabelo']=Z['cabelo']&~(tras&(z>1.682)); Z['fita']=r(z>1.735,ax<.17)|r(tras,z>1.682,ax<.17); Z['lenco']=Z['lenco']&~((y>.0)&(ax>.095)&(x<.095))&~((y>.080)&(x>.095))&~((y>.02)&(x>.165))&~((y>.03)&(z<1.557)&(x>.09)); Z['colete']=Z['colete']|r(z>1.5,z<1.60,ax<.30,ax>.085)&~((x<-.10))&~((x>.10)&(z>1.592))
Z['camisa']=Z['camisa']&(z>1.122); Z['jeans']=r(z>.43,z<1.14); Z['cinto']=r(z>1.035,z<1.112,ax<.32)|r(z>.96,z<1.12,x>.12,x<.32,y<.16)
Z['colete']=Z['colete']&~((ax<.078)&(y<0)); Z['fita']=Z['fita']&(np.hypot(x/.118,(y-.010)/.143)<1)
peito=r(y<-.02,ax<.062*np.clip((z-1.395)/.07,0,1)+.002,z>1.395,z<1.52); Z['pele']|=peito
# as linhas claras de costura não votam
U=np.full((n,len(NOMES)),np.inf)
for k,i in K.items():
    q=Z[k]
    if q.any(): U[q,i]=np.min([((Lb[q]-lab(np.array(p,float)))**2*np.array((.5,1,1))).sum(1) for p in P[k]],0)
nada=~np.isfinite(U).any(1); print('sem zona',nada.sum(), V[nada].min(0) if nada.any() else '')
U=U/(2*14.**2); m=U.min(1,keepdims=True); m[~np.isfinite(m)]=0; Q=np.exp(-np.minimum(U-m,30)); Q/=Q.sum(1,keepdims=True)+1e-30
w=np.exp(-np.clip(-ka-30,0,None)/80.)+1e-4; S=np.bincount(a,w,n)+np.bincount(b,w,n)+1e-9
# perto de um vinco a tinta vale pouco: quem decide é o miolo de cada peça
vin=np.zeros(n); np.maximum.at(vin,a,np.clip((-ka-120)/200,0,1)); np.maximum.at(vin,b,np.clip((-ka-120)/200,0,1))
for _ in range(5): q=vin.copy(); np.maximum.at(q,a,vin[b]*.85); np.maximum.at(q,b,vin[a]*.85); vin=q
lam=(.06*(1-vin)+.005); lam[peito]=.08; lam=lam[:,None]; R=Q.copy()
import os
if os.path.exists("R3.npy"): R=np.load("R3.npy")
else:
    for _ in range(150): X=np.stack([(np.bincount(a,w*R[b,k],n)+np.bincount(b,w*R[a,k],n))/S for k in range(R.shape[1])],1); R=lam*Q+(1-lam)*X
    np.save("R3.npy",R.astype(np.float32))
l=R.argmax(1); l0=l.copy()
def comps(l):
    c=np.arange(n); k=l[a]==l[b]; A,B=a[k],b[k]
    while True:
        m=np.minimum(c[A],c[B]); q=c.copy(); np.minimum.at(q,A,m); np.minimum.at(q,B,m); q=q[q]; q=q[q]
        if (q==c).all(): return c
        c=q
for volta in range(4):
    c=comps(l); u,i,ct=np.unique(c,return_inverse=True,return_counts=True); peq=ct[i]<(1500 if volta<3 else 600)
    k=(l[a]!=l[b]); viz=np.zeros((len(u),len(NOMES))); np.add.at(viz,(i[a[k]],l[b[k]]),1); np.add.at(viz,(i[b[k]],l[a[k]]),1)
    novo=viz.argmax(1); ta=peq.copy()
    # os rebites dos passadores são metal
    reb=(l==K['corda'])&(novo[i]==K['cinto'])&peq; 
    if volta==0: rebites=reb; print('rebites',reb.sum(), np.unique(i[reb],return_counts=True))
    l=np.where(ta,novo[i],l)
l[(l==K['camisa'])&(z<1.133)]=K['jeans']; l[peito&(l0==K['pele'])]=K['pele']; l[rebites]=K['metal']; 
def maioria(l,voltas):
    H=np.eye(15,dtype=np.float32)[l]
    for _ in range(voltas): H=.4*H+.6*np.stack([(np.bincount(a,H[b,k],n)+np.bincount(b,H[a,k],n))/gr for k in range(15)],1)
    return H
gr=np.maximum(np.bincount(a,minlength=n)+np.bincount(b,minlength=n),1); fixo=(l==K['metal']); H=maioria(l,8); l=np.where(fixo,l,H.argmax(1)); l[conta>=0]=K['contas']
NOMES2=NOMES+['botao']
q=(np.abs(x-.008)<.004)&(np.abs(z-1.153)<.004)&(y<0); p=V[q][V[q][:,1].argmin()]+(0,.0115,0); bot=np.concatenate([bot[:,:3],p[None]])
for c in bot:
    d=V-c; e=np.linalg.norm(d,axis=1); q=(e<.03)&(np.hypot(d[:,0],d[:,2])<.0125)&(d[:,1]<0); fr=y[q].min(); q&=(y<fr+.0045); l[q]=14
for k,i in K.items(): print(k,(l==i).sum(),end='; ')
np.save('H.npy',maioria(l,2)); np.savez('rot.npz',l=l,conta=conta,esf=fit,tipo=np.array(tipo),bot=bot); print(time.time()-T)
