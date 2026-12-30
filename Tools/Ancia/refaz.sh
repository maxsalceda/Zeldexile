#!/bin/bash
# Refaz a Árvore Anciã do vale a partir de Art/ArvoreAncia/umbrella_crown_tree.glb (Meshy): separa, reduz, assa e junta. Menos de 3 min.
#   bash Tools/Ancia/refaz.sh [pasta de trabalho] [pasta de prova em vez do jogo]
# Prova no Blender: blender -b -P Tools/Ancia/an_ve.py -- <pasta de prova> <pasta das fotos> [nível de 0 a 3]
cd "$(dirname "$0")/../.." || exit 1; W=${1:-$(cygpath -m "$(mktemp -d)")}; mkdir -p "$W"; export PYTHONIOENCODING=utf8
bl() { local s=$1; shift; /e/Steam/steamapps/common/Blender/blender.exe -b --factory-startup --python-exit-code 1 -P Tools/Ancia/$s.py -- "$@" 2>&1 | grep -E "^\[|Error|line "; }
if [ -z "$SO_JUNTA" ]; then
  python Tools/Ancia/an_separa.py Art/ArvoreAncia/umbrella_crown_tree.glb "$W" || exit 1
  for j in 0 1 2 3 4 5; do bl an_reduz "$W" fatia$j 55000 & done
  bl an_miolo "$W" & { bl an_reduz "$W" madeira 64000; bl an_madeira "$W"; } & wait
fi
python Tools/Ancia/an_junta.py "$W" $2 || exit 1
python Tools/Ancia/an_solo.py $2 $2     # o solo rompido segue o corte da madeira no chão: refazer sempre depois dela (sozinho, 1 min)
