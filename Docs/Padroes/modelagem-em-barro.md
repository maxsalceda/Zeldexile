# Modelagem em barro: padrão de implementação

Leia antes de modelar qualquer coisa nova: gente, bicho, roupa, cabelo, arma, objeto, casa, planta, pedra.

## Regras
Decisão do dono, 30/12/2026.

1. Modele por código. Um roteiro em `Tools/<Assunto>` refaz a peça do zero, sem passo à mão.
2. Não gere modelo no Meshy nem no Tripo. O que já veio de lá e está no jogo fica como está.
3. Trabalhe como em barro: uma massa única que se puxa, afunda, junta, corta e alisa. Não monte a forma com blocos encostados.
4. Mostre no visualizador 3D antes de pôr no jogo. O dono gira, olha e pede mudanças; refaça e mostre de novo.
5. Só grave em `Zeldexile/Assets` e no executável oficial depois do sim dele.
6. Não reduza polígonos para o modelo caber: os níveis de distância resolvem o custo.

## Como funciona

### O barro
O barro é um campo de distância: uma função que diz, para cada ponto do espaço, quão longe ele está da superfície. `Tools/Goblin/gob_sdf.py` é o exemplo: o corpo inteiro é um campo só, e a malha sai dele pronta e sem emenda.

| Gesto | No campo |
|---|---|
| Pôr uma bola ou um rolo de barro | `ell`, `cone` |
| Juntar alisando a emenda | `smin`, com o raio da emenda no último valor |
| Afundar, cavar | `smax` com a forma negativa |
| Riscar um sulco | profundidade que cai com a distância até a linha, como `risco` em `gob_sdf.py` |
| Puxar, entortar, afinar | deslocar o ponto antes de medir |
| Tirar a peça do barro | `polygonize`, que chama `surface_nets` |

O mesmo campo dá as normais (`grad`), as sombras de contato e a pintura, então tudo casa.

### O visualizador
Um programa só, para tudo. **Não crie outro visualizador.** Pedido do dono, 30/12/2026.

- O dono abre com dois cliques em `Visualizador.cmd`, na raiz do projeto. A janela traz a lista de peças à esquerda, o modelo no meio e os pedidos à direita.
- `Tools/Visualizador/catalogo.py` monta a lista: "Em aprovação" são as fichas de `Tools/Visualizador/fichas`; o resto vem dos modelos do jogo (heróis e trajes, moradores, criaturas, objetos, árvores, plantas e pedras, esculturas, peixes). Modelo novo na mesma pasta de um que já aparece entra sozinho, se o nome seguir o padrão; nome bonito vai em `NOMES`.
- Roupas e cabelos aparecem também sozinhos, em grupos por parte do corpo (cabelos, chapéus, camisas, macacões, calças, luvas, calçados, adornos). "Mostrar no corpo" veste a peça em quem a usa. Pedido do dono, 30/12/2026.
- `monta.py` converte a peça na primeira vez e de novo quando um arquivo de origem muda. O resultado fica em `Builds/visualizador/pecas`. Mudou o formato da conversão: some 1 a `FORMATO`.
- A página gira, aproxima, mostra em cor de barro, liga e desliga partes e muda a luz. Conforme a ficha, tem expressões, vento e balanço.
- Pedido marcado ou escrito fica salvo sozinho em `Tools/Visualizador/pedidos/<peça>.json`. A resposta aparece embaixo dele, com "Pedir de novo".
- Peça refeita entra sozinha na página aberta, sem mudar o ponto de vista.
- Só lê o jogo. Nunca grava nele. Só atende neste computador (`127.0.0.1:8791`).

## Receitas

### Modelar uma peça nova
1. Procure na biblioteca visual se já existe algo parecido.
2. Escreva o campo: massa grande primeiro, depois as médias, por último os detalhes. Olhe a cada etapa em cor de barro.
3. Tire a malha, dê UV, pinte com as paletas do jogo e, se a peça se mexe, ponha os pesos.
4. Pessoa parte do corpo base ([personagens-humanos](personagens-humanos.md)): esculpa sobre ele, sem mudar o esqueleto.
5. Salve o `.blend` em `Builds/<assunto>` e siga a receita abaixo.

### Mostrar ao dono
1. Crie `Tools/Visualizador/fichas/<nome>.json`. Basta `{"titulo": "Banco", "blend": "Builds/<assunto>/<nome>.blend"}`: as partes e as cores saem do `.blend`. `luzia.json` é o exemplo completo, com `pecas`, `materiais` (textura, tinta; `tipo` é `pele`, `liso` ou nada), `formas`, `expressoes`, `mexe` e `colar_nos`.
2. Abra a peça em `http://127.0.0.1:8791/?peca=<nome>` no navegador do app (`python Tools/Visualizador/programa.py --fundo` liga o programa sem abrir janela) e **olhe antes de mostrar**: frente, lado, costas, de perto, cor de barro.
3. Diga ao dono que abra o `Visualizador.cmd` e o que quer que ele julgue. Se ele estiver em outro aparelho, `python Tools/Visualizador/ver.py <nome>` grava uma página avulsa em `Builds/visualizador/<nome>.html` para mandar; nela os pedidos voltam por "Copiar pedidos".
4. Leia os pedidos com `Tools/Visualizador/pedidos.py`. A posição vem em metros (X para a esquerda da figura, frente em -Y, Z para cima).
5. Mude o roteiro (nunca a malha à mão), refaça, confira e responda: `python Tools/Visualizador/pedidos.py --feito <nome> 1 3 --resposta "o que mudou"`. O número `geral` responde ao pedido geral.
6. Com o sim, siga a ficha do assunto para pôr no jogo e apague a ficha e os pedidos da peça.

### Pôr na lista uma roupa ou um cabelo novo
1. Conjunto novo de herói: acrescente-o em `_heroi` e em `CONJUNTOS`, os dois em `catalogo.py`, com as partes que ele tem. Cabelo novo ganha nome em `FIOS`.
2. Gente em aprovação não precisa de nada: cada parte de `pecas` na ficha entra sozinha.
3. Parte com nome novo cai em "correias e adornos"; se for de outro grupo, ajuste `ROUPAS`.

### Atender um pedido sobre peça que já está no jogo
1. `pedidos.py` mostra a peça. Ache na ficha do assunto o roteiro que a faz.
2. Refaça em `Builds/<assunto>` e mostre por uma ficha nova, em "Em aprovação". Só depois do sim troque a do jogo.

## Não faça
- Pôr no jogo "para ele ver": o visualizador é para isso.
- Mandar só fotos no lugar do visualizador, ou fazer uma página nova para uma peça.
- Pintar listra ou bordado fino na textura da roupa: borra e vaza. Costure uma fita com malha e textura próprias, como `fita` em `lz50_roupas.py`.
- Julgar pela cor: confira a forma em cor de barro primeiro. Textura esconde volume errado.
- Deixar um roteiro de exportação gravar nos recursos do jogo por padrão. `lz60_exporta.py` só faz isso com a palavra `jogo`.

## Conferir
- A página abre sem erro, e frente, lado e costas foram olhados em cor de barro e com cor.
- O roteiro refaz a peça do zero com um comando.
- Depois do sim: a captura do assunto, no executável.

## Em aberto
- A Luzia foi começada antes desta regra: o rosto e a roupa foram esculpidos sobre malhas da Anahí, não de uma massa única. O dono ainda não disse se quer refazê-la.
- Animação ainda não toca no visualizador: ele mostra a pose de repouso.
- Ficam fora da lista o que o jogo monta em C# (barris, caixotes, casas, `CampCraft`, pedras e arbustos de `StylizedRock` e `StylizedTree`) e a caverna.
- Roupa e cabelo dos moradores antigos são uma malha só com o corpo: não há como mostrá-los separados. O pedido se marca no morador inteiro.
- Cores de árvores, pedras e esculturas são aproximadas: no jogo quem as pinta é o shader.
