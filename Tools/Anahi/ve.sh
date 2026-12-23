#!/bin/bash
# folhas de conferência em paralelo: ve.sh arquivo.blend saida.png altura "argumentos de fotos.py" ...
cd "/d/19 - Zeldexile"; B="/e/Steam/steamapps/common/Blender/blender.exe"; S="C:/Users/BillyFall/AppData/Local/Temp/claude/s/791212470615/scratchpad"
bl=$1; sai=$2; h=$3; shift 3; l=(); i=0
for a in "$@"; do i=$((i+1)); f="$S/_v$i.png"; rm -f "$f"; l+=("$f"); timeout 110 "$B" -b --factory-startup "$bl" -P Tools/Anahi/fotos.py -- "$f" $a > "$S/_v$i.log" 2>&1 & done; wait
python "$S/folha.py" "$S/$sai" $h 1 "${l[@]}" || grep -h Error "$S"/_v*.log | head
