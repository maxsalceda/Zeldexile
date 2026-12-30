#!/bin/sh
# Folha de vistas. Uso: sh vistas.sh modelo saida.png (caminhos com letra de unidade)
"/e/Steam/steamapps/common/Blender/blender.exe" -b --python "$(cygpath -m "$(dirname "$0")")/mor_vistas.py" -- "$1" "$2" 2>&1 | grep -E "\[mor\]|Error|Traceback|File \""
