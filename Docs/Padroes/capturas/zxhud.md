# `-zxhud`: HUD

Para mudanças na HUD (mapa redondo com o caminho do sol e a temperatura, círculos dos dois frascos, barras de saúde, mana e vigor), rode com `-zxhud`: o jogo salva
`<nome>-1` (herói inteiro), `<nome>-2` (depois de um golpe, com mana gasta e as antigas teclas de runa apertadas à toa), `<nome>-3` (no meio de um gole de cada
frasco), `<nome>-4` (tela de Teclas aberta), `<nome>-5` (outros dois frascos), `<nome>-6` e `-7` (lugar da esquerda vazio e a
Garrafa do Saci à direita), `<nome>-8` (a bolsa na aba Vídeo), `<nome>-9` (noite da Lua de Sangue: pouca vida, vigor esgotado, quase sem mana) e `<nome>-10` (entardecer, escudo de energia e
vida dourada); sai com código 1 se um lugar vazio beber ou se a Garrafa do Saci não der velocidade ou se uma antiga tecla de runa (1 a 4, LT, direcional para os lados) fizer algo. O fôlego aparece em `-zxlago -zxparte mergulho`.
As peças de bronze (`Resources/UI/bronze.png`) se refazem com `bash Tools/HUD/pintar.sh`; os lugares delas estão também em `UI/BronzeSheet.cs`.
