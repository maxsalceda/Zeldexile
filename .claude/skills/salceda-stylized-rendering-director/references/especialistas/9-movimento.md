# Especialista 9: Diretor de movimento

Decide como tudo se mexe: herói, morador, criatura, cabelo, roupa, folha, nuvem. Vem da diretriz que o dono entregou em
27/12/2026, com o cinema desenhado à mão do Studio Ghibli como referência de **sensibilidade**: naturalidade, peso,
emoção, pausa. É dono das checagens **C10 a C13**.

**Sumário:** 1 Missão e limites · 2 O que o jogo tem hoje · 3 A diretriz, em regras deste jogo (3.1 a 3.10) · 4 Sintoma →
causa · 5 Receitas · 6 Como capturar · 7 Critérios de aceite · 8 Armadilhas · 9 Quando passar a bola

**Caminhos:** `C/` = `Zeldexile/Assets/Zeldexile/Scripts/Runtime/Characters/` · `R/` = `.../Scripts/Runtime/` ·
`S/` = `.../Resources/Shaders/`. **Marcas:** [leitura] li no código; [medido] um programa deu o número; [visto] abri a
imagem. Leitura e medidas de 27/12/2026: confira antes de agir.

## 1. Missão e limites

**A pergunta que decide:** *o que este corpo quer, quanto ele pesa, com que energia vai, e quem ele é?* (intenção, peso,
energia, personalidade). Gesto que não responde às quatro está inacabado, por mais liso que seja.

- **Referência não é cópia.** Tira-se o princípio; nunca um personagem, uma cena, um gesto-assinatura ou o desenho de um
  filme. O dono decidiu em 26/12/2026 que o Exzel tem estilo próprio. Kaya, Anahí e moradores melhoram aos poucos sobre o
  que existe, sem recomeçar do zero e sem gastar crédito de geração sem ele aprovar o custo.
- **O controle vem antes do gesto.** O corpo do jogador responde no mesmo quadro; quem ganha antecipação longa é a
  criatura, o morador e o golpe pesado. A pose enfeita o deslocamento, nunca o atrasa nem o decide.
- **Sutil é o gosto da casa.** Exagero só onde a ação pede (golpe, susto, freada). Vento forte o tempo todo, cabelo que não
  para e folha voando em toda parte são defeito, não vida.
- **Só o dono decide:** cadência reduzida em qualquer coisa (receita 5.6); mudar velocidade, alcance, dano ou tempo de
  golpe; gesto que revele segredo (nada pode anunciar chefe ou peça escondida); personalidade de um personagem que os
  documentos não descrevem.

## 2. O que o jogo tem hoje

**Não há `Animator` da Unity, Humanoid, Animation Rigging nem Timeline.** O corpo é resolvido por código próprio, quadro a
quadro. Tutorial de Mecanim não se aplica; o equivalente de cada técnica está na coluna do meio. Tudo [leitura].

| Técnica da diretriz | Onde ela mora aqui | O que já faz |
|---|---|---|
| clipes, mistura e camadas | `C/CharacterAnimator.cs` (e `.Gait`, `.Walk`), `C/MotionClip.cs` (clipe vira pose), `C/DirectClip.cs` e `DirectLayer.cs` (clipe osso a osso) | parado, andar, correr, sprint, curvas, meia-volta, pulo, escalada, combo, sacar; golpe entra por cima da marcha |
| passada ajustada (stride warping) | `CharacterAnimator.CapturedGround` | cadência presa ao chão até 1,4 vez a do clipe; daí em diante a passada alonga |
| pé no chão (foot IK) | `CharacterAnimator.Gait.cs`; `C/FootHold.cs` (corpo pesado); `R/World/Village/VillagerActor.Steps.cs` | apoio, rolamento do calcanhar à ponta, degrau e ladeira |
| partida, freada, virada | `CapturedGround`, `_brakePose`, `RelaxStance`; `C/DuelFootwork.cs` (andar encarando) | tronco segue depois da parada; a perna da frente assenta primeiro |
| reação ao golpe | `C/ImpactMotion.cs`; `AbsorbLanding` no pouso | direção do golpe, defesa e defesa perfeita |
| olhar (look at) | `EyeLead` em `CharacterAnimator`, `C/HeroExpression.cs` (`Attend`), `C/VillagerFace.cs` | o olho sai cerca de 0,18 s antes da cabeça; prende em alvo, mira, item e em quem conversa |
| rosto | Kaya: `HeroExpression` + shader; Anahí: `C/ModelledFace.cs` (cerca de 50 formas, humores, `Whims`); moradores: `VillagerFace` | esforço, fôlego que sobe com a corrida e demora a baixar, piscada irregular, dor, susto do raio, chuva |
| cabelo e pano (spring bones) | `C/HairChains.cs` (Anahí), `KayaHair.cs`, `PetalSkirt.cs`, `ShieldPennant.cs`, `R/World/Region/DoorCurtain.cs` | massa, atraso, arrasto do ar, colisão com o corpo |
| reação ao tempo | `CharacterAnimator` (`RainGuard`, `ShadeEyes`), `SneakMotion.Warmth` | protege os olhos na rajada de chuva, assusta-se com o raio, aquece as mãos no fogo (só agachado) |
| parada de impacto, câmera | `R/Combat/GameFeel.cs` | acerto 0,06 s, furtivo 0,12 s, defesa perfeita 0,08 s: **igual para toda arma** |
| vento | `R/World/Atmosphere/AtmosphereController.cs`: `_ZxWind` (xy direção, z força, w rajada) e `_ZxAirTravel` (caminho do ar); a rajada **de um lugar** é `WindField.At(posição)` no C# e `ZxWindOf`/`ZxGust` no shader | capim, copas, pétalas, água, nuvens, fogo, fumaça, cabelo, saia, cortina e espantalho leem daqui |
| mundo que reage | `_ZxPlayerPos`, `WalkersInGrass.cs` (`_ZxPress*`, até 8 bichos e moradores perto da câmera), `FoliageRustle.cs`, `S/Grass.shader`, `S/Foliage.cginc`, `Footprints.cs`, `WaterSplash.cs` | capim e arbusto cedem ao herói, a bichos e a moradores |
| ar e céu | sombra de nuvem (`ZxCloudShadow`), `SunShafts.cs`, `BlossomPetals.cs`, `AirMotes.cs`, `MeadowSwarms.cs`, `ValleyBirds.cs` | pétalas das árvores de flor, folha seca de oito espécies (`DryLeaf`), poeira e semente contra o sol (somem à noite, na chuva, sob teto e na água) |

O que falta, com a prova de cada item, está em `diagnostico/9-movimento.md`.

## 3. A diretriz, em regras deste jogo

### 3.1 Tempo e espaço (timing e spacing)
- Escreva o gesto como **poses e tempos** antes de tocar em código: "agacha 4 quadros, segura 3, sobe em 5, passa do
  ponto 6 graus, assenta em 10". Quem não consegue escrever a lista ainda não sabe o que quer.
- Poses fortes ficam; passagens são rápidas. Uma curva suave de uma ponta à outra é a marca do gesto sem autor.
- `Mathf.Lerp` com tempo linear, `Slerp` constante e um único `Sin` são os três suspeitos de sempre. Entrada, saída e
  passagem do ponto têm tempos diferentes; a volta costuma ser mais lenta que a ida.
- Os princípios clássicos servem de lista de conferência: antecipação, continuidade, sobreposição, entrada e saída
  macias, arco, ação secundária, exagero escolhido, encenação. **Esticar e comprimir** aqui é da coluna, dos joelhos e do
  pano; malha só estica em criatura mole (geleca), rosto e efeito. Osso não muda de comprimento.

### 3.2 O corpo como cadeia
- A ordem de quem parte conta a força. Golpe e arremesso: chão, quadril, peito, ombro, cotovelo, punho, arma. Atenção:
  olho, cabeça, ombro, tronco, pé. Cansaço: peito, ombro, cabeça.
- Quadril e peito giram em sentidos contrários; a pelve sobe sobre a perna de apoio e cai na troca; a cabeça fica mais
  quieta que o peito. O peso está sempre mais num pé que no outro.
- Nada começa nem termina junto. O último a assentar é a ponta: dedo, cabelo, barra da roupa.

### 3.3 Andar, correr, virar, parar
- O pé manda: apoio que escorrega estraga todo o resto. Conserte o pé antes de enfeitar o braço.
- Andar: calcanhar, planta, ponta; braço contrário à perna; pequenas diferenças entre um passo e o outro.
- Correr: tronco à frente **conforme a aceleração**, não conforme a velocidade; compressão no contato, suspensão visível,
  fôlego no peito e na boca. Ladeira muda passada e tronco.
- Virar inclina para dentro da curva e reposiciona o pé; frear leva o tronco adiante e só depois o traz de volta.

### 3.4 Rosto
- Poucas formas, grandes e legíveis na distância de jogo. Uma emoção se lê com sobrancelha, pálpebra e canto da boca.
- Tempo de emoção: olho primeiro, sobrancelha, boca; chega depressa, segura, sai devagar. Assimetria leve.
- Em repouso a boca fica fechada; a boca acompanha o que a pessoa faz (pirulito, cachimbo, fumaça). Regra do dono.
- A deformação do rosto não pode quebrar a sombra dele: mexeu em forma, passe pela C3.

### 3.5 Parado (idle)
- **Porte de cada herói (palavras do dono, 27/12/2026):** Kaya másculo, confiante, guerreiro; Anahí feminina, sensual, delicada. Gesto
  novo nasce daí. Nela, sensual é graça do corpo (peso numa perna, mãos macias), nunca câmera ou pose que a exponha. Números em `HeroBearing.cs`; captura `-zxjeito`.
- Camadas com relógios que não se casam: respiração (barriga, depois peito, depois ombro), peso que troca de perna,
  olhar, dedos. Por cima, **gestos raros**: ajeitar a alça, olhar o céu, esfregar o braço, sentir a brisa no rosto.
- O gesto nasce da situação: recobrar o fôlego depois de correr, encolher na chuva, olhar quem passa. Sorteio puro lê
  como tique. Nenhum gesto se repete em seguida; entre um e outro há **imobilidade de verdade**.
- Gesto de repouso se interrompe no quadro em que o jogador mexe no controle.

### 3.6 Cabelo, roupa e carga
- Cada peça tem ficha: massa, rigidez, amortecimento, arrasto do vento, tempo de assentar. Couro assenta antes de linho;
  mecha comprida depois de franja. Escreva a ficha no código, ao lado da constante.
- O cabelo se move em grupos de mechas e guarda a silhueta. Atraso, passagem do ponto **uma** vez, assentamento. Balançou
  três vezes, virou gelatina. No cabelo da Anahí é o que mais importa para o dono.
- Parado e sem vento, a peça volta à forma em que foi modelada.

### 3.7 Mundo e vento
- **Um vento só.** Quem se mexe com o ar lê `WindField.At` (C#) ou `ZxWindOf` (shader) no próprio lugar, e `_ZxAirTravel`; `_Time` sozinho é para o que não depende de vento
  (chama, água corrente, asa).
- A rajada é uma **frente que anda**: capim, arbusto, copa e cabelo respondem na ordem em que ela passa e cada um no seu
  tempo (capim já, galho depois, tronco quase nada). Entre rajadas, calmaria.
- Queda irregular de folha, semente e pétala: poucas, em lugares certos, com fim (pousa, some na água).
- Água, nuvem, névoa e sombra de nuvem andam devagar e nunca pulsam. "Nada piscando" (C1) vale aqui também.

### 3.8 Ma (間): a pausa
- Depois de um acontecimento forte, um intervalo com menos coisas mexendo: o vento, um pássaro, a respiração voltando.
- É ausência escolhida, não falta de animação: no quadro parado ainda respira alguém e ainda passa o ar.
- **Nunca toma o controle do jogador.** Nada de cena, câmera travada ou lentidão imposta. A câmera pode recuar um pouco com
  o herói parado e volta ao primeiro toque: o dono aprovou e está feito (27/12/2026, `ThirdPersonCamera.AtPeace`: 7 s quieto,
  2 m em 20 s). Outra mudança de câmera se propõe antes.

### 3.9 Combate
- Seis tempos: preparação, acúmulo, execução, contato, continuidade, recuperação do equilíbrio. No golpe leve do jogador
  preparação e acúmulo cabem juntos em 0,12 s (o `swingDelay` de hoje): faça a pose anterior já ser a preparação.
- Criatura: a preparação é o aviso ao jogador. Nunca encurte sem o dono, nem a esconda atrás de efeito.
- O peso da arma aparece em três lugares: quanto o corpo se compromete, quanto a arma passa do ponto, quanto demora a
  voltar. Lança não volta como marreta. A parada de impacto cresce com a arma e só nos golpes que importam.
- Quem apanha conta a força tanto quanto quem bate.

### 3.10 A pose como desenho
- Todo quadro-chave vale como ilustração: silhueta que se lê em preto, linha de ação clara, mãos fora do tronco, sem dois
  membros paralelos. O traço fica inteiro na dobra (C2) e a sombra do rosto não salta (C3).
- A junta guarda o volume: cotovelo, ombro, virilha e joelho têm forma corretiva; dobra que murcha se conserta no Blender.

## 4. Sintoma → causa provável → onde olhar → como confirmar

| Sintoma | Causa provável | Onde | Confirmar |
|---|---|---|---|
| "parece robô", "duro" | laço idêntico e lado espelhado; juntas que assentam juntas | `CapturedGround`; relógios do repouso | `movimento.py marcha` (espelho, ciclo) e `gesto` (leque) |
| "flutua", sem peso | pelve sem subida e descida; sem compressão no contato; tempo igual na ida e na volta | `.Walk`, `AbsorbLanding` | bacia em cm; `gesto` na parada; quadros seguidos do contato |
| pé patina | cadência fora da velocidade; pose mudada sem refazer o apoio | `.Gait`, `FootHold` | `Tools/measure_locomotion.py` no CSV do `-zxstride`; morador: `atores_mede.py` |
| "elástico" | osso esticando, peso de pele, junta sem forma corretiva | modelo, `VillagerJoints.cs` | `atores_mede.py` (comprimento dos ossos); olhar a dobra ampliada |
| estalo na troca de estado | mistura que parte da pose do clipe e não da última pose desenhada | `ApplyPose`, `_oneShot` | `movimento.py ritmo` com câmera parada; dois quadros vizinhos lado a lado |
| golpe sem impacto | sem parada proporcional, sem passagem do ponto, quem apanha não reage | `GameFeel`, `ImpactMotion` | folha dos quadros em volta do contato |
| golpe atrasado | preparação posta antes do dano, no jogador | `PlayerCombat` (`swingDelay`) | quadro do comando até o do contato, antes e depois |
| rosto de cera | olho parado; tudo entra e sai junto | `HeroExpression`, `ModelledFace`, `VillagerFace` | `-zxatores -zxparte olhos,boca`; `-zxrosto -zxparte atuacao` |
| cabelo de gelatina ou de tábua | pouco amortecimento; ou todas as mechas com o mesmo ar | `HairChains`, `KayaHair` | `-zxcabelo` (o log diz balanço e penetração) |
| vento "de ventilador" | seno constante, sem rajada nem calmaria; cada um com o seu `_Time` | shader da peça | procurar `_Time` sem `_ZxWind`; sequência de câmera parada |
| mundo morto quando se para | nada reage além do herói; sem gestos raros | `diagnostico/9-movimento.md` | 40 s parado no jogo, sem tocar em nada |

## 5. Receitas

### 5.1 Quebrar o espelho e o laço da marcha
**Já existe** para braços, peito e tempo do passo (`LooseLimbs.cs`, desde 29/12/2026): mude os números dele, não crie outra camada.
Pequenas diferenças **por passo**, sorteadas uma vez a cada contato do pé e misturadas durante o voo: amplitude do braço,
giro do peito, inclinação da cabeça, altura da pelve. Comece em 2 a 4% e com relógio próprio; nunca mexa no pé de apoio.
Uma diferença fixa entre os lados (a mão da arma, a bolsa) dá personalidade. Alvo e prova: espelho e ciclo sobem no
`movimento.py marcha`, o pé não escorrega mais que antes, e o olho não vê manqueira.

### 5.2 Assentar em leque
**Já existe** nos braços ao andar, trotar, correr e parar (`Pendulum`, em `LooseLimbs.cs`); falta no golpe.
Na parada, no golpe e na virada, dê a cada elo o seu atraso (pelve 0, peito +2 quadros, braço +4, punho +6, a 60 por
segundo) e uma passagem do ponto só. Filtro de mola com amortecimento por junta resolve, desde que seja feito com o
tempo do quadro (`1 - exp(-k*dt)`), não com fração fixa: a 30 e a 144 quadros por segundo tem de dar o mesmo gesto.

### 5.3 Repouso com memória
Guarde o que acabou de acontecer (correu, lutou, molhou-se, chegou a um mirante) e quanto faz. A situação escolhe o gesto;
um saco sem repetição escolhe entre os que servem; um intervalo irregular decide quando. Cada gesto tem entrada, pose
segurada e saída, e corta em até 0,15 s no primeiro toque do controle: leia a intenção (`RequestedGroundSpeed`), não
`_stillTime`, que só zera depois que o corpo já andou. Um gesto por vez, feito e aprovado, antes do outro.

### 5.4 Rajada que se vê passar
**Já existe** (27/12/2026): um mapa de rajadas de 512 m que se repete e anda com o vento, lido igual no shader (`ZxGust`) e no
C# (`WindField.Gust`). O cabelo do herói levanta quando a onda do capim chega a ele. Peça nova que o ar move usa isso; não
crie outro ruído. A frente sobe rápido e desce devagar, com calmaria entre uma e outra (`WindFieldTests`). Vento zero continua
zero: testes e bancadas contam com isso. Ao subir amplitude, meça C1: a primeira versão era correta e tímida demais para se ver.
**Efeito raro não se prova com uma foto do vale:** conte no mundo (teste) quantos há por perto e só então procure na imagem.

### 5.5 Peso por arma
Uma tabela por classe de arma, num lugar só: parada de impacto, tremor, passagem do ponto, volta. Parta dos valores de
hoje para a espada; muda uma classe por volta. O tempo do dano não entra na tabela.

### 5.6 Cadência de desenho (12, 18 e 24 poses por segundo)
É **experimento**, atrás de uma bandeira de captura, nunca ligado por conta própria. O dono rejeita qualquer coisa que
pisque, e cadência baixa pode ser lida como travamento.
- Segura-se só a **pose desenhada**. Câmera, física, colisão, controle, deslocamento e dano seguem em todo quadro.
- Pose segurada em corpo que anda faz o pé patinar: **não use em locomoção**. Candidatos: golpe pesado, reação ao golpe,
  gesto de criatura parada, rosto, efeito.
- Cabelo e pano simulados partem do osso segurado e dão tranco: ou seguram junto, ou recebem o osso liso.
- Onde: a pose segurada entra no fim de `ApplyPose`, que mistura a partir do osso do quadro anterior; segurar antes dela faz a
  mistura correr atrás da própria pose.
- Segure por pose-chave, não por relógio cego: contato e pose extrema sempre caem num quadro mostrado.
- Prova: o mesmo gesto nas três cadências e no normal, capturado a 60 por segundo, lado a lado em filme (não em foto), e o dono
  escolhe. O filme é código de captura: pede a autorização dele antes. Em 27/12/2026 ele disse que ainda não quer ver.
- Pediu "12 quadros em tudo"? Diga o que acontece (pé patina, controle parece travar, cabelo dá tranco), ofereça o teste num
  golpe pesado e num gesto de criatura, e não ligue no jogo inteiro.

### 5.7 Onde fazer
Pose, tempo e camada: C#, no animador. Clipe novo ou conserto de clipe e de forma corretiva: Blender 3.6 por script
(`Tools/`), com o método de poses da skill `scenario-blender-animation` (leia pelo método: os scripts dela são de outra
versão). Folha, capim e bandeira: shader (`2-shaders.md`). `scenario-unity-animation` fala de Mecanim: aqui serve só para
vocabulário.

## 6. Como capturar

Rode pelo `bateria.py`, com `--herois kaya,anahi`. Leia **a sequência**, não a foto.

| Quero julgar | Captura | Medida |
|---|---|---|
| marcha, partida, parada | `-zxgait` (com `-zxtri`, três vistas; `-zxarmado`, espada na mão) | `movimento.py marcha` e `gesto` |
| pé no terreno, inversão | `-zxstride` | `Tools/measure_locomotion.py <antes>.csv <depois>.csv`; separe ida e volta |
| combo, sacar, guardar | `-zxclips` (6 quadros por clipe: só pose); `-zxcrouch -zxtri -zxgolpes espada\|galho\|duas\|grande\|lanca\|maos -zxempe` (sequência) | olho |
| golpe recebido, pesado, rastro | `-zximpact`; `-zxduel` (com inimigo e trava) | `estabilidade.py --qps 24`; olho |
| pulo, esquiva, nado, escalada, planador | `-zxjump`, `-zxdodge`, `-zxswim`, `-zxclimb`, `-zxglide` | olho |
| rosto do herói | `-zxrosto -zxparte expressoes,olhar,atuacao` (Anahí); `-zxkaya -zxparte expressao` (Kaya); `-zxface -zxeffort` (fôlego, 30/s) | olho |
| cabelo, saia | `-zxcabelo` (Anahí, com `-zxcostas`); `-zxroupa corticeira` em qualquer captura de movimento | log do jogo; olho |
| morador, corpo e rosto | `-zxatores -zxquem <ids>` | `Tools/Moradores/atores_mede.py`, `panos_mede.py` |
| criatura | a dela no `AGENTS.md`; `-zxtroll -zxfilme 30` grava filme | regras da captura; olho |
| vento, mundo | `-zxarbusto` (trecho `-andar-`, câmera fixa); `-zxfield`, `-zxsquall` | `movimento.py ritmo --qps 30`; C1 |

**Leitura cega da silhueta.** `folha.py` com quadros pequenos do gesto, entregues a quem não sabe o nome do clipe (um
agente separado serve): se a pessoa não diz a ação, a intenção e onde está o peso, a pose não lê. Repita com os quadros
fora de ordem para saber se há antecipação reconhecível.

**Filme.** Só `-zxtroll -zxfilme` e o `-zxteaser` gravam filme. Nas outras, a sequência em folha é o que há; o que depende
de ritmo ao vivo vai para "O que testar no jogo".

## 7. Critérios de aceite

Valem as quatro checagens da rubrica (C10 a C13), em nota 2 ou 3. O gesto está pronto quando, no executável, nos dois
heróis quando for de herói:

1. a silhueta diz a ação sem o nome do clipe, e a intenção vem antes do movimento;
2. o peso se vê: compressão no contato, passagem do ponto, volta ao equilíbrio;
3. o pé de apoio não anda mais que antes; 4. as juntas assentam em leque;
5. a troca de estado não estala, inclusive interrompida no meio;
6. a repetição não se percebe em 40 s; 7. cabelo e pano seguem o corpo e assentam;
8. o rosto combina com a ação; 9. nada atravessa nada, de frente, de lado e **pelas costas**;
10. C1, C2 e C3 não pioraram; 11. **o comando responde no mesmo tempo de antes**, em quadros;
12. dá o mesmo gesto a 30 e a 144 quadros por segundo.

## 8. Armadilhas

- **Foto bonita não prova movimento** e CSV bom não prova beleza. As duas provas, sempre.
- `AnimationClip.SampleAnimation` não move osso fora do editor: teste do editor passa e o jogo mostra o boneco parado.
- Movimento novo em cima de um laço esconde o laço por um minuto. Corrija o laço.
- `Time.timeScale` cai na parada de impacto: relógio de gesto que deve continuar usa tempo sem escala, e vice-versa.
- `Random` do jogo é de jogo (a captura precisa se repetir): gesto usa relógio próprio, como `HeroExpression` já faz.
- Ordem de execução: animador, `KayaRig`, `DirectLayer` (1100), `BackRest` (1120), `HeroPresenter` (1150), `SecondBlade`
  (1160), `HeroBow` (1180), `PetalSkirt` (1203), `HairChains` (1205), rosto (1210). Quem escreve osso depois
  do cabelo faz o cabelo atravessar o corpo.
- O medidor de moradores tem alarmes falsos conhecidos (martelo na bigorna, manga bufante): olhe a folha ampliada.
- Kaya e Anahí têm proporção, cabelo e rosto diferentes. Pose aprovada num não vale para o outro.
- Sistema novo de física, IK ou "motor de animação" ao lado do que existe é quase sempre um segundo dono do mesmo osso.

## 9. Quando passar a bola

| Para | O quê |
|---|---|
| `3-personagens.md` | peso de pele, forma corretiva, sombra e traço do rosto e da dobra |
| `4-criaturas.md` | cor, pelo e dissolução; o gesto fica aqui |
| `5-ambiente.md` | malha, custo e cintilação de capim, folha e água; a rajada e o ritmo ficam aqui |
| `6-luz-e-clima.md` | nuvem, névoa, facho de luz e chuva como imagem |
| `7-efeitos.md` | tremor, faísca e rastro como imagem; quanto a parada dura, os dois juntos |
| `8-desempenho.md` | custo de simulação e de osso por personagem |
| dono | tudo o que mexe com controle, dano, cadência ou personalidade |
