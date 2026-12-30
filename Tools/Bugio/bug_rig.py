"""Rig do Bugio Ruivo a partir do modelo do Meshy (Art/Meshy/bugio_fonte/bugio_rig.fbx).
O rig do Meshy é de humano: aqui ele vira rig de macaco. Braços 30 % mais longos, cauda de seis ossos,
dedos de duas juntas que fecham no bastão, o bastão (osso filho da mão direita), a pinha solta, mandíbula para o ronco, três ossos de capa e raiz no chão. A textura ganha a máscara
do shader de criatura (alfa 0,5 = pelo, que recebe a cor do tier; 1 = brilho da ferrugem e dos olhos).
Uso: blender -b --python bug_rig.py   -> Builds/bugio/bugio.blend e bugio_cor.png"""
import heapq, math, os, sys
import numpy as np
import bpy
from mathutils import Vector

AQUI = os.path.dirname(os.path.abspath(__file__))
FONTE = os.path.abspath(os.path.join(AQUI, '..', '..', 'Art', 'Meshy', 'bugio_fonte'))
OUT = os.path.abspath(os.path.join(AQUI, '..', '..', 'Builds', 'bugio')); os.makedirs(OUT, exist_ok=True)
NOMES = dict(Hips='quadril', Spine02='coluna1', Spine01='coluna2', Spine='torax', neck='pescoco', Head='cabeca',
             LeftShoulder='ombro_E', LeftArm='braco_E', LeftForeArm='antebraco_E', LeftHand='mao_E',
             RightShoulder='ombro_D', RightArm='braco_D', RightForeArm='antebraco_D', RightHand='mao_D',
             LeftUpLeg='coxa_E', LeftLeg='canela_E', LeftFoot='pe_E', LeftToeBase='dedosp_E',
             RightUpLeg='coxa_D', RightLeg='canela_D', RightFoot='pe_D', RightToeBase='dedosp_D')
X0, ESTICA = .32, 1.30          # braços: além de X0 tudo estica em x
N_CAUDA = 6
BASTAO = (-.6, -.5, .80)        # meio do bastão na pose de repouso (em pé, a ponta para cima)


def estica(x): return math.copysign(X0 + (abs(x) - X0) * ESTICA, x) if abs(x) > X0 else x
def suave(a, b, x): t = min(1., max(0., (x - a) / (b - a))); return t * t * (3 - 2 * t)


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(FONTE, 'bugio_rig.fbx'))
ro = bpy.data.objects['Armature']; o = bpy.data.objects['char1']
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
ro.animation_data_clear()
bpy.ops.object.select_all(action='SELECT'); bpy.context.view_layer.objects.active = ro
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
ro.name = 'bugio_rig'; ro.data.name = 'bugio_rig'; o.name = 'bugio'; o.data.name = 'bugio'
me = o.data; n = len(me.vertices)
P = np.array([v.co[:] for v in me.vertices])
print('[bug] altura', P[:, 2].max(), 'largura', P[:, 0].min(), P[:, 0].max())

# ------------------------------------------------------------------ cor de cada vértice (da textura)
img = bpy.data.images.load(os.path.join(FONTE, 'bugio_base_color.png')); W, H = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, 4)
uv = np.zeros((n, 2)); uvl = me.uv_layers[0].data
for l in me.loops: uv[l.vertex_index] = uvl[l.index].uv[:]
C = px[np.clip((uv[:, 1] * H).astype(int), 0, H - 1), np.clip((uv[:, 0] * W).astype(int), 0, W - 1), :3]

# ------------------------------------------------------------------ vértices soldados e cascas
chave = {}; sold = np.zeros(n, int)
for i, p in enumerate(P): sold[i] = chave.setdefault((round(p[0], 5), round(p[1], 5), round(p[2], 5)), len(chave))
m = len(chave); Q = np.zeros((m, 3)); Q[sold] = P; viz = [set() for _ in range(m)]
for e in me.edges:
    a, b = sold[e.vertices[0]], sold[e.vertices[1]]
    if a != b: viz[a].add(b); viz[b].add(a)
casca = -np.ones(m, int); k = 0
for i in range(m):
    if casca[i] >= 0: continue
    st = [i]; casca[i] = k
    while st:
        a = st.pop()
        for b in viz[a]:
            if casca[b] < 0: casca[b] = k; st.append(b)
    k += 1
corpo = np.argmax(np.bincount(casca)); print('[bug] cascas', k, 'corpo', int((casca == corpo).sum()))


def geodesica(origem, limite=9.):
    d = np.full(m, np.inf); d[origem] = 0; h = [(0., origem)]
    while h:
        x, a = heapq.heappop(h)
        if x > d[a] or x > limite: continue
        for b in viz[a]:
            y = x + float(np.linalg.norm(Q[a] - Q[b]))
            if y < d[b]: d[b] = y; heapq.heappush(h, (y, b))
    return d


# ------------------------------------------------------------------ cauda: tubo fino que sai do quadril
topo = int(np.argmax(np.where(casca == corpo, Q[:, 2], -9))); d0 = geodesica(topo)
baixo = (casca == corpo) & (Q[:, 2] < .7) & (Q[:, 1] > .02)
ponta = int(np.argmax(np.where(baixo, d0, -9))); dp = geodesica(ponta)
print('[bug] ponta da cauda', Q[ponta].round(3))
passo = .05; centros = []; fim = None
for i in range(80):
    anel = np.where((dp >= i * passo) & (dp < (i + 1) * passo))[0]
    if len(anel) == 0: continue
    c = Q[anel].mean(0); raio = np.linalg.norm(Q[anel] - c, axis=1).max(); print('[bug]   anel', i, len(anel), round(float(raio), 3), c.round(2))
    if raio > .085 and i > 3: fim = i * passo; break
    centros.append(c)
centros = np.array(centros); comp = fim; print('[bug] cauda: comprimento', round(comp, 3), 'aneis', len(centros), 'base', centros[-1].round(3))
cauda_s = np.where(dp < comp, comp - dp, -1.)            # distância desde a base, nos soldados
# juntas igualmente espaçadas ao longo do eixo do tubo (da base para a ponta)
eixo = centros[::-1]; arco = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(eixo, axis=0), axis=1))]); arco *= comp / arco[-1]
juntas = np.array([[np.interp(comp * j / N_CAUDA, arco, eixo[:, c]) for c in range(3)] for j in range(N_CAUDA + 1)])
juntas[-1] = Q[ponta]

# ------------------------------------------------------------------ capa: o musgo (cinza-esverdeado) do corpo
r, g, b = C[:, 0], C[:, 1], C[:, 2]
musgo = (g > r * 1.02) & (b > r * .80) & (g < b * 1.35) & (np.maximum(g, b) > .16) & (P[:, 2] > .78) & (P[:, 2] < 1.36) & (casca[sold] == corpo)
# alisa: vale o voto dos vizinhos (a textura tem contornos escuros dentro da capa)
voto = np.zeros(m); cnt = np.zeros(m); np.add.at(voto, sold, musgo.astype(float)); np.add.at(cnt, sold, 1); voto /= cnt
for _ in range(2):
    novo = voto.copy()
    for i in range(m):
        if viz[i]: novo[i] = .5 * voto[i] + .5 * np.mean([voto[j] for j in viz[i]])
    voto = novo
capa = (voto[sold] > .5) & (P[:, 2] > .78) & (P[:, 2] < 1.36)
# os farrapos da barra passam do corte de altura e a textura deles é escura: seguem o pano a que estão ligados (sem isto viram fios esticados)
cs = np.zeros(m, bool); cs[sold[capa]] = True
for _ in range(6):
    novos = [i for i in range(m) if not cs[i] and viz[i] and any(cs[j] and Q[j][1] > .05 and abs(Q[i] - Q[j]).max() < .05 for j in viz[i]) and Q[i][1] > .05 and Q[i][2] < .80]
    if not novos: break
    cs[novos] = True
capa = cs[sold]; print('[bug] capa', int(capa.sum()))

# ------------------------------------------------------------------ malha: braços mais longos
for v in me.vertices:
    if v.co.z > .9: v.co.x = estica(v.co.x)
P[:, 0] = [estica(x) if z > .9 else x for x, z in zip(P[:, 0], P[:, 2])]

# ------------------------------------------------------------------ ossos
bpy.ops.object.select_all(action='DESELECT'); ro.select_set(True); bpy.context.view_layer.objects.active = ro
bpy.ops.object.mode_set(mode='EDIT'); eb = ro.data.edit_bones
for velho in ('head_end', 'headfront'):
    if velho in eb: eb.remove(eb[velho])
for velho, novo in NOMES.items(): eb[velho].name = novo
for bn in eb: bn.use_connect = False
for bn in eb:
    if bn.head.z > .9: bn.head.x = estica(bn.head.x); bn.tail.x = estica(bn.tail.x)
for L, s in (('_E', 1), ('_D', -1)):
    mao = eb['mao' + L]; punho = mao.head.copy(); pontas = P[(P[:, 0] * s > abs(punho.x) + .02)]
    fim_mao = Vector((s * pontas[:, 0].__abs__().max(), punho.y, punho.z - .012)); meio = punho.lerp(fim_mao, .46)
    mao.tail = meio; d = eb.new('dedos' + L); d.head = meio; junta = meio.lerp(fim_mao, .46); d.tail = junta; d.parent = mao; d.roll = mao.roll
    q = eb.new('pontas' + L); q.head = junta; q.tail = fim_mao; q.parent = d; q.roll = mao.roll
    print('[bug] mao' + L, 'punho', tuple(round(x, 3) for x in punho), 'ponta', tuple(round(x, 3) for x in fim_mao))
raiz = eb.new('raiz'); raiz.head = (0, 0, 0); raiz.tail = (0, 0, .2); eb['quadril'].parent = raiz
pai = eb['quadril']
for j in range(N_CAUDA):
    c = eb.new(f'cauda{j + 1}'); c.head = Vector(juntas[j]); c.tail = Vector(juntas[j + 1]); c.parent = pai; pai = c
# o bastão anda com a mão direita (numa mistura de clipes ele nunca sai dela); a pinha voa solta
b = eb.new('bastao'); b.head = BASTAO; b.tail = (BASTAO[0], BASTAO[1], BASTAO[2] + .2); b.parent = eb['mao_D']
b = eb.new('pinha'); b.head = (0, -.5, 1.); b.tail = (0, -.5, 1.1); b.parent = raiz
mand = eb.new('mandibula'); mand.head = (0, -.070, 1.372); mand.tail = (0, -.20, 1.30); mand.parent = eb['cabeca']
# capa: uma aba nas costas e uma em cada ombro, todas penduradas no tórax
for nome, h, t in (('capa_M', (0, .095, 1.17), (0, .125, .86)), ('capa_E', (.21, .0, 1.20), (.25, .0, .90)), ('capa_D', (-.21, .0, 1.20), (-.25, .0, .90))):
    c = eb.new(nome); c.head = h; c.tail = t; c.parent = eb['torax']
bpy.ops.object.mode_set(mode='OBJECT')
B = {bn.name: (np.array(bn.head_local), np.array(bn.tail_local), bn.parent.name if bn.parent else None) for bn in ro.data.bones}

# ------------------------------------------------------------------ pesos
for velho, novo in NOMES.items():
    if velho in o.vertex_groups: o.vertex_groups[velho].name = novo
for nome in B:
    if nome not in o.vertex_groups: o.vertex_groups.new(name=nome)
gi = {g.name: g.index for g in o.vertex_groups}; ig = {v: k for k, v in gi.items()}
Wt = [dict((ig[g.group], g.weight) for g in v.groups if g.weight > 1e-4) for v in me.vertices]
for w in Wt:                                       # ossos de ponta do Meshy que saíram: o peso volta para a cabeça
    for velho in ('head_end', 'headfront'):
        if velho in w: w['cabeca'] = w.get('cabeca', 0.) + w.pop(velho)


def move(w, de, para, f):
    """Passa a fração f do peso de um osso para outro."""
    x = w.get(de, 0.) * f
    if x <= 0: return
    w[de] = w[de] - x; w[para] = w.get(para, 0.) + x


L_c = comp / N_CAUDA
for i in range(n):
    w = Wt[i]; p = P[i]; s = cauda_s[sold[i]]
    if s >= 0:                                    # cauda: cada osso domina o seu trecho, com transição nas juntas
        u = s / L_c; novo = {}
        for j in range(N_CAUDA):
            x = max(0., 1 - abs(u - (j + .5))) if 0 < j < N_CAUDA - 1 else (min(1., max(0., 1.5 - u)) if j == 0 else min(1., max(0., u - (N_CAUDA - 1.5))))
            if x > 0: novo[f'cauda{j + 1}'] = x
        raiz_c = suave(.10, .0, s)                # os primeiros centímetros ainda são quadril
        for kk in novo: novo[kk] *= (1 - raiz_c)
        if raiz_c > 0: novo['quadril'] = raiz_c
        Wt[i] = novo; continue
    for L, sg in (('_E', 1), ('_D', -1)):          # dedos
        h, t, _ = B['dedos' + L]; x = p[0] * sg
        if x > h[0] * sg - .03: move(w, 'mao' + L, 'dedos' + L, suave(h[0] * sg - .03, h[0] * sg + .03, x))
        if x > t[0] * sg - .015: move(w, 'dedos' + L, 'pontas' + L, suave(t[0] * sg - .015, t[0] * sg + .015, x))
    if capa[i]:
        # a capa pousa nos ombros: não acompanha o braço que desce
        for L in ('_E', '_D'): move(w, 'braco' + L, 'ombro' + L, .55); move(w, 'antebraco' + L, 'ombro' + L, 1.)
        solta = suave(1.16, .98, p[2])             # quanto mais baixo, mais solta
        if solta > 0:
            lado = suave(.10, .20, abs(p[0])); aba = ('capa_E' if p[0] > 0 else 'capa_D'); tras = suave(-.02, .06, p[1])
            tot = sum(w.values()); alvo = {aba: lado, 'capa_M': (1 - lado) * tras}
            if lado + (1 - lado) * tras > 0:
                for kk in list(w): w[kk] *= (1 - solta * (lado + (1 - lado) * tras))
                for kk, x in alvo.items():
                    if x > 0: w[kk] = w.get(kk, 0.) + tot * solta * x
    # mandíbula: queixo e barba da frente, abaixo da linha da boca
    if p[2] < 1.335 and p[1] < -.085 and abs(p[0]) < .115 and casca[sold[i]] == corpo and not capa[i]:
        f = suave(1.333, 1.318, p[2]) * suave(-.085, -.125, p[1]) * suave(.115, .085, abs(p[0])) * suave(1.15, 1.22, p[2])
        if f > 0:
            tot = sum(w.values())
            for kk in list(w): w[kk] *= (1 - f)
            w['mandibula'] = w.get('mandibula', 0.) + tot * f

# peças pequenas (contas da pulseira, pinhas) são rígidas: seguem o osso que mais pesa nelas
for c in range(k):
    vs = np.where(casca[sold] == c)[0]
    if c == corpo or len(vs) == 0 or np.ptp(P[vs], axis=0).max() > .14: continue
    soma = {}
    for i in vs:
        for kk, x in Wt[i].items(): soma[kk] = soma.get(kk, 0.) + x
    dono = max(soma, key=soma.get)
    for i in vs: Wt[i] = {dono: 1.}
vazios = [i for i in range(n) if not Wt[i]]; print('[bug] sem peso', len(vazios), P[vazios].round(2)[:6] if vazios else '', sorted(set(casca[sold[vazios]])) if vazios else '')
for g in o.vertex_groups: g.remove(range(n))
for i, w in enumerate(Wt):
    w = dict(sorted(w.items(), key=lambda kv: -kv[1])[:4]); tot = sum(w.values()) or 1.
    for kk, x in w.items():
        if x / tot > .004: o.vertex_groups[kk].add([i], x / tot, 'REPLACE')
for g in list(o.vertex_groups):
    if g.name not in B: o.vertex_groups.remove(g)
print('[bug] cauda verts', int((cauda_s[sold] >= 0).sum()), 'ossos', len(B))

# ------------------------------------------------------------------ textura do jogo, com a máscara no alfa
R_, G_, B_ = px[..., 0], px[..., 1], px[..., 2]; mx = px[..., :3].max(-1); mn = px[..., :3].min(-1)
pelo = (R_ > G_ * 1.45) & (R_ > B_ * 1.8) & (R_ > .22) & (G_ > .06)
brasa = (R_ > .62) & (G_ < R_ * .50) & (B_ < R_ * .42) & (mx - mn > .42)        # rachaduras vermelhas da ferrugem
alfa = np.where(brasa, 1., np.where(pelo, .5, 0.)).astype(np.float32)
# olhos: as faces entre a testa e o focinho; ali só os olhos são claros
tex = 0
for f in me.polygons:
    cs = P[list(f.vertices)]
    if not ((cs[:, 2] > 1.375).all() and (cs[:, 2] < 1.45).all() and (cs[:, 1] < -.15).all() and (np.abs(cs[:, 0]) < .1).all()): continue
    t3 = np.array([uvl[li].uv[:] for li in f.loop_indices]) * (W, H); x0, y0 = np.floor(t3.min(0)).astype(int); x1, y1 = np.ceil(t3.max(0)).astype(int)
    if x1 - x0 > 200 or y1 - y0 > 200: continue
    for a3 in range(1, len(t3) - 1):
        A, B3, C3 = t3[0], t3[a3], t3[a3 + 1]; den = (B3[1] - C3[1]) * (A[0] - C3[0]) + (C3[0] - B3[0]) * (A[1] - C3[1])
        if abs(den) < 1e-9: continue
        ys, xs = np.mgrid[y0:y1 + 1, x0:x1 + 1]; l1 = ((B3[1] - C3[1]) * (xs + .5 - C3[0]) + (C3[0] - B3[0]) * (ys + .5 - C3[1])) / den; l2 = ((C3[1] - A[1]) * (xs + .5 - C3[0]) + (A[0] - C3[0]) * (ys + .5 - C3[1])) / den
        dentro = (l1 >= -.02) & (l2 >= -.02) & (l1 + l2 <= 1.02); reg = px[y0:y1 + 1, x0:x1 + 1]
        claro = dentro & (reg[..., 0] > .42) & (reg[..., 0] > reg[..., 2] * 1.5) & (reg[..., 1] < reg[..., 0] * .8) & ~((reg[..., 0] < .66) & (reg[..., 1] < reg[..., 0] * .45))
        alfa[y0:y1 + 1, x0:x1 + 1] = np.where(claro, 1., alfa[y0:y1 + 1, x0:x1 + 1]); tex += int(claro.sum())
print('[bug] olhos: texels acesos', tex)
saida = px.copy(); saida[..., 3] = alfa
cor = bpy.data.images.new('bugio_cor', W, H, alpha=True); cor.alpha_mode = 'CHANNEL_PACKED'; cor.pixels.foreach_set(saida.ravel()); cor.filepath_raw = os.path.join(OUT, 'bugio_cor.png'); cor.file_format = 'PNG'; cor.save()
print('[bug] mascara: pelo', round(float(pelo.mean()), 3), 'brasa', int(brasa.sum()))

# ------------------------------------------------------------------ material de revisão e cores de conferência
mat = bpy.data.materials.new('bugio'); mat.use_nodes = True; t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img
mat.node_tree.links.new(t.outputs['Color'], mat.node_tree.nodes['Principled BSDF'].inputs['Base Color']); me.materials.clear(); me.materials.append(mat)
vc = me.vertex_colors.new(name='partes')
for l in me.loops:
    i = l.vertex_index; w = Wt[i]
    c = (.2, .4, 1, 1) if cauda_s[sold[i]] >= 0 else (.1, .8, .2, 1) if capa[i] and any(k.startswith('capa') for k in w) else (.5, .7, .4, 1) if capa[i] else (1, .9, .1, 1) if w.get('mandibula', 0) > .3 else (1, .2, .9, 1) if any(k.startswith(('dedos_', 'pontas_')) and x > .5 for k, x in w.items()) else (.6, .6, .6, 1)
    vc.data[l.index].color = c

# ------------------------------------------------------------------ LOD
bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
bpy.ops.object.duplicate(); lod = bpy.context.object; lod.name = 'bugio_lod'; lod.data.name = 'bugio_lod'
dm = lod.modifiers.new('dec', 'DECIMATE'); dm.ratio = .22; bpy.ops.object.modifier_move_to_index(modifier='dec', index=0); bpy.ops.object.modifier_apply(modifier='dec')
print('[bug] tris', sum(len(p.vertices) - 2 for p in me.polygons), 'lod', sum(len(p.vertices) - 2 for p in lod.data.polygons))
lod.hide_set(True); lod.hide_render = True
sys.path.insert(0, AQUI); import bug_bastao; bug_bastao.faz(ro, BASTAO, OUT)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, 'bugio.blend'))
print('[bug] rig pronto')
