"""Prova do Jorge de noite: oito poses, com as juntas resolvidas como VillagerJoints.cs, na luz do jogo (retrato/morador.osl) e em barro. Mede o que atravessa.
blender -b -P jorge_noite_prova.py -- <base> <saida do jorge_noite.py> <pasta das fotos> [pose,pose | tudo] [vistas]      depois: python jorge_noite_prova.py junta <pasta das fotos>
vistas: 'corpo' (padrão), 'lod1', 'lod2', 'perto' (rosto e gola, mãos, pés, barra), 'olha' (colo, costuras, forros, joelho; 'olha1' e 'olha2' nas versões de longe) ou 'couraca'."""
import json, math, os, shutil, sys, tempfile
if sys.argv[1:2] == ['junta']:
    from PIL import Image, ImageDraw, ImageFont
    p = sys.argv[2]; LETRA = ImageFont.truetype('arial.ttf', 16)
    for a in sorted(x for x in os.listdir(p) if x.endswith('.folha')):
        J = json.load(open(os.path.join(p, a), encoding='utf-8')); I = [Image.open(f).convert('RGB') for f in J['F']]; w, h = I[0].size; n = J['n']; S = Image.new('RGB', (n * w, (len(I) + n - 1) // n * h))
        for i, (m, l) in enumerate(zip(I, J['leg'])): ImageDraw.Draw(m).text((8, 6), l, font=LETRA, fill=(255, 255, 255), stroke_width=1, stroke_fill=(0, 0, 0)); S.paste(m, (i % n * w, i // n * h))
        S.save(os.path.join(p, a[:-6] + '.jpg'), quality=92); [os.remove(f) for f in J['F']]; os.remove(os.path.join(p, a)); print(a[:-6] + '.jpg', S.size)
    sys.exit()
import bpy, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
AQUI = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, AQUI); BASE, PASTA, FOTOS, *ex = sys.argv[sys.argv.index('--') + 1:]; quais = ex[0] if ex else 'tudo'; vistas = ex[1] if len(ex) > 1 else 'corpo'; os.makedirs(FOTOS, exist_ok=True)
BASE, PASTA, FOTOS = map(os.path.abspath, (BASE, PASTA, FOTOS)); NOME = 'jorge_noite'; C = json.load(open(os.path.join(BASE, 'jorge_rosto.json'))); RIG = json.load(open(os.path.join(BASE, 'jorge_rig.json')))
bpy.ops.wm.open_mainfile(filepath=os.path.join(PASTA, NOME + '.blend')); sc = bpy.context.scene; ro = bpy.data.objects['mor']; ro.data.pose_position = 'REST'
for o in bpy.data.objects: o.hide_render = True
import jorge_pose; jorge_pose.liga(ro, RIG)
from jorge_pose import *


# ---------------------------------------------------------------- a malha
def le(nome):
    o = bpy.data.objects[nome]; me = o.data; n = len(me.vertices); P = np.zeros(n * 3); me.vertices.foreach_get('co', P); F = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', F); W = np.zeros((n, len(ORDEM))); ix = [ORDEM.index(g.name) for g in o.vertex_groups]
    for v in me.vertices:
        for g in v.groups: W[v.index, ix[g.group]] = g.weight
    me.calc_normals_split(); N = np.zeros(len(F) * 3); me.loops.foreach_get('normal', N); U = {}
    for l in me.uv_layers: a = np.zeros(len(F) * 2, np.float32); l.data.foreach_get('uv', a); U[l.name] = a.reshape(-1, 2)
    return dict(P=P.reshape(-1, 3), F=F.reshape(-1, 3), W=W, N=N.reshape(-1, 3), U=U, K={k.name: (lambda a: (k.data.foreach_get('co', a), a.reshape(-1, 3))[1])(np.zeros(n * 3)) - P.reshape(-1, 3) for k in me.shape_keys.key_blocks} if me.shape_keys else {})
def veste(m, M):
    """A pele de quatro ossos, como na placa de vídeo."""
    P = np.zeros_like(m['P']); vi = m['F'].ravel(); N = np.zeros_like(m['N'])
    for i, n in enumerate(ORDEM):
        w = m['W'][:, i]; k = np.where(w > 0)[0]
        if len(k): R, T = M[n]; P[k] += w[k, None] * ((m['P'][k] - CAB[n]) @ R.T + T); q = np.where(w[vi] > 0)[0]; N[q] += w[vi][q, None] * (m['N'][q] @ R.T)
    return P, N / (np.linalg.norm(N, axis=1)[:, None] + 1e-12)
JUNTO = {}
def vn(P, F):
    """Normais do barro e do traço. As peças se tocam mas não dividem pontos: quem está no mesmo lugar em repouso e olha para o mesmo lado soma as faces (o forro, que olha para dentro, não entra)."""
    f = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); n = np.zeros_like(P); [np.add.at(n, F[:, i], f) for i in range(3)]; u = n / (np.linalg.norm(n, axis=1)[:, None] + 1e-15)
    if F.ctypes.data not in JUNTO:
        _, k = np.unique((P * 1e5).round().astype(np.int64), axis=0, return_inverse=True); k = k.ravel(); o = np.argsort(k, kind='stable'); pa = []
        for g in np.split(o, np.flatnonzero(np.diff(k[o])) + 1):
            if len(g) > 1: pa += [(a, b) for a in g for b in g if a != b and u[a] @ u[b] > .3]
        JUNTO[F.ctypes.data] = np.array(pa, int).reshape(-1, 2)
    a, b = JUNTO[F.ctypes.data].T; m = n.copy(); np.add.at(m, a, n[b]); return m / (np.linalg.norm(m, axis=1)[:, None] + 1e-15)


# ---------------------------------------------------------------- a luz do jogo
sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.shading_system = True; sc.cycles.samples = 9; sc.cycles.use_denoising = False; sc.cycles.max_bounces = 0; sc.cycles.transparent_max_bounces = 60; sc.view_settings.view_transform = 'Standard'; sc.render.threads_mode = 'FIXED'; sc.render.threads = 8
sc.world = bpy.data.worlds.new('w'); sc.world.use_nodes = True; sc.world.node_tree.nodes['Background'].inputs[0].default_value = (.30, .36, .42, 1)
im0 = bpy.data.images.load(os.path.join(PASTA, NOME + '_cor.png')); im0.alpha_mode = 'CHANNEL_PACKED'; im0.colorspace_settings.name = 'Non-Color'; px = np.zeros(im0.size[0] * im0.size[1] * 4, np.float32); im0.pixels.foreach_get(px); px[3::4] = 1; so = os.path.join(tempfile.mkdtemp(), 'cor.png'); im = bpy.data.images.new('so', *im0.size, alpha=True); im.pixels.foreach_set(px); im.filepath_raw = so; im.file_format = 'PNG'; im.save(); bpy.data.images.remove(im); im = bpy.data.images.load(so)
OSL = os.path.join(tempfile.mkdtemp(), 'morador.osl'); open(OSL, 'w', encoding='utf-8').write(open(os.path.join(AQUI, '..', 'retrato', 'morador.osl'), encoding='utf-8').read().replace('I * -1', 'I'))        # no Cycles, I já aponta para a câmera: sem isto a luz de borda acende o corpo todo
def material(nm):
    m = bpy.data.materials.new(nm); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N, L = nt.nodes.new, nt.links.new; s = N('ShaderNodeScript'); s.mode = 'EXTERNAL'; s.filepath = OSL; s.update(); L(s.outputs[0], N('ShaderNodeOutputMaterial').inputs[0]); te = N('ShaderNodeTexImage'); te.image = im; L(te.outputs[0], s.inputs['tex'])
    for a, d in (('UVMap', te.inputs[0]), ('rosto', s.inputs['rosto']), ('boca', s.inputs['boca'])): u = N('ShaderNodeUVMap'); u.uv_map = a; L(u.outputs[0], d)
    for a in ('n0', 'n1'): t = N('ShaderNodeAttribute'); t.attribute_name = a; L(t.outputs['Vector'], s.inputs[a])
    p = lambda k, v: setattr(s.inputs[k], 'default_value', v); sh = C.get('shape', [.10, .60, .80, .92, 0]); v3 = lambda v: (*v, 0, 0, 0)[:3]
    for k, v in dict(EyeL=v3(C['eyeL']), EyeR=v3(C['eyeR']), EyeSize=v3(C['eyeSize']), Iris=v3(C['iris']), IrisR=C['irisRadius'], Lid=v3(C['lid']), Lash=(C['lash'][0], min(max((C['lash'][1] - .10) / .24, 0), 1), 0), Shape=v3(sh[:3]), Shape2=(sh[4], C.get('lower', 1.), sh[3]), Gap=v3(C['gap']), Asa=(C.get('wing', 0.), 0, 1 - C.get('lamp', 1.)), Branco=v3(C.get('ball', (.96, .945, .93))), Mouth=(C['mouth'][0], C['mouth'][1], 0)).items(): p(k, v)
    return m, s
mat, S0 = material('t'); tinta, S9 = material('traco'); S9.inputs['modo'].default_value = 9
def cena(nm, m, ma): x = bpy.data.meshes.new(nm); x.from_pydata(m['P'].tolist(), [], m['F'].tolist()); [x.uv_layers.new(name=k).data.foreach_set('uv', a.ravel()) for k, a in m['U'].items()]; x.materials.append(ma); x.attributes.new('n0', 'FLOAT_VECTOR', 'CORNER'); x.attributes.new('n1', 'FLOAT_VECTOR', 'CORNER'); q = bpy.data.objects.new(nm, x); sc.collection.objects.link(q); return q
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; sc.render.resolution_percentage = 100; sc.render.image_settings.file_format = 'PNG'
def liso(nm, cor): m = bpy.data.materials.new(nm); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); e = nt.nodes.new('ShaderNodeEmission'); e.inputs[0].default_value = (*cor, 1); nt.links.new(e.outputs[0], nt.nodes.new('ShaderNodeOutputMaterial').inputs[0]); return m
movel = []
def caixa(lo, hi, cor):
    lo, hi = np.array(lo, float), np.array(hi, float)
    for i, k in enumerate((1.0, .80, .62)):        # topo claro, lados mais escuros
        me = bpy.data.meshes.new('m'); a = 2 - i; u, v = [j for j in range(3) if j != a]; q = []
        for lado in (lo, hi):
            for x, y in ((0, 0), (1, 0), (1, 1), (0, 1)): p = lo.copy(); p[a] = lado[a]; p[u] = (lo, hi)[x][u]; p[v] = (lo, hi)[y][v]; q.append(p.tolist())
        me.from_pydata(q, [], [(0, 1, 2, 3), (4, 5, 6, 7)]); me.materials.append(liso('l', tuple(c * k for c in cor))); o = bpy.data.objects.new('m', me); sc.collection.objects.link(o); movel.append(o)
def foto(olha, az, el, larg, arq, res, barro, sol=None, traco=1.):
    a, e = math.radians(az), math.radians(el); d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))); dist = max(larg * 2.6, 1.1); cam.data.type = 'PERSP'; sc.render.resolution_x, sc.render.resolution_y = res; cam.data.sensor_fit = 'HORIZONTAL'; cam.data.angle = 2 * math.atan(larg / 2 / dist); cam.location = Vector(olha) + d * dist; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.data.clip_start = .02; ol = np.array(cam.location)
    if sol is None: sol = (.35, -.80, .50) if not barro else tuple(np.array((math.sin(a + .7), -math.cos(a + .7), .55)))
    for q, inc in PINTA: P, N0, N1, F = q['agora']; fu = P - ol; fu /= np.linalg.norm(fu, axis=1)[:, None]; x = q['obj'].data; x.vertices.foreach_set('co', (P + N1 * (.0011 * larg / 1.0 * traco * inc) + fu * .004 * inc).astype(np.float32).ravel()); x.attributes['n0'].data.foreach_set('vector', N0.astype(np.float32).ravel()); x.attributes['n1'].data.foreach_set('vector', N1[F.ravel()].astype(np.float32).ravel()); x.update(); q['obj'].hide_render = bool(inc and barro)
    for s, md in ((S0, int(barro)), (S9, 9)): s.inputs['modo'].default_value = md; s.inputs['sol'].default_value = sol; s.inputs['Lids'].default_value = (.22, 0, 0); s.inputs['Look'].default_value = (0, -.012, 0)
    sc.render.filepath = arq; bpy.ops.render.render(write_still=True)
def folha(nome, FS, n): json.dump(dict(F=[f for f, _ in FS], leg=[l for _, l in FS], n=n), open(os.path.join(FOTOS, nome + '.folha'), 'w', encoding='utf-8'))


if vistas == 'couraca':
    m = le('jorge_couraca'); P = m['P']; N1 = vn(P, m['F']); PINTA = [(dict(obj=cena('a', m, mat), agora=(P, m['N'], N1, m['F'])), 0), (dict(obj=cena('b', m, tinta), agora=(P, m['N'], N1, m['F'])), 1)]; FS = []; c = (0, 0, .74)
    for i, (az, el, l, b) in enumerate(((0, 4, 1.55, 0), (35, 12, 1.55, 0), (180, 8, 1.55, 0), (25, 45, 1.4, 0), (30, -25, 1.4, 0), (90, 0, 1.55, 0), (35, 12, 1.55, 1), (150, 20, 1.55, 1))): f = os.path.join(FOTOS, 'cou.%d.png' % i); foto(c, az, el, l, f, (620, 660), b, traco=.8); FS.append((f, ('barro ' if b else '') + '%d/%d' % (az, el)))
    folha('couraca', FS, 4); FS = []
    for i, (c, az, el, l) in enumerate((((0, 0, 1.27), 0, 10, .75), ((0, 0, 1.36), 40, 35, .45), ((.2, 0, 1.2), 90, 5, .6), ((0, 0, 1.36), 180, 15, .45), ((0, 0, 1.25), -50, -15, .75), ((0, 0, 1.36), 0, 50, .40), ((-.15, 0, 1.30), -120, 20, .45), ((0, 0, .06), 30, 25, .6))): f = os.path.join(FOTOS, 'cop.%d.png' % i); foto(c, az, el, l, f, (560, 560), 0, traco=.8); FS.append((f, '%d/%d' % (az, el)))
    folha('couraca-perto', FS, 4); sys.exit()
OLHA = {        # de perto, onde a roupa costuma falhar: (junta, desvio, giro, altura, largura, barro)
    'empe': [('Head', (0, -.05, -.12), 0, -5, .42, 0), ('Head', (0, -.05, -.14), 35, 30, .42, 0), ('Head', (0, 0, -.12), 150, 20, .42, 0), ('Head', (0, 0, -.1), 0, -30, .5, 0), ('Hips', (0, 0, .28), 180, 5, .9, 0), ('Hips', (0, 0, -.2), 20, -40, .8, 0), ('LeftArm', (.02, 0, -.12), 25, 0, .34, 0), ('LeftArm', (.02, 0, -.12), 200, 5, .34, 0), ('LeftFoot', (0, -.08, 0), 90, 8, .36, 0), ('LeftFoot', (0, -.08, 0), -70, 20, .36, 0), ('Hips', (0, 0, .28), 20, 5, .9, 1), ('Hips', (0, 0, .28), 180, 5, .9, 1)],
    'beira': [('Hips', (0, -.15, 0), 0, 12, .75, 0), ('Hips', (0, -.15, 0), 25, 45, .75, 0), ('Hips', (0, -.1, 0), 0, 75, .9, 0), ('Hips', (0, -.1, 0), 90, 10, .75, 0), ('Hips', (0, 0, 0), 180, 15, .75, 0), ('Hips', (0, -.15, 0), 0, -20, .75, 0), ('LeftLeg', (0, 0, 0), 110, -5, .40, 0), ('LeftArm', (0, 0, -.05), 130, 15, .5, 0), ('Hips', (0, -.15, 0), 0, 12, .75, 1), ('Hips', (0, -.15, 0), 25, 45, .75, 1), ('LeftLeg', (0, 0, 0), 70, 10, .5, 0), ('LeftLeg', (0, 0, 0), 110, -5, .40, 1)],
    'pensa': [('Head', (0, -.05, -.05), 0, -10, .5, 0), ('Head', (0, -.05, -.05), 60, 0, .5, 0), ('Head', (0, -.05, -.05), -60, 5, .5, 0), ('Head', (0, 0, -.05), 180, 40, .6, 0), ('RightForeArm', (0, 0, 0), -60, 10, .45, 0), ('Hips', (0, 0, .1), 170, 10, .7, 0), ('RightHand', (0, 0, .05), -30, -10, .28, 0), ('RightArm', (0, 0, 0), -120, 20, .5, 0), ('Hips', (0, -.1, .1), 0, 15, .8, 0), ('Hips', (0, -.1, .1), 40, 45, .8, 0), ('RightFoot', (0, -.08, 0), -60, 10, .4, 0), ('Hips', (0, -.1, .1), 20, 18, .5, 1)],
    'curvado': [('Hips', (0, -.15, .1), 0, 15, .75, 0), ('Hips', (0, -.15, .1), 30, 40, .75, 0), ('Hips', (0, -.1, .1), 0, -15, .75, 0), ('Head', (0, 0, -.1), 180, 40, .6, 0), ('LeftForeArm', (0, 0, 0), 80, 5, .5, 0), ('Hips', (0, 0, .25), 180, 10, .5, 0), ('RightArm', (0, 0, -.1), -110, 10, .6, 0), ('Hips', (0, 0, .1), 150, 15, .8, 0), ('Hips', (0, -.15, .1), 0, 15, .75, 1), ('LeftArm', (0, 0, -.1), 30, 20, .5, 1), ('Hips', (0, 0, .1), 150, 15, .8, 1), ('Head', (0, -.05, -.1), 20, 20, .45, 0)],
    'apoiado': [('Hips', (0, -.15, .1), 0, 15, .9, 0), ('LeftForeArm', (0, 0, 0), 80, 5, .5, 0), ('LeftForeArm', (0, -.05, 0), 20, 25, .5, 0), ('Hips', (0, 0, .15), 150, 15, .9, 0), ('Head', (0, -.05, -.1), 20, 5, .5, 0), ('RightForeArm', (0, 0, 0), -80, 5, .5, 0), ('LeftLeg', (0, .02, .02), 60, 15, .24, 0), ('LeftLeg', (0, .02, .02), 60, 15, .24, 1), ('Head', (.03, -.10, .02), 25, 0, .18, 0)],
    'andando': [('Hips', (0, 0, -.1), 0, 5, .7, 0), ('Hips', (0, 0, -.1), 45, -10, .7, 0), ('Hips', (0, 0, -.1), 200, 5, .7, 0), ('Hips', (0, 0, -.1), -90, 5, .7, 0), ('LeftFoot', (0, -.05, .05), 180, 10, .45, 0), ('LeftFoot', (0, -.05, .05), 60, 20, .45, 0), ('RightFoot', (0, -.05, .08), 180, 10, .45, 0), ('RightFoot', (0, -.05, .08), -50, 20, .45, 0), ('Hips', (0, 0, -.1), 0, -40, .7, 0), ('Hips', (0, 0, -.1), 200, 5, .7, 1), ('LeftArm', (0, 0, -.05), 60, 5, .5, 0), ('RightArm', (0, 0, -.05), -60, 5, .5, 0)],
    'deitado': [('Hips', (0, -.3, .1), 0, 35, 1.1, 0), ('Head', (0, 0, 0), 40, 45, .6, 0), ('Head', (0, -.1, .05), 0, 70, .5, 0), ('LeftFoot', (0, 0, .05), 20, 25, .5, 0), ('Hips', (0, 0, 0), 70, 20, 1., 0), ('LeftHand', (0, 0, 0), 80, 40, .4, 0)]}
OLHA['joelho'] = OLHA['andando']
suf = {'lod1': '_lod1', 'lod2': '_lod2', 'olha1': '_lod1', 'olha2': '_lod2'}.get(vistas, ''); m = le(NOME + suf); Q0 = m['P'] + (sum(m['K'][k] * v for k, v in (('triste', .10), ('testaE', .15), ('testaD', .15))) if m['K'] else 0); m['P'] = Q0; vn(Q0, m['F']); a_, b_ = dict(obj=cena('a', m, mat)), dict(obj=cena('b', m, tinta)); PINTA = [(a_, 0), (b_, 1)]
relato = {}
for nome in (POSES if quais == 'tudo' else quais.split(',')):
    p = POSES[nome](); M = p.resolve(); P, N0 = veste(m, M); N1 = vn(P, m['F']); a_['agora'] = b_['agora'] = (P, N0, N1, m['F']); np.savez(os.path.join(FOTOS, nome + '.npz'), P=P); [bpy.data.objects.remove(o) for o in movel]; movel.clear(); pos = {k: M[k][1].round(3).tolist() for k in ('Hips', 'LeftUpLeg', 'LeftLeg', 'LeftFoot', 'RightFoot', 'LeftHand', 'RightHand', 'Head')}; relato[nome] = dict(curva=getattr(p, 'curva', None), ossos=pos, minimo=P.min(0).round(3).tolist(), maximo=P.max(0).round(3).tolist())
    hip = M['LeftUpLeg'][1]; sen = nome in ('beira', 'curvado', 'pensa', 'apoiado')
    if sen: k = (np.abs(P[:, 0]) < .30) & (P[:, 1] > hip[1] - .05) & (P[:, 2] < hip[2]); assento = float(np.percentile(P[k, 2], 12)); relato[nome]['assento'] = round(assento, 3); caixa((-.95, hip[1] - .20, .10), (.95, hip[1] + .75, assento), (.42, .36, .30))
    if nome == 'deitado': caixa((-.45, -1.05, -.35), (.45, 1.05, 0), (.42, .36, .30))
    else: caixa((-3, -3, -.05), (3, 3, 0), (.22, .20, .17))
    cen = (P.min(0) + P.max(0)) / 2; FS = []
    if vistas in ('olha', 'olha1', 'olha2'): V = [(tuple(np.array(M[o][1]) + dx), a, e, l, b) for o, dx, a, e, l, b in OLHA[nome]]; res = (560, 560)
    elif vistas in ('corpo', 'lod1', 'lod2'):
        larg = 1.45 if sen else 1.25; res = (560, 900) if not sen else (640, 760)
        if nome == 'deitado': V = [((0, 0, .1), 0, 62, 2.2, 0), ((0, 0, .1), 90, 14, 2.2, 0), ((0, .1, .12), 55, 30, 2.1, 0), ((0, .1, .12), 55, 30, 2.1, 1)]; res = (900, 620)
        elif nome == 'andando': larg = 1.45; V = [((0, 0, .95), 0, 3, larg, 0), ((0, 0, .95), 40, 6, larg, 0), ((0, 0, .95), 90, 3, larg, 0), ((0, 0, .95), 215, 6, larg, 0), ((0, 0, .95), 90, 3, larg, 1), ((0, 0, .95), 215, 6, larg, 1)]
        else: V = [(tuple(cen * (0, 1, 1)), a, e, larg, b) for a, e, b in ((0, 4, 0), (40, 8, 0), (90, 3, 0), (200, 10, 0), (40, 8, 1), (200, 10, 1))]
    else:
        T = lambda *o: tuple(np.mean([M[x][1] for x in o], 0)); hd = np.array(M['Head'][1]); V = [(tuple(hd + (0, -.03, .10)), 15, 2, .30, 0), (tuple(hd + (0, 0, -.06)), 195, 12, .60, 0), (T('LeftHand', 'zx_dedo20_E'), 60, 12, .36, 0), (T('RightHand', 'zx_dedo20_D'), -25, 12, .36, 0), (T('LeftForeArm', 'LeftArm'), 60, 5, .50, 0), (tuple(np.array(T('Hips', 'LeftUpLeg', 'RightUpLeg')) + (0, -.05, 0)), 30, 25, .70, 0), (T('LeftLeg'), 50, 5, .55, 0), (T('LeftFoot', 'LeftToeBase'), 45, 25, .42, 0), (T('LeftFoot', 'LeftToeBase'), -40 if sen else 200, 14, .42, 0), (tuple(hd + (0, -.05, -.16)), -35, 12, .50, 1), (T('LeftForeArm', 'LeftArm'), 60, 5, .50, 1), (T('LeftLeg'), 50, 5, .55, 1)]; res = (560, 560)
    for i, (c, az, el, l, b) in enumerate(V): [setattr(o, 'hide_render', el < -15) for o in movel]; f = os.path.join(FOTOS, '%s.%s.%d.png' % (nome, vistas, i)); foto(c, az, el, l, f, res, b); FS.append((f, '%s %s%d/%d' % (nome, 'barro ' if b else '', az, el)))
    folha(nome + ('' if vistas == 'corpo' else '-' + vistas), FS, {6: 6 if vistas in ('corpo', 'lod1', 'lod2') else 3, 12: 4 if vistas[:4] == 'olha' else 6, 4: 2}.get(len(V), 6))
json.dump(relato, open(os.path.join(FOTOS, 'poses.json'), 'w'), indent=1); print('[prova]', json.dumps(relato))
