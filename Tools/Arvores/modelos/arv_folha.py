"""A copa: ramadas fotografadas do próprio modelo e o lugar de cada cartão, tirado de onde estão as folhas dele.
python arv_folha.py <nome> <pasta>   grava <nome>_folha.npz (cartões, volume) e <nome>_ramada.png (4 ramadas de 512, cor e recorte)
Medidas em alturas da árvore: pé do tronco em 0,0,0 e o alto da copa em z = 1."""
import sys, time, numpy as np
from PIL import Image, ImageFilter; Image.MAX_IMAGE_PIXELS = None
from arv_lista import MODELOS
from arv_tela import olha, cor
def un(v): return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)

class Volume:
    """Quanto há de folha em cada lugar, e quanto de céu cada lugar vê."""
    def __init__(s, P, a, q=1 / 72, folga=7):
        s.q = q; s.lo = P.min(0) - folga * q; s.n = np.ceil((P.max(0) + folga * q - s.lo) / q).astype(int); g = ((P - s.lo) / q).astype(int)
        s.bruto = np.bincount(np.ravel_multi_index(tuple(g.T), s.n), a / q ** 2, minlength=s.n.prod()).reshape(s.n).astype(np.float32); s.d = s.borra(np.minimum(s.bruto / 6, 1), 1.1)
        fundo = np.full(s.d.shape, 99., np.float32); ceu = np.zeros_like(s.d); peso = 0; rng = np.arange(26)
        for i in range(26):                    # espessura de folha até a saída, em 26 rumos
            h = 1 - 2 * (i + .5) / 26; t = i * 2.39996; r = np.sqrt(1 - h * h); e = np.array([np.cos(t) * r, np.sin(t) * r, h]); o = np.zeros_like(s.d); passo = 1.5
            for k in range(1, 40): o += s.anda(s.d, np.round(e * k * passo).astype(int)) * passo
            fundo = np.minimum(fundo, o); w = max(0, h + .35); ceu += np.exp(-o * .55) * w; peso += w
        s.fundo = fundo; s.ceu = ceu / peso; s.lisa = s.borra(s.d, 2.2); s.grad = -np.stack(np.gradient(s.lisa), -1)
    def anda(s, A, k):
        B = np.zeros_like(A); a = [slice(max(0, -x), n - max(0, x)) for x, n in zip(k, A.shape)]; b = [slice(max(0, x), n + min(0, x)) for x, n in zip(k, A.shape)]
        if all(x.stop > x.start for x in a): B[tuple(a)] = A[tuple(b)]
        return B
    def borra(s, A, sig):
        r = int(3 * sig + 1); k = np.exp(-.5 * (np.arange(-r, r + 1) / sig) ** 2).astype(np.float32); k /= k.sum()
        for e in range(3): A = sum(np.roll(A, i - r, e) * k[i] for i in range(len(k)))
        return A
    def le(s, A, P):                           # leitura trilinear
        g = (P - s.lo) / s.q - .5; i = np.clip(np.floor(g).astype(int), 0, s.n - 2); f = np.clip(g - i, 0, 1); r = 0
        for a in (0, 1):
            for b in (0, 1):
                for c in (0, 1):
                    w = np.abs(1 - a - f[:, 0]) * np.abs(1 - b - f[:, 1]) * np.abs(1 - c - f[:, 2]); v = A[i[:, 0] + a, i[:, 1] + b, i[:, 2] + c]; r = r + (v * w if v.ndim == 1 else v * w[:, None])
        return r

def espalha(P, n, rng, peso=None):
    """n pontos de P bem separados uns dos outros (o mais longe dos já escolhidos)."""
    i = [int(rng.integers(len(P)))]; d = np.full(len(P), 9., np.float32)
    for _ in range(min(n, len(P)) - 1):
        d = np.minimum(d, ((P - P[i[-1]]) ** 2).sum(1)); i.append(int(np.argmax(d if peso is None else d * peso)))
    return np.array(i)

def cartoes(vol, P, C, lenha, n, folga, rng):
    """n ramadas. folga: tamanho do cartão em vezes a distância típica entre vizinhas."""
    i = espalha(P, n, rng); c = P[i]; m = np.empty(n)
    for k in range(0, n, 256): d = ((c[k:k + 256, None] - c[None]) ** 2).sum(-1); m[k:k + 256] = np.sqrt(np.partition(d, 1, 1)[:, 1])
    passo = np.median(m); tam = passo * folga * rng.uniform(.88, 1.14, n); viz = np.empty(n, int); cores = np.empty((n, 3), np.float32)
    for k in range(0, n, 128):
        viz[k:k + 128] = ((c[k:k + 128, None] - lenha[None]) ** 2).sum(-1).argmin(1); d = ((c[k:k + 128, None] - P[None]) ** 2).sum(-1); w = np.exp(-d / (passo * 1.0) ** 2); cores[k:k + 128] = w @ C / w.sum(1, keepdims=True)
    fora = un(vol.le(vol.grad, c) + un(c - lenha[viz]) * .004 + [0, 0, .001]); ramo = c - lenha[viz]; t = un(ramo) + rng.normal(size=(n, 3)) * .55 + [0, 0, .12]; t = un(t - fora * (t * fora).sum(1, keepdims=True))
    sobe = un(t + fora * rng.uniform(.25, 1.15, n)[:, None]); face = un(fora - sobe * (fora * sobe).sum(1, keepdims=True) + 1e-4); lado = np.cross(face, sobe); g = rng.uniform(-.75, .75, n)[:, None]; face = un(face * np.cos(g) + lado * np.sin(g))
    # A ponta não passa da copa do modelo: o cartão recua para dentro até caber.
    for _ in range(8): sai = vol.le(vol.d, c + sobe * (tam * .44)[:, None]) < .2; c = c - sobe * (tam * .07 * sai)[:, None]
    ceu = vol.le(vol.ceu, c + fora * (tam * .2)[:, None]); return dict(em=c, sobe=sobe, face=face, tam=tam, fora=fora, ceu=ceu, cor=cores, rola=rng.random(n))

def ramadas(P, A, B, D, Cor, U, I, vol, lado, rng, quantas=4):
    """As ramadas mais bem recortadas do modelo: a ponta contra o vazio, o pé para baixo."""
    N = un(np.cross(B - A, D - A)); borda = np.where((vol.le(vol.fundo, P) < 1.2))[0]; pool = borda[rng.choice(len(borda), min(60000, len(borda)), replace=False)]; Q = P[pool]; cand = []; r = lado / 2
    amostra = rng.choice(len(P), min(400000, len(P)), replace=False); PA = P[amostra]
    for i in espalha(Q, 90, rng):
        c = Q[i]; fora = un(vol.le(vol.grad, c[None])[0]); perto = PA[((PA - c) ** 2).sum(1) < (1.1 * r) ** 2]
        if len(perto) < 60: continue
        c = perto.mean(0); sobe = un(fora + [0, 0, .25])
        for giro in (0, 1.05, 2.1):
            e = un(np.cross(sobe, [.3, .2, 1.])); f = np.cross(e, sobe); d = e * np.cos(giro) + f * np.sin(giro); d = d if d[2] > -.25 else -d; e = np.cross(sobe, d); q = PA[((PA - c) ** 2).sum(1) < (1.05 * r) ** 2] - c
            x, y = q @ e / r, q @ sobe / r; h = np.zeros((14, 14)); np.add.at(h, (np.clip(((y + 1) * 7).astype(int), 0, 13), np.clip(((x + 1) * 7).astype(int), 0, 13)), 1); h = h > 0
            Y, X = np.mgrid[-1:1:14j, -1:1:14j]; R = np.hypot(X, Y); aro = (R > .86) & (R < 1.02) & (Y > -.35); meio = R < .62
            cand.append((h[meio].mean() * 1.6 - h[aro].mean() * .8 + .5 * h[:7][R[:7] < .85].mean(), c, e, sobe, d))
    cand.sort(key=lambda t: -t[0]); fica = []
    for t in cand:
        if all(np.linalg.norm(t[1] - o[1]) > r * 1.3 for o in fica): fica.append(t)
        if len(fica) == quantas: break
    S = 1024; saida = []
    for nota, c, e, o, d in fica:
        rel = P - c; x, y, z = rel @ e / r, rel @ o / r, rel @ d / r; g = np.floor(P / (lado * .055)).astype(np.int64); ruido = (((g[:, 0] * 73856093) ^ (g[:, 1] * 19349663) ^ (g[:, 2] * 83492791)) % 1000) / 1000
        # O contorno é de ramada, com pontas e reentrâncias, nunca um disco: o raio muda com o rumo.
        t = np.arctan2(x, y + .55); fase = rng.random(4) * 6.28; onda = .5 + .5 * np.cos(t * 5 + fase[0]) * np.cos(t * 2.3 + fase[1]); onda = .70 + .30 * onda + .06 * np.cos(t * 13 + fase[2])
        k = np.where((np.hypot(x, (y + .55) * .66) < onda - ruido * .12) & (np.abs(z) < 1) & (np.maximum(np.abs(x), np.abs(y)) < .985))[0]; f, uv, fundo = olha(A[k], B[k], D[k], e.astype('f'), o.astype('f'), d.astype('f'), c.astype('f'), lado, S, 2.2)
        cheio = f >= 0; co = cor(I, U[k], f, uv); n = N[k][f]; n = n * np.where((n @ d)[..., None] < 0, -1, 1); luz = n @ un(d * .75 + o * .55 + e * .25)
        F = np.where(cheio, fundo, np.nan); m = np.nanpercentile(F, 96); alc = max(m - np.nanpercentile(F, 5), 1e-6); prof = np.clip((m - np.nan_to_num(F, nan=m)) / alc, 0, 1)
        co = co * (.62 + .42 * np.clip(luz, 0, 1))[..., None] * (1 - .42 * prof ** 1.2)[..., None]; saida.append((co, cheio, round(float(nota), 2)))
    return saida

def tinta(co, cheio):
    """Da foto à pintura: tapa os furinhos, junta as cores em pinceladas (Kuwahara) e estende a cor por baixo do recorte."""
    a = Image.fromarray((cheio * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.MedianFilter(5)); w = cheio.astype(np.float32); x = co * w[..., None]
    def caixa(M, r):
        M = np.pad(M, [(r + 1, r), (r + 1, r)] + [(0, 0)] * (M.ndim - 2)).cumsum(0).cumsum(1); k = 2 * r + 1; return M[k:, k:] - M[:-k, k:] - M[k:, :-k] + M[:-k, :-k]
    r = 2; s = caixa(x, r); p = caixa(w, r); s2 = caixa((co.sum(-1) / 3) ** 2 * w, r); m = s / np.maximum(p, 1e-3)[..., None]; v = s2 / np.maximum(p, 1e-3) - (m.sum(-1) / 3) ** 2; v = np.where(p > 3, v, 9); melhor = np.full(v.shape, 1e9); o = m.copy()
    for dy, dx in ((-r, -r), (-r, r), (r, -r), (r, r)):
        vv, mm = np.roll(v, (dy, dx), (0, 1)), np.roll(m, (dy, dx), (0, 1)); t = vv < melhor; melhor[t] = vv[t]; o[t] = mm[t]
    o = o * .55 + np.where(cheio[..., None], co, o) * .45; val = np.asarray(a) > 127; s, p = o * val[..., None], val.astype(np.float32); cheia = s.copy(); tem = val.copy()
    for r in (2, 6, 18, 60, 200): q, u = caixa(s, r), caixa(p, r); n = ~tem & (u > .5); cheia[n] = (q / np.maximum(u, 1e-3)[..., None])[n]; tem |= n
    im = Image.fromarray((np.clip(cheia, 0, 1) * 255).astype(np.uint8)).resize((512, 512), Image.LANCZOS); im.putalpha(a.resize((512, 512), Image.BOX)); return im

if __name__ == '__main__':
    nome, W = sys.argv[1:3]; cfg = MODELOS[nome]; T = time.time(); z = np.load(f'{W}/{nome}.npz'); V, F, C, ar, lenho = (z[k] for k in ('V', 'F', 'C', 'a', 'madeira')); I = np.asarray(Image.open(f'{W}/img_{nome}.png'))
    zc = V[F[:, 0], 2]; z0, z1 = V[:, 2].min(), V[:, 2].max(); e = 1 / (z1 - z0); k = np.where(lenho & (zc > z0 + .04 / e) & (zc < z0 + .12 / e))[0]; pe = np.median(V[F[k, 0]], 0); base = np.array([pe[0], pe[1], z0], np.float32); V = (V - base) * e * np.array([1, cfg.get('fundo', 1), 1], np.float32)
    rng = np.random.default_rng(7); k = np.where(lenho)[0]; k = k[rng.random(len(k)) < min(1, 6000 / len(k))]; lenha = V[F[k, 0]]; k = np.where(~lenho)[0]; A, B, D = (V[F[k, i]] for i in range(3)); P = (A + B + D) / 3; a = ar[k] * e * e / 2; C = C[k].astype(np.float32) / 255; U = z['U'][k]; del V, F, ar, lenho, z
    vol = Volume(P, a); print(nome, 'volume', vol.n, 'área de folha %.1f' % a.sum(), '%.0f s' % (time.time() - T), flush=True)
    # Só interessa a folha que se vê: a de dentro fica por conta do miolo escuro.
    f = vol.le(vol.fundo, P); w = a * np.exp(-f * 1.1); i = rng.choice(len(P), 26000, p=w / w.sum()); Q, QC = P[i], C[i]; out = {}
    for camada, n, folga in (('perto', cfg.get('n', 1150), cfg.get('folga', 2.75)), ('colado', cfg.get('n2', 1300), cfg.get('folga2', 2.2)), ('meio', cfg.get('n3', 420), cfg.get('folga3', 2.5))):
        for x, y in cartoes(vol, Q, QC, lenha, n, folga, rng).items(): out[f'{camada}_{x}'] = y
        print('  ', camada, n, 'tamanho %.3f' % np.median(out[camada + '_tam']), '%.0f s' % (time.time() - T), flush=True)
    m = (C * w[:, None]).sum(0) / w.sum(); L = C[i].mean(1); print('   cor média', (m * 255).astype(int), 'clara', (C[i][L > np.percentile(L, 80)].mean(0) * 255).astype(int), 'escura', (C[i][L < np.percentile(L, 25)].mean(0) * 255).astype(int), 'alcance', np.abs(Q[:, :2]).max(0).round(2), 'saia', round(float(np.percentile(Q[:, 2], 1)), 2))
    r = ramadas(P, A, B, D, C, U, I, vol, cfg.get('ramada', float(np.median(out['perto_tam'])) * 1.02), rng); folha = Image.new('RGBA', (2048, 512))
    for j, (co, cheio, nota) in enumerate(r): folha.paste(tinta(co, cheio), (j * 512, 0))
    folha.save(f'{W}/{nome}_ramada.png'); print('   ramadas', [t[2] for t in r], '%.0f s' % (time.time() - T), flush=True)
    np.savez(f'{W}/{nome}_folha.npz', media=m, base=base, escala=e, vol_d=vol.d, vol_fundo=vol.fundo, vol_ceu=vol.ceu, vol_lo=vol.lo, vol_q=vol.q, **out)
