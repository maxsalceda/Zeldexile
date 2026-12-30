# Especialista 8: Engenheiro de desempenho gráfico

Decide **quanto custa cada quadro e onde o custo está** (processador, placa de vídeo, memória) e se uma mudança
visual cabe no orçamento. Também responde, com fonte, o que o jogo pode usar de DLSS, FSR, TAA e escala de resolução.

Caminhos: `Gameplay/`, `World/`, `Characters/`, `Combat/` e `Player/` ficam em
`Zeldexile/Assets/Zeldexile/Scripts/Runtime/`; `Scripts/Editor/`, `Scripts/Domain/` e `Resources/Shaders/`, em
`Zeldexile/Assets/Zeldexile/`; os `.asset`, em `Zeldexile/ProjectSettings/`; `Docs/`, `Builds/` e `AGENTS.md` partem
da raiz do repositório; `references/`, `diagnostico/`, `scripts/` e `roteiros/` são desta skill. No manual do Unity,
`M6/` é `https://docs.unity.com/en-us/engine/6000.6/manual/`, `M7/` é o mesmo com `6000.7`, e `CMP` é a página
`render-pipelines/choose-a-render-pipeline/feature-comparison.md` (a tabela de comparação de pipelines).

> Conferido no código em 23/12/2026; números de linha valem só para esse dia. Marcas de evidência: **[leitura]** li
> no código ou em documento; **[conta]** calculei; **[suspeita]** hipótese sem prova no executável; **[visto]** abri
> a imagem; **[medido]** um programa ou o jogo deu o número (digo o arquivo). Etiquetas de tipo de técnica:
> **[princípio]** vale em qualquer pipeline; **[Built-in]** é próprio do pipeline de hoje e muda na migração.

**Sumário:** 1. Missão e limites · 2. O que o jogo tem hoje · 3. Regras da casa · 4. Sintoma → causa · 5. Técnicas
e receitas · 6. Como capturar e o que olhar · 7. Critérios de aceite · 8. Armadilhas · 9. Quando passar a bola

## 1. Missão e limites
**É deste especialista:** o protocolo de medida e a leitura dos números (checagem **C8** inteira, em
`references/rubrica.md`); o lado do custo da **C9**, antes e depois de cada implementação (toda mudança visual
recebe aqui "igual", "mais caro" ou "mais barato", com o ruído do dia declarado); separar processador de placa;
contar desenhos, passadas e memória de vídeo; o custo de níveis de detalhe, instanciamento, sombras,
antisserrilhado, pós, skinning e transparências empilhadas; a tabela de trocas de nível e distâncias (2.3), que os
vizinhos citam; e a resposta sobre DLSS, FSR, TAA e escala de resolução (5.7).

**Entrega a outro** (arquivos em `references/especialistas/`), sempre levando o preço: a imagem como um todo, a
coerência de cor (C5) e o que vale a pena pagar, a `1-direcao-de-arte.md`; passadas, variantes de shader e traço
(C2), a `2-shaders.md`; heróis e moradores (C3, C4), a `3-personagens.md` (aqui se mede com Kaya e com Anahí);
criaturas e seus níveis de detalhe, a `4-criaturas.md`; vegetação, casas, água e distâncias (C1), a
`5-ambiente.md`; luz, sombra, clima e pós (C6), a `6-luz-e-clima.md` (aqui se mede dia, noite e chuva na mesma
vista); partículas e golpes (C7), a `7-efeitos.md` (aqui se medem os piores quadros, não a aparência).

**Só o dono decide:** a meta (quadros por segundo, resolução, placa); trocar aparência por custo (menos MSAA,
sombra mais curta, menos luzes, escala de resolução); opções gráficas no jogo; a data da migração para URP e da
subida de versão do Unity; voltar ao Direct3D 12; ferramenta de terceiros (PresentMon); e código de medida novo
dentro do jogo, que é mudança no jogo e pede build (proponha antes: `references/bancada.md`, seção 11).

## 2. O que o jogo tem hoje
### 2.1 Base
| Item | Valor | Onde | Marca |
|---|---|---|---|
| Motor e pipeline | Unity 6000.6.4f1, Built-in, Forward, espaço Gamma, câmera HDR | `Zeldexile/ProjectSettings/ProjectVersion.txt`, `GraphicsSettings.asset` (`m_CustomRenderPipeline: {fileID: 0}`, `m_DefaultRenderingPath: 1`), `ProjectSettings.asset` (`m_ActiveColorSpace: 0`), `Scripts/Editor/PostProcessSetup.cs` | [leitura] |
| API gráfica | Direct3D 11 de propósito; `-force-d3d12` tenta o 12 | `Scripts/Editor/WindowsBuild.cs` (`UseDirect3D11`) | [leitura] |
| Tipo de build | `BuildOptions.None`: não é build de desenvolvimento; o Profiler do Unity não se liga a ele | `WindowsBuild.BuildFromSavedScenes` | [leitura] |
| Qualidade | desde 26/12/2026 `UI/DisplaySettings.cs` ajusta por cima da "Ultra" (índice 5). Máxima: MSAA 8x até 2,6 milhões de pontos (FHD) e 4x acima, 4 cascatas, sombra até 150 m, `pixelLightCount 4`, `lodBias 2` vezes a raiz de altura/1080 (de 1 a 1,42). Alta: MSAA 4x, 120 m, `lodBias 1,7`. Média: MSAA 2x, 85 m, 2 cascatas, `lodBias 1,4`. Captura usa a Máxima (`-zxqualidade N` troca). Os outros cinco níveis existem no arquivo, mas de "High" para baixo o MSAA é 0 e o `lodBias` vai de 1 a 0,3 | `QualitySettings.asset` | [leitura] |
| Antisserrilhado e pós | MSAA 8x em FHD, 4x em 2K e 4K, + SMAA; Bloom, ColorGrading HDR, Vignette (Post Processing v2, 3.5.4, o único pacote de render do projeto). O pacote tem TAA, que não está ligado (5.7) | `Scripts/Editor/PostProcessSetup.cs` (linha 24); perfil `Zeldexile/Assets/Zeldexile/Settings/PosProcessamento.asset`; `Zeldexile/Packages/manifest.json` | [leitura] |
| Skinning | **na placa** desde 26/12/2026: `gpuSkinning: 1`, `meshDeformation: 2` (`WindowsBuild` grava). Na CPU, 22 MB de vértices iam para a placa a cada quadro e custavam 6 dos 10 ms do acampamento [medido]; a pele do herói tem `updateWhenOffscreen = true` | `ProjectSettings.asset`; `Characters/KayaBody.cs`, `SkinnedHero.cs` | [leitura] |
| Estatística de quadro | desligada: `enableFrameTimingStats: 0` | `ProjectSettings.asset` | [leitura] |
| Janela | tela cheia na resolução do monitor; as capturas, 1600x900 em janela; `bateria.py` fixa o tamanho em toda captura (`--janela`), e medida sem tamanho fixo não se compara | `ProjectSettings.asset`, `WindowsBuild.cs` | [leitura] |
| Oclusão | nenhuma: sem `CullingGroup` e sem oclusão assada (`m_OcclusionCullingData: {fileID: 0}` nas 4 cenas; o mundo nasce por código). O recorte é só por cone de visão e distância | busca em `Scripts/`; `Zeldexile/Assets/Zeldexile/Scenes/` | [leitura] |
| Máquina de medida | i9-13900K, 64 GB, RTX 4070 Ti (11.994 MB). Monitor a 144 Hz [suspeita, pela linha `Vale 4s: 144,0 FPS`] | `Docs/Regiao-Vale-Inicial.md`; `Builds/Windows/m20f-perf/bench.txt`; `Builds/Missao01/m01/campo.log` | [leitura] [medido] |

### 2.2 De que é feito um quadro
No Forward do Built-in, **o mesmo objeto é desenhado várias vezes por quadro**. É a conta que mais pesa aqui.

| Etapa | O que custa | Quem pede | Marca |
|---|---|---|---|
| Espelho do lago | segunda renderização da cena a 1/3 da largura (máx. 768 px), sem MSAA nem sombra, no máximo a cada 1/34 s. **Só roda** com a câmera entre 0,055 e 68 m acima da água, a menos de 78 m da margem e com o lago no cone de visão: na entrada do vale e na feira, a mais de 200 m, não roda [conta] | `World/Region/LakeReflection.cs` (`Visibility`, `BeforeCull`) | [leitura] |
| Pré-passada de profundidade | todo opaco (fila até 2500) desenhado uma vez com a passada `ShadowCaster` (manual do Unity, textura de profundidade da câmera) | câmeras com `DepthTextureMode.Depth`: `World/Atmosphere/NookShade.cs` e `SunShafts.cs`, `World/Underwater/UnderwaterView.cs`, `Gameplay/PrototypeWorld.cs`. Não conferi se a máscara de sombra a pediria de qualquer jeito | [leitura] |
| Sombras do sol | cada objeto que faz sombra, de novo, em cada cascata que o alcança; atlas de 4096x4096 | Ultra: 4 cascatas, 150 m | [leitura] [medido] |
| Máscara de sombra | 1 desenho de tela cheia | `m_ScreenSpaceShadows` | [medido] |
| Sombra de canto | 3 desenhos de tela a meia resolução (a medida e dois borrões, em `RGHalf`); cerca de 1 ms com a placa ocupada, segundo o documento do vale | `World/Atmosphere/NookShade.cs` (`OnPreRender`) | [leitura] |
| Cor (ForwardBase) | alvo MSAA 4x em RGBA de 16 bits | câmera HDR + Ultra | [medido] |
| Luz de ponto (ForwardAdd) | **mais um desenho para cada objeto que uma luz por pixel alcança**; as 6 lâmpadas mais próximas são forçadas a ser por pixel, reavaliadas a cada 0,12 s | `World/Region/NearLights.cs` (`Always = 6`, `Pause`, `ForcePixel`) | [leitura] |
| Contorno | casco invertido: o objeto com traço é desenhado outra vez (9 shaders com `Cull Front`) | `Resources/Shaders/ToonOutlineTextured.shader`, `FoliageOutline.shader` | [leitura] |
| Transparentes | sem pré-passada; cada camada paga o pixel inteiro (fumaça: até 84 flocos por chaminé; chuva: até 4.200 gotas) | `World/Region/Buildings.cs:285`, `World/Atmosphere/WeatherEffects.cs:238` (`maxParticles`) | [leitura] |
| Tela cheia depois da cor | pirâmide do Bloom de 800x450 até 25x14 e de volta, SMAA, gradação e o que mais for de tela: 19 desenhos no quadro abaixo (não separei um a um) | Post Processing v2 e efeitos de câmera | [medido] |

**Um quadro real, contado** [medido]: `Builds/ValeBench/lago11/lagob_frame1483.rdc` (21/12/2026, Direct3D 11,
1600x900, herói anterior ao Kaya, câmera mergulhada no lago, **sem a passada do espelho**), lido com o RenderDoc
MCP em 23/12/2026. Vale como exemplo de proporção, não como retrato do vale de hoje.
- 398 desenhos: bloco de profundidade com 146 desenhos e 499.542 triângulos; 2 desenhos a 400x225 (feixes de
  `SunShafts`); outro bloco de profundidade com 41 e 256.199; 1 da máscara; cor com 189 e 632.173; 19 de tela
  cheia. Pela ordem, o primeiro bloco é a pré-passada e o segundo as cascatas [suspeita]. [conta] São 1,39 milhão
  de triângulos para uma passada de cor de 632 mil: 2,2 vezes. Uma malha de 84 mil aparece 4 vezes (eventos 75,
  1241, 1544, 2968): profundidade, sombra e duas na cor.
- Alvos a 1600x900: cor MSAA 46,1 MB + profundidade MSAA 46,1 + atlas de sombra 33,6 + cor resolvida 11,5 +
  profundidade da câmera 11,5 + máscara 5,8 + temporários do pós ~65 + outros ~17 = **~237 MB**; [conta] ~327 MB a
  1920x1080 e ~1,2 GB a 3840x2160. O processo inteiro usa hoje de 1.035 a 1.050 MB no pico, com Kaya ou Anahí
  [medido, `bateria.json` de `Builds/vis/base` e `base-2`, 1600x900].
- Peso dos heróis [leitura de `Docs/Personagem-Kaya.md` e `Docs/Personagem-Anahi.md`; não contei as malhas]: Kaya,
  191 ossos, corpo de 220 mil triângulos e cabelo de 72 mil; Anahí, 307 ossos, corpo de 203 mil, rosto de 17 mil
  com 54 formas e cabelo de 60 mil; nenhum tem `LODGroup`. [conta] São ~300 mil triângulos deformados na CPU e
  desenhados pelo menos 4 vezes (profundidade, sombra, cor, casco do traço). Quanto pesa em ms, ninguém mediu.

### 2.3 Trocas de nível e distâncias
Esta tabela é a fonte das distâncias de troca: `3-personagens.md`, `4-criaturas.md` e `5-ambiente.md` a citam.
**Conta do `LODGroup`** [conta]: `distância = caixa do grupo × lodBias / (2 × limiar × tan(campo de visão / 2))`,
até o centro da caixa; com `lodBias 2` (Ultra) e os 60° da câmera (`Gameplay/PrototypeWorld.cs`, linha 181), dá
`caixa × 1,732 / limiar`. **O campo muda jogando** (`Player/ThirdPersonCamera.cs`, linha 340): correndo abre até
64° (distâncias × 0,92), mirando o arco fecha a 51° (× 1,21) e em descanso (`RestAt`) vai a 44° (× 1,43). Casas e
natureza usam distância pura e não mudam com o campo.

| Coisa | Como troca | Distâncias | Troca suave? | Onde |
|---|---|---|---|---|
| Natureza instanciada (árvores, arbustos, rochas, troncos, pontes, seixos) | por célula de 50 m, `Graphics.RenderMeshInstanced` em fatias de 500 (`MaxMatrices`, linhas 69 e 492); recorte por cone de visão e distância | padrão `CloseDistance 20`, `MidDistance 45`, `LodDistance 140`, `HorizonDistance 380`, `DrawDistance 1500`; árvores 150 / 3000; arbusto 11 / 30 / 90 / 380; rocha 70 (grande 140) / 450 (2000) | funde numa faixa de 0,86 a 1 vez a distância (`Change = 0.86`, `_ZxLodBand`): cartões abrem e fecham um a um e o sólido troca por ruído fixo na tela, que **aparece como xadrez de 1 pixel** com a câmera parada (5.6) | `World/Region/InstancedNature.cs` (`Kind`, `Draw`), `Gameplay/RegionWorld.cs`, `Resources/Shaders/Foliage.cginc` (`ZxLodGrain`) |
| Vistas distantes | células além de `shadowDistance` + 50 m, sem traço e **fora do alcance de qualquer lâmpada** (`Batch.Lit`) são juntadas em envios comuns (`JoinFar`, `Join`); as que uma lâmpada alcança seguem separadas. A bandeira `-zxsoltos` (captura dos objetos soltos) também desliga essa junção: o custo dessa captura não representa o jogo | não se aplica | não se aplica | `InstancedNature.cs` (`Draw`) |
| Capim | células de 16 m, até 75 m, detalhe até 30 m; no máximo 6 células novas por quadro; sem sombra. Cada célula vai inteira numa chamada de `RenderMeshInstanced` (linha 538), **sem** as fatias de 500 da natureza | `drawDistance 75`, `detailDistance 30` | não conferido | `World/Region/StreamedGrass.cs` |
| Casas | `forceRenderingOff` entre a versão de perto e a de longe; a distância vai da câmera ao centro da casa, menos metade da largura | 78 m (volta a 83); quintal 112 / 118; cômodos 34 / 37 (celeiro 70 / 73) | **não: troca seca** | `World/Region/Buildings.cs` (`House.Update`, `NearReach`, `RoomReach`) |
| Estradas | `LODGroup` de duas malhas por trecho de 43,2 m de estrada (`RoadStrip.Stretch`) | [conta] **~56 m** com os 60° do jogo: o código mira 62 m (`Plain = 62f`) mas faz a conta para um campo de 55° (`Tan(27.5f)`, linha 212), e 62 × tan 27,5° / tan 30° = 55,9 m. Correndo ~52 m; mirando ~68 m. A conta trava em 0,99 (linha 214): trecho com caixa maior que 32 m troca mais longe, até ~76 m num trecho reto de 43,2 m [conta; nenhuma caixa foi medida] | **não** | `World/Region/PathRibbonBuilder.cs` (linhas 25 e 205 a 214) |
| Goblin, bugio, flamirubu | `LODGroup`: `LOD(0.11f, perto)`, `LOD(0.006f, longe)` | [conta] 15,7 vezes a caixa do grupo: ~24 a 47 m para caixas de 1,5 a 3 m. A caixa leva folga (`box.Expand` de 0,8 a 0,9 da diagonal) e é maior que o bicho: meça, não suponha | **não** | `Characters/GoblinActor.cs`, `BugioActor.cs`, `FlamirubuActor.cs` |
| Mapinguari | `LOD(0.14f)`, `LOD(0.004f)` | [conta] 12,4 vezes a caixa (folga de 1,4 da diagonal) | **não** | `Characters/MapinguariActor.cs` |
| Moradores | três níveis: 0.105 / 0.040 / 0.004, com `group.size = 1.75f` | [conta] ~29 m e ~76 m (16,5 e 43,3 vezes 1,75 m) | **não** | `World/Village/VillagerActor.cs` (linhas 159 a 161) |
| Geleca | três níveis: 0.016 / 0.008 / 0.003 (primeiro some o que há dentro do gel, depois os olhos) | [conta] 108 e 217 vezes a caixa | **não** | `Characters/GelecaActor.cs` (linhas 136 a 142) |
| Esculturas e poço | `LOD(0.10f, de perto)`, `LOD(0.005f, de longe)` | [conta] 17,3 vezes a caixa | **não** | `World/Region/Sculptures.cs` (linhas 81 a 84) |
| Objetos de um nível só | somem abaixo do limiar | `LooseProp` 0.011, `Scarecrow` 0.008, `FruitLadder` 0.007: já pequenos. As ferragens das pontes (`BridgeCarpentry`, 0.235) somem a 7,4 vezes a caixa [conta] | somem de uma vez | arquivos de mesmo nome em `World/Region/` |
| Cérebro dos inimigos | 15 vezes/s além de 50 m, 5 vezes/s além de 110 m, só enquanto calmos | `Distant`, `Remote`, `RestsAfar` | não se aplica | `Combat/EnemyBrain.cs` |

Nenhum `fadeMode`, `LODFadeMode` ou `animateCrossFading` em `Scripts/`, nem `LOD_FADE_CROSSFADE`, `unity_LODFade`
ou `dithercrossfade` nos shaders [leitura, por busca]: o `enableLODCrossFade: 1` da Ultra não tem quem o use, e fora
da natureza instanciada **toda troca é seca**.

### 2.4 O que se mede hoje, o que falta e como ler
| Medida | O que é | Limite |
|---|---|---|
| ordem `medir` de um roteiro `-zxponto` | tempo de parede do quadro (`Time.unscaledDeltaTime`): 30 quadros de espera, 2 s de amostra, mediana e 95%, VSync desligado (e não o religa) | HUD e inimigos **desligados** (salvo a linha `vivos`); amostra curta: ~400 quadros a 5 ms, menos de 170 a 12 ms [conta] |
| `-zxbench <pasta>` | 11 mirantes (3 s cada, linhas `ponto:<id>`) e sobrevoo de 60 s; `bench.csv` e `bench.txt` | HUD e inimigos **ligados**; não fixa hora nem clima; `media_ms` é **média** |
| `-zxbench <pasta> -zxcusto` | só `custo.csv`: ms da thread principal (do começo do `EarlyUpdate` ao fim de `FinishFrameRendering`), ligando e desligando peças dos inimigos (cérebro, corpo, `Animator`, desenho, colisor) e grupos em `entrada`, `vale_amplo` e `mirante`; aqui `media_ms` é **mediana** | não conta a espera pela placa; ~4 min [conta]. O jogo grava o nome com dois `;` dentro (`entrada;tudo;1`, em `RegionBenchmark.Costs`): 10 campos sob um cabeçalho de 8. Numa planilha as colunas escorregam; `custo.py` mostra como "mirante / grupo / rodada" |
| `-zxvale`, `-zxqueda`, `-zxlago -zxparte custo`, `-zxmoradores -zxparte custo`, `-zxcabelo` | mediana (e 95%, menos nos moradores) num lugar fixo: feira de dia e de noite (900 quadros cada), queda, quatro vistas do lago (700 quadros, com o pior quadro, as coletas de lixo e a lista `lentos [...]` dos quadros acima de 8 ms), praça com e sem moradores; o cabelo dá só o custo da simulação | um lugar ou um sistema cada; a bateria não as roda sozinhas: use `--paralelo 1` |
| `-zxvistas` | linha `ZXVISTAS`: triângulos, matrizes e lotes da natureza por mirante, com os que só fazem sombra | só a natureza instanciada; desenha fora da tela, **sem MSAA**: não julgue serrilhado nem folhagem por essas fotos |
| `gpu.py`, `bateria.py --gpu` | memória de vídeo dedicada do processo (pico e patamar) e uso do motor 3D, de fora, uma amostra a cada ~2 s | não diz qual desenho custa; captura curta tem poucas amostras: confie no pico |

- **Tempo de parede** soma processador, placa e apresentação; sozinho não diz de quem é a culpa (5.2). **Mediana**
  é o quadro típico; **95%** é o engasgo; **pior** costuma ser a primeira vez de alguma coisa. O texto de cada
  linha de log está em `references/bancada.md`, seção 7.
- **`lotes_natureza`** conta envios de `RenderMeshInstanced` (inclusive os só de sombra), não chamadas de desenho:
  cada envio volta em cada passada da seção 2.2, e o capim fica de fora. Vistas medidas: 306 a 1.293 lotes [medido,
  `Builds/Windows/m20f-perf/bench.csv`]. No `bench.txt`, a memória é do processador e o MB de `GPU:` é o total da placa.

**O que falta para a C8, e o que seria preciso** (conferido em 23/12/2026; onde diz "código no jogo", pede o sim
do dono e build):

| Falta | O que conferi | O que seria preciso |
|---|---|---|
| tempo de placa por quadro, chamadas de desenho, trocas de material, triângulos fora da natureza, alocação por quadro | [leitura] busca por `FrameTimingManager`, `ProfilerRecorder` e `ScalableBufferManager` em `Scripts/`: nada; `enableFrameTimingStats: 0` | código no jogo (5.4), ou o PresentMon de fora (5.2), que também pede o sim do dono; contagem de desenhos sem código: RenderDoc (5.3) |
| custo de uma luta | [leitura] só seis capturas desligam o VSync para medir (`LakeCapture`, `PlacesCapture`, `RegionBenchmark`, `ValleyCapture`, `VillagersCapture`, `WaterfallCapture`); nenhuma é de combate | código no jogo: amostrar o tempo de quadro dentro de `-zxcamp` ou `-zxgoblin` |
| custo do traço do herói | [medido] `-zxink` saiu com código 1 e "Ink capture requires the valley hero, its camera and the probe shader." com os heróis de hoje (`Builds/vis/base-3/tinta/tinta.log`); [leitura] exige `HeroLocks`, que só o herói antigo recebia (`Gameplay/InkCapture.cs`, `Characters/SkinnedHero.cs`) | código no jogo; enquanto isso, `medir` na mesma `foto` com o herói dentro e fora do quadro |
| outra máquina, placa média | [medido] os sete `bench.txt` de `Builds/` trazem a mesma máquina (i9-13900K, RTX 4070 Ti), todos em `Direct3D12` e "Ultra" | uma segunda máquina: só o dono |
| `-zxbench` em Direct3D 11 e `custo.csv` guardados | [medido] nenhum `bench.txt` de `Builds/` é de Direct3D 11 (os números de 22/12 só existem no texto de `Docs/Regiao-Vale-Inicial.md`) e não há nenhum `custo.csv` | rodar o protocolo 5.1 com a máquina livre: não pede código |
| ruído com uma janela só | [medido] os 25% de 23/12 saíram com duas janelas abertas e heróis diferentes | três rodadas do protocolo 5.1: não pede código |
| nível abaixo de Ultra | [leitura] nenhum código troca o nível; de "High" para baixo o arquivo desliga o MSAA (a folha perde a cobertura) e encurta o `lodBias` (as trocas secas chegam mais perto) | decisão do dono sobre opções gráficas; baixar o nível muda a imagem, não simula placa fraca |

### 2.5 Números de referência
| Quando e como | Números | Fonte |
|---|---|---|
| 17/12/2026, 1600x900, D3D12 (10 mirantes) | entrada 2,82 ms (95%: 3,55), vale_amplo 2,24, bosque 2,29, mirante 2,19, borda 1,13; sobrevoo 2,32 (pior 18,91); 76.993 objetos em 7.348 lotes; memória 556 / 821 / 48 MB | [medido] `Builds/Windows/m20f-perf/bench.csv`, `bench.txt` |
| mesmo build a 1920x1080 | entrada 3,08, vale_amplo 2,37, bosque 2,31, mirante 2,27, borda 1,22 | [medido] `Builds/Windows/m20f-hd/` |
| 19/12/2026, D3D12, 1920x1080, `-zxqueda` | mediana 2,41 ms com 95% de 2,58 ms (três medidas); no executável anterior, 2,39 e 2,57 | [medido] `Builds/itens/queda.log`, `Builds/itens/queda_antes/queda.log` |
| 22/12/2026, D3D11, 1600x900 | de 2,8 ms (borda) a 6,1 ms (entrada), sobrevoo 4,9; com a placa ~60% ocupada, entrada 13,2 → 11,5 ms entre dois executáveis | [leitura] `Docs/Regiao-Vale-Inicial.md`, "Desempenho" |
| feira de dia, mesma janela | 4,76 ms (95%: 12,3) em 21/12 contra 22,74 ms (95%: 35,1) em 22/12. **Executáveis diferentes** (o de 22/12 já tem os moradores) e, no de 22/12, a noite saiu mais rápida que o dia (13,1 ms): placa ocupada [suspeita]. Não é medida de ruído | [medido] `Builds/ValeBench/vale/v.log`, `Builds/ValeBench/final/a_vale.log` |
| 23/12/2026, D3D11, 1600x900, `medir` a 40 m do ponto de partida | 3,95, 4,55 e 4,96 ms (95%: 11,1 a 12,2) em três execuções do mesmo roteiro e do mesmo executável (duas com Kaya, uma com Anahí), **todas com duas janelas abertas juntas** e com Unity de outra sessão em teste; região pronta em 5,5 a 6,3 s | [medido] `Builds/vis/base/traco-kaya/traco-kaya.log`, `traco-anahi.log`, `Builds/vis/base-2/traco/traco.log`; resumo em `diagnostico/base-2026-12-23.md` |

Quatro lições. [conta] De 1600x900 para 1920x1080 são 44% mais pixels e o quadro subiu de 1% a 10%: naquele build,
em D3D12 e nesta placa, **o quadro não era limitado por pixel**; ninguém refez a conta em D3D11 nem no executável
de hoje (5.2). O mesmo executável variou 25% em minutos: um número sozinho não vale nada (5.1). Dois executáveis
medidos em dias diferentes não se comparam (a feira). E desde 21/12 o 95% anda a 2,5 vezes a mediana, quando em 17
e 19/12 ficava a 1,1 a 1,3 vezes: causa não identificada (seção 4).

## 3. Regras da casa
| Regra | Fonte | Por quê, e o que muda para o desempenho |
|---|---|---|
| Direct3D 11, não 12 | `AGENTS.md`; `WindowsBuild.UseDirect3D11`; `Docs/Regiao-Vale-Inicial.md`, "Pendências reais" | em D3D12 a placa parou de responder em 3 de 10 execuções (21/12/2026), com outro jogo pesado na placa; a causa não foi achada. Fecha a porta da resolução dinâmica do Unity e, depois de uma migração, do FSR 3 e do FSR 4 (5.7) |
| Toda mudança vai para o executável e é vista em captura | `AGENTS.md` | o dono testa no jogo. Medida feita no editor não conta |
| No máximo 2 janelas do jogo e 5 processos de Unity e jogo somados; nunca capturar com Unity em batch | `SKILL.md`; memória do dono (`limite-processos-unity.md`) | a máquina já foi a 100% de CPU. **Medida de custo usa 1 janela só** |
| Troca de nível de detalhe nunca à vista; nada piscando; conferir em movimento | gosto do dono (`gosto-visual-do-dono.md`) | ele repara andando. Ganho de custo que cria estalo visível é reprovado; 95% e pior quadro importam tanto quanto a mediana |
| Não há meta oficial (referência provisória: 60 quadros/s a 1080p em placa média); com a placa ocupada, só vale comparar dois executáveis medidos em seguida | `Docs/Regiao-Vale-Inicial.md`, "Desempenho" | não reprove por número sem perguntar ao dono; a segunda parte é a base do protocolo 5.1 |
| A folhagem depende do MSAA | `InstancedNature.cs`, linha 352 (`_ZxCoverage` só vale com MSAA > 1) | baixar ou desligar o MSAA muda a cara da mata: não é alavanca grátis, e é o que um upscaler temporal exigiria (5.7) |
| Não prometa o que o pipeline não tem; nada de fora sem o sim do dono | `SKILL.md`, "Regras da casa" | DLSS, FSR, TAA e escala de resolução se respondem com a seção 5.7, com fonte e preço; PresentMon e qualquer plugin esperam o sim |
| Conferir com Kaya e Anahí (`-zxheroi anahi`) | `AGENTS.md` | ossos, cabelo e malhas diferentes: custos diferentes |
| Outras sessões editam a mesma pasta | memória do dono (`sessoes-na-mesma-pasta.md`) | não conserte arquivo alheio; avise antes de build ou bateria longa |
| Migração para URP planejada para antes do lançamento | `Docs/GDD.md` | marque o que é só do Built-in e não invista pesado nele |

## 4. Sintoma → causa provável → onde olhar → como confirmar
| Sintoma | Causa provável | Onde olhar | Como confirmar |
|---|---|---|---|
| Quadro caro que cresce com a janela | custo por pixel: MSAA 4x em HDR, transparências, pós | `QualitySettings.asset`, shaders de fila transparente | a mesma vista em dois tamanhos de janela (5.2) |
| Quadro caro que não muda com a janela | muitos desenhos, vértices ou processador | `lotes_natureza`, seção 2.2 | `-zxbench -zxcusto`; RenderDoc (5.3) |
| Mediana boa e 95% ruim, com quadro lento em ritmo regular | **não identificada.** [medido] `Builds/ValeBench/lago/custo.log` tem um quadro de 8 a 12 ms a cada 32 a 35 ms de relógio [conta] nas quatro vistas, inclusive na entrada (longe do lago) e em duas debaixo d'água, onde o espelho não roda [leitura]: **não é o espelho do lago**. [suspeita] algo de fora, umas 30 vezes por segundo: a segunda janela do jogo ou outro programa na placa | lista `lentos [...]` do `-zxlago -zxparte custo` ([conta] período = quadros entre dois lentos × mediana + o lento) | o mesmo comando com `--paralelo 1` e nada mais na placa. Lista vazia: era de fora. Mesmo ritmo na vista `entrada`: é do jogo ou do driver, e pede medida de placa (5.4) |
| Quadro lento periódico só à beira do lago, câmera fora d'água | espelho do lago: a cena inteira de novo a cada 1/34 s. Nunca medido em separado | `World/Region/LakeReflection.cs` (`RenderMirror`) | `medir` na margem e a 100 m dela, mesma hora e clima, uma janela |
| Um "pior" isolado e alto | primeira vez de um shader (não há `ShaderVariantCollection`), célula nova de capim, coleta de lixo | `StreamedGrass.Refresh`; `coletas` no log do lago | coluna `pior_ms` do `bench.csv` alta com 95% bom = um quadro só; num roteiro, a mesma `foto` com `medir` duas vezes: se a segunda melhora, era primeira vez |
| Mais caro à noite na vila ou no acampamento | luzes por pixel: +1 desenho por objeto e por luz | `NearLights.cs`; shaders sem `noforwardadd` | `-zxvale` (feira de dia e de noite); RenderDoc nas duas horas |
| Mais caro na chuva ou perto de chaminé | transparentes empilhados | `WeatherEffects.cs`, `Buildings.cs` | `medir` com `tempo Clear` e `tempo Rain` na mesma `foto`, em dois tamanhos de janela (5.2) |
| Mais caro com muita gente ou bicho | skinning na CPU e 3 a 4 desenhos por corpo | `ProjectSettings.asset`; `LODGroup` dos atores | peças do `-zxcusto` (Animator, desenho); `-zxmoradores -zxparte custo` |
| Memória de vídeo que sobe com a janela | alvos MSAA em HDR e temporários do pós | seção 2.2 | `bateria.py --gpu` (pico); `list_resources` no RenderDoc |
| Objeto estala ao chegar perto | troca seca | tabela 2.3 | a prova do tipo de troca (5.6) |
| Estrada, bicho ou morador ao longe muda de forma quando o herói dispara a correr ou mira o arco, sem sair do lugar | [conta] o campo de visão muda e leva junto o limiar de todo `LODGroup` (2.3). Se aparece jogando: [suspeita] | `Player/ThirdPersonCamera.cs`, linha 340 | duas `foto` do mesmo ponto, a ~54 m do centro de um trecho de estrada, com campo 60 e 64: a malha do trecho muda; depois o dono no jogo |
| Copa pontilhada em xadrez com a câmera parada | a faixa de fusão da natureza (2.3). [visto] quatro ou cinco copas do pomar em `Builds/Windows/shot-vale.png`; causa por leitura, distância daquelas árvores não medida: [suspeita] forte | `InstancedNature.cs` (`Change`), `Foliage.cginc` (`ZxLodGrain`) | é de `5-ambiente.md` (C1); a prova da natureza está em 5.6 |
| Número mudou sem o jogo mudar | ruído, segunda janela, placa ocupada | 5.1 | repetir o "antes" (A-2) com uma janela só |
| Número igual depois de mudança que devia pesar | o build não levou a mudança, a vista não passa por ela, ou a medida tem VSync (`-zxfield`) | `Zeldexile/Logs/build.log` | `comparar.py` dá `IGUAL` em todos os pares: a mudança não entrou |

## 5. Técnicas e receitas para este jogo
### 5.1 Protocolo de medida [princípio]
Resolve: número que muda sozinho. Custo: três rodadas em vez de uma.
1. **Antes de editar, no mesmo dia:** guarde o executável antigo (`references/bancada.md`, seção 8) e meça com
   ele; a base de 23/12/2026 é ponto de partida, não substitui a medida do dia. Feche o que usa a placa: sem Unity
   em batch, sem outra janela do jogo.
2. Rode A, depois B, depois **A de novo** (`antes`, `depois`, `antes-2`), com a mesma janela e os mesmos nomes de
   captura (`custo.py` casa as medidas pelo nome da pasta e da vista):
   `python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --exe Builds/vis/<assunto>/exe-antes/Exzel.exe --saida Builds/vis/<assunto>/antes --janela 1600x900 --gpu "bench:-zxbench"`.
   Para lugar, hora e clima certos, use um roteiro com `medir` (`"pontos:-zxponto Builds/vis/<assunto>/<nome>.txt"`,
   gerado por `roteiro.py matriz`; gramática na bancada, seção 4). Captura com `medir`, `-zxbench` ou `-zxcusto` a
   bateria roda **sozinha**; as outras que escrevem custo no log (2.4) pedem `--paralelo 1`; `--ensaio` só confere.
3. Compare:
   `python .claude/skills/salceda-stylized-rendering-director/scripts/custo.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2`.
   Com `--piso` (pode vir mais de uma vez), o ruído de cada medida é a maior diferença entre o antes e os pisos,
   nunca menos que 6% (no 95%, o dobro). Sem `--piso` o programa **supõe 25,6%** e escreve "suposto" no veredito: é
   o pior caso de 23/12 (entre duas medidas do Kaya no mesmo executável, cada uma com outra janela do jogo aberta junto). Um piso só é uma amostra só.
4. **Amostra que presta:** 95% tirado de menos de ~600 quadros balança, e o `medir` colhe de 170 a 500: para
   julgar engasgo, rode três vezes e fique com a mediana das três, ou use as capturas de 700 e 900 quadros (2.4).
5. Relate mediana e 95%, janela, API, heróis, o ruído medido e se a placa estava livre (com `--gpu`, o resumo da
   bateria traz o uso 3D dos outros programas e quantos Unity e jogos de outras sessões havia). O protocolo
   funcionou se `antes` e `antes-2` diferem bem menos do que a mudança que se quer julgar; perto dos 25% de 23/12,
   a máquina não estava livre e a rodada não vale.

### 5.2 Processador ou placa? Sem tocar no jogo [princípio]
- **Dois tamanhos de janela.** Meça a mesma vista com `--janela 1280x720` e `--janela 1920x1080`. Se o custo
  acompanha os pixels (2,25 vezes entre as duas), o limite é pixel. Se quase não muda, é desenho, vértice ou
  processador. É o teste que diz se um upscaler valeria a pena (5.7). A bateria avisa que tamanho fora de 1600x900
  fica gravado no registro: o jogo do dono abriria nele.
- **Thread principal.** `custo.py <pasta>` põe na mesma tabela, cada uma com o tipo, as linhas
  `<mirante> / tudo (...) / N` do `custo.csv` (`-zxcusto`: mediana, só processador) e a `ponto:<mirante>` do
  `bench.csv` (média, parede). Parecidas: o limite é o processador. Parede bem maior: placa ou thread de desenho.
- **Uso da placa.** Com VSync desligado, a coluna `uso_3d_pct` de `<nome>-gpu.csv` perto de 100% indica limite de
  placa. Só vale com a placa livre (`uso_3d_outros_pct` baixo), e é uma amostra a cada ~2 s.
- **De fora do processo** (ferramenta de terceiros, não instalada; pede o sim do dono): o PresentMon (Intel,
  licença MIT) grava uma linha de CSV por quadro apresentado, sem tocar no jogo. Pelo README do aplicativo de
  console (2.3.1): opções `--process_name`, `--output_file`, `--timed`, `--terminate_on_proc_exit`; colunas
  `MsBetweenPresents`, `MsCPUBusy`, `MsGPUBusy`, `MsGPUWait`; o usuário precisa estar no grupo "Performance Log
  Users". Prova: os quadros lentos da seção 4 com `MsGPUBusy` alto são da placa; com `MsCPUBusy` alto, do
  processador (essa leitura das colunas é minha, não do README).

### 5.3 Contar desenhos e memória com o RenderDoc [Built-in, na leitura das passadas]
Resolve: saber quantas vezes cada coisa é desenhada e quanto os alvos ocupam. Captura: receita na bancada, seção 10
(só com `-force-d3d11`; o arquivo sai com sufixo `_frameN`; conta como uma janela do jogo). Leitura, testada em
23/12/2026 num arquivo antigo, sem abrir o jogo [medido]: `open_capture` (total de desenhos) →
`get_pass_statistics` (blocos por alvo: `Depth` é pré-passada ou cascata; `RT0+Depth` do tamanho da janela é a cor;
`RT0` em tamanhos que caem pela metade é o Bloom) → `list_resources` com `type: Texture` (alvos e texturas com
`byteSize` e `msSamp`) → `list_draws` (o mesmo número de índices repetido é a mesma malha em várias passadas) →
`diff_open` e `diff_stats` entre antes e depois (não testados). **Nunca tire milissegundos de uma execução
capturada:** o RenderDoc atrasa o jogo. Tempo de placa por desenho pede o visor de contadores dele e, em placa
NVIDIA, bibliotecas que não vêm junto (`renderdoc.org/docs/window/performance_counter_viewer.html`).

### 5.4 Medida de placa dentro do jogo [princípio; pede o sim do dono e build]
Resolve: C8 sem número de placa (primeira linha das faltas, em 2.4). Entraria em `Gameplay/PlacesCapture.cs`
(ordem `medir`) e em `Gameplay/RegionBenchmark.cs` (`Measure`), só escrevendo colunas a mais. Pelo manual da 6000.6:
- `FrameTimingManager` funciona no Windows com Direct3D 11, mas **vem desligado em build de lançamento**. Liga-se em
  Project Settings > Player > Other Settings > Rendering > Frame Timing Stats (`enableFrameTimingStats`, hoje 0). Os
  dados chegam 4 quadros depois, em ms: `cpuFrameTime`, `cpuMainThreadFrameTime`, `cpuRenderThreadFrameTime`,
  `gpuFrameTime` (zero = a placa não informou: tire esses quadros da conta em vez de somá-los).
- `ProfilerRecorder` lê, em build de lançamento, `Draw Calls Count`, `SetPass Calls Count`, `Triangles Count`,
  `Vertices Count`, `Shadow Casters Count`, `Visible Skinned Meshes Count`, `Render Textures Bytes` e
  `Total Used Memory`; **não** lê `Gfx Used Memory`, `Texture Memory`, `Mesh Memory` nem `GC Allocated In Frame`
  (memória de vídeo segue vindo de `gpu.py`). As páginas divergem sobre o recorder dispensar a opção acima: teste
  `recorder.Valid` e `gpuFrameTime > 0` e escreva "indisponível", não zero.
- Custo pequeno, nenhum risco na imagem; o peso da própria estatística não foi medido. Prova: o total de desenhos da linha nova bate com o RenderDoc da mesma vista. Fontes: `M6/analysis/graphics-performance-profiling/profile-rendering/frame-timing-manager/manager`, `.../frame-timing-manager/enable` e `M6/analysis/profiler/counters-reference`.

### 5.5 Alavancas
| Alavanca | Ataca | Como entra aqui | Custo e risco | Prova | Tipo |
|---|---|---|---|---|---|
| Menos luzes por pixel | desenhos `ForwardAdd` | `NearLights.Always` (6); `noforwardadd` no shader que não precisa (já em `Horizon` e `WaterLily`) | pequeno; muda a noite da vila (`6-luz-e-clima.md`) | `-zxvale` de noite; RenderDoc | [Built-in] |
| Menos quem faz sombra, sombra mais curta, menos cascatas | desenhos nas cascatas | `Kind.CastShadows = false` no que é miúdo (seixos, galhos, juncos, samambaias e flores já estão assim, em `Gameplay/RegionWorld.cs`); `shadowDistance`, `shadowCascades` | pequeno; sombra some à vista no limite | bloco de sombra menor no RenderDoc; `roteiros/matriz-luz-clima.txt` igual | [princípio] |
| Traço só até certa distância | desenho do casco | `Kind.OutlineDistance` (90 m padrão; árvores, arbustos e rochas já sem traço) | pequeno; C2 | `roteiros/traco-por-distancia.txt` | [princípio] |
| Menos pares malha-material por célula | envios de instância | `InstancedNature` (células de 50 m, fatias de 500) | médio; recorte mais grosso | `lotes_natureza`; RenderDoc | [princípio]; a chamada é [Built-in] |
| Materiais iguais, `MaterialPropertyBlock` | trocas de material | onde se cria material por objeto | médio; hoje não há contagem | `SetPass Calls Count` (5.4) | [princípio] (no URP vira SRP Batcher) |
| Menos camadas transparentes | pixel pago várias vezes | flocos de fumaça, gotas, névoa (`7-efeitos.md`) | médio; muda o efeito | dois tamanhos de janela (5.2) na chuva | [princípio] |
| MSAA 4x → 2x | memória e preenchimento | `antiAliasing` da Ultra | pequeno no código; **muda a folhagem** (menos degraus de cobertura): C1 | `-zxestavel` antes e depois, custo e `--gpu` | [princípio]; decisão do dono |
| Pós mais leve | os desenhos de tela cheia depois da cor | perfil do pós | pequeno; muda cor e brilho (C5) | não há bandeira que desligue o pós no jogo (não encontrado); contar os desenhos no RenderDoc | [princípio] |
| Menos pesos por vértice (a pele na placa já foi feita em 26/12/2026) | placa | `skinWeights` | médio; conferir as formas do rosto da Anahí e o traço | `-zxcusto`; `-zxkaya`, `-zxheroi anahi -zxrosto`, `-zxcabelo` sem mudança | [princípio] |
| Laço da natureza mais curto | thread principal | `InstancedNature.Draw` percorre todos os lotes a cada quadro | médio; o `-zxcusto` não isola a natureza | `custo.csv` antes e depois | [princípio] |
| Espelho do lago mais leve | o quadro em que a cena é redesenhada, **só à beira do lago** (2.2); não é a causa do 95% ruim do resto do vale (seção 4) | `LakeReflection.RenderMirror` copia a câmera do jogo: menos camadas, plano distante mais curto, ou refazer menos vezes | médio; reflexo pode ficar pobre ou atrasado (`5-ambiente.md`). Meça antes: o custo dele nunca foi isolado | `medir` na margem antes e depois; `-zxlago -zxparte fora` igual | [princípio] |
| Menos variantes de shader; aquecimento na carga | tamanho do build, carga, primeiro uso | diretivas dos surface shaders; `ShaderVariantCollection.WarmUp` (`2-shaders.md`) | médio; `novertexlight` muda a luz | linha `Exzel build: ... MB` em `Zeldexile/Logs/build.log`; `região ... pronta em N ms`; "pior" do sobrevoo | [Built-in] |

O que **não existe** no Built-in e chega com o URP: SRP Batcher, GPU Resident Drawer, oclusão na placa (tabela de
comparação de pipelines do manual 6000.6, `M6/CMP`; lido antes dos fatos de 5.7 e não relido). O Resident Drawer
vem desligado, e ele e a oclusão só valem em Forward+ ou Deferred+. O prazo do Built-in está em 5.7.

### 5.6 Troca de nível sem estalo [princípio]
Resolve: a regra do dono. Três saídas, da mais barata à mais cara: (1) **trocar onde a diferença cabe num pixel**,
afastando o limiar; (2) **fazer as duas versões coincidirem em silhueta e tom** no ponto de troca; (3) **fundir**.
Para `LODGroup`, o manual diz que o Unity só entrega o fator em `unity_LODFade` e a palavra-chave
`LOD_FADE_CROSSFADE`: quem mistura é o shader, e nenhum do projeto faz isso; nas casas, seria levar um peso por
casa ao material. Custo médio: durante a fusão as duas versões são desenhadas. **Fundir por pontilhado tem preço à
vista:** a natureza já funde assim, com ruído fixo na tela, e essa é a causa provável ([suspeita] forte: por
leitura, sem medir a distância das árvores) do xadrez de 1 pixel em quatro ou cinco copas do pomar na primeira
vista do jogo ([visto] `Builds/Windows/shot-vale.png`, x 940 a 1140, y 270 a 330; [medido] com `xadrez.py`: 3,47%
da caixa das copas com o padrão, contra 0,02% no capim da mesma foto). O conserto é de `5-ambiente.md`, seção 5.2.

| Tipo de troca | Como provar (nenhuma prova foi rodada ainda; sempre `foto` de um roteiro `-zxponto`, em PNG) |
|---|---|
| Casas | o truque da folga de `5-ambiente.md`, seção 6: a casa entra na versão de perto a 78 m e só sai a 83 m, então a mesma câmera a 80,5 m, vindo de perto e vindo de longe, dá as duas versões no mesmo enquadramento. `comparar.py --regiao` na caixa da casa mostra o que estala |
| `LODGroup` (estrada, criatura, morador, escultura) | não há como ter as duas versões do mesmo ponto. Três `foto` na mesma direção, com campo 60, a 3 m antes, 1 m antes e 1 m depois do limiar da tabela 2.3, sem a linha `vivos` (o bicho fica com o cérebro desligado). No comando abaixo, o piso mede o que 2 m de câmera mudam sozinhos, sem troca; `mudou` além dele é a troca |
| Natureza instanciada | a troca é uma faixa, não um ponto: `foto` da mesma árvore antes, dentro e depois da faixa (na troca dos 150 m: 125, 140 e 155 m). Na de dentro, `xadrez.py --regiao copa=x0,y0,x1,y1` mede o padrão parado, que `-zxestavel` e `cintilacao.py` não acusam: leia a coluna "xadrez %" e o mapa de `--saida`, e compare com a mesma copa fora da faixa (foto sem HUD e no tamanho em que o jogo gravou). Nas de fora, `paleta.py --regiao` na copa: tom igual nas duas versões é o que esconde o pontilhado |
| Todas | o dono andando e correndo no jogo: correr e mirar mexem no limiar de todo `LODGroup` (2.3) |

`python .claude/skills/salceda-stylized-rendering-director/scripts/comparar.py --antes <foto-1m-antes>.png --depois <foto-1m-depois>.png --piso <foto-3m-antes>.png --regiao x0,y0,x1,y1 --saida Builds/vis/<assunto>/troca`

**`-zxseco` não prova troca** [leitura]: `InstancedNature.Abrupt` leva `Change` de 0,86 a 1 (linha 316) **e** zera
`_ZxCoverage` (linha 352), e no `-zxestavel` ainda força MSAA 2x (`Gameplay/StabilityBench.cs`, linha 118). O par
com e sem ele difere em toda borda de folha do quadro, não só no objeto que trocou. Serve para ver **onde** a troca
seca estalaria, nada mais.

### 5.7 DLSS, FSR, TAA e escala de resolução
Lido no manual do Unity em 23/12/2026 (`M6/`, `M7/` e `CMP` estão em "Caminhos", no topo). A resposta muda com a
versão: releia as páginas antes de decidir. O que aparece como **não conferido** foi procurado e não achado.

| Técnica | Built-in (6000.6, 6000.7 e 7000.0) | URP na 6000.6, a versão do projeto | URP da 6000.7 em diante | Página |
|---|---|---|---|---|
| DLSS | não | não: só no HDRP | sim: DLSS 4, só Windows, em Direct3D 11, Direct3D 12 ou Vulkan | `M6/CMP`; `M7/CMP`; `M7/cameras/urp/change-resolution-scale-urp/upscaling-introduction.md` |
| FSR 2 | não | não: só no HDRP, só Windows | sim: só Windows, em Direct3D 11, Direct3D 12 ou Vulkan | `M6/cameras/resolution-scale/introduction.md`; `M7/render-pipelines/universal-render-pipeline/urp-reference/universalrp-asset.md` |
| FSR 3 e FSR 4 | não | a tabela não tem essa linha | sim: só Windows e **só Direct3D 12** | `M7/CMP`; `M7/render-pipelines/universal-render-pipeline/urp-reference/universalrp-asset.md` |
| FSR 1 | não | sim | sim | `M6/CMP`; `M7/CMP` |
| STP | não | sim: usa compute shaders (Shader Model 5.0), liga o TAA sozinho, não convive com resolução dinâmica | sim | `M6/cameras/urp/change-resolution-scale-urp/stp-upscaler.md`; `M6/cameras/resolution-scale/introduction.md`; `M7/CMP` |
| Ampliação por TAA ("TAA upsampler") | não | não: só no HDRP | não: só no HDRP | `M6/CMP`; `M7/CMP` |
| TAA (antisserrilhado; não amplia) | sim, pelo Post Processing v2: uma passada a mais com os vetores de movimento de todo objeto, sem ajuste para transparentes | sim; não convive com MSAA, resolução dinâmica nem camera stacking | célula cortada na leitura: **não conferido** | `M6/CMP`; `M6/render-pipelines/universal-render-pipeline/anti-aliasing.md`; `M7/CMP` |
| Resolução dinâmica por hardware | sim, mas no Windows só em DirectX 12 | sim: Vulkan, DirectX 12, Metal e consoles | igual à 6000.6 | `M6/CMP`; `M6/cameras/resolution-scale/dynamic-resolution/introduction.md`; `M7/CMP` |
| Resolução dinâmica por software | não | não, salvo XR | igual à 6000.6 | `M6/CMP`; `M7/CMP` |
| MSAA | sim, só em Forward | sim, só em Forward | igual à 6000.6 | `M6/CMP`; `M7/CMP` |

| Assunto | O que vale para este jogo (Built-in, 6000.6.4f1, Direct3D 11) | Página ou arquivo |
|---|---|---|
| Hoje | nenhum upscaler do Unity serve aqui, e subir de versão sem trocar de pipeline não muda isso: o Built-in segue sem DLSS, FSR e STP na 6000.7 e na 7000.0. Quando ele reduz a resolução, quem amplia é o filtro que a placa oferecer | `M6/CMP`; `M7/CMP`; `https://docs.unity.com/en-us/engine/7000.0/manual/render-pipelines/choose-a-render-pipeline/feature-comparison.md`; `M6/cameras/resolution-scale/introduction.md` |
| Caminho até o DLSS | "DLSS só no HDRP" vale para a 6000.6 e deixou de valer na 6000.7. São dois passos grandes, migrar para o URP **e** subir para o Unity 6.7; depois, instalar o pacote embutido da NVIDIA e, no URP asset, em Quality, pôr `Scaling Mode` em `Upscaling` e o DLSS 4 na lista **Upscaler Priority** (o URP usa o primeiro da lista que a máquina suporta; a lista substituiu o `Upscaling Filter`). FSR 2, 3 e 4 entram do mesmo jeito, com o pacote da AMD | `M7/whats-new/unity67.md`; `M7/cameras/resolution-scale/introduction.md`; `M7/cameras/urp/change-resolution-scale-urp/upscaling-set-up.md` |
| APIs | DLSS 4 e FSR 2 rodam em Direct3D 11, Direct3D 12 ou Vulkan: a regra do Direct3D 11 não os impede. FSR 3 e FSR 4 só rodam em Direct3D 12: ficam fora enquanto a regra valer | `M7/render-pipelines/universal-render-pipeline/urp-reference/universalrp-asset.md` |
| Exigências do upscaler temporal no URP da 6000.7 | Universal Renderer; pós-processamento ligado na câmera e no renderer; **MSAA desligado**; sem camera stacking; `Allow Dynamic Resolution` desligado; componente Universal Additional Camera Data | `M7/cameras/urp/change-resolution-scale-urp/upscaling-requirements.md` |
| Preço: MSAA desligado | hoje é o MSAA 4x que segura a borda das folhas: `_ZxCoverage` só liga com MSAA e o recorte usa `AlphaToMask` [leitura]. Sem ele a folha volta ao corte seco e a técnica temporal teria de fazer esse serviço: a C1 inteira se refaz | `World/Region/InstancedNature.cs`, linha 352; `Resources/Shaders/Foliage.shader`, `FoliageSurface.cginc` |
| Preço: vetores de movimento | [leitura, por busca] nenhum dos 64 shaders tem passada `MotionVectors`. [suspeita] O que o shader desloca no vértice (vento da folhagem em `ZxFoliageWind`, capim, casco do traço) sai com o vetor do objeto parado, e a técnica temporal deixa rastro ou borrão: cada um pede passada própria | `Resources/Shaders/` |
| Preço: shaders portados | os 62 são ShaderLab escritos à mão para o Built-in, 24 deles surface shaders (`#pragma surface`) [leitura], forma que o URP não tem (afirmado em `3-personagens.md`, seção 5; não reli página do manual sobre isso). Cada função de luz vira código próprio | `Resources/Shaders/` |
| TAA sem migrar | o Post Processing v2 instalado (3.5.4) tem TAA, escolhido por câmera no Post-process Layer, onde hoje está o SMAA. Exige vetores de movimento e textura de profundidade (o código pede `DepthTextureMode.Depth` e `MotionVectors`). Não amplia imagem, e vale a ressalva dos vetores acima. Se convive com o MSAA: **não conferido** (não há frase oficial, nem checagem no código do TAA) | `Zeldexile/Library/PackageCache/com.unity.postprocessing@141166b789e3/Documentation~/Anti-aliasing.md` e `.../PostProcessing/Runtime/Effects/TemporalAntialiasing.cs`; `https://docs.unity3d.com/Packages/com.unity.postprocessing@3.5/manual/Anti-aliasing.html` |
| Resolução dinâmica | no Windows a página só lista DirectX 12, e o jogo abre em Direct3D 11. No Windows com Vulkan: **não conferido**. Os upscalers temporais do URP da 6000.7 pedem que ela fique desligada | `M6/cameras/resolution-scale/dynamic-resolution/introduction.md` |
| Prazo do Built-in | marcado "deprecated" desde o Unity 6.5, com suporte até o fim do ciclo do Unity 6.7 LTS; a versão em que sai não está decidida. A página de estratégia da Unity fala em suporte pelo menos até o fim de 2028; a data no manual: **não conferida** | `M6/render-pipelines/built-in-render-pipeline.md`; `M6/whats-new/unity65.md`; `https://unity.com/topics/render-pipelines-strategy-for-2026` |
| No disco | o projeto só declara `com.unity.postprocessing` 3.5.4. URP, HDRP e SRP Core 17.6.0 e os módulos NVIDIA e AMD 1.0.0 existem dentro do editor 6000.6.4f1, não no projeto. O SRP Core do editor já traz código de DLSS e FSR 2 atrás do define `ENABLE_UPSCALER_FRAMEWORK`, que não foi achado ligado: se o URP instalado já mostra a lista e o DLSS é **não conferido** (o manual da 6000.6 diz que não). Também **não conferido**: se o número é DLSS "4" ou "4.5" ("New in Unity 6.7" escreve 4.5; as outras páginas, 4) | `Zeldexile/Packages/manifest.json`; `C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Data/Resources/PackageManager/BuiltInPackages`; `M6/render-pipelines/universal-render-pipeline/urp-reference/universalrp-asset.md`; `M7/whats-new/unity67.md` |

| Sem migrar (nada disto foi testado aqui) | Como seria | Preço e risco |
|---|---|---|
| Tela cheia numa resolução menor | `-screen-width`, `-screen-height`, `-screen-fullscreen 1` | a HUD encolhe junto e quem amplia é a placa, com o filtro simples que ela tiver |
| Efeito próprio [suspeita] | câmera do mundo num alvo menor, ampliação por cópia e HUD por cima em resolução cheia | grande: `NookShade`, `SunShafts`, o pós e as capturas dependem do tamanho da câmera; risco alto para o traço fino e para a cobertura da folhagem (C1, C2) |
| FSR 1 portado à mão, como filtro dessa cópia [suspeita] | espacial (sem histórico nem vetores de movimento), em duas passadas, EASU (amplia reconstruindo bordas) e RCAS (nitidez), depois do pós. Licença MIT, com DirectX 11 na lista da página do produto (`gpuopen.com/fidelityfx-superresolution/`) | não é o FSR do Unity: é código nosso para manter |
| DLSS no Built-in [suspeita] | plugin nativo da NVIDIA ligado à mão, sem apoio do Unity | tudo da linha dos vetores de movimento, mais projeção tremida e cor antes do pós: não recomendo |

Antes de decidir: [conta] nesta placa, em 17/12 e em D3D12, 44% mais pixels custaram de 1% a 10%; se isso ainda
valer (dois tamanhos de janela, 5.2), ampliar imagem devolve pouco aqui. Numa placa média pode ser diferente, e
**ninguém mediu**. Prova de qualquer escala ou técnica temporal: `roteiros/traco-por-distancia.txt` com
`contorno.py`, e `-zxestavel`, nativo contra ampliado; ela passa por C1 e C2 antes de o custo contar, porque
traço fino e folha recortada são o que mais borra.

## 6. Como capturar e o que olhar
| Ferramenta | Mostra | Não mostra | Checagem |
|---|---|---|---|
| roteiro `-zxponto` com `medir` (`roteiros/matriz-luz-clima.txt` mede cada mirante na primeira hora da lista; `roteiro.py matriz --horas ... --climas ...` gera outro) | custo numa vista, hora e clima escolhidos | placa e processador separados; luta | C8, C9 |
| `-zxbench`; `"grupos:-zxbench -zxcusto"` é outra captura, com `--tempo 900` | `-zxbench`: 11 mirantes, sobrevoo, memória do processador, lotes da natureza. Com `-zxcusto`: só `custo.csv` (quanto pesa cada grupo na thread principal), sem mirantes nem sobrevoo | não fixa hora nem clima; não dá memória de vídeo nem custo de placa | C8, C9 |
| `bateria.py --gpu`, `gpu.py` | memória de vídeo (pico e patamar) e uso 3D do processo e dos outros programas | qual desenho | C8 |
| RenderDoc MCP | desenhos por passada, triângulos, alvos, texturas | milissegundos | C8, C9 |
| `custo.py` | recolhe `Custo ...` (`medir`), `quadro mediano ...` (`-zxvale`, `-zxqueda`, `-zxlago`), `Moradores: custo ...`, o custo do `-zxcabelo`, `bench.csv`, `custo.csv`, `bench.txt` e `bateria.json`; diz o tipo de cada número e compara antes e depois | não mistura tipos (média do bench, mediana do `medir`, só processador do `custo.csv`); `Vale 4s` aparece marcado e fica fora da comparação | C8, C9 |
| `comparar.py --regiao` | o que muda numa caixa do quadro entre duas fotos (prova de troca, 5.6) | movimento | C9, C1 |
| `-zxestavel`; `xadrez.py` | o primeiro, se uma economia fez a folhagem cintilar; o segundo, o pontilhado parado da faixa de fusão numa foto só | custo; um não vê o defeito do outro | C1 (de `5-ambiente.md`) |

- A gramática dos roteiros, a tabela completa de bandeiras e os limites de processos: `references/bancada.md`.
- **Com os dois heróis:** medida em que o herói aparece roda com cada um (`--herois kaya,anahi`), **uma janela por
  vez**: Anahí tem 116 ossos a mais e um rosto com 54 formas, e o custo pode não ser igual.
- **Sinal bom:** A contra A-2 com diferença pequena; depois contra antes "igual" ou "mais barato", com ruído
  medido e não suposto; lista `lentos` vazia. **Sinal ruim:** "MAIS CARO", "PIORES QUADROS MAIS LENTOS" ou "MAIS
  MEMÓRIA"; 95% a mais de 2 vezes a mediana (régua minha, não regra da casa; é como está hoje); memória de vídeo
  subindo com a janela mais do que a conta da seção 2.2 prevê.

## 7. Critérios de aceite
| Critério | Número | Sem número, o que vale |
|---|---|---|
| C8, custo do quadro | `custo.py` com `--piso`: "igual (dentro do ruído de N%)" ou "mais barato" em toda vista medida, com N dito no relatório | "MAIS CARO" ou "PIORES QUADROS MAIS LENTOS" só passa dizendo quanto, onde e o que se ganhou em troca. Veredito com "suposto" não fecha a C8: falta o piso |
| C8, orçamento | referência provisória: 16,67 ms a 1080p em placa média [conta de 60 quadros/s]. Nesta máquina, com VSync a 144 Hz, o quadro precisa caber em 6,94 ms [conta]; a entrada do vale já mediu de 6,1 a 7,5 ms em 22/12 (seção 2.5 e o documento do vale) | não há meta oficial: informe, não reprove. Proposta para o dono fechar: 95% dos quadros dentro do orçamento e 99% dentro de 1,5 vez ele |
| C8, memória de vídeo | `custo.py` compara pelo pico: mais de 50 MB para cima sai "MAIS MEMÓRIA" e é dito no relatório (fonte: `references/rubrica.md`, C8) | não há teto: informe |
| C9, lado do custo | três rodadas (A, B, A-2), mesma janela, uma por vez, com mediana e 95%, medidas no mesmo dia e antes de editar | sem "antes", diga isso; não fabrique um |
| Troca de nível | a prova do tipo de troca (5.6): casa, `dif%` da caixa no par da folga menor depois da correção; `LODGroup`, o par de 1 m antes e 1 m depois dentro do piso de deslocamento; natureza, copa sem xadrez dentro da faixa. Critério provisório, sem base medida | nenhuma troca visível andando nem correndo, julgada pelo dono no jogo; a foto parada não substitui isso |
| Escala de resolução ou técnica temporal | não há | C1 e C2 aprovadas pelos donos delas (`5-ambiente.md`, `2-shaders.md`) antes de olhar o custo |

## 8. Armadilhas
| Armadilha | Por quê | O que fazer |
|---|---|---|
| Duas janelas medindo ao mesmo tempo | toda medida de 23/12 saiu assim [medido, horários dos logs de `Builds/vis/base` e `base-2`], e `Builds/ValeBench/lago/custo.log` e `vale/v.log` têm a mesma hora (21/12/2026, 22:57), os dois com 95% a 2,5 vezes a mediana | a bateria já roda sozinha o que tem `medir`, `-zxbench` ou `-zxcusto`; nas outras capturas de custo (2.4), `--paralelo 1`. Ela não enxerga o que outra sessão abrir depois: leia no resumo quantos jogos e Unity havia |
| Culpar o espelho do lago pelo 95% ruim | o ritmo aparece igual onde o espelho está desligado (seção 4) | antes de mexer nele, prove com uma janela só e a placa livre que o quadro lento existe e que some longe do lago |
| `-zxfield` mede com VSync ligado | `Vale 4s: 144,0 FPS, mediana 6,9 ms` é o monitor, não o jogo [medido] | não compare essa linha (`custo.py` a marca e a deixa de fora) |
| O relógio anda e o clima é sorteado | 1 s real = 1 min de jogo (`GameMinutesPerRealSecond`, em `Scripts/Domain/WorldClimate.cs`), e o clima sai sem semente a cada 4 h de jogo (`new System.Random()` em `World/Atmosphere/AtmosphereController.cs`): um `-zxcusto` de ~4 min pode pegar chuva no meio [conta] | para condição fixa, `-zxponto` com a hora na `foto` e `tempo Clear` |
| Captura fora da tela não tem MSAA | `-zxvistas`, `-zxarvores`, `-zxkaya`, `-zxcorpo`, `-zxmaos` e `-zxcabelo` desenham num `RenderTexture` sem `antiAliasing` (só `-zxrosto` pede 4x) [leitura, `Gameplay/*Capture.cs` e `*Bench.cs`] | para julgar MSAA, cobertura de folha ou escala de resolução, a `foto` do `-zxponto` e o `-zxestavel`, que leem a tela |
| Tomar por medida a conta da tabela 2.3 | as distâncias de `LODGroup` são [conta] sobre caixas que ninguém mediu, e mudam com o campo de visão | fotografe antes de afastar um limiar (5.6) |
| `-zxseco` como prova de troca | desliga a faixa de fusão e a cobertura das folhas juntas, e no `-zxestavel` ainda força MSAA 2x | as provas por tipo de troca (5.6) |
| O que a medida não enxerga | `-zxcusto` não conta a placa, e mudança que só pesa nela sai igual; número de editor não é número de executável; baixar o nível de qualidade não simula placa fraca (2.4) | medida de placa (5.2, 5.4); para placa fraca, outra máquina |
| Tempo limite da bateria | `bateria.py` fecha a captura em 420 s (código 124), e o `-zxbench -zxcusto` leva uns 250 s com a máquina livre [conta] | `--tempo 900` |
| Documento atrasado | a tabela antiga de `Docs/Regiao-Vale-Inicial.md` é de D3D12 com 40.407 objetos, e a lista de técnicas ainda fala em traço de 60 a 160 m, que `RegionWorld.cs` desligou em árvore, arbusto e rocha (`kind.Outline = false`). A nota do dono sobre o RenderDoc ainda chama o D3D12 de padrão | confira no código antes de citar |

## 9. Quando passar a bola
- A economia muda a imagem (MSAA, sombra, luzes, distâncias, pós): leve ao especialista dono daquele aspecto
  (seção 1), com o número na mão, e só volte a medir depois que ele aceitar a imagem.
- A troca de nível aparece: a tabela e a conta são daqui; o conserto é de `5-ambiente.md` (casas, estradas,
  natureza), `4-criaturas.md` (bichos) e `3-personagens.md` (moradores).
- A pergunta é "quanto é aceitável?" ou "dá para ter DLSS?": a decisão é do dono; leve o número, a vista, a foto e
  o caminho da seção 5.7. Faltou medida que pede código (5.4) ou ferramenta de terceiros (5.2): proponha ao dono.
- A captura não roda, some ou trava: `references/bancada.md`. A skill `unity-perf:unity-performance` serve só pelos
  princípios (medir antes de mexer, separar processador de placa); o que nela for de URP ou celular não vale aqui.
