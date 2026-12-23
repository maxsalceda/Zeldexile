"""O rosto desenhado do Kaya, em milímetros da ilha de UV do rosto (x a partir do meio, y para cima).

As mesmas fórmulas estão em Resources/Shaders/KayaFace.cginc, que é o que o jogo usa; aqui elas servem para ver o desenho
sem abrir o Unity:  python Tools/Kaya/kaya_rosto.py   ->  Builds/kaya/fotos/rosto_desenho.png
Mudou um lado, mude o outro.
"""
import os, sys
import numpy as np
from PIL import Image

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
LADO = 168.0          # mm do quadro da textura


def sat(x): return np.clip(x, 0.0, 1.0)
def smoothstep(a, b, x): t = sat((x - a) / (b - a)); return t * t * (3 - 2 * t)
def lerp(a, b, t): return a + (b - a) * t
def ink(d, r, aa): return (1.0 - smoothstep(r - aa, r + aa, d)) * sat(0.35 + 0.65 * r / aa)
def cor(c, t): return t[..., None] * np.array(c)
def mix(a, b, t): return a + (np.asarray(b) - a) * t[..., None]
def wash(x, y, rx, ry): return 1.0 - smoothstep(0.0, 1.0, (x / rx) ** 2 + (y / ry) ** 2)


def olho(x, y, lado, aa, pele, blink, gx, gy, effort, squeeze):
    ease = np.maximum(0, -effort); eff = np.maximum(0, effort)
    t = (x - 17.2) / 35.8; ts = np.clip(t, 1e-3, 0.999)
    seam = 30.5 + 5.8 * t
    alto = 14.0 * ts ** 0.62 * (1 - ts) ** 0.70
    baixo = 17.0 * ts ** 0.95 * (1 - ts) ** 0.50
    b = lerp(0.10 * eff + 0.22 * squeeze - 0.05 * ease, 1.0, blink)
    linha = seam - 0.70 * baixo
    cima = lerp(seam + alto + 0.35 * gy, linha, b); fundo = lerp(seam - baixo, linha, np.maximum(b, 0) * (0.35 + 0.65 * blink))
    dentro = sat((t + 0.004) * 60) * sat((1.004 - t) * 60)
    abre = smoothstep(-aa, aa, y - fundo) * (1 - smoothstep(-aa, aa, y - cima)) * dentro * (1 - smoothstep(0.90, 1.0, b))
    # pálpebra: calor em volta, dobra acima dos cílios
    grossa = (0.9 + 2.9 * smoothstep(0.0, 0.62, t)) * lerp(1.0, 0.62, sat(b))
    topo = cima + grossa
    alcance = smoothstep(-0.02, 0.10, t) * (1 - smoothstep(0.92, 1.06, t))
    c = pele * (1 - np.array([0.05, 0.13, 0.15]) * wash(x - 36, y - 36, 27, 13)[..., None])
    dobra = topo + lerp(2.1, 1.1, sat(b)); c = mix(c, [0.47, 0.27, 0.19], ink(np.abs(y - dobra), 0.30, aa) * smoothstep(0.10, 0.34, t) * (1 - smoothstep(0.86, 1.02, t)) * 0.75)
    # branco do olho, com a sombra da pálpebra
    br = mix(np.broadcast_to(np.array([0.985, 0.972, 0.955]), c.shape).copy(), [0.70, 0.66, 0.74], (1 - smoothstep(0.4, 3.6, cima - y)) * 0.75)
    br = mix(br, [0.86, 0.76, 0.74], sat(smoothstep(0.80, 1.0, t) + 1 - smoothstep(0.0, 0.14, t)) * 0.55)
    # íris
    ix = x - (34.9 + lado * 3.2 * gx); iy = (y - (32.7 + 1.7 * gy)) * 0.93; r = np.hypot(ix, iy); ang = np.arctan2(iy, ix)
    luz = smoothstep(4.5, -6.5, iy)
    ir = mix(cor([0.44, 0.235, 0.085], np.ones_like(x)), [0.985, 0.735, 0.345], luz)
    fibra = np.sin(ang * 23) * 0.5 + np.sin(ang * 37 + 1.3) * 0.5
    ir = ir * (1 + 0.09 * fibra * smoothstep(2.6, 5.0, r) * (1 - smoothstep(0.25, 0.8, aa)))[..., None]
    ir = mix(ir, [0.55, 0.30, 0.10], ink(np.abs(r - 4.35), 0.55, np.maximum(aa, 0.5)) * 0.35)
    ir = mix(ir, [0.215, 0.105, 0.055], smoothstep(6.6 - aa, 7.5 + aa, r))
    ir = mix(ir, [0.10, 0.045, 0.035], ink(np.hypot(ix, iy * 0.86), 2.95, np.maximum(aa, 0.16)))
    ir = mix(ir, [0.20, 0.10, 0.07], (1 - smoothstep(0.6, 4.4, cima - y)) * 0.70)
    hx = ix * lado                                      # o brilho fica do mesmo lado nos dois olhos
    b1 = ink(np.hypot((hx + 2.7) * 0.95, (iy - 2.75) * 1.05), 1.62, aa); b2 = ink(np.hypot(hx - 2.9, iy + 3.2), 0.78, aa)
    ir = mix(ir, [1, 1, 1], b1); ir = mix(ir, [1.0, 0.95, 0.80], b2 * 0.85)
    c = mix(c, mix(br, ir, ink(r, 7.9, aa)), abre); brilho = (b1 + 0.6 * b2) * abre * ink(r, 7.9, aa)
    # contorno de baixo, dos cílios e a ponta de fora
    tinta = [0.115, 0.062, 0.052]
    c = mix(c, [0.36, 0.17, 0.12], ink(np.abs(y - fundo + 0.10), 0.16 + 0.42 * smoothstep(0.45, 1.0, t), aa) * dentro * (0.35 + 0.55 * smoothstep(0.35, 0.85, t)) * (1 - 0.6 * blink))
    canto = x - 52.2; sobe = lerp(37.12 + 0.35 * gy, 34.45, b) + canto * lerp(0.62, 0.34, sat(b)); fim = sat(1 - canto / 5.4) ** 1.3
    banda = np.where(canto > 0, np.maximum(np.abs(y - (sobe + grossa * 0.5)) - grossa * 0.5 * fim, canto - 5.4), np.maximum(cima - y, y - topo))
    banda = np.maximum(banda, (16.6 - x) * 0.8)
    c = mix(c, tinta, 1 - smoothstep(-aa, aa, banda))
    fio = ink(np.abs(y - (33.6 + (x - 50.6) * 0.62 - 1.2 * blink)), 0.50 * sat((56.0 - x) / 4.0), aa) * smoothstep(50.4, 51.4, x) * (x < 56)
    return mix(c, tinta, fio), brilho


def sobrancelha(x, y, lado, aa, c, effort, arch, squeeze, blink):
    ease = np.maximum(0, -effort); eff = np.maximum(0, effort)
    s = (x - 8.6 + 1.1 * eff) / 48.4; ss = np.clip(s, 0, 1); inner = 1 - smoothstep(0.0, 0.62, ss)
    meio = 45.4 + 20.0 * ss - 7.8 * ss * ss + (1.5 * ease - 2.7 * eff) * inner + 0.6 * ease + 1.5 * arch * lado - 1.3 * squeeze - 0.5 * blink
    h = 4.05 * (1 - ss ** 2.4) ** 0.85 * (0.80 + 0.20 * smoothstep(0.0, 0.16, ss)) + 0.05
    q = y - meio
    fio = x * 0.80 - q * 0.62 + 0.9 * np.sin(x * 0.31)         # fios inclinados para fora, de larguras diferentes
    ponta = np.abs((fio * 0.43) % 1.0 - 0.5) * 2; ponta = ponta * ponta * (0.55 + 0.45 * np.sin(np.floor(fio * 0.43) * 2.4))
    borda = np.abs(q) - h + ponta * lerp(0.85, 0.22, ss) * (1 - smoothstep(0.3, 1.0, aa))
    d = np.maximum(borda, np.maximum(1.4 - s * 48.4 + 0.10 * (q - 0.8) ** 2 + 0.30 * q + ponta * 1.6, (s - 1) * 48.4))
    m = 1 - smoothstep(-aa, aa, d)
    base = mix(cor([0.135, 0.078, 0.060], np.ones_like(x)), [0.225, 0.130, 0.095], smoothstep(-0.5, 0.9, q / np.maximum(h, 0.3)))
    base = base * (1 + 0.10 * np.sin(fio * 5.4) * (1 - smoothstep(0.2, 0.6, aa)))[..., None]
    return mix(c, base, m)


def boca(x, y, lado, aa, c, abre, effort):
    ease = np.maximum(0, -effort); eff = np.maximum(0, effort)
    larg = 22.6 + 1.6 * ease - 1.6 * eff - 2.4 * abre; u = x / larg; k = u * u
    sorri = 1.0 + 1.6 * ease - 1.5 * eff + 0.35 * lado * ease
    alto = -28.9 + sorri * k * (0.7 + 0.3 * k) + 0.4 * abre + 0.16 * wash(x - 4.2, 0 * x, 4.2, 1.0)
    baixo = alto - abre * 7.2 * sat(1 - k) ** 0.75
    dentro_x = 1 - smoothstep(1 - np.maximum(aa / larg, 0.02), 1 + np.maximum(aa / larg, 0.02), u)
    c = mix(c, c * [0.86, 0.70, 0.66], sat(1 - k) * ink(np.abs(y - alto - 1.3 * sat(1 - k)), 1.0, np.maximum(aa, 1.1)) * 0.55)
    labio = wash(x, y - baixo + 3.1, 13.5, 3.0); c = mix(c, c * [0.96, 0.80, 0.76], labio * 0.52)
    c = mix(c, c * [0.84, 0.72, 0.68], (1 - smoothstep(-0.5, 0.5, np.maximum(y - baixo + 9.4 + 0.004 * x * x, -(y - baixo + 12.6 - 0.030 * x * x)))) * (1 - smoothstep(7.0, 10.0, x)) * 0.62)
    esp = lerp(0.60, 0.34, k * u)
    fora = np.maximum(y - alto, baixo - y) - esp
    funda = (1 - smoothstep(-aa, aa, fora)) * dentro_x
    dentro = mix(cor([0.27, 0.085, 0.075], np.ones_like(x)), [0.70, 0.30, 0.27], sat(abre * 1.4) * smoothstep(1.0, -1.6, y - baixo - 2.2 * abre) * (abre > 0.05))
    dentro = mix(dentro, [0.97, 0.94, 0.90], smoothstep(0.30, 0.55, abre) * (1 - smoothstep(-aa, aa, alto - y - 1.9 * abre)) * (1 - smoothstep(0.62, 0.86, u)) * (y < alto - esp * 0.4))
    traco = np.maximum(ink(np.abs(y - alto), esp, aa), ink(np.abs(y - baixo), esp * 0.85, aa)) * dentro_x
    c = mix(c, dentro, funda); c = mix(c, [0.265, 0.115, 0.085], traco)
    return mix(c, c * [0.80, 0.66, 0.60], wash(x - larg + 0.3, y - alto + 0.2, 1.9, 1.7) * 0.8)


def nariz(x, y, lado, aa, c):
    c = mix(c, c * [0.83, 0.70, 0.66], (1 - smoothstep(-0.45, 0.45, np.maximum(y + 6.4 + 0.035 * x * x, -(y + 10.2 - 0.045 * x * x)))) * (1 - smoothstep(5.4, 8.2, x)) * 0.80)
    c = mix(c, [0.44, 0.235, 0.165], ink(np.abs(y + 7.0 + 0.11 * (x - 5.0) ** 2 - 0.10 * (x - 5.0)), 0.40, np.maximum(aa, 0.2)) * (1 - smoothstep(1.2, 3.2, np.abs(x - 5.0))) * 0.75)
    return c * (1 + np.array([0.030, 0.045, 0.050]) * wash(x + 0.8 * lado, y + 1.2, 2.4, 3.4)[..., None])


def rosto(px, blink=0., gx=0., gy=0., effort=-0.3, abre=0., arch=0., squeeze=0., flush=0., janela=(-66, 66, -52, 70)):
    x0, x1, y0, y1 = janela; w = int((x1 - x0) * px); h = int((y1 - y0) * px)
    X, Y = np.meshgrid(x0 + (np.arange(w) + 0.5) / px, y1 - (np.arange(h) + 0.5) / px); aa = np.full_like(X, 0.6 / px)
    lado = np.where(X > 0, 1.0, -1.0); q = np.abs(X)
    c = np.broadcast_to(np.array([193.5, 137.5, 105.0]) / 255, X.shape + (3,)).copy()
    c = c * (1 - np.array([0.0, 0.10, 0.09]) * (wash(q - 36, Y - 14, 21, 10) * (0.22 + 0.8 * flush))[..., None])
    e, _ = olho(q, Y, lado, aa, c, blink, gx, gy, effort, squeeze)
    c = np.where((Y > 18)[..., None], e, c); c = sobrancelha(q, Y, lado, aa, c, effort, arch, squeeze, blink)
    c = np.where((Y < -18)[..., None], boca(q, Y, lado, aa, c, abre, effort), c)
    return nariz(q, Y, lado, aa, c)


if __name__ == '__main__':
    casos = [dict(), dict(blink=0.5), dict(blink=1.0), dict(gx=0.9, gy=0.3, arch=0.8), dict(effort=1.0, abre=0.25, squeeze=0.4), dict(effort=-0.6, abre=0.9)]
    ims = [Image.fromarray((np.clip(rosto(5.0, **k), 0, 1) * 255).astype(np.uint8)) for i, k in enumerate(casos)]
    W, H = ims[0].size; o = Image.new('RGB', (W * 3, H * 2))
    for i, im in enumerate(ims): o.paste(im, (i % 3 * W, i // 3 * H))
    o.save(os.path.join(RAIZ, 'Builds', 'kaya', 'fotos', 'rosto_desenho.png')); print(o.size)
