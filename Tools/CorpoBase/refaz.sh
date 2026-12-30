#!/bin/bash
# Refaz os dois corpos base (uns 2 min): bash Tools/CorpoBase/refaz.sh [mulher|homem|exporta]
# "mulher" e "homem" refazem um corpo e o exportam (o homem usa a cabeça que sai da mulher); "exporta" só leva ao jogo o que já está em Builds/corpobase.
set -e
cd "$(dirname "$0")/../.."
B="${BLENDER:-/e/Steam/steamapps/common/Blender/blender.exe}"
roda() { "$B" -b --factory-startup --python-exit-code 1 -P "Tools/CorpoBase/$1.py" -- "${@:2}" 2>&1 | grep -E '^\[cb|Python|  File|Assert' || true; test "${PIPESTATUS[0]}" = 0; }
mkdir -p Builds/corpobase
case "$1" in mulher) roda cb10_mulher ;; homem) roda cb20_homem ;; exporta) ;; *) roda cb10_mulher; roda cb20_homem ;; esac
case "$1" in mulher|homem) roda cb30_exporta "$1" ;; *) roda cb30_exporta mulher & a=$!; roda cb30_exporta homem & b=$!; wait $a; wait $b ;; esac
