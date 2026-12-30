# Combate e armas: padrão de implementação

Leia antes de mexer em dano, vida, arma, golpe do herói, projétil, escudo, elemento ou efeito de impacto. O golpe das criaturas está em [criaturas](criaturas.md); atributos e raridade, em [itens-inventario-e-salvamento](itens-inventario-e-salvamento.md).

## Regras
1. Ponha conta e tabela no domínio (`DamageRules`, `WeaponCatalog`, `StatBlock`, `ElementalReactions`); o Runtime só pergunta.
2. Tire vida só por `Health.TakeDamage`, `Health.Drain` ou `Health.Slay`: é ali que valem armadura, vida dourada, escudo de energia e morte.
3. Passe `direction` (de quem bate para quem apanha) em todo golpe: sem ela, o corpo não reage para o lado certo e não sai faísca.
4. Use `fixedDamage: true` no dano que não é golpe (frio, calor, queda, afogamento, raio da chuva): armadura não protege dele.
5. Ofereça todo golpe contra o herói primeiro a `IDamageInterceptor.TryIntercept`, senão o escudo e a defesa perfeita não funcionam contra ele.
6. Faça projétil, explosão e poder de área do herói passarem por `ImpactResolver.Resolve`; golpe de lâmina avisa com `ImpactResolver.NotifyDamaged`. É desse evento que saem o número na tela, a pausa e o tremor.
7. Mude o tempo do jogo só por `GameFeel` (`HitStop`, `SlowMotion`, `SetFocus`): ele é o único dono de `Time.timeScale`.
8. Tire a hora do acerto do clipe (`DirectClip.Strikes`), para o dano cair com a lâmina na frente.
9. Gaste 1 de durabilidade por golpe que acerta, não por alvo; quebrou, chame `PlayerCharacter.OnWeaponBroke`.
10. Só ponha arma no jogo com modelo próprio, uma arma por modelo; duas espadas diferem em força e atributos. Regra do dono.
11. Leve arma de duas mãos (`WeaponDefinition.OnBack`) nas costas, nunca na cintura; o arco não fica em lugar nenhum: surge na mão. Regras do dono.
12. Não renomeie ids (`espada_1`, `jura_de_guaraci`): estão nas jornadas salvas.
13. Confira todo golpe e toda arma com Kaya e com Anahí.

## Como funciona

### Um golpe do herói, do botão à vida
1. `PlayerCombat` escolhe: combo (`Swing` → `BasicSwing`), pesado (`HeavySwing` → `StartHeavy`), chute (`Kick`), arremesso (`Throw`), arco (`Shoot`) ou gesto do cajado (`Cast`, sem dano).
2. Golpe com clipe próprio usa `StartClip`; os outros disparam o evento `Acted(ActionKind)`, que `CharacterAnimator.Play` mostra.
3. `Cut` e `Strike` agendam o acerto com a força do golpe e a arma daquele instante. Com duas armas, a segunda bate 0,1 s depois, a metade.
4. `ResolveSwing` varre uma esfera à frente (1,7 m com uma mão, 2,2 com duas, 2,8 com lança), bate nos objetos soltos (`LooseProp.Swing`) e acha cada `Health`.
5. `WeaponInstance.Strike` gasta a arma e devolve o dano; somam-se os multiplicadores; `Health.TakeDamage` aplica.
6. `ImpactResolver.NotifyDamaged` avisa, e `IKnockbackReceiver.Knockback` empurra (3,5; 7 com duas mãos).

Força dos golpes: 1, 1,1 e 1,5 no combo de uma mão; 2,1 no pesado; 4,2 no salto. O fecho do combo só dobra em arma com o modificador `WeaponModifier.CriticalHit`.

### Multiplicadores (`DamageRules`)
| Situação | Valor |
|---|---|
| Bicho que não percebeu o herói (`SneakMultiplier`) | ×8 |
| Congelado (`FrozenMultiplier`) | ×3 |
| O golpe que acaba com a arma (`LastHitMultiplier`) | ×2 |
| Crítico (`CriticalMultiplier`) | ×1,5 |
| Segunda arma (`SecondWeaponMultiplier`) | ×0,5 |
| Arremesso de arma gasta (`ThrowDamagedMultiplier`) | ×2 |

Armadura subtrai, com mínimo de 1 (`Taken`). Queda não fere até 6 m e mata a partir de 30 m (`FallDamage`).

### `Health`
Vale para herói e criatura. A ordem do desconto é vida dourada (`Temporary`), escudo de energia (`Ward`), vida (`Current`). Depois vêm o evento `Damaged`, o estado do elemento e `Died`.
- Gelo congela 1,2 s; raio atordoa 2 s; fogo queima 3 s (1 ponto a cada 0,5 s) e descongela.
- `Drain` tira sem armadura, sem reação e sem evento `Damaged` (a Geleca que suga). `Slay` mata através de qualquer defesa (o raio de quem puxa a espada da pedra).
- `PlayerCharacter.Recalculate` leva os atributos vestidos para `Defense`, `Loudness`, `Fireproof`, `Unfreezable` e `Ward`. Não os escreva em outro lugar.

### `ImpactResolver`
`Resolve(ElementalImpact)` acha tudo no raio, menos o `Owner`; aplica furtividade, gelo, dano e empurrão; bate em objeto solto, espantalho, planta e escada; aplica o elemento nas `ElementalSurface`; e, se for raio com `Chains`, salta de alvo em alvo.

| Evento | Quem ouve |
|---|---|
| `Damaged` (alvo, quanto, impacto, especial) | `GameFeel` (só golpe do herói) e `GameHud` (número) |
| `Resolved` | `EffectsPresenter`: o clarão da área |
| `Chained` | `EffectsPresenter`: o arco do raio |

Campos úteis de `ElementalImpact`: `FixedDamage`, `SkipSurfaces` (não mexe no mundo nem mostra clarão), `OwnLook` (o efeito visual é de quem chamou), `SneakMultiplier`.

### Projéteis
| Classe | De quem | Números |
|---|---|---|
| `Projectile` (`Launch` com `ShotStats`) | flecha e arma arremessada do herói | flecha: 45 m/s, 60 m; arremesso: 22 m/s, 18 m |
| `EnemyArrow` | goblin arqueiro | 21 m/s, 30 m; a defesa perfeita devolve |
| `EnemyPinecone` | Bugio | em arco; a defesa perfeita devolve |

O herói está na camada 2 (Ignore Raycast), para câmera e mira passarem por ele. Projétil inimigo procura em todas as camadas, como `EnemyPinecone` e `EnemyArrow`; com `Physics.DefaultRaycastLayers` ele atravessa o herói sem erro nenhum (foi o defeito da flecha até 29/12/2026). Teste de projétil põe o alvo na camada 2, e a captura prova com o herói de verdade: imite `ArrowCapture` (`-zxcamp -zxparte flecha`).

### Escudo e esquiva
`PlayerCombat.TryIntercept` vale para golpe vindo da frente (produto escalar de 0,3 ou mais). Pular com o escudo erguido abre 0,25 s de defesa perfeita: dano zero, escudo sem gasto, e o atacante fica atordoado (`EnemyBrain`: 2 s). Fora disso, `WeaponInstance.Block` segura até a guarda e o resto passa. `PlayerMotor.Dodge` lê `EnemyBrain.IsWindingUp`, `WindupRemaining` e `DodgeReach` para reconhecer a esquiva perfeita e abrir a Rajada.

### Armas
`WeaponDefinition` é o tipo; `WeaponInstance`, o exemplar (durabilidade, atributos, raridade). `WeaponCatalog.All` traz uma por modelo, a lista do console; `WeaponCatalog.Find` acha todas as forças, de 0 a 4 (`espada_0`, `espada_1`...).

| Classe | Ataque | Durabilidade | Combo |
|---|---|---|---|
| `OneHanded` | 4, 10, 18, 26, 36 | 8, 20, 26, 32, 40 | 3 clipes |
| `TwoHanded` | ×1,5 | ×1,1 | `ComboHits` 3 |
| `Spear` | ×0,7 | ×1,3 | `ComboHits` 5, sem pesado |
| `Bow` | 4, 8, 14, 22, 30 | 20, 30, 40, 55, 70 | gasta 1 por tiro |
| `Shield` (guarda) | 10, 20, 35, 50, 65 | 10, 20, 35, 50, 70 | 1 ou 2 por bloqueio |
| `Staff` | 0 | 100 | só o gesto |

- **Malha**: `TravelGear.For(definição)` devolve arma e bainha. Com `Modelled`, lê `Resources/Models/Props/<id>.bytes` (metros, punho no zero, ponta em +Z, cor e brilho por ponto); sem ele, desenha por código.
- **Cintura**: saca e guarda por clipe; guarda sozinha após 6 s.
- **Costas**: `HeroPresenter.Back.cs` move só os braços enquanto as pernas seguem. Sacar 0,95 s (`BackDraw`), a mão chega em 0,36 s (`BackGrab`), guardar 1,15 s (`BackSheathe`). O cajado tem caminho próprio, `HeroPresenter.CarryStaff`.
- **Arco**: `HeroBow` forma o arco na mão em 0,23 s e o desfaz em 0,30 s; `BowMagic` desenha as lascas de luz. Não gasta mana.
- **Única**: `UniqueDefinition` em `Uniques.All`; `Treasure` para a que espera em um lugar do mundo (Jura de Guaraci).

### Elementos
`Element`: `Fire`, `Ice`, `Lightning`, `Wind`. `ElementalReactions.React(superfície, elemento)` é a tabela; `ElementalSurface` aplica: capim queima 6 s, espalha a até 2,3 m e rebrota em 45 s, e molhado não pega. `WaterVolume.Electrify` fere quem está na água. No vale, só a água do lago tem `ElementalSurface`; o capim que queima e o metal que conduz estão na ilha de provas.

### Efeito de impacto
- `GameFeel`: acerto do herói para o tempo por 0,06 s e treme 0,12; furtivo, 0,12 s e 0,25. O tremor da câmera é o quadrado de `Trauma`.
- `ImpactCues.Emit`: faísca do golpe, chamada por `ImpactMotion` em quem tem `CharacterAnimator`. Direção zero é dano de ambiente: sem faísca.
- `GroundBlow.Strike`: poeira e pedras de golpe pesado no chão.
- Rastro da lâmina: `BladeRibbon`, pelos `Strikes` do clipe.

## Receitas

### Arma nova
Imite a Jura de Guaraci (`WeaponCatalog.SunOath`) ou o cajado (`WeaponCatalog.MacawStaff`).
1. Tenha o modelo do dono em `Art`. Exporte para `Resources/Models/Props/<id>.bytes` com um script como `Tools/Espadas/jura_exporta.py`.
2. `Domain/Weapons.cs`: `WeaponDefinition` com `modelled: true`, acrescentada no construtor de `WeaponCatalog`. Comum entra também em `WeaponCatalog.All`; única entra em `Uniques.All`, não em `All`.
3. `TravelGear.For`: a bainha de arma modelada é a da espada de duas mãos com guarda larga (`WideGuard`). Outro formato precisa de ramo próprio.
4. Saque: `OnBack` decide pela classe. Machado e lança pendem de cabeça para cima; veja `Closed` e `HeadUp` em `HeroPresenter`.
5. Só cai de bicho se `ItemDropTable` puder sorteá-la (usa classe e força, `WeaponCatalog.ForTier`); fora disso, ponha-a em baú ou lugar do mundo.
6. Nada a fazer no console e no documento de itens: `ItemDirectory` lê os catálogos, e o build refaz `Docs/Itens-do-jogo.html`. Procure `[itens]` no log.
7. Provas: `CrouchFlowTests` (as `*OnTheBack`), `ItemDirectoryTests` e as capturas com `-zxarma <nome de drop>`.

### Ataque novo do herói
Imite `PlayerCombat.StartHeavy` com `CharacterRig.LeapAttack`.
1. Clipe em `Resources/Models/Skinned/Animacoes`; ver [movimento-e-animacao](movimento-e-animacao.md).
2. Corte e ritmo em `ClipCut` (`From`, `Pace`, `Strikes`); nome do arquivo no estilo de `CharacterRig`; carga em `SkinnedHero`.
3. `PlayerCombat`: valor em `ClipAction` se for outro papel, `StartClip` e um `Cut` para cada `Strikes`, com a força em constante nomeada.
4. Acerte a força pelo dano por segundo do golpe que ele substitui, não pelo dano de um acerto.
5. Garanta que pulo, esquiva e dano interrompem o golpe e limpam os acertos agendados.
6. Meça com `-zxpesado -zxtri`: a lâmina não entra no corpo e o pé não escorrega.

### Efeito elemental
- **Superfície que reage**: `SurfaceKind` e o caso em `ElementalReactions.React`, teste em `DomainTests`; no mundo, `ElementalSurface` com `Kind` no objeto que tem o colisor.
- **Golpe com elemento**: atributo em `StatId`, lido em `ResolveSwing`, como `BurningBlows` faz com fogo.
- **Poder de área**: um `ElementalImpact` em `ImpactResolver.Resolve`, como `WaveRunner`, com `OwnLook = true` se desenha o próprio efeito, e custo de mana no domínio (`WaveRun`, `ManaModel`).
- **Cor e nome**: `Palette.ForElement` e `ElementalReactions.DisplayName`; não crie outra cor de fogo ou raio.

### Dano de ambiente
1. Número no domínio (`Temperature`, `BreathModel`, `DormideiraSites.Bite`).
2. Contínuo ou inevitável: `Health.TakeDamage(pontos, elemento, fixedDamage: true)`, sem direção, em intervalos. Exemplo: `PlayerClimate`.
3. Em área: `ImpactResolver.Resolve` com `FixedDamage`. Exemplo: `WeatherEffects.Strike` (o raio da chuva).
4. Vem de uma coisa que morde ou bate: trate como golpe, com aviso antes, `TryIntercept` e `direction`. Exemplo: `Dormideira`.
5. Se pode ferir em captura de outro assunto, dê a ele um `Quiet`.

## Não faça
- Não mexa em `Health.Current` por fora nem crie outra classe de vida.
- Não escreva `Time.timeScale`: a pausa do golpe e a câmera lenta brigariam com você.
- Não marque a hora do acerto com número solto quando o golpe tem clipe.
- Não crie arma que só muda de nome ou de cor: foram retiradas em 28/12/2026.
- Não devolva runa nem magia nativa ao herói: saíram em 28/12/2026; a mana é do Traje do Jacarandá.
- Não dê golpe ao cajado: ele só tem o gesto; os poderes esperam o dono.
- Não pendure o arco no corpo: `HeroBow` o faz surgir e sumir na mão.
- Não some o efeito visual de `Resolve` a outro seu: use `OwnLook`.

## Conferir
- Edit Mode: `DomainTests`, `ItemDirectoryTests`, `FlaskTests`.
- Play Mode: `ImpactFlowTests` (escudo e defesa perfeita), `SwordClipFlowTests`, `BareHandedTests`, `DodgeFlowTests`, `BowFlowTests`, `BowMagicTests`, `CrouchFlowTests`, `UniqueItemTests`, `HookTests` (elementos, desgaste), `LockOnTests`.
- Capturas, com os dois heróis: `-zxpesado -zxtri`; `-zxpesado -zxcombo -zxtri`, com e sem `-zxescudo`; `-zxcrouch -zxtri -zxgolpes <arma>`, com e sem `-zxempe`; `-zxarco`; `-zxcajado mao`; `-zxequip`; `-zxitens`; `-zxtrava`; `-zxcamp -zxparte flecha`.
- Olhe: lâmina fora da coxa e do rosto; mão no cabo ao sacar; arma inteira nas costas ao correr e agachar; o bicho recua para longe do golpe; o arco nunca pela metade.

## Em aberto
- **Caminho único do dano**: o comentário de `ImpactResolver` diz que flecha, golpe e clima passam por ele, mas a lâmina chama `Health.TakeDamage` e só avisa o evento, e o golpe das criaturas não avisa. Por isso, golpe com `BurningBlows` não acende capim.
- **Quanto foi tirado**: `ImpactResolver` e `PlayerCombat` contam `Current` e `Temporary`; o golpe das criaturas conta também `Ward`.
- **Regras sem uso hoje**: `DamageRules.HeadshotMultiplier`, `StatId.AncientProficiency` e `WeaponDefinition.Anchor` (nenhuma arma o liga). Vento não tem nenhuma fonte no jogo, e gelo só vem do frio sobre o herói: nada hoje congela um bicho.
- **Arma que não quebra**: o GDD diz que nenhuma está no jogo, mas `WeaponInstance.Unbreakable` vale para toda arma única; a Jura de Guaraci gasta até zero e descansa 8 min (`AnchorRechargeSeconds`).
- **Armadura e ambiente**: o fogo do capim (`ElementalSurface`) e a água eletrizada (`WaterVolume.Electrify`) não usam dano fixo, embora o comentário de `Health.TakeDamage` ponha o fogo entre os fixos; frio, calor, queda, fôlego e raio da chuva usam.
- **Números da Jura de Guaraci** são provisórios: o dono define os atributos depois.
- **Lança** ainda não tem golpe pesado (`HeavySwing` sai sem fazer nada).
- **Combo de uma mão**: `ComboHits` diz 4 e o GDD também; com a espada, os clipes fazem 3.
