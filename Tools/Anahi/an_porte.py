"""O porte da Anahí: pernas mais compridas e torneadas, dedos compridos e finos (pedido do dono em 28/12/2026).
É a última coisa antes de cada exportação (a60, a70 e corticeira/cor_exporta, que a jacarandá também usa): a mesma deformação leva o corpo, os ossos e TODA
roupa, que continuam talhados no corpo de antes (Builds/anahi/a53.blend). Quem mudar um número aqui exporta de novo tudo o que ela veste:
  bash Tools/Anahi/refaz.sh exporta; bash Tools/Anahi/corticeira/refaz.sh; bash Tools/Anahi/jacaranda/refaz.sh; bash Tools/Anahi/arara/refaz.sh --so-exporta
Os ossos só mudam de lugar: os giros são os do Kaya. O jogo mede a perna nova (Proportions.Leg) e ajusta passo e poses."""
import numpy as np
EIXO = np.array([.0915, -.0079]); TOR, JOE, QUA = .090, .488, .862            # o eixo da perna; onde a perna começa a esticar, joelho e quadril
CANELA, COXA = .022, .026; H = CANELA + COXA                                    # quanto cada parte cresce (m)
FORMA_Z = [.077, .120, .200, .290, .370, .440, .490, .545, .620, .700, .770, .820, .862, .910, .960]
FORMA_K = [1.00, .970, .985, 1.04, 1.065, 1.02, .985, 1.03, 1.090, 1.135, 1.140, 1.10, 1.055, 1.02, 1.00]     # tornozelo fino, panturrilha, joelho marcado, coxa cheia
PALMA = .93                                                                     # largura da palma
DEDO = {'Index': (1.21, .77), 'Middle': (1.20, .77), 'Ring': (1.21, .77), 'Pinky': (1.24, .77), 'Thumb': (1.14, .83)}      # comprimento e grossura
ss = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(v, float) - a) / (b - a), 0, 1))
def suave(z):
    """o perfil sem quinas: Hermite que não passa dos pontos"""
    x, y = np.array(FORMA_Z), np.array(FORMA_K); d = np.diff(y) / np.diff(x); m = np.r_[0, np.where(d[1:] * d[:-1] > 0, 2 * d[1:] * d[:-1] / np.where(d[1:] + d[:-1] == 0, 1, d[1:] + d[:-1]), 0), 0]
    z = np.clip(z, x[0], x[-1]); i = np.clip(np.searchsorted(x, z, 'right') - 1, 0, len(x) - 2); h = x[i + 1] - x[i]; t = (z - x[i]) / h
    return (2 * t ** 3 - 3 * t ** 2 + 1) * y[i] + (t ** 3 - 2 * t ** 2 + t) * h * m[i] + (3 * t ** 2 - 2 * t ** 3) * y[i + 1] + (t ** 3 - t ** 2) * h * m[i + 1]
def campo(P):
    P = np.asarray(P, float); F = P.reshape(-1, 3); x, y, z = F.T; ax = np.abs(x); braco = (ax > .30) & (z > .60)
    k = np.where(braco, 0, suave(z) - 1); dentro = np.where(ax < EIXO[0], .5 * ss(0, .06, ax), 1.); r = .5 + .5 * ss(EIXO[0], EIXO[0] + .03, ax); dentro = np.where(ax < EIXO[0], dentro, r)
    sobe = np.where(braco, H, CANELA * np.clip((z - TOR) / (JOE - TOR), 0, 1) + COXA * np.clip((z - JOE) / (QUA - JOE), 0, 1))
    fundo = 1 - ss(.78, .87, z); atras = 1 + .5 * ss(0, .04, y) * (1 - ss(.44, .49, z))                  # a panturrilha é atrás; as nádegas ficam como estão
    return (F + np.stack([np.sign(x) * (ax - EIXO[0]) * k * dentro, (y - EIXO[1]) * k * fundo * atras, sobe], 1)).reshape(P.shape)
def mapas(J):
    """para cada osso de dedo: (origem de antes, origem nova, direção, comprimento, grossura); e as juntas novas"""
    M = {}; novas = {}
    for L in ('Left', 'Right'):
        w0 = np.array(J[L + 'Hand'], float); u = np.array(J[L + 'HandPinky1'], float) - np.array(J[L + 'HandIndex1'], float); u /= np.linalg.norm(u); palma = lambda q, w0=w0, u=u: q + np.outer((np.atleast_2d(q) - w0) @ u, u).reshape(np.shape(q)) * (PALMA - 1); M[L + 'Hand'] = palma
        for d, (c, g) in DEDO.items():
            nome = L + 'Hand' + d; p = [np.array(J[nome + str(i)], float) for i in (1, 2, 3, 4)]; q = [palma(p[0])]; polegar = d == 'Thumb'
            for i in range(3): q.append(q[i] + (p[i + 1] - p[i]) * (1. if polegar and i == 0 else c))
            for i in range(3):
                u = (p[i + 1] - p[i]) / np.linalg.norm(p[i + 1] - p[i]); cc, gg = (1., .97) if polegar and i == 0 else (c, g * (1., .97, .90)[i])
                M[nome + str(i + 1)] = (p[i], q[i], u, cc, gg)
                if nome + str(i + 1) + 'Half' in J: M[nome + str(i + 1) + 'Half'] = M[nome + str(i + 1)]; novas[nome + str(i + 1) + 'Half'] = q[i]
            for i in range(4): novas[nome + str(i + 1)] = q[i]
    return M, novas
def dedos(P, W, g, M):
    """P com cada falange esticada e afinada em volta do próprio osso, misturado pelos pesos"""
    S = np.zeros_like(P); 
    for j, nome in enumerate(g):
        if nome not in M: continue
        w = W[:, j]; i = np.nonzero(w > 0)[0]
        if not len(i): continue
        if callable(M[nome]): S[i] += w[i, None] * (M[nome](P[i]) - P[i]); continue
        a, b, u, c, r = M[nome]; v = P[i] - a; t = v @ u; S[i] += w[i, None] * (b + np.outer(t * c, u) + (v - np.outer(t, u)) * r - P[i])
    return P + S
def juntas(J):
    J = {k: np.array(v, float) for k, v in J.items()}; _, novas = mapas(J); J.update(novas); return {k: campo(v) for k, v in J.items()}
def normais(P, F): n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); N = np.stack([np.bincount(F.ravel(), np.repeat(n[:, j], 3), len(P)) for j in range(3)], 1); return N / np.maximum(np.linalg.norm(N, axis=1), 1e-12)[:, None]
def gira(V, a, b):
    """V levado pelo giro que leva a até b"""
    v = np.cross(a, b); c = np.maximum((a * b).sum(1), -.9)[:, None]; x = np.cross(v, V); return V + x + np.cross(v, x) / (1 + c)
def aplica(arm, J, ossos=True):
    """todas as malhas presas ao esqueleto e os ossos do arquivo aberto; J são as juntas de antes. Os pares soltos no chão (…Par) ficam como estão."""
    import bpy, kaya_util as U
    M, novas = mapas(J); n = 0
    for o in bpy.data.objects:
        if o.type != 'MESH' or o.name.endswith('Par') or not len(o.data.vertices): continue
        W, g = U.matriz_pesos(o) if len(o.vertex_groups) else (np.zeros((len(o.data.vertices), 0)), []); me = o.data; X = U.co(o).astype(float); F = U.tris(o)[0]
        f = lambda P: campo(dedos(P, W, list(g), M)); fora = (np.abs(X[:, 0]) > .30) & (X[:, 2] < QUA) & (X[:, 2] > .60)
        if fora.any(): assert W[fora][:, [j for j, s in enumerate(g) if 'Arm' in s or 'Hand' in s]].sum(1).min() > .5, o.name + ': pano no lugar dos braços'
        me.calc_normals_split(); lv = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', lv); ln = np.empty(len(lv) * 3); me.loops.foreach_get('normal', ln); ln = ln.reshape(-1, 3); Y = f(X); a, b = normais(X, F), normais(Y, F); tem = me.has_custom_normals
        if me.shape_keys:
            for k in me.shape_keys.key_blocks: q = np.empty(len(X) * 3); k.data.foreach_get('co', q); k.data.foreach_set('co', f(q.reshape(-1, 3)).astype(np.float32).ravel())
        me.vertices.foreach_set('co', Y.astype(np.float32).ravel()); me.update(); n += 1
        if tem: N = gira(ln, a[lv], b[lv]); me.normals_split_custom_set((N / np.maximum(np.linalg.norm(N, axis=1), 1e-9)[:, None]).tolist())
    from mathutils import Vector
    esc = arm.hide_get(); arm.hide_set(False); bpy.ops.object.select_all(action='DESELECT'); arm.select_set(True); bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')
    alvo = {}
    for b in arm.data.edit_bones: b.use_connect = False; alvo[b.name] = campo(novas.get(b.name, np.array(b.head)))
    for b in arm.data.edit_bones: d = Vector(alvo[b.name]) - b.head; h, t, r = b.head + d, b.tail + d, b.roll; b.head, b.tail = h, t; b.roll = r
    bpy.ops.object.mode_set(mode='OBJECT'); arm.hide_set(esc); print('[a60] porte: %d malhas; pernas %.0f mm mais compridas; coxa até %.0f%% mais cheia; dedos %.0f%% mais compridos' % (n, H * 1000, 100 * (max(FORMA_K) - 1), 100 * (DEDO['Middle'][0] - 1)))
    if ossos: import an_ossos; an_ossos.aplica(arm)            # os ossos de músculo e do rosto, no corpo e em toda roupa
def ficha(d):
    """os lugares escritos no anahi_rig.json (eixos do Unity: -x, z, -y)"""
    def p(v): q = campo(np.array([-v[0], -v[2], v[1]])); return [round(float(-q[0]), 5), round(float(q[2]), 5), round(float(-q[1]), 5)]
    for c in d['cadeias']: c['ponta'] = p(c['ponta'])
    for c in d['colisores']:
        for e in 'ab':
            z = c[e][1]; perna = 'Leg' in c['osso']; c[e] = p(c[e])
            if perna: c['raio_' + e] = round(c['raio_' + e] * float(suave(np.array([z]))[0]), 4)
    for c in d['panos']: c['v'] = p(c['v'])
    for c in d['olhos']: c['centro'] = p(c['centro'])
    d['altura'] = round(d['altura'] + H, 4)
    for k in ('quadril', 'ombro', 'olhos'): d['medidas'][k] = round(d['medidas'][k] + H, 4)
