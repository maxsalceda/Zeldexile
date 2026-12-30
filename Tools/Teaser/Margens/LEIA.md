# Exzel · Margens de Tekoa

Clipe de 48 segundos em 27 planos, a 24 quadros por segundo. A câmera filma a 3840 × 1608 no próprio vale, em Direct3D 11. Para exibição em 16∶9, a montagem completa o quadro com barras pretas. A pasta `Builds/Teaser/Margens` guarda os três MP4, os negativos e o som. O vídeo de seis segundos que abre o jogo e o teaser anterior continuam disponíveis.

O reflexo do lago recebe a assinatura Salceda Games. A câmera passa para as ruínas submersas com “Criado totalmente em Claude” e a marca original de `Art/Teaser/claude-logo.png`. Aos 8 segundos entra Anahí. O grito do Bugio Ruivo interrompe a caminhada na praia. Aos 22 segundos a banda de cordas dá o sinal para a corrida. O voo dos Flamirubus conduz ao planador e o filme termina com os dois heróis à beira do lago.

## Refazer o filme

Na raiz do projeto, use o executável Windows atualizado, Python com NumPy, Pillow e imageio-ffmpeg e as fontes do Windows. A captura em 4K usa o codificador NVIDIA do FFmpeg. Rode uma filmagem por vez para economizar memória de vídeo.

```powershell
./Tools/Teaser/Margens/filmar.ps1 -Roteiro vale
./Tools/Teaser/Margens/filmar.ps1 -Roteiro kaya -Modo cine -Exposicoes 8
./Tools/Teaser/Margens/filmar.ps1 -Roteiro anahi -Modo cine -Exposicoes 10
./Tools/Teaser/Margens/filmar.ps1 -Roteiro kaya -Modo cine -Cenas lanca -Exposicoes 10
./Tools/Teaser/Margens/filmar.ps1 -Roteiro sons
python -B Tools/Teaser/Margens/som.py
python -B Tools/Teaser/Margens/montar.py
python -B Tools/Teaser/Margens/conferir.py
```

Para refazer só uma tomada, use `-Cenas 'pingo,voo'` ou outra lista do mesmo roteiro. O modo `ensaio` filma em 1280 × 536 com uma exposição. Para testar o corte nessa resolução, filme os dois roteiros em modo de ensaio e rode `montar.py --ensaio`. O argumento `--prova` gera um quadro de cada letreiro. Para trocar planos do filme completo, use `montar.py --planos pingo,voo` e depois `montar.py --juntar`. O corte em `montar.py` usa números de quadro a partir de zero.

## Figurino e elenco

Os comandos `figurino guara` e `figurino aguape` combinam peças do Couro de vaqueiro e do Traje da Corticeira. O Guará usa gibão azul e penas de tons quentes. O Aguapé combina chapéu índigo e saia turquesa. Para o outro herói, use `parfigurino` depois de `par`. O tingimento vale somente na tomada, em cópias dos materiais. Os itens e as jornadas do jogador permanecem iguais.

Os comandos `bugio`, `geleca` e `flamirubu` recebem posição U e V, rumo e tier, como `goblin`. O último parâmetro opcional do Flamirubu é o atraso da decolagem em segundos. `alvo 0` escolhe o primeiro animal do elenco. `e 0 elenco 1` acorda só os bichos colocados na cena. `e 0 hora 18.02` inicia a revoada. `atua` aceita os movimentos do ator correspondente. As demais instruções estão em [Teaser](../LEIA.md).

## Som e conferência

A trilha instrumental original do Sound está em `Art/Teaser/Margens-de-Tekoa.wav`. O roteiro `sons.txt` grava os sons dos animais e da região com `-zxmix -zxsomenteaudio`. A mixagem em `som.py` sincroniza as vozes dos bichos, as passagens de ar e os impactos com os cortes. A saída é AAC estéreo a 48 kHz.

O teste de exportação decodifica cada arquivo e verifica resolução, cadência, sinalização Rec. 709, quadros parados, escurecimentos longos, silêncio e nível do áudio. A conferência visual inclui a leitura dos créditos, o instante do contato no escudo e o fim do movimento da marca Exzel.
