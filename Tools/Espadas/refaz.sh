#!/bin/bash
# Refaz a malha da Jura de Guaraci a partir de Art/Espadas/jura_de_guaraci.glb (Meshy). Uns 30 s.
cd "$(dirname "$0")/../.." || exit 1
/e/Steam/steamapps/common/Blender/blender.exe -b --factory-startup --python-exit-code 1 -P Tools/Espadas/jura_exporta.py 2>&1 | grep -E "^\[jura\]|Error|line "
ls -la Zeldexile/Assets/Zeldexile/Resources/Models/Props/jura_de_guaraci.bytes
