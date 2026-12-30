# `-zxmapinguari`: Mapinguari e a Jura de Guaraci

Para o Mapinguari (o chefe secreto do alto da Mesa Norte, em `cds` X 78, Y 382; não o ponha no mapa nem em placas), rode com `-zxmapinguari`: o jogo salva `<nome>-modelo-1..7`, `<nome>-noite`,
`<nome>-clipe-<Movimento>-1..6`, `<nome>-golpe-<Golpe>-*`, `<nome>-raio-<Desenho>-*`, e
`<nome>-luta-NN`; sai com código 1 se um golpe ou desenho do raio não alcançar o herói parado, se uma espadada tirar
menos de 300, se o raio não tirar 30 por segundo, ou se não urrar, variar os golpes, usar o raio, ficar furioso, cair e virar pó. A parte `espada` cobre a Jura de Guaraci, fincada na pedra atrás dele: salva `<nome>-espada-dia|tarde|noite-*`,
`<nome>-castigo[-armado]-*` (puxar com ele vivo: um raio mata na hora), `<nome>-tira-*` (com ele morto, ela sai), `<nome>-pedra-vazia-1..2` e `<nome>-bainha-*`, e sai com código 1 se o raio não matar através de qualquer defesa,
se a espada sair com ele vivo, não sair com ele morto, não for para a mochila ou voltar à pedra. O modelo dela se refaz com `bash Tools/Espadas/refaz.sh`. `-zxparte` roda só
`modelo`, `clipes`, `golpes`, `raio`, `espada` ou `luta`: rode duas ou três partes ao mesmo tempo, com nomes diferentes.
