# Kaya, o herói

O herói do jogo desde 22/12/2026, feito do zero. Nada do herói anterior (`heroi_meshy`, `heroi_anime`) foi reaproveitado
no corpo; do `heroi_anime` o jogo ainda pega emprestados a espada, o escudo e o arco. Personagem original: inspirado no
tom dos heróis de *Breath of the Wild* e *Tears of the Kingdom*, sem copiar rosto, roupa ou símbolos de ninguém.

**Aparência:** dezenove anos, 1,74 m, pele morena, cabelo castanho-escuro ondulado com franja caída para um lado, olhos
âmbar. Começa com o básico: camisa de linho cru, calça de algodão azul-acinzentada com a barra dobrada, alpercatas de
couro. Por baixo há um corpo inteiro, com calção verde-petróleo.

**Começa sem nenhum acessório e de mãos vazias.** Um galho e um escudo esperam na mochila (Tab). Nas capturas
e nos testes que precisam de armas, `PlayerCharacter.TakeUpArms()` põe nas mãos o que houver na mochila. Sem arma, o combo leve é soco de direita, soco de
esquerda e chute; o golpe pesado é o mesmo chute, com 2,1 vezes a força do soco. O chute só sai com os pés no chão e de pé; agachado,
vira soco. Trocar ou largar a arma no meio do golpe cancela o dano que ainda não saiu.

## Arquivos do jogo

Em `Zeldexile/Assets/Zeldexile/Resources/Models/Skinned`:

| Arquivo | O que é |
|---|---|
| `kaya.fbx` | Esqueleto de 191 ossos e as malhas `Kaya_Corpo` (220 mil triângulos), `Kaya_Cabelo` (72 mil), `Kaya_Camisa`, `Kaya_Calca`, `Kaya_Alpercatas` e `Kaya_Correia` |
| `kaya_repouso.json` | Repouso dos 65 ossos do núcleo, no formato dos clipes |
| `kaya_rig.json` | Torções, meias-juntas, encaixes, zonas do corpo, peças, formas corretivas, mechas e como a mão fecha |
| `kaya_vaqueiro.fbx`, `kaya_vaqueiro.json`, `kaya_vq_*_cor.png` | O conjunto Couro de vaqueiro: as malhas no mesmo esqueleto, o que cada peça cobre e as texturas |
| `kaya_extremos.fbx`, `kaya_extremos.json`, `kaya_ex_*_cor.png` | As luvas e as botas dos conjuntos, todas em um arquivo só |
| `kaya_*_cor.png` | Texturas de rosto, corpo, mãos e pés, roupas e cabelo, alpercatas e correia |

Código, em `Scripts/Runtime/Characters`: `KayaBody` monta o herói e põe as armas nos encaixes; `KayaRig` move os ossos
que o animador não conhece, acende as formas corretivas e veste ou tira peças; `KayaHair` balança as mechas;
`HeroExpression` move olhos, pálpebras e boca; `SprintRefinement` ergue o olhar e abre os braços na corrida; `LegClearance`
gira o antebraço para a arma passar por fora das pernas e, até 18 graus, do escudo; `HandClearance` leva a mão e o antebraço por
cima das coxas quando ele golpeia, saca ou guarda agachado; `ShieldHarness` prende o escudo das costas à correia, e `HeroPresenter` faz braços e
mãos passarem por fora do cabo da arma e da borda do escudo, e inclina o escudo em torno do punho (até 17 graus) quando o ombro ou
o braço o empurram. Esses ajustes entram no `LateUpdate` (`HoldArms`) e são desfeitos no `Update` seguinte (`FreeArms`), para não
se somarem quadro a quadro: quem mede braço, mão ou arma num teste precisa ler **depois** do `LateUpdate`, com uma sonda de
ordem alta (`HeroGripTests.Probe`), porque uma corrotina comum lê o braço já devolvido ao clipe.

## Esqueleto

- **Núcleo (65 ossos)**: os mesmos nomes do Mixamo, com quatro ossos por dedo da mão. Qualquer clipe do Mixamo serve.
- **Torções**: braço, antebraço, coxa e canela giram em níveis, para o pano e a pele não torcerem como papel de bala.
- **Meias-juntas (42)**: ombro, cotovelo, punho, quadril, joelho, tornozelo e cada junta dos dedos têm um osso que fica no
  meio da dobra e segura o volume.
- **Dedos dos pés** (dois ossos em cada um), **mandíbula, sobrancelhas e cantos da boca**.
- **Mechas (8)**: cada tufo do cabelo tem um osso com mola, que responde à corrida, ao salto e ao vento (até 12 graus).
- **Encaixes (27)**, onde se pendura equipamento: cabeça, rosto, orelhas (brincos), pescoço (colar), peito, ombros,
  costas (meio e as duas omoplatas), cintura (frente e trás), quadris, coxas, joelhos, tornozelos, antebraços, pulsos e
  mãos. O uso de cada um está escrito em `kaya_rig.json`.

Torções e meias-juntas são calculadas por `KayaRig` depois da animação (ordem 1200): nenhum clipe precisa trazê-las.

**Formas corretivas (21).** Só com os pesos, o pano se dobra dentro de si na axila e no quadril. A camisa tem seis formas por
braço (de lado, alto, à frente, cruzado, alto à frente, alto de lado) e a calça três por perna (coxa à frente, no peito, de
lado), mais três para o gancho, que só entram com as duas coxas dobradas. Cada uma é o pano assentado naquela pose
(`k52d_corretivos.py`); o jogo as mistura pela direção do braço ou da coxa, vista do tronco ou da bacia, e as partes, contando
as poses neutras, somam sempre 1: com mais que isso o pano estufa num degrau. Se alguma pose nova dobrar mal o pano,
acrescente uma forma em `kaya_corretivos.py` (nome em `FORMAS`, pose em `BRACOS`, ou em `poe` para as pernas) e rode
`bash Tools/Kaya/refaz.sh formas` e depois `bash Tools/Kaya/vq_refaz.sh` (o couro segue as mesmas formas, pelo nome). O peso de cada vizinho no assentamento muda com a peça: na calça é o valor médio (virilha e
bolsos dobram muito, e com a cotangente saíam em facetas); na camisa é a cotangente (com o valor médio apareciam riscos pretos
no peito). Na calça, nenhuma face pode ficar com menos de 45% da altura de repouso (`abre_lascas`): sem isso o gancho amassava em
riscos no agachamento. **O assentamento é caótico:** refazer as formas sorteia dobras novas, às vezes piores, com números quase
iguais. Guarde `Builds/kaya/k52_forma_*.npz` antes, compare pelas imagens e, para voltar a uma versão, copie os arquivos dela de
volta, rode a etapa `k52d_corretivos.py -- junta` e depois `refaz.sh recuo`.

As formas da calça foram assentadas com a coxa a 90 graus e, a meio caminho, faziam pontas entre o bolso e o cordão, no começo dos
golpes. `k52e_solta.py` (`kaya_solta.py`) alisa esse pano olhando o caminho inteiro da coxa, sem mexer na calça em repouso, e devolve
o laço do cordão, que é relevo no próprio pano, girado com ele. As formas do `k52d` ficam em `k52_presas.npz`: rodar de novo parte delas.
Quatro freios impedem que alisar estrague outra coisa: nenhuma face fica com menos de 60% da altura (`lasca`), nenhuma aresta estica mais
de 30% (`estica`) e cada ponto guarda parte do lugar que tem entre os vizinhos (`guarda`), para o bolso pintado não se deformar; uma coxa
só não move o meio da calça (`lado`); e o gancho agachado fica como o `k52d` o assentou (`gancho`).

As formas da camisa tinham o mesmo mal: cada uma foi assentada sozinha, na sua pose, e nos golpes, que misturam três ou quatro, o pano
se dobrava do avesso (riscos pretos nas costas e na axila, sombra serrilhada atrás do ombro). `kaya_camisa.py` refaz as seis formas de
cada braço de uma vez, olhando 122 poses do próprio jogo (`poses_camisa.npz`: golpes, corridas, poses extremas e as poses puras). Em
cada pose o pano é assentado por cima da pele, e as seis formas são as que, misturadas como o jogo as mistura, chegam mais perto de todas
as poses juntas. O que ainda afunda na pele depois disso é empurrado para fora e o ajuste,
refeito uma vez (`insiste`; com três o pano ganhava dentes no ombro erguido). A pele que mesmo assim saía pela dobra da axila com o braço
todo erguido entra na zona escondida (`k52c_axila.py`, `furo`). As normais seguem a
mesma ideia: as rugas pintadas no repouso se desfazem perto do ombro quando o braço se estica (`some`). A conta roda no Python do sistema,
que multiplica matrizes cem vezes mais depressa que o do Blender: `k52e_solta.py` entrega o pano e, na segunda parte (`-- camisa`), o
recebe de volta e assenta a correia por cima. Quem mudar o esqueleto ou os clipes precisa juntar as poses de novo: `junta_poses.py` diz como.

## Desenho da pele

A anatomia do tronco, dos braços e das pernas é pintada, não esculpida em relevo: `k51g_pinta_corpo.py` escurece de leve onde
a superfície afunda e passa um traço fino nas dobras que um desenhista marcaria. Para mudar um traço, edite `LINHAS` (pontos
em milímetros) e rode `python Tools/Kaya/k51g_pinta_corpo.py` e `python Tools/Kaya/k54_texturas.py`. A sombra da pele é
quente em todo o corpo (`_SkinFill` no `ToonOutlineTextured.shader`), para o pescoço não ficar roxo ao lado do rosto.

O contorno escuro é uma casca virada do avesso, e num vão mais estreito que ele (o oco do punho, a prega do polegar, a axila, a
orelha) ela se cortaria em quadradinhos pretos. O alfa da cor de cada vértice afina o contorno ali (`k53_exporta.py`,
`_OutlineMask`). Na frente dos bolsos e no gancho da calça, e na axila da camisa, a casca
recua até 18 mm a mais enquanto a coxa ou o braço está dobrado (`KayaRig.Fold`; vermelho da cor para a esquerda, verde para a
direita): assim não sai em pontinhos entre as dobras, e com o herói parado as linhas não mudam. Junto ao chão, uma casca 12 mm atrás fica
enterrada e a linha saía em farpas: o azul da cor diz onde ela fica, de 0 na borda de baixo da sola (um pouco à frente da parede) a 1, 12 mm
acima (atrás, como no resto). O pé e as botas começam em 0,42, nem à frente nem atrás, para os dedos e a sola não se riscarem. Nas botas a
parede e o chão da sola são peças separadas: na emenda os dois usam a mesma normal (`ex_exporta.py`), ou o contorno se abre entre eles. A base da parede da sola da
alpercata ainda leva um traço escuro pintado (`k51h_pinta_sola.py`). As normais das pálpebras e da boca também saem do `k53` alisadas, para a sombra não partir o rosto em barras.

**Sombra projetada.** Pele e roupa a um dedo de distância sombreiam uma à outra em luz rasante, e a sombra saía dentada. Ao
projetar sombra, cada superfície recua um pouco para dentro (`_ShadowPull`, 3 a 9 mm, em `KayaBody.MaterialOf`). Peça de roupa
nova usa o mesmo valor da camisa; armas e cenário ficam em 0.

## Roupa nova

`KayaRig.Wear(id, true|false)` veste ou tira uma peça de `kaya_rig.json`. Para criar uma:

1. Modele a peça sobre o corpo de `Builds/kaya/k51d.blend` (pose de costura, braços a 55 graus).
2. Inclua-a em `PECAS` e `COBRE` do `Tools/Kaya/k52_esqueleto.py`, que lhe passa os pesos da pele, e na lista de peças do
   `k53_exporta.py`, com `lugar` (`tronco`, `pernas`, `pes`...).
3. Rode `bash Tools/Kaya/refaz.sh ossos`. As zonas do corpo que a peça cobre de todo são medidas sozinhas e somem
   enquanto ela está vestida; toda peça de tronco esconde também a axila, e toda calça a virilha.
4. Onde a pele continua sob o pano, ela recua para dentro do corpo (até 4 cm). O recuo é medido em poses extremas pelo
   `k52b_recuo.py`, hoje para a camisa e a calça; uma peça nova com folga diferente precisa entrar lá.

5. Se a peça usar `kaya_traje_cor.png`, desenhe costuras e barras em faixas largas do atlas (mais de 50 pixels) e declare-as em
   `faixas`, no começo do `k53_exporta.py`: a etapa que conserta coordenadas mexe em faces com densidade fora do comum.

Uma tira de couro sobre o pano, como a correia do escudo, tem um peso só por seção e é refeita por cima da camisa em cada forma
corretiva (`kaya_correia.py`): com os pesos do pano ela dobrava em zigue-zague.

Peças rígidas (elmo, brinco, colar, ombreira, arma) não precisam de nada disso: são filhas de um encaixe
(`KayaRig.Socket("Encaixe_Cabeca")`).

## Conjuntos de armadura

O que se equipa na mochila ou na tela de equipamento aparece no corpo. `KayaRig.Match` recebe as cinco peças equipadas (cabeça,
tronco, pernas, mãos, pés), veste o modelo `<id do conjunto>_<peça>` e tira o que ele cobre; `HeroPresenter` chama isso a cada troca e ao
carregar uma jornada salva. Um conjunto ainda sem modelo continua com a roupa básica. Lugar vazio mostra o corpo (com o calção); sem botas, ele calça as
alpercatas.

**Couro de vaqueiro** (`vaqueiro`) é o único com chapéu, gibão e perneira por enquanto, tirado da roupa de couro dos vaqueiros do Nordeste, sem
copiar nenhuma peça real: chapéu de copa redonda e aba curta com correia no queixo e medalhão de estrela; gibão aberto,
fechado por cordão cruzado sobre o linho, com pala em ondas, mangas em duas partes, cotoveleiras e a estrela pespontada nas
costas, abaixo do medalhão da correia do escudo; perneira presa ao cinto por uma tira larga de cada lado, com joelheiras, vivo lateral e botões de osso. Couro curtido no angico, puxando para o
vermelho, pesponto claro, verde-azulado e latão como as armas do herói. As cores servem à leitura de longe: o couro é mais fundo do
que a pele dele, a perneira mais escura do que o gibão e a calça de algodão por baixo é tingida de índigo (`tinta` no `.json`). Com
o couro cor de mel e a calça clara, a vinte metros ele parecia de cueca.

Tudo é feito por código, sem Meshy, a partir da roupa básica já assentada (`k53.blend`): a peça nasce afastada do pano, herda dele
pesos e dobras e ganha espessura, forro e vivo. `bash Tools/Kaya/vq_refaz.sh [dobras|monta|pinta|exporta]` refaz o conjunto:

| Arquivo em `Tools/Kaya` | O que faz |
|---|---|
| `kaya_couro.py` | O que serve a qualquer peça: recorte do molde, espessura, forro, vivo, costura, cordão, botão, formas corretivas |
| `kaya_pano.py` | O assentamento do pano, que saiu do `k52d_corretivos.py` sem mudar |
| `vq_gibao.py`, `vq_perneira.py`, `vq_chapeu.py` | Cada peça (o chapéu também assenta o cabelo embaixo da copa) |
| `vq_pinta.py` | Texturas: grão, desgaste, pespontos, estrelas |
| `vq_exporta.py` | Mede a pele que cada peça esconde e grava o `.fbx` e o `.json` |

O que valeu a pena aprender, para o próximo conjunto:

- **O pano que aparece por baixo vem na malha da armadura** (`copia_de_pano`), e o pedaço dele que entra sob o couro é levado pelo
  couro (`prende_pano`). Com os pesos próprios, o linho furava a beirada a cada passo.
- **As dobras da calça foram feitas para a coxa a 90 graus** e, a meio caminho, viram pontas na virilha. Na perneira,
  `relaxa_dobras` refaz a faixa à vista e as normais dela olhando catorze poses ao mesmo tempo. A calça básica usa a mesma conta
  (`k52e_solta.py`).
- **A pele some ponto a ponto**, não só por zona inteira: o `.json` leva uma máscara de 4096 x 4096 bits no UV do corpo
  (`mascara`, comprimida), medida com raios de todos os lados. Punhos e barras deixam 3 cm de folga.
- **A cobertura vale só para a malha em que foi medida.** Quem refizer uma peça precisa rodar `vq_exporta.py -- cobre <peça>` antes
  de exportar; o `.json` da máscara guarda a assinatura da malha, e a exportação para se ela não bater. `vq_refaz.sh pinta` já faz isso.
- **A tira da perneira é uma ponte entre dois pontos rígidos**, o cinto e o rebite: uma curva lisa (`ponte`) que só se desvia do
  algodão, com as dobras refeitas por mínimos quadrados nas poses todas (`acerta_dobras`). Seguindo as dobras do pano ela
  estrangulava ao agachar, e duas tiras lado a lado se cruzavam sempre que a coxa subia; por isso é uma só, larga.
- **O couro não entra nas dobras do ombro.** O gibão nasce das dobras da camisa, e com o braço erguido a pele e o linho formam um
  vinco fundo na cava. `estica` acha onde a malha amassou em cada pose e refaz só aquele trecho como uma chapa lisa (`placa`),
  sem entrar no corpo. A costura da cava, que passa por ali, fica inteira.
- **A manga justa também amassa a capa do ombro.** `estica` roda duas vezes: antes e depois de a manga empurrar o couro. Na axila,
  a malha tem triângulos de 1 mm ao lado de outros de 8 mm; juntá-los com `solda_curtas` acima de 1 mm piora (pregas novas até em repouso).
  O risco preto que sobrava com os braços a 170° era o contorno fechando na prega: a máscara dele em `vq_exporta.py` vai até
  15 cm do ombro, ao longo do braço.
- **Colado na pele, o contorno do jogo some** (a casca escura fica 12 mm atrás da peça, dentro da perna ou do braço). O viés de
  toda beirada traz um traço escuro pintado por baixo, e o cinto e a tira também.
- As normais do couro são alisadas (`Parte.luz`), para a sombra do desenho não seguir cada face da malha.
- `VQ_SAIDA` e `VQ_CORES` apontam a exportação e a pintura para outra pasta, para não gravar em `Assets` com o Unity trabalhando.
- O `.json` tem o formato das peças do `kaya_rig.json` e mais alguns campos, explicados no começo do `vq_exporta.py`: a
  versão do cabelo que entra com o chapéu, a da correia que entra com o gibão, e a folga da alça do escudo.
- **Conjunto novo:** `kaya_<id>.fbx` e `kaya_<id>.json` na mesma pasta, com peças `<id>_chapeu`, `<id>_gibao` e `<id>_perneira`
  ou outros nomes nos lugares `cabeca`, `tronco` e `pernas`. O id é o de `ArmorCatalog`, e não se renomeia.

## Luvas e botas

Três conjuntos têm luvas e botas feitas aqui (do campo e de penas, só elas existem):

| Conjunto | Luvas | Botas |
|---|---|---|
| Couro de vaqueiro (`vaqueiro`) | Dedos à mostra, estrela pespontada no dorso, punho em ondas | Botina de elástico verde-azulado, com puxador e estrela no peito do pé |
| Traje do campo (`basico`) | Dedos inteiros, três nervuras no dorso, dois galões | Cano alto de amarrar, correia com fivela, galão na boca |
| Traje de penas (`frio`) | Couro claro, duas fileiras de penas no punho | Cano alto com duas correias e penas na boca |

Roupa sem modelo não entra no jogo. Os ícones da mochila e os itens no chão são
as mesmas malhas, arrumadas aos pares (campo `par` do `.json`).

`bash Tools/Kaya/ex_refaz.sh [monta|pinta|exporta]` refaz tudo (de 2 a 4 min). `EX_SAIDA` e `EX_CORES` gravam fora de `Assets`.

| Arquivo em `Tools/Kaya` | O que faz |
|---|---|
| `ex_comum.py` | O que luvas e botas dividem: tubo, correia, pena, espelho, coordenadas da textura, fotos |
| `ex_luvas.py` | A pele da mão afastada 2 mm, com os pesos dela, e o punho em volta da manga do gibão |
| `ex_botas.py` | O cabedal como uma superfície só, fundida da perna medida com a forma do pé; sola de 20 mm, vivos, cadarços, correias |
| `ex_pinta.py` | Texturas pelas medidas de cada peça, uma paleta por conjunto |
| `ex_exporta.py` | A pele que cada peça esconde, as botas curtas, os pares arrumados, o `.fbx` e o `.json` |
| `ex_foto.py` | Fotos no Blender, em repouso e nas poses do `kaya_poses.py` |

O que valeu a pena aprender:

- **O couro perto da vira anda com a sola.** Com os pesos da pele até embaixo, o calcanhar saía da sola na ponta do pé.
- **Debaixo da perneira a bota é outra** (`<id>_botas_curta`, `versao_de`/`com`): recolhida para dentro da barra, sem correias nem
  penas, e presa à perneira dali para cima, onde encosta nela. A bota inteira furava a barra pelo peito do pé. Com a curta some toda a
  pele do pé à perneira: um anel que sobrava no tornozelo deixava ver o oco do corpo no pulo.
- **Quem mexer no punho do gibão ou na barra da perneira precisa rodar o `ex_refaz.sh`**: a luva e a bota curta são medidas neles.
- O jogo aviva as cores: o verde do Traje do campo foi pintado bem mais cinza do que parece na tela.
- **Conjunto novo:** uma paleta em `ex_pinta.py`, o desenho em `ex_luvas.py` e `ex_botas.py` e o id em `CONJUNTOS` (`ex_comum.py`). O
  jogo acha as peças pelo começo do id, `<id>_luvas` e `<id>_botas`.

## Porte

O dono definiu em 27/12/2026: Kaya se porta "mais másculo, confiante, guerreiro". Fora o andar, que é de cada um, os dois usam os mesmos clipes; a diferença é uma camada de poucos graus por cima deles, só com as mãos vazias, em pé e sem luta
(`CharacterAnimator.Bearing.cs`, números em `HeroBearing.cs`). Parado: pés afastados, peito aberto, braços longe do corpo, mãos meio fechadas. Andando: os ombros acompanham o passo e o quadril quase não balança. Conferir com `-zxjeito`.

## Mãos fora do corpo e da roupa

Pedido do dono em 28/12/2026, vale para os dois heróis em pé: parados, andando, trotando, correndo e nas passagens. Não há física na mão: o braço abre do ombro e do cotovelo só o que falta.

- `BodyOutline.cs` mede, em cada altura e em cada lado, a distância do osso ao ponto mais de fora do que está vestido (bacia, tronco e coxas). Lê a malha da peça: **roupa nova já nasce protegida**, e trocar no inventário vale na hora. Pano com ossos próprios (saia, abas) fica de fora: é ele que cede.
- `BodyClearance.cs` abre o braço de uma vez e fecha devagar, para não tremer a cada balanço. Sob casaco aberto vale a maior das duas necessidades, nunca a soma (substituiu `CoatClearance`).
- `HeroPresenter.Body.cs` diz quando vale. Golpe, saque, arco, cajado, objeto, escalada e arma de duas mãos têm a mão onde precisam e não são empurrados. Agachado, quem cuida é `ClearThighs`.

Conferir: `-zxfolga` com os dois heróis (`-zxsemfolga` desliga, para comparar); teste em `HandRoomTests`. O medidor (`HandGauge`) olha a malha desenhada, não o contorno, e só conta como dentro o ponto que a malha fecha em volta (número de voltas): ao lado de uma aba de uma face só, a normal sozinha dizia "47 mm dentro" com a mão fora.

## Andar e correr

O dono escolheu os clipes em 27/12/2026, do Mixamo: "Slow Run" para o trote, com um toque no Shift (`heroi_corrida_leve`, 4 m/s), e "Fast Run" para a corrida, com o Shift seguro (`heroi_corrida`, 7 m/s), nos dois heróis; "Catwalk Walk Forward" só na Anahí (`anahi_andar`).
O Kaya anda como antes. Quem toca é `DirectLayer.Gait.cs`, osso a osso:

- **Ritmo.** A velocidade gravada, o chão do clipe e o instante em que o pé esquerdo pousa são medidos uma vez no próprio corpo (`Measure`). O Slow Run foi gravado a 2,1 m/s e o Fast Run a 5,1: a diferença até a velocidade
  do jogo se divide entre passo mais rápido e passo mais longo (`Gait.Quicker`), e o passo mais longo abre a coxa, não estica o joelho.
- **Chão.** Cada pé acha o seu chão e o que carrega o peso fica onde pousou (até 1,6 cm de escorregão). No ar o pé passa a 4,5 cm do chão (`Clears`). A perna nunca trava esticada (`Step`).
- **Troca.** Andar, trote e corrida trocam no mesmo ponto do passo. Parar, girar forte e as ações voltam ao corpo procedural.
- **Braços soltos** (29/12/2026, pedido do dono). Os clipes são laços: antes, um balanço diferia do seguinte em 0,0 a 0,6%. Agora o antebraço e a mão pesam e atrasam, o corpo que parte, para ou vira os leva,
  e nenhum balanço repete o anterior (`LooseLimbs.cs`; ver "Braços soltos" em [Movimento e animação](Padroes/movimento-e-animacao.md)). O Kaya tem braços pesados e afastados, ombros que trabalham e a mão da espada mais quieta; a Anahí, braços leves junto ao corpo, cotovelo macio e mãos que chegam por último; no trote, cotovelos recolhidos e quase quietos (`TrotArms`).
- **Conserto do clipe.** Na emenda do ciclo do Slow Run o pé esquerdo parava no ar por um quadro: `DirectClip.Mend`, chamado em `SkinnedHero`, refaz só esses três quadros da perna.

Conferir com `-zxgait -zxtri` (a parte `sprint` é a corrida com Shift) `-zxwalk` e `-zxmarchas` (os três ritmos e o pé de apoio); medir com `StrideChangeTests`, `WalkContinuityTests` e `RunningArmsTests`.

## Refazer o modelo

`bash Tools/Kaya/refaz.sh [maos|bordas|ossos|formas|recuo|exporta]` refaz tudo a partir da etapa dada (de 12 a 16 min desde
`bordas`, quase tudo nas formas corretivas). Com `sem_exportar` no fim, para antes de tocar nos arquivos do jogo. Os registros ficam em `Builds/kaya/log_*.txt`.
**Depois dele, sempre `bash Tools/Kaya/vq_refaz.sh` e, por último, `bash Tools/Kaya/ex_refaz.sh`:** as armaduras são feitas sobre o `k53.blend` e ficam desatualizadas.

| Etapa | O que faz |
|---|---|
| `k10` a `k45` | Do conceito e das malhas do Meshy (`Art/Kaya`) ao corpo, ao rosto, às peças separadas e às texturas |
| `k50`, `k51` | Mede as juntas e põe o corpo na pose de costura |
| `kaya_punho`, `k51b`, `k51c` | Mãos e pés esculpidos e pintados por código (`kaya_mao.py`, `kaya_pe.py`) |
| `k51d`, `k51e` | Bainhas, cós, cordão e gola; malha mais densa nas juntas e no cabelo, para não haver facetas |
| `k52` | Esqueleto e pesos |
| `k52d` | Formas corretivas da camisa e da calça |
| `k52e`, `kaya_camisa` | As dobras da calça valem para o caminho inteiro da coxa; as da camisa, para os golpes inteiros |
| `k52b`, `k52c` | Recuo da pele sob a roupa e zonas da axila e da virilha; no fim, `k52b -- junta axila` mede o que falta com a pele já recuada |
| `k51f`, `k51g`, `k51h` | Relevo do corpo, pintura da anatomia e traço na base da sola |
| `k53`, `k54`, `k55` | Exportação, texturas finais e pele do rosto |

`Builds/` não vai para o git: sem ela, é preciso rodar também as etapas `k10` a `k51`, uma a uma, antes do `refaz.sh`.

## Conferir

- `-zxkaya`: corpo por todos os lados, cada peça tirada, rosto, mãos, pés, pegada e encaixes. `-zxparte corpo,rosto` roda só
  essas partes (`corpo`, `roupa`, `rosto`, `mao`, `pes`, `costuras`, `pegada`, `encaixes`, `expressao`, `socos`).
- `-zxkaya -zxparte socos`: o combo sem arma, quadro a quadro; falha se o dano sair longe do instante em que o membro chega.
- `-zxkaya -zxparte expressao`: olhar, piscar, boca, rubor e o cabelo ao vento.
- `-zxkaya -zxparte couro`: o Couro de vaqueiro inteiro, de perto, armado, cada peça sozinha, e os quadros de corrida e de golpe em que
  pano e couro mais se afastam (`-couro-golpes`; `-couro-golpes-basico` é o mesmo com a roupa básica).
- `-zxkaya -zxparte extremos`: as luvas e as botas de cada conjunto sobre a roupa básica e sobre o couro, no punho fechado e nos
  golpes; falha se não aparecerem, se não esconderem pele ou se as alpercatas não voltarem.
- `-zxroupa vaqueiro`, junto de qualquer outra captura: o herói já começa com o conjunto.
- `KayaOutfitTests` (PlayMode): mede em mm² a pele e o pano que passam para fora do couro ao andar, correr, pular, agachar e golpear, e a
  pele escondida que ficou sem nada por cima. Mede o mesmo na camisa básica, nas poses extremas e nos golpes; a manga é larga, e olhando
  de baixo por ela se vê onde a pele do braço acaba, por isso o limite do vão ali é outro (`SleeveLimit`).
- `CrouchFlowTests` (PlayMode): o andar agachado. O tornozelo de trás fecha até cerca de 41 graus no plano (46 descendo uma rampa de
  12); daí em diante o calcanhar sobe e o pé gira sobre a bola (`SneakMotion.Stand`). Com a sola sempre chapada ele chegava a 65.
  Com alvo travado ou escudo erguido vale o mesmo (`DuelFootwork`), com passos curtos e sempre um pé no chão.
- `CrouchFlowTests.HandsStayOutOfTheThighs*`: a mão, a luva e o antebraço contra a calça ou a perneira, medidos por raios nas malhas do
  jogo, com limite de 3 mm (antes entravam até 90). São 21 casos: parado, andando, rampas, curva, levantando, caindo de uma corrida,
  apanhando pelas costas, com espada, arma grande, duas espadas, lança, escudo, arco, couro e trava, e sacando, golpeando e guardando
  agachado. Falha também se a mão der um tranco, se a esquerda sair da guarda enquanto a direita saca, se a espada saltar da bainha para a mão ou se as duas lâminas se aproximarem.
  Como funciona: `SneakMotion.Arms` põe os braços no eixo do corpo, com a mão esquerda em guarda e a direita aberta para equilíbrio;
  ao sacar e guardar, os braços ficam nessa pose e o clipe só leva o da espada perto do cabo (`DirectLayer.LowArmL/LowArmR`);
  `HandClearance` corrige os golpes gravados de pé; e a bainha sobe até 14 cm ao encontro da mão (`HeroPresenter.HiltRoom`), porque a coxa erguida não deixa lugar
  para o punho. Quem mexer na pose agachada precisa rodar os 21.
- `CrouchFlowTests.BladeStaysOutOfTheBody*`: a lâmina e a guarda, das duas espadas, contra a pele e a roupa, em pé e agachado, ao sacar e ao
  guardar, com limite de 8 mm (antes a lâmina atravessava a coxa em até 84). São 19 casos com o Kaya (espada, escudo, galho, machado, lança, espada grande, duas espadas, couro) e 13 com a Anahí (`BladeStaysOutOfAnahi*`). Falham também se a lâmina aparecer cortada longe
  da boca da bainha, se a mão, a espada ou a bainha atravessarem o escudo, se uma alça afundar mais de 15 mm na calça (medida também nos golpes, e sem os braços: a mão encostada na coxa contava como calça) ou se a ponta da bainha entrar no chão. `SwordDoesNotLeapWhenAJumpCuts*` pula no meio do saque e da
  guarda; `SheathHangsStillWhenTheBowCutsIn` mira com o arco no meio dos dois; `SwordsHangOutsideTheThighs` mede as duas espadas guardadas, parado, andando, correndo e agachado (`SwordsHangOutsideAnahisThighs`, nela).
  Como funciona (`HeroPresenter.Sheath.cs`): os clipes foram gravados em outro corpo e de pé, e levavam a lâmina ao lado da bainha.
  Agora, de quando a ponta chega à boca da bainha até o cabo encostar nela, a lâmina fica na reta do punho à boca (`_line`), a bainha se
  afasta do quadril ao encontro da mão (`_swing`), se inclina para a lâmina que vem (`_tip`), recua o que faltar ao braço para uma lâmina
  comprida (`_back`), vem 3,5 cm para a frente para a lâmina passar diante da coxa (`_fore`) e o punho gira até 42 graus. No saque a ponta só se solta quando saiu de verdade; a lança e o machado, mais compridos que o braço e presos num laço aberto, soltam-se antes, de lado. A guarda, que tem 19 cm, deita ao longo do
  quadril antes de chegar nele (`_rolled`). A segunda espada é a última a sair e a primeira a voltar (item seguinte). O braço do escudo o leva para a frente para a mão passar (`CarryShield`). Agachado, a coxa que sobe empurra o cabo para fora
  (`HiltAside`); nas duas corridas o cabo fica 2,8 graus para fora o tempo todo (seguir a coxa a cada passo o faria bater), as alças ficam presas no cós enquanto a bainha se mexe e passam por cima da coxa, também quando ela sobe num golpe (`SheathSling`), e a ponta de uma bainha comprida sobe se for
  entrar no chão (`KeepOffGround`). Se a mira do arco ou a água mandam a espada para casa no meio do clipe, a bainha fica quieta (`_parted`). As folgas foram
  medidas no Kaya; num corpo de quadril mais largo e braço mais curto elas crescem com `Rig.Body` (`Fuller`). Quem mudar os clipes, a pose agachada ou o lugar da
  bainha precisa rodar esses testes.
- **Armas de duas mãos nas costas** (`HeroPresenter.Back`, regra do dono, 28/12/2026): a mesma bainha sai do quadril e vai para trás do ombro direito, sobre a
  correia. Espada e tronco ficam com o cabo para cima; lança e machado, com a cabeça para cima, e a mão desce pela haste. Não há clipe gravado: só o braço direito
  se mexe (0,95 s para sacar, 1,15 s para guardar, em `PlayerCombat.BackDraw` e `BackSheathe`), as pernas seguem livres (`ArmsOnly`), e a lâmina longa sai pelo lado aberto da bainha,
  porque nenhum braço a puxa inteira. O caminho é um número só, `_out`, de 0 (costas) a 1 (mão): cortado no meio, ele volta de onde está, sem salto. Agachado, o tronco inclina e a cabeça fica no caminho da lâmina: `PastTheHead` a desvia por fora. Cabelo comprido
  fica entre a bainha e a camisa, por isso nela a bainha pende 4 cm mais para fora. `CrouchFlowTests.*OnTheBack` mede as cinco armas nos dois heróis: parado, andando, correndo e agachado.
- `CrouchFlowTests.*SecondBlade*`: a mão esquerda com a segunda espada, quando algo corta o gesto no meio (arco, pulo, golpe, passo, arma retirada),
  em pé e agachado, com os dois heróis: nem a espada, nem a bainha, nem a mão podem saltar. Também que ela chegue à mão com o jogador clicando sem parar,
  com arco equipado ou emendando golpes pesados. O caminho inteiro, sem corte, é medido em `BladeStaysOutOf*WithTwoSwords` (linha `LEFT HAND` do log).
  Como funciona (`SecondBlade` e `SecondBlade.Hand`): os clipes só sacam uma espada. Logo depois dela, a mão esquerda faz o mesmo clipe espelhado
  (`ClipMirror`, `DirectLayer.PlayTwin`), da cintura para cima e com os pés parados, vai ao cabo no quadril direito, saca e volta à guarda; para guardar é o contrário, e
  ela vai antes da primeira. O tronco gira o que falta ao braço (`TrunkClearance`), o braço direito abre com a primeira espada para a lâmina passar e a bainha vem ao
  encontro da mão. Durante um golpe só o braço vai, sem o tronco. Num golpe pesado ela espera o último acerto. Se a mão precisar largar (arco, água, corda), a lâmina volta sozinha para a bainha.
  **A segunda espada só acerta quando já está na mão** (`PlayerCombat.SecondInHand`).
- `-zxcrouch`: agachar, andar, parar e levantar, em 248 quadros; com `-zxtri`, cada quadro de três lados. `-zxgolpes
  espada|galho|duas|grande|lanca|maos` troca o passeio por sacar, golpear, dar o pesado e guardar agachado, em 320 quadros;
  com `-zxempe`, em pé.
- `KayaSkinTests`: a calça não fecha nenhuma aresta entre o bolso e o cordão com a coxa a 25, 40 e 55 graus, e a cor da sola e do pé
  traz a marca do contorno rente ao chão. A camisa, no meio de cada golpe, tem limite de arestas dobradas sobre si (a de antes passa dele).
- `KayaPoseExport` (PlayMode, só pelo nome): grava as poses do jogo de que o `kaya_camisa.py` precisa.
- `KayaExtremesTests` (PlayMode): veste e tira cada par, salva e recarrega, confere os ícones e mede o que a perneira e a luva deixam de
  cobrir em movimento.
- `-zxcorpo`: giro, closes e poses extremas, com e sem equipamento (`-zxcorposet giro|closes|poses`).
- `-zxmaos`: as mãos de perto, da mão aberta ao punho.
- `-zxwalk`, `-zxclips`, `-zxbow` e `-zxequip`: em movimento, no combate, no arco e na tela de equipamento.

## Traje da Corticeira

A versão dele do conjunto que a Anahí também veste (`Docs/Personagem-Anahi.md`). O desenho aprovado é `Art/Kaya/corticeira/proposta-1.png`: testeira de pano
amarrada atrás, colete sem mangas aberto no peito com lapela marfim, calça justa com faixa e casaca de pétalas em duas caudas, luvas sem dedos com braçal e botas até
o joelho. Gema âmbar (a dela é violeta) e ombreira do lado direito (a dela é no esquerdo). Está escondido no vale e, para testar, também vem pelo console (F8): `item corticeira`. Os nomes das peças mudam com o herói
(`ArmorSetDefinition.NameOf`); o id é um só.

Refazer: `bash Tools/Kaya/corticeira/refaz.sh [pasta de fotos] [vistas]` (cerca de 40 s). Precisa de `Builds/kaya/k53.blend`.

- `cor_modelo.py`, `cor_pinta.py` e `cor_exporta.py` leem trechos dos de mesmo nome em `Tools/Anahi/corticeira`: **quem mudar os dela refaz também os dele** (se um trecho sumir, o script para e diz qual).
- `campos.py` é o recorte do colete, o mesmo para a malha e para a tinta. `desenho.py`, `proposta.py`, `rosto.py` e `prancha.py` só servem à proposta.
- A casaca tem nove colunas de ossos (`Saia00` são as pontas da faixa; `Saia01` a `Saia08`, as caudas), movidas pelo mesmo `PetalSkirt` da saia dela, com as medidas de perna dele.
- Conferir: `-zxkaya`, `-zxwalk`, `-zxcrouch -zxtri -zxgolpes espada`, sempre com `-zxroupa corticeira`; o log traz a linha `[saia]`. Testes: `CoralTreeOutfitTests`, `KayaOutfitTests`, `KayaExtremesTests`.

## Umbigo

Cavidade de 16 × 21 mm e 7 mm de fundo, feita por `Tools/umbigo.py` (medidas dos dois heróis em `MEDIDAS`). O `k53_exporta.py` refina e afunda a malha só no FBX; o `k53.blend` fica sem ele, porque roupas e zonas dependem daquela malha. A pintura sai no `k51g_pinta_corpo.py`. Ver em `-zxkaya -zxparte roupa` (`costuras-nu` e `nu`).

## Traje do Jacarandá

O mago, par da bruxa da Anahí (`Docs/Personagem-Anahi.md`). Desenho aprovado em 28/12/2026: `Art/Kaya/jacaranda/proposta-1.png`: chapéu de aba larga com a copa amassada para trás,
gibão aberto em V com mangas em sino, manto curto com a lua nas costas, gola alta, calça escura justa, casaco comprido aberto na frente (noite no alto, lilás na barra, uma constelação de cada lado),
livro de feitiços e frascos no cinto, luvas sem dedos e botas altas. Vem pelo console (F8), `item jacaranda`. **A corrida de onda e o fôlego de 10 vezes são só da Anahí**: o dono não pediu poder para o dele.

Refazer: `bash Tools/Kaya/jacaranda/refaz.sh [--so-pinta] [pasta de fotos] [vistas]` (uns 80 s; 25 s com `--so-pinta`, que não refaz as malhas). As ferramentas são trechos de `Tools/Kaya/corticeira`, `Tools/Anahi/corticeira` e
`Tools/Anahi/jacaranda`: quem mudar aqueles refaz este (se um trecho sumir, o script para e diz qual).

- **Peças**: gibão, mangas, manto e gola vêm no peitoral; calça, cintos, casaco, livro e frascos, na calça.
- **Casaco**: ossos próprios, `Casaco<coluna>_<nó>`, doze colunas da beirada esquerda da abertura à direita, por trás. `PetalSkirt` as liga todas e a bainha se pendura por fora do pano (`GoesRound`). Deitado ou nadando, o casaco acompanha as pernas (`_coat`): pendurado na vertical, caía entre elas.
- **Livro e frascos** seguem o casaco, rígidos.
- **Chapéu e cabelo**: com o chapéu entra `jacaranda_cabelo`, o mesmo cabelo assentado para caber na copa (como no Couro de vaqueiro).
- **Axila**: a cava não tem vivo e a pele da axila fica sempre escondida; com o braço erguido, os dois apareciam.
- Conferir: `-zxroupa jacaranda` com `-zxjeito`, `-zxwalk`, `-zxcorpo -zxcorposet closes|poses`, `-zxcrouch -zxtri -zxgolpes espada`, `-zxpesado -zxcombo -zxtri -zxescudo`. Teste: `JacarandaOutfitTests`.
