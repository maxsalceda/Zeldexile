# `-zxponto`: fotos de pontos quaisquer do vale; pedras e frutas

Para fotografar pontos quaisquer do vale, rode com `-zxponto roteiro.txt` (uma ordem por linha: `foto nome hora u alt v u alt v fov`,
`heroi u alt v rumo`, `jogo nome`, `solta id u alt v` (um material no chão), `portas abertas|fechadas`, `janelas abertas|fechadas`, `tempo Clear|Rain`, `espera s`, `rocha nome hora n lado`, `medir nome` (custo do quadro no log), `perfil nome` (o que pesa, marcador por marcador; só em build de desenvolvimento), `cantos fora|dentro`,
`anda nome segundos rumo [corre|boia] [hud]` (o herói anda ou nada sozinho; posição e corrente no log a cada segundo), `bando nome hora n metros` (o bando n de aves da região onde o herói está, visto a tantos metros), `esconde objeto` (desliga o primeiro objeto da cena com esse nome, para medir ou ver sem ele), `apaga objeto` (desliga todos os que têm esse nome); `~2` é 2 m acima do chão).

As 23 pedras modeladas do vale (maciço, monolitos, degraus e soltas) se refazem com `bash Tools/Pedras/refaz.sh`; para vê-las, `-zxponto` com `foto` (lugares em `Domain/Regions/StoneGroups.cs`); quem mudar a medida de uma repinta o mapa.

As dez frutas saem de um arquivo só e se refazem com `bash Tools/Frutas/refaz.sh [foto.png]` (medida e pose de cada uma na tabela de `Tools/Frutas/frutas_exporta.py`); para vê-las no chão, `solta` em `-zxponto`; na mochila, `-zxitens`; rolando do caixote, `-zxsoltos`. As dos caixotes, cestos, casas e bancas são versões leves (`MONTE`, na mesma tabela; `CampCraft.Fruit.cs`): confira a banca do Cosme (504, 121) e a feira (394, 238) com `-zxponto`.
