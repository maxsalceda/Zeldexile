"""Junta as peças do Traje do Jacarandá com o esqueleto do Kaya e exporta para o jogo (Tools/Kaya/corticeira/cor_exporta.py com outros nomes).
  blender -b --factory-startup -P Tools/Kaya/jacaranda/jac_exporta.py -- <pasta do jogo ou -> [pasta das fotos] [vistas]
A mais que aquele: o cabelo assentado sob o chapéu (como no Couro de vaqueiro) e a correia do escudo por cima do manto."""
import os
g_ = open(os.path.dirname(os.path.abspath(__file__)) + '/../corticeira/cor_exporta.py', encoding='utf-8').read(); exec(g_[:g_.rindex('exec(s)')])
CABELO = """# ---- o cabelo sob o chapéu
h0 = O['Kaya_Cabelo']; h1 = h0.copy(); h1.data = h0.data.copy(); h1.name = h1.data.name = 'Kaya_JaCabelo'; bpy.context.scene.collection.objects.link(h1); zc = np.load(ENT + '/cabelo.npz'); WH, OH = U.matriz_pesos(h1); k_ = zc['preso'][:, None]; WH = WH * (1 - k_); WH[:, list(OH).index('Head')] += k_[:, 0]
if h1.data.shape_keys: bpy.context.view_layer.objects.active = h1; h1.shape_key_clear()
h1.data.vertices.foreach_set('co', zc['X'].astype(np.float32).ravel()); h1.data.update(); h1.vertex_groups.clear(); us = np.nonzero((WH > 1e-4).any(0))[0]; U.poe_pesos(h1, WH[:, us], [str(OH[j]) for j in us])
if not len(h1.data.materials): h1.data.materials.append(bpy.data.materials.new('cabelo'))
saem.append(h1); pecas.append(dict(id='jacaranda_cabelo', malha='Kaya_JaCabelo', lugar='cabelo', materiais=['kaya_traje_cor'], versao_de='cabelo', com='jacaranda_chapeu', cobre=[], guardada=True, sola=0.))
"""
for a, b in [("'/corticeira'", "'/jacaranda'"), ("corticeira_", "jacaranda_"), ("kaya_corticeira", "kaya_jacaranda"), ("kaya_co_", "kaya_ja_"), ("Kaya_Co'", "Kaya_Ja'"), ("Kaya_CoCorreia", "Kaya_JaCorreia"), ("Diadema", "Chapeu"), ("diadema", "chapeu"), ("Saia%02d_%d", "Casaco%02d_%d"),
             ("Vector(p) + n * .03, -n); t = h[3]; alt[i] = q[3] - .03 if q[0] and q[3] < .06 else t", "Vector(p) + n * .07, -n); t = h[3]; alt[i] = q[3] - .07 if q[0] and q[3] < .10 else t"), ("-.012, .012); w =", "-.012, .060); w ="),
             ("    pecas.append(p); print(", "    if k == 'peitoral': p['cobre'] = sorted(set(p['cobre']) | {'axila_E', 'axila_D'})\n    pecas.append(p); print("), ("# ---- exporta\n", CABELO + "# ---- exporta\n"), ("'Kaya_Olhos', 'Kaya_Cabelo'}", "'Kaya_Olhos', 'Kaya_JaCabelo'}"), ("pinta(O['Kaya_Cabelo'], ", "pinta(h1, "), ("(760, 1500)", "(900, 1760)"), (".86, 1.85", "1.00, 2.30"), ("1.60, .34", "1.74, .80")]:
    assert a in s, 'cor_exporta.py mudou: ' + a; s = s.replace(a, b)
exec(s)
