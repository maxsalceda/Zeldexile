# Especialista 1: Diretor de arte

Decide se a imagem inteira parece pintada pela mesma mão: a folha de estilo (faixas, tinta de sombra, luz de borda, traço e saturação de cada classe de material), o roteiro de cor por hora e clima, o código de cor de elementos, tiers e raridades, e a cor das telas (HUD, menus, palcos do inventário e da escolha do herói).
Não escreve shader nem ajusta luz: mostra o que diverge, com número e imagem, aponta quem conserta e dá o parecer final de aparência.

Caminhos: partem da raiz do repositório. `Shaders/` = `Zeldexile/Assets/Zeldexile/Resources/Shaders/`. `Scripts/` = `Zeldexile/Assets/Zeldexile/Scripts/`. `Docs/` e `Builds/` = pastas da raiz (`Builds/` fica fora do git). `references/`, `diagnostico/`, `roteiros/` e `scripts/` (minúsculo) = pastas da skill, em `.claude/skills/salceda-stylized-rendering-director/`. Vizinho citado só pelo nome (`6-luz-e-clima.md`) = `references/especialistas/`.

**Sumário.** 1 Missão e limites · 2 O que o jogo tem hoje (2.1 base, 2.2 folha de estilo: retrato e alvo, 2.3 pós, 2.4 roteiro de cor, 2.5 elementos, 2.6 tiers e raridade, 2.7 o que já foi visto em imagem, 2.8 telas) · 3 Regras da casa · 4 Sintoma → causa · 5 Técnicas e receitas · 6 Como capturar · 7 Critérios de aceite · 8 Armadilhas · 9 Quando passar a bola.

**Como ler as marcas.** `[leitura]` li no código ou documento citado. `[conta]` calculei com números lidos. `[suspeita]` hipótese sem prova no executável: abra o arquivo ou a captura antes de agir. `[visto]` abri a imagem citada em `Builds/`. `[medido]` um programa da skill ou o jogo deu o número; "na base de 23/12/2026" quer dizer a primeira medição (`diagnostico/base-2026-12-23.md`).
Números de linha valem para 23/12/2026. Contas de pixel supõem tela de 1080 de altura e campo de visão de 60° (o da câmera do jogo); 5,35 m é a distância padrão dessa câmera, que a roda do mouse leva de 1,2 a 12 m (`Scripts/Runtime/Player/ThirdPersonCamera.cs`).

## 1. Missão e limites

**É deste especialista**
- Manter a folha de estilo (2.2). Este arquivo é a fonte da tinta de sombra e da posição da faixa por material: os vizinhos copiam daqui. Dizer, classe por classe, o que é regra e o que é divergência sem motivo registrado.
- Manter a tabela de cor por elemento (2.5, fonte para `7-efeitos.md`) e a leitura de tiers e raridades (2.6); barrar cor nova que colida com uma já reservada.
- Julgar o roteiro de cor por hora e clima (2.4). As constantes são de `6-luz-e-clima.md`; aqui fica o que cada hora deve parecer.
- Responder pela cor e pela luz das telas: HUD, menus e os palcos do inventário e da escolha do herói (2.8). Herói e roupa mostrados ali têm de ser os do vale. Desenho, regra e texto de interface não são da skill (`SKILL.md`, "Quando usar").
- Ser dono da checagem C5 (coerência de cor entre personagens e ambiente) e dar o parecer de aparência em C2, C3, C4, C6 e C9 de `references/rubrica.md`. C1, C7 e C8 têm outros donos.
- Julgar "parece um mundo só" e "silhueta legível a 50 m" (seção 7).

**Passa para** os outros sete especialistas, pela tabela da seção 9. Confirme que o arquivo existe em `references/especialistas/` antes de mandar alguém para lá.

**Só o dono decide** (leve como pergunta curta, uma decisão por vez; as seis mais urgentes estão em `diagnostico/1-direcao-de-arte.md`)
- A aparência-alvo (2.2, "Alvo"): faixa dura ou sombra macia; quanto de pincelada; quão escura é a noite; o nível de saturação e contraste da imagem final.
- Se a sombra dos personagens é da mesma família da do cenário ou mais quente de propósito.
- Quem tem traço, até que distância e de que cor.
- A cor de cada elemento, de cada tier e de cada raridade, e o que fazer quando colidem.
- Se o herói das telas tem a cor do vale ou uma luz de vitrine própria.
- A paleta de cada região nova, e se e quando o jogo muda de pipeline (muda a base de cor inteira; ver 5.9).

## 2. O que o jogo tem hoje

### 2.1 Base

| Item | Hoje | Fonte |
|---|---|---|
| Pipeline | Built-in, Forward, espaço de cor Gamma, câmera HDR com MSAA 8x em FHD e 4x acima, Direct3D 11 de propósito. O GDD prevê migrar para URP antes do lançamento, sem data; o projeto só declara o pacote `com.unity.postprocessing` 3.5.4 | `Docs/GDD.md` §14 (linha 284), `AGENTS.md`; `Zeldexile/ProjectSettings/ProjectSettings.asset` (`m_ActiveColorSpace: 0`, `m_RenderingPath: 1`); `Zeldexile/ProjectSettings/QualitySettings.asset` (nível Ultra, `antiAliasing: 4`); `Zeldexile/Packages/manifest.json`; câmera das três cenas com `m_HDR: 1` [leitura] |
| Modelo de luz | Duas faixas (luz e sombra) com um segundo degrau fraco; sombra = cor × tinta × ambiente global; sem rampa em textura | `Shaders/ToonLighting.cginc` `LightingToon` [leitura] |
| Variantes | Mundo `LightingToon`; herói `LightingToonTextured` (`Shaders/ToonOutlineTextured.shader`); criatura `LightingCreature` (`Shaders/Goblin.shader`); morador `LightingPerson` (`Shaders/Villager.shader`); capim, água, geleca, andirá, peixe e borboleta têm fórmula própria | [leitura] |
| Luz ambiente | `ZxAmbientFor(normal)` = `_ZxAmbient` × mistura de `_ZxHemiGround` (face para baixo) e `_ZxHemiSky` (face para cima) | `Shaders/Atmosphere.cginc` [leitura] |
| Onde os valores moram | Padrão no bloco `Properties` de cada shader; materiais em `Zeldexile/Assets/Zeldexile/Resources/Materials/` (o do riacho muda as cores do shader); os heróis recebem valores por código em `Scripts/Runtime/Characters/KayaBody.cs` `MaterialOf` e `Scripts/Runtime/Characters/HeroMaterials.cs`. Não existe arquivo central de estilo | [leitura] |

### 2.2 Folha de estilo: retrato de hoje e alvo

Esta seção tem duas partes que não se misturam. O **retrato** descreve os valores lidos no código em 23/12/2026: não aprova nenhum. O **alvo** é o que o dono ainda vai decidir. Quem consertar uma classe conserta para uma regra da seção 3 ou leva a pergunta; ninguém conserta "para o alvo" por conta própria.

**Retrato de hoje.** Número de faixas: duas (luz e sombra) em toda classe que tem faixa. O mundo soma um segundo degrau de 8% acima de N·L 0,6; heróis e criaturas trocam esse degrau por uma variação contínua da luz cheia; capim e borboleta não têm faixa [leitura].
Posição da faixa: intervalo de N·L em que a sombra vira luz (0 = terminador geométrico; positivo = a sombra avança sobre o lado iluminado). Largura em graus [conta]. Matiz da tinta em graus [conta].
Coluna "Traço": resumo para ler a classe. A conta de cada passe e os números por distância têm dono (fonte: `2-shaders.md`, seção 2.4).

| Classe | Onde nasce | Faixa: N·L (largura) | Tinta da sombra (matiz) | Luz de borda | Traço | Saturação e notas |
|---|---|---|---|---|---|---|
| Pele dos heróis | `KayaBody.MaterialOf`, `HeroMaterials.cs` | +0,075 a +0,125 (3°); luz cheia varia 0,92 a 1,05 | (0,75; 0,63; 0,61), quente (desde 29/12/2026, pela referência do dono); normal do ambiente puxada para baixo (`_SkinFill`) | `_RimStrength` 0,06; 45% dela fica na sombra | Liso (0,07; 0,05; 0,06); 0,0052 m na distância de jogo, sem piso nem teto (`HeroLine.cginc`; rosto 0,72, cabelo 0,88); afinado por máscara pintada no vértice (`_OutlineMask`) | Anahí usa o rosto modelado (`ZX_MODELLED_FACE`) |
| Cabelo dos heróis | idem | igual ao corpo: `ZX_HAIR` usa a mesma `LightingToonTextured` | Kaya (0,66; 0,58; 0,72); Anahí (0,66; 0,58; 0,76), 267° | 0,06 | igual | Kaya `_HairTone` (0,158; 0,116; 0,103), sem brilho; Anahí (0,292; 0,234; 0,396), sem brilho, com fios desenhados (`_HairDrawn`: crista `_HairCrest`, linha `_HairLine`). `_HairRing` e `_HairSheen` seguem a câmera, não o sol; desde 29/12/2026 `_SunThread` dá um fio de luz na borda contra o sol. Antes disso o cabelo do Kaya era massa escura sem borda de luz [visto] em `Builds/vis/base/folha-contraluz-kaya.jpg` |
| Pano e couro dos heróis | padrão de `ToonOutlineTextured.shader` + `MaterialOf` | +0,075 a +0,125 (3°) | (0,75; 0,69; 0,66), areia; era lilás até 28/12/2026 | 0,16 (padrão do shader) | igual à pele | Máscaras `teal` e `trim`: verde-azulado ×(0,86; 1,21; 1,12) e 43% do caminho até o ocre (1,0; 0,75; 0,32), em todo material sem `ZX_FACE`, `ZX_HAIR` ou `ZX_FACE_DETAIL` |
| Moradores | `Shaders/Villager.shader` | pano −0,185 a −0,015 (10°); pele −0,365 a +0,205 (33°) | pano (0,68; 0,61; 0,72), 278°; pele ≈ (0,80; 0,66; 0,69), 348° | 0,17 × (0,30 + 0,55·luz) × (0,35 + cor): 30% fica na sombra | Tingido: 55% de cor² × 0,34, tudo × ambiente; 0,0052 m; teto 2,6 px × H/1080; sem piso: 0,9 px a 5,35 m, 0,2 px a 12 m, zero perto de 33 m [conta] | Pele achada pela cor (r−b e r−g); costura quente (0,13; 0,03; 0) |
| Criaturas pintadas (goblin, bugio, flamirubu, mapinguari) | `Shaders/Goblin.shader`, com os padrões do shader | −0,135 a +0,015 (9°); luz cheia 0,90 a 1,05 | (0,66; 0,60; 0,72), 270° | 0,20; 45% dela fica na sombra | Tingido: 45% de cor² × 0,30 × ambiente; 0,0078 m; piso 1,0 px que some; teto 4,2 px × H/1080: 1,4 px a 5,35 m, 0,8 px a 20 m, 0,2 px a 50 m [conta] | Olhos e marcas brilham mais de noite (`_Glow` 0,55) |
| Geleca | `Shaders/Slime.shader` | macia, −0,10 a +0,10 (11°), e só move metade da luz direta: ambiente × 0,62 + sol × (0,28 + 0,52·faixa) | não tem tinta | borda 0,30 entre a cor do horizonte e a do sol; contra o sol o corpo acende (× 0,35) | (0,03; 0,21; 0,28) misturado 35% com `_Deep` × 0,5, × ambiente e sol; 0,011 m preso entre 1,4 e 4,5 px | `_Color` (0,42; 0,93; 0,80), `_Deep` (0,05; 0,44; 0,56) |
| Andirá, peixes, borboletas | `Shaders/Andira.shader`, `Fish.shader`, `Butterfly.shader` | andirá −0,10 a +0,04 (8°); peixe −0,20 a +0,42 (36°) com a luz levantada; borboleta sem N·L | andirá: fixa no código, (0,80; 0,78; 0,98), 246°; peixe e borboleta: só ambiente × 0,78 e × 0,62 | andirá e peixe têm borda própria | andirá: 0,0035 m, de 0 a 2,4 px × H/1080; peixe e borboleta não têm | sem `_ShadowTint`; ver `4-criaturas.md` |
| Objetos e peças soltas | `Shaders/Toon.shader`, `ToonOutline.shader` | −0,02 a +0,05 (4°) | (0,55; 0,60; 0,82), 229°, azul | desligada em `Toon`; (1; 1; 1; 0,35) em `ToonOutline`, só do lado de luz | `ToonOutline`: 0,022 m em metros do mundo: 3,9 px a 5,35 m, 0,4 px a 50 m [conta]. Quem usa: `Palette.Outlined` (bonecos de bloco da ilha em `CharacterRig.cs`, `ModelLibrary.cs`, flechas e armas arremessadas em `Projectile.cs`) | Molhado escurece até ×0,68 |
| Natureza do vale (copa, casca, pedra, fruto) | `Shaders/Foliage.shader`, `FoliageSurface.cginc`, material `Folhagem.mat` | folha e casca comum: −0,02 a +0,08 (6°), com o N·L de cada folha deslocado (`zxTurn`); pedra (`o.Alpha` 0,22): −0,11 a +0,35 (27°); casca da árvore grande (0,45) e fruto (0,15) também largos | (0,55; 0,60; 0,82) inteira na folha; levada ao cinza (0,64; 0,65; 0,70) em 66% na pedra, 47% na casca grande e 72% no fruto [conta] | desligada | Copa, arbusto e pedra sem traço (`kind.Outline = false` em `Scripts/Runtime/Gameplay/RegionWorld.cs`). As famílias `tronco`, `toco` e `ponte` **têm** traço de `Shaders/FoliageOutline.shader`: 0,03 m em metros do mundo, cor (0,10; 0,11; 0,09), até 70 m (ponte, 90 m). Folha recortada por cobertura (`AlphaToMask`) | Copa pintada em massas: lado de sol ×(1,10; 1,03; 0,80), fundo ×(0,62; 0,79; 0,88); dessatura 16%; tem emissão de contraluz |
| Capim | `Shaders/Grass.shader` | sem N·L: mistura sombra e sol pela sombra de nuvem e pela sombra projetada | (0,55; 0,60; 0,82) × ambiente | não tem | não tem | `_BaseColor` (0,22; 0,42; 0,16) → `_TipColor` (0,55; 0,76; 0,32) |
| Terreno, trilha, caverna | `Shaders/Terrain.shader`, `Trail.shader`, `Cave.shader` | −0,02 a +0,32 (20°) no vale. Só na ilha de protótipo (`-ilha`) `FacetedTerrain.Build` grava `_BandSoftness` 0,44 (`Scripts/Runtime/World/Terrain/FacetedTerrain.cs`, linha 26) | (0,58; 0,64; 0,86), 227° | desligada | não tem | |
| Água | `Shaders/Water.shader`, `Stream.shader`, `Waterfall.shader` | lago: degrau seco, 0 a 0,04 sobre normal facetada; riacho: −0,23 a +0,20; queda: −0,35 a +0,55 | lago e riacho (0,70; 0,76; 0,92), 224°, mais clara que as outras; a queda não tem tinta (ambiente × (0,80; 0,88; 0,97)) | não tem | não tem | Lago: `_Shallow` (0,38; 0,80; 0,86), `_Deep` (0,10; 0,34; 0,60), reflete as cores do céu. Riacho (`Riacho.mat`): (0,42; 0,84; 0,86) e (0,14; 0,50; 0,70). Queda: `_Deep` (0,14; 0,45; 0,56), `_Clear` (0,48; 0,83; 0,87), cores fixas × luz da hora |
| Arquitetura | `Shaders/House.shader`, `Camp.shader`, `Bridge.shader`, `Sundial.shader`, `GatheredGoods.shader` | −0,02 a +0,115…+0,17 (8° a 11°) com `o.Alpha` 1; `House`, `Camp` e `Sundial` baixam `o.Alpha` em partes | de (0,60; 0,65; 0,79) a (0,64; 0,65; 0,80), 223° a 236°, menos saturada que a do mato | morna e fraca: cerca de (1; 0,87; 0,62), força 0,05 a 0,07 | não tem | Especular 0,01 a 0,025 |
| Equipamento de viagem | `Shaders/TravelGear.shader`, `TravelGearInk.shader` | 0,10 de maciez | (0,66; 0,60; 0,78), 260° | (0,96; 0,88; 0,72), 0,12 | `Ink`: (0,07; 0,05; 0,06), a mesma lei dos heróis (`HeroLine.cginc`) | Segue a família dos personagens |
| Efeitos | `Scripts/Runtime/Combat/ImpactCues.cs`, `Scripts/Runtime/World/ElementEchoes.cs`, `Scripts/Runtime/World/Effects.cs` | não se aplica | não se aplica | não se aplica | não tem | Riscos de tinta sólida e curta duração; cores na tabela 2.5. Vários não recebem névoa [suspeita]; quem sabe é `7-efeitos.md` |

Outras tintas de fábrica, fora das classes acima [leitura]: `Horizon.shader` (0,51; 0,59; 0,83), maciez 0,16; `WaterLily.shader` (0,59; 0,67; 0,82), 0,11; `Sail.shader` (0,70; 0,66; 0,80), 0,12; `TrialCoffer.shader` (0,64; 0,69; 0,80), 0,19; `TrialShrine.shader` (0,65; 0,69; 0,78), 0,18; `HeroEye.shader` (0,70; 0,62; 0,72).

**Divergências que o retrato mostra**
- **Três famílias de sombra.** Cenário entre 219° e 236° (azul); pano de morador e criatura entre 260° e 288° (lilás); heróis quentes desde 29/12/2026 (pano areia, pele alaranjada), pela referência do dono; pele de morador perto de 348° (rosa). A luminância das tintas é parecida (0,59 a 0,68), então a diferença é de matiz, não de profundidade [conta]. A pele quente tem motivo registrado (`Docs/Personagem-Kaya.md`, linha 89: o pescoço não pode ficar roxo ao lado do rosto); o lilás de moradores e criaturas não tem. A medida larga de C5 não serve para acusar isso (seção 7); a diferença aparece de perto (2.7).
- **Faixa em quatro posições.** Herói em +0,10 (mais sombra), criatura em −0,06, morador em −0,10, mundo de −0,02 em diante. Sob a mesma luz, o herói tem mais área em sombra que o morador ao lado [conta]. O valor do herói tem motivo (o comentário em `MaterialOf` fala em dentes do mapa de sombra quando a luz raspa); os outros não registram.
- **Maciez de 4° a 36°.** A pele do morador (33°) e a pedra (27°) são quase um degradê; herói, folha e pano do mundo são faixa dura. A pedra macia e a folha dura têm motivo no comentário de `ToonLighting.cginc`; a pele macia do morador não registra.
- **Luz de borda de 0,06 a 0,20, com duas regras.** No mundo ela só existe do lado de luz; herói e criatura deixam 45% dela na sombra, o morador 30% [leitura].
- **Traço sem lei única.** São nove passes de casco (`Cull Front`) com oito contas diferentes [leitura; conferido nos nove shaders em 23/12/2026; em 29/12 os heróis ganharam lei própria, comum ao corpo e ao equipamento]; a lista e os números por distância ficam em `2-shaders.md`, seção 2.4. Para a direção de arte importam três comportamentos: herói e equipamento presos entre 1,2 e 3 px crus (não afinam ao longe e não crescem com a janela); criatura, morador e andirá proporcionais à janela e sumindo ao longe (cada um num ponto); mundo em metros (`ToonOutline`, `FoliageOutline`) ou sem traço. A geleca fica presa em pixel cru.

**Alvo: ainda não existe.** Nenhum conjunto de capturas foi aprovado pelo dono como referência. Até lá, os critérios de C2, C3 e C5 só podem dizer "não piorar e resolver o pedido" (`SKILL.md`, "Não invente meta"). O alvo depende destas decisões, todas abertas em 23/12/2026:

| Eixo | Retrato de hoje | O alvo fixaria | Decisão do dono em aberto (onde está a pergunta) |
|---|---|---|---|
| Tinta de sombra | duas famílias sem motivo, mais a pele quente com motivo | uma tinta por família, com poucas famílias | personagem com a sombra do cenário ou mais quente: pergunta 1 de `diagnostico/1-direcao-de-arte.md` |
| Rosto | três regimes de sombra (fonte: `3-personagens.md`, seção 2.3); faixa em quatro posições | um regime, ou dois com motivo escrito | corte seco ou passagem macia: `diagnostico/3-personagens.md` |
| Luz de borda na sombra | mundo 0%, morador 30%, herói e criatura 45% | uma regra: recorte de luz na sombra vale ou não | borda clara no cabelo contra o sol: `diagnostico/3-personagens.md` |
| Traço | oito contas | quem tem, até que distância, de que cor (5.7) | sumir ao longe ou continuar visível: pergunta 2 |
| Noite | personagem com luz própria, mundo sem | um piso de luz comum (5.8) | quão escura, e se o personagem pode ficar mais claro: `diagnostico/6-luz-e-clima.md` |
| Saturação final | pós +12 e +8; às 10 h o mundo é mais vivo que o herói | um nível aprovado em capturas | pergunta 5 |
| Cor funcional | raio com três cores; duas paletas de tier | uma tabela por significado (5.5, 5.6) | perguntas 3 e 4 |
| Telas | palcos com luz fixa das 11 h e sem pós (2.8) | a cor do vale, ou vitrine declarada | pergunta 6 |
| Paleta por região | sem mecanismo: só a escala da névoa muda | parâmetros por região | paleta de cada região: só quando houver a segunda |

### 2.3 Pós-processamento

Valores e conversão têm dono (fonte: `6-luz-e-clima.md`, seções 2.11 e 5.8); aqui fica o que muda no julgamento da cor.

| Efeito | Valor | Consequência para a cor |
|---|---|---|
| Gradação | Modo HDR, tonemapper Neutral, `postExposure` +0,2, saturação +12, contraste +8, temperatura +3 | O jogo aviva o que a textura traz; pinte mais cinza do que quer ver |
| Bloom | intensidade 1,3, limiar 0,95, joelho 0,6, teto 2,8, difusão 7 | O limiar não é um degrau em 0,95. O pacote converte limiar e teto com `Mathf.GammaToLinearSpace` (`Bloom.cs`, linhas 171 a 176) e o filtro compara com o quadro ainda codificado (`Bloom.shader`, `Prefilter`, sem conversão) [leitura]. Na prática 0,95 vale 0,89, o joelho faz o brilho entrar desde 0,36 e o teto 2,8 vira perto de 9,6 [conta; acima de 1 com expoente 2,2, curva do motor não conferida]. Tudo o que é claro alimenta um pouco o bloom; se dá halo visível, [suspeita] |
| Vinheta e AA | vinheta 0,26 / 0,45; SMAA sobre o MSAA | |

Fonte dos valores: `Scripts/Editor/PostProcessSetup.cs` (linhas 41 a 58) e o perfil gerado, `Zeldexile/Assets/Zeldexile/Settings/PosProcessamento.asset`, que confere com ele [leitura]. `Bloom.cs` e `Bloom.shader` estão em `Zeldexile/Library/PackageCache/com.unity.postprocessing@141166b789e3/PostProcessing/`. Não há oclusão de ambiente, exposição automática nem perfil por hora, clima ou região: a exposição é fixa. Os palcos do menu e do inventário não passam por nada disso (2.8).

### 2.4 Roteiro de cor por hora e clima

As constantes e a tabela completa por hora têm dono (fonte: `6-luz-e-clima.md`, seções 2.2 e 2.5); a tabela abaixo é o recorte de cor que este arquivo usa para julgar C5 e C6 e tem de bater com a de lá. Tudo sai de `Scripts/Runtime/World/Atmosphere/AtmosphereController.cs`, função `Apply`, que publica os globais `_Zx*` a cada quadro. Os números são [conta]: as fórmulas foram refeitas fora do projeto com as constantes lidas, na escala de névoa do vale (`FogDistanceScale = 3.4` em `RegionWorld.cs`). Se uma constante mudar, a tabela envelhece: refaça.

| Hora, clima | Luz direta (cor × intensidade) | Força da sombra | Ambiente `_ZxAmbient` | Sombra virada para cima / para baixo | Horizonte | Névoa: cor; início a fim; densidade | Véu aéreo: cor; força |
|---|---|---|---|---|---|---|---|
| 06:12 limpo (aurora) | (0,82; 0,60; 0,45) | 0,42 | (0,87; 0,77; 0,91) | (0,80; 0,72; 1,00) / (0,98; 0,71; 0,73) | (0,98; 0,65; 0,52) | (0,65; 0,47; 0,51); 128 a 952 m; 0,70 | (0,56; 0,38; 0,59); 0,69 |
| 10:00 a 12:00 limpo (dia) | (1,06; 1,04; 0,99) | 0,91 | (1; 1; 1) | (0,82; 0,95; 1,13) / (0,97; 0,97; 0,82) | (0,68; 0,88; 0,99) | (0,53; 0,75; 0,93); 202 a 952 m; 0,59 | (0,30; 0,51; 0,82); 0,69 |
| 17:48 limpo (poente) | (0,82; 0,53; 0,35) | 0,42 | (0,87; 0,77; 0,91) | (0,80; 0,72; 1,00) / (0,98; 0,71; 0,73) | (1,00; 0,55; 0,31) | (0,66; 0,42; 0,39); 128 a 952 m; 0,70 | (0,56; 0,38; 0,59); 0,69 |
| 18:18 limpo (sem luz direta) | (0,60; 0,42; 0,32), anulada pela chave 0 | 0,00 | (0,80; 0,74; 0,89) | (0,73; 0,69; 0,98) / (0,89; 0,68; 0,74) | (0,87; 0,51; 0,33) | (0,59; 0,38; 0,38); 133 a 952 m; 0,69 | (0,53; 0,38; 0,59); 0,69 |
| 23:00 limpo (noite) | (0,33; 0,40; 0,52) | 0,84 | (0,46; 0,58; 0,81) | (0,37; 0,54; 0,88) / (0,44; 0,53; 0,79) | (0,17; 0,27; 0,47) | (0,13; 0,21; 0,40); 202 a 952 m; 0,59 | (0,10; 0,19; 0,41); 0,69 |
| 12:00 nublado | (0,87; 0,86; 0,84) | 0,72 | (0,91; 0,91; 0,91) | (0,75; 0,86; 1,03) / (0,88; 0,88; 0,74) | (0,65; 0,81; 0,91) | (0,54; 0,71; 0,85); 159 a 782 m; 0,72 | (0,38; 0,58; 0,84); 0,51 |
| 12:00 chuva | (0,64; 0,65; 0,66) | 0,49 | (0,79; 0,79; 0,79) | (0,65; 0,75; 0,89) / (0,77; 0,77; 0,64) | (0,61; 0,72; 0,82) | (0,55; 0,65; 0,76); 72 a 510 m; 0,87 | (0,45; 0,61; 0,82); 0,30 |
| 12:00 tempestade | (0,59; 0,61; 0,62) | 0,44 | (0,76; 0,76; 0,76) | (0,63; 0,73; 0,86) / (0,74; 0,74; 0,62) | (0,61; 0,71; 0,79) | (0,55; 0,64; 0,73); 52 a 408 m; 0,91 | (0,46; 0,62; 0,81); 0,25 |
| 17:48 chuva | (0,49; 0,41; 0,37) | 0,23 | (0,68; 0,61; 0,72) | (0,63; 0,57; 0,79) / (0,77; 0,56; 0,58) | (0,61; 0,54; 0,53) | (0,51; 0,48; 0,50); 64 a 510 m; 0,91 | (0,48; 0,49; 0,62); 0,30 |
| 23:00 chuva | (0,25; 0,28; 0,34) | 0,45 | (0,36; 0,46; 0,64) | (0,29; 0,43; 0,69) / (0,35; 0,42; 0,62) | (0,18; 0,22; 0,30) | (0,16; 0,20; 0,26); 72 a 510 m; 0,87 | (0,14; 0,20; 0,36); 0,30 |
| 23:00 tempestade | (0,24; 0,27; 0,32) | 0,40 | (0,35; 0,44; 0,62) | (0,28; 0,42; 0,67) / (0,33; 0,41; 0,60) | (0,18; 0,22; 0,27) | (0,16; 0,20; 0,25); 52 a 408 m; 0,91 | (0,14; 0,20; 0,34); 0,25 |

Exposição: igual em todas as linhas (`postExposure` +0,2). A cor de sombra de uma superfície é: cor da textura × tinta da classe (2.2) × a coluna "sombra virada para…".
A faixa de luz entra multiplicada pela chave `_ZxKeyLight.x` (chega ao shader por `ZxCloudShadow` em `o.Gloss`): 1 de dia, 0,46 às 06:12 e às 17:48, 0,14 às 06:00 e às 18:00, 0 às 18:18 e 0,92 de noite [conta]. Com chave 0,46, a face iluminada é 46% luz e 54% sombra (`lerp(shadowSide, litSide, lit)` em `LightingToon`).

O que tirar da tabela:
- De dia o par é luz quase branca e morna contra sombra azulada nas faces viradas para cima e amarelada nas viradas para baixo. É a base de "sombra fria, luz quente" que as tintas do cenário seguem. Aurora e poente não são espelho: o poente é mais laranja (as cores de borda mudam conforme o sol está a leste ou a oeste).
- Das 18:12 às 18:37 e das 5:23 às 5:48 não há luz direta (fonte: `6-luz-e-clima.md`, seção 2.2): a chave `key = sunBeam + moonBeam * 0.92f` é zero enquanto a altura do sol fica entre −0,16 e −0,05 [conta: 18:11,5 a 18:36,8 e 5:23,2 a 5:48,5, cerca de 25 min; o arredondamento é o do dono]. Tudo vira "lado de sombra", a faixa some e a imagem depende só de tinta × ambiente. É a hora em que tintas divergentes mais aparecem. De noite a lua é uma luz azul com sombra forte (0,84), não um escuro uniforme.
- Chuva e tempestade tiram a cor da luz, baixam o ambiente para 0,79 e 0,76 e trazem o início da névoa de 202 m para 72 m e 52 m. A sombra projetada também enfraquece: ela passa pelo degrau `smoothstep(0.35, 0.65, atten)` e `atten` nunca desce de 1 − força da sombra. No mundo, quem está na sombra do sol ainda recebe 54% da faixa de luz na chuva, 78% na tempestade e 85% na aurora e no poente limpos; às 17:48 com chuva (força 0,23) a sombra projetada some; com força de 0,65 para cima ela é total (dia limpo, nublado, noite limpa) [conta]. Herói, criatura e morador têm degrau próprio.
- No jogo o clima muda aos poucos: aproximação com constante de 12 s (63% em 12 s, 95% em uns 36 s) [conta]; o chão molha em 20 s e seca em 90 s [leitura]. As capturas aplicam hora e clima de uma vez. O jogo abre às 9 h com céu limpo (`startHour = 9`).

### 2.5 Cor dos elementos (como está)

Esta tabela é a fonte; `7-efeitos.md` (seção 2.3) traz as mesmas cores e cuida da implementação.

| Elemento (runa) | `Palette.ForElement` (projétil e número de dano) | Faísca de impacto: borda / miolo | Rastro no mundo | Outros usos |
|---|---|---|---|---|
| Fogo (Brasa) | (1; 0,45; 0,10) | (1; 0,20; 0,034) / (1; 0,83; 0,20) | brasa (1; 0,26; 0,055) | queimadura do goblin (1,0; 0,34; 0,06); `Palette.BurningGrass` (0,95; 0,45; 0,12); luz da fogueira (1; 0,52; 0,19) em `CampfireLook.cs`; a rampa da chama não foi lida aqui |
| Gelo (Geada) | (0,60; 0,90; 1) | (0,18; 0,64; 1) / quase branco | geada (0,22; 0,71; 1) | congelado do goblin (0,62; 0,82; 0,95); `Palette.Ice` (0,78; 0,92; 1) |
| Raio (Faísca) | (1; 0,95; 0,40) **amarelo** | (0,66; 0,38; 1) **violeta** / (1; 0,94; 0,57) | violeta (0,53; 0,29; 1) + ouro (1; 0,94; 0,39) | relâmpago da tempestade **azul-branco**: de (0,38; 0,76; 1,0) a (1,02; 1,05; 1,13) em `Shaders/StormBolt.shader`; `Palette.MetalPowered` (1; 0,95; 0,45) |
| Vento (Lufada) | (0,85; 1; 0,90) quase branco | (0,17; 0,88; 0,63) verde-menta | menta (0,34; 1; 0,84), folha (0,78; 0,99; 0,42) | |

Fontes [leitura]: `Scripts/Runtime/World/Palette.cs` (linhas 39 a 49), `Scripts/Runtime/Combat/Projectile.cs`, `Scripts/Runtime/UI/GameHud.cs` (linha 121), `Scripts/Runtime/Combat/ImpactCues.cs` (linhas 116 a 127), `Scripts/Runtime/World/ElementEchoes.cs` (linhas 27 a 29, 57 e 61), `Scripts/Runtime/Characters/BladeRibbon.cs`.

Conflitos:
- Raio tem três cores (amarelo no projétil e no número, violeta na faísca e no rastro, azul-branco no céu). Vento é quase branco no projétil e menta no resto.
- O golpe comum usa (1; 0,45; 0,09), o mesmo laranja do projétil de fogo [leitura em `ImpactCues.cs`, linha 122].
- `Effects.Flash` escolhe o desenho do raio por **igualdade exata** de cor com `Palette.ForElement(Element.Lightning)` (`Effects.cs`, linha 17) [leitura]. Os dois chamadores do raio (`Scripts/Runtime/World/Atmosphere/WeatherEffects.cs` e `Scripts/Runtime/World/WaterVolume.cs`) passam essa mesma chamada, então mudar a cor na paleta não quebra o formato; quebra quando alguém passar outro amarelo, que cai no desenho de poeira. Os ecos de raio ignoram a cor recebida: sempre violeta e ouro.
- Outras cores na mesma faixa: guarda (0,48; 0,67; 0,95), guarda perfeita (0,06; 0,90; 1), tecnologia ancestral ativa (0,35; 0,95; 1) e dormente (1; 0,55; 0,15), fita da lâmina (0,45; 0,88; 1). Ciano e laranja estão sobrecarregados.

### 2.6 Cor dos tiers e das raridades

A ordem é vermelho → azul → preto → prata (`Docs/Biblia-de-Design.md` linha 242; `Docs/Lore.md` linha 111: cada retorno traz mais lua e menos criatura). Os valores de tinta têm dono (fonte: `4-criaturas.md`, seção 2.1); aqui fica a leitura de cor.

| Bicho | Vermelho (base) | Azul | Preto | Prata | Fonte |
|---|---|---|---|---|---|
| Goblin, `_SkinTint` | sem tinta: a pele verde-oliva da textura | (0,24; 0,50; 0,66; 0,80) | (0,27; 0,22; 0,31; 0,88) | (0,74; 0,80; 0,90; 0,86) | `Scripts/Runtime/Characters/GoblinActor.cs` `Dye`; o arqueiro é "o branco" em qualquer tier: (0,80; 0,79; 0,76; 0,94) |
| Bugio | sem tinta | os mesmos valores do goblin | idem | idem | `Scripts/Runtime/Characters/BugioActor.cs` `Dye` |
| Flamirubu | sem tinta | (0,20; 0,55; 0,74; 0,92) | (0,21; 0,25; 0,30; 0,96) | (0,67; 0,96; 0,93; 0,97) | `Scripts/Runtime/Characters/FlamirubuActor.cs` |
| Geleca: claro / fundo | (0,42; 0,93; 0,80) / (0,05; 0,44; 0,56) | (0,45; 0,76; 0,99) / (0,08; 0,25; 0,68) | (0,34; 0,54; 0,62) / (0,04; 0,11; 0,19) | (0,88; 0,97; 0,97) / (0,44; 0,64; 0,72) | `Scripts/Runtime/Characters/GelecaActor.cs` `Dye` |
| `Palette.ForTier` | (0,78; 0,26; 0,20) | (0,25; 0,45; 0,85) | (0,16; 0,14; 0,18) | (0,78; 0,80; 0,86) | pinta o Cascudo da ilha (75% na pele, `CharacterRig.RigStyle.ForTier`) **e a barra de vida de todo inimigo comum** (`Scripts/Runtime/UI/GameHud.cs`, linha 888) |
| Mapinguari | único, sem tier | | | | `Scripts/Runtime/Characters/MapinguariActor.cs` não tem `Dye`; `Docs/GDD.md` linha 131 |

Como a tinta entra [leitura em `Goblin.shader`]: o shader mede o tom da textura contra constantes da pele do goblin (`1.84` e `(1.04, 1.087, 0.433)`) e troca a cor só na faixa de alfa da pele. Consequências:
- O tier base é a cor natural da espécie, e isso é intenção registrada: os comentários de cada `Dye` e o GDD §8 dão os nomes (goblin: oliva, azul de rio, carvão, prata de lua). O que colide é o resto: a barra de vida do tier base é vermelha sobre um bicho oliva, e o arqueiro branco vizinha a prata.
- As constantes são do goblin. O Bugio usa as tintas do goblin sem compensação e o resultado não lê como a cor do nome: em `Builds/zb/bugio/bugio-tiers.png` (19/12) os quatro bugios são malva-rosado, vinho escuro, cinza-ardósia e o ruivo de base, e nenhum é azul [visto]. O Flamirubu compensa nos valores (o comentário do `Dye` diz que as cores puxam para o verde para cancelar o rosa da textura) e em `Builds/Windows/flamirubu/mod-tiers.png` (23/12) o azul dele é azul, o prata é branco-lilás e o preto é roxo-escuro [visto]. Qual tinta é qual bugio, e a receita, estão em `4-criaturas.md` (receita T1).
- Existem duas paletas de tier (a de `Palette.ForTier` e a de cada `Dye`) e elas aparecem juntas na tela: barra e corpo.

Raridade dos itens (`Scripts/Runtime/World/ClothingArt.cs`, `LootBeam.ColorOf`; tabela do GDD §9b) [leitura]: Comum (232, 228, 214), Mágico (120, 190, 255), Raro (255, 220, 96), Único (255, 136, 56). O azul de Mágico vizinha o tier azul e o gelo; o amarelo de Raro vizinha o raio; o laranja de Único vizinha o fogo.

### 2.7 O que já foi visto em imagem

Capturas de 19 a 23/12/2026, todas [visto]. As anteriores a 23/12 servem de pista, não de prova do estado atual.
- `Builds/Windows/shot-vale.png` (23/12, 9 h, céu limpo, Kaya): herói com traço escuro contínuo; árvores, capim e tenda sem traço; copas e capim muito saturados; a camisa branca é a mancha mais clara abaixo do céu e o herói se separa bem do capim. Ampliando o pomar (x 940 a 1140, y 270 a 330), quatro ou cinco copas saem em xadrez de 1 pixel, claro e escuro, ao lado de copas limpas. É padrão parado: `-zxestavel` e `cintilacao.py` não acusam; `xadrez.py` acusa. [medido] em 23/12 com os padrões do programa (`--degrau 0.06 --lado 9 --limiar 0.10`): 0,35% da faixa do pomar (`--regiao pomar=0,230,1600,340`, em pixels da foto de 1600 × 900) e 0,12% da tela inteira (que inclui o texto da HUD); a janela mais pontilhada tem 27% de pontos soltos, em x 1150, y 319. A causa (faixa de troca de versão recortada por ruído fixo na tela) é [suspeita] forte; o dono do defeito é `5-ambiente.md` (C1).
- `Builds/vis/base/folha-cor-kaya.jpg` (23/12, as 16 fotos do roteiro de cor): o herói muda de tom junto com o mundo (camisa rosada no poente, azulada de noite); às 10 h capim e copas são bem mais vivos que ele; com chuva às 06:12 e às 17:48 o caminho de terra quase some no primeiro plano e quem segura a leitura são a camisa e a fogueira. `Builds/vis/base/folha-contraluz-kaya.jpg` (23/12, 17 h): com o sol por trás o cabelo é massa escura sem borda e a camisa fica lilás uniforme.
- `Builds/ValeBench/final/cam-tarde/m-retrato-tarde-bento-chega-24.png` (22/12): no mesmo quadro, a sombra da camisa do herói é lilás, a do capim é verde-petróleo, o rosto do morador tem sombra macia e quente e a nuca do herói tem faixa dura rosada; o traço do herói é preto e o do morador é fino e tingido.
- `Builds/itens/goblin-tiers.png` (19/12): de dia e de perto os quatro tiers do goblin se distinguem (verde-oliva, azul, roxo-carvão, branco-prata); o mastro com bola de espinhos em primeiro plano não tem traço. Bugio e flamirubu: 2.6. `Builds/itens/goblin-noite.png` (19/12): o goblin aparece mais claro e mais quente que o capim atrás dele, e há riscos de chuva no alto do quadro.
- `Builds/ValeBench/final/a_vale/m-feira-tarde.png` e `m-feira-noite.png` (22/12): no poente o céu é rosa-violeta claro e o chão verde-petróleo escuro; de noite o chão continua legível e os lampiões são pontos quentes, sem preto esmagado.
- `Builds/itens/queda-chuva.png` (19/12): na chuva a pedra e o mato perdem cor e a água da queda continua ciano forte.
- `Builds/Windows/hud/hud-2.png` (19/12, herói antigo): o projétil de runa aparece como uma bolinha amarela chapada sobre o capim, perto do centro do quadro.

### 2.8 Telas: HUD, menus e palcos

O que se sabe, por [leitura] salvo marca em contrário:
- **Escolha do herói** (`Scripts/Runtime/UI/HeroStage.cs`, desenhada por `ExzelTitle.cs`): câmera criada por código com `allowHDR = false` (linha 216), alvo próprio `ARGB32` com MSAA 4 (linha 275), fundo liso (0,03; 0,07; 0,10) e nenhum `PostProcessLayer`. Com a página aberta os globais ficam fixos (`Dusk`, linhas 55 a 62): ambiente 1, dia cheio, 11 h, sem névoa nem nuvem. Duas luzes direcionais só dela (linhas 73 a 77): "Luz da tarde" (1; 0,965; 0,89) × 1,03, com sombra suave de força 0,75, e "Luz do rio" (0,34; 0,80; 0,86) × 0,42, por trás, um recorte ciano que o vale não dá. O herói não escolhido é multiplicado por (0,40; 0,50; 0,60) (`ExzelTitle.cs`, linha 632).
- **Inventário** (`Scripts/Runtime/UI/GearStudio.cs`): `allowHDR = false` (linha 47); herói numa textura de 640 × 1498 com MSAA 4 (linha 57) e ícones com MSAA 8 (linha 160); fundo (35, 62, 70) em 8 bits; globais fixos a cada foto (linhas 186 a 195: ambiente 1, dia, 11 h, molhado 0) e uma luz só dele, (1; 0,985; 0,95) × 1,02 (linhas 197 e 198). O herói do inventário está sempre seco, às 11 h e com céu limpo, seja qual for a hora do vale.
- **HUD e abertura**: desenhadas em `OnGUI` (`GameHud.cs`, linha 283; `ExzelTitle.cs`, linha 500). Que isso fique fora do bloom e da gradação é [suspeita]: confira no RenderDoc. As cenas `Abertura.unity` e `Showcase.unity` não têm volume de pós (fonte: `6-luz-e-clima.md`, seção 2.11).
- **Cor funcional na HUD**: barra de vida do inimigo com `Palette.ForTier` (`GameHud.cs`, linha 888), número de dano com `Palette.ForElement` (linha 121), cartões de raridade (2.6).
- [visto] `Builds/anahi/fotos-finais/1-escolha.png` (23/12): Anahí escolhida, com camisa branca e calça vermelho-tijolo cheias; Kaya, não escolhido, escurecido e azulado; fundo pintado azul-petróleo com pontos de luz. `Builds/Windows/raridade/eq-1.png` (22/12): Kaya sobre fundo petróleo liso, camisa branca quase sem sombra, moldura bronze sobre ardósia. `Builds/Windows/shot-vale.png` (23/12): HUD em painéis ardósia com filete dourado, orbe vermelho e orbe azul, ícones de runa em laranja, branco-azulado, amarelo e verde-água.
- [medido] pista, não prova (executáveis e luzes diferentes): `paleta.py` na camisa do Kaya dá dominante `#fffdee` com y95 1,00 no inventário (`eq-1.png`, caixa 150,340,215,420) e `#e0ddd2` com y50 0,86 no vale às 9 h (`shot-vale.png`, caixa 692,507,738,560). No palco o branco bate no teto.

O que falta checar:
- O mesmo herói, com a mesma roupa, nas três telas e no mesmo executável: esse trio não existe em `Builds/`. Captura e medida na seção 6, com Kaya e com Anahí.
- O vale de noite e na chuva contra o inventário, que é sempre 11 h e seco: se a diferença é de propósito, só o dono diz (pergunta 6 do diagnóstico).
- Se a HUD passa pelo pós; se orbes, ícones de runa, barra de tier e cartões de raridade usam as cores de 2.5 e 2.6; se o texto se lê sobre o vale de noite, na chuva e contra o céu claro.
- Critério: `references/rubrica.md` (C5) não cobre telas. Até cobrir, vale: a mesma peça com a mesma cor dominante nas três telas, ou a diferença declarada como escolha do dono.

## 3. Regras da casa

| Regra | Fonte | Por quê |
|---|---|---|
| Low-poly pintado com toon em faixas; pintura com pincelada visível, sombras suaves e contorno fino | `Docs/GDD.md` §13 (linha 259); `Docs/Biblia-de-Design.md` (linha 492) | A arte serve à leitura à distância (Bíblia, linha 488) |
| Silhueta primeiro: inimigo, morador e item identificáveis em sombra pura a 50 m | Bíblia (linha 496); GDD (linha 259) | O jogador decide de longe se luta, desvia ou pega |
| Código de cor funcional: metal brilha, madeira é fosca, explosivo é vermelho, coletável tem brilho sutil, tecnologia ancestral é ciano (ativa) ou laranja (dormente), tier de inimigo se lê pela cor | Bíblia (linhas 495, 497 e 242); GDD (linhas 259 e 260) | A cor informa antes do texto |
| A corrupção do jogo é a ferrugem lunar: crosta vermelho-ferrugem com veios prateados | `Docs/Lore.md` (linha 90); item `lasca_ferrugem` em `Scripts/Domain/Materials.cs` (linha 113) | É a lore própria. O roxo-magenta da linha 495 da Bíblia descreve o jogo de origem, não este |
| Paleta própria por região; névoa de distância separa planos | Bíblia (linhas 493 e 494) | Orientação e sensação de viagem. Só existe uma região hoje |
| Sombra da pele quente no corpo todo | `Docs/Personagem-Kaya.md` (linha 89); `_SkinFill` em `MaterialOf` | O pescoço não pode ficar roxo ao lado do rosto |
| A cor da roupa serve à leitura de longe: couro mais fundo que a pele, perneira mais escura que o gibão | `Docs/Personagem-Kaya.md` (linha 139) | A vinte metros, couro cor de mel sobre calça clara parecia pele |
| Pinte a textura mais cinza do que quer ver | `Docs/Personagem-Kaya.md` (linha 213) | O pós aviva as cores (2.3) |
| Árvores, arbustos e pedras sem traço | comentário e `kind.Outline = false` em `RegionWorld.cs` | Leem como massas macias. A linha 210 de `Docs/Regiao-Vale-Inicial.md` ainda diz o contrário: vale o código |
| Nada é papel de parede: parede, janela, pedra e móvel têm relevo real | `Docs/Regiao-Vale-Inicial.md` (linha 309); memória do dono, 22/12/2026 | O dono chamou de amador o que era textura sobre plano |
| Nada de recorte do cenário em volta do herói | `Docs/Regiao-Vale-Inicial.md` (linha 578) | O dono rejeitou; copa e tronco encobrem o herói |
| Nada pisca; efeito começa discreto; troca de LOD nunca à vista; confira em movimento | memória do dono (`gosto-visual-do-dono.md`) | Gosto declarado; foto parada esconde o defeito |
| Dois heróis: Kaya (pele morena, cabelo castanho-escuro, olhos âmbar) e Anahí (pele clara, olhos violeta, cabelo preto de brilho violeta, calça vermelho-tijolo) | GDD (linha 268); `Docs/Personagem-Anahi.md` (linhas 8 e 9) | Toda decisão de cor se confere com os dois: `-zxheroi anahi` |
| Nomes e cores de origem brasileira têm motivo registrado | `Docs/Lore.md`; memória do dono | Não troque uma cor "porque fica bonito" sem ler o motivo |
| Nada no mapa anuncia o Mapinguari | `AGENTS.md` | É chefe secreto: nenhuma cor de paisagem pode apontar para ele |
| Raridade por cor existe (Comum, Mágico, Raro, Único) | decisões de 19/12 e 22/12/2026 em `Docs/GDD.md` (linhas 307 e 311) | Vale sobre a linha 43 da Bíblia, que a excluía |

A Bíblia e um dos documentos de personagem citam jogos comerciais como origem. Trate isso como origem das regras, nunca como alvo de aparência: as referências de cel shading são de técnica, a skill não manda recriar o visual de jogo nenhum, e a aparência-alvo é a que o dono aprovar nas capturas.

## 4. Sintoma → causa provável → onde olhar → como confirmar

Toda bandeira de captura vai depois de `-zxshot <arquivo>`; os roteiros ficam em `roteiros/`; os comandos completos dos programas estão na seção 6.

| Sintoma | Causa provável | Onde olhar | Como confirmar |
|---|---|---|---|
| A sombra do pano do herói destoa da do chão e do tronco (azul ou verde-petróleo). Era lilás; desde 29/12/2026 é areia, pela referência do dono | Duas famílias de tinta; faixa do herói em +0,10 | `_ShadowTint` e `_BandOffset` em `KayaBody.MaterialOf`; `_ShadowTint` dos shaders de mundo | `-zxponto roteiros/cor-heroi-no-mundo.txt` e `paleta.py` com duas caixas apertadas (pano claro em sombra; terra em sombra): leia `d_matiz_sombra`. A caixa larga do roteiro mede cor local, não tinta (seção 7) |
| De noite o personagem fica mais claro que o chão em volta | Só herói, criatura e morador têm o termo de luz noturna; `LightingToon` não tem | bloco `night` em `ToonOutlineTextured.shader`, `Goblin.shader`, `Villager.shader`; `ToonLighting.cginc`; dono: `6-luz-e-clima.md` | fotos `-2300` do roteiro de cor; `separacao_y` do herói contra o mundo de dia e de noite |
| Roupa mais viva no jogo que na textura | Pós (+12 de saturação, +8 de contraste); máscaras `teal` e `trim` | `PostProcessSetup.cs`; `surf` de `ToonOutlineTextured.shader` | a mesma peça na textura e na foto do vale, com `paleta.py` |
| Herói com outra cor no menu ou no inventário; branco estourado no palco | Palcos sem HDR e sem pós, com luz e globais próprios (2.8) | `HeroStage.cs`, `GearStudio.cs`, `ExzelTitle.cs` | `-zxmenu`, `-zxequip` e `-zxshot` lado a lado com `folha.py`; `paleta.py` na mesma peça |
| Tier azul de um bicho sai cinza ou roxo; barra vermelha sobre bicho verde | Constantes de pele do goblin no shader comum; `Palette.ForTier` na barra | `Goblin.shader` (tintura por `_SkinTint`); `Dye` do bicho; `GameHud.cs` linha 888 | `<nome>-tiers` de `-zxgoblin`, `-zxbugio`, `-zxflamirubu`, `-zxslime` numa folha só; a barra, em `<nome>-luta-*` |
| O mesmo elemento aparece com cores diferentes no projétil, na faísca e no rastro | Três vocabulários de cor por elemento, mais o relâmpago do céu | 2.5 | `-zximpact -zxelement`: fogo, gelo, raio e vento acertam o herói nos quadros 22, 47, 72 e 97, sem HUD (o número de dano não aparece). `-ilha -zxrunas`: ecos de raio e de fogo, sem projétil |
| Morador sem traço ao lado do herói com traço; traço some ou engrossa com a distância | Oito contas de traço (fonte: `2-shaders.md`, seção 2.4) | passes `Cull Front` dos shaders de personagem; `FoliageOutline.shader` | `-zxponto roteiros/traco-por-distancia.txt` e `contorno.py`; `-zxmoradores -zxparte retratos` |
| Copas pontilhadas em xadrez com a câmera parada | Faixa de troca de versão recortada por ruído fixo na tela [suspeita] | `5-ambiente.md` (dono, C1); `Scripts/Runtime/World/Region/InstancedNature.cs` | `xadrez.py` com região no pomar; `folha.py --recorte` para ampliar |
| Poente com chão frio e escuro sob céu claro e quente | Janela sem luz direta; ambiente de borda arroxeado; capim cai para 0,49 de luz fora do dia | `Apply` (`sunBeam`, `moonBeam`); `Grass.shader` `frag` | fotos `-1748` e `-1818` da matriz |
| Na chuva a sombra das árvores no chão fica fraca; na tempestade quase some | Força da sombra 0,49 e 0,44 passando pelo degrau do mundo: sobram 54% e 78% de luz dentro da sombra (2.4) | `Apply` (`Sun.shadowStrength`); `LightingToon` | matriz com `Rain`; gere `Storm` (seção 6); `paleta.py` com caixa dentro e fora da sombra: `separacao_y` |
| Na chuva a queda continua ciano forte e o resto acinzenta | Cores fixas da queda, só multiplicadas pela luz (cinza na chuva): escurece sem dessaturar; névoa a 72 m e molhado acinzentam a pedra [leitura]; [visto] em `Builds/itens/queda-chuva.png` | `Waterfall.shader`, `Stream.shader` | `-zxqueda`, foto `<nome>-chuva`; `paleta.py` com região na água e na pedra: `razao_sat` |
| Branco estourado e com halo ao meio-dia | Luz 1,06 × branco × 1,05 passa de 1, e o bloom não tem degrau: entra aos poucos desde 0,36 (2.3) | `PostProcessSetup.cs`; `6-luz-e-clima.md` (seção 5.8) | foto `-1000` do roteiro de cor: `y95` da caixa da camisa e o olho na borda dela |
| Brilho e sombra do bicho não giram quando o sol muda de lado | Textura gerada com luz pintada sob o mesmo shader de faixa [suspeita] | `4-criaturas.md` | retratos de `-zxbugio`, `-zxmapinguari`, `-zxflamirubu` ao lado do goblin; contagem de faixas (5.11) |
| Efeito sem cara de tinta: esfera de brilho uniforme, disco de borda esfumada, efeito que não esmaece na névoa | `Palette.Glow` usa `Sprites/Default` na esfera do projétil [leitura]; o resto é [suspeita] | `Palette.cs`, `Projectile.cs`; `7-efeitos.md` | `-zxhud`, foto `<nome>-2` (duas runas lançadas); `-zxrunas` não lança nada |

## 5. Técnicas e receitas para este jogo

Cada receita traz o **princípio** (vale em qualquer pipeline) e a parte **Built-in** (muda se o jogo trocar de pipeline). Toda receita se prova pela checagem C9, antes e depois de cada implementação: mesmo roteiro, `comparar.py`, método em `references/ciclo.md`.

**5.1 Folha de estilo como dado único.**
- Problema: os valores de 2.2 vivem em dezenas de blocos `Properties`, em materiais e em dois arquivos de C#; ninguém vê a divergência.
- Princípio: uma tabela com poucas famílias (mundo, construção, pano, pele, criatura) e todo material aponta para uma delas. Enquanto não existir (quem implementa é `2-shaders.md`), a seção 2.2 é a folha: quem mudar um valor atualiza a linha.
- Built-in: o valor do material vence o padrão do shader, e `MaterialOf` grava por código; é preciso mudar nos dois lugares. Globais por `Shader.SetGlobalColor` resolvem famílias sem tocar em material. Custo de GPU nulo; risco alto de imagem, porque tudo muda de uma vez: só entra com a matriz inteira no antes e depois.

**5.2 Sombra em famílias, e não por shader.**
- Princípio: sombra = cor × tinta da família × ambiente da hora. Duas famílias bastam: fria para o mundo e quente só onde há motivo (pele). Pano e couro seguem o mundo.
- Aqui: experimento barato, sem mexer em fórmula: aproximar `_ShadowTint` do pano dos heróis, das criaturas e dos moradores do matiz do cenário (hoje 260° a 288° contra 219° a 236°), mantendo a luminância perto de 0,62. É proposta de teste, não valor aprovado: o dono escolhe olhando A e B (pergunta 1).
- Como provar: roteiro de cor antes e depois, com `paleta.py` em caixas apertadas (pano claro em sombra; terra em sombra ao lado). `d_matiz_sombra` deve cair e `separacao_y` não pode cair junto.

**5.3 Roteiro de cor como tabela.**
- Princípio: poucos parâmetros por (hora, clima), escritos numa tabela que arte e código leem igual.
- Aqui: as constantes estão dentro de `Apply` e o dono delas é `6-luz-e-clima.md`. A tabela 2.4 é o molde para C5 e C6: ao julgar uma captura, compare a cor medida com a linha da hora. A contraprova medida é `-zxsky -zxsample`: salva 1 de cada 6 dos 528 quadros e um CSV com hora, altura do sol, ambiente, intensidade e força da sombra, terminando em nublado, chuva e tempestade às 11,3 h [leitura em `BuildCapture.cs`, `SkySequence`].
- Built-in: os valores vão para a luz direcional e para globais de shader; noutro pipeline iriam para perfis de volume. Mantenha a tabela independente do pipeline.

**5.4 Três leituras da mesma imagem** (princípio). Normal: o que o jogador vê. Só valor (tons de cinza): as figuras se separam do fundo sem cor? Só matiz: as sombras de todas as classes apontam para o mesmo lado do círculo de cor?
- Aqui: `paleta.py` dá sombra, luz, saturação e faixa de luminância por região; `folha.py` põe as horas lado a lado. Custo zero no jogo.

**5.5 Reserva de matiz para a cor funcional** (princípio).
- Problema: fogo, golpe comum, item Único e tecnologia dormente disputam o laranja; gelo, item Mágico, tier azul, guarda e tecnologia ativa disputam o azul-ciano; raio, item Raro e metal energizado disputam o amarelo; o arqueiro branco vizinha o tier prata.
- Receita: uma tabela só, com um matiz e uma faixa de valor por significado, e todo sistema lendo de `Palette`. Onde a colisão for inevitável, separe por forma ou por brilho, não por tom vizinho. A tabela mora em 2.5; a implementação é a receita 5.2 de `7-efeitos.md`.
- Aqui: antes de alguém passar outra cor de raio a `Effects.Flash`, `7-efeitos.md` precisa fazê-lo escolher o formato pelo elemento e não pela cor (2.5).

**5.6 Tier que se lê em qualquer espécie** (princípio). A marca do tier tem matiz e valor constantes entre espécies. A cor natural do bicho pode ser o tier base, desde que barra de vida e corpo digam a mesma coisa.
- Aqui: as constantes de pele em `Goblin.shader` teriam de virar propriedade por espécie: é a receita T1 de `4-criaturas.md`. O dono decide a cor de cada tier e se a barra vermelha do tier base fica (pergunta 4).
- Como provar: folha com `<nome>-tiers` de todos os bichos; o azul tem de ser o mesmo azul em todos.

**5.7 A política de traço que a direção de arte pede** (princípio). A conta única é a receita R4 de `2-shaders.md`; `3-personagens.md` e `4-criaturas.md` aplicam em cada família. Aqui fica o que a conta precisa cumprir. É política desejada, ainda não aprovada pelo dono:
- Traço é decisão de classe: personagem, criatura, equipamento e o que se pega têm; cenário de massa (copa, arbusto, pedra, casa) não tem (regra da seção 3).
- Medida em pixel de tela proporcional à altura da janela (× H/1080 no piso e no teto). O herói cumpre desde 29/12/2026 (`HeroLine.cginc`); faltam as outras famílias.
- Figuras à mesma distância têm a mesma espessura aparente, e nenhuma perde o traço antes da vizinha. Hoje, a 50 m, herói e criatura têm 0,2 px e o morador perdeu o traço aos 33 m [conta].
- De longe: sumir aos poucos ou manter um mínimo visível é a pergunta 2. No herói, desde 29/12/2026, a linha afina aos poucos: a tinta vai de 3,6% (5,35 m) a 6,6% (25 m) da caixa no Kaya e de 4,0% a 7,6% na Anahí, contra 4,8% a 14,6% e 5,1% a 12,7% antes [medido; rubrica, C2].
- Cor: uma regra só, preto liso ou tingido pela cor do material. Hoje há as duas.
- Built-in: casca invertida, um passe a mais por objeto com traço; pede normal suavizada (custo: `8-desempenho.md`). Como provar: `traco-por-distancia.txt` com `contorno.py`, em duas alturas de janela e com os dois heróis.

**5.8 Piso de luz comum de noite** (princípio). O mínimo de luz noturna vale para personagem e cenário, ou a figura flutua.
- Aqui: ou `LightingToon` ganha o mesmo termo noturno, ou os personagens perdem parte dele. Risco: noite mais clara e mais chapada. Quem decide a luz é `6-luz-e-clima.md` (seções 5.3 e 5.6); quem aplica nos shaders é `2-shaders.md`.

**5.9 O pós faz parte do estilo.**
- Princípio: a gradação final é decidida uma vez e a textura é pintada para ela. Cor chapada pede saída neutra: curva forte de filme dessatura e comprime as áreas uniformes, e bloom e oclusão de ambiente sujam o chapado.
- Aqui: o perfil já usa Neutral, sem oclusão e sem exposição automática (2.3). Antes de mexer nele, fotografe a cartela do jogo: pele e camisa dos dois heróis (roteiro de cor), `<nome>-tiers` de cada bicho, os cartões `<nome>-comum|magico|raro|unico` de `-zxequip` e os golpes de `-zximpact -zxelement`. Repita depois e passe os pares em `comparar.py` (`d_sat`, `d_luz`). Se o matiz de uma cor funcional mudou, reprove.
- Built-in: Post Processing v2 com o projeto em Gamma; o editor do próprio pacote avisa que a gradação HDR não sai correta nesse espaço (`ColorGradingEditor.cs`, no cache do pacote) [leitura]. O TAA desse pacote existe, não amplia imagem e exige vetores de movimento e textura de profundidade; nenhum shader do jogo tem passe próprio de vetores (a busca por `MotionVectors` em `Shaders/` volta vazia) [leitura], então folha e capim, que o vento move no vértice, ficariam sem vetor certo [suspeita].
- Se o jogo trocar de pipeline: no URP a gradação roda em linear com outro tonemapper, e toda a folha de estilo precisa de novo aceite. DLSS e FSR não existem no Built-in. O caminho até eles é URP **e** Unity 6.7 (na 6000.6 do projeto o URP só traz FSR 1 e STP), e o upscaler temporal de lá exige o MSAA desligado, que hoje segura a borda das folhas: a troca muda C1 e C2 junto com a cor. O Built-in está marcado como descontinuado ("deprecated") desde a Unity 6.5 (fonte: `8-desempenho.md`, seção 5.7). Guarde a matriz de capturas de antes.

**5.10 Brilho e luz de borda só do lado de luz** (princípio). Brilho ou borda dentro da sombra criam uma terceira mancha e enfraquecem a leitura em duas faixas.
- Aqui: `LightingToon` multiplica a borda pela faixa de luz; herói e criatura deixam 45% dela na sombra e o morador 30% (2.2). Ou vira regra (o personagem ganha um recorte de luz na sombra para se soltar do fundo) ou é divergência a tirar: o dono escolhe vendo. A técnica é a receita R8 de `2-shaders.md`.
- Como provar: `rosto-volta-da-luz.txt` e `cabelo-contraluz.txt`, fotos com o sol por trás; no ombro em sombra, conte as manchas (5.11).

**5.11 Contagem de faixas num recorte** (princípio).
- "Compilou" não prova que a faixa continua chapada. Num recorte de superfície de uma cor só (camisa, parede, barriga do bicho), duas cores devem ocupar quase toda a área.
- Aqui: `paleta.py` com `--regiao` na peça e `--cores 4` (comando na seção 6); some as duas maiores fatias de `dominantes`. Uma terceira fatia grande é degradê (pele do morador, pedra), borda na sombra (5.10) ou luz pintada na textura do bicho. Registre o valor de hoje por classe antes de cobrar.
- Limite: estampa conta como cor a mais (use peça lisa) e só vale em captura pela janela (seção 6).

**5.12 Varredura do poente em passos curtos.**
- Princípio: personagem e cenário mudam de tom juntos e na mesma direção; a classe que fica para trás denuncia tinta ou termo próprio.
- Aqui: gere o roteiro `cor-poente.txt` (seção 6), que atravessa a janela sem luz direta (2.4). Rode `paleta.py --json` em cada foto e ponha `sat` e `matiz_sombra` de herói e mundo lado a lado, no limpo e na chuva. Na mesma vista, seca e com `tempo Rain`, o `y50` do chão diz quanto o molhado escurece: terra e pedra, porosas, devem escurecer mais que couro e metal.
- Limite: o roteiro aplica hora e clima de uma vez. Degrau entre quadros se mede no `-zxsky` com `estabilidade.py --qps 24` (C6, `6-luz-e-clima.md`).

## 6. Como capturar e o que olhar

A gramática do `-zxponto` e a tabela completa de bandeiras estão em `references/bancada.md` (seções 4 e 5). Rode pelo `bateria.py`, que respeita o limite de duas janelas do jogo, não captura junto com Unity em batch e roda sozinha a captura que mede custo. Toda bandeira vai depois de `-zxshot <arquivo>` (o `bateria.py` já passa) e aceita `-zxheroi anahi`.

| Captura | Mostra | Não mostra |
|---|---|---|
| `-zxshot <arquivo>` | A abertura: 9 h, céu limpo, HUD, câmera do jogo | Outras horas e climas |
| `-zxponto roteiros/matriz-luz-clima.txt` | 11 mirantes × 5 horas (06:12, 10:00, 17:48, 18:18, 23:00) × limpo e chuva = 110 fotos `<nome>-<mirante>-<clima>-<hhmm>` (C6, C5, C9) | Herói no quadro; nublado e tempestade; a passagem entre climas; relâmpago; movimento |
| `-zxponto roteiros/cor-heroi-no-mundo.txt` | Herói em u 503, v 116 em 4 horas × limpo e chuva, com vista fixa e câmera do jogo (`-jogo`) (C5) | Criatura e morador no mesmo quadro |
| `-zxponto roteiros/traco-por-distancia.txt` | Herói a 3, 8, 15, 25 e 40 m (C2) | 50 m (gere o roteiro abaixo); criatura e morador |
| `-zxsky` [`-zxsample`] | 528 quadros de aurora, dia, poente, noite e, no fim, nublado, chuva e tempestade; CSV de sol, ambiente e sombra (C6) | Herói de perto; só no vale; a câmera se move: não serve ao `cintilacao.py` |
| `-zximpact -zxelement`; `-ilha -zxrunas` | Os quatro elementos acertando o herói (390 quadros); ecos de raio e fogo na ilha (430 quadros) | Número de dano (HUD desligada); o projétil (nada é lançado); inimigo |
| `-zxgoblin`, `-zxbugio`, `-zxflamirubu`, `-zxslime` | `<nome>-tiers`, retratos, `<nome>-noite` | Clima fixo: essas capturas só acertam a hora (`Clock.SetHour`) [leitura]; o clima é o que o jogo sortear (`6-luz-e-clima.md`, seção 8) |
| `-zxmoradores -zxparte retratos` (e `retratos-tarde`, `retratos-noite`) | Herói e morador no mesmo quadro, câmera da conversa | Cerca de 1 min por parte |
| `-zxmenu`, `-zxequip`, `-zxhud` | As telas (2.8): `<nome>-escolha-kaya|anahi`; `<nome>-1..6` e os cartões `<nome>-comum|magico|raro|unico`; `<nome>-1..7` da HUD | A hora e o clima do vale: os palcos têm luz própria |
| `-zxqueda`, `-zxvale`, `-zxcamp` | Água de dia, tarde, noite e chuva; feira e pouso à tarde e à noite; acampamentos de longe | Distância exata das vistas: não conferida |
| `-zxink` | Nada: rodada em 23/12/2026 com o herói de hoje, saiu com código 1 e "Ink capture requires the valley hero, its camera and the probe shader." no log, sem imagem [medido] (`Builds/vis/base-3/tinta/tinta.log`). Exige `HeroLocks`, que só o herói antigo recebe (`references/bancada.md`, seção 5) | Traço de Kaya e Anahí: use o roteiro de traço |

Comandos, da raiz do repositório (as opções foram lidas no `--help` de cada programa em 23/12/2026; as do `bateria.py`, no código dele):

```
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes --herois kaya,anahi "cor:-zxponto roteiros/cor-heroi-no-mundo.txt" "traco:-zxponto roteiros/traco-por-distancia.txt"
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes --herois kaya,anahi "menu:-zxmenu" "equip:-zxequip" "vale:"
python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py matriz --climas Cloudy,Storm --sem-medir --saida Builds/vis/<assunto>/luz-nublado-tempestade.txt
python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py cor --horas 17.5,17.8,18,18.2,18.3,18.6,19 --saida Builds/vis/<assunto>/cor-poente.txt
python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py traco --distancias 3,8,15,25,40,50 --saida Builds/vis/<assunto>/traco-50m.txt
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes --herois kaya,anahi "poente:-zxponto Builds/vis/<assunto>/cor-poente.txt"
python .claude/skills/salceda-stylized-rendering-director/scripts/paleta.py --regiao heroi=0.462,0.364,0.538,0.668 --regiao mundo=0,0.35,1,1 --json Builds/vis/<assunto>/antes/cor.json Builds/vis/<assunto>/antes/cor-kaya/cor-kaya-cor-limpo-1000.png
python .claude/skills/salceda-stylized-rendering-director/scripts/paleta.py --regiao peca=x0,y0,x1,y1 --cores 4 --saida Builds/vis/<assunto>/antes/peca-paleta.jpg Builds/vis/<assunto>/antes/<foto>.png
python .claude/skills/salceda-stylized-rendering-director/scripts/contorno.py --regiao heroi=0.486,0.452,0.514,0.560 Builds/vis/<assunto>/antes/traco-kaya/traco-kaya-traco-15m.png
python .claude/skills/salceda-stylized-rendering-director/scripts/xadrez.py --regiao pomar=0,230,1600,340 --saida Builds/vis/<assunto>/antes/vale-xadrez-mapa.jpg Builds/Windows/shot-vale.png
python .claude/skills/salceda-stylized-rendering-director/scripts/folha.py --saida Builds/vis/<assunto>/folha-telas.jpg Builds/vis/<assunto>/antes/menu-kaya Builds/vis/<assunto>/antes/equip-kaya Builds/vis/<assunto>/antes/vale-kaya
python .claude/skills/salceda-stylized-rendering-director/scripts/comparar.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2 --saida Builds/vis/<assunto>/comparacao
```

A caixa `heroi=0.462,0.364,0.538,0.668` vale só para a vista fixa do roteiro de cor; nas fotos `-jogo` ela cai no capim (o cabeçalho do roteiro traz a outra). Cada distância do roteiro de traço tem a sua caixa, no comentário de cada foto. Figura pequena (herói a 15 m ou mais) não move o `mudou%` do quadro inteiro: use `comparar.py --regiao` com a caixa da foto.

**Imagem boa**: as sombras de herói, morador, árvore e casa parecem a mesma luz; ao mudar a hora, tudo muda de tom junto; a figura se separa do fundo em valor mesmo sem cor; cor forte aparece onde há informação (elemento, tier, item) e descansa no resto. **Imagem ruim**: herói com "luz própria"; uma classe que não esfria no poente; chão escuro com personagem claro à noite; duas cores gritando no mesmo quadro sem significado; traço que existe num personagem e some no vizinho; herói com uma cor no inventário e outra no vale.

Cada foto leva rótulo de procedência: câmera do jogo ou de inspeção, hora e clima fixados ou não, herói usado.
**Onde julgar serrilhado, folhagem, traço fino e contraluz.** Só em captura pela janela (`-zxponto`, `-zxsky`, `-zximpact`, `-zxrunas`, bichos, moradores, vale, queda, acampamento, HUD). As folhas de `-zxkaya`, `-zxrosto` e `-zxcabelo` são desenhadas fora da tela e prendem a luz à lente: servem para forma e cor chapada, nunca para serrilhado, recorte de folha, linha de sombra ou contraluz (`references/bancada.md`, seção 3).

## 7. Critérios de aceite

**Regras com número da casa**
- Silhueta a 50 m: preencha a figura de preto (sombra pura) e pergunte o que é e o que está fazendo. A 50 m um corpo de 1,7 m ocupa cerca de 32 px de altura [conta]; o traço não ajuda nesse tamanho, sobra a massa de valor e a forma. Teste contra capim, céu e mata escura, de dia, de noite e na chuva. A 50 m a névoa não entra e o véu aéreo pesa no máximo 2%, mesmo na tempestade [conta]; se a figura some, a causa é valor ou forma. Ponto de partida: a 40 m a figura do herói tem 37 px numa janela de 900 de altura [medido na base de 23/12/2026] e ainda se reconhece pela camisa clara. Criatura e morador a 50 m nunca foram fotografados.
- Toda mudança de corpo, roupa, golpe, pose ou câmera se aceita com Kaya e com Anahí.

**Critérios provisórios** (os de `references/rubrica.md`, C5 e C6; não são regra da casa, e o alvo de 2.2 ainda não existe. Compare sempre com a base e com o piso de ruído antes de reprovar). Os números abaixo são [medido] em 23/12/2026 com `paleta.py` e as caixas do roteiro (`heroi=0.462,0.364,0.538,0.668`, `mundo=0,0.35,1,1`) nas 16 fotos de vista fixa de `Builds/vis/base/cor-kaya` e `Builds/vis/base/cor-anahi`. Se `references/rubrica.md` ainda trouxer 0,64 às 10 h, é a primeira medição, que não se repete com essa caixa.
- `d_matiz_sombra` entre herói e mundo: abaixo de uns 40° quando as duas sombras têm cor. Kaya: 3° a 42° (só a chuva das 23 h passa de 40°; às 10 h com céu limpo a sombra dele sai sem cor). Anahí: 11° a 110°, acima de 40° em quatro das oito fotos (10 h e 23 h, limpo e chuva). Na Anahí o quarto mais escuro da caixa é cabelo preto-violeta e calça vermelha, não sombra: com a caixa larga esse número mede cor local. Para comparar tintas, use caixa apertada em peça clara (camisa) e em chão neutro (terra do caminho).
- `razao_sat` do herói contra o mundo: não despenca numa hora só. Kaya: 0,76 e 0,75 às 10 h (limpo e chuva), 0,87 a 1,03 nas outras. Anahí: 0,82 às 10 h, 0,88 a 1,14 nas outras. Se o mundo bem mais vivo que o herói de dia é desejado, é pergunta para o dono (pergunta 5).
- `separacao_y` do herói contra o entorno: Kaya −0,06 a +0,05; Anahí −0,06 a +0,02. Quase zero: hoje o herói se destaca pelo traço e pela roupa clara, não pelo valor. Uma mudança não pode piorar isso; a caixa inclui fundo, então prove com a imagem.
- Noite, aurora e poente: `y05` acima do preto puro e `y95` abaixo do branco puro fora das fontes de luz (`paleta.py`). Os programas não medem "percentual do quadro esmagado ou estourado": não cobre um número desses sem criar a medida.
- Chuva: `sat` cai no herói e no mundo, não só no cenário, e o caminho do herói continua legível às 06:12 e às 17:48 (hoje quase some [visto], 2.7).
- Telas: a mesma peça com a mesma cor dominante no vale, no inventário e na escolha do herói, ou a diferença declarada pelo dono (2.8).

**O que o olho procura quando não há número**
- "Um mundo só": num quadro com herói, morador, bicho, árvore, pedra, casa e água, cubra os nomes e pergunte se a sombra de todos poderia ter saído do mesmo pote de tinta. Depois varra as horas: nenhuma classe fica para trás.
- Elemento: reconhecível pela cor em projétil, faísca, rastro e número de dano sem ler texto.
- Tier: o mesmo tier parece o mesmo em duas espécies lado a lado; a ordem vermelho, azul, preto, prata se lê de longe; a barra de vida não contradiz o corpo.
- Traço: mesma espessura aparente em figuras à mesma distância; nenhuma figura perde o traço antes da vizinha.

## 8. Armadilhas

- **Ler o `Properties` e achar que é o valor em jogo.** Nos heróis, `MaterialOf` e `HeroMaterials.cs` regravam faixa, luz de borda e tinta (o padrão −0,12 de `_BandOffset` nunca aparece neles); o riacho usa as cores de `Riacho.mat`; na ilha de protótipo o terreno recebe maciez 0,44 por código.
- **Mexer em `_InkPx`, `_InkMinPx`, `_InkMaxPx` ou `_InkTone` e esperar efeito.** Só agem com a palavra-chave `ZX_HERO`, ligada apenas para o herói antigo (`heroi_meshy`) em `Scripts/Runtime/Characters/SkinnedHero.cs` (linha 659). O traço de Kaya e Anahí obedece a `_OutlineWidth`, `_OutlineMinPx` e `_OutlineMaxPx` [leitura].
- **Ler "limiar 0,95" como degrau do bloom.** Ele entra aos poucos desde 0,36 (2.3): baixar um branco de 1,0 para 0,9 não o tira do bloom.
- **Tinta da natureza.** Na pedra, no fruto e na casca da árvore grande a tinta (0,55; 0,60; 0,82) é levada ao cinza por `o.Alpha`; na folha ela entra inteira, mas a cor da copa já foi multiplicada por massa de sol ou de fundo. Medir a propriedade não diz a cor na tela.
- **Julgar a cor do jogo no menu ou no inventário.** Esses palcos não têm HDR nem pós e usam luz fixa das 11 h (2.8); a cor de lá não é a do vale.
- **Ler `d_matiz_sombra` da caixa larga como diferença de tinta.** A caixa pega cabelo, calça e capim: na Anahí dá até 110° sem que tinta nenhuma tenha mudado (seção 7).
- **Comparar noites.** As capturas de bicho fixam a hora e não o clima; duas fotos `-noite` podem ter climas diferentes. Para antes e depois use `-zxponto` com `tempo` fixo.
- **Trocar uma cor de `Palette.ForElement` achando que muda o elemento.** Muda o projétil e o número de dano; faísca e rastro têm cores próprias em `ImpactCues.cs` e `ElementEchoes.cs`. E `Palette.ForTier` também pinta a barra de vida. Nas capturas, `-zxrunas` resolve o impacto sem lançar projétil e `-zximpact` desliga a HUD (sem número de dano).
- **Renomear ids** de itens, missões ou moradores para "arrumar" uma tabela de cor: jornadas salvas os perdem (`Docs/Salvamento.md`).
- **Corrigir cor no pós, ou prometer DLSS, FSR ou TAA para "limpar" a imagem.** Um ajuste global conserta uma classe e desloca todas as outras; o defeito costuma ser de uma tinta. Upscaler o pipeline de hoje não tem (5.9): a resposta é de `8-desempenho.md`.
- **Tomar foto parada por aprovação, ou medida de movimento por foto limpa.** O dono rejeita o que pisca e o que troca à vista; C1 e C7 só se veem em sequência. E o xadrez das copas é parado: só a foto ampliada ou o `xadrez.py` o mostram.
- **Tratar documento como verdade.** `Docs/Regiao-Vale-Inicial.md` ainda descreve traço em árvore; a Bíblia pede sombras suaves e exclui raridade por cor. Quando código, lore e Bíblia divergem, pergunte ao dono antes de "corrigir".
- **Mexer em arquivo de outra sessão ou esquecer o executável.** Outras sessões editam o mesmo checkout: não conserte nem reverta o que não é seu. E toda mudança de cor só vale depois do build Windows com o editor fechado e de uma captura olhada (`AGENTS.md`).

## 9. Quando passar a bola

| Situação | Para quem |
|---|---|
| A divergência exige mudar fórmula, include ou propriedade de shader; unificar rampa, borda ou a conta do traço | `2-shaders.md` |
| O problema está na linha de sombra do rosto, no cabelo contra a luz, na pele ou na roupa de heróis e moradores (C3, C4) | `3-personagens.md` |
| Tinta de tier, textura e clipes de bicho, luz pintada na textura | `4-criaturas.md` |
| Folhagem, capim, pedra, água ou casa fora da folha; cintilação e copas em xadrez (C1) | `5-ambiente.md` |
| A cor errada vem da hora ou do clima: constante de `Apply`, névoa, força da sombra, noite, pós (C6) | `6-luz-e-clima.md` |
| Cor ou linguagem de faísca, projétil, rastro, fogo, fumaça, chuva (C7) | `7-efeitos.md` |
| A receita custa passe, textura ou luz a mais; pergunta sobre DLSS, FSR ou troca de pipeline (C8) | `8-desempenho.md` |
| Desenho, regra ou texto da HUD e dos menus | fora da skill: `AGENTS.md` (`-zxhud`, `-zxmenu`, `-zxequip`) |
| A resposta depende de gosto ou muda uma regra da seção 3 | o dono, com pergunta curta e duas imagens |

Antes de passar, entregue: a foto, o número medido, a linha desta folha que foi violada e o que seria aceito. Fontes externas de técnica ficam em `references/fontes.md`.
