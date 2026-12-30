"""6. a malha do jogo: 46 mil triângulos, mais finos no rosto e nas mãos; dedos soltos, forro do colete recuado, cada triângulo com a peça dele"""
import bpy,bmesh,sys,os,math,numpy as np
from mathutils.kdtree import KDTree
S,ALVO=sys.argv[sys.argv.index('--')+1:]; ALVO=int(ALVO)
D=np.load(S+'/alto.npz'); V,F=D['V'].astype(float),D['F']; l=np.load(S+'/rot.npz')['l']; Rl=np.load(S+'/relevo.npz'); N=np.load(S+'/graf.npz')['N']; X10=Rl['X10'].astype(float)
F=F[(F[:,0]!=F[:,1])&(F[:,1]!=F[:,2])&(F[:,0]!=F[:,2])]
P=V.copy(); rosto=(np.isin(l,(0,13)))
for lab_,k in ((8,1.),(1,.55),(2,.8),(3,.6),(4,.6),(11,.6),(12,.5),(6,.7),(9,.4),(7,.2)): q=l==lab_; P[q]=V[q]*(1-k)+X10[q]*k
q=l==8; P[q]+=N[q]*.0007
# o cordão de pele que a geração deixou entre o cabelo e o nó do lenço: achatado contra o pescoço, some sem abrir furo
eixo=np.array(((.087,.006,1.583),(.082,.012,1.590),(.080,.017,1.596),(.080,.021,1.603),(.082,.023,1.611),(.079,.026,1.620),(.078,.028,1.628))); dc=np.full(len(P),9.)
for a_,b_ in zip(eixo[:-1],eixo[1:]): e_=b_-a_; t_=np.clip((P-a_)@e_/(e_@e_),0,1); dc=np.minimum(dc,np.linalg.norm(P-a_-t_[:,None]*e_,axis=1))
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1)); wc=sm(.0165,.0125,dc)*sm(1.583,1.590,P[:,2])*sm(1.631,1.623,P[:,2])*(P[:,0]>.0685); P[:,0]-=wc*(P[:,0]-.0685)*.94; print('[ros] cordão achatado',int((wc>.5).sum()))
np.save(S+'/altoP.npy',P); bpy.ops.wm.read_factory_settings(use_empty=True); s=bpy.context.scene
me=bpy.data.meshes.new('boiadeiro'); me.from_pydata(P.tolist(),[],F.tolist()); o=bpy.data.objects.new('boiadeiro',me); s.collection.objects.link(o); sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import dedos; dedos.separa(me)
def aplica(tipo,**k):
    bpy.context.view_layer.objects.active=o; o.select_set(True); m=o.modifiers.new('m',tipo); [setattr(m,a,b) for a,b in k.items()]; bpy.ops.object.modifier_apply(modifier='m')
def pts(): a=np.empty(len(me.vertices)*3,np.float32); o.data.vertices.foreach_get('co',a); return a.reshape(-1,3).astype(float)
kd=KDTree(len(V)); [kd.insert(p,i) for i,p in enumerate(P)]; kd.balance()
def grupo():
    W=pts(); L=np.array([l[kd.find(p)[1]] for p in W]); f=np.full(len(W),.12); x,y,z=W.T
    f[L==8]=.115; f[L==3]=.10; f[L==4]=.08; f[L==5]=.0; f[L==1]=.13; f[L==2]=.16; f[L==11]=.19; f[L==6]=.17; f[L==12]=.18; f[L==10]=.25; f[L==7]=.35; f[L==9]=.35; f[L==13]=.28; f[L==14]=.1
    mao=np.abs(x)>.72; f[mao]=.30; f[(np.abs(x)>.79)]=.40
    face=(z>1.515)&(z<1.75)&(np.abs(x)<.085)&(y<-.005)&np.isin(L,(0,13)); f[face]=.8; boca=face&(np.abs(x)<.045)&(z>1.565)&(z<1.70); f[boca]=1.; f[(L==0)&(np.abs(x)>.088)&(np.abs(x)<.125)&(z>1.6)]=.45
    f[(N_low(W)[:,2]<-.8)&(z<.02)]=0
    g=o.vertex_groups.get('fino') or o.vertex_groups.new(name='fino')
    for k in range(0,21): i=np.where(np.round(f*20)==k)[0].tolist(); i and g.add(i,k/20,'REPLACE')
    return L
def N_low(W): a=np.empty(len(o.data.vertices)*3,np.float32); o.data.vertices.foreach_get('normal',a); return a.reshape(-1,3)
grupo(); aplica('DECIMATE',ratio=180000/len(o.data.polygons),use_collapse_triangulate=True); print(len(o.data.polygons))
L=grupo(); aplica('DECIMATE',ratio=ALVO/len(o.data.polygons),use_collapse_triangulate=True,vertex_group='fino',invert_vertex_group=True,vertex_group_factor=3.0)
bm=bmesh.new(); bm.from_mesh(o.data); bmesh.ops.dissolve_degenerate(bm,edges=bm.edges,dist=1e-5); bmesh.ops.triangulate(bm,faces=bm.faces); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS'); bm.to_mesh(o.data); bm.free()
# o colete tem forro: a parede de dentro recua 4 mm, para não atravessar a de fora quando o tronco dobra
W=pts(); L=np.array([l[kd.find(p)[1]] for p in W]); n_=N_low(W).astype(float); ra=np.stack([W[:,0]/.2,(W[:,1]-.03)/.13,np.zeros(len(W))],1); ra/=np.linalg.norm(ra,axis=1)[:,None]+1e-9
q=np.isin(L,(1,2))&((n_*ra).sum(1)<-.35)&(W[:,2]>1.09)&(W[:,2]<1.36)&(np.abs(W[:,0])<.24)&((np.abs(W[:,0])>.11)|(W[:,1]>.05)); W[q]-=ra[q]*.004; o.data.vertices.foreach_set('co',W.ravel()); o.data.update(); print('[ros] forro recuado',int(q.sum()))
o.data.polygons.foreach_set('use_smooth',np.ones(len(o.data.polygons),bool)); W=pts(); L=np.array([l[kd.find(p)[1]] for p in W]); tri=np.array([p.vertices[:] for p in o.data.polygons]); c=W[tri].mean(1); lf=L[tri]; lf=np.where(lf[:,1]==lf[:,2],lf[:,1],lf[:,0])
nomes='pele camisa colete jeans bota sola cinto metal corda lenco contas chapeu fita cabelo botao'.split(); print('[ros] triângulos',len(tri),{n:int((lf==i).sum()) for i,n in enumerate(nomes)},'mãos',int((np.abs(c[:,0])>.74).sum()),'rosto',int(((c[:,2]>1.52)&(c[:,2]<1.75)&(np.abs(c[:,0])<.09)&(c[:,1]<0)).sum()))
at=o.data.attributes.new('rot','INT','FACE'); at.data.foreach_set('value',lf.astype(np.int32)); bpy.ops.wm.save_as_mainfile(filepath=S+'/malha.blend')
