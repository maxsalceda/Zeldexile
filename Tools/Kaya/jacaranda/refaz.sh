#!/bin/bash
# Refaz o Traje do Jacarandá do Kaya e o deixa no jogo (uns 80 s): bash Tools/Kaya/jacaranda/refaz.sh [--so-pinta] [pasta das fotos] [vistas]
# Precisa de Builds/kaya/k53.blend (bash Tools/Kaya/refaz.sh).
cd "$(dirname "$0")/../../.." || exit 1
B="${BLENDER:-/e/Steam/steamapps/common/Blender/blender.exe}"; L=Builds/kaya/jacaranda; D=Tools/Kaya/jacaranda; mkdir -p $L
[ "$1" = --so-pinta ] && { shift; P=1; }        # as malhas já estão feitas: só pinta e exporta (uns 25 s)
[ -n "$P" ] || "$B" -b --factory-startup --python-exit-code 1 -P $D/jac_modelo.py > $L/modelo.log 2>&1 || { tail -5 $L/modelo.log; exit 1; }
f=(); for k in peitoral calca botas luvas chapeu; do python $D/jac_pinta.py $k > $L/pinta-$k.log 2>&1 & f+=($!); done
for p in "${f[@]}"; do wait "$p" || { cat $L/pinta-*.log; exit 1; }; done
"$B" -b --factory-startup --python-exit-code 1 -P $D/jac_exporta.py -- "${DESTINO:-Zeldexile/Assets/Zeldexile/Resources/Models/Skinned}" "$@" > $L/exporta.log 2>&1 || { tail -5 $L/exporta.log; exit 1; }
grep -h "\[cor\]\|\[exp\]" $L/modelo.log $L/exporta.log
