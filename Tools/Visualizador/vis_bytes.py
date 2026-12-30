"""Lê os modelos que o jogo guarda em bytes crus (objetos, pedras, árvores, esculturas, peixes) e os devolve prontos para o visualizador. Os formatos são os de PaintedModel, FruitModels, HewnStone, ModelledTree, AncientTree, Sculptures, LakeLife, AndiraMesh e TravelGear."""
import struct
import numpy as np
class Ler:
    def __init__(s, p): s.b = open(p, 'rb').read(); s.i = 0
    def n(s, t='<i'): v = struct.unpack_from(t, s.b, s.i)[0]; s.i += struct.calcsize(t); return v
    def a(s, n, t=np.float32, d=1): v = np.frombuffer(s.b, t, n * d, s.i); s.i += v.nbytes; return v.reshape(-1, d) if d > 1 else v
def forma(r): p, f = r.n(), r.n(); return dict(V=r.a(p, d=3), N=r.a(p, d=3), uv=r.a(p, d=2), F=r.a(f, np.int32, 3))                              # PaintedModel.Shape
def corpo(r): p, f, w = r.n(), r.n(), r.n(); return dict(V=r.a(p, d=3), N=r.a(p, d=3), X=r.a(p, d=w).reshape(p, w), F=r.a(f, np.int32, 3))      # ModelledTree.Body
def curta(r, uv): p, k = r.n(), r.n(); return dict(V=r.a(p, d=3), N=r.a(p, np.int8, 3).astype(np.float32), **(dict(uv=r.a(p, d=2)) if uv else {}), cor=r.a(p, np.uint8, 4), F=r.a(k // 3, np.uint16, 3).astype(np.int32))
def arvore(r):
    c = r.a(r.n(), np.uint8).tobytes().decode('ascii'); m = dict(nome=c, casca=r.a(3), copa=r.a(3), folha=r.n(), madeira=[corpo(r) for _ in range(5)])
    if r.n(): m['miolo'], _, _, _ = [corpo(r) for _ in range(4)]; m['ramos'] = [r.a(r.n(), d=18) for _ in range(3)]
    return m
def pedra(r): c = r.a(r.n(), np.uint8).tobytes().decode('ascii'); r.i += 4; return c, forma(r), forma(r)
def nomes(p, tipo): r = Ler(p); return [arvore(r)['nome'] if tipo == 'arvore' else pedra(r)[0] for _ in range(r.n())]
def fila(L, folga=.25):                                        # várias peças do mesmo arquivo, lado a lado
    x = 0; larg = max(np.ptp(m['V'][:, 0]) for m in L)
    for m in L: m['V'] = m['V'] - [m['V'][:, 0].min() - x, 0, 0]; x = m['V'][:, 0].max() + larg * folga
    return L
def cor8(c): return np.hstack([np.round(np.clip(c, 0, 1) * 255), np.full((len(c), 1), 255)]).astype(np.uint8)
def le(x, pal, TEX):
    """devolve as malhas (V, N, F em eixos da Unity) e os materiais"""
    j, r = x['jeito'], Ler(x['arq']); tex = x['arq'][:-6] + '_cor.png'; M = {'tinta': dict(tex=tex)}; L = []
    if j == 'pintado': L = [dict(forma(r), peca='Peça', material='tinta')]
    elif j == 'bau': h = struct.unpack_from('<3f', r.b, 0); r.i = 12; a, b = forma(r), forma(r); b['V'] = b['V'] + [0, h[0], h[1]]; L = [dict(a, peca='Corpo', material='tinta'), dict(b, peca='Tampa', material='tinta')]
    elif j == 'jarros':
        for k in range(4): L.append(dict(forma(r), peca='Jarro %d' % (k + 1), material='tinta')); n = r.n(); r.i += n * 12
        fila(L)
    elif j == 'frutas':
        if x['id'] != 'frutas': M['tinta']['tex'] = tex.replace(x['id'], 'frutas')
        for _ in range(r.n()): c = r.a(r.n('<B'), np.uint8).tobytes().decode('ascii'); r.n('<f'); L.append(dict(forma(r), peca=c.capitalize(), material='tinta'))
        fila(L)
    elif j == 'arma': p, f = r.n(), r.n(); L = [dict(V=r.a(p, d=3), cor=r.a(p, np.uint8, 4), F=r.a(f, np.int32, 3), peca='Peça', material='cor')]
    elif j == 'pedra':
        for _ in range(r.n()):
            c, a, _l = pedra(r)
            if c == x['qual']: L = [dict(a, peca='Pedra', material='pedra')]
        M = {'pedra': dict(tinta=pal['stone'])}
    elif j in ('escultura', 'peixe'):
        m = curta(r, j == 'peixe'); L = [dict(m, peca='Peça', material='cor')]
        if j == 'peixe' and x.get('tex'): m.pop('cor'); L = [dict(m, peca='Peça', material='tinta')]; M['tinta']['tex'] = x['tex']      # a cor do ponto é o balanço da nadadeira, não tinta
        if j == 'escultura': c = m['cor'] / 255.; L[0]['cor'] = cor8(np.array(pal['stone']) * 1.25 * (.45 + .55 * c[:, :1]))
    elif j == 'andira': p, k = r.n(), r.n(); f = r.a(p, d=14); L = [dict(V=f[:, :3], N=f[:, 3:6], cor=cor8(f[:, 6:9]), F=r.a(k // 3, np.uint16, 3).astype(np.int32), peca='Peça', material='cor')]
    elif j == 'ancia':
        T = np.dtype([('p', '<f4', 3), ('n', 'i1', 4), ('c', 'u1', 4), ('m', '<f4', 3)]); f = []
        for _ in range(8): n, k = r.n(), r.n(); q = r.a(n, T); t = r.a(k, np.int32, 3); f.append(dict(uv=q['m'][:, :2], V=q['p'], N=q['n'][:, :3].astype(np.float32), cor=np.hstack([q['c'][:, :3], np.full((n, 1), 255, np.uint8)]), F=t))
        f[0].pop('cor'); L = [dict(f[0], peca='Madeira', material='casca'), dict(f[4], peca='Copa', material='cor')]; M = {'casca': dict(tex=TEX + 'ancia_casca.png')}
    elif j == 'arvore':
        T_ = {a['nome']: a for a in (arvore(r) for _ in range(r.n()))}; m = T_[x['qual']]; w = m['madeira'][0]; h = x['alto']; fl = T_[x['folhas_de'] or x['qual']]['folha']; M = {'casca': dict(tex=TEX + 'arvores_casca.png', tinta=[1.7, 1.7, 1.7]), 'folha': dict(tex=TEX + 'arvores_folhas.png', tinta=[1.7, 1.7, 1.7], tipo='folha')}; n = len(w['V'])
        c = np.tile(m['casca'], (n, 1)) if w['X'].shape[1] == 2 else m['casca'] * w['X']; L = [dict(V=w['V'] * h, N=w['N'], F=w['F'], cor=cor8(c), uv=w['X'] if w['X'].shape[1] == 2 else None, peca='Madeira', material='casca' if w['X'].shape[1] == 2 else 'cor')]
        if 'ramos' in m:
            D, Q, C = [np.array(c) for c in x['flor']] if 'flor' in x else [np.array(pal[c]) * x['verde'] for c in ('leafdark', 'leaf', 'leaflight')]; tom = lambda l: np.where(l < .5, D + (Q - D) * l * 2, Q + (C - Q) * (l * 2 - 1)); H = m['miolo']; L.append(dict(V=H['V'] * h, N=H['N'], F=H['F'], cor=cor8(tom(np.clip(H['X'][:, :1], 0, 1) * .55)), peca='Folhas', material='cor'))
            for s in m['ramos'][:2]:
                at, gr, fr, fo, tam, luz, tm, rol = s[:, :3] * h, s[:, 3:6], s[:, 6:9], s[:, 9:12], s[:, 12:13] * h, s[:, 13:14], s[:, 14:17], s[:, 17]; pk = np.minimum(7, (rol * 8).astype(int)); ac = np.cross(fr, gr) * np.where(pk > 3, 1., -1.)[:, None]; col, lin = fl % 2 * 4 + pk % 4, fl // 2; V, N, U, K = [], [], [], []
                for jj, bo in enumerate((-.04, .07, -.06)):
                    v = jj / 2.
                    for i in (0, 1): of = ac * (i - .5) + gr * (v - .42) + fr * bo; V.append(at + of * tam); N.append(fo + of * .18); mg = lambda t: .012 + .976 * t; U.append(np.stack([(col + mg(i)) / 8, np.full(len(s), 1 - (lin + 1 - mg(v)) / 8)], 1)); K.append(tom(np.clip(luz + (v - .5) * .26, 0, 1)) * tm)
                n = len(s); g = np.arange(n)[:, None]; ix = lambda k: g + k * n; F = np.vstack([np.hstack([ix(a), ix(b), ix(c)]) for a, b, c in ((0, 2, 1), (1, 2, 3), (2, 4, 3), (3, 4, 5))]); L.append(dict(V=np.vstack(V), N=np.vstack(N), uv=np.vstack(U), cor=cor8(np.vstack(K)), F=F, peca='Folhas', material='folha'))
    if any(m['material'] == 'cor' for m in L): M['cor'] = dict()
    return L, {k: v for k, v in M.items() if any(m['material'] == k for m in L)}
def pacote(x, pal, TEX, saida):
    import json
    L, M = le(x, pal, TEX); buf = bytearray(); MA = []; tri = 0
    def poe(a):
        while len(buf) % 4: buf.append(0)
        i = len(buf); buf.extend(np.ascontiguousarray(a).tobytes()); return i
    for m in L:                                                # Unity: +X à direita, +Y para cima, frente +Z. Visualizador: frente -Y, Z para cima, X para a esquerda da figura. Troca de mão: o sentido do triângulo inverte
        V = np.stack([-m['V'][:, 0], -m['V'][:, 2], m['V'][:, 1]], 1).astype(np.float32); F = m['F'][:, ::-1]
        if m.get('N') is None: q = np.cross(V[F[:, 1]] - V[F[:, 0]], V[F[:, 2]] - V[F[:, 0]]); N = np.zeros_like(V); [np.add.at(N, F[:, k], q) for k in range(3)]
        else: N = np.stack([-m['N'][:, 0], -m['N'][:, 2], m['N'][:, 1]], 1)
        N = N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); lo = V.min(0); ex = max(float(np.ptp(V, axis=0).max()), 1e-6); z = np.zeros((len(V), 1)); uv = m.get('uv'); d = dict(peca=m['peca'], objeto=m['peca'], material=m['material'], oculta=[], n=len(V), t=len(F) * 3, lo=[float(a) for a in lo], ex=ex); tri += len(F)
        d['p'] = poe(np.hstack([np.round((V - lo) / ex * 65535), z]).astype(np.uint16)); d['nr'] = poe(np.hstack([np.round(N * 32767), z]).astype(np.int16)); d['uv'] = poe((np.zeros((len(V), 2)) if uv is None else uv).astype(np.float32)); d['i'] = poe(F.astype(np.uint32))
        if m.get('cor') is not None: d['cor'] = poe(m['cor'])
        MA.append(d)
    open(saida + '/malhas.bin', 'wb').write(bytes(buf)); json.dump(dict(malhas=MA, tri=tri, mats=M), open(saida + '/cru.json', 'w', encoding='utf-8'), ensure_ascii=False)
