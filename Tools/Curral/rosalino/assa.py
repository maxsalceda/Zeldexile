"""para cada ponto da textura nova, o ponto da escultura do dono: rótulo, cor, relevo, normal, posição; e a luz do céu (AO) no Cycles"""
import bpy,sys,numpy as np,time
from mathutils.bvhtree import BVHTree
S=sys.argv[-1]; T0=time.time(); W,H=4096,2048
D=np.load(S+'/alto.npz'); V,F,UV=D['V'].astype(float),D['F'],D['uv']; R=np.load(S+'/rot.npz'); l=R['l']; Hh=np.load(S+'/H.npy'); Rl=np.load(S+'/relevo.npz'); G=np.load(S+'/graf.npz'); N=G['N']; tex=np.load(S+'/tex8k.npy',mmap_mode='r'); tex=np.asarray(tex)
B=np.load(S+'/baixo.npz'); P,T,uv,rot,n=B['P'],B['T'],B['uv'],B['rot'],B['n']
bm=BVHTree.FromPolygons(np.load(S+'/altoP.npy').tolist(),F.tolist()); print('[assa] árvore',round(time.time()-T0)); AP=np.load(S+'/altoP.npy')
# normal de sombreamento do modelo leve
nv=np.zeros_like(P); fn=np.cross(P[T[:,1]]-P[T[:,0]],P[T[:,2]]-P[T[:,0]]); [np.add.at(nv,T[:,k],fn) for k in range(3)]; nv/=np.linalg.norm(nv,axis=1)[:,None]+1e-15
tri=np.full((H,W),-1,np.int32); bar=np.zeros((H,W,3),np.float32); fora=np.full((H,W),9.,np.float32)
q=uv*(W,H)-.5
for k in range(len(T)):
    a,b,c=q[k]; lo=np.floor(np.minimum(np.minimum(a,b),c)).astype(int)-2; hi=np.ceil(np.maximum(np.maximum(a,b),c)).astype(int)+2; lo=np.maximum(lo,0); hi=np.minimum(hi,(W-1,H-1)); X,Y=np.meshgrid(np.arange(lo[0],hi[0]+1),np.arange(lo[1],hi[1]+1)); d=(b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1])
    if abs(d)<1e-9: continue
    w1=((X-a[0])*(c[1]-a[1])-(c[0]-a[0])*(Y-a[1]))/d; w2=((b[0]-a[0])*(Y-a[1])-(X-a[0])*(b[1]-a[1]))/d; w0=1-w1-w2; m=np.minimum(np.minimum(w0,w1),w2); al=2*0.5*abs(d); L=max(np.linalg.norm(a-b),np.linalg.norm(b-c),np.linalg.norm(a-c)); dist=np.where(m>=0,0,-m*al/L)      # distância aproximada em px
    s=(slice(lo[1],hi[1]+1),slice(lo[0],hi[0]+1)); me=(dist<1.8)&(dist<fora[s]); fora[s]=np.where(me,dist,fora[s]); tri[s]=np.where(me,k,tri[s]); bar[s]=np.where(me[...,None],np.stack([w0,w1,w2],2),bar[s])
iy,ix=np.where(tri>=0); t=tri[iy,ix]; w=np.clip(bar[iy,ix],0,1); w/=w.sum(1)[:,None]; pos=(P[T[t]]*w[...,None]).sum(1); nn=(nv[T[t]]*w[...,None]).sum(1); print('[assa] pontos',len(t),round(time.time()-T0),flush=True)
K=np.empty(len(t),np.int32); loc=np.empty((len(t),3)); f=bm.find_nearest; rc=bm.ray_cast; er=0
from mathutils import Vector
nh=np.cross(V[F[:,1]]-V[F[:,0]],V[F[:,2]]-V[F[:,0]]); nh/=np.linalg.norm(nh,axis=1)[:,None]+1e-15; nl=n[t]; rt=rot[t]; ll=l[F]; lfa=np.where(ll[:,1]==ll[:,2],ll[:,1],ll[:,0])
for i,p in enumerate(pos.tolist()):
    co,no,k,d=f(p); ruim=nh[k]@nn[i]<.1 or (lfa[k]!=rt[i] and d>.0015)
    if ruim:                      # o mais perto é o avesso ou outra peça: procura entre os vizinhos um que combine
        er+=1; mel=None
        for co2,no2,k2,d2 in bm.find_nearest_range(p,max(d*2,.006)):
            nota=d2+(.006 if nh[k2]@nn[i]<.1 else 0)+(.003 if lfa[k2]!=rt[i] else 0)
            if mel is None or nota<mel[0]: mel=(nota,co2,k2)
        if mel: co,k=mel[1],mel[2]
    K[i]=k; loc[i]=co
    if i%1000000==0: print('[assa]',i,er,round(time.time()-T0),flush=True)
A=AP[F[K]]; e0,e1=A[:,1]-A[:,0],A[:,2]-A[:,0]; e2=loc-A[:,0]; d00,d01,d11,d20,d21=(e0*e0).sum(1),(e0*e1).sum(1),(e1*e1).sum(1),(e2*e0).sum(1),(e2*e1).sum(1); den=d00*d11-d01*d01+1e-20; v=(d11*d20-d01*d21)/den; w_=(d00*d21-d01*d20)/den; wb=np.clip(np.stack([1-v-w_,v,w_],1),0,1); wb/=wb.sum(1)[:,None]
def inter(a): a=a[F[K]]; return (a*(wb if a.ndim==2 else wb[...,None])).sum(1)
uvh=UV.reshape(-1,3,2)[K]; uh=(uvh*wb[...,None]).sum(1); n8=tex.shape[0]; X,Y=uh[:,0]*n8-.5,uh[:,1]*n8-.5; x0=np.clip(X.astype(int),0,n8-2); y0=np.clip(Y.astype(int),0,n8-2); fx,fy=np.clip(X-x0,0,1)[:,None],np.clip(Y-y0,0,1)[:,None]; cor=(tex[y0,x0]*(1-fx)+tex[y0,x0+1]*fx)*(1-fy)+(tex[y0+1,x0]*(1-fx)+tex[y0+1,x0+1]*fx)*fy
np.savez(S+'/assado.npz',iy=iy.astype(np.int16),ix=ix.astype(np.int16),t=t,pos=pos.astype(np.float32),nn=nn.astype(np.float32),nh=inter(N).astype(np.float32),loc=inter(V).astype(np.float32),H=inter(Hh).astype(np.float16),cor=cor.astype(np.uint8),ka=inter(G['ka']).astype(np.float32),**{k:inter(Rl[k]).astype(np.float32) for k in ('r3','r10','r40','r160','r480')},conta=R['conta'][F[K]][np.arange(len(K)),wb.argmax(1)],esf=inter(R['esf'].astype(float)).astype(np.float32) if R['esf'].ndim==1 and len(R['esf'])==len(V) else 0,rot=rt,fora=fora[iy,ix])
print('[assa] trocados',er,round(time.time()-T0))
# AO
bpy.ops.wm.open_mainfile(filepath=S+'/uv.blend'); o=bpy.data.objects['boiadeiro']; s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=96; s.cycles.device='CPU'; s.world=bpy.data.worlds.new('w'); s.world.light_settings.distance=.12; im=bpy.data.images.new('ao',W,H,float_buffer=True); m=bpy.data.materials.new('m'); m.use_nodes=True; tn=m.node_tree.nodes.new('ShaderNodeTexImage'); tn.image=im; m.node_tree.nodes.active=tn; o.data.materials.clear(); o.data.materials.append(m); bpy.context.view_layer.objects.active=o; o.select_set(True); s.render.bake.margin=3; bpy.ops.object.bake(type='AO'); a=np.empty(W*H*4,np.float32); im.pixels.foreach_get(a); np.save(S+'/ao.npy',a.reshape(H,W,4)[...,0]); print('[assa] ao',round(time.time()-T0))
