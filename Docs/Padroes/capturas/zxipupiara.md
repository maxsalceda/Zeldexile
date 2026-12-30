# `-zxipupiara`: Ipupiara, o chefe da praia

Para o Ipupiara (sai do mar em `cds` 455.34, -1292.19, 77.33, 92.5 e entra na areia em 423.23, -1294.98, 78.82, 93.1), rode com `-zxipupiara`. O jogo salva e confere:

| Parte (`-zxparte`) | Imagens | Sai com código 1 se |
|---|---|---|
| `modelo` | `<nome>-modelo-1..8`, `-tarde`, `-noite` | |
| `clipes` | `<nome>-clipe-<Movimento>-1..6` | |
| `chegada` | `<nome>-chegada-NNN-<Fase>` | não se erguer a menos de 1 m do primeiro lugar, não mergulhar a menos de 1 m do segundo, ou a ordem não for nadar, erguer-se, andar, mergulhar na areia, tremer e sair |
| `golpes` | `<nome>-golpe-<Golpe>[-longe|-salto]-NN` | mordida, bote ou rabada não alcançar o herói parado; a rabada pegar quem salta |
| `emboscada` | `<nome>-emboscada[-corre]-NN-<Fase>` | não sair debaixo do herói parado e jogá-lo para o alto; pegar quem corre |
| `espetaculo` | `<nome>-espetaculo-NN-<Fase>` | não saltar alto diante do herói |
| `fuga` | `<nome>-fuga-NN-<Fase>` | não voltar ao mar, com a vida cheia, quando o herói deixa a praia |
| `custo` | | nada: anota no log o tempo do quadro com e sem ele |
| `luta` | `<nome>-luta-NNN-<Fase>`, `-queda-NN` | não enfurecer à meia vida, não atordoar, não cair ou não virar areia |

Rode duas ou três partes de cada vez, com nomes diferentes, e com os dois heróis (`-zxheroi anahi`). O modelo, os clipes e a textura se refazem com `sh Tools/Ipupiara/tudo.sh`.
