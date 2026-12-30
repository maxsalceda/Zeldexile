# Especialista 5: Artista de ambiente

Decide como o mundo é gerado e desenhado: relevo, árvores, arbustos, capim, rochas, água (lago por cima e por dentro,
riacho, cachoeira), estradas, casas e caverna, e as trocas de nível de detalhe entre eles. Responde primeiro por **C1**
e, em parte, por **C6** e **C9**.

**Sumário:** 1 Missão e limites · 2 O que o jogo tem hoje · 3 Regras da casa · 4 Sintoma → causa · 5 Técnicas e receitas ·
6 Como capturar e o que olhar · 7 Critérios de aceite · 8 Armadilhas · 9 Quando passar a bola

**Caminhos:** partem da raiz do repositório. `Shaders/` = `Zeldexile/Assets/Zeldexile/Resources/Shaders/`; `Textures/` =
`Zeldexile/Assets/Zeldexile/Resources/Textures/`; `Scripts/` = `Zeldexile/Assets/Zeldexile/Scripts/`; `Gameplay/` =
`Scripts/Runtime/Gameplay/` (as capturas, `RegionWorld`, `PrototypeWorld`); `Atmosphere/` = `Scripts/Runtime/World/Atmosphere/`;
`Underwater/` = `Scripts/Runtime/World/Underwater/`. Um `.cs` sem pasta está em `Scripts/Runtime/World/Region/`. `scripts/`,
`roteiros/`, `references/` e `diagnostico/` são pastas desta skill; `Builds/`, `Docs/` e `Tools/`, do repositório.

**Como ler.** Marcas de evidência: **[leitura]** li no código ou no doc; **[conta]** calculei de números lidos;
**[suspeita]** só a captura confirma; **[visto]** abri um arquivo que já existia em `Builds/`; **[medido]** número de um
programa da skill rodado em 23/12/2026 (digo a foto e a caixa). Na seção 2, o que não leva marca é [leitura]. Etiquetas
de tipo, na seção 5: **[princípio]** vale em qualquer pipeline; **[Built-in]** depende do que o projeto usa hoje e muda
numa migração. Tudo foi lido em 23/12/2026; número de linha vale só para esse dia. As deficiências ficam em
`diagnostico/5-ambiente.md`; aqui, o que dura.

## 1. Missão e limites

**É seu:** a geração do mundo (`Gameplay/RegionWorld.cs`, `Scripts/Runtime/World/Region/`), os shaders do cenário
(`Foliage`, `FoliageOutline`, `Grass`, `Terrain`, `Trail`, `House`, `Camp`, `Bridge`, `Sundial`, `Cave`, `Water`,
`Stream`, `Waterfall`, `Horizon`, `Matter.cginc`, `Meadow.cginc`), as texturas de árvore, as distâncias de troca e de
sumiço, o vento na vegetação, o relevo das superfícies, e o que existe no fundo do lago e na caverna: formas, plantas e
materiais (a luz e a névoa de lá são de `6-luz-e-clima.md`).

**O que você entrega a quem** (arquivos em `references/especialistas/`):

| Para | O quê |
|---|---|
| `2-shaders.md` | Pedidos de mudança em `Shaders/ToonLighting.cginc` (`ToonSurf`, `LightingToon`, `ToonFinal`) e `Shaders/Atmosphere.cginc`. São de todos: você usa, não muda sozinho |
| `6-luz-e-clima.md` | O que o cenário lê do céu (`_ZxSunColor`, `_ZxKeyLight`, `_ZxWind`, `_ZxAirTravel`, `_ZxWetness`, `_ZxSkyTime`) e os materiais que não seguem o sol ou a chuva pela conta comum (capim, água, chão e estrada) |
| `1-direcao-de-arte.md` | A tinta de sombra e a faixa de cada material do cenário (seção 2.9), para ele dizer se a diferença é intenção ou acidente |
| `3-personagens.md`, `4-criaturas.md` | Onde o cenário encosta no corpo: arbusto que cede ao herói, capim, água na canela, contorno em metros de mundo |
| `7-efeitos.md` | A fronteira entre água e partícula: névoa da cachoeira, respingo, bolhas, fumaça e fogo são dele; o lugar da chaminé e da fogueira é seu |
| `8-desempenho.md` | Custo por grupo, lotes e instâncias da natureza, o preço de qualquer passe a mais e todo pedido de medir em outra placa |

**Só o dono decide:** a aparência-alvo de qualquer coisa e se o resultado de uma correção basta (a regra já existe:
nenhuma troca à vista, seção 3); se o jogo terá níveis de qualidade sem MSAA; a meta oficial de desempenho; se casas e
árvores queimam e se a pedra gasta a arma (seção 3); para onde o mapa cresce. As técnicas daqui resolvem defeitos:
nenhuma referência vira alvo de aparência.

## 2. O que o jogo tem hoje

**Base:** Unity 6000.6.4f1, pipeline Built-in, Forward, Gamma, câmera HDR, Direct3D 11 de propósito (no 12 a placa travou).
Qualidade Máxima (`UI/DisplaySettings.cs`, sobre a Ultra de `QualitySettings.asset`): MSAA 8x em FHD e 4x acima, 4 cascatas, sombra até 150 m, `lodBias 2`,
VSync 1. Pós PPv2 3.5.4 com SMAA; o TAA desse pacote não está ligado e não há upscaler (seção 5.1). Campo de visão vertical
de 60° (`PrototypeWorld.BuildPlayer`); a câmera do jogo abre até 4° correndo e fecha até 9° ao mirar (`Scripts/Runtime/Player/ThirdPersonCamera.cs`).
**Tamanho do pixel** [conta]: `1,1547 × distância ÷ altura da tela`. A 1080 linhas, 1 pixel cobre 1,07 mm por metro de
distância; a 900 linhas, 1,28 mm. Faça essa conta antes de pôr contraste em qualquer coisa fina.

### 2.1 Como o mundo nasce
`RegionWorld.Awake` monta tudo em código a partir de `Zeldexile/Assets/Zeldexile/Resources/World/Regions/vale_inicial.json`:
terreno (uma malha e um colisor por setor de 200 m, grade de 2,5 m, `RegionTerrainBuilder.cs`), água (`RegionWaterBuilder.cs`),
estradas (`PathRibbonBuilder.cs`), casas (`Buildings.cs`), natureza instanciada (`InstancedNature.cs`), capim
(`StreamedGrass.cs`) e o anel de horizonte (`FarScenery.cs`, 1700 m em volta, grade de 25 m, não caminhável). Árvore, rocha
e chão de mata são malhas feitas em código (`StylizedTree`, `StylizedTreeCrown`, `StylizedRock`, `ForestFloor`). [visto] o
log de 23/12/2026 (`Builds/Windows/log-vale.log`) conta 75 140 objetos instanciados; o doc da região diz "cerca de 40 mil".

### 2.2 Natureza instanciada (`InstancedNature.cs`)
Células de 50 m (`CellSize`), até 500 matrizes por chamada, `Graphics.RenderMeshInstanced`. Além do alcance da sombra
mais uma célula (200 m), as células sem contorno e sem luz pontual por perto são juntadas em "vistas": as matrizes da
mesma versão, de todas essas células, vão num só desenho instanciado, com materiais `_vista`, sem o passe de luz
pontual (versões pintadas e plantas que boiam mantêm o material próprio). Distâncias por família, de `RegionWorld.Kind`
(fonte: `8-desempenho.md`, seção 2.3, que guarda a tabela de trocas; aqui vai o detalhe que o cenário usa):

| Família | Trocas de versão (m) | Some a (m) |
|---|---|---|
| Árvores (`arvore`, `cipreste`, `laranjeira`, `pereira`) | `_perto` até 20 · normal até 45 · `_meio` até 150 · `_lod` até 380 · `_longe` depois | 3000 |
| Arbusto | 11 · 30 · 90 | 380 |
| Rocha | 70 (grande: 140) | 450 (grande: 2000) |
| Tronco caído, toco · peças de ponte | 140 (padrão), se houver malha `_lod` | 380 · 1200 |
| Samambaia | 29 | 90 |
| Seixo e flores · raiz · galho, folhas, cogumelos · junco | não trocam | 90 · 65 · 80 (dois modelos: 45) · 140 |
| Árvore Anciã (`AncientTree.cs`, shader `AncientTree`, desde 28/12/2026) | madeira e copa 95 · 300 · 700; folhas em malha, sem recorte | nunca |

As versões `_perto`, normal e `_meio` são "pintadas" (miolo + cartões com textura); `_lod` e `_longe` são uma casca
fechada sem textura (`StylizedTreeCrown.Hull`), com a cor multiplicada por um tom quente (`sunlit`: 1,14 · 1,06 · 0,82).

### 2.3 Folhagem (`Shaders/Foliage.shader`, `Shaders/FoliageSurface.cginc`, `Shaders/Foliage.cginc`)
| Peça | Como é |
|---|---|
| Forma | Miolo opaco escuro + cartões de folha recortados por alfa. O miolo faz o vão entre dois cartões mostrar folha escura, e não o céu: é ele que deixa o recorte errar sem piscar |
| Recorte (`ZxTreePaint`) | Textura lida com `tex2Dgrad` e gradiente × 1,3; limiar 0,42 afiado pela derivada, `cover = saturate((t.a - 0.42) / max(fwidth(t.a), 0.001) + 0.5)`. Cartão visto de quina afina até sumir |
| Cobertura por amostra | `AlphaToMask On`; a global `_ZxCoverage` decide por câmera. Em 1, `clip(cover - 0.05)` e o alfa de saída vira máscara das 4 amostras; em 0, corte seco `clip(cover - 0.5)`. Quem liga é `InstancedNature.Draw`: `!Abrupt && cam.allowMSAA && QualitySettings.antiAliasing > 1`, que olha a câmera e a qualidade, **não** o alvo de desenho |
| Mips | `Scripts/Editor/TreeTextureImport.cs` importa `copas.png` com cobertura preservada no limiar 0,42, filtro Kaiser, trilinear, anisotropia 4. `araucaria.png` fica **sem** preservar, de propósito (seção 3) |
| Sombra | O passe de sombra devolve alfa 1 (o `AlphaToMask` vale nele também) e empurra o vértice para longe do sol; as árvores próximas projetam a sombra da malha `_meio`, não a própria |
| Vento e toque | `ZxFoliageWind` (`Foliage.cginc`): rajada larga comum (ruído de `root.xz * 0.045` levado por `_ZxAirTravel`), dobra pela altura e um tremor rápido, `flutter`. Os tufos pintados somam um tremular próprio, `stir` (`FoliageSurface.cginc`). `ZxFoliageYield`: ao toque do herói os ramos cedem um palmo e continuam cobrindo as pernas |
| Calma ao longe | São **dois termos de vento, e só um cai com a distância**: `stir` perde 85% entre 18 e 70 m; `flutter` não tem queda nenhuma e, [conta] com cerca de 1 cm a 5 m de altura, fica menor que um pixel além de uns 9 m a 1080 linhas (conta e conserto na receita R9 de `2-shaders.md`). As marcas feitas em código somem entre 12 e 44 m (`detail`); o desenho pintado em cada folha enfraquece entre 3 e 20 m (`calm`). Detalhe menor que um pixel só cintila |

### 2.4 Troca de versão de árvores, arbustos e rochas
Desde 23/12/2026 a troca é por **tempo**, não por faixa de distância (`InstancedNature.cs`). Cada objeto lembra a versão que
veste (`Batch.Version`). Ao cruzar o limite ele começa uma troca de 0,6 s (`ChangeTime`), que sempre termina, mesmo com a
câmera parada. Para voltar à versão mais cheia é preciso chegar a 95% do limite (`Return`): parado na linha, nada vai e
vem. Quem começa no mesmo décimo de segundo (`Tick`) é desenhado junto (`Slots` = 8 grupos por versão). Célula que estava
fora da vista e câmera que salta mais de 6 m num quadro (`Cut`) já chegam trocadas. Durante a troca, os cartões abrem e
fecham um a um (`ZxLodSpray`) e as partes sólidas trocam pixel a pixel por um ruído fixo na tela (`ZxLodGrain`), as duas
lendo `_ZxLodNow` (x chegou, y saiu, z em troca). Só a câmera do jogo tem essa memória: câmera de captura fora da tela
(`Draw` exclusivo) vê cada objeto inteiro, pela distância. A faixa de distância (`Change = 0.86`) ficou só no fim do
alcance das plantas pequenas: flores e seixos ainda rareiam de 77 a 90 m. `-zxseco` volta à troca num quadro só.
**Por quê:** na faixa por distância, as copas entre 129 e 150 m ficavam em xadrez enquanto a câmera não andasse. [medido]
com o mesmo roteiro nos dois executáveis: 0,31% → 0,02% da faixa do pomar em `-zxshot` (caixa `pomar=0,0.25,1,0.38`; pico de 28% → 16%); custo do quadro igual, dentro do ruído.

### 2.5 Capim (`StreamedGrass.cs`, `Shaders/Grass.shader`)
Células de 16 m, 3,6 tufos por m², 26 lâminas por tufo, desenhado até 75 m, no máximo 6 células novas por quadro. Até
30 m cada lâmina é geometria de 1,05 cm; de 16,5 a 29 m metade delas afunda e as outras alargam; depois a célula troca
para o tufo distante, de 13 lâminas de 2,2 cm, e de 52,5 a 75 m o capim encolhe para dentro do chão. Um passe só
(`ForwardBase`), `Cull Off`, sem `AlphaToMask` (é geometria) e sem passe `ShadowCaster`: **não projeta sombra**, **não
recebe luz pontual** e não entra na textura de profundidade. A luz é própria, fora do `LightingToon`: mistura
`_ShadowTint × ambiente` com `_ZxSunColor × _ZxKeyLight.y` conforme a sombra recebida. O `calm` (7 a 40 m) apaga 80% do
tom que distingue uma lâmina da vizinha e 45% do degradê da base à ponta: além de 40 m a lâmina tem menos de meio pixel
a 900 linhas e ainda carrega mais da metade do degradê [conta]. Chão e capim leem a mesma mancha de cor (`ZxGroundPatch`).
**Capim sem luz pontual tem este arquivo como fonte** (`diagnostico/5-ambiente.md`, item 6); os outros apontam para cá. O
preço de um passe de luz é mais um desenho por célula de capim que cada lâmpada alcança (fonte: `8-desempenho.md`, seção 2.2).

### 2.6 Água
| Peça | Arquivos | Fatos |
|---|---|---|
| Lago | `Shaders/Water.shader`, `RegionWaterBuilder.cs` | Malha de 3 m; normal por faceta (`cross(ddy, ddx)`); luz `smoothstep(0.0, 0.04, ndl)` com a direção da luz direcional; brilho estreito por faceta (`glitter`); cor pela fundura do leito sob o ponto (`TEXCOORD0` da malha: fundura, inclinação do leito, presença do lago), e só a borda, a espuma e o que nada perto da superfície pela `_CameraDepthTexture`; opaca de 3,4 m para baixo; transparente, não recebe sombra |
| Reflexo | `LakeReflection.cs` | Plano, a 1/3 da resolução (teto de 768 px), LDR, 1 amostra, sem sombras, no máximo 34 vezes por segundo, só perto do lago; `_ZxCoverage` vai a 0 enquanto ele desenha (folha de corte seco no reflexo); só a ondulação desvia a imagem: desvio que dependa da inclinação da câmera cria uma faixa de céu na margem distante |
| Riacho | `Shaders/Stream.shader` | Passo de 0,5 m; `uv.z` = quanto a fita cedeu a outra água (foz, saída, confluência); faixa extra de cada lado até a margem; fila `Transparent-1`; detalhe some entre 25 e 95 m |
| Cachoeira | `Shaders/Waterfall.shader`, `Waterfalls.cs` | Duas lâminas com `Textures/agua_queda`; encontro suave com a cena pela profundidade |

**Profundidade.** A câmera do herói pede a textura para a água (`PrototypeWorld.BuildPlayer`: `depthTextureMode |= Depth`);
`SunShafts`, `NookShade` e `UnderwaterView` também. Só entra nela quem tem passe `ShadowCaster` e fila até 2500 (manual
da Unity): capim e água, não. **Luz do lago** [conta]: `Atmosphere/AtmosphereController.cs` nunca deixa a luz direcional
abaixo de 9° (sol) ou 12° (lua), e as ondas (`_WaveHeight 0.1`, `_WaveScale 0.22`, em `RegionWaterBuilder`) inclinam a
faceta uns 3° no máximo: `ndl` fica acima de 0,10 e a rampa de 0 a 0,04 nunca age.

### 2.7 Casas, estradas e objetos
As distâncias abaixo têm fonte em `8-desempenho.md`, seção 2.3 (a tabela e a conta do `LODGroup` são de lá).
- **Casas** (`Buildings.cs`, `Update` de cada casa): a versão de perto entra a menos de 78 m (`NearReach`) e sai aos 83 m; os móveis entram a 34 m (`RoomReach`; celeiro 70) e saem 3 m depois; o quintal entra a 112 m e sai a 118 m. A distância (`away`) vai de `Camera.main` ao centro da casa, menos metade da largura dela; a troca é `forceRenderingOff` num quadro. Perto e longe usam o mesmo material (`Zeldexile/House`), cujo detalhe de matéria some entre 58 e 80 m.
- **Estradas** (`PathRibbonBuilder.cs`): fita com sulcos de roda na malha, em trechos; cada trecho tem um `LODGroup` de dois níveis, sem `fadeMode`. O código mira 62 m (`Plain = 62f`) mas faz a conta para um campo de 55° (`Tan(27.5f)`, linha 212); [conta] com os 60° da câmera, `62 × tan 27,5° ÷ tan 30° = 55,9 m`: a troca cai perto de **56 m** e muda com o campo de visão (correndo e mirando). Não projetam sombra. Material `Zeldexile/Trail`.
- **Esculturas e objetos** (`Sculptures.cs`, `LooseProp.cs`, `Wayside.cs`, `CampfireLook.cs`, `BridgeCarpentry.cs`, `LakeGarden.cs`): `LODGroup` de dois níveis ou de um só. Nenhum código usa `fadeMode`; nenhum shader declara `LOD_FADE_CROSSFADE` nem `dithercrossfade`: fora da natureza instanciada, toda troca é seca.

### 2.8 Relevo das superfícies
Três camadas, da maior para a menor. **Geometria:** pedra, tábua e telha são peças; os sulcos da estrada são malha; a
rocha é uma esfera cortada por planos de fratura; no terreno, triângulo com mais de 50% de rocha vira faceta de pedra
(`RockFacet`). **Matéria** (`Shaders/Matter.cginc`): 12 matérias em `Texture2DArray` (`_ZxMatter`, `_ZxRelief`) que
inclinam a normal e escurecem a fenda; some de 58 a 80 m nas casas e de 44 a 62 m em `Camp.shader`. **Sombra dos cantos**
(`Atmosphere/NookShade.cs`): meia resolução, some entre 34 e 58 m. O terreno apaga o detalhe fino pelo tamanho do pixel (`footprint`, por `ddx/ddy`), não só pela distância: é o modelo a seguir.

### 2.9 Tinta de sombra, largura da faixa e molhado, por material
`LightingToon` usa o `_ShadowTint` e o `_BandSoftness` de cada shader, e hoje eles diferem. Só o cenário está aqui; a
folha de estilo inteira, com personagens e criaturas, tem fonte em `1-direcao-de-arte.md`, seção 2.2:

| Material | `_ShadowTint` | `_BandSoftness` |
|---|---|---|
| Folhagem · Capim | 0,55 · 0,60 · 0,82 | 0,08 (com contorno 0,06) · capim não usa faixa |
| Terreno, estrada, caverna | 0,58 · 0,64 · 0,86 | 0,32 |
| Casa | 0,62 · 0,66 · 0,79 | 0,13 |
| Acampamento (`Camp`) / Ponte (`Bridge`) / Relógio de sol (`Sundial`) | 0,63 · 0,68 · 0,81 / 0,62 · 0,67 · 0,80 / 0,60 · 0,65 · 0,79 | 0,115 / 0,14 / 0,12 |
| Horizonte (`Horizon`) | 0,51 · 0,59 · 0,83 | 0,16 |
| Lago e riacho | 0,70 · 0,76 · 0,92 | não usam faixa |

Nenhum doc registra se a variação é intenção. O chão do vale usa 0,32: o 0,44 de `Scripts/Runtime/World/Terrain/FacetedTerrain.cs`
só é gravado dentro de `if (island ...)`, para a ilha de protótipo. `o.Alpha` muda a faixa e a tinta por pixel no
`LightingToon` (`band = lerp(0.42, _BandSoftness, Alpha)`): dois pedaços do mesmo material podem sombrear diferente.
Estrada e caverna passam por `LightingEarth` e `LightingCave`, que chamam o `LightingToon`; as pedras do riacho recebem faixa 0,17 em código (`StreamDetails.StoneMaterial`).

**Molhado** (`_ZxWetness`, de 0 a 1; quem publica é `6-luz-e-clima.md`, seção 2.10):
- **Casas, pontes, acampamento e relógio de sol molham.** `HouseSurf`, `CampSurf`, `BridgeSurf` e `DialSurf` começam com `ToonSurf(IN, o)` (`Shaders/ToonLighting.cginc`), como a folhagem e as rochas. Eles não escrevem o nome da global: uma busca por `_ZxWetness` nesses quatro arquivos volta vazia e engana.
- **A conta do `ToonSurf`:** `wet = _ZxWetness × (1 − zxRoom)`, `albedo × lerp(1, 0.68, wet × (0.4 + 0.6 × up))` e brilho `+ 0.35 × wet × up`. [conta] com a chuva cheia, a face virada para cima (telhado, tampo, degrau) escurece 32% e ganha brilho; a parede em pé escurece 13% e não ganha brilho; dentro de cômodo nada molha. Só o vidro da janela e a brasa trocam o albedo depois e escapam.
- **Contas próprias:** chão e estrada (`Terrain.shader`, `Trail.shader`: 91% menos molhado sob a lona, `ZxUnderCanvas`; a estrada desenha poças, `pond`); capim × 0,72 por igual; horizonte até × 0,73 fora da neve; a caverna só molha nas bordas de fora.

### 2.10 Contorno no cenário
Casca invertida em **metros de mundo** (`Shaders/FoliageOutline.shader`: `_OutlineWidth 0.03`, cor 0,10 · 0,11 · 0,09),
só em troncos caídos, tocos e peças de ponte; afina nos últimos 30% do alcance (70 e 90 m). [conta] 3 cm valem menos
de 1 pixel além de 28 m a 1080 linhas. A tabela de traço de todas as famílias tem fonte em `2-shaders.md`, seção 2.4.

### 2.11 Fundo do lago, plantas d'água e caverna (o que o código desenha)
| Peça | Arquivos | Fatos |
|---|---|---|
| Fundo do Lago Espelho | `Underwater/LakeBed.cs` (`Sow`) | O relevo é o do terreno. Semeia numa grade de 1,75 m (`Tile`), por fundura: nada a menos de 1,25 m; até 3,6 m, valisnéria e espada; de 3,6 a 12 m, bosques de elodea, cabomba, espada e valisnéria; de 12 a 26 m, carofícea, elodea rala e esponjas (cauxi); abaixo de 26 m, só esponjas. Floresta afogada abaixo de 12 m; rochas grandes abaixo de 5 m. [visto] `Builds/Windows/log-vale.log` de 23/12/2026: "fundo do lago com 9391 plantas e pedras" |
| Raso e fundo | `LakeBed.cs` (`Hidden`, `Show`) | O que está a menos de 3,4 m de fundura entra na natureza do vale (seção 2.2). O resto vai para uma segunda natureza instanciada e para as peças dos lugares, que só são desenhadas com a câmera abaixo de `Origin.y + 1,6` m e sobre a bacia (mais 20 m de folga): ligam e desligam **num quadro** (`forceRenderingOff`). O comentário do código diz que de cima o lago esconde o que fica mais fundo |
| Trocas e alcances (m) | `LakeBed.cs` | Troca · some: elodea 13 · 74; cabomba 9 · 52; valisnéria 13 · 58; espada 14 · 58; carofícea 8 · 40; rocha grande 45 · 95; rocha 26 · 75; árvore afogada 26 · 90; esponja e seixo não trocam e somem a 46 e 34. Usam a faixa pontilhada da seção 2.4: [conta] a elodea troca entre 11,2 e 13 m, bem perto da lente |
| Plantas | `Underwater/WaterPlants.cs`; `ZxCurrent` em `Shaders/Foliage.cginc` | Malhas feitas em código, folha a folha; a versão distante tem menos folhas, mais largas. `WindStrength −1` troca o vento pela correnteza (materiais `_afloat`); rochas e esponjas não se mexem |
| Lugares do fundo | `Scripts/Domain/Regions/LakeSites.cs`, `LakeBed.cs`, `Sculptures.cs` | 18 tipos (`LakeSiteKind`): torre do sino, nave, muro, poço, altar, coluna, tambor de coluna, guardião, cabeça, mão, arco de rocha, agulha, batel naufragado, canoa, três cristais (quartzo, ametista, topázio) e nascente. As peças de pedra, do muro ao batel, usam `Zeldexile/Sundial` (`Sculptures.Place`); a canoa, `Zeldexile/Camp`; os cristais, `Zeldexile/Quartz`, e cada um acende uma lâmpada do fundo (`UnderwaterView.Lamps`) |
| Margem | `LakeGarden.cs` | Taboa (troca a 41 m, some a 132 m, sem sombra nem contorno) e vitórias-régias (`Zeldexile/WaterLily`, com `LODGroup`) |
| Lapa da Mãe-d'Água | `CaveWorld.cs`, `Shaders/Cave.shader` | Rocha lida de `Zeldexile/Assets/Zeldexile/Resources/World/Lapa/lapa.bytes` (feita por `Tools/Caverna/lapa.py`), material `Zeldexile/Cave`. Galeria e bocas são sempre desenhadas; os salões (pinturas `Zeldexile/CavePaint`, lago `Zeldexile/CavePool`, tochas, cristais) só com a câmera a menos de 60 m de uma caixa de 82 × 62 × 80 m em volta do salão, também num quadro. Tocha: luz pontual de 9 m, sem sombra, que acende entre 24 e 14 m do herói |

- **De outros:** a luz, a névoa e os fachos debaixo d'água (`Underwater/UnderwaterView.cs`) e a luz assada da caverna (`_ZxCaveLight`) são de `6-luz-e-clima.md` (seção 2.9); os peixes (`Underwater/LakeLife.cs`), de `4-criaturas.md`.
- **O que já foi visto:** [visto] em fotos de 21/12/2026, de build anterior ao de hoje: `Builds/ValeBench/lago/folha-fundo.png` (22 lugares do fundo: areia com riscos de luz, bosques de elodea, rochas com limo, ruínas, cristais, floresta afogada) e `Builds/ValeBench/final/lug-lapa-1-trilha.png` a `lug-lapa-4-margem.png` (boca, tochas quentes, cristais frios, lago). Do build de hoje não há foto de lá.

### 2.12 Pétalas das árvores de flor (`BlossomPetals.cs`, `Shaders/Petal.shader`)

Desde 26/12/2026. Ipê-rosa, ipê-amarelo, jacarandá, flamboyant e quaresmeira (501 árvores) soltam pétalas que descem no
vento e pousam. Desde 27/12/2026 oito espécies sem flor soltam folha seca pelo mesmo caminho (`DryLeaf`; 65% das árvores delas,
até 8 por árvore), com queda mais larga e oscilante. [leitura, conferida no executável]

| Assunto | Fatos |
|---|---|
| Malha | Uma malha parada por quadrado de 48 m (`Cell`), só os nove em volta da câmera (`Reach 1`), feita em fatias de 1,5 ms por quadro. Cada pétala é um retângulo de 6 vértices dobrado na nervura; o contorno é desenhado no pixel. Sem colisor, sem sombra projetada, fora da textura de profundidade |
| Caminho | Sorteado uma vez por pétala (`Shed`): ponto da copa medido do modelo (`CrownOf`), queda de 0,75 a 1,25 m/s, deriva de 0,35 a 1,15 m/s no vento prevalente, pouso por `Field.Height` e `Physics.Raycast`; sem pouso em 26 m, a pétala não existe |
| Quantidade e cor | `TreeSpecies.Petals` × escala² (de 2 a 9 por árvore): ipê-rosa 5, flamboyant, jacarandá e ipê-amarelo 4, quaresmeira 3; cada uma no ar só 12 a 26% do ciclo (`air`). **Regra do dono (26/12/2026): só uma ou outra, às vezes;** com até 230 por árvore parecia chuva. Cor entre `PetalLight` e `PetalDeep` |
| Movimento | Todo no vértice: `cycle = frac(_Time.y * seed.y + seed.x)`; balanço e rajada de `_ZxWind` zeram na soltura e no pouso; a pétala cresce ao soltar e encolhe ao pousar |
| Contra a cintilação | Piso de 1,5 px (abaixo disso mantém o tamanho e perde opacidade: `fade = (size / drawn)²`); some entre 22 e 35 m; pequena na tela, gira só no plano da imagem (`small`); `AlphaToMask On` com borda de um pixel |
| Luz | `lerp(tinta de sombra · ambiente, _LightColor0 · (0,72 + 0,28 · frente), aberto · ZxCloudShadow)`; `aberto` é a sombra **só da própria copa**, um elipsoide contra a direção do sol. Não recebe o mapa de sombra: pétala debaixo da copa vizinha fica clara |

- **Medida da versão antiga, com muito mais pétalas (26/12/2026, 1600 × 900):** em volta da florada de `cds` 106, −432 ficam cerca de 3.400 pétalas; o quadro não
  mudou além do ruído do dia (florada 10,10 → 9,99 e 10,36 ms; duas rodadas iguais variaram até 0,37 ms).
- **Na bancada:** o lugar `florada` do `-zxestavel` (u 581, v 101, desde 26/12/2026) as tem à vista, mas a conta é do
  quadro inteiro, dominada por capim e copa: ela acusa piora grande, não isola a pétala. A cintilação só delas foi medida por uma sonda de teste, só com as pétalas sobre preto, que não ficou no
  jogo (`bancada.md`, seção 11).

## 3. Regras da casa

| Regra | Fonte | Por quê |
|---|---|---|
| Nada pisca, e nenhuma troca de nível de detalhe acontece à vista | Dono (memória `gosto-visual-do-dono.md`); `SKILL.md` | É o que ele mais rejeita; troca num quadro só conta como piscar. A regra já está dada: não se pergunta de novo, se cumpre |
| Superfície tem relevo de verdade; nada de "papel de parede" | Dono, 22/12/2026; `Docs/Regiao-Vale-Inicial.md` | Parede lisa com textura, janela pintada e rocha com triângulo à mostra foram chamadas de amadoras |
| Confira em movimento, não só em foto parada; efeito em quantidade começa pelo discreto | Dono | Cintilação e troca de nível não existem numa foto, e ele corrige o que parece artificial ou exagerado |
| O cenário não é recortado em volta do herói, e arbusto não "abre buraco" | Dono | Por isso `ZxFoliageYield` só dobra os ramos |
| Árvores, arbustos e rochas **não** têm contorno | Comentário em `RegionWorld.Kind` | Leem como massas macias; nas rochas, faces e grão carregam a forma. O doc da região (linhas 209 e 504 em 23/12/2026) ainda fala em contorno de perto: está desatualizado |
| Nas estradas, "a cor segue o relevo, nunca o contrário" | `Docs/Regiao-Vale-Inicial.md`; o dono aprovou em 23/12/2026 e pediu mais irregularidade | Sulco pintado em chão plano é papel de parede. `HeightField.Height` inclui o relevo da estrada, `Bare` não |
| Limiar de recorte 0,42 igual em três lugares: shader, importador e `.meta` | `FoliageSurface.cginc`, `TreeTextureImport.cs` | A cobertura dos mips é calculada para esse valor; mudar só um desfaz a correção |
| `araucaria.png` sem cobertura preservada | Comentário em `TreeTextureImport.cs` | As "cordas" da araucária ficam separadas; reforçadas, encheriam o cartão nos mips pequenos |
| Capim e estrada não projetam sombra; reflexo do lago a 1/3 e sem sombras | Código | Custo. São escolhas, não esquecimentos |
| A luz direcional nunca desce de 9° (sol) e 12° (lua) | `AtmosphereController` (dono do assunto: `6-luz-e-clima.md`) | Evita sombra virando no horizonte, e é o que mantém a rampa de luz do lago fora de ação (seção 2.6) |
| Mexeu no relevo perto da Mesa Nordeste, refaça a caverna | `Docs/Regiao-Vale-Inicial.md`, "Casas, ruínas e caverna" | A caverna é escavada no relevo e desencaixa |
| Nada no cenário anuncia o chefe da Mesa Norte | `AGENTS.md` | É segredo: nem placa, nem marco, nem trilha que aponte |
| Matérias físicas (flecha que crava na madeira, queimar, gastar arma) ainda não entram | Memória `materias-do-mundo.md` | O dono disse "ainda não" a juntar esse trabalho; incêndio e desgaste esperam decisão dele. Na pasta principal só existe a matéria visual; `Scripts/Domain/Matter.cs` e `-zxmateria` não foram encontrados |

## 4. Sintoma → causa provável → onde olhar → como confirmar

| O que se vê | Causa provável | Onde olhar | Como confirmar |
|---|---|---|---|
| Pontilhado em xadrez numa copa, com a câmera parada | Troca por tempo que não terminou (desde 23/12/2026 ela dura 0,6 s; se ficar parada, é defeito em `Sort` ou em `_ZxLodNow`) | `ZxLodGrain` (`Foliage.cginc`), `Change` (`InstancedNature.cs`), `sunlit` (`StylizedTreeCrown.Hull`) | `xadrez.py --regiao` na faixa das copas, com o mapa (seção 6); `foto` da mesma árvore a 125, 140 e 155 m: se só a de 140 m pontilha, é a faixa |
| Copa "ferve" ao andar | Recorte sem cobertura por amostra, tremor `flutter` sem queda (seção 2.3) ou sombra de cartão | `ZxTreePaint`, `_ZxCoverage`, `ZxFoliageWind` | `-zxestavel -zxcausas`: a variante que derruba `copas_por_mil` aponta a causa |
| Pétala piscando ou "formigando" sob árvore de flor | Pétala menor que o piso de 1,5 px, de perfil para a câmera, ou alcance grande demais | `Petal.shader` (`pixel`, `small`, `smoothstep(22, 35, range)`) | Foto de jogo sob a florada (`cds` 106, −432) e a 30 m; `-zxestavel`, lugar `florada` (seção 2.12) |
| Copa rala ao longe | Mips sem cobertura preservada, ou o viés × 1,3 do `tex2Dgrad` | `.meta` da textura, `TreeTextureImport.cs` | Retenção de cobertura da mesma árvore a 30, 80 e 140 m (seção 5.1) |
| Borda de folha em escada ou "gorda" na captura, limpa no jogo | Captura num alvo de 1 amostra com `AlphaToMask` ligado | Seção 6, coluna "não mostra" | Refaça com `-zxponto`, que fotografa a tela real |
| Casa "estala" a uns 80 m | Troca seca de malha e degrau de sombreado no mesmo ponto | `Buildings.cs` (`NearReach`), `House.shader` (`reach`, `o.Alpha = 0.5`) | Truque da folga (seção 6) |
| Estrada muda de forma a uns 56 m | `LODGroup` sem transição | `PathRibbonBuilder.cs` (`Plain`) | Três `foto` do mesmo trecho, campo 60, a 3 m antes, 1 m antes e 1 m depois da troca, com `comparar.py --piso` (receita em `8-desempenho.md`, seção 5.6) |
| Chuvisco no capim entre 20 e 75 m, ao andar | Lâmina menor que 1 pixel que ainda carrega o degradê da base à ponta | `Grass.shader` (`calm`, `_Widen`); `NearWidth`, `FarWidth` em `StreamedGrass.cs` | `-zxestavel`, movimento `lento`: no mapa, faixa acesa logo abaixo do horizonte (seção 6) |
| Capim apagado ao lado da fogueira, chão aceso | Capim não tem passe de luz pontual (seção 2.5) | `Grass.shader` | `-zxcamp` (`<nome>-noite`) ou `foto` às 23 h num acampamento |
| Na chuva, telhado bem mais escuro e brilhante que a parede da mesma casa | A conta do `ToonSurf` por face: 32% e brilho na face de cima, 13% na parede em pé (seção 2.9) | `ToonLighting.cginc` (`ToonSurf`) | A mesma `foto` com `tempo Clear` e `tempo Rain`; `paleta.py --regiao` no chão, na parede e no telhado |
| Facetas de 3 m faiscando no lago | Brilho por faceta (`glitter`); o limiar de luz não age (seção 2.6) | `Water.shader` (`glitter`, `glimmer`) | `foto` rasante contra o sol às 17,8 h, nos mirantes `margem_rasa`, `pomar_lago` ou `peninsula` |
| Reflexo em escada, pontilhado ou atrasado | 1/3 de resolução, 1 amostra, folha de corte seco, 34 por segundo | `LakeReflection.cs` | Foto rasante ampliada 4×; o atraso pede quadros seguidos com a câmera girando sobre o lago, que a bancada não tem |
| Água opaca, sem margem clara | Câmera sem textura de profundidade (câmera nova, que não é a do herói) | `PrototypeWorld.BuildPlayer`; seção 2.6 | Captura de RenderDoc, com `8-desempenho.md`: procure a textura de profundidade no quadro |
| Planta, ruína do fundo ou salão da caverna que aparece de uma vez | Peças ligadas por `forceRenderingOff` num quadro (seção 2.11), ou planta na faixa de troca perto da lente | `LakeBed.Show`, `CaveWorld.cs` | `-zxlago -zxparte mergulho` e `-zxlugares -zxparte lapa`: compare as fotos vizinhas da descida |
| Sombra do chão e da parede com cores diferentes, lado a lado | `_ShadowTint` distintos | Tabela 2.9 | `paleta.py` com uma região em cada sombra |
| Traço de tronco ou ponte "formigando" ao longe | Contorno menor que 1 pixel | `FoliageOutline.shader` (`_OutlineWidth`, `reach`) | `contorno.py` na mesma peça a 20, 40 e 70 m |
| Parede detalhada de perto, lisa de longe, com fronteira visível | Alcance da matéria terminando num degrau | `Matter.cginc`; `reach` em cada shader | Foto em que a marca dos 58 a 80 m cruza uma parede grande |
| Árvores distantes não acendem com o lampião | Material `_vista` sem luz pontual (por desenho, não é defeito de luz) | `InstancedNature` (`KeepLit`, `WithoutLamps`) | Foto às 23 h, de longe, para uma vila |

## 5. Técnicas e receitas para este jogo

As fontes estão em `references/fontes.md`; são referência de método, nunca de aparência.

### 5.1 Folhagem sem cintilação
| Técnica | Princípio e como fica aqui | Risco | Prova na captura |
|---|---|---|---|
| Limiar afiado pela derivada + cobertura por amostra (já existe) | **[princípio]** corte seco decide o pixel inteiro e a borda pula; com a rampa do corte em um pixel, as amostras do MSAA a resolvem. Com 4 amostras há só 5 níveis, e camadas com a mesma cobertura escrevem nas mesmas amostras: o miolo opaco tapa esse furo. **[Built-in]** `AlphaToMask On`, `keepalpha` e passe de sombra devolvendo alfa cheio | Sem MSAA o resultado é imprevisível e varia por placa (manual da Unity), daí o `_ZxCoverage`. Em Gamma, meia cobertura dá perto de 50% da cor; em linear daria uns 74% [conta]: refaça a prova numa migração | `-zxestavel` antes e depois, com piso; `-zxseco` só para ver o corte seco |
| Cobertura preservada nos mips (já existe em `copas.png`) | **[princípio]** a média do alfa encolhe a folha a cada mip; escale o alfa de cada mip até a fração acima do limiar igualar a do mip 0. **[Built-in]** `mipMapsPreserveCoverage` + `alphaTestReferenceValue` no importador. Para textura de traço fino (araucária), teste reforço no shader pelo nível de mip (`alfa × (1 + nível × 0,25)`, com força menor) ou mips de alfa vindos de um campo de distância | O reforço tapa os vãos entre traços finos | **Retenção de cobertura:** área da copa contra o céu, em pixels, × (d ÷ d0)², dividida pela área a d0, em três distâncias. Perto de 1 é bom; queda contínua é mip comendo folha. Não há programa pronto para essa conta |
| Acalmar o que ficou menor que um pixel (existe em parte) | **[princípio]** o que distingue um elemento do vizinho (tom, marca, tremor, brilho) some antes de ele caber num pixel. *Aqui:* `calm`, `detail` e `stir` em `FoliageSurface.cginc`; `calm` em `Grass.shader`. **Falta o `flutter`** de `ZxFoliageWind`, que não cai com a distância: o conserto é a receita R9 de `2-shaders.md` | Massa chapada; compense com forma grande, não com mais detalhe. Linha visível onde o tremor acaba, se a queda for curta | `-zxestavel -zxcausas`: `pisca_por_mil` de `normal` perto do de `sem-vento` em `parado` e `lento` |
| Ruído de dissolução fixo na tela (já existe) | **[princípio]** ruído fixo não ferve com a câmera parada; ruído com termo de tempo ferve sempre e só se paga com antisserrilhamento temporal, que o jogo não usa. Mantenha o `ZxLodGrain` fixo (receita R6 de `2-shaders.md`) | Fixo, ele vira xadrez parado onde as versões diferem de tom, e com a câmera andando desliza sobre a árvore; some com os tons casados (5.2) | `xadrez.py --regiao` na copa em faixa de troca; `copas_por_mil` do `-zxestavel` |
| Sombra de cartão estável | O mapa de sombra tem menos resolução que a tela: sombra recortada pisca antes da folha. *Aqui:* a sombra vem da malha `_meio`, com alfa cheio. [suspeita] em Built-in a sombra direcional é juntada numa textura de tela sem MSAA, e a borda da folha pega a sombra do que está atrás | Mexer no recorte quando a causa é a sombra | `-zxestavel -zxcausas`, variantes `sem-sombra` e `sol-parado` |
| **Não é saída hoje:** TAA, DLSS, FSR | Fonte: `8-desempenho.md`, seção 5.7. **[Built-in]** a Unity 6000.6 não tem DLSS, FSR, STP nem ampliação por TAA nesse pipeline. O TAA do Post Processing v2 instalado existe, pede vetores de movimento e textura de profundidade, não amplia imagem, e nenhuma fonte oficial diz se convive com o MSAA. O caminho até o DLSS é migrar para o URP **e** subir para a Unity 6.7, e o upscaler temporal de lá exige **MSAA desligado** | A borda das folhas vive da cobertura por amostra: sem MSAA ela volta ao corte seco e teria de ser refeita. [suspeita] folha e capim movidos pelo vento sairiam com o vetor do objeto parado, e a técnica temporal deixaria rastro | C1 inteira, nativo contra a técnica nova, antes de o custo contar |

### 5.2 Troca de nível invisível
| Técnica | Princípio e como fica aqui | Custo e risco | Prova na captura |
|---|---|---|---|
| Case o tom das duas versões | O grão só se vê quando as versões diferem: com a casca `_lod` na mesma média de cor e de luz da `_meio` àquela distância, o pontilhado some. *Aqui:* `sunlit` e o contraste de luz em `StylizedTreeCrown.Hull`. [medido] o xadrez do pomar muda com a luz (0,36% da faixa às 10 h com céu limpo, 0,10% às 17,8 h, 0,09% na chuva; seção 7): case o tom nas cinco horas da matriz, não só às 10 h | Nenhum custo | `paleta.py --regiao` na copa a 125 m e a 155 m; `foto` a 140 m com `xadrez.py --regiao` na copa no nível das copas vizinhas |
| Sólido primeiro, folhas depois | A casca nova chega no começo da faixa, atrás dos cartões ainda abertos, e só então eles fecham. *Aqui:* as parcelas em `ZxLodGrain` e `ZxLodSpray` | [suspeita] reduz a área pontilhada | `foto` da mesma árvore a 130, 140 e 148 m |
| Faixa de largura fixa | Era a alternativa barata à troca por tempo: menos árvores pontilhadas, mas as que sobram continuam pontilhadas com a câmera parada. Superada em 23/12/2026 (seção 2.4) | Não aplicar | não se aplica |
| Dissolução por tempo, com folga | **[princípio]** a troca dura 0,3 a 0,5 s e termina mesmo com a câmera parada; a folga entre a distância de ida e a de volta impede o vaivém. **[Built-in]** quem usa `LODGroup` (estradas, esculturas) tem isso no motor: `fadeMode = LODFadeMode.CrossFade`, `animateCrossFading`, `LODGroup.crossFadeAnimationDuration` e a diretiva `dithercrossfade` no surface shader (lê `unity_LODFade` sob `LOD_FADE_CROSSFADE`); `enableLODCrossFade` já está ligado no Ultra | **Feita** na natureza instanciada em 23/12/2026 (seção 2.4). As casas não usam `LODGroup`: pedem um peso por casa, num bloco de propriedades, lido pelo `House.shader` | Truque da folga (seção 6); `estabilidade.py` numa sequência que cruze a troca |
| Tire a troca da vista | Mesma silhueta e mesmo tom ao longe, troca onde a neblina já cobre, móveis que entram com a porta fechada: sem diferença, não há o que esconder. Vale para o fundo do lago e para os salões da caverna (seção 2.11): a peça que liga num quadro precisa estar coberta pela água, pela névoa do fundo ou pela rocha quando liga | Afastar o gatilho custa desenho | Você não acha a troca sem saber onde ela está |
| **Não funciona:** misturar duas versões só com `AlphaToMask` | As duas pedem as mesmas amostras e sobra buraco; máscaras complementares por amostra exigem `SV_Coverage` num passe escrito à mão, fora do surface shader | não se aplica | não se aplica |

### 5.3 Capim e vento sem tremor
**[princípio]** O vento é uma onda larga e lenta que o olho segue; o detalhe rápido cai com a distância e os vizinhos se
movem quase juntos. *Aqui:* `gust` em `Grass.shader` e em `ZxFoliageWind` saem de `_ZxAirTravel`; mantenha a mesma fonte
para capim, arbusto e árvore, senão cada um balança num compasso. **Lâmina fina** [conta]: a de 1,05 cm fica menor que
1 pixel além de 10 m e a de 2,2 cm além de 21 m, a 1080 linhas. Três saídas, nenhuma soma contraste:

| Saída | Como fica aqui | Risco | Prova na captura |
|---|---|---|---|
| Largura mínima na tela | Alargue a lâmina em proporção à distância e corte a contagem na mesma proporção: o campo cobre o mesmo e nada fica abaixo de 1 pixel. `_Widen` e `thin` em `Grass.shader`; `FarWidth` em `StreamedGrass.cs` | Cara de folha larga a meia distância | `-zxestavel` em `vale` e `entrada`, `lento`, com `normal` e `sem-vento`: `pisca_por_mil` cai e a faixa de 20 a 75 m escurece no mapa |
| Um tom só ao longe | Leve a base e a ponta à mesma cor antes dos 40 m (hoje o `calm` tira 45% do degradê) | Campo chapado de perto se o alcance for curto demais | A mesma do item acima |
| Chão na cor do capim | Onde o capim encolhe (52 a 75 m), o chão fica na cor da ponta dele sob a mesma luz, senão aparece um anel | Cor certa às 10 h e errada no poente: o capim tem luz própria | `paleta.py --regiao` numa faixa a 45 m e noutra a 85 m, do alto, nas cinco horas da matriz |

### 5.4 Água, relevo e chuva
| Assunto | Princípio e como fica aqui | Custo e risco | Prova na captura |
|---|---|---|---|
| Faceta e luz do lago | **[princípio]** limiar de luz estreito sobre normal por faceta faz a placa inteira virar de uma vez. *Aqui* isso não acontece hoje (seção 2.6), mas a folga é pequena: quem baixar o piso de 9° da luz ou subir `_WaveHeight` alarga a rampa `lit` na mesma mudança. O `glitter` acende a faceta de 3 m inteira no rastro do sol; se ler como placa, use normal suave só para o brilho | Normal suave tira o desenho facetado se for usada também na luz | `foto` rasante contra o sol às 17,8 h |
| Reflexo | Pouca resolução e taxa menor que a do quadro pedem filtro e mistura suave com a cor da água (`LakeReflection.cs`) | O reflexo desenha o mundo de novo: não aumente a resolução antes de medir | Foto rasante ampliada 4×; `medir` no mirante `margem_rasa` |
| Profundidade | **[Built-in]** `_CameraDepthTexture` só existe na câmera que pede, e só enxerga quem tem passe `ShadowCaster`. Câmera nova (espelho, captura fora da tela) precisa pedir também | Numa migração a regra muda: refaça a conferência | Margem clara e espuma presentes na foto da câmera nova |
| Relevo sem papel de parede | **[princípio]** silhueta e sombra própria vêm da geometria; a matéria só dá o grão. *Aqui:* primeiro peças (pedra, tábua, telha, sulco), depois `Matter.cginc` para o grão, depois `NookShade` para o canto. Apague a matéria pelo tamanho do pixel (`ddx/ddy`), não num degrau de distância, e faça os dois ramos do shader chegarem ao mesmo valor na fronteira | Triângulos e lotes (`-zxbench`, com `8-desempenho.md`) | Foto rasante com sol baixo a 3 m e a 30 m: a de 30 m ainda mostra volume, e o contorno contra o céu não é uma reta |
| Chuva por matéria | A receita tem fonte em `6-luz-e-clima.md`, seção 5.10 (porosidade e chuva em três distâncias), e a tabela por matéria é a receita R11 de `2-shaders.md`. *Aqui* fica o que é do cenário: hoje todo material molha pela mesma conta, que só separa a face de cima da face em pé (seção 2.9); uma porosidade por matéria cabe em `Matter.cginc`, que já separa as 12; a estrada já desenha poça | Brilho igual em tudo fica com cara de plástico. A aparência é do dono | A mesma `foto` com `tempo Clear` e `tempo Rain`; `paleta.py --regiao` no chão, na parede e no telhado |

## 6. Como capturar e o que olhar

A gramática do `-zxponto`, a tabela completa de bandeiras, os mirantes, as duas formas de tirar a imagem e os limites de
processos estão em `references/bancada.md`. Aqui, só o que serve ao ambiente. Toda captura aceita `-zxheroi anahi`; o
que encosta no corpo (arbusto, capim, água) se confere com os dois heróis.

| Bandeira | Mostra | **Não** mostra |
|---|---|---|
| `-zxestavel` [`-zxcausas`] | A medida de C1 no tempo, feita dentro do jogo. Cinco lugares (`bosque`, `entrada`, `pomar`, `vale`, `florada`) × quatro movimentos (`parado`; `lento`, de lado a 0,6 m/s; `andando` e `correndo`, para a frente a 1,6 e 7 m/s), lidos da tela real a 60 quadros por segundo. Salva `<nome>-folhas.csv` (`pisca_por_mil`, `copas_por_mil`, `muda_por_mil`, `pior_quadro_por_mil`), `<nome>-quadros.csv` e um mapa por caso (`-mapa.jpg`). Com `-zxcausas`, seis variantes: `normal`, `sem-vento`, `sem-sombra`, `relogio-parado`, `sol-parado`, `msaa8` | Só 10 h, céu limpo, câmera sem girar. **Padrão parado passa** (o xadrez não pisca). Imagens em JPG e em pares (todas só em `pomar` + `correndo`). "Copas" é a metade de cima da tela. Lê a janela: fora de 1600×900 o número muda. Sai sempre com código 0 |
| `-zxshot` puro | A primeira vista do jogo, da tela real, com HUD: onde o xadrez das copas do pomar aparece | Outra hora, clima ou lugar |
| `-zxseco` (com outra) | O jogo com troca num quadro e recorte seco, no mesmo executável | Desliga a faixa de troca **e** a cobertura por amostra juntas (`InstancedNature.Abrupt`); no `-zxestavel` ainda força MSAA 2x. Não separa uma causa da outra |
| `-zxarvores`, `-zxvistas` | Espécies, closes, dia, 17,3 h e 22 h, com triângulos no log (`ZXARVORES`); `troca-45m` e `troca-150m` põem as versões, de nível fixo (`LodDistance = 9999f`), lado a lado àquela distância. `-zxvistas`: cada mirante e outros pontos às 10 h (linha `ZXVISTAS`) | A faixa pontilhada da troca: não há dissolução nessas fotos. Borda de folha: as duas desenham num alvo de 1 amostra com `AlphaToMask` ligado. Não valem para C1 |
| `-zxgrove` | 120 quadros seguidos em PNG, da tela real, a 24 por segundo, sob uma pereira às 7,72 h (`GroveSequence`) | A câmera anda e gira a cada quadro: serve ao olho e a `estabilidade.py`, não a `cintilacao.py` ([medido] nos 120 quadros de `Builds/vis/base-3/pereira/`: 100% de pixels instáveis e o aviso de câmera em movimento) |
| `-zxfield` | 192 quadros seguidos em PNG a 24 por segundo, o herói andando e correndo no vale com a câmera do jogo, mais `-hora17`, `-hora23` e `-hora12` (chuva) | O custo da linha `Vale 4s` é com VSync ligado |
| `-zxarbusto` | `<nome>-andar-000..149`: câmera **parada** a 4,6 m de um arbusto (`FoliageRustle.Sequence` desliga a câmera do jogo e a fixa uma vez), o herói passando por dentro, PNG a 30 por segundo. É a única sequência de quadros seguidos com câmera parada na vegetação. `-correr-000..074` usa a câmera do jogo; `-dentro`; `-arvore-1..5` | Só 10 h, céu limpo, um arbusto |
| `-zxponto roteiro.txt` | Qualquer ponto, hora e clima, da tela real, em PNG e sem HUD: `foto`, `jogo` (câmera do jogo), `tempo Clear\|Rain\|Storm`, `medir` (custo), `rocha`, `cantos fora\|dentro` | `foto` espera 24 quadros: duas fotos nunca são quadros seguidos |
| `-zxqueda` | Cachoeiras às 10,5 h, `-tarde` (17,6 h), `-noite` (22,5 h) e `-chuva`, com `<nome>-mov-1..6` (seis PNG de câmera parada, a 1/12 s um do outro) e custo no log | Aurora; mais que seis quadros |
| `-zxlago` [`-zxparte`] | `fora` (10,5 h), `fundo` (uma foto por lugar, `<nome>-fundo-<Lugar>`), `mergulho` (entra, nada, corre, parado, sobe), `peixes`, `luz` (17,6 h, 22,5 h e chuva, **debaixo d'água**), `custo`. Sai com código 1 se o lago não for fundo, se o herói não mergulhar ou não voltar | Quadros seguidos (as fotos do mergulho ficam de 9 a 18 quadros uma da outra); a superfície com sol baixo; aurora; o instante em que o fundo liga |
| `-zxlugares -zxparte lapa` | `<nome>-lapa-1-trilha`, `-lapa-2-passo-1..9`, `-lapa-3-lago`, `-lapa-4-margem`: o herói desce a caverna até o lago e nada | Quadros seguidos; outra hora; o instante em que os salões ligam |
| `-zxsky`, `-zxsquall`, `-zxorchard`, `-zxbridge` | Sequências em PNG a 24 por segundo. `-zxsky`: seis tomadas com corte; em quatro a câmera fica no lugar e **gira o tempo todo**, uma segue o herói e a última é fixa, com o clima mudando. `-zxsquall`: chuva e tempestade na entrada, câmera roteirizada. As outras duas: o herói no pomar e na primeira ponte, câmera em órbita | Câmera parada. No `-zxsky` a hora muda a cada quadro: mostra degrau de luz, não cintilação |
| `-zxlugares`, `-zxvale`, `-zxsoltos`, `-zxespantalho` | Casas, vila e objetos, de perto | Trocas de nível |
| `-zxbench <pasta>`, com `-zxcusto` | Custo por mirante, com lotes e instâncias da natureza (`bench.csv`); `-zxcusto` separa beira do caminho, aves, borboletas e vaga-lumes, e inimigos (`custo.csv`) | Aparência; o custo de árvores, capim ou casas em separado |

**Como ler o `-zxestavel`.** `pisca` conta o pixel que muda e volta em três quadros seguidos (mais de 20 em 255 nos dois
sentidos); `muda`, o que muda mais de 24 num passo; no mapa, branco é o pixel que piscou em metade dos quadros. Com a
câmera parada o número é a cintilação de verdade. Andando, uma lâmina de capim a 2 m cruza uns 4 pixels por quadro e
também conta [conta]: a borda de baixo do mapa acesa é esperada; o defeito é a faixa acesa mais acima, de 20 a 75 m,
onde a lâmina tem menos de 1 pixel. Em movimento o número só vale comparado: duas rodadas do mesmo executável (piso) e
antes contra depois. A base de 23/12/2026 tem fonte em `references/rubrica.md`, C1.

**Padrão parado: `xadrez.py`.** O pontilhado da faixa de troca não muda com a câmera parada: `-zxestavel` e
`cintilacao.py` não o acusam. `xadrez.py` mede numa foto só: conta o "ponto solto" (pixel mais claro ou mais escuro que
os quatro vizinhos diretos por mais de `--degrau`, 0,06) e dá, por região, `xadrez %` (área em que pelo menos 10% dos
pixels de uma janela de 9 × 9 são pontos soltos; é o número que acusa), `pontos %`, `máximo %` e onde. Foto no tamanho
em que o jogo gravou, PNG ou JPEG. Também é ponto solto: texto pequeno da HUD (a `foto` do `-zxponto` não tem HUD; no
`-zxshot` puro, marque `--regiao` fora dela), gota de chuva, estrela, faísca, vaga-lume e flor de 1 pixel: **abra o mapa
(`--saida`) antes de culpar a troca.** Não vê padrão de 2 pixels ou mais, nem o que só existe em movimento. O valor
depende da cena: compare antes e depois, ou região contra região na mesma foto. A base está na seção 7.

**Roteiros** (`roteiros/`): `matriz-luz-clima.txt` (11 mirantes × 5 horas × 2 climas = 110 fotos e 22 `medir`; horas 6,2 ·
10 · 17,8 · 18,3 · 23; climas `Clear` e `Rain`) é o seu para **C6** e **C9** (antes e depois de cada implementação);
`cor-heroi-no-mundo.txt` serve a C5. Não há roteiro de troca de nível: escreva um, em `Builds/vis/<assunto>/`, com `foto`
da mesma árvore ou casa a várias distâncias.

**Falta, e pede código no jogo e o sim do dono** (seção 11 de `references/bancada.md`):
- **C1 fora das 10 h, na chuva e com a câmera girando.** `StabilityBench.Foliage` (`Gameplay/StabilityBench.cs`) aplica `sky.Set(10f, Clear)` a cada quadro, usa um rumo fixo por lugar (translada, não gira), grava JPG e termina sempre em `Application.Quit(0)`. Seria preciso: hora e clima como parâmetros, um movimento que gire a câmera no lugar, quadros em PNG e código de saída 1 acima de um limite (que só existe depois de medir o piso, com duas rodadas iguais).
- **Quadros seguidos de câmera parada num ponto, hora e clima à escolha** (hoje só o arbusto do `-zxarbusto` e a cachoeira do `-zxqueda`), e **qualquer sequência debaixo d'água ou na caverna**.
- **Até lá:** chuva, aurora, poente e giro ficam por conta do olho, com `-zxsquall`, `-zxsky` e `-zxfield`, e de `estabilidade.py` para estalos. Isso não é medida de cintilação, e o relato diz "C1 não medida nessas condições".

**Truque da folga, para ver o que a troca de uma casa muda.** A casa entra na versão de perto a 78 m e só sai a 83 m.
Num roteiro, fotografe-a de 70 m, de 80,5 m, de 90 m e outra vez do mesmo ponto a 80,5 m: as duas fotos de 80,5 m têm a
mesma câmera e versões diferentes da casa, e `comparar.py --regiao` na caixa da casa mostra o que estala. Conte a
distância como o código (até o centro, menos metade da largura). Vale para móveis (34 e 37 m) e quintal (112 e 118 m);
árvores e estradas não têm folga. A `foto` move a `Camera.main`, que a casa consulta [leitura]; ainda não foi rodado.

**Programas** (`scripts/`; os demais estão em `references/bancada.md`). Da raiz do repositório, com a captura feita pela
`bateria.py` (cada captura é "nome:bandeiras"; `"vale:"` é o `-zxshot` puro):

```
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes "vale:" "est:-zxestavel" "arbusto:-zxarbusto" "campo:-zxfield" "troca:-zxponto Builds/vis/<assunto>/troca.txt"
python .claude/skills/salceda-stylized-rendering-director/scripts/xadrez.py --regiao pomar=0,0.25,1,0.38 --saida Builds/vis/<assunto>/antes/vale-xadrez-mapa.jpg Builds/vis/<assunto>/antes/vale/vale.png
python .claude/skills/salceda-stylized-rendering-director/scripts/cintilacao.py --regiao moita=x0,y0,x1,y1 --saida Builds/vis/<assunto>/antes/arbusto-pisca.jpg "Builds/vis/<assunto>/antes/arbusto/arbusto-andar-*.png"
python .claude/skills/salceda-stylized-rendering-director/scripts/estabilidade.py --qps 24 "Builds/vis/<assunto>/antes/campo/campo-[0-9][0-9][0-9].png"
python .claude/skills/salceda-stylized-rendering-director/scripts/comparar.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2 --saida Builds/vis/<assunto>/comparacao
python .claude/skills/salceda-stylized-rendering-director/scripts/paleta.py --regiao chao=x0,y0,x1,y1 --regiao parede=x0,y0,x1,y1 --regiao telhado=x0,y0,x1,y1 Builds/vis/<assunto>/antes/troca/troca-casa-chuva.png
```

- `comparar.py` é a prova de C9: `--piso` é uma segunda rodada do executável antigo (sem ela, vento e água passam por melhora) e `--regiao x0,y0,x1,y1` recorta a caixa do objeto.
- `cintilacao.py` mede C1 em 3 ou mais quadros seguidos de câmera parada: o trecho `andar` do `-zxarbusto`, com `--regiao` longe do herói, e os `mov` do `-zxqueda`; nas amostras `-parado-` do `-zxestavel` (pares a cada 15 quadros) a leitura é grosseira.
- `estabilidade.py --qps N` acusa o quadro que destoa dos vizinhos, com qualquer câmera (o exemplo lê os 192 quadros do `-zxfield`). `paleta.py --regiao` compara tintas de sombra e o molhado; `contorno.py --regiao` mede o traço de troncos e pontes.

**O que olhar.**
- **Imagem boa:** copa lida como massas de borda limpa; nenhum padrão regular de pixel; capim que vira textura calma ao longe; água de desenho largo; parede com sombra própria nas peças.
- **Imagem ruim:** xadrez de pixel, borda em escada, "neve" no capim distante, placa de água que acende inteira, superfície que só tem desenho, peça do fundo que nasce de uma vez.
- **Suas checagens:** **C1** inteira (`-zxestavel`, `xadrez.py`, quadros seguidos e o olho no movimento); **C6** na parte do cenário (rode a matriz e procure o que só aparece com sol baixo, chuva ou noite: água, capim sem luz pontual, telhado e parede na chuva); **C9** (o mesmo roteiro antes e depois, com piso). Em **C5** e **C8** você fornece dados (tabela 2.9, `medir`); em **C2**, só o traço do cenário.

## 7. Critérios de aceite

| O quê | Critério |
|---|---|
| C1, câmera parada, o que pisca | No movimento `parado` dos cinco lugares (a `florada` só tem base de 26/12/2026), `pisca_por_mil` não sobe em relação à base de 23/12/2026 (0,1 a 1,1; copas até 0,4; fonte: `references/rubrica.md`, C1) além da diferença entre duas rodadas do mesmo executável. Esse piso ainda não foi medido: a base tem uma rodada só. Leitura grosseira das amostras de `pomar` parado [medido] (`cintilacao.py --regiao copas=0,0,1,0.5 --regiao chao=0,0.6,1,1`, as caixas da rubrica, nas oito `estavel-pomar-parado-[0-9]*.jpg` de `Builds/vis/base-2/estavel`): 0,16% dos pixels piscam na metade de cima e 5,25% no chão, que é capim ao vento |
| C1, câmera parada, padrão de pixel | Foto no tamanho em que o jogo gravou. Com `xadrez.py --regiao` na faixa das copas, `xadrez %` não sobe em relação ao antes do mesmo ponto e hora; o mapa não acende copa nenhuma. Alvo desde a correção de 23/12/2026: 0,02% em `pomar=0,0.25,1,0.38` do `-zxshot`; os números a seguir são de antes dela. Base [medido] em `Builds/Windows/shot-vale.png` (1600×900, 23/12/2026 às 18:26): quadro inteiro 0,12%; `pomar=0,230,1600,340` 0,35% (a caixa do comando da seção 6, `pomar=0,0.25,1,0.38`, dá 0,33%); `copas=940,270,1140,330` 3,47%; `capim=300,400,1100,600` 0,02%; `hud=20,670,600,760` 1,47%; janela mais pontilhada 27%, numa copa em (1150,319). Nas 74 fotos sem HUD da base (`Builds/vis/base/cor-*`, `traco-*`, `contraluz-*` e `Builds/vis/base-3/rosto-*`), quadro inteiro de 0,00% a 0,28%: cor e traço até 0,05%, contraluz até 0,10%, rosto até 0,28% ([visto] no mapa do rosto, o que acende é o mesmo pomar, ao fundo). Na câmera do jogo do ponto de nascimento (`Builds/vis/base/cor-kaya/cor-kaya-cor-*-jogo.png`, `pomar=0,0.25,1,0.38`): 0,36% às 10 h com céu limpo, 0,10% às 17,8 h e 0,09% na chuva das 10 h |
| C1, em movimento | Por lugar e movimento, `pisca_por_mil` e `copas_por_mil` não pioram além do piso, e no mapa a faixa de 20 a 75 m não fica mais clara que antes. Não use `pior_quadro_por_mil` nem `copas_por_mil` do `pomar` + `correndo` (seção 8) |
| C1 fora das 10 h, na chuva ou com a câmera girando | Não há medida (seção 6, "Falta"). Vale o olho em `-zxsquall`, `-zxsky` e `-zxfield`, `estabilidade.py` sem estalo novo em relação ao antes, e o relato dizendo que C1 não foi medida nessas condições |
| C1, olho | Câmera parada: nenhuma copa com padrão de pixel na foto ampliada 4×. Andando: nenhuma borda que pula. Correndo: nenhum bloco que nasce |
| Troca de nível | Em `<nome>-quadros.csv`, nenhum quadro de `muda` salta acima dos vizinhos no instante da troca; `estabilidade.py` não aponta estalo numa sequência que a cruze; e você não acha a troca sem saber onde ela está |
| Coisa fina | Nada com menos de 1 pixel carrega contraste (conta da seção 2) |
| Relevo | A 30 m, com sol baixo, a superfície ainda mostra volume, e o contorno dela contra o céu não é uma reta |
| Água | Em foto rasante ampliada 4×, o reflexo das copas não mostra degraus de 3 pixels nem pontilhado; contra o sol, nenhuma faceta de 3 m acende sozinha fora do rastro de luz |
| Fundo do lago e caverna | Com `-zxlago -zxparte fundo,mergulho` e `-zxlugares -zxparte lapa`, antes e depois: (1) nenhuma planta, rocha, ruína ou salão aparece ou some de uma vez entre duas fotos vizinhas da descida; (2) `xadrez.py` no quadro inteiro de cada foto não sobe em relação ao antes (referência [medido] em fotos de 21/12/2026, de build anterior: 22 fotos `Builds/ValeBench/lago/l-fundo-*.png` de 0,00% a 0,02%; 12 fotos `Builds/ValeBench/final/lug-lapa-*.png` de 0,00% a 0,01%); (3) planta fina ao longe lê como massa calma, não como chuvisco (a conta do pixel vale debaixo d'água); (4) as duas capturas continuam saindo com código 0. Cor, névoa e luz de lá são de `6-luz-e-clima.md`. Cintilação debaixo d'água e na caverna não tem medida (seção 6, "Falta") |
| Chuva | No par `tempo Clear` / `tempo Rain` da mesma `foto`, com `paleta.py --regiao` e o y50 de cada caixa: fora de cômodo nenhuma superfície fica igual à seca; telhado e chão escurecem mais que a parede em pé ([conta] pela conta de hoje, × 0,68 contra × 0,87, antes da queda de luz do tempo fechado); dentro de cômodo e sob a lona, quase nada muda. Compare caixa contra caixa na mesma foto, como na prova de `6-luz-e-clima.md`, seção 5.10. O par ainda não foi rodado |
| C6 | A mudança foi vista nas cinco horas e nos dois climas da matriz, não só às 10 h |
| C9 | Par antes e depois do mesmo roteiro, com piso; a diferença aparece onde devia, e só lá |
| Custo | `medir` antes e depois, numa janela só e com piso; protocolo e comando têm fonte em `8-desempenho.md`, seção 5.1. Os 25% de diferença entre rodadas iguais da base (`diagnostico/base-2026-12-23.md`) foram medidos com duas janelas e heróis diferentes. Referência de 22/12/2026 em `Docs/Regiao-Vale-Inicial.md`: 2,8 a 6,1 ms por mirante a 1600×900, numa RTX 4070 Ti. Meta provisória do doc: 60 fps a 1080p em placa média, ainda sem medida em placa modesta |
| Entrega | A mudança está no executável (`AGENTS.md`) e a captura foi aberta e olhada |
| Limiares dos programas | São pontos de partida a calibrar com o dono, não réguas |

## 8. Armadilhas

- **Buscar o nome da global em vez da função.** `House`, `Camp`, `Bridge` e `Sundial` não escrevem `_ZxWetness` e molham assim mesmo, porque chamam `ToonSurf`. Antes de dizer que um material ignora chuva, névoa ou cômodo, leia o `surf` dele.
- **Captura em alvo de 1 amostra.** `-zxarvores` e `-zxvistas` desenham numa textura sem MSAA enquanto `_ZxCoverage` continua 1: a borda de folha que sai ali não é a do jogo ([leitura] do mecanismo; o efeito é [suspeita]). A regra geral está na seção 3 de `references/bancada.md`. `-zxtri` é do herói: não serve ao cenário.
- **`xadrez.py` em foto reduzida, ou com HUD, chuva ou estrelas dentro da caixa.** O número sobe ou some sem defeito nenhum. Tamanho original, caixa fora da HUD, e o mapa aberto.
- **JPG para medir o que pisca.** A compressão cria e apaga diferença na borda das folhas: `cintilacao.py` e `comparar.py` em PNG. (O `xadrez.py` aguenta JPEG, segundo a ajuda dele.)
- **`pomar` + `correndo` no `-zxestavel`.** A câmera atravessa a copa de uma pereira ([visto] quadros 185 a 194 em `Builds/vis/base-2/estavel/`): o quadro com 45% da tela mudando é isso, não uma troca de nível.
- **`-zxseco` como "antes" ou como prova de troca.** Ele desliga a faixa de troca e a cobertura ao mesmo tempo: o par com e sem ele difere em toda borda de folha do quadro. Serve para ver onde a troca seca estalaria.
- **`-zxgrove` ou `-zxsky` no `cintilacao.py`.** As duas movem a câmera; o programa avisa e o número não vale.
- **`-zxsoltos` tem dois sentidos.** É a captura dos objetos soltos e também desliga a junção das células distantes (`InstancedNature.JoinFar`): o custo medido nela não é o do jogo.
- **Lente fechada para ver troca de `LODGroup`.** A troca de estradas e esculturas depende do campo de visão da `foto`: com campo estreito ela vai para muito mais longe. Use 60°.
- **Somar detalhe para matar o chapado.** Menor que um pixel, vira cintilação; longe, a riqueza vem de forma grande.
- **Capim tratado como o resto.** Ele tem luz própria (não segue o `LightingToon`) e não está na textura de profundidade.
- **Foto do fundo do lago ou da caverna de outro dia.** As de `Builds/ValeBench/` são de 21/12/2026, de build anterior: servem para saber o que existe, não como "antes".
- **Foto parada aprovando vegetação**, ou arquivo de outra sessão consertado por você: as duas regras estão no `SKILL.md`.

## 9. Quando passar a bola

| Sinal | Para quem |
|---|---|
| O defeito aparece igual no herói, no bicho e na parede (faixa de luz, sombra recebida, neblina) | `2-shaders.md` |
| O cenário está certo às 10 h e errado ao amanhecer, à noite ou na chuva, em todos os materiais de uma vez; a cor, a névoa ou a luz debaixo d'água e na caverna | `6-luz-e-clima.md` |
| A cor do herói não conversa com o mundo, ou a tabela 2.9 pede uma decisão de paleta | `1-direcao-de-arte.md` |
| O arbusto atravessa a roupa, o cabelo entra na copa, o traço do herói some contra a mata | `3-personagens.md` |
| Bicho nasce dentro de pedra, bando some na água, criatura sem sombra no capim, peixe do lago | `4-criaturas.md` |
| Fumaça, fogo, névoa da cachoeira, respingo, bolhas, chuva caindo, vaga-lume | `7-efeitos.md` |
| O quadro ficou caro, a memória subiu, só o RenderDoc diz qual desenho pesa, ou alguém propõe TAA, DLSS, FSR ou escala de resolução | `8-desempenho.md` |
| A captura falha, ou falta uma bandeira ou uma sequência | `references/bancada.md` e quem cuida dela |
| O ritmo do vento, a rajada que atravessa o campo, folha que cai, mundo parado demais | `9-movimento.md` |
| É preciso escolher entre duas aparências | O dono |
