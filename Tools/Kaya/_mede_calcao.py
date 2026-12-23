import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k51b.blend'); O=bpy.data.objects; c=O['corpo']; X,F,UV=le(c)
S=X[:,2].max()/1.733
im=[i for i in bpy.data.images if 'corpo_cor' in i.name][0]; px=pixels(im); print('ME',im.name,im.filepath,px.shape)
mf=np.array([p.material_index for p in c.data.polygons]); cor=amostra(px,UV.reshape(-1,2))[:,:3].reshape(-1,3,3)
teal=((cor[...,2]>cor[...,0]+0.05)&(mf[:,None]==0))
tv=np.zeros(len(X)); cnt=np.zeros(len(X)); np.add.at(tv,F.ravel(),teal.ravel()); np.add.at(cnt,F.ravel(),1); tv/=cnt
m=tv>0.5; print('ME teal z',X[m][:,2].min(),X[m][:,2].max(),'n',m.sum(), 'cor teal',np.median(cor[teal],0), 'pele',np.median(cor[~teal&(mf[:,None]==0)],0))
for sg in (1,-1):
    leg=(X[:,0]*sg>0.004)&(X[:,2]>0.55)&(X[:,2]<0.85)&(np.abs(X[:,0])<0.2)
    L=X[leg]; tt=tv[leg]
    lo=L[(L[:,2]<0.62)]; ax=lo[:,:2].mean(0); print('ME eixo',ax.round(3))
    th=np.arctan2(L[:,1]-ax[1],(L[:,0]-ax[0])*sg); r=np.hypot(L[:,0]-ax[0],L[:,1]-ax[1])
    for k in range(0,24,2):
        a=-np.pi+k*np.pi/12; q=np.abs(np.angle(np.exp(1j*(th-a))))<0.13
        zz=np.arange(0.62,0.78,0.004); prof=[]
        for z in zz:
            w=q&(np.abs(L[:,2]-z)<0.003); prof.append(np.median(r[w]) if w.any() else np.nan)
        prof=np.array(prof); dr=prof[2:]-prof[:-2]; i=np.nanargmax(dr); tz=L[q&(tt>0.5)][:,2]
        print('ME  th=%4d degrau z=%.3f salto %.1f mm; cor começa z=%.3f'%(np.degrees(a),zz[i+1],dr[i]*1000,tz.min() if len(tz) else -1))
q=(np.abs(X[:,0])<0.16)&(X[:,2]>0.9)&(X[:,2]<1.1); L=X[q]; tt=tv[q]; ax=L[:,:2].mean(0); th=np.arctan2(L[:,1]-ax[1],L[:,0]-ax[0]); r=np.hypot(L[:,0]-ax[0],L[:,1]-ax[1])
for k in range(0,24,2):
    a=-np.pi+k*np.pi/12; w0=np.abs(np.angle(np.exp(1j*(th-a))))<0.13; zz=np.arange(0.92,1.06,0.004); prof=np.array([np.median(r[w0&(np.abs(L[:,2]-z)<0.003)]) if (w0&(np.abs(L[:,2]-z)<0.003)).any() else np.nan for z in zz])
    dr=prof[:-2]-prof[2:]; i=np.nanargmax(dr); tz=L[w0&(tt>0.5)][:,2]
    print('ME cintura th=%4d degrau z=%.3f salto %.1f; cor acaba %.3f'%(np.degrees(a),zz[i+1],dr[i]*1000,tz.max() if len(tz) else -1))
