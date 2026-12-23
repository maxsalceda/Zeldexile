"""As formas corretivas da roupa: em que pose cada uma foi feita e quanto de cada uma entra numa pose qualquer.

A conta é a mesma do jogo (KayaRig.Correct): a direção do osso, vista do tronco (ou da bacia), é comparada com a direção de
cada forma e com as poses neutras, em que nenhuma entra; os pesos valem 1 na própria pose e 0 em todas as outras, e entre
elas somam sempre 1, contando as neutras: com mais do que isso o pano estufaria.
"""
import math
import numpy as np
import kaya_rig as KR

# (peça, nome); as poses são feitas de um lado só
FORMAS = [('Camisa', 'BracoLado'), ('Camisa', 'BracoAlto'), ('Camisa', 'BracoFrente'), ('Camisa', 'BracoCruza'),
          ('Camisa', 'BracoFrenteAlto'), ('Camisa', 'BracoLadoAlto'),
          ('Calca', 'CoxaFrente'), ('Calca', 'CoxaPeito'), ('Calca', 'CoxaLado')]
NEUTRAS = {'Camisa': ('repouso', 'baixo', 'BracoTras'), 'Calca': ('repouso', 'CoxaTras')}
MEIO = {'Calca': 0.05}      # m: até onde vai, do meio do corpo, a parte da forma que é das duas pernas e só entra com as duas
LARGURA = 60.0             # graus: até onde cada pose alcança
OSSOS = {'Camisa': ('Spine2', 'Arm', 'ForeArm'), 'Calca': ('Hips', 'UpLeg', 'Leg')}


def chave(nome, lado): return nome + ('E' if lado == 'Left' else 'D')


def chave_meio(nome): return nome + 'M'


# braço esquerdo em cada pose: quanto a clavícula sobe (graus) e para onde o braço aponta
BRACOS = {'BracoLado': (0, (1, 0, 0.02)), 'BracoAlto': (20, (0.24, 0, 1)), 'BracoFrente': (0, (0.10, -1, 0.0)), 'BracoFrenteAlto': (5, (0.08, -1, 0.85)),
          'BracoLadoAlto': (8, (1, -0.1, 0.95)), 'BracoCruza': (0, (-0.38, -0.85, -0.35)), 'BracoTras': (0, (0.15, 0.7, -0.75)), 'baixo': (0, (0.12, 0, -1))}


def poe(arm, nome, lado):
    """Põe só um lado na pose, ou os dois ('dois'). nome: uma pose, ou (de, para, quanto) no caminho entre duas do braço."""
    from kaya_util import solta_pose, aponta_osso, dobra_osso
    solta_pose(arm)
    for um in (('Left', 'Right') if lado == 'dois' else (lado,)):
        s = 1 if um == 'Left' else -1; A, C = um + 'Arm', um + 'UpLeg'
        if isinstance(nome, tuple) or nome in BRACOS:
            (g0, d0), (g1, d1), t = (BRACOS[nome[0]], BRACOS[nome[1]], nome[2]) if isinstance(nome, tuple) else (BRACOS[nome], BRACOS[nome], 0)
            d0, d1 = (np.array(d, float) / np.linalg.norm(d) for d in (d0, d1)); g = g0 + (g1 - g0) * t; d = d0 + (d1 - d0) * t
            if g: dobra_osso(arm, um + 'Shoulder', (0, 0, 1), g)
            aponta_osso(arm, A, (s * d[0], d[1], d[2]))
        elif nome == 'CoxaFrente': aponta_osso(arm, C, (s * 0.05, -1, -0.03)); dobra_osso(arm, um + 'Leg', (0, 0, -1), 80)
        elif nome == 'CoxaPeito': aponta_osso(arm, C, (s * 0.24, -1, 0.42)); dobra_osso(arm, um + 'Leg', (0, 0.3, -1), 120)
        elif nome == 'CoxaLado': aponta_osso(arm, C, (s * 1.0, 0, -0.95))
        elif nome == 'CoxaTras': aponta_osso(arm, C, (s * 0.02, 0.45, -0.9))
    KR.resolve(arm)


def direcao(arm, peca, lado):
    """A direção do membro nos eixos do repouso, sem o movimento do tronco (ou da bacia)."""
    base, osso, filho = OSSOS[peca]; pb = arm.pose.bones; r0 = arm.data.bones[base].matrix_local.to_3x3(); r1 = pb[base].matrix.to_3x3()
    d = (pb[lado + filho].head - pb[lado + osso].head).normalized()
    return np.array(r0 @ (r1.inverted() @ d))


def nucleo(a, b):
    g = np.degrees(np.arccos(np.clip(np.dot(a, b), -1, 1))); return math.exp(-(g / LARGURA) ** 2)


def tabela(arm, peca, lado):
    """{'formas': [nomes], 'dirs': [direções: formas e depois neutras], 'mat': cru = mat @ núcleo(direção, dirs)}"""
    formas = [n for p, n in FORMAS if p == peca]; dirs = []
    for n in formas + list(NEUTRAS[peca]): poe(arm, n, lado); dirs.append(direcao(arm, peca, lado))
    G = np.array([[nucleo(a, b) for b in dirs] for a in dirs])
    return {'peca': peca, 'lado': lado, 'formas': [chave(n, lado) for n in formas], 'dirs': np.array(dirs), 'mat': np.linalg.inv(G)}


def pesos(tab, d):
    w = np.maximum(tab['mat'] @ np.array([nucleo(d, b) for b in tab['dirs']]), 0); return (w / max(w.sum(), 1e-6))[:len(tab['formas'])]


def aplica(arm, objetos, tabs):
    """Acende as formas de cada objeto para a pose em que o esqueleto está."""
    W = {(t['peca'], t['lado']): pesos(t, direcao(arm, t['peca'], t['lado'])) for t in tabs}; acesas = {}
    for t in tabs: acesas.update(zip(t['formas'], W[t['peca'], t['lado']]))
    for peca in MEIO:           # o gancho é um pano só: a parte do meio entra o tanto que a perna menos levantada pede
        if (peca, 'Left') in W and (peca, 'Right') in W:
            acesas.update(zip([chave_meio(n) for p, n in FORMAS if p == peca], np.minimum(W[peca, 'Left'], W[peca, 'Right'])))
    for o in objetos:
        for nome, v in acesas.items():
            k = o.data.shape_keys.key_blocks.get(nome) if o.data.shape_keys else None
            if k is not None: k.value = float(v)
