# `-zxcurral`: curral do acampamento inicial

Para o curral ao lado da tenda do herói (gado, porteira, lama, cavalo, sela e Rosalino), rode com `-zxcurral`: o jogo salva `<nome>-lugar-1..8`, `-porteira-1..8`, `-gado-01..24`, `-perto-1..4`, `-passo-01..12`, `-heroi`,
`-cavalo-<clipe>-1..8`, `-cavalo-vivo-01..40` (80 s livres), `-cavalo-olha-1..4` (o herói ao lado), `-cabresto-1..2`, `-rosalino-1..5`, `-deita-01..16`, `-noite-1..4`, `-levanta-01..16`, `-tarde-1..2` e `-chuva-1..2` e sai com código 1 se faltar bicho, se um sair da cerca, entrar em outro ou não parar diante do herói,
se a porteira não abrir, não deixar passar ou não se fechar sozinha, se a cerca não segurar, se o gado não se deitar de noite e se levantar de manhã ou se a sela não estiver no cavalete.
`-zxparte lugar,porteira,gado,cavalo,rosalino,noite,tempo` roda só essas partes. Os modelos se refazem com `bash Tools/Curral/refaz.sh [cavalo|vaca|boiadeiro|sela]`.
