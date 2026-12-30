# `-zxequip`: inventário, raridade e as duas armas

Para o inventário (tecla I), a raridade dos itens e as duas armas, rode com `-zxequip`: o jogo salva `<nome>-1..6` e `<nome>-arco` (a tela, e a aba do arco no espaço da arma 1; ela nunca passa da metade da largura; a captura leva mais de 50 coisas com `PlayerCharacter.Bottomless`, o jogo não; em `-5` uma
arma de duas mãos fecha a segunda mão), `<nome>-cintura|maos-1..3` `<nome>-golpe-1..8` (as duas armas no corpo) `<nome>-comum|magico|raro|unico` (o cartão de cada raridade) e `<nome>-frascos-1..4` (os sete tipos, um raro ao lado do que está em uso, os dois lugares vazios, o único), `<nome>-despojos-1..4` (quatro bichos morrem, o herói pega tudo com F, o cartão de uma pena, um de cada material), `<nome>-espacos` (cada item no espaço em que foi solto), e sai com
código 1 se faltar figura de item logo ao abrir, se a melhoria Comum → Mágico → Raro errar, se algo pego do chão não virar item da mochila ou não for para o primeiro espaço livre, se um item não ficar no espaço em que foi solto, se um item entrar no espaço errado ou se duas armas ficarem juntas sem serem de uma mão. `-zxparte mouse` abre a
tela por 40 s e anota no log o que muda, para testar cliques e arrastes. O painel se refaz com
`bash Tools/Inventario/pintar.sh` e os desenhos dos lugares vazios com `python Tools/Inventario/pintar_vazios.py`.
