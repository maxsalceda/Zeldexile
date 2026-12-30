"""Prepara as trajetórias do curta a partir da marcação dos atores do trailer."""
from pathlib import Path
import re

DIR=Path(__file__).resolve().parent
# Distância focal e altura do centro variam por tomada. Os valores de campo aqui
# são horizontais no filme pronto, pois o sensor do jogo estará de lado.
# Segundos gravados, campo ajustado (ou fator), deslocamento da mira em metros.
KAYA={
    'presas':(1.52,.997,-.055),
    'olhar':(1.02,.99,-.04),
    'impacto':(2.1,.78,-.16),
    'gumes':(1.96,1.27,-.15),
    'sentinela':(2.98,1.07,-.14),
    'toca':(4.32,1.30,-.18),
    'revida':(2.68,1.34,-.15),
    'rufar':(1.54,.92,-.21),
    'legiao':(2.66,1.3,-1),
    'botas':(1.92,1.22,-.12),
    'muralha':(3.45,1.25,-.11),
    'daflecha':(1.84,1.06,-.14),
    'choque':(2.33,1.15,-.16),
    'colosso':(2.51,.83,-.48),
    'ceifador':(2.85,1.05,-.28),
    'arremate':(2.12,.95,.32),
    'iris':(2.06,.93,-.20),
    'lume':(2.45,.95,-.11),
    'vertigem':(2.91,1.12,0),
    'prisma':(2.36,1,-.33)
}
ANAHI={
    'astros':(3.88,.82,8),
    'lago':(3.86,.81,5),
    'vigia':(1.84,1.03,-.041),
    'armadilha':(1.52,1.26,-.18),
    'salto':(3.5,1.07,-.08),
    'bicada':(2.24,1.26,-.16),
    'presa':(1.47,1,-.06),
    'gancho':(1.68,1.29,-.17),
    'enxame':(2.94,1.16,-.21),
    'flecheira':(2.64,1.04,-.13),
    'fogo':(2.18,1.05,-.02),
    'frente':(2.81,1.31,-.13)
}
# Novos percursos para o formato 9:16. As duas bordas laterais devem conter
# as pontas das armas, os rostos e a primeira fileira quando ela se aproxima.
NEW={
'legiao':"""k 0 451 27.8 390 455 ~0.2 415 50 7
k 1.32 455 18.7 390 455 ~0.5 405 57 0
k 2.66 456 ~1.35 389 455 ~0.95 400 58 -4""",
'muralha':"""k 0 1.21 1.1 -3.71 0.84 0.98 2.8 41 4 4.3
k 1.95 0.84 2.39 -3.69 0.78 0.93 4.55 46 0 7
k 3.45 0.82 1.48 -3.25 0.74 0.99 2.3 44 -2 5.1""",
'gumes':"""k 0 -2.28 0.58 3.53 0 1.32 0.22 45 3
k 1.0 -2.72 0.79 3.24 0 1.18 0.11 51 0
k 1.96 -3.2 0.73 3.04 0 1.14 0.29 55 -3""",
'toca':"""k 0 -1.49 1.61 4.21 0 1.25 -0.2 42 4
k 2.4 -1.96 1.86 4.04 0 1.15 0 49 -2
k 4.32 -1.34 1.39 4.13 0 1.19 0 45 -3""",
'revida':"""k 0 -2.8 1.47 3.53 0.03 1.12 0 44 3
k 2.7 -3.35 1.63 2.71 0.1 1.06 0 49 -3""",
'botas':"""k 0 456.45 ~0.64 399.42 456.35 ~0.82 402.25 42 3 2.95
k 1.05 456.66 ~0.47 394.95 456.3 ~0.81 397.82 39 -1 2.78
k 1.92 456.8 ~0.71 390.9 456.42 ~0.86 393 46 -4 2.35""",
'colosso':"""k 0 1.03 0.46 -3.71 0.36 2.43 3.36 35 -4 7
k 1.29 0.95 0.69 -3.03 0.26 2.73 4.44 39 1 7
k 2.51 1.65 0.39 -2.99 0.29 2.24 4.03 43 3 6""",
'ceifador':"""k 0 9.48 1.5 -4.2 0 2.38 -2.43 46 -3
k 2.85 7.6 0.84 -8.98 0 2.02 -2.63 47 4""",
'choque':"""k 0 1.78 0.81 -2.37 0 0.86 1.9 46 -3
k 1.32 3.24 0.65 -1.15 0 1.01 1.14 57 4
k 2.33 3.55 0.5 0.94 0 0.96 0.91 59 6""",
'astros':"""k 0 564 113 789 494 13 542 51 4
k 2.1 532 78 748 523 12 521 46 0
k 3.88 496 52 704 540 14 462 44 -2""",
'frente':"""k 0 1.93 0.58 4.55 0.71 0.95 0.05 39 -4
k 1.41 0.9 0.72 3.98 0.66 1.02 0.16 39 0
k 2.81 0.41 0.84 3.67 0.64 1.13 0.13 41 4""",
'gancho':"""k 0 3.14 0.67 -0.29 0 0.82 0 51 -3
k 1.68 3.27 0.46 -1.17 0 0.87 0 49 1""",
'armadilha':"""k 0 2.09 1.28 -1.79 0 0.79 -0.43 41 -3
k 1.52 2.49 1.04 -1.33 0 0.76 -0.84 47 1""",
'bicada':"""k 0 1.08 0.64 -1.31 0.06 1.02 2.5 40 -2
k 1.32 2.21 0.94 -1.13 0 0.9 1.24 53 3
k 2.24 2.6 0.87 -0.22 0 0.98 0.72 54 3"""
}

def write(actor,shots):
    src=(DIR.parent/'Cerco'/f'{actor}.txt').read_text(encoding='utf-8-sig')
    scenes={x.split()[1]:x.splitlines()[1:] for x in re.split(r'(?m)(?=^cena )',src) if x.startswith('cena ')}
    result=['# Exzel. Curta vertical, filmado com o eixo da lente girado 90 graus.']
    for name,(duration,coef,height) in shots.items():
        result+=['',f'cena {name} {duration}']
        src=[s for s in scenes[name] if s.strip() and not s.startswith('#')]
        if name in NEW:
            src=[s for s in src if not s.startswith('k ')]+NEW[name].splitlines()
        for line in src:
            if line.startswith('k '):
                w=line.split()
                if len(w)==9: w.append('0')
                w[9]=f'{90+float(w[9]):g}'
                if name not in NEW:
                    w[8]=f'{float(w[8])*coef:.3f}'
                    relative='~' if w[6].startswith('~') else ''
                    w[6]=relative+f'{float(w[6].lstrip("~"))+height:.3f}'
                line=' '.join(w)
            if name=='legiao' and line.startswith('horda '): line='horda 455 409 90 16 180 10'
            result.append(line)
    (DIR/f'{actor}.txt').write_text('\n'.join(result)+'\n',encoding='utf-8')

if __name__=='__main__':
    write('kaya',KAYA)
    write('anahi',ANAHI)
