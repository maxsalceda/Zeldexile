#!/bin/bash
# Refaz o curral a partir dos modelos do dono em Art/Curral (Meshy).  bash Tools/Curral/refaz.sh [cavalo] [vaca] [boiadeiro] [sela]
cd "$(dirname "$0")/../.." || exit 1
B="/e/Steam/steamapps/common/Blender/blender.exe"; J=Zeldexile/Assets/Zeldexile/Resources/Models; F='\[cur\]|Error|line '
[ $# -eq 0 ] && set -- cavalo vaca boiadeiro sela
mkdir -p Builds/curral
for n in "$@"; do
  if [ $n = boiadeiro ]; then bash Tools/Curral/rosalino/refaz.sh || exit 1        # malha e pintura próprias, no padrão dos cinco do acampamento
  else
    "$B" -b --factory-startup --python-exit-code 1 -P Tools/Curral/cur_malha.py -- $n 2>&1 | grep -E "$F"
    python Tools/Curral/cur_pinta.py $n || exit 1
  fi
  case $n in
    vaca) "$B" -b Builds/curral/vaca.blend --python-exit-code 1 -P Tools/Curral/cur_bicho.py -- vaca --jogo 2>&1 | grep -E "$F"; cp Builds/curral/vaca_cor.png $J/Skinned/ ;;
    cavalo) "$B" -b Builds/curral/cavalo.blend --python-exit-code 1 -P Tools/Curral/cur_bicho.py -- cavalo --jogo 2>&1 | grep -E "$F"; python Tools/Curral/cur_corda.py ;;
    boiadeiro) "$B" -b Builds/curral/boiadeiro.blend --python-exit-code 1 -P Tools/Curral/cur_boiadeiro.py 2>&1 | grep -E "$F"; MOR_RIG=boiadeiro sh Tools/Moradores/tudo.sh boiadeiro ;;
    sela) "$B" -b Builds/curral/sela.blend --python-exit-code 1 -P Tools/Curral/cur_sela.py 2>&1 | grep -E "$F"; cp Builds/curral/sela_cor.png $J/Props/sela_boiadeiro_cor.png ;;
  esac
done
