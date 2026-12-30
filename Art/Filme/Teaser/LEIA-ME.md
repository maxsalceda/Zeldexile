# EXZEL · O salto

[MP4 para divulgação](Exzel-O-Salto-Web.mp4) · [MP4 em qualidade máxima](Exzel-O-Salto.mp4) · [Mixagem estéreo](Exzel-O-Salto-mix.wav) · [Projeto privado no Higgsfield](https://higgsfield.ai/anime-studio/394a0e7d-ee7a-4904-96f3-c9a997ad75e7?tab=generations&folderId=42c0f9a3-f181-4230-a631-d8effcb57205)

O teaser tem 40 segundos em 1920 × 1080, com 2.400 quadros a 60 fps. As duas versões usam a mesma montagem e o mesmo áudio AAC a 48 kHz. A versão para a web ocupa 54,5 MB. A versão de maior qualidade ocupa 124,5 MB.

## Montagem

| Tempo | Plano |
| --- | --- |
| 0–3,60 s | Vinheta original da Salceda, com o áudio fornecido. |
| 3,60–23,52 s | A gota desfaz o reflexo da lua. Bastião entrega o embrulho. Anahí decide procurar a mãe e salta. As quatro falas são dubladas em português brasileiro. |
| 23,52–27,13 s | O planador passa do anime para o jogo. A HUD aparece na descida e Anahí pousa na clareira. |
| 27,13–31,82 s | Os três goblins reagem. A segunda aparição da HUD acompanha o primeiro golpe. O ataque pesado encerra a luta. |
| 31,82–36 s | Travelling de frente durante a caminhada, das botas aos olhos de Anahí. |
| 36–40 s | Entrada do logo de Exzel e de “Em breve” com impacto de metal. |

A [tomada original do Kling 4.0](Kling-O-Salto.mp4) tem 22 segundos em 720p a 24 fps. A edição mantém o tempo das falas, usa a cadência 3:2 para exibição a 60 fps e corta para a asa-delta do jogo antes do rasante final da tomada. A vinheta de origem está em 4K. As cenas do jogo foram dirigidas e gravadas no executável do Exzel a 1080p60. A gravação usa o macacão, as luvas e as botas do kit Arara-azul, sem peça de cabeça. Não há cenas de inventário.

## Refazer a montagem

Na raiz do projeto, execute `python Tools/Filme/salto_mix.py` e depois `python Tools/Filme/salto.py`. Os comandos usam NumPy e imageio-ffmpeg e substituem as exportações locais. O áudio original do Sound fica em `Art/Filme/som` e `Art/Filme/som/fontes`. O logo vem de `Zeldexile/Assets/Zeldexile/Resources/Exzel.png`. A tipografia do encerramento usa Georgia.

As capturas e seus arquivos WAV já estão nesta pasta. Para novas tomadas, o prefixo `ar` corresponde a [Clareira.txt](Clareira.txt), `voo` a [Voo.txt](Voo.txt) e `vale` a [Vale.txt](Vale.txt). A ordem das cenas prepara o armamento e o movimento. Use uma janela visível com `-zxheroi anahi -zxroupa araraazul -zxsem Head -zxmix -screen-width 1920 -screen-height 1080 -screen-fullscreen 0` e os parâmetros de [filmagem do Exzel](../../../Tools/Teaser/LEIA.md). Escolha outro prefixo para preservar as tomadas.

O comando `e 2.18 hud 1` liga a interface aos 2,18 segundos da cena. `e 3.60 hud 0` desliga a interface. A HUD só é gravada em capturas de janela. Para filmar em segundo plano sem HUD, `-zx4k -zxdireto` renderiza a câmera diretamente no alvo de gravação.
