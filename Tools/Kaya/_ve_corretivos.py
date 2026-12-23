"""Fotos de antes e depois das formas corretivas.  blender ... -P _ve_corretivos.py -- BracoAlto,CoxaPeito [Left|Right|dois]"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
import kaya_corretivos as KC, kaya_rig as KR
a = argumentos(); nomes = a[0].split(','); lado = a[1] if len(a) > 1 else 'Left'
abre('k52.blend'); O = bpy.data.objects; arm = O['Kaya']; so = [O[n] for n in ('corpo', 'Camisa', 'Calca')]
F = {}
for f in __import__('glob').glob(os.path.join(OUT, 'k52_forma_[0-9]*.npz')):
    z = np.load(f); F.update({c: z[c] for c in z.files})
for nome in nomes:
    peca = [p for p, n in KC.FORMAS if n == nome][0]; o = O[peca]
    if o.data.shape_keys: o.shape_key_clear()
    lados = ('Left', 'Right') if lado == 'dois' else (lado,); KC.poe(arm, nome, lado); s = -1 if lado == 'Right' else 1
    alvo = (s * 0.16, 0, 1.30) if peca == 'Camisa' else (0 if lado == 'dois' else s * 0.10, 0, 0.82)
    for q in ('antes', 'depois'):
        if q == 'depois':
            o.shape_key_add(name='Basis', from_mix=False); sk = o.shape_key_add(name='f', from_mix=False)
            sk.data.foreach_set('co', (co(o) + sum(F['%s|%s|%s' % (peca, nome, l)] for l in lados)).astype(np.float32).ravel()); sk.value = 1
        for v, d in (('frente', (0, -3, 0)), ('costas', (0, 3, 0)), ('lado', (s * 3, -0.6, 0))):
            foto('_co-%s-%s-%s' % (nome, q, v), Vector(alvo) + Vector(d), alvo, 0.72, res=(520, 520), modo='forma', so=so)
    o.shape_key_clear()
