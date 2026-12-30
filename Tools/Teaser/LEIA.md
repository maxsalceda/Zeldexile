# Teaser do Exzel

Trailer de ação de 78 s, 24 quadros por segundo, faixa larga (2,39). Abre no meio da batalha (13 s), corta no golpe, e só então vêm "Criado com Claude" e
"Salceda Games"; depois o vale, o que a lua devolve, a caça, o clímax com as roupas (Couro de vaqueiro e Traje da Corticeira), o nome e um último susto. Tudo é cena dirigida dentro do próprio jogo; a música é original.

## Refazer

1. `bash Tools/Teaser/build.sh` gera o jogo em `Builds/Teaser/jogo`, sem tocar em `Builds/Windows`.
2. Filme (no máximo duas janelas por vez): `QK=1 CINE=1 R=cine_kaya bash Tools/Teaser/filma.sh kaya Builds/Teaser/cine 1280 720` e o mesmo com
   `cine_anahi` e `anahi`. Um quinto argumento (`choque,final`) filma só essas cenas; sem `QK=1`, em 1280x536, para ensaiar.
3. `python trilha.py ../../Builds/Teaser/trilha.wav` (nesta pasta; os instrumentos ficam em `instrumentos.py`).
4. `python Tools/Teaser/monta.py Builds/Teaser/cine Builds/Teaser/trilha.wav saida.mp4 2` (`1` = 1080p, `2` = 4K; mais dois números montam só esse trecho).
   `... video.mp4 som` troca só o som de um vídeo pronto, sem recomprimir a imagem.

**O corte inteiro está em `corte.py`**: planos, cores, frases, golpes e sons do jogo. A trilha e a montagem leem de lá. 120 batidas por minuto: um tempo = 0,5 s = 12 quadros;
corte sempre em múltiplo de 0,5 s. Os sons do jogo (`Builds/Teaser/sons`) vêm dos roteiros `kaya.txt` e `anahi.txt`, filmados sem `CINE=1` (60 quadros, com som).

## A música

Uma peça só: o pulso das cordas não para (só cala um instante em 40,8 s e 60,8 s), a mesma melodia volta cada vez maior, sobe um tom aos 49 s, fica numa voz sozinha aos 57 s,
explode aos 61 s e se resolve em mi maior no nome. `LINE`, em `trilha.py`, é a curva de força do vídeo inteiro: é ela que faz o clímax parecer clímax. Não nivele tudo.

## Câmera de cinema (`CINE=1`)

Cada quadro soma doze exposições em metade do tempo dele (desfoque de movimento real) e passa pela lente de `CineLens.shader` (foco em um plano). Além do que está abaixo:

- `cine abertura [mão]` (desfoque do fundo e balanço da câmera na mão); em `k`, depois do campo: `inclinação` e `foco` em metros (sem foco: o ponto da mira);
- `cam rosto` (cabeça do herói), `cam cabeca` (do alvo), `cam par`; rumo `dele` = o do alvo; `horda u v quantos largura rumo`; `par herói u altura v rumo peças` (o outro herói);
- ações: `rosto piscar olharx olhary esforço boca sobrancelha aperto rubor [segundos]`, `atua alvo|todos|n Movimento segundos [de ate]`, `marcha velocidade [passo]`,
  `treme força`, `lente abertura`, `tempo fator` (câmera lenta), `parsegue`, `parfaz`, `paranda`, `parguarda`.
- `roupa id` (o herói) e `parroupa id` (o par), depois de `heroi` e `par`: `vaqueiro`, `corticeira`; sem isso, a roupa do começo.

## Roteiro das cenas (`kaya.txt`, `anahi.txt`)

`cena nome duração` abre uma cena. As linhas seguintes a preparam, na ordem:

- `hora h [clima]`, `lua h` (noite da Lua de Sangue), `heroi u altura v rumo` (`~0` = no chão), `arma ids`, `goblin u v rumo tier`;
- `vivos raio`, `alvo Família`, `junto distância ângulo` (o herói diante do alvo);
- `cam mundo|heroi|segue|alvo|duelo [atraso] [rumo]` e as chaves `k t olho(x y z) mira(x y z) campo`.

`e t ação` acontece no segundo `t` (negativo: antes de gravar): `anda rumo [força]`, `ate u v`, `persegue`, `para`, `corre`, `pula`,
`golpe`, `golpes intervalo`, `pesado`, `guarda 1|0`, `mira`, `solta`, `mergulha`, `sobe`, `acorda raio`, `bando`,
`tempo fator`, `derruba`, `vira`, `vista`.

O traje pode aparecer vestido; o lugar onde está, não. **O Mapinguari e os esconderijos do Traje da Corticeira não aparecem no teaser**: nada pode anunciá-los.
