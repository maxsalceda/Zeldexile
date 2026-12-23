"""Junta fotos numa prancha só, com o nome de cada uma embaixo.

Uso: python Tools/Kaya/prancha.py <saida.png> <altura de cada foto> <foto1> <foto2> ... [--colunas N]
"""
import sys, os
from PIL import Image, ImageDraw

args = sys.argv[1:]
cols = None
if "--colunas" in args:
    i = args.index("--colunas"); cols = int(args[i + 1]); del args[i:i + 2]
out, cell_h, files = args[0], int(args[1]), args[2:]
tiles = []
for f in files:
    if not os.path.exists(f):
        continue
    im = Image.open(f).convert("RGB")
    w = int(im.width * cell_h / im.height)
    im = im.resize((w, cell_h), Image.LANCZOS)
    d = ImageDraw.Draw(im)
    label = os.path.splitext(os.path.basename(f))[0]
    d.rectangle((0, cell_h - 16, 7 * len(label) + 8, cell_h), fill=(0, 0, 0))
    d.text((4, cell_h - 14), label, fill=(255, 255, 255))
    tiles.append(im)
if not tiles:
    raise SystemExit("nenhuma foto encontrada")
cols = cols or len(tiles)
rows = [tiles[i:i + cols] for i in range(0, len(tiles), cols)]
W = max(sum(t.width for t in r) for r in rows)
sheet = Image.new("RGB", (W, cell_h * len(rows)), (40, 40, 40))
y = 0
for r in rows:
    x = 0
    for t in r:
        sheet.paste(t, (x, y)); x += t.width
    y += cell_h
sheet.save(out)
print(out, sheet.size)
