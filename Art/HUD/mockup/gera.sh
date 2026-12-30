#!/bin/bash
# Desenha um mockup da HUD em 3840x2160: bash Art/HUD/mockup/gera.sh saida.png "hud2.html?mergulho"
S="$(cygpath -m "$(realpath -m "$1")")"; cd "$(dirname "$0")"
"/c/Program Files/Google/Chrome/Application/chrome.exe" --headless=new --disable-gpu --allow-file-access-from-files --hide-scrollbars --force-device-scale-factor=2 --window-size=1920,1080 --virtual-time-budget=4000 --user-data-dir="$(cygpath -m /tmp)/hudchrome-$$" --screenshot="$S" "file:///$(cygpath -m "$PWD" | sed "s/ /%20/g")/${2:-hud2.html}"
rm -rf "/tmp/hudchrome-$$"
