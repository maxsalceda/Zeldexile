"""Do meio.pkl (peças de corpo e roupa já na forma certa) ao arquivo do jogo: UV, pintura, malha com formas e pesos, versões de longe, a couraça no suporte e a exportação. Usado por jorge_noite.py."""
import json, os, pickle, shutil, time
import bpy
import numpy as np
import jorge_panos as R, jorge_malha as M, jorge_pose as JP, jorge_caimento as KC
from jorge_corpo import suave, uni, vizinhos, alisa
T = 2048        # a metade esquerda da textura, quadrada; a direita é a face, intocada
ESC, SOLA = (.120, .160, .245), None        # ESC: o avesso da túnica, na sombra (preto lia como furo)
MAD = (.46, .33, .22)
lum = lambda c: (c @ np.array((.3, .59, .11)))[..., None]


def ilhas(F, uv):
    """Número da ilha de UV de cada face: faces que dividem uma aresta com a mesma UV nos dois lados."""
    n = len(F); ch = {}; pai = np.arange(n); k = np.round(uv, 5); K = np.concatenate([F[..., None], k], 2)
    def raiz(i):
        while pai[i] != i: pai[i] = pai[pai[i]]; i = pai[i]
        return i
    for i, f in enumerate(map(lambda x: [tuple(y) for y in x], K.tolist())):
        for a in range(3):
            e = (f[a], f[(a + 1) % 3]); e = e if e[0] < e[1] else e[::-1]
            if e in ch: x, y = raiz(i), raiz(ch[e]); pai[max(x, y)] = min(x, y)
            else: ch[e] = i
    return np.unique([raiz(i) for i in range(n)], return_inverse=True)[1]


def em_malha(P, F, uv=None):
    o = R.malha('tmp', P, F); R.ativa(o); u = o.data.uv_layers.new(name='UVMap')
    if uv is not None: u.data.foreach_set('uv', uv.astype(np.float32).ravel())
    return o


def tira(o): u = np.zeros(len(o.data.loops) * 2, np.float32); o.data.uv_layers[0].data.foreach_get('uv', u); me = o.data; bpy.data.objects.remove(o); bpy.data.meshes.remove(me); return u.reshape(-1, 3, 2).astype(float)


def em_metros(P, F, uv, isl):
    """Cada ilha com um metro de pano para cada unidade de UV."""
    X, a3 = P[F], None; a3 = np.linalg.norm(np.cross(X[:, 1] - X[:, 0], X[:, 2] - X[:, 0]), axis=1); d = lambda i: uv[:, i] - uv[:, 0]; a2 = np.abs(d(1)[:, 0] * d(2)[:, 1] - d(1)[:, 1] * d(2)[:, 0]); r = np.sqrt(np.bincount(isl, a3) / np.maximum(np.bincount(isl, a2), 1e-12)); return uv * r[isl][:, None, None]


def abre(p):
    """UV em metros de uma peça: pronta, por grupos ou por ângulo."""
    P, F = p['P'], p['F']
    if p['uvv'] is not None: return np.array(p['uvv'], float)
    if p['grupo'] is not None:        # cada grupo é uma peça de costura: vértices próprios, aberto por ângulo
        U = np.zeros((len(F), 3, 2))
        for g in np.unique(p['grupo']):
            k = p['grupo'] == g; f, i = M.compacta(F[k]); o = em_malha(P[i], f); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.unwrap(method='ANGLE_BASED', margin=.001); bpy.ops.object.mode_set(mode='OBJECT'); U[k] = tira(o)
    else: o = em_malha(P, F); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=np.radians(60), island_margin=.002); bpy.ops.object.mode_set(mode='OBJECT'); U = tira(o)
    return em_metros(P, F, U, ilhas(F, U))


def arruma(L, margem=.0022):
    """Empacota no quadrado 0..1 todas as ilhas: L = lista de (F, uv em unidades relativas). Devolve as UV novas."""
    Vs, Fs, Us, n = [], [], [], 0
    for F, U in L:
        ch = np.round(np.concatenate([F[..., None], U], 2).reshape(-1, 3), 6); _, inv = np.unique(ch, axis=0, return_inverse=True); q = np.zeros((inv.max() + 1, 3)); q[inv, :2] = U.reshape(-1, 2); q[:, 2] = np.arange(len(q)) * 1e-6; Vs.append(q); Fs.append(inv.reshape(-1, 3) + n); Us.append(U); n += len(q)
    o = em_malha(np.concatenate(Vs), np.concatenate(Fs), np.concatenate(Us)); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method='FRACTION', margin=margem, shape_method='CONCAVE'); bpy.ops.object.mode_set(mode='OBJECT'); U = tira(o); r = []; k = 0
    for F, _ in L: r.append(U[k:k + len(F)]); k += len(F)
    return r


def menos(P, F, U, alvo):
    """Menos triângulos levando a UV junto: as beiradas das ilhas só encurtam ao longo delas, e as costuras pintadas continuam inteiras de longe."""
    P = P.copy(); F, (U,), _ = M.enxuga(P, F, [U], alvo, np.zeros(len(P), bool), nos=True); F, _, P = M.compacta(F, P); return P, F, U


def le_img(c): i = bpy.data.images.load(c); i.alpha_mode = 'CHANNEL_PACKED'; i.colorspace_settings.name = 'Non-Color'; W, H = i.size; p = np.zeros(W * H * 4, np.float32); i.pixels.foreach_get(p); bpy.data.images.remove(i); return p.reshape(H, W, 4)
def grava_img(p, c): H, W = p.shape[:2]; i = bpy.data.images.new('sai', W, H, alpha=True); i.alpha_mode = 'CHANNEL_PACKED'; i.colorspace_settings.name = 'Non-Color'; i.pixels.foreach_set(p.astype(np.float32).ravel()); i.filepath_raw = c; i.file_format = 'PNG'; i.save(); bpy.data.images.remove(i)


def afim(a, b): X = np.c_[a, np.ones(len(a))]; return np.linalg.lstsq(X, b, rcond=None)[0]


def amostra(img, uv):
    H, W = img.shape[:2]; x, y = uv[:, 0] * W - .5, uv[:, 1] * H - .5; i, j = np.floor(x).astype(int), np.floor(y).astype(int); f, g = (x - i)[:, None], (y - j)[:, None]; q = lambda a, b: img[np.clip(b, 0, H - 1), np.clip(a, 0, W - 1)]
    return (q(i, j) * (1 - f) + q(i + 1, j) * f) * (1 - g) + (q(i, j + 1) * (1 - f) + q(i + 1, j + 1) * f) * g


def costura(P1, l1, P2, l2, C):
    """Faixa de triângulos entre duas voltas em torno do pescoço; os índices da segunda vêm somados a len(P1)."""
    an = lambda P: np.arctan2(P[:, 0] - C[0], -(P[:, 1] - C[1])); a1, a2 = an(P1[l1]), an(P2[l2]); o1, o2 = l1[np.argsort(a1)], l2[np.argsort(a2)] + len(P1); g1, g2 = np.append(np.sort(a1), a1.min() + 2 * np.pi), np.append(np.sort(a2), a2.min() + 2 * np.pi); i = j = 0; F = []; n1, n2 = len(o1), len(o2)
    while i < n1 or j < n2:
        if j >= n2 or i < n1 and g1[i + 1] <= g2[j + 1]: F.append((o1[i], o2[j % n2], o1[(i + 1) % n1])); i += 1
        else: F.append((o1[i % n1], o2[j], o2[(j + 1) % n2])); j += 1
    F = np.array(F); X = np.concatenate([P1, P2])[F]; n = np.cross(X[:, 1] - X[:, 0], X[:, 2] - X[:, 0]); return F[:, ::-1] if (n * (X.mean(1) - C)).sum() < 0 else F


def forro(p, alvos, manchas, extra=0.):
    """O avesso perto de cada abertura: anéis que saem da própria beirada, sobem por dentro do pano e se fecham na peça de baixo (calça, perna ou colo). A beira de cima é uma curva limpa e nada fica vazado.
    A cor é a do pano na sombra, e a normal olha para baixo: o avesso nunca acende mais que o direito."""
    P, F, N = p['P'], p['F'], p['N']; S = M.Sup(P, F, N=N, W=p['W']); R_ = []
    for l in M.laco(F):
        for c in p['forro']:
            if not c['z'][0] < P[l, 2].mean() < c['z'][1] or len(l) < 6: continue
            X = P[l]; n = N[l]; t = np.roll(X, -1, 0) - np.roll(X, 1, 0); g = uni(np.cross(n, t)); barra = c['z'][1] < 1.2
            for _ in range(6): g = uni(g * .5 + (np.roll(g, 1, 0) + np.roll(g, -1, 0)) * .25)
            aneis = [(X, p['W'][l], n)]; tP, tF, tN, tW = alvos[c['alvo']]; perna = abs(X[:, 0].mean()) > .08; lado = np.sign(X[:, 0].mean()); f_ = tF[(tP[tF][..., 0] * lado > .03).all(1)] if perna else tF; T = M.Sup(tP, f_, N=tN, W=tW); S = M.Sup(P, F[(P[F][..., 0] * lado > .03).all(1)] if perna else F, N=N, W=p['W'])        # cada barra da calça só enxerga a perna dela
            k_ = np.arange(len(l))
            for j, d in enumerate(c['passos']):
                fim = j == len(c['passos']) - 1; q = k_ if j == 0 else k_[::2]; Y = X[q] + g[q] * d; i, b, r = S.acha(Y); nn = uni(S.pega('N', i, b)); Z = r - nn * (c.get('fundo', .0045) if j == 0 else .0080); W = S.pega('W', i, b)
                if fim: i, b, r = T.acha(Z); nt = uni(T.pega('N', i, b)); Z = r - nt * (.003 + extra); W = T.pega('W', i, b)
                aneis.append((Z, W, nn))
            Ps = np.concatenate([a_[0] for a_ in aneis]); Ws = np.concatenate([a_[1] for a_ in aneis]); Ns = np.concatenate([uni(-a_[2] * .5 + np.array((0, 0, -1.)) * (.9 if barra else .3)) for a_ in aneis]); T_, V = [], []; q0 = 0
            for j in range(len(aneis) - 1):
                na, nb = len(aneis[j][0]), len(aneis[j + 1][0]); q1 = q0 + na; f = []
                if na == nb: f = [t_ for i in range(na) for t_ in ((q0 + i, q1 + i, q0 + (i + 1) % na), (q0 + (i + 1) % na, q1 + i, q1 + (i + 1) % na))]
                else:
                    for i in range(0, na, 2):
                        e, h = i // 2, (i // 2 + 1) % nb
                        if i + 1 < na: f += [(q0 + i, q1 + e, q0 + i + 1), (q0 + i + 1, q1 + e, q1 + h), (q0 + i + 1, q1 + h, q0 + (i + 2) % na)]
                        else: f += [(q0 + i, q1 + e, q0), (q0, q1 + e, q1 + h)]
                T_ += f; q0 = q1
            T_ = np.array(T_); alt = np.concatenate([np.full(len(a_[0]), (0, *c['passos'])[j] / c['passos'][-1]) for j, a_ in enumerate(aneis)]); m_ = manchas[c['cor']]; U = m_[0] + (m_[1] - m_[0]) * alt[T_][..., None] * .96 + (m_[2] - m_[0]) * np.array((.1, .5, .9))[None, :, None]
            qf = Ps[T_[:2 * len(l)]]; fn = np.cross(qf[:, 1] - qf[:, 0], qf[:, 2] - qf[:, 0]); nn = N[l][np.minimum(T_[:2 * len(l)].min(1), len(l) - 1)]
            if (fn * nn).sum() > 0: T_ = T_[:, ::-1]
            R_.append(dict(P=Ps, F=T_, N=Ns, W=Ws, U=U, grupo=None))
    return R_


# ================================================================================================ pintura
class Pintor:
    def __init__(s, z, TK, velha):
        s.z = z; q = z['Q']; KY = z['KY']; s.pele = M.Sup(q, KY['F'], N=z['Nd']); s.kuv, s.kmi, s.TK = KY['uv'], np.array(['maos' in m.lower() for m in KY['mats']])[KY['mi']], TK; s.cam = M.Sup(z['cam'][0], z['cam'][1], **z['cam'][2]); s.cal = M.Sup(z['cal'][0], z['cal'][1], **z['cal'][2])
        H = z['H']; vi = H['F'].ravel(); k = np.isin(vi, z['AN']) & (H['U'][0].reshape(-1, 2)[:, 0] > -1); cor = amostra(velha, H['U'][0].reshape(-1, 2)[k])[:, :3]; P = H['P'][vi[k]]; so = (cor[:, 0] > cor[:, 1] + .08) & (cor[:, 1] > cor[:, 2]); cor, P = cor[so], P[so]; C = z['CE']; a = np.arctan2(P[:, 0] - C[0], -(P[:, 1] - C[1])); s.g = np.linspace(-np.pi, np.pi, 61); d = np.abs((a[:, None] - s.g + np.pi) % (2 * np.pi) - np.pi); w = np.exp(-(d / .16) ** 2) + 1e-9; s.volta = (w[..., None] * cor[:, None]).sum(0) / w.sum(0)[:, None]; lado = cor[np.argsort(lum(cor)[:, 0])][int(len(cor) * .45):int(len(cor) * .9)]; s.base = lado.mean(0); s.C = C
        s.kbase = np.array((.757, .541, .412)); print('[noite] pele', s.base.round(3), 'volta', s.volta.min(0).round(2), s.volta.max(0).round(2))
    def pinta(s, p, P, N, face, B):
        return getattr(s, 'p_' + p['tipo'])(p, P, N, face, B)
    def p_pele(s, p, P, N, face, B):
        i, b, _ = s.pele.acha(P); u = (s.kuv[i] * b[..., None]).sum(1); mao = s.kmi[i]; k = np.where(mao[:, None], amostra(s.TK['maos'], u), amostra(s.TK['corpo'], u)); r = np.clip(k / s.kbase, np.where(mao[:, None], .76, .45), 1.5); r[k[:, 2] > k[:, 0]] = 1; r = 1 + (r - 1) * .85; c = s.base * r
        z = P[:, 2]; no = suave(1.555, 1.612, z)[:, None] * (np.hypot(P[:, 0], P[:, 1]) < .13)[:, None]; a = np.arctan2(P[:, 0] - s.C[0], -(P[:, 1] - s.C[1])); v = np.stack([np.interp(a, s.g, s.volta[:, j]) for j in range(3)], 1); c = c * (1 - no) + v * no
        c = c * (1 + .022 * M.ruido(P, 38, 3)[:, None]) ; ao = (p['ao'][p['F'][face]] * B).sum(1)[:, None]; e = np.clip(1 - ao, 0, np.where(mao[:, None], .34, 1)) * .55 * (1 - no); return c * (1 - e * np.array((.38, .55, .60)))
    def pano(s, S, P, N, clara, escura, fundo, forca=1.):
        """Tecido: a cor clara nas cristas, a escura no fundo das dobras e nas costuras, trama miúda."""
        i, b, _ = S.acha(P); g = {k: S.pega(k, i, b) for k in S.d if k not in ('W', 'N')}; c1, c2 = g['c1'] / .0014, g['c2'] / .0055; esc = np.clip(.24 * suave(.2, 1.6, c2) + .24 * suave(.2, 1.5, c1) + .55 * suave(.74, .28, g['ao']), 0, 1) * forca; cri = np.clip(.6 * suave(.2, 1.3, -c1) + .4 * suave(.2, 1.4, -c2), 0, 1); c = clara * (1 - esc[:, None]) + escura * esc[:, None]; k = suave(.62, 1.0, esc)[:, None]; c = c * (1 - k) + fundo * k; c = c * (1 + .045 * cri[:, None]) * (1 + .020 * M.ruido(P, 24, 5)[:, None]); return c, g
    def trama(s, uvm, am): return 1 + am * (np.sin(uvm[:, 0] * 2 * np.pi / .0056) * np.sin(uvm[:, 1] * 2 * np.pi / .0056))[:, None] + am * .8 * M.ruido(np.c_[uvm * (1, .12), uvm[:, :1] * 0], 260, 8, 1)[:, None] + am * .8 * M.ruido(np.c_[uvm * (.12, 1), uvm[:, :1] * 0], 260, 9, 1)[:, None]
    def ponto(s, c, d, em, along, cor, larg=.0011, passo=.0085):
        """Uma costura: linha funda em d = em, com pontos claros interrompidos ao lado."""
        l = suave(larg, larg * .35, np.abs(d - em))[:, None] * suave(-.25, .15, np.sin(along * 2 * np.pi / passo))[:, None]; return c * (1 - .50 * l) + cor * .50 * l
    def vinco(s, c, d, em, larg, f): l = suave(larg, 0, np.abs(d - em))[:, None]; return c * (1 - f * l)
    LC, LE, LF = np.array((.900, .868, .800)), np.array((.745, .705, .655)), np.array((.560, .505, .470))
    CC, CE_, CF = np.array((.485, .425, .385)), np.array((.345, .300, .285)), np.array((.225, .190, .190))
    def p_linho(s, p, P, N, face, B):
        c, g = s.pano(s.cam, P, N, s.LC, s.LE, s.LF); Bb = g['B']; x, y, z = Bb.T; c = c * s.trama((p['um'][face] * B[..., None]).sum(1), .016); fio = s.LE * .80; an = g['ah']
        c = s.vinco(c, g['dh'], .020, .0030, .13); c = s.ponto(c, g['dh'], .0225, an, fio); c = s.vinco(c, g['dh'], 0, .004, .10)        # barra dobrada e pespontada
        frente = (y < -.02) & (z > 1.40) & (np.abs(x) < .09); d = np.where(frente, g['dv'], 9); c = s.vinco(c, d, .0165, .0022, .16); c = s.ponto(c, d, .0112, g['av'], fio, .0016, .0110); c = s.vinco(c, d, 0, .003, .12)        # a vista da gola
        c = s.vinco(c, g['cd'], 0, .0017, .26); k = suave(1.37, 1.41, z)[:, None]; c = c * (1 - k) + s.ponto(c, g['cd'], -.0050, g['ct'], fio, .0012, .0095) * k        # a cava, volta inteira; o pesponto só em cima, porque atrás o braço estica o pano e ele virava uma fileira de riscos
        c = s.vinco(c, g['od'], 0, .0016, .20); c = s.ponto(c, g['od'], .0050, g['ot'], fio, .0012, .0095); return s.vinco(c, g['ld'], 0, .0016, .16)        # ombro e lado
    def p_calca(s, p, P, N, face, B):
        c, g = s.pano(s.cal, P, N, s.CC, s.CE_, s.CF); x, y, z = g['B'].T; c = c * s.trama((p['um'][face] * B[..., None]).sum(1), .022); fio = s.CE_ * .78; c = s.vinco(c, g['dh'], .026, .0032, .16); c = s.ponto(c, g['dh'], .029, np.arctan2(x - np.sign(x) * .17, y) * .09, fio); c = s.vinco(c, g['dh'], 0, .0045, .14)
        c = s.vinco(c, g['fd'], 0, .0018, .20); c = s.ponto(c, g['fd'], .0046, g['ft'], fio, .0012, .0095); c = s.vinco(c, g['id'], 0, .0018, .14); w = suave(.30, .12, z)[:, None] * .06; c = c * (1 - w); k = suave(.80, .88, z)[:, None]; c = c * (1 - k) + np.maximum(c, s.CC * .74) * k        # o que a camisa esconde em pé aparece quando ele senta: sombra, não preto
        for x0, x1, z1 in ((.002, .016, .955), (-.002, -.012, .940)):        # o cordão do cós: um nó e duas pontas curtas
            t = np.clip((1.030 - z) / (1.030 - z1), 0, 1); k = (y < 0) * suave(.0032, .0022, np.abs(x - x0 - (x1 - x0) * t - .003 * np.sin(t * 5))) * suave(z1 - .002, z1, z) * suave(1.032, 1.030, z); c = c * (1 - k[:, None]) + s.LE * .74 * k[:, None]
        k = ((y < 0) * suave(.0075, .0055, np.hypot(x, (z - 1.029) * 1.2)))[:, None]; c = c * (1 - k) + s.LE * .78 * k
        co = np.where(z > .95, z - 1.030, 9); an = np.arctan2(x, -y) * .15; c = s.vinco(c, co, 0, .0028, .24); c = s.ponto(c, co, -.005, an, fio); return c * (1 - (.10 * suave(1.030, 1.036, z) * (.5 + .5 * np.sin(an * 2 * np.pi / .011)))[:, None])        # o cós, franzido pelo cordão
    def p_punho(s, p, P, N, face, B):
        a, d, Lb = p['eixo']; t = (P - a) @ d / Lb; v = (p['um'][face] * B[..., None]).sum(1); c = s.LC * 1.0 * s.trama(v, .016); ao = (p['ao'][p['F'][face]] * B).sum(1); cv = (p['cv'][p['F'][face]] * B).sum(1); e = np.clip(.75 * suave(.80, .30, ao) + .55 * suave(.0002, .0022, cv), 0, 1)[:, None]; c = c * (1 - e) + s.LE * e; k = suave(.65, 1, e); c = c * (1 - k) + s.LF * k; sv = v[:, 1]; c = s.ponto(c, sv, .0135, v[:, 0], s.LE * .8); c = s.vinco(c, sv, .031, .0016, .30); fora = suave(.066, .074, sv)[:, None]; return c * (1 - fora * .42)
    def p_gola(s, p, P, N, face, B):
        v = (p['um'][face] * B[..., None]).sum(1); c = s.LC * 1.01 * s.trama(v, .016); ao = (p['ao'][p['F'][face]] * B).sum(1); e = np.clip(.8 * suave(.75, .25, ao), 0, 1)[:, None]; c = c * (1 - e) + s.LE * e; q = v[:, 1]; c = s.vinco(c, q, .0125, .0026, .20); c = s.ponto(c, q, .0165, v[:, 0], s.LE * .8); return c
    def p_cordao(s, p, P, N, face, B):
        v = (p['um'][face] * B[..., None]).sum(1); t = np.sin((v[:, 0] * 1.0 / .0113 + v[:, 1] / .0060) * 2 * np.pi)[:, None]; c = np.array((.345, .445, .590)); return c * (1 + .17 * t) * np.where(t < -.55, .82, 1)


# ================================================================================================ a couraça no suporte
def couraca(J, velha):
    P, F, U, N = J['P'], J['F'], J['U'][0], J['N']; r = np.arange(len(P)); a, b = vizinhos(F, len(P)).T
    while True:
        q = r.copy(); np.minimum.at(q, a, r[b]); np.minimum.at(q, b, r[a]); q = q[q]
        if (q == r).all(): break
        r = q
    c = r[F[:, 0]]; u, n = np.unique(c, return_counts=True); X = P[F]; ce = X.mean(1); cor = amostra(velha, U.mean(1))[:, :3]; grande = u[n.argmax()]; ficam = []; ALV = {810: 330, 585: 480, 567: 480, 576: 360, 160: 90, 123: 70, 120: 48, 96: 40, 80: 34, 70: 20, 62: 22, 48: 20}
    for k in u:
        q = c == k; m = q.sum(); lo, hi = X[q].reshape(-1, 3).min(0), X[q].reshape(-1, 3).max(0)
        if k == grande or lo[2] < 1.10 or hi[2] > 1.72 or np.abs(ce[q, 0]).max() > .355: continue
        ficam.append((np.where(q)[0], ALV.get(int(m), max(12, m // 3))))
    q = c == grande
    # na malha original da Meshy as ombreiras são do mesmo pedaço do tronco: saem dele e entram como peças
    import sys; sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__)))); from reparos import jorge as J_
    cv = np.stack([np.bincount(F.ravel(), amostra(velha, U.reshape(-1, 2))[:, j], len(P)) for j in range(3)], 1) / np.maximum(np.bincount(F.ravel(), minlength=len(P)), 1)[:, None]; nv = np.zeros_like(P); [np.add.at(nv, F[:, j], N[:, j]) for j in range(3)]
    d = J_.partes(P, vizinhos(F, len(P)), cv, nv / (np.linalg.norm(nv, axis=1)[:, None] + 1e-9))
    for l in 'ED':
        k = q & (d[l][F].sum(1) >= 2)
        if k.sum() > 300: ficam.append((np.where(k)[0], int(k.sum()))); q &= ~k; print('[noite] ombreira', l, int(k.sum()), 'faces')
    R_, G_, B_ = cor.T; pele = (R_ - B_ > .135) & (R_ > .30); x, y, z = ce.T; ax = np.abs(x)
    fora = (ax > np.interp(z, (1.1, 1.30, 1.40, 1.48, 1.56), (.26, .215, .200, .186, .200))) | (pele & (ax > .150) & (z > 1.22)) | (pele & (ax < .13) & (z > 1.50)) | (z > 1.655) | ((cor.max(1) < .32) & (ax < .13) & (z > 1.555)) | (X[..., 2].min(1) < 1.104) | ((np.hypot(x, y - .012) < .083) & (z > 1.50) & (z < 1.605))
    ini = np.where(q & ~fora)[0]; f, _ = M.compacta(F[ini]); r = np.arange(f.max() + 1); a, b = vizinhos(f, len(r)).T        # só o pedaço grande do tronco
    while True:
        t = r.copy(); np.minimum.at(t, a, r[b]); np.minimum.at(t, b, r[a]); t = t[t]
        if (t == r).all(): break
        r = t
    cc = r[f[:, 0]]; u, n = np.unique(cc, return_counts=True); tronco = ini[np.isin(cc, u[n > 60])]; ficam.append((tronco, 2650)); P = P.copy(); f, i = M.compacta(F[tronco]); p = P[i]; 
    for l in M.laco(f):        # o corte foi por faces e sai em dentes: cada beirada vira uma curva
        w = p[l]
        for _ in range(8 if w[:, 2].mean() > 1.52 else 2): w = w * .4 + (np.roll(w, 1, 0) + np.roll(w, -1, 0)) * .3
        p[l] = w
    P[i] = p; Ps, Fs, Us, k = [], [], [], 0
    for ix, alvo in ficam:
        f, i = M.compacta(F[ix]); p = P[i]; f2, uu, _ = M.enxuga(p, f, [U[ix]], alvo, np.zeros(len(p), bool)); f2, _, p = M.compacta(f2, p); Ps.append(p); Fs.append(f2 + k); Us.append(uu[0]); k += len(p)
    tp = Ps[-1]; tf = Fs[-1] - (k - len(tp)); print('[noite] couraça', [(len(ix), len(f)) for (ix, _), f in zip(ficam, Fs) if len(ix) > 200], 'total', sum(map(len, Fs)))
    return np.concatenate(Ps), np.concatenate(Fs), np.concatenate(Us), tp, tf


def suporte(tp, tf):
    """Madeira: base em cruz, poste, travessa nos ombros e uma bola no alto; e as tampas escuras que fecham o interior."""
    W, D = [], []        # (P, F, uv em metros) da madeira e do escuro
    def caixa(c, m, giro=0, chanfro=.006):
        h = np.array(m) / 2; q = []; e = min(chanfro, h.min() * .6)
        for sx in (-1, 1):
            for sy in (-1, 1):
                for sz in (-1, 1): q.append(np.array((sx, sy, sz)) * h)
        import bmesh
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1); [setattr(v, 'co', M.Vector(np.array(v.co[:]) * m)) for v in bm.verts]; bmesh.ops.bevel(bm, geom=list(bm.edges), offset=e, segments=1, affect='EDGES'); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.verts.index_update(); P = np.array([v.co[:] for v in bm.verts]); F = np.array([[v.index for v in f.verts] for f in bm.faces]); bm.free(); ca, sa = np.cos(giro), np.sin(giro)
        ma = int(np.argmax(m)); ou = [i for i in range(3) if i != ma]; n = np.cross(P[F][:, 1] - P[F][:, 0], P[F][:, 2] - P[F][:, 0]); U = np.zeros((len(F), 3, 2)); U[..., 0] = P[F][..., ma]; lado = np.argmax(np.abs(n[:, ou]), 1); U[..., 1] = np.where(lado[:, None] == 0, P[F][..., ou[1]], P[F][..., ou[0]]); P = P @ np.array(((ca, sa, 0), (-sa, ca, 0), (0, 0, 1))) + c; W.append((P, F, U))
    def torno(perfil, c, lados=12):
        an = np.arange(lados) * 2 * np.pi / lados; L = np.stack([np.stack([c[0] + r * np.cos(an), c[1] + r * np.sin(an), np.full(lados, c[2] + z)], 1) for r, z in perfil]); P = L.reshape(-1, 3); F, U = [], []; m = len(perfil); s = np.r_[0, np.cumsum(np.hypot(*np.diff(np.array(perfil), axis=0).T))]; raio = max(r for r, _ in perfil)
        for i in range(m - 1):
            for j in range(lados): q = (j + 1) % lados; a, b, d, e = i * lados + j, i * lados + q, (i + 1) * lados + q, (i + 1) * lados + j; w = 2 * np.pi * raio / lados; F += [(a, b, d), (a, d, e)]; U += [((s[i], j * w), (s[i], (j + 1) * w), (s[i + 1], (j + 1) * w)), ((s[i], j * w), (s[i + 1], (j + 1) * w), (s[i + 1], j * w))]
        F = np.array(F); U = np.array(U); W.append((P, F, U))
    yb = .012; alto = tp[:, 2].max()
    caixa((0, yb, .0265), (.50, .072, .053)); caixa((0, yb, .0270), (.072, .42, .054)); torno([(.052, .050), (.050, .066), (.036, .078), (.030, .085), (.0235, .087)], (0, yb, 0)); torno([(.0245, .06), (.0245, alto - .28 + .030), (.030, alto - .28 + .036), (.0005, alto - .28 + .0365)], (0, yb, 0)); torno([(.0005, 0), (.020, .003), (.036, .016), (.042, .036), (.036, .056), (.020, .070), (.0005, .074)], (0, yb, alto - .28 + .030), 14); caixa((0, yb + .004, 1.462 - .28), (.40, .040, .034))
    for l in M.laco(tf):        # cada abertura do tronco ganha um fundo escuro, um pouco para dentro
        X = tp[l]
        if len(l) < 12 or np.ptp(X, axis=0).max() < .09 or X[:, 2].mean() > 1.53: continue
        c = X.mean(0); de = np.array((0, .012, 1.35)); d = uni(de - c); n = len(l); A = X + d * .004; Bm = c + (X - c) * .80 + d * .030; P = np.concatenate([X, Bm, [c + d * .036]]); F = []
        for j in range(n): q = (j + 1) % n; F += [(q, j, n + j), (q, n + j, n + q), (n + q, n + j, 2 * n)]
        D.append((P, np.array(F), None))
    # a boca da gorjeira: um prato escuro que encosta por dentro na parede de fora e esconde o fim do pano
    n = 36; an = np.arange(n) * 2 * np.pi / n; rr = np.interp(an, np.radians(np.arange(13) * 30), np.array((100, 108, 128, 146, 146, 129, 115, 127, 146, 146, 128, 108, 100)) / 1000); u = np.stack([np.sin(an), -np.cos(an), 0 * an], 1); A = u * rr[:, None] + (0, .012, 1.566); Bm = u * rr[:, None] * .72 + (0, .012, 1.552); P = np.concatenate([A, Bm, [(0, .012, 1.548)]]); F = []
    for j in range(n): q = (j + 1) % n; F += [(j, q, n + q), (j, n + q, n + j), (n + j, n + q, 2 * n)]
    D.append((P, np.array(F), None)); return W, D


def avesso(L, teto):
    """O jogo não desenha o verso das faces: o que se vê por dentro (a boca da gorjeira, debaixo das ombreiras) apareceria preto. Olha a peça de muitos lados e dá um avesso às faces mais vistas por trás."""
    k = np.cumsum([0] + [len(d['P']) for d in L]); P = np.concatenate([d['P'] for d in L]); F = np.concatenate([d['F'] + q for d, q in zip(L, k)]); U = np.concatenate([d['U'] for d in L]); N = np.concatenate([d['N'] if np.ndim(d['N']) == 3 else d['N'][d['F']] for d in L]); arv = M.BVHTree.FromPolygons(P.tolist(), F.tolist()); vis = np.zeros(len(F)); g = np.arange(-.44, .44, .0085)
    for el in (-15, 5, 20, 35, 50):
        for az in range(0, 360, 20):
            a, e = np.radians(az), np.radians(el); d = np.array((np.sin(a) * np.cos(e), -np.cos(a) * np.cos(e), np.sin(e))); r = np.array((np.cos(a), np.sin(a), 0)); u = np.cross(d, r)
            for x in g:
                for y in g[10:-10]:
                    h, n, i, _ = arv.ray_cast(M.Vector((0, 0, 1.18) + r * x + u * y + d * 1.5), M.Vector(-d))
                    if h is not None and np.dot(n, d) < -.02: vis[i] += 1
    vis *= np.abs(P[F].mean(1)[:, 0]) < .19        # a concha das ombreiras já tem os dois lados
    q = np.argsort(-vis)[:teto]; q = q[vis[q] > 2]; print('[noite] avesso da couraça:', len(q), 'faces; vistas por trás sem avesso', round(100 * vis[np.setdiff1d(np.arange(len(F)), q)].sum() / max(vis.sum(), 1), 1), '%'); f, i = M.compacta(F[q][:, ::-1]); n = np.zeros_like(P); [np.add.at(n, F[q][:, j], N[q][:, j]) for j in range(3)]; n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-9; return dict(P=(P - n * .001)[i], F=f, N=-N[q][:, ::-1], U=U[q][:, ::-1])


# ================================================================================================ tudo junto
NA = 60        # quadradinhos de cor lisa reservados
def dedo_certo(P, F, N, W):
    """Entre dois dedos, o ponto mais perto do molde pode estar no dedo vizinho: a normal vem virada e o peso, do dedo errado. Quem discorda da própria face usa a normal da face e o peso dos vizinhos bons."""
    g = R.normais(P, F); d = (N * g).sum(1); k = suave(.75, .35, d)[:, None]; N = uni(N * (1 - k) + g * k); ruim = d < .1; W = W.copy()
    if ruim.any():
        for _ in range(4):
            e = np.concatenate([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]); e = np.concatenate([e, e[:, ::-1]]); e = e[ruim[e[:, 0]] & ~ruim[e[:, 1]]]; so = np.zeros_like(W); np.add.at(so, e[:, 0], W[e[:, 1]]); t = so.sum(1) > 0
            if not t.any(): break
            so = np.where(so >= np.sort(so, 1)[:, -4:-3], so, 0)[t]; W[t] = so / so.sum(1, keepdims=True); ruim[t] = False
    return N, W, int((d < .1).sum())


def fecha(BASE, SAIDA, NOME, KAYA, diz):
    z = pickle.load(open(os.path.join(SAIDA, 'meio.pkl'), 'rb')); PEC, H, CB, JO, NJ, CE, ZC = (z[k] for k in ('PEC', 'H', 'CB', 'JO', 'NJ', 'CE', 'ZC'))
    for p in PEC:
        if p['nome'][:5] in ('braco', 'peE', 'peD'): p['N'], p['W'], q = dedo_certo(p['P'], p['F'], p['N'], p['W']); diz('normal virada entre os dedos', p['nome'], q)
    velha = le_img(os.path.join(BASE, 'jorge_cor.png')); TK = {k: le_img(os.path.join(KAYA, 'kaya_%s_cor.png' % k))[..., :3] for k in ('corpo', 'maos')}
    # ---------------- UV
    for p in PEC: p['um'] = abre(p)
    diz('UV aberta')
    J = JO['']; F, U = H['F'], H['U'][0]; cP, cF, cU, tp, tf = couraca(J, velha); k = np.where(U[..., 0].max(1) < .5)[0]; ident = np.full(len(F), -1); ident[k] = ilhas(F[k], U[k]) if len(k) else k; kC = np.where(cU[..., 0].max(1) < .5)[0]; isl = ilhas(cF[kC], cU[kC])
    mapa = np.full((T, T), -1, np.int32); yy, xx, ff, _ = M.texels(U[k] * (2, 1), T, T, 2.5) if len(k) else (k, k, k, k); mapa[yy, xx] = ident[k][ff]; dono = lambda u: mapa[np.clip((u[:, 1] * T).astype(int), 0, T - 1), np.clip((u[:, 0] * 2 * T).astype(int), 0, T - 1)]; L, marca = [], []
    for p in PEC: L.append((p['F'], p['um'] * p['dens'])); marca.append(p['nome'])
    if len(k): L.append((F[k], em_metros(H['P'], F[k], U[k] * (2, 1), ident[k]) * 1.15)); marca.append('cabeca')        # a cabeça de jorge_traco.py mora toda na metade direita da textura: k vem vazio
    L.append((cF[kC], em_metros(cP, cF[kC], cU[kC] * (2, 1), isl) * .78)); marca.append('couraca')
    W_, D_ = suporte(tp, tf); mF, mU, q = [], [], 0
    for P, f, u in W_: mF.append(f + q); mU.append(u); q += len(P)
    mP = np.concatenate([w[0] for w in W_]); mF, mU = np.concatenate(mF), np.concatenate(mU)
    f2 = np.arange(len(mF) * 3).reshape(-1, 3)        # cada face de madeira com vértice próprio na UV não abre ilha: agrupa por coincidência
    L.append((mF, mU * .55)); marca.append('madeira'); L.append((np.array([[0, 1, 2], [0, 2, 3]]), np.array([[(0, 0), (1, 0), (1, 1)], [(0, 0), (1, 1), (0, 1)]]) * .016)); marca.append('escuro'); [(L.append((np.array([[0, 1, 2], [0, 2, 3]]), np.array([[(0, 0), (1, 0), (1, 1)], [(0, 0), (1, 1), (0, 1)]]) * .024)), marca.append(n_)) for n_ in ('av_linho', 'av_calca', 'av_tunica')]; L.append((np.arange(NA * 4).reshape(-1, 4)[:, [0, 1, 2, 0, 2, 3]].reshape(-1, 3), np.tile(np.array([[(0, 0), (1, 0), (1, 1)], [(0, 0), (1, 1), (0, 1)]]) * .009, (NA, 1, 1)))); marca.append('amostras')
    N_ = dict(zip(marca, arruma(L))); esc = np.sqrt(np.median([np.abs(np.linalg.det(N_['camisa'][i][1:] - N_['camisa'][i][:1])) / max(1e-12, np.abs(np.linalg.det(PEC[[p['nome'] for p in PEC].index('camisa')]['um'][i][1:] - PEC[[p['nome'] for p in PEC].index('camisa')]['um'][i][:1]))) for i in range(0, 4000, 7)])) * T; diz('empacotado; camisa a', round(float(esc)), 'texels por metro, ocupação', round(float(sum(np.abs(np.linalg.det(u[:, 1:] - u[:, :1])).sum() / 2 for u in N_.values())), 2))
    A = {}        # a mudança de lugar de cada ilha antiga
    for g in np.unique(ident[k]): m = ident[k] == g; A[int(g)] = afim(U[k][m].reshape(-1, 2), N_['cabeca'][m].reshape(-1, 2) * (.5, 1))
    Hu, Cu = U.copy(), cU.copy(); Hu[k] = N_['cabeca'] * (.5, 1) if len(k) else U[k]; Cu[kC] = N_['couraca'] * (.5, 1)
    amostras = []        # faces que na textura antiga eram um ponto só: ganham um quadradinho da cor delas, senão pegam a cor da ilha ao lado
    for alvo, kk, ii, uo, eh in ((Hu, k, ident[k], U[k], True), (Cu, kC, isl, cU[kC], False)):
        for g in np.unique(ii):
            m = ii == g; q = uo[m].reshape(-1, 2)
            if np.ptp(q * (2 * T, T), axis=0).max() > .8: continue
            c = amostra(velha, q.mean(0)[None])[0]; j = next((j for j, w in enumerate(amostras) if np.abs(w - c).max() < .05), len(amostras))
            if j == len(amostras): amostras.append(c)
            novo = (N_['amostras'][2 * j].mean(0) + N_['amostras'][2 * j + 1].mean(0)) / 2 * (.5, 1); alvo[kk[m]] = novo
            if eh: A[int(g)] = np.array(((0, 0), (0, 0), novo))
    assert len(amostras) <= NA, len(amostras)
    perdidas = [0]
    def muda(u):
        """UV antigas -> novas, face a face."""
        u = u.copy(); e = np.where(u[..., 0].max(1) < .5)[0]; d = dono(u[e].mean(1)).astype(int); chaves = np.array(sorted(A))
        ruim = ~np.isin(d, chaves)
        if ruim.any():        # face que caiu fora do que foi levado: usa o meio da ilha levada mais perto dela
            if not len(k): u[e] = np.array((.8916, .7383)); return u        # um ponto liso de pele
            ce = U[k].mean(1); ci = ident[k]
            for i in np.where(ruim)[0]: j = np.argmin(((ce - u[e[i]].mean(0)) ** 2).sum(1)); d[i] = ci[j]; u[e[i]] = ce[j]
            perdidas[0] += int(ruim.sum())
        for g in np.unique(d): m = e[d == g]; u[m] = (np.concatenate([u[m], np.ones(u[m].shape[:2] + (1,))], 2) @ A[int(g)])
        return u
    # ---------------- pintura
    arvP, arvF, q = [], [], 0
    for p in PEC: arvP.append(p['P']); arvF.append(p['F'] + q); q += len(p['P'])
    arvP.append(H['P']); arvF.append(H['F'] + q); tudo = M.BVHTree.FromPolygons(np.concatenate(arvP).tolist(), np.concatenate(arvF).tolist())
    for p in PEC:
        if p['tipo'] in ('pele', 'punho', 'gola'): p['ao'] = alisa(M.sombra(p['P'], p['N'], tudo, 40, .10)[:, None], vizinhos(p['F'], len(p['P'])), len(p['P']), 1)[:, 0]; p['cv'] = M.cavidade(p['P'], p['F'], p['N'], 3)
    tela = np.zeros((T, T, 4), np.float32); feito = np.zeros((T, T), bool); pin = Pintor(z, TK, velha)
    for p in PEC:
        yy, xx, ff, B = M.texels(N_[p['nome']], T, T, 1.6); B = np.clip(B, 0, 1); B /= B.sum(1, keepdims=True); P = (p['P'][p['F'][ff]] * B[..., None]).sum(1); N = (p['N'][p['F'][ff]] * B[..., None]).sum(1); tela[yy, xx, :3] = np.clip(pin.pinta(p, P, N, ff, B), 0, 1); tela[yy, xx, 3] = 1; feito[yy, xx] = True; diz('pintada', p['nome'], len(yy), 'texels')
    for nome, uo in (('cabeca', U[k]), ('couraca', cU[kC]))[0 if len(k) else 1:]:
        yy, xx, ff, B = M.texels(N_[nome], T, T, 2.2); u = (uo[ff] * B[..., None]).sum(1); tela[yy, xx] = amostra(velha, u); feito[yy, xx] = True
    yy, xx, ff, B = M.texels(N_['madeira'], T, T, 1.6); u = (mU[ff] * B[..., None]).sum(1); v = np.c_[u[:, 0] * .10, u[:, 1], u[:, 0] * 0]; g = M.ruido(v, 95, 2, 3)[:, None]; fio = suave(.55, .85, np.sin((u[:, 1] + .006 * M.ruido(np.c_[u * (.4, 1), u[:, :1] * 0], 14, 6)) * 2 * np.pi / .017))[:, None]; tela[yy, xx, :3] = np.array(MAD) * (1 + .13 * g) * (1 - .17 * fio); tela[yy, xx, 3] = 1; feito[yy, xx] = True
    yy, xx, ff, B = M.texels(N_['escuro'], T, T, 2); tela[yy, xx] = (*ESC, 1); feito[yy, xx] = True
    for n_, ca, cb_ in (('av_linho', (.660, .610, .590), (.470, .420, .420)), ('av_calca', (.360, .315, .292), (.250, .215, .205)), ('av_tunica', (.300, .500, .720), (.075, .090, .125))):        # o avesso escurece para dentro
        yy, xx, ff, B = M.texels(N_[n_], T, T, 2.5); u = np.clip((np.array([[0, 1, 1], [0, 1, 0]])[ff] * B).sum(1), 0, 1)[:, None]; tela[yy, xx, :3] = np.array(ca) * (1 - u) + np.array(cb_) * u; tela[yy, xx, 3] = 1; feito[yy, xx] = True
    if amostras: yy, xx, ff, B = M.texels(N_['amostras'], T, T, 2); q = ff // 2 < len(amostras); tela[yy[q], xx[q]] = np.array(amostras)[ff[q] // 2]; feito[yy[q], xx[q]] = True
    ocup = feito.mean(); tela, feito = M.espalha(tela, feito, 16); tela[~feito] = (*[tela[feito][:, i].mean() for i in range(3)], 1); nova = velha.copy()
    # a marca clara na bochecha, da arte original, saiu no redesenho do rosto (25/12/2026)
    nova[:, :T] = np.round(np.clip(tela, 0, 1) * 255) / 255; grava_img(nova, os.path.join(SAIDA, NOME + '_cor.png')); diz('textura gravada; texels usados', round(float(ocup), 3))
    # ---------------- malhas
    oz = float(np.median((H['P'][H['F']][..., 2] - H['U'][1][..., 1] * .1)[np.abs(H['U'][1][..., 1]) < 5])); K = H['K']; nk = len(K); im = bpy.data.images.load(os.path.join(SAIDA, NOME + '_cor.png')); im.alpha_mode = 'CHANNEL_PACKED'; ro = bpy.data.objects['mor']; mat = bpy.data.materials.get(z['MATERIAL'][0]) or bpy.data.materials.new(z['MATERIAL'][0])
    if mat.node_tree:
        for n_ in mat.node_tree.nodes:
            if n_.type == 'TEX_IMAGE': n_.image = im
    def objeto(nome, L, chaves, arm=True):
        """L: pedaços com P, F, N (por vértice ou por canto), W, U, ro, bo, D."""
        q = 0; Ps, Fs, Ns, Ws, Us, Rs, Bs, Ds = [[] for _ in range(8)]
        for p in L:
            f = p['F']; P = p['P']; Ps.append(P); Fs.append(f + q); q += len(P); n = p['N'] if p['N'].ndim == 3 else p['N'][f]; Ns.append(n); Us.append(p['U']); Rs.append(p['ro'] if p.get('ro') is not None else np.stack([P[f][..., 0] * 10, (P[f][..., 2] - oz) * 10 + 50], -1) if chaves else np.tile((0, 50.), (len(f), 3, 1))); Bs.append(p['bo'] if p.get('bo') is not None else np.tile((0, .5 if chaves else 0), (len(f), 3, 1)))
            if arm: Ws.append(p['W'])
            if chaves: Ds.append(p['D'] if p.get('D') is not None else np.zeros((len(P), nk, 3)))
        P, F = np.concatenate(Ps), np.concatenate(Fs); me = bpy.data.meshes.new(nome); me.from_pydata(P.tolist(), [], F.tolist()); o = bpy.data.objects.new(nome, me); bpy.context.scene.collection.objects.link(o); me.materials.append(mat)
        for n_, a in zip(('UVMap', 'rosto', 'boca'), (Us, Rs, Bs)): me.uv_layers.new(name=n_).data.foreach_set('uv', np.concatenate(a).astype(np.float32).ravel())
        me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); me.use_auto_smooth = True; me.auto_smooth_angle = 1.35 if chaves else np.pi; me.validate(); assert len(me.polygons) == len(F); me.normals_split_custom_set(uni(np.concatenate(Ns).reshape(-1, 3)).tolist())
        if arm:
            W = M.quatro(np.concatenate(Ws)); [o.vertex_groups.new(name=g) for g in NJ]
            for v, g in zip(*np.nonzero(W)): o.vertex_groups[int(g)].add([int(v)], float(W[v, g]), 'REPLACE')
            o.parent = ro; m = o.modifiers.new('mor', 'ARMATURE'); m.object = ro
        if chaves:
            D = np.concatenate(Ds)
            for j, n_ in enumerate(K): kb = o.shape_key_add(name=n_, from_mix=False); kb.value = 0; kb.data.foreach_set('co', (P + D[:, j]).astype(np.float32).ravel())
        return o
    ALV = dict(cal=(z['cal'][0], z['cal'][1], z['cal'][2]['N'], z['cal'][2]['W']), pele=(z['Q'], z['KY']['F'], z['Nd'], z['Wd'])); MAN = {n_: (lambda q: (q[0, 0], q[0, 1], q[1, 2]))(N_[n_] * (.5, 1) * .92 + (N_[n_] * (.5, 1)).reshape(-1, 2).mean(0) * .08) for n_ in ('av_linho', 'av_calca')}; nomes = [p['nome'] for p in PEC]; pg = lambda n: PEC[nomes.index(n)]; U0 = {p['nome']: N_[p['nome']] * (.5, 1) for p in PEC}; L = [dict(P=H['P'], F=H['F'], N=H['N'], W=H['W'], U=Hu, ro=H['U'][1], bo=H['U'][2], D=H['D'])]
    for p in PEC:
        d = None
        if p['nome'] == 'faixa': d = np.zeros((len(p['P']), nk, 3)); d[:len(z['AN'])] = H['D'][z['AN']]
        L.append(dict(P=p['P'], F=p['F'], N=p['N'], W=p['W'], U=U0[p['nome']], D=d))
        if p.get('forro'): L += forro(p, ALV, MAN)
    antes = [o for o in bpy.data.objects if o.type == 'MESH']; o0 = objeto(NOME, L, True); diz('malha de perto', len(o0.data.polygons), 'triângulos,', len(o0.data.vertices), 'pontos')
    # de longe: a cabeça das versões antigas, e o corpo enxugado com a UV procurada de volta na malha de perto
    def longe(suf, alvos):
        C = CB[suf]; L = [dict(P=C['P'], F=C['F'], N=R.normais(C['P'], C['F']), W=C['W'], U=muda(C['U'][0]))]; an = max((l for l in M.laco(C['F']) if np.abs(C['P'][l, 2] - ZC).max() < 3e-3), key=len); tt = None
        for p in PEC:
            if p['nome'] not in alvos: continue
            P, F, U = p['P'], p['F'], U0[p['nome']]; alvo = alvos[p['nome']]
            if p['nome'] == 'calca': P = P - p['N'] * np.where(P[:, 1] > 0, (.014 if suf == '_lod1' else .026) * suave(.80, .88, P[:, 2]), .006 * suave(.835, .885, P[:, 2]))[:, None]        # de longe a calça não disputa com a barra da camisa
            if p['nome'] in ('calca', 'camisa'): k = suave(.30, .42, P[:, 2]) * suave(.80, .66, P[:, 2]) if p['nome'] == 'calca' else np.full(len(P), .35); P = P + (alisa(P, vizinhos(F, len(P)), len(P), 8) - P) * k[:, None]        # as pregas miúdas não cabem em poucos triângulos
            if p['nome'] == 'calca':        # reduzida com o joelho em meia dobra, para a conta enxergar a dobra, e devolvida ao repouso
                V = KC.pele(P, p['W'], JP.meio_caminho(JP.em_pe(), JP.beira(), .6).resolve(), NJ); V1, F1, U1 = menos(V, F, U, alvo); i, b, _ = M.Sup(V, F).acha(V1); P1 = (P[F[i]] * b[..., None]).sum(1)
            else: P1, F1, U1 = menos(P, F, U, alvo) if alvo < len(F) else (P, F, U)
            if p['nome'] in ('calca', 'camisa'):        # face grande que passou da margem da ilha e pegou a cor da vizinha: usa o pano da face boa mais perto
                gr = np.array([(i, j, 18 - i - j) for i in range(19) for j in range(19 - i)]) / 18; cor = amostra(nova, (U1[:, None] * gr[None, ..., None]).sum(2).reshape(-1, 2))[:, :3].reshape(len(F1), -1, 3); md = np.median(cor.reshape(-1, 3), 0); ruim = ((np.ptp(cor, axis=2) > np.ptp(md) + .09) | (cor.max(2) < md.max() * .35)).any(1); ce = P1[F1].mean(1); bo = np.where(~ruim)[0]
                for t in np.where(ruim)[0]: j = bo[np.argmin(((ce[bo] - ce[t]) ** 2).sum(1))]; U1[t] = U1[j].mean(0) + (U1[j] - U1[j].mean(0)) * .3
                print('[noite] cor de vizinha', suf, p['nome'], int(ruim.sum()), 'de', len(F1))
            S = M.Sup(p['P'], F, N=p['N'], W=p['W']); i, b, _ = S.acha(P1); N1, W1 = uni(S.pega('N', i, b)), S.pega('W', i, b)
            if p['nome'][:5] in ('braco', 'peE', 'peD'): N1, W1, _ = dedo_certo(P1, F1, N1, W1)
            q = dict(P=P1, F=F1, N=N1, W=W1, U=U1); L.append(q)
            if p['nome'] == 'pescoco': tt = q
            if p.get('forro'): L += forro(dict(p, P=P1, F=F1, N=N1, W=W1, forro=[dict(c, passos=c['passos'][1:] if len(c['passos']) > 2 else c['passos'][-1:]) for c in p['forro']] if suf == '_lod1' else [dict(c, passos=c['passos'][-2:-1] if len(c['passos']) > 2 else c['passos'][-1:]) for c in p['forro']]), ALV, MAN, .010)
        l2 = max((l for l in M.laco(tt['F']) if tt['P'][l, 2].min() > ZC - .035), key=len); f = costura(C['P'], an, tt['P'], l2, CE); P = np.concatenate([C['P'], tt['P']]); u = U0['faixa']; ce = u.reshape(-1, 2)[np.argmin(((pg('faixa')['P'][pg('faixa')['F']].reshape(-1, 3) - CE - (.06, 0, 0)) ** 2).sum(1))]; vi = np.unique(f); f, i = M.compacta(f); nn = np.concatenate([L[0]['N'], tt['N']])[i]; L.append(dict(P=P[i], F=f, N=nn, W=np.concatenate([C['W'], tt['W']])[i], U=np.tile(ce, (len(f), 3, 1)))); o = objeto(NOME + suf, L, False); diz('versão', suf, len(o.data.polygons), 'triângulos; cabeça', len(C['F'])); return o
    o1 = longe('_lod1', dict(pescoco=330, bracoE=1100, bracoD=1100, peE=520, peD=520, camisa=2300, calca=1750, punhoE=330, punhoD=330, gola=260, laco0=40, laco1=40, laco2=40, ponta0=80, ponta1=80)); o2 = longe('_lod2', dict(pescoco=90, bracoE=320, bracoD=320, peE=120, peD=120, camisa=640, calca=620, punhoE=70, punhoD=70, gola=70))
    # ---------------- a couraça
    ab = np.array((0, .012, .28)); e = N_['escuro'][0].mean(0) * (.5, 1); q = cP[cF].mean(1); q = (np.hypot(q[:, 0], q[:, 1] - .012) < .135) & (q[:, 2] > 1.46) & np.any([(lambda k: (k[:, 0] > .18) & (k[:, 0] - k[:, 2] > .07) & (k[:, 0] > k[:, 1] * 1.18))(amostra(velha, cU.mean(1) + (cU[:, j] - cU.mean(1)) * .8)[:, :3]) for j in range(3)], 0); Cu[q] = e        # nada de pele na boca da gorjeira: vira o avesso da túnica
    cN = R.normais(cP, cF); L = [dict(P=cP - ab, F=cF, N=cN, U=Cu), dict(P=mP - (0, .012, 0), F=mF, N=R.normais(mP, mF)[mF] * .35 + (lambda n: uni(np.repeat(n[:, None], 3, 1)))(np.cross(mP[mF][:, 1] - mP[mF][:, 0], mP[mF][:, 2] - mP[mF][:, 0])) * .65, U=N_['madeira'] * (.5, 1))]
    tu = (N_['av_tunica'] * (.5, 1) * .92 + (N_['av_tunica'] * (.5, 1)).reshape(-1, 2).mean(0) * .08); tu = (tu[0, 0], tu[0, 1], tu[1, 2])
    for P, f, v in D_: L.append(dict(P=P - ab, F=f, N=R.normais(P, f), U=np.tile(e, (len(f), 3, 1)) if v is None else tu[0] + (tu[1] - tu[0]) * v[f][..., None] + (tu[2] - tu[0]) * np.array((.1, .5, .9))[None, :, None]))
    L.append(avesso(L, 500)); L = [d for d in L if len(d['F'])]
    oc = objeto('jorge_couraca', L, False, arm=False); X = np.array([v.co[:] for v in oc.data.vertices]); diz('couraça', len(oc.data.polygons), 'triângulos', X.min(0).round(3), X.max(0).round(3), 'faces de cabeça, de longe, sem ilha própria:', perdidas[0])
    # ---------------- gravar
    for o in antes: bpy.data.objects.remove(o)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SAIDA, NOME + '.blend')); bpy.ops.object.select_all(action='DESELECT')
    for y in (o0, o1, o2, oc, ro): y.select_set(True)
    bpy.context.view_layer.objects.active = ro
    bpy.ops.export_scene.fbx(filepath=os.path.join(SAIDA, NOME + '.fbx'), bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, colors_type='NONE')
    json.dump(dict(triangulos={o.name: len(o.data.polygons) for o in (o0, o1, o2, oc)}, pontos={o.name: len(o.data.vertices) for o in (o0, o1, o2, oc)}, ossos=len(ro.data.bones), formas=K, altura=round(float(max(v.co.z for v in o0.data.vertices)), 3), couraca=dict(minimo=X.min(0).round(3).tolist(), maximo=X.max(0).round(3).tolist())), open(os.path.join(SAIDA, NOME + '_medidas.json'), 'w', encoding='utf-8'), indent=1, ensure_ascii=False); diz('pronto')
