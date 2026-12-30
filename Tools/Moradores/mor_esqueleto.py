"""O esqueleto completo dos cinco do acampamento. Usado por mor_corpo.py, por último.

A Meshy entrega 22 ossos e pesos largos: o cotovelo dobra como mangueira, a pele do antebraço torce como papel de bala, os
dedos são uma peça só e cabelo, saia e panos ficam presos ao ombro. Aqui entram, sempre como filhos dos 22 (o Humanoid do
Unity continua igual), as articulações que faltam, e os pesos são refeitos:
  meias-juntas   ombro, cotovelo, punho, quadril, joelho, tornozelo: giram metade e seguram o volume da dobra
  torções        três níveis no antebraço e dois no braço: a palma vira sem estrangular a pele
  dedos          três ossos em cada um dos dez
  cadeias        cabelo comprido, saia, vestido, faixa, pano do ombro e brincos, movidos por mola no jogo
Quem calcula tudo no jogo é VillagerJoints.cs, com a ficha <nome>_rig.json (no eixo do Unity, em metros).
Pesos: cada membro é repartido pela distância ao plano da junta, com passagem da largura do próprio membro."""
import json, os
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def uni(v): v = np.asarray(v, float); return v / (np.linalg.norm(v) + 1e-12)


LADO = (('E', 'Left', 1), ('D', 'Right', -1))
# cabelo comprido: de que altura para baixo se solta (m acima da junta da cabeça) e quem é cabelo, pela cor
CABELO = dict(matinta=dict(solta=.055, fim=.98), carmem=dict(solta=.045, fim=.90))
SAIA = dict(matinta=dict(cintura=.965, barra=.35), carmem=dict(cintura=.955, barra=.31), chiquinha=dict(cintura=1.02, barra=.27))


# o ponto mais baixo do queixo (y, z)
QUEIXO = dict(matinta=(-.100, 1.523), justino=(-.089, 1.457), carmem=(-.089, 1.474), jorge=(-.105, 1.636), cosme=(-.078, 1.000), boiadeiro=(-.088, 1.577), chiquinha=(-.080, 1.434))


class Corpo:
    def __init__(self, o, ro, nome, cor):
        self.o, self.ro, self.nome, self.cor = o, ro, nome, cor; me = o.data; K = me.shape_keys.key_blocks['base'].data; self.P = np.array([v.co[:] for v in K]); self.n = len(self.P)
        self.osso = {b.name: (np.array(b.head_local), np.array(b.tail_local)) for b in ro.data.bones}; self.nomes = [g.name for g in o.vertex_groups]; self.W = np.zeros((self.n, len(self.nomes)))
        for v in me.vertices:
            for g in v.groups: self.W[v.index, g.group] = g.weight
        self.W /= np.maximum(self.W.sum(1, keepdims=True), 1e-9); self.A = np.array([e.vertices[:] for e in me.edges]); d = np.linalg.norm(self.P[self.A[:, 0]] - self.P[self.A[:, 1]], axis=1); self.pw = 1 / np.maximum(d, 5e-4)
        self.den = np.maximum(np.bincount(self.A[:, 0], self.pw, self.n) + np.bincount(self.A[:, 1], self.pw, self.n), 1e-12); self.novos = []; self.ficha = dict(meias=[], torcoes=[], maos=[], cadeias=[]); self.pedacos()

    def pedacos(self):
        pai = np.arange(self.n)
        def r(a):
            while pai[a] != a: pai[a] = pai[pai[a]]; a = pai[a]
            return a
        for a, b in self.A.tolist(): pai[r(a)] = r(b)
        self.pc = np.array([r(i) for i in range(self.n)]); self.lista = [np.where(self.pc == k)[0] for k in np.unique(self.pc)]

    def alisa(self, V, voltas, fator=.5):
        V = np.array(V, float); a, b = self.A.T
        for _ in range(voltas): V += fator * ((np.bincount(a, self.pw * V[b], self.n) + np.bincount(b, self.pw * V[a], self.n)) / self.den - V)
        return V

    def c(self, nome):
        """Coluna de um osso, criada se não existe."""
        if nome not in self.nomes: self.nomes.append(nome); self.W = np.concatenate([self.W, np.zeros((self.n, 1))], 1)
        return self.nomes.index(nome)

    def osso_novo(self, nome, pai, a, b): self.novos.append((nome, pai, np.array(a, float), np.array(b, float))); self.c(nome)

    def soma(self, nomes): return sum(self.W[:, self.nomes.index(k)] for k in nomes if k in self.nomes)

    def raio(self, no, eixo, fam, lo, hi):
        d = self.P - no; t = d @ eixo; k = (np.abs(t) < .018) & (fam > .6)
        return float(np.clip(np.median(np.linalg.norm(d[k] - t[k, None] * eixo, axis=1)) if k.sum() > 5 else lo, lo, hi))

    # -------------------------------------------------------------------------------------------- braços e pernas
    def membro(self, l, ing, sg, partes, juntas, lim, meia, soltar=None):
        """Reparte um membro inteiro: parte de dentro (tronco), osso de cima, de baixo e ponta, com meias-juntas entre eles."""
        P = self.P; cima, baixo, ponta = (ing + k for k in partes); a, b, c = (self.osso[k][0] for k in (cima, baixo, ponta)); t = self.osso[ponta][1]
        fams = [cima, baixo, ponta] + ([ing + 'ToeBase'] if ponta.endswith('Foot') else []); fam = np.clip(self.alisa(self.soma(fams), 8), 0, 1); fam[self.soma(fams) > .995] = 1
        if self.nome == 'justino' and ponta.endswith('Foot'):        # o fundilho largo da calça vai com a coxa: preso ao quadril, virava uma aba quando ele senta
            lado = sg * P[:, 0]; fam = np.maximum(fam, suave(a[2] - .075, a[2] - .165, P[:, 2]) * suave(.0, .022, lado) * (self.soma([k for k in self.nomes if 'Arm' in k or 'Hand' in k]) < .2))
        dedao = self.soma([ing + 'ToeBase']) / np.maximum(self.soma(fams), 1e-6) if len(fams) > 3 else None
        d1, d2 = uni(b - a), uni(c - b); d3 = d2 if ponta.endswith('Foot') else uni(t - c); r1, r2 = self.raio(b, uni(d1 + d2), fam, *lim[0]), self.raio(c, uni(d2 + d3), fam, *lim[1])
        c1 = suave(-r1, r1, (P - b) @ uni(d1 + d2)); c2 = suave(-r2, r2, (P - c) @ uni(d2 + d3)) * (c1 > .5); tr = (fam < 1) * 1.; nomes = []
        for no, q in zip(juntas, (a, b, c)): nm = 'zx_%s_%s' % (no, l); nomes.append(nm)
        self.osso_novo(nomes[0], ing + meia if meia else 'Hips', a, a + d1 * .05); self.osso_novo(nomes[1], cima, b, b + d2 * .05); self.osso_novo(nomes[2], baixo, c, c + d3 * .04)
        self.ficha['meias'] += [dict(osso=nomes[0], pai=ing + meia if meia else 'Hips', filho=cima), dict(osso=nomes[1], pai=cima, filho=baixo), dict(osso=nomes[2], pai=baixo, filho=ponta)]
        resto = self.W.copy(); resto[:, [self.nomes.index(k) for k in fams]] = 0; sr = resto.sum(1, keepdims=True); raiz = self.nomes.index(ing + meia if meia else 'Hips'); vazio = sr[:, 0] < 1e-6; resto[vazio, raiz] = 1; resto /= resto.sum(1, keepdims=True)
        meio = lambda x: (np.clip(1 - 2 * x, 0, 1), 1 - np.abs(2 * x - 1), np.clip(2 * x - 1, 0, 1)); f0, fm, f1 = meio(fam); W = resto * f0[:, None]; W[:, self.c(nomes[0])] += fm
        u0, um, u1 = meio(c1); v0, vm, v1 = meio(c2); G = {cima: f1 * u0, nomes[1]: f1 * um, baixo: f1 * u1 * v0, nomes[2]: f1 * u1 * vm, ponta: f1 * u1 * v1}
        self.W = W; return dict(G=G, a=a, b=b, c=c, d1=d1, d2=d2, dedao=dedao, r=(r1, r2), nomes=nomes)

    def braco(self, l, ing, sg):
        m = self.membro(l, ing, sg, ('Arm', 'ForeArm', 'Hand'), ('ombro', 'cotovelo', 'punho'), ((.028, .062), (.018, .034)), 'Shoulder'); G = m['G']; P = self.P
        # torções: no braço, a pele do ombro não gira com o cotovelo; no antebraço, o giro da mão se espalha até o cotovelo
        def niveis(orig, a, b, lista, tipo):
            t = (P - a) @ uni(b - a) / np.linalg.norm(b - a); w = G.pop(orig); pos = [q for q, _ in lista]
            for i, (q, f) in enumerate(lista):
                nm = 'zx_%s%d_%s' % (tipo, i, l); self.osso_novo(nm, orig, a + (b - a) * q, a + (b - a) * min(q + .2, 1.1)); self.ficha['torcoes'].append(dict(osso=nm, base=orig, f=f, tipo=tipo))
                lo = suave(pos[i - 1], q, t) if i else 1; hi = 1 - suave(q, pos[i + 1], t) if i + 1 < len(lista) else 1; self.W[:, self.c(nm)] += w * lo * hi
        niveis(ing + 'Arm', m['a'], m['b'], ((.10, 0.), (.48, .5), (.86, 1.)), 'braco'); niveis(ing + 'ForeArm', m['b'], m['c'], ((.12, 0.), (.50, .45), (.88, .9)), 'ante')
        for k, w in G.items(): self.W[:, self.c(k)] += w
        return m

    def perna(self, l, ing, sg):
        m = self.membro(l, ing, sg, ('UpLeg', 'Leg', 'Foot'), ('quadril', 'joelho', 'tornozelo'), ((.040, .085), (.022, .045)), ''); G = m['G']; pe = G.pop(ing + 'Foot'); td = np.clip(m['dedao'], 0, 1); self.W[:, self.c(ing + 'ToeBase')] += pe * td; self.W[:, self.c(ing + 'Foot')] += pe * (1 - td)
        for k, w in G.items(): self.W[:, self.c(k)] += w

    # -------------------------------------------------------------------------------------------- dedos
    def dedos(self, l, ing, g):
        P = self.P; f, s, n, b0, u, S, H = (g[k] for k in ('f', 's', 'n', 'b0', 'u', 'S', 'H')); mao = self.nomes.index(ing + 'Hand'); w = self.W[:, mao].copy(); grosso = float(np.clip(g['grosso'], .0055, .0125)); J = []; usado = np.zeros(self.n)
        pol = np.zeros(self.n, bool); pol[g['polegar']['v']] = True; meios = np.array([d['meio'] for d in g['dedos']]); C = np.exp(-((S[:, None] - meios) / (g['larg'] * .36)) ** 2) + 1e-9
        for k, d in enumerate(g['dedos']): x = np.zeros(self.n, bool); x[d['v']] = True; C[x] = 0; C[x, k] = 1
        C /= C.sum(1, keepdims=True)
        maior = max(d['ponta'] - g['corte'] for d in g['dedos'])
        for k, d in enumerate(g['dedos']):
            Lv = max(d['ponta'] - g['corte'], .66 * maior); q3 = d['ponta']; q0, q1, q2 = q3 - 1.30 * Lv, q3 - .70 * Lv, q3 - .33 * Lv; p = [d['linha'](q) for q in (q0, q1, q2, q3)]; nm = ['zx_dedo%d%d_%s' % (k, i, l) for i in range(3)]; m = w * C[:, k] * ~pol
            e = min(.010, Lv * .13); k0, k1, k2 = suave(q0 - e, q0 + e * 1.6, u), suave(q1 - e, q1 + e, u), suave(q2 - e, q2 + e, u)
            for i in range(3): self.osso_novo(nm[i], ing + 'Hand' if i == 0 else nm[i - 1], p[i], p[i + 1])
            for i, v in enumerate((k0 * (1 - k1), k1 * (1 - k2), k2)): self.W[:, self.c(nm[i])] += m * v; usado += m * v
            J.append(dict(ossos=nm, pontos=p))
        t = g['polegar']; v0, pe, comp = t['dir'], t['base'], np.linalg.norm(t['ponta'] - t['base']); x = (P - pe) @ v0 / comp; rd = np.linalg.norm(P - pe - ((P - pe) @ v0)[:, None] * v0, axis=1) / comp
        p = [pe - v0 * comp * .34, pe + v0 * comp * .10, pe + v0 * comp * .58, t['ponta']]; nm = ['zx_polegar%d_%s' % (i, l) for i in range(3)]; livre = np.clip(w - usado, 0, None); c0 = np.where(pol, 1, suave(.62, .34, rd) * (S > meios.max() - g['larg'])) * suave(-.55, .12, x); c0 = np.where(pol & (x > .12), 1, c0); k1, k2 = suave(-.05, .24, x) * np.where(pol, 1, .5), suave(.46, .68, x) * pol
        for i in range(3): self.osso_novo(nm[i], ing + 'Hand' if i == 0 else nm[i - 1], p[i], p[i + 1])
        for i, v in enumerate((c0 * (1 - k1), c0 * k1 * (1 - k2), c0 * k1 * k2)): self.W[:, self.c(nm[i])] += livre * v; usado += livre * v
        self.W[:, mao] = np.clip(w - usado, 0, None); E = self.eixo; self.ficha['maos'].append(dict(lado=l, frente=E(f), palma=E(n), polegarPara=E(s), grosso=round(grosso, 5), dedos=[dict(ossos=d['ossos'], pontos=[c for q in d['pontos'] for c in E(q)]) for d in J], polegar=dict(ossos=nm, pontos=[c for q in p for c in E(q)]), polegarEixo=E(t['eixo'])))
        print('[esq]', self.nome, l, 'dedos mm', [[round(1000 * np.linalg.norm(d['pontos'][i + 1] - d['pontos'][i])) for i in range(3)] for d in J], 'polegar', [round(1000 * np.linalg.norm(p[i + 1] - p[i])) for i in range(3)], 'grosso', round(grosso * 1000, 1))

    @staticmethod
    def eixo(v): return [round(float(-v[0]), 5), round(float(v[2]), 5), round(float(-v[1]), 5)]

    # -------------------------------------------------------------------------------------------- cadeias
    def cadeia(self, nome, pai, pts, tipo, dirc=(0, 0, 0), **k):
        nm = ['zx_%s_%d' % (nome, i) for i in range(len(pts) - 1)]
        for i in range(len(nm)): self.osso_novo(nm[i], pai if i == 0 else nm[i - 1], pts[i], pts[i + 1])
        self.ficha['cadeias'].append(dict(ossos=nm, pontos=[c for q in pts for c in self.eixo(q)], tipo=tipo, dir=self.eixo(dirc), **k)); return nm

    def entrega(self, mask, partes):
        """Dá às cadeias a fração mask de cada vértice; partes = {osso: peso dentro dela}."""
        self.W *= (1 - mask)[:, None]; tot = sum(partes.values()) + 1e-9
        for k, w in partes.items(): self.W[:, self.c(k)] += mask * w / tot

    def fora_do_braco(self):
        """Cabelo encostado no braço é cabelo: só o que está junto do osso do antebraço e da mão fica com eles."""
        perto = np.full(self.n, 9.)
        for _, ing, _ in LADO:
            for a, b in (('ForeArm', 'Hand'),): p, q = self.osso[ing + a][0], self.osso[ing + b][1]; e = q - p; t = np.clip((self.P - p) @ e / (e @ e), 0, 1); perto = np.minimum(perto, np.linalg.norm(self.P - p - t[:, None] * e, axis=1))
        return perto > .050

    def brincos(self):
        for l, sg in (('E', 1), ('D', -1)):
            if 'marca_' + l not in self.nomes: continue
            j = self.nomes.index('marca_' + l); k = np.where(self.W[:, j] > .1)[0]; self.W[:, j] = 0; z = self.P[k, 2]; topo = self.P[k][z > z.max() - .003].mean(0); nm = self.cadeia('brinco' + l, 'Head', [topo, np.append(topo[:2], z.min())], 'brinco'); self.W[k] = 0; self.W[k, self.c(nm[0])] = 1

    def capa(self):
        """A capa da Matinta cai do ombro e acompanha o braço de cima, nunca o antebraço, que a esticava."""
        r, v, b = self.cor.T; P = self.P; longe = np.min([np.linalg.norm(P - self.osso[i + 'Hand'][0], axis=1) for _, i, _ in LADO], axis=0); m = ((b > r * 1.30) & (v > r * 1.2) & (v > .09) & (P[:, 2] > 1.0) & (P[:, 2] < 1.53) & (longe > .115)) * 1.
        m = np.minimum(self.alisa(m, 2) * 1.6, 1) * (m > 0); V = self.W.copy()
        for l, ing, _ in LADO:
            for j, k in enumerate(self.nomes):
                if k.endswith('_' + l) and any(t in k for t in ('cotovelo', 'ante', 'punho')) or k == ing + 'Hand': V[:, self.c('zx_braco2_' + l)] += V[:, j] * .6; V[:, self.nomes.index('Spine')] += V[:, j] * .4; V[:, j] = 0
        a, b_ = self.A.T; k = (m[a] > 0) & (m[b_] > 0); a, b_ = a[k], b_[k]; den = np.bincount(a, minlength=self.n) + np.bincount(b_, minlength=self.n)
        for _ in range(10):
            for j in np.where(V[m > 0].max(0) > 1e-4)[0]: x = V[:, j]; y = np.bincount(a, x[b_], self.n) + np.bincount(b_, x[a], self.n); V[:, j] = np.where(den > 0, .5 * x + .5 * y / np.maximum(den, 1), x)
        self.W = self.W * (1 - m)[:, None] + V * m[:, None]; print('[esq] matinta capa', int((m > .5).sum()))

    def cabelo(self):
        g = CABELO[self.nome]; P = self.P; cab = self.osso['Head'][0]; c = self.cor; r, v, b = c.T; lum = c.sum(1) / 3; sat = c.max(1) - c.min(1)
        if self.nome == 'matinta': e = (lum < .17) & (sat < .10) & (P[:, 2] > .97) & ~((b > r * 1.35) & (v > r * 1.25) & (lum > .085)) | (lum > .40) & (sat < .13) & (P[:, 2] > 1.25) & (P[:, 2] < 1.80) & (np.abs(P[:, 0]) > .022) & (P[:, 0] > 0)
        else: e = (r > .30) & (v / (r + 1e-6) > .22) & (v / (r + 1e-6) < .58) & (b / (r + 1e-6) < .40) & (P[:, 2] > .93)
        m = self.alisa(e * 1., 5); m = suave(.35, .65, m); m = suave(.2, .8, self.alisa(m, 3)); m *= self.fora_do_braco() if self.nome == 'carmem' else self.pc == self.pc[int(np.argmin(np.abs(P[:, 0]) + np.abs(P[:, 2] - cab[2] - .06) + 3 * (P[:, 1] - P[:, 1].min()) * (np.abs(P[:, 0]) < .03)))]
        topo = cab[2] + g['solta']; alto = P[:, 2]; preso = suave(topo - .10, topo + .03, alto); self.pelo = m; az = np.degrees(np.arctan2(P[:, 0], -(P[:, 1] - cab[1] - .01)))        # 0 na frente, 90 à esquerda da pessoa
        # mechas da frente, dos lados e de trás; cada uma com quatro ossos, pelo meio do cabelo em cada altura
        ang = (38, -38, 92, -92, 142, -142, 180); D = np.abs((az[:, None] - np.array(ang) + 180) % 360 - 180); K = np.exp(-(D / 24) ** 2) + 1e-6; K /= K.sum(1, keepdims=True); partes = {}; solto = m * (1 - preso)
        for j, a in enumerate(ang):
            k = (m > .6) & (D[:, j] < 30); fim = np.percentile(P[k, 2], 1.5) if k.sum() > 30 else topo - .1
            if topo - fim < .16: K[:, j] = 1e-6; continue
            zs = np.linspace(topo, fim, 5); pts = []
            for z in zs: q = k & (np.abs(alto - z) < .035); pts.append(np.append(P[q].mean(0)[:2], z) if q.sum() > 3 else (np.append(pts[-1][:2], z) if pts else np.append(cab[:2], z)))
            nm = self.cadeia('mecha%d' % j, 'Head', pts, 'cabelo'); passo = zs[0] - zs[1]
            for i, n_ in enumerate(nm):
                x = (topo - alto) / passo - i; sobe = suave(-.45, .45, x) if i else 1; desce = 1 - suave(.55, 1.45, x) if i < 3 else 1; partes[n_] = (j, sobe * desce)
        K /= K.sum(1, keepdims=True); W0 = {n_: K[:, j] * w for n_, (j, w) in partes.items()}
        # o cabelo todo é da cabeça; o que passa da nuca, das mechas
        pr = m * preso; self.entrega(m, {**{n_: solto * w for n_, w in W0.items()}, 'Head': pr}); print('[esq]', self.nome, 'cabelo', int((m > .5).sum()), 'soltos', int((solto > .5).sum()), 'mechas', len(partes) // 4)

    def canela(self, zb):
        """Corpo de uma peça só (Chiquinha): a canela e o pé que aparecem sob a barra são das pernas, não da saia."""
        P, c = self.P, self.cor; r = np.zeros(self.n, bool)
        if self.nome != 'chiquinha': return r
        for _, ing, _ in LADO: a, b = self.osso[ing + 'Leg'][0], self.osso[ing + 'Foot'][0]; t = np.clip((P[:, 2] - b[2]) / (a[2] - b[2]), 0, 1); r |= (np.hypot(P[:, 0] - b[0] - t * (a[0] - b[0]), P[:, 1] - b[1] - t * (a[1] - b[1])) < .085) & (P[:, 2] < .51) & (c[:, 2] < c[:, 0]) & ((c[:, 0] < .60) | (P[:, 2] < zb + .06)) | (P[:, 2] < zb - .05)
        print('[esq]', self.nome, 'canelas fora da saia', int(r.sum())); return r

    def saia(self):
        g = SAIA[self.nome]; P = self.P; zc, zb = g['cintura'], g['barra']; hip = self.osso['Hips'][0]; anda = np.array([self.pc == self.pc[i] for i in [int(np.argmax(np.where((P[:, 2] > .5) & (P[:, 2] < .8), np.hypot(P[:, 0], P[:, 1] - hip[1]), -1)))]])[0]
        pelo = getattr(self, 'pelo', np.zeros(self.n)); braco = self.soma([k for k in self.nomes if any(t in k for t in ('Arm', 'Hand', 'ante', 'braco', 'dedo', 'polegar', 'punho', 'cotovelo'))]); rad = np.hypot(P[:, 0] - hip[0], P[:, 1] - hip[1]); m = anda * suave(zc + .02, zc - .10, P[:, 2]) * (1 - pelo) * (braco < .3) * ~self.canela(zb)
        # pernas de pele ou meia que sobem por dentro da saia ficam com as pernas
        N = 12; ang = np.arange(N) * 360 / N; az = np.degrees(np.arctan2(P[:, 0] - hip[0], -(P[:, 1] - hip[1]))); D = np.abs((az[:, None] - ang + 180) % 360 - 180); K = np.clip(1 - D / (360 / N), 0, 1); K = K * K * (3 - 2 * K); partes = {}; zs = np.linspace(zc - .03, zb, 5)
        for j, a in enumerate(ang):
            dr = np.array([np.sin(np.radians(a)), -np.cos(np.radians(a)), 0]); pts = []
            for z in zs: q = (m > .5) & (D[:, j] < 20) & (np.abs(P[:, 2] - z) < .05); pts.append(np.append(hip[:2], z) + dr * (np.percentile(rad[q], 70) if q.sum() > 2 else .12))
            nm = self.cadeia('saia%02d' % j, 'Hips', pts, 'saia', dr); passo = zs[0] - zs[1]
            for i, n_ in enumerate(nm): x = (zs[0] - P[:, 2]) / passo - i; partes[n_] = K[:, j] * (suave(-.5, .5, x) if i else 1) * (1 - suave(.5, 1.5, x) if i < 3 else 1)
        self.entrega(m, partes); print('[esq]', self.nome, 'saia', int((m > .5).sum()))

    def forro(self):
        """O forro liso das costas da Matinta anda com o pano que está por cima dele: com pesos próprios, furava a capa no ombro."""
        F = [k for k in self.lista if len(k) > 300 and np.ptp(self.cor[k], axis=0).max() < .004]; f = np.concatenate(F); r, v, b = self.cor.T; pano = (b > r * 1.30) & (v > r * 1.2) & (v > .09) & (self.P[:, 2] > 1.0) & (self.P[:, 2] < 1.53); pano[f] = False; q = np.where(pano)[0]
        for i in f: d = ((self.P[q] - self.P[i]) ** 2).sum(1); k = np.argpartition(d, 8)[:8]; w = 1 / (d[k] + 4e-5); self.W[i] = (self.W[q[k]] * w[:, None]).sum(0) / w.sum()
        print('[esq] forro segue a capa', len(f), 'pontos em', len(F), 'peça')

    def chapeu(self):
        """O chapéu da Matinta gira inteiro com a cabeça e tem osso próprio, no meio da aba: ela dorme com ele sobre o rosto."""
        P = self.P; cab = self.osso['Head'][0]; L = [k for k in self.lista if P[k, 2].min() > cab[2] - .02]; aba = max(L, key=lambda k: np.ptp(P[k, 0]) * (P[k, 2].max() > P[:, 2].max() - .12)); lo, hi = P[aba].min(0) - .02, P[aba].max(0) + .02
        pecas = [k for k in L if k is aba or (P[k] > lo).all() and (P[k] < hi).all() and P[k, 2].mean() > P[aba, 2].min() + .06 and len(k) < 900]; k = np.concatenate(pecas); r = np.hypot(P[aba, 0], P[aba, 1] - P[aba, 1].mean()); borda = P[aba][r > r.max() * .8]; c = np.array((0, borda[:, 1].min() * .5 + borda[:, 1].max() * .5, np.median(borda[:, 2])))
        self.osso_novo('zx_chapeu', 'Head', c, c + np.array((0, 0, .10))); self.W[k] = 0; self.W[k, self.c('zx_chapeu')] = 1; print('[esq] chapéu', len(k), 'em', len(pecas), 'peças; meio da aba', c.round(3), 'largura', round(float(np.ptp(P[aba, 0])), 3))

    def justino_panos(self):
        P = self.P; grandes = sorted(self.lista, key=len, reverse=True)
        # o chapéu tem osso próprio: deitado, ele o inclina sobre os olhos. A cabeça do osso fica na aba da frente, onde o chapéu gira
        ch = next(k for k in grandes if P[k, 2].max() > P[:, 2].max() - .004); aba = P[ch][P[ch, 1] < P[ch, 1].min() + .02].mean(0); self.osso_novo('zx_chapeu', 'Head', np.array((0, aba[1] + .02, aba[2])), np.array((0, aba[1] + .02, aba[2] + .10))); self.W[ch] = 0; self.W[ch, self.c('zx_chapeu')] = 1; print('[esq] chapéu', len(ch), 'aba', aba.round(3))
        def acha(x0, x1, z0, z1): return next(k for k in grandes if x0 < P[k, 0].mean() < x1 and P[k, 2].min() < z0 and P[k, 2].max() > z1 and len(k) > 250 and np.ptp(P[k, 0]) < .24)
        pano, faixa = acha(.05, .25, 1.05, 1.40), acha(.05, .25, .75, 1.0); self.W[pano] = 0; self.W[faixa] = 0; alto = P[pano, 2].max(); frente = P[pano, 1] < P[pano][P[pano, 2] > alto - .03, 1].mean()
        # em cima do ombro o pano é da camisa que está debaixo dele; cada ponto divide com os que estão a 3 cm
        W0 = self.W.copy(); T, arv = self.camisa(np.concatenate([pano, faixa])); preso = np.stack([self.sob(arv, T, p, W0) for p in P[pano]]); preso = np.stack([preso[((P[pano] - p) ** 2).sum(1) < .0009].mean(0) for p in P[pano]]); self.panos = []; self.pano = pano; self.faixa = faixa
        for nome, lado in (('panof', frente), ('panot', ~frente)):
            k = pano[lado]; z = P[k, 2]; zs = np.linspace(alto - .07, z.min(), 4); pts = []
            for q in zs: e = k[np.abs(z - q) < .03]; pts.append(np.append(P[e, :2].mean(0), q) if len(e) else np.append(pts[-1][:2], q))
            nm = self.cadeia(nome, 'Spine', pts, 'pano', (0, -1 if nome == 'panof' else 1, 0)); passo = zs[0] - zs[1]; sol = suave(alto - .03, alto - .13, z); self.panos.append((pts, (0, -1 if nome == 'panof' else 1, 0), k)); self.W[k] = 0; self.W[k, :preso.shape[1]] = preso[lado] * (1 - sol)[:, None]
            for i, n_ in enumerate(nm): x = (zs[0] - z) / passo - i; self.W[k, self.c(n_)] += sol * (suave(-.5, .5, x) if i else 1) * (1 - suave(.5, 1.5, x) if i < 2 else 1)
        k = faixa; z = P[k, 2]; zs = np.linspace(z.max() - .05, z.min(), 5); pts = [np.append(P[k[np.abs(z - q) < .04], :2].mean(0), q) for q in zs]; self.panos.append((pts, tuple(uni((.55, -.83, 0))), k)); nm = self.cadeia('faixa', 'Hips', pts, 'faixa', uni((.55, -.83, 0))); passo = zs[0] - zs[1]; sol = suave(z.max() - .01, z.max() - .08, z); self.W[k, self.c('Hips')] = 1 - sol
        for i, n_ in enumerate(nm): x = (zs[0] - z) / passo - i; self.W[k, self.c(n_)] += sol * (suave(-.5, .5, x) if i else 1) * (1 - suave(.5, 1.5, x) if i < 3 else 1)

    def camisa(self, sem):
        """A superfície debaixo de um pano: tudo menos ele, e só peças grandes (o colar não o segura)."""
        me = self.o.data; me.calc_loop_triangles(); T = np.array([t.vertices[:] for t in me.loop_triangles]); fora = np.zeros(self.n, bool); fora[sem] = True
        for k in self.lista:
            if len(k) < 300: fora[k] = True
        T = T[~fora[T].any(1)]; return T, BVHTree.FromPolygons(self.P.tolist(), T.tolist())

    def sob(self, arv, T, q, W):
        p, _, i, _ = arv.find_nearest(Vector(q)); b = np.clip(np.linalg.lstsq(np.vstack([self.P[T[i]].T, np.ones(3) * .3]), np.append(p, .3), rcond=None)[0], 0, 1); return (b / b.sum()) @ W[T[i]]

    def apoios(self):
        """O que cada gomo do pano do ombro, e da ponta da faixa sobre a calça, tem debaixo do meio e das beiradas (VillagerJoints.Lay): o ponto da camisa, os ossos dele e
        quanto a face de dentro do pano está para dentro da linha dos ossos. Com os pesos já prontos."""
        T, arv = self.camisa(np.concatenate([self.pano, self.faixa])); fichas = [c for c in self.ficha['cadeias'] if c['tipo'] in ('pano', 'faixa')]
        for ficha, (pts, dr, k) in zip(fichas, self.panos):
            dr = np.array(dr, float); lado = np.array((-dr[1] if ficha['tipo'] == 'faixa' else 1., dr[0] if ficha['tipo'] == 'faixa' else 0., 0)); L = []; Q = self.P[k]; X = Q @ lado; braco = [i for i, n in enumerate(self.nomes) if 'braco' in n or 'cotovelo' in n or 'Arm' in n]
            vao = np.array([(q - np.array(h[0])) @ dr if h[0] is not None else 9. for q, h in ((q, arv.ray_cast(Vector(q + dr * .10), Vector(-dr), .30)) for q in Q)])

            def ponto(gomo, ao, x, p, dentro):
                h = arv.ray_cast(Vector(p + dr * .10), Vector(-dr), .30)
                if h[0] is None: return
                q = np.array(h[0]); b = np.clip(np.linalg.lstsq(np.vstack([self.P[T[h[2]]].T, np.ones(3) * .3]), np.append(q, .3), rcond=None)[0], 0, 1); w = (b / b.sum()) @ self.W[T[h[2]]]
                if gomo >= 0 and w[braco].sum() > .25: return
                j = np.argsort(-w)[:4]; j = j[w[j] > .02]; w = w[j] / w[j].sum()
                L.append(dict(gomo=gomo, ao=ao, lado=round(float(x), 4), folga=round(float((q - p) @ dr + max(dentro, .005)), 5), ponto=self.eixo(q), ossos=[self.nomes[i] for i in j], pesos=[round(float(v), 4) for v in w]))
            if ficha['tipo'] == 'pano': ponto(-1, 0., 0., pts[0], 0.)
            for i in range(len(pts) - 1):
                for ao in (.4, .7, 1.):
                    c = pts[i] + (pts[i + 1] - pts[i]) * ao; perto = np.abs(Q[:, 2] - c[2]) < .03
                    if perto.sum() < 4: continue
                    e, d = X[perto].min() - c @ lado, X[perto].max() - c @ lado
                    for x in (e * .92, e * .5, 0., d * .5, d * .92):
                        m = perto & (np.abs(X - c @ lado - x) < .025)
                        if m.sum() < 2: continue
                        vazio = np.percentile(vao[m], 10)
                        if vazio < 1: ponto(i, ao, x, c + lado * x, vazio)
            ficha['largo'] = self.eixo(lado); ficha['apoios'] = L
        print('[esq]', self.nome, 'apoios', [len(c['apoios']) for c in fichas])

    def cabeca(self):
        """O crânio é rígido: rosto, mandíbula e barba giram inteiros; só abaixo da linha que vai do queixo à nuca o pescoço dobra."""
        yc, zc = QUEIXO[self.nome]; P = self.P; W = self.W; cab = self.c('Head'); fora = [i for i, n in enumerate(self.nomes) if n.startswith(('zx_', 'marca_'))]
        d = (P[:, 2] - zc - .35 * (P[:, 1] - yc)) / 1.0595; s = suave(-.030, -.002, d); hy = self.osso['Head'][0][1]
        # a boca e o queixo são da cabeça mesmo quando têm a cor do cabelo
        face = (np.abs(P[:, 0]) < .040) & (P[:, 1] < yc + .045) & (d > -.002); preso = W[:, fora][face].sum(1) if fora else np.zeros(1); W[face] = 0; W[face, cab] = 1
        cor = self.cor; gola = np.zeros(self.n, bool)
        if self.nome == 'jorge':
            gola = (cor[:, 2] > .85 * cor[:, 0]) & (cor.sum(1) > .75) & (P[:, 2] < zc + .075) & (P[:, 2] > zc - .12) & (np.abs(P[:, 0]) < .16); gola |= (cor[:, 2] > 1.25 * cor[:, 0]) & (P[:, 2] < zc + .075) & (P[:, 2] > zc - .12) & (np.abs(P[:, 0]) < .16); gola |= (np.abs(P[:, 0]) > .073) & (P[:, 2] < zc + .034) & (P[:, 2] > zc - .06) & (np.abs(P[:, 0]) < .16) & (W[:, cab] > 0); t = W[gola][:, [cab, self.c('neck')]].sum(1); W[np.ix_(gola, [cab, self.c('neck')])] = 0; W[gola, self.c('Spine')] += t
        pele = (np.abs(P[:, 0]) < .095) & (P[:, 1] < hy + .085) & (W[:, fora].sum(1) < .05) & ~gola; h = W[:, cab].copy(); falta = np.where(pele, np.maximum(s - h, 0), 0); W *= np.where(falta > 0, (1 - h - falta) / np.maximum(1 - h, 1e-6), 1)[:, None]; W[:, cab] = np.where(falta > 0, s, h)
        print('[esq]', self.nome, 'cabeça rígida em', int((falta > .02).sum()), 'vértices; boca e queixo soltos do cabelo', int((preso > .02).sum()), 'gola', int(gola.sum()))

    def rigidos(self):
        """Fivelas, botões, pulseiras, frascos: cada pecinha solta gira inteira."""
        n = 0; cab = self.osso['Head'][0][2]
        for k in self.lista:
            t = np.ptp(self.P[k], axis=0)
            if len(k) < 420 and np.linalg.norm(t) < .15 and self.P[k, 2].max() < cab + .02 or len(k) < 12: self.W[k] = self.W[k].mean(0); n += 1
        print('[esq]', self.nome, 'pecinhas rígidas', n)

    def panturrilhas(self):
        """Até onde a perna vai atrás e à frente do osso da canela, no alto e embaixo: (atrás, frente) x 2 por perna. É ela que empurra a saia."""
        s = []
        for _, ing, _ in LADO:
            b = self.ro.data.bones[ing + 'Leg']; a, e = np.array(b.head_local), np.array(self.ro.data.bones[ing + 'Foot'].head_local); d = e - a; L = np.linalg.norm(d); d /= L; tras = uni(np.array((0, 1, 0)) - d * d[1])
            q = self.P - a; t = q @ d / L; fora = q @ tras; w = self.W[:, self.nomes.index(ing + 'Leg')]; lado = np.linalg.norm(q - np.outer(q @ d, d) - np.outer(fora, tras), axis=1)
            s += [round(float(x), 4) for lo, hi in ((.10, .55), (.45, .85)) for k in [(w > .5) & (t > lo) & (t < hi) & (lado < .12)] for x in ((np.percentile(fora[k], 98.5), -fora[k].min()) if k.sum() > 20 else (0., 0.))]
        self.ficha['panturrilhas'] = s; print('[esq] panturrilhas', self.nome, s)

    def fecha(self, outros):
        """Quatro ossos por vértice, ossos novos na armadura, pesos nas três malhas e a ficha."""
        W = np.clip(self.W, 0, None); k = np.argsort(-W, 1)[:, 4:]; np.put_along_axis(W, k, 0, 1); W[W < .004] = 0; W /= np.maximum(W.sum(1, keepdims=True), 1e-9); self.W = W; ro = self.ro
        bpy.ops.object.select_all(action='DESELECT'); ro.select_set(True); bpy.context.view_layer.objects.active = ro; bpy.ops.object.mode_set(mode='EDIT'); eb = ro.data.edit_bones
        for nome, pai, a, b in self.novos:
            e = eb.new(nome); e.head = a; e.tail = b if np.linalg.norm(b - a) > .004 else a + np.array((0, 0, .01)); e.parent = eb[pai]; e.use_connect = False
        bpy.ops.object.mode_set(mode='OBJECT'); me = self.o.data; me.calc_loop_triangles(); tri = [t.vertices[:] for t in me.loop_triangles]; arv = BVHTree.FromPolygons(self.P.tolist(), tri); Tn = np.array(tri)
        for m in [self.o] + outros:
            if m is self.o: Wm = W
            else:
                Q = np.array([v.co[:] for v in m.data.vertices]); Wm = np.zeros((len(Q), W.shape[1]))
                for i, q in enumerate(Q): p, _, t, _ = arv.find_nearest(Vector(q)); T = self.P[Tn[t]]; b = np.clip(np.linalg.lstsq(np.vstack([T.T, np.ones(3) * .3]), np.append(p, .3), rcond=None)[0], 0, 1); Wm[i] = (b / b.sum()) @ W[Tn[t]]
                k = np.argsort(-Wm, 1)[:, 4:]; np.put_along_axis(Wm, k, 0, 1); Wm /= Wm.sum(1, keepdims=True)
            m.vertex_groups.clear()
            for j, nome in enumerate(self.nomes):
                g = m.vertex_groups.new(name=nome); ii = np.where(Wm[:, j] > 0)[0]; q = np.round(Wm[ii, j], 4)
                for x in np.unique(q): g.add(ii[q == x].tolist(), float(x), 'REPLACE')
        print('[esq]', self.nome, 'ossos', len(ro.data.bones), 'pesos por vértice', float((W > 0).sum(1).mean().round(2)))


def monta(o, ro, nome, cor, pega, outros, saida, reparo=None):
    """cor: cor (n, 3) de cada vértice na pintura; pega: o que mor_mao.segura devolveu."""
    c = Corpo(o, ro, nome, cor)
    for l, ing, sg in LADO: c.braco(l, ing, sg); c.perna(l, ing, sg)
    for l, ing, sg in LADO: c.dedos(l, ing, pega['pega' + l]['ossos'])
    if nome == 'matinta': c.capa()
    if nome in CABELO: c.cabelo()
    if nome in SAIA: c.saia()
    c.cabeca(); c.rigidos(); c.brincos()
    if nome == 'matinta': c.chapeu(); c.forro()
    if nome == 'justino': c.justino_panos()
    if reparo: reparo(c)
    if nome == 'justino': c.apoios()
    c.fecha(outros); c.panturrilhas(); json.dump(c.ficha, open(os.path.join(saida, nome + '_rig.json'), 'w'), indent=0); return c
