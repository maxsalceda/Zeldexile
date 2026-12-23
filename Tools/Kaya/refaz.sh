#!/bin/bash
# Refaz o Kaya da soldagem das mãos até os arquivos do jogo (de 12 a 16 min desde bordas, ~10 desde formas). Use: bash Tools/Kaya/refaz.sh [maos|bordas|ossos|formas|recuo|exporta] [sem_exportar]
# (a etapa por onde começar; sem nada, desde as mãos). BLENDER pode apontar para outro executável do Blender 3.6.
set -o pipefail
cd "$(dirname "$0")/../.." || exit 1
B="${BLENDER:-/e/Steam/steamapps/common/Blender/blender.exe}"
de="${1:-maos}"
bl() { "$B" -b --factory-startup --python-exit-code 1 -P "Tools/Kaya/$1" "${@:2}" > "Builds/kaya/log_${1%.py}${3//\//_}.txt" 2>&1 || { echo "FALHOU $*"; grep -h "Error\|File \"D" "Builds/kaya/log_${1%.py}${3//\//_}.txt" | tail -5; exit 1; }; }
py() { python "Tools/Kaya/$1" | tail -1 || { echo "FALHOU $1"; exit 1; }; }
case "$de" in maos) bl k51b_maos.py; py k51c_pinta_maos.py;; esac
case "$de" in maos|bordas) bl k51d_bordas.py; py k51e_pinta_bordas.py; python Tools/Kaya/kaya_correia.py;; esac
case "$de" in maos|bordas|ossos) bl k52_esqueleto.py;; esac
case "$de" in maos|bordas|ossos|formas)
  rm -f Builds/kaya/k52_forma_*.npz
  for q in $(seq 0 14); do bl k52d_corretivos.py -- $q/15 & done; wait
  [ "$(ls Builds/kaya/k52_forma_*.npz | wc -l)" = 15 ] || { echo "FALHOU k52d"; exit 1; }
  bl k52d_corretivos.py -- junta;;
esac
case "$de" in maos|bordas|ossos|formas|recuo) bl k52e_solta.py; py kaya_camisa.py; bl k52e_solta.py -- camisa;; esac
case "$de" in maos|bordas|ossos|formas|recuo)
  rm -f Builds/kaya/k52_recuo_[0-9].npz
  for q in 0 1 2 3 4 5; do bl k52b_recuo.py -- $q/6 & done; wait
  [ "$(ls Builds/kaya/k52_recuo_[0-9].npz | wc -l)" = 6 ] || { echo "FALHOU k52b"; exit 1; }
  bl k52b_recuo.py -- junta
  rm -f Builds/kaya/k52_axila_*.npz
  for q in "frente fletido" "cruzado baixo" "guarda dobrado" "corrida torcido" "estendido repouso" "p_bracos-acima-170 p_mao-nuca"; do bl k52c_axila.py -- $q & done; wait
  bl k52c_axila.py -- junta; bl k52b_recuo.py -- junta axila;;
esac
[ "$2" = sem_exportar ] && { echo "parou antes de exportar"; exit 0; }
bl k51f_corpo.py; py k51g_pinta_corpo.py; py k51h_pinta_sola.py
bl k53_exporta.py; py k54_texturas.py; py k55_rosto.py
grep -h "k53\] kaya.fbx" Builds/kaya/log_k53_exporta.txt; echo "Kaya refeito. As armaduras nascem do k53.blend: rode também Tools/Kaya/vq_refaz.sh"
