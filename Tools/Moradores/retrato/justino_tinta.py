"""Refaz só a pintura do rosto e do pelo do Pai Justino, sem montar a pessoa: blender -b -P justino_tinta.py -- <pasta com justino_cor.png> <arquivo de JUSTINO_TINTA>
Grava justino_so_cor.png e a ficha dos olhos; depois, SEM_COR=1 SEM_MONTAR=1 retrato.sh fotografa."""
import json, os, pickle, sys, types
import bpy, numpy as np
AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.dirname(AQUI)); pasta, arq = sys.argv[sys.argv.index('--') + 1:]
from mor_rosto_vivo import Rosto, G
import mor_face as MF, mor_face_pinta as FP, reparos.justino as RJ, feicoes.justino as J
E = pickle.load(open(arq, 'rb')); G['justino'].update(J.OLHOS); MF.FORMA['justino'].update(J.FORMA)
import bpy; ros = Rosto('justino', -.1338, 1.4483)
L = types.SimpleNamespace(contorno=E['contorno'], beira=E['beira']); L.dist = lambda D: RJ.Pelo.dist(L, D); RJ.GUARDA['pelo'] = L; J.GUARDA.update(ros=ros, direcoes=E['direcoes'], lateral=E['lateral'], lados=E['lados'])
im = bpy.data.images.load(os.path.join(pasta, 'justino_cor.png')); W, H = im.size; px = np.array(im.pixels[:], np.float32).reshape(H, W, 4); velho = px.copy(); px = J.feicoes(px, None)
g = E['lados']; y, x = g['y'], g['x']; m, tom, som = J.lateral(g['ae'], None, None); v = (g['Q'][:, 2] - RJ.OZ) * 1000; sk = np.array(J.BASE) * J.sombra_da_aba(v, (g['Q'][:, 0] - RJ.MEIO) * 1000, 1.) * (1 - som * (1 - np.array(J.SOMBRA))); g.update(m=m, sk=sk, som=som)
M = MF.Mapa(1 / MF.RES, FP.U0, FP.U0 + MF.LADO / MF.RES, FP.V0, FP.V0 + MF.LADO / MF.RES); fr = M.le(px[:, W - MF.LADO:, :3], np.abs(g['Q'][:, 0] - RJ.MEIO) * 1000, v); w = g['w']; px[y, x, :3] = np.clip((sk * (1 - m) + tom * m) * (1 - w) + fr * w, 0, 1); px = J.tempora(px)
fora = np.zeros((H, W), bool)        # orelha, boca, mangas e o que mais divide a folha fica como estava
for a, b, c, d in ((J.QUADRO[0], J.QUADRO[1], 294, 382), J.INTERIOR, (2690, 220, 175, 135), (2660, 1810, 700, 238), (3755, 560, 170, 90)): fora[b:b + d, a:a + c] = True
px[fora] = velho[fora]; n = bpy.data.images.new('n', W, H, alpha=False); px[..., 3] = 1; n.pixels = px.ravel(); n.filepath_raw = os.path.join(pasta, 'justino_so_cor.png'); n.file_format = 'PNG'; n.save()
f = os.path.join(pasta, 'justino_rosto.json'); C = json.load(open(f)); k = J.OLHOS; C.update(eyeSize=[round(ros.hw * 10, 5), round(ros.hh * 10, 5)], irisRadius=round(ros.r * 10, 5), iris=list(k['iris']), ball=list(k['branco']), lamp=k['brilho'], lash=list(k['cil']), wing=k['asa'], shape=list(k['forma']), lid=[round(float(q), 4) for q in ros.tom]); json.dump(C, open(f, 'w'), indent=1)
