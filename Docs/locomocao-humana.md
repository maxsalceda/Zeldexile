# Locomoção humana no Zeldexile

## Como conferir no jogo

Use V + WASD para caminhar, WASD para correr e Shift + WASD para o sprint. Com o analógico, incline o direcional gradualmente para passar por passos curtos, caminhada, trote e corrida. Para conferir deslocamento lateral e de costas, mantenha a mira ou o foco em um alvo. Em terreno livre, inverter a direção faz o herói frear, girar e retomar o deslocamento.

| Tecla | Função do painel |
| --- | --- |
| F8 | Abre ou fecha o diagnóstico |
| F7 | Alterna entre jogo, lateral, frente, costas e oblíqua |
| F6 | Alterna entre tempo normal e 25% |
| F5 e F4 | Pausa ou retoma e avança um quadro |
| F9 | Mostra contatos, eixos ou as pernas do clipe original sobrepostas à pose resolvida |
| Apóstrofo | Abre o menu de estados e clipes |
| F10 | Alterna a interface do jogo |

O comparador usa a amostra do clipe na mesma fase. Para comparar versões completas, use o vídeo gravado nos dois executáveis. O ponto de massa no painel é uma estimativa baseada nos segmentos do esqueleto. A direção do joelho mostra o plano de flexão. As faixas de ângulo são avisos de inspeção, sem diagnóstico clínico.

## Extensão dos joelhos e apoio dos pés

Na vista lateral, observe dois momentos da caminhada em que o joelho quase se estende. O primeiro ocorre pouco antes do contato do calcanhar. O joelho então flexiona para receber o peso e volta a se estender quando o corpo passa sobre o pé. Depois o calcanhar sobe, a bota gira sobre a ponta e a perna se dobra para avançar. No trote, a flexão durante o apoio é maior e há um intervalo sem contato com o chão.

O teste `KneeCycleTests` acompanha as duas pernas em piso plano a 60 quadros por segundo. Considera a chegada da bota quando a distância da sola ao piso cai para 10 mm ou menos depois de superar 30 mm. A tabela mostra a média aproximada da flexão nesse instante, com 0° para a perna reta.

| Movimento | Antes | Com o ajuste |
| --- | ---: | ---: |
| Caminhada a 1,6 m/s | 18–19° | 7° |
| Trote a 4 m/s | 34–35° | 24° |

O CSV de `-zxstride` registra a pose final no terreno do Vale. As colunas `kneeL` e `kneeR` medem a flexão dos joelhos em graus. Em `ankleL` e `ankleR`, valores positivos indicam a ponta do pé inclinada para baixo em relação à canela. As medidas variam com o relevo e a fase do passo.

## Segunda revisão da caminhada

Revi o clipe `heroi_andar` no Blender a partir de 120 amostras do ciclo. O joelho travava depois que o jogo ajustava o alcance da perna para apoiar a bota. Mantive as dimensões do herói e o FBX de origem. As curvas em `CharacterAnimator.Walk.cs` controlam o rolamento do calcanhar até os dedos, a passagem do pé livre e a flexão dos cotovelos. O deslocamento da cápsula determina o comprimento da passada. O quadril sobe sobre a perna de apoio, desce na troca de peso e conserva a altura alcançável pela perna na freada.

O teste `WalkContinuityTests` observa a pose depois da cinemática inversa a 60 Hz por quatro segundos, após um segundo de aceleração. Conta como travamento o intervalo consecutivo com flexão inferior a 13° e velocidade angular abaixo de 6°/s em módulo. A variação de velocidade usa a diferença entre dois quadros consecutivos, incluindo mudanças de sentido.

| Medida na pista a 1,60 m/s | `8c50bd4` | Revisão atual |
| --- | ---: | ---: |
| Maior travamento, esquerdo e direito | 12 e 13 quadros | 0 e 0 quadros |
| Maior variação de velocidade do joelho entre quadros | 647°/s | 189°/s |
| Variação vertical total da pelve | 1,6 cm | 3,8 cm |
| Quadros com os dois pés em apoio | 13,8% | 21,3% |
| Maior deslocamento horizontal por apoio na pista, sensores até 10 mm | 4,5 mm | 10,3 mm |

### Comparação no executável

Gravei 516 quadros a 30 Hz em cada versão no Vale. A tabela mostra o maior deslocamento acumulado de um ponto da sola por apoio. O script considera sensores a menos de 12 mm do piso e inclui os apoios parciais nos extremos de cada trecho. A pista plana acima tem outra frequência, outro limite de contato e outro terreno. Lá, a nova saída pela ponta da bota aumentou em 5,8 mm o deslocamento máximo por apoio.

| Trecho do Vale | Antes | Depois |
| --- | ---: | ---: |
| Caminhada inicial | 13,7 mm | 0,7 mm |
| Caminhada antes da meia-volta | 17,8 mm | 0,3 mm |
| Caminhada de volta | 19,6 mm | 1,6 mm |
| Parada da caminhada | 11,6 mm | 11,7 mm |
| Parada da corrida | 62,9 mm | 7,0 mm |
| Inversão na caminhada | 56,6 mm | 56,5 mm |
| Inversão no sprint | 119,6 mm | 120,2 mm |

A meia-volta brusca continua sujeita a deslizamento enquanto o pé gira. Para reproduzir as medidas, use `python Tools/measure_locomotion.py Builds/Anatomia/loc13final/loc13final-passo.csv Builds/Anatomia/fluid18/fluid18-passo.csv` na máquina de captura. O vídeo local `Builds/Windows/caminhada-natural.mp4` coloca as duas versões lado a lado.

### Inspeção no Blender

A cena local `Builds/Anatomia/Caminhada/PassoNatural.blend` contém dois ciclos no lugar, com a malha vestida, os ossos de deformação, a textura e as correções de articulação. Os acessórios e o efeito facial do jogo ficam fora da cena. O arquivo é uma cópia editável da pose medida. Salvar mudanças nele não altera o personagem do Unity.

Para gerar outra cena, defina `ZX_TAG` com um nome novo e execute o teste PlayMode explícito `Zeldexile.Tests.WalkBlenderExportTests`. Na raiz do projeto, passe o arquivo salvo ao Blender 3.6 com `blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/import_walk.py -- Builds/Anatomia/Caminhada/NOME.zxwalk`. O importador compara uma amostra dos vértices no primeiro quadro e grava o arquivo ao lado do original.

## Histórico da primeira revisão

As medições a seguir documentam a passagem de `138da5e` para `8c50bd4`. A segunda revisão está descrita acima.

### Diagnóstico inicial

A escala, os eixos de rotação e o posicionamento dos pivôs foram conferidos antes de alterar a cinemática. O [levantamento do esqueleto e da malha](locomocao-anatomia.md) descreve as medidas de referência, a hierarquia e o teste de deformação. Mantivemos a estatura de 1,75 m e os segmentos de 42,1 e 39,1 cm entre o quadril e o tornozelo. Encurtar a perna novamente reduziria o alcance do pé durante a transferência.

A origem dos problemas apareceu em três medições da versão `138da5e`. O teste de ciclos acompanhou as três regiões da sola a 60 Hz numa pista plana, depois de um segundo para a aceleração.

* Na caminhada a 1,60 m/s, os dois pés ficavam a até 10 mm do solo em apenas 3,3% dos quadros. O quadril se deslocava lateralmente antes de o corpo passar sobre o pé.
* A mistura dos clipes a 2,80 m/s deixava as duas solas acima de 10 mm em 52,1% dos quadros, contra 19,6% a 4 m/s.
* A soma das distâncias horizontais percorridas pelo ponto carregado chegava a 69,6 mm por apoio a 4 m/s e 53,9 mm no sprint. A mediana da velocidade instantânea escondia os piores quadros. No sprint, a camada de animação aplicada após a IK substituía a posição resolvida.

### Decisões e referências

1. **Relógio e contato.** Usamos a divisão em contato inicial, aceitação de carga, apoio médio, apoio terminal, pré-balanço, balanço inicial, médio e terminal da [AAPM&R](https://now.aapmr.org/biomechanics-normal-gait/). Uma caminhada de referência tem cerca de 60% de apoio por perna e 20% de apoio duplo. O ciclo do jogo varia com o ritmo. O peso passa do calcanhar para a planta e a ponta, enquanto o tornozelo e os dedos continuam girando. As janelas lógicas de carga consideram o atraso do filtro. As medições da tabela usam a altura real de cada sensor.
2. **Pelve e impulso.** A trajetória vertical da marcha sobe durante o apoio simples. A corrida comprime sob carga e recupera altura na suspensão. Esses modelos simplificam a [dinâmica do centro de massa](https://pubmed.ncbi.nlm.nih.gov/9866878/) e a [elasticidade das pernas e forças de reação](https://pmc.ncbi.nlm.nih.gov/articles/PMC11463684/). O jogo usa curvas cinemáticas. As cargas são estimativas de fase e de proximidade da superfície. Não há cálculo de força muscular ou de reação em newtons.
3. **Variação com a velocidade.** Os estudos de Fukuchi e colaboradores sobre [marcha](https://pmc.ncbi.nlm.nih.gov/articles/PMC5922232/) e [corrida](https://pubmed.ncbi.nlm.nih.gov/28503379/) orientam a avaliação separada de ritmos, amplitudes e tempo de apoio. Os clipes continuam sendo os do projeto. O passo encurta em baixa velocidade e em [inclinações](https://pubmed.ncbi.nlm.nih.gov/26979896/). Uma leitura adiante e outra atrás da cápsula antecipam o perfil do caminho.
4. **Contrarrotação.** A fase da [rotação entre tórax e pelve](https://pubmed.ncbi.nlm.nih.gov/31431347/) depende do movimento pélvico. A coluna e o [balanço dos braços](https://pubmed.ncbi.nlm.nih.gov/19181900/) compensam o avanço da perna do lado oposto. O tórax conserva parte da captura, o olhar antecipa curvas e mãos e cotovelos respondem ao ritmo. A transformação inversa da pelve impede uma rotação duplicada dos fêmures. A pose de combate, as empunhaduras, o agachamento e a coleta mantêm seus próprios controles.
5. **Integração.** No Unity 6000.6.4f1, `PlayerMotor` mede o deslocamento após [CharacterController.Move](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/CharacterController.Move.html). O controlador resolve colisões e gravidade. As distâncias dos clipes determinam a frequência de ciclo, com o limite de cadência e a amplitude da passada aplicados em conjunto. Velocidade em m/s = passo em metros × passos/min ÷ 60. A origem física permanece única, inclusive sobre plataformas. Os conceitos de [ajuste de passada, orientação e rampa](https://dev.epicgames.com/documentation/en-us/unreal-engine/pose-warping-in-unreal-engine) e [sincronização por distância](https://dev.epicgames.com/documentation/en-us/unreal-engine/distance-matching-in-unreal-engine) guiaram o desenho.
6. **Solução das pernas.** A cinemática direta avalia primeiro o esqueleto de controle e preserva os desvios dos ossos importados. A [IK de dois segmentos](https://docs.unity3d.com/Packages/com.unity.animation.rigging@1.2/manual/constraints/TwoBoneIKConstraint.html) usa os comprimentos reais e um vetor de referência ao aproximar-se da extensão. As matrizes de tornozelo e dedos mantêm a [âncora do pé](https://theorangeduck.com/page/inverse-kinematics-foot-locking) no referencial do piso. Os raios verificam a posição prevista dos três sensores depois da inclinação e da correção horizontal. Uma segunda verificação resolve quinas que mudam de degrau ao limitar o alcance.
7. **Transições e renderização.** A mistura sincronizada dos clipes e o amortecimento do deslocamento na liberação preservam o apoio entre ritmos. Consultamos [mistura e inercialização](https://dev.epicgames.com/documentation/en-us/unreal-engine/animation-blueprint-blend-nodes-in-unreal-engine) e [seleção por similaridade de poses](https://dev.epicgames.com/documentation/en-us/unreal-engine/motion-matching-in-unreal-engine). A biblioteca pequena do projeto favorece manter fases correspondentes, sem criar um banco de busca de movimentos. No sprint, `DirectLayer` corrige a posição de ambas as hierarquias depois de aplicar o clipe. Os efeitos de contato usam a menor distância real à superfície. As correções da malha, o cabelo e os equipamentos acompanham a pose renderizada.

### Medições controladas

O teste `LocomotionMatrixTests` percorre cada velocidade em 30, 60 e 120 Hz simulados. Uma das caminhadas dura um minuto sem reinício. A tabela mostra a cadência e a distância entre pés alternados a 60 Hz. A última coluna é a pior deriva horizontal acumulada em um apoio entre as três taxas, incluindo trocas de sensor. O teste soma os vetores de deslocamento de um mesmo ponto material da sola entre quadros consecutivos e registra a maior distância à origem. A faixa de contato é de 12 mm.

| Ritmo | m/s | Passos/min | Passo | Deriva máxima |
| --- | ---: | ---: | ---: | ---: |
| Caminhada lenta | 0,640 | 88,2 | 43,7 cm | 0,1 mm |
| Caminhada normal | 1,216 | 109,5 | 66,4 cm | 1,4 mm |
| Caminhada rápida | 1,600 | 124,1 | 77,4 cm | 4,2 mm |
| Trote | 2,800 | 163,1 | 103,0 cm | 7,1 mm |
| Corrida | 4,000 | 179,4 | 133,8 cm | 4,3 mm |
| Sprint | 7,000 | 243,4 | 172,2 cm | <0,1 mm |

Em uma segunda medição, `LocomotionCycleTests` soma os **comprimentos** dos deslocamentos por apoio completo com a sola até 10 mm do chão, sem cancelamento entre idas e voltas. A 60 Hz, a caminhada normal apresentou 20% de apoio duplo e a rápida 13,8%. Na rápida, a pelve oscilou 1,6 cm na vertical e 4,2 cm lateralmente, com a cabeça variando 1,7 cm na vertical. O joelho esquerdo foi de 8° a 61,6°. Os oito contatos da caminhada rápida no teste `WalkTempoTests` começaram pelo calcanhar.

A fração de quadros em suspensão foi de 22,9% no trote, 24,2% na corrida e 43,3% no sprint. A velocidade angular e a diferença de velocidade entre quadros estão nos campos `maxRate/deltaRate` dos registros. O sprint mantém o estilo do clipe original, inclusive assimetria de altura entre os dois pés, cadência elevada e rotação do tronco menos oposta à pelve.

A pista de terreno inclui rampas nos dois sentidos, degraus de 11 cm, terreno irregular e obstáculos de 14 cm. Para cada sensor, o teste mede a altura vertical em relação ao topo do piso e a distância até a face mais próxima dentro do colisor. Na plataforma, o herói ficou parado sobre um piso que percorreu 2,25 m, primeiro em linha reta e depois combinando o deslocamento com rotação de 20°/s. O desvio horizontal relativo das botas ficou abaixo da resolução de 1 mm do registro.

Os ensaios de manobra incluem partida, interrupções curtas, parada imediata e progressiva, alternância de velocidades, voltas completas, lateral e ré com alvo, curvas de 45°, 90° e 180°. A 60 Hz, o corpo chegou a menos de 8° da nova direção em 0,133 s, 0,217 s e 0,367 s, respectivamente. As medições de taxa usam o passo de tempo de simulação e não certificam a taxa de renderização no computador do jogador.

### Custo e limites da medição

Na rodada de 57 testes direcionados (`loc13`), o trecho da avaliação da pose até o fim da IK consumiu de 38 a 47 µs por quadro, em média por ritmo. A solução dos pés respondeu por 8 a 15 µs desse total. O cronômetro usa `Stopwatch.GetTimestamp` no Editor sem gráficos. Esses números excluem controlador, aplicação posterior da camada direta, deformação, física secundária, interface e renderização. A instrumentação de tempo fica fora do player de distribuição.

A maior profundidade de um sensor dentro dos blocos de teste foi 0,11 mm. Na transposição de um obstáculo de 14 cm a cabeça chegou a subir ou descer 8,4 cm em um quadro. A leitura do perfil adiante ajuda, mas uma quina estreita ainda pode exigir uma correção rápida.

### Inspeção do executável Windows

O build de cenas salvas terminou sem erros. A verificação final passou em 49 testes EditMode e 151 PlayMode, registrados em `Zeldexile/Logs/loc13fulled.xml` e `Zeldexile/Logs/loc13full.xml`. As capturas nativas cobriram o Vale, o herói, o percurso lateral, a órbita da câmera, as ações de combate e a comparação de clipes em câmera lenta. Os 32 quadros de `-zxwalk` e os 30 de `-zxclips` foram conferidos separadamente.

A captura de 516 quadros a 30 Hz usa o mesmo roteiro e a mesma câmera lateral da versão anterior. O cenário real tem inclinação e irregularidades. A tabela mostra o **máximo do caminho horizontal acumulado por apoio em cada trecho**, em milímetros. A faixa de contato é de 12 mm e inclui os apoios parciais cortados pelas bordas das janelas. Uma troca de sensor não soma a distância entre a ponta e o calcanhar. A medição inclui rolagem e pivôs da bota. Por isso, os valores não são diretamente comparáveis ao desvio vetorial na pista plana.

| Trecho | Antes | Depois |
| --- | ---: | ---: |
| Primeira caminhada | 11,7 | 13,7 |
| Primeira corrida | 86,3 | 15,1 |
| Sprint | 39,4 | <0,1 |
| Caminhada antes de inverter | 14,2 | 17,8 |
| Caminhada de volta | 19,8 | 19,6 |
| Corrida de volta | 98,2 | 29,4 |
| Freada da caminhada | 18,3 | 11,6 |
| Freada da corrida | 274,9 | 62,9 |
| Freada do sprint | 150,1 | 7,0 |
| Meia-volta na caminhada | 76,7 | 56,6 |
| Meia-volta na corrida | 8,0 | 1,2 |
| Meia-volta no sprint | 151,2 | 119,6 |

Os picos de deslizamento em duas janelas de caminhada aumentaram 2,0 e 3,6 mm. Em contrapartida, nessas mesmas janelas a penetração máxima registrada caiu de 9,8 e 10,8 mm para menos de 0,1 mm. A meta de 1 a 2 cm por apoio foi atingida na pista plana e nas três caminhadas no Vale. Ainda há desvios maiores em manobras rápidas e numa corrida sobre a trilha. O pior quadro da inversão de sprint passou de 73,6 para 45,9 mm. Um pequeno desvio horizontal é preferível a cruzar os tornozelos ou esticar a perna além do alcance.

### Reprodução

Na raiz do projeto, com o build Windows atualizado, rode em PowerShell uma captura de cada vez. Para gravar a interface de diagnóstico em câmera lenta e vista oblíqua, acrescente `-zxlocdebug -zxlocslow -zxsample` ao primeiro comando e use outro nome de arquivo.

```powershell
$shot = Join-Path (Get-Location) 'Builds/Windows/medicao.png'
& './Builds/Windows/Zeldexile.exe' -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -zxshot $shot -zxstride | Out-Null
python Tools/measure_locomotion.py Builds/Windows/medicao.csv
```

O script aceita vários CSVs. O comparativo local foi gerado com `gait26-passo.csv` e `loc13final-passo.csv`. O vídeo usa os quadros dos dois executáveis, primeiro em velocidade normal e depois com trechos a 50%. O painel foi inspecionado separadamente a 25%. Os arquivos de mídia, o executável e os registros de teste permanecem locais. Para repetir os testes, execute as classes de PlayMode citadas acima, `StrideChangeTests`, `DuelFootworkTests`, `HeroAnatomyTests` e `HeroSkinDeformationTests`.
