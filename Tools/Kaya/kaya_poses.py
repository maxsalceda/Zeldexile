import bpy, math
"""Poses de teste do Kaya: cada uma leva o esqueleto a um extremo que os movimentos do jogo vão pedir."""
from kaya_util import *
from mathutils import Vector
import kaya_rig as KR

DEDOS = ('Index', 'Middle', 'Ring', 'Pinky')


def tem(arm, nome):
    return nome in arm.pose.bones


def pose(arm, qual):
    solta_pose(arm)
    for lado, s in (('Left', 1), ('Right', -1)):
        if qual == 'T':
            aponta_osso(arm, lado + 'Arm', (s, 0, 0))
        elif qual == 'alto':
            dobra_osso(arm, lado + 'Shoulder', (0, 0, 1), 22)
            aponta_osso(arm, lado + 'Arm', (s * 0.30, 0, 1))
        elif qual == 'frente':
            aponta_osso(arm, lado + 'Arm', (s * 0.12, -1, 0.05))
        elif qual == 'cotovelo':
            aponta_osso(arm, lado + 'Arm', (s * 0.2, 0, -1))
            dobra_osso(arm, lado + 'ForeArm', (0, -1, 0.2), 125)
        elif qual == 'sentado':
            dobra_osso(arm, lado + 'UpLeg', (0, -1, 0), 90)
            dobra_osso(arm, lado + 'Leg', (0, 0, -1), 90)
        elif qual == 'agachado':
            dobra_osso(arm, lado + 'UpLeg', (s * 0.25, -1, 0), 115)
            dobra_osso(arm, lado + 'Leg', dir_osso(arm, lado + 'UpLeg') * -1 + Vector((0, 0, -0.6)), 140)
            dobra_osso(arm, lado + 'Foot', (0, 0, 1), 25)
        elif qual == 'aberto':
            dobra_osso(arm, lado + 'UpLeg', (s, 0, 0), 50)
        elif qual == 'chute':
            if s > 0:
                dobra_osso(arm, lado + 'UpLeg', (0, -1, 0), 100)
            else:
                dobra_osso(arm, lado + 'UpLeg', (0, 1, 0), 25)
                dobra_osso(arm, lado + 'Leg', (0, 1, 0), 40)
        elif qual == 'punho':
            aponta_osso(arm, lado + 'Arm', (s * 0.6, -0.6, -0.3))
            dobra_osso(arm, lado + 'ForeArm', (0, -1, 0.4), 70)
            if tem(arm, lado + 'HandIndex1'):
                palma = (Vector(arm.pose.bones[lado + 'HandPinky1'].head) - Vector(arm.pose.bones[lado + 'HandIndex1'].head)).cross(dir_osso(arm, lado + 'HandMiddle1')) * s
                for d in DEDOS:
                    for k, g in ((1, 80), (2, 95), (3, 70)):
                        palma = (Vector(arm.pose.bones[lado + 'HandPinky1'].head) - Vector(arm.pose.bones[lado + 'HandIndex1'].head)).cross(dir_osso(arm, lado + 'HandMiddle1')) * s
                        dobra_osso(arm, '%sHand%s%d' % (lado, d, k), palma if k == 1 else _para_palma(arm, lado, d, k, s), g)
                dobra_osso(arm, lado + 'HandThumb1', dir_osso(arm, lado + 'HandIndex1') * 0.2 + _palma(arm, lado, s), 35)
                dobra_osso(arm, lado + 'HandThumb2', _palma(arm, lado, s) + dir_osso(arm, lado + 'HandIndex1') * -0.5, 35)
                dobra_osso(arm, lado + 'HandThumb3', _palma(arm, lado, s) + dir_osso(arm, lado + 'HandIndex1') * -0.5, 50)
        elif qual == 'torcido':
            aponta_osso(arm, lado + 'Arm', (s, 0, 0))
            torce_osso(arm, lado + 'Arm', s * 70)
            torce_osso(arm, lado + 'ForeArm', 0)
            if tem(arm, lado + 'Hand'):
                torce_osso(arm, lado + 'Hand', s * -80)
        elif qual == 'ponta-do-pe':
            dobra_osso(arm, lado + 'Foot', (0, 0, -1), 40)
            dobra_osso(arm, lado + 'ToeBase', (0, 0, 1), 45)
    if qual == 'torcido':
        for b in ('Spine', 'Spine1', 'Spine2'):
            gira_osso(arm, b, (0, 0, 1), 15)
        gira_osso(arm, 'Neck', (0, 0, 1), 25); gira_osso(arm, 'Head', (0, 0, 1), 35)
    if qual == 'curvado':
        for b, g in (('Spine', 20), ('Spine1', 20), ('Spine2', 15)):
            gira_osso(arm, b, (1, 0, 0), g)
        gira_osso(arm, 'Neck', (1, 0, 0), -15); gira_osso(arm, 'Head', (1, 0, 0), -25)
    if qual == 'careta':
        gira_osso(arm, 'Jaw', (1, 0, 0), 13)
        for lado, s in (('Left', 1), ('Right', -1)):
            move_osso(arm, lado + 'BrowInner', (0, 0, 0.006)); move_osso(arm, lado + 'BrowOuter', (0, 0, 0.004))
            move_osso(arm, lado + 'MouthCorner', (s * 0.003, 0, 0.005))
    if qual == 'cenho':
        for lado, s in (('Left', 1), ('Right', -1)):
            move_osso(arm, lado + 'BrowInner', (-s * 0.003, 0, -0.005)); move_osso(arm, lado + 'MouthCorner', (0, 0, -0.004))
    if qual == 'dedos-do-pe':
        for lado, s in (('Left', 1), ('Right', -1)):
            dobra_osso(arm, lado + 'Foot', (0, 0, -1), 25)
            for d in KR.ARTELHOS:
                dobra_osso(arm, '%sToe%s1' % (lado, d), (0, 0, 1) if s > 0 else (0, 0, -1), 35)
                dobra_osso(arm, '%sToe%s2' % (lado, d), (0, 0, 1) if s > 0 else (0, 0, -1), 25)
    if qual == 'lateral':
        for b, g in (('Spine', 12), ('Spine1', 12), ('Spine2', 10)):
            gira_osso(arm, b, (0, 1, 0), g)
        gira_osso(arm, 'Neck', (0, 1, 0), 12); gira_osso(arm, 'Head', (0, 1, 0), 15)
        gira_osso(arm, 'Head', (1, 0, 0), 20)


    if 'LeftElbowHalf' in arm.pose.bones:
        KR.resolve(arm)


def move_osso(arm, nome, vetor):
    pb = arm.pose.bones[nome]
    M = pb.matrix.copy(); M.translation = M.translation + Vector(vetor)
    pb.matrix = M
    bpy.context.view_layer.update()


def _palma(arm, lado, s):
    b = arm.pose.bones
    return (Vector(b[lado + 'HandPinky1'].head) - Vector(b[lado + 'HandIndex1'].head)).cross(dir_osso(arm, lado + 'HandMiddle1')).normalized() * s


def _para_palma(arm, lado, dedo, k, s):
    b = arm.pose.bones
    lado_v = (Vector(b[lado + 'HandPinky1'].head) - Vector(b[lado + 'HandIndex1'].head)).normalized()
    d = dir_osso(arm, '%sHand%s%d' % (lado, dedo, k))
    return lado_v.cross(d) * s


POSES = ('T', 'alto', 'frente', 'cotovelo', 'sentado', 'agachado', 'aberto', 'chute', 'punho', 'torcido', 'curvado', 'lateral', 'ponta-do-pe', 'careta', 'cenho', 'dedos-do-pe')
VISTAS = {'T': ('frente', 'costas'), 'alto': ('frente', 'costas'), 'frente': ('3-4', 'esquerda'), 'cotovelo': ('3-4', 'esquerda'), 'sentado': ('3-4', 'esquerda'),
          'agachado': ('3-4', 'esquerda'), 'aberto': ('frente', 'costas'), 'chute': ('esquerda', '3-4'), 'punho': ('3-4', 'frente'), 'torcido': ('frente', '3-4'),
          'curvado': ('esquerda', '3-4'), 'lateral': ('frente', 'esquerda'), 'ponta-do-pe': ('esquerda', '3-4'), 'careta': ('frente',), 'cenho': ('frente',), 'dedos-do-pe': ('esquerda',)}


def fotos_de_pose(arm, objs, prefixo, poses=POSES, modo='forma', res=(700, 1100)):
    feitas = []
    for p in poses:
        pose(arm, p)
        feitas += voltas('%s-%s' % (prefixo, p), objs, modo=modo, vistas=VISTAS[p], res=res, altura=2.0, centro=(0, 0, 0.95))
    solta_pose(arm)
    return feitas


def esticamento(arm, corpo, X, A, nomes=None, W=None, quantos=0):
    """Quanto as arestas da pele esticam na pose atual: (p99, máximo, arestas acima de 3x, encolhimento mínimo)."""
    import numpy as np
    dg = bpy.context.evaluated_depsgraph_get()
    ev = corpo.evaluated_get(dg); me = ev.to_mesh()
    Y = np.zeros(len(X) * 3); me.vertices.foreach_get('co', Y); Y = Y.reshape(-1, 3)
    ev.to_mesh_clear()
    l0 = np.linalg.norm(X[A[:, 0]] - X[A[:, 1]], axis=1); l1 = np.linalg.norm(Y[A[:, 0]] - Y[A[:, 1]], axis=1)
    ok = l0 > 0.002
    r = np.where(ok, l1 / np.maximum(l0, 1e-9), 1.0)
    onde = []
    if quantos and W is not None:
        for e in np.argsort(-r)[:quantos]:
            a = A[e][0]
            onde.append('%.1fx em %s (%s)' % (r[e], np.round(X[a], 2).tolist(), nomes[int(np.argmax(W[a]))]))
    return float(np.percentile(r, 99)), float(r.max()), int((r > 3).sum()), float(r.min()), onde, Y
