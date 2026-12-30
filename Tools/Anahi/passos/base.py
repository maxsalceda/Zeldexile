# Quaternions (w,x,y,z) e transferência dos clipes do Mixamo para o corpo da Anahí.
import numpy as np, json, os
W=os.environ['PASSOS']          # pasta de trabalho (refaz.sh a cria)
def qm(a,b):
    a,b=np.broadcast_arrays(a,b); w,x,y,z=np.moveaxis(a,-1,0); W_,X,Y,Z=np.moveaxis(b,-1,0)
    return np.stack([w*W_-x*X-y*Y-z*Z,w*X+x*W_+y*Z-z*Y,w*Y-x*Z+y*W_+z*X,w*Z+x*Y-y*X+z*W_],-1)
def qi(a): return a*np.array([1,-1,-1,-1.])
def qv(q,v):
    v=np.asarray(v,float); u=q[...,1:]; t=2*np.cross(u,v); return v+q[...,:1]*t+np.cross(u,t)
def nz(a): return a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-12)
def ax(e,ang): e=nz(np.asarray(e,float)); return np.concatenate([[np.cos(ang/2)],np.sin(ang/2)*e])
def entre(a,b):
    a,b=nz(a),nz(b); return nz(np.concatenate([(1+(a*b).sum(-1,keepdims=True)),np.cross(a,b)],-1))
def sl(a,b,t):
    d=(a*b).sum(-1,keepdims=True); b=np.where(d<0,-b,b); d=np.clip(np.abs(d),0,1); o=np.arccos(d); s=np.sin(o); t=np.asarray(t,float)
    if t.ndim: t=t[...,None]
    m=s<1e-5; s=np.where(m,1,s); return nz(np.where(m,a+(b-a)*t,(np.sin((1-t)*o)*a+np.sin(t*o)*b)/s))
def deM(m):
    from math import sqrt
    w=sqrt(max(0,1+m[0][0]+m[1][1]+m[2][2]))/2; x=sqrt(max(0,1+m[0][0]-m[1][1]-m[2][2]))/2; y=sqrt(max(0,1-m[0][0]+m[1][1]-m[2][2]))/2; z=sqrt(max(0,1-m[0][0]-m[1][1]+m[2][2]))/2
    return nz(np.array([w,np.copysign(x,m[2][1]-m[1][2]),np.copysign(y,m[0][2]-m[2][0]),np.copysign(z,m[1][0]-m[0][1])]))
A=np.load(W+'/alvo.npz'); AB=list(A['B']); 
def rep_json(c):
    G={}
    for b in json.load(open(f'{W}/clipes/anahi_{c}_repouso.json'))['bones']:
        x,y,z,w=b['rot']; q=nz(np.array([w,x,-y,-z])); p=np.array(b['pos'])*[-1,1,1]
        if b['parent'] in G: pq,pp=G[b['parent']]; q,p=qm(pq,q),pp+qv(pq,p)
        G[b['name']]=(q,p)
    X=ax([1,0,0],np.pi/2)
    return {k:(qm(X,q),qv(X,p)/100) for k,(q,p) in G.items()}
za=np.load(W+'/andar.npz'); zp=np.load(W+'/parada.npz'); ja,jp=rep_json('andar'),rep_json('parada'); NB=[str(b) for b in za['B']]
K=np.array([qm(qi(ja[b][0]),za['rq'][i]) for i,b in enumerate(NB)]); K*=np.sign((K*K[0]).sum(-1,keepdims=True)); 
if __name__=='__main__': print('K const',np.abs(K-K[0]).max(),K[0],'pos',max(np.abs(ja[b][1]-za['rest'][i]).max() for i,b in enumerate(NB)))
OSSOS=[b for b in AB if b in NB]                       # núcleo, na ordem pai antes de filho
PAI={b:str(A['par'][AB.index(b)]) for b in OSSOS}; RP={b:A['P'][AB.index(b)] for b in OSSOS}; RQ={b:A['Q'][AB.index(b)] for b in OSSOS}; TP={b:A['T'][AB.index(b)] for b in OSSOS}
F={'Shoulder':'Arm','Arm':'ForeArm','ForeArm':'Hand'}
def passa(z,J):
    """Rotação de mundo de cada osso do núcleo dela em cada quadro, e as posições do original."""
    B=[str(b) for b in z['B']]; D={}; P={b:z['P'][:,B.index(b)] for b in B}
    for b in OSSOS:
        rs=qm(J[b][0],K[0]); d=qm(z['Q'][:,B.index(b)],qi(rs)); q=np.array([1,0,0,0.])
        l=next((s for s in('Left','Right') if b.startswith(s)),None)
        if l:
            k=b[len(l):]
            if k in F: q=entre(RP[l+F[k]]-RP[b],J[l+F[k]][1]-J[b][1])
            elif k.startswith('Hand'):
                def fr(p): 
                    f=nz(p(l+'HandMiddle1')-p(l+'Hand')); s=p(l+'HandIndex1')-p(l+'HandPinky1'); n=nz(np.cross(f,s)); s=np.cross(n,f); return deM(np.stack([f,s,n],1))
                h=qm(fr(lambda n:J[n][1]),qi(fr(lambda n:RP[n]))); q=h
                if k!='Hand' and k[-1]!='4':
                    c=b[:-1]+str(int(b[-1])+1); q=qm(entre(qv(h,RP[c]-RP[b]),J[c][1]-J[b][1]),h)
        D[b]=qm(d,qm(q,RQ[b]))
    return D,P,{b:qm(z['Q'][:,B.index(b)],qi(qm(J[b][0],K[0]))) for b in B}
def fk(L,hip):
    """L: rotação local por osso; hip: posição do quadril. Devolve rotação e posição de mundo."""
    G,P={},{}
    for b in OSSOS:
        p=PAI[b]
        if p in G: G[b]=qm(G[p],L[b]); P[b]=P[p]+qv(qm(G[p],qi(RQ[p])),RP[b]-RP[p])
        else: G[b]=L[b]; P[b]=hip
    return G,P
