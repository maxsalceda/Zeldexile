# Criaturas: padrão de implementação

Leia antes de criar ou mudar bicho, bando, acampamento inimigo, golpe de criatura, tier ou chefe. O comportamento de cada bicho, em prosa, está no [GDD, seção 8](../GDD.md).

## Regras
1. Separe cérebro e corpo: `EnemyBrain` decide, anda e bate; o `*Actor` só lê o cérebro e mostra pose, voz e cor.
2. Ponha vida, ataque, pontos e nome em `Domain/Enemies.cs`, e lugares, quantidades e horários em um `*Sites.cs` do domínio, para testar sem Unity.
3. Acrescente família no **fim** de `EnemyFamily` e nunca renomeie uma: a jornada salva guarda o nome (`TrollTests` cobra).
4. Crie o bicho em um método `Spawn` de `Runtime/Gameplay`, e `Build` chama esse mesmo método: capturas e testes também precisam dele.
5. Chame na ordem `Build(brain)` do `*Actor`, `brain.Target`, `brain.Setup(...)`, `actor.Dye(tier)`: `Setup` procura o filho `Visual`, que o corpo criou.
6. Use `controller.minMoveDistance = 0f`: a muitos quadros por segundo, o passo fica menor que o mínimo da Unity e o bicho não anda.
7. Passe o tier por `world.Player.World.Promote(tier)` ao nascer: é o que endurece o mundo. Os chefes são a exceção: um só tier no mundo.
8. Avise antes de ferir: todo golpe tem preparo (`IsWindingUp`), porque a esquiva perfeita e o "!" da HUD dependem dele.
9. Nunca deixe o bando inteiro bater junto; use uma das três vezes de golpear que existem.
10. Ofereça o golpe primeiro ao escudo (`IDamageInterceptor.TryIntercept`) e só depois chame `Health.TakeDamage`, com `direction`.
11. Deixe o corpo cair, descansar e virar pó: o `*Actor` preenche `EnemyBrain.CorpseSeconds` com a soma desses tempos.
12. Dê a cada tier uma cor de pele em `Dye`: o jogador lê a força pela pele.
13. Não ponha o Mapinguari em mapa, placa, missão ou fala: é chefe secreto, por decisão do dono.
14. Cale nas outras capturas (`Quiet`) o que fere e não é `EnemyBrain`: `AndiraSwarm` e `Dormideira` fazem assim.

## Como funciona

### Do dado ao mundo
`*Sites.Of(região)` → `Build(RegionWorld, Transform)` em `RegionWorld.Awake` → um objeto com o `Id` do lugar → `Spawn` de cada membro. Fora de `vale_inicial`, `Of` devolve lista vazia; sem `world.Player`, `Build` não faz nada.

| Bicho (`EnemyFamily`) | Lugares (domínio) | Quem cria | Corpo |
|---|---|---|---|
| Goblin do Mato (`Goblin`) | `GoblinCampSites` | `GoblinCamp`; `SevenBells` na ruína | `GoblinActor` |
| Bugio Ruivo (`Bugio`) | `BugioSites` | `BugioTroop` | `BugioActor` |
| Geleca do Aguapé (`Slime`) | `GelecaSites` | `GelecaPools` | `GelecaActor` (malha por código, sem FBX) |
| Flamirubu (`Flamirubu`) | `FlamirubuSites` | `FlamirubuFlock` | `FlamirubuActor` |
| Troll da Lapa (`Troll`) | `CaveWorld` | `TrollDen`; rotina do dia em `TrollWatch` | `TrollActor` |
| Mapinguari (`Mapinguari`) | `Domain/Mapinguari.cs` | `MapinguariLair` | `MapinguariActor` + `MapinguariMind` |
| Ipupiara (`Ipupiara`) | `Domain/Ipupiara.cs` | `IpupiaraLair` (só na `mata_da_jucara`) | `IpupiaraActor` + `IpupiaraMind` |
| Andirá-lume (sem família) | `AndiraSites` | `AndiraSwarm` | `AndiraMesh` |

Em `RegionWorld.Awake`, `GoblinCamp.Prepare` vem antes do sombreado do terreno (marca o chão). Depois dos limites: `GoblinCamp.Build`, `BugioTroop.Build`, `GelecaPools.Build`, `FlamirubuFlock.Build`, `MapinguariLair.Build`, a caverna, a ruína e `AndiraSwarm.Build`. O herói já existe e a jornada já voltou, para `Promote` valer.

### O cérebro
`EnemyBrain` (`EnemyBrain.cs`, e `EnemyBrain.Staff.cs` só para o Bugio) exige `Health` e `CharacterController`. `EnemyBrain.Active` lista os ligados, mortos inclusive; quem foi embora com o dia sai da lista.

- **Números**: `Setup` ajusta por família. Padrão: percebe a 14 m, cone de 65° para cada lado, ouve a 3,5 m, esquece em 8 s, alcança 1,8 m, prepara 0,6 s, espera 1,6 s.
- **Sentidos**: a chuva corta a audição à metade; dormindo, não enxerga e ouve metade. `Health.Loudness` é o barulho do herói.
- **Aviso**: `Notice` chama a própria família a 9 m e o mesmo `Group` a 24 m; o ronco do Bugio chama todos a `HowlReach` (25 m; os vigias, 70 m).
- **Golpe**: `Attacked` avisa o começo do preparo; no fim, `Strike` acerta se o alvo está a até 1,25 × alcance, no mesmo nível e dentro de `BlowArc`. Goblin com arma soma o ataque dela ao próprio, e a arma gasta e quebra.
- **De longe**: arqueiro solta `EnemyArrow`; Bugio rebate `EnemyPinecone`.
- **Economia**: calmo e a mais de 50 m, pensa 15 vezes por segundo; a mais de 110 m, 5. O corpo consulta o mesmo `Beat`. `EnemyBrain.RestsAfar` desliga isso em teste.
- **Morte**: `Health.Died` → `EnemyBrain.Killed` (estático) → presas; o corpo some após `CorpseSeconds`.
- **Volta**: `Revive` na Lua de Sangue (`AtmosphereController.BloodMoonRose`, a cada 5 dias, meia-noite). `StayFallen` põe como morto quem já estava morto na jornada; `JourneyKeeper` cuida disso sozinho.

Eventos para o corpo: `Attacked`, `Noticed`, `Revived`, `LaidToRest`, `Loosed`, `Released` (Geleca solta), `FormBegan` e `Landed` (Bugio). Ganchos que o corpo ou o lugar preenche: `Footing` (onde pode pisar), `Way` (caminho pela entrada do acampamento), `BlowArc`, `BarHeight`, `KeepApart`, `KeepOut`, `BlowRoom`, `Spoils` (adia a presa).

### Vez de golpear
| Jeito | Quem usa | Regra |
|---|---|---|
| `MayPress` | Goblin, Geleca, Flamirubu | 2 pressionam, os outros rodeiam; no máximo 2 gelecas grudadas (`GelecaSites.MaxClinging`) |
| `TakesTurns` | Troll | um arma o golpe por vez e passa a vez ao outro |
| `Leads` | Bugio | um lidera por 2 ou 3 formas e passa |

### Números por família (Red, Blue, Black, Silver)
| Família | Vida | Ataque próprio | Pontos (`ScalePoints`) |
|---|---|---|---|
| `Goblin` | 14, 42, 120, 360 | 3, 8, 16, 30 | 1 |
| `Slime` | 9, 27, 81, 243 | 2, 6, 12, 22 | 1 |
| `Flamirubu` | 20, 60, 180, 540 | 4, 10, 18, 32 | 2 |
| `Bugio` | 30, 90, 270, 810 | 5, 12, 22, 38 | 2 |
| `Troll` | 90, 270, 810, 2430 | 12, 26, 46, 80 | 4 |
| `Mapinguari` | 12000, 18000, 24000, 30000 | 340, 380, 420, 460 | 10 |
| `Ipupiara` | 1000, 1800, 2700, 3600 | 24, 38, 58, 92 | 8 |

`WorldLevel.RegisterKill` soma os pontos, até 10 mortes por espécie. `Promote` sobe todos a azul em 60 pontos, negro em 180 e prateado em 400, e nunca rebaixa.

### Hora do dia
1 minuto do jogo é 1 s real. `GameClock.IsDay`: 6 h às 18 h. `GameClock.IsCreatureNight`: 21 h às 5 h, quando quem é `EnemyBrain` dorme.
- Só de dia: `GelecaSites.IsOut` e `FlamirubuSites.IsOut`. Quem some é o corpo, que desliga cérebro e colisor (`FlamirubuActor.Daylight`); em luta, espera o herói ser esquecido.
- Só no escuro: `AndiraSites.IsOut` (na caverna, sempre).

### Corpo
`GoblinActor` é o modelo a imitar: carrega `Resources/Models/Skinned/goblin` no filho `Visual`, material do shader `Goblin.shader` com a textura `goblin_cor`, clipes `Animacoes/goblin_<nome>` em um `PlayableGraph`, na ordem do enum `Motion`.
- `Held` (clipe, instante de 0 a 1) congela a pose para capturas.
- O passo do clipe segue `EnemyBrain.Stride`, para o pé não escorregar.
- Dano, gelo, fogo e pó são propriedades do shader (`_Hurt`, `_Frost`, `_Burn`, `_Dissolve`).
- Golpe já armado não é interrompido pela pose de dor.
- `ModelImportSettings` importa `Models/Skinned` como Generic e só lê animação dentro de `Animacoes`.

A fonte fica em `Tools/<Bicho>`: rig e poses em Python no Blender, FBX e textura direto em `Resources`, folhas de revisão em `Builds/<bicho>`. Refaça com `tudo.sh` da pasta (`Tools/Goblin`, `Tools/Bugio`, `Tools/Flamirubu`, `Tools/Mapinguari`, `Tools/Troll`, `Tools/Ipupiara`); o morcego, com `Tools/Andira/andira.py`.

### Chefe
`BossMind` substitui a mente comum: com `EnemyBrain.Mind` preenchido, `Update` só chama `Think(dt)`, que devolve a velocidade em m/s; `Staggers` diz se o atordoamento pega. A mente avisa cada golpe com `EnemyBrain.WindUp` e `EnemyBrain.WindDown`. `MapinguariMind` escolhe os golpes na tabela `MapinguariFight` e mede o acerto pela lâmina de verdade. Tira no mínimo 300 por espadada (`MapinguariFight.SwordLeast`) e 30 por segundo no raio (`MapinguariFight.RayPerSecond`). A vida dele aparece no alto da tela, não sobre a cabeça.

O **Ipupiara** acrescenta o que falta a um chefe que não é gente. Imite-o para bicho grande, comprido ou que se esconde:
- `BossMind.Carries`: a própria mente leva o corpo (nadar, mergulhar na areia, saltar para fora) e `EnemyBrain` não o move nem o puxa para baixo. O `CharacterController` só fica ligado em pé.
- `BossMind.Buried`: ninguém o vê; a trava de mira, a barra e a esquiva o ignoram (`EnemyBrain.IsBuried`). Barra do alto: `BossMind.Title` e `Fighting`.
- Corpo comprido não cabe em uma cápsula: os colisores de ferir são **gatilhos** presos aos ossos (`IpupiaraActor.Body`). Golpe e flecha do herói os acham; câmera e passos passam por eles. O objeto fica na camada 2, como o herói. Quem empurra o herói para fora do corpo é a mente (`Shove`).
- Acerto medido por onde dentes e cauda passaram de verdade entre dois quadros (`Sweep`), com `PrismBeams.Gap`. Quem salta escapa.
- As patas procuram o chão por cinemática inversa, a cauda atrasa por molas e a cabeça segue o herói: tudo por cima do clipe, em `LateUpdate`.
- Areia, água e furos no chão são do `SandBlast`, com o `BlowDust` em `_Whole` (nuvem grande some sem virar estrela) e `_Soft` (não corta reto no chão); quem joga o herói para o alto chama `PlayerMotor.Throw`.
- Golpe não tira o herói da arena: `Fling` vira o empurrão para dentro quando ele cairia fora dela.
- A pegada é desenhada pelo `SandHeap.shader` (sola, dedos, garras e borda, com profundidade), sobre uma folha lisa que o `SandBlast.Print` assenta no chão.
- Morto, desaba como castelo de areia (`_Dissolve` e `_Floor` do `Ipupiara.shader`): os vértices escorrem para o chão. Furar a pele com `clip` mostrava o contorno preto por dentro.
- O sulco do `SandBlast.Plough` nunca volta sobre si nem dobra mais apertado que a própria largura: a folha se viraria do avesso, em tiras escuras.
- Todo monte nasce e acaba em rampa (`Taper`), e buraco novo engole os montes e sulcos que estavam ali (`Swallow`): sem isso sobram paredões e abas soltas.
- Ruído fino em shader longe da origem: `ZxNoise` perde o grão e vira risca; use o `Loose` do `SandHeap.shader`.

### Presas e barra
`LootDropper.OnKilled` ouve `EnemyBrain.Killed`: soma pontos, sorteia equipamento (`ItemDropTable.BaseChance`: 8% + 3% por tier, +17% nos grandes), larga a arma e os materiais de `LootDropper.PartsFor`. A barra (`GameHud.DrawEnemies`) aparece a até 40 m, com o bicho ciente ou travado, na altura `BarHeight` e na cor `Palette.ForTier`.

## Receitas

### Criatura nova, do começo ao fim
Imite o Flamirubu (família inteira, um golpe, bando, dia e noite).
1. Nome e motivo brasileiro em [Lore.md, seção 12](../Lore.md); comportamento no GDD, seção 8.
2. `Domain/Enemies.cs`: valor no fim de `EnemyFamily`; linhas nas tabelas de vida e ataque; `ScalePoints`, `FamilyName` e, se for grande, `ItemDropTable.BaseChance`.
3. `Domain/<Bicho>Sites.cs`: classe do lugar (`Id`, `U`, `V`, `Count`, `Tier`), `Of(região)`, `IsOut` se tem hora. Precisa de clareira? Reserve em `Domain/Regions/Scatter.cs`, como `BugioTroopSite.Clearing`.
4. Teste em `Tests/EditMode`, como `FlamirubuTests`: força entre os vizinhos, lugares válidos, hora.
5. Modelo, textura e clipes em `Tools/<Bicho>`. Mínimo: parado, andar, correr, notar, ataque, ferido, atordoado, dormir (se dorme) e morrer.
6. `Runtime/Characters/<Bicho>Actor.cs` e `<Bicho>Voice.cs`, a partir de `FlamirubuActor` e `FlamirubuVoice`.
7. Ramo da família em `EnemyBrain.Setup` (velocidade, alcance, preparo, `BarHeight`). Sem arma para largar, inclua a família em `EnemyBrain.Unarmed`.
8. `Runtime/Gameplay/<Bando>.cs` com `Build` e `Spawn`, como `FlamirubuFlock`; chamada em `RegionWorld.Awake`, junto das outras e antes de `JourneyKeeper.Attach`.
9. Presa: material em `MaterialCatalog` (`Domain/Materials.cs`), figura em `GatheredGoods`, linha em `LootDropper.PartsFor`.
10. Captura própria (`FlamirubuCapture`) com manual em `capturas/` e a marca na tabela do `AGENTS.md`; ver [capturas-e-testes](capturas-e-testes.md).
11. Registro em `Tools/Biblioteca/lista.py` e `Tools/Biblioteca/fotos.py`: a conferência não acha criatura sozinha.

### Animal manso (vaca, cavalo)
Não é `EnemyBrain`: não tem vida, tier, golpe nem presa, e nada o fere. Imite o curral.
1. O que ele faz fica no domínio, sem Unity: `Domain/CattleMind.cs` (`Step(dt, hora, herói, bando)`), com teste que corre dias inteiros (`CorralTests`).
2. O corpo é `TameAnimal.Stand(modelo, clipes, objeto)`: a cada quadro o dono diz `Rest`, `Want(clipe, peso)`, `Loop` ou `At`, `Look` e, por último, `Show`. Cor por `Dye`, tamanho pela escala.
3. O lugar e o bando ficam em um componente de `Runtime/Gameplay` (`CorralHerd`), chamado em `RegionWorld.Awake` antes de `VillageLife.Build`; quem anda entra em `Skip` de `VillagePaths` e em `WalkersInGrass`.
4. O colisor é uma cápsula deitada com `Rigidbody` cinemático e `NoHolds`. Bicho cinemático empurra o herói para dentro das coisas: ele para antes de encostar.
5. O passo do clipe segue os metros andados, e girar no lugar também anda o clipe.
6. Nada de laço curto repetido: ele lê como robô. O cavalo é o exemplo: `Domain/HorseMind.cs` escolhe gestos raros e nunca iguais em seguida (`HorseTests`), `TameAnimal.Attend` leva cabeça, pescoço e orelhas até o herói, com a cabeça à frente, e `TameAnimal.Eased` suaviza a troca. Gesto começa e termina na pose neutra; laço só se deixa num instante calmo (`CALMO` em `Tools/Curral/cur_cavalo.py`, igual a `StandCalm` e `EatCalm`). Medir casco e emenda: `Tools/Curral/cur_mede.py`.

### Animal que anda e brinca com o herói (Sereno)
O cachorro do acampamento segue a receita do animal manso, com quatro diferenças. Imite-o para bicho de companhia.
1. A mente (`Domain/DogMind.cs`) é dona do lugar e do passo e pede o chão por `IDogGround`: no jogo, a malha de navegação do acampamento (`CampDog`); no teste (`DogTests`), um campo aberto. As durações dos clipes no teste são as de `Tools/Cachorro/cao_gestos.py`.
2. Mudar de postura (em pé, sentado, deitado, dormindo) só pelo clipe que faz isso: `DogMind` põe a tarefa na fila e ela mesma escolhe a passagem. Não chame `Want` direto.
3. O que nunca pode se repetir igual (rabo, ofego, piscada, olhar para cima) fica em `DogBody`, por cima do clipe, com `Joy` e `Pant` de 0 a 1.
4. Ele está na camada 2 (`Ignore Raycast`): câmera, flecha e malha de navegação o ignoram, mas o herói não o atravessa. Por isso não precisa de `Skip` em `VillagePaths`; o toldo dele (`CampDog.Roof`), sim.
5. Tecla de uso: o carinho é o próprio `CampDog` e o graveto é `DogStick`, os dois `Interactable` por proximidade; a mão do herói é `GatherMotion.Stroke`. Os dois ficam fora do gesto de pegar comum em `PrototypeWorld`.
6. Ele nunca pisa diante da tenda da Chiquinha, onde a câmera gira na troca de cabelo: `DogMind.Outside` segura o corpo a 3,4 m de `Encampment.BraidShow` e `DogMind.Clear` recusa graveto ali. Lugar novo dele entra em `Places` e o teste confere.
7. Carinho: a mão nunca entra no pelo. `GatherMotion.Stroke` dá o tempo e a inclinação do corpo, e `PalmOnFur.Lay` lê a malha do bicho a cada quadro, apoia a palma e deita os dedos; não mire um ponto fixo com o pulso. A palma alcança 0,90 m à frente do herói. Em pé, o bicho senta a `DogMind.Arm` dele; deitado, a mão vai ao ponto mais próximo entre testa, nuca e costas (`CampDog.Touch`) e a tecla só aparece se ela chega lá. A altura do calçado entra depois (`HeelLift.Raises`) e já é descontada. Medir: `-zxsereno -zxparte mao` (`FurGauge`). Dois usos lado a lado (cachorro deitado e graveto): quem não serve naquele momento zera o próprio `Range` (`CampDog.AtHand`), senão o mais perto do centro rouba a tecla.
8. Quem anda vira em arco (`DogMind.Turn`): girar depressa com o clipe de andar arrasta o pé que apoia; de lado, só devagar (0,32 m/s). Girando ao lado de alguém, ele se afasta (`DogMind.Shun`).
9. Canto, cama ou toldo no acampamento fica longe do ponto onde a jornada nova começa (`spawn` em `vale_inicial.json`): rode `RegionWorldTests.EntranceIsSafe`.

### Bando novo de uma criatura que existe
1. Acrescente a linha na lista do `*Sites.cs`, em `u, v` (converta as `cds` do dono com `WorldCoords`).
2. Respeite o lugar da espécie: Bugio só em mata fechada; Geleca e Flamirubu na margem (`TryShore`); acampamento de goblins com 5 ou mais, um arqueiro e uma só entrada (`CampGround`).
3. Rode os testes de lugar: `BugioStaffTests`, `FlamirubuTests`, `RegionTests`, `DomainTests`.
4. Acampamento muda relevo, plantio e pedras: repinte o mapa com `python Tools/Mapa/pintar_mapa.py vale_inicial`.
5. O número de `Group` sai da ordem na lista; confira que não encosta em outro (ver "Em aberto"). Goblins do vale a partir de 1, do sul a partir de 20 (`GoblinCampSites.GroupsAfter`); 40 trolls, 41 ruína; flamirubus do sul a partir de 80 (`FlamirubuSites.FirstGroupOf`).
6. No sul: `GoblinCamp.KeepAshore` impede goblin e bugio de seguir o herói pelo fundo do mar; geleca de rio leva `Bank` e só vive em água doce de margem suave; bando em mata fechada tem o chão limpo por `Scatterer.ReservesOf` (`Tread`).
7. Captura que conta bichos filtra pela região: `RegionWorld.At(posição) == world`.

### Golpe novo
- **Bicho comum**: clipe novo no `Tools/<Bicho>`; entrada no enum `Motion` e na lista de arquivos do `*Actor`, na mesma posição; escolha em quem ouve `Attacked`. O contato do clipe precisa cair no fim do preparo de `EnemyBrain.Setup`.
- **Bugio**: valor em `StaffForm`, linha em `BugioStaff` (duração, avanço, `StaffContact` com instante, alcance, arco e força), regra em `BugioStaff.Suits` e o clipe em `Tools/Bugio/bug_anima.py` com os mesmos tempos. `BugioStaffTests` confere.
- **Mapinguari**: valor em `GiantMove`, linha `GiantBlow` em `MapinguariFight`, clipe em `Tools/Mapinguari/map_anima.py`. `MapinguariTests` confere aviso e alcance.
- **Ipupiara**: valor em `DeepMove` (e em `DeepPlan`, se for escolha nova), linha em `IpupiaraFight`, clipe em `Tools/Ipupiara/ipu_anima.py` com os mesmos tempos, nome na lista de arquivos do `IpupiaraActor`. `IpupiaraTests` confere.
- Golpe que bate no chão: poeira com `GroundBlow.Strike`, como em `BugioActor` e `TrollActor`.

### Tier novo
Quase nunca é o caso: para um bicho mais forte, mude o `Tier` do lugar. Um quinto valor em `EnemyTier` exige as listas de vida e ataque de todas as famílias, `WeaponTierOf`, `TierName`, os limites de `WorldLevel`, `Dye` de cada `*Actor`, `Palette.ForTier` e as capturas de tiers. O tier é comparado e indexado como número: só no fim, e só com pedido do dono.

## Não faça
- Não use `CharacterRig` nem `CharacterAnimator` em criatura nova: é o caminho dos inimigos antigos da ilha (`PrototypeWorld.Enemy`).
- Não decida golpe, alvo ou hora de bater no `*Actor`.
- Não apague o objeto na morte: a Lua de Sangue e a jornada precisam dele.
- Não deixe nascer cérebro sem corpo: sem modelo, `TrollDen.Spawn` avisa no log e devolve nulo.
- Não faça o bicho aparecer ou sumir de repente à vista: a Geleca escorre para o chão, o Flamirubu voa.
- Não mude tempo ou avanço de clipe do Bugio só no Blender, nem só no C#.
- Não ligue `AndiraSwarm.Quiet` à força no jogo; é só de captura e teste (`QuietBats`).

## Conferir
- Edit Mode: `CorralTests`, `HorseTests`, `DogTests`, `DomainTests`, `BugioStaffTests`, `FlamirubuTests`, `TrollTests`, `MapinguariTests`, `IpupiaraTests`, `AndiraTests`.
- Play Mode: `GoblinFlowTests`, `EnemyCrowdTests`, `TrollFlowTests`, `LockOnTests`, `StoneSwordTests`, `HookTests` (Lua de Sangue).
- Captura do bicho (manual em `capturas/<marca>.md`): `-zxcurral`, `-zxsereno`, `-zxgoblin`, `-zxcamp`, `-zxbugio`, `-zxslime`, `-zxflamirubu`, `-zxandira`, `-zxtroll`, `-zxmapinguari`, `-zxipupiara`; e `-zxtrava` para a mira.
- Olhe: os quatro tiers lado a lado se distinguem; o quadro do contato coincide com a perda de vida; o pé não escorrega; o corpo vira pó sem afundar; de noite, dorme ou sumiu; o traço não vira mancha preta de longe.

## Em aberto
- **Três vezes de golpear** convivem. `TakesTurns`, com `KeepApart` e `BlowRoom`, está escrito como opção de qualquer corpo, mas só o Troll o liga.
- **Quantos batem juntos**: `MayPress` deixa 2 pressionarem; a captura `-zxcamp` só reprova mais de 3 golpes ao mesmo tempo.
- **Onde ficam os números**: Bugio, Mapinguari e Andirá têm tabela no domínio; Goblin, Geleca, Flamirubu e Troll têm velocidade, alcance e preparo dentro de `EnemyBrain.Setup`. A [arquitetura](arquitetura.md) pede domínio.
- **Números de `Group`** são literais: acampamentos 1 a 3, Trolls 40, ruína 41, Flamirubus a partir de 60 (`FlamirubuSites.FirstGroup`). Não há lista central.
- **Andirás** ficam fora de `EnemyBrain`: não contam no `WorldLevel`, não passam por `EnemyBrain.Killed` e voltam na noite seguinte, não na Lua de Sangue.
- **Missão de goblins** reconhece o bicho pelo componente `GoblinActor` (`VillageLife.OnKilled`), não por `EnemyFamily`. Missão com outra família precisa de ramo novo.
- **Famílias sem corpo**: `Scout`, `Elite`, `Giant`, `Golem` e `Sentinel` têm números, mas ninguém as cria; `Grunt`, `Brute` e `Agile` só existem na ilha.
- **Poeira de impacto**: `GroundBlow` (Bugio e Troll) e `LooseProps.Dust` com `Effects.Flash` (Mapinguari).
