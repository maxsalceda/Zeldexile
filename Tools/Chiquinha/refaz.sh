#!/bin/bash
# Refaz a tenda da Chiquinha (malha e pintura) a partir de Art/Chiquinha/tenda.glb (Meshy). Uns 4 min, quase tudo em assar a pintura.
#   bash Tools/Chiquinha/refaz.sh [pasta das provas]
# O corpo dela é dos moradores: sh Tools/Moradores/tudo.sh chiquinha
cd "$(dirname "$0")/../.." || exit 1
B=/e/Steam/steamapps/common/Blender/blender.exe
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Chiquinha/chi_tenda.py 2>&1 | grep -E "^\[tenda\]|Error|line "
[ -n "$1" ] && "$B" -b --factory-startup --python-exit-code 1 -P Tools/Chiquinha/chi_ve.py -- "$1" 2>&1 | grep -E "Error|line "
ls -la Zeldexile/Assets/Zeldexile/Resources/Models/Props/tenda_trancadeira*
