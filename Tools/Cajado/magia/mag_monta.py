"""Junta a página do visualizador da magia da Arara-azul: python Tools/Cajado/magia/mag_monta.py -> Builds/cajado/magia/visualizador.html (um arquivo só, abre sem internet).
Depois de mudar o efeito (mag_efeito.js, mag_*.frag) basta isto, 5 s; só mudança no corpo, na roupa ou no gesto pede mag_assa.py antes."""
import base64, gzip, io, json, os, pathlib
from PIL import Image
A = pathlib.Path(__file__).resolve().parent; R = A.parents[2]; O = R / 'Builds/cajado/magia'; S = R / 'Zeldexile/Assets/Zeldexile/Resources/Models/Skinned'
le = lambda n: (A / n).read_text(encoding='utf-8')
z = O / 'anahi.bin.gz'
if not z.exists() or z.stat().st_mtime < (O / 'anahi.bin').stat().st_mtime: z.write_bytes(gzip.compress((O / 'anahi.bin').read_bytes(), 6))
info = json.loads((O / 'anahi.json').read_text()); tex = {}
for m in {q['mat'] for p in info['partes'] for q in p['sub']}:
    im = Image.open(S / ('anahi_%s_cor.png' % m)).convert('RGB'); im.thumbnail((2048, 2048), Image.LANCZOS); b = io.BytesIO(); im.save(b, 'JPEG', quality=92, subsampling=0); tex[m] = 'data:image/jpeg;base64,' + base64.b64encode(b.getvalue()).decode()
glsl = dict(tinta=le('mag_tinta.glsl')); [glsl.__setitem__(n + k, le('mag_%s.%s' % (n, e))) for n in ('cometa', 'labareda', 'chapa') for k, e in (('_v', 'vert'), ('_f', 'frag'))]
p = le('mag_pagina.html')
for k, v in (('/*INFO*/', json.dumps(info)), ('/*TEX*/', json.dumps(tex)), ('/*GLSL*/', json.dumps(glsl)), ('/*EFEITO*/', le('mag_efeito.js')), ('/*BIN*/', base64.b64encode(z.read_bytes()).decode())): p = p.replace(k, v, 1)
(O / 'visualizador.html').write_text(p, encoding='utf-8'); print('visualizador.html %.1f MB' % (len(p) / 1e6))
