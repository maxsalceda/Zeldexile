# `-zxjarros`: jarros de cerâmica

Para os jarros de cerâmica do acampamento inicial, rode com `-zxjarros`: o herói corre contra um de cada modelo e quebra outro; o jogo salva `<nome>-lugar-1..5[-longe]`, `<nome>-corre-<modelo>-01..10` e `-fim`,
`<nome>-golpe-1..8` e `<nome>-luz-tarde|noite|chuva` e sai com código 1 se faltar um modelo, se um se mexer sozinho, não cair, não rolar, quebrar só com a queda, afundar, não parar ou lançar o herói para cima.
A parte `pista` corre contra os quatro em chão plano, de cheio e dos dois lados (`<nome>-pista-<modelo>-NNN`), e mede queda, rolagem e parada. `-zxparte lugares,pista,corre,golpe,luz` roda só essas partes. Os modelos se refazem com `bash Tools/Jarros/refaz.sh [pasta das provas]`.
