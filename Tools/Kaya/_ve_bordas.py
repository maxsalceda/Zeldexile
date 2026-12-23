import bpy, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k51d.blend'); O=bpy.data.objects
c,k,b=O['Camisa'],O['Calca'],O['corpo']
V=[('gola',(0.03,-0.02,1.44),(0.3,-1,0.7),0.26,[b,c],'cor'),('gola-costas',(0,0.05,1.45),(0,1,0.8),0.30,[b,c],'cor'),('cintura',(0,-0.10,1.00),(0.2,-1,0.25),0.34,[b,c,k],'cor'),('cintura-c',(0,0.10,1.00),(0.2,1,0.25),0.34,[b,c,k],'cor'),
('cintura-f',(0,-0.10,1.00),(0.2,-1,0.25),0.34,[b,c,k],'forma'),('punho',(0.12,0,0.40),(0.6,-1,0.2),0.24,[b,k],'cor'),('manga',(0.27,0.0,1.20),(0.9,-0.6,-0.1),0.26,[b,c],'cor'),
('calcao',(0.06,-0.05,0.80),(0.4,-1,0.0),0.34,[b],'cor'),('calcao-f',(0.06,-0.05,0.80),(0.4,-1,0.0),0.34,[b],'forma'),('calcao-c',(0.06,0.05,0.82),(0.4,1,-0.1),0.34,[b],'cor'),('calcao-lado',(0.12,0,0.80),(1,-0.2,0.0),0.30,[b],'cor'),('cos',(0.0,-0.1,0.98),(0.3,-1,0.2),0.34,[b],'cor')]
for n,a,d,l,S,m in V:
    a=np.array(a); foto('_bo-'+n,tuple(a+unit(np.array(d))*0.9),tuple(a),l,res=(640,640),modo=m,so=S)
