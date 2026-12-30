# Diagnóstico 0: resumo dos oito primeiros especialistas, 23/12/2026

> Foto tirada por leitura de código e pelas capturas da base de 23/12/2026; confirme na captura antes de agir; risque o item quando resolver.

Este arquivo junta o que os oito diagnósticos (`1-direcao-de-arte.md` a `8-desempenho.md`) e a base do dia
(`base-2026-12-23.md`) acharam. Serve para decidir por onde começar. O detalhe, a prova e a correção proposta
ficam no diagnóstico de cada especialista.

Marcas: [leitura] li no código; [conta] calculei; [suspeita] hipótese sem prova no executável; [visto] abri a
imagem; [medido] um programa ou o jogo deu o número. As medidas são do executável gerado às 18:12 de 23/12/2026;
o executável foi trocado às 20:57 por outra sessão, então quem repetir uma medida mede o "antes" de novo.

## As 15 maiores deficiências, da mais grave para a menos grave

| # | O que é | Prova que existe | Quem responde | Checagem | Depende do dono |
|---|---|---|---|---|---|
| 1 | **CORRIGIDO em 23/12/2026** (0,31% → 0,02%; `5-ambiente.md`, item 1). Copas do pomar pontilhadas em xadrez com a câmera parada, já na primeira vista do jogo | [visto] e [medido]: `xadrez.py` dá 3,47% na caixa das copas contra 0,02% no capim; o mapa acende só algumas árvores, em três capturas de lugares diferentes (`Builds/vis/base-4/`). Causa (faixa de troca de versão da árvore): [suspeita] forte | `5-ambiente.md` (com `2-shaders.md`) | C1, C9 | não |
| 2 | Noite chapada, e personagens com luz que o cenário não tem | [visto] em fotos de noite da feira; [leitura] morador e criatura somam um termo de luz noturna que o cenário não tem. Atenção: o "goblin claro" de `Builds/itens/camp-noite.png` é o arqueiro, branco por regra | `6-luz-e-clima.md` (com 1, 2 e 4) | C6, C5 | sim |
| 3 | **EM PARTE em 29/12/2026** (fio de luz na borda, pela referência do dono). Cabelo contra a luz vira massa escura, sem borda | [visto] `Builds/vis/base/folha-contraluz-kaya.jpg` e `folha-contraluz-anahi.jpg` | `3-personagens.md` (com 2 e 6) | C4 | sim |
| 4 | **RESOLVIDO para os heróis em 29/12/2026** (`HeroLine.cginc`); aberto para criatura e morador. Traço com oito contas diferentes: o do herói não afina com a distância, o de criatura e morador some | [medido] 1 a 2 px de 3 a 40 m, e a tinta sobe de 4% para 19% da caixa do herói; [conta] a 50 m, criatura 0,2 px e morador sem traço | `2-shaders.md` (com 1, 3 e 4) | C2 | sim |
| 5 | Não existe folha de estilo aprovada: duas famílias de tinta de sombra, quatro posições de faixa, três regimes de rosto | [leitura] nos shaders; [visto] três rostos diferentes lado a lado na câmera de conversa | `1-direcao-de-arte.md` (com 2 e 3) | C5, C3 | sim |
| 6 | Capim e chão cintilam ao andar; o capim não recebe luz de fogueira nem de lampião | [medido] pomar correndo, 92 por mil no total contra 35 nas copas; [leitura] o capim só tem o passe da luz principal | `5-ambiente.md` (com 2, 6 e 8) | C1, C6 | sim |
| 7 | Trocas secas de casas, estradas, criaturas e moradores, e degrau de sombra nas paredes aos 80 m | [leitura] só a natureza funde versões; [conta] casas a 78 m, estradas a 56 m, criaturas de 24 a 47 m. Se aparece jogando: [suspeita] | `5-ambiente.md` (com 3, 4 e 8) | C1, C7, C9 | não (a regra "nunca à vista" já é sua) |
| 8 | Sombra do cabelo no rosto com duas durezas | [visto] `Builds/vis/base-3/folha-rosto-anahi.jpg`: mancha em cunha ao lado do nariz com o sol a 090, faixa dura na bochecha a 270 | `3-personagens.md` (com 6) | C3 | sim |
| 9 | Dentro de casa, a luz do fogo estoura a pele em laranja com máscara dura | [visto] retrato de noite de moradora; [leitura] a luz local entra sem teto | `6-luz-e-clima.md` (com 3) | C3, C5 | não |
| 10 | Aurora e poente: céu quente sobre chão frio, e cerca de 25 minutos sem luz direta duas vezes por dia | [visto] foto da feira à tarde; [conta] sem luz direta das 18:12 às 18:37 e das 5:23 às 5:48 | `6-luz-e-clima.md` (com 1) | C6 | sim |
| 11 | Chuva afunda o primeiro plano, a gota só existe perto da lente e o herói fica molhado dentro de casa | [visto] e [medido] caminho quase some na chuva das 6 h; [leitura] o molhado do herói não olha se há teto. Casas, pontes e acampamento molham (o código mostra) | `6-luz-e-clima.md` (com 2, 3 e 5) | C6 | sim |
| 12 | Combate: estabilidade sem prova, tremor que soma por alvo, golpe sem faísca nas criaturas do vale | [leitura] do tremor e da faísca; nenhuma captura mostra uma luta em quadros seguidos com a câmera do jogo | `7-efeitos.md` (com 4 e 8) | C7 | sim |
| 13 | Tinta de tier calibrada só para o goblin | [leitura] constantes da pele do goblin usadas em todas as espécies; [visto] tiers do bugio sem leitura comum | `4-criaturas.md` (com 1) | C5 | sim |
| 14 | Efeitos fora da linguagem de tinta: projétil em esfera lisa, Faísca com mais de uma cor, pé do fogo cortado reto | [leitura]; [visto] bola amarela chapada em foto da HUD (de 19/12) | `7-efeitos.md` (com 1) | C5, C7 | sim |
| 15 | Custo: engasgo regular sem causa achada, nenhuma medida de placa de vídeo e ruído de 25,6% | [medido] 3,95, 4,55 e 4,96 ms no mesmo roteiro e executável, cada um com outra janela do jogo aberta junto | `8-desempenho.md` | C8, C9 | sim |

Por onde começar: o item 1 foi corrigido em 23/12/2026. Os itens 7 e 9 não esperam decisão sua. Os outros esperam as respostas da última seção.

**Movimento** entrou em 27/12/2026 e tem lista própria, por ordem: `9-movimento.md`.

## O que a autocrítica ainda não enxerga

| Falta | O que fecharia |
|---|---|
| Luta em quadros seguidos com a câmera do jogo, e parada de impacto e tremor no relógio da captura (C7) | código novo no jogo, só de captura |
| Cintilação fora das 10 h com céu limpo, na chuva, com a câmera girando, e com limite que reprove (C1) | código novo no jogo, só de captura |
| Traço de criatura e de morador à distância (C2) | uma ordem nova de roteiro que ponha o bicho ou o morador parado num ponto: código novo no jogo |
| Traço do herói em duas alturas de janela (C2) | só rodar: os comandos estão em `references/rubrica.md`, C2 |
| Número para sombra no rosto e borda do cabelo (C3, C4): hoje há faixa de luminância e cor por caixa, o resto é olho | máscara por classe de material na captura: código novo no jogo |
| Cabelo em movimento sob a luz do mundo (C4) | quadros seguidos num roteiro de contraluz: código novo no jogo |
| Roupa, couro e metal sob a luz do mundo | só rodar: `-zxroupa vaqueiro` junto com um roteiro `-zxponto` |
| Passagem contínua de clima e de luz (C6) | código novo no jogo, só de captura |
| Matriz de luz e clima (110 fotos), fundo do lago e caverna no executável de hoje (C6) | só rodar |
| Cor das telas (menu, inventário, escolha do herói) contra o vale (C5) | só rodar, no mesmo executável |
| Folha de estilo aprovada (alvo, não retrato) | suas respostas abaixo |
| Tempo da placa de vídeo, chamadas de desenho, placa média e ruído de custo com uma janela só (C8) | medidor de placa: código novo no jogo; o ruído é só rodar com a máquina livre |
| Os dois heróis nas capturas de luz, ambiente e efeitos | só rodar com `--herois kaya,anahi` |
| Habilidades sem captura: Lufada, plataforma de gelo, arma arremessada, runas de noite e na chuva | código novo no jogo, só de captura |
| `-zxink` (medida do traço dentro do jogo) não roda com Kaya nem Anahí [medido: saída 1] | conserto pequeno no jogo; enquanto isso vale `contorno.py` nas fotos do roteiro |

Fechadas em 23/12/2026: padrão parado (nasceu `xadrez.py`); leitura errada do `custo.csv` pelo `custo.py`;
quem cuida dos textos comuns (`SKILL.md`).

## Perguntas para o dono

1. De longe, o contorno dos personagens deve ir sumindo aos poucos (como hoje nos moradores) ou continuar
   visível? (Em 29/12/2026 o do herói passou a afinar aos poucos, sem sumir; falta o comentário dele.)
2. A sombra dos personagens deve ter a mesma cor da sombra do cenário (azulada) ou continuar mais quente e
   arroxeada? (Heróis respondidos em 29/12/2026 pela imagem de referência: quente. Falta o resto.)
3. No rosto, a passagem da luz para a sombra deve ser um corte seco ou uma passagem macia? E o rosto deve
   obedecer à luz sempre, mesmo quando a franja joga sombra nele, ou ficar protegido? (Em 29/12/2026 a referência
   dele mostrou corte nítido; a sombra da franja segue sem resposta.)
4. Quando o sol está atrás do herói, o cabelo deve ganhar uma borda clara? (Respondida em 29/12/2026 pela referência: sim, um fio quente.)
5. A noite deve ficar mais escura e com mais contraste, mesmo que o caminho fique mais difícil de enxergar?
6. De noite, os personagens podem ficar mais claros que o cenário para se destacarem, como acontece hoje?
7. No pôr do sol e no amanhecer, o chão deve pegar a cor quente do céu em vez de ficar frio e azulado?
8. O capim em volta da fogueira e dos lampiões deve se iluminar, mesmo que o jogo fique um pouco mais pesado?
9. A magia de raio (Faísca) deve ter uma cor só em tudo: amarela, violeta ou azul-branca?
10. Um inimigo mais forte deve ter a mesma cor de aviso em todas as espécies?
11. O herói que entra em casa durante a chuva deve continuar molhado ou secar debaixo do teto?
12. Qual é a meta de desempenho: 60 quadros por segundo em 1080p numa placa média, ou 144 no seu monitor?
13. Posso acrescentar ao jogo código que serve só para medir e capturar (tempo da placa de vídeo, uma luta
    que se repete igual, clima fixo nas capturas dos bichos)? Isso pede gerar o executável de novo.
14. DLSS e FSR 2 não existem no pipeline atual (Built-in). O caminho é migrar para o URP **e** subir para a
    Unity 6.7, e eles pedem desligar o antisserrilhado que hoje segura a borda das folhas. Quando você quer
    fazer essa migração, que o GDD já prevê para antes do lançamento? Detalhe em
    `references/especialistas/8-desempenho.md`, seção 5.7.

## Respostas assumidas em 23/12/2026

O dono delegou as 14 respostas ("assuma da forma que o jogo fique o melhor possível para o nosso padrão"). Elas
valem como alvo da folha de estilo até ele rever alguma ao ver o resultado no executável. Cada uma só está
cumprida depois de passar pelo ciclo (antes e depois, olhado e medido).

| # | Decisão | Por quê |
|---|---|---|
| 1 | O contorno afina aos poucos com a distância, por uma conta só para herói, morador e criatura, e some de forma suave só depois de 50 m. Nunca engrossa em proporção à figura | hoje a cabeça do herói vira um ponto de tinta a 40 m e o morador perde o traço aos 33 m; traço que some de repente pisca |
| 2 | Uma família de sombra só: a do cenário (fria, azulada). A pele guarda um pouco de calor dentro dela, para não ficar cinza | personagem e mundo pintados pela mesma mão (C5) |
| 3 | Corte seco, de borda limpa e com uma dureza só. O rosto fica protegido: a sombra da franja entra simplificada, sem manchas soltas nem cunhas | rosto é o que mais se olha; duas durezas lado a lado leem como defeito |
| 4 | Sim: borda clara e fina no cabelo, vinda da direção do sol e não da câmera, discreta | o cabelo contra a luz hoje é uma massa escura; efeito sutil é o gosto da casa |
| 5 | Noite um pouco mais escura e com mais contraste, com a lua desenhando silhuetas; o caminho continua legível | a noite de hoje é chapada; escuridão que esconde o caminho atrapalha jogar |
| 6 | Personagens recebem a mesma luz do cenário. O destaque de noite vem do contorno e da borda de lua, não de luz própria | hoje eles parecem recortados sobre o fundo |
| 7 | Sim: o chão pega o quente do céu na aurora e no poente, e o intervalo sem luz direta ganha uma luz baixa de transição | céu quente sobre chão frio quebra a hora mais bonita do dia |
| 8 | Sim, em raio curto em volta de fogueira e lampião, desde que o custo fique dentro do ruído medido (C8) | capim escuro encostado no fogo denuncia o truque |
| 9 | Uma cor só para a Faísca: azul-branca, com miolo branco | amarelo briga com a Brasa; violeta briga com as tintas de tier |
| 10 | Sim: a mesma cor de aviso por nível em todas as espécies, recalibrada por espécie para ler igual | o jogador aprende o código uma vez |
| 11 | Seca debaixo do teto, aos poucos, e volta a molhar ao sair | é o que o cenário já faz |
| 12 | Piso de 60 quadros por segundo em 1080p numa placa média; 144 no monitor do dono é desejável, não obrigação | o piso é o que decide se uma mudança visual cabe |
| 13 | Sim, só atrás de bandeiras `-zx` de captura, sem tocar o jogo normal, e com executável novo conferido | várias checagens (C1, C2, C7, C8) não fecham sem isso |
| 14 | Não migrar agora. Primeiro fechar a folha de estilo e as deficiências no Built-in; a migração para o URP com Unity 6.7 fica para antes do lançamento, como o GDD prevê, e o DLSS vem com ela | migrar reescreve os 62 shaders à mão e desliga o antisserrilhado das folhas; fazer isso com o estilo ainda aberto dobraria o trabalho |
