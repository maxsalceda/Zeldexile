#!/bin/bash
# Refaz o Couro de vaqueiro, do k53.blend até os arquivos do jogo (~6 min). Use: bash Tools/Kaya/vq_refaz.sh [dobras|monta|pinta|exporta]
# (a etapa por onde começar; sem nada, desde as dobras do gibão). BLENDER pode apontar para outro executável do Blender 3.6.
set -o pipefail
cd "$(dirname "$0")/../.." || exit 1
B="${BLENDER:-/e/Steam/steamapps/common/Blender/blender.exe}"; V=Builds/kaya/vaqueiro; mkdir -p "$V"
de="${1:-dobras}"
bl() { local log="$V/log_$1_${2//\//_}$3.txt"; shift 0; "$B" -b --factory-startup --python-exit-code 1 -P "Tools/Kaya/$1.py" ${2:+-- "${@:2}"} > "$log" 2>&1 || { echo "FALHOU $*"; grep -h "Error\|File \"D" "$log" | tail -5; exit 1; }; grep -h "couro\]\|gibão\]\|vq\]" "$log"; }
falha() { echo "FALHOU $1"; exit 1; }
case "$de" in dobras)
  rm -f $V/dobra_*.npz
  for i in $(seq 0 11); do bl vq_gibao $i/12 & done; wait
  [ "$(ls $V/dobra_*.npz | wc -l)" = 12 ] || falha dobras;;
esac
case "$de" in dobras|monta)
  bl vq_perneira coxas Left & bl vq_perneira coxas Right & wait          # poses da coxa, guardadas enquanto o esqueleto não mudar
  bl vq_gibao & a=$!; bl vq_perneira & b=$!; bl vq_chapeu & c=$!
  wait $a && wait $b && wait $c || falha peças;;
esac
case "$de" in dobras|monta|pinta)
  p=(); for q in gibao perneira chapeu; do python Tools/Kaya/vq_pinta.py $q & p+=($!); bl vq_exporta cobre $q & p+=($!); done
  for q in "${p[@]}"; do wait $q || falha "pintura ou cobertura"; done;;
esac
bl vq_exporta
