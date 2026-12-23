#!/bin/sh
# Folha de poses dos moradores dentro do Unity (fechado): Builds/moradores/_u0.png e _u1.png
cd "$(dirname "$0")/../.."; R="$(pwd -W 2>/dev/null || pwd)"
"/c/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Unity.exe" -batchmode -force-d3d11 -projectPath "$R/Zeldexile" -executeMethod Zeldexile.EditorTools.VillagerAudit.Run -logFile "$R/Zeldexile/Logs/mor.log" > /dev/null; echo "saida $?"
grep -aE "error CS|RUIM|corpos," Zeldexile/Logs/mor.log | sort -u
python -c "
from PIL import Image
a=Image.open('Builds/moradores/_unity.png');w,h=a.size
for i in (0,1): a.crop((0,h//2*i,w,h//2*(i+1))).resize((w*2//3,h//3)).save('Builds/moradores/_u%d.png'%i)"
