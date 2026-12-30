"""Gera todos os passos e os corta para o jogo: clipes/<nome>.npz com a pose em volta da raiz, o caminho da raiz e os pés no chão. Mede e sai com 1 se algo passar do limite."""
import sys; from giros import *; from concurrent.futures import ProcessPoolExecutor
ANTES=.30          # segundos antes de o pé sair do chão em que o clipe começa: menos que isso a troca de peso vira tranco; mais, ela demora a obedecer
PRESSA=.7          # e até o pé sair, quanto mais depressa que no vídeo: no jogo o comando tem de responder logo
def tempos(a,b,sai):
    T=[a]
    while T[-1]<b-1e-6:
        x=T[-1]
        for _ in range(8): x+=(1+(PRESSA*(1-float(sm((x-sai+.06)/.40))) if sai else 0))/240
        T.append(x)
    return np.array(T)
def corta(S,a,b,nome,sai=None,**mais):
    """Do segundo a ao b, a 30 por segundo."""
    T=tempos(a,min(b,S['t'][-1]-.04),sai); i=np.round(T*FPS).astype(int); f=T*FPS; k0=np.floor(f).astype(int); u=f-k0; de=lambda X:X[k0]*(1-u.reshape(-1,*[1]*(X.ndim-1)))+X[k0+1]*u.reshape(-1,*[1]*(X.ndim-1)); psi=de(S['psi']); Z=Rz(-psi)
    r0,y0=de(S['root'])[0],psi[0]; root=qv(Rz(-y0*np.ones(len(i))),de(S['root'])-r0); L={b_:sl(S['L'][b_][k0],S['L'][b_][k0+1],u) for b_ in OSSOS}; L['Hips']=qm(Z,L['Hips']); hip=qv(Z,de(S['h'])-de(S['root']))
    np.savez(f'{W}/clipes/{nome}.npz',B=np.array(OSSOS),L=np.stack([L[b_] for b_ in OSSOS],1),hip=hip,root=root,yaw=psi-y0,apoio=np.stack([S['apoio'][l][i] for l in LADO],1),fase=de(S['ph'])/36,**mais)
    v=np.linalg.norm(np.diff(root,axis=0),axis=1)*30; an=t2cm(root); ha=t2cm(qv(Rz(psi-y0),hip)+root-hip[0]); pe=np.argmax(~np.stack([S['apoio'][l][i] for l in LADO],1).all(1))/30; print('PASSOS %-22s %.2f s, giro %4.0f, raiz %.2f m, entra a %.2f e sai a %.2f m/s, 2 cm em %.2f s (quadril %.2f, pé %.2f), desvio do quadril à raiz até %.0f cm, cedeu %.1f cm'%(nome,len(i)/30,np.degrees(psi[-1]-y0),np.linalg.norm(root[-1]),v[0],v[-1],an,ha,pe,100*np.linalg.norm(hip[:,:2],axis=1).max(),100*S['falta'].max()))
t2cm=lambda r:np.argmax(np.linalg.norm(r,axis=1)>.02)/30
def um(k):
    if k=='inicio_0': S=seq('D'); exame(S,k); corta(S,S['t_go']-ANTES,S['pousos'][2]+.25,'anahi_arrancar_0',sai=S['t_go'])
    elif k=='para_e': S=seq('D',ult='Left'); exame(S,k); corta(S,S['pousos'][-2],S['te']+.35,'anahi_parar_e',depois=(S['te']+.35)%5.1)
    elif k=='para_d': S=seq('D',ult='Right'); exame(S,k); corta(S,S['pousos'][-2],S['te']+.35,'anahi_parar_d',depois=(S['te']+.35)%5.1)
    elif k[0]=='P': S=LISTA[k](); exame(S,k); g=int(k[1:-1])*(-1 if k[-1]=='D' else 1); corta(S,S['t_go']-ANTES-(.14 if g>0 else 0),S['tL']+.5,'anahi_arrancar_%s%d'%('d' if g<0 else 'e',abs(g)),sai=S['t_go'])
    else: S=LISTA[k](); exame(S,k); fr='Right' if k=='A180E' else 'Left'; a=[x for x in np.flatnonzero(np.diff(S['apoio']['Left' if fr=='Right' else 'Right'].astype(int))>0) if S['t'][x]<S['Ti']+.2][-1]/FPS; corta(S,a,S['tL']+.62,'anahi_voltar_%s'%k[-1].lower())
    tira_(S,k); return S['falta'].max()
if __name__=='__main__':
    ks=['inicio_0','para_e','para_d',*LISTA]
    with ProcessPoolExecutor(7) as ex: list(ex.map(um,ks))
