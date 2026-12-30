# Terreno, água e vegetação: padrão de implementação

Leia antes de mexer em relevo, estrada, ponte, rio, lago, árvore, pedra, capim, plantio ou de criar uma região.

## Regras
1. Mude o vale pelos dados: relevo, água, trilhas, pontes, áreas e marcos vivem em `Resources/World/Regions/vale_inicial.json`, lido como `RegionData`.
2. Mantenha as contas do terreno em `Domain/Regions`, sem Unity: o mapa e a caverna usam o mesmo código fora do jogo.
3. Sorteie só com `RegionMath.Hash01`, `RegionMath.HashString` e `RegionMath.Fbm` a partir da semente da região, somando uma constante própria por uso; toda execução dá o mesmo vale.
4. Não mude `ScatterLayer.Id` nem `ScatterLayer.Spacing` de camada que existe: o id de cada planta (região, camada e célula) sai deles, e a jornada salva guarda as frutas por esse id.
5. Camada nova de plantio entra **no fim do seu grupo** em `ScatterCatalog.Default`, e `Outcrop` continua a última: quem vem antes ocupa o lugar primeiro, e entrar no meio move o que já existe.
6. Trilha nova entra **no fim** de `paths`: onde duas se encontram, vale a altura da que vem antes na lista.
7. Pergunte a altura a `HeightField.Height`, que é onde se pisa; `HeightField.Bare` só para quem trabalha com os triângulos do terreno.
8. Nada muda `HeightField` entre `PathRibbonBuilder.Begin` e `PathRibbonBuilder.Build`: as estradas são calculadas em outra thread nesse intervalo.
9. Desenhe planta e pedra por `InstancedNature`, nunca com um `GameObject` por planta.
10. Dê colisor só ao que é sólido e grande: tronco, rocha, tronco caído, toco, ponte. Arbusto, flor, galho e capim não têm.
11. Reserve o chão de todo lugar novo em `Scatterer.ReservesOf` (os `*Sites` já entram) e em `Landforms`, ou planta e penedo nascem em cima.
12. Refaça o que depende do relevo depois de mudá-lo (tabela abaixo): mapa e caverna não se atualizam sozinhos.

## Como funciona

### Medidas
- Região de 1000 × 1000 m, `cellSize` 2,5 m (401 × 401 amostras), setores de 200 m (`WorldGrid`, ids como "s2_3"), semente 7177.
- `U` cresce para leste e `V` para norte; `H` é a altura em metros acima do lago, que fica em Y 20 no mundo (`lakeLevel`).

### Do JSON à tela
1. `RegionLibrary.LoadAtlas` lê todos os JSON da pasta; `WorldAtlas` recusa regiões sobrepostas.
2. `RegionTerrain.Sample(u, v)` devolve um `TerrainSample`: altura, água, praia, rocha, tipo de mata, distância de trilha, riacho e lago.
3. `HeightField` guarda a grade. `RegionTerrainBuilder.SeatBridges` abaixa o chão sob as pontes e `CaveWorld.Open` recorta as bocas (`HeightField.Cut`, `HeightField.Keep`).
4. `RegionTerrainBuilder.Build` faz uma malha com colisor por setor; a cor do vértice vem de `NaturePalette.Ground`.
5. `PathRibbonBuilder`, `RegionWaterBuilder`, `BridgeBuilder` e o plantio (`Scatterer`) vêm em seguida, em `RegionWorld.Awake`.
6. `RegionTerrainBuilder.ShadeContacts` escurece o pé de tudo e `StreamedGrass` cresce em volta da câmera.

### Relevo
A ordem dentro de `RegionTerrain` importa, porque cada passo cede ao seguinte: base e colinas em terraços → `Landforms.Shape` (cristas, grotas, penedos) → platôs → `CampGround` (paredão dos acampamentos de goblin) → `GroundPad` (piso de casa e pátio) → lago → riachos → trilhas → borda do vizinho → pisos de novo.
- `hills`: morro arredondado, somam-se. `plateaus`: mesa de topo plano com penhasco. `landforms`: linha de rocha (`crista`) ou vala (`grota`).
- `Landforms.Open` solta o relevo aos poucos entre 6,5 e 17 m da trilha, 12 e 24 m do riacho, 16 e 40 m da margem. Casas, `ValleySites`, bandos, segredos e a caverna são protegidos na criação do `Landforms`.
- `pois` também mexem no relevo: os terraços se alisam em volta deles. `landmarks` são só nome no mapa e nas placas.

### Estradas
- `kind`: `principal` (4 m), `secundaria` (2,4 a 2,8 m) ou `acesso` (1,7 a 2,2 m). `maxGrade` é a subida máxima por metro: de 0,17 a 0,24 nas de hoje.
- `RoadProfile` escolhe o desenho: a principal tem trilhos fundos de carroça, a secundária trilhos de roça, e o acesso ou `footOnly` só marca de pé.
- O terreno nivela a trilha; a terra batida é uma camada por cima (`RoadGround`), que `HeightField.Laid` soma a `Height`. Por isso `Height` e `Bare` diferem na estrada.
- Encontros (`RoadJunction`) são achados sozinhos e ganham marcas cruzadas (`RoadTangle`). Mais em [Relevo das estradas de terra](../Regiao-Vale-Inicial.md#relevo-das-estradas-de-terra-roadprofilecs).

### Água
- Lago: contorno `shore`, prateleira rasa (`shelfWidth`, `shelfDepth`), degrau (`ledgeDepth`), fundo (`floorDepth`) e formas de `bed` (`fossa`, `canal`, `monte`). `zones` dá o tipo da margem: `praia`, `rochosa`, `arborizada`, `juncos`.
- Riacho: pontos da nascente à foz, com `width`, `depth` e `fall` (cachoeira daquela altura). A superfície nunca sobe rio abaixo.
- `RegionWaterBuilder` faz a superfície do lago (grade de 3 m), a fita de cada riacho e o `WaterVolume` em que se nada. `Waterfalls` faz o véu das quedas a partir de 0,85 m.
- Debaixo d'água: `LakeSites` (ruínas e pedras do fundo), `LakeBed`, `WaterPlants`, `LakeLife`. Mais em [O Lago Espelho por dentro](../Regiao-Vale-Inicial.md#o-lago-espelho-por-dentro).
- **Mar** (`lake.sea`): `RegionWaterBuilder.BuildSea` usa `SeaSurface` (malha de 1,25 m perto da areia, 5 m ao largo). Na borda da região a onda é zero e a superfície fica exatamente em `lakeLevel`, para emendar com `SeaHorizon`, que usa o mesmo `SeaMaterial()`.
- As ondas existem duas vezes: `SeaWaves.cs` (nado) e `Sea.cginc` (desenho). Mudou uma, mude a outra e rode `SeaWavesTests`.
- No mar, `WaterVolume.HeightAt` soma a onda, `LakeGarden` não planta e `LakeBed.SowSea` põe pedras e capim-marinho (menos de 20.000 peças).
- Fora da região, `SeaHorizon` continua o mar, o fundo opaco e o pé da serra; `FarScenery.Coastland` leva a serra até o mar. A fileira da divisa se entrelaça com o anel: não a corte reta.
- O limite do mar é `SeaDrift` (força) e `SeaCurrent` (empurrão por `AddImpulse`); a parede invisível fica atrás.

### Praia de mar
- `TerrainSample.Sand` e `Restinga` (0 fora do mar) mandam em tudo. `NaturePalette.Ground` grava a areia em alfa negativo e `ZxSand` (`Meadow.cginc`) a pinta.
- Planta da praia: camada em `ScatterCatalog.Coast()`, malha em `CoastLitter` ou `StylizedTree.Coastal`, distâncias em `RegionWorld.Kind`.
- O que a maré deixa vai em `TideLine`, pela altura exata, nunca pelo `Scatter`.
- Árvore de mata que não pode ficar na duna entra em `BehindTheDune`.

### Mata fechada (só região com mar)
- Sub-bosque em `Scatter.Rainforest.cs`, sem `Crown` e sem colisor; `TerrainSample.Litter` põe folhiço no chão, rareia o capim e cobre a parede de musgo. `RainforestPlants` veste gigantes, pedras e troncos.
- Grota fechada: `JungleWay` guarda um caminho de 1,7 m; todo sólido novo passa por `Closed`, e folha alta declara `Sprawl`.

### Plantio
- `ScatterCatalog.Default` lista as camadas, da maior para a menor. `ScatterLayer.Density` recebe a amostra e a normal e devolve a chance de 0 a 1.
- `Free` tira a planta da grade (nada de fileiras); `Patch` e `Share` juntam em manchas; `Radius` é o corpo sólido; `Crown` e `LowLeaves` contam a copa.
- Onde cresce cada mata vem de `areas` no JSON: `bosque`, `bosque_ralo`, `mata`, `florada`, `palmeiral`, `capinzal`, `pomar_laranja`, `pomar_pera`, `prado_florido`, `rochedo`, `clareira`.
- Reservas (`Reserve`): comum barra só o sólido; `Bare` barra tudo, até flor; `Sky` barra folha baixa onde a câmera gira.
- `RegionWorld.BuildScatter` transforma cada ponto em instância, sombra de contato, colisor e, nas frutíferas, fruta no chão.
- Árvore à mão, fora do plantio: `RegionWorld.PlantTree`, antes de sombrear o terreno.

### Árvores e pedras
- `TreeSpecies.All` diz o que o mundo precisa saber (tronco para colisão, sombra, raízes, pétalas). O nome do modelo é camada + variante (`ipe_rosa_0`).
- `NatureMeshes.Get` procura a malha nesta ordem: `HewnStone`, `StylizedTree`, `StylizedRock`, `ForestFloor`, `ModelLibrary`.
- Cinco níveis por árvore (`TreeSpecies.Suffixes`): `_perto` até 20 m, normal até 45, `_meio` até 150, `_lod` até 380, `_longe` até 3000. As distâncias de cada família estão em `RegionWorld.Kind`.
- Modeladas: `ModelledTree` veste um modelo do dono com altura e cor. Por código: `StylizedTreeFlora.cs`, `StylizedTreePalm.cs`, `StylizedTreePine.cs`.
- Pedras: 23 modeladas (`StoneGroups.Stones`), plantadas em conjuntos por tipo de lugar (`Broken`, `Shore`, `Woods`, `Roadside`, `Field`), nunca sozinhas.

### Capim
`StreamedGrass`: células de 16 m, 3,6 touceiras por m² (até 70% a mais no capinzal), desenhado até 75 m e com touceira leve depois de 30 m. Cada célula nasce da coordenada dela. Respeita contatos, estradas, pontes e pisos.

### Desempenho
Instâncias em células de 50 m e lotes de 500 (`InstancedNature`), com corte por distância e câmera. Pedra, galho, flor e capim pequenos têm distância curta e não fazem sombra. Medidas em [Desempenho](../Regiao-Vale-Inicial.md#desempenho-medido-no-build-windows).

### O que refazer
| Mudou | Refaça |
|---|---|
| Relevo, água, trilha, casa, plantio, `pois`, `landmarks` | `python Tools/Mapa/pintar_mapa.py vale_inicial` (cerca de 1 min) |
| Relevo perto da Mesa Nordeste ou no `GroundPad` da boca | a caverna: comandos em "Mudança de relevo" |
| Modelo da Árvore Anciã | `Tools/Ancia/refaz.sh` (com `bash`); o chão das raízes sai junto. Rode `AncientTreeFlowTests`: raízes novas têm outros buracos sem saída, e as tampas estão em `AncientTree.Hollows` |
| Medida de uma pedra | `StoneGroups.Stones` e o mapa |

## Receitas

### Espécie de árvore nova
1. Constante e entrada em `ScatterCatalog.Trees`; `ScatterLayer` no fim do grupo das árvores em `ScatterCatalog.Default`, com `Free = true`. Imite `Sapucaia` ou `Manaca`.
2. Linha em `TreeSpecies.All`, com um raio de tronco por variante.
3. A malha. De modelo do dono: cadastre em `Tools/Arvores/modelos/arv_lista.py`, rode `Tools/Arvores/modelos/refaz.sh` com `bash` e acrescente uma linha por variante em `ModelledTree.Looks`. Por código: um ramo em `StylizedTree.Flora`, e a folha pintada por `Tools/Arvores/pintar_flora.py`.
4. Um modelo pode servir a duas espécies, com outra altura e cor (`mirror` evita cópia à vista).
5. Confira `LowLeaves` e `LeavesFrom` com o que a copa mede: `CampSkyTests` compara.
6. Registre em `Tools/Biblioteca/lista.py`, no motivo do nome em [Lore](../Lore.md) (nomes do Brasil) e repinte o mapa.

### Pedra nova
1. Fonte em `Art/Pedras` e linha em `Tools/Pedras/ped_lista.py`, **no fim**.
2. Rode `Tools/Pedras/refaz.sh` com `bash` (há pasta de prova no segundo argumento).
3. `ModelledStone(nome, alcance, altura)` no fim de `StoneGroups.Stones`, na mesma ordem: `HewnStone` acusa no log se a ordem não bater.
4. Ponha o índice em uma receita (`Heads` lidera, `Mates` acompanha, `Chips` são lascas): `OutcropsFillTheValleyAndMoveNothing` exige que toda pedra apareça.
5. Repinte o mapa.

### Coisa grande que entra no chão
Regra do dono: o chão é **terra, nunca concreto**. Nada de placas, blocos nem rede de rachaduras. Imite `Tools/Ancia/an_solo.py` e `BreakGround` em `AncientTree.cs`:
1. Lombo macio encostado na peça, mais alto onde ela empurra (até uns 0,6 m) e que some no gramado; o herói anda por cima.
2. A grama sobe no lombo e se desfia por ruído, na cor do gramado do lugar; grãos soltos, pedras, tufos e raízes finas inteiras, que afinam e mergulham.
3. Confira a 2 m de altura, olhando para baixo: é ali que o grão da terra vira anel, risco ou fileira.

### Trecho de estrada novo
1. Item no fim de `paths`, com `id`, `name`, `kind`, `width`, `maxGrade` e pontos. Imite `estrada_da_fazenda` (secundária) ou `porta_do_paiol` (acesso).
2. Comece ou termine em cima de uma trilha existente: o encontro se forma sozinho.
3. Cruza riacho? Item em `bridges`, com as duas pontas em chão firme e largura de 2,5 a 4 m. Só o `acesso` pode passar por dentro d'água.
4. Afaste `ValleySites` a mais de 2,9 m do eixo.
5. Rode `RegionTests.PathsAreGradedAndDry` e `RegionWorldTests.EveryPathCanBeWalked`. Se a ladeira passar do limite, desvie os pontos; não aumente `maxGrade` além do que o tipo aguenta.
6. Repinte o mapa.

### Mudança de relevo
1. Escolha o dado: morro em `hills`, mesa em `plateaus`, crista ou grota em `landforms`, piso nivelado em `GroundPad.Of`. Não some altura à mão em código.
2. Evite a zona de 118 m em volta de U 880, V 880: a rocha da caverna foi cortada desse chão, e mexer ali obriga a refazê-la.
3. Rode `RegionTests` inteiro: ele cobre estradas, riachos, casas, lugares e a proporção de campo, bosque e água.
4. Refaça o mapa e, se for o caso, a caverna:
```
dotnet run --project Tools/Mapa -c Release -- Zeldexile/Assets/Zeldexile/Resources/World/Regions/vale_inicial.json <pasta> 0 1
python Tools/Caverna/lapa.py <pasta>
```
5. No jogo, com `-zxponto`, olhe o lugar de perto e de longe: planta flutuando, estrada dobrada, casa com vão embaixo.

### Lugar no fundo do lago
Linha em `LakeSites`, com `LakeSiteKind`, posição, rumo e escala; a base precisa ficar coberta de água (`LakeSitesRestOnTheBedAndStayUnderwater`).

### Região nova
Imite a Mata da Juçara ([documento](../Regiao-Mata-da-Jucara.md)). O vale é sempre a **anfitriã** (`RegionWorld.Current`: herói, céu, moradores, jornada, muros); as outras são **hóspedes**, montadas por `RegionWorld.BuildAsGuest` na mesma cena.
1. Id novo em `RegionIds` e JSON próprio em `Resources/World/Regions`, com origem múltipla de `cellSize` (2,5) e outra semente. O id é definitivo: entra nos salvamentos.
2. Uma hóspede precisa terminar onde a anfitriã começa, ao sul e com a mesma largura (`RegionWorld.PrepareGuests`). Outro lado exige estender `RegionTerrain.Beside`, que copia a borda da vizinha: altura, cobertura, normal e cor saem iguais dos dois lados.
3. Serra entre regiões: `ranges` no JSON (`MountainRange`), com as passagens em `clefts`. A rocha fechada sai de `ShedField.Of`: ninguém para nem se agarra nela, e cada ponto escorre para o seu lado da crista. Pedra solta na serra respeita `Scatter.Hangs`; a boca de cada calha fica livre (`ShedField.Mouth`). Estrada que continua na vizinha leva `"meets": true` nos dois JSON. Mar: `lake` com `sea: true` e a margem saindo pelo menos 150 m para fora da região.
4. Forma primeiro, fora do Unity: `dotnet run --project Tools/Mapa -c Release -- <região.json> <pasta> 0 2 <vizinha.json>` grava alturas, coberturas e plantas em segundos.
5. Lista `South` (ou a da região) em cada `*Sites.cs`; `Of(id)` responde por ela. Plantas: `ScatterCatalog.Of(data)`.
6. Quem pergunta por um lugar usa `RegionWorld.At(p)` (a região daquele ponto) ou `RegionWorld.All`, nunca `RegionWorld.Current`, que é só o vale. Coisa única no mundo (céu, pegadas, caverna, interiores, `NearLights`) monta-se só na anfitriã.
7. Mapa pintado com `python Tools/Mapa/pintar_mapa.py <id>`: `MapShowsEveryRegionAndPutsWorldPointsWhereTheyArePainted` falha sem ele. Repinte também a vizinha se a estrada dela mudou. Folha de até 8192 px (`MapTextureImport`). `WorldMap` escreve a serra e só as passagens com estrada; passagem sem estrada é segredo. `RegionLimits.Greet` anuncia o nome uma vez por travessia.

## Não faça
- Não use a altura do `TerrainSample` para apoiar algo: é a da conta, não a da malha. Use `HeightField.Height`.
- Não crie árvore ou pedra com `Instantiate`, nem material por espécie: `InstancedNature.PaintedWith` já guarda um por folha.
- Não ponha planta em grade regular nem repita a mesma pedra principal a menos de 60 m (`StoneGroups.Again`): o dono pediu nada alinhado.
- Não aumente a distância do capim ou a densidade sem medir com `-zxbench`.
- Não edite `vale_inicial.png` nem `lapa.bytes` à mão: são gerados.
- Não altere a posição da Ponte Central: é o marco zero das `cds` (`MilestoneZeroIsTheMiddleOfTheCentralBridge`).

## Conferir
- Edit Mode: `RegionTests` (tudo), `RoadProfileTests`, `RoadJunctionTests`.
- Play Mode: `RegionWorldTests` (`EveryPathCanBeWalked`, `SectorEdgesMatchExactly`, `GroundHasNoHoles`, `TheHillIsOpenOnlyAtTheCaveMouthAndWell`, `OutcropsRunThroughNothing`), `RoadReliefTests`, `BridgeFlowTests`, `LakeFlowTests`, `CampSkyTests`.
- Região do sul: Edit Mode `SouthRegionTests`, `SeaWavesTests`, `SouthCreaturesTests`; Play Mode `SouthRangeFlowTests` (as duas fendas de ponta a ponta e a serra que não se atravessa).
- Capturas: `-zxarvores` (`-zxparte flora`), `-zxqueda` (cachoeiras), `-zxlago` (por dentro), `-zxponto` com `foto` (pedras, relevo, estrada), `-zxmapa`, `-zxlugares -zxparte lapa` (boca da caverna), `-zxbench` (custo).
- Na imagem: planta em fileira, tronco na estrada, capim atravessando piso, troca de nível de detalhe à vista, boca da caverna descolada do morro, mapa diferente do vale.

## Em aberto
- **Hóspede só ao sul do vale.** `PrepareGuests` e `RegionTerrain.Beside` leem a primeira linha da anfitriã; para norte, leste e oeste falta copiar as outras bordas.
- **Quando refazer a caverna**: `AGENTS.md` fala do relevo perto da Mesa Nordeste; o documento do vale, de qualquer mudança. `lapa.py` só lê o relevo entre U e V 829 e 921; na dúvida, refaça.
- **Dois jeitos de árvore**: modelada (`ModelledTree`, a mais nova, 14 espécies) e por código (`StylizedTree`). As duas valem.
- **Dois jeitos de pedra**: as modeladas (`Outcrop`, as mais novas) e as antigas por código (`Boulder`, `Crag`, `Rock`, em `StylizedRock`). Para pedra nova, use as modeladas.
- **Tamanhos, quantidade e cores** das árvores, das pedras e do relevo novo ainda não foram comentados pelo dono.
