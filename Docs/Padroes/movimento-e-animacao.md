# Movimento e animação: padrão de implementação

Leia antes de mexer em andar, correr, pular, nadar, escalar, agachar, golpes, poses, clipes, câmera ou trava de mira do herói.

## Regras
1. Mova o corpo só pelo `PlayerMotor`; a animação mostra o que ele fez e nunca desloca o `transform` do herói.
2. Leia tecla, mouse e controle só em `PlayerInputReader`, para as capturas poderem imitar um jogador.
3. Prove animação no executável: `AnimationClip.SampleAnimation` só move ossos no editor. Todo clipe passa por `PlayableGraph` em atualização manual.
4. Carregue clipe por `MotionClip.Load` ou `DirectLayer.Load`, a partir de um nome em `RigStyle.Hero`. Não use Animator Controller.
5. Gire as juntas de controle do `CharacterRig`, não os ossos do FBX: quem copia para os ossos é o `SkinnedRigDriver`.
6. Ajuste feito por cima da pose tem hora certa (tabela abaixo) e se desfaz antes da pose seguinte, senão acumula a cada quadro.
7. Mantenha a fase do passo ao trocar de ritmo e o pé de apoio parado no chão: o pé que escorrega é o defeito que mais aparece. No fim da parada, um pé que a pose deixa longe vai até lá num passinho (`CharacterAnimator.Ease.cs`), nunca de um quadro para o outro.
8. Meça alcance e passada no corpo que toca o clipe (`HeroModel.Proportions`, `DirectLayer.Measure`); as pernas da Anahí são outras.
9. Suavize com `1 - Mathf.Exp(-k * dt)` ou `Mathf.MoveTowards`, para o resultado não mudar com a taxa de quadros. Em câmera e entrada, `dt` é `PlayerInputReader.PresentationDelta`.
10. Escreva `[DefaultExecutionOrder]` em componente novo que mexe em osso, com o motivo.
11. Confira com os dois heróis, e com espada, escudo e mãos vazias.

## Como funciona

### Do botão à tela
1. `PlayerInputReader` lê os aparelhos.
2. `PlayerMotor.Update` escolhe ritmo e estado e move o `CharacterController`.
3. `PlayerCombat` decide golpe, saque e clipe (`PlayerCombat.CurrentClip`, `PlayerCombat.Blow`).
4. `HeroPresenter.PlayClips` manda o `DirectLayer` tocar o golpe ou a passada.
5. No `LateUpdate`, nesta ordem:

| Ordem | Componente | Faz |
|---|---|---|
| 0 | `CharacterAnimator` | a pose por código ou por `MotionClip`, e os pés no chão |
| 1000 | `SkinnedRigDriver` | copia as juntas para os ossos |
| 1100 | `DirectLayer` | clipe osso a osso por cima e, no fim, os braços soltos (`LooseLimbs`) |
| 1120 a 1190 | `BackRest`, `HeroPresenter`, `SecondBlade`, `HeroBow`, `WaveRunner` | armas, mãos, bainha, arco |
| 1200 | `KayaRig` | torções, formas corretivas e músculos da Anahí (`BodyMuscles`) |
| 1203, 1205 | `PetalSkirt`, `HairChains`, `KayaHair` | saia e cabelo |
| 1210 | `HeroExpression` | rosto |
| 1380 | `HeelLift` | sola e salto; o corpo sobe ou desce por último e leva junto o que pende das costas (`HeelLift.Back`, o berço do `BackRest`) |

Quem liga tudo é `PrototypeWorld` (o vale também o usa, com `PlayerOnly`): motor, combate, animador, apresentador e câmera se falam por `Func` e eventos ligados ali (`PlayerMotor.Rooted`, `PlayerMotor.Aloft`, `PlayerMotor.RootStep`, `PlayerMotor.OwnWalkSpeed`, `PlayerCombat.Acted`).

### Motor
`PlayerMotor` é `partial`: `PlayerMotor.Climbing.cs`, `PlayerMotor.Dive.cs`, `PlayerMotor.Support.cs` (piso que se move), `PlayerMotor.Wave.cs`, `PlayerMotor.Slide.cs`, `PlayerMotor.Thrown.cs` (`Throw`: uma pancada o joga para o alto). Estados em `PlayerMotor.State`: `Grounded`, `Airborne`, `Climbing`, `Gliding`, `Swimming`. Agachar, mergulhar, esquivar e a onda **não** são estados: são propriedades (`Crouching`, `Diving`, `Dodging`, `Waving`, `Sliding`) dentro deles.

| Grandeza | Valor |
|---|---|
| Andar | 1,6 m/s; Anahí de mãos livres, 1,3 (`HeroBearing.WalkSpeed`) |
| Trote / corrida | 4 / 7 m/s |
| Agachado | 0,9 m/s; cápsula de 1,35 m em 0,25 s |
| Nado (devagar / toque / segurando) | 1,4 / 2,4 / 3,8 m/s; mergulhando, 2,4 / 3,6 / 5,8 (`SwimRules`) |
| Escalada / planeio | 2 m/s / 7 m/s caindo 1,8 |
| Pulo | 1,3 m, gravidade -22 m/s² |
| Esquiva | 9 m/s, 0,35 s sem dano |
| Rocha que se escala | normal com Y até 0,55 |
| Queda | machuca a partir de 6 m, mata a partir de 30 |

- **Ritmo** (`PaceModel`, regra do dono): sem botão, anda; toque no Shift de até 0,2 s, trota até outro toque; segurar, corre. Direcional inclinado até a metade nunca passa de andar. Vale igual na água, na tona e no fundo, com os três nados.
- **Nado** (`SwimRules`, regra do dono): gasta 12/s devagar, o dobro com um toque, quatro vezes segurando. Sem vigor (`PlayerMotor.Spent`) ele não morre nem perde vida: para, boia e só volta a nadar ou mergulhar com a barra cheia. No fundo, sobe sozinho a 2,4 m/s e a falta de ar não machuca nessa subida.
- **Fôlego** (`StaminaModel`): 1000 por roda, até 3; volta 50 por segundo depois de 0,5 s, só no chão ou nadando. Zerou, só anda até encher por completo. Correr gasta 132/s, escalar 114/s, planar 30/s.
- **Ar** (`BreathModel`): 40 s embaixo d'água; depois, 4 de dano a cada 1,5 s.
- Escalada proibida por `NoHolds`, `ClosedToHands` ou `Indoors`.
- **Superfície em que ninguém para** (`Slippery`, a Árvore Anciã e a serra fechada entre regiões; regra do dono, 29/12/2026): a mais de 0,2 m do solo o herói escorrega até ele, sem controle. Os primeiros 10 m da queda que começa num escorregão não machucam. Números em `SlideModel`; pose em `CharacterAnimator.Skid`. A pé, a madeira é parede acima do tornozelo (`PlayerMotor.RefuseBark`). Para outra peça, chame `Slippery.Mark` e feche com tampa inclinada todo buraco sem saída.
- Subir degrau é imediato na física; `PlayerMotor.SmoothSteps` atrasa só o desenho (`IVisualOffset`).

### Pose por código
`CharacterAnimator` monta uma `CharacterAnimator.Pose` por quadro: base do `Locomotion`, mira ou guarda, `DuelFootwork`, `DodgeMotion`, `ApplyAction`, `GatherMotion`, `ImpactMotion`, repouso; depois `ApplyPose` suaviza (golpes quase sem suavizar) e `AdaptFeetToGround` põe as solas no chão. `RestoreFeet` desfaz isso no quadro seguinte.

Movimentos com classe própria: `SneakMotion` (agachado), `SwimMotion`, `ClimbMotion`, `WindGlider`, `BowPose`.

Convenção das juntas, em graus, com repouso em zero: +X leva o membro pendente para trás e -X para a frente; cotovelo dobra em -X, joelho em +X; +X no tornozelo aponta o pé para baixo; -X fecha os dedos.

### Dois tipos de clipe
| | `MotionClip` | `DirectClip` |
|---|---|---|
| Como toca | amostrado uma vez, 30 por segundo, em `CharacterAnimator.Pose` | osso por osso, ao vivo, em uma cópia escondida em `Clipes` |
| Precisa de | FBX | FBX e `<nome>_repouso.json` |
| Usado em | parado, andar comum, partida, parada, viradas, pulo, chute, escalada, agachado | trote, corrida, andar da Anahí, golpes de espada, saque, guarda, cajado |
| Mistura | com as poses por código | por peso, sobre a pose por código |

Os dois ficam em `Resources/Models/Skinned/Animacoes`, com esqueleto do Mixamo. `ModelImportSettings` os importa como Generic, sem compressão. O caminho mais novo, para movimento do corpo inteiro, é o `DirectClip`.

- **Passadas** (`DirectLayer.Gait.cs`): cada `Gait` mede uma vez velocidade, chão e pouso do pé esquerdo. `Gait.Quicker` divide a diferença de velocidade entre passo mais rápido e mais longo. `HeroPresenter.GaitFor` escolhe qual toca; defendendo, mirando ou em ação, volta o corpo por código. Mais em [Andar e correr](../Personagem-Kaya.md#andar-e-correr).
- **Parada** (`DirectLayer.Stand`, um `Gait` sem velocidade): vem de `HeroBearing.StandClip`, hoje só na Anahí, e toca quando `HeroPresenter.Stands` diz que ela está em pé, de mãos vazias e sem outra tarefa. Com arma na mão ou conversando vale a pose por código. A figura do inventário a começa do primeiro quadro (`DirectLayer.Pose`). `DirectLayer.AtRest` diz se é ela que está tocando.
- **Passos próprios** (`OwnSteps`, nomes em `HeroBearing.Steps`, hoje só na Anahí): arrancar, parar e virar, entre a parada e o andar dela, de mãos livres e só no ritmo de andar. Cada `StepClip` é um clipe mais um `<nome>_passos.json` com o caminho, o giro, a fase do andar e os pés no chão. O motor pergunta a cada quadro (`PlayerMotor.Steps.cs`) quanto anda e gira, e o `DirectLayer.PlayStep` desenha o mesmo segundo. Para o resto do corpo, é o andar (`DirectLayer.Moving`). Qualquer outra ação encerra o passo no mesmo quadro. Nele, quem diz qual pé apoia é o próprio clipe, e o pé fica preso pela ponta (`DirectLayer.Settle`), porque ela gira sobre ela: preso pelo calcanhar, o giro empurrava o pé 9 cm. Limites em `StepModel`.
- **Golpes** (`ClipCut`): trecho, ritmo e acertos de um clipe. O caminho do quadril sai da pose e vai ao motor (`DirectClip.Travel` → `PlayerCombat.RootStep` → `PlayerMotor.RootStep`), e o motor fica preso por `PlayerMotor.Rooted`.
- **Clipe parado no lugar**: `DirectClip.PlacesFeet` deixa os pés por conta de `DirectLayer.Stand.cs`. Exemplo: o cajado.
- **Conserto**: `DirectClip.Mend` refaz quadros ruins; `DirectClip.FlatSoles` baixa o calcanhar de clipe gravado de salto.

### Saque e guarda
`PlayerCombat.SwordState`: `Sheathed`, `Drawing`, `Drawn`, `Sheathing`. Na cintura toca o clipe de corpo inteiro. Nas costas (`PlayerCombat.Slung`) só o braço se move (`PlayerCombat.ArmsOnly`): saca em 0,95 s, guarda em 1,15 s, e as pernas seguem livres. A arma guarda-se sozinha depois de 6 s parado e sem luta. A lâmina na bainha está em `HeroPresenter.Sheath.cs`; costas, em `HeroPresenter.Back.cs`; cajado, em `HeroPresenter.Staff.cs`.

### Porte
`HeroBearing` guarda, por herói, poucos graus somados aos mesmos clipes por `CharacterAnimator.Bearing.cs`. Vale só em pé, de mãos vazias e sem luta. Kaya: másculo, confiante, guerreiro. Anahí: feminina, sensual, delicada (palavras do dono).

### Braços soltos
Andar, trotar e correr são laços gravados: sozinhos, repetem o mesmo gesto a cada passo. `LooseLimbs` age sobre a pose pronta, do peito para cima, e nunca toca bacia, pernas ou pés.
- **Peso** (`Pendulum`): antebraço e mão atrasam, passam do ponto e assentam; o braço fica para trás na partida, segue na parada e abre na curva; o ombro cede no pouso, com o braço ainda pendurado na vertical (girá-lo junto joga a mão contra o quadril). É mola com passo interno fixo: igual a 30 e a 144 quadros por segundo.
- **Variação** (`SwingVariety`): cada balanço sorteia alcance, cotovelo, abertura e mão, parecidos com os do anterior; de tempos em tempos o jeito inteiro muda por alguns passos (um braço preguiçoso, os dois largos, mãos mais baixas), sem repetir o último. Também o passo varia em até 2% (`LooseLimbs.Tempo`), com o pé preso ao chão.
- **Jeito** (`LimbManner`): em `HeroBearing.Arms` para cada herói, e vale também no trote e na corrida; nos moradores, sorteado pelo nome em `VillagerActor.Arms.cs`.
- **Braços do trote** (`TrotArms`, em `LimbManner.Trot`): a gravação do trote abre os cotovelos 48 graus para os lados e os dobra e estica 55 a cada passada. A Anahí tem os próprios números (pedido do dono, 29/12/2026): cada ângulo guarda só uma parte do balanço, em volta de um meio dela. Vale na medida em que o clipe do trote está no corpo (`LooseLimbs.Jogging`); o Kaya fica com a gravação. O braço do escudo também se acalma, com ele empunhado: sem isso o disco abria e fechava a cada passada.
- **Quem decide se o braço está livre** é `HeroPresenter.LoosenArms`: golpe, guarda, mira, trava, agachar, coletar e escalar o tomam inteiro; arma ou escudo na mão deixam um terço do balanço e nada do punho. As folgas da bainha, do escudo e da coxa vêm depois e veem o braço já solto.
- **Mão fora do corpo** (`HeroPresenter.ClearBody`, com `BodyClearance`): última das folgas do braço livre, depois da bainha, do escudo e da coxa, para só acrescentar o que ainda falta. `HeroPresenter.BareArms` a desliga em teste que compara a pose com o clipe.
- **Folga entra e sai aos poucos**: a que afasta o braço do escudo ou da espada (`HeroPresenter.ClearRim`, `ClearHilt`) começa antes do contato e tem peso próprio na volta. Uma folga que liga de um quadro para o outro aparece como tranco no braço. Arma presa ao corpo, na cintura ou nas costas, precisa de folga para os dois lados do balanço (`ClearHilt`, e o par dele em `SecondBlade`), porque nenhum balanço passa no mesmo lugar do anterior.
- **Comparar uma passada com outra** (teste ou captura): ligue `LooseLimbs.Still` durante a medida e desligue no fim. Sem isso, duas corridas iguais podem terminar a parada em poses diferentes.

### Cajado na mão
`HeroPresenter.HoldStaff` diz onde vai o punho e para onde a haste aponta; `CarryStaff` leva o braço até lá.
- **Parado ou andando** (até 1,9 m/s): a ponta fica no chão (`WalkingStaff`). Pousa à frente com o pé esquerdo, não sai do lugar enquanto o corpo passa por ela e volta pelo ar com o pé direito; parado, descansa ao lado dos dedos e só muda de lugar se o herói girar ou se afastar. Sola grossa e salto erguem o corpo inteiro depois da pose (`HeelLift.Raises`): o que termina no chão é posto essa altura abaixo dele.
- **Trote, corrida, agachado e no ar**: vai inclinado para a frente (33 e 47 graus) e balança com o braço, um instante atrasado, porque tem peso (`Pendulum`).
- Nunca prenda o punho a um ponto fixo do quadril nem a haste a um ângulo fixo: era assim, e o dono viu o cajado "fixo".

### Câmera
`ThirdPersonCamera`, no `LateUpdate`. Distância 5,35 m (roda: 1,2 a 12), pivô a 1,7 m, ombro 0,6 m, inclinação -35 a 70 graus (-60 com arco, -72 mergulhando).

| Situação | O que muda |
|---|---|
| Corrida | campo de visão abre até 4 graus; olha um pouco adiante |
| Arco | chega a 2,85 m, campo de visão fecha 9 graus |
| Trava de mira | gira para o alvo e afasta para no mínimo 3,6 m |
| Sob teto | baixa o pivô e chega a 3,47 m |
| Nado | no máximo 4,7 m na tona, 5,4 m no fundo; nunca para na linha d'água |
| Paz | 7 s sem tocar em nada: recua até 2,1 m em 20 s, volta em 1,2 s |
| Conversa, panela, estátua | enquadra o que está em `PlayerMotor.RestAt` |

Colisão: esfera de 0,3 m (`Clearance`). Troncos e postes em `RegionWorld.CameraCutouts` não puxam a câmera; ela só se desvia deles. Tremor vem de `GameFeel.AddTrauma`, ao quadrado.

### Trava de mira
`PlayerTargeting`: toque em R prende ou solta; segurar é escudo com trava enquanto dura. Pega até 22 m e 70 graus, solta aos 34 m ou com o alvo escondido por 2,5 s. Movimento rápido para o lado passa ao vizinho; alvo morto passa ao seguinte até 14 m. Sem alvo, `ThirdPersonCamera.Recenter`. Use `PlayerTargeting.Faced` para saber se o herói deve encarar o alvo.

## Receitas

### Acrescentar um clipe de corpo inteiro
Imite o do cajado (`StaffCastClip`) ou os do combo (`BasicAttack1Clip`).
1. Ponha o FBX, sem malha, em `Resources/Models/Skinned/Animacoes` como `heroi_<movimento>.fbx`.
2. Gere o repouso no Blender com `Tools/Blender/export_rest.py`; sem o `heroi_<movimento>_repouso.json`, `DirectClip.Load` devolve nulo.
3. Acrescente o campo do nome em `RigStyle`, o valor em `RigStyle.Hero` e o campo do clipe em `CharacterRig`.
4. Carregue em `SkinnedHero.LoadClips` com `direct.Load`. Se for golpe com passos, crie um `ClipCut`; se for no lugar, `PlacesFeet = true`.
5. Se vem de um botão, crie o valor em `PlayerCombat.ClipAction` e siga `StartClip`, `RootStep` e `EndClip`; `HeroPresenter.PlayClips` toca `PlayerCombat.Blow` sem mudança.
6. Se é passada, crie um `Gait` e a condição em `HeroPresenter.GaitFor`.
7. Olhe a ligação de volta à pose, com os dois heróis, no executável.

### Dar passos próprios a um herói
1. Ele precisa de andar e parada próprios (`HeroBearing.WalkClip`, `HeroBearing.StandClip`): os passos começam e terminam neles.
2. Gere os treze clipes no molde de `Tools/Anahi/passos` (`Tools/Anahi/passos/refaz.sh`), que sai com código 1 se faltar um. O passo é feito já na velocidade e na passada com que o jogo toca o andar.
3. Dê os nomes em `HeroBearing.Steps`. Faltando um clipe, nenhum vale.
4. Meça com `OwnStepsTests` e olhe `-zxmarchas -zxparte passos`.

### Acrescentar um gesto curto
1. Valor em `ActionKind` e duração em `CharacterAnimator.DefaultDuration`.
2. Caso em `CharacterAnimator.ApplyAction`, com um método que devolve a pose. Exemplo: `Pickup`; com clipe, `Vault`.
3. Dispare com `CharacterAnimator.Play`, ligado por evento em `PrototypeWorld`.

### Acrescentar um estado do herói
1. Veja se cabe como propriedade de um estado atual. É o caso comum: imite `PlayerMotor.Dive.cs` ou `PlayerMotor.Wave.cs`, em um `partial` novo.
2. Se as pernas e a gravidade são outras, crie o valor em `PlayerMotor.State`, o `Tick...` e o caso no `switch` de `PlayerMotor.Update`, e diga como se entra e como se sai.
3. Acrescente o valor em `Locomotion`, na propriedade `PlayerMotor.Locomotion` e no `switch` de `CharacterAnimator.LateUpdate`.
4. Procure `Locomotion.Swimming` e `State.Swimming` e trate o novo em cada lugar: fôlego, `HeelLift`, `HeroExpression`, `HairChains`, `KayaHair`, `HeroPresenter`, câmera.
5. Decida o que acontece com golpe, arco, trava de mira e dano nele.
6. Teste no molde de `SwimFlowTests` ou `GlideFlowTests`.

### Ajustar uma velocidade
1. Mude o campo no `PlayerMotor`. Nenhuma cena o sobrepõe: o componente nasce por código.
2. Se passar da faixa das passadas, reveja os limites em `HeroPresenter.GaitFor` e o `Gait.Quicker` em `SkinnedHero.LoadClips`.
3. Andar de um herói só: `HeroBearing.WalkSpeed`, junto com `WalkClip`.
4. Bônus de item não muda o campo: entra por `StatId`.
5. Meça o pé: `StrideChangeTests`, `WalkContinuityTests` e `-zxgait -zxtri`.

### Mudar o balanço dos braços
1. Um herói só: os números de `HeroBearing.Arms` (só no trote, `Trot`). Todos: as constantes de `LooseLimbs`.
2. Gesto novo que usa um braço andando: zere o `Free` daquele lado em `HeroPresenter.LoosenArms`.
3. Meça com `-zxgait -zxtri` (a amplitude de um balanço para o outro) e rode `LooseLimbsTests` e `RunningArmsTests`.

### Ajustar a câmera
1. Comportamento novo é um peso de 0 a 1 suavizado, misturado em `wanted`, `shoulder`, `center` ou no campo de visão, como `_duel` e `_aim`. Não escreva a posição final por fora.
2. Mantenha a passagem por `Clearance` e `FollowDistance`: sem elas a lente entra na parede.
3. Herói levado a outro lugar: `ThirdPersonCamera.Face`. Painel aberto: `ThirdPersonCamera.Covered`.
4. Captura que fica parada não recua, por causa de `ThirdPersonCamera.CalmInCaptures`; ligue-o só se for isso que ela mostra.

### Mudar o porte
Mude só os números de `HeroBearing` e confira com `-zxjeito`. Movimento diferente de verdade é clipe próprio, como `anahi_andar`.

## Não faça
- Não meça a sola dela por `CharacterRig.Contacts` depois do `HeelLift`: esses pontos descem com o quadril, o pé desenhado não. Use `SoleGauge`.
- Não use `Animator` com root motion, o componente Animation nem `SampleAnimation` no herói.
- Não conserte braço dentro do corpo mudando a junta uma vez: ajuste no `LateUpdate` do `HeroPresenter` (`HoldArms`) e solte no `Update` (`FreeArms`).
- Não meça a pose final no `Update` nem no `LateUpdate` comum: use um componente de ordem alta, como a sonda de `HeroGripTests`.
- Não leia `PlayerMotor.Velocity` para escolher passada sobre piso que se move: use `PlayerMotor.LocomotionVelocity`.
- Não afine velocidade ou fase só no olho do editor.
- Não use os clipes `heroi_correr_rapido`, `heroi_ataque_basico_1` e `heroi_ataque_basico_2`: são antigos e o jogo não os toca.
- Não siga a tecla V de [locomocao-humana](../locomocao-humana.md) para andar: ela não existe mais. O resto do documento (medidas, painel F3) serve de histórico, feito no corpo antigo.

## Conferir
- Testes: `PaceTests`, `PaceFlowTests`, `MovementFeelTests`, `LocomotionMatrixTests`, `StrideChangeTests`, `WalkContinuityTests`, `RunningArmsTests`, `LooseLimbsTests`, `StopFeetTests`, `OwnStepsTests`, `KneeCycleTests`, `DirectClipTests`, `SwordClipFlowTests`, `CrouchFlowTests`, `DodgeFlowTests`, `JumpFlowTests`, `ClimbFlowTests`, `SwimFlowTests`, `GlideFlowTests`, `CameraFlowTests`, `LockOnTests`, `BowFlowTests`, `AncientTreeFlowTests`.

| Mudou | Captura | O que olhar |
|---|---|---|
| Passada | `-zxgait -zxtri`, `-zxwalk` | pé de apoio parado, pernas em posições diferentes |
| Passos próprios | `-zxmarchas -zxparte passos -zxheroi anahi` | pé de apoio parado, sem salto entre parada, passo e andar |
| Clipe | `-zxclips` | o corpo se mexe, sem salto na entrada e na saída |
| Golpe | `-zxpesado -zxtri`, com `-zxcombo` e `-zxescudo` | lâmina fora do corpo, pé sem escorregar |
| Agachar e saque | `-zxcrouch -zxtri -zxgolpes espada` | mão ou lâmina na coxa, boca da bainha |
| Porte e câmera em paz | `-zxjeito` | recuo de uns 2 m e volta no primeiro passo |
| Trava, arco | `-zxtrava`, `-zxarco` | alvo no quadro, câmera de volta às costas |
| Escorregar da Árvore Anciã | `-zxancia` | chega ao solo sem parar na madeira, pés sobre a casca |
| Nado e vigor na água | `-zxmarchas -zxparte nado` | três ritmos diferentes, queixo fora d'água, boiando sem sair do lugar |
| Mergulho | `-zxlago -zxparte mergulho` | corpo inclinado, lente fora da linha d'água |

## Em aberto
- Há dois caminhos de clipe. `DirectClip` é o mais novo; o andar do Kaya, o pulo e a escalada continuam em `MotionClip`, sem decisão de migrar.
- O andar tem duas velocidades: 1,6 m/s e, na Anahí de mãos livres, 1,3. O dono ainda não comentou a dela.
- Os números do motor, do combate e da câmera são `[SerializeField]` que ninguém preenche; nos sistemas novos eles ficam em constante ou no domínio.

## Revisão de animação pelo dono

No Exzel Editor, o histórico acompanha o clipe ao mudar de quadro. Desfazer e refazer selecionam o quadro e o osso editados. Descartar alterações restaura o clipe do jogo na prévia inteira, inclusive ao trabalhar sobre uma versão reaberta. Só o processo de revisão abaixo remove uma versão temporária.

Consulte `python Tools/Visualizador/temporarias.py listar` antes de alterar um clipe. O Exzel Editor grava na raiz em Anim_Temp-EXZELEDIT com o padrão EDIT_AAAAMMDD_HHMM_nome_original_v01.fbx. O contador em .versoes.sqlite avança por clipe, inclusive depois de descartes. O JSON do mesmo nome identifica o personagem, a ação, o FBX original, os quadros a partir de 1, giros, deslocamentos e hashes. O editor mostra centímetros e guarda metros no JSON. Na cena temporária do Blender, desative a conexão automática das juntas para permitir ler a posição da cabeça do osso sem prender à ponta do pai. Em clipes_moradores o nome é o da ação e o FBX contém todas as ações.

1. Aguarde aprovação ou reprovação explícita da versão pelo dono. Enquanto pendente, mantenha a cópia fora de Assets.
2. Reprovada, execute `python Tools/Visualizador/temporarias.py reprovar NOME_DO_FBX`. Confira a lista. Não apague versões irmãs.
3. Aprovada, execute `python Tools/Visualizador/temporarias.py aprovar NOME_DO_FBX`. O comando preserva o anterior em Builds/visualizador/originais, troca o conteúdo no caminho original e mantém o .meta. Se o hash mudou, interrompa a troca para preservar outras correções, inclusive ações do mesmo FBX.
4. Preserve a alteração na receita que gera o clipe. Confira duração, eventos, contato, roupa e o restante das ações compartilhadas. Gere o executável do jogo e valide as capturas correspondentes. A prévia do editor não aplica todas as correções em tempo de execução da Unity.
