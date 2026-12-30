# `-zxcorpobase`: corpos base dos humanos

Para os dois corpos base (`base_mulher` e `base_homem`) de pé entre os moradores do acampamento, rode com `-zxcorpobase`: o jogo salva `<nome>-corpo-1..4` (volta inteira), `-cabeca-1..3`, `-mao-1..2`,
`-anda-01..12` (os dois andam 6 m), `-tarefa-<tarefa>-1..2` (conversar, varrer, capinar, mexer a panela, colher), `-roupa-<conjunto>-1..3` (cada conjunto modelado: frente, costas, andando), `-longe-0..3` (cada nível de distância visto de perto) e `-cor` (seis tons de pele).

Sai com código 1 se faltar osso (463), músculo, nível de distância ou peça; se os ombros saírem mais de 9° da linha esculpida; se nenhum músculo se mexer no passo; se a coxa subir 6° mais que a de um morador antigo (a Cida anda ao lado); se a sola flutuar ou afundar mais de 2 cm parada; ou se a pele sob a roupa de baixo não for escondida.
Ele mesmo procura um lugar livre perto do acampamento (`lugar com N m livres` no log). `-zxparte corpo,anda,tarefa,roupa,longe,cor` roda só essas partes; as contas de ossos e níveis saem sempre. No log, procure `ZXCORPOBASE FALHA`.

Olhe na imagem: a emenda do pescoço, axila, virilha, joelho e punho nas tarefas, pele furando a roupa e o encaixe do sapato no chão. A cabeça sem rosto é de propósito.
A arte se refaz com `bash Tools/CorpoBase/refaz.sh`; `mulher`, `homem` ou `exporta` refaz só essa parte.
