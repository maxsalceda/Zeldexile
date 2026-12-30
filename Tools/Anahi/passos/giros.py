# Viradas da Anahí: 90 e 180 graus saindo da parada, e 180 andando (giro nas pontas dos dois pés).
from passo import *
Rz=lambda a:np.stack([np.cos(np.asarray(a)/2),0*np.asarray(a),0*np.asarray(a),np.sin(np.asarray(a)/2)],-1)
r0=30*R
def suave(y,sig):
    k=int(3*sig*FPS)+1; g=np.exp(-.5*(np.arange(-k,k+1)/(sig*FPS))**2); return np.convolve(np.pad(y,k,'edge'),g/g.sum(),'valid')
def chave(t,T,V):   # curva sem passar do ponto
    T=np.array(T,float);V=np.array(V,float); y=np.full(len(t),V[0])
    for i in range(1,len(T)): y+=(V[i]-V[i-1])*sm((t-T[i-1])/(T[i]-T[i-1]))
    return y
rel=lambda l,ph:pa(bola[l],ph)-pa(hipW,ph)*[1,1,0]
def corpo(t,L,h,psi,lead,tj,peq,dedo):
    n=len(t); L=dict(L); L['Hips']=qm(Rz(psi),L['Hips'])
    if lead is not None:                     # olhar e ombros chegam antes do quadril
        for b,f in(('Spine',.14),('Spine1',.16),('Spine2',.20),('Neck',.20),('Head',.30)):
            G,_=fk(L,h); p=G[PAI[b]]; g=qm(Rz(lead*f),G[b]); L[b]=qm(qi(p),g)
    def alt(h):
        G,P=fk(L,h); fal=np.zeros(n)
        for l in LADO:
            a=tornozelo(l,tj[l],peq[l]); d=P[l+'UpLeg']-a; hz=np.linalg.norm(d[:,:2],axis=1); fal=np.maximum(fal,d[:,2]-np.sqrt(np.maximum((.9985*(C1+C2))**2-hz**2,0)))
        return fal
    fal=alt(h); k=9; pad=np.pad(fal,k,'edge'); fal=np.array([pad[i:i+2*k+1].max() for i in range(n)]); g=np.exp(-np.linspace(-2,2,2*k+1)**2); fal=np.convolve(np.pad(fal,k,'edge'),g/g.sum(),'valid'); h=h.copy(); h[:,2]-=fal; G,P=fk(L,h)
    for l in LADO:
        A_=P[l+'UpLeg']; B_=tornozelo(l,tj[l],peq[l]); d=B_-A_; D_=np.minimum(np.linalg.norm(d,axis=1,keepdims=True),(C1+C2)*.9995); u=nz(d); po=P[l+'Leg']-A_; po=nz(po-(po*u).sum(1,keepdims=True)*u)
        pf=nz(qv(peq[l],[0,-1.,0])*[1,1,0])+nz(qv(qm(G['Hips'],qi(RQ['Hips'])),[0,-1.,0])*[1,1,0]); pf=nz(pf-(pf*u).sum(1,keepdims=True)*u); po=nz(po*.25+pf*.75)
        x_=(C1*C1-C2*C2+D_**2)/(2*D_); y_=np.sqrt(np.maximum(C1*C1-x_**2,0)); J_=A_+u*x_+po*y_
        def mira(pos,dirb,polo):
            fr=lambda a,b:(lambda z,x:np.stack([x,np.cross(z,x),z],-1))(nz(a),nz(b-(b*nz(a)).sum(-1,keepdims=True)*nz(a)))
            return qm(np.array([deM(m) for m in fr(pos,polo)]),qi(deM(fr(dirb[None],np.array([[0,-1.,0]]))[0])))
        G[l+'UpLeg']=qm(mira(J_-A_,RP[l+'Leg']-RP[l+'UpLeg'],po),RQ[l+'UpLeg']); G[l+'Leg']=qm(mira(B_-J_,RP[l+'Foot']-RP[l+'Leg'],po),RQ[l+'Leg']); G[l+'Foot']=qm(peq[l],RQ[l+'Foot']); G[l+'ToeBase']=qm(dedo[l],RQ[l+'ToeBase'])
        if l+'Toe_End' in G: G[l+'Toe_End']=qm(dedo[l],RQ[l+'Toe_End'])
    L2={b:(qm(qi(G[PAI[b]]),G[b]) if PAI[b] in G else G[b]) for b in OSSOS}; G,P=fk(L2,h); return dict(t=t,h=h,L=L2,G=G,P=P,falta=fal,tj=tj,psi=psi)
def caminho(t,dpos,psi,ini,i0):
    """Anda pelo chão: soma o passo do quadril já virado para onde ela olha."""
    v=qv(Rz((psi[1:]+psi[:-1])/2),dpos)*[1,1,0]; p=np.concatenate([[np.zeros(3)],np.cumsum(v,0)]); return p-p[i0]+ini
DESV={}; JAN={}
def pes(t,ph,h,psi,ap,extra=None):
    """ap[l]: lista de (pousa, sobe, posição da bola, giro ao pousar, giro ao subir, janela do giro). Entre dois apoios o pé vai pelo lado do corpo dele."""
    n=len(t); tj,peq,dedo,no={}, {}, {}, {}
    for l in LADO:
        A=ap[l]; xy=np.zeros((n,3)); yaw=np.zeros(n); at=np.zeros(n,bool); mod=h*[1,1,0]+qv(Rz(psi),rel(l,ph)); z0=RP[l+'ToeBase'][2]
        for i,(a,b,p,y0,y1,jan) in enumerate(A):
            m=(t>=a)&(t<=b); xy[m]=p; at|=m; yaw[m]=(y0+(y1-y0)*sm((t[m]-jan[0])/(jan[1]-jan[0]))) if jan else y0
            if i+1<len(A):
                a2,p2,yy=A[i+1][0],A[i+1][2],A[i+1][3]; m=(t>b)&(t<a2); u=(t[m]-b)/(a2-b); g=lambda T:np.array([np.interp(T,t,mod[:,k]) for k in range(3)]); e0,e1=p-g(b),p2-g(a2)
                q=mod[m]+e0+(e1-e0)*sm(u)[:,None]; zc=(pa(bola[l],ph[m])[:,2]-z0)*sm(u/.30)*(1-sm((u-.8)/.2))+.012*np.sin(np.pi*u)**2; q=q+qv(Rz(psi[m]),np.array([1. if l=='Left' else -1.,0,0]))*(DESV.get((l,i),0)*np.sin(np.pi*u)**2)[:,None]; JAN[(l,i)]=(b,a2); q[:,2]=z0+np.maximum(zc,0); xy[m]=q; yaw[m]=y1+(yy-y1)*sm(u/.9)
        tj[l]=xy; no[l]=at; peq[l]=yaw
    return tj,peq,no
def chao(l,xy,qf):
    calc=RP[l+'Foot']*[1,1,0]+[0,.046,0]-RP[l+'ToeBase']; hh=xy[:,2]+qv(qf,calc)[:,2]; xy=xy.copy(); xy[:,2]+=np.maximum(-hh,0); return xy
grupo=lambda b:'cab' if b in('Neck','Head','HeadTop_End') else 'tr' if b.startswith('Spine') else 'br' if ('Arm' in b or 'Shoulder' in b) else 'ma' if 'Hand' in b else 'x'
def limita(d,m): return m*np.tanh(d/m)
def parada(graus,t_go=1.2,N=1.6):
    """Sai da pose parada já virando. Para a direita abre com o pé direito; para a esquerda, com o esquerdo."""
    dirt=graus<0; D=np.radians(graus); meia=abs(graus)>120; ap,ba=('Left','Right') if dirt else ('Right','Left'); ps=18.3 if dirt else 36.3
    sg=np.sign(D); y_st,y1,y2=np.array([48/180,112/180,1.] if meia else [30/90,74/90,1.])*D
    Ts=.95 if meia else .72; pe=ps+36*N+8; T=t_go+Ts+(pe-ps-r0*Ts/2)/r0; n=int(T*FPS); t=np.arange(n)/FPS
    taxa=r0*sm((t-t_go)/Ts); ph=ps+np.concatenate([[0],np.cumsum((taxa[1:]+taxa[:-1])/2/FPS)]); quando=lambda p:np.interp(p,ph+np.arange(n)*1e-9,t)
    # pousos em ordem
    ev=[]
    for k in range(0,6):
        for l in LADO:
            a,b=APOIO[l]
            if a+36*k>ps+1 and a+36*k<ph[-1]+30: ev.append((a+36*k,b+36*k,l))
    ev.sort(); assert ev[0][2]==ba
    tq=lambda p:quando(p) if p<ph[-1] else t[-1]+(p-ph[-1])/r0
    t1,t2=tq(ev[0][0]),tq(ev[1][0]); psi=suave(chave(t,[t_go-.22,t_go+.10,t1,t2+.06],[0,y_st*.55,y1*.96,y2]),.05)
    olha=suave(chave(t,[t_go-.42,t_go-.02,t1-.10,t2-.12],[0,y_st*1.0,y1*1.05,y2]),.05); lead=limita(olha-psi,np.radians(52))
    passo_=chave(t,[t_go,t1,t2,t2+.45],[.50,.62,.85,1.] if meia else [.80,.86,.97,1.]); dp=np.diff(pa(hipW,ph),axis=0)*((passo_[1:]+passo_[:-1])/2)[:,None]
    i0=int(t_go*FPS); ini=bI[ap]*[1,1,0]-qv(Rz(y_st*.55),rel(ap,np.array([ps]))[0]*[1,1,0]); cam=caminho(t,dp,psi,ini,i0)
    e=0. if dirt else .12; ent=lambda a,d:sm((t-t_go-a)/d); wx=ent(-.38-e,.62+e); ti=t*30; i=np.floor(ti).astype(int)%153; f=(ti%1)[:,None]; hi=hipI[i]*(1-f)+hipI[i+1]*f
    zz=pa(hipW,ph)[:,2:]; h=np.concatenate([hi[:,:2]+(cam[:,:2]-hi[:,:2])*np.stack([wx,ent(-.25-e,.62+e)],1),hi[:,2:]+(zz-hi[:,2:])*ent(-.12,.62)[:,None]],1); h[:,2]-=.010*np.exp(-((t-t_go+.02)/.16)**2)
    AP={ap:[(-9,tq(APOIO[ap][1]+36*(0 if dirt else 1)-(0)),bI[ap],0,y_st,(t_go-.28-e,tq(ev[0][0])+.02))],ba:[(-9,t_go-.03,bI[ba],0,0,None)]}
    if not dirt: AP[ap][0]=(-9,tq(44.2),bI[ap],0,y_st,(t_go-.30-e,t1+.02))
    H=lambda T:np.array([np.interp(T,t,cam[:,k]) for k in range(3)])
    ult=cam[-1]; 
    for j,(a,b,l) in enumerate(ev):
        ta,tb=tq(a),tq(b); y=[y1,y2][j] if j<2 else y2; hh=H(ta) if ta<=t[-1] else ult+qv(Rz(y2),(pa(hipW,np.array([a]))-pa(hipW,ph[-1:]))[0])*[1,1,0]
        rr=pa(bola[l],np.array([(18. if l=='Left' else 36.)+np.floor(a/36)*36]))[0]-pa(hipW,np.array([a]))[0]; rr=rr*[1,[.78,.85][j] if meia and j<2 else 1,0]; p=hh+qv(Rz(y),rr); p[2]=RP[l+'ToeBase'][2]; AP[l].append((ta,tb,p,y,y2 if j==0 and False else y,None))
    tj,yaw,no=pes(t,ph,h,psi,AP); peq,dedo={},{}
    for l in LADO:
        t0=AP[l][0][1]; w=sm((t-t0)/((AP[l][1][0]-t0)*.75)) if l==ba else sm((t-t_go+.25)/(.62+e)); aq=np.broadcast_to(YI[l],(n,4)); aq=qm(Rz(yaw[l]*(1 if l==ap else 0)),aq)
        peq[l]=sl(aq,qm(Rz(yaw[l]),qa(FW[l],ph)),w); dedo[l]=sl(aq,qm(Rz(yaw[l]),qa(TW[l],ph)),w)
        if l==ap:                         # gira na ponta: o calcanhar sai um pouco do chão
            j=AP[l][0][5]; u=np.clip((t-j[0])/(j[1]-j[0]),0,1); s_=np.radians(9)*np.sin(np.pi*u)**2*(t<t0); ex=qv(peq[l],[1.,0,0]); q=np.concatenate([np.cos(s_/2)[:,None],ex*np.sin(s_/2)[:,None]],1); peq[l]=qm(q,peq[l])
        tj[l]=chao(l,tj[l],peq[l])
    E1={'x':ent(-.18-e,.72),'tr':ent(-.10,.75),'cab':ent(-.42-e,.62),'br':ent(-.02,.82),'ma':ent(.05,.8)}
    L={b:sl(qa(LI[b],ti,ciclo=False),qa(LW[b],ph),E1[grupo(b)]) for b in OSSOS}
    S=corpo(t,L,h,psi,lead,tj,peq,dedo); ow=pa(hipW,ph)-reta(ph); k=np.stack([wx,ent(-.25-e,.62+e)],1); root=S['h'].copy(); root[:,2]=0; o_=hi.copy(); o_[:,:2]+=(ow[:,:2]-hi[:,:2])*k; o_[:,2]=0; root-=qv(Rz(psi),o_); S.update(apoio=no,t_go=t_go,tL=t2,te=t2+.3,ph=ph,root=root); return S
def andando(graus,t0=.0,Tp=.78,N1=1.0,N2=1.35):
    """180 andando: planta um pé à frente, gira na ponta dos dois e sai com o que ficou atrás. R à frente gira para a esquerda."""
    esq=graus>0; fr,tr=('Right','Left') if esq else ('Left','Right'); D=np.radians(graus); fA=29.6 if esq else 47.0; fB=fA+17.6 if esq else 47+18.6
    # fA: o pé da frente acabou de pousar; fB: depois do giro, o outro está à frente
    Ti=N1*36/r0; Dd=15.; Td=2*Dd/r0; pi_=fA-Ti*r0-Dd; ta=Ti+Td; tb=ta+Tp; Ts=.62; T=tb+Ts+N2*36/r0; n=int(T*FPS); t=np.arange(n)/FPS
    v1=r0*(1-sm((t-Ti)/Td)); p1=pi_+np.concatenate([[0],np.cumsum((v1[1:]+v1[:-1])/2/FPS)]); p1+=(fA-p1[-1])*sm(t/ta)
    ts=tb-.32; v2=r0*sm((t-ts)/Ts); p2=fB+np.concatenate([[0],np.cumsum((v2[1:]+v2[:-1])/2/FPS)])
    u=(t-ta+.06)/(Tp+.02); wp=sm(u); psi=D*suave(sm((t-ta+.10)/(Tp+.04)),.03); olha=D*suave(sm((t-ta+.30)/(Tp+.02)),.03); lead=limita(olha-psi,np.radians(50))
    corta=lambda t:1-.16*sm((t-Ti)/Td); c=corta(t); d1=np.diff(pa(hipW,p1),axis=0)*((c[1:]+c[:-1])/2)[:,None]; cam1=caminho(t,d1,0*psi,np.zeros(3),0); cam1[:,1]+=.075*sm((t-Ti+.1)/(Td+.1))
    def qd(p,ph,l=None): return (p-ph[0])/r0 if p<ph[0] else np.interp(p,ph+np.arange(n)*1e-9,t) if p<ph[-1] else t[-1]+(p-ph[-1])/r0
    ev1=[];ev2=[]
    for k in range(-3,5):
        for l in LADO:
            a,b=APOIO[l]; a+=36*k; b+=36*k
            if b>pi_-30 and a<fA: ev1.append([a,b,l])
            if a>fB+2 and a<p2[-1]+34: ev2.append([a,b,l])
    ev1.sort();ev2.sort(); assert ev1[-1][2]==fr and ev1[-2][2]==tr and ev2[0][2]==fr,(ev1,ev2)
    AP={l:[] for l in LADO}; H1=lambda T:np.array([np.interp(T,t,cam1[:,k]) for k in range(3)])
    base=lambda l,a:pa(bola[l],np.array([(18. if l=='Left' else 36.)+np.floor(a/36)*36]))[0]
    def planta(hh,l,a,y):
        rr=(base(l,a)-pa(hipW,np.array([a]))[0])*[1,1,0]; p=hh+qv(Rz(y),rr); p[2]=RP[l+'ToeBase'][2]; return p
    for a,b,l in ev1:
        t_=qd(a,p1) if a>pi_ else -9; hh=H1(t_) if a>pi_ else cam1[0]+(pa(hipW,np.array([a]))-pa(hipW,p1[:1]))[0]*[1,1,0]; AP[l].append([t_,qd(b,p1),planta(hh,l,a,0.),0.,0.,None])
    AP[fr][-1][2]=AP[fr][-1][2]+[(.012 if fr=='Left' else -.012),.085,0]; pF,pT=AP[fr][-1][2],AP[tr][-1][2]; hB=[]
    for l,p in((fr,pF),(tr,pT)):
        a=fB-(17.8 if l==fr else .5); hB.append(p*[1,1,0]-qv(Rz(D),(base(l,a)-pa(hipW,np.array([fB]))[0])*[1,1,0]))
    hB=hB[1]; d2=np.diff(pa(hipW,p2),axis=0); c2=chave(t,[ts,ts+.7],[.86,1.]); cam2=caminho(t,d2*c2[1:,None],psi,hB,int(ts*FPS))
    jan=(ta-.04,tb-.02); lf=qd(fB+1.2,p2); AP[fr][-1][1]=lf; AP[fr][-1][4]=D; AP[fr][-1][5]=jan; AP[tr][-1][4]=D; AP[tr][-1][5]=(ta-.10,tb-.08); AP[tr][-1][1]=qd((27.2 if tr=='Left' else 44.2+36*0)+36*np.floor((fB-(10 if tr=='Left' else 29))/36),p2)
    H2=lambda T:np.array([np.interp(T,t,cam2[:,k]) for k in range(3)])
    for a,b,l in ev2:
        t_=qd(a,p2); hh=H2(t_) if t_<=t[-1] else cam2[-1]+qv(Rz(D),(pa(hipW,np.array([a]))-pa(hipW,p2[-1:]))[0]*[1,1,0]); AP[l].append([t_,qd(b,p2),planta(hh,l,a,D),D,D,None])
    wh=wp[:,None]; hA=np.concatenate([cam1[:,:2],pa(hipW,p1)[:,2:]],1); hb=np.concatenate([cam2[:,:2],pa(hipW,p2)[:,2:]],1); h=hA+(hb-hA)*wh; h[:,2]+=.006*np.sin(np.pi*np.clip(u,0,1))**2
    ph=np.where(t<ta+Tp/2,p1,p2); tj,yaw,no=pes(t,ph,h,psi,AP); peq,dedo={},{}
    for l in LADO:
        peq[l]=qm(Rz(yaw[l]),sl(qa(FW[l],p1),qa(FW[l],p2),wp)); dedo[l]=qm(Rz(yaw[l]),sl(qa(TW[l],p1),qa(TW[l],p2),wp)); s_=np.radians(17)*np.sin(np.pi*np.clip(u,0,1))**2; ex=qv(peq[l],[1.,0,0]); peq[l]=qm(np.concatenate([np.cos(s_/2)[:,None],ex*np.sin(s_/2)[:,None]],1),peq[l]); tj[l]=chao(l,tj[l],peq[l])
    lag={'x':0,'tr':.03,'cab':.0,'br':.10,'ma':.13}; L={b:sl(qa(LW[b],p1),qa(LW[b],p2),sm(u-lag[grupo(b)]/Tp)) for b in OSSOS}
    S=corpo(t,L,h,psi,lead,tj,peq,dedo); o_=(pa(hipW,p1)-reta(p1))*(1-wh)+(pa(hipW,p2)-reta(p2))*wh; o_[:,2]=0; root=S['h']-qv(Rz(psi),o_); root[:,2]=0; S.update(apoio=no,t_go=ta,tL=tb,te=tb+.3,ph=ph,root=root,Ti=Ti); return S
def folgado(f):
    DESV.clear(); JAN.clear()
    for _ in range(7):
        S=f(); P=S['P']; t=S['t']; c=segdist(P['LeftLeg'],P['LeftFoot'],P['RightLeg'],P['RightFoot'])-.042; c2=segdist(P['LeftFoot'],P['LeftToeBase'],P['RightFoot'],P['RightToeBase'])-.050; d=np.minimum(c,c2); fim=True
        for k,(b,a) in JAN.items():
            m=(t>b)&(t<a)
            if m.any() and d[m].min()<-.002: DESV[k]=min(DESV.get(k,0)-d[m].min()*1.3,.09); fim=False
        if fim: break
    S['desv']={k:round(100*v,1) for k,v in DESV.items()}; return S
LISTA={**{'P%d%s'%(abs(g),'D' if g<0 else 'E'):(lambda g=g:folgado(lambda:parada(g))) for g in(-45,-90,-135,-180,45,90,135,180)},'A180E':lambda:folgado(lambda:andando(180)),'A180D':lambda:folgado(lambda:andando(-180))}
def segdist(a,b,c,d):
    m=9; T=np.linspace(0,1,m)[None,:,None]; p=a[:,None]+(b-a)[:,None]*T; q=c[:,None]+(d-c)[:,None]*T; return np.linalg.norm(p[:,:,None]-q[:,None],axis=-1).min((1,2))
def exame(S,nm):
    P,t=S['P'],S['t']; out=[]
    for l in LADO:
        a=S['apoio'][l]; m=a[1:]&a[:-1]; v=np.linalg.norm(np.diff(P[l+'ToeBase'][:,:2],axis=0),axis=1)*FPS; out.append('%.1f'%(100*v[m].max()))
    c=segdist(P['LeftLeg'],P['LeftFoot'],P['RightLeg'],P['RightFoot']); c2=segdist(P['LeftFoot'],P['LeftToeBase'],P['RightFoot'],P['RightToeBase']); ac=lambda b:(lambda a:(a.max(),t[a.argmax()+1]))(np.linalg.norm(np.diff(P[b],2,axis=0),axis=1)*3600)
    er=max(1000*np.abs(P[l+'ToeBase']-S['tj'][l]).max() for l in LADO); gi=np.degrees(np.abs(np.diff(S['psi'])).max()*FPS)
    print(f"{nm:6s} {t[-1]:.1f}s escorrega E/D {'/'.join(out)} cm/s | perna {er:.1f} mm | cedeu {100*S['falta'].max():.1f} cm | canelas {100*c.min():.1f} cm em {t[c.argmin()]:.2f} pés {100*c2.min():.1f} em {t[c2.argmin()]:.2f} | giro {gi:.0f}°/s | acel "+' '.join('%s %.0f@%.2f'%(b[:4]+b[-4:],*ac(b)) for b in('Hips','Head','LeftHand','RightHand','LeftLeg','RightLeg','LeftFoot','RightFoot')),'| vai %.2f a %.2f'%(S['t_go'],S['tL']))
def tira_(S,nm,k=14):
    from PIL import Image,ImageDraw
    im=Image.new('RGB',(130*k,570),'white'); d=ImageDraw.Draw(im); a,b=max(S['t_go']-.35,0),min(S['tL']+.55,S['t'][-1])
    for c,T in enumerate(np.linspace(a,b,k)):
        f=int(T*FPS); hp=S['P']['Hips'][f]; d.text((c*130+3,2),'%s %.2f'%(nm,T-S['t_go']),fill=(0,0,0))
        for v,(e,g) in enumerate(((0,1),(1,1))):
            X,Y=c*130+65,190*(v+1)-10
            for b_ in OSSOS:
                p=PAI[b_]
                if p not in S['P'] or 'Hand' in p: continue
                q0,q1=S['P'][p][f],S['P'][b_][f]; col=(215,60,50) if b_.startswith('Left') else (40,100,220) if b_.startswith('Right') else (30,30,30); d.line((X+g*(q0[e]-hp[e])*95,Y-q0[2]*95,X+g*(q1[e]-hp[e])*95,Y-q1[2]*95),fill=col,width=3)
        X,Y=c*130+65,480                  # de cima: pés e quadril
        for l,col in(('Left',(215,60,50)),('Right',(40,100,220))):
            q0,q1=S['P'][l+'Foot'][f],S['P'][l+'ToeBase'][f]; q1=q1+(q1-q0)*.5; w=6 if S['apoio'][l][f] else 2; d.line((X+(q0[0]-hp[0])*90,Y-(q0[1]-hp[1])*90,X+(q1[0]-hp[0])*90,Y-(q1[1]-hp[1])*90),fill=col,width=w)
        u=qv(Rz(S['psi'][f]),[0,-.22,0]); d.line((X,Y,X+u[0]*90,Y-u[1]*90),fill=(0,0,0),width=2)
    im.save(f'{W}/g_{nm}.png')
if __name__=='__main__':
    for k in sys.argv[1:] or LISTA: S=LISTA[k](); exame(S,k); print('   abriu',S['desv']); tira_(S,k)
