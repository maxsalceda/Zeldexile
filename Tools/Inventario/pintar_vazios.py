"""Pinta os desenhos entalhados dos lugares vazios do inventário (Resources/UI/vazios.png).

Uso: python Tools/Inventario/pintar_vazios.py [pasta de saída]. O painel em si é de painel.html (bash Tools/Inventario/pintar.sh).
"""
import math, sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SAIDA = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2] / 'Zeldexile/Assets/Zeldexile/Resources/UI'


def vazios():
    """Dez desenhos entalhados de 128 x 192 (2 linhas de 5), com F pontos em cada um: o que cada espaço espera."""
    F = 3; k, cw, ch = 4 * F, 128 * F, 192 * F; folha = Image.new('RGBA', (cw * 5, ch * 2))
    def polig(d, *ps):
        for p in ps: d.polygon([(a * k, b * k) for a, b in p], fill=255)
    def linha(d, p, w): d.line([(a * k, b * k) for a, b in p], fill=255, width=round(w * k), joint='curve')
    def apaga(d, p, w): d.line([(a * k, b * k) for a, b in p], fill=0, width=round(w * k), joint='curve')
    def bola(d, x, y, r, c=255, ry=None): d.ellipse([(x - r) * k, (y - (ry or r)) * k, (x + r) * k, (y + (ry or r)) * k], fill=c)
    def espada(d): polig(d, [(64, 6), (74, 24), (72, 126), (56, 126), (54, 24)], [(32, 126), (96, 126), (100, 138), (28, 138)], [(58, 138), (70, 138), (69, 170), (59, 170)]); bola(d, 64, 177, 9); apaga(d, [(64, 26), (64, 122)], 2.4)
    def segunda(d):
        polig(d, [(20, 40), (64, 26), (108, 40), (106, 96), (92, 130), (64, 156), (36, 130), (22, 96)]); apaga(d, [(31, 49), (64, 38), (97, 49), (95, 93), (84, 122), (64, 142), (44, 122), (33, 93), (31, 49)], 3)
        bola(d, 64, 88, 15, 0); bola(d, 64, 88, 10); [apaga(d, [(64 + 20 * math.cos(a), 88 + 20 * math.sin(a)), (64 + 29 * math.cos(a), 88 + 29 * math.sin(a))], 4) for a in np.arange(8) * math.pi / 4]
    def arco(d):
        p = [(44 + 46 * math.sin(t * math.pi) ** .8, 40 + 112 * t) for t in np.linspace(0, 1, 40)]; linha(d, p, 9); linha(d, [(44, 38), (44, 154)], 2.6); linha(d, [(20, 96), (104, 96)], 4); polig(d, [(100, 86), (118, 96), (100, 106)])
    def flechas(d):
        for dx, dy in ((-24, 8), (0, 0), (24, 8)): linha(d, [(64 + dx, 58 + dy), (64 + dx * .5, 146)], 4.5); polig(d, [(64 + dx, 36 + dy), (73 + dx, 60 + dy), (55 + dx, 60 + dy)]); polig(d, [(64 + dx * .5, 128), (73 + dx * .5, 138), (73 + dx * .5, 158), (64 + dx * .5, 148), (55 + dx * .5, 158), (55 + dx * .5, 138)])
    def elmo(d): d.pieslice([24 * k, 40 * k, 104 * k, 132 * k], 180, 360, fill=255); polig(d, [(24, 84), (104, 84), (104, 122), (90, 142), (76, 146), (72, 112), (56, 112), (52, 146), (38, 142), (24, 122)]); apaga(d, [(24, 92), (104, 92)], 3.4); apaga(d, [(64, 42), (64, 88)], 3); polig(d, [(60, 24), (68, 24), (70, 44), (58, 44)])
    def peitoral(d): polig(d, [(34, 40), (50, 34), (56, 46), (72, 46), (78, 34), (94, 40), (118, 60), (108, 88), (96, 82), (98, 152), (64, 162), (30, 152), (32, 82), (20, 88), (10, 60)]); apaga(d, [(64, 50), (64, 156)], 3); apaga(d, [(34, 122), (94, 122)], 4); apaga(d, [(40, 62), (60, 82)], 2.6); apaga(d, [(88, 62), (68, 82)], 2.6)
    def calca(d): polig(d, [(34, 30), (94, 30), (104, 164), (72, 164), (64, 78), (56, 164), (24, 164)]); apaga(d, [(32, 46), (96, 46)], 3.6); apaga(d, [(26, 146), (57, 146)], 3); apaga(d, [(71, 146), (102, 146)], 3); bola(d, 64, 38, 5, 0)
    def luvas(d):
        polig(d, [(42, 148), (38, 104), (30, 92), (88, 92), (86, 148)]); [linha(d, [(38 + i * 14.5, 98), (36 + i * 15.6, 58 - (8 if i in (1, 2) else 0))], 13) for i in range(4)]; linha(d, [(84, 108), (106, 80)], 13)
        [bola(d, 36 + i * 15.6, 57 - (8 if i in (1, 2) else 0), 6.4) for i in range(4)]; bola(d, 106.5, 79.5, 6.4); apaga(d, [(38, 128), (90, 128)], 3.6)
    def botas(d):
        for dx in (0, 46): polig(d, [(16 + dx, 40), (46 + dx, 40), (46 + dx, 112), (66 + dx, 128), (68 + dx, 146), (16 + dx, 146)])
        for dx in (0, 46): apaga(d, [(12 + dx, 54), (48 + dx, 54)], 3.4); apaga(d, [(14 + dx, 137), (70 + dx, 137)], 3)
        apaga(d, [(64, 38), (64, 112), (70, 118), (70, 150)], 3)
    def frasco(d):
        bola(d, 64, 122, 46); polig(d, [(48, 50), (80, 50), (80, 90), (48, 90)], [(38, 44), (90, 44), (90, 58), (38, 58)], [(50, 18), (78, 18), (75, 40), (53, 40)])
        apaga(d, [(44, 78), (84, 78)], 3.4); apaga(d, [(24, 112), (104, 112)], 3.4); apaga(d, [(40, 130), (46, 144), (56, 152)], 4)
    for i, f in enumerate((elmo, peitoral, calca, luvas, botas, espada, segunda, arco, flechas, frasco)):
        im = Image.new('L', (cw * 4, ch * 4)); f(ImageDraw.Draw(im)); m = np.asarray(im.resize((cw, ch), Image.Resampling.LANCZOS), 'f') / 255
        h = -np.asarray(Image.fromarray(m * 255).convert('L').filter(ImageFilter.GaussianBlur(1.6 * F)), 'f') / 255 * 5 * F; gy, gx = np.gradient(h); l = np.clip((gx * .46 + gy * .66) * -.55, -1, 1)
        claro = np.clip(l, 0, 1) * .75; escuro = np.clip(-l, 0, 1) * .8; al = np.clip(m * .26 + claro * .8 + escuro, 0, 1); tom = (np.array((.36, .52, .54))[None, None] * (m * .26)[..., None] + np.array((.80, .82, .72)) * (claro * .8)[..., None]) / np.maximum(al, 1e-4)[..., None]
        folha.paste(Image.fromarray((np.clip(np.concatenate([tom, al[..., None]], -1), 0, 1) * 255).astype('uint8'), 'RGBA'), (i % 5 * cw, i // 5 * ch))
    folha.save(SAIDA / 'vazios.png', optimize=True)


SAIDA.mkdir(parents=True, exist_ok=True); vazios()
