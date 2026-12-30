# `-zxmapa`: mapa do mundo (tecla M)

Abre o mapa com a tecla, passa o mouse por um lugar, aproxima, vai até a Mata da Juçara e fecha com a tecla. Salva `<nome>-inteiro|nota|perto|heroi|mata|divisa|fechado`:
`mata` é a região do sul inteira e `divisa` a emenda entre as duas folhas, de perto.

Sai com código 1 se o mapa não abrir, não travar o jogo enquanto está aberto ou não o soltar ao fechar.

As folhas se repintam com `python Tools/Mapa/pintar_mapa.py vale_inicial` e `python Tools/Mapa/pintar_mapa.py mata_da_jucara`; papel, ícones e moldura, com `python Tools/Mapa/pintar_moldura.py`.
Na imagem, confira: nenhuma linha na emenda, estrada contínua entre as duas, e nenhum sinal da fenda de mata fechada nem de segredo.
