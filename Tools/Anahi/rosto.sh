#!/bin/bash
# refaz cabeça e formas e tira a folha: rosto.sh saida.png lado "pose" ...
B="/e/Steam/steamapps/common/Blender/blender.exe"; cd "/d/19 - Zeldexile"; F='Error|error|line [0-9]|assert|cruzou'
"$B" -b --factory-startup -P Tools/Anahi/a30_cabeca.py 2>&1 | grep -E "$F"; "$B" -b --factory-startup -P Tools/Anahi/a31_formas.py 2>&1 | grep -E "$F"
"$B" -b --factory-startup -P Tools/Anahi/rosto_fotos.py -- "$@" 2>&1 | grep -E "$F"
