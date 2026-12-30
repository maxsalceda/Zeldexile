"""2. o grafo da escultura (normais, arestas, curvatura) e a primeira ideia de que peça é cada ponto"""
import numpy as np, time
T=time.time(); D=np.load('alto.npz'); V,F,C=D['V'].astype(float),D['F'],D['C'].astype(float); n=len(V); x,y,z=V.T
f=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); N=np.zeros_like(V); [np.add.at(N,F[:,k],f) for k in range(3)]; N/=np.linalg.norm(N,axis=1)[:,None]+1e-15
E=np.unique(np.sort(np.concatenate([F[:,[0,1]],F[:,[1,2]],F[:,[2,0]]]),1),axis=0); E=E[E[:,0]!=E[:,1]]; a,b=E.T; d=V[a]-V[b]; L=np.linalg.norm(d,axis=1)+1e-9; ka=((N[a]-N[b])*d).sum(1)/L**2     # >0 convexo, <0 concavo (1/m)
np.savez('graf.npz',N=N,E=E,ka=ka,L=L); print('curv',np.percentile(ka,[1,5,25,50,75,95,99]).round(), 'aresta mm',np.percentile(L,[5,50,95])*1000)
def lab(c):
    c=c/255.; l=np.where(c>.04045,((c+.055)/1.055)**2.4,c/12.92)@np.array([[.4124,.3576,.1805],[.2126,.7152,.0722],[.0193,.1192,.9505]]).T/np.array([.95047,1,1.08883]); g=np.where(l>.008856,np.cbrt(l),7.787*l+16/116); return np.stack([116*g[...,1]-16,500*(g[...,0]-g[...,1]),200*(g[...,1]-g[...,2])],-1)
Lb=lab(C); NOMES=['pele','camisa','colete','jeans','bota','sola','cinto','metal','corda','lenco','contas','chapeu','fita','cabelo']; K={k:i for i,k in enumerate(NOMES)}
P=dict(pele=[(207,139,80),(202,128,75),(215,145,92),(150,95,55)],camisa=[(252,234,208),(249,226,192),(225,205,175)],colete=[(100,47,12),(75,36,10),(130,75,35)],jeans=[(24,30,70),(20,24,60),(60,70,110)],bota=[(100,48,14),(80,38,12),(130,75,35)],sola=[(98,77,63),(120,100,85)],cinto=[(90,44,16),(70,32,10),(112,62,26)],metal=[(160,125,60),(200,165,90),(110,80,30)],corda=[(200,145,80),(176,123,68),(140,95,50)],lenco=[(178,20,20),(140,12,14)],contas=[(10,95,50),(190,20,25),(255,255,255)],chapeu=[(150,84,38),(133,77,43),(180,105,50)],fita=[(45,36,34),(70,60,55)],cabelo=[(40,40,44),(25,25,28),(70,70,74)])
ax=np.abs(x); r=lambda *c: np.logical_and.reduce(c)
# corda: tudo o que fica fora da perna espelhada
ZONA=dict(pele=(ax>.60)|(z>1.30),camisa=r(z>1.10,z<1.62,ax<.66),colete=r(z>1.10,z<1.55,ax<.30),jeans=r(z>.43,z<1.15),bota=(z<.50),sola=z<.06,cinto=r(z>.97,z<1.15,ax<.32),metal=r(z>1.0,z<1.16)&(((ax<.09)&(y<-.05))|(x>.15)),corda=r(x>.06,z>.68,z<1.08,x<.35),lenco=r(z>1.27,z<1.62,ax<.24),contas=r(z>1.15,z<1.47,ax<.12,y<.0),chapeu=z>1.62,fita=z>1.70,cabelo=r(z>1.47,z<1.80))
U=np.full((n,len(NOMES)),np.inf)
for k,i in K.items():
    q=ZONA[k]; U[q,i]=np.min([((Lb[q]-lab(np.array(p,float)))**2*np.array((.5,1,1))).sum(1) for p in P[k]],0)
U=U/(2*14.**2); m=U.min(1,keepdims=True); m[~np.isfinite(m)]=0; Q=np.exp(-np.minimum(U-m,30)); Q/=Q.sum(1,keepdims=True)+1e-30
np.savez('unario.npz',Q=Q.astype(np.float32)); 
w=np.exp(-np.clip(-ka-40,0,None)/120.); S=np.maximum(np.bincount(a,w,n)+np.bincount(b,w,n),1e-9)
def espalha(Q,voltas,lam):
    R=Q.copy()
    for _ in range(voltas):
        X=np.stack([(np.bincount(a,w*R[b,k],n)+np.bincount(b,w*R[a,k],n))/S for k in range(R.shape[1])],1); R=lam*Q+(1-lam)*X
    return R
R=espalha(Q,60,.05); l=R.argmax(1)
for k,i in K.items(): print(k,(l==i).sum(),end='; ')
np.savez('rot.npz',l=l,R=R.astype(np.float32),nomes=NOMES); print(time.time()-T)
