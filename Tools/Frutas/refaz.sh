#!/bin/bash
# Refaz as dez frutas (malhas e pintura) a partir de Art/Frutas/frutas.glb (Meshy). Menos de 1 min. Com um caminho .png, salva também <foto>-lado e <foto>-cima.
cd "$(dirname "$0")/../.." || exit 1
/e/Steam/steamapps/common/Blender/blender.exe -b --factory-startup --python-exit-code 1 -P Tools/Frutas/frutas_exporta.py -- ${1:+"$(cygpath -am "$1")"} 2>&1 | grep -E "^\[frutas\]|Error|line "
ls -la Zeldexile/Assets/Zeldexile/Resources/Models/Props/frutas*
