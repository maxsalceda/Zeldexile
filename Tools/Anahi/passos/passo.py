import sys; from base import *
FPS=60
# O jogo toca o andar dela a 1,3 m/s com a passada 13% mais longa e o ritmo 22% mais rápido que a gravação (Gait.Quicker 0,62): aqui é igual, ou a troca para o andar apareceria.
R=1.22; LONGE=1.13; ID=np.array([1,0,0,0.])
sm=lambda x:(lambda u:u*u*u*(u*(6*u-15)+10))(np.clip(x,0,1))
DW,PW,_=passa(za,ja); DI,PI,_=passa(zp,jp); LADO=('Left','Right')
comp=lambda P,l:(np.linalg.norm(P[l+'Leg']-P[l+'UpLeg'],axis=-1)+np.linalg.norm(P[l+'Foot']-P[l+'Leg'],axis=-1)).mean()
tl=RP['LeftUpLeg'];C1=np.linalg.norm(RP['LeftLeg']-tl);C2=np.linalg.norm(RP['LeftFoot']-RP['LeftLeg']);s=(C1+C2)/comp(PW,'Left')
loc=lambda D:{b:(qm(qi(D[PAI[b]]),D[b]) if PAI[b] in D else D[b]) for b in OSSOS}
LW,LI=loc(DW),loc(DI)
def yaw(v): a=np.arctan2(v[0],-v[1]); return ax([0,0,1],a),a          # frente = -y
def plano(D,b,mid,f=None):
    """Sola reta: tira do pé o ângulo do salto do original, medido no meio do apoio."""
    d=qm(D[b],qi(RQ[b])); q=d[mid]; Y=f if f is not None else yaw(qv(q,(RP[b.replace('Foot','ToeBase')] if 'Foot' in b else TP[b])-RP[b]))[0]
    return qm(qm(d,qi(q)),Y),Y
MID={'Left':18,'Right':0}; FW={};TW={};YI={}
for l in LADO: FW[l],y=plano(DW,l+'Foot',MID[l]); TW[l],_=plano(DW,l+'ToeBase',MID[l],y)
for l in LADO:
    t=PI[l+'Toe_End'][0]-PI[l+'ToeBase'][0]; YI[l],a=yaw(t); print(l,'pé na pose parada virado %.0f graus'%np.degrees(a))
def amostra(X,p,n=36,ciclo=True):
    i=np.floor(p).astype(int); f=p-i
    a,b=(i%n,(i+1)%n) if ciclo else (i%len(X),(i+1)%len(X)); return X[a],X[b],f
qa=lambda X,p,**k:sl(*amostra(X,p,**k))
def pa(X,p):
    c=np.floor(p/36)[:,None]*(X[36]-X[0]); a=np.floor(p%36).astype(int); f=(p%36-a)[:,None]; return X[a]*(1-f)+X[a+1]*f+c
bola={l:PW[l+'ToeBase']*s for l in LADO}; hipW=PW['Hips']*s; hipI=PI['Hips']*s
for l in LADO: bola[l]=bola[l]+[0,-.055,RP[l+'ToeBase'][2]-PW[l+'ToeBase'][MID[l],2]*s]
for l in LADO: bola[l][:,1]*=LONGE
hipW[:,1]*=LONGE
bI={l:np.array([*(PI[l+'ToeBase'][0]*s+qv(YI[l],[0,-.06,0]))[:2],RP[l+'ToeBase'][2]]) for l in LADO}
reta=lambda p:(hipW[36]-hipW[0])*(np.asarray(p)/36)[:,None]*[1,1,0]          # o avanço que o jogo tira do clipe
def tornozelo(l,b,qf): return b-qv(qf,RP[l+'ToeBase']-RP[l+'Foot'])
# altura do quadril: a perna de apoio dobra tanto quanto no original
def ajusta(hip,Lhip,torn,ratio,l):
    j=qv(qm(Lhip,qi(RQ['Hips'])),RP[l+'UpLeg']-RP['Hips']); a=hip+j; h=np.linalg.norm((a-torn)[:2]); return np.sqrt(max((ratio*(C1+C2))**2-h*h,0))+torn[2]-a[2]
rat=lambda P,l:np.linalg.norm(P[l+'UpLeg']-P[l+'Foot'],axis=-1)/comp(P,l)
dz=np.mean([ajusta(hipW[f],LW['Hips'][f],tornozelo(l,bola[l][f],qm(FW[l][f],ID)),min(rat(PW,l)[f]+.022,.997),l) for l,fs in(('Left',range(14,24)),('Right',(0,1,2,3,4,33,34,35))) for f in fs]); hipW[:,2]+=dz
di=ajusta(hipI[0],LI['Hips'][0],tornozelo('Left',bI['Left'],YI['Left']),min(rat(PI,'Left')[0]+.006,.997),'Left'); hipI[:,2]+=di
print('escala %.3f quadril desce andar %.1f parada %.1f cm; joelho apoio parada %.3f'%(s,dz*100,di*100,rat(PI,'Left')[0]))
APOIO={'Left':(10.5,27.2),'Right':(29.2,44.2)}
def seq(tipo,N=2,t_go=1.3,fim=2.6,ult='Left'):
    """Arranca com o pé direito (D) ou o esquerdo (E), anda e para. ult: o último pé a pousar; o outro fecha ao lado dele."""
    fecha='Right' if ult=='Left' else 'Left'
    r=30*R; ap,ba=('Left','Right') if tipo=='D' else ('Right','Left'); ps=18.3 if tipo=='D' else 36.3
    pe=(54.3 if ult=='Left' else 73.)+36*N; Ts=.62; Dp=19. if tipo=='D' else 30.; Te=2*Dp/r
    Tm=(pe-ps-r*Ts/2-Dp)/r; te=t_go+Ts+Tm+Te; n=int((te+fim)*FPS); t=np.arange(n)/FPS
    taxa=lambda x:r*np.clip(sm((x-t_go)/Ts)*(1-sm((x-t_go-Ts-Tm)/Te)),0,1); x=np.linspace(0,t[-1],n*8); c=np.concatenate([[0],np.cumsum((taxa(x[1:])+taxa(x[:-1]))/2*np.diff(x))]); ph=ps+np.interp(t,x,c); pe=ph[-1]
    quando=lambda p:np.interp(p,ps+c+np.arange(len(c))*1e-9,x)
    # apoios: (t pousa, t sobe, posição, giro)
    base=lambda l,k:pa(bola[l],np.array([MID[l]+36.*k+(36 if l=='Right' else 0)]))[0]
    pl=[]; k=0
    for k in range(-1,N+3):
        for l in LADO:
            a,b=APOIO[l]; a+=36*k;b+=36*k
            if b>ps and a<pe-.5: pl.append([l,a,b,base(l,k)])
    pl.sort(key=lambda q:q[1]); assert pl[0][0]==ap and pl[-1][0]==ult,(pl[0],pl[-1])
    off=bI[ap]-pl[0][3]; dl=[np.zeros(3) for _ in pl]
    dl[1]=np.array([0.,.09,0]) if tipo=='D' else np.array([.055,.09,0]); dl[2]=np.array([0,.03,0.]) if tipo=='D' else np.array([.03,.03,0])
    if tipo=='D': dl[-1]=dl[-1]+[0,.10,0]
    else: dl[-1]=dl[-1]+[0,.13,0]; dl[-2]=dl[-2]+[0,.06,0]
    ofs=[]; 
    for q,d in zip(pl,dl): off=off+d; ofs.append(off.copy()); q[3]=q[3]+off; q.append(off.copy())
    pl[0][3]=bI[ap]; oB=pl[-1][3]-bI[ult]; oB[2]=0; tL=quando(pl[-1][1])
    tj={}; peq={}; dedo={}; apoio={}
    for l in LADO:
        ps_=[(quando(a) if a>ps else -9,quando(b) if b<pe-1 else 99,p,o,0) for (m,a,b,p,o) in pl if m==l]
        if l==ap: ps_[0]=(-9,ps_[0][1],ps_[0][2],ps_[0][3],0)
        else: ps_.insert(0,(-9,t_go-.03,bI[l],None,1))
        if l==fecha: ps_.append((te+.02,99,bI[l]+oB,None,2))
        else: ps_[-1]=(ps_[-1][0],99,*ps_[-1][2:])
        xy=np.zeros((n,3)); w=np.zeros(n); at=np.zeros(n,bool); src=pa(bola[l],ph)
        for i,(a,b,p,o,e) in enumerate(ps_):
            m=(t>=a)&(t<=b); xy[m]=p; at|=m; 
            if i+1<len(ps_):
                a2,_,p2,_,e2=ps_[i+1]; m=(t>b)&(t<a2); u=(t[m]-b)/(a2-b); g=lambda T:pa(bola[l],np.array([np.interp(T,t,ph)]))[0]
                o1,o2=p-g(b),p2-g(a2); z0=p[2]
                q=src[m]+o1+(o2-o1)*sm(u)[:,None]; zc=src[m][:,2]-z0
                if e==1: zc=zc*sm(u/.45)+.022*np.sin(np.pi*u)**2
                if e2==2: zc=zc*(1-sm((u-.35)/.65))+.012*np.sin(np.pi*u)**2
                zc=zc*(1-sm((u-.8)/.2)); q[:,2]=z0+np.maximum(zc,0); xy[m]=q
        # peso entre o pé da pose parada (0) e o do andar (1)
        i0=ps_[0]; 
        if l==ba: w=sm((t-i0[1])/((ps_[1][0]-i0[1])*.75))
        else: w=sm((t-t_go+.22)/(.62 if tipo=='E' else .5))
        w2=sm((t-tL-(.12 if l=='Left' else -.04))/(.45 if l=='Left' else .75)) if l==ult else sm((t-ps_[-2][1]-.04)/(te+.02-ps_[-2][1]-.04))
        qf=sl(sl(np.broadcast_to(YI[l],(n,4)),qa(FW[l],ph),w),np.broadcast_to(YI[l],(n,4)),w2); qt=sl(sl(np.broadcast_to(YI[l],(n,4)),qa(TW[l],ph),w),np.broadcast_to(YI[l],(n,4)),w2)
        # calcanhar e ponta nunca passam do chão
        calc=RP[l+'Foot']*[1,1,0]+[0,.046,0]-RP[l+'ToeBase']; h=xy[:,2]+qv(qf,calc)[:,2]; xy[:,2]+=np.maximum(-h,0)
        ponta=(TP[l+'ToeBase']-RP[l+'ToeBase'])*[1,1,0]+[0,0,-RP[l+'ToeBase'][2]]; tj[l]=xy; peq[l]=qf; dedo[l]=qt; apoio[l]=at
    # pesos do corpo
    def mola(alvo,f,z):
        o=2*np.pi*f; y=np.zeros(n); v=0.; y[0]=alvo[0]
        for i in range(1,n):
            for _ in range(4): v+=(o*o*(alvo[i]-y[i-1] if _==0 else alvo[i]-y[i])-2*z*o*v)/(FPS*4); y[i]=(y[i-1] if _==0 else y[i])+v/(FPS*4)
        return y
    e=.12 if tipo=='E' else 0.
    ent=lambda a,d:sm((t-t_go-a)/d); wx=ent(-.38-e,.62+e); wy=ent(-.12,.62)
    grupo=lambda b:'cab' if b in('Neck','Head','HeadTop_End') else 'tr' if b.startswith('Spine') else 'br' if ('Arm' in b or 'Shoulder' in b) else 'ma' if 'Hand' in b else 'x'
    E1={'x':ent(-.18-e,.72),'tr':ent(-.10,.75),'cab':ent(-.42-e,.62),'br':ent(-.02,.78),'ma':ent(.05,.8)}
    f0=tL; E2={'x':mola(sm((t-f0-.10)/.70),2.2,.8),'tr':mola(sm((t-f0-.18)/.70),1.9,.72),'cab':mola(sm((t-f0-.22)/.80),1.9,.8),'br':mola(sm((t-f0-.18)/.72),1.6,.62),'ma':mola(sm((t-f0-.25)/.72),1.6,.65)}
    hp=mola(sm((t-f0-.05)/(te-f0+.12)),2.4,.72)
    ti=t*30; L={}
    for b in OSSOS:
        g=grupo(b); I=qa(LI[b],ti,ciclo=False); L[b]=sl(sl(I,qa(LW[b],ph),E1[g]),I,E2[g])
    # quadril
    oh=np.zeros((n,3)); oh[:]=ofs[0]
    for i in range(1,len(pl)):
        a=quando(pl[i][1]); oh+=(ofs[i]-ofs[i-1])*sm((t-a+.16)/.34)[:,None]
    oh[:,2]=0; hw=pa(hipW,ph)+oh; i=np.floor(ti).astype(int)%153; f=(ti%1)[:,None]; hi=hipI[i]*(1-f)+hipI[i+1]*f
    ws=np.stack([wx,wy,wy],1); h=hi+(hw-hi)*ws; h=h+(hi+oB-h)*hp[:,None]
    h[:,2]-=.007*np.exp(-((t-t_go+.02)/.16)**2)+.006*np.exp(-((t-te+.12)/.17)**2)
    G,P=fk(L,h)
    # joelho nunca estica até travar: o quadril cede antes
    falta=np.zeros(n)
    for l in LADO:
        a=tornozelo(l,tj[l],peq[l]); d=P[l+'UpLeg']-a; hz=np.linalg.norm(d[:,:2],axis=1); mx=np.sqrt(np.maximum((.9985*(C1+C2))**2-hz**2,0)); falta=np.maximum(falta,d[:,2]-mx)
    k=9; pad=np.pad(falta,k,'edge'); falta=np.array([pad[i:i+2*k+1].max() for i in range(n)]); g=np.exp(-np.linspace(-2,2,2*k+1)**2); falta=np.convolve(np.pad(falta,k,'edge'),g/g.sum(),'valid'); h[:,2]-=falta; G,P=fk(L,h)
    for l in LADO:
        A_=P[l+'UpLeg']; B_=tornozelo(l,tj[l],peq[l]); d=B_-A_; D_=np.linalg.norm(d,axis=1,keepdims=True); D_=np.minimum(D_,(C1+C2)*.9995); u=nz(d); po=P[l+'Leg']-A_; po=nz(po-(po*u).sum(1,keepdims=True)*u)
        # a rótula aponta entre o quadril e o pé
        pf=nz(qv(peq[l],[0,-1.,0])*[1,1,0])+nz(qv(qm(G['Hips'],qi(RQ['Hips'])),[0,-1.,0])*[1,1,0]); pf=nz(pf-(pf*u).sum(1,keepdims=True)*u); po=nz(po*.25+pf*.75)
        x_=(C1*C1-C2*C2+D_**2)/(2*D_); y_=np.sqrt(np.maximum(C1*C1-x_**2,0)); J=A_+u*x_+po*y_
        def mira(pos,dirb,polo):
            fr=lambda a,b:(lambda z,x:np.stack([x,np.cross(z,x),z],-1))(nz(a),nz(b-(b*nz(a)).sum(-1,keepdims=True)*nz(a)))
            Rm=np.array([deM(m) for m in fr(pos,polo)]); r0=deM(fr(dirb[None],np.array([[0,-1.,0]]))[0]); return qm(Rm,qi(r0))
        G[l+'UpLeg']=qm(mira(J-A_,RP[l+'Leg']-RP[l+'UpLeg'],po),RQ[l+'UpLeg']); G[l+'Leg']=qm(mira(B_-J,RP[l+'Foot']-RP[l+'Leg'],po),RQ[l+'Leg'])
        G[l+'Foot']=qm(peq[l],RQ[l+'Foot']); G[l+'ToeBase']=qm(dedo[l],RQ[l+'ToeBase']); 
        if l+'Toe_End' in G: G[l+'Toe_End']=qm(dedo[l],RQ[l+'Toe_End'])
    L2={b:(qm(qi(G[PAI[b]]),G[b]) if PAI[b] in G else G[b]) for b in OSSOS}; G,P=fk(L2,h)
    # a raiz: o quadril menos o lugar dele em cada clipe do jogo
    ow=pa(hipW,ph)-reta(ph); ow[:,2]=0; root=h-(hi+(ow-hi)*ws); root=np.where(np.arange(n)[:,None]>=0,h-((hi+(ow-hi)*ws)*(1-hp[:,None])+hi*hp[:,None]),0); root[:,2]=0
    return dict(t=t,h=h,psi=np.zeros(n),root=root,pousos=[quando(q[1]) for q in pl],L=L2,G=G,P=P,apoio=apoio,t_go=t_go,tL=tL,te=te,falta=falta,ph=ph,tj=tj)
def mede(S,nome):
    P,t=S['P'],S['t']; v=lambda b:np.linalg.norm(np.diff(P[b],axis=0),axis=1)*FPS
    print(f"\n{nome}: {t[-1]:.1f}s  sai {S['t_go']:.2f} pousa último {S['tL']:.2f} para {S['te']:.2f}; quadril cedeu {100*S['falta'].max():.1f}cm")
    for l in LADO:
        a=S['apoio'][l]; m=a[1:]&a[:-1]; print(' ',l,'pé apoiado escorrega %.2f cm/s'%(100*v(l+'ToeBase')[m].max()),'joelho %.0f..%.0f'%tuple(np.degrees(np.arccos(np.clip((nz(P[l+'Leg']-P[l+'UpLeg'])*nz(P[l+'Foot']-P[l+'Leg'])).sum(1),-1,1)))[[0,0]]*0+np.array([f(np.degrees(np.arccos(np.clip((nz(P[l+'Leg']-P[l+'UpLeg'])*nz(P[l+'Foot']-P[l+'Leg'])).sum(1),-1,1)))) for f in(np.min,np.max)])),'erro da perna %.2f mm'%(1000*np.abs(P[l+'ToeBase']-S['tj'][l]).max()))
    for b in('Hips','Head','LeftHand','RightHand','LeftFoot','RightFoot','LeftLeg','RightLeg'):
        a=np.linalg.norm(np.diff(P[b],2,axis=0),axis=1)*FPS**2; an=(t[1:-1]>S['t_go']+.9)&(t[1:-1]<S['tL']-.6); i=a.argmax(); print('   %-10s acel máx %.0f m/s² em %.2fs; no andar gravado %.0f'%(b,a[i],t[i+1],a[an].max() if an.any() else 0))
def folha(S,nome,k=14):
    from PIL import Image,ImageDraw
    a,b=S['t_go']-.35,S['te']+.7; ts=np.concatenate([np.linspace(S['t_go']-.35,S['t_go']+.85,k),np.linspace(S['tL']-.35,S['te']+.75,k)]); W_,H=130,190; im=Image.new('RGB',(W_*k,H*4),'white'); d=ImageDraw.Draw(im)
    for j,T in enumerate(ts):
        f=min(int(T*FPS),len(S['t'])-1); r,c=divmod(j,k); hp=S['P']['Hips'][f]
        for v,(e,g) in enumerate(((0,-1),(1,1))):
            X,Y=c*W_+W_/2,(r*2+v+1)*H-12; d.line((c*W_,Y,c*W_+W_,Y),fill=(190,190,190)); d.text((c*W_+3,(r*2+v)*H+2),'%.2f'%(T-(S['t_go'] if r==0 else S['te'])),fill=(0,0,0))
            for b_ in OSSOS:
                p=PAI[b_]
                if p not in S['P'] or 'Hand' in p: continue
                q0,q1=S['P'][p][f],S['P'][b_][f]; col=(215,60,50) if b_.startswith('Left') else (40,100,220) if b_.startswith('Right') else (30,30,30)
                d.line((X+g*(q0[e]-hp[e])*95,Y-q0[2]*95,X+g*(q1[e]-hp[e])*95,Y-q1[2]*95),fill=col,width=3)
    im.save(f'{W}/f_{nome}.png')
if __name__=='__main__':
    for tipo in 'DE':
        S=seq(tipo); mede(S,tipo); folha(S,tipo); np.savez(f'{W}/m_{tipo}.npz',t=S['t'],h=S['h'],B=np.array(OSSOS),G=np.stack([S['G'][b] for b in OSSOS],1),P=np.stack([S['P'][b] for b in OSSOS],1),info=np.array([S['t_go'],S['tL'],S['te']]))
