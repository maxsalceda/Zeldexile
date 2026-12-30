# Régua da região inicial

Pesquisa de 26/12/2026 sobre o que a primeira região de um RPG de mundo aberto precisa ter, transformada em critérios para
auditar o Vale dos Pomares. **[F]** marca critério apoiado numa fonte lida; **[E]** marca escolha nossa, que o dono pode mudar.

## O que a pesquisa mostrou

1. **Ensinar pelo mundo.** O Great Plateau é quase todo exploração: pouca fala, dicas em vez de ordens, quatro santuários e, no
   caminho, comida, frio, stamina e física. O planador só vem no fim, e é ele que abre o mundo ([Wikipedia][1]).
2. **Atrair, não enfileirar.** Com torres ligadas por linhas, cerca de 80% dos testadores seguiram a mesma rota e se sentiram num trilho. A Nintendo
   trocou isso por atrativos visíveis de longe, cada um com uma recompensa que se entende ([GMTK][2]).
3. **Revelar aos poucos.** Morros em três escalas escondem e mostram; caminhos curvos não entregam o destino de uma vez ([Radiator][3]).
4. **Ritmo de descobertas.** A CD Projekt falava em algo interessante a cada 40 s. Uma tese que cronometrou vídeos de The Witcher 3 achou
   médias perto de 25 s num jogador e de 39 s em outro, conforme o estilo e a velocidade ([Uppsala][4]).
5. **Não prender.** As Hinterlands viraram o exemplo de falha: área enorme, mais de cinquenta missões secundárias e pouca ligação com a
   história, que perde força ([Game Developer][5]).
6. **A primeira hora decide.** Em mais de 200 resenhas, intriga e informação pesaram tanto quanto diversão. Os tropeços: não saber para onde
   ir, como se morreu, como usar o inventário e os controles ([Microsoft Research][6]).
7. **O horizonte é promessa.** Limgrave mostra logo na saída uma ruína com descanso, o castelo do primeiro chefe e a árvore ao fundo. Em
   Ghost of Tsushima, a cor da fumaça diz o tipo de lugar ([Game Design Skills][7]).
8. **Silêncio também é som.** Em Breath of the Wild o piano é esparso para o ambiente aparecer; uma melodia em laço cansaria num mundo
   desse tamanho ([Game Developer][8]).
9. **Acessibilidade tem número.** Texto de 18 px em 1080p, contraste 4,5:1, controles remapeáveis, tremor de câmera desligável
   ([Microsoft: texto][9], [contraste][10], [controles][11], [movimento][12]).

**O que não foi possível ler:** as palestras originais da GDC e da CEDEC (só resumos), os artigos da Audiokinetic sobre música adaptativa e
os do TweakTown e Nintendo Life sobre os 40 segundos. Não achei fonte confiável para a contagem de lugares de Limgrave; as de Mondstadt
divergem entre si e não entram como meta.

## Critérios

Nota de cada um: **0** não existe, **1** existe e falha, **2** funciona, **3** nível de referência. Toda nota cita prova: imagem do executável,
linha do log, teste ou arquivo e linha. Documento do projeto **não** é prova, porque pode estar desatualizado.

| Id | Critério | Base |
|---|---|---|
| **A. Abertura e aprendizado** | | |
| A1 | Do menu ao controle do herói em menos de 2 min; primeira ação interessante em até 15 min | [F] 6 |
| A2 | Andar, correr, escalar, nadar, planar, lutar, defender, cozinhar, frascos e inventário: cada um tem um lugar do vale que o ensina | [F] 1 |
| A3 | Dica curta, na hora do uso, uma por vez, com a tecla certa (teclado e controle), que some depois de aprendida | [F] 6 |
| A4 | Quem morre entende o motivo e volta perto | [F] 6 |
| **B. Objetivo e história** | | |
| B1 | A qualquer momento o jogador sabe o que fazer a seguir, ou onde consultar | [F] 6 |
| B2 | A história principal começa no vale, tem começo, meio e fim da região e uma pergunta que puxa adiante | [F] 5, 6 |
| B3 | Missões secundárias ligadas a pessoas, lugares ou à história, sem lista de tarefas solta | [F] 5 |
| B4 | A saída do vale é um acontecimento, e quem quer sair cedo não fica preso | [F] 1, 5 |
| **C. Mapa e guia** | | |
| C1 | Da entrada e de cada mirante se veem pelo menos 3 marcos diferentes, também de noite | [F] 7 |
| C2 | Nas trilhas, algo interessante a cada 40 s correndo (280 m a 7 m/s); fora delas, nenhum vazio maior que 200 m | [F] 4 / [E] |
| C3 | De longe dá para distinguir abrigo, perigo e mistério (fumaça, luz, forma) | [F] 7 |
| C4 | Mapa com lugares descobertos, marcador do jogador e viagem rápida só para lugares visitados | [F] 7 |
| C5 | Bordas naturais; nenhuma parede invisível sem motivo à vista | [F] 7 |
| **D. Recompensa e progressão** | | |
| D1 | Todo lugar com nome devolve algo: item, história, atalho, vista ou desafio | [F] 2 |
| D2 | Baús, segredos e colecionáveis variados, com retorno que o jogador percebe | [F] 2 |
| D3 | O herói sai do vale mais forte do que entrou, por mais de um caminho | [E] |
| D4 | Economia fechada: ganha-se, gasta-se e nada fica sem uso | [E] |
| D5 | Pelo menos um desafio de raciocínio que use as regras do mundo | [F] 1 |
| **E. Combate e criaturas** | | |
| E1 | Inimigos em degraus: fraco perto da entrada, difícil ao longe, opcional impossível à vista ou escondido | [F] 7 |
| E2 | Cada criatura pede uma resposta diferente e avisa antes de golpear | [E] |
| E3 | Um chefe da região no caminho da história, além do secreto | [F] 6, 7 |
| **F. Mundo vivo** | | |
| F1 | Moradores com rotina, fala que muda com a hora, o clima e o que o jogador fez | [E] |
| F2 | Animais e encontros que não são só combate | [F] 4 |
| F3 | Dia, noite e clima mudam o que se vê e o que se faz | [F] 1 |
| **G. Som** | | |
| G1 | Ambiente por lugar e hora: mata, água, vento, chuva, caverna, vila, noite | [F] 8 |
| G2 | Passos conforme o piso; golpes, itens, portas e interface com som | [E] |
| G3 | Música esparsa na exploração e outra em perigo, com passagem suave e silêncio entre trechos | [F] 8 |
| G4 | Volumes separados: geral, música, efeitos, vozes, ambiente | [E] |
| **H. Opções e acessibilidade** | | |
| H1 | Pausa e tela de opções: vídeo, som, controles, jogo | [F] 9 |
| H2 | Todas as ações remapeáveis e controle funcionando em todas as telas | [F] 9 |
| H3 | Texto de no mínimo 18 px em 1080p, escalável até 200%; contraste 4,5:1 | [F] 9 |
| H4 | Tremor de câmera, desfoque e sensibilidade ajustáveis; inverter eixos | [F] 9 |
| H5 | Dificuldade que se troca a qualquer momento | [F] 9 |
| **I. Imagem** | | |
| I1 | Nada piscando, lavado, furado, flutuando ou enterrado, de dia, à tarde, de noite e na chuva | [E] |
| I2 | Detalhe com relevo real, também em fundos de construções | [E] |
| **J. Técnica** | | |
| J1 | Quadros por segundo medidos em pontos pesados, sem engasgo maior que 50 ms | [E] |
| J2 | Uma hora de jogo sem erro no log nem memória subindo sem parar | [E] |
| J3 | Salvar e continuar preserva tudo; salvamento automático com aviso | [F] 9 |
| J4 | Nenhum lugar onde o herói fique preso ou caia do mundo | [E] |

## Como a auditoria funciona

1. **Revisores** (só leem e capturam) dão nota aos critérios de uma área, com prova.
2. Um **cético** tenta derrubar cada falha apontada; só fica o que ele confirmar no jogo ou no código.
3. As falhas viram fila: **P0** quebra ou impede jogar, **P1** falta algo que toda região inicial tem, **P2** existe e está abaixo, **P3** polimento.
4. **Implementadores** pegam uma falha por vez, sem dois no mesmo arquivo.
5. **Testadores**, que não escreveram o código, conferem no executável, com os dois heróis quando couber.

[1]: https://en.wikipedia.org/wiki/Great_Plateau
[2]: https://gmtk.substack.com/p/how-nintendo-solved-zeldas-open-world
[3]: https://www.blog.radiator.debacle.us/2017/10/open-world-level-design-spatial.html
[4]: https://uu.diva-portal.org/smash/get/diva2:1569059/FULLTEXT01.pdf
[5]: https://gamedeveloper.com/design/open-world-rpgs-and-the-hinterlands-problem
[6]: https://microsoft.com/en-us/research/wp-content/uploads/2016/02/First20Hour20-20CHIPlay20201420-20preprint2.pdf
[7]: https://gamedesignskills.com/game-design/open-world/
[8]: https://gamedeveloper.com/audio/breaking-the-loop-a-look-at-the-cinematic-music-of-breath-of-the-wild
[9]: https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/101
[10]: https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/102
[11]: https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/107
[12]: https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/117
