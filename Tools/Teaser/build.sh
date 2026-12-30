# build.sh: gera o jogo em Builds/Teaser/jogo, longe do executável do dono.
cd "/d/19 - Zeldexile" || exit 1; [ -e Zeldexile/Temp/UnityLockfile ] && tasklist | grep -qi "^Unity.exe" && { echo "Unity aberto"; exit 1; }
"/c/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Unity.exe" -batchmode -quit -projectPath "D:\19 - Zeldexile\Zeldexile" -executeMethod Zeldexile.EditorTools.WindowsBuild.BuildFromSavedScenes -zxsaida "../Builds/Teaser/jogo/Exzel.exe" -logFile "D:\19 - Zeldexile\Zeldexile\Logs\build-teaser.log" </dev/null >/dev/null
echo build $?; grep -E "error CS|Shader error|CineLens" Zeldexile/Logs/build-teaser.log | sort -u | head
