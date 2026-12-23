#!/bin/bash
# uso: K52S=<sufixo> K52='{json}' _roda52.sh <poses>
cd "/d/19 - Zeldexile"
B="/e/Steam/steamapps/common/Blender/blender.exe"
"$B" -b --factory-startup -P Tools/Kaya/k52_esqueleto.py 2>&1 | grep -E "^\[k52\] (meia-junta (Shoulder|Hip)|pele|quinto|passagem|fundo|ombro|quadros|Camisa|Calca|Alpercatas|Cabelo|furos|pronto)|Error|Traceback|line [0-9]+|rror|failed" | sed "s/^/$K52S /"
"$B" -b --factory-startup -P Tools/Kaya/k52_poses.py -- "$1" 2>&1 | grep -E "^\[p52\]|Error|Traceback|line [0-9]+|rror|failed" | sed "s/^/$K52S /"
