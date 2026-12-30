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

- No Windows, gere o mesmo programa com `Tools/Visualizador/empacotar.ps1` (Python 3.11 com Pillow e NumPy). `desktop.py` embala o servidor e abre uma janela WebView2. O nome da janela e do executável é Exzel Editor. O ícone com engrenagem vem de `Tools/Visualizador/exzel-editor.png`. O empacotador mantém `Builds/VisualizadorWindows/Exzel Editor.exe` para compatibilidade e atualiza a cópia na raiz. Distribua `Exzel Editor/Exzel Editor.exe` e mantenha o projeto completo no PC de destino. A primeira abertura pede a pasta que contém Tools e Zeldexile e procura o Blender 3.6. As escolhas ficam em %LOCALAPPDATA%\Exzel\Visualizador\config.json. Se a pasta sumir, peça de novo. Use `--escolher` ou `--blender` para trocar. A janela usa 8792 ou uma porta local disponível, sem fechar a sessão de navegador em 8791.
- Em Heróis, `catalogo.armario` junta os FBX pelo nome original da malha e lê o lugar de cada peça nos JSON. Mantenha um corpo e todas as máscaras no mesmo pacote. Ao trocar, altere a visibilidade por lugar, carregue só as texturas que faltam e reaplique a pose. Nunca reabra a página para vestir o mesmo herói. Em Cabelos e Roupas independentes, mantenha o foco na peça isolada. Confira Anahí e Kaya com o rig em pose e câmera girada.
- O dono abre `Exzel Editor/Exzel Editor.exe` ou `Visualizador.cmd` na raiz. O comando prefere a cópia da raiz e aceita a de Builds se a primeira faltar. À esquerda, Catálogo volta às categorias. Ctrl+K busca em todo o catálogo sem distinguir acentos. Favoritos e os 20 recentes ficam neste navegador. Localizar peça atual volta ao grupo dela.
- No catálogo do editor, separe Boss (Ciclope ou Mapinguari, Tubarão ou Ipupiara), Mobs comuns e Animais domésticos. Preserve o grupo interno Criaturas para clipes e materiais e os IDs originais para pedidos. Essa classificação só aparece no editor. Mostre a CDS de aparição copiável no catálogo e os pontos de referência em CDS de aparição. Ao mudar a região ou o terreno, confira `MapinguariFight`, `IpupiaraFight`, as capturas dos dois e a conversão por `WorldCoords` em X, Y, Z, H.
- **Heróis** separa trajes, cabelos e peças do herói escolhido. O cabelo abre com o conjunto correspondente e a peça abre vestida. **Cabelos** separa penteados e depois as variações existentes. **Roupas** filtra por parte, personagem, traje e peça. Mostre só nome e personagem nas listas. Agrupe as peças do tronco em Peitoral. Com esse filtro ativo, mostre só a variação e o personagem. Preserve o nome original para a busca e o encaixe. Nessas duas categorias a peça abre isolada. Mostrar no corpo e Abrir conjunto dão acesso ao personagem.
- **Animações** lê os FBX de Animacoes e as ações de clipes_moradores pelo catálogo de `clipes.py`. `vis_clipes.py` amostra a 30 Hz com Blender e guarda os dados em Builds/visualizador/clipes. Para preparar tudo execute `Tools/Visualizador/clipes.py` com Python. `animacoes.js` retira o prefixo Mixamo, adapta a pose de repouso, interpola os giros e usa os pesos do mesmo rig. É prévia dos clipes, sem simular a lógica da Unity. Teste Anahí, Kaya, Chiquinha, Goblin e Ipupiara, o avanço quadro a quadro e a troca de peça com o clipe pausado.
- **Piso 3D** é o plano em perspectiva, com linhas de 10 cm e 1 m. A grade de medição ortográfica o substitui quando ativa. Em **Rig e poses**, os anéis 3D X vermelho, Y verde e Z azul acompanham a câmera e os eixos locais da junta na ordem de rotação Z, Y, X. Arraste no plano do aro ou pela tangente quando visto de perfil. Shift refina o giro. Respeite os limites do arquivo e só translade na edição de estrutura.
- À direita, Visual reúne exibição, luz e partes. Movimento reúne cabelo, balanço e expressão. Medir, Rig e poses, Desenhar e Pedidos têm painéis próprios. A ferramenta ativa em segundo plano tem um ponto no botão. Em telas estreitas, Todas as peças abre o catálogo e Esc o recolhe.
- `Tools/Visualizador/catalogo.py` monta a lista: "Em aprovação" são as fichas de `Tools/Visualizador/fichas`; o resto vem dos modelos do jogo (heróis e trajes, moradores, criaturas, objetos, árvores, plantas e pedras, esculturas, peixes). Modelo novo na mesma pasta de um que já aparece entra sozinho, se o nome seguir o padrão; nome bonito vai em `NOMES`.
- Roupas e cabelos aparecem também sozinhos, em grupos por parte do corpo (cabelos, chapéus, peitoral, macacões, calças, luvas, calçados, adornos). "Mostrar no corpo" veste a peça em quem a usa. Pedido do dono, 30/12/2026.
- `monta.py` converte a peça na primeira vez e de novo quando um arquivo de origem muda. O resultado fica em `Builds/visualizador/pecas`. Mudou o formato da conversão: some 1 a `FORMATO`.
- A página gira, aproxima, mostra em cor de barro, liga e desliga partes e muda a luz. Conforme a ficha, tem expressões, vento e balanço.
- **Visual do jogo** liga no catálogo inteiro uma prévia WebGL com luz de meio-dia, faixas de sombra e contorno. A opção fica guardada no navegador. A conta vem de `ToonLighting.cginc`, `ToonOutlineTextured.shader`, `HeroMaterials` e `AtmosphereController`. `monta.py` adapta `KayaFace.cginc` ao GLSL para manter os traços do rosto dele. Para a Anahí, adapte também `HeroHead.cginc` nos dois passes (luz e sombra). Meça o rosto a partir dos olhos em repouso como em `ModelledFace`, acompanhe a cabeça na pose e use `HeroEye.shader` para íris, pálpebras e reflexos. Preserve os quatro canais da pintura do FBX no campo `ink`. Em `HeroMaterials.Hair` a mecha vem da pintura e em `Loose` usa também a textura. Confira com a captura `-zxkaya -zxheroi anahi -zxparte rosto` e com o cabelo solto. A luz inicial segue os ângulos de `KayaCapture`. A prévia aplica a curva Neutral e a exposição de `PostProcessSetup`, mas não reproduz o clima, todos os pós-processos, a atuação facial ou todos os materiais especiais da cena.
- **Teste de cabelo** funciona no personagem e no cabelo avulso. Vento vai de 0 a 100%, com direção horizontal de −180 a 180 graus no modelo. **Puxar mecha** permite arrastar e soltar. **Rig do cabelo** mostra as cadeias que influenciam aquela peça. Os cachos da Luzia usam os dados dos vértices e só têm o osso da cabeça. A prévia de vento é separada da física da Unity e pausa para medir, marcar ou editar o esqueleto.
- **Desenhar** congela a imagem atual com grade, medições, rig e pontos abertos. Escolha cor, espessura e ferramenta. **Anexar ao pedido** grava o PNG e o comentário no projeto. Na página avulsa use **Baixar PNG**. Voltar ao 3D mantém o rascunho na página até uma nova captura ou recarga.
- Para medir, ligue **Grade métrica** e escolha Frente, Lado ou De cima. A câmera passa a ortográfica. A legenda mostra o lado de cada quadrado conforme o zoom e a linha forte marca cinco divisões. O painel mede a largura (X), a profundidade (Y) e a altura (Z) das partes visíveis em repouso, sem o corpo de prova de uma roupa avulsa. São medidas da malha do visualizador, antes de qualquer mudança de escala na cena.
- **Trena → Reta** mede a distância 3D entre dois cliques na superfície. Pode girar e aproximar entre os cliques. Ctrl + arrastar uma ponta reposiciona na superfície. Alt + arrastar o traço desloca a reta inteira no plano da vista, preservando a medida mesmo fora da malha.
- **Elíptica** usa um plano pelo centro da peça paralelo à vista do primeiro clique. Marque centro e borda, depois use Ctrl nas quatro alças para ajustar os dois raios. Alt arrasta a elipse. A circunferência é o perímetro da elipse desenhada, sem amostragem da superfície.
- **Adicionar outra** mantém as medidas numeradas e alterna as cores. × remove uma medida e Limpar tudo remove todas. Esc cancela o arraste, a medição em curso ou fecha a ferramenta. Fechar e reabrir preserva as medidas concluídas. Recarregar ou mudar partes ou expressão descarta as medidas. Elas não viram pedidos.
- **Rig e poses** abre sempre em **Testar pose** nos modelos completos com esqueleto. Arraste a junta para girar em 3D ou o anel da ponta para girar no plano da vista, com a base fixa. Na sobreposição, use a borda do anel do osso selecionado ou o centro da junta seguinte. Os campos aceitam graus além de uma volta. Somente **Editar estrutura** habilita deslocar juntas, informar X, Y e Z em centímetros, mudar comprimentos, dividir ossos e desfazer.
- Nos humanos, reproduza um movimento ou ajuste sua fase. Desmarque Ver ossos para olhar a roupa e compare com a pele oculta revelada quando houver máscara. **Concluir** gera um rascunho para copiar ou acrescentar ao pedido geral. Recarregar descarta a edição local.
- Pedido marcado ou escrito fica salvo sozinho em `Tools/Visualizador/pedidos/<peça>.json`. A resposta aparece embaixo dele, com "Pedir de novo".
- Peça refeita entra sozinha na página aberta, sem mudar o ponto de vista.
- Só lê o jogo. Nunca grava nele. Só atende neste computador (`127.0.0.1:8791`).

## Receitas

### Organizar o catálogo e as ferramentas
1. Mantenha os ids, o vínculo com o pacote de origem e os links por peça. `navigation` em `catalogo.py` monta os filtros para a lista do servidor. Use somente combinações que o modelo oferece. Uma categoria sem subdivisões dispensa filtro de tipo.
2. `Tools/Visualizador/interface.js` organiza os painéis e o catálogo. `Tools/Visualizador/interface.css` cuida das colunas, do catálogo recolhido e da tela pequena. Os dois entram pela mesma página da janela e da versão avulsa.
3. Confira uma roupa no herói e isolada, penteados com e sem chapéu, busca sem acento, favoritos, medições, rig e desenho. Preserve o ponto de vista e as medidas ao trocar apenas o painel.

### Ler um pedido com esboço
1. Execute `Tools/Visualizador/pedidos.py` com Python e abra cada imagem indicada ao lado de `e1`, `e2` etc. Confira o comentário, a peça e a versão do modelo. O primeiro anexo cria a subpasta esbocos na pasta de pedidos. O texto e o identificador da imagem ficam em `esbocos` no JSON da peça.
2. Responda com `python Tools/Visualizador/pedidos.py --feito <peça> e1 --resposta "o que mudou"`. Não apague os anexos ao atualizar os pontos ou o texto geral.
3. `monta.pagina()` incorpora `rig.js`, `cabelo.js` e `esboco.js` tanto na janela local quanto no arquivo avulso. Ao mudar a captura, teste com a trena e com o rig. Ao mudar o vento, teste a volta ao repouso após soltar a mecha.

### Manter a prévia de rig
1. Em `vis_exporta.py`, leia a hierarquia antes de soltar as malhas. Exporte os índices e pesos de cada vértice na mesma ordem de `malhas.bin`. Suba `FORMATO` em `monta.py` ao mudar o pacote.
2. A janela e a página avulsa incorporam `Tools/Visualizador/rig.js`. A prévia usa pesos da malha, estima a divisão por projeção e usa a junta seguinte como ponta dos membros quando o FBX inventa o comprimento. Não grava no esqueleto base.
3. Confira arraste, divisão, desfazer, poses e pedido com os dois heróis e um morador. Os movimentos de prova são procedurais. Física, músculos e correções da Unity exigem conferência no jogo depois da aprovação.
4. Preserve os limites locais ativos por eixo do FBX e as travas e restrições locais de rotação do Blender. Na ausência deles, deixe a rotação livre. Confira o anel terminal do Ipupiara em `leque_alto3` e verifique que girar mantém a base e o comprimento.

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

## Histórico de edição no Exzel Editor

A barra fixa abaixo das ferramentas usa `historico.js`. Desfazer (Ctrl+Z), Refazer (Ctrl+Y ou Ctrl+Shift+Z) e Descartar alterações valem para a ferramenta editada. O histórico fica na memória da janela, com até 80 ações por ferramenta e por clipe. O descarte exige confirmação e também pode ser desfeito. No rig volta à estrutura e pose originais. Na animação volta ao clipe do jogo em todos os quadros e mantém os FBX temporários. Nos pedidos volta aos pontos e textos iniciais e grava essa restauração pelo fluxo normal. Nova captura e anexo iniciam outro histórico de esboço. Campos de texto mantêm os atalhos nativos.

Para incluir outra edição de rig ou quadro, chame **saveEdit()** antes da primeira alteração do gesto. Para as outras ferramentas, registre o estado em **panelState**, restaure em **restorePanel** e chame **rememberPanel** depois da mudança. Não guarde malhas, objetos DOM ou câmeras no histórico. Confira arraste longo, troca de quadro, divisão de osso, descarte, refazer e edição após desfazer. O teste do executável verifica uma rotação temporária sem gravar FBX.

## Correções de animação no Exzel Editor

Em **Rig e poses**, ative **Mover osso** para arrastar a junta ou o segmento selecionado. O painel no canto superior direito troca os aros pelas setas X, Y e Z da cena, orientadas pela câmera. Arraste a seta para isolar um eixo, o quadrado para usar um plano ou o valor para ajuste fino. Shift reduz o passo. Duplo clique no valor zera o deslocamento daquele eixo. Em pose, os deslocamentos são de teste e somem ao zerar a pose. Em estrutura, entram no histórico e na proposta. Desative o modo para voltar aos giros de pose.

Em Animações, pause, avance com −1 e +1 e ative **Editar quadro**. Selecione uma junta no modelo ou na lista. Arraste os arcos 3D, a junta ou a ponta, ou digite graus por eixo. Com **Mover osso**, os campos passam a indicar deslocamento em centímetros. Girar e mover coexistem na mesma amostra de 30 Hz. Zerar osso limpa ambos. O painel de movimento vem de `mover.js`. O rig conserva o repouso e o comprimento dos ossos. Confira também o quadro anterior, o seguinte e a reprodução. O botão **Salvar cópia** grava um FBX e uma ficha JSON na pasta de revisão da raiz. Para continuar a edição selecione o mesmo personagem e clipe e reabra a versão com a mesma base.

`edicao.js` aplica a correção aos descendentes e converte os eixos para o clipe de origem. `temporarias.py` valida o pedido e numera as versões por clipe. `vis_edita.py` usa o importador do Blender 3.6, altera as curvas de rotação e posição do FBX, cria as trilhas de posição ausentes e relê a cópia para verificar as duas transformações. Ao trocar o Blender teste a importação, o primeiro e último quadros, ações compartilhadas e duas exportações no mesmo minuto. Siga a ficha de movimento e animação para aprovar ou descartar.

## Em aberto
- A Luzia foi começada antes desta regra: o rosto e a roupa foram esculpidos sobre malhas da Anahí, não de uma massa única. O dono ainda não disse se quer refazê-la.
- Ficam fora da lista o que o jogo monta em C# (barris, caixotes, casas, `CampCraft`, pedras e arbustos de `StylizedRock` e `StylizedTree`) e a caverna.
- Roupa e cabelo dos moradores antigos são uma malha só com o corpo: não há como mostrá-los separados. O pedido se marca no morador inteiro.
- Cores de árvores, pedras e esculturas são aproximadas: no jogo quem as pinta é o shader.
