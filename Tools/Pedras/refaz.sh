#!/bin/bash
# Refaz as pedras do vale a partir de Art/Pedras (Meshy): separa, limpa, reduz, assa e junta. Menos de 1 min.
#   bash Tools/Pedras/refaz.sh [pasta de trabalho] [pasta de prova em vez do jogo]
cd "$(dirname "$0")/../.." || exit 1; W=${1:-$(cygpath -m "$(mktemp -d)")}; mkdir -p "$W"
um() { /e/Steam/steamapps/common/Blender/blender.exe -b --factory-startup --python-exit-code 1 -P Tools/Pedras/ped_faz.py -- "$@" 2>&1 | grep -E "^\[pedra\]|Error|line "; }
for c in monolitos macico trio degraus; do um $c "$W" & done
um soltas "$W" solta_0 solta_1 solta_2 solta_3 solta_4 & um soltas "$W" solta_5 solta_6 solta_7 solta_8 & um soltas "$W" solta_9 solta_10 solta_11 solta_12 & wait
python Tools/Pedras/ped_junta.py "$W" $2
