# Anahí, a heroína

A segunda escolha do começo do jogo, desde 23/12/2026. Kaya ou Anahí: a jornada, as falas e as regras são as mesmas; mudam o
corpo, o rosto, o nome e a concordância ("meu filho", "minha filha"). Personagem original e adulta. O dono pediu traços
inspirados em Rei Hino, de *Sailor Moon* (cabelo preto-violeta liso e comprido, olhos violeta, olhar firme); nenhum uniforme,
símbolo ou nome da série entra no jogo.

**Aparência:** dezenove anos, 1,67 m, pele clara, olhos violeta, cabelo preto de brilho violeta até o quadril, com franja e duas
mechas longas à frente dos ombros. Começa com o básico, no padrão do Kaya: camisa de linho cru, calça vermelho-tijolo de barra dobrada
(a cor da flor da corticeira, que dá o nome a ela) e chinelas de couro. O corpo por baixo tem sempre top e short esportivos, pintados na pele:
não são peças e não saem.

## Arquivos do jogo

Em `Zeldexile/Assets/Zeldexile/Resources/Models/Skinned`:

| Arquivo | O que é |
|---|---|
| `anahi.fbx` | Esqueleto de 307 ossos e as malhas `Anahi_Corpo` (203 mil triângulos), `Anahi_Rosto` (17 mil, 54 formas), `Anahi_Olhos`, `Anahi_Cabelo` (60 mil), `Anahi_Camisa`, `Anahi_Calca`, `Anahi_Alpercatas` e `Anahi_Correia` |
| `anahi_repouso.json`, `anahi_rig.json` | Os mesmos formatos do Kaya, com três campos a mais em `anahi_rig.json`: `olhos` (centro e limites do giro), `cadeias` (cabelo) e `colisores` (o que o cabelo não atravessa) |
| `anahi_vaqueiro.*`, `anahi_vq_*_cor.png` | O Couro de vaqueiro no corpo dela, com o cabelo assentado sob o chapéu |
| `anahi_extremos.*`, `anahi_ex_*_cor.png` | As luvas e as botas dos três conjuntos |
| `anahi_*_cor.png` | Corpo, mãos, rosto, olhos, traços (cílios e sobrancelhas), boca, cabelo, roupa, chinelas e correia |

Código, em `Scripts/Runtime/Characters`:

- `HeroModel`: quem é cada herói e as proporções dele contra as do Kaya. Um herói novo começa aqui e em `Domain/Heroes.cs`.
- `KayaBody`, `KayaRig`: montam e vestem os dois; nada foi copiado para ela. No Kaya todas as proporções valem 1.
- `ModelledFace`: o rosto modelado (52 formas com os nomes da ARKit), as pálpebras e os olhos. `HeroExpression` decide o que ela sente; o Kaya continua com o rosto desenhado.
- `HairChains`: o cabelo em cadeias, com inércia, vento, água e colisão.
- `HeroMaterials`: os materiais só dela. `HeroEye.shader` é o olho; `ToonOutlineTextured.shader` ganhou o rosto modelado e as cores do cabelo como propriedades.

Na tela inicial, `ExzelTitle` mostra a página **"Quem vai atravessar o mar?"** e `HeroStage` põe os dois corpos vivos nela. A jornada
guarda quem foi escolhido; uma jornada antiga, sem esse campo, é do Kaya.

## Esqueleto

Os 191 ossos do Kaya, com os mesmos nomes e as mesmas rotações de repouso, nas posições do corpo dela: qualquer clipe serve aos dois.
A mais:

- **Olhos (2):** `LeftEye` e `RightEye`, um globo cada um. Giram até 24 graus para fora, 22 para dentro, 16 para cima e 18 para baixo.
- **Cabelo (114 ossos em 20 cadeias):** nove cadeias nas costas (8 ossos), quatro mechas à frente dos ombros (6 e 7), cinco na franja (2) e duas laterais (3).

**Rosto, 54 formas:** as 52 da ARKit e duas só nossas, `eyeBlinkHalfLeft/Right`. Uma forma anda em linha reta, e a pálpebra precisa rolar por cima do globo: a
meia-piscada empurra a pele para fora no meio do caminho, com o peso `4·b·(1-b)` da piscada `b`. O jogo cuida disso (`ModelledFace.Send`).

## O cabelo

Cada cadeia é simulada no jogo, não animada em clipe: responde a andar, correr, golpear, girar, pular, rolar, planar, nadar, chuva e vento. Vinte cápsulas medidas no corpo dela
seguram o cabelo por fora da cabeça, do tronco e dos braços, e outras cuidam do escudo e do arco guardados. Custa de 0,35 a 0,6 ms por quadro.
Nenhuma cápsula acompanha a camisa: quando os braços sobem, o pano anda centímetros e engolia as mechas da frente. Por isso `HairCloth` calcula a cada quadro onde
estão 65 pontos da camisa (ossos e formas corretivas) e apoia uma esfera por dentro de cada um (`panos` em `anahi_rig.json`). As mechas da frente encostam nas esferas
da frente e do ombro; as de trás, só nas viradas para trás, porque em cima do ombro a esfera brigaria com a cápsula e a mecha tremeria.
A franja tem um limite próprio: levanta e balança, mas não desce abaixo da altura em que foi cortada. Sem isso ela vendava os olhos na corrida e nos golpes.
A malha é fechada, com a inércia nos ossos e a cor nos vértices: vermelho = fio fino, verde = quanta luz chega, azul = crista da mecha.
A textura `anahi_cabelo_cor.png` traz só as pinceladas; quem tinge é o shader, e o brilho violeta só acende nos fios claros (`_HairSheen`, `_HairSheenAt`).
Ela dá a volta na cabeça e desce em metros, então se repete nos dois sentidos: `KayaTextureImport` a importa em modo Repeat (em Clamp, metade do cabelo fica sem fios).
Um casaco afasta o cabelo: o campo `casaco` da peça (5 mm no gibão, medidos) diz quanto. O escudo é o mesmo do Kaya em um corpo mais baixo, e por isso
fica 5,5 cm mais baixo nas costas dela (`medidas.escudo` em `anahi_rig.json`): na altura dele, a borda cortava o cabelo na nuca.
Quando ela saca o escudo, o cabelo não vai com ele: o que o segurava fica onde o escudo estava e some em 0,2 s, e o cabelo cai nas costas. A presilha
da correia (`ShieldHarness.Catch`) é a mesma, mas nela fica com 45% da altura (`ClaspLow`), e um domo segura o cabelo por cima. Confira com
`-zxheroi anahi -zxcrouch -zxtri -zxgolpes espada`, quadros 050 a 070.

## Como foi feita

1. **Conceito e modelos no Meshy** (173 créditos): `Art/Anahi/conceito/A.png` é o desenho aprovado; `Art/Anahi/meshy` tem o corpo, o rosto e a figura vestida.
2. **Corpo no Blender:** a malha final do Kaya (topologia, UV, pesos, zonas, meias-juntas, corretivas) foi levada até a forma do corpo do Meshy.
   Por isso as máscaras de pele escondida, os conjuntos de roupa e os clipes valem para os dois sem adaptação.
3. **O campo** (`an_campo.py`): a mesma passagem Kaya → Anahí serve para qualquer coisa vestida. A roupa básica, o couro, as luvas e as botas passaram por ele.
4. **Cabeça, olhos, boca e formas novas**, a partir do busto do Meshy, com anéis próprios em volta dos olhos e da boca, dentes, língua, cílios e sobrancelhas.
5. **Cabelo** separado da figura vestida do Meshy, limpo, fechado e com mechas próprias à frente.

Refazer: `bash Tools/Anahi/refaz.sh [corpo|cabeca|tinta|cabelo|couro|exporta]` (sem nada, tudo; com a etapa, dali em diante).
`ANAHI_JOGO=<pasta>` exporta para outro lugar. Ele lê os arquivos do Kaya guardados em `Builds/anahi/seguranca-kaya`, não os de `Builds/kaya`.

| Script | O que faz |
|---|---|
| `a10_corpo`, `a20_veste`, `a25_corte` | O corpo, o esqueleto e as roupas básicas no tamanho dela; o corte do pescoço |
| `a30_cabeca`, `a31_formas` | A cabeça, os olhos, a boca e as formas do rosto |
| `a34_uv`, `a35_pinta` | O UV do rosto e todas as texturas (Python comum) |
| `a40_monta` | Junta tudo no esqueleto dela |
| `a49_bruto`, `a50_separa`, `a52_fecha`, `a53_mechas` | O cabelo: ler, separar, fechar; mechas, cadeias, pesos e colisores |
| `a55_panos`, `a55_extrai.cs`, `panos.json` | As esferas sob a camisa: a escolha (Python comum), como tirar as poses do jogo, e o resultado, que o `a60` exporta. Refazer se a camisa mudar |
| `a70_couro` | O couro de vaqueiro, as luvas e as botas |
| `a60_exporta` | `anahi.fbx`, os dois `.json` e as texturas |
| `ve.sh`, `rosto.sh` | Folhas de conferência |

**Não rode os scripts de `Tools/Kaya` para ela:** eles gravam em `Builds/kaya` e por cima dos arquivos do Kaya.

**Um conjunto de roupa novo** é feito primeiro no Kaya; depois entra em `a70_couro.py`. Sem o arquivo dela, a heroína veste a roupa básica, sem erro.

## Conferir no executável

`-zxheroi anahi` vale em qualquer captura do `AGENTS.md` e troca o herói só naquela execução.

| Captura | O que mostra |
|---|---|
| `-zxheroi anahi -zxrosto` | Rosto de perto, cada forma, expressões, olhar e atuação. `-zxparte retrato,formas,expressoes,olhar,atuacao` |
| `-zxheroi anahi -zxcabelo` | O cabelo em cada situação, com o balanço, quanto entrou no corpo e na roupa e o custo no log. Com `-zxperto`, também `<nome>-<situação>-perto.jpg`: peito e cabeça de três lados, onde se vê mecha sumindo na camisa ou franja nos olhos |
| `-zxheroi anahi -zxkaya` | Corpo, roupa, costuras, mãos, pés, couro, luvas e botas, como no Kaya |
| `-zxmenu` | A página de escolha com os dois (`<nome>-escolha-kaya`, `-escolha-anahi`, `-escolha-voltar`) |
