#!/bin/sh
# Modelo completo -> animações -> FBX e textura no jogo -> folhas de revisão em Builds/goblin.
cd "$(dirname "$0")" || exit 1
B="/e/Steam/steamapps/common/Blender/blender.exe"; O="${GOB_SAIDA:-../../Builds/goblin}"
sh modelo.sh
"$B" -b "$O/goblin.blend" --python gob_anima.py 2>&1 | grep -E "\[gob\]|Error|Traceback|File \""
for c in "$@"; do "$B" -b "$O/goblin_anim.blend" --python gob_tiras.py -- $c 2>&1 | grep -E "Error|Traceback|File \"" & done; wait
ls -la ../../Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/goblin* ../../Zeldexile/Assets/Zeldexile/Resources/Models/Skinned/Animacoes/goblin*
