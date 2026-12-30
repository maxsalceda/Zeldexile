# `-zxancia`: Árvore Anciã

A Árvore Anciã é um modelo do dono (`Art/ArvoreAncia`) e se refaz com `bash Tools/Ancia/refaz.sh` (prova no Blender: `Tools/Ancia/an_ve.py`).
Ninguém a escala nem fica em pé nela: para conferir, rode com `-zxancia` (com os dois heróis): o jogo salva `<nome>-sobe-0..7` (o herói corre e pula contra ela de oito lados), `<nome>-raiz|tronco|vao-01..` (escorrega, visto de lado) e
`<nome>-jogo-01..32` (pula numa raiz baixa, com a câmera do jogo); sai com código 1 se ele escalar, parar em cima da madeira, não chegar ao solo, se machucar no escorregão ou ficar preso entre as raízes. `-zxparte sobe,escorrega,jogo` roda só essas partes.
