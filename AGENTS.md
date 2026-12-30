# Instruções para agentes

## Padrões: leia antes de implementar

Todo sistema tem uma ficha em `Docs/Padroes`, com regras, funcionamento, receitas e o que não fazer. **É obrigatório segui-las**: elas existem para que toda IA
implemente do mesmo jeito, sem analisar o jogo inteiro e sem inventar um segundo caminho.

1. Leia `Docs/Padroes/arquitetura.md` e, pela tabela de `Docs/Padroes/README.md`, só as fichas da tarefa. Quem delega a outro agente manda-o ler as mesmas.
2. Siga a receita e imite o exemplo que ela cita. Se a ficha não cobrir o caso, faça como o sistema mais parecido e acrescente a receita.
3. Mudou o modo de um sistema funcionar: atualize a ficha na mesma tarefa. Código e ficha em desacordo: confirme no código e corrija a ficha.
4. Antes de encerrar, `python Tools/Biblioteca/padroes.py --confere` (uns 3 s) sai com código 1 se uma ficha citar algo que não existe mais.
5. Na entrega, diga quais fichas seguiu e onde precisou sair delas.

## Toda alteração vai para o executável

O dono do projeto testa direto no jogo, não no editor. **Depois de qualquer alteração no jogo** (código, shader,
modelo, textura, cena, configuração), antes de encerrar a tarefa:

1. Gere o build Windows em `Builds/Windows/Exzel.exe`. Isso só funciona com o projeto **fechado** no Unity
   Editor; se ele estiver aberto (existe `Zeldexile/Temp/UnityLockfile`), peça para fechar ou use o menu
   **Exzel → Gerar build Windows (cenas salvas)**.
   ```
   "C:\Program Files\Unity\Hub\Editor\6000.6.4f1\Editor\Unity.exe" -batchmode -quit -projectPath "D:\19 - Zeldexile\Zeldexile" -executeMethod Zeldexile.EditorTools.WindowsBuild.BuildFromSavedScenes -logFile "D:\19 - Zeldexile\Zeldexile\Logs\build.log"
   ```
   Use `WindowsBuild.Build` (regenera a ilha de protótipo) só quando a mudança exigir recriar a cena.
   **Nunca gere por cima de `Builds/Windows` com o jogo aberto**: a partida em andamento cai. Se `Exzel.exe` estiver rodando de lá, gere em outra pasta com `-zxsaida` e troque quando ele fechar.
   O jogo abre em **Direct3D 11** de propósito: em Direct3D 12 a placa de vídeo travou (ver "Pendências reais" em
   `Docs/Regiao-Vale-Inicial.md`). Não volte ao 12 sem achar a causa.
2. Confira que o build abriu e renderizou: rode o executável com captura e olhe a imagem.
   ```
   "D:\19 - Zeldexile\Builds\Windows\Exzel.exe" -zxshot "D:\19 - Zeldexile\Builds\Windows\shot-vale.png" -logFile "D:\19 - Zeldexile\Builds\Windows\log-vale.log"
   ```
   `-ilha` abre a ilha de protótipo e `-vitrine` a vitrine do herói (úteis para ver mudanças no personagem).
   **Cada captura tem um manual**, `Docs/Padroes/capturas/<marca>.md`: o que ela salva, o que a faz sair com código 1, as partes de `-zxparte` e o script que refaz a arte.
   Antes de encerrar, ache na tabela **todas** as capturas do que você mudou, leia o manual de cada uma e rode-as. Só os manuais da tarefa: não leia a pasta inteira.

   | Assunto | Manuais em `Docs/Padroes/capturas/` |
   |---|---|
   | Movimento | `zxwalk` andar, trotar, correr, parado; `zxclips` sacar, combo, guardar; `zxmarchas` ritmos, nado, vigor, arrancar e virar da Anahí; `zxjeito` porte e câmera que recua; `zxcalcado` pé da Anahí em cada calçado; `zxcrouch` agachado e armas nas costas |
   | Combate | `zxpesado` golpes de uma mão; `zxarco` arco; `zxtrava` trava de mira; `zxcrouch` com `-zxgolpes`: cada arma e o cajado |
   | Heróis e roupas | `zxkaya` corpo, mãos, roupas, luvas, botas, trajes, cajado; `zxfolga` mãos fora do corpo e da roupa; `zxrosto` rosto, olhos e cabelo dela e a troca de penteado; `zxjaqueta` Arara-azul; `zxonda` Jacarandá; `zxescondido` peças da Corticeira |
   | Criaturas | `zxgoblin`; `zxcamp` acampamentos, arqueiro, flecha; `zxbugio`; `zxslime` geleca; `zxandira` morcegos; `zxflamirubu`; `zxdormideira` planta; `zxmapinguari` chefe e a espada na pedra; `zxipupiara` chefe da praia; `zxtroll` |
   | Natureza | `zxarvores`; `zxancia` Árvore Anciã; `zxqueda` cachoeiras; `zxlago`; `zxvale` estátuas, tendas, aves, borboletas, vaga-lumes |
   | Lugares e objetos | `zxlugares` casas, ruína, caverna, vila; `zxsoltos` barris, vasos, caixotes; `zxjarros`; `zxcurral`; `zxcortina` tenda da Matinta; `zxtenda` cama e baú; `zxespantalho` e escadas |
   | Moradores | `zxcorpobase` corpos base dos humanos novos; `zxmoradores` rotina, conversa, loja, missões; `zxatores` atuação, corpo e rosto; `zxsereno` cachorro do acampamento |
   | Interface e sistema | `zxhud`; `zxmenu` abertura e escolha; `zxequip` inventário; `zxfigura` pose no inventário; `zxitens` itens e documento do dono; `zxcarga` carregamento; `zxsalvar`; `zxcds` coordenadas e F8; `zxnc` câmera livre; `zxmapa` mapa do mundo |
   | Qualquer lugar | `zxponto` fotos por roteiro, custo do quadro; como refazer pedras e frutas |

   Marcas que valem com qualquer captura:
   - `-zxheroi anahi` troca o herói só naquela execução; sem ela, é o Kaya. Quem mexer em corpo, roupa, golpe, pose ou câmera confere **com os dois**.
   - `-zxroupa vaqueiro|corticeira|jacaranda|araraazul` veste o conjunto (`araraazul` é só dela) e `-zxsem Body,Legs` deixa peças de fora. `-zxarma <nome de drop>` põe a arma; `-zxcajado`, o cajado nas costas; `-zxcajado mao`, na mão. `-zxpenteado solto` põe na Anahí o cabelo solto.
   - `-zxsemfolga` desliga a proteção das mãos contra o corpo e a roupa, para comparar.
   - `-zxparadas` anota no log cada quadro acima de 250 ms.

   **Tamanho e qualidade da tela** (`UI/DisplaySettings.cs`, página Vídeo do menu e aba Vídeo da bolsa): o jogo abre em tela cheia, na resolução do monitor. Uma captura
   ignora o que o jogador escolheu: abre em 1600x900 na qualidade Máxima. Para outra tela, `-screen-width 1920 -screen-height 1080`; para outra qualidade, `-zxqualidade 1` (Alta) ou `2` (Média).
   Interface nova se confere também em 4K: `HudInk` e `VitalsInk` pintam no dobro acima de 1080 linhas, e moldura se pinta a 4 pontos por unidade.
3. Diga ao usuário que o executável foi atualizado e o que testar nele. Se o build falhar, informe o erro do
   `Logs/build.log`; não encerre dizendo que está pronto.

`Builds/` está no `.gitignore`: o executável não vai para o git.

## Criar algo que se veja: barro, código, visualizador, sim do dono

Regras do dono, 30/12/2026. Valem para **toda modelagem nova** (gente, bicho, roupa, arma, objeto, casa, planta, pedra). Siga `Docs/Padroes/modelagem-em-barro.md`.

1. **Por código.** A forma nasce de um roteiro em `Tools/`, que a refaz do zero. Nada de gerar modelo no Meshy ou no Tripo. O que já está no jogo fica como está.
2. **Como em barro.** Comece por uma massa única e puxe, afunde, junte, corte e alise até a forma aparecer. Não monte a peça com blocos encostados.
3. **Visualizador 3D antes do jogo.** Abra `Exzel Editor/Exzel Editor.exe` ou `Visualizador.cmd` na raiz. Ambos abrem o mesmo programa com todas as peças. Ponha a nova em `Tools/Visualizador/fichas/<nome>.json`. O dono gira, vê em cor de barro, marca o que quer mudar; leia com `python Tools/Visualizador/pedidos.py`. Refaça e mostre de novo, quantas vezes ele pedir.
4. **Só entra no jogo depois do sim dele.** Até lá, nada em `Zeldexile/Assets` nem em `Builds/Windows`.

## Animações temporárias do Exzel Editor

- Antes de trabalhar em um clipe, consulte `python Tools/Visualizador/temporarias.py listar` e a ficha de movimento e animação. As cópias em `Anim_Temp-EXZELEDIT` na raiz são pendentes. Salvar ou ter o maior número de versão nunca significa aprovar.
- Use a decisão explícita do dono para o FBX exato, incluindo o sufixo de versão. Se ele aprovar, execute `python Tools/Visualizador/temporarias.py aprovar NOME.fbx`. Se reprovar, execute `python Tools/Visualizador/temporarias.py reprovar NOME.fbx` para excluir só o par FBX e JSON daquela versão. Preserve as outras e o contador.
- A aprovação substitui o original no mesmo caminho. Confira os demais movimentos se o FBX for compartilhado, atualize a receita de origem para preservar a correção em futuras gerações, faça o build Windows e rode as capturas do assunto. Se o original mudou, não force a troca. Reaplique e valide a correção sobre a base atual antes de solicitar nova aprovação.

## Regras que valem sempre

- **Mapinguari é chefe secreto** e as peças do Traje da Corticeira estão escondidas: nada no jogo (mapa, placa, conversa, luz) pode anunciá-los.
- **Não renomeie ids** de itens, missões ou moradores: jornadas já salvas os perderiam (`Docs/Salvamento.md`).
- **Nunca rode os scripts de `Tools/Kaya` para a Anahí**; a arte dela se refaz com `bash Tools/Anahi/refaz.sh`.
- **Só entra no jogo roupa que tem modelo, peça por peça, e uma arma para cada modelo.**
- **Todo humano novo parte de um corpo base** (decisão do dono, 30/12/2026): um feminino e um masculino, de esqueleto tão complexo quanto o da Anahí. Roupa, sapato, chapéu, adorno e cabelo são peças separadas, encaixadas com perfeição; rosto e cor são de cada pessoa. Siga `Docs/Padroes/personagens-humanos.md`.
- **Todo item novo entra sozinho no documento do dono** durante o build. Procure no `Logs/build.log` a linha `[itens] documento atualizado`; se vier `[itens] FALHOU`, conserte antes de encerrar (`zxitens`).
- Arma de duas mãos fica nas costas, nunca na cintura. O arco surge na mão e some nela, nunca fica nas costas.
- Ninguém escala a Árvore Anciã nem fica em pé nela.
- O herói começa de mãos vazias: captura ou teste que precise de arma chama `PlayerCharacter.TakeUpArms()`.
- Espera nova no jogo chama `LoadingMark.Begin` (`Docs/Carregamento.md`).
- Mudou o plantio ou a medida de uma pedra: repinte o mapa (`python Tools/Mapa/pintar_mapa.py vale_inicial`). Mudou o relevo perto da Mesa Nordeste: refaça a caverna (`zxlugares`).
- Mudou tempo ou avanço de um clipe em `Tools/Bugio/bug_anima.py`: mude também `Domain/BugioStaff.cs`.

## Biblioteca visual: consulte antes de criar

**Antes de criar qualquer coisa que se veja** (móvel, objeto, casa, pedra, planta, bicho, morador, textura, shader, efeito, peça de tela), procure em
`Docs/Biblioteca-visual.html` ou, por texto, em `Tools/Biblioteca/lista.py`: nome, chamada, arquivo e como usar de tudo o que já existe. Roupas, armas, frascos e materiais estão em `Docs/Itens-do-jogo.html`.

1. **Já existe igual ou parecido?** Use com outra cor, medida ou semente. Se a peça for privada de uma classe (`CampCraft`), abra-a (`private` para `internal`); não a copie.
2. **Cor**: use uma das paletas (`Palette`, `NaturePalette`, as de `CampCraft`) antes de escrever `new Color(...)`.
3. **Criou algo novo?** Na mesma tarefa, acrescente a linha em `Tools/Biblioteca/lista.py` e o lugar da câmera em `Tools/Biblioteca/fotos.py`, e rode
   `bash Tools/Biblioteca/refaz.sh <id da foto>` (fotografa no executável, em uma janela só, e refaz a página; sem id, só a página). Mudou o visual de uma peça: rode com o id dela.
4. Antes de encerrar, `python Tools/Biblioteca/biblioteca.py --confere` sai com código 1 se houver peça de `CampCraft`, escultura, árvore ou shader sem registro, ou registro de algo que não existe mais.
   As outras (modelo, bicho, textura, efeito) a conferência não descobre sozinha: registre à mão.

## Coordenadas

Quando o dono disser "na cds 10,15,108,35", é **X, Y, Z, H**: X = leste (+) / oeste (-), Y = norte (+) / sul (-),
Z = altitude, H = direção anti-horária (0 norte, 90 oeste, 270 leste), tudo igual ao FiveM. O marco zero `0, 0, 100` é o meio da Ponte Central, e o mapa cresce em volta dele. **Não é a
ordem dos eixos nem o giro da Unity**: converta sempre com `WorldCoords`. Sem Z, apoie na superfície. Detalhes em `Docs/Coordenadas.md`.
