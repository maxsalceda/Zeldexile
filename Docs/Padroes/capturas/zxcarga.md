# `-zxcarga`: logo do carregamento

Para o logo do carregamento (`Docs/Carregamento.md`), rode com `-zxcarga` e, **com a mesma foto**, de novo com `-zxparte continuar`: o jogo salva `<nome>-abertura|herois|vale-tira` (o canto da tela, foto após foto,
durante a maior parada da thread principal), `-tela-1..3` (a janela inteira) e `<nome>-fim`; sai com código 1 se um carregamento vier sem o logo, se ele ficar parado mais de 167 ms com o jogo
parado, se duas fotos seguidas forem iguais, se outra janela cobrir o jogo ou se a janela do logo não fechar. As fotos são do monitor: deixe o jogo à vista (`-monitor 2` abre no segundo). Nas outras capturas o logo não aparece.
O log traz uma linha `[carga]` por carregamento, e `-zxparadas`, em qualquer execução, anota cada quadro acima de 250 ms. Espera nova no jogo chama `LoadingMark.Begin`. A arte se refaz com `python Tools/Carregamento/pintar.py`.
