"""Folha do rosto com formas: blender -b -P rosto_fotos.py -- saida.png lado "nome=peso,nome=peso|34|zc|zh|olharx|olhary" ..."""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A, bpy, math, os
import numpy as np
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]; sai, lado, poses = a[0], int(a[1]), a[2:]
bpy.ops.wm.read_factory_settings(use_empty=True); z, y = np.load(A.OUT + '/a30.npz'), np.load(A.OUT + '/a31.npz'); nomes = {str(k): i for i, k in enumerate(y['nomes'])}
def faz(nome, X, F, cor, liso=True):
    me = bpy.data.meshes.new(nome); me.from_pydata([tuple(p) for p in X], [], [tuple(map(int, f)) for f in F]); me.polygons.foreach_set('use_smooth', np.full(len(me.polygons), liso)); o = bpy.data.objects.new(nome, me); bpy.context.scene.collection.objects.link(o); o.color = (*cor, 1); return o
X, XT, XR = z['X'], y['XT'], y['XR']; FT, q, FR, cR = y['FT'], y['qual'], y['FR'], y['corR']
corpo = [(faz('pele', X, z['F'], (.93, .76, .68)), X, 'D', np.arange(len(X)))]
def parte(X_, F_, sel, nome, cor, D):
    k = np.nonzero(sel)[0]; m = -np.ones(len(X_), int); m[k] = np.arange(len(k)); f = F_[sel[F_[:, 0]]]; corpo.append((faz(nome, X_[k], m[f], cor), X_[k], D, k))
for i, (nome, cor) in enumerate((('saco', (.28, .05, .07)), ('dc', (.97, .96, .95)), ('db', (.93, .92, .91)), ('ling', (.85, .38, .40)))): parte(XT, FT, q == i, nome, cor, 'DT')
for i, (nome, cor) in enumerate((('cil', (.05, .04, .06)), ('cilb', (.16, .09, .10)), ('sob', (.13, .10, .13)), ('vin', (.55, .33, .30)))): parte(XR, FR, cR == i, nome, cor, 'DR')
# globos com íris por faixas
Xg, Fg = z['X_globo'], z['F_globo']; ir, Rg = float(z['IRIS']), float(z['R']); rr = np.linalg.norm(Xg[Fg].mean(1)[:, [0, 2]], axis=1); fr = Xg[Fg].mean(1)[:, 1] < 0; olhos = []
for l in (1, -1):
    for nome, s, cor in (('b', ~((rr < ir) & fr), (.96, .96, 1)), ('i', (rr < ir) & (rr > ir * .42) & fr, (.36, .22, .62)), ('p', (rr <= ir * .42) & fr, (.03, .02, .05))): o = faz('g' + nome, Xg, Fg[s], cor); o.location = z['CG'] * [l, 1, 1]; olhos.append(o)
sc = bpy.context.scene; cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = 'ORTHO'
r = sc.render; r.engine = 'BLENDER_WORKBENCH'; r.resolution_x = r.resolution_y = lado; sh = sc.display.shading; sh.light = 'STUDIO'; sh.color_type = 'OBJECT'; sh.show_cavity = False; sc.display.render_aa = '8'; sh.show_backface_culling = False
fs = []
for i, p in enumerate(poses):
    c = (p.split('|') + [''] * 6)[:6]; az = math.radians(float(c[1] or 0)); zc = float(c[2] or 1.525); zh = float(c[3] or .17); w = {}
    for t in c[0].split(','):
        if t: k, v = t.split('='); w.update({k + s: float(v) for s in ('Left', 'Right')} if k + 'Left' in nomes else {k: float(v)})
    for s in ('Left', 'Right'):
        if 'eyeBlink' + s in w: b = w['eyeBlink' + s]; w['eyeBlinkHalf' + s] = 4 * b * (1 - b)
    for o, P, D, k in corpo:
        Q = P.copy()
        for n_, v in w.items(): Q += y[D][nomes[n_]][k] * v
        o.data.vertices.foreach_set('co', Q.ravel()); o.data.update()
    for o in olhos: o.rotation_euler = (math.radians(float(c[5] or 0)) * -1, 0, math.radians(float(c[4] or 0)))
    d = Vector((math.sin(az), -math.cos(az), 0)); cam.location = Vector((0, -.03, zc)) + d * 3; cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler(); cam.data.ortho_scale = zh; f = sai[:-4] + '_%d.png' % i; r.filepath = f; bpy.ops.render.render(write_still=True); fs.append(f)
cols = min(4, len(fs)); arr = []
for f in fs: im = bpy.data.images.load(f); p = np.empty(lado * lado * 4, np.float32); im.pixels.foreach_get(p); arr.append(p.reshape(lado, lado, 4)); os.remove(f)
while len(arr) % cols: arr.append(np.zeros_like(arr[0]))
t = np.concatenate([np.concatenate(arr[i:i + cols], 1) for i in range(0, len(arr), cols)][::-1], 0); o = bpy.data.images.new('f', t.shape[1], t.shape[0]); o.pixels.foreach_set(t.ravel()); o.filepath_raw = sai; o.file_format = 'PNG'; o.save()
