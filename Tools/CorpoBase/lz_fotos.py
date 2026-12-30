"""Folha do rosto da Luzia, com formas: blender -b -P lz_fotos.py -- pasta saida.png lado "nome=peso|giro|zc|zh|olharx|olhary" ... (o mesmo de Tools/Anahi/rosto_fotos.py, em outra pasta)"""
import sys; sys.path.insert(0, 'D:/19 - Zeldexile/Tools/Anahi')
import an_util as A
i = sys.argv.index('--'); A.OUT = sys.argv.pop(i + 1); exec(compile(open('D:/19 - Zeldexile/Tools/Anahi/rosto_fotos.py', encoding='utf-8').read(), 'rosto_fotos.py', 'exec'))
