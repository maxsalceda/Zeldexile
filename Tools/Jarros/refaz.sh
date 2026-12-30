#!/bin/bash
# Refaz os quatro jarros do acampamento (malhas e pintura) a partir de Art/Jarros/jarros.glb (Meshy). Menos de 1 min.
#   bash Tools/Jarros/refaz.sh [pasta das provas]
cd "$(dirname "$0")/../.." || exit 1
B=/e/Steam/steamapps/common/Blender/blender.exe
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Jarros/jar_exporta.py 2>&1 | grep -E "^\[jarros\]|Error|line "
[ -n "$1" ] && "$B" -b --factory-startup --python-exit-code 1 -P Tools/Jarros/jar_ve.py -- "$1" 2>&1 | grep -E "Error|line "
ls -la Zeldexile/Assets/Zeldexile/Resources/Models/Props/jarros*
