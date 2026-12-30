# Diagnóstico 8: desempenho gráfico, 23/12/2026

> Foto tirada por leitura de código; confirme na captura antes de agir; risque o item quando resolver.

Caminhos: `Runtime/` = `Zeldexile/Assets/Zeldexile/Scripts/Runtime/`; `Scripts/` = `Zeldexile/Assets/Zeldexile/Scripts/`;
`scripts/` e `roteiros/` = pastas desta skill; `Builds/` (fora do git, pode sumir) e `Docs/` partem da raiz do repositório.

Marcas: **[leitura]** li no código ou em documento; **[conta]** calculei; **[suspeita]** hipótese sem prova no
executável; **[visto]** abri a imagem; **[medido]** um programa ou o jogo deu o número. Do mais grave ao menos grave.
"Seção N" sem nome de arquivo é de `references/especialistas/8-desempenho.md`. Medida, só com **uma janela do jogo por vez**.

### 1. O jogo não mede a placa nem os desenhos, e o ruído é do tamanho do que se quer julgar
- **O que é:** só existe tempo de parede do quadro: nada de tempo de placa, chamadas de desenho ou memória de vídeo
  de dentro do jogo, e o Profiler não se liga ao build. E a mesma vista varia sozinha.
- **Evidência:** [leitura] `FrameTimingManager` e `ProfilerRecorder` não aparecem em `Scripts/`;
  `enableFrameTimingStats: 0` (`Zeldexile/ProjectSettings/ProjectSettings.asset`); `BuildOptions.None` no build.
  [medido] o mesmo roteiro e o mesmo executável deram 3,95, 4,55 e 4,96 ms hoje (os três `traco*.log` de
  `Builds/vis/base` e `base-2`): 25% [conta], com duas janelas juntas. Com uma janela só, ninguém mediu.
- **Onde:** `Runtime/Gameplay/PlacesCapture.cs` (`medir`) e `RegionBenchmark.cs` (`Measure`). **Checagem:** C8, C9.
- **Confirmar:** três vezes, com `--saida` em `a1`, `a2` e `a3`, e depois o `custo.py`, que imprime o ruído do dia:
  `python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/ruido/a1 --gpu "traco:-zxponto roteiros/traco-por-distancia.txt"`
  `python .claude/skills/salceda-stylized-rendering-director/scripts/custo.py --antes Builds/vis/ruido/a1 --depois Builds/vis/ruido/a2 --piso Builds/vis/ruido/a3`
- **Correção:** ruído, três rodadas (seção 5.1), sem código; placa e desenhos, código de medida no jogo (seção
  5.4) ou o PresentMon (seção 5.2). **Tamanho:** pequena. **Depende do dono:** sim, menos no ruído (perguntas 2 e 3).

### 2. O 95% está a 2,5 vezes a mediana em toda medida desde 21/12, e a causa não foi achada
- **O que é:** o quadro típico leva de 4 a 5 ms, mas pelo menos 1 em cada 20 leva de 11 a 12 ms. Com VSync a
  144 Hz o quadro precisa caber em 6,94 ms [conta]: se o engasgo for do jogo, cada um perde uma volta da tela.
- **Evidência:** [medido] `Custo traco-40m: 4.55 ms (95%: 11.75)` e parecidos nos três logs do item 1; em
  `Builds/ValeBench/lago/custo.log` (21/12), `Lago, entrada: quadro mediano 4,149 ms, p95 11,034 ms`, e a lista
  `lentos` traz um quadro de 8 a 12 ms a cada 32 a 35 ms de relógio [conta] nas quatro vistas. **Não é o espelho
  do lago** [leitura]: o ritmo é o mesmo na entrada, a mais de 200 m do lago, e debaixo d'água, onde
  `LakeReflection.Visibility` devolve 0. [medido] Em 17 e 19/12 (D3D12, outros executáveis) o 95% ficava a 1,1 a
  1,3 vezes a mediana (`Builds/Windows/m20f-perf/bench.csv`, `Builds/itens/queda.log`). [suspeita] Vem de fora:
  as medidas de 21 e 23/12 rodaram com duas janelas, e o documento do vale registra outro jogo na placa em 21/12.
- **Onde:** não identificado (`Runtime/World/Region/LakeReflection.cs` só roda à beira do lago). **Checagem:** C8.
- **Confirmar:** com nada mais na placa. `lentos [...]` vazia: era de fora; mesmo ritmo na `entrada`: é do jogo.
  `python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/engasgo/lago --paralelo 1 --gpu "lago:-zxlago -zxparte custo"`
- **Correção:** nenhuma antes de confirmar; se for do jogo, só a medida de placa do item 1 diz onde.
  **Tamanho:** desconhecido. **Depende do dono:** só para dizer o que usava a placa (pergunta 6).

### 3. Cada objeto é desenhado de 3 a 4 vezes por quadro, e os heróis são pesados demais para isso
- **O que é:** pré-passada de profundidade, cascatas de sombra, cor, casco do traço e mais um desenho por luz de
  ponto que o alcança. Os heróis têm cerca de 300 mil triângulos, sem nível de detalhe, deformados na CPU.
- **Evidência:** [medido] `Builds/ValeBench/lago11/lagob_frame1483.rdc` (21/12, herói anterior ao Kaya), lido com
  o RenderDoc: 1,39 milhão de triângulos num quadro cuja passada de cor tem 632 mil; uma malha de 84 mil aparece 4
  vezes. [leitura] `Docs/Personagem-Kaya.md` (220 mil + 72 mil, 191 ossos), `Docs/Personagem-Anahi.md` (203 + 17 +
  60 mil, 307 ossos); `gpuSkinning: 0`. [conta] ~1,2 milhão de triângulos por quadro só do herói; em ms, ninguém mediu.
- **Onde:** `Runtime/Characters/KayaBody.cs`, `SkinnedHero.cs`; quem pede a profundidade, seção 2.2. **Checagem:** C8.
- **Confirmar:** RenderDoc (`references/bancada.md`, seção 10) com cada herói, lido com `get_pass_statistics` e
  `list_draws`; e `medir` na mesma `foto` com o herói dentro e fora do quadro (ordem `heroi`), três vezes.
- **Feito em 26/12/2026:** skinning na placa (`meshDeformation: 2`); no acampamento a placa caiu de 10,6 para 4,1 ms em FHD [medido]. O resto continua em aberto.
- **Correção:** só depois de medir: skinning na placa, versão leve do herói ao longe, menos quem faz sombra (seção
  5.5); no corpo, a execução é de `3-personagens.md`. **Tamanho:** média. **Depende do dono:** não para medir.

### 4. Trocas de nível à vista: secas em quase tudo, e em xadrez onde há fusão
- **O que é:** o dono pediu troca "nunca à vista". Só a natureza funde as versões, e a fusão aparece como
  pontilhado; casas, estradas, criaturas e moradores trocam de uma vez, e o limiar muda se o herói corre ou mira.
- **Evidência:** [leitura] casas a 78 m da borda do lote (voltam a 83) com `forceRenderingOff`; goblin, bugio e
  flamirubu com `LOD(0.11f)` / `LOD(0.006f)`; moradores e geleca com três níveis; nenhum `fadeMode` em `Scripts/`
  nem `LOD_FADE_CROSSFADE` nos shaders. [conta] estradas a ~56 m com os 60° do jogo (o código mira 62 m para um
  campo de 55°: `Plain = 62f` e `Tan(27.5f)`, linhas 25 e 212), ~52 m correndo e ~68 m mirando o arco; criatura
  com caixa de 1,5 a 3 m entre ~24 e 47 m; moradores a ~29 e ~76 m. [visto] xadrez de 1 pixel em quatro ou cinco
  copas do pomar na primeira vista do jogo (`Builds/Windows/shot-vale.png`); [medido] `xadrez.py`: 3,47% da caixa
  das copas com o padrão, contra 0,02% no capim da mesma foto. [suspeita] forte de que seja a faixa de fusão
  (`Change = 0.86f`); a distância daquelas árvores não foi medida, e nenhuma prova de troca seca foi rodada.
- **Onde:** em `Runtime/`: `World/Region/Buildings.cs`, `PathRibbonBuilder.cs`, `InstancedNature.cs`, `Sculptures.cs`;
  os `*Actor.cs`; `Player/ThirdPersonCamera.cs` (linha 340). **Checagem:** C1, C7, C9.
- **Confirmar:** a prova de cada tipo de troca (seção 5.6): casas, o truque da folga de `5-ambiente.md`, seção 6;
  `LODGroup`, três `foto` em volta do limiar e `comparar.py --regiao` com piso; natureza, `xadrez.py --regiao` na
  copa dentro da faixa. **`-zxseco` não prova:** desliga também a cobertura das folhas. Depois, o dono andando.
- **Correção:** afastar o limiar até a diferença caber num pixel, igualar silhueta e tom das duas versões, ou
  fundir no shader (seção 5.6). Execução de `5-ambiente.md` (casas, estradas e o xadrez da natureza),
  `4-criaturas.md` e `3-personagens.md`. **Tamanho:** média. **Depende do dono:** não: a regra já responde.

### 5. Não há meta, só uma máquina e só a qualidade Ultra, e o DLSS não tem caminho curto
- **O que é:** nada pode ser reprovado por número, e ninguém sabe como o jogo roda numa placa média nem abaixo da
  Ultra. Não existem opções gráficas nem escala de resolução, e o DLSS pede trocar de pipeline e de versão.
- **Evidência:** [leitura] `Docs/Regiao-Vale-Inicial.md` ("Desempenho" e "Pendências reais"); nenhum
  `SetQualityLevel` nem `SetResolution` em `Scripts/`. [medido] os sete `bench.txt` de `Builds/` são desta máquina
  (i9-13900K, RTX 4070 Ti), todos em D3D12 e Ultra. [conta] de 1600x900 para 1920x1080 (44% mais pixels) o quadro
  subiu de 1% a 10% (`Builds/Windows/m20f-perf` contra `m20f-hd`, 17/12, D3D12): ali, ampliar imagem daria pouco.
  [leitura] manual do Unity, lido em 23/12 (tabela e endereços na seção 5.7): o Built-in fica sem DLSS, FSR e STP
  na 6000.6, na 6000.7 e na 7000.0; o URP ganha DLSS 4 na 6000.7, em Direct3D 11 inclusive, mas com o MSAA
  desligado, e hoje é o MSAA que segura a borda das folhas (`InstancedNature.cs`, linha 352).
- **Onde:** `Zeldexile/ProjectSettings/QualitySettings.asset`; `Zeldexile/Packages/manifest.json`. **Checagem:** C8.
- **Confirmar:** a mesma vista com `--janela 1280x720` e com `--janela 1920x1080` (seção 5.2), no executável de
  hoje: se o custo não acompanha os pixels, ampliar imagem devolve pouco nesta placa.
- **Correção:** é decisão: meta e máquina de referência; opções gráficas; para o DLSS, migrar para o URP e o Unity
  6.7 e refazer a borda das folhas (seção 5.7). **Tamanho:** grande. **Depende do dono:** sim (perguntas 1, 4, 5).

### 6. O banco de medida não fixa hora nem clima e mistura média com mediana
- **O que é:** duas rodadas do `-zxbench` podem cair em horas e climas diferentes, e a coluna `media_ms` não quer
  dizer a mesma coisa nas duas tabelas que ele grava.
- **Evidência:** [leitura] `RegionBenchmark.Run` não chama `AtmosphereController.Set`; o relógio anda 1 min de jogo
  por segundo (`GameMinutesPerRealSecond`) e o clima é sorteado sem semente a cada 4 h de jogo
  (`new System.Random()` em `AtmosphereController.cs`); `media_ms` é média no `bench.csv` e mediana no
  `custo.csv`. [medido] não há nenhum `custo.csv` em `Builds/`: o `-zxcusto` nunca ficou guardado.
- **Onde:** `Runtime/Gameplay/RegionBenchmark.cs`. **Checagem:** C8, C9.
- **Confirmar:** duas vezes no mesmo executável (`a1`, `a2`) e `custo.py --antes` e `--depois` entre as duas:
  `python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/banco/a1 --tempo 600 "bench:-zxbench" "custo:-zxbench -zxcusto"`
- **Correção:** sem código, medir por roteiro `-zxponto` com a hora na `foto`, `tempo Clear` e `medir`; com código,
  o `-zxbench` fixar hora e clima ao começar. **Tamanho:** pequena. **Depende do dono:** só no jogo (pergunta 2).

### 7. O custo de uma luta e o do traço do herói não são medidos
- **O que é:** as duas situações em que o herói mais aparece, lutando e de perto, não têm número de custo.
- **Evidência:** [leitura] só seis capturas desligam o VSync para medir (`LakeCapture`, `PlacesCapture`,
  `RegionBenchmark`, `ValleyCapture`, `VillagersCapture`, `WaterfallCapture`); nenhuma é de combate. [medido]
  `-zxink`, que media o traço do herói, saiu com código 1 e "Ink capture requires the valley hero, its camera and
  the probe shader." (`Builds/vis/base-3/tinta/tinta.log`); [leitura] exige `HeroLocks`, que só o herói antigo tinha.
- **Onde:** `Runtime/Gameplay/` (as seis e `InkCapture.cs`), `Runtime/Characters/SkinnedHero.cs`. **Checagem:** C7, C8.
- **Confirmar:** a luta, não há como hoje; o traço, `medir` na mesma `foto` com o herói dentro e fora do quadro.
- **Correção:** amostrar o tempo de quadro dentro de `-zxcamp` ou `-zxgoblin`, e fazer o `-zxink` aceitar Kaya e
  Anahí. **Tamanho:** pequena. **Depende do dono:** sim, é código no jogo (pergunta 2).

### 8. A carga do vale ficou de 2 a 3 vezes mais lenta e ninguém acompanha
- **O que é:** o tempo até a região ficar pronta subiu desde que foi anotado, sem medida que o vigie.
- **Evidência:** [leitura] 2,1 s em `Docs/Regiao-Vale-Inicial.md`; [medido] 4.816 ms em
  `Builds/ValeBench/lago/custo.log` (21/12) e de 5.385 a 6.512 ms nos logs de `Builds/vis/base/` e `base-2/`
  (23/12), linha `Exzel: região 'vale_inicial' pronta em N ms`. [suspeita] Parte é das duas janelas abrindo juntas.
- **Onde:** `Runtime/Gameplay/RegionWorld.cs`. **Checagem:** C8.
- **Confirmar:** qualquer captura do vale com `--paralelo 1`; leia essa linha no log.
- **Correção:** nenhuma antes de confirmar; se seguir acima do anotado com uma janela só, procurar o que entrou
  na carga. **Tamanho:** desconhecido. **Depende do dono:** não.

### 9. Variantes de shader a mais e nenhum aquecimento
- **O que é:** os shaders pedem mais variantes do que o jogo usa e nada é aquecido na carga: a primeira vez de
  cada um pode custar um quadro lento.
- **Evidência:** [leitura] dos 24 surface shaders, 22 pedem `fullforwardshadows` e 19 `addshadow`, nenhum corta
  variantes com `nolightmap`, e `ShaderVariantCollection` não aparece em `Scripts/`. [medido] sobrevoo com média
  de 2,32 ms e pior quadro de 18,91 ms (`Builds/Windows/m20f-perf/bench.csv`, 17/12); build de 807 MB
  (`Zeldexile/Logs/build.log`). [suspeita] O pior quadro é a primeira vez de um shader.
- **Onde:** `Zeldexile/Assets/Zeldexile/Resources/Shaders/`. **Checagem:** C8.
- **Confirmar:** coluna `pior_ms` do sobrevoo em duas rodadas de `-zxbench`; tamanho em `Zeldexile/Logs/build.log`.
- **Correção:** cortar variantes nas diretivas e aquecer na carga (seção 5.5, última linha); execução de
  `2-shaders.md`. **Tamanho:** média. **Depende do dono:** não.

### 10. Dois custos que hoje não pesam nesta máquina, mas podem pesar numa placa média
- **O que é:** (a) cada lâmpada de ponto redesenha o que ilumina; (b) os alvos com MSAA 4x em HDR são a maior
  fatia da memória de tela e crescem com a resolução.
- **Evidência:** (a) [leitura] `NearLights.Always = 6` com `ForcePixel`, e só `Horizon` e `WaterLily` com
  `noforwardadd`; [medido] feira de dia 4,76 ms, de noite 5,02 (`Builds/ValeBench/vale/v.log`, 21/12). (b) [medido]
  dois alvos de 46,1 MB em ~237 MB de alvos a 1600x900 (a captura do item 3), num processo de 1.035 a 1.050 MB no
  pico (`bateria.json` de `Builds/vis/base` e `base-2`); [conta] ~1,2 GB só de alvos a 3840x2160.
- **Onde:** (a) `Runtime/World/Region/NearLights.cs`; (b) `QualitySettings.asset`. **Checagem:** C8, C6 (a), C1 (b).
- **Confirmar:** (a) `-zxvale` e RenderDoc de dia e de noite; (b) `bateria.py --gpu` em dois tamanhos de `--janela`.
- **Correção:** (a) menos lâmpadas forçadas ou `noforwardadd` (seção 5.5), com a noite aceita por `6-luz-e-clima.md`;
  (b) nenhuma sem decisão: a folhagem precisa do MSAA. **Tamanho:** pequena. **Depende do dono:** sim (pergunta 4).

### 11. Miúdos
- **O que é:** pontos pequenos que enganam a medida ou gastam sem precisar.
- **Evidência:** [leitura] (a) captura fora da tela não tem MSAA: `-zxvistas`, `-zxarvores`, `-zxkaya`, `-zxcorpo`,
  `-zxmaos` e `-zxcabelo` desenham num `RenderTexture` sem `antiAliasing` (só `-zxrosto` pede 4x); (b) `-zxsoltos`
  desliga a junção das vistas distantes (`InstancedNature.JoinFar`): o custo dele não é o do jogo; (c)
  `NookShade.cs` aloca um vetor de três inteiros por quadro em `OnPreRender`; (d) `StreamedGrass.cs` manda a lista
  inteira de cada célula numa chamada de `RenderMeshInstanced`: [conta] até ~920 tufos, acima dos 511 que o manual
  dá como máximo sem `assumeuniformscaling` (o que acontece acima disso é [suspeita]); (e) a tabela de D3D12 e o
  traço de 60 a 160 m em `Docs/Regiao-Vale-Inicial.md` estão atrasados. [medido] (f) `Vale 4s` do `-zxfield` sai com VSync.
- **Onde:** `Runtime/Gameplay/*Capture.cs` e `*Bench.cs`; `Runtime/World/Region/InstancedNature.cs` e
  `StreamedGrass.cs`; `Runtime/World/Atmosphere/NookShade.cs`. **Checagem:** C8 (em (a), C1 e C2).
- **Confirmar:** (d) instâncias por desenho do capim no RenderDoc (`list_draws`); os outros são de leitura.
- **Correção:** (a) julgar serrilhado e folhagem por `-zxponto` e `-zxestavel`; (b) não usar custo do `-zxsoltos`;
  (c) guardar o vetor; (d) fatiar como a natureza, se o RenderDoc mostrar desenho acima de 511; (e) corrigir o
  documento; (f) não comparar essa linha. **Tamanho:** pequena. **Depende do dono:** não.

## Perguntas para o dono
1. Qual é a meta: 60 quadros por segundo em Full HD num computador médio, ou 144 no seu monitor? E existe um
   computador mais fraco onde eu possa medir?
2. Posso pôr no jogo um código que só mede (o tempo da placa de vídeo, quantas coisas são desenhadas, uma luta que
   se repete igual, o contorno do Kaya e da Anahí)? Não muda nada na tela, mas pede um build novo.
3. Posso instalar o PresentMon, um programa gratuito da Intel, para medir engasgos de fora do jogo?
4. O jogo vai ter opções gráficas (baixo, médio, alto)?
5. DLSS e parecidos (desenhar a imagem menor e ampliar): hoje o jogo não tem como usar. O caminho é trocar a base
   gráfica do jogo e a versão do Unity, trabalho grande, e refazer a borda das folhas. Planejo agora ou fica para depois?
6. Entre 21 e 23/12 havia algo pesado usando a placa de vídeo (outro jogo, gravação, vídeo no navegador)? Existe
   um horário com ela livre para eu medir?
