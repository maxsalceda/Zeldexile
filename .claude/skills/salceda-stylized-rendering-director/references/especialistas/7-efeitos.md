# Especialista 7: Artista de efeitos

Decide como se vê tudo o que dura pouco ou não tem corpo: runas (Brasa, Geada, Faísca, Lufada), faísca de contato, rastro de lâmina, fogo, fumaça, respingo, poeira, relâmpago, raio do chefe e brilho de item. Decide também quanto a imagem pode se mexer em combate (tremor de câmera e parada de impacto). É dono da checagem **C7**, com `4-criaturas.md`, e responde pelos efeitos em C5 e C6. Este arquivo é a fonte da skill para três assuntos, e os outros apontam para cá: o clarão de dano e o orçamento de faíscas por golpe (5.9); os relógios dos efeitos na parada de impacto e na captura (2.4); e o que cada captura prova de C7 (seção 6).

**Sumário:** 1 Missão e limites · 2 O que o jogo tem hoje (2.1 sistemas · 2.2 ordem e estado de desenho · 2.3 cor por elemento · 2.4 tremor, parada e relógios · 2.5 pós) · 3 Regras da casa · 4 Sintoma → causa · 5 Técnicas e receitas (5.1 a 5.11) · 6 Como capturar e o que olhar · 7 Critérios de aceite · 8 Armadilhas · 9 Quando passar a bola

**Caminhos:** relativos à raiz do repositório. `S/` = `Zeldexile/Assets/Zeldexile/Resources/Shaders/` · `R/` = `Zeldexile/Assets/Zeldexile/Scripts/Runtime/` · `Builds/` = executável e capturas, fora do git · `roteiros/`, `scripts/`, `references/` e `diagnostico/` = pastas desta skill, em `.claude/skills/salceda-stylized-rendering-director/`.

**Como ler.** Marcas: [leitura] li no código ou em documento; [conta] calculei com números lidos; [suspeita] hipótese sem prova no executável; [visto] abri a imagem ou o CSV que já estava em `Builds/`, com o nome do arquivo; [medido] um programa ou o jogo deu o número. Nas receitas, "Princípio" vale em qualquer pipeline e "Aqui" é o Built-in deste jogo. Números de linha valem para 23/12/2026. Todo [visto] e [medido] de efeito de combate é do Kaya: não existe captura de efeito com a Anahí (seção 6). As falhas de hoje estão em `diagnostico/7-efeitos.md`; este arquivo guarda o que não muda de uma semana para outra.

## 1. Missão e limites

**É deste especialista:** a forma, a cor, a duração e a quantidade de cada efeito; a ordem em que as transparências se desenham; o que some com a névoa, a distância e a noite; o encontro do efeito com o cenário; os tetos de partícula; o tremor e a parada de impacto pelo lado da imagem; quantos clarões e faíscas cabem num golpe; e o jeito de capturar um efeito curto para poder julgá-lo.

**Entrega a quem**

| Para | O quê |
|---|---|
| `1-direcao-de-arte.md` | a tabela de cor por elemento é dele (seção 2.5 de lá); daqui sai a implementação e a linguagem de tinta dos efeitos, para aprovar com a paleta do mundo (C5) |
| `2-shaders.md` | pedidos em includes comuns (`Atmosphere.cginc`, `Fire.cginc`, `Matter.cginc`), tempo de vida de `_ZxNook`, filas de render |
| `3-personagens.md` | rastro de lâmina preso ao golpe dos dois heróis; clarão de dano no corpo do herói |
| `4-criaturas.md` | o shader do corpo que recebe o clarão `_Hurt` (receita T7 de `4-criaturas.md`) e o "virar pó"; daqui sai o orçamento por golpe e a faísca na criatura |
| `5-ambiente.md` | fogo e fumaça de casas e acampamentos, poeira de pegada, respingo |
| `6-luz-e-clima.md` | chuva, relâmpago, luz pontual de fogo e de impacto, globais `_ZxSunDir`, `_ZxFog*`, `_ZxAmbient`; os valores do pós são dele |
| `8-desempenho.md` | tetos, sobreposição de transparências, alocação por impacto, custo medido |

**Só o dono decide:** quanto a câmera treme e se haverá opção de reduzir; se todo golpe em criatura solta faísca; a cor oficial de cada elemento (pergunta em `diagnostico/1-direcao-de-arte.md`); se entra no jogo código que só serve à captura; e qualquer mudança que altere o que o jogador entende da luta. O que ele já decidiu está na seção 3: nada pisca, efeito discreto, fumaça sem círculos.

## 2. O que o jogo tem hoje

Tudo nesta seção é [leitura], salvo marca.

### 2.1 Sistemas

| Sistema | Arquivo e símbolo | O que desenha | Números |
|---|---|---|---|
| Faísca de contato | `R/Combat/ImpactCues.cs` (`Emit`), material "Faíscas" | clarão, garfos, arco de corte, estilhaços; uma luz pontual para o sistema inteiro | 8 rajadas juntas (a mais velha sai); rajada 0,48 s; clarão 0,11 s (0,16 na defesa perfeita); garfos até 0,17 s; 11 estilhaços (16 perfeita, 14 fogo, 7 vento) de 0,17 a 0,38 s (os de fogo, 0,26 a 0,47 s); a luz vai para a rajada mais forte a menos de 14 m, por 0,105 s, com alcance 1,72 × a escala; nada além de 48 m |
| Quem chama a faísca | `R/Characters/ImpactMotion.cs` (`Hit`, linha 56; `Block`, linha 76) | no golpe recebido nasce no peito de quem apanha (`Rig.Chest`); na defesa aparece sobre o escudo [visto] | únicos chamadores de `Emit`; só quem tem `CharacterAnimator`: herói, inimigos da ilha de protótipo, a sentinela de treino de `-zxduel` e `-zxdodge` e os bonecos de `CharacterShowcase` e `HeroStage`. Criatura do vale não tem |
| Eco das runas | `R/World/ElementEchoes.cs` (`Area`, `Chain`), material "Contorno das runas" | onda no chão, vendaval, filamento, poça elétrica | 14 ecos; 0,16 a 0,42 s; força `1 − t²`; nada além de 85 m + raio |
| Porta de entrada | `R/World/Effects.cs` (`Effects.Flash`, `Effects.Arc`, `EffectsPresenter.OnResolved`) | repassa `ImpactResolver.Resolved` e `Chained` ao eco (`Arc` chama `ElementEchoes.Chain`) | `Flash` escolhe a forma comparando a cor com `Palette.ForElement(Lightning)`; só `WeatherEffects` e `WaterVolume` pedem raio por ela |
| Rastro de lâmina | `R/Characters/BladeRibbon.cs` + `S/BladeRibbon.shader`, material "Fio de luz" | três traços ao longo do golpe | só o herói (`Attach` em `PrototypeWorld.cs`); 48 amostras; vida 0,074 s (estocada), 0,107 s, 0,148 s (pesado); acende entre 1,5 e 8 m/s na ponta |
| Projétil de runa | `R/Combat/Projectile.cs` (`Launch`, linhas 32 a 44) | esfera primitiva de 0,35 m com `Palette.Glow` (`Sprites/Default`) | sem rastro, luz, tinta, névoa nem noite; cria e destrói um objeto por tiro; voa a 22 m/s (Brasa), 18 (Geada) e 40 (Faísca) por 30 a 35 m (`Zeldexile/Assets/Zeldexile/Scripts/Domain/Runes.cs`). [visto] `Builds/Windows/hud/hud-2.png` (19/12/2026, herói antigo): uma bola amarela chapada no ar, sem rastro |
| Lançar runa | `R/Player/PlayerCaster.cs` (`Cast`) | nada na mão | sai de 1,3 m acima dos pés, igual para os dois heróis; o cone (Lufada, 7 m) resolve direto por `ImpactResolver.ResolveCone`; o resto chama `Projectile.Launch` |
| Arma arremessada e flecha | `R/Player/PlayerCombat.cs` (`Projectile.Visual`), `R/Characters/HeroBow.cs` (`Flight`, `Fletch`) | arremesso: cubo de 0,15 × 0,15 × 0,9 m com contorno, na cor da classe da arma; flecha: malha com tinta e um risco de `TrailRenderer` em `Palette.Glow` | o arremesso sai de 1,3 m acima dos pés; a flecha que se vê sai da corda do arco e se junta ao projétil no caminho (`ArrowFlight.Follow`); o risco dela dura 0,055 s e tem 2,5 cm |
| Plataforma de gelo | `R/World/IcePlatform.cs` (`Spawn`) | cilindro primitivo achatado (escala 0,2 na altura), pintado como superfície de gelo | nasce só de `ElementalSurface.FreezeAt` (Geada sobre água) |
| Chama fixa | `S/Fire.cginc` (`ZxFire`), `S/Flame.shader`, `R/World/Region/FireLook.cs`, `CampHearth.cs` (`Lick`; `Blaze` = 12 cartões), `CampfireLook.cs` | cartões virados para o olho, material "Labaredas"; vela com `mark.w` = 1 é uma tira de 8 linhas que o vento deita (`ZxCandle`, em `NightOffering`) | pulso de altura em dois senos (períodos 0,94 s e 0,53 s [conta]); luz pontual de alcance 6,5 |
| Fogo que pega | `R/World/ThermalEffects.cs` + `S/Thermal.shader` | por foco: 1 véu, 5 baforadas, 17 línguas, 21 fagulhas; no vento: 7 fitas, 14 ciscos | some entre 52 e 94 m; quem acende: `ElementalSurface` (por `Effects.Flames`) e `UpdraftZone` (por `Effects.UpdraftColumn`), em `R/World/` |
| Fumaça | `S/Smoke.shader`, `FireLook.Smoke`; chaminé em `R/World/Region/Buildings.cs` | baforada rasgada por ruído, com o lado do sol claro | chaminé: 84 partículas, 9,5/s, vida 5,5 a 8,5 s, cresce de 0,6 a 4,2×; vapor da panela: 32 |
| Partícula genérica | `S/SoftParticle.shader` + `WaterSpray.SoftMaterial` (`R/World/Region/RegionLimits.cs`) | disco de borda macia | um material só para respingo, poeira, pegada e fagulha de fogueira |
| Poeira e respingo | `R/World/Region/LooseProps.cs` (`Puff`, `Dust`, `Splash`), `R/World/Underwater/WaterSplash.cs` (`Burst`) | poeira: 14 partículas por chamada; respingo: 34 gotas esticadas por chamada | teto 90 em cada sistema; poeira vive 0,45 a 1,1 s, com 0,12 a 0,30 m; gota vive 0,28 a 0,62 s, com 0,018 a 0,050 m |
| Pegada | `R/World/Region/Footprints.cs` (`PlayStep`) | 10 (molhado), 5 (terra), 3 (grama) por passo, vezes a força do passo (1,9 no pouso) | teto 64; a de terra tem até 0,19 m |
| Relâmpago | `R/World/Atmosphere/StormBolt.cs` + `S/StormBolt.shader`; `WeatherEffects.Strike` | um raio | 0,425 s; um segundo raio é ignorado enquanto o primeiro dura |
| Chuva | `R/World/Atmosphere/WeatherEffects.cs` + `S/Rain.shader` | cortina e respingo | 4.200 gotas; respingo 156 |
| Raio do chefe | `R/Combat/PrismBeams.cs` + `S/Prism.shader` | linha, poça, cicatriz de 1,5 s, luz de alcance 20 | os desenhos do raio estão em `-zxmapinguari -zxparte raio` |
| Brilho de item | `R/World/PickupCue.cs` + `S/PickupGlint.shader`; `LootBeam` em `R/World/ClothingArt.cs` | estrelinhas e facho | até 24 brilhos a até 16 m, cada um repete a cada ~2,08 s; a opacidade do facho oscila ±0,14 a cada ~2,03 s [conta] |
| Clarão de dano | `S/Goblin.shader` (linha 142), `S/Slime.shader` (linha 67); `_Hurt` gravado por `R/Characters/GoblinActor.cs` e pelos atores do Bugio, da Geleca, do Flamirubu e do Mapinguari | o corpo inteiro clareia; o traço não | soma (1; 0,86; 0,70) × 0,65 de emissão; o valor cai de 1 a 0 em 0,16 s de tempo de jogo e entra ao quadrado (× 0,7 no Mapinguari); a geleca soma (1; 0,92; 0,82) × 0,7. Orçamento em 5.9. Pó do goblin em 1,1 s |

[visto] folhas de contato da base (`Builds/vis/base-2/impacto/`, `-zximpact` de 23/12/2026, Kaya): a faísca do golpe recebido (âmbar, quadros 022 a 026), a do bloqueio (branco-azulado, 156 a 159) e a da defesa perfeita (ciano, 181 a 187) saem como tinta, em estrela, arcos e estilhaços chapados; o rastro do golpe pesado nasce no quadro 296, cresce até o 298 como um véu azul-claro com fio branco na borda e já some no 299. Todos se leem num quadro só e o herói continua legível. [medido] no quadro 181, o mais claro, só 0,003% da tela tem algum canal em 0,98 ou mais (contagem direta de pixels): a faísca sozinha não estoura.

### 2.2 Ordem fixa e estado de desenho

O Unity desenha as transparências pela fila e, dentro da mesma fila, do objeto mais distante para o mais próximo. Aqui a fila decide quase tudo [leitura das tags `Queue`]:

`Glass` 2980 → `CampAir` 2990 → `Flame`, `Thermal`, `CavePool` 2995 → `Stream` 2999 → `Water`, `Waterfall`, `Slime`, `Smoke`, `SoftParticle` 3000 → `WaterMist`, `Quartz` 3001 → `WaterMotes` 3002 → `Rain`, `Bubble` 3003 → `BladeRibbon`, `Firefly` 3004 → `PickupGlint` 3005 → `CaveBeam` 3006 → `StormBolt` 3007 → `ImpactInk` 3008 → `Prism` 3020.

Tudo que usa `Palette.Glow` é `Sprites/Default`: projétil de runa, risco da flecha (`HeroBow.cs`), facho de item (`ClothingArt.cs`), carga do `SolarTrial.cs`. A fila dele é a padrão de transparência, 3000 [suspeita: o shader embutido não foi lido]. Nenhum script do jogo muda `renderQueue`; só bancadas de captura.

| Shader | Mistura | Névoa e distância | Noite | Encontro com o cenário | Some perto da câmera |
|---|---|---|---|---|---|
| `Flame` | pré-multiplicada | apaga com `1 − ZxFogAmount` | emite | `ZxSoftMeeting(…, 0.09)`, inerte hoje | 0,12 a 0,5 m |
| `Thermal` | pré-multiplicada | idem; some de 52 a 94 m | emite | só a língua (0,12), inerte | 0,22 a 1,1 m |
| `Smoke` | alfa | `ZxApplyAtmosphere` | com `_Sky` 1 vai de 0,20 a 1 com o sol | 0,30, inerte | 0,38 a 2,0 m |
| `SoftParticle` | alfa | `ZxApplyAtmosphere` | nada no shader | não tem | 0,38 a 2,25 m |
| `WaterMist` | alfa | `ZxApplyAtmosphere` | mistura a cor do ambiente com a do sol (`_LightColor0`) | real, por `_CameraDepthTexture` | 0,45 a 2,2 m |
| `Rain` | alfa | some de 14 a 25 m | cor por `_ZxSunDir.w` | não | 0,67 a 2,43 m |
| `BladeRibbon` | alfa | nada | nada | não | não |
| `PickupGlint` | aditiva | nada | nada | não | não |
| `StormBolt` | pré-multiplicada | nada | nada | não | não |
| `ImpactInk` | pré-multiplicada com alfa × 0,84 | nada no shader; o C# apaga de 28 a 48 m | nada | não | pelo C#: 0,44 a 1,42 m (faísca), 0,31 a 1,15 m (eco) |
| `Prism` | pré-multiplicada | nada | nada | não | não |
| `Sprites/Default` | do Unity | nada | nada | não | não |

"Inerte hoje": `_ZxNook` é a textura de meia resolução (abertura do canto e profundidade da cena) que `NookShade` (`R/World/Atmosphere/NookShade.cs`) mede para a sombra dos cantos. `ZxSoftMeeting` (`S/Fire.cginc`, linha 40) lê a profundidade dela, mas devolve 1 quando `_ZxNookSize.w` é menor que 0,5, e `NookShade` (linhas 46 a 50) zera esse vetor e solta a textura em `CameraEvent.AfterForwardOpaque`, antes de qualquer transparência. O efeito na tela é [suspeita]. Ver 5.4.

### 2.3 Cor por elemento, hoje em três lugares

A tabela é de `1-direcao-de-arte.md`; aqui ficam as mesmas cores, para quem implementa (fonte: `1-direcao-de-arte.md`, seção 2.5). A receita de implementação é a 5.2.

| Elemento (runa) | `Palette.ForElement` (projétil, número de dano, `Effects`) | `ImpactCues` (borda da faísca) | `ElementEchoes` |
|---|---|---|---|
| Fogo (Brasa) | (1; 0,45; 0,10) | (1; 0,20; 0,034) | (1; 0,26; 0,055) |
| Gelo (Geada) | (0,60; 0,90; 1) | (0,18; 0,64; 1) | (0,22; 0,71; 1) |
| Raio (Faísca) | (1; 0,95; 0,40) amarelo | (0,66; 0,38; 1) violeta | (0,53; 0,29; 1) com fio (1; 0,94; 0,39) |
| Vento (Lufada) | (0,85; 1; 0,90) | (0,17; 0,88; 0,63) | (0,34; 1; 0,84) |

Outros tons em uso: golpe físico (1; 0,45; 0,09), quase igual ao fogo da `Palette`; defesa (0,48; 0,67; 0,95); defesa perfeita (0,06; 0,90; 1); rastro de lâmina (0,45; 0,88; 1), madeira (1; 0,76; 0,40), arma antiga (0,29; 1; 0,91); brilho de item (1; 0,81; 0,36). [medido] com `paleta.py` na caixa da faísca, na base: golpe físico no quadro 022, cor de luz `#e6d6b7`, matiz 39°; defesa perfeita no 181, `#a8ddd8`, matiz 174°. As faíscas de elemento nunca foram medidas: a base rodou sem `-zxelement`.

### 2.4 Tremor, parada de impacto e relógios

- **Parada** (`GameFeel.HitStop`, `R/Combat/GameFeel.cs`): 0,06 s (0,12 s em golpe furtivo ou crítico) com `Time.timeScale` 0,05. Não soma: vale o fim mais tardio.
- **Tremor** (`GameFeel.AddTrauma`): 0,12 (0,25) **por alvo** ferido pelo herói (`OnDamaged`, linhas 38 e 39); herói ferido soma `Clamp(dano/12, 0.15, 0.6)` (`R/Gameplay/PrototypeWorld.cs`); defesa perfeita 0,15 mais parada de 0,08 s; bloqueio 0,1 (`R/Player/PlayerCombat.cs`, `TryIntercept`); o Mapinguari soma até 0,6 por evento (`R/Combat/MapinguariMind.cs`), mais 0,5 e os passos em `R/Characters/MapinguariActor.cs`; queda com dano soma 0,4 e escorregão na chuva 0,2 (`R/Player/PlayerMotor.cs`, `PlayerMotor.Climbing.cs`). Soma até 1 e cai 1,4 por segundo (de 1 a 0 em 0,71 s [conta]).
- **Câmera** (`R/Player/ThirdPersonCamera.cs`, linhas 414 a 419): `shake = trauma²`; desloca até ±0,25·shake m em cada eixo e gira até ±3·shake graus, com ruído de Perlin lido em `Time.unscaledTime * 22`.

O que isso dá na tela, com a lente de 60° e a distância de 5,35 m do jogo, janela de 900 px de altura [conta]:

| Trauma | De onde vem | Desloca | Gira | Em pixels (centro; mais o giro na borda) |
|---|---|---|---|---|
| 0,12 | um golpe em um alvo | ±0,4 cm | ±0,04° | menos de 1 |
| 0,25 | golpe furtivo | ±1,6 cm | ±0,19° | ~2; +3 |
| 0,48 | um golpe em quatro alvos | ±5,8 cm | ±0,69° | ~8; +10 |
| 0,60 | herói leva 7,2 ou mais de dano | ±9 cm | ±1,08° | ~13; +15 |
| 1,00 | soma saturada: um golpe em 9 alvos ou mais, ou vários eventos juntos | ±25 cm | ±3° | ~36; +42 |

Os valores são tetos: o ruído de Perlin raramente encosta neles. Por causa do quadrado, um golpe sozinho quase não treme e a soma saturada treme cerca de 70 vezes mais [conta]: o problema de C7 mora na soma, não no golpe. O caso que satura hoje sem chefe: cada Andirá-lume tem `Health` e colisor próprios (`R/Combat/AndiraSwarm.cs`, linhas 118 a 130), e o contra-ataque que a própria captura exige (ferir de 4 a 10 morcegos) soma de 0,48 a 1,0 num quadro só [conta].

**Relógios durante a parada de impacto, no jogo.** `ImpactCues` (linha 144) mistura 62% de tempo de jogo com 38% de tempo real e anda a ~41% da velocidade [conta]; `ElementEchoes`, `BladeRibbon`, o clarão `_Hurt` e o `StormBolt` usam tempo de jogo e quase param (5%), assim como os shaders que leem `_Time` [suspeita, pelo comportamento padrão do Unity]; o trauma e o ruído do tremor usam tempo sem escala e seguem.

**Relógios na captura.** Toda sequência `-zx` liga `Time.captureFramerate` (24, 30 ou 60), que fixa o passo do tempo de jogo. O fim da parada (`GameFeel.cs`, linhas 52 e 76 a 78), a queda do trauma (linha 80), o ruído do tremor e os 38% do `ImpactCues` leem `Time.unscaledTime` ou `Time.unscaledDeltaTime`, e a documentação do Unity (`Time.captureDeltaTime`) diz que a captura **não** comanda esse relógio [leitura]. O que as capturas guardadas mostram:

- [visto] `Builds/vis/base-2/impacto/impacto.csv`: a parada de 0,08 s da defesa perfeita deixou cinco passos lentos (a pose fica presa do quadro 182 ao 187), onde a conta a 24 q/s dá dois. [visto] cinco CSV de 17/12/2026 da mesma sequência, no executável antigo (`m14a-impacto`, `m14b-impacto`, `m14c-elementos` e `m14e-impacto` em `Builds/Missao01/m14/`, e `Builds/Revisao-Corpo/antes/impacto/impacto.csv`): a mesma parada deixou um passo lento só, nos cinco. `GameFeel.cs` não mudou entre uma data e outra [leitura do histórico do git]: o código da parada é o mesmo, e o número de quadros foi um, cinco, e nunca os dois da conta.
- [medido] na base os quadros foram gravados a cada 81 ms (mediana da data de gravação dos 390 arquivos): os cinco passos lentos levaram perto de 0,43 s de parede para uma parada de 0,08 s. O relógio sem escala não seguiu o passo da captura nem o tempo entre os arquivos; por quê, é [suspeita] (o CSV não grava `Time.unscaledDeltaTime`).
- [visto] folha dos quadros 180 a 190: a faísca da defesa perfeita fica quase congelada do 183 ao 187 e some inteira no 188, enquanto a do golpe recebido se desfaz aos poucos em cinco quadros.

Consequência: em sequência capturada, quantos quadros duram a parada, o tremor e parte da faísca não sai do passo da captura e já mudou de uma rodada para outra. Não tire duração deles antes da receita 5.10.

### 2.5 Pós-processamento que pega nos efeitos

Valores e conversão (fonte: `6-luz-e-clima.md`, seções 2.11 e 5.8): bloom com intensidade 1,3, limiar 0,95, joelho 0,6, teto 2,8 e difusão 7; tonemapper Neutral; SMAA; câmera HDR. O projeto é Gamma, e o pacote converte limiar e teto com `Mathf.GammaToLinearSpace` antes de mandar ao filtro (`Bloom.cs`, linhas 171 a 176, conferido), enquanto o filtro corta o quadro ainda codificado (`Prefilter` em `Bloom.shader`, sem conversão [leitura]). Por isso o bloom **não** começa em 0,95: o limiar efetivo é 0,89, a curva começa em 0,36 e o teto fica perto de 9,6. Quanto de cada valor passa pelo filtro, antes do fator de intensidade 0,094 [conta]: 0,5 → 2%; 0,7 → 8%; 0,89 → 15%; 1,0 → 19%; 1,25 → 30%; 2,0 → 55%. Para efeito, a regra prática é: qualquer cor clara já contribui um pouco, e o halo que se nota vem das somas acima de 1, isto é, camadas pré-multiplicadas do `ImpactInk` cruzadas no mesmo ponto e o corpo com `_Hurt` (5.9).

## 3. Regras da casa

| Regra | Fonte | Por quê |
|---|---|---|
| Comece pelo discreto; nada pisca; julgue em movimento | `SKILL.md`, "Regras da casa"; memória do dono (`gosto-visual-do-dono.md`) | o dono rejeita o que alterna de quadro em quadro, e efeito chamativo disputa com a leitura da luta |
| Fumaça não é feita de círculos; fogo é gás, não pano | queixas do dono em 22/12/2026; comentários em `S/Smoke.shader` e `S/Fire.cginc`; `Docs/Regiao-Vale-Inicial.md`, "Fogo, fumaça, poços e encontros de rua" | foi o motivo de refazer os dois; partícula nova em disco repete a queixa |
| Um clarão só, sem pulso repetido | comentários em `S/StormBolt.shader` e `S/Prism.shader` | é o "nada piscando" já aplicado ao raio |
| Todo efeito elemental nasce do `ImpactResolver` | `Docs/GDD.md`, seção 14, "Forma técnica" | o mesmo evento alimenta dano, HUD, som e imagem; efeito chamado por fora fica sem parada e sem som |
| No jogo, só `GameFeel` mexe em `Time.timeScale` | comentário da classe; fora dela, só ferramentas de depuração mexem (`R/UI/DevMenu.cs`, `R/Characters/LocomotionDebug.cs`) | dois donos do tempo se atropelam |
| Toda chama fixa usa o mesmo material | `Docs/Regiao-Vale-Inicial.md`; `FireLook.Flames` | mexer em `ZxFire` muda lareira, fogão, fogueira, tocha e o fogo que pega: confira todos |
| Partícula sem luz própria acompanha o sol | comentário em `LooseProps.Puff` | senão ela brilha de noite |
| Bloom tem teto | comentário em `PostProcessSetup.cs` | pixel HDR isolado não pode vazar sobre o personagem |
| Dois heróis: efeito preso ao corpo ou ao golpe se confere com Kaya e Anahí | `SKILL.md`, "Regras da casa"; `AGENTS.md` (`-zxheroi anahi`) | braço, altura e cabelo mudam o desenho do rastro e o que a faísca cobre |
| Nível de detalhe não troca à vista | `SKILL.md`, "Regras da casa" | vale para o `LODGroup` da chama em `CampfireLook` e para todo corte de efeito por distância |
| Captura nova é código do jogo: proponha ao dono, não faça por conta própria | `SKILL.md`, "Regras da casa"; `references/bancada.md`, seção 11 | as receitas 5.7, 5.10 e 5.11 pedem isso |
| Direct3D 11; RenderDoc só com `-force-d3d11` | `AGENTS.md`; memória `renderdoc-mcp.md` | em Direct3D 12 a placa travou |
| Só vale o que foi para o executável e foi olhado | `AGENTS.md` | o editor esconde diferenças do jogo |

## 4. Sintoma → causa provável → onde olhar → como confirmar

| Sintoma na captura | Causa provável | Onde olhar | Como confirmar |
|---|---|---|---|
| Chama ou fumaça termina em linha reta contra lenha, chão ou parede | encontro suave inerte | `NookShade` (`_rest`), `ZxSoftMeeting` | foto de perto do pé do fogo; no RenderDoc, `_ZxNookSize` vale 0 no desenho da chama |
| Fumaça ou poeira "de bolinhas" | silhueta circular: `SoftParticle`, baforada do `Thermal`, borda redonda do `Smoke` quando jovem | os três shaders; tamanho em `Footprints` e `LooseProps` | foto de perto contra o céu e contra parede escura |
| Fogo parece papel balançando | o cartão inteiro inclina com o vento e pulsa em seno; gira com a câmera | vértice de `S/Flame.shader` | quadros seguidos andando em volta do fogo |
| Lareira ou fogão dentro de casa inclina com o vento de fora | o vértice da chama multiplica o vento por `1 − 0.9 * zxRoom`, mas `Flame.shader` nunca chama `ZxEnter`: `zxRoom` fica 0 | `S/Flame.shader`, `S/Atmosphere.cginc` | `-zxponto` na mesma lareira com `tempo Clear` e com `tempo Storm`, `janelas fechadas`: dentro de casa a inclinação não deveria mudar ([suspeita] até ver) |
| Golpe acerta a criatura e não sai faísca | criatura do vale não tem `CharacterAnimator` | `ImpactMotion`; `GoblinActor` e irmãos | a faísca no herói está na `-zximpact`; nas fotos de luta da criatura ela não aparece |
| Corpo da criatura fica branco com halo no golpe; pior em grupo | `_Hurt` soma no corpo inteiro e passa pelo bloom; um clarão por alvo | 5.9; `S/Goblin.shader` linha 142 | hoje só jogando: as fotos de luta pegam o clarão por sorte (seção 6) |
| Efeito aceso "colado na tela" na neblina ou ao longe | shader sem névoa | tabela 2.2 | `-zxponto` com `tempo Rain`, efeito a 30 m ou mais |
| Poeira clara de noite | emissor esqueceu o fator do dia | `Footprints.PlayStep` | herói andando na terra às 23 h |
| Onda de poeira do chefe sai rala ou só num trecho do anel | teto de 90 estourado | `MapinguariMind.RunRing`, `LooseProps` | `-zxmapinguari -zxparte golpes`: conte os trechos do anel com poeira |
| Imagem sacode demais contra grupo | trauma somado por alvo | `GameFeel.OnDamaged` | no jogo, com o dono; nenhuma sequência mostra (seção 6) |
| Na sequência capturada a parada dura um número de quadros que não bate com a conta nem com a rodada anterior | relógio sem escala dentro de `Time.captureFramerate` | 2.4, 5.10 | conte no CSV da `-zximpact` os passos lentos depois do quadro 181, em duas rodadas: a conta a 24 q/s dá dois |
| Rastro ou onda "congela" no ar no acerto | relógio de jogo parado pela parada de impacto | 2.4 | quadros seguidos do acerto |
| Chama diante do lago parece lavada | a água (3000) se desenha depois da chama (2995), que não escreve profundidade | filas em 2.2 | foto de uma chama com água atrás |
| Faísca aparece na frente de fumaça que está mais perto | `ImpactInk` (3008) depois de `Smoke` (3000) | filas | impacto atrás de uma chaminé |
| Projétil e impacto da mesma runa têm cores diferentes | três tabelas de cor | 2.3 | `paleta.py` com `--regiao` no projétil e no impacto |
| Clarão vira mancha branca com halo | camadas pré-multiplicadas somadas e bloom | `S/ImpactInk.shader`; 2.5 | vários impactos no mesmo ponto; `estabilidade.py` acusa o clarão e o "salto de luz", e o olho confere o quadro do acerto |
| Chão em volta da fogueira tremula de noite | a luz varia de 0,77 a 1,27 da intensidade, por ruído de Perlin lido em `Time.time * 5`, e é mais forte à noite | `CampfireLook` (`Fire.intensity`) | `cintilacao.py` com `--regiao` no chão, câmera parada |

## 5. Técnicas e receitas para este jogo

### 5.1 Linguagem de tinta para efeitos
- **Princípio.** O efeito é um desenho: forma chapada, borda com um pixel de suavização, dois ou três tons (corpo, borda, miolo), uma única curva de sumiço e vida curta. A forma vem de malha desenhada, não de gradiente radial macio. Menos formas, maiores e legíveis, valem mais que muitas pequenas.
- **Aqui.** A linguagem já existe: `ImpactCues` e `ElementEchoes` montam malha dinâmica e desenham com `S/ImpactInk.shader`; o rastro usa `stroke()` em `S/BladeRibbon.shader`, com largura de borda por `fwidth`. Fora dela ficaram o projétil de runa, o facho de item e o risco da flecha, todos `Sprites/Default`, a plataforma de gelo (cilindro) e as partículas em disco. Para trazer o projétil: desenhe cabeça e cauda curta como mais um tipo de eco em `ElementEchoes`, seguindo o `Projectile` vivo, em vez de inventar um terceiro sistema.
- **Custo e risco.** Vértices a mais nas listas dinâmicas (2.048 e 6.144 em `ImpactCues`; 4.096 e 12.288 em `ElementEchoes`): confira o estouro. `ImpactInk` não tem névoa nem noite (5.3), e o seu sumiço cúbico é macio: a dureza vem da forma.
- **Prova.** Quadros seguidos do tiro, do voo e do impacto na mesma folha de contato; o olho precisa reconhecer a mesma mão nos três. Hoje não há como: só a `-zxhud` lança runa de verdade, em fotos soltas (seção 6).

### 5.2 Tabela única de cor por elemento (implementação)
- **Princípio.** Uma fonte de verdade por elemento; cada sistema deriva miolo, corpo e borda por regra fixa, não por literal próprio.
- **Aqui.** A cor de cada elemento é decidida em `1-direcao-de-arte.md` (seção 2.5 e pergunta ao dono). `Palette.ForElement` é a pública; `ImpactCues` e `ElementEchoes` guardam cores próprias (2.3). Leve para a `Palette` um trio por elemento e faça os dois lerem de lá. Troque também o teste de cor em `Effects.Flash` por um parâmetro `Element`. Hoje os dois que pedem raio (`WeatherEffects`, `WaterVolume`) passam a própria `Palette.ForElement(Lightning)` e por isso acertam; quem passar o amarelo por literal ou um tom derivado cai na onda comum, sem erro nenhum. E a cor passada nem chega à tela: para os quatro elementos, `ElementEchoes.Area` troca pela sua.
- **Custo e risco.** Baixo no código. A HUD (ícones e números de dano) precisa acompanhar.
- **Prova.** `paleta.py` com `--regiao` no projétil, no impacto e no eco do mesmo elemento: o matiz dominante coincide. Repita de dia e de noite (C5).

### 5.3 Efeito que respeita névoa e noite
- **Princípio.** O que emite luz mantém o matiz, mas perde contraste com a distância como todo o resto; o que não emite (poeira, fumaça, respingo) recebe a luz da hora.
- **Aqui.** Há duas funções em `S/Atmosphere.cginc`: `ZxFogAmount` (a `Flame` multiplica a presença por `1 − névoa`) e `ZxApplyAtmosphere` (tinta do ar mais névoa, usada por `Smoke`, `SoftParticle` e `WaterMist`; não escurece de noite). Para os emissores sem névoa (tabela 2.2), inclua `Atmosphere.cginc`, leve a posição de mundo ao vértice e multiplique o alfa por `1 − ZxFogAmount`: é por vértice e barato. Para os não emissores há hoje duas fórmulas de dia (`Smoke`: `lerp(0.20, 1, saturate((_ZxSunDir.y + 0.20) / 0.40))`; `LooseProps.Puff`: `Lerp(0.18, 1, Clamp01(_ZxSunDir.y * 4))`) e a pegada não tem nenhuma. Leve o fator para o shader, uma vez só, e tire-o do C# para não escurecer duas vezes.
- **Custo e risco.** As fagulhas da fogueira usam o mesmo `WaterSpray.SoftMaterial` (`CampfireLook.cs`): se o shader passar a escurecer de noite, elas apagam. Dê a elas material próprio ou uma propriedade como o `_Sky` do `Smoke`. `_ZxAmbient` carrega, pelo comentário em `S/Atmosphere.cginc`, o multiplicador de cor do lado da sombra: usá-lo dá também a cor da hora, não só o valor; combine com `6-luz-e-clima.md` antes de ler um global a mais.
- **Prova.** O mesmo efeito às 10 h, 18,3 h e 23 h, com `tempo Clear` e `tempo Rain`, a 5 m e a 40 m. Bom: ao longe o efeito afunda no ar como a árvore ao lado; de noite a poeira não é mais clara que o chão iluminado (C5, C6). Para fogo e fumaça basta o `-zxponto`; para efeito de combate, só com a sequência nova de 5.7.
- **Na migração.** As globais `_Zx*` são do projeto e vão com ele; muda quem as escreve.

### 5.4 Encontro suave por profundidade
- **Princípio.** Multiplique o alfa por `saturate((profundidade da cena − profundidade do fragmento) / alcance)`: o cartão nunca mostra a linha onde entra na geometria.
- **Caminho A, reviver `_ZxNook`.** Em `NookShade`, o buffer `_rest` (que zera `_ZxNookSize` e faz o `ReleaseTemporaryRT`) é preso à câmera em `CameraEvent.AfterForwardOpaque`; prenda-o em `AfterForwardAlpha`, no `AddCommandBuffer` e no `RemoveCommandBuffer`. `ZxSoftMeeting` volta a funcionar como foi escrita (meia resolução, o mais fundo de três vizinhos, alcance de 0,09 a 0,30 m). Continua desligado em câmera ortográfica, com `QualitySettings.GetQualityLevel() < 1` e com `NookShade.Asleep` (linha 72). Risco: outra câmera que desenhe no meio do quadro lê a textura por mais tempo; mantenha o zerar, só mais tarde.
- **Caminho B, `_CameraDepthTexture` (mais fácil de migrar).** É a receita de `S/WaterMist.shader`: `LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, …))` contra a profundidade do fragmento, com `smoothstep(0, _Contact, …)`. A câmera já pede `DepthTextureMode.Depth` (`PrototypeWorld.cs`). Custa uma amostra por fragmento. Limite do Built-in, pela documentação do Unity: essa textura é desenhada com o passe `ShadowCaster` e só com filas até 2500; cenário sem esse passe não suaviza nada.
- **Na migração.** `CameraEvent` e `CommandBuffer` de câmera viram passes do renderizador no URP, e a profundidade da cena precisa ser ligada no asset do pipeline [suspeita: conhecimento geral, conferir na hora]. `ZxSoftMeeting` usa o `w` de `SV_POSITION` como profundidade linear: vale no Direct3D 11 de hoje; reconfira se a API mudar.
- **Prova.** Foto de perto do pé de uma fogueira e de uma lareira antes e depois; `comparar.py` com `--regiao` no pé do fogo deve mostrar mudança só ali. Depois do conserto pelo caminho A, a ordem `cantos fora` do `-zxponto` desliga o encontro e dá o "antes" no mesmo executável (a sombra dos cantos do cenário some junto: olhe só o pé do fogo).

### 5.5 Limite de tremor em luta contra grupo
- **Princípio.** O modelo de trauma (soma, teto, quadrado) é bom, mas cada fonte precisa de orçamento: o que o jogador causa muitas vezes por segundo não pode chegar ao teto reservado ao evento raro. O giro da câmera incomoda mais que o deslocamento, porque mexe o horizonte inteiro.
- **Aqui.** Três medidas independentes, da menor para a maior: (1) em `GameFeel.OnDamaged`, orçamento por golpe: o primeiro alvo soma 0,12 e os seguintes do mesmo quadro uma fração; (2) teto por fonte: `AddTrauma(valor, teto)`, com acertos do herói parando num teto baixo e eventos do chefe podendo ir a 1; (3) em `ThirdPersonCamera`, baixar o giro de ±3° sem mexer no deslocamento.
- **Custo e risco.** Código pequeno; o valor é gosto do dono. Leve três versões com tetos diferentes (a tabela de 2.4 ajuda a escolher) para ele jogar e apontar. Não achate os eventos do Mapinguari sem perguntar: são fortes de propósito.
- **Prova.** Só com a câmera do jogo ligada e com o relógio de 5.10: sem ele, a duração do tremor na sequência não é a do jogo nem se repete com garantia, e só vale o dono jogando. Grave o `Trauma` por quadro num CSV (ainda não existe) e passe os quadros por `estabilidade.py --qps N`: o "tremor" em pixels (p95 e maior) e as inversões de sentido caem em relação ao antes; no olho, o herói não sai do terço central e o horizonte não gira à vista em luta comum.

### 5.6 Partícula sem "disco" e fogo que não parece papel
- **Princípio.** Fumaça e poeira convencem quando a silhueta é quebrada e diferente em cada partícula, há dois tons (lado da luz, lado da sombra) e os tamanhos variam. Fogo convence quando a silhueta muda de forma (línguas que se soltam), o movimento é fluxo para cima e nada tem período regular.
- **Aqui, fumaça e poeira.** `S/Smoke.shader` já rasga a baforada com ruído e clareia o lado do sol, mas parte de uma borda redonda (`1 − smoothstep(0.66, 1, length(p))`) e o rasgo cresce com a idade: baforada jovem ainda é quase um disco. Desloque o centro e a borda pelo ruído e use o `StableRandomX` (já enviado nos fluxos de vértice de `FireLook.Smoke`) para que duas baforadas não tenham o mesmo contorno. Para poeira, duas saídas: uma variante rasgada do `SoftParticle` com uma oitava de ruído, ou menos partículas e mais traço de tinta no chão (a onda de poeira de `ElementEchoes` já existe). A queixa do dono já dá a direção (sem disco): faça a menor das duas e mostre.
- **Aqui, fogo.** `ZxFire` rola três oitavas para cima (bom). O que pode dar "papel" está no vértice de `S/Flame.shader`: o topo do cartão inclina com `_ZxWind`, a altura pulsa em dois senos de período fixo e o cartão gira com o olho. A fórmula do vento já cresce com o quadrado da altura, mas o cartão tem só 4 vértices (`CampHearth.Lick`) e entre eles a dobra vira reta: leve o cisalhamento para o fragmento (a base fica, a ponta dobra) ou dê fileiras de vértices ao cartão, e troque o seno por ruído lento. Dentro de casa o vento deveria quase sumir e não some (seção 4). Tudo isto é [suspeita] até ser visto em movimento.
- **Custo e risco.** `Smoke` já calcula cerca de sete ruídos por pixel e uma chaminé chega a 84 baforadas que crescem 4,2×: meça com a ordem `medir` do `-zxponto` ao lado de uma chaminé e passe o número a `8-desempenho.md`. Mexer em `Fire.cginc` muda todas as chamas.
- **Prova.** Foto de perto contra o céu e contra parede escura, de dia e de noite, e quadros seguidos dando a volta no fogo.

### 5.7 Capturar um efeito curto de modo que dê para julgar
- **Princípio.** Pelo menos quatro quadros dentro da vida do efeito, quadros seguidos, mesma semente, câmera parada para julgar forma e câmera do jogo para julgar tremor, folha de contato para o olho e uma rodada repetida para saber o ruído.
- **A conta [conta].** Quadros que cada coisa ocupa, para o que anda só pelo tempo de jogo:

| Efeito (relógio de jogo) | Vida | a 24 q/s | a 30 q/s | a 60 q/s |
|---|---|---|---|---|
| cauda do rastro de estocada | 0,074 s | 1,8 | 2,2 | 4,4 |
| cauda do rastro comum | 0,107 s | 2,6 | 3,2 | 6,4 |
| cauda do rastro pesado; clarão de dano | 0,148 e 0,16 s | 3,6 a 3,8 | 4,4 a 4,8 | 9 a 9,6 |
| eco de runa | 0,16 a 0,42 s | 3,8 a 10 | 4,8 a 12,6 | 9,6 a 25 |
| relâmpago | 0,425 s | 10 | 12,8 | 25,5 |

  A vida do rastro é a da cauda: ele fica na tela enquanto a ponta da arma passa de 1,5 m/s, mais essa cauda ([visto] na base: no golpe pesado ele ocupa os quadros 296 a 299). Parada de impacto, tremor e faísca ficam fora da tabela: na captura eles leem, no todo ou em parte, um relógio que ela não comanda (2.4).
- **Aqui.** As sequências de efeito gravam a 24 q/s, e as de luta salvam fotos espaçadas (seção 6): servem para dizer "apareceu", não para julgar a forma. **Falta** uma sequência de luta, e ela pede código no jogo. O que ela precisa ter: `Time.captureFramerate = 60`; quadros seguidos; a câmera do jogo ligada e a HUD fora; três ou quatro criaturas do vale paradas ao alcance do golpe (de uma mão, ~2,1 m à frente [conta de `ResolveSwing`: alcance 1,7 m, esfera de raio 0,7 × alcance centrada a 0,55 × alcance]); golpe, pesado, as quatro runas por `Pilot.ScriptedRune` 0 a 3 e um arremesso; de dia, às 23 h e na chuva; semente fixa; e um CSV com `Trauma`, `Time.timeScale` e `Time.unscaledDeltaTime` por quadro. Depende da receita 5.10. `references/bancada.md` (seção 11) já lista a "luta repetível": proponha ao dono, registre com `BuildCapture.Register` como as outras e documente lá.
- **Custo e risco.** `LooseProps.Puff` e o aviso de raio usam `UnityEngine.Random` sem semente, e o que lê o relógio sem escala pode cair em quadros diferentes de uma rodada para outra: duas rodadas iguais já diferem. `ImpactCues` sorteia com sequência própria, então a forma repete e o instante não. Rode sempre o piso.
- **Prova.** Folha de contato com `folha.py` nos quadros do efeito, `estabilidade.py` na sequência inteira e `comparar.py` com `--piso` (comandos na seção 6).

### 5.8 Ordem entre transparências escrita, não acidental
- **Princípio.** Quando a ordem vem da fila, o número da fila é decisão de arte: superfícies (vidro, água) primeiro, volumes (fumaça, névoa) depois, traços que emitem por último. Dentro de uma fila, objeto grande ordena mal, porque vale a distância do centro.
- **Aqui.** A lista de 2.2 é a ordem real. Antes de criar um shader de efeito, escolha a fila por essa lista e escreva o motivo num comentário ao lado da tag. Os dois casos a vigiar: chama (2995) diante de água (3000, alfa, sem escrever profundidade), que a água pinta por cima; e traço de tinta (3008) atrás de fumaça próxima.
- **Na migração.** A tag `Queue` e a ordenação continuam valendo no URP [suspeita: conhecimento geral]. No Built-in, um efeito que precise entrar entre os opacos e as transparências, sem depender de fila, pode ser desenhado por `CommandBuffer` em `CameraEvent.AfterForwardOpaque` ou `BeforeForwardAlpha` (o mecanismo que `NookShade` já usa).
- **Prova.** Duas fotos do mesmo par (chama com água atrás; faísca atrás de fumaça) antes e depois; no RenderDoc, a ordem dos desenhos na lista. `estabilidade.py` aponta como "estalo" o quadro em que duas transparências trocam de ordem.

### 5.9 Clarão de dano e orçamento de faíscas por golpe
- **Princípio.** Em luta cheia a imagem tem hierarquia: primeiro o aviso do golpe inimigo, depois a confirmação do acerto do jogador, por último o enfeite. O aviso de acerto precisa de orçamento: curto, local e contado. Quando vários coincidem, os de baixo perdem luz, estilhaços e duração; ninguém soma sem limite.
- **O que um acerto do herói faz hoje [leitura].** Por alvo ferido (`PlayerCombat.ResolveSwing` chama `ImpactResolver.NotifyDamaged` para cada um): parada, que não soma; +0,12 de trauma, que soma (2.4); o número de dano da HUD; e uma de duas respostas desenhadas. Alvo com `CharacterAnimator` (inimigo da ilha, sentinela): uma rajada de `ImpactCues` no peito. Criatura do vale: nenhuma faísca; o corpo inteiro acende com `_Hurt` (2.1) e o traço fica de fora. As rajadas são 8 no máximo e a luz pontual é **uma só** para todas; o que soma é a tinta: `ImpactInk` é pré-multiplicado com alfa × 0,84, e camadas cruzadas clareiam mais que uma.
- **Contra o bloom [conta].** Um corpo iluminado em 0,6 mais o clarão de (0,65; 0,56; 0,46) chega a 1,25, e perto de 30% disso passa pelo filtro (fonte da curva: `6-luz-e-clima.md`, seção 2.11): o corpo todo ganha halo. Golpe em N criaturas acende N corpos no mesmo quadro, e o combo repete a cada acerto. Que isso incomode é [suspeita]: nenhuma captura mostra (seção 6).
- **Orçamento, por golpe do herói.** (1) Uma rajada inteira, a do alvo mais perto do centro do golpe; as outras sem o clarão e com menos estilhaços. (2) O clarão entra uma vez por golpe, não por alvo. (3) Clarão de corpo: força cheia só no alvo principal e reduzida nos outros, com a soma abaixo de onde o bloom pesa. (4) Tremor contado por golpe (5.5). (5) Quando a criatura ganhar faísca no ponto do golpe, o clarão de corpo pode cair para a borda. Os valores são do dono: leve antes e depois.
- **Quem faz o quê.** Trocar a soma do `_Hurt` por mistura com teto, pôr o clarão só na borda e gravar o ponto do golpe no material é a receita T7 de `4-criaturas.md` (o shader do bicho é de lá). Daqui: a contagem por golpe (`ResolveSwing` já tem a lista de alvos do golpe), a faísca na criatura (`ImpactCues.Emit` chamado pelo ator, no ponto do golpe) e os tetos.
- **Custo e risco.** Pequeno no código; muda a sensação de acerto múltiplo. Clarão de corpo fraco sem faísca deixa o acerto sem confirmação: faça os dois juntos.
- **Prova.** Quadros seguidos de um golpe em três ou quatro alvos (pede a sequência de 5.7): herói e alvos visíveis em todos os quadros. `estabilidade.py --qps N` conta os clarões por segundo na tela e na pior de 12 regiões e dá o "salto de luz"; ele usa a média de cada região, então um clarão forte e pequeno escapa: a folha de contato decide, e `paleta.py` com `--regiao` no corpo dá o `y95` no quadro do acerto.

### 5.10 Relógio que a captura comanda
- **Princípio.** Só se mede um efeito quando cada quadro capturado corresponde a um instante certo do jogo. Tudo o que anima a imagem precisa ler um relógio que a captura controla, e todo sorteio precisa de semente.
- **Aqui.** O relógio certo já existe: `PlayerInputReader.PresentationDelta` (`R/Player/PlayerInputReader.cs`, linhas 14 a 17) devolve `Time.captureDeltaTime` quando `Time.captureFramerate` é maior que 0 e `Time.unscaledDeltaTime` no jogo normal. Lente, mira, HUD e câmera livre já o usam (`ThirdPersonCamera.cs` linha 219, `PlayerTargeting`, `GameHud`, `FreeFlight`). Ficaram de fora os três que importam aqui: `GameFeel` (fim da parada, câmera lenta, queda do trauma), o ruído do tremor em `ThirdPersonCamera` (linha 417) e os 38% do `ImpactCues` (linha 144). Receita: `GameFeel` acumula um relógio próprio somando `PresentationDelta` a cada `Update` e compara com ele em vez de `Time.unscaledTime`; o ruído do tremor lê esse mesmo relógio; `ImpactCues` troca `Time.unscaledDeltaTime` por `PresentationDelta`. No jogo nada muda; na captura, a parada de 0,06 s passa a durar o mesmo em toda rodada e em toda máquina: 1,4 quadro a 24 q/s e 3,6 a 60 [conta].
- **Custo e risco.** Três arquivos, poucas linhas, no mesmo assembly (`Zeldexile.Runtime`; o auxiliar é `internal`). O som do impacto (`ImpactCues.Play`) também lê `Time.unscaledTime`; deixe-o como está. Confira no jogo que `GameFeel.SlowMotion` e a velocidade do menu de desenvolvimento (`R/UI/DevMenu.cs`) continuam iguais. É código do jogo: pede o sim do dono e build.
- **Prova.** Duas rodadas de `-zximpact` no mesmo executável: no CSV, a parada da defesa perfeita deixa dois passos lentos nas duas, nos mesmos quadros, e `comparar.py` entre elas cai para o piso das capturas paradas. Antes do conserto, parada e tremor só se julgam no jogo.

### 5.11 Quanto o efeito encobre o herói
- **Princípio.** Rode a mesma luta duas vezes, com o mesmo passo e a mesma semente, uma com os efeitos e outra sem, e meça na área do herói quanto a imagem muda. Efeito bom confirma o acerto sem tapar quem o jogador precisa ler.
- **Aqui.** Faltam três peças, todas código do jogo: a luta repetível (5.7), o relógio de 5.10 e uma bandeira que desligue os desenhos de efeito sem mexer na luta (desligar os `MeshRenderer` de `ImpactCues`, `ElementEchoes` e `BladeRibbon` basta para os de tinta). Sem máscara de personagem, use uma caixa fixa: com câmera roteirizada o herói fica no mesmo lugar do quadro. A Anahí tem cabelo comprido em movimento: a caixa dela é outra, e o que encobre um pode não encobrir o outro.
- **Prova.** `comparar.py` entre "sem" e "com", com `--piso` de uma segunda rodada "sem" e `--regiao` na caixa do herói, olhando a imagem lado a lado nos quadros do acerto; `paleta.py` com `--regiao` na mesma caixa: a luminância e a cor não podem saltar para as do efeito. Ponto de partida vindo de pesquisa, não regra da casa: o herói não fica com mais de 40% da caixa alterada por mais de 10 quadros seguidos.

## 6. Como capturar e o que olhar

Gramática do `-zxponto`, lista de bandeiras, limite de janelas, as duas formas de tirar a imagem e o RenderDoc estão em `references/bancada.md`. Rode as capturas com `bateria.py`, que respeita o limite de 2 janelas e não captura com Unity em batch aberto. O antes se captura e se mede no mesmo dia, antes de editar; a base de 23/12/2026 é ponto de partida (`references/bancada.md`, seção 8). Tudo abaixo é [leitura] dos arquivos de captura em `R/Gameplay/`, salvo marca.

**O que cada captura prova de C7 e o que não prova**

| Captura | Quadros e câmera | Prova | Não prova |
|---|---|---|---|
| `-zximpact` (com `-zxelement`, os quatro golpes recebidos viram fogo, gelo, raio e vento) | 390 seguidos, 24 q/s; câmera roteirizada em volta do herói; HUD fora; sem inimigo em cena; CSV com pose e ação | forma e cor da faísca no herói (quadros 22, 47, 72, 97), do bloqueio (156) e da defesa perfeita (181, a única parada de impacto da sequência); rastro do ataque e do pesado; clarões, estalos e salto de luz por `estabilidade.py` | tremor (a câmera do jogo está desligada); duração da parada (2.4); golpe do herói que acerta; faísca ou clarão em criatura; noite, chuva e névoa (a sequência não fixa a hora) |
| `-ilha -zxrunas` | 430 seguidos, 24 q/s; roteirizada, troca de vista no 082; HUD fora | eco do raio com dois saltos e fogo pegando na grama, na ilha: clarões e estalos | projétil, gesto de lançar, Geada, Lufada (os impactos entram direto por `ImpactResolver.Resolve`); tremor; o vale |
| `-zxsquall` (`-zxsample` reduz) | 336 seguidos, 24 q/s; roteirizada; cortes secos em 078 e 167 | relâmpago no quadro 125 e chuva: meça com `--trecho 79-166` | o aviso de raio no metal (a tempestade acaba aos ~10 s de jogo, antes dos 16 s do primeiro sorteio, e o herói está sem metal [conta]); tremor |
| `-zxduel` | 216 seguidos, 24 q/s; câmera do jogo com trava de mira; sentinela a 5,6 m | a câmera do jogo sem golpe nenhum: é a linha de base do "tremor" de `estabilidade.py` | acerto do herói: ele trava a mira, anda de lado, recua e guarda, e não golpeia |
| `-zxdodge` | 238 seguidos, 24 q/s; câmera do jogo; HUD fora; CSV | esquivas (51, 78, 103, 129) e dois apertos de ataque (126, 135) no ar | acerto: a sentinela nasce a 5,6 m e o golpe alcança ~2,1 m. Nos dois CSV antigos em `Builds/Revisao-Corpo` (17 e 18/12/2026, herói antigo) o herói golpeia a 6,7 m dela ou mais [conta sobre as colunas de posição e de rumo] |
| `-zxfield` | 192 seguidos, 24 q/s; câmera do jogo; herói anda, corre e pula | a câmera do jogo em movimento, sem luta | qualquer efeito de combate |
| `-zxbow` | 132 seguidos, 24 q/s; mira por cima do ombro; 2 tiros (53 e 90) | flecha e risco em voo, em quadros seguidos | acerto em alvo [suspeita: o que há na frente não foi conferido]; noite |
| `-zxandira` | 30 q/s; fotos `-contra-N-M` a cada 4 quadros; câmera própria | o único golpe do herói que acerta criatura do vale: o contra-ataque fere de 4 a 10 morcegos | tremor (a câmera do jogo está desligada, e é o caso que satura: 2.4); quadros seguidos; faísca e clarão de corpo (o morcego não tem nenhum dos dois: ferido, vira pó, `_Fate` em `S/Andira.shader`) |
| `-zxgoblin`, `-zxbugio`, `-zxslime`, `-zxflamirubu` | 30 q/s; 1 foto a cada 10 quadros; câmera do jogo desligada (a do goblin, ligada só nos 20 primeiros quadros) | pó e pose de luta, para o olho | o clarão de dano, salvo por sorte (0,16 s contra 0,33 s entre fotos [conta]; [visto] em `Builds/goblin/jogo/g-luta-19..24.png`, de 19/12/2026, nenhuma o pegou); no goblin o dano é roteirizado (`TakeDamage` direto), sem parada, tremor nem faísca |
| `-zxcamp` | luta a 30 q/s, 1 foto a cada 15; câmera do jogo e HUD ligadas; o herói só fica parado | o lado "herói apanha de vários", para o olho | tremor medido; herói golpeando |
| `-zxmapinguari -zxparte golpes`, `raio` ou `luta` | 30 q/s; 1 foto a cada 9 quadros (golpes) ou 30 (luta); câmera do jogo desligada | onda de poeira, tremor de chão e `Prism`, para o olho | o tremor de câmera do chefe; quadros seguidos |
| `-zxpesado -zxtri` | 60 q/s; um quadro sim, outro não; de três lados, fora da tela | o rastro do pesado com o dobro de quadros | traço como no jogo (desenho fora da tela: `references/bancada.md`, seção 3) |
| `-zxtrava`, `-zxhud` | fotos soltas | que a flecha, a Brasa e a Faísca existem | forma em movimento; na `-zxtrava` o goblin cai por `TakeDamage(9999)` roteirizado |

**Prova de C7 hoje.** Medido e olhado, só isto: faísca, bloqueio, defesa perfeita e rastro no Kaya, de dia, sem inimigo. [medido] `estabilidade.py --qps 24` nos 390 quadros de `Builds/vis/base-2/impacto/`: 0 clarões por segundo na tela, 1 na pior região, salto de luz de 1,2% (entre o 180 e o 181, o quadro da defesa perfeita), nenhum estalo; o "tremor" de 4 px de mediana é a câmera roteirizada passeando. **Não existe captura em que um golpe do herói acerte um alvo com a câmera do jogo ligada, em quadros seguidos.** Para a luta cheia, que é o caso pedido pelo dono, tudo o que este arquivo diz é leitura e conta (nota 1 da escala de `references/rubrica.md`). Faltam três peças, todas código do jogo, para propor ao dono (`references/bancada.md`, seção 11): o relógio de captura (5.10), a sequência de luta (5.7) e a chave que desliga os efeitos (5.11).

**Habilidades e efeitos sem captura** (23/12/2026)

| Habilidade ou efeito | O que existe | O que falta |
|---|---|---|
| Brasa | lançada pelo caminho do jogador só na `-zxhud` (`Pilot.ScriptedRune = 0`; foto `-2`, 0,55 s reais depois), solta, de dia, com a HUD; o impacto de fogo entra direto na `-ilha -zxrunas` | tiro, voo e impacto em quadros seguidos; noite; chuva |
| Faísca | lançada na `-zxhud` (`ScriptedRune = 2`, 0,3 s reais antes da foto `-2`); o eco com saltos entra direto na `-ilha -zxrunas`. [visto] `Builds/Windows/hud/hud-2.png`: as duas runas gastas na HUD e um projétil só à vista | o projétil, que a 40 m/s anda 1,7 m por quadro a 24 q/s [conta]; a 60 q/s seriam 0,67 m |
| Geada | lançada na `-zxhud` (`ScriptedRune = 1`, 0,75 s reais antes da foto `-6`: o tiro já andou 13,5 m [conta]); a única foto `-6` em `Builds/` é de 17/12/2026, de uma versão antiga da captura, sem runa lançada [visto `Builds/VerificacaoBussola/bussola1-hud-6.png`] | projétil, eco de gelo e impacto: nunca vistos |
| Lufada (cone) | nenhuma captura lança: `ScriptedRune = 3` não aparece no código. Só a faísca de contato cor de vento, no quadro 97 da `-zximpact -zxelement` | o vendaval de `ElementEchoes` e o empurrão |
| Plataforma de gelo | nenhuma: nenhuma captura resolve gelo sobre água | forma, nascer e sumir |
| Arma arremessada (tecla G) | nenhuma: `PlayerInputReader` não tem arremesso roteirizado | o cubo em voo e a queda; pede uma entrada `Scripted` nova |
| Flecha | `-zxbow` e `-zxtrava` (`-arco-1..4`) | acerto em alvo; noite |
| Runa, golpe e faísca de noite, na chuva e na névoa | nenhuma sequência de combate fixa hora ou clima | tudo |
| Câmera lenta da esquiva perfeita (`SlowMotion` 0,25) e foco no ar (0,3) | a `-zxdodge` esquiva sem ataque inimigo | as duas |

O que a tabela pede cabe na sequência de 5.7. Até ela existir, magia e habilidade se julgam jogando, e o relatório diz isso.

**Dois heróis.** `-zxheroi anahi` vale em qualquer captura, e `bateria.py --herois kaya,anahi` roda cada uma com os dois e nomeia `<nome>-kaya` e `<nome>-anahi`. O que muda com o herói [leitura]: a faísca do golpe recebido nasce no peito do rig de cada um; o rastro segue a lâmina na mão de cada um; runa e arma arremessada saem de 1,3 m acima dos pés para os dois, sem olhar a mão (se o tiro da Anahí nasce fora da mão é [suspeita]); a flecha sai da corda do arco de cada um. Estado: a base rodou `-zximpact` só com o Kaya e sem `-zxelement` ([visto] `Builds/vis/base-2/bateria.json`), e não há em `Builds/vis`, `Builds/anahi` nem `Builds/Windows` nenhuma sequência de efeito com ela.

**Fogo, fumaça, clima e itens**

| Captura | Mostra | Não mostra |
|---|---|---|
| `-zxponto <roteiro>` | qualquer ponto, hora e clima (`tempo Clear`, `Cloudy`, `Rain`, `Storm`), `cantos fora` ou `dentro`, `medir` | quadros seguidos: cada `foto` espera 24 quadros |
| `-zxcamp` | fogueiras dos três acampamentos de dia (`vista-1..3`, `lado-1..2`) e uma de noite (`noite`, 21,5 h; a hora é fixada, o clima não); `<nome>-itens` com 6 itens e 3 frascos no chão | movimento do fogo; o pulso do facho de item (é foto) |
| `-zxlugares` | lareiras, fogões e chaminés no lugar | movimento |
| `-zxqueda` | névoa de cachoeira: o encontro suave que funciona, para comparar | chama |
| `-zxsoltos` | respingo de barril e poeira de cacos; 60 q/s, fotos espaçadas | quadros seguidos |
| `-ilha -zxloot`, `-zxpickup` | 156 quadros na ilha e um close de cada arma caída; 237 seguidos a 24 q/s do herói recolhendo 4 materiais no vale | noite |

Roteiro para o pé da fogueira do Acampamento da Entrada (marco em u 510, v 122 de `vale_inicial.json` [leitura]; [visto] `Builds/vis/base/cor-kaya/cor-kaya-cor-limpo-2300-jogo.png`: a fogueira com panela está ali, a uns 10 m de onde o herói nasce; ajuste o enquadramento pela primeira foto). Salve em `Builds/vis/<assunto>/fogo.txt`:

```
tempo Clear
foto fogo-dia 10 507 ~1.2 119 510 ~0.4 122 30
foto fogo-noite 23 507 ~1.2 119 510 ~0.4 122 30
cantos fora
foto fogo-noite-sem-cantos 23 507 ~1.2 119 510 ~0.4 122 30
```

Enquanto o encontro suave estiver inerte, a terceira foto deve mostrar o pé do fogo igual ao da segunda: é a confirmação barata do item 1 do diagnóstico. O mirante `entrada` de `roteiros/matriz-luz-clima.txt` fica a ~21 m desse acampamento, na borda direita do quadro [conta]: serve de vista de longe do fogo e da fumaça em cada hora e clima, não de prova de perto.

Comandos, da raiz do repositório. A bateria cria uma pasta por captura e por herói, e os quadros saem como `<nome>-<herói>-NNN.png`; os programas aceitam curinga entre aspas.

```
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes --herois kaya,anahi "impacto:-zximpact" "elementos:-zximpact -zxelement" "esquiva:-zxdodge" "arco:-zxbow"
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes "fogo:-zxponto Builds/vis/<assunto>/fogo.txt"
python .claude/skills/salceda-stylized-rendering-director/scripts/folha.py --saida Builds/vis/<assunto>/antes/folha-golpe-kaya.jpg --colunas 5 --recorte 0.36,0.20,0.64,0.60 "Builds/vis/<assunto>/antes/impacto-kaya/impacto-kaya-02[0-9].png"
python .claude/skills/salceda-stylized-rendering-director/scripts/estabilidade.py --qps 24 --saida Builds/vis/<assunto>/antes/impacto-kaya-estalos.jpg "Builds/vis/<assunto>/antes/impacto-kaya/impacto-kaya-[0-9][0-9][0-9].png"
python .claude/skills/salceda-stylized-rendering-director/scripts/paleta.py --regiao faisca=0.44,0.30,0.56,0.47 Builds/vis/<assunto>/antes/impacto-kaya/impacto-kaya-022.png
python .claude/skills/salceda-stylized-rendering-director/scripts/comparar.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2 --saida Builds/vis/<assunto>/comparacao
```

Na `-zximpact` o herói leva os golpes nos quadros 22, 47, 72 e 97, defende do 121 ao 196 (bloqueio no 156, defesa perfeita no 181), aperta o ataque no 206 e o pesado no 282 [leitura]. O primeiro aperto só saca a espada: na base o golpe `Attack1` foi do quadro 242 ao 280 e o pesado do 282 ao 315 ([visto] `Builds/vis/base-2/impacto/impacto.csv`, coluna `clip`). Recortes que serviram na base, em fração do quadro: golpe recebido `0.36,0.20,0.64,0.60`; escudo `0.36,0.26,0.60,0.62`. Monte uma folha por trecho e por herói; a folha é para achar o quadro, e o julgamento se faz abrindo o PNG.

**Imagem boa:** a forma do efeito se lê num quadro só; a cor é a do elemento em todos os estágios; o efeito afunda na névoa junto com o cenário; o pé do fogo se desfaz na lenha; o herói continua sendo a coisa mais legível do quadro, com os dois heróis. **Imagem ruim:** disco, linha reta de corte, halo branco, corpo de criatura chapado de claro, cor que muda entre o tiro e o impacto, efeito mais claro que tudo à noite, quadro em que não se acha o herói.

**Checagens.** C7 é deste arquivo (critério em `references/rubrica.md`, C7). C5 em parte: cor do efeito contra a paleta do lugar e da hora (`paleta.py`). C6 em parte: fogo, fumaça, poeira e runa ao amanhecer, ao anoitecer e na chuva. C8: ordem `medir` ao lado do efeito e `custo.py`. C9, antes e depois de cada implementação: `comparar.py` com `--piso` em toda mudança.

## 7. Critérios de aceite

- A mudança foi para o executável e alguém abriu as imagens.
- **Dois heróis.** Efeito preso ao corpo ou ao golpe (faísca no peito, rastro, tiro de runa, flecha, arremesso, clarão de dano no herói) foi capturado com `--herois kaya,anahi` e olhado nos mesmos quadros de cada um, lado a lado: a faísca nasce no peito, o rastro acompanha a lâmina do começo ao fim do golpe, o tiro sai da mão, e o efeito não tapa o rosto nem se perde no cabelo. Os números de `estabilidade.py` vêm um por herói. Para efeito do mundo (fogo, fumaça, chuva) basta um herói, e o relatório diz qual.
- Todo efeito de menos de 0,2 s foi julgado em pelo menos quatro quadros seguidos do quadro real do jogo (`ScreenCapture.CaptureScreenshot`), não em foto solta; se a sequência não dá quatro quadros (tabela de 5.7), o relatório diz isso em vez de aprovar.
- `estabilidade.py` na sequência do efeito (fonte: `references/rubrica.md`, C7): nunca mais de 3 clarões por segundo, na tela ou em qualquer das 12 regiões; pelo gosto da casa, 1 ou menos fora do quadro do golpe, e nenhum pulso periódico visível. Cada "estalo" que o programa aponta foi aberto e explicado. Salto de luz e tremor não pioram em relação ao antes (base do Kaya: 0, 1, 1,2%, nenhum estalo).
- Clarão de dano e faísca: no quadro do acerto, o corpo do alvo não tem área branca chapada nem halo que cubra o vizinho, e um golpe em vários alvos não acende mais de um clarão inteiro (5.9).
- De perto (1 a 2 m), nenhum cartão mostra linha reta contra o cenário: na foto do pé do fogo, a base da chama some dentro da lenha sem aresta horizontal.
- Às 23 h, partícula sem luz própria não é mais clara que o chão iluminado ao lado (`paleta.py` com `--regiao` na poeira e no chão vizinho: o `y50` da poeira não passa o do chão); a 40 m na névoa, o efeito perde contraste como a árvore ou a pedra ao lado dele.
- Projétil, impacto e eco do mesmo elemento caem na mesma família de cor: em `paleta.py`, o matiz da cor de luz de cada um (`matiz_luz` no JSON) fica junto dos outros (o limite em graus é de `1-direcao-de-arte.md`). Hoje a Faísca reprova por leitura: amarelo no projétil, violeta no impacto.
- Tremor: o teto é do dono. Até ele decidir, relate o pico de `Trauma` e o que a tabela de 2.4 dá em pixels. Ponto de partida vindo de pesquisa, não regra da casa: pico de até 1,5% da altura da tela, o que corresponde a trauma 0,6 aqui [conta].
- Parada de impacto e tremor só foram julgados em sequência depois do relógio de 5.10; antes disso, quem julga é o dono jogando, e o relatório dá nota 1 ao que não foi visto.
- Nenhum teto de partícula estoura num uso normal: a soma dos pedidos em um segundo cabe no teto, ou o efeito foi redesenhado.
- Custo: `medir` antes e depois, comparado por `custo.py` com `--piso` (sem `--piso` o programa supõe 25,6% de ruído e diz "suposto"; com ele, o mínimo é 6%), ou o custo a mais foi aceito por `8-desempenho.md`.
- `comparar.py`: fora da região do efeito, a diferença não passa do piso; efeito pequeno na tela se compara com `--regiao`.

## 8. Armadilhas

- `-zxtremor` mede o herói tremendo na escalada, não o tremor da câmera (`R/Gameplay/StabilityBench.cs`).
- `-zximpact`, `-zxrunas`, `-zxsquall`, `-zxandira` e as lutas de criatura desligam a câmera do jogo: não há tremor de câmera nelas. Não conclua nada sobre sacudida a partir delas.
- "Câmera do jogo ligada" não quer dizer "tremor de combate na imagem": na `-zxduel` ninguém golpeia e na `-zxdodge` o golpe não alcança (seção 6).
- `Time.unscaledTime` não acompanha `Time.captureFramerate` (2.4): em toda sequência `-zx`, parada de impacto e tremor duram um número de quadros que o passo da captura não determina (a mesma parada deu um quadro em 17/12/2026 e cinco em 23/12/2026). Não tire deles duração nem "quantos quadros treme" antes de 5.10.
- Na parada de impacto, o que usa tempo de jogo congela e o que usa tempo real segue: um efeito pode parecer travado sem estar com defeito.
- Foto de luta espaçada não pega efeito de 0,16 s: "não apareceu na foto" não é "não existe".
- `-zxcamp` existe duas vezes: a registrada em `CampCapture.cs` ganha, e a `CampSequence` de `BuildCapture.cs` (240 quadros seguidos da fogueira das 17,4 h às 20 h) ficou sem bandeira que a alcance.
- `SoftParticle` não é suave por profundidade; o nome engana. E `WaterSpray.SoftMaterial(cor)` ignora a cor depois da primeira chamada: é um material só.
- `Effects.Flash` decide a forma comparando cores com `==` (5.2).
- Tudo que se pinta com `Palette.Glow` (ou `Palette.Paint` com alfa menor que 1) herda `Sprites/Default`: sem névoa, sem noite, fora da linguagem.
- A luz pontual da faísca é uma só: muitas rajadas não somam luz no cenário. O que soma é a tinta pré-multiplicada e o `_Hurt` dos corpos.
- Avisos da bancada que valem aqui, em uma linha cada (o texto completo está em `references/bancada.md`, seções 3, 5, 6 e 7): captura fora da tela (`-zxtri` e outras) sai sem MSAA e em JPG, e a borda fina de tinta difere da do jogo; `-zxink` não roda com Kaya nem Anahí [medido em 23/12/2026: código 1, sem imagem], não conte com ela para máscara do herói; custo se mede com uma janela só; `cintilacao.py` pede câmera parada, e a única sequência longa assim é o trecho `-andar-000..149` do `-zxarbusto`: nas sequências de efeito, use `estabilidade.py`.
- Folha de contato em JPG esconde cintilação de um pixel: julgue no PNG.
- `xadrez.py` (pontilhado de pixel parado numa foto) conta faísca, fagulha, gota de chuva e estrela como "ponto solto": numa foto com efeito, olhe o mapa antes de culpar a troca de versão das árvores.
- Depois de reviver o encontro suave pelo caminho A, `cantos fora` também o desliga.
- O `LODGroup` da chama em `CampfireLook` corta por tamanho na tela: confira que o corte não acontece à vista.
- Traço fino de tinta e antisserrilhado: o Built-in da Unity 6000.6 não tem DLSS, FSR nem STP, a resolução dinâmica dele só existe em DirectX 12 no Windows (o jogo abre em Direct3D 11), e o TAA do pacote de pós existe mas nunca foi ligado e não amplia a imagem (fonte: `8-desempenho.md`, seção 5.7). Partícula e malha dinâmica de efeito não escrevem vetor de movimento: com um antisserrilhado temporal elas borrariam [suspeita]. Não proponha nenhum deles para "alisar" efeito.

## 9. Quando passar a bola

- A cor do efeito está certa na tabela, mas briga com a cena inteira àquela hora, ou a cor do elemento precisa mudar → `1-direcao-de-arte.md` e `6-luz-e-clima.md`.
- O pedido exige mexer em `Atmosphere.cginc`, `Matter.cginc`, no contorno ou em como `_ZxNook` é medido → `2-shaders.md`.
- O rastro sai do lugar porque a mão ou a arma estão erradas no golpe; o clarão de dano some por causa da roupa → `3-personagens.md`.
- O golpe não tem peso no corpo de quem bate ou de quem apanha; parada de impacto por arma → `9-movimento.md`.
- A criatura não reage ao golpe (pó), ou o conserto é no shader do corpo que recebe o `_Hurt` (receita T7) → `4-criaturas.md`.
- A chaminé, a lareira ou a fogueira estão no lugar errado, atravessam telhado, ou a fumaça entra na casa → `5-ambiente.md`.
- Chuva, relâmpago, clarão do céu, a luz pontual que o fogo lança no cenário, névoa que não bate com a hora, valores do bloom → `6-luz-e-clima.md`.
- O efeito está bonito e caro: sobreposição, alocação por impacto, teto de partícula por custo → `8-desempenho.md`.
- Falta bandeira, roteiro ou programa para capturar → `references/bancada.md`, seção 11, e o dono do jogo: código de captura não se faz por conta própria.
