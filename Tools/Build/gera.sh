# gera.sh: gera na pasta de trabalho Builds/Atores, nunca na do jogador (o jogo aberto caiu em 24/12/2026 por isso). Para entregar: entrega.sh
cd "/d/19 - Zeldexile"; [ -e Zeldexile/Temp/UnityLockfile ] && { echo trava; exit 1; }
tasklist | grep -qi "unity.exe" && { echo "ha um Unity aberto"; exit 1; }
powershell -NoProfile -Command "exit @(Get-Process Exzel -EA 0 | ? { \$_.Path -like '*\\Builds\\Atores\\*' }).Count" || { echo "captura aberta em Builds/Atores"; exit 1; }
P='D:\19 - Zeldexile\Zeldexile'; mkdir -p Builds/Atores
"/c/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Unity.exe" -batchmode -quit -projectPath "$P" -executeMethod Zeldexile.EditorTools.WindowsBuild.BuildFromSavedScenes -zxsaida "../Builds/Atores/Exzel.exe" -logFile "$P\\Logs\\build.log" >/dev/null; b=$?; echo "build $b"; grep -E "error CS|Shader error|^\[itens\]" Zeldexile/Logs/build.log | sort -u; exit $b
