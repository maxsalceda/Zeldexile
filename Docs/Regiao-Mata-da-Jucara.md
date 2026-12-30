# Mata da Juçara (segunda região)

Pedido do dono (30/12/2026): a segunda parte do mapa, ligada ao **sul** do vale por montanhas rochosas com apenas duas fendas, uma com a
continuação da estrada e outra de mata fechada; região de mata com bordas de praia; 1,5 vez o tamanho do vale, sendo o "0,5" só mar.

## Medidas

| O quê | Valor |
|---|---|
| Id | `mata_da_jucara` (`RegionIds.South`). Definitivo: entra nos salvamentos |
| Tamanho | 1000 x 1500 m: 0,98 km² de terra e 0,52 km² de mar |
| Lugar na Unity | `originX` 0, `originZ` -1500; a costura com o vale é z = 0 |
| Lugar nas `cds` do dono | X -480 a 520, Y -2040 a -540; o mar na altitude 92,8 |
| Mar | Y 6 na Unity, 14 m abaixo do lago do vale; fundo até 17,5 m |
| Serra | cristas entre 82 e 140 m sobre o mar; a faixa intransponível tem pelo menos 134 m |
| Fenda da estrada | Garganta da Tropa, subida de até 9,4 graus |
| Fenda de mata | Grota do Caipora, subida de até 22,4 graus. **Sem placa e sem nome no mapa** |

## Como é feita
- Dados em `Resources/World/Regions/mata_da_jucara.json`; serra em `MountainRange`; mar, areia e restinga em `RegionTerrain.Coast.cs`.
- A primeira linha do terreno é copiada da borda do vale (`RegionTerrain.Beside`): não há degrau entre as duas.
- No vale mudou só o que a passagem pede: a Estrada da Tropa, de (500, 112) a (470, 0), a mata na boca da grota e as duas ligações ao sul.
- O caminho de código para mexer nela está na ficha [terreno, água e vegetação](Padroes/terreno-agua-e-vegetacao.md#região-nova).

## Ipupiara, o chefe da praia
Lugares dados pelo dono: ergue-se do mar em `cds` 455.34, -1292.19, 77.33, 92.5 (u 935,3, v 747,8, 1,5 m de água) e entra na areia em 423.23, -1294.98, 78.82, 93.1 (u 903,2, v 745,0, a linha da água).
Luta num círculo de 26 m em volta de u 893, v 747, entre a duna e o raso. **Mudou relevo, plantio ou destroço ali**: rode `IpupiaraTests` e a captura [`zxipupiara`](Padroes/capturas/zxipupiara.md). Números em `Domain/Ipupiara.cs`.

## Nomes
São proposta, com a referência de cada um em [Lore.md](Lore.md), seção 12.
