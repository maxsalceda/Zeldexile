#!/bin/bash
# Refaz as árvores modeladas do vale a partir dos modelos do dono (Meshy) em Art/Arvores. Uns 8 min; um modelo de cada vez na leitura, por causa da memória.
#   bash Tools/Arvores/modelos/refaz.sh [pasta de trabalho] [nomes, ex.: m03 m16]     SO_JUNTA=1: só junta o que já está na pasta de trabalho
# Prova no Blender: blender -b -P Tools/Arvores/modelos/arv_ve.py -- <nome> <pasta de trabalho> <foto> [nível 0..4] [ângulos]
cd "$(dirname "$0")/../../.." || exit 1; W=${1:-Builds/arvores/w}; mkdir -p "$W"; W=$(cygpath -m "$(realpath "$W")"); shift; export PYTHONIOENCODING=utf8
bl() { /e/Steam/steamapps/common/Blender/blender.exe -b --factory-startup --python-exit-code 1 -P Tools/Arvores/modelos/arv_lenho.py -- "$1" "$W" 2>&1 | grep -E "triâng|Error|line "; }
export -f bl; export W
if [ -z "$SO_JUNTA" ]; then
  python - "$W" "$@" <<'P' > "$W/fila.txt"
import sys; sys.path.insert(0, 'Tools/Arvores/modelos'); from arv_lista import MODELOS, PASTA
for n, d in MODELOS.items():
    if not sys.argv[2:] or n in sys.argv[2:]: print(n, PASTA + d['arq'], d.get('de', '-'))
P
  while read -r n arq de; do [ "$de" = - ] || continue; python Tools/Arvores/modelos/arv_le.py $n "Art/Arvores/$arq.glb" "$W" && python Tools/Arvores/modelos/arv_folha.py $n "$W" || exit 1; done < <(tr -d '\r' < "$W/fila.txt")
  tr -d '\r' < "$W/fila.txt" | cut -d' ' -f1 | xargs -P 2 -I{} bash -c 'bl {}'
fi
python Tools/Arvores/modelos/arv_junta.py "$W"
