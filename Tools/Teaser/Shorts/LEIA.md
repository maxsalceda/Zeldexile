# Exzel — Em breve | Shorts

O corte tem 29 segundos a 24 quadros por segundo. O MP4 e a capa ficam em `Builds/Teaser/Shorts`. A câmera roda 90° no jogo, e a montagem devolve a imagem à vertical. Os enquadramentos e os tempos de entrada estão em `camera.py` e `montar_short.py`.

O aviso “Cenas 100% em gameplay” aparece nos quatro primeiros planos, acima dos controles do celular. A arte fica em `../Cerco/cartelas.py`, na função `aviso_gameplay`.

Para refilmar, use o executável do projeto com suporte a `-zxteaser`, os roteiros originais de `Tools/Teaser/Cerco` e as dependências Python do trailer. Execute os comandos na raiz, um de cada vez.

```powershell
python -B Tools/Teaser/Shorts/camera.py
./Tools/Teaser/Shorts/filmar.ps1 -Roteiro kaya -Modo cine -Exposicoes 6
./Tools/Teaser/Shorts/filmar.ps1 -Roteiro anahi -Modo cine -Exposicoes 6
./Tools/Teaser/Shorts/filmar.ps1 -Roteiro kaya -Modo cine -Exposicoes 7 -Cenas 'toca,revida,botas'
```

Se as tomadas já estiverem em `Builds/Teaser/Shorts/cine`, comece aqui. Preserve as fontes de áudio e os elementos gráficos do trailer original.

```powershell
python -B Tools/Teaser/Shorts/som_short.py
python -B Tools/Teaser/Shorts/montar_short.py --prova
python -B Tools/Teaser/Shorts/montar_short.py
python -B Tools/Teaser/Shorts/conferir.py
```
