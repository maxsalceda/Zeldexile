"""Junta as peças do Traje da Corticeira com o esqueleto do Kaya e exporta para o jogo, com o exportador da Anahí apontado para ele.
  blender -b --factory-startup -P Tools/Kaya/corticeira/cor_exporta.py -- <pasta do jogo ou -> [pasta das fotos] [vistas]"""
s = open('D:/19 - Zeldexile/Tools/Anahi/corticeira/cor_exporta.py', encoding='utf-8').read()
TROCAS = [("sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')\nimport an_util as A, kaya_util as U", "sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Kaya')\nimport kaya_util as U\nclass A: RAIZ = 'D:/19 - Zeldexile'; OUT = RAIZ + '/Builds/kaya'"), ('/a53.blend', '/k53.blend'),
    ("json.load(open(A.OUT + '/a20_rig.json', encoding='utf-8'))['juntas']", "json.load(open(ENT + '/juntas.json', encoding='utf-8'))"), ("    if k == 'peitoral': p['fecha'] = 'cima'; casca = [(X, F)]", "    if k == 'peitoral': casca = [(X, F)]"), ("    if k == 'calca': p['fecha'] = 'baixo'\n", ''), ("p['braco'] = .006", "p['braco'] = .0085"),
    ("['anahi_corpo_lisa_cor', None, 'anahi_maos_cor']", "['kaya_corpo_cor', 'kaya_rosto_cor', 'kaya_maos_cor']"), ("['anahi_cabelo_cor']", "['kaya_traje_cor']"), ("cam.location = al", "al.z += .03; cam.location = al"), ('import an_porte; an_porte.aplica(arm, J)\n', ''), ('Anahi_', 'Kaya_'), ("O['Anahi']", "O['Kaya']"), ('anahi_', 'kaya_')]
for a, b in TROCAS: assert a in s, a; s = s.replace(a, b)
exec(s)
