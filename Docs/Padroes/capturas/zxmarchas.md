# `-zxmarchas`: ritmos do andar e do nado, vigor

Para os ritmos do andar e do nado (WASD, toque no Shift, Shift seguro) e o vigor, rode com `-zxmarchas` (com os dois heróis): o jogo salva `<nome>-<trecho>-NN.jpg`, `<nome>-vigor-1..3`, `<nome>-nado-1..3` (nadando rápido,
boiando sem vigor, subindo do fundo sem vigor) e `<nome>.csv`; sai com código 1 se um ritmo ou o gasto de um nado estiver errado, se um pé de apoio escorregar, se sem vigor o herói nadar, mergulhar ou perder vida, ou se não voltar a nadar com a barra cheia.
`-zxparte regra,vigor,ladeira,lados,nado,passos` roda só essas partes.

`passos` só existe com `-zxheroi anahi`: arranca para a frente, para os dois lados e para trás, dá meia-volta andando e para. A câmera fica de um lado fixo, para o giro aparecer (`<nome>-<rumo>-NN-01.jpg`, uma a cada 3 quadros).
Sai com código 1 se o rumo ou a velocidade no fim estiver errado, se ela não parar na pose dela ou se o pé de apoio andar. Os clipes se refazem com `bash Tools/Anahi/passos/refaz.sh`.
