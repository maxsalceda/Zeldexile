"""Apoio do punho: monta uma folha das fotos. python _punho_folha.py saida.jpg E 18,75,95 palma,frente,... antes depois"""
import os
import sys

from PIL import Image, ImageDraw

D = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), 'Builds', 'kaya', 'punho')
sai, l, dobras, vistas = sys.argv[1:5]; pre = sys.argv[5:]
dobras = dobras.split(','); vistas = vistas.split(','); t = 380
linhas = [(p, f) for f in dobras for p in pre]
S = Image.new('RGB', (t * len(vistas), (t + 18) * len(linhas)), (30, 30, 30)); d = ImageDraw.Draw(S)
for i, (p, f) in enumerate(linhas):
    for j, v in enumerate(vistas):
        a = os.path.join(D, 'fotos', '%s-%s-%02d-%s.png' % (p, l, int(f), v))
        if os.path.exists(a):
            S.paste(Image.open(a).convert('RGB').resize((t, t), Image.LANCZOS), (j * t, i * (t + 18) + 18))
        d.text((j * t + 6, i * (t + 18) + 3), '%s  dobra %s  %s' % (p, f, v), fill=(255, 255, 255))
S.save(os.path.join(D, sai), quality=90)
