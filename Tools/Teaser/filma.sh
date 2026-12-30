# filma.sh <kaya|anahi> <pasta> <largura> <altura> [cenas,separadas]: filma as cenas do roteiro no build de Builds/Teaser. No máximo duas janelas por vez.
cd "/d/19 - Zeldexile" || exit 1; h=$1; o=$2; mkdir -p "$o"; W="$(cygpath -w "$(realpath "$o")")"
FF="$(python -c 'import imageio_ffmpeg;print(imageio_ffmpeg.get_ffmpeg_exe())')"
EX=${EX:-Builds/Teaser/jogo/Exzel.exe}
"$EX" -screen-width $3 -screen-height $4 -screen-fullscreen 0 -zxheroi $h $([ -z "$CINE" ] && echo -zxmix) ${QK:+-zx4k} ${CINE:+-zxcine} -zxshot "$W\\t.png" -zxteaser "D:\\19 - Zeldexile\\Tools\\Teaser\\${R:-$h}.txt" -zxffmpeg "$FF" ${5:+-zxparte $5} -logFile "$W\\log-$h-${5:0:20}.txt" >/dev/null </dev/null
c=$?; grep -E "^Teaser|Exception|NullRef" "$o/log-$h-${5:0:20}.txt" | sort | uniq -c | sort -rn | head -40; exit $c
