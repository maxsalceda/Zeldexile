# Folha de quadros da captura do jogo: python Tools/Cajado/folha.py <pasta>/<nome> saida.jpg 40 42 44 ...
import sys
from PIL import Image, ImageDraw
b, s, q = sys.argv[1], sys.argv[2], sys.argv[3:]; F = []
for i in q:
    m = Image.open('%s-%03d.jpg' % (b, int(i))); m = m.resize((640, m.height * 640 // m.width)); ImageDraw.Draw(m).text((6, 4), i, fill=(255, 0, 0)); F.append(m)
c = 3; h = F[0].height; R = Image.new('RGB', (640 * c, h * ((len(F) + c - 1) // c)))
for k, m in enumerate(F): R.paste(m, (640 * (k % c), h * (k // c)))
R.save(s, quality=88)
