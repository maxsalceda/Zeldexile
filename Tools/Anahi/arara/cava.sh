#!/usr/bin/env bash
# Mede e fotografa a cava do macacão em doze posições do braço esquerdo (LADO=Right: o direito): bash Tools/Anahi/arara/cava.sh [pasta do fbx; sem ela, o do jogo] [folha.png]
cd "$(dirname "$0")/../../.."; B="${BLENDER:-/e/Steam/steamapps/common/Blender/blender.exe}"; P="${1:-D:/19 - Zeldexile/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned}"; F="${2:-Builds/anahi/arara/cava.png}"; T="$PWD/$F.d"; T="$(cygpath -m "$T")"; rm -rf "$T"
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Anahi/arara/ara_cava_ve.py -- "$P" "$T" 2>&1 | grep -E "^\[|Error|Traceback|line "
python - "$T" "$F" <<'P'
import sys
from PIL import Image, ImageDraw
t, s = sys.argv[1:]; N = open(t + '/nomes.txt').read().split(); R = Image.new('RGB', (380 * 6, 380 * 6)); d = ImageDraw.Draw(R)
for i, n in enumerate(N):
    for k in range(3): R.paste(Image.open('%s/%02d_%d.png' % (t, i, k)).convert('RGB'), (380 * (i % 6), 380 * (3 * (i // 6) + k)))
    d.text((380 * (i % 6) + 6, 1140 * (i // 6) + 6), n, fill=(180, 0, 0))
R.save(s)
P
rm -rf "$T"
