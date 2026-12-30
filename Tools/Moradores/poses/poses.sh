# Fotografa poses do corpo fora do jogo: PASTA=<pasta com nome.blend e fichas> bash poses.sh <nome> <folha.json> [saida.jpg]
A="$(cd "$(dirname "$0")" && pwd -W)"; P="$PASTA"; n=$1; f="$2"; [ -f "$f" ] || f="$A/$2.json"; s="${3:-$P/$(basename "$f" .json).jpg}"; B=/e/Steam/steamapps/common/Blender/blender.exe; N=${N:-3}
[ "$P/${n}_so_cor.png" -nt "$P/${n}_cor.png" ] || python -c "import sys; from PIL import Image; Image.open(sys.argv[1]+'_cor.png').convert('RGB').save(sys.argv[1]+'_so_cor.png', compress_level=1)" "$P/$n"
for k in $(seq 0 $((N-1))); do FATIA=$k/$N "$B" -b -P "$A/poses.py" -- "$P" $n "$s" "$f" > "$s.$k.log" 2>&1 & done; wait; cat "$s".?.log | grep -E "Error|error:|line [0-9]+, in|^.poses. "; python "$A/../retrato/retrato.py" junta "$s"; rm -f "$s".?.log
