#!/bin/bash
# Refaz o Sereno a partir de Art/Cachorro/sereno.glb (Meshy).  bash Tools/Cachorro/refaz.sh [malha]   ('malha': também a malha e a pintura; sem isso, só esqueleto e movimentos)
# Os 24 movimentos saem de quatro Blender ao mesmo tempo (uns 30 s). A mente que os usa: Domain/DogMind.cs, com as mesmas durações em Tests/EditMode/DogTests.cs.
cd "$(dirname "$0")/../.." || exit 1
B="/e/Steam/steamapps/common/Blender/blender.exe"; R=$(cygpath -m "$PWD"); J=Zeldexile/Assets/Zeldexile/Resources/Models/Skinned; F='\[cur\]|\[cao\]|Error|line '
mkdir -p Builds/cachorro
if [ "$1" = malha ] || [ ! -e Builds/cachorro/cachorro.blend ]; then
  "$B" -b --factory-startup --python-exit-code 1 -P Tools/Curral/cur_malha.py -- cachorro 2>&1 | grep -E "$F"
  python Tools/Curral/cur_pinta.py cachorro || exit 1
fi
i=0
for g in parado,sentado,sentar,levantar_s,girar,pata deitar,deitado,levantar_d,andar,trotar,correr,brincar dormir,acordar,pular,rolar,latir cocar,sacudir,farejar,pegar,largar,carinho; do
  i=$((i+1)); m=; [ $i = 1 ] && m=--malha; mkdir -p Builds/cachorro/s$i
  CAO_SAIDA="$R/Builds/cachorro/s$i" CAO_BLEND="$R/Builds/cachorro/g$i.blend" "$B" -b "$R/Builds/cachorro/cachorro.blend" --python-exit-code 1 -P Tools/Cachorro/cao_rig.py -- --prova $g --jogo $m 2>&1 | grep -E "$F" &
done; wait
cp Builds/cachorro/s1/cachorro_cores.txt Builds/cachorro/; python Tools/Cachorro/cao_cores.py && cp Builds/cachorro/cachorro_cor.png $J/
