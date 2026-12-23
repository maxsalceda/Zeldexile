"""Junta as vistas das peças numa folha só: Builds/esculturas/folha.png. Uso: python folha.py <nomes>"""
import os, sys
from PIL import Image
D = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Builds', 'esculturas'); n = sys.argv[1:]; s = 400
im = Image.new('RGB', (s * 3 * min(2, len(n)), s * -(-len(n) // 2)))
for i, x in enumerate(n):
    for k in range(3): im.paste(Image.open(os.path.join(D, f'{x}_{k}.png')).convert('RGB').resize((s, s)), ((i % 2 * 3 + k) * s, i // 2 * s))
im.save(os.path.join(D, 'folha.png'))
