#!/bin/bash
# Pinta o painel do inventário (painel.html) a 4 pontos por unidade: bash Tools/Inventario/pintar.sh
cd "$(dirname "$0")"; P="$(cygpath -m "$PWD")"; T="/tmp/painel-$$"; D="${1:-${P%/Tools/Inventario}/Zeldexile/Assets/Zeldexile/Resources/UI/inventario.png}"
"/c/Program Files/Google/Chrome/Application/chrome.exe" --headless=new --disable-gpu --allow-file-access-from-files --hide-scrollbars --virtual-time-budget=4000 --default-background-color=00000000 --force-device-scale-factor=4 --window-size=600,540 --user-data-dir="$(cygpath -m "$T")" --screenshot="$D" "file:///${P// /%20}/painel.html" 2>&1 | grep written
python - "$D" <<'P'
import sys; from PIL import Image
i = Image.open(sys.argv[1]).convert('RGBA').crop((0, 0, 1808, 2160)); i.save(sys.argv[1], optimize=True); print(i.size)
P
rm -rf "$T"
