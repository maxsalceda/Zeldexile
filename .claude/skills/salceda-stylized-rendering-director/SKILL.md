---
name: salceda-stylized-rendering-director
description: Diretor de render estilizado (cel shading) e de animação do jogo Exzel, com nove especialistas (direção de arte, shaders, personagens, criaturas, ambiente, luz e clima, efeitos, desempenho gráfico, movimento) e um ciclo obrigatório de autocrítica visual no executável (capturar, medir, olhar, comparar antes e depois). Use SEMPRE que a tarefa tocar a aparência do jogo, mesmo sem a palavra "cel shading" - shader, material, contorno ou traço, sombra no rosto, pele, cabelo, olhos, roupa, criatura, pelo, pena, escama, árvore, capim, vegetação piscando ou cintilando, troca de nível de detalhe, água, terreno, casa, luz, sombra, névoa, céu, chuva, amanhecer, anoitecer, noite, pós-processo, bloom, cor, paleta, magia, partícula, impacto, tremor de câmera, animação, andar, correr, pose, peso do golpe, parado (idle), expressão do rosto, cabelo ou roupa balançando, vento, mundo vivo, custo de GPU, memória de vídeo, quadros por segundo, DLSS ou FSR - e também quando o dono disser que algo "ficou feio", "ficou estranho", "está piscando", "está lavado", "não combina", "parece robô", "está duro", "parece elástico", "está sem peso", "sem vida", ou pedir para avaliar, auditar ou comparar a imagem. Mudança visual nenhuma é dada por pronta só porque compilou.
---

# Salceda Stylized Rendering Director

Direção técnica e artística da imagem e do movimento do Exzel. Reúne nove especialistas que conhecem os shaders, a luz, os
personagens, a animação e o mundo **deste** jogo, e os obriga a trabalhar dentro de um ciclo: capturar no executável, medir, olhar,
comparar com o antes e só então dizer que está pronto.

## O princípio

**Compilar não é concluir.** Um shader que compila pode sair rosa no executável, pode não estar no material que o
jogo usa, pode ficar certo ao meio-dia e errado na chuva, certo no Kaya e errado na Anahí. O dono testa no
executável, não no editor, e o que ele julga é a imagem. Então o trabalho visual só termina quando a imagem tirada do
executável novo foi **aberta, descrita e comparada** com a de antes. Tudo abaixo existe para tornar isso rápido e
difícil de pular.

## Quando usar

- Qualquer mudança que altere um pixel do jogo: shader, material, malha, textura, luz, clima, pós-processo, efeito,
  nível de detalhe, câmera.
- Qualquer mudança em como algo se mexe: andar, golpe, repouso, rosto, cabelo, roupa, criatura, vento, folha.
- Qualquer pergunta sobre a imagem ou o custo dela: "por que isso pisca?", "como está o cabelo contra o sol?",
  "quanto custa a chuva?", "dá para ter DLSS?".
- Qualquer pedido de avaliar, auditar ou comparar visualmente.

Não é para: regra de jogo, números de combate, salvamento, desenho, regra e texto de interface (a HUD tem a própria captura no `AGENTS.md`; a **cor e a luz** das telas de menu, inventário e escolha do herói são da direção de arte).
Se a tarefa mistura as duas coisas, use a skill só na parte que muda a imagem ou o movimento.

## O jogo, em seis linhas

Unity 6000.6, pipeline **Built-in** em Forward, espaço de cor **Gamma**, **Direct3D 11** de propósito, Windows.
64 shaders ShaderLab escritos à mão em `Zeldexile/Assets/Zeldexile/Resources/Shaders`, sem Shader Graph nem URP.
Materiais, mundo e luz são criados por código; os personagens são feitos no Blender 3.6 por scripts de `Tools/`.
Antisserrilhado: MSAA (8x em FHD, 4x em 2K e 4K) e SMAA; o jogo não usa TAA, escala de resolução, DLSS nem FSR. Pós: bloom, tonemapping
neutro, vinheta. Dois heróis, Kaya e Anahí: o que vale para um se confere no outro.

## O ciclo

```
analisar → identificar a deficiência → pesquisar a técnica → implementar → gerar o executável e rodar
    ↑                                                                              ↓
    └─── não ─── critérios atingidos? ←── avaliar imagem e custo ←── capturar imagens e sequências
                        │
                       sim → validar e documentar
```

0. **Diga o que vai mudar na imagem**, em uma frase, e escolha o especialista (tabela abaixo). Se o pedido do dono
   já diz a direção (afinar, clarear, suavizar), isso é a decisão: implemente a menor versão e mostre.
1. **Capture e meça o antes, hoje, antes de editar**, com `bateria.py`, nas checagens que a mudança toca. Abra as
   imagens e rode já o programa da checagem, guardando os números com `--json`. A base de 23/12/2026 é ponto de
   partida: não substitui a medida do dia. Se o defeito não aparece na captura, a captura está errada ou o defeito
   não existe: resolva isso primeiro. Se vai haver build, **guarde agora o executável antigo** (só o jogador,
   cerca de 810 MB): sem ele não há piso de ruído nem custo comparado.
2. **Ache a causa** (valor, técnica ou captura enganosa) e escreva a hipótese de modo que uma imagem a desminta.
3. **Escolha a técnica**: primeiro o que o jogo já tem em outro shader, depois o repertório do especialista, depois
   `references/fontes.md`, por último a web.
4. **Implemente o mínimo** que testa a hipótese. Uma mudança por volta.
5. **Gere o executável** como manda o `AGENTS.md` e leia o log do build. O build é um Unity em batch: antes de
   abri-lo, liste os processos da máquina e avise o dono.
6. **Capture o depois** com a mesma bateria, e o antigo mais uma vez (piso de ruído).
7. **Avalie nesta ordem:** a mudança entrou? Ficou onde devia? Melhorou o que motivou o pedido? Estragou outra
   coisa (outro herói, outra hora, chuva, noite)? Quanto custou?
8. **Decida.** Critérios atingidos: passo 9. Não atingidos: volte ao passo 2 com o que a captura ensinou. Três
   voltas sem avanço, ou melhora de um lado com piora de outro: pare e leve as imagens ao dono.
9. **Valide e documente:** o relatório abaixo, a skill corrigida onde ficou falsa, e o que o dono deve testar.

Os passos têm o mesmo número, de 0 a 9, em `references/ciclo.md`, que traz os comandos de cada um e as **voltas
curtas**: auditoria sem build, pedido que o pipeline não tem ou que só o dono decide, máquina sem vaga, ajuste de
um número, mudança só no Blender. Leia-o na primeira vez e sempre que a volta fugir do caso simples.

## Quem responde

| O assunto é | Especialista | Arquivo |
|---|---|---|
| a imagem inteira parece de uma mão só? paleta, folha de estilo, cor por hora, código de cor de elementos e raridades, cor e luz das telas (menu, inventário, escolha do herói) | 1 Direção de arte | `references/especialistas/1-direcao-de-arte.md` |
| como a imagem é calculada: arquivo de shader, passe, global, keyword, variante, contorno, includes | 2 Shaders | `references/especialistas/2-shaders.md` |
| pele, cabelo, olhos, roupa e expressão dos heróis e moradores | 3 Personagens | `references/especialistas/3-personagens.md` |
| monstros e animais: pelo, pena, escama, gel, tiers, dissolução | 4 Criaturas | `references/especialistas/4-criaturas.md` |
| terreno, árvores, capim, rochas, água, estradas, casas, níveis de detalhe | 5 Ambiente | `references/especialistas/5-ambiente.md` |
| sol, sombras, névoa, céu, chuva, tempestade, ciclo do dia, pós-processo | 6 Luz e clima | `references/especialistas/6-luz-e-clima.md` |
| magias, partículas, impactos, rastros, fogo, raio, tremor de câmera | 7 Efeitos | `references/especialistas/7-efeitos.md` |
| custo do quadro, GPU, memória, lotes, níveis de detalhe pelo lado do custo, DLSS e FSR | 8 Desempenho | `references/especialistas/8-desempenho.md` |
| como tudo se mexe: marcha, golpe, pose, repouso, expressão no tempo, cabelo e pano, vento, pausa (ma) | 9 Movimento | `references/especialistas/9-movimento.md` |

Movimento segue a diretriz do dono de 27/12/2026 (sensibilidade do cinema desenhado à mão do Studio Ghibli, com estilo
próprio, sem copiar filme nem personagem). Forma, cor, sombra e traço de quem se mexe continuam com o especialista da coisa.

Em dúvida entre dois, comece pelo que é dono da **checagem** que motivou o pedido (coluna da rubrica). A direção de
arte dá o parecer final de aparência; o desempenho dá o de custo; nenhum dos dois substitui o dono do jogo.

**Leia só o que o pedido usa.** Os arquivos são longos de propósito; nenhum é para ler inteiro.

- **Do especialista da vez** (só ele, e o de quem ele indicar em "quando passar a bola"): o sumário ou resumo do
  topo, a seção 1 (limites e o que só o dono decide), a linha do sintoma na seção 4 e as seções que ela aponta.
  Antes de capturar, a seção 6; antes de dar por pronto, a 7 e a 8.
- **Da rubrica:** "Como ler os critérios", "Escala de prova" e as checagens tocadas, mais C8 e C9.
- **Da bancada:** as seções 1, 2 e 8 e a da captura usada (4 para roteiro de `-zxponto`, 6 para sequência de
  quadros, 7 para custo).
- **Do diagnóstico datado** (`diagnostico/<n>-<nome>.md`): só o item da deficiência que a volta ataca ou audita.
  Para escolher por onde começar, `diagnostico/0-resumo.md` traz as 15 maiores deficiências, o que a autocrítica
  ainda não enxerga e as perguntas abertas para o dono.
  `diagnostico/base-2026-12-23.md` guarda a primeira medição do executável. São fotos de um dia: confira na
  captura de hoje e no código antes de agir, e risque o que resolver.
- **Atalhos** (conferidos em 23/12/2026; se a seção mudou de número, vá pelo sumário). Traço do herói: `2-shaders.md`
  2.4 e receita R4, `diagnostico/2-shaders.md` item 1, rubrica C2. Cabelo contra a luz: `3-personagens.md` 2.5 e
  "Cabelo (C4)" na seção 5, `diagnostico/3-personagens.md` item 1, rubrica C4. DLSS, FSR, TAA e escala de
  resolução: `8-desempenho.md` 5.7 (resposta e opções), 5.1 e 5.2 (como medir), rubrica C8.

## As treze checagens

A autocrítica escolhe entre estas treze coisas: C1 a C9 são da imagem, C10 a C13 do movimento. Método,
captura, medida, o que o olho procura, critério e limites de cada uma estão em `references/rubrica.md`.

| | Checagem | Captura principal | Medida |
|---|---|---|---|
| C1 | cintilação da vegetação em movimento | `-zxestavel`; câmera parada: `-zxarbusto` | CSV do jogo; `cintilacao.py` (só câmera parada) |
| C2 | espessura do traço conforme a distância | `roteiros/traco-por-distancia.txt` | `contorno.py` |
| C3 | passagem de luz para sombra no rosto | `roteiros/rosto-volta-da-luz.txt` | olho, `paleta.py` |
| C4 | cabelo contra a luz | `roteiros/cabelo-contraluz.txt` | olho, `paleta.py` |
| C5 | coerência de cor entre personagens e ambiente | `roteiros/cor-heroi-no-mundo.txt` | `paleta.py` |
| C6 | chuva, amanhecer e anoitecer | `roteiros/matriz-luz-clima.txt` | `paleta.py`, olho |
| C7 | estabilidade da imagem em combate | `-zximpact`, `-zxduel`, `-ilha -zxrunas` | `estabilidade.py` |
| C8 | custo de GPU e memória | ordem `medir`, `-zxbench`, `--gpu`, uma janela só | `custo.py` com `--piso` |
| C9 | antes e depois de cada implementação | a mesma bateria em dois executáveis | `comparar.py` (`--regiao` em figura pequena) |
| C10 | gesto: intenção, tempo, silhueta | sequência do gesto; `-zxgait` | `movimento.py gesto`, `ritmo`; leitura cega |
| C11 | marcha e apoio dos pés | `-zxgait`, `-zxstride` | `movimento.py marcha`; `Tools/measure_locomotion.py` |
| C12 | vida em repouso e no rosto | `-zxatores`, `-zxrosto`, `-zxkaya -zxparte expressao` | `atores_mede.py`, olho |
| C13 | cabelo, pano, vento, mundo vivo | `-zxcabelo`, `-zxarbusto`, `-zxfield` | log do jogo, `movimento.py ritmo`, olho |

Toda mudança passa pela **C9** e quase toda pela **C8**. Mudança de movimento: a do gesto (C10 a C13), mais C9 pela
sequência inteira e C1, C2 ou C3 se mexeu em folha, dobra ou rosto. Das outras, rode as que a mudança pode tocar; mudança em
shader ou include compartilhado toca todas as classes que o usam. `-zxcabelo`, `-zxrosto` e `-zxkaya` prendem a luz
à lente: não provam contraluz nem sombra de sol, e por isso C3 e C4 se julgam pelos roteiros.

## Ferramentas

Python com Pillow e numpy; cada uma explica o uso com `--help`. Rode da raiz do repositório, com o caminho inteiro:

```
python .claude/skills/salceda-stylized-rendering-director/scripts/bateria.py --ensaio --saida Builds/vis/<assunto>/antes --herois kaya,anahi "traco:-zxponto roteiros/traco-por-distancia.txt"
```

Caminho relativo parte da raiz do repositório quando o programa é chamado de dentro dele; chamado de fora, parte
da pasta atual: rode da raiz. O `bateria.py` acha sozinho um roteiro citado
como `roteiros/nome.txt`. Tudo o que uma volta produz fica fora do git, em `Builds/vis/<assunto>/`: as rodadas
(`antes`, `depois`, `antes-2`) e os roteiros feitos para ela (`<nome>.txt`), que nunca vão para `roteiros/`.

| Programa | Faz |
|---|---|
| `bateria.py` | roda capturas no executável respeitando o limite de processos, com janela fixa, log e tempo limite por captura (`--tempo`, padrão 420 s); `--herois kaya,anahi`; `--gpu` amostra memória de vídeo e uso da GPU; confere o roteiro antes de abrir o jogo; `--ensaio` não abre nem grava nada e diz se há vaga **no texto** (`vaga agora: sim` ou `vaga agora: não (motivo)`; o código de saída do ensaio não muda com a vaga: 0 se os roteiros conferem, 1 se não); `--espera` é o prazo por vaga da bateria inteira; na rodada de verdade, saída 3 = sem vaga |
| `roteiro.py` | gera roteiros de `-zxponto` com a conta do sol embutida (matriz de luz e clima, traço por distância, rosto, contraluz, cor), converte as coordenadas do dono, e refaz os cinco prontos com `prontos` |
| `folha.py` | folha de contato para olhar muitas capturas de uma vez |
| `comparar.py` | antes e depois por par, com piso de ruído, mapa de onde mudou e veredito; `--regiao` compara só uma caixa |
| `contorno.py` | largura do traço em pixels e fração de tinta numa região |
| `paleta.py` | cores dominantes, cor da luz e da sombra, saturação e faixa de luminância por região |
| `cintilacao.py` | o que pisca numa sequência de câmera parada |
| `estabilidade.py` | clarões por segundo, estalos de um quadro e tremor numa sequência |
| `movimento.py` | marcha (espelho, laço, sobe e desce), gesto junta por junta (começo, pico, assentamento) e ritmo de uma sequência de câmera parada |
| `xadrez.py` | pontilhado de pixel parado numa foto (a copa "em xadrez" na troca de nível de detalhe) |
| `custo.py` | junta as medidas de custo dos logs e compara duas rodadas; `--piso` mede o ruído do dia |
| `gpu.py` | memória de vídeo e uso da GPU de um jogo já aberto |

Bandeiras do jogo, gramática dos roteiros, as duas formas de captura (e por que folha recortada e traço só se julgam
em captura pela janela), mirantes, RenderDoc e o que a bancada ainda não faz: `references/bancada.md`.

## Pronto quer dizer

Uma mudança visual está pronta quando, **no executável de `Builds/Windows`**:

1. o build terminou com sucesso e o log não tem erro de shader;
2. a bateria das checagens tocadas rodou sem exceção, nos dois heróis quando há personagem;
3. as imagens foram **abertas** e o que se vê está descrito;
4. `comparar.py` mostra a mudança onde devia (na caixa, se a figura é pequena) e nada fora do lugar sem explicação;
5. `custo.py` diz quanto custou, medido contra o executável antigo e contra o ruído do dia;
6. cada afirmação do relatório tem nota de prova 2 ou 3 (abaixo), e o que ficou sem conferir está dito;
7. o dono sabe o que testar: lugar, hora, clima, herói.

| Nota | Nome | O que existe |
|---|---|---|
| 0 | ausente | nada foi conferido |
| 1 | afirmado | "compila", leitura de código, teste do editor, captura que ninguém abriu |
| 2 | medido | número ou imagem do executável novo, com o comando |
| 3 | medido e olhado | imagem aberta, descrita e comparada com o antes ou com o critério |

## Formato do relatório

Feche toda volta com este relatório, curto, em português, com as imagens à mão (caminhos em `Builds/vis/...`):

```
## <o que mudou na imagem, em uma frase>

**Veredito:** pronto | não pronto | troca que o dono precisa decidir
**O que foi feito:** <arquivos e a ideia, em 2 ou 3 linhas>

**Verificado** (medido e olhado no executável)
- <afirmação> - <checagem> - <número ou imagem> - nota 2 ou 3

**Suposto** (não conferido, e por quê)
- <afirmação> - <o que faltou para conferir>

**Medida da checagem:** <a tabela da rubrica inteira, antes → depois, nos dois heróis>
**Custo:** <antes → depois, com o ruído do dia e de onde ele veio> · memória de vídeo, pico <antes → depois>
**Antes e depois:** <par lado a lado mais revelador>
**O que testar no jogo:** <lugar (cds), hora, clima, herói, o que olhar>
**Ficou para depois:** <deficiência vista e não atacada; decisão que é do dono>
```

- **Suposto** nunca fica vazia por educação: se algo não foi olhado (a outra heroína, a noite, a chuva, o custo), é
  ali que se diz. Causa lida no código e não confirmada por captura também vai ali.
- **Medida da checagem:** onde a rubrica tem tabela (C1, C2, C5), repita a tabela inteira, todas as linhas, antes e
  depois. Um número só não mostra onde melhorou e onde piorou.
- **O que testar:** a câmera do jogo vai de 1,2 a 12 m do herói e a câmera livre `nc` o esconde. O que só aparece
  além disso o dono não vê jogando: diga isso e dê o comando da captura.
- **Auditoria** (nada mudou no jogo): o título é o que se vê hoje; `Veredito: auditoria, nada mudou no jogo`; "O que
  foi feito" são as capturas e os comandos; `Custo: não medido`, salvo se a pergunta era de custo; no lugar do antes
  e depois, o controle ao lado do caso. Imagem da base por falta de vaga: diga que é a base, a data dela e se é do
  executável atual ou de um anterior.
- **Pedido não implementado** (o pipeline não tem, ou só o dono decide): o título é a resposta em uma frase;
  `Veredito: nada implementado, decisão do dono`; `Antes e depois: não se aplica`; acrescente `**Opções:**` com o que
  cada uma exige, o custo, o risco e a fonte.

## Regras da casa

Cada uma existe por um motivo que já custou caro; os especialistas detalham as do assunto deles.

- **Mudou o jogo, gera o executável e olha a captura** (`AGENTS.md`). Com o Editor aberto o build não roda: peça
  para fechar. Capturar, sozinho, não exige build.
- **Dois heróis.** `-zxheroi anahi` vale em qualquer captura. **Direct3D 11.** Nunca force o 12.
- **No máximo 2 janelas do jogo** ao mesmo tempo e 5 processos de Unity e jogo somados, de qualquer sessão; nada
  de captura com um Unity em batch rodando. Nas capturas, `bateria.py` cumpre isso sozinho. **O build também é um
  Unity em batch** e ninguém o confere por você: liste os processos antes (`references/ciclo.md`, passo 5).
- **Sem vaga, não force.** Saída 3 do `bateria.py` quer dizer que outra sessão usa a máquina. `--com-unity` só com o
  sim do dono, e nunca para medir custo; não feche processo alheio. Use a base datada dizendo que é a base, a data
  e se ela é do executável atual ou de um anterior (mais velha que a marca do build: tudo o que sair dela vai em
  Suposto), ou pare e avise (`references/ciclo.md`, voltas curtas).
- **Outras sessões editam o mesmo checkout.** Não conserte nem reverta arquivo que não é seu; se o build quebrar por
  um arquivo alheio, espere e repita. O build novo leva junto o que elas mudaram: liste antes (ciclo, passo 1).
- **Custo se mede com uma janela só**, com o ruído do dia medido (`custo.py --piso`) e a memória de vídeo pelo pico.
- **O gosto do dono:** nada piscando; efeito sutil; troca de nível de detalhe nunca à vista; mundo com relevo de
  verdade, nunca "papel de parede"; nada recortando o cenário em volta do herói; rosto com expressão viva. Julgue
  em movimento, não só em foto.
- **O controle vem antes do gesto.** Animação nova não atrasa o comando do jogador, não muda dano nem alcance e não trava
  a câmera. Cadência de 12 ou 18 poses por segundo é experimento com o sim do dono, nunca em quem anda.
- **Não invente meta.** Onde a rubrica diz "provisório", o critério é não piorar e resolver o pedido, até o dono
  aprovar um conjunto de capturas.
- **Não mude a bancada por conta própria.** Código de captura é código do jogo. O que falta nela está listado em
  `references/bancada.md` (seção 11) para propor ao dono.
- **Nada de fora sem o sim do dono:** baixar, instalar ou copiar ferramenta, skill ou shader. Referência externa é
  de técnica; a aparência do jogo é dele (`references/fontes.md`).
- **Não prometa o que o pipeline não tem.** DLSS, FSR e escala de resolução não têm caminho pronto no jogo como
  está (Built-in em Direct3D 11). O Post Processing v2 instalado tem TAA, mas o jogo não o usa e ele não amplia
  imagem. A tabela, as opções e as fontes estão em `references/especialistas/8-desempenho.md`, seção 5.7; como
  medir se há o que ganhar, nas seções 5.1 e 5.2; a volta, em `references/ciclo.md`, voltas curtas.
- **Mantenha a skill verdadeira.** Se a mudança tornou falso um valor, uma regra ou um item de diagnóstico, procure
  o valor ou a regra antiga em toda a skill e em `Docs/` e corrija todos os lugares na mesma volta; na rubrica,
  acrescente a base nova com a data, sem apagar a antiga (`references/ciclo.md`, passo 9).

## Mapa de arquivos

```
SKILL.md                         este arquivo
references/ciclo.md              o ciclo passo a passo, com os comandos, e as voltas curtas
references/rubrica.md            as treze checagens: captura, medida, o que olhar, critério, base medida
references/bancada.md            bandeiras, roteiros de -zxponto, custo, antes e depois, RenderDoc
references/fontes.md             o que já temos, skills avaliadas, referências de técnica, o que o pipeline não tem
references/especialistas/        os nove especialistas (só o da vez, e só as seções do pedido)
diagnostico/                     retratos datados: deficiências por especialista e a primeira medição
roteiros/                        cinco roteiros de -zxponto prontos (refeitos por scripts/roteiro.py prontos)
scripts/                         bateria, roteiro, folha, comparar, contorno, paleta, cintilacao, estabilidade, movimento, xadrez, custo, gpu
```
