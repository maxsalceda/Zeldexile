# Vale dos Pomares — primeira região do mundo aberto

Primeiro quilômetro quadrado do mundo aberto de Exzel: um vale verde com campos, colinas, pomares de
laranjas e peras, bosques, um lago com praia, península e enseada, riachos com pequenas quedas, quatro pontes
de madeira, mirantes e torres de calcário. Tudo é montado em tempo de execução a partir de um arquivo de dados,
com sementes fixas: toda execução produz o mesmo vale.

![Vista ampla do vale](media/vale-vale_amplo.jpg)

## Como abrir e jogar

- **No editor**: abra `Assets/Zeldexile/Scenes/ValeInicial.unity` e aperte Play. O jogador começa na entrada
  (U 503, V 116), ao lado de uma fogueira com panela, olhando para o norte.
- **Recriar a cena**: menu **Exzel → Recriar cena do Vale Inicial**
  (ou `-executeMethod Zeldexile.EditorTools.RegionSceneBuilder.Build`).
- **No build Windows**: `Builds/Windows/Exzel.exe` abre direto no vale (é a primeira cena do build).
  `-ilha` abre a ilha de protótipo e `-vitrine` a vitrine do herói. Para gerar o build sem recriar as cenas do
  protótipo: menu **Exzel → Gerar build Windows (cenas salvas)**.
- **Clima**: a altitude conta a partir dos prados (8 m acima do lago), com resfriamento suave (12% do da ilha):
  ~19 °C na entrada às 9h, nunca abaixo de 0 °C nem acima de 40 °C no vale (teste `ValleyIsNeverFreezingOrScorching`).
- **Build só do vale, para medir**: menu **Exzel → Gerar build de medição do Vale**
  (`Builds/ValeBench/Exzel.exe`). Para medir: `Exzel.exe -zxbench <pasta>`.
- **Controles**: os mesmos da ilha (README). Tudo o que o herói já faz funciona aqui: andar, correr, escalar
  árvores, rochas e penhascos, planar das colinas, nadar no lago, cozinhar na fogueira, pegar frutas e lenha.

## Escala, eixos e setores

| Item | Valor |
|---|---|
| Unidade | 1 unidade Unity = 1 metro (herói com 1,8 m, controlador com raio 0,35 m, rampa de 50°, degrau de 0,4 m) |
| Eixos | U (oeste → leste) = **+X** do Unity; V (sul → norte) = **+Z**; altura = **+Y** |
| Origem | canto sudoeste (U 0, V 0) = mundo (0, 0). Centro do vale (500, 500) |
| Referência de altura | superfície do lago = **Y 20** no mundo. Alturas do relevo são relativas a ela |
| Envelope medido (no motor) | **1.000,00 m × 1.000,00 m = 1,000 km²** (soma dos limites dos 25 setores de terreno) |
| Desnível | de −39,1 m (fundo da fossa do lago) a +120,4 m (topo da Mesa Norte) em relação ao lago |
| Grade do terreno | 2,5 m (401 × 401 amostras); prado com sombreamento suave, rocha em facetas chapadas (`Zeldexile/Terrain`) |
| Setores | 25 setores lógicos de 200 × 200 m, ids estáveis `s{X}_{Z}` (aceitam negativos: `s-1_3`) |

Cada setor é uma malha + colisor próprio (`Setor s2_3`), construído das mesmas amostras compartilhadas nas
bordas: o teste `SectorEdgesMatchExactly` confere vértice a vértice que não há fendas nem degraus entre setores.
O carregamento por setor não existe no projeto ainda; com 25 setores tudo fica carregado (2,1 s de montagem).

## Plano do território

![Vista superior do terreno implementado](media/vale-vista-superior.jpg)

| Área | Posição (U, V) | O que tem |
|---|---|---|
| Vila dos Pomareiros | 354, 212 | Praça com poço, Taberna do Tacho, Casão da Vó Jurema e Casão dos Pomareiros |
| Ruínas dos Sete Sinos | 141, 168 | Igreja tombada da Ordem, torreão com mirante e círculo de pedras (ver [Casas, ruínas e caverna](#casas-ruínas-e-caverna)) |
| Lapa da Mãe-d'Água | 885, 842 | Caverna sob a Mesa Nordeste, com lago e poço de luz |
| Entrada | 500, 110 | Clareira com fogueira e panela, trilha principal saindo para o norte, vista do vale |
| Pomar meridional | 285–420, 240–300 | Laranjeiras a oeste, pereiras a leste, de idades e copas diferentes |
| Prado central | 455, 430 | Prado aberto com flores brancas e amarelas, cruzamento de trilhas |
| Árvore Anciã | 365, 470 | Araucária milenar de 66 m no outeiro do prado, com ar de rosto no tronco (marco visual) |
| Bosque ocidental | 160, 615 | Bosque denso sobre o planalto, clareira interna, riacho do bosque com raízes expostas |
| Riacho das Pedras | 262,872 → 640,474 | Nasce nas colinas, cai 4 m na Cachoeira, desce em cascatas e chega ao lago |
| Ponte Central | 480, 540 | Travessia do circuito principal |
| Lago Espelho | 618–910, 280–750 | Enseada (SO), península (O), praia de areia (S), margem arborizada (N), margem rochosa (L); até 39 m de fundo, com aldeia afogada, fossa de cristais e vida própria (ver [O Lago Espelho por dentro](#o-lago-espelho-por-dentro)) |
| Colinas setentrionais | 500, 850 | Mirante do Vale (540, 772), Mirante do Pico (512, 890), Mesa Norte (120 m) |
| Mesa Nordeste e Pedra do Vigia | 875, 885 / 575, 700 | Torres de calcário claro com penhascos em degraus |
| Rio da Saída | 868,326 → borda leste | Sai do lago a sudeste por uma ravina com uma queda de 2,4 m |

### Cobertura do solo (medida no terreno construído)

Cada célula conta uma vez, pela cobertura dominante (`CoverStats`):

| Cobertura | Plano | Implementado |
|---|---:|---:|
| Campos, prados e clareiras | 42% | 47,3% |
| Bosques | 20% | 17,1% |
| Pomares | 16% | 12,2% |
| Água | 11% | 10,3% |
| Encostas rochosas e afloramentos | 11% | 13,1% |

Os pomares ficaram abaixo do plano: os maiores pomares encostam no lago e nas trilhas, onde não se planta.
Aumentar `pomar_*` em `vale_inicial.json` sobe a participação sem mexer em código.

## Relevo e água

O modelo (`Domain/Regions/RegionTerrain.cs`) monta o chão em camadas, sempre a partir dos dados:

1. **Escala grande**: base ondulada (ruído em 3 oitavas), 13 colinas com contorno irregular, 4 platôs de
   calcário com penhascos em degraus (`plateaus`). As colinas são cortadas em **patamares** de 15 m com paredões
   de rocha quase verticais (`relief.terrace*`), no estilo dos mundos abertos anime. A 18 m das trilhas, dos
   riachos, dos pontos de interesse e da entrada, e na faixa da borda da região, a colina continua suave: esses
   corredores são as rampas entre os patamares, e toda trilha segue caminhável.
2. **Escala média**: ondulação dos campos (70 m), barrancos, transição colina–planície pelas próprias colinas.
3. **Escala pequena**: rugosidade de 9 m, irregularidades junto às trilhas, raízes e pedras semienterradas
   (as pedras afundam 12–45% do tamanho no chão).
4. **Lago**: polígono irregular de 33 pontos (99.000 m²); plataforma rasa e caminhável de 14 m (mais larga na
   praia, quase nenhuma na margem rochosa), depois o talude cai para uma planície de ~21 m, com o canal do estreito (19 m), a nascente do norte (31 m) e a fossa (39 m). A margem sobe devagar na praia e rápido na rocha.
5. **Riachos**: o leito acompanha o chão sob a linha central, afundado 1–1,4 m, **nunca sobe rio abaixo**
   (teste `StreamsNeverRunUphillAndMeetTheLakeAtItsLevel`); trechos íngremes viram poços e cascatas de 1,1–1,4 m;
   quedas declaradas nos dados (`fall`) viram cachoeiras. Onde a água desce cerca de 1 m ou mais em 2 m, `Waterfalls`
   troca a fita do rio por um véu em arco de queda livre (duas camadas), com rocha molhada atrás, espuma e névoa no pé;
   a textura dos fios sai de `Tools/Agua/textura.py`. Larguras de 2,2 a 10 m. O riacho que alimenta o lago
   chega exatamente no nível dele; o rio que sai começa nele e desce.
6. **Trilhas**: perfil suavizado e limitado em rampa (17% no circuito, 20% nas secundárias), com cortes e aterros
   de no máximo ~2,7 m; nas pontes, a trilha vira cabeceira firme na altura do tabuleiro.

Água visível: superfície do lago só sobre a bacia (nunca aparece através do chão), com cor por profundidade,
espuma na margem, reflexo do céu e ondas leves (`Zeldexile/Water`). Riachos e rio são faixas que seguem o leito,
com faixas de espuma correndo no sentido da descida, mais densas nos trechos íngremes, e borrifo ao pé das quedas
(`Zeldexile/Stream`). Natação usa o `WaterVolume` existente, no lago inteiro; as margens rasas continuam
caminháveis (o motor só nada onde a água passa do peito).

## Trilhas, circuito e pontes

| Trilha | Tipo | Comprimento | Percorrido com o herói | Subida total | Andando (4 m/s) | Correndo (7 m/s) |
|---|---|---:|---:|---:|---:|---:|
| Circuito do Vale | principal | 2280 m | 2284 m | 78 m | 9,5 min | 5,4 min |
| Trilha do Bosque | secundária | 763 m | 767 m | 49 m | 3,2 min | 1,8 min |
| Trilha do Oeste | secundária | 178 m | 178 m | 7 m | 0,7 min | 0,4 min |
| Trilha do Pico | secundária | 458 m | 451 m | 62 m | 1,9 min | 1,1 min |
| Passo do Norte | secundária | 176 m | 177 m | 1 m | 0,7 min | 0,4 min |
| Trilha da Margem | secundária | 597 m | 594 m | 11 m | 2,5 min | 1,4 min |
| Caminho da Península | acesso | 110 m | 109 m | 0 m | 0,5 min | 0,3 min |
| Acesso à Cachoeira | acesso | 89 m | 89 m | 13 m | 0,4 min | 0,2 min |
| Subida da Árvore Anciã | acesso | 89 m | 89 m | 6 m | 0,4 min | 0,2 min |
| Trilha da Costa Leste | secundária | 63 m | 63 m | 9 m | 0,3 min | 0,1 min |

As trilhas novas não estão na medição acima: Rua da Vila, Caminho dos Sinos (da vila às ruínas), Trilha da Lapa,
Estrada da Fazenda e sete acessos curtos até as portas das casas.

O **circuito principal** liga entrada → pomar → prado central → Ponte Central → subida em zigue-zague → Mirante
do Vale → margem norte do lago → costa leste (trilha sobre os penhascos) → Ponte da Saída → praia do sul →
entrada. Rotas alternativas: Trilha do Bosque (pelo bosque ocidental e a Ponte do Bosque), Trilha da Margem (pela
margem oeste, Ponte da Foz e enseada), Trilha do Pico (até o topo), acessos à península, à cachoeira e à Árvore Anciã.

O teste `EveryPathCanBeWalked` percorre **todas** as trilhas com um `CharacterController` do tamanho do herói, na
velocidade de caminhada, e falha se ele ficar preso ou cair mais que um degrau.

### Relevo das estradas de terra (`RoadProfile.cs`)

Uma estrada de terra não é plana: a roda passa sempre no mesmo lugar, compacta e afunda dois trilhos; a terra expulsa sobe nas
beiradas, e o meio, onde nenhuma roda pisa, fica alto, escuro, solto e com capim. A cor segue o relevo, nunca o contrário.

| Parte | Estrada principal (carroça) | Secundária (fazenda) | Acesso, Trilha do Pico, Caminho dos Sinos (a pé) |
|---|---|---|---|
| Trilhos | dois, a 1,46 m um do outro, ~10 cm de fundo, até 15 cm em poços e ladeiras | dois, ~7 cm | um rego pisado no meio, 5 a 6 cm |
| Meio | ~13 cm sobre o campo, com capim em falhas | ~9 cm, quase sempre com capim | — |
| Beiradas | ~11 cm, com lábio de terra empurrada, torrões e pedras | ~8 cm | ~6 cm |

Medidas de referência: bitola de 1,38 a 1,52 m nos sulcos de carroça e nas estradas florestais, sulcos classificados em menos de 7,6 cm,
7,6 a 15 cm e mais de 15 cm (Serviço Florestal dos EUA), abaulamento de 3 a 5 % e água que corre pelo trilho quando o sulco a impede de sair
para o lado (FAO). As paredes ficam abaixo de ~48°, para o herói subir sem prender.

- **Um chão só**: `HeightField.Height` já inclui o relevo (`Laid`, de `RoadGround.cs`); `HeightField.Bare` é o terreno sem ele. Pés, pegadas,
  moradores, inimigos e câmera leem o mesmo número. O colisor chama-se `Terra da estrada`, dentro de `Trilhas`.
- **Malha** (`RoadStrip.cs`, `PathRibbonBuilder.cs`): as colunas acompanham os trilhos; trechos de 43 m trocam para uma versão simples a ~62 m.
- **Irregularidade** (`RoadProfile.Raw`): cada trilho vai de fino e fundo (todas as carroças na mesma linha) a largo e raso (cada uma por
  um lado, às vezes com uma crista no meio), quase some no chão duro e abre poço onde parou água. Os dois lados de um trilho variam
  separados, os dois trilhos serpenteiam juntos, e duas passagens avulsas saem dos trilhos, cruzam o meio e voltam.
- **Encontros** (`RoadJunction.cs`, `RoadTangle.cs`): cada par de estradas ganha curvas de carroça, cada uma com duas marcas a 1,46 m,
  larguras e profundidades próprias, que saem dos trilhos de uma estrada e caem nos da outra. Sobram ilhas de grama entre elas. Uma malha
  quadrada de 10 cm substitui as fitas ali; o desenho depende só do lugar no mapa. Onde a estrada acaba num largo (vila, fazenda) as
  carroças fazem a volta. Trilhas a pé chegam sem marcas de roda. Um encontro novo no JSON é achado sozinho.
- **Carga**: as contas das estradas rodam em segundo plano (`PathRibbonBuilder.Begin`) enquanto o herói e o terreno são montados;
  ninguém pode mudar o `HeightField` entre `Begin` e `Build`.
- **Pontes, acampamento e pontas**: o relevo some antes, e os trilhos se alinham com a ponte.
- **Capim**: os tufos do meio e das beiradas são grama de verdade (`TrailWear.Sprigs`, plantados por `StreamedGrass`).
- **Chuva**: a água para nos poços dos trilhos; o meio seca primeiro (`Trail.shader`).
- `footOnly` no JSON da região marca uma secundária por onde carroça não sobe.

Quem mudar `RoadProfile` roda `RoadProfileTests` (EditMode) e `RoadReliefTests` (PlayMode).

### Pontes

| Ponte | Vão | Largura | Tabuleiro sobre a água |
|---|---:|---:|---:|
| Ponte Central | 18,7 m | 3,4 m | 1,9 m |
| Ponte do Bosque | 22,6 m | 2,8 m | 3,0 m |
| Ponte da Foz | 23,5 m | 3,0 m | 2,5 m |
| Ponte da Saída | 26,9 m | 3,4 m | 8,9 m (ravina, com pilares) |

Mesma linguagem nas quatro (tábuas atravessadas com variações, duas vigas, postes com corda frouxa, pilares
na água nos vãos longos, pedras nas cabeceiras), nenhuma idêntica. O piso é **uma caixa contínua** que entra 1,2 m
no chão de cada lado: os pés nunca prendem entre tábuas. Corrimãos com colisão de 1 m.

## Vegetação, pedras e detalhes

Distribuição por regras (`ScatterCatalog`), de acordo com altura, inclinação, umidade, distância da água e das
trilhas e as áreas de cobertura dos dados. Objetos sólidos guardam o próprio raio de distância das trilhas e
pontes (teste `SolidObjectsKeepOffPathsAndBridges`). Cerca de **40 mil objetos** desenhados com GPU instancing:

| Camada | Modelos | Regras principais |
|---|---|---|
| Árvores de copa | `arvore_copa_0..2` | bosques, bordas de bosque, margem arborizada, poucas isoladas nos campos |
| Pinheiros | `cipreste_0..1` (pinheiros em camadas, gerados em código) | em grupos, perto do lago, em encostas e afloramentos |
| Laranjeiras / pereiras | `laranjeira_0..3`, `pereira_0..3` | pomares; algumas soltas junto às trilhas. Jovem, adulta, aberta (galho baixo escalável), inclinada |
| Arbustos | `arbusto_0..2` | transição bosque–campo, pé de pedras, margens de riacho |
| Rochas | `rocha_0..2`, `rocha_grande_0..2`, `seixo_0..2` | afloramentos, pés de penhasco e de cachoeira, margens rochosas, riachos; parcialmente enterradas, com a pedra das falésias até 70 m (`ZX_STONES` em `Foliage.shader`); nenhuma em parede íngreme |
| Troncos e tocos | `tronco_caido_0..1`, `toco` | chão do bosque e beiras de riacho; deitados acompanhando o declive. Galho solto não existe mais no chão: os 12% que davam lenha viraram um feixe que se pega com F |
| Samambaias | `samambaia_0..1` | sombra úmida do bosque e beira de riacho |
| Juncos | `junco_0..1` | margem rasa do lago e bordas dos riachos |
| Flores | `flor_branca_0..1`, `flor_amarela_0..1` | prados floridos e manchas nos campos |
| Grama | tufo do projeto (`Zeldexile/Grass`) | gerada por células de 16 m só perto da câmera; mais alta nos prados, rala sob árvores, ausente nas trilhas |

Marcos únicos: Árvore Anciã (`arvore_ancia`), fogueira da entrada. Pontos de interesse: Mirante do Vale, Mirante
do Pico, Árvore Anciã, Clareira do Bosque, Enseada Rasa, Ponte Central, Cachoeira do Riacho, Pedra do Vigia,
Raízes do Riacho do Bosque, Ponta da Península, Prado das Flores, Praia do Sul.

**Coletáveis** (sistema existente `MaterialPickup`): frutas caídas sob ~30% das frutíferas (novos materiais
`laranja_vale` e `pera_dourada`, cozináveis) e feixes de lenha no bosque. A fruta do chão usa a mesma malha e o mesmo material da fruta na árvore
(`StylizedTreeFruit.LooseFruit`, `GatheredGoods`). Cada um tem id estável
(`vale_inicial/laranjeira/45_27/fruta0`). Frutas nas copas são só visuais por enquanto.

Vento: uma direção para tudo (copas, grama, flores, juncos), com rajadas que atravessam o vale.
Contorno escuro só de perto (como os personagens); de longe, árvores trocam para versões mais simples (`_perto` até 20 m, `_meio` a 45 m, `_lod` a 150 m, `_longe` a 380 m).

## O Lago Espelho por dentro

O lago é fundo e tem o que ver em toda a descida. Para mergulhar, nade e segure **Ctrl**; debaixo d'água o herói vai
para onde a câmera olha, **Ctrl** desce, **Espaço** sobe e **Shift** apressa (gasta stamina). O ar dura 80 s, aparece
num anel ao lado do herói e volta em 3 s na superfície; quando acaba, cada 1,5 s custa 4 de vida.

| Lugar | Posição (U, V) | O que tem |
|---|---|---|
| Praias e prados | margens, até ~8 m | Areia com luz dançando, valisnéria, espada-d'água, elódea, cabomba, pedras com limo |
| Fossa | 800, 436 | O ponto mais fundo (39 m): agulhas de rocha e cristais de quartzo e ametista, que são a única luz lá embaixo |
| Aldeia afogada | 858, 446 | Torre do sino, o que sobrou da nave, praça com poço, guardiã tombada, muros das casas |
| Estrada antiga | 789,327 → 845,380 | Colunas que descem da praia do sul até a aldeia |
| Gigante do estreito | 847, 603 | A cabeça e as mãos do dono da mão que sai da água, entre ametistas |
| Arcos de rocha | 843, 556 / 751, 424 | Portais no estreito e na beira da fossa |
| Batelão dos barqueiros | 726, 371 | Barco naufragado abaixo do trapiche; canoas em 676, 324 e 739, 356 |
| Guardiã do monte | 712, 478 | Estátua sobre um monte submerso, a cabeça quase na superfície |
| Olho d'água | 801, 684 | Nascentes com bolhas e topázios, no norte |
| Paliteiro | 762, 516 / 858, 640 / 760, 670 | Troncos em pé do bosque que o lago cobriu, abaixo de 12 m |

- **Relevo**: `RegionTerrain` esculpe plataforma, talude, bacias, monte e fossa a partir do JSON; o teste
  `TheLakeIsDeepBehindAShelfToWadeOn` garante mais de 36 m de fundo e a praia ainda rasa.
- **Lugares**: `Domain/Regions/LakeSites.cs`; o teste `LakeSitesRestOnTheBedAndStayUnderwater` confere que tudo fica
  dentro do lago e não aparece na superfície.
- **Plantas, pedras e ruínas**: `World/Underwater/LakeBed.cs` e `WaterPlants.cs` (~9.400 instâncias, só desenhadas com a
  câmera perto da superfície ou submersa). As plantas ondulam com a correnteza (`ZxCurrent` em `Foliage.cginc`).
- **Bichos**: `World/Underwater/LakeLife.cs`, 403 de 10 espécies: lambari, piraputanga, dourado, pacu, tucunaré, pintado,
  pirarucu, cascudo, arraia e tracajá. Cardumes abrem em volta do herói; pintados, cascudos e arraias descansam no
  fundo; pirarucus e tracajás sobem para respirar; dourados e piraputangas saltam fora d'água, à vista da margem.
  Malhas e texturas saem de `python Tools/Peixes/peixes.py [nomes]`.
- **Luz e água**: `UnderwaterView.cs` e `Underwater.shader` (cor por profundidade, raios de sol, luz dos cristais, a
  janela de céu vista de baixo). De noite e com chuva o lago escurece, e os cristais passam a guiar.

Para ver tudo: `Exzel.exe -zxshot <pasta>\lago.png -zxlago` (`-zxparte fora,fundo,peixes,mergulho,luz,custo` escolhe partes).

## Beira do caminho: estátuas, acampamentos e vida

Quem mora e quem morou no vale deixou coisas nele. Os lugares estão em `Domain/Regions/ValleySites.cs` (posição,
rumo e clareira); nenhuma árvore ou pedra nasce dentro da clareira, e o teste
`SitesStandOnOpenFirmGroundOffTheRoads` confere água, declive, trilhas e acampamentos de goblins.

| Lugar | Posição (U, V) | O que tem |
|---|---|---|
| Onças da entrada | 489, 131 | Par de onças de pedra, uma de cada lado da estrada |
| Pouso da Laranjeira | 562, 175 | Tenda redonda, barraca, carroça coberta, varal, fogueira com panela (aquece e cozinha) |
| Poço da Sexta Badalada | 601, 206 | Poço com telhado, balde e jarros |
| Feira dos pomareiros | 394, 238 | Duas bancas de toldo listrado, carroça de caixotes, bandeirinhas, balaios |
| Roça da Vó Jurema | 364, 301 | Canteiros, espantalho, poço, escada de colheita, mastro de tiras de pano |
| Trapiche do lago | 648, 296 | Trapiche de tábuas, canoa que balança, canoa na areia, varal de peixe e rede |
| Capivaras de pedra | 741, 290 | Família de capivaras na praia |
| Carro da colheita | 787, 268 | Carroça, feno, espantalho e cerca na margem sul |
| Meliponário | 954, 378 | Caixas de abelha pintadas |
| Guardiã do Sino Rachado | 447, 486 | Estátua de 4 m com velas, frutas e tiras de pano |
| Carroça perdida | 949, 539 | Carroça sem uma roda, frutas para pegar espalhadas na grama |
| A mão do lago | 789, 599 | Mão gigante de pedra com um astrolábio saindo da água |
| Terreiro da Aurora | 498, 603 | Arco partido, altar, colunas e muro |
| Ruína das corujas | 71, 614 | Altar entre duas corujas, no fundo do bosque |
| O Antigo adormecido | 556, 643 | Cabeça colossal caída no pomar |
| Rancho do lenhador | 241, 669 | Pilhas de lenha, cepo com machado, barraca, lenha para pegar |
| Pouso dos tropeiros | 445, 762 | Barraca, carroça coberta e fogueira com panela |
| Posto de vigia | 515, 794 | Luneta, barraca e mastro com lampião |
| Pedras do norte | 839, 817 | Colunas, muro e coruja |
| Mastro do passo | 414, 921 | Mastro de tiras de pano no caminho do norte |
| Poço da vila | 372, 214 | Praça calçada com poço, bancos, barraca de frutas, bandeirinhas e lampiões |
| Nas trilhas | — | 6 corujas-marco, 29 lampiões que acendem ao anoitecer, 11 placas que se leem com F: cada tábua aponta para um lugar de verdade (`Signage.cs`) |

- **Esculturas**: 12 peças modeladas em `Tools/Esculturas` (campos de distância, com o sombreado das reentrâncias no
  vértice). `sh Tools/Esculturas/tudo.sh [nomes]` refaz os `.bytes` de `Resources/World/Esculturas`.
- **Madeira, lona e metal**: `CampCraft.Wayside.cs` constrói cada peça em código; cada lugar vira uma malha só.
- **Aves** (`ValleyBirds.cs`): quatro bandos de maritacas entre os pomares, urubus planando nas encostas, garças na
  água rasa e canários no chão. Garças e canários fogem quando o herói chega perto e voltam depois. Somem à noite e na chuva.
- **Borboletas de dia e vaga-lumes à noite** (`MeadowSwarms.cs`): as borboletas seguem flores, pomares e bosque; os
  vaga-lumes se juntam em poucos focos perto da água e das árvores (`FireflyFoci.cs`, 11 no vale) e o resto do campo
  fica escuro. O voo é todo do sombreador (`Butterfly.shader`, `Firefly.shader`). A chuva espanta os dois.

Para ver tudo: `Exzel.exe -zxshot <pasta>\vale.png -zxvale` (ou `-zxvale -zxlocal Market,Pier` para alguns lugares).

## Casas, ruínas e caverna

Todas as casas são abertas ao herói: a porta abre e fecha com F, há escada para o andar de cima, cama para descansar,
panela no fogo e, em três delas, um baú lá em cima. As posições estão em `Domain/Regions/BuildingSites.cs`; o chão debaixo delas é nivelado por
`GroundPad`, e nenhuma árvore, pedra ou folha de capim nasce dentro.

| Lugar | Posição (U, V) | cds (X, Y) | O que tem |
|---|---|---|---|
| Taberna do Tacho | 337, 195 | -143, -345 | Pedra e telha de barro, lareira com panela, balcão, mezanino e quadro de recados |
| Casão da Vó Jurema | 335, 230 | -145, -310 | Dois andares de madeira amarela, varanda com lambrequim, fogão a lenha e camas |
| Casão dos Pomareiros | 372, 194 | -108, -346 | Casão verde da praça |
| Taberna da Ponte | 529, 567 | 49, 27 | Taberna de pedra ao lado da Ponte Central |
| Taberna do Passo | 96, 598 | -384, 58 | Taberna de pedra no bosque do oeste |
| Casão dos Barqueiros | 641, 240 | 161, -300 | Casão azul acima do trapiche, com redes e canoa |
| Casão da Fazenda | 786, 160 | 306, -380 | Casão vermelho, a maior varanda |
| Paiol da Fazenda | 815, 172 | 335, -368 | Celeiro aberto com feno, ferramentas e palheiro |
| Ruínas dos Sete Sinos | 141, 168 | -339, -372 | Fachada de igreja, nave, altar, torreão com escada em caracol até um mirante, círculo de pedras, sino que se toca, cinco goblins e dois baús |
| Lapa da Mãe-d'Água | 885, 842 | 405, 302 | Galeria com pinturas, descida, toca de goblins, salão com lago fundo, poço de luz que sai no alto da mesa (874, 902), câmara do tesouro |

- **Casas** (`HouseCraft*.cs`, `Furnishing`, `Buildings.cs`): malhas montadas em código, com versão de longe a partir de
  78 m; móveis só aparecem até 34 m (70 m no paiol). Pedras, tábuas, telhas e ripas são peças com volume próprio, quina gasta e
  junta escura; nada é papel de parede.
- **Janelas** (`HouseWindows.cs`, `Glass.shader`): vão aberto de verdade na parede, duas folhas com caixilho e vidro
  transparente. A tecla de usar (F) abre e fecha, por dentro e por fora; aberta, a flecha passa e o herói não. Uma folha que bateria num
  móvel fica trancada (`Casement.Stuck`), e só há trinco onde a mão alcança. Todas as folhas de uma casa são uma malha só.
- **Portas**: portas e janelas têm `ClosedToHands`, e o herói não escala nem a folha nem o vão; a parede ao lado, sim.
- **Matérias** (`Tools/Materiais/materia.py` → `Resources/World/Materia`): doze materiais pintados por código (madeira, tinta, pedra,
  telha, cal, ferro, palhinha, tecido, rocha, chão da lapa, palha, musgo), com relevo e sombra das fendas. `Matter.cginc` os aplica nas
  casas, nos móveis, nos objetos do vale, nos penhascos e na caverna. O alfa da cor do vértice escolhe o material.
- **Sombra dos cantos** (`NookShade.cs`, `Nook.shader`): escurece de leve onde duas coisas se encontram (pé dos móveis, juntas das
  pedras, beirais), em meia resolução.
- **Enfeites** (`CampCraft.Home.cs`): almofadas, cortinas, quadros, cabides, pratos, relógio de cuco, flores, roda de fiar, lavatório.
  `Furnishing.OnWall` procura um pedaço de parede livre de janelas e móveis para cada um. `Indoors.cs` diz o que é estar debaixo de um teto: luz, chuva, som,
  câmera e escalada.
- **Ruínas** (`SevenBells.cs`): oito esculturas novas em `Tools/Esculturas/formas.py`.
- **Caverna** (`CaveWorld.cs`): a rocha é escavada por `Tools/Caverna/lapa.py` a partir do relevo do jogo, com a luz do dia,
  das tochas e dos cristais calculada por raios. **Depois de mudar o relevo do vale, refaça a caverna**, ou a boca descola
  do morro: exporte o relevo com `Tools/Mapa` (passo 1 m, margem 0) e rode `python Tools/Caverna/lapa.py <pasta exportada>`.
  A boca e o poço cortam o terreno: `lapa.bytes` guarda os triângulos do relevo que a caverna substitui (`HeightField.Cut`), e a
  rocha da boca usa o mesmo material do penhasco e a mesma cor do gramado vizinho (`Limestone.cginc`, `Meadow.cginc`).
  Na boca, o lábio de pedra (`alem`, em `lapa.py`) vai até as pedras do portal: se ele encurtar, o relevo antigo do morro aparece entre os dois.
  Para gerar em outra pasta sem tocar no projeto, defina `ZX_MUNDO` (vale também para `materia.py`).

### Objetos soltos (`LooseProp.cs`, `LooseProps.cs`, `CampCraft.Loose.cs`)

Barris, vasos de barro, caixotes e cestos que ficam **no chão** são objetos de verdade; o que está sobre mesa, carroça ou
prateleira continua fazendo parte da malha do lugar. Cada um fica parado, sem custo de física, até alguém encostar, bater ou outro cair
em cima. Daí em diante desliza, tomba, rola ladeira abaixo e boia pelo próprio peso.

| Objeto | Massa (kg) | Andar contra ele | Golpe de arma | O que guarda |
|---|---|---|---|---|
| Barril | 15 vazio, 40 cheio | tomba e deita; de lado, rola à frente dos pés; de ponta, só desliza enquanto se atravessa | quebra no 3º | água, que derrama ao deitar |
| Vaso de barro | 2 a 12 | tomba e rola; quebra se bater a mais de 4,4 m/s | quebra no 1º; soco só derruba | nada |
| Caixote | 4 vazio, 11 cheio | é empurrado pelos pés | quebra no 3º | frutas, que rolam e se pegam com F |
| Cesto | 1,5 a 5 | é empurrado pelos pés | não quebra | frutas |

- O herói perde velocidade conforme o peso do que empurra (`LooseProps.Yield`), e o que está tombado não vira degrau para ele.
- Os cacos somem depois de 24 s (no máximo 110). Runas, flechas e armas lançadas também empurram e quebram.
- As posições **não entram no salvamento**: ao recarregar o vale, tudo volta ao lugar.
- Os caminhos dos moradores desviam do lugar de origem de cada objeto (`VillagePaths`).

### Fogo, fumaça, poços e encontros de rua

- **Fogo** (`Flame.shader`, `Fire.cginc`, `FireLook.cs`): labaredas de gás que se rasgam e sobem, com miolo claro; o mesmo material em
  lareiras, fogões, fogueiras e tochas. **Fumaça** (`Smoke.shader`): cada baforada é rasgada por ruído e iluminada pelo sol da hora.
- **Luz da fogueira no chão** (`NearLights.cs`): as seis luzes mais próximas do olho são sempre desenhadas, sem depender de para onde a câmera aponta, e as trilhas são malhas em quadrados de 56 m.
- **Poços** (`WellShaft.cs`): uma tampa escondida abaixo da borda desenha a parede de pedra descendo e escurecendo até sumir.
- **Encontro das ruas** (`RoadMap.cs`, `TrailWear.cs`, `Trail.shader`): todas as trilhas se misturam num campo só, sem emenda por cima; no cruzamento, os trilhos dão lugar às marcas das carroças que viram (ver "Relevo das estradas de terra").

Para conferir: `Exzel.exe -zxshot <pasta>\soltos.png -zxsoltos` (objetos soltos) e `Exzel.exe -zxshot <pasta>\lugares.png -zxlugares`. No roteiro de `-zxponto`, `janelas abertas|fechadas` abre ou fecha todas.

## Moradores

| Onde | Quem | Pedido | Comércio |
|---|---|---|---|
| Vila dos Pomareiros | Dona Zefa | Doce de tacho: 5 peras douradas e 3 lenhas | Compra; cama 12 |
| | Vó Jurema | Fogo no morro: tocar o sino caído nos Sete Sinos | Cama 8 |
| | Tico | Os 5 guizos escondidos na vila | — |
| | Seu Hideo | Ponta de pinha: 4 pinhas de araucária | Compra; flechas |
| | Tião, Cida, Seu Inácio, Rosa | — | — |
| Ponte Central | Damião | Geleca no copo: 4 gotas de geleca | Compra; flechas; cama 12 |
| | Nonato | — | — |
| Taberna do Passo | Bento | Estrada limpa: 5 goblins | Compra; roupas e flechas; cama 12 |
| | Zulmira | — | — |
| Trapiche | Mestre Raimundo | A barca do fundo: achar o batelão | — |
| | Benedita | — | — |
| Fazenda | Halina | Carga perdida: 8 laranjas do vale | Compra |
| | Firmino | — | — |

- **Quem são e o que fazem**: `Domain/Villagers.cs` (dia de cada um, hora a hora), `Dialogue.cs` (falas), `Quests.cs` e
  `Trade.cs`. Dois moradores nunca ocupam o mesmo lugar na mesma hora, nem na chuva (teste `NobodyTakesThePlaceOfAnother`).
- **No mundo**: `Runtime/World/Village`. Os caminhos são calculados ao abrir o jogo, a partir dos mesmos colisores em que o
  herói anda (cerca de 1 s, fora do quadro). **Quem mudar móveis ou casas** deve rodar o teste
  `EveryChangeOfTheDayCanBeWalked`: um banco fora do lugar isola uma cama.
- **Corpos**: 10 modelos do Meshy (`Tools/Moradores`), repetidos com a roupa tingida; 3 níveis de detalhe. A mais de 132 m
  ninguém é animado nem desenhado.
- **Rosto vivo** (pedido do dono: ninguém fica com a mesma cara nem de boca aberta). `Tools/Moradores/mor_rosto_vivo.py` refaz
  os olhos na textura, fecha a boca de quem a tinha pintada aberta (Cida, Seu Hideo, Tico), corta a malha na linha dos lábios
  e cria sete formas: `fala`, `sorriso`, `triste`, `bico`, `testaE`, `testaD`, `franze`. As medidas de cada corpo vão para
  `<corpo>_rosto.json`. Íris, pálpebras, cílios, dentes e língua são desenhados pelo shader `Zeldexile/Villager`, para o olhar
  andar e o piscar ser um movimento. `VillagerFace.cs` anima: descanso de boca fechada, com o canto dos lábios conforme o gênio
  da pessoa (`Cheer`, em `Villagers.cs`); humores que passam; fala sílaba a sílaba; olhos que saltam de um ponto a outro, piscam e
  chegam aonde o pescoço não chega. Na conversa, `Tone.cs` lê cada frase e dá a ela a sua cara; trabalhar, brincar, tomar
  chuva e fugir também mudam o rosto. Falas novas com palavras de outro tom pedem uma palavra a mais em `Tone.cs`.
- **Câmera da conversa** (pedido do dono: ver o rosto de quem fala). `World/Village/PortraitShot.cs` trabalha por cima da câmera do
  jogo, sem mexer em `ThirdPersonCamera`: em 1 s a lente dá a volta e para a cerca de 1,5 m do rosto, à esquerda do painel; na
  despedida, volta. Ela escolhe o lado e o ângulo em que nada (parede, balcão, vizinho, herói, vaso de flores) cobre o rosto, olha
  um pouco de cima para quem está sentado e escolhe de novo se a pessoa se levanta; sem lugar livre, fica a câmera de antes. O
  morador olha para um ponto entre o herói e a lente e levanta o rosto se estava curvado. Cama, tacho e santuário não mudaram.
  Objeto alto sem colisor posto numa mesa precisa entrar em `CampCraft.Bouquets`, senão pode tapar um rosto.
- **Refazer um corpo**: `sh Tools/Moradores/tudo.sh cida` (com `MOR_SAIDA=<pasta>` grava fora do jogo, para olhar antes).
- **Custo** medido na praça às 13h: entre 0,7 e 1,6 ms por quadro; o rosto vivo não mudou a conta (1,5 ms contra 1,6 ms do rosto antigo, na mesma hora).

Para conferir: `Exzel.exe -zxshot <pasta>\m.png -zxmoradores`; só os rostos, com `-zxparte rostos,expressoes`; a câmera da
conversa, com `-zxparte retratos` (também `retratos-tarde`, `retratos-noite` e `retratos-costas`, com o herói atrás da cadeira).

## Bordas e expansão

![Borda leste](media/vale-borda.jpg)

Enquanto não há vizinhos, muros invisíveis altos nas quatro bordas seguram o jogador (mecanismo já usado na ilha),
uma mensagem avisa que o caminho continua depois, e quem cair para fora do mundo volta à entrada. Em volta,
um anel de **cenário distante** (não caminhável, fora do km²) continua as bordas e sobe em colinas e serras;
basta apagá-lo (`Cenário distante`) quando um vizinho existir.

Conexões preparadas para o futuro (alturas medidas no terreno construído):

| Conexão | Borda | Posição (U, V) | Altura sobre o lago | Y no mundo | Largura | Terreno / vegetação | Restrições |
|---|---|---|---:|---:|---:|---|---|
| Passo do Norte | Norte | 408, 1000 | 59,9 m | 79,9 | 2,6 m | sela entre colinas, encosta suave; bosque ralo e campo alto; trilha de terra e pedras | manter a sela abaixo de 80 m e continuar a trilha para o norte |
| Trilha do Oeste | Oeste | 0, 634 | 26,3 m | 46,3 | 2,4 m | planalto ondulado; bosque denso; trilha de terra com raízes | bosque deve continuar com a mesma densidade por 60 m |
| Rio da Saída | Leste | 1000, 176 | -3,4 m | 16,6 | 8,0 m | ravina baixa; juncos e bosque ralo; leito de seixos e calcário; água: rio de 8 m, superfície 3,4 m abaixo do lago na borda, descendo | o vizinho deve continuar descendo o leito, sem represas |
| Trilha da Costa Leste | Leste | 1000, 630 | 32,9 m | 52,9 | 2,8 m | encosta média sobre o lago; bosque ralo e rochas; trilha de terra | a colina leste continua e a trilha segue em patamar |

### Como acrescentar uma região ao norte

1. Crie `Assets/Zeldexile/Resources/World/Regions/<id>.json` com `originX: 0`, `originZ: 1000` (múltiplos de 200),
   o mesmo `cellSize` (2,5) e um `seed` próprio. Nada mais precisa ser registrado: o `WorldAtlas` lê todos os
   arquivos da pasta e recusa sobreposições.
2. Ao construir o terreno da nova região, passe para `new RegionTerrain(dados, alturaDaBordaVizinha)` uma
   função que devolve a altura (Y no mundo) do vale nos pontos da borda comum (`HeightField.WorldY` do vale).
   A nova região se funde a ela numa faixa de 60 m (`relief.edgeBand`) e coincide exatamente na linha da costura
   — é o que o teste `ANorthNeighborJoinsWithoutSeamOrMovingAnything` faz com uma região de teste.
3. Continue a trilha `passo_norte` a partir de (408, 1000) e retire o muro norte e o cenário distante daquele lado.
4. O vale não muda: alturas, objetos e ids continuam os mesmos (o mesmo teste confere).

## Mapa do mundo (tecla M)

O mapa do jogo é uma folha de papel em coordenadas do mundo: cada região do atlas que tiver uma pintura em
`Resources/World/Maps/<id>.png` aparece no seu lugar, e onde ainda não há nada construído ficam só o papel, as
nuvens e "Terras por descobrir". Regiões vizinhas se encaixam sozinhas (a borda rasgada de uma some sob a outra).

- **Pintar ou repintar uma região** (depois de mudar relevo, água, trilhas ou plantas):
  `python Tools/Mapa/pintar_mapa.py vale_inicial`. O relevo, a água e cada árvore vêm do mesmo código do jogo
  (`Tools/Mapa/Exportar.cs`), então a pintura mostra o que existe. Precisa do .NET 8, numpy e Pillow; leva cerca de 1 min.
- **Papel, nuvens, rosa dos ventos, ícones e moldura**: `python Tools/Mapa/pintar_moldura.py`.
- **Nomes no mapa**: os `pois`, o lago e os riachos do JSON da região, mais a lista `landmarks` (acampamento, ruínas,
  casas, caverna), que também vai para as placas de caminho. `biome` é o nome do bioma mostrado na placa.
- **Código**: `Scripts/Runtime/UI/WorldMap.cs` (desenho e navegação) e `GameHud` (tecla e bloqueio do jogo).
- **Captura**: `Exzel.exe -zxshot <arquivo.png> -zxmapa` abre, aproxima e fecha o mapa pelas teclas.

## Desempenho (medido no build Windows)

**22/12/2026, detalhe novo de casas, caverna e solo:** mesma máquina em Direct3D 11, com a placa ~60% ocupada por outros programas, então
só vale a comparação entre os dois executáveis medidos em seguida (antes → depois): entrada 13,2 → 11,5 ms, vale_amplo 9,5 → 8,4,
bosque 7,8 → 7,7, mirante 8,0 → 8,5, sobrevoo 8,9 → 8,6. Dentro da variação da máquina: sem piora. A sombra dos cantos custa ~1 ms nessas
condições. Executável final, medido depois com a placa menos ocupada: de 2,9 ms (borda) a 7,5 ms (entrada), sobrevoo 5,3 ms.
Depois dos objetos soltos, do fogo e da fumaça novos (22/12/2026, 1600×900): de 2,8 ms (borda) a 6,1 ms (entrada), sobrevoo 4,9 ms.
A tabela abaixo é a medição antiga, com a placa livre.

Build de medição (`Builds/ValeBench`), `-zxbench`, 1920×1080, qualidade Ultra (sombras até 150 m), VSync desligado.
Máquina: Intel Core i9-13900K (32 threads), 64 GB RAM, NVIDIA GeForce RTX 4070 Ti (Direct3D 12).

| Trecho | Quadros | Média | p95 | Pior | FPS médio | Lotes de natureza | Instâncias desenhadas |
|---|---:|---:|---:|---:|---:|---:|---:|
| ponto entrada | 1365 | 2.20 ms | 2.53 ms | 3.06 ms | 455 | 1427 | 4171 |
| ponto vale_amplo | 1679 | 1.79 ms | 2.04 ms | 3.95 ms | 560 | 1189 | 4436 |
| ponto pomar_lago | 1894 | 1.58 ms | 1.99 ms | 3.87 ms | 631 | 896 | 2351 |
| ponto ponte_riacho | 2036 | 1.47 ms | 1.71 ms | 2.19 ms | 678 | 881 | 3319 |
| ponto bosque | 1549 | 1.94 ms | 2.25 ms | 5.23 ms | 516 | 1257 | 5542 |
| ponto margem_rasa | 2384 | 1.26 ms | 1.44 ms | 3.39 ms | 794 | 871 | 2345 |
| ponto mirante | 1710 | 1.76 ms | 2.03 ms | 4.11 ms | 570 | 1270 | 4258 |
| ponto borda | 3317 | 0.90 ms | 0.99 ms | 5.43 ms | 1106 | 288 | 1151 |
| ponto cachoeira | 2087 | 1.44 ms | 1.59 ms | 2.61 ms | 696 | 800 | 3248 |
| ponto peninsula | 2621 | 1.14 ms | 1.27 ms | 2.67 ms | 873 | 584 | 1793 |
| sobrevoo do circuito principal (6 m/s) | 31681 | 1.89 ms | 2.21 ms | 6.54 ms | 528 | 1396 | 5089 |

- Montagem da região por etapa (ms acumulados): relevo 491, jogador 524, terreno e trilhas 779, água 792, pontes 805, vegetação e rochas 2060, marcos 2072, horizonte e limites 2136
- Objetos instanciados: 40407 em 6449 lotes; colisores 5331; coletáveis 782
- Memória: alocada 485 MB, reservada 813 MB, mono 35 MB

Técnicas usadas e medidas: instancing por células de 50 m com corte por distância e frustum; troca de malha
(árvores) a 150 m; contorno só até 60–160 m; sombras só de árvores, rochas, troncos e pontes, dentro da distância
de sombra; plantas pequenas sem sombra e com distância curta; grama gerada por célula perto da câmera (no máximo
6 células novas por quadro); colisores só em troncos, rochas, troncos caídos, tocos e pontes (nenhum corpo físico
por galho ou flor); relevo calculado em paralelo (0,5 s no build). A meta de desempenho do projeto não existe
ainda; como referência provisória: **≥ 60 fps a 1080p em placa de vídeo média**. A máquina medida passa com folga;
falta medir em hardware modesto (veja "Pendências").

## Validações executadas

- **EditMode** (`Tests/EditMode/RegionTests.cs`, 12 testes): envelope e grade, ids de setor com negativos, atlas de
  25 setores e 20 vizinhos livres, costura exata com uma região ao norte sem mover nada do vale, riachos que nunca
  sobem e encontram o lago no nível, riachos afundados nas margens, trilhas com rampa limitada e secas, pontes acima
  da água com cabeceiras niveladas, cobertura perto do plano, distribuição determinística com ids únicos, sólidos
  fora das trilhas, entrada plana e seca.
- **Lugares** (21/12/2026): casas em chão nivelado, seco e longe de goblins; nada nasce dentro delas nem no pátio das ruínas;
  placas só apontam para lugares que existem; vaga-lumes em 5 a 16 focos; o morro só tem buraco na boca da caverna e no poço
  de luz; toda casa tem piso, teto e cama.
- **PlayMode** (`Tests/PlayMode/RegionWorldTests.cs`, `RegionCaptureTests.cs`): a região monta com seu conteúdo;
  envelope medido de 1.000 × 1.000 m; bordas de setor idênticas; nenhum buraco (raio a cada 10 m em todo o km²);
  entrada segura; tabuleiro contínuo nas quatro pontes; todas as trilhas percorridas pelo controlador do herói;
  capturas, vista superior e vídeo de exploração.
- Os testes já existentes do projeto continuam passando (49 em EditMode; ilha, ganchos e modelos em PlayMode).

## Capturas (renderizadas pelo jogo)

Pontos documentados em `shots` do JSON (repetíveis para comparação): `Logs/vale/capturas.csv`.

| | |
|---|---|
| ![Entrada (câmera de jogo)](media/vale-jogo-entrada.jpg) | ![Pomar junto ao lago](media/vale-pomar_lago.jpg) |
| ![Ponte e riacho](media/vale-ponte_riacho.jpg) | ![Bosque ocidental](media/vale-bosque.jpg) |
| ![Margem rasa](media/vale-margem_rasa.jpg) | ![Mirante do Pico](media/vale-mirante.jpg) |
| ![Cachoeira](media/vale-cachoeira.jpg) | ![Península](media/vale-peninsula.jpg) |
| ![Entrada](media/vale-entrada.jpg) | ![Pôr do sol do mirante](media/vale-por-do-sol.jpg) |

Vídeo: [media/vale-passeio.mp4](media/vale-passeio.mp4) — o herói andando três trechos do circuito (entrada e
pomar, Ponte Central, margem norte), pela câmera de jogo. O herói é movido pelo teste ao longo da trilha (a entrada
de controle não é simulada); o resto é o jogo rodando.

## Arquivos

**Dados**: `Resources/World/Regions/vale_inicial.json` — colinas, platôs, lago, riachos, trilhas, pontes, áreas de
cobertura, pontos de interesse, conexões, entrada e pontos de captura.

**Domínio (C# puro, testável fora do Unity)** — `Scripts/Domain/Regions/`: `RegionMath` (ruído e utilidades),
`Sectors` (`SectorCoord`, `WorldGrid`, `WorldAtlas`), `RegionData`, `Polylines`, `RegionTerrain`, `HeightField`
(+ `CoverStats`), `Scatter` (`ScatterCatalog`, `Scatterer`).

**Runtime** — `Scripts/Runtime/World/Region/`: `RegionLibrary`, `RegionTerrainBuilder`, `PathRibbonBuilder`,
`RegionWaterBuilder`, `BridgeBuilder`, `InstancedNature`, `NatureMeshes`, `NaturePalette`, `StreamedGrass`,
`FarScenery`, `RegionLimits` (+ `WaterSpray`), `CampfireLook`; `Scripts/Runtime/Gameplay/RegionWorld.cs`
(monta tudo) e `RegionBenchmark.cs`.

**Lugares** — `Domain/Regions/`: `BuildingSites` (casas, ruínas, caverna e chão nivelado), `ValleySites`, `Signage`,
`FireflyFoci`; `Runtime/World/Region/`: `Buildings*`, `HouseCraft*`, `Furnishing`, `Indoors`, `SevenBells`, `CaveWorld`,
`Wayside`, `Sculptures`; `Runtime/UI/GameHud.Reading.cs` (cartão de placas e recados); `Runtime/Gameplay/SettlementCapture.cs`
(`-zxlugares`), `VillagersCapture.cs` (`-zxmoradores`) e `PlacesCapture.cs` (`-zxponto`).

**Shaders** — `Resources/Shaders/`: `Foliage`, `FoliageOutline`, `Foliage.cginc`, `Stream`, `SoftParticle`.
Materiais salvos (variantes de instancing no build): `Resources/Materials/Folhagem`, `FolhagemContorno`, `Riacho`.

**Árvores** — geradas em código por `Scripts/Runtime/World/Region/StylizedTree*.cs` (copa, madeira, conífera), com
ramos de folhas miúdas, miolo e casca pintados por `Tools/Arvores/pintar_texturas.py` (`Resources/Textures`):
árvores de copa (`arvore_copa_0..2`), laranjeiras e pereiras (`laranjeira_0..3`, `pereira_0..3`, com as frutas na
copa) e pinheiros (`cipreste_0..1`), cada uma em cinco níveis com a mesma
forma: `_perto` (segunda camada de ramos pequenos), normal, `_meio` (menos ramos, maiores; também faz a sombra), `_lod` (casco único, sem textura) e `_longe`.
Árvore Anciã (`StylizedTreeElder.cs`, plantada por `AncientTree.cs`): araucária de 66 m de altura e 77 m de copa. A
madeira é uma malha única que segue o relevo (tronco com o rosto esculpido em `ElderFace`, nove raízes, galhos em
candelabro), em três níveis; o nível médio é também o colisor. A folhagem são 63 ramadas (`ramada_0..2`), cada uma com o
nível da sua própria distância e a textura `araucaria.png` (`pintar_texturas.py araucaria`). Não some com a distância:
depois de 360 m fica no nível mais simples. O rosto olha para o começo da trilha `acesso_arvore_ancia`.
Frutos (`StylizedTreeFruit.cs`): entre folhas próprias, com cabo e cálice; a pele (poros, sardas, maturação) é pintada em
`ZxFruitSkin`. De longe viram oito faces, um terço deles.
Até 150 m o nível é escolhido árvore por árvore, não por célula. Ramos vistos de perfil somem no shader.
Não há recorte do cenário em volta do herói: copas, troncos e toldo o encobrem. Os arbustos não se abrem: os galhos
vergam na direção do corpo e voltam balançando, como molas amortecidas (`FoliageRustle` calcula, `ZxFoliageYield` dobra),
tremem, soltam folhas e fazem som; captura com `-zxshot arquivo.png -zxarbusto`.
Conferência: `-zxshot pasta/a.png -zxarvores` fotografa todas as espécies, os níveis e o vale de dia, à tarde e à noite. Os `.fbx` dessas árvores continuam na pasta,
mas o jogo não os usa mais.

**Modelos** — `Tools/Blender/build_nature.py` gera `Resources/Models/Nature/*.fbx` (67 modelos, incluindo versões
`_lod`; o jogo usa os de arbustos, rochas, troncos, plantas, frutas soltas e pontes) e as fontes editáveis em
`Art/Blender/Natureza/*.blend`:

```
"E:\Steam\steamapps\common\Blender\blender.exe" -b --factory-startup -P Tools/Blender/build_nature.py -- "Zeldexile/Assets/Zeldexile/Resources/Models" "Art/Blender/Natureza"
```

**Editor** — `Scripts/Editor/RegionSceneBuilder.cs`; cena `Scenes/ValeInicial.unity`.

**Alterados (mudanças pequenas)**: `PrototypeWorld` (modo `PlayerOnly` para regiões montarem só o jogador),
`AtmosphereController` (`FogDistanceScale`), `ToonLighting.cginc` (luzes extras não clareiam mais o retângulo
inteiro da luz — bug latente que a fogueira revelou), `GrassField` (`BuildClump` público), `Materials` (duas
frutas), `ModelImportSettings` (modelos de natureza legíveis), `PrototypeSceneBuilder`/`WindowsBuild`/`BuildCapture`
(cena do vale no build e `-vale`), `build_models.py` (`main()` protegido para reutilizar as funções),
`Tools/DomainCheck` (inclui o domínio das regiões).

Todos os recursos são próprios, gerados por código. Os mockups ficam só como referência conceitual (não estão no
projeto como recursos do mundo).

## Pendências reais

- **Travamento da placa em Direct3D 12**: em 21/12/2026 a placa de vídeo parou de responder (`887a0006`, evento 141 do
  Windows) em 3 de 10 execuções, em momentos sem nada em comum: herói parado na entrada, câmera na feira e logo depois
  de montar a região. Outro jogo pesado usava a placa ao mesmo tempo. O jogo passou a abrir em Direct3D 11
  (`WindowsBuild.UseDirect3D11`), com o mesmo custo por quadro. A causa não foi encontrada: `-force-d3d12` volta ao modo
  antigo para investigar, e a camada de depuração exige o recurso "Ferramentas Gráficas" do Windows.
- **Desempenho em hardware modesto**: só medido numa máquina topo de linha. Faltam medições numa placa de entrada
  e definir a meta oficial.
- **Áudio ambiente**: o projeto não tem estrutura de áudio; o vale não tem sons ainda.
- **Frutas nas copas**: são visuais; derrubá-las (golpe, flecha, sacudir) depende de uma mecânica que não existe.
- **Ciclo de dia**: verificado ao meio-dia, às 10 h e no pôr do sol (capturas); a noite não foi revisada no vale.
- **Carregamento por setor**: não existe no projeto; os 25 setores ficam carregados (2,1 s de montagem, 485 MB
  alocados). Os dados e ids por setor já permitem ligar/desligar setores quando isso for necessário.
