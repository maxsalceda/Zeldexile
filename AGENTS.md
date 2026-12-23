# Instruções para agentes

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
   O jogo abre em **Direct3D 11** de propósito: em Direct3D 12 a placa de vídeo travou (ver "Pendências reais" em
   `Docs/Regiao-Vale-Inicial.md`). Não volte ao 12 sem achar a causa.
2. Confira que o build abriu e renderizou: rode o executável com captura e olhe a imagem.
   ```
   "D:\19 - Zeldexile\Builds\Windows\Exzel.exe" -zxshot "D:\19 - Zeldexile\Builds\Windows\shot-vale.png" -logFile "D:\19 - Zeldexile\Builds\Windows\log-vale.log"
   ```
   `-ilha` abre a ilha de protótipo e `-vitrine` a vitrine do herói (úteis para ver mudanças no personagem).
   Para mudanças de animação, rode também com `-zxwalk`: o jogo salva o ataque pesado visto de lado
   (`<nome>-pesado-1..6.png`), depois o herói anda de lado para a câmera e salva `<nome>-andar-1..6.png`,
   `<nome>-parado-1..2.png` (meia respiração entre eles) e `<nome>-correr-1..6.png`. Os quadros de andar precisam mostrar
   pernas em posições diferentes: os testes rodam no editor, e só o executável revela o que o editor esconde
   (por exemplo, `AnimationClip.SampleAnimation` não move ossos fora do editor).
   Para os clipes osso a osso (correr, combo básico, sacar e guardar a espada), rode com `-zxclips`: o jogo salva
   `<nome>-sacar-1..6`, `<nome>-ataque1-1..6`, `<nome>-ataque2-1..6`, `<nome>-guardar-1..6` e `<nome>-correr-1..6`.
   Para o corpo, o rosto, as mãos e as roupas do herói (Kaya), rode com `-zxkaya`: o jogo salva `<nome>-vestido`, `<nome>-nu`,
   `<nome>-sem-<peça>`, `<nome>-rosto`, `<nome>-costuras`, `<nome>-pes`, `<nome>-pegada` e `<nome>-encaixes`, e sai com código 1
   se faltar osso, encaixe ou textura, se a roupa não esconder a pele ou se o corpo tiver furo. `-zxparte corpo,rosto` roda só
   essas partes (`corpo`, `roupa`, `rosto`, `mao`, `pes`, `costuras`, `pegada`, `encaixes`, `expressao`, `socos`, `couro`, `extremos`). Para poses extremas, com e sem
   equipamento, rode `-zxcorpo` (`-zxcorposet giro|closes|poses`); para as mãos, `-zxmaos`. Para uma armadura, `-zxkaya -zxparte couro` (o Couro de vaqueiro parado, de perto e nos golpes); para luvas e botas, `-zxkaya -zxparte extremos` (refazer com `bash Tools/Kaya/ex_refaz.sh`); `-zxroupa vaqueiro` veste o conjunto em qualquer outra captura. O modelo se refaz com
   `bash Tools/Kaya/refaz.sh` (`Docs/Personagem-Kaya.md`). O herói começa de mãos vazias: captura ou teste que precise de arma
   chama `PlayerCharacter.TakeUpArms()`.
   O jogo tem dois heróis, Kaya e Anahí (`Docs/Personagem-Anahi.md`). **`-zxheroi anahi` vale em qualquer captura** e troca o herói só naquela execução;
   sem ele, é o Kaya. Quem mexer em corpo, roupa, golpe, pose ou câmera confere com os dois. Para o rosto e os olhos dela, rode `-zxheroi anahi -zxrosto`
   (`-zxparte retrato,formas,expressoes,olhar,atuacao`); para o cabelo em movimento, `-zxheroi anahi -zxcabelo` (o log diz o balanço, quanto entrou no corpo e na roupa e o custo;
   com `-zxperto`, também `<nome>-<situação>-perto.jpg`, peito e cabeça de três lados).
   A arte dela se refaz com `bash Tools/Anahi/refaz.sh`; **nunca rode os scripts de `Tools/Kaya` para ela**. Para a abertura e a escolha do herói, rode com `-zxmenu`: o jogo salva
   `<nome>-escolha-kaya`, `-escolha-anahi` e `-escolha-voltar` e sai com código 1 se um dos dois faltar ou sair cortado do quadro.
   Para mudanças na HUD (orbes de vida e mana, frascos, teclas de habilidade), rode com `-zxhud`: o jogo salva
   `<nome>-1` (herói inteiro), `<nome>-2` (depois de um golpe e duas runas), `<nome>-3` (no meio de um gole de cada
   frasco) e `<nome>-4` (tela de Habilidades aberta).
   Para o Goblin do Mato (modelo, clipes, tiers, combate), rode com `-zxgoblin`: o jogo salva `<nome>-retrato-1..4`,
   `<nome>-tiers`, `<nome>-<Clipe>-1..6` e `<nome>-luta-01..33` (encontro real: nota, corre, golpeia, cai, vira pó), `<nome>-noite` e
   sai com código 1 se o goblin não golpear, não acertar ou não virar pó.
   Para o Bugio Ruivo (modelo, clipes, tiers, combate), rode com `-zxbugio`: o jogo salva `<nome>-retrato-1..4`,
   `<nome>-ronco`, `<nome>-tiers`, `<nome>-<Clipe>-1..6`, `<nome>-luta-01..45` (encontro real: ronca, arremessa
   pinhas, galopa, dá as braçadas, cai, vira pó) e `<nome>-noite`; sai com código 1 se o bugio não roncar, não
   arremessar, não golpear, não acertar ou não virar pó.
   Para a Geleca do Aguapé (o slime das margens: corpo de gel, movimentos, tiers, combate, dia e noite), rode com
   `-zxslime`: o jogo salva `<nome>-retrato-1..4`, `<nome>-margem`, `<nome>-tiers`, `<nome>-<Movimento>-1..6`,
   `<nome>-luta-01..` (encontro real: se assusta, vem aos pulos, se achata, salta, gruda e suga 5 de vida, solta com um pulo para trás,
   estoura), `<nome>-poente-1..4`
   (escorre para o chão ao pôr do sol), `<nome>-noite` (margem vazia) e `<nome>-aurora-1..3` (brota de novo); sai com
   código 1 se alguma geleca nascer longe da água ou se ela não pular, não saltar, não acertar, não grudar, não sugar 5 de vida, não soltar, não estourar, se mais (ou menos)
   de 2 entre 4 grudarem juntas (`<nome>-grupo-*`), se não
   sumir de noite ou não voltar de dia.
   Para os Andirás-lume (os morcegos pequenos em bando: caverna a qualquer hora, vale só de noite), rode com `-zxandira`: o jogo salva `<nome>-modelo-*`,
   `<nome>-caverna-*` (dormindo no teto e a luta) e `<nome>-vale-*` (cada bando de noite, a luta, a partida ao amanhecer); sai com código 1 se um
   bando sair de dia, não dormir pendurado na rocha, se a onda não morder, se o escudo não segurar a onda inteira ou se um contra-ataque não derrubar
   de 4 a 10. `-zxparte modelo,caverna,vale` roda só essas partes. Nas outras capturas os bandos não caçam (`AndiraSwarm.Quiet`).
   Para o Mapinguari (o chefe secreto do alto da Mesa Norte, em `cds` X 78, Y 382; não o ponha no mapa nem em placas), rode com `-zxmapinguari`: o jogo salva `<nome>-modelo-1..7`, `<nome>-noite`,
   `<nome>-clipe-<Movimento>-1..6`, `<nome>-golpe-<Golpe>-*`, `<nome>-raio-<Desenho>-*`, e
   `<nome>-luta-NN`; sai com código 1 se um golpe ou desenho do raio não alcançar o herói parado, se uma espadada tirar
   menos de 300, se o raio não tirar 30 por segundo, ou se não urrar, variar os golpes, usar o raio, ficar furioso, cair e virar pó. `-zxparte` roda só
   `modelo`, `clipes`, `golpes`, `raio` ou `luta`: rode duas ou três partes ao mesmo tempo, com nomes diferentes.
   Para os acampamentos de goblins e o arqueiro, rode com `-zxcamp`: o jogo salva `<nome>-vista-1..3` (os três
   acampamentos), `<nome>-lado-1..2`, `<nome>-arco-1..6`, `<nome>-perfil-1..6`, `<nome>-arqueiro`, `<nome>-luta-01..`,
   `<nome>-itens` (itens no chão), `<nome>-pegar-1..2` (item parado até apertar F) e `<nome>-noite`; sai com código 1 se um item for
   pego sem a tecla ou não for pego com ela, se o acampamento não reagir junto, ninguém
   atirar ou golpear, ou mais de 3 golpearem ao mesmo tempo.
   Para as cachoeiras e a água em queda, rode com `-zxqueda`: o jogo salva `<nome>-1..3-frente|perto|lado|alto|pe|longe`,
   `<nome>-mov-1..6`, `<nome>-tarde`, `<nome>-noite` e `<nome>-chuva`, e anota no log o custo do quadro.
   Para o Lago Espelho por dentro (fundo, plantas, peixes, mergulho, luz), rode com `-zxlago`: o jogo salva
   `<nome>-fora-*`, `<nome>-fundo-<Lugar>`, `<nome>-peixes-*`, `<nome>-mergulho-*` e `<nome>-luz-*`, e anota no log o custo
   do quadro; sai com código 1 se o lago não for fundo, se o herói não mergulhar ou não voltar, se faltarem bichos, se os
   lambaris não fugirem dele ou se nenhum peixe saltar. `-zxparte fundo,peixes` roda só essas partes
   (`fora`, `fundo`, `peixes`, `mergulho`, `luz`, `custo`).
   Para estátuas, tendas, carroças, aves, borboletas e vaga-lumes do vale, rode com `-zxvale`: o jogo salva
   `<nome>-NN-<Lugar>`, `<nome>-feira|pouso-tarde|noite`, `<nome>-ave-<Espécie>-1..3`, `<nome>-revoada-1..6`,
   `<nome>-borboletas-*` e `<nome>-vagalumes-*` (poucos focos, o resto do campo escuro), e sai com código 1 se os canários não fugirem do herói ou não
   voltarem. `-zxlocal Market,Pier` mostra só esses lugares, de quatro lados e de perto.
   Para as casas, a ruína, a caverna e a vila, rode com `-zxlugares`: o herói abre cada porta, entra, sobe a escada, toca o
   sino, sobe o torreão, desce a caverna até o lago, nada e lê placas e recados; o jogo salva `<nome>-<casa>-1..3`,
   `<nome>-ruina-*`, `<nome>-lapa-*` e `<nome>-vila-*` e sai com código 1 se algo disso não funcionar.
   `-zxparte casas,ruina` roda só essas partes (`casas`, `ruina`, `lapa`, `vila`).
   Para os objetos soltos (barris, vasos, caixotes, cestos), rode com `-zxsoltos`: o herói anda e corre contra barris, atropela, soca e
   golpeia vasos e quebra um caixote; o jogo salva `<nome>-barril|rola|agua|tombo|mao|vaso|caixote-*|frutas-N` e sai com código 1 se algo
   não tombar, rolar, derramar, quebrar ou se o herói subir no barril tombado.
   Para os moradores (corpos, rotina, conversa, loja, missões, cama), rode com `-zxmoradores`: o jogo salva cada um em cada posto,
   os rostos, cada corpo em cada expressão e falando, as trocas de turno a pé, a chuva e uma conversa com missão e compra, e sai
   com código 1 se alguém descansar de boca aberta ou falar sem mexer a boca, se um caminho estiver cortado, se alguém se perder, ficar na chuva ou se a missão, a loja ou a cama errarem a conta. É longo: `-zxparte` roda só
   `postos`, `rostos`, `expressoes`, `manha`, `tarde`, `noite`, `chuva`, `conversa`, `retratos`, `retratos-tarde`, `retratos-noite`, `retratos-costas` (a câmera da conversa diante de cada um; falha se o rosto ficar tapado ou fora do quadro) ou `custo` (cada um leva cerca de 1 min).
   Para fotografar pontos quaisquer do vale, rode com `-zxponto roteiro.txt` (uma ordem por linha: `foto nome hora u alt v u alt v fov`,
   `heroi u alt v rumo`, `jogo nome`, `portas abertas|fechadas`, `janelas abertas|fechadas`, `tempo Clear|Rain`, `espera s`, `rocha nome hora n lado`, `medir nome` (custo do quadro no log), `cantos fora|dentro`; `~2` é 2 m acima do chão).
   Quem mudar o relevo perto da Mesa Nordeste precisa refazer a caverna (`Docs/Regiao-Vale-Inicial.md`, "Casas, ruínas e caverna").
   Para o salvamento, rode com `-zxsalvar -zxparte guardar` e, **com a mesma foto**, de novo com `-zxparte voltar`: a primeira
   começa um jogo novo pelo menu (desiste da escolha do herói uma vez, `-desiste`, e depois escolhe, `-escolha`), mexe em um pouco de tudo, salva e fecha; a segunda continua em outro processo e compara
   campo a campo. O jogo salva `<nome>-menu|antes|aviso|mochila` e `<nome>-continuar|pergunta|depois|bau|renasce` e sai com
   código 1 se algo voltar diferente. A jornada da captura fica em `<nome>-jornada`, nunca na pasta do jogador. `voltar` só vale uma vez depois de cada `guardar`, porque avança a jornada.
   **Não renomeie ids** de itens, missões ou moradores: jornadas já salvas os perderiam (`Docs/Salvamento.md`).
   Para as coordenadas e o console do F8, rode com `-zxcds`: o jogo salva `<nome>-ajuda|zero|norte|leste|fechado` e sai
   com código 1 se o herói na Ponte Central não estiver em 0, 0, 100.
   Para a trava de mira no inimigo (R, roda do mouse ou LB), rode com `-zxtrava`: três goblins parados e um controle virtual; o jogo salva
   `<nome>-aviso`, `-trava-1..3`, `-andar-1..4`, `-troca-1..3`, `-correr-1..2`, `-agachado-1..3`, `-cai-1..3`, `-solta`, `-escudo`,
   `-arco-1..4` (em `-3` e `-4` a vista está no ponto mais alto), `-centro-1..2` e `-alto-1..3` (o Mapinguari travado; em `-3` ele luta) e sai com código 1 se a trava não ligar, não trocar de lado, não
   passar ao seguinte, não soltar, se o arco não mirar no alvo ou se a câmera não voltar para trás do herói.
   Para o andar agachado, rode com `-zxcrouch -zxtri`: o jogo salva `<nome>-000..247` (agacha, anda, para e levanta), cada um de três lados.
   Com `-zxgolpes espada|galho|duas|grande|lanca|maos`, `<nome>-000..319`: saca, golpeia, dá o pesado e guarda sem levantar (com `-zxempe`, em pé).
   Procure mão, antebraço ou lâmina dentro da coxa; a lâmina entra e sai pela boca da bainha.
   Para a câmera livre (`nc`), rode com `-zxnc`: o jogo salva `<nome>-inicio|voo-1..4|alto|volta` e sai com código 1 se o
   herói não sumir, a câmera não voar (e mais rápido com Shift) ou ele não voltar.
   Para o inventário (tecla I), a raridade dos itens e as duas armas, rode com `-zxequip`: o jogo salva `<nome>-1..6` (a tela; em `-5` uma
   arma de duas mãos fecha a segunda mão), `<nome>-cintura|maos-1..3` `<nome>-golpe-1..8` (as duas armas no corpo) e `<nome>-comum|magico|raro|unico` (o cartão de cada raridade), e sai com
   código 1 se a melhoria Comum → Mágico → Raro errar, se um item entrar no espaço errado ou se duas armas ficarem juntas sem serem de uma mão. `-zxparte mouse` abre a
   tela por 40 s e anota no log o que muda, para testar cliques e arrastes. A moldura se refaz com
   `python Tools/Inventario/pintar_moldura.py`.
   ```
   "D:\19 - Zeldexile\Builds\Windows\Exzel.exe" -zxshot "D:\19 - Zeldexile\Builds\Windows\walk.png" -zxwalk
   ```
3. Diga ao usuário que o executável foi atualizado e o que testar nele. Se o build falhar, informe o erro do
   `Logs/build.log`; não encerre dizendo que está pronto.

`Builds/` está no `.gitignore`: o executável não vai para o git.

## Coordenadas

Quando o dono disser "na cds 10,15,108,35", é **X, Y, Z, H**: X = leste (+) / oeste (-), Y = norte (+) / sul (-),
Z = altitude, H = direção anti-horária (0 norte, 90 oeste, 270 leste), tudo igual ao FiveM. O marco zero `0, 0, 100` é o meio da Ponte Central, e o mapa cresce em volta dele. **Não é a
ordem dos eixos nem o giro da Unity**: converta sempre com `WorldCoords`. Sem Z, apoie na superfície. Detalhes em `Docs/Coordenadas.md`.
