# `-zxfigura`: pose única do herói no inventário

Para a pose única do herói no inventário, rode com `-zxfigura` (com os dois heróis): a tela se abre com ele parado, virado, correndo, saltando, agachado, golpeando, com o arco, apanhando, nadando, mergulhando e escalando (e na onda, com a Anahí);
o jogo salva `<nome>-<situação>-antes|figura|tela|volta`, `<nome>-vivo-0..8`, `<nome>-vira-90|180|270` e `<nome>-veste-<conjunto>[-ja|-costas]` e sai com código 1 se a pose mudar de uma situação para outra, se a figura não respirar, sair do quadro
ou perder a base ao trocar de equipamento, ou se o herói do mundo não continuar igual ao fechar. `-zxparte situacoes,veste,custo` roda só essas partes (`custo` com uma janela só; as medidas ficam no log, nas linhas `Figura: custo`).
