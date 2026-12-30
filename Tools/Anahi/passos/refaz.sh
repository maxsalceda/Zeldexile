#!/bin/bash
# Os passos próprios da Anahí (arrancar, parar, virar), do andar e da pose parada dela aos arquivos do jogo. Uso: refaz.sh [pasta de saída]
cd "$(dirname "$0")/../../.." || exit 1; R="$(cygpath -m "$PWD")"; B="${BLENDER:-/e/Steam/steamapps/common/Blender/blender.exe}"; J="$R/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/Animacoes"
export PASSOS="${PASSOS:-$R/Builds/anahi/passos}" PYTHONIOENCODING=utf-8 PYTHONDONTWRITEBYTECODE=1; mkdir -p "$PASSOS/clipes"; T=Tools/Anahi/passos
cp "$J"/anahi_{andar,parada}.fbx "$J"/anahi_{andar,parada}_repouso.json "$PASSOS/clipes/"; cp Builds/anahi/anahi_ossos.blend "$PASSOS/corpo.blend"
"$B" -b --factory-startup --python-exit-code 1 -P $T/tira.py -- "$PASSOS" | grep -E "Error|line " & "$B" -b --factory-startup --python-exit-code 1 -P $T/rep.py -- "$PASSOS" | grep -E "Error|line " & wait
python $T/gera.py || exit 1
"$B" -b --factory-startup --python-exit-code 1 -P $T/exporta.py -- "$PASSOS" "$(cygpath -m "${1:-$J}")" | grep -E "PASSOS|Error|line "; exit "${PIPESTATUS[0]}"
