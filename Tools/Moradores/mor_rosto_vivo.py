"""O rosto que se mexe dos moradores. Usado por mor_corpo.py.

Na textura: refaz os olhos dos dez rostos no mesmo desenho do shader (para as versões de longe) e fecha a boca de quem a
tinha pintada aberta. Na malha de perto: abre um corte ao longo da linha dos lábios, põe duas camadas de UV e sete formas.
  UV 2 = posição no rosto visto de frente, em decímetros a partir do meio dos olhos (x para a esquerda da pessoa, y para
         cima); fora do rosto e nas versões de longe o y passa de 50. É por ela que o shader desenha íris, pálpebras e cílios.
  UV 3 = dentro da boca (0 fora, 0,5 na borda do lábio, 1 no fundo) e altura entre os lábios (0 em cima, 1 embaixo).
Formas: fala, sorriso, triste, bico, testaE, testaD, franze. Medidas em pixels das fotos de mor_rosto.py (0,325 mm)."""
import json, os
import bmesh
from mathutils.bvhtree import BVHTree
import numpy as np

MPP = .000325
FORMAS = ('fala', 'sorriso', 'triste', 'bico', 'testaE', 'testaD', 'franze')


def R(**k): return k


# olhos: centros, meia largura, meia altura, raio da íris, cor da íris, área refeita (rx, ry), cílio (espessura, asa), testa: altura da
# sobrancelha; boca: canto a canto e a linha dos lábios em sete pontos; labio: refaz a boca (altura de cima, de baixo, cor sobre a pele, topo)
G = dict(
    zefa=R(o=((308, 434), (513, 438)), hw=43, hh=25, r=24, iris=(.33, .17, .08), area=(60, 46), cil=(.26, .30), testa=372, boca=(322, 498, (599.8, 606, 609.2, 610.1, 608, 604.5, 599)), queixo=750),
    jurema=R(o=((328, 377), (531, 379)), hw=42, hh=22, r=22, iris=(.30, .17, .10), area=(62, 40), cil=(.22, .12), testa=318, boca=(320, 520, (553.5, 553.5, 551, 552, 552.2, 552.5, 554)), queixo=670),
    damiao=R(o=((277, 220), (523, 222)), hw=43, hh=21, r=20.5, iris=(.28, .15, .08), area=(64, 36), cil=(.24, .0), testa=170, boca=(290, 512, (443.1, 443, 445, 446.2, 445, 442.5, 443.8)), queixo=700),
    bento=R(o=((301, 323), (515, 324)), hw=43, hh=21, r=20.5, iris=(.30, .20, .11), area=(62, 36), cil=(.22, .0), testa=268, boca=(348, 478, (548, 541, 536.5, 535, 536, 540, 546)), queixo=697, bigode=True),
    raimundo=R(o=((291, 397), (507, 397)), hw=41, hh=20.5, r=20, iris=(.32, .19, .10), area=(60, 36), cil=(.22, .0), testa=335, boca=(285, 505, (587, 604, 612, 613.8, 612.2, 605.5, 595.5)), queixo=745),
    halina=R(o=((298, 441), (532, 441)), hw=52, hh=29, r=27, iris=(.36, .47, .27), area=(84, 58), cil=(.30, .40), testa=378, boca=(338, 506, (647.2, 648, 646.5, 647.7, 646.5, 648.5, 647.7)), queixo=740),
    hideo=R(o=((287, 406), (519, 408)), hw=41, hh=20, r=20, iris=(.24, .14, .09), area=(66, 34), cil=(.26, .0), testa=346, boca=(300, 506, (599, 616, 629, 634, 629.5, 618, 601)), queixo=732,
            labio=(8, 13, (.86, .70, .66), 592, (404, 630, 122, 50))),
    tico=R(o=((290, 463), (515, 463)), hw=54, hh=35, r=30, iris=(.52, .32, .10), area=(82, 66), limpa=((282, 604, 46, 36), (519, 594, 48, 38)), cil=(.24, .10), testa=395, boca=(300, 506, (620.5, 628, 632, 633.3, 632, 627.5, 620)), queixo=739,
           labio=(9, 14, (.88, .68, .64), 603, (403, 636, 122, 46)), falha=(.0, .13)),
    tiao=R(o=((267, 397), (510, 397)), hw=50, hh=27, r=25, iris=(.30, .17, .08), area=(68, 42), cil=(.24, .0), testa=325, boca=(285, 520, (600, 618, 634.5, 640.6, 633.5, 616, 591)), queixo=763),
    cida=R(o=((297, 338), (550, 338)), hw=54, hh=36, r=31, iris=(.34, .19, .08), area=(88, 62), cil=(.32, .36), testa=262, boca=(300, 530, (523.1, 536, 545.5, 549.4, 547, 538.5, 527.8)), queixo=690,
           labio=(17, 24, (.92, .60, .56), 500, (415, 556, 128, 64))))


def suave(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


class Rosto:
    def __init__(self, nome, x0, z0):
        self.g = g = G[nome]; self.nome = nome; self.x0, self.z0 = x0, z0
        self.olhos = [self.m(*p) for p in g['o']]; self.hw, self.hh, self.r = g['hw'] * MPP, g['hh'] * MPP, g['r'] * MPP
        a, b, ys = g['boca']; self.bx = x0 + (a + b) / 2 * MPP; self.bw = (b - a) / 2 * MPP; self.cz = np.polyfit(np.array([-1, -.66, -.33, 0, .33, .66, 1]), [z0 + (800 - y) * MPP for y in ys], 6)
        self.bz = float(np.polyval(self.cz, 0)); self.meio = (self.olhos[0][0] + self.olhos[1][0]) / 2; self.tz = z0 + (800 - g['testa']) * MPP; self.qz = z0 + (800 - g['queixo']) * MPP
        self.esc = float(np.clip(self.bw / (106 * MPP), .88, 1.08)); self.canto = float(np.polyval(self.cz, -1) + np.polyval(self.cz, 1)) / 2 - self.bz        # quanto os cantos já sobem na escultura

    def m(self, px, py): return self.x0 + px * MPP, self.z0 + (800 - py) * MPP

    def linha(self, x):
        """Altura da linha dos lábios; além dos cantos segue reta."""
        t = (x - self.bx) / self.bw; return np.polyval(self.cz, np.clip(t, -1, 1))

    # ------------------------------------------------------------------------------------------------ pintura
    @staticmethod
    def _pele(q, cor, cx, cz, rx, rz, dentro=1., fora=1.4):
        """Cor da pele em volta de uma mancha, como função lisa: plano inclinado ajustado ao anel, sem os traços escuros."""
        u, v = (q[:, 2] - cx) / rx, (q[:, 3] - cz) / rz; d = np.hypot(u, v); a = (d > dentro) & (d < fora); A = np.stack([np.ones(a.sum()), u[a], v[a], u[a] * v[a]], 1); y = cor[a]; k = np.zeros((4, 3)); k[0] = np.median(y, 0)
        for _ in range(14):
            e = np.abs(y - A @ k).max(1); s = np.median(e) * 1.4 + .010; w = 1 / (1 + (e / s) ** 2) ** 1.5; k = np.linalg.lstsq(np.concatenate([A * w[:, None], np.eye(4)[1:] * .05 * np.sqrt(len(y))]), np.concatenate([y * w[:, None], np.zeros((3, 3))]), rcond=None)[0]
        return lambda x, z: np.clip(np.stack([np.ones(len(x)), np.clip((x - cx) / rx, -1, 1), np.clip((z - cz) / rz, -1, 1), np.clip((x - cx) / rx, -1, 1) * np.clip((z - cz) / rz, -1, 1)], 1) @ k, 0, 1)

    def pinta(self, px, texels):
        g = self.g; tons = []
        for lado, (cx, cz) in enumerate(self.olhos):
            f = 1 if lado == 0 else -1; rx, rz = g['area'][0] * MPP, g['area'][1] * MPP; q = texels(cx, cz, rx * 1.5, rz * 1.5, .6); q[:, 2] += cx; q[:, 3] += cz; r, c = q[:, 0].astype(int), q[:, 1].astype(int); cor = px[r, c, :3].copy()
            pele = self._pele(q, cor, cx, cz, rx, rz)(q[:, 2], q[:, 3]); d = np.hypot((q[:, 2] - cx) / rx, (q[:, 3] - cz) / rz); m = suave(1., .82, d)[:, None]; cor = cor * (1 - m) + pele * m
            t, y = (q[:, 2] - cx) / self.hw * f, (q[:, 3] - cz) / self.hh; tom = pele[(np.abs(t) < .5) & (y > 0) & (y < 1)].mean(0) * (.95, .90, .89); tons.append(tom)
            cor = self.olho(cor, t, y, q[:, 2] - cx, q[:, 3] - cz, f); px[r, c, :3] = np.where(d[:, None] < 1.02, cor, px[r, c, :3])
            # de longe o olho fecha pela transparência: 0,5 é a pálpebra, 0 a linha do cílio
            lid = suave(1.06, .96, np.abs(t)) * suave(1.45, 1.2, y - self.cima(t)) * suave(-.06, .04, y - self.baixo(t)); tr = suave(.26, .10, np.abs(y - self.baixo(t) - .12)) * suave(1.12, 1., np.abs(t)); px[r, c, 3] = np.where(d < 1.3, 1 - .5 * lid - .5 * tr * lid, px[r, c, 3])
        self.tom = np.mean(tons, 0)
        for ax, ay, ar, as_ in g.get('limpa', ()):
            cx, cz = self.m(ax, ay); rx, rz = ar * MPP, as_ * MPP; q = texels(cx, cz, rx * 1.4, rz * 1.4); q[:, 2] += cx; q[:, 3] += cz; r, c = q[:, 0].astype(int), q[:, 1].astype(int); cor = px[r, c, :3].copy()
            m = suave(1., .6, np.hypot((q[:, 2] - cx) / rx, (q[:, 3] - cz) / rz))[:, None]; px[r, c, :3] = cor * (1 - m) + self._pele(q, cor, cx, cz, rx, rz)(q[:, 2], q[:, 3]) * m
        if 'labio' in g:
            hc, hb, tinta, topo, (ax, ay, ar, as_) = g['labio']; cx, cz = self.m(ax, ay); rx, rz = ar * MPP, as_ * MPP; q = texels(cx, cz, rx * 1.4, rz * 1.4, .97); q[:, 2] += cx; q[:, 3] += cz; r, c = q[:, 0].astype(int), q[:, 1].astype(int)
            cor = px[r, c, :3].copy(); pele = self._pele(q, cor, cx, cz, rx, rz)(q[:, 2], q[:, 3]); d = np.hypot((q[:, 2] - cx) / rx, (q[:, 3] - cz) / rz); zt = self.z0 + (800 - topo) * MPP
            m = (suave(1., .86, d) * suave(zt + 3 * MPP, zt - 3 * MPP, q[:, 3]))[:, None]; cor = cor * (1 - m) + pele * m
            t = (q[:, 2] - self.bx) / self.bw; f = (q[:, 3] - self.linha(q[:, 2])) / MPP; k = np.clip(1 - np.abs(t) ** 1.9, 0, 1); alto = hc * k * (1 - .20 * np.exp(-(t / .11) ** 2)); fundo = hb * np.clip(1 - np.abs(t) ** 2.4, 0, 1) ** .9
            lb = pele * np.array(tinta); s = 2.2; cima = suave(alto + s, alto - s, f) * (f >= 0); baixo = suave(fundo + s, fundo - s, -f) * (f < 0); dentro = (np.abs(t) < 1.02)
            cor = cor * (1 - (cima * dentro)[:, None]) + lb * np.array([.86, .80, .80]) * (cima * dentro)[:, None]
            luz = 1 + .13 * np.exp(-((-f - fundo * .48) / (fundo * .26 + 1)) ** 2) * suave(.8, .2, np.abs(t)); cor = cor * (1 - (baixo * dentro)[:, None]) + lb * luz[:, None] * (baixo * dentro)[:, None]
            som = np.exp(-((-f - hb - 7) / 5) ** 2) * suave(.62, .1, np.abs(t)) * .13; cor *= 1 - som[:, None]
            esp = 1.5 * np.clip(1.06 - np.abs(t), 0, 1) ** .4; tr = suave(esp + .9, esp - .4, np.abs(f)) * suave(1.05, .97, np.abs(t)); esc = pele * np.array([.34, .22, .22]); cor = cor * (1 - .9 * tr[:, None]) + esc * .9 * tr[:, None]
            px[r, c, :3] = np.where(d[:, None] < 1.02, np.clip(cor, 0, 1), px[r, c, :3])
        return px

    @staticmethod
    def cima(t): return .98 * np.clip(1 - t * t, 0, 1) ** .60 - .10 * t

    @staticmethod
    def baixo(t): return -.92 * np.clip(1 - t * t, 0, 1) ** .80 - .10 * t

    def olho(self, cor, t, y, dx, dz, f):
        """O mesmo desenho de Villager.shader (EyeInk), olho aberto e olhar de frente. t cresce para o nariz."""
        g = self.g; esp, asa = g['cil']; aa = .05; cu, lo = self.cima(t), self.baixo(t); dentro = suave(-aa, aa, cu - y) * suave(-aa, aa, y - lo) * (np.abs(t) < 1)
        tom = np.array([.90, .87, .83]) * (1 - .34 * suave(.55, -.05, cu - y))[:, None] * (1 - .12 * np.abs(t))[:, None]; d = np.hypot(dx, dz - self.hh * .04) / self.r; I = np.array(g['iris'])
        b = suave(1., .86, d)[:, None]; claro = (.62 + .85 * suave(.45, -.80, dz / self.r))[:, None]; tom = tom * (1 - b) + I * claro * (1 - .55 * suave(.70, .98, d))[:, None] * b
        p = suave(.50, .38, d)[:, None]; tom = tom * (1 - p) + np.array([.04, .025, .025]) * p; tom = tom * (1 - .30 * suave(.45, -.05, cu - y) * b[:, 0])[:, None]
        h = suave(.27, .16, np.hypot(dx - self.r * .32 * -1, dz - self.r * .40) / self.r)[:, None]; tom = tom * (1 - h) + np.array([.98, .97, .95]) * h
        cor = cor * (1 - dentro[:, None]) + tom * dentro[:, None]
        dobra = suave(.16, .03, np.abs(y - cu * .92 - .50)) * suave(1., .55, np.abs(t)); cor = cor * (1 - .30 * dobra)[:, None]
        e = esp * (.55 + .45 * suave(.7, -.6, t)); cil = suave(e + aa, e - aa, np.abs(y - cu - e * .5)) * suave(1.05, .92, t) * suave(-1.05 - asa * .6, -.98, t)
        if asa > 0: ex = np.clip(-t - .9, 0, 1); linha = self.cima(np.clip(t, -.94, 1)) + ex * 1.1; cil = np.maximum(cil, suave(e * (1 - ex / (asa + .1)) + aa, 0, np.abs(y - linha - e * .4)) * (t < -.88) * suave(-.9 - asa, -.9 - asa * .5, t))
        cor = cor * (1 - .92 * cil[:, None]) + np.array([.085, .05, .045]) * .92 * cil[:, None]
        inf = suave(.13, .02, np.abs(y - lo + .03)) * suave(1.02, .8, np.abs(t)); return cor * (1 - .38 * inf)[:, None]

    # ------------------------------------------------------------------------------------------------ malha
    def corta(self, o, cab, cor_vert):
        """Corte da boca: a faixa entre os lábios nasce fechada (0,7 mm) e as formas a abrem."""
        me = o.data; e = .00036; bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); xs = np.array([v.co.x for v in bm.verts]); lin = self.linha(xs)
        for v, l in zip(bm.verts, lin): v.co.z -= l
        boca_y = np.median([v.co.y for v in bm.verts if abs(v.co.x - self.bx) < self.bw * .5 and abs(v.co.z) < .006 and v.co.y < cab.y - .03])
        lim = {v.index for v in bm.verts if v.co.y < boca_y + .034 and not (self.g.get('bigode') and cor_vert[v.index])}; tag = bm.verts.layers.int.new('ok')
        for v in bm.verts: v[tag] = 1 if v.index in lim else 0
        n0 = len(bm.verts)

        def corte(co, no, meia, alta):
            fs = [f for f in bm.faces if all(v[tag] for v in f.verts) and abs(f.calc_center_median().x - self.bx) < meia and abs(f.calc_center_median().z) < alta]
            geom = fs + list({x for f in fs for x in f.edges}) + list({x for f in fs for x in f.verts}); r = bmesh.ops.bisect_plane(bm, geom=geom, dist=4e-5, plane_co=co, plane_no=no)
            for x in r['geom_cut']:
                if isinstance(x, bmesh.types.BMVert): x[tag] = 1
        for k in np.linspace(-1, 1, 27): corte((self.bx + k * self.bw, 0, 0), (1, 0, 0), self.bw * 1.12, .013)
        for z in (.0085, .0045, .0018, e, 0, -e, -.0018, -.0045, -.0085): corte((0, 0, z), (0, 0, 1), self.bw * (1.12 if abs(z) > e * 1.1 else 1.03), .012)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
        fz = {}
        for v in bm.verts: fz[v.index] = v.co.z
        bm.verts.index_update(); ok = [v[tag] for v in bm.verts]; f = np.array([v.co.z for v in bm.verts])
        for v in bm.verts: v.co.z += float(self.linha(np.array([v.co.x]))[0])
        bm.verts.layers.int.remove(tag); bm.to_mesh(me); bm.free(); me.update()
        P = np.array([v.co[:] for v in me.vertices]); t = (P[:, 0] - self.bx) / self.bw; ok = np.array(ok, bool); self.boca_y = float(boca_y); self.e = e
        cheio = np.clip(1 - .5 * np.abs(f) / e, 0, 1); dentro = np.where(ok & (np.abs(t) < 1.003), np.where(np.abs(t) < .998, cheio, np.minimum(cheio, .5)), 0.); dentro[np.abs(f) > e * 1.2] = 0
        arvore = BVHTree.FromPolygons([tuple(p) for p in P], [tuple(q.vertices) for q in me.polygons]); atras = np.zeros(len(P), bool)
        for i in np.where(ok & (np.abs(t) < .99) & (np.abs(f) < .002 + np.where(f > 0, .0045, .009) * np.clip(1 - t * t, 0, 1)))[0]:
            h = arvore.ray_cast((P[i, 0], self.boca_y - .2, P[i, 2]), (0, 1, 0)); atras[i] = h[0] is not None and h[0].y < P[i, 1] - .0012
        # e o que está bem atrás da boca, visto por algum furo da dobra, também é fundo
        funda = ~ok & (P[:, 1] > self.boca_y + .030) & (P[:, 1] < self.boca_y + .12) & (np.abs(t) < 1.1) & (np.abs(f) < .028); self.funda = funda
        dentro[atras | funda] = 1; self.atras = atras
        ponte = sum(1 for a in me.edges if all(ok[i] and abs(t[i]) < 1 for i in a.vertices) and f[a.vertices[0]] * f[a.vertices[1]] < -1e-9 and max(dentro[i] for i in a.vertices) < .4)
        self.f, self.t, self.ok, self.dentro = f, t, ok, dentro; print('[ros]', self.nome, 'pontes entre os lábios', ponte); print('[ros]', self.nome, 'corte', n0, '->', len(P), 'fundo', int((dentro == 1).sum()), 'borda', int((dentro == .5).sum()), 'boca y', round(self.boca_y, 4), 'cantos mm', round(self.canto * 1000, 1)); return P

    def camadas(self, o, cab):
        me = o.data; P = np.array([v.co[:] for v in me.vertices]); N = np.array([v.normal[:] for v in me.vertices]); self.origem = (self.meio, (self.olhos[0][1] + self.olhos[1][1]) / 2)
        face = (P[:, 1] < cab.y - .012) & (np.abs(P[:, 0] - self.meio) < .078) & (P[:, 2] > self.bz - .05) & (P[:, 2] < self.tz + .02) & (N[:, 1] < .25)
        for cx, cz in self.olhos:        # em volta dos olhos valem também as dobrinhas viradas para trás
            perto = (np.abs(P[:, 0] - cx) < self.hw * 1.5) & (np.abs(P[:, 2] - cz) < self.hh * 2.4) & (P[:, 1] < cab.y - .012); face |= perto & (P[:, 1] < np.median(P[perto & face, 1]) + .014)
        face |= self.dentro > .4        # o fundo da boca só é pintado onde a posição no rosto vale
        a = np.stack([(P[:, 0] - self.origem[0]) * 10, (P[:, 2] - self.origem[1]) * 10 + np.where(face, 0, 50)], 1); alt = np.where(self.atras | self.funda, .5, np.clip(.5 - self.f / (2 * self.e), 0, 1)); b = np.stack([self.dentro, alt], 1)
        vi = np.array([l.vertex_index for l in me.loops])
        for nome, v in (('rosto', a), ('boca', b)): c = me.uv_layers.new(name=nome); c.data.foreach_set('uv', v[vi].astype(np.float32).ravel())
        me.uv_layers.active_index = 0; me.uv_layers[0].active_render = True

    @staticmethod
    def longe(o):
        me = o.data; n = len(me.loops)
        for nome, v in (('rosto', (0, 50)), ('boca', (0, 0))): me.uv_layers.new(name=nome).data.foreach_set('uv', np.tile(np.array(v, np.float32), n))
        me.uv_layers.active_index = 0; me.uv_layers[0].active_render = True

    def formas(self, o, cab, bigode):
        """As sete formas, em milímetros de rosto adulto; a do Tico encolhe com a cabeça dele."""
        me = o.data; P = np.array([v.co[:] for v in me.vertices]); x, y, z = P.T; f, t, ok = self.f, self.t, self.ok; at = np.abs(t); s = np.sign(t); mm = .001 * self.esc; bw = self.bw
        frente = suave(self.boca_y + .060, self.boca_y + .028, y); cabeca = suave(self.qz - .030, self.qz - .008, z); dentro = self.dentro > .4; D = {}
        ab = np.where(ok & (at < 1), f < -1e-6, False)                    # abaixo do corte
        # fala: o lábio de baixo abre em arco e o queixo desce junto
        prof = np.clip(1 - at ** 2, 0, 1) ** 1.1; A = 11.5 * mm; lam = np.exp(-(np.clip(-f, 0, None) / (13 * mm)) ** 1.6); jx = suave(.072, .026, np.abs(x - self.bx)); ramp = np.where(at < 1, ab * 1., 0)
        g = np.clip((at - 1) * bw, 0, None) + 1e-4; ramp = np.where(at >= 1, suave(g, -g * 1.5, f), ramp); ramp = np.where(ok, ramp, suave(.004, -.012, f))
        dz = -A * ramp * (prof * lam + .62 * jx * (1 - lam)) * frente * suave(self.qz - .034, self.qz - .004, z); d = np.zeros_like(P); d[:, 2] = dz; d[:, 1] = -dz * .20 * (1 - lam)
        w = np.clip((self.dentro - .5) * 2, 0, 1); borda = np.where(f >= -1e-6, .9 * mm * prof, -A * prof); d[dentro, 2] = (borda * (1 - w) - A * .46 * prof * w)[dentro]; d[dentro, 1] = (9 * mm * prof ** .6 * w)[dentro]; a = self.atras; d[a, 2] = -A * .46 * prof[a]; d[a, 1] = 9 * mm * prof[a] ** .6; sobe = ok & ~a & (f > self.e * 1.5) & (at < 1); d[sobe, 2] = .9 * mm * prof[sobe] * np.exp(-(f[sobe] / (6 * mm)) ** 2)
        D['fala'] = d
        # campo comum das bordas da boca: some para longe dos lábios e além dos cantos
        gv = np.exp(-(f / (15 * mm)) ** 2) * frente; hx = np.where(at < 1, at ** 1.7, np.exp(-(np.clip(at - 1, 0, None) * bw / (15 * mm)) ** 2)); d = np.zeros_like(P); h = hx * gv
        bo = [np.exp(-(((x - self.bx) / (.5 * bw * 2 + 7 * mm) - q) ** 2 * 5.5 + ((z - self.bz - 25 * mm) / (13 * mm)) ** 2)) * frente for q in (-1, 1)]; bc = bo[0] + bo[1]
        d[:, 2] = 5.2 * mm * h + 2.6 * mm * bc; d[:, 0] = s * 3.6 * mm * h; d[:, 1] = 1.6 * mm * h - 2.0 * mm * bc; D['sorriso'] = d
        baixa = (4.2 * mm + max(self.canto, 0) * .62); d = np.zeros_like(P); d[:, 2] = -baixa * h; d[:, 0] = -s * (1.2 * mm + max(self.canto, 0) * .16) * h; q = np.exp(-(t / .45) ** 2) * np.exp(-(f / (8 * mm)) ** 2) * frente; d[:, 2] += .9 * mm * q; D['triste'] = d
        d = np.zeros_like(P); fora = np.where(at < 1, at, np.exp(-(np.clip(at - 1, 0, None) * bw / (17 * mm)) ** 2)); d[:, 0] = -s * bw * .27 * fora * gv; d[:, 1] = -3.4 * mm * np.exp(-(t / .7) ** 2) * np.exp(-(f / (12 * mm)) ** 2) * frente; D['bico'] = d
        # testa: a sobrancelha sobe com a pele em volta; franzir junta as duas e baixa a ponta de dentro
        fr = suave(self.boca_y + .075, self.boca_y + .040, y); teto = suave(self.tz + .034, self.tz + .014, z); acima = suave(self.olhos[0][1] + self.hh * 1.05, self.tz - .004, z)
        for nome, lado in (('testaE', 0), ('testaD', 1)):
            cx = self.olhos[lado][0]; fo = -1 if lado == 0 else 1; w = np.exp(-((x - cx - fo * 1 * mm) / (25 * mm)) ** 4) * acima * teto * fr; d = np.zeros_like(P); d[:, 2] = 4.6 * mm * w * (1 - .25 * np.clip((x - cx) * fo / (25 * mm), -1, 1)); D[nome] = d
        d = np.zeros_like(P)
        for lado in (0, 1):
            cx = self.olhos[lado][0]; fo = -1 if lado == 0 else 1; ix = cx - fo * self.hw * .80; w = np.exp(-(((x - ix) / (17 * mm)) ** 2)) * acima * teto * fr; d[:, 2] -= 3.6 * mm * w; d[:, 0] -= fo * 2.4 * mm * w
        D['franze'] = d
        if self.g.get('bigode'):
            for k in ('fala', 'bico', 'triste', 'sorriso'): D[k][bigode] *= .25 if k != 'fala' else 0
        o.shape_key_add(name='base')
        for nome in FORMAS:
            k = o.shape_key_add(name=nome); q = P + D[nome]; k.data.foreach_set('co', q.astype(np.float32).ravel()); m = np.linalg.norm(D[nome], axis=1); print('[ros]', self.nome, nome, 'verts', int((m > 1e-4).sum()), 'max mm', round(m.max() * 1000, 1))

    def forra(self, o):
        """O que só se vê com a boca aberta é o lado de dentro dela: o jogo não desenha faces de costas e, por elas, apareciam
        lascas de pele entre os dentes. Marca só essas faces (a camada é por canto), sem tocar nas vizinhas."""
        me = o.data; K = me.shape_keys.key_blocks; B = np.array([v.co[:] for v in K['base'].data]); F, S_, U = (np.array([v.co[:] for v in K[k].data]) - B for k in ('fala', 'sorriso', 'bico')); tri = [tuple(p.vertices) for p in me.polygons]
        uv = np.zeros(len(me.loops) * 2, np.float32); boca = me.uv_layers['boca'].data; boca.foreach_get('uv', uv); uv = uv.reshape(-1, 2); ini = [p.loop_start for p in me.polygons]; A = 11.5 * .001 * self.esc; vistos = {}
        def olha(arv, a, d, fim=.4):
            """Primeira face de frente no caminho."""
            a = np.array(a, float)
            for _ in range(14):
                h = arv.ray_cast(tuple(a), d, fim)
                if h[0] is None: return None
                if h[1].dot(d) < 0: return h[2]
                a = np.array(h[0]) + np.array(d) * 1e-5
            return None
        dirs = [(np.sin(g), np.cos(g), 0) for g in np.radians((0, 32, -32))]
        for pf, ps, pb in ((1, 0, 0), (1, 1, 0), (.45, 1, 0), (.5, 0, .8)):
            Q = B + F * pf + S_ * ps + U * pb; arv = BVHTree.FromPolygons([tuple(p) for p in Q], tri); lin = np.where(self.dentro == .5)[0]
            for q in np.linspace(-.97, .97, 90):
                x0 = self.bx + q * self.bw; perto = lin[np.abs(B[lin, 0] - x0) < .0032]
                if not len(perto): continue
                x = float(Q[perto, 0].mean()); za, zb = Q[perto, 2].max(), Q[perto, 2].min()
                for z in np.arange(zb - .001, za + .001, .00045):
                    for d in dirs:
                        f = olha(arv, (x - d[0] * .15, self.boca_y - d[1] * .15, z), d)
                        if f is not None and f not in vistos and uv[ini[f]:ini[f] + 3, 0].mean() < .5: vistos[f] = Q[list(tri[f])]
        arv = BVHTree.FromPolygons([tuple(p) for p in B], tri); n = 0
        for f, q in vistos.items():
            c = B[list(tri[f])].mean(0); nf = np.cross(B[tri[f][1]] - B[tri[f][0]], B[tri[f][2]] - B[tri[f][0]])
            if any(nf @ np.array(d) < 0 and arv.ray_cast(tuple(c - np.array(d) * 2e-4), tuple(-np.array(d)), .4)[0] is None for d in dirs): continue        # já se vê de boca fechada: é lábio
            n += 1
            for k in range(3): x = float(B[tri[f][k], 0]); prof = max(float(np.clip(1 - ((x - self.bx) / self.bw) ** 2, 0, 1)) ** 1.1, .05); uv[ini[f] + k] = (1, float(np.clip((float(self.linha(np.array([x]))[0]) + .0009 - q[k, 2]) / ((A + .0009) * prof), .02, .98)))
        boca.foreach_set('uv', uv.ravel()); print('[ros]', self.nome, 'corte: faces vistas só de boca aberta', len(vistos), 'forradas', n)

    def ficha(self, pasta):
        u = lambda p: [round((p[0] - self.origem[0]) * 10, 5), round((p[1] - self.origem[1]) * 10, 5)]; g = self.g; d = lambda v: round(float(v) * 10, 5)
        json.dump(dict(eyeL=u(self.olhos[0]), eyeR=u(self.olhos[1]), eyeSize=[d(self.hw), d(self.hh)], irisRadius=d(self.r), iris=list(g['iris']), lid=[round(float(v), 3) for v in self.tom], lash=list(g['cil']),
                       mouth=[round((self.bx - self.origem[0]) * 10, 5), d(self.bw)], open=d(11.5 * .001 * self.esc), gap=list(g.get('falha', (0, 0))), smile=round(self.canto * 1000, 2)), open(os.path.join(pasta, self.nome + '_rosto.json'), 'w'), indent=1)
