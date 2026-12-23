import bpy, sys, numpy as np
bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\k53.blend')
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
c = bpy.data.objects['Kaya_Corpo']
print('MAO pose_position', arm.data.pose_position, 'mods', [(m.name, m.type, m.show_viewport, m.show_render, getattr(m, 'object', None)) for m in c.modifiers], 'parent', c.parent)
d = {}
for l in ('Left', 'Right'):
    for f in ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky'):
        for i in (1, 2, 3, 4):
            b = arm.data.bones['%sHand%s%d' % (l, f, i)]
            d['%s%s%d' % (l, f, i)] = np.array(b.head_local)
    b = arm.data.bones[l + 'Hand']; d[l + 'Hand'] = np.array(b.head_local)
    for i in (1, 2, 3):
        b = arm.data.bones['%sHandThumb%d' % (l, i)]
        print('MAO', l, i, 'x', [round(v, 3) for v in b.x_axis], 'y', [round(v, 3) for v in b.y_axis], 'z', [round(v, 3) for v in b.z_axis])
# pele da mão em repouso com pesos dos ossos da mão
nomes = [g.name for g in c.vertex_groups]
me = c.data
V = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get('co', V); V = V.reshape(-1, 3)
mao = [i for i, n in enumerate(nomes) if 'Hand' in n and not n.startswith('Encaixe')]
quer = {g: k for k, g in enumerate(mao)}
W = np.zeros((len(V), len(mao)), dtype=np.float32)
for v in me.vertices:
    for g in v.groups:
        if g.group in quer: W[v.index, quer[g.group]] = g.weight
me.calc_loop_triangles()
T = np.zeros(len(me.loop_triangles) * 3, dtype=np.int32); me.loop_triangles.foreach_get('vertices', T); T = T.reshape(-1, 3)
sel = W.sum(1) > 0.02
Ts = T[sel[T].all(1)]
usa = np.unique(Ts); novo = -np.ones(len(V), dtype=int); novo[usa] = np.arange(len(usa))
np.savez(r'D:\19 - Zeldexile\Builds\kaya\_mao.npz', V=V[usa], W=W[usa], T=novo[Ts], nomes=np.array([nomes[i] for i in mao]), **d)
print('MAO', len(usa), 'vertices', len(Ts), 'triangulos', [nomes[i] for i in mao][:40])
