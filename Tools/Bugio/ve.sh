#!/bin/sh
# Prova rápida: refaz cada clipe pedido e sai uma tira por clipe em Builds/bugio/tiras_<clipe>.png (um Blender por clipe, seis por vez). Uso: sh ve.sh clipe...
cd "$(dirname "$0")" || exit 1
B="/e/Steam/steamapps/common/Blender/blender.exe"; O="../../Builds/bugio"
um() { "$B" -b "$O/bugio.blend" --python bug_anima.py -- "$1" --sem-fbx 2>&1 | grep -E "\[bug\] $1|Error|Traceback|File \""
  "$B" -b "$O/prova_$1.blend" --python bug_tiras.py -- "$1" 2>&1 | grep -E "Error|Traceback"; rm -f "$O"/prova_$1.blend* "$O"/t_$1_*.png; }
n=0; for c in "$@"; do um "$c" & n=$((n+1)); [ $((n%6)) -eq 0 ] && wait; done; wait
