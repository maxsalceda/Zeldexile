#!/bin/sh
# Refaz o Ipupiara inteiro: malhas -> esqueleto e pesos -> clipes -> FBX e texturas no jogo -> folhas de revisão.
# Uso: sh Tools/Ipupiara/tudo.sh [pasta do projeto Unity]   (~3 min; sem argumento, o projeto principal)
# Só um passo: python Tools/Ipupiara/ipu_anima.py refaz os clipes em 15 s; ipu_tiras.py fotografa; ipu_exporta.py leva ao jogo.
cd "$(dirname "$0")/../.." || exit 1
B="/e/Steam/steamapps/common/Blender/blender.exe"; T="Tools/Ipupiara"; O="Builds/ipupiara"; J="${1:-Zeldexile}/Assets/Zeldexile/Resources/Models/Skinned"
filtro() { grep -E "\[ipu\]|Error|Traceback|File \""; }
[ -n "$SO_CLIPES" ] || { "$B" -b --factory-startup --python $T/ipu_malha.py 2>&1 | filtro; "$B" -b $O/malha.blend --python $T/ipu_rig.py 2>&1 | grep -E "Error|gravado|sem pele"; "$B" -b $O/rig.blend --python $T/ipu_exporta.py -- "$J" modelo 2>&1 | filtro; python $T/ipu_textura.py "$J"; }
python $T/ipu_anima.py || exit 1
for g in parado,andar,correr,virar_E,virar_D,nadar rugir,mergulhar,irromper,espetaculo mordida,bote,rabada,rabada_dupla,ferido,tonto,morrer; do "$B" -b $O/rig.blend --python $T/ipu_exporta.py -- "$J" $g 2>&1 | filtro & done; wait
for g in parado,andar,correr,virar_E,virar_D,nadar rugir,mergulhar,irromper,espetaculo mordida,bote,rabada,rabada_dupla,ferido,tonto,morrer; do "$B" -b $O/rig.blend --python $T/ipu_tiras.py -- $O/tiras $g 2>&1 | filtro & done; wait
