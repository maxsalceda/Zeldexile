#!/bin/sh
# Esculpe as peças pedidas (ou todas), quatro por vez, e monta a folha de revisão. Uso: sh tudo.sh [-r] [nomes]
cd "$(dirname "$0")" || exit 1
B="/e/Steam/steamapps/common/Blender/blender.exe"; R=; [ "$1" = -r ] && { R=rapido; shift; }
N=${*:-guardia onca capivara coruja cabeca mao coluna tambor muro poco arcada altar torre arcos arco agulha batel}
export B R; export OPENBLAS_NUM_THREADS=3
um() { "$B" -b --python esculpir.py -- "$1" $R 2>&1 | grep -E '\[esc\]|Error|Traceback|File "'; }
i=0; for n in $N; do um "$n" & i=$((i+1)); [ $((i % 4)) = 0 ] && wait; done; wait
python folha.py $N
