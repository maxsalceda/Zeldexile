# Monta uma pessoa fora do jogo e tira o retrato dela: bash retrato.sh <nome> [folhas...]   (volta expressao perto; SEM_MONTAR=1 só fotografa; PASTA=onde)
cd "$(dirname "$0")/../../.."; R="$(pwd -W)"; n=$1; shift; P="${PASTA:-$R/Builds/vis/rostos/$n}"; mkdir -p "$P"; B=/e/Steam/steamapps/common/Blender/blender.exe
if [ -z "$SEM_MONTAR" ]; then MOR_SAIDA="$P" "$B" -b --python Tools/Moradores/mor_corpo.py -- $n > "$P/monta.log" 2>&1; grep -E "Error|line [0-9]+, in" "$P/monta.log" && { echo "a montagem falhou: nada foi fotografado"; exit 1; }; fi
python -c "import sys; from PIL import Image; Image.open(sys.argv[1]+'_cor.png').convert('RGB').save(sys.argv[1]+'_so_cor.png', compress_level=1)" "$P/$n"
foto() { s="$P/$(basename "$1" .json).jpg"; for k in 0 1 2; do FATIA=$k/3 "$B" -b -P Tools/Moradores/retrato/retrato.py -- "$P" $n "$s" "$1" > "$s.$k.log" 2>&1 & done; wait; cat "$s".?.log | grep -E "Error|error:|line [0-9]+, in"; python Tools/Moradores/retrato/retrato.py junta "$s"; }
[ $# = 0 ] && set -- volta; for f in "$@"; do foto "$f" & done; wait
