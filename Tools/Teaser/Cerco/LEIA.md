# Exzel — Em breve

Trailer independente de 60 segundos. Os 43 planos vêm do próprio Exzel, em Direct3D 11. Cada plano tem 3840 × 1608 pixels a 24 quadros por segundo. A montagem completa o quadro 16∶9 com barras pretas, usa Rec. 709 e entrega áudio estéreo a 48 kHz. As três cópias de exibição usam o prefixo `Exzel-Em-Breve-` e ficam em `Builds/Teaser/Cerco`. O vídeo de entrada do jogo e os trailers anteriores foram preservados.

## Decupagem

| Tempo | Ação |
| --- | --- |
| 0–2,75 s | O troll levanta o porrete. O aviso “Cenas 100% em gameplay” aparece na faixa inferior e desaparece no primeiro golpe. |
| 2,75–12 s | Travessia do vale à noite, Salceda Games, pouso iluminado e “Criado totalmente em Claude” com o símbolo fornecido. |
| 12–22,5 s | Anahí enfrenta a Dormideira-brava, a Geleca do Aguapé, os Flamirubus, o Bugio Ruivo e os Andirás-lume. |
| 22,5–34,75 s | Os arqueiros levantam os arcos. Um Goblin do Mato dá o sinal. A câmera desce sobre seis fileiras de quinze goblins e passa para a altura da grama. Kaya e Anahí respondem com arco, espada e fogo. |
| 34,75–44 s | A explosão dá lugar à fogueira da toca. O Troll da Lapa golpeia e Kaya contra-ataca. |
| 44–55 s | Os dois heróis encaram o gigante. Corte da espada, defesa e resposta de Kaya. O olho se ilumina e a câmera acompanha o raio ao redor do Mapinguari. |
| 55–60 s | Logotipo Exzel com “EM BREVE” sobre o lago. |

A formação de ataque, os figurinos Guará e Aguapé e a presença do gigante no campo foram encenados somente na captura. A posição do chefe na partida continua secreta. As assinaturas do estúdio e do Claude são as mesmas de `../Margens/letreiros.py`. O título deste corte está em `cartelas.py`.

## Refazer na raiz do projeto

Use o build Windows atualizado, FFmpeg com NVENC via imageio-ffmpeg, NumPy, Pillow e as fontes do Windows. A câmera em modo cine combina seis a oito exposições por quadro. Cada linha abaixo grava as tomadas usadas na montagem. Os nomes das cenas devem permanecer iguais para a seleção de planos em `montar.py`.

```powershell
./Tools/Teaser/Cerco/filmar.ps1 -Roteiro vale
./Tools/Teaser/Cerco/filmar.ps1 -Roteiro kaya -Modo cine -Exposicoes 6 -Cenas 'colosso,prisma,iris,ceifador,rugir,toca,escudo,revida,legiao,botas,flanco,muralha,choque,daflecha,rufar,arremate'
./Tools/Teaser/Cerco/filmar.ps1 -Roteiro anahi -Modo cine -Exposicoes 7
./Tools/Teaser/Cerco/filmar.ps1 -Roteiro kaya -Modo cine -Exposicoes 8 -Cenas 'olhar,impacto,gumes,vertigem,punho,eclipse,noite'
./Tools/Teaser/Cerco/filmar.ps1 -Roteiro kaya -Modo cine -Exposicoes 8 -Cenas 'brasas,sentinela,presas,duelo,lume'
./Tools/Teaser/Cerco/filmar.ps1 -Roteiro sons
python -B Tools/Teaser/Cerco/som.py
python -B Tools/Teaser/Cerco/montar.py
python -B Tools/Teaser/Cerco/conferir.py
```

Os áudios originais do Sound são `Art/Teaser/O-Cerco.wav` e `Art/Teaser/O-Cerco-Efeitos.wav`. A mixagem combina os dois com as gravações do executável e os efeitos de movimento e impacto. Para refazer apenas a mixagem, use `som.py` e depois `montar.py --juntar`. Para alterar planos específicos, rode `montar.py --planos 'toca,revida'` antes de juntar. A montagem exige a duração exata de cada plano para impedir que um quadro perdido desloque o som. A conferência final decodifica cada arquivo, verifica o relógio dos 1.440 quadros e mede volume, pico, silêncio, tela preta e congelamentos.

O aviso de abertura é compartilhado com o Shorts. Para atualizar só esse texto, edite `aviso_gameplay` em `cartelas.py` e rode `montar.py --planos presas,olhar,impacto,gumes` e `montar.py --juntar` nesta pasta. Faça o mesmo com `montar_short.py` em `../Shorts`.

## Comandos da captura

- `horda u v total largura rumo colunas` permite indicar as colunas. Sem o último argumento a organização conserva seis colunas.
- `arqueiro u v rumo tier` e `gigante u v rumo 0` colocam adversários no elenco temporário. `alvo 0` seleciona o primeiro ator. `espada Overhead`, `espada Spin`, `raio Cross`, `raio Spiral` e `raio Sweep` usam os ataques do chefe.
- `toca distância` posiciona o troll no corredor a partir da fogueira, já selecionado. `junto distância ângulo` coloca o herói diante dele. `duelar` entrega ao troll a decisão dos golpes.
- `planta u v rumo distância` enquadra a Dormideira mais próxima. `morde 1` libera a reação da planta.
- `provas.py cine contato 'rugir,toca,revida' 12 5 280 1.12` gera uma folha de contato em `provas`. O arquivo `provas/fotos.jpg` mostra seis quadros da cópia final em 4K.
