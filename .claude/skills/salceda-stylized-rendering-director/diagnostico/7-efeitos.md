# Diagnóstico 7: efeitos, 23/12/2026

> Foto tirada por leitura de código; confirme na captura antes de agir; risque o item quando resolver.

Marcas: [leitura] li no código ou em documento; [conta] calculei; [suspeita] hipótese sem prova no executável; [visto] abri a imagem ou o CSV (com a data dele); [medido] um programa ou o jogo deu o número. Caminhos: `S/` = `Zeldexile/Assets/Zeldexile/Resources/Shaders/`, `R/` = `Zeldexile/Assets/Zeldexile/Scripts/Runtime/`. Nenhuma captura nova foi feita para esta foto: [visto] e [medido] vêm do que já estava em `Builds/` (a base de 23/12/2026 em `Builds/vis/base-2`, só com o Kaya, e capturas mais antigas, com a data). Números, tabelas, receitas e comandos completos estão em `references/especialistas/7-efeitos.md`; a bancada, em `references/bancada.md`.

## Deficiências, da mais grave para a menos

### 1. O encontro suave do fogo e da fumaça está desligado na hora em que eles são desenhados
- **O que é:** `Flame`, a língua do `Thermal` e o `Smoke` chamam `ZxSoftMeeting`, que lê a textura `_ZxNook`. `NookShade` zera `_ZxNookSize` e solta a textura antes de qualquer transparência; a função devolve 1 e o cartão corta lenha, chão e parede em linha reta.
- **Evidência:** [leitura] `NookShade.cs`, linhas 46 a 50: o buffer `_rest` (zerar e soltar) fica preso em `CameraEvent.AfterForwardOpaque`; `Fire.cginc`, linha 40: devolve 1 quando `_ZxNookSize.w < 0.5`; `NookShade` é o único que escreve esse vetor. Na tela, [suspeita]: as fotos da base mostram a fogueira da entrada a ~10 m, longe demais para ver o pé do fogo.
- **Onde:** `R/World/Atmosphere/NookShade.cs` (`_rest`); `S/Fire.cginc` (`ZxSoftMeeting`); `S/Flame.shader`, `S/Smoke.shader`, `S/Thermal.shader`. **Checagem:** C9 (nenhuma das outras mede o pé do fogo).
- **Confirmar:** `-zxponto` com o roteiro da fogueira (seção 6 de `references/especialistas/7-efeitos.md`): a foto com `cantos fora` sai igual à sem. Certeza: RenderDoc com `-force-d3d11`, valor de `_ZxNookSize` no desenho da chama.
- **Correção:** receita 5.4 de `references/especialistas/7-efeitos.md`. **Tamanho:** pequena. **Depende do dono:** não.

### 2. Golpe do herói não solta faísca nas criaturas do vale
- **O que é:** `ImpactCues.Emit` só é chamado por `ImpactMotion`, que só existe em quem tem `CharacterAnimator` (herói, inimigos da ilha, sentinela de treino). Goblin, Bugio, Geleca, Flamirubu e Mapinguari respondem só com o clarão de corpo (item 6), o número de dano da HUD, a parada e o tremor; o Andirá-lume não tem faísca nem clarão: ferido, vira pó (`_Fate` em `S/Andira.shader`). Golpe que não pega ninguém (parede, árvore, chão) não solta nada, e o código diz que é por enquanto.
- **Evidência:** [leitura] `ImpactMotion.cs`, linhas 56 e 76, são os únicos chamadores; `PlayerCombat.ResolveSwing` tem o comentário de que madeira e capim reagirão depois e por ora nada acontece. [visto] folha dos quadros 022 a 026 de `Builds/vis/base-2/impacto/`: no herói a faísca sai, em tinta âmbar. [visto] `Builds/goblin/jogo/g-luta-19..24.png` (19/12/2026, herói antigo): nenhuma foto mostra faísca nem corpo aceso no goblin (ali o dano é roteirizado, e as fotos saem a cada 10 quadros).
- **Onde:** `R/Characters/ImpactMotion.cs` (`Hit`, `Block`); `R/Combat/ImpactCues.cs`; `R/Characters/GoblinActor.cs` e irmãos; `R/Player/PlayerCombat.cs`. **Checagem:** C7, C5.
- **Confirmar:** `-zxandira` é a única captura em que o herói acerta criatura do vale (fotos `-contra-N-M` a cada 4 quadros). Não há quadros seguidos de golpe em criatura (item 3).
- **Correção:** o ator da criatura chama `ImpactCues.Emit` no ponto do golpe, junto com o orçamento da receita 5.9. **Tamanho:** média. **Depende do dono:** sim (pergunta 1).

### 3. C7 não tem prova para a luta: nenhuma captura mostra um golpe do herói acertando com a câmera do jogo, e parada e tremor não seguem o passo da captura
- **O que é:** duas faltas. (a) **Relógio:** o fim da parada de impacto, a queda do trauma, o ruído do tremor e 38% da faísca leem `Time.unscaledTime`, que `Time.captureFramerate` não comanda: em sequência capturada eles duram um número de quadros que o passo da captura não determina e que já mudou de uma rodada para outra. (b) **Câmera e golpe:** `-zximpact`, `-zxrunas` e `-zxsquall` desligam a câmera do jogo; `-zxduel`, `-zxdodge` e `-zxfield` a têm, mas nenhum golpe acerta; `-zxandira` tem o golpe, sem a câmera; as lutas de criatura salvam 1 foto a cada 10 a 30 quadros. A tabela completa, captura por captura, está na seção 6 de `references/especialistas/7-efeitos.md`.
- **Evidência:** [leitura] `GameFeel.cs` (linhas 52, 59 e 76 a 80), `ThirdPersonCamera.cs` (linha 417), `ImpactCues.cs` (linha 144); a documentação do Unity (`Time.captureDeltaTime`) diz que a captura não mexe em `Time.unscaledTime`. [visto] `Builds/vis/base-2/impacto/impacto.csv`: a parada de 0,08 s da defesa perfeita deixou cinco passos lentos (pose presa do quadro 182 ao 187), onde a conta a 24 q/s dá dois; nos cinco CSV de 17/12/2026 da mesma sequência (executável antigo, quatro em `Builds/Missao01/m14/` e um em `Builds/Revisao-Corpo/antes/impacto/`) a mesma parada deixou um passo só, e `GameFeel.cs` é o mesmo nas duas datas. [medido] na base os quadros foram gravados a cada 81 ms: cinco passos são ~0,43 s de parede para 0,08 s de parada, então esse relógio não seguiu nem o passo da captura nem o tempo entre arquivos (por quê, [suspeita]). [visto] folha dos quadros 180 a 190: a faísca fica quase congelada do 183 ao 187 e some inteira no 188. [conta] na `-zxdodge` a sentinela nasce a 5,6 m e o golpe alcança ~2,1 m; nos dois CSV antigos de `Builds/Revisao-Corpo` o herói golpeia a 6,7 m dela ou mais. [medido] o que a base cobre: `estabilidade.py --qps 24` nos 390 quadros da `-zximpact` deu 0 clarões por segundo na tela, 1 na pior região, salto de luz de 1,2% (quadros 180 e 181) e nenhum estalo, com o Kaya, de dia, sem inimigo.
- **Onde:** `R/Combat/GameFeel.cs`, `R/Player/ThirdPersonCamera.cs`, `R/Combat/ImpactCues.cs` (relógio); `R/Gameplay/BuildCapture.cs` (`Impacts`, `Runes`, `Squall`, `DuelSequence`, `DodgeSequence`, `FieldSequence`), `AndiraCapture.cs`, `GoblinCapture.cs`, `CampCapture.cs`. **Checagem:** C7, C9.
- **Confirmar:** rode `-zximpact` duas vezes e conte no CSV os passos lentos depois do quadro 181 (colunas `hipY` e `shieldZ` quase paradas): diferente de 2, ou diferente entre as rodadas, confirma.
- **Correção:** relógio pela receita 5.10 (pequena: `PlayerInputReader.PresentationDelta` já existe e só falta ser usado por esses três); sequência de luta pela receita 5.7 (média). As duas são código do jogo e pedem build. **Tamanho:** pequena e média. **Depende do dono:** sim (pergunta 5).

### 4. O projétil de runa é uma esfera lisa, fora da linguagem do jogo
- **O que é:** `Projectile.Launch` cria uma esfera primitiva de 0,35 m com `Palette.Glow` (`Sprites/Default`): sem traço, rastro, luz, névoa nem noite. `PlayerCaster.Cast` não desenha nada na mão. O impacto, ao contrário, é tinta. A arma arremessada é um cubo e a plataforma de gelo, um cilindro.
- **Evidência:** [leitura] `Projectile.cs`, linhas 32 a 44; `IcePlatform.Spawn`. [visto] `Builds/Windows/hud/hud-2.png` (19/12/2026, herói antigo): uma bola amarela chapada no ar, sobre o capim, sem rastro nem brilho; a HUD mostra duas runas gastas e só um projétil aparece. De noite e na chuva, [suspeita].
- **Onde:** `R/Combat/Projectile.cs`; `R/Player/PlayerCaster.cs`; `R/World/Palette.cs` (`Glow`); `R/World/IcePlatform.cs`. **Checagem:** C5, C6.
- **Confirmar:** `-zxhud`, fotos `<nome>-2` (Brasa e Faísca recém-lançadas) e `<nome>-6` (Geada), com `--herois kaya,anahi`; são fotos soltas de dia (item 16).
- **Correção:** receita 5.1 (cabeça e cauda curta como mais um eco de tinta). **Tamanho:** média. **Depende do dono:** sim (pergunta 4).

### 5. A onda de poeira do Mapinguari pede umas 12 vezes o teto de partículas
- **O que é:** `RunRing` solta, a cada 1,1 m, 10 chamadas de `LooseProps.Dust` (14 partículas cada). Em 9 m a 11 m/s são ~8 passos: ~1.120 pedidos em ~0,82 s, contra um teto de 90 e vida de 0,45 a 1,1 s. O `Quake` que dispara a onda solta 84 partículas no mesmo sistema no mesmo instante: a onda começa com 6 vagas. O comentário do código diz que essa poeira existe para o olho marcar o pulo.
- **Evidência:** [conta] sobre [leitura]. Que o Unity descarta o pedido além do teto, e que por isso o anel quase não ganha poeira, é [suspeita]: não foi visto.
- **Onde:** `R/Combat/MapinguariMind.cs` (`RunRing`, `Quake`, `RingSpeed`, `RingReach`); `R/World/Region/LooseProps.cs` (`_dust`, `Puff`). **Checagem:** C7.
- **Confirmar:** `-zxmapinguari -zxparte golpes`, fotos `<nome>-golpe-Stomp-*` (1 a cada 9 quadros): conte em quantas o anel de poeira aparece e se ele é contínuo.
- **Correção:** a onda como eco de tinta (receita 5.1) ou emissor próprio com teto à medida. **Tamanho:** pequena a média. **Depende do dono:** não.

### 6. Tremor, clarão de corpo e faísca somam por alvo, sem orçamento por golpe
- **O que é:** cada alvo ferido soma 0,12 de trauma e, se for goblin, bugio, geleca, flamirubu ou Mapinguari, acende o próprio corpo inteiro com `_Hurt`. Um golpe em quatro alvos dá 0,48 de trauma; o contra-ataque no bando de Andirás, que por regra da captura fere de 4 a 10 morcegos, soma de 0,48 a 1,0 num quadro só. Em 1,0 a câmera desloca até ±25 cm e gira até ±3° (~36 px no centro e mais ~42 px na borda, a 900 px de altura), cerca de 70 vezes o tremor de um golpe só. O clarão soma até (0,65; 0,56; 0,46) a um corpo que já anda por 0,6: chega a 1,25, e perto de 30% disso passa pelo bloom.
- **Evidência:** [conta] sobre [leitura]: `GameFeel.cs`, linhas 38 e 39; `AndiraSwarm.cs`, linhas 118 a 130 (cada morcego tem `Health` e colisor); `Goblin.shader`, linha 142; `Slime.shader`, linha 67; a curva do bloom é de `references/especialistas/6-luz-e-clima.md`, seção 2.11 (limiar efetivo 0,89, começo em 0,36; o bloom não começa em 0,95). Na tela, [suspeita]: `-zxandira` desliga a câmera do jogo e as fotos de luta só pegam um clarão de 0,16 s por sorte.
- **Onde:** `R/Combat/GameFeel.cs` (`OnDamaged`, `AddTrauma`); `R/Player/ThirdPersonCamera.cs`; `R/Player/PlayerCombat.cs` (`ResolveSwing`); `S/Goblin.shader`, `S/Slime.shader`. **Checagem:** C7.
- **Confirmar:** hoje só o dono jogando contra um acampamento e contra um bando de Andirás; em captura, depois do item 3.
- **Correção:** receitas 5.5 (tremor) e 5.9 (clarão e faísca por golpe); o shader do corpo é a receita T7 de `references/especialistas/4-criaturas.md` (item 8 de `diagnostico/4-criaturas.md`). **Tamanho:** pequena. **Depende do dono:** sim (perguntas 2 e 3; a do clarão de corpo é a pergunta 4 de `diagnostico/4-criaturas.md`).

### 7. O aviso de raio no metal pisca ~28 vezes em 5 s
- **O que é:** com metal no corpo e tempestade, em 60% dos sorteios de raio `WeatherEffects` chama `Effects.Flash` a cada 0,18 s durante `warningSeconds` (5 s): ~5,6 faíscas por segundo, cada uma de 0,16 s, em posição sorteada em volta do herói. Bate de frente com o "nada piscando". Pela área, não deve contar como clarão das normas de acessibilidade: a carga tem raio de 0,25 m, uns 36 px na distância de jogo, bem menos que uma das 12 regiões de `estabilidade.py` [conta].
- **Evidência:** [conta] sobre [leitura]; na tela, [suspeita].
- **Onde:** `R/World/Atmosphere/WeatherEffects.cs`; `R/World/ElementEchoes.cs` (carga de raio pequeno). **Checagem:** C7, C6.
- **Confirmar:** a `-zxsquall` não mostra o aviso (a tempestade dela acaba antes do primeiro sorteio de raio e o herói está sem metal [conta]); só jogando, em tempestade, com arma de metal na mão.
- **Correção:** trocar as faíscas repetidas por um sinal contínuo e discreto. **Tamanho:** pequena. **Depende do dono:** não para a direção (a regra "nada piscando" já decide); mostre antes e depois, porque é aviso de jogabilidade.

### 8. Cada elemento tem até três cores, e a forma do clarão depende de igualdade de cor
- **O que é:** a Faísca é amarela no projétil e no número de dano e violeta no impacto e no eco; fogo, gelo e vento têm três tons próximos, um por sistema. `Effects.Flash` só desenha raio se a cor recebida for igual (`==`) a `Palette.ForElement(Lightning)`. A tabela e a escolha da cor são de `diagnostico/1-direcao-de-arte.md` (item 3 e pergunta 3); aqui fica a implementação.
- **Evidência:** [leitura] seção 2.3 de `references/especialistas/7-efeitos.md`. [visto] o projétil amarelo em `Builds/Windows/hud/hud-2.png`. O impacto violeta nunca foi aberto em imagem: a base rodou `-zximpact` sem `-zxelement`. [medido] com `paleta.py` na base: faísca de golpe físico com cor de luz de matiz 39°, defesa perfeita com 174°.
- **Onde:** `R/World/Palette.cs`; `R/Combat/ImpactCues.cs`; `R/World/ElementEchoes.cs`; `R/World/Effects.cs`; `R/UI/GameHud.cs` (`OnDamaged`). **Checagem:** C5.
- **Confirmar:** `-zximpact -zxelement` e `-ilha -zxrunas`; `paleta.py` com `--regiao` no impacto e no eco.
- **Correção:** receita 5.2. **Tamanho:** pequena. **Depende do dono:** sim, a cor (pergunta 3 de `diagnostico/1-direcao-de-arte.md`).

### 9. Vários efeitos ignoram névoa, distância e noite
- **O que é:** `BladeRibbon`, `ImpactInk`, `StormBolt`, `Prism`, `PickupGlint` e tudo em `Sprites/Default` (projétil, facho de item, risco da flecha) não leem névoa nem hora. A poeira de pegada não aplica o fator do dia que a poeira de `LooseProps` aplica.
- **Evidência:** [leitura] nenhum dos cinco shaders inclui `Atmosphere.cginc` nem lê `_ZxSunDir`; tabela 2.2 de `references/especialistas/7-efeitos.md`. Na tela, [suspeita].
- **Onde:** os shaders citados; `R/World/Region/Footprints.cs` (`PlayStep`). **Checagem:** C5, C6.
- **Confirmar:** `-zxponto` com `tempo Rain` e um item no chão a 30 m; pegada de noite não tem captura (jogando, às 23 h, na estrada de terra).
- **Correção:** receita 5.3. **Tamanho:** pequena a média. **Depende do dono:** não.

### 10. Chama diante de água deve sair lavada
- **O que é:** `Flame` (fila 2995) se desenha antes de `Water` (3000); nenhuma escreve profundidade, e a água, em alfa, pinta por cima da chama que está na frente dela.
- **Evidência:** [leitura] dos estados; o defeito é [suspeita].
- **Onde:** `S/Flame.shader`; `S/Water.shader`. **Checagem:** C5.
- **Confirmar:** `-zxponto` enquadrando um fogo com o lago ou o riacho atrás (o lugar ainda não foi escolhido).
- **Correção:** receita 5.8; mexe na ordem com a fumaça. **Tamanho:** pequena. **Depende do dono:** não.

### 11. Ainda há "discos"
- **O que é:** poeira de pegada na terra (até 0,19 m), poeira de cacos (0,12 a 0,30 m, crescendo 1,7×), baforada do `Thermal` e a borda redonda do `Smoke` enquanto a baforada é jovem.
- **Evidência:** [leitura]; na tela, [suspeita]. É a queixa do dono de 22/12/2026.
- **Onde:** `S/SoftParticle.shader`; `S/Thermal.shader`; `S/Smoke.shader`; `R/World/Region/Footprints.cs`; `R/World/Region/LooseProps.cs`. **Checagem:** C9.
- **Confirmar:** `-zxsoltos` (`<nome>-vaso-*`, `<nome>-caixote-*`), uma chaminé de perto no `-zxponto` e `-zxwalk` para a pegada (se o trecho é de terra, [suspeita]).
- **Correção:** receita 5.6. **Tamanho:** média. **Depende do dono:** não para a direção (a queixa já decide: sem disco); o gosto final, sim, vendo as imagens.

### 12. O fogo pode ainda parecer "papel"; a luz da fogueira oscila
- **O que é:** cada chama é um cartão de 4 vértices que inclina inteiro com o vento, pulsa em dois senos (0,94 s e 0,53 s) e gira com o olho; a luz pontual varia de 0,77 a 1,27 da intensidade e é mais forte à noite. Dentro de casa o vento deveria cair a 10% (`1 − 0.9 * zxRoom`), mas `Flame.shader` nunca chama `ZxEnter`, então `zxRoom` vale 0 e lareira e fogão inclinam como a fogueira ao ar livre.
- **Evidência:** [leitura] das fórmulas; a impressão é [suspeita].
- **Onde:** `S/Flame.shader` (vértice); `S/Atmosphere.cginc` (`zxRoom`, `ZxEnter`); `R/World/Region/CampHearth.cs` (`Lick`); `R/World/Region/CampfireLook.cs`. **Checagem:** C6.
- **Confirmar:** `-zxcamp` (`<nome>-noite`) para a foto; a mesma lareira no `-zxponto` com `tempo Clear` e `tempo Storm` para o vento dentro de casa. Em movimento não há captura: a `CampSequence` (240 quadros seguidos da fogueira ao entardecer) ficou sem bandeira, porque `-zxcamp` é atendida antes por `CampCapture`.
- **Correção:** receita 5.6. **Tamanho:** média. **Depende do dono:** o gosto final.

### 13. Na parada de impacto os efeitos andam em velocidades diferentes
- **O que é:** no jogo, a faísca segue a ~41% da velocidade; o eco da runa, o rastro e o clarão de dano quase param (5%).
- **Evidência:** [conta] sobre [leitura] (seção 2.4 de `references/especialistas/7-efeitos.md`). Pode ser intenção: o comentário de `ImpactCues.LateUpdate` diz que as faíscas devem se separar enquanto o tempo está lento.
- **Onde:** `R/Combat/ImpactCues.cs`; `R/World/ElementEchoes.cs`; `R/Characters/BladeRibbon.cs`. **Checagem:** C7.
- **Confirmar:** em sequência capturada a comparação não vale (item 3); só jogando, ou depois da receita 5.10.
- **Correção:** decidir se eco e rastro também devem andar na parada. **Tamanho:** pequena. **Depende do dono:** não.

### 14. Custo de fumaça e alocações por impacto nunca foram medidos isoladamente
- **O que é:** `Smoke` faz cerca de sete ruídos por pixel e uma chaminé chega a 84 baforadas que crescem 4,2×; `Projectile` cria e destrói um objeto por tiro e um `HashSet` no fim dele; `ImpactResolver.Resolve` cria dois `HashSet` por impacto; `PlayerCombat.ResolveSwing`, uma lista por golpe; `NookShade.OnPreRender`, um array de três elementos por quadro.
- **Evidência:** [leitura]; o peso é [suspeita].
- **Onde:** os arquivos citados. Passe a `references/especialistas/8-desempenho.md`. **Checagem:** C8.
- **Confirmar:** ordem `medir` do `-zxponto` ao lado de uma chaminé, com e sem vento, com uma janela só.
- **Correção:** medir primeiro. **Tamanho:** média. **Depende do dono:** não.

### 15. Nenhum efeito foi capturado com a Anahí
- **O que é:** a regra da casa pede os dois heróis, e tudo o que se viu de efeito de combate é do Kaya. Com ela mudam o ponto onde a faísca nasce (o peito do rig), o arco do rastro (a lâmina na mão dela) e o quanto o efeito tapa rosto e cabelo; runa e arremesso saem de 1,3 m acima dos pés para os dois, sem olhar a mão.
- **Evidência:** [visto] `Builds/vis/base-2/bateria.json`: `impacto` rodou `-zximpact` sem `-zxheroi` e sem `-zxelement`. A busca em `Builds/vis`, `Builds/anahi` e `Builds/Windows` não achou sequência de efeito com ela. [leitura] `ImpactMotion.cs` (linha 54), `PlayerCaster.Cast` (linha 88), `PlayerCombat.cs` (arremesso). Que algum efeito saia errado nela é [suspeita].
- **Onde:** seções 6 e 7 de `references/especialistas/7-efeitos.md`. **Checagem:** C7, C5.
- **Confirmar:** o primeiro comando da seção 6 de `references/especialistas/7-efeitos.md` (`bateria.py` com `--herois kaya,anahi`) e as folhas dos mesmos quadros lado a lado.
- **Correção:** nenhuma no jogo: rodar, olhar e guardar como base. **Tamanho:** pequena. **Depende do dono:** não.

### 16. Metade das habilidades não tem captura
- **O que é:** Lufada, plataforma de gelo, arma arremessada, câmera lenta da esquiva perfeita e qualquer runa de noite ou na chuva não aparecem em captura nenhuma. Brasa, Faísca e Geada só são lançadas de verdade na `-zxhud`, em fotos soltas com a HUD; da foto da Geada (`-6`) não existe imagem da captura de hoje. A lista completa está na seção 6 de `references/especialistas/7-efeitos.md`.
- **Evidência:** [leitura] `HudCapture.cs` (`Pilot.ScriptedRune` recebe 0, 2 e 1; o 3, da Lufada, nunca); `PlayerInputReader` não tem arremesso roteirizado; `IcePlatform.Spawn` só é chamado por `ElementalSurface.FreezeAt`; `BuildCapture.Runes` resolve raio e fogo direto por `ImpactResolver.Resolve`. [visto] `Builds/Windows/hud/` e `Builds/itens/` só têm `hud-1..4`; a única foto `-6` em `Builds/` (`Builds/VerificacaoBussola/bussola1-hud-6.png`, 17/12/2026) é de uma versão antiga da captura, com a HUD antiga e sem runa lançada.
- **Onde:** `R/Gameplay/HudCapture.cs`; `R/Gameplay/BuildCapture.cs` (`Runes`); `R/Player/PlayerInputReader.cs`. **Checagem:** C7, C5, C6.
- **Confirmar:** jogando; não há outro caminho hoje.
- **Correção:** a sequência da receita 5.7, com as quatro runas, um arremesso, beira d'água, noite e chuva. É código do jogo. **Tamanho:** média. **Depende do dono:** sim (pergunta 5).

### 17. Miúdos
- **O que é:** (a) `WaterSpray.SoftMaterial(cor)` ignora a cor depois da primeira chamada; (b) `StormBolt` ignora um segundo raio enquanto o primeiro dura (0,425 s); (c) o facho de item oscila a opacidade a cada ~2 s e cada brilho de item repete a cada ~2,08 s: pulso lento, não clarão; (d) o "virar pó" do goblin sai como massa escura pontilhada no chão.
- **Evidência:** [leitura] em (a) e (b); [conta] em (c); [visto] `Builds/goblin/jogo/g-luta-32.png` (19/12/2026) em (d), e se o pó cintila em movimento é [suspeita].
- **Onde:** `R/World/Region/RegionLimits.cs`; `R/World/Atmosphere/StormBolt.cs`; `R/World/PickupCue.cs` e `R/World/ClothingArt.cs` (`LootBeam`); o pó é assunto de `diagnostico/4-criaturas.md`. **Checagem:** C7, C5.
- **Confirmar:** `-zxcamp` (`<nome>-itens`) para o facho, `-zxgoblin` (`<nome>-luta-*`) para o pó, `-zxsquall` para o raio.
- **Correção:** uma a uma, sem receita. **Tamanho:** pequena. **Depende do dono:** só o facho (pergunta 6).

## O que já está certo e serve de régua

A faísca do golpe recebido, a do bloqueio, a da defesa perfeita e o rastro do golpe pesado saem como tinta, se leem num quadro só e deixam o herói legível ([visto] quadros 022 a 026, 156 a 159, 181 a 187 e 296 a 299 de `Builds/vis/base-2/impacto/`, Kaya). A faísca sozinha não estoura: [medido] no quadro 181, o mais claro, 0,003% da tela tem algum canal em 0,98 ou mais.

## Perguntas para o dono

1. Hoje, quando o herói acerta um inimigo do vale, o corpo do inimigo pisca claro e não sai faísca nenhuma. Quer a faísca no ponto do golpe, como já acontece quando o herói apanha ou defende?
2. Quando um golpe só pega vários inimigos de uma vez (o contra-ataque no bando de morcegos, por exemplo), a tela pode sacudir no máximo. Deve sacudir quase o mesmo que ao acertar um só? Levo três versões para você jogar e escolher.
3. O menu deve ter uma opção para reduzir o tremor da câmera?
4. O tiro das runas hoje é uma bola lisa. Posso redesenhar como um traço de tinta com um rastro curto, na mesma cor do impacto?
5. Posso acrescentar ao jogo uma luta que serve só para filmar (o herói acertando vários inimigos, com as quatro runas e o arremesso, de dia, de noite e na chuva)? Sem ela, tremor e magia só se julgam com você jogando. Pede gerar o executável de novo.
6. O facho de luz sobre o item caído pulsa devagar, a cada 2 segundos. Fica assim ou prefere parado?
