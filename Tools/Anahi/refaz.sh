#!/bin/bash
# Refaz a Anahí, a partir da etapa pedida: refaz.sh [corpo|cabeca|tinta|cabelo|couro|ossos|exporta]   (sem nada: tudo). Grava em Builds/anahi e exporta para o jogo.
# Cada etapa segue até exportar para o jogo; `refaz.sh ossos so` para antes disso.
# ANAHI_JOGO=<pasta>: exporta para outra pasta Skinned (com o Unity trabalhando no projeto, use uma pasta à parte e copie depois).
cd "$(dirname "$0")/../.." || exit 1; B="${BLENDER:-/e/Steam/steamapps/common/Blender/blender.exe}"; J="${ANAHI_JOGO:-$(cygpath -m "$PWD")/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned}"; de="${1:-corpo}"; quer=0
b() { echo "== $*"; s=$1; shift; "$B" -b --factory-startup -P Tools/Anahi/$s -- "$@" > Builds/anahi/_$s.log 2>&1; if grep -E "^(Error|Traceback)|AssertionError" Builds/anahi/_$s.log; then tail -20 Builds/anahi/_$s.log; exit 1; fi; grep "^\[a" Builds/anahi/_$s.log | tail -3; }
et() { [ "$de" = "$1" ] && quer=1; [ $quer = 1 ]; }
et corpo && { b a10_corpo.py; b a12_forma.py; b a20_veste.py; b a25_corte.py; }
et cabeca && { b a30_cabeca.py; b a31_formas.py; }
et tinta && { b a34_uv.py; python Tools/Anahi/a35_pinta.py || exit 1; }
et cabelo && { b a40_monta.py; b a53_${ANAHI_CABELO:-rabo}.py; }       # rabo: o rabo de cavalo. ANAHI_CABELO=solta: o cabelo solto. Trocou? Refaça também os três trajes: chapéu, diadema e jaqueta seguem o cabelo. No jogo o solto é um arquivo à parte: a62_solto.py o junta de Builds/anahi/cabelo-solto/jogo
et couro && { b a70_couro.py faz gibao perneira & b a70_couro.py faz chapeu correia & wait
  for p in Luvas Botas; do for c in Vaqueiro Basico Frio; do e="extremos:Kaya_Ex$c$p extremos:Kaya_Ex$c${p}Par"; [ $p = Botas ] && e="$e extremos:Kaya_Ex${c}BotasCurta"; b a70_couro.py faz $e; done; done; }
et ossos && b a58_ossos.py && [ "$2" = so ] && exit 0      # os ossos de músculo e do rosto: refazer se mudar o corpo, o rosto ou o porte
et exporta && { b a60_exporta.py "$J"; b a70_couro.py exporta "$J"; }
[ $quer = 1 ] || echo "etapas: corpo cabeca tinta cabelo couro ossos exporta"
