import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k51b.blend'); O=bpy.data.objects
D=json.load(open(os.path.join(OUT,'k51b_juntas.json'))); J={k:np.array(v) for k,v in D['juntas'].items()}
for im in bpy.data.images:
    if im.source=='FILE': im.reload()
o=J['LeftFoot']; f=np.array(D['info']['Left_pe']['dedos_frente']); l=np.array(D['info']['Left_pe']['dedos_lado'])
c=np.array([o[0],o[1],0.0])+f*0.15+l*0.03
S=[O['corpo'],O['Alpercatas']]
for nome,d,so,e,m in (('a',f*0.8+[0,0,0.9],S,0.20,'cor'),('b',f*0.8+[0,0,0.9],S[:1],0.16,'cor'),('c',l*0.8+f*0.4+[0,0,0.35],S[:1],0.16,'cor'),('d',f*0.6+[0,0,0.8],S[:1],0.14,'forma'),('e',f*0.6-[0,0,0.8],S[:1],0.14,'forma'),('f',l*0.8+f*0.4+[0,0,0.35],S,0.20,'cor')):
    foto('_pc-'+nome,tuple(c+unit(np.array(d))*0.35),tuple(c),e,res=(700,700),modo=m,so=so)
