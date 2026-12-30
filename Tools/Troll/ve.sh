#!/bin/bash
# Folha de revisão de um clipe:  bash Tools/Troll/ve.sh <clipe> [opções de tro_tiras.py]
cd "$(dirname "$0")/../.." && B="/e/Steam/steamapps/common/Blender/blender.exe"
"$B" -b Builds/troll/troll.blend --factory-startup --python Tools/Troll/tro_tiras.py -- "$@" 2>&1 | grep -E "^\[|Error|Traceback|line [0-9]" | grep -v "casco do porrete"
