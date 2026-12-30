"""O retrato de um dos cinco, como o jogo o desenha, sem abrir o jogo.
blender -b -P retrato.py -- <pasta com nome.blend, nome_cor.png e nome_rosto.json> nome saida.jpg [folha]      depois: python retrato.py junta saida.jpg
folha: 'volta' (padrão: luz do jogo e barro em seis Ã¢ngulos), 'expressao' (repouso, humores, fala, piscada, olhar), 'perto' (frente, 3/4 e perfil grandes) ou um arquivo json
com [{leg, dir:[giro, subida], barro, sol, formas:{}, lids:[cima, baixo], look:[x, y], larg, alvo:[u, y, v] em m a partir do meio dos olhos}, ...]."""
import json, math, os, shutil, sys, tempfile
if sys.argv[1:2] == ['junta']:
    from PIL import Image, ImageDraw, ImageFont
    LETRA = ImageFont.truetype('arial.ttf', 15)
    J = json.load(open(sys.argv[2] + '.json', encoding='utf-8')); I = [Image.open(f).convert('RGB') for f in J['F']]; w = I[0].width; n = J['n']; S = Image.new('RGB', (n * w, (len(I) + n - 1) // n * w), (40, 40, 40))
    for i, (a, l) in enumerate(zip(I, J['leg'])): ImageDraw.Draw(a).text((8, 6), l, font=LETRA, fill=(255, 255, 255), stroke_width=1, stroke_fill=(0, 0, 0)); S.paste(a, (i % n * w, i // n * w))
    S.save(sys.argv[2], quality=93); [os.remove(f) for f in J['F'] + [sys.argv[2] + '.json']]; print(sys.argv[2], S.size); sys.exit()
import bpy, numpy as np
from mathutils import Vector
AQUI = os.path.dirname(os.path.abspath(__file__)); pasta, nome, out, *ex = sys.argv[sys.argv.index('--') + 1:]; folha = ex[0] if ex else 'volta'
ALEGRE = dict(matinta=.05, justino=.35, carmem=.55, jorge=-.35, cosme=.95, boiadeiro=.40, tiao=.45, raimundo=.10); C = json.load(open(os.path.join(pasta, nome + '_rosto.json')))
bpy.ops.wm.open_mainfile(filepath=os.path.join(pasta, nome + '.blend')); sc = bpy.context.scene; o0 = bpy.data.objects[nome]
for o in bpy.data.objects: o.hide_render = True
me = o0.data; K = me.shape_keys.key_blocks; nv = len(me.vertices); co = lambda k: (lambda a: (k.data.foreach_get('co', a), a.reshape(-1, 3))[1])(np.zeros(nv * 3)); B = co(K['base']); D = {k.name: co(k) - B for k in K}
for k in K: k.value = 0
me.calc_normals_split(); n0 = np.zeros(len(me.loops) * 3); me.loops.foreach_get('normal', n0); n0 = n0.reshape(-1, 3); vi = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', vi); F = vi.reshape(-1, 3)
def vn(P):
    f = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); n = np.zeros_like(P); [np.add.at(n, F[:, i], f) for i in range(3)]; return n / (np.linalg.norm(n, axis=1)[:, None] + 1e-15)
# o meio dos olhos
uv2 = np.zeros(len(vi) * 2); me.uv_layers['rosto'].data.foreach_get('uv', uv2); uv2 = uv2.reshape(-1, 2); r = np.where(np.abs(uv2[:, 1]) < 5)[0]; meio = float(np.median(B[vi[r], 0] - uv2[r, 0] * .1)); oz = float(np.median(B[vi[r], 2] - uv2[r, 1] * .1)); q = r[np.hypot(*(uv2[r] - 0).T) < .2]; oy = float(B[vi[q], 1].min())
# só a cabeça e os ombros vão para a foto: duas malhas (corpo e traço) que mudam de lugar a cada vista
fica = np.where(B[F][:, :, 2].min(1) > oz - .34)[0]; usa, novo = np.unique(F[fica], return_inverse=True); novo = novo.reshape(-1, 3); lo = (fica[:, None] * 3 + np.arange(3)).ravel(); UVS = {}
for l in me.uv_layers: a = np.zeros(len(vi) * 2, np.float32); l.data.foreach_get('uv', a); UVS[l.name] = a.reshape(-1, 2)[lo]
def cabeca(nm, m):
    x = bpy.data.meshes.new(nm); x.from_pydata(B[usa].tolist(), [], novo.tolist())
    for k, a in UVS.items(): x.uv_layers.new(name=k).data.foreach_set('uv', a.ravel())
    x.materials.append(m); x.attributes.new('n0', 'FLOAT_VECTOR', 'CORNER').data.foreach_set('vector', n0[lo].astype(np.float32).ravel()); x.attributes.new('n1', 'FLOAT_VECTOR', 'CORNER'); q = bpy.data.objects.new(nm, x); sc.collection.objects.link(q); return q
sc.render.engine = 'CYCLES'; sc.render.use_persistent_data = True; sc.cycles.device = 'CPU'; sc.cycles.shading_system = True; sc.cycles.samples = 6; sc.cycles.use_denoising = False; sc.cycles.max_bounces = 0; sc.cycles.transparent_max_bounces = 40; sc.view_settings.view_transform = 'Standard'; sc.render.threads_mode = 'FIXED'; sc.render.threads = 4
sc.world = bpy.data.worlds.new('w'); sc.world.use_nodes = True; sc.world.node_tree.nodes['Background'].inputs[0].default_value = (.34, .42, .50, 1)
im = bpy.data.images.load(os.path.join(pasta, nome + '_so_cor.png'))        # sem o alfa, que no jogo marca pálpebra e cílio e aqui escureceria a pele
def material(nm):
    m = bpy.data.materials.new(nm); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N, L = nt.nodes.new, nt.links.new; s = N('ShaderNodeScript'); s.mode = 'EXTERNAL'; s.filepath = shutil.copy(os.path.join(AQUI, 'morador.osl'), tempfile.mkdtemp()); s.update(); L(s.outputs[0], N('ShaderNodeOutputMaterial').inputs[0]); te = N('ShaderNodeTexImage'); te.image = im; L(te.outputs[0], s.inputs['tex'])
    for a, d in ((me.uv_layers[0].name, te.inputs[0]), ('rosto', s.inputs['rosto']), ('boca', s.inputs['boca'])): u = N('ShaderNodeUVMap'); u.uv_map = a; L(u.outputs[0], d)
    for a in ('n0', 'n1'): t = N('ShaderNodeAttribute'); t.attribute_name = a; L(t.outputs['Vector'], s.inputs[a])
    p = lambda k, v: setattr(s.inputs[k], 'default_value', v); sh = C.get('shape', [.10, .60, .80, .92, 0]); v3 = lambda v: (*v, 0, 0, 0)[:3]
    for k, v in dict(jorge=int(nome == 'jorge'), EyeL=v3(C['eyeL']), EyeR=v3(C['eyeR']), EyeSize=v3(C['eyeSize']), Iris=v3(C['iris']), IrisR=C['irisRadius'], Lid=v3(C['lid']), Lash=(C['lash'][0], min(max((C['lash'][1] - .10) / .24, 0), 1), 0), Shape=v3(sh[:3]), Shape2=(sh[4], C.get('lower', 1.), sh[3]), Gap=v3(C['gap']), Asa=(C.get('wing', 0.), 0, 1 - C.get('lamp', 1.)), Branco=v3(C.get('ball', (.96, .945, .93)))).items(): p(k, v)
    return m, s
mat, S = material('t'); tinta, S9 = material('traco'); corpo_, traco_ = cabeca('t', mat), cabeca('l', tinta); S9.inputs['modo'].default_value = 9
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; T = dict(perto=900).get(folha, 460); sc.render.resolution_x = sc.render.resolution_y = T; sc.render.resolution_percentage = 100; sc.render.image_settings.file_format = 'PNG'
esculpido = max(0, C.get('smile', 0)); ser = C.get('serene', 0); alto = min(max(esculpido + 4.5, 5), 13); repouso = .30 * esculpido + .8 + 1.8 * ALEGRE[nome] + 1.4 * ser
def pose(canto=0, aberta=0, bico=0, te=0, td=0, franze=0, aflige=0, **k):
    """As mesmas contas de VillagerFace.Shape."""
    h = repouso + (alto - repouso) * canto if canto >= 0 else repouso + (-2.5 - repouso) * -canto; d = h - esculpido; return {'fala': aberta, 'sorriso': min(max(0, d) / 5.2, 1), 'aflige': aflige if 'aflige' in D else 0, 'triste': min(max(0, -d) / (4.2 + .62 * esculpido), 1), 'bico': bico, 'testaE': min(te + .45 * ser, 1), 'testaD': min(td + .45 * ser, 1), 'franze': max(franze * (1 - .4 * ser) - .9 * ser, -1), **k}
L1, L2, L3 = (.35, -.80, .50), (.85, -.35, .40), (-.7, .35, .6); R0 = pose()
if folha == 'volta': V = [dict(leg='luz %d' % g, dir=(g, 0)) for g in (0, -35, 35, -65, 90, 0)] + [dict(leg='barro %d' % g, dir=(g, 0), barro=1, sol=(.75, -.45, .5)) for g in (0, -35, 35, -65, 90, 0)]; V[5].update(leg='de cima, luz de lado', dir=(-20, 18), sol=L2); V[11].update(leg='barro de baixo', dir=(-20, -18)); n = 6
elif folha == 'perto': V = [dict(leg='frente', dir=(0, 0)), dict(leg='3/4', dir=(-35, 0)), dict(leg='perfil', dir=(90, 0))]; n = 3
elif folha == 'expressao':
    V = [dict(leg='repouso', formas=R0), dict(leg='simpatia', formas=pose(.42, te=.16, td=.16), lids=(.06, .10)), dict(leg='alegria', formas=pose(.88, .24, te=.42, td=.42), lids=(.05, .34)), dict(leg='riso', formas=pose(1, .45, te=.55, td=.55), lids=(.05, .97 if ALEGRE[nome] > .7 else .93)), dict(leg='tristeza', formas=pose(-.85, te=.42, td=.42, franze=0 if 'aflige' in D else .45, aflige=.8), lids=(.20 if 'aflige' in D else .30, 0), inclina=-1), dict(leg='preocupação', formas=pose(-.4, te=.25, td=.25, aflige=1) if 'aflige' in D else pose(-.4, te=.52, td=.52, franze=.7), lids=(.13, 0), inclina=-1),
         dict(leg='medo', formas=pose(-.55, .26, te=.8, td=.8, aflige=.8) if 'aflige' in D else pose(-.55, .26, te=1, td=1, franze=.45), lids=(-.45, 0)), dict(leg='surpresa', formas=pose(0, .42, .60, .95, .95), lids=(-.85, 0)), dict(leg='pensa', formas=pose(-.12, bico=.28, te=.75, td=.05, franze=.2), lids=(.12, 0), look=(-.05, .02)), dict(leg='severo', formas=pose(-.35, bico=.1, franze=1), lids=(.24, .10), inclina=1), dict(leg='fala a', formas=pose(0, .8)), dict(leg='fala o', formas=pose(-.25, .5, .7)),
         dict(leg='pisca no meio', formas=R0, lids=(.5, 0)), dict(leg='pisca', formas=R0, lids=(1, 0)), dict(leg='olha à esquerda', formas=R0, look=(.07, 0)), dict(leg='olha para baixo', formas=R0, look=(0, -.035), lids=(.15, 0)), dict(leg='alegria 3/4', formas=pose(.88, .24, te=.42, td=.42), lids=(.05, .24), dir=(-42, 0)), dict(leg='fala 3/4', formas=pose(0, .8), dir=(42, 0))]; n = 6
else: V = json.load(open(folha, encoding='utf-8')); n = min(6, len(V))
fat, de = map(int, os.environ.get('FATIA', '0/1').split('/'))        # várias fatias ao mesmo tempo: cada processo tira uma parte das fotos
for i, v in enumerate(V):
    if i % de != fat: continue
    P = B.copy(); f_ = v.get('formas', R0)
    for k, w in f_.items():
        if k in D: P = P + D[k] * w
    N1 = vn(P)
    a, e = map(math.radians, v.get('dir', (0, 0))); d = Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))); al = Vector((meio, oy, oz)) + Vector(v.get('alvo', (0, .045, -.022))); cam.data.type = 'PERSP'; dist = v.get('dist', 1.35); cam.data.angle = 2 * math.atan(v.get('larg', .30) / 2 / dist); cam.location = al + d * dist; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.data.clip_start = .05
    olho_ = np.array(cam.location); fundo = lambda X: (X - olho_) / np.linalg.norm(X - olho_, axis=1)[:, None]        # o traço recua 4 mm, como no jogo
    for q, inc in ((corpo_, 0), (traco_, 1)):
        x = q.data; x.vertices.foreach_set('co', (P + N1 * (.00075 * v.get('larg', .30) / .30 * inc) + fundo(P) * .004 * inc)[usa].astype(np.float32).ravel()); x.attributes['n1'].data.foreach_set('vector', N1[vi][lo].astype(np.float32).ravel()); x.update()
    traco_.hide_render = bool(v.get('barro'))
    for s, md in ((S, int(bool(v.get('barro')))), (S9, 9)):
        s.inputs['modo'].default_value = md; s.inputs['sol'].default_value = v.get('sol', L1); s.inputs['Lids'].default_value = (*v.get('lids', (.05, 0)), 0); s.inputs['Look'].default_value = (*v.get('look', (0, 0)), 0); s.inputs['Asa'].default_value = (C.get('wing', 0.), v.get('inclina', 0.), 1 - C.get('lamp', 1.)); s.inputs['Bico'].default_value = f_.get('bico', 0); s.inputs['Mouth'].default_value = (C['mouth'][0], C['mouth'][1], C['open'] * f_.get('fala', 0))
    f = out[:-4] + '.%d.png' % i; sc.render.filepath = f; bpy.ops.render.render(write_still=True)
if fat == 0: json.dump(dict(F=[out[:-4] + '.%d.png' % i for i in range(len(V))], n=n, leg=[v.get('leg', '') for v in V]), open(out + '.json', 'w', encoding='utf-8'))
