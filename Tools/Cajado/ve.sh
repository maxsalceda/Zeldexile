#!/bin/bash
# Prova rápida do golpe do cajado: bash Tools/Cajado/ve.sh [kaya|anahi] [quadros, ex. 0,8,16] -> Builds/cajado/tira_<heroi>.png (lado, frente, costas)
cd "$(dirname "$0")/../.." || exit 1
B="/e/Steam/steamapps/common/Blender/blender.exe"; h=${1:-kaya}; O="Builds/cajado/$h"; rm -rf "$O"; mkdir -p "$O"; q=${2:-0,8,16,22,27,30,32,34,37,46,60,68,76,84}
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Cajado/caj_lanca.py -- --heroi "$h" --tira "$O" --quadros "$q" --medir "$O/medidas.json" 2>&1 | grep -E "^CAJ|Error|Traceback|line "
python - "$O" "$q" "Builds/cajado/tira_$h.png" <<'P'
import sys
from PIL import Image, ImageDraw
o, q, s = sys.argv[1:]; q = [int(x) for x in q.split(',')]; c = 7; b = (len(q) + c - 1) // c; F = Image.new('RGB', (300 * c, 330 * 3 * b), 'white'); d = ImageDraw.Draw(F)
for i, f in enumerate(q):
    for j, v in enumerate(('lado', 'frente', 'costas')):
        F.paste(Image.open('%s/%s_%03d.png' % (o, v, f)).convert('RGB'), (300 * (i % c), 330 * (3 * (i // c) + j)))
    d.text((300 * (i % c) + 6, 990 * (i // c) + 4), '%d  %.2fs' % (f, f / 60), fill=(200, 0, 0))
F.save(s)
P
