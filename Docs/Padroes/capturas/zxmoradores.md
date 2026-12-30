# `-zxmoradores`: moradores: rotina, conversa, loja, missões, cama

Para os moradores (corpos, rotina, conversa, loja, missões, cama), rode com `-zxmoradores`: o jogo salva cada um em cada posto,
os rostos, cada corpo em cada expressão e falando, as trocas de turno a pé, a chuva e uma conversa com missão e compra, e sai
com código 1 se alguém descansar de boca aberta ou falar sem mexer a boca, se alguém sentado ficar curvado ou afundado no assento, se um caminho estiver cortado, se alguém se perder, ficar na chuva ou se a missão, a loja ou a cama errarem a conta. É longo: `-zxparte` roda só
`postos`, `rostos`, `expressoes`, `manha`, `tarde`, `noite`, `chuva`, `conversa`, `retratos`, `retratos-tarde`, `retratos-noite`, `retratos-costas` (a câmera da conversa diante de cada um; falha se o rosto ficar tapado ou fora do quadro), `gestos` (o trabalho dos cinco do acampamento inicial e da Chiquinha em 12 quadros, `<nome>-gesto-<id>-00..11`; falha se a mão ficar a mais de 4 cm da peça) ou `custo` (cada um leva de 1 a 2 min). `-zxquem matinta,jorge` limita `postos`, `rostos`, `expressoes`, `gestos` e `retratos*` a essas pessoas.
