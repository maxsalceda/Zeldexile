# Mede o ritmo do gesto (pico de cada parte, em ordem): python Tools/Cajado/ritmo.py kaya
import json, sys
import numpy as np
m = json.load(open('Builds/cajado/%s/medidas.json' % sys.argv[1])); J = lambda n: np.array([q['juntas'][n] for q in m])
for n, x in (('bacia', J('Hips')), ('peito', J('Spine2')), ('mão D', J('RightHand')), ('ponta', np.array([np.array(q['palma']) + np.array(q['linha']) for q in m]))):
    v = np.linalg.norm(np.diff(x, axis=0), axis=1) * 60; s = v[20:45]; print('%s: pico %.1f m/s no quadro %d, %.1f vezes a média' % (n, s.max(), 20 + s.argmax(), s.max() / v.mean()))
