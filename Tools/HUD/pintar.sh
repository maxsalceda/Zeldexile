#!/bin/bash
# Pinta a folha das peças de bronze da HUD: bash Tools/HUD/pintar.sh
cd "$(dirname "$0")"; P="$(cygpath -m "$PWD")"; T="/tmp/hudfolha-$$"
C="/c/Program Files/Google/Chrome/Application/chrome.exe"; O="--headless=new --disable-gpu --allow-file-access-from-files --hide-scrollbars --virtual-time-budget=4000"
"$C" $O --default-background-color=00000000 --force-device-scale-factor=2 --window-size=1024,512 --user-data-dir="$(cygpath -m "$T")" --screenshot="${P%/Tools/HUD}/Zeldexile/Assets/Zeldexile/Resources/UI/bronze.png" "file:///${P// /%20}/bronze.html" 2>&1 | grep written
# larguras das letras, para BronzeSheet.Advance
"$C" $O --dump-dom --user-data-dir="$(cygpath -m "$T")" "file:///${P// /%20}/bronze.html" 2>/dev/null | grep -o '<title>[^<]*'
rm -rf "$T"
