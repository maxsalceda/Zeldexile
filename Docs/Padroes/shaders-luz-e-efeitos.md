# Shaders, luz e efeitos: padrão de implementação

Leia antes de criar ou mudar material, shader, cor, textura, luz, névoa, partícula, efeito, pós-processo ou qualquer coisa que reaja à hora e ao clima.

## Regras
1. Procure antes o shader que já faz: uma linha para cada um está em `SHADERS`, em `Tools/Biblioteca/lista.py`.
2. O jogo é Built-in Render Pipeline, Forward, espaço de cor Gamma: não use Shader Graph, URP nem conversão para Linear.
3. Ponha o shader em `Resources/Shaders`, com o nome `Zeldexile/<Nome>`: é a pasta `Resources` que o leva para o executável, e `Shader.Find` o acha.
4. Keyword só com `multi_compile_local`: os materiais nascem no código e uma variante de shader_feature sumiria do build.
5. Superfície opaca do mundo inclui `ToonLighting.cginc` e usa a luz `Toon`; não escreva outra conta de luz.
6. Superfície do mundo e efeito que fica no ar (poeira, fumaça, chama) aplicam a névoa do jogo (`ZxApplyAtmosphere` ou `ZxFogAmount`), porque a do Unity está desligada; só clarão breve, como faísca, rastro e raio, fica sem.
7. Tire cor de `Palette`, `NaturePalette` ou das cores de `CampCraft` antes de escrever `new Color(...)`.
8. Guarde o material e reaproveite; quem cria com `new Material` destrói no fim (no cenário, com `RegionAssets.Own`).
9. Leia hora, sol e chuva de `AtmosphereController.Current` e aceite que seja nulo (menu, teste, vitrine).
10. Vento é um só, o de `WindField`: no código `WindField.At` e `WindField.Gust`, no shader `ZxGust` e `ZxWindAt`.
11. Luz pontual fixa nasce sem sombra e filha da raiz do vale, durante a montagem em `RegionWorld`: no fim dela `NearLights` recolhe as que existem.
12. Nada pisca, e nenhum nível de detalhe troca à vista: é o gosto do dono, e o jogo não tem antisserrilhado temporal que esconda.
13. Confira em Direct3D 11, no executável, de dia, à tarde, à noite e na chuva, com Kaya e Anahí quando o corpo aparece.
14. Registre shader, textura e efeito novos em `Tools/Biblioteca/lista.py`, como manda o [AGENTS.md](../../AGENTS.md).

## Como funciona

### Do relógio até o pixel
1. `GameClock` (`WorldClimate.cs`) anda 1 minuto de jogo por segundo real: o dia dura 24 min. Dia das 6 às 18 h; noite das criaturas das 21 às 5 h.
2. `WeatherTable` sorteia o clima a cada 4 h de jogo: `Clear` 55, `Cloudy` 25, `Rain` 12, `Storm` 8.
3. `AtmosphereController` mistura as cores em 12 s, move a luz direcional (sol de dia, lua de noite) e publica os globais `_Zx*` a cada quadro, em `Apply`.
4. Os shaders leem os globais por `Atmosphere.cginc`. Ninguém passa hora ou névoa por material.

Globais mais usados: `_ZxSunDir` (rumo do sol; w = 1 de dia, 0 à noite), `_ZxSkyTime` (hora, Lua de Sangue, chuva, crepúsculo), `_ZxKeyLight` (w = 1 com o controlador vivo), `_ZxAmbient`, `_ZxFogColor`, `_ZxFogParams`, `_ZxWind`, `_ZxWetness` (molha em 20 s, seca em 90 s). A lista com quem publica cada um está em [2-shaders](../../.claude/skills/salceda-stylized-rendering-director/references/especialistas/2-shaders.md), seção 2.5.

### Névoa
Começo e fim, em metros: limpo 70 e 280, nublado 55 e 230, chuva 25 e 150, tempestade 18 e 120. No vale tudo é multiplicado por `AtmosphereController.FogDistanceScale` = 3,4. `RenderSettings.fog` fica falso. De 90 a 450 m o `FarBlur` ainda desfoca de leve. `SeaHaze.shader` repete o céu de `Sky.shader` sem nuvens: mudou horizonte, zênite ou chão do céu, mude `SkyAt` também.

### Chaves que só o sul liga
- `_SeaLevel` (`Terrain.shader`): nível do mar para a areia molhada; -1000 desliga.
- `_ZxOpenSea` (global): 0 no lago, 1 no mar; muda a vista submersa.
- `_WetRock` (`Terrain.shader`, `WetRock.cginc`): x e y são o Z do mundo onde a rocha molhada começa e acaba; z é a umidade, 0 desliga. `ZxWetShelf` cobre de relva o degrau plano que herdou a normal da parede.

### A luz `Toon`
- `ToonSurf` começa toda superfície: junta cor e cor do vértice, escurece o molhado, aplica sombra de contato e de nuvem e chama `ZxEnter` (cômodo ou caverna).
- `LightingToon` divide em duas faixas. O lado de sombra é albedo × `_ShadowTint` × `ZxAmbientFor(normal)`, nunca preto. Luz extra soma só o lado iluminado.
- Três campos de `SurfaceOutput` têm outro sentido: `Gloss` é a sombra de nuvem, `Specular` a força do brilho, `Alpha` menor que 1 alarga a faixa (pedra).
- `ToonFinal` aplica a névoa.
- Têm conta de luz própria, parecida: heróis (`ToonOutlineTextured`, `HeroEye`), `Goblin`, `Troll`, `Villager`, `Cave`, `ToonOutlineSmooth`, `Trail`. Um termo novo de luz precisa ser levado a cada uma.

### Matéria (relevo real)
`#define ZX_MATTER` antes do `#include` traz `Matter.cginc`: doze fatias, de `ZX_WOOD` (0) a `ZX_MOSS` (11). `ZxSkinAlong` usa a UV, `ZxSkinAround` projeta pelo mundo, `ZxDress` aplica. As texturas `World/Materia/cor` e `relevo` são postas por `NookShade.Lay` e se refazem com `Tools/Materiais/materia.py`.

### Contorno
Casco invertido: passe com `Cull Front`, cor já com `ZxApplyAtmosphere`. `ToonOutline` cresce a partir do centro do objeto (peça convexa facetada); `ToonOutlineSmooth`, pela normal (malha lisa). `ZxFiner()` corrige largura de traço em pixels acima de 1080 linhas. Heróis e tudo o que vestem e carregam usam uma largura só, `ZxHeroLine`, de `HeroLine.cginc`: material novo do herói a inclui, não calcula outra.

### Paletas e materiais prontos
| Preciso de | Use |
|---|---|
| Cor lisa em faixas | `Palette.Solid(cor)` |
| Cor lisa com contorno | `Palette.Outlined(cor)`; malha lisa: `Palette.SmoothToon` |
| Brilho sem luz nem névoa | `Palette.Glow(cor)` |
| Elemento, tier, raridade | `Palette.ForElement`, `Palette.ForTier`, `LootBeam.ColorOf` |
| Planta, pedra, chão | `NaturePalette.Slot(nome)`; nome que não existe sai magenta |
| Móvel, barraca, ferramenta | peças de `CampCraft` com o shader `Camp` |
| Modelo pintado fora do jogo | shader `PaintedProp`: alfa da textura é metal (exemplo: `HeroChest`) |

No `Camp`, o **alfa da cor do vértice escolhe o acabamento**: 0 madeira, 0,1 pano, 0,2 metal, 0,3 barro e couro, 0,335 pedra. Copie a cor inteira, com o alfa.

### Luz de lampião, de cômodo e de caverna
- Lampião e fogueira: `Light` pontual, `LightShadows.None`, intensidade 0 e desligado; quem o criou o acende conforme `SunHeight` e a distância (exemplos: `Buildings`, `Wayside`).
- `NearLights` mantém as 6 luzes mais próximas do olho sempre por pixel e reavalia a cada 0,12 s. Capim e água não recebem luz local.
- Cômodo: `Indoors.Add` com um `Room`; os 4 mais próximos vão para o shader e apagam a luz de fora. `Indoors.Cover(ponto)` diz quanto há de teto.
- Caverna: luz assada em volume (`_ZxCaveLight`), montada por `CaveWorld`. `CaveBody.Attach` dá sombra a quem anda lá dentro. Mudou a forma da caverna? Refaça-a ([Região](../Regiao-Vale-Inicial.md), "Casas, ruínas e caverna").

### Efeitos que já existem
| Efeito | Entrada |
|---|---|
| Chama, fumaça, chaminé, cachimbo | `FireLook.Flames`, `Smoke`, `Chimney`, `Whiff` |
| Chama de vela que o vento deita | `FireLook.Flames` com uma tira de várias linhas e `mark.w` = 1; imite `Flame` em `NightOffering` |
| Partícula macia (poeira, respingo, fagulha) | `WaterSpray.SoftMaterial`; a cor vai na partícula |
| Pancada no chão, sopro | `GroundBlow.Strike`, `GroundBlow.Breathe` |
| Faísca de contato e bloqueio | `ImpactCues.Emit` |
| Elemento em área e em cadeia | `ElementEchoes.Area`, `ElementEchoes.Chain` |
| Raio da tempestade, chuva | `StormBolt.Show`, `WeatherEffects` |
| Rastro da lâmina | `BladeRibbon` |
| Pólen e poeira no ar | `AirMotes` |
| Tremor, parada de impacto, câmera lenta | `GameFeel.AddTrauma`, `HitStop`, `SlowMotion` |

A seção "Efeitos e movimento" de `Tools/Biblioteca/lista.py` traz o resto.

### Ordem das transparências
Fila explícita, nunca só a distância: vidro -20, clarão do acampamento -10, chama e poça -5, riacho -1, água, fumaça e poeira 0, névoa da queda +1, chuva e bolha +3, rastro da lâmina +4, brilho de item +5, raio +7, impacto +8, ar e prisma +20 (somados a `Transparent`). No mar: `Sea` -2, com alfa pré-multiplicado e sem desenhar com a câmera submersa; a bruma, fila do mar + 1; a silhueta da ilha, + 2. Em geral com ZWrite Off; `Quartz` e `WaveRun` são exceções.

### Câmera e pós-processo
- `PrototypeWorld` põe na câmera `SunShafts`, `FarBlur`, `NookShade` e `UnderwaterView`, cada um com um `CommandBuffer`.
- `Assets/Zeldexile/Settings/PosProcessamento.asset` é **gerado** por `PostProcessSetup`: bloom 1,3 com limiar 0,95, tom Neutral, exposição 0,2, saturação 12, contraste 8, vinheta 0,26, mais SMAA. Mude o código, não o arquivo.
- `DisplaySettings.Tune` decide a qualidade: MSAA 8, 4 ou 2 (4 no lugar de 8 acima de 2,6 milhões de pixels), sombra a 150, 120 ou 85 m, luzes por pixel 4, 4 ou 2. A folhagem depende do MSAA.
- `WindowsBuild.UseDirect3D11` deixa o 11 em primeiro; o 12 travou a placa ("Pendências reais", na [Região](../Regiao-Vale-Inicial.md)).

### Custo
Não há meta oficial. A referência é a tabela "Desempenho" da [Região](../Regiao-Vale-Inicial.md): em 26/12/2026, 3,0 a 5,3 ms em 1080p e 5,9 a 9,1 ms em 4K, em uma RTX 4070 Ti. Meça antes e depois, com uma janela só: ordem `medir` em um roteiro de `-zxponto`.

## Receitas

### Superfície nova com shader existente
1. Ache o shader em `SHADERS` e um uso dele com busca por `Zeldexile/<Nome>`.
2. Cor lisa: `Palette`. Móvel: `CampCraft`. Modelo com textura: `PaintedProp`.
3. Crie um material para todas as peças iguais e entregue-o a `RegionAssets.Own` com o dono. Imitar: `HeroChest`.
4. Muitas iguais no vale: `InstancedNature`, não um objeto por peça.

### Shader novo
1. Só se nenhum servir com outra cor, textura ou acabamento.
2. Copie o mais parecido: `Toon` (cor lisa), `PaintedProp` (textura), `House` (matéria), `SoftParticle` (transparente).
3. Opaco: `#pragma surface <Surf> Toon fullforwardshadows addshadow noambient nofog finalcolor:ToonFinal`; `#pragma target 3.0`, ou 4.0 com `ZX_MATTER`.
4. Comece a superfície por `ToonSurf(IN, o)` e só depois mude `o.Albedo`.
5. Se move vértice ou recorta, sombra e contorno precisam do mesmo movimento e do mesmo recorte.
6. Transparente: fila escrita, ZWrite Off, `ZxApplyAtmosphere` na cor (ou multiplique por `1 - ZxFogAmount` se soma luz), e suma perto da câmera.
7. Desenho instanciado: `#pragma multi_compile_instancing` **e** um material salvo em `Resources/Materials` por `RegionSceneBuilder.EnsureMaterials`; sem ele a variante não entra no build.
8. Procure `Shader error` no log do build. `Fallback` esconde o defeito: a peça aparece com luz lisa, não rosa.
9. Registre em `SHADERS`; trecho compartilhado (cginc) também.

### Efeito novo
1. Veja se um da tabela serve com outra cor ou força.
2. Um objeto para todos os usos, criado no primeiro, com método estático de entrada. Imitar: `GroundBlow`.
3. Uma malha dinâmica ou um `ParticleSystem` só, com teto de peças; o mais velho sai.
4. Sombras e sondas desligadas; renderer e `enabled` desligados quando vazio; destrua malha e material em `OnDestroy`.
5. Não rode com `GraphicsDeviceType.Null` (testes em lote).
6. Sem luz própria, multiplique a cor pela luz do lugar, ou ele brilha à noite.
7. Efeito de elemento parte de `ImpactResolver.Resolve`; dano, som e imagem usam o mesmo evento.

### Efeito de câmera novo
Copie `NookShade`: teste `Shader.Find` e `isSupported`, monte o `CommandBuffer` em `OnPreRender`, tire-o e solte tudo em `OnDisable`, e acrescente o componente em `PrototypeWorld`.

### Textura nova
1. Gere por script em `Tools/`, para poder refazer; salve em `Resources`.
2. Confira quem a importa em `Scripts/Editor`: `KayaTextureImport` (heróis), `PaintedTextureImport` (moradores, peixes e quatro criaturas), `TreeTextureImport` (árvores, por nome), `MatterTextureImport`, `MapTextureImport`.
3. Nome fora dessas listas fica com o padrão do Unity, que borra e quadricula: acrescente o nome ao importador certo.
4. Padrão: `CompressedHQ`, `Trilinear`, aniso 8 (4 nas árvores), até 4096. Textura de dado, não de cor: `sRGBTexture = false`.
5. Mudou a regra de um importador? Suba o número de `GetVersion`, ou nada é importado de novo.

### Algo que reage à hora ou ao clima
1. No quadro, leia `var sky = AtmosphereController.Current` e trate o nulo como dia limpo.
2. Noite gradual: `Mathf.InverseLerp(0.24f, -0.06f, sky.SunHeight)`, como em `Buildings` e `Wayside`; não ligue e desligue por hora.
3. Chuva: `sky.RainIntensity` (0 a 1), `sky.IsRaining`; chão molhado: `sky.Wetness`. Junte `Indoors.Cover` se houver teto.
4. Só no shader: use `_ZxSunDir.w`, `_ZxSkyTime` e `_ZxWetness`, multiplicando o molhado por `1 - zxRoom`.
5. Suavize com `Mathf.MoveTowards`. Imitar: `AirMotes` (some à noite, na chuva, sob teto e debaixo d'água).
6. Lua de Sangue: assine `AtmosphereController.BloodMoonRose` e solte a assinatura em `OnDestroy`. Imitar: `RegionWorld`.
7. Em teste e captura, fixe com `AtmosphereController.Set(hora, clima)`.

## Não faça
- Não use Standard, Sprites/Default nem outro shader do Unity em superfície do mundo: ela ignora névoa, cômodo e chuva.
- Não ligue `RenderSettings.fog`.
- Não ponha luz solta com sombra, nem espere que ilumine capim ou água.
- Não dê cor a `WaterSpray.SoftMaterial`: o material é de todos e o argumento só vale se o shader faltar.
- Não mude o alfa 64 que o capim escreve: o `FarBlur` o lê para saber que está perto.
- Não faça fumaça com discos nem fogo com pano: o dono já recusou os dois.
- Não use `line` como nome de variável em HLSL: é palavra reservada e já quebrou o build.
- Não edite `PosProcessamento.asset` à mão nem volte ao Direct3D 12.
- Não use `ZxNoise` ou `ZxHash` para grão visto de perto: o sorteio se repete a cada 50 casas e o grão vira fileira de telha ou tecido. Use um sorteio por inteiros, como `ElderDraw` e `ElderGrain` em `AncientTree.shader`.
- Não prometa DLSS, FSR ou TAA: não existem neste pipeline.
- Não mude `Atmosphere.cginc` ou `ToonLighting.cginc` por causa de uma peça: quase tudo muda junto.

## Conferir
- Testes (Play Mode): `SkyFlowTests`, `RainFlowTests`, `WindFieldTests`, `CaveFlowTests`.
- `python Tools/Biblioteca/biblioteca.py --confere`: falha se um shader não tiver linha.
- Captura: `-zxponto` com um roteiro de `foto` às 10, 17 e 22 h e `tempo Rain`. Por assunto: `-zxvale`, `-zxarvores`, `-zxqueda`, `-zxlago`, `-zxlugares` (cômodos e caverna).
- Olhe: a peça some na névoa junto com o fundo; não brilha à noite; escurece na chuva; não fica clara dentro de casa; o traço não vira mancha de longe; nada cintila com a câmera andando.
- Método completo de avaliação: [skill de render](../../.claude/skills/salceda-stylized-rendering-director/SKILL.md).

## Em aberto
- Contorno: os heróis ganharam lei única (`HeroLine.cginc`, de 29/12/2026, feita por outra sessão enquanto esta ficha era escrita). Moradores, criaturas e cenário ainda calculam a largura cada um do seu jeito.
- Cor de elemento difere entre `Palette.ForElement`, `ImpactCues` e `ElementEchoes` (o raio é amarelo na primeira e violeta nas outras).
- A opção Qualidade do jogador não muda o nível de qualidade do Unity: os testes de `QualitySettings.GetQualityLevel` em `NookShade`, `FarBlur` e `SunShafts` nunca desligam esses efeitos na Média.
- `PaintedTextureImport` cobre bugio, flamirubu, mapinguari e troll; `IpupiaraImport`, o Ipupiara (8192 px, relevo e malha de 32 bits); `goblin_cor.png` tem ajuste próprio só no arquivo meta (bilinear, aniso 4) e as peças de `Models/Props` não têm importador. `KayaTextureImport` e `MapTextureImport` não têm `GetVersion`.
- `AtmosphereController.WeatherChanged` existe, mas ninguém o assina: todos consultam o estado a cada quadro.
- Encontro macio da chama e da fumaça com o cenário (`ZxSoftMeeting`) lê uma textura que `NookShade` já soltou antes das transparências; pela leitura do código ele não age.
- A skill de render é de 23/12/2026 e ainda fala de runas e de 64 shaders; para número e lista vale o código. Força do desfoque e do vento ainda sem comentário do dono.
- O GDD prevê migrar para URP antes do lançamento; sem data.
