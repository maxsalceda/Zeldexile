# O ciclo de autocrítica, passo a passo

O desenho que o dono pediu é este, e a skill o segue sem pular etapa:

```
analisar o projeto → identificar a deficiência → pesquisar a técnica → implementar → executar o jogo
      ↑                                                                                   ↓
      └──────── não ──── critérios atingidos? ←── avaliar imagem e custo ←── capturar imagens e sequências
                                │
                               sim → validar e documentar
```

A regra que dá sentido ao resto: **compilar não é concluir**. Um shader que compila pode sair rosa no executável,
pode nem estar no material que o jogo usa, pode ficar certo ao meio-dia e errado na chuva. Só a imagem tirada do
executável, aberta e olhada, diz se a mudança fez o que devia. Por isso cada volta termina numa captura, e a
primeira captura acontece **antes** de qualquer mudança.

Os passos vão de 0 a 9, com o mesmo número no `SKILL.md`. Os comandos rodam da raiz do repositório; `<assunto>` é
o nome da volta (`traco-de-longe`, `cabelo-contraluz`). Nem todo pedido pede a volta inteira: veja "Voltas curtas"
no fim antes de começar.

## Volta completa

### 0. Entender o pedido e escolher o dono do problema

Diga em uma frase o que vai mudar na imagem e para quem olha de onde ("o cabelo da Anahí contra o sol da tarde
vira uma mancha; quero ler as mechas"). Se não conseguir dizer, ainda não há o que implementar: capture e olhe
primeiro. Pela frase, escolha o especialista (tabela do `SKILL.md`). Em movimento, a frase é a lista de poses e tempos e
diz a intenção ("freia, o tronco passa do pé, segura, volta em 0,4 s: quase caiu"); o antes e o depois são a sequência
inteira, no mesmo passo de tempo, e o que só se sente ao vivo vai em "O que testar no jogo".

**Leia só o que o pedido usa** (a lista completa está no `SKILL.md`, "Quem responde"): do especialista, o sumário ou
resumo do topo, a linha do sintoma na seção 4 e as seções que ela aponta; da rubrica, "Como ler os critérios", "Escala de
prova" e as checagens tocadas, mais C8 e C9; da bancada, as seções 1, 2 e 8 e a da captura usada. O diagnóstico
datado (`diagnostico/<n>-<nome>.md`) só entra quando a volta ataca ou audita uma deficiência já descrita: leia o
item dela, não o arquivo.

**O pedido já diz a direção?** Se o dono pediu "mais fino de longe", "mais claro", "mais suave", isso é a decisão
de arte, mesmo que o especialista liste o assunto em "só o dono decide". Implemente a menor versão, mostre o par
antes e depois e ponha em "Ficou para depois" os números que ele ainda pode querer mexer. Pare para perguntar
antes do build só quando houver dois caminhos de aparência incompatíveis. Dúvida que não muda a direção (o número
exato, onde foi que ele viu) vai como pergunta no relatório, não como parada.

### 1. Capturar e medir o "antes", hoje, antes de editar

O antes é **do dia**: capturado e medido antes de qualquer arquivo do jogo mudar. A base de 23/12/2026
(`diagnostico/base-2026-12-23.md`, imagens em `Builds/vis/base`, `base-2` e `base-3`) é ponto de partida para saber
o que esperar. Ela não substitui a medida de hoje, e citar a tabela dela no lugar do antes não vale.

1. **Escolha as checagens** de `references/rubrica.md` que a mudança pode tocar. Toda mudança toca a **C9** (antes e
   depois) e quase toda toca a **C8** (custo). Mudança em shader compartilhado toca tudo que usa aquele shader: se vai mexer em shader ou include
   compartilhado, liste **já** quem o usa (a busca do passo 4) e ponha uma captura de cada classe na bateria do
   antes. A mesma linha de comando vale para o antes, o depois e os pisos.
2. **Veja se há vaga e o que vai rodar**, sem abrir nada (`--ensaio` não grava e responde `vaga agora: sim` ou
   `vaga agora: não (motivo)`; leia a linha, porque o código de saída do
   ensaio não muda com a vaga: 0 se os roteiros conferem, 1 se não):
   ```
   python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --ensaio --saida Builds/vis/<assunto>/antes --herois kaya,anahi --gpu "traco:-zxponto roteiros/traco-por-distancia.txt"
   ```
   Sem vaga: "Voltas curtas", item "Sem vaga". Não force.
3. **Rode a bateria** tirando o `--ensaio`, com `--espera 3` (o padrão de 20 minutos passa do limite de um comando
   em primeiro plano) e os dois heróis quando houver personagem na imagem. Roteiro feito para a volta vai em
   `Builds/vis/<assunto>/<nome>.txt`, nunca em `roteiros/` da skill. Captura longa pede `--tempo` (passo 6).
4. **Abra as imagens.** Monte folhas com `folha.py` e olhe. Escreva o que vê, não o que esperava ver. Se o defeito
   que motivou o pedido não aparece na captura, a captura está errada (hora, distância, lado da luz, herói) ou o
   defeito não existe: resolva isso antes de mexer no jogo.
5. **Meça agora**, com o programa da checagem (`contorno.py`, `paleta.py`, `cintilacao.py`, `estabilidade.py`,
   `xadrez.py`, o CSV do `-zxestavel`), e guarde os números com `--json` dentro de `Builds/vis/<assunto>/antes`. O
   roteiro traz a caixa de cada foto num comentário. Exemplo, o traço a 15 m nos dois heróis:
   ```
   python .claude/skills/salceda-stylized-rendering-director/scripts/contorno.py --regiao heroi=0.486,0.452,0.514,0.560 --json Builds/vis/<assunto>/antes/traco-15m.json Builds/vis/<assunto>/antes/traco-kaya/traco-kaya-traco-15m.png Builds/vis/<assunto>/antes/traco-anahi/traco-anahi-traco-15m.png
   ```
   As mesmas `--regiao` valem para todas as imagens da chamada: uma distância por chamada no traço; na cor, a
   vista fixa separada da foto `-jogo`.
6. **Guarde o executável antigo**, se a volta vai ter build. Sem ele não há piso de ruído nem custo comparado.
   Copie só o jogador (808 MB medidos em 23/12/2026; a pasta `Builds/Windows` inteira tem mais de 12 GB, quase
   tudo captura antiga), com `-p` para manter as datas dos arquivos:
   ```
   mkdir -p "Builds/vis/<assunto>/exe-antes"
   cp -rp Builds/Windows/Exzel.exe Builds/Windows/UnityPlayer.dll Builds/Windows/UnityCrashHandler64.exe Builds/Windows/dstorage.dll Builds/Windows/dstoragecore.dll Builds/Windows/Exzel_Data Builds/Windows/MonoBleedingEdge Builds/Windows/D3D12 "Builds/vis/<assunto>/exe-antes/"
   ```
   O outro caminho é gerar o build novo em outro lugar com `-zxsaida` (bancada, seção 8); no fim o dono ainda
   precisa do build normal em `Builds/Windows`.
7. **Liste o que já mudou no checkout desde o build atual**, porque outras sessões editam a mesma pasta e o build
   novo leva tudo junto (Bash):
   ```
   MARCA=$(ls -t Builds/Windows/Exzel_Data/globalgamemanagers Builds/Windows/Exzel_Data/boot.config Builds/Windows/Exzel_Data/Managed/Zeldexile.Runtime.dll | head -1)
   find Zeldexile/Assets/Zeldexile Zeldexile/ProjectSettings -newer "$MARCA" -type f ! -name "*.meta"
   git status --short <arquivo que você vai editar>
   ```
   Se algo alheio toca a imagem, o antes honesto é um build do checkout de agora, feito **antes** da sua edição,
   com `-zxsaida "D:\19 - Zeldexile\Builds\vis\<assunto>\exe-antes\Exzel.exe"` no lugar da cópia do item 6 (é um
   build: vale o passo 5); se não der, diga no relatório o que mais entrou no build. Se o arquivo que você vai
   editar tem mudança alheia não commitada, não misture nem reverta: avise.

**A marca do build.** O `Exzel.exe` não muda de data a cada build (em 23/12/2026 ele tinha data de 19/12). O
`bateria.json` guarda em `"build"` a data de `Exzel_Data/globalgamemanagers`, mas nem todo build regrava esse
arquivo: em 23/12/2026 o build das 18:26, que só tinha três arquivos de C# novos, regravou
`Exzel_Data/Managed/Zeldexile.Runtime.dll` e `Exzel_Data/boot.config` e deixou o `globalgamemanagers` com 18:12.
Por isso a marca é **o mais novo dos três**, como no comando acima. Uma captura ou uma base vale para o executável
atual quando é mais nova que essa marca. (Às 20:57 do mesmo dia saiu outro build, que regravou os três: a base de
23/12, fotografada das 18:47 às 19:51, é anterior a ele.)

**A base serve?** Se `Builds/vis/base/<captura>-<herói>/` tem a captura e os arquivos são mais novos que a marca,
a base é do mesmo executável: use-a para saber o que esperar, e capture de novo mesmo assim. Se são mais velhos
que a marca (é o caso da base de 23/12 desde o build das 20:57), a base é de outro executável: serve para saber o
que esperar, nunca como prova do executável atual. Limites da base de
23/12: a contraluz tem os nomes antigos (`contraluz-jogo-*`, 8 fotos, sem o plano `ceu`); o rosto de
`Builds/vis/base` é do enquadramento antigo (o novo está em `base-3`); o custo foi medido com outra janela do jogo
aberta junto.

**Capturas que não provam o que parecem** (detalhe na bancada, seções 3, 5 e 6):
- `-zxcabelo`, `-zxrosto` e `-zxkaya` prendem a luz à lente: não provam contraluz nem sombra de sol no rosto. Para
  isso, os roteiros `cabelo-contraluz.txt` e `rosto-volta-da-luz.txt`.
- `cintilacao.py` pede câmera parada. A única sequência longa assim é o trecho `-andar-000..149` do `-zxarbusto`
  (150 quadros, câmera fixa de lado; use `--regiao` fora do herói). As amostras `-parado-` do `-zxestavel` são
  pares a cada 15 quadros: leitura grosseira. `-zxgrove`, `-zxsky` e o trecho `-correr-` do `-zxarbusto` movem a
  câmera.
- `-zxink` não roda com Kaya nem Anahí (sai com código 1). O traço deles se mede com `traco-por-distancia.txt`.
- `-zxponto` deixa o herói de mãos vazias (lista `Unarmed` em `BuildCapture.cs`): a arma, que leva o traço de
  `TravelGearInk.shader`, não aparece nas fotos de roteiro.

### 2. Identificar a deficiência

Vá do sintoma à causa com a tabela "sintoma → causa provável → onde olhar" do especialista. Confirme a causa no
código (arquivo, propriedade, quem publica o valor) ou no RenderDoc quando a dúvida for "o que este desenho
recebeu". Separe três coisas, porque cada uma tem um remédio diferente:

- **valor** (a técnica existe, o número está errado para este material ou esta hora);
- **técnica** (falta um termo no shader, um passe, um canal na malha);
- **captura** (o jogo está certo e a foto engana: sem antisserrilhado, luz presa à lente, VSync ligado).

**O código lido pode ser mais novo que o executável fotografado.** Antes de explicar a imagem pelo código, confira
que o arquivo é mais antigo que a marca do build (`ls -l` nele e a `MARCA` do passo 1). Se for mais novo, é edição
ainda sem build, sua ou de outra sessão: diga isso e trate a causa como suspeita.

Escreva a hipótese em uma frase que possa ser desmentida por uma imagem: "a linha some a 25 m porque a largura
mínima em pixel não vale para este shader". Causa lida no código vale nota 1: vira nota 2 ou 3 quando uma captura
a confirma.

### 3. Pesquisar a técnica

Primeiro dentro de casa: outro shader do jogo já resolve isso? (O shader dos heróis tem recursos que o das criaturas
não tem, e o inverso.) Depois o repertório do especialista. Depois `references/fontes.md`. Só então a web, sem
nome do jogo, do dono ou caminhos locais na busca. Prefira a técnica que:

- cabe no Built-in com shader escrito à mão, hoje;
- não fere uma regra da casa (nada piscando, efeito sutil, troca de nível de detalhe nunca à vista);
- pode ser provada por uma captura que já existe;
- não fecha a porta da migração para URP (a conta de luz numa função de `.cginc`, não espalhada).

Referência externa é **de técnica**. Não se copia a aparência de um jogo existente, e não se copia texto ou código
de fonte sem licença clara.

### 4. Implementar

- A menor mudança que testa a hipótese. Uma coisa por volta: duas mudanças juntas tornam o antes e depois ilegível.
- Mudou shader ou include compartilhado? Liste antes, com busca pelo nome do shader e da propriedade em
  `Zeldexile/Assets/Zeldexile` (`Resources/Shaders`, `Scripts`, `Tests`): quem usa (`Shader.Find`, materiais);
  quem repete a mesma conta ou o mesmo padrão em outro shader (a curva do traço dos heróis mora em `HeroLine.cginc`, mas
  o `_OutlineWidth` padrão está em `ToonOutlineTextured`, `TravelGearInk` e `BowMagic`);
  e os testes que fixam a lei mudada (`Tests/PlayMode/HeroInkTests.cs` fixa larguras de traço).
- Cada classe afetada precisa estar na bateria do antes **e** na do depois, com o mesmo nome (o `comparar.py` casa
  por nome). Classe descoberta só agora: capture o antes dela pelo executável guardado, antes do build
  (`--exe Builds/vis/<assunto>/exe-antes/Exzel.exe --saida Builds/vis/<assunto>/antes`). O herói com um conjunto
  vestido entra com `"couro:-zxroupa vaqueiro -zxponto roteiros/traco-por-distancia.txt"` (o ensaio aceita; qual
  shader desenha o traço do conjunto vestido não foi conferido no executável). As peças de `TravelGearInk` (arma,
  escudo, arco) não têm captura de roteiro, porque o `-zxponto` deixa o herói de mãos vazias (bancada, seção 11):
  se a mudança as alcança, diga em Suposto que o traço delas não foi fotografado.
- Ajuste o teste que a mudança torna falso. Para saber qual, leia as asserções contra a lei nova (em
  `HeroInkTests.cs`, as de `"longe"`, a 12,14 m, pedem mediana de 1 a 2 px e traço que não some). Rodar o teste é
  um Unity em batch: vale a conferência de processos do passo 5, uma instância por vez, e enquanto ele roda
  nenhuma captura abre, nem a de outra sessão. O comando do `README.md` é de EditMode; para este teste a forma é a
  abaixo (PowerShell; montada a partir dele, não rodada na revisão de 23/12/2026). Se não rodou, diga em Suposto.
  ```
  & "C:\Program Files\Unity\Hub\Editor\6000.6.4f1\Editor\Unity.exe" -batchmode -projectPath "D:\19 - Zeldexile\Zeldexile" -runTests -testPlatform PlayMode -testFilter HeroInkTests -testResults "D:\19 - Zeldexile\Zeldexile\Logs\testes-traco.xml" -logFile "D:\19 - Zeldexile\Zeldexile\Logs\testes-traco.log"
  ```
- Outras sessões editam o mesmo checkout. Se um arquivo que não é seu não compila, espere e repita; não conserte
  nem reverta o arquivo alheio (nada de `git checkout`, `restore`, `reset`, `stash` ou `clean` para limpar o
  caminho).
- Hipótese de shader pode ser testada ao vivo com `shader_replace` do RenderDoc antes do build. Isso economiza
  voltas, e **não** substitui o passo seguinte.

### 5. Gerar o executável e executar

O build é um Unity em batch: entra no limite de processos como qualquer captura, e ninguém o confere por você.

1. **Diga ao dono, na conversa, que vai gerar `Builds/Windows`.** Confira que o executável antigo está guardado e
   liste de novo o que mudou no checkout (passo 1, itens 6 e 7): o que outra sessão editou nesse meio-tempo também
   vai no build.
2. **Liste os processos** (PowerShell) e veja se existe `Zeldexile/Temp/UnityLockfile`:
   ```
   Get-CimInstance Win32_Process -Filter "Name='Unity.exe' OR Name='Exzel.exe' OR Name='Zeldexile.exe'" | ForEach-Object { '{0}|{1}|{2}' -f $_.ProcessId, $_.Name, $_.CommandLine }
   Test-Path "Zeldexile/Temp/UnityLockfile"
   ```
3. **Só abra o build se:** houver menos de 2 Unity em `-batchmode` de outras sessões (linha com `AssetImportWorker`
   é importador, não conta aqui); o total de Unity (importadores incluídos) e jogos, mais o seu build e o
   importador dele, não passar de 5; nenhum jogo de `Builds\Windows` estiver aberto (o build regrava a pasta); e
   não existir `UnityLockfile` (Editor aberto neste projeto: peça para fechar). Unity ou jogo de outro checkout
   (`D:\zx-copia-kaya`, por exemplo) conta no total. Não feche processo que não é seu.
4. **Não deu?** Espere e liste de novo. Com jogo aberto em `Builds\Windows`, gere em outro lugar com `-zxsaida` e
   avise o dono de que `Builds/Windows` ainda está no executável antigo. Se a espera não cabe na volta, pare e
   diga o que falta.
5. **Rode o build** como manda o `AGENTS.md` (`WindowsBuild.BuildFromSavedScenes`) e leia o
   `Zeldexile/Logs/build.log`: `Exzel build: Succeeded` e nenhum erro de shader. Se falhar, o trabalho não está
   pronto e o relatório diz o erro. Erro em arquivo alheio: espere e repita. Rode-o em segundo plano ou com
   tempo limite de 10 minutos, nunca com o limite padrão de um comando em primeiro plano: em 23/12/2026, com tudo
   em cache, as etapas do build somaram 24 s (linha `PlayerBuildInfo` do `build.log`), fora abrir o Unity e
   importar; build que recompila shader leva mais e ainda não foi cronometrado (anote aqui quando medir). Build
   interrompido pode deixar `Builds/Windows` pela metade: só capture depois de ler `Exzel build: Succeeded`.

### 6. Capturar o "depois"

A **mesma** bateria, mesma janela, mesmos nomes de captura e o mesmo `--herois`, em `Builds/vis/<assunto>/depois`.
Logo em seguida, o executável antigo mais uma vez, para o piso de ruído das imagens e do custo:

```
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/depois --herois kaya,anahi --gpu --espera 3 "traco:-zxponto roteiros/traco-por-distancia.txt"
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --exe Builds/vis/<assunto>/exe-antes/Exzel.exe --saida Builds/vis/<assunto>/antes-2 --herois kaya,anahi --gpu --espera 3 "traco:-zxponto roteiros/traco-por-distancia.txt"
```

- **Custo se mede com uma janela só.** A bateria já roda sozinha a captura que tem `medir` no roteiro, `-zxbench`
  ou `-zxcusto` (imprime `medida de custo: sozinha`). As outras que escrevem custo no log (`-zxvale`, `-zxqueda`,
  `-zxlago`, `-zxcabelo`, `-zxmoradores`) ela não separa: passe `--paralelo 1`, senão só sai um aviso depois.
- **Um piso só é uma amostra só.** Em 23/12/2026 o mesmo executável, comparado com um piso, saiu "mais barato
  (ruído 8.3%)" (`Builds/vis/aa`: 4,96 e 3,95 ms na mesma vista). Quando o custo decide alguma coisa, meça o antigo
  duas vezes (`antes-2` e `antes-3`) e passe os dois em `--piso`.
- **Captura longa pede `--tempo`.** O padrão fecha o jogo aos 420 s com código 124, e os CSV do `-zxestavel` e do
  `-zxbench` só são gravados no fim: nada sobra. `-zxestavel` levou 80 s em 23/12; com `-zxcausas` são seis
  variantes (conta de 8 minutos, nunca cronometrada). Para ele e para `-zxbench -zxcusto`, use `--tempo 900`.
  Código 124 é o tempo limite, não defeito do jogo.
- **Janela fora de 1600x900** (`--janela`, para o teste de dois tamanhos) fica gravada no registro do Windows e o
  jogo do dono abriria nela: a bateria avisa. Termine com uma rodada no tamanho padrão.

### 7. Avaliar

Nesta ordem, porque cada passo decide se vale fazer o seguinte:

1. **Entrou?**
   ```
   python .claude/skills/salceda-stylized-rendering-director/scripts/comparar.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2 --saida Builds/vis/<assunto>/comparacao
   ```
   Tudo `IGUAL` ou `dentro da variação natural` onde devia mudar quer dizer que a mudança não chegou ao executável,
   ao material ou à captura, **desde que a coisa mudada ocupe boa parte do quadro**. Dois casos enganam:
   - **Figura pequena** (herói a 15 m ou mais, criatura ao longe, um traço). A caixa do herói a 15 m tem 0,3% do
     quadro; a 25 m, 0,1%. Medido em 23/12/2026 nas fotos de `Builds/vis/base`, com o herói inteiro trocado (Kaya
     por Anahí) a 25 m: o quadro inteiro saiu `dentro da variação natural` (mudou% 0,07) e a caixa saiu `mudou`
     (48,9%). Compare **só a caixa**, com a linha `comparar.py --regiao` que o roteiro traz em cada foto:
     ```
     python .claude/skills/salceda-stylized-rendering-director/scripts/comparar.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2 --filtro traco-25m --regiao 0.492,0.471,0.508,0.536 --saida Builds/vis/<assunto>/comparacao/traco-25m
     ```
     Uma caixa por rodada: `--filtro` escolhe a foto e cada caixa tem a sua `--saida`.
   - **Mudança leve no quadro inteiro** (grade de cor, névoa, exposição). O `mudou%` fica em zero. O veredito sai
     `mudou (por dif%, d_luz)`: leia `dif%`, `d_luz` e `d_sat` contra o piso (medido com +4% de exposição numa
     foto da base: mudou% 0,000, dif% 1,47, d_luz +0,016).

   Antes, depois e piso precisam do mesmo nome de captura e do mesmo `--herois` (`traco-kaya-traco-25m` não casa
   com `traco-traco-25m`), e `--saida` não pode ser a própria pasta de entrada. Só depois de olhar a caixa conclua
   que o build não levou a mudança; aí confira o `build.log` e a marca do build.
2. **Ficou onde devia?** Abra os `-lado.jpg` dos pares que mudaram (com `--regiao` ele mostra o recorte ampliado e
   onde a caixa fica no quadro). A diferença está na região esperada?
3. **Melhorou o que motivou o pedido?** A mesma medida do passo 1, agora no depois, com as mesmas caixas, e sempre
   o olho: a folha de contato lado a lado. Onde a rubrica tem tabela (C1, C2, C5), refaça a tabela inteira, antes
   e depois, nos dois heróis.
4. **Estragou outra coisa?** Pares que mudaram sem dever (o veredito `mudou` diz por qual medida); a outra heroína;
   outra hora; chuva; noite. E o que mais entrou no build (passo 1, item 7).
5. **Quanto custou?**
   ```
   python .claude/skills/salceda-stylized-rendering-director/scripts/custo.py --antes Builds/vis/<assunto>/antes --depois Builds/vis/<assunto>/depois --piso Builds/vis/<assunto>/antes-2
   ```
   Com `--piso`, o ruído de cada medida é o quanto o antes e os pisos diferiram hoje (nunca menos de 6%). Sem
   `--piso` o programa **supõe 25,6%** e escreve "suposto" no veredito: é o pior caso de 23/12/2026 no mesmo
   executável (3,95 e 4,96 ms na mesma vista, cada medida com outra janela do jogo aberta junto). Um veredito
   "suposto" não é medida de ruído: diga isso no relatório. Memória de vídeo (`bateria.py --gpu`) se compara pelo
   **pico**: mais de 50 MB para cima sai `MAIS MEMÓRIA`. O código de saída do `custo.py` é 0 mesmo com "MAIS CARO":
   leia os vereditos.

Avaliar é comparar com critério escrito (`references/rubrica.md`), não com gosto do momento. Onde a rubrica não tem
número, descreva o que o olho procura e o que viu.

### 8. Decidir

- **Critérios atingidos** → passo 9.
- **Não atingidos** → volte ao passo 2 com o que a captura ensinou. A hipótese estava errada, ou certa e
  insuficiente? Registre a tentativa em duas linhas para não repeti-la.
- **Três voltas sem avanço**, ou a correção pede uma decisão de arte que o pedido não deu, de orçamento ou de
  mudança na bancada → pare e leve ao dono: o que tentou, as imagens, as opções. Insistir às cegas gasta builds e
  não aproxima do gosto dele.
- **Melhorou uma coisa e piorou outra** → não é "pronto com ressalva": é uma troca, e quem escolhe é o dono. Mostre
  os dois lados com imagem.

### 9. Validar e documentar

- Os dois heróis conferidos quando há personagem; `AGENTS.md` cumprido (executável em `Builds/Windows` atualizado).
- Relatório no formato do `SKILL.md`, com as listas **Verificado** (medido e olhado) e **Suposto** (não conferido)
  separadas. O que ficou sem conferir entra em Suposto, com o motivo.
- **Mantenha a skill verdadeira.** Procure o valor ou a regra antiga em toda a skill e em `Docs/`, pelo nome da
  propriedade e pelo número, e corrija todos os lugares, não só o arquivo do especialista (o piso de 1,2 px do
  traço do herói, por exemplo, está escrito em quatro especialistas, três diagnósticos e em
  `Docs/Personagem-NPR.md`, e a tabela de C2 da rubrica é a medida dele):
  ```
  grep -rn "<propriedade ou valor antigo>" .claude/skills/salceda-stylized-rendering-director Docs
  ```
  No diagnóstico datado, risque o item resolvido com a data. Na rubrica, acrescente a base nova com a data,
  dizendo a foto e a caixa, sem apagar a antiga.
- Diga ao dono o que testar no executável: lugar (cds), hora, clima, herói, o que olhar. **A câmera do jogo vai de
  1,2 a 12 m do herói** (`ThirdPersonCamera.cs`) e a câmera livre `nc` o esconde: acima de 12 m ele só aparece em
  captura. Se a mudança só age além disso, diga que jogando ela não se vê e dê o comando da captura; se o pedido
  fala de distância maior, pergunte no relatório onde o dono viu.

## Voltas curtas

Nem todo pedido precisa da volta inteira.

- **"Como está X hoje?" ou "o que está acontecendo?"** (auditoria). Passo 0. Do passo 1, só o ensaio, a bateria,
  abrir as imagens e medir: não copie o executável. Passo 2 só como leitura: a causa entra no relatório como
  hipótese (nota 1, em Suposto), com o arquivo, depois de conferir que ele é mais antigo que a marca do build. Do
  passo 7, só a comparação com o critério da rubrica, com o controle ao lado do caso. Sem build e sem editar nada,
  nem a skill. Entregue as imagens, as medidas e a lista de deficiências ordenada; nada foi consertado, e o
  relatório diz isso.
- **Pedido de algo que o pipeline não tem, ou que só o dono decide** (DLSS, FSR, TAA, escala de resolução, opções
  gráficas, baixar qualidade para ganhar quadros). Não implemente e não troque o pedido por outra economia: nada
  da lista de alavancas do especialista (`8-desempenho.md`, seção 5.5) é aplicado nesta volta. Se o pedido também
  fala em "mais leve" ou "mais quadros", as alavancas entram só como opções para o dono, no item (4), cada uma
  com o que muda na imagem e com a ressalva de que ninguém mediu onde está o custo (processador ou placa: 5.2).
  Não baixe, não instale, não force o Direct3D 12. Responda nesta ordem: (1) o que não
  existe hoje e a fonte (para upscaler e TAA, `references/especialistas/8-desempenho.md`, seção 5.7, que cita as
  páginas do manual); (2) o que seria preciso, separando o que vem com a migração já prevista em `Docs/GDD.md` do
  que pede mais que ela (outro pipeline, versão mais nova do motor ou integração própria); (3) o custo de hoje e
  se há problema a resolver: cite primeiro a base datada (rubrica C8, `diagnostico/base-2026-12-23.md`), dizendo
  que é a base, a data e a hora, de que build ela é (a de 23/12 é do build das 18:26; se a marca do build, passo
  1, for mais nova, escreva "de executável anterior ao atual; ninguém conferiu o que mudou"), que foi medida com
  outra janela do jogo aberta junto, e que vale só para esta máquina, porque não há meta oficial nem medida em
  placa mais fraca; medir hoje (o teste de dois tamanhos de janela, abaixo) é bem-vindo e pode ficar como próximo
  passo, e se não houve vaga, diga; (4) as opções, cada uma com o que exige e o risco. A decisão é do dono.
  Relatório na variante "pedido não implementado" do `SKILL.md`.

  O teste de dois tamanhos (`8-desempenho.md`, 5.2) diz se o custo acompanha os pixels, que é o que um upscaler
  devolveria. Uma pasta por tamanho, o **mesmo nome de captura** em todas, uma janela por vez, o tamanho menor
  repetido como piso, e no fim uma rodada em 1600x900, porque o tamanho fica gravado no registro:
  ```
  python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/j1280 --janela 1280x720 --herois kaya,anahi --gpu --espera 3 "traco:-zxponto roteiros/traco-por-distancia.txt"
  python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/j1920 --janela 1920x1080 --herois kaya,anahi --gpu --espera 3 "traco:-zxponto roteiros/traco-por-distancia.txt"
  python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/j1280-2 --janela 1280x720 --herois kaya,anahi --gpu --espera 3 "traco:-zxponto roteiros/traco-por-distancia.txt"
  python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --saida Builds/vis/<assunto>/j1600 --herois kaya,anahi --espera 3 "traco:-zxponto roteiros/traco-por-distancia.txt"
  python .claude/skills/salceda-stylized-rendering-director/scripts/custo.py --antes Builds/vis/<assunto>/j1280 --depois Builds/vis/<assunto>/j1920 --piso Builds/vis/<assunto>/j1280-2
  ```
  Leia só a diferença em % de cada medida, contra os +125% de pixels (2,25 vezes): perto de +125%, o limite é
  pixel; perto do ruído, não é. **Ignore as palavras "MAIS CARO" e "MAIS MEMÓRIA" nesta comparação**: o `custo.py`
  não lê a janela do `bateria.json` e trata os dois tamanhos como antes e depois (conferido com logs de ensaio:
  +10% entre 1280x720 e 1920x1080 saiu "MAIS CARO", e ali quer dizer que o limite não é pixel).
- **Sem vaga** (o ensaio responde `vaga agora: não (motivo)`, ou a bateria imprime "esperando vaga" e sai com 3).
  Outra sessão está usando a máquina. Não force: `--com-unity` só com o sim do dono, e nunca para medir custo. Não
  feche processo que não é seu. O que fazer:
  - *Esperar um pouco.* Repita com `--espera 3`, ou rode em segundo plano. `--espera` vale para a bateria inteira:
    quando acaba, as capturas que faltam saem na hora com código 3.
  - *Auditoria ou pergunta, e a base tem a mesma captura.* Abra e meça a base, e compare a data de
    `Builds/vis/base/<captura>-<herói>/` com a marca do build (passo 1). Mais nova que a marca: escreva "base de
    DD/MM HH:MM, mesmo executável; captura de hoje pendente por falta de vaga". Mais velha (é o caso da base de
    23/12 desde o build das 20:57): use-a do mesmo jeito, mas escreva "base de DD/MM HH:MM, de um executável
    anterior ao atual (build de DD/MM HH:MM); ninguém conferiu o que mudou na imagem; captura de hoje pendente
    por falta de vaga", ponha em Suposto tudo o que sair dela e deixe a captura de hoje como próximo passo. Nunca
    escreva "mesmo executável" sem ter comparado as datas. Diga também o que a base não tem (por exemplo o plano
    `ceu` da contraluz).
  - *Volta com mudança no jogo.* Sem vaga não há antes do dia nem build (o build também é um Unity em batch).
    Pode ler, achar a causa e preparar a mudança; não edite o jogo antes de ter o antes. Se a espera não cabe,
    pare e diga ao dono o que falta e por quê.
- **Ajuste de um número** já combinado com o dono: a volta inteira, com bateria pequena (a checagem tocada, C9 e C8).
- **Mudança só de arte no Blender** (textura, cor de vértice, normais): a volta inteira; o "implementar" é o
  script de `Tools/` e o `refaz.sh` do personagem certo (nunca os de `Tools/Kaya` para a Anahí).
- **Dúvida de causa** ("por que isso pisca?"): passos 0, 1 e 2, com `-zxestavel -zxcausas` (`--tempo 900`) ou
  RenderDoc. Relate a causa antes de propor a correção.

### "Me diz o que está errado e o que você faria"

Auditoria com proposta, sem build. Capture o que mostra a queixa, meça, abra as imagens e responda **na língua do dono**: o que
ele veria no jogo, por que acontece, o que você faria primeiro, o tamanho e o que depende dele. Números e nomes de arquivo
ficam numa linha de prova embaixo. C8 e C9 não se aplicam: não há antes e depois. Feche com uma pergunta só.

## O que o ciclo não autoriza

- Mexer no código das capturas ou acrescentar bandeira para facilitar a medida: é mudança no jogo, e a lista do que
  falta está na bancada (seção 11) para ser proposta ao dono.
- Baixar ou instalar ferramenta, biblioteca ou skill de terceiros: só com o sim do dono.
- Dar por pronto com base em teste do editor. Os testes rodam no editor, e é o executável que revela o que o
  editor esconde.
- Declarar melhora de desempenho sem medir os dois executáveis um depois do outro, com uma janela só.
- Passar `--com-unity`, abrir um build ou uma captura por cima do limite de processos, ou fechar processo de outra
  sessão para abrir vaga.
