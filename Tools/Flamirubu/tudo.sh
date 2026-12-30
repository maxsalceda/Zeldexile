#!/bin/sh
# Rig -> animações -> FBX e textura no jogo -> folhas de revisão em Builds/flamirubu. Uso: sh tudo.sh
# (sh ver.sh refaz só as folhas, sem tocar no jogo)
cd "$(dirname "$0")" || exit 1
B="/e/Steam/steamapps/common/Blender/blender.exe"; O="../../Builds/flamirubu"; mkdir -p "$O"
"$B" -b --factory-startup --python fla_rig.py </dev/null 2>&1 | grep -E "\[fla\]|Error|Traceback|File \""
"$B" -b "$O/flamirubu.blend" --python fla_anima.py </dev/null 2>&1 | grep -E "\[fla\]|Error|Traceback|File \""
sh ver.sh
