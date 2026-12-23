"""Cola a foto das varetas (fundo transparente) por cima da foto do corpo. python sobrepoe.py base.png varetas.png saida.png [alfa]"""
import sys
from PIL import Image
base = Image.open(sys.argv[1]).convert('RGBA'); cima = Image.open(sys.argv[2]).convert('RGBA')
alfa = float(sys.argv[4]) if len(sys.argv) > 4 else 0.85
r, g, b, a = cima.split()
cima.putalpha(a.point(lambda v: int(v * alfa)))
Image.alpha_composite(base, cima).convert('RGB').save(sys.argv[3])
