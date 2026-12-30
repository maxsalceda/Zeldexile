"""Proposta em 3D do Traje do Jacarandá do Kaya (mago), par do da Anahí. Só para aprovar o desenho; não vai para o jogo.
As ferramentas de desenho e a troca de corpo são as de Tools/Kaya/corticeira/proposta.py; aqui mudam as cores e o traje.
blender -b --factory-startup Builds/kaya/k53.blend -P Tools/Kaya/jacaranda/proposta.py -- pasta [vistas]"""
import os
AQUI_J = os.path.dirname(os.path.abspath(__file__)); f_ = open(AQUI_J + '/../corticeira/proposta.py', encoding='utf-8').read()
f_ = f_.replace("os.path.dirname(os.path.abspath(__file__))", repr(AQUI_J + '/../corticeira')).replace("exec(antes)\n", "exec(antes)\nexec(CORES)\n").replace("AQUI + '/desenho.py'", "AQUI_J + '/desenho.py'")
f_ = f_.replace("exec(resto)", "resto = resto.replace('.875, 1.90, 1000', '.98, 2.24, 1150').replace('QUAD = dict(', 'QUAD = dict(chapeu=(24, 1.80, .80, 1000), manto=(180, 1.36, .84, 1000), cinto=(-28, .98, .72, 1000), bota=(48, .24, .62, 1000), ')\nexec(resto)")
CORES = """
M.update(vinho=mat('vinho', '26275f', brilho=.05), noite=mat('noite', '17172f', brilho=.05), carmim=mat('carmim', '5b36a3', brilho=.04), marfim=mat('marfim', '8f78d6'), aba=mat('aba', '5b36a3'), couro=mat('couro', '15142b', brilho=.06),
         ouro=mat('ouro', 'c3cbf0', sombra=.5, tom=(.72, .70, 1), brilho=.45), gema=mat('gema', '3f8df0', brilho=.8), sola=mat('sola', '10101f'))
CARM[:] = [np.array(lin(h)) for h in ('1b1c4a', '3a2f8c', '7d5ad0')]; MARF[:] = [np.array(lin(h)) for h in ('4a2f96', '7a58d2', 'a98bf0')]
"""
exec(f_)
