# `-zxdormideira`: Dormideira-brava

Para a Dormideira-brava (a planta carnívora: não é inimiga, mas morde quem chega muito perto), rode com `-zxdormideira`: o jogo salva `<nome>-retrato-1..6`,
`<nome>-escala`, `<nome>-formas`, `<nome>-lugar-1..12` (cada lugar, à altura dos olhos; as `cds` saem no log), `<nome>-bote-01..24`, `<nome>-escudo`, `<nome>-golpe-1..6`, `-fechada`, `-abre`,
`-tarde`, `-contraluz`, `-noite` e `-chuva`; sai com código 1 se faltar planta ou houver uma na estrada, se morder quem só passa ou quem se afasta a tempo, se não morder quem chega perto,
se a mordida não tirar 4 menos a defesa, se o escudo não segurar ou se um golpe não a encolher. `-zxparte modelo,lugares,custo,bote,golpe,luz` roda só essas partes (`custo` sozinho: o quadro com e sem as plantas). Nas outras capturas elas não mordem (`Dormideira.Quiet`).
