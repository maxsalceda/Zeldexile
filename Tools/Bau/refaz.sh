#!/bin/bash
# Refaz o baú do herói (corpo, tampa e pintura) a partir de Art/Bau/bau_do_heroi.glb (Meshy). Cerca de 1 min.
cd "$(dirname "$0")/../.." || exit 1
/e/Steam/steamapps/common/Blender/blender.exe -b --factory-startup --python-exit-code 1 -P Tools/Bau/bau_exporta.py 2>&1 | grep -E "^\[bau\]|Error|line "
ls -la Zeldexile/Assets/Zeldexile/Resources/Models/Props/bau_do_heroi*
