#!/bin/sh
# Rig -> animações -> FBX e textura no jogo -> tiras de revisão em Builds/bugio. Uso: sh tudo.sh [clipes para as tiras]
cd "$(dirname "$0")" || exit 1
B="/e/Steam/steamapps/common/Blender/blender.exe"; O="../../Builds/bugio"; mkdir -p "$O"
"$B" -b --python bug_rig.py 2>&1 | grep -E "\[bug\]|Error|Traceback|File \""
"$B" -b "$O/bugio.blend" --python bug_anima.py 2>&1 | grep -E "\[bug\]|Error|Traceback|File \""
[ $# -gt 0 ] && "$B" -b "$O/bugio_anim.blend" --python bug_tiras.py -- "$@" 2>&1 | grep -E "Error|Traceback|File \""
ls -la ../../Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/bugio* ../../Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/Animacoes/bugio*
