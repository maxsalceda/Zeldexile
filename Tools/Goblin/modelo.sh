#!/bin/sh
# Gera o modelo e a folha de vistas. Uso: sh modelo.sh [rapido]
cd "$(dirname "$0")" || exit 1
B="/e/Steam/steamapps/common/Blender/blender.exe"; O="${GOB_SAIDA:-../../Builds/goblin}"; mkdir -p "$O"
"$B" -b --python gob_modelo.py -- "$1" 2>&1 | grep -E "\[gob\]|Error|error|Traceback|File \"|Warning: .*custom"
"$B" -b "$O/goblin.blend" --python gob_vistas.py 2>&1 | grep -E "Error|Traceback|File \""
A="$PWD"; cd "$O" && python "$A/folha.py" modelo.png 4 600 m_f.png m_q.png m_l.png m_c.png m_rf.png m_rq.png m_tq.png m_m.png
