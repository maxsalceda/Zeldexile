# `-zxjeito`: porte de cada herói e câmera que recua

Para o porte de cada herói e a câmera que recua com ele parado, rode com `-zxjeito` (com os dois heróis): o jogo salva `<nome>-parado-frente|lado|costas-1..3`,
`<nome>-andar-1..8`, `<nome>-frente-1..8`, `<nome>-calma-0..2` e `<nome>-volta`; sai com código 1 se a câmera não recuar uns 2 m, se recuar rápido demais ou se não voltar ao
primeiro passo. Os números do porte estão em `Characters/HeroBearing.cs`. Nas outras capturas a câmera não recua (`ThirdPersonCamera.CalmInCaptures`).
