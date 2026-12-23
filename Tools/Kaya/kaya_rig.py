"""Esqueleto do Kaya: nomes, ossos extras e o solucionador que os move (o mesmo cálculo que o jogo faz).

Núcleo: os 65 ossos do Mixamo, com os mesmos nomes. Extras, sempre como ramos (nunca no meio do núcleo):
  - torção em níveis: o giro do braço, do antebraço, da coxa e da canela se reparte ao longo do membro;
  - meia-juntas: um osso em cada articulação grande e em cada nó dos dedos da mão, que gira metade do que ela gira;
  - dedos do pé, rosto e encaixes de equipamento.
"""
import math
import numpy as np

LADOS = (('Left', 1), ('Right', -1))
DEDOS = ('Thumb', 'Index', 'Middle', 'Ring', 'Pinky')
ARTELHOS = ('Big', 'Index', 'Middle', 'Ring', 'Pinky')


def nucleo():
    """Nomes do núcleo, pais antes dos filhos, e o pai de cada um."""
    ordem = ['Hips', 'Spine', 'Spine1', 'Spine2', 'Neck', 'Head', 'HeadTop_End']
    pai = {'Hips': None, 'Spine': 'Hips', 'Spine1': 'Spine', 'Spine2': 'Spine1', 'Neck': 'Spine2', 'Head': 'Neck', 'HeadTop_End': 'Head'}
    for lado, _ in LADOS:
        for nome, p in (('Shoulder', 'Spine2'), ('Arm', lado + 'Shoulder'), ('ForeArm', lado + 'Arm'), ('Hand', lado + 'ForeArm')):
            ordem.append(lado + nome); pai[lado + nome] = p
        for d in DEDOS:
            for i in range(1, 5):
                nm = '%sHand%s%d' % (lado, d, i)
                ordem.append(nm); pai[nm] = lado + 'Hand' if i == 1 else '%sHand%s%d' % (lado, d, i - 1)
    for lado, _ in LADOS:
        for nome, p in (('UpLeg', 'Hips'), ('Leg', lado + 'UpLeg'), ('Foot', lado + 'Leg'), ('ToeBase', lado + 'Foot'), ('Toe_End', lado + 'ToeBase')):
            ordem.append(lado + nome); pai[lado + nome] = p
    return ordem, pai


def torcoes(lado):
    """(osso, filho, modo, [(osso de torção, fração do giro)]). modo 'proprio': o giro é do próprio osso e os níveis
    o desfazem em direção à raiz; modo 'filho': o giro é do filho (mão, pé) e os níveis o repartem até ele."""
    return [
        (lado + 'Arm', lado + 'ForeArm', 'proprio', [(lado + 'ArmTwist0', 0.0), (lado + 'ArmTwist1', 1 / 3), (lado + 'ArmTwist2', 2 / 3)]),
        (lado + 'ForeArm', lado + 'Hand', 'filho', [(lado + 'ForeArmTwist1', 1 / 3), (lado + 'ForeArmTwist2', 2 / 3), (lado + 'ForeArmTwist3', 1.0)]),
        (lado + 'UpLeg', lado + 'Leg', 'proprio', [(lado + 'UpLegTwist0', 0.0), (lado + 'UpLegTwist1', 1 / 3), (lado + 'UpLegTwist2', 2 / 3)]),
        (lado + 'Leg', lado + 'Foot', 'filho', [(lado + 'LegTwist1', 0.5), (lado + 'LegTwist2', 1.0)]),
    ]


def meias(lado):
    """(meia-junta, pai, osso que ela acompanha, modo). 'meio': metade da rotação; 'balanco': metade do balanço, sem
    o giro em torno do membro; 'balanco+giro': metade do balanço e o giro inteiro."""
    return [
        (lado + 'ShoulderHalf', lado + 'Shoulder', lado + 'Arm', 'balanco'),
        (lado + 'ElbowHalf', lado + 'Arm', lado + 'ForeArm', 'meio'),
        (lado + 'WristHalf', lado + 'ForeArm', lado + 'Hand', 'balanco+giro'),
        (lado + 'HipHalf', 'Hips', lado + 'UpLeg', 'balanco'),
        (lado + 'KneeHalf', lado + 'UpLeg', lado + 'Leg', 'meio'),
        (lado + 'AnkleHalf', lado + 'Leg', lado + 'Foot', 'balanco+giro'),
    ] + [('%sHand%s%dHalf' % (lado, d, i), lado + 'Hand' if i == 1 else '%sHand%s%d' % (lado, d, i - 1), '%sHand%s%d' % (lado, d, i), 'meio')
         for d in DEDOS for i in (1, 2, 3)]


FILHO_DE = {'Arm': 'ForeArm', 'ForeArm': 'Hand', 'UpLeg': 'Leg', 'Leg': 'Foot'}


# ---------------- solucionador (Blender) ----------------
def _giro_em(q, eixo):
    """Parte de q que é giro em torno de 'eixo' (decomposição balanço-giro)."""
    from mathutils import Quaternion, Vector
    v = Vector((q.x, q.y, q.z))
    p = eixo * v.dot(eixo)
    t = Quaternion((q.w, p.x, p.y, p.z))
    if t.magnitude < 1e-9:
        return Quaternion()
    t.normalize()
    return t


def _fracao(q, f):
    from mathutils import Quaternion
    q = q.copy()
    if q.w < 0:
        q.negate()
    return Quaternion().slerp(q, f)


def resolve(arm):
    """Move os ossos extras conforme a pose do núcleo: torções e meia-juntas."""
    import bpy
    from mathutils import Matrix, Quaternion, Vector
    pb = arm.pose.bones

    def local_rep(nome):
        b = arm.data.bones[nome]
        return b.parent.matrix_local.inverted() @ b.matrix_local

    def local(nome):
        return pb[nome].parent.matrix.inverted() @ pb[nome].matrix

    def poe(nome, pai_nome, loc):
        pb[nome].matrix = pb[pai_nome].matrix @ loc
        bpy.context.view_layer.update()

    for lado, _ in LADOS:
        for osso, filho, modo, niveis in torcoes(lado):
            if niveis[0][0] not in pb:
                continue
            if modo == 'proprio':
                L0 = local_rep(osso).to_quaternion(); L = local(osso).to_quaternion()
                rel = L0.inverted() @ L
                eixo = (arm.data.bones[osso].matrix_local.inverted() @ arm.data.bones[filho].head_local).normalized()
                tw = _giro_em(rel, eixo)
                for nome, f in niveis:
                    T0 = local_rep(nome)
                    q = _fracao(tw.inverted(), 1 - f)
                    poe(nome, osso, T0 @ q.to_matrix().to_4x4())
            else:
                L0 = local_rep(filho).to_quaternion(); L = local(filho).to_quaternion()
                delta = L @ L0.inverted()
                eixo = local_rep(filho).translation.normalized()
                tw = _giro_em(delta, eixo)
                for nome, f in niveis:
                    T0 = local_rep(nome)
                    q = _fracao(tw, f)
                    poe(nome, osso, Matrix.Translation(T0.translation) @ q.to_matrix().to_4x4() @ T0.to_3x3().to_4x4())
        for nome, pai_nome, segue, modo in meias(lado):
            if nome not in pb:
                continue
            M0 = local_rep(segue); L0 = M0.to_quaternion(); L = local(segue).to_quaternion()
            if modo == 'meio':
                q = L0.slerp(L if L0.dot(L) >= 0 else -L, 0.5)
            elif modo == 'balanco':
                rel = L0.inverted() @ L
                eixo = (arm.data.bones[segue].matrix_local.inverted() @ arm.data.bones[segue.replace(segue[len(lado):], FILHO_DE[segue[len(lado):]])].head_local).normalized()
                tw = _giro_em(rel, eixo)
                q = L0 @ _fracao(rel @ tw.inverted(), 0.5)
            else:
                delta = L @ L0.inverted()
                eixo = M0.translation.normalized()
                tw = _giro_em(delta, eixo)
                q = _fracao(delta @ tw.inverted(), 0.5) @ tw @ L0
            poe(nome, pai_nome, Matrix.Translation(M0.translation) @ q.to_matrix().to_4x4())
