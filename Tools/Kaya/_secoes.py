import bpy, os, sys, json
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *
abre('k10.blend')
c = co(bpy.data.objects['corpo']); t = co(bpy.data.objects['traje'])
J = json.load(open(os.path.join(OUT, 'k10_juntas.json')))
print('juntas corpo', {k: [round(x, 3) for x in v] for k, v in J['corpo'].items() if k in ('Hips', 'Spine', 'neck', 'Head', 'LeftArm', 'LeftUpLeg', 'LeftFoot')})
print('   z    | corpo yfrente ycostas meio | traje yfrente ycostas meio | corpo xmin xmax | traje xmin xmax')
for z in np.arange(0.05, 1.75, 0.05):
    def faixa(X, lim=0.06):
        m = (np.abs(X[:, 2] - z) < 0.012) & (np.abs(X[:, 0]) < lim)
        if not m.any(): return (np.nan, np.nan, np.nan)
        return X[m, 1].min(), X[m, 1].max(), (X[m, 1].min() + X[m, 1].max()) / 2
    def larg(X):
        m = (np.abs(X[:, 2] - z) < 0.012) & (np.abs(X[:, 1] - 0.03) < 0.06)
        if not m.any(): return (np.nan, np.nan)
        return X[m, 0].min(), X[m, 0].max()
    a, b = faixa(c), faixa(t)
    print('  %.2f  | %7.3f %7.3f %7.3f | %7.3f %7.3f %7.3f | %7.3f %7.3f | %7.3f %7.3f' % (z, *a, *b, *larg(c), *larg(t)))
