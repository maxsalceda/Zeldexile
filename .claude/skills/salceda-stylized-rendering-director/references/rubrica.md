# Rubrica: as treze checagens da autocrítica

Cada checagem diz o que o dono quer ver, como capturar, como medir, o que o olho procura, o critério, a base medida e
o que a medida não enxerga. A captura está em `bancada.md`, a volta em `ciclo.md`. Os programas rodam da raiz do
repositório (`python .claude/skills/salceda-stylized-rendering-director/scripts/<programa>.py`) e têm `--help`.

## Sumário

- Como ler os critérios (limites provisórios, validade da base, sem vaga) · Escala de prova · Resumo em tabela
- C1 cintilação da vegetação · C2 traço conforme a distância · C3 luz e sombra no rosto · C4 cabelo contra a luz
- C5 cor de personagem e ambiente · C6 chuva, amanhecer e anoitecer · C7 estabilidade em combate
- C8 custo de GPU e memória · C9 antes e depois de cada implementação
- **Movimento:** C10 gesto · C11 marcha e apoio · C12 repouso e rosto · C13 cabelo, pano e mundo vivo
- **Leia só o que a volta usa:** "Como ler os critérios", "Escala de prova", as checagens tocadas, a C8 e a C9.

## Como ler os critérios

- **Número ajuda a olhar; não substitui olhar.** Toda checagem termina numa folha de contato aberta e descrita.
- **Os limites são provisórios.** Saíram da primeira medição do executável, em 23/12/2026, e de normas gerais; ainda
  não foram combinados com o dono. Até ele aprovar um conjunto de capturas como "é isto", vale **não piorar em relação
  ao antes** e **resolver o que motivou o pedido**. Capturas aprovadas vão para `Builds/vis/aprovado/<assunto>`, e o
  limite provisório dá lugar ao medido nelas.
- **Meça os dois heróis** onde houver personagem. Eles não se comportam igual (cabelo, pele, altura).
- **Compare igual com igual:** mesma janela (1600 x 900), mesma hora, mesmo clima, mesmo roteiro, mesma caixa. Numa
  chamada de `paleta.py` ou `contorno.py` as mesmas `--regiao` valem para todas as imagens: quando a caixa muda de
  foto para foto (cada distância do traço; a vista fixa e a foto `-jogo` da cor), faça uma chamada por caixa.
- **A base não é o antes.** Cada "Base de 23/12/2026" diz o que esperar, e de que foto e caixa saiu o número (detalhe
  em `diagnostico/base-2026-12-23.md`). O antes é capturado **e medido** hoje, antes de editar (ciclo, passo 1). As
  fotos da base (`Builds/vis/base`, `base-2`, `base-3`, fora do git) só são do executável atual se mais novas que a
  marca do build: o mais novo entre `Builds/Windows/Exzel_Data/globalgamemanagers`, `Exzel_Data/boot.config` e
  `Exzel_Data/Managed/Zeldexile.Runtime.dll` (ciclo, passo 1; o `Exzel.exe` não muda de data a cada build). As de
  23/12 são das 18:47 às 19:51, do build das 18:26; às 20:57 do mesmo dia saiu outro build, e desde então elas são
  ponto de partida datado, não o executável atual.
- **Sem vaga para capturar** (`bateria.py --ensaio` responde `vaga agora: não (motivo)`, ou a bateria sai com 3): não
  force. `--com-unity` só com o sim do dono, e nunca para medir custo. Use a base dizendo que é a base, com a data, ou
  pare e avise (ciclo, "Voltas curtas").
- **Mudou um valor do jogo?** Acrescente na checagem a base nova, com a data, a foto e a caixa, sem apagar a antiga.

## Escala de prova

Cada afirmação do relatório final leva uma nota. Nada é dado por pronto abaixo de 2, e o que muda a imagem pede 3. Uma
captura que ninguém abriu vale 1, não 2: o arquivo existir não prova o que está nele.

| Nota | Nome | O que existe |
|---|---|---|
| 0 | ausente | nada foi conferido |
| 1 | afirmado | "compila", "deve funcionar", leitura de código, teste do editor |
| 2 | medido | número ou imagem tirados do executável novo, com o comando que os gerou |
| 3 | medido e olhado | a imagem foi aberta, descrita, e comparada com o antes ou com o critério |

## Resumo

| | Checagem | Captura | Medida | Especialista |
|---|---|---|---|---|
| C1 | cintilação da vegetação em movimento | `-zxestavel`; `-zxarbusto`; `-zxgrove` | CSV do jogo; `cintilacao.py` (câmera parada); `xadrez.py` | 5 ambiente (2 shaders, 8 desempenho) |
| C2 | espessura do traço conforme a distância | `traco-por-distancia.txt` | `contorno.py` | 2 shaders (3 personagens, 4 criaturas) |
| C3 | passagem de luz para sombra no rosto | `rosto-volta-da-luz.txt`; `-zxprofile` | olho; `paleta.py` | 3 personagens (6 luz) |
| C4 | cabelo contra a luz | `cabelo-contraluz.txt` | olho; `paleta.py` | 3 personagens (6 luz) |
| C5 | coerência de cor entre personagens e ambiente | `cor-heroi-no-mundo.txt` | `paleta.py` | 1 direção de arte (6 luz) |
| C6 | chuva, amanhecer e anoitecer | `matriz-luz-clima.txt`; `-zxsky`; `-zxsquall` | `paleta.py`; `estabilidade.py --trecho`; olho | 6 luz e clima |
| C7 | estabilidade da imagem em combate | `-zximpact`; `-zxduel`; `-ilha -zxrunas`; capturas de criatura | `estabilidade.py` | 7 efeitos (4 criaturas) |
| C8 | custo de GPU e memória | ordem `medir`; `-zxbench`; `bateria.py --gpu` | `custo.py --piso` | 8 desempenho |
| C9 | antes e depois de cada implementação | a mesma bateria em dois executáveis | `comparar.py` (`--regiao` em figura pequena); `folha.py` | quem fez a mudança |
| C10 | gesto: intenção, tempo e silhueta | sequência do gesto; `-zxgait` | `movimento.py gesto` e `ritmo`; leitura cega | 9 movimento (7 efeitos) |
| C11 | marcha e apoio | `-zxgait`; `-zxstride`; `-zxatores -zxparte anda` | `movimento.py marcha`; `Tools/measure_locomotion.py`; `atores_mede.py` | 9 movimento |
| C12 | vida em repouso e no rosto | `-zxatores`; `-zxrosto`; `-zxkaya -zxparte expressao` | `atores_mede.py`; olho | 9 movimento (3 personagens) |
| C13 | cabelo, pano, vento e mundo vivo | `-zxcabelo`; `-zxarbusto`; `-zxfield` | log do jogo; `movimento.py ritmo`; olho | 9 movimento (5 ambiente) |

## C1. Cintilação da vegetação em movimento

**O que o dono quer:** andar e correr pelo vale sem folha, capim ou copa piscando, formigando ou trocando de forma à
vista. É a queixa mais antiga dele ("nada piscando", "troca de nível de detalhe nunca à vista").

**Captura.** `-zxestavel` mede dentro do jogo em 5 lugares x parado, lento (a câmera desliza de lado), andando e
correndo (ela vai para a frente), e grava `<nome>-folhas.csv` e um `-mapa.jpg` por caso; para a causa, junte
`-zxcausas` e `--tempo 900`. **Câmera parada**, que o `cintilacao.py` exige, só existe no trecho
`<nome>-andar-000..149` do `-zxarbusto`: 150 quadros, câmera fixa de lado, com `--regiao` fora do herói, que atravessa
o quadro. As amostras `-parado-` do `-zxestavel` são pares a cada 15 quadros: leitura grosseira. `-zxgrove` e `-zxsky`
movem a câmera: servem ao olho e ao `estabilidade.py` (bancada, seção 6).

**Medida.** No CSV: `pisca_por_mil` (pixels que vão e voltam), `copas_por_mil` (o mesmo, contado só na **metade de
cima da imagem**: não há máscara de copa), `muda_por_mil` (mudam e não voltam: esperado com a câmera andando) e
`pior_quadro_por_mil`. `cintilacao.py` dá a fração instável e a que pisca, por região, e um mapa. O pontilhado
**parado** das copas (xadrez de 1 pixel na faixa de troca de versão) não muda no tempo e essas medidas não o acusam:
use `xadrez.py` numa foto, com `--regiao` fora da HUD.

**O olho procura,** nos mapas e nos quadros vizinhos: borda de folha recortada dura que "ferve"; copas distantes que
cintilam como ruído; copa pontilhada em xadrez ao lado de copas limpas; capim que troca de densidade num degrau;
árvore que troca de modelo com estalo; sombra de folha tremendo no chão; brilho de folha molhada faiscando na chuva.

**Critério provisório.** Parado deve dar quase zero (o que sobra é vento). Andando e correndo, não piorar em relação
ao antes; nenhum caso com `pior_quadro_por_mil` muito acima dos outros (é um estalo).

**Base de 23/12/2026** (`Builds/vis/base-2/estavel/estavel-folhas.csv`; pisca / copas / pior quadro, por mil):

| Lugar | parado | lento | andando | correndo |
|---|---|---|---|---|
| bosque | 0,4 / 0,4 / 1 | 1,6 / 1,1 / 6 | 2,9 / 2,5 / 13 | 18 / 14 / 82 |
| entrada | 0,6 / 0,0 / 3 | 17 / 0,2 / 64 | 23 / 0,2 / 74 | 56 / 1,6 / 158 |
| pomar | 1,1 / 0,2 / 5 | 33 / 1,4 / 103 | 42 / 4,8 / 119 | 92 / 35 / 452 |
| vale | 0,1 / 0,0 / 0,4 | 0,9 / 0,0 / 5 | 2,1 / 0,0 / 15 | 10 / 0,5 / 59 |

**Base de 26/12/2026** (24 espécies de árvore e capim novos: não se compara com a de 23/12; mesmas unidades; igual ou menor que o executável anterior, medido no mesmo dia, nos 16 casos):

| Lugar | parado | lento | andando | correndo |
|---|---|---|---|---|
| bosque | 0,3 / 0,3 / 4,0 | 26 / 13 / 99 | 27 / 10 / 106 | 37 / 29 / 304 |
| entrada | 0,2 / 0,0 / 0,8 | 5,1 / 0,2 / 24 | 12 / 0,3 / 38 | 38 / 4,9 / 124 |
| pomar | 0,7 / 0,1 / 3,4 | 33 / 2,6 / 107 | 45 / 11 / 125 | 91 / 29 / 224 |
| vale | 0,1 / 0,0 / 0,8 | 4,9 / 2,3 / 34 | 13 / 3,0 / 58 | 22 / 8,7 / 138 |
| florada (na cópia de trabalho, lugar novo) | 1,3 / 0,3 / 7,8 | 33 / 5,1 / 104 | 42 / 32 / 130 | 90 / 80 / 252 |
| florada (executável oficial de 26/12, 12:01) | 0,8 / 0,3 / 6,2 | 32 / 5,0 / 101 | 40 / 32 / 127 | 89 / 80 / 249 |

**Base de 29/12/2026** (árvores modeladas a partir do Meshy; mesmas unidades; contra o executável anterior, medido no mesmo dia: igual em entrada, pomar e vale, até 8% mais no bosque, até 14% mais na florada devagar e 11 a 25% menos nas copas dela andando e correndo):

| Lugar | parado | lento | andando | correndo |
|---|---|---|---|---|
| bosque | 0,3 / 0,1 / 4,1 | 13 / 3,3 / 59 | 19 / 9,0 / 87 | 38 / 30 / 314 |
| entrada | 0,2 / 0,0 / 0,8 | 3,1 / 0,2 / 19 | 9,3 / 0,3 / 31 | 37 / 4,8 / 123 |
| pomar | 0,8 / 0,2 / 4,9 | 28 / 2,6 / 96 | 42 / 11 / 121 | 91 / 30 / 259 |
| vale | 0,1 / 0,1 / 1,6 | 5,7 / 3,0 / 39 | 13 / 3,2 / 58 | 20 / 6,5 / 141 |
| florada | 0,2 / 0,1 / 1,6 | 34 / 5,3 / 102 | 43 / 28 / 126 | 88 / 62 / 269 |

Na florada, o `copas` alto andando e correndo é o detalhe das copas de flor, que enchem a metade de cima da tela, passando
pela câmera: no mapa são riscos do centro para as bordas, sem mancha solta de pétala, e dois quadros vizinhos não mostram
salto [visto]. As duas linhas da florada são de antes da redução das pétalas (mesmo dia, à tarde). Não é defeito medido nem limite aprovado pelo dono: serve de base para o antes e depois.

Leitura: parado está limpo. Em movimento, quase tudo que pisca na entrada e no pomar está na **metade de baixo da
imagem**, capim e chão: no mapa `estavel-pomar-correndo-normal-mapa.jpg` ela está acesa e a de cima bem mais escura
[visto]. O pomar correndo tem um quadro com 45% da tela mudando, que merece ser aberto. Câmera parada no pomar (as 8
amostras `-parado-`, `cintilacao.py --regiao copas=0,0,1,0.5 --regiao chao=0,0.6,1,1`): pisca 0,16% na metade de cima
e 5,25% no chão, capim ao vento [visto]. Xadrez parado e `-zxgrove`: `diagnostico/base-2026-12-23.md`.

**Não enxerga:** só 10 h com céu limpo, só os cinco lugares, câmera transladando (não girando), janela de 1600 x 900.
Chuva, aurora, poente e giro ficam por conta do olho (`-zxsquall`, `-zxfield`) até a bancada ganhar a ordem de rajada
(bancada, seção 11). O `-andar-` do `-zxarbusto` ainda não foi rodado nesta bancada.

## C2. Espessura do traço conforme a distância

**O que o dono quer:** o contorno lê como desenho de perto e não engole a figura de longe; herói, morador e criatura
parecem do mesmo mundo.

**Captura.** `roteiros/traco-por-distancia.txt`: o herói a 3, 8, 15, 25 e 40 m, com o campo de visão do jogo. **A
câmera do jogo só vai de 1,2 a 12 m do herói** (`ThirdPersonCamera.cs`) e a câmera livre `nc` o esconde: jogando, o
dono nunca vê o próprio herói a 15, 25 ou 40 m. Se a mudança só age além de 12 m, diga no relatório que jogando ela
não se vê e dê o comando da captura; se o pedido fala de distância maior, pergunte ao dono onde ele viu. Outra figura:
`roteiro.py traco --u --v --rumo --saida Builds/vis/<assunto>/<nome>.txt`, ou os retratos da captura da criatura.

**Medida.** `contorno.py --regiao heroi=<caixa>`, **uma distância por chamada** (a caixa de cada foto vem no roteiro).
Sai a largura do traço em pixels (mediana, p10, p90) e **traço %**: quanto da caixa é linha. É o traço % que mostra o
problema clássico: a linha tem largura mínima em pixel, a figura encolhe, e a proporção de tinta sobe. A mediana só
sai em pixel inteiro e aqui mora entre 1 e 2: troca de um para o outro com poucas colunas de caixa a mais ou a menos,
sem o traço ter mudado (ver "Não enxerga"). Use a mesma caixa no antes e no depois. No antes e depois, compare também
só a caixa: `comparar.py --regiao <caixa> --filtro traco-25m` (o motivo está na C9).

**O olho procura,** nas ampliações (`--saida`): linha quebradiça ou pontilhada; linha que some num lado e engrossa no
outro; rosto virando borrão escuro de longe; traço interno (dobras, dedos) empastando; diferença de peso entre o herói
e o que está ao lado dele.

**Critério provisório.** De 3 a 15 m, mediana entre 1 e 3 px e p90 até 4 px. O traço % não deve crescer sem parar com
a distância: a figura a 40 m precisa ler como silhueta colorida, não como mancha de tinta. A comparação de 40 m com
15 m se faz **pelo traço %**, não pela mediana (`3-personagens.md`, seção 7: o de 40 m não passa do de 15 m), e pelo
olho na ampliação. Nada piscando com a figura andando (ver "Não enxerga": hoje só o olho confere).

**Base de 23/12/2026** (`Builds/vis/base/traco-kaya` e `traco-anahi`, fotos `-traco-NNm.png`, 10 h, limpo):

| Distância | Caixa (`--regiao heroi=`) | Kaya: mediana / p90 / traço % | Anahí: mediana / p90 / traço % |
|---|---|---|---|
| 3 m | `0.432,0.258,0.568,0.800` | 2 px / 3 px / 3,87 | 2 px / 3 px / 4,26 |
| 8 m | `0.474,0.409,0.526,0.613` | 1 px / 3 px / 7,32 | 2 px / 4 px / 8,83 |
| 15 m | `0.486,0.452,0.514,0.560` | 2 px / 3 px / 12,65 | 2 px / 4 px / 14,90 |
| 25 m | `0.492,0.471,0.508,0.536` | 2 px / 3 px / 17,44 | 2 px / 3 px / 18,83 |
| 40 m | `0.495,0.482,0.505,0.523` | 2 px / 4,6 px / 19,43 | 1 px / 3 px / 19,26 |

Leitura: a largura em pixel quase não muda de 3 a 40 m (p10 de 1 px em todas), então a tinta passa de 4% para 19% da
caixa. A 40 m a caixa tem 16 x 37 px; na imagem marcada a cabeça sai inteira como traço e o herói ainda se reconhece
pela camisa clara [visto]. Se isso é defeito ou estilo, quem decide é o dono.

**Base de 29/12/2026** (lei nova dos heróis, `HeroLine.cginc`; 1920x1080, 10 h, limpo, herói em `--u 470 --v 420
--rumo 180`, porque a tenda hoje tapa o ponto do roteiro a partir de 12 m; a 40 m há pedra na frente). Mediana / p90 / traço %:

| Distância | Caixa (`--regiao heroi=`) | Kaya antes | Kaya depois | Anahí antes | Anahí depois |
|---|---|---|---|---|---|
| 5,35 m | `0.4590,0.3382,0.5410,0.6618` | 2 / 3 / 4,83 | 1 / 3 / 3,63 | 2 / 3 / 5,08 | 2 / 4 / 4,02 |
| 8 m | `0.4726,0.3918,0.5274,0.6082` | 1 / 3 / 5,91 | 1 / 3 / 3,85 | 2 / 4 / 6,21 | 2 / 4 / 4,94 |
| 12 m | `0.4817,0.4279,0.5183,0.5721` | 2 / 3 / 7,45 | 1 / 3 / 3,87 | 2 / 4 / 7,80 | 2 / 4 / 5,63 |
| 15 m | `0.4854,0.4423,0.5146,0.5577` | 1 / 3 / 9,35 | 1 / 3 / 4,25 | 2 / 4 / 9,22 | 2 / 4 / 6,19 |
| 25 m | `0.4912,0.4654,0.5088,0.5346` | 2 / 4 / 14,55 | 2 / 4 / 6,60 | 2 / 4 / 12,68 | 2 / 4 / 7,63 |

O traço % da Anahí inclui o cabelo preto. Herói tapado dá o mesmo número nos dois heróis, ou "sem traço mensurável":
abra a foto. Em monitor de 1920x1080 a foto não sai em 4K (`--janela 3840x2160` dá 3840x1080, com `-popupwindow` ou
`-zxlinhas 2160` dá 1920x1080): confira o tamanho antes de medir.

**Não enxerga:** a caixa pega o que estiver atrás. Neste ponto um poste de lampião entra na caixa **de 8 m em diante**
e conta como traço [visto nas imagens marcadas]: como é igual no antes e no depois, compare a diferença, não o valor.
Largura abaixo de 1 px não é medida: traço afinado de longe aparece como queda do traço %, não da mediana. Cabelo
preto e sombra estreita também contam. `-zxink` não roda com Kaya nem Anahí (sai com código 1).

**Mediana e p90 em figura pequena.** Abaixo de uns 40 px de altura (a foto de 40 m: caixa de 16 x 37 px) mediana e p90
não se leem. Medido em 23/12/2026 nas fotos da base: tirando 3 colunas da caixa de 40 m do Kaya
(`0.495,0.482,0.503,0.523`), a mediana vai de 2 para 1 px, o p90 de 4,6 para 4,0 e o traço % de 19,43 para 19,96; a
15 m, tirando 8 colunas (`0.486,0.452,0.509,0.560`), a mediana também vai de 2 para 1 px e o traço % de 12,65 para
10,91. Uma mediana que passou de 2 para 1 px **não prova que o traço afinou**: só vale com a mesma caixa, o traço %
caindo junto e o olho confirmando na ampliação. A 25 e a 40 m julgue só pelo traço %, pela diferença entre antes e
depois na mesma caixa, e pelo olho.

**Movimento.** As cinco fotos são paradas, e a regra da casa é "nada piscando". Traço afinado abaixo de 1 px pode
piscar com a figura andando (`3-personagens.md`, seção 5, receita T3: ou a linha fica acima de ~1 px, ou some numa
faixa de distância). Não há medida pronta com a câmera andando, nem captura do herói andando a 15 m ou mais. Quadros
seguidos do herói andando, de perto, só no `-zxarbusto` (`-andar-000..149`, câmera fixa de lado; `-correr-000..074`,
câmera do jogo), nos dois heróis, vistos a 100%; `-zxwalk` dá fotos espaçadas, que não mostram piscar. O resto vai em
Suposto, com o lugar do jogo onde o dono deve olhar.

## C3. Passagem de luz para sombra no rosto

**O que o dono quer:** a linha entre luz e sombra atravessa o rosto como um desenhista a traçaria, em qualquer posição
do sol, sem sujeira.

**Captura.** `roteiros/rosto-volta-da-luz.txt` (8 h): o sol fica parado e o rosto dá a volta em 8 passos (000 = sol de
frente, 090 = de lado, 180 = por trás). Em movimento: `-zxprofile` (180 quadros em órbita da cabeça, às 15,5 h, com a
luz do mundo). **Não use `-zxrosto`, `-zxkaya` nem `-zxcabelo`:** elas prendem a luz à lente.

**Medida.** Principalmente o olho, numa folha de perto (`folha.py --recorte`; o roteiro traz o comando).
`paleta.py --regiao pele=<caixa>` dá a cor da pele na luz e na sombra: a sombra muda de matiz (pele viva) ou só
escurece (pele suja)? Os dois heróis seguem a mesma regra? Use uma caixa **só de pele** (testa ou bochecha), conferida
na miniatura do `--saida`: a caixa do roteiro serve ao `comparar.py --regiao`, mas pega cabelo e camisa.

**O olho procura:** linha de sombra **serrilhada ou em degraus** no nariz, na boca, nas pálpebras; **ilhas** de sombra
ou de luz na bochecha, na testa ou no pescoço (sombra projetada do cabelo); **duas durezas misturadas**, a faixa dura
do toon ao lado da borda macia do mapa de sombras; **salto** entre passos vizinhos; rosto na sombra **sem forma
nenhuma**, ou com olhos que apagam; sombra cinza ou preta onde devia ser cor; diferença entre Kaya e Anahí.

**Critério.** Nenhuma ilha e nenhum degrau visível na distância de retrato (1,5 m) e na de conversa; a sombra da pele
muda de matiz na mesma direção nos dois heróis; os olhos leem em todas as 8 posições.

**Base de 23/12/2026** (`Builds/vis/base-3/rosto-kaya` e `rosto-anahi`; cor da luz, matiz entre parênteses):

| Herói | Caixa (`--regiao pele=`) | `-rosto-000.png`, sol de frente | `-rosto-180.png`, sol por trás |
|---|---|---|---|
| Kaya | `0.47,0.40,0.53,0.47` | `#cd9d6f` (29), sat 0,46 | `#895039` (17), sat 0,59 |
| Anahí | `0.47,0.49,0.53,0.535` | `#e7cfbb` (27), sat 0,20 | `#ab796e` (11), sat 0,37 |

Leitura: a pele dos dois escurece, avermelha e ganha saturação na sombra, na mesma direção: a sombra tem cor. Nas
folhas de perto [visto]: de 135 a 225 o rosto fica num tom só, com os olhos legíveis; com o sol de lado (090 e 270)
sobram faixas e ilhas de luz na bochecha e no pescoço, de borda macia no Kaya e, na Anahí a 270, de borda dura. As
fotos de `Builds/vis/base/rosto-*` têm outro enquadramento: as caixas não valem nelas.

**Desde 29/12/2026** o dono tem uma referência (`3-personagens.md`, seção 2.4): sombra chapada, de borda nítida, quente e
não cinza, com uma forma só sob o queixo. Na volta de 36 ângulos a sombra corre sem salto nos dois heróis [visto]; as
tiras na bochecha do Kaya com sol alto e de lado continuam. As cores da tabela acima são de antes disso.

**Não enxerga:** sem máscara de pele, a caixa é marcada à mão e muda de herói para herói: a medida de cor é tendência.
`-zxprofile` roda numa hora só. O julgamento da linha é do olho, e a palavra final é do dono.

## C4. Cabelo contra a luz

**O que o dono quer:** com o sol atrás, o cabelo continua sendo cabelo: mechas legíveis, borda viva, sem virar um
capacete preto nem um halo estourado. Para a Anahí é o que mais importa.

**Captura.** `roteiros/cabelo-contraluz.txt` (17 h, sol a 15 graus de altura; 12 fotos): três planos x frente, três
quartos, costas e o controle com o sol de frente. `perto`: a 1,9 m, na altura da cabeça; o fundo é o que estiver atrás
do herói, não o céu. `5m`: corpo inteiro a 5,35 m; não é a câmera do jogo. `ceu`: câmera baixa olhando para cima,
cabeça contra o céu; é de 23/12/2026 e **ainda não foi fotografado**: confira o enquadramento na primeira rodada.
**Não use `-zxcabelo` (nem com `-zxperto`), `-zxrosto` ou `-zxkaya`:** elas prendem a luz à lente e servem ao balanço
e à forma, não à contraluz. **Contraluz em movimento não tem captura** (bancada, seção 11): ponha isso em Suposto e
diga ao dono onde olhar no jogo.

**Medida.** O olho, com o controle ao lado. `paleta.py --regiao cabelo=<caixa>`, **uma foto por chamada** (a cabeça
muda de lugar com a pose e o herói; o roteiro traz as caixas do plano `perto`, nas outras marque olhando). Compare a
faixa de luminância (y05 / y50 / y95), o matiz e a saturação com os do controle: faixa estreita é massa chapada.

**O olho procura:** massa única sem mechas; nenhuma borda de luz separando a cabeça do fundo, ou borda recortada em
pixels soltos; brilho do cabelo parado no lugar errado para o sol daquela hora; franja projetando sombra suja na
testa; cabelo e pele respondendo de formas incompatíveis; bloom engolindo a silhueta; cabelo que muda de cor entre o
controle e a contraluz.

**Critério.** Na contraluz as mechas leem de perto; a cabeça se separa do céu, **julgado só nas fotos `ceu`** (nos
outros planos o fundo é pomar, casa ou serra); o controle e a contraluz parecem o mesmo cabelo sob luzes diferentes.

**Base de 23/12/2026** (plano `perto`, 17 h; `Builds/vis/base/contraluz-kaya` e `contraluz-anahi`):

| Foto `-contraluz-perto-<pose>.png` | Caixa (`--regiao cabelo=`) | y05 / y50 / y95 | matiz: sombra / luz | sat |
|---|---|---|---|---|
| Kaya, controle | `0.4625,0.31,0.5625,0.40` | 0,07 / 0,10 / 0,23 | 18 / 26 | 0,72 |
| Kaya, frente | `0.4625,0.32,0.55,0.40` | 0,04 / 0,06 / 0,09 | 332 / 337 | 0,50 |
| Kaya, costas | `0.45,0.322,0.55,0.533` | 0,04 / 0,06 / 0,08 | 336 / 338 | 0,56 |
| Anahí, controle | `0.456,0.35,0.5625,0.439` | 0,06 / 0,10 / 0,24 | 346 / 343 | 0,46 |
| Anahí, frente | `0.4625,0.361,0.55,0.444` | 0,03 / 0,06 / 0,10 | 265 / 264 | 0,71 |
| Anahí, costas | `0.45,0.378,0.5375,0.711` | 0,03 / 0,05 / 0,14 | 269 / 265 | 0,74 |

Leitura: na contraluz a mediana cai de 0,10 para 0,05 ou 0,06 e o topo da faixa (y95) de 0,23 ou 0,24 para 0,08 a
0,14, e o cabelo muda de cor: o do Kaya vai do castanho ao vinho escuro e perde saturação, o da Anahí vai do vinho ao
violeta e ganha. Isso pesa no critério "parecem o mesmo cabelo". Nas folhas `Builds/vis/base/folha-contraluz-*.jpg`
[visto]: o cabelo dos dois é massa escura com as linhas das mechas e **sem borda de luz**. De perto a cabeça fica
contra o pomar e uma casa; a 5,35 m (nome antigo: `contraluz-jogo-<pose>`), contra as árvores e a serra em névoa, e lê
como forma escura inteira. **Nenhuma foto de 23/12 põe a cabeça contra o céu.**

**Desde 29/12/2026** há um fio dourado fino na borda contra o sol, e o brilho do cabelo é recortado, nos dois heróis
[visto]; a tabela acima é de antes disso e não foi refeita.

**Não enxerga:** qualquer coisa numérica sobre "borda" pede máscara de cabelo, que o jogo ainda não tem. As caixas são
marcadas à mão e só existem para o plano `perto`. Foto parada não diz como o cabelo se comporta andando.

## C5. Coerência de cor entre personagens e ambiente

**O que o dono quer:** personagem e cenário pintados pela mesma mão, na mesma luz. O herói se destaca por valor e
desenho, não por parecer colado.

**Captura.** `roteiros/cor-heroi-no-mundo.txt`: 6,2 h, 10 h, 17,8 h e 23 h x limpo e chuva. Cada situação tem a vista
fixa e a foto `-jogo`, que usa a câmera do jogo na órbita em que ela nasceu (não fica atrás do herói).

**Medida.** `paleta.py --regiao heroi=<caixa> --regiao mundo=0,0.35,1,1`. O roteiro traz uma caixa do herói para a
vista fixa e outra para a foto `-jogo`: meça em chamadas separadas (o curinga `"<pasta>/*-[0-9][0-9][0-9][0-9].png"`
pega só a vista fixa). Saem `d_matiz_sombra` (as duas sombras puxam para a mesma família?), `razao_sat` (saturação do
herói dividida pela do mundo) e `separacao_y` (o herói se destaca do fundo em luminância?).

**O olho procura:** herói "recortado e colado" (luz de outra hora); herói que não recebe a cor do poente ou da noite
que o mundo recebeu; sombra do herói cinza ao lado de sombra do mundo colorida; herói sumindo no fundo (mesmo valor);
roupa clara estourando à noite; chuva lavando o mundo e deixando o herói intacto, ou o contrário.

**Critério provisório.** `d_matiz_sombra` abaixo de uns 40 graus quando as duas sombras têm cor e a parte escura da
caixa é sombra de verdade; `razao_sat` que não despenca numa hora só; o herói legível nas 8 situações.

**Base de 23/12/2026** (Kaya, vista fixa, `Builds/vis/base/cor-kaya`; `heroi=0.462,0.364,0.538,0.668`, do roteiro):

| Situação | d_matiz_sombra | razao_sat | separacao_y |
|---|---|---|---|
| limpo 6,2 h | 25 | 1,03 | +0,01 |
| limpo 10 h | - (sombra do herói sem cor) | 0,76 | -0,06 |
| limpo 17,8 h | 10 | 0,97 | +0,02 |
| limpo 23 h | 21 | 0,99 | +0,01 |
| chuva 6,2 h | 3 | 0,94 | +0,05 |
| chuva 10 h | 11 | 0,75 | +0,00 |
| chuva 17,8 h | 8 | 0,92 | +0,05 |
| chuva 23 h | 42 | 0,87 | +0,04 |

Leitura: o herói acompanha o mundo na aurora, no poente e à noite (0,87 a 1,03); às 10 h o mundo é mais saturado que
ele (0,76 e 0,75). A separação de luminância é quase nula: ele se destaca pelo traço e pela camisa clara. Os 42 graus
da chuva às 23 h vêm de duas sombras quase pretas, onde o matiz não diz nada. **A caixa muda o número:** a tabela
antiga (0,64 às 10 h) só se repete com uma caixa mais estreita (`0.477,0.364,0.523,0.668`). Use sempre a do roteiro.

**Não enxerga:** a caixa do herói inclui fundo; `separacao_y` de uma caixa é grosseira. `d_matiz_sombra` compara o
quarto mais escuro de cada caixa: num herói de cabelo ou roupa escura mede a cor da peça, não a sombra. É o caso da
Anahí (`Builds/vis/base/cor-anahi`, mesma caixa): 11 a 110 graus, pelo cabelo vinho e pela calça; o limite de 40 graus
não vale para ela (`razao_sat` de 0,82 às 10 h a 1,14). Para afirmar "o herói some no fundo", mostre a imagem.

## C6. Chuva, amanhecer e anoitecer

**O que o dono quer:** o jogo bonito e legível nas horas e climas difíceis, não só ao meio-dia.

**Captura.** `roteiros/matriz-luz-clima.txt` (11 mirantes x 6,2 h, 10 h, 17,8 h, 18,3 h, 23 h x limpo e chuva: 110
fotos). Para a passagem do tempo: `-zxsky` (528 quadros em seis tomadas) e `-zxsquall` (336 quadros: chuva, tempestade
com um raio, chuva). Mudança em herói: `-zxhero` nos dois, que salva `<nome>-tarde` (17,8 h) e `<nome>-noite` (23 h);
lido no código, ainda não rodado aqui. Mudança em criatura: a captura dela só salva `<nome>-noite`; para a tarde, uma
`foto` de `-zxponto` às 17,8 h onde ela vive.

**Medida.** `paleta.py` na pasta das fotos (y05 / y50 / y95 e saturação): acha foto estourada, foto afundada no preto
e hora sem cor. `estabilidade.py --qps 24 --trecho INICIO-FIM`, **uma tomada por vez**, porque corte de câmera, de
hora ou de clima conta como salto de luz. No `-zxsky`: `0-95`, `96-191`, `192-287`, `288-383` e `384-479`; de 480 a
527 são a noite e três trocas secas de clima, só para o olho. No `-zxsquall`: `79-166` (o raio cai no 125; 078 e 167
são cortes). O `<nome>.csv` do `-zxsky` traz a luz quadro a quadro, sem depender da câmera. Custo: C8.

**O olho procura,** na folha da matriz (uma linha por mirante): hora em que o primeiro plano vira breu; sombra dura
aparecendo com o sol já posto (18,3 h); faixas no céu ou na neblina; horizonte com recorte; água, vidro ou metal que
não acompanham o céu; chuva que parece uma camada colada na lente; chão molhado igual ao seco; luzes de lampião e
fogueira estourando; cor do poente que não chega aos personagens; degrau visível na troca do dia para a noite.

**Critério provisório.** Em toda foto, y05 acima do preto puro e y95 abaixo do branco puro fora das fontes de luz;
nenhuma hora em que o caminho do herói não se lê; nenhum degrau de luz **dentro de cada tomada** do `-zxsky` (os
cortes entre tomadas não contam); o clarão do raio dentro do limite de C7.

**Base de 23/12/2026:** a matriz, o `-zxsky` e o `-zxsquall` ainda não foram rodados nesta bancada. Só há a folha
`Builds/vis/base/folha-cor-kaya.jpg` (um ponto, 4 horas x 2 climas) [visto]: com chuva, a aurora, o poente e a noite
escurecem o primeiro plano e a estrada de terra perde contraste com o capim; o herói lê pela camisa clara, e a
fogueira e o lampião leem.

**Não enxerga:** a transição entre climas (roteiro aplica o clima de uma vez, já molhado); o giro de câmera; o som. As
110 fotos são muitas: olhe por mirante, e fotografe só os mirantes que a mudança toca.

## C7. Estabilidade da imagem em combate

**O que o dono quer:** numa luta cheia, continuar lendo o herói, o inimigo e o golpe. Nada piscando, nada estourando a
tela, câmera sob controle.

**Captura.** Sequências de quadros seguidos: `-zximpact` (golpes, guarda, guarda perfeita; com `-zxelement`, os quatro
elementos), `-zxduel`, `-ilha -zxrunas`, `-zxsquall` (raio; meça com `--trecho 79-166`). As capturas de criatura
(`-zxgoblin`, `-zxcamp`, `-zxmapinguari -zxparte luta`) dão fotos espaçadas: servem ao olho, não à medida.

**Medida.** `estabilidade.py --qps 24 <quadros>` dá: **clarões por segundo** na tela inteira e na pior de 12 regiões
(par de mudanças opostas de 10% ou mais de luminância; as normas de acessibilidade param em 3 por segundo);
**estalos**, quadros que destoam dos dois vizinhos (efeito que nasce e some num quadro, transparência fora de ordem,
troca seca de modelo); **tremor**, o deslocamento do quadro inteiro em pixels e quantas vezes inverteu; e **salto de
luz**, a maior mudança de luminância média entre dois quadros, e entre quais (corte de câmera também conta).

**O olho procura,** na folha dos estalos (`--saida`) e na folha dos quadros em volta do golpe: clarão branco de tela
cheia; efeito que cobre o herói ou o inimigo no quadro do acerto; partícula que aparece sem nascer; brilho (bloom)
pulsando; contorno do personagem sumindo atrás do efeito; faísca com cor fora da tabela do elemento; chão ou água
piscando sob a luz do golpe; vários efeitos somando até o branco.

**Critério.** Clarões: nunca acima de 3 por segundo; pelo gosto do dono, 1 ou menos fora do quadro do golpe. Estalos:
cada um aberto e explicado (um golpe pode ser um estalo legítimo; uma transparência fora de ordem não). Tremor e salto
de luz: não piorar em relação ao antes.

**Base de 23/12/2026** (`-zximpact`, Kaya: `Builds/vis/base-2/impacto`, 390 quadros = 16,2 s): 0 clarões por segundo
na tela e 1 na pior região, salto de luz de 1,2%, nenhum estalo. O "tremor" (mediana de 4,0 px, 3 inversões) é a
câmera roteirizada passeando. Na folha `folha-impacto.jpg` o herói está sozinho, sem inimigo e sem magia [visto].

**Não enxerga:** a 24 quadros por segundo um efeito de 0,1 s cabe em 2 ou 3 quadros: a sequência prova que ele não
pisca, não que se lê. Luta cheia repetível ainda não tem captura (bancada, seção 11): depende do dono jogando.

## C8. Custo de GPU e memória

**O que o dono quer:** a beleza nova cabe na máquina. Nenhuma mudança visual entra sem saber quanto custou.

**Captura.**
- **Ordem `medir` dos roteiros.** Dos cinco prontos só dois medem: `matriz-luz-clima.txt` (cada mirante às 6,2 h,
  limpo e chuva) e `traco-por-distancia.txt` (a vista `traco-40m`). Os de rosto, cabelo e cor não medem: junte um dos
  dois à bateria, senão a volta fica sem linha de custo. Outra hora ou clima:
  `roteiro.py matriz --mirantes <lista> --horas 23 --climas Clear --saida Builds/vis/<assunto>/<nome>.txt` (o `medir`
  sai na primeira hora da lista).
- **`"bench:-zxbench"`** na bateria: cada mirante e um sobrevoo (`bench.csv`, `bench.txt` e uma foto por mirante).
  **`"grupos:-zxbench -zxcusto"`** é outra captura, não um acréscimo: liga e desliga grupos em três mirantes e só
  grava `custo.csv` (mediana, só processador), sem mirantes nem sobrevoo; pede `--tempo 900`.
  **`bateria.py --gpu`** em qualquer captura: memória de vídeo e uso da GPU.
- **Uma janela do jogo por vez.** A `bateria.py` já roda sozinha a captura com `medir`, `-zxbench` ou `-zxcusto`
  (imprime `medida de custo: sozinha`). As que escrevem custo de outro jeito (`-zxvale`, `-zxqueda`, `-zxlago`,
  `-zxcabelo`, `-zxmoradores`) ela não separa: passe `--paralelo 1`.

**Medida.** `custo.py --antes A --depois B --piso A2 --piso A3`: dois executáveis medidos um logo depois do outro, e o
antigo de novo para o ruído do dia.
- **Leia o tipo antes de comparar.** `medir (mediana)` é mediana do tempo de parede do quadro; `bench (média)` é
  **média** e traz lotes e instâncias da natureza; `custo.csv (mediana, só processador)` não inclui a espera pela
  placa. Não misture tipos.
- **Ruído.** `--piso` é o executável antigo medido de novo, e pode repetir: o ruído de cada medida é o quanto o antes
  e os pisos diferiram hoje, nunca menos de 6%. Sem `--piso` o programa **supõe 25,6%** e escreve "suposto" no veredito:
  é régua, não medida, e o relatório diz isso. Um piso só é uma amostra só: com as três medidas da base, antes 4,96,
  depois 3,95 e piso 4,55 deram "mais barato (ruído 8.3%)" no mesmo executável.
- **Memória de vídeo se compara pelo pico** (`--gpu`): mais de 50 MB para cima sai `MAIS MEMÓRIA`. O código de saída é
  0 mesmo com `MAIS CARO` ou `PIORES QUADROS MAIS LENTOS`: leia os vereditos.

**Critério provisório.** Sem meta oficial. Até o dono fixar uma: a mudança não aumenta a mediana nem o p95 além do
ruído **medido com `--piso`** em nenhuma vista, nem a memória de vídeo em mais de 50 MB no pico; ou o relatório diz
quanto aumentou e o que se ganhou em troca.

**Base de 23/12/2026** (esta máquina, RTX 4070 Ti, 1600 x 900, 10 h, limpo). A vista `traco-40m`, pela ordem `medir`,
deu 3,95 ms de mediana e 11,13 de p95 (Kaya, `Builds/vis/base-2/traco`), 4,55 e 11,75 (Anahí,
`Builds/vis/base/traco-anahi`) e 4,96 e 12,18 (Kaya, `Builds/vis/base/traco-kaya`). Do menor ao maior são 25,6%, com o
mesmo herói nos dois extremos: daí os 25,6% supostos. **Cada uma foi medida com outra janela do jogo aberta junto** (a
bateria daquele dia abria duas); o ruído com uma janela só ainda não foi medido. Memória de vídeo no pico: 1035 a 1050
MB nas 12 capturas de `Builds/vis/base` e `base-2`.

**Não enxerga:** tempo de GPU separado do de CPU, chamadas de desenho, custo por shader (isso é RenderDoc). Esta
máquina é forte: 5 ms aqui não diz como roda numa placa média. Pedido de DLSS, FSR, TAA ou escala de resolução não se
responde daqui: o que existe, o que falta e as opções estão em `references/especialistas/8-desempenho.md`, seção 5.7.

## C9. Antes e depois de cada implementação

**O que o dono quer:** prova de que a mudança fez o que devia e só o que devia.

**Captura.** A mesma bateria no executável antigo (guardado antes do build: ciclo, passo 1), no novo, e no antigo
outra vez para o piso de ruído, com os mesmos nomes de captura e o mesmo `--herois`: o par casa pelo nome do arquivo
(`traco-kaya-traco-25m` não casa com `traco-traco-25m`). Bancada, seção 8.

**Medida.** `comparar.py --antes A --depois B --piso A2 --saida pasta` (a saída não pode ser uma das pastas de
entrada). Por par saem `dif%`, `mudou%`, as duas no piso, `ssim`, `d_luz`, `d_sat`, onde mudou e o veredito: `IGUAL`,
`dentro da variação natural` ou `mudou (por ...)`. O quadro inteiro engana em dois casos. **Figura pequena** (herói a
15 m ou mais, criatura ao longe, um traço) não move as medidas do quadro inteiro: compare só a caixa, com
`--regiao x0,y0,x1,y1`, uma por rodada, e `--filtro` para escolher a foto (a caixa vem no comentário do roteiro).
**Mudança leve no quadro inteiro** (grade de cor, névoa, exposição) não move o `mudou%`: leia `dif%`, `d_luz` e
`d_sat` contra o piso.

**O olho procura,** nos `-lado.jpg` e `-zoom.jpg`: a mudança no lugar esperado; nada mudado fora dele; a mesma melhora
nos dois heróis; nenhuma hora ou clima em que a mudança piorou.

**Critério.** (1) Os pares que deviam mudar saem `mudou`, e a diferença está onde se esperava; se a coisa mudada é
pequena no quadro, vale o veredito da caixa. (2) Os pares que não deviam mudar saem `IGUAL` ou
`dentro da variação natural`; isso só prova que nada mudou quando a coisa ocupa boa parte do quadro. (3) Cada par
`mudou` inesperado é aberto e explicado. (4) O relatório mostra pelo menos um par lado a lado.

**Base de 23/12/2026** (o mesmo executável duas vezes, 13 fotos de traço e contraluz do Kaya: `Builds/vis/aa/a` contra
`Builds/vis/aa/b`): `mudou%` até 0,364, `dif%` até 0,063, `ssim` de 0,996 ou mais. A diferença é fumaça de chaminé,
fogueira e aves [visto], e **sem `--piso` 8 dos 13 pares saem `mudou (por mudou%)`** só por isso: o piso não é
opcional. Com o herói inteiro trocado (foto do Kaya contra a da Anahí, piso do Kaya), o quadro inteiro deu `mudou%` de
0,219 a 15 m (`mudou (por mudou%)`), 0,070 a 25 m e 0,025 a 40 m (as duas `dentro da variação natural`); a caixa do
roteiro deu 42,9, 48,9 e 49,5, as três `mudou`.

**Não enxerga:** gosto. Uma mudança pode passar em tudo e o dono não gostar: mostre a imagem.

## C10. Gesto: intenção, tempo e silhueta

**O que o dono quer:** cada movimento com intenção, peso, energia e personalidade; nada mecânico, nada com a mesma
velocidade do começo ao fim (diretriz de 27/12/2026, `especialistas/9-movimento.md`, 3.1, 3.9 e 3.10).

**Captura.** A sequência do gesto (tabela da seção 6 do especialista 9). Seis fotos por clipe mostram pose, não tempo.

**Medida.** `movimento.py gesto` no CSV do `-zxgait`: quando cada junta começa, vai mais rápido e assenta, `pico/média`
(1 = velocidade constante) e o **leque** (tempo entre a primeira e a última junta). `movimento.py ritmo` em quadros
seguidos de **câmera parada**: pausas e quadro mais rápido. Golpe do jogador: quadros do comando ao contato.

**O olho procura:** preparação que anuncia a ação; pose forte segurada; passagem rápida em arco; passagem do ponto e volta
ao equilíbrio; mãos e arma fora do tronco na silhueta; e, por **leitura cega** (alguém que não sabe o nome do clipe diz a
ação, a intenção e onde está o peso), se a pose lê na distância de jogo.

**Critério provisório.** Leitura cega certa; nenhuma junta principal com `pico/média` abaixo de 1,3; assentamento em leque,
nunca tudo no mesmo quadro; comando do jogador ao contato **igual ao antes**.

**Base de 27/12/2026** (`Builds/vis/movimento/base`, `parar3`, Kaya): assentam entre 0,48 e 0,73 s, leque de 0,25 s;
`pico/média` de 1,7 a 4,8. O trecho acaba antes de o tronco parar.

**Não enxerga:** beleza, personalidade e ritmo ao vivo. A mudança de pose entre dois quadros também conta fundo que anda.

## C11. Marcha e apoio

**O que o dono quer:** peso e propósito no andar e no correr, pé que não escorrega, corpo que não é espelho nem laço.

**Captura.** `-zxgait` (pista plana, 60/s; `-zxtri` junta três vistas) e `-zxstride` (terreno do vale, inversões).
Morador: `-zxatores -zxparte anda`. Troll e outras criaturas: a captura de cada uma.

**Medida.** `movimento.py marcha`: espelho, ciclo, contra, bacia, cabeça, duplo apoio, voo (o `--help` explica cada um).
Escorregão do pé: `Tools/measure_locomotion.py` no CSV do `-zxstride`; morador, `Tools/Moradores/atores_mede.py`.

**O olho procura:** calcanhar antes da ponta; pelve que sobe no apoio e cai na troca; compressão no contato da corrida;
inclinação na partida, na curva e na freada; cabeça quieta; manqueira ou tremor (o exagero da correção do espelho).

**Critério provisório.** O pé não escorrega mais que antes. Bacia sobe e desce em todos os ritmos. Espelho e ciclo só sobem
por escolha, e pouco: 2 a 4% da amplitude é o ponto de partida, a confirmar com o dono.

**Base de 27/12/2026** (`-zxgait`, executável de 26/12 às 23:18; Kaya / Anahí):

| Ritmo | espelho % | ciclo % | bacia, cm | dois pés no chão % | voo % |
|---|---|---|---|---|---|
| andar, 1,6 m/s | 7,9 / 7,5 | 0,0 / 0,1 | 3,7 / 3,9 | 20 / 19 | 0 / 0 |
| 2,0 m/s | 3,4 / 3,0 | 0,1 / 0,1 | 3,4 / 3,3 | 14 / 15 | 0 / 0 |
| 2,4 m/s | 0,9 / 0,2 | 1,1 / 1,1 | **0,8 / 0,8** | 0 / 0 | 24 / 23 |
| trote, 2,8 m/s | 1,3 / 1,4 | 1,1 / 1,0 | 2,8 / 2,9 | 0 / 0 | 27 / 29 |
| correr, 4 m/s | 0,8 / 0,9 | 0,6 / 0,7 | 2,5 / 2,5 | 0 / 0 | 38 / 35 |

Escorregão médio por apoio (`-zxstride`, mm, Kaya / Anahí): andar 0,4 / 0,3; correr na ida, pela estrada, **72 / 73**;
correr na volta 8 / 9; freada do sprint 12 / 21; inversão andando 27 / 28.

O espelho da tabela é a mediana das juntas: andando, os braços diferem 15 a 17% e as pernas 1% (`marcha` mostra junta por
junta). A bacia desce 1,6 cm depois do contato na corrida, e sobe no mesmo tempo em que desce (10 quadros e 10).

Leitura: a marcha é quase espelho e laço perfeitos, a corrida tem menos subida e descida que o andar (pouco peso), os dois heróis andam igual, e a 2,4 m/s o corpo quase não sobe.

**Base de 29/12/2026** (`-zxgait -zxtri`, com as passadas do Mixamo e os braços soltos de `LooseLimbs`; Kaya / Anahí). Tranco da mão: a
maior mudança de velocidade do punho de um quadro para o outro, em m/s, no pior dos dois lados.

| Ritmo | espelho % | bacia, cm | voo % | um balanço difere do outro, % (E, D) | tranco da mão antes | agora |
|---|---|---|---|---|---|---|
| andar, 1,6 / 1,3 m/s | 7,6 / 9,2 | 3,8 / 4,0 | 0 / 2 | 4,6 e 7,0 / 8,7 e 4,3 | 1,75 / 1,02 | 0,55 / 0,63 |
| 2,4 / 2,2 m/s | 13,0 / 12,8 | 13,5 / 13,9 | 14 / 12 | 5,2 e 11,8 / 4,7 e 3,5 | - | - |
| trote, 2,8 / 2,65 m/s | 12,8 / 13,2 | 12,4 / 12,4 | 22 / 15 | 10,5 e 13,7 / 3,6 e 4,0 | 2,08 / 2,90 | 0,83 / 0,60 |
| correr, 4 m/s | 11,5 / 14,1 | 11,8 / 11,6 | 52 / 46 | 5,4 e 4,4 / 11,3 e 5,3 | 2,15 / 4,39 | 1,13 / 0,90 |

A diferença entre balanços era de 0 a 0,6% antes. A bacia de 12 a 14 cm vem da gravação do trote, escolhida pelo dono, não dos braços.
Pé de apoio (`-zxmarchas -zxparte regra`, mediana, m/s): andar 0,004 nos dois; trote 0,021 / 0,034; corrida 0,136 / 0,116.

**Não enxerga:** ladeira, curva e carga (o `-zxgait` é plano e reto); sprint a 7 m/s.

## C12. Vida em repouso e no rosto

**O que o dono quer:** personagem que pensa e sente sem falar, laço que não se percebe, e pausas de verdade (ma). Boca
fechada em repouso; olho antes da cabeça, cabeça antes do corpo.

**Captura.** Morador: `-zxatores -zxparte trabalho,olhos,boca,fala`. Anahí: `-zxrosto -zxparte atuacao,olhar,expressoes`.
Kaya: `-zxkaya -zxparte expressao`, `-zxface -zxeffort`. Criatura: os clipes de repouso da captura dela. **Herói parado por
40 s não tem captura** (bancada, seção 11): conte como não conferido e peça ao dono que fique parado olhando.

**Medida.** `atores_mede.py`: período do laço, osso parado, estalo. Nos heróis, olho.

**O olho procura:** respiração que sobe da barriga ao ombro; troca de perna; gesto raro que combina com o que acabou de
acontecer; imobilidade entre um e outro; assimetria leve; emoção que chega depressa e sai devagar. Defeitos: tique, laço,
olhar de vidro, boca aberta, sorriso colado.

Para uma primeira olhada no herói parado sem código novo: um roteiro de `-zxponto` com a mesma linha `foto` repetida (uma a
cada 25 quadros, mais ou menos) ou `-zxface`, que grava 180 quadros seguidos a 30/s.

**Critério provisório.** Morador: `atores_mede.py` sem falha nova. Herói: em 40 s ninguém aponta a repetição; o gesto de
repouso solta em até 0,15 s ao primeiro toque do controle.

**Base:** heróis sem medida. Pela leitura do código, o repouso é um laço capturado com olhares por cima
(`diagnostico/9-movimento.md`, item 3).

**Não enxerga:** se a personalidade é a certa. Isso é do dono.

## C13. Movimento secundário e mundo vivo

**O que o dono quer:** cabelo e roupa com massa própria; vento que atravessa o campo; um mundo que respira sem o jogador.

**Captura.** `-zxcabelo` (Anahí), `-zxroupa corticeira` numa captura de movimento, `-zxcortina`; mundo: trecho `-andar-` do
`-zxarbusto` (câmera fixa), `-zxfield`, `-zxsquall`, `-zxvale` (aves, borboletas). No `-zxcabelo` a parte `vento` sopra um vento próprio e desliga o do tempo: ela
prova a mecha, não a rajada do vale.

**Medida.** Log do `-zxcabelo` (balanço, quanto entrou no corpo, custo). `movimento.py ritmo --qps 30` com `--regiao` em
capim ou copa, fora do herói: a curva deve ter cheias e calmarias, não uma linha reta. C1 e C8 sempre junto.

**O olho procura:** a rajada andar pelo campo e chegar à copa e ao cabelo na ordem; capim, galho e tronco com tempos
diferentes; um só passar do ponto e assentar; volta à forma modelada sem vento. Defeitos: ventilador, gelatina, tábua,
folha demais, pulso regular, pano dentro do corpo (olhe também pelas costas).

**Critério provisório.** Todo elemento que o ar move lê o vento do lugar (`WindField.At`, `ZxWindOf`) ou `_ZxAirTravel`; nada entra no corpo mais que antes;
C1 não piora; custo dentro do ruído.

**Não enxerga:** a chegada da mesma frente ao capim e ao cabelo no mesmo filme: a conta é uma só (`WindField`, teste
`WindFieldTests`), mas nenhuma captura mostra os dois juntos. Poeira e folha são raras: olhe ampliado, com 4 s de espera no lugar.
