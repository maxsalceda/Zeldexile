"""Folha de quadros de um ou mais clipes, para julgar pose, peso e trajetória antes de levar ao jogo.
Uso: blender -b Builds/ipupiara/rig.blend --python Tools/Ipupiara/ipu_tiras.py -- <pasta> clipe[,clipe...] [quadros] [giro,altura,dist] [malha]"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from ipu_foto import *
arg = sys.argv[sys.argv.index('--') + 1:]; pasta = os.path.abspath(arg[0]); os.makedirs(pasta, exist_ok=True); nq = int(arg[2]) if len(arg) > 2 else 12; cam = tuple(float(v) for v in arg[3].split(',')) if len(arg) > 3 else (68, 1.6, 13); E = Estudio(arg[4] if len(arg) > 4 else 'ipupiara_lod', 480, 330)
for nome in arg[1].split(','):
    d = np.load(os.path.join(RAIZ, 'Builds', 'ipupiara', 'clipes', nome + '.npz')); n = len(d['R']); E.fotos = []; alto = nome in ('irromper', 'espetaculo', 'mergulhar')
    for i in np.unique(np.round(np.linspace(0, n - 1, nq)).astype(int)):
        p = Pose(); p.R, p.T = d['R'][i], d['T'][i]; E.foto(p, f'{nome} {i / 30:.2f} s', cam[0], cam[1], cam[2] * (1.45 if alto else 1), alvo=(0, .4, 2.4) if alto else (0, -.2, 1.5))
    E.folha(os.path.join(pasta, nome + '.jpg'), 4)
