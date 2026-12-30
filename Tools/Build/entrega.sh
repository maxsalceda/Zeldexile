# entrega.sh: põe o build de trabalho em Builds/Windows por troca de pasta, só com o jogo fechado. Não apaga nada além dos dados antigos do próprio build.
cd "/d/19 - Zeldexile/Builds" || exit 1; aberto() { powershell -NoProfile -Command "exit @(Get-Process Exzel -EA 0 | ? { \$_.Path -like '*\\Builds\\Windows\\*' }).Count"; }
[ -f Atores/Exzel.exe ] || { echo "sem build de trabalho"; exit 1; }; aberto || { echo "jogo aberto: nada foi trocado"; exit 3; }
[ -e Windows/Exzel_Data.nova ] && rm -r Windows/Exzel_Data.nova; cp -r Atores/Exzel_Data Windows/Exzel_Data.nova || exit 1
aberto || { echo "jogo aberto: nada foi trocado"; rm -r Windows/Exzel_Data.nova; exit 3; }
mv Windows/Exzel_Data Windows/Exzel_Data.antiga || { echo "pasta em uso: nada foi trocado"; rm -r Windows/Exzel_Data.nova; exit 3; }
mv Windows/Exzel_Data.nova Windows/Exzel_Data && for f in Atores/*; do case "$f" in *Exzel_Data|*DoNotShip*|*DontShip*) ;; *) cp -r "$f" Windows/;; esac; done; rm -r Windows/Exzel_Data.antiga; echo entregue
