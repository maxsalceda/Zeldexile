#!/bin/sh
# Rig -> animações -> FBX e texturas no jogo (em três processos) -> tiras de revisão em Builds/mapinguari.
# Uso: sh tudo.sh [--sem-fbx] [clipes para as tiras]
cd "$(dirname "$0")/../.." || exit 1
B="/e/Steam/steamapps/common/Blender/blender.exe"; O="Builds/mapinguari"; T="Tools/Mapinguari"; mkdir -p "$O"
filtro() { grep -E "\[map\]|Error|Traceback|File \""; }
rm -f $O/mapinguari.blend
"$B" -b --factory-startup --python $T/map_rig.py 2>&1 | grep -E "Error|Traceback|File \"|rig pronto|sem peso"
[ -f $O/mapinguari.blend ] || { echo "rig falhou"; exit 1; }
"$B" -b $O/mapinguari.blend --python $T/map_anima.py -- --sem-fbx 2>&1 | filtro
if [ "$1" = "--sem-fbx" ]; then shift; else
  for g in "parado ignorar notar andar investida virar corte" "corte_volta giro vertical estocada escudada pisao" "raio_carga raio defender ferido atordoado morrer"; do
    "$B" -b $O/mapinguari.blend --python $T/map_anima.py -- $g 2>&1 | grep -E "clipes|Error|Traceback" & done; wait; fi
for g in "$@"; do "$B" -b $O/mapinguari_anim.blend --python $T/map_tiras.py -- $(echo $g | tr , ' ') 2>&1 | grep -E "Error|Traceback" & done; wait
