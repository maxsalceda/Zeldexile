# Anahí, a heroína

A segunda escolha do começo do jogo, desde 23/12/2026. Kaya ou Anahí: a jornada, as falas e as regras são as mesmas; mudam o
corpo, o rosto, o nome e a concordância ("meu filho", "minha filha"). Personagem original e adulta. O dono pediu traços
inspirados em Rei Hino, de *Sailor Moon* (cabelo preto-violeta liso e comprido, olhos violeta, olhar firme); nenhum uniforme,
símbolo ou nome da série entra no jogo.

**Aparência:** dezenove anos, 1,67 m, pele clara, olhos grandes de íris violeta viva, nariz e boca pequenos, queixo fino. Ombros estreitos,
cintura fina e quadril marcado. Cabelo preto de reflexo violeta até o quadril, solto, com volume e risca no alto, franja em pontas desiguais, duas
mechas longas e finas à frente dos ombros e fios soltos. Desde 29/12/2026 é o modelo Meshy do dono (`Art/Meshy/anahi_cabelo`), feito para chegar perto da imagem de
referência dele; o anterior foi apagado em 29/12/2026, com o sim do dono. Começa com o básico, no padrão do Kaya: camisa de linho cru, calça vermelho-tijolo de barra dobrada
(a cor da flor da corticeira, que dá o nome a ela) e chinelas de couro. A roupa de baixo é um biquíni simples
violeta-escuro de viés claro (28/12/2026, a pedido do dono), pintado na pele: não é peça. **Só aparece quando não há roupa por cima**, para não aparecer sob nenhum traje. São quatro
peles, `anahi_corpo_cor` (inteiro), `_semcima`, `_sembaixo` e `_lisa` (sem desenho nenhum no corpo); `KayaRig.Refresh` escolhe pelo campo `fecha` de cada peça no json: `cima`, `baixo` ou `tudo` (o macacão).
**Peça nova de tronco ou de pernas precisa do `fecha`**; a que é aberta no peito (a jaqueta da Arara-azul) fica sem ele, e então a parte de cima continua. O desenho está em `a35_pinta.py`
(`python Tools/Anahi/a35_pinta.py corpo`, depois `refaz.sh exporta`). Conferir uma peça sem as outras: `-zxroupa araraazul -zxsem Legs`.

## Arquivos do jogo

Em `Zeldexile/Assets/Zeldexile/Resources/Models/Skinned`:

| Arquivo | O que é |
|---|---|
| `anahi.fbx` | Esqueleto de 561 ossos e as malhas `Anahi_Corpo` (203 mil triângulos), `Anahi_Rosto` (22 mil, 54 formas), `Anahi_Olhos`, `Anahi_Cabelo` (528 mil), `Anahi_Camisa`, `Anahi_Calca`, `Anahi_Alpercatas` e `Anahi_Correia` |
| `anahi_repouso.json`, `anahi_rig.json` | Os mesmos formatos do Kaya, com campos a mais em `anahi_rig.json`: `musculos`, `rostoOssos` e `rostoFormas` (o que move cada osso fino), `olhos` (centro e limites do giro), `cadeias` (cabelo) e `colisores` (o que o cabelo não atravessa) |
| `anahi_vaqueiro.*`, `anahi_vq_*_cor.png` | O Couro de vaqueiro no corpo dela, com o cabelo assentado sob o chapéu |
| `anahi_extremos.*`, `anahi_ex_*_cor.png` | As luvas e as botas dos três conjuntos |
| `anahi_corticeira.*`, `anahi_co_*_cor.png` | O Traje da Corticeira: as cinco peças |
| `anahi_jacaranda.*`, `anahi_ja_*_cor.png` | O Traje do Jacarandá (bruxa azul e roxa); usa a mesma pele de colo aberto do outro traje |
| `anahi_*_cor.png` | Corpo, mãos, rosto, olhos, traços (cílios e sobrancelhas), boca, cabelo, roupa, chinelas e correia |

Código, em `Scripts/Runtime/Characters`:

- `Tools/Anahi/an_porte.py`: pernas 4,8 cm mais compridas e torneadas, coxa até 14% mais cheia, dedos 20% mais compridos e 23% mais finos, palma 7% mais estreita (pedido do dono em 28/12/2026). Quem mudar a grossura da coxa muda também `Proportions.Fleshed` (`Characters/HeroModel.cs`): é por ele que lâminas, tiras da bainha e mãos sabem onde a perna está.
  É aplicado na exportação, igual em corpo, ossos e **toda** roupa, que continua talhada no corpo antigo (`a53.blend`). Quem mudar um número ali exporta de novo os quatro: `a60`, `a70 exporta`, corticeira, jacarandá e arara (`arara/refaz.sh --so-exporta`).
- `HeroModel`: quem é cada herói e as proporções dele contra as do Kaya. Um herói novo começa aqui e em `Domain/Heroes.cs`.
- `KayaBody`, `KayaRig`: montam e vestem os dois; nada foi copiado para ela. No Kaya todas as proporções valem 1.
- `ModelledFace`: o rosto modelado (52 formas com os nomes da ARKit), as pálpebras e os olhos. `HeroExpression` decide o que ela sente; o Kaya continua com o rosto desenhado.
- `BodyMuscles`: os 82 músculos, que incham, esticam e afundam com a pose. `KayaRig.Solve` o chama por último.
- `PetalSkirt`: as pétalas da saia do Traje da Corticeira, com inércia, vento e colisão com o quadril e as pernas. Existe só enquanto a saia está vestida.
- `HairChains`: o cabelo em cadeias, com inércia, vento, água e colisão.
- `HeroMaterials`: os materiais só dela. `HeroEye.shader` é o olho; `ToonOutlineTextured.shader` ganhou o rosto modelado e as cores do cabelo como
  propriedades.

Na tela inicial, `ExzelTitle` mostra a página **"Quem vai atravessar o mar?"** e `HeroStage` põe os dois corpos vivos nela. A jornada
guarda quem foi escolhido; uma jornada antiga, sem esse campo, é do Kaya.

## Esqueleto

Os 191 ossos do Kaya, com os mesmos nomes e as mesmas rotações de repouso, nas posições do corpo dela: qualquer clipe serve aos dois.
A mais:

- **Olhos (2):** `LeftEye` e `RightEye`, um globo cada um. Giram até 24 graus para fora, 22 para dentro, 16 para cima e 18 para baixo.
- **Cabelo (141 ossos em 20 cadeias):** nove cadeias nas costas (11 ossos cada uma, de 3,5 cm junto à nuca a 8,5 cm na ponta: curtos onde o cabelo dobra sobre os
  ombros), quatro mechas à frente dos ombros (6 e 7), cinco na franja (2) e duas laterais (3).

- **Músculos (82) e rosto (196):** pedido do dono em 29/12/2026, com um esqueleto de outro jogo como medida de complexidade (462 ossos, sem malha). Nada dele foi copiado: nomes, lugares e
  movimentos são daqui. Fora o cabelo, o dela tem 463. `a58_ossos.py` acha o lugar de cada músculo com um raio do osso até a pele e escreve o movimento em `ossos.json`;
  no rosto, põe 191 pontos na pele (pálpebras, órbitas, sobrancelhas, testa, nariz, bochechas, sulcos, lábios em três voltas, queixo, mandíbula, orelhas), mais dentes e língua, e
  acha por mínimos quadrados quanto cada expressão move cada um. Os ossos fazem 88% das expressões; o resto continua como forma, e a soma difere da original em até 0,012 mm.
  Corpo e rosto são repartidos juntos (`an_ossos.aplica`): em separado, a emenda do pescoço abria 3 mm com o braço erguido.
  Para animar à mão no Blender: `Builds/anahi/anahi_ossos.blend`, que o `a60` grava com tudo.

**Rosto, 54 formas:** as 52 da ARKit e duas só nossas, `eyeBlinkHalfLeft/Right`. Uma forma anda em linha reta, e a pálpebra precisa rolar por cima do globo: a
meia-piscada empurra a pele para fora no meio do caminho, com o peso `4·b·(1-b)` da piscada `b`. O jogo cuida disso (`ModelledFace.Send`).

## O cabelo

**Dois cabelos desde 30/12/2026**, trocados pela Chiquinha, no acampamento (`Hairstyles`, `KayaRig.WearHair`). O do começo é **o rabo de cavalo** (`a53_rabo.py`, modelo Meshy do dono em `Art/Meshy/anahi_rabo`), de 29/12/2026, com o pedido de movimento livre; cor e divisão aprovadas pelo dono em 30/12. O cabelo solto, descrito mais abaixo,
vive em `anahi_solto.fbx`, juntado por `a62_solto.py`. Para refazê-lo: `ANAHI_CABELO=solta bash Tools/Anahi/refaz.sh cabelo` e os três trajes, numa pasta à parte.
- **Dividido na vertical** (pedido do dono, 29/12/2026, "para ficar com aspecto de mais fios"): 68 cm do elástico às pontas, o comprimento do modelo. O arco continua o do modelo; dele saem
  55 mechas estreitas que correm até embaixo, em três camadas mais 18 fios finos por cima, com vão entre uma e outra e pontas separadas (`abre`) e o relevo dos fios do modelo (`CAMADAS` em `a53_rabo.py`). Não é corte: ele não quer o rabo mais curto. Aprovado por ele em 30/12/2026, como a cor.
- **Peso** (pedido do dono, 29/12/2026: "não levantar com o vento, apenas com movimento"): só 12% do vento do tempo chega ao cabelo dela (`TailWind`), e um vento forte inclina o rabo uns 4°.
  O ar do próprio deslocamento chega inteiro: andar, correr, girar e pular o balançam e levantam. São seis cadeias de 12 ossos em volta do eixo, ligadas em anel e às de frente, para não achatar;
  o arco cede até 14° e dali para baixo cada trecho abre até 48°. Leva 78% do tranco da cabeça (o cabelo solto, 50%) e pesa 115% (`TailInertia`, `TailWeight`, `TailCalming` em `HairChains.cs`).
- **Malha:** 528 mil triângulos (o modelo tem 2,1 milhões). `a53_rabo_reduz.py` mede o relevo de cada fio no modelo inteiro e o grava em `cabelo.npz` (`fio`); `a53_rabo.py` o leva para a cor de vértice.
- **Cor de anime** (`HeroMaterials.Hair`): roxo mais claro, fios de cor chapada com linha escura entre eles e sem brilho, a pedido do dono.
- **Têmporas e franja:** duas mechas até o queixo e quatro cadeias na barra da franja, com os mesmos limites do cabelo solto. As **orelhas aparecem** de lado, e nenhum fio entra nelas
  (pedido do dono, 29/12/2026): a receita tira os fios finos que caíam sobre elas e puxa a mecha da têmpora para a frente. A regra de cobri-las era do cabelo solto.
- **Chapéus** (`an_chapeu.py`): o arco do rabo não cabe na copa. Ele sai da malha, e o resto desce por baixo da aba, seguro pela cabeça até ali (`prende`) e solto depois, sem passar da
  aba para cima (`Held` em `HairSim`). A aba do vaqueiro é curta: o rabo se junta na nuca, como amarrado sob ela, e abre em 17 cm.
- **Jaqueta da Arara-azul:** o rabo nasce no alto e cai por fora da gola; `araraazul_cabelo` só existe com o cabelo solto.
- **Luz e emenda:** a luz gravada na malha conta a cabeça e o rabo em separado; juntas, o rabo encostado deixava uma mancha escura pintada na nuca, que ficava lá quando ele balançava.
  Na emenda das duas peças da cabeça o relevo sai falso, e a receita continua os fios de um lado ao outro (`emenda`).
- **Avesso do modelo:** o casco e a franja vêm com uma face de dentro que atravessava a testa. A receita apaga o que nasce sob a pele.
- **Tremor:** a parada dela sacode a cabeça até 0,9 mm em um quadro, e o rabo acompanha parte disso. O teste e a captura contam só o que treme visto da cabeça **e** no ar; o teste desconta
  ainda o tranco da própria cabeça. Fora desses quadros o cabelo treme 0,2 mm.

### O cabelo solto

No jogo ele tem peso, como o rabo: passa 25% do vento (`LooseWind`), e só o movimento dela o levanta. Os fios saem da textura, mais marcados que nela (`HeroMaterials.Loose`).

Cada cadeia é simulada no jogo, não animada em clipe: responde a andar, correr, golpear, girar, pular, rolar, planar, nadar, chuva e vento. Vinte cápsulas medidas no corpo dela
seguram o cabelo por fora da cabeça, do tronco e dos braços, e outras cuidam do escudo guardado. Custa de 0,6 a 1,0 ms por quadro.
Nenhuma cápsula acompanha a camisa: quando os braços sobem, o pano anda centímetros e engolia as mechas da frente. Por isso `HairCloth` calcula a cada quadro onde
estão 100 pontos da camisa (ossos e formas corretivas) e apoia uma esfera por dentro de cada um (`panos` em `anahi_rig.json`). As mechas da frente encostam nas esferas
da frente e do ombro; as de trás, só nas viradas para trás, porque em cima do ombro a esfera brigaria com a cápsula e a mecha tremeria.
Vinte esferas ficam nas costas e cinco na barra de trás: as cápsulas do tronco são quase esferas e o pano passa delas na lombar, e a barra é fofa sobre o cós. Sem
elas o cabelo afundava na camisa ao cair de um pulo e as pontas sumiam atrás da barra ao andar.
Uma mecha que só encosta de lado em uma esfera é apoiada por esse lado. Só é mandada para a frente da esfera quando já afundou além da própria maciez (`ClothDeep`)
ou quando o pano passa por ela depressa (`SweepFrom`, `SweepOver`): mandada no primeiro toque, pulava três milímetros de uma vez cada vez que a cabeça virava, e o
cabelo tremia com ela parada.
O modelo do dono é uma peça só. `a53_solta.py` o encaixa na cabeça, acha as mechas (cada ponta e a altura em que ela se junta ao resto) e prende cada uma a uma cadeia:
- **Costas:** as mechas do modelo são tubos, e a do meio chegava à ponta com 17 mm: ao dobrar viravam um gomo ou um gancho. São afiladas, achatadas e endireitadas nos últimos 15 cm.
- **Mechas do tórax:** o dono as viu duras, sempre com o contorno do busto (29/12/2026). Do ponto mais alto do busto para baixo caem soltas, cada lado de um jeito; a rigidez cai a zero
  na ponta, e o giro de cada trecho **abre** de 20 a 36 graus rumo à ponta (antes fechava em 12). Não feche de novo.
  Em movimento a curva ainda seguia o busto, porque a força que a equilibra no repouso valia também no ar. Agora a forma modelada só vale com ela parada (`HairSim`, `LooseFrom` a `LooseAt`):
  de pé, a mecha desce esticada do queixo ao ponto mais alto do busto e dali cai a prumo (`Slacken`); com o tronco inclinado da corrida, cai a prumo desde cima (`LeanFrom`, `LeanAt`). De pé contra vento
  forte, como no planador, ela guarda a forma modelada (`PressedFrom`), senão afunda na camisa erguida pelos braços. Cair a prumo com o tronco reto a manda para os lados e para dentro da camisa.
- **Linha de ossos no meio da mecha:** a captura mede as juntas, não a malha. Com a linha 15 mm ao lado, a mecha do ombro esquerdo sumia na camisa e o log dizia 0,0 mm. A receita centra a linha nos
  vértices, engrossa as juntas do ombro (`OMBRO`) e três esferas a mais apoiam esse ombro (`a55_panos.py`). Confira sempre pela imagem.
- **Orelhas cobertas dos dois lados**, a pedido do dono. O alto da orelha e o couro cabeludo levam um forro da cor do cabelo, 1,2 mm acima da pele: nenhuma fresta mostra pele.
- **Fios que nascem no alto** são da cabeça até a nuca (1,45 a 1,53 m) e só daí para baixo da cadeia: presos a ela desde o alto, subiam como um arame quando ela girava.
- **Franja e têmporas** ficam a 7 mm da pele. Mais perto entravam no rosto no vento e ao planar.
- **Largura** atrás dos braços: uns 12 cm de cada lado. Mais larga, encosta no braço e dá um tranco a cada respiração.

Ao posar os ossos, `HairSim.Posed` limita o balanço em relação à cabeça, inclusive de cabeça baixa. A franja cede até 2,6°,
os primeiros dois trechos da lateral até 1,7° e a ponta junto ao queixo até 5,5°. Aplicar a trava diretamente na simulação fazia a ponta tremer em repouso.

**A franja não tapa os olhos.** O olho é fundo: a franja pende 2 cm à frente dele, e a câmera do jogo, de 10 a 18 graus acima, vê a barra 7 mm mais baixa
do que ela está. Com as pontas a 1,552 m, sobre os olhos, essa câmera via meio olho tapado. A primeira saída foi desenhar os olhos de novo, esmaecidos, por
cima do cabelo (um segundo material nos olhos, com stencil); o revisor achou artificial e ela foi retirada. Hoje as pontas descem
entre os olhos e por fora deles, e a testa aparece sobre cada olho; de frente e até 30 graus acima os dois ficam à vista. Confira com `-zxheroi anahi -zxponto Tools/Anahi/olhos_de_cima.txt` (o rosto de frente
de 0 a 40 graus acima, em volta da cabeça, à noite e no fim da tarde).

**O cabelo das costas ganha da roupa na profundidade.** Agachada, a camisa embola sobre o cós e passava por cima do cabelo: de costas, que é como o jogador a vê,
apareciam furos brancos no meio das mechas. Em poses gravadas do jogo, em todo furo o pano estava de 1 a 18 mm na frente da mecha (23 mm no pior quadro); as mechas
não se abriam. Nenhuma esfera acompanha esse embolado, e afastar o cabelo na simulação o deixaria boiando longe das costas. Por isso o cabelo comprido é desenhado
18 mm mais perto do olho (`_Lift` do `ToonOutlineTextured`, `Lift` em `HeroMaterials.cs`), ao longo do raio da câmera: na tela ele não sai do lugar, só ganha o teste
de profundidade contra o que estiver até 18 mm na frente dele. O traço vai junto; a sombra que ele projeta e a textura de profundidade ficam onde estavam. Vale das
escápulas para baixo e só no cabelo que cai atrás do tronco: `HeroMaterials.Weigh` grava no quarto UV da malha quanto cada vértice leva (nada acima de 1,34 m, tudo
abaixo de 1,22 m, nada nas mechas da frente, por onde passa um braço). Cabeça, pescoço, ombros e franja são desenhados como antes, e em todo o resto do jogo `_Lift`
vale 0. Confira com `-zxheroi anahi -zxcabelo -zxcostas -zxparte agachar,golpes`: nenhuma mancha clara cercada de cabelo.
Resta um caso conhecido, fora dessa faixa: no golpe pesado, com o tronco torcido sob a cabeça, a camisa do ombro fura o cabelo da nuca (acima de 1,34 m) por cerca
de meio segundo. É uma mancha clara de uns 3 cm, vista por trás, do lado direito dela (quadros 47 a 76 do ato `golpe-pesado`, a 60 por segundo; com o Couro de
vaqueiro não aparece). Subir a faixa para 1,50 e 1,38 m (`LiftFrom`, `LiftWhole`) a deixa com um terço do tamanho em seis quadros (51 a 56) e tira o resto, e nas
folhas de golpe a diferença não se vê; falta conferir os outros atos de frente e de lado antes de adotar, porque é essa faixa que deixa cabeça, pescoço e ombros
como estavam. Em 26/12/2026 o dono viu a mancha (`Builds/referencias/anahi/anahi-mancha-golpe-pesado.jpg`) e preferiu deixá-la como está.

**O cabelo comprido cai atrás dos braços.** Ao lado do tronco (a partir de 13 cm do eixo dele, e por inteiro 6 cm adiante) uma mecha das costas fica 7,5 cm
atrás desse eixo (`BehindArm`, `WallFrom`, `WallOver` em `HairChains.cs`). Sem isso, quando ela girava no calcanhar, as mechas de fora passavam por cima do
ombro e desciam por fora do braço, que aparecia no meio do cabelo como um buraco com uma tira atravessada. A parede começa a 13 cm e não antes: a 9 cm ela
empurrava o cabelo parado, que já passa ali. Uma mecha presa entre o braço e o tronco sai para trás e deita sobre o braço, em vez de sair por baixo da manga.
Essa regra só age enquanto o braço balança (`SwingFrom`, `SwingOver`): com ela parada, o braço que respira empurrava a mecha a cada quadro.
**As mechas da frente contornam o antebraço** (`HairSim.Drape`, `ArmSlip`). Na corrida com Shift o antebraço cruza o peito e a ponta da mecha ficava dentro dele: não tinha
curso para sair no mesmo passo, caía sobre a junta de cima ou ia e voltava na dobra do cotovelo. Agora a ponta desce pela frente do braço no comprimento do fio, e perto do
cotovelo sai por baixo, longe do braço de cima. Correndo, o pior caso foi de 28 mm em 4 quadros para 16 mm em 1; o log de `-zxcabelo` diz a mecha, o quadro e o braço quando passa de 15 mm.

**Guardar duas espadas em pé:** a mão esquerda passa uns 6 mm mais longe do quadril dela (`HipRoom`, em `SecondBlade.Hand.cs`, vezes `Fuller`; no Kaya não muda nada).
`HairChainTests.HangsStillFromAnahiWhoStandsStill` a deixa parada por 20 s e reprova se algum ponto do cabelo tremer mais de 0,5 mm (no Kaya, com o
cabelo de ensaio, 0,40 mm). Quem mexer nas regras do cabelo ou nas esferas da camisa roda esse teste.
O cabelo comprido traz a própria rigidez do `a53_solta.py` e abre menos que o curto em cada lugar (franja, lado, frente, costas); os números ficam em
`HairSim.Add`.
A malha é fechada, com a inércia nos ossos e a cor nos vértices: vermelho = fio fino, verde = quanta luz chega, azul = crista da mecha.
A textura `anahi_cabelo_cor.png` traz só as pinceladas; quem tinge é o shader, e o brilho violeta só acendia nos fios claros (`_HairSheen`, `_HairSheenAt`), apagado desde o rabo de cavalo.
Ela dá a volta na cabeça e desce em metros, então se repete nos dois sentidos: `KayaTextureImport` a importa em modo Repeat (em Clamp, metade do cabelo fica sem fios).
Um casaco afasta o cabelo: o campo `casaco` da peça (5 mm no gibão, medidos) diz quanto. O escudo é o mesmo do Kaya em um corpo mais baixo, e por isso
fica 5,5 cm mais baixo nas costas dela (`medidas.escudo` em `anahi_rig.json`): na altura dele, a borda cortava o cabelo na nuca.
**O escudo fica por cima do cabelo** (pedido do dono, 29/12/2026): o cabelo cai junto às costas, e o escudo o cobre. Ele não sobe nem se molda às tábuas. `HairSim.SetShield` usa só o
lado de dentro do disco (`ShieldInside`), que segura as mechas entre ele e as costas; ao guardar, o disco vai valendo conforme o escudo chega e se deita (`ShieldNear`, `ShieldHangs`,
`ShieldAslant`, `ShieldFlat`). A presilha da correia (`ShieldHarness.Catch`) fica nela com 45% da altura (`ClaspLow`), e um domo segura o cabelo por cima.
Confira com `-zxheroi anahi -zxcrouch -zxtri -zxgolpes espada`, agachada e com `-zxempe`, quadros 050 a 070 e 290 a 306: nenhuma mecha pode furar as tábuas.

**O vento, a queda e as têmporas.** As rajadas não são sorteadas por mecha: atravessam a cabeça no rumo do ar, um pouco de viés, e descem por cada mecha,
e as pontas pegam mais vento do que a raiz, que fica ao abrigo da cabeça e das costas (`SlowGust`, `QuickGust`, `EndWind`, `LateAlong`, `LateAcross` em
`HairChains.cs`). Com um tempo próprio para cada mecha, a queda das costas, cujas mechas se seguram umas às outras, tirava a média de todas e se inclinava
inteira, como uma tábua. Na descida de um pulo, que nela cai a 22 m/s², o cabelo perdia quase todo o peso e boiava na altura da cabeça, feito dois coques
vistos de frente: a raiz que cai tira do peso dele no máximo 4,7 m/s² (`FallSpared`). As mechas da têmpora não passam de 1 cm à frente de onde foram
modeladas (`SideAhead`): de cabeça baixa num golpe pendiam 36 mm à frente, e de três quartos as pontas riscavam a bochecha.

## Como foi feita

1. **Conceito e modelos no Meshy** (173 créditos): `Art/Anahi/conceito/A.png` é o desenho aprovado; `Art/Anahi/meshy` tem o corpo, o rosto e a figura vestida.
2. **Corpo no Blender:** a malha final do Kaya (topologia, UV, pesos, zonas, meias-juntas, corretivas) foi levada até a forma do corpo do Meshy.
   Por isso as máscaras de pele escondida, os conjuntos de roupa e os clipes valem para os dois sem adaptação.
3. **O campo** (`an_campo.py`): a mesma passagem Kaya → Anahí serve para qualquer coisa vestida. A roupa básica, o couro, as luvas e as botas passaram por ele.
4. **Cabeça, olhos, boca e formas novas**, a partir do busto do Meshy, com anéis próprios em volta dos olhos e da boca, dentes, língua, cílios e sobrancelhas.
5. **Cabelo** separado da figura vestida do Meshy, limpo, fechado e com mechas próprias à frente.
6. **Refino de 25 e 26/12/2026.** O dono pediu corpo mais feminino, olhos mais vibrantes, boca mais feminina e cabelo mais solto e leve, no padrão dos jogos de
   anime em 3D. Das quatro imagens que mandou (`Builds/referencias/anahi`), a `ref-4` é a que mais se aproxima dela; servem de guia de técnica e proporção, e a
   personagem continua original. O corpo ganhou a etapa `a12_forma` (ombros de 44,7 para 41,5 cm, cintura de 21,9 para 21,1, quadril de 31,9 para 33,7, busto
   11 mm mais cheio, braços e pernas mais finos); o rosto, olhos maiores e mais vivos e boca menor; o cabelo, a forma descrita acima. O traço de cima dos
   olhos é grosso e escuro como na `ref-4` (até 6 mm no terço de fora, fino no canto de dentro, onde a fita aponta para a frente e, comprida, viraria uma
   barra escura de três quartos), com o vinco da pálpebra logo acima; os números ficam em `faixa_borda`, no `a31_formas.py`. O brilho do olho é desenhado
   na íris e vai com o olhar: fixo diante da câmera, ficava no meio do olho enquanto a íris ia para o canto. Com a franja rente aos olhos, o rosto se
   confere também do alto, da altura da câmera do jogo (ver "A franja não tapa os olhos").

Refazer: `bash Tools/Anahi/refaz.sh [corpo|cabeca|tinta|cabelo|couro|ossos|exporta]` (sem nada, tudo; com a etapa, dali em diante).
`ANAHI_JOGO=<pasta>` exporta para outro lugar. Ele lê os arquivos do Kaya guardados em `Builds/anahi/seguranca-kaya`, não os de `Builds/kaya`.

| Script | O que faz |
|---|---|
| `a10_corpo`, `a12_forma`, `a20_veste`, `a25_corte` | O corpo e o esqueleto no tamanho dela; as formas femininas (ombros, cintura, quadril, busto, membros); as roupas básicas; o corte do pescoço |
| `a30_cabeca`, `a31_formas` | A cabeça, os olhos, a boca e as formas do rosto |
| `a34_uv`, `a35_pinta` | O UV do rosto e todas as texturas (Python comum) |
| `a40_monta` | Junta tudo no esqueleto dela |
| `a53_rabo`, `a53_rabo_reduz`, `an_chapeu` | O rabo de cavalo em uso, a redução do modelo do dono (só se ele mudar) e o cabelo sob os chapéus |
| `a62_solto` | Junta o cabelo solto, as versões dele para cada chapéu e jaqueta e as cadeias em `anahi_solto.fbx` e `.json` |
| `a53_solta` | O cabelo solto, a partir de `Art/Meshy/anahi_cabelo`: encaixe, mechas, forro, cor nos vértices, cadeias, pesos e colisores |
| `a49_bruto`, `a50_separa`, `a52_fecha`, `a53_mechas` | O cabelo anterior: fora da receita, guardados para poder voltar |
| `a55_panos`, `a55_extrai.cs`, `panos.json` | As esferas sob a camisa: a escolha (Python comum), como tirar as poses do jogo, e o resultado, que o `a60` exporta. Refazer se a camisa mudar (`python Tools/Anahi/a55_panos.py grava`, depois `refaz.sh exporta`) |
| `a70_couro` | O couro de vaqueiro, as luvas e as botas |
| `a58_ossos`, `ossos.json`, `an_ossos` | Os ossos de músculo e do rosto: o cálculo (15 s), o resultado, e quem os põe em cada exportação |
| `a60_exporta` | `anahi.fbx`, os dois `.json` e as texturas |
| `ve.sh`, `rosto.sh` | Folhas de conferência |

**Não rode os scripts de `Tools/Kaya` para ela:** eles gravam em `Builds/kaya` e por cima dos arquivos do Kaya.

**A roupa tem abas viradas para dentro** na barra da camisa e na boca das mangas. Quem tira uma mecha de dentro da roupa pelo ponto mais próximo (`afasta`, em
`a53_mechas.py`) confirma antes com um raio pelo dorso da mecha: um ponto solto no ar atrás de uma aba era dado como dentro e puxado até ela, e a mecha do ombro
ia parar ao lado da cintura. Mudou só o `a53`? Rode ele sozinho e depois `refaz.sh couro` (o chapéu usa uma cópia do cabelo).

**O corte da roupa não pode amassar as camadas.** O `a20_veste.py` aperta a camisa na cintura e nas mangas e a calça na perna tratando cada vértice pela
distância dele à pele; a aba de dentro e o pano de fora paravam na mesma distância, e a borda da aba aparecia por fora em tracinhos escuros logo acima da barra
(o traço do contorno desenha o avesso dela). Por isso, depois do corte, quem fica por baixo de outra camada da mesma peça volta à fundura que tem no molde do
Kaya (até 3 mm), e a aba da barra, dos punhos e da perna fica pelo menos 0,5 mm para dentro. O pano de fora não muda. Quem mexer no corte olha a linha
`por baixo de outra camada` do log do `a20` e a barra por trás, de perto (`-zxcabelo -zxcostas`): com o cabelo leve, as costas da camisa aparecem.

**A barra da camisa acompanha o cós.** No molde a barra leva de 11% a 28% do osso `Spine` e o cós da calça é todo do `Hips`. Com a camisa justa na cintura,
quando o tronco se inclina na corrida a barra escorregava sobre o cós, e ele aparecia em tracinhos vermelhos por cima do pano. Por isso, onde a camisa cobre a
calça, os pesos dela são os do ponto mais próximo da calça, e voltam aos do molde 4 cm acima do cós (`barra_no_cos`, no fim do `a20`; a forma em repouso não
muda). Confira na corrida de costas (`cabelo-correr-costas`).

**Um conjunto de roupa novo** é feito primeiro no Kaya; depois entra em `a70_couro.py`. Sem o arquivo dela, a heroína veste a roupa básica, sem erro.

## Traje da Corticeira

O primeiro conjunto feito para ela e não a partir do Kaya, e o primeiro escondido no mapa (`Docs/Regiao-Vale-Inicial.md`, "Traje escondido").
O desenho aprovado é `Art/Anahi/corticeira/proposta-2.png`: diadema, corpete, saia de pétalas sobre a malha, luvas longas e botas acima do joelho.
Para testar, ele também vem pelo console (F8): `item corticeira`. O Kaya tem a versão dele (`Docs/Personagem-Kaya.md`).

Refazer: `bash Tools/Anahi/corticeira/refaz.sh [pasta de fotos] [vistas]` (cerca de 50 s). Precisa de `Builds/anahi/a53.blend`, que sai do `refaz.sh` da Anahí.

| Etapa | O que faz |
|---|---|
| `cor_modelo` | As cinco peças, com pesos, máscaras da pele e os ossos da saia (dez colunas de cinco, `Saia00_0` a `Saia09_4`) |
| `cor_pinta` | As texturas |
| `cor_exporta` | FBX, JSON, texturas e a correia do escudo assentada no corpete |

- **A pele muda com o corpete.** O campo `pele` da peça, no JSON, diz que textura de corpo usar enquanto ela está vestida. Sem o corpete volta a pele com o top.
- **As camadas da saia seguem uma só superfície do quadril** (`sup`, em `cor_modelo`), cada uma a uma altura; com superfícies separadas o forro furava as pétalas de trás.
- **A ombreira se afasta da pele medida a partir da junta** (`sobre_ombro`), senão o ombro a furava com o braço abaixado.
- Os ossos da saia não estão no esqueleto dela: `KayaRig` os cria ao vestir.
- Com `-zxroupa corticeira`, o log termina com uma linha `[saia]`: custo por quadro, quanto uma pétala entrou na perna e recomeços.

## Porte

O dono definiu em 27/12/2026: Anahí se porta "mais feminina, sensual, delicada". Ela tem um andar só dela, o "Catwalk Walk Forward" do Mixamo que o dono escolheu (`anahi_andar`); o resto vem dos mesmos clipes do Kaya, com uma camada de poucos graus por cima, só com as mãos vazias, em pé e sem luta
(`CharacterAnimator.Bearing.cs`, números em `HeroBearing.cs`). Parada: o peso numa perna, o quadril sobre ela, o outro joelho solto, os pés próximos, a cabeça um pouco inclinada; de vez em quando parte do peso volta para a outra perna. Conferir com `-zxjeito`.

**O andar dela** vale com as mãos livres e sem luta, a 1,3 m/s (o do Kaya é 1,6: o catwalk foi gravado a perto de 1,0 e mais depressa vira passo miúdo). Com arma na mão, mirando ou defendendo ela usa o andar comum, a 1,6 m/s; sem vigor, mantém o andar próprio. Com o escudo nas costas os braços vão menos para trás (`HeroPresenter.KeepArmsAhead`): sem isso os cotovelos contornavam a borda dele e se abriam como asas a cada passo. As passadas estão explicadas em `Docs/Personagem-Kaya.md`, "Andar e correr".

**Arrancar, parar e virar** (pedido do dono, 29/12/2026: "andar no estilo Mulher-Gato, bem feminino, muito parecido com o atual"). São treze movimentos feitos por nós a partir do andar e da parada dela, sem nada de outro jogo:

- **Arrancar** em nove rumos, de 45 em 45 graus. Para a direita ela abre com o pé direito; para a esquerda, com o esquerdo. O olhar e os ombros chegam antes do quadril, e o pé de apoio gira na ponta.
- **Parar** com o pé que estiver no ar na hora em que o direcional é solto: ele pousa, o outro fecha ao lado, e a pose já é a da parada.
- **Dar meia-volta andando** (acima de 125 graus): planta o pé à frente e gira na ponta dos dois. Até ali, ela faz a curva sem sair do andar.

Só valem com as mãos livres e no ritmo de andar. Trotar, correr, pular, esquivar, agachar, sacar ou mirar os interrompe na hora. No jogo ela sai do lugar mais depressa que no vídeo de teste, para o comando não parecer atrasado.
Refazer: `bash Tools/Anahi/passos/refaz.sh` (uns 15 s). Regras em `Docs/Padroes/movimento-e-animacao.md`, "Passos próprios". Testes em `OwnStepsTests`; captura, `-zxheroi anahi -zxmarchas -zxparte passos`.

**Calcanhar: erguido só com salto** (pedido do dono, 28/12/2026). O catwalk foi gravado de salto: o pé de apoio ficava uns 31 graus além da sola reta, e com botina ela andava na ponta dos pés.
`DirectClip.FlatSoles` mede isso ao carregar e devolve o tornozelo à sola reta; o passo, o quadril e os dedos ficam como gravados. Quem ergue o calcanhar é só o calçado: pelo campo `salto` da peça (graus, `HeelLift`; as
botas da Arara-azul) ou pela própria malha (as sandálias do Jacarandá, cujo pé já vem dobrado). Calçado novo com salto precisa de um dos dois. Teste: `BlueMacawOutfitTests.SheWalksOnFlatSolesUnlessTheShoeHasAHeel`.

## Parada

O dono escolheu em 28/12/2026 o "Catwalk Idle Twist R" do Mixamo para quando ela está parada (`anahi_parada`, 5,1 s; o original já fecha o ciclo e não sai do lugar). Só dela: o Kaya fica como estava.
Entra com as mãos vazias, em pé e sem ninguém para enfrentar (`HeroPresenter.Stands`). Com espada, escudo, arco, cajado ou arma de duas mãos **na mão**, mirando, defendendo, agachada, conversando ou sentada vale a pose de antes: ali a mão ou o olhar tem outro dono. Arma guardada não a impede. Só entra depois que o arco some da mão.
A figura do inventário usa a mesma pose (dono, 29/12/2026: "pode usar o idle do mundo no inventario sim"), sempre a partir do primeiro quadro (`DirectLayer.Pose`), com o pé do calçado vestido. Como a pose olha para o lado dela, o estúdio fotografa desse lado (`HeroBearing.Looks`): o rosto encara o jogador e a arma na cintura cabe no quadro.
Ao sair virando o corpo, quem apoia é o pé de dentro da curva e o outro dá a volta (`DirectLayer.RightLeads`).
Refazer: `bash Tools/Anahi/parada/refaz.sh [original.fbx] [pasta de saída]` (10 s; o original fica em Downloads, não no projeto).

**O pé segue o calçado** (`Characters/SoleFit.cs`, ligado por `HeroBearing.FitsSoles`). A sola do que ela veste é lida da própria malha, calcanhar e frente em separado, e as duas encostam no chão: descalça ou de sola reta, o pé inteiro; de salto, a frente e o salto. A altura do salto é do calçado (campo `salto`, ou a malha) e calçado novo não precisa de número no código. Trocar no inventário muda o pé na hora.
O pé que deixa o chão passa a 1,4 cm dele (`Brush`). Conferir: `-zxheroi anahi -zxcalcado`; testes em `HerStanceTests`.

## Conferir no executável

`-zxheroi anahi` vale em qualquer captura do `AGENTS.md` e troca o herói só naquela execução.

| Captura | O que mostra |
|---|---|
| `-zxheroi anahi -zxrosto` | Rosto de perto, cada forma, expressões, olhar e atuação. `-zxparte retrato,formas,expressoes,olhar,atuacao` |
| `-zxheroi anahi -zxcabelo` | O cabelo em cada situação, com o balanço, quanto entrou no corpo e na roupa e o custo no log. Com `-zxperto`, também `<nome>-<situação>-perto.jpg` com peito e cabeça de três lados. A cada três quadros o teste mede a folga entre os vértices móveis da franja e das mechas laterais e a pele do rosto na pose real. Registra a menor folga por situação e falha se a penetração superar 0,1 mm. Com `-zxcostas`, `<nome>-<situação>-costas.jpg` mostra das escápulas ao quadril por trás e pelos dois lados de trás. |
| `-zxheroi anahi -zxkaya` | Corpo, roupa, costuras, mãos, pés, couro, luvas e botas, como no Kaya |
| `-zxmenu` | A página de escolha com os dois (`<nome>-escolha-kaya`, `-escolha-anahi`, `-escolha-voltar`) |
| `-zxheroi anahi -zxponto Tools/Anahi/olhos_de_cima.txt` | O rosto de frente com a câmera de 0 a 40 graus acima dos olhos (`<nome>-p00` a `-p40`), no enquadramento do jogo (`-jogo-perto`, `-jogo-longe`), em volta da cabeça a 25 graus (`-a30` a `-a180`, `-b50`, `-b70`), de lado (`-r70`, `-r90`, `-h60`, `-h80`), à noite (`-n20`, `-n30`) e no fim da tarde (`-t20`, `-t30`): os olhos sob a barra da franja |
| `-zxheroi anahi -zxcrouch -zxtri -zxgolpes espada` | Agachada, ela saca a espada e o escudo, golpeia e guarda, de três lados (`<nome>-000` a `-319`). Com `-zxempe`, em pé. O cabelo ao sacar (050 a 070) e ao guardar o escudo (290 a 305) |

## Umbigo

Cavidade de 13 × 19 mm e 6 mm de fundo, por `Tools/umbigo.py`, como no Kaya: malha no `a60_exporta.py`, pintura no `a35_pinta.py`. Ali o mapa da textura é endireitado, porque o do Kaya chega amassado à barriga dela. Ver em `-zxheroi anahi -zxkaya -zxparte roupa`.

## Traje do Jacarandá

Bruxa em azul e roxo, pedida em 28/12/2026. Desenho aprovado: `Art/Anahi/jacaranda/proposta-1.png`: chapéu, corpete com mangas caídas, saia curta com fenda
na lateral da coxa esquerda sobre um calção justo, meias pretas estreladas do pé ao meio da coxa, com babado roxo na barra (o desenho aprovado as mostra marrons; o dono trocou no mesmo dia), luvas longas e, no lugar das botas do desenho, sandálias simples de salto alto (a peça continua com o id `jacaranda_botas`; o pé da meia vem com a sandália). O chapéu é alto e pontudo, com a ponta caída, e a aba larga desce sobre a testa. O Kaya tem a versão dele,
de mago (`Docs/Personagem-Kaya.md`). Não se compra nem cai de inimigo: por enquanto só vem pelo console (F8), `item jacaranda`.

**Poder do traje inteiro** (as cinco peças, só nela; pedido do dono em 28/12/2026):

- **Correr como onda**: com o botão de correr seguro, o corpo vira água, some numa crista e corre em forma de onda, também por cima de rios e lagos. Nadando, o mesmo botão a
  põe de pé sobre a água. Custa 6 de mana para começar e 4 por segundo, no lugar do vigor, e é 20% mais rápido que a corrida (escolhas nossas).
- **Parar**: soltar o botão (ou parar de andar) faz o corpo se erguer do chão como água e voltar a ser ela, enquanto lanças de água saem para todos os lados e atingem quem
  estiver a até 3 m: de 10 a 20 de dano, conforme quanto correu (até 2 s), e empurrão. Cada inimigo ao alcance puxa a lança mais próxima. Se a mana acabar, o corpo volta sem o ataque.
- **Fôlego**: debaixo d'água, um fôlego dura 10 vezes mais (400 s em vez de 40).
- **A água**: refrata o que está atrás dela (`GrabPass`, uma vez por quadro e só com a onda na tela), espelha o céu e brilha no sol; o relevo vem de ruído liso (`Bumped`), nunca da
  derivada da textura, que cintila como areia. A crista sobe e se derrama sem parar e solta respingos. O **rastro** dura 4,5 s: no lago, esteira que abre e se desfaz em renda; em terra, chão molhado que seca em poças.
- **Salto alto**: `Characters/HeelLift.cs` sobe a pose pronta pela diferença entre a sola vestida e a sandália em que o corpo foi medido (o apoio dos pés a cancelava, e o salto entrava 3 cm no chão).
- Números em `Domain/WaveRun.cs`; corrida em `Player/PlayerMotor.Wave.cs`; desenho em `Player/WaveRunner.cs` (crista, lençóis, lanças, som), `Player/WaterBody.cs` (o corpo que
  vira água) e nos shaders `WaveRun` e `WaterBody`. Conferir: `-zxheroi anahi -zxonda`.

Refazer: `bash Tools/Anahi/jacaranda/refaz.sh [pasta de fotos] [vistas]` (cerca de 45 s). As ferramentas são as de `Tools/Anahi/corticeira`: quem mudar aquelas refaz os dois. `Tools/Kaya/jacaranda` lê trechos de `jac_modelo.py` e `jac_pinta.py`: refaça o dele também.

- **Saia**: ossos próprios, `Pregas<coluna>_<nó>`, doze colunas de uma beirada da fenda à outra. `PetalSkirt` reconhece os dois tipos pelo nome e cada traje tem a sua saia.
- **Salto**: o pé dela continua como está; a bota desce uns 5 cm abaixo dele e o jogo ergue o corpo pelo campo `sola` de `anahi_jacaranda.json`.
- **Chapéu**: rígido na cabeça.
- Conferir: `-zxheroi anahi -zxroupa jacaranda` com qualquer captura; teste em `JacarandaOutfitTests`.

## Traje da Arara-azul e o cajado

Pedidos em 28/12/2026, com modelos que o dono fez no Meshy (guardados em `Art/Anahi/arara`: `macacao`, `jaqueta`, `botas`, `luvas`, `cajado`). O nome vem da arara-azul (azul e dourado). Só ela tem modelo; no Kaya aparece a roupa comum.
Não se compra nem cai de inimigo: console (F8), `item arara` e `item cajado`. Não há peça de cabeça.

- **Macacão**: ocupa a **blusa e a calça** (pedido do dono, 28/12/2026): entra no espaço do peitoral e fecha o da calça. Não se usa com outra blusa, com outra calça nem com a jaqueta. A regra é a marca `jumpsuit` do conjunto em `Domain/Armor.cs`, que um macacão novo só precisa repetir.
  O modelo continua no lugar `pernas` de `anahi_araraazul.json` (campo `inteiro`): `KayaRig.Match` o põe lá.
- **Jaqueta**: lugar do peitoral, com qualquer calça; por escolha do dono, **jaqueta ou macacão**, nunca os dois. A manga larga passa por cima da luva. O volume dela para o cabelo (`casaco`) é 25 mm: a partir de 35 mm as mechas das costas tremem com ela parada (`-zxcabelo -zxparte parada`). As abas balançam em ossos próprios (`Capa00_0`…), por fora das faixas do macacão (`Abas00_0`…): os dois são saias do `PetalSkirt`. O arquivo lista todos os ossos em todas as malhas, então o campo `saia` diz qual é a de cada peça. O punho do modelo vinha grudado na aba e deixava uma folha solta sobre ela, que o jogo desenhava preta: `ara_jaqueta.py` a remove.
- **Pano da jaqueta** (pedido do dono, 28/12/2026): 19 colunas de 7 juntas (`ara_exporta.py`; eram 10 de 5). A simulação está em `PetalSkirt.Coat.cs`.
  Empurram o pano para fora: a **calça vestida**, medida na malha dela (calça nova funciona sozinha; sem calça, mede o corpo sem os braços), a **saia em movimento** por baixo, que ela também achata, e a **mão**. Empurrão não vira velocidade (`CoatDull`): sem isso o pano tremia.
  Onde não cabe pano entre a mão e o quadril, `BodyClearance` abre o braço, só no chão e com os braços livres (sem golpe, mira nem coleta; ver `Docs/Personagem-Kaya.md`, "Mãos fora do corpo e da roupa"). Na cintura ela é desenhada até 2 cm mais perto do olho (`_Lift`).
  Custava de 0,7 a 1,4 ms por quadro em 28/12/2026; antes, 0,3. Conferir: `-zxheroi anahi -zxjaqueta`. Teste: `BlueMacawOutfitTests.TheCoatLiesOverEveryPairOfTrousersAndUnderHerHands`.
- **A cava do macacão acompanha o braço** (pedido do dono, 28/12/2026). A aba do ombro pesava só no tronco: com o braço à frente ficava para trás e a pele rasgava a borda azul. Agora ela leva o peso da pele que está por baixo, braço incluído (`CAVA`), contando só a pele que olha para o mesmo lado que o pano, para o lado de dentro do braço não puxar o tronco.
  Atrás da axila a borda está enterrada até 22 mm na pele: ali a pele é escondida (`dobra`, `DOBRA`), senão passava por cima da costura das costas, e a borda do que se esconde é alisada (`apara`), senão ficavam dentes de pele. Prova sem gerar o jogo: `bash Tools/Anahi/arara/cava.sh [pasta do fbx] [folha.png]` (10 s): doze posições do braço esquerdo (`LADO=Right`, o direito), de três lados; `buraco` é onde não há pele nem pano
  (1.309 e 1.405 antes, 76 e 91 agora) e `estica`, quanto a trama cresce. A linha `fura` conta também a pele do braço que só passa na frente da borda: julgue pela foto.
- **A manga da jaqueta é fechada na axila** (pedido do dono, 28/12/2026). O modelo veio com manga e tronco fundidos; separá-los deixava quatro rasgos, e com a espada erguida a pele do braço aparecia por eles. `ara_costura.py` acha
  cada rasgo e o fecha com dois panos, um da manga e um do tronco, no tom liso do tecido em volta. O pano novo é a média do peso dos vizinhos (`costurado`) e não entra no alisamento: com ele dentro, a manga puxava a capa.
  O forro da lateral ganhou uma face de tecido do lado de fora (`avesso`): com o braço à frente o tecido afunda e o que se via era o traço preto do forro, como um buraco. Prova: `PECA=jaqueta bash Tools/Anahi/arara/cava.sh` (a prova desenha
  também o traço do jogo); na jaqueta julgue pela foto, os números de `fura` e `buraco` não dizem o defeito. Fica um rasgo escuro de uns 2 cm nas costas, sob a pelagem, com o braço todo à frente: já existia.
- **Cabelo com a jaqueta** (pedidos do dono, 28/12/2026; só com o cabelo solto, o rabo de cavalo cai por fora): no lugar do cabelo solto entra `araraazul_cabelo` (`cabelo_guardado` em `ara_exporta.py`). Só o cabelo **de trás** entra na gola: afunila do queixo para dentro e acaba no meio do pelo, preso à gola e não às cadeias.
  As **mechas compridas da frente** (cadeias `Frente` e `Fio`, tiras inteiras da malha) ficam soltas e balançam por cima da jaqueta, para não perder o visual de cabelo comprido; a franja também. Com o chapéu de vaqueiro há uma versão própria, com a mesma regra (`com: "a+b"` pede as duas peças; vence quem pede mais).
  `-zxcabelo` com a jaqueta: vale o número "na frente"; o "no resto" mede as cadeias de trás, que ali não são desenhadas. Teste: `BlueMacawOutfitTests.HerHorseTailFallsOutsideTheCoatAndComesOutUnderAHat` (hoje, com o rabo de cavalo).
- **Botas de salto alto**: o pé do esqueleto dobra 37 graus no tornozelo e os dedos voltam a ficar deitados (campo `salto`, em graus; quem dobra é o `HeelLift`, por último, em qualquer pose). A malha do arquivo é a do pé desdobrado.
- **Correia do escudo**: duas versões, sobre o macacão e sobre a jaqueta; vale a da peça vestida.
- **Cajado** (`cajado_arara`, `WeaponClass.Staff`): a primeira arma mágica. Não golpeia, não é arremessado e não gasta: os botões de ataque o trazem à mão e fazem o gesto de lançar magia (abaixo), sem dano, efeito nem mana: os poderes vão sair dele quando o dono os definir. Descansa nas costas; na mão, apoia no chão a cada passo e, no trote e na corrida, vai inclinado e balança com o braço (`HeroPresenter.Staff.cs`, `WalkingStaff.cs`; ver "Cajado na mão" em [Movimento e animação](Padroes/movimento-e-animacao.md)).
  A malha é `Resources/Models/Props/cajado_arara.bytes`, com a cor por ponto.
- **O golpe do cajado** (28/12/2026, vale para os dois heróis): o clipe `heroi_cajado_lanca` é nosso, feito de poses e tempos em `Tools/Cajado/caj_lanca.py`, sem captura nem clipe comprado: o dono viu um golpe parecido na loja do ActorCore e pediu que se usasse só a ideia.
  Dura 1,5 s: arma por cima do ombro direito com o joelho no alto (até 0,45 s), avança a perna, crava a ponta em 0,55 s com as duas mãos, sente o tranco, segura até 1,0 s e volta. Quem anda sai dele a partir de 1,0 s; pulo e esquiva o cortam na hora; apertar de novo depois de 0,6 s repete.
  Cada parte do corpo tem a própria lista de tempos no alto do arquivo (`BACIA`, `PEITO_G`, `PALMA`, `LINHA`…): é ali que se muda uma pose. A mão gira em torno da haste pelo caminho que menos torce o punho. Ao lado do FBX vai `_haste.json`: para onde a ponta olha e quanto a mão esquerda está na haste, quadro a quadro (`Characters/StaffLine.cs`; `Strike` é o instante em que um poder sairia). O gesto nasce e termina com os pés da guarda do jogo (`PE_D`, `PE_E`): se a guarda mudar, mudam eles, senão os pés correm no chão na troca.
  Prova sem gerar o jogo: `bash Tools/Cajado/ve.sh kaya|anahi [quadros]` (uns 30 s, folha em `Builds/cajado`); gravar no jogo: `bash Tools/Cajado/refaz.sh`. Medir: `ritmo.py` (pico de cada parte), `punhos.py` (esforço dos punhos) e `bracos.sh` (folga de cada braço à pele do corpo, em cm, nos dois heróis: negativo é braço dentro do corpo). Quadril e peito armam bem virados para a direita e, no golpe, só voltam até ficar quase de frente, com o quadril deslocado para o lado do braço dominante. Virar o peito para a esquerda fazia o braço esquerdo entrar 10 cm na barriga; com o cotovelo aberto, ele cruzava mais de 120 graus e amassava a manga e o ombro da Anahí (até uns 100 a camisa fica lisa). Juntar quadros da captura numa folha: `folha.py`. No executável: `-zxcajado mao -zxcrouch -zxtri -zxgolpes maos -zxempe`, com os dois heróis. O cajado ocupa as duas mãos: não se usa com escudo. Testes: `BlueMacawOutfitTests.TheStaffIsThrustAhead…` e `…FromARut…`. O clipe é gravado em chão plano; no jogo, `DirectLayer.Stand.cs` põe cada pé no chão que está sob a ponta dele e baixa a bacia com o mais baixo (vale para todo clipe com `PlacesFeet`; os golpes de espada não usam).

Refazer: `bash Tools/Anahi/arara/refaz.sh [pasta de fotos] [vistas]` (uns 4 min; `--so-exporta`, 40 s, quando só mudou peso ou porte). A ordem é `ara_reduz` (cada peça), `ara_ajusta` (macacão), `ara_jaqueta`, `ara_botas`, `ara_luvas`, `ara_pinta`, `ara_cajado`, `ara_exporta`.

Conferir: `-zxheroi anahi -zxroupa araraazul` com qualquer captura mostra o macacão, as luvas e as botas; com `-zxsem Legs`, a jaqueta sobre a calça comum. Os espaços: `-zxheroi anahi -zxequip` (`<nome>-macacao-1..4`); `-zxcajado` põe o cajado nas costas e `-zxcajado mao`, na mão. Teste em `BlueMacawOutfitTests`.
