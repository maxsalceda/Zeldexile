# Diagnóstico 9: movimento, 27/12/2026

> Foto tirada por leitura de código e por três capturas do dia; confirme na captura antes de agir; risque o item quando resolver.

Marcas: [leitura] li no código; [medido] programa deu o número; [visto] abri a imagem; [suspeita] sem prova no executável.
Imagens e CSV em `Builds/vis/movimento/base` (executável de 26/12/2026, 23:18). Régua: a diretriz do dono, em
`references/especialistas/9-movimento.md`, seção 3.

## O que já está no caminho da diretriz

Partida e virada com inércia (a freada só em parte: item 11); o olho sai antes da cabeça; fôlego que sobe com a corrida e demora a baixar; piscada
irregular; mão contra a chuva, susto do raio e mãos ao fogo; cabelo, saia e cortina com massa; sombra de nuvem; o vale tem
aves, borboletas, pétalas e moradores com rotina. [leitura] Não refaça: parta daqui.

## Deficiências, da mais grave para a menos

### 1. Correndo na estrada, o pé de apoio escorrega
- **Evidência:** [medido] `-zxstride`, corrida de ida (quadros 94 a 126): média de 72 mm por apoio (Kaya) e 73 mm (Anahí), pior
  apoio 144 e 124 mm, quase tudo em saltos de 40 mm por quadro. Na volta (353 a 386), 8 e 9 mm; andando, menos de 2 mm.
  O gesto na foto está bonito; só o número e o jogo ao vivo mostram.
- **Suspeita:** a ida cruza os trilhos fundos da estrada e a adaptação ao terreno refaz a perna sem prender o pé. Não
  conferido: compare com `Bare` contra `Height` do relevo e com a mesma corrida na grama.
- **Outros da mesma medida:** freada do sprint até 42 mm (Kaya) e 82 mm (Anahí); inversão andando 73 mm; no sprint 80 e 92 mm.
- **Onde:** `CharacterAnimator.Gait.cs` (apoio). **Checagem:** C11. **Tamanho:** média. **Depende do dono:** não.

### 2. ~~A marcha é espelho e laço quase perfeitos~~ (braços resolvidos em 29/12/2026)

Os braços agora têm peso, variam a cada balanço e mudam de jeito de tempos em tempos (`LooseLimbs.cs`; "Braços soltos" em
`Docs/Padroes/movimento-e-animacao.md`). Pernas e bacia seguem no laço do clipe, só com o passo variando até 2%. O que segue é o retrato de antes.
- **Evidência:** [medido] correndo, os dois lados diferem 0,8% (Kaya) e 0,9% (Anahí) da amplitude, e um passo do seguinte
  0,6% e 0,7%; andando, o passo repete em 0,0% e 0,1%. Pista plana e direcional firme: no vale o terreno disfarça um pouco.
- **Onde:** `TravelPose` em `CharacterAnimator.cs`: `balance = 0.42f` aproxima um lado do outro de propósito, por cima do
  clipe; `CapturedGround` só repete o clipe. **Checagem:** C11. **Correção:** soltar esse equilíbrio aos poucos e a receita 5.1. **Tamanho:** pequena a média.
  **Depende do dono:** não, na força sutil; ele julga o resultado.

### 3. Herói parado: um laço, poucos gestos e nenhuma memória do que houve
- **Evidência:** [leitura] `CapturedGround` toca `Rig.Idle` em volta, `RelaxStance` respira com um seno de 1,65 rad/s e o
  olhar passeia por senos; a perna de apoio só muda numa freada (`_standRight`), nunca com ele parado; não há gesto de ajeitar roupa ou alça, nem reação a
  frio, calor ou brisa sem chuva. Na Anahí há humores passageiros (`Whims`); no Kaya não. [suspeita] de que o laço se
  perceba em 40 s: não há captura disso.
- **Checagem:** C12. **Correção:** receita 5.3, um gesto por vez. **Tamanho:** média. **Depende do dono:** sim, a
  personalidade de cada um (pergunta 1).

### 4. ~~Não existe "a mesma rajada" para o campo, a copa e o cabelo~~ (resolvido em 27/12/2026)
- Campo único em `WindField.cs` e `ZxGust` (`Atmosphere.cginc`): capim, copa, água, fogo, cabelo, saia, cortina e bandeira leem
  a mesma rajada no próprio lugar. [medido] sobe a 0,79/s e desce a 0,33/s, 47% de calmaria; C1 e C8 dentro do ruído.

### 5. ~~Kaya e Anahí se mexem igual~~ (resolvido em parte em 27/12/2026)

Parados e andando de mãos vazias cada um tem o seu porte (`HeroBearing.cs`, captura `-zxjeito`); desde 29/12/2026, também os braços
no trote e na corrida (`HeroBearing.Arms`). Lutar, agachar e os gestos raros continuam iguais nos dois. O que segue é o retrato de antes.
- **Evidência:** [visto] folhas `Builds/vis/movimento/folha-ataque-kaya.jpg` e `-anahi.jpg`: as mesmas poses, na mesma
  ordem, no combo e na corrida; [medido] mesmas medidas de marcha nos dois (tabela da C11); [leitura] os mesmos clipes
  `heroi_*` em `CharacterRig.cs`.
- **Checagem:** C10, C12. **Correção:** camada de estilo por herói sobre os mesmos clipes (postura, largura do braço, giro
  do quadril, tempo de volta), sem clipe novo. **Tamanho:** média. **Depende do dono:** sim (pergunta 1).

### 6. Entre andar e trotar o corpo flutua
- **Evidência:** [medido] a 2,4 m/s a bacia sobe e desce 0,8 cm, contra 3,7 andando e 2,8 no trote, com 24% do tempo sem pé
  no chão. [suspeita] a causa é a mistura dos dois clipes, cujas subidas se anulam. No teclado o herói passa rápido por essa
  faixa; no analógico pode ficar nela.
- **Checagem:** C11. **Correção:** subida e descida da pelve calculadas pela fase na faixa de mistura. **Tamanho:** pequena.
  **Depende do dono:** não.

### 7. Parada de impacto igual para toda arma
- **Evidência:** [leitura] `GameFeel.OnDamaged`: 0,06 s em qualquer acerto do herói, 0,12 s no furtivo. Galho, lança e espada
  grande param igual; o alvo pequeno e o grande também.
- **Checagem:** C10, C7. **Correção:** receita 5.5, junto do relógio da captura (`diagnostico/7-efeitos.md`, item 3).
  **Tamanho:** pequena. **Depende do dono:** não, se o tempo do dano não mudar.

### 8. ~~O mundo só cede ao herói e quase só as árvores de flor soltam algo~~ (resolvido em 27/12/2026)
- Capim e arbusto cedem a bichos e moradores (`WalkersInGrass.cs`, até 8 perto da câmera); oito espécies sem flor soltam folha
  seca; poeira e semente contra o sol (`AirMotes.cs`). [visto] goblin de pé abre o capim em volta dos pés.
- **Resta:** capim deitado não guarda rastro duradouro; a quantidade de folhas e poeira espera o olho do dono.

### 9. Nada marca a pausa depois do que é intenso

(27/12/2026: a câmera recua 2 m em 20 s depois de 7 s de quietude, e volta ao primeiro toque. A pausa depois da luta ainda falta.)
- **Evidência:** [leitura] a câmera do jogador não muda com o herói parado e não achei nada ligado ao fim de uma luta.
- **Checagem:** C12. **Correção:** seção 3.8 do especialista. **Tamanho:** média. **Depende do dono:** sim (pergunta 2).

### 10. O que ainda não dá para provar
Herói parado por 40 s com os ossos (fotos seguidas dá para ter: `foto` repetida no `-zxponto`, ou `-zxface`); golpe do jogador em quadros seguidos de câmera parada sem relevo do fundo; filme de qualquer captura
que não seja o troll e o teaser; a mesma sequência a 30 e a 144 quadros por segundo. Todas são código de captura
(`references/bancada.md`, seção 11).

### 11. A corrida não tem peso, e a freada não passa do ponto
- **Evidência:** [medido] a bacia mexe 2,5 cm correndo e 3,7 andando; sobe e desce no mesmo tempo (10 quadros e 10) e só cede
  1,6 cm depois do contato. Na freada o tronco vai de 21 a 8 graus e para ali, sem passar do ponto. [leitura] a altura do
  quadril sai da sola mais baixa, com teto de 3,2 cm de voo (`ApplyPose`); a corrida não tem clipe de partida nem de parada.
- **Checagem:** C11, C10. **Correção:** descida rápida no contato e subida lenta na impulsão; uma passagem do ponto do tronco
  na freada. Depois do item 1. **Tamanho:** média. **Depende do dono:** não.

## Por onde começar

Item 1 (o pé), depois 11, 6 e 2 (o resto da marcha: aparece o tempo todo, já tem medida e não espera decisão) e 7 (impacto).

## Perguntas para o dono (respondidas em 27/12/2026)

1. Em uma frase cada, como o Kaya e a Anahí se portam? **Kaya: másculo, confiante, guerreiro. Anahí: feminina, sensual, delicada.**
2. Com o herói parado olhando a paisagem, a câmera pode recuar devagar e voltar ao primeiro toque, ou fica sempre igual? **Sim: feito.**
3. Quer ver um teste de golpe desenhado a 12, 18 e 24 poses por segundo ao lado do normal, em filme, para escolher? **Ainda não: não faça o filme sem ele pedir.**
