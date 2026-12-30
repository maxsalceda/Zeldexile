#!/bin/bash
# Refaz a malha e a pintura do Rosalino a partir do modelo do dono (Art/Curral/boiadero.glb), uns 12 min.
#   bash Tools/Curral/rosalino/refaz.sh [de]     de = tudo (padrão) | malha | pinta: começa daí, com o que já está em Builds/curral/rosalino
# Sai Builds/curral/boiadeiro.blend e boiadeiro_cor.png (4096x2048), que cur_boiadeiro.py leva ao esqueleto. Não grava nada no jogo.
set -e; A="$(cd "$(dirname "$0")" && { pwd -W 2>/dev/null || pwd; })"; R="$(cd "$A/../../.." && { pwd -W 2>/dev/null || pwd; })"; B="${BLENDER:-/e/Steam/steamapps/common/Blender/blender.exe}"; export PYTHONUTF8=1
S="$R/Builds/curral/rosalino"; mkdir -p "$S"; cd "$S"; de=${1:-tudo}
b() { "$B" -b --factory-startup --python-exit-code 1 -P "$A/$1.py" -- "${@:2}" > "$1.log" 2>&1 || { grep -E "Error|line [0-9]" "$1.log"; exit 1; }; grep -E "^\[(ros|uv|assa)\]" "$1.log" || true; }
p() { python "$A/$1.py" > "$1.log" 2>&1 || { tail -5 "$1.log"; exit 1; }; echo "[$1] pronto"; }
if [ $de = tudo ]; then rm -f R3.npy; b extrai "$S"; p rotula1; p rotula2; p rotula3; p relevo; fi
if [ $de != pinta ]; then b malha "$S" 46000; b planifica "$S"; b assa "$S"; fi
p pinta; cp boiadeiro_cor.png "$R/Builds/curral/boiadeiro_cor.png"; b fecha "$S" "$R"; echo "[ros] Builds/curral/boiadeiro.blend"
