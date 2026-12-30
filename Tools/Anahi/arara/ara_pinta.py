"""Texturas da Arara-azul para o jogo: a cor do Meshy com um pouco do relevo (vincos escurecidos pelo mapa de normais). python Tools/Anahi/arara/ara_pinta.py"""
from PIL import Image
import numpy as np, sys
R = 'D:/19 - Zeldexile/Builds/anahi/arara'
for k in (sys.argv[1:] or ('macacao', 'jaqueta', 'botas', 'luvas')):
    c = np.asarray(Image.open(f'{R}/{k}_Image_0.png').convert('RGB').resize((2048, 2048), Image.LANCZOS), float) / 255; n = np.asarray(Image.open(f'{R}/{k}_Image_2.png').convert('RGB').resize((2048, 2048), Image.BOX), float) / 127.5 - 1
    nz = np.clip(n[..., 2] / np.maximum(np.linalg.norm(n, axis=2), 1e-6), 0, 1); s = .62 + .38 * np.clip((nz - .55) / .42, 0, 1); esc = c.max(2) < .25; c = np.where(esc[..., None], c * 1.25 + .012, c) * s[..., None]
    Image.fromarray((np.clip(c, 0, 1) * 255 + .5).astype(np.uint8)).save(f'{R}/anahi_ar_{k}_cor.png'); print(k, 'vinco médio %.2f' % s.mean())
