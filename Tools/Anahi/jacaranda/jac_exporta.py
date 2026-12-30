"""Junta as cinco peças do Traje do Jacarandá com o esqueleto dela e exporta para o jogo (roda Tools/Anahi/corticeira/cor_exporta.py com outros nomes).
  blender -b --factory-startup -P Tools/Anahi/jacaranda/jac_exporta.py -- <pasta do jogo ou -> [pasta das fotos] [vistas]"""
import os, json
AQUI = os.path.dirname(os.path.abspath(__file__)); fonte = open(AQUI + '/../corticeira/cor_exporta.py', encoding='utf-8').read()
SOLA = json.load(open('D:/19 - Zeldexile/Builds/anahi/jacaranda/botas.json'))['sola']
for a, b in [("CHAPEU = False", "CHAPEU = True"), ("'/corticeira'", "'/jacaranda'"), ("corticeira_", "jacaranda_"), ("anahi_corticeira", "anahi_jacaranda"),
             ("anahi_co_", "anahi_ja_"), ("Anahi_Co'", "Anahi_Ja'"), ("Anahi_CoCorreia", "Anahi_JaCorreia"), ("Diadema", "Chapeu"), ("diadema", "chapeu"), ("Saia%02d_%d", "Pregas%02d_%d"), ("(X[:, 2] + .004) / .030", "(X[:, 2] + SOLA - .0155) / .030"), ("p['sola'] = .0195", "p['sola'] = round(SOLA - .0005, 4)"),
             ("        p['par'] = nome", "        if k == 'botas': Xp[:, 2] += SOLA\n        p['par'] = nome"), ("(760, 1500)", "(860, 1700)"), (".86, 1.85", "1.02, 2.26"), ("1.60, .34", "1.76, .92")]:
    assert a in fonte, 'cor_exporta.py mudou: ' + a; fonte = fonte.replace(a, b)
exec(fonte)
