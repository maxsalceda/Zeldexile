# `-zxtenda`: tenda do herói: cama e baú

Para a tenda do herói no acampamento inicial (cama e baú de tampa que abre), rode com `-zxtenda` (com os dois heróis): o jogo salva `<nome>-fora-1..4`, `-dentro-1..4`, `-entra-1..6`, `-bau-aviso`, `-abre-01..12`,
`-bau-perto`, `-fecha-01..08`, `-cama` e `-noite-1..3` e sai com código 1 se o herói não entrar pela porta, se faltar um aviso de tecla, se a tampa não abrir inteira, saltar ou não fechar rente, se o baú não se fechar sozinho
ou se a cama não oferecer descanso. `-zxparte lugar,entra,bau,cama,noite` roda só essas partes. O baú se refaz com `bash Tools/Bau/refaz.sh` (prova no Blender: `Tools/Bau/bau_ve.py`). Ele ainda não guarda nada, por decisão do dono.
