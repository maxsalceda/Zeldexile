"""Junta as árvores prontas no que o jogo lê.  python arv_junta.py <pasta>
Resources/Models/Nature/arvores.bytes (formas e cartões, lidos por ModelledTree.cs) e Resources/Textures/arvores_folhas, _casca, _relevo.png.
Cores guardadas em relação à média de cada árvore (0,5 = a média): o jogo escolhe a cor da espécie, o modelo dá a variação."""
import sys, struct, os, numpy as np
from PIL import Image
from arv_lista import MODELOS, FOLHAS, CASCAS, MEIO
W = sys.argv[1]; R = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../..', 'Zeldexile/Assets/Zeldexile/Resources')); T = 4096
eixo = lambda V: np.asarray(V, np.float32)[:, [0, 2, 1]]                       # Blender -> Unity; os triângulos viram do avesso junto
def le(vol, lo, q, P):
    g = np.clip((P - lo) / q - .5, 0, np.array(vol.shape) - 1.001); i = g.astype(int); f = g - i; r = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1): r = r + vol[i[:, 0] + a, i[:, 1] + b, i[:, 2] + c] * np.abs(1 - a - f[:, 0]) * np.abs(1 - b - f[:, 1]) * np.abs(1 - c - f[:, 2])
    return r
def relativa(A, m, claro=1., desvio=.16):
    """A cor em relação à média: o claro e o escuro inteiros, e só um pouco do desvio de matiz (dividir canal por canal inventa azul em folha vermelha)."""
    A = np.asarray(A, np.float32); m = np.asarray(m, np.float32); l = np.maximum(A.mean(-1, keepdims=True), 1e-3); r = l / m.mean(); return (1 + (np.clip(r, .3, 2.2) - 1) * claro) * (1 + np.clip((A / l - m / m.mean()) * .5, -desvio, desvio))
saida = bytearray()
def poe(*x): saida.extend(struct.pack('<%di' % len(x), *x))
def reais(A): saida.extend(np.asarray(A, '<f4').tobytes())
def texto(s): b = s.encode(); poe(len(b)); saida.extend(b)
def malha(V, N, X, F):                                                       # X: o que cada ponto leva (pintura, cor ou luz)
    poe(len(V), len(F), X.shape[1]); reais(eixo(V - [0, 0, afunda])); reais(eixo(N)); reais(X); saida.extend(F[:, ::-1].astype('<i4').tobytes())
def cheia(im, val):                                                            # estende a cor para fora do recorte: a beira não escurece nas versões menores
    A = np.where(val[..., None], im, 0).astype(np.float32); w = val.astype(np.float32); tem = val.copy(); m = A.sum((0, 1)) / w.sum()
    for r in (1, 2, 4, 8, 16, 32, 64):
        B, y = A.copy(), w.copy()
        for x in (0, 1):
            for p in (r, -r): B += np.roll(B, p, x); y += np.roll(y, p, x)
        g = ~tem & (y > 0); A[g] = B[g] / y[g][:, None]; w[g] = 1; tem |= g
    A[~tem] = m; return A
def ramalho(raminhos, semente, miudo):
    """Uma ramada feita de muitos raminhos do modelo, menores: nos modelos cada folha tem um palmo da árvore, aqui ela tem o tamanho de folha."""
    g = np.random.default_rng(semente); N = 1024; M = 1500; tela = Image.new('RGBA', (M, M)); L = []; fase = g.random(3) * 6.28; tenta = 0
    while len(L) < 60 and tenta < 4000:
        tenta += 1; x, y = g.uniform(-1, 1, 2); r = np.hypot(x, y * .94); t = np.arctan2(x, y); borda = .80 - .55 * miudo + .15 * np.cos(3 * t + fase[0]) + .12 * np.cos(5 * t + fase[1])
        if r < borda and all(np.hypot(x - a, y - b) > miudo * .50 for a, b, _ in L): L.append((x, y, r))
    L.sort(key=lambda p: -p[2] + g.uniform(-.12, .12))                       # os da beira ficam atrás, os do meio na frente
    for i, (x, y, r) in enumerate(L):
        im = raminhos[g.integers(len(raminhos))]; lado = int(N * miudo * g.uniform(.88, 1.14)); a = im.resize((lado, lado), Image.LANCZOS); a = a.transpose(Image.FLIP_LEFT_RIGHT) if g.random() < .5 else a
        c = np.asarray(a).astype(np.float32); h = 1 - np.arange(lado)[:, None] / lado; u = np.abs(np.arange(lado)[None] / lado * 2 - 1); c[..., 3] *= u < .14 + h * 1.7 - .10 * np.cos(u * 23)      # o pé do raminho afina, sem corte reto
        c[..., :3] *= .74 + .34 * i / len(L) + g.uniform(-.05, .05); a = Image.fromarray(np.clip(c, 0, 255).astype(np.uint8), 'RGBA')
        a = a.rotate(np.degrees(-np.arctan2(x, y + .75)) + g.uniform(-38, 38), Image.BICUBIC, expand=True); tela.alpha_composite(a, (int(M / 2 + x / 2 * N - a.width / 2), int(M / 2 - y / 2 * N - a.height / 2)))
    m = np.asarray(tela)[..., 3] > 100; h, u = (np.where((m.mean(e) > .004))[0] for e in (1, 0)); caixa = (u[0] - 14, h[0] - 14, u[-1] + 14, h[-1] + 14)      # a ramada enche a célula
    return np.asarray(tela.crop(caixa).resize((512, 512), Image.LANCZOS)).astype(np.float32)
folhas = np.zeros((T, T, 4), np.uint8); casca = np.full((T, T, 4), 128, np.uint8); relevo = np.full((T, T, 3), 128, np.uint8)
for j, nome in enumerate(FOLHAS):
    im = np.asarray(Image.open(f'{W}/{nome}_ramada.png')).astype(np.float32)
    raminhos = [Image.fromarray(im[:, k * 512:(k + 1) * 512].astype(np.uint8), 'RGBA') for k in range(4)]; raminhos = [r for r in raminhos if (np.asarray(r)[..., 3] > 100).mean() > .1]
    for k in range(4):
        c = ramalho(raminhos, j * 4 + k, MODELOS[nome].get('miudo', .40)); val = c[..., 3] > 100; m = c[val][:, :3].mean(0); x, y = (j % 2) * 2048 + k * 512, (j // 2) * 512
        # Tira um pouco do contraste do original: a ramada se lê como mancha pintada, não como foto.
        rel = relativa(cheia(c[..., :3], val), m, .9); a = c[..., 3].copy(); a[:3] = a[-3:] = 0; a[:, :3] = a[:, -3:] = 0
        folhas[y:y + 512, x:x + 512, :3] = np.clip(rel * 127.5, 0, 255); folhas[y:y + 512, x:x + 512, 3] = a
poe(len(MODELOS)); resumo = []; afunda = 0
for nome, cfg in MODELOS.items():
    afunda = cfg.get('enterra', 0)                                           # quanto do pé fica debaixo da terra
    l = np.load(f'{W}/{nome}_lenho.npz'); f = np.load(f'{W}/{cfg.get("de", nome)}_folha.npz'); x0, y0, lado = CASCAS[nome]; texto(nome); E = l['EMIT'].astype(np.float32); cm = np.median(E.reshape(-1, 3), 0); lum = cm.mean(); tom = np.clip(.4 + .6 * cm / lum - [.4 * -.16, 0, .4 * .16], .7, 1.3); reais(tom / tom.mean() * np.clip(lum, .30, .52)); reais(f['media']); poe(FOLHAS.index(cfg.get('folha', nome)) if not cfg.get('seco') else -1)
    E = relativa(E, cm, 1, .10); A = l['AO'].astype(np.float32)[..., :1]; N = l['NORMAL'].astype(np.float32)[..., [0, 2, 1]]; N = (N - .5) * 2; N /= np.maximum(np.linalg.norm(N, axis=-1, keepdims=True), 1e-3)
    def poeimg(A, C, D):
        im = Image.fromarray((np.clip(A, 0, 1) * 255).astype(np.uint8)); C[y0:y0 + lado, x0:x0 + lado, D] = np.asarray(im.resize((lado, lado), Image.LANCZOS) if lado != 1024 else im).reshape(lado, lado, -1)
    poeimg(E * .5, casca, slice(0, 3)); poeimg(A[..., 0], casca, slice(3, 4)); poeimg(N * .5 + .5, relevo, slice(0, 3)); n = []
    for j in (0, 1):                                                         # com pintura: um ponto para cada lugar da pintura
        F, U = l[f'lenho{j}_F'], l[f'lenho{j}_U'].reshape(-1, 2); k = np.c_[F.ravel(), np.round(U * 8192).astype(int)]; u, i, inv = np.unique(k, axis=0, return_index=True, return_inverse=True); v = F.ravel()[i]; uv = U[i] % 1.0000001
        malha(l[f'lenho{j}_V'][v], l[f'lenho{j}_N'][v], np.c_[(x0 + uv[:, 0] * lado) / T, 1 - (y0 + (1 - uv[:, 1]) * lado) / T], inv.reshape(-1, 3)); n.append(len(F))
    malha(l['lenho2_V'], l['lenho2_N'], relativa(l['lenho2_C'], cm, 1, .10), l['lenho2_F']); n.append(len(l['lenho2_F']))
    for j in (3, 4): v = l[f'lenho{j}_V']; malha(v, l[f'lenho{j}_N'], np.ones((len(v), 3)), l[f'lenho{j}_F']); n.append(len(l[f'lenho{j}_F']))
    poe(0 if cfg.get('seco') else 1)
    if cfg.get('seco'): resumo.append((nome, n)); continue
    ceu, lo, q = f['vol_ceu'], f['vol_lo'], float(f['vol_q']); c = f['perto_ceu']; a, b = np.percentile(c, 4), np.percentile(c, 96); luz = lambda s, z: np.clip(.72 * np.clip((s - a) / (b - a), 0, 1) + .28 * (z * .5 + .5), 0, 1)
    for x, fora, ganho in (('miolo0', .02, (.62, -.10)), ('miolo2', .02, (.62, -.10)), ('casco3', .05, (1.2, -.05)), ('casco4', .07, (1.2, -.05))):
        V, N = l[x + '_V'], l[x + '_N']; e = luz(le(ceu, lo, q, V + N * fora), N[:, 2]) * ganho[0] + ganho[1]; malha(V, N, np.clip(e, 0, 1)[:, None], l[x + '_F']); n.append(len(l[x + '_F']))
    m = f['media']
    for camada in ('perto', 'colado', 'meio'):
        g = {k: f[f'{camada}_{k}'] for k in ('em', 'sobe', 'face', 'fora', 'tam', 'ceu', 'cor', 'rola')}; g['tam'] = g['tam'] * (MEIO if camada == 'meio' else 1); k = len(g['tam']); poe(k); rel = relativa(g['cor'], m, .6, .10)
        reais(np.c_[eixo(g['em'] - [0, 0, afunda]), eixo(g['sobe']), eixo(g['face']), eixo(g['fora']), g['tam'], luz(g['ceu'], g['fora'][:, 2]), rel, g['rola']]); n.append(k)
    resumo.append((nome, n))
open(f'{R}/Models/Nature/arvores.bytes', 'wb').write(saida); Image.fromarray(folhas).save(f'{R}/Textures/arvores_folhas.png'); Image.fromarray(casca).save(f'{R}/Textures/arvores_casca.png'); Image.fromarray(relevo).save(f'{R}/Textures/arvores_relevo.png')
for r in resumo: print(*r)
print('%.1f MB' % (len(saida) / 1e6))
