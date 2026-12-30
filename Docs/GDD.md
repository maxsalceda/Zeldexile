# Exzel — Documento de Design (v0.2)

> "Exzel" é o nome do jogo (o nome de trabalho era "Zeldexile", que continua nas pastas e no código). Universo, nomes, arte, música e UI são próprios.
> **Padrão de design: tudo neste jogo segue a Bíblia de Design no formato de *Breath of the Wild***
> (documento vivo: [claude.ai/code/artifact/a37f7bd0-7e67-4e64-8dee-852e05bb0b9a](https://claude.ai/code/artifact/a37f7bd0-7e67-4e64-8dee-852e05bb0b9a);
> cópia em [Docs/Biblia-de-Design.md](Biblia-de-Design.md) quando exportada).
> Copiamos o que o jogo de referência **faz**, nunca a **cara** dele (nada de nomes, arte, ícones, UI ou mapas dele).
> **História, herói, vilão e mundo:** [Lore.md](Lore.md).

## 1. Gancho central

**O mundo tem uma física e uma química únicas, e tudo que o jogador faz passa por elas.**

Toda ferramenta é dada no início e nunca é substituída: a profundidade vem de combinar as ferramentas com o
mundo (gameplay multiplicativo). Um projétil de fogo acende grama, a grama cria uma corrente de ar, a corrente
leva o planador ao topo da mesa. A mesma regra vale para inimigos, armas, clima e comida.

## 2. Pilares (da Bíblia)

1. **Gameplay multiplicativo**: poucas ferramentas genéricas que combinam entre si; o jogador inventa a solução.
2. **Mundo físico e químico**: todo objeto tem material e estado; elementos (fogo, gelo, raio, vento, água) mudam
   materiais; as regras valem igual para jogador, inimigos e cenário.
3. **Liberdade de exploração**: o mapa inteiro abre após a área inicial; curiosidade é recompensada, nunca bloqueada.

Princípios derivados: escassez cria decisão (armas quebram, stamina acaba, clima pune); descoberta sem tutorial;
silêncio como padrão; mesma regra para todos.

**Proibido (rejeição automática):** classes, nível de personagem, XP, árvore de talentos, armas indestrutíveis (além da âncora), cura comprável, muro invisível, marcador de quest
para lugar não visto, puzzle com solução única, regra que vale só para o jogador.

## 3. Jogador

| Sistema | Regra | Valores |
|---|---|---|
| Vida | Medida em pontos na barra vermelha da HUD; +4 de vida máxima por 4 Orbes Espirituais; vida temporária (dourada) de comida | 40 → 108 pontos |
| Escudo de energia | Camada sobre a vida que leva o golpe primeiro (depois da vida temporária); volta sozinho. Só vem de itens e passivas | 0 pontos de base, e por enquanto nenhum item dá; quando houver, recarrega em 2,5 s após 4 s sem levar dano |
| Mana | Barra azul; paga a onda do Traje do Jacarandá (Anahí); volta sozinha | 40 pontos; 2/s; a onda gasta 6 para se erguer e 4/s |
| Itens no chão | Só entram na bolsa com F, nunca sozinhos | Armas e roupas a até 2,4 m; materiais a até 1,8 m, todos de uma vez; com várias coisas ao alcance, F serve a mais próxima; uma pessoa só é servida com a mira do centro da tela sobre ela, e aí vem antes das coisas |
| Frascos | São itens (seção 9): dois lugares, Q e E, para qualquer tipo, e qualquer um deles pode ficar vazio. Um gole devolve aos poucos | O herói começa com vida 60 % em 1,5 s e mana 70 % em 1,5 s, 3 goles cada; um inimigo derrotado enche 1/6 do frasco em uso; estátua, panela e renascer enchem inteiro |
| Teclas que mudam | 4, na tela Teclas (K): golpe, golpe pesado e os dois frascos | Padrão: esquerdo golpe pesado, direito golpe/mirar, Q e E frascos |
| Stamina | Barra âmbar (Vigor) com rodas de 1000 unidades; Vessels de 200 (4 orbes); 3 rodas no máximo; zerar exaure até encher | Corrida 132/s, escalada 114/s (lateral 50 %), salto de escalada 180, nado 12/s (24 com um toque no Shift, 48 segurando), planador 30/s, mira aérea 300/s; regen 50/s após 0,5 s; exausto, só anda até a roda encher; na água, boia até encher, sem perder vida |
| Movimento | Caminhar 1,6 m/s só com WASD (Anahí de mãos livres, 1,3), trotar 4 m/s com um toque no Shift, correr 7 m/s segurando, controle no ar 4 m/s, escalar 2 m/s, nadar 1,4, 2,4 ou 3,8 m/s, com o mesmo botão do andar | Chuva: escalada +20 % e escorregões |
| Mergulho | Ctrl na superfície; nada para onde a câmera olha a 2,4 m/s (3,6 com um toque no Shift, 5,8 segurando), com o gasto do nado; prende o ar; sem vigor, sobe sozinho | 40 s de ar, volta em 3 s na superfície; sem ar, 4 de vida a cada 1,5 s |
| Queda | Sem dano até 6 m; 1 coração até 12 m; +1 por 3 m; morte a 30 m; planador aberto ou água funda anulam | |
| Dano recebido | `max(1, ataque − defesa)`; fogo, raio, queda e clima ignoram defesa | |
| Dano causado | ataque da arma × multiplicador × bônus Potente; furtivo ×8, congelado ×3, último golpe ×2, crítico ×1,5 | Chance de crítico só vem dos itens |
| Inventário | Tecla I: um painel à direita, nunca mais largo que metade da tela; no resto o jogo segue à vista sob uma cor, com a câmera ao lado para o herói não ficar atrás do painel. O herói do painel está sempre no mesmo repouso, de frente e com as armas guardadas, faça o que fizer o do mundo; ele fica entre os espaços (duas mãos, elmo, peitoral, luvas, calça, botas e os dois frascos; a primeira arma e o arco dividem um espaço, em duas abas), sobre a mochila de 5 × 10, limite de 50 coisas, onde fica tudo o que se pega, inclusive frutas e o que os bichos soltam (uma pilha por tipo, com a quantidade) e as flechas, que não têm espaço próprio: o arco usa as que houver ali. Com a mochila cheia, o que se pega fica no chão, e o que vem de baú, missão ou presente cai aos pés do herói; nada se perde; o cartão de cada item mostra a diferença para o equipado | Cada item fica no espaço da mochila em que foi solto (sobre outro, os dois trocam); só o que chega procura o primeiro espaço livre. Clique equipa ou guarda, arrastar leva ao espaço, Shift + clique põe na segunda mão, direito larga no chão (de uma pilha, uma unidade; com Shift, todas) (no frasco, Shift + clique põe na direita), C melhora a raridade, arrastar o herói gira |
| Duas mãos | Segunda mão: um escudo ou outra arma, só se **as duas forem de uma mão**. Lança, cajado e arma de duas mãos ocupam as duas e são guardados **nas costas** (regra do dono, 28/12/2026); o que não couber volta para a mochila. Com duas armas, cada corte acerta de novo 0,1 s depois com 50% do dano da segunda (só quando a mão esquerda já a sacou, logo depois da primeira), e não há guarda | Escudo = defesa, segunda arma = dano |

## 4. Travessia

Escalar qualquer superfície íngreme (menos a Árvore Anciã, de onde o herói sempre escorrega até o solo), planar de qualquer altura (correntes de ar quente sobem), nadar, esquivar.
**Trava de mira** (R, roda do mouse ou LB): um toque trava no inimigo visível mais próximo do centro da tela até 22 m (28 m se ele já
persegue o herói), com preferência pelos que já o notaram, e outro toque solta. Uma seta âmbar cai sobre ele; a câmera o acompanha e o herói anda em volta sem lhe dar as costas,
menos quando corre. Mouse ou analógico direito para o lado passa ao inimigo daquele lado. Quem cai passa a trava ao próximo que esteja lutando a até 14 m. Ela se perde a mais de 34 m,
depois de 2,5 s sem linha de visão, ao escalar, planar e nadar, ou quando o herói renasce em outro lugar. Travado ele não escala parede, e
criatura nenhuma serve de parede. Quem está grudado nele (geleca) não vira alvo novo nem faz o corpo girar. Segurar o botão ergue o escudo e trava só enquanto segura. O arco puxado
já abre mirando o peito do alvo e depois fica livre; enquanto ele está puxado a trava não troca de dono. Sem inimigo por perto, o botão leva a câmera para trás do herói.
Esquiva no fim do telegrafo do inimigo = esquiva perfeita, câmera lenta e **Rajada** (ataques 3× mais rápidos).

## 5. Química do mundo

| Superfície | Fogo | Gelo | Raio | Vento |
|---|---|---|---|---|
| Grama | Queima, espalha e gera corrente de ar | — | — | Espalha fogo próximo |
| Grama queimando | — | Apaga | — | Espalha mais rápido |
| Água | — | Pilar de gelo (3 ativos no máximo, derrete) | Eletrifica (dano em quem está na água) | — |
| Gelo | Derrete | — | — | — |
| Metal | Aquece | — | Conduz para metais vizinhos (raio salta 3×) e ativa mecanismos | — |
| Criaturas | Queimam (1/4 por 0,5 s) | Congelam 1,2 s; próximo golpe ×3 | Paralisam 2 s e soltam a arma | Empurradas |

## 6. Magia

Os heróis não têm magia própria: as quatro runas (Brasa, Geada, Faísca e Lufada) saíram em 28/12/2026, a pedido do dono. Poder
mágico vem do que se veste, como a onda do Traje do Jacarandá. Os elementos da seção anterior continuam valendo para o
mundo, os inimigos e os itens.

## 7. Armas, arcos e escudos

- Classes: uma mão (combo 4, Rajada 7), duas mãos (×1,5 ataque, combo 3, Rajada 4), lança (×0,7 ataque, ×1,3
  durabilidade, combo 5, Rajada 9), arco, escudo.
- **Uma arma para cada modelo** (regra do dono, 28/12/2026): Galho seco e Espada; Tronco pesado, Machado de lenhador e Montante;
  Lança; Arco; Escudo; Cajado da Arara-azul. Duas espadas diferem na força e nos atributos, nunca no nome. Arma nova só entra com modelo novo.
- Força (tier 0 a 4; no futuro, sorteada com os atributos), uma mão: ataque 4/10/18/26/36, durabilidade 8/20/26/32/40. A força 0 é o Galho
  e o Tronco; o Machado é a 1 das duas mãos e o Montante, da 2 em diante.
- A Âncora (arma que não quebra e descansa 8 min) existe na regra, mas nenhuma está no jogo até ter modelo próprio.
- Cada golpe que acerta consome 1 de durabilidade; o último golpe causa dano dobrado; arremesso quebra a arma
  (dano dobrado se estava gasta). Escudo bloqueia até sua guarda; defesa perfeita (pular com o escudo erguido)
  não gasta nada e atordoa.
- Modificadores só em armas do mundo (nunca de loja), a partir de 120 pontos de escala: Ataque+, Durabilidade+,
  Crítico, Arremesso longo, Tiro rápido, Tiro triplo, Guarda+.
- Bolsas: armas 6 → 16, arcos 4 → 10, escudos 3 → 14; 170 guizos para o máximo.

## 8. Inimigos

Famílias: Goblin do Mato (a primeira criatura do jogo, no Vale de entrada), Bugio Ruivo (o vigia do bosque), Geleca do Aguapé (o slime das margens, só de dia), Andirá-lume (o morcego em bando, só no escuro), Flamirubu (a ave que bica nas margens, só de dia), Troll da Lapa (o grandalhão de porrete da caverna), Mapinguari (o chefe escondido na Mesa Norte), Ipupiara (o chefe da praia, que caça por baixo da areia), Cascudo (grunt), Brutamontes, Lagartão, Vigia (santuários), Juba de Ferro (elite), Gigante, Golem,
Sentinela. Tiers vermelho → azul → negro → prateado com HP ×3 (Goblin do Mato 14/42/120/360; Bugio Ruivo 30/90/270/810; Geleca do Aguapé 9/27/81/243; Flamirubu 20/60/180/540; Troll da Lapa 90/270/810/2430; Cascudo 12/40/130/400; Brutamontes 45/120/300/900;
Juba de Ferro 1500/2250/3000). O tier define a arma carregada (0-1/2/3/4). Percebem por cone de visão e audição
(chuva reduz à metade); dormem à noite (21:00–05:00); deixam cair a arma e partes fixas.
**Goblin do Mato**: ronda perto de casa, pula e provoca por cerca de 1 s ao notar o herói, avisa os outros a até
9 m, alterna golpe de cima e golpe largo (0,6 s de preparo) e fica 0,55 s aberto depois de cada um. Larga a arma, o
ouriço de castanha e, às vezes, a lasca de ferrugem lunar. O corpo vira pó de ferrugem em 3,7 s.
**Geleca do Aguapé**: slime das margens do lago e dos riachos, em grupos de 2 ou 3 a no máximo 4,5 m da água.
Corpo redondo de gel verde-azulado, translúcido, com dois olhos e uma semente lilás de aguapé no miolo; sem ossos,
tudo é esmagar e esticar. Só aparece de dia (06:00–18:00): ao pôr do sol escorre para dentro do chão em 1,5 s (se
estiver em luta, só depois de esquecer o herói) e ao nascer do sol brota de novo em casa. Não dorme nem conta para
a Lua de Sangue antes de amanhecer. Sente o herói a até 9 m, por todos os lados; anda aos pulos (0,72 s cada, só
avança no ar, 2,5 m/s em perseguição); para atacar se achata por 0,7 s e se atira de corpo inteiro (alcance 1,5 m).
Se o salto acerta, ela gruda no herói e suga 1 de vida por segundo até somar 5 (sem armadura e sem
interromper o herói; o corpo dela fica rosado a cada gole); então solta com um pulo para trás e leva 2,6 s para
saltar de novo. Qualquer golpe a derruba antes; o escudo impede o grude e a defesa perfeita a atordoa. É a criatura mais fraca: ataque 2/6/12/22. O tier muda a água (verde do lago, azul
fundo, tinta da noite, prata) e o tamanho (+16% por tier). Estoura em gotas e some em 1,15 s. Larga gota de geleca
e, às vezes, flor de aguapé.
**Bugio Ruivo**: macaco do bosque que luta com um bastão de raiz, em bandos de 2 ou 3 (o terceiro é um tier acima),
sempre dentro da mata fechada, em volta de uma clareira de treino de 6,5 m. Anda em pé, e calmo treina as formas
sozinho ou se coça apoiado no bastão. Ao notar o herói ronca por 1,75 s: todas as criaturas a até 25 m ouvem, de
qualquer família (os vigias do desfiladeiro são ouvidos a 70 m e chamam o acampamento de goblins do bosque). De longe
(mais de 6,8 m) rebate uma ou duas pinhas com o bastão (0,8 s de preparo; o escudo segura e a defesa perfeita devolve) e vem
correndo a 4,3 m/s. Em guarda, rodeia o herói de frente para ele e decide o golpe antes de chegar perto, nunca um dos dois últimos:

| Forma | Aviso até o contato | Alcance e arco | Dano |
|---|---|---|---|
| Pancada de cima | 0,62 s | 2,5 m, 26° de cada lado | 100% |
| Varrida baixa | 0,60 s | 2,5 m, 110° | 90% |
| Estocada | 0,54 s (avança 1,1 m) | 2,4 m, 18° | 100% |
| Sequência de três | 0,58 / 0,98 / 1,54 s | 2,3 / 2,0 / 2,5 m | 55 / 55 / 80% |
| Salto com a vara | 1,04 s (de 3,3 a 5,1 m) | 2,5 m, 26° | 115% |

Depois de golpear costuma recuar num mortal. O golpe armado não se interrompe; na volta do golpe ele cede, mas apanhou
três vezes seguidas, escapa no mortal. A defesa perfeita o deixa atordoado por 2 s. Só um do bando entra de cada vez: depois
de duas ou três formas passa a vez, e quem espera rodeia, provoca ou rebate uma pinha. Ataque 5/12/22/38. O bastão não cai.
Larga pinha de araucária, barba-de-velho e, às vezes, lasca de ferrugem lunar. Tempos e alcances em `Domain/BugioStaff.cs`.
**Andirá-lume**: morcego pequeno (0,85 m de asa a asa), roxo, de orelhas enormes, olhos amarelos e uma folha no focinho que brilha azul.
Só ataca em bando, de 10 a 14, e só no escuro: na Lapa da Mãe-d'Água a qualquer hora (dois bandos, dormindo pendurados no teto) e em
cinco lugares do vale entre 18:00 e 06:00 (ao amanhecer vão embora). Notam o herói a 12 m, guincham, juntam-se na frente dele com os olhos
acesos por 1,15 s e mergulham em ondas de 6; cada mordida tem ataque 2. Cada um cai com qualquer golpe. **O escudo segura a onda inteira** como
um golpe só e deixa os 6 tontos ao alcance da espada por 2,4 s (na defesa perfeita, o bando todo, por 3,6 s): um contra-ataque leva
vários. A esquiva também evita. Restando 2, fogem. O bando desfeito dá carga aos frascos e larga âmbar, e só volta na noite seguinte.
**Flamirubu**: flamingo com cara e gênio de urubu, de 1,7 m, em sete bandos de 3 ou 4 nas margens do Lago Espelho e dos riachos (nos bandos de 4,
o último é um tier acima), longe das gelecas. Só aparece de dia (06:00–18:00): ao pôr do sol o bando levanta voo, um atrás do outro, e ao
amanhecer pousa de volta (se estiver em luta, só parte depois de esquecer o herói). Descansa numa perna só, olha em volta e cata comida no chão.
Percebe o herói a 13 m; abre as asas e grita por 1 s, e o bando inteiro vem. Corre a 5,4 m/s, mais do que o trote do herói (4) e menos do que o
pique (7). Bica com 0,45 s de preparo e alcance de 1,65 m, até duas aves ao mesmo tempo, enquanto as outras rodeiam; cada bicada tem ataque
4/10/18/32. O escudo segura e a defesa perfeita atordoa. Entra na água rasa (até 0,5 m), mas não nada. O tier muda as penas rosas (azul do rio,
fuligem, prata). Larga pena de flamirubu e, às vezes, bico de gancho.
**Troll da Lapa**: os dois grandalhões da toca da Lapa da Mãe-d'Água, no lugar dos goblins que moravam ali (pedido do dono: na caverna, trolls).
Têm 2,6 m (o herói bate no peito deles), pele cinza-azulada com musgo e cristais no ombro, presas, moicano e tanga de palha, e um porrete de tronco
cravejado de cristais, que só soltam ao morrer. Nas costas trazem, em ocre já gasto, a espiral e as águas da galeria da Lapa, e três cicatrizes de garra. São dois indivíduos, não o mesmo troll duas vezes: o segundo é canhoto (o porrete na mão esquerda, os cristais no
outro ombro), 6% menor, e cada um tem o tempo dele para respirar, se coçar, se sentar e se levantar. A tanga tem uma aba na frente e outra atrás: de pé, as duas pendem da bainha do saiote e vão com as coxas (a da
frente cai no vão delas, com as duas pontas do nó da cintura pendendo sobre ela); sentado, a da frente fica no colo e a de trás se deita no chão, para trás dele, com a barra desfiada aberta; morto, a da frente cai da barriga para o vão entre as coxas. Por baixo passa uma tira de palha entre as pernas. De dia um cuida do fogo (de tempos em tempos enfia a
ponta do porrete nas brasas, cutuca três vezes, tira a ponta acesa, assopra e solta fagulhas) e o outro vigia a boca do corredor por onde se entra, olhando para ele; a cada 45 a 75 s trocam de posto (quem vigiava volta ao fogo e só então o outro vai), por caminhos medidos na rocha, em volta
da fogueira e um do outro. Parados, respiram, escoram-se no porrete fincado no chão, trocam o peso de uma perna para a outra, correm a cabeça pela toca e farejam o ar; de vez em quando coçam a barriga e bocejam, nunca os dois no mesmo instante. De noite (21:00–05:00) cada um volta
para onde dorme, vira-se para o fogo, senta-se no chão (o traseiro no chão e os joelhos altos, em 2,5 s), o segundo de 6 a 10 s depois do primeiro (mais, se vier da vigia), e dormem
sentados, roncando, com a mão livre sobre a canela; de manhã se levantam sozinhos (2 s), um de 4 a 7 s depois do outro, e cada um vai
para o posto do dia: o da vigia atravessa a toca, e o segundo, que dorme a um passo do lugar dele junto ao fogo, só dá esse passo. Dormem sentados nas nádegas, com o tronco pousado para um lado: ombro caído, cotovelo no joelho, mão na canela.
Notam o herói a 16 m (dormindo, só ouvem quem chega bem perto). Quem dormia leva 2 s para se levantar e não dá um passo antes disso; de pé, urra por
2,4 s. O outro, se dormia, acorda com o urro (de 0,35 a 0,7 s depois de a boca abrir); acordado, vira-se de 0,5 a 0,9 s depois; nunca urram juntos. Vêm a 2,7 m/s, menos do que o trote do herói (4). O golpe começa a 2,6 m e leva 1,05 s para chegar (a mão livre aponta o herói, em garra, enquanto o porrete sobe): alternam a pancada de cima
(levanta terra e treme a câmera) e a varrida; ataque 12/26/46/80. Cada golpe joga o herói uns 2 m para trás (a metade, com o escudo) e pede 1,2 s de
fôlego ao troll. São pesados: o que empurra os outros empurra o troll pela metade, e eles não giram nos calcanhares: viram a no máximo 150°/s (100°/s
passeando) e só pisam para onde olham (dão a volta em arco, em passos curtos). O pé que apoia fica onde pisou (`FootHold`): a perna cede e, se o corpo se afasta demais, ele dá um passo em vez de escorregar. Cada pé acompanha a altura e a inclinação do chão embaixo dele, e o porrete desce até o chão na pancada; na mão de quem morre, ele cai para o lado que não tem rocha nem o corpo do outro. Sentado, o corpo se inclina com o chão, e nádegas, coxas e pés se apoiam nele. Quem é notado pelas costas deles vê o troll dar a volta primeiro, com
passos, e só então urrar; urrando, ou puxando o porrete de volta depois do golpe, ele não vira. Só começam um golpe com o herói a menos de 35° da frente;
com o golpe armado acompanham devagar (45°/s) e nos últimos 0,35 s não acompanham mais. A pancada de cima só pega quem está a menos de 25° da frente (dá
para sair de lado), a varrida pega quase toda a frente (85° para cada lado: aí é recuar ou erguer o escudo) e nenhuma das duas pega quem está nas
costas: quem corre em volta ganha as costas do troll. Os dois não se amontoam: mantêm 2,4 m um do outro, quem chega depois cerca o herói pelo lado (onde a rocha não deixa, espera atrás em vez de se espremer), só um
arma golpe por vez (o outro só levanta o porrete 1,3 s depois de o golpe do primeiro bater) e contornam a fogueira e o corpo caído do outro. **Revezam-se:** com o outro à espera por perto, quem golpeou
passa a vez, recua de frente até 3,1 m do herói (nunca dá as costas) e só volta a golpear depois do outro ou se ele demorar 3,6 s. Quem espera a vez provoca: bate duas vezes o
porrete no chão e chama o herói com a mão livre; se o herói vier para cima, larga o gesto no meio. Com o herói colado na barriga (a menos de 1,7 m),
o troll recua um passo pesado, de costas, antes de armar o golpe, e o outro, se estiver às costas dele, recua junto para abrir espaço; com rocha ou fogo atrás, ou seguido passo a passo, golpeia de onde está. A barra de vida e os avisos
(!, zz) acompanham a cabeça dele, de pé, curvado ou sentado. A barra e o "zz" de quem está atrás de outra criatura grande não aparecem, para não cair no rosto de quem está na frente; o "!" aparece sempre. O tier muda a cor da pele (azul do rio, carvão, prata); o carvão é ardósia escura, que separa luz
de sombra e deixa ver o rosto. Na luz fria dos cristais e das bocas da caverna a sombra da pele perde o violeta e a pele ganha calor na medida do frio da luz,
para o troll comum não passar pelo azul. A pancada de cima levanta um anel baixo de poeira e pedrinhas que quicam e somem, na cor da luz do lugar. Ao apanhar, dobram-se com a mão na barriga. Mortos, cambaleiam, caem sentados e então de costas,
para onde não há pedra; a cabeça bate, quica e assenta, o corpo assenta no relevo e vira pó em brasa; morto dormindo, tomba de
onde está sentado e o porrete fica onde estava. A presa de troll (e, às vezes, pederneira e âmbar) só aparece quando o corpo vira pó, onde ele estava; o item sorteado, quando há, cai junto, no mesmo instante.
**Dormideira-brava** (não é inimiga): planta carnívora de 1 m, 34 pés em 12 lugares úmidos ou sombreados do vale, sempre fora das estradas. Cochila; ergue-se e
acompanha quem passa a 3,2 m; morde só quem chega a 1,35 m, depois de recuar por 0,42 s (ataque 4). Dá para sair, esquivar ou erguer o escudo. Um golpe a faz se
encolher por 7 s. Não persegue, não morre, não larga nada e não entra na trava de mira.
**Mapinguari**: chefe secreto do alto da Mesa Norte. Nada o anuncia: nem mapa, nem placa, nem ruína (pedido do dono, para
quem o descobrir). Ciclope de 6 m com elmo, colete, espada e escudo de
pedra; vida 12000, ataque 340, um só tier no mundo. Lento (anda a 2 m/s) e com avisos longos. Nota o herói a 26 m, não
sai do alto da mesa e volta para casa, com a vida cheia, se ele fugir para além de 52 m. Não dorme, não congela e não
é empurrado. Ataca quem aparecer, fraco ou forte
(regra do dono em 22/12/2026). Cada golpe da espada tira **no mínimo 300** de vida, com qualquer armadura; só o escudo
ou a esquiva salvam. Golpes, com o aviso e a força: corte (0,96 s; ×1) e volta do corte (0,70 s; ×0,9),
giro (0,92 s; ×1,1), pancada vertical (1,22 s; ×1,5), estocada (0,94 s; ×1,2), escudada (0,60 s; ×0,8) e pisada (1,02 s;
×0,7, com uma onda no chão até 9 m que se evita pulando). A lâmina só acerta onde ela passa de verdade. De longe
investe com o escudo na frente; apanhando muito, se fecha atrás dele. **Raio**: o olho carrega por 1,4 s com linhas
finas mostrando de onde vai partir; o laser nasce na pupila já dividido em 9 a 12 feixes, que giram em círculo em volta de
um feixe central mais grosso, e o círculo inteiro varre a mesa de um lado para o outro e volta (40° para cada lado, 3 voltas,
6,4 s), com a cabeça acompanhando. Três variações: um círculo, um círculo que abre e fecha, dois que se cruzam. O meio da
varredura acompanha devagar o herói (dano canalizado: 30 de vida por segundo de contato, sem armadura nem escudo). Pedra segura o raio: as rochas
grandes da mesa são abrigo. Na metade da vida fica furioso: 16% mais rápido, mais raios, menos pausa. Defesas perfeitas
e muita pancada o desequilibram até cair sobre um joelho por 4,5 s. Larga um item raro, 4 âmbares e um núcleo ancestral.
**Ipupiara**: chefe da praia leste da Mata da Juçara, de 9 m do focinho à ponta da cauda; um só no mundo, vida 1000, ataque 24. Lugares e modo de lutar são do dono (30/12/2026); os números, nossos.
Espera no fundo do mar. Quando alguém pisa na areia a menos de 36 m do lugar em que ele entra na terra, nada até o raso com a barbatana de fora, ergue-se em `cds` 455.34, -1292.19, urra, anda até
423.23, -1294.98 e **mergulha na areia**. Dali em diante caça por baixo: a barbatana corta a areia, o chão treme sob o herói por 1,2 s e ele **explode por baixo**, joga o herói para o alto (×1,15) e cai mais adiante. O lugar se decide 0,6 s antes: quem corre escapa, quem anda em volta não.
De pé, alterna mordida (×1; aviso de 0,60 s), bote de até 10 m (×1,2; 0,82 s) e **giro com a cauda** (×0,9; 0,64 s), que varre tudo em volta e se evita saltando. De tempos em tempos volta para baixo da areia, ora para sair sob o herói, ora para o **salto de intimidação**: explode
para o alto diante dele, cai de frente, urra e só então ataca; a queda solta uma onda baixa de areia (×0,6) que se salta. Na metade da vida enfurece: 14% mais rápido, giro duplo e duas emboscadas seguidas. Defesa perfeita e pancada o desequilibram até cair tonto por 5 s, sem defesa. Não congela nem é
empurrado, e ninguém o acerta debaixo da terra. Se o herói foge, sobe em pedra ou cai, ele volta ao mar e se recupera. Larga um item raro, três garras e âmbar.
**Acampamentos**: os goblins vivem em grupos de 5 ou mais, sempre com pelo menos um arqueiro, em volta de uma
fogueira com abrigos, estacas, totem e alvo. No Vale dos Pomares são três: entrada (5), prado (6) e bosque (7, com 2
arqueiros e um chefe azul). Quem vê o herói avisa o acampamento inteiro; só 2 golpeiam ao mesmo tempo e os outros
rondam. O **Goblin arqueiro** é o branco, com atributos de iniciante (tier vermelho): fica longe, recua quando o herói
chega perto e solta a flecha 0,95 s depois de começar a puxar. O escudo segura a flecha; a defesa perfeita a devolve.
**Lugares do vale**: a Vila dos Pomareiros (praça, taberna e dois casões), mais duas tabernas, dois casões e um paiol
espalhados, todos com porta que abre, andar de cima, cama e panela no fogo; a **Lapa da Mãe-d'Água**, caverna com lago
e a toca de dois trolls; e as **Ruínas dos Sete Sinos**, ocupadas por cinco goblins. Baús premiam quem sobe, desce ou
mergulha. Placas dizem o que há em cada direção e os quadros de recados das tabernas dão pistas; o sino rachado conta
um pedaço da Noite da Rapyta.
**Acampamento inicial**: a jornada começa no **Pouso da Lua Mansa**, com cinco pessoas e uma função para cada: Matinta (feiticeira,
vende goles do caldeirão), Pai Justino (conselhos e descanso junto ao fogo), Carmem (compra preciosidades), Jorge (ferreiro e
guerreiro, conserta armas e vende flechas) e Cosme (dá uma fruta por dia).
**Moradores**: 22 pessoas com rotina de 24 horas (cozinhar, varrer, colher, vender na feira, conversar, dormir na própria
cama), que abrem portas, sobem escadas, se abrigam da chuva e fogem de goblins. F conversa com quem está sob a mira do centro da tela, a até 2,5 m. Treze têm um pedido (uma missão
curta); seis compram o que o herói junta, e quatro vendem flechas ou roupa. Nas tabernas e no casão da Vó Jurema a cama é paga.
O pedido descreve o lugar com palavras e o jogador marca o mapa; o **diário** (J) guarda o que pediram. Na Lua de Sangue os
contados esquecem o herói; Tico, não. O rosto deles muda: descansam de boca fechada, piscam, olham em volta, sorriem para quem
chega e, na conversa, a câmera chega perto do rosto e cada frase vem com a sua expressão.
**Escala de dificuldade**: cada morte soma pontos (até 10 por família); 60 → azul, 120 → modificadores,
180 → negro, 400 → prateado. **Lua de Sangue** a cada 5 dias à meia-noite: criaturas, frutas e
lenha renascem; baús e guizos são de uma vez só.
**Salvamento**: uma jornada, guardada sozinha e retomada em Continuar no menu ([Salvamento.md](Salvamento.md)).

**Mudar a aparência:** uma pessoa do acampamento altera a aparência dos heróis, a princípio os cabelos (decisão do dono, 30/12/2026). É a
**Chiquinha**, trançadeira, que já vive no acampamento, com a tenda ao lado da tenda do herói, o banco e o espelho. De graça, o herói fica em pé ao lado do espelho, a câmera gira em volta e cada penteado aparece na hora. A Anahí escolhe entre o rabo de cavalo e o cabelo solto; o Kaya ainda só tem um cabelo.

**Sereno**, o mascote, é um Fila Brasileiro que vive solto no acampamento: dorme de noite no canto dele, acorda se espreguiçando, passeia, fareja, deita ao sol, coça, late e recebe com festa quem volta de longe. A tecla de uso faz carinho (ele senta, fecha os olhos e às vezes dá a pata) ou joga o graveto, que ele busca e devolve aos pés do herói. Ninguém o fere e ele não luta.

## 9. Materiais, culinária e economia

Até 5 ingredientes na panela; cura dobra ao cozinhar; um efeito por prato (dois diferentes se anulam); nível 1/2/3
por potência somada (1-2 / 3-4 / 5+; cinco iguais dão o máximo); durações base por efeito + 30 s por ingrediente extra, máx. 30:00; crítico
10 % (garantido na janela da Lua de Sangue 23:30–00:15). Criaturinha + parte de monstro = elixir; comida + parte
de monstro = duvidosa; minério ou madeira = dura como pedra. Efeitos: Robusto, Energizante, Resistente (stamina),
Picante, Gelado, Isolante, Ignífugo, Veloz, Furtivo, Potente, Resistente (defesa). **Não existe cura comprável.**
Solares (a moeda) só compram armadura, flechas, cama, conserto de arma, um gole do caldeirão da Matinta (18; um efeito por 4 ou 5 min:
ataque, defesa, velocidade ou passo macio) e registro de cavalo; armas nunca. A Carmem paga 25% a mais por minério e parte de bicho.

## 9b. Itens e atributos

Todo item tem o **atributo implícito** da sua base (arma, arco, escudo e cada peça de roupa têm o seu). A raridade diz
quantos **modificadores explícitos** ele tem além disso:

| Raridade | Cor | Modificadores explícitos |
|---|---|---|
| Comum | branco | Nenhum: é a base limpa, boa para melhorar |
| Mágico | azul | 1 ou 2: até 1 prefixo e 1 sufixo |
| Raro | amarelo | 4 a 6: até 3 prefixos e 3 sufixos |
| Único | laranja | Fixos, em torno de uma regra própria e com um preço em troca |

**Prefixos**: ataque, vida, defesa, mana, dano de flecha. **Sufixos**: crítico, vida por inimigo derrotado,
recuperação de mana, desgaste mais lento (só da própria arma), velocidade, escalada, nado. Um item não repete modificador.
Só contam com o item equipado. A arma que as criaturas de um mundo endurecido carregam com um bônus (ataque +5, tiro triplo) é
mágica: o bônus ocupa um prefixo.

**Melhoria** (tecla **C** sobre o item, no inventário): Comum → Mágico → Raro, um passo por vez, em qualquer lugar. O item
guarda o que já tinha e ganha o resto por sorteio; não existe rerrola. Raro é o fim do caminho.

| Passo | Custo (nível 0 a 3 do item: tier da arma − 1, ou estrelas da roupa) |
|---|---|
| Comum → Mágico | 2 lascas de ferrugem lunar, +1 por nível |
| Mágico → Raro | 4 lascas, +2 por nível, e 1 âmbar, +1 por nível |

As lascas caem de criaturas e dos **espantalhos**: bater em um com arma sem lâmina solta 2, uma vez a cada 2 h jogadas em cada lugar. Com lâmina
ele despedaça, não solta nada, e outro, diferente, só aparece 7 dias do jogo depois. O jogo não avisa nada disso.

**Únicos** não se criam nem se melhoram. Existe um de cada por jornada: depois que cai, nenhum outro igual aparece. Por isso a
arma única não quebra; gasta, descansa 8 minutos, como a Âncora, e não pode ser arremessada. As quatro armas
únicas antigas usavam o modelo da arma comum e esperam um próprio ([Lore, seção 12](Lore.md)); a primeira com modelo é a Jura de Guaraci.

| Único | Base | O que faz | O preço |
|---|---|---|---|
| Gibão do Vaqueiro Misterioso | Gibão de couro | Até +60% de ataque, quanto menos vida tiver | −5 de defesa |
| Perneira da Mula sem Cabeça | Perneira de couro | 60% menos stamina ao correr; imune a pegar fogo | −50% de recuperação de mana |
| Punhos de Besouro | Luvas de couro | +16 de ataque de mãos vazias | −30% de ataque com arma na mão |
| Rastro do Curupira | Botinas de couro | 80% menos ruído: ouvem o herói de bem mais perto | −6% de velocidade |
| Garrafa do Saci | Frasco de mana | +25% de velocidade por 5 s após o gole, mesmo com a mana cheia | Recupera 60% a menos |
| Jura de Guaraci | Espada de duas mãos | **A definir pelo dono.** Até lá, só o que toda arma de duas mãos dá (ataque 39 e desgaste 35, os da mais forte) | A definir |

**A espada na pedra**: a Jura de Guaraci não cai de ninguém. Está fincada numa pedra atrás do Mapinguari, e nada no jogo diz isso: nem mapa, nem facho, nem conversa.
Puxar a espada (F) prende o herói a ela. Com o Mapinguari vivo, a lâmina treme e não sai; o olho dele carrega por 0,55 s e um raio só, que atravessa tudo, **mata
na hora**: não contam nível, vida, defesa, corações dourados, escudo, esquiva nem invulnerabilidade, e nada o interrompe. Com ele morto, a espada cede, sai em 1,2 s e vai para a mochila;
sem espaço para arma, fica onde está. **Uma vez tirada, nunca volta à pedra**, nem com a Lua de Sangue. Se a Lua de Sangue trouxer o Mapinguari de volta antes disso, ela volta a ser guardada.

**Frascos**: itens como os outros, com raridade, melhoria e queda. O que eles sorteiam é sobre o próprio frasco: nada soma aos
atributos do herói, fora os 5 s de velocidade ou defesa após um gole. Só enchem em uso, nunca na mochila, e ninguém vende (cura não se compra). Cada tipo é uma escolha: nenhum é melhor que outro em tudo.

| Frasco | Um gole recupera | Em | Goles | Onde está certo |
|---|---|---|---|---|
| Frasco de vida / de mana | 60 % da vida / 70 % da mana | 1,5 s | 3 | O herói começa com eles |
| Cabaça de mel / de jenipapo | 32 % da vida / 38 % da mana | 0,4 s | 5 | Baús do Casão da Fazenda / dos Barqueiros |
| Garrafada de raízes / de luar | 95 % da vida / 100 % da mana | 6 s | 2 | Baús do Paiol da Fazenda / do Torreão dos sinos |
| Frasco de guaraná | 32 % da vida e 38 % da mana | 1,5 s | 3 | Baú da Lapa da Mãe-d'Água |

Cada nível do frasco (0 a 3, pelo poder de quem o larga) soma 8 % ao que ele recupera. **Prefixos**: recupera mais, age mais rápido, mais goles. **Sufixos**: mais carga por inimigo
derrotado, enche sozinho aos poucos, velocidade ou defesa por 5 s após o gole.

**Queda**: qualquer criatura derrotada pode largar um item. A chance é baixa: 8 % no tier vermelho, +3 % por tier e
+17 % em Juba de Ferro, Gigante, Golem e Sentinela; cada morte sem item soma 1 %. Um facho de luz na cor da raridade
marca o item no chão (arma comum não tem facho). Um em cada nove itens que caem é um frasco. Dos itens que caem, no tier vermelho, 2 % são únicos, 12 % raros, 33 % mágicos e
o resto comuns; cada tier soma 1 % aos únicos e 3 % aos raros. Com todos os únicos achados, cai um raro. A arma que a criatura carregava e os materiais continuam caindo à parte.

## 10. Armaduras e acessórios

Cinco peças por conjunto (elmo, peitoral, calça, luvas, botas); defesa por peça 3 → 5 → 8 → 12 → 20 nos 4 níveis de
upgrade (materiais, nas Grandes Fadas), com luvas e botas valendo metade na base; bônus de conjunto com 3 peças quaisquer
dele no nível 2+. Cada conjunto resolve UMA pressão do mundo (frio, calor,
fogo, nado, escalada, furtividade, sentinelas) e tem alternativa por comida e por comportamento.

**Só existe no jogo roupa que tem modelo, peça por peça** (regra do dono, 28/12/2026): um conjunto pode ter só luvas, ou só botas. Hoje:
Roupa velha (camisa, calça, botinas), Traje do campo e Traje de penas (só luvas e botas), Couro de vaqueiro, Corticeira, Jacarandá e
Arara-azul (sem cabeça). Os outros entram aos poucos, cada um com o seu modelo; enquanto isso, nenhuma roupa protege do frio, só a comida.
No código, a peça que falta é um nome nulo em `ArmorCatalog`, e a captura `-zxitens` falha se uma roupa não tiver modelo.

**Macacão**: é uma peça só que ocupa a blusa e a calça. Entra no espaço do peitoral e fecha o da calça, que mostra a sombra dele,
como a segunda mão com uma arma de duas mãos. Vale o último pedido: vestir o macacão guarda a blusa e a calça na mochila; vestir uma
blusa ou uma calça guarda o macacão, e o outro lugar fica vazio. Roupa achada no chão só se veste sozinha se não tirar nada do corpo.
Conta uma vez na defesa, nos atributos e nas peças do conjunto. No código, basta a marca `jumpsuit` no conjunto (`Domain/Armor.cs`);
o primeiro é o da Arara-azul.

O **Traje da Corticeira** é o primeiro dos conjuntos que se acham escondidos no mapa: defesa 3 por peça, +5 de mana por peça
e 25% a mais de recuperação de mana com o bônus de conjunto. Tem uma versão para cada herói (na Anahí: diadema, corpete e saia; no Kaya: testeira, colete e casaca) e está escondido em cinco lugares do Vale Inicial
(`Docs/Regiao-Vale-Inicial.md`, "Traje escondido"); nunca se compra nem cai de criatura.

O **Traje do Jacarandá** (bruxa para a Anahí, mago para o Kaya): defesa 3 por peça, 10% a mais de recuperação de mana no chapéu, no corpete e na saia, e +20 de mana
com o bônus de conjunto. Na Anahí, com as cinco peças, segurar o botão de correr a transforma numa onda que corre também sobre a água, soltar lança lanças de água a até 3 m, e o
fôlego dura 10 vezes mais (`Docs/Personagem-Anahi.md`). O do Kaya ainda não tem poder. O traje não tem lugar no mundo: vem pelo console, `item jacaranda`.

## 11. Clima e sobrevivência

Dia de 24 min reais (1 s = 1 min). Frio abaixo de 0 °C (nível 1) e −10 °C (nível 2); calor acima de 40 °C e
50 °C; 1/4 de coração a cada 5 s (nível 1) ou 2,5 s (nível 2); roupa ou comida do mesmo nível anula. Raios caem
em quem porta metal (aviso de 5 s, 5 corações, ignora armadura). Fogueira anula frio nível 1 por perto.

## 12. Mundo aberto (ilha de protótipo → 5 regiões)

Regra do triângulo em 3 escalas; pontos de interesse nos picos; nunca mais de 60–90 s sem algo novo à vista;
nenhum muro invisível (fronteiras naturais). Provas (santuários) dão 1 Orbe Espiritual; Estátua da Deusa troca
4 orbes por coração ou stamina. Meta de conteúdo: 5 regiões, 80 santuários, 300 guizos, 3 masmorras + fortaleza.

## 13. Direção de arte, áudio e HUD

Low-poly pintado com toon em faixas; paleta por região; silhueta legível a 50 m; código de cor funcional
(metal brilha, madeira opaca, explosivo vermelho, tecnologia ancestral ciano/laranja, tiers de inimigo por cor).
HUD de aro de bronze, toda no canto inferior esquerdo; o alto da tela fica livre. Um mapa redondo, com o norte sempre em cima, mostra o chão em volta do
herói (80 m), para onde ele está virado e para onde a câmera olha. Na borda esquerda do mapa, o sol (ou a lua) sobe do amanhecer ao fim do dia, ao lado das
cinco noites até a Lua de Sangue; na direita, a temperatura, com as cores mudando nos limites que ferem (0, −10, 40 e 50 °C). O mapa nunca mostra inimigo nem
segredo. Ao lado, os dois frascos em círculos (o anel tem uma parte por gole).
Embaixo, saúde (fio ciano: escudo de energia; fio dourado: vida temporária), mana e vigor (avermelha quando ele está exausto) em barras finas. O fôlego é uma
barra sob o herói, só no mergulho. Hora em número e previsão do tempo não aparecem. Armas e teclas se veem no inventário (I) e na tela Teclas (K); as flechas
que restam, junto da mira, só ao mirar com o arco. Não há nível nem experiência. Prompts só com ação possível.
Música esparsa; o som do mundo guia.

## 13b. Personagem e animação

- **Corpo base (decisão oficial do dono, 30/12/2026):** todo humano criado a partir desta data, herói ou morador, parte de um de dois corpos, um feminino e um
  masculino, com esqueleto tão complexo quanto o da Anahí. Em cima dele entram roupas, sapatos, chapéus, adornos e cabelos, **tudo separado e encaixado com
  perfeição**. O corpo base não tem rosto nem cor definida: os dois são feitos para cada pessoa. Não vale para bichos e monstros.
- **Herói:** Kaya, dezenove anos, pele morena, cabelo castanho-escuro ondulado, olhos âmbar; personagem original no
  espírito da referência. Começa com camisa de linho, calça de algodão e alpercatas, sem acessório e de mãos vazias;
  roupas, joias e armas entram durante a campanha. Modelo, esqueleto e roupas em
  [Personagem-Kaya.md](Personagem-Kaya.md).
- **Equipamento visível:** espada e escudo existem duas vezes no modelo (guardados e nas mãos);
  `HeroPresenter` mostra uma versão ou outra conforme a bolsa e o estado (espada em punho por 4 s após um
  ataque, com alvo travado ou escudo erguido; escudo no braço ao defender). A lâmina
  muda de proporção conforme a classe da arma (uma mão, duas mãos, lança).
- **O arco não se carrega:** ao mirar, ele se forma na mão que o segura (0,23 s) e, ao soltar a mira, some nela (0,30 s, ou
  0,13 s quando a mão precisa de outra coisa: espada, escudo, água, rocha). Uma luz clara, verde-água, desenha a forma da mão até as
  pontas; a madeira vem atrás, depois a corda e a flecha. Atirar antes disso completa o arco na hora. É só visual: sem mana, sem som
  e sem luz no cenário (`HeroBow`, `BowMagic`). Os arqueiros goblins continuam com o arco na mão.
- **Animações por ação** (`CharacterAnimator`, procedurais sobre o rig): golpe de uma mão (alterna lateral e
  de cima), golpe pesado de duas mãos, estocada de lança, arremesso, tiro, dano, pegar objeto, defesa
  perfeita, aterrissagem pesada, salto de escalada; posturas mantidas: escudo erguido, mira com
  arco, ajoelhar (panela e estátua); locomoção: parado (olhar ao redor), andar/correr, pulo, escalada,
  planador, nado. Criaturas usam o mesmo animador com o golpe da arma que carregam.

## 14. Forma técnica

- Unity 6 (6000.6.4f1), Built-in RP no protótipo (migrar para URP antes do lançamento), Input System.
- Domínio em C# puro (`Zeldexile.Domain`, sem Unity, testado em EditMode): corações, stamina, armas, inventário,
  inimigos/escala, culinária, armaduras, clima, regras de dano. MonoBehaviours só fazem a ponte.
- Todo efeito elemental passa por um único `ImpactResolver`; golpes corpo a corpo reportam pelo mesmo evento.
- Compilação rápida do domínio fora do Unity: `Tools/DomainCheck` (dotnet build).

## 15. Decisões registradas

| Data | Decisão |
|---|---|
| 16/10/2026 | Projeto novo e independente, em `D:\19 - Zeldexile`. |
| 16/10/2026 | Visão 2.5D em terceira pessoa; Unity 6000.6.4f1 com Built-in RP; personagens low-poly com toon. |
| 16/10/2026 | Regra de arte: polígonos otimizados e arestas chanfradas; modelos do Blender por script. |
| 17/10/2026 | Pesquisa de referência aplicada: toon v2, atmosfera, grama, clima, esquiva perfeita, furtividade. |
| 17/10/2026 | **Adotada a Bíblia de Design no formato de Breath of the Wild como padrão único.** Removidos: raridades, afixos, encaixes/elos, crafting de rerrola e árvore passiva (proibidos pela Bíblia). Entraram: corações e orbes, roda de stamina de 1000, armas com durabilidade e bolsas, inimigos por família/tier com escala de dificuldade e Lua de Sangue, culinária, armaduras por pressão do mundo, calor, queda, escudo/defesa perfeita, arremesso, arco, objetos interativos (panela, estátua, armas no chão). |
| 17/10/2026 | Herói redesenhado (silhueta élfica, túnica azul, equipamento visível nas costas e nas mãos) e animações distintas por ação; a folha de poses (`Logs/preview-poses.png`) mostra todas. |
| 17/10/2026 | Custos de escalada (95/s a 2 m/s) e nado (130/s a 2,4 m/s) calibrados para a ilha atual (Mesa Alta de 26 m e lago continuam fora do alcance de uma roda); a aba "Valores propostos" da Bíblia traz 70/s e 60/s como alvo para o mapa final. |
| 17/10/2026 | Herói jogável refeito a partir da referência de seis poses (`Docs/Personagem-Aventureiro.md`) e ganhou esqueleto de 26 ossos com segmentos rígidos: coluna em dois segmentos, pescoço, mandíbula, clavículas, cotovelos, pulsos, dedos, joelhos, tornozelos, pontas dos pés e bolsa secundária. Pés plantados e altura do quadril vêm das pernas. Ossos de torção, rig facial e falanges ficaram de fora por não terem efeito numa malha rígida low-poly. |
| 17/10/2026 | **Primeira região do mundo aberto: Vale dos Pomares** (1 km², 25 setores de 200 m com ids estáveis). Região descrita em dados (`Resources/World/Regions/vale_inicial.json`) e montada em tempo de execução com sementes fixas; vizinhos futuros se encaixam pelo contrato de borda. Natureza instanciada a partir de modelos do Blender. Ver [Regiao-Vale-Inicial.md](Regiao-Vale-Inicial.md). |
| 17/10/2026 | Herói do Meshy com clipes de captura: caminhada e corrida tocam os clipes do Meshy (`Resources/Models/Skinned/Animacoes`), sincronizados com o chão. Andar passou de 4 para 1,6 m/s, o ritmo do clipe; o controle no ar ficou em 4 m/s para os saltos manterem o alcance. |
| 17/10/2026 | Clipes do Mixamo por papel: começar/parar de andar, curvas, meia-volta, correr, agachado (Ctrl), saltos parado e correndo, escalada, subida da beirada e chute (fecho do combo). O combo "Sword And Shield Slash" virou o **ataque pesado no botão direito** (toque; com arco, segurar mira), com um acerto por golpe do combo e a arma travada até o fim. |
| 19/12/2026 | Lore inicial em [Lore.md](Lore.md). Nomes próprios no lugar dos do jogo de referência: **guizos** (colecionáveis que ampliam as bolsas) e **solares** (moeda). |
| 19/12/2026 | **Jogo brasileiro, referências ao Brasil.** O mundo é **Tekoa**, o vilão é **Metuktire**, o herói é **Kaya**, o rito do vilão é a **Rapyta**, e a Árvore Anciã é uma araucária. A referência e o motivo de cada nome ficam em [Lore.md, seção 12](Lore.md#12-origem-dos-nomes-e-referências-ao-brasil). |
| 19/12/2026 | **Itens com atributos e raridade**, a pedido do dono do projeto: volta atrás na remoção de raridades e afixos de 17/10/2026. Vida inicial 40; escudo de energia sem valor de base; goblins em acampamentos de 5 ou mais com arqueiro branco; tela de equipamento na tecla I. Continuam fora: classes, nível de personagem, XP, árvore de talentos e rerrola. |
| 24/12/2026 | **Acampamento inicial com cinco moradores**, a pedido do dono: o Pouso da Lua Mansa, com tenda de feiticeira, forja, carroça de preciosidades e cestas de frutas. Entram o conserto de armas e os goles de efeito, pagos em solares; continua não havendo cura comprável. |
| 22/12/2026 | **Moradores**, a pedido do dono: 16 pessoas, conversas, 8 missões, comércio em solares e cama paga. Falas só em texto, com um murmúrio por voz. |
| 21/12/2026 | **O vale ganha lugares de RPG**, a pedido do dono: 3 tabernas de pedra, 4 casões de madeira, 1 paiol, a praça da vila, uma caverna com interior e uma grande ruína de pedras, todos no mapa (M) e nas placas. Vaga-lumes reduzidos a poucos focos. O Lago Espelho foi refeito: até 39 m de fundo, com vida própria e mergulho (Ctrl desce, Espaço sobe). |
| 22/12/2026 | **Kaya refeito do zero**, a pedido do dono: herói novo de 191 ossos e 27 encaixes, com cada roupa em malha própria, pronto para trocar elmo, peitoral, calça, botas, luvas, joias e armas. Começa de mãos vazias, com um galho e uma tampa de panela na mochila. |
| 22/12/2026 | **Raridade refeita**, a pedido do dono: Comum (0 modificadores), Mágico (até 2), Raro (até 6) e Único (fixos), no lugar de Comum/Encantado/Raro/Lendário. O jogador melhora Comum → Mágico → Raro com materiais; Único não se cria nem se melhora. Itens de jornadas antigas passam para a raridade que hoje tem aquele número de modificadores. |
| 22/12/2026 | **Inventário novo**, a pedido do dono: espaços na forma do corpo, luvas e botas como peças próprias (não há cinto), e duas mãos: a segunda aceita escudo ou outra arma, se as duas forem de uma mão. O arco fica nas costas, em espaço próprio. Jornadas antigas abrem; um escudo junto de arma de duas mãos fica na mochila. |
| 22/12/2026 | **Luvas e botas no corpo**, a pedido do dono: as do Couro de vaqueiro, do Traje do campo e do Traje de penas aparecem no Kaya, nos ícones e no chão. Sem botas ele calça as alpercatas; sem luvas, mãos nuas. |
| 23/12/2026 | **Frascos viram itens**, a pedido do dono: sete tipos, com atributos e raridade, em dois lugares que podem ficar vazios. Jornadas antigas voltam com os dois frascos de antes e o que havia neles. |
| 23/12/2026 | **Todo item pego é item da mochila**, a pedido do dono: frutas, minérios e o que os bichos soltam aparecem no inventário (I) com figura, quantidade e cartão, e podem ser largados. O fôlego no mergulho caiu de 80 s para 40 s. |
| 26/12/2026 | **A mochila não se arruma sozinha**, a pedido do dono: o item fica no espaço em que foi solto e volta nele ao continuar a jornada (`Domain/BagLayout.cs`). O que se pega do chão ocupa o primeiro espaço livre; o que é trocado ao equipar vai para o espaço do que entrou. |
| 27/12/2026 | **HUD própria, de bronze forjado**, escolhida pelo dono entre três desenhos: saem os orbes, o painel de armas, as teclas de ataque e a roda de stamina; ficam saúde, mana, vigor e, no mergulho, fôlego. A bússola é a de antes. O desenho trazia uma plaquinha de nível, deixada de fora. |
| 27/12/2026 | **HUD toda junto do mapa**, a pedido do dono, na linha da HUD do Crimson Desert: mapa redondo com o caminho do sol e a temperatura na borda, runas e frascos sempre à vista em círculos, barras finas. Saem a bússola do alto, o relógio do céu com a hora e a previsão, o medalhão da Ordem e a runa que aparecia só ao ser usada. |
| 27/12/2026 | **Golpes novos da espada de uma mão**, a pedido do dono, com ou sem escudo, do pacote "Lite Sword and Shield" do Mixamo: o combo tem três golpes (corte alto, volta com corte no peito e volta com corte baixo e passo longo) e o ataque pesado é um salto com corte de cima. A força do combo por segundo é a de antes; o pesado dá num acerto só o dano que dava em dois. Pular ou esquivar no meio do salto espera a aterrissagem. As armas de duas mãos seguem com o pesado anterior. |
| 27/12/2026 | **Andar da Anahí e corridas novas**, escolhidos pelo dono no Mixamo: ela anda com o "Catwalk", a 1,3 m/s com as mãos livres; os dois correm com o "Slow Run" sem Shift e o "Fast Run" com Shift. As velocidades de correr e o gasto de vigor não mudaram. O Kaya anda como antes. |
| 28/12/2026 | **Macacão ocupa blusa e calça**, a pedido do dono, para o da Arara-azul e os próximos: entra no peitoral e fecha a calça. A jaqueta da Arara-azul também é peitoral, então é jaqueta ou macacão, por escolha dele. |
| 28/12/2026 | **Sem magia nativa**, a pedido do dono: saem as quatro runas de Kaya e Anahí, com suas teclas e lugares na HUD. A mana fica para o Traje do Jacarandá. A Carapuça e a Garrafa do Saci passam a dar velocidade; dano de runa em item de jornada antiga vira ataque. |
| 28/12/2026 | **Só o que tem modelo**, a pedido do dono: saem os trajes furtivo, do deserto, ígneo, das águas, do escalador e ancestral, as peças sem modelo dos trajes do campo, de penas e da roupa velha, e a Carapuça do Saci. Fica uma arma por modelo: as que só mudavam de nome viram uma, com forças diferentes; saem as ancestrais, a da guarda real e as lendárias. Peças retiradas somem das jornadas salvas. |
| 28/12/2026 | **Arma única só com modelo próprio**, a pedido do dono: saem Língua do Boitatá, Fome do Corpo-Seco, Três-Marias e Casco do Tatu-canastra até terem o delas. Os atributos e o preço de cada uma ficam guardados na Lore, seção 12. Numa jornada antiga, viram a arma comum do mesmo modelo. |
| 28/12/2026 | **Jura de Guaraci**, a pedido do dono: espada única de duas mãos, com modelo próprio, fincada numa pedra atrás do Mapinguari. Puxá-la com ele vivo é morte certa por um raio do olho; com ele morto, sai e nunca volta à pedra. Os atributos o dono define depois. |
| 28/12/2026 | **O arco sai das costas**, a pedido do dono, com a ideia do AION 2: surge na mão ao mirar e some nela, com um efeito mágico discreto, nos dois heróis. A correia do peito aparece só com escudo, arma de duas mãos ou cajado nas costas. |
| 29/12/2026 | **Inventário em metade da tela**, a pedido do dono: um painel só, mais limpo, com o jogo à vista ao lado. Saem as duas placas de pedra e as onças; ficam o bronze, a grega marajoara e o sol da Guardiã. Sem os números do herói nesta primeira versão, sem aviso escrito nos espaços fechados, desenhos de fundo discretos, mochila com limite de 50 espaços (5 × 10), flechas na mochila e o arco como segunda aba da arma 1. |
| 29/12/2026 | **Pose única no inventário**, a pedido do dono: a figura da tela deixa de repetir o que o herói fazia ao abrir (correr, saltar, golpear, nadar) e fica sempre no mesmo repouso vivo, de frente, com as armas guardadas no corpo (o da Anahí é a pose parada dela no mundo); o arco não aparece. É um corpo só da tela (`UI/GearFigure.cs`), que veste o que o herói veste na mesma hora; o herói do mundo não é tocado. |
| 28/12/2026 | **Três ritmos em terra**, a pedido do dono: só com WASD o herói caminha, um toque no Shift o faz trotar e segurar o faz correr. Se o vigor acaba, ele só caminha até a barra encher por completo. A tecla V sai. Escolhas nossas, ainda não comentadas por ele: toque de até 0,2 s; o trote não gasta vigor; parar ou agachar desliga o trote; soltar a corrida volta ao ritmo de antes. |
| 29/12/2026 | **O nado segue o andar**, a pedido do dono: devagar só com WASD, um pouco mais rápido com um toque no Shift (dobro do vigor), rápido segurando (quatro vezes). O impulso aquático sai. Ficar sem vigor na água não afoga mais: o herói boia até a barra encher. Com isso o lago deixa de ser barreira: devagar, uma barra leva uns 115 m, e ele pode descansar no meio. |
| 28/12/2026 | **Armas de duas mãos nas costas**, a pedido do dono: espada grande, tronco, machado, lança e cajado. A mão direita busca o cabo por cima do ombro, e o herói pode andar enquanto saca e guarda. As de uma mão continuam na cintura. |
| 22/12/2026 | **Salvamento**, a pedido do dono: a jornada é guardada sozinha e retomada pelo menu. Frutas e lenha colhidas passam a voltar só na Lua de Sangue. |
| 30/12/2026 | **Todo humano parte de um corpo base**, decisão oficial do dono: um corpo feminino e um masculino, com esqueletos tão complexos quanto o da Anahí, disponíveis para os moradores. Roupas, sapatos, chapéus, adornos e cabelos são criados em cima dele, tudo separado e encaixado com perfeição. Os corpos base não têm rosto nem cor definida: isso é individual de cada pessoa. |
| 30/12/2026 | **Segunda região: Mata da Juçara**, ao sul do vale (1 km² de mata cercada de praia, mais 0,5 km² de mar). As duas formam um mundo só, sem carregamento entre elas, separadas pela Serra da Quebra-Cangalha, que só se atravessa por duas fendas. Ver [Regiao-Mata-da-Jucara.md](Regiao-Mata-da-Jucara.md). |
| 30/12/2026 | **Ipupiara, chefe da praia**, a pedido do dono e com modelo dele: chega nadando, anda até a areia, entra na terra e sai debaixo do herói; ataca com a cauda, a mordida e saltos de dentro do chão. O modelo fica com quase meio milhão de triângulos de perto: ele pediu para não perder detalhe. |
