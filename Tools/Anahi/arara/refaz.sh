#!/usr/bin/env bash
# Refaz o Traje da Arara-azul (macacão, jaqueta, botas, luvas) e o cajado a partir dos modelos do dono em Art/Anahi/arara (cerca de 4 min).
#   bash Tools/Anahi/arara/refaz.sh [pasta de fotos] [vistas]     --so-exporta: usa o que já está ajustado em Builds/anahi/arara (40 s)
set -e
cd "$(dirname "$0")/../../.."; B="${BLENDER:-/e/Steam/steamapps/common/Blender/blender.exe}"; D=Tools/Anahi/arara
roda() { "$B" -b --factory-startup --python-exit-code 1 -P "$D/$1" -- "${@:2}" 2>&1 | grep -E "^\[|Error|Traceback" ; return "${PIPESTATUS[0]}"; }
SO=0; [ "$1" = --so-exporta ] && { SO=1; shift; }
if [ $SO = 0 ]; then
  for k in macacao jaqueta botas luvas; do roda ara_reduz.py $k; done
  roda ara_ajusta.py; roda ara_jaqueta.py; roda ara_botas.py; roda ara_luvas.py; roda ara_pinta.py; roda ara_cajado.py
fi
roda ara_exporta.py "${DESTINO:-$(cygpath -m "$PWD")/Zeldexile/Assets/Zeldexile/Resources/Models/Skinned}" $1 $2
