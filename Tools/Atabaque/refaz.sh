#!/bin/bash
# Refaz o atabaque da ferraria do Jorge (malha e pintura) a partir de Art/Atabaque/atabaque.glb (Meshy). Menos de 1 min.
#   bash Tools/Atabaque/refaz.sh [pasta das provas]
cd "$(dirname "$0")/../.." || exit 1
B=/e/Steam/steamapps/common/Blender/blender.exe
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Atabaque/ata_exporta.py 2>&1 | grep -E "^\[atabaque\]|Error|line "
[ -n "$1" ] && "$B" -b --factory-startup --python-exit-code 1 -P Tools/Atabaque/ata_ve.py -- "$1" 2>&1 | grep -E "Error|line "
ls -la Zeldexile/Assets/Zeldexile/Resources/Models/Props/atabaque*
