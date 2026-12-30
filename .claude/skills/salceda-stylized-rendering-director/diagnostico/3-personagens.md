# Diagnóstico 3: personagens, 23/12/2026

> Foto tirada por leitura de código; confirme na captura antes de agir; risque o item quando resolver.

Evidência: [leitura] lido no código ou no documento; [conta] calculado dos números lidos; [suspeita] só a captura confirma; [visto] visto numa imagem que já existia em `Builds/` (fora do git; pode ter sido limpa); [medido] número tirado em 23/12/2026 de uma imagem com `paleta.py` (foto e caixa em `references/especialistas/3-personagens.md`, seção 2) ou de uma rodada do executável. Caminhos: `SH/` = `Zeldexile/Assets/Zeldexile/Resources/Shaders/`, `RT/` = `Zeldexile/Assets/Zeldexile/Scripts/Runtime/`, `DM/` = `Zeldexile/Assets/Zeldexile/Scripts/Domain/`, `TS/` = `Zeldexile/Assets/Zeldexile/Tests/PlayMode/`. Números de linha não são citados: procure pelo símbolo.
As receitas (R1, K1, T1, V1, E1, M1...) são as de `references/especialistas/3-personagens.md`, seção 5; receita de outro arquivo vem com o nome dele. Os comandos completos de medida e de geração de roteiro estão na seção 6 de lá, e a gramática dos roteiros em `references/bancada.md`. "Rodar" quer dizer, da raiz do repositório: `python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes --herois kaya,anahi "nome:bandeiras"`.
A numeração de 1 a 17 não muda (outros arquivos citam os itens 7, 12 e 13). Os itens 18 a 21 entraram na revisão da noite de 23/12/2026: são faltas de captura e de critério, não defeitos vistos.

## Deficiências (1 a 17, da mais grave para a menos; 18 a 21, faltas)

1. **RESOLVIDO EM PARTE em 29/12/2026** (`_SunThread` e `_HairSheenCut`, pela referência do dono; faltam a borda larga nas mechas e a prova em movimento). **O que é:** cabelo contra a luz não tem tratamento. O anel e o brilho do cabelo são somados ao albedo e dependem só da câmera; com o sol atrás sobra `albedo × tinta × ambiente` mais um rim de cerca de 3% da cor do horizonte [leitura, conta].
   - **Evidência:** [visto] `Builds/vis/base/folha-contraluz-kaya.jpg` e `folha-contraluz-anahi.jpg` (17 h, sol atrás): nos dois o cabelo é massa escura com as linhas das mechas e sem borda de luz; a 5,35 m (plano `5m`), contra as árvores do pomar e a serra (nenhuma foto da base põe a cabeça contra o céu: isso é o plano `ceu`, ainda sem foto), a cabeça do Kaya é um ponto escuro; a camisa na sombra, ao lado, sai lilás bem clara. [medido] largura da faixa de luminância do cabelo (y95 − y05) no plano `perto`: 0,04 a 0,11 na contraluz contra 0,16 a 0,18 na foto `controle` (sol de frente), nos dois heróis.
   - **Onde:** `HeroHair` e o rim em `LightingToonTextured` (`SH/ToonOutlineTextured.shader`); `_RimStrength 0,06` em `KayaBody.MaterialOf` e `HeroMaterials.Hair`. **Checagem:** C4 (e C6 ao anoitecer).
   - **Confirmar:** rodar `-zxponto roteiros/cabelo-contraluz.txt`; comparar `frente` e `costas` com `controle` nos planos `perto`, `5m` e `ceu` (o `ceu` ainda não tem foto); `paleta.py` com uma caixa no cabelo e outra no fundo. Não use `-zxcabelo`: ela prende a luz à lente (`HairCapture`).
   - **Correção:** K1, com a técnica da receita R8 de `2-shaders.md`; K4 se a borda tiver de ter largura fixa em pixels. **Tamanho:** média. **Depende do dono:** sim (pergunta 4).

2. **O que é:** a sombra do cabelo cai no rosto em duas durezas. Dentro do rosto quem decide é o mapa de sombras, e o degrau `unsure` vai de ±0,10 (luz de frente) a ±0,38 (luz rasante) [leitura].
   - **Evidência:** [visto] `Builds/vis/base-3/rosto-kaya/` (8 h, enquadramento corrigido): cunha de sombra de borda dura na bochecha a 045; a 270, manchas de borda macia na bochecha e no pescoço ao lado de uma faixa de borda dura; a 315, mancha cinza de borda macia entre o olho e o nariz. `Builds/vis/base-3/folha-rosto-anahi.jpg`: a 090, cunha de luz ao lado do nariz dentro da metade em sombra; a 270, faixa clara de borda dura descendo pela bochecha. Se parte disso é sombra de nuvem, não deu para separar [suspeita].
   - **Onde:** `unsure` e `shadow` em `LightingToonTextured`; passe `ShadowCaster` e `_ShadowPull` do cabelo (3 mm). **Checagem:** C3.
   - **Confirmar:** rodar `-zxponto roteiros/rosto-volta-da-luz.txt`; quadros 045, 270 e 315 em folha de perto (`folha.py` com `--recorte`).
   - **Correção:** R6. **Tamanho:** pequena a média. **Depende do dono:** sim (pergunta 3).

3. **O que é:** com o sol alto, o rosto da Anahí entra inteiro na sombra; o do Kaya pode manchar. O sol passa pelo zênite ao meio-dia (`AtmosphereController.Apply`, `Quaternion.Euler(angle, -60f, 0f)`) [leitura].
   - **Evidência:** [conta] no oval de `ZxFaceNormal`, luz a pino só acende a partir de uns 2 cm acima dos olhos, onde está a franja; às 11 h e às 13 h (sol a 75°), na linha do meio do rosto, os olhos acendem se ela estiver virada até uns 80° do sol, a boca até uns 50° e o queixo só entre uns 15° e 25° (oval puro, `_half 0,066` e `_chin 0,10` de `ModelledFace`, rosto tratado como plano). [visto] `Builds/vis/base-3/rosto-anahi/`, quadros 000 e 045 (8 h): rosto aceso e chapado, sem sombra de nariz nem de maçã; só o queixo sombreia o pescoço. [medido] o y50 do miolo do rosto dela vai de 0,80 (045) a 0,51 (090) sem posição intermediária; o do Kaya passa por 0,39. Kaya: fora das duas zonas alisadas (`calma` em `Tools/Kaya/k53_exporta.py`) a faixa de ~7° corre sobre a normal da malha, e nariz, maçãs e testa podem soltar ilhas [suspeita]. Nenhuma captura existente mostra o meio-dia.
   - **Onde:** `ZxFaceNormal` e `_FaceCalm` (`SH/HeroHead.cginc`); `calma` no exportador do Kaya. **Checagem:** C3.
   - **Confirmar:** gerar a volta das 11 h e a das 12 h com `roteiro.py rosto` e rodar com `-zxponto <arquivo>`, nos dois heróis.
   - **Correção:** R3; R1 ou R2 se o Kaya manchar; R4 (mapa de limiar, receita R10 de `2-shaders.md`) só se o dono quiser sombra desenhada. **Tamanho:** pequena (R3) a média (R1, R2); grande (R4). **Depende do dono:** sim (pergunta 3).

4. **RESOLVIDO para os heróis em 29/12/2026** (`HeroLine.cginc`). **O que é:** o traço do herói tem piso (1,2 px) e teto (3 px) em pixels crus, sem escala pela altura da tela; de longe a tinta engole a figura, e a regra é outra no morador.
   - **Evidência:** [leitura] `clamp(_OutlineWidth * _ScreenParams.y * abs(UNITY_MATRIX_P[1][1]) * 0.5 / w, _OutlineMinPx, _OutlineMaxPx)`, sem dividir por 1080. [conta] na janela padrão (1600×900) o herói à distância de jogo já está no piso; a fração da altura que o traço ocupa cai com a janela onde o piso age (0,133% a 900, 0,056% a 2160) e onde o teto age (0,333% e 0,139%); de 1080 para 2160 ela só chega à metade de 12,5 m em diante e de 2,5 m para dentro. A 12 m, a 1080p: herói 1,2 px, morador perto de 0,2 px; o do morador é tingido pelo albedo e some de longe, o do herói é preto e nunca some. [visto] `Builds/vis/base/traco-kaya-15-40-marcado.jpg`: a 40 m a figura tem uns 37 px, a cabeça é um ponto escuro e o corpo fica cercado de tinta. [medido] na base de 23/12/2026 (`references/rubrica.md`, C2) a tinta vai de 4% a 19% da caixa entre 3 e 40 m.
   - **Onde:** passe `OUTLINE` de `SH/ToonOutlineTextured.shader` (ramo sem `ZX_HERO`) e de `SH/Villager.shader`. **Checagem:** C2 (dono: `2-shaders.md`), C7.
   - **Confirmar:** rodar `-zxponto roteiros/traco-por-distancia.txt` com `--janela 1600x900`, `--janela 1920x1080` e a maior que o monitor abrir; com `contorno.py`, ler a mediana dividida pela altura na foto de 3 m (critério: menos de 25% de variação) e o `traco_pct` na de 15 m, onde o piso age. 900 contra 1080 não acusa, e com 1440 de altura só a foto de 15 m acusa [conta].
   - **Correção:** T1 a T4, pela lei única da receita R4 de `2-shaders.md`. **Tamanho:** pequena (T1) a média (T2, T3, T4). **Depende do dono:** sim (pergunta 1).

5. **O que é:** três regimes de sombra no rosto convivem. Passagem de ~7° e sombra recortada nos heróis; ~33° e véu nos moradores; costura quente só nos moradores. Numa conversa o herói está a um passo do morador, sob a mesma luz.
   - **Evidência:** [leitura, conta] no morador, `cast = lerp(smoothstep(0.4, 0.6, atten), 0.50 + 0.50 * smoothstep(0.08, 0.92, atten), skin * 0.9)`: na pele em sombra total sobram 45% da luz direta (0,45, não 0,5: o segundo termo sozinho não é o que o shader usa). [visto] `Builds/moradores/_camera_conversa.jpg`: nove retratos de conversa com passagem macia e quente no rosto; não há herói no quadro para comparar.
   - **Onde:** `LightingToonTextured`, `LightingPerson` (`SH/Villager.shader`). **Checagem:** C3, C5.
   - **Confirmar:** os quadros `-chega-12` de `-zxmoradores -zxparte retratos,retratos-tarde`, em que a lente ainda vem de trás do herói [suspeita]; ou um roteiro no posto de um morador (item 21), com o herói posto ao lado.
   - **Correção:** R5. **Tamanho:** média. **Depende do dono:** sim (pergunta 2).

6. **O que é:** a medição do traço e da luz ficou órfã dos heróis atuais.
   - **Evidência:** [medido] `-zxshot <png> -zxink` rodada em 23/12/2026: código 1, nenhuma imagem e "Ink capture requires the valley hero, its camera and the probe shader." no log (`Builds/vis/base-3/tinta/tinta.log`). [leitura] `InkCapture` exige `HeroLocks`, e `HeroLocks.Fit` só é chamado para `heroi_meshy` em `SkinnedHero`; `TS/HeroInkTests.cs` e `TS/HeroSkinTests.cs` são do herói antigo; `-zxkaya`, `-zxcabelo`, `-zxcorpo` e `-zxmaos` desenham numa textura sem MSAA (a `-zxrosto`, com 4 amostras) e com a luz presa à lente: não servem para medir traço nem para julgar serrilha.
   - **Onde:** `RT/Gameplay/InkCapture.cs`, `SH/HeroLightProbe.shader`. **Checagem:** C2, C3, C9.
   - **Confirmar:** já confirmado; o substituto de hoje é o roteiro de traço com `contorno.py` (item 4).
   - **Correção:** tirar a dependência de `HeroLocks` (a sonda usa degrau fixo de 0,4 a 0,6, não o `unsure` da superfície). É código de captura: proponha ao dono. **Tamanho:** média. **Depende do dono:** sim, para mexer na bancada.

7. **O que é:** herói molhado e iluminado pelo céu debaixo de teto (este arquivo é a fonte do item; `2-shaders.md` e `6-luz-e-clima.md` apontam para cá). O fato é um só; a regra espera o dono. A favor de secar: `_ZxWetness` é o molhado do mundo, não do corpo, então o herói que nunca saiu de casa escurece e ganha brilho quando chove lá fora, ao lado de um morador seco.
   - **Evidência:** [leitura] `TexturedSurf` chama `ZxEnter` e escurece o albedo com `_ZxWetness` sem `(1 − zxRoom)`; `glint`, `damp` e `night` em `LightingToonTextured` também não consultam `zxRoom`. `SH/Villager.shader`, `SH/Goblin.shader` e `SH/ToonLighting.cginc` multiplicam o escurecimento molhado por `(1 − zxRoom)`. O `night` do morador também não consulta. Nenhuma foto mostra: é leitura.
   - **Onde:** `TexturedSurf` (linha do `_ZxWetness`) e o fim de `LightingToonTextured`. **Checagem:** C6.
   - **Confirmar:** roteiro `-zxponto` com `tempo Rain`, `heroi` dentro de uma casa e uma `foto` de perto, ao lado de um morador; repetir às 23 h. Coordenadas de um cômodo: não levantadas (veja os lugares com nome em `references/bancada.md`, seção 9).
   - **Correção:** M1, pronta; não aplicar antes da resposta. Até lá o critério de C6 sob teto (não escurece nem ganha brilho molhado; `2-shaders.md`, seção 7) vale para mundo, criatura e morador, não para o herói. **Tamanho:** pequena. **Depende do dono:** sim (pergunta 6). Continuar molhado por um tempo depois de entrar pediria um molhado por personagem, que não existe.

8. **O que é:** o brilho do cabelo não responde à luz e corre com a câmera. `rise = UNITY_MATRIX_V[1]` em `HeroHair`: a faixa segue o "para cima" da câmera [leitura].
   - **Evidência:** [visto] `Builds/vis/base-3/folha-rosto-anahi.jpg`: a faixa violeta da Anahí aparece igual nas 8 posições do sol, inclusive com o cabelo na sombra; o cabelo do Kaya não tem faixa (`_HairSheen` preto). Em combate, com a câmera girando, pode ler como estilo ou como instabilidade [suspeita].
   - **Onde:** `HeroHair`; `HeroMaterials.Hair`; `KayaBody.MaterialOf`. **Checagem:** C4, C7.
   - **Confirmar:** `-zxheroi anahi -zxcrouch -zxgolpes espada -zxempe`, quadros 082 a 224 em folha (a câmera gira 61° e volta).
   - **Correção:** K2, K3. **Tamanho:** pequena. **Depende do dono:** sim (pergunta 5).

9. **O que é:** morador troca de malha sem transição. Na troca mudam a malha e os olhos (de desenhados para textura). O dono já rejeitou troca de nível à vista.
   - **Evidência:** [leitura, conta] `LODGroup` sem `fadeMode`, shader sem `dithercrossfade`; troca perto de 29 m e 76 m a 60° (fonte: `8-desempenho.md`, seção 2.3). Nenhuma foto mostra a troca.
   - **Onde:** `VillagerActor.Setup`, `SH/Villager.shader`. **Checagem:** C7.
   - **Confirmar:** roteiro no posto de um morador (item 21) com fotos a 25, 28, 30 e 33 m, campo de 60°; comparar aos pares.
   - **Correção:** L1 (primeiro afastar a troca e igualar silhueta e cor entre os níveis). **Tamanho:** pequena a média. **Depende do dono:** não: a regra dele já responde (nunca à vista).

10. Continua aberto em 29/12/2026, e a faixa da pele ficou mais estreita (N·L de 0,075 a 0,125). **O que é:** olhos e traços da Anahí entram na sombra em ritmo diferente da pele. Pele: N·L de 0,04 a 0,16; cílios, sobrancelhas e olhos: de −0,12 a 0,32, com outro degrau de sombra recebida (0,12 a 0,88) [leitura].
    - **Evidência:** [visto] `Builds/vis/base-3/folha-rosto-anahi.jpg`, quadro 090: do lado em sombra, o branco dos olhos continua claro sobre a pele escura. Nas 8 posições os olhos leem.
    - **Onde:** `LightingToonTextured` (`ZX_FACE_DETAIL`), `LightingHeroEye` (`SH/HeroEye.shader`). **Checagem:** C3.
    - **Confirmar:** volta da luz com `-zxheroi anahi`, quadros 090 e 270, olhando olho e sobrancelha contra a pele vizinha.
    - **Correção:** aproximar as duas faixas (O1). **Tamanho:** pequena. **Depende do dono:** não.

11. **O que é:** máscaras de pigmento do casaco antigo valem para toda roupa, couro e pele. `teal` e `trim` em `TexturedSurf` recolorem e dão brilho por cor do texel [leitura].
    - **Evidência:** [conta] medido nas texturas (fração dos texels do atlas com a máscara acima de 0,1, sem a tinta de `_Color`): `*_correia_cor` 7,0% em `trim`; couro de vaqueiro até 1,5% em `trim` e as botas dele 2,8% em `teal`; `kaya_corpo_cor` 22% em `teal` (o calção, verde-azulado escuro, que a máscara clareia e esverdeia); `kaya_traje_cor` 0,3%. Hoje pega pouco e parte parece de propósito (latão); peça nova amarela ou verde-azulada muda de cor sem ninguém pedir [suspeita].
    - **Onde:** `TexturedSurf` em `SH/ToonOutlineTextured.shader`. **Checagem:** C5.
    - **Confirmar:** `-zxkaya -zxparte couro,extremos` com os dois heróis, olhando fivelas, pespontos e vivos; para peça nova, medir a textura antes.
    - **Correção:** V3 (propriedade que liga a máscara por material: ligada nas peças de hoje, desligada nas novas). **Tamanho:** pequena. **Depende do dono:** não, porque a imagem aprovada não muda.

12. **O que é:** a pele do morador é adivinhada pela cor do texel. `o.Specular = smoothstep(0,08, 0,20, r − b) × smoothstep(0,02, 0,10, r − g)` [leitura].
    - **Evidência:** [suspeita] pano vermelho, couro e cabelo ruivo ganham faixa macia, véu e costura quente; nenhuma foto olhada mostra isso com clareza.
    - **Onde:** `Surf` e `LightingPerson` em `SH/Villager.shader`. **Checagem:** C5.
    - **Confirmar:** `-zxmoradores -zxparte postos,rostos`; procurar lenço, colete e cabelo quentes com sombra de pele.
    - **Correção:** máscara na textura ou no vértice, refeita em `Tools/Moradores`. **Tamanho:** média. **Depende do dono:** não.

13. **O que é:** luz de fogueira, lampião e tocha soma sem os cuidados da luz principal. No passe de luzes adicionais só entra `albedo × cor × faixa × atenuação`, e cada luz é um passe somado ao quadro, sem teto [leitura].
    - **Evidência:** [visto] `Builds/ValeBench/final/cam-noite/m-retrato-noite-benedita.png` (19,6 h, dentro de casa): a pele acesa vai a laranja saturado e as sardas e o rubor viram manchas escuras no meio do rosto. [medido] na caixa do rosto, cor dominante acesa `#c85d15` (azul quase zero), saturação 0,79, y95 0,47: ela não estoura em luminância, satura em laranja. De dia, à sombra, a mesma pele dá `#784026` e saturação 0,68. Para o herói não há foto; duas luzes dão duas faixas duras que se cruzam [suspeita].
    - **Onde:** ramo `UNITY_PASS_FORWARDADD` de `LightingToonTextured` e de `LightingPerson`. **Checagem:** C5, C6.
    - **Confirmar:** `-zxmoradores -zxparte retratos-noite`; para o herói, roteiro `-zxponto` com ele dentro de uma casa às 23 h; `paleta.py` na pele, lendo cor dominante e saturação (o y95 não acusa).
    - **Correção:** M2; se o exagero vier da força da luz ou do bloom, passe a `6-luz-e-clima.md`. **Tamanho:** pequena. **Depende do dono:** não.

14. **O que é:** o brilho do olho da Anahí muda de lado com a câmera e com a hora. `side` em `EyeSurf` (`SH/HeroEye.shader`) é o sol visto da câmera vezes `2 × dia − 1` [leitura].
    - **Evidência:** [leitura] o brilho atravessa a íris quando a câmera cruza o plano do sol e na troca de dia para noite; a passagem é contínua, salvo um caso que vale −1 quando o produto é quase zero. Se isso se vê como salto, só a captura diz [suspeita].
    - **Onde:** `EyeSurf`. **Checagem:** C6.
    - **Confirmar:** `-zxrosto` não mostra (luz presa); use um roteiro com fotos de 17,8 h a 18,6 h de 0,1 em 0,1 h, ou `-zxheroi anahi -zxprofile`.
    - **Correção:** O2. **Tamanho:** pequena. **Depende do dono:** não.

15. **O que é:** custo dos heróis sem medida própria.
    - **Evidência:** [leitura dos documentos e de `KayaBody.Paint`; contagem não reconferida] corpo de 220 mil triângulos (Kaya) ou 203 mil mais rosto de 17 mil (Anahí), cabelo de 60 a 72 mil, casco que redesenha cada malha, pele em CPU, `updateWhenOffscreen`.
    - **Onde:** `KayaBody`, passe `OUTLINE`. **Checagem:** C8.
    - **Confirmar:** `medir` num roteiro com o herói em close e outro sem ele no quadro; `custo.py` com `--antes`, `--depois` e `--piso`.
    - **Correção:** a definir com `8-desempenho.md`. **Tamanho:** não estimado. **Depende do dono:** sim, pelo orçamento de quadro.

16. **O que é:** código do herói antigo dentro do shader dos heróis. Ramos `ZX_HERO`, propriedades `_Ink*`, `HeroInk.cginc`, `HeroSkin.cginc`, `HeroExpression.cginc`: nada disso age em Kaya e Anahí, e os comentários dizem o contrário.
    - **Evidência:** [leitura] `SkinnedHero.TexturedMaterial` é o único lugar que liga `ZX_HERO`; o passe `OUTLINE` inclui `HeroInk.cginc` sempre, mas só o ramo `ZX_HERO` o usa.
    - **Onde:** `SH/ToonOutlineTextured.shader`. **Checagem:** nenhuma direta; atrapalha todas.
    - **Confirmar:** é leitura. Depois de remover, toda captura de personagem precisa sair igual (`comparar.py` com `--piso`).
    - **Correção:** remover os ramos mortos, com `2-shaders.md`. **Tamanho:** média. **Depende do dono:** sim, na hora de remover (a memória dele pede para não apagar os arquivos do `heroi_meshy` sem ele mandar); não muda a imagem, por isso não está entre as seis perguntas.

17. **RESOLVIDO EM PARTE em 29/12/2026** (faixa de 0,025 com piso de `fwidth`, pela referência do dono). **O que é:** a passagem de luz para sombra muda de largura com a distância. A faixa é fixa em N·L (0,10 ± 0,06, uns 7°): de perto é degradê, de longe é corte; ao lado do recorte do mapa de sombras, isso soma à mistura de durezas do item 2.
    - **Evidência:** [conta; raio suposto] numa bochecha de uns 7 cm de raio são perto de 8 mm: uns 14 px no roteiro do rosto (1,5 m, campo de 20°, 900 de altura) e 1 a 2 px à distância de jogo.
    - **Onde:** `lit` em `LightingToonTextured`; `_BandSoftness` em `KayaBody.MaterialOf` e `HeroMaterials.Toon`. **Checagem:** C3.
    - **Confirmar:** quadro 090 de `roteiros/rosto-volta-da-luz.txt` e uma foto à distância de jogo, recorte a 100%; contar os pixels entre os dois tons.
    - **Correção:** R7, com `2-shaders.md`. **Tamanho:** pequena. **Depende do dono:** sim (pergunta 2: é o mesmo gosto, corte ou passagem).

18. **O que é:** cabelo em movimento na contraluz não tem captura. A C4 é foto parada, e o cabelo da Anahí em movimento é o que mais importa para o dono.
    - **Evidência:** [leitura] `-zxcabelo` prende a luz à lente e desenha fora da tela; as sequências com luz do mundo (`-zxface -zxeffort`, `-zxcrouch -zxgolpes`, `-zxarbusto`, `-zxprofile`) têm hora fixa de dia e nenhuma põe o sol atrás; `PlacesCapture` (`-zxponto`) não tem ordem que faça o herói andar nem que tire quadros seguidos. O vento do clima (`_ZxWind`) mexe o cabelo em qualquer captura do vale.
    - **Onde:** `RT/Gameplay/PlacesCapture.cs`, `HairCapture.cs`, `BuildCapture.cs`. **Checagem:** C4, C7.
    - **Confirmar:** sem código novo, repetir a mesma `foto` num roteiro de contraluz gerado: cada uma sai a 25 quadros de jogo da anterior, com o cabelo em outra posição. Não mostra o que pisca.
    - **Correção:** ordem `rajada` no roteiro (já proposta em `references/bancada.md`, seção 11) ou ordem que faça o herói andar (receita K5). **Tamanho:** pequena, mas é código do jogo. **Depende do dono:** sim: aceitar código de captura; até lá, pedir que ele olhe no jogo, com a Anahí, perto das 17 h, andando para longe do sol e girando a câmera.

19. **O que é:** expressão dos heróis sem captura sob a luz do mundo, e sobrancelha da Anahí atrás da franja. A expressão passou a ser deste especialista.
    - **Evidência:** [leitura] as folhas de expressão dos heróis (`-zxheroi anahi -zxrosto`, `-zxkaya -zxparte expressao`) são de estúdio, com a luz presa à lente; a `-zxface` dá piscar e olhar sob a luz do mundo, mas não foi rodada com Kaya e Anahí; nenhum roteiro segura uma expressão. [visto] `Builds/anahi/fotos-finais/7-expressoes.jpg`: dez caras distintas; em algumas, a brava por exemplo, a franja tapa parte das sobrancelhas. Moradores estão cobertos: [visto] `Builds/ValeBench/final/expr/` (série da Cida): nove humores distintos, descanso de boca fechada, fala com aberturas diferentes; a captura reprova boca aberta em descanso (acima de 0,30) e fala sem boca.
    - **Onde:** `RT/Characters/HeroExpression.cs`, `ModelledFace.cs`, `VillagerFace.cs`; `RT/Gameplay/FaceCapture.cs`, `VillagersCapture.cs`. **Checagem:** C3 (leitura do rosto); critério próprio na seção 7 de `references/especialistas/3-personagens.md`.
    - **Confirmar:** rodar `-zxface` e `-zxface -zxeffort` com os dois heróis; `-zxmoradores -zxparte rostos,expressoes` (código 0).
    - **Correção:** E1 a E3; O5 se a franja tapar a expressão. Falta uma ordem de roteiro que segure uma expressão do herói. **Tamanho:** pequena (captura) a média (O5). **Depende do dono:** sim, para o código de captura.

20. **O que é:** roupa, couro e metal não têm material próprio, e não há foto deles de longe no vale.
    - **Evidência:** [leitura] `KayaBody.MaterialOf` dá a mesma faixa, tinta, rim e `_ShadowPull` a toda peça vestida; o único "metal" é a máscara `trim`, por cor do texel; o equipamento carregado separa metal de couro por alfa do vértice (`SH/GearSurface.cginc`): o mesmo latão responde por duas fórmulas. [visto] `Builds/Windows/kaya/cam_couro/cam_couro-couro-perto.jpg` (estúdio, luz presa à lente): o couro lê só pela pintura, sem brilho. [medido] na mesma folha, couro e pele do Kaya têm o mesmo matiz (29 e 30); separam-se por saturação (0,84 contra 0,47) e luminância (y50 0,44 contra 0,63). O documento do Kaya registra que o couro cor de mel já se confundiu com a pele a 20 m.
    - **Onde:** `KayaBody.MaterialOf`; `TexturedSurf`; `SH/GearSurface.cginc`. **Checagem:** C5.
    - **Confirmar:** roteiro de traço com `--distancias 3,8,20`, rodado com `-zxroupa vaqueiro` nos dois heróis; `paleta.py` na peça e na pele vizinha. A `-zxkaya -zxparte couro` não serve para isto.
    - **Correção:** V1 (pintura), V2 (máscara de material, com `2-shaders.md`). **Tamanho:** pequena (V1) a média (V2). **Depende do dono:** não para medir; sim se o metal passar a brilhar de outro jeito.

21. **O que é:** traço e rosto de morador à distância nunca foram fotografados, e a C2 nunca foi medida em duas alturas de janela. A regra de silhueta legível a 50 m nunca foi conferida.
    - **Evidência:** [conta] traço do morador some de 6,6 m a 33 m (a 1080p) e a malha troca perto de 29 m; o do herói ficava em 1,2 px (0,24 a 50 m desde 29/12/2026): resultados diferentes no mesmo quadro, sem captura. [leitura] não há ordem que ponha um morador num ponto: ele fica no posto da hora (`DM/Villagers.cs`, `DM/Regions/ValleySites.cs`), dorme a mais de 132 m do herói e da lente, e vai para o abrigo na chuva. [visto] `Builds/ValeBench/final/postos/m-hideo-1-Stand.png`: a banca tapa o morador da cintura para baixo; `m-cida-2-Chat.png`: na prosa da praça as duas ficam de pé em lugar aberto.
    - **Onde:** `RT/World/Village/VillageLife.cs`; `scripts/roteiro.py` (`traco`). **Checagem:** C2, C7.
    - **Confirmar:** gerar o roteiro de traço no ponto da prosa da praça (u 368,9, v 214, rumo 102, 13,5 h; [conta], nunca fotografado), apagar a linha `heroi` do arquivo gerado e rodar; depois a mesma bateria com outra `--janela`.
    - **Correção:** primeiro a captura; o que ela mostrar entra nos itens 4 e 9. Falta uma ordem que ponha um morador num ponto escolhido. **Tamanho:** pequena. **Depende do dono:** não para fotografar; sim para a ordem nova.

## Não conferido nesta leitura

- Meio-dia, chuva, interior e noite com os heróis de perto: não há captura; os itens 3, 7 e 17 são conta e leitura, e o 13 só tem foto de moradora.
- O plano `ceu` da contraluz e as fotos de `-zxface`, `-zxprofile` e `-zxhero` com Kaya e Anahí (pelo código devem rodar).
- O ponto da prosa da praça (item 21) e o que há atrás dele no rumo escolhido.
- Qual canal de UV está livre nas malhas dos heróis (receitas R8 e V2) e se as lentes das capturas fora da tela têm textura de profundidade (K4).
- Em que renderer ficam as mãos do Kaya (importa para o risco da receita R2 no passe `ShadowCaster`).
- Se o pós-processamento entra nas lentes das capturas dedicadas (a lente guarda o `PostProcessLayer`; o efeito na textura não foi visto).
- Se os testes de matiz da pele (`TS/KayaSkinTests.cs`) rodam também com a Anahí (o arquivo não a cita).
- Contagem atual de triângulos e de materiais por herói; o conteúdo de `Zeldexile/Assets/Zeldexile/Settings/PosProcessamento.asset`.
- Janela maior que o monitor (para julgar 2160p): não se sabe se o jogo rende inteira. A previsão do `traco_pct` entre janelas é conta.
- Nenhuma captura foi feita por este diagnóstico: os [visto] e os [medido] de imagem vêm de arquivos que já estavam em `Builds/`.

## Perguntas para o dono

1. De longe, o contorno do herói deve ir sumindo aos poucos, como o dos moradores, ou continuar sempre visível, como hoje?
2. No rosto, a passagem da luz para a sombra deve ser um corte seco, como nos heróis, ou uma passagem macia, como nos moradores?
3. O rosto dos heróis deve obedecer à luz de verdade (sombra da franja no rosto, rosto todo escuro com o sol a pino) ou ficar sempre limpo e com um lado claro, mesmo que a luz não seja bem essa?
4. Com o sol atrás, o cabelo deve ganhar uma borda clara, só se destacar do fundo, ou ficar escuro como está?
5. O brilho do cabelo da Anahí pode acompanhar a câmera quando você gira a vista, como hoje, ou deve ficar parado no cabelo? E o cabelo do Kaya deve ter brilho também?
6. Quando chove, o herói fica com cara de molhado (mais escuro e com brilho) mesmo dentro de casa, enquanto os moradores ao lado ficam secos. Ele deve ficar seco debaixo de teto, ou continuar molhado por um tempo depois de entrar?
