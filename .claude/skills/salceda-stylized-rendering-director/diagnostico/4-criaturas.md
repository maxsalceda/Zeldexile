# Diagnóstico 4: criaturas, 23/12/2026

> Foto tirada por leitura de código; confirme na captura antes de agir; risque o item quando resolver.

Marcas: [leitura] li no código ou em documento; [conta] calculei; [suspeita] hipótese sem prova no executável; [visto] abri a imagem (com a data dela); [medido] um programa ou o jogo deu o número. Caminhos: `SH/` = `Zeldexile/Assets/Zeldexile/Resources/Shaders/`, `SC/` = `Zeldexile/Assets/Zeldexile/Scripts/`, `RS/` = `Zeldexile/Assets/Zeldexile/Resources/`. Sem números de linha: procure pelo símbolo. As receitas T1 a T7, a escada de distâncias e os comandos completos estão em `references/especialistas/4-criaturas.md`; a bancada, em `references/bancada.md`. Contas de traço: câmera do jogo a 60° e 1080p; na janela das capturas (1600×900) a largura natural cai para 0,83 e os pisos não. As imagens [visto] foram abertas em 23/12/2026, reduzidas ou ampliadas com `folha.py`; são de 19 a 23/12 e podem não ser do build atual.

## Deficiências, da mais grave para a menos

1. **O que é:** a tinta de tier só está calibrada para o goblin (o Bugio azul não se lê azul), e o tier tem duas paletas na tela: a do corpo e a da barra de vida. É o mesmo defeito do item 2 de `diagnostico/1-direcao-de-arte.md`; a fonte é este item.
   - **Evidência:** [leitura] `Surf` normaliza tom e matiz por `1.84` e `(1.04, 1.087, 0.433)`, que são a pele lisa do goblin, `(0.565, 0.590, 0.235)` em `Tools/Goblin/gob_tinta.py`; o Bugio usa as mesmas cores de `Dye` sobre pelo ruivo. [medido nos PNG de textura, refeito hoje; conta pela fórmula] no texel mediano da pele o azul do Bugio sai `(0.20, 0.21, 0.26)` (saturação 0,25, contra 0,46 no goblin), o negro `(0.19, 0.10, 0.14)` e o prata `(0.42, 0.31, 0.37)`. [visto] `Builds/zb/bugio/bugio-tiers.png` (19/12): um malva, um vinho escuro, um cinza-ardósia e o ruivo base; nenhum se lê azul nem prata. `Builds/itens/goblin-tiers.png` (19/12) e `Builds/Windows/flamirubu/mod-tiers.png` (23/12) se leem; o Flamirubu só porque `FlamirubuActor.Dye` usa cores desviadas para o verde, feitas no olho. [leitura] A barra de vida usa outra paleta (`Palette.ForTier`, chamada em `SC/Runtime/UI/GameHud.cs`): o tier base tem barra vermelha `(0.78, 0.26, 0.20)` sobre um goblin oliva.
   - **Onde:** `SH/Goblin.shader` (`Surf`, linhas de `tone` e `hue`); `Dye` em `GoblinActor.cs`, `BugioActor.cs`, `FlamirubuActor.cs` (`SC/Runtime/Characters/`); `SC/Runtime/World/Palette.cs`. **Checagem:** C5.
   - **Confirmar:** `-zxgoblin`, `-zxbugio` e `-zxflamirubu -zxparte modelo`; os três `-tiers` numa folha e `paleta.py` com uma região por bicho (matiz e `sat` do azul; `y50` do prata e do negro). Comandos na seção 6 de `references/especialistas/4-criaturas.md`.
   - **Correção:** receita T1 (base de pele por bicho). **Tamanho:** média. **Depende do dono:** sim (pergunta 1).

2. **O que é:** a 50 m a linha das criaturas tem 0,2 px, com quatro das oito contas de traço do jogo no mesmo quadro, e a regra "silhueta legível a 50 m" nunca foi medida.
   - **Evidência:** [conta] (fonte da conta: `references/especialistas/2-shaders.md`, seção 2.4) corpo pintado: 7,3/d px; piso de 1 px até 15,6 m (13 m a 900p); 0,46 px a 30 m; 0,23 px a 50 m (0,17 a 900p), num goblin de 24 px de altura. Herói: piso fixo de 1,2 px até 28/12/2026; hoje 0,24 px a 50 m, igual à criatura. Geleca: piso de 1,4 px (a 50 m, uns 16 px de largura, quase 3 deles de tinta). Andirá: abaixo de 1 px além de 3,3 m. Morador: zero além de 33 m. [medido] só existe de perto: `contorno.py` em `Builds/Windows/raridade/camp-vista-1.png` (22/12, goblins a uns 14 m com lente de 46°, o mesmo que uns 10 m na lente do jogo; caixas 590,440,700,565 e 880,430,960,545) deu mediana de 1 px, p90 de 3 e 2 px, traço em 8,4 % e 7,6 % da caixa; [visto] na ampliação a linha é contínua. Nenhuma imagem mostra o trecho abaixo do piso. Abaixo de 1 px a linha só existe como cobertura parcial do MSAA e pode faiscar quando o bicho anda [suspeita].
   - **Onde:** passe `OUTLINE` de `SH/Goblin.shader` (variável `px`); passe de tinta de `SH/Slime.shader`; `SH/Andira.shader`; comparar com o `OUTLINE` de `SH/ToonOutlineTextured.shader`. **Checagem:** C2 (e C7 em movimento).
   - **Confirmar:** a escada de distâncias da seção 6 de `references/especialistas/4-criaturas.md` (herói a 2 m do fogo do acampamento da entrada, câmera recuando pelo lado aberto a 5, 15, 30 e 50 m, com Kaya e com Anahí); `contorno.py` até uns 25 m e borda ampliada daí em diante. `-zxmapinguari -zxparte modelo` dá o `modelo-6` (46 m, herói ao lado), mas com lente de 40°: a linha ali é a que o jogo mostra a uns 29 m. Em movimento, só o dono no jogo: não há rajada.
   - **Correção:** receita T2 (tinta que desbota em vez de casca que some); a lei única de largura é a receita R4 de `references/especialistas/2-shaders.md`. **Tamanho:** média. **Depende do dono:** sim (pergunta 2).

3. **O que é:** criatura e herói não partilham a luz: faixa, degrau de sombra, rim e chuva divergiram, e de noite o bicho tem uma luz que o cenário não tem.
   - **Evidência:** [leitura] faixa do herói em `+0,10 / 0,06` (`KayaBody.cs`, com o motivo escrito: dentes do mapa de sombra na luz rasante), da criatura em `−0,06 / 0,075`; sombra projetada com degrau adaptativo no herói e fixo `0.4..0.6` na criatura; rim 0,20 contra 0,16 (0,06 em pele e cabelo); na chuva o herói ganha borda fria e a criatura só escurece; o chão escurece sob os pés do herói (`ZxContactShade`) e não sob os bichos. De noite `LightingCreature` soma `night * sky * (...)`, termo que `LightingToon` (o cenário) não tem. [visto] `Builds/itens/goblin-noite.png` e `Builds/zb/bugio/bugio-noite.png` (19/12): goblin oliva (junto do fogo) e bugio ruivo mais claros e saturados que o capim em volta; os olhos são o ponto mais claro, sem halo. Atenção: o goblin lilás claro de `camp-noite` é o arqueiro branco, não efeito da noite [visto em `Builds/Windows/raridade/camp-noite.png`, 22/12, e `Builds/itens/camp-noite.png`, 19/12: arco na mão; medido com `paleta.py` na primeira, caixas 0.150,0.565,0.215,0.700 e 0.24,0.60,0.36,0.72: y95 de 0,33 no goblin contra 0,21 no chão ao lado]. De dia, menos área em sombra que o herói e serrilha na passagem são [suspeita].
   - **Onde:** `LightingCreature` em `SH/Goblin.shader`; `LightingToonTextured` em `SH/ToonOutlineTextured.shader`; `KayaBody.cs`, `HeroMaterials.cs`. **Checagem:** C5, C6.
   - **Confirmar:** `-zxmapinguari -zxparte modelo` (herói a 3,4 m do chefe) e a escada do item 2 às 10 h, ao poente, às 22 h e com `tempo Rain`, com Kaya e com `-zxheroi anahi`; `paleta.py` com uma região para o herói e outra para o bicho (`d_matiz_sombra`, `razao_sat`).
   - **Correção:** receita T4; a luz de noite se decide em `references/especialistas/6-luz-e-clima.md` (seção 5.6), e quem leva essa pergunta ao dono é o item 2 de `diagnostico/6-luz-e-clima.md`. **Tamanho:** média. **Depende do dono:** não para a faixa; sim para tinta de sombra, rim e noite (pelos diagnósticos 1 e 6).

4. **O que é:** a troca de LOD dos bichos é seca, e ninguém mediu a que distância ela acontece.
   - **Evidência:** [leitura] `LODGroup` com `LOD(0.11f)` e `LOD(0.006f)` (0,14 e 0,004 no Mapinguari), sem `fadeMode` em arquivo nenhum. [conta] (fonte: `references/especialistas/8-desempenho.md`, seção 2.3) com `lodBias 2` a troca cai entre 24 e 47 m para caixas de 1,5 a 3 m, de onde o jogador avalia um acampamento; o tamanho real da caixa de cada bicho não foi lido. [leitura em `Tools/`] a malha de longe guarda 0,28 dos triângulos no goblin, 0,22 no bugio, 0,20 no Mapinguari e uns 0,23 no Flamirubu: se ela perde orelha, tufo ou bico, é estalo de silhueta [suspeita]. Além de 50 m o bicho calmo anima a 15 Hz (`EnemyBrain.DistantBeat`) [leitura], o que pode se ler como tranco [suspeita]. O pontilhado da natureza não é saída pronta: já aparece como xadrez parado nas copas do pomar [visto na ampliação de `Builds/Windows/shot-vale.png`, 23/12; medido com `xadrez.py` na caixa 0,230,1600,340: 0,35 %].
   - **Onde:** `Setup` em `GoblinActor.cs`, `BugioActor.cs`, `FlamirubuActor.cs`, `MapinguariActor.cs`, `GelecaActor.cs`; `SC/Runtime/Combat/EnemyBrain.cs` (`Beat`, `Pace`). **Checagem:** C7 (e C2).
   - **Confirmar:** `-zxponto`, uma foto a cada 2 m entre 20 e 55 m de um acampamento; `comparar.py` com `--regiao` no bicho entre fotos vizinhas; depois o dono andando no jogo.
   - **Correção:** receita T6: medir, empurrar o limiar para onde o bicho tem menos de uns 40 px, fazer a malha de longe preservar a silhueta. **Tamanho:** pequena para medir e empurrar; média para refazer a malha. **Depende do dono:** não (a regra "nunca à vista" já é dele); pontilhado só com o sim dele.

5. **O que é:** as capturas de criatura não mostram o que as regras pedem: bicho a 50 m, tier de noite, chuva, geada, fogo e movimento.
   - **Evidência:** [leitura] distância: o mais longe que um bicho comum aparece é a 17 m com lente de 46° (`vista-1..3` de `-zxcamp`; uns 12 m na lente do jogo), onde o traço ainda está no piso; o Mapinguari aparece a 46 e 40 m, mas com lente de 40°; retratos, `tiers` e vistas usam de 34° a 50°. Tier: `tiers` só de dia; fora deles, só o goblin azul do bosque em `vista-3`; as `noite` trazem o tier base (ou o arqueiro branco). Clima e estado: nenhuma captura de inimigo muda o tempo nem usa elemento. Movimento: as `luta-NN` são fotos a cada 10 a 30 quadros, que não servem a `cintilacao.py` nem a `estabilidade.py`; as sequências de quadros seguidos (`-zxduel`, `-zximpact`, `-ilha -zxrunas`) não têm bicho pintado; nenhum roteiro pronto da skill enquadra um bicho. Hoje C2 a 50 m, C6 e C7 em bicho não têm prova.
   - **Onde:** `GoblinCapture.cs`, `BugioCapture.cs`, `GelecaCapture.cs`, `FlamirubuCapture.cs`, `AndiraCapture.cs`, `MapinguariCapture.cs`, `CampCapture.cs`, `PlacesCapture.cs`, `BuildCapture.cs` (`SC/Runtime/Gameplay/`). **Checagem:** C2, C6, C7, C9.
   - **Confirmar:** listar os arquivos de uma rodada de cada bandeira e procurar tier à noite, chuva e distância.
   - **Correção:** sem código, já dá para rodar a escada do item 2 (também em outra hora e com `tempo Rain`) e fotografar o goblin azul do bosque. Com código no jogo: uma ordem de `-zxponto` que crie um bicho de tier e estado dados, e a `rajada` (já na lista de faltas de `references/bancada.md`, seção 11). **Tamanho:** média. **Depende do dono:** sim (pergunta 5).

6. **O que é:** três bichos com textura gerada, de luz pintada dentro, ao lado de um goblin pintado em guache por código.
   - **Evidência:** [visto] `Builds/zb/bugio/bugio-tiers.png` e `bugio-noite.png` (19/12): o pelo do bugio é textura ruidosa com manchas escuras fixas. `Builds/Windows/flamirubu/mod-tiers.png` (23/12): a pena do Flamirubu é mais limpa, mas tem o escuro de baixo do corpo pintado na textura. O goblin (`Builds/itens/goblin-tiers.png`, 19/12) tem tinta lisa em degraus. [leitura] A máscara desses três sai de limiar de cor (`bug_rig.py`, `fla_rig.py`, `map_rig.py`). O Mapinguari não foi visto em imagem do jogo. Sob a faixa de dois tons, sombra assada não gira com o sol [suspeita].
   - **Onde:** `RS/Models/Skinned/bugio_cor.png`, `flamirubu_cor.png`, `mapinguari_cor.png`; `Tools/Bugio`, `Tools/Flamirubu`, `Tools/Mapinguari`. **Checagem:** C5.
   - **Confirmar:** retratos de `-zxbugio`, `-zxflamirubu -zxparte modelo` e `-zxmapinguari -zxparte modelo` numa folha ao lado dos de `-zxgoblin`; o mesmo bicho às 8 h e às 16 h com `-zxponto`.
   - **Correção:** repintar por código, ou receita T3 (faixa quebrada pelo desenho). **Tamanho:** grande para repintar; média para a T3. **Depende do dono:** sim (pergunta 3).

7. **O que é:** peso de traço por parte só existe no goblin, e a casca pode abrir nas quinas.
   - **Evidência:** [leitura] o shader multiplica a largura pelo vermelho do vértice; só `gob_modelo.py` grava o atributo `traco` e só `gob_anima.py` exporta cor (`colors_type='LINEAR'`). Bugio, Mapinguari e Flamirubu exportam com `'NONE'` e recebem 1 em tudo: dente, garra, bico e dedo levam a mesma tinta das costas. A casca é empurrada pela normal do vértice: o goblin sai com uma normal por vértice; a espada e o escudo de pedra do Mapinguari têm aresta dura a partir de 32°, e o Flamirubu a partir de 70°. Que a linha rasgue nessas quinas é [suspeita].
   - **Onde:** `Tools/Bugio/bug_anima.py`, `Tools/Mapinguari/map_anima.py` e `map_rig.py`, `Tools/Flamirubu/fla_anima.py` e `fla_rig.py`; `px *= v.color.r` e `v.normal` no `vert` do `OUTLINE`. **Checagem:** C2.
   - **Confirmar:** `retrato-1..4` de `-zxbugio` e `-zxflamirubu` contra os do goblin (mãos, boca e bico empastados de tinta); quina da espada e do escudo ampliada em `modelo-1..4` de `-zxmapinguari -zxparte modelo` (9 a 13 m).
   - **Correção:** gerar `traco` nos três scripts e refazer a arte; normal soldada para a casca (receita T2). **Tamanho:** média. **Depende do dono:** não.

8. **O que é:** o clarão de dano acende o corpo inteiro, entra no bloom e é o único aviso desenhado do acerto nas criaturas do vale. A falta de faísca é o item 2 de `diagnostico/7-efeitos.md` e o orçamento de clarões por golpe é de `references/especialistas/7-efeitos.md` (seção 5.9); o corpo do bicho é daqui.
   - **Evidência:** [leitura] quando o bicho apanha (`Health.Damaged`), `_Hurt` soma até `(0.65, 0.56, 0.46)` de emissão em todo o corpo, caindo em 0,16 s (×0,7 no Mapinguari; a geleca soma `(1, 0.92, 0.82) * 0.7`). A faísca de contato (`ImpactCues.Emit`) só é chamada por `ImpactMotion.cs`, que os atores de criatura não usam [leitura, por busca]. [conta] (fonte do bloom: `references/especialistas/6-luz-e-clima.md`, seções 2.11 e 5.8) o limiar 0,95 vale ≈ 0,89 neste projeto Gamma e o joelho 0,6 faz o brilho entrar desde ≈ 0,36: um corpo claro em 0,6 mais o clarão passa de 1,2, e perto de um terço disso vai para o bloom. Um golpe que pega mais de um bicho acende todos no mesmo quadro; que incomode é [suspeita]. O ruído do fogo (`_Burn`) faiscar ao longe é [suspeita].
   - **Onde:** `Emission` em `Surf` (`SH/Goblin.shader`); `ZxGelStates` em `SH/Slime.shader`; `Update` dos atores; `SC/Editor/PostProcessSetup.cs`. **Checagem:** C7.
   - **Confirmar:** `luta-*` de `-zxgoblin` e de `-zxcamp`, para o olho; as fotos só pegam o clarão por sorte (uma a cada 0,33 a 0,5 s para um clarão de 0,16 s). Medir pede quadros seguidos, que não existem para bicho (item 5).
   - **Correção:** receita T7 (mistura com teto, depois só na borda). **Tamanho:** pequena. **Depende do dono:** sim (pergunta 4).

9. **O que é:** anel de "pele" em volta de olhos e veios nos tiers.
   - **Evidência:** [leitura] a máscara tem "pele" no meio (0,5); com filtro bilinear e mipmaps, toda fronteira entre brilho (1) e resto (0) passa por 0,5 e recebe tier, costura e brilho molhado: veios do goblin (0,80 ao lado de 0), íris do Flamirubu, olhos e brasa do Bugio. `fla_rig.py` já reduz a textura tomando o maior alfa em vez da média; o filtro e os mips do jogo fazem a média de novo. O anel visível é [suspeita].
   - **Onde:** `skin` e `glow` em `Surf`; `.meta` das texturas em `RS/Models/Skinned/`; os quatro geradores em `Tools/`. **Checagem:** C5.
   - **Confirmar:** `retrato` de perto de um tier não base. Não existe hoje (item 5); por ora, ampliar os olhos nos `-tiers`.
   - **Correção:** receita T5 (muda o shader e os quatro geradores juntos). **Tamanho:** média. **Depende do dono:** não.

10. **O que é:** olhos e veios seguem o relógio, não o escuro.
    - **Evidência:** [leitura] `night = 1 - _ZxSunDir.w` em `Surf`: de dia, dentro da caverna, o goblin fica com o brilho de "dia". O Andirá já usa `saturate(1 - _ZxSunDir.w * (1 - zxRoom))`. A caverna tem goblins (`Den` em `SC/Runtime/World/Region/CaveWorld.cs` chama `GoblinCamp.Spawn`).
    - **Onde:** linha da `Emission` em `SH/Goblin.shader`; comparar com `dark` em `SH/Andira.shader`. **Checagem:** C6.
    - **Confirmar:** foto dos goblins da caverna ao meio-dia com `-zxponto` (a posição do covil está em `Den`; sem `vivos` eles ficam parados, o que basta para ver o olho).
    - **Correção:** receita T6 (olho que acende no escuro). **Tamanho:** pequena. **Depende do dono:** não.

11. **O que é:** geleca, peixes e borboletas não recebem sombra; a geleca ignora caverna, nuvem e chuva.
    - **Evidência:** [leitura] `ZxGelLight` e os `frag` de `Fish.shader` e `Butterfly.shader` não leem o mapa de sombra; `Slime.shader` não chama `ZxEnter` nem lê `ZxCloudShadow` e `_ZxWetness`; `GelecaActor` desliga `receiveShadows`. Debaixo de copa ou barranco a geleca fica mais clara que a pedra ao lado [suspeita].
    - **Onde:** `SH/Slime.shader` (`ZxGelLight`), `SH/Fish.shader`, `SH/Butterfly.shader`, `GelecaActor.cs`. **Checagem:** C5, C6.
    - **Confirmar:** `-zxslime` (`margem`) e uma foto de `-zxponto` de uma geleca sob árvore; `paleta.py` com geleca e chão sombreado.
    - **Correção:** ler cômodo, nuvem e molhado no gel; sombra recebida pede conversa com `references/especialistas/2-shaders.md` (passe transparente não a recebe de graça no Built-in). **Tamanho:** média. **Depende do dono:** não.

12. **O que é:** o traço não acompanha tier, geada, fogo nem dano.
    - **Evidência:** [leitura] a cor da linha vem de `_OutlineColor` e do albedo-base no mip 3; não lê `_SkinTint`, `_Frost`, `_Burn` nem `_Hurt`. Um bicho prateado ou congelado mantém a linha morna do bicho base; que se note é [suspeita].
    - **Onde:** `frag` do passe `OUTLINE` em `SH/Goblin.shader`. **Checagem:** C5.
    - **Confirmar:** ampliar a borda nos `-tiers`; geada não tem captura (item 5).
    - **Correção:** levar a tinta de tier e a geada à cor da linha. **Tamanho:** pequena. **Depende do dono:** não.

13. **O que é:** o brilho do Mapinguari pode anunciá-lo de longe.
    - **Evidência:** [conta] parado ele tem `_Glow 0,7`; de noite o fator é 1,6, então olhos e veios emitem 1,12 vez a cor pintada, bem dentro do bloom; no raio `_Glow` vai a 3,2. O teto do bloom (2,8) vira perto de 9,6 depois da conversão e não segura esse brilho (fonte: `references/especialistas/6-luz-e-clima.md`, seção 5.8). [leitura] O feixe (`SH/Prism.shader`) não inclui `Atmosphere.cginc`: não some na névoa. [conta] O `LODGroup` dele só o esconde abaixo de 0,4 % da altura da tela (0,2 % com o `lodBias 2`): é desenhado do vale inteiro. Que vire ponto de luz visto do vale é [suspeita].
    - **Onde:** `MapinguariActor.cs` (`BaseGlow`, `Update`); `SH/Prism.shader`; `SC/Runtime/Combat/PrismBeams.cs`. **Checagem:** C6.
    - **Confirmar:** `-zxmapinguari -zxparte modelo` (`noite`, a 11 m; `modelo-6`, de dia) e, principalmente, uma foto noturna de `-zxponto` a 60°, do vale para o alto onde ele mora (o lugar está no `AGENTS.md`; dê à foto um nome neutro).
    - **Correção:** baixar o brilho parado ou fazê-lo cair com a distância; névoa no feixe com `references/especialistas/7-efeitos.md`. **Tamanho:** pequena. **Depende do dono:** não (a regra "nada o anuncia" já é dele).

14. **O que é:** miúdos da morte, das armas e da partida.
    - **Evidência:** [leitura] o grão do pó é ruído em UV (`ZxDust`): muda de tamanho de um bicho para outro e mostra costura (a diferença visível é [suspeita]). O ShadowCaster de `Andira.shader` não recorta o pó: o morcego desfeito ainda faz sombra inteira. A arma do goblin (`TravelGear.Piece`, sem tinta) some na morte, e arma e pinha não têm traço. O Flamirubu em voo encolhe até zero no último 1,2 s (`FlamirubuActor.Soar`).
    - **Onde:** `ZxDust` em `SH/Goblin.shader`; último passe de `SH/Andira.shader`; `GoblinActor.cs`, `FlamirubuActor.cs`. **Checagem:** C7, C5.
    - **Confirmar:** quadros de pó de `-zxgoblin`, `-zxmapinguari -zxparte luta` e `-zxandira`; `poente-1..9` de `-zxflamirubu`.
    - **Correção:** receita T6 (pó com grão em metros; recorte no ShadowCaster). **Tamanho:** pequena cada. **Depende do dono:** não; pó solto no ar seria efeito novo, só se ele pedir.

15. **O que é:** duas texturas de 4096² para bichos vistos de longe.
    - **Evidência:** [leitura] `goblin_cor.png` e `mapinguari_cor.png`: 4096² RGBA com mipmaps, filtro bilinear, anisotropia 1 no `.meta`, com o Ultra forçando o filtro anisotrópico (`anisotropicTextures: 2`). [conta] uns 21 MiB cada na placa se o formato for BC3; o formato e o nível de anisotropia que vale no jogo são [suspeita]. O goblin tem 1,3 m (`controller.height` em `GoblinCamp.Spawn`) e se vê quase sempre a mais de 5 m.
    - **Onde:** `.meta` em `RS/Models/Skinned/`; `Zeldexile/ProjectSettings/QualitySettings.asset`. **Checagem:** C8.
    - **Confirmar:** `bateria.py` com `--gpu` antes e depois de reduzir (memória lida pelo pico); retrato de perto para ver o que se perde.
    - **Correção:** reduzir para 2048² se o retrato aguentar; o parecer de custo é de `references/especialistas/8-desempenho.md`. **Tamanho:** pequena. **Depende do dono:** não.

16. **O que é:** aves, peixes, insetos e andorinhões estão fora da linguagem de traço.
    - **Evidência:** [leitura] nenhum tem contorno; aves e andorinhões usam o Toon do mundo, que não é a luz das criaturas (as aves com cor de vértice, os andorinhões com uma cor só, `Palette.Solid`). Pode ser de propósito: são pequenos e distantes; o código não diz.
    - **Onde:** `ValleyBirds.cs`, `MeadowSwarms.cs`, `ValleySwifts.cs`, `LakeLife.cs`. **Checagem:** C5.
    - **Confirmar:** `-zxvale` (`ave-<Espécie>-1..3`, `revoada`), `-zxlago -zxparte peixes`.
    - **Correção:** nenhuma até o dono responder; se quiser linha, casca só nas aves grandes. **Tamanho:** pequena a média. **Depende do dono:** sim (pergunta 6).

## O que esta foto não conferiu

Esta foto não rodou o jogo nem captura nenhuma. O que foi medido hoje saiu de imagens que já existiam em `Builds/` e dos PNG de textura.

- **Nunca medido:** bicho a mais de 17 m na lente do jogo (a regra dos 50 m); a escada de distâncias com um bicho no quadro (o ponto e o rumo saíram de conta sobre `GoblinCampSites.cs` e `GoblinCamp.cs`; o lado aberto só foi visto livre até 17 m); a distância real da troca de LOD; o efeito na imagem do bloom convertido.
- **Suspeitas sem imagem:** linha que abre nas quinas, anel da máscara, traço distante que faísca, Mapinguari visível do vale, sombra assada que não gira; o formato comprimido das texturas e o nível de anisotropia; se os goblins da caverna aparecem em `-zxlugares -zxparte lapa`; o Mapinguari em imagem do jogo.
- **Falta código no jogo (pergunta 5):** ordem de `-zxponto` que crie um bicho de tier e estado dados; ordem `rajada`. **Falta na skill:** um roteiro pronto de criatura em `roteiros/` (quem cuida é o dono de `scripts/roteiro.py`).

## Perguntas para o dono

1. Azul, negro e prata devem ser a mesma cor em todos os bichos (e na barra de vida), ou cada espécie pode ter a sua versão?
2. De longe, a uns 50 m, o bicho precisa de contorno escuro visível, ou basta a forma dele firme, na cor do corpo?
3. Bugio, Flamirubu e Mapinguari devem ser repintados com a pintura lisa do goblin, ou ficam como estão?
4. Quando o bicho apanha, o corpo inteiro pisca claro. Pode ficar mais fraco, ou só na borda, perto de onde o golpe pegou?
5. Posso acrescentar ao jogo recursos que servem só para fotografar (pôr um bicho de qualquer nível, azul, negro ou prata, congelado ou em chamas, diante da câmera, e gravar uma luta quadro a quadro)? Isso pede gerar o executável de novo.
6. Aves, peixes e insetos ficam sem contorno de propósito?
