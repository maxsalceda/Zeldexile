# Bancada de captura

Como tirar do executável as imagens e os números da autocrítica. Para uma volta comum bastam as seções 1, 2 e 8 e a
da captura usada. Lido no código em 23/12/2026, em `Zeldexile/Assets/Zeldexile/Scripts/`: a maioria dos arquivos
citados fica em `Runtime/Gameplay/`; `FoliageRustle.cs` e `InstancedNature.cs` em `Runtime/World/Region/`,
`AtmosphereController.cs` em `Runtime/World/Atmosphere/`, `ValleySites.cs` em `Domain/Regions/` e `WindowsBuild.cs`
em `Editor/`. As bandeiras mudam: confira no arquivo citado quando algo não se comportar como descrito. As de jogo,
já documentadas em `Docs/Padroes/capturas/<marca>.md` (tabela no `AGENTS.md`), não são repetidas aqui.

**Todo comando parte da raiz do repositório.** Em tabela e em prosa, `x.py` abrevia
`.claude/skills/salceda-stylized-rendering-director/scripts/x.py`. Caminho relativo passado a um programa parte da
raiz, de onde quer que ele seja chamado. As opções de cada um estão no `--help` dele.

**Só por leitura, ainda não rodado** (o jogo não pôde ser aberto na revisão de 23/12/2026): o tempo de execução do
`-zxbench`, do `-zxbench -zxcusto` e do `-zxestavel -zxcausas`; a contagem de quadros de `-zxsky`, `-zxsquall`,
`-zxduel`, `-ilha -zxrunas`, `-zxfield`, `-zxprofile` e `-zxarbusto`; a seção 10 inteira. Têm saída guardada que
confirma (`Builds/vis/base-2` e `base-3`): `-zximpact` (390 quadros), `-zxestavel` (80 s), `-zxgrove` (120 quadros)
e a saída 1 do `-zxink`. Quando rodar um dos primeiros, confira e ponha a data aqui.

**Sumário.** 1 Regras que valem sempre · 2 O caminho curto: `bateria.py` e os roteiros prontos · 3 Duas formas de
tirar a imagem · 4 Roteiro de `-zxponto`: gramática · 5 Bandeiras de medida que não estão no `AGENTS.md` ·
6 Sequências de quadros seguidos · 7 Custo do quadro, GPU e memória · 8 Antes e depois: como guardar o "antes" ·
9 Mirantes e lugares com nome · 10 RenderDoc · 11 O que a bancada ainda não faz

## 1. Regras que valem sempre

- **Limite de processos.** No máximo 2 janelas do jogo ao mesmo tempo, de qualquer sessão, e 5 processos de Unity e
  jogo somados; nada de captura enquanto um Unity roda em batch (teste ou build de outra sessão). Com 10 processos
  a máquina foi a 100% de CPU e os testes de outras sessões estouraram o tempo. `bateria.py` cumpre isso sozinho,
  também entre baterias de sessões diferentes; em comando avulso, olhe o `tasklist` antes.
- **Tudo sai em `Builds/`** (fora do git). Use uma pasta por rodada: `Builds/vis/<assunto>/antes`, `.../depois`. O
  roteiro gerado para a volta fica ao lado: `Builds/vis/<assunto>/<nome>.txt`.
- **Um `-logFile` por execução.** Sem ele o log vai para a pasta do jogador e se mistura.
- **Janela fixa.** O Unity guarda no registro (`HKCU\Software\Exzel\Exzel`) o último tamanho da janela e o modo de
  tela cheia: passe `-screen-width 1600 -screen-height 900 -screen-fullscreen 0` (o `bateria.py` passa), nunca
  `-screen-fullscreen 1`. Comparar capturas de tamanhos diferentes não vale. Depois de uma rodada com `--janela`
  diferente de 1600x900 o registro fica com o tamanho do teste; desde 26/12/2026 o jogo do dono ignora isso e abre
  no que ele escolheu na página Vídeo (tela cheia, por padrão).
- **Direct3D 11.** Nunca force o 12 para capturar; ele travou a placa neste projeto.
- **Dois heróis.** `-zxheroi anahi` vale em qualquer captura. O que toca corpo, roupa, golpe, pose ou câmera se
  confere com Kaya e com Anahí; `bateria.py --herois kaya,anahi` roda cada captura com os dois (a que já traz
  `-zxheroi` roda uma vez só, com o nome dela).
- **Capturar não muda o jogo.** Nenhuma captura exige build novo. Build só depois de mudar código, shader ou arte, e
  aí vale o `AGENTS.md` (editor fechado, `WindowsBuild.BuildFromSavedScenes`, olhar a imagem).
- **PNG para medir.** As folhas em JPG do jogo servem para o olho; os blocos do JPG criam bordas que as medidas contam.
- **Custo se mede com uma janela do jogo por vez** (seção 7).

## 2. O caminho curto: `bateria.py` e os roteiros prontos

```
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes --herois kaya,anahi --gpu --espera 3 "traco:-zxponto roteiros/traco-por-distancia.txt" "est:-zxestavel"
```

Cada captura é `nome:bandeiras`; o nome vira a pasta e o prefixo dos arquivos (`<saida>/<nome>/<nome>-<foto>.png`;
com `--herois`, o nome ganha `-kaya` e `-anahi`). Não passe `-zxshot` nem `-logFile`: o programa passa. Ele:

- confere cada roteiro antes de abrir o jogo (ordem desconhecida, palavra faltando, palavra que não é número, vírgula
  decimal, escolha que não existe, arquivo que não existe, caminho partido por espaço) e não abre a captura com erro;
- espera vaga e abre até 2 janelas, cada uma com janela fixa, log e tempo limite; a captura que mede custo (roteiro
  com `medir`, `-zxbench` ou `-zxcusto`) roda **sozinha** e imprime `medida de custo: sozinha`;
- no fim mostra, por captura, código de saída, tempo, número de imagens, exceções no log, linhas de custo e, com
  `--gpu`, memória de vídeo e uso de GPU. Captura que sai com 0 sem deixar imagem, `bench.csv` ou `custo.csv` reprova;
- soma o resultado em `<saida>/bateria.json`: guarda as capturas de outros nomes que já estavam lá e troca as de
  mesmo nome. No topo ficam `exe`, `build` (a data de `Exzel_Data/globalgamemanagers` do executável usado) e `janela`.

| Opção | O que faz |
|---|---|
| `--ensaio` | não abre o jogo e **não grava nada** (nem pasta, nem `bateria.json`): confere os roteiros, mostra os comandos e diz `vaga agora: sim` ou `vaga agora: não (motivo)` |
| `--espera MIN` | espera por vaga da bateria **inteira**, não de cada captura (padrão 20). O padrão passa do limite de um comando em primeiro plano: use `--espera 3` ou rode em segundo plano |
| `--tempo S` | limite de cada captura (padrão 420). Captura longa pede mais: `--tempo 900` no `-zxestavel -zxcausas` e no `-zxbench -zxcusto` |
| `--paralelo 1` | uma janela por vez: é o que vale para `-zxvale`, `-zxqueda`, `-zxlago`, `-zxcabelo` e `-zxmoradores` quando o custo importa (seção 7) |
| `--exe ARQUIVO` | outro executável, por exemplo o "antes" guardado (seção 8) |
| `--janela LxA` | outro tamanho de janela, ou `nativa` para não fixar (leia a regra da janela na seção 1) |
| `--com-unity` | captura mesmo com um Unity em batch aberto. **Só com o sim do dono, e nunca para medir custo** |

Saída do programa: 0 = tudo certo; 1 = alguma captura falhou; 2 = erro de uso; 3 = não houve vaga dentro de
`--espera`. Por captura: 1 costuma ser uma checagem do jogo que falhou (leia o log dela); 2 = não abriu, e o erro
vem escrito; 3 = sem vaga; 124 = estourou `--tempo` e foi fechada (foi o limite, não o jogo). **Saída 3: não
force.** Quando a espera acaba, a captura da vez e as que faltam saem na hora com 3; o que fazer está em
`references/ciclo.md`, "Voltas curtas", item "Sem vaga".

Roteiros prontos, em `roteiros/` da skill (na captura, `roteiros/<arquivo>`). Só se refazem com `roteiro.py prontos`;
`roteiro.py prontos --conferir` diz se estão iguais ao que o programa gera.

| Roteiro | Checagem | O que fotografa |
|---|---|---|
| `matriz-luz-clima.txt` | C6, C5, C9 | os 11 mirantes do vale às 6,2 h, 10 h, 17,8 h, 18,3 h e 23 h, com céu limpo e com chuva (110 fotos). Mede o custo de cada mirante **só às 6,2 h**, nos dois climas (22 medidas) |
| `traco-por-distancia.txt` | C2 | o herói a 3, 8, 15, 25 e 40 m, campo de visão do jogo. O cabeçalho traz a caixa do herói em cada distância, para `contorno.py` e `comparar.py --regiao`. Mede o custo na vista de 40 m |
| `rosto-volta-da-luz.txt` | C3 | o rosto de perto em 8 posições em relação ao sol (000 = sol de frente, 180 = por trás), às 8 h |
| `cabelo-contraluz.txt` | C4 | sol atrás do herói às 17 h, 12 fotos: de frente, três quartos, de costas e o controle com sol de frente, em três planos. `perto`: a 1,9 m. `5m`: corpo inteiro; **não** é a câmera do jogo. `ceu`: câmera baixa olhando para cima, cabeça contra o céu; plano novo de 23/12/2026, ainda não fotografado: confira o enquadramento na primeira rodada |
| `cor-heroi-no-mundo.txt` | C5 | herói e mundo na mesma vista em 4 horas e 2 climas (8 fotos), mais 8 fotos `-jogo` com a câmera do jogo na órbita do nascimento (seção 4). A caixa do herói do cabeçalho vale só para a vista fixa |

Os três últimos não medem custo. Para outro ponto, hora ou clima, gere um roteiro para a volta, em
`Builds/vis/<assunto>/<nome>.txt` (nunca em `roteiros/` da skill), e cite-o pelo caminho relativo à raiz:

```
python .claude/skills/salceda-stylized-rendering-director/scripts/roteiro.py matriz --mirantes entrada,bosque --horas 10 --climas Clear --saida Builds/vis/<assunto>/custo-dia.txt
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/antes --gpu --espera 3 "custo-dia:-zxponto Builds/vis/<assunto>/custo-dia.txt"
```

Depois de gravar, o `roteiro.py` imprime a linha pronta para a bateria. Caminho absoluto com espaço pede aspas
dentro da captura (`"t:-zxponto \"D:/pasta com espaço/x.txt\""`). Geradores: `sol --hora 17` (onde está o sol e onde
pôr a câmera para contraluz), `cds X Y [Z [H]]` (converte a coordenada do dono), `matriz`, `traco`, `rosto`,
`contraluz`, `cor` e `prontos`. `matriz` e `traco` trazem a ordem `medir` por padrão (`--sem-medir` tira); a matriz
mede na **primeira hora da lista**. Nas listas (`--horas`, `--distancias`) a vírgula separa os valores e o decimal
leva ponto.

## 3. Duas formas de tirar a imagem (e por que isso muda o julgamento)

| | Pela janela (`ScreenCapture.CaptureScreenshot`) | Fora da tela (`RenderTexture` + `ReadPixels`) |
|---|---|---|
| Quem usa | `-zxshot` puro, `-zxponto`, `-zxvale`, criaturas, HUD, `-zxarbusto`, `-zxbench`, sequências do `BuildCapture` | `-zxvistas`, `-zxarvores`, `-zxink`, `-zxtri`, folhas de `-zxkaya`, `-zxcabelo`, `-zxrosto`, `-zxcorpo`, `-zxmaos`, `-zxpesos` |
| Antisserrilhado | o do jogo: MSAA 8x em FHD, 4x acima, + SMAA | **quase sempre nenhum** (só `-zxrosto` usa MSAA 4) |
| Pós (bloom, grade, vinheta) | sim | depende da captura; `-zxink` desliga MSAA e HDR de propósito |
| Tamanho | o da janela | fixo no código |

Consequência: **serrilhado, folha recortada dura, traço quebradiço e cintilação só se julgam em captura pela
janela.** A cobertura por alfa da folhagem depende do MSAA; numa folha fora da tela ela parece pior do que é no jogo,
e o contrário também acontece. Use as folhas fora da tela para forma, cor chapada e pose.

Outra armadilha: `-zxrosto`, `-zxcabelo` (com ou sem `-zxperto`) e `-zxkaya` **prendem a luz à lente** para a forma
ler igual em todas as vistas. Nelas a linha de sombra do rosto nunca dá a volta e o cabelo nunca fica contra a luz:
**não provam contraluz nem sombra de sol** (o `-zxcabelo` ainda tem fundo cinza liso e salva em JPG). Para C3 e C4
use os roteiros de `-zxponto`, que fotografam com a luz do mundo. Contraluz em movimento: seção 11.

## 4. Roteiro de `-zxponto`: gramática

Fonte: `PlacesCapture.cs`. Uso: `Exzel.exe -zxshot "<pasta>\<nome>.png" -zxponto "<roteiro.txt>" -logFile "<log>"`.
Cada imagem sai como `<nome>-<nome da ordem>.png`, do tamanho da janela, pela janela (com o antisserrilhado do jogo).

- Uma ordem por linha, palavras separadas por **espaço** (tabulação não separa). Linha vazia ou começada por `#` é pulada.
- Número com **ponto**. `1,5` vira 15 sem aviso.
- Ordem desconhecida é **ignorada em silêncio**; ordem com palavra faltando, ou com palavra que não é número,
  **derruba a rotina e o jogo fica aberto** até alguém fechar. `bateria.py` confere tudo isso antes de abrir.
- Antes da primeira linha: 3 s reais de espera, inimigos desligados (a menos que exista uma linha exatamente `vivos`),
  HUD desligada, 60 quadros de jogo por segundo, clima `Clear`. O jogo sai com 0 sempre: **o roteiro não reprova nada**.
- O herói fica de mãos vazias. Pela leitura de `BuildCapture.cs` (não rodado), juntar à captura outra bandeira `-zx`
  que não esteja na lista `Unarmed` (por exemplo `-zxseco`) arma o herói, e as fotos deixam de casar com as de antes.

**Ponto `u alt v`.** `u` = metros para leste e `v` = metros para norte, do canto sudoeste do vale (0 a 1000). `alt`
com til (`~2`) = 2 m acima do chão daquele ponto; sem til = metros acima do nível do lago. Das coordenadas do dono
(X, Y, Z, H): `u = X + 480`, `v = Y + 540`, `alt = Z − 92,8084`, `rumo = (360 − H) % 360` (`roteiro.py cds X Y Z H`
faz a conta). O `rumo` do roteiro é o giro do motor: 0 norte, 90 leste, sentido horário. **Não é o H das cds.**

| Ordem | Argumentos | O que faz |
|---|---|---|
| `heroi u alt v rumo` | | põe o herói de pé no ponto, virado para o rumo. **Não** gira a câmera do jogo |
| `foto nome hora eU eAlt eV aU aAlt aV [fov]` | hora 0 a 24 decimal; olho; alvo; campo de visão vertical (padrão 60) | desliga a câmera do jogo, aplica hora e clima **só se a hora for outra** (ou se veio um `tempo` antes), espera 24 quadros e salva |
| `jogo nome` | | religa a câmera do jogo **na órbita em que ela estava**, espera 90 quadros e salva; não aplica hora nem clima. A órbita é a do nascimento (rumo −12): `ThirdPersonCamera` só lê o rumo do herói ao iniciar. Só fica atrás do herói se o `heroi` anterior usar rumo perto de 348. Não serve para contraluz |
| `tempo Clima` | `Clear`, `Cloudy`, `Rain`, `Storm` | vale a partir da próxima `foto`, e a obriga a reaplicar a hora. O clima entra de uma vez, já com o mundo molhado: a transição, que no jogo leva tempo, nenhum roteiro mostra |
| `espera s` | segundos de jogo | 60 quadros por segundo; o relógio do jogo anda junto |
| `medir nome` | | custo do quadro na vista atual: linha `Custo nome: X ms (95%: Y)` no log. Roda 30 quadros e 2 s em tempo real, **desliga o VSync e não religa** (seção 7) e adianta o relógio uns 2 minutos de jogo |
| `portas abertas\|fechadas`, `janelas abertas\|fechadas` | | todas as casas; qualquer outra palavra vale como `fechadas` |
| `cantos fora\|dentro` | | desliga ou liga a sombra dos cantos (`NookShade`) |
| `rocha nome hora n lado` | lado em graus | fotografa a rocha de número n, na ordem da maior para a menor, **contando do 0**, em chão suave (`rocha x 10 1 0` é a segunda maior) |
| `vivos` | linha sozinha, sem espaço sobrando | mantém os inimigos acordados |

**Relógio.** O relógio do jogo anda durante a captura, 1 minuto de jogo por segundo: `espera`, `foto`, `jogo` e
`medir` adiantam a hora. Como a `foto` só reaplica a hora quando ela é outra, a foto seguinte de mesma hora sairia
adiantada (depois de dez `medir`, uns 20 minutos). Ponha `tempo <Clima>` depois de cada `medir` e antes de cada foto
que repete a hora da anterior. Os roteiros do `roteiro.py` já vêm assim.

**Sol.** Nasce às 6 h a 120° de azimute (lés-sudeste), passa pelo zênite ao meio-dia e se põe às 18 h a 300°
(oés-noroeste); a altura sobe 15° por hora (`AtmosphereController.Apply`). A luz direta nunca desce de 9° e perde
força com o sol abaixo de uns 10°: para linha de sombra e contraluz nítidas use de 6,8 h a 17,2 h. Horas úteis da
matriz: 6,2 (aurora), 10 (dia), 17,8 (poente), 18,3 (logo após o pôr, sem luz direta), 23 (noite).

**Duas execuções do mesmo roteiro saem quase iguais, não idênticas.** Em 23/12/2026, `comparar.py` em
`Builds/vis/aa/a` contra `aa/b` (13 fotos, o mesmo executável): no máximo 0,36% dos pixels mudou e a semelhança de
estrutura ficou em 0,996 ou mais. O que muda é fumaça de chaminé, vapor e fogo do caldeirão e aves (visto nos
`-zoom.jpg`). Por isso o antes e depois pede o piso de ruído (seção 8): sem ele, 8 dessas 13 fotos saíram "mudou".

## 5. Bandeiras de medida que não estão no `AGENTS.md`

Todas depois de `-zxshot "<arquivo.png>"`, salvo indicação. A coluna "vale para" diz o limite de cada uma.

| Bandeira | O que entrega | Vale para | Fonte |
|---|---|---|---|
| `-zxestavel` | cintilação da folhagem lida da janela a 60 quadros/s: 5 lugares (bosque, entrada, pomar, vale e, desde 26/12/2026, florada: sob as árvores de flor, com pétalas à vista) x 4 movimentos (`parado`; `lento`, de lado a 0,6 m/s; `andando` e `correndo`, para a frente a 1,6 e 7 m/s). `<nome>-folhas.csv` com `pisca_por_mil`, `copas_por_mil` (o mesmo, contado só na **metade de cima da imagem**; não há máscara de copa), `muda_por_mil`, `pior_quadro_por_mil`; `<nome>-quadros.csv` (quadro a quadro); um mapa por caso (`-normal-mapa.jpg`, claro = pisca); amostras em JPG; linha `ZXESTAVEL` no log; cerca de 80 s | só 10 h e céu limpo; a câmera translada em linha reta, não gira; **nunca reprova** (sai com 0); lê a janela, então o número muda com o tamanho dela; os CSV só são gravados no fim | `StabilityBench.cs` |
| `-zxestavel -zxcausas` | repete tudo em seis variantes (`normal`, `sem-vento`, `sem-sombra`, `relogio-parado`, `sol-parado`, `msaa8`): separa a causa da cintilação | cerca de 6 vezes mais demorado (uns 8 min pela conta; não rodado): passe `--tempo 900` ao `bateria.py`, porque o limite padrão de 420 s fecharia o jogo antes de gravar os CSV. Só a variante `normal` salva quadros | `StabilityBench.cs` |
| `-zxseco` | troca de nível de detalhe sem dissolver, **sem cobertura por alfa nas folhas** e, no `-zxestavel`, com MSAA 2x | diagnóstico: a diferença para a rodada normal soma as três coisas; não atribua tudo à troca de nível | `InstancedNature.cs`, `StabilityBench.cs` |
| `-zxsoltos` | além de ser a captura dos objetos soltos (`AGENTS.md`), desliga a junção das células distantes da natureza | nome repetido: uma captura com `-zxsoltos` desenha a vegetação longe de outro jeito | `InstancedNature.cs` |
| `-zxarvores` | 27 espécies de árvore (55 modelos; `-zxparte flora` salva só a flora e as modeladas), níveis, a troca a 45 e 150 m, o vale de dia, tarde e noite; tabela `ZXARVORES` de triângulos | fora da tela, **sem MSAA** | `TreeBench.cs` |
| `-zxvistas` | cada mirante e mais 13 pontos; 10 h, menos `pouso_noite` e `pouso_fogo` (21,75 h); linha `ZXVISTAS` com triângulos e lotes da natureza | fora da tela, **sem MSAA** | `BuildCapture.cs` |
| `-zxarbusto` | herói atravessa um arbusto às 10 h: `-andar-000..149` (câmera fixa, de lado), `-correr-000..074` (câmera do jogo), `-dentro`, `-arvore-1..5`; salva um quadro sim, um não | pela janela | `FoliageRustle.cs` |
| `-zxsky` [`-zxsample`] | 528 quadros a 24/s em seis tomadas: aurora, dia, poente, anoitecer, herói andando ao poente e, do 480 em diante, céu da noite e os climas; `<nome>.csv` com hora, altura do sol, ambiente e luz | a hora muda a cada quadro e a câmera gira e corta (seção 6): serve para ver degrau de luz dentro de cada tomada, não cintilação | `BuildCapture.cs` |
| `-zxsquall` [`-zxsample`] | chuva, tempestade com um raio (quadro 125) e chuva de novo; 336 quadros a 24/s; CSV com vento e exposição | um raio só, sem combate; hora, clima e câmera trocam de uma vez nos quadros 078 e 167 | `BuildCapture.cs` |
| `-zxfield` | 192 quadros a 24/s no vale, mais `-hora17`, `-hora23`, `-hora12` (chuva); linha `Vale 4s` | o custo dessa linha é com **VSync ligado**: não compare | `BuildCapture.cs` |
| `-zxgrove` [`-zxplain`] | uma pereira às 7,72 h, 120 quadros a 24/s (5 s de jogo); `-zxplain` desliga os raios de sol | a câmera desliza e gira em volta da árvore: não serve ao `cintilacao.py`, que pede câmera parada (rodado em 23/12/2026 em `Builds/vis/base-3/pereira`: 100% de pixels instáveis e o aviso de câmera em movimento) | `BuildCapture.cs` |
| `-zxhero` | até 14 retratos às 10 h (frente, esquerda, costas, direita, rosto, perfil, cinto, bolsa, botas; bainha e quatro do arco se a arma existir), depois tarde (17,8 h) e noite (23 h) | | `BuildCapture.cs` |
| `-zxprofile` | 180 quadros a 30/s em meia-volta de um perfil ao outro pela frente do rosto, 15,5 h, **luz do mundo** | uma hora só | `BuildCapture.cs` |
| `-zximpact` [`-zxelement`] | golpes recebidos, guarda, guarda perfeita, golpe básico e pesado: `-000..389` a 24/s (16 s de jogo; a execução levou 45 s); com `-zxelement`, fogo, gelo, raio e vento | a câmera é roteirizada e passeia em volta do herói (o "tremor" do `estabilidade.py` mede esse passeio); sem inimigo em cena | `BuildCapture.cs` |
| `-zxduel`, `-zxdodge` | duelo com uma sentinela de treino, pela câmera do jogo com a trava de mira (216 quadros a 24/s); esquiva | o inimigo não é uma criatura do vale | `BuildCapture.cs` |
| `-ilha -zxrunas` | impactos de raio e fogo, capim em chamas, corrente de ar: `-000..429` a 24/s | não lança a runa: o projétil não aparece | `BuildCapture.cs` |
| `-zxink` [`-zxinkretrato`] | traço e luz do herói em passes separados, `pxPorMetro` por vista, tempo de parede por desenho com e sem contorno (cronômetro de CPU, não tempo de GPU) | **não roda com Kaya nem Anahí**: exige o componente `HeroLocks`, que só o herói antigo recebe. Rodada em 23/12/2026: saída 1 e "Ink capture requires the valley hero..." no log. Para o traço dos heróis de hoje use `traco-por-distancia.txt` e `contorno.py` | `InkCapture.cs` |
| `-zxbench <pasta>` (sem `-zxshot`) | custo em cada mirante (3 s) e num sobrevoo de 60 s; `bench.csv`, `bench.txt` (máquina, placa, memória de CPU) e uma foto `bench-<mirante>.png` | 93 s de medida mais a carga, pela conta do código. Na bateria escreva `"bench:-zxbench"`: ela passa a pasta | `RegionBenchmark.cs` |
| `-zxbench <pasta> -zxcusto` | liga e desliga grupos (inimigos, aves, borboletas, beira do caminho) em 3 mirantes; `custo.csv` em ms de CPU da thread principal, sem a espera pela placa | perto de 4 min só de medida, pela conta do código: `--tempo 900` | `RegionBenchmark.cs` |
| `-zxsaida <exe>` | **no editor em batch**: grava o build em outro caminho, sem apagar o atual | é como se guarda o "antes" | `WindowsBuild.cs` |

As capturas de criatura (`-zxgoblin`, `-zxbugio`, `-zxslime`, `-zxandira`, `-zxflamirubu`, `-zxmapinguari`, `-zxcamp`)
reprovam por regra de jogo (golpeou, acertou, virou pó). **Nenhuma mede a imagem**; as fotos delas são para o olho.

## 6. Sequências de quadros seguidos (para o que só aparece em movimento)

`-zxponto` não tira rajada: duas `foto` iguais ficam a uns 25 quadros de jogo uma da outra. Para medir o que pisca é
preciso quadro seguido, e quem dá isso são as sequências próprias. `--qps` é o que se passa a `estabilidade.py`.

| Sequência | Quadros | qps | Câmera | Serve a |
|---|---|---|---|---|
| `-zxestavel` | mede dentro do jogo | 60 | translada em linha reta: de lado no `lento`, para a frente no `andando` e no `correndo` | C1 (o número já sai no CSV) |
| pomar correndo do `-zxestavel` | 240 seguidos, em JPG | 60 | para a frente a 7 m/s | `estabilidade.py --qps 60` |
| amostras `-parado-` do `-zxestavel` | 8 por lugar: pares de vizinhos a cada 15 quadros | 60 | parada | leitura grosseira com `cintilacao.py`, não uma sequência |
| `-andar-` do `-zxarbusto` | 150 | 30 | **fixa, de lado** | a única sequência longa de câmera parada: `cintilacao.py` com `--regiao` fora do herói |
| `-correr-` do `-zxarbusto` | 75 | 30 | a do jogo, atrás do herói | C1 de perto, pelo olho |
| `-zxgrove` | 120 | 24 | travelling: desliza uns 4 m de lado, chega 1 m mais perto e gira 19° em volta da pereira | C1 numa árvore, pelo olho e por `estabilidade.py`; **não** `cintilacao.py` |
| `-zxfield` | 192 | 24 | a do jogo | C1, C7 |
| `-zximpact` | 390 | 24 | roteirizada, passeia em volta do herói | C7, `estabilidade.py` |
| `-ilha -zxrunas` | 430 | 24 | roteirizada; troca de vista no quadro 082 | C7, `estabilidade.py` |
| `-zxduel` | 216 | 24 | a do jogo, com a trava de mira | C7, `estabilidade.py` |
| `-zxsquall` | 336 | 24 | roteirizada; corte com troca seca de hora e clima nos quadros 078 e 167 | C6, C7. O raio cai no 125: meça a tempestade com `--trecho 79-166` |
| `-zxsky` | 528 | 24 | seis tomadas; gira dentro de cada uma e, na quinta, segue o herói andando; corta em 096, 192, 288, 384, 480 e 492; o clima troca de uma vez em 492, 504 e 516 | C6: degrau de luz só **dentro** de cada tomada (`--trecho 0-95`, `96-191`, `192-287`, `288-383`, `384-479`). O `<nome>.csv` dá a luz quadro a quadro sem depender da câmera |
| `-zxprofile` | 180 | 30 | meia-volta de um perfil ao outro, pela frente | C3 em movimento |
| `-zxgait` | 2.500 e poucos, só em CSV; com `-zxtri`, três vistas em JPG | 60 | acompanha o herói, pista plana (sozinha deixa só `<nome>.csv`; o `bateria.py` aceita) | C10 e C11: `movimento.py marcha` e `gesto` |
| `-zxstride` | 500 | 30 | acompanha o herói no vale | C11: `Tools/measure_locomotion.py` no `<nome>.csv` |

O que os programas fazem com essas pastas:

- **Corte não é defeito.** Troca seca de câmera, hora ou clima conta como salto de luz e como estalo no
  `estabilidade.py`. Meça um bloco por vez com `--trecho INICIO-FIM` (o número é o do nome do quadro).
- **Mapa e folha não são quadro.** `cintilacao.py` e `estabilidade.py` deixam de fora, avisando, o arquivo de nome
  terminado em `-mapa`, `-lado`, `-zoom`, `-pisca`, `-marcado`, `-paleta` ou `-estalos`, ou começado por `folha-`
  (`--tudo` inclui): é o caso do `-normal-mapa.jpg` que o `-zxestavel` grava junto dos quadros. Dê às suas saídas
  um desses nomes. O `-zxqueda` grava fotos de verdade terminadas em `-lado`: nesses dois programas, `--tudo`; em
  `contorno.py`, `paleta.py` e `xadrez.py`, dê o arquivo pelo nome (vindo de pasta ou curinga, fica de fora).
- **Amostra não é sequência.** Nas amostras do `-zxestavel` os programas avisam que a numeração muda de passo. No
  pomar parado, em 23/12/2026, `cintilacao.py --regiao copas=0,0,1,0.5 --regiao chao=0,0.6,1,1` deu 0,16% de pixels
  piscando nas copas e 5,25% no chão. As seis fotos `-mov-1..6` do `-zxqueda` (câmera fixa) são outra leitura grosseira.
- **Padrão parado** (copa pontilhada em xadrez) nenhuma sequência mostra: `xadrez.py` mede numa foto só.
- **Efeito curto.** A 24 quadros por segundo um efeito de 0,07 a 0,16 s cabe em 2 a 4 quadros. A sequência prova
  que ele não pisca a tela e não estala; **não** prova que ele se lê bem: olhe a folha de contato dos quadros em
  volta do golpe e peça ao dono para ver no jogo.

## 7. Custo do quadro, GPU e memória

O que o jogo mede: **tempo de parede do quadro inteiro** (`Time.unscaledDeltaTime`), na resolução da janela, em
build normal. Não é tempo de GPU. O VSync é desligado na primeira medida e **não é religado** até o jogo fechar
(`medir`, `-zxvale`, `-zxqueda`, `-zxlago`, `-zxmoradores`, `-zxbench`): daí em diante o jogo roda solto, e o uso de
GPU amostrado numa captura com `medir` não se compara com o de uma captura sem. Onde sai:

| Onde | Linha ou arquivo | Tipo no `custo.py` |
|---|---|---|
| ordem `medir` do `-zxponto` | `Custo <nome>: X ms (95%: Y)` | `medir (mediana)` |
| `-zxvale` | `Vale: feira de dia\|noite, quadro mediano X ms, p95 Y ms (LxA)` | `-zxvale (mediana)` |
| `-zxqueda` | `Queda: quadro mediano X ms, p95 Y ms (LxA)` | `-zxqueda (mediana)` |
| `-zxlago -zxparte custo` | `Lago, <vista>: quadro mediano X ms, p95 Y ms, pior Z ms, ...` | `-zxlago (mediana)` |
| `-zxmoradores -zxparte custo` | `Moradores: custo do quadro na praça, com X ms, sem Y ms (medianas de N)` | `-zxmoradores (mediana)`, duas medidas |
| `-zxcabelo` | `Cabelo <nome>: ... custo X ms.` (só a simulação do cabelo, no processador) | `-zxcabelo (média, só a simulação)` |
| `-zxbench` | `bench.csv` (`trecho;quadros;media_ms;p95_ms;pior_ms;fps_medio;lotes_natureza;instancias_natureza`; aqui `media_ms` é a **média**) e `bench.txt` | `bench (média)`, `bench.txt (memória de CPU)` |
| `-zxbench -zxcusto` | `custo.csv`, com as mesmas colunas; aqui `media_ms` é a **mediana**, em ms de CPU da thread principal | `custo.csv (mediana, só processador)` |
| `-zxfield` | `Vale 4s: ...`, com VSync ligado | `-zxfield (mediana, VSync ligado)`, fora da comparação |
| `bateria.py --gpu` | `bateria.json` | `memória de vídeo (pico)` |

`custo.py <pasta>` lista o que achou na rodada, com o tipo de cada número; com `--antes`, `--depois` e `--piso`
(comando inteiro na seção 8) compara e marca o que passou do ruído. Não misture tipos: a média do bench não se
compara com a mediana do `medir`, nem o `custo.csv` (só processador) com o tempo de parede. As medidas casam pelo
nome: use os mesmos nomes de captura nas rodadas.

**Como medir para valer.** A placa costuma estar ocupada por outros programas: um número sozinho não diz nada.

- **Uma janela do jogo por vez.** Com duas, cada medida divide a placa com o outro jogo. O `bateria.py` já roda
  sozinha a captura com `medir`, `-zxbench` ou `-zxcusto`. As que escrevem custo de outro jeito (`-zxvale`,
  `-zxqueda`, `-zxlago`, `-zxcabelo`, `-zxmoradores`) ele **não** separa: rode com `--paralelo 1` (senão só avisa depois).
- **Outras sessões.** "Sozinha" vale para as janelas desta bateria. Em captura de custo ou com `--gpu`, ela avisa
  quantos Unity e jogos de outras sessões havia no início e no fim: se havia, a placa não estava livre; repita.
- **Antigo e novo um logo depois do outro**, com a mesma janela, e o antigo de novo para saber quanto duas medidas
  iguais já diferem hoje: é o `--piso` do `custo.py`, que pode vir mais de uma vez. Abaixo desse ruído é "igual".
- **Sem `--piso` o ruído é suposto em 25,6%**, e o veredito diz "suposto". É o pior medido em 23/12/2026 no mesmo
  executável: 4,96 (Kaya), 4,55 (Anahí) e 3,95 ms (Kaya) na mesma vista (`traco-40m`), cada medida com outra janela
  do jogo aberta. Ruído de uma janela só, com o mesmo herói, ainda não foi medido.
- **Um piso só é uma amostra só.** Com essas três medidas, `--antes` 4,96, `--depois` 3,95 e um `--piso` de 4,55
  deram ruído de 8,3% e o veredito "mais barato", sem mudança nenhuma. Quando o custo decide, meça o antigo mais duas
  vezes (`antes-2` e `antes-3`) e passe os dois pisos.
- **Memória de vídeo se lê pelo pico**, e a diferença só conta acima de 50 MB. Em captura curta a mediana cai na
  subida da carga: nas oito capturas da base (15 a 31 s), pico de 1038 a 1049 MB e mediana de 383 a 1038 MB.

**GPU e memória de vídeo, sem mexer no jogo.** `bateria.py --gpu` amostra a memória de vídeo dedicada e o uso do
motor 3D do processo do jogo pelos contadores de GPU do Windows (não dependem do idioma do sistema). Sai uma amostra
a cada 2 s, mais ou menos, porque cada leitura abre um PowerShell, e a primeira vem perto dos 5 s: captura de 15 s
tem 6 ou 7 amostras e um pico de menos de 2 s pode escapar. Fica em `<nome>-gpu.csv` e, no `bateria.json`, como
`vram_pico_mb`, `vram_patamar_mb` (mediana das amostras com pelo menos 90% do pico) e `amostras`. Diz se uma mudança
aumentou a memória de vídeo ou encostou a placa em 100%; não diz qual desenho custa mais. `gpu.py` faz o mesmo para
um jogo já aberto (com mais de um aberto, pede `--pid`).

**O que não existe hoje:** tempo de GPU por quadro, contagem de chamadas de desenho e de trocas de material, e
triângulos fora da natureza instanciada. Para isso, RenderDoc (seção 10) ou código novo no jogo
(`references/especialistas/8-desempenho.md`).

Meta: não há meta oficial. A referência provisória do projeto é 60 quadros por segundo a 1080p numa placa média
(`Docs/Regiao-Vale-Inicial.md`). Pergunte ao dono antes de tratar um número como reprovação.

## 8. Antes e depois: como guardar o "antes"

O antes é **capturado e medido no mesmo dia, antes de editar**. A base de 23/12/2026 é ponto de partida, não
substitui a medida do dia. A comparação precisa de dois executáveis; escolha um caminho **antes** de mudar o jogo:

1. **Copiar só o jogador** (808 MB em 23/12/2026) e fazer o build normal por cima do atual. É o mais simples.
   ```
   mkdir -p "Builds/vis/<assunto>/exe-antes" && cp -rp Builds/Windows/Exzel.exe Builds/Windows/UnityPlayer.dll Builds/Windows/UnityCrashHandler64.exe Builds/Windows/dstorage.dll Builds/Windows/dstoragecore.dll Builds/Windows/Exzel_Data Builds/Windows/MonoBleedingEdge Builds/Windows/D3D12 "Builds/vis/<assunto>/exe-antes/"
   ```
   Não copie `Builds/Windows` inteira: ela guarda capturas e logs de outras sessões e tinha 13 GB nesse dia. O `-p`
   mantém as datas; sem ele a cópia ganha a hora de hoje e a marca do build deixa de dizer de quando é o executável.
2. **Gerar o novo em outro lugar**: acrescentar `-zxsaida "D:\19 - Zeldexile\Builds\vis\<assunto>\exe-depois\Exzel.exe"`
   ao comando de build. O atual fica intacto; **mas o dono testa em `Builds/Windows`**, então no fim ainda é preciso o
   build normal.

**Antes do build.** O build é um Unity em batch e leva junto o que outras sessões editaram no checkout. Liste os
processos (só abra com menos de 2 Unity em batch de outras sessões, total até 5, nenhum jogo de `Builds/Windows`
aberto e sem `Zeldexile/Temp/UnityLockfile`) e o que mudou desde o build atual (`find ... -newer`): os comandos
estão em `references/ciclo.md`, passo 1, item 7, e passo 5. Se algo alheio toca a imagem, o antes honesto é um
build do checkout atual, feito com `-zxsaida` antes da sua edição; senão, diga no relatório o que mais entrou.

**De quando é o executável.** A data do `Exzel.exe` não muda a cada build, e nem todo build regrava
`Exzel_Data/globalgamemanagers`, que é o que o `bateria.json` guarda em `build`: em 23/12/2026 esse arquivo estava
com 18:12, e `Exzel_Data/boot.config` e `Exzel_Data/Managed/Zeldexile.Runtime.dll`, de um build posterior, com
18:26. A marca é **o mais novo dos três**: uma captura ou uma base só vale para o executável atual se for mais nova.

Depois: a mesma bateria nos dois executáveis (`--exe Builds/vis/<assunto>/exe-antes/Exzel.exe --saida .../antes` e,
sem `--exe`, `.../depois`) e mais uma vez no antigo (`.../antes-2`) para o piso de ruído; para custo, duas
(`.../antes-3`, seção 7). Então:

```
python .claude/skills/salceda-stylized-rendering-director/scripts/comparar.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2 --saida Builds/vis/<assunto>/comparacao
python .claude/skills/salceda-stylized-rendering-director/scripts/comparar.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2 --filtro traco-25m --regiao 0.492,0.471,0.508,0.536 --saida Builds/vis/<assunto>/comparacao/traco-25m
python .claude/skills/salceda-stylized-rendering-director/scripts/custo.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2 --piso Builds/vis/<assunto>/antes-3
```

`comparar.py` responde três perguntas: a mudança **entrou** no executável; ficou **onde devia**; e **estragou outra
coisa** (pares que mudaram sem dever). Abra os `-lado.jpg` dos pares que mudaram: o número só diz onde olhar.

- **O par casa pelo nome do arquivo.** Antes, depois e piso precisam do mesmo nome de captura e do mesmo `--herois`:
  `traco-kaya-traco-25m` não casa com `traco-traco-25m` (`Builds/vis/base-2`, tirada sem `--herois`, não casa com
  `Builds/vis/base`). Piso que não casa com nenhum par é avisado, e o veredito sai sem piso.
- **Veredito.** `IGUAL`, `dentro da variação natural` ou `mudou (por ...)`, com as medidas que passaram do limite:
  `mudou%`, `dif%`, `d_luz`, `d_sat`, `ssim`. A regra está no `--help`.
- **"Tudo igual" só prova que a mudança não entrou quando a coisa mudada ocupa boa parte do quadro.** Figura pequena
  (herói a 15 m ou mais, criatura ao longe, um traço) não move as medidas do quadro inteiro: compare só a caixa, com
  `--regiao`. A caixa vem no comentário do roteiro; é uma por rodada (`--filtro` escolhe a foto, e cada caixa tem a
  sua `--saida`). Medido em 23/12/2026 nas fotos de traço da base, com o herói inteiro trocado (Kaya por Anahí): a
  25 e a 40 m o quadro inteiro saiu `dentro da variação natural` (`mudou%` 0,070 e 0,025) e a caixa do roteiro,
  `mudou` (48,9 e 49,5).
- **Mudança leve no quadro inteiro** (grade de cor, névoa, exposição) não move o `mudou%`: leia `dif%`, `d_luz` e
  `d_sat` contra o piso. Uma foto da base clareada 4% saiu com `mudou%` 0,000 e veredito `mudou (por dif%, d_luz)`.
- `--saida` não pode ser a própria pasta de `--antes`, `--depois` ou `--piso`. Toda imagem das pastas entra na
  tabela, inclusive folha ou traço marcado guardado junto das capturas.

Se não houver "antes" (a mudança já foi feita), diga isso no relatório e compare com o `git stash` da mudança só se
o dono pedir; não reverta arquivos de outras sessões para fabricar um antes.

## 9. Mirantes e lugares com nome

**Mirantes** (`shots` em `Zeldexile/Assets/Zeldexile/Resources/World/Regions/vale_inicial.json`; usados por
`-zxbench`, `-zxvistas`, `-zxarvores` (seis deles: `entrada`, `bosque`, `pomar_lago`, `mirante`, `arvore_ancia` e
`vale_amplo`) e pelo roteiro da matriz): `entrada` (500, 104) · `vale_amplo` (492, 772) · `pomar_lago` (600, 214) ·
`ponte_riacho` (462, 556) · `bosque` (164, 520) · `margem_rasa` (742, 268) · `mirante` (506, 884) · `borda`
(960, 610) · `cachoeira` (312, 760) · `peninsula` (700, 600) · `arvore_ancia` (404, 410). Números em (u, v). O herói
nasce em (503, 116), virado para o rumo −12.

**Lugares de `-zxvale -zxlocal A,B`** (`ValleySites.cs`): `Market` (394, 238) · `TravellersRest` (562, 175) · `Pier`
(648, 296) · `Square` (372, 214) · `KitchenGarden` (364, 301) · `Well` (601, 206) · `Lookout` (515, 794) ·
`DroverCamp` (445, 762) · `Harvest` (787, 268) e outros no arquivo.

Ao escolher onde fotografar, prefira um mirante: as medidas antigas do projeto estão neles. A matriz é a exceção:
aponta a câmera para um alvo 40 m à frente, com a altura contada do chão do alvo, e em terreno inclinado o
enquadramento não é o do `-zxbench` nem o do `-zxvistas`. O `medir` dela só se compara com outra rodada da matriz.

## 10. RenderDoc

O servidor `renderdoc-mcp` está instalado (ferramentas `mcp__renderdoc-mcp__*`) e é o que responde "qual desenho
custa", "quantas chamadas", "o que esse shader recebeu": `capture_frame`, `get_stats`, `list_draws`,
`get_pipeline_state`, `get_shader`, `pixel_history`, `debug_pixel`, e `diff_open` / `diff_framebuffer` / `diff_stats`
entre duas capturas. Só funciona com o jogo aberto com `-force-d3d11`; o arquivo sai com sufixo `_frameN`; feche só
a cópia do jogo que o servidor abriu. Conta como uma janela do jogo. `shader_replace` troca um shader ao vivo dentro
da captura: bom para testar uma hipótese **antes** de gastar um build, nunca no lugar dele. **Nada desta seção foi
executado na revisão de 23/12/2026**: `-force-d3d11` e o sufixo vêm da nota de memória do projeto.

## 11. O que a bancada ainda não faz

Pedem código no jogo, e por isso não são feitos por conta própria; proponha ao dono quando a falta atrapalhar:

| Falta | Menor mudança | Destrava |
|---|---|---|
| rajada de quadros seguidos num ponto qualquer | ordem `rajada nome n` em `PlacesCapture.cs` | C1 e C7 fora dos cinco lugares fixos |
| contraluz em movimento | a rajada acima, com o sol atrás do herói e ele andando | C4 em movimento; hoje só o dono olhando no jogo |
| câmera do jogo atrás do herói em qualquer rumo, na hora do nome | `world.Motor.CameraRig.Face(rumo)` na ordem `heroi` de `PlacesCapture.cs`, e a ordem `jogo` reaplicar a hora | C4 e C5 na vista em que o dono joga |
| herói armado no `-zxponto` | ordem que chame `PlayerCharacter.TakeUpArms()` em `PlacesCapture.cs` | traço e cor da arma e do equipamento (`TravelGearInk.shader`) nas fotos de roteiro |
| cintilação em outra hora, clima e com a câmera girando; reprovar por limite | parâmetros em `StabilityBench.cs` | C1 na chuva, ao amanhecer e ao anoitecer |
| máscara por classe (personagem, cabelo, pele, folhagem, traço) no mesmo quadro | shader de substituição por etiqueta | C2, C3, C4 e C5 medidos sem caixa à mão |
| estúdio de fundo liso com sol comandado por ângulo | uma cena de vitrine com ordens de sol | C2, C3 e C4 sem árvore na frente |
| tempo de GPU, chamadas de desenho, memória de vídeo no log | `FrameTimingManager` e `ProfilerRecorder` em `medir` e no `-zxbench` | C8 com número de GPU |
| luta repetível com vários inimigos e efeitos | uma captura de "combate cheio" | C7 no caso que mais importa |
| herói parado por 40 s, câmera fixa, com os ossos em CSV | uma captura de repouso, no molde do `-zxgait` | C12 nos heróis: laço, gesto raro, soltura ao primeiro toque |
| golpe do herói de câmera fixa e fundo liso, 60/s | a pista do `-zxgait` com um golpe por arma | C10: ritmo, silhueta e quadros do comando ao contato |
| filme de qualquer captura | levar o `-zxfilme` do `-zxtroll` para o `BuildCapture` | julgar ritmo sem o dono abrir o jogo |
| congelar vento, água e partículas | reaproveitar as chaves de `-zxcausas` como ordens do roteiro | piso de ruído quase zero no antes e depois |
