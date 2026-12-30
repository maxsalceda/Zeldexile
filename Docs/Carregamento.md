# Carregamento

Enquanto o jogo carrega, o logo do Exzel aparece pequeno no canto inferior direito: o anel de runas gira devagar atrás do
nome (uma volta em 26 s), uma luz dá a volta nele a cada 3,4 s e, de vez em quando, um brilho atravessa o ouro. Entra e sai
em um terço de segundo.

## Onde o jogo carrega

| Quando | O que se espera | Quem avisa |
|---|---|---|
| Abrir o jogo | Motor, cena de abertura e o primeiro quadro do filme | `LoadingMark.Launch` |
| Escolha do herói (ou o menu, na primeira vez) | Ler e montar os dois corpos | `ExzelTitle.Update` |
| Novo jogo e Continuar | O vale e a Mata da Juçara, montados em `RegionWorld.Awake` (o relevo, as estradas e o plantio da mata se calculam à parte enquanto o vale sobe), e os primeiros quadros | `ExzelTitle.Leave` |

Casas, caverna, ruína, cama e renascer ficam na mesma cena e não têm tela de carregamento. O mapa lê as folhas dele em segundo plano.

Medido no executável em 28/12/2026, em Direct3D 11 e 1600x900, com outras sessões usando a máquina ao mesmo tempo:

| Espera | Dura | Maior parada da thread principal | Logo durante essa parada |
|---|---|---|---|
| Abrir o jogo | 4 a 9 s | 3,5 a 8,8 s | 244 a 579 quadros, parado no máximo 35 ms |
| Montar os dois heróis | 0,9 a 1,1 s | 0,4 a 0,75 s | 19 a 43 quadros, no máximo 22 ms |
| Novo jogo | 11,3 s | 9,7 a 10,2 s | 679 a 716 quadros, no máximo 28 ms |
| Continuar | 11,6 s | 9,6 s | 665 quadros, no máximo 43 ms |

Pintar um quadro custa 0,7 ms. No passeio por casas, ruína, caverna e vila (`-zxlugares -zxparadas`), fora da abertura, nenhum quadro passou de 0,65 s.

## Por que uma janela própria

O vale é montado de uma vez na thread principal, e nada da Unity se desenha enquanto isso: uma animação em `Update` ou na
interface pararia junto. Repartir a montagem em quadros mexeria em dezenas de construtores e ainda deixaria pedaços longos.
Por isso o logo é uma janela transparente do Windows, pintada pela thread dela (`UI/LoadingWindow.cs`), sem nada da Unity:

- **Não tem dona.** Uma janela com dona em outra thread prende as duas filas de mensagens, e a parada do jogo pararia o logo.
- Não recebe foco nem mouse e não aparece na barra de tarefas.
- A cada quadro se põe logo acima da janela do jogo e abaixo do que estiver sobre ela: com Alt+Tab, fica atrás dos outros programas; com o jogo minimizado, some.
- Segue a área do jogo, em tela cheia ou em janela. O tamanho acompanha a tela: 196 dos 1600 pontos da interface (235 pixels em 1080p, 470 em 4K).
- O Windows troca por uma cópia pálida ("não está respondendo") a janela que passa 5 s sem responder. O jogo pede que não troque (`StayWhole`).
- Acaba quando a espera termina e três quadros seguidos saem em menos de 0,12 s, ou 4 s depois do fim da espera. Acaba também se a
  janela do jogo fechar e, em qualquer caso, depois de 3 min. Se o processo cair, o Windows leva a janela junto. Fora do carregamento não há janela nem thread.
- Se algo falhar (arte ausente, Windows que recuse a janela), o log diz e o jogo carrega sem o logo.

Uma espera nova chama `LoadingMark.Begin("nome", () => pronto)`. Só no Windows; no editor não aparece.

## Refazer a arte

`python Tools/Carregamento/pintar.py [pasta das provas]` parte do logotipo transparente da raiz do projeto, separa o nome e a
espada do anel, completa o anel onde as letras o cobriam e grava `StreamingAssets/Carregamento.bin`. Velocidades e força da luz ficam no alto de `UI/LoadingArt.cs`.

## Conferir

- `-zxcarga` percorre abertura, escolha e vale e fotografa **o monitor**, pela thread do logo, enquanto a principal está parada (o `ScreenCapture` da
  Unity não vê essa janela). Salva `<nome>-abertura|herois|vale-tira` (o canto da tela, foto após foto, durante a maior parada), `-tela-1..3` (a janela
  inteira) e `<nome>-fim`. O jogo precisa estar à vista, sem outra janela por cima. Depois, **com a mesma foto** e `-zxparte continuar`, entra por Continuar.
- Sai com código 1 se um carregamento vier sem o logo, se ele ficar parado mais de 167 ms com o jogo parado, se duas fotos seguidas forem iguais ou se a janela dele não fechar.
- Nas outras capturas o logo não aparece.
- Cada carregamento deixa no log uma linha `[carga]`: duração, quadros do logo, maior tempo parado, maior parada da thread principal e quantos quadros o logo teve durante ela.
- `-zxparadas`, em qualquer execução, anota cada quadro acima de 250 ms, com ou sem o logo.
- Testes: `LoadingMarkTests` (PlayMode).
