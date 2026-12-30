#!/bin/bash
# Refaz o golpe do cajado do jogo: Animacoes/heroi_cajado_lanca.fbx, _repouso.json e _haste.json
cd "$(dirname "$0")/../.." || exit 1
/e/Steam/steamapps/common/Blender/blender.exe -b --factory-startup --python-exit-code 1 -P Tools/Cajado/caj_lanca.py -- --fbx Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/Animacoes/heroi_cajado_lanca.fbx 2>&1 | grep -E "^CAJ|Error|line "
