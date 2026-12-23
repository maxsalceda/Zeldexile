"""Texturas do Kaya para o jogo: preenche o que fica fora das ilhas de UV.

    python Tools/Kaya/k54_texturas.py        (Python do sistema: usa PIL e numpy)

O atlas das roupas vem do Meshy com as ilhas coladas umas nas outras e, entre elas, fundo escuro e restos de outra
arte. Dois defeitos saem disso no jogo, e os dois são tratados aqui:

  1. A textura é lida com filtro e mipmaps: na borda de uma ilha o filtro mistura o vizinho, e a costura aparece como um
     risco escuro. Cada texel que nenhuma face usa recebe a cor da ilha mais próxima (pirâmide de médias, do fino ao
     grosso).
  2. Faces que fecharam furos e barras da roupa caem em trechos do atlas que nunca foram pintados como pano: no tecido
     vira um pontinho escuro ou cor de pele. Dentro da área de cada roupa, o texel que não tem cor de pano dela (REGRAS)
     é refeito com o pano em volta.

Os outros texels usados ficam exatamente como estavam.

Lê Builds/kaya/saida/kaya_*_cor.png e Builds/kaya/k53_uv.npz (os triângulos de UV de cada textura, gravados pelo
k53_exporta.py) e grava as texturas em Assets/Zeldexile/Resources/Models/Skinned.
"""
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SAI = os.path.join(RAIZ, 'Builds', 'kaya')
JOGO = os.path.join(RAIZ, 'Zeldexile', 'Assets', 'Zeldexile', 'Resources', 'Models', 'Skinned')
FOLGA = 0.75  # em texels: o filtro bilinear lê até meio texel além da borda da face


def _lum(c):
    return c[..., 0] * 0.299 + c[..., 1] * 0.587 + c[..., 2] * 0.114


# Por peça: o que, dentro da área dela no atlas, não é pano dela (fundo do atlas, marrom quase preto, ou pele de outra
# ilha). Medido na textura: a calça é sempre mais azul que vermelha, e seus traços de dobra são escuros mas azulados
# (ficam); a camisa é quase neutra e clara, com traços cinza de luminância acima de 60.
REGRAS = {
    'calca_de_algodao': lambda c: ((_lum(c) < 50) & (c[..., 0] - c[..., 2] > -2)) | (c[..., 0] - c[..., 2] > 20),
    'camisa_de_linho': lambda c: (_lum(c) < 45) | (c[..., 0] - c[..., 2] > 30),
    'cabelo': lambda c: (_lum(c) > 125) & (c[..., 0] - c[..., 2] > 45),
}
# Peças de pano liso: uma mancha pequena e solta, bem mais escura que o pano em volta, é respingo da arte gerada.
LISAS = ('calca_de_algodao', 'camisa_de_linho')


def pintas(cores, m, queda=28.0, janela=24, passo=4, maior=14, lado=10):
    """Manchas pequenas e soltas, mais escuras que a média do pano em volta (dentro da máscara).

    Os traços de dobra são pontilhados na textura: para não comer pedaços deles, os texels escuros são agrupados numa
    grade de `passo` texels (o pontilhado de um traço vira um grupo só, comprido, que fica), e só sai o grupo que cabe
    em `lado` células e tem até `maior` delas.
    """
    lum = _lum(cores).astype(np.float64)

    def caixa(a):
        c = np.cumsum(np.cumsum(np.pad(a, ((1, 0), (1, 0))), axis=0), axis=1)
        h, w = a.shape
        y0 = np.clip(np.arange(h) - janela, 0, h); y1 = np.clip(np.arange(h) + janela + 1, 0, h)
        x0 = np.clip(np.arange(w) - janela, 0, w); x1 = np.clip(np.arange(w) + janela + 1, 0, w)
        return c[y1][:, x1] - c[y0][:, x1] - c[y1][:, x0] + c[y0][:, x0]

    media = caixa(lum * m) / np.maximum(caixa(m.astype(np.float64)), 1.0)
    cand = m & (lum < media - queda)
    h, w = m.shape
    grade = cand.reshape(h // passo, passo, w // passo, passo).any(axis=(1, 3))
    # um texel de folga em volta: o pontilhado tem vãos
    grade = cresce(grade, 1)
    ys, xs = np.nonzero(grade)
    resta = set(zip(ys.tolist(), xs.tolist()))
    soltas = np.zeros_like(grade)
    while resta:
        semente = resta.pop()
        grupo = [semente]; fila = [semente]
        while fila:
            y, x = fila.pop()
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    v = (y + dy, x + dx)
                    if v in resta:
                        resta.discard(v); grupo.append(v); fila.append(v)
        gy = [g[0] for g in grupo]; gx = [g[1] for g in grupo]
        if len(grupo) <= maior * 4 and max(gy) - min(gy) < lado and max(gx) - min(gx) < lado:
            soltas[gy, gx] = True
    return cand & soltas.repeat(passo, axis=0).repeat(passo, axis=1)


def cresce(m, voltas):
    for _ in range(voltas):
        n = m.copy()
        n[1:, :] |= m[:-1, :]; n[:-1, :] |= m[1:, :]; n[:, 1:] |= m[:, :-1]; n[:, :-1] |= m[:, 1:]
        m = n
    return m


def cobertura(tri, h, w):
    """Máscara (h, w) dos texels cujo centro cai em algum triângulo, com a folga."""
    m = np.zeros((h, w), dtype=bool)
    # centro do texel (i, j) em (j + 0.5, i + 0.5); v cresce para cima na textura
    x = tri[:, :, 0] * w - 0.5
    y = (1.0 - tri[:, :, 1]) * h - 0.5
    for t in range(len(tri)):
        xs, ys = x[t], y[t]
        x0 = max(0, int(np.floor(xs.min() - FOLGA))); x1 = min(w - 1, int(np.ceil(xs.max() + FOLGA)))
        y0 = max(0, int(np.floor(ys.min() - FOLGA))); y1 = min(h - 1, int(np.ceil(ys.max() + FOLGA)))
        if x1 < x0 or y1 < y0:
            continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
        area = (xs[1] - xs[0]) * (ys[2] - ys[0]) - (xs[2] - xs[0]) * (ys[1] - ys[0])
        sinal = 1.0 if area >= 0 else -1.0
        dentro = np.ones(gx.shape, dtype=bool)
        for k in range(3):
            ax, ay = xs[k], ys[k]; bx, by = xs[(k + 1) % 3], ys[(k + 1) % 3]
            comp = max(1e-9, float(np.hypot(bx - ax, by - ay)))
            d = sinal * ((bx - ax) * (gy - ay) - (by - ay) * (gx - ax)) / comp
            dentro &= d >= -FOLGA
        m[y0:y1 + 1, x0:x1 + 1] |= dentro
    return m


def preenche(img, m, voltas=32):
    """Cada texel fora da máscara recebe a cor dos texels de dentro mais próximos.

    Perto das ilhas (até `voltas` texels) a cor cresce de vizinho em vizinho, então cada lado de um vão fica com a cor da
    sua própria ilha; o que sobra, longe de tudo, vem de uma pirâmide de médias.
    """
    h, w = m.shape
    cor = img.astype(np.float32)
    tem = m.copy()
    passos = [(-1, 0, 1.0), (1, 0, 1.0), (0, -1, 1.0), (0, 1, 1.0), (-1, -1, 0.7), (-1, 1, 0.7), (1, -1, 0.7), (1, 1, 0.7)]
    for _ in range(voltas):
        ys, xs = np.nonzero(cresce(tem, 1) & ~tem)
        if len(ys) == 0:
            break
        soma = np.zeros((len(ys), 3), dtype=np.float32)
        peso = np.zeros(len(ys), dtype=np.float32)
        for dy, dx, k in passos:
            yy = np.clip(ys + dy, 0, h - 1); xx = np.clip(xs + dx, 0, w - 1)
            v = tem[yy, xx] * np.float32(k)
            soma += cor[yy, xx] * v[:, None]
            peso += v
        ok = peso > 0
        cor[ys[ok], xs[ok]] = soma[ok] / peso[ok, None]
        tem[ys[ok], xs[ok]] = True
    if not tem.all():
        cores = [cor.astype(np.float64) * tem[:, :, None]]
        pesos = [tem.astype(np.float64)]
        while cores[-1].shape[0] > 1:
            c, p = cores[-1], pesos[-1]
            hh, ww = p.shape
            cores.append(c.reshape(hh // 2, 2, ww // 2, 2, 3).sum(axis=(1, 3)))
            pesos.append(p.reshape(hh // 2, 2, ww // 2, 2).sum(axis=(1, 3)))
        cheio = cores[-1] / np.maximum(pesos[-1], 1e-9)[:, :, None]
        for c, p in zip(cores[-2::-1], pesos[-2::-1]):
            sobe = cheio.repeat(2, axis=0).repeat(2, axis=1)
            cheio = np.where((p > 0)[:, :, None], c / np.maximum(p, 1e-9)[:, :, None], sobe)
        cor = np.where(tem[:, :, None], cor, cheio)
    return np.where(m[:, :, None], img, np.clip(np.rint(cor), 0, 255).astype(np.uint8))


def sem_franja(img, m):
    """Clareia a pintura da camisa onde o pano mais estica com o braço erguido (medido pelo k51f): a sombra do fundo da axila
    virava uma franja de riscos."""
    from k51c_pinta_maos import texels
    z = np.load(os.path.join(SAI, 'k51f_camisa.npz')); h, w = img.shape[:2]
    ids, e, _ = texels(z['uv'].astype(np.float64), z['estica'][..., None].astype(np.float64), z['p'].astype(np.float64), h)
    t = np.clip((e[:, 0] - 1.45) / 0.55, 0, 1); t = t * t * (3 - 2 * t)
    c = img[::-1].reshape(-1, 3).astype(np.float64).copy(); dela = m[::-1].reshape(-1)[ids]; ids, t = ids[dela], t[dela]
    pano = np.median(c[ids], 0); c[ids] += (np.maximum(c[ids], pano * 0.985) - c[ids]) * (0.94 * t)[:, None]
    print('[k54]    axila da camisa: %.1f%% da pintura dela clareada' % (100 * (t > 0.5).mean()))
    return np.clip(np.rint(c.reshape(h, w, 3)[::-1]), 0, 255).astype(np.uint8)


def main():
    uv = np.load(os.path.join(SAI, 'k53_uv.npz'))
    texturas = {}
    for chave in uv.files:
        nome, peca = chave.split('|')
        texturas.setdefault(nome, []).append((peca, uv[chave]))
    for nome, pecas in texturas.items():
        # as bordas pintadas pelo k51e, se houver, valem no lugar da textura original
        pintada = os.path.join(SAI, 'saida', 'bordas', nome + '.png')
        # e a anatomia do corpo, pelo k51g, em cima delas
        traco = pintada.replace('.png', '_traco.png')
        pintada = traco if os.path.exists(traco) else pintada
        img = np.asarray(Image.open(pintada if os.path.exists(pintada) else os.path.join(SAI, 'saida', nome + '.png')).convert('RGB'))
        h, w = img.shape[:2]
        pronto = np.zeros((h, w), dtype=bool)
        if nome == 'kaya_traje_cor' and os.path.exists(pintada):
            pronto = np.unpackbits(np.load(os.path.join(SAI, 'saida', 'bordas', 'traje_pintado.npz'))['m'])[:h * w].reshape(h, w).astype(bool)
        assert h == w and h & (h - 1) == 0, 'textura precisa ser quadrada, lado potência de 2'
        cores = img.astype(np.int32)
        usado = pronto.copy()                  # as faixas pintadas valem inteiras, não só onde há face
        refeito = np.zeros((h, w), dtype=bool)
        sai = img.copy()
        for peca, tri in pecas:
            m = cobertura(tri, h, w)
            usado |= m
            if peca == 'camisa_de_linho':
                img = sem_franja(img, m); cores = img.astype(np.int32); sai[m] = img[m]
            if peca not in REGRAS:
                continue
            ruim = m & REGRAS[peca](cores)
            if peca in LISAS:
                ruim |= pintas(cores, m & ~ruim)
            ruim = cresce(ruim & ~pronto, 2) & m & ~pronto
            if ruim.any():
                sai[ruim] = preenche(img, m & ~ruim)[ruim]
                refeito |= ruim
        sai = preenche(sai, usado)
        igual = usado & ~refeito
        assert (sai[igual] == img[igual]).all()
        Image.fromarray(sai).save(os.path.join(JOGO, nome + '.png'), optimize=True)
        print('[k54] %s: %d x %d, %.1f%% da textura em uso, %d texels sem cor de pano refeitos, o que sobra preenchido'
              % (nome, w, h, 100.0 * usado.mean(), int(refeito.sum())))
        if '-ver' in sys.argv:
            Image.fromarray(sai).resize((1024, 1024), Image.LANCZOS).save(os.path.join(SAI, 'fotos', '_k54_' + nome + '.jpg'), quality=88)
            if refeito.any():
                Image.fromarray((refeito * 255).astype(np.uint8)).resize((1024, 1024), Image.BOX).save(os.path.join(SAI, 'fotos', '_k54_' + nome + '_refeito.png'))
    print('[k54] pronto')


if __name__ == '__main__':
    main()
