# refaz.sh [pasta do build]: refaz Docs/Itens-do-jogo.html e .pdf com as fotos e os nomes que saem do jogo (captura -zxitens).
# O build chama este roteiro sozinho quando um item entra, sai ou muda de nome (Editor/ItemCatalogue.cs). Rode à mão só quando mudar o modelo
# de um item que já existia. Padrão: Builds/Windows. Falha, sem tocar no documento, se um item não tiver foto ou não chegar à mochila.
cd "$(dirname "${BASH_SOURCE[0]}")/../.." || exit 1; HEROI="${HEROI:+-zxheroi $HEROI}"
J="${1:-Builds/Windows}"; T="$(mktemp -d)"; W="$(cygpath -w "$T")"
"$J/Exzel.exe" -screen-width 1600 -screen-height 900 -screen-fullscreen 0 -zxshot "$W\\itens.png" -zxitens $HEROI -logFile "$W\\itens.log" >/dev/null; r=$?
grep -F "[itens]" "$T/itens.log" | sort -u
[ $r -eq 0 ] && [ -f "$T/itens-lista.json" ] || { echo "a captura falhou ($r): $T"; exit 1; }
export PYTHONIOENCODING=utf-8
python Tools/Itens/catalogo.py "$W\\itens-lista.json" "$W\\Itens-do-jogo.html" || { echo "a página falhou: $T"; exit 1; }
E="/c/Program Files (x86)/Microsoft/Edge/Application/msedge.exe"; [ -f "$E" ] || E="/c/Program Files/Google/Chrome/Application/chrome.exe"
"$E" --headless --disable-gpu --no-pdf-header-footer --user-data-dir="$W\\nav" --print-to-pdf="$W\\Itens-do-jogo.pdf" "file:///$(cygpath -m "$T")/Itens-do-jogo.html" >/dev/null 2>&1
[ -s "$T/Itens-do-jogo.pdf" ] || { echo "o PDF falhou: $T"; exit 1; }
# O PDF primeiro: a assinatura que o build confere está no HTML.
mv -f "$T/Itens-do-jogo.pdf" Docs/ && mv -f "$T/Itens-do-jogo.html" Docs/ || { echo "não consegui trocar o documento (aberto em outro programa?): $T"; exit 1; }
ls -la Docs/Itens-do-jogo.*
[ -n "$FICA" ] && echo "capturas em $T" || rm -r "$T"
