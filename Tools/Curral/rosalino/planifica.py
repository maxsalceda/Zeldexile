"""planificação própria: pedaços grandes por material, rosto de frente a 8 px/mm, encaixe por bitmap em 4096 x 2048 (roupa à esquerda; cabeça e mãos à direita)"""
import bpy,sys,math,numpy as np,time
S=sys.argv[-1]; MEIO,OZ=-.0002,1.7022; T0=time.time()
bpy.ops.wm.open_mainfile(filepath=S+'/malha.blend'); o=bpy.data.objects['boiadeiro']; me=o.data; bpy.context.view_layer.objects.active=o; o.select_set(True)
P=np.array([v.co[:] for v in me.vertices]); T=np.array([p.vertices[:] for p in me.polygons]); m=len(T); rot=np.empty(m,np.int32); me.attributes['rot'].data.foreach_get('value',rot); c=P[T].mean(1); n=np.cross(P[T[:,1]]-P[T[:,0]],P[T[:,2]]-P[T[:,0]]); area=np.linalg.norm(n,axis=1)/2; n/=np.linalg.norm(n,axis=1)[:,None]+1e-15
ar={}
for i,f in enumerate(T.tolist()):
    for a,b in ((f[0],f[1]),(f[1],f[2]),(f[2],f[0])): ar.setdefault((min(a,b),max(a,b)),[]).append(i)
pares=np.array([v[:2] for v in ar.values() if len(v)==2]); comp=np.array([np.linalg.norm(P[k[0]]-P[k[1]]) for k,v in ar.items() if len(v)==2])
viz=[[] for _ in range(m)]
for (i,j),L in zip(pares.tolist(),comp.tolist()): viz[i].append((j,L)); viz[j].append((i,L))
def cresce(i,ok):
    vis=np.zeros(m,bool); vis[i]=True; p=[i]
    while p:
        for j,_ in viz[p.pop()]:
            if ok[j] and not vis[j]: vis[j]=True; p.append(j)
    return vis
carne=np.isin(rot,(0,13)); pode=carne&(n[:,1]<-.30)&(np.abs(c[:,0])<.080)&(c[:,2]>1.535)&(c[:,2]<1.752)&(c[:,1]<-.012)
ini=np.where(pode&(np.abs(c[:,0])<.01)&(np.abs(c[:,2]-1.655)<.01))[0]; ini=ini[c[ini,1].argmin()]; face=cresce(ini,pode)
for _ in range(10):
    k=np.array([sum(face[j] for j,_ in v) for v in viz]); poe=~face&(k>=2)&(n[:,1]<-.12)&(np.abs(c[:,0])<.084)&(c[:,1]<-.005)&carne; tira=face&(k<=1)
    if not poe.any() and not tira.any(): break
    face=(face&~tira)|poe
face=cresce(ini,face)
# buraquinhos dentro da face entram nela
r=~face; vis=np.zeros(m,bool)
for i in np.where(r)[0]:
    if vis[i]: continue
    k=cresce(i,r&~vis); vis|=k
    if k.sum()<150 and np.abs(c[k,0]).max()<.075 and c[k,1].max()<.0 and c[k,2].min()>1.56 and c[k,2].max()<1.74: face|=k
# normais alisadas entre vizinhas do mesmo material
i,j=pares.T; mesmo=(rot[i]==rot[j])&(face[i]==face[j]); ns=n*area[:,None]
for _ in range(14):
    a=np.zeros_like(ns); 
    for k in range(3): a[:,k]=np.bincount(i[mesmo],ns[j[mesmo],k],m)+np.bincount(j[mesmo],ns[i[mesmo],k],m)
    ns=ns*.4+a*.2
ns/=np.linalg.norm(ns,axis=1)[:,None]+1e-15
# pedaços: cresce por semente até a normal virar mais que o cone
cone=math.cos(math.radians(72)); ch=np.full(m,-1); q=0; import heapq
ch[face]=0; q=1; grupo_ok=lambda a,b: rot[a]==rot[b]
ordem=np.argsort(-area)
for s in ordem:
    if ch[s]>=0: continue
    eixo=ns[s].copy(); ch[s]=q; h=[(0,s)]; soma=ns[s]*area[s]
    while h:
        _,f=heapq.heappop(h); soma=soma+ns[f]*area[f]; e=soma/np.linalg.norm(soma)
        for g,_ in viz[f]:
            if ch[g]<0 and rot[g]==rot[s] and ns[g]@e>cone and n[g]@e>-.1: ch[g]=q; heapq.heappush(h,(1-ns[g]@e,g))
    q+=1
def junta(minarea,vezes):
    global ch
    for _ in range(vezes):
        A=np.bincount(ch,area,ch.max()+1); ci,cj=ch[i],ch[j]; d=(ci!=cj)&mesmo; fr={}
        for a,b,L in zip(ci[d].tolist(),cj[d].tolist(),comp[d].tolist()): fr.setdefault(a,{}).setdefault(b,0); fr[a][b]+=L; fr.setdefault(b,{}).setdefault(a,0); fr[b][a]+=L
        pai=np.arange(len(A)); feito=set()
        for a in np.argsort(A):
            if A[a]==0 or A[a]>minarea or a==0 or a in feito or a not in fr: continue
            b=max(fr[a],key=fr[a].get)
            if b in feito or b==0: continue
            pai[a]=b; feito|={a,b}
        ch=pai[ch]
print('[uv] pedaços',q,round(time.time()-T0)); junta(4e-4,8); print('[uv] depois de juntar',len(np.unique(ch)),round(time.time()-T0))
# costuras e abertura
for e in me.edges: k=ar[(min(e.vertices),max(e.vertices))]; e.use_seam=len(k)!=2 or ch[k[0]]!=ch[k[1]]
while me.uv_layers: me.uv_layers.remove(me.uv_layers[0])
me.uv_layers.new(name='uv'); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.unwrap(method='ANGLE_BASED',fill_holes=True,margin=0); bpy.ops.object.mode_set(mode='OBJECT')
def leuv(): a=np.empty(m*6,np.float32); me.uv_layers[0].data.foreach_get('uv',a); return a.reshape(-1,3,2).astype(float)
u=leuv(); print('[uv] aberto',round(time.time()-T0))
PESO={0:1.2,1:.90,2:1.10,3:.82,4:.92,5:.5,6:1.35,7:2.2,8:1.15,9:1.15,10:1.5,11:.95,12:1.25,13:1.15,14:2.}
def area2(q): return np.abs(np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]))/2
def risca(tri,w,h):
    """conta quantas vezes cada célula é coberta"""
    M=np.zeros((h,w),np.int16)
    for a,b,d in tri:
        lo=np.floor(np.minimum(np.minimum(a,b),d)).astype(int); hi=np.ceil(np.maximum(np.maximum(a,b),d)).astype(int); X,Y=np.meshgrid(np.arange(max(lo[0],0),min(hi[0],w)),np.arange(max(lo[1],0),min(hi[1],h))); x,y=X+.5,Y+.5; D=(b[0]-a[0])*(d[1]-a[1])-(d[0]-a[0])*(b[1]-a[1])
        if abs(D)<1e-9: continue
        w1=((x-a[0])*(d[1]-a[1])-(d[0]-a[0])*(y-a[1]))/D; w2=((b[0]-a[0])*(y-a[1])-(x-a[0])*(b[1]-a[1]))/D; k=(w1>=0)&(w2>=0)&(w1+w2<=1); M[Y[k],X[k]]+=1
    return M
def normaliza(k):
    q=ch==k; a=area2(u[q]); e=math.sqrt(area[q].sum()/max(a.sum(),1e-15)); u[q]=(u[q]-u[q].reshape(-1,2).mean(0))*e
    d=a*e*e/np.maximum(area[q],1e-12); return q,np.percentile(d,2)**.5,np.percentile(d,98)**.5
def sobrepoe(q):
    t=u[q]*1000/1.0; t=t-t.reshape(-1,2).min(0); w,h=np.ceil(t.reshape(-1,2).max(0)).astype(int)+1; M=risca(t,w,h); return (M>1).sum()/max((M>0).sum(),1)
ruins=[]; 
for k in np.unique(ch):
    if k==0: continue
    q,lo,hi=normaliza(k); s=sobrepoe(q) if q.sum()>4 else 0
    if s>.02 or hi>2.2 or lo<.35: ruins.append((k,int(q.sum()),round(s,3),round(lo,2),round(hi,2)))
print('[uv] ruins',len(ruins),ruins[:12])
# os que se dobram: projeção por corte menor
if ruins:
    for k,*_ in ruins:
        qs=np.where(ch==k)[0]; vivo=set(qs.tolist())
        while vivo:
            s=max(vivo,key=lambda f:area[f]); ch[s]=ch.max()+1; k2=ch[s]; vivo.discard(s); pilha=[s]; e=ns[s]
            while pilha:
                for g,_ in viz[pilha.pop()]:
                    if g in vivo and ns[g]@e>.5 and n[g]@e>.05: ch[g]=k2; vivo.discard(g); pilha.append(g)
    novos=[k for k in np.unique(ch) if k>max(r[0] for r in ruins) or True]
    marca={r[0] for r in ruins}; 
    for e in me.edges: k=ar[(min(e.vertices),max(e.vertices))]; e.use_seam=len(k)!=2 or ch[k[0]]!=ch[k[1]]
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.unwrap(method='ANGLE_BASED',fill_holes=True,margin=0); bpy.ops.object.mode_set(mode='OBJECT'); u=leuv(); r2=[]
    for k in np.unique(ch):
        if k==0: continue
        q,lo,hi=normaliza(k); s=sobrepoe(q) if q.sum()>4 else 0
        if s>.02 or hi>2.5: r2.append((k,int(q.sum()),round(s,3),round(lo,2),round(hi,2)))
    print('[uv] ainda ruins',len(r2),r2[:10],'pedaços',len(np.unique(ch)))
    for k,*_ in r2:     # último recurso: vista de frente do próprio pedaço
        q=ch==k; e=(ns[q]*area[q,None]).sum(0); e/=np.linalg.norm(e); a=np.cross(e,[0,0,1]) if abs(e[2])<.9 else np.cross(e,[0,1,0]); a/=np.linalg.norm(a); b=np.cross(e,a); u[q]=np.stack([P[T[q]]@a,P[T[q]]@b],2); normaliza(k)
# escala por pedaço (px por mm relativo), em mm
u*=1000
for k in np.unique(ch):
    if k==0: continue
    q=ch==k; r=rot[q][0]; e=PESO[r]; ce=(c[q]*area[q,None]).sum(0)/area[q].sum(); f=(n[q]*area[q,None]).sum(0)/area[q].sum()
    if r==0: e*=1.35 if abs(ce[0])>.72 else 1.
    if r==11 and f[2]<-.3: e*=.8
    if r==4 and ce[2]<.05 and f[2]<-.6: e*=.5
    u[q]*=e
    t=u[q].reshape(-1,2); mel=None
    for g in np.linspace(0,np.pi/2,30,endpoint=False):
        R=np.array([[np.cos(g),-np.sin(g)],[np.sin(g),np.cos(g)]]); z=t@R.T; d=np.ptp(z,axis=0); 
        if mel is None or d.prod()<mel[0]: mel=(d.prod(),R)
    u[q]=u[q]@mel[1].T
F=np.stack([(P[T[face]][:,:,0]-MEIO)*1000,(P[T[face]][:,:,2]-OZ)*1000],2); ESCF=8.0; F=F*ESCF; F-=F.reshape(-1,2).min(0)-8; fw,fh=F.reshape(-1,2).max(0)+8; print('[uv] face px',fw,fh)
CEL=4
def encaixa(ids,W,H,ocup,esc,poe=False):
    """primeiro lugar livre, dos maiores para os menores; ocup em células"""
    oc=ocup.astype(np.float32).copy(); w,h=W//CEL,H//CEL; fw_=np.fft.rfft2; res={}
    for k in ids:
        t0=u[ch==k]*esc/CEL; mel=None
        for g in range(2):
            t=t0 if g==0 else np.stack([-t0[:,:,1],t0[:,:,0]],2); t=t-t.reshape(-1,2).min(0)+1.; bw,bh=(np.ceil(t.reshape(-1,2).max(0))+1).astype(int)
            if bw>w or bh>h: continue
            M=risca(t,bw,bh)>0
            for a,b,d in t:                     # triângulo fino também ocupa
                for z in (a,b,d,(a+b)/2,(b+d)/2,(a+d)/2): M[int(z[1]),int(z[0])]=True
            D=M.copy(); D[1:]|=M[:-1]; D[:-1]|=M[1:]; D[:,1:]|=D[:,:-1].copy(); D[:,:-1]|=D[:,1:].copy()
            s=(h+0,w+0); C=np.fft.irfft2(np.fft.rfft2(oc,s)*np.conj(np.fft.rfft2(D.astype(np.float32),s)),s)[:h-bh+1,:w-bw+1]; li=np.argwhere(C<.5)
            if not len(li): continue
            y,x=li[0]; nota=y*1.+bh*.5
            if mel is None or nota<mel[0]: mel=(nota,y,x,D,t,bh,bw,g)
        if mel is None: return None
        _,y,x,D,t,bh,bw,g=mel; oc[y:y+bh,x:x+bw]+=D; oc=np.minimum(oc,1); res[k]=(t+(x,y))*CEL
    return res
def melhor(ids,W,H,ocup):
    A=sum(area2(u[ch==k]).sum() for k in ids); livre=(W*H-ocup.sum()*CEL*CEL); e=math.sqrt(livre*.78/A)
    while True:
        r=encaixa(ids,W,H,ocup,e); print('[uv] tenta',len(ids),round(e,3),bool(r),round(time.time()-T0),flush=True)
        if r: return r,e
        e*=.965
ks=[k for k in np.unique(ch) if k!=0]; ks=sorted(ks,key=lambda k:-area2(u[ch==k]).sum()); mat={k:rot[ch==k][0] for k in ks}
esq=[k for k in ks if mat[k] in (1,2,3,4,5)]; dir_=[k for k in ks if mat[k] not in (1,2,3,4,5)]; out=np.zeros((m,3,2)); vazio=np.zeros((512,512),bool)
r,e1=melhor(esq,2048,2048,vazio)
for k,t in r.items(): out[ch==k]=t
oc=vazio.copy(); oc[:int(fh/CEL)+2,:int(fw/CEL)+2]=True; r,e2=melhor(dir_,2048,2048,oc)
for k,t in r.items(): out[ch==k]=t+(2048,0)
out[face]=F+(2048,0); print('[uv] escala esq dir',e1,e2)
dens=np.sqrt(area2(out)/(area*1e6)); print('[uv] px/mm face',np.median(dens[face]).round(2),{int(r):round(float(np.average(dens[(rot==r)&~face],weights=area[(rot==r)&~face])),2) for r in range(15) if ((rot==r)&~face).any()},'mãos',np.median(dens[(rot==0)&(np.abs(c[:,0])>.74)]).round(2),'ocupa',round(float(area2(out).sum()/(4096*2048)),3))
out/=(4096,2048); me.uv_layers[0].data.foreach_set('uv',out.astype(np.float32).ravel()); a=me.attributes.new('face','BOOLEAN','FACE'); a.data.foreach_set('value',face); bpy.ops.wm.save_as_mainfile(filepath=S+'/uv.blend'); np.savez(S+'/baixo.npz',P=P,T=T,rot=rot,face=face,uv=out,area=area,n=n,ch=ch)
