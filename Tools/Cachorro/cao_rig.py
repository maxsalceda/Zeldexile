"""Esqueleto do Sereno, o Fila Brasileiro do acampamento.
  blender -b Builds/cachorro/cachorro.blend -P cao_rig.py -- [--prova clipe,clipe] [--jogo]
Monta os ossos nas juntas medidas do modelo, pesa a pele, faz a boca por dentro (céu da boca, língua, dentes) e as pálpebras, e chama cao_gestos.py para os
movimentos. --jogo grava os FBX em Resources. As contas de cinemática são as do curral (Tools/Curral/cur_bicho.py e cur_cavalo.py): o que muda é o corpo.
O rabo abanando, o ofegar, o piscar e o olhar NÃO estão nos clipes: quem os faz é o jogo (Runtime/Characters/DogBody.cs), para nunca se repetirem iguais."""
import bpy, bmesh, sys, os, math, numpy as np
from mathutils import Matrix, Vector, Quaternion
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree
AQUI = os.path.dirname(os.path.abspath(__file__)); R = os.path.abspath(os.path.join(AQUI, '..', '..')).replace('\\', '/'); SAI = os.environ.get('CAO_SAIDA', R + '/Builds/cachorro'); JOGO = R + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned'
A = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []; nome = 'cachorro'; s = bpy.context.scene; o = bpy.data.objects[nome]; s.render.fps = 30
def le(ob): a = np.empty(len(ob.data.vertices) * 3, np.float32); ob.data.vertices.foreach_get('co', a); return a.reshape(-1, 3).astype(float)
def ativa(*obs):
    for x in bpy.data.objects: x.select_set(False)
    for x in obs: x.select_set(True)
    bpy.context.view_layer.objects.active = obs[-1]
su = lambda a, b, x: (lambda q: q * q * (3 - 2 * q))(np.clip((x - a) / (b - a), 0, 1)); g = math.radians
V = le(o); E_ = np.array([e.vertices[:] for e in o.data.edges]); NV_ = len(V); GR = np.maximum(np.bincount(E_.ravel(), minlength=NV_), 1)
def difunde(x, fixo, n):
    """Espalha um peso pela pele (nunca pelo ar): quem está fixo fica, o resto vira a média dos vizinhos."""
    x = x.copy(); f0 = x[fixo].copy()
    for _ in range(n): x = (np.bincount(E_[:, 0], x[E_[:, 1]], NV_) + np.bincount(E_[:, 1], x[E_[:, 0]], NV_)) / GR; x[fixo] = f0
    return x
# ------------------------------------------------------------------ juntas (m; frente em -Y, esquerda dele em +X)
def meio_rabo(y, z):
    q = V[(np.hypot(V[:, 1] - y, V[:, 2] - z) < .045) & (V[:, 1] > .44)]; return (float((q[:, 0].min() + q[:, 0].max()) / 2) if len(q) else 0., y, z)
TRONCO = dict(bacia=((0, .36, .70), (0, .20, .69)), lombo=((0, .20, .69), (0, .02, .67)), costas=((0, .02, .67), (0, -.16, .66)), peito=((0, -.16, .66), (0, -.345, .69)),
              pescoco1=((0, -.345, .69), (0, -.40, .752)), pescoco2=((0, -.40, .752), (0, -.453, .812)), pescoco3=((0, -.453, .812), (0, -.505, .868)), cabeca=((0, -.505, .868), (0, -.800, .872)),
              mandibula=((0, -.572, .838), (0, -.745, .752)), orelhaE=((.088, -.562, .985), (.145, -.558, .905)), orelhaE2=((.145, -.558, .905), (.150, -.565, .815)), sobrE=((.045, -.672, .985), (.045, -.70, .985)), beicoE=((.055, -.665, .835), (.058, -.715, .780)),
              ventre=((0, .0, .60), (0, -.18, .60)))
for n in ('orelhaE', 'orelhaE2', 'sobrE', 'beicoE'): TRONCO[n.replace('E', 'D')] = tuple((-x, y, z) for x, y, z in TRONCO[n])
RABO = [(0, .415, .725)] + [meio_rabo(*q) for q in ((.480, .640), (.512, .535), (.540, .435), (.582, .352), (.645, .322), (.700, .346), (.738, .376))]; RABO[1] = (RABO[1][0] * .5, *RABO[1][1:]); NR = len(RABO) - 1
LING = ((0, -.622, .770), (0, -.668, .769), (0, -.708, .768), (0, -.748, .766))
PESC = ('pescoco1', 'pescoco2', 'pescoco3'); NPE = 3
PERNA = {}
for q, sx in (('FE', 1), ('FD', -1), ('TE', 1), ('TD', -1)):
    fr = q[0] == 'F'; lado = (V[:, 0] * sx > 0) & ((V[:, 1] < 0) if fr else (V[:, 1] > 0))
    def fatia(z, a=-9, b=9): f = V[lado & (np.abs(V[:, 2] - z) < .012) & (V[:, 1] > a) & (V[:, 1] < b)]; return np.array(((f[:, 0].min() + f[:, 0].max()) / 2, (f[:, 1].min() + f[:, 1].max()) / 2, z))
    sola = V[lado & (V[:, 2] < .03)]; C = (sola.min(0) + sola.max(0)) / 2; C[2] = 0; m1, m2 = (fatia(.135), fatia(.075)) if fr else (fatia(.235), fatia(.085))
    PERNA[q] = dict(H=np.array((sx * .115, -.395, .545)), J2=np.array((sx * .125, -.288, .425)), J3=m1 + (0, -.024, 0), F=np.array((m2[0], m2[1] + .004, m2[2])), C=C, esc=np.array((sx * .060, -.285, .765)), pinca=C[1] - sola[:, 1].min(), talao=sola[:, 1].max() - C[1]) if fr else \
               dict(H=np.array((sx * .095, .265, .615)), J2=np.array((sx * .135, .222, .425)), J3=m1 + (0, -.006, 0), F=np.array((m2[0], m2[1], m2[2])), C=C, esc=None, pinca=C[1] - sola[:, 1].min(), talao=sola[:, 1].max() - C[1])
    p = PERNA[q]; print('[cao]', q, 'joelho', p['J3'].round(3), 'pé', p['F'].round(3), 'sola', p['C'].round(3), 'pinça %.3f talão %.3f' % (p['pinca'], p['talao']))
# ------------------------------------------------------------------ armadura
ro = bpy.data.objects.new(nome + '_rig', bpy.data.armatures.new(nome + '_rig')); s.collection.objects.link(ro); ativa(ro); bpy.ops.object.mode_set(mode='EDIT'); E = ro.data.edit_bones; ORD = []
def osso(n, a, z, pai):
    e = E.new(n); e.head, e.tail = Vector(a), Vector(z); e.parent = E[pai] if pai else None; e.align_roll(Vector((0, 0, 1)) if abs((Vector(z) - Vector(a)).normalized().z) < .9 else Vector((0, -1, 0))); ORD.append((n, pai))
osso('raiz', (0, 0, 0), (0, 0, .3), None); pai = 'raiz'
for n in ('bacia', 'lombo', 'costas', 'peito', *PESC, 'cabeca'): osso(n, *TRONCO[n], pai); pai = n
for n, pai in (('mandibula', 'cabeca'), ('orelhaE', 'cabeca'), ('orelhaE2', 'orelhaE'), ('orelhaD', 'cabeca'), ('orelhaD2', 'orelhaD'), ('sobrE', 'cabeca'), ('sobrD', 'cabeca'), ('beicoE', 'cabeca'), ('beicoD', 'cabeca'), ('ventre', 'costas')): osso(n, *TRONCO[n], pai)
pai = 'mandibula'
for i in range(3): osso(f'lingua{i + 1}', LING[i], LING[i + 1], pai); pai = f'lingua{i + 1}'
pai = 'bacia'
for i in range(NR): osso(f'rabo{i + 1}', RABO[i], RABO[i + 1], pai); pai = f'rabo{i + 1}'
SEG = {}
for k, p in PERNA.items():
    pai = 'peito' if k[0] == 'F' else 'bacia'
    if k[0] == 'F': osso('escapula' + k, p['esc'], p['H'], pai); pai = 'escapula' + k
    SEG[k] = []
    for n, a, z in (('coxa', 'H', 'J2'), ('perna', 'J2', 'J3'), ('canela', 'J3', 'F'), ('pata', 'F', 'C')): osso(n + k, p[a], p[z], pai); pai = n + k; SEG[k].append(pai)
# onde o graveto fica atravessado: atrás dos caninos
osso('presa', (0, -.712, .787), (0, -.712, .82), 'cabeca'); bpy.ops.object.mode_set(mode='OBJECT')
FINOS = ('mandibula', 'orelhaE', 'orelhaD', 'orelhaE2', 'orelhaD2', 'sobrE', 'sobrD', 'beicoE', 'beicoD', 'ventre', 'lingua1', 'lingua2', 'lingua3', 'presa')
for n in ('raiz', *FINOS): ro.data.bones[n].use_deform = False              # o calor pesa só o esqueleto grosso; os finos vêm por conta própria
# ------------------------------------------------------------------ pesos do corpo: calor numa pele fechada, passada para a malha pelo lugar e pela normal
pr = bpy.data.objects['fechado']; pr.hide_render = False
ativa(pr); m = pr.modifiers.new('r', 'REMESH'); m.mode = 'VOXEL'; m.voxel_size = .011; bpy.ops.object.modifier_apply(modifier='r'); ativa(pr, ro); bpy.ops.object.parent_set(type='ARMATURE_AUTO'); nb = [x for x, _ in ORD]; ib = {n: i for i, n in enumerate(nb)}
Wp = np.zeros((len(pr.data.vertices), len(nb))); gi = {x.index: ib[x.name] for x in pr.vertex_groups if x.name in ib}
for v in pr.data.vertices:
    for e in v.groups:
        if e.group in gi: Wp[v.index, gi[e.group]] = e.weight
Pp = le(pr); Np = np.array([v.normal[:] for v in pr.data.vertices]); print('[cao] pele de peso', len(Pp), 'sem peso', int((Wp.sum(1) < .01).sum())); k = KDTree(len(Pp))
for i, p in enumerate(Pp):
    if Wp[i].sum() > .01: k.insert(p, i)
k.balance(); No = np.array([v.normal[:] for v in o.data.vertices]); W = np.zeros((NV_, len(nb)))
for i, p in enumerate(V):
    L = k.find_n(p, 8); w = np.array([1 / (d + .003) * (.15 + max(0, float(No[i] @ Np[j]))) for _, j, d in L]); W[i] = (Wp[[j for _, j, _ in L]] * w[:, None]).sum(0) / w.sum()
bpy.data.objects.remove(pr); X, Y, Z = V.T; ax = np.abs(X)
def toma(n, f): W[:] *= (1 - f)[:, None]; W[:, ib[n]] += f
cara = su(-.555, -.605, Y) * su(.70, .74, Z); toma('cabeca', cara * (Y < -.5)); toma('cabeca', su(.90, .95, Z) * su(-.50, -.55, Y))      # crânio e focinho não dobram
cau = [ib[f'rabo{i}'] for i in range(1, NR + 1)]; q = (Z > .25) & (ax < .16) & (Y > np.interp(Z, (.25, .33, .44, .53, .64, .72), (.55, .54, .50, .475, .452, .44))); m = np.zeros(len(nb)); m[cau] = 1; W[q] *= m; z_ = q & (W.sum(1) < 1e-4); W[z_, cau[0]] = 1
for q, p in PERNA.items():                                                 # a perna não puxa a barriga, e o lado de lá não a puxa
    c = [ib[n] for n in SEG[q]]; sx = 1 if q[1] == 'E' else -1; f = (su(-.12, -.20, Y) if q[0] == 'F' else su(.02, .12, Y)) * su(-.02, .035, X * sx); lv = W[:, c].sum(1) * (1 - f); W[:, c] *= f[:, None]; W[:, ib['costas' if q[0] == 'F' else 'lombo']] += lv
W /= W.sum(1)[:, None] + 1e-9; trava = Z < .05
def alisa(W, n, k=.4):
    for _ in range(n): S = np.zeros_like(W); np.add.at(S, E_[:, 0], W[E_[:, 1]]); np.add.at(S, E_[:, 1], W[E_[:, 0]]); W = np.where(trava[:, None], W, W * (1 - k) + k * S / GR[:, None])
    return W
W = alisa(W, 4)
# ------------------------------------------------------------------ os pesos finos: queixo, orelhas, sobrancelhas, beiços, costelas
bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table(); prox = {}
for f in bm.faces:
    for l in f.loops:
        if l.edge.is_boundary: prox[l.vert.index] = l.link_loop_next.vert.index
bm.free(); voltas = []
while prox:
    a = next(iter(prox)); v_ = [a]; b = prox.pop(a)
    while b != a and b in prox: v_.append(b); b = prox.pop(b)
    voltas.append(v_)
BEIRA = np.array(max(voltas, key=len)); pb = V[BEIRA]; n_ = len(BEIRA); print('[cao] beirada da boca', n_, 'pontos; outras', [len(v) for v in voltas if len(v) != n_])
ce, cd = int(np.argmax(np.where(pb[:, 0] > .02, pb[:, 1], -9))), int(np.argmax(np.where(pb[:, 0] < -.02, pb[:, 1], -9))); a, b = sorted((ce, cd)); um = np.zeros(n_, bool); um[a:b + 1] = True
CIMA = um if pb[um, 2].mean() > pb[~um, 2].mean() else ~um; canto = np.minimum(np.linalg.norm(pb - pb[ce], axis=1), np.linalg.norm(pb - pb[cd], axis=1)); print('[cao] cantos da boca', pb[ce].round(3), pb[cd].round(3), 'beiço de cima', int(CIMA.sum()))
mj = np.full(NV_, .3); fixo = np.zeros(NV_, bool)
def prende(q, v): mj[q] = v; fixo[q] = True
prende((Y > -.555) | (Z > .845) | (Z < .68) | (Y < -.66) & (Z > .80), 0.); prende(BEIRA[CIMA & (canto > .012)], 0.); prende((Y < -.655) & (Z < .757) & (ax < .062), 1.); prende(BEIRA[~CIMA & (canto > .014)], 1.); mj = difunde(mj, fixo, 500)
oe = {}
for l, sx in (('E', 1), ('D', -1)):
    x = np.zeros(NV_); fx = (X * sx < .098) | (Y < -.66) | (Y > -.47) | (Z < .785); d1 = (X * sx > .134) & (Z < .975) & ~fx; x[d1] = 1; oe[l] = difunde(x, fx | d1, 220)
for l, sx in (('E', 1), ('D', -1)):
    d2 = su(.945, .865, Z); toma('orelha' + l, oe[l]); W[:, ib['orelha' + l + '2']] += W[:, ib['orelha' + l]] * d2; W[:, ib['orelha' + l]] *= 1 - d2
    toma('sobr' + l, .85 * np.exp(-((X * sx - .048) / .026) ** 2 - ((Z - .985) / .022) ** 2) * (Y < -.60)); toma('beico' + l, .55 * np.exp(-((X * sx - .055) / .030) ** 2 - ((Y + .705) / .045) ** 2 - ((Z - .785) / .026) ** 2) * (1 - mj))
toma('mandibula', mj); toma('ventre', .8 * su(-.33, -.18, Y) * su(.20, .06, Y) * su(.70, .60, Z) * su(.40, .47, Z) * (1 - W[:, [ib[n] for q in PERNA for n in SEG[q]]].sum(1)))
W[BEIRA[CIMA & (canto > .012)], ib['mandibula']] = 0; W /= W.sum(1)[:, None]
def quatro(W):
    W = W.copy(); q = np.argsort(W, 1)[:, :-4]; np.put_along_axis(W, q, 0, 1); return W / W.sum(1)[:, None]
W = quatro(W); W0 = W.copy()
# ------------------------------------------------------------------ um quadrado livre da pintura para as cores do que se acrescenta
def vaga(L=2048, B=64):
    u = np.empty(len(o.data.loops) * 2, np.float32); o.data.uv_layers.active.data.foreach_get('uv', u); u = u.reshape(-1, 2); N = L // 16; oc = np.zeros((N, N), bool)
    for p in o.data.polygons: q = u[list(p.loop_indices)]; i0, j0 = np.floor(q.min(0) * N - .4).astype(int); i1, j1 = np.floor(q.max(0) * N + .4).astype(int); oc[max(0, j0):j1 + 1, max(0, i0):i1 + 1] = True
    for lado in (B // 16, 3, 2):
        c = np.pad(oc, ((1, 0), (1, 0))).cumsum(0).cumsum(1); z = c[lado:, lado:] - c[:-lado, lado:] - c[lado:, :-lado] + c[:-lado, :-lado]; k = np.argwhere(z == 0)
        if len(k): j, i = k[0]; return i / N, j / N, lado / N
CORES = vaga(); open(SAI + '/cachorro_cores.txt', 'w').write('%f %f %f' % CORES); print('[cao] cores da boca em', np.round(CORES, 4))
# colunas: 0 boca (beirada escura -> gengiva -> fundo), 1 língua (raiz -> ponta), 2 dentes, 3 pálpebra (escura -> pelo)
cor = lambda col, v: (CORES[0] + CORES[2] * (col + .5) / 4, CORES[1] + CORES[2] * (.08 + .84 * float(np.clip(v, 0, 1))))
class Peca:
    def __init__(p): p.v, p.f, p.uv, p.w = [], [], [], []
    def ponto(p, co, uv, w): p.v.append(tuple(map(float, co))); p.uv.append(uv); p.w.append(w); return len(p.v) - 1
    def grade(p, L, fecha=False, vira=False):
        for a, b in zip(L, L[1:]):
            n = len(a)
            for i in range(n if fecha else n - 1): j = (i + 1) % n; q = (a[i], a[j], b[j], b[i]); p.f.append(q[::-1] if vira else q)
    def objeto(p, nm):
        m = bpy.data.meshes.new(nm); m.from_pydata(p.v, [], p.f); m.update(); ob = bpy.data.objects.new(nm, m); s.collection.objects.link(ob); uv = m.uv_layers.new(name=o.data.uv_layers.active.name)
        for i, l in enumerate(m.loops): uv.data[i].uv = p.uv[l.vertex_index]
        for q in m.polygons: q.use_smooth = True
        gs = {}
        for i, w in enumerate(p.w):
            for n, k in w.items():
                if k > .004: gs.setdefault(n, []).append((i, k))
        for n, L in gs.items():
            gr = ob.vertex_groups.new(name=n)
            for i, k in L: gr.add([i], k, 'REPLACE')
        return ob
B_ = Peca(); GOELA = np.array((0, -.605, .800)); aneis = []; NA = 6
for k in range(NA + 1):
    t = k / NA; L = []
    for i in range(n_):
        c = GOELA + (pb[i] - GOELA) * (.10, .30, .22); q = pb[i] * (1 - t) + c * t; ab = math.sin(math.pi * min(1, t * 1.25) * .8) * min(1, canto[i] / .03); q[2] += .017 * ab if CIMA[i] else -.009 * ab; q[0] *= 1 - .10 * math.sin(math.pi * t)
        w = {nb[j]: W[BEIRA[i], j] * (1 - t) for j in np.nonzero(W[BEIRA[i]])[0]}; alvo = 'cabeca' if CIMA[i] else 'mandibula'; w[alvo] = w.get(alvo, 0) + t * (1 - .5 * t); w['cabeca' if alvo == 'mandibula' else 'mandibula'] = w.get('cabeca' if alvo == 'mandibula' else 'mandibula', 0) + t * .5 * t; L.append(B_.ponto(q, cor(0, t), w))
    aneis.append(L)
B_.grade(aneis, True, True); B_.f.append(tuple(aneis[-1])); BOLSA = B_.objeto('boca')
T_ = Peca(); L = []; NT, NS = 11, 10                                            # a língua: larga, chata, com o sulco do meio
eixo = np.array(LING); d_ = np.r_[0, np.cumsum(np.linalg.norm(np.diff(eixo, axis=0), axis=1))]
for i in range(NT + 1):
    t = i / NT; dist = t * d_[-1]; c = np.array([np.interp(dist, d_, eixo[:, j]) for j in range(3)]); la = .0325 * (.80 + .35 * math.sin(math.pi * (t * .75 + .05))) * math.sqrt(max(0., 1 - max(0., (t - .62) / .38) ** 2.4)) + 1e-4; al = .0075 * (1 - .45 * t) * (1 if t < 1 else .02); a_ = []
    k = np.clip(dist / d_[-1] * 3 - .5, 0, 2); i0 = int(min(k, 1.999)); fr = float(su(0, 1, k - i0)); w = {f'lingua{i0 + 1}': 1 - fr, f'lingua{min(i0 + 2, 3)}': fr}
    for j in range(NS): an = 2 * math.pi * j / NS; x_, z_ = math.cos(an) * la, math.sin(an) * al; z_ -= .0035 * math.exp(-(x_ / .006) ** 2) * (z_ > 0) - .0025 * (abs(x_) / .03) ** 2; a_.append(T_.ponto(c + (x_, 0, z_), cor(1, t * (.75 if z_ > 0 else .5)), w))
    L.append(a_)
T_.grade(L, True); T_.f.append(tuple(L[0])); T_.f.append(tuple(L[-1][::-1])); LINGUA = T_.objeto('lingua')
D_ = Peca()
def dente(base, ponta, r, osso_, curva=(0, 0, 0)):
    base, ponta = np.array(base, float), np.array(ponta, float); d = ponta - base; u = np.cross(d, (0, 1, 0)); u /= np.linalg.norm(u); w_ = np.cross(d, u); w_ /= np.linalg.norm(w_); L = []
    for k, f in ((0, 1.), (.55, .72), (1, .12)): c = base + d * k + np.array(curva) * math.sin(math.pi * k); L.append([D_.ponto(c + r * f * (u * math.cos(a) + w_ * math.sin(a)), cor(2, .25 + .6 * k), {osso_: 1.}) for a in np.arange(5) * 2 * math.pi / 5])
    D_.grade(L, True); D_.f.append(tuple(L[-1]))
fr_c, fr_b = pb[CIMA & (np.abs(pb[:, 0]) < .012)].mean(0), pb[~CIMA & (np.abs(pb[:, 0]) < .012)].mean(0); print('[cao] meio dos beiços', fr_c.round(3), fr_b.round(3))
for sx in (1, -1):
    dente((sx * .033, fr_c[1] + .020, fr_c[2] + .006), (sx * .035, fr_c[1] + .014, fr_c[2] - .016), .0052, 'cabeca'); dente((sx * .029, fr_b[1] + .014, fr_b[2] - .004), (sx * .031, fr_b[1] + .008, fr_b[2] + .013), .0048, 'mandibula')
    for i in range(3): x_ = sx * (.0045 + .0085 * i); r_ = .0014 * i * i; dente((x_, fr_b[1] + .020 + r_, fr_b[2] - .008), (x_, fr_b[1] + .019 + r_, fr_b[2] + .0005), .0036, 'mandibula'); dente((x_, fr_c[1] + .024 + r_, fr_c[2] + .010), (x_, fr_c[1] + .023 + r_, fr_c[2] + .002), .0036, 'cabeca')
DENTES = D_.objeto('dentes')
# ---- pálpebras: uma concha sobre cada olho; o osso fica na beira de cima. Em escala zero ela some debaixo da pele, em escala um fecha o olho
bv = BVHTree.FromPolygons([Vector(p) for p in V], [tuple(p.vertices) for p in o.data.polygons]); PL = Peca(); OLHO = {}
for l, sx, ex, ez in (('E', 1, .0600, .9385), ('D', -1, -.0610, .9385)):
    h = np.array(bv.ray_cast(Vector((ex, -1.2, ez)), Vector((0, 1, 0)))[0]); n = np.zeros(3)
    for d in ((0, 0), (.012, 0), (-.012, 0), (0, .012), (0, -.012)): n += np.array(bv.ray_cast(Vector((ex + d[0], -1.2, ez + d[1])), Vector((0, 1, 0)))[1])
    n /= np.linalg.norm(n); x_ = np.array((1., 0, 0)); x_ -= (x_ @ n) * n; x_ /= np.linalg.norm(x_); u_ = np.cross(n, x_); u_ *= np.sign(u_[2]); NX, NY = 10, 7; L = []
    for j in range(NY + 1):
        a_ = []
        for i in range(NX + 1):
            a, b = i / NX * 2 - 1, 1 - j / NY * 2; p = h + x_ * a * .0215 + u_ * (b * .0165 * math.sqrt(max(.0, 1 - a * a * .92)) + .001); q = bv.ray_cast(Vector(p + n * .05), Vector(-n)); q = np.array(q[0]) if q[0] is not None else p; ch = max(0., 1 - a * a) * max(0., 1 - b * b); a_.append(PL.ponto(q + n * (-.0008 + .0052 * ch ** .5), cor(3, .05 if j >= NY - 1 else .35 + .5 * (1 - j / NY)), {'palpebra' + l: 1.}))
        L.append(a_)
    v = [np.array(PL.v[L[r][c]]) for r, c in ((3, 4), (3, 5), (4, 5))]; PL.grade(L, False, np.cross(v[1] - v[0], v[2] - v[0]) @ n < 0); OLHO[l] = h + u_ * .0175 - n * .010
PALP = PL.objeto('palpebras'); ativa(ro); bpy.ops.object.mode_set(mode='EDIT'); E = ro.data.edit_bones
for l in 'ED': osso('palpebra' + l, OLHO[l], OLHO[l] + np.array((0, 0, .03)), 'cabeca'); TRONCO['palpebra' + l] = (tuple(OLHO[l]), None)
bpy.ops.object.mode_set(mode='OBJECT'); nb = [x for x, _ in ORD]
for n in nb: ro.data.bones[n].use_deform = n not in ('raiz', 'presa')
o.vertex_groups.clear()
for j in range(W.shape[1]):
    q = np.where(W[:, j] > .004)[0]
    if len(q):
        gr = o.vertex_groups.new(name=nb[j])
        for i in q: gr.add([int(i)], float(W[i, j]), 'REPLACE')
# a beirada da bolsa é a mesma da pele: soldam-se, e o beiço não abre fresta
mat = o.data.materials[0]
for x in (BOLSA, LINGUA, DENTES, PALP): x.data.materials.append(mat)
ativa(BOLSA, LINGUA, DENTES, PALP, o); bpy.ops.object.join(); bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm, verts=[v for v in bm.verts if v.is_boundary], dist=1e-5); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3]); print('[cao] malha', len(bm.faces), 'triângulos', len(bm.verts), 'pontos; beiradas soltas', sum(e.is_boundary for e in bm.edges)); bm.to_mesh(o.data); bm.free()
o.parent = ro; am = o.modifiers.new('rig', 'ARMATURE'); am.object = ro
exec(compile(open(AQUI + '/cao_gestos.py', encoding='utf-8').read(), AQUI + '/cao_gestos.py', 'exec'))
