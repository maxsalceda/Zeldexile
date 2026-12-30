"""Pintura do jogo: a cor original em 8192, com o olho marcado no alfa (é o que acende no shader), e as normais assadas.
Uso: python ipu_textura.py <pasta Skinned>"""
import json, os, shutil, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
RAIZ = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')); PROVA = os.path.join(RAIZ, 'Builds', 'ipupiara'); JOGO = sys.argv[1]
im = Image.open(os.path.join(RAIZ, 'Art', 'Meshy', 'ipupiara_fonte', 'ipupiara_cor.png')).convert('RGB'); L = im.width; m = Image.new('L', im.size, 0); d = ImageDraw.Draw(m)
for t in json.load(open(os.path.join(PROVA, 'olhos.json'))): d.polygon([(u * L, (1 - v) * L) for u, v in t], fill=255)
x0, y0, x1, y1 = m.getbbox(); r = np.asarray(im.crop((x0, y0, x1, y1)), float) / 255; q = np.asarray(m.crop((x0, y0, x1, y1))) > 0
# só o âmbar da íris: a pupila e a pálpebra ficam escuras
amb = q & (r[..., 0] > .5) & (r[..., 1] > .28) & (r[..., 2] < .42) & (r[..., 0] - r[..., 2] > .3); a = Image.fromarray((amb * 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(5)).filter(ImageFilter.GaussianBlur(1.5)); alfa = Image.new('L', im.size, 0); alfa.paste(a, (x0, y0)); im.putalpha(alfa); im.save(os.path.join(JOGO, 'ipupiara_cor.png'), compress_level=6)
shutil.copy(os.path.join(PROVA, 'ipupiara_normal.png'), os.path.join(JOGO, 'ipupiara_normal.png')); print('[ipu] pintura', im.size, 'íris', int(amb.sum()), 'pontos')
