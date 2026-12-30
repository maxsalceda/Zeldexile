"""Junta as fotos de ipu_ve.py em uma folha, com a régua em metros e os ossos desenhados por cima."""
import json, sys
from PIL import Image, ImageDraw
fim = json.load(open(sys.argv[1])); saida = sys.argv[2]; folhas = []
for f, rx, ry, a, sa, la, b, sb, lb, ossos in fim:
    im = Image.open(f).convert('RGB'); d = ImageDraw.Draw(im); L, H = la[1] - la[0], lb[1] - lb[0]; passo = .5 if L > 3 else .1 if L > .8 else .05
    k = int(la[0] / passo) - 1
    while k * passo < la[1]:
        x = (k * passo - (la[0] + la[1]) / 2) * sa / L * rx + rx / 2; d.line((x, 0, x, ry), fill=(255, 255, 255) if k % 2 == 0 else (190, 190, 190)); d.text((x + 2, 1), f'{"xyz"[a]}{k * passo:.2f}', fill=(0, 0, 0)); k += 1
    k = int(lb[0] / passo) - 1
    while k * passo < lb[1]:
        y = ry / 2 - (k * passo - (lb[0] + lb[1]) / 2) * sb / H * ry; d.line((0, y, rx, y), fill=(255, 255, 255) if k % 2 == 0 else (190, 190, 190)); d.text((2, y + 1), f'{"xyz"[b]}{k * passo:.2f}', fill=(0, 0, 0)); k += 1
    for n, h, t in ossos: d.line((*h, *t), fill=(255, 60, 0), width=2); d.ellipse((h[0] - 3, h[1] - 3, h[0] + 3, h[1] + 3), outline=(255, 240, 0), width=2)
    folhas.append(im)
W = max(i.width for i in folhas); T = Image.new('RGB', (W, sum(i.height for i in folhas) + 6 * len(folhas))); y = 0
for i in folhas: T.paste(i, (0, y)); y += i.height + 6
T.save(saida, quality=90); print('folha', saida, T.size)
