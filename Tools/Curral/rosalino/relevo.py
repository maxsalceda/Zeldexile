"""atributos de escultura por ponto do modelo do dono: relevo fino, médio e largo (mm acima da pele alisada), para pintar dobra e vinco"""
import numpy as np, time
T=time.time(); D=np.load('alto.npz'); V=D['V'].astype(np.float32); n=len(V); G=np.load('graf.npz'); N,E,L=G['N'],G['E'],G['L']; a,b=E.T; w=(1/np.maximum(L,3e-4)); S=np.bincount(a,w,n)+np.bincount(b,w,n)
def volta(X): return np.stack([(np.bincount(a,w*X[b,k],n)+np.bincount(b,w*X[a,k],n))/S for k in range(X.shape[1])],1)
X=V.astype(float); d={}; ant=None
for i in range(1,481):
    X=X+.6*(volta(X)-X)
    if i in (3,10,40,160,480): d[i]=((V-X)*N).sum(1)*1000; print(i,np.percentile(d[i],[1,10,50,90,99]).round(2),round(time.time()-T)); 
    if i==10: X10=X.copy()
np.savez('relevo.npz',r3=d[3],r10=d[10],r40=d[40],r160=d[160],r480=d[480],X10=X10.astype(np.float32))
