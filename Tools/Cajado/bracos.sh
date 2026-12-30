#!/bin/bash
# Folga de cada braço ao corpo, em cm (negativo: entrou), a cada 3 quadros (ou quantos se pedir), nos dois heróis ao mesmo tempo: bash Tools/Cajado/bracos.sh
cd "$(dirname "$0")/../.." || exit 1
B="/e/Steam/steamapps/common/Blender/blender.exe"
for h in kaya anahi; do ( r=$("$B" -b --factory-startup --python-exit-code 1 -P Tools/Cajado/caj_lanca.py -- --heroi $h --bracos ${1:-3} 2>&1 | grep -E "^CAJ|Error|line "); echo "== $h"; echo "$r" ) & done; wait
