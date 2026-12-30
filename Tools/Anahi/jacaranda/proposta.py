"""Proposta em 3D do Traje do Jacarandá (bruxa) sobre o corpo da Anahí (só para aprovar o desenho; não vai para o jogo).
As ferramentas de desenho são as de Tools/Anahi/corticeira/proposta.py; aqui mudam as cores e o traje.
blender -b --factory-startup Builds/anahi/a53.blend -P Tools/Anahi/jacaranda/proposta.py -- pasta [vistas]"""
import os
AQUI = os.path.dirname(os.path.abspath(__file__)); fonte = open(AQUI + '/../corticeira/proposta.py', encoding='utf-8').read()
antes, depois = fonte.split("exec(open("); depois = depois[depois.index('\n'):]
exec(antes)
M.update(vinho=mat('vinho', '2b2a6b', brilho=.05), noite=mat('noite', '1d1c44', brilho=.05), carmim=mat('carmim', '6a3fb0', brilho=.04), marfim=mat('marfim', '9d84dc'),
         ouro=mat('ouro', 'c3cbf0', sombra=.5, tom=(.72, .70, 1), brilho=.45), gema=mat('gema', '3f8df0', brilho=.8), sola=mat('sola', '14132e'), meia=mat('meia', '5b3626', sombra=.62, tom=(1, .82, .85)), meia2=mat('meia2', '43261c'), aba=mat('aba', '6a3fb0'))
CARM[:] = [np.array(lin(h)) for h in ('2f2272', '6d43c2', 'a98bf0')]; MARF[:] = [np.array(lin(h)) for h in ('3c4fb0', '6f8ff0', 'b9c8ff')]
exec(open(AQUI + '/desenho.py', encoding='utf-8').read())
troca = [(".84, 1.84, 1000", ".905, 2.06, 1150"), ("rosto=(22, 1.52, .42", "chapeu=(28, 1.66, .74, 1000), chapeu2=(205, 1.66, .74, 1000), rosto=(12, 1.55, .50"), ("quadril=(28, .80, .75", "fenda=(40, .76, .66"), ("pes=(35, .30, .70", "pes=(62, .20, .60")]
for a, b in troca: assert a in depois, a; depois = depois.replace(a, b)
exec(depois)
