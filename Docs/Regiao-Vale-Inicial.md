# Vale dos Pomares — primeira região do mundo aberto

Primeiro quilômetro quadrado do mundo aberto de Exzel: um vale verde com campos, colinas, pomares de
laranjas e peras, bosques, um lago com praia, península e enseada, riachos com pequenas quedas, quatro pontes
de madeira, mirantes e torres de calcário. Tudo é montado em tempo de execução a partir de um arquivo de dados,
com sementes fixas: toda execução produz o mesmo vale.

![Vista ampla do vale](media/vale-vale_amplo.jpg)

## Como abrir e jogar

- **No editor**: abra `Assets/Zeldexile/Scenes/ValeInicial.unity` e aperte Play. O jogador começa na entrada
  (U 503, V 116), na beira do Pouso da Lua Mansa (o acampamento inicial, com cinco moradores), olhando para o norte.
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
| Árvore Anciã | 365, 470 | Araucária milenar de 59 m, com copa de 81 m em guarda-chuva, no outeiro do prado (marco visual) |
| Bosque ocidental | 160, 615 | Bosque denso sobre o planalto, clareira interna, riacho do bosque com raízes expostas |
| Riacho das Pedras | 262,872 → 640,474 | Nasce nas colinas, cai 4 m na Cachoeira, desce em cascatas e chega ao lago |
| Ponte Central | 480, 540 | Travessia do circuito principal |
| Lago Espelho | 618–910, 280–750 | Enseada (SO), península (O), praia de areia (S), margem arborizada (N), margem rochosa (L); até 39 m de fundo, com aldeia afogada, fossa de cristais e vida própria (ver [O Lago Espelho por dentro](#o-lago-espelho-por-dentro)) |
| Colinas setentrionais | 500, 850 | Mirante do Vale (540, 772), Mirante do Pico (512, 890), Mesa Norte (120 m) |
| Mesa Nordeste e Pedra do Vigia | 875, 885 / 575, 700 | Torres de calcário claro com penhascos em degraus |
| Rio da Saída | 868,326 → borda leste | Sai do lago a sudeste por uma ravina com uma queda de 2,4 m |

### Acampamentos de goblins protegidos pela pedra (`CampGround.cs`, `GoblinCampSites.cs`)

| Acampamento | U, V | Defesa | Entrada |
|---|---|---|---|
| Da entrada | 475, 205 | cova com paredão de uns 7 a 8 m em volta, mais baixo junto à boca | uma boca ao sul |
| Do prado | 445, 375 | alto de um morro 6,5 m acima do campo, com paredão em volta | uma rampa a sudoeste |
| Do bosque | 170, 335 | fundo de um desfiladeiro, paredão de 6 a 11 m | a boca a nordeste, com os bugios de vigia na mata do lado de fora |

O chão do acampamento continua plano, e nenhuma pedra ou árvore nasce na passagem. Os goblins conhecem a saída
(`CampGround.Next`, ligado em `EnemyBrain.Way`): perseguem e voltam pela boca ou pela rampa, sem empurrar a parede, e não
notam com os olhos quem está atrás da pedra (o ouvido continua a 3,5 m). O paredão se escala, então dá para chegar por cima.
Testes: `RockGuardsEveryGoblinCampButForOneWayIn`, `GoblinsLeaveAndReturnByTheMouthOfTheirCamp` e `TheOpenCountryIsBroken`.

**Nada de acampamento se escala** (pedido do dono, 27/12/2026): tendas, barracas, carroças, bancas, mastros, estacas e abrigos levam `NoHolds` (`World/Region/Doorways.cs`), e o herói não se agarra neles nem do chão, nem com salto, nem vindo de uma pedra ao lado. Pedra, árvore (menos a Anciã) e parede de casa continuam escaláveis; o tablado do trapiche também (`Block.Holds`), para quem sai do lago. Teste: `NothingACampIsMadeOfCanBeClimbed`.

**Bandeirinhas:** o pano é curvo e um pouco torcido (`CampCraft.Flags`). Reto na vertical, ele ficava de quina para o sol alto e a sombra sumia do meio da manhã ao meio da tarde. Dentro de casa ele segue reto.

### Cobertura do solo (medida no terreno construído)

Cada célula conta uma vez, pela cobertura dominante (`CoverStats`):

| Cobertura | Plano | Implementado |
|---|---:|---:|
| Campos, prados e clareiras | 42% | 47,3% |
| Bosques | 20% | 17,1% |
| Pomares | 16% | 12,2% |
| Água | 11% | 10,3% |
| Encostas rochosas e afloramentos | 11% | 13,1% |

A tabela é de antes do terreno quebrado de 27/12/2026, que aumentou a parte de rocha; falta medir de novo.
Os pomares ficaram abaixo do plano: os maiores pomares encostam no lago e nas trilhas, onde não se planta.
Aumentar `pomar_*` em `vale_inicial.json` sobe a participação sem mexer em código.

## Relevo e água

O modelo (`Domain/Regions/RegionTerrain.cs`) monta o chão em camadas, sempre a partir dos dados:

1. **Escala grande**: base ondulada (ruído em 3 oitavas), 13 colinas com contorno irregular, 4 platôs de
   calcário com penhascos em degraus (`plateaus`). As colinas são cortadas em **patamares** de 15 m com paredões
   de rocha quase verticais (`relief.terrace*`), no estilo dos mundos abertos anime. A 18 m das trilhas, dos
   riachos, dos pontos de interesse e da entrada, e na faixa da borda da região, a colina continua suave: esses
   corredores são as rampas entre os patamares, e toda trilha segue caminhável.
2. **Escala média**: ondulação dos campos (70 m), barrancos, transição colina–planície pelas próprias colinas, e o **terreno
   quebrado** (`Domain/Regions/Landforms.cs`, pedido do dono em 27/12/2026: "o vale está muito aberto"): 10 cristas e 4 grotas
   desenhadas em `landforms` no JSON (linha, altura, largura, degraus), mais outeiros e covas rasas de ruído (`relief.knoll*`,
   `hollowDepth`). As cristas fazem curva, alargam e estreitam; um lado cai em paredão e o outro desce em encosta, e os lados
   se alternam. A máscara `Landforms.Open` deixa como estavam as estradas, os riachos, a margem do lago, a borda da região,
   as casas, os lugares, a área da caverna (118 m) e a clareira da Mesa Norte: por isso pontes, trilhas e caverna não
   precisaram ser refeitas. Quem criar um lugar novo no meio do campo acrescenta o ponto dele ali.
3. **Escala pequena**: rugosidade de 9 m, irregularidades junto às trilhas, raízes e pedras semienterradas
   (as pedras afundam 12–45% do tamanho no chão).
4. **Lago**: polígono irregular de 33 pontos (99.000 m²); plataforma rasa e caminhável de 14 m (mais larga na
   praia, quase nenhuma na margem rochosa), depois o talude cai para uma planície de ~21 m, com o canal do estreito (19 m), a nascente do norte (31 m) e a fossa (39 m). A margem sobe devagar na praia e rápido na rocha.
5. **Riachos**: o leito acompanha o chão sob a linha central, afundado 1–1,4 m, **nunca sobe rio abaixo**
   (teste `StreamsNeverRunUphillAndMeetTheLakeAtItsLevel`); trechos íngremes viram poços e cascatas de 1,1–1,4 m;
   quedas declaradas nos dados (`fall`) viram cachoeiras. Onde a água desce cerca de 1 m ou mais em 2 m, `Waterfalls`
   troca a fita do rio por um véu em arco de queda livre (duas camadas), com rocha molhada atrás, espuma e névoa no pé;
   a textura dos fios sai de `Tools/Agua/textura.py`. Larguras de 2,2 a 10 m. O riacho que alimenta o lago
   chega exatamente no nível dele; o rio que sai começa nele e desce. A grade do chão tem 2,5 m, mais larga que muito
   riacho: `HeightField.SinkStreams` baixa os cantos até o meio do canal ficar sob a água (teste
   `NoSandCrossesTheStreams`), e o vau de uma trilha fica raso, com a margem em rampa.
6. **Trilhas**: perfil suavizado e limitado em rampa (17% no circuito, 20% nas secundárias), com cortes e aterros
   de no máximo ~2,7 m; nas pontes, a trilha vira cabeceira firme na altura do tabuleiro.

Água visível: superfície do lago só sobre a bacia (nunca aparece através do chão), com cor por profundidade,
espuma na margem, reflexo do céu e ondas leves (`Zeldexile/Water`). Riachos e rio são faixas que seguem o leito,
com faixas de espuma correndo no sentido da descida, mais densas nos trechos íngremes, e borrifo ao pé das quedas
(`Zeldexile/Stream`). Natação usa o `WaterVolume` existente, no lago inteiro; as margens rasas continuam
caminháveis (o motor só nada onde a água passa do peito).

Encontros de água: na foz e na saída do lago as duas águas se misturam ao longo de uns 10 m (o lago some rio acima, a
fita some lago adentro), e o riacho do bosque se mistura ao Riacho das Pedras. A fita do riacho vai até encostar na
margem e, ao lado de um degrau, desce até o chão. A cor do lago vem da fundura sob cada ponto, gravada na malha
(`RegionWaterBuilder.BuildLake`), e não do comprimento do olhar dentro da água; a partir de 3,4 m de fundura a água é
quase opaca, porque dali para baixo o fundo só é decorado com a câmera perto da água.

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
pontes (teste `SolidObjectsKeepOffPathsAndBridges`). Cerca de **43 mil objetos** desenhados com GPU instancing, entre eles
**4.711 árvores de 27 espécies** (eram 3.119 de 4):

| Camada | Modelos | Regras principais |
|---|---|---|
| Árvores | 27 espécies, 55 modelos, 25 deles do dono (tabela abaixo) | cada espécie cresce em **manchas** próprias; nenhuma em fileira |
| Arbustos | `arbusto_0..2` | transição bosque–campo, pé de pedras, margens de riacho |
| Rochas | `rocha_0..2`, `rocha_grande_0..6`, `seixo_0..2` | (`rocha_grande_3..6` são os **penedos**, camada `penedo`: pedra em pé, lajes empilhadas, dorso comprido e blocos juntos, nas cristas, nos outeiros e soltos no campo) afloramentos, pés de penhasco e de cachoeira, margens rochosas, riachos; parcialmente enterradas, com a pedra das falésias até 70 m (`ZX_STONES` em `Foliage.shader`); nenhuma em parede íngreme |
| Troncos e tocos | `tronco_caido_0..1`, `toco` | chão do bosque e beiras de riacho; deitados acompanhando o declive. Galho solto não existe mais no chão: os 12% que davam lenha viraram um feixe que se pega com F |
| Samambaias | `samambaia_0..1` | sombra úmida do bosque e beira de riacho |
| Juncos | `junco_0..1` | margem rasa do lago e bordas dos riachos |
| Flores | `flor_branca_0..1`, `flor_amarela_0..1` | prados floridos e manchas nos campos |
| Grama | tufo do projeto (`Zeldexile/Grass`) | gerada por células de 16 m só perto da câmera; mais alta nos prados, rala sob árvores, ausente nas trilhas. Nos **capinzais** há 70% mais touceiras, na altura da cintura (nunca acima: a lâmina cruzaria a câmera), com espigas e flores |

### Pedras modeladas (`StoneGroups.cs`, `HewnStone.cs`, `Tools/Pedras`)

Cinco conjuntos do Meshy trazidos pelo dono (28/12/2026; fontes em `Art/Pedras`) viraram 23 pedras: dois monolitos, o maciço, o trio, seis blocos em
degraus e treze soltas. De cada uma ficou o que é bom (forma, rachaduras, onde há musgo); o que não é do vale saiu: capim e arbustos colados, a
neve (virou musgo) e as cores de cada coleção. A cor vem da paleta calcária do jogo, no shader (`ZX_HEWN` em `Foliage.shader`, `ZxHewnStone`).

- **Tamanho**: maciço 9,5 m de largura por 6,5 m; monolitos e degraus de 4 a 5 m de altura; as soltas vão de lascas de 1 m a lajes de 5 m.
  Cada lugar varia a escala.
- **Lugar**: nunca sozinhas. Uma pedra principal, companheiras e lascas, com receita própria para encosta quebrada, margem, mata, beira de estrada
  e campo aberto. É a última camada plantada (`Scatterer.Outcrop`): nada do que já existia mudou de lugar. Trilhas, pontes, casas, bandos e reservas ficam livres.
- **Custo**: uma pintura só para todas (`pedras_tom` e `pedras_relevo`, 4096); de 740 a 7.400 triângulos de perto e de 260 a 670 de longe, com troca a 34, 55 ou
  85 m conforme o tamanho.
- **Refazer**: `bash Tools/Pedras/refaz.sh` (menos de 1 min; medida de cada pedra em `ped_lista.py`). Segundo argumento = pasta de prova, sem mexer
  no jogo; `ped_ve.py` fotografa no Blender. Quem mudar a medida de uma pedra muda também `StoneGroups.cs` e repinta o mapa.

### As árvores (`TreeSpecies.cs`, `Scatter.cs`)

Pedido do dono em 25/12/2026: pelo menos 20 tipos, de vários tamanhos, árvores de flor rosa, coqueiros perto do lago, mata
e capim densos, e **nada alinhado**. São nomes de árvores do Brasil (motivo de cada um em `Docs/Lore.md`, seção 12).

| Espécie | Modelos | Altura do modelo | Como é | Onde cresce |
|---|---|---|---|---|
| Figueira | `figueira_0` | 16 m | a maior copa: tronco largo de raízes grossas, galhos à mostra (Meshy) | poucas, nas matas, bosques e sozinhas no campo |
| Jequitibá | `jequitiba_0..1` | 20 a 23 m | tronco reto e alto, copa lá em cima (Meshy, com metros a mais de tronco limpo) | matas e bosques |
| Mangueira | `mangueira_0..1` | 11 a 14 m | copa escura, fechada e redonda | matas, bosques e campos, em manchas |
| Árvore de copa | `arvore_copa_0..2` | 9,7 a 13 m | a árvore comum do vale | bosques, bosque ralo, margem arborizada, poucas nos campos |
| Araucária | `araucaria_0..1` | 12 a 15 m | candelabro em andares, como a Árvore Anciã quando jovem | encostas altas, em grupos |
| Pinheiro | `cipreste_0..1` | 9,0 a 12 m | cone em camadas | em grupos, perto do lago, em encostas e afloramentos |
| Ipê-rosa | `ipe_rosa_0..1` | 8,3 a 9,6 m | tronco escuro, grosso e torto, copa larga só de flores rosa (Meshy) | **floradas** e, espalhado, campos e beiras de trilha |
| Ipê-amarelo | `ipe_amarelo_0..1` | 8,2 a 9,9 m | tronco fino, copa só de flores amarelas (Meshy) | floradas, bosque ralo, pedras |
| Jacarandá | `jacaranda_0..1` | 9,1 a 11 m | flores lilases sobre folhagem fina | floradas, campos e beiras de trilha |
| Flamboyant | `flamboyant_0..1` | 8,2 a 9,8 m | baixo e muito largo, vermelho-alaranjado (Meshy) | campos abertos e floradas, solto |
| Chorão | `chorao_0..1` | 9,0 a 11 m | cortinas de ramos até o chão, que balançam | beira do lago e dos riachos |
| Cajueiro | `cajueiro_0..1` | 6,0 a 7,0 m | tronco deitado e torto, copa baixa | atrás das praias, pedras e campos |
| Coqueiro | `coqueiro_0..2` | 9,9 a 14 m | tronco fino, curvo e inclinado, 21 folhas e cocos | **praias e palmeirais do Lago Espelho** (nenhum a mais de 50 m da água) |
| Buriti | `buriti_0..1` | 11 a 14 m | palmeira de folhas em leque | margem com juncos, palmeirais e beira de riacho |
| Embaúba | `embauba_0..1` | 9,5 a 12 m | tronco claro e anelado, folhas em mão, prateadas por baixo | borda das matas e bosques |
| Quaresmeira | `quaresmeira_0` | 6,1 m | pequena, flores roxas | borda dos bosques e floradas |
| Jabuticabeira | `jabuticabeira_0` | 5,2 m | frutos pretos grudados no tronco | borda dos pomares |
| Laranjeira / pereira | `laranjeira_0..3`, `pereira_0..3` | 4,0 a 5,8 m | jovem, adulta, aberta (galho baixo escalável), inclinada | pomares, em manchas irregulares; algumas soltas junto às trilhas |
| Juçara | `jucara_0..1` | 9,9 a 13 m | palmeira fina e alta, de palmito verde | dentro das matas |
| Bananeira | `bananeira_0..1` | 3,5 a 4,3 m | folhas largas, algumas rasgadas pelo vento | matas e beira de riacho |
| Samambaiaçu | `samambaiacu_0..1` | 2,8 a 4,2 m | samambaia de tronco | sombra úmida das matas |
| Bambu | `bambu_0..1` | 7,4 a 10 m | touceira de 15 a 22 colmos | beira de riacho e margem arborizada |
| Árvore seca | `arvore_seca_0..1` | 6 a 8 m | só o esqueleto cinza, de galhos torcidos (Meshy) | rara, em pedras e campos |
| Paineira | `paineira_0..1` | 13 a 14,5 m | tronco bojudo, copa enorme rosa-clara (Meshy) | floradas, bosques e solta no campo, a 8 m das estradas |
| Sapucaia | `sapucaia_0` | 15,5 m | tronco reto e fino, copa alta de folhas novas cor de cobre (Meshy) | borda das matas e floradas |
| Manacá | `manaca_0` | 4,8 m | baixo, de tronco deitado, flores brancas, rosas e roxas ao mesmo tempo (Meshy) | borda dos bosques e floradas |

- **Árvores modeladas** (28/12/2026, 17 modelos Meshy do dono, em `Art/Arvores`, fora do git). Catorze espécies usam esses modelos: árvore de copa,
  figueira, jequitibá, mangueira, ipê-rosa, ipê-amarelo, jacarandá, flamboyant, cajueiro, quaresmeira, árvore seca, paineira, sapucaia e
  manacá, em 25 modelos do jogo (o mesmo original serve a duas espécies, com altura, cor e lado próprios: tabela `Looks` em `ModelledTree.cs`).
  - **Do original ao jogo.** Cada um tem de 5 a 360 MB, pesado demais para centenas de cópias. O tronco e os galhos são os do modelo, reduzidos, com a
    casca dele gravada em textura; a copa é refeita com ramadas fotografadas das folhas dele, postas onde elas estão. Tudo soma
    10 MB (`Resources/Models/Nature/arvores.bytes`) e três texturas (`arvores_folhas`, `arvores_casca`, `arvores_relevo`).
  - **Cinco níveis:** cerca de 14 mil triângulos até 20 m, 8 mil até 45 m, 1.700 até 150 m, 360 até 380 m e 50 no horizonte. As folhas se mexem no vento
    como as das outras. A cor de cada espécie vem do código; a pintura do modelo só diz a variação em volta dela.
  - **De longe a copa é um corpo fechado**, sem vãos: a cor dele já desconta a sombra entre as ramadas (medida, para a troca a 150 m não aparecer).
  - **Refazer:** `bash Tools/Arvores/modelos/refaz.sh`.
  - Continuam feitas em código, por não haver modelo para elas: palmeiras, bananeira, samambaiaçu, bambu, embaúba, araucária, pinheiro, chorão,
    jabuticabeira, laranjeira e pereira.
- **Sem fileiras.** Árvore não usa mais o centro da casa da grade: cai em qualquer ponto dela (`ScatterLayer.Free`), a
  maioria das casas fica vazia e cada árvore guarda o espaço da própria copa (`Crown`), então os grupos adensam e rareiam
  como crescimento. Os pomares deixaram de ser linhas. O teste `TheValleyGrowsManyKindsOfTreeAndNoneInRows` divide cada
  casa em 5×5 e reprova se uma posição passar de 11% (o acaso dá 4%; a pior hoje tem 6,7%).
- **Manchas.** Cada espécie tem moitas de tamanho próprio (`Patch`, `Share`, `Stray`): dentro delas é comum, fora quase não
  aparece. É o que impede o vale de virar uma mistura igual em toda parte.
- **Copa baixa longe da estrada.** A copa não segura a câmera (só o tronco tem colisor), então debaixo de uma copa baixa a
  lente fica entre as folhas, como já acontecia nas laranjeiras. Por isso cajueiro, flamboyant, mangueira e chorão guardam
  de 3,4 a 4,5 m da beira das estradas (`PathClearance`), e a saia do cajueiro e do flamboyant deixa o herói passar por baixo.
- **Céu aberto nos acampamentos** (escolha do dono em 26/12/2026: afastar as árvores, a câmera fica como está). Nos três
  acampamentos de goblins, no Pouso da Lua Mansa, no pouso dos viajantes e no dos tropeiros, nenhuma folha fica entre 1 e
  5 m de altura dentro da clareira mais 6 m, onde a câmera anda atrás do herói. São 17 árvores a menos; nenhuma outra mudou de
  lugar, porque a árvore só é retirada depois de guardar o próprio espaço. O alcance de cada copa baixa está em
  `ScatterLayer.LowLeaves` e o teste `CampSkyTests` o confere contra os modelos: espécie nova ou copa maior pede o número novo.
  Fora dos acampamentos, e com a roda do mouse afastada além do normal, a lente ainda pode entrar numa copa.
- **Mata do desfiladeiro** (27/12/2026): área `mata` elíptica em volta de (222, 372), na boca do acampamento do bosque, criada para os
  bugios de vigia. Os quatro bandos (`BugioSites.cs`) moram em mata fechada, cada um numa clareira de treino de 6,5 m de raio: vigias (224, 369),
  trilha (177, 538), clareira (160, 632) e encosta (304, 862). `BugioStaffTests` falha se um bando ficar fora da mata.
- **Áreas novas** no JSON da região (22 polígonos): `mata` (47 mil m² de mata fechada, com figueiras, jequitibás, juçaras,
  samambaiaçus e chão de mata), `florada` (16 mil m² de ipês, jacarandás e flamboyants), `palmeiral` (10 mil m² de coqueiros
  e buritis na beira do lago) e `capinzal` (26 mil m² de capim alto). Viram os campos `Jungle`, `Blossom`, `Palms` e
  `TallGrass` do terreno.
- **Acrescentar uma espécie:** a camada em `ScatterCatalog` (e em `ScatterCatalog.Trees`), o modelo em
  `StylizedTreeFlora.cs` ou `StylizedTreePalm.cs` e uma linha em `TreeSpecies.All` (tronco do colisor, sombra, textura).
  Colisor, sombra no capim, chão de mata, mapa e teste de níveis saem dessa linha; o alcance da copa, que decide se a
  árvore está na tela, é medido do próprio modelo (`RegionWorld.ReachOf`).
- **Texturas das feitas em código:** `copas_b.png` (cachos de flor, folhagem fina, folha de embaúba, ramos do chorão) e `palmas.png` (folhas de
  coqueiro, juçara, samambaiaçu, leque do buriti, ramo de bambu, folha de bananeira), pintadas por
  `python Tools/Arvores/pintar_flora.py`. A flor entra na tinta do bosque com cor própria (`OwnColour`).
- **Pétalas no vento** (`BlossomPetals.cs`, `Petal.shader`; pedido do dono em 25/12/2026): as árvores de flor
  (ipê-rosa, ipê-amarelo, jacarandá, flamboyant, quaresmeira, paineira e manacá) soltam pétalas da cor das próprias flores, que
  descem no vento e pousam no chão ou no que estiver no caminho (telhado, pedra, tronco). **Só uma ou outra, às vezes**
  (pedido do dono em 26/12/2026: a primeira versão, com até 230 por árvore, parecia chuva).
  - **Caminho fixo, sorteado uma vez.** Cada pétala sai de um ponto da copa (medido da malha do modelo, `CrownOf`), cai de
    0,75 a 1,25 m/s e deriva com o vento prevalente; a que não pousa em 26 m é descartada. O movimento é todo do
    sombreador (ciclo, balanço, tombo, rajada): uma malha parada por quadrado de 48 m, só os nove quadrados em volta da
    câmera, montados em fatias de 1,5 ms por quadro.
  - **Quantidade e cor** por espécie em `TreeSpecies` (`Petals`, `PetalLight`, `PetalDeep`): ipê-rosa 5, flamboyant, jacarandá e
    ipê-amarelo 4, quaresmeira 3, vezes o quadrado da escala da árvore (de 2 a 9 por árvore). Cada uma passa só de 12 a 26%
    do ciclo no ar (`air`, em `Shed`), ou seja, cai uma ou duas vezes por minuto. Em volta da florada de `cds` 106, −432
    são 152 pétalas, umas 30 no ar de cada vez.
  - **Nada piscando.** A pétala cresce ao se soltar e encolhe ao pousar, nunca aparece nem some de uma vez. Com menos de
    1,5 pixel ela mantém o tamanho e perde opacidade; some entre 22 e 35 m; pequena na tela, gira só no plano da imagem
    (de perfil ela sumiria por um quadro). Não entra na textura de profundidade (água, névoa e raios de sol a leem) e
    não tem passe de sombra.
  - **Luz** no modelo das folhas: lado de sombra azulado, sol na cor do dia, sombra de nuvem e atmosfera. A sombra é
    **só a da própria copa**, calculada sem mapa de sombra (a copa vale como um elipsoide contra a direção do sol):
    pétala que passa debaixo da copa vizinha fica clara. De noite apagam junto com a copa.
  - **Folhas secas** (27/12/2026): oito espécies sem flor (as das matas, os pomares, figueira, jequitibá, mangueira, salgueiro e
    cajueiro) soltam uma folha dourada de vez em quando, oscilando mais que a pétala. Nunca vermelhas: vermelho é pista.
    Teste `TheWoodLosesALeafNowAndThen`.
  - Não se acumulam no chão, e a chuva não muda a queda. Teste `TreesInFlowerShedPetalsThatLandOnSomething` (cada
    caminho cai mais de 0,8 m, não passa de 20 m de deriva e só para acima do chão onde há colisor).
- As frutas caídas mudaram de lugar com o replantio: os ids antigos (`vale_inicial/laranjeira/45_27/fruta0`) de jornadas já
  salvas deixam de existir e as frutas voltam a aparecer nos pés novos.

Marcos únicos: Árvore Anciã (`arvore_ancia`), fogueira da entrada. Pontos de interesse: Mirante do Vale, Mirante
do Pico, Árvore Anciã, Clareira do Bosque, Enseada Rasa, Ponte Central, Cachoeira do Riacho, Pedra do Vigia,
Raízes do Riacho do Bosque, Ponta da Península, Prado das Flores, Praia do Sul.

**Coletáveis** (sistema existente `MaterialPickup`): frutas caídas sob ~30% das frutíferas (novos materiais
`laranja_vale` e `pera_dourada`, cozináveis) e feixes de lenha no bosque. As dez frutas do jogo têm modelo próprio (Meshy, do dono, 28/12/2026:
`Art/Frutas/frutas.glb`, uma malha só com as dez), cada uma no seu tamanho, da pimenta de 14 cm à melancia de 41 cm; valem no chão, na mochila e no documento
de itens (`World/FruitModels.cs`). Medidas e poses ficam na tabela de `Tools/Frutas/frutas_exporta.py`; refazer com `bash Tools/Frutas/refaz.sh`. As maçãs, laranjas,
peras, bananas e melancias de caixotes, cestos, sacos, carroças, pratos e da banca do Cosme são versões leves dos mesmos modelos, dentro da malha de cada peça
(`World/Region/CampCraft.Fruit.cs`, pintadas em `Camp.shader`). As das copas ficam como peças do cenário, por decisão do dono; goiaba, jabuticaba e castanha ainda
não têm modelo. Cada coletável tem id estável
(`vale_inicial/laranjeira/45_27/fruta0`). Frutas nas copas são só visuais por enquanto.

Vento: uma direção para tudo, e **uma rajada só** (`WindField.cs`, 27/12/2026). Ela é uma frente que atravessa o vale: chega depressa,
passa devagar e deixa calmaria atrás. No mesmo lugar e na mesma hora ela deita o capim, corre pela copa de baixo para cima,
encrespa a água em manchas que viajam, inclina fumaça, fogo e bruma das cachoeiras e levanta cabelo, saia, cortina e bandeira.

- **O capim e os arbustos cedem a todos** (`WalkersInGrass.cs`): herói, bichos e moradores, até oito perto da câmera.
- **Ar visível** (`AirMotes.cs`, `AirMotes.shader`): grãos de poeira e sementes de penugem que o sol acende perto da câmera, mais
  fortes contra a luz. Somem à noite, na chuva, dentro de casa, na caverna e debaixo d'água.
- Medido em onze mirantes, uma janela: 2,2 a 6,0 ms por quadro, igual ao de antes. Cintilação dentro do ruído.

Contorno escuro só de perto (como os personagens); de longe, árvores trocam para versões mais simples (`_perto` até 20 m, `_meio` a 45 m, `_lod` a 150 m, `_longe` a 380 m). A troca é uma dissolução de 0,6 s que sempre termina: com a câmera parada, nenhuma copa fica pela metade (antes ficava pontilhada em xadrez).

## O Lago Espelho por dentro

O lago é fundo e tem o que ver em toda a descida. Para mergulhar, nade e segure **Ctrl**; debaixo d'água o herói vai
para onde a câmera olha, **Ctrl** desce, **Espaço** sobe e **Shift** apressa (gasta stamina). O ar dura 40 s, aparece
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
| **Pouso da Lua Mansa** | 510, 122 | O acampamento inicial: tenda da feiticeira, forja (com o atabaque do Jorge no canto da frente, sob o lampião; `AtabaqueDrum`), carroça de preciosidades, cestas de frutas, barracas, fogueira com panela. Do outro lado da estrada, em 514, 112, a **tenda do herói**: cama de graça (dormir até a hora escolhida) e um baú cuja tampa abre com a tecla e se fecha sozinha a 5 m; ainda não guarda nada (`CampCraft.HeroTent`, `HeroChest`) |
| **Tenda da Chiquinha** | 505,8, 109,2 | A oeste da tenda do herói, aberta para a estrada: lona em listras de mostarda e verde-azulado com fitas e um pente grande (modelo do Meshy, `BraiderTent`), cabeça de madeira com a trança em que ela trabalha, banco, espelho, mesa de fitas e cama (`CampCraft.BraiderGoods`). É onde o herói muda o cabelo, em pé ao lado do espelho |
| **Curral do Rosalino** | 528, 105,5 | Pasto cercado ao lado da tenda do herói, com quatro cabeças de gado (Moça, Fubá, Jabuticaba e a novilha Prosa), porteira que abre com a tecla e se fecha sozinha, cocho e lama onde o gado pisa. Do lado de fora: o cavalo Sete-Estrelo no palanque, a sela num cavalete rústico e a barraca do boiadeiro. Medidas em `Domain/Regions/Corral.cs`, montagem em `Wayside.Corral.cs`, bichos em `CorralHerd`, lama em `PathRibbonBuilder.CorralGround` e `Trail.shader`. Conferir: `-zxcurral` |
| **Canto do Sereno** | 507,5, 128,9 | Ao norte da fogueira, entre a tenda da Matinta e a ferraria, aberto para o fogo: toldo baixo listrado, manta, tigela de água, osso e o graveto. É onde o cachorro do acampamento dorme, das 21h30 às 5h30, e se abriga da chuva (`Encampment.Den`, `CampCraft.DogCorner`). De dia ele anda pelo pouso (`DogMind.Places`) |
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
| Oferenda da encruzilhada | 349,1, 266,4 (`cds` -130.89, -273.58, 106.22, 5.4) | Só de noite (18h14 às 5h46): alguidar de farofa com pimentas, cachaça, copo, panela de barro, charuto, rosas e oito velas que se acendem uma a uma, com chamas que o vento do capim deita e luz fraca, de 2,6 m. De dia não sobra nada, nem capim amassado. Modelo do dono (`Art/Oferenda`), fora de `ValleySites`: `OfferingSite` e `NightOffering` |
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
| Lapa da Mãe-d'Água | 885, 842 | 405, 302 | Galeria com pinturas, descida, toca dos dois Trolls da Lapa (de dia, um de vigia na boca do corredor e o outro junto ao fogo, atiçando as brasas; de noite, os dois dormem sentados em volta dele), salão com lago fundo, poço de luz que sai no alto da mesa (874, 902), câmara do tesouro |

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
  das tochas e dos cristais calculada por raios. Quem está dentro dela (herói, morador, criatura, objeto) lê essa luz numa grade
  de sondas de 2 m (`_ZxCaveLight`); `CaveWorld.Lights` leva a luz do ar 2 células para dentro da rocha funda, senão quem encosta
  numa parede, ou só tem os pés no chão, cai meio para fora e fica com a sombra da cor do céu. A rocha continua lendo a grade como
  foi assada (`_ZxCaveBare`): é a diferença entre ar e rocha que dá o lado da luz nas paredes. A fogueira da toca dos trolls é subterrânea
  (`CampfireLook.Build(..., underground: true)`): arde igual ao meio-dia e à meia-noite, porque a luz do dia não chega lá.
  **Sombra de quem está lá dentro** (`CaveBody.cs`, `Cave.shader`): a luz da caverna é assada e não há sol, então cada corpo é descrito por até 14 membros (linhas grossas entre juntas) e a
  rocha escurece debaixo dele e atrás dele, vista da fogueira da toca. Valem até 6 corpos por vez, e a sombra do fogo, a até 12 m dele; troll e herói já têm. O pó não faz sombra. **Luz com direção**: o troll usa
  `Troll.shader`, em que a luz assada cai de dois lados (`CaveWorld.Lean`: o quente vem das fogueiras, o frio dos cristais e das bocas), cada um com o corte de cel que o sol tem do lado de fora.
  **Depois de mudar o relevo do vale, refaça a caverna**, ou a boca descola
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
| Jarro de cerâmica | 7 a 10 | correndo, tomba de lado e rola de 2 a 9 m; andando, escorrega ou tomba; quebra se bater a mais de 9 m/s | quebra no 1º (a tampa sai inteira); soco só derruba | nada |
| Caixote | 4 vazio, 11 cheio | é empurrado pelos pés | quebra no 3º | frutas, que rolam e se pegam com F |
| Cesto | 1,5 a 5 | é empurrado pelos pés | não quebra | frutas |

- O herói perde velocidade conforme o peso do que empurra (`LooseProps.Yield`), e o que está tombado não vira degrau para ele.
- Os cacos somem depois de 24 s (no máximo 110). Flechas e armas lançadas também empurram e quebram.
- Os jarros são os quatro modelos do dono (`Art/Jarros/jarros.glb`, `bash Tools/Jarros/refaz.sh`, `JarModels.cs`), em grupos no acampamento inicial: lugares em `Encampment.Jars`,
  captura `-zxjarros`. O peso fica na altura da barriga (`JarModels.Jar.Weight`): mais baixo, o jarro caído se levanta sozinho, como um joão-bobo.
  Na corrida ele tomba de lado, sempre para longe dos pés (`LooseProp.Shove`), e sai girando na velocidade em que anda (`LooseProp.Roll`); nunca segura os pés do herói (`LooseThing.Yields`).
- As posições **não entram no salvamento**: ao recarregar o vale, tudo volta ao lugar.
- Os caminhos dos moradores desviam do lugar de origem de cada objeto (`VillagePaths`).

### Espantalhos (`Domain/Scarecrows.cs`, `Scarecrow.cs`, `CampCraft.Scarecrow*.cs`)

Há dois: na Roça da Vó Jurema e no Carro da colheita. Cada um nasce de uma **semente**: 6 cabeças (saco, cabaça, abóbora, pote, balde, palha),
7 chapéus, 6 trajes, 5 poses de braço, 6 bocas, 5 olhos, 10 tintas e 11 enfeites. A mesma semente dá sempre o mesmo espantalho; os dois primeiros têm
semente escolhida em `Wayside.cs`.

| O que acerta | O que acontece |
|---|---|
| Soco, flecha | Balança e volta (molas por junta: poste, tronco, braços, mãos, cabeça, chapéu) |
| Arma sem lâmina (Galho seco, Tronco pesado) | Balança e solta **2 lascas de ferrugem lunar**, uma vez a cada **2 h jogadas** por lugar; antes disso, nada, e sem aviso na tela |
| Arma com lâmina, na mão ou lançada (`WeaponDefinition.Cuts`) | Despedaça; os pedaços somem em 24 s e ficam o toco e a palha |

- Outro aparece no lugar **7 dias do jogo** depois, sempre diferente do anterior, e só quando o herói está longe ou de costas.
- O prazo da ferrugem é do lugar: derrubar o espantalho não o encurta.
- A semente, a hora da queda e o prazo da ferrugem entram no salvamento.

### Dormideira-brava, a planta carnívora (`Domain/DormideiraSites.cs`, `Dormideira*.cs`, `Dormideira.shader`)

Pedido do dono em 26/12/2026: plantas carnívoras em algumas partes, que não são inimigas, mas mordem quem chega muito perto. São 34, em 12 lugares úmidos ou
sombreados, sempre a 5 m ou mais do meio de uma estrada: quem segue o caminho nunca é mordido.

| Distância do pé da planta | O que ela faz |
|---|---|
| Longe | Cochila, de armadilha entreaberta, balançando com o vento |
| Até 3,2 m | Ergue a cabeça, abre a boca e acompanha o herói |
| Até 1,35 m | Recua de boca escancarada por 0,42 s e dá o bote: **4 de vida**, menos a armadura. Mastiga 1,9 s antes de tentar outra vez |

- As distâncias crescem com o tamanho da planta (0,92 a 1,2). Quem se afasta enquanto ela recua, ou esquiva, não é mordido. O escudo segura a mordida.
- Golpe, flecha ou defesa perfeita: ela **se encolhe por 7 s**, folha por folha, e não morde ninguém nesse tempo. Não morre, não larga nada, não tem barra de
  vida, não entra na trava de mira e não conta como inimigo. Não entra no salvamento.
- Só morde o herói. Duas nunca dão o bote no mesmo instante.
- O modelo é feito por código (`DormideiraMesh.cs`): três formas, 21 ossos (7 no pescoço, a cabeça, as duas mandíbulas, 9 folhas, 2 botões). As cores são desenhadas no
  shader em manchas de borda nítida. A animação é por molas (`Dormideira.Move`), e o som é sintetizado (`DormideiraNoise.cs`).
- Lugar novo: uma linha em `DormideiraSites.Valley`. Cada planta procura o chão livre mais perto do ponto, longe de árvore, pedra, arbusto, água, quintal e ladeira forte (`Dormideira.Crowded`). A copa baixa de uma árvore não tem colisor: confira na captura.
- Captura: `-zxdormideira`. Nas outras capturas elas não mordem (`Dormideira.Quiet`).

### Escadas de pomar (`FruitLadder.cs`, `CampCraft.Ladder.cs`)

- **Andando** (só WASD, ou só o analógico) ou agachado, a escada só segura o herói. **Correndo** (o trote, um toque no Shift, já conta, a partir de 2,9 m/s contra
  ela) ele a derruba. Goblins e outros inimigos correndo também.
- Lâmina corta as varas na altura do golpe: o que não está mais preso cai, com a madeira clara no corte, e pode ser cortado de novo. Se houver parede atrás, tomba para o lado livre.
- Arma sem lâmina faz tremer; vários golpes seguidos derrubam inteira.
- Como os objetos soltos, volta ao lugar quando o vale recarrega: **não entra no salvamento**.

### Fogo, fumaça, poços e encontros de rua

- **Fogo** (`Flame.shader`, `Fire.cginc`, `FireLook.cs`): labaredas de gás que se rasgam e sobem, com miolo claro; o mesmo material em
  lareiras, fogões, fogueiras e tochas. **Fumaça** (`Smoke.shader`): cada baforada é rasgada por ruído e iluminada pelo sol da hora.
- **Luz da fogueira no chão** (`NearLights.cs`): as seis luzes mais próximas do olho são sempre desenhadas, sem depender de para onde a câmera aponta, e as trilhas são malhas em quadrados de 56 m.
- **Poços** (`WellShaft.cs`): uma tampa escondida abaixo da borda desenha a parede de pedra descendo e escurecendo até sumir.
- **Encontro das ruas** (`RoadMap.cs`, `TrailWear.cs`, `Trail.shader`): todas as trilhas se misturam num campo só, sem emenda por cima; no cruzamento, os trilhos dão lugar às marcas das carroças que viram (ver "Relevo das estradas de terra").

Para conferir: `Exzel.exe -zxshot <pasta>\soltos.png -zxsoltos` (objetos soltos) e `Exzel.exe -zxshot <pasta>\lugares.png -zxlugares`. No roteiro de `-zxponto`, `janelas abertas|fechadas` abre ou fecha todas.

## Traje escondido

As cinco peças do **Traje da Corticeira** (cada herói acha a versão dele). Lugares aprovados pelo dono em 26/12/2026 (`Art/Corticeira/esconderijos-1.png`).
**Nada no jogo pode anunciá-las**: nem mapa, nem placa, nem missão, nem fala. A única pista são pétalas vermelhas a poucos metros de cada uma.

| Peça | Onde | cds (X, Y) | Como se chega |
|---|---|---|---|
| Cabeça | Na cabeça da Guardiã submersa do Lago Espelho | 232, -62 | Nadar até as pétalas que boiam e mergulhar: da tona não se alcança |
| Peito | No altar da Ruína das Corujas | -409, 74 | Só do anoitecer ao amanhecer; de dia ficam as pétalas |
| Luvas | Na palma da mão do lago | 317, 57 | Andar pela água rasa e escalar a mão: do pé não se alcança |
| Pernas | Na margem, sob a Ponte da Saída | 439, -281 | Descer à ravina; ao lado cresce a única **corticeira** do vale, cuja copa se vê da ponte |
| Botas | No topo da Pedra do Vigia, junto ao astrolábio | 95, 160 | Escalar pelo norte, onde a parede tem 12 m e há pétalas no pé |

- Dados em `Domain/HiddenSites.cs` (**os ids ficam nas jornadas salvas: não renomear**); peças, pétalas e árvore em `World/Region/HiddenOutfit.cs`. Cada peça
  procura a pedra de verdade (`guardia`, `altar`, `mao`) e se apoia nela. Não tem facho de luz nem som.
- A corticeira (`corticeira_0`) é uma espécie de `StylizedTreeFlora` fora do plantio: `RegionWorld.PlantTree` planta uma árvore à mão.
- Conferir: `Exzel.exe -zxshot <pasta>\e.png -zxescondido` (com os dois heróis). Testes: `HiddenSitesTests`, `HiddenOutfitTests`.

## Moradores

| Onde | Quem | Pedido | Comércio |
|---|---|---|---|
| Pouso da Lua Mansa | Matinta | Caldo da lua mansa: 3 gotas de geleca e 2 ouriços de castanha | Gole do caldeirão, 18 (4 efeitos, nunca cura) |
| | Pai Justino | Lenha da noite: 5 lenhas | De graça: um conselho por conversa e descanso junto ao fogo |
| | Carmem | Penas para o leque: 4 penas de flamirubu | Compra; paga 25% a mais por minério e parte de bicho |
| | Jorge | Ferro que lembra: 2 lascas de ferrugem lunar e 3 lenhas (dá as luvas do Traje do campo) | Conserta armas; flechas mais baratas em feixe |
| | Cosme | A cesta do Cosme: 3 laranjas e 3 peras (dá 1 guizo) | De graça: uma fruta por dia |
| | Rosalino (boiadeiro) | — | — |
| | Chiquinha (trançadeira) | — | — muda o cabelo do herói, de graça |
| Vila dos Pomareiros | Dona Zefa | Doce de tacho: 5 peras douradas e 3 lenhas | Compra; cama 12 |
| | Vó Jurema | Fogo no morro: tocar o sino caído nos Sete Sinos | Cama 8 |
| | Tico | Os 5 guizos escondidos na vila | — |
| | Seu Hideo | Ponta de pinha: 4 pinhas de araucária | Compra; flechas |
| | Tião, Cida, Seu Inácio, Rosa | — | — |
| Ponte Central | Damião | Geleca no copo: 4 gotas de geleca | Compra; flechas; cama 12 |
| | Nonato | — | — |
| Taberna do Passo | Bento | Estrada limpa: 5 goblins (dá as botas do Traje do campo) | Compra; luvas, botas e flechas; cama 12 |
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
- **O acampamento inicial** (pedido do dono: cinco pessoas com funções). `Domain/Regions/Encampment.cs` diz onde fica cada peça e
  cada posto; `Wayside.Encampment.cs` monta; `CampCraft.Encampment.cs`, `.Forge.cs` e `.Wagon.cs` constroem a tenda, a forja e a
  carroça. A tenda e a forja são abrigos de verdade: seguram a chuva e têm luz própria. **Quem mudar uma peça de lugar** deve rodar
  `EveryPathCanBeWalked` (a estrada passa ao lado) e `EveryChangeOfTheDayCanBeWalked`.
- **O que cada um tem nas mãos** (`VillagerActor.Hands.cs`): cachimbo, leque, martelo e ferro em brasa, pirulito e concha. O braço é
  calculado a cada quadro para a mão chegar à peça; `<corpo>_mao.json` guarda por onde passa o cabo, onde fica a boca e a altura das
  costas. Na conversa o trabalho para, sem largar a peça. O martelo solta faíscas e toca a bigorna no instante da batida.
- **Corpos**: 17 modelos do Meshy (`Tools/Moradores`), repetidos com a roupa tingida; 3 níveis de detalhe. A mais de 132 m
  ninguém é animado nem desenhado.
- **Face dos cinco do Pouso da Lua Mansa** (Matinta, Justino, Carmem, Jorge, Cosme): redesenhada no Blender a partir da arte de criação
  (`Art/Meshy/moradores/<nome>.png`), porque a que veio do Meshy, em lascas e torta, o dono rejeitou duas vezes: ele quer **rosto suave, de traço
  fluido, fiel ao personagem**. `Tools/Moradores/mor_face.py` faz a malha e a prende ao osso da cabeça; `feicoes/<nome>.py` esculpe e pinta cada
  pessoa (nariz, olhos, lábios, rugas, barba), com as ferramentas de `feicoes/base.py`; `reparos/<nome>.py` conserta o corpo (mangas, saias, mãos,
  colar). A textura desses cinco tem 4096 × 2048: a metade esquerda é a antiga, a direita é só a face; o tamanho máximo na Unity fica em 4096.
  - **Bancada sem o jogo**: `bash Tools/Moradores/retrato/retrato.sh justino volta expressao perto` monta a pessoa e a fotografa com a luz do
    jogo (`morador.osl` copia o olho e a boca de `Villager.shader`: quem mudar um muda o outro).
  - De frente o volume vem da pintura (a luz do rosto é a de um ovo liso); de perfil vem da malha. Julgue sempre os dois, falando e parado.
  - No `bico` só os lábios andam: puxar a barba junto abre um buraco de cantos vivos. No `fala` a boca abre para baixo, com uma tira fina de dentes.
  - **O Jorge do jogo tem o corpo da Meshy e a cabeça no traço da arte do dono** (versão definitiva, aprovada por ele em 26/12/2026; não mudar sem pedido; `Art/Referencias/jorge-rosto-2026-12-26.png`): `Tools/Moradores/jorge_traco.py`, chamado por
    `mor_corpo.py`. A pele é uma superfície só, medida na cabeça da Meshy e igual dos dois lados; orelhas, cachos e o cacho da testa são esculpidos. Corpo, armadura e proporções não mudam.
    Pintura: a metade direita da textura (4096 x 2048) é só da cabeça. A frente fica plana nela, a 8 texels por milímetro, sem sombra nem brilho de luz; as mechas do cabelo são as da arte,
    desdobradas em volta da cabeça (`uv_mecha`).
    Luz: a sombra marrom e o dourado são recortes tirados da arte (`jorge_luz.png`, distância até a borda). `Villager.shader` (`CutLight`) os vira para o lado contrário ao da luz e os encolhe quando
    ela vem de frente; quem os liga é `VillagerActor.UpdatePortraitLight`, para todo corpo que tenha `<corpo>_luz`. O olho é o do shader e acompanha o herói.
    Refazer: `MOR_SAIDA=<base>` com `mor_corpo.py -- jorge`, copiar os `jorge*` para o jogo, e depois `noite/jorge_noite.py -- <base> <saida>`.
    Guardados: o da Meshy sem retoque em `Art/Reserva/jorge_meshy_2026-12-26` e o refeito antes dele em `Art/Reserva/jorge_refinado_2026-12-26` (`feicoes/jorge.py` e `reparos/jorge.py` são desse).
  - Para conferir no executável, acrescente `-zxatores -zxquem jorge -zxparte perfil` à captura. A folha `-estudo-jorge.jpg`
    mostra frente, 42° e 75° com fundo neutro. A folha `-perfil-jorge.jpg` mostra 0°, 30°, 45°, 60°, 90°, 180°, de cima e
    de baixo. A folha `-luz-jorge.jpg` compara dia e noite com luz frontal, lateral e contraluz. A folha `-palpebras-jorge.jpg`
    mostra cada olho fechado separadamente e os dois semicerrados. Confira também `-zxparte olhos,fala` em movimento.
  - Em repouso o rosto não para (`VillagerFace.Idle`): a sobrancelha sobe com o olhar, uma um pouco mais que a outra, a testa se junta e solta, a pálpebra pesa.
  - Rosto grave (o do Jorge, `VillagerFace.Grave`): vogal aberta não levanta o canto da boca, ou ele sorri no meio de um aviso; simpatia passageira vai só em parte. À noite a pele dos cinco
    guarda o tom quente (`Villager.shader`, `night * skin`): o azul do céu a deixava cinza.
  - Pescoço do Jorge com a roupa da noite: a gola é baixa e aberta, e o mesmo pescoço parecia comprido (queixa do dono). A cabeça desce 28 mm (`VillagerActor.Posture`, `_settled`) e a
    passagem de peso do pescoço para a cabeça leva uns 9 cm (`jorge_noite.py`, `desce`); com 2,5 cm a pele dobrava num risco.
  - Refazer: `sh Tools/Moradores/tudo.sh <nomes>`; conferir: `-zxmoradores -zxparte rostos,retratos,expressoes,gestos -zxquem matinta,justino,carmem,jorge,cosme`.
- **Corpo e atuação dos cinco do Pouso da Lua Mansa.** Só eles têm `VillagerJoints` (tronco em três partes, clavícula, giro do antebraço,
  cabelo, saia, chapéu e panos que chegam depois). `mor_esqueleto.py` põe os ossos `zx_*` e corrige os pesos do Meshy; `mor_traje.py` conserta
  malha e pintura (golas, forros, nuca, cabelo, normais na emenda do rosto). No jogo: `VillagerActor.Life.cs` é o trabalho de cada um (o cachimbo,
  a colher, o leque, o martelo, o pirulito), `.Steps.cs` os passos (pé plantado, partida, virada, chegada), `.Seats.cs` sentar, levantar e deitar,
  `.Stow.cs` guardar e buscar a peça e o chapéu na cama. Lições que custaram caro:
  - Cotovelo parado com a mão andando quer dizer **alvo fora do alcance do braço**; aproxime o alvo, não mexa no cotovelo.
  - Peso errado de cabelo, barba ou queixo só aparece com a cabeça virada: abra a folha `olhos` do `-zxatores`.
  - Emenda da face com a cabeça: as duas malhas precisam da **mesma normal**, ou surge uma faixa na testa.
  - Colcha, lençol e cama vazia usam a mesma fase de dobra (`Hung` com o z da cama), ou um pano fura o outro.
  - Fumaça pequena usa `FireLook.Whiff`: a fumaça comum some a menos de 2 m da câmera, de propósito.
  - `Villager.shader` separa pele de pano pela cor. Algodão creme é quente como pele: se ele cair no limite, a sombra sai em quadradinhos.
  - Pano preso no ombro (`VillagerJoints.Bulge`): quando o peito se inclina, a barra do ombro avança junto, senão a ponta fica no ar como tábua.
  - Nada no corpo muda de velocidade em um quadro: pesos e fases terminam com `SmoothDamp`, e `Heave` segura a altura do quadril. O medidor
    acusa isso em `tranco do corpo`.
  - A espada do Jorge guarda distância da perna que vai para trás (`Yield`); o medidor acusa em `perna x espada`.
  - Peça que vai à boca se ancora **na linha dos lábios** (`Lips`), nunca pela ponta que fica dentro: como ela sobe para dentro, a ponta certa punha a
    piteira 6 mm abaixo da linha, no queixo. Lábios em volta de um cabo são uma forma própria (`piteira`), não o bico.
  - O polegar só encosta num cabo se balançar, dobrar **e** rolar na raiz (`VillagerJoints.Oppose`).
  - A mão que troca o repouso por um trabalho passa de um alvo ao outro (`Pass`); sem isso ela salta num quadro só. O punho tem limite (`Spare`).
  - Saia e abas: `VillagerJoints.Past` tira coxa, canela e bota de baixo do pano. Pano novo leva ossos `saia`.
  - A espada do Jorge tem duas âncoras: a tira de cima vai com o peito, a de baixo com o quadril.
  - Saia rodada é um **anel**: cada osso segue os vizinhos e a perna empurra também o vão entre dois (`Ring` e `Between`); solta, a saia dobra sobre si e abre fenda.
  - Pano com mola amortece em relação ao **corpo**, não ao ar: do outro jeito ele fica para trás no andar. Pano sobre a camisa se apoia nos pontos `apoios` da ficha.
  - Mão pousada no corpo (a da Carmem na cintura) se acerta por um **corte da malha** na altura da mão; a olho ela entra na roupa.
  - Alvo de pinça (aba do chapéu) fica na **borda medida** da peça, com o polegar por baixo.
  - Encurtar o braço ou afastar o corpo do trabalho exige rever o alcance: a coluna `folga` da captura diz a distância entre mão e peça.
  - Camisa branca sob sol rasante se manchava com a própria sombra: `Villager.shader` tem um `ShadowCaster` que emagrece o corpo 1,2 cm só para a luz.
  - Peça que salta para a mão ao ser pega está **fora do alcance**: aproxime o apoio ou pegue mais perto da ponta (`Lower`); a mão desliza depois. A peça
    só se move com a mão nela, e a coluna `aro` da captura mede o cabo da colher contra o ferro do caldeirão.
  - A saia se apoia na **panturrilha medida** (`panturrilhas` na ficha), não no osso: na Carmem ela sai 19 cm atrás dele.
  - Cacho que desce no peito segue o tronco do ombro para baixo; preso só à cabeça, entra no ombro quando ela vira.
  - Triângulo com um pé dentro e outro fora da camada `rosto` faz o MSAA pintar cílio na bochecha: são os pontinhos pretos soltos na pele.
  - Peça pequena feita em `CampCraft` escolhe o material pelo **alfa** da cor (0,25 é ferro fundido, 0,3 é liso): a língua do Cosme saía com grão de ferro.
  - O extremo de uma junta pode estar no meio do caminho e não na pose final: olhe o quadro que o medidor cita antes de mexer na pose.
  - Pele escura tem pouco azul: em `Villager.shader`, o limite que separa pele de roupa (`blueish`) acompanha o quanto a pele é clara. Com um só limite, a
    lanterna pintava manchas laranja no pescoço do Justino. Roupa entra na sombra antes de o sol só raspar nela, ou o mapa de sombras aparece em quadradinhos.
  - Pano posto no ombro acompanha pouco o braço (40%, em `Swing`): preso de todo, sai no ar atrás das costas quando o braço vai à frente.
  - Peça grande de ferro ou madeira precisa de `Hard` até a ponta: o chifre da bigorna não tinha, e o caminho passava por dentro dele.
  - As normais das formas do rosto não se importam (`importBlendShapeNormals = None`); mudar essa regra não reimporta quem já está no projeto.
  - Quem dorme tira o chapéu (`Stow`), pendurado na cabeceira; o corpo para a `Half + 0,33` m do meio da cama, ou o pé sobe no estrado.
  - **Sentado, o tronco não vem do clipe.** Os clipes sentados, feitos em outro corpo, rolavam a bacia 23° para trás, curvavam a coluna e derrubavam a
    clavícula 27° a 41°: corcunda, sem ombros e de pescoço comprido. `VillagerActor.Posture.cs` devolve bacia, coluna, pescoço e cabeça à postura do
    modelo, não deixa a clavícula cair abaixo da linha esculpida em nenhuma pose (`Square`, com os graus de cada pessoa em `Shouldered`; a mão que desce não puxa o ombro) e inclina quem trabalha **pelo quadril** (`Hinge`), nunca pelas costas.
  - Quem volta a ser visto acerta a altura do corpo na hora (`_regained`): sem isso, um morador sentado aparecia afundado na cadeira por alguns segundos.
  - A mão apoiada na bengala vem de cima, com o antebraço quase na linha dela (`Lean`): bengala longe do corpo dobra o punho além de 44° e ele parece quebrado.
  - Deitado e sentado têm contas separadas (`Sitting` e `Life`): o que uma inclina, a outra inclina igual, senão o tronco dá um tranco na passagem.
  - Mudou osso no FBX de um morador? O `.fbx.meta` guarda as posições antigas em `humanDescription`: esvazie `human` e `skeleton` para o Unity refazer o avatar.
- **O fim da noite de Jorge e Cosme** (pedido do dono). Jorge, das 20h30 às 23h, fica sentado na cama de roupa simples, pensativo, com a armadura e a espada
  guardadas. Cosme, das 20h às 22h, fica em cima da cama de pijama, sem boné, de pernas cruzadas. Os dois se trocam atrás de uma cortina
  (`DressingCorner`, no `Nook` da ficha em `Domain/Villagers.cs`) e se vestem de novo ao acordar. `VillagerActor.Night.cs` troca a malha por `<nome>_noite`
  (mesmos ossos, religados pelo nome) e mostra a peça guardada, que vem no mesmo arquivo. A roupa se modela em `Tools/Moradores/noite/`.
  Para cruzar as pernas (`Tailor`) ele sobe um pé dobrado, recolhe o outro por trás e só então deita a perna da frente, com as mãos apoiadas na cama:
  dobradas juntas, uma atravessava a outra. O corpo só recua quando o segundo pé já subiu, senão o pé corta a beirada do colchão. O pijama tem a gola
  baixa: de noite o pescoço dele desce 1,6 cm (`_nestled`), ou parece comprido.
  A argola do Cosme fica sobre a única saída da tenda: sem uso, sobe pelas cordas e encosta na lona (`Haul`); baixa, o Justino a atravessava com a cabeça.
  A conta dessas pernas é própria (`Fold`): o joelho dá a volta por cima da linha entre o quadril e o pé, e `Settle` repõe a perna com o joelho onde `Tailor` o deixou (`keeps`), senão ele salta para trás.
  O pé não corta a manta: `Sunk` diz quanto calcanhar, bola e ponta estão abaixo do colchão e `Beside` quanto o tornozelo precisa se afastar da lateral. As duas entram aos poucos (`Rise(w, 0, …)`); ligadas de uma vez, a perna dá um tranco de 14 cm no primeiro quadro.
  A coberta desliza sobre a própria superfície em que vai ficar (`CampCraft.DrawQuilt`), do pé da cama ao peito, e por isso passa por cima de pés e joelhos; ao acordar ela volta pelo mesmo caminho e fica na cama dela (`_covered`), porque `At` já é o próximo posto.
  A cortina da troca de roupa recebe ombros, cotovelos e mãos (`Limbs`) e cede onde eles encostam.
  Pesos lidos de arquivo são normalizados: uma soma de 0,9999 vezes a posição no mapa põe o ponto a 5 cm do lugar (era o pano do Justino solto nas costas).
- **Rosto vivo** (pedido do dono: ninguém fica com a mesma cara nem de boca aberta). `Tools/Moradores/mor_rosto_vivo.py` refaz
  os olhos na textura, fecha a boca de quem a tinha pintada aberta (Cida, Seu Hideo, Tico), corta a malha na linha dos lábios
  e cria sete formas: `fala`, `sorriso`, `triste`, `bico`, `testaE`, `testaD`, `franze`. As medidas de cada corpo vão para
  `<corpo>_rosto.json`. `serene` desfaz o franzido com que um modelo nasceu (hoje ninguém usa). Íris, pálpebras, cílios, dentes e língua são desenhados pelo shader `Zeldexile/Villager`, para o olhar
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
  `proporcao/<nome>.py`, quando existe, muda as medidas do corpo (o Justino ganhou ombros, pescoço proporcional e mãos novas ali); `poses/poses.sh` o
  fotografa em poses de prova, fora do jogo. O corpo de noite sai do de dia: refez o Jorge ou o Cosme, refaça também a roupa de `noite/`.
  A barra da camisa do Jorge foi ajustada nas poses do próprio jogo (`noite/jorge_jogo.json`: reto, curvo, reclinando): sentado, ela segue as
  coxas. A textura de noite precisa sair **com canal alfa** (é a máscara de pálpebra e cílio); em RGB os olhos não fecham direito.
- **Jornada aberta à noite**: os moradores vão para a cama antes de os caminhos ficarem prontos (cerca de 1 s). Até lá, o lado da cama sai do chão e das
  paredes, e é conferido de novo quando há caminhos (`VillagerActor.Resettle`). Mudar a hora com o jogo rodando não passa por aí: para provar uma
  mudança em cama, carregue uma jornada nessa hora (`-zxsalvar -zxparte guardar`, troque `totalHours` e o lugar do herói em `<nome>-jornada`, `-zxparte voltar`).
- **Cortina da tenda da Matinta** (pedido do dono: pano de verdade na entrada, que se mexe quando se entra). `HungCloth.cs` é a conta de uma folha: 12 × 20 células em
  passos de 1/300 s, fio que não estica, peso, ar, e as cápsulas de cada parte do corpo (tronco, cabeça, braços, mãos, pernas, o que vai nas costas e a arma).
  `DoorCurtain.cs` pendura duas folhas em argolas no varão, desenha as pregas (mais fundas quanto mais o pano está recolhido), as borlas e o som, e abre a folha para o lado do
  poste de quem passa: herói, morador ou bicho. Uma folha encosta na outra sem atravessar (`HungCloth.Part`). A lua e as estrelas são bordadas no `Camp.shader` (`_Sewn`).
  Enquanto a câmera olha o herói pelo vão, a cortina fica aberta, para não tapá-lo; quando ele se afasta da porta, a câmera entra atrás dele (`DoorCurtain.Leash`, usado
  em `ThirdPersonCamera`) e o pano fecha. Longe de 20 m ela para. Conferir com `-zxcortina`; a física sozinha, com `HungClothTests`.Custo
  (25/12/2026, 1600 × 900, uma janela, três medidas alternadas com o executável anterior): 0,7 a 0,8 ms por quadro junto da tenda e 0,4 ms à distância.
  Limite conhecido: a 7 m/s raspando um poste, o pano escorrega pelo corpo por um ou dois quadros.
- **Custo do acampamento inicial** (24/12/2026, 1600 × 900, máquina livre, três medidas alternadas): 8,1 ms por quadro de dia e 7,6 ms à
  noite, com os cinco à vista; o campo vazio ao lado custa 4,7 e 3,6 ms.
- **Custo** medido na praça às 13h: entre 0,7 e 1,6 ms por quadro; o rosto vivo não mudou a conta (1,5 ms contra 1,6 ms do rosto antigo, na mesma hora).

Para conferir: `Exzel.exe -zxshot <pasta>\m.png -zxmoradores`; só os rostos, com `-zxparte rostos,expressoes`; a câmera da
conversa, com `-zxparte retratos`; o trabalho das mãos, com `-zxparte gestos`; só algumas pessoas, com `-zxquem matinta,jorge` (também `retratos-tarde`, `retratos-noite` e `retratos-costas`, com o herói atrás da cadeira).

## Bordas e expansão

![Borda leste](media/vale-borda.jpg)

Ao sul, desde 30/12/2026, o vale continua na [Mata da Juçara](Regiao-Mata-da-Jucara.md), pela **Estrada da Tropa** (que sai do circuito
principal junto do acampamento) e por uma grota de mata fechada sem placa. Nas bordas sem vizinho, muros invisíveis altos seguram o jogador,
uma mensagem avisa que o caminho continua depois, e quem cair para fora do mundo volta à entrada. Em volta,
um anel de **cenário distante** (não caminhável, fora das regiões) continua as bordas e sobe em colinas e serras; ele se abre sozinho onde
há uma região vizinha.

Conexões preparadas para o futuro (alturas medidas no terreno construído):

| Conexão | Borda | Posição (U, V) | Altura sobre o lago | Y no mundo | Largura | Terreno / vegetação | Restrições |
|---|---|---|---:|---:|---:|---|---|
| Passo do Norte | Norte | 408, 1000 | 59,9 m | 79,9 | 2,6 m | sela entre colinas, encosta suave; bosque ralo e campo alto; trilha de terra e pedras | manter a sela abaixo de 80 m e continuar a trilha para o norte |
| Trilha do Oeste | Oeste | 0, 634 | 26,3 m | 46,3 | 2,4 m | planalto ondulado; bosque denso; trilha de terra com raízes | bosque deve continuar com a mesma densidade por 60 m |
| Rio da Saída | Leste | 1000, 176 | -3,4 m | 16,6 | 8,0 m | ravina baixa; juncos e bosque ralo; leito de seixos e calcário; água: rio de 8 m, superfície 3,4 m abaixo do lago na borda, descendo | o vizinho deve continuar descendo o leito, sem represas |
| Trilha da Costa Leste | Leste | 1000, 630 | 32,9 m | 52,9 | 2,8 m | encosta média sobre o lago; bosque ralo e rochas; trilha de terra | a colina leste continua e a trilha segue em patamar |

### Como acrescentar uma região

A Mata da Juçara é o exemplo. O passo a passo está na ficha
[terreno, água e vegetação](Padroes/terreno-agua-e-vegetacao.md#região-nova). O que segue é o plano antigo para o norte, que ainda
vale para os dados e para a costura: por enquanto o código só junta uma região **ao sul** da anfitriã.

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

## Desfoque da distância

O fundo do vale sai levemente fora de foco (`World/Atmosphere/FarBlur.cs`, `FarBlur.shader`; pedido do dono em 26/12/2026). Começa a 90 m da câmera e fica
inteiro a 450 m, com raio de 2,4 pixels numa tela de 1080 linhas (cresce junto com a resolução). Para mudar a força, `Radius`; para mudar onde começa e termina, `From` e `To`.
O que está perto nunca amolece, o céu só amolece onde encosta no relevo e debaixo d'água o efeito se desliga. Partículas (chuva, fumaça, rastro da espada) não têm profundidade: diante de
um fundo distante amolecem com ele. O capim também não entra na textura de profundidade e por isso `Grass.shader` escreve alfa 64, que o desfoque lê como "perto" (acima de 6): não troque esse valor.
A folhagem não escreve alfa, e por isso `FarBlur` o limpa no começo de cada quadro; sem isso as árvores distantes ficavam nítidas.
Custo a 1920 x 1080 e em 4K: dentro do ruído da medida. A cintilação (`-zxestavel`) ficou igual.

## Desempenho (medido no build Windows)

**26/12/2026, FHD, 2K e 4K:** i9-13900K, RTX 4070 Ti, Direct3D 11, qualidade Máxima, sem limite de quadros, uma janela só. Milissegundos por quadro, antes → depois:

| Lugar | 1920×1080 | 2560×1440 | 3840×2160 |
|---|---:|---:|---:|
| acampamento, dia | 11,2 → 5,3 | 11,4 → 5,4 | 13,8 → 7,9 |
| vale | 9,9 → 3,4 | 10,0 → 4,0 | 9,9 → 6,8 |
| pomar | 10,0 → 3,6 | 10,1 → 4,2 | 9,9 → 6,9 |
| bosque | 10,8 → 4,4 | 10,8 → 5,2 | 10,9 → 8,4 |
| mirante | 10,8 → 4,1 | 10,5 → 4,2 | 10,5 → 6,5 |
| acampamento, noite | 9,6 → 5,1 | 10,6 → 5,8 | 14,1 → 9,1 |
| margem, tarde | 9,9 → 3,0 | 9,9 → 3,4 | 9,8 → 5,9 |
| acampamento, chuva | 11,2 → 5,1 | 11,5 → 5,1 | 14,0 → 7,8 |

O que pesava: os corpos eram deformados pelo processador e reenviados à placa a cada quadro (agora a placa faz isso), e os 21 moradores refaziam juntas e roupas o tempo todo,
mesmo longe ou atrás da câmera (agora quem ninguém vê fica parado, e de longe a pose se refaz menos vezes: `VillageLife`, `VillagerActor.KeepPace`). Em FHD o MSAA subiu de 4x para 8x.
A cintilação (`-zxestavel`) ficou igual ou menor nos 16 casos.

**Tela e qualidade:** página Vídeo do menu e aba Vídeo da bolsa (`UI/DisplaySettings.cs`): tela, resolução, qualidade e limite de quadros.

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

**Shaders** — `Resources/Shaders/`: `AncientTree`, `Foliage`, `FoliageOutline`, `Foliage.cginc`, `Stream`, `SoftParticle`.
Materiais salvos (variantes de instancing no build): `Resources/Materials/ArvoreAncia`, `Folhagem`, `FolhagemContorno`, `Riacho`.

**Árvores** — geradas em código por `Scripts/Runtime/World/Region/StylizedTree*.cs` (copa, madeira, conífera), com
ramos de folhas miúdas, miolo e casca pintados por `Tools/Arvores/pintar_texturas.py` (`Resources/Textures`):
árvores de copa (`arvore_copa_0..2`), laranjeiras e pereiras (`laranjeira_0..3`, `pereira_0..3`, com as frutas na
copa) e pinheiros (`cipreste_0..1`), cada uma em cinco níveis com a mesma
forma: `_perto` (segunda camada de ramos pequenos), normal, `_meio` (menos ramos, maiores; também faz a sombra), `_lod` (casco único, sem textura) e `_longe`.
Árvore Anciã (`AncientTree.cs`): modelo do dono (Meshy, `Art/ArvoreAncia/umbrella_crown_tree.glb`), com 59 m de altura e
copa de 81 por 69 m. Tudo sai desse arquivo por `bash Tools/Ancia/refaz.sh`: os 7,5 milhões de triângulos viram madeira
(64, 18, 5 e 3 mil) e copa (344, 97, 42 e 18 mil) em `Models/Nature/ancia.bytes`, com a casca em `ancia_casca.png` (cor; no
alfa, a sombra das fendas) e `ancia_relevo.png`. As folhas são malha pintada por ponto, sem textura recortada; por
dentro delas, um miolo escuro tapa as frestas. Os dez frutos soltos no ar do original ficaram de fora. A troca de nível é a 95, 300 e
700 m, e ela nunca some. O shader é o `AncientTree` (mesma luz em faixas, sombra e vento das outras árvores) e o
material salvo, `ArvoreAncia`. As raízes acompanham o relevo, a madeira de perto é o colisor e o vão entre duas raízes
fica virado para o fim da trilha `acesso_arvore_ancia`. Medidas em `Tools/Ancia/an_medida.py`. O tronco não tem rosto (decisão do dono, 29/12/2026).
O chão que as raízes rompem (`AncientTree.BreakGround`, 29/12/2026) sai de `Tools/Ancia/an_solo.py`, que acha onde a madeira
corta o solo e modela em volta com a física da terra (regra do dono: **nada de blocos nem rachadura de concreto**): lombo macio
empurrado pela raiz, grãos escorridos, grama que sobe e se desfia (no shader), sulcos rasos, raízes finas, pedras e tufos (`Models/Nature/ancia_solo.bytes`, três níveis, trocas a 40 e 85 m, some a
230 m), mais samambaias e cogumelos. É pintado com o mesmo pincel do terreno (`AncientTree` com `ZX_SOIL`) e tem colisor
próprio, `arvore_ancia_solo`. O fim da trilha fica livre. **Mudou a madeira, refaça o solo.**
**Ninguém escala a Árvore Anciã nem fica em pé nela** (pedido do dono, 29/12/2026): tronco, galhos e raízes levam `NoHolds` e `Slippery`. Quem cai ou pula em cima escorrega até o solo, sem se
machucar no escorregão. A ponta da raiz até 0,2 m do chão ainda se pisa; dali para cima, a pé, ela é parede. Três buracos fechados entre raízes têm tampa invisível e inclinada (`AncientTree.Hollows`), porque
sem escalar ninguém sairia deles. Testes: `AncientTreeFlowTests` e `SlideModelTests`; captura `-zxancia`.
Frutos (`StylizedTreeFruit.cs`): entre folhas próprias, com cabo e cálice; a pele (poros, sardas, maturação) é pintada em
`ZxFruitSkin`. De longe viram oito faces, um terço deles.
Até 150 m o nível é escolhido árvore por árvore, não por célula. Ramos vistos de perfil somem no shader.
Não há recorte do cenário em volta do herói: copas, troncos e toldo o encobrem. Os arbustos não se abrem: os galhos
vergam na direção do corpo e voltam balançando, como molas amortecidas (`FoliageRustle` calcula, `ZxFoliageYield` dobra),
tremem, soltam folhas e fazem som; captura com `-zxshot arquivo.png -zxarbusto`.
Conferência: `-zxshot pasta/a.png -zxarvores` fotografa todas as espécies, os níveis e o vale de dia, à tarde e à noite; `-zxparte flora` salva só as 20 espécies
novas (`<nome>-flora-<grupo>`, `-flora-niveis-<modelo>`, `-flora-troca45|150-<modelo>`, closes e tarde) e a tabela `ZXARVORES` de triângulos e altura. Os `.fbx` dessas árvores continuam na pasta,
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
