import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k51b.blend')
O=bpy.data.objects; corpo=O['corpo']; sand=O['Alpercatas']
D=json.load(open(os.path.join(OUT,'k51b_juntas.json'))); J={k:np.array(v) for k,v in D['juntas'].items()}
topo=max(co(O[nm])[:,2].max() for nm in ('corpo','Cabelo')); MM=topo/1.75/1000
X,F,UV=le(corpo); S,SF,_=le(sand)
for lado,sg in (('Left',1),('Right',-1)):
    f=np.array(D['info'][lado+'_pe']['dedos_frente']); l=np.array(D['info'][lado+'_pe']['dedos_lado']);
    T=J[lado+'Foot']; o=np.array([T[0],T[1],0.0])
    def q(P): d=(P-o)/MM; return np.stack([d@l, d@f, d[:,2]],1)
    m=(X[:,2]<0.14)&(X[:,0]*sg>0); P=q(X[m]); 
    m2=(S[:,0]*sg>0); Q=q(S[m2])
    print(lado,'MM',MM,'pe y',P[P[:,2]<30][:,1].min().round(1),P[:,1].max().round(1),'sandalia x',Q[:,0].min().round(1),Q[:,0].max().round(1),'y',Q[:,1].min().round(1),Q[:,1].max().round(1),'z',Q[:,2].min().round(1),Q[:,2].max().round(1))
    for y in range(60,206,8):
        a=P[np.abs(P[:,1]-y)<4]; b=Q[np.abs(Q[:,1]-y)<4]
        if len(a): print('  y=%d pe x %.0f..%.0f z %.0f..%.0f | sand x %s z %s'%(y,a[:,0].min(),a[:,0].max(),a[:,2].min(),a[:,2].max(), (b[:,0].min().round(),b[:,0].max().round()) if len(b) else '-', (b[:,2].min().round(),b[:,2].max().round()) if len(b) else '-'))
    print('  juntas', {k[len(lado)+3:]:q(J[k][None])[0].round(0).tolist() for k in J if k.startswith(lado+'Toe')})
    # perfil transversal do peito do pe
    for y in (70,90,100,110,120):
        a=P[np.abs(P[:,1]-y)<3]; print('  topo y=%d'%y, [ (int(x), int(a[np.abs(a[:,0]-x)<5][:,2].max())) for x in range(-60,61,12) if (np.abs(a[:,0]-x)<5).any()])
o=J['LeftFoot']; c=(o[0],o[1]-0.1,0.05)
foto('_pe-cima',(c[0],c[1],1.2),c,0.30,res=(1000,1000),modo='forma',so=[corpo])
foto('_pe-cima-s',(c[0],c[1],1.2),c,0.30,res=(1000,1000),modo='cor',so=[corpo,sand])
foto('_pe-frente',(c[0]-0.1,c[1]-0.9,0.3),c,0.30,res=(1000,1000),modo='forma',so=[corpo])
foto('_pe-lado',(c[0]+0.9,c[1]-0.3,0.2),c,0.30,res=(1000,1000),modo='cor',so=[corpo])
