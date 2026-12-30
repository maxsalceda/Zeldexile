# Especialista 6: Artista de iluminação

Decide quanta luz existe, de que cor ela é e de onde vem em cada hora e em cada clima: sol, lua, ambiente, névoa, sombras, luzes locais, luz de cômodo, de caverna e de debaixo d'água, chuva, raio e a correção final (bloom, grade, vinheta). É dono da checagem **C6**. Em **C3** e **C4** (de `3-personagens.md`) e em **C5** (de `1-direcao-de-arte.md`) responde só pela luz que chega ao personagem. Este arquivo é a fonte da skill para quatro assuntos, e os outros arquivos apontam para cá: cor de céu, sol, ambiente e névoa por hora e clima (2.2 e 2.5); luz própria dos personagens de noite (2.4); molhado por matéria (2.10); valores do pós e a conversão do bloom (2.11).

**Sumário:** 1 Missão e limites · 2 O que o jogo tem hoje (2.1 quem manda · 2.2 onde está o sol · 2.3 globais · 2.4 como a luz vira cor · 2.5 clima e cores por hora · 2.6 névoa · 2.7 sombras · 2.8 luzes locais · 2.9 interior, caverna e debaixo d'água · 2.10 chuva, raio e molhado · 2.11 pós) · 3 Regras da casa · 4 Sintoma → causa · 5 Técnicas e receitas · 6 Como capturar e o que olhar · 7 Critérios de aceite · 8 Armadilhas · 9 Quando passar a bola

**Caminhos:** relativos à raiz do repositório. `Shaders/` = `Zeldexile/Assets/Zeldexile/Resources/Shaders/` · `Scripts/` = `Zeldexile/Assets/Zeldexile/Scripts/` · `Atmosphere/` = `Scripts/Runtime/World/Atmosphere/` · `Builds/` = executável e capturas, fora do git · `roteiros/`, `scripts/` (minúsculo), `references/` e `diagnostico/` = pastas desta skill, em `.claude/skills/salceda-stylized-rendering-director/`.

**Como ler.** Marcas de evidência: **[leitura]** li no código ou no doc; **[conta]** calculei de números lidos; **[suspeita]** só a captura confirma; **[visto]** abri uma imagem que já existia em `Builds/`; **[medido]** número de um programa da skill sobre uma imagem de `Builds/`, ou de uma execução do jogo, com a foto e a caixa ditas. Nas receitas, "(princípio)" vale em qualquer pipeline e "(específico do Built-in)" muda na migração. Tudo foi lido em 23/12/2026; número de linha, quando aparece, vale para esse dia. Fora de `código`, os números usam vírgula decimal; hora com minuto é H:MM (18:12) e hora de roteiro é decimal (17,8 h). As deficiências conhecidas ficam em `diagnostico/6-luz-e-clima.md`; aqui fica o que dura.

## 1. Missão e limites

**É seu:** as constantes e curvas de `AtmosphereController.Apply` (sol, lua, céu, ambiente, névoa, força da sombra); as cascatas e a distância de sombra; cor, alcance e força das luzes pontuais do mundo; a luz de cômodo, de caverna e de debaixo d'água; a chuva, o molhado e o raio; o perfil de pós-processamento; e a tabela de onde está o sol, de que os roteiros dependem.

**O que você entrega a quem:**

| Para | O quê |
|---|---|
| `2-shaders.md` | Pedidos de mudança em `Shaders/ToonLighting.cginc` e `Shaders/Atmosphere.cginc`. Esses dois arquivos reiluminam quase tudo: você diz o que a luz precisa, ele escreve, e os dois rodam a matriz de luz e clima |
| `3-personagens.md` | Para C3 e C4: direção da luz por hora (2.2), limiares da sombra projetada (2.4), cor de `_LightColor0` e do ambiente. Ele decide como pele e cabelo respondem; você decide o que chega neles |
| `1-direcao-de-arte.md` | Para C5, que é dele: as cores globais por hora e clima (2.5) e a proposta de tinta de sombra que acompanha o céu (5.2). A família de cor é decisão dele com o dono |
| `5-ambiente.md` | O que o cenário lê do céu (2.3), a sombra que anda com o sol, a sombra de nuvem e a tabela do molhado (2.10) |
| `4-criaturas.md` | Hora e clima fixos para as capturas de noite dos bichos (seção 8) e o piso de luz noturna (5.6) |
| `7-efeitos.md` | Clarão do raio, bloom (2.11), e o que `_ZxAmbient`, `_ZxSunDir` e `_ZxFog*` carregam, para o efeito não brigar com a hora |
| `8-desempenho.md` | Custo de cascatas, de cada luz por pixel e de cada passe de tela; todo pedido de medir |

**Só o dono decide:** quão escura é a noite, no vale e debaixo d'água; se fogueira e lampião projetam sombra; se a exposição se adapta sozinha; a frequência de chuva e de tempestade; a força do clarão do raio (o gosto dele é "nada piscando"); passar o projeto para espaço Linear antes da migração para URP; a aparência da lua de sangue.

## 2. O que o jogo tem hoje

### 2.1 Um dono só para a luz

`Atmosphere/AtmosphereController.cs`, método `Apply(dt, instant)`, roda todo quadro e é quem escreve sol, céu, ambiente, névoa e vento no jogo [leitura]. As exceções escrevem por cima por um tempo: os palcos do menu e do inventário (que guardam e devolvem os globais) e as capturas de corpo e rosto (seção 8). Não há `AnimationCurve` nem `Gradient`: toda curva é `Ease(a, b, SunHeight)`, isto é, `SmoothStep(0, 1, InverseLerp(a, b, SunHeight))`, e `SunHeight` é o seno da altura do sol. Mudar a cara de uma hora é mudar constante nesse método. O Unity quase não participa: os surface shaders são `noambient nofog` e `RenderSettings.fog = false`. `Apply` ainda escreve `RenderSettings.ambient*` (modo Trilight) todo quadro, mas nenhum shader do projeto lê: a busca por `UNITY_LIGHTMODEL_AMBIENT`, `ShadeSH9`, `unity_Ambient` e `UNITY_APPLY_FOG` em `Shaders/` não acha nada [leitura].

| Arquivo | Papel |
|---|---|
| `Scripts/Domain/WorldClimate.cs` | relógio (`GameMinutesPerRealSecond = 1`: um dia em 24 min reais); `WeatherTable` (fatias de 4 h; pesos limpo 55, nublado 25, chuva 12, tempestade 8; sorteio sem semente); `BloodMoon.PeriodDays = 5` |
| `Atmosphere/AtmosphereController.cs` | começa às 9 h com céu limpo na primeira fatia; `transitionSeconds = 12`; `Set(hora, clima)`, `Sleep`, `Flash`; a janela da lua de sangue (23,5 h a 0,25 h) |
| `Atmosphere/WeatherEffects.cs`, `StormBolt.cs` | partículas de chuva, respingos, sorteio e desenho do raio, luz do clarão |
| `Atmosphere/SunShafts.cs`, `NookShade.cs` | raios de sol em tela (`AfterForwardAlpha`, um quarto da largura e da altura); sombra de canto (`AfterDepthTexture`, meia resolução) |
| `Shaders/Atmosphere.cginc` | declara os globais; névoa, sombra de nuvem, cômodo, caverna, `ZxAmbientFor` |
| `Shaders/ToonLighting.cginc` | a conta de luz do mundo: `ToonSurf`, `LightingToon`, `ToonFinal` |
| `Shaders/Sky.shader`, `Rain.shader`, `Moonlight.cginc` | céu e disco do sol, gota de chuva, direção da lua |
| `Scripts/Editor/PostProcessSetup.cs` | gera `Zeldexile/Assets/Zeldexile/Settings/PosProcessamento.asset` |
| `Zeldexile/Assets/Zeldexile/Tests/PlayMode/SkyFlowTests.cs` | limita o degrau por minuto, a duração do intervalo sem luz direta (20 a 32 min de jogo), a altura mínima da lâmpada (`Lamp.y > 0.14`, uns 8°) e o desvio entre a lâmpada acesa e o astro (`Dot > 0.965`, uns 15°) |

### 2.2 Onde está o sol (os roteiros e o julgamento da imagem dependem disto)

`Apply` gira o sol com `Quaternion.Euler(Clock.SunCycle * 360, -60, 0)`, e `SunCycle = (hora − 6) / 24` [leitura]. Nos eixos do motor (X leste, Y cima, Z norte; `Scripts/Domain/Regions/WorldCoords.cs`), com `a = 15° × (hora − 6)`:

    direção para o sol = (0,866 · cos a,  sen a,  −0,5 · cos a)        [conta]

- **Sol:** nasce às 6 h no azimute **120°** (lés-sudeste; H 240 nas cds do dono), passa **exatamente pelo zênite** ao meio-dia e se põe às 18 h no azimute **300°** (oés-noroeste; H 60). Altura = 15° por hora: `15 × (hora − 6)` de manhã, `15 × (18 − hora)` à tarde. Azimute aqui é 0 norte em sentido horário, igual ao `rumo` do roteiro de `-zxponto`.
- **Lua:** é o oposto do sol (`float3 moon = -_ZxSunDir.xyz` em `Moonlight.cginc`): nasce às 18 h a 120°, está no zênite à meia-noite e some às 6 h a 300°. Às 21 h está a 120° e 45° de altura; às 3 h, a 300° e 45°.
- **A lâmpada não é o astro.** Uma única luz direcional (`Sun`) faz sol e lua. Ela nunca desce de 9° como sol nem de 12° como lua (`solar` e `lunar` em `Apply`); o disco no céu segue a posição verdadeira. Das 6:00 às 6:36 e das 17:24 às 18:00 a sombra vem de 9° com o disco mais baixo que isso.
- **Troca de mãos.** `key = sunBeam + 0,92 × moonBeam` é a força da luz direta, com `sunBeam = Ease(-0.05, 0.165, SunHeight)` e `moonBeam = 1 − Ease(-0.305, -0.16, SunHeight)`. Ela vale zero, isto é, o jogo fica **sem luz direta das 18:12 às 18:37 e das 5:23 às 5:48** [conta: 18:11,5 a 18:36,8 e 5:23,2 a 5:48,5; este é o arredondamento que a skill inteira usa]. Nesse intervalo a lâmpada gira de um lado ao outro passando pelo zênite, com `shadowStrength` 0, e o mundo fica só com o lado de sombra. São cerca de 25 min de jogo (25 s reais), duas vezes por dia de jogo.
- Conferido com `Builds/Missao01/m17/m17e-ceu.csv` (saída de `-zxsky` de 17/12/2026): às 6,03 h a luz vem de (0,855; 0,156; −0,494), azimute 120° e altura 9°; intensidade 1,059 ao meio-dia e 0,524 de noite [visto]. `python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py sol --hora 17` faz a mesma conta e diz onde pôr a câmera para contraluz.

Céu limpo [conta, das constantes de `Apply`]. A última coluna é quanta luz sobra dentro da sombra projetada depois do limiar de 2.4: 0% é sombra cheia, 100% é sombra nenhuma.

| Hora | Luz direta: azimute, altura | `key` | `Sun.intensity` | `_ZxSunColor` | `_ZxAmbient` | `shadowStrength` | Luz que sobra na sombra |
|---|---|---|---|---|---|---|---|
| 0 h | lua no zênite | 0,92 | 0,52 | (0,61; 0,75; 1,00) | (0,46; 0,58; 0,81) | 0,84 | 0% |
| 5 h | lua, 300°, 15° | 0,70 | 0,52 | (0,65; 0,74; 0,95) | (0,50; 0,60; 0,82) | 0,64 | 0% |
| 5:23 a 5:48 | nenhuma | 0 | 0,55 a 0,68 | sem efeito | esquenta | 0 | 100% |
| 6 h | sol, 120°, 9° (astro a 0°) | 0,14 | 0,75 | (1,00; 0,71; 0,52) | (0,86; 0,77; 0,91) | 0,12 | 100% |
| 6:12 | sol, 120°, 9° | 0,46 | 0,82 | (1,00; 0,72; 0,52) | (0,87; 0,77; 0,91) | 0,42 | 85% |
| 6:30 | sol, 120°, 9° | 0,93 | 0,89 | (1,00; 0,75; 0,57) | (0,88; 0,80; 0,92) | 0,85 | 0% |
| 7 h | 120°, 15° | 1 | 0,95 | (1,00; 0,83; 0,70) | (0,92; 0,87; 0,95) | 0,91 | 0% |
| 8 h | 120°, 30° | 1 | 1,06 | (1,00; 0,97; 0,92) | branco | 0,91 | 0% |
| 10 h a 14 h | 120° e 300°, 60° ou mais | 1 | 1,06 | (1,00; 0,98; 0,93) | branco | 0,91 | 0% |
| 17 h | 300°, 15° | 1 | 0,95 | (1,00; 0,78; 0,62) | (0,92; 0,87; 0,95) | 0,91 | 0% |
| 17:42 | 300°, 9° (astro a 4,5°) | 0,64 | 0,85 | (1,00; 0,64; 0,40) | (0,87; 0,78; 0,91) | 0,59 | 12% |
| 17:48 | 300°, 9° | 0,46 | 0,82 | (1,00; 0,63; 0,39) | (0,87; 0,77; 0,91) | 0,42 | 85% |
| 18 h | 300°, 9° (astro a 0°) | 0,14 | 0,75 | (1,00; 0,62; 0,38) | (0,86; 0,77; 0,91) | 0,12 | 100% |
| 18:12 a 18:37 | nenhuma | 0 | 0,68 a 0,55 | sem efeito | esfria | 0 | 100% |
| 19 h | lua, 120°, 15° | 0,70 | 0,52 | (0,65; 0,74; 0,94) | (0,50; 0,60; 0,82) | 0,64 | 0% |
| 19:11 a 4:49 | lua com força total | 0,92 | 0,52 | (0,61; 0,75; 1,00) | (0,46; 0,58; 0,81) | 0,84 | 0% |

A luz direta tem força total das 6:38 às 17:22. Para linha de sombra e contraluz nítidas, fotografe entre 6,8 h e 17,2 h. A cor da lâmpada (`_LightColor0`) é `_ZxSunColor` com 6% de branco misturado, vezes a intensidade.

### 2.3 Globais publicados (todo shader do jogo lê daqui)

| Global | Conteúdo [leitura] |
|---|---|
| `_ZxSunDir` | xyz = direção **astronômica** para o sol (não a da lâmpada; de noite aponta para baixo do horizonte); w = `day` (0 noite, 1 dia) |
| `_ZxSunColor`, `_ZxKeyLight` | cor da luz direta; x = `key`, y = `intensity`, z = `overcast`, w = 1 (só marca que o controlador está ativo) |
| `_ZxAmbient`, `_ZxHemiSky`, `_ZxHemiGround` | ambiente e os dois polos do hemisfério (o que olha para cima e o que olha para baixo) |
| `_ZxSkyZenith`, `_ZxSkyHorizon`, `_ZxSkyGround` | as três cores do céu |
| `_ZxFogColor`, `_ZxFogParams`, `_ZxAerialTint` | névoa: (início, fim, queda por altura, densidade); perspectiva aérea: rgb = filtro, a = força |
| `_ZxCloudParams`, `_ZxSkyTime` | (cobertura, escala, velocidade, força da sombra de nuvem; a força segue `sunBeam`, não `key`); (hora, lua de sangue, chuva, bruma do poente) |
| `_ZxWetness`, `_ZxFlash`, `_ZxWind`, `_ZxAirTravel` | molhado 0 a 1; clarão do raio; vento |
| de outros scripts | `_ZxBolt`, `_ZxRainSlant`, `_ZxExposure` (`WeatherEffects`); `_ZxRoomAt/Axis/Half/Kind` (`Indoors`); `_ZxCaveLight` (`CaveWorld`); `_ZxWater` (`UnderwaterView`); `_ZxPlayerPos` |

`_ZxExposure` **não** é exposição de câmera: é quanto o herói está exposto à chuva (`rain × (1 − abrigo)`), lido só em C#.

### 2.4 Como a luz vira cor (o modelo que você alimenta)

`LightingToon`, em `Shaders/ToonLighting.cginc` [leitura]:

- **lado de luz** = `Albedo × _LightColor0` (cor × intensidade da lâmpada; ao meio-dia passa de 1,0). A largura da passagem é a `_BandSoftness` do material: **0,32** em `Terrain.shader`, que é o que vale no vale. O 0,44 de `Scripts/Runtime/World/Terrain/FacetedTerrain.cs` só é aplicado quando `island` é verdadeiro e o material tem `_RockLight`: é a ilha de protótipo (`-ilha`), não o vale;
- **lado de sombra** = `Albedo × tint × ZxAmbientFor(normal)`. `tint` é a `_ShadowTint` **fixa do material**; `ZxAmbientFor` é `_ZxAmbient` (ou a luz do cômodo) vezes o hemisfério. Da sombra, só o ambiente acompanha o céu; a tinta, não;
- **sombra projetada** = `smoothstep(0.35, 0.65, atten) × s.Gloss`, e `s.Gloss` vem de `ZxCloudShadow`, que já multiplica por `key`. Por isso `shadowStrength` não age em linha reta: com 0,65 ou mais não sobra luz na sombra; com 0,60 sobram 7%, com 0,50 metade, com 0,40 sobram 93%, e abaixo de 0,35 a sombra some [conta]. Os personagens usam limiares próprios: 0,4 a 0,6 em `Goblin.shader` e no pano de `Villager.shader`; no herói (`ToonOutlineTextured.shader`), meia largura de 0,38 a 0,10 em volta de 0,5, conforme N·L. Na **pele do morador** (`LightingPerson`) a conta é `lerp(limiar do pano, 0.50 + 0.50 × smoothstep(0.08, 0.92, atten), skin × 0.9)`: na sombra cheia sobram **0,45** da luz (0,9 × 0,5), não 0,5; na chuva 0,74 e na tempestade 0,81 [conta];
- **luzes extras** (passe `ForwardAdd`) somam só `Albedo × cor × faixa × atenuação`. O comentário explica: somar também o lado de sombra clarearia o retângulo inteiro da luz;
- **termo de noite** (a fonte é aqui): só os personagens têm. Com `night = (1 − _ZxSunDir.w) × _ZxKeyLight.w` e `céu = lerp(_ZxSunColor, _ZxSkyHorizon, 0.37)`, o herói (`LightingToonTextured`) e a criatura (`LightingCreature` em `Goblin.shader`) somam `night × céu × ((0,088 + 0,114 × para cima) × Albedo + _RimStrength × borda × (0,146 + 0,59 × para cima))`; o morador (`LightingPerson`) usa `0,085 + 0,11 × para cima` no preenchimento, mais a borda dele. `night` é o avesso de `day`: já vale 0,33 às 18 h [conta]. `LightingToon`, que pinta o mundo, não soma nada;
- a relva (`Grass.shader`) não usa N·L nem `_LightColor0`: mistura sombra e sol (`_ZxSunColor × _ZxKeyLight.y`) por `ZxCloudShadow × lerp(0.49, 1, day)`. Ela e a água (`Water.shader`) só têm o passe base: nenhuma luz local chega a elas [leitura] (o assunto é de `5-ambiente.md`, seção 2.5).

`_ShadowTint` de fábrica [leitura] (fonte: `1-direcao-de-arte.md`, seção 2.2, que guarda a tabela inteira por classe, com a posição da faixa): Toon e Foliage (0,55; 0,60; 0,82) · Terrain (0,58; 0,64; 0,86) · House (0,62; 0,66; 0,79) · Camp (0,63; 0,68; 0,81) · Horizon (0,51; 0,59; 0,83) · Goblin (0,66; 0,60; 0,72) · Villager (0,68; 0,61; 0,72) · heróis (0,70; 0,57; 0,60) e vizinhas, em `Scripts/Runtime/Characters/HeroMaterials.cs` e `KayaBody.cs`. O mundo sombreia para o azul e os personagens para o malva; nenhuma das duas muda com a hora.

### 2.5 Clima e cores por hora

Alvos em `Apply` [leitura]; `overcast = InverseLerp(1, 0.55, darken)` e `Sun.shadowStrength = key × Lerp(0.91, 0.44, overcast)`. Névoa já na escala do vale (`FogDistanceScale = 3.4` em `Scripts/Runtime/Gameplay/RegionWorld.cs`) [conta]:

| Clima | Cobertura | `overcast` | `intensity` às 12 h | `shadowStrength` | Luz que sobra na sombra projetada | Névoa: começa / fecha | Chuva |
|---|---|---|---|---|---|---|---|
| `Clear` | 0,40 | 0 | 1,06 | 0,91 | 0% (sombra cheia) | 202 m / 952 m | 0 |
| `Cloudy` | 0,58 | 0,40 | 0,89 | 0,72 | 0% | 159 m / 782 m | 0 |
| `Rain` | 0,82 | 0,89 | 0,69 | 0,49 | **54%** | 72 m / 510 m | 0,7 |
| `Storm` | 0,93 | 1 | 0,64 | 0,44 | 78% | 52 m / 408 m | 1 |

Na chuva sobram 54% de luz na sombra projetada do mundo; nos personagens (limiar de 0,4 a 0,6), 56% na chuva e 90% na tempestade [conta]. Com o tempo fechado o céu vai para um cinza azulado, a cor do sol anda até 52% do caminho para esse cinza, o ambiente cai até 24% e a densidade da névoa sobe de 0,59 para 0,91 [leitura]. A passagem entre climas é uma aproximação exponencial (63% em 12 s, 95% em 36 s) [conta]; o molhado sobe em 20 s e seca em 90 s, em linha reta [leitura]. `Set(hora, clima)` aplica tudo de uma vez, com o mundo já molhado, e é o que os roteiros e quase toda captura usam (as de bicho só acertam o relógio: seção 8).

Cores publicadas nas horas da matriz [conta, refeita das constantes de `Apply` em 23/12/2026]. Com a tabela de 2.2, esta é a fonte da skill para cor de céu, sol, ambiente e névoa:

| Hora | Clima | Zênite | Horizonte | Névoa | Sol (`_ZxSunColor`) | Ambiente | `intensity` |
|---|---|---|---|---|---|---|---|
| 23 h | limpo | (0,03; 0,06; 0,17) | (0,17; 0,27; 0,47) | (0,13; 0,21; 0,40) | (0,61; 0,75; 1,00) | (0,46; 0,58; 0,81) | 0,52 |
| 6,2 h | limpo | (0,18; 0,22; 0,50) | (0,98; 0,65; 0,52) | (0,65; 0,47; 0,51) | (1,00; 0,72; 0,52) | (0,87; 0,77; 0,91) | 0,82 |
| 10 h a 14 h | limpo | (0,06; 0,34; 0,76) | (0,68; 0,88; 0,99) | (0,53; 0,75; 0,93) | (1,00; 0,98; 0,93) | branco | 1,06 |
| 17,8 h | limpo | (0,18; 0,22; 0,50) | (1,00; 0,55; 0,31) | (0,66; 0,42; 0,39) | (1,00; 0,63; 0,39) | (0,87; 0,77; 0,91) | 0,82 |
| 18,3 h | limpo | (0,16; 0,19; 0,45) | (0,87; 0,51; 0,33) | (0,59; 0,38; 0,38) | sem efeito | (0,80; 0,74; 0,89) | 0,64 |
| 23 h | chuva | (0,10; 0,12; 0,16) | (0,18; 0,22; 0,30) | (0,16; 0,20; 0,26) | (0,71; 0,82; 0,99) | (0,36; 0,46; 0,64) | 0,34 |
| 6,2 h | chuva | (0,29; 0,33; 0,43) | (0,60; 0,56; 0,58) | (0,51; 0,50; 0,54) | (0,92; 0,80; 0,74) | (0,68; 0,61; 0,72) | 0,53 |
| 10 h | chuva | (0,33; 0,43; 0,57) | (0,61; 0,72; 0,82) | (0,55; 0,65; 0,76) | (0,92; 0,94; 0,95) | (0,79; 0,79; 0,79) | 0,69 |
| 17,8 h | chuva | (0,29; 0,33; 0,43) | (0,61; 0,54; 0,53) | (0,51; 0,48; 0,50) | (0,92; 0,75; 0,66) | (0,68; 0,61; 0,72) | 0,53 |
| 18,3 h | chuva | (0,19; 0,22; 0,30) | (0,45; 0,38; 0,36) | (0,37; 0,33; 0,35) | sem efeito | (0,64; 0,59; 0,70) | 0,42 |

### 2.6 Névoa e perspectiva aérea

Cada shader chama `ZxApplyAtmosphere` no fim (`ToonFinal`); o passe de luz extra só se apaga com a névoa. São duas camadas [leitura]. A **perspectiva aérea** começa a 40% da distância da névoa (81 m com céu limpo, 64 m nublado, 29 m na chuva, 21 m na tempestade [conta]) e leva a cor para `cor × 0,55 + _ZxAerialTint × 0,45`, com força 0,69 no limpo e 0,25 no fechado. A **névoa** é uma rampa linear entre início e fim, vezes a densidade; a cor dela puxa para a cor do sol olhando na direção dele e para o horizonte do lado da lua (`ZxFogColorFor`). Nas bordas do dia a bruma do poente (`haze`) traz o início para perto: com céu limpo, 126 a 133 m entre 6 h e 6,2 h e entre 17,7 h e 18,3 h, e 167 m às 7 h e às 17 h; na chuva, 64 m [conta]. A queda por altura usa o Y absoluto do mundo e é suave no vale (uns 6% a menos na altura da Ponte Central, Y 27,19 do motor) [conta].

### 2.7 Sombras

Só a luz direcional projeta sombra. `Zeldexile/ProjectSettings/QualitySettings.asset`, nível Ultra, que é o padrão e o único que roda (não há `SetQualityLevel` no código) [leitura]: 4 cascatas, `shadowDistance: 150`, divisões em 10, 30 e 70 m [conta], `shadowResolution: 2` (existe um nível acima), `shadowProjection: 1`, `shadowNearPlaneOffset: 3`. Na luz da cena `ValeInicial.unity`: sombra suave, `bias` 0,05, `normalBias` 0,4. O tamanho real do mapa de sombra é [suspeita]: só o RenderDoc diz. A sombra de nuvem (`ZxCloudShadow`) é procedural, corre com o vento e some junto com `sunBeam`: sob a lua não há sombra de nuvem. A sombra de canto (`NookShade`) alcança 0,62 m de uma quina. Sob os pés do herói há uma poça de contato (`ZxContactShade`, no máximo 17%).

### 2.8 Luzes locais

Todas são pontuais e **nenhuma projeta sombra** (`LightShadows.None` em todas) [leitura]:

| Luz | Arquivo (`Scripts/Runtime/...`) | Cor | Alcance | Força | Quando acende |
|---|---|---|---|---|---|
| Fogueira de acampamento | `World/Region/CampfireLook.cs` | (1; 0,52; 0,19) | 6,5 m | 0,17 de dia a 1,84 de noite, vezes (0,77 + 0,50 × pulso de 5 Hz) | sempre; `night = InverseLerp(0.28, -0.08, SunHeight)` |
| Lanterna de abrigo | idem | (1; 0,70; 0,33) | 3,6 m | 1,12 × `night` | noite |
| Lareira | `World/Region/Buildings.cs` | (1; 0,52; 0,20) | 7,5 m | 1,5 | só com a câmera dentro da casa |
| Lampião interno | idem | (1; 0,72; 0,38) | 7 m | 0,95; quase igual de dia e de noite (× 1,05 a 1,12) | só com a câmera dentro |
| Lampião externo | idem e `World/Region/Wayside.cs` | (1; 0,70; 0,33) | 7,5 m | casa 1,65 ± 0,12 e beira de estrada 1,75 ± 0,12, vezes a noite | noite (`InverseLerp(0.24, -0.06, SunHeight)` nas casas); apaga entre 48 e 75 m da câmera; o da casa apaga também quando a câmera entra nela |
| Tocha de caverna, archote dos sinos | `World/Region/CaveWorld.cs`, `SevenBells.cs` | (1; 0,62; 0,27) e (1; 0,55; 0,22) | 9 m | tocha: `reach × (0,86 ± 0,17)` (o 1,3 da criação é sobrescrito em `Update`); archote: `reach × 1,25`, com tremulação | por proximidade: a tocha apaga entre 14 e 24 m do herói, o archote entre 44 e 64 m |
| Clarão do raio | `World/Atmosphere/StormBolt.cs` | (0,34; 0,59; 1) | 7,5 m | até 2,2 por 0,425 s | tempestade |
| Golpe, prisma, baú | `Combat/ImpactCues.cs`, `Combat/PrismBeams.cs`, `Gameplay/TrialCoffer.cs` | cor da faísca; (1; 0,22; 0,16); (1; 0,64; 0,23) | 1,72 m × escala; 20 m; 2,8 m | 1,04 × o brilho da faísca; 1,1 × `strength`; 1,56 × `peak × fade` | durante o efeito; o desenho é de `7-efeitos.md` |

`Scripts/Runtime/World/Region/NearLights.cs` força por pixel as **6 luzes mais próximas** da câmera (`Always = 6`), reavalia a cada 0,12 s com folga de 2,5 m, e deixa as outras em `Auto`. O nível Ultra tem `pixelLightCount: 4`. Nenhum shader do projeto soma luz por vértice à mão e os surface shaders são `noambient`: uma luz que não entrou entre as escolhidas provavelmente não ilumina nada [suspeita; confirme no RenderDoc, procurando o passe extra da sétima luz]. Cada luz por pixel é um passe a mais em tudo o que ela alcança (Built-in, Forward). Capim e água não têm esse passe (2.4), e a natureza instanciada só recebe luz de lampião nas células marcadas por `InstancedNature.KeepLit` (`RegionWorld.cs`). Nas imagens de noite de 5.3 e 5.6 a poça de luz no chão é bem menor que o alcance da lâmpada e o capim em volta fica escuro [visto]; que a causa seja essa é leitura, não medida.

### 2.9 Interior de casa, caverna e debaixo d'água

`Scripts/Runtime/World/Region/Indoors.cs` publica os 4 cômodos mais próximos (até 90 m). No shader, `ZxEnter` calcula `zxRoom` (quanto o pixel está dentro) e troca o ambiente de fora por `zxRoomLight = (ambiente de fora × Daylight + (0,30; 0,185; 0,095) × Warmth) × canto` [leitura]. `Daylight` e `Warmth` saem de `Buildings.cs`: 0,58 e 0,95 nas casas, `Warmth` 1,05 na taverna, 0,86 e 0,46 no celeiro. O calor é **constante**: não sobe de noite. Dentro do cômodo o mundo, o morador e o bicho não molham, e a gota some (`ZxInRoom` em `Rain.shader`); o herói molha mesmo assim (tabela de 2.10).

Na caverna a luz vem de uma textura 3D (`_ZxCaveLight`: r = céu pelas aberturas, g = tochas, b = cristais), lida por `ZxCaveGlow`, mais as tochas pontuais. As sondas, de 2 em 2 m, são calculadas por `Tools/Caverna/lapa.py`, gravadas em `Zeldexile/Assets/Zeldexile/Resources/World/Lapa/lapa.bytes` e montadas por `CaveWorld.cs` [leitura]: mudar a luz da caverna é refazer esse arquivo, e quem mudar o relevo perto da Mesa Nordeste também precisa refazê-lo (`AGENTS.md`). O que o código faz com luz e névoa nos dois lugares fechados [leitura]:

| | Caverna (`Shaders/Cave.shader`, `Shaders/Atmosphere.cginc`, `Scripts/Runtime/World/Region/CaveWorld.cs`) | Debaixo d'água (`Scripts/Runtime/World/Underwater/UnderwaterView.cs`, `Shaders/Underwater.shader`, `Shaders/Lake.cginc`) |
|---|---|---|
| Quando vale | pixel dentro da grade de sondas: `zxRoom = smoothstep(0.08, 0.55, a)`, e o ambiente de fora dá lugar a `ZxCaveGlow × 1,12` | olho da câmera dentro de um `WaterVolume` (`Submerged`). Dois passes de tela em `BeforeForwardAlpha`: a cena é multiplicada pelo que a água deixa passar e somada ao que ela espalha |
| Luz do dia | canal r × `_ZxAmbient × lerp(0.42, 1, day) × (0,72; 0,79; 0,94)`: segue hora e clima, com piso de 42% de noite | `day` próprio: `SmoothStep` de `_ZxSunDir.y` entre −0,06 e 0,20, vezes `(1 − 0,30 × overcast)`; vezes 0,35 quando o olho está num cômodo (o lago da caverna) |
| Luz própria | tochas: canal g × 2,0 × (1,30; 0,86; 0,50), tremendo ±8%; cristais: canal b × (0,24; 0,80; 1,02); piso (0,034; 0,041; 0,055); mais as tochas pontuais de 2.8 | até 10 lâmpadas do fundo (`DeepLamp`), × 3,6 de noite e × 1,25 de dia. De noite a cena é multiplicada por 3 e a água espalha 40% da cor de dia, puxada para o azul (0,75; 0,80; 1,25) |
| Sol e sombra | a rocha só recebe o lado de luz do sol (`LightingCave`), com a sombra projetada de fora; a claridade de dentro entra como emissão, `Albedo × ZxCaveGlow × lerp(0.42, 1.08, ao)` | o fundo recebe a lâmpada e a sombra do mundo como em terra; cáusticas e feixes (um quarto da resolução) vezes `day` |
| Névoa | a do vale, sem exceção (`finalcolor:ToonFinal`) | a do vale continua nos shaders do fundo e dos bichos; por cima vem a da água: extinção `exp(−d × (0,062; 0,025; 0,022))` (o vermelho some primeiro; a 16 m sobram 37%, 67% e 70%) e cor de (0,15; 0,52; 0,54) perto a (0,016; 0,10; 0,235) no fundo |
| Chuva, raio, pós | a gota some dentro; só as bordas de fora molham; bloom e grade iguais aos de fora | gota, respingo e raios de sol em tela desligados; nada lê `_ZxFlash`; bloom e grade iguais |
| Fotos que existem | `Builds/ValeBench/final/a_lapa/` (22/12/2026, Kaya, 10 h, limpo) | `Builds/ValeBench/lago/` (21/12/2026, Kaya: 10,5 h, 17,6 h, 22,5 h e 14 h com chuva) |

A névoa do vale quase não age nessas distâncias: mesmo na tempestade ela só começa a 52 m [conta]. Medidas de 23/12/2026 com `paleta.py` no quadro inteiro, em y05 / y50 / y95 [medido]. Caverna: zona quente das tochas (`m-lapa-2-passo-3`, `-4` e `-5`: matiz 28° a 34°, `sat` 0,76 a 0,81) e zona fria de cristal e lago (`m-lapa-2-passo-7`, `sat` 0,28); a foto mais clara é `m-lapa-2-passo-6` (0,36 / 0,51 / 0,89) e a mais escura `m-lapa-2-passo-5` (0,11 / 0,19 / 0,56). Água: `l-fundo-praia` (raso, 10,5 h) 0,29 / 0,51 / 0,73 e `sat` 0,54; `l-luz-tarde` 0,15 / 0,23 / 0,30; `l-luz-chuva` 0,13 / 0,24 / 0,34; `l-luz-noite` (água aberta, 22,5 h) **0,08 / 0,10 / 0,14 e `sat` 1,00**: quase um valor só e um matiz só (200° a 215°); as pedras e as ruínas do fundo aparecem apagadas, e só os cristais e os peixes amarelos se destacam [visto; a foto não tem herói]. **Falta:** caverna de noite, no poente e na chuva; as duas com a Anahí; a entrada na água em quadros seguidos (só há quatro fotos, `l-mergulho-entra-1..4`).

### 2.10 Chuva, raio e molhado

- **Gota:** um sistema de partículas ("Chuva") numa caixa de 36 × 36 m, nascida 13,5 m acima de um ponto 6 m à frente da câmera; até 3540 gotas por segundo, vida de 1,1 s, queda a 25 m/s, sem pré-aquecimento. `Rain.shader` desenha por alfa, some perto da lente, entre 14 e 25 m, sob a lona do acampamento e dentro de cômodo, e não recebe névoa, clarão nem luz local [leitura]. Entre 25 m e o começo da névoa (72 m) não há gota nem cortina: a chuva só existe perto da lente.
- **Raio:** só em `Storm`. `_nextStrike` é marcado em `Start` (16 s depois de abrir o jogo), não quando a tempestade começa: passado esse tempo, o primeiro raio cai **no primeiro quadro** da tempestade; depois, um a cada 7 a 16 s (`UnityEngine.Random`), de 14 a 45 m do herói. O aviso de 5 s com faíscas só existe quando o herói carrega metal (60% das vezes; aí o raio cai nele). `Strike` chama `Flash(1)`: a lâmpada vai para (0,68; 0,81; 1) com +0,87 de intensidade, o ambiente ganha (0,105; 0,164; 0,256), o céu lê `_ZxFlash`, e o clarão decai a 4 por segundo (cerca de 0,25 s) [leitura].
- **Molhado:** um número global, `_ZxWetness`, que cada família de shader aplica do seu jeito. A tabela é a fonte da skill [leitura; "face" é `0.4 + 0.6 × up`: o primeiro número vale para a face virada para cima e o segundo para a parede]:

| Quem | Arquivo em `Shaders/` | Escurece até | Para de molhar sob teto? | Brilho e extras |
|---|---|---|---|---|
| Mundo que passa por `ToonSurf`: objetos, **casas, pontes, acampamento**, relógio de sol, vela, colheita, baús | `ToonLighting.cginc`; `House.shader`, `Bridge.shader`, `Camp.shader` e `Sundial.shader` chamam `ToonSurf` e herdam | 32% / 13% (`lerp(1, 0.68, wet × face)`) | sim: `wet = _ZxWetness × (1 − zxRoom)` | +0,35 × `wet` na face de cima |
| Terreno e trilha | `Terrain.shader`, `Trail.shader` | 32% / 13% | só sob a lona do acampamento (`ZxUnderCanvas`: 91% menos); não consultam `zxRoom` | |
| Árvores, arbustos e rochas instanciadas | `FoliageSurface.cginc` | 32% / 13% | não | +0,08 a +0,17 × molhado |
| Capim | `Grass.shader`, `TrialGrass.shader` | 28%, igual na folha inteira (`lerp(1, 0.72, _ZxWetness)`) | não | |
| Montanhas do horizonte | `Horizon.shader` | 27%; a neve não escurece | não | |
| Bordas de fora da caverna | `Cave.shader` | 32% / 13% | por dentro a rocha não molha | úmido fixo perto da água |
| Criaturas | `Goblin.shader` | 30% / 12% | sim | +0,09 × molhado no brilho |
| Moradores | `Villager.shader` | 26% / 10% | sim | |
| Heróis | `ToonOutlineTextured.shader` | 32% / 13% | **não**: molha dentro de casa (`diagnostico/3-personagens.md`, item 7) | +0,075 × molhado no brilho (`glint`) e véu frio (`damp`); as gotas de brilho em roupa e cabelo ficam dentro de `#if defined(ZX_HERO)` e só valem para o herói antigo (`heroi_meshy`, `Scripts/Runtime/Characters/SkinnedHero.cs`), não para Kaya e Anahí |

Os outros shaders (água, peixe, gel, olho, céu) não leem `_ZxWetness`. O fundo do lago usa `Sundial.shader` e `Camp.shader` (`Scripts/Runtime/World/Underwater/LakeBed.cs`) e por isso também escurece com a chuva, debaixo d'água. Casas, pontes e acampamento **molham** na chuva, porque herdam o `ToonSurf`; os detalhes que cada um pinta por cima com cor fixa (musgo, líquen, friso) entram depois e escapam do escurecimento na medida em que cobrem. O que não existe: abrigo sob copa e porosidade por matéria. Poça só a estrada desenha (`pond` e `pool` em `Trail.shader`, com reflexo na emissão; fonte: `5-ambiente.md`, seção 2.9); terreno, casas e pedra não têm. Madeira, pedra, pano e metal de uma mesma casa escurecem igual (receita R11 de `2-shaders.md`; 5.10).

### 2.11 Pós-processamento

Post Processing v2 (pacote 3.5.4), um volume global, câmera HDR com MSAA (8x em FHD, 4x acima) e SMAA. Valores de `PostProcessSetup.cs`, iguais aos do `.asset` em 23/12/2026 [leitura]. Esta seção é a fonte da skill para eles:

| Efeito | Valores |
|---|---|
| Bloom | intensidade 1,3 · limiar 0,95 · joelho 0,6 · teto (`clamp`) 2,8 · difusão 7 |
| Grade | modo HDR, tonemapper Neutral, `postExposure` +0,2 EV (× 1,149), saturação +12, contraste +8, temperatura +3 |
| Vinheta | 0,26, suavidade 0,45 |

Antes do bloom, em `BeforeImageEffects`, passa o desfoque da distância (`FarBlur`, 26/12/2026): de 90 a 450 m, raio de 2,4 px em 1080 linhas; valores e limites em `Docs/Regiao-Vale-Inicial.md`, "Desfoque da distância". Shader que copia `CameraTarget` com `Blit` precisa declarar `_MainTex` em `Properties`, senão o MSAA não é resolvido e ele lê o quadro anterior [medido].

Não há exposição automática: a exposição é a mesma o dia inteiro. O projeto está em espaço **Gamma** (`m_ActiveColorSpace: 0` em `ProjectSettings.asset`). No passe final o pacote converte o quadro para linear, soma o bloom, aplica exposição e grade, e reconverte (`Uber.shader`, blocos `UNITY_COLORSPACE_GAMMA`). O editor do próprio pacote avisa que grade HDR em Gamma não sai correta (`ColorGradingEditor.cs`). As cenas `Abertura.unity` e `Showcase.unity` não têm volume de pós [leitura]; o inventário e o palco do menu usam câmera sem HDR (`Scripts/Runtime/UI/GearStudio.cs`, `HeroStage.cs`).

**Conversão do bloom** (a conta fica só aqui). `Bloom.cs` do pacote (`Library/PackageCache/com.unity.postprocessing@.../PostProcessing/Runtime/Effects/Bloom.cs`) faz [leitura]: `lthresh = Mathf.GammaToLinearSpace(limiar)`; `knee = lthresh × joelho + 1e-5`; manda ao shader `(lthresh, lthresh − knee, 2 × knee, 0.25 / knee)`; `lclamp = Mathf.GammaToLinearSpace(teto)`; e a intensidade vira `2^(intensidade / 10) − 1`. Com os valores de hoje [conta]: limiar 0,95 → **0,890**; joelho 0,534; a curva começa em **0,356**; teto 2,8 → **cerca de 9,6** (com expoente 2,2; com 2,4 seria 11,8: a curva de `GammaToLinearSpace` acima de 1 é [suspeita]); intensidade 1,3 → fator **0,094**. O filtro que escolhe o que brilha (`Bloom.shader`, `Prefilter`: `min(teto, cor)` e depois `QuadraticThreshold`) lê o quadro sem converter, isto é, **ainda codificado** [leitura]. Fração do brilho de um pixel que vai para o bloom, pelo valor codificado dele [conta]: 0% em 0,36 · 2% em 0,50 · 8% em 0,70 · 15% em 0,89 · 19% em 1,00 · 22% em 1,06 · 41% em 1,5. O que isso muda na prática está em 5.8.

Antisserrilhado e escala: o Built-in da Unity 6000.6 não tem DLSS, FSR nem STP; resolução dinâmica ele tem, mas no Windows só em DirectX 12, e o jogo abre em Direct3D 11; o TAA do pacote de pós existe (pede vetores de movimento e textura de profundidade), nunca foi ligado aqui e não amplia a imagem. A tabela e as opções moram em `8-desempenho.md`, seção 5.7.

## 3. Regras da casa

| Regra | Fonte | Por quê |
|---|---|---|
| A troca entre sol e lua acontece com `key` = 0; uma sombra acesa nunca pula de lado no horizonte | comentário em `Apply` | sombra trocando de lado é o pisca mais visível do ciclo inteiro |
| Mesmo com tempo fechado, chão, frente de chuva e céu alto mantêm cores separadas | comentário no bloco de `overcast` | chuva não pode virar um cinza só |
| Luz extra soma só o lado de luz | comentário em `LightingToon` | somar a sombra clarearia todo o retângulo de alcance da luz |
| Lâmpada de dentro só acende com a câmera dentro da casa | comentário em `Buildings.cs` | sem sombra, a luz atravessa a parede |
| O bloom tem teto | comentário em `PostProcessSetup.cs` | um pixel HDR isolado não pode borrar o personagem numa virada (em Gamma o teto de hoje quase não corta: 2.11) |
| Nada piscando; efeito sutil | gosto do dono; `Docs/GDD.md` (vaga-lumes reduzidos) | clarão, tremulação de fogo e troca de luz mais próxima já nascem suspeitos |
| Sem recorte do cenário em volta do herói | `Docs/Regiao-Vale-Inicial.md` | o herói se separa do fundo por valor e cor, não por halo nem máscara |
| Luz e fogo servem para orientar; cada região tem identidade de luz e atmosfera | `Docs/Biblia-de-Design.md` | a luz quente deve ser o ponto que chama o olho, não um banho geral |
| Silhueta legível a 50 m | `Docs/GDD.md` | névoa e noite não podem comer a figura nessa distância (em tempestade a névoa começa a 52 m) |
| A noite do vale nunca foi revisada | `Docs/Regiao-Vale-Inicial.md`, "Pendências reais" | trate toda imagem noturna como coisa nova: não há aprovação anterior a preservar |
| Dois heróis | `AGENTS.md`; `SKILL.md` | a Anahí tem cabelo escuro e comprido sobre a mesma camisa clara: a mesma luz dá outra leitura da figura (7.2) |
| Nada no mundo anuncia o chefe secreto do alto da Mesa Norte | `AGENTS.md` | não crie luz, névoa nem céu especial naquele ponto |
| Direct3D 11 | `AGENTS.md` | em Direct3D 12 a placa travou |
| O projeto migra para URP antes do lançamento | `Docs/GDD.md` | deixe a conta de luz em função de `.cginc`, não espalhada, para portar uma vez só |

## 4. Sintoma → causa provável → onde olhar → como confirmar

| Sintoma na captura | Causa provável | Onde olhar | Como confirmar |
|---|---|---|---|
| Noite chapada: tudo azul-esverdeado, sem direção de luz | luz e sombra quase iguais (razão 1,1 contra 1,7 de dia [conta]); tinta azul sobre ambiente azul | `Apply` (ambiente e `intensity` de noite), `LightingToon` | matriz às 23 h; `paleta.py`: y05 / y50 / y95 e `sat` |
| Personagem ou bicho "aceso" de noite | termo de noite (2.4) só nos shaders de personagem | `ToonOutlineTextured.shader`, `Goblin.shader`, `Villager.shader` | `cor-heroi-no-mundo.txt` às 23 h, com os dois heróis; `paleta.py` com as caixas `camisa` e `chao` de 7.2 |
| Céu quente e chão frio na aurora e no poente | lâmpada a 9° (N·L 0,16 no plano), `key` abaixo de 1; sombra violeta-azulada | `sunBeam`, `hemiSky` da borda, rampa de `LightingToon` | matriz às 6,2 h e 17,8 h; `paleta.py` com regiões de céu e de chão |
| Sombra projetada some de repente (sol baixo ou tempo fechando) | `shadowStrength` passa pelo `smoothstep(0.35, 0.65)` | `Sun.shadowStrength` em `Apply`; `LightingToon` | `-zxsky`, quadros perto das 17:45; coluna `shadow` do CSV |
| A luz dá um salto visível no entardecer | degrau de constante; piso de 9° da lâmpada | `Apply`; `SkyFlowTests` | `-zxsky`, um trecho por vez: `estabilidade.py --qps 24 --trecho 192-287` e depois `--trecho 288-383` ("salto de luz"; seção 8) |
| Rosto laranja estourado dentro de casa | lareira e lampião somam em Gamma, sem sombra e sem faixa própria | `Buildings.cs`; passe extra dos shaders de personagem | `-zxmoradores -zxparte retratos-noite`; `paleta.py` no rosto |
| Lampião acende ou apaga ao andar | só 6 luzes por pixel, trocadas a cada 0,12 s; lampião externo apaga entre 48 e 75 m | `NearLights.cs`, `Wayside.cs` | nenhuma captura anda de noite: peça ao dono para andar entre os lampiões da vila, ou fotografe o mesmo lampião de 40, 60 e 80 m num roteiro |
| Capim escuro em volta de fogueira ou lampião aceso | capim e água sem passe de luz extra (2.8) | `Grass.shader`; o assunto é de `5-ambiente.md` | `-zxcamp` (`-noite`), `-zxvale` (`-feira-noite`): a terra acende e o capim ao lado, não |
| Foto de chuva com gotas só no alto do quadro | a chuva começa na `foto`; em 0,4 s há um terço das gotas | `PlacesCapture.cs`, `WeatherEffects.cs` | repita com foto de aquecimento (seção 8) |
| Chuva lava a cor e afunda o primeiro plano (pior de noite e nas bordas do dia) | `intensity` × 0,65 (0,61 na tempestade), cor do sol dessaturada, ambiente até 24% menor, névoa a 72 m, albedo molhado × 0,68, tudo ao mesmo tempo | bloco `overcast` de `Apply`; `ToonSurf` | fotos `-chuva-` contra as `-limpo-` da mesma hora: y05, `sat` e as caixas `caminho` e `capim` de 7.1 |
| Debaixo d'água, de noite, tudo num azul só | `day` da água em zero: a cena vezes 3 e a água espalhando 40% da cor (2.9) | `UnderwaterView.cs`, `Underwater.shader`, `Lake.cginc` | `-zxlago -zxparte luz` (`-luz-noite`); `paleta.py`: a distância entre y05 e y95 |
| Halo ou brilho estourado em roupa clara, céu ou fogo | lado de luz acima do começo da curva do bloom; soma de luzes | `PostProcessSetup.cs`; 2.11 e 5.8 | `paleta.py --regiao` na mancha: y95 em 1,00 e a cor `luz` sem matiz; RenderDoc para ver o valor antes do pós |
| Borda de sombra serrilhada ou rastejando no chão | resolução da cascata; sol andando | `QualitySettings.asset` | `-zxestavel -zxcausas` (variantes `sol-parado` e `sem-sombra`) |
| Sombras acabam numa linha no campo aberto | `shadowDistance` 150 m, antes da névoa (202 m) [suspeita] | `QualitySettings.asset` | mirantes abertos da matriz, às 10 h |
| Peixe ou geleca iluminados de cima no crepúsculo | shader lê a luz sem passar por `key` [suspeita] | `Fish.shader`, `Slime.shader`, `SlimeCore.shader` | `-zxponto` às 18,3 h na margem |
| Captura de noite de bicho muda a cada execução | a captura só acerta a hora; o clima é sorteado | seção 8 | rode duas vezes e compare |
| Cor do herói diferente no menu, no inventário e no jogo | palcos com luz própria e sem pós | `GearStudio.cs`, `HeroStage.cs` | `-zxmenu`, `-zxequip` e uma foto do vale, lado a lado |

## 5. Técnicas e receitas para este jogo

Cada receita diz se é princípio (vale em qualquer pipeline) ou coisa do Built-in. Na migração para URP mudam o passe de luz extra (as luzes adicionais deixam de ser um passe por luz), a configuração das cascatas, o pós (outro sistema de volumes) e, se o dono decidir, o espaço de cor; não mudam a tabela de cor por hora, a regra da tinta de sombra, o preenchimento como termo do passe base nem o modo de fotografar. Confira os detalhes do URP na documentação da versão em uso antes de afirmá-los num relatório.

**5.1 Roteiro de cor por hora** (princípio).
- Problema: cada hora é ajustada sozinha e ninguém escreveu como cada momento deve parecer; aí uma correção ao meio-dia estraga o poente sem ninguém notar.
- Aqui: escreva antes uma tabela de seis momentos (noite, aurora 6,2 h, manhã, meio-dia, poente 17,8 h, crepúsculo sem luz direta 18,3 h) por cinco papéis (céu alto, horizonte, luz, sombra, névoa), com os três valores que o olho deve ler (céu, lado de luz, lado de sombra); a tabela de 2.5 é o ponto de partida. Só então mexa em `Apply`. A função `Sky(night, edge, noon)` mistura três chaves; só `horizon` e `sunColor` têm chave separada de manhã e de tarde. Para um momento novo, crie uma chave com `Ease` próprio em vez de torcer as existentes.
- Custo e risco: nenhum custo de GPU. Cada constante move os 11 mirantes de uma vez, e `SkyFlowTests` reprova degrau. Como provar: folha da matriz com uma linha por mirante e uma coluna por hora; `paleta.py` por foto; `-zxsky` e a varredura de 5.11 para degraus.

**5.2 Tinta de sombra que acompanha o céu** (princípio).
- Problema: a sombra é tinta fixa do material vezes ambiente. No mundo, tinta azul sobre ambiente azul: à meia-noite o canal azul da sombra do terreno (0,76) passa o da luz (0,52) [conta]. Nos personagens a tinta é malva: duas famílias (C5).
- Aqui: separe "quanto escurece" (valor, do material) de "para que cor puxa" (matiz, do céu). Uma função nova em `Atmosphere.cginc` (hoje não existe) devolve a cor de sombra da hora, e cada modelo de luz faz `tint = lerp(_ShadowTint, luminância(_ShadowTint) × corDaHora, k)`; com `k` = 0 nada muda. A cor da hora pode sair de `_ZxAmbient` e `_ZxHemiSky` ou de um global novo publicado por `Apply`. Quem escreve é `2-shaders.md`; a família de cor é de `1-direcao-de-arte.md`.
- Custo e risco: uma mistura por pixel. Muda todos os materiais de uma vez: rode a matriz inteira e `cor-heroi-no-mundo.txt`, com os dois heróis.
- Como provar: `d_matiz_sombra` de `paleta.py` entre herói e mundo, nas oito situações (base em `references/rubrica.md`, C5, e em 7.2).

**5.3 Noite legível sem lavar** (princípio, com os números daqui).
- Problema: a noite de hoje é o dia mais escuro e tingido. Com céu limpo nada afunda no preto, mas a imagem usa só a faixa de 0,08 a 0,25 de luminância, com saturação 0,74 [medido no quadro inteiro de `Builds/ValeBench/final/a_vale/m-feira-noite.png`] e um matiz só [visto]. Com chuva a mesma noite afunda (y05 0,03: base em 7.2).
- Princípio: a noite se lê por três valores (céu, lado da lua, sombra) e por silhueta contra céu ou névoa. A saturação cai e as luzes quentes passam a ser a única cor quente do quadro.
- Aqui, na ordem: (a) abra a razão entre luz e sombra, baixando o valor do ambiente noturno ((0,458; 0,578; 0,806) e `hemiSky`) ou subindo a lua (`Lerp(0.524, 0.864, day)`); (b) tire saturação da sombra noturna (5.2); (c) use a névoa como fundo: silhueta de árvore contra névoa um pouco mais clara lê melhor do que contra mato do mesmo valor; (d) dê o mesmo piso de luz a mundo e personagem (5.6).
- Risco: escurecer a sombra esconde o caminho; clarear lava. O ponto certo é decisão do dono: mostre duas opções.
- Como provar: fotos das 23 h da matriz (`paleta.py`: y05, y50, y95, `sat`), `-zxvale` (`-noite`) e a foto `<nome>-hora23` de `-zxfield` (câmera do jogo, parada). Meça o y50 de três caixas (céu, chão no lado da lua, chão na sombra de uma árvore) antes e depois: a mudança só vale se a distância entre lado da lua e sombra crescer sem o y05 da foto cair.

**5.4 Aurora e poente que chegam ao chão** (princípio; os números são daqui).
- Problema: céu rosa e laranja sobre chão verde-petróleo frio [visto: `Builds/ValeBench/final/a_vale/m-feira-tarde.png`]. Com a lâmpada presa a 9° o chão plano recebe N·L 0,16. No vale (`_BandSoftness` 0,32), **66%** da cor do chão plano vem do lado de sombra às 17,7 h (`key` 0,64) e **75%** às 17,8 h e às 6,2 h, as horas da matriz (`key` 0,46) [conta]. Com o 0,44 da ilha de protótipo seriam 79% e 85%. No capim, que tem outra conta (2.4), 38% e 57%. O lado de sombra, nessa hora, é ambiente (0,87; 0,78; 0,91) vezes o polo de céu vezes a tinta azul.
- Princípio: com sol rasante o plano quase não recebe luz direta; quem pinta esquenta o preenchimento e alonga a sombra.
- Aqui, três caminhos: (a) esquentar o polo de cima do hemisfério na borda (`hemiSky`, hoje (0,92; 0,924; 1,104)); (b) subir o piso da lâmpada acima de 9° nas bordas (`SkyFlowTests` exige mais de uns 8° e menos de uns 15° de desvio do astro com a lâmpada acesa: como ela só apaga com o sol 3° abaixo do horizonte, o piso cabe até uns 12° [conta]); (c) alargar a faixa de luz do terreno para sol rasante, com `2-shaders.md`.
- Risco: (a) muda toda sombra da hora, inclusive a do rosto; (b) encurta toda sombra projetada em relação ao disco.
- Como provar: matriz às 6,2 h e 17,8 h; `paleta.py --regiao ceu=0,0,1,0.2 --regiao chao=0.3,0.75,0.9,1`. Na foto acima essas caixas dão y50 0,49 no céu (luz a 21° de matiz) e 0,22 no chão (matiz perto de 160°) [medido].

**5.5 Transição de clima e de luz sem degrau** (princípio).
- Princípio: cada grandeza anda na sua velocidade e nenhuma passa por limiar duro; o que precisa andar em linha reta é o que o olho vê, não o parâmetro.
- Aqui: tudo se aproxima exponencialmente (12 s) e os raios de sol somem com fade (`SunShafts`). O ponto fraco é a sombra projetada: de `Cloudy` para `Rain` a força vai de 0,72 a 0,49 e a luz que sobra na sombra de 0% a 54%, com a mudança concentrada no fim [conta]. Receita: decidir em `Apply` a escuridão visível e publicar a força que a produz depois do `smoothstep`, ou tirar o limiar da força e deixá-lo só na borda da sombra (com `2-shaders.md`).
- Como provar: **hoje não dá, e o que falta é código de captura.** O que existe [leitura]: `Set(hora, clima)` chama `Apply(1f, true)`; `WeatherTable.Force` só é chamado dentro do `AtmosphereController` (em `Awake` e em `Set`); `PlacesCapture.cs` chama `Set` a cada `foto`; o `-zxsquall` troca o clima com `Set` nos quadros 0, 78 e 167, e o `-zxsky` em 492, 504 e 516. O que falta, para propor ao dono: (1) uma ordem de roteiro que troque o clima **sem** `instant`, deixando a rampa correr; (2) quadros seguidos durante a rampa, que é a rajada de `references/bancada.md`, seção 11: a 60 quadros por segundo, 720 quadros cobrem 63% da passagem e 2160 cobrem 95%; o molhado leva 1200 para subir e 5400 para secar [conta]; (3) o mesmo para a hora: o relógio correndo sozinho de 17,5 h a 18,7 h com a câmera parada (72 s reais), porque o `-zxsky` pula de 2 a 4 min de jogo por quadro. A troca lenta de clima e de hora ainda não está naquela lista. Até lá, `-zxsquall` e `-zxsky` mostram estados, não a passagem: escreva isso na lista Suposto do relatório.

**5.6 Luz de preenchimento estilizada** (princípio).
- Princípio: preenchimento é um termo do passe base, não uma segunda luz: não projeta sombra, não custa passe, e precisa ser o mesmo para mundo e personagem, ou a figura flutua.
- Aqui: de dia o preenchimento já é o hemisfério (céu por cima, chão por baixo; na borda do dia o chão devolve quente, (1,13; 0,91; 0,81)). De noite os personagens ganham o termo de noite de 2.4 e o mundo nada. Em `Builds/itens/camp-noite.png` [medido com `paleta.py`, caixas `goblin=0.165,0.60,0.20,0.67`, `arvores=0.2,0.29,0.9,0.355` e `capim=0.4,0.75,0.8,0.95`] o goblin claro (y50 0,23 e y95 0,38, sobre árvores em 0,15 e 0,25 e capim em 0,17 e 0,23) é o arqueiro, branco por regra em qualquer tier (`GoblinActor.Dye`, em `Scripts/Runtime/Characters/GoblinActor.cs`) [leitura]: esse número exagera o termo de noite. Bicho de cor natural mais claro que o capim de noite: `Builds/itens/goblin-noite.png` e `Builds/zb/bugio/bugio-noite.png`, de 19/12/2026 (fonte: `diagnostico/4-criaturas.md`, item 3). Nos heróis, 7.2. Uma função só em `Atmosphere.cginc`, chamada por `LightingToon` (mundo), `LightingToonTextured` (heróis), `LightingCreature` e `LightingPerson`, resolve os dois lados (`1-direcao-de-arte.md`, 5.8). Os outros modelos de luz (`ToonSmooth`, `Cave`, `HeroEye`, `Earth`) e o capim, que tem passe próprio, precisam da mesma decisão, ou viram a próxima divergência.
- Risco: se o termo for só somado ao mundo, a noite clareia e achata; combine com 5.3 (a).
- Como provar: `cor-heroi-no-mundo.txt` às 23 h, com os dois heróis e as caixas `camisa` e `chao` de 7.2 (a `separacao_y` da caixa do cabeçalho inclui o fundo e não enxerga a diferença), mais a folha; captura de noite do bicho com clima fixado.

**5.7 Luz local quente sem estourar** (específico do Built-in em Gamma).
- Problema: rosto laranja chapado dentro de casa à noite. Em `Builds/ValeBench/final/cam-noite/m-retrato-noite-benedita.png` [medido com `paleta.py`]: na mão (`mao=0.04,0.71,0.125,0.80`) a cor de luz é #d45b04 com `sat` 0,90; na testa (`testa=0.353,0.333,0.400,0.383`), #b95415 e 0,81; a cortina ao lado (`cortina=0.165,0.25,0.21,0.42`) fica em 0,14. Uma máscara castanha de borda dura atravessa bochechas e nariz, ao lado de cortinas azuis e camisa branca que continuam normais [visto].
- Causa: a luz pontual é somada em valores Gamma, sem sombra. Lareira (1; 0,52; 0,20) × 1,5 sobre pele leva o vermelho acima de 1 e deixa o azul perto de 0,1 [conta].
- Aqui: (a) baixar força e saturação das lâmpadas internas e pôr o calor no ambiente do cômodo (`Warmth`), que não estoura nem custa passe; (b) fazer `Warmth` variar com a hora (de dia manda a janela, de noite o fogo); (c) limitar a soma no passe extra dos personagens, com `2-shaders.md` e `3-personagens.md`.
- Como provar: `-zxmoradores -zxparte retratos-noite` e `paleta.py --regiao rosto=...`: olhe a cor `luz` e o `sat` da caixa. Contra a base acima, o azul da pele na luz precisa subir, o `sat` cair, e a máscara castanha sumir da folha; cortina e camisa não podem mudar.

**5.8 Pós em Gamma: o que dá para fazer hoje** (específico do Built-in).
- Problema: a conta de luz é feita em valores codificados e o pós trata o quadro como sRGB. Pela conversão de 2.11, a curva do bloom começa em 0,36 do valor codificado, 15% do brilho já passa em 0,89 e o teto (perto de 9,6) quase nunca corta; quem segura o efeito é o fator de intensidade 0,094. Ao meio-dia o lado de luz é `Albedo × 1,06` mais 8% da segunda faixa: albedo claro já está dentro da curva.
- Regras práticas: corrija a luz na fonte (`Apply`, shader), não com mais grade; julgue pela imagem final, nunca pelo valor da constante; lembre que mexer no perfil muda todas as telas com pós e nenhuma das sem pós (2.11).
- Exposição: é fixa. O pacote tem exposição automática, nunca ligada aqui; ela muda o brilho sozinha, e o dono não quer nada pulsando. A alternativa barata é conduzir a exposição por hora dentro de `Apply`, que é o que `intensity` já faz.
- Migrar para Linear ou URP muda o resultado de toda constante de `Apply` e de toda soma de luz. É um projeto, não um ajuste: antes, guarde a matriz aprovada pelo dono como alvo (`references/rubrica.md`, "Como ler os critérios"). O caminho até o DLSS passa por migrar para o URP **e** subir para a Unity 6.7, e pede desligar o MSAA, que hoje segura a borda das folhas (`8-desempenho.md`, seção 5.7).

**5.9 Fotografar a volta da luz no rosto e a contraluz** (princípio: a foto precisa saber onde está a luz).
- Volta da luz (C3): o sol fica parado e o rosto gira. `rosto-volta-da-luz.txt` usa 8 h (sol a 120° e 30° de altura). O pior caso do rosto é a luz de pino, das 11 h às 13 h (sol a 75° ou mais): gere com `python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py rosto --hora 12 --saida Builds/vis/<assunto>/rosto-12h.txt` (a ajuda do programa dá a `--altura` do rosto de cada herói).
- Contraluz (C4): câmera no lado oposto ao da luz, olhando para o herói. `cabelo-contraluz.txt` usa 17 h (sol a 300° e 15°) e três planos: `perto`, `5m` e `ceu` (novo, ainda sem foto de base). Contraluz de lua: às 21 h a lua está a 120° e 45°; ponha a câmera do lado 300°. Posição da câmera em (u, v): `herói + d × (sen az, cos az)`, com `az` = azimute do lado onde a câmera fica.
- Antes de julgar, confira na própria foto que a sombra do herói no chão aponta para onde a tabela de 2.2 manda. Se não aponta, a hora ou o rumo estão errados e a foto não prova nada.

**5.10 Molhado por matéria e chuva em três distâncias** (princípio).
- Princípio: superfície porosa molhada escurece e ganha brilho, porque a água enche os poros; superfície lisa (metal, couro encerado) quase não muda. E a chuva se lê em três distâncias: risco perto da lente, cortina a meia distância, névoa ao longe.
- Aqui: o molhado é um número só, com um piso por família de shader e não por matéria (tabela de 2.10), e a gota acaba a 25 m. A receita do shader é a R11 de `2-shaders.md`: um fator de porosidade por matéria (terra alto, pedra médio, madeira pintada e metal baixo) multiplicando o escurecimento, com o brilho em faixa chapada e não em degradê. Do seu lado fica a camada de meia distância (gotas maiores e lentas além de 25 m, ou névoa entrando mais cedo). Poça fora da estrada (a trilha já desenha as dela: 2.10) pede outra conta (a normal vira a do plano d'água): só a pedido do dono. Custo e risco: a porosidade é uma multiplicação; a camada de meia distância é transparência em tela cheia (meça com `8-desempenho.md`) e não pode cintilar.
- Como provar: roteiro com `tempo Rain` olhando um acampamento; `paleta.py` com uma caixa no chão sob a lona e outra no chão ao lado. A razão entre os dois y50 é o quanto o molhado escurece, sem misturar com a queda de luz do tempo fechado: pela conta de hoje, cerca de 0,70 (0,68 fora contra 0,97 sob a lona) [conta]. Repita por matéria depois da mudança.

**5.11 Varredura de hora em passos curtos** (princípio).
- Princípio: degrau de luz se acha comparando vizinhos, não olhando cinco horas soltas.
- Aqui: a matriz tem cinco horas, e `-zxsky` anda de 2 a 4 min de jogo por quadro com a câmera girando. Para uma borda do dia, gere `python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py matriz --mirantes entrada,bosque,vale_amplo --horas 17,17.2,17.4,17.6,17.8,18,18.2,18.4,18.6,18.8,19 --climas Clear --sem-medir --saida Builds/vis/<assunto>/poente.txt` e rode com `-zxponto`; para a aurora, de 5 a 7. Com o herói em quadro, `roteiro.py cor --horas ...` (`1-direcao-de-arte.md`, 5.12).
- Como provar: `folha.py` com uma linha por mirante; `paleta.py --json` em cada foto e a diferença de y50 e de `sat` entre fotos vizinhas. O maior degrau aponta a hora a abrir na folha. Anote em quantas fotos a sombra projetada leva para sumir: hoje a luz que sobra nela vai de 4% a 99% em 9 min de jogo, das 17:41 às 17:50 [conta].

## 6. Como capturar e o que olhar

Comandos, gramática e limites de processo estão em `references/bancada.md`; aqui só o que cada captura mostra da luz. **Dois heróis:** toda captura com herói em quadro roda sem bandeira (Kaya) e com `-zxheroi anahi`; pela bateria, `--herois kaya,anahi`.

| Captura | Mostra | Não mostra |
|---|---|---|
| `-zxponto roteiros/matriz-luz-clima.txt` | C6: 11 mirantes × 6,2 h, 10 h, 17,8 h, 18,3 h (sem luz direta) e 23 h × limpo e chuva; custo por mirante | passagem de hora ou de clima; movimento; herói; a primeira foto de chuva sai com poucas gotas (seção 8). Ainda não tem base (7.2) |
| `-zxsky` (`-zxsample` salva um quadro a cada seis) | a hora andando: quadros 000 a 095 aurora (5,2 a 8,5 h), 096 a 191 dia (9 a 15 h), 192 a 287 tarde (15,7 a 19 h), 288 a 383 anoitecer (18,1 a 21,9 h), 384 a 479 herói andando (16,3 a 19,7 h), 480 a 491 lua de sangue, 492 a 527 nublado, chuva e tempestade às 11,3 h; CSV com hora, ambiente, intensidade, força da sombra e direção da lâmpada | cada quadro pula de 2 a 4 min de jogo; a câmera muda de lugar a cada trecho, gira nos quatro primeiros, segue o herói no quinto e só fica parada de 480 em diante; o clima entra de uma vez |
| `-zxsquall` | chuva às 16,79 h, tempestade às 17,53 h (quadro 78), um raio no quadro 125, chuva de novo às 18,22 h (quadro 167); CSV com chuva, molhado e vento | a rampa entre climas; mais de um raio |
| `-zxvale` | feira e pouso às 17,7 h (`-tarde`) e às 21,5 h (`-noite`), limpo | chuva |
| `-zxqueda` | cachoeira às 17,6 h, 22,5 h e às 14 h com chuva | |
| `-zxlago -zxparte luz` | debaixo d'água às 17,6 h (`-luz-tarde`), 22,5 h (`-luz-noite`) e 14 h com chuva (`-luz-chuva`), cada uma também na fossa (`-fossa`); a parte `fundo` fotografa às 10,5 h | aurora, poente, tempestade; a entrada na água em movimento |
| `-zxlugares -zxparte lapa` | a caverna às 10 h, limpo: `-lapa-1-trilha`, `-lapa-2-passo-1..9`, `-lapa-3-lago`, `-lapa-4-margem` | qualquer outra hora ou clima: a parte de céu da luz da caverna (2.9) nunca foi fotografada de noite |
| `-zxfield` | a câmera do jogo andando no vale às 9 h, limpo (quadros 000 a 191), e três fotos **paradas** dessa câmera: `<nome>-hora17` (17,5 h), `<nome>-hora23` (23 h) e `<nome>-hora12` (12 h com chuva, 1,5 s reais depois de `Set`: a chuva já caiu) | andar no poente, de noite ou na chuva; custo (VSync ligado) |
| `-zxmoradores -zxparte retratos-noite` (19,6 h), `chuva` | luz de dentro de casa sobre rosto; moradores na chuva | |
| `rosto-volta-da-luz.txt`, `cabelo-contraluz.txt`, `cor-heroi-no-mundo.txt` | C3, C4 e C5 com a luz do mundo | outras horas: gere com `roteiro.py` (5.9, 5.11) |
| `-zxhero`, `-zxprofile` | retratos às 10 h, à tarde (17,8 h) e de noite (23 h); meia-volta pela frente do rosto às 15,5 h (de −90° a +90°, cinco paradas de 12 quadros) | a nuca e a contraluz: a câmera do `-zxprofile` nunca passa para trás da cabeça |
| `-zxestavel -zxcausas` | separa sombra e sol andando das outras causas de cintilação | só 10 h, limpo |

Os programas, com os caminhos de uma volta (da raiz do repositório):

    python .claude/skills/salceda-stylized-rendering-director/scripts/folha.py --saida Builds/vis/<assunto>/folha-matriz-limpo.jpg --colunas 5 "Builds/vis/<assunto>/depois/matriz/*-limpo-*.png"
    python .claude/skills/salceda-stylized-rendering-director/scripts/paleta.py --regiao quadro=0,0,1,1 --regiao caminho=0.05,0.68,0.4,0.9 --regiao capim=0.66,0.72,0.95,0.92 --json Builds/vis/<assunto>/depois/cor-kaya.json "Builds/vis/<assunto>/depois/cor-kaya/cor-kaya-cor-*-[0-9][0-9][0-9][0-9].png"
    python .claude/skills/salceda-stylized-rendering-director/scripts/estabilidade.py --qps 24 --trecho 192-287 Builds/vis/<assunto>/depois/ceu
    python .claude/skills/salceda-stylized-rendering-director/scripts/comparar.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2 --saida Builds/vis/<assunto>/comparacao
    python .claude/skills/salceda-stylized-rendering-director/scripts/custo.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2

A folha por mirante e hora é a sua ferramenta principal. O curinga do `paleta.py` acima pega só as oito fotos de vista fixa (as `-jogo` têm outro enquadramento e as caixas cairiam fora). Com o herói pequeno no quadro, `comparar.py` precisa de `--regiao`, ou a mudança some no quadro inteiro.

Checagens: **C6** é sua por inteiro (matriz, `-zxsky`, `-zxsquall`). Em **C3** e **C4** (de `3-personagens.md`) e em **C5** (de `1-direcao-de-arte.md`) você responde pela luz que chega ao personagem, não pela resposta dele. Em **C7**, só pelo clarão do raio. Em **C8**, pela linha `medir` de cada mirante da matriz. **C9** vale em toda mudança: a mesma bateria antes e depois, e de novo no antigo para o piso de ruído.

**Imagem boa:** três valores legíveis (céu, luz, sombra) em toda hora, menos no crepúsculo sem luz direta, onde bastam céu e silhueta; sombra com cor, parente da cor do céu; a luz que pinta o chão é parente da que pinta o céu; o herói se separa do fundo sem halo, o Kaya e a Anahí; fogo e lampião são os pontos mais quentes do quadro e não estouram; na chuva a cor cai sem sumir e o chão molhado difere do seco; o caminho do herói se lê de noite; na caverna, tocha quente e cristal frio continuam duas zonas; debaixo d'água, o fundo e os peixes se leem contra a água.

**Imagem ruim:** noite de um matiz só; chão frio sob céu quente; sombra dura com o sol já posto; personagem mais claro que tudo à volta; rosto laranja sem forma; chuva como película na lente; faixas no céu ou na névoa; degrau entre dois quadros vizinhos; sombras que terminam numa linha; cabelo escuro sumindo no fundo escuro; água de noite num valor só.

## 7. Critérios de aceite

Os limites de `references/rubrica.md` são provisórios e não foram combinados com o dono: enquanto ele não aprovar um conjunto de capturas, vale **não piorar em relação ao antes** e **resolver o que motivou o pedido**. Para dar por pronto:

1. **C6, rubrica:** em toda foto da matriz, y05 acima do preto puro e y95 abaixo do branco puro fora das fontes de luz; nenhum degrau de luz dentro de cada tomada de `-zxsky` (os cortes entre tomadas não contam); clarão do raio dentro do limite de C7 (no máximo 1 por segundo fora do golpe, pelo gosto do dono). **O caminho se lê em toda hora:** nas fotos de vista fixa de `cor-heroi-no-mundo.txt`, meça com as caixas `caminho=0.05,0.68,0.4,0.9` e `capim=0.66,0.72,0.95,0.92` (comando na seção 6); terra e capim se distinguem a olho, e a distância entre os dois y50 não encolhe em relação ao antes.
2. **Base de 23/12/2026, com os dois heróis** [medido com `paleta.py` em 23/12/2026, nas oito fotos de vista fixa de `Builds/vis/base/cor-kaya/` e de `Builds/vis/base/cor-anahi/`]. Quadro inteiro, em y05 / y50 / y95 e `sat`, igual para os dois dentro de 0,01. Limpo: 6,2 h 0,14 / 0,25 / 0,46 e 0,39; 10 h 0,29 / 0,49 / 0,67 e 0,55; 17,8 h 0,14 / 0,25 / 0,44 e 0,40; 23 h 0,09 / 0,15 / 0,26 e 0,61. Chuva: 6,2 h 0,06 / 0,16 / 0,52 e 0,32; 10 h 0,12 / 0,26 / 0,63 e 0,47; 17,8 h 0,06 / 0,16 / 0,51 e 0,31; 23 h 0,03 / 0,10 / 0,18 e 0,60. Caminho contra capim (y50): 0,42 e 0,55 às 10 h limpo; 0,18 e 0,25 às 6,2 h e às 17,8 h limpo; 0,14 e 0,19 às 23 h limpo; 0,16 e 0,23 na chuva das 10 h; 0,08 e 0,12 na chuva das 6,2 h e das 17,8 h; 0,05 e 0,08 na chuva das 23 h, o estado mais escuro do jogo. **Herói de noite** (23 h; caixas `camisa=0.488,0.445,0.506,0.495` e `chao=0.53,0.62,0.60,0.68`): a camisa mede y50 0,44 no Kaya e 0,41 na Anahí com céu limpo, e 0,32 e 0,29 na chuva, contra 0,18 e 0,08 do chão ao lado e 0,26 e 0,18 do y95 do quadro: nos dois, depois do lampião, a camisa é a coisa mais clara da tela. Na Anahí a caixa pega uma mecha de cabelo (y05 0,08 e 0,03), e o cabelo escuro se funde ao fundo na chuva das 23 h [visto]. A caixa do herói inteiro (`heroi=0.462,0.364,0.538,0.668`) dá y50 0,23, 0,40 e 0,16 no Kaya às 6,2 h, 10 h e 23 h, e 0,20, 0,39 e 0,14 na Anahí. Uma mudança na noite deve **abrir** a faixa sem derrubar o y05; uma mudança na chuva não deve baixar mais o y05 nem a saturação. **Falta base:** a matriz nunca rodou (`diagnostico/base-2026-12-23.md`); caverna e lago só têm fotos do Kaya, de builds anteriores (2.9).
3. **Sem degrau:** "salto de luz" de `estabilidade.py` em `-zxsky`, medido um trecho por vez com `--trecho`, não piora; as colunas `intensity` e `shadow` do CSV andam sem dente; `SkyFlowTests` continua passando. O teste passar vale nota 1 da escala de prova: não substitui a imagem. A passagem de clima fica na lista Suposto enquanto a captura de 5.5 não existir.
4. **C5, C3 e C4 não pioram:** `cor-heroi-no-mundo.txt` nas oito situações, `rosto-volta-da-luz.txt` e `cabelo-contraluz.txt`, com Kaya e com `-zxheroi anahi`, comparados com as checagens dos donos em `references/rubrica.md`. Mudança de luz que melhora o vale e mancha o rosto não é pronta: é uma troca, e quem escolhe é o dono.
5. **Caverna e debaixo d'água** (provisório: não piorar). Mudança em `Apply`, `Atmosphere.cginc`, `ToonLighting.cginc` ou no pós roda `-zxlugares -zxparte lapa` e `-zxlago -zxparte luz` antes e depois, com os dois heróis. Na caverna, a zona de tocha continua quente e a de cristal fria, e a foto mais escura não perde y05 (base 0,11). Debaixo d'água, o fundo, as ruínas e os peixes continuam legíveis nas quatro situações, e de noite a faixa entre y05 e y95 da água aberta não fica mais estreita que a base (0,08 a 0,14).
6. **Custo:** `custo.py --antes ... --depois ... --piso ...` sem aumento além do ruído; luz por pixel nova, cascata ou passe de tela só com `8-desempenho.md`.
7. **Hora, clima e herói ditos ao dono:** o relatório diz em que hora e lugar olhar no executável, e com qual herói. O jogo começa às 9 h e cada hora de jogo dura 1 min real: o sol se põe 9 min depois de abrir e a lua assume no décimo.

## 8. Armadilhas

- **`Set` é instantâneo.** Tudo o que a bancada fotografa é estado parado. Nenhuma captura mostra a passagem de clima nem a de luz em tempo de jogo (5.5).
- **`tempo` só vale na próxima `foto`, e a chuva começa ali.** A foto sai 24 quadros (0,4 s de jogo) depois: céu, névoa e molhado já mudaram, mas só um terço das gotas nasceu e nenhuma desceu mais de 10 m [conta]. Para ver chuva, ponha uma `foto` de descarte na mesma hora, `espera 2`, e então as fotos de verdade. Os roteiros prontos não fazem isso: em `Builds/vis/base/cor-kaya/` e em `cor-anahi/`, a foto `-cor-chuva-0612` (a primeira depois de `tempo Rain`) tem poucas gotas, e a `-cor-chuva-1000`, a seguinte, tem riscos no quadro inteiro [visto]. Na matriz a primeira é `entrada-chuva-0612` [suspeita: mesma causa, nunca fotografada]. E **`jogo` não aplica hora nem clima**: herda o que a última `foto` deixou e sai uns 2 min de jogo depois.
- **`Storm` tem raio sorteado, e o primeiro cai logo** (2.10). Uma foto pode pegar o clarão e outra não, e a primeira `foto` depois de `tempo Storm` pode pegar o fim de um raio [suspeita]; para antes e depois, prefira `Rain`. No `-zxsky` inteiro, os quadros 516 a 527 podem ter um clarão sorteado; com `-zxsample` o jogo ainda não chegou aos 16 s e não tem [conta; no executável é suspeita].
- **Capturas de noite de bicho não fixam o clima.** `-zxgoblin`, `-zxbugio`, `-zxcamp`, `-zxmapinguari`, `-zxslime` e `-zxflamirubu` só chamam `Clock.SetHour` [leitura]; o clima segue o sorteio (45% de chance de não ser céu limpo) e entra pela rampa de 12 s. Duas execuções podem diferir sem nenhuma mudança no jogo. `-zxandira` já usa `Set(hora, Clear)`. O defeito é o item 7 de `diagnostico/6-luz-e-clima.md`.
- **`-zxshot` puro** fotografa às 9 h e pouco, com céu limpo. Quem deixa o jogo aberto só tem céu limpo garantido até as 12 h de jogo (3 min reais); daí em diante o clima é sorteado.
- **Luz presa à lente.** `-zxrosto`, `-zxcabelo`, `-zxkaya`, `-zxcorpo` e `-zxmaos` giram o sol e `_ZxSunDir` com a câmera, e boa parte desenha fora da tela, com outro pós [leitura]: servem para forma, nunca para luz do mundo, contraluz ou cor contra o ambiente. O aviso completo fica em `references/bancada.md`, seção 3.
- **`-zxink` não roda com Kaya nem Anahí** [medido em 23/12/2026: saída 1, nenhuma imagem, e no log a linha "Ink capture requires the valley hero, its camera and the probe shader."; `Builds/vis/base-3/tinta/tinta.log`]. O aviso completo fica em `references/bancada.md`, seção 5. Para luz e sombra no rosto, use os roteiros (5.9).
- **`_ZxSunDir` não é a lâmpada.** Abaixo de 9° os dois divergem; de noite `_ZxSunDir` aponta para baixo e a lua é o oposto. E **o `rumo` do roteiro é o giro do motor** (0 norte, 90 leste, horário), não o H das cds (anti-horário).
- **Mexer em `RenderSettings` ou na névoa do Unity não faz nada**: os shaders não leem, e `Apply` reescreve o ambiente todo quadro.
- **O perfil de pós é gerado por código.** `PostProcessSetup.LoadOrCreateProfile` apaga e recria o `.asset` sempre que uma cena é reconstruída (`WindowsBuild.Build`, menus "Recriar cena"), e `BuildFromSavedScenes` usa o `.asset` como está. Mudou o pós? Mude o código **e** o `.asset`, e confira na captura que a vinheta continua lá.
- **Só o Ultra roda.** `SunShafts` exige nível 2 ou mais e `NookShade` nível 1 ou mais; em outro nível eles somem.
- **`-zxsky` anda de 2 a 4 min de jogo por quadro, e não é uma tomada só.** Um salto pequeno ali é ainda menor no jogo; um salto grande dura de 2 a 4 s reais. A câmera troca de lugar nos quadros 096, 192, 288, 384 e 480, e o clima entra de uma vez em 492, 504 e 516: rode `estabilidade.py` com `--trecho`, um bloco por vez, ou o "salto de luz" mede o corte e não a luz. Dentro dos cinco primeiros trechos a câmera gira ou anda, e o número inclui esse movimento; por isso a sequência também não serve ao `cintilacao.py`.
- **A caixa do herói não é a mesma para os dois.** Com a Anahí a caixa `heroi` do roteiro de cor pega mais cabelo escuro: y50 menor e `sat` maior que no Kaya com a mesma luz (7.2), e o `d_matiz_sombra` dela mede o cabelo, não a sombra da roupa. Compare cada herói com ele mesmo, antes e depois.
- **Medir a constante não é medir a imagem.** O que sai de `Apply` passa por tinta, limiar, névoa, bloom e grade em Gamma.

## 9. Quando passar a bola

| Sinal | Para quem |
|---|---|
| A luz chega certa (direção, cor, força) e a pele ou o cabelo respondem mal: ilhas de sombra, linha serrilhada, cabelo chapado | `3-personagens.md` |
| É preciso mudar `LightingToon`, `ToonFinal`, `ZxAmbientFor` ou outro modelo de luz, e não só uma constante; o molhado por matéria (R11) | `2-shaders.md` |
| A dúvida é de qual família de cor a sombra deve ser, ou se herói e mundo devem ter a mesma tinta (C5) | `1-direcao-de-arte.md` e o dono |
| O defeito aparece numa hora só e num material só (folha, capim, água, pedra); capim sem luz de fogueira; a superfície da água vista de fora | `5-ambiente.md` |
| O bicho está certo de dia e errado de noite só porque a captura dele sorteia o clima, ou a tinta de tier briga com a hora | `4-criaturas.md` |
| Faísca, fumaça, fogo, respingo ou o desenho do raio; clarão de golpe | `7-efeitos.md` |
| Cintilação de sombra, custo de cascata, de luz por pixel ou de passe de tela; medir em outra placa; DLSS, FSR, TAA e escala de resolução | `8-desempenho.md` |
| Falta uma ordem de captura (rajada, troca lenta de clima ou de hora, sol por ângulo) | o dono; rajada e sol por ângulo já estão na lista de `references/bancada.md`, seção 11, e a troca lenta de clima e de hora ainda não |
