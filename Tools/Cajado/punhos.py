# Lista o esforço dos punhos a cada 4 quadros: python Tools/Cajado/punhos.py kaya
import json, sys
for i, m in enumerate(json.load(open('Builds/cajado/%s/medidas.json' % sys.argv[1]))):
    if i % 4 == 0: print(i, 'D dobra %.0f torce %.0f falta %.2f' % tuple(m['punhoD']), 'E dobra %.0f torce %.0f falta %.2f' % tuple(m['punhoE']) if 'punhoE' in m else '', 'w %.2f' % m['w'])
