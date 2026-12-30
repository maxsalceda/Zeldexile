# Moradores, diálogos e missões: padrão de implementação

Leia antes de criar ou mudar morador, fala, missão, turno, posto, loja, cama de aluguel ou qualquer coisa que uma pessoa do vale faça.

## Regras
1. Ponha quem é, onde fica, o que diz, o que pede e o que vende em `Scripts/Domain` (`Villagers`, `Dialogues`, `QuestCatalog`, `Story`, `Trade`): `Runtime/World/Village` só mostra.
2. Nunca renomeie o id de um morador, de uma missão ou de um fato (`Story.Facts`, `QuestCatalog.Bell`): a jornada guarda pelo id.
3. Dê falas a todo morador em `Dialogues`: apresentação, manhã, tarde, noite, despedida e pelo menos dois assuntos; quem é contado pela lua (`VillagerDefinition.Counted`) tem também a fala de quem esqueceu.
4. Escreva as falas em português do Brasil, com acentos, curtas e no jeito da pessoa; não há voz gravada, só o murmúrio de `VillagerVoice`.
5. Marque a concordância com o herói como `{moço|moça}` (Kaya, Anahí) e o nome como `{nome}`; `Heroes.Fit` resolve. Só na fala: nome, função, pergunta de assunto, nome de missão e prêmio não levam escolha.
6. As duas formas de uma fala têm de dar o mesmo rosto: `Tone` lê as palavras, e `HeroWordsTests` falha se diferirem.
7. Ponha cada pessoa em um lugar só dela a cada hora, com sol e com chuva (`Post.Key`); a espera da chuva (`Shelter`) é coberta.
8. Todo morador dorme de madrugada (`Duty.Sleep` às 2 h) e está acordado às 11 h; o passo fica entre 0,8 e 1,6 m/s.
9. Mantenha o dia inteiro de uma pessoa dentro do mesmo povoado de `VillagePaths`: fora das caixas dele não há caminho.
10. Uma missão por morador: `QuestCatalog.Of` devolve só a primeira dele.
11. Loja vende roupa e flecha, e aluga cama; nunca arma nem cura.
12. Rosto é vivo e descansa de boca fechada; boca aberta fixa é defeito, não estilo.
13. Conversa só com quem está sob a mira (`Interactable.ByAim`); objeto continua por proximidade.
14. Não mude rosto, cabelo nem olhos do Jorge sem pedido: é a versão aprovada pelo dono.
15. Nenhuma fala, missão ou placa entrega o Mapinguari, a Jura de Guaraci ou os esconderijos dos trajes.
16. Nome novo prefere referência brasileira e ganha linha na seção 12 da [Lore](../Lore.md).

## Como funciona

### Quem é quem
- `Villagers.All` tem 22 pessoas. `VillagerDefinition`: id, nome, função, `Body` (modelo), `Cheer` (temperamento, -1 a 1), `Dye` (tinta da roupa ou nulo), `Voice` (altura da voz), `Pace` (m/s), `Shelter`, `Day`, `Counted` e `Nook` (canto de trocar de roupa).
- São 17 corpos; os que se repetem mudam a cor da roupa com `Dye`. Já reaproveitados: `tiao` (Inácio, Nonato, Firmino) e `cida` (Rosa, Zulmira, Benedita). `tico` e `cosme` são meninos. Os rostos estão na [biblioteca visual](../Biblioteca-visual.html), em "Heróis e moradores"; `jorge`, `matinta`, `justino`, `carmem`, `cosme` e `chiquinha` são únicos e não se repetem.
- `Counted` falso é só o Tico: ele não esquece o herói na Lua de Sangue.

### O dia
- `Day` é uma lista de `DayStop` em ordem de hora; o último atravessa a meia-noite. Com vários `Post` no trecho, a pessoa os reveza a cada `Post.Turn`. Uma hora do jogo é um minuto real.
- Um posto nasce de um destes:
  - `Post.In(casa, lugar, tarefa)`: lugar com nome dentro de uma casa, criado em `Buildings.Rooms.cs` por `Place`, `Yard` ou `Bed` e guardado em `Perches`.
  - `Post.By(ValleySiteKind, direita, frente, giro, tarefa, assento)`: metros a partir de um lugar de `ValleySites`.
  - `Post.Camp(peça, ...)`: o mesmo a partir de uma peça de `Encampment`, com teto e colcha.
  - `Post.OfTree(u, v, n)`: a enésima árvore de fruta perto do ponto.
- Banco tem 0,48 m de assento. Na lista, use os atalhos privados de `Villagers` (`In`, `Square`, `Camp`, `Roofed`, `Bed`).
- `Duty` é a tarefa. O que ela muda: clipe em `VillagerActor.Wanted`, ferramenta em `VillagerActor.Carry`, mãos em `VillagerActor.Hands.cs`, rosto em `VillagerFace.Work`.

### No mundo
- `VillageLife.Build` cria todos; só o `vale_inicial` tem moradores. `VillageLife.Current` é nulo fora dele.
- A cada momento, `VillageLife` decide o posto de cada um: a hora, a chuva (quem está em posto não `Covered` vai para o `Shelter`) e o perigo (criatura atenta a menos de 17 m encerra a conversa e manda correr para casa).
- `Duty.Chat` só vira conversa se houver outra pessoa em `Chat` a até uns 2,4 m; elas falam por turnos.
- Além de 132 m do herói a pessoa não é animada nem desenhada; volta a 118 m.
- `VillagePaths` calcula, ao abrir, uma malha de caminho por povoado (Vila, Ponte, Passo, Barqueiros, Fazenda, Acampamento), a partir dos mesmos colisores em que o herói anda. As caixas estão em `VillagePaths.Grounds`, em metros `u, v`:

| Povoado | U | V | Estradas que passam por ele |
|---|---|---|---|
| Vila | 289 a 425 | 175 a 319 | `circuito_principal`, `rua_da_vila`, `trilha_do_bosque`, `caminho_dos_sinos` |
| Ponte | 503 a 555 | 541 a 593 | `circuito_principal` |
| Passo | 73 a 119 | 575 a 621 | `trilha_oeste` |
| Barqueiros | 618 a 670 | 221 a 315 | `circuito_principal`, `trilha_da_margem_oeste` |
| Fazenda | 762 a 838 | 138 a 288 | `circuito_principal`, `estrada_da_fazenda` |
| Acampamento | 490 a 530 | 109 a 145 | `circuito_principal` |

- Dormir (`VillageLife.Sleep`) adianta o relógio, cura e enche os frascos.

### Corpo e rosto
- `VillagerActor.Build` lê `Resources/Models/Skinned/Moradores`: `<corpo>.fbx`, `<corpo>_cor.png` e `<corpo>_rosto.json`; quem trabalha com as mãos tem também `<corpo>_mao.json` e `<corpo>_rig.json`. O shader é `Villager.shader`.
- Os 15 movimentos são de todos: `clipes_moradores.fbx`, na ordem do enum `Motion`.
- `VillagerFace` tem sete formas e os olhos no shader. `Feel` é um humor que passa, `Work` é o que a tarefa faz ao rosto, `Hold` é só para captura.
- Só os cinco do acampamento inicial têm `VillagerJoints` (dedos, torções, panos) e peças na mão presas por conta. Os outros usam o clipe puro e as peças de `CampCraft.PropMesh`.
- O corpo `boiadeiro` (Rosalino) tem malha e pintura próprias em `Tools/Curral/rosalino` (46 mil triângulos, textura de 4096 x 2048 com o rosto de frente, como a do acampamento); refaz com `bash Tools/Curral/refaz.sh boiadeiro`, ou só a pintura com `bash Tools/Curral/rosalino/refaz.sh pinta`. A pintura do rosto está em `rosto.py`; olhos e boca, na tabela `G` de `Tools/Moradores/mor_rosto_vivo.py`. Ele usa o esqueleto completo dos cinco do acampamento (`MOR_RIG=boiadeiro` em `mor_corpo.py`, já posto no refaz): `<corpo>_mao.json` e `<corpo>_rig.json` são obrigatórios. **Sem os dois, o morador de pé fica parado com o braço estendido e segura as coisas com a mão aberta.** Beber sentado com dedos é `VillagerActor.Sip`; a mão no cinto, `Fidget` e `Waist` (medir a cintura do corpo novo).
- **Caminho antigo, não repita**: o corpo `chiquinha` é de uma peça só (corpo e roupa numa casca), vindo do Meshy com desenho, modelo e esqueleto: `sh Tools/Moradores/tudo.sh chiquinha`. Já nasce com o esqueleto completo. `reparos/chiquinha.py` põe os joelhos no lugar (o Meshy os pôs 14 cm à frente, por causa da saia; o certo é 3 cm à frente da linha entre quadril e tornozelo: em linha reta, o Unity não sabe para que lado a perna dobra) e separa o dedo médio do anelar, que vieram colados: sem isso, `mor_esqueleto.py` para com "sem dedos". `Esqueleto.canela` devolve às pernas a canela que a saia tomaria. **Corpo com esqueleto completo leva os campos armStretch e legStretch em 0.001 no `.fbx.meta`**, como os cinco do acampamento: com o padrão 0.05, o Unity estica os ossos e a canela salta até 40 graus num quadro. A sobrancelha pintada que deixa a pessoa brava se ergue com `sobrancelha`, na tabela `G` de `mor_rosto_vivo.py`.
- Como as faces e os corpos foram feitos, com as lições: [Regiao-Vale-Inicial](../Regiao-Vale-Inicial.md), seção "Moradores".

### A conversa
- F com a mira na pessoa → `VillageLife.Meet` → `Conversation` (regras) → `UI/GameHud.Talk.cs` (desenho). A câmera do retrato é `PortraitShot`.
- A primeira fala é `Intro`; depois, a da hora (5 h às 12 h manhã, até as 18 h tarde); depois da Lua de Sangue, `Forgot`.
- `Conversation.Menu` monta as respostas nesta ordem: missão, Maren (`Story.AnswerOf`, só depois da carta), loja, cama, serviço próprio (`Conversation.Services`), assuntos, despedida.
- `Conversation.Say` ajusta a fala ao herói e a escreve a 52 letras por segundo. Cada frase recebe o rosto que `Tone.Of` lê nela, a não ser que `Say` receba um `Mood`.

### Missões e história
- `QuestLog` guarda o estado: `Unknown`, `Active`, `Ready`, `Done`. `Bring` olha a mochila; `Defeat` conta só depois de aceita; `Witness` e `Bells` valem mesmo se feitas antes do pedido.
- Quem avisa o que aconteceu é `VillageLife`: `OnKilled` (hoje só goblin), `OnBell` (sino tocado) e `WatchTheLake` (batelão).
- Prêmio: solares, flechas, guizos e uma peça de roupa. Mochila cheia: a peça fica aos pés do herói.
- A busca por Maren é `Story`: fatos vistos em qualquer ordem, guardados junto dos avistamentos do `QuestLog`.
- Diário na tecla J. Quem foi visto, quem esqueceu, missões e guizos voltam na jornada por `JourneyKeeper`.

## Receitas

### Acrescentar um morador
1. Pessoa nova parte de um corpo base, com rosto, cabelo, roupa e cor dela: siga [personagens-humanos](personagens-humanos.md) (decisão do dono, 30/12/2026). `mor_corpo.py` e `Dye` são dos moradores antigos, de uma peça só.
2. `VillagerDefinition` em `Villagers.All`, com `Day`, `Shelter` e cama própria. Imite `rosa` (corpo tingido, na vila) ou `carmem` (acampamento).
   - Cama livre: procure as camas (`cama_1`, `cama_2`, `cama_3`) de `Buildings.Rooms.cs` que nenhum `Duty.Sleep` de `Villagers.cs` usa. Cama com dono não se aluga ao herói: se for a última da taberna, pergunte ao dono do projeto.
3. Falas em `Dialogues` e, se souber de Maren, resposta em `Story.AnswerOf` (dicionário `Answers`).
4. Nome na Lore e linha na tabela "Moradores" de [Regiao-Vale-Inicial](../Regiao-Vale-Inicial.md).
5. `VillagerDayTests`, depois `VillageFlowTests`; capturas `-zxmoradores -zxquem <id> -zxparte postos`, `rostos` e `retratos`.

### Acrescentar uma fala ou um assunto
1. Assunto: mais um par (pergunta, resposta) no fim do `DialogueDefinition` da pessoa. A pergunta é escrita como o herói falaria e sem `{}`.
2. Leia a resposta frase a frase: cada uma ganha um rosto. Palavra de tom novo pede uma entrada em `Tone` (lista `Signs`), nas duas formas, e um `TestCase` em `VillagerTests.cs`.
3. A ordem das listas de `Tone` conta: a primeira que casar vence.
4. `HeroWordsTests`. Se mudou de propósito uma fala que está na lista `Before` dele, mude a lista também.
5. `-zxmoradores -zxquem <id> -zxparte retratos` e `expressoes`: rosto combinando. A parte `conversa` **não** aceita `-zxquem`: fala só com Zefa, Hideo, Jurema, Bento e Raimundo. Para provar outra pessoa, acrescente o trecho dela em `VillagersCapture.cs`.

### Acrescentar uma missão
1. `QuestDefinition` em `QuestCatalog.All`, para um morador que ainda não pede nada. Seis textos: pedido, aceite, lembrete, agradecimento, depois e diário. Imite `pinhas_do_bugio` (trazer) ou `fogo_no_morro` (ver algo).
2. `Bring`: ids de `MaterialCatalog`. O diário diz onde achar.
3. `Defeat` de outra criatura: constante em `QuestCatalog` e o aviso dela em `VillageLife.OnKilled`. Só o primeiro item de `Needs` é comparado.
4. `Witness`: quem vê chama `QuestLog.Witnessed` com um id fixo; imite `WatchTheLake`.
5. Prêmio em roupa: só peça que existe (`ArmorSetDefinition.Has`).
6. `QuestTests`, `HeroWordsTests`, `JourneyFlowTests`; pedido e entrega na parte `conversa`, com o trecho da pessoa acrescentado (ver acima).

### Acrescentar um posto ou turno
1. O lugar existe? Procure o nome em `Buildings.Rooms.cs` ou meça a partir do lugar em `ValleySites` ou `Encampment`. Nome de lugar que não existe derruba a abertura do vale com `KeyNotFoundException`.
2. Lugar novo dentro de casa: `Place` (em pé ou assento), `Bed` (cama) ou `Yard` (fora), junto do móvel.
3. Lugar novo fora de casa e coberto: teto verdadeiro em `Post.Camp`. Dentro de casa, `banco_fora`, `porta`, `terreiro` e `prosa` contam como descobertos.
4. `DayStop` na ordem da hora, sem repetir lugar de outra pessoa.
5. `NobodyTakesThePlaceOfAnother`, `EveryChangeOfTheDayCanBeWalked` e `NobodyStandsInsideAThingOrInTheAir`; no acampamento, também `EveryPathCanBeWalked`.
6. `-zxmoradores -zxparte postos` e `manha`, `tarde` ou `noite`, conforme a hora.

### Morador que trabalha em um lugar novo
A ordem, juntando as fichas. Imite o Hideo na feira (`ValleySiteKind.Market`).
1. Povoado: o lugar, a cama e o abrigo precisam caber na mesma caixa da tabela de povoados.
2. Material ou mercadoria nova: [itens](itens-inventario-e-salvamento.md).
3. O lugar: "Lugar novo no vale" em [cenário](cenario-e-construcoes.md).
4. Os postos, com `Post.By` e um atalho privado como `Market`. Quem vende fica 0,8 m atrás do centro da banca, no giro dela: banca em (-3,4, -1,8) a 24 graus, Hideo em (-3,73, -2,53).
5. Morador, falas, missão e loja, nesta ordem, pelas receitas daqui.
6. Repinte o mapa; depois os testes e as capturas das três fichas.

### Acrescentar uma tarefa nova (`Duty`)
1. Valor no fim de `Duty`; duração em `Post.Turn` se fugir de 0,85 h.
2. Clipe em `VillagerActor.Wanted`; clipe novo entra em `Motion` e na lista `Files`, na mesma ordem.
3. Peça: malha em `CampCraft.Prop`; na mão por `VillagerActor.Carry` (clipe comum) ou por `VillagerActor.Hands.cs` (corpo com `<corpo>_mao.json`).
4. Rosto com `VillagerFace.Work`, ao lado das outras tarefas em `VillagerActor.cs`.
5. Trabalho sem ferramenta na mão (só os dedos): imite `Duty.Braid` (`VillagerActor.Braid`), que não tem peça à espera (`_bench` falso). A distância do que ela toca fica em `Encampment.BraidReach`, lida também por `CampCraft.BraiderGoods`. Quem trabalha virado para a entrada com uma peça alta na frente fica de três quartos (`BraidTurn`): de frente, a peça tapa o rosto. Saia rodada na cama: o morador entra na conta de `SleepingQuilt` em `VillagerActor.cs`, senão a saia fura a colcha.
6. `-zxatores -zxquem <id> -zxparte trabalho`, `boca` e `malha`, e depois `Tools/Moradores/atores_mede.py`.

### Acrescentar uma loja ou uma cama
1. `ShopDefinition` em `Trade.Shops`: morador, título, se compra, casa das camas (ou nulo) e mercadorias com `Ware.Quiver` e `Ware.Piece`. Imite `bento`.
2. Peça de roupa: preço no conjunto (`ArmorSetDefinition.Prices`); preço 0 é "não se vende".
3. Feixe maior nunca sai mais caro por flecha. Quem paga mais por parte de bicho e minério usa `Paying`.
4. Cama: preço em `Trade.BedPrice`, com o id da casa.
5. Serviço que só um faz (poção, conserto): `case` em `Conversation.Services`, preço em `Trade`. Cobre só depois de conferir solares e espaço.
6. Serviço que mostra o herói (o cabelo, com a Chiquinha): `Conversation.Sit` o leva para diante da tenda (`Encampment.BraidShow`), `HairShot` o filma, cada resposta experimenta (`PlayerCharacter.TryHair`), "Ficar assim." guarda (`Comb`) e qualquer outra saída desfaz. Só diante da tenda, e só para quem tem mais de um penteado (`Hairstyles.HasChoice`). Confira com `-zxpente`, com os dois heróis.
7. `TradeTests`; uma compra na parte `conversa`, com o trecho da pessoa acrescentado (ver acima).

## Não faça
- Não escreva fala, preço ou pergunta em `GameHud.Talk.cs`: ele só desenha.
- Não escreva só no masculino ("meu filho", "freguês"): `HeroWordsTests` tem a lista do que denuncia.
- Não cole duas pessoas no mesmo banco nem mude um móvel sem rodar `EveryChangeOfTheDayCanBeWalked`: um banco fora do lugar isola uma cama.
- Não ponha posto a poucos metros de outra pessoa em `Duty.Chat` esperando que conversem: as duas precisam estar em `Chat`.
- Não ponha objeto alto e sem colisor em cima de mesa sem registrá-lo em `CampCraft.Bouquets`: a câmera da conversa não o vê e o rosto fica tapado.
- Não troque o rosto dos cinco do acampamento pelo que veio do Meshy: o dono o rejeitou duas vezes.
- Não mude `Villager.shader` sem mudar `Tools/Moradores/retrato/morador.osl`: a bancada copia o olho e a boca dele.
- Não julgue rosto ou gesto por uma foto parada: olhe o ciclo inteiro em `-zxatores`.

## Conferir
- Domínio: `VillagerDayTests`, `TradeTests`, `EncampmentTests` e `QuestTests` (os quatro em `VillagerTests.cs`), `HeroWordsTests`.
- Play Mode: `VillageFlowTests`, `RegionWorldTests`, `JourneyFlowTests`.
- `-zxmoradores`: é longa; use `-zxparte` e `-zxquem`. Olhe se ninguém flutua, afunda no assento, fica na chuva ou descansa de boca aberta, e se o rosto aparece inteiro em `retratos`.
- `-zxatores`: junta, pé que escorrega, peça fora da mão, roupa furada. As partes estão em [zxatores](capturas/zxatores.md).
- Corpo novo ou reimportado: `VillagerAudit.Run` confere avatar e clipes no editor.
- Confira com os dois heróis (`-zxheroi anahi`) quando mexer em fala.

## Em aberto
- **Contagens antigas.** O [GDD](../GDD.md), seção 15, fala em 16 pessoas e 8 missões (22/12/2026). O código, mais novo, tem 22 e 13.
- **Mais de uma missão por pessoa.** O código e `EveryQuestCanBeAskedDoneAndThanked` só aceitam uma. Uma segunda pede mudar `QuestCatalog.Of`, `Conversation` e o teste; não há decisão do dono.
- **Dois jeitos de segurar peça.** `VillagerActor.Carry` (todos) e `VillagerActor.Hands.cs` (os cinco do acampamento). O segundo é o mais novo e exige `<corpo>_mao.json` e `<corpo>_rig.json`; os outros dez corpos não têm.
- **Ajustes por id.** Há medidas escritas para `matinta` dentro de `VillagerActor.Hands.cs` e respostas por id em `Conversation.Services`. É o que existe, não um modelo a espalhar.
- **Outra região com moradores.** `VillageLife` e `Post.By` só conhecem `vale_inicial`; não há padrão para uma segunda.
- **Nomes, preços e funções** do acampamento inicial ainda não foram comentados pelo dono.
