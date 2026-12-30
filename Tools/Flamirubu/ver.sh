#!/bin/sh
# Anima e tira as folhas de revisão, três clipes por processo. Uso: sh ver.sh [az]
cd "$(dirname "$0")"; B=/e/Steam/steamapps/common/Blender/blender.exe; O=../../Builds/flamirubu
$B -b $O/flamirubu.blend --python fla_anima.py -- --sem-fbx </dev/null 2>&1 | grep -E "\[fla\]|Error|File \""
for g in "parado ciscar guarda" "andar correr voar" "notar ataque_1 ataque_2" "ferido atordoado morrer"; do $B -b $O/flamirubu_anim.blend --python fla_tiras.py -- az=${1:--55} $g </dev/null 2>&1 | grep -E "Error|File \"" & done; wait
cd $O; python - <<'P'
from PIL import Image
for k,g in (('a','parado ciscar guarda andar correr voar'),('b','notar ataque_1 ataque_2 ferido atordoado morrer')):
    I=[Image.open(f'tira_{c}.png') for c in g.split()]; W=Image.new('RGB',(I[0].width,sum(i.height for i in I))); y=0
    for i in I: W.paste(i,(0,y)); y+=i.height
    W.resize((W.width*58//100,W.height*58//100)).save(f'folha_{k}.png')
P
