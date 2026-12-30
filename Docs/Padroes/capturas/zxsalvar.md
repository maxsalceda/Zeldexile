# `-zxsalvar`: salvamento

Para o salvamento, rode com `-zxsalvar -zxparte guardar` e, **com a mesma foto**, de novo com `-zxparte voltar`: a primeira
começa um jogo novo pelo menu (desiste da escolha do herói uma vez, `-desiste`, e depois escolhe, `-escolha`), mexe em um pouco de tudo, salva e fecha; a segunda continua em outro processo e compara
campo a campo. O jogo salva `<nome>-menu|antes|aviso|mochila` e `<nome>-continuar|pergunta|depois|bau|renasce` e sai com
código 1 se algo voltar diferente. A jornada da captura fica em `<nome>-jornada`, nunca na pasta do jogador. `voltar` só vale uma vez depois de cada `guardar`, porque avança a jornada.
**Não renomeie ids** de itens, missões ou moradores: jornadas já salvas os perderiam (`Docs/Salvamento.md`).
