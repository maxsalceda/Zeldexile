"""Monta a prancha da proposta: python prancha.py <pasta das vistas> saida.png"""
import sys
from PIL import Image, ImageDraw, ImageFont
D, OUT = sys.argv[1:3]; F = lambda n, t: ImageFont.truetype('C:/Windows/Fonts/' + n, t); V = lambda n: Image.open('%s/%s.png' % (D, n)).convert('RGB')
o = Image.new('RGB', (2400, 1920), V('frente').getpixel((3, 3))); d = ImageDraw.Draw(o); tinta = (43, 42, 107)
for i, n in enumerate(('frente', '34d', 'esq', 'costas')): v = V(n); o.paste(v.resize((600, int(v.height * 600 / v.width)), Image.LANCZOS), (i * 600, 125))
d.rectangle((0, 1262, 2400, 1920), fill=o.getpixel((3, 3)))
d.text((50, 28), 'Traje do Jacarandá — Kaya, proposta 1', font=F('georgiab.ttf', 50), fill=tinta)
d.text((50, 94), 'Mago em azul e roxo, par da bruxa da Anahí. Montagem no Blender sobre o corpo dele; não é imagem do jogo.', font=F('georgia.ttf', 25), fill=(70, 66, 96))
for i, (n, t) in enumerate((("chapeu", "Chapéu"), ("manto", "Manto com a lua nas costas"), ("cinto", "Cinto, livro e frascos"), ("bota", "Botas"))): o.paste(V(n).resize((570, 570), Image.LANCZOS), (15 + i * 595, 1275)); d.text((25 + i * 595, 1858), t, font=F('georgiab.ttf', 28), fill=tinta)
o.save(OUT)
