#!/bin/bash
# Refaz Docs/Biblioteca-visual.html. Com ids, fotografa antes essas peças no jogo (uma janela no segundo monitor, menos de 1 min).
#   bash Tools/Biblioteca/refaz.sh [id,id...]
cd "$(dirname "$0")/../.." || exit 1; export PYTHONIOENCODING=utf8
if [ -n "$1" ]; then python Tools/Biblioteca/fotos.py "$1" || exit 1; fi
python Tools/Biblioteca/biblioteca.py
