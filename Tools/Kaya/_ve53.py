import bpy, numpy as np
bpy.ops.wm.open_mainfile(filepath=r'D:\19 - Zeldexile\Builds\kaya\k53.blend')
for o in bpy.data.objects:
    if o.type != 'MESH': continue
    X = np.array([v.co[:] for v in o.data.vertices])
    print('EXT', o.name, 'min', np.round(X.min(0), 4), 'max', np.round(X.max(0), 4))
    if o.name == 'Kaya_Corpo':
        pe = X[(X[:, 2] < 0.10) & (X[:, 0] > 0)]
        print('EXT pe esquerdo: y de', pe[:, 1].min().round(4), 'a', pe[:, 1].max().round(4), 'x de', pe[:, 0].min().round(4), 'a', pe[:, 0].max().round(4))
    if o.name == 'Kaya_Alpercatas':
        pe = X[X[:, 0] > 0]
        print('EXT alpercata esquerda: y de', pe[:, 1].min().round(4), 'a', pe[:, 1].max().round(4), 'z de', pe[:, 2].min().round(4), 'a', pe[:, 2].max().round(4))
arm = bpy.data.objects['Kaya']
for nm in ('Hips', 'LeftFoot', 'LeftToeBase', 'LeftToe_End', 'Encaixe_MaoD', 'LeftHand'):
    b = arm.data.bones[nm]; print('EXT osso', nm, np.round(b.head_local[:], 4))
