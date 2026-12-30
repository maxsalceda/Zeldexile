#!/bin/bash
# Refaz a Luzia, a primeira pessoa sobre o corpo base (menos de 2 min): bash Tools/CorpoBase/refaz_luzia.sh [etapa]
# Sem etapa, tudo. Com uma, a partir dela: rosto, pinta, monta, cabelo, roupas, tinta, exporta. Grava em Builds/corpobase/luzia/jogo; só depois do sim do dono, LUZIA_PARA=jogo grava nos recursos do jogo.
# Precisa de Builds/corpobase/mulher.blend, mulher_pronto.blend e cabeca.npz (refaz.sh) e de Builds/anahi/a30.npz, a31.npz e a58_rosto.npz, que só são lidos.
set -e
cd "$(dirname "$0")/../.."
B="${BLENDER:-/e/Steam/steamapps/common/Blender/blender.exe}"; export OPENBLAS_NUM_THREADS=4
roda() { "$B" -b --factory-startup --python-exit-code 1 -P "Tools/CorpoBase/$1.py" -- "${@:2}" 2>&1 | grep -E '^\[lz|Traceback|  File|Assert' || true; test "${PIPESTATUS[0]}" = 0; }
mkdir -p Builds/corpobase/luzia/tex
E="${1:-rosto}"; vai=0
for e in rosto pinta monta cabelo roupas tinta exporta; do
  [ "$e" = "$E" ] && vai=1; [ $vai = 1 ] || continue
  case $e in
    rosto) roda lz10_rosto ;; pinta) python Tools/CorpoBase/lz20_pinta.py ;; monta) roda lz30_monta ;; cabelo) roda lz40_cabelo ;;
    roupas) roda lz50_roupas ;; tinta) python Tools/CorpoBase/lz55_tinta.py ;; exporta) roda lz60_exporta ${LUZIA_PARA:+"$LUZIA_PARA"} ;;
  esac
done
[ $vai = 1 ] || { echo "etapa desconhecida: $E"; exit 1; }
