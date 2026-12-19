# Esqueleto e deformação do aventureiro

## O que define a silhueta

O herói usa o FBX `heroi_meshy` e a pose de referência `heroi_meshy_repouso.json`. Há 65 nós na descrição de repouso. O diagrama expande cada ramo lateral uma vez. Cada mão tem cinco cadeias independentes de quatro nós, incluindo a ponta de cada dedo.

```text
Personagem → Visual → modelo → Hips
                             ├─ Spine → Spine1 → Spine2
                             │                   ├─ Neck → Head → HeadTop_End
                             │                   └─ [Left, Right] Shoulder → Arm → ForeArm → Hand
                             │                                                             └─ [Thumb, Index, Middle, Ring, Pinky] 1 → 2 → 3 → 4
                             └─ [Left, Right] UpLeg → Leg → Foot → ToeBase → Toe_End
```

Em `Visual`, +Y aponta para cima, +Z para a frente e +X para a direita do herói. Na referência importada, +Y local acompanha os segmentos longos dos membros. O mesmo eixo aponta para baixo em coordenadas do corpo nas pernas em repouso. Os pivôs do pescoço e da cabeça têm deslocamento em Z. Aplicar a mesma rotação local aos dois esqueletos deslocaria o plano de flexão.

1. `SkinnedHero` restaura as matrizes de ligação da malha ao esqueleto, alinha os eixos do modelo e abaixa os braços. O ajuste de origem usa a pelve e as solas.
2. `HeroAnatomy` ajusta distância entre pivôs e superfície no espaço de cada osso. A escala de cada segmento segue o vetor efetivo até o próximo pivô. A escala de `Visual` é uniforme. Os valores da tabela são os alvos em repouso para o herói em escala 1.
3. `CharacterRig` expõe articulações de controle com rotação local inicial neutra. `SkinnedRigDriver` copia as rotações finais, preserva o desvio de orientação de cada osso e posiciona a pelve. `DirectLayer` mistura os clipes diretos em seguida e sincroniza mãos e equipamento. A avaliação da superfície precisa ocorrer depois dessas duas etapas.

| Medida | Metros |
| --- | ---: |
| Sola ao topo do cabelo | 1,750 |
| Altura de Hips | 0,955 |
| Altura da articulação do fêmur | 0,9174 |
| Coxa e perna, do quadril ao tornozelo | 0,421 + 0,391 |
| Hips até Neck, pelos três segmentos da coluna | 0,481 |
| Neck até Head | 0,097 |
| Altura das articulações dos ombros | 1,359 |
| Distância entre os centros dos ombros | 0,334 |
| Braço e antebraço | 0,255 + 0,238 |
| Punho à ponta do dedo médio | 0,183 |

O antebraço passou de 0,217 para 0,238 m na revisão do corpo de dezembro de 2026. Com 0,217, o punho ficava acima da articulação do fêmur e a envergadura media 0,94 da altura. Com 0,238, o punho fica cerca de 5 cm abaixo dela, a ponta do dedo médio desce a cerca de 54% da coxa e a envergadura chega a cerca de 0,97 da altura. A razão antebraço/braço fica em 0,93. A mudança está numa constante de `HeroAnatomy.cs`.

A largura entre os pivôs dos ombros exclui o volume das mangas. O topo do casaco desce da gola ao braço. A altura da pelve difere da altura da articulação do fêmur em 3,76 cm. Usar a primeira para calcular o alcance da perna introduz uma extensão fictícia. `HeroAnatomyTests` mede a superfície, as pontas dos dedos, a inclinação dos ombros e o contato das botas.

A clavícula articula o ombro. A coluna tem três nós entre pelve e pescoço, dois controles procedurais e três canais nos clipes diretos. Há um pivô cervical. Cada bota tem dois segmentos móveis e uma ponta de referência. A dobra do antepé ocorre em `ToeBase`. Escápula, mediopé e torção dos ossos longos não têm canais independentes. Nós extras sem pesos nem curvas de animação deixariam a superfície inalterada.

## O que mudava de forma

A malha do herói tem 38.774 vértices e 52 ossos ligados ao renderizador. Em 30.419 vértices, o segundo peso supera 1%. A mistura linear de matrizes contrai a parte externa da dobra. [Kavan e colegas](https://users.cs.utah.edu/~ladislav/dq/index.html) descrevem essa perda de volume. [Le e Hodgins](https://doi.org/10.1145/2897824.2925959) discutem também o risco de criar saliências ao corrigir a dobra inteira.

Em uma dobradiça ideal com dois pesos iguais, o raio perpendicular ao eixo de flexão cai pelo fator `cos(ângulo / 2)`. No modelo vestido, a perda também depende do deslocamento entre o pivô e o tecido. Por isso, `HeroHingeContours` em `HeroAnatomy.cs` gera quatro [formas corretivas](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/mesh/addblendshapeframe) na cópia ajustada da malha, uma por joelho ou cotovelo. A influência diminui gradualmente ao longo do membro e termina no interior da dobra. Os deslocamentos consideram os pesos e os eixos locais do braço, do antebraço, da coxa e da perna.

Após a animação e a cinemática inversa, a direção dos segmentos adjacentes determina a intensidade da correção. Uma rotação do membro inteiro preserva esse ângulo. O ganho parcial, a zona neutra e o limite de 70% do deslocamento foram escolhidos para esta roupa. São parâmetros visuais. A preparação dos deslocamentos percorre os vértices somente ao criar a malha ajustada compartilhada. Durante o jogo, a CPU atualiza quatro pesos de animação. O FBX, os comprimentos dos membros, as matrizes usadas pelo equipamento, as curvas do cabelo e a expressão facial permanecem intactos.

### Projeção externa preservada em relação à pose neutra

Estas medições comparam a mesma pose com as formas corretivas desligadas e ligadas no PlayMode. Cada faixa mostra os dois lados do corpo.

| Flexão | Joelhos, original | Joelhos, corrigido | Cotovelos, original | Cotovelos, corrigido |
| --- | ---: | ---: | ---: | ---: |
| 60° | 83,4–84,3% | 91,6–92,5% | 84,3–84,9% | 94,1–94,7% |
| 95° | 62,9–64,2% | 83,5–84,8% | 64,2–65,0% | 87,6–89,0% |
| 125° | 40,5–42,1% | 72,9–74,5% | 42,2–43,1% | 75,1–77,5% |
| Retorno a 0° | 100% | 100% | 100% | 100% |

## Como repetir a medição

Execute os testes PlayMode `Zeldexile.Tests.HeroAnatomyTests` e `Zeldexile.Tests.HeroSkinDeformationTests`. Procure `Skin audit`, `Skin contour` e `Skin surface` no registro. A [captura de malha do Unity](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/skinnedmeshrenderer/bakemesh) retorna vértices deformados relativos ao renderizador. O teste transforma os pontos para o espaço do corpo e verifica também a altura, evitando confundir a escala do arquivo com metros no mundo. A captura de vértices só roda nos testes.

- O teste isolado confere a hierarquia, os índices e a soma dos pesos. Em cada joelho e cotovelo, acompanha a mesma faixa de 3 cm centrada no pivô, na face externa da dobra. Compara a projeção média nessa direção antes e depois da flexão, girando o eixo de medida pela metade do ângulo. Repete a medição ao voltar à pose neutra.
- Os ângulos de 60°, 95° e 125° são casos de ensaio. O último testa uma flexão profunda, abaixo das médias de amplitude passiva publicadas pelo [CDC para adultos de 20 a 44 anos](https://archive.cdc.gov/www_cdc_gov/ncbddd/jointrom/index_1704899060.html). Essas medidas passivas não prescrevem a flexão durante o passo.
- A pista usa o controlador do jogo a 60 Hz. A cada cinco quadros, o teste verifica a malha inteira durante caminhada, corrida, disparada, salto e parada. Acrescenta as poses agachada e ajoelhada por meio de `HeroPresenter`. Para cada triângulo calcula a área relativa ao repouso. Registra a área inicial das faces comprimidas abaixo de 20% e a área final daquelas expandidas além de três vezes, ambas divididas pela área total inicial.
- Em `Skin area change`, a contribuição de cada triângulo é repartida entre os ossos dominantes de seus três vértices. A soma das mudanças absolutas de área por região, dividida pela área inicial dessa região, destaca deformações que podem passar despercebidas na média global.

Na primeira execução com as sete fases (`loc3`), a maior fração comprimida foi de 0,355% na disparada. A maior fração expandida foi de 1,587% ao ajoelhar. Entre as regiões mais móveis apareceram o braço (23,6% de variação absoluta de área), `Spine1` (22,9%), a pelve (21,7%) e o ombro (20%). Esses percentuais também incorporam dobras naturais da roupa. Servem como referência para comparar revisões, sem classificar toda mudança de área como defeito.

Essas métricas detectam encolhimento localizado no contorno e mudanças grandes de superfície. Uma dobra pode conservar área e ainda atravessar outro tecido. A medição não certifica ausência de interpenetração, uniformidade das coordenadas UV ou volume anatômico tridimensional exato. A inspeção de perfil e de costas continua importante para avaliar as roupas, a passada e a leitura das articulações.
