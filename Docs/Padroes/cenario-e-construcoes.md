# Cenário e construções: padrão de implementação

Leia antes de criar ou mudar móvel, objeto, casa, acampamento, escultura, ruína, caverna ou um lugar novo no vale.

## Regras
1. Procure a peça em `Tools/Biblioteca/lista.py` antes de fazer outra. Se ela for privada de `CampCraft`, troque `private` por `internal`; não a copie. Se quase serve, dê a ela um parâmetro para o que muda (cor, mercadoria), sem mexer na ordem dos sorteios, para o que já existe continuar igual.
2. Faça peça de madeira, pano, palha, barro ou ferro como método de `CampCraft`: assim ela entra na malha única do lugar e usa o mesmo material.
3. Construa a peça em metros, em volta da origem, com o pé em `y = 0` e a frente em `+Z`. Peça de parede fica com as costas em `z = 0`.
4. Tire a cor das paletas de `CampCraft`; varie com `CampCraft.Tint`, que guarda o alfa, porque o alfa do vértice diz a matéria.
5. Sorteie com `CampCraft.Roll` ou `_rng`, nunca com `UnityEngine.Random`: o lugar precisa nascer igual em toda execução.
6. Dê colisor por `CampCraft.Hard`, em caixas simples; a malha desenhada nunca é o colisor. Marque `thin` o que a câmera pode atravessar com o olhar.
7. Nada de acampamento se escala (regra do dono): estrutura de pano, vara, carroça ou banca recebe `NoHolds`; porta, janela e coisa que balança, `ClosedToHands`.
8. Ponha dado de lugar (`U`, `V`, rumo, clareira) em `Domain/Regions`; o Runtime só o lê.
9. Lugar novo entra **no fim** da lista de `ValleySites`: o índice é a semente de cada lugar, e entrar no meio muda os sorteios de todos os seguintes.
10. Registre malha e material criados em `RegionAssets.Own(dono, asset)`. Não registre o que vem de `Resources` nem de cache (`Sculptures.Get`, `LooseProp.Wood`).
11. Todo desenho some com a distância: `LODGroup` no lugar ou troca com folga na casa. Miudeza vai em `CampCraft.Fine`.
12. Crie luz de cenário apagada, `LightType.Point`, sem sombra e antes do fim de `RegionWorld.Awake`: só essas entram em `NearLights`.
13. Chame `RegionWorld.AddContact` só antes de `RegionTerrainBuilder.ShadeContacts`; depois disso o chão já foi pintado.
14. Não anuncie segredo (Mapinguari, peças escondidas) em placa, mapa ou decoração.

## Como funciona

### Do dado à tela
- `RegionWorld.Awake` chama, nesta ordem: `Buildings.Begin` (casas em segundo plano), `CaveWorld.Open`, terreno, `SundialRuins.Build`, fogueira, `GoblinCamp.Prepare`, `LooseProps.Begin`, `Wayside.Build`, `Buildings.Build`, `SevenBells.Build` e, só então, `RegionTerrainBuilder.ShadeContacts`.
- Rumo (`Yaw`): graus no sentido horário a partir do norte. O H das `cds` é anti-horário; converta com `WorldCoords`.
- `RegionWorld.WorldAt(u, v, lift)` dá o ponto no mundo já apoiado no chão.

### `CampCraft`
Classe parcial em `Runtime/World/Region`. Cada arquivo é um assunto: `CampCraft.cs` (primitivas e cores), `CampCraft.Wayside.cs` (rua, roça, cercas, barracas), `CampCraft.Furniture.cs` (móveis), `CampCraft.Home.cs` (enfeites), `CampCraft.Rooms.cs`, `CampCraft.Encampment.cs`, `CampCraft.Forge.cs`, `CampCraft.HeroTent.cs`, `CampCraft.Wagon.cs`, `CampCraft.Loose.cs`, `CampCraft.Ladder.cs`, `CampCraft.Scarecrow.cs`, `CampCraft.Fruit.cs`.
- Primitivas: `Vessel` (torno), `Rod` (vara), `Bend` (vara curva), `Plank` (tábua), `Cloth` e `Panels` (pano), `Ring`, `Lash` (amarra), `Lump`.
- `CampCraft.Put(x, z, yaw, piece, wear, lean, scale, rise)` põe a peça a `x` metros à direita e `z` à frente do lugar. `wear` é o raio do chão gasto (0 = nenhum) e `lean`, quanto ela segue a ladeira (0 a 1).
- Saídas: `Solid` (malha), `Flames`, `Haze` (sombra de contato), `Halos`, `Blocks` (colisores), `Lamps`, `Bouquets`.
- `Block`: `Thin` (a câmera ignora), `Holds` (dá para se agarrar, como no trapiche), `Thing` (objeto solto).
- `StylizedTree.Finish(builder, nome)` transforma o `Builder` em malha.

### Alfa do vértice em `Camp.shader`
| Alfa | Matéria | Cores prontas |
|---|---|---|
| 0 | madeira | `Timber`, `Walnut`, `Split`, `Straw`, `Grey`, `Oaken` |
| 0,1 | corda e tecido grosso, parado | `Rope`, `Linen`, `Russet`, `Peacock`, `Indigo`, `Sack` |
| 0,2 | metal | `Iron`, `Brass`, `Copper`, `Pewter` |
| 0,3 | couro, barro e fruta | `Leather`, `Clay`, `Char`, `Orange`, `Pear`, `Nut` |
| 0,335 | pedra | `Hearthstone` |
| 0,63 | pano tingido, mexe com o vento | `Cream`, `Brick`, `Mustard`, `Teal`, `Leafy`, `Navy`, `Rose` |
| 0,8 | vidro de lampião aceso | `Glass` |

Vime e palha têm faixas próprias logo abaixo de 0,3 e a fruta pintada fica em 0,12: use as cores e peças existentes, não um alfa inventado. As casas usam outra tabela, em `HouseCraft`: `Bare` 0, `Rock` 0,1, `Clay` 0,2, `Lime` 0,3, `Pane` 0,4, `Metal` 0,5, `Paint` 0,6. Cor de uma não serve na outra.

### Lugares de rua: `ValleySites` e `Wayside`
- `ValleySite(kind, u, v, yaw, clearing)`: a clareira afasta árvores e pedras (`Scatterer.ReservesOf`) e segura o relevo solto (`Landforms`).
- `Wayside.Place` cria a raiz, monta tudo com um só `CampCraft` e termina em `Solidify` (caixas, `NoHolds`, `CameraCutouts`, objetos soltos) e `Show` (uma malha de sólidos, uma de sombra, uma de halos).
- Cortes de tela: sólidos 0,007; sombra de contato 0,11; halos 0,006.
- Num lugar comum, `Show` não desenha `CampCraft.Flames` (só as peças do acampamento inicial). Fogueira de verdade é `CampfireLook.Build`, pelo ajudante `Fire`.
- Luz chamada "Lampião" acende sozinha ao anoitecer (`NightLamps`).
- O acampamento inicial é à parte: posições em `Encampment` (`Encampment.Piece`, metros a leste e norte da fogueira), montagem em `Wayside.Encampment.cs`, com `Raise` fazendo um objeto por peça e `CampCraft.Sift` separando a miudeza.

### Casas: `BuildingSites`, `HouseCraft`, `Furnishing`, `House`
- `BuildingSite(id, name, kind, u, v, yaw, width, depth, look)`; tipos `Tavern`, `Manor`, `Barn`. São oito.
- `GroundPad.Of` nivela o chão sozinho sob cada casa: 3 m além das paredes laterais, 3,4 m na frente e atrás, 7 m de mistura.
- `HouseCraft.Raise` faz paredes, telhado e versão de longe; `Furnishing` faz os móveis. Rodam fora da thread principal: nenhuma chamada à engine ali.
- `House.Stand` cria renderers, colisor de casco próprio (`HullPoints`), porta, janelas, camas, panela, luzes e o cômodo (`Indoors.Room`). `House.Update` troca perto/longe a 78 m, mostra móveis a 34 m (paiol, 70) e quintal a 112 m.
- `Furnishing.In` e `Furnishing.Out` põem peças dentro e fora; `Upstairs` sobe para o jirau; `OnWall` acha vaga na parede entre janelas e móveis; `Taken` reserva parede.
- `Furnishing.Place` e `Furnishing.Yard` criam `Perch`, o ponto com nome onde um morador fica. Renomear um quebra a rotina dele.

### Objetos soltos
Com `Loosens = true`, `Barrel`, `Pots`, `Crate` e `Basket` viram `LooseThing` em vez de malha do lugar. `LooseProp.Place` cria o corpo, parado (cinemático) até alguém mexer; `LooseProps` cuida de som, poeira e cacos (até 110, por 24 s). Não entram no salvamento. Espantalho e escada usam `LooseStand` e têm classe própria (`Scarecrow`, `FruitLadder`). Detalhes em [Objetos soltos](../Regiao-Vale-Inicial.md#objetos-soltos-loosepropcs-loosepropscs-campcraftloosecs).

### Esculturas, ruínas e caverna
- `Sculptures.Place(nome, pai, pedra, posição, giro, escala)` lê `Resources/World/Esculturas`, com malha de longe como colisor. O material usa `Sundial.shader`; `_Weather` 0,42 deixa a pedra velha.
- `SevenBells` monta a ruína com `Stand`; o interior do torreão usa a malha de perto como colisor e `Indoors.Stairwell`, para o herói andar em vez de se agarrar.
- `CaveWorld` lê `Resources/World/Lapa/lapa.bytes`, feito por `Tools/Caverna/lapa.py` a partir do relevo do jogo: rocha, colisor, sondas de luz, tochas e cristais.
- Pedra solta de cenário é da ficha [terreno](terreno-agua-e-vegetacao.md).

### Luzes
`NearLights` deixa por pixel só as 6 luzes de ponto mais próximas do olho e refaz a escolha a cada 0,12 s. Luz de dentro de casa só arde com a câmera lá dentro, porque atravessaria a parede.

## Receitas

### Móvel ou enfeite novo
1. Escreva um método `internal void Nome(...)` em `CampCraft.Furniture.cs` (ou `CampCraft.Home.cs`), com as primitivas e as cores da classe. Imite `CampCraft.Stool`, o mais curto.
2. Termine com `Hard(centro, tamanho)`. Peça de parede ou de mesa não precisa.
3. Ponha-o em `Furnishing.Tavern`, `Furnishing.Manor` ou `Furnishing.Barn` com `In(x, z, yaw, () => c.Nome(), sombra)`, ou com `OnWall` se for de parede.
4. Se encosta na parede, chame `Taken` antes de `Dress`, para nenhuma cortina ou quadro cair em cima.
5. Se alguém o usa, crie o `Perch` com `Place`.
6. Registre em `Tools/Biblioteca/lista.py`, ponha a câmera em `Tools/Biblioteca/fotos.py` e rode `bash Tools/Biblioteca/refaz.sh <id>`.

### Objeto de rua novo
1. Método em `CampCraft.Wayside.cs`, com `Hard`. Imite `CampCraft.Bench` ou `CampCraft.Hives`.
2. Ponha-o no `case` do lugar, em `Wayside.Place.Build`, com `c.Put(x, z, yaw, c.Nome, wear, lean)`.
3. Lampião: acrescente o ponto da chama a `Lamps`; o halo e a luz vêm sozinhos. Imite `CampCraft.LampPost`.
4. Coisa que se usa com a tecla: componente que herda de `Interactable`, como `Signboard`.
5. Registre na biblioteca, como acima.

### Objeto solto novo (tomba, rola, quebra)
1. Acrescente o tipo a `LooseKind` e responda por ele em `LooseThing` (`Blows`, `Mass`, `Name`, `Spills`).
2. No método da peça, comece com `if (Loosen(new LooseThing { ... }, ponto)) return;`. Imite `CampCraft.Basket`.
3. Trate o tipo em `CampCraft.Shape` (forma), `CampCraft.Outline` (perfil do colisor, nulo para caixa) e `CampCraft.Pieces` (cacos).
4. Confira o som e a poeira em `LooseProp` e `LooseProps`.
5. Com modelo pronto (Meshy): malha, material e perfil vêm de uma classe como `JarModels` (perfil medido na exportação, em anéis), e `LooseProp` a usa no lugar de `CampCraft.Shape`. Imite `CampCraft.Jar`. O centro de massa decide como a peça se deita: baixo demais, ela se levanta sozinha. Meça em chão plano com `-zxjarros -zxparte pista`.

### Objeto a partir de um modelo pronto (Meshy, Tripo)
1. Guarde o original em `Art/<Nome>` e escreva `Tools/<Nome>/refaz.sh`: reduz a malha (uns 26.000 triângulos para um objeto de 1 m), põe o pé em `y = 0` e grava `Resources/Models/Props/<nome>.bytes` e `<nome>_cor.png` (2048, alfa = metal). Imite `Tools/Atabaque/ata_exporta.py`.
2. Olhe a prova de perto antes de seguir: se a redução arrastar retalhos de cor, abra a malha de novo e projete a pintura da original nela, como faz esse script.
3. No jogo, `PaintedModel.Load` e `PaintedModel.Part`, mais `LODGroup` a 0,012, caixa de colisão e `NoHolds`. Imite `AtabaqueDrum` (parado) ou `HeroChest` (com peça que mexe).
4. Tenda ou casa inteira: imite `BraiderTent`. O modelo traz só a casca, em duas partes no mesmo arquivo (perto e longe); chão, móveis, luz e colisores ficam numa função de `CampCraft` (`BraiderGoods`), montada por `Raise`.
5. Pano que veio com a cor borrada de um lado: não gere de novo. Copie do lado bom, por posição, na hora de assar a pintura (`Tools/Chiquinha/chi_tenda.py`). Peças finas presas à casca (fitas) com contorno borrado: uma tabela com a cor e três pontos do meio de cada uma (`FITAS`), e cada texel fica com a mais perto. Cama encostada numa parede de lona: deixe uns 60 cm do meio da cama até o pano, ou a colcha o atravessa. `PaintedModel` aceita mais de 65 mil pontos numa parte.
6. Registre na biblioteca, como acima.

### Coisa que só existe de noite
1. Lugar e tempos em `Domain/Regions`, com a hora pela altura do sol (`OfferingSite.IsNight`, a mesma de `HiddenSite.ByNight`). Imite `NightOffering`.
2. Um objeto sempre ativo guarda o relógio; tudo o que se vê, toca ou ilumina fica em um filho, que se liga e desliga inteiro. As luzes nascem na montagem, apagadas, para `NearLights` as conhecer.
3. Surge e some em um ou dois segundos, nunca num piscar, e não surge debaixo do herói. Modelo pintado se forma do chão para cima, com a borda em brasa: `ZX_VEIL` e `_Veil` do shader `PaintedProp`; desligue a keyword quando estiver inteiro.
4. Sem rastro de dia: nada de `RegionWorld.AddContact` (mancha assada no chão). A sombra de contato é uma malha com `CampAir`, e o capim se deita por `WalkersInGrass` só enquanto a coisa está lá.
5. Perto de uma vila, ponha a caixa dela em `VillagePaths`: os caminhos se calculam uma vez, de dia ou de noite.
6. Em `Tools/Biblioteca/fotos.py`, dê a hora em `HORA` e a espera em `DEMORA`.

### Escultura nova
1. Função com o nome dela em `Tools/Esculturas/formas.py`: metros, Z para cima, frente em -Y. Imite `coluna`.
2. Linha em `TODAS`, no fim do mesmo arquivo: caixa que a envolve, tamanho da célula, triângulos e erosão.
3. `sh Tools/Esculturas/tudo.sh nome`.
4. Ponha-a com `Carve` (em `Wayside.Place`) ou `Stand` (em `SevenBells`).

### Casa nova
1. Linha em `BuildingSites`, com `id` definitivo. Longe de estrada, água e outra casa, e a mais de `BuildingSite.Clearing` + 25 m de acampamento de goblin.
2. Em `vale_inicial.json`: um item em `landmarks` com o **mesmo nome** e a menos de 1 m do centro (tipo `taberna`, `casarao` ou `paiol`), e um caminho de `acesso` até a porta, como `porta_do_paiol`.
3. Variação de cor: outro `Look` em `HouseCraft.Dress` e nas escolhas de `Furnishing`.
4. Tipo novo de casa: planta em `HouseCraft.Plans.cs` chamada por `HouseCraft.Raise`, mobília própria em `Buildings.Rooms.cs` e os ramos de `House.Stand` que perguntam por `BuildingKind`.
5. Repinte o mapa: `python Tools/Mapa/pintar_mapa.py vale_inicial`. Casa perto da Mesa Nordeste muda o relevo: refaça também a caverna.

### Lugar novo no vale
1. Valor novo no fim de `ValleySiteKind` e linha **no fim** de `ValleySites`, com a clareira. A beira do lago, inclua o tipo em `ValleySite.Shore`.
2. Nome em `Wayside.Place.NameOf` e montagem em um `case` de `Wayside.Place.Build`. Imite `ValleySiteKind.Hives` (peças) ou `ValleySiteKind.Harvest` (com objetos soltos).
3. Fruta para pegar: `Fruit(id, lugar, x, z)`; o id que ele monta vai para a jornada salva, então não mude a posição depois.
4. Chão torto: um `GroundPad` em `GroundPad.Of`. Sem isso, o centro precisa ter normal acima de 0,94.
5. Acampamento em que a câmera gira: acrescente o tipo à reserva `Sky` em `Scatterer.ReservesOf` e em `CampSkyTests`.
6. Placa e mapa: um item em `landmarks` do JSON já põe o nome no mapa e nas placas (`Signage`, até 4 tábuas). Tipo novo precisa de ícone em `WorldMap.IconOf` e de desenho em `Tools/Mapa/pintar_mapa.py`. Segredo não recebe nenhum dos dois.
7. Placa de caminho nova: `Sign(u, v, yaw)` no fim da lista.
8. Repinte o mapa.

### Lugar novo na Mata da Juçara
1. Linha **no fim** de `SouthSites.All` e caso em `Wayside.South.cs` (`BuildSouth`, `SouthName`). O resto é como no vale.
2. `AsFound = true`: o lugar não alisa o relevo.
3. Casa perto do mar: dê `Ground`; a média do chão conta o fundo.
4. `GroundPad.Sand` pinta areia no lugar de terra. `Signage.Ways` põe na placa o caminho para a outra região.
5. Uma exceção em `BuildSouth` interrompe a montagem da região inteira: confira o log.

## Não faça
- Não crie um `GameObject` com malha e material por peça: um lugar inteiro é uma malha por material.
- Não use `new Color(...)` para matéria que já tem cor, nem cor de `Furnishing` em rua (lá o pano vem com alfa 0,1, parado).
- Não ligue `_Hearth` em material de lugar sem fogueira: `Wayside` e `LooseProp` o zeram.
- Não chame `Resources`, `Mesh` ou `Transform` dentro de `HouseCraft` ou `Furnishing`: rodam em outra thread.
- Não crie `new Material` por peça; use os do lugar.
- Não use `MeshCollider` com a malha detalhada, salvo degrau em que se anda (torreão).
- Não mude `Perch`, `id` de casa ou o lugar de uma fruta sem procurar quem os usa: `VillagePaths`, `Villagers` e a jornada salva dependem deles.

## Conferir
- Edit Mode, `RegionTests`: `SitesStandOnOpenFirmGroundOffTheRoads` (a mais de 2,9 m do eixo da estrada), `HousesStandOnLevelDryGroundClearOfEverything`, `NothingGrowsThroughAFloorNorInTheCourtOfTheRuins`, `SignpostsPointToRealPlaces`.
- Play Mode: `RegionWorldTests.HousesRuinsAndCaveAreFurnished`, `CaveFlowTests.NothingACampIsMadeOfCanBeClimbed`, `LoosePropTests`, `CampSkyTests`, `VillageFlowTests`.
- Capturas: `-zxvale -zxlocal <Tipo>` (lugar, de quatro lados e de perto), `-zxlugares -zxparte casas,ruina,lapa,vila`, `-zxsoltos`, `-zxtenda`, `-zxespantalho`; qualquer ponto com `-zxponto`.
- Na imagem: peça que flutua ou afunda na ladeira, capim atravessando o piso, malha que some perto demais, lampião apagado à noite, cor que destoa das vizinhas.
- `python Tools/Biblioteca/biblioteca.py --confere`.

## Em aberto
- **`Is(Matter.X)` não existe neste projeto.** O sistema de matérias do mundo foi feito em uma cópia e o dono ainda não mandou juntar. Hoje a física pergunta por `NoHolds`, `ClosedToHands`, `ElementalSurface` e `LooseThing`; `Matter.cginc` é só aparência.
- **Escalar móvel e parede**: `Wayside` põe `NoHolds` em toda caixa sem `Holds`; `House` não põe em nenhuma. Por fora, a parede de casa se escala; por dentro, `Indoors.House` proíbe tudo. `House` e `Wayside` têm cada um o seu `Solidify`.
- **Distância**: `Wayside`, `Sculptures` e `LooseProp` usam `LODGroup`; `House` usa `forceRenderingOff` com folga. Siga o do sistema em que está mexendo.
- **Cores repetidas**: `Orange`, `Pear`, `Nut`, `Teal` e `Mustard` existem em `CampCraft` e em `Furnishing` com valores próprios. Unificar ficou de fora; não crie uma terceira.
- **Lugar fora de `ValleySites`**: `SevenBells`, `SundialRuins` e `LapaSite` têm código e reserva próprios. Para lugar comum, use `ValleySites`.
