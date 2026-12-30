# Arquitetura: padrão de implementação

Leia antes de qualquer mudança em código. As outras fichas partem daqui.

## Regras
1. Ponha regra de jogo (número, tabela, sorteio, lista de lugares) em `Scripts/Domain`, que não enxerga a Unity (`noEngineReferences`), para poder testá-la sem abrir o jogo.
2. Ponha em `Scripts/Runtime` só o que mostra, move, toca ou lê o jogador; ele pergunta ao domínio, não repete o número.
3. Monte tudo por código: não há prefab no projeto e cena nenhuma se edita à mão. O vale nasce em `RegionWorld.Awake`.
4. Mundo fixo sai de semente (`RegionMath.Hash`, `RegionMath.Hash01`, `new System.Random(semente)`): toda execução precisa dar o mesmo vale. `UnityEngine.Random` só para o que acontece durante o jogo (voz, poeira, escolha de golpe).
5. Escreva nomes de código e comentários em inglês; nomes de `GameObject`, mensagens de log e tudo o que o jogador lê, em português do Brasil com acentos.
6. Comece cada classe com um `<summary>` que diz o que ela é e por quê; comente o motivo, nunca o óbvio.
7. Use o espaço de nomes da pasta: `Zeldexile.Domain`, `Zeldexile.Characters`, `Zeldexile.Combat`, `Zeldexile.Player`, `Zeldexile.UI`, `Zeldexile.Gameplay`, `Zeldexile.World` e os filhos dele.
8. Prefira `internal`; `public` só para o que outra montagem usa. Os testes de Play Mode enxergam o `internal` do Runtime; os de Edit Mode só enxergam o domínio, que por isso é `public`.
9. Classe grande vira `partial` por assunto (`GameHud.Vitals.cs`, `PlayerMotor.Dive.cs`), não uma classe nova que mexe nos campos da outra.
10. Registre em `RegionAssets.Own` toda malha, textura ou material criado para uma parte da região, para ser destruído com ela. Nunca registre o que vem de `Resources` nem malha guardada em cache.
11. Não renomeie ids (itens, missões, moradores, criaturas): as jornadas salvas guardam pelo nome. Ver [Salvamento](../Salvamento.md).
12. Coordenada dita pelo dono é `X, Y, Z, H` e passa por `WorldCoords`; nunca é o eixo da Unity. Ver [Coordenadas](../Coordenadas.md).
13. Antes de criar algo que se veja, procure na [biblioteca visual](../Biblioteca-visual.html) (texto em `Tools/Biblioteca/lista.py`).
14. Não acrescente pacote nem troque o pipeline (Built-in RP, Input System) sem pedido do dono.

## Como funciona

### Camadas
| Montagem | Pasta | Enxerga |
|---|---|---|
| `Zeldexile.Domain` | `Scripts/Domain` | nada (C# puro) |
| `Zeldexile.Runtime` | `Scripts/Runtime` | Domain, Input System, Unity |
| `Zeldexile.Editor` | `Scripts/Editor` | Runtime e Domain, só no editor (cenas, importação, build) |
| `Zeldexile.Tests.EditMode` | `Tests/EditMode` | só Domain |
| `Zeldexile.Tests.PlayMode` | `Tests/PlayMode` | Runtime e Domain |

Tudo fica em `Zeldexile/Assets/Zeldexile`. O que o jogo carrega pelo nome fica em `Resources`; a fonte de cada arte, em `Tools/<Assunto>` e `Art`.

### Cenas
`Abertura` (menu), `ValeInicial` (o jogo), `Prototype` (ilha de provas) e `Showcase` (vitrine do herói). As de jogo têm pouco mais que um objeto com o componente que monta o resto: `RegionWorld` no vale e `PrototypeWorld` na ilha. A Mata da Juçara nasce na mesma cena, sem carregamento no caminho.

### A ordem de `RegionWorld.Awake`
1. Dados e relevo: `RegionLibrary`, `RegionTerrain`, `HeightField`, caverna aberta no terreno.
2. Herói (`BuildPlayer`) e, se há jornada, `Player.Restore`. Vem antes das criaturas porque a força delas depende do que ele já derrotou.
3. Terreno, estradas, água, pontes, plantas e pedras.
4. Marcos, acampamentos, casas, ruínas, objetos soltos.
5. Capim, ar, aves, borboletas, limites.
6. Bandos de criaturas, caverna povoada, moradores.
7. `NearLights` recolhe todas as luzes de ponto; por isso luz criada depois disso não entra na conta.
8. `JourneyKeeper.Attach` devolve o resto da jornada.

### Duas regiões no mesmo mundo
O vale é a **anfitriã**: herói, céu, moradores, jornada e limites são dela. A Mata da Juçara é **hóspede** (`IsGuest`): outro `RegionWorld`, com terreno, plantas, água e raiz próprios (`RegionWorld.Guests.cs`). O relevo dela se calcula numa tarefa à parte enquanto o vale sobe, e ela fica pronta antes de `JourneyKeeper.Attach`.

Sistema novo segue a mesma forma: um `static ... Build(RegionWorld world, Transform root)` chamado de `RegionWorld.Awake` na etapa certa. Imite `Dormideira.Build` ou `HiddenOutfit.Build`.

### Eixos
- `u`, `v`: metros dentro da região (leste, norte), o que `RegionData`, `HeightField` e os `*Sites` usam.
- Unity: `x` leste, `y` altura, `z` norte. De `u, v` para a Unity: `RegionWorld.WorldAt(u, v, acima)`; o canto da região é `RegionWorld.Origin`.
- `cds`: o que o dono escreve; converta com `WorldCoords.EngineX`, `EngineZ`, `EngineY`, `EngineYaw`.

### Quem se acha por onde
`RegionWorld.At(p)` dá a região de um ponto, `RegionWorld.Holding(p)` dá nulo fora de todas, `RegionWorld.All` são todas e `RegionWorld.Extent` o retângulo que as contém. `RegionWorld.Current` é **só o vale**: não o use para saber onde algo está.

`RegionWorld.Current`, `AtmosphereController.Current`, `GameFeel.Current`, `EnemyBrain.Active`. São nulos fora do vale ou antes de ele nascer: teste antes de usar.

## Receitas

### Acrescentar um sistema novo ao vale
1. Tabela e contas em `Scripts/Domain/<Coisa>.cs`, com lugares em `u, v` se tiver lugar. Exemplo: `DormideiraSites`.
2. Teste em `Tests/EditMode/<Coisa>Tests.cs`. Exemplo: `DormideiraTests`.
3. Componente em `Scripts/Runtime/...` com `static Build(RegionWorld, Transform)`. Exemplo: `Dormideira`.
4. Chamada em `RegionWorld.Awake`, na etapa certa da ordem acima.
5. Se algo muda durante o jogo e precisa voltar, siga [itens-inventario-e-salvamento](itens-inventario-e-salvamento.md).
6. Captura própria, com manual em `capturas/` e a marca na tabela do `AGENTS.md`: ver [capturas-e-testes](capturas-e-testes.md).
7. Registro em `Tools/Biblioteca/lista.py` e, se criou uma regra nova, na ficha do sistema.

## Não faça
- Não crie um segundo jeito de fazer o que já existe (segunda paleta, segundo cálculo de altura, segundo sistema de dano). Estenda o existente.
- Não ponha número de jogo solto no meio de um componente: ele some da tabela e o teste não o vê.
- Não crie `Light` acesa por conta própria no cenário: `NearLights` escolhe quais ficam acesas.
- Não edite cena, prefab ou material pelo editor para "ajustar rápido": o código recria tudo.
- Não conserte arquivo que outra sessão está mudando: o checkout é compartilhado. O `git status` vive cheio e não diz quem mexe agora; olhe a hora do arquivo. Mudado há poucos minutos e não por você: releia antes de editar, troque só o seu trecho e nunca use `git checkout`, `git restore` ou `git stash`.
- Não gere build por cima de `Builds/Windows` com o jogo aberto.

## Conferir
- Domínio, em segundos e sem Unity: `dotnet build Tools/DomainCheck`. Só compila; os testes rodam no Unity ([capturas-e-testes](capturas-e-testes.md)).
- Montagem do vale: `RegionWorldTests`.
- No executável, sempre: o roteiro do `AGENTS.md`. Compilar não é concluir; é preciso olhar a imagem.

## Em aberto
- Alguns componentes usam `[SerializeField]` mesmo sem ninguém preenchê-los no inspetor (`PlayerMotor`, `PlayerCombat`, `Health`). Nos mais novos o valor é constante ou vem do domínio: prefira este jeito.
- A migração para URP aparece no [GDD](../GDD.md) como intenção; hoje tudo é Built-in.
