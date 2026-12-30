"""Tira de um .blend o que o visualizador mostra e grava na pasta <saida> malhas.bin (as malhas) e cru.json (o índice). Chamado por monta.py:
blender -b --factory-startup -P Tools/Visualizador/vis_exporta.py -- ficha.json saida"""
import base64, json, os, sys, zlib
import bpy, numpy as np
from mathutils import Vector
RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))).replace('\\', '/')
ficha, saida = sys.argv[sys.argv.index('--') + 1:]
FI = json.load(open(ficha, encoding='utf-8')); cam = lambda p: p.replace('JOGO', RAIZ + '/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned', 1) if p.startswith('JOGO') else p if ':' in p else RAIZ + '/' + p
lin = lambda c: np.array([v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 for v in c]); srgb = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055)
if FI.get('blend'): bpy.ops.wm.open_mainfile(filepath=cam(FI['blend']))
else: bpy.ops.wm.read_factory_settings(use_empty=True)
# Preserve rest transforms before detaching FBX meshes. Outfits share bone names.
bones = {}
def fbx_limits(path):
    # The FBX importer drops RotationMin/Max. Ignore inactive template defaults.
    from io_scene_fbx import parse_fbx
    root, _ = parse_fbx.parse(path)
    result = {}
    for group in root.elems:
        if group.id != b'Objects': continue
        for node in group.elems:
            if node.id != b'Model': continue
            props = {p.props[0]:p.props[4:] for block in node.elems if block.id == b'Properties70'
                     for p in block.elems if p.id == b'P' and len(p.props) > 4}
            if not props.get(b'RotationActive', [False])[0]: continue
            bounds = [[props[side][k] if side in props and props.get(side+axis, [False])[0] else None
                       for side in (b'RotationMin', b'RotationMax')] for k,axis in enumerate((b'X', b'Y', b'Z'))]
            name = node.props[1].split(b'\0')[0].decode('utf8', 'replace')
            result[name] = bounds
    return result

def collect_rig(objects, source=None):
    for obj in objects:
        if obj.type != 'ARMATURE': continue
        for b in obj.data.bones:
            if b.name in bones: continue
            bones[b.name] = dict(name=b.name, parent=b.parent.name if b.parent else None,
                head=list(obj.matrix_world @ b.head_local), tail=list(obj.matrix_world @ b.tail_local))
            pose = obj.pose.bones[b.name]
            bounds = (source or {}).get(b.name, [[None,None] for _ in range(3)])
            for c in pose.constraints:
                if c.type != 'LIMIT_ROTATION' or c.owner_space != 'LOCAL' or c.mute or not c.influence: continue
                for i,a in enumerate('xyz'):
                    if getattr(c,'use_limit_'+a):
                        bounds[i] = [float(np.degrees(getattr(c,s+'_'+a))) for s in ('min','max')]
            for i,locked in enumerate(pose.lock_rotation):
                if locked: bounds[i] = [0,0]
            if any(v is not None for pair in bounds for v in pair):
                basis = (obj.matrix_world @ b.matrix_local).to_quaternion().to_matrix()
                bones[b.name].update(limits=bounds, basis=[v for row in basis for v in row])
collect_rig(bpy.data.objects)
def assenta(o, m): o.data = o.data.copy(); o.data.transform(m); o.parent = None; o.modifiers.clear(); o.matrix_world.identity()
for t in FI.get('fbx', []):                                   # modelos do jogo, sem ficha: a pose de repouso, só o nível de perto
    antes = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=t['arq'], use_anim=False); novos = [o for o in bpy.data.objects if o not in antes]; fica = []; bpy.context.view_layer.update(); lugar = {o: o.matrix_world.copy() for o in novos}      # antes de soltar qualquer uma: uma peça pode pendurar-se em outra
    collect_rig(novos, fbx_limits(t['arq']))
    for o in novos:
        if o.type == 'MESH' and '_lod' not in o.name.lower() and (o.name.split('.')[0] in t['so'] if t.get('so') else not o.name.split('.')[0].endswith(tuple(FI.get('tira') or ['?']))): assenta(o, lugar[o]); fica.append(o)
    [bpy.data.objects.remove(o) for o in novos if o not in fica]
if 'pecas' not in FI:                                         # sem lista de peças: cada malha é uma parte
    from collections import OrderedDict
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from catalogo import parte
    g = OrderedDict()
    for o in sorted(bpy.data.objects, key=lambda o: o.name):
        if o.type != 'MESH' or o.hide_render: continue
        if FI.get('blend'): [m.__setattr__('show_viewport', m.show_render) for m in o.modifiers]; dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), depsgraph=dg); q = o.matrix_world.copy(); o.modifiers.clear(); o.parent = None; o.data = me; me.transform(q); o.matrix_world.identity()
        g.setdefault(parte(o.name, FI.get('arquivo', '')), []).append(o.name)
    FI['pecas'] = [dict(nome=n, objetos=l, fixo=n in ('Corpo', 'Rosto', 'Olhos') and len(g) > 1, apagada=any(a.split('.')[0] in FI.get('apaga', []) for a in l)) for n, l in g.items()]
MATS = {}
def do_blend(m):                                              # textura ou cor lisa do próprio material
    d = dict(nome=m.name if m else ''); b = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None) if m and m.use_nodes else None
    if b:
        e = b.inputs['Base Color']; n = e.links[0].from_node if e.links else None
        while n and n.type != 'TEX_IMAGE': n = next((i.links[0].from_node for i in n.inputs if i.links), None)
        if n and n.image:
            p = bpy.path.abspath(n.image.filepath)
            if not n.image.packed_file and not os.path.exists(p): return d     # o FBX lembra de um arquivo que não existe mais: monta.py acha a textura pelo nome
            if n.image.packed_file: p = saida + '/' + ''.join(c if c.isalnum() else '_' for c in n.image.name) + '.png'; n.image.filepath_raw = p; n.image.file_format = 'PNG'; n.image.save()
            d['tex'] = p
        elif not e.links: d['tinta'] = [float(v) for v in srgb(np.array(e.default_value[:3]))]
    return d
for t in FI.get('tambem', []):                                # peças que já moram no jogo: só lidas
    antes = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=cam(t['fbx'])); novos = [o for o in bpy.data.objects if o not in antes]; nomes = {o.name.split('.')[0]: o for o in novos}
    for n in t['so']:
        o = nomes[n]; bpy.context.view_layer.update(); o.data.transform(o.matrix_world); o.parent = None; o.modifiers.clear(); o.matrix_world.identity(); novos.remove(o); o.name = n
    for o in novos: bpy.data.objects.remove(o)
O = bpy.data.objects; FO = FI.get('formas'); arm = O[FO['armadura']] if FO else None
if arm: arm.data.pose_position = 'REST'
buf = bytearray(); MA = []
def poe(a):
    while len(buf) % 4: buf.append(0)
    i = len(buf); buf.extend(np.ascontiguousarray(a).tobytes()); return i
def loops(me, campo, d, tipo=np.float32): a = np.zeros(len(me.loops) * d, tipo); me.loops.foreach_get(campo, a); return a.reshape(-1, d) if d > 1 else a
def cor_cabelo(o, arq, linear=False):                                       # a conta do shader do cabelo (ZX_HAIR), por ponto
    T = arq if isinstance(arq, dict) else json.load(open(cam(arq), encoding='utf-8'))['cabelo_tintas']; at = o.data.color_attributes.active_color or o.data.color_attributes[0]; c = np.zeros(len(at.data) * 4, np.float32); at.data.foreach_get('color_srgb' if linear else 'color', c); c = c.reshape(-1, 4)
    if at.domain == 'CORNER': v = loops(o.data, 'vertex_index', 1, np.int32); q = np.zeros((len(o.data.vertices), 4), np.float32); q[v] = c; c = q
    # A Anahí foi exportada com colors_type=LINEAR. O importador padrão lê
    # sRGB, então color_srgb recupera os canais originais da pintura do FBX.
    if linear: return c
    ss = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
    k = np.clip(c[:, :1] * .7 + (c[:, 2:3] - .5) * .6, 0, 1); d = lin(T['base']) * (1 - k) + lin(T['ponta']) * k; q = c[:, 3:4] * T['mecha'][3]; d = d * (1 - q) + lin(T['mecha'][:3]) * q; q = ss(.14, .60, c[:, 1:2]); return srgb(lin(T['fundo']) * (1 - q) + d * q)
def cor_ponto(o, nome, V):                                    # "ponto" no material da ficha: a cor pintada na malha, por canto, no tom que se vê na tela
    A = o.data.color_attributes; at = A.get(nome) if isinstance(nome, str) else A.active_color or (A[0] if len(A) else None)
    if at is None: raise SystemExit('%s não tem a cor por ponto %r; tem %s' % (o.name, nome, [a.name for a in A]))
    c = np.zeros(len(at.data) * 4, np.float32); at.data.foreach_get('color_srgb', c); c = c.reshape(-1, 4)[:, :3]; return c if at.domain == 'CORNER' else c[V]
# ---- as expressões: onde cada ponto do rosto está a meio caminho e no fim (a pálpebra não anda em linha reta)
def coords(o):
    dg = bpy.context.evaluated_depsgraph_get(); m = o.evaluated_get(dg).to_mesh(); a = np.zeros(len(m.vertices) * 3, np.float32); m.vertices.foreach_get('co', a); o.evaluated_get(dg).to_mesh_clear(); return a.reshape(-1, 3)
EX = {}
if FO:
    ro = O[FO['rosto']]; ks = ro.data.shape_keys.key_blocks; rig = json.load(open(cam(FO['ossos']), encoding='utf-8')); MV = {f['forma']: f for f in rig['rostoFormas']}; caras = [n for p in FI['pecas'] for n in p['objetos'] if O[n].find_armature() == arm and (n == FO['rosto'] or 'Olhos' in n)]
    def poe_cara(receita, t):
        W = {}
        for k, v in receita.items(): W.update({k + s: v * t for s in ('Left', 'Right')} if k + 'Left' in ks else {k: v * t})
        for s in ('Left', 'Right'):
            b = W.get('eyeBlink' + s, 0)
            if b and 'eyeBlinkHalf' + s in ks: W['eyeBlinkHalf' + s] = 4 * b * (1 - b)
        for k in ks[1:]: k.value = W.get(k.name, 0)
        S = {}
        for k, v in W.items():
            for j, q in zip(MV[k]['osso'], MV[k]['v']) if k in MV else (): n = rig['rostoOssos'][j]; S[n] = S.get(n, 0) + v * np.array([-q['x'], -q['z'], q['y']])
        for b in arm.pose.bones: b.location = (arm.data.bones[b.name].matrix_local.to_3x3().inverted() @ Vector(S[b.name].tolist())) if b.name in S else (0, 0, 0)
        bpy.context.view_layer.update(); return {n: coords(O[n]) for n in caras}
    arm.data.pose_position = 'POSE'; zero = poe_cara({}, 0)
    for nome, rc in FI['expressoes'].items(): EX[nome] = [{n: c - zero[n] for n, c in poe_cara(rc, t).items()} for t in (.5, 1)]
    poe_cara({}, 0); arm.data.pose_position = 'REST'
# ---- a pele que some debaixo da roupa, como no jogo
MASC = {}; MK = FI.get('mascaras')
for j in FI.get('jsons', []):                                 # roupas do jogo: a máscara de cada peça vem no json do conjunto
    for p in json.load(open(j, encoding='utf-8')).get('pecas', []):
        for q in FI['pecas']:
            if p.get('mascara') and p['malha'] in q['objetos']: MK = MK or dict(corpo=[o for w in FI['pecas'] for o in w['objetos'] if o.endswith('_Corpo')][0]); q['esconde'] = p['id']; L = p['mascara_lado']; MASC[p['id']] = np.unpackbits(np.frombuffer(zlib.decompress(base64.b64decode(p['mascara'])), np.uint8), bitorder='little')[:L * L].reshape(L, L)
if MK and 'json' in MK:
    for p in json.load(open(cam(MK['json']), encoding='utf-8'))['pecas']:
        if p.get('mascara'): L = p['mascara_lado']; MASC[p['id']] = np.unpackbits(np.frombuffer(zlib.decompress(base64.b64decode(p['mascara'])), np.uint8), bitorder='little')[:L * L].reshape(L, L)
indices = {name:i for i,name in enumerate(bones)}
def skin(o):
    groups = {g.index:indices[g.name] for g in o.vertex_groups if g.name in indices}
    if not groups: return None
    rows = [[(groups[g.group], g.weight) for g in v.groups if g.group in groups and g.weight > 0.00001] for v in o.data.vertices]
    count = max(map(len, rows), default=0)
    if not count: return None
    weights = np.zeros((len(rows), count, 2), np.uint16)
    for i,row in enumerate(rows):
        total = sum(w for _,w in row)
        for j,(bone,w) in enumerate(row):
            weights[i,j] = bone,round(65535*w/total)
    return weights
tri_total = 0
for pc in FI['pecas']:
    for nome in pc['objetos']:
        o = O[nome]; me = o.data; me.calc_normals_split(); me.calc_loop_triangles(); nt = len(me.loop_triangles); T = np.zeros(nt * 3, np.int32); me.loop_triangles.foreach_get('loops', T); T = T.reshape(-1, 3); mt = np.zeros(nt, np.int32); me.loop_triangles.foreach_get('material_index', mt); tri_total += nt
        V = loops(me, 'vertex_index', 1, np.int32); N = loops(me, 'normal', 3); X = np.zeros(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', X); X = X.reshape(-1, 3)
        if me.shape_keys: me.shape_keys.key_blocks[0].data.foreach_get('co', q := np.zeros(len(X) * 3, np.float32)); X = q.reshape(-1, 3)
        uv = np.zeros(len(me.loops) * 2, np.float32); me.uv_layers and me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
        mx = None
        if nome in FI.get('mexe', {}).values(): mx = np.zeros(len(me.loops) * 2, np.float32); me.uv_layers['UV3'].data.foreach_get('uv', mx); mx = mx.reshape(-1, 2)
        weights = skin(o)
        oc = [''] * nt
        if MK and nome == MK['corpo']:
            um = np.zeros(len(me.loops) * 2, np.float32); me.uv_layers[MK.get('uv', me.uv_layers[0].name)].data.foreach_get('uv', um); um = um.reshape(-1, 2); s = []
            for q in FI['pecas']:
                if q.get('esconde'): m = MASC[q['esconde']]; L = len(m); c = np.clip((um * L).astype(int), 0, L - 1); s.append((q['nome'], (m[c[:, 1], c[:, 0]] > 0)[T].all(1)))
            oc = np.array(['']*nt, object)
            for n, k in s: oc[k] = np.array([a + ('|' if a else '') + n for a in oc[k]], object)
        elif pc.get('sob'): oc = [pc['sob'][nome]] * nt
        oc = np.array(oc, object)
        for mi in np.unique(mt):
            mt_ = me.materials[mi] if len(me.materials) > mi else None; mat = mt_.name.split('.')[0] if mt_ else ''
            if mat not in FI.get('materiais', {}): mat = '%s/%d/%s' % (nome, mi, mat); MATS[mat] = do_blend(mt_)
            for oq in sorted(set(oc[mt == mi])):
                f = T[(mt == mi) & (oc == oq)]; l = np.unique(f); ch = np.hstack([V[l][:, None], np.round(N[l] * 400), np.round(uv[l] * 8192)] + ([] if mx is None else [np.round(mx[l] * 4096)]) + ([np.round(cor_ponto(o, FI['materiais'][mat]['ponto'], V)[l] * 255) @ np.array([[1.], [256.], [65536.]])] if FI.get('materiais', {}).get(mat, {}).get('ponto') else [])).astype(np.int64).astype(np.uint64); ch = (ch * (np.array([0x9E3779B97F4A7C15, 0xC2B2AE3D27D4EB4F, 0x165667B19E3779F9, 0x27D4EB2F165667C5, 0x85EBCA77C2B2AE63, 0xFF51AFD7ED558CCD, 0xC4CEB9FE1A85EC53, 0xD6E8FEB86659FD93, 0xA0761D6478BD642F], np.uint64)[:ch.shape[1]])).sum(1); _, pr, iv = np.unique(ch, return_index=True, return_inverse=True); iv = iv.ravel(); novo = np.zeros(len(me.loops), np.int64); novo[l] = iv; l = l[pr]; f = novo[f]; v = V[l]
                P = X[v]; lo = P.min(0); ex = max(float((P.max(0) - lo).max()), 1e-6); m = dict(peca=pc['nome'], objeto=nome, material=mat, oculta=oq.split('|') if oq else [], n=len(l), t=len(f) * 3, lo=[float(a) for a in lo], ex=ex)
                m['p'] = poe(np.hstack([np.round((P - lo) / ex * 65535), np.zeros((len(P), 1))]).astype(np.uint16)); m['nr'] = poe(np.hstack([np.round(N[l] * 32767), np.zeros((len(P), 1))]).astype(np.int16)); m['uv'] = poe(uv[l].astype(np.float32)); m['i'] = poe(f.astype(np.uint32))
                if weights is not None:
                    m['skin'] = poe(weights[v]); m['stride'] = weights.shape[1]
                if mx is not None: m['mx'] = poe(mx[l].astype(np.float32)); m['mexe'] = [k for k, q in FI['mexe'].items() if q == nome][0]
                ca = FI.get('materiais', {}).get(mat, {}).get('cabelo') or FI.get('cabelos', {}).get(nome)
                if nome.startswith('Anahi_') and 'Cabelo' in nome and len(o.data.color_attributes):
                    ink = cor_cabelo(o, ca or {}, linear=True)[v]
                    if nome.startswith('Anahi_So'): m['solto'] = True
                    m['ink'] = poe(np.round(np.clip(ink, 0, 1) * 255).astype(np.uint8))
                if ca: c = cor_cabelo(o, ca)[v]; m['cor'] = poe(np.hstack([np.round(np.clip(c, 0, 1) * 255), np.full((len(P), 1), 255)]).astype(np.uint8))
                po = FI.get('materiais', {}).get(mat, {}).get('ponto')
                if po: c = cor_ponto(o, po, V)[l]; m['cor'] = poe(np.hstack([np.round(np.clip(c, 0, 1) * 255), np.full((len(P), 1), 255)]).astype(np.uint8))
                fo = {}
                for n, (a, b) in EX.items():
                    if nome in b and np.abs(b[nome][v]).max() > 2e-5: fo[n] = [poe(np.round(d[nome][v] * 2e5).clip(-32767, 32767).astype(np.int16)) for d in (a, b)]
                if fo: m['formas'] = fo
                MA.append(m)
open(saida + '/malhas.bin', 'wb').write(bytes(buf)); json.dump(dict(bones=list(bones.values()), malhas=MA, tri=tri_total, mats=MATS, pecas=[dict(nome=p['nome'], fixo=bool(p.get('fixo')), apagada=bool(p.get('apagada')), objetos=p['objetos']) for p in FI['pecas']]), open(saida + '/cru.json', 'w', encoding='utf-8'), ensure_ascii=False)
print('[vis] %d malhas, %d triângulos, %.1f MB' % (len(MA), tri_total, len(buf) / 1e6))
