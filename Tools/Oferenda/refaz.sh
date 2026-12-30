#!/bin/bash
# Refaz a oferenda da encruzilhada (malha, pintura e pontas dos pavios) a partir de Art/Oferenda/oferenda.glb (Meshy). Cerca de 1 min.
#   bash Tools/Oferenda/refaz.sh [pasta das provas]
cd "$(dirname "$0")/../.." || exit 1
B=/e/Steam/steamapps/common/Blender/blender.exe
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Oferenda/ofe_exporta.py 2>&1 | grep -E "^\[oferenda\]|Error|line "
[ -n "$1" ] && "$B" -b --factory-startup --python-exit-code 1 -P Tools/Oferenda/ofe_ve.py -- "$1" 2>&1 | grep -E "Error|line "
ls -la Zeldexile/Assets/Zeldexile/Resources/Models/Props/oferenda*
