"""Etapa 45: põe as texturas finais nos materiais e fotografa para conferência.

  blender -b --factory-startup -P Tools/Kaya/k45_veste.py
Saída: Builds/kaya/k45.blend.
"""
import bpy, os, sys
import numpy as np
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kaya_util import *

abre('k40.blend')
O = bpy.data.objects
corpo = O['corpo']
SAIDA = os.path.join(OUT, 'saida')


def troca(mat, arquivo):
    img = bpy.data.images.load(os.path.join(SAIDA, arquivo))
    img.name = arquivo[:-4]
    nd = next(n for n in mat.node_tree.nodes if n.type == 'TEX_IMAGE')
    nd.image = img
    mat.node_tree.nodes.active = nd


troca(corpo.data.materials[0], 'kaya_corpo_cor.png')
troca(corpo.data.materials[1], 'kaya_rosto_cor.png')
troca(O['Alpercatas'].data.materials[0], 'kaya_alpercatas_cor.png')
for nome in ('Cabelo', 'Camisa', 'Calca'):
    troca(O[nome].data.materials[0], 'kaya_traje_cor.png')
salva('k45.blend')

pecas = [O[n] for n in ('Cabelo', 'Camisa', 'Calca', 'Alpercatas')]
todos = [corpo] + pecas
voltas('k45-junto', todos, modo='cor', vistas=('frente', 'esquerda', '3-4', 'costas'))
voltas('k45-corpo', [corpo], modo='cor', vistas=('frente', '3-4', 'costas'))
cab = (0, 0, 1.61)
for vista, de in (('frente', (0, -6, 0)), ('3-4', (3.6, -4.8, 0)), ('3-4-d', (-3.6, -4.8, 0)), ('lado', (6, 0, 0)), ('baixo', (0, -5, -3.5))):
    foto('k45-rosto-%s' % vista, Vector(cab) + Vector(de), cab, 0.30, res=(1100, 1100), modo='cor', so=todos)
    foto('k45-careca-%s' % vista, Vector(cab) + Vector(de), cab, 0.30, res=(1100, 1100), modo='cor', so=[corpo])
for nome, alvo, de, larg in (('torso', (0, 0, 1.22), (0, -6, 0), 0.62), ('costas', (0, 0, 1.22), (0, 6, 0), 0.62),
                             ('mao', (0.45, 0.05, 0.90), (1, -6, 1), 0.30), ('mao-dorso', (0.45, 0.05, 0.90), (-1, 6, 1), 0.30),
                             ('pes', (0, -0.02, 0.06), (0, -6, 2.5), 0.60), ('pes-alto', (0.2, -0.02, 0.04), (0.5, -1.5, 6), 0.42),
                             ('pernas', (0, 0, 0.50), (0, -6, 0), 0.80)):
    foto('k45-%s' % nome, Vector(alvo) + Vector(de), alvo, larg, res=(1000, 1000), modo='cor', so=[corpo, O['Alpercatas']])
print('[k45] pronto')
