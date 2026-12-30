# `-zxcamp`: acampamentos de goblins, arqueiro e flecha

Para os acampamentos de goblins e o arqueiro, rode com `-zxcamp`: o jogo salva `<nome>-vista-1..3` (os três
acampamentos), `<nome>-lado-1..2`, `<nome>-arco-1..6`, `<nome>-perfil-1..6`, `<nome>-arqueiro`, `<nome>-luta-01..`,
`<nome>-itens` (itens no chão), `<nome>-pegar-1..2` (item parado até apertar F) e `<nome>-noite`; sai com código 1 se um item for
pego sem a tecla ou não for pego com ela, se o acampamento não reagir junto, ninguém
atirar ou golpear, ou mais de 3 golpearem ao mesmo tempo. No fim, a flecha contra o herói (`<nome>-flecha-parado|escudo|perfeita|desvia-01..12`): falha se não tirar vida de quem não se defende,
se o escudo não a segurar, se a defesa perfeita não a devolver ao arqueiro ou se acertar quem corre para o lado. `-zxparte flecha` roda só isso (uns 40 s).
