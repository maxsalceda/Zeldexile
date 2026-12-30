# Diagnóstico 2: shaders, 23/12/2026

> Foto tirada por leitura de código; confirme na captura antes de agir; risque o item quando resolver.

O código de cada item foi reaberto nesta data. Passaram pelo executável ou por imagem existente: o item 6 (rodado), o xadrez do item 3 (visto e medido numa foto do jogo) e a medida de traço do item 1 (refeita nas fotos da base). O resto é leitura. Marcas: **[leitura]** li no código, na configuração ou em documento; **[conta]** calculei com números lidos; **[suspeita]** hipótese sem prova no executável; **[visto]** abri a imagem; **[medido]** um programa ou o jogo deu o número.

Caminhos: relativos à raiz do repositório. `S/` = `Zeldexile/Assets/Zeldexile/Resources/Shaders/`; `R/` = `Zeldexile/Assets/Zeldexile/Scripts/Runtime/`; `E/` = `Zeldexile/Assets/Zeldexile/Scripts/Editor/`. Roteiros em `roteiros/` da skill; gramática e bandeiras em `references/bancada.md`; receitas e tabelas em `references/especialistas/2-shaders.md` (abaixo, só `2-shaders.md`). Linhas valem para esta data. Toda captura respeita o limite de 2 janelas do jogo e não roda junto com Unity em batch (`bateria.py` cuida disso). Tamanho: pequena = um arquivo, uma tarde; média = vários arquivos e uma rodada de capturas; grande = toca todas as famílias.

Da mais grave para a menos grave.

### 1. O traço tem oito contas de largura em nove passes, e a do herói é em pixel cru com piso que nunca some
- **RESOLVIDO para os heróis em 29/12/2026** (`HeroLine.cginc`): lei própria, sem piso nem teto, igual em qualquer resolução. Continua aberto para morador, criatura, andirá e geleca. O resto do item é o retrato de 23/12.
- **O que é:** herói, equipamento, morador, criatura, andirá e geleca engrossam e somem por regras diferentes; a espessura do herói muda com a altura da janela, e de longe a tinta toma a figura.
- **Evidência:** [leitura] tabela da seção 2.4 de `2-shaders.md` (fonte da skill): herói, equipamento e liso antigo usam `clamp(px, 1.2, 3)` em pixel do aparelho, com 0,008 m (0,010 no liso antigo); morador e criatura escalam só o teto por `_ScreenParams.y / 1080.0` e deixam o piso sumir; andirá não tem piso; a geleca prende 0,011 m entre 1,4 e 4,5 px; `ToonOutline` e `FoliageOutline` são em metros; o ramo `ZX_HERO` é a oitava conta, morta. [conta] com campo de 60°, a 1080: a 5,35 m, herói 1,40 px, criatura 1,36, morador 0,91; a 50 m, herói 1,2 px, criatura 0,23, morador sem traço. A 900 de altura o herói já está no piso a 5,2 m (a câmera do jogo fica a 5,35 m); a 2160, a 3 m, tem 60% da espessura relativa de 1080, e além de 12,5 m, metade. [medido] com `contorno.py` nas fotos de `Builds/vis/base/traco-kaya` e `traco-anahi` (1600x900, caixas do roteiro; mediana, p10, p90 e `traco_pct`): Kaya a 3 m 2/1/3 e 3,9; a 15 m 2/1/3 e 12,7; a 40 m 2/1/4,6 e 19,4. Anahí a 3 m 2/1/3 e 4,3; a 15 m 2/1/4 e 14,9; a 40 m 1/1/3 e 19,3. [visto] em `Builds/vis/base/traco-kaya-15-40-marcado.jpg`: a 40 m a cabeça é um borrão escuro (o poste atrás do herói entra na caixa e conta como traço).
- **Onde:** `S/ToonOutlineTextured.shader` (passe `OUTLINE`, linhas 158 a 165); `S/TravelGearInk.shader` (68); `S/ToonOutlineSmooth.shader` (71 e 72); `S/Villager.shader` (71 a 74); `S/Goblin.shader` (76 a 80); `S/Andira.shader` (82); `S/Slime.shader` (174 a 177); `S/ToonOutline.shader`; `S/FoliageOutline.shader` (75 e 76).
- **Checagem:** C2 (toca C5 e C7). O dono da C2 é `2-shaders.md`; `3-personagens.md` responde em segundo lugar pelo lado de heróis e moradores, e `4-criaturas.md` pelo das criaturas. Este item é da lei.
- **Confirmar:** os três primeiros comandos do fim deste arquivo: o roteiro em 1920x1080 e em 1600x900, com os dois heróis, e `contorno.py` em cada distância. Criatura e morador: ver "O que falta para medir".
- **Correção:** receita R4 de `2-shaders.md`: uma lei em "pixels a 1080 de altura", com piso que some ao longe, num `.cginc` incluído pelos sete passes em pixel.
- **Tamanho:** média. **Depende do dono:** sim: a espessura de referência, se o traço some ao longe e a que distância.

### 2. A luz toon vive em sete funções que já divergiram
- **O que é:** cada família tem a sua função de luz (mundo, caverna, herói, olho, criatura, morador, liso antigo, mais a da trilha, que embrulha a do mundo); chuva, noite e cômodo foram levados à mão e não chegaram iguais a todas.
- **Evidência:** [leitura] `TexturedSurf` chama `ZxEnter` (linha 588) e escurece o albedo com `_ZxWetness` sem `(1 - zxRoom)` (589); `ToonSurf` (linha 46), `Goblin` (128) e `Villager` (189) multiplicam por `(1 - zxRoom)`. O termo de noite existe no herói, na criatura e no morador, não no mundo, e nenhum dos três olha `zxRoom`. `LightingToonSmooth` usa `ZxAmbient()` no lado de sombra, sem cômodo nem hemisfério. Limiares da sombra projetada: 0,35 a 0,65 (mundo, trilha, caverna), 0,4 a 0,6 (criatura, tecido do morador, liso antigo), 0,5 ± `unsure` (herói), 0,12 a 0,88 (olho e detalhes do rosto), cru (capim); a pele do morador guarda 45% da luz em sombra total [conta]. Piso do molhado: 0,68 (mundo, herói), 0,70 (criatura), 0,74 (morador), 0,72 (capim). [conta] com a sombra de tempestade (força 0,44) sobram 78% de luz dentro da sombra no mundo e 90% nas criaturas; na chuva (0,49), 54% e 56% (a tabela por clima é de `6-luz-e-clima.md`, seção 2.5).
- **Onde:** `S/ToonOutlineTextured.shader` (`TexturedSurf`, `LightingToonTextured`); `S/ToonLighting.cginc` (`ToonSurf`, `LightingToon`); `S/Cave.shader`; `S/Trail.shader`; `S/Goblin.shader`; `S/Villager.shader` (linha 217); `S/HeroEye.shader`; `S/ToonOutlineSmooth.shader`; `R/World/Atmosphere/AtmosphereController.cs` (`Apply`, linha 247).
- **Checagem:** C6 e C5.
- **Confirmar:** roteiro de `-zxponto` com `tempo Rain`, `portas abertas`, o herói dentro de uma casa ao lado de um morador, foto de perto; compare o escurecimento com `paleta.py`. Depois `roteiros/matriz-luz-clima.txt`.
- **Correção:** a conta de luz numa função pura comum (seção 5.3 de `2-shaders.md`) e a receita R2 para o limiar. O herói molhado sob teto é a receita M1 de `3-personagens.md`, e espera o dono (a pergunta está em `diagnostico/3-personagens.md`). A luz da noite nos personagens é decisão de `6-luz-e-clima.md`.
- **Tamanho:** pequena para o teto do herói; grande para a conta comum. **Depende do dono:** sim para o herói sob teto e para igualar limiares, porque muda a aparência.

### 3. Copas em xadrez com a câmera parada, e a folhagem que depende só de MSAA
- **O xadrez foi corrigido em 23/12/2026** (`5-ambiente.md`, item 1). Continua aberta a parte do MSAA.
- **O que é:** a troca de versão das árvores recorta as duas versões por um granulado preso ao pixel; parado, ele vira xadrez. A borda da folha usa cobertura por alfa com 4 amostras, e não há antisserrilhado temporal nem passe de vetores de movimento.
- **Evidência:** [visto] em `Builds/Windows/shot-vale.png` (1600x900), ampliando o pomar: várias copas com xadrez regular de 1 pixel, claro e escuro, ao lado de copas limpas. [medido] com `xadrez.py` nessa foto: `xadrez %` de 0,33 na faixa do pomar (`pomar=0,0.25,1,0.38`) e de 3,47 na caixa das copas pontilhadas (pixels 940,270 a 1140,330); a janela mais pontilhada tem 27% de pontos soltos. [leitura] `ZxLodGrain` usa o pixel da tela (`S/Foliage.cginc`, linhas 86 a 94) e a faixa vai de 0,86 a 1 vez a distância de troca (`Change`, `InstancedNature.cs` linha 316). Que a causa seja essa é [suspeita] forte: a distância daquelas árvores não foi medida. [leitura] `_ZxCoverage` é decidido por `cam.allowMSAA` e pela qualidade, não pelas amostras do alvo (linha 352): `-zxarvores` (`TreeBench.cs`, alvo de 1600x900 sem MSAA) desenha com a cobertura ligada, e as fotos `troca-45m` e `troca-150m` dela são versões de nível fixo lado a lado, sem faixa de dissolução. [conta] o tremor `flutter` do vento é cerca de 0,85 cm a 5 m de altura com peso e força 1: menos de um pixel a 1080 para lá de uns 8 m, e não cai com a distância (o `stir` dos tufos já cai 85% entre 18 e 70 m).
- **Onde:** `S/Foliage.cginc` (`ZxLodGrain`, `ZxLodSpray`, `ZxFoliageWind`); `S/FoliageSurface.cginc` (`ZxTreePaint`, `FoliageVert`, `FoliageFinal`); `R/World/Region/InstancedNature.cs` (`Draw`, `StepsOf`, `Change`).
- **Checagem:** C1.
- **Confirmar:** o quarto comando do fim deste arquivo (`xadrez.py`), antes e depois, na mesma foto e região; um roteiro `-zxponto` com a mesma árvore antes, dentro e depois da faixa; `-zxestavel -zxcausas` para o que se mexe (a variante que mais derruba `pisca_por_mil` aponta a causa). Não use `-zxarvores` nem o par com `-zxseco`, que desliga a cobertura junto e força MSAA 2x.
- **Correção:** receitas R6 e R9 de `2-shaders.md` do lado do shader; qual saída adotar na troca de versão é de `5-ambiente.md` (seção 5.2 dele; o item vizinho está em `diagnostico/5-ambiente.md`).
- **Tamanho:** média. **Depende do dono:** não para igualar o tom ou encurtar a faixa; sim se a saída for trocar o antisserrilhado.

### 4. Luzes adicionais sem degrau, e ausentes no capim, na água e nas vistas
- **O que é:** fogueira e lampião somam um degradê liso sobre a superfície de duas cores; o capim ao lado do fogo não recebe essa luz.
- **Evidência:** [leitura] todo ramo `UNITY_PASS_FORWARDADD` devolve banda vezes `atten` cru; nenhum shader declara `"ForwardAdd"` à mão; `Horizon` e `WaterLily` usam `noforwardadd`; `InstancedNature.WithoutLamps` (linhas 243 a 247) desliga o passe nas vistas; `S/Grass.shader` só tem `ForwardBase` e ilumina com `_ZxSunColor * _ZxKeyLight.y`. [suspeita] o clarão do raio chega ao capim só pelo ambiente.
- **Onde:** `S/ToonLighting.cginc` (`LightingToon`); `S/Grass.shader` (fragmento); `R/World/Region/InstancedNature.cs` (`WithoutLamps`).
- **Checagem:** C6 e C7.
- **Confirmar:** `-zxvale` (`pouso-noite`, `feira-noite`), `-zxcamp` (`-noite`), `-zxsquall` no quadro do raio; olhe a borda da poça de luz no chão e o capim junto ao fogo.
- **Correção:** receita R3 de `2-shaders.md` para o degrau. O capim perto do fogo é decisão de `5-ambiente.md` (item em `diagnostico/5-ambiente.md`), com o preço medido por `8-desempenho.md`.
- **Tamanho:** pequena para quantizar; média para o capim. **Depende do dono:** sim, se a luz do fogo deve cair em degraus.

### 5. A cor do traço à noite segue regras diferentes
- **O que é:** o traço do herói e do equipamento é uma cor fixa; o do morador e parte do da criatura escurecem com o ambiente.
- **Evidência:** [leitura] herói e equipamento: `_OutlineColor` (0,07; 0,05; 0,06) mais névoa; andirá: cor fixa; criatura: 45% de albedo escurecido vezes `ZxAmbient()`; morador: tom inteiro vezes `ZxAmbient()`. O comentário do ramo morto `ZX_HERO` (linha 176 de `S/ToonOutlineTextured.shader`) registra que o traço sem a luz do ambiente brilhava à noite; o ramo que vale hoje não tem esse termo. [conta, sem o termo de hemisfério] tecido de albedo 0,15 na sombra da noite fica perto de 0,05 no canal vermelho, abaixo dos 0,07 do traço: o traço pode sair mais claro que a roupa. [suspeita] na imagem.
- **Onde:** passes de contorno de `S/ToonOutlineTextured.shader`, `S/TravelGearInk.shader`, `S/Goblin.shader`, `S/Villager.shader`, `S/Andira.shader`.
- **Checagem:** C5 e C6.
- **Confirmar:** fotos às 23 h de `roteiros/cor-heroi-no-mundo.txt` e `-zxgoblin` (`-noite`); `paleta.py` com uma região no traço e outra na roupa.
- **Correção:** a cor do traço entra na lei única (receita R4 de `2-shaders.md`): multiplicar pelo ambiente como o morador já faz, na proporção que o dono escolher.
- **Tamanho:** pequena. **Depende do dono:** sim.

### 6. A captura que media traço e luz do herói não roda para Kaya nem Anahí
- **O que é:** `-zxink` exige um componente que só o herói antigo recebe.
- **Evidência:** [medido] em 23/12/2026: saída 1, nenhuma imagem e "Ink capture requires the valley hero, its camera and the probe shader." no log (`Builds/vis/base-3/tinta/tinta.log`; `Builds/vis/base-3/bateria.json` registra código 1 e 0 imagens). [leitura] `InkCapture.cs` linhas 129 a 137 (`GetComponentInChildren<HeroLocks>()`, erro e `Application.Quit(1)`); `HeroLocks.Fit` só é chamado em `SkinnedHero.cs` linha 120, dentro de `if (style.SkinnedModel == "heroi_meshy")`. Mesmo adaptada, ela desenha fora da tela com a câmera sem MSAA nem HDR (linhas 271 e 272), e a sonda de luz (`S/HeroLightProbe.shader`, linha 76) usa 0,4 a 0,6, diferente do `unsure` da superfície.
- **Onde:** `R/Gameplay/InkCapture.cs`; `R/Characters/SkinnedHero.cs`; `S/HeroInkProbe.shader`, `S/HeroLightProbe.shader`.
- **Checagem:** nenhuma hoje; servia a C2 e C3.
- **Confirmar:** já confirmado; o log acima basta.
- **Correção:** não é de shader: é código de captura do jogo, a propor ao dono (a seção 5 de `references/bancada.md` registra que ela não roda). Até lá o traço se mede com `contorno.py` nas fotos da janela.
- **Tamanho:** média. **Depende do dono:** sim, por ser código de captura.

### 7. `ToonOutlineSmooth` lê a projeção com sinal
- **O que é:** na câmera do jogo, que desenha em textura, a largura cai no piso e o empurrão vertical inverte: traço fino e só nas laterais.
- **Evidência:** [leitura] linha 71 usa `UNITY_MATRIX_P[1][1]` sem `abs`, e o empurrão é em espaço de vista; [conta] valor negativo no `clamp` devolve `_OutlineMinPx`. O comentário das linhas 129 e 130 de `S/ToonOutlineTextured.shader` descreve o mesmo efeito. Usam o shader com contorno: o aro do escudo (`SkinnedHero.EnamelShield`), o equipamento emprestado por `SkinnedHero.BorrowGear` e os modelos lisos de `ModelLibrary`. [suspeita] se alguma dessas peças aparece no jogo de hoje.
- **Onde:** `S/ToonOutlineSmooth.shader` (passe `OUTLINE`, linhas 71 a 75); `R/World/Palette.cs` (`SmoothToon`); `R/Characters/SkinnedHero.cs`.
- **Checagem:** C2.
- **Confirmar:** foto de perto de uma peça com esse material (o escudo aparece em `-zxtrava`, quadro `-escudo`; as armas no corpo, em `-zxequip`) e `contorno.py`: de perto o traço devia chegar a 3 px e cercar a peça inteira.
- **Correção:** `abs` no tamanho e a direção passando pela matriz de projeção, como no passe do herói; some na lei única (receita R4 de `2-shaders.md`).
- **Tamanho:** pequena. **Depende do dono:** não.

### 8. Variante instanciada sem material salvo
- **O que é:** dois materiais ligam `enableInstancing` em tempo de execução sem `.mat` em `Resources/Materials`; o projeto corta do build a variante instanciada que nenhum material salvo usa.
- **Evidência:** [leitura] `m_InstancingStripping: 0` em `Zeldexile/ProjectSettings/GraphicsSettings.asset`; `LooseProp.cs` linha 40 cria `Zeldexile/Camp` com `enableInstancing = true`; `ThermalEffects.cs` linha 41 faz o mesmo com `Zeldexile/Thermal`; `EnsureMaterials` só salva Folhagem, FolhagemContorno, Riacho, Peixe e Andira. Os dois desenham por renderer comum: sem a variante nada some, só não há junção. [suspeita] efeito: mais desenhos nos barris e nas chamas, imagem igual.
- **Onde:** `R/World/Region/LooseProp.cs`; `R/World/ThermalEffects.cs`; `E/RegionSceneBuilder.cs` (`EnsureMaterials`).
- **Checagem:** C8.
- **Confirmar:** RenderDoc com `-force-d3d11` perto de barris: `list_draws` e `get_draw_info` (um desenho com N instâncias, ou N desenhos). Para as chamas, uma captura que as ponha no quadro ([suspeita]: `-zxrunas -ilha`).
- **Correção:** salvar os dois `.mat` em `EnsureMaterials` e carregá-los como `InstancedNature.Make` faz, ou tirar o `enableInstancing` se a junção não compensar (o número é de `8-desempenho.md`).
- **Tamanho:** pequena. **Depende do dono:** não.

### 9. O shader do herói carrega o herói antigo (este arquivo é a fonte do inventário)
- **O que é:** ramos, propriedades e arquivos do modelo `heroi_meshy` continuam no shader que Kaya e Anahí usam, e multiplicam variantes.
- **Evidência:** [leitura] `ZX_HERO` só é ligado em `SkinnedHero.cs` (linha 659) para `heroi_meshy`; a keyword aparece 15 vezes em `S/ToonOutlineTextured.shader`, e cerca de 190 das 687 linhas estão em blocos dela [conta]; as propriedades `_Ink*` só valem nesse ramo; a linha de keywords da superfície tem 7 opções e a do contorno, 2. `S/HeroInk.cginc` entra no passe de contorno sem condição; `S/HeroSkin.cginc` e `S/HeroExpression.cginc` só com a keyword. As máscaras de pigmento `teal` e `trim` de `TexturedSurf` (linhas 557 a 566) agem em todo material sem `ZX_FACE`, `ZX_HAIR` ou `ZX_FACE_DETAIL` [suspeita: se tingem a roupa de hoje]. As sondas `HeroInkProbe` e `HeroLightProbe` só servem à `-zxink` (item 6).
- **Onde:** `S/ToonOutlineTextured.shader`; `S/HeroInk.cginc`, `S/HeroSkin.cginc`, `S/HeroExpression.cginc`; `S/HeroInkProbe.shader`, `S/HeroLightProbe.shader`; `R/Characters/SkinnedHero.cs`.
- **Checagem:** C5 e C8.
- **Confirmar:** `-zxkaya -zxparte couro`, com e sem `-zxheroi anahi`: compare a cor do tecido com a textura; no log de um build que recompile o shader, anote `After built-in stripping` antes e depois.
- **Correção:** com o sim do dono, apagar os blocos `ZX_HERO`, as propriedades `_Ink*`, os três `.cginc` e as duas sondas, e decidir o destino de `teal` e `trim` depois de ver se agem na roupa de hoje.
- **Tamanho:** média. **Depende do dono:** sim.

### 10. Dissoluções e sombras que não combinam entre famílias
- **O que é:** "virar pó" usa ruído em UV, e o tamanho do grão na tela depende do mapeamento de cada malha [suspeita]; o morador projeta sombra pelo `Fallback "Diffuse"`, sem `_ShadowPull`; água, geleca, peixe e andirá não recebem sombra projetada; tudo o que troca de nível por `LODGroup` troca a seco.
- **Evidência:** [leitura] `ZxDust(uv)` em `S/Goblin.shader` (linha 31); `S/Villager.shader` sem `addshadow`; só Grass e TrialGrass usam `SHADOW_ATTENUATION` entre os shaders de passes à mão; só Andira, Fish e Slime têm `ShadowCaster` próprio; não há `fadeMode` nem `LOD_FADE` em `R/` ou `S/`.
- **Onde:** os citados.
- **Checagem:** C7 e C5.
- **Confirmar:** `-zxgoblin` e `-zxmapinguari -zxparte luta` (grão do pó nos dois); `-zxmoradores -zxparte retratos-tarde` (sombra no rosto); `-zxslime` (`-margem`, sob árvore).
- **Correção:** uma por vez, cada qual com o seu antes e depois. A troca seca por `LODGroup` e as distâncias são de `8-desempenho.md` (seções 2.3 e 5.6 dele).
- **Tamanho:** pequena cada. **Depende do dono:** não.

### 11. Chão que não sabe que está dentro de casa
- **O que é:** `TerrainSurf`, `TrailSurf`, `MountainSurf` e `CaveSurf` não chamam `ZxEnter`; nos passes de contorno `zxRoom` vale 0.
- **Evidência:** [leitura] busca por `ZxEnter(`: só `ToonSurf`, Goblin, Villager, HeroEye, ToonOutlineTextured e Andira chamam. Terreno (linha 78) e trilha (113) molham sem `zxRoom`, só com `ZxUnderCanvas`. Casa, acampamento, ponte e relógio de sol não têm o problema: herdam por `ToonSurf` (seção 2.3 de `2-shaders.md`). Na caverna a falta pode ser de propósito: a luz dela vem assada. [suspeita] se há terreno ou trilha visível dentro de cômodo.
- **Onde:** `S/Terrain.shader`, `S/Trail.shader`, `S/Horizon.shader`, `S/Cave.shader`.
- **Checagem:** C6.
- **Confirmar:** `-zxlugares -zxparte casas` e uma foto de dentro para a porta aberta, de dia e com `tempo Rain`: procure chão com luz de fora ou molhado.
- **Correção:** chamar `ZxEnter` no começo de `TerrainSurf` e `TrailSurf` e multiplicar o molhado por `(1 - zxRoom)`, medindo o custo no terreno com a ordem `medir`.
- **Tamanho:** pequena. **Depende do dono:** não.

### 12. Dívida para a migração: Gamma, HDR, MSAA e constantes afinadas à mão
- **O que é:** limiares e cores literais foram afinados em Gamma; a borda das folhas depende do MSAA; 24 surface shaders e três `CommandBuffer` de câmera teriam de ser reescritos no URP.
- **Evidência:** [leitura] `m_ActiveColorSpace: 0`; busca por `#pragma surface` (24) e por `CommandBuffer` em `R/` (`NookShade.cs`, `SunShafts.cs`, `UnderwaterView.cs`); grade HDR Neutral em `E/PostProcessSetup.cs`. [leitura] dos fatos conferidos em 23/12/2026 (fonte: `8-desempenho.md`, seção 5.7): o Built-in não tem DLSS, FSR nem STP, e a resolução dinâmica dele só existe em DirectX 12 no Windows (o jogo abre em Direct3D 11); o caminho até o DLSS é migrar para o URP e subir para a Unity 6.7; o upscaler temporal do URP exige MSAA desligado. [suspeita] em Linear o Unity trata de modos diferentes o que vem por `SetGlobalColor` e por `SetGlobalVector`.
- **Onde:** `S/` inteiro; `R/World/Atmosphere/AtmosphereController.cs`; `E/PostProcessSetup.cs`.
- **Checagem:** C5 e C9.
- **Confirmar:** não há defeito a ver hoje; no dia da migração, `roteiros/matriz-luz-clima.txt` antes e depois com `comparar.py`.
- **Correção:** nenhuma agora; escrever o código novo como diz a seção 5.3 de `2-shaders.md`. A decisão de migrar e as opções estão com `8-desempenho.md`.
- **Tamanho:** grande. **Depende do dono:** sim.

## O que falta para medir

- **C2 em duas alturas de janela:** nunca capturada; não pede código, só rodar os dois primeiros comandos abaixo.
- **C2 de criatura e de morador a distância:** só existe roteiro do herói. `roteiro.py traco --u --v --distancias` gera as fotos num ponto qualquer, mas falta no jogo uma ordem de roteiro que ponha um morador ou uma criatura parada naquele ponto (`R/Gameplay/PlacesCapture.cs`).
- **C1 fora das 10 h, com chuva, com a câmera girando e com limite que reprove:** `-zxestavel` mede só céu limpo às 10 h e sai sempre com código 0 (`R/Gameplay/StabilityBench.cs`, `Application.Quit(0)`); pede parâmetros nesse arquivo (`references/bancada.md`, seção 11).
- **A distância das copas em xadrez:** um roteiro `-zxponto` com a mesma árvore antes, dentro e depois da faixa de troca transforma a [suspeita] do item 3 em [visto].
- **C3 e C4 em número:** nenhum programa mede área de sombra, manchas soltas ou borda de cabelo; depende da máscara por classe (`references/bancada.md`, seção 11). O critério é de `3-personagens.md`.

## Comandos (da raiz do repositório)

```
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/traco/antes-1080 --herois kaya,anahi --janela 1920x1080 "traco:-zxponto roteiros/traco-por-distancia.txt"
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/traco/antes --herois kaya,anahi --janela 1600x900 "traco:-zxponto roteiros/traco-por-distancia.txt"
python .claude/skills/salceda-stylized-rendering-director/scripts/contorno.py --regiao heroi=0.495,0.482,0.505,0.523 --json Builds/vis/traco/antes/traco-40m.json Builds/vis/traco/antes/traco-kaya/traco-kaya-traco-40m.png Builds/vis/traco/antes/traco-anahi/traco-anahi-traco-40m.png
python .claude/skills/salceda-stylized-rendering-director/scripts/xadrez.py --regiao pomar=0,0.25,1,0.38 --saida Builds/vis/copas/antes/vale-xadrez-mapa.jpg Builds/Windows/shot-vale.png
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/copas/antes --paralelo 1 "estavel:-zxestavel -zxcausas"
```

A janela de 1600x900 roda por último, porque o tamanho da última rodada fica no registro. A caixa de cada distância vem nos comentários do roteiro (a de 40 m está acima).

## Perguntas para o dono

1. De longe, o contorno do herói deve ir sumindo aos poucos, como o dos moradores, ou continuar sempre visível, como é hoje?
2. Num monitor maior (1440p ou 4K), o contorno do herói deve engrossar junto com a imagem? Hoje ele fica com os mesmos pixels, ou seja, mais fino na tela grande.
3. À noite, o contorno do herói deve escurecer junto com o resto, como o dos moradores e monstros? Hoje ele tem sempre a mesma cor.
4. A luz da fogueira e dos lampiões no chão deve ter borda marcada, como a sombra do sol, ou continuar em degradê suave?
5. Na chuva e na tempestade, a sombra dos monstros quase some enquanto a do chão ainda aparece. A sombra deve enfraquecer igual em tudo?
6. Posso apagar o que sobrou do herói antigo (o de antes do Kaya)?
