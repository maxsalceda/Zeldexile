# Kaya, o herói

O herói do jogo desde 22/12/2026, feito do zero. Nada do herói anterior (`heroi_meshy`, `heroi_anime`) foi reaproveitado
no corpo; do `heroi_anime` o jogo ainda pega emprestados a espada, o escudo e o arco. Personagem original: inspirado no
tom dos heróis de *Breath of the Wild* e *Tears of the Kingdom*, sem copiar rosto, roupa ou símbolos de ninguém.

**Aparência:** dezenove anos, 1,74 m, pele morena, cabelo castanho-escuro ondulado com franja caída para um lado, olhos
âmbar. Começa com o básico: camisa de linho cru, calça de algodão azul-acinzentada com a barra dobrada, alpercatas de
couro. Por baixo há um corpo inteiro, com calção verde-petróleo.

**Começa sem nenhum acessório e de mãos vazias.** Um galho e uma tampa de panela esperam na mochila (Tab). Nas capturas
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

Os três conjuntos que o jogador consegue no Vale têm luvas e botas no corpo:

| Conjunto | Luvas | Botas |
|---|---|---|
| Couro de vaqueiro (`vaqueiro`) | Dedos à mostra, estrela pespontada no dorso, punho em ondas | Botina de elástico verde-azulado, com puxador e estrela no peito do pé |
| Traje do campo (`basico`) | Dedos inteiros, três nervuras no dorso, dois galões | Cano alto de amarrar, correia com fivela, galão na boca |
| Traje de penas (`frio`) | Couro claro, duas fileiras de penas no punho | Cano alto com duas correias e penas na boca |

Os outros conjuntos ainda não têm: com eles as mãos ficam nuas e as alpercatas continuam. Os ícones da mochila e os itens no chão são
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
  da boca da bainha, se a mão, a espada ou a bainha atravessarem o escudo, se uma alça afundar mais de 15 mm na calça (medida também nos golpes) ou se a ponta da bainha entrar no chão. `SwordDoesNotLeapWhenAJumpCuts*` pula no meio do saque e da
  guarda; `SheathHangsStillWhenTheBowCutsIn` mira com o arco no meio dos dois; `SwordsHangOutsideTheThighs` mede as duas espadas guardadas, parado, andando, correndo e agachado (`SwordsHangOutsideAnahisThighs`, nela).
  Como funciona (`HeroPresenter.Sheath.cs`): os clipes foram gravados em outro corpo e de pé, e levavam a lâmina ao lado da bainha.
  Agora, de quando a ponta chega à boca da bainha até o cabo encostar nela, a lâmina fica na reta do punho à boca (`_line`), a bainha se
  afasta do quadril ao encontro da mão (`_swing`), se inclina para a lâmina que vem (`_tip`), recua o que faltar ao braço para uma lâmina
  comprida (`_back`), vem 3,5 cm para a frente para a lâmina passar diante da coxa (`_fore`) e o punho gira até 42 graus. No saque a ponta só se solta quando saiu de verdade; a lança e o machado, mais compridos que o braço e presos num laço aberto, soltam-se antes, de lado. A guarda, que tem 19 cm, deita ao longo do
  quadril antes de chegar nele (`_rolled`). A segunda espada é a última a sair e a primeira a voltar, e sai inteira pelo próprio eixo antes de ir
  para a mão (`SecondBlade`). O braço do escudo o leva para a frente para a mão passar (`CarryShield`). Agachado, a coxa que sobe empurra o cabo para fora
  (`HiltAside`), as alças ficam presas no cós enquanto a bainha se mexe e passam por cima da coxa, também quando ela sobe num golpe (`SheathSling`), e a ponta de uma bainha comprida sobe se for
  entrar no chão (`KeepOffGround`). Se a mira do arco ou a água mandam a espada para casa no meio do clipe, a bainha fica quieta (`_parted`). As folgas foram
  medidas no Kaya; num corpo de quadril mais largo e braço mais curto elas crescem com `Rig.Body` (`Fuller`). Quem mudar os clipes, a pose agachada ou o lugar da
  bainha precisa rodar esses testes.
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
