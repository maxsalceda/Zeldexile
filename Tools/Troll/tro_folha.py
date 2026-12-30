"""Junta fotos numa folha, cada uma com o seu rótulo (o instante do quadro):  python tro_folha.py saida.jpg colunas tamanho arquivo::rótulo..."""
import sys
from PIL import Image, ImageDraw
out, cols, size = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]); fs = [a.split('::') for a in sys.argv[4:]]
r = -(-len(fs) // cols); W = Image.new('RGB', (cols * size, r * size), (90, 95, 100)); d = ImageDraw.Draw(W)
for i, (f, *rot) in enumerate(fs):
    im = Image.open(f).convert('RGB'); im.thumbnail((size, size)); x, y = i % cols * size, i // cols * size; W.paste(im, (x + (size - im.width) // 2, y))
    if rot: d.rectangle((x + 3, y + 3, x + 12 + 7 * len(rot[0]), y + 17), fill=(20, 20, 20)); d.text((x + 7, y + 4), rot[0], fill=(255, 235, 120))
W.save(out, quality=88)
