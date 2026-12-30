# Heróis e roupas: padrão de implementação

Leia antes de mexer no corpo, no rosto, no cabelo, nas roupas, luvas, botas ou objetos presos ao corpo de Kaya e Anahí.

## Regras
1. Faça e confira toda mudança com os dois heróis: o código é um só, mas as medidas, as malhas e as texturas são de cada um.
2. Só ponha em `ArmorCatalog` a peça que tem modelo; a que não tem fica `null` em `PieceNames`, porque a captura `-zxitens` falha sem isso.
3. Não renomeie o id do herói, do conjunto nem da peça: estão nas jornadas salvas e nos nomes dos arquivos.
4. Vista e tire roupa pela mochila (`PlayerCharacter`); quem a mostra é `KayaRig.Match`, chamado por `HeroPresenter`. Não ligue nem desligue `Renderer` por fora.
5. Uma peça por lugar (`cabeca`, `tronco`, `pernas`, `maos`, `pes`): vestir uma tira a outra.
6. Exporte a roupa no mesmo esqueleto e no mesmo repouso do corpo dono dela, porque o jogo a pendura nos ossos que já existem, pelo nome.
7. Esconda a pele com `cobre` (zonas inteiras) e `mascara` (ponto a ponto), medidas pela ferramenta; sem isso o corpo fura o pano.
8. Nunca deixe a roupa de baixo aparecer sob outra roupa: ela é só de quem está sem traje por cima.
9. Refaça a arte pelos scripts do dono dela: `Tools/Kaya` para ele, `Tools/Anahi` para ela. Nunca rode os do Kaya para ela.
10. Meça membro e tamanho com `HeroModel.Proportions`; não escreva a medida do Kaya em código que serve aos dois.
11. Ajuste de braço ou objeto que segue o corpo entra depois da pose e antes do desenho; veja a ordem em [movimento-e-animacao](movimento-e-animacao.md).

## Como funciona

### Quem é quem
- `Domain/Heroes.cs`: `Heroes.Kaya` (`kaya`) e `Heroes.Anahi` (`anahi`). `Heroes.Current` é o escolhido; `Heroes.Fit` troca `{moço|moça}` e `{nome}` nos textos.
- `HeroModel` liga o id aos arquivos e às medidas (`HeroModel.Of`, `HeroModel.Current`). `DrawnFace` é verdadeiro só no Kaya.
- `KayaBody` monta o corpo e `KayaRig` o veste **para os dois**. O nome é histórico: não existe uma classe separada para a Anahí.
- Caminho: `CharacterRig.Build` → `SkinnedHero.Build` → `KayaBody.Build` → `KayaRig.Bind`.

### Arquivos (`Resources/Models/Skinned`)
| Arquivo | Conteúdo |
|---|---|
| `<id>.fbx` | corpo, rosto, cabelo e roupa básica, cada peça uma malha |
| `<id>_rig.json` | ossos que seguem outros, encaixes, zonas, corretivos, medidas do corpo (`BodyMeasures`) e as peças básicas |
| `<id>_repouso.json` | pose de repouso dos ossos; dela saem as `HeroModel.Proportions` |
| `<id>_<conjunto>.fbx` e JSON de mesmo nome | as peças de um conjunto |
| `<id>_extremos.fbx` e JSON de mesmo nome | luvas e botas de `vaqueiro`, `basico` e `frio` |
| `anahi_solto.fbx` e JSON de mesmo nome | o outro cabelo dela: malha, ossos `Solto...`, cadeias, colisores e a versão de cada chapéu |
| `<id>_*_cor.png` | texturas |

`Editor/ModelImportSettings.cs` e `Editor/KayaTextureImport.cs` já importam tudo do jeito certo: rig Generic, sem compressão, malha legível, textura de até 4096. Não ajuste importação à mão.

### Esqueleto
65 ossos com nomes do Mixamo (`Hips`, `Spine2`, `LeftForeArm`...) mais ossos de torção, meias juntas e encaixes: 191 no Kaya (1,74 m), 561 na Anahí (1,716 m): 90 do cabelo, 82 de músculo, 196 do rosto e os olhos são só dela. 1 unidade = 1 m, frente = +Z, direita = +X.

`KayaRig` (ordem 1200) calcula torções, meias juntas, formas corretivas e, na Anahí, os músculos (`BodyMuscles`) depois da pose. Nunca anime esses ossos direto.

**Ossos finos da Anahí** (`Tools/Anahi/a58_ossos.py` calcula, `an_ossos.py` põe em toda exportação dela):
- Cada um é filho do osso de quem toma peso, só desliza e nunca gira. Parado no lugar, a malha é a de antes, ponto por ponto.
- Músculo (`LeftArmBiceps`, `RightLegCalfIn`...): ouve sinais de 0 a 1 medidos da pose (`BodySign`: cotovelo, joelho, braço alto, pé em ponta, respiração...). Vale para qualquer clipe, sem nada a gravar.
- Rosto (`FaceLidL02`, `FaceLipUpC`, `FaceChin`...): `ModelledFace` os move junto com as formas. A forma na malha é só o que os ossos não fazem: **quem ler a malha soma os dois**.
- Nome novo não leva `Arm`, `Leg`, `Hand` nem `Knee` fora do membro: o código separa o corpo pelo nome.

### Encaixes
`KayaRig.Socket("Encaixe_...")` devolve um osso que segue o corpo, ou nulo. Há 27; o campo `uso` do `<id>_rig.json` diz para que serve cada um.

| Osso | Encaixes |
|---|---|
| Cabeça e pescoço | `Encaixe_Cabeca`, `Encaixe_Rosto`, `Encaixe_OrelhaE`, `Encaixe_OrelhaD`, `Encaixe_Pescoco` |
| Peito e costas | `Encaixe_Peito`, `Encaixe_Costas`, `Encaixe_CostasE`, `Encaixe_CostasD` |
| Ombro e braço | `Encaixe_OmbroE`, `Encaixe_AntebracoE`, `Encaixe_PulsoE`, `Encaixe_MaoE` e os de final `D` |
| Quadril | `Encaixe_Cintura`, `Encaixe_CinturaTras`, `Encaixe_QuadrilE`, `Encaixe_QuadrilD` |
| Perna | `Encaixe_CoxaE`, `Encaixe_JoelhoE`, `Encaixe_TornozeloE` e os de final `D` |

### Vestir
1. `HeroPresenter` chama `KayaRig.Match` com as cinco peças a cada quadro; se nada mudou, volta na hora.
2. `KayaBody.Garment` escolhe a malha do conjunto pelo lugar. Sem peça: tronco e pernas nus com a roupa de baixo; pés com `alpercatas`. A `velha`, ou conjunto sem modelo naquele lugar: `camisa_de_linho` ou `calca_de_algodao`.
3. `KayaRig.Hang` pendura as malhas do conjunto na primeira vez, e cria só ossos de saia que faltem. Os corpos base dos moradores vestem o mesmo arquivo ([personagens-humanos](personagens-humanos.md)): roupa nova não pode ter peso nos ossos `Cabelo...`, e entra na captura `-zxcorpobase -zxparte roupa`.
4. `KayaRig.Refresh` soma o que está vestido: pele escondida, sola, salto, folgas e a textura da pele.

Campos de cada peça no JSON (classe `KayaBody.Piece`):

| Campo | Efeito |
|---|---|
| `id`, `malha`, `lugar`, `materiais` | `<conjunto>_<peça>`, objeto do FBX, lugar, texturas do maior submesh para o menor |
| `cobre`, `mascara`, `mascara_lado` | zonas inteiras escondidas; bits no UV da pele, 4096 de lado |
| `recuo` | a pele recua até 4 cm sob o pano (1 camisa, 2 calça) |
| `formas_de` | segue as formas corretivas dessa malha |
| `versao_de` com `com` | toma o lugar de outra peça enquanto a de `com` está vestida (`a+b` exige as duas) |
| `inteiro` | macacão: esconde as peças de tronco de outro arquivo |
| `par` | malha dos dois pés ou das duas mãos, para o ícone e o chão |
| `sola`, `salto` | altura da sola (m) e giro do salto alto (graus), aplicados por `HeelLift` |
| `braco`, `costas`, `casaco` | sobra em m sobre antebraço, costas e corpo: escudo, correia e cabelo dão lugar |
| `prende` | no cabelo de um chapéu: que parte do rabo de cavalo, a partir do elástico, o chapéu segura parada (0 a 1) |
| `saia` | prefixo dos ossos que balançam |
| `fecha` | `cima`, `baixo` ou `tudo`: qual textura de pele vai por baixo. Só a Anahí tem essas texturas |
| `tinta` | cor que multiplica a segunda textura |

### Conjuntos
`ArmorSlot` está na ordem `Head`, `Body`, `Legs`, `Hands`, `Feet`; nomes e preços seguem essa ordem.

| Id | Peças | Heróis |
|---|---|---|
| `velha` | camisa, calça e botinas do começo; usa as malhas básicas | os dois |
| `basico`, `frio` | luvas e botas | os dois |
| `vaqueiro`, `corticeira`, `jacaranda` | as cinco | os dois |
| `araraazul` | macacão, jaqueta, luvas, botas de salto | só Anahí |

**Macacão**: `jumpsuit: ArmorSlot.Legs` no catálogo diz que a peça das pernas é inteira. Ela se veste no lugar do tronco e fecha o das pernas (`ArmorPiece.Place`, `ArmorPiece.Covers`); no JSON, `inteiro` é o que esconde a malha de baixo.

### O que balança
- **Saia, abas, cauda**: `PetalSkirt` (1203) move colunas de ossos `<prefixo>NN_J` (coluna e junta). Prefixos: `Saia`, `Pregas`, `Abas`, `Capa`, `Casaco`. A jaqueta aberta (`Capa`) cede também à calça vestida e às mãos: `PetalSkirt.Coat.cs` e `BodyClearance`.
- **Mão contra a roupa**: `BodyOutline` mede a malha do que está vestido e `BodyClearance` abre o braço só o que falta. Roupa nova já nasce protegida, sem número nem cápsula à mão; pano com ossos próprios fica de fora, porque é ele que cede.
- **Pé dela no calçado**: `SoleFit` lê na malha onde ficam o salto e a frente da sola e põe os dois no chão. Calçado novo só declara `salto` se o pé não vier já dobrado no modelo.
- **Cabelo dela**: `HairChains` (1205), as cadeias (12: seis do rabo de cavalo, duas das têmporas, quatro da franja) e 20 colisores declarados no `anahi_rig.json`, com `HairSim` e `HairCloth`. O `lugar` da cadeia diz a regra: `rabo` (`HairSim.Place.Tail`) nasce preso no elástico, balança com o movimento dela e, sob um chapéu, só abaixo da aba. **O vento não levanta o cabelo dela** (regra do dono): `TailWind` deixa passar 12% do vento do tempo, e o ar do deslocamento chega inteiro. **Dele**: `KayaHair` (1205), oito mechas.
- **Um cabelo de cada vez**: `Hairstyles` (Domain) lista os penteados de cada herói; o primeiro vem no corpo, os outros têm arquivo próprio (`File`). `KayaRig.WearHair` pendura o arquivo na primeira vez (uns 25 ms, na pose de repouso, sem mexer nela) e troca malha, versões de chapéu e `HairChains`; só o cabelo à vista se move. Leia `KayaRig.Hair`, nunca `GetComponent<HairChains>()`: há um por penteado. O solto deixa passar 25% do vento (`HairChains.Weighs`).
- O cabelo se assenta com roupa por troca de malha (`versao_de`), não por número no código.

### Rosto
`HeroExpression` (1210) decide humor, piscada, olhar e boca. No Kaya o rosto é desenhado pelo shader (`KayaFace.cginc`) e só o osso `Jaw` mexe; na Anahí são formas ARKit, 196 ossos `Face...` e os dos olhos (`ModelledFace`). Para pedir uma expressão, `HeroExpression.Feel`.

### Materiais
`KayaBody.MaterialOf` cria um material por textura com o shader `ToonOutlineTextured` e o guarda por herói. O tratamento sai do **nome da textura**: pele, cabelo, mãos e pano puxam a sombra em medidas diferentes. O rosto, os olhos e o cabelo dela passam por `HeroMaterials.Of`.

A lista de prefixos `_vq_`, `_ex_`, `_co_`, `_ja_` liga `_OutlineMask`, a máscara de contorno pintada na cor do vértice. Prefixo novo com essa máscara precisa entrar nela.

A largura do contorno é uma só para corpo, cabelo, roupa e arma (`ZxHeroLine`, em `HeroLine.cginc`: afina com a distância mais devagar que a figura e é a mesma fração da tela em qualquer resolução). O rosto leva 0,72 dela, por `_LineShare` (`HeroMaterials.FaceLine`). Não ponha largura em pixel nem outra conta em peça nova.

Traço e sombra dos heróis são duas funções separadas de `HeroMaterials`, chamadas por `KayaBody.MaterialOf` em toda peça: tirar uma chamada devolve só aquela metade.

- `DrawLine`: o traço pesa embaixo das formas e afina em cima (`_LinePress`), mais leve no rosto e nas mechas.
- `DrawShade`: segue a imagem de referência do dono para a Anahí. Dois tons chapados com borda cortada (`_BandSoftness`, `_ShadeCut`; no rosto e na pele do Kaya o corte é menor, porque o sol rasante rasga a sombra na bochecha dele), pele e pano em sombra quentes de dia (`_ShadeWarm`; cede na chuva, à noite e em lugar fechado), fio de sol na borda contra a luz (`_SunThread`) e brilho do cabelo em recortes (`_HairSheenCut`).
- **Nenhuma sombra é desenhada no pescoço**: a que havia sob o queixo saiu em 29/12/2026, porque ficava presa à cabeça e, com o cabelo preso, parecia mancha. Quem escurece ali é o sol. O quarto UV do cabelo guarda `_Lift`; não use esse canal para outra coisa.
- **Cabelo de traço** (`_HairDrawn`, só na Anahí; no Kaya vale 0): cada fio é uma cor chapada, com a crista mais clara (`_HairCrest`) e uma linha escura entre os fios (`_HairLine`), de borda cortada. O relevo vem da malha (azul da cor de vértice; `fio`, no `a53_rabo.py`), não de textura. O solto é uma massa só, sem fio modelado: usa as mesmas tintas com os fios da textura mais marcados (`HeroMaterials.Loose`, `_HairStrokes.w`). Sem brilho (`_HairSheen` apagado), por pedido do dono.

Todos valem 0 por padrão no shader: material que não passa por essas funções não muda. Mudou um número da pele? Ele vale para rosto e corpo juntos, senão aparece um anel no pescoço.

### Ferramentas
| O que refazer | Comando |
|---|---|
| Kaya inteiro | `bash Tools/Kaya/refaz.sh [etapa]`, depois `vq_refaz.sh`, por último `ex_refaz.sh` |
| Anahí inteira | `bash Tools/Anahi/refaz.sh [corpo\|cabeca\|tinta\|cabelo\|couro\|exporta]` |
| Couro, luvas e botas dela | etapa `couro` (`a70_couro.py` leva as peças do Kaya para o corpo dela) |
| Corticeira, Jacarandá | `corticeira/refaz.sh` e `jacaranda/refaz.sh` na pasta de cada herói |
| Arara-azul | `Tools/Anahi/arara/refaz.sh` (`--so-exporta` só exporta) |

As peças nascem de `Builds/kaya/k53.blend` e `Builds/anahi/a53.blend`. `an_porte.py` alonga a Anahí na exportação, corpo e roupas juntos: quem mudar um número lá exporta tudo de novo, na ordem escrita no começo dele.

## Receitas

### Acrescentar um conjunto para os dois heróis
Imite a Corticeira (peça própria para cada um) ou o vaqueiro (feito no Kaya e levado a ela por `a70_couro.py`).
1. Escolha o id e dois caracteres de prefixo de textura. Exemplo: `corticeira`, `_co_`.
2. Modele em `Tools/Anahi/<conjunto>` e `Tools/Kaya/<conjunto>`: modelo, pintura, exportação e um `refaz.sh`. Os do Kaya leem trechos dos dela (`cor_modelo.py`): mudou o dela, refaça o dele.
3. Exporte `<id>_<conjunto>.fbx` e `<id>_<conjunto>.json` para cada herói, com `lugar`, `cobre`, `mascara` e os outros campos.
4. Na peça que fecha o corpo dela, ponha `fecha`; na dele, não.
5. Acrescente a definição em `Domain/Armor.cs` e em `ArmorCatalog.All`. Nome que muda com o herói vai entre chaves.
6. Se a malha traz máscara de contorno, acrescente o prefixo em `KayaBody.MaterialOf`.
7. Para o F8 dar o conjunto inteiro por um nome, acrescente-o em `DevConsole`. Peça solta já funciona, por `ItemDirectory`.
8. Escreva o teste, como `CoralTreeOutfitTests`, e confira como manda a seção Conferir.

### Acrescentar uma peça a um conjunto que existe
1. Modele, pinte e exporte no mesmo FBX e JSON do conjunto (luva ou bota de couro: `CONJUNTOS` em `ex_comum.py`, desenho em `ex_luvas.py` ou `ex_botas.py`).
2. Faça a versão da Anahí na mesma tarefa.
3. Troque o `null` da posição dela em `PieceNames` pelo nome, e ponha o preço.
4. Se o cabelo ou a correia não couber, exporte outra malha com `versao_de` e `com`. Exemplo: `vaqueiro_cabelo`.

Peça da roupa básica é outro caminho: [Roupa nova](../Personagem-Kaya.md#roupa-nova).

### Acrescentar um traje só dela
Imite `araraazul`.
1. Ferramentas e arquivos só em `Tools/Anahi/<conjunto>` e `anahi_<conjunto>`.
2. Definição no `ArmorCatalog`; se for macacão, `jumpsuit`, e `inteiro` no JSON.
3. Acrescente o conjunto a `ItemDirectory.OnlyFor`, que devolve `Heroes.Anahi`.
4. Teste como `BlueMacawOutfitTests`, inclusive o Kaya vestindo o traje (ele fica com a roupa básica).

### Acrescentar ou mudar um músculo da Anahí
1. Mude a tabela `LADO` ou `MEIO` de `Tools/Anahi/a58_ossos.py`: lugar, alcance e quantos milímetros anda em cada sinal. Sinal novo entra também em `BodySign` e em `BodyMuscles.Hear`.
2. `bash Tools/Anahi/refaz.sh ossos` (segue até exportar para o jogo; com `so` no fim, para antes) e, para a roupa acompanhar, os `refaz.sh` da corticeira, do jacarandá e da arara (`--so-exporta`). Mudou só quanto anda: basta copiar `musculos` de `ossos.json` para `anahi_rig.json`, a malha não muda.
3. Roupa nova não pede nada: `an_porte.aplica` reparte o peso dela sozinho, desde que o exportador a chame.
4. Teste: `AnahiBonesTests`. `-zxsemmusculos` em qualquer captura deixa os músculos em repouso, para comparar.

### Trocar o cabelo da Anahí
Os dois cabelos convivem no jogo e a Chiquinha os troca ([moradores](moradores-dialogos-e-missoes.md)). O rabo (`a53_rabo.py`) vai no corpo; o solto (`a53_solta.py`), em `anahi_solto.fbx`, juntado por `a62_solto.py` a partir de `Builds/anahi/cabelo-solto/jogo`. Não apague essa pasta, a receita nem `Art/Meshy/anahi_cabelo`.

**Penteado novo**: malha e cadeias com prefixo de osso próprio; as versões de cada chapéu e jaqueta; um arquivo como o do `a62_solto.py`; o prefixo aceito em `KayaRig.Graft`; uma linha em `Hairstyles`, com id que nunca muda. A escolha, a jornada e o inventário o leem sozinhos. **Chapéu, diadema ou jaqueta novos** precisam da versão para cada penteado. Confira com `-zxpente` e `-zxpenteado <id>` em qualquer captura.
1. `bash Tools/Anahi/refaz.sh cabelo` faz o rabo; com `ANAHI_CABELO=solta` na frente, o solto. Segue até o couro e a exportação.
2. Rode os `refaz.sh` da corticeira, do jacarandá e da arara (`--so-exporta`): diadema, chapéu e jaqueta seguem o cabelo.
3. O cabelo de cada chapéu sai de `an_chapeu.py`: recolhe o que cabe na copa, corta o arco do rabo e grava `prende`. Chapéu novo chama `an_chapeu.guarda`; aba curta demais junta o rabo na nuca sozinha.
4. Cabelo novo: imite `a53_rabo.py` e escolha para cada cadeia um `lugar` que exista em `HairSim.Add`. Copiar modelos antigos tiraria os ossos.
5. `HairChainTests` e `BlueMacawOutfitTests` esperam o rabo; `HairstyleTests` e `HairstyleSwitchTests` guardam a troca.
6. Não reduza a malha para poupar quadro: com 85 mil triângulos os fios sumiram e o dono estranhou. `a53_rabo_reduz.py` deixa 374 mil e mede o relevo no modelo inteiro.
7. Mechas do rabo: `CAMADAS` em `a53_rabo.py` (quantas, onde nascem e acabam, raio, giro, colunas, largura). "Dividir" ou "mais camadas", para o dono, é na vertical, para parecer ter mais fios; o comprimento fica o do modelo. Nenhum fio cai sobre a orelha. A luz da cabeça se mede sem o rabo, senão ele deixa mancha pintada na nuca.

### Acrescentar uma saia ou aba que balança
1. Pese o pano em colunas de ossos `<prefixo>NN_J` filhas de `Hips`, com pelo menos duas juntas cada.
2. Use um dos cinco prefixos; prefixo novo entra em `PetalSkirt.Kinds`, senão `KayaRig.Graft` recusa o osso.
3. Se o arquivo leva ossos de mais de uma saia, diga em `saia` qual é a da peça.
4. Confira com `-zxroupa`: o log traz a linha `[saia]` com o custo e as juntas que passaram do limite.

### Prender um objeto rígido ao corpo
1. Pegue o encaixe com `KayaRig.Socket` e trate o nulo.
2. Crie a malha como filha dele. `TravelGear.Piece` faz isso com o material dos equipamentos; `KayaBody.FitGear` é o exemplo de medir a posição pelo encaixe.
3. Se o objeto precisa dar lugar à roupa grossa, leia `KayaRig.SleeveBulk`, `KayaRig.BackBulk` ou `KayaRig.CoatBulk`.
4. Arma de duas mãos vai nas costas (`WeaponDefinition.OnBack`), nunca na cintura.

## Não faça
- Não copie uma peça do Kaya para o arquivo dela: o corpo é outro. O caminho é `a70_couro.py` ou modelo próprio.
- Não ponha `fecha` em peça do Kaya: ele não tem as texturas `_corpo_lisa_cor`, `_corpo_semcima_cor` e `_corpo_sembaixo_cor`.
- Não conserte pele furando o pano aumentando a roupa no jogo: refaça `cobre`, `mascara` ou o recuo na ferramenta.
- Não mexa em `heroi_meshy`, `HeroAnatomy` nem `HeroLocks` para mudar o herói: são do modelo antigo. `heroi_anime` só empresta espada, escudo e arco.
- Não siga [Personagem-Aventureiro](../Personagem-Aventureiro.md) nem [Personagem-NPR](../Personagem-NPR.md): descrevem heróis anteriores.
- Não crie roupa dividindo espaço com outra no mesmo lugar: use `versao_de`.

## Conferir
- Testes: `KayaTests`, `KayaOutfitTests`, `KayaExtremesTests`, `KayaSkinTests`, `HairChainTests`, `HeroExpressionTests`, `ModelledFaceTests`, `AnahiBonesTests`, `HeroGripTests`, `ModelImportTests`, `ItemDirectoryTests` e o do conjunto (`CoralTreeOutfitTests`, `JacarandaOutfitTests`, `BlueMacawOutfitTests`).
- `-zxkaya` (partes `roupa`, `couro`, `extremos`, `costuras`, `encaixes`): pele no meio do pano, buraco no corpo, osso ou textura que falta.
- `-zxroupa <conjunto>` com `-zxcorpo -zxcorposet poses`, `-zxwalk`, `-zxjeito` e `-zxcrouch -zxtri -zxgolpes espada`: axila, virilha e joelho nas poses extremas, saia contra a coxa, bainha contra a aba.
- Nela, também `-zxheroi anahi -zxcabelo` com `-zxperto` e `-zxcostas` (cabelo dentro da roupa) e `-zxrosto`.
- `-zxheroi anahi -zxjaqueta` (`-zxcalca <conjunto>`): jaqueta aberta contra as mãos e contra cada calça. Calça nova da Anahí passa por ela.
- `-zxfolga` (mão dentro do corpo ou da roupa, cada traje) e, com `-zxheroi anahi`, `-zxcalcado` (sola no chão, cada calçado).
- `-zxitens` e `-zxequip`: ícone, nome e lugar da peça. Item novo refaz o catálogo no build: procure `[itens] documento atualizado` no log do build.
- Olhe de perto e à distância de jogo; roupa que parecia certa de perto já sumiu na cor da pele a 20 m.

## Em aberto
- O prefixo das texturas da Arara-azul (`anahi_ar_*`) não está na lista de `_OutlineMask` em `KayaBody.MaterialOf`. Não há registro dizendo se é de propósito.
- [Personagem-Anahi](../Personagem-Anahi.md) fala de um campo `pele` que escolhe a textura do corpo. O código de hoje usa `fecha`.
- [Personagem-Kaya](../Personagem-Kaya.md) diz que conjunto sem modelo continua com a roupa básica. A regra mais nova é não pôr no jogo peça sem modelo; fora a `velha`, que é a própria roupa básica, isso hoje só acontece no Kaya com a Arara-azul.
- O id da peça de tronco e de pernas varia (`gibao`, `peitoral`, `jaqueta`; `perneira`, `calca`, `macacao`). O jogo as acha pelo `lugar`.
- O corpo antigo (`heroi_meshy`) continua no código e em testes.
