#!/bin/bash
# Troll da Lapa inteiro: rig e texturas -> os catorze movimentos, medidos -> FBX e texturas no jogo -> folhas em Builds/troll.
#   bash Tools/Troll/tudo.sh              refaz tudo, a partir de Art/Meshy/troll_fonte, e põe no jogo
#   bash Tools/Troll/tudo.sh --so-anima   só os movimentos (o rig de Builds/troll/troll.blend fica como está)
#   bash Tools/Troll/tudo.sh --versos     refaz também a lista dos versos (Tools/Troll/versos.json): mede as costas que o jogo mostraria nos catorze movimentos, soma à
#                                         lista e refaz o rig, até não achar mais (uns 16 min). Para quem mudou a malha, a cirurgia do rig ou um movimento (tro_versos.py)
#   TRO_JOGO=<pasta> bash ...             exporta para outra pasta em vez de Resources/Models/Skinned
# Leia a saída: cada movimento diz o que entra no chão, no corpo ou no porrete, quanto o punho dobra e onde o porrete bate.
# As folhas (Builds/troll/folha_<movimento>.jpg) são para abrir e olhar; de perto, `bash Tools/Troll/ve.sh` (ajuda no tro_tiras.py).
cd "$(dirname "$0")/../.." || exit 1
B="/e/Steam/steamapps/common/Blender/blender.exe"; O=Builds/troll; mkdir -p "$O"
f='^\[tro\]|Error|Traceback|line [0-9]'
if [ "$1" = "--versos" ]; then
  V="$O/versos"; mkdir -p "$V"; rm -f Tools/Troll/versos.json "$V"/*
  for volta in 1 2 3 4 5 6; do
    echo "== versos, volta $volta"; "$B" -b --factory-startup --python Tools/Troll/tro_rig.py 2>&1 | grep -E "$f" > "$V/rig.log"; grep -a "virados:\|lâminas\|sem verso\|Error\|Traceback\|line [0-9]" "$V/rig.log" | cut -c1-260
    grep -q "rig pronto" "$V/rig.log" || { echo "o rig falhou: veja $V/rig.log"; exit 1; }
    rm -f "$V"/*.json
    for c in parado cocar notar andar correr ataque_1 ataque_2 ferido atordoado dormir despertar morrer aticar provocar; do
      for k in 0 1; do "$B" -b "$O/troll.blend" --factory-startup --python Tools/Troll/tro_versos.py -- $c --parte $k/2 --saida "$V/$c-$k.json" 2>&1 | grep -E "poses, preto|Error|Traceback|line [0-9]" & done
    done; wait
    "$B" -b --factory-startup --python Tools/Troll/tro_versos.py -- --junta "$V"/*.json 2>&1 | grep -E "^\[versos\]|Error|Traceback" | tee "$V/junta.log"
    grep -q "novos 0$" "$V/junta.log" && break
  done
  grep -q "novos 0$" "$V/junta.log" || { echo "a lista dos versos ainda crescia depois de 6 voltas: rode de novo"; exit 1; }
elif [ "$1" != "--so-anima" ]; then "$B" -b --factory-startup --python Tools/Troll/tro_rig.py 2>&1 | grep -E "$f"; fi
[ -f "$O/troll.blend" ] || { echo "falta $O/troll.blend: rode sem --so-anima"; exit 1; }
# os movimentos em quatro partes ao mesmo tempo; a que tem 'parado' também exporta o modelo e as texturas
for g in "parado cocar notar andar" "correr ataque_1 ataque_2 ferido provocar" "atordoado dormir despertar morrer" "aticar"; do
  "$B" -b "$O/troll.blend" --factory-startup --python Tools/Troll/tro_anima.py -- $g --mede 2>&1 | grep -E "$f" | grep -v "casco do porrete\|bocas fechadas" &
done; wait
for g in "parado cocar notar aticar" "andar correr ataque_1 provocar" "ataque_2 ferido atordoado" "dormir despertar morrer"; do
  for c in $g; do bash Tools/Troll/ve.sh $c --n 8 --vistas ladoD,frente,q34 --res 330 --cols 8 | grep -E "Error|Traceback" & done; wait
done
J="${TRO_JOGO:-Zeldexile/Assets/Zeldexile/Resources/Models/Skinned}"; ls -la "$J"/troll* "$J"/Animacoes/troll_*
