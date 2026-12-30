#!/bin/sh
# Refaz os corpos dos moradores (três por vez). Uso: sh tudo.sh [nome ...]
B="/e/Steam/steamapps/common/Blender/blender.exe"; D="$(cygpath -m "$(dirname "$0")")"
[ $# -eq 0 ] && set -- zefa jurema damiao bento raimundo halina hideo tico tiao cida matinta justino carmem jorge cosme boiadeiro chiquinha
while [ $# -gt 0 ]; do
  for n in $1 $2 $3; do "$B" -b --python "$D/mor_corpo.py" -- $n 2>&1 | grep -E "\[cor\]|\[face\]|\[ros\].*(corte|pontes)|Error|Traceback|File \"" & done; wait
  shift; [ $# -gt 0 ] && shift; [ $# -gt 0 ] && shift
done
