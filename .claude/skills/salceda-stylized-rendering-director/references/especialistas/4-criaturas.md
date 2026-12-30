# Especialista 4: Artista de criaturas

Decide como monstros e animais são pintados, contornados, tingidos por tier, acesos e desfeitos, e se eles se leem como parte do mesmo quadro que os heróis e o vale. Não decide regra de luta, números de combate nem onde cada bicho mora. É a fonte, na skill, da tabela de tier (seção 2.1).

Caminhos: `SH/` = `Zeldexile/Assets/Zeldexile/Resources/Shaders/`; `SC/` = `Zeldexile/Assets/Zeldexile/Scripts/`; `RS/` = `Zeldexile/Assets/Zeldexile/Resources/`. `Tools/`, `Docs/` e `Builds/` partem da raiz do repositório.

Marcas: **[leitura]** li no código ou em documento; **[conta]** calculei de números lidos; **[suspeita]** hipótese sem prova no executável; **[visto]** abri a imagem (o arquivo e a data vão citados); **[medido]** um programa ou o jogo deu o número. Tudo vale para 23/12/2026: procure pelo símbolo, não pela linha. A foto das deficiências está em `diagnostico/4-criaturas.md`.

**Sumário:** 1 Missão e limites · 2 O que o jogo tem hoje · 3 Regras da casa · 4 Sintoma → causa · 5 Técnicas e receitas · 6 Como capturar e o que olhar · 7 Critérios de aceite · 8 Armadilhas · 9 Quando passar a bola

## 1. Missão e limites

É seu: o corpo pintado (Goblin do Mato, Bugio Ruivo, Flamirubu, Mapinguari), o gel (Geleca do Aguapé), os bandos instanciados (Andirá-lume, bichos do lago) e a vida ambiente (aves, borboletas, vaga-lumes, andorinhões). Em cada um: máscara no alfa, tinta de tier, traço por parte e por distância, pelo, pena e escama, brilho de olhos e veios, pó da morte, estados (ferido, geada, fogo) e LOD.

A quem você entrega (arquivos em `references/especialistas/`):

- `2-shaders.md`: tudo que toca um include comum (`SH/Atmosphere.cginc`) ou mais de uma família de shader, a conta única do traço (seção 2.4 e receita R4 de lá) e a reescrita para URP. Você diz o que o shader do bicho precisa fazer; a engenharia partilhada é dele.
- `3-personagens.md`: a tabela 2.3 (herói × criatura). Shader de herói não é seu: proponha o valor e deixe ele aplicar.
- `6-luz-e-clima.md`: pedidos de leitura dos globais `_Zx*`, a luz de noite dos personagens e os valores do pós (bloom). Não crie global novo por conta própria: todos os shaders do mundo os leem, e um nome novo vira dívida para todos.
- `7-efeitos.md`: o feixe do raio (`SH/Prism.shader`), poeira de partículas (`LooseProps.Dust`), tinta de impacto, faísca de contato e o orçamento de clarões por golpe (seção 5.9 de lá).
- `8-desempenho.md`: custo do quadro, memória de textura, a tabela de distâncias de troca de nível (seção 2.3 de lá), bandeira nova de medida.
- `1-direcao-de-arte.md`: a cor-alvo de cada tier e o parecer de "mesma mão". `5-ambiente.md`: água e capim onde o bicho encosta.

Só o dono decide: a cor de cada tier por bicho; repintar os bichos de textura gerada no guache do goblin; linha visível a 50 m ou silhueta só por valor; efeito novo na morte; contorno em aves, peixes e insetos. O Mapinguari já tem regra dele (seção 3): nada o anuncia. As escolhas de Andirá e Flamirubu ainda sem comentário dele estão na memória do dono (`andira-morcegos-em-bando.md`, `flamirubu.md`): trate-as como provisórias.

## 2. O que o jogo tem hoje

### 2.1 Quem usa o quê [leitura]

| Bicho | Shader | Quem monta | Fonte da arte | Traço | Tier |
|---|---|---|---|---|---|
| Goblin do Mato | `Zeldexile/Goblin` | `SC/Runtime/Characters/GoblinActor.cs` (`Setup`, `Dye`) | pintado por código: `Tools/Goblin/gob_tinta.py` (formas recortadas), `gob_riscos.py` (cada traço interno, desenhado), `gob_modelo.py`; 4096² | casca, peso por parte | `_SkinTint` |
| Bugio Ruivo | idem | `BugioActor.cs` | textura gerada + máscara por limiar de cor (`Tools/Bugio/bug_rig.py`); 2048² | casca, peso único | `_SkinTint`, cores do goblin |
| Flamirubu | idem | `FlamirubuActor.cs` | textura gerada (`Tools/Flamirubu/fla_rig.py`); 2048² | casca, peso único | `_SkinTint`, cores próprias |
| Mapinguari | idem, dois materiais (corpo, pedra) | `MapinguariActor.cs` | `Tools/Mapinguari/map_rig.py`; 4096² e 1024² | casca, peso único | não tem |
| Geleca do Aguapé | `Zeldexile/Slime` + `Zeldexile/SlimeCore` | `GelecaActor.cs` (malha `Blob`, raio 0,42 m) | código | casca por estêncil | `_Color`, `_Deep`, `_Opacity`, tamanho |
| Andirá-lume | `Zeldexile/Andira`, instanciado | `SC/Runtime/Characters/AndiraMesh.cs`, `SC/Runtime/Combat/AndiraSwarm.cs` (`Draw`, `Batch`) | `Tools/Andira/andira.py` → `RS/World/Andira/andira.bytes` | casca, sem piso | não |
| Bichos do lago | `Zeldexile/Fish`, instanciado | `SC/Runtime/World/Underwater/LakeLife.cs` | `Tools/Peixes/peixes.py`, 1024×512 | não | não |
| Aves do vale | `Zeldexile/Toon` (o do mundo), material "Plumagem" | `SC/Runtime/World/Region/ValleyBirds.cs` | cor de vértice | não | não |
| Borboletas, vaga-lumes | `Zeldexile/Butterfly`, `Zeldexile/Firefly` | `SC/Runtime/World/Region/MeadowSwarms.cs` | procedural no pixel | não | não |
| Andorinhões | `Zeldexile/Toon`, uma cor só por material (`Palette.Solid`) | `SC/Runtime/Gameplay/ValleySwifts.cs` | código | não | não |

Onde moram (U, V do vale, os mesmos números do `-zxponto`): `SC/Domain/GoblinCampSites.cs`, `BugioSites.cs`, `GelecaSites.cs`, `FlamirubuSites.cs`, `AndiraSites.cs`. O `acampamento_do_bosque` (U 170, V 335) tem um goblin azul de nascença, a 3,2 m do fogo; os outros tiers só aparecem quando o mundo endurece (`WorldLevel.Promote` em `SC/Domain/Enemies.cs`) ou numa captura que os cria. O tier "vermelho" (`EnemyTier.Red`) é a cor natural da espécie. O goblin tem 1,3 m (`controller.height` em `GoblinCamp.Spawn`).

**Cores de tier hoje: esta tabela é a fonte na skill** (`Dye` de cada ator; rgb e, depois, o quanto da tinta entra; conferida no código em 23/12/2026). `1-direcao-de-arte.md` (seção 2.6) guarda a cor-alvo e aponta para cá.

| Tier | Goblin e Bugio (`_SkinTint`) | Flamirubu (`_SkinTint`) | Geleca (`_Color` / `_Deep` / `_Opacity`) | Barra de vida (`Palette.ForTier`) |
|---|---|---|---|---|
| Base | `(1, 1, 1)`, 0 | `(1, 1, 1)`, 0 | `(0.42, 0.93, 0.80)` / `(0.05, 0.44, 0.56)` / 0,46 | `(0.78, 0.26, 0.20)` |
| Azul | `(0.24, 0.50, 0.66)`, 0,80 | `(0.20, 0.55, 0.74)`, 0,92 | `(0.45, 0.76, 0.99)` / `(0.08, 0.25, 0.68)` / 0,50 | `(0.25, 0.45, 0.85)` |
| Negro | `(0.27, 0.22, 0.31)`, 0,88 | `(0.21, 0.25, 0.30)`, 0,96 | `(0.34, 0.54, 0.62)` / `(0.04, 0.11, 0.19)` / 0,64 | `(0.16, 0.14, 0.18)` |
| Prata | `(0.74, 0.80, 0.90)`, 0,86 | `(0.67, 0.96, 0.93)`, 0,97 | `(0.88, 0.97, 0.97)` / `(0.44, 0.64, 0.72)` / 0,50 | `(0.78, 0.80, 0.86)` |

O arqueiro goblin é `(0.80, 0.79, 0.76)`, 0,94 em qualquer tier. A geleca também cresce 16 % por tier (`EnemyBrain`). São duas paletas de tier na tela ao mesmo tempo: a do corpo (`Dye`) e a da barra de vida, que `SC/Runtime/UI/GameHud.cs` pinta com `Palette.ForTier` (`SC/Runtime/World/Palette.cs`) em todo inimigo comum; o tier base tem barra vermelha sobre um bicho que não é vermelho. O Mapinguari não tem `Dye` nem barra de tier.

### 2.2 O corpo pintado, `SH/Goblin.shader` [leitura]

- **Passes.** `OUTLINE` (`Cull Front`) e um surface shader `#pragma surface Surf Creature fullforwardshadows addshadow noambient nofog nometa finalcolor:Final`. É opaco: o alfa do albedo é máscara, não transparência; só o pó recorta.
- **Máscara no alfa.** `skin = 1 - smoothstep(0.12, 0.24, abs(a - 0.5))`; `glow = smoothstep(0.72, 0.90, a)`. 1 brilha sozinho (olhos, veios), 0,5 é "pele" (recebe tier, costura quente e brilho molhado), 0 é o resto. A convenção está no cabeçalho de `gob_tinta.py`; os veios do goblin são gravados com 0,80, que dá uns 40 % do brilho [conta].
- **Luz (`LightingCreature`).** Faixa `smoothstep(_BandOffset ± _BandSoftness, N·L)`; a sombra projetada entra por `smoothstep(0.4, 0.6, atten)` e a de nuvem por `o.Gloss = ZxCloudShadow`. Lado escuro `Albedo * _ShadowTint * ZxAmbientFor(N)`; lado claro `Albedo * _LightColor0 * (0.90 + 0.15 * N·L)`. Costura quente só na pele, e ela perde 80 % com o tier cheio. Rim `smoothstep(0.66, 0.82)`. À noite soma luz de céu própria, `night * sky * ((0.088 + 0.114 * para cima) * Albedo + borda)`, que o cenário (`LightingToon`) não tem: quem decide esse termo é `6-luz-e-clima.md` (seção 5.6).
- **Tinta de tier (`Surf`).** `tone = luma * 1.84` (acima de 1 sobe só 45 %); `hue = albedo / luma / (1.04, 1.087, 0.433)`, limitado e misturado a 1; `albedo = lerp(albedo, _SkinTint.rgb * tone * hue, skin * _SkinTint.a)`. As duas constantes são a pele lisa do goblin, `(0.565, 0.590, 0.235)` em `gob_tinta.py` (função `pele`): luma 0,5435 e 1/0,5435 = 1,84 [conta].
- **Estados.** `_Hurt` soma `(1, 0.86, 0.70) * 0.65` de emissão no corpo todo; o ator o grava como o quadrado de um valor que cai de 1 a 0 em 0,16 s (×0,7 no Mapinguari), então o pico dura uns 3 quadros a 60 por segundo [conta]. `_Frost` pinta de gelo e apaga os olhos; `_Burn` soma ruído laranja que sobe (os dois seguem `Health.IsFrozen` e `IsBurning`; o Mapinguari não grava `_Frost`); molhado escurece até ×0,70 fora de cômodo. `ZxEnter(worldPos)` troca o ambiente pelo do cômodo ou da caverna.
- **Brilho próprio.** `Emission = paint.rgb * glow * _Glow * (0.35 + 1.25 * night)`, com `night = 1 - _ZxSunDir.w`: "a hint by day, a lantern at night". `_Glow` é 0,55; o Mapinguari o anima (0,7 parado; 2,6 concentrando; 3,2 no raio; 0,15 atordoado) em `MapinguariActor.Update`.
- **Bloom que esse brilho encontra** (fonte: `6-luz-e-clima.md`, seções 2.11 e 5.8). Intensidade 1,3, limiar 0,95, joelho suave 0,6, teto 2,8 (`SC/Editor/PostProcessSetup.cs`). O pacote converte limiar e teto de gama para linear (`Bloom.cs` do `com.unity.postprocessing`: `Mathf.GammaToLinearSpace`) e o filtro os compara com o quadro ainda codificado, porque o projeto é Gamma e o `Prefilter` de `Bloom.shader` não converte nada [leitura]. Na prática o limiar vale ≈ 0,89 sobre o canal mais claro e o joelho faz o brilho entrar aos poucos desde ≈ 0,36: uns 5 % da cor em 0,6, 15 % em 0,89, 32 % em 1,3 [conta]. Não há degrau em 0,95: tudo que é claro alimenta um pouco o bloom. O teto 2,8 vira perto de 9,6 e quase nunca corta [conta com expoente 2,2; a curva exata do Unity acima de 1 é suspeita]. O efeito na imagem nunca foi medido.
- **Pó.** `ZxDust(uv)`: ruído em espaço UV (`uv*46` e `uv*131`) menos `_Dissolve * 1.06`; recorta corpo, traço e sombra; a borda vai de ferrugem `(0.95, 0.28, 0.10)` a prata `(0.86, 0.92, 1.0)`. Tempos: 2,6 s caído + 1,1 s de pó (goblin, bugio, flamirubu); 5,5 s + 2,2 s (Mapinguari, que ainda solta `LooseProps.Dust` na queda).
- **Traço.** Casca recuada 3,5 mm no raio do olho e empurrada pela normal do vértice (`v.normal`), em pixels: `px = clamp(largura natural, _OutlineMinPx * saturate(px*2.4 - 0.12), _OutlineMaxPx * altura/1080)`, depois `px *= v.color.r * lerp(1.22, 0.70, normal para cima)`. `_OutlineWidth` 0,0078 m, piso 1,0 px (cheio enquanto a largura natural passa de 0,47 px; zero em 0,05 px), teto 4,2 px. Cor: `lerp(_OutlineColor, albedo² * 0.30 * ZxAmbient(), 0.45)`, com o albedo do mip 3 e **sem** tier, geada, fogo ou ferido.
- **Peso por parte.** É o vermelho do vértice. Só o goblin o grava (`gob_modelo.py`, atributo `traco`: "a silhueta grande pesa, o miúdo fica fino, olhos e língua não têm linha") e o exporta (`gob_anima.py`, `colors_type='LINEAR'`). Bugio, Mapinguari e Flamirubu exportam com `colors_type='NONE'`; o canal ausente chega como 1, porque há traço neles [visto em `Builds/zb/bugio/bugio-tiers.png`, 19/12, e `Builds/Windows/flamirubu/mod-tiers.png`, 23/12].

### 2.3 Herói × criatura: mesma promessa, valores diferentes [leitura]

O cabeçalho de `Goblin.shader` promete "the hero's two-tone band, rim and screen-space line", mas é cópia: o único include comum é `Atmosphere.cginc`. Os valores do herói abaixo são os que o jogo usa de fato (`KayaBody.cs` e `HeroMaterials.cs` trocam os padrões de `SH/ToonOutlineTextured.shader`).

| Item | Herói | Criatura |
|---|---|---|
| `_BandOffset` / `_BandSoftness` | +0,10 / 0,025 desde 29/12/2026, era 0,06 ("the band ends before the light grazes: past that the shadow map decides, and its texels show as teeth") | −0,06 / 0,075 |
| Degrau da sombra projetada | adaptativo (`unsure`, de 0,38 a 0,10 conforme N·L) | fixo, 0,4 a 0,6 |
| `_ShadowTint` | `(0.75, 0.69, 0.66)` no pano; `(0.75, 0.63, 0.61)` na pele, com luz quente de dia (`_ShadeWarm`) | `(0.66, 0.60, 0.72)` |
| `_RimStrength` | 0,16; 0,06 em pele e cabelo | 0,20 |
| Lado claro; brilho | `0.92 + 0.13*N·L`; `smoothstep(0.935, 0.98)` | `0.90 + 0.15*N·L`; `smoothstep(0.955, 0.985)` |
| Chuva | borda fria (`damp`); molha também debaixo de teto | só escurece, e só fora de cômodo |
| Sombra de contato no chão | o chão escurece sob os pés: `ZxContactShade` em `Atmosphere.cginc`, chamada por terreno, capim e trilha com `_ZxPlayerPos` | não tem |
| Sombra projetada | passe próprio com `_ShadowPull` | `addshadow` |
| Traço (fonte da conta: `2-shaders.md`, seção 2.4) | desde 29/12/2026, 0,0052 m na distância de jogo, sem piso nem teto, afinando mais devagar que a figura (`HeroLine.cginc`); cor chapada `_OutlineColor` | 0,0078 m; piso que some; teto 4,2 px × altura/1080; 45 % de cor do corpo |

O traço do herói na tabela é o do ramo sem `ZX_HERO`, o de Kaya e Anahí. O ramo `ZX_HERO` (largura pela curva `_InkGrowth`, casca empurrada pela normal soldada que `SC/Runtime/Characters/HeroInk.cs` grava na tangente) só liga no modelo antigo `heroi_meshy` (`SkinnedHero.cs`); a captura dele, `-zxink`, sai com código 1 com Kaya e com Anahí [medido em 23/12/2026, `Builds/vis/base-3/tinta/tinta.log`]. Não achei motivo registrado para nenhuma dessas diferenças, nem nos comentários dos dois shaders nem em `Docs/`.

### 2.4 Largura do traço por distância [conta]

A conta de cada família é de `2-shaders.md` (seção 2.4). O jogo tem nove passes de casco (`Cull Front`) e oito contas de largura (nove desde 29/12/2026, com a lei própria dos heróis) [leitura: os nove passes conferidos em `SH/` em 23/12/2026]; aqui ficam as quatro que entram num quadro com bicho. As outras quatro são o morador (`SH/Villager.shader`: sem piso, some por `saturate(px * 1.7 - 0.25)`, zero além de 33 m a 1080p [conta]), o ramo `ZX_HERO` do herói antigo, e as duas em metros de mundo (`ToonOutline`, `FoliageOutline`).

Câmera do jogo a 60° (`field of view: 60` em `Zeldexile/Assets/Zeldexile/Scenes/ValeInicial.unity`; `ThirdPersonCamera.cs` abre até 4° na corrida e fecha até 9° ao mirar) [leitura] e 1080p, antes do peso por parte e do fator em cima/embaixo (de ×0,70 a ×1,22):

| Distância | Corpo pintado | Herói | Geleca | Andirá |
|---|---|---|---|---|
| 2 m | 3,6 px | 1,6 | 4,5 (teto) | 1,6 |
| 5 m | 1,5 | 0,95 | 2,1 | 0,65 |
| 7 a 15 m | 1,0 (piso cheio) | 0,77 a 0,49 | 1,4 (piso) | 0,45 a 0,2 |
| 20 m | 0,76 | 0,41 | 1,4 | 0,16 |
| 30 m | 0,46 | 0,32 | 1,4 | 0,11 |
| 50 m | 0,23 | 0,24 | 1,4 | 0,07 |

Na janela padrão das capturas (1600×900, `references/bancada.md`) toda largura natural cai para 0,83 do valor, e com ela o traço do herói, o teto do corpo pintado e o do Andirá; os pisos (1,0 px da criatura, 1,4 da geleca) e o teto da geleca são pixels crus e não mudam. Por isso a 900p o piso cheio da criatura acaba aos 13 m, não aos 15,6, e a escada da seção 6 deve dar, no corpo pintado, 1,2 px a 5 m, 0,85 a 15 m, 0,37 a 30 m e 0,17 a 50 m [conta].

**O que a conta prevê a 50 m, e que nunca foi medido.** Cada metro de bicho vale 18,7 px de altura a 1080p e 15,6 px a 900p: um goblin de 1,3 m tem uns 24 px (20 px a 900p) e leva 0,23 px de linha (0,17 px a 900p); a geleca tem uns 16 px de largura com 1,4 px de tinta de cada lado; o herói ao lado tem 33 px com 0,24 px de linha (desde 29/12/2026); o morador não tem linha nenhuma. São três resultados diferentes no mesmo quadro. Nenhuma captura da base mostra bicho além de 17 m, e essa com lente de 46° (seção 6): a regra "silhueta legível a 50 m" não tem prova, nem a favor nem contra. O que existe é perto [medido com `contorno.py` em `Builds/Windows/raridade/camp-vista-1.png`, de 22/12, 1600×900, goblins a uns 14 m com lente de 46°, o mesmo que uns 10 m na lente do jogo; caixas 590,440,700,565 e 880,430,960,545]: mediana de 1 px nos dois, p90 de 3 e 2 px, traço em 8,4 % e 7,6 % da caixa, linha contínua na ampliação [visto].

### 2.5 Gel, bandos e vida ambiente [leitura]

- **Geleca** (`SH/Slime.shader`): fila `Transparent`; parede de trás, parede da frente que grava estêncil 5, casca de tinta onde o estêncil difere, limpeza do estêncil, sombra. Luz `ZxAmbientFor(n) * 0.62 + _LightColor0 * (0.28 + 0.52 * band)`. Não chama `ZxEnter`, não lê nuvem, molhado nem mapa de sombra. O núcleo (`SlimeCore`, fila `Geometry+10`) é desenhado antes para o gel tingi-lo. Morre achatando 0,30 s e sumindo em 0,85 s (`_Fade`), sem pó.
- **Andirá-lume** (`SH/Andira.shader`): asa batida no vértice (`Beat`), rim que "keeps the swarm readable against a black wood", brilho por `dark = saturate(1 - _ZxSunDir.w * open)` com `open = 1 - zxRoom` (acende no escuro local, não só de noite), pó azul em espaço local (`Dust`). Projeta sombra, não recebe. Malha de perto até 15 m, de longe além (`AndiraSwarm.Draw`). `_Fate.y` acende os olhos antes do mergulho: é o aviso do golpe.
- **Como os bandos são desenhados.** Andirás e bichos do lago saem por `Graphics.DrawMeshInstanced` (`AndiraSwarm.Batch`, `AndiraCapture.cs`, `LakeLife.cs`), que leva no máximo 1023 instâncias por chamada (limite do Unity). Esse limite vale só para os bandos: a natureza usa `Graphics.RenderMeshInstanced` em fatias de 500, e o capim manda a célula inteira numa chamada da mesma função, sem fatiar (fonte: `8-desempenho.md`, seção 2.3). Hoje sobra muito: cada bando tem de 10 a 14 morcegos (`SC/Domain/AndiraSites.cs`) e o lago envia em lotes de 256 (`Most` em `LakeLife.cs`).
- **Bichos do lago** (`SH/Fish.shader`): nado no vértice por `_Motion`; escama é desenho na textura (`escamas()` em `peixes.py`) mais um lampejo `pow(N·H, 22)`; sem traço, sem `ZxEnter`, sem mapa de sombra.
- **Aves**: cor de vértice no Toon do mundo, `_Specular` 0; só garça e canário projetam sombra. **Borboletas**: asa por `clip`, somem entre 44 e 66 m. **Vaga-lumes**: aditivos, tamanho mínimo `max(0.34, range * 0.0105)` para que os distantes "stay calm instead of twinkling", somem de 58 a 92 m.

### 2.6 LOD, batida e memória [leitura]

- `LODGroup` de dois níveis: 0,45 / 0,006 da altura da tela (goblin, desde 25/12/2026: a malha de 57 mil triângulos ficava ligada até uns 60 m; agora troca perto de 16 m, com ele a uns 70 pixels, e no prado a 18 m o quadro caiu de 5,8 para 5,3 ms), 0,11 / 0,006 (bugio, flamirubu), 0,14 / 0,004 (Mapinguari), três na geleca (0,016 / 0,008 / 0,003). Não existe `fadeMode` em nenhum arquivo do projeto: a troca é seca.
- O nível Ultra tem `lodBias: 2` (`Zeldexile/ProjectSettings/QualitySettings.asset`) e as caixas dos renderers levam folga (`box.Expand(...)` antes de `RecalculateBounds` em cada `Setup`). Distância da troca ≈ `tamanho do LODGroup × 15,7` a 60° para o limiar 0,11 (× 12,4 para o 0,14 do Mapinguari): cerca de 24 a 47 m para caixas de 1,5 a 3 m [conta] (fonte: `8-desempenho.md`, seção 2.3). O tamanho real da caixa de cada bicho não foi lido: meça, não suponha.
- A natureza instanciada, ao contrário, funde a troca com um pontilhado preso à tela (fonte: `5-ambiente.md`, seção 2.4). Dois fatos de 23/12/2026 antes de copiar a ideia. Esse pontilhado já aparece como xadrez parado, de 1 pixel, em pelo menos quatro copas do pomar na primeira vista do jogo [visto na ampliação de `Builds/Windows/shot-vale.png`, x 1040 a 1180, y 280 a 340; medido com `xadrez.py` na caixa 0,230,1600,340: 0,35 % da faixa, máximo de 27 % numa janela]. E a bandeira `-zxseco` não desliga só a faixa de troca: desliga também a cobertura por alfa das folhas (`_ZxCoverage` vai a 0) e, no `-zxestavel`, força MSAA 2x [leitura: `Abrupt`, `Change` e `Draw` em `SC/Runtime/World/Region/InstancedNature.cs`; `SC/Runtime/Gameplay/StabilityBench.cs`]. O bicho não lê `-zxseco`, mas com MSAA 2x a borda do traço dele muda: não compare traço entre uma rodada com a bandeira e outra sem.
- A malha de longe é a de perto decimada em `Tools/`: sobra 0,28 dos triângulos no goblin, 0,22 no bugio e 0,20 no Mapinguari; no Flamirubu a de longe tem 0,14 da fonte e a de perto 0,62.
- Bicho calmo com câmera e alvo a mais de 50 m anima a 15 Hz; a mais de 110 m, a 5 Hz, e a arma do goblin é desligada (`EnemyBrain.Beat`, `Pace`, `IsRemote`).
- Desde 25/12/2026 `goblin_cor.png` usa compressão alta (BC7 no Windows, mesmo tamanho) com anisotropia 4 e mips Kaiser, para a linha pintada não borrar, e o ator do goblin grava `_BandSoftness` 0,035 (os outros seguem em 0,075). O resto deste item vale para o `mapinguari_cor.png`. `goblin_cor.png` e `mapinguari_cor.png` são 4096² RGBA com mipmaps, filtro bilinear e compressão automática (`.meta`): cerca de 21 MiB cada na placa se o formato for BC3 [conta; o formato é suspeita]. O `.meta` diz anisotropia 1, mas o Ultra força o filtro anisotrópico (`anisotropicTextures: 2`): o nível que vale no jogo é suspeita.

## 3. Regras da casa

| Regra | Fonte | Por quê |
|---|---|---|
| Silhueta legível a 50 m; "identificável em sombra pura" | `Docs/GDD.md` (direção de arte), `Docs/Biblia-de-Design.md` | o jogador decide de longe se enfrenta ou contorna |
| Tier se lê pela cor: vermelho (a cor natural da espécie) → azul → negro → prateado | `Docs/GDD.md`, `Docs/Lore.md` | é o "código de cor funcional": a cor avisa o perigo antes da barra de vida |
| No Flamirubu o tier muda só as penas rosas; pernas e pés seguem rosados | `fla_rig.py` (comentário da máscara) | a espécie continua reconhecível em qualquer tier |
| Arqueiro goblin é branco em qualquer tier | `GoblinActor.Dye(tier, archer)` | "must be told apart from afar" |
| O Mapinguari não tem tier, e nada no jogo pode anunciá-lo | `SC/Runtime/Gameplay/MapinguariLair.cs`; memória `mapinguari-chefe-secreto.md` | é segredo, "para quem descobrir". Fotografar pode (`-zxmapinguari`). Marcador, placa, nome em texto e também um brilho que se veja do vale como farol, não |
| Tinta de tier preserva o desenho | comentário em `Surf` | sem isso o tier vira balde de tinta |
| Traço é caneta, não arame; o piso some com o tamanho | comentários do passe `OUTLINE` | piso fixo ao longe "would paint the whole body black" |
| Olhos e veios: "a hint by day, a lantern at night" | `Surf` | de dia não compete com o sol; de noite é a leitura do bicho |
| Nada pisca; LOD nunca troca à vista; efeito começa discreto; conferir em movimento | memória `gosto-visual-do-dono.md`; `Prism.shader`, `Firefly.shader` | o dono joga o executável e rejeita o que parece artificial |
| Andirá é pequeno e em enxame, só no escuro; Flamirubu só de dia e nunca sozinho | memórias `andira-morcegos-em-bando.md`, `flamirubu.md` | pedidos do dono |
| Partícula sem luz segue o sol | `SC/Runtime/World/Region/LooseProps.cs` (`Puff`) | "so they do not glow at night" |
| Variante instanciada só entra no build pelo material salvo | `AndiraMesh.Load` | o build corta a variante que nenhum material salvo usa |
| Referência externa é de técnica, nunca alvo de aparência | regra da skill | o jogo tem visual próprio; não nomeie jogo comercial como meta |

## 4. Sintoma → causa provável → onde olhar → como confirmar

| O que se vê na captura | Causa provável | Onde olhar | Como confirmar |
|---|---|---|---|
| Tier que não parece a cor do nome (azul cinzento, prata rosada) | tinta calibrada para a pele do goblin; `_SkinTint.a` deixa passar a base | `Surf` (linhas de `tone` e `hue`); `Dye` de cada ator | `<nome>-tiers` das famílias numa folha; `paleta.py` por bicho |
| Barra de vida de uma cor e corpo de outra | duas paletas de tier (seção 2.1) | `Palette.ForTier`; `Dye` | uma luta com tier azul (o goblin do bosque) e a HUD ligada |
| Fio colorido em volta de olho ou veio, só nos tiers | filtro bilinear e mips: entre 1 e 0 a máscara passa por 0,5 | `skin`/`glow` em `Surf`; `.meta` da textura | close de um tier não base; some com filtro de ponto num teste |
| Bicho distante sem linha, ou linha faiscando | largura natural abaixo de 1 px e piso que some | passe `OUTLINE`, variável `px` | escada de distâncias (seção 6); `contorno.py` e a borda ampliada |
| Linha aberta ou em degrau numa quina viva (espada e escudo de pedra, bico, garra) | a casca sai pela normal do vértice, que se parte na aresta dura | `vert` do `OUTLINE`; `auto_smooth_angle` em `map_rig.py` (32°) e `fla_rig.py` (70°) | ampliar a quina em `modelo-1..4` de `-zxmapinguari` (9 a 13 m) e nos `retrato` das outras famílias |
| Bicho distante virou mancha escura | piso fixo grande para o tamanho (geleca: 1,4 px) | passe de tinta de `Slime.shader` | escada de distâncias na margem |
| Dentes ou serrilha na passagem de luz para sombra do corpo | faixa em −0,06 deixa o mapa de sombra decidir no rasante; degrau fixo | `LightingCreature` | retrato com sol baixo de lado, herói ao lado |
| Bicho com sombra de outra cor ou outro peso que a do herói | `_ShadowTint`, faixa e rim diferentes | tabela 2.3 | herói e bicho na mesma foto; `paleta.py` com as duas regiões |
| Bicho mais claro que o capim em volta, de noite | luz de céu noturna que só os personagens têm | `night` em `LightingCreature`; `6-luz-e-clima.md` (seção 5.6) | `noite` de `-zxgoblin` e de `-zxbugio`; `paleta.py` com bicho e chão |
| Pelo ou pena com luz "de estúdio" que não gira com o sol | sombreado assado na textura gerada | `bugio_cor.png`, `flamirubu_cor.png`, `mapinguari_cor.png` | mesmo retrato às 8 h e às 16 h: a mancha fica no lugar |
| Olho apagado dentro da caverna de dia | brilho segue o relógio (`night`), não o escuro | linha da `Emission` em `Surf` | goblins da caverna (`Den` em `SC/Runtime/World/Region/CaveWorld.cs` os cria) ao meio-dia |
| Geleca ou peixe claro demais na sombra de árvore ou barranco | o shader não lê mapa de sombra nem cômodo | `ZxGelLight`; `frag` de `Fish.shader` | foto na margem sob copa, ao lado de uma pedra sombreada |
| Estalo de forma ao aproximar; bicho aos trancos ao longe | troca seca de LOD; batida de 15 Hz além de 50 m | `SetLODs` em cada ator; `EnemyBrain.Distant`, `DistantBeat` | fotos a cada 2 m entre 20 e 55 m; e o dono andando no jogo |
| Grão do pó grosso num bicho e fino noutro; sombra inteira de morcego já desfeito | ruído do pó em UV; ShadowCaster do Andirá sem o recorte | `ZxDust`; último passe de `Andira.shader` | quadros de pó de `-zxgoblin`, `-zxmapinguari -zxparte luta`, `-zxandira` |
| Corpo inteiro branco no quadro do golpe, com halo em volta; pior em grupo | `_Hurt` soma até 0,65 a um corpo já claro e o total entra no bloom | `Emission` em `Surf`; `PostProcessSetup.cs` | fotos de luta de `-zxcamp` (para o olho; ver limite na seção 6); receita T7 |
| Funciona no editor, some ou fica rosa no executável | variante instanciada sem material salvo; shader fora de `Resources` | `RS/Materials/Andira.mat`, `Peixe.mat` | o log da captura; só o executável mostra |

## 5. Técnicas e receitas para este jogo

Cada receita separa o **princípio** (vale em qualquer pipeline) do que é **Built-in**. O projeto está em espaço **Gamma**: as cores abaixo são os números do PNG; em Linear todas mudam. Sobre o pipeline (fonte: `8-desempenho.md`, seção 5.7): o Built-in da Unity 6000.6 não tem DLSS, FSR, STP nem TAA que amplie a imagem; ele está marcado como descontinuado ("deprecated") desde a Unity 6.5, com suporte até o fim da 6.7 LTS, e não há data de migração decidida. Se o projeto for para o URP, `#pragma surface`, `addshadow`, `finalcolor`, `_LightColor0` e os passes seguidos do `Slime.shader` não existem do mesmo jeito: `Goblin.shader` e `Slime.shader` serão reescritos (com `2-shaders.md`). E o upscaler temporal que o URP ganha na Unity 6.7 exige MSAA desligado, que hoje é o que sustenta o traço abaixo de 1 px: toda proposta desse lado passa por C2 antes de o custo contar.

### T1. Tinta de tier normalizada pela cor-base de cada bicho

- **Problema.** O mesmo `_SkinTint` dá cores diferentes em bichos de base diferente. No texel mediano de "pele" de cada textura [medido nos PNG de `RS/Models/Skinned/`, texels de alfa 0,5, refeito em 23/12/2026; conta pela fórmula de `Surf`]: o azul sai `(0.20, 0.32, 0.37)` no goblin e `(0.20, 0.21, 0.26)` no bugio (saturação 0,46 contra 0,25); o negro do bugio sai `(0.19, 0.10, 0.14)`, um vinho; o prata, `(0.42, 0.31, 0.37)`, um malva. É o que a imagem mostra [visto em `Builds/zb/bugio/bugio-tiers.png`, 19/12: nenhum bugio se lê azul nem prata]. O Flamirubu contornou com cores "tortas" ("these colors lean to green to cancel it", `FlamirubuActor.Dye`), o que esconde o defeito em vez de curá-lo.
- **Princípio.** Meça cada texel como desvio da pele-base do próprio bicho (quão mais claro, quão mais quente) e aplique esse desvio sobre a cor do tier. A cor do tier vira uma só para todos; o desenho de cada um se mantém.
- **Built-in, aqui.** Uma propriedade `_SkinBase` (padrão `(0.565, 0.590, 0.235)`, que deixa o goblin como está) e, em `Surf`: `baseLuma = dot(_SkinBase.rgb, pesos)`; `tone = luma / baseLuma`; `hue = albedo / max(luma, 0.02) / (_SkinBase.rgb / baseLuma)`. Cada ator grava a sua base junto do `mainTexture`. Ponto de partida [medido nos PNG]: o percentil 93 da luminância dos texels de alfa 0,5 reproduz a constante do goblin (luma 0,544); a mesma estatística dá cerca de `(0.46, 0.23, 0.11)` no bugio e `(0.99, 0.45, 0.54)` no flamirubu. Com isso o azul do bugio vai a cerca de `(0.27, 0.41, 0.51)` e o prata a `(0.66, 0.66, 0.73)` [conta]. A luminância de `_SkinBase` é o botão de claro e escuro do tier naquele bicho. Depois devolva ao Flamirubu as cores comuns e ajuste só `_SkinTint.a` por família (base longe do matiz do tier pede `a` perto de 0,95, senão sobra um véu da base). Os limites de `hue` também nasceram do goblin.
- **Barra de vida.** Decidida a cor do corpo, `Palette.ForTier` segue a mesma tabela (ou o dono escolhe manter a barra como código à parte). A tabela-alvo é de `1-direcao-de-arte.md`.
- **Custo, risco e prova.** Um uniforme a mais, nenhum passe. Todo tier de bugio e flamirubu muda: é decisão de cor do dono. Prova: `<nome>-tiers` das famílias antes e depois, `paleta.py` com uma região por bicho, e o goblin sem mudar além do piso de `comparar.py`.

### T2. Traço que sobrevive à distância sem pintar o corpo de preto

- **Problema.** Ou a linha afina até faiscar e sumir (corpo pintado, 0,23 px a 50 m), ou mantém um piso que escurece um corpo de 15 px (geleca). A regra pede silhueta a 50 m; o comentário do shader teme o corpo preto. Os dois têm razão.
- **De quem é a lei.** A lei única de largura (uma conta só, em pixels a 1080 de altura, com a curva entre "constante no mundo" e "constante na tela") é a receita R4 de `2-shaders.md`; o lado do herói está nas receitas T1 a T3 de `3-personagens.md`. Não escreva uma terceira versão: aqui fica o que é do bicho.
- **Princípio do bicho.** Separe geometria de contraste. A casca nunca fica mais fina que cerca de 1 px, porque um fio subpixel só existe como cobertura parcial do MSAA e muda a cada quadro quando o bicho anda. Mas a **tinta desbota** para a cor de sombra do próprio corpo à medida que a largura natural cai abaixo de 1 px. Ao longe sobra uma borda de 1 px no tom do corpo: a silhueta fica firme, sem linha preta. Some a isso linha só por fora (casca mais recuada ao longe, para enterrar os traços internos) e um teto proporcional ao tamanho do bicho na tela.
- **Built-in, aqui.** No vértice do passe `OUTLINE`: guarde `natural = px` antes do `clamp`, passe `fade = saturate(natural)` ao fragmento e use piso de 1 px. No fragmento: `tone = lerp(albedoMip3 * _ShadowTint * ZxAmbient(), tone, fade)`. O recuo hoje fixo de `0.0035` pode crescer com a distância. Aplique a mesma ideia ao passe de tinta da geleca (que já usa alfa). O corpo pintado usa hoje a curva k = 1 (tamanho fixo no mundo); o meio-termo que o jogo já tem está no ramo `ZX_HERO` (`_InkGrowth` 0,5), ligado só ao modelo antigo: para criatura, experimente k entre 0,5 e 0,7 junto com o desbote.
- **Casca que não abre na quina.** Princípio: a casca só fecha se cópias do mesmo ponto forem empurradas na mesma direção; numa aresta dura o mesmo ponto tem duas normais, e a linha rasga ali. O remédio é uma segunda normal, soldada e suave, usada só pela casca e guardada num canal que gira com os ossos. Built-in, aqui: `HeroInk.Bake` faz isso para o herói antigo (grava na tangente, que o surface shader das criaturas também não usa); as malhas das criaturas são legíveis (`isReadable: 1` nos `.fbx.meta`), então a mesma gravação serve, ou os scripts de `Tools/` exportam a normal soldada. O goblin já sai com uma normal por vértice (`gob_modelo.py`); as peças de pedra do Mapinguari (32°) e o Flamirubu (70°) têm aresta dura [leitura]; se a linha abre nelas é [suspeita].
- **Peso por parte nos três bichos de textura gerada.** Gere o atributo `traco` nos scripts de rig (dentes, garras, bico e dedos finos; costas e coxas cheias; olhos em 0) e exporte com `colors_type='LINEAR'`, como o goblin.
- **Custo, risco e prova.** Nenhum passe novo. O risco é a borda de 1 px engordar um bicho minúsculo: confira a 50 e a 80 m. Prova: escada de distâncias (seção 6) a 60°, com `contorno.py` enquanto a figura tiver mais de uns 40 px e ampliação da borda daí em diante; a linha não muda de peso em degrau entre duas distâncias vizinhas e a quina ampliada em `modelo-1..4` e nos `retrato` tem linha contínua. A estabilidade em movimento, hoje, só o dono julga no jogo (não há rajada; seção 6).

### T3. Pelo, pena e escama: pintura e forma, sem casca

Cascas de pelo (várias camadas transparentes por malha) ficam de fora: multiplicam os desenhos de cada malha com ossos, pedem ordenação de transparência e brigam com o traço e com o MSAA. O alfa da textura é a máscara, então também **não há recorte**: pena e tufo que saem da silhueta têm de ser geometria opaca.

- **Forma na silhueta (princípio).** O que diz "peludo" ou "emplumado" a 50 m é o contorno quebrado: tufos em cotovelo, bochecha, crista e ponta de cauda; rêmiges e cauda como lâminas. Poucas dezenas de triângulos onde a silhueta passa valem mais que qualquer textura. Aqui: nos scripts de `Tools/`, e o LOD precisa **preservar** os tufos.
- **Faixa quebrada pelo desenho (princípio).** Num toon de dois tons, o pelo se lê na fronteira de luz e sombra. Desloque o limiar da faixa pelo detalhe pintado: `detalhe = luma(tex) - luma(tex no mip 3)`; `ndl += detalhe * _BandBreak`, só onde a máscara é pele. A fronteira passa a seguir mechas e penas; ao longe o detalhe morre nos mips e a faixa volta a ser lisa, sem ruído. Built-in: `Surf` calcula e entrega à função de luz numa estrutura própria (o herói faz isso com `ToonSurface`). Custa uma amostra de textura. Risco: textura gerada com luz assada tem "detalhe" falso; comece baixo. O mesmo detalhe no limiar do rim dá o halo felpudo contra a luz.
- **Pena e escama pintadas.** Pena como telha: base escura e ponta clara na textura; a tinta de tier conserva o degrau por causa de `tone`. Escama: arcos na textura (já é assim) e lampejo que acende **por escama**, multiplicando o `flash` de `Fish.shader` por um degrau da luminância da textura. Confira o cardume distante: não pode cintilar.
- **Prova.** Retrato de lado com sol baixo, antes e depois, às 8 h e às 16 h, e a mesma vista a 20 m. O ganho tem de aparecer na silhueta e na fronteira de sombra, não em ruído dentro do corpo.

### T4. Criatura e herói sob a mesma luz

- **Princípio.** Dois personagens no mesmo quadro precisam concordar em quatro coisas: onde a sombra começa, de que cor ela é, quanto a borda acende e como reagem a chuva e noite. Valores copiados e ajustados em separado sempre se afastam; o remédio é uma fonte só (um include, uma tabela) ou um teste que os compare a cada mudança.
- **Built-in, aqui.** Em ordem, cada passo com sua captura: (1) faixa em `+0.10 / 0.06` (o herói usa 0.025 desde 29/12/2026) e degrau `unsure`, como no herói, porque o motivo registrado lá (dentes do mapa de sombra no rasante) vale para qualquer malha; (2) `_ShadowTint` e rim num valor combinado com `1-direcao-de-arte.md`; (3) a borda fria de chuva (`damp`); (4) só então mover a luz comum para um `.cginc` partilhado (`2-shaders.md`). A luz de noite não se decide aqui: o termo `night` de `LightingCreature` muda quando `6-luz-e-clima.md` (seção 5.6) decidir o piso de luz de mundo e personagem. Sombra de contato sob bicho é desenhada pelo shader do chão e pede uma posição por criatura: não reutilize `_ZxPlayerPos`; fale com `5-ambiente.md` e `6-luz-e-clima.md`.
- **Prova.** Herói e bicho na mesma foto, às 10 h, ao poente, à noite e na chuva, com Kaya e com `-zxheroi anahi`; `paleta.py` com uma região para o herói e outra para o bicho: leia `d_matiz_sombra` e `razao_sat`.

### T5. Máscara sem anel

Princípio: numa máscara de um canal com três classes, a do meio aparece de graça em toda fronteira entre as outras duas, no filtro e nos mips; ponha no meio a classe **inofensiva**. Hoje o meio é "pele" (0,5), que recebe tier, costura e brilho. Trocar para pele 0, resto 0,5, brilho 1 faz a mistura cair em "resto", onde nada acontece. Muda duas linhas de `Surf` e os quatro geradores (`gob_tinta.py`, `bug_rig.py`, `fla_rig.py`, `map_rig.py`), tudo no mesmo build. Antes de mexer, confirme o anel num close de tier.

### T6. Pó, olhos, bandos e LOD (receitas curtas)

- **Pó com grão em metros.** O ruído em UV dá grão conforme a densidade de UV de cada bicho. O corpo está parado quando vira pó, então o ruído pode vir da posição no mundo com um tamanho de grão em metros (o Andirá já usa espaço local). No Andirá, acrescente o `clip` do pó ao ShadowCaster. Pó solto no ar é efeito novo: dono e `7-efeitos.md`.
- **Olho que acende no escuro, não no relógio.** Troque `night` por `saturate(1 - _ZxSunDir.w * (1 - zxRoom))`, como o Andirá; `ZxEnter` já foi chamado antes da linha da `Emission`. Risco: `zxRoom` também vale 1 dentro de casa; se algum bicho entrar em casa, limite à caverna (`_ZxRoomKind[k].y`). Prova: goblin da caverna ao meio-dia.
- **Bandos.** Princípio: bando se lê como massa e ritmo, com um sinal claro antes do ataque e variação barata por instância (fase, tom, tamanho). Built-in: os bandos saem por `Graphics.DrawMeshInstanced`, até 1023 instâncias por chamada (seção 2.5; a natureza e o capim usam outra chamada, e só a natureza fatia, de 500 em 500); bando novo que passe disso precisa fatiar o envio. Shader instanciado novo precisa de um material salvo em `RS/Materials/`. A troca perto/longe do Andirá a 15 m não tem folga: um morcego nessa fronteira pode alternar de malha [suspeita]; se aparecer, dê histerese.
- **LOD que não se vê.** A regra do dono é troca nunca à vista. Primeiro meça onde ela acontece. Se for visível: empurre o limiar para onde o bicho tem menos de uns 40 px de altura e faça o LOD preservar a silhueta. Transição pontilhada existe no Built-in (`dithercrossfade` no `#pragma surface`, mais a macro no passe do traço), mas é o último recurso: o pontilhado da natureza já aparece como xadrez parado nas copas (seção 2.6), e pintura chapada o mostraria mais. Se for tentado, com aprovação do dono, a prova inclui `xadrez.py` na caixa do bicho, antes e depois (seção 6).

### T7. Clarão de dano que avisa sem cegar

- **Problema.** Quando o bicho apanha (`Health.Damaged`), o corpo inteiro acende: `_Hurt` soma até `(0.65, 0.56, 0.46)` a um corpo iluminado que já anda por 0,6; o total passa de 1,2 e perto de um terço dele vai para o bloom [conta, seção 2.2]. A geleca faz o mesmo com `(1, 0.92, 0.82) * 0.7` (`ZxGelStates` em `Slime.shader`). Um golpe que pega mais de um bicho acende todos no mesmo quadro, e o combo repete isso a cada acerto; que isso incomode é [suspeita]. Nas criaturas do vale esse clarão é o único aviso desenhado do acerto: a faísca de contato (`ImpactCues.Emit`) só é chamada por `SC/Runtime/Characters/ImpactMotion.cs`, que os atores de criatura não usam [leitura, por busca].
- **Princípio.** O aviso de acerto é o sinal mais forte da luta e por isso precisa de orçamento: curto, local e contado. Local quer dizer perto do ponto do golpe ou só na borda, não o corpo todo, para a silhueta e o desenho sobreviverem ao quadro do acerto. Contado quer dizer poucos clarões por segundo em cada região da tela: o critério de acessibilidade da web, usado aqui por analogia, põe o limite em três por segundo e chama de clarão um par de mudanças opostas de 10 % ou mais de luminância; a rubrica (C7) pede 1 ou menos fora do quadro do golpe. Quantos clarões e faíscas cabem num golpe contra grupo é de `7-efeitos.md` (seção 5.9); aqui fica o que o corpo do bicho faz.
- **Built-in, aqui.** Três degraus, do menor para o maior. (1) Trocar a soma por mistura com teto, no ramo do passe base de `Final`: `color.rgb = lerp(color.rgb, corDoClarao, _Hurt * k)`, com a cor do clarão abaixo de 0,9; o corpo claro deixa de subir pelo joelho do bloom. (2) Pesar o clarão por um termo de borda, como o do rim: acende o contorno do bicho e poupa o desenho de dentro. (3) Gravar no material o ponto do golpe, em espaço do mundo, e fazer o clarão cair com a distância a ele. O traço hoje fica de fora (o `frag` do `OUTLINE` não lê `_Hurt`): decida se ele clareia junto. O material já é um por bicho (`_skin.SetFloat`), então nada disso desfaz lote.
- **Custo, risco e prova.** Nenhum passe. Risco: clarão fraco demais não confirma o acerto, e hoje não há faísca para compensar; é gosto do dono (pergunta 4 de `diagnostico/4-criaturas.md`). Prova hoje: fotos `luta-NN` ampliadas, sabendo que só pegam o clarão por sorte (uma foto a cada 0,33 a 0,5 s para um clarão de 0,16 s [conta]); procure corpo sem área branca chapada e sem halo que cubra o vizinho. A medida (`estabilidade.py`, clarões por segundo na pior região) pede quadros seguidos, que só existirão para bicho com a ordem `rajada`.

## 6. Como capturar e o que olhar

Regras de bancada (duas janelas no máximo, nunca junto com Unity em batch, `bateria.py`, gramática do `-zxponto`, sequências, custo): `references/bancada.md`. Aqui, só o que serve às criaturas. Pela rubrica (`references/rubrica.md`, Resumo) você é o segundo responsável por **C2** (traço por distância; o primeiro é `2-shaders.md`) e por **C7** (combate; o primeiro é `7-efeitos.md`). **C5** (cor entre bicho, herói e ambiente) e **C6** (chuva, amanhecer, anoitecer) entram quando a mudança toca cor ou luz; **C8** (custo) e **C9** (antes e depois de cada implementação), sempre.

| Bandeira | Mostra | Não mostra |
|---|---|---|
| `-zxgoblin` | `retrato-1..4`, `tiers` (os quatro lado a lado, de dia), cada clipe, `luta-01..33` com queda e pó, `noite` (22 h, só o base) | tier de perto ou de noite; chuva; geada e fogo (o dano é `Element.None`); caverna; mais de ~10 m |
| `-zxbugio` | o mesmo, mais `ronco` e arremesso de pinha | os mesmos buracos |
| `-zxflamirubu` (`-zxparte modelo,clipes,luta,noite`) | retratos, `tiers`, `margem-1..7`, luta e pó, `poente`, `noite` (margem vazia), `aurora` | retrato noturno (a ave não fica de noite) |
| `-zxslime` | retratos, `margem`, `tiers`, luta, `grupo`, `poente` (escorre), `aurora` | sombra de árvore, chuva, geada, fogo |
| `-zxandira` (`-zxparte modelo,caverna,vale`) | modelo, caverna ao meio-dia, vale às 21 h, luta, partida na aurora | chuva (sempre tempo limpo) |
| `-zxmapinguari` (`-zxparte modelo,clipes,golpes,raio,luta`) | `modelo-1..7` às 10 h **com o herói a 3,4 m** (o `-5` a 4,6 m da cabeça; o `-6` a 46 m e o `-7` a 40 m, os dois com lente de 40°), `noite` (22 h), golpes, raio, luta com queda e pó | raio de noite ou com névoa; chuva; o traço a 46 m como o jogo o mostra (a lente de 40° equivale a uns 29 m a 60°) |
| `-zxcamp` | `vista-1..3`: cada acampamento a 17 m, lente de 46°, com o herói a 13 m do fogo (o `-3` é o do bosque, com o goblin azul); `lado-1..2` a 10 e 12,5 m, lente de 50°; arqueiro branco, luta, `noite` (21,5 h; nas duas que existem em `Builds/` o único goblin no quadro é o arqueiro branco) | o traço abaixo do piso (17 m a 46° equivalem a uns 12 m a 60°: ali ele ainda tem 1 px); tier à noite |
| `-zxtrava` | `alto-1..3`: o Mapinguari travado, com o herói | bicho comum ao longe |
| `-zxlago -zxparte peixes,luz`; `-zxvale` | bichos do lago; aves, revoada, borboletas, vaga-lumes | peixe ou ave ao lado de herói ou goblin |
| `-zxponto roteiro.txt` | qualquer ponto, hora e clima; `medir` anota o custo | os bichos ficam de cérebro desligado sem a linha `vivos`; os andirás não caçam; não cria bicho nem tier; não tira rajada |
| `-zxbench <pasta> -zxcusto` | custo dos inimigos por peça e dos grupos "Aves do vale" e "Borboletas e vaga-lumes" (`RegionBenchmark.Costs`) | imagem |

**Quatro limites que mudam o julgamento.** (1) Todas reprovam por regra de jogo; nenhuma mede a imagem. (2) As fotos `luta-NN` são espaçadas (uma a cada 10 a 30 quadros): não servem a `cintilacao.py` nem a `estabilidade.py`, e o `-zxponto` não tira rajada. As sequências de quadros seguidos que existem (`-zxduel`, `-zximpact`, `-ilha -zxrunas`) não trazem bicho pintado: no `-zximpact` o herói apanha por roteiro, e o adversário do duelo e os inimigos da ilha são o boneco antigo (`CharacterRig`). C7 e a cintilação do traço distante, em bicho, hoje são do olho do dono no jogo; a ordem `rajada` está na lista de faltas de `references/bancada.md` (seção 11). (3) Retratos, `tiers`, `margem` e `vista` usam lentes de 34° a 50°, não os 60° do jogo (a luta do Mapinguari é a exceção: câmera atrás do herói, na lente do jogo), e a janela padrão é 900p. Não compare largura de traço entre capturas de lente ou janela diferentes; para peso de traço ao longe, só `-zxponto` a 60°. (4) Em compensação, todas saem pela janela, com o MSAA 4x e o SMAA do jogo: serrilha e fio quebrado vistos nelas existem no jogo. Folhas montadas fora da tela, sem MSAA (tabela em `references/bancada.md`, seção 3), não servem para isso.

**Escada de distâncias: a C2 do bicho, que nunca foi rodada.** Não existe roteiro pronto para criatura (`roteiros/traco-por-distancia.txt` é só do herói) e nenhuma foto da base tem bicho além de 17 m. O caminho é gerar o roteiro no lugar onde o bicho fica. Para o acampamento da entrada (fogo em U 475, V 205, virado para o rumo 170):

```
python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py traco --u 475.3 --v 203 --rumo 170 --distancias 5,15,30,50 --saida Builds/vis/<assunto>/traco-goblin.txt
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes --herois kaya,anahi "traco-goblin:-zxponto Builds/vis/<assunto>/traco-goblin.txt"
```

Por que esse ponto e esse rumo [leitura e conta, em `SC/Domain/GoblinCampSites.cs` e `SC/Runtime/Gameplay/GoblinCamp.cs`; nunca rodado]: os goblins ficam de 3,4 a 6,6 m do fogo, os dois abrigos de folhas ficam atrás dele (rumos 320 e 30, a 6,6 e 6,4 m) e os troncos de sentar de 2,5 a 2,7 m. Com `--rumo 170` a câmera recua pelo lado aberto, entre as estacas (rumos 128 e 212, a 10 m do fogo), e o herói fica a 2 m do fogo, a mais de 2 m de tronco e de bicho: um goblin aparece 1,4 m à esquerda dele e outro 2,1 m à direita. Esse lado está livre de árvore até 17 m [visto em `Builds/Windows/raridade/camp-vista-1.png`, 22/12, tirada de lá]; a 30 e a 50 m ninguém conferiu: se árvore ou relevo tapar, troque o rumo entre 140 e 180 (visto do herói, o mastro dos ouriços fica no rumo 199 e um goblin no 206, e abaixo de 135 a câmera passa rente a uma estaca). Com o rumo padrão (0) a câmera iria para trás dos abrigos, e o ponto U 477, V 205 do exemplo da ajuda do `roteiro.py` cai a 0,7 m de um tronco de sentar. O roteiro não escreve `vivos`: os cérebros ficam desligados e o corpo segue no clipe de parado, porque o `Update` do ator não depende do cérebro [leitura]; é o modo certo para medir traço e cor. A ordem `medir` da última distância faz a bateria rodar essa captura sozinha.

Para outra família, troque `--u` e `--v` pelos do arquivo de lugares dela (seção 2.1) e escolha o rumo olhando uma primeira foto; a geleca e o flamirubu só existem de dia. Para um tier de verdade no mundo, mire o goblin azul do bosque (U 170, V 335; o acampamento é virado para o rumo 45). Esse goblin é o único tier que dá para fotografar a qualquer hora e clima; negro, prata, tier de outra espécie, geada e fogo no bicho pedem código novo no jogo (uma ordem de `-zxponto` que crie um bicho de tier e estado dados): é falta, listada em `diagnostico/4-criaturas.md` (item 5). Sem herói, à mão (exemplo não testado; com `vivos` os bichos reagem e a foto vira luta se o herói estiver perto):

```
foto gob-05m 10 475.9 ~1.6 200.1 475 ~0.8 205 60
foto gob-15m 10 477.6 ~1.9 190.2 475 ~0.8 205 60
foto gob-30m 10 480.2 ~2.3 175.5 475 ~0.8 205 60
foto gob-50m 10 483.7 ~2.6 155.8 475 ~0.8 205 60
```

**Medir a escada.** O roteiro traz a caixa do herói em cada foto; a do bicho se marca olhando a foto. Uma chamada por distância:

```
python .claude/skills/salceda-stylized-rendering-director/scripts/contorno.py --regiao heroi=<caixa do roteiro> --regiao goblin=<caixa marcada na foto> --saida Builds/vis/<assunto>/antes/traco-15m-marcado.jpg Builds/vis/<assunto>/antes/traco-goblin-kaya/traco-goblin-kaya-traco-15m.png
python .claude/skills/salceda-stylized-rendering-director/scripts/folha.py --saida Builds/vis/<assunto>/folha-goblin-50m.jpg --recorte <caixa com folga em volta do bicho> Builds/vis/<assunto>/antes/traco-goblin-kaya/traco-goblin-kaya-traco-50m.png Builds/vis/<assunto>/depois/traco-goblin-kaya/traco-goblin-kaya-traco-50m.png
python .claude/skills/salceda-stylized-rendering-director/scripts/paleta.py --regiao bicho=<caixa> --regiao chao=<caixa> --regiao heroi=<caixa> Builds/vis/<assunto>/antes/traco-goblin-kaya/traco-goblin-kaya-traco-50m.png
python .claude/skills/salceda-stylized-rendering-director/scripts/comparar.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2 --filtro traco-50m --regiao <caixa do bicho> --saida Builds/vis/<assunto>/comparacao/traco-50m
```

Como ler: a menor mediana que o `contorno.py` dá é 1 px; linha mais fina que isso só clareia, e o que cai é o `traco_pct`, não a mediana. Abaixo de uns 40 px de figura a medida vira ruído (`references/rubrica.md`, C2), o que num goblin de 1,3 m acontece além de uns 25 m a 900p: daí em diante vale a borda ampliada pelo `folha.py` e a `separacao_y` do bicho contra o chão no `paleta.py`. No `comparar.py`, bicho a 15 m ou mais não move o quadro inteiro: sempre com `--regiao`. Entre 24 e 47 m o bicho pode estar na malha de longe (seção 2.6): anote em que degrau a silhueta muda. Para C6, gere outra escada com `--hora` e acrescente `tempo Rain` no roteiro.

**Tier, custo e o resto.** Os tiers das três famílias numa folha, sempre lado a lado, nunca uma só:

```
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes "goblin:-zxgoblin" "bugio:-zxbugio" "flamirubu:-zxflamirubu -zxparte modelo"
python .claude/skills/salceda-stylized-rendering-director/scripts/folha.py --saida Builds/vis/<assunto>/folha-tiers.jpg --colunas 1 Builds/vis/<assunto>/antes/goblin/goblin-tiers.png Builds/vis/<assunto>/antes/bugio/bugio-tiers.png Builds/vis/<assunto>/antes/flamirubu/flamirubu-tiers.png
python .claude/skills/salceda-stylized-rendering-director/scripts/custo.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2
python .claude/skills/salceda-stylized-rendering-director/scripts/xadrez.py --regiao bicho=<caixa> --saida Builds/vis/<assunto>/depois/lod-xadrez-mapa.jpg Builds/vis/<assunto>/depois/<captura>/<foto>.png
```

Se uma captura longa sair com 124, repita com `--tempo` maior. `paleta.py` com uma região por bicho e uma do herói ou do chão dá `sombra`, `sat`, `y50`, `d_matiz_sombra` e `separacao_y`. `custo.py` lê os logs de `medir` e o `custo.csv` do `-zxbench`; sem `--piso` ele supõe 25 % de ruído. Memória de vídeo: `bateria.py` com `--gpu`, lida pelo pico. A última linha (`xadrez.py`) só entra se a mudança for uma troca de nível pontilhada: a mesma foto e a mesma caixa, antes e depois.

**Imagem boa.** A 50 m, de olhos semicerrados, dá para dizer que bicho é e para onde olha. Os tiers têm o mesmo nome de cor em todas as famílias. A sombra do bicho e a do herói parecem da mesma hora. De noite, olhos e veios são o ponto mais claro do bicho, sem halo que apague o rosto (é assim hoje no goblin base [visto em `Builds/itens/goblin-noite.png`, 19/12]). **Imagem ruim.** Tier acinzentado; fio colorido em volta do olho; bicho distante que é só uma mancha escura; pelo com sombra que não gira com o sol; bicho mais claro ou mais saturado que tudo em volta na chuva ou de noite; linha que abre na quina da espada ou do bico; corpo inteiro branco, com halo, a cada golpe num grupo.

## 7. Critérios de aceite

Os números são ponto de partida: troque-os por "piso × fator" depois de medir duas execuções iguais (`--piso`).

1. **Executável.** As capturas da família tocada saem com código 0 e as imagens foram **olhadas**. Mexeu em algo que aparece com o herói (luta, lado a lado)? Rode também com `-zxheroi anahi`.
2. **Tier (C5).** No mesmo `tiers`, o azul das famílias tem matiz a menos de ~20° um do outro e `sat` de pelo menos 70 % da do goblin azul, que é a referência calibrada; o prata é o de maior `y50` e o negro o de menor, em todas. O goblin não mudou além do piso.
3. **Traço (C2).** Na escada a 60°: de 5 a 15 m a mediana do `contorno.py` fica entre 1 e 3 px e o `p90` até 4 px (o critério provisório da rubrica), e a mediana do bicho não difere em mais de 1 px da do herói na mesma foto. De 15 a 50 m, na borda ampliada: a linha não muda de peso em degrau entre duas distâncias vizinhas, não aparece em pedaços soltos, e o bicho não fica mais escuro que o próprio lado de sombra; a 50 m `separacao_y` entre bicho e chão não é menor que antes. Nas quinas (espada, escudo, bico), a linha é contínua. Como a escada do bicho nunca foi rodada, a primeira rodada é a base: registre-a antes de mudar qualquer coisa.
4. **Estabilidade (C7).** No quadro do golpe ampliado, o corpo do bicho não tem área branca chapada nem halo que cubra o vizinho, e a silhueta dele continua legível. O dono, andando em volta dos bichos, não vê linha piscando nem troca de forma. Quando houver rajada: `estabilidade.py` dá 1 clarão por segundo ou menos na pior região fora do quadro do golpe (rubrica, C7), e o `pisca` do `cintilacao.py` na região do bicho não sobe contra o antes.
5. **Mesma luz (C5, C6).** Herói e bicho na mesma foto, às 10 h, ao poente, à noite e na chuva, com Kaya e com Anahí: `d_matiz_sombra` abaixo de uns 40° (o provisório da rubrica) e não maior que antes da mudança; `razao_sat` entre 0,7 e 1,4 (ponto de partida sem base medida: registre a primeira medida). O olho procura: ninguém "colado" na cena, e a fronteira de luz e sombra cai na mesma altura do corpo nos dois.
6. **Custo (C8).** `-zxbench -zxcusto` e `medir` iguais ou melhores, com o ruído do dia medido por `--piso`; se piorou, o número e o motivo vão no registro.
7. **Segredo.** Nenhuma mudança deixa o Mapinguari visível do vale como ponto de luz, de dia ou de noite.
8. **Registro (C9, antes e depois de cada implementação).** Folha de antes e depois, medidas e o item riscado em `diagnostico/4-criaturas.md`.

## 8. Armadilhas

- **Julgar o traço no retrato ou na vista do acampamento.** Com lente de 34° a 36° a linha sai quase o dobro da do jogo na mesma distância e bate no teto. E as `vista` de `-zxcamp` (17 m, 46°) ainda estão no piso de 1 px: mostram o goblin legível, não o que acontece quando o piso some. Julgue peso de traço em fotos a 60°.
- **Ler "limiar 0,95" como degrau.** O bloom deste projeto entra aos poucos desde bem antes (seção 2.2). Abaixar um brilho de 1,0 para 0,9 não o tira do bloom; o que resolve é o quanto ele passa do joelho e em que área.
- **Tier só de dia.** O `tiers` é às claras; de noite o brilho próprio sobe de 0,35 para 1,6 vezes `_Glow` e a luz de céu entra. Um tier que funciona ao meio-dia pode empastar às 22 h.
- **Tomar o arqueiro branco por efeito da noite.** Na `noite` de `-zxcamp` o goblin que aparece é o arqueiro, branco por regra em qualquer tier [visto em `Builds/Windows/raridade/camp-noite.png`, 22/12, e `Builds/itens/camp-noite.png`, 19/12: lilás claro, de arco na mão]. Para julgar a luz de noite num bicho de cor natural, use a `noite` de `-zxgoblin` ou de `-zxbugio`.
- **Acertar o tier no olho, bicho por bicho.** Foi o que gerou as cores "tortas" do Flamirubu. Conserte a conta (T1).
- **Traço que "funciona" por acaso.** Cor de vértice ausente chega como branco. Se alguém exportar cor para outro fim, o vermelho passa a mandar na largura e o traço some ou engrossa sem ninguém ter mexido no shader.
- **Padrão do shader que não chega ao material salvo.** Andirá e peixes usam `.mat` salvos, que guardam os valores: mudar o padrão em `Properties` não muda o jogo para eles.
- **Bichos parados no `-zxponto`.** Sem `vivos` os cérebros ficam desligados (o corpo segue no clipe de parado, não patrulha nem reage); e sob `-zxshot` os andirás não caçam (`AndiraSwarm.Quiet`), exceto em `-zxandira`.
- **Batida lenta lida como defeito de animação.** Além de 50 m o bicho calmo anima a 15 Hz de propósito.
- **Usar `-zxseco` como "antes" limpo.** A bandeira muda três coisas de uma vez (troca seca, cobertura das folhas desligada e, no `-zxestavel`, MSAA 2x; seção 2.6). Nenhuma delas é do bicho, mas a terceira mexe na borda do traço.
- **Comparar o quadro inteiro quando o bicho é pequeno.** A 15 m ou mais ele muda tão poucos pixels que o `comparar.py` responde "IGUAL" ou "dentro da variação natural". Use `--regiao` com a caixa do bicho.
- **Custo e imagem antiga.** Captura de imagem roda com `Time.captureFramerate` fixo: custo é com `medir` ou `-zxbench`, uma janela só (a `bateria.py` já roda sozinha a captura que mede custo). E as pastas de `Builds/` guardam capturas de dias diferentes: diga a data ao citar uma.
- **Anunciar o chefe sem querer.** Um `_Glow` maior, um bloom mais largo ou um feixe sem névoa podem virar farol no alto da mesa. Depois de mexer em brilho, fotografe de noite, do vale, o alto onde ele mora (o lugar está no `AGENTS.md`; não o copie para roteiro com nome que o entregue, nem para texto que vá ao jogo).

## 9. Quando passar a bola

- O defeito aparece **igual no herói, no bicho e na parede** (faixa, sombra recebida, neblina), ou o pedido é a lei única do traço: `2-shaders.md`.
- A luz do dia, a nuvem, a chuva ou a noite estão erradas para todos, ou o bicho está mais claro que o cenário de noite: `6-luz-e-clima.md`.
- O problema é o **feixe**, a poça, o risco queimado, a poeira de partículas, a tinta de impacto, ou falta faísca quando o bicho apanha: `7-efeitos.md`.
- A geleca some atrás da água, a espuma não a contorna, o peixe some na névoa do fundo, o bicho nasce dentro de pedra: é água e cenário, `5-ambiente.md` (leve a foto).
- O defeito aparece também no **herói** ou no morador (traço, faixa, rim): leve a tabela 2.3 a `3-personagens.md`.
- O quadro ficou caro, a memória subiu ou falta medida: `8-desempenho.md`. Falta captura: proponha ao dono pela lista de faltas de `references/bancada.md` (seção 11).
- A cor-alvo de um tier, ou a barra de vida contra o corpo: `1-direcao-de-arte.md` decide a tabela; você aplica.
- O bicho anda errado, escorrega, está sem peso ou sem vida: `9-movimento.md`. O golpe não alcança: é combate, fora desta skill.
- A dúvida é de gosto (cor de tier, linha a 50 m, repintar): escreva a pergunta em `diagnostico/4-criaturas.md` e leve ao dono.
