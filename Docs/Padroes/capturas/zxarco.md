# `-zxarco`: arco que surge na mão

Para o arco que surge na mão e some nela, rode com `-zxarco` (com os dois heróis): o jogo salva `<nome>-lado|frente|jogo|anda|anda-lado|corre|agacha-surge-00..27`, `-pronto` e
`-some-00..39`, `<nome>-corte-<motivo>-1..3` (espada, escudo, pulo, esquiva, dano, morte, bolsa, tirar, trocar e quebrar o arco, nado, escalada, toques seguidos) e `<nome>-luz-dia|tarde|noite|chuva[-perto]-1..4`;
sai com código 1 se houver arco pela metade, invisível na mão ou fora dela, se ele não sumir, se demorar mais de 15 quadros para ficar pronto, se o tiro não sair assim que o herói mira ou se ele
chamar o arco agarrado à rocha. `-zxparte surge,cortes,luz,custo` roda só essas partes (`custo` com uma janela só; as medidas ficam no log, nas linhas `Arco: custo`). O arco nunca fica nas costas.
