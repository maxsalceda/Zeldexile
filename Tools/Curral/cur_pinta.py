"""Pintura do jogo a partir da cor e da sombra assadas: tira o brilho e o grão do original, junta as cores em tons limpos e recorta a sombra das dobras.
  python cur_pinta.py vaca|cavalo|boiadeiro|sela|cachorro
Lê Builds/curral/<nome>_base.png e _ao.png; grava Builds/curral/<nome>_cor.png. No alfa: 0,5 = pelo que o jogo pode tingir (vaca), 0 = o resto."""
import os, sys, numpy as np
from PIL import Image
AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.join(AQUI, '..')); from anime_texture import srgb_to_lab, lab_to_srgb, kmeans
S = os.path.abspath(os.path.join(AQUI, '..', '..', 'Builds', 'cachorro' if sys.argv[1] == 'cachorro' else 'curral')); nome = sys.argv[1]
# raio do pincel, tons, quanto cada cor vai para o tom dela, força da sombra recortada
RAIO, TONS, PLANO, SOMBRA = dict(vaca=(6, 9, .80, .55), cavalo=(3, 12, .32, .60), boiadeiro=(3, 22, .55, .40), sela=(2, 14, .32, .40), cachorro=(3, 14, .40, .50))[nome]
B = np.asarray(Image.open(f'{S}/{nome}_base.png').convert('RGB'), np.float32); A = np.asarray(Image.open(f'{S}/{nome}_ao.png').convert('L'), np.float32) / 255; H, L = A.shape
def soma(x, r): p = np.pad(x, ((r + 1, r), (r + 1, r)) + ((0, 0),) * (x.ndim - 2), 'edge').astype(np.float64).cumsum(0).cumsum(1); k = 2 * r + 1; return ((p[k:, k:] - p[:-k, k:] - p[k:, :-k] + p[:-k, :-k]) / (k * k)).astype(np.float32)
def pincel(x, r):
    """Kuwahara: cada ponto leva a média do quarto mais liso em volta dele. Tira grão e pelo fino e deixa a borda viva."""
    q = max(1, r // 2); m = soma(x, q); y = x.mean(-1); v = soma(y * y, q) - soma(y, q) ** 2; best = np.full((H, L), 1e9, np.float32); out = m.copy(); d = r - q
    for dy, dx in ((-d, -d), (-d, d), (d, -d), (d, d)): vv = np.roll(v, (dy, dx), (0, 1)); k = vv < best; best = np.where(k, vv, best); out = np.where(k[..., None], np.roll(m, (dy, dx), (0, 1)), out)
    return out
def enche(x, falta):
    """O que não foi assado (preto puro) recebe a cor de quem está em volta, do grosso para o fino."""
    if x.shape[0] <= 4 or not falta.any(): return x
    w = (~falta)[..., None].astype(np.float32); h, l = x.shape[0] // 2, x.shape[1] // 2; m = lambda y: y.reshape(h, 2, l, 2, -1).mean((1, 3)); wm = m(w); g = enche(m(x * w) / np.maximum(wm, 1e-6), wm[..., 0] == 0)
    return np.where(falta[..., None], g.repeat(2, 0).repeat(2, 1), x)
vazio = B.sum(-1) < 6; B = enche(B, vazio); C = pincel(pincel(B, RAIO), RAIO); lab = srgb_to_lab(C.astype(np.float64)); cru = srgb_to_lab(B.astype(np.float64)); peso = np.array((.22 if nome == 'vaca' else .45, 1., 1.)); fe = (lab * peso).reshape(-1, 3); ok = np.where(~vazio.ravel())[0]
c = kmeans(fe[np.random.default_rng(0).choice(ok, 50000)], TONS); rot = np.concatenate([((fe[i:i + 300000, None] - c[None]) ** 2).sum(-1).argmin(1) for i in range(0, len(fe), 300000)]).reshape(H, L); plano = lab.copy()
for j in range(TONS):
    m = (rot == j) & ~vazio
    if m.sum() < 50: continue
    g = lab[m]; plano[m] = g + (np.array((np.percentile(g[:, 0], 60), np.median(g[:, 1]), np.median(g[:, 2]))) - g) * PLANO
linha = (cru[..., 0] < 20) | (cru[..., 0] < lab[..., 0] - 9) | (cru[..., 0] > lab[..., 0] + 8); plano[linha] = cru[linha] * .7 + plano[linha] * .3        # olhos, costuras e vincos ficam
if nome == 'cachorro': vivo = np.abs(cru - lab).max(-1) > 5.; plano[vivo] = cru[vivo]        # a íris âmbar e o brilho do olho inteiros
su = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); ao = soma(A, 3)
s1, s2 = 1 - su(.60, .70, ao), 1 - su(.36, .44, ao); escuro = plano * (.80, .98, .86) + (0, 2.5, -2.)
k = (s1 * .62 + s2 * .38)[..., None] * SOMBRA * 1.35; plano = plano * (1 - np.clip(k, 0, 1)) + escuro * np.clip(k, 0, 1)
if nome in ('vaca', 'cavalo'): plano[..., 0] += 4.; plano[..., 1:] *= 1.04
alfa = np.full((H, L), 1. if nome == 'boiadeiro' else 0., np.float32)        # no morador o alfa é outra coisa: mor_corpo.py o refaz
if nome == 'vaca': croma = np.hypot(plano[..., 1], plano[..., 2]); alfa = .5 * su(20, 27, croma) * su(16, 22, plano[..., 0]) * (plano[..., 1] > 11) * su(66, 60, plano[..., 0])
rgb = lab_to_srgb(plano); Image.fromarray(np.dstack([rgb, alfa * 255]).round().clip(0, 255).astype(np.uint8)).save(f'{S}/{nome}_cor.png'); print('[cur] pintura', nome, L, 'px; alfa', round(float((alfa > .25).mean()), 3))
