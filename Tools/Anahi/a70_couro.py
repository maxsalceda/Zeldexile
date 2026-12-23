"""a70: leva o couro de vaqueiro, as luvas e as botas do Kaya para o corpo dela, pelo mesmo campo da roupa básica.
  blender -b --factory-startup -P a70_couro.py -- faz <peça> [peça...]   (gibao perneira correia chapeu; extremos:<malha>)   -> Builds/anahi/couro/<peça>.npz
  blender -b --factory-startup -P a70_couro.py -- exporta [pasta]         -> anahi_vaqueiro.fbx/.json e anahi_extremos.fbx/.json
A máscara e as zonas cobertas são as do Kaya: a pele dela tem a mesma malha e a mesma UV."""
import sys, os, json, time, shutil; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, kaya_util as U, an_campo as C, bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
t0 = time.time(); ARG = sys.argv[sys.argv.index('--') + 1:]; SAI = A.OUT + '/couro'; os.makedirs(SAI, exist_ok=True); SK = A.OUT + '/seguranca-kaya/skinned'; VQ = A.KAYA + '/vaqueiro'
unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)
def junta(nome):
    z = np.load('%s/%s.npz' % (VQ, nome)); P = json.loads(str(z['partes'])); r = {k: [] for k in ('X', 'F', 'UV', 'W', 'N', 'cor', 'mat')}; ini = 0; formas = sorted({f for p in P for f in p['formas']}); D = {f: [] for f in formas}; Dn = {f: [] for f in formas}
    for i, p in enumerate(P):
        X = z['%d|X' % i]; r['X'].append(X); r['F'].append(z['%d|F' % i] + ini); ini += len(X); r['mat'].append(np.full(len(r['F'][-1]), p['mat'])); [r[k].append(z['%d|%s' % (i, k)]) for k in ('UV', 'W', 'N', 'cor')]
        for f in formas: tem = f in p['formas']; D[f].append(z['%d|D|%s' % (i, f)] if tem else np.zeros_like(X)); Dn[f].append(z['%d|Dn|%s' % (i, f)] if tem else np.zeros_like(X))
    r = {k: np.concatenate(v) for k, v in r.items()}; r.update({'D|' + f: np.concatenate(v) for f, v in D.items()}); r.update({'Dn|' + f: np.concatenate(v) for f, v in Dn.items()}); return r
def do_fbx(arq):
    antes = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=arq, colors_type='LINEAR'); return {o.name: o for o in bpy.data.objects if o not in antes and o.type == 'MESH'}
def le_objeto(o, ossos):
    me = o.data; M = np.array(o.matrix_world); X = U.co(o) @ M[:3, :3].T + M[:3, 3]; nl = len(me.loops); lv = np.zeros(nl, int); me.loops.foreach_get('vertex_index', lv); assert nl == 3 * len(me.polygons); F = lv.reshape(-1, 3); uv = np.zeros(nl * 2); me.uv_layers[0].data.foreach_get('uv', uv); me.calc_normals_split(); q = np.zeros(nl * 3); me.loops.foreach_get('normal', q); N = np.zeros_like(X); N[lv] = q.reshape(-1, 3) @ np.linalg.inv(M[:3, :3]); cor = np.ones((len(X), 4)); ca = me.color_attributes[0]
    c = np.zeros((nl if ca.domain == 'CORNER' else len(X)) * 4); ca.data.foreach_get('color', c); c = c.reshape(-1, 4); cor[lv if ca.domain == 'CORNER' else np.arange(len(X))] = c; W0, g = U.matriz_pesos(o); W = np.zeros((len(X), len(ossos))); io = {b: i for i, b in enumerate(ossos)}
    for j, b in enumerate(g): W[:, io[b]] = W0[:, j]
    return dict(X=X, F=F, UVL=uv.reshape(-1, 2), W=W, N=unit(N), cor=cor, mat=np.zeros(len(F), int))
def malha_normal(X, F): N = np.zeros_like(X); f = np.cross(X[F[:, 1]] - X[F[:, 0]], X[F[:, 2]] - X[F[:, 0]]); [np.add.at(N, F[:, j], f) for j in range(3)]; return unit(N)
def gira(N, a, b):
    """a menor volta que leva a em b, aplicada em N"""
    v = np.cross(a, b); c = np.clip((a * b).sum(1), -.98, 1)[:, None]; return unit(N * c + np.cross(v, N) + v * ((v * N).sum(1)[:, None] / (1 + c)))
def faz(nomes):
    bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a53.blend'); O = bpy.data.objects; XR, FR = U.co(O['Anahi_Rosto'])[:9128], U.tris(O['Anahi_Rosto'])[0]; FR = FR[(FR < len(np.load(A.OUT + '/a30.npz')['X'])).all(1)]; Xc, Fc = U.co(O['Anahi_Corpo']), U.tris(O['Anahi_Corpo'])[0]; Xh, Fh = U.co(O['Anahi_Cabelo']), U.tris(O['Anahi_Cabelo'])[0]
    BA = BVHTree.FromPolygons(np.vstack([Xc, XR]).tolist(), np.vstack([Fc, FR + len(Xc)]).tolist()); BR = BVHTree.FromPolygons(XR.tolist(), FR.tolist())
    bpy.ops.wm.open_mainfile(filepath=A.KAYA + '/k53.blend'); O = bpy.data.objects; k = O['Kaya_Corpo']; campo = C.Campo(A.OUT, A.KAYA); WK, gk = U.matriz_pesos(k); famK = campo.familias(WK.astype(float), list(gk)); ossos = [b.name for b in O['Kaya'].data.bones]; BK = U.bvh_de(k, campo.XK)[0]
    fbx = do_fbx(SK + '/kaya_extremos.fbx') if any(n.startswith('extremos:') for n in nomes) else {}
    def lado(b, P):
        r = np.empty(len(P)); N = np.empty_like(P)
        for i, p in enumerate(P): loc, nn, _, d = b.find_nearest(Vector(p)); v = Vector(p) - loc; r[i] = d if v.dot(nn) >= 0 else -d; N[i] = nn
        return r, N
    for nome in nomes:
        r = le_objeto(fbx[nome[9:]], ossos) if nome.startswith('extremos:') else junta(nome); X = r['X'].astype(float); W = r['W'].astype(float); F = r['F']; curto = nome.replace('extremos:', '')
        if curto.endswith('Par'):     # o par parado do ícone: só o tamanho
            e = C.MAO if 'Luvas' in curto else C.PE; r['X'] = X * e; np.savez(SAI + '/%s.npz' % curto, **r); print('[a70] %s: par' % curto); continue
        _, pr, ju = np.unique(np.round(X / 1e-5).astype(np.int64), axis=0, return_index=True, return_inverse=True); ju = ju.ravel(); P, w = X[pr], W[pr]; Fu = ju[F]; Fu = Fu[(Fu[:, 0] != Fu[:, 1]) & (Fu[:, 1] != Fu[:, 2]) & (Fu[:, 0] != Fu[:, 2])]; n = len(P); fam = campo.familias(w, ossos); mao = 'Luvas' in nome; bota = 'Botas' in nome
        if nome == 'chapeu':
            Y = C.tronco(P)
        else:
            larg = .018 if mao else .022 if bota else .034; Y = campo.ossos(P, fam, w if mao else None, ossos if mao else None); D = campo.pele(P, fam, famK, larg, 30 if mao else 40 if bota else 60)
            if bota: D *= np.clip((P[:, 2] - .012) / .03, 0, 1)[:, None]        # a sola continua plana
            Y += D
        E = np.unique(np.sort(np.concatenate([Fu[:, [0, 1]], Fu[:, [1, 2]], Fu[:, [2, 0]]]), 1), axis=0); gr = np.maximum(np.bincount(E.ravel(), minlength=n), 1)[:, None]; viz = lambda V: np.stack([np.bincount(E[:, 0], V[E[:, 1], a], n) + np.bincount(E[:, 1], V[E[:, 0], a], n) for a in range(3)], 1) / gr
        if nome != 'chapeu':
            dK, _ = lado(BK, P); alvo = np.minimum(dK * .88, .011); olha = (dK > .0008) & (dK < .05) & ((P[:, 2] > .03) | ~np.array([bota] * n)); pior = 0
            for v in range(14):
                d, N = lado(BA, Y); falta = np.clip(alvo - d, 0, .02) * olha; antes = int((falta > 2e-4).sum()) if v == 0 else antes
                if falta.max() < 2e-4: break
                emp = N * falta[:, None]; esp = emp.copy()
                for _ in range(8 if v < 9 else 1): m = viz(esp); esp = np.where(np.linalg.norm(m, axis=1)[:, None] > np.linalg.norm(esp, axis=1)[:, None], m, esp) * .97
                Y += np.where(falta[:, None] > 1e-5, emp, esp * .85)
            print('[a70] %s: %d pontos, %d perto demais da pele, sobra %.2f mm (%.0f s)' % (curto, n, antes, 1000 * falta.max(), time.time() - t0), flush=True)
        extra = {}
        if nome == 'chapeu':
            # tamanho: a copa folga 9 mm do crânio dela; a altura fica a do campo
            eixo = np.array([0., -.008]); hat = BVHTree.FromPolygons(Y.tolist(), Fu.tolist()); z0 = 1.585; raz = []
            for a in np.linspace(0, 2 * np.pi, 48, endpoint=False):
                d = Vector((np.sin(a), np.cos(a), 0)); o_ = Vector((eixo[0], eixo[1], z0 + .025)); h, s = hat.ray_cast(o_, d), BR.ray_cast(o_, d)
                if h[0] and s[0]: raz.append((s[3] + .0105) / h[3])
            e = float(np.quantile(raz, .85)); print('[a70] chapéu: escala %.3f (razões %.3f a %.3f)' % (e, min(raz), max(raz))); e = np.clip(e, .98, 1.12); Y[:, :2] = eixo + (Y[:, :2] - eixo) * e
            hat = BVHTree.FromPolygons(Y.tolist(), Fu.tolist()); cen = np.array([0, -.008, 1.560]); v = Xh - cen; rr = np.linalg.norm(v, axis=1); u = v / rr[:, None]; nr = rr.copy(); q = 0
            for i in np.nonzero(Xh[:, 2] > 1.545)[0]:
                h = hat.ray_cast(Vector(cen), Vector(u[i]), .30); s = BR.ray_cast(Vector(cen), Vector(u[i]), .30)
                if h[0] is None or h[3] > rr[i] + .005: continue
                nr[i] = max(h[3] - .0055, (s[3] if s[0] else 0) + .0012); q += 1
            dl = (np.minimum(nr, rr) - rr)[:, None] * u; Eh = np.unique(np.sort(np.concatenate([Fh[:, [0, 1]], Fh[:, [1, 2]], Fh[:, [2, 0]]]), 1), axis=0); m = len(Xh); gh = np.maximum(np.bincount(Eh.ravel(), minlength=m), 1)[:, None]; mex = np.linalg.norm(dl, axis=1) > 1e-6
            for _ in range(10): md = np.stack([np.bincount(Eh[:, 0], dl[Eh[:, 1], a], m) + np.bincount(Eh[:, 1], dl[Eh[:, 0], a], m) for a in range(3)], 1) / gh; dl = np.where(mex[:, None], dl, md)
            print('[a70] cabelo sob o chapéu: %d pontos recolhidos, até %.1f mm' % (q, 1000 * np.linalg.norm(dl, axis=1).max())); np.savez(SAI + '/cabelo.npz', X=Xh + dl)
            # o barbicacho acompanha o rosto dela
            baixo = P[:, 2] < 1.60; dK, _ = lado(BK, P[baixo]); ib = np.nonzero(baixo)[0]
            for v in range(10):
                d, N = lado(BR, Y[ib]); falta = np.clip(np.minimum(np.maximum(dK, .001), .006) - d, 0, .03) * (dK < .02); Y[ib] += N * falta[:, None]; s = Y + 0
                if falta.max() < 3e-4: break
        nv, nn_ = malha_normal(P, Fu), malha_normal(Y, Fu); r['N'] = gira(unit(r['N'].astype(float)), nv[ju], nn_[ju]); r['X'] = Y[ju]
        for f in [a[2:] for a in r if a.startswith('D|')]: r['D|' + f] = campo.ossos(X + r['D|' + f], campo.familias(W, ossos)) - campo.ossos(X, campo.familias(W, ossos))
        np.savez(SAI + '/%s.npz' % curto, ossos=np.array(ossos), **r)
    print('[a70] feito (%.0f s)' % (time.time() - t0))
def exporta(JOGO):
    import io_scene_fbx.export_fbx_bin as EX
    formas_, vetor_ = EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array
    for conj in ('vaqueiro', 'extremos'):
        EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array = formas_, vetor_; bpy.ops.wm.open_mainfile(filepath=A.OUT + '/a53.blend'); O = bpy.data.objects; arm = O['Anahi']; normais = {}; saem = []; js = json.load(open('%s/kaya_%s.json' % (SK, conj), encoding='utf-8')); COR = O['Anahi_Corpo'].data.color_attributes[0].name
        def objeto(malha, arq, mats, pele=True):
            z = np.load('%s/%s.npz' % (SAI, arq)); X, F = z['X'], z['F']; me = bpy.data.meshes.new(malha); me.from_pydata(X.tolist(), [], F.tolist()); o = bpy.data.objects.new(malha, me); bpy.context.scene.collection.objects.link(o); me.uv_layers.new(name='UVMap').data.foreach_set('uv', (z['UVL'] if 'UVL' in z else (z['UV'][F] if len(z['UV']) == len(X) else z['UV'])).astype(np.float32).ravel())
            q = np.bincount(z['mat'], minlength=len(mats)); assert len(q) == len(mats) and (np.diff(q) < 0).all(); [me.materials.append(bpy.data.materials.new(m + malha)) for m in mats]; me.polygons.foreach_set('material_index', z['mat'].astype(np.int32)); me.polygons.foreach_set('use_smooth', np.ones(len(F), bool)); me.use_auto_smooth = True; me.auto_smooth_angle = np.pi; me.normals_split_custom_set_from_vertices(unit(z['N']).tolist()); me.color_attributes.new(COR, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', z['cor'].astype(np.float32).ravel())
            if pele: W = z['W']; us = np.nonzero((W > 1e-4).any(0))[0]; U.poe_pesos(o, W[:, us], [str(z['ossos'][j]) for j in us]); o.modifiers.new('Armature', 'ARMATURE').object = arm; o.parent = arm
            fs = [k[2:] for k in z.files if k.startswith('D|')]
            if fs:
                o.shape_key_add(name='Basis')
                for f in fs: k = o.shape_key_add(name=f, from_mix=False); k.data.foreach_set('co', (X + z['D|' + f]).astype(np.float32).ravel()); k.value = 0; normais[malha + '|' + f] = z['Dn|' + f]
            saem.append(o); return o
        ficam = []
        for p in js['pecas']:
            p = dict(p); velha = p['malha']; p['malha'] = velha.replace('Kaya', 'Anahi')
            if p.get('formas_de'): p['formas_de'] = p['formas_de'].replace('Kaya', 'Anahi')
            if p.get('par'): p['par'] = p['par'].replace('Kaya', 'Anahi')
            p['materiais'] = [m.replace('kaya_', 'anahi_') for m in p['materiais']]
            for m in p['materiais']:
                f_ = '%s/%s.png' % (SK, m.replace('anahi_', 'kaya_'))
                if '_vq_' in m or '_ex_' in m: shutil.copyfile(f_, '%s/%s.png' % (JOGO, m))
            if p.get('tinta'): p['tinta'] = [.86, .84, .88]        # sob a perneira, a calça dela: tijolo mais fechado
            if p.get('sola'): p['sola'] = round(p['sola'] * C.PE, 4)
            if p['id'] == 'vaqueiro_cabelo':
                p['materiais'] = ['anahi_cabelo_cor']; h = O['Anahi_Cabelo']; o = h.copy(); o.data = h.data.copy(); o.name = o.data.name = p['malha']; bpy.context.scene.collection.objects.link(o); X = np.load(SAI + '/cabelo.npz')['X']; F = U.tris(h)[0]; me = h.data; me.calc_normals_split(); q = np.zeros(len(me.loops) * 3); me.loops.foreach_get('normal', q); lv = np.zeros(len(me.loops), int); me.loops.foreach_get('vertex_index', lv); N = np.zeros_like(X); N[lv] = q.reshape(-1, 3); N = gira(N, malha_normal(U.co(h), F), malha_normal(X, F)); o.data.vertices.foreach_set('co', X.ravel()); o.data.update(); o.data.normals_split_custom_set_from_vertices(N.tolist()); saem.append(o)
            else: o = objeto(p['malha'], {'vaqueiro_gibao': 'gibao', 'vaqueiro_perneira': 'perneira', 'vaqueiro_chapeu': 'chapeu', 'vaqueiro_correia': 'correia'}.get(p['id'], velha), p['materiais'])
            if p['id'] == 'vaqueiro_gibao': p['casaco'] = .005     # o cabelo passa por fora: medido, 90% do couro das costas fica a menos de 4,8 mm da camisa
            if p['id'] == 'vaqueiro_correia': a, b = U.co(O['Anahi_Correia']), U.co(o); m = (np.abs(a[:, 0]) < .05) & (a[:, 1] > .03); p['costas'] = round(float(np.median((b - a)[m, 1])), 4); print('[a70] correia sobre o gibão: %.1f mm nas costas (no Kaya %.1f)' % (1000 * p['costas'], -6.7))
            if p.get('par'): objeto(p['par'], p['par'].replace('Anahi', 'Kaya'), p['materiais'], False)
            ficam.append(p)
        bpy.ops.object.select_all(action='DESELECT'); arm.data.pose_position = 'REST'; [o.select_set(True) for o in saem + [arm]]; bpy.context.view_layer.objects.active = arm; bpy.context.view_layer.update(); fila = []
        def formas_com_nome(root, me_obj, me, dados, *resto):
            if me in dados.data_deformers_shape:
                for f, (_, _, _, quem) in dados.data_deformers_shape[me][2].items(): fila.append(normais['%s|%s' % (me_obj.bdata.name, f.name)][np.asarray(quem)])
            formas_(root, me_obj, me, dados, *resto); assert not fila
        def vetor_com_normal(elem, nome_e, valores):
            if fila and nome_e == b'Normals': n_ = fila.pop(0); assert n_.size == valores.size; valores = n_.astype(np.float64).ravel()
            return vetor_(elem, nome_e, valores)
        EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array = formas_com_nome, vetor_com_normal; f = '%s/anahi_%s.fbx' % (JOGO, conj)
        bpy.ops.export_scene.fbx(filepath=f, use_selection=True, apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', mesh_smooth_type='OFF', use_mesh_modifiers=False, bake_anim=False, object_types={'ARMATURE', 'MESH'}, path_mode='STRIP', use_armature_deform_only=False, colors_type='LINEAR')
        json.dump({'pecas': ficam}, open('%s/anahi_%s.json' % (JOGO, conj), 'w', encoding='utf-8'), indent=1, ensure_ascii=False); EX.fbx_data_mesh_shapes_elements, EX.elem_data_single_float64_array = formas_, vetor_; bpy.ops.wm.save_as_mainfile(filepath='%s/a70_%s.blend' % (A.OUT, conj), compress=True); print('[a70] anahi_%s.fbx: %.1f MB, %d peças (%.0f s)' % (conj, os.path.getsize(f) / 1e6, len(ficam), time.time() - t0))
if ARG[0] == 'faz': faz(ARG[1:])
else: exporta(ARG[1] if len(ARG) > 1 else 'D:/zx-copia-anahi/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned')
