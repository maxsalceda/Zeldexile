"""Monta a prancha da proposta: python prancha.py <pasta das vistas> saida.png"""
import sys
from PIL import Image, ImageDraw, ImageFont
D, OUT = sys.argv[1:3]; R = 'D:/19 - Zeldexile/'
F = lambda n, t: ImageFont.truetype('C:/Windows/Fonts/' + n, t); V = lambda n: Image.open('%s/%s.png' % (D, n)).convert('RGB')
fundo = V('frente').getpixel((3, 3)); o = Image.new('RGB', (2400, 1790), fundo); d = ImageDraw.Draw(o); tinta = (90, 26, 48)
for i, n in enumerate(('frente', '34d', 'esq', 'costas')): o.paste(V(n), (i * 600, 125))
d.text((50, 28), 'Traje da Corticeira — Kaya, proposta 1', font=F('georgiab.ttf', 50), fill=tinta)
d.text((50, 94), 'O par do traje da Anahí. Montagem no Blender sobre o corpo dele; não é imagem do jogo.', font=F('georgia.ttf', 25), fill=(80, 60, 66))
y = 1160; h = 570
for i, (n, t) in enumerate((('rosto', 'Testeira'), ('peito', 'Colete, de um lado'), ('peito0', 'E do outro'))): o.paste(V(n).resize((h, h), Image.LANCZOS), (25 + i * 595, y)); d.text((25 + i * 595, y + h + 8), t, font=F('georgiab.ttf', 28), fill=tinta)
a = Image.open(R + 'Art/Anahi/corticeira/proposta-2.png').convert('RGB').crop((690, 158, 1118, 1100)); k = V('34').crop((60, 35, 545, 985)); e = h / 950
a = a.resize((int(a.width * e * .968), int(a.height * e * .968)), Image.LANCZOS); k = k.resize((int(k.width * e), h), Image.LANCZOS)
o.paste(a, (1815, y + h - a.height - 3)); o.paste(k, (2090, y)); d.text((1815, y + h + 8), 'Os dois juntos', font=F('georgiab.ttf', 28), fill=tinta); o.save(OUT)
