# Diagnóstico 1: direção de arte, 23/12/2026

> Foto tirada por leitura de código; confirme na captura antes de agir; risque o item quando resolver.

Marcas: `[leitura]` li no código ou documento; `[conta]` calculei com números lidos; `[suspeita]` só a captura confirma; `[visto]` abri a imagem citada em `Builds/` (executáveis de 19 a 23/12/2026, anteriores a qualquer conserto); `[medido]` um programa da skill ou o jogo deu o número ("na base de 23/12/2026" = `diagnostico/base-2026-12-23.md`).
Caminhos: partem da raiz do repositório. `Shaders/` = `Zeldexile/Assets/Zeldexile/Resources/Shaders/`; `Scripts/` = `Zeldexile/Assets/Zeldexile/Scripts/`; `roteiros/` e `references/` = pastas da skill; vizinho citado só pelo nome (`6-luz-e-clima.md`) = `references/especialistas/`. Números de linha valem para 23/12/2026.
Tabelas, fórmulas e comandos completos estão em `references/especialistas/1-direcao-de-arte.md`: abaixo, "seção 2.2" quer dizer a seção 2.2 desse arquivo, e os programas (`paleta.py`, `folha.py`, `contorno.py`, `comparar.py`, `xadrez.py`, `roteiro.py`) rodam como na seção 6 de lá. Toda bandeira de captura vai depois de `-zxshot <arquivo>` (`references/bancada.md`). Checagens C1 a C9: `references/rubrica.md`.
Os itens 1 a 15 guardam o número da primeira leitura, porque os vizinhos os citam; o 13 mudou de dono e o 16 entrou com a medição de 23/12 (vale como gravidade média).

## Do mais grave ao menos grave

1. **Não existe folha de estilo aprovada: a sombra tem duas famílias de cor, a faixa de luz fica em quatro posições e a luz de borda segue duas regras.**
   - **O que é:** cenário com sombra azul (matiz 219° a 236°), pano de herói, morador e criatura com sombra lilás (260° a 288°), pele com sombra rosa (337° a 348°). A passagem de luz para sombra fica em N·L +0,10 no herói, −0,06 na criatura, −0,10 no morador e −0,02 no mundo; a maciez vai de 4° a 36°. A luz de borda só existe do lado de luz no mundo; nos personagens, 30% a 45% dela fica na sombra. Só têm motivo escrito a pele quente, a faixa do herói, a pedra macia e a folha dura. E não há alvo: nenhuma captura foi aprovada como referência (seção 2.2, "Alvo", lista as decisões abertas).
   - **Evidência:** [leitura] dos blocos `Properties` e do código; [conta] dos matizes e ângulos; [visto] `Builds/ValeBench/final/cam-tarde/m-retrato-tarde-bento-chega-24.png`: camisa do herói com sombra lilás, capim com sombra verde-petróleo, rosto do morador macio e nuca do herói em faixa dura, no mesmo quadro. Contra: a medida larga de C5 não acusa; `d_matiz_sombra` do Kaya contra o mundo deu 3° a 42° [medido em 23/12; critério provisório 40°]. A divergência está nos valores e aparece de perto; se pesa na distância de jogo, só o olho do dono diz.
   - **Onde:** `Scripts/Runtime/Characters/KayaBody.cs` `MaterialOf`; `Scripts/Runtime/Characters/HeroMaterials.cs`; `_ShadowTint`, `_BandOffset`, `_BandSoftness`, `_RimStrength` em `Shaders/ToonOutlineTextured.shader`, `Goblin.shader`, `Villager.shader`; `LightingToon` em `Shaders/ToonLighting.cginc`.
   - **Checagem:** C5 (e C3 para o rosto).
   - **Confirmar:** `-zxponto roteiros/cor-heroi-no-mundo.txt` com Kaya e com `-zxheroi anahi`; `paleta.py` com duas caixas apertadas (pano claro do herói em sombra; terra ou tronco em sombra ao lado); leia `d_matiz_sombra` em cada hora.
   - **Correção:** primeiro o alvo (decisões do dono); depois uma tinta por família (seções 5.1 e 5.2), implementada por `2-shaders.md`. O teste de trocar só a tinta do pano serve para mostrar A e B ao dono.
   - **Tamanho:** grande (todos os shaders de personagem); o teste é pequeno. **Depende do dono:** sim (pergunta 1; o rosto está em `diagnostico/3-personagens.md`).

2. **O tier por cor não é uma linguagem só.**
   - **O que é:** o tier base é a cor natural de cada bicho, de propósito (os nomes estão nos comentários de cada `Dye` e no GDD §8), mas a barra de vida do mesmo bicho sai de outra paleta (`Palette.ForTier`): vermelha sobre o goblin oliva. O Bugio usa as tintas do goblin sem compensar e nenhum dos quatro lê azul. O arqueiro goblin é quase branco em qualquer tier e vizinha a prata. O azul de tier vizinha o azul de item Mágico e o do gelo.
   - **Evidência:** [leitura] `Shaders/Goblin.shader` (constantes `1.84` e `(1.04, 1.087, 0.433)`), `Dye` em `GoblinActor.cs`, `BugioActor.cs`, `FlamirubuActor.cs` e `GelecaActor.cs`, `Palette.cs`, `GameHud.cs` linha 888; [visto] `Builds/itens/goblin-tiers.png` (19/12): os tiers do goblin se distinguem e o base é verde; [visto] `Builds/zb/bugio/bugio-tiers.png` (19/12): malva-rosado, vinho escuro, cinza-ardósia e o ruivo de base; [visto] `Builds/Windows/flamirubu/mod-tiers.png` (23/12): no Flamirubu, que compensa nos valores, o azul é azul.
   - **Onde:** `Scripts/Runtime/Characters/*Actor.cs` (`Dye`); `Scripts/Runtime/World/Palette.cs` `ForTier`; `Scripts/Runtime/UI/GameHud.cs`; `Scripts/Runtime/World/ClothingArt.cs` `LootBeam.ColorOf` (raridade).
   - **Checagem:** C5.
   - **Confirmar:** `-zxgoblin`, `-zxbugio`, `-zxflamirubu`, `-zxslime`; junte os `<nome>-tiers` com `folha.py` e compare o mesmo tier entre espécies; a barra aparece nas fotos `<nome>-luta-*` (a HUD volta a ligar na luta) [leitura em `GoblinCapture.cs` e `BugioCapture.cs`].
   - **Correção:** a tinta por espécie é a receita T1 de `4-criaturas.md` (o conserto mora em `diagnostico/4-criaturas.md`). Daqui sai a decisão de cor: uma paleta só para corpo e barra (seções 2.6 e 5.6).
   - **Tamanho:** médio. **Depende do dono:** sim (pergunta 4).

3. **Cada elemento tem mais de uma cor, e o formato do raio depende da cor.**
   - **O que é:** raio amarelo no projétil, no número de dano e no ícone da HUD, violeta na faísca e no rastro, azul-branco no relâmpago do céu; vento quase branco no projétil e menta no resto; golpe comum no mesmo laranja do fogo. `Effects.Flash` decide o desenho do raio comparando a cor com `Palette.ForElement(Element.Lightning)` por igualdade exata: funciona hoje e quebra no dia em que alguém passar outro amarelo.
   - **Evidência:** [leitura] `Palette.cs` `ForElement` (linhas 39 a 49); `ImpactCues.cs` (linhas 116 a 127); `ElementEchoes.cs` (linhas 27 a 29); `Effects.cs` linha 17 e os dois chamadores (`WeatherEffects.cs`, `WaterVolume.cs`); `Shaders/StormBolt.shader`; [visto] `Builds/Windows/shot-vale.png`: ícones de runa laranja, branco-azulado, amarelo e verde-água.
   - **Onde:** `Scripts/Runtime/World/Palette.cs`; `Scripts/Runtime/Combat/ImpactCues.cs`; `Scripts/Runtime/World/ElementEchoes.cs`; `Scripts/Runtime/World/Effects.cs`.
   - **Checagem:** C5 e C7.
   - **Confirmar:** `-zximpact -zxelement` (fogo, gelo, raio e vento acertam o herói nos quadros 22, 47, 72 e 97; sem HUD, o número de dano não aparece) e `-ilha -zxrunas` (ecos de raio e de fogo; nenhum projétil é lançado) [leitura em `Scripts/Runtime/Gameplay/BuildCapture.cs`]. Projétil e número de dano no mesmo quadro: captura não encontrada.
   - **Correção:** a tabela é a da seção 2.5 (uma cor por elemento, depois da resposta do dono); a implementação é a receita 5.2 de `7-efeitos.md`, começando por tirar a comparação por cor (mesmo defeito em `diagnostico/7-efeitos.md`).
   - **Tamanho:** médio. **Depende do dono:** sim (pergunta 3).

4. **De longe só o herói tem traço, e cada família segue a sua conta.**
   - **O que é:** herói com traço preto liso preso entre 1,2 e 3 px crus (não cresce com a janela e não afina com a distância); criatura com traço tingido que cai a 0,2 px a 50 m; morador com traço tingido sem piso, 0,2 px a 12 m e zero perto de 33 m; geleca presa entre 1,4 e 4,5 px. No mundo, árvore, arbusto, pedra e casa não têm traço; `tronco`, `toco` e `ponte` têm, com 0,03 m em metros do mundo. São nove passes e oito contas (fonte: `2-shaders.md`, seção 2.4); falta a política: quem tem, até onde, de que cor.
   - **Evidência:** [leitura] os nove passes `Cull Front` de `Shaders/`; [conta] das espessuras (1080 de altura, 60° de campo); [medido] na base de 23/12/2026 e refeito com `contorno.py` nas caixas do roteiro: 1 a 2 px de 3 a 40 m, e a tinta sobe de 3,9% para 19,4% da caixa no Kaya e de 4,3% para 19,3% na Anahí; [visto] `Builds/Windows/shot-vale.png` (herói com traço, árvores sem) e `Builds/itens/goblin-tiers.png` (mastro de espinhos sem traço ao lado de goblins com traço).
   - **Onde:** passes `Cull Front` de `ToonOutlineTextured.shader`, `Goblin.shader`, `Villager.shader`, `Slime.shader`, `FoliageOutline.shader`; `Kind` em `Scripts/Runtime/Gameplay/RegionWorld.cs`.
   - **Checagem:** C2.
   - **Confirmar:** `-zxponto roteiros/traco-por-distancia.txt` e `contorno.py` com a caixa de cada distância, nos dois heróis; `-zxmoradores -zxparte retratos` para herói e morador juntos. `-zxink` não serve: rodado em 23/12 com o herói de hoje, saiu com código 1 e sem imagem [medido] (`references/bancada.md`, seção 5).
   - **Correção:** a política da seção 5.7; a conta única é a receita R4 de `2-shaders.md` (o conserto mora em `diagnostico/2-shaders.md`).
   - **Tamanho:** médio. **Depende do dono:** sim (pergunta 2).

5. **De noite os personagens têm luz própria e o mundo não.** (O dono da luz é `diagnostico/6-luz-e-clima.md`, que traz o mesmo achado; aqui fica a leitura de cor.)
   - **O que é:** herói, criatura e morador somam um termo de luz noturna; `LightingToon` não tem equivalente. A figura pode flutuar sobre o chão.
   - **Evidência:** [leitura] bloco `night` nos três shaders de personagem e ausência dele em `Shaders/ToonLighting.cginc`; `Docs/Regiao-Vale-Inicial.md` linha 615 (a noite do vale não foi revisada); [visto] `Builds/itens/goblin-noite.png`: goblin mais claro e mais quente que o capim atrás; [visto] `Builds/ValeBench/final/a_vale/m-feira-noite.png`: o cenário sozinho se lê, sem preto esmagado. Contra: às 23 h com céu limpo o herói não destoa na medida larga (Kaya `razao_sat` 0,99 e `separacao_y` +0,01; Anahí 1,00 e −0,01) [medido em 23/12].
   - **Onde:** `Shaders/ToonOutlineTextured.shader`, `Goblin.shader`, `Villager.shader` (bloco `night`).
   - **Checagem:** C6 e C5.
   - **Confirmar:** fotos `-2300` de `roteiros/cor-heroi-no-mundo.txt` (limpo e chuva) e `paleta.py`: compare `separacao_y` de dia e de noite; `<nome>-noite` dos bichos ao lado.
   - **Correção:** piso de luz comum (seção 5.8): decide `6-luz-e-clima.md` (seções 5.3 e 5.6), aplica `2-shaders.md`.
   - **Tamanho:** médio. **Depende do dono:** sim (as perguntas da noite estão em `diagnostico/6-luz-e-clima.md`).

6. **O herói não se separa do fundo em valor, e de dia o mundo é bem mais vivo que ele.**
   - **O que é:** a diferença de luminância entre o herói e o entorno ficou entre −0,06 e +0,05 (Kaya) e entre −0,06 e +0,02 (Anahí) nas oito situações. Às 10 h a saturação do Kaya é 0,76 da do mundo (0,75 na chuva) e a da Anahí 0,82; nas outras horas, 0,87 a 1,03 e 0,88 a 1,14. O herói se lê pelo traço e pela roupa clara. Com o Couro de vaqueiro ninguém mediu.
   - **Evidência:** [medido] em 23/12 com `paleta.py` nas 16 fotos de vista fixa de `Builds/vis/base/cor-kaya` e `Builds/vis/base/cor-anahi`, caixas `heroi=0.462,0.364,0.538,0.668` e `mundo=0,0.35,1,1` (a primeira medição, 0,64 às 10 h, não se repete com essa caixa); [visto] `Builds/vis/base/folha-cor-kaya.jpg`: às 10 h capim e copas bem mais vivos que o herói. A caixa do herói inclui fundo: é tendência, não prova.
   - **Onde:** `KayaBody.MaterialOf` (roupa e luz de borda); `Scripts/Editor/PostProcessSetup.cs` (saturação +12); as tintas do mundo (seção 2.2).
   - **Checagem:** C5.
   - **Confirmar:** o roteiro de cor com `-zxroupa vaqueiro`, nos dois heróis; `paleta.py` com caixa apertada no corpo e outra no anel em volta.
   - **Correção:** depende da resposta: roupa, luz de borda ou saturação do mundo.
   - **Tamanho:** pequeno a médio. **Depende do dono:** sim (pergunta 5).

7. **A cor do herói muda conforme a tela, e essas telas não tinham dono.**
   - **O que é:** a escolha do herói e o inventário desenham o herói num palco próprio: câmera sem HDR e sem pós, globais fixos (11 h, céu limpo, seco) e luzes só deles; na escolha há um recorte ciano por trás que o vale não dá, e o herói não escolhido é multiplicado por (0,40; 0,50; 0,60). No vale o pós aviva (saturação +12, contraste +8) e a luz muda com hora e clima. As máscaras de pigmento herdadas (`teal`, `trim`) ainda alteram toda roupa. O dono escolhe herói e roupa numa tela que não mostra a cor do vale. A HUD é desenhada em `OnGUI`; se fica fora do pós é [suspeita].
   - **Evidência:** [leitura] `HeroStage.cs` (linhas 55 a 62, 73 a 77, 216 e 275), `GearStudio.cs` (linhas 47, 57 e 186 a 198), `ExzelTitle.cs` linha 632; `PostProcessLayer` só é posto por `Scripts/Editor/PostProcessSetup.cs`; `surf` de `ToonOutlineTextured.shader`; [visto] `Builds/anahi/fotos-finais/1-escolha.png` (23/12) e `Builds/Windows/raridade/eq-1.png` (22/12); [medido] pista, com executáveis e luzes diferentes: a camisa do Kaya dá `#fffdee` com y95 1,00 no inventário e `#e0ddd2` com y50 0,86 no vale às 9 h (`paleta.py`; caixas na seção 2.8).
   - **Onde:** `Scripts/Runtime/UI/HeroStage.cs`, `GearStudio.cs`, `ExzelTitle.cs`, `GameHud.cs`.
   - **Checagem:** C5 (a rubrica ainda não cobre telas: seção 2.8, "O que falta checar").
   - **Confirmar:** `-zxmenu`, `-zxequip` e `-zxshot` no mesmo executável, com os dois heróis (comando na seção 6); `folha.py` lado a lado e `paleta.py` na mesma peça de roupa. HUD e pós: RenderDoc.
   - **Correção:** conforme a resposta: aproximar luz e gradação dos palcos às do vale (código novo, com `6-luz-e-clima.md` e `2-shaders.md`), ou declarar a vitrine e escrever a regra na seção 3.
   - **Tamanho:** pequeno a médio. **Depende do dono:** sim (pergunta 6).

8. **Chuva e tempestade: sombra projetada fraca, água que não acompanha e primeiro plano escuro nas pontas do dia.** (Luz e clima: `diagnostico/6-luz-e-clima.md`.)
   - **O que é:** a força da sombra cai para 0,49 e 0,44 e, depois do degrau do mundo, quem está na sombra do sol ainda recebe 54% (chuva) e 78% (tempestade) da luz; às 17:48 com chuva a sombra projetada some. A exposição é fixa: nada compensa a perda de contraste. A queda-d'água tem cores fixas, só multiplicadas pela luz: escurece sem dessaturar, enquanto pedra e mato acinzentam. Com chuva às 06:12 e às 17:48 o caminho de terra quase some no primeiro plano.
   - **Evidência:** [conta] a partir de `AtmosphereController.Apply` (linhas 201 a 247) e de `LightingToon`; [leitura] `Shaders/Waterfall.shader`; [visto] `Builds/itens/queda-chuva.png`: pedra e mato sem cor, queda em ciano forte; [visto] `Builds/vis/base/folha-cor-kaya.jpg`, fotos de chuva às 06:12 e às 17:48.
   - **Onde:** `Scripts/Runtime/World/Atmosphere/AtmosphereController.cs`; `Shaders/ToonLighting.cginc`; `Shaders/Waterfall.shader`, `Stream.shader`.
   - **Checagem:** C6.
   - **Confirmar:** `-zxponto roteiros/matriz-luz-clima.txt` (fotos `-chuva-`); a tempestade se gera com `roteiro.py matriz --climas` (seção 6); `-zxqueda`, foto `<nome>-chuva`, com `paleta.py` em água e pedra (`razao_sat`).
   - **Correção:** constantes de clima em `6-luz-e-clima.md`; a cor da água em `5-ambiente.md`.
   - **Tamanho:** pequeno a médio. **Depende do dono:** sim (perguntas da chuva em `diagnostico/6-luz-e-clima.md`).

9. **Nas viradas do dia há uns 25 minutos sem luz direta, com chão frio sob céu quente.** (Luz: `diagnostico/6-luz-e-clima.md`.)
   - **O que é:** das 18:12 às 18:37 e das 5:23 às 5:48 a chave da luz é zero (fonte: `6-luz-e-clima.md`, seção 2.2); tudo é lado de sombra e as tintas divergentes do item 1 ficam à mostra. O capim ainda cai para 0,49 de luz fora do dia.
   - **Evidência:** [conta] das constantes de `Apply` (`sunBeam`, `moonBeam`, `key`); [leitura] `Shaders/Grass.shader` `frag`; [visto] `Builds/ValeBench/final/a_vale/m-feira-tarde.png`: céu rosa-violeta claro, chão verde-petróleo escuro.
   - **Onde:** `AtmosphereController.cs` (linhas 201 a 203); `Shaders/Grass.shader`.
   - **Checagem:** C6.
   - **Confirmar:** fotos `-1748` e `-1818` da matriz; a varredura do poente da seção 5.12.
   - **Correção:** constantes, em `6-luz-e-clima.md`; a tinta comum do item 1 tira o que sobra.
   - **Tamanho:** pequeno. **Depende do dono:** sim, pelo gosto (pergunta do poente em `diagnostico/6-luz-e-clima.md`).

10. **"Silhueta legível a 50 m" nunca foi medida.**
    - **O que é:** a regra está na Bíblia e no GDD, mas não há captura que ponha bicho, morador ou item a 50 m em sombra pura. O roteiro de traço vai até 40 m e só com o herói.
    - **Evidência:** [leitura] `Docs/Biblia-de-Design.md` linha 496; `roteiros/traco-por-distancia.txt`; [conta] a caixa da figura do herói a 40 m tem 16 × 37 px numa janela de 900 de altura; [visto] `Builds/vis/base/folha-cor-kaya.jpg`: de longe ele se reconhece pela camisa clara. Captura de criatura a 50 m: não encontrada.
    - **Onde:** `roteiros/traco-por-distancia.txt`; `references/bancada.md`.
    - **Checagem:** C2 e C5.
    - **Confirmar:** `roteiro.py traco --distancias 3,8,15,25,40,50` (seção 6). Para bichos e moradores falta ordem ou roteiro: peça a quem mantém `references/bancada.md`.
    - **Correção:** criar a captura; só então há o que julgar.
    - **Tamanho:** pequeno. **Depende do dono:** não.

11. **Bichos de textura gerada sob o shader do goblin pintado.** [suspeita] (Dono: `diagnostico/4-criaturas.md`.)
    - **O que é:** Bugio, Mapinguari e Flamirubu trariam luz pintada na textura, que briga com a faixa do shader e com a guache do goblin. O sinal: brilho e sombra que não giram quando o sol muda de lado.
    - **Evidência:** [suspeita]: ninguém abriu as texturas nem comparou retratos com o sol em dois lados.
    - **Onde:** texturas dos bichos; `Shaders/Goblin.shader`.
    - **Checagem:** C5.
    - **Confirmar:** retratos de `-zxbugio`, `-zxmapinguari -zxparte modelo`, `-zxflamirubu -zxparte modelo` e `-zxgoblin` numa folha; `paleta.py --cores 4` num recorte liso do corpo: mais de duas fatias grandes é luz pintada ou degradê (seção 5.11).
    - **Correção:** `4-criaturas.md` (repintura ou máscara).
    - **Tamanho:** médio a grande. **Depende do dono:** só se pedir repintura.

12. **Efeitos fora da linguagem de tinta.** (Dono: `diagnostico/7-efeitos.md`.)
    - **O que é:** o projétil de runa é uma esfera com `Sprites/Default`, de brilho uniforme; discos de borda esfumada e efeitos que não recebem névoa são [suspeita].
    - **Evidência:** [leitura] `Palette.Glow` e `Scripts/Runtime/Combat/Projectile.cs` (linha 34); [visto] `Builds/Windows/hud/hud-2.png` (19/12, herói antigo): uma bolinha amarela chapada sobre o capim.
    - **Onde:** `Scripts/Runtime/World/Palette.cs`; `Scripts/Runtime/Combat/Projectile.cs`.
    - **Checagem:** C5 e C7.
    - **Confirmar:** `-zxhud`, foto `<nome>-2` (duas runas lançadas antes dela); `-ilha -zxrunas` não lança nada.
    - **Correção:** receitas 5.1 e 5.3 de `7-efeitos.md`.
    - **Tamanho:** pequeno a médio. **Depende do dono:** não.

13. **As capturas de noite dos bichos não fixam o clima.** Mudou de dono: o item mora em `diagnostico/6-luz-e-clima.md` e o aviso em `references/bancada.md`. Aqui fica só o cuidado: não compare dois `<nome>-noite` como antes e depois.

14. **Documentos em conflito com o código.**
    - **O que é:** `Docs/Regiao-Vale-Inicial.md` linha 210 descreve traço em árvore (o código tirou de árvore, arbusto e pedra e deixou em `tronco`, `toco` e `ponte`); a Bíblia (linha 492) pede sombras suaves e o herói tem faixa dura; a Bíblia (linha 43) exclui raridade por cor e o GDD a adotou; a Bíblia (linha 495) ainda pinta a corrupção de roxo-magenta, do jogo de origem, e a lore deste jogo (linha 90) a faz ferrugem com veios prateados.
    - **Evidência:** [leitura] dos quatro documentos, de `RegionWorld.cs` (`kind.Outline = false`) e de `Scripts/Domain/Materials.cs` linha 113 (`lasca_ferrugem`).
    - **Onde:** `Docs/Regiao-Vale-Inicial.md`, `Docs/Biblia-de-Design.md`, `Docs/GDD.md`, `Docs/Lore.md`.
    - **Checagem:** nenhuma direta (define o critério de C2 e C5).
    - **Confirmar:** não se confirma em captura: é atualização de texto.
    - **Correção:** acertar os documentos pelo código e pela lore; a seção 3 já segue os dois.
    - **Tamanho:** pequeno. **Depende do dono:** só as sombras suaves contra a faixa dura (pergunta do rosto em `diagnostico/3-personagens.md`).

15. **"Paleta por região" ainda não tem mecanismo.**
    - **O que é:** existe uma região; o que varia por região é só a escala da névoa.
    - **Evidência:** [leitura] `FogDistanceScale = 3.4f` em `RegionWorld.cs` (linha 267); outro parâmetro por região: não encontrado.
    - **Onde:** `Scripts/Runtime/Gameplay/RegionWorld.cs`; `AtmosphereController.cs`.
    - **Checagem:** C5, no futuro.
    - **Confirmar:** não se aplica hoje.
    - **Correção:** parâmetros de cor por região, quando houver a segunda (com `6-luz-e-clima.md`).
    - **Tamanho:** grande. **Depende do dono:** sim (a paleta de cada região).

16. **A medida larga de C5 não mede tinta: reprova a Anahí sem motivo e deixa passar a divergência do item 1.**
    - **O que é:** a caixa `heroi` do roteiro de cor pega cabelo, calça, pele e fundo. Na Anahí o quarto mais escuro da caixa é cabelo preto-violeta e calça vermelha, não sombra: `d_matiz_sombra` dá 53° a 110° em quatro das oito fotos (10 h e 23 h), sem que tinta nenhuma tenha mudado. No Kaya, com as mesmas tintas, dá 3° a 42°.
    - **Evidência:** [medido] em 23/12 com `paleta.py` e as caixas do roteiro nas fotos de vista fixa de `Builds/vis/base/cor-anahi` e `cor-kaya`; às 10 h com céu limpo o matiz "de sombra" dela sai 353° contra 85° do mundo (capim).
    - **Onde:** cabeçalho de `roteiros/cor-heroi-no-mundo.txt`; `references/rubrica.md` (C5, critério de 40°).
    - **Checagem:** C5.
    - **Confirmar:** não pede o jogo: `paleta.py` nas fotos da base com caixas apertadas na camisa (peça clara nos dois heróis) e na terra do caminho.
    - **Correção:** uma caixa apertada por herói no roteiro e a rubrica dizendo qual caixa vale para cada número; peça a quem mantém `roteiro.py` e `references/rubrica.md`.
    - **Tamanho:** pequeno. **Depende do dono:** não.

## Vistos em 23/12, com dono em outro arquivo

- Copas em xadrez na primeira vista do jogo: [visto] em `Builds/Windows/shot-vale.png` e [medido] com `xadrez.py` (0,35% da faixa do pomar; janela mais pontilhada 27%, em x 1150, y 319). Dono: `diagnostico/5-ambiente.md` (C1). É a primeira imagem que o dono do jogo vê.
- Cabelo contra o sol sem borda de luz: [visto] em `Builds/vis/base/folha-contraluz-kaya.jpg`. Dono: `diagnostico/3-personagens.md` (C4).

## Perguntas para o dono

As seis que travam a folha de estilo. Rosto, cabelo, noite, poente e chuva têm as suas nos diagnósticos de `3-personagens.md` e `6-luz-e-clima.md`.

1. A sombra dos personagens deve ter a mesma cor azulada da sombra do cenário, ou continuar mais quente e arroxeada, como é hoje?
2. De longe, o contorno dos personagens deve ir sumindo aos poucos (como hoje nos moradores) ou continuar visível (como hoje no herói)?
3. A magia de raio (Faísca) deve ter uma cor só em tudo: amarela, violeta ou azul-branca?
4. Um inimigo mais forte deve ter a mesma cor de aviso em todas as espécies? E a barra de vida dele deve ter a cor do corpo (hoje o goblin comum é verde com barra vermelha)?
5. De dia o campo é bem mais colorido que o herói, que se destaca pelo contorno e pela camisa clara: está bom assim, ou ele deve chamar mais atenção?
6. No inventário e na escolha do herói, ele deve aparecer com as mesmas cores que tem no vale, ou pode ter uma luz de vitrine própria?
