"""Proposta em 3D do Traje da Corticeira sobre o corpo do Kaya (só para aprovar o desenho; não vai para o jogo).
As ferramentas de desenho (casca, petala, flor, tubo...) são as de Tools/Anahi/corticeira/proposta.py; aqui mudam o corpo e o traje.
blender -b --factory-startup Builds/kaya/k53.blend -P Tools/Kaya/corticeira/proposta.py -- pasta [vistas] [nu]"""
import os, sys, math, bpy, numpy as np
AQUI = os.path.dirname(os.path.abspath(__file__)); fonte = open(AQUI + '/../../Anahi/corticeira/proposta.py', encoding='utf-8').read()
antes, depois = fonte.split("exec(open(")
J_ = {b.name: np.array(b.head_local[:]) for b in bpy.data.objects['Kaya'].data.bones}
troca = [("json.load(open(R + '/Builds/anahi/a20_rig.json', encoding='utf-8'))['juntas']", 'J_'), ("'/Builds/anahi/tex/'", "'/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/'"), ("O['Anahi_Corpo']", "O['Kaya_Corpo']")]
troca.append(('bpy.data.images.load(TEX + img,', "bpy.data.images.load(img if ':' in img else TEX + img,"))
for a, b in troca: assert a in antes, a; antes = antes.replace(a, b)
exec(antes)
if 'nu' not in A: exec(open(AQUI + '/desenho.py', encoding='utf-8').read())
veste_ = depois[depois.index('def veste('):depois.index('veste(c, [')]; exec(veste_)
ROSTO = SAI + '/_rosto_cor.png' if os.path.exists(SAI + '/_rosto_cor.png') else 'kaya_rosto_cor.png'      # rosto.py o desenha
P1 = dict(sombra=.74, tom=(1, .74, .70))
veste(c, [mat('pele', img='kaya_corpo_cor.png', **P1), mat('rosto', img=ROSTO, **P1), mat('maos', img='kaya_maos_cor.png', **P1)], .0012)
veste(O['Kaya_Cabelo'], [mat('cabelo', img='kaya_traje_cor.png', sombra=.60, tom=(.85, .75, .85), brilho=.03, corb=(1, .6, .3))], .0012)
for k in ('Kaya_Calca', 'Kaya_Camisa', 'Kaya_Alpercatas', 'Kaya_Correia', 'Kaya'): O[k].hide_render = True
resto = depois[depois.index('for o in O:\n'):]
resto = resto.replace("QUAD = dict(", "QUAD = dict(peito=(18, 1.27, .72, 1000), peito0=(-28, 1.27, .72, 1000), ").replace("rosto=(22, 1.52, .42", "rosto=(22, 1.60, .46").replace(".84, 1.84, 1000", ".875, 1.90, 1000")
exec(resto)
