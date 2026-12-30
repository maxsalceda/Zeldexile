# EXZEL · Quando eu acordar

[Assistir com Anahí](Exzel-Quando-eu-acordar-Anahi.mp4) · [Ver a prévia de Kaya](Exzel-Quando-eu-acordar-Kaya-previa.mp4) · [Ler o roteiro com direção de atores](roteiro/Roteiro-de-gravacao.md) · [Abrir o estúdio de voz](roteiro/Estudio.html)

O curta acompanha a promessa de Metuktire a Lira e a despedida de Maren no barranco. Quatorze anos depois da Rapyta, a diferença entre as marcas de duas portas mostra o que o rei perdeu. A promessa de outro homem, feita diante de uma caneca lascada, abre o caminho para o Vale dos Pomares.

## Cópias desta montagem

| Corte | Duração | Diálogos com áudio | Diálogos apenas escritos |
| --- | --- | --- | --- |
| [Anahí no Higgsfield](https://higgsfield.ai/anime-studio/394a0e7d-ee7a-4904-96f3-c9a997ad75e7?tab=generations&folderId=b0843ce5-e917-44f9-b2b8-537f1e38262b) | 09:30 | 55 | 9 |
| [Prévia de Kaya no Higgsfield](https://higgsfield.ai/anime-studio/394a0e7d-ee7a-4904-96f3-c9a997ad75e7?tab=generations&folderId=f6b8e24c-ce0a-48c9-bb6e-851c743c945d) | 09:30 | 48 | 16 |

Os dois MP4 têm 14 capítulos, 13.680 quadros a 24 fps, imagem H.264 em 1920 × 1080, áudio AAC estéreo a 48 kHz e legendas em português brasileiro gravadas na imagem. A montagem é ilustrada. As pranchas foram desenhadas com ImageGen a partir do elenco do projeto. Cada ilustração foi ampliada para a tela e recebeu luz, partículas e movimento de câmera. Não há animação labial contínua. Entre os desenhos entram 33,5 segundos de animação renderizada localmente, contando as retomadas.

| Entrada no curta | Até | Tomada |
| --- | --- | --- |
| 01:53,50 | 02:00,50 | [Astrolábio](planos/astrolabio.mp4) na demonstração do rei |
| 04:28,25 | 04:31,75 | Retomada do mecanismo na Rapyta |
| 04:52 | 05:02 | [Lua sobre o mar](planos/lua.mp4) e corte do sino em 04:56 |
| 07:51 | 07:55 | Retomada da lua vermelha na espera da quinta noite |
| 08:15 | 08:24 | [Voo da asa até a enseada](planos/voo.mp4), do ponto de vista de quem salta |

O projeto privado inclui o roteiro, o filme de Anahí, a prévia de Kaya, as 20 pranchas e os três planos animados. Os MP4, as respectivas pastas de trabalho e o roteiro técnico também ficam no computador. Nenhum crédito pago do Higgsfield foi usado. A conta indicou gerações gratuitas do Kling, mas o cliente não aceitou utilizá-las. Os três planos foram produzidos em OpenGL. Não houve alteração do jogo, de cenas da Unity ou do executável.

## Diálogos, música e som

[Ouvir a mixagem em WAV](som/Mix-Anahi.wav) · [Ouvir em MP3](som/Mix-Anahi.mp3) · [Música e ambiente sem vozes](som/ambientes.wav) · [Texto e emoção das 64 entradas](roteiro/falas.csv)

O Sound forneceu música instrumental original, ambientes, efeitos e oito vozes fictícias da biblioteca privada. As vozes foram recortadas, ajustadas em altura, ritmo e nível e combinadas com a trilha original. Os arquivos de sessão contêm também material descartado. Ouvir a mixagem para avaliar o filme. Ainda há variações de timbre, em especial em Bastião, Maren e Metuktire. A pronúncia de Rapyta e Maren também varia. Os efeitos e gestos do caderno são indicações de direção. Alguns foram condensados nesta montagem.

A política de conteúdo do Sound impediu salvar as vozes de Lira, Anahí criança e Cosme. Essas falas têm nome e texto na tela e espaço livre na pista de diálogos. Gravações autorizadas podem completar as duas versões. O relógio das entradas é o mesmo nos dois cortes.

| Quem grava | Números no estúdio | Destino |
| --- | --- | --- |
| Lira | 002, 003, 005, 038, 048 | Anahí e Kaya |
| Cosme | 058, 060 | Anahí e Kaya |
| Anahí aos cinco anos | 039, 041 | Anahí |
| Maren usando o nome e o gênero de Kaya | 032, 035 | Kaya |
| Kaya aos cinco anos | 039, 041 | Kaya |
| Kaya aos quinze e dezenove anos | 046, 052, 054, 056, 062 | Kaya |

### Incluir uma interpretação

1. Abra o [Estúdio](roteiro/Estudio.html) no Chrome ou Edge, escolha o herói, a fala e a interpretação. O microfone só é usado ao gravar. O estúdio trabalha localmente.
2. Salve o WAV com três dígitos em `Art/Filme/retakes/anahi/` ou `Art/Filme/retakes/kaya/`, conforme a versão. Por exemplo, a primeira fala de Lira é `retakes/anahi/002.wav`. As pastas são relativas a este guia. A lista de pendências do estúdio descreve esta entrega e não examina a pasta de downloads.
3. Na raiz do projeto, use o comando da versão desejada. O programa refaz as vozes e a legenda, preserva os originais da sessão e verifica o vídeo antes de substituir a cópia local. O envio para a nuvem é separado.

```powershell
python Tools/Filme/montar.py --heroi anahi --reusar-video
python Tools/Filme/montar.py --heroi kaya --reusar-video --permitir-previa
```

Kaya utiliza primeiro os WAV da própria pasta. Para qualquer uma das 55 falas comuns, utiliza também os WAV de Anahí quando não há tomada específica de Kaya. As nove entradas exclusivas de Kaya ficam sem áudio até receberem um WAV. Para exigir essas nove, retire `--permitir-previa`. O nome do MP4 de Kaya conserva o sufixo `-previa` enquanto faltar qualquer voz.

## Montagem e continuidade

[Lista de planos](roteiro/Mapa-de-montagem.csv) · [Cortes e fusões](roteiro/cortes.txt) · [Referências e instruções de desenho](roteiro/planos.json) · [Legendas de Anahí](roteiro/Anahi.srt) · [Legendas de Kaya](roteiro/Kaya.srt)

- Os códigos de plano usam o número da prancha e dois algarismos para a célula. O 504 é a quarta imagem de [05.png](quadros/05.png). A leitura segue da esquerda para a direita, de cima para baixo. A prancha 06 tem quatro desenhos na última linha. O corte final utiliza as 136 ilustrações.
- [kaya.json](roteiro/kaya.json) vincula as cinco pranchas alternativas a 45 códigos. Os 91 desenhos restantes e os três vídeos animados são comuns. É possível trocar um desenho por um PNG 16:9 individual em `quadros/anahi/0504.png` ou `quadros/kaya/0504.png`. O arquivo individual tem prioridade.
- Alterou imagens, tempos, luz ou animação? Retire `--reusar-video`. O processamento usa Python 3.11, NumPy e imageio-ffmpeg com libass, Windows, OpenGL 4.3, NVENC e as fontes Georgia e Segoe UI. Os scripts ficam em [Tools/Filme](../../Tools/Filme). O cache preserva a imagem limpa, a tomada de voz isolada, a mixagem, a tabela de fontes e a conferência em `Builds/Filme/<heroi>/`.
- O letreiro de chegada se apaga sobre a estrada. Na integração futura, usar a manhã clara, personagem sem armas e embrulho fechado, com a posição e o rumo do [roteiro original](../../Docs/Curta-Introducao.md). As referências de Carmem, Jorge, Cosme e Pai Justino ficam nos gestos. O significado da carta e o que ocorreu a Maren permanecem para o jogo.
