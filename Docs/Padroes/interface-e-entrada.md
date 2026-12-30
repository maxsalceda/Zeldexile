# Interface e entrada: padrão de implementação

Leia antes de mexer na HUD, em uma tela, em um menu, no mapa, em uma tecla, no console do F8, em uma opção de vídeo ou em uma espera de carregamento.

## Regras
1. Desenhe toda interface em IMGUI (`OnGUI`), por código; o jogo não tem Canvas, UI Toolkit nem prefab de tela.
2. Dentro do jogo, tela e elemento de HUD são parte de `GameHud` (classe `partial`): crie `GameHud.<Assunto>.cs`, não outro `MonoBehaviour` com `OnGUI`.
3. Abra e feche tela só por `GameHud.Open`: é ele que limpa o estado e bloqueia o jogo.
4. Leia entrada de jogo por `PlayerInputReader`; quem lê `Keyboard.current` direto fura o bloqueio das telas, do console e das capturas.
5. Escreva posições e tamanhos em unidades de `GameHud` (`_width`, `_height`), nunca em pixels: `GUI.matrix` já está na escala da tela.
6. Pinte só em `EventType.Repaint`; botões e cliques rodam em todos os eventos.
7. Restaure `GUI.matrix` e feche `GUI.BeginGroup` em `finally`: uma exceção no meio estraga o resto da tela.
8. Use as cores de `GameHud` (`Paper`, `Gold`, `Muted`, `Mint`, `Hot`, `Blue`) e as peças de `HudInk`, `VitalsInk` e `BronzeSheet`; cor de raridade vem de `LootBeam.ColorOf`.
9. Escreva todo texto do jogador em português do Brasil, com acentos, em frases curtas; tecla aparece entre `Key` e `End`, e texto que fala com o herói passa por `Heroes.Fit` (`{moço|moça}`, `{nome}`).
10. Texto sobre o mundo usa `StruckText` (sombra de 1 ponto); texto sobre painel usa `Text`.
11. Conte tempo de interface com `PlayerInputReader.PresentationDelta` ou `Time.unscaledDeltaTime`: a parada de impacto congela `Time.deltaTime`.
12. Não crie textura nem material a cada quadro; guarde o texto montado e refaça só quando o valor mudar (exemplo: `_effectText` em `GameHud.DrawStatus`).
13. Mostre coordenada só por `WorldCoords` e `Cds` ([Coordenadas](../Coordenadas.md)).
14. Nada na interface anuncia esconderijo, chefe secreto ou lugar oculto; é regra do `AGENTS.md`.
15. Item se mostra com a foto de `GearStudio.Icon`; não desenhe ícone de item à mão.

## Como funciona

### Quem desenha o quê
| Parte | Arquivo |
|---|---|
| Ciclo, estilos, faixa, avisos, inimigos, bolsa, panela e estátua | `GameHud.cs` |
| HUD fixa: mapa redondo, frascos, barras, estado, fôlego, flechas | `GameHud.Bronze.cs` |
| Tela de Teclas e desenho dos frascos | `GameHud.Vitals.cs` |
| Inventário (I) | `GameHud.Gear.cs`, `GearStudio.cs` (fotos), `GearFigure.cs` (herói: corpo só da tela, sempre no mesmo repouso, armas guardadas) |
| Conversa, loja, diário, noite, pedidos | `GameHud.Talk.cs` |
| Barra do chefe; cartão de leitura | `GameHud.Boss.cs`; `GameHud.Reading.cs` |
| Mapa (M) e fundo do mapa redondo | `WorldMap.cs` |
| Abertura, menu, página Vídeo, escolha do herói | `ExzelTitle.cs`, `HeroStage.cs` (cena `Abertura.unity`) |
| Console do F8; painel de animações (tecla `'`) | `DevConsole.cs`; `DevMenu.cs` |
| Tela, resolução, qualidade, quadros | `DisplaySettings.cs` |
| Janela sem foco | `WindowFocus.cs`: o jogo nunca congela quando outra janela vem à frente, e as capturas devolvem o foco a quem o tinha. Não volte `runInBackground` para falso. |
| Logo de espera | `LoadingMark.cs`, `LoadingWindow.cs`, `LoadingArt.cs` ([Carregamento](../Carregamento.md)) |

### Ciclo de uma tela
- `GameHud.Screen` diz qual tela está aberta; `None` é o jogo. Dentro da classe, a tela do computador se escreve `UnityEngine.Screen`.
- `GameHud.Update` lê, nesta ordem: escolha de tecla, conversa, K, I, M, menu (Tab, Esc ou Start). Menu abre a bolsa ou fecha o que estiver aberto. F10 esconde a HUD e H recolhe o cartão de controles.
- Uma tela só abre com `_screen == Screen.None && !Input.GameplayBlocked`.
- `Open` grava `Input.GameplayBlocked = screen != Screen.None`. `PlayerInputReader` então zera tudo o que é de jogo e continua lendo as teclas de tela.
- **Abrir tela não pausa o mundo.** Hora, bichos e moradores seguem. `Time.timeScale` é do `GameFeel` (parada de impacto e câmera lenta); fora dele só `DevMenu` e `LocomotionDebug` mexem.
- **Cursor**: `ThirdPersonCamera` e `FreeFlight` prendem ou soltam a cada quadro conforme `GameplayBlocked`; `ExzelTitle` o solta no menu. `GameHud` nunca toca em `Cursor`.
- `DevConsole` fecha a tela aberta com `GameHud.CloseScreen` e liga `PlayerInputReader.Typing`, que cala também as teclas de tela.

### Ordem de desenho
Em jogo, do fundo para a frente: `DrawFocusOverlay`, `DrawRequests`, `DrawEnemies`, `DrawBoss`, `DrawPopups`, `DrawBreath`, `DrawSaved`, `DrawBanner`, `DrawReading`, `DrawLog`, `DrawGauge`, `DrawCircles`, `DrawStatus`, `DrawPromptsAndCrosshair`. Depois a tela aberta e, por cima de tudo, `DrawNight`.
Teclas, Diário e Inventário trocam a HUD por um véu escuro. A conversa deixa só faixa e avisos. Mapa, panela e estátua desenham sozinhos. `GUI.depth`: -100 no `DevConsole`, -200 no `TestBuildMark`.

### Escala
| Onde | Conta |
|---|---|
| HUD, Teclas, Diário, Conversa | `min(min(w/948, h/536), max(1, min(w/1580, h/910)))` |
| Bolsa | `max(1, min(w/1580, h/910))` |
| Panela e estátua (`DrawRest`) | `min(min(w/960, h/540), max(1, min(w/1360, h/765)))` |
| Inventário | `GearGrow`, à parte da HUD: a placa de 452 × 540 enche a altura e nunca passa da metade da largura |
| Console | `max(0.6, h/900)` |
| Abertura | página de 1600 × 900, `min(w/1600, h/900)` |

Em 1600 × 900 a HUD fica perto de 1 unidade por pixel; em 4K, perto de 2,4. `HudInk` e `VitalsInk` pintam o atlas no dobro acima de 1080 linhas (`HudInk.FineFor`) e são refeitos quando a altura muda. `BronzeSheet` conta em pontos de uma tela de 1080 linhas: multiplique por `BronzeSheet.Unit` (900/1080).
Do mundo para a HUD: `ViewCamera.WorldToScreenPoint`, descarte `z < 0`, use `p.x / _scale` e `_height - p.y / _scale` (exemplo: `GameHud.DrawPopups`).

### Lugares ocupados
Margem de 18 unidades. Embaixo à esquerda, tudo junto do mapa redondo: `MapRight`, `MapHeight`, `BeltTop` e `GaugeRight` dizem até onde a HUD vai. Avisos (`DrawLog`) sobem acima do mapa. O cartão de controles fica embaixo à direita, a dica de ação embaixo no meio (`PromptTop`).

### Fontes e estilos
A HUD usa a fonte padrão do IMGUI, por `GameHud.Letter(tamanho, negrito, alinhamento)`: `_caption` 11 em MAIÚSCULAS para o título pequeno, `_body` 13, `_wrap` 13 com quebra, `_name` 14, `_action` 14, `_prompt` 15, `_message` 18, `_clock` 20 para o nome da tela. A abertura usa Georgia. Os números de bronze saem de `BronzeSheet.Write`, que só conhece algarismos, `:`, `°`, `C` e `−`.

### Entrada
- `PlayerInputReader.Update` lê teclado, mouse e controle uma vez por quadro e publica propriedades (`Move`, `InteractPressed`, `GuardHeld`...).
- Trocáveis pelo jogador, na tela de Teclas: `KeyLayout.Heavy`, `Strike`, `LeftFlask`, `RightFlask` (padrão: botão esquerdo, botão direito, Q, E). Ficam em `PlayerPrefs` `zx.teclas`; capturas e editor usam sempre o padrão.
- Fixas: WASD, Shift, Espaço, Ctrl, C ou Alt (esquiva), X (guardar), Tab ou Esc, M, H, F3, F8, F10, `'`, e as constantes `GuardKey` R, `InteractKey` F, `ThrowKey` G, `KeysKey` K, `GearKey` I, `JournalKey` J. `PlayerInputReader.Reserved` impede que sejam dadas a um golpe ou frasco.
- Controle: Leste corre, Norte pula, Sul interage, Oeste golpeia, RB lança, RT mira ou golpe pesado, LB trava e defende, Start menu, Select guarda a arma, L3 agacha, R3 com o direcional direito aproxima, direcional para cima e para baixo bebe.
- `KeyBind.Label` dá o nome da tecla em português; `GameHud.KeyCap` desenha a tecla.
- Na escolha do cabelo, A, D e as setas giram a câmera em volta do herói (`HairShot.Circle`) e Tab volta sem mudar nada; o rodapé do painel diz isso.
- O texto da ação ao alcance vem de `Interactable.Prompt` ("Abrir a porta"), por `PlayerInteractor.Prompt`; a HUD só põe o F na frente.

### Mensagens prontas
- `PlayerCharacter.Announce`: faixa de 1,8 s no meio, para acontecimento.
- `PlayerCharacter.AddLog`: linha na lista de avisos sobre o mapa ("Pegou: ...").
- `PlayerCharacter.Tell(título, texto)`: cartão de leitura, para placa e recado.

## Receitas

### Elemento novo na HUD
1. Decida o lugar: perto do mapa redondo se é estado do herói; sobre o mundo se é de um alvo.
2. Palavra de estado (frio, comida): só acrescente uma chamada de `Line` em `GameHud.DrawStatus`.
3. Peça com desenho: crie `Draw<Nome>` no parcial do assunto e chame-a no bloco de `GameHud.OnGUI`, na posição de fundo ou frente que ela precisa.
4. Ícone: use um `Mark` de `HudInk` ou `Piece` de `VitalsInk`. Peça de bronze nova: desenhe em `Tools/HUD/bronze.html`, rode `Tools/HUD/pintar.sh` com `bash` e copie o lugar para `BronzeSheet.cs`.
5. Saia cedo quando não há nada a mostrar. Imitar: `GameHud.DrawBreath` (só aparece no mergulho), `GameHud.DrawArrowsLeft` (só mirando).

### Tela nova
1. Acrescente o nome em `GameHud.Screen` e uma propriedade `internal bool <Nome>Open`.
2. Abra em `GameHud.Update` com o mesmo teste das outras (K, I e M são o modelo).
3. Ponha a tela na condição do começo de `OnGUI`, na do véu e na lista final de telas; esquecer a primeira faz os botões não responderem.
4. Desenhe em `GUI.BeginGroup` centrado: `_ink.Panel(r, true)`, `Mark.Seal` 46 × 46 com um ícone de 30 × 30 por cima, título em `_caption` dourado, nome em `_clock`, `RestButton` "Fechar" com a tecla à direita, `Rule(76f, w)`.
5. Linhas de lista: fundo (8, 26, 35, 150), com o mouse (31, 87, 89, 170), escolhida (39, 99, 94, 196) e filete `Mint` de 2 à esquerda.
6. Limpe o estado da tela em `Open`. Dê um `Show<Nome>` interno para as capturas.
7. Imitar: `GameHud.DrawJournal` (lista e página) ou `GameHud.DrawKeys` (linhas clicáveis).

### Tecla nova
1. Fixa: constante `Key` em `PlayerInputReader`, propriedade `<Nome>Pressed`, leitura em `Update` e entrada em `Reserved`.
2. Se é de jogo, zere-a no bloco `GameplayBlocked || Flying || Led.HasValue`; se abre tela, deixe-a fora dele e zere-a com `Typing`.
3. Dê um botão no bloco do controle. Se não houver livre, diga isso na entrega.
4. Captura precisa apertá-la? Crie um `Scripted<Nome>` estático, consumido no mesmo quadro, como `ScriptedInteractPress`.
5. Escreva a dica em `Movement`, `Fight`, `Tools` ou `Screens` e confira se o cartão ainda cabe (`HelpTextWidth`).
6. Trocável pelo jogador: aumente `KeyLayout` (`Count`), `DefaultKeys`, `KeyRows` e a altura de `DrawKeys`, e faça `KeyLayout.Read` aceitar o formato salvo antigo, com teste em `DomainTests`.

### Comando novo no F8
1. Uma linha em `DevConsole.Commands`: `Name`, `Usage`, `Help`, `Aliases`, `Run`. A `ajuda` se monta sozinha.
2. O método devolve o texto da resposta; erro com `Error(...)`, texto digitado sempre por `Plain(...)`, fora do vale `NoMap()`.
3. Teste com `DevConsole.Submit` em `DevConsoleTests`. Imitar: `DevConsole.Save` (curto) ou `DevConsole.Travel` (com argumentos).

### Opção nova de vídeo
1. Em `DisplaySettings`: valor em `Row` e em `Rows`, mais `Name`, `Value`, `About` e `Change`.
2. Guarde em `PlayerPrefs` com o prefixo `video.`, leia em `Install` fora de captura e aplique em `Tune` (qualidade) ou `Run` (ritmo).
3. A captura precisa de valor fixo: dê o padrão e, se for útil, uma marca de linha de comando.
4. As duas páginas (menu e aba Vídeo da bolsa) já percorrem `Rows`. Com a quinta linha, ajuste a altura 336 em `GameHud.DrawPouch` e o espaço em `ExzelTitle.Row`.

### Espera nova com logo
Na linha antes do trabalho pesado, `LoadingMark.Begin("nome", () => acabou)`; o terceiro argumento é a demora mínima para o logo aparecer. O nome é o que sai no log `[carga]`. A condição precisa virar verdadeira também se a espera falhar. Imitar: `ExzelTitle.Leave`. Prova: `-zxcarga`.

### Região nova no mapa
Rode `python Tools/Mapa/pintar_mapa.py <região>`; a folha entra em `World/Maps` com o id da região e `WorldMap` a carrega sozinho (até 8192 px de altura, `MapTextureImport`). `WorldMap` escreve o nome da serra e só o das passagens com estrada: passagem sem estrada é segredo. `RegionLimits.Greet` anuncia a região uma vez por travessia.

## Não faça
- Não some um `Canvas`, TextMeshPro ou segundo objeto de HUD: haveria duas escalas e duas ordens.
- Não use `Time.timeScale = 0` para pausar: briga com `GameFeel`.
- Não mexa em `Cursor.lockState` na HUD: a câmera desfaz no mesmo quadro.
- Não traga de volta bússola, hora escrita, nível ou teclas de runa na HUD: foram retirados a pedido do dono.
- Não escreva aviso quando o vigor acaba, em terra ou na água: o dono mandou tirar; só a barra mostra.
- Não faça nada piscar para chamar atenção.
- Não escreva na bolsa (`DrawPouch`) uma função nova de equipamento: ela é a tela antiga; o inventário é a nova.
- Não confira só em 1600 × 900: letra que cabe ali pode sair cortada em outra proporção.

## Conferir
- Testes: `DevConsoleTests`, `InventoryFlowTests`, `LoadingMarkTests`, `LockOnTests`, `DevMenuTests` (Play Mode); `DomainTests` (Edit Mode, teclas salvas).
- Capturas (manual de cada uma em `capturas/<marca>.md`): `-zxhud` (HUD, Teclas, aba Vídeo), `-zxmenu`, `-zxequip`, `-zxfigura` (a pose única do inventário, com os dois heróis), `-zxcds`, `-zxnc`, `-zxtrava`, `-zxcarga`.
- Rode a mesma captura também com `-screen-width 3840 -screen-height 2160`.
- Olhe: texto cortado ou por cima de outro, letra legível sobre céu claro e à noite, borda serrilhada em 4K, HUD tapando o herói, tecla escrita igual à que funciona.

## Em aberto
- **Inventário em mudança**: `GameHud.Gear.cs`, `GameHud.cs`, `GearStudio.cs` e `DevConsole.cs` estavam sendo editados por outra sessão em 29/12/2026. Releia-os antes de seguir medidas do inventário daqui.
- **Bolsa (Tab) e inventário (I)** mostram armas e roupas de dois jeitos. O inventário é o mais novo; o destino da bolsa não está escrito.
- Há seis contas de escala. A da HUD é a mais usada; não há decisão de unificar.
- As dicas (`Fight`, `Locked`) têm as teclas padrão escritas no texto: se o jogador troca um golpe, a dica continua dizendo "Esquerdo" e "Direito".
- O controle não tem botão para mapa, teclas, inventário, diário nem esquiva, e as respostas da conversa (`AnswerWithKeys`) só leem teclado e mouse.
- `PlayerInputReader` diz ser o único a tocar nos aparelhos, mas `ExzelTitle`, `DevConsole`, `DevMenu`, `LocomotionDebug`, `WorldMap` e partes de `GameHud` (H, F10, escolha de tecla, conversa) leem direto. Em código novo, passe pelo leitor.
- O rodapé do `TestBuildMark` é em inglês, só em build com `-zxbeta`.
