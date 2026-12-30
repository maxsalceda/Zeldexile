#!/bin/bash
# Refaz o Traje da Corticeira do Kaya e o deixa no jogo (uns 40 s): bash Tools/Kaya/corticeira/refaz.sh [pasta das fotos] [vistas]
# Precisa de Builds/kaya/k53.blend (bash Tools/Kaya/refaz.sh).
cd "$(dirname "$0")/../../.." || exit 1
B="${BLENDER:-/e/Steam/steamapps/common/Blender/blender.exe}"; L=Builds/kaya/corticeira; D=Tools/Kaya/corticeira; mkdir -p $L
"$B" -b --factory-startup --python-exit-code 1 -P $D/cor_modelo.py > $L/modelo.log 2>&1 || { tail -5 $L/modelo.log; exit 1; }
f=(); for k in peitoral calca botas luvas diadema; do python $D/cor_pinta.py $k > $L/pinta-$k.log 2>&1 & f+=($!); done
for p in "${f[@]}"; do wait "$p" || { cat $L/pinta-*.log; exit 1; }; done
"$B" -b --factory-startup --python-exit-code 1 -P $D/cor_exporta.py -- Zeldexile/Assets/Zeldexile/Resources/Models/Skinned "$@" > $L/exporta.log 2>&1 || { tail -5 $L/exporta.log; exit 1; }
grep -h "\[cor\]\|\[exp\]" $L/modelo.log $L/exporta.log
