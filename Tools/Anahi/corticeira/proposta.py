"""Proposta em 3D do Traje da Corticeira sobre o corpo da Anahí (só para aprovar o desenho; não vai para o jogo).
blender -b --factory-startup Builds/anahi/a53.blend -P Tools/Anahi/corticeira/proposta.py -- pasta [vistas]"""
import bpy, bmesh, sys, os, math, json
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
A = sys.argv[sys.argv.index('--') + 1:]; SAI = A[0]; VISTAS = A[1].split(',') if len(A) > 1 else ['frente', '34', 'esq', 'costas']
R = 'D:/19 - Zeldexile'; TEX = R + '/Builds/anahi/tex/'; O = bpy.data.objects; sc = bpy.context.scene
J = {k: np.array(v) for k, v in json.load(open(R + '/Builds/anahi/a20_rig.json', encoding='utf-8'))['juntas'].items()}
lin = lambda h: tuple((c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4) for c in (int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)))
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-9)
def ss(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

# ---------- materiais de desenho: duas faixas de luz e brilho opcional
def mat(nome, cor=None, img=None, sombra=.55, tom=(.80, .62, .86), brilho=0., grad=False, corb=(1, 1, 1)):
    m = bpy.data.materials.new(nome); m.use_nodes = True; n = m.node_tree.nodes; l = m.node_tree.links; n.clear(); m.use_backface_culling = False
    out = n.new('ShaderNodeOutputMaterial'); em = n.new('ShaderNodeEmission'); l.new(em.outputs[0], out.inputs[0])
    d = n.new('ShaderNodeBsdfDiffuse'); d.inputs[0].default_value = (1, 1, 1, 1); s = n.new('ShaderNodeShaderToRGB'); l.new(d.outputs[0], s.inputs[0])
    r = n.new('ShaderNodeValToRGB'); l.new(s.outputs[0], r.inputs[0]); e = r.color_ramp.elements; e[0].position = .30; e[1].position = .36; e[0].color = tuple(sombra * t for t in tom) + (1,); e[1].color = (1, 1, 1, 1)
    if img: b = n.new('ShaderNodeTexImage'); b.image = bpy.data.images.load(TEX + img, check_existing=True); u = n.new('ShaderNodeUVMap'); u.uv_map = 'UVMap'; l.new(u.outputs[0], b.inputs[0]); base = b.outputs[0]
    elif grad: b = n.new('ShaderNodeAttribute'); b.attribute_name = 'Cor'; base = b.outputs[0]
    else: b = n.new('ShaderNodeRGB'); b.outputs[0].default_value = lin(cor) + (1,); base = b.outputs[0]
    x = n.new('ShaderNodeMixRGB'); x.blend_type = 'MULTIPLY'; x.inputs[0].default_value = 1; l.new(base, x.inputs[1]); l.new(r.outputs[0], x.inputs[2]); fim = x.outputs[0]
    if brilho:
        g = n.new('ShaderNodeBsdfGlossy'); g.inputs[1].default_value = .32; s2 = n.new('ShaderNodeShaderToRGB'); l.new(g.outputs[0], s2.inputs[0]); r2 = n.new('ShaderNodeValToRGB'); l.new(s2.outputs[0], r2.inputs[0])
        e = r2.color_ramp.elements; e[0].position = .50; e[1].position = .58; e[0].color = (0, 0, 0, 1); e[1].color = tuple(brilho * q for q in corb) + (1,)
        a = n.new('ShaderNodeMixRGB'); a.blend_type = 'ADD'; a.inputs[0].default_value = 1; l.new(fim, a.inputs[1]); l.new(r2.outputs[0], a.inputs[2]); fim = a.outputs[0]
    l.new(fim, em.inputs[0]); return m
def tinta():
    m = bpy.data.materials.new('tinta'); m.use_nodes = True; n = m.node_tree.nodes; l = m.node_tree.links; n.clear(); m.use_backface_culling = True; m.shadow_method = 'NONE'
    out = n.new('ShaderNodeOutputMaterial'); em = n.new('ShaderNodeEmission'); em.inputs[0].default_value = lin('2a1420') + (1,); l.new(em.outputs[0], out.inputs[0]); return m
TINTA = tinta()
M = dict(vinho=mat('vinho', '5a1a30', brilho=.05), noite=mat('noite', '33202f', brilho=.05), carmim=mat('carmim', 'c22a3c', brilho=.04), marfim=mat('marfim', 'efe3cf'), ouro=mat('ouro', 'd8a044', sombra=.5, tom=(1, .62, .45), brilho=.55),
         gema=mat('gema', '7a4fd0', brilho=.8), sola=mat('sola', '3a2226'), petala=mat('petala', grad=True), folha=mat('folha', '4f7a5a'))
def contorno(o, esp):
    o.data.materials.append(TINTA); k = o.modifiers.new('tinta', 'SOLIDIFY'); k.thickness = -esp; k.offset = 1 if False else -1; k.use_flip_normals = True; k.use_rim = False; k.material_offset = 50; k.thickness = esp; k.offset = 1
def objeto(nome, X, F, m, esp=.0014, cor=None, liso=True):
    me = bpy.data.meshes.new(nome); me.from_pydata([tuple(map(float, x)) for x in X], [], [tuple(map(int, f)) for f in F]); me.materials.append(M[m]); me.update(); o = bpy.data.objects.new(nome, me); sc.collection.objects.link(o)
    if liso: me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool))
    if cor is not None: a = me.attributes.new('Cor', 'FLOAT_COLOR', 'POINT'); a.data.foreach_set('color', np.c_[cor, np.ones(len(cor))].astype(np.float32).ravel())
    if esp: contorno(o, esp)
    return o

# ---------- o corpo
c = O['Anahi_Corpo']; me = c.data; n = len(me.vertices); X = np.empty(n * 3); me.vertices.foreach_get('co', X); X = X.reshape(-1, 3)
me.calc_loop_triangles(); F = np.empty(len(me.loop_triangles) * 3, int); me.loop_triangles.foreach_get('vertices', F); F = F.reshape(-1, 3)
nomes = [g.name for g in c.vertex_groups]; braco = np.array([any(k in s for k in ('Arm', 'Hand', 'Elbow', 'Wrist', 'ShoulderHalf')) for s in nomes]); wb = np.zeros(n)
for v in me.vertices:
    for g in v.groups:
        if braco[g.group]: wb[v.index] += g.weight
_, pr, ju = np.unique(np.round(X / 1e-5).astype(np.int64), axis=0, return_index=True, return_inverse=True); ju = ju.ravel(); P = X[pr]; wb = wb[pr]; T = ju[F]; T = T[(T[:, 0] != T[:, 1]) & (T[:, 1] != T[:, 2]) & (T[:, 0] != T[:, 2])]
E = np.unique(np.sort(np.concatenate([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), 1), axis=0); gr = np.maximum(np.bincount(E.ravel(), minlength=len(P)), 1)
def media(V, k=1):
    V = V.astype(float)
    for _ in range(k):
        if V.ndim == 1: V = .5 * V + .5 * (np.bincount(E[:, 0], V[E[:, 1]], len(P)) + np.bincount(E[:, 1], V[E[:, 0]], len(P))) / gr
        else: V = np.stack([media(V[:, j]) for j in range(V.shape[1])], 1)
    return V
def normais(P, T): N = np.zeros_like(P); f = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); [np.add.at(N, T[:, j], f) for j in range(3)]; return unit(N)
N = unit(media(normais(P, T), 6)); wb = media(wb, 3); ARV = BVHTree.FromPolygons(P.tolist(), T.tolist()); ARC = BVHTree.FromPolygons(P.tolist(), T[(wb[T] < .3).all(1)].tolist()); ax = np.abs(P[:, 0]); y, z = P[:, 1], P[:, 2]
# coordenada ao longo do braço: 0 no ombro, 1 no cotovelo, 2 no punho
def ao_longo(P):
    r = np.full(len(P), -9.)
    for s, L in ((1, 'Left'), (-1, 'Right')):
        a, b, d = J[L + 'Arm'], J[L + 'ForeArm'], J[L + 'Hand']; t1 = (P - a) @ (b - a) / ((b - a) @ (b - a)); t2 = 1 + (P - b) @ (d - b) / ((d - b) @ (d - b)); q = P[:, 0] * s > 0; r[q] = np.where(t1[q] < 1, t1[q], np.maximum(t2[q], 1))
    return r
tb = ao_longo(P)
def casca(nome, campo, folga, m, base=None, esp=.0014, vivo=0, mvivo='ouro', alisa=0):
    """a pele onde campo > 0, cortada na linha exata, afastada; vivo = raio do debrum na beirada"""
    B = P if base is None else base; Q = B + N * (folga[:, None] if np.ndim(folga) else folga); s = np.where(np.abs(campo) < 1e-7, 1e-7, campo); novo = {}; V = [Q]; fs = []; bord = []; k = len(Q); ex = []
    def corta(a, b):
        nonlocal k
        q = (min(a, b), max(a, b))
        if q not in novo: t = s[a] / (s[a] - s[b]); ex.append(Q[a] + (Q[b] - Q[a]) * t); novo[q] = k; k += 1
        return novo[q]
    pos = s > 0; ct = pos[T].sum(1); fs = T[ct == 3].tolist()
    for t in T[(ct == 1) | (ct == 2)]:
        t = t.tolist()
        while not (pos[t[0]] and not pos[t[2]]): t = t[1:] + t[:1]
        if pos[t[1]]: a, b = corta(t[1], t[2]), corta(t[2], t[0]); fs += [[t[0], t[1], a], [t[0], a, b]]; bord.append((a, b))
        else: a, b = corta(t[0], t[1]), corta(t[2], t[0]); fs.append([t[0], a, b]); bord.append((a, b))
    V = np.vstack([Q] + ([np.array(ex)] if ex else [])); fs = np.array(fs); u, inv = np.unique(fs, return_inverse=True); o = objeto(nome, V[u], inv.reshape(-1, 3), m, esp)
    if vivo and bord:
        viz = {}
        for a, b in bord: viz.setdefault(a, []).append(b); viz.setdefault(b, []).append(a)
        falta = set(viz)
        while falta:
            pont = [v for v in falta if len(viz[v]) == 1]; a = pont[0] if pont else next(iter(falta)); fio = [a]; falta.discard(a)
            while True:
                q = [v for v in viz[fio[-1]] if v in falta]
                if not q: break
                fio.append(q[0]); falta.discard(q[0])
            if len(fio) > 12: L = V[fio]; fecha = np.linalg.norm(L[0] - L[-1]) < .012; tubo(nome + '_vivo', reamostra(L, fecha, .006, 6), vivo, mvivo, fecha)
    return o
def reamostra(L, fecha, passo=.006, alisa=0):
    if fecha: L = np.vstack([L, L[:1]])
    d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(L, axis=0), axis=1))]; k = max(8, int(d[-1] / passo)); t = np.linspace(0, d[-1], k + 1); L = np.stack([np.interp(t, d, L[:, j]) for j in range(3)], 1)
    if fecha: L = L[:-1]
    for _ in range(alisa): a = (np.roll(L, 1, 0) + np.roll(L, -1, 0)) / 2; a = a if fecha else np.vstack([L[:1], a[1:-1], L[-1:]]); L = .5 * L + .5 * a
    return L
def tubo(nome, L, r, m, fecha=False, lados=8, esp=.0011):
    L = np.asarray(L, float); k = len(L); r = np.broadcast_to(r, k); t = unit((np.roll(L, -1, 0) - np.roll(L, 1, 0)) if fecha else np.gradient(L, axis=0)); u = np.cross(t[0], [0, 0, 1.]); u = u if np.linalg.norm(u) > .1 else np.cross(t[0], [1., 0, 0]); U = []
    for i in range(k): u = unit(u - t[i] * (u @ t[i])); U.append(u)
    U = np.array(U); W = np.cross(t, U); a = np.linspace(0, 2 * np.pi, lados, endpoint=False); V = (L[:, None] + r[:, None, None] * (U[:, None] * np.cos(a)[None, :, None] + W[:, None] * np.sin(a)[None, :, None])).reshape(-1, 3); fs = []
    for i in range(k if fecha else k - 1):
        for j in range(lados): j2 = (j + 1) % lados; i2 = (i + 1) % k; fs.append((i * lados + j, i * lados + j2, i2 * lados + j2, i2 * lados + j))
    if not fecha: fs += [tuple(range(lados))[::-1], tuple(range((k - 1) * lados, k * lados))]
    return objeto(nome, V, fs, m, esp)
MARF = [np.array(lin(h)) for h in ('a98a7c', 'ead9c2', 'f6ecdc')]
CARM = [np.array(lin(h)) for h in ('5e1022', 'b8233a', 'e2495a')]
def petala(nome, eixo, lado, larg, concavo=.18, ponta=1.7, cheia=.62, cores=CARM, debrum=.0016, esp=.0014, nervura=True, grossa=.0022, base=.35, m=13):
    """folha ao longo de eixo (k,3); lado = direção da largura em cada ponto; concavo curva as beiradas para dentro"""
    k = len(eixo); t = np.linspace(0, 1, k); L = np.broadcast_to(lado, (k, 3)); d = unit(np.gradient(eixo, axis=0)); L = unit(L - d * (L * d).sum(1)[:, None]); nor = np.cross(d, L)
    w = np.where(t < cheia, base + (1 - base) * np.sin(np.pi / 2 * t / cheia), np.cos(np.pi / 2 * ((t - cheia) / (1 - cheia)) ** ponta)) * larg / 2; w = np.maximum(w, .0006); s = np.linspace(-1, 1, m)
    V = eixo[:, None] + L[:, None] * (w[:, None] * s)[..., None] - nor[:, None] * (concavo * w[:, None] * (np.abs(s) ** 2))[..., None] + nor[:, None] * (.0016 * nervura * np.exp(-(s / .09) ** 2) * (1 - t)[:, None])[..., None]
    q = t[:, None] * np.ones(m); C = cores[0] * (1 - ss(0, .45, q))[..., None] + cores[1] * (ss(0, .45, q) * (1 - ss(.6, 1, q)))[..., None] + cores[2] * ss(.6, 1, q)[..., None]; C = C * (1 - .30 * np.exp(-(s / .05) ** 2) * nervura * (1 - t[:, None]))[..., None]
    fs = [(i * m + j, i * m + j + 1, (i + 1) * m + j + 1, (i + 1) * m + j) for i in range(k - 1) for j in range(m - 1)]; o = objeto(nome, V.reshape(-1, 3), fs, 'petala', 0, C.reshape(-1, 3))
    g = o.modifiers.new('g', 'SOLIDIFY'); g.thickness = grossa; g.offset = 0; contorno(o, esp)
    if debrum: tubo(nome + '_d', np.vstack([V[:, 0], V[::-1, -1]]), debrum, 'ouro', esp=.0009)
    return V
def bezier(p, k=24): p = np.array(p, float); t = np.linspace(0, 1, k)[:, None]; return (1 - t) ** 3 * p[0] + 3 * (1 - t) ** 2 * t * p[1] + 3 * (1 - t) * t ** 2 * p[2] + t ** 3 * p[3]
def flor(nome, c, frente, cima, tam):
    """a flor da corticeira: a pétala larga virada, a quilha curva e as duas asas"""
    f = unit(np.array(frente, float)); u = np.array(cima, float); u = unit(u - f * (u @ f)); l = np.cross(u, f); q = lambda a, b, d: np.array(c) + tam * (a * l + b * u + d * f)
    petala(nome + 'a', bezier([q(0, 0, .02), q(0, .35, .22), q(0, .8, .20), q(0, 1.05, -.05)], 16), l, tam * 1.05, -.22, 2.4, .58, debrum=.0010, esp=.0010)
    for s in (-1, 1): petala(nome + 'b%d' % s, bezier([q(0, 0, .05), q(.30 * s, .10, .26), q(.70 * s, .05, .24), q(.92 * s, -.22, .02)], 14), u, tam * .55, -.2 * s, 2., .6, debrum=.0008, esp=.0010)
    petala(nome + 'c', bezier([q(0, 0, .05), q(0, -.25, .32), q(0, -.62, .34), q(0, -.85, .08)], 14), l, tam * .42, .3, 1.8, .55, debrum=.0008, esp=.0010)
    for i, a in enumerate((-.12, 0, .12)): tubo(nome + 'e%d' % i, bezier([q(0, 0, .05), q(a, .05, .35), q(a * 2, .25, .55), q(a * 2.4, .48, .50)], 10), tam * .022, 'ouro', esp=.0006)
    esfera(nome + 'g', q(0, 0, .16), tam * .13, 'gema')
def esfera(nome, c, r, m, esp=.0009, esc=(1, 1, 1)):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=1); V = np.array([v.co[:] for v in bm.verts]) * r * np.array(esc) + c; fs = [[v.index for v in f.verts] for f in bm.faces]; bm.free(); return objeto(nome, V, fs, m, esp)
def fora(p, d=0., arv=ARV): loc, nn, _, _ = arv.find_nearest(Vector(p)); return np.array(loc + nn * d), np.array(nn)

exec(open(os.path.dirname(os.path.abspath(__file__)) + '/desenho.py', encoding='utf-8').read())

# ---------- pele, rosto, olhos e cabelo dela
def veste(o, ms, esp):
    q = np.zeros(len(o.data.polygons), np.int32); o.data.polygons.foreach_get('material_index', q); o.data.materials.clear(); [o.data.materials.append(m) for m in ms]; o.data.polygons.foreach_set('material_index', q); o.data.update()
    if esp: contorno(o, esp)
veste(c, [mat('pele', img='anahi_corpo_cor.png', sombra=.80, tom=(1, .80, .80)), mat('peleb', img='anahi_rosto_cor.png', sombra=.8), mat('maos', img='anahi_maos_cor.png', sombra=.80, tom=(1, .80, .80))], .0012)
# o top esportivo é pintado na pele: sob este traje o colo, os ombros e as costas altas precisam da pele limpa (no jogo, textura própria)
im = bpy.data.images.load(TEX + 'anahi_corpo_cor.png', check_existing=True); px = np.empty(im.size[0] * im.size[1] * 4, np.float32); im.pixels.foreach_get(px); px = px.reshape(im.size[1], im.size[0], 4); uvl = me.uv_layers['UVMap'].data; lv = np.empty(len(me.loops), int); me.loops.foreach_get('vertex_index', lv); uv = np.empty(len(lv) * 2); uvl.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
q = (np.abs(X[lv, 0]) < .03) & (np.abs(X[lv, 2] - 1.350) < .008) & (X[lv, 1] < 0); u_ = (uv[q] * [im.size[0], im.size[1]]).astype(int); cor = np.median(px[np.clip(u_[:, 1], 0, im.size[1] - 1), np.clip(u_[:, 0], 0, im.size[0] - 1), :3], 0); print('pele do colo', cor)
limpa = mat('pele_limpa', ''.join('%02x' % int(round(255 * v)) for v in cor), sombra=.80, tom=(1, .80, .80)); c.data.materials[1] = limpa; ls = np.empty(len(me.polygons), int); me.polygons.foreach_get('loop_start', ls); mi = np.empty(len(ls), np.int32); me.polygons.foreach_get('material_index', mi); Xp = X[lv[ls]]
mi[(mi == 0) & (Xp[:, 2] > 1.19) & (Xp[:, 2] < 1.362) & (np.abs(Xp[:, 0]) < .175)] = 1; me.polygons.foreach_set('material_index', mi); me.update()
veste(O['Anahi_Rosto'], [mat('rosto', img='anahi_rosto_cor.png', sombra=.84, tom=(1, .82, .82)), mat('boca', img='anahi_boca_cor.png', sombra=.9), mat('tracos', img='anahi_tracos_cor.png', sombra=1, tom=(1, 1, 1))], 0)
veste(O['Anahi_Olhos'], [mat('olhos', img='anahi_olhos_cor.png', sombra=.9)], 0); veste(O['Anahi_Cabelo'], [mat('cabelo', '231a33', sombra=.55, tom=(.8, .75, .95), brilho=.07, corb=(.42, .22, 1))], .0012)
O['Anahi_Cabelo'].data.materials[0].shadow_method = 'NONE'
for k in ('Anahi_Calca', 'Anahi_Camisa', 'Anahi_Alpercatas', 'Anahi_Correia', 'Anahi'): O[k].hide_render = True
for o in O:
    if o.type in ('LIGHT', 'CAMERA'): o.hide_render = True
s = bpy.data.objects.new('sol', bpy.data.lights.new('sol', 'SUN')); s.data.energy = 3.2; s.data.angle = .02; sc.collection.objects.link(s)
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = lin('d9d3cb') + (1,); w.node_tree.nodes['Background'].inputs[1].default_value = 1
r = sc.render; r.engine = 'BLENDER_EEVEE'; sc.eevee.taa_render_samples = 32; sc.eevee.use_soft_shadows = False; sc.eevee.shadow_cascade_size = '4096'; sc.view_settings.view_transform = 'Standard'
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'
QUAD = dict(colo=(0, 1.24, .46, 1000), colo34=(35, 1.24, .46, 1000), colol=(90, 1.24, .46, 1000), frente=(0, .84, 1.84, 1000), esq=(90, .84, 1.84, 1000), dir=(-90, .84, 1.84, 1000), costas=(180, .84, 1.84, 1000), **{'34': (35, .84, 1.84, 1000), '34d': (-35, .84, 1.84, 1000), '34t': (145, .84, 1.84, 1000)},
            rosto=(22, 1.52, .42, 1000), busto=(20, 1.30, .80, 1000), quadril=(28, .80, .75, 1000), pes=(35, .30, .70, 1000), perfil=(75, 1.52, .42, 1000))
for v in VISTAS:
    az, zc, h, px = QUAD[v]; a = math.radians(az); d = Vector((math.sin(a), -math.cos(a), .06 if h < 1 else 0)).normalized(); cam.location = Vector((0, 0, zc)) + d * 5; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    b = a - math.radians(35); s.rotation_euler = Vector((-math.sin(b), math.cos(b), -.75)).to_track_quat('-Z', 'Y').to_euler(); r.resolution_y = px; r.resolution_x = int(px * (.60 if h > 1 else 1)); cam.data.ortho_scale = h; r.filepath = '%s/%s.png' % (SAI, v); bpy.ops.render.render(write_still=True)
