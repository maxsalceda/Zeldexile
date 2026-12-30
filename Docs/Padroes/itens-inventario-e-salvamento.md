# Itens, inventário e salvamento: padrão de implementação

Leia antes de criar ou mudar arma, roupa, frasco, material, item único, algo que se pega do chão, a mochila ou qualquer estado que precise voltar na jornada salva.

## Regras
1. Declare todo item em um catálogo de `Scripts/Domain` (`WeaponCatalog`, `ArmorCatalog`, `Uniques`, `FlaskCatalog`, `MaterialCatalog`): é deles que `ItemDirectory` tira o nome de drop, o console e o documento do dono.
2. Só ponha no jogo roupa que tem modelo, peça por peça: peça sem modelo leva nome `null` em `ArmorSetDefinition` e deixa de existir (`ArmorSetDefinition.Has`).
3. Mantenha uma arma por modelo em `WeaponCatalog.All`: o que muda entre duas espadas iguais é força e atributos, não outra entrada.
4. Dê a cada arma única um modelo só dela; ela nunca reaproveita uma definição de `WeaponCatalog.All`.
5. Nunca renomeie nem reaproveite um id de item, `StatId`, `ArmorSlot`, tipo de criatura ou nome de baú: a jornada guarda pelo nome.
6. Escreva o id em minúsculas, sem acento, com `_` entre palavras; o nome que o jogador lê vai em português com acentos.
7. Nada entra na mochila sem a tecla F (`Interactable.Interact`): item no chão espera parado.
8. Confira o retorno de `PlayerCharacter.GiveWeapon`, `GiveArmor`, `GiveFlask` e `AddMaterial`: eles devolvem `false` com a mochila cheia. O que foi dado, e não pego do chão, vai para os pés do herói com `PlayerCharacter.LeaveAhead`.
9. Entregue e tire item só pelos métodos de `PlayerCharacter`; não escreva direto em `Wardrobe`, `Flasks`, `Materials` ou `Gear`, porque eles avisam a tela (`Changed`) e cuidam do espaço.
10. Um item único não se cria, não se melhora e só existe uma vez por jornada (`ItemForge.Raise` recusa; `PlayerCharacter.UniquesFound` lembra).
11. Loja não vende arma nem cura; frasco também não se vende (`Trade`, `FlaskCatalog`).
12. Não desenhe ícone: a figura do inventário é a foto do próprio modelo (`GearStudio.Icon`).
13. Não edite `Docs/Itens-do-jogo.html` nem o PDF à mão: o build os refaz quando a lista muda.
14. Campo novo de jornada tem de valer "jornada antiga" quando falta: `""`, lista vazia, `0` ou `-1`. Só mude `JourneyData.CurrentVersion` se um campo que já existia mudar de sentido.
15. Nome novo com referência brasileira ganha linha na seção 12 da [Lore](../Lore.md), com o motivo.
16. Nada no jogo (placa, morador, mapa, missão) anuncia o que está em `HiddenSites` ou `SwordInStone`.

## Como funciona

### Do catálogo ao documento
- `ItemDirectory` lê os cinco catálogos na construção estática e acrescenta flechas e guizos. Cada `ItemEntry` tem `Drop`, `Shelf` (seção), `Only` (de qual herói), `Kind` e `Make()`, que devolve um `DroppedItem`.
- Nome de drop: `ItemDirectory.Plain(nome)`, sem acento, minúsculo, com `_` e sem de, da, do, das, dos. Traje exclusivo ganha `_<herói>`. De quem é cada traje: `ItemDirectory.OnlyFor`.
- `ItemDirectory.Signature` resume a lista. No build, `ItemCatalogue.Follow` a compara com a do HTML; se mudou, abre o jogo com `-zxitens` e refaz tudo. No `build.log`, procure `[itens] documento atualizado`; `[itens] FALHOU` se conserta antes de encerrar.
- No jogo, F8 e `item <drop> <quantidade>` (`DevConsole`) dão qualquer item; `-zxarma <drop>` e `-zxroupa <conjunto>` vestem em qualquer captura.

### Os catálogos
| Catálogo | Definição → peça | Limites |
|---|---|---|
| `WeaponCatalog` | `WeaponDefinition` → `WeaponInstance` | `Tier` 0 a 4; `ById` ainda conhece todos os tiers antigos, `All` só o que existe hoje |
| `ArmorCatalog` | `ArmorSetDefinition` → `ArmorPiece` | nível 0 a 4; bônus do conjunto com 3 peças no nível 2 |
| `FlaskCatalog` | `FlaskDefinition` → `FlaskItem` | nível 0 a 3; enche só em uso |
| `MaterialCatalog` | `MaterialDefinition`, contado | cura em quartos de coração, preço em solares |
| `Uniques` | `UniqueDefinition` → `Forge()` | atributos fixos |

As listas por peça de roupa (nomes e preços) seguem a ordem do enum `ArmorSlot`: `Head`, `Body`, `Legs`, `Hands`, `Feet`. Preço 0 quer dizer que não se vende.

### Raridade
- `ItemRarity`: comum (nenhum atributo sorteado), mágico (1 ou 2), raro (4 a 6), único (fixos). A cor sai de `LootBeam.ColorOf`.
- Os atributos sorteáveis são a tabela `ItemForge.Lines`: atributo, mínimo, máximo, quanto cresce, em que tipos de item cai, epíteto e qualidade. Arma e roupa têm também um atributo de base (`InherentTraits.Of`).
- O texto do cartão sai de `StatBlock.Describe`; o efeito, de quem lê o `StatBlock` do herói depois de `PlayerCharacter.Recalculate`.
- Melhorar (`ItemCraft`, `PlayerCharacter.Raise`) gasta `lasca_ferrugem` e, para raro, `ambar`.

### Mochila
- `BagLayout`: 10 colunas por 5 linhas, 50 espaços. Cada coisa fica onde foi solta; só a que acaba de entrar procura o primeiro espaço livre; a peça trocada vai para o espaço da que entrou. As flechas ocupam um espaço só (`ArrowPile`), e um material também, qualquer que seja a quantidade.
- `GearInventory` ainda limita as armas por bolsa: armas de 6 a 16, arcos de 4 a 10, escudos de 3 a 14, aumentadas com guizos. Valem os dois limites.
- O que está em uso não ocupa espaço. `PlayerCharacter.BagCells` devolve as células já acertadas; `MoveInBag` move; `HasRoom` pergunta.
- Jornada antiga com mais de 50 coisas não perde nada: o excesso fica depois do último espaço e nada entra até sobrar lugar.
- Tela: `UI/GameHud.Gear.cs`, só desenha e chama `PlayerCharacter`. As caixas dela repetem as medidas de `Tools/Inventario/pintar.sh`: mudou uma, mude a outra.

### No chão
- `Interactable` dá `Prompt`, `Interact` e `Range` (2,6 m). `PlayerInteractor` escolhe quem está sob a mira e, sem ninguém, o mais próximo.
- Criar: `WeaponPickup.Spawn`, `ArmorPickup.Spawn`, `FlaskPickup.Spawn`, `MaterialPickup.Spawn`, ou `LootDropper.Place` para um `DroppedItem` qualquer. Uma tecla pega todos os materiais a até 1,8 m.
- Arma e material caem e boiam com `GroundDrop`; roupa e frasco nascem já apoiados no chão.
- Criatura morta: `LootDropper` ouve `EnemyBrain.Killed`, põe as partes de `PartsFor` e sorteia em `ItemDropTable`. Corpo que guarda a presa até sumir usa `EnemyBrain.Spoils` (troll).
- Baú de prêmio: `TrialChest.Place`; frasco dentro dele, pelo nome do baú em `TrialChest.Flasks`.

### Jornada
- `JourneyData` (dados puros, só campos públicos, lidos por `JsonUtility`) → `JourneyFile` (grava o arquivo jornada.json e guarda o anterior) → `JourneyKeeper` (quando gravar e como devolver).
- A parte do herói está em `PlayerCharacter.Save` e `PlayerCharacter.Restore` (`PlayerCharacter.Save.cs`), devolvida antes de as criaturas nascerem. O resto passa por `JourneyKeeper.Collect` e `JourneyKeeper.Resume`, com o vale pronto.
- Cada tipo salvo tem `Of(coisa)` e `Back()`. `Back()` devolve `null` quando não conhece o id, e quem chama ignora: é assim que item aposentado some sem quebrar a jornada.
- Lugar salvo é em `cds`, e `Closest` aceita que ele tenha andado até 4 m.
- Grava sozinho a cada 150 s sem perigo por perto e logo depois de `JourneyKeeper.Ask`. Quando, onde e o que guarda: [Salvamento](../Salvamento.md).

## Receitas

### Acrescentar um material
1. Linha em `MaterialCatalog.All` (`Materials.cs`) com id, nome, `MaterialCategory`, cura, preço e efeito. Imite `gota_de_geleca`.
2. Aparência em `GatheredGoods.cs`, que escolhe pela `MaterialCategory`. **Sem ramo próprio não há erro, sai a figura errada**:
   - parte de monstro: `case` em `Trophy`, em centímetros; minério, carne e bichinho têm escolha parecida em `Mineral`, `Food` e `Critter`;
   - erva: `Herbs` desenha sempre a mesma planta, com a cor da flor tirada do efeito; coisa que não é flor precisa de um ramo por id no começo dele;
   - fruta: só com modelo, na tabela de `Tools/Frutas/frutas_exporta.py`; sem ele vira escama de dragão, e `EveryFruitHasAModelOfItsOwnSize` falha.
3. De onde vem:
   - criatura: `LootDropper.PartsFor`;
   - **sempre no mesmo lugar do vale**: `RegionWorld.SpawnPickup`, com id único que não muda. Só ela lembra na jornada o que foi colhido e repõe na Lua de Sangue. Num lugar de rua, use o ajudante `Fruit` de `Wayside.Place`, que serve para qualquer material;
   - largado durante o jogo: `MaterialPickup.Spawn`. Não o use para o que nasce com o vale: voltaria a cada vez que a jornada abre.
4. Lore, se o nome pedir. Teste em `DomainTests` se ele trouxer regra nova.
5. Capturas `-zxitens` e `-zxequip`.

### Acrescentar um frasco
1. Linha em `FlaskCatalog.All` (`Flasks.cs`): forma (`FlaskShape`), vida, mana, segundos, goles e nota. Imite `cabaca_mel`.
2. Cor do líquido: `case` novo em `FlaskArt.Liquid`. Sem ele, sai a cor do guaraná, sem erro nenhum.
3. Onde se acha: o sorteio usa `FlaskCatalog`; para um lugar certo, nome do baú em `TrialChest.Flasks`.
4. `FlaskTests` e `FlaskFlowTests` (`EveryFlaskHasItsModel`); capturas `-zxequip` e `-zxhud`.

### Acrescentar uma arma (lado dos dados)
1. Modelo primeiro: `Resources/Models/Props/<id>.bytes`, cabo na origem e ponta em +Z, em metros. Imite `Tools/Anahi/arara/ara_cajado.py`.
2. `WeaponDefinition` com `modelled: true` em `WeaponCatalog`, dentro de `All`. Imite `WeaponCatalog.MacawStaff`. `TravelGear.For` lê o arquivo pelo id e avisa no log se ele faltar.
3. Confira `WeaponDefinition.OnBack`: arma de duas mãos fica nas costas.
4. Golpe, dano e pose: [combate-e-armas](combate-e-armas.md).

### Acrescentar um traje (lado dos dados)
1. Modelo de cada peça, para cada herói que a usa: [herois-e-roupas](herois-e-roupas.md). `KayaBody.Outfit` procura `<herói>_<conjunto>` em `Resources/Models/Skinned`.
2. `ArmorSetDefinition` em `ArmorCatalog`, com `null` no nome de cada peça sem modelo. Imite `ArmorCatalog.CoralTree`; macacão usa `jumpsuit`, como `ArmorCatalog.BlueMacaw`.
3. Só um herói tem o modelo? Acrescente em `ItemDirectory.OnlyFor`.
4. Como se consegue: loja (`Ware.Piece` e preço no conjunto), missão, criatura ou esconderijo (`HiddenSites`).

### Acrescentar um item único
1. Pergunte ao dono os atributos: ele os define.
2. Linha em `Uniques.All` com `Arm`, `Cloth`, `Bottle` ou `Treasure`. `Treasure` espera em um lugar e nunca cai de criatura.
3. Arma: `WeaponDefinition` própria, fora de `WeaponCatalog.All` e dentro de `ById`, com modelo próprio. Imite `WeaponCatalog.SunOath`.
4. `StatId` novo: `case` em `StatBlock.Describe` e quem o aplique.
5. Lore, seção 12; `UniqueItemTests`.

### Acrescentar um tipo novo de item
1. Catálogo e peça em `Scripts/Domain`; leitura em `ItemDirectory`; campo em `DroppedItem`.
2. Entrega em `PlayerCharacter` com `Room`, a coisa em `Carried` (`PlayerCharacter.Bag.cs`) e o caso em `LeaveAhead`.
3. Coletável próprio, figura em `GearStudio.Icon`, cartão em `GameHud.Gear.cs`.
4. Tipo salvo com `Of` e `Back` e o espaço da mochila (imite `arrowsAt`).

### Aposentar um item
1. Tire-o da lista `All`. Peça de roupa: nome `null`. Id de arma antiga continua em `WeaponCatalog.ById`.
2. Não use o id para outra coisa. Escreva em `JourneyTests` o que uma jornada antiga recebe no lugar.

### Acrescentar um estado que precisa ser salvo
1. Campo público em `JourneyData` (`Journey.cs`), com o valor de "jornada antiga" por padrão. Imite `hidden` (lista de ids) ou `fruitDay` (número guardado com +1, para 0 ser "nunca").
2. Preencha em `JourneyKeeper.Collect` e devolva em `JourneyKeeper.Resume`. Se for do herói, em `PlayerCharacter.Save` e `Restore`.
3. Devolva sem repetir o acontecimento: um método próprio, como `TrialChest.StayOpen` ou `StoneSword.StayEmpty`, sem som, prêmio nem aviso.
4. Momento importante? Faça `JourneyKeeper` ouvir o evento em `Listen` e chamar `Ask`.
5. Teste em `JourneyTests` e `JourneyFlowTests`, inclusive com o campo faltando. Linha na tabela de [Salvamento](../Salvamento.md).
6. `-zxsalvar -zxparte guardar` e, com a mesma foto, `-zxparte voltar`.

## Não faça
- Não salve índice de lista nem número de enum: a ordem muda. Use o id ou o nome (`Saved.TryName`).
- Não cobre nem retire algo antes de saber se a entrega cabe. `Conversation.Buy` pergunta `HasRoom` primeiro: faça igual.
- Não dê por certo que comprar ou achar equipa: roupa só se veste se houver lugar, e arma achada só ocupa mão vazia.
- Não use `ClothingArt` para roupa nova: são as formas antigas, hoje só reserva quando falta modelo.
- Não recrie as armas únicas aposentadas por conta própria: elas esperam modelo na Lore, seção 12.
- Não ligue `PlayerCharacter.Bottomless` no jogo: é só para captura que põe todos os itens na mochila.
- Não teste gravação na jornada do jogador: a captura usa a pasta `<foto>-jornada`.
- Não escreva "melhor item" ou preço em um componente: número de item mora no catálogo.

## Conferir
- Domínio: `ItemDirectoryTests`, `DomainTests`, `FlaskTests`, `JourneyTests`, `HiddenSitesTests`.
- Play Mode: `InventoryFlowTests` (`TheBagHoldsFiftyThings`, `TheArrowsAreInTheBag`), `PickupFlowTests`, `FlaskFlowTests`, `UniqueItemTests`, `JourneyFlowTests`, `HiddenOutfitTests`, `StoneSwordTests`.
- `-zxitens`: cada foto mostra o item inteiro e certo; falha com foto vazia, roupa sem modelo ou duas armas de malha igual.
- `-zxequip`: figuras presentes logo ao abrir, cartão com texto legível e item no espaço em que foi solto.
- `-zxcamp`: item parado no chão até o F. `-zxsalvar`: tudo volta igual em outro processo. `-zxescondido`: esconderijos.
- Só mudou o modelo de um item que já existia: rode `Tools/Itens/refaz.sh` à mão, porque o build não percebe.

## Em aberto
- **Limite da mochila.** O código de 29/12/2026 limita a 50 espaços (`BagLayout.Size`); [Salvamento](../Salvamento.md) ainda diz que "a mochila não tem limite de roupas". O código é o mais novo, e o inventário estava sendo refeito por outra sessão quando esta ficha foi escrita: confirme `BagLayout.cs` e `PlayerCharacter.Bag.cs` antes de mexer.
- **Guardar o que está em uso com a mochila cheia.** `PlayerCharacter.Unequip` por arma confere o espaço; por `GearKind`, não. `AddArrows` também não confere, e as flechas podem ser a 51ª coisa.
- **Bolsas de arma e espaços.** Os dois limites convivem; não há decisão escrita sobre manter as bolsas.
- **Jura de Guaraci.** Está em `Uniques.All` sem atributo próprio, só com o que a classe dá; o dono ainda vai escolher os dela.
- **Atributos sem item.** Há `StatId` (como `LifeOnHit` e `ExtraArrows`) e a marca `WeaponDefinition.Anchor` que nenhum item de hoje traz; esperam as armas únicas aposentadas.
- **Lore atrasada.** A seção 12 cita a qualidade "ardente" e o epíteto "do Boitatá", que não estão mais em `ItemForge.Lines`.
- **Baú do herói.** `HeroChest` abre e fecha, mas não guarda nada, por decisão do dono até aqui.
