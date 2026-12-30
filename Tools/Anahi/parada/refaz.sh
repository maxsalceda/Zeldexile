#!/bin/bash
# O parado da Anahi, do original do Mixamo aos arquivos do jogo (10 s). Uso: refaz.sh [original.fbx] [pasta de saida]
cd "$(dirname "$0")/../../.." || exit 1; B="${BLENDER:-/e/Steam/steamapps/common/Blender/blender.exe}"
O="$(cygpath -m "${1:-$HOME/Downloads/Catwalk Idle Twist R.fbx}")"; J="$(cygpath -m "${2:-$PWD/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/Animacoes}")"
"$B" -b --factory-startup --python-exit-code 1 -P Tools/Anahi/parada/par_clipe.py -- "$O" "$J/anahi_parada.fbx" | grep -E "PARADA|Error|Trace"; exit "${PIPESTATUS[0]}"
