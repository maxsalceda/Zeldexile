#!/bin/bash
# Refaz as luvas e as botas do Kaya, do k53.blend e do gibão pronto até os arquivos do jogo (~1 min). Use: bash Tools/Kaya/ex_refaz.sh [monta|pinta|exporta]
# EX_SAIDA e EX_CORES gravam o modelo e as texturas fora de Assets. BLENDER pode apontar para outro executável do Blender 3.6.
set -o pipefail
cd "$(dirname "$0")/../.." || exit 1
B="${BLENDER:-/e/Steam/steamapps/common/Blender/blender.exe}"; E=Builds/kaya/extremos; mkdir -p "$E"; de="${1:-monta}"
bl() { local log="$E/log_$1$2.txt"; "$B" -b --factory-startup --python-exit-code 1 -P "Tools/Kaya/$1.py" ${2:+-- "$2"} > "$log" 2>&1 || { echo "FALHOU $*"; grep -h "Error\|File \"D" "$log" | tail -5; exit 1; }; grep -h "^\[" "$log"; }
espera() { for q in "${p[@]}"; do wait $q || { echo "FALHOU $1"; exit 1; }; done; }
case "$de" in monta) p=(); bl ex_luvas & p+=($!); for t in vaqueiro basico frio; do bl ex_botas $t & p+=($!); done; espera modelos;; esac
case "$de" in monta|pinta) p=(); for t in vaqueiro basico frio; do for q in luvas botas; do python Tools/Kaya/ex_pinta.py ${t}_$q & p+=($!); done; done; espera pintura;; esac
bl ex_exporta
