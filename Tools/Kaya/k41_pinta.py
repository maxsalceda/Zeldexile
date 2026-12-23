"""Etapa 41: pinta as texturas finais do Kaya (roda no Python do sistema, com PIL e numpy).

  python Tools/Kaya/k41_pinta.py

- kaya_rosto_cor.png: a pintura do rosto vinda da etapa 40, limpa das sombras de mecha e desfeita na cor da pele
  nas bordas, para emendar sem marca com o resto da cabeça.
- kaya_corpo_cor.png: o atlas do corpo com a pele lisa no tom do rosto (a do Meshy vinha granulada e mais escura);
  ficam os traços finos (músculos, umbigo, unhas) e o calção.
- kaya_alpercatas_cor.png: couro com pesponto para a sola e a tira.
- kaya_traje_cor.png: a textura do modelo vestido (cabelo, camisa e calça), sem mudança.
"""
import os, json, shutil
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
Image.MAX_IMAGE_PIXELS = None

RAIZ = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
OUT = os.path.join(RAIZ, 'Builds', 'kaya')
SAIDA = os.path.join(OUT, 'saida')
MESHY = os.path.join(RAIZ, 'Art', 'Kaya', 'meshy')
os.makedirs(SAIDA, exist_ok=True)


def caixa(a, r, eixo):
    """Média móvel de raio r ao longo de um eixo, repetindo a borda."""
    if r < 1:
        return a
    pad = [(0, 0)] * a.ndim; pad[eixo] = (r + 1, r)
    c = np.cumsum(np.pad(a, pad, mode='edge'), axis=eixo, dtype=np.float64)
    n = a.shape[eixo]
    alto = np.take(c, np.arange(2 * r + 1, 2 * r + 1 + n), axis=eixo)
    baixo = np.take(c, np.arange(0, n), axis=eixo)
    return ((alto - baixo) / (2 * r + 1)).astype(np.float32)


def borra(a, sigma):
    """Desfoque quase gaussiano (três médias móveis)."""
    r = max(1, int(round(np.sqrt(sigma * sigma * 12 / 3 + 1) / 2)))
    for _ in range(3):
        a = caixa(caixa(a, r, 0), r, 1)
    return a


def degrau(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def salva(arr, nome):
    Image.fromarray((np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8)).save(os.path.join(SAIDA, nome))
    print('[k41] %s %s' % (nome, arr.shape[:2]))


# ---------- rosto ----------
d = np.load(os.path.join(OUT, 'k40_rosto.npz'))
cor, valido, cobre = d['cor'], d['valido'], d['cobre']
R = cor.shape[0]
T = np.median(cor[valido], axis=0).astype(np.float32)
print('[k41] tom da pele (sRGB):', np.round(T * 255).astype(int))
v, u = np.mgrid[0:R, 0:R].astype(np.float32)
u = (u + 0.5) / R; v = (v + 0.5) / R
du = np.abs(u - 0.5)
m_testa = degrau(v, 0.870, 0.890)                                              # acima das sobrancelhas
m_meio = (1 - degrau(du, 0.022, 0.036)) * degrau(v, 0.755, 0.780)              # sombra da franja entre as sobrancelhas
m_lado = degrau(du, 0.322, 0.350)                                              # fios pintados nas têmporas
m_boch = degrau(du, 0.250, 0.280) * (1 - degrau(v, 0.630, 0.660))              # pontas de mecha nas bochechas
fica = (1 - m_testa) * (1 - m_meio) * (1 - m_lado) * (1 - m_boch)
val = np.asarray(Image.fromarray((valido * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(9)), np.float32) / 255
a_v = degrau(borra(val, 4), 0.5, 0.9)
a_c = degrau(borra(cobre.astype(np.float32), 8), 0.62, 0.97)
alfa = (fica * a_v * a_c)[:, :, None]
rosto = T + alfa * (cor - T)
im_r = Image.fromarray((np.clip(rosto[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)).filter(ImageFilter.UnsharpMask(radius=2, percent=70, threshold=2))
im_r.save(os.path.join(SAIDA, 'kaya_rosto_cor.png'))
print('[k41] kaya_rosto_cor.png')

# ---------- atlas do corpo ----------
# O corpo inteiro é pele lisa no tom do rosto, com os poucos traços finos da pintura original (mamilos, umbigo), mais o
# calção, redesenhado com cós e barra retos (o do Meshy vinha desfiado e com rasgos).
N = 2048
a = np.load(os.path.join(OUT, 'k40_atlas.npz'))
uv, cabeca, xyz = a['uv'], a['cabeca'], a['xyz']
img = Image.open(os.path.join(MESHY, 'corpo_a_base_color.png')).convert('RGB').resize((N, N), Image.LANCZOS)
A = np.asarray(img.filter(ImageFilter.MedianFilter(3)), np.float32) / 255
del img
zf = xyz[:, :, 2].mean(1); xf = np.abs(xyz[:, :, 0]).mean(1)
af = np.linalg.norm(np.cross(xyz[:, 1] - xyz[:, 0], xyz[:, 2] - xyz[:, 0]), axis=1) / 2
m_cobre = Image.new('L', (N, N), 0); m_cab = Image.new('L', (N, N), 0); m_z = Image.new('F', (N, N), -1.0); m_reg = Image.new('L', (N, N), 0)
dc, dh, dz, dg = ImageDraw.Draw(m_cobre), ImageDraw.Draw(m_cab), ImageDraw.Draw(m_z), ImageDraw.Draw(m_reg)
px = np.stack([uv[:, :, 0] * N, (1 - uv[:, :, 1]) * N], axis=2)
for k in range(len(px)):
    p = [tuple(q) for q in px[k]]
    dc.polygon(p, fill=255, outline=255)
    h = int(255 * min(max(cabeca[k], 0), 1))
    dh.polygon(p, fill=h, outline=h)
    dz.polygon(p, fill=float(zf[k]), outline=float(zf[k]))
    if xf[k] < 0.27:
        dg.polygon(p, fill=255, outline=255)
cobre_a = np.asarray(m_cobre, np.float32) / 255
# o miolo das ilhas: a beira vem contaminada pelo fundo preto da textura original e riscava o corpo de emendas
miolo = np.asarray(m_cobre.filter(ImageFilter.MinFilter(5)), np.float32) / 255 > 0.5
w_cab = degrau(np.asarray(m_cab, np.float32) / 255, 0.3, 0.7)
zmap = np.asarray(m_z, np.float32).copy()
regiao = np.asarray(m_reg, np.float32) / 255
r, g, b = A[:, :, 0], A[:, :, 1], A[:, :, 2]
Y = 0.299 * r + 0.587 * g + 0.114 * b
# onde fica o calção: pela cor original, medida face a face
cu = np.clip((uv[:, :, 0].mean(1) * N).astype(int), 0, N - 1); cv = np.clip(((1 - uv[:, :, 1].mean(1)) * N).astype(int), 0, N - 1)
verde = (A[cv, cu, 1] > A[cv, cu, 0] * 1.1) & (xf < 0.27)
bins = np.arange(0.40, 1.15, 0.005)
tot = np.histogram(zf[xf < 0.27], bins, weights=af[xf < 0.27])[0]; ver = np.histogram(zf[verde], bins, weights=af[verde])[0]
frac = ver / np.maximum(tot, 1e-9)
meio_i = int(np.argmin(np.abs(bins - 0.85)))
i = meio_i
while i > 0 and frac[i - 1] >= 0.93:
    i -= 1
barra_z = float(bins[i]) + 0.004
i = meio_i
while i < len(frac) - 1 and frac[i + 1] >= 0.5:
    i += 1
cos_z = float(bins[i + 1])
print('[k41] calção: barra em z=%.3f, cós em z=%.3f' % (barra_z, cos_z))
# altura exata, pixel a pixel, nas faces que cruzam a barra e o cós (para a linha sair reta e não em degraus)
zmin, zmax = xyz[:, :, 2].min(1), xyz[:, :, 2].max(1)
for k in np.nonzero(((zmin < barra_z + 0.004) & (zmax > barra_z - 0.004)) | ((zmin < cos_z + 0.03) & (zmax > cos_z - 0.03)))[0]:
    p = px[k]
    x0, x1 = int(np.floor(p[:, 0].min())), int(np.ceil(p[:, 0].max())) + 1
    y0, y1 = int(np.floor(p[:, 1].min())), int(np.ceil(p[:, 1].max())) + 1
    x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, N), min(y1, N)
    if x1 <= x0 or y1 <= y0:
        continue
    gy, gx = np.mgrid[y0:y1, x0:x1].astype(np.float32) + 0.5
    v0, v1 = p[1] - p[0], p[2] - p[0]
    den = v0[0] * v1[1] - v1[0] * v0[1]
    if abs(den) < 1e-9:
        continue
    wx, wy = gx - p[0, 0], gy - p[0, 1]
    b1 = (wx * v1[1] - v1[0] * wy) / den; b2 = (v0[0] * wy - wx * v0[1]) / den; b0 = 1 - b1 - b2
    dentro_t = (b0 >= -0.02) & (b1 >= -0.02) & (b2 >= -0.02)
    zz = b0 * xyz[k, 0, 2] + b1 * xyz[k, 1, 2] + b2 * xyz[k, 2, 2]
    zmap[y0:y1, x0:x1][dentro_t] = zz[dentro_t]
calcao = degrau(zmap, barra_z - 0.0012, barra_z + 0.0012) * (1 - degrau(zmap, cos_z - 0.0012, cos_z + 0.0012)) * regiao
# pele: tom do rosto e só os traços finos
pele = (miolo & (r > g * 1.10) & (g > b * 1.03) & (r > 0.25)).astype(np.float32)
base = borra(Y * pele, 24) / np.maximum(borra(pele, 24), 1e-3)
dv = (Y / np.maximum(base, 1e-3) - 1) * (borra(pele, 1.0) > 0.98)
dv = np.sign(dv) * np.maximum(np.abs(dv) - 0.025, 0)
dv = np.clip(dv, -0.5, 0.10) * (1 - w_cab)
camada_pele = T[None, None, :] * (1 + dv)[:, :, None]
# calção: a cor original, com as dobras, num corte limpo
era_verde = (miolo & (g > r * 1.1)).astype(np.float32)
tom_calcao = np.median(A[era_verde > 0.5], axis=0)
base_v = borra(Y * era_verde, 24) / np.maximum(borra(era_verde, 24), 1e-3)
dt = (Y / np.maximum(base_v, 1e-3) - 1) * (borra(era_verde, 1.0) > 0.98)
dt = np.clip(np.sign(dt) * np.maximum(np.abs(dt) - 0.03, 0), -0.25, 0.25)
faixa = 1 - 0.14 * degrau(zmap, cos_z - 0.024, cos_z - 0.022) - 0.14 * (1 - degrau(zmap, barra_z + 0.006, barra_z + 0.008))
risco = 1 - 0.25 * np.exp(-0.5 * ((zmap - (cos_z - 0.023)) / 0.0012) ** 2)
camada_calcao = tom_calcao[None, None, :] * ((1 + dt) * faixa * risco)[:, :, None]
saida = camada_pele * (1 - calcao[:, :, None]) + camada_calcao * calcao[:, :, None]
print('[k41] atlas do corpo: %.0f%% ocupado; tom do calção %s' % (100 * cobre_a.mean(), np.round(tom_calcao * 255).astype(int)))
del A, Y, base, dv
# margem em volta das ilhas, a partir do miolo, para a emenda não puxar o fundo
dentro = miolo.astype(np.float32)
for sigma in (1.0, 2, 4, 8):
    num = np.stack([borra(saida[:, :, c] * dentro, sigma) for c in range(3)], axis=2)
    den = borra(dentro, sigma)
    novo = (den > 0.02) & (dentro < 0.5)
    saida[novo] = (num / np.maximum(den, 1e-4)[:, :, None])[novo]
    dentro[novo] = 1
saida[dentro < 0.5] = T
salva(saida, 'kaya_corpo_cor.png')
del saida

# ---------- alpercatas ----------
info = json.load(open(os.path.join(OUT, 'k30_alpercatas.json')))
S = 1024
couro, escuro, claro, ponto = (104, 74, 50), (70, 49, 33), (122, 88, 60), (176, 140, 98)
im = Image.new('RGB', (S, S), couro)
dr = ImageDraw.Draw(im)


def ret(reg, u0, v0, u1, v1):
    x0 = (reg[0] + (reg[2] - reg[0]) * u0) * S; x1 = (reg[0] + (reg[2] - reg[0]) * u1) * S
    y0 = (1 - (reg[1] + (reg[3] - reg[1]) * v1)) * S; y1 = (1 - (reg[1] + (reg[3] - reg[1]) * v0)) * S
    return [x0, y0, x1, y1]


def pesponto(reg, v, passos, grosso=3):
    for k in range(passos):
        c = ret(reg, (k + 0.2) / passos, v, (k + 0.8) / passos, v)
        dr.rectangle([c[0], c[1] - grosso / 2, c[2], c[3] + grosso / 2], fill=ponto)


reg = info['regioes']; perfil = info['tira']['perfil']
dr.rectangle(ret(reg['parede'], 0, 0, 1, 1), fill=escuro)                      # parede da sola
dr.rectangle(ret(reg['parede'], 0, perfil[4], 1, perfil[7]), fill=couro)       # topo da beirada
pesponto(reg['parede'], (perfil[5] + perfil[6]) / 2, 96)
dr.rectangle(ret(reg['parede'], 0, perfil[7], 1, 1), fill=escuro)
dr.rectangle(ret(reg['palmilha'], 0, 0, 1, 1), fill=claro)
dr.rectangle(ret(reg['fundo'], 0, 0, 1, 1), fill=escuro)
f0, f1 = info['tira']['fora']
dr.rectangle(ret(reg['tira'], 0, 0, 1, 1), fill=escuro)                        # avesso e cantos da tira
dr.rectangle(ret(reg['tira'], 0, f0, 1, f1), fill=couro)
pesponto(reg['tira'], f0 + 0.10 * (f1 - f0), 40)
pesponto(reg['tira'], f1 - 0.10 * (f1 - f0), 40)
im = im.filter(ImageFilter.GaussianBlur(0.8))
im.save(os.path.join(SAIDA, 'kaya_alpercatas_cor.png'))
print('[k41] kaya_alpercatas_cor.png')

shutil.copyfile(os.path.join(MESHY, 'teste1_traje_base_color.png'), os.path.join(SAIDA, 'kaya_traje_cor.png'))
json.dump({'pele': [float(x) for x in T]}, open(os.path.join(OUT, 'k41_tom.json'), 'w'))
print('[k41] pronto')
