"""Etapa 51h: a base da sola da alpercata, pintada com a cor do contorno.

  python Tools/Kaya/k51h_pinta_sola.py

O contorno do jogo é uma casca em volta da malha, e a borda de baixo da sola encosta no chão: ali a casca fica enterrada e o traço
sumia. Dos lados quem resolve é o azul da cor do vértice (k53_exporta.py); na frente, esta faixa de 5 mm no pé da parede.
Lê saida/kaya_alpercatas_cor.png (k41) e grava em saida/bordas, que o k54 prefere.
"""
import json, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SAI = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), 'Builds', 'kaya'); TINTA = (24, 15, 11)
info = json.load(open(os.path.join(SAI, 'k30_alpercatas.json'))); im = Image.open(os.path.join(SAI, 'saida', 'kaya_alpercatas_cor.png')).convert('RGB'); S = im.size[0]
x0, y0, x1, y1 = info['regioes']['parede']; perfil = info['tira']['perfil']; alto = perfil[2] + 0.10 * (perfil[3] - perfil[2])       # o chanfro e 1,4 mm da parede
f = info['regioes']['fundo']; tinta = im.copy(); d = ImageDraw.Draw(tinta)
d.rectangle([x0 * S, (1 - (y0 + (y1 - y0) * alto)) * S, x1 * S, S], fill=TINTA); borda = tinta.crop((0, int((1 - y1) * S), S, S)).filter(ImageFilter.GaussianBlur(0.8)); im.paste(borda, (0, int((1 - y1) * S)))
os.makedirs(os.path.join(SAI, 'saida', 'bordas'), exist_ok=True); im.save(os.path.join(SAI, 'saida', 'bordas', 'kaya_alpercatas_cor.png')); print('[k51h] base da sola pintada até %.0f%% da parede' % (100 * alto))
